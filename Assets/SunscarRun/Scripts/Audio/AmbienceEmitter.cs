// AmbienceEmitter — one procedural 3D ambience source (D3, docs/WORLD_AUDIO_PLAN.md §3; GAME_DESIGN_PLAN §6.7 recipes).
// Kinds:
//   MarketBed   brown noise LP 800 Hz + chatter (noise through 700 / 1200 Hz band-passes, 0.15–0.5 s bursts, ~6/s)
//   KombiRank   light chatter + kombi horns (300 + 375 Hz square dyad, 0.35 s or a double toot, every 6–15 s) + diesel idle
//   Crowd       murmur bed; swell = noise LP 2.5 kHz + claps, 1.5 s attack / 2 s release (WorldAudio raises `swell`)
//   SavannaWind pink noise, LP 220–820 Hz driven by a slow random gust, + grass rustle
//   Insects     cicada (4.6 kHz band, 48 Hz pulse train, 4–9 s phrases) + cricket chirps (4.2 kHz, 3 pulses)
//   Birds       random chirp phrases (2.2–3.6 kHz sweeps) + a Cape turtle dove coo now and then
//   Waterfall   brown noise LP 450 Hz + pink LP 1.8 kHz, slow surge (Victoria Falls roar)
//   SeaWaves    two overlapping 7–12 s swells: pink noise through a breaking LP sweep + backwash fizz, low bed
//   Gulls       "kyow" calls (1.4→1.8→0.95 kHz glide, harmonics, 55 Hz roughness), 1–4 per phrase every 3–10 s
//   CityHum     distant town bed (brown LP 300 + slow traffic swell + a far horn now and then)
// A spatial emitter plays SynthClip.Dc and multiplies into it (see SynthDsp.cs); a `follow` emitter is a 2D bed.
// `line` makes a line source (falls curtain, shoreline, grandstand): WorldAudio moves the emitter to the point of
// the polyline nearest the listener. WorldAudio also sets targetGain (Ambient bus) and culls far emitters.
// OnAudioFilterRead is allocation-free (talker state lives in a fixed array made in Awake).
using UnityEngine;

public enum AmbienceKind { MarketBed = 0, KombiRank = 1, Crowd = 2, SavannaWind = 3, Insects = 4, Birds = 5, Waterfall = 6, SeaWaves = 7, Gulls = 8, CityHum = 9 }

public class AmbienceEmitter : MonoBehaviour
{
    public AmbienceKind kind;
    [Tooltip("Level before the Ambient bus and the per-kind trim")] public float level = 1f;
    [Tooltip("2D bed that follows the listener (no distance attenuation, never culled)")] public bool follow;
    [Tooltip("Optional polyline (world space): the emitter sits at the point nearest the listener")] public Vector3[] line;
    public uint seed = 1;

    // ---- main thread → audio thread ----
    public volatile float targetGain;
    public volatile float swell;           // 0..1 (Crowd)
    public volatile float swellAttack = 1.5f, swellRelease = 2f;

    // ---- read-only for tests ----
    public float Gain => gain;
    public float SwellLevel => swellEnv;
    public AudioSource Source { get; private set; }
    public bool Spatial => !follow;

    int sampleRate = 48000;
    float gain;
    XorNoise rng;
    PinkNoise pink;
    BrownNoise brown;
    OnePole lp1, lp2, lp3, hp1;

