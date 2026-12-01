using Unity.Cinemachine;
using UnityEngine;

// D4 chase-camera feel (RESEARCH_RACING_POLISH #4, GAME_DESIGN_PLAN §5). A CinemachineExtension on the Chase Cam, so it runs
// inside the camera pipeline at whatever time the brain updates (SmartUpdate follows the interpolated Rigidbody):
//   pre-pipeline : FollowOffset (distance/height by speed + accel lag + nitro pull-back), RotationComposer.TargetOffset
//                  (look into the corner: yaw rate + steer sideways, speed × lead time forward), FOV (curve + nitro + kick
//                  + the player's FOV offset), Perlin amplitude/frequency (speed, nitro, curbs) × the shake setting;
//   Body stage   : wall guard: a spherecast from a pivot above the car to the camera; pulls in on static colliders only
//                  (no layers exist, so any collider with an attachedRigidbody — every car — is ignored), never closer than
//                  guardMinDistance (rises instead), eases back out over guardRelease;
//   Finalize     : roll (Lens.Dutch) toward lateral g, ≤ maxRoll.
// Landing and curb impulses go out through the player's CinemachineImpulseSource (the one ImpactFX uses).
// It replaces ChaseCamFX's FOV (ChaseCamFX is disabled in Awake when ownFov); CameraController.Next()/Bind() are untouched:
// the car comes from the parent CameraController every frame. Allocation-free per frame.
[RequireComponent(typeof(CinemachineCamera))]
[AddComponentMenu("Sunscar Run/Chase Cam Feel")]
public class ChaseCamFeel : CinemachineExtension
{
    public CameraFeelProfile profile;
    [Tooltip("Own the lens FOV (disables ChaseCamFX on this camera)")]
    public bool ownFov = true;
    public RaceManager loop;

    // ---- read by tests / HUD ----
    /// <summary>The distance the speed curves ask for right now (m), before the wall guard.</summary>
    public float ConfiguredDistance { get; private set; }
    /// <summary>Distance from the guard pivot to the camera after the wall guard (m).</summary>
    public float GuardedDistance { get; private set; }
    public bool WallPulled { get; private set; }
    public Vector3 Lead => lead;
    public float Roll => roll;
    public float Amplitude { get; private set; }
    public float Fov { get; private set; }
    public int Landings { get; private set; }
    /// <summary>A wheel is on a curb above curbMinKmh this frame (curb shake is on).</summary>
    public bool OnCurbNow { get; private set; }
    /// <summary>Boost share of the amplitude this frame (before the shake setting).</summary>
    public float NitroAmplitude { get; private set; }
    public int CurbBumps { get; private set; }

