using System.Collections.Generic;
using UnityEngine;

// Drives a CarController through its external-input override.
// Steering: pure pursuit toward a point ahead on the racing line (lookahead grows with speed).
// Speed: the lowest curvature-limited speed over the braking horizon, discounted by distance
// (v² = v_target² + 2·decel·d), then a simple throttle/brake controller.
// Also: side-step around nearby cars, reverse out when stuck, teleport back when lost/flipped,
// and the occasional small mistake. Drives while RaceManager says this racer is racing (the AI keep
// going after the player finishes and stop at their own finish). Resets go through RaceManager.ResetRacer.
[RequireComponent(typeof(CarController))]
public class AIDriver : MonoBehaviour
{
    public AIDriverProfile profile = new AIDriverProfile();
    public RacingLine line;
    public RaceManager manager;
    [Tooltip("Preferred lateral offset from the line (m, + = right). Spreads the pack out.")]
    public float laneBias;

    [Header("Tuning")]
    public float wheelbase = 2.46f;
    public float minLookahead = 7f, maxLookahead = 32f, lookaheadPerMps = 0.55f;
    public float horizonExtra = 25f;     // scan this far past the braking distance
    public float scanStep = 4f;
    [Tooltip("Profile lateral g is what the driver dares; this maps it onto what this car's tyres hold. Set in Start from " +
             "VehicleConfig.aiGripG (Verify.Skidpad): calibration = aiGripG / ReferenceProfileG")]
    public float gripCalibration = 0.88f;
    // B1 tuned 0.88 against a car holding ~1.2 g, i.e. the Ace's ~1.36 g maps onto the car's limit.
    const float ReferenceProfileG = 1.2f / 0.88f;

    // ---- state (read by tests / debug) ----
    public bool Driving { get; private set; }
    public float ProgressOnLine { get; private set; }
    public float TargetSpeed { get; private set; }
    public float Lateral { get; private set; }
    public int Recoveries { get; private set; }
    public int Reversals { get; private set; }

    CarController car;
    Racer racer;
    Rigidbody rb;
    readonly List<CarController> others = new List<CarController>();
    int hint = -1;
    float startDelay, offset, avoidOffset, stuckTimer, reverseTimer, lostTimer;
    float mistakeTimer, mistakeSteer, mistakeSpeed = 1f;
    float reverseSteer;
    float stuckCountWindow; int stuckCount;
    System.Random rng;

