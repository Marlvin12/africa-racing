using UnityEngine;

// GT car on Unity's built-in WheelCollider (PhysX vehicle wheels), set up the standard way:
// explicit low centre of mass, tyre force near CoM height (forceAppPointDistance), anti-roll
// bars per axle, speed² downforce, vehicle sub-steps, speed-sensitive steering, and
// traction/stability assists. Public API is what RaceManager / HUD / audio / camera read.
[RequireComponent(typeof(Rigidbody))]
public class CarController : MonoBehaviour
{
    [Tooltip("Tuning source; ApplyConfig() copies it onto this controller, the Rigidbody and the WheelColliders")]
    public VehicleConfig config;

    [Header("Wheels: FL, FR, RL, RR")]
    public WheelCollider[] wheels = new WheelCollider[4];
    public Transform[] wheelVisuals = new Transform[4];   // hub pivots of the model's wheels
    public float wheelRadius = 0.34f;
    [Tooltip("Hub centres at rest, in the car root's local space (set by the scene builder)")]
    public Vector3[] hubRestLocal = new Vector3[4];

    [Header("Mass")]
    public Vector3 centerOfMass = new Vector3(0f, 0.3f, 0.1f); // local, root is at ground level

    [Header("Drive")]
    public float topSpeed = 64.5f;          // reference vmax (m/s): AI cap, Speed01, surface cap base
    [Range(0f, 1f)] public float rearBias = 0.7f;
    public float brakeTorque = 1300f;       // average per wheel (front 1560 / rear 1040 at 60/40): 100-0 in ~34 m
    [Range(0f, 1f)] public float frontBrakeShare = 0.6f;
    [Tooltip("ABS-lite: a wheel whose forward slip is below -absSlip gets its brake scaled by absRelease")]
    public float absSlip = 0.35f;           // just under the forward-friction extremum (0.4)
    public float absRelease = 0.35f;
    public bool abs = true;
    [Tooltip("D6 assist: traction control on this car (AND-ed with VehicleConfig.tcs). AssistSettings sets it on the player.")]
    public bool tractionControl = true;
    [Tooltip("D6 assist: counter-steer + yaw-damping strength, 0 = off (VehicleConfig.stabiliser must be on)")]
    [Range(0f, 1f)] public float stabiliserScale = 1f;
    public float handbrakeTorque = 5000f;   // rear wheels
    public float reverseSpeed = 9.5f;
    public float coastBrake = 120f;         // engine braking per wheel when off throttle

    [Header("Steering")]
    public float maxSteerLow = 30f;
    public float maxSteerHigh = 8f;
    public float steerSpeed = 4f;           // toward the input, per second (keyboard smoothing)

    [Header("Stability")]
    public float antiRoll = 9000f;          // N per unit of travel difference, per axle
    public float downforce = 2.0f;          // N per (m/s)²
    [Tooltip("Rear sideways stiffness multiplier while the handbrake is held")]
    public float driftRearStiffness = 0.45f;
    [Tooltip("Traction control: cut drive when a wheel's forward slip exceeds this")]
    public float tractionSlip = 0.25f;

    [Header("Feel")]
    public Transform bodyVisual;
    public ParticleSystem dust;
    public float maxDustRate = 70f;

