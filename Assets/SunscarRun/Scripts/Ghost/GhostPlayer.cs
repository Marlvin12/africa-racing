using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// D5 ghost playback (RESEARCH #2, GAME_DESIGN_PLAN §4.2). A stripped visual clone of the player car (mesh renderers only:
// no colliders, no Rigidbody, no scripts) in a translucent palette tint (Kente teal, alpha 0.35), driven along the best
// ghost on the lap clock with sample interpolation. Loads ghost_{track}_{car}.bin at Start and swaps to the recorder's new
// best the moment one is stored. On in Time Trial (G / gamepad D-pad left toggles; PlayerPrefs "sunscar.ghost"); off in
// Circuit Race unless allowInRace. Fades out within fadeNear..fadeFar metres of the camera so it never blocks the view.
// DeltaSeconds = lap time now − the ghost's lap time at the player's position (+ behind, − ahead) for the HUD.
// Clone build allocates once (Start); per frame there is no allocation.
[DefaultExecutionOrder(110)]
[AddComponentMenu("Sunscar Run/Ghost Player")]
public class GhostPlayer : MonoBehaviour
{
    public const string PrefKey = "sunscar.ghost";

    public RaceManager manager;
    public GhostRecorder recorder;
    [Tooltip("Translucent material (BuildScene: Generated/GhostMat). A URP Unlit transparent one is made when empty.")]
    public Material ghostMaterial;
    public Color tint = new Color(0.165f, 0.616f, 0.561f, 0.35f);   // Palette.CarPrimary (kente teal) at 35 %
    public bool allowInRace = false;
    [Tooltip("Parts smaller than this (bounds diagonal, m) are left off the clone")]
    public float minPartSize = 0.25f;
    public float fadeNear = 2.5f, fadeFar = 7f;
    [Tooltip("Delta search window (samples each side of the last match)")]
    public int searchWindow = 60;

    // ---- HUD / tests ----
    public bool Loaded => count > 1;
    public bool Visible { get; private set; }
    public bool Enabled { get; private set; }
    public float GhostLapTime => lapTime;
    public float DeltaSeconds { get; private set; }
    public bool HasDelta { get; private set; }
    public Vector3 GhostPosition => root ? root.position : Vector3.zero;
    public Transform Root => root;
    public int Parts { get; private set; }
    /// <summary>Fires when the G toggle changes Enabled (HUD toast).</summary>
    public event Action<bool> Toggled;

    GhostSample[] samples;
    int count, hz = 20, lastIdx;
    float lapTime;
    Transform root;
    Renderer[] renderers;
    Material mat;
    Camera cam;
    CarController car;
    bool allowed, subscribed;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");

    void Start()
    {
        if (!manager) manager = FindFirstObjectByType<RaceManager>();
        if (!recorder) recorder = FindFirstObjectByType<GhostRecorder>();
        if (!manager || !manager.car) { enabled = false; return; }
        car = manager.car;
        allowed = manager.TimeTrial || allowInRace;
        int cap = recorder ? recorder.Capacity : 6002;
        samples = new GhostSample[Mathf.Max(cap, 2)];
        if (GhostFile.Read(GhostFile.PathFor(manager.TrackId, GameSession.CarId), manager.TrackId, GameSession.CarId, samples, out count, out hz, out lapTime) == false)
            count = 0;
        Enabled = allowed && PlayerPrefs.GetInt(PrefKey, 1) != 0;
        BuildClone();
        if (recorder && !subscribed) { recorder.BestChanged += OnBest; subscribed = true; }
        manager.LapCompleted += OnLap;
        SetVisible(false);
    }

    void OnDestroy()
    {
        if (recorder && subscribed) recorder.BestChanged -= OnBest;
        if (manager) manager.LapCompleted -= OnLap;
        if (mat) Destroy(mat);
        if (combined) Destroy(combined);
    }

