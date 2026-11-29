// WorldAudio — the race's world-audio orchestrator (D3, docs/WORLD_AUDIO_PLAN.md). One component on the "Race"
// object next to RaceAudio (BuildScene.SetupRace: `var wa = raceGo.AddComponent<WorldAudio>(); wa.loop = loop; wa.car = car;`).
// At Start it builds:
//   • AIEngineVoicePool: 3 pooled 3D LOW+MID engine voices that follow the nearest AI cars (§1).
//   • RoadNoiseSynth: wind, rumble, grit, cobble bumps, tyre roll, wet hiss and curb thrum for the player car (§2).
//   • Ambience emitters for the TrackConfig.trackId (WorldAudioPlacements) + auto crowd clusters (§3).
//   • Optionally the CC0 idle layer (§5).
// Per frame (no allocation): road targets from the player's wheels, emitter gains / line positions / culling,
// crowd swell when a car is within 40 m, voice assignment and doppler. Gains: AudioMix (Settings sliders, §4).
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(60)]
public class WorldAudio : MonoBehaviour
{
    public RaceManager loop;
    public CarController car;
    public WorldAudioConfig config;
    public bool aiEngines = true, roadLayers = true, ambience = true;

    // ---- read-only for tests / debug ----
    public static WorldAudio Instance { get; private set; }
    public WorldAudioConfig Config => cfg;
    public AIEngineVoicePool Pool { get; private set; }
    public RoadNoiseSynth Road { get; private set; }
    public IdleSampleLayer Idle { get; private set; }
    public AmbienceEmitter[] Emitters { get; private set; } = new AmbienceEmitter[0];
    public int ActiveEmitters { get; private set; }
    public SurfaceKind DominantSurface { get; private set; } = SurfaceKind.Asphalt;
    public int GroundedWheels { get; private set; }
    public int CurbWheels { get; private set; }
    public int AutoCrowdEmitters { get; private set; }
    public Transform Listener => listener;

    WorldAudioConfig cfg;
    Transform listener;
    float nextListenerSearch, nextCull;
    bool[] isCrowd = new bool[0];
    float[] swellHold = new float[0];
    readonly float[] surfW = new float[SurfaceSound.KindCount];
    Transform[] carTransforms = new Transform[0];
    Vector3 finishPos;
    bool haveFinish;
    System.Action<Racer, int> onFinished;
    System.Action<int> onTick;

    void Awake()
    {
        Instance = this;
        cfg = config ? config : WorldAudioConfig.Default;
        onFinished = OnRacerFinished;
        onTick = OnTick;
    }

    void OnEnable()
    {
        if (!loop) return;
        loop.RacerFinished += onFinished;
        loop.CountdownTick += onTick;
    }

    void OnDisable()
    {
        if (loop) { loop.RacerFinished -= onFinished; loop.CountdownTick -= onTick; }
        Pool?.StopAll();
        if (Road) Road.master = 0f;
        foreach (var e in Emitters) SetActive(e, false);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        if (!car && loop) car = loop.car;
        FindListener();

        // cars: the player plus the AI racers (AI order = racer order, stable for the race)
        var all = new List<CarController>();
        var ai = new List<CarController>();
        var nums = new List<int>();
        if (loop && loop.racers != null && loop.racers.Count > 0)
        {
            foreach (var r in loop.racers)
            {
                if (!r || !r.Car) continue;
                all.Add(r.Car);
                if (!r.isPlayer && r.Car != car) { ai.Add(r.Car); nums.Add(r.number * 31 + ai.Count); }
            }
        }
        else
        {
            foreach (var c in FindObjectsByType<CarController>(FindObjectsSortMode.None))
            {
                all.Add(c);
                if (c != car && c.GetComponent<AIDriver>()) { ai.Add(c); nums.Add(ai.Count); }
            }
        }
        carTransforms = new Transform[all.Count];
        for (int i = 0; i < all.Count; i++) carTransforms[i] = all[i].transform;

        if (aiEngines && cfg.aiVoices > 0 && ai.Count > 0) Pool = new AIEngineVoicePool(transform, cfg, ai.ToArray(), nums.ToArray());
        if (roadLayers) Road = RoadNoiseSynth.Create(transform);
        if (ambience) BuildAmbience(loop ? loop.TrackId : "");
        if (loop && loop.checkpoints != null && loop.checkpoints.Length > 0 && loop.checkpoints[0])
        { finishPos = loop.checkpoints[0].transform.position; haveFinish = true; }
        if (cfg.idleLayer || IdleSampleLayer.Force == 1) Idle = IdleSampleLayer.Create(transform, car, loop, cfg);
    }

    void FindListener()
    {
        var l = FindFirstObjectByType<AudioListener>();
        listener = l ? l.transform : null;
        nextListenerSearch = Time.unscaledTime + 1f;
    }

    // ---------------- ambience build ----------------
    static Vector3 Ground(Vector3 p)
    {
        if (Physics.Raycast(new Vector3(p.x, 600f, p.z), Vector3.down, out var hit, 1200f, ~0, QueryTriggerInteraction.Ignore))
            return new Vector3(p.x, hit.point.y + p.y, p.z);
        return p;
    }

