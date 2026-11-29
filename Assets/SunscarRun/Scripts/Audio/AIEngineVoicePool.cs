// AIEngineVoicePool — gives the nearest N (3) AI cars an AIEngineVoice and keeps the assignment stable
// (D3, docs/WORLD_AUDIO_PLAN.md §1). Owned and ticked by WorldAudio.LateUpdate. No per-frame allocation:
// arrays are sized once in the constructor; selection is an insertion pass over ≤ 16 cars.
//
// Every aiReassignInterval (0.1 s): distance listener → each AI car; a car that already has a voice competes with
// dist·(1 − h) − m (hysteresis), so two cars at similar range do not ping-pong. A voice whose car dropped out of the
// nearest N fades out over aiSwapFade (80 ms), jumps to the new car, snaps its pitch, and fades in. A voice with no car
// in range (> aiMaxDistance + 20 m) stops: AudioSource stopped and the filter disabled, so it costs nothing.
using UnityEngine;

public class AIEngineVoicePool
{
    enum State { Idle, Active, Swapping }

    readonly WorldAudioConfig cfg;
    readonly CarController[] cars;
    readonly int[] numbers;
    readonly float[] dist;
    readonly int[] voiceOf;      // car index → voice index, -1 = none
    readonly int[] desired;
    readonly int[] lastGear;
    readonly AIEngineVoice[] voices;
    readonly State[] state;
    readonly int[] pending;
    readonly float[] swapTimer, idleTimer, doppler;
    readonly Vector3[] prevPos;
    float nextSelect;
    Vector3 prevListener;
    bool havePrevListener;
    int desiredCount;

    public AIEngineVoice[] Voices => voices;
    public int CarCount => cars.Length;
    /// <summary>Voices whose filter is running (enabled + playing).</summary>
    public int ActiveVoices { get { int n = 0; foreach (var v in voices) if (v && v.enabled && v.Source.isPlaying) n++; return n; } }
    /// <summary>Car index the voice serves (-1 idle); tests compare with the nearest cars.</summary>
    public int CarOfVoice(int v) => voices[v].CarIndex;
    public CarController Car(int i) => cars[i];
    public float Distance(int i) => dist[i];
    public int Reassignments { get; private set; }

    public AIEngineVoicePool(Transform parent, WorldAudioConfig cfg, CarController[] aiCars, int[] racerNumbers)
    {
        this.cfg = cfg;
        cars = aiCars;
        numbers = racerNumbers;
        int n = cars.Length, k = Mathf.Min(cfg.aiVoices, n);
        dist = new float[n]; voiceOf = new int[n]; desired = new int[Mathf.Max(1, k)]; lastGear = new int[n];
        for (int i = 0; i < n; i++) { voiceOf[i] = -1; lastGear[i] = cars[i] ? cars[i].Gear : 1; }
        voices = new AIEngineVoice[k]; state = new State[k]; pending = new int[k];
        swapTimer = new float[k]; idleTimer = new float[k]; doppler = new float[k]; prevPos = new Vector3[k];
        for (int v = 0; v < k; v++)
        {
            voices[v] = AIEngineVoice.Create(parent, v, cfg.aiMinDistance, cfg.aiMaxDistance);
            voices[v].enabled = false;
            pending[v] = -1; doppler[v] = 1f;
        }
    }

    public void Tick(Vector3 listener, float dt, bool paused)
    {
        if (voices.Length == 0) return;
        Vector3 listenerVel = havePrevListener && dt > 1e-5f ? (listener - prevListener) / dt : Vector3.zero;
        prevListener = listener; havePrevListener = true;

        float now = Time.unscaledTime;
        if (now >= nextSelect) { nextSelect = now + cfg.aiReassignInterval; Select(listener); }

        float bus = AudioMix.Master * AudioMix.Sfx * AudioMix.Engine * cfg.aiEngineTrim;
        float cull = cfg.aiMaxDistance + 20f;
        for (int v = 0; v < voices.Length; v++)
        {
            var voice = voices[v];
            int ci = voice.CarIndex;
            switch (state[v])
            {
                case State.Idle:
                    voice.targetGain = 0f;
                    idleTimer[v] += dt;
                    if (voice.enabled && idleTimer[v] > 0.2f) { voice.Source.Stop(); voice.enabled = false; }
                    continue;
                case State.Swapping:
                    voice.targetGain = 0f;
                    swapTimer[v] += dt;
                    if (swapTimer[v] >= cfg.aiSwapFade || voice.Gain < 0.002f) Attach(v, pending[v]);
                    if (state[v] != State.Active) continue;
                    ci = voice.CarIndex;
                    break;
            }
            var car = cars[ci];
            if (!car) { Release(v); continue; }

            // position + manual doppler (radial velocities; Unity's doppler is off on Dc sources)
            Vector3 p = car.transform.position;
            Vector3 vel = dt > 1e-5f ? (p - prevPos[v]) / dt : Vector3.zero;
            prevPos[v] = p;
            voice.transform.position = p;
            Vector3 toSrc = p - listener;
            float d = toSrc.magnitude;
            float dop = 1f;
            if (d > 0.5f && cfg.aiDoppler > 0f)
            {
                Vector3 dir = toSrc / d;
                const float c = 343f;
                float vs = Vector3.Dot(vel, dir) * cfg.aiDoppler;          // + = source receding
                float vl = Vector3.Dot(listenerVel, dir) * cfg.aiDoppler;  // + = listener approaching
                dop = Mathf.Clamp((c + vl) / (c + vs), 0.6f, 1.6f);
            }
            doppler[v] = Mathf.Lerp(doppler[v], dop, 1f - Mathf.Exp(-dt * 12f));

            int gear = car.Gear;
            if (gear != lastGear[ci]) { if (gear > lastGear[ci] && lastGear[ci] > 0) voice.TriggerShift(); lastGear[ci] = gear; }

            float boost = car.Nitro ? car.Nitro.Boost01 : 0f;
            float trim = PitchTrim(ci);
            voice.targetFreq = car.Rpm / AIEngineVoice.RpmPerHz * trim * (1f + 0.1225f * boost) * doppler[v];
            voice.throttle = Mathf.Clamp01(car.Throttle);
            voice.limiter = car.Drivetrain != null && car.Drivetrain.Limiter;
            float range = 1f - Mathf.Clamp01((d - cfg.aiMaxDistance) / 20f);
            voice.targetGain = paused ? 0f : bus * (0.6f + 0.4f * car.Rpm01) * range;
            if (d > cull) Release(v);
        }
    }