    void OnBest(float lap, int n, long bytes)
    {
        if (n > samples.Length) return;
        Array.Copy(recorder.Best, samples, n);
        count = n; lapTime = lap; hz = recorder.Hz; lastIdx = 0;
    }

    void OnLap(int lapNo, float t) { lastIdx = 0; HasDelta = false; }

    public void SetEnabled(bool on)
    {
        if (!allowed) on = false;
        if (on == Enabled) return;
        Enabled = on;
        PlayerPrefs.SetInt(PrefKey, on ? 1 : 0); PlayerPrefs.Save();
        Toggled?.Invoke(on);
    }

    void Update()
    {
        SunscarInput.Ensure();
        if (allowed && !manager.Paused && SunscarInput.Ghost.WasPressedThisFrame())   // D6: Driving/Ghost (G / D-pad left)
            SetEnabled(!Enabled);
    }

    void LateUpdate()
    {
        bool running = manager.State == RaceState.Running;
        float t = manager.Clock - manager.LapStartTime;
        HasDelta = false;
        if (!running || !Loaded) { SetVisible(false); return; }
        UpdateDelta(t);
        if (!Enabled || !root) { SetVisible(false); return; }
        if (!GhostFile.Sample(samples, count, hz, t, out var pos, out var rot, out _)) { SetVisible(false); return; }
        root.SetPositionAndRotation(pos, rot);
        if (!cam) cam = Camera.main;
        float a = tint.a;
        if (cam)
        {
            float d = Vector3.Distance(cam.transform.position, pos);
            a *= Mathf.Clamp01((d - fadeNear) / Mathf.Max(0.01f, fadeFar - fadeNear));
        }
        if (mat) { var c = tint; c.a = a; mat.SetColor(BaseColor, c); mat.SetColor(ColorId, c); }
        SetVisible(a > 0.01f);
    }

