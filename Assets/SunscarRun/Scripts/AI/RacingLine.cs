using UnityEngine;

// A closed loop of points the AI follows and the standings measure progress along.
// Backed by the scene's TrackPath (the centreline BuildScene serializes); an apex-cutting line can replace it later.
// Distances are metres along the loop, measured from points[0] (the start/finish line).
public class RacingLine : MonoBehaviour
{
    [Tooltip("Centreline this line is built from; when set, points are taken from it in Init")]
    public TrackPath source;
    public Vector3[] points = new Vector3[0];
    [Tooltip("Half the drivable width either side of the line (road + curbs), metres")]
    public float halfWidth = 9.4f;
    [Tooltip("Optional per-point drivable half width (variable-width tracks); empty = halfWidth everywhere")]
    public float[] halfWidths = new float[0];

    float[] dist;        // cumulative distance at each point
    float[] curvature;   // 1/radius at each point (smoothed)
    public float Length { get; private set; }
    public int Count => points.Length;
    /// <summary>Corner apexes (distance along the line), in order: curvature peaks tighter than R 150 m, ≥ 60 m apart.</summary>
    public float[] Corners { get; private set; } = new float[0];

    void Awake() => Init();
    void OnValidate() { dist = null; }

    public void Init()
    {
        if (source && source.points != null && source.points.Length >= 3) points = source.points;
        int n = points.Length;
        if (n < 3) { dist = new float[n]; curvature = new float[n]; Length = 0f; return; }
        dist = new float[n];
        float acc = 0f;
        for (int i = 0; i < n; i++)
        {
            dist[i] = acc;
            acc += Vector3.Distance(points[i], points[(i + 1) % n]);
        }
        Length = acc;

        // Menger curvature over a ~6 m chord, then a small box smooth.
        const int k = 3;
        var raw = new float[n];
        for (int i = 0; i < n; i++)
        {
            Vector3 a = points[(i - k + n) % n], b = points[i], c = points[(i + k) % n];
            a.y = b.y = c.y = 0f;
            float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c), ca = Vector3.Distance(c, a);
            float area2 = Mathf.Abs(Vector3.Cross(b - a, c - a).y); // twice the triangle area
            raw[i] = ab * bc * ca > 1e-4f ? 2f * area2 / (ab * bc * ca) : 0f;
        }
        curvature = new float[n];
        for (int i = 0; i < n; i++)
        {
            float s = 0f;
            for (int j = -2; j <= 2; j++) s += raw[(i + j + n) % n];
            curvature[i] = s / 5f;
        }
        FindCorners();
    }

    void FindCorners()
    {
        int n = Count;
        var apex = new System.Collections.Generic.List<int>();
        for (int i = 0; i < n; i++)
        {
            float k = curvature[i];
            if (k < 1f / 150f) continue;
            bool peak = true;
            for (int j = -10; j <= 10 && peak; j++) if (j != 0 && curvature[(i + j + n) % n] > k) peak = false;
            if (!peak) continue;
            if (apex.Count > 0 && dist[i] - dist[apex[apex.Count - 1]] < 60f)
            {
                if (k > curvature[apex[apex.Count - 1]]) apex[apex.Count - 1] = i;
                continue;
            }
            apex.Add(i);
        }
        if (apex.Count > 1 && Length - dist[apex[apex.Count - 1]] + dist[apex[0]] < 60f) apex.RemoveAt(apex.Count - 1);
        Corners = new float[apex.Count];
        for (int i = 0; i < apex.Count; i++) Corners[i] = dist[apex[i]];
    }

    void Ensure() { if (dist == null || dist.Length != points.Length) Init(); }

    public float Wrap(float d)
    {
        Ensure();
        if (Length <= 0f) return 0f;
        d %= Length;
        return d < 0f ? d + Length : d;
    }

    // Index of the point at or just before distance d.
    public int IndexAt(float d)
    {
        Ensure();
        d = Wrap(d);
        int lo = 0, hi = dist.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (dist[mid] <= d) lo = mid; else hi = mid - 1;
        }
        return lo;
    }

    public float DistanceAtIndex(int i) { Ensure(); return dist[((i % Count) + Count) % Count]; }

    public Vector3 PointAtDistance(float d)
    {
        d = Wrap(d);
        int i = IndexAt(d), j = (i + 1) % Count;
        float seg = (j == 0 ? Length : dist[j]) - dist[i];
        float t = seg > 1e-4f ? (d - dist[i]) / seg : 0f;
        return Vector3.Lerp(points[i], points[j], t);
    }

    public Vector3 TangentAt(float d)
    {
        int i = IndexAt(d);
        Vector3 t = points[(i + 1) % Count] - points[(i - 1 + Count) % Count];
        t.y = 0f;
        return t.normalized;
    }

    public Vector3 RightAt(float d) => Vector3.Cross(Vector3.up, TangentAt(d)).normalized;

    public float HalfWidthAt(float d)
    {
        if (halfWidths == null || halfWidths.Length != Count || Count < 3) return halfWidth;
        d = Wrap(d);
        int i = IndexAt(d), j = (i + 1) % Count;
        float seg = (j == 0 ? Length : dist[j]) - dist[i];
        float t = seg > 1e-4f ? (d - dist[i]) / seg : 0f;
        return Mathf.Lerp(halfWidths[i], halfWidths[j], t);
    }

    public float CurvatureAt(float d)
    {
        d = Wrap(d);
        int i = IndexAt(d), j = (i + 1) % Count;
        float seg = (j == 0 ? Length : dist[j]) - dist[i];
        float t = seg > 1e-4f ? (d - dist[i]) / seg : 0f;
        return Mathf.Lerp(curvature[i], curvature[j], t);
    }

    // Fastest steady speed through the line at d for a given lateral grip: v = sqrt(g·a / κ).
    public float MaxSpeedAt(float d, float lateralG, float topSpeed)
    {
        float k = CurvatureAt(d);
        if (k < 1e-5f) return topSpeed;
        return Mathf.Min(topSpeed, Mathf.Sqrt(lateralG * 9.81f / k));
    }

    // Closest point index. hint >= 0 searches only a window around it (cheap, and never
    // jumps to a different part of the circuit that happens to pass nearby).
    public int ClosestIndex(Vector3 pos, int hint = -1, int window = 40)
    {
        Ensure();
        int n = Count, best = 0;
        float bestD = float.MaxValue;
        if (hint < 0 || hint >= n)
        {
            for (int i = 0; i < n; i++)
            {
                float d = Flat(points[i] - pos).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }
        for (int o = -window; o <= window; o++)
        {
            int i = ((hint + o) % n + n) % n;
            float d = Flat(points[i] - pos).sqrMagnitude;
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    // Distance along the line of the projection of pos, in [0, Length). Updates hint.
    public float Progress(Vector3 pos, ref int hint)
    {
        int i = ClosestIndex(pos, hint);
        // If the windowed search ran to its edge the car moved far (teleport): search everywhere.
        if (hint >= 0 && Flat(points[i] - pos).sqrMagnitude > 60f * 60f) i = ClosestIndex(pos);
        hint = i;
        int n = Count;
        // Project onto whichever adjacent segment the point falls on.
        int a = i, b = (i + 1) % n;
        Vector3 ab = Flat(points[b] - points[a]);
        float t = Vector3.Dot(Flat(pos - points[a]), ab) / Mathf.Max(1e-4f, ab.sqrMagnitude);
        if (t < 0f)
        {
            a = (i - 1 + n) % n; b = i;
            ab = Flat(points[b] - points[a]);
            t = Vector3.Dot(Flat(pos - points[a]), ab) / Mathf.Max(1e-4f, ab.sqrMagnitude);
        }
        t = Mathf.Clamp01(t);
        return Wrap(dist[a] + t * ab.magnitude);
    }

    public float Progress(Vector3 pos) { int h = -1; return Progress(pos, ref h); }

    // Signed lateral distance from the line (positive = right of travel).
    public float LateralOffset(Vector3 pos, float progress)
    {
        return Vector3.Dot(Flat(pos - PointAtDistance(progress)), RightAt(progress));
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    void OnDrawGizmosSelected()
    {
        if (points == null || points.Length < 2) return;
        Gizmos.color = Palette.Accent;
        for (int i = 0; i < points.Length; i++)
            Gizmos.DrawLine(points[i] + Vector3.up * 0.3f, points[(i + 1) % points.Length] + Vector3.up * 0.3f);
    }
}
