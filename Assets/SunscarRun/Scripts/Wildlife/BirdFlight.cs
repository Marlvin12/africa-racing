// BirdFlight — a bird on a looping flight path (WL1, docs/WILDLIFE_PLAN.md §5).
//   * closed Catmull-Rom spline through `points` (world space), constant ground speed, banked into the turns
//   * soaring birds (fish eagle, vultures): long glides with short flap bursts; small birds: flap all the time
//   * a skinned model with a flap clip (Legacy Animation) or the code-built silhouette (two wing pivots) both work
//   * a flock is N BirdFlights on the same points with different `phase`, `lateral` and `lift`
// Birds have no colliders. Paths are checked at build time (WildlifeSpawner): any point within 14 m of the centreline
// must be at least 9 m above the road, so nothing ever crosses a driver's eye line at windscreen height.
using UnityEngine;

public class BirdFlight : MonoBehaviour
{
    public Vector3[] points = new Vector3[0];
    public float speed = 13f;
    [Tooltip("0..1 start position along the loop")] [Range(0f, 1f)] public float phase;
    [Tooltip("Metres to the right of the path / above it (flock offsets)")] public float lateral, lift;
    [Tooltip("Degrees of roll per degree/second of turn")] public float bank = 1.6f;
    public float maxBank = 50f;
    [Tooltip("Slow vertical drift, metres (thermals)")] public float bob = 0.8f;

    [Header("Wings")]
    [Tooltip("Flap clip on a skinned model (Legacy Animation); empty = use the wing pivots")] public string flapClip = "";
    public float flapSeconds = 2.5f, glideSeconds = 7f;
    [Tooltip("Clip speed while gliding (0.1 = nearly still wings)")] public float glideClipSpeed = 0.12f;
    public Transform wingL, wingR;
    [Tooltip("Silhouette wings: beats per second and half-angle in degrees")] public float beatHz = 3.2f, beatAngle = 32f;
    [Tooltip("Silhouette wings: dihedral while gliding (vultures hold a shallow V)")] public float glideDihedral = 8f;

    [Header("Culling")]
    public float hideDistance = 700f;

    public float Length { get; private set; }
    public bool Flapping { get; private set; }

    const int Sub = 12;
    Vector3[] baked; float[] cum;
    float s, cycleT, yawPrev, roll, flapAmt;
    Animation anim; Renderer[] rends;
    bool shown = true;

    void OnEnable() { WildlifeDirector.Ensure().Register(this); }
    void OnDisable() { if (WildlifeDirector.Instance) WildlifeDirector.Instance.Unregister(this); }

    void Start()
    {
        Bake();
        s = phase * Length;
        cycleT = phase * (flapSeconds + glideSeconds);
        anim = GetComponentInChildren<Animation>(true);
        rends = GetComponentsInChildren<Renderer>(true);
        if (anim)
        {
            anim.cullingType = AnimationCullingType.BasedOnRenderers;
            if (!string.IsNullOrEmpty(flapClip) && anim[flapClip] != null) { anim[flapClip].wrapMode = WrapMode.Loop; anim.Play(flapClip); }
        }
        foreach (var r in rends) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
        Place(0f);
    }

