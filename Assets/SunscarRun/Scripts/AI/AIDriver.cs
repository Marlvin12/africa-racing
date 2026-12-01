using System.Collections.Generic;
using UnityEngine;

// Drives a CarController through its external-input override (GAME_DESIGN_PLAN §3.3, TECH_PLAN §2).
// Steering: pure pursuit toward a point ahead on the racing line, low-passed by the driver's reaction.
// Speed: the lowest curvature-limited speed v = sqrt(μ_ai·g/κ) over the braking horizon, discounted by distance
// (v² = v_corner² + 2·a_b·d); μ_ai = aiGripG × (0.84 + 0.16·cornering) × paceScale; a_b = lerp(6.5, 10.5, braking)
// × brakeScale. Throttle rises at most throttleRate per second (gentle corner exits on lower difficulties).
// Skill only: the car's torque, top speed and grip are the player's.
// Also: avoidance, line noise, per-corner mistakes (none on lap 1 before T1), a cornering-only catch-up band,
// recovery (reverse out, then RaceManager.ResetRacer), and a cool-down cruise after this car's finish.
[DefaultExecutionOrder(-20)]
[RequireComponent(typeof(CarController))]
public class AIDriver : MonoBehaviour
{
    public AIDriverProfile profile = new AIDriverProfile();
    public RacingLine line;
    public RaceManager manager;
    [Tooltip("Preferred lateral offset from the line (m, + = right). Spreads the pack out.")]
    public float laneBias;
    [Tooltip("Per-car pace multiplier on top of the difficulty preset (1 = preset)")]
    public float paceTrim = 1f;
    [Tooltip("After this car finishes it keeps rolling at this fraction of its race pace")]
    public float cooldownPace = 0.75f;

    [Header("Tuning")]
    public float wheelbase = 2.46f;
    public float minLookahead = 7f, maxLookahead = 32f, lookaheadPerMps = 0.55f;
    public float horizonExtra = 25f;     // scan this far past the braking distance
    public float scanStep = 4f;
    [Tooltip("Steady lateral grip of this car (g), from VehicleConfig.aiGripG (Verify.Skidpad)")]
    public float gripG = 1.266f;

    // ---- state (read by tests / debug) ----
    public bool Driving { get; private set; }
    public bool CoolingDown { get; private set; }
    public float ProgressOnLine { get; private set; }
    public float TargetSpeed { get; private set; }
    public float Lateral { get; private set; }
    public int Recoveries { get; private set; }
    public int Reversals { get; private set; }
    public int Mistakes { get; private set; }
    public string LastMistake { get; private set; } = "";
    public string LastRecovery { get; private set; } = "";
    public float StuckSeconds => stuckTotal;
    /// <summary>Grid row at the start (0 = front), from the distance behind the line; -1 when not on the grid.</summary>
    public int GridRow { get; private set; } = -1;
    [Tooltip("Launch stagger: extra throttle-release delay per grid row (T08 mitigation vs first-corner contact)")]
    public float launchStaggerPerRow = 0.3f;
    [Tooltip("Start phase (metres of race progress): lift for a car < 6 m ahead within ±2.5 m")]
    public float startPhaseMetres = 400f;

    CarController car;
    Racer racer;
    readonly List<CarController> others = new List<CarController>();
    int hint = -1;
    float startDelay, offset, avoidOffset, reverseTimer, lostTimer, flipTimer, slowTimer, stuckTotal;
    float reverseSteer, steerOut, lastThrottle;
    float noise, noiseTarget, noiseNextAt;
    // mistakes
    int nextCorner = -1, cornersSeen;
    float mistakeUntil = -1f, mistakeSpeed = 1f, wobbleTimer, wobblePhase;
    float lateBrakeTimer;
    System.Random rng;

    void Awake()
    {
        car = GetComponent<CarController>();
        racer = GetComponent<Racer>();
        rng = new System.Random(GetInstanceID());
    }

