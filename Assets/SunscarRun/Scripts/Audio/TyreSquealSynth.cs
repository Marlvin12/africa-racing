using UnityEngine;

// Tyre squeal (GAME_DESIGN_PLAN §6.7): band-passed noise (1.2 kHz, Q 4) + a 980 Hz sine with 6 Hz ±30 Hz vibrato;
// pitch +10 % at full slip. ABS chirp: the same voice at 1.5 kHz gated at 12 Hz. RaceAudio sets the targets.
// OnAudioFilterRead is allocation-free.
public class TyreSquealSynth : MonoBehaviour
{
    public volatile float targetGain;   // already smoothstep(slip) × speed factor × mix
    public volatile float slip01;       // 0..1 → pitch +0..10 %
    public volatile bool absChirp;
    public float Gain => gain;

    int sampleRate = 48000;
    float gain, pitch = 1f, svfLow, svfBand, chirpGain;
    double phTone, phVib, phGate;
    uint rng = 0x2545F491u;

    void Awake() => sampleRate = AudioSettings.outputSampleRate;

    float Noise()
    {
        rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
        return (rng & 0xFFFFFF) / 8388608f - 1f;
    }

    void OnAudioFilterRead(float[] data, int channels)
    {
        float sr = sampleRate, dt = 1f / sr;
        float tg = targetGain, tp = 1f + 0.1f * Mathf.Clamp01(slip01);
        bool abs = absChirp;
        float glide = 1f - Mathf.Exp(-dt / 0.04f);
        // centre frequency follows pitch; ABS chirp moves it to 1.5 kHz
        float baseHz = (abs && tg < 0.02f ? 1500f : 1200f) * pitch;
        float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(baseHz, sr * 0.2f) / sr), q = 1f / 4f;
        for (int i = 0; i < data.Length; i += channels)
        {
            gain += (tg - gain) * glide;
            pitch += (tp - pitch) * glide;
            chirpGain += ((abs ? 0.35f : 0f) - chirpGain) * glide;

            float n = Noise();
            svfLow += f * svfBand;
            float hi = n - svfLow - q * svfBand;
            svfBand += f * hi;

            phVib += 6.0 * dt; if (phVib >= 1.0) phVib -= 1.0;
            float vib = Mathf.Sin((float)(phVib * 6.283185307179586)) * 30f;
            float toneHz = (abs && tg < 0.02f ? 1500f : 980f + vib) * pitch;
            phTone += toneHz * dt; if (phTone >= 1.0) phTone -= 1.0;
            float tone = Mathf.Sin((float)(phTone * 6.283185307179586));

            float voice = svfBand * 0.5f + tone * 0.35f;
            float v = voice * gain;
            if (chirpGain > 0.001f)
            {
                phGate += 12.0 * dt; if (phGate >= 1.0) phGate -= 1.0;
                if (phGate < 0.5) v += voice * chirpGain;
            }
            for (int c = 0; c < channels; c++) data[i + c] = v;
        }
    }
}
