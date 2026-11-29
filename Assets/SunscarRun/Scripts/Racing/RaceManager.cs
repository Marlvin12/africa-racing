using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum RaceState { Ready, Countdown, Running, Finished }
// Circuit Race: Won = podium (P1–P3), Lost = P4–P6 (GAME_DESIGN_PLAN §4.1).
// Time Trial: Won = inside the par time, Lost = over it (the par never stops the race).
public enum PlayerResult { None, Won, Lost }

// Owns the race: state machine, countdown, rules, checkpoint routing per car, finish order, resets.
// HUD, audio and camera FX subscribe to the player events; RacerLap/RacerFinished cover every car.
// The race is over for the player when they finish; the AI keep racing to their own finish.
[DefaultExecutionOrder(-50)]
public class RaceManager : MonoBehaviour
{
    [Header("Rules (tune live)")]
    public TrackConfig track;
    public RaceMode mode = RaceMode.CircuitRace;
    public int laps = 3;
    [Tooltip("Time Trial target only; never ends a race")]
    public float parSeconds = 180f;
    public float countdownSeconds = 3f;
    public int podiumPlaces = 3;

    [Header("Scene refs")]
    public CarController car;              // the player's car
    public Checkpoint[] checkpoints;
    public List<Racer> racers = new List<Racer>();

    public RaceState State { get; private set; } = RaceState.Ready;
    public PlayerResult Result { get; private set; } = PlayerResult.None;
    public Racer PlayerRacer { get; private set; }
    public LapTracker PlayerLaps => PlayerRacer ? PlayerRacer.Laps : null;
    public int Lap => PlayerLaps ? PlayerLaps.Lap : 1;
    public int NextCheckpoint => PlayerLaps ? PlayerLaps.NextCheckpoint : 1;
    public float RaceTime { get; private set; }          // the player's clock (stops at their finish)
    public float Clock { get; private set; }             // race clock for everyone (keeps running)
    public float LapStartTime => PlayerLaps ? PlayerLaps.LapStartTime : 0f;
    public float LastLapTime => PlayerLaps ? PlayerLaps.LastLapTime : 0f;
    public float BestLap { get; private set; }           // record (saved), includes this race
    public float BestRace { get; private set; }
    public bool NewBest { get; private set; }
    public bool Paused { get; private set; }
    public float CountdownLeft { get; private set; }
    public float TimeLeft => Mathf.Max(0f, parSeconds - RaceTime);
    public bool HasPar => mode == RaceMode.TimeTrial;
    public float StuckSeconds { get; private set; }      // how long the player car has been crawling
    public float stuckHintAfter = 2f, autoResetAfter = 6f;
    public int FinishedCount { get; private set; }
    /// <summary>AI skill level for this race (GameSession, default Medium; the menu sets it before loading).</summary>
    public Difficulty Difficulty { get => GameSession.Difficulty; set => GameSession.Difficulty = value; }
    [Tooltip("After the player's finish the AI race on this long before still-running cars get a projected time (*)")]
    public float resultsAfter = 12f;
    public bool ResultsFinal { get; private set; }
    public float PlayerFinishClock { get; private set; }
    public event Action ResultsChanged;
    public IReadOnlyList<Racer> Racers => racers;

    // Player events (signatures kept from RaceLoop)
    public event Action<RaceState> StateChanged;
    public event Action<int> CheckpointPassed;   // checkpoint index
    public event Action<int, float> LapCompleted; // finished lap number, lap time
    public event Action<int> CountdownTick;       // 3,2,1,0(=GO)
    // Every car
    public event Action<Racer, int, float> RacerLap;   // racer, finished lap number, lap time
    public event Action<Racer, int> RacerFinished;     // racer, finishing position
    public event Action PositionsChanged;

    int lastTick = -1;
    PositionTracker tracker;

    [Serializable] class BestTimes { public float bestLap; public float bestRace; }
    const string PrefLap = "africa_racing.bestLap", PrefRace = "africa_racing.bestRace";

    void Awake()
    {
        if (track) { laps = track.laps; parSeconds = track.parSeconds; }
    }

    void Start()
    {
        Time.timeScale = 1f;
        Array.Sort(checkpoints, (a, b) => a.index.CompareTo(b.index));
        foreach (var c in checkpoints) c.Bind(this);
        racers.RemoveAll(r => !r);
        if (racers.Count == 0) racers.AddRange(FindObjectsByType<Racer>(FindObjectsSortMode.InstanceID));
        foreach (var r in racers)
        {
            r.GetComponent<LapTracker>().Begin(checkpoints[0], checkpoints.Length);
            if (r.isPlayer || (car && r.GetComponent<CarController>() == car)) PlayerRacer = r;
        }
        if (!car && PlayerRacer) car = PlayerRacer.GetComponent<CarController>();
        tracker = FindFirstObjectByType<PositionTracker>();
        if (car) car.InputEnabled = false;
        BestLap = PlayerPrefs.GetFloat(PrefLap, 0f);
        BestRace = PlayerPrefs.GetFloat(PrefRace, 0f);
        _ = LoadCloudBest();
        HighlightNext();
        Set(RaceState.Ready);
    }