    void Start()
    {
        if (!line) line = FindFirstObjectByType<RacingLine>();
        if (!manager) manager = FindFirstObjectByType<RaceManager>();
        foreach (var c in FindObjectsByType<CarController>(FindObjectsSortMode.None))
            if (c != car) others.Add(c);
        car.useExternalInput = true;
        car.InputEnabled = false;
        if (car.config && car.config.aiGripG > 0.1f) gripG = car.config.aiGripG;
        if (line && line.Count >= 3)
        {
            ProgressOnLine = line.Progress(transform.position, ref hint);
            offset = Mathf.Clamp(line.LateralOffset(transform.position, ProgressOnLine), -(line.HalfWidthAt(ProgressOnLine) - 2f), line.HalfWidthAt(ProgressOnLine) - 2f);
            // Grid slots sit 10 m + 10 m·row (+5 m for the right column) behind the line.
            float behind = line.Length - ProgressOnLine;
            if (behind > 0f && behind < 80f) GridRow = Mathf.Max(0, Mathf.FloorToInt((behind - 10f) / 10f + 0.01f));
        }
        if (manager)
        {
            manager.StateChanged += OnState;
            manager.RacerFinished += OnRacerFinished;
            OnState(manager.State);
        }
    }

    void OnDestroy()
    {
        if (car) { car.externalThrottle = 0f; car.externalSteer = 0f; car.externalHandbrake = false; }
        if (!manager) return;
        manager.StateChanged -= OnState;
        manager.RacerFinished -= OnRacerFinished;
    }

    void OnRacerFinished(Racer r, int position) { if (r == racer) OnState(manager.State); }

    void OnState(RaceState s)
    {
        bool racing = racer ? manager.IsRacing(racer) : s == RaceState.Running;
        bool cool = racer && racer.Finished && cooldownPace > 0f && (s == RaceState.Running || s == RaceState.Finished);
        bool drive = racing || cool;
        if (drive && !Driving)
        {
            var ps = GameSession.Preset;
            startDelay = cool ? 0f : Mathf.Max(0f, (profile.reactionTime + ps.reactionAdd) * profile.launchReactionScale + ((float)rng.NextDouble() - 0.5f) * 0.1f)
                                     + (s == RaceState.Running && GridRow > 0 && manager.Clock < 1f ? GridRow * launchStaggerPerRow : 0f);
        }
        if (drive != Driving) { stuckTotal = 0f; slowTimer = 0f; }
        Driving = drive;
        CoolingDown = cool;
        car.InputEnabled = drive;
        if (!drive) { car.externalThrottle = 0f; car.externalSteer = 0f; car.externalHandbrake = false; }
    }

    float Rand() => (float)rng.NextDouble();