    // ---- public state ----
    public bool InputEnabled { get; set; }
    public float Speed => rb ? Vector3.Dot(rb.linearVelocity, transform.forward) : 0f;
    public float SpeedKmh => Mathf.Abs(Speed) * 3.6f;
    public float Speed01 => Mathf.Clamp01(Mathf.Abs(Speed) / topSpeed);
    public float Throttle { get; private set; }
    public bool Grounded { get; private set; }
    public bool Drifting { get; private set; }
    public bool AbsActive { get; private set; }
    public bool TcsActive { get; private set; }
    public bool StabiliserActive { get; private set; }
    /// <summary>Slip angle β between heading and velocity (deg, signed: + = velocity to the car's right).</summary>
    public float SlipAngleDeg { get; private set; }
    /// <summary>Engine + gearbox (Gear, Rpm, Rpm01, Shifted, Automatic, ShiftUp/ShiftDown). Created in Awake.</summary>
    public Drivetrain Drivetrain { get; private set; }
    public int Gear => Drivetrain != null ? Drivetrain.Gear : 1;
    public float Rpm => Drivetrain != null ? Drivetrain.Rpm : 0f;
    public float Rpm01 => Drivetrain != null ? Drivetrain.Rpm01 : 0f;
    /// <summary>Speed-sensitive full-lock angle (deg) at the current speed.</summary>
    public float MaxSteerAngle => MaxSteerAt(Mathf.Abs(Speed));
    /// <summary>Smoothed steering input, -1 (left) .. +1 (right).</summary>
    public float SteerInput => GripSteer ? Mathf.Clamp(steerDeg / Mathf.Max(0.5f, lastSteer.capDeg), -1f, 1f) : steer;
    /// <summary>PH1: front-wheel angle actually applied (deg, + right).</summary>
    public float SteerAngleDeg { get; private set; }
    /// <summary>PH1: front-axle slip angle (deg), the driver is catching a slide, oversteer measure (rad/s).</summary>
    public float FrontSlipDeg => lastSteer.betaFrontDeg;
    public bool Catching => lastSteer.catching;
    public float Oversteer { get; private set; }
    public float WheelbaseM => wheelbaseM;
    bool GripSteer => cfg && cfg.steerModel == SteerModel.GripLimited;
    public bool Flipped => Vector3.Dot(transform.up, Vector3.up) < 0.3f;
    /// <summary>SUNSCAR BOOST (T13), when the car has one.</summary>
    public NitroSystem Nitro { get; private set; }

    // External input override (tests, scripted drivers, future network input).
    public bool useExternalInput;
    public float externalThrottle, externalSteer;
    public bool externalHandbrake;
    [Tooltip("PH1 tests: which device's steering rates the external input uses (None = the AI's normalised slew)")]
    public DriverInput.Source externalSteerSource = DriverInput.Source.None;
    [Tooltip("External gear request: +1 = up, -1 = down; consumed (reset to 0) on the next physics step. Switches to manual.")]
    public int externalShift;

    int pendingShift;   // keyboard / gamepad shift edges collected in Update, applied in FixedUpdate

    DriverInput driver;
    /// <summary>D6: the player's Input System reader (added on first use; AI and tests use the external input instead).</summary>
    public DriverInput Driver
    {
        get
        {
            if (!driver) { driver = GetComponent<DriverInput>(); if (!driver) driver = gameObject.AddComponent<DriverInput>(); }
            return driver;
        }
    }

    Rigidbody rb;
    VehicleConfig cfg;   // config, or a default instance when none is assigned
    float steer, handbrakeBlend;
    float steerDeg, wheelbaseM = 2.46f, cgToFrontM = 1.2f;   // PH1
    SteeringModel.Result lastSteer;
    static readonly System.Collections.Generic.Dictionary<Collider, Surface> surfaceCache =
        new System.Collections.Generic.Dictionary<Collider, Surface>();
    readonly float[] baseSideStiffness = new float[4];
    readonly float[] baseFwdStiffness = new float[4];
    Surface lastSurface;
    /// <summary>Surface under the car at the last ground probe (B16: dust tint).</summary>
    public Surface LastSurface => lastSurface;

    void Awake()
    {
        CarGlass.Fix(gameObject);
        if (config) ApplyConfig();
        cfg = config ? config : ScriptableObject.CreateInstance<VehicleConfig>();
        Drivetrain = new Drivetrain(cfg, wheels[0] ? wheels[0].radius : wheelRadius);
        rb = GetComponent<Rigidbody>();
        Nitro = GetComponent<NitroSystem>();
        rb.centerOfMass = centerOfMass;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        for (int i = 0; i < 4; i++)
        {
            baseSideStiffness[i] = wheels[i].sidewaysFriction.stiffness;
            baseFwdStiffness[i] = wheels[i].forwardFriction.stiffness;
        }
        // PH1: geometry for the steering model, measured from the colliders (root-local z)
        if (wheels[0] && wheels[2])
        {
            float zf = transform.InverseTransformPoint((wheels[0].transform.position + wheels[1].transform.position) * 0.5f).z;
            float zr = transform.InverseTransformPoint((wheels[2].transform.position + wheels[3].transform.position) * 0.5f).z;
            if (zf - zr > 1.5f && zf - zr < 4.5f) { wheelbaseM = zf - zr; cgToFrontM = zf - centerOfMass.z; }
        }
        if (cfg.wheelbase > 0f) wheelbaseM = cfg.wheelbase;
        // More sub-steps at low speed (below 5 m/s) keeps the wheels stable.
        wheels[0].ConfigureVehicleSubsteps(5f, 12, 15);
    }

