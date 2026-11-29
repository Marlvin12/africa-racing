using UnityEngine;
using UnityEngine.InputSystem;

// Arcade raycast-suspension car: four spring rays, per-wheel grip, AWD drive,
// speed-sensitive steering and a handbrake drift. Input via the Input System.
[RequireComponent(typeof(Rigidbody))]
public class CarController : MonoBehaviour
{
    [Header("Wheels (local positions)")]
    public Transform[] wheelVisuals = new Transform[4]; // FL, FR, RL, RR
    public Vector3[] wheelPoints =
    {
        new Vector3(-0.85f, -0.15f,  1.3f), new Vector3(0.85f, -0.15f,  1.3f),
        new Vector3(-0.85f, -0.15f, -1.25f), new Vector3(0.85f, -0.15f, -1.25f),
    };
    public float wheelRadius = 0.38f;

    [Header("Suspension")]
    public float restLength = 0.5f;
    public float springStrength = 60000f; // race-car stiff: body must not bottom out
    public float damper = 5200f;

    [Header("Drive")]
    public float topSpeed = 38f;        // m/s (~137 km/h)
    public float engineForce = 9500f;
    public float brakeForce = 14000f;
    public float reverseSpeed = 14f;
    public float rollingDrag = 1.2f;
    public float downforce = 2f;

    [Header("Steering & grip")]
    public float maxSteerLow = 34f;
    public float maxSteerHigh = 15f;
    public float steerSpeed = 8f;
    public float frontGrip = 1.0f;
    public float rearGrip = 0.85f;
    public float driftRearGrip = 0.28f;
    [Tooltip("Max cornering force per tyre, in g")] public float maxTyreG = 1.6f;

    [Header("Stability")]
    [Tooltip("0 = tyre forces act at the contact patch (rolls the car), 1 = at the centre of mass (no roll)")]
    [Range(0f, 1f)] public float rollCentre = 0.85f;
    public float antiRoll = 40000f;     // N per metre of left/right compression difference
    public float uprightTorque = 6f;    // self-righting, per unit tilt (scaled by mass)
    public float rollDamping = 3f;      // kills roll/pitch wobble

    [Header("Feel")]
    public Transform bodyVisual;
    public ParticleSystem dust;
    public float maxDustRate = 70f;

    public bool InputEnabled { get; set; }
    public float Speed => rb ? Vector3.Dot(rb.linearVelocity, transform.forward) : 0f;
    public float SpeedKmh => Mathf.Abs(Speed) * 3.6f;
    public float Speed01 => Mathf.Clamp01(Mathf.Abs(Speed) / topSpeed);
    public float Throttle { get; private set; }
    public bool Grounded { get; private set; }
    public bool Drifting { get; private set; }

    // External input override (scripted drivers, tests, future network input).
    public bool useExternalInput;
    public float externalThrottle, externalSteer;
    public bool externalHandbrake;

    Rigidbody rb;
    float steer;
    float wheelSpin;
    Surface lastSurface;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.centerOfMass = new Vector3(0f, -0.45f, 0.05f);
        rb.interpolation = RigidbodyInterpolation.Interpolate;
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
        steer = Mathf.MoveTowards(steer, steerIn, steerSpeed * dt);
        float fwdSpeed = Speed;
        float maxSteer = Mathf.Lerp(maxSteerLow, maxSteerHigh, Speed01);
        float steerAngle = steer * maxSteer;

        int groundedCount = 0;
        float massPerWheel = rb.mass / 4f;
        for (int k = 0; k < 4; k++) { comp[k] = 0f; contactOrigin[k] = transform.TransformPoint(wheelPoints[k]); }
        Drifting = handbrake && Mathf.Abs(fwdSpeed) > 8f;
        float speedCap = topSpeed;

        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2;
            Vector3 origin = transform.TransformPoint(wheelPoints[i]);
            float rayLen = restLength + wheelRadius;
            if (!Physics.Raycast(origin, -transform.up, out var hit, rayLen, ~0, QueryTriggerInteraction.Ignore))
            {
                PlaceWheel(i, origin - transform.up * restLength, front, steerAngle);
                continue;
            }
            groundedCount++;
            var surface = hit.collider.GetComponentInParent<Surface>();
            if (surface) { lastSurface = surface; speedCap = Mathf.Min(speedCap, topSpeed * surface.topSpeedFactor); }
            float surfaceGrip = surface ? surface.grip : 1f;

            // Spring + damper
            float compression = rayLen - hit.distance;
            comp[i] = compression;
            Vector3 pointVel = rb.GetPointVelocity(origin);
            float springVel = Vector3.Dot(transform.up, pointVel);
            float suspension = compression * springStrength - springVel * damper;
            rb.AddForceAtPosition(transform.up * Mathf.Max(0f, suspension), origin);

            // Wheel frame
            Quaternion steerRot = front ? Quaternion.AngleAxis(steerAngle, transform.up) : Quaternion.identity;
            Vector3 wheelFwd = steerRot * transform.forward;
            Vector3 wheelRight = steerRot * transform.right;

