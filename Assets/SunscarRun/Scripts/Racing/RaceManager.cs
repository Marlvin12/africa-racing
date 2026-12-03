using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum RaceState { Ready, Countdown, Running, Finished }
// Circuit Race: Won = podium (P1–P3), Lost = P4–P6 (GAME_DESIGN_PLAN §4.1).
// Time Trial: Won = a medal lap (GAME_DESIGN_PLAN §4.2), Lost = none.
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
    public float BestLap { get; private set; }           // record for this track + mode + car (saved), includes this race
    public float BestRace { get; private set; }
    public bool NewBest { get; private set; }
    public bool Paused { get; private set; }
    public float CountdownLeft { get; private set; }
    public float TimeLeft => Mathf.Max(0f, parSeconds - RaceTime);
    /// <summary>Par countdown on the HUD: off since T10 (Time Trial = laps vs your PB + medals, Circuit Race = opponents).</summary>
    public bool HasPar => false;
    public bool TimeTrial => mode == RaceMode.TimeTrial;
    public const int UnlimitedLaps = 9999;
    /// <summary>Time Trial with no lap count: runs until Esc → END SESSION.</summary>
    public bool Unlimited => TimeTrial && laps >= UnlimitedLaps;
    public string TrackId => track ? track.trackId : "savanna";
    public string ModeId => RaceRecords.ModeId(mode);
    /// <summary>The saved record for this track + mode + car (an empty one when there is none).</summary>
    public TrackRecord Record => RaceRecords.Get(TrackId, ModeId, GameSession.CarId);
    // ---- Time Trial sectors (3, split at the checkpoints nearest 1/3 and 2/3 of the gates) ----
    public int[] SectorGates { get; private set; } = new int[0];
    /// <summary>sector 1..3, lap time at the sector end, delta vs the PB lap's split (NaN = no PB yet),
    /// kind: 0 slower, 1 faster, 2 best-ever sector.</summary>
    public event Action<int, float, float, int> SplitPassed;
    public string LastSplitText { get; private set; } = "";
    readonly float[] lapSplits = new float[RaceRecords.Sectors];
    public int PersonalBests { get; private set; }       // Time Trial PB laps this session
    public int Medal { get; private set; }               // Time Trial medal of the saved best lap (0..3)
    public bool NewMedal { get; private set; }
    // ---- credits (GAME_DESIGN_PLAN §4.4): earned this race, saved with the records ----
    public int CreditsEarned { get; private set; }
    public int CreditsBefore { get; private set; }
    public string CreditsNote { get; private set; } = "";
    /// <summary>F1 (BP P0-1): every Earn() of this race in order, for the staged results reveal ("P3" = place award).</summary>
    /// <summary>F1: the results screen's skip hook. Returns true when it consumed Enter (reveal jumped to its end state);
    /// the next Enter takes the default action (RACE AGAIN).</summary>
    public Func<bool> ResultsSkip;
    public readonly List<(string why, int amount)> CreditItems = new List<(string, int)>();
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

    void Awake()
    {
        GameSession.ApplySettings();
        if (track) { laps = track.laps; parSeconds = track.parSeconds; }
        mode = GameSession.Mode;
        if (mode != RaceMode.TimeTrial) { if (GameSession.Laps > 0) laps = GameSession.Laps; return; }
        // Time Trial is solo: the AI cars never wake up (before their Awake; this runs at order -50).
        laps = GameSession.TimeTrialLaps > 0 ? GameSession.TimeTrialLaps : UnlimitedLaps;
        foreach (var r in racers)
        {
            if (!r || r.isPlayer || (car && r.GetComponent<CarController>() == car)) continue;
            r.gameObject.SetActive(false);
            Destroy(r.gameObject);
        }
        racers.RemoveAll(r => !r || !r.gameObject.activeSelf);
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
        RaceControls.Attach(this, car);   // D6: DriverInput, rumble, braking line, look-back + AssistSettings (supersedes GameSettings.ApplyAssists)
        RaceRadio.Attach(this);           // in-race music from GO! (Resources/Music; does nothing when there are no clips)
        if (car && GameSession.Paint.HasValue)
        {
            var paint = car.GetComponent<CarPaint>();
            if (!paint) paint = car.gameObject.AddComponent<CarPaint>();
            paint.color = GameSession.Paint.Value; paint.solid = true; paint.Apply();
        }
        tracker = FindFirstObjectByType<PositionTracker>();
        if (!GetComponent<OutOfBounds>()) gameObject.AddComponent<OutOfBounds>().manager = this;   // FIX-OOB: off-track auto-reset, every car
        if (car) car.InputEnabled = false;
        int n = checkpoints.Length;
        SectorGates = n >= 3 ? new[] { Mathf.RoundToInt(n / 3f), Mathf.RoundToInt(2f * n / 3f) } : new int[0];
        var rec = Record;
        BestLap = rec.bestLap; BestRace = rec.bestRace; Medal = rec.medal;
        recordAtStart = rec.bestLap;
        CreditsBefore = RaceRecords.Credits;
        _ = LoadCloudBest();
        HighlightNext();
        Set(RaceState.Ready);
    }

    // Signed out: SyncFromCloud returns false (PlayerSave only warns); records stay local.
    async Task LoadCloudBest()
    {
        if (!await RaceRecords.SyncFromCloud() || this == null) return;
        var rec = Record;
        if (rec.bestLap > 0 && (BestLap <= 0 || rec.bestLap < BestLap)) BestLap = rec.bestLap;
        if (rec.bestRace > 0 && (BestRace <= 0 || rec.bestRace < BestRace)) BestRace = rec.bestRace;
        if (State == RaceState.Ready) CreditsBefore = RaceRecords.Credits;
    }

    /// <summary>Time Trial: ends the session now (Esc → ENTER on the pause panel) and shows the results.</summary>
    public void EndSession()
    {
        if (!TimeTrial || State != RaceState.Running) return;
        if (Paused) { Paused = false; Time.timeScale = 1f; }
        FinishPlayer();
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

    /// <summary>Scene in Build Settings that QUIT TO MENU loads (index 0 once T11's MainMenu exists).</summary>
    public const string MenuScene = "MainMenu";
    public static bool MenuAvailable => SceneUtility.GetBuildIndexByScenePath(MenuScene) >= 0;

    public void QuitToMenu()
    {
        Paused = false;
        Time.timeScale = 1f;
        if (MenuAvailable) SceneManager.LoadScene(MenuScene);
    }

    // ---- pause menu (GAME_DESIGN_PLAN §7.4): RESUME · RESTART · QUIT TO MENU (Time Trial adds END SESSION first) ----
    public enum PauseItem { EndSession, Resume, Restart, QuitToMenu }
    public PauseItem[] PauseItems => TimeTrial && State == RaceState.Running
        ? new[] { PauseItem.EndSession, PauseItem.Resume, PauseItem.Restart, PauseItem.QuitToMenu }
        : new[] { PauseItem.Resume, PauseItem.Restart, PauseItem.QuitToMenu };
    public int PauseIndex { get; private set; }
    public event Action PauseSelectionChanged;

    public void PauseMove(int delta)
    {
        int n = PauseItems.Length;
        PauseIndex = ((PauseIndex + delta) % n + n) % n;
        PauseSelectionChanged?.Invoke();
    }

    public void PauseActivate(PauseItem item)
    {
        switch (item)
        {
            case PauseItem.EndSession: EndSession(); break;
            case PauseItem.Resume: if (Paused) TogglePause(); break;
            case PauseItem.Restart: Restart(); break;
            case PauseItem.QuitToMenu: QuitToMenu(); break;
        }
    }

    public void TogglePause()
    {
        if (State != RaceState.Running && State != RaceState.Countdown) return;
        Paused = !Paused;
        PauseIndex = 0;
        Time.timeScale = Paused ? 0f : 1f;
        StateChanged?.Invoke(State);
    }

    void Update()
    {
        // D6: SunscarInput actions. Pad Start pauses while racing and restarts once finished (as before).
        SunscarInput.Ensure();
        bool over = State == RaceState.Finished;
        bool startPressed = SunscarInput.Submit.WasPressedThisFrame();                       // Enter / Space / pad A
        bool padStart = SunscarInput.PressedByGamepad(SunscarInput.Pause);
        bool restartPressed = SunscarInput.Restart.WasPressedThisFrame() || (padStart && over);   // R
        bool pausePressed = SunscarInput.Pause.WasPressedThisFrame() && !(padStart && over);      // Esc / pad Start
        bool resetCar = SunscarInput.Reset.WasPressedThisFrame();                             // F / pad Y

        bool quitPressed = SunscarInput.Quit.WasPressedThisFrame() && (Paused || over);       // Q
        if (quitPressed && MenuAvailable) { QuitToMenu(); return; }
        if (Paused)
        {
            if (SunscarInput.Up.WasPressedThisFrame() || SunscarInput.UpAlt.WasPressedThisFrame()) PauseMove(-1);
            if (SunscarInput.Down.WasPressedThisFrame() || SunscarInput.DownAlt.WasPressedThisFrame()) PauseMove(1);
        }
        if (State == RaceState.Ready && startPressed) StartRace();
        else if (over && startPressed && !restartPressed && ResultsSkip != null && ResultsSkip()) { }   // F1: 1st Enter ends the reveal
        else if (over && (restartPressed || startPressed)) Restart();
        else if (restartPressed && Paused) Restart();
        else if (startPressed && Paused) { PauseActivate(PauseItems[Mathf.Clamp(PauseIndex, 0, PauseItems.Length - 1)]); return; }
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
            if (player)
            {
                int s = Array.IndexOf(SectorGates, cp.index);
                if (s >= 0 && TimeTrial) Split(s + 1, Clock - r.Laps.LapStartTime);
                CheckpointPassed?.Invoke(cp.index); HighlightNext();
            }
            return;
        }
        int lapNo = r.Laps.CompletedLaps;
        float lapTime = r.Laps.LastLapTime;
        RacerLap?.Invoke(r, lapNo, lapTime);
        if (player)
        {
            if (TimeTrial) { Split(RaceRecords.Sectors, lapTime); RecordTimeTrialLap(lapTime); }
            else RecordRaceLap(lapTime);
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
        RaceTime = PlayerLaps.Finished ? PlayerLaps.FinishTime : Clock;
        if (TimeTrial)
        {
            Result = Medal > 0 ? PlayerResult.Won : PlayerResult.Lost;
            NewBest = PersonalBests > 0;
            if (PlayerLaps.Finished && !Unlimited)
            {
                var rec = RaceRecords.GetOrAdd(TrackId, ModeId, GameSession.CarId);
                if (rec.bestRace <= 0f || RaceTime < rec.bestRace) rec.bestRace = BestRace = RaceTime;
            }
            RaceRecords.Save();
        }
        else
        {
            Result = PlayerRacer.FinishPosition <= podiumPlaces ? PlayerResult.Won : PlayerResult.Lost;
            NewBest = BestRace <= 0f || RaceTime < BestRace;
            if (NewBest) BestRace = RaceTime;
            SaveRace();
        }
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

    // ---- records + credits ----
    static readonly int[] PlaceCredits = { 5000, 3500, 2500, 1500, 1000, 500 };
    static readonly int[] MedalCredits = { 0, 500, 1000, 2000 };
    bool raceLapRecord;
    float recordAtStart;

    /// <summary>Place award before the difficulty multiplier (P1 5,000 · P2 3,500 · P3 2,500 · …).</summary>
    public static int PlaceBase(int place) => PlaceCredits[Mathf.Clamp(place, 1, PlaceCredits.Length) - 1];
    public static float DifficultyMult(Difficulty d) => d == Difficulty.Easy ? 0.75f : d == Difficulty.Hard ? 1.5f : 1f;
    /// <summary>Credits a Circuit Race pays for finishing in <paramref name="place"/> at difficulty <paramref name="d"/>
    /// (the pre-race event card's PODIUM PAYS line and SaveRace use the same numbers).</summary>
    public static int PodiumPayout(Difficulty d, int place) => Mathf.RoundToInt(PlaceBase(place) * DifficultyMult(d));
    /// <summary>Time Trial: credits for first reaching medal 1 bronze · 2 silver · 3 gold.</summary>
    public static int MedalPayout(int medal) => MedalCredits[Mathf.Clamp(medal, 0, MedalCredits.Length - 1)];

    void Earn(int amount, string why)
    {
        if (amount <= 0) return;
        CreditItems.Add((why, amount));
        CreditsEarned += amount;
        RaceRecords.AddCredits(amount);
        CreditsNote += (CreditsNote.Length > 0 ? "  ·  " : "") + $"{why} +{amount:N0}";
    }

    // Sector split vs the PB lap (Time Trial). Sector times feed the best-ever sector record.
    void Split(int sector, float t)
    {
        int i = sector - 1;
        if (i < 0 || i >= RaceRecords.Sectors) return;
        lapSplits[i] = t;
        float secT = t - (i > 0 ? lapSplits[i - 1] : 0f);
        var rec = RaceRecords.GetOrAdd(TrackId, ModeId, GameSession.CarId);
        float pb = rec.bestSplits[i];
        float delta = pb > 0f ? t - pb : float.NaN;
        bool bestSector = rec.bestSectors[i] > 0f && secT < rec.bestSectors[i];
        if (!LapRewound && (rec.bestSectors[i] <= 0f || secT < rec.bestSectors[i])) rec.bestSectors[i] = secT;
        int kind = bestSector ? 2 : (!float.IsNaN(delta) && delta < 0f) ? 1 : 0;
        LastSplitText = float.IsNaN(delta) ? $"S{sector}  {FormatTime(t)}" : $"S{sector}  {(delta < 0f ? "-" : "+")}{Mathf.Abs(delta):0.00}";
        SplitPassed?.Invoke(sector, t, delta, kind);
    }

    void RecordTimeTrialLap(float lapTime)
    {
        if (LapRewound) { LapRewound = false; for (int k = 0; k < lapSplits.Length; k++) lapSplits[k] = 0f; return; }   // D5: a rewound lap never counts
        var rec = RaceRecords.GetOrAdd(TrackId, ModeId, GameSession.CarId);
        if (rec.bestLap <= 0f || lapTime < rec.bestLap)
        {
            rec.bestLap = lapTime;
            rec.bestSplits = (float[])lapSplits.Clone();
            PersonalBests++;
            Earn(250, "personal best");
        }
        int medal = RaceRecords.MedalFor(TrackId, rec.bestLap);
        for (int m = rec.medal + 1; m <= medal; m++) Earn(MedalCredits[m], RaceRecords.MedalName(m).ToLowerInvariant() + " medal");
        if (medal > rec.medal) { rec.medal = medal; NewMedal = true; }
        Medal = rec.medal;
        BestLap = rec.bestLap;
        for (int k = 0; k < lapSplits.Length; k++) lapSplits[k] = 0f;
        RaceRecords.Save();
    }

    void RecordRaceLap(float lapTime)
    {
        var rec = RaceRecords.GetOrAdd(TrackId, ModeId, GameSession.CarId);
        if (rec.bestLap <= 0f || lapTime < rec.bestLap)
        {
            rec.bestLap = lapTime;
        }
        // Lap record bonus only for beating the record held before this race (a first-ever race sets, not beats, it).
        if (recordAtStart > 0f && lapTime < recordAtStart) raceLapRecord = true;
        BestLap = rec.bestLap;
    }

    void SaveRace()
    {
        var rec = RaceRecords.GetOrAdd(TrackId, ModeId, GameSession.CarId);
        if (BestRace > 0f && (rec.bestRace <= 0f || BestRace < rec.bestRace)) rec.bestRace = BestRace;
        int p = Mathf.Clamp(PlayerRacer.FinishPosition, 1, PlaceCredits.Length);
        Earn(PodiumPayout(Difficulty, p), $"P{p}");
        float fastest = float.MaxValue;
        foreach (var r in racers) if (r && r.Laps.BestLap > 0f) fastest = Mathf.Min(fastest, r.Laps.BestLap);
        if (PlayerLaps.BestLap > 0f && PlayerLaps.BestLap <= fastest) Earn(500, "fastest lap");
        if (raceLapRecord) Earn(1000, "lap record");
        RaceRecords.Save();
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

    // ---- D5 rewind (RewindSystem) ----
    /// <summary>Set by RewindSystem when the player rewinds during the current lap: that Time Trial lap is not a record.</summary>
    public bool LapRewound { get; set; }

    public struct RewindState { public float clock, raceTime, stuck, split0, split1, split2; }

    public RewindState CaptureRewind() => new RewindState
    {
        clock = Clock, raceTime = RaceTime, stuck = StuckSeconds,
        split0 = lapSplits.Length > 0 ? lapSplits[0] : 0f, split1 = lapSplits.Length > 1 ? lapSplits[1] : 0f, split2 = lapSplits.Length > 2 ? lapSplits[2] : 0f,
    };

    public void RestoreRewind(in RewindState s)
    {
        Clock = s.clock; RaceTime = s.raceTime; StuckSeconds = s.stuck;
        if (lapSplits.Length > 0) lapSplits[0] = s.split0;
        if (lapSplits.Length > 1) lapSplits[1] = s.split1;
        if (lapSplits.Length > 2) lapSplits[2] = s.split2;
        HighlightNext();
        NotifyPositions();
    }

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