    void FixedUpdate()
    {
        if (!line || line.Count < 3) return;
        float dt = Time.fixedDeltaTime;
        Vector3 pos = transform.position;
        ProgressOnLine = line.Progress(pos, ref hint);
        Lateral = line.LateralOffset(pos, ProgressOnLine);
        if (!Driving) return;

        if (startDelay > 0f) { startDelay -= dt; car.externalThrottle = 0f; car.externalSteer = 0f; return; }

        var ps = GameSession.Preset;
        float aggression = Mathf.Clamp01(profile.aggression * ps.aggressionMul);
        float v = car.Speed;
        float speed = Mathf.Abs(v);

        if (Recover(dt, speed)) { lastThrottle = 0f; return; }

        float ld = Mathf.Clamp(minLookahead + speed * lookaheadPerMps, minLookahead, maxLookahead);
        float hw = line.HalfWidthAt(ProgressOnLine);
        bool offLine = Mathf.Abs(Lateral) > hw + 2f;
        if (offLine) ld *= 2f; // well off the road: aim further ahead and steer back gently

        // ---- avoidance: side-step cars ahead in our lane ----
        float followCap = float.MaxValue;
        float wantAvoid = 0f;
        Vector3 fwd = transform.forward;
        Vector3 right = transform.right;
        float followGap = Mathf.Lerp(14f, 7f, aggression);
        bool startPhase = racer && racer.Laps && racer.Laps.CompletedLaps == 0 && racer.Progress < startPhaseMetres;
        foreach (var o in others)
        {
            if (!o) continue;
            Vector3 rel = o.transform.position - pos;
            float ahead = Vector3.Dot(rel, fwd);
            if (ahead < -2f || ahead > 28f) continue;
            float side = Vector3.Dot(rel, right);
            if (Mathf.Abs(side) > 3.6f) continue;
            float closing = speed - o.Speed;
            float roomRight = hw - 1.5f - Lateral, roomLeft = hw - 1.5f + Lateral;
            float dir = side > 0.3f ? -1f : side < -0.3f ? 1f : (roomRight >= roomLeft ? 1f : -1f);
            float swing = Mathf.Lerp(2.8f, 4.2f, aggression) * (1f - Mathf.Clamp01((ahead - 4f) / 24f) * 0.5f);
            if (Mathf.Abs(wantAvoid) < swing) wantAvoid = dir * swing;
            if (ahead > 0f && ahead < followGap && Mathf.Abs(side) < 2.4f && closing > 0f)
                followCap = Mathf.Min(followCap, Mathf.Max(0f, o.Speed - 1f + (ahead - followGap * 0.5f) * 0.4f));
            if (ahead > 4f && closing > 1.5f) lateBrakeTimer = 3f; // an overtake attempt: brake a bit later into the next corner
            // Start phase: lift if a car is close ahead in our lane (no divebombs into the first corner).
            if (startPhase && ahead > 0f && ahead < 6f && Mathf.Abs(side) < 2.5f)
                followCap = Mathf.Min(followCap, Mathf.Max(0f, o.Speed - 0.5f));
        }
        lateBrakeTimer -= dt;
        float react = 1f / Mathf.Max(0.05f, profile.reactionTime);
        avoidOffset = Mathf.MoveTowards(avoidOffset, wantAvoid, 6f * Mathf.Min(react, 6f) * dt * 0.5f);

        // Line noise: σ = (1 − cornering) m, re-rolled every 150 m.
        if (ProgressOnLine >= noiseNextAt || ProgressOnLine < noiseNextAt - 160f)
        {
            noiseNextAt = ProgressOnLine + 150f;
            float g = (Rand() + Rand() + Rand() - 1.5f) * 2f; // ~N(0, 1)
            noiseTarget = g * (1f - profile.cornering);
        }
        noise = Mathf.MoveTowards(noise, noiseTarget, 0.5f * dt);

        float edge = line.HalfWidthAt(ProgressOnLine + ld * 0.5f) - 2.5f - Mathf.Clamp01(line.CurvatureAt(ProgressOnLine + ld * 0.5f) * 25f) * 2f;
        float targetOffset = Mathf.Clamp(laneBias + avoidOffset + noise, -edge, edge);
        offset = Mathf.MoveTowards(offset, targetOffset, (Mathf.Abs(wantAvoid) > 0f ? 3f : 1f) * dt);

        // ---- steering: pure pursuit, low-passed by reaction ----
        float aimD = ProgressOnLine + ld;
        Vector3 aim = line.PointAtDistance(aimD) + line.RightAt(aimD) * offset;
        Vector3 local = transform.InverseTransformPoint(aim);
        float alpha = Mathf.Atan2(local.x, Mathf.Max(0.5f, local.z));
        if (local.z < 0f) alpha = Mathf.Sign(local.x) * Mathf.PI * 0.5f; // target behind: full lock toward it
        float steerDeg = Mathf.Atan2(2f * wheelbase * Mathf.Sin(alpha), Mathf.Max(1f, local.magnitude)) * Mathf.Rad2Deg;
        float steer = Mathf.Clamp(steerDeg / car.MaxSteerAngle, -1f, 1f);
        float tau = Mathf.Max(0.02f, profile.reactionTime * 0.5f);
        steerOut += (steer - steerOut) * Mathf.Clamp01(dt / tau);
        steer = steerOut;

        // ---- mistakes: one roll per corner on entry ----
        UpdateMistakes(ps, dt);
        if (wobbleTimer > 0f)
        {
            wobbleTimer -= dt; wobblePhase += dt * 9f;
            steer = Mathf.Clamp(steer + 0.15f * Mathf.Sin(wobblePhase), -1f, 1f);
        }

        // ---- target speed: corner limits, discounted by braking distance ----
        float trackPace = manager && manager.track ? manager.track.aiPace : 1f;
        float mu = gripG * profile.CornerFactor * ps.paceScale * trackPace * paceTrim * CatchUp(ps);
        float decel = profile.BaseDecel * ps.brakeScale * (lateBrakeTimer > 0f ? 1f + 0.08f * aggression : 1f);
        float horizon = speed * speed / (2f * decel) + horizonExtra;
        float target = car.topSpeed;
        for (float d = 0f; d <= horizon; d += scanStep)
        {
            float vc = line.MaxSpeedAt(ProgressOnLine + d, mu, car.topSpeed);
            target = Mathf.Min(target, Mathf.Sqrt(vc * vc + 2f * decel * d));
        }
        float trackErr = Mathf.Abs(Lateral - offset);
        if (trackErr > hw) target *= 0.75f;
        else if (trackErr > 3f) target *= Mathf.Lerp(1f, 0.85f, (trackErr - 3f) / 4f); // understeering: ease off
        target *= mistakeSpeed;
        if (CoolingDown) target *= cooldownPace;
        target = Mathf.Min(target, followCap);
        TargetSpeed = target;

        // ---- throttle / brake ----
        float err = target - v;
        float throttle;
        if (err > 0.5f) throttle = Mathf.Clamp01(0.35f + err * 0.25f);
        else if (err > -1.2f) throttle = Mathf.Clamp01(0.25f + err * 0.2f);   // hold speed
        else throttle = -Mathf.Clamp(-err * 0.22f, 0.25f, 1f);               // brake
        if (throttle > 0f) throttle *= 1f - 0.4f * Mathf.Abs(steer) * car.Speed01;
        if (throttle > 0f) throttle = Mathf.Min(throttle, Mathf.Max(0f, lastThrottle) + ps.throttleRate * dt);
        lastThrottle = throttle;

        car.externalThrottle = throttle;
        car.externalSteer = steer;
        car.externalHandbrake = false;
        UpdateNitro(mu, v, throttle);
    }

