// WildlifeGroup — a herd, pod, pride or troop (WL1, docs/WILDLIFE_PLAN.md §5). One brain for its members:
//   Stay      members idle / graze at their home spots (buffalo in the grass, lions under the tree, hippos in the bay)
//   PingPong  members walk the path to the far end, pause there (graze), walk back, pause: "elephants crossing"
//   Loop      members walk a closed path for ever (slow drift of a grazing herd)
// Each member has its own start delay and its own rest slot at each end, so a file of animals strings out and gathers
// again without anybody teleporting. Waypoint w carries a sink depth (wading) and the path gives y (river level).
//
// Cars: one scan per `scan` seconds for the whole group.
//   nearer than alertDistance → everybody stops, turns toward the car, idles ("look up"), for calmSeconds after the last car
//   nearer than fleeDistance (canFlee only) → members trot directly away, but only inside the zone circle; the zone is
//   placed off the road by the builder, and WildlifeDirector.OffTrack is checked again before every step.
// Nothing is ever placed on, or allowed to move onto, the road, the run-off or the barrier line.
using UnityEngine;

public enum WildlifePathMode { Stay = 0, PingPong = 1, Loop = 2 }

public class WildlifeGroup : MonoBehaviour
{
    [System.Serializable]
    public class Member
    {
        public WildlifeAgent agent;
        [Tooltip("Seconds this member waits before it follows the leader")] public float delay;
        [Tooltip("Metres short of the path end where it stops (its slot)")] public float slot;
        [Tooltip("Metres to the side of the path")] public float lateral;
        [Tooltip("Speed multiplier (calves hurry, bulls amble)")] public float pace = 1f;
        [System.NonSerialized] public float s;          // metres along the path
        [System.NonSerialized] public Vector3 home;     // Stay / return spot
        [System.NonSerialized] public bool arrived;
    }

    public string momentId = "";
    public WildlifePathMode mode = WildlifePathMode.Stay;
    public Member[] members = new Member[0];
    [Tooltip("World-space polyline (y = ground or water level). xyz = position")] public Vector3[] path = new Vector3[0];
    [Tooltip("Wading depth per waypoint, metres (0 on land)")] public float[] sinkAt = new float[0];
    public float speed = 1f;
    public Vector2 pauseAtEnds = new Vector2(30f, 60f);
    [Tooltip("Seconds after the race starts before the first walk (lets a moment be timed for lap 1)")] public float startDelay;
    [Tooltip("Fraction of resting members that graze instead of idling")] [Range(0f, 1f)] public float grazeShare = 0.6f;

    [Header("Cars")]
    public float alertDistance = 45f;
    public float calmSeconds = 6f;
    public bool canFlee;
    public float fleeDistance = 22f, fleeSpeed = 4.5f;
    [Tooltip("Members never leave this circle (world space)")] public Vector3 zoneCentre;
    public float zoneRadius = 30f;
    public float scan = 0.25f;

    public bool Alerted { get; private set; }
    public bool Fleeing { get; private set; }
    public int Direction { get; private set; } = 1;

    float[] cum; float length;
    float nextScan, calmUntil, phaseStart, pauseUntil;
    bool resting = true;
    uint rng = 0x51ED270Bu;

    float Rand(float a, float b) { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return a + (b - a) * ((rng & 0xFFFFFF) / 16777216f); }

    void Start()
    {
        rng ^= (uint)GetInstanceID();
        BuildPath();
        foreach (var m in members)
        {
            if (!m.agent) continue;
            m.home = m.agent.transform.position;
            m.s = mode == WildlifePathMode.Stay ? 0f : Mathf.Clamp(m.slot, 0f, length);
            if (mode != WildlifePathMode.Stay && path.Length >= 2)   // B08 (W003): each member starts on its own slot, not stacked on path[0]
            {
                Vector3 p = PointAt(m.s, out Vector3 fwd, out float sk);
                m.agent.Seat(p + Vector3.Cross(Vector3.up, fwd) * m.lateral, fwd, sk);
            }
            Rest(m);
        }
        pauseUntil = Time.time + startDelay;
        nextScan = Time.time + Rand(0f, scan);
    }

    void BuildPath()
    {
        int n = path.Length;
        cum = new float[Mathf.Max(n, 1)];
        length = 0f;
        for (int i = 1; i < n; i++) { length += Vector3.Distance(path[i - 1], path[i]); cum[i] = length; }
        if (mode == WildlifePathMode.Loop && n > 2) length += Vector3.Distance(path[n - 1], path[0]);
    }

    /// <summary>Point, heading and wading depth at s metres along the path.</summary>
    public Vector3 PointAt(float s, out Vector3 forward, out float sinkDepth)
    {
        int n = path.Length;
        forward = Vector3.forward; sinkDepth = 0f;
        if (n == 0) return transform.position;
        if (n == 1) return path[0];
        if (mode == WildlifePathMode.Loop) s = Mathf.Repeat(s, length); else s = Mathf.Clamp(s, 0f, length);
        int i = 0;
        while (i < n - 1 && cum[i + 1] < s) i++;
        int j = i + 1;
        if (j >= n) j = mode == WildlifePathMode.Loop ? 0 : n - 1;
        float seg = Vector3.Distance(path[i], path[j]);
        float t = seg > 1e-4f ? Mathf.Clamp01((s - cum[i]) / seg) : 0f;
        Vector3 d = path[j] - path[i]; d.y = 0f;
        if (d.sqrMagnitude > 1e-6f) forward = d.normalized;
        float a = i < sinkAt.Length ? sinkAt[i] : 0f, b = j < sinkAt.Length ? sinkAt[j] : 0f;
        sinkDepth = Mathf.Lerp(a, b, t);
        return Vector3.Lerp(path[i], path[j], t);
    }

