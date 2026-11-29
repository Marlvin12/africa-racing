// WorldAudioConfig — every world-audio tunable in one asset (D3, docs/WORLD_AUDIO_PLAN.md).
// The builder creates Assets/SunscarRun/ScriptableObjects/Audio/WorldAudio.asset once (only if missing, like the
// TrackConfig assets) and assigns it to WorldAudio.config. Without an asset, WorldAudio uses WorldAudioConfig.Default.
using UnityEngine;

[System.Serializable]
public struct SurfacePreset
{
    [Tooltip("Rumble: low-passed noise level at rumbleFullSpeed")] public float rumble;
    [Tooltip("Rumble low-pass cutoff (Hz)")] public float rumbleHz;
    [Tooltip("Gravel / grit impulses per metre travelled")] public float gritPerMetre;
    public float grit;
    [Tooltip("Tyre roll: band-passed noise level at 40 m/s")] public float roll;
    [Tooltip("Tyre roll band centre at standstill (Hz); + rollHzPerMps · v")] public float rollHz;
    [Tooltip("Spray hiss (wet), high-passed noise")] public float hiss;
    [Tooltip("Pulse rate per metre for cobbles (0 = none)")] public float bumpsPerMetre;

    public static SurfacePreset Make(float rumble, float rumbleHz, float gritPerMetre, float grit, float roll, float rollHz, float hiss, float bumps)
        => new SurfacePreset { rumble = rumble, rumbleHz = rumbleHz, gritPerMetre = gritPerMetre, grit = grit, roll = roll, rollHz = rollHz, hiss = hiss, bumpsPerMetre = bumps };
}

[CreateAssetMenu(menuName = "Sunscar Run/World Audio Config", fileName = "WorldAudio")]
public class WorldAudioConfig : ScriptableObject
{
    [Header("AI engines (GAME_DESIGN_PLAN §6.7: LOW + MID layers, 3D, min 5 / max 120, doppler 0.5)")]
    [Range(0, 6)] public int aiVoices = 3;
    public float aiMinDistance = 5f, aiMaxDistance = 120f;
    [Range(0f, 1f)] public float aiDoppler = 0.5f;
    [Tooltip("AI engine level relative to the player's engine bus")] public float aiEngineTrim = 0.8f;
    [Tooltip("± per-car pitch offset (fraction), deterministic from the racer number")] public float aiPitchSpread = 0.04f;
    [Tooltip("A voiced car keeps its voice unless another is closer than dist·(1 − h) − m")] [Range(0f, 0.5f)] public float aiHysteresis = 0.15f;
    public float aiHysteresisMetres = 4f;
    public float aiReassignInterval = 0.1f;
    [Tooltip("Fade-out before a voice jumps to another car (s)")] public float aiSwapFade = 0.08f;

    [Header("Wind (pink noise, LP 300 + 15·v Hz, gain ∝ speed01²)")]
    public float windGain = 0.30f;
    public float windBaseHz = 300f, windHzPerMps = 15f;
    [Range(0f, 0.5f)] public float windGustDepth = 0.15f;

    [Header("Road: rumble, grit, tyre roll, curb thrum")]
    public float roadTrim = 1f;
    [Tooltip("Speed (m/s) at which rumble reaches its preset level")] public float rumbleFullSpeed = 30f;
    public float rollHzPerMps = 8f;
    [Tooltip("Curb pulses: 35 Hz + 70 Hz bursts at speed / curbSpacing")] public float curbGain = 0.25f;
    public float curbSpacing = 1f, curbHz1 = 35f, curbHz2 = 70f, curbDecay = 0.035f;
    [Tooltip("Indexed by SurfaceKind: Asphalt, Wet, Cobble, Curb, Dirt, Rough")]
    public SurfacePreset[] surfaces =
    {
        SurfacePreset.Make(0.10f,  90f, 0.0f, 0.00f, 0.07f,  500f, 0.00f, 0f),    // Asphalt: smooth hum
        SurfacePreset.Make(0.10f,  90f, 0.0f, 0.00f, 0.05f,  450f, 0.12f, 0f),    // Wet: + spray hiss
        SurfacePreset.Make(0.16f, 120f, 0.0f, 0.00f, 0.08f,  420f, 0.00f, 6.5f),  // Cobble: setts every ~15 cm
        SurfacePreset.Make(0.12f, 100f, 0.0f, 0.00f, 0.07f,  480f, 0.00f, 0f),    // Curb: base + the curb pulse layer
        SurfacePreset.Make(0.16f, 150f, 1.2f, 0.20f, 0.10f,  350f, 0.00f, 0f),    // Dirt: laterite road, pebble ticks
        SurfacePreset.Make(0.26f, 190f, 3.0f, 0.30f, 0.12f,  300f, 0.00f, 0f),    // Rough: verge / savanna / ground
    };

    [Header("Ambience (gain per AmbienceKind; × AudioMix.Ambient)")]
    [Tooltip("MarketBed, KombiRank, Crowd, SavannaWind, Insects, Birds, Waterfall, SeaWaves, Gulls, CityHum")]
    public float[] ambienceTrim = { 1f, 1f, 1f, 0.8f, 0.6f, 0.7f, 1.2f, 1f, 0.7f, 0.6f };
    [Tooltip("Crowd swells when any car is within this distance of the emitter (m)")] public float swellRadius = 40f;
    public float swellAttack = 1.5f, swellRelease = 2f;
    [Tooltip("Swell hold after the player finishes / at GO (s)")] public float finishSwellHold = 4f;
    [Tooltip("Extra crowd emitters made from clusters of Crowd components (0 = off)")] [Range(0, 8)] public int maxAutoCrowd = 5;
    public float autoCrowdClusterRadius = 35f;
    [Tooltip("Emitters are disabled (no OnAudioFilterRead) beyond maxDistance + this")] public float cullMargin = 15f;

    [Header("Optional CC0 idle layer under the player synth (WORLD_AUDIO_PLAN §5; off until the A/B says yes)")]
    public bool idleLayer = false;
    public AudioClip idleClip;
    [Tooltip("Resources path tried when idleClip is empty")] public string idleClipResource = "Audio/Garage/oga_domasx2_loop_1_0";
    [Tooltip("Fundamental of the idle clip (Hz). oga_domasx2_loop_1_0 measures ≈ 60 Hz = 1200 rpm / 20.")] public float idleRootHz = 60f;
    public float idleGain = 0.35f;
    [Tooltip("Idle layer fades out between idleRpm + a and idleRpm + b")] public float idleFadeFrom = 200f, idleFadeTo = 1300f;

    static WorldAudioConfig fallback;
    /// <summary>Runtime instance with the defaults above (used when no asset is assigned).</summary>
    public static WorldAudioConfig Default
    {
        get
        {
            if (!fallback) { fallback = CreateInstance<WorldAudioConfig>(); fallback.name = "WorldAudio (defaults)"; fallback.hideFlags = HideFlags.DontSave; }
            return fallback;
        }
    }

    public SurfacePreset Surface(SurfaceKind k)
    {
        int i = (int)k;
        return surfaces != null && i < surfaces.Length ? surfaces[i] : default;
    }

    public float AmbienceTrim(AmbienceKind k)
    {
        int i = (int)k;
        return ambienceTrim != null && i < ambienceTrim.Length ? ambienceTrim[i] : 1f;
    }
}