    // TECH_PLAN §2: boost when the speed profile stays > 90 % of vmax for the next 150 m and the tank is > 50 %, with
    // probability profile.nitroUse, rolled once per straight. Same NitroSystem rules as the player (no extra power).
    bool nitroStraight, nitroRolled;
    void UpdateNitro(float mu, float v, float throttle)
    {
        var n = car.Nitro;
        if (!n) return;
        float vmax = car.topSpeed, need = 0.9f * vmax;
        bool straight = true;
        for (float d = 0f; d <= 150f; d += 10f)
            if (line.MaxSpeedAt(ProgressOnLine + d, mu, vmax) < need) { straight = false; break; }
        if (straight && !nitroStraight) nitroRolled = n.Tank > 0.5f && Rand() < profile.nitroUse;
        nitroStraight = straight;
        n.externalNitro = straight && nitroRolled && throttle > 0.5f && !CoolingDown && v < vmax;
    }

    // Cornering-only band: > 6 s from the player → ± band; off on the final half lap and once anyone is done.
    float CatchUp(DifficultyPreset ps)
    {
        if (!GameSession.CatchUp || !manager || !racer || racer.isPlayer || CoolingDown) return 1f;
        var p = manager.PlayerRacer;
        if (!p || p.Finished || manager.State != RaceState.Running) return 1f;
        float L = line.Length;
        if (racer.Progress > (manager.laps - 0.5f) * L) return 1f;
        float gapS = (racer.Progress - p.Progress) / Mathf.Max(20f, Mathf.Abs(car.Speed));
        if (gapS > 6f) return 1f - ps.catchUpBand;
        if (gapS < -6f) return 1f + ps.catchUpBand;
        return 1f;
    }