    void Awake()
    {
        car = GetComponent<CarController>();
        racer = GetComponent<Racer>();
        rb = GetComponent<Rigidbody>();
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
        if (car.config && car.config.aiGripG > 0.1f) gripCalibration = car.config.aiGripG / ReferenceProfileG;
        // Start from the grid lane we're actually in, then drift toward laneBias.
        if (line && line.Count >= 3)
        {
            ProgressOnLine = line.Progress(transform.position, ref hint);
            offset = Mathf.Clamp(line.LateralOffset(transform.position, ProgressOnLine), -(line.halfWidth - 2f), line.halfWidth - 2f);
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
        if (!manager) return;
        manager.StateChanged -= OnState;
        manager.RacerFinished -= OnRacerFinished;
    }

    void OnRacerFinished(Racer r, int position) { if (r == racer) OnState(manager.State); }

    void OnState(RaceState s)
    {
        bool drive = racer ? manager.IsRacing(racer) : s == RaceState.Running;
        if (drive && !Driving) startDelay = profile.reactionTime * (0.7f + 0.6f * (float)rng.NextDouble());
        Driving = drive;
        car.InputEnabled = drive;
        if (!drive) { car.externalThrottle = 0f; car.externalSteer = 0f; car.externalHandbrake = false; }
    }

    void FixedUpdate()
    {
        if (!line || line.Count < 3) return;
        float dt = Time.fixedDeltaTime;
        Vector3 pos = transform.position;
        ProgressOnLine = line.Progress(pos, ref hint);
        Lateral = line.LateralOffset(pos, ProgressOnLine);
        if (!Driving) return;

        if (startDelay > 0f) { startDelay -= dt; car.externalThrottle = 0f; car.externalSteer = 0f; return; }

        float v = car.Speed;
        float speed = Mathf.Abs(v);

        if (Recover(dt, speed)) return;

        float ld = Mathf.Clamp(minLookahead + speed * lookaheadPerMps, minLookahead, maxLookahead);

        // ---- avoidance: side-step cars ahead in our lane ----
        float followCap = float.MaxValue;
        float wantAvoid = 0f;
        Vector3 fwd = transform.forward;
        Vector3 right = transform.right;
        float followGap = Mathf.Lerp(14f, 7f, profile.aggression);
        foreach (var o in others)
        {
            if (!o) continue;
            Vector3 rel = o.transform.position - pos;
            float ahead = Vector3.Dot(rel, fwd);
            if (ahead < -2f || ahead > 28f) continue;
            float side = Vector3.Dot(rel, right);
            if (Mathf.Abs(side) > 3.6f) continue;
            float closing = speed - o.Speed;
            // Pass on the side with more room, biased away from the other car.
            float roomRight = line.halfWidth - 1.5f - Lateral, roomLeft = line.halfWidth - 1.5f + Lateral;
            float dir = side > 0.3f ? -1f : side < -0.3f ? 1f : (roomRight >= roomLeft ? 1f : -1f);
            float swing = Mathf.Lerp(2.8f, 4.2f, profile.aggression) * (1f - Mathf.Clamp01((ahead - 4f) / 24f) * 0.5f);
            if (Mathf.Abs(wantAvoid) < swing) wantAvoid = dir * swing;
            // Too close and not yet beside them: hold their speed.
            if (ahead > 0f && ahead < followGap && Mathf.Abs(side) < 2.4f && closing > 0f)
                followCap = Mathf.Min(followCap, Mathf.Max(0f, o.Speed - 1f + (ahead - followGap * 0.5f) * 0.4f));
        }
        float react = 1f / Mathf.Max(0.05f, profile.reactionTime);
        avoidOffset = Mathf.MoveTowards(avoidOffset, wantAvoid, 6f * Mathf.Min(react, 6f) * dt * 0.5f);
        // Stay well inside the road; leave less room to the outside in tight corners.
        float edge = line.halfWidth - 2.5f - Mathf.Clamp01(line.CurvatureAt(ProgressOnLine + ld * 0.5f) * 25f) * 2f;
        float targetOffset = Mathf.Clamp(laneBias + avoidOffset, -edge, edge);
        offset = Mathf.MoveTowards(offset, targetOffset, (Mathf.Abs(wantAvoid) > 0f ? 3f : 1f) * dt);

        // ---- steering: pure pursuit ----
        float aimD = ProgressOnLine + ld;
        Vector3 aim = line.PointAtDistance(aimD) + line.RightAt(aimD) * offset;
        Vector3 local = transform.InverseTransformPoint(aim);
        float alpha = Mathf.Atan2(local.x, Mathf.Max(0.5f, local.z));
        if (local.z < 0f) alpha = Mathf.Sign(local.x) * Mathf.PI * 0.5f; // target behind: full lock toward it
        float steerDeg = Mathf.Atan2(2f * wheelbase * Mathf.Sin(alpha), Mathf.Max(1f, local.magnitude)) * Mathf.Rad2Deg;
        float maxSteer = car.MaxSteerAngle;
        float steer = Mathf.Clamp(steerDeg / maxSteer, -1f, 1f);

        // ---- target speed: corner limits, discounted by braking distance ----
        float latG = profile.LateralG * gripCalibration, decel = profile.PlannedDecel;
        float horizon = speed * speed / (2f * decel) + horizonExtra;
        float target = car.topSpeed;
        for (float d = 0f; d <= horizon; d += scanStep)
        {
            float vc = line.MaxSpeedAt(ProgressOnLine + d, latG, car.topSpeed);
            target = Mathf.Min(target, Mathf.Sqrt(vc * vc + 2f * decel * d));
        }
        // Off the racing surface: grip is lower, so slow a bit and get back.
        float trackErr = Mathf.Abs(Lateral - offset);
        if (trackErr > line.halfWidth) target *= 0.75f;
        else if (trackErr > 3f) target *= Mathf.Lerp(1f, 0.85f, (trackErr - 3f) / 4f); // understeering: ease off
        target = Mathf.Min(target, followCap);

        // ---- mistakes: brief overshoot and a wobble ----
        mistakeTimer -= dt;
        if (mistakeTimer <= 0f)
        {
            mistakeSteer = 0f; mistakeSpeed = 1f;
            if (rng.NextDouble() < profile.mistakeChance * dt)
            {
                mistakeTimer = 0.5f + (float)rng.NextDouble() * 0.7f;
                mistakeSteer = ((float)rng.NextDouble() - 0.5f) * 0.35f;
                mistakeSpeed = 1.06f + (float)rng.NextDouble() * 0.08f;
            }
        }
        target *= mistakeSpeed;
        steer = Mathf.Clamp(steer + mistakeSteer, -1f, 1f);
        TargetSpeed = target;

        // ---- throttle / brake ----
        float err = target - v;
        float throttle;
        if (err > 0.5f) throttle = Mathf.Clamp01(0.35f + err * 0.25f);
        else if (err > -1.2f) throttle = Mathf.Clamp01(0.25f + err * 0.2f);   // hold speed
        else throttle = -Mathf.Clamp(-err * 0.22f, 0.25f, 1f);               // brake
        // Ease off when steering hard at speed (saves the tyres for turning).
        if (throttle > 0f) throttle *= 1f - 0.4f * Mathf.Abs(steer) * car.Speed01;

        car.externalThrottle = throttle;
        car.externalSteer = steer;
        car.externalHandbrake = false;
    }

    // Returns true while a recovery manoeuvre owns the controls.
    bool Recover(float dt, float speed)
    {
        // Reversing out of a wall: opposite lock, back up.
        if (reverseTimer > 0f)
        {
            reverseTimer -= dt;
            car.externalThrottle = -1f;
            car.externalSteer = reverseSteer;
            car.externalHandbrake = false;
            return true;
        }

        // Lost (far off the line), flipped or fallen: put back on the line.
        bool lost = Mathf.Abs(Lateral) > 25f || car.Flipped;
        lostTimer = lost ? lostTimer + dt : 0f;
        if (lostTimer > 3f || transform.position.y < -20f) { TeleportToLine(); return true; }

        // Stuck: throttle on, not moving.
        bool pushing = car.externalThrottle > 0.3f && speed < 2f;
        stuckTimer = pushing ? stuckTimer + dt : 0f;
        stuckCountWindow -= dt;
        if (stuckCountWindow <= 0f) stuckCount = 0;
        if (stuckTimer > 2f)
        {
            stuckTimer = 0f;
            stuckCount++; stuckCountWindow = 12f;
            if (stuckCount >= 3) { TeleportToLine(); stuckCount = 0; return true; }
            // Steer opposite to where we want to go, so the nose swings toward the track.
            float aimD = ProgressOnLine + 10f;
            Vector3 local = transform.InverseTransformPoint(line.PointAtDistance(aimD));
            reverseSteer = local.x > 0f ? -1f : 1f;
            reverseTimer = 1.1f;
            Reversals++;
            return true;
        }
        return false;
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
        // Don't land on top of someone: step back until the spot is clear.
        for (int tries = 0; tries < 6; tries++)
        {
            Vector3 p = line.PointAtDistance(d);
            bool clear = true;
            foreach (var o in others)
                if (o && (o.transform.position - p).sqrMagnitude < 7f * 7f) { clear = false; break; }
            if (clear) break;
            d -= 8f;
        }
        Vector3 at = line.PointAtDistance(d) + Vector3.up * 0.6f;
        car.Teleport(at, Quaternion.LookRotation(line.TangentAt(d)));
        ResetState();
    }

    void ResetState()
    {
        hint = -1;
        lostTimer = 0f; stuckTimer = 0f; reverseTimer = 0f;
        avoidOffset = 0f; offset = 0f;
        Recoveries++;
    }
}
