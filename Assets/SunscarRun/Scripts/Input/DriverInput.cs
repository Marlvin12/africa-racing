// D6: the player's driving input, read from SunscarInput's Driving map once per frame (Update, before CarController).
// CarController.ReadInput reads Throttle / Brake / Steer / Handbrake from here unless useExternalInput is set
// (AI, Verify and future network input keep that path, untouched). NitroSystem reads Nitro; CarController's
// ReadShiftInput consumes the shift / auto-toggle edges.
// Steering: keyboard is ±1 (CarController's steerSpeed / steerReturnSpeed smoothing, × the KEYBOARD STEER SPEED
// setting); pad stick goes through ControlSettings.SteerCurve (deadzone, exponent) and a fast analog rate; a wheel is
// linear 1:1 with a near-instant rate. The speed-sensitive lock is CarController.MaxSteerAt, not applied here.
// Assists on input only (player car, never AI/tests): smart steering away from the edge, partial braking above the
// speed profile. Hold-vs-toggle for nitro and handbrake (accessibility).
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(CarController))]
public class DriverInput : MonoBehaviour
{
    public enum Source { None, Keyboard, Gamepad, Wheel }

    [Header("Steering response")]
    [Tooltip("Pad: stick value that gives full lock (outer deadzone)")]
    public float padSaturation = 0.97f;
    [Tooltip("Pad: steer slew toward the input, per second (keyboard uses CarController.steerSpeed)")]
    public float analogSteerRate = 12f;
    [Tooltip("Wheel: steer slew per second (practically 1:1)")]
    public float wheelSteerRate = 40f;

    [Header("Smart steering (AssistSettings.steering)")]
    public float smartLookahead = 0.6f;    // s
    public float smartMargin = 1.5f;       // m from the drivable edge
    public float smartMaxSteer = 0.25f;    // × strength
    public float smartMinKmh = 25f;

    [Header("Braking assist + speed profile (shared with BrakingLine)")]
    public float profileGripScale = 0.92f; // × VehicleConfig.aiGripG
    public float profileDecel = 8.5f;      // m/s² (the car does ~11 at full brake)
    public float brakeAssistOver = 1.08f;  // brake when speed > target × this
    public float brakeAssistMax = 0.7f;

    // ---- outputs (read by CarController / NitroSystem / HUD) ----
    public float Throttle { get; private set; }
    public float Brake { get; private set; }
    /// <summary>Steer target −1..1 after the curve and the smart-steering correction.</summary>
    public float Steer { get; private set; }
    /// <summary>The action value before the curve (tests).</summary>
    public float RawSteer { get; private set; }
    public bool Handbrake { get; private set; }
    public bool Nitro { get; private set; }
    public Source SteerSource { get; private set; } = Source.Keyboard;
    public float AssistSteer { get; private set; }
    public float AssistBrake { get; private set; }

    CarController car;
    Rigidbody rb;
    RacingLine line;
    SpeedProfile profile;
    int hint = -1, hintAhead = -1;
    int shiftEdges;
    bool toggleAuto, nitroLatch, hbLatch;
    float nitroLatchAge;

    void Awake()
    {
        car = GetComponent<CarController>();
        rb = GetComponent<Rigidbody>();
        SunscarInput.Ensure();
        ControlSettings.Ensure();
    }

    void Start()
    {
        line = FindFirstObjectByType<RacingLine>();
        profile = SpeedProfile.ForCar(line, car, profileGripScale, profileDecel);
    }

    /// <summary>CarController.ReadShiftInput: shift requests since the last call (+ up, − down).</summary>
    public int ConsumeShift() { int s = shiftEdges; shiftEdges = 0; return s; }
    /// <summary>CarController.ReadShiftInput: the auto/manual toggle was pressed since the last call.</summary>
    public bool ConsumeToggleAuto() { bool t = toggleAuto; toggleAuto = false; return t; }

    /// <summary>CarController steering slew: keyboard keeps its rates × the setting; pad / wheel use a fast analog rate.</summary>
    public void SteerRates(ref float toward, ref float toCentre)
    {
        switch (SteerSource)
        {
            case Source.Gamepad: toward = toCentre = analogSteerRate; break;
            case Source.Wheel: toward = toCentre = wheelSteerRate; break;
            default: float k = ControlSettings.Current.keyboardSteer; toward *= k; toCentre *= k; break;
        }
    }