    // chatter
    struct Talker { public float left, env, fc; public Svf svf; public double syl; public float sylHz; }
    Talker[] talkers;
    float nextBurst, chatA = 0.001f;
    // horn / diesel
    float hornWait = 4f, hornOn, hornGap, hornLen, hornEnv, hornPitch = 1f; int hornSeq;
    double hornPh1, hornPh2, diesel;
    // crowd
    float swellEnv, clapEnv, clapSign = 1f;
    // wind
    float gustTarget = 0.4f, gustVal = 0.4f, gustWait;
    // insects
    double cicadaAm, cricketPh; float phraseT, phraseLen = 6f, phraseGap = 2f, chirpT = 1f, chirpWait = 0.7f, cricketEnv; Svf cicada;
    // birds
    float songWait = 1f, noteT, noteDur, noteF0, noteF1, noteGap, doveWait = 6f, doveT = -1f; int notesLeft; bool inNote; double birdPh, dovePh;
    // waves
    float waveT1, waveP1 = 9f, waveT2 = 4.5f, waveP2 = 11f; OnePole wave1, wave2;
    double surgePh;
    // gulls
    float callWait = 2f, callT = -1f, callDur, callGap, callK = 1f; int callsLeft; double gullPh, gullAm;
    // city
    float farHornWait = 12f, farHornT = -1f; double farPh1, farPh2;

