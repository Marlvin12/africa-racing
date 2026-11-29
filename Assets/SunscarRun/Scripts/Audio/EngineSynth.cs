using UnityEngine;

// Saw + sub + a little noise; pitch and gain glide toward the targets set by RaceAudio.
public class EngineSynth : MonoBehaviour
{
    public volatile float targetFreq = 45f, targetGain;
    float freq = 45f, gain, phase, phase2;
    readonly System.Random noise = new System.Random(7);
    int sampleRate;

    void Awake() => sampleRate = AudioSettings.outputSampleRate;

    void OnAudioFilterRead(float[] data, int channels)
    {
        float tf = targetFreq, tg = targetGain;
        for (int i = 0; i < data.Length; i += channels)
        {
            freq += (tf - freq) * 0.0008f;
            gain += (tg - gain) * 0.0008f;
            phase += freq / sampleRate; if (phase > 1f) phase -= 1f;
            phase2 += freq * 0.5f / sampleRate; if (phase2 > 1f) phase2 -= 1f;
            float saw = phase * 2f - 1f;
            float sub = phase2 < 0.5f ? 0.6f : -0.6f;
            float n = (float)(noise.NextDouble() * 2.0 - 1.0) * 0.15f;
            float v = (saw * 0.5f + sub * 0.35f + n) * gain * 0.5f;
            for (int c = 0; c < channels; c++) data[i + c] = v;
        }
    }
}
