// AudioSettingsStore — the six AUDIO sliders of Settings (UI_POLISH_PLAN §4.12: Master, Music, SFX, Engine, Ambient,
// Interface; 0–10 steps), persisted in PlayerPrefs and applied to the static gain layer (AudioMix) immediately.
// Step 10 = the GAME_DESIGN_PLAN §6.7 design level (SFX 0.8, Ambient 0.35, Music 0.5, Engine 0.55 of SFX).
//
// The Settings screen binds:  int s = AudioSettingsStore.GetSteps(AudioChannel.Sfx);
//                             AudioSettingsStore.SetSteps(AudioChannel.Sfx, s ± 1);   // saves + applies + raises Changed
// Master keeps the existing key "sunscar.volume" (GameSession.MasterVolume → AudioListener.volume), so the current
// MainMenu volume row and the new slider stay in sync. The other keys are "sunscar.settings.audio.<name>".
using System;
using UnityEngine;

public enum AudioChannel { Master = 0, Music = 1, Sfx = 2, Engine = 3, Ambient = 4, Interface = 5 }

public static class AudioSettingsStore
{
    public const int Steps = 10;
    public const string Prefix = "sunscar.settings.audio.";
    static readonly string[] Keys = { GameSession.VolumeKey, Prefix + "music", Prefix + "sfx", Prefix + "engine", Prefix + "ambient", Prefix + "interface" };
    static readonly string[] Labels = { "MASTER", "MUSIC", "SFX", "ENGINE", "AMBIENT", "INTERFACE" };
    static readonly string[] Descriptions =
    {
        "Overall volume of the game.",
        "Menu music and radio.",
        "Cars, tyres, impacts, wind and road noise.",
        "Engine loudness inside SFX: your car and the AI cars.",
        "Crowds, markets, wildlife, waterfall and sea.",
        "Menu clicks, confirmations and stings.",
    };

    /// <summary>Raised after a slider changes (the UI refreshes its segment bar).</summary>
    public static event Action<AudioChannel> Changed;

    public static string Key(AudioChannel c) => Keys[(int)c];
    public static string Label(AudioChannel c) => Labels[(int)c];
    public static string Description(AudioChannel c) => Descriptions[(int)c];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot() => ApplyAll();

    /// <summary>0..1 value of a slider (1 = design level).</summary>
    public static float Get01(AudioChannel c)
    {
        if (c == AudioChannel.Master) return GameSession.MasterVolume;
        return Mathf.Clamp01(PlayerPrefs.GetFloat(Keys[(int)c], 1f));
    }

    public static int GetSteps(AudioChannel c) => Mathf.RoundToInt(Get01(c) * Steps);

    public static void SetSteps(AudioChannel c, int steps) => Set01(c, Mathf.Clamp(steps, 0, Steps) / (float)Steps);

    public static void Set01(AudioChannel c, float v)
    {
        v = Mathf.Clamp01(v);
        if (c == AudioChannel.Master) GameSession.MasterVolume = v;   // saves "sunscar.volume" + AudioListener.volume
        else { PlayerPrefs.SetFloat(Keys[(int)c], v); PlayerPrefs.Save(); }
        Apply(c, v);
        Changed?.Invoke(c);
    }

    /// <summary>Re-applies every saved slider (boot, scene load, tests).</summary>
    public static void ApplyAll()
    {
        for (int i = 0; i <= (int)AudioChannel.Interface; i++) Apply((AudioChannel)i, Get01((AudioChannel)i));
    }

    /// <summary>Restores the design levels (all sliders to 10).</summary>
    public static void ResetDefaults()
    {
        for (int i = 0; i <= (int)AudioChannel.Interface; i++) Set01((AudioChannel)i, 1f);
    }

    static void Apply(AudioChannel c, float v)
    {
        switch (c)
        {
            case AudioChannel.Master: AudioMix.Master = 1f; AudioListener.volume = v; break;
            case AudioChannel.Music: AudioMix.Music = AudioMix.DefaultMusic * v; break;
            case AudioChannel.Sfx: AudioMix.Sfx = AudioMix.DefaultSfx * v; break;
            case AudioChannel.Engine: AudioMix.Engine = AudioMix.EngineShare * v; break;
            case AudioChannel.Ambient: AudioMix.Ambient = AudioMix.DefaultAmbient * v; break;
            case AudioChannel.Interface: UISfx.UiVolume = v; break;
        }
    }
}
