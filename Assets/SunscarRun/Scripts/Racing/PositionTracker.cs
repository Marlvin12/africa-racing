using System;
using System.Collections.Generic;
using UnityEngine;

// Race standings for every car, player and AI alike (TECH_PLAN §2). Each car's distance along the
// TrackPath centreline, d = wrap(s − s_start), is unwrapped against its own LapTracker: the expected
// window is [cpS[next−1], cpS[next]] and d + kL (k ∈ {−1,0,1}) nearest that window wins, so cars on the
// grid behind the line read slightly negative, not 0.99 lap. progress = completedLaps·L + d, capped at
// the end of the window (skipping gates gains nothing). Order: finished cars by finish order, then
// everyone else by progress.
public class PositionTracker : MonoBehaviour
{
    public TrackPath path;
    public RaceManager manager;

    public class Entry
    {
        public Racer racer;
        public CarController car;
        public int hint = -1;
        public float progress;      // metres since the start line (negative on the grid)
        public int position;
        public float Score;
    }

    readonly List<Entry> entries = new List<Entry>();
    readonly Dictionary<CarController, Entry> byCar = new Dictionary<CarController, Entry>();
    readonly List<Entry> order = new List<Entry>();
    float[] cpS;     // checkpoint distances from the start line, cpS[0] = 0
    float sStart, L;

    public int CarCount => entries.Count;
    public float Length => L;
    public event Action<int> PlayerPositionChanged;   // new 1-based position
    public CarController Player => manager ? manager.car : null;
    public int PlayerPosition => Position(Player);

    void Start()
    {
        if (!path) path = FindFirstObjectByType<TrackPath>();
        if (!manager) manager = FindFirstObjectByType<RaceManager>();
        if (!path || !manager || path.Count < 3)
        {
            Debug.LogWarning("PositionTracker: needs a TrackPath and a RaceManager; standings disabled.", this);
            enabled = false;
            return;
        }
        L = path.Length;
        var cps = manager.checkpoints;
        sStart = path.Project(cps[0].transform.position);
        cpS = new float[cps.Length];
        for (int i = 0; i < cps.Length; i++) cpS[i] = i == 0 ? 0f : path.Wrap(path.Project(cps[i].transform.position) - sStart);
        foreach (var r in manager.Racers)
        {
            var c = r ? r.GetComponent<CarController>() : null;
            if (!c || byCar.ContainsKey(c)) continue;
            var e = new Entry { racer = r, car = c };
            entries.Add(e); byCar[c] = e; order.Add(e);
        }
        Sample();
        Rank(true);
    }

    void Update()
    {
        if (entries.Count == 0) return;
        Sample();
        Rank(false);
    }

    void Sample()
    {
        foreach (var e in entries)
        {
            if (!e.car || e.racer.Finished) continue;   // a finished car's standing is frozen
            e.progress = Unwrap(e);
            e.racer.Progress = e.progress;
        }
    }

    float Unwrap(Entry e)
    {
        var lt = e.racer.Laps;
        int n = cpS.Length, next = lt.NextCheckpoint;
        float lo = next == 0 ? cpS[n - 1] : cpS[next - 1];
        float hi = next == 0 ? L : cpS[next];
        float d = path.Wrap(path.Project(e.car.transform.position, ref e.hint) - sStart);
        float best = d, bestGap = float.MaxValue;
        for (int k = -1; k <= 1; k++)
        {
            float c = d + k * L;
            float gap = c < lo ? lo - c : c > hi ? c - hi : 0f;
            if (gap < bestGap) { bestGap = gap; best = c; }
        }
        // Cap at the gate it has not passed yet (+ a little for trigger depth).
        best = Mathf.Min(best, hi + 2f);
        return lt.CompletedLaps * L + best;
    }

    void Rank(bool force)
    {
        var pc = Player;
        int before = pc && byCar.TryGetValue(pc, out var pe) ? pe.position : 0;
        foreach (var e in order)
            e.Score = e.racer.Finished ? 1e7f - e.racer.FinishPosition : e.progress;
        order.Sort((a, b) => b.Score.CompareTo(a.Score));
        bool changed = force;
        for (int i = 0; i < order.Count; i++)
        {
            if (order[i].position != i + 1) changed = true;
            order[i].position = i + 1;
            order[i].racer.Position = i + 1;
        }
        if (changed) manager.NotifyPositions();
        if (pc && byCar.TryGetValue(pc, out pe) && (force || pe.position != before))
            PlayerPositionChanged?.Invoke(pe.position);
    }

    public int Position(CarController c) => c && byCar.TryGetValue(c, out var e) ? e.position : 0;
    public int LapsCompleted(CarController c) => c && byCar.TryGetValue(c, out var e) ? e.racer.Laps.CompletedLaps : 0;
    public float Distance(CarController c) => c && byCar.TryGetValue(c, out var e) ? e.progress : 0f;
    public bool Finished(CarController c) => c && byCar.TryGetValue(c, out var e) && e.racer.Finished;
    public Entry Get(CarController c) => c && byCar.TryGetValue(c, out var e) ? e : null;
    public IReadOnlyList<Entry> Standings => order;
}