    // Copy every tuning number from config (also called by the scene builder so the saved scene matches).
    public void ApplyConfig()
    {
        if (!config) return;
        var c = config;
        centerOfMass = c.centerOfMass;
        topSpeed = c.topSpeed; rearBias = c.rearBias;
        reverseSpeed = c.reverseSpeed; coastBrake = c.coastBrake;
        brakeTorque = c.brakeTorque; frontBrakeShare = c.frontBrakeShare;
        abs = c.abs; absSlip = c.absSlip; absRelease = c.absRelease;
        handbrakeTorque = c.handbrakeTorque; tractionSlip = c.tractionSlip;
        maxSteerLow = c.maxSteerLow; maxSteerHigh = c.maxSteerHigh; steerSpeed = c.steerSpeed;
        antiRoll = c.antiRoll; downforce = c.downforce; driftRearStiffness = c.driftRearStiffness;

        var body = GetComponent<Rigidbody>();
        body.mass = c.mass;
        body.angularDamping = c.angularDamping;
        body.centerOfMass = c.centerOfMass;

        foreach (var w in wheels)
        {
            if (!w) continue;
            w.mass = c.wheelMass;
            w.wheelDampingRate = c.wheelDampingRate;
            w.suspensionDistance = c.travel;
            w.forceAppPointDistance = c.forceAppPointDistance;
            w.suspensionSpring = new JointSpring { spring = c.spring, damper = c.damper, targetPosition = c.targetPosition };
            w.forwardFriction = c.forwardFriction.ToWheelFriction();
            w.sidewaysFriction = c.sidewaysFriction.ToWheelFriction();
        }
    }

    void ReadInput(out float throttle, out float steerIn, out bool handbrake)
    {
        if (useExternalInput)
        {
            throttle = externalThrottle; steerIn = externalSteer; handbrake = externalHandbrake;
            return;
        }
        var d = Driver;   // D6: SunscarInput Driving map (curve, assists, hold/toggle) via DriverInput
        throttle = d.Throttle - d.Brake;
        steerIn = d.Steer;
        handbrake = d.Handbrake;
        throttle = Mathf.Clamp(throttle, -1f, 1f);
        steerIn = Mathf.Clamp(steerIn, -1f, 1f);
    }

    public float MaxSteerAt(float speed) => GripSteer
        ? SteeringModel.AvailableDeg(speed, wheelbaseM, cfg.steerAssistLateralG, cfg.steerSlipSurplusDeg, maxSteerLow)
        : Mathf.Lerp(maxSteerLow, maxSteerHigh, Mathf.Pow(Mathf.Clamp01(speed / Mathf.Max(1f, cfg ? cfg.steerHighSpeed : 50f)), cfg ? cfg.steerSpeedExponent : 0.8f));

    // The cache is keyed by Collider; a scene (re)load destroys them all, so drop the stale keys then.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void HookSurfaceCacheReset()
    {
        surfaceCache.Clear();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= ClearSurfaceCache;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += ClearSurfaceCache;
    }

    static void ClearSurfaceCache(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode mode) => surfaceCache.Clear();

    /// <summary>Entries in the shared Collider → Surface cache (cleared on every scene load).</summary>
    public static int SurfaceCacheCount => surfaceCache.Count;

    static Surface SurfaceOf(Collider col)
    {
        if (!surfaceCache.TryGetValue(col, out var s))
        {
            s = col.GetComponentInParent<Surface>();
            surfaceCache[col] = s;
        }
        return s;
    }