    void BuildAmbience(string trackId)
    {
        var specs = WorldAudioPlacements.For(trackId);
        var list = new List<AmbienceEmitter>();
        var root = new GameObject("Ambience").transform;
        root.SetParent(transform, false);
        uint seed = 11;
        foreach (var s in specs)
        {
            Vector3[] line = null;
            if (s.line != null)
            {
                line = new Vector3[s.line.Length];
                for (int k = 0; k < line.Length; k++) line[k] = s.snap ? Ground(s.line[k]) : s.line[k];
            }
            Vector3 pos = s.follow ? Vector3.zero : line != null ? line[0] : s.snap ? Ground(s.pos) : s.pos;
            list.Add(AmbienceEmitter.Create(root, s.name, s.kind, pos, s.level, s.minDistance, s.maxDistance, s.follow, line, seed++));
        }

        // auto crowd emitters: clusters of Crowd blocks not already near a Crowd emitter
        AutoCrowdEmitters = 0;
        if (cfg.maxAutoCrowd > 0)
        {
            var centres = new List<Vector3>(); var counts = new List<int>();
            float r2 = cfg.autoCrowdClusterRadius * cfg.autoCrowdClusterRadius;
            foreach (var c in FindObjectsByType<Crowd>(FindObjectsSortMode.None))
            {
                Vector3 p = c.transform.position; int best = -1;
                for (int k = 0; k < centres.Count; k++) { Vector3 d = centres[k] - p; d.y = 0f; if (d.sqrMagnitude < r2) { best = k; break; } }
                if (best < 0) { centres.Add(p); counts.Add(1); }
                else { counts[best]++; centres[best] = Vector3.Lerp(centres[best], p, 1f / counts[best]); }
            }
            var order = new List<int>();
            for (int k = 0; k < centres.Count; k++) order.Add(k);
            order.Sort((a, b) => counts[b].CompareTo(counts[a]));
            foreach (int k in order)
            {
                if (AutoCrowdEmitters >= cfg.maxAutoCrowd) break;
                bool covered = false;
                foreach (var e in list)
                    if (e.kind == AmbienceKind.Crowd && (e.Nearest(centres[k]) - centres[k]).sqrMagnitude < 50f * 50f) { covered = true; break; }
                if (covered) continue;
                float level = Mathf.Clamp(0.5f + 0.1f * counts[k], 0.6f, 1f);
                list.Add(AmbienceEmitter.Create(root, $"Amb Crowd (auto) {AutoCrowdEmitters}", AmbienceKind.Crowd, centres[k] + Vector3.up * 2f, level, 12f, 160f, false, null, seed++));
                AutoCrowdEmitters++;
            }
        }

        Emitters = list.ToArray();
        isCrowd = new bool[Emitters.Length];
        swellHold = new float[Emitters.Length];
        for (int i = 0; i < Emitters.Length; i++) isCrowd[i] = Emitters[i].kind == AmbienceKind.Crowd;
        nextCull = 0f;
    }

    // ---------------- per frame ----------------
    void Update()
    {
        if ((!listener || !listener.gameObject.activeInHierarchy) && Time.unscaledTime >= nextListenerSearch) FindListener();
        Vector3 lp = listener ? listener.position : (car ? car.transform.position : transform.position);
        bool paused = (loop && loop.Paused) || RewindSystem.Scrubbing;   // D5: no squeal/road/wind stuck on during a rewind scrub
        UpdateRoad(paused);
        UpdateAmbience(lp, paused);
    }

    void LateUpdate()
    {
        if (Pool == null) return;
        Vector3 lp = listener ? listener.position : (car ? car.transform.position : transform.position);
        Pool.Tick(lp, Time.deltaTime, (loop && loop.Paused) || RewindSystem.Scrubbing);
    }

