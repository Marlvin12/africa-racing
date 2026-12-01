using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// FIX-OOB (P009): puts any car that has left the track back on the racing line, for the player and the AI alike.
// Out of bounds = (a) more than outMargin past the local barrier face (sampled once at Start by raycasting the
// static colliders sideways from every centreline point) for > outSeconds, (b) more than verticalLimit above or
// below the road surface for > outSeconds, or (c) crawling (< stuckKmh) off the tarmac for > stuckSeconds.
// The car comes back at the last spot where it was grounded on the road, on the racing line, with lap and
// checkpoint state untouched (only LapTracker.Resets counts it). The player gets a short fade from black.
// A teleport (reset, rewind, test pad) clears the remembered spot, so a car parked off the track on purpose is
// left alone until it has driven on the road again.
[DefaultExecutionOrder(-40)]
public class OutOfBounds : MonoBehaviour
{
    public float outMargin = 1.0f;        // metres past the barrier face (car centre; a car pressed on the inside sits at face - 1)
    public float verticalLimit = 3f;      // metres above/below the road surface
    public float outSeconds = 2f;
    public float stuckKmh = 2f;
    public float stuckSeconds = 3f;
    public float fadeSeconds = 0.5f;

    class State
    {
        public Racer racer; public CarController car; public AIDriver ai;
        public int hint = -1, lineHint = -1;
        public bool hasValid; public float validS, validLat;
        public float outT, vertT, stuckT;
        public Vector3 lastPos;
        public string lastReason = "";
    }

    public RaceManager manager;
    TrackPath path; RacingLine line;
    float[] faceL, faceR, roadY;   // per centreline point
    readonly List<State> states = new List<State>();
    readonly Dictionary<Racer, State> byRacer = new Dictionary<Racer, State>();
    CanvasGroup fade; float fadeT = -1f;

