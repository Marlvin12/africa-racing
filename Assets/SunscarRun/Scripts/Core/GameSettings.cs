using UnityEngine;

// Settings screen values (UI_POLISH_PLAN §4.12), persisted in PlayerPrefs "sunscar.settings.*" and applied immediately.
// Master volume stays GameSession.MasterVolume (AudioListener.volume, key "sunscar.volume") for compatibility.
public static class GameSettings
{
    const string P = "sunscar.settings.";
    public static readonly string[] QualityNames = { "LOW", "MEDIUM", "HIGH", "ULTRA" };

    static int Get(string k, int def) => PlayerPrefs.GetInt(P + k, def);
    static void Set(string k, int v) { PlayerPrefs.SetInt(P + k, v); PlayerPrefs.Save(); Apply(); }

    /// <summary>0..10 steps.</summary>
    public static int Music { get => Get("music", 5); set => Set("music", Mathf.Clamp(value, 0, 10)); }
    public static int Sfx { get => Get("sfx", 8); set => Set("sfx", Mathf.Clamp(value, 0, 10)); }
    public static int Ambient { get => Get("ambient", 4); set => Set("ambient", Mathf.Clamp(value, 0, 10)); }
    public static int Interface { get => Get("ui", 10); set => Set("ui", Mathf.Clamp(value, 0, 10)); }
    /// <summary>Index into QualityNames (mapped onto the project's quality levels).</summary>
    public static int Quality { get => Get("quality", 2); set => Set("quality", Mathf.Clamp(value, 0, QualityNames.Length - 1)); }
    public static bool Mph { get => Get("mph", 0) == 1; set => Set("mph", value ? 1 : 0); }
    public static bool CameraShake { get => Get("shake", 1) == 1; set => Set("shake", value ? 1 : 0); }
    public static bool Abs { get => Get("abs", 1) == 1; set => Set("abs", value ? 1 : 0); }
    public static bool AutoGearbox { get => Get("auto", 1) == 1; set => Set("auto", value ? 1 : 0); }

    /// <summary>Cached for per-frame / per-hit readers (no PlayerPrefs string keys in hot paths).</summary>
    public static bool ShakeOn = true, MphOn;

    /// <summary>Pushes the stored values into the audio buses and the quality level.</summary>
    public static void Apply()
    {
        ShakeOn = CameraShake; MphOn = Mph;
        AudioMix.Music = Music / 10f;
        AudioMix.Sfx = Sfx / 10f;
        AudioMix.Ambient = Ambient / 10f * 0.875f;   // 4/10 -> 0.35, the shipped default
        UISfx.UiVolume = Interface / 10f;
        int levels = QualitySettings.names.Length;
        if (levels > 0)
        {
            int want = Mathf.Clamp(Mathf.RoundToInt(Quality / (float)(QualityNames.Length - 1) * (levels - 1)), 0, levels - 1);
            if (QualitySettings.GetQualityLevel() != want && PlayerPrefs.HasKey(P + "quality")) QualitySettings.SetQualityLevel(want, true);
        }
    }

    /// <summary>Player-car assists (ABS, gearbox) — RaceManager applies these once the car exists.</summary>
    public static void ApplyAssists(CarController car)
    {
        if (!car) return;
        if (PlayerPrefs.HasKey(P + "abs")) car.abs = Abs;
        if (PlayerPrefs.HasKey(P + "auto") && car.Drivetrain != null) car.Drivetrain.Automatic = AutoGearbox;
    }
}