    // Nearest ghost sample to the player (windowed around the last match, global on a miss), projected onto the segment.
    void UpdateDelta(float t)
    {
        if (!car || count < 2) return;
        Vector3 p = car.transform.position;
        int best = -1; float bestD = float.MaxValue;
        int from = Mathf.Max(0, lastIdx - 5), to = Mathf.Min(count - 1, lastIdx + searchWindow);
        for (int i = from; i <= to; i++) { float d = (samples[i].position - p).sqrMagnitude; if (d < bestD) { bestD = d; best = i; } }
        if (bestD > 30f * 30f)
            for (int i = 0; i < count; i++) { float d = (samples[i].position - p).sqrMagnitude; if (d < bestD) { bestD = d; best = i; } }
        if (best < 0 || bestD > 30f * 30f) return;
        lastIdx = best;
        int a = best, b = Mathf.Min(best + 1, count - 1);
        if (best > 0)
        {
            // pick the neighbouring segment the player is on
            Vector3 back = samples[best - 1].position - samples[best].position;
            if (Vector3.Dot(p - samples[best].position, back) > 0f) { a = best - 1; b = best; }
        }
        Vector3 ab = samples[b].position - samples[a].position;
        float u = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - samples[a].position, ab) / ab.sqrMagnitude) : 0f;
        float ghostT = (a + u) / hz;
        DeltaSeconds = t - ghostT;
        HasDelta = true;
    }

    void SetVisible(bool v)
    {
        if (v == Visible && renderers != null) return;
        Visible = v;
        if (renderers != null) for (int i = 0; i < renderers.Length; i++) if (renderers[i]) renderers[i].enabled = v;
    }

    // ---------------- clone ----------------
    Mesh combined;

    void BuildClone()
    {
        // B01 (A006): prefer the depth-prepass + Fresnel-rim ghost (Resources/FX/GhostRim, Sunscar/GhostRim) over the flat
        // alpha-blended GhostMat, which stacked the clone's inner parts into a noisy smear over the road.
        var rim = Resources.Load<Material>("FX/GhostRim");
        var src = rim ? rim : ghostMaterial;
        mat = src ? new Material(src) : MakeMaterial();   // own instance: the fade writes its colour
        if (rim) { var c = tint; mat.SetColor(BaseColor, c); }
        if (!mat) return;
        var go = new GameObject("Ghost (best lap)");
        root = go.transform;
        var parts = new List<(Mesh mesh, Matrix4x4 m, int subs)>();
        Matrix4x4 toRoot = car.transform.worldToLocalMatrix;
        bool readable = true; long verts = 0;
        foreach (var mf in car.GetComponentsInChildren<MeshFilter>(false))
        {
            var mr = mf.GetComponent<MeshRenderer>();
            var mesh = mf.sharedMesh;
            if (!mr || !mr.enabled || !mesh) continue;
            if (mf.GetComponentInParent<ParticleSystem>()) continue;
            if (mr.bounds.size.magnitude < minPartSize) continue;
            if (IsUnder(mf.transform, CameraController.TargetsName)) continue;
            parts.Add((mesh, toRoot * mf.transform.localToWorldMatrix, mesh.subMeshCount));
            readable &= mesh.isReadable; verts += mesh.vertexCount;
        }
        if (parts.Count == 0) { renderers = new Renderer[0]; return; }
        if (readable && verts < 2_000_000)
        {
            // one mesh, one draw
            var ci = new List<CombineInstance>();
            foreach (var p in parts) for (int s = 0; s < p.subs; s++) ci.Add(new CombineInstance { mesh = p.mesh, subMeshIndex = s, transform = p.m });
            combined = new Mesh { name = "Ghost Combined", indexFormat = IndexFormat.UInt32 };
            combined.CombineMeshes(ci.ToArray(), true, true, false);
            var child = new GameObject("Mesh", typeof(MeshFilter), typeof(MeshRenderer));
            child.transform.SetParent(root, false);
            child.GetComponent<MeshFilter>().sharedMesh = combined;
            renderers = new Renderer[] { Setup(child.GetComponent<MeshRenderer>(), 1) };
        }
        else
        {
            // imported meshes are often not readable in a player build: share the meshes, one renderer per part
            renderers = new Renderer[parts.Count];
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                var child = new GameObject("Part", typeof(MeshFilter), typeof(MeshRenderer));
                child.transform.SetParent(root, false);
                child.transform.localPosition = p.m.GetColumn(3);
                child.transform.localRotation = p.m.rotation;
                child.transform.localScale = p.m.lossyScale;
                child.GetComponent<MeshFilter>().sharedMesh = p.mesh;
                renderers[i] = Setup(child.GetComponent<MeshRenderer>(), p.subs);
            }
        }
        Parts = renderers.Length;
    }

    Renderer Setup(MeshRenderer r, int subs)
    {
        var mats = new Material[Mathf.Max(1, subs)];
        for (int i = 0; i < mats.Length; i++) mats[i] = mat;
        r.sharedMaterials = mats;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        r.enabled = false;
        return r;
    }

    static bool IsUnder(Transform t, string name)
    {
        for (var p = t; p; p = p.parent) if (p.name == name) return true;
        return false;
    }

    // URP Unlit, transparent alpha blend, depth write on (keeps the clone's own back faces from stacking).
    Material MakeMaterial()
    {
        var sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (!sh) { Debug.LogWarning("Ghost: URP Unlit shader not found; assign GhostPlayer.ghostMaterial"); return null; }
        var m = new Material(sh) { name = "Ghost (runtime)" };
        ConfigureTransparent(m, tint);
        return m;
    }

    /// <summary>Makes a URP Lit/Unlit material alpha-blended (BuildScene uses this for the saved GhostMat asset too).</summary>
    public static void ConfigureTransparent(Material m, Color tint)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 1f);
        m.SetFloat("_Cull", (float)CullMode.Back);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetColor(BaseColor, tint);
        m.SetColor(ColorId, tint);
    }
}
