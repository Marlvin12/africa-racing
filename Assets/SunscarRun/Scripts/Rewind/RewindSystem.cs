using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// D5 ten-second rewind, Flashback-style (RESEARCH #3). Every physics step while the race runs, the full state of every
// racer goes into a preallocated ring (bufferSeconds × 1/fixedDeltaTime frames; 10 s at the project's 100 Hz = 1,000):
// Rigidbody pose + velocities, CarController steer/handbrake + Drivetrain, NitroSystem, LapTracker, AIDriver brain,
// Racer.Progress, wheel-visual poses, and the RaceManager clock + splits (needs the staged patches/*.diff).
//
// Controls: hold Backspace / gamepad East (B, Circle) to scrub back (time stops, the world is posed from the ring at
// scrubSpeed × real time, the camera keeps damping on unscaled time); release to resume from that instant. A tap
// (< tapHold s) rewinds tapSeconds. R (restart), F/Y (reset), Esc/Start (pause), C/Select (camera) are untouched.
// Uses per race: circuitRaceUses (3) in Circuit Race, timeTrialUses (0) in Time Trial; a rewound TT lap is never a record
// (RaceManager.LapRewound, GhostRecorder drops it). The ring is cleared whenever the player completes a lap or any car
// finishes, so a rewind never un-does a lap line or a finish. Disabled once the player has finished.
// HUD: read Available / UsesLeft / MaxUses / HintText / Scrubbing / ScrubSeconds / Scrub01 and listen to Changed.
// Allocation-free per frame (all buffers made on the first running step).
[DefaultExecutionOrder(-1000)]
[AddComponentMenu("Sunscar Run/Rewind System")]
public class RewindSystem : MonoBehaviour
{
    public RaceManager manager;
    public float bufferSeconds = 10f;
    public int circuitRaceUses = 3;
    public int timeTrialUses = 0;
    [Tooltip("Seconds of race time scrubbed per real second while held")]
    public float scrubSpeed = 2f;
    [Tooltip("A press shorter than this (real s) is a tap")]
    public float tapHold = 0.2f;
    public float tapSeconds = 3f;
    [Tooltip("Shortest rewind a commit makes (s)")]
    public float minRewindSeconds = 0.5f;

    // ---- HUD ----
    public static bool Scrubbing { get; private set; }
    public static RewindSystem Instance { get; private set; }
    public int MaxUses { get; private set; }
    public int UsesLeft { get; private set; }
    public float BufferedSeconds => count > 1 ? (count - 1) * stepDt : 0f;
    public float ScrubSeconds { get; private set; }
    public float Scrub01 => bufferSeconds > 0f ? Mathf.Clamp01(ScrubSeconds / bufferSeconds) : 0f;
    /// <summary>Race clock of the frame the scrub currently shows (HUD timer while scrubbing).</summary>
    public float PreviewClock { get; private set; }
    public bool Available => manager && manager.State == RaceState.Running && !manager.Paused && UsesLeft > 0 && BufferedSeconds >= minRewindSeconds && !PlayerFinished;
    public string HintText => hints != null && UsesLeft >= 0 && UsesLeft < hints.Length ? hints[UsesLeft] : "";
    public int Frames => count;
    public int CarCount => cars.Count;
    /// <summary>Seconds actually rewound.</summary>
    public event Action<float> Rewound;
    public event Action ScrubStarted;
    /// <summary>Press with no rewind available (no uses / nothing buffered): HUD flash.</summary>
    public event Action Denied;
    /// <summary>Anything the hint shows changed (uses, availability edge, scrub start/end).</summary>
    public event Action Changed;

    // ---- per-car frame ----
    struct CarFrame
    {
        public Vector3 pos, vel, angVel;
        public Quaternion rot;
        public CarController.RewindState drive;
        public NitroSystem.RewindState nitro;
        public LapTracker.State laps;
        public AIDriver.RewindState ai;
        public float progress;
    }
    struct WheelPose { public Vector3 p; public Quaternion r; }

