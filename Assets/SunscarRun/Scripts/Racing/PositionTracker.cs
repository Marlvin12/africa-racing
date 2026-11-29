using System;
using System.Collections.Generic;
using UnityEngine;

// Race standings for every car (player + AI). Each car's distance along the RacingLine is
// unwrapped frame to frame (so crossing the start line forward adds a lap and backing over it
// takes one away). AI laps come from that distance; the player's laps stay RaceLoop's
// (checkpoint-validated), and the player's distance is capped so it can never run ahead of them.
public class PositionTracker : MonoBehaviour
{
    public RacingLine line;
    public RaceLoop loop;
    public CarController player;
    public List<CarController> cars = new List<CarController>();

    public class Entry
    {
        public CarController car;
        public int hint = -1;
        public float progress;      // [0, Length)
        public float unwrapped;     // metres since the start line, negative on the grid
        public int lapsDone;
        public bool finished;
        public int finishOrder;
        public float finishTime;
        public int position;
        public float Score;
    }

    readonly List<Entry> entries = new List<Entry>();
    readonly Dictionary<CarController, Entry> byCar = new Dictionary<CarController, Entry>();
    readonly List<Entry> order = new List<Entry>();
    int finishedCount;

    public IReadOnlyList<CarController> Cars => cars;
    public int CarCount => entries.Count;
    public event Action<int> PlayerPositionChanged;            // new 1-based position
    public event Action<CarController, int> CarFinished;       // car, finishing position

    public int PlayerPosition => player ? Position(player) : 0;

    void Start()
    {
        if (!line) line = FindFirstObjectByType<RacingLine>();
        if (!loop) loop = FindFirstObjectByType<RaceLoop>();
        if (!player && loop) player = loop.car;
        if (!line)
        {
            Debug.LogWarning("PositionTracker: no RacingLine in the scene; standings disabled.", this);
            enabled = false;
            return;
        }
        if (cars.Count == 0) cars.AddRange(FindObjectsByType<CarController>(FindObjectsSortMode.None));
        foreach (var c in cars)
        {
            if (!c || byCar.ContainsKey(c)) continue;
            var e = new Entry { car = c };
            e.progress = line.Progress(c.transform.position, ref e.hint);
            // Cars on the grid sit behind the line: count that as negative distance.
            e.unwrapped = e.progress > line.Length * 0.5f ? e.progress - line.Length : e.progress;
            entries.Add(e); byCar[c] = e; order.Add(e);
        }
        if (loop) loop.StateChanged += OnState;
        Rank(true);
    }

    void OnDestroy() { if (loop) loop.StateChanged -= OnState; }

    void OnState(RaceState s)
    {
        if (s == RaceState.Won && player && byCar.TryGetValue(player, out var e) && !e.finished)
            Finish(e);
    }

    void Update()
    {
        if (!line || entries.Count == 0) return;
        float L = line.Length;
        bool running = loop == null || loop.State == RaceState.Running;
        foreach (var e in entries)
        {
            if (!e.car) continue;
            float p = line.Progress(e.car.transform.position, ref e.hint);
            float delta = p - e.progress;
            if (delta < -L * 0.5f) delta += L;
            else if (delta > L * 0.5f) delta -= L;
            e.progress = p;
            if (e.finished || !running) continue;   // standings freeze at the end
            e.unwrapped += delta;

            if (e.car == player && loop)
            {
                e.lapsDone = loop.State == RaceState.Won ? loop.laps : loop.Lap - 1;
                // Never let the line distance outrun the checkpoint-validated laps.
                e.unwrapped = Mathf.Min(e.unwrapped, (e.lapsDone + 1) * L - 0.5f);
            }
            else
            {
                int laps = Mathf.Max(0, Mathf.FloorToInt(e.unwrapped / L));
                if (laps > e.lapsDone) e.lapsDone = laps;   // monotonic
                if (loop && e.lapsDone >= loop.laps) Finish(e);
            }
        }
        Rank(false);
    }

    void Finish(Entry e)
    {
        e.finished = true;
        e.finishOrder = ++finishedCount;
        e.finishTime = loop ? loop.RaceTime : Time.time;
        CarFinished?.Invoke(e.car, e.finishOrder);
    }

    void Rank(bool force)
    {
        int before = player && byCar.TryGetValue(player, out var pe) ? pe.position : 0;
        foreach (var e in order)
            e.Score = e.finished ? 1e7f - e.finishOrder : e.unwrapped;
        order.Sort((a, b) => b.Score.CompareTo(a.Score));
        for (int i = 0; i < order.Count; i++) order[i].position = i + 1;
        if (player && byCar.TryGetValue(player, out pe) && (force || pe.position != before))
            PlayerPositionChanged?.Invoke(pe.position);
    }

    public int Position(CarController c) => c && byCar.TryGetValue(c, out var e) ? e.position : 0;
    public int LapsCompleted(CarController c) => c && byCar.TryGetValue(c, out var e) ? e.lapsDone : 0;
    public float Distance(CarController c) => c && byCar.TryGetValue(c, out var e) ? e.unwrapped : 0f;
    public bool Finished(CarController c) => c && byCar.TryGetValue(c, out var e) && e.finished;
    public Entry Get(CarController c) => c && byCar.TryGetValue(c, out var e) ? e : null;
    public IReadOnlyList<Entry> Standings => order;
}
