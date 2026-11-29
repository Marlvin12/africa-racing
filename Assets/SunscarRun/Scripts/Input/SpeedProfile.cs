// D6: the player's reference speed along the RacingLine, built the way AIDriver plans its corners
// (corner limit v_c = sqrt(g·μ/κ) from RacingLine.MaxSpeedAt, then a braking envelope v² = v_next² + 2·a·ds run
// backwards twice round the loop). Built once per (line, grip, decel); shared by BrakingLine and DriverInput's
// braking assist. No allocation after Build.
using System.Collections.Generic;
using UnityEngine;

public sealed class SpeedProfile
{
    public readonly RacingLine line;
    public readonly float gripG, decel, topSpeed;
    float[] corner;     // v_c at each line point (m/s)
    float[] envelope;   // braking envelope at each point (m/s)

    static readonly List<SpeedProfile> cache = new List<SpeedProfile>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => cache.Clear();

    /// <summary>Cached by line instance and parameters (a destroyed line's entry is dropped).</summary>
    public static SpeedProfile Get(RacingLine line, float gripG, float decel, float topSpeed)
    {
        if (!line || line.Count < 3) return null;
        for (int i = cache.Count - 1; i >= 0; i--)
        {
            var p = cache[i];
            if (!p.line) { cache.RemoveAt(i); continue; }
            if (p.line == line && Mathf.Approximately(p.gripG, gripG) && Mathf.Approximately(p.decel, decel) && Mathf.Approximately(p.topSpeed, topSpeed)) return p;
        }
        var made = new SpeedProfile(line, gripG, decel, topSpeed);
        cache.Add(made);
        return made;
    }

    /// <summary>The player's profile: grip from the car's VehicleConfig.aiGripG × gripScale, braking decel in m/s².</summary>
    public static SpeedProfile ForCar(RacingLine line, CarController car, float gripScale, float decel)
    {
        if (!car) return null;
        float g = car.config && car.config.aiGripG > 0.1f ? car.config.aiGripG : 1.2f;
        return Get(line, g * gripScale, decel, car.topSpeed);
    }

    SpeedProfile(RacingLine line, float gripG, float decel, float topSpeed)
    {
        this.line = line; this.gripG = gripG; this.decel = decel; this.topSpeed = topSpeed;
        Build();
    }

    void Build()
    {
        int n = line.Count;
        corner = new float[n];
        envelope = new float[n];
        for (int i = 0; i < n; i++)
        {
            corner[i] = line.MaxSpeedAt(line.DistanceAtIndex(i), gripG, topSpeed);
            envelope[i] = corner[i];
        }
        float L = line.Length;
        for (int k = 2 * n - 1; k >= 0; k--)
        {
            int i = k % n, j = (i + 1) % n;
            float ds = (j == 0 ? L : line.DistanceAtIndex(j)) - line.DistanceAtIndex(i);
            float v = Mathf.Sqrt(envelope[j] * envelope[j] + 2f * decel * Mathf.Max(0f, ds));
            if (v < envelope[i]) envelope[i] = v;
        }
    }

    float Sample(float[] a, float d)
    {
        d = line.Wrap(d);
        int i = line.IndexAt(d), n = line.Count, j = (i + 1) % n;
        float d0 = line.DistanceAtIndex(i), d1 = j == 0 ? line.Length : line.DistanceAtIndex(j);
        float t = d1 - d0 > 1e-4f ? (d - d0) / (d1 - d0) : 0f;
        return Mathf.Lerp(a[i], a[j], t);
    }

    /// <summary>Corner limit (m/s) at distance d along the line.</summary>
    public float CornerSpeedAt(float d) => Sample(corner, d);

    /// <summary>Highest speed at d from which every corner ahead is still made braking at `decel`.</summary>
    public float TargetAt(float d) => Sample(envelope, d);

    /// <summary>Deceleration (m/s², ≥ 0) needed from location x = from + ahead, arriving there at speed v, to make every
    /// corner in the next `lookPast` metres. 0 when v is below every corner limit there.</summary>
    public float RequiredDecel(float from, float ahead, float v, float lookPast, float step = 4f)
    {
        float x = from + ahead, need = 0f, v2 = v * v;
        for (float y = step; y <= lookPast; y += step)
        {
            float vc = CornerSpeedAt(x + y);
            float a = (v2 - vc * vc) / (2f * y);
            if (a > need) need = a;
        }
        // the point itself
        float v0 = CornerSpeedAt(x);
        if (v > v0) need = Mathf.Max(need, (v2 - v0 * v0) / (2f * step));
        return need;
    }
}