    void UpdateRoad(bool paused)
    {
        if (!Road) return;
        if (!car) { Road.master = 0f; return; }
        float v = Mathf.Abs(car.Speed), s01 = car.Speed01;

        for (int k = 0; k < surfW.Length; k++) surfW[k] = 0f;
        int grounded = 0, curb = 0;
        var wheels = car.wheels;
        for (int i = 0; i < wheels.Length; i++)
        {
            var w = wheels[i];
            if (!w || !w.GetGroundHit(out var hit)) continue;
            var kind = SurfaceSound.Classify(hit.collider);
            surfW[(int)kind] += 1f; grounded++;
            if (kind == SurfaceKind.Curb) curb++;
        }
        GroundedWheels = grounded; CurbWheels = curb;

        float rumble = 0f, rumbleHz = 0f, gritPm = 0f, grit = 0f, roll = 0f, rollHz = 0f, hiss = 0f, bumps = 0f, best = 0f;
        if (grounded > 0)
        {
            float inv = 1f / grounded;
            for (int k = 0; k < surfW.Length; k++)
            {
                if (surfW[k] <= 0f) continue;
                float wgt = surfW[k] * inv;
                var p = cfg.Surface((SurfaceKind)k);
                rumble += p.rumble * wgt; rumbleHz += p.rumbleHz * wgt; gritPm += p.gritPerMetre * wgt; grit += p.grit * wgt;
                roll += p.roll * wgt; rollHz += p.rollHz * wgt; hiss += p.hiss * wgt; bumps += p.bumpsPerMetre * wgt;
                if (surfW[k] > best) { best = surfW[k]; DominantSurface = (SurfaceKind)k; }
            }
        }
        else rumbleHz = 90f;

        float spdR = Mathf.Pow(Mathf.Clamp01(v / Mathf.Max(1f, cfg.rumbleFullSpeed)), 0.7f);
        Road.rumbleGain = rumble * spdR;
        Road.rumbleHz = Mathf.Max(30f, rumbleHz * (0.8f + 0.4f * Mathf.Clamp01(v / 40f)));
        Road.gritRate = gritPm * v;
        Road.gritGain = grit * Mathf.Clamp01(v / 8f);
        Road.bumpRate = bumps * v;
        Road.bumpGain = grounded > 0 ? 0.14f * (surfW[(int)SurfaceKind.Cobble] / grounded) * Mathf.Clamp01(v / 6f) : 0f;
        Road.rollGain = roll * Mathf.Clamp01(v / 40f);
        Road.rollHz = Mathf.Max(80f, rollHz + cfg.rollHzPerMps * v);
        Road.hissGain = hiss * Mathf.Clamp01(v / 30f);
        Road.curbGain = cfg.curbGain * curb * 0.5f * Mathf.Clamp01(v / 5f);
        Road.curbRate = v / Mathf.Max(0.1f, cfg.curbSpacing);
        Road.curbHz1 = cfg.curbHz1; Road.curbHz2 = cfg.curbHz2; Road.curbDecay = cfg.curbDecay;
        Road.windGain = cfg.windGain * s01 * s01;
        Road.windHz = cfg.windBaseHz + cfg.windHzPerMps * v;
        Road.gust = cfg.windGustDepth * Mathf.Clamp01((s01 - 0.5f) * 2f);
        Road.master = paused ? 0f : AudioMix.Master * AudioMix.Sfx * cfg.roadTrim;
    }

    void UpdateAmbience(Vector3 lp, bool paused)
    {
        if (Emitters.Length == 0) return;
        float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
        bool cullTick = now >= nextCull;
        if (cullTick) nextCull = now + 0.25f;
        float bus = AudioMix.Master * AudioMix.Ambient * (paused ? AudioMix.PauseAmbientDuck : 1f);
        float sw2 = cfg.swellRadius * cfg.swellRadius;
        int active = 0;
        for (int i = 0; i < Emitters.Length; i++)
        {
            var e = Emitters[i];
            if (!e) continue;
            if (e.follow) e.transform.position = lp;
            else if (e.line != null && e.line.Length > 0) e.transform.position = e.Nearest(lp);
            if (cullTick)
            {
                float reach = e.Source.maxDistance + cfg.cullMargin;
                SetActive(e, e.follow || (e.transform.position - lp).sqrMagnitude < reach * reach);
            }
            if (!e.enabled) continue;
            active++;
            e.targetGain = bus * e.level * cfg.AmbienceTrim(e.kind);
            if (isCrowd[i])
            {
                bool near = false;
                for (int c = 0; c < carTransforms.Length && !near; c++)
                {
                    var t = carTransforms[c];
                    if (t && (e.Nearest(t.position) - t.position).sqrMagnitude < sw2) near = true;
                }
                if (swellHold[i] > 0f) swellHold[i] -= dt;
                e.swell = near || swellHold[i] > 0f ? 1f : 0f;
                e.swellAttack = cfg.swellAttack; e.swellRelease = cfg.swellRelease;
            }
        }
        ActiveEmitters = active;
    }

    static void SetActive(AmbienceEmitter e, bool on)
    {
        if (!e) return;
        if (on && !e.enabled) { e.enabled = true; if (!e.Source.isPlaying) e.Source.Play(); }
        else if (!on && e.enabled) { e.Source.Stop(); e.enabled = false; }   // stop first: a Dc source must never play unfiltered
    }

    // ---------------- events ----------------
    void HoldCrowds(Vector3 at, float radius, float seconds)
    {
        float r2 = radius * radius;
        for (int i = 0; i < Emitters.Length; i++)
            if (isCrowd[i] && Emitters[i] && (Emitters[i].Nearest(at) - at).sqrMagnitude < r2) swellHold[i] = Mathf.Max(swellHold[i], seconds);
    }

    void OnRacerFinished(Racer r, int position)
    {
        if (!r) return;
        if (r.isPlayer) HoldCrowds(r.transform.position, 150f, cfg.finishSwellHold);
        else if (haveFinish) HoldCrowds(finishPos, 150f, cfg.finishSwellHold * 0.5f);
    }

    void OnTick(int t)
    {
        if (t == 0 && haveFinish) HoldCrowds(finishPos, 200f, 3f);
    }
}
