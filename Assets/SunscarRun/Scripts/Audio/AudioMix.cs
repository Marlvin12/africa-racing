// REPLACES Assets/SunscarRun/Scripts/Audio/AudioMix.cs (D3, docs/WORLD_AUDIO_PLAN.md §4).
// Static gain layer (GAME_DESIGN_PLAN §6.7): every synthesized and sampled source multiplies these in. Settings sliders
// write them through AudioSettingsStore. Unity cannot create an AudioMixer asset from script, so this stays the mixer.
//
// Changes from the original: Engine is a settable field (was const 0.55; existing reads `AudioMix.Engine` still compile),
// the design defaults are named constants, and Master stays 1: the Master slider drives AudioListener.volume through
// GameSession.MasterVolume (key "sunscar.volume"), which also covers clip sources that never read AudioMix.
public static class AudioMix
{
    public const float DefaultSfx = 0.8f, DefaultAmbient = 0.35f, DefaultMusic = 0.5f;
    /// <summary>Engine share of the SFX bus at slider 10.</summary>
    public const float EngineShare = 0.55f;

    /// <summary>Kept at 1. Master volume is AudioListener.volume (GameSession.MasterVolume), applied once for every source.</summary>
    public static float Master = 1f;
    public static float Sfx = DefaultSfx;
    public static float Ambient = DefaultAmbient;
    public static float Music = DefaultMusic;
    /// <summary>Engine share of the SFX bus (player engine and AI engines). Settings → Engine scales it.</summary>
    public static float Engine = EngineShare;

    /// <summary>Ambience level while paused (UI_POLISH_PLAN §4.10: −6 dB).</summary>
    public const float PauseAmbientDuck = 0.5f;
}
