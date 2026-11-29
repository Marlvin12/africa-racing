using UnityEngine;

// Procedural audio so the build is never silent: the player's RPM-driven engine (EngineSynth, f0 = rpm / 20, shift duck,
// downshift blip, overrun crackle, limiter chop), a tyre-squeal layer from wheel slip (TyreSquealSynth), and
// synthesized race cues (countdown beeps, checkpoint ding, lap fanfare, fail). Gains go through AudioMix.
public class RaceAudio : MonoBehaviour
{
    public RaceManager loop;
    public CarController car;
    [Range(0f, 2f)] public float engineTrim = 1f;
    [Range(0f, 2f)] public float squealTrim = 1f;
    [Range(0f, 1f)] public float sfxVolume = 0.6f;

    AudioSource sfx;
    AudioClip beep, go, ding, lap, win, fail;

    EngineSynth engine;
    TyreSquealSynth squeal;
    Drivetrain drivetrain;
    float blipTimer, prevThrottle;
    const float BlipTime = 0.08f, BlipRpm = 400f;

    public EngineSynth Engine => engine;
    public TyreSquealSynth Squeal => squeal;

    void Awake()
    {
        // The engine filter needs its own GameObject: one AudioSource per OnAudioFilterRead.
        var engineGo = new GameObject("Engine Synth");
        engineGo.transform.SetParent(transform, false);
        var engineSrc = engineGo.AddComponent<AudioSource>();
        engineSrc.playOnAwake = false; engineSrc.loop = true; engineSrc.spatialBlend = 0f;
        engine = engineGo.AddComponent<EngineSynth>();
        engineSrc.Play(); // drives OnAudioFilterRead
        var squealGo = new GameObject("Tyre Squeal Synth");
        squealGo.transform.SetParent(transform, false);
        var squealSrc = squealGo.AddComponent<AudioSource>();
        squealSrc.playOnAwake = false; squealSrc.loop = true; squealSrc.spatialBlend = 0f;
        squeal = squealGo.AddComponent<TyreSquealSynth>();
        squealSrc.Play();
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

    void Start()
    {
        drivetrain = car ? car.Drivetrain : null;
        if (drivetrain != null) drivetrain.Shifted += OnShift;
    }

    void OnDestroy()
    {
        if (drivetrain != null) drivetrain.Shifted -= OnShift;
    }

    void OnShift(int from, int to)
    {
        bool up = to > from && from > 0;
        engine.TriggerShift(up);
        if (to < from && to > 0) blipTimer = BlipTime;   // throttle blip on downshifts
    }

    void OnTick(int t) => sfx.PlayOneShot(t == 0 ? go : beep, sfxVolume);
    void OnCheckpoint(int i) => sfx.PlayOneShot(ding, sfxVolume);
    void OnLap(int n, float t) { if (n < loop.laps) sfx.PlayOneShot(lap, sfxVolume); }
    void OnState(RaceState s)
    {
        if (loop.Paused) return;
        if (s == RaceState.Finished) sfx.PlayOneShot(loop.Result == PlayerResult.Won ? win : fail, sfxVolume);
    }

    void Update()
    {
        if (!car) return;
        bool paused = (loop && loop.Paused) || RewindSystem.Scrubbing;   // D5: no squeal/road/wind stuck on during a rewind scrub
        float rpm = car.Rpm;
        if (blipTimer > 0f)
        {
            rpm += BlipRpm * Mathf.Sin(Mathf.PI * (1f - blipTimer / BlipTime));
            blipTimer -= Time.deltaTime;
        }
        float thr = Mathf.Clamp01(car.Throttle);
        if (prevThrottle > 0.5f && thr < 0.05f && car.Rpm > 6000f) engine.TriggerOverrun();
        prevThrottle = thr;

        // SUNSCAR BOOST: engine + 2 semitones (GDD §6.3)
        float boost = car.Nitro ? car.Nitro.Boost01 : 0f;
        engine.targetFreq = rpm / EngineSynth.RpmPerHz * (1f + 0.1225f * boost);
        engine.throttle = thr;
        engine.limiter = drivetrain != null && drivetrain.Limiter;
        float bus = AudioMix.Master * AudioMix.Sfx;
        engine.targetGain = paused ? 0f : bus * AudioMix.Engine * engineTrim * (0.6f + 0.4f * car.Rpm01);

        // Squeal from the largest tyre slip (sideways, or forward under wheelspin / lock)
        float slip = 0f;
        foreach (var w in car.wheels)
            if (w && w.GetGroundHit(out var h)) slip = Mathf.Max(slip, Mathf.Abs(h.sidewaysSlip), Mathf.Abs(h.forwardSlip) * 0.75f);
        float slipAmt = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.7f, slip));
        float speedFactor = Mathf.Clamp01(Mathf.Abs(car.Speed) / 8f);
        squeal.targetGain = paused ? 0f : bus * 0.5f * squealTrim * slipAmt * speedFactor;
        squeal.slip01 = slipAmt;
        squeal.absChirp = !paused && car.AbsActive && Mathf.Abs(car.Speed) > 3f;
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
