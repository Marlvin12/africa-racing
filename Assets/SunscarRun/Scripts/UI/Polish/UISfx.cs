// UISfx — 2D UI sound player: a pool of 8 AudioSources on a DontDestroyOnLoad object, clips loaded from
// Resources/UI/Sfx/<cue name> (the files in UIStaging/ui_cues/, imported as: Force Mono, Load Type Decompress On Load,
// Compression PCM for < 0.2 s cues / Vorbis q70 for stings, Preload Audio Data on). A missing clip falls back to a
// synthesized blip (GAME_DESIGN_PLAN §6.7 UI recipes) so the UI is never silent.
// Gain: AudioMix.Master * AudioMix.Sfx * cue trim (static gain layer; route to the UI mixer group once one exists).
using System.Collections.Generic;
using UnityEngine;

public static class UISfx
{
    public enum Cue
    {
        Hover, Move, Select, Confirm, Back, Error, Locked, Toggle, SliderTick, Tab, TileSlide,
        Whoosh, WhooshShort, PanelOpen, PanelClose, CashTick, CashTotal, Purchase,
        StingLogo, StingLevelUp, StingPodium, StingRecord, PositionUp,
    }

    struct Spec { public string file; public float trim, minGap, pitchJitter; }

    // file = ui_cues/<file>.wav. trim in linear gain. minGap = rate limit (s) per cue. pitchJitter = ± fraction.
    static readonly Dictionary<Cue, Spec> Specs = new Dictionary<Cue, Spec>
    {
        { Cue.Hover,        new Spec { file = "ui_hover",          trim = 0.45f, minGap = 0.035f, pitchJitter = 0.04f } },
        { Cue.Move,         new Spec { file = "ui_move",           trim = 0.55f, minGap = 0.030f, pitchJitter = 0.03f } },
        { Cue.Select,       new Spec { file = "ui_select",         trim = 0.70f, minGap = 0.05f } },
        { Cue.Confirm,      new Spec { file = "ui_confirm",        trim = 0.80f, minGap = 0.10f } },
        { Cue.Back,         new Spec { file = "ui_back",           trim = 0.70f, minGap = 0.08f } },
        { Cue.Error,        new Spec { file = "ui_error",          trim = 0.75f, minGap = 0.15f } },
        { Cue.Locked,       new Spec { file = "ui_locked",         trim = 0.65f, minGap = 0.25f } },
        { Cue.Toggle,       new Spec { file = "ui_toggle",         trim = 0.60f, minGap = 0.05f } },
        { Cue.SliderTick,   new Spec { file = "ui_slider_tick",    trim = 0.40f, minGap = 0.03f, pitchJitter = 0f } },
        { Cue.Tab,          new Spec { file = "ui_tab",            trim = 0.60f, minGap = 0.08f } },
        { Cue.TileSlide,    new Spec { file = "ui_tile_slide",     trim = 0.35f, minGap = 0.03f, pitchJitter = 0.06f } },
        { Cue.Whoosh,       new Spec { file = "ui_whoosh",         trim = 0.55f, minGap = 0.30f } },
        { Cue.WhooshShort,  new Spec { file = "ui_whoosh_short",   trim = 0.50f, minGap = 0.10f, pitchJitter = 0.05f } },
        { Cue.PanelOpen,    new Spec { file = "ui_panel_open",     trim = 0.60f, minGap = 0.10f } },
        { Cue.PanelClose,   new Spec { file = "ui_panel_close",    trim = 0.60f, minGap = 0.10f } },
        { Cue.CashTick,     new Spec { file = "ui_cash_tick",      trim = 0.30f, minGap = 0.05f, pitchJitter = 0.02f } },  // 20 Hz max
        { Cue.CashTotal,    new Spec { file = "ui_cash_total",     trim = 0.85f, minGap = 0.20f } },
        { Cue.Purchase,     new Spec { file = "ui_purchase",       trim = 0.85f, minGap = 0.20f } },
        { Cue.StingLogo,    new Spec { file = "sting_logo",        trim = 0.90f, minGap = 1.00f } },
        { Cue.StingLevelUp, new Spec { file = "sting_levelup",     trim = 0.85f, minGap = 0.80f } },
        { Cue.StingPodium,  new Spec { file = "sting_podium",      trim = 0.85f, minGap = 1.00f } },
        { Cue.StingRecord,  new Spec { file = "sting_record",      trim = 0.85f, minGap = 0.80f } },
        { Cue.PositionUp,   new Spec { file = "sting_position_up", trim = 0.55f, minGap = 0.40f } },
    };

