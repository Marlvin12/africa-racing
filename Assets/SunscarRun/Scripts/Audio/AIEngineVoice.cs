// AIEngineVoice — one pooled 3D engine voice (D3, docs/WORLD_AUDIO_PLAN.md §1). The lighter EngineSynth recipe
// (GAME_DESIGN_PLAN §6.7 "AI engines: the same synth at half complexity"): LOW + MID layers only, equal-power LOW→MID
// crossfade over 3000–4500 rpm, flat-six burble at f0/3, load ±dB, rev-limiter chop and a shift duck. No HIGH layer,
// no intake noise, no crack or crackle.
// AIEngineVoicePool (WorldAudio) owns 3 of these and moves them between the nearest AI cars; only the pooled voices
// run OnAudioFilterRead. Doppler (0.5) is applied here to the pitch, because Unity's doppler only resamples the clip.
// OnAudioFilterRead is allocation-free.
using UnityEngine;

public class AIEngineVoice : MonoBehaviour
{
    // ---- targets (main thread writes, audio thread reads) ----
    public volatile float targetFreq = 60f;   // f0 (Hz) incl. pitch trim, boost and doppler
    public volatile float targetGain;
    public volatile float throttle;
    public volatile bool limiter;
    volatile int shiftSerial, snapSerial;

    // timbre (set on assignment, read per buffer)
    public volatile float burbleDepth = 0.25f;
    public volatile float midBrightness = 1f;

    public const float RpmPerHz = 20f;

    // ---- read-only state for tests ----
    public float Freq => freq;
    public float Gain => gain;
    public AudioSource Source { get; private set; }
    /// <summary>Index of the car in the pool's list, -1 when idle.</summary>
    public int CarIndex { get; internal set; } = -1;
    public CarController Car { get; internal set; }

    public void TriggerShift() => shiftSerial++;
    /// <summary>Jump pitch and gain state straight to the targets (after a reassignment fade).</summary>
    public void Snap() => snapSerial++;

    int sampleRate = 48000;
    float freq = 60f, gain, thr, load = 0.5f;
    double phF0, phSub, phH2, phAm, phChop;
    float lpLow, lpMid, duck = 1f, duckTimer;
    int seenShift, seenSnap;

    public static AIEngineVoice Create(Transform parent, int index, float minDistance, float maxDistance)
    {
        var go = new GameObject($"AI Engine Voice {index}");
        go.transform.SetParent(parent, false);
        var src = SynthClip.MakeSource(go, true, minDistance, maxDistance, 96);
        var v = go.AddComponent<AIEngineVoice>();
        v.Source = src;
        v.sampleRate = AudioSettings.outputSampleRate;
        return v;
    }

    void Awake() => sampleRate = AudioSettings.outputSampleRate;

    static float Saw(double ph) => (float)(ph * 2.0 - 1.0);
    static float Sq(double ph) => ph < 0.5 ? 1f : -1f;

    void OnAudioFilterRead(float[] data, int channels)
    {
        var scope = DspStats.Scope.Begin(DspCategory.AIEngine);
        float sr = sampleRate, dtS = 1f / sr;
        float tf = targetFreq, tg = targetGain, tt = throttle, bd = burbleDepth, br = midBrightness;
        bool lim = limiter;
        if (shiftSerial != seenShift) { seenShift = shiftSerial; duckTimer = 0.09f; }
        if (snapSerial != seenSnap) { seenSnap = snapSerial; freq = tf; thr = tt; }

        float rpm = freq * RpmPerHz;
        float x1 = Dsp.Smooth01(3000f, 4500f, rpm);
        float wLow = Mathf.Cos(x1 * 1.5707963f), wMid = Mathf.Sin(x1 * 1.5707963f);
        float aLow = OnePole.Coef(500f, sr);
        float aMid = OnePole.Coef((600f + 3500f * thr) * br, sr);
        float glide = Dsp.Glide(0.03f, sr), gGlide = Dsp.Glide(0.03f, sr), tGlide = Dsp.Glide(0.05f, sr);
        float targetLoad = tt > 0.05f ? 1.585f : 0.5f;

        for (int i = 0; i < data.Length; i += channels)
        {
            freq += (tf - freq) * glide;
            gain += (tg - gain) * gGlide;
            thr += (tt - thr) * tGlide;
            load += (targetLoad - load) * tGlide;

            phF0 = Dsp.Wrap(phF0 + freq * dtS);
            phSub = Dsp.Wrap(phSub + freq * 0.5f * dtS);
            phH2 = Dsp.Wrap(phH2 + freq * 2f * dtS);
            phAm = Dsp.Wrap(phAm + freq / 3f * dtS);

            float low = Sq(phSub) * 0.5f + Saw(phF0) * 0.5f;
            lpLow += aLow * (low - lpLow);
            float mid = Saw(phF0) * 0.6f + Dsp.Sin01(phH2) * 0.4f;
            lpMid += aMid * (mid - lpMid);

            float v = lpLow * 1.4f * wLow + lpMid * wMid;
            v *= 1f - bd * (0.5f + 0.5f * Dsp.Sin01(phAm));
            v *= Mathf.Lerp(1f, load, 0.85f);
            if (lim) { phChop = Dsp.Wrap(phChop + 18.0 * dtS); if (phChop > 0.55) v *= 0.15f; }

            float duckTarget = duckTimer > 0f ? 0.25f : 1f;
            duck += (duckTarget - duck) * 0.02f;
            duckTimer -= dtS;
            v *= duck * gain;
            Dsp.Out(data, i, channels, Dsp.SoftClip(v), true);
        }
        scope.End();
    }
}
