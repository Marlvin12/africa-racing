// D6 braking line (Settings → ASSISTS → RACING LINE): one ribbon mesh on the road along the RacingLine, from 4 m to
// ~150 m ahead of the player, coloured by the deceleration the player would need there, at today's speed, to make
// every corner in the next 200 m (SpeedProfile.RequiredDecel): green (coast / throttle) → yellow (lift) → red (brake).
// One MeshRenderer, one material, vertex colours: one batch. Rebuilt at `updateHz` (10 Hz), not every frame, with
// preallocated arrays (no GC after Start). Ground heights along the whole line are raycast once at Start.
// Colour-safe option (AssistSettings.LineColourSafe): Okabe–Ito blue → yellow → vermillion, and the ribbon widens with
// severity so the cue does not rely on hue alone.
// Modes: Off (hidden), BrakingOnly (only the lift / brake zones show), Full.
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public class BrakingLine : MonoBehaviour
{
    public CarController car;
    public RaceManager manager;
    public RacingLine line;
    [Tooltip("Vertex-coloured transparent material; null = the skid-mark material, else a runtime URP Particles/Unlit")]
    public Material material;

    [Header("Shape")]
    public float startAhead = 4f, ahead = 150f, step = 2f;
    public float width = 1.2f, lift = 0.05f;
    public float fadeIn = 8f, fadeOut = 25f;
    [Range(0f, 1f)] public float alpha = 0.7f;

    [Header("Colour")]
    public float updateHz = 10f;
    public float lookPast = 200f;
    [Tooltip("Required decel / profile decel where the colour is green, yellow and full red")]
    public float greenBelow = 0.3f, yellowAt = 0.65f, redAt = 1f;

    public static readonly Color Green = new Color(0.20f, 0.85f, 0.35f), Yellow = new Color(1.00f, 0.82f, 0.10f), Red = new Color(0.95f, 0.15f, 0.10f);
    // Okabe–Ito (colour-blind safe): blue, yellow, vermillion
    public static readonly Color SafeLow = new Color(0.000f, 0.447f, 0.698f), SafeMid = new Color(0.941f, 0.894f, 0.259f), SafeHigh = new Color(0.835f, 0.369f, 0.000f);

    // ---- state for HUD / tests ----
    public int Sections { get; private set; }
    public float MaxSeverity { get; private set; }
    /// <summary>Fraction of sections at or above the red threshold on the last rebuild.</summary>
    public float RedFraction { get; private set; }
    public int Rebuilds { get; private set; }
    public bool Visible => mr && mr.enabled;
    public Mesh Mesh => mesh;
    public SpeedProfile Profile => profile;

    Mesh mesh;
    MeshRenderer mr;
    Vector3[] verts;
    Color32[] cols;
    float[] severity;
    float[] groundY;
    SpeedProfile profile;
    DriverInput driver;
    int hint = -1;
    float nextRebuild;
    static readonly RaycastHit[] hits = new RaycastHit[8];

    void Start()
    {
        if (!line) line = FindFirstObjectByType<RacingLine>();
        if (!manager) manager = FindFirstObjectByType<RaceManager>();
        if (!car && manager) car = manager.car;
        if (!line || !car) { enabled = false; return; }
        driver = car.GetComponent<DriverInput>();
        float g = driver ? driver.profileGripScale : 0.92f, a = driver ? driver.profileDecel : 8.5f;
        profile = SpeedProfile.ForCar(line, car, g, a);
        BuildMesh();
        CacheGround();
    }

    void BuildMesh()
    {
        Sections = Mathf.Max(2, Mathf.CeilToInt((ahead - startAhead) / step) + 1);
        verts = new Vector3[Sections * 2];
        cols = new Color32[Sections * 2];
        severity = new float[Sections];
        var uv = new Vector2[Sections * 2];
        var tris = new int[(Sections - 1) * 6];
        for (int k = 0; k < Sections; k++)
        {
            uv[2 * k] = new Vector2(0f, k); uv[2 * k + 1] = new Vector2(1f, k);
            if (k == Sections - 1) continue;
            int v = 2 * k, t = 6 * k;
            tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
            tris[t + 3] = v + 1; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
        }
        mesh = new Mesh { name = "BrakingLine" };
        mesh.MarkDynamic();
        mesh.vertices = verts; mesh.colors32 = cols; mesh.uv = uv; mesh.triangles = tris;
        var mf = gameObject.GetComponent<MeshFilter>(); if (!mf) mf = gameObject.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        mr = gameObject.GetComponent<MeshRenderer>(); if (!mr) mr = gameObject.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        mr.sharedMaterial = material ? material : DefaultMaterial();
        mr.enabled = false;
        transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        transform.localScale = Vector3.one;
    }

    static Material runtimeMat;
    static Material DefaultMaterial()
    {
        var sk = SkidmarkManager.Instance ? SkidmarkManager.Instance.GetComponent<MeshRenderer>() : null;
        if (sk && sk.sharedMaterial) return sk.sharedMaterial;   // vertex-coloured, alpha-blended, already in the build
        if (runtimeMat) return runtimeMat;
        var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (!sh) sh = Shader.Find("Sprites/Default");
        runtimeMat = new Material(sh) { name = "BrakingLine (runtime)" };
        if (runtimeMat.HasProperty("_Surface"))
        {
            runtimeMat.SetFloat("_Surface", 1f); runtimeMat.SetFloat("_Blend", 0f);
            runtimeMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); runtimeMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            runtimeMat.SetFloat("_ZWrite", 0f);
            runtimeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            runtimeMat.renderQueue = (int)RenderQueue.Transparent;
        }
        return runtimeMat;
    }

    // Road height under every line point, once (cars and triggers ignored); falls back to the point's own y.
    void CacheGround()
    {
        int n = line.Count;
        groundY = new float[n];
        for (int i = 0; i < n; i++)
        {
            Vector3 p = line.points[i];
            float best = float.MaxValue, y = p.y;
            int c = Physics.RaycastNonAlloc(p + Vector3.up * 4f, Vector3.down, hits, 12f, ~0, QueryTriggerInteraction.Ignore);
            for (int h = 0; h < c; h++)
            {
                if (hits[h].collider.attachedRigidbody) continue;
                if (hits[h].distance < best) { best = hits[h].distance; y = hits[h].point.y; }
            }
            groundY[i] = y;
        }
    }

    float GroundAt(float d)
    {
        d = line.Wrap(d);
        int i = line.IndexAt(d), j = (i + 1) % line.Count;
        float d0 = line.DistanceAtIndex(i), d1 = j == 0 ? line.Length : line.DistanceAtIndex(j);
        float t = d1 - d0 > 1e-4f ? (d - d0) / (d1 - d0) : 0f;
        return Mathf.Lerp(groundY[i], groundY[j], t);
    }

    void LateUpdate()
    {
        if (!mesh) return;
        var mode = AssistSettings.Current.line;
        bool show = mode != LineMode.Off && car && (manager == null || manager.State == RaceState.Running || manager.State == RaceState.Countdown);
        if (mr.enabled != show) { mr.enabled = show; nextRebuild = 0f; }
        if (!show || Time.timeScale <= 0f) return;   // paused / rewinding: keep the last mesh
        if (Time.unscaledTime < nextRebuild) return;
        nextRebuild = Time.unscaledTime + 1f / Mathf.Max(1f, updateHz);
        Rebuild(mode);
    }

    /// <summary>Recomputes geometry and colours now (tests call it after placing the car).</summary>
    public void ForceRebuild() { if (mesh) Rebuild(AssistSettings.Current.line == LineMode.Off ? LineMode.Full : AssistSettings.Current.line); }

    /// <summary>0 = no braking needed, 1 = the profile's full braking decel, above 1 = more than that.</summary>
    public float SeverityFor(float progress, float aheadM, float speed) =>
        profile == null ? 0f : profile.RequiredDecel(progress, aheadM, speed, lookPast) / Mathf.Max(0.1f, profile.decel);

    public Color ColorFor(float sev, bool safe)
    {
        Color lo = safe ? SafeLow : Green, mid = safe ? SafeMid : Yellow, hi = safe ? SafeHigh : Red;
        if (sev <= greenBelow) return lo;
        if (sev <= yellowAt) return Color.Lerp(lo, mid, (sev - greenBelow) / Mathf.Max(0.01f, yellowAt - greenBelow));
        return Color.Lerp(mid, hi, Mathf.Clamp01((sev - yellowAt) / Mathf.Max(0.01f, redAt - yellowAt)));
    }

    /// <summary>The colour of section k after the last rebuild.</summary>
    public Color32 SectionColor(int k) => cols[Mathf.Clamp(k, 0, Sections - 1) * 2];
    public float SectionSeverity(int k) => severity[Mathf.Clamp(k, 0, Sections - 1)];

    void Rebuild(LineMode mode)
    {
        Rebuilds++;
        bool safe = AssistSettings.ColourSafeLine;
        float p = line.Progress(car.transform.position, ref hint);
        float v = Mathf.Max(0f, car.Speed);
        float maxSev = 0f; int red = 0;
        float length = ahead - startAhead;
        for (int k = 0; k < Sections; k++)
        {
            float da = startAhead + k * step;
            float x = p + da;
            float sev = SeverityFor(p, da, v);
            severity[k] = sev;
            if (sev > maxSev) maxSev = sev;
            if (sev >= redAt) red++;

            Vector3 c = line.PointAtDistance(x);
            c.y = GroundAt(x) + lift;
            Vector3 r = line.RightAt(x);
            float w = width * 0.5f * (safe ? Mathf.Lerp(1f, 1.5f, Mathf.Clamp01(sev / redAt)) : 1f);
            verts[2 * k] = c - r * w;
            verts[2 * k + 1] = c + r * w;

            float along = k * step;
            float fade = Mathf.Clamp01(along / Mathf.Max(0.01f, fadeIn)) * Mathf.Clamp01((length - along) / Mathf.Max(0.01f, fadeOut));
            float modeA = mode == LineMode.BrakingOnly ? Mathf.InverseLerp(greenBelow, yellowAt, sev) : 1f;
            Color col = ColorFor(sev, safe);
            col.a = alpha * fade * modeA;
            Color32 c32 = col;
            cols[2 * k] = c32; cols[2 * k + 1] = c32;
        }
        MaxSeverity = maxSev;
        RedFraction = Sections > 0 ? red / (float)Sections : 0f;
        mesh.vertices = verts;
        mesh.colors32 = cols;
        mesh.RecalculateBounds();
    }
}