    const int Voices = 8;
    static AudioSource[] pool;
    static int next;
    static readonly Dictionary<Cue, AudioClip> clips = new Dictionary<Cue, AudioClip>();
    static readonly Dictionary<Cue, float> lastPlayed = new Dictionary<Cue, float>();
    /// <summary>Extra UI bus trim (Settings → Audio → Interface). 0..1.</summary>
    public static float UiVolume = 1f;
    /// <summary>Last cue played (tests: assert a click made a sound).</summary>
    public static Cue? LastCue { get; private set; }
    /// <summary>Cues actually played since start (tests: every interaction must add at least one).</summary>
    public static int PlayCount { get; private set; }

    static void Ensure()
    {
        if (pool != null && pool.Length > 0 && pool[0]) return;
        var go = new GameObject("UISfx") { hideFlags = HideFlags.DontSave };
        Object.DontDestroyOnLoad(go);
        pool = new AudioSource[Voices];
        for (int i = 0; i < Voices; i++)
        {
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = 0f; s.ignoreListenerPause = true;   // plays while paused (AudioListener.pause)
            s.priority = 32;
            pool[i] = s;
        }
    }

    public static void Play(Cue cue, float volume = 1f, float pitch = 1f)
    {
        if (!Application.isPlaying) return;
        Ensure();
        var spec = Specs[cue];
        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(cue, out var t) && now - t < spec.minGap) return;
        lastPlayed[cue] = now;
        var clip = Clip(cue, spec);
        if (!clip) return;
        var src = pool[next]; next = (next + 1) % Voices;
        src.pitch = pitch * (1f + Random.Range(-spec.pitchJitter, spec.pitchJitter));
        src.PlayOneShot(clip, Mathf.Clamp01(volume * spec.trim * UiVolume * AudioMix.Master * AudioMix.Sfx));
        LastCue = cue;
        PlayCount++;
    }

    static AudioClip Clip(Cue cue, Spec spec)
    {
        if (clips.TryGetValue(cue, out var c) && c) return c;
        c = Resources.Load<AudioClip>("UI/Sfx/" + spec.file);
        if (!c) c = Synth(cue);
        clips[cue] = c;
        return c;
    }

    // ---- fallbacks (GAME_DESIGN_PLAN §6.7 UI): never silent even before the builder imports ui_cues ----
    static AudioClip Synth(Cue cue)
    {
        switch (cue)
        {
            case Cue.Hover: case Cue.Move: case Cue.SliderTick: case Cue.TileSlide: return Noise("ui hover", 0.010f, 0.5f);
            case Cue.Back: return Tones("ui back", 0.08f, 990f, 660f);
            case Cue.Error: case Cue.Locked: return Square("ui error", 0.12f, 140f);
            case Cue.CashTick: return Tones("ui cash", 0.015f, 1760f);
            case Cue.PositionUp: return Tones("ui up", 0.09f, 784f, 1047f);
            case Cue.StingLevelUp: case Cue.StingPodium: case Cue.StingRecord: case Cue.StingLogo: return Tones("ui sting", 0.12f, 523f, 659f, 784f);
            case Cue.Whoosh: case Cue.WhooshShort: return Noise("ui whoosh", 0.35f, 0.25f);
            default: return Tones("ui confirm", 0.08f, 660f, 990f);
        }
    }

    const int Rate = 44100;

    static AudioClip Make(string name, float[] d)
    {
        int fade = Mathf.Min(d.Length / 2, Rate * 5 / 1000);   // 5 ms ends
        for (int i = 0; i < fade; i++) { float k = i / (float)fade; d[i] *= k; d[d.Length - 1 - i] *= k; }
        var clip = AudioClip.Create(name, d.Length, 1, Rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    static AudioClip Tones(string name, float each, params float[] hz)
    {
        int n = Mathf.CeilToInt(each * Rate);
        var d = new float[n * hz.Length];
        for (int k = 0; k < hz.Length; k++)
            for (int i = 0; i < n; i++)
            {
                float env = Mathf.Exp(-4f * i / n);
                d[k * n + i] = 0.35f * env * Mathf.Sin(2f * Mathf.PI * hz[k] * i / Rate);
            }
        return Make(name, d);
    }

    static AudioClip Square(string name, float seconds, float hz)
    {
        int n = Mathf.CeilToInt(seconds * Rate);
        var d = new float[n];
        for (int i = 0; i < n; i++) d[i] = 0.25f * (Mathf.Repeat(hz * i / (float)Rate, 1f) < 0.5f ? 1f : -1f) * (1f - i / (float)n);
        return Make(name, d);
    }

    static AudioClip Noise(string name, float seconds, float gain)
    {
        int n = Mathf.CeilToInt(seconds * Rate);
        var d = new float[n];
        var rng = new System.Random(7);
        float prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            float hp = w - prev; prev = w;                 // crude high-pass: tick, not hiss
            float env = Mathf.Sin(Mathf.PI * i / n);
            d[i] = gain * hp * env;
        }
        return Make(name, d);
    }
}