    public int Resets { get; private set; }
    public string LastReason { get; private set; } = "";
    public static OutOfBounds Instance { get; private set; }

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        if (!manager) manager = GetComponent<RaceManager>() ?? FindFirstObjectByType<RaceManager>();
        path = FindFirstObjectByType<TrackPath>();
        line = FindFirstObjectByType<RacingLine>();
        if (!manager || !path || path.Count < 3) { enabled = false; return; }
        path.Init();
        SampleFaces();
        foreach (var r in manager.Racers)
        {
            if (!r) continue;
            var st = new State { racer = r, car = r.GetComponent<CarController>(), ai = r.GetComponent<AIDriver>(), lastPos = r.transform.position };
            states.Add(st); byRacer[r] = st;
        }
        var root = UIKit.CreateCanvas(transform, "OOB Fade", 900);
        var img = UIKit.Rect(root, "Black", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000f, 3000f), Color.black);
        img.raycastTarget = false;
        fade = root.gameObject.AddComponent<CanvasGroup>(); fade.alpha = 0f; fade.blocksRaycasts = false; fade.interactable = false;
    }

    static bool Static(Collider c) => c && !c.isTrigger && !c.attachedRigidbody;

    void SampleFaces()
    {
        int n = path.Count;
        faceL = new float[n]; faceR = new float[n]; roadY = new float[n];
        var hits = new RaycastHit[16];
        float fallback = Mathf.Max(path.wallOffset + 1f, path.halfWidth + 12f);
        for (int i = 0; i < n; i++)
        {
            Vector3 c = path.points[i];
            float y = c.y;
            int k = Physics.RaycastNonAlloc(c + Vector3.up * 5f, Vector3.down, hits, 12f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int h = 0; h < k; h++) if (Static(hits[h].collider) && hits[h].distance < best) { best = hits[h].distance; y = hits[h].point.y; }
            roadY[i] = y;
            float d = path.DistanceAtIndex(i);
            Vector3 right = path.RightAt(d);
            Vector3 o = new Vector3(c.x, y + 0.6f, c.z);
            faceL[i] = Face(o, -right, hits, fallback);
            faceR[i] = Face(o, right, hits, fallback);
        }
    }

    static float Face(Vector3 o, Vector3 dir, RaycastHit[] hits, float fallback)
    {
        int k = Physics.RaycastNonAlloc(o, dir, hits, 45f, ~0, QueryTriggerInteraction.Ignore);
        float best = fallback;
        for (int h = 0; h < k; h++)
        {
            var hh = hits[h];
            if (!Static(hh.collider) || Vector3.Dot(hh.normal, Vector3.up) > 0.7f) continue;
            if (hh.distance > 0.5f && hh.distance < best) best = hh.distance;
        }
        return best;
    }

    /// <summary>Test hook: remember s (metres along the TrackPath) as this car's last spot on the road.</summary>
    public void Rearm(Racer r, float s)
    {
        if (!byRacer.TryGetValue(r, out var st)) return;
        st.hasValid = true; st.validS = path.Wrap(s); st.validLat = 0f; st.lastPos = r.transform.position;
        st.outT = st.vertT = st.stuckT = 0f;
    }

    void Update()
    {
        if (fade && fadeT >= 0f)
        {
            fadeT += Time.unscaledDeltaTime;
            fade.alpha = 1f - Mathf.Clamp01(fadeT / fadeSeconds);
            if (fadeT >= fadeSeconds) fadeT = -1f;
        }
        if (!manager || manager.Paused) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        bool racing = manager.State == RaceState.Running || manager.State == RaceState.Finished;
        foreach (var st in states)
        {
            if (!st.racer || !st.car) continue;
            Vector3 p = st.car.transform.position;
            bool jumped = (p - st.lastPos).sqrMagnitude > 25f * 25f;
            st.lastPos = p;
            if (jumped) { st.hasValid = false; st.outT = st.vertT = st.stuckT = 0f; }
            if (!racing || !manager.IsRacing(st.racer)) { st.outT = st.vertT = st.stuckT = 0f; continue; }

            float s = path.Project(p, ref st.hint);
            int i = st.hint < 0 ? 0 : st.hint;
            Vector3 c = path.PointAt(s);
            float lat = Vector3.Dot(p - c, path.RightAt(s));
            float face = lat < 0f ? faceL[i] : faceR[i];
            float dy = p.y - roadY[i];
            float hw = line ? line.HalfWidthAt(line.Progress(p, ref st.lineHint)) : path.halfWidth;
            bool onRoad = Mathf.Abs(lat) <= hw + 0.5f && Mathf.Abs(dy) < 1.5f;
            if (onRoad && st.car.Grounded && !st.car.Flipped) { st.hasValid = true; st.validS = s; st.validLat = lat; }

            bool outside = Mathf.Abs(lat) > face + outMargin;
            bool offLevel = Mathf.Abs(dy) > verticalLimit;
            bool crawling = !onRoad && st.car.SpeedKmh < stuckKmh;
            st.outT = outside ? st.outT + dt : 0f;
            st.vertT = offLevel ? st.vertT + dt : 0f;
            st.stuckT = crawling ? st.stuckT + dt : 0f;
            string why = st.outT > outSeconds ? "outside" : st.vertT > outSeconds ? (dy < 0f ? "below" : "above") : st.stuckT > stuckSeconds ? "stuck" : null;
            if (why != null && st.hasValid) Respawn(st, why);
        }
    }

    void Respawn(State st, string why)
    {
        float s = st.validS;
        Vector3 pos; Vector3 fwd;
        var others = manager.Racers;
        for (int tries = 0; ; tries++)
        {
            if (line)
            {
                float d = line.Progress(path.PointAt(s));
                pos = line.PointAtDistance(d); fwd = line.TangentAt(d);
            }
            else { pos = path.PointAt(s); fwd = path.TangentAt(s); }
            bool clear = true;
            foreach (var o in others)
                if (o && o != st.racer && (o.transform.position - pos).sqrMagnitude < 6f * 6f) { clear = false; break; }
            if (clear || tries >= 5) break;
            s = path.Wrap(s - 8f);
        }
        var hits = new RaycastHit[16];
        int k = Physics.RaycastNonAlloc(pos + Vector3.up * 5f, Vector3.down, hits, 12f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int h = 0; h < k; h++) if (Static(hits[h].collider) && hits[h].distance < best) { best = hits[h].distance; pos.y = hits[h].point.y; }
        st.car.Teleport(pos + Vector3.up * 0.6f, Quaternion.LookRotation(fwd));
        st.lastPos = st.car.transform.position;
        st.outT = st.vertT = st.stuckT = 0f; st.hint = -1; st.lineHint = -1;
        st.racer.Laps.NoteReset();
        if (st.ai) st.ai.AfterExternalReset();
        st.lastReason = why; LastReason = $"{st.racer.driverName}:{why}"; Resets++;
        if (st.racer == manager.PlayerRacer && fade) { fade.alpha = 1f; fadeT = 0f; }
    }
}
