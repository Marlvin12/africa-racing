using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum RaceState { Ready, Countdown, Running, Won, Lost }

// The one owner of run state. HUD, audio, camera FX and saves subscribe to its events.
// Goal: finish all laps. Pressure: the par clock. Restart: R / gamepad Start.
public class RaceLoop : MonoBehaviour
{
    [Header("Rules (tune live)")]
    public int laps = 3;
    public float parSeconds = 180f;
    public float countdownSeconds = 3f;

    [Header("Scene refs")]
    public CarController car;
    public Checkpoint[] checkpoints;

    public RaceState State { get; private set; } = RaceState.Ready;
    public int Lap { get; private set; } = 1;             // 1-based, current lap
    public int NextCheckpoint { get; private set; } = 1;
    public float RaceTime { get; private set; }
    public float LapStartTime { get; private set; }
    public float LastLapTime { get; private set; }
    public float BestLap { get; private set; }
    public float BestRace { get; private set; }
    public bool NewBest { get; private set; }
    public bool Paused { get; private set; }
    public float CountdownLeft { get; private set; }
    public float TimeLeft => Mathf.Max(0f, parSeconds - RaceTime);
    public float StuckSeconds { get; private set; }   // how long the car has been crawling
    public float stuckHintAfter = 2f, autoResetAfter = 6f;

    public event Action<RaceState> StateChanged;
    public event Action<int> CheckpointPassed;   // checkpoint index
    public event Action<int, float> LapCompleted; // finished lap number, lap time
    public event Action<int> CountdownTick;       // 3,2,1,0(=GO)

    Checkpoint lastPassed;
    int lastTick = -1;

    [Serializable] class BestTimes { public float bestLap; public float bestRace; }
    const string PrefLap = "africa_racing.bestLap", PrefRace = "africa_racing.bestRace";

    void Start()
    {
        Time.timeScale = 1f;
        Array.Sort(checkpoints, (a, b) => a.index.CompareTo(b.index));
        foreach (var c in checkpoints) c.Bind(this);
        lastPassed = checkpoints[0];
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
        bool startPressed = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                            || (gp != null && gp.buttonSouth.wasPressedThisFrame);
        bool restartPressed = (kb != null && kb.rKey.wasPressedThisFrame) || (gp != null && gp.startButton.wasPressedThisFrame && State >= RaceState.Won);
        bool pausePressed = (kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && gp.startButton.wasPressedThisFrame && State < RaceState.Won);
        bool resetCar = (kb != null && kb.fKey.wasPressedThisFrame) || (gp != null && gp.buttonNorth.wasPressedThisFrame);

        if (State == RaceState.Ready && startPressed) StartRace();
        else if (State >= RaceState.Won && (restartPressed || startPressed)) Restart();
        else if (restartPressed && Paused) Restart();
        if (pausePressed) TogglePause();
        if (resetCar && State == RaceState.Running && !Paused) ResetCarToCheckpoint();

        if (Paused) return;

        if (State == RaceState.Countdown)
        {
            CountdownLeft -= Time.deltaTime;
            int tick = Mathf.CeilToInt(CountdownLeft);
            if (tick != lastTick && tick >= 0) { lastTick = tick; CountdownTick?.Invoke(tick); }
            if (CountdownLeft <= 0f)
            {
                RaceTime = 0f; LapStartTime = 0f;
                if (car) car.InputEnabled = true;
                Set(RaceState.Running);
            }
        }
        else if (State == RaceState.Running)
        {
            RaceTime += Time.deltaTime;
            if (RaceTime >= parSeconds) Lose();
            if (car && car.transform.position.y < -20f) ResetCarToCheckpoint();
            // Stuck against a barrier or flipped: hint first, then put the car back on track.
            bool crawling = car && ((car.SpeedKmh < 4f && Mathf.Abs(car.Throttle) > 0.1f) || car.Flipped);
            StuckSeconds = crawling ? StuckSeconds + Time.deltaTime : 0f;
            if (StuckSeconds > autoResetAfter || (car && car.Flipped && StuckSeconds > 2f)) { ResetCarToCheckpoint(); StuckSeconds = 0f; }
        }
    }

    public void OnCheckpoint(Checkpoint cp, CarController who)
    {
        if (State != RaceState.Running || who != car) return;
        if (cp.index != NextCheckpoint) return; // wrong gate or out of order: ignored
        lastPassed = cp;
        if (cp.index == 0)
        {
            LastLapTime = RaceTime - LapStartTime;
            LapStartTime = RaceTime;
            int finished = Lap;
            if (BestLap <= 0f || LastLapTime < BestLap) BestLap = LastLapTime;
            LapCompleted?.Invoke(finished, LastLapTime);
            if (finished >= laps) { Win(); return; }
            Lap++;
        }
        else CheckpointPassed?.Invoke(cp.index);
        NextCheckpoint = (cp.index + 1) % checkpoints.Length;
        HighlightNext();
    }

    public void Win()
    {
        if (State != RaceState.Running) return;
        NewBest = BestRace <= 0f || RaceTime < BestRace;
        if (NewBest) BestRace = RaceTime;
        SaveBest();
        if (car) car.InputEnabled = false;
        Set(RaceState.Won);
    }

    public void Lose()
    {
        if (State != RaceState.Running) return;
        RaceTime = parSeconds;
        SaveBest(); // a best lap set during a lost race still counts
        if (car) car.InputEnabled = false;
        Set(RaceState.Lost);
    }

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

    public void ResetCarToCheckpoint()
    {
        if (!car || !lastPassed) return;
        var t = lastPassed.respawnPoint ? lastPassed.respawnPoint : lastPassed.transform;
        car.Teleport(t.position + Vector3.up * 0.6f, t.rotation);
    }

    void HighlightNext()
    {
        foreach (var c in checkpoints) c.SetNext(c.index == NextCheckpoint);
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