    void Update()
    {
        var s = ControlSettings.Current;
        if (SunscarInput.Rebinding || !SunscarInput.Asset) { Throttle = Brake = Steer = 0f; Handbrake = Nitro = false; return; }

        float th = Mathf.Clamp01(SunscarInput.Throttle.ReadValue<float>());
        float br = Mathf.Clamp01(SunscarInput.Brake.ReadValue<float>());
        float raw = Mathf.Clamp(SunscarInput.Steer.ReadValue<float>(), -1f, 1f);
        RawSteer = raw;
        var dev = SunscarInput.Steer.activeControl?.device;
        if (dev is Keyboard) SteerSource = Source.Keyboard;
        else if (dev is Gamepad) SteerSource = Source.Gamepad;
        else if (dev is Joystick) SteerSource = Source.Wheel;   // released: keep the last source so centring uses its rate
        float st = SteerSource == Source.Gamepad ? ControlSettings.SteerCurve(raw, s.deadzone, padSaturation, s.exponent) : raw;

        // hold or toggle
        bool hbHeld = SunscarInput.Handbrake.IsPressed();
        if (s.handbrakeToggle)
        {
            if (SunscarInput.Handbrake.WasPressedThisFrame()) hbLatch = !hbLatch;
            if (hbLatch && car.SpeedKmh < 8f && th > 0.1f) hbLatch = false;   // never hold the car at a standstill
            Handbrake = hbLatch;
        }
        else { hbLatch = false; Handbrake = hbHeld; }

        bool nitroHeld = SunscarInput.Nitro.IsPressed();
        if (s.nitroToggle)
        {
            if (SunscarInput.Nitro.WasPressedThisFrame()) { nitroLatch = !nitroLatch; nitroLatchAge = 0f; }
            if (nitroLatch)
            {
                nitroLatchAge += Time.deltaTime;
                var n = car.Nitro;
                // empty tank, or a press that never started a boost (denied): let go
                if (n && ((n.Tank <= 0f) || (nitroLatchAge > 0.25f && !n.Active))) nitroLatch = false;
            }
            Nitro = nitroLatch;
        }
        else { nitroLatch = false; Nitro = nitroHeld; }

        if (SunscarInput.ShiftUp.WasPressedThisFrame()) shiftEdges++;
        if (SunscarInput.ShiftDown.WasPressedThisFrame()) shiftEdges--;
        if (SunscarInput.ToggleAuto.WasPressedThisFrame()) toggleAuto = true;

        // assists (input layer only)
        var a = AssistSettings.Current;
        AssistSteer = 0f; AssistBrake = 0f;
        if (car.InputEnabled && line && rb)
        {
            float fwd = car.Speed, kmh = Mathf.Abs(fwd) * 3.6f;
            if (a.steering > 0 && fwd > 0f && kmh > smartMinKmh) AssistSteer = SmartSteer(a.SteeringStrength);
            if (a.brakingAssist && profile != null && fwd > 5f && br < 0.05f)
            {
                float p = line.Progress(car.transform.position, ref hint);
                float target = profile.TargetAt(p) * brakeAssistOver;
                if (fwd > target) AssistBrake = Mathf.Clamp01((fwd / target - 1f) / 0.12f) * brakeAssistMax;
            }
        }
        if (AssistBrake > 0f) { br = Mathf.Max(br, AssistBrake); th = 0f; }

        Throttle = th;
        Brake = br;
        Steer = Mathf.Clamp(st + AssistSteer, -1f, 1f);
    }

    // Predicted position `smartLookahead` s ahead within `smartMargin` of the drivable edge → steer back toward the
    // centre, up to smartMaxSteer × strength (RESEARCH #6 "Smart Steering").
    float SmartSteer(float strength)
    {
        Vector3 pred = car.transform.position + rb.linearVelocity * smartLookahead;
        float pp = line.Progress(pred, ref hintAhead);
        float lat = line.LateralOffset(pred, pp);
        float margin = line.HalfWidthAt(pp) - Mathf.Abs(lat);
        if (margin >= smartMargin) return 0f;
        return -Mathf.Sign(lat) * Mathf.Clamp01((smartMargin - margin) / smartMargin) * smartMaxSteer * strength;
    }

    void OnDisable() { Throttle = Brake = Steer = 0f; Handbrake = Nitro = false; nitroLatch = hbLatch = false; shiftEdges = 0; }
}