    void UpdateMistakes(DifficultyPreset ps, float dt)
    {
        var corners = line.Corners;
        if (corners == null || corners.Length == 0) return;
        float L = line.Length;
        if (nextCorner < 0)
        {
            // First corner ahead of us.
            nextCorner = 0;
            float best = float.MaxValue;
            for (int i = 0; i < corners.Length; i++)
            {
                float a = line.Wrap(corners[i] - ProgressOnLine);
                if (a < best) { best = a; nextCorner = i; }
            }
        }
        float ahead = line.Wrap(corners[nextCorner] - ProgressOnLine);
        if (ahead > L - 60f) ahead -= L; // just past the apex
        if (mistakeUntil >= 0f && ahead < -25f) { mistakeUntil = -1f; mistakeSpeed = 1f; }
        if (ahead < 90f && ahead > -30f && mistakeUntil < 0f && !RolledThisCorner)
        {
            RolledThisCorner = true;
            // No mistakes on lap 1 before T1 (the first corner we meet), nor after the finish.
            if (cornersSeen > 0 && !CoolingDown && Rand() < profile.mistakePerCorner * ps.mistakeMul)
            {
                Mistakes++;
                float r = Rand();
                if (r < 0.5f) { mistakeSpeed = 1.10f; LastMistake = "outbrake"; }
                else if (r < 0.8f) { mistakeSpeed = 0.85f; LastMistake = "lift"; }
                else { wobbleTimer = 1.2f; wobblePhase = 0f; LastMistake = "wobble"; }
                mistakeUntil = 1f;
            }
        }
        if (ahead < -30f)
        {
            nextCorner = (nextCorner + 1) % corners.Length;
            cornersSeen++;
            RolledThisCorner = false;
            mistakeUntil = -1f; mistakeSpeed = 1f;
        }
    }
    bool RolledThisCorner;

    // ---- D5 rewind: the brain's carried state (the System.Random stream is not rewound: replays may differ) ----
    public struct RewindState
    {
        public int hint, nextCorner, cornersSeen;
        public float startDelay, offset, avoidOffset, reverseTimer, lostTimer, flipTimer, slowTimer, stuckTotal;
        public float reverseSteer, steerOut, lastThrottle, noise, noiseTarget, noiseNextAt;
        public float mistakeUntil, mistakeSpeed, wobbleTimer, wobblePhase, lateBrakeTimer, progress, lateral;
        public bool rolled, nitroStraight, nitroRolled;
    }

    public RewindState CaptureRewind() => new RewindState
    {
        hint = hint, nextCorner = nextCorner, cornersSeen = cornersSeen,
        startDelay = startDelay, offset = offset, avoidOffset = avoidOffset, reverseTimer = reverseTimer, lostTimer = lostTimer,
        flipTimer = flipTimer, slowTimer = slowTimer, stuckTotal = stuckTotal, reverseSteer = reverseSteer, steerOut = steerOut,
        lastThrottle = lastThrottle, noise = noise, noiseTarget = noiseTarget, noiseNextAt = noiseNextAt, mistakeUntil = mistakeUntil,
        mistakeSpeed = mistakeSpeed, wobbleTimer = wobbleTimer, wobblePhase = wobblePhase, lateBrakeTimer = lateBrakeTimer,
        progress = ProgressOnLine, lateral = Lateral, rolled = RolledThisCorner, nitroStraight = nitroStraight, nitroRolled = nitroRolled,
    };

    public void RestoreRewind(in RewindState s)
    {
        hint = s.hint; nextCorner = s.nextCorner; cornersSeen = s.cornersSeen;
        startDelay = s.startDelay; offset = s.offset; avoidOffset = s.avoidOffset; reverseTimer = s.reverseTimer; lostTimer = s.lostTimer;
        flipTimer = s.flipTimer; slowTimer = s.slowTimer; stuckTotal = s.stuckTotal; reverseSteer = s.reverseSteer; steerOut = s.steerOut;
        lastThrottle = s.lastThrottle; noise = s.noise; noiseTarget = s.noiseTarget; noiseNextAt = s.noiseNextAt; mistakeUntil = s.mistakeUntil;
        mistakeSpeed = s.mistakeSpeed; wobbleTimer = s.wobbleTimer; wobblePhase = s.wobblePhase; lateBrakeTimer = s.lateBrakeTimer;
        ProgressOnLine = s.progress; Lateral = s.lateral; RolledThisCorner = s.rolled; nitroStraight = s.nitroStraight; nitroRolled = s.nitroRolled;
    }