    void Rest(Member m)
    {
        m.agent.Stop();
        m.agent.SetState(Rand(0f, 1f) < grazeShare ? WildlifeState.Graze : WildlifeState.Idle);
    }

    void Update()
    {
        float now = Time.time;
        if (now >= nextScan) { nextScan = now + scan; Scan(now); }
        if (Fleeing || Alerted) return;
        if (mode == WildlifePathMode.Stay || path.Length < 2) return;

        if (resting)
        {
            if (now < pauseUntil) return;
            resting = false; phaseStart = now;
            foreach (var m in members) m.arrived = false;
        }
        bool all = true;
        float dt = Time.deltaTime;
        for (int k = 0; k < members.Length; k++)
        {
            var m = members[k];
            if (!m.agent) continue;
            if (m.arrived) continue;
            if (now - phaseStart < m.delay) { all = false; continue; }
            float v = speed * Mathf.Max(0.2f, m.pace);
            float goal = mode == WildlifePathMode.Loop ? float.MaxValue : (Direction > 0 ? length - m.slot : m.slot);
            m.s = Direction > 0 ? Mathf.Min(goal, m.s + v * dt) : Mathf.Max(goal, m.s - v * dt);
            Vector3 p = PointAt(m.s + Direction * 1.5f, out Vector3 fwd, out float sinkDepth);   // look 1.5 m ahead: smooth corners
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            m.agent.SetState(WildlifeState.Walk);
            m.agent.MoveTo(p + right * m.lateral, v, sinkDepth);
            if (mode != WildlifePathMode.Loop && Mathf.Approximately(m.s, goal)) { m.arrived = true; Rest(m); }
            else all = false;
        }
        if (all && mode == WildlifePathMode.PingPong)
        {
            Direction = -Direction; resting = true;
            pauseUntil = now + Rand(pauseAtEnds.x, pauseAtEnds.y);
        }
    }

    void Scan(float now)
    {
        var dir = WildlifeDirector.Instance;
        if (!dir) return;
        Vector3 centre = zoneRadius > 0f ? zoneCentre : transform.position;
        float d2 = dir.NearestCarSqr(centre, out Vector3 car);
        float reach = zoneRadius + alertDistance;
        if (d2 > reach * reach)
        {
            if ((Alerted || Fleeing) && now >= calmUntil) Calm();
            return;
        }
        bool threat = false, flee = false;
        foreach (var m in members)
        {
            if (!m.agent) continue;
            Vector3 d = car - m.agent.transform.position; d.y = 0f;
            float s = d.sqrMagnitude;
            if (s < alertDistance * alertDistance) threat = true;
            if (canFlee && s < fleeDistance * fleeDistance) flee = true;
        }
        if (threat) calmUntil = now + calmSeconds;
        if (flee && !Fleeing)
        {
            Fleeing = true; Alerted = true;
            foreach (var m in members)
            {
                if (!m.agent) continue;
                Vector3 p = m.agent.transform.position;
                Vector3 away = p - car; away.y = 0f;
                away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
                Vector3 target = ClampToZone(p + away * Rand(14f, 26f) + Vector3.Cross(Vector3.up, away) * Rand(-5f, 5f));
                if (!dir.OffTrack(target)) target = p;                 // never toward the road: stay put instead
                target.y = p.y;
                m.agent.ClearFace();
                m.agent.SetState(WildlifeState.Flee);
                m.agent.MoveTo(target, fleeSpeed * Mathf.Max(0.6f, m.pace));
            }
        }
        else if (threat && !Alerted)
        {
            Alerted = true;
            foreach (var m in members)
            {
                if (!m.agent) continue;
                m.agent.Stop();
                m.agent.SetState(WildlifeState.Alert);
                if (Rand(0f, 1f) < 0.7f) m.agent.Face(car);           // most look up, a few keep feeding
            }
        }
        else if (!threat && (Alerted || Fleeing) && now >= calmUntil) Calm();
    }

    Vector3 ClampToZone(Vector3 p)
    {
        if (zoneRadius <= 0f) return p;
        Vector3 d = p - zoneCentre; d.y = 0f;
        float m = d.magnitude;
        return m <= zoneRadius ? p : zoneCentre + d / m * zoneRadius + Vector3.up * (p.y - zoneCentre.y);
    }

    void Calm()
    {
        bool fled = Fleeing;
        Alerted = false; Fleeing = false;
        foreach (var m in members)
        {
            if (!m.agent) continue;
            m.agent.ClearFace();
            if (mode == WildlifePathMode.Stay)
            {
                if (fled) { m.agent.SetState(WildlifeState.Walk); m.agent.MoveTo(m.home, speed); }
                else Rest(m);
            }
            else if (m.arrived || resting) Rest(m);
            // walking members pick their path up again in Update
        }
    }

    void LateUpdate()
    {
        // Stay herds that walked home after a flee: settle when they arrive.
        if (mode != WildlifePathMode.Stay || Alerted || Fleeing) return;
        foreach (var m in members)
            if (m.agent && m.agent.State == WildlifeState.Walk && m.agent.Arrived(0.8f)) Rest(m);
    }
}
