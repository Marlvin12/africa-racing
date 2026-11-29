using UnityEngine;

// The track centreline, serialized into the scene by BuildScene. Distances are metres along the loop
// from points[0] (the start/finish line). Standings measure progress here (not on the racing line),
// so they are unbiased by whatever line a driver takes.
public class TrackPath : MonoBehaviour
{
    public Vector3[] points = new Vector3[0];
    [Tooltip("Half the drivable width either side of the centreline (road + curbs), metres")]
    public float halfWidth = 9.4f;
    [Tooltip("Distance from the centreline to the barrier face, metres")]
    public float wallOffset = 16.4f;

    float[] cumDist;
    public float Length { get; private set; }
    public int Count => points.Length;

    void Awake() => Init();
    void OnValidate() { cumDist = null; }

    public void Init()
    {
        int n = points.Length;
        cumDist = new float[n];
        float acc = 0f;
        for (int i = 0; i < n; i++)
        {
            cumDist[i] = acc;
            acc += Vector3.Distance(points[i], points[(i + 1) % n]);
        }
        Length = n >= 3 ? acc : 0f;
    }

    void Ensure() { if (cumDist == null || cumDist.Length != points.Length) Init(); }

    public float Wrap(float d)
    {
        Ensure();
        if (Length <= 0f) return 0f;
        d %= Length;
        return d < 0f ? d + Length : d;
    }

    public float DistanceAtIndex(int i) { Ensure(); return cumDist[((i % Count) + Count) % Count]; }

    int IndexAt(float d)
    {
        d = Wrap(d);
        int lo = 0, hi = cumDist.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (cumDist[mid] <= d) lo = mid; else hi = mid - 1;
        }
        return lo;
    }

    public Vector3 PointAt(float d)
    {
        Ensure();
        d = Wrap(d);
        int i = IndexAt(d), j = (i + 1) % Count;
        float seg = (j == 0 ? Length : cumDist[j]) - cumDist[i];
        float t = seg > 1e-4f ? (d - cumDist[i]) / seg : 0f;
        return Vector3.Lerp(points[i], points[j], t);
    }

    public Vector3 TangentAt(float d)
    {
        Ensure();
        int i = IndexAt(d);
        Vector3 t = points[(i + 1) % Count] - points[(i - 1 + Count) % Count];
        t.y = 0f;
        return t.normalized;
    }

    public Vector3 RightAt(float d) => Vector3.Cross(Vector3.up, TangentAt(d)).normalized;

    // Distance along the centreline of pos's projection, in [0, Length). hint >= 0 searches a ±40-point
    // window around it (never jumps to a nearby part of the circuit); a far jump (teleport) searches all.
    public float Project(Vector3 pos, ref int hint)
    {
        Ensure();
        int n = Count;
        if (n < 3) return 0f;
        int i = Closest(pos, hint);
        if (hint >= 0 && Flat(points[i] - pos).sqrMagnitude > 60f * 60f) i = Closest(pos, -1);
        hint = i;
        int a = i, b = (i + 1) % n;
        Vector3 ab = Flat(points[b] - points[a]);
        float t = Vector3.Dot(Flat(pos - points[a]), ab) / Mathf.Max(1e-4f, ab.sqrMagnitude);
        if (t < 0f)
        {
            a = (i - 1 + n) % n; b = i;
            ab = Flat(points[b] - points[a]);
            t = Vector3.Dot(Flat(pos - points[a]), ab) / Mathf.Max(1e-4f, ab.sqrMagnitude);
        }
        return Wrap(cumDist[a] + Mathf.Clamp01(t) * ab.magnitude);
    }

    public float Project(Vector3 pos) { int h = -1; return Project(pos, ref h); }

    int Closest(Vector3 pos, int hint)
    {
        int n = Count, best = 0;
        float bestD = float.MaxValue;
        bool global = hint < 0 || hint >= n;
        int from = global ? 0 : -40, to = global ? n - 1 : 40;
        for (int o = from; o <= to; o++)
        {
            int i = global ? o : ((hint + o) % n + n) % n;
            float d = Flat(points[i] - pos).sqrMagnitude;
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    void OnDrawGizmosSelected()
    {
        if (points == null || points.Length < 2) return;
        Gizmos.color = Palette.CarSecondary;
        for (int i = 0; i < points.Length; i++)
            Gizmos.DrawLine(points[i] + Vector3.up * 0.2f, points[(i + 1) % points.Length] + Vector3.up * 0.2f);
    }
}
