// WildlifeDirector — one per track scene (WL1, docs/WILDLIFE_PLAN.md §5). Owns the performance budget.
//   * keeps the list of WildlifeAgents and BirdFlights, the car list (Racer) and the camera
//   * every `tick` seconds: distance to the camera per agent → LOD level, and the nearest `maxAnimated` agents inside
//     their animation distance are allowed to animate; everything else is frozen (pose kept, no skinning update)
//   * answers "nearest car to this point" for the groups (one scan per tick, shared by everybody)
// Nothing here allocates after Start. Counters are public for Verify (WildlifeDirector.Instance.Animated ...).
using System.Collections.Generic;
using UnityEngine;

public class WildlifeDirector : MonoBehaviour
{
    public static WildlifeDirector Instance { get; private set; }

    [Tooltip("Hard cap on skinned animals that animate at the same time (budget: 30)")] public int maxAnimated = 30;
    [Tooltip("Seconds between budget passes")] public float tick = 0.25f;
    [Tooltip("Global multiplier on every LOD / animation distance (quality setting hook: 0.6 low … 1 high)")] public float distanceScale = 1f;
    [Tooltip("Optional: the track centreline, used as a last guard so a fleeing animal can never reach the road")] public TrackPath track;
    [Tooltip("Metres beyond TrackPath.wallOffset that stay animal-free")] public float trackMargin = 10f;

    // ---- read-only counters (Verify / perf capture) ----
    public int Registered => agents.Count;
    public int Animated { get; private set; }
    public int Lod0 { get; private set; }
    public int Lod1 { get; private set; }
    public int Far { get; private set; }
    public int Hidden { get; private set; }
    public int Birds => birds.Count;

    readonly List<WildlifeAgent> agents = new List<WildlifeAgent>(64);
    readonly List<BirdFlight> birds = new List<BirdFlight>(64);
    readonly List<Transform> cars = new List<Transform>(16);
    WildlifeAgent[] order = new WildlifeAgent[64];
    float[] dist = new float[64];
    Camera cam;
    float nextTick, nextCars;

    bool autoCreated;

    // An agent or bird enabled before the scene's own director woke up made a temporary one (Ensure): adopt its
    // members and drop it, so one director holds the whole budget (WL1 fix: 2 of 17 Savanna animals were orphaned).
    void Awake()
    {
        var prev = Instance;
        Instance = this;
        if (!prev || prev == this) return;
        foreach (var a in prev.agents) Register(a);
        foreach (var b in prev.birds) Register(b);
        if (prev.autoCreated) Destroy(prev.gameObject);
    }
    void OnDestroy() { if (Instance == this) Instance = null; }

    public static WildlifeDirector Ensure()
    {
        if (Instance) return Instance;
        var go = new GameObject("Wildlife Director");
        var d = go.AddComponent<WildlifeDirector>();
        d.autoCreated = Application.isPlaying;
        return d;
    }

    public void Register(WildlifeAgent a) { if (a && !agents.Contains(a)) agents.Add(a); }
    public void Unregister(WildlifeAgent a) { agents.Remove(a); }
    public void Register(BirdFlight b) { if (b && !birds.Contains(b)) birds.Add(b); }
    public void Unregister(BirdFlight b) { birds.Remove(b); }

    public Vector3 CameraPosition => cam ? cam.transform.position : Vector3.zero;
    public bool HasCamera => cam;

    /// <summary>Squared horizontal distance from p to the nearest car; float.MaxValue when there is none.</summary>
    public float NearestCarSqr(Vector3 p, out Vector3 carPos)
    {
        float best = float.MaxValue; carPos = p;
        for (int i = 0; i < cars.Count; i++)
        {
            var t = cars[i];
            if (!t) continue;
            Vector3 d = t.position - p; d.y = 0f;
            float s = d.sqrMagnitude;
            if (s < best) { best = s; carPos = t.position; }
        }
        return best;
    }

    /// <summary>True when p is clear of the road, its run-off and the barrier (plus the margin).</summary>
    public bool OffTrack(Vector3 p)
    {
        if (!track || track.Count < 3) return true;
        float keep = track.wallOffset + trackMargin;
        return HorizontalDistanceToTrack(track, p) >= keep;
    }

    /// <summary>Brute-force horizontal distance from p to the centreline polyline (build-time checks and the flee guard).</summary>
    public static float HorizontalDistanceToTrack(TrackPath path, Vector3 p)
    {
        var pts = path.points; int n = pts.Length; float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            Vector3 a = pts[i], b = pts[(i + 1) % n];
            float abx = b.x - a.x, abz = b.z - a.z, apx = p.x - a.x, apz = p.z - a.z;
            float len = abx * abx + abz * abz;
            float t = len > 1e-6f ? Mathf.Clamp01((apx * abx + apz * abz) / len) : 0f;
            float dx = apx - abx * t, dz = apz - abz * t;
            float d = dx * dx + dz * dz;
            if (d < best) best = d;
        }
        return Mathf.Sqrt(best);
    }

    void RefreshCars()
    {
        cars.Clear();
        var rs = FindObjectsByType<Racer>(FindObjectsSortMode.None);
        for (int i = 0; i < rs.Length; i++) if (rs[i]) cars.Add(rs[i].transform);
    }

    void Update()
    {
        float now = Time.unscaledTime;
        if (now >= nextCars) { nextCars = now + 2f; RefreshCars(); }
        if (!cam || !cam.isActiveAndEnabled) cam = Camera.main;
        if (now < nextTick) return;
        nextTick = now + tick;
        if (!cam) return;

        int n = agents.Count;
        if (order.Length < n) { order = new WildlifeAgent[n * 2]; dist = new float[n * 2]; }
        Vector3 c = cam.transform.position;
        int m = 0;
        for (int i = 0; i < n; i++)
        {
            var a = agents[i];
            if (!a) continue;
            order[m] = a; dist[m] = (a.transform.position - c).magnitude; m++;
        }
        // insertion sort by distance: the list is small (≤ 64) and nearly sorted from the last pass
        for (int i = 1; i < m; i++)
        {
            var a = order[i]; float d = dist[i]; int j = i - 1;
            while (j >= 0 && dist[j] > d) { order[j + 1] = order[j]; dist[j + 1] = dist[j]; j--; }
            order[j + 1] = a; dist[j + 1] = d;
        }
        int animated = 0, l0 = 0, l1 = 0, far = 0, hidden = 0;
        float k = Mathf.Max(0.1f, distanceScale);
        for (int i = 0; i < m; i++)
        {
            var a = order[i];
            bool allow = animated < maxAnimated;
            int level = a.ApplyBudget(dist[i] / k, allow, out bool animating);
            if (animating) animated++;
            if (level == 0) l0++; else if (level == 1) l1++; else if (level == 2) far++; else hidden++;
        }
        Animated = animated; Lod0 = l0; Lod1 = l1; Far = far; Hidden = hidden;
    }
}
