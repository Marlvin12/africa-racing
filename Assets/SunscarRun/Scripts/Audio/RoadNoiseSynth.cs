// RoadNoiseSynth — the player's speed layers in ONE 2D OnAudioFilterRead (D3, docs/WORLD_AUDIO_PLAN.md §2):
//   Wind:   pink noise, 2-pole LP at 300 + 15·v Hz, gain ∝ speed01² (+ slow gusts above 50 % speed).
//   Rumble: white noise, 2-pole LP at the surface's rumbleHz, gain from the surface preset × speed^0.7.
//   Grit:   random clicks (pebbles on dirt / verge), rate = gritPerMetre · v, high-passed.
//   Bumps:  cobble setts, a soft pulse at bumpsPerMetre · v with ±25 % jitter.
//   Roll:   tyre roll, band-passed noise centred at rollHz + rollHzPerMps · v, gain ∝ v / 40.
//   Hiss:   wet-road spray, high-passed noise ∝ v / 30.
//   Curb:   35 Hz + 70 Hz bursts (35 ms decay) at a rate of speed / 1.0 m, × wheels on a curb / 2.
// WorldAudio sets the targets every frame from the car (surface weights averaged over the grounded wheels); the audio
// thread glides each parameter with a 40 ms time constant, so a surface change lands within 0.2 s.
// Allocation-free.
using UnityEngine;

public class RoadNoiseSynth : MonoBehaviour
{
    // ---- targets (main thread) ----
    public volatile float windGain, windHz = 300f, gust;
    public volatile float rumbleGain, rumbleHz = 90f;
    public volatile float gritRate, gritGain;
    public volatile float bumpRate, bumpGain;
    public volatile float rollGain, rollHz = 500f;
    public volatile float hissGain;
    public volatile float curbGain, curbRate;
    public volatile float curbHz1 = 35f, curbHz2 = 70f, curbDecay = 0.035f;
    public volatile float master;   // bus (pause → 0)

    // ---- glided values (read-only for tests) ----
    public float WindGain => gWind * gMaster;
    public float RumbleGain => gRumble * gMaster;
    public float CurbGain => gCurb * gMaster;
    public float RollGain => gRoll * gMaster;
    public float RumbleHz => gRumbleHz;
    public AudioSource Source { get; private set; }

    int sampleRate = 48000;
    XorNoise rng = new XorNoise(0xA5A5F00Du);
    PinkNoise pink;
    OnePole wl1, wl2, rl1, rl2, gritHp, hissLp, bumpLp, curbHp;
    Svf roll;
    float gWind, gWindHz = 300f, gRumble, gRumbleHz = 90f, gGritRate, gGrit, gBumpRate, gBump, gRoll, gRollHz = 500f, gHiss, gCurb, gCurbRate, gMaster;
    float gritEnv, gritSign = 1f, bumpEnv, bumpGap, curbEnv;
    double curbPh, curbTone1, curbTone2, gustPh;

    public static RoadNoiseSynth Create(Transform parent)
    {
        var go = new GameObject("Road + Wind Synth");
        go.transform.SetParent(parent, false);
        var src = SynthClip.MakeSource(go, false, 1f, 500f, 64);
        var s = go.AddComponent<RoadNoiseSynth>();
        s.Source = src;
        s.sampleRate = AudioSettings.outputSampleRate;
        src.Play();
        return s;
    }

    void Awake() => sampleRate = AudioSettings.outputSampleRate;