            // Lateral grip
            float grip = (front ? frontGrip : (Drifting ? driftRearGrip : rearGrip)) * surfaceGrip;
            float lateralVel = Vector3.Dot(wheelRight, pointVel);
            Vector3 lateralForce = -wheelRight * lateralVel * grip * massPerWheel / dt;
            float maxLateral = massPerWheel * maxTyreG * 9.81f * surfaceGrip * (Drifting && !front ? 0.6f : 1f);
            Vector3 tyrePoint = TyreForcePoint(hit.point);
            rb.AddForceAtPosition(Vector3.ClampMagnitude(lateralForce, maxLateral), tyrePoint);

            // Drive / brake
            float wheelFwdVel = Vector3.Dot(wheelFwd, pointVel);
            float drive = 0f;
            if (throttle > 0.01f)
            {
                float curve = 1f - Mathf.Pow(Mathf.Clamp01(fwdSpeed / speedCap), 2f);
                drive = throttle * engineForce * Mathf.Max(0f, curve) / 4f;
            }
            else if (throttle < -0.01f)
            {
                if (fwdSpeed > 1f) drive = throttle * brakeForce / 4f;
                else if (fwdSpeed > -reverseSpeed) drive = throttle * engineForce * 0.7f / 4f;
            }
            else
            {
                drive = -wheelFwdVel * rollingDrag * massPerWheel * 0.25f;
            }
            if (handbrake && !front) drive -= Mathf.Sign(wheelFwdVel) * brakeForce * 0.15f;
            if (surface) drive -= wheelFwdVel * surface.extraDrag * massPerWheel * 0.25f;
            rb.AddForceAtPosition(wheelFwd * drive, tyrePoint);

            PlaceWheel(i, hit.point + transform.up * wheelRadius, front, steerAngle);
        }

        // Anti-roll bars: resist one side compressing more than the other.
        AntiRoll(0, 1); AntiRoll(2, 3);

        Grounded = groundedCount > 0;
        if (Grounded)
            rb.AddForce(-transform.up * downforce * rb.linearVelocity.sqrMagnitude);
        else
            rb.AddTorque(-rb.angularVelocity * rb.mass * 0.5f); // settle in the air

        // Self-righting: a gentle torque back toward upright, and damping on roll/pitch rate (not yaw).
        Vector3 tiltAxis = Vector3.Cross(transform.up, Vector3.up);
        rb.AddTorque(tiltAxis * uprightTorque * rb.mass, ForceMode.Force);
        Vector3 av = rb.angularVelocity;
        Vector3 rollPitch = av - Vector3.up * Vector3.Dot(av, Vector3.up);
        rb.AddTorque(-rollPitch * rollDamping * rb.mass, ForceMode.Force);

        UpdateDust();
    }

    readonly float[] comp = new float[4];
    readonly Vector3[] contactOrigin = new Vector3[4];

    Vector3 TyreForcePoint(Vector3 contact)
    {
        float toCom = Vector3.Dot(rb.worldCenterOfMass - contact, transform.up);
        return contact + transform.up * toCom * rollCentre;
    }

    void AntiRoll(int left, int right)
    {
        float diff = comp[left] - comp[right];
        if (Mathf.Approximately(diff, 0f)) return;
        float f = diff * antiRoll;
        if (comp[left] > 0f) rb.AddForceAtPosition(-transform.up * f, contactOrigin[left]);
        if (comp[right] > 0f) rb.AddForceAtPosition(transform.up * f, contactOrigin[right]);
    }

    public bool Flipped => Vector3.Dot(transform.up, Vector3.up) < 0.3f;

    void PlaceWheel(int i, Vector3 center, bool front, float steerAngle)
    {
        var w = wheelVisuals != null && i < wheelVisuals.Length ? wheelVisuals[i] : null;
        if (!w) return;
        w.position = center;
        wheelSpin += Speed * Time.fixedDeltaTime / (2f * Mathf.PI * wheelRadius) * 360f / 4f;
        // Pivots sit at each hub with the car's orientation: steer around up, spin around right.
        w.rotation = transform.rotation * Quaternion.Euler(0f, front ? steerAngle : 0f, 0f)
                     * Quaternion.Euler(wheelSpin, 0f, 0f);
    }

    void Update()
    {
        if (bodyVisual)
        {
            // Lean into turns and squat under throttle: cheap, sells weight.
            float lateral = rb ? Vector3.Dot(rb.linearVelocity, transform.right) : 0f;
            float roll = Mathf.Clamp(-lateral * 0.6f, -5f, 5f) + steer * Speed01 * -3f;
            float pitch = -Throttle * 1.5f * (1f - Speed01);
            bodyVisual.localRotation = Quaternion.Slerp(bodyVisual.localRotation,
                Quaternion.Euler(pitch, 0f, roll), 1f - Mathf.Exp(-8f * Time.deltaTime));
        }
    }

    void UpdateDust()
    {
        if (!dust) return;
        var em = dust.emission;
        bool dusty = Grounded && (lastSurface == null || lastSurface.kicksDust);
        float rate = dusty ? Mathf.Lerp(0f, maxDustRate, Speed01) * (Drifting ? 2f : 1f) : 0f;
        em.rateOverTime = rate;
    }

    // Put the car back on the track (used by reset-to-checkpoint and race start).
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = position;
        rb.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
        steer = 0f;
    }
}