    void FixedUpdate()
    {
        float throttle = 0f, steerIn = 0f; bool handbrake = false;
        if (InputEnabled) ReadInput(out throttle, out steerIn, out handbrake);
        Throttle = throttle;

        float dt = Time.fixedDeltaTime;
        float fwd = Speed;
        float kmh = Mathf.Abs(fwd) * 3.6f;

        // Slip angle β (velocity vs heading, ground plane)
        Vector3 vFlat = Vector3.ProjectOnPlane(rb.linearVelocity, transform.up);
        SlipAngleDeg = vFlat.magnitude > 3f ? Vector3.SignedAngle(transform.forward, vFlat, transform.up) : 0f;
        if (fwd < 0f) SlipAngleDeg = 0f;

        // Handbrake: on above handbrakeMinSpeed; on release the rear grip ramps back over handbrakeReleaseTime.
        bool hbActive = handbrake && kmh > cfg.handbrakeMinSpeedKmh;
        handbrakeBlend = hbActive ? 1f : Mathf.MoveTowards(handbrakeBlend, 0f, dt / Mathf.Max(0.01f, cfg.handbrakeReleaseTime));
        Drifting = handbrake && Mathf.Abs(fwd) > 8f;

        // PH1 grip-limited steering (VehicleConfig.steerModel): replaces the block below when on.
        if (GripSteer) SteerGripLimited(steerIn, handbrake, fwd, dt);
        else
        {
            // Steering: keyboard-style smoothing (faster back to centre), speed-sensitive lock, counter-steer assist.
            bool toCentre = Mathf.Abs(steerIn) < Mathf.Abs(steer) && Mathf.Sign(steerIn) == Mathf.Sign(steer) || Mathf.Abs(steerIn) < 0.01f;
            float rateIn = steerSpeed, rateOut = cfg.steerReturnSpeed;
            if (!useExternalInput && driver) driver.SteerRates(ref rateIn, ref rateOut);   // D6: pad / wheel slew fast, keyboard × setting
            steer = Mathf.MoveTowards(steer, steerIn, (toCentre ? rateOut : rateIn) * dt);
            float steerCmd = steer;
            StabiliserActive = false;
            float beta = Mathf.Abs(SlipAngleDeg);
            if (cfg.stabiliser && stabiliserScale > 0f && Grounded && beta > cfg.stabSlipDeg && kmh > cfg.stabMinSpeedKmh)
            {
                float scale = (handbrake ? cfg.handbrakeStabiliserScale : 1f) * stabiliserScale;
                // velocity to the right (β > 0) → steer right, toward the velocity direction
                steerCmd = Mathf.Clamp(steerCmd + Mathf.Sign(SlipAngleDeg) * Mathf.Clamp01(beta / cfg.stabFullDeg) * cfg.stabSteer * scale, -1f, 1f);
                rb.AddTorque(transform.up * (-Vector3.Dot(rb.angularVelocity, transform.up) * rb.mass * cfg.stabYawDamp * scale));
                StabiliserActive = true;
            }
            float steerAngle = steerCmd * MaxSteerAngle;
            wheels[0].steerAngle = steerAngle;
            wheels[1].steerAngle = steerAngle;
            SteerAngleDeg = steerAngle;
        }

        // Surfaces (cached per collider): grip scales tyre stiffness; off-road caps speed and adds drag.
        float speedCap = topSpeed, extraDrag = 0f;
        int grounded = 0;
        for (int i = 0; i < 4; i++)
        {
            var w = wheels[i];
            float grip = 1f;
            if (w.GetGroundHit(out var hit))
            {
                grounded++;
                var s = SurfaceOf(hit.collider);
                if (s)
                {
                    lastSurface = s; grip = s.grip;
                    if (s.topSpeedFactor < 1f) speedCap = Mathf.Min(speedCap, topSpeed * s.topSpeedFactor);
                    extraDrag = Mathf.Max(extraDrag, s.extraDrag);
                }
            }
            bool rear = i >= 2;
            var side = w.sidewaysFriction;
            side.stiffness = baseSideStiffness[i] * grip * (rear ? Mathf.Lerp(1f, driftRearStiffness, handbrakeBlend) : 1f);
            w.sidewaysFriction = side;
            var fwdF = w.forwardFriction;
            fwdF.stiffness = baseFwdStiffness[i] * grip;
            w.forwardFriction = fwdF;
        }
        Grounded = grounded > 0;

        // Engine + gearbox → total wheel torque
        float drivenRpm = 0f, shareSum = 0f;
        for (int i = 0; i < 4; i++)
        {
            float sh = i >= 2 ? rearBias : 1f - rearBias;
            drivenRpm += wheels[i].rpm * sh; shareSum += sh;
        }
        drivenRpm /= Mathf.Max(0.01f, shareSum);
        ApplyShiftRequests();
        float gearboxThrottle = throttle > 0.01f && fwd < -1f ? 0f : throttle;   // rolling backwards on throttle: brake first
        float driveTorque = Drivetrain.Step(dt, drivenRpm, fwd, gearboxThrottle);
        if (speedCap < topSpeed && fwd > 0f) driveTorque *= Mathf.Clamp01(1f - Mathf.Pow(fwd / speedCap, 3f));  // surface cap only
        if (hbActive) driveTorque *= cfg.handbrakeDriveScale;
        if (Nitro && driveTorque > 0f) driveTorque *= Nitro.TorqueScale;   // boost: x nitroTorqueMul below the boost speed cap

        float brake = 0f;
        if (throttle > 0.01f) { if (fwd < -1f) brake = brakeTorque * throttle; }
        else if (throttle < -0.01f) { if (fwd > 1f || (Drivetrain.Gear > 0 && fwd > -0.5f)) brake = brakeTorque * -throttle; }  // brake to a stop, then reverse
        else brake = coastBrake;

        bool absNow = false, tcsNow = false;
        for (int i = 0; i < 4; i++)
        {
            bool rear = i >= 2;
            float share = (rear ? rearBias : 1f - rearBias) * 0.5f;
            float t = driveTorque * share;
            bool hit = wheels[i].GetGroundHit(out var h);
            // TCS: trim drive on a wheel that's spinning up
            if (cfg.tcs && tractionControl && hit && Mathf.Abs(t) > 0f && Mathf.Abs(h.forwardSlip) > tractionSlip) { t *= cfg.tractionCut; tcsNow = true; }
            wheels[i].motorTorque = t;
            // Service brake split front/rear (brake is the per-wheel average); ABS-lite releases a locking wheel.
            float b = brake * 2f * (rear ? 1f - frontBrakeShare : frontBrakeShare);
            if (brake > coastBrake && abs && hit && h.forwardSlip < -absSlip && !(rear && handbrake)) { b *= absRelease; absNow = true; }
            wheels[i].brakeTorque = b + (rear && handbrake ? handbrakeTorque : 0f);
        }
        AbsActive = absNow;
        TcsActive = tcsNow;

        // Anti-roll bars (front and rear axles)
        AntiRoll(wheels[0], wheels[1]);
        AntiRoll(wheels[2], wheels[3]);

        // Aero: downforce (speed², split front/rear at the axles), drag ½ρCdA v², rolling resistance, off-road drag
        Vector3 vel = rb.linearVelocity;
        float v2 = vel.sqrMagnitude;
        if (Grounded)
        {
            float df = downforce * v2;
            Vector3 front = (wheels[0].transform.position + wheels[1].transform.position) * 0.5f;
            Vector3 back = (wheels[2].transform.position + wheels[3].transform.position) * 0.5f;
            rb.AddForceAtPosition(-transform.up * df * cfg.downforceFrontShare, front);
            rb.AddForceAtPosition(-transform.up * df * (1f - cfg.downforceFrontShare), back);
            if (v2 > 1f) rb.AddForce(-vel.normalized * cfg.rollingResistance * rb.mass * Physics.gravity.magnitude);
        }
        if (v2 > 0.01f) rb.AddForce(-vel * (0.5f * cfg.airDensity * cfg.dragCdA * Mathf.Sqrt(v2)));
        if (extraDrag > 0f) rb.AddForce(-vel * extraDrag * rb.mass * 0.25f);

        // Airborne / tipped: settle toward upright (never fights normal driving)
        float tilt = Vector3.Angle(transform.up, Vector3.up);
        if (!Grounded || tilt > 35f)
        {
            Vector3 axis = Vector3.Cross(transform.up, Vector3.up);
            rb.AddTorque(axis * rb.mass * 4f - rb.angularVelocity * rb.mass * 0.3f);
        }

        UpdateDust();
    }