    CameraController ctl;
    CarController car;
    Rigidbody rb;
    CinemachineImpulseSource impulse;
    CinemachineFollow follow;
    CinemachineRotationComposer composer;
    CinemachineBasicMultiChannelPerlin perlin;
    ChaseCamFX legacy;
    Vector3 lead;
    float dist, hgt, roll, fov = -1f, kick, airTime, airVy, accel, lastSpeed, guardDist = -1f;
    bool wasGrounded = true, wasOnCurb, subscribed;
    readonly RaycastHit[] hits = new RaycastHit[8];
    static readonly System.Collections.Generic.Dictionary<Collider, bool> curbCache = new System.Collections.Generic.Dictionary<Collider, bool>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache()
    {
        curbCache.Clear();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoad;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoad;
    }
    static void OnLoad(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => curbCache.Clear();

    protected override void Awake()
    {
        base.Awake();
        follow = GetComponent<CinemachineFollow>();
        composer = GetComponent<CinemachineRotationComposer>();
        perlin = GetComponent<CinemachineBasicMultiChannelPerlin>();
        ctl = GetComponentInParent<CameraController>();
        legacy = GetComponent<ChaseCamFX>();
        if (ownFov && legacy) legacy.enabled = false;
        if (follow) { dist = -follow.FollowOffset.z; hgt = follow.FollowOffset.y; }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        Subscribe(true);
    }

    void OnDisable() => Subscribe(false);

    void Start()
    {
        if (!loop) loop = FindFirstObjectByType<RaceManager>();
        Subscribe(true);
    }

    void Subscribe(bool on)
    {
        if (!loop || subscribed == on) return;
        if (on) { loop.CheckpointPassed += OnCheckpoint; loop.LapCompleted += OnLap; }
        else { loop.CheckpointPassed -= OnCheckpoint; loop.LapCompleted -= OnLap; }
        subscribed = on;
    }

    void OnCheckpoint(int _) => kick = 1f;
    void OnLap(int a, float b) => kick = 1.6f;

    void SyncCar()
    {
        var c = ctl ? ctl.car : null;
        if (c == car) return;
        car = c;
        rb = car ? car.GetComponent<Rigidbody>() : null;
        impulse = car ? car.GetComponent<CinemachineImpulseSource>() : null;
        lastSpeed = car ? car.Speed : 0f;
        guardDist = -1f;
    }

    public override void PrePipelineMutateCameraStateCallback(CinemachineVirtualCameraBase vcam, ref CameraState state, float deltaTime)
    {
        SyncCar();
        var p = CameraFeelProfile.OrDefault(profile);
        bool reset = deltaTime < 0f || !vcam.PreviousStateIsValid;
        float dt = reset ? 0f : deltaTime;
        float kmh = car ? car.SpeedKmh : 0f;
        float s01 = car ? car.Speed01 : 0f;
        float boost = car && car.Nitro ? car.Nitro.Boost01 : 0f;

        // forward acceleration (smoothed) for the distance lag
        if (car && dt > 0f)
        {
            float a = (car.Speed - lastSpeed) / dt;
            accel = Mathf.Lerp(accel, a, 1f - Mathf.Exp(-4f * dt));
        }
        lastSpeed = car ? car.Speed : 0f;

        // ---- framing: distance / height ----
        float wantDist = p.distance.Evaluate(kmh) + p.nitroPullBack * boost + Mathf.Clamp(accel * p.accelLag, -p.accelLagMax, p.accelLagMax);
        float wantHgt = p.height.Evaluate(kmh);
        ConfiguredDistance = p.distance.Evaluate(kmh) + p.nitroPullBack * boost;
        float kf = reset ? 1f : 1f - Mathf.Exp(-p.framingSmoothing * dt);
        dist = Mathf.Lerp(dist, wantDist, kf);
        hgt = Mathf.Lerp(hgt, wantHgt, kf);
        if (follow) follow.FollowOffset = new Vector3(0f, hgt, -dist);

        // ---- look into the corner ----
        float yawRate = rb ? Vector3.Dot(rb.angularVelocity, car.transform.up) : 0f;
        float side = Mathf.Clamp(yawRate * p.yawLead + (car ? car.SteerInput : 0f) * p.steerLead * s01, -p.maxSideLead, p.maxSideLead);
        float fwd = Mathf.Min(Mathf.Max(0f, car ? car.Speed : 0f) * p.forwardLeadTime, p.maxForwardLead);
        var wantLead = new Vector3(side, 0f, fwd);
        lead = reset ? wantLead : Vector3.Lerp(lead, wantLead, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, p.leadSmoothing)));
        if (composer) composer.TargetOffset = lead;