    // Returns true while a recovery manoeuvre owns the controls.
    bool Recover(float dt, float speed)
    {
        if (reverseTimer > 0f)
        {
            reverseTimer -= dt;
            car.externalThrottle = -1f;
            car.externalSteer = reverseSteer;
            car.externalHandbrake = false;
            stuckTotal += dt;
            return true;
        }

        if (transform.position.y < -20f) { LastRecovery = "fell"; TeleportToLine(); return true; }
        flipTimer = car.Flipped ? flipTimer + dt : 0f;
        if (flipTimer > 2f) { LastRecovery = "flipped"; TeleportToLine(); return true; }
        lostTimer = Mathf.Abs(Lateral) > 25f ? lostTimer + dt : 0f;
        if (lostTimer > 3f) { LastRecovery = "lost"; TeleportToLine(); return true; }

        bool backwards = Vector3.Dot(transform.forward, line.TangentAt(ProgressOnLine)) < -0.3f;
        bool slow = speed < 3f && !CoolingDown;
        slowTimer = slow ? slowTimer + dt : 0f;
        // A stuck episode starts when slow or facing backwards and lasts until the car is back on the road,
        // moving forward > 6 m/s (crawling around in the run-off still counts as stuck).
        bool healthy = speed > 6f && !backwards && Mathf.Abs(Lateral) < line.HalfWidthAt(ProgressOnLine) + 2f;
        if (healthy) stuckTotal = 0f;
        else if (slow || backwards || stuckTotal > 0f) stuckTotal += dt;
        // Still stuck at 6 s: back to the last checkpoint (not in front of the player's camera unless it drags on).
        if (stuckTotal > 6f && (CameraFar() || stuckTotal > 10f)) { LastRecovery = "stuck"; TeleportToLine(); return true; }
        if (slowTimer > 2.5f)
        {
            slowTimer = 0f;
            // Steer opposite to where we want to go, so the nose swings toward the track.
            Vector3 local = transform.InverseTransformPoint(line.PointAtDistance(ProgressOnLine + 10f));
            reverseSteer = local.x > 0f ? -1f : 1f;
            reverseTimer = 1.2f;
            Reversals++;
            return true;
        }
        return false;
    }

    bool CameraFar()
    {
        var cam = Camera.main;
        return !cam || (cam.transform.position - transform.position).sqrMagnitude > 40f * 40f;
    }

    public void TeleportToLine()
    {
        if (manager && racer && racer.Laps && racer.Laps.LastPassed)
        {
            // Same rule as the player: back to the last checkpoint passed, so no gate is ever skipped.
            manager.ResetRacer(racer);
            ResetState();
            return;
        }
        float d = ProgressOnLine;
        for (int tries = 0; tries < 6; tries++)
        {
            Vector3 p = line.PointAtDistance(d);
            bool clear = true;
            foreach (var o in others)
                if (o && (o.transform.position - p).sqrMagnitude < 7f * 7f) { clear = false; break; }
            if (clear) break;
            d -= 8f;
        }
        car.Teleport(line.PointAtDistance(d) + Vector3.up * 0.6f, Quaternion.LookRotation(line.TangentAt(d)));
        ResetState();
    }

    /// <summary>FIX-OOB: OutOfBounds put this car back on the line; clear the recovery timers.</summary>
    public void AfterExternalReset() => ResetState();

    void ResetState()
    {
        hint = -1; nextCorner = -1; RolledThisCorner = false;
        lostTimer = 0f; flipTimer = 0f; slowTimer = 0f; stuckTotal = 0f; reverseTimer = 0f;
        avoidOffset = 0f; offset = 0f; steerOut = 0f; lastThrottle = 0f;
        mistakeUntil = -1f; mistakeSpeed = 1f; wobbleTimer = 0f;
        Recoveries++;
    }
}
