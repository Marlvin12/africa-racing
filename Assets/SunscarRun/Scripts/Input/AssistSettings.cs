// D6 assists (Settings → ASSISTS): presets Beginner / Standard / Pro (+ Custom when the toggles match none),
// persisted in PlayerPrefs "sunscar.settings.*" next to GameSettings. ABS and GEARBOX reuse GameSettings' keys
// ("sunscar.settings.abs", "sunscar.settings.auto") so the existing rows keep working.
// What each assist drives (no physics is duplicated):
//   abs            → CarController.abs (ABS-lite release on a locking wheel)
//   tcs            → CarController.tractionControl (AND-ed with VehicleConfig.tcs)
//   stability 0..2 → CarController.stabiliserScale 0 / 0.5 / 1 (counter-steer + yaw damping, VehicleConfig.stabiliser)
//   autoGearbox    → Drivetrain.Automatic
//   steering 0..2  → DriverInput smart steering, strength 0 / 0.5 / 1 (player input only; tests and AI never see it)
//   brakingAssist  → DriverInput partial brake above the speed profile
//   line           → BrakingLine Off / BrakingOnly / Full; colourSafe → blue-yellow-vermillion palette + width cue
// Standard is exactly the pre-D6 car (ABS on, TCS on, full stabiliser, auto, no line), so every Verify check that
// never touches these keys sees the same car.
using System;
using UnityEngine;

public enum AssistPreset { Beginner, Standard, Pro, Custom }
public enum LineMode { Off, BrakingOnly, Full }

[Serializable]
public struct AssistState
{
    public bool abs, tcs, autoGearbox, brakingAssist;
    public int stability;        // 0 off, 1 low, 2 full
    public int steering;         // 0 off, 1 low, 2 high
    public LineMode line;

    public bool SameAs(AssistState o) => abs == o.abs && tcs == o.tcs && autoGearbox == o.autoGearbox && brakingAssist == o.brakingAssist
                                         && stability == o.stability && steering == o.steering && line == o.line;
    public float StabiliserScale => stability <= 0 ? 0f : stability == 1 ? 0.5f : 1f;
    public float SteeringStrength => steering <= 0 ? 0f : steering == 1 ? 0.5f : 1f;
}

public static class AssistSettings
{
    const string P = "sunscar.settings.";
    public static readonly string[] PresetNames = { "BEGINNER", "STANDARD", "PRO", "CUSTOM" };
    public static readonly string[] LevelNames = { "OFF", "LOW", "FULL" };
    public static readonly string[] LineNames = { "OFF", "BRAKING ONLY", "FULL" };

    public static AssistState For(AssistPreset p)
    {
        switch (p)
        {
            case AssistPreset.Beginner:
                return new AssistState { abs = true, tcs = true, stability = 2, steering = 2, brakingAssist = true, autoGearbox = true, line = LineMode.Full };
            case AssistPreset.Pro:
                return new AssistState { abs = false, tcs = false, stability = 0, steering = 0, brakingAssist = false, autoGearbox = false, line = LineMode.Off };
            default:
                return new AssistState { abs = true, tcs = true, stability = 2, steering = 0, brakingAssist = false, autoGearbox = true, line = LineMode.Off };
        }
    }

    /// <summary>Cached state for per-frame readers (DriverInput, BrakingLine). Refreshed by every setter here.</summary>
    public static AssistState Current { get { Ensure(); return cur; } }
    public static bool ColourSafeLine { get { Ensure(); return colourSafe; } }
    public static event Action Changed;

    static AssistState cur;
    static bool colourSafe, loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { loaded = false; Changed = null; }

    static int Get(string k, int def) => PlayerPrefs.GetInt(P + k, def);
    static void Put(string k, int v) => PlayerPrefs.SetInt(P + k, v);
    static void Commit() { PlayerPrefs.Save(); Refresh(); }

    public static void Ensure() { if (!loaded) Refresh(); }

    /// <summary>Re-reads PlayerPrefs (also picks up GameSettings.Abs / AutoGearbox written by the old rows).</summary>
    public static void Refresh()
    {
        loaded = true;
        var d = For(AssistPreset.Standard);
        cur = new AssistState
        {
            abs = Get("abs", d.abs ? 1 : 0) == 1,
            tcs = Get("tcs", d.tcs ? 1 : 0) == 1,
            autoGearbox = Get("auto", d.autoGearbox ? 1 : 0) == 1,
            brakingAssist = Get("brakeAssist", 0) == 1,
            stability = Mathf.Clamp(Get("stability", d.stability), 0, 2),
            steering = Mathf.Clamp(Get("steerAssist", d.steering), 0, 2),
            line = (LineMode)Mathf.Clamp(Get("line", (int)d.line), 0, 2),
        };
        colourSafe = Get("lineSafe", 0) == 1;
        Changed?.Invoke();
    }