        // ---- roll toward lateral g (yaw rate × speed) ----
        float latG = car ? yawRate * car.Speed / 9.81f : 0f;
        float wantRoll = Mathf.Clamp(-latG * p.rollPerG, -p.maxRoll, p.maxRoll);
        roll = reset ? wantRoll : Mathf.Lerp(roll, wantRoll, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, p.rollSmoothing)));

        // ---- FOV ----
        if (ownFov)
        {
            kick = Mathf.MoveTowards(kick, 0f, dt * 2.5f);
            float nitroFov = car && car.config ? car.config.nitroFov : p.nitroFov;
            float target = p.fov.Evaluate(kmh) + nitroFov * boost + p.kickFov * kick + CameraFeelProfile.FovOffset;
            fov = fov < 0f || reset ? target : Mathf.Lerp(fov, target, 1f - Mathf.Exp(-p.fovSmoothing * dt));
            state.Lens.FieldOfView = fov;
            Fov = fov;
        }

        // ---- shake + impulses ----
        bool onCurb = car && kmh > p.curbMinKmh && OnCurb(car);
        OnCurbNow = onCurb; NitroAmplitude = p.nitroShake * boost;
        float amp = p.shakeAmplitude.Evaluate(kmh) + p.nitroShake * boost + (onCurb ? p.curbShake : 0f);
        Amplitude = amp * CameraFeelProfile.ShakeSetting;
        if (perlin)
        {
            perlin.AmplitudeGain = Amplitude;
            perlin.FrequencyGain = p.shakeFrequency.Evaluate(kmh) * (onCurb ? p.curbFrequencyMul : 1f);
        }
        if (car && !reset) Impulses(p, onCurb, dt);
        wasOnCurb = onCurb;
    }

    void Impulses(CameraFeelProfile p, bool onCurb, float dt)
    {
        bool grounded = car.Grounded;
        if (!grounded)
        {
            airTime += dt;
            if (rb) airVy = Mathf.Max(airVy, -rb.linearVelocity.y);   // fastest fall while airborne = touchdown speed
        }
        else
        {
            if (!wasGrounded && airTime >= p.landingMinAir && airVy > p.landingMinVy)
                Fire(Mathf.Min(p.landingMaxForce, (airVy - p.landingMinVy) * p.landingForcePerMps + 0.1f), p, true);
            airTime = 0f; airVy = 0f;
        }
        wasGrounded = grounded;
        if (onCurb && !wasOnCurb) Fire(p.curbHitForce, p, false);
    }

    void Fire(float force, CameraFeelProfile p, bool landing)
    {
        float f = force * CameraFeelProfile.ShakeSetting;
        if (landing) Landings++; else CurbBumps++;
        if (impulse && f > 0.001f) impulse.GenerateImpulseWithVelocity(new Vector3(0f, -f, 0f));
    }

    static bool OnCurb(CarController c)
    {
        var ws = c.wheels;
        for (int i = 0; i < ws.Length; i++)
        {
            var w = ws[i];
            if (!w || !w.GetGroundHit(out var hit) || !hit.collider) continue;
            if (!curbCache.TryGetValue(hit.collider, out bool curb))
            {
                curb = hit.collider.name.IndexOf("Curb", System.StringComparison.OrdinalIgnoreCase) >= 0;
                curbCache[hit.collider] = curb;
            }
            if (curb) return true;
        }
        return false;
    }

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        var p = CameraFeelProfile.OrDefault(profile);
        if (stage == CinemachineCore.Stage.Body) Guard(p, ref state, deltaTime < 0f || !vcam.PreviousStateIsValid ? -1f : deltaTime);
        else if (stage == CinemachineCore.Stage.Finalize) state.Lens.Dutch += roll;
    }

    // Spherecast pivot → camera against static geometry; returns the corrected position through state.PositionCorrection.
    void Guard(CameraFeelProfile p, ref CameraState state, float dt)
    {
        WallPulled = false;
        Vector3 cam = state.GetCorrectedPosition();
        if (!car || !p.wallGuard) { GuardedDistance = car ? (cam - Pivot(p)).magnitude : 0f; return; }
        Vector3 pivot = Pivot(p);
        Vector3 d = cam - pivot;
        float full = d.magnitude;
        if (full < 1e-3f) return;
        Vector3 dir = d / full;
        float allowed = full;
        int n = Physics.SphereCastNonAlloc(pivot, p.guardRadius, dir, hits, full, p.guardMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var h = hits[i];
            if (!h.collider || h.collider.attachedRigidbody) continue;   // cars (and anything dynamic) never push the camera
            if (h.collider.gameObject.layer == 2) continue;                // FIX-OOB catch fences (invisible) never push the camera
            if (h.distance <= 0f) continue;                               // sphere started inside: the pivot is in geometry
            allowed = Mathf.Min(allowed, Mathf.Max(0f, h.distance - p.guardMargin));
        }
        // pull in at once, ease back out
        if (guardDist < 0f || dt < 0f || allowed <= guardDist) guardDist = allowed;
        else guardDist = Mathf.Lerp(guardDist, allowed, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, p.guardRelease)));
        float use = Mathf.Min(full, guardDist);
        float lift = 0f;
        if (use < p.guardMinDistance) { lift = (p.guardMinDistance - use) * p.guardLift; use = Mathf.Min(full, p.guardMinDistance); }
        if (use < full - 1e-3f || lift > 0f)
        {
            Vector3 target = pivot + dir * use + state.ReferenceUp * lift;
            state.PositionCorrection += target - cam;
            WallPulled = true;
        }
        GuardedDistance = use;
    }

    Vector3 Pivot(CameraFeelProfile p) => car.transform.position + car.transform.up * p.guardPivotHeight;
}