    readonly List<CarController> cars = new List<CarController>();
    readonly List<Rigidbody> bodies = new List<Rigidbody>();
    readonly List<Racer> racers = new List<Racer>();
    readonly List<NitroSystem> nitros = new List<NitroSystem>();
    readonly List<AIDriver> brains = new List<AIDriver>();
    readonly List<TyreFX> tyres = new List<TyreFX>();
    RigidbodyInterpolation[] interp;
    CarFrame[] frames;          // [capacity × cars]
    WheelPose[] wheels;         // [capacity × cars × 4]
    RaceManager.RewindState[] race;
    int capacity, head = -1, count, nCars;
    float stepDt = 0.01f;
    bool built, wasAvailable, held, subscribed;
    float holdReal, savedTimeScale = 1f;
    CinemachineBrain brain;
    bool brainIgnored;
    CinemachineBrain.UpdateMethods brainUpdate;
    PositionTracker tracker;
    string[] hints;

    bool PlayerFinished => manager.PlayerRacer && manager.PlayerRacer.Finished;

    void Awake() { Instance = this; Scrubbing = false; }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (Scrubbing) { Scrubbing = false; if (Time.timeScale == 0f && manager && !manager.Paused) Time.timeScale = savedTimeScale; }
        Subscribe(false);
    }

    void Start()
    {
        if (!manager) manager = FindFirstObjectByType<RaceManager>();
        if (!manager) { enabled = false; return; }
        tracker = FindFirstObjectByType<PositionTracker>();
        brain = FindFirstObjectByType<CinemachineBrain>();
        MaxUses = manager.TimeTrial ? timeTrialUses : circuitRaceUses;
        UsesLeft = MaxUses;
        hints = new string[Mathf.Max(1, MaxUses + 1)];
        for (int i = 0; i < hints.Length; i++) hints[i] = i > 0 ? $"REWIND  ({i} LEFT)" : "NO REWINDS LEFT";
        Subscribe(true);
    }

    void Subscribe(bool on)
    {
        if (!manager || subscribed == on) return;
        if (on) { manager.LapCompleted += OnPlayerLap; manager.RacerFinished += OnFinish; }
        else { manager.LapCompleted -= OnPlayerLap; manager.RacerFinished -= OnFinish; }
        subscribed = on;
    }

    void OnPlayerLap(int lap, float t) => Clear();
    void OnFinish(Racer r, int pos) => Clear();
    /// <summary>Drops every buffered frame (lap line, finish, scene events).</summary>
    public void Clear() { count = 0; head = -1; }

    void Build()
    {
        built = true;
        stepDt = Time.fixedDeltaTime;
        capacity = Mathf.CeilToInt(bufferSeconds / stepDt) + 1;
        foreach (var r in manager.Racers)
        {
            if (!r) continue;
            var c = r.GetComponent<CarController>();
            if (!c) continue;
            cars.Add(c); bodies.Add(c.GetComponent<Rigidbody>()); racers.Add(r);
            nitros.Add(c.GetComponent<NitroSystem>()); brains.Add(c.GetComponent<AIDriver>()); tyres.Add(c.GetComponent<TyreFX>());
        }
        nCars = cars.Count;
        frames = new CarFrame[capacity * nCars];
        wheels = new WheelPose[capacity * nCars * 4];
        race = new RaceManager.RewindState[capacity];
        interp = new RigidbodyInterpolation[nCars];
    }

    // ---------------- capture (start of every physics step, before any controller) ----------------
    void FixedUpdate()
    {
        if (!manager || manager.State != RaceState.Running || manager.Paused || Scrubbing || PlayerFinished) return;
        if (!built) Build();
        if (nCars == 0) return;
        head = (head + 1) % capacity;
        if (count < capacity) count++;
        int b = head * nCars;
        for (int i = 0; i < nCars; i++)
        {
            var c = cars[i]; var rb = bodies[i];
            if (!c) continue;
            ref var f = ref frames[b + i];
            f.pos = rb.position; f.rot = rb.rotation; f.vel = rb.linearVelocity; f.angVel = rb.angularVelocity;
            f.drive = c.CaptureRewind();
            if (nitros[i]) f.nitro = nitros[i].CaptureRewind();
            f.laps = racers[i].Laps.Capture();
            if (brains[i]) f.ai = brains[i].CaptureRewind();
            f.progress = racers[i].Progress;
            int w = (b + i) * 4;
            for (int k = 0; k < 4; k++)
            {
                var v = k < c.wheelVisuals.Length ? c.wheelVisuals[k] : null;
                if (!v) continue;
                wheels[w + k] = new WheelPose { p = c.transform.InverseTransformPoint(v.position), r = Quaternion.Inverse(c.transform.rotation) * v.rotation };
            }
        }
        race[head] = manager.CaptureRewind();
    }

    int Index(int framesBack) => ((head - framesBack) % capacity + capacity) % capacity;

    // ---------------- input + scrub ----------------
    void Update()
    {
        if (!manager) return;
        bool avail = Available;
        if (avail != wasAvailable) { wasAvailable = avail; Changed?.Invoke(); }

        var kb = Keyboard.current; var gp = Gamepad.current;
        bool down = (kb != null && kb.backspaceKey.isPressed) || (gp != null && gp.buttonEast.isPressed);
        bool pressed = down && !held;
        held = down;

        if (Scrubbing)
        {
            if (manager.Paused || manager.State != RaceState.Running) { Commit(false); return; }
            holdReal += Time.unscaledDeltaTime;
            if (down) ScrubSeconds = Mathf.Min(BufferedSeconds, ScrubSeconds + Time.unscaledDeltaTime * scrubSpeed);
            Pose(FramesBack(ScrubSeconds));
            if (!down) Commit(true);
            return;
        }
        if (pressed)
        {
            if (!avail) { if (manager.State == RaceState.Running && !manager.Paused) Denied?.Invoke(); return; }
            BeginScrub();
        }
    }

    void LateUpdate()
    {
        // CarController.Update writes the wheel visuals from the (frozen) WheelColliders; put them where the frame had them.
        if (!Scrubbing) return;
        int idx = Index(FramesBack(ScrubSeconds));
        for (int i = 0; i < nCars; i++)
        {
            var c = cars[i];
            if (!c) continue;
            int w = (idx * nCars + i) * 4;
            for (int k = 0; k < 4 && k < c.wheelVisuals.Length; k++)
                if (c.wheelVisuals[k]) c.wheelVisuals[k].SetPositionAndRotation(c.transform.TransformPoint(wheels[w + k].p), c.transform.rotation * wheels[w + k].r);
        }
    }

    int FramesBack(float seconds) => Mathf.Clamp(Mathf.RoundToInt(seconds / stepDt), 0, Mathf.Max(0, count - 1));

    void BeginScrub()
    {
        savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        Scrubbing = true;
        ScrubSeconds = 0f; holdReal = 0f;
        for (int i = 0; i < nCars; i++) if (bodies[i]) { interp[i] = bodies[i].interpolation; bodies[i].interpolation = RigidbodyInterpolation.None; }
        // physics is stopped, so SmartUpdate/FixedUpdate would freeze the camera: damp on unscaled time in LateUpdate
        if (brain && !brain.IgnoreTimeScale) { brainUpdate = brain.UpdateMethod; brain.IgnoreTimeScale = true; brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate; brainIgnored = true; }
        ScrubStarted?.Invoke();
        Changed?.Invoke();
    }

    // Shows frame `back` without touching any simulation state (time is stopped).
    void Pose(int back)
    {
        int idx = Index(back), b = idx * nCars;
        for (int i = 0; i < nCars; i++)
        {
            if (!cars[i]) continue;
            ref var f = ref frames[b + i];
            cars[i].transform.SetPositionAndRotation(f.pos, f.rot);
        }
        PreviewClock = race[idx].clock;
    }

    void Commit(bool resume)
    {
        float secs = ScrubSeconds;
        if (holdReal < tapHold) secs = Mathf.Max(secs, tapSeconds);
        secs = Mathf.Clamp(Mathf.Max(secs, minRewindSeconds), 0f, BufferedSeconds);
        EndScrub(resume);
        RestoreFrames(FramesBack(secs), true);
    }

    void EndScrub(bool resume)
    {
        Scrubbing = false;
        for (int i = 0; i < nCars; i++) if (bodies[i]) bodies[i].interpolation = interp[i];
        if (brainIgnored && brain) { brain.IgnoreTimeScale = false; brain.UpdateMethod = brainUpdate; brainIgnored = false; }
        if (resume && !manager.Paused) Time.timeScale = savedTimeScale;
        ScrubSeconds = 0f;
    }

    /// <summary>Rewinds now, without the scrub (tests, scripted use). Spends a use unless free. False when not possible.</summary>
    public bool RewindBy(float seconds, bool free = false)
    {
        if (Scrubbing || !manager || manager.State != RaceState.Running || PlayerFinished) return false;
        if (!free && UsesLeft <= 0) return false;
        int back = FramesBack(seconds);
        if (back <= 0) return false;
        RestoreFrames(back, !free);
        return true;
    }

    void RestoreFrames(int back, bool spend)
    {
        if (count == 0 || back <= 0) return;
        int idx = Index(back), b = idx * nCars;
        var player = manager.car;
        Vector3 before = player ? player.transform.position : Vector3.zero;
        for (int i = 0; i < nCars; i++)
        {
            var c = cars[i];
            if (!c) continue;
            ref var f = ref frames[b + i];
            c.RestorePose(f.pos, f.rot, f.vel, f.angVel);
            c.RestoreRewind(f.drive);
            if (nitros[i]) nitros[i].RestoreRewind(f.nitro);
            racers[i].Laps.Restore(f.laps);
            if (brains[i]) brains[i].RestoreRewind(f.ai);
            racers[i].Progress = f.progress;
            if (tyres[i]) tyres[i].BreakMarks();
            var e = tracker ? tracker.Get(c) : null;
            if (e != null) e.hint = -1;
            int w = (b + i) * 4;
            for (int k = 0; k < 4 && k < c.wheelVisuals.Length; k++)
                if (c.wheelVisuals[k]) c.wheelVisuals[k].SetPositionAndRotation(c.transform.TransformPoint(wheels[w + k].p), c.transform.rotation * wheels[w + k].r);
        }
        manager.RestoreRewind(race[idx]);
        Physics.SyncTransforms();
        // the frames after the restored one never happened
        head = idx; count -= back;
        float secs = back * stepDt;
        if (player) CinemachineCore.OnTargetObjectWarped(player.transform, player.transform.position - before);
        if (spend) { UsesLeft = Mathf.Max(0, UsesLeft - 1); if (manager.TimeTrial) manager.LapRewound = true; }
        Rewound?.Invoke(secs);
        Changed?.Invoke();
    }

    // ---------------- tests ----------------
    /// <summary>The buffered player-relative state `framesBack` steps ago (0 = newest).</summary>
    public bool Peek(int carIndex, int framesBack, out Vector3 pos, out Vector3 vel, out float clock, out int nextCheckpoint)
    {
        pos = vel = default; clock = 0f; nextCheckpoint = -1;
        if (carIndex < 0 || carIndex >= nCars || framesBack < 0 || framesBack >= count) return false;
        int idx = Index(framesBack);
        ref var f = ref frames[idx * nCars + carIndex];
        pos = f.pos; vel = f.vel; clock = race[idx].clock; nextCheckpoint = f.laps.next;
        return true;
    }

    public int IndexOf(CarController c) => cars.IndexOf(c);
    public float StepSeconds => stepDt;
}
