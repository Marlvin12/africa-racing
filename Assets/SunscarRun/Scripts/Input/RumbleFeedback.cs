// D6 controller rumble (Gamepad.SetMotorSpeeds) for the player car. Low (heavy) motor: kerbs, ABS pulsing, the rev
// limiter, half of an impact. High (buzz) motor: tyre slip beyond TyreFX's skid thresholds, impacts (ImpactFX, scaled by
// the normal speed, 0.25 s decay). × Settings → CONTROLS → RUMBLE. Sent only when a value moves by > 0.02.
// Stops (0, 0) while paused, counting down, finished, rewinding (timeScale 0), unfocused; resets the pad's haptics on
// disable / destroy (scene unload) and forgets a pad that disconnects. Targets SunscarInput.RumbleTarget (the pad that
// drove last, else the current pad).
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CarController))]
public class RumbleFeedback : MonoBehaviour
{
    public CarController car;
    public RaceManager manager;

    [Header("Low motor")]
    public float curbLow = 0.35f, curbMinKmh = 20f;
    public float absLow = 0.22f, absHz = 14f;
    public float limiterLow = 0.10f;
    [Header("High motor")]
    public float slipHigh = 0.30f;
    public float sideSlip = 0.25f, forwardSlip = 0.45f;   // TyreFX defaults
    public float impactPerMps = 0.05f, impactDecay = 4f;

    // ---- state for tests / debug ----
    public float LastLow { get; private set; }
    public float LastHigh { get; private set; }
    public int Sends { get; private set; }
    public int NonZeroSends { get; private set; }
    public bool OnCurb { get; private set; }
    public bool Suppressed { get; private set; }
    public Gamepad Target { get; private set; }

    ImpactFX impact;
    int lastImpactFrame = -1;
    float impactEnv, sentLow = -1f, sentHigh = -1f;
    bool focused = true;
    static readonly System.Collections.Generic.Dictionary<Collider, bool> curbCache = new System.Collections.Generic.Dictionary<Collider, bool>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        curbCache.Clear();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoad;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoad;
    }
    static void OnLoad(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => curbCache.Clear();

    void Awake()
    {
        if (!car) car = GetComponent<CarController>();
        impact = GetComponent<ImpactFX>();
    }

    void OnEnable() { InputSystem.onDeviceChange += OnDeviceChange; }
    void OnDisable() { InputSystem.onDeviceChange -= OnDeviceChange; Stop(); }
    void OnDestroy() => Stop();
    void OnApplicationFocus(bool f) { focused = f; if (!f) Stop(); }
    void OnApplicationPause(bool p) { if (p) Stop(); }

    void OnDeviceChange(InputDevice d, InputDeviceChange change)
    {
        if (d != Target) return;
        if (change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected) { Target = null; sentLow = sentHigh = -1f; }
    }

    void Update()
    {
        if (!manager) manager = FindFirstObjectByType<RaceManager>();
        float strength = ControlSettings.Current.rumble;
        Suppressed = strength <= 0f || !car || !focused || Time.timeScale <= 0f
                     || (manager && (manager.Paused || manager.State != RaceState.Running));
        if (Suppressed) { Send(0f, 0f); impactEnv = 0f; return; }

        float dt = Time.deltaTime;
        if (impact && impact.LastImpactFrame != lastImpactFrame)
        {
            if (lastImpactFrame >= 0 || impact.LastImpactFrame >= 0) impactEnv = Mathf.Max(impactEnv, Mathf.Clamp01(impact.LastNormalSpeed * impactPerMps));
            lastImpactFrame = impact.LastImpactFrame;
        }
        impactEnv = Mathf.MoveTowards(impactEnv, 0f, impactDecay * dt);

        float slip = 0f; bool curb = false;
        var ws = car.wheels;
        for (int i = 0; i < ws.Length; i++)
        {
            var w = ws[i];
            if (!w || !w.GetGroundHit(out var hit)) continue;
            float s = Mathf.Max(Mathf.InverseLerp(sideSlip, 0.8f, Mathf.Abs(hit.sidewaysSlip)), Mathf.InverseLerp(forwardSlip, 1f, Mathf.Abs(hit.forwardSlip)));
            if (s > slip) slip = s;
            if (!curb && hit.collider) curb = IsCurb(hit.collider);
        }
        OnCurb = curb && car.SpeedKmh > curbMinKmh;
        if (Mathf.Abs(car.Speed) < 1.5f) slip = 0f;

        bool absPulse = car.AbsActive && Mathf.Repeat(Time.time * absHz, 1f) < 0.5f;
        bool limiter = car.Drivetrain != null && car.Drivetrain.Limiter;
        float low = (OnCurb ? curbLow : 0f) + (absPulse ? absLow : 0f) + (limiter ? limiterLow : 0f) + impactEnv * 0.5f;
        float high = slip * slipHigh + impactEnv;
        Send(Mathf.Clamp01(low * strength), Mathf.Clamp01(high * strength));
    }

    static bool IsCurb(Collider c)
    {
        if (!curbCache.TryGetValue(c, out bool curb))
        {
            curb = c.name.IndexOf("Curb", System.StringComparison.OrdinalIgnoreCase) >= 0;
            curbCache[c] = curb;
        }
        return curb;
    }

    void Send(float low, float high)
    {
        LastLow = low; LastHigh = high;
        var pad = SunscarInput.RumbleTarget;
        if (pad != Target)
        {
            if (Target != null && Target.added) Target.ResetHaptics();
            Target = pad; sentLow = sentHigh = -1f;
        }
        if (Target == null || !Target.added) return;
        if (Mathf.Abs(low - sentLow) < 0.02f && Mathf.Abs(high - sentHigh) < 0.02f && !(low == 0f && high == 0f && (sentLow > 0f || sentHigh > 0f))) return;
        Target.SetMotorSpeeds(low, high);
        sentLow = low; sentHigh = high;
        Sends++;
        if (low > 0f || high > 0f) NonZeroSends++;
    }

    /// <summary>Motors off now (pause, unload, tests).</summary>
    public void Stop()
    {
        LastLow = LastHigh = 0f;
        if (Target != null && Target.added && (sentLow != 0f || sentHigh != 0f)) Target.ResetHaptics();
        sentLow = sentHigh = 0f;
    }
}