    void OnAudioFilterRead(float[] data, int channels)
    {
        var scope = DspStats.Scope.Begin(DspCategory.Road);
        float sr = sampleRate, dt = 1f / sr;
        float g = Dsp.Glide(0.04f, sr);
        float tWind = windGain, tWindHz = windHz, tRum = rumbleGain, tRumHz = rumbleHz, tGr = gritRate, tGg = gritGain;
        float tBr = bumpRate, tBg = bumpGain, tRoll = rollGain, tRollHz = rollHz, tHiss = hissGain, tCurb = curbGain, tCurbR = curbRate, tM = master;
        float cHz1 = curbHz1, cHz2 = curbHz2, cDecay = Mathf.Exp(-dt / Mathf.Max(0.005f, curbDecay));
        float gustDepth = gust;

        // per-buffer filter coefficients from the (gliding) cutoffs
        float aWind = OnePole.Coef(gWindHz, sr), aRum = OnePole.Coef(gRumbleHz, sr);
        float fRoll = Svf.F(gRollHz, sr), qRoll = 1f / 1.4f;
        float aGrit = OnePole.Coef(1800f, sr), aHiss = OnePole.Coef(3000f, sr), aBump = OnePole.Coef(140f, sr), aCurbHp = OnePole.Coef(22f, sr);
        float gritDecay = Mathf.Exp(-dt / 0.0025f), bumpDecay = Mathf.Exp(-dt / 0.012f);

        for (int i = 0; i < data.Length; i += channels)
        {
            gWind += (tWind - gWind) * g; gWindHz += (tWindHz - gWindHz) * g;
            gRumble += (tRum - gRumble) * g; gRumbleHz += (tRumHz - gRumbleHz) * g;
            gGritRate += (tGr - gGritRate) * g; gGrit += (tGg - gGrit) * g;
            gBumpRate += (tBr - gBumpRate) * g; gBump += (tBg - gBump) * g;
            gRoll += (tRoll - gRoll) * g; gRollHz += (tRollHz - gRollHz) * g;
            gHiss += (tHiss - gHiss) * g;
            gCurb += (tCurb - gCurb) * g; gCurbRate += (tCurbR - gCurbRate) * g;
            gMaster += (tM - gMaster) * g;

            float w = rng.Next();
            float v = 0f;

            // wind
            if (gWind > 1e-5f)
            {
                gustPh = Dsp.Wrap(gustPh + 0.31 * dt);
                float gm = 1f - gustDepth * (0.5f + 0.5f * Dsp.Sin01(gustPh)) * (0.6f + 0.4f * Dsp.Sin01(gustPh * 2.7));
                float p = pink.Next(w);
                v += wl2.Lp(wl1.Lp(p, aWind), aWind) * gWind * gm * 2.2f;
            }
            // rumble
            if (gRumble > 1e-5f) v += rl2.Lp(rl1.Lp(w, aRum), aRum) * gRumble * 6f;
            // grit clicks
            if (gGrit > 1e-5f)
            {
                if (rng.Next01() < gGritRate * dt) { gritEnv = 0.4f + 0.6f * rng.Next01(); gritSign = -gritSign; }
                gritEnv *= gritDecay;
                v += gritHp.Hp(gritEnv * gritSign * (0.6f + 0.4f * w), aGrit) * gGrit;
            }
            // cobble bumps
            if (gBump > 1e-5f && gBumpRate > 0.1f)
            {
                bumpGap -= dt;
                if (bumpGap <= 0f) { bumpEnv = 1f; bumpGap = (0.75f + 0.5f * rng.Next01()) / gBumpRate; }
                bumpEnv *= bumpDecay;
                v += bumpLp.Lp(bumpEnv * (0.7f + 0.3f * w), aBump) * gBump * 3f;
            }
            // tyre roll
            if (gRoll > 1e-5f) v += roll.Band(w, fRoll, qRoll) * gRoll;
            // wet hiss
            if (gHiss > 1e-5f) v += hissLp.Hp(w, aHiss) * gHiss;
            // curb thrum: a burst per curb segment at speed / spacing
            if (gCurb > 1e-5f)
            {
                curbPh += gCurbRate * dt;
                if (curbPh >= 1.0) { curbPh -= (long)curbPh; curbEnv = 1f; curbTone1 = 0.0; curbTone2 = 0.0; }
                curbEnv *= cDecay;
                curbTone1 = Dsp.Wrap(curbTone1 + cHz1 * dt); curbTone2 = Dsp.Wrap(curbTone2 + cHz2 * dt);
                v += curbHp.Hp((Dsp.Sin01(curbTone1) + 0.6f * Dsp.Sin01(curbTone2)) * curbEnv, aCurbHp) * gCurb;   // HP: no DC from the burst onsets
            }

            Dsp.Out(data, i, channels, Dsp.SoftClip(v * gMaster), false);
        }
        scope.End();
    }
}
