using UnityEngine;

// Procedural audio so the first build is never silent: an engine whose pitch follows
// speed, plus synthesized race cues (countdown beeps, checkpoint ding, lap fanfare, fail).
public class RaceAudio : MonoBehaviour
{
    public RaceLoop loop;
    public CarController car;
    [Range(0f, 1f)] public float engineVolume = 0.35f;
    [Range(0f, 1f)] public float sfxVolume = 0.6f;

    AudioSource sfx;
    AudioClip beep, go, ding, lap, win, fail;

    EngineSynth engine;

    void Awake()
    {
        // The engine filter needs its own GameObject: one AudioSource per OnAudioFilterRead.
        var engineGo = new GameObject("Engine Synth");
        engineGo.transform.SetParent(transform, false);
        var engineSrc = engineGo.AddComponent<AudioSource>();
        engineSrc.playOnAwake = false; engineSrc.loop = true; engineSrc.spatialBlend = 0f;
        engine = engineGo.AddComponent<EngineSynth>();
        engineSrc.Play(); // drives OnAudioFilterRead
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false; sfx.spatialBlend = 0f;

        beep = Tone("beep", new[] { 660f }, 0.18f);
        go   = Tone("go",   new[] { 990f }, 0.45f);
        ding = Tone("ding", new[] { 1320f, 1760f }, 0.25f);
        lap  = Tone("lap",  new[] { 784f, 988f, 1175f }, 0.5f);
        win  = Tone("win",  new[] { 523f, 659f, 784f, 1047f }, 1.0f);
        fail = Tone("fail", new[] { 330f, 262f, 196f }, 0.9f, square: true);
    }

    void OnEnable()
    {
        if (!loop) return;
        loop.CountdownTick += OnTick;
        loop.CheckpointPassed += OnCheckpoint;
        loop.LapCompleted += OnLap;
        loop.StateChanged += OnState;
    }

    void OnDisable()
    {
        if (!loop) return;
        loop.CountdownTick -= OnTick;
        loop.CheckpointPassed -= OnCheckpoint;
        loop.LapCompleted -= OnLap;
        loop.StateChanged -= OnState;
    }

    void OnTick(int t) => sfx.PlayOneShot(t == 0 ? go : beep, sfxVolume);
    void OnCheckpoint(int i) => sfx.PlayOneShot(ding, sfxVolume);
    void OnLap(int n, float t) { if (n < loop.laps) sfx.PlayOneShot(lap, sfxVolume); }
    void OnState(RaceState s)
    {
        if (loop.Paused) return;
        if (s == RaceState.Won) sfx.PlayOneShot(win, sfxVolume);
        if (s == RaceState.Lost) sfx.PlayOneShot(fail, sfxVolume);
    }

    void Update()
    {
        if (!car) return;
        float s = car.Speed01;
        // Fake gears: pitch climbs within a gear, drops a little at each shift.
        float gearPos = s * 4.2f;
        float inGear = gearPos - Mathf.Floor(gearPos);
        engine.targetFreq = 42f + s * 70f + inGear * 26f;
        engine.targetGain = (loop && loop.Paused) ? 0f : engineVolume * (0.35f + 0.45f * s + 0.2f * Mathf.Abs(car.Throttle));
    }

    AudioClip Tone(string name, float[] notes, float length, bool square = false)
    {
        int rate = 44100;
        int n = (int)(rate * length);
        var d = new float[n];
        float per = length / notes.Length;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            int k = Mathf.Min(notes.Length - 1, (int)(t / per));
            float lt = t - k * per;
            float env = Mathf.Exp(-lt * 6f) * Mathf.Clamp01(lt * 200f);
            float ph = notes[k] * t;
            float w = square ? (Mathf.Repeat(ph, 1f) < 0.5f ? 0.5f : -0.5f) : Mathf.Sin(ph * Mathf.PI * 2f);
            w += 0.3f * Mathf.Sin(ph * Mathf.PI * 4f);
            d[i] = w * env * 0.5f;
        }
        var clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }
}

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
