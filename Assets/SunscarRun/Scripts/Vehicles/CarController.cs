using UnityEngine;
using UnityEngine.InputSystem;

// GT car on Unity's built-in WheelCollider (PhysX vehicle wheels), set up the standard way:
// explicit low centre of mass, tyre force near CoM height (forceAppPointDistance), anti-roll
// bars per axle, speed² downforce, vehicle sub-steps, speed-sensitive steering, and
// traction/stability assists. Public API is what RaceLoop / HUD / audio / camera read.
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
    public float topSpeed = 46f;            // m/s (~165 km/h)
    public float motorTorque = 2600f;       // N·m total at the wheels
    [Range(0f, 1f)] public float rearBias = 0.7f;
    public float brakeTorque = 1300f;       // average per wheel (front 1560 / rear 1040 at 60/40): 100-0 in ~34 m
    [Range(0f, 1f)] public float frontBrakeShare = 0.6f;
    [Tooltip("ABS-lite: a wheel whose forward slip is below -absSlip gets its brake scaled by absRelease")]
    public float absSlip = 0.35f;           // just under the forward-friction extremum (0.4)
    public float absRelease = 0.35f;
    public bool abs = true;
    public float handbrakeTorque = 5000f;   // rear wheels
    public float reverseSpeed = 14f;
    public float coastBrake = 120f;         // engine braking per wheel when off throttle

    [Header("Steering")]
    public float maxSteerLow = 32f;
    public float maxSteerHigh = 12f;
    public float steerSpeed = 3.5f;         // full lock per second (input smoothing)

    [Header("Stability")]
    public float antiRoll = 9000f;          // N per unit of travel difference, per axle
    public float downforce = 2.2f;          // N per (m/s)²
    [Tooltip("Rear sideways stiffness multiplier while the handbrake is held")]
    public float driftRearStiffness = 0.45f;
    [Tooltip("Traction control: cut drive when a wheel's forward slip exceeds this")]
    public float tractionSlip = 0.35f;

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
    public bool Flipped => Vector3.Dot(transform.up, Vector3.up) < 0.3f;

    // External input override (tests, scripted drivers, future network input).
    public bool useExternalInput;
    public float externalThrottle, externalSteer;
    public bool externalHandbrake;

    Rigidbody rb;
    float steer;
    readonly float[] baseSideStiffness = new float[4];
    readonly float[] baseFwdStiffness = new float[4];
    Surface lastSurface;

    void Awake()
    {
        if (config) ApplyConfig();
        rb = GetComponent<Rigidbody>();
        rb.centerOfMass = centerOfMass;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        for (int i = 0; i < 4; i++)
        {
            baseSideStiffness[i] = wheels[i].sidewaysFriction.stiffness;
            baseFwdStiffness[i] = wheels[i].forwardFriction.stiffness;
        }
        // More sub-steps at low speed (below 5 m/s) keeps the wheels stable.
        wheels[0].ConfigureVehicleSubsteps(5f, 12, 15);
    }

    // Copy every tuning number from config (also called by the scene builder so the saved scene matches).
    public void ApplyConfig()
    {
        if (!config) return;
        var c = config;
        centerOfMass = c.centerOfMass;
        topSpeed = c.topSpeed; motorTorque = c.motorTorque; rearBias = c.rearBias;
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
        throttle = 0f; steerIn = 0f; handbrake = false;
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttle -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steerIn += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steerIn -= 1f;
            handbrake |= kb.spaceKey.isPressed;
        }
        var gp = Gamepad.current;
        if (gp != null)
        {
            throttle += gp.rightTrigger.ReadValue() - gp.leftTrigger.ReadValue();
            steerIn += gp.leftStick.ReadValue().x;
            handbrake |= gp.buttonSouth.isPressed;
        }
        throttle = Mathf.Clamp(throttle, -1f, 1f);
        steerIn = Mathf.Clamp(steerIn, -1f, 1f);
    }

    void FixedUpdate()
    {
        float throttle = 0f, steerIn = 0f; bool handbrake = false;
        if (InputEnabled) ReadInput(out throttle, out steerIn, out handbrake);
        Throttle = throttle;

        float dt = Time.fixedDeltaTime;
        float fwd = Speed;
        steer = Mathf.MoveTowards(steer, steerIn, steerSpeed * dt);
        float steerAngle = steer * Mathf.Lerp(maxSteerLow, maxSteerHigh, Speed01);
        wheels[0].steerAngle = steerAngle;
        wheels[1].steerAngle = steerAngle;

        Drifting = handbrake && Mathf.Abs(fwd) > 8f;

        // Surfaces: grip scales tyre stiffness; off-road also caps speed and adds drag.
        float speedCap = topSpeed, extraDrag = 0f;
        int grounded = 0;
        for (int i = 0; i < 4; i++)
        {
            var w = wheels[i];
            float grip = 1f;
            if (w.GetGroundHit(out var hit))
            {
                grounded++;
                var s = hit.collider.GetComponentInParent<Surface>();
                if (s)
                {
                    lastSurface = s; grip = s.grip;
                    speedCap = Mathf.Min(speedCap, topSpeed * s.topSpeedFactor);
                    extraDrag = Mathf.Max(extraDrag, s.extraDrag);
                }
            }
            bool rear = i >= 2;
            var side = w.sidewaysFriction;
            side.stiffness = baseSideStiffness[i] * grip * (rear && handbrake ? driftRearStiffness : 1f);
            w.sidewaysFriction = side;
            var fwdF = w.forwardFriction;
            fwdF.stiffness = baseFwdStiffness[i] * grip;
            w.forwardFriction = fwdF;
        }
        Grounded = grounded > 0;

        // Drive / brake
        float driveTorque = 0f, brake = 0f;
        if (throttle > 0.01f)
        {
            if (fwd < -1f) brake = brakeTorque * throttle;                 // rolling backwards: brake first
            else driveTorque = throttle * motorTorque * Mathf.Clamp01(1f - Mathf.Pow(Mathf.Max(0f, fwd) / speedCap, 3f));
        }
        else if (throttle < -0.01f)
        {
            if (fwd > 1f) brake = brakeTorque * -throttle;                  // rolling forwards: brake
            else if (fwd > -reverseSpeed) driveTorque = throttle * motorTorque * 0.6f;
        }
        else brake = coastBrake;

        bool absNow = false;
        for (int i = 0; i < 4; i++)
        {
            bool rear = i >= 2;
            float share = (rear ? rearBias : 1f - rearBias) * 0.5f;
            float t = driveTorque * share;
            bool hit = wheels[i].GetGroundHit(out var h);
            // Traction control: trim torque on a wheel that's spinning up
            if (hit && Mathf.Abs(h.forwardSlip) > tractionSlip) t *= 0.5f;
            wheels[i].motorTorque = t;
            // Service brake split front/rear (brake is the per-wheel average); ABS-lite releases a locking wheel.
            float b = brake * 2f * (rear ? 1f - frontBrakeShare : frontBrakeShare);
            if (brake > coastBrake && abs && hit && h.forwardSlip < -absSlip && !(rear && handbrake)) { b *= absRelease; absNow = true; }
            wheels[i].brakeTorque = b + (rear && handbrake ? handbrakeTorque : 0f);
        }
        AbsActive = absNow;

        // Anti-roll bars (front and rear axles)
        AntiRoll(wheels[0], wheels[1]);
        AntiRoll(wheels[2], wheels[3]);

        // Aero: downforce grows with speed², plus off-road drag
        float v2 = rb.linearVelocity.sqrMagnitude;
        if (Grounded) rb.AddForce(-transform.up * downforce * v2);
        if (extraDrag > 0f) rb.AddForce(-rb.linearVelocity * extraDrag * rb.mass * 0.25f);

        // Airborne / tipped: settle toward upright (never fights normal driving)
        float tilt = Vector3.Angle(transform.up, Vector3.up);
        if (!Grounded || tilt > 35f)
        {
            Vector3 axis = Vector3.Cross(transform.up, Vector3.up);
            rb.AddTorque(axis * rb.mass * 4f - rb.angularVelocity * rb.mass * 0.3f);
        }

        UpdateDust();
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
        steer = 0f;
    }
}