    // ---- PH1 / P001: grip-limited steering + excess-yaw stabiliser (docs/PHYSICS_PLAN.md §3) ----
    void SteerGripLimited(float steerIn, bool handbrake, float fwd, float dt)
    {
        Vector3 v = rb.linearVelocity;
        float lat = Vector3.Dot(v, transform.right);
        float yaw = Vector3.Dot(rb.angularVelocity, transform.up);
        float kmh = Mathf.Abs(fwd) * 3.6f;
        float scale = cfg.stabiliser ? stabiliserScale * (handbrake ? cfg.handbrakeStabiliserScale : 1f) : 0f;
        float presence = Grounded ? SteeringModel.SmoothStep(cfg.stabMinSpeedKmh * 0.5f, cfg.stabMinSpeedKmh, kmh) : 0f;

        var p = new SteeringModel.Params
        {
            wheelbase = wheelbaseM, cgToFront = cgToFrontM, lockDeg = maxSteerLow,
            assistLateralG = cfg.steerAssistLateralG, slipSurplusDeg = cfg.steerSlipSurplusDeg,
            catchRateDeg = cfg.catchRateDeg, countersteerMinBetaDeg = cfg.countersteerMinBetaDeg,
            autoCountersteer = cfg.stabSteer * scale * presence, autoCsStartDeg = cfg.stabSlipDeg, autoCsFullDeg = cfg.stabFullDeg,
        };
        float cap = SteeringModel.AvailableDeg(fwd, wheelbaseM, cfg.steerAssistLateralG, cfg.steerSlipSurplusDeg, maxSteerLow);
        var src = useExternalInput ? externalSteerSource : driver ? driver.SteerSource : DriverInput.Source.None;
        switch (src)
        {
            case DriverInput.Source.Gamepad:
                p.applyRateDeg = cfg.padApplyPerS * cap; p.returnRateDeg = cfg.padReturnPerS * cap; break;
            case DriverInput.Source.Wheel:
                p.applyRateDeg = p.returnRateDeg = 40f * maxSteerLow; break;   // practically 1:1
            case DriverInput.Source.Keyboard:
                float k = ControlSettings.Current.keyboardSteer;
                p.applyRateDeg = SteeringModel.KeyRateDeg(fwd, cfg.keySteerRateLowDeg, cfg.keySteerRateHighDeg) * k;
                p.returnRateDeg = Mathf.Max(p.applyRateDeg * cfg.keyReturnFactor, cfg.keyReturnMinDeg * k); break;
            default:   // AI / tests / network: the pre-PH1 normalised slew, in degrees of the available angle
                p.applyRateDeg = steerSpeed * cap; p.returnRateDeg = cfg.steerReturnSpeed * cap; break;
        }
        lastSteer = SteeringModel.Step(p, steerDeg, steerIn, fwd, lat, yaw, SlipAngleDeg, dt);
        steerDeg = lastSteer.steerDeg;
        steer = Mathf.Clamp(steerDeg / Mathf.Max(0.5f, lastSteer.capDeg), -1f, 1f);   // keeps rewind / old readers sane
        wheels[0].steerAngle = steerDeg;
        wheels[1].steerAngle = steerDeg;
        SteerAngleDeg = steerDeg;

        // Stabiliser: only the yaw the steering did NOT ask for (van Zanten reference), never the player's turn-in.
        Oversteer = 0f;
        StabiliserActive = lastSteer.autoCs;
        if (scale > 0f && presence > 0f && fwd > 0f)
        {
            float refYaw = SteeringModel.ReferenceYaw(fwd, steerDeg, wheelbaseM, cfg.understeerDegPerG, cfg.aiGripG);
            Oversteer = SteeringModel.Oversteer(yaw, refYaw, SlipAngleDeg, fwd, cfg.stabYawDeadband, cfg.stabYawDeadbandFrac,
                                                cfg.stabBetaLimitLowDeg, cfg.stabBetaLimitHighDeg, cfg.stabBetaGain);
            if (Oversteer > 0f)
            {
                rb.AddTorque(transform.up * (-Mathf.Sign(yaw) * Oversteer * cfg.stabYawGain * scale * presence), ForceMode.Acceleration);
                StabiliserActive = true;
            }
        }
    }