    float PitchTrim(int ci)
    {
        uint h = (uint)(numbers[ci] * 2654435761u + 0x9E37u);
        h ^= h >> 15;
        float u = (h & 0xFFFF) / 65535f * 2f - 1f;
        return 1f + cfg.aiPitchSpread * u;
    }

    void Select(Vector3 listener)
    {
        int n = cars.Length, k = voices.Length;
        float cull = cfg.aiMaxDistance + 20f;
        desiredCount = 0;
        for (int i = 0; i < n; i++)
        {
            dist[i] = cars[i] ? Vector3.Distance(cars[i].transform.position, listener) : float.MaxValue;
            if (dist[i] > cull) continue;
            float e = Eff(i);
            // insertion into desired[] (sorted by effective distance, at most k)
            int pos = desiredCount;
            while (pos > 0 && Eff(desired[pos - 1]) > e) pos--;
            if (pos >= k) continue;
            int last = Mathf.Min(desiredCount, k - 1);
            for (int j = last; j > pos; j--) desired[j] = desired[j - 1];
            desired[pos] = i;
            if (desiredCount < k) desiredCount++;
        }

        // free voices whose car is no longer wanted (fade, then swap) and fill idle voices
        for (int v = 0; v < k; v++)
        {
            if (state[v] != State.Active) continue;
            int ci = voices[v].CarIndex;
            if (ci >= 0 && IsDesired(ci)) continue;
            int next = NextUnvoiced();
            if (next >= 0) { state[v] = State.Swapping; pending[v] = next; swapTimer[v] = 0f; voiceOf[next] = v; Reassignments++; }
            else Release(v);
        }
        for (int v = 0; v < k; v++)
        {
            if (state[v] != State.Idle) continue;
            int next = NextUnvoiced();
            if (next < 0) break;
            voiceOf[next] = v;
            Attach(v, next);
        }
    }

    float Eff(int i) => voiceOf[i] >= 0 ? dist[i] * (1f - cfg.aiHysteresis) - cfg.aiHysteresisMetres : dist[i];

    bool IsDesired(int ci) { for (int j = 0; j < desiredCount; j++) if (desired[j] == ci) return true; return false; }

    int NextUnvoiced() { for (int j = 0; j < desiredCount; j++) if (voiceOf[desired[j]] < 0) return desired[j]; return -1; }

    void Attach(int v, int ci)
    {
        var voice = voices[v];
        int old = voice.CarIndex;
        if (old >= 0 && old != ci && voiceOf[old] == v) voiceOf[old] = -1;
        if (ci < 0 || !cars[ci]) { Release(v); return; }
        voice.CarIndex = ci; voice.Car = cars[ci];
        voiceOf[ci] = v;
        pending[v] = -1;
        state[v] = State.Active;
        idleTimer[v] = 0f;
        prevPos[v] = cars[ci].transform.position;
        voice.transform.position = prevPos[v];
        doppler[v] = 1f;
        lastGear[ci] = cars[ci].Gear;
        voice.targetFreq = cars[ci].Rpm / AIEngineVoice.RpmPerHz * PitchTrim(ci);
        voice.burbleDepth = 0.2f + 0.1f * (PitchTrim(ci) - (1f - cfg.aiPitchSpread)) / Mathf.Max(1e-4f, 2f * cfg.aiPitchSpread);
        voice.Snap();
        if (!voice.enabled) voice.enabled = true;
        if (!voice.Source.isPlaying) voice.Source.Play();
    }

    void Release(int v)
    {
        var voice = voices[v];
        int ci = voice.CarIndex;
        if (ci >= 0 && voiceOf[ci] == v) voiceOf[ci] = -1;
        if (pending[v] >= 0 && voiceOf[pending[v]] == v) voiceOf[pending[v]] = -1;
        pending[v] = -1;
        voice.CarIndex = -1; voice.Car = null;
        voice.targetGain = 0f;
        state[v] = State.Idle;
        idleTimer[v] = 0f;
    }

    /// <summary>Stops every voice (scene teardown, results screen).</summary>
    public void StopAll()
    {
        for (int v = 0; v < voices.Length; v++) { Release(v); if (voices[v]) { voices[v].Source.Stop(); voices[v].enabled = false; } }
    }
}
