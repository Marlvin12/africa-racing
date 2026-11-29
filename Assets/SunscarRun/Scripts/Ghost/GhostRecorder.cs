using System;
using UnityEngine;

// D5 ghost recorder (RESEARCH #2, GAME_DESIGN_PLAN §4.2). Samples the player car's render pose (interpolated Rigidbody) in
// LateUpdate at sampleHz on the lap clock (RaceManager.Clock − LapStartTime, the clock the official lap time uses), each
// sample interpolated between the two frames that straddle its nominal time, into a preallocated array. On every
// completed player lap: if the lap is clean (recorded from its start, never rewound, not over maxLapSeconds) and beats the
// best ghost (file or this session), it becomes the best ghost, is written to ghost_{track}_{car}.bin and BestChanged fires
// (GhostPlayer swaps to it). Records in Time Trial only unless recordInRace. No allocation per frame; the file write
// happens once per new best (~40 KB).
[DefaultExecutionOrder(100)]
[AddComponentMenu("Sunscar Run/Ghost Recorder")]
public class GhostRecorder : MonoBehaviour
{
    public RaceManager manager;
    [Range(10, 30)] public int sampleHz = 20;
    public float maxLapSeconds = 300f;
    public bool recordInRace = false;

    /// <summary>(lapTime, samples, bytesWritten) when a new best ghost is stored.</summary>
    public event Action<float, int, long> BestChanged;

    public GhostSample[] Best => best;
    public int BestCount { get; private set; }
    public float BestLapTime { get; private set; }
    public int CurrentCount => count;
    public bool CurrentLapValid => valid;
    public string FilePath { get; private set; }
    public long LastFileBytes { get; private set; }
    public int Hz => sampleHz;
    public int Capacity => current != null ? current.Length : 0;

    GhostSample[] current, best;
    int count;
    bool valid, subscribed, active;
    Vector3 prevPos; Quaternion prevRot = Quaternion.identity; float prevT = -1f, prevSteer, prevKmh; bool hasPrev;
    RewindSystem rewind;
    CarController car;

    void Awake()
    {
        int cap = Mathf.CeilToInt(maxLapSeconds * sampleHz) + 2;
        current = new GhostSample[cap];
        best = new GhostSample[cap];
    }

    void Start()
    {
        if (!manager) manager = FindFirstObjectByType<RaceManager>();
        if (!manager) { enabled = false; return; }
        car = manager.car;
        active = manager.TimeTrial || recordInRace;
        FilePath = GhostFile.PathFor(manager.TrackId, GameSession.CarId);
        // the stored best is the bar a new lap must beat
        if (GhostFile.Read(FilePath, manager.TrackId, GameSession.CarId, best, out int n, out int hz, out float lap) && hz == sampleHz)
        { BestCount = n; BestLapTime = lap; }
        rewind = FindFirstObjectByType<RewindSystem>();
        Subscribe(true);
        BeginLap(true);
    }

    void OnEnable() => Subscribe(true);
    void OnDisable() => Subscribe(false);

    void Subscribe(bool on)
    {
        if (!manager || subscribed == on) return;
        if (on) { manager.LapCompleted += OnLap; if (rewind) rewind.Rewound += OnRewound; }
        else { manager.LapCompleted -= OnLap; if (rewind) rewind.Rewound -= OnRewound; }
        subscribed = on;
    }

    void BeginLap(bool fromStart)
    {
        count = 0;
        valid = fromStart;
    }

    float LapT => manager.Clock - manager.LapStartTime;

    void LateUpdate()
    {
        if (!active || !car || manager.State != RaceState.Running || RewindSystem.Scrubbing) return;
        float t = LapT;
        Vector3 pos = car.transform.position; Quaternion rot = car.transform.rotation;
        float steer = car.SteerInput, kmh = car.SpeedKmh;
        if (!hasPrev || t < prevT) { prevPos = pos; prevRot = rot; prevT = t; prevSteer = steer; prevKmh = kmh; hasPrev = true; if (count == 0 && t > 0.25f) valid = false; }   // joined mid-lap: not a full lap
        float step = 1f / sampleHz;
        while (count < current.Length && count * step <= t)
        {
            float nominal = count * step;
            float u = t > prevT ? Mathf.Clamp01((nominal - prevT) / (t - prevT)) : 1f;
            current[count++] = new GhostSample
            {
                position = Vector3.LerpUnclamped(prevPos, pos, u),
                rotation = Quaternion.Slerp(prevRot, rot, u),
                steer = Mathf.Lerp(prevSteer, steer, u),
                speedKmh = Mathf.Lerp(prevKmh, kmh, u),
            };
        }
        if (count >= current.Length) valid = false;
        prevPos = pos; prevRot = rot; prevT = t; prevSteer = steer; prevKmh = kmh;
    }

    void OnLap(int lapNo, float lapTime)
    {
        if (!active) return;
        bool better = BestCount == 0 || BestLapTime <= 0f || lapTime < BestLapTime;
        if (valid && count > 2 && lapTime <= maxLapSeconds && better)
        {
            Array.Copy(current, best, count);
            BestCount = count; BestLapTime = lapTime;
            LastFileBytes = GhostFile.Write(FilePath, manager.TrackId, GameSession.CarId, sampleHz, lapTime, best, count);
            BestChanged?.Invoke(lapTime, count, LastFileBytes);
        }
        // the next lap starts now: shift the previous frame into its time base so interpolation stays continuous
        if (hasPrev) prevT -= lapTime;
        BeginLap(true);
    }

    // A rewind inside this lap: drop the samples after the new lap time and mark the lap as not a record.
    void OnRewound(float seconds)
    {
        valid = false;
        float t = LapT;
        int keep = Mathf.Clamp(Mathf.FloorToInt(t * sampleHz) + 1, 0, count);
        count = keep;
        hasPrev = false;
    }

    /// <summary>Deletes the stored ghost for this track + car (Settings → reset records, tests).</summary>
    public void ClearBest()
    {
        BestCount = 0; BestLapTime = 0f;
        try { if (!string.IsNullOrEmpty(FilePath) && System.IO.File.Exists(FilePath)) System.IO.File.Delete(FilePath); }
        catch (Exception e) { Debug.LogWarning($"Ghost: delete failed ({e.Message})"); }
    }
}