    // Manual shifting: Q/E or gamepad LB/RB (and externalShift) shift and switch the box to manual; M toggles auto.
    void ReadShiftInput()
    {
        if (!InputEnabled || useExternalInput) { if (driver) { driver.ConsumeShift(); driver.ConsumeToggleAuto(); } return; }
        var d = Driver;   // D6: ShiftUp / ShiftDown / ToggleAuto actions (E / Q / M, RB / LB / D-pad right)
        pendingShift += d.ConsumeShift();
        if (d.ConsumeToggleAuto() && Drivetrain != null) Drivetrain.Automatic = !Drivetrain.Automatic;
    }

    void ApplyShiftRequests()
    {
        int req = pendingShift + externalShift;
        pendingShift = 0; externalShift = 0;
        if (req == 0 || Drivetrain == null) return;
        Drivetrain.Automatic = false;
        for (; req > 0; req--) Drivetrain.ShiftUp();
        for (; req < 0; req++) Drivetrain.ShiftDown();
    }

    void AntiRoll(WheelCollider left, WheelCollider right)
    {
        float travelL = 1f, travelR = 1f;
        bool gl = left.GetGroundHit(out var hl), gr = right.GetGroundHit(out var hr);
        if (gl) travelL = (-left.transform.InverseTransformPoint(hl.point).y - left.radius) / left.suspensionDistance;
        if (gr) travelR = (-right.transform.InverseTransformPoint(hr.point).y - right.radius) / right.suspensionDistance;
        float force = (travelL - travelR) * antiRoll;
        if (gl) rb.AddForceAtPosition(left.transform.up * -force, left.transform.position);
        if (gr) rb.AddForceAtPosition(right.transform.up * force, right.transform.position);
    }

