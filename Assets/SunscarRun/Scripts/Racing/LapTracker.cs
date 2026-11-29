using UnityEngine;

// One per car: lap count and checkpoint order. The same rules for the player and every AI:
// only the expected next gate counts; gate 0 (start/finish) completes a lap. Cars start behind gate 0
// with gate 1 next, so rolling over the line at the start is not a lap.
public class LapTracker : MonoBehaviour
{
    public int Lap { get; private set; } = 1;                // 1-based current lap
    public int CompletedLaps { get; private set; }
    public int NextCheckpoint { get; private set; } = 1;
    public Checkpoint LastPassed { get; private set; }
    public float LapStartTime { get; private set; }
    public float LastLapTime { get; private set; }
    public float BestLap { get; private set; }
    public bool Finished { get; private set; }
    public float FinishTime { get; private set; }
    public int Resets { get; private set; }
    public int CheckpointCount { get; private set; }

    public void Begin(Checkpoint start, int checkpointCount)
    {
        Lap = 1; CompletedLaps = 0; NextCheckpoint = 1 % Mathf.Max(1, checkpointCount);
        LastPassed = start; CheckpointCount = checkpointCount;
        LapStartTime = 0f; LastLapTime = 0f; BestLap = 0f; Finished = false; FinishTime = 0f;
    }

    public enum Pass { Ignored, Checkpoint, Lap, Finish }

    // Called by RaceManager when this car enters a gate's trigger.
    public Pass TryPass(Checkpoint cp, float raceTime, int laps)
    {
        if (Finished || CheckpointCount == 0 || cp.index != NextCheckpoint) return Pass.Ignored;
        LastPassed = cp;
        NextCheckpoint = (cp.index + 1) % CheckpointCount;
        if (cp.index != 0) return Pass.Checkpoint;
        LastLapTime = raceTime - LapStartTime;
        LapStartTime = raceTime;
        if (BestLap <= 0f || LastLapTime < BestLap) BestLap = LastLapTime;
        CompletedLaps++;
        if (CompletedLaps >= laps) { Finished = true; FinishTime = raceTime; return Pass.Finish; }
        Lap++;
        return Pass.Lap;
    }

    public void NoteReset() => Resets++;

    // D5 rewind: the whole tracker (a gate passed after the snapshot is un-passed on restore).
    public struct State
    {
        public int lap, completed, next, resets, count;
        public Checkpoint last;
        public float lapStart, lastLap, best, finishTime;
        public bool finished;
    }

    public State Capture() => new State
    {
        lap = Lap, completed = CompletedLaps, next = NextCheckpoint, resets = Resets, count = CheckpointCount, last = LastPassed,
        lapStart = LapStartTime, lastLap = LastLapTime, best = BestLap, finishTime = FinishTime, finished = Finished,
    };

    public void Restore(in State s)
    {
        Lap = s.lap; CompletedLaps = s.completed; NextCheckpoint = s.next; Resets = s.resets; CheckpointCount = s.count; LastPassed = s.last;
        LapStartTime = s.lapStart; LastLapTime = s.lastLap; BestLap = s.best; FinishTime = s.finishTime; Finished = s.finished;
    }
}