    /// <summary>The preset the current toggles match, else Custom.</summary>
    public static AssistPreset Preset
    {
        get
        {
            var c = Current;
            for (int i = 0; i < 3; i++) if (c.SameAs(For((AssistPreset)i))) return (AssistPreset)i;
            return AssistPreset.Custom;
        }
    }

    /// <summary>Writes every toggle of a preset (Custom does nothing).</summary>
    public static void ApplyPreset(AssistPreset p)
    {
        if (p == AssistPreset.Custom) return;
        Write(For(p));
    }

    /// <summary>Settings PRESET row: ‹ › steps Beginner → Standard → Pro (Custom is only ever a result).</summary>
    public static void StepPreset(int d)
    {
        int i = (int)Preset;
        if (i == (int)AssistPreset.Custom) i = (int)AssistPreset.Standard;
        else i = Mathf.Clamp(i + d, 0, 2);
        ApplyPreset((AssistPreset)i);
    }

    public static void Write(AssistState s)
    {
        Put("abs", s.abs ? 1 : 0); Put("tcs", s.tcs ? 1 : 0); Put("auto", s.autoGearbox ? 1 : 0);
        Put("brakeAssist", s.brakingAssist ? 1 : 0); Put("stability", Mathf.Clamp(s.stability, 0, 2));
        Put("steerAssist", Mathf.Clamp(s.steering, 0, 2)); Put("line", (int)s.line);
        Commit();
    }

    // Individual toggles (Settings rows). Each one may turn the preset into Custom.
    public static bool Abs { get => Current.abs; set { Put("abs", value ? 1 : 0); Commit(); } }
    public static bool Tcs { get => Current.tcs; set { Put("tcs", value ? 1 : 0); Commit(); } }
    public static bool AutoGearbox { get => Current.autoGearbox; set { Put("auto", value ? 1 : 0); Commit(); } }
    public static bool BrakingAssist { get => Current.brakingAssist; set { Put("brakeAssist", value ? 1 : 0); Commit(); } }
    public static int Stability { get => Current.stability; set { Put("stability", Mathf.Clamp(value, 0, 2)); Commit(); } }
    public static int SteeringAssist { get => Current.steering; set { Put("steerAssist", Mathf.Clamp(value, 0, 2)); Commit(); } }
    public static LineMode Line { get => Current.line; set { Put("line", (int)value); Commit(); } }
    public static bool LineColourSafe { get => ColourSafeLine; set { Put("lineSafe", value ? 1 : 0); Commit(); } }

    /// <summary>Pushes the stored assists onto the player car (RaceControls.Attach, and again on every change).
    /// A value the player never stored leaves the car's own config (as GameSettings.ApplyAssists did).</summary>
    public static void ApplyToCar(CarController car)
    {
        if (!car) return;
        var c = Current;
        bool any = PlayerPrefs.HasKey(P + "abs") || PlayerPrefs.HasKey(P + "tcs") || PlayerPrefs.HasKey(P + "stability") || PlayerPrefs.HasKey(P + "auto");
        if (PlayerPrefs.HasKey(P + "abs")) car.abs = c.abs;
        if (PlayerPrefs.HasKey(P + "tcs")) car.tractionControl = c.tcs;
        if (PlayerPrefs.HasKey(P + "stability")) car.stabiliserScale = c.StabiliserScale;
        if (PlayerPrefs.HasKey(P + "auto") && car.Drivetrain != null) car.Drivetrain.Automatic = c.autoGearbox;
        LastAppliedFrame = any ? Time.frameCount : LastAppliedFrame;
    }

    public static int LastAppliedFrame { get; private set; } = -1;

    /// <summary>Tests: forget every assist key (back to the pre-D6 car).</summary>
    public static void ClearForTests()
    {
        foreach (var k in new[] { "abs", "tcs", "auto", "brakeAssist", "stability", "steerAssist", "line", "lineSafe" }) PlayerPrefs.DeleteKey(P + k);
        Commit();
    }
}