    void Update()
    {
        ReadShiftInput();
        // Wheel visuals follow the colliders' simulated pose (spin, steer, suspension).
        for (int i = 0; i < 4; i++)
        {
            if (!wheelVisuals[i] || !wheels[i]) continue;
            wheels[i].GetWorldPose(out var pos, out var rot);
            wheelVisuals[i].SetPositionAndRotation(pos, rot);
        }
        if (bodyVisual)
        {
            // A little visual lean sells weight without touching physics.
            float lateral = rb ? Vector3.Dot(rb.linearVelocity, transform.right) : 0f;
            float roll = Mathf.Clamp(-lateral * 0.3f, -2.5f, 2.5f);
            float pitch = -Throttle * 0.8f * (1f - Speed01);
            if (Throttle < -0.9f && Speed > 1f) pitch = 1.2f;   // brake dive (GDD §1.3)
            bodyVisual.localRotation = Quaternion.Slerp(bodyVisual.localRotation,
                Quaternion.Euler(pitch, 0f, roll), 1f - Mathf.Exp(-8f * Time.deltaTime));
        }
    }

    void UpdateDust()
    {
        if (!dust) return;
        var em = dust.emission;
        bool dusty = Grounded && (lastSurface == null || lastSurface.kicksDust);
        em.rateOverTime = dusty ? Mathf.Lerp(0f, maxDustRate, Speed01) * (Drifting ? 2f : 1f) : 0f;
    }

    // Put the car back on the track (reset-to-checkpoint, race start).
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = position;
        rb.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
        foreach (var w in wheels) { w.motorTorque = 0f; w.brakeTorque = brakeTorque; }
        steer = 0f; steerDeg = 0f; handbrakeBlend = 0f; lastSteer = default; SteerAngleDeg = 0f; Oversteer = 0f;
        Drivetrain?.ResetState();
    }

    // ---- D5 rewind (RewindSystem): controller state that does not live on the Rigidbody ----
    public struct RewindState
    {
        public float steer, handbrakeBlend;
        public float steerDeg;   // PH1
        public Drivetrain.State drivetrain;
    }

    public RewindState CaptureRewind() => new RewindState
    {
        steer = steer, handbrakeBlend = handbrakeBlend, steerDeg = steerDeg,
        drivetrain = Drivetrain != null ? Drivetrain.Capture() : default,
    };

    public void RestoreRewind(in RewindState s)
    {
        steer = s.steer; handbrakeBlend = s.handbrakeBlend; steerDeg = s.steerDeg;
        pendingShift = 0; externalShift = 0;
        Drivetrain?.Restore(s.drivetrain);
    }

    /// <summary>Like Teleport, but keeps the given velocities (rewind / replay). The WheelColliders' spin is
    /// internal to PhysX and cannot be set; it re-syncs to the road within a few steps.</summary>
    public void RestorePose(Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angularVelocity)
    {
        rb.position = position;
        rb.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
        rb.linearVelocity = velocity;
        rb.angularVelocity = angularVelocity;
        foreach (var w in wheels) { if (!w) continue; w.motorTorque = 0f; w.brakeTorque = 0f; }
        rb.WakeUp();
    }
}