    async Task LoadCloudBest()
    {
        if (!await PlayerAuthentication.SignedIn) return;
        var b = await PlayerSave.LoadAsync(new BestTimes());
        if (this == null || b == null) return;
        if (b.bestLap > 0 && (BestLap <= 0 || b.bestLap < BestLap)) BestLap = b.bestLap;
        if (b.bestRace > 0 && (BestRace <= 0 || b.bestRace < BestRace)) BestRace = b.bestRace;
    }

    public void StartRace()
    {
        if (State != RaceState.Ready) return;
        CountdownLeft = countdownSeconds;
        lastTick = -1;
        Set(RaceState.Countdown);
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void TogglePause()
    {
        if (State != RaceState.Running && State != RaceState.Countdown) return;
        Paused = !Paused;
        Time.timeScale = Paused ? 0f : 1f;
        StateChanged?.Invoke(State);
    }

    void Update()
    {
        var kb = Keyboard.current; var gp = Gamepad.current;
        bool over = State == RaceState.Finished;
        bool startPressed = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                            || (gp != null && gp.buttonSouth.wasPressedThisFrame);
        bool restartPressed = (kb != null && kb.rKey.wasPressedThisFrame) || (gp != null && gp.startButton.wasPressedThisFrame && over);
        bool pausePressed = (kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && gp.startButton.wasPressedThisFrame && !over);
        bool resetCar = (kb != null && kb.fKey.wasPressedThisFrame) || (gp != null && gp.buttonNorth.wasPressedThisFrame);

        if (State == RaceState.Ready && startPressed) StartRace();
        else if (over && (restartPressed || startPressed)) Restart();
        else if (restartPressed && Paused) Restart();
        if (pausePressed) TogglePause();
        if (resetCar && State == RaceState.Running && !Paused) ResetRacer(PlayerRacer);

        if (Paused) return;

        if (State == RaceState.Countdown)
        {
            CountdownLeft -= Time.deltaTime;
            int tick = Mathf.CeilToInt(CountdownLeft);
            if (tick != lastTick && tick >= 0) { lastTick = tick; CountdownTick?.Invoke(tick); }
            if (CountdownLeft <= 0f)
            {
                RaceTime = 0f; Clock = 0f;
                if (car) car.InputEnabled = true;
                Set(RaceState.Running);
            }
        }
        else if (State == RaceState.Running || State == RaceState.Finished)
        {
            Clock += Time.deltaTime;
            if (State == RaceState.Finished && !ResultsFinal && Clock - PlayerFinishClock >= resultsAfter) ProjectResults();
            if (State == RaceState.Running)
            {
                RaceTime = Clock;
                if (car && car.transform.position.y < -20f) ResetRacer(PlayerRacer);
                // Stuck against a barrier or flipped: hint first, then put the car back on track.
                bool crawling = car && ((car.SpeedKmh < 4f && Mathf.Abs(car.Throttle) > 0.1f) || car.Flipped);
                StuckSeconds = crawling ? StuckSeconds + Time.deltaTime : 0f;
                if (StuckSeconds > autoResetAfter || (car && car.Flipped && StuckSeconds > 2f)) { ResetRacer(PlayerRacer); StuckSeconds = 0f; }
            }
        }
    }

    /// <summary>True while this racer is still racing (the AI keep going after the player finishes).</summary>
    public bool IsRacing(Racer r) =>
        r && !r.Finished && (State == RaceState.Running || (State == RaceState.Finished && !r.isPlayer));

    public void OnCheckpoint(Checkpoint cp, CarController who)
    {
        if (!who) return;
        var r = who.GetComponent<Racer>();
        if (!IsRacing(r)) return;
        var pass = r.Laps.TryPass(cp, Clock, laps);
        if (pass == LapTracker.Pass.Ignored) return; // wrong gate or out of order
        bool player = r == PlayerRacer;
        if (pass == LapTracker.Pass.Checkpoint)
        {
            if (player) { CheckpointPassed?.Invoke(cp.index); HighlightNext(); }
            return;
        }
        int lapNo = r.Laps.CompletedLaps;
        float lapTime = r.Laps.LastLapTime;
        RacerLap?.Invoke(r, lapNo, lapTime);
        if (player)
        {
            if (BestLap <= 0f || lapTime < BestLap) BestLap = lapTime;
            LapCompleted?.Invoke(lapNo, lapTime);
            HighlightNext();
        }
        if (pass == LapTracker.Pass.Finish) Finish(r);
    }

    void Finish(Racer r)
    {
        r.FinishPosition = ++FinishedCount;
        RacerFinished?.Invoke(r, r.FinishPosition);   // AIDriver switches to its cool-down cruise
        if (r == PlayerRacer) FinishPlayer();
        else if (State == RaceState.Finished) ResultsChanged?.Invoke();
        NotifyPositions();
    }

    void FinishPlayer()
    {
        if (State != RaceState.Running) return;
        RaceTime = PlayerLaps.FinishTime;
        Result = mode == RaceMode.TimeTrial
            ? (RaceTime <= parSeconds ? PlayerResult.Won : PlayerResult.Lost)
            : (PlayerRacer.FinishPosition <= podiumPlaces ? PlayerResult.Won : PlayerResult.Lost);
        NewBest = BestRace <= 0f || RaceTime < BestRace;
        if (NewBest) BestRace = RaceTime;
        SaveBest();
        PlayerFinishClock = Clock;
        // The player's car keeps rolling: the AI brain takes over (GAME_DESIGN_PLAN §4.1).
        if (car)
        {
            car.InputEnabled = false;
            if (!car.GetComponent<AIDriver>())
            {
                var brain = car.gameObject.AddComponent<AIDriver>();
                brain.profile = AIDriverProfile.PlayerBrain();
                brain.manager = this;
            }
        }
        foreach (var c in checkpoints) c.SetNext(false);
        Set(RaceState.Finished);
        ResultsChanged?.Invoke();
    }

    // Cars still running resultsAfter s after the player's finish get t + remaining_m / avg_speed, shown with *.
    void ProjectResults()
    {
        ResultsFinal = true;
        float L = tracker ? tracker.Length : 0f;
        foreach (var r in racers)
        {
            if (!r || r.Finished || L <= 0f) continue;
            float avg = Mathf.Max(1f, r.Progress / Mathf.Max(1f, Clock));
            r.ProjectedTime = Clock + Mathf.Max(0f, laps * L - r.Progress) / avg;
        }
        ResultsChanged?.Invoke();
    }

    public struct ResultRow
    {
        public Racer racer;
        public float time;      // finish time, projected time, or 0 while unknown
        public bool projected;
    }

    readonly List<ResultRow> results = new List<ResultRow>();
    /// <summary>Finish order: finished cars by finish position, then projected times, then live standings.</summary>
    public List<ResultRow> Results()
    {
        results.Clear();
        foreach (var r in racers)
        {
            if (!r) continue;
            if (r.Finished) results.Add(new ResultRow { racer = r, time = r.Laps.FinishTime });
            else results.Add(new ResultRow { racer = r, time = r.ProjectedTime, projected = r.ProjectedTime > 0f });
        }
        results.Sort((a, b) =>
        {
            bool fa = a.racer.Finished, fb = b.racer.Finished;
            if (fa && fb) return a.racer.FinishPosition.CompareTo(b.racer.FinishPosition);
            if (fa != fb) return fa ? -1 : 1;
            if (a.projected && b.projected) return a.time.CompareTo(b.time);
            if (a.projected != b.projected) return a.projected ? -1 : 1;
            return a.racer.Position.CompareTo(b.racer.Position);
        });
        return results;
    }

    internal void NotifyPositions() => PositionsChanged?.Invoke();

    void SaveBest()
    {
        PlayerPrefs.SetFloat(PrefLap, BestLap);
        PlayerPrefs.SetFloat(PrefRace, BestRace);
        PlayerPrefs.Save();
        _ = SaveCloudBest(new BestTimes { bestLap = BestLap, bestRace = BestRace });
    }

    static async Task SaveCloudBest(BestTimes b)
    {
        if (await PlayerAuthentication.SignedIn) await PlayerSave.SaveAsync(b);
    }

    /// <summary>Puts a car back at its last-passed checkpoint's respawn, on a spot clear of other cars.</summary>
    public void ResetRacer(Racer r)
    {
        if (!r || !r.Laps || !r.Laps.LastPassed) return;
        var cp = r.Laps.LastPassed;
        var t = cp.respawnPoint ? cp.respawnPoint : cp.transform;
        Vector3 basePos = t.position, right = t.right;
        Vector3 at = basePos;
        float[] lanes = { 0f, -4f, 4f, -8f, 8f };
        foreach (float lane in lanes)
        {
            Vector3 p = basePos + right * lane;
            bool clear = true;
            foreach (var o in racers)
                if (o && o != r && (o.transform.position - p).sqrMagnitude < 5f * 5f) { clear = false; break; }
            if (clear) { at = p; break; }
        }
        r.GetComponent<CarController>().Teleport(at + Vector3.up * 0.6f, t.rotation);
        r.Laps.NoteReset();
    }

    // Kept for old callers (F key / tests): resets the player.
    public void ResetCarToCheckpoint() => ResetRacer(PlayerRacer);

    void HighlightNext()
    {
        int next = NextCheckpoint;
        foreach (var c in checkpoints) c.SetNext(c.index == next);
    }

    void Set(RaceState s)
    {
        State = s;
        StateChanged?.Invoke(s);
    }

    public static string FormatTime(float t)
    {
        if (t <= 0f) return "--:--.--";
        int m = (int)(t / 60f);
        float s = t - m * 60f;
        return $"{m}:{s:00.00}";
    }
}
