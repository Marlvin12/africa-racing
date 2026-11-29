// D6 controls: player input preferences (Settings → CONTROLS), PlayerPrefs "sunscar.controls.*", applied live.
// Sliders are 0..10 steps like every other Settings slider (UI_POLISH_PLAN §4.12). Hot-path readers use Current
// (a cached struct, refreshed on every set), never PlayerPrefs.
using System;
using UnityEngine;
using UnityEngine.InputSystem;

public static class ControlSettings
{
    const string P = "sunscar.controls.";

    /// <summary>The pad stick deadzone the Input System itself applies, kept small so the player's own deadzone
    /// (SteerDeadzone) is the one that matters. Stock default is 0.125 / 0.925.</summary>
    public const float SystemDeadzoneMin = 0.02f, SystemDeadzoneMax = 0.98f;

    public struct Values
    {
        public float deadzone;        // pad stick inner deadzone, 0..0.2 (default 0.08)
        public float exponent;        // pad response curve, 1.0 (linear) .. 2.0 (default 1.4)
        public float keyboardSteer;   // keyboard steer in/out speed multiplier, 0.5..1.5 (default 1.0)
        public float rumble;          // 0..1 (default 0.8)
        public bool nitroToggle, handbrakeToggle;
    }

    public static Values Current { get { if (!loaded) Refresh(); return cur; } private set => cur = value; }
    static Values cur;
    public static event Action Changed;
    static bool loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { loaded = false; Changed = null; }

    static int Get(string k, int def) => PlayerPrefs.GetInt(P + k, def);
    static void Set(string k, int v) { PlayerPrefs.SetInt(P + k, v); PlayerPrefs.Save(); Refresh(); }

    /// <summary>Steps 0..10 → 0..0.20 (0.02 each). Default 4 = 0.08.</summary>
    public static int DeadzoneStep { get => Get("deadzone", 4); set => Set("deadzone", Mathf.Clamp(value, 0, 10)); }
    /// <summary>Steps 0..10 → exponent 1.0..2.0. Default 4 = 1.4.</summary>
    public static int CurveStep { get => Get("curve", 4); set => Set("curve", Mathf.Clamp(value, 0, 10)); }
    /// <summary>Steps 0..10 → 0.5..1.5. Default 5 = 1.0.</summary>
    public static int KeyboardSteerStep { get => Get("kbsteer", 5); set => Set("kbsteer", Mathf.Clamp(value, 0, 10)); }
    /// <summary>Steps 0..10. Default 8.</summary>
    public static int RumbleStep { get => Get("rumble", 8); set => Set("rumble", Mathf.Clamp(value, 0, 10)); }
    public static bool NitroToggle { get => Get("nitroToggle", 0) == 1; set => Set("nitroToggle", value ? 1 : 0); }
    public static bool HandbrakeToggle { get => Get("hbToggle", 0) == 1; set => Set("hbToggle", value ? 1 : 0); }

    public static void Ensure() { if (!loaded) Refresh(); }

    public static void Refresh()
    {
        loaded = true;
        Current = new Values
        {
            deadzone = DeadzoneStep * 0.02f,
            exponent = 1f + CurveStep * 0.1f,
            keyboardSteer = 0.5f + KeyboardSteerStep * 0.1f,
            rumble = RumbleStep / 10f,
            nitroToggle = NitroToggle,
            handbrakeToggle = HandbrakeToggle,
        };
        Changed?.Invoke();
    }

    /// <summary>Tests: set values without touching PlayerPrefs (restored by Refresh()).</summary>
    public static void OverrideForTests(Values v) { loaded = true; Current = v; Changed?.Invoke(); }

    /// <summary>Settings → Controls → RESET: defaults for every control preference (bindings reset separately).</summary>
    public static void ResetDefaults()
    {
        foreach (var k in new[] { "deadzone", "curve", "kbsteer", "rumble", "nitroToggle", "hbToggle" }) PlayerPrefs.DeleteKey(P + k);
        PlayerPrefs.Save();
        Refresh();
    }

    /// <summary>Lowers the Input System's stock stick deadzone (0.125) so the player's curve owns the low range.
    /// Never writes into a saved InputSettings asset (Editor), only the runtime instance.</summary>
    public static void ApplySystemDeadzone()
    {
        var s = InputSystem.settings;
        if (!s) return;
#if UNITY_EDITOR
        if (UnityEditor.AssetDatabase.Contains(s)) return;
#endif
        if (!Mathf.Approximately(s.defaultDeadzoneMin, SystemDeadzoneMin)) s.defaultDeadzoneMin = SystemDeadzoneMin;
        if (!Mathf.Approximately(s.defaultDeadzoneMax, SystemDeadzoneMax)) s.defaultDeadzoneMax = SystemDeadzoneMax;
    }

    /// <summary>Pad steering curve: |x| ≤ deadzone → 0; then rescaled to 0..1 at `saturation`, raised to `exponent`.
    /// Speed-sensitive lock is NOT applied here: CarController.MaxSteerAt already does that.</summary>
    public static float SteerCurve(float x, float deadzone, float saturation, float exponent)
    {
        float a = Mathf.Abs(x);
        if (a <= deadzone) return 0f;
        float t = Mathf.Clamp01((a - deadzone) / Mathf.Max(0.01f, saturation - deadzone));
        return Mathf.Sign(x) * Mathf.Pow(t, Mathf.Max(0.1f, exponent));
    }
}
