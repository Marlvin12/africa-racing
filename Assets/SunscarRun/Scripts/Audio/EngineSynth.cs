using UnityEngine;

// RPM-driven flat-six synth (GAME_DESIGN_PLAN §6.7). RaceAudio sets the volatile targets from the main thread; the
// audio thread glides toward them. f0 = rpm / 20. Three layers with an equal-power crossfade:
//   LOW  (< 4500 rpm): square at f0/2 + saw at f0, one-pole LP 500 Hz
//   MID  (3000-7500):  saw at f0 + sine at 2 f0, LP 600 + 3500·throttle
//   HIGH (> 6000):     2 f0 and 3 f0 detuned +4 cents + band-passed intake noise at 2.5 kHz × throttle·rpm
// Burble AM at f0/3 (depth 0.25), load (+4 dB on throttle, −6 dB off), rev-limiter chop at 18 Hz, shift duck to
// 0.25 for 90 ms with a 15 ms high-passed noise crack on upshifts, overrun crackle after lifting from > 6000 rpm.
// OnAudioFilterRead is allocation-free: plain fields, a xorshift RNG, no managed objects created.
public class EngineSynth : MonoBehaviour
{
    // ---- targets (main thread writes, audio thread reads) ----
    public volatile float targetFreq = 60f;   // f0 in Hz (rpm / 20)
    public volatile float targetGain;         // overall level (already includes the mix layer)
    public volatile float throttle;           // 0..1
    public volatile bool limiter;
    volatile int shiftSerial, crackSerial, crackleSerial;

    // ---- read-only state for tests ----
    public float Freq => freq;
    public float Gain => gain;

    public const float RpmPerHz = 20f;

    /// <summary>Shift duck (90 ms to 0.25); upshifts add the 15 ms noise crack.</summary>
    public void TriggerShift(bool upshift) { shiftSerial++; if (upshift) crackSerial++; }
    /// <summary>Overrun crackle: noise pops at 3–8/s for 0.8 s.</summary>
    public void TriggerOverrun() => crackleSerial++;

    int sampleRate = 48000;
    float freq = 60f, gain, thr, load = 0.5f;
    double phF0, phSub, phH2, phH3, phAm, phChop;
    float lpLow, lpMid, svfLow, svfBand, hpPrev, hpOut;
    float duck = 1f, duckTimer, crackTimer, crackleTimer, popTimer, popGap;
    int seenShift, seenCrack, seenCrackle;
    uint rng = 0x9E3779B9u;

    void Awake() => sampleRate = AudioSettings.outputSampleRate;

    float Noise()
    {
        rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
        return (rng & 0xFFFFFF) / 8388608f - 1f;
    }