    public static AmbienceEmitter Create(Transform parent, string name, AmbienceKind kind, Vector3 pos, float level, float minDistance, float maxDistance,
                                         bool follow, Vector3[] line, uint seed)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var src = SynthClip.MakeSource(go, !follow, minDistance, maxDistance, 160);
        var e = go.AddComponent<AmbienceEmitter>();
        e.kind = kind; e.level = level; e.follow = follow; e.line = line; e.seed = seed == 0 ? 1u : seed;
        e.Source = src;
        e.Init();
        e.enabled = false;   // WorldAudio enables (and then plays) it when in range
        return e;
    }

    void Awake() { if (talkers == null) Init(); }

    void Init()
    {
        sampleRate = AudioSettings.outputSampleRate;
        rng = new XorNoise(0x2545F491u ^ (seed * 2654435761u));
        talkers = new Talker[4];
        chatA = Dsp.Glide(0.02f, sampleRate);
        nextBurst = rng.Range(0.05f, 0.3f);
        hornWait = rng.Range(2f, 9f);
        waveT1 = rng.Range(0f, 9f); waveT2 = rng.Range(0f, 11f);
        callWait = rng.Range(0.5f, 6f); songWait = rng.Range(0.3f, 4f); doveWait = rng.Range(4f, 14f);
        phraseLen = rng.Range(4f, 9f); phraseT = rng.Range(0f, phraseLen);
        if (!Source) Source = GetComponent<AudioSource>();
    }

    /// <summary>Point of the line nearest p (or the emitter position without a line).</summary>
    public Vector3 Nearest(Vector3 p)
    {
        if (line == null || line.Length == 0) return transform.position;
        if (line.Length == 1) return line[0];
        Vector3 best = line[0]; float bd = float.MaxValue;
        for (int i = 0; i + 1 < line.Length; i++)
        {
            Vector3 a = line[i], ab = line[i + 1] - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            Vector3 q = a + ab * t;
            float d = (q - p).sqrMagnitude;
            if (d < bd) { bd = d; best = q; }
        }
        return best;
    }

    void OnAudioFilterRead(float[] data, int channels)
    {
        var scope = DspStats.Scope.Begin(DspCategory.Ambience);
        float sr = sampleRate, dt = 1f / sr;
        float tg = targetGain, gG = Dsp.Glide(0.25f, sr);
        bool sp = !follow;
        switch (kind)
        {
            case AmbienceKind.MarketBed:
            {
                float aBed = OnePole.Coef(800f, sr);
                for (int i = 0; i < data.Length; i += channels)
                {
                    gain += (tg - gain) * gG;
                    float w = rng.Next();
                    float v = lp1.Lp(brown.Next(w), aBed) * 0.55f + Chatter(w, dt, sr, 6f, 700f, 1200f, 0f) * 0.9f;
                    Dsp.Out(data, i, channels, Dsp.SoftClip(v * gain), sp);
                }
                break;
            }
            case AmbienceKind.KombiRank:
            {
                float aHorn = OnePole.Coef(1800f, sr), aDiesel = OnePole.Coef(120f, sr), aEnv = Dsp.Glide(0.005f, sr);
                for (int i = 0; i < data.Length; i += channels)
                {
                    gain += (tg - gain) * gG;
                    float w = rng.Next();
                    float v = Chatter(w, dt, sr, 3f, 700f, 1200f, 0f) * 0.6f;
                    // horns
                    hornWait -= dt;
                    if (hornWait <= 0f && hornOn <= 0f && hornSeq <= 0)
                    {
                        bool dbl = rng.Next01() < 0.4f;
                        hornSeq = dbl ? 2 : 1; hornLen = dbl ? 0.15f : 0.35f; hornOn = hornLen; hornPitch = rng.Range(0.96f, 1.04f);
                        hornWait = rng.Range(6f, 15f);
                    }
                    if (hornOn > 0f) { hornOn -= dt; if (hornOn <= 0f) { hornSeq--; if (hornSeq > 0) hornGap = 0.08f; } }
                    else if (hornGap > 0f) { hornGap -= dt; if (hornGap <= 0f) hornOn = hornLen; }
                    hornEnv += ((hornOn > 0f ? 1f : 0f) - hornEnv) * aEnv;
                    if (hornEnv > 1e-4f)
                    {
                        hornPh1 = Dsp.Wrap(hornPh1 + 300f * hornPitch * dt); hornPh2 = Dsp.Wrap(hornPh2 + 375f * hornPitch * dt);
                        float sq = (hornPh1 < 0.5 ? 0.5f : -0.5f) + (hornPh2 < 0.5 ? 0.5f : -0.5f);
                        v += lp2.Lp(sq, aHorn) * hornEnv * 0.55f;
                    }
                    // diesel idle of the parked kombis
                    diesel = Dsp.Wrap(diesel + 24.0 * dt);
                    v += lp3.Lp(brown.Next(w), aDiesel) * (0.6f + 0.4f * Dsp.Sin01(diesel)) * 0.5f;
                    Dsp.Out(data, i, channels, Dsp.SoftClip(v * gain), sp);
                }
                break;
            }
            case AmbienceKind.Crowd:
            {
                float a25 = OnePole.Coef(2500f, sr), aClap = OnePole.Coef(1500f, sr);
                float up = dt / Mathf.Max(0.05f, swellAttack), down = dt / Mathf.Max(0.05f, swellRelease), st = swell;
                float clapDecay = Mathf.Exp(-dt / 0.004f);
                for (int i = 0; i < data.Length; i += channels)
                {
                    gain += (tg - gain) * gG;
                    swellEnv = swellEnv < st ? Mathf.Min(st, swellEnv + up) : Mathf.Max(st, swellEnv - down);
                    float w = rng.Next();
                    float v = Chatter(w, dt, sr, 9f, 500f, 900f, 1400f) * 0.55f;
                    float roar = lp2.Lp(lp1.Lp(w, a25), a25);
                    v += roar * (0.08f + 1.5f * swellEnv);
                    if (swellEnv > 0.02f)
                    {
                        if (rng.Next01() < 160f * swellEnv * dt) { clapEnv = 0.5f + 0.5f * rng.Next01(); clapSign = -clapSign; }
                        clapEnv *= clapDecay;
                        v += hp1.Hp(clapEnv * clapSign * (0.5f + 0.5f * w), aClap) * swellEnv * 0.8f;
                    }
                    Dsp.Out(data, i, channels, Dsp.SoftClip(v * gain), sp);
                }
                break;
            }
            case AmbienceKind.SavannaWind:
            {
                float aG = Dsp.Glide(1.5f, sr);
                for (int i = 0; i < data.Length; i += channels)
                {
                    gain += (tg - gain) * gG;
                    gustWait -= dt;
                    if (gustWait <= 0f) { gustTarget = rng.Range(0.1f, 1f); gustWait = rng.Range(2f, 5f); }
                    gustVal += (gustTarget - gustVal) * aG;
                    float a = Mathf.Min(0.9f, Dsp.TwoPi * (220f + 600f * gustVal) / sr);
                    float w = rng.Next();
                    float v = lp2.Lp(lp1.Lp(pink.Next(w), a), a) * (0.35f + 0.65f * gustVal) * 2.2f;
                    v += hp1.Hp(w, 0.5f) * gustVal * gustVal * 0.05f;
                    Dsp.Out(data, i, channels, Dsp.SoftClip(v * gain), sp);
                }
                break;
            }
            case AmbienceKind.Insects:
            {
                float fC = Svf.F(4600f, sr), qC = 1f / 6f, aEnv = Dsp.Glide(0.002f, sr);
                for (int i = 0; i < data.Length; i += channels)
                {
                    gain += (tg - gain) * gG;
                    float w = rng.Next();
                    phraseT += dt;
                    if (phraseT >= phraseLen + phraseGap) { phraseT = 0f; phraseLen = rng.Range(4f, 9f); phraseGap = rng.Range(1f, 4f); }
                    float pe = phraseT < phraseLen ? Mathf.Sin(Mathf.PI * phraseT / phraseLen) : 0f;
                    float v = 0f;
                    if (pe > 1e-3f)
                    {
                        cicadaAm = Dsp.Wrap(cicadaAm + 48.0 * dt);
                        float s = 0.5f + 0.5f * Dsp.Sin01(cicadaAm);
                        v += cicada.Band(w, fC, qC) * s * s * pe * 0.3f;
                    }
                    chirpT += dt;
                    if (chirpT >= chirpWait) { chirpT = 0f; chirpWait = rng.Range(0.5f, 0.9f); }
                    bool on = chirpT < 0.108f && ((int)(chirpT / 0.018f) & 1) == 0;
                    cricketEnv += ((on ? 1f : 0f) - cricketEnv) * aEnv;
                    if (cricketEnv > 1e-4f) { cricketPh = Dsp.Wrap(cricketPh + 4200.0 * dt); v += Dsp.Sin01(cricketPh) * cricketEnv * 0.12f; }
                    Dsp.Out(data, i, channels, Dsp.SoftClip(v * gain), sp);
                }
                break;
            }
            case AmbienceKind.Birds:
            {
                float aDove = OnePole.Coef(900f, sr);
                for (int i = 0; i < data.Length; i += channels)
                {
                    gain += (tg - gain) * gG;
                    float v = 0f;
                    // songbird phrases
                    if (!inNote && notesLeft <= 0)
                    {
                        songWait -= dt;
                        if (songWait <= 0f) { notesLeft = 2 + (int)(rng.Next01() * 5f); songWait = rng.Range(1.5f, 6f); noteGap = 0f; }
                    }
                    if (!inNote && notesLeft > 0)
                    {
                        noteGap -= dt;
                        if (noteGap <= 0f)
                        {
                            inNote = true; noteT = 0f; noteDur = rng.Range(0.06f, 0.16f);
                            noteF0 = rng.Range(2200f, 3600f); noteF1 = noteF0 * rng.Range(0.7f, 1.5f); notesLeft--;
                        }
                    }
                    if (inNote)
                    {
                        float x = noteT / noteDur;
                        float f = noteF0 + (noteF1 - noteF0) * x;
                        birdPh = Dsp.Wrap(birdPh + f * dt);
                        float env = Mathf.Sin(Mathf.PI * x);
                        v += (Dsp.Sin01(birdPh) + 0.15f * Dsp.Sin01(birdPh * 2.0)) * env * 0.3f;
                        noteT += dt;
                        if (noteT >= noteDur) { inNote = false; noteGap = rng.Range(0.04f, 0.12f); }
                    }
                    // Cape turtle dove: 3 soft coos
                    if (doveT < 0f) { doveWait -= dt; if (doveWait <= 0f) { doveT = 0f; doveWait = rng.Range(8f, 16f); } }
                    else
                    {
                        float cyc = 0.37f, k = doveT % cyc; int note = (int)(doveT / cyc);
                        if (note >= 3) doveT = -1f;
                        else
                        {
                            float x = k / 0.25f;
                            if (x < 1f)
                            {
                                float f = (note == 1 ? 440f : 410f) - 30f * x;
                                dovePh = Dsp.Wrap(dovePh + f * dt);
                                v += lp1.Lp(Dsp.Sin01(dovePh), aDove) * Mathf.Sin(Mathf.PI * x) * 0.35f;
                            }
                            doveT += dt;
                        }
                    }
                    Dsp.Out(data, i, channels, v * gain, sp);
                }
                break;
            }
            case AmbienceKind.Waterfall:
            {
                float aLow = OnePole.Coef(450f, sr), aMid = OnePole.Coef(1800f, sr);
                for (int i = 0; i < data.Length; i += channels)
                {
                    gain += (tg - gain) * gG;
                    float w = rng.Next();
                    surgePh = Dsp.Wrap(surgePh + 0.08 * dt);
                    float surge = 1f + 0.1f * Dsp.Sin01(surgePh);
                    float v = lp2.Lp(lp1.Lp(brown.Next(w), aLow), aLow) * 1.3f + lp3.Lp(pink.Next(w), aMid) * 0.45f;
                    Dsp.Out(data, i, channels, Dsp.SoftClip(v * surge * gain), sp);
                }
                break;
            }
            case AmbienceKind.SeaWaves:
            {
                float aBed = OnePole.Coef(200f, sr), aFizz = OnePole.Coef(3500f, sr);
                for (int i = 0; i < data.Length; i += channels)
                {
                    gain += (tg - gain) * gG;
                    float w = rng.Next();
                    float p = pink.Next(w);
                    float e1 = Wave(ref waveT1, ref waveP1, dt), e2 = Wave(ref waveT2, ref waveP2, dt);
                    float a1 = Mathf.Min(0.9f, Dsp.TwoPi * (300f + 2200f * e1) / sr), a2 = Mathf.Min(0.9f, Dsp.TwoPi * (300f + 2200f * e2) / sr);
                    float v = wave1.Lp(p, a1) * e1 * 1.6f + wave2.Lp(p, a2) * e2 * 1.3f;
                    v += lp1.Lp(brown.Next(w), aBed) * 0.25f;
                    v += hp1.Hp(w, aFizz) * (e1 * e1 + e2 * e2) * 0.05f;
                    Dsp.Out(data, i, channels, Dsp.SoftClip(v * gain), sp);
                }
                break;
            }
            case AmbienceKind.Gulls:
            {
                for (int i = 0; i < data.Length; i += channels)
                {
                    gain += (tg - gain) * gG;
                    float v = 0f;
                    if (callT < 0f)
                    {
                        if (callsLeft > 0) { callGap -= dt; if (callGap <= 0f) { callT = 0f; callDur = rng.Range(0.25f, 0.45f); callsLeft--; } }
                        else { callWait -= dt; if (callWait <= 0f) { callsLeft = 1 + (int)(rng.Next01() * 4f); callWait = rng.Range(3f, 10f); callK = rng.Range(0.9f, 1.15f); callGap = 0f; } }
                    }
                    else
                    {
                        float x = callT / callDur;
                        float f = (x < 0.25f ? Mathf.Lerp(1400f, 1800f, x / 0.25f) : Mathf.Lerp(1800f, 950f, (x - 0.25f) / 0.75f)) * callK;
                        gullPh = Dsp.Wrap(gullPh + f * dt);
                        gullAm = Dsp.Wrap(gullAm + 55.0 * dt);
                        float env = Mathf.Min(1f, callT / 0.015f) * Mathf.Clamp01((callDur - callT) / 0.06f);
                        float tone = Dsp.Sin01(gullPh) + 0.4f * Dsp.Sin01(gullPh * 2.0) + 0.2f * Dsp.Sin01(gullPh * 3.0);
                        v = tone * (1f - 0.35f * (0.5f + 0.5f * Dsp.Sin01(gullAm))) * env * 0.25f;
                        callT += dt;
                        if (callT >= callDur) { callT = -1f; callGap = rng.Range(0.12f, 0.3f); }
                    }
                    Dsp.Out(data, i, channels, v * gain, sp);
                }
                break;
            }
            case AmbienceKind.CityHum:
            {
                float aBed = OnePole.Coef(300f, sr), aTr = OnePole.Coef(900f, sr), aHorn = OnePole.Coef(1200f, sr);
                for (int i = 0; i < data.Length; i += channels)
                {
                    gain += (tg - gain) * gG;
                    float w = rng.Next();
                    surgePh = Dsp.Wrap(surgePh + 0.05 * dt);
                    float v = lp1.Lp(brown.Next(w), aBed) * 0.6f + lp2.Lp(pink.Next(w), aTr) * (0.2f + 0.15f * Dsp.Sin01(surgePh));
                    if (farHornT < 0f) { farHornWait -= dt; if (farHornWait <= 0f) { farHornT = 0f; farHornWait = rng.Range(10f, 25f); } }
                    else
                    {
                        farPh1 = Dsp.Wrap(farPh1 + 420.0 * dt); farPh2 = Dsp.Wrap(farPh2 + 500.0 * dt);
                        float env = Mathf.Min(1f, farHornT / 0.01f) * Mathf.Clamp01((0.25f - farHornT) / 0.02f);
                        v += lp3.Lp((farPh1 < 0.5 ? 0.5f : -0.5f) + (farPh2 < 0.5 ? 0.5f : -0.5f), aHorn) * env * 0.12f;
                        farHornT += dt; if (farHornT >= 0.25f) farHornT = -1f;
                    }
                    Dsp.Out(data, i, channels, Dsp.SoftClip(v * gain), sp);
                }
                break;
            }
        }
        scope.End();
    }

    // Swell envelope of one wave (0..1): rise over 30 % of its period, crash, then a long backwash tail.
    float Wave(ref float t, ref float period, float dt)
    {
        t += dt;
        if (t >= period) { t -= period; period = rng.Range(7f, 12f); }
        float x = t / period;
        if (x < 0.3f) { float r = x / 0.3f; return r * r; }
        return 0.15f + 0.85f * Mathf.Exp(-(x - 0.3f) * 6f);
    }

    // Chatter: up to 4 talkers, bursts of 0.15–0.5 s at `rate` per second through one of the band centres.
    float Chatter(float w, float dt, float sr, float rate, float b1, float b2, float b3)
    {
        nextBurst -= dt;
        if (nextBurst <= 0f)
        {
            nextBurst = -Mathf.Log(Mathf.Max(1e-4f, rng.Next01())) / rate;
            for (int k = 0; k < talkers.Length; k++)
            {
                if (talkers[k].left > 0f) continue;
                float u = rng.Next01();
                float band = b3 > 0f ? (u < 0.33f ? b1 : u < 0.66f ? b2 : b3) : (u < 0.5f ? b1 : b2);
                talkers[k].left = rng.Range(0.15f, 0.5f);
                talkers[k].fc = Svf.F(band * rng.Range(0.85f, 1.15f), sr);
                talkers[k].sylHz = rng.Range(3.5f, 6.5f);
                break;
            }
        }
        float aEnv = chatA, v = 0f;
        for (int k = 0; k < talkers.Length; k++)
        {
            ref var t = ref talkers[k];
            float target = t.left > 0f ? 1f : 0f;
            t.env += (target - t.env) * aEnv;
            if (t.left > 0f) t.left -= dt;
            if (t.env < 1e-4f) continue;
            t.syl = Dsp.Wrap(t.syl + t.sylHz * dt);
            v += t.svf.Band(w, t.fc, 0.33f) * t.env * (0.55f + 0.45f * Dsp.Sin01(t.syl));
        }
        return v;
    }
}
