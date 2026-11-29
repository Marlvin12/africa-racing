// IdleSampleLayer — OPTIONAL: the CC0 garage idle loop under the player's EngineSynth, at idle only
// (D3, docs/WORLD_AUDIO_PLAN.md §5). Off by default (WorldAudioConfig.idleLayer = false) until the A/B test says it helps.
// Clip: UIStaging/engine/oga_domasx2_loop_1_0.wav (domasx2, CC0; fundamental ≈ 60 Hz = the synth's 1200 rpm idle f0),
// imported to Assets/SunscarRun/Resources/Audio/Garage/ (Force Mono, Decompress On Load, PCM, Load In Background off).
// pitch = (rpm / 20) / idleRootHz; level = idleGain × (1 − smoothstep(idle + 200, idle + 1300, rpm)) × (throttle < 0.15 ? 1 : 0.4).
// It is a plain clip source (no OnAudioFilterRead), 2D like the player synth. Force = 0 / 1 overrides it for the A/B.
using UnityEngine;

public class IdleSampleLayer : MonoBehaviour
{
    /// <summary>A/B override: -1 = follow the config, 0 = force off, 1 = force on.</summary>
    public static int Force = -1;

    public CarController car;
    public RaceManager loop;
    public WorldAudioConfig cfg;
    public AudioSource Source { get; private set; }
    public float Level { get; private set; }

    public static IdleSampleLayer Create(Transform parent, CarController car, RaceManager loop, WorldAudioConfig cfg)
    {
        var clip = cfg.idleClip ? cfg.idleClip : (string.IsNullOrEmpty(cfg.idleClipResource) ? null : Resources.Load<AudioClip>(cfg.idleClipResource));
        if (!clip) return null;
        var go = new GameObject("Engine Idle Sample (CC0)");
        go.transform.SetParent(parent, false);
        var src = go.AddComponent<AudioSource>();
        src.clip = clip; src.loop = true; src.playOnAwake = false; src.spatialBlend = 0f; src.volume = 0f; src.priority = 64;
        var l = go.AddComponent<IdleSampleLayer>();
        l.car = car; l.loop = loop; l.cfg = cfg; l.Source = src;
        src.Play();
        return l;
    }

    void Update()
    {
        if (!car || !Source) return;
        bool on = Force < 0 ? cfg.idleLayer : Force == 1;
        bool paused = loop && loop.Paused;
        float idle = car.Drivetrain != null ? car.Drivetrain.config.idleRpm : 1200f;
        float rpm = car.Rpm;
        float fade = 1f - Dsp.Smooth01(idle + cfg.idleFadeFrom, idle + cfg.idleFadeTo, rpm);
        float thr = Mathf.Clamp01(car.Throttle);
        float target = on && !paused ? cfg.idleGain * fade * (thr < 0.15f ? 1f : 0.4f) : 0f;
        Level = Mathf.MoveTowards(Level, target, Time.unscaledDeltaTime * 4f);
        Source.volume = Level * AudioMix.Master * AudioMix.Sfx * AudioMix.Engine;
        Source.pitch = Mathf.Clamp(rpm / EngineSynth.RpmPerHz / Mathf.Max(1f, cfg.idleRootHz), 0.5f, 3f);
    }
}