    static float Saw(double ph) => (float)(ph * 2.0 - 1.0);
    static float Sq(double ph) => ph < 0.5 ? 1f : -1f;
    static float Sin(double ph) => Mathf.Sin((float)(ph * 6.283185307179586));
    static double Wrap(double ph) => ph >= 1.0 ? ph - System.Math.Floor(ph) : ph;
    static float Smooth01(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

    void OnAudioFilterRead(float[] data, int channels)
    {
        float sr = sampleRate;
        float dtS = 1f / sr;
        float tf = targetFreq, tg = targetGain, tt = throttle;
        bool lim = limiter;

        if (shiftSerial != seenShift) { seenShift = shiftSerial; duckTimer = 0.09f; }
        if (crackSerial != seenCrack) { seenCrack = crackSerial; crackTimer = 0.015f; }
        if (crackleSerial != seenCrackle) { seenCrackle = crackleSerial; crackleTimer = 0.8f; popGap = 0.05f; }

        // Per-buffer coefficients from the current (gliding) rpm
        float rpm = freq * RpmPerHz;
        float rpm01 = Mathf.Clamp01((rpm - 1200f) / 7800f);
        // equal-power crossfade: LOW→MID over 3000–4500, MID→HIGH over 6000–7500
        float x1 = Smooth01(3000f, 4500f, rpm), x2 = Smooth01(6000f, 7500f, rpm);
        float wLow = Mathf.Cos(x1 * 1.5707963f);
        float wMid = Mathf.Sin(x1 * 1.5707963f) * Mathf.Cos(x2 * 1.5707963f);
        float wHigh = Mathf.Sin(x2 * 1.5707963f);
        float aLow = 1f - Mathf.Exp(-6.2831853f * 500f / sr);
        float aMid = 1f - Mathf.Exp(-6.2831853f * (600f + 3500f * thr) / sr);
        float svfF = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(2500f, sr * 0.2f) / sr), svfQ = 1f / 2f;
        float hpK = Mathf.Exp(-6.2831853f * 3000f / sr);   // one-pole HP at 3 kHz
        const float detune = 1.0023131f; // +4 cents
        float glide = 1f - Mathf.Exp(-dtS / 0.02f);   // 20 ms pitch glide
        float gGlide = 1f - Mathf.Exp(-dtS / 0.03f);  // 30 ms gain glide (also the 5 ms-plus fade at start/stop)
        float tGlide = 1f - Mathf.Exp(-dtS / 0.05f);
        float targetLoad = tt > 0.05f ? 1.585f : 0.5f; // +4 dB / −6 dB

        for (int i = 0; i < data.Length; i += channels)
        {
            freq += (tf - freq) * glide;
            gain += (tg - gain) * gGlide;
            thr += (tt - thr) * tGlide;
            load += (targetLoad - load) * tGlide;

            phF0 = Wrap(phF0 + freq * dtS);
            phSub = Wrap(phSub + freq * 0.5f * dtS);
            phH2 = Wrap(phH2 + freq * 2f * dtS);
            phH3 = Wrap(phH3 + freq * 3f * detune * dtS);
            phAm = Wrap(phAm + freq / 3f * dtS);

            float n = Noise();
            float low = Sq(phSub) * 0.5f + Saw(phF0) * 0.5f;
            lpLow += aLow * (low - lpLow);
            float mid = Saw(phF0) * 0.6f + Sin(phH2) * 0.4f;
            lpMid += aMid * (mid - lpMid);
            // Chamberlin state-variable band-pass for the intake noise
            svfLow += svfF * svfBand;
            float hi = n - svfLow - svfQ * svfBand;
            svfBand += svfF * hi;
            float high = Sin(phH2 * detune) * 0.35f + Saw(phH3) * 0.25f + svfBand * 0.6f * thr * rpm01;

            float v = lpLow * 1.4f * wLow + lpMid * wMid + high * wHigh;
            v *= 1f - 0.25f * (0.5f + 0.5f * Sin(phAm));   // flat-six burble
            v *= Mathf.Lerp(1f, load, 0.85f);

            // Rev limiter: 18 Hz chop
            if (lim) { phChop = Wrap(phChop + 18.0 * dtS); if (phChop > 0.55) v *= 0.15f; }

            // Shift duck (90 ms to 0.25) and the upshift crack (15 ms HP noise)
            float duckTarget = duckTimer > 0f ? 0.25f : 1f;
            duck += (duckTarget - duck) * 0.02f;
            duckTimer -= dtS;
            v *= duck;
            hpOut = hpK * (hpOut + n - hpPrev); hpPrev = n;
            if (crackTimer > 0f) { v += hpOut * 0.9f * (crackTimer / 0.015f); crackTimer -= dtS; }

            // Overrun crackle: 10 ms pops at random 3–8/s while the timer runs
            if (crackleTimer > 0f)
            {
                crackleTimer -= dtS; popGap -= dtS;
                if (popGap <= 0f) { popTimer = 0.01f; popGap = 0.125f + 0.2f * (0.5f + 0.5f * Noise()); }
                if (popTimer > 0f) { v += n * 0.7f * (popTimer / 0.01f); popTimer -= dtS; }
            }

            v *= gain;
            v = v * (27f + v * v) / (27f + 9f * v * v);  // soft clip
            for (int c = 0; c < channels; c++) data[i + c] = v;
        }
    }
}