    /// <summary>Samples the closed spline into a polyline with arc lengths (Sub segments per control point).</summary>
    public void Bake()
    {
        int n = points.Length;
        if (n < 3) { baked = points; cum = new float[Mathf.Max(n, 1)]; Length = 0f; return; }
        baked = new Vector3[n * Sub];
        for (int i = 0; i < n; i++)
        {
            Vector3 p0 = points[(i - 1 + n) % n], p1 = points[i], p2 = points[(i + 1) % n], p3 = points[(i + 2) % n];
            for (int k = 0; k < Sub; k++)
            {
                float t = k / (float)Sub;
                baked[i * Sub + k] = 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t);
            }
        }
        cum = new float[baked.Length];
        float acc = 0f;
        for (int i = 0; i < baked.Length; i++) { cum[i] = acc; acc += Vector3.Distance(baked[i], baked[(i + 1) % baked.Length]); }
        Length = acc;
    }

    public Vector3 PointAt(float d, out Vector3 forward)
    {
        forward = Vector3.forward;
        int n = baked == null ? 0 : baked.Length;
        if (n == 0) return transform.position;
        if (Length <= 0f) return baked[0];
        d = Mathf.Repeat(d, Length);
        int lo = 0, hi = n - 1;
        while (lo < hi) { int mid = (lo + hi + 1) >> 1; if (cum[mid] <= d) lo = mid; else hi = mid - 1; }
        Vector3 a = baked[lo], b = baked[(lo + 1) % n];
        float seg = Vector3.Distance(a, b);
        Vector3 dir = b - a;
        if (dir.sqrMagnitude > 1e-8f) forward = dir.normalized;
        return Vector3.Lerp(a, b, seg > 1e-5f ? (d - cum[lo]) / seg : 0f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || Length <= 0f) return;
        var dir = WildlifeDirector.Instance;
        if (dir && dir.HasCamera)
        {
            float k = Mathf.Max(0.1f, dir.distanceScale);
            bool want = (transform.position - dir.CameraPosition).sqrMagnitude <= hideDistance * hideDistance * k * k;
            if (want != shown) { shown = want; foreach (var r in rends) if (r) r.enabled = want; if (anim) anim.enabled = want; }
        }
        Place(dt);
    }

    void Place(float dt)
    {
        s = Mathf.Repeat(s + speed * dt, Mathf.Max(Length, 0.001f));
        Vector3 p = PointAt(s, out Vector3 fwd);
        Vector3 flat = new Vector3(fwd.x, 0f, fwd.z);
        if (flat.sqrMagnitude < 1e-6f) flat = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, flat.normalized);
        p += right * lateral + Vector3.up * (lift + bob * Mathf.Sin((Time.time + phase * 20f) * 0.35f));
        transform.position = p;
        if (!shown) return;

        float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        float rate = dt > 0f ? Mathf.DeltaAngle(yawPrev, yaw) / dt : 0f;
        yawPrev = yaw;
        roll = Mathf.Lerp(roll, Mathf.Clamp(-rate * bank, -maxBank, maxBank), 1f - Mathf.Exp(-3f * dt));
        float pitch = -Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(pitch, yaw, roll);

        // flap / glide cycle; climbing always flaps
        cycleT += dt;
        float cycle = flapSeconds + glideSeconds;
        if (cycleT >= cycle) cycleT -= cycle;
        Flapping = glideSeconds <= 0f || cycleT < flapSeconds || fwd.y > 0.08f;
        flapAmt = Mathf.MoveTowards(flapAmt, Flapping ? 1f : 0f, dt * 2.5f);
        if (anim && !string.IsNullOrEmpty(flapClip) && anim[flapClip] != null)
            anim[flapClip].speed = Mathf.Lerp(glideClipSpeed, 1f, flapAmt);
        if (wingL && wingR)
        {
            float a = Mathf.Sin(Time.time * beatHz * 6.2831853f + phase * 9f) * beatAngle * flapAmt + glideDihedral * (1f - flapAmt);
            wingL.localRotation = Quaternion.Euler(0f, 0f, -a);
            wingR.localRotation = Quaternion.Euler(0f, 0f, a);
        }
    }

    // ---------------- code-built silhouette (vultures, hornbills, swifts: no clean model exists yet) ----------------

    /// <summary>A flat bird: body diamond + two swept wings on pivots. span and length in metres. Unlit dark material
    /// recommended (it is only ever seen against the sky or the spray). 10 triangles.</summary>
    public static GameObject CreateSilhouette(string name, float span, float length, float wingChord, Material mat, out Transform left, out Transform right)
    {
        var root = new GameObject(name);
        var body = Part(root.transform, "body", Vector3.zero, mat, BodyMesh(length, span * 0.07f));
        body.transform.localPosition = Vector3.zero;
        float half = span * 0.5f;
        left = Part(root.transform, "wingL", new Vector3(-span * 0.035f, 0f, length * 0.08f), mat, WingMesh(-half, wingChord)).transform;
        right = Part(root.transform, "wingR", new Vector3(span * 0.035f, 0f, length * 0.08f), mat, WingMesh(half, wingChord)).transform;
        return root;
    }

    static GameObject Part(Transform parent, string name, Vector3 local, Material mat, Mesh mesh)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go;
    }

    static Mesh BodyMesh(float length, float halfWidth)
    {
        float h = length * 0.5f;
        var v = new[] { new Vector3(0, 0, h), new Vector3(halfWidth, 0, h * 0.15f), new Vector3(0, 0, -h * 0.55f), new Vector3(-halfWidth, 0, h * 0.15f),
                        new Vector3(halfWidth * 1.4f, 0, -h), new Vector3(-halfWidth * 1.4f, 0, -h) };
        return Flat("bird_body", v, new[] { 0, 1, 3, 1, 2, 3, 2, 4, 5 });
    }

    static Mesh WingMesh(float tipX, float chord)
    {
        float c = chord * 0.5f;
        var v = new[] { new Vector3(0, 0, c), new Vector3(tipX * 0.55f, 0, c * 0.9f), new Vector3(tipX, 0, -c * 0.2f), new Vector3(tipX * 0.6f, 0, -c), new Vector3(0, 0, -c * 0.8f) };
        return Flat("bird_wing", v, new[] { 0, 1, 4, 1, 3, 4, 1, 2, 3 });
    }

    // Both faces, so the bird is visible from above and below with a single-sided shader.
    static Mesh Flat(string name, Vector3[] v, int[] tris)
    {
        var t = new int[tris.Length * 2];
        for (int i = 0; i < tris.Length; i += 3)
        {
            t[i * 2] = tris[i]; t[i * 2 + 1] = tris[i + 1]; t[i * 2 + 2] = tris[i + 2];
            t[i * 2 + 3] = tris[i]; t[i * 2 + 4] = tris[i + 2]; t[i * 2 + 5] = tris[i + 1];
        }
        var m = new Mesh { name = name, vertices = v, triangles = t };
        m.RecalculateBounds();
        var nrm = new Vector3[v.Length];
        for (int i = 0; i < nrm.Length; i++) nrm[i] = Vector3.up;
        m.normals = nrm;
        return m;
    }
}
