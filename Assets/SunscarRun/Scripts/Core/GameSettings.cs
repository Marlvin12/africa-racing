using UnityEngine;

// Settings screen values (UI_POLISH_PLAN §4.12), persisted in PlayerPrefs "sunscar.settings.*" and applied immediately.
// Master volume stays GameSession.MasterVolume (AudioListener.volume, key "sunscar.volume") for compatibility.
public static class GameSettings
{
    const string P = "sunscar.settings.";
    public static readonly string[] QualityNames = { "LOW", "MEDIUM", "HIGH" };
    // PERF2: each preset is a quality level with its own URP asset (shadows, SSAO, MSAA) + a cap on rendered height.
    // The window stays at native resolution; the 3D scene renders at most this many pixels high and is upscaled (FSR).
    static readonly string[] LevelNames = { "PC_Low", "PC_Medium", "PC" };
    static readonly int[] RenderHeights = { 900, 1200, 1600 };
    /// <summary>Test / command-line overrides (-gfx, -renderHeight); -1 = off.</summary>
    public static int QualityOverride = -1, RenderHeightOverride = -1;
    public static int EffectiveQuality => QualityOverride >= 0 ? Mathf.Clamp(QualityOverride, 0, QualityNames.Length - 1) : Quality;

    /// <summary>First-run preset from the GPU. The Editor stays on HIGH (review captures and VerifyHD expect it).</summary>
    public static int DefaultQuality()
    {
#if UNITY_EDITOR
        return 2;
#else
        string gpu = (SystemInfo.graphicsDeviceName ?? "").ToLowerInvariant();
        if (gpu.Contains("intel") || SystemInfo.graphicsMemorySize < 3000 || SystemInfo.processorCount <= 4) return 0;
        if (gpu.Contains("apple")) return gpu.Contains("max") || gpu.Contains("ultra") ? 2 : 1;   // base / Pro chips: MEDIUM
        return SystemInfo.batteryStatus != BatteryStatus.Unknown ? 1 : 2;                          // other laptops MEDIUM, desktops HIGH
#endif
    }

    static int Get(string k, int def) => PlayerPrefs.GetInt(P + k, def);
    static void Set(string k, int v) { PlayerPrefs.SetInt(P + k, v); PlayerPrefs.Save(); Apply(); }

    /// <summary>Audio sliders, 0..10 steps (10 = design level). Stored and applied by AudioSettingsStore (D3).</summary>
    public static int Music { get => AudioSettingsStore.GetSteps(AudioChannel.Music); set => AudioSettingsStore.SetSteps(AudioChannel.Music, value); }
    public static int Sfx { get => AudioSettingsStore.GetSteps(AudioChannel.Sfx); set => AudioSettingsStore.SetSteps(AudioChannel.Sfx, value); }
    public static int Engine { get => AudioSettingsStore.GetSteps(AudioChannel.Engine); set => AudioSettingsStore.SetSteps(AudioChannel.Engine, value); }
    public static int Ambient { get => AudioSettingsStore.GetSteps(AudioChannel.Ambient); set => AudioSettingsStore.SetSteps(AudioChannel.Ambient, value); }
    public static int Interface { get => AudioSettingsStore.GetSteps(AudioChannel.Interface); set => AudioSettingsStore.SetSteps(AudioChannel.Interface, value); }
    /// <summary>Index into QualityNames (mapped onto the project's quality levels).</summary>
    public static int Quality { get => Mathf.Clamp(Get("gfx", DefaultQuality()), 0, QualityNames.Length - 1); set => Set("gfx", Mathf.Clamp(value, 0, QualityNames.Length - 1)); }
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
        AudioSettingsStore.ApplyAll();
        int idx = System.Array.IndexOf(QualitySettings.names, LevelNames[EffectiveQuality]);
        if (idx >= 0 && QualitySettings.GetQualityLevel() != idx) QualitySettings.SetQualityLevel(idx, true);
        ApplyRenderScale();
    }

    /// <summary>Caps the rendered height (URP render scale) for the current preset and screen. Player only: in the Editor
    /// the asset on disk must not change. Re-run when the screen size changes (PerfLog watches it).</summary>
    public static void ApplyRenderScale()
    {
#if !UNITY_EDITOR
        var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        if (!rp || Screen.height <= 0) return;
        int cap = RenderHeightOverride > 0 ? RenderHeightOverride : RenderHeights[EffectiveQuality];
        float scale = Mathf.Clamp(cap / (float)Screen.height, 0.5f, 1f);
        if (Mathf.Abs(rp.renderScale - scale) > 0.005f) rp.renderScale = scale;
#endif
    }

    /// <summary>Player-car assists (ABS, gearbox) — RaceManager applies these once the car exists.</summary>
    public static void ApplyAssists(CarController car)
    {
        if (!car) return;
        if (PlayerPrefs.HasKey(P + "abs")) car.abs = Abs;
        if (PlayerPrefs.HasKey(P + "auto") && car.Drivetrain != null) car.Drivetrain.Automatic = AutoGearbox;
    }
}
