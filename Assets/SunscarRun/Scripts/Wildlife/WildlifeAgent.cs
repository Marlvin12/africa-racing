// WildlifeAgent — one animal (WL1, docs/WILDLIFE_PLAN.md §5). Scenery that breathes: it never has a collider and never
// leaves the zone its group gives it, so it cannot reach the road.
//
// Representations (exactly one is active):
//   level 0  lod0  skinned, full clips            camera closer than lod1Distance
//   level 1  lod1  skinned, decimated copy        up to farDistance
//   level 2  far   static mesh baked from lod1    up to hideDistance   (no skinning, no animation, no shadows)
//   level 3  hidden
// Animation runs only on the active skinned copy, only inside animDistance, and only while WildlifeDirector's budget
// allows it. Legacy `Animation` (the project's glTF import mode for animals) and `Animator` are both supported:
//   Animation → cullingType = BasedOnRenderers;  Animator → cullingMode = CullUpdateTransforms.
//
// The agent's own transform must have scale 1 (the fitted model scale lives on the lod0 / lod1 children): the far mesh
// is baked in world scale.
//
// Behaviour is driven by WildlifeGroup (walk a shared path, pause, alert, flee). On its own the agent idles / grazes.
// Clip windows: some source files have one long clip that holds idle and steps; a ClipRef can name a [start, end] window.
using System.Collections.Generic;
using UnityEngine;

public enum WildlifeState { Idle = 0, Graze = 1, Walk = 2, Alert = 3, Flee = 4 }

[System.Serializable]
public struct ClipRef
{
    public string name;
    [Tooltip("Window inside the clip in seconds; end <= start means the whole clip")] public float start, end;
    [Tooltip("Playback speed")] public float speed;
    public ClipRef(string name, float start = 0f, float end = 0f, float speed = 1f) { this.name = name; this.start = start; this.end = end; this.speed = speed; }
    public bool Valid => !string.IsNullOrEmpty(name);
}

public class WildlifeAgent : MonoBehaviour
{
    [Header("Model")]
    public GameObject lod0;
    [Tooltip("Decimated skinned copy; may be null (lod0 is then used at every skinned distance)")] public GameObject lod1;
    [Tooltip("Static far renderer; when null it is baked from the lowest skinned copy at Start")] public Renderer far;
    public float lod1Distance = 60f, farDistance = 220f, hideDistance = 900f;
    [Tooltip("Beyond this the pose is frozen even on a skinned copy")] public float animDistance = 260f;
    [Tooltip("Shadows only inside this distance")] public float shadowDistance = 90f;

    [Header("Clips (first valid one is the default)")]
    public ClipRef idle;
    public ClipRef idleAlt;
    public ClipRef graze;
    public ClipRef walk;
    [Tooltip("Ground speed at which the walk clip plays at its own speed (stride length / cycle time), m/s")] public float walkSpeedRef = 1.1f;
    [Tooltip("Seconds between idle variations")] public Vector2 idleSwap = new Vector2(8f, 20f);

    [Header("Movement")]
    public float turnRate = 50f;
    [Tooltip("Follow the ground with a ray (land animals on terrain). Off for waders: the path carries y")] public bool snapToGround;
    public LayerMask groundMask = ~0;
    [Tooltip("Metres the body sinks below its path height (wading); set per waypoint by the group")] public float sink;

    public WildlifeState State { get; private set; }
    public int Level { get; private set; } = -1;
    public bool Animating { get; private set; }

    Animation[] legacy = new Animation[2];
    Animator[] animators = new Animator[2];
    SkinnedMeshRenderer[][] skins = new SkinnedMeshRenderer[2][];
    ClipRef current; float clipTime; bool clipDirty = true;
    float nextIdleSwap, nextGround, groundY, curSink;
    Vector3 moveTarget; float moveSpeed; bool moving;
    float faceYaw; bool facing;
    uint rng;

    static readonly Dictionary<int, Mesh> farCache = new Dictionary<int, Mesh>();

    void Awake()
    {
        rng = (uint)(GetInstanceID() * 2654435761u) | 1u;
        Bind(0, lod0); Bind(1, lod1);
        groundY = transform.position.y;
    }

    void Bind(int i, GameObject go)
    {
        skins[i] = go ? go.GetComponentsInChildren<SkinnedMeshRenderer>(true) : new SkinnedMeshRenderer[0];
        if (!go) return;
        legacy[i] = go.GetComponentInChildren<Animation>(true);
        animators[i] = go.GetComponentInChildren<Animator>(true);
        if (legacy[i]) { legacy[i].cullingType = AnimationCullingType.BasedOnRenderers; legacy[i].playAutomatically = false; }
        if (animators[i]) { animators[i].cullingMode = AnimatorCullingMode.CullUpdateTransforms; animators[i].applyRootMotion = false; }
        foreach (var s in skins[i])
        {
            s.updateWhenOffscreen = false;
            s.skinnedMotionVectors = false;
            s.quality = i == 0 ? SkinQuality.Bone4 : SkinQuality.Bone2;
            s.allowOcclusionWhenDynamic = true;
            s.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
        }
    }

    void OnEnable() { WildlifeDirector.Ensure().Register(this); }
    void OnDisable() { if (WildlifeDirector.Instance) WildlifeDirector.Instance.Unregister(this); }

    void Start()
    {
        if (!far) far = BakeFar();
        current = idle.Valid ? idle : (graze.Valid ? graze : walk);
        nextIdleSwap = Time.time + Range(idleSwap.x, idleSwap.y);
        clipTime = Range(0f, 4f);             // herd members must not breathe in step
        SetLevel(1, false);
    }

    float Range(float a, float b) { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return a + (b - a) * ((rng & 0xFFFFFF) / 16777216f); }

    // One static mesh per source mesh: the lowest skinned copy in its bind pose with the default clip sampled at t = 0.
    Renderer BakeFar()
    {
        int src = skins[1].Length > 0 ? 1 : 0;
        if (skins[src].Length == 0) return null;
        var root = new GameObject("far");
        root.transform.SetParent(transform, false);
        GameObject srcGo = src == 1 ? lod1 : lod0;
        bool was = srcGo.activeSelf; srcGo.SetActive(true);
        var def = idle.Valid ? idle : (graze.Valid ? graze : walk);
        if (legacy[src] && def.Valid && legacy[src][def.name] != null)
        {
            var st = legacy[src][def.name]; st.enabled = true; st.weight = 1f; st.time = def.start; legacy[src].Sample(); st.enabled = false;
        }
        Renderer first = null;
        foreach (var s in skins[src])
        {
            if (!s.sharedMesh || !s.gameObject.activeSelf) continue;      // parts the spawner switched off stay off
            int key = s.sharedMesh.GetInstanceID();
            if (!farCache.TryGetValue(key, out var mesh) || !mesh)
            {
                mesh = new Mesh { name = s.sharedMesh.name + "_far" };
                s.BakeMesh(mesh, true);
                mesh.UploadMeshData(true);
                farCache[key] = mesh;
            }
            var go = new GameObject(s.name + "_far");
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
            // BakeMesh(useScale: true) leaves the vertices in the renderer's unscaled local space: carry the renderer's world
            // scale (fit × member scale; 0.38 on the cm-unit hippo, 2.6 on the ostrich) or the far copy pops 2–3× in size
            Vector3 ls = s.transform.lossyScale, rs = transform.lossyScale;
            go.transform.localScale = new Vector3(ls.x / rs.x, ls.y / rs.y, ls.z / rs.z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = s.sharedMaterials;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (!first) first = mr;
        }
        srcGo.SetActive(was);
        root.SetActive(false);
        return first;
    }

    /// <summary>Called by WildlifeDirector. scaledDistance = camera distance / quality scale. Returns the level in use.</summary>
    public int ApplyBudget(float scaledDistance, bool allowAnimation, out bool animating)
    {
        int level;
        float h = Level < 0 ? 0f : 0.06f;      // hysteresis: 6 % either side of a switch distance
        if (scaledDistance > hideDistance * (Level == 3 ? 1f - h : 1f + h)) level = 3;
        else if (scaledDistance > farDistance * (Level >= 2 ? 1f - h : 1f + h)) level = 2;
        else if (scaledDistance > lod1Distance * (Level >= 1 ? 1f - h : 1f + h)) level = lod1 ? 1 : 0;
        else level = 0;
        if (level == 2 && !far) level = lod1 ? 1 : 0;
        bool anim = allowAnimation && level <= 1 && scaledDistance <= animDistance && VisibleNow(level);
        SetLevel(level, scaledDistance <= shadowDistance);
        SetAnimating(anim);
        animating = anim;
        return level;
    }

    bool VisibleNow(int level)
    {
        var arr = skins[level == 1 && lod1 ? 1 : 0];
        for (int i = 0; i < arr.Length; i++) if (arr[i].isVisible) return true;
        return arr.Length == 0;
    }

    void SetLevel(int level, bool shadows)
    {
        if (level != Level)
        {
            Level = level;
            if (lod0) lod0.SetActive(level == 0);
            if (lod1) lod1.SetActive(level == 1);
            if (far) far.transform.parent.gameObject.SetActive(level == 2);
            clipDirty = true;
        }
        var mode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        int idx = level == 1 ? 1 : 0;
        if (level <= 1) foreach (var s in skins[idx]) if (s.shadowCastingMode != mode) s.shadowCastingMode = mode;
    }

    void SetAnimating(bool on)
    {
        if (on == Animating && !clipDirty) return;
        Animating = on;
        for (int i = 0; i < 2; i++)
        {
            if (legacy[i]) legacy[i].enabled = on && Level == i;
            if (animators[i]) animators[i].enabled = on && Level == i;
        }
        if (on) clipDirty = true;
    }

    // ---------------- behaviour API (WildlifeGroup) ----------------

    public void SetState(WildlifeState s)
    {
        if (s == State) return;
        State = s;
        ClipRef want = s == WildlifeState.Walk || s == WildlifeState.Flee ? walk : s == WildlifeState.Graze ? graze : idle;
        if (!want.Valid) want = idle.Valid ? idle : current;
        Play(want);
    }

    public void Play(ClipRef c)
    {
        if (!c.Valid || (c.name == current.name && Mathf.Approximately(c.start, current.start))) return;
        current = c; clipTime = c.start; clipDirty = true;
    }

    /// <summary>Walk toward a point (y is used as given unless snapToGround). speed 0 stops.</summary>
    public void MoveTo(Vector3 target, float speed, float sinkDepth = 0f)
    {
        moveTarget = target; moveSpeed = speed; moving = speed > 0.01f; sink = sinkDepth;
    }

    public void Stop() { moving = false; moveSpeed = 0f; }
    // B08 (W003): start a path walker at its own file slot instead of the group's first path point (no stacking)
    public void Seat(Vector3 ground, Vector3 forward, float sinkDepth)
    {
        groundY = ground.y; sink = curSink = sinkDepth; moving = false;
        forward.y = 0f; var rot = forward.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(forward) : transform.rotation;
        transform.SetPositionAndRotation(new Vector3(ground.x, ground.y - sinkDepth, ground.z), rot);
    }
    public void Face(Vector3 worldPoint) { Vector3 d = worldPoint - transform.position; d.y = 0f; if (d.sqrMagnitude > 0.01f) { faceYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; facing = true; } }
    public void ClearFace() { facing = false; }
    public bool Arrived(float tolerance = 0.6f) { Vector3 d = moveTarget - transform.position; d.y = 0f; return d.sqrMagnitude <= tolerance * tolerance; }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (Level == 3) { Advance(dt, false); return; }
        Advance(dt, true);
        if (!Animating) return;
        // idle variation
        if ((State == WildlifeState.Idle) && idleAlt.Valid && Time.time >= nextIdleSwap)
        {
            nextIdleSwap = Time.time + Range(idleSwap.x, idleSwap.y);
            Play(current.name == idle.name ? idleAlt : idle);
        }
        Drive(dt);
    }

    // Position always advances (a hidden herd keeps crossing the river); rotation and ground rays only when shown.
    void Advance(float dt, bool shown)
    {
        Vector3 p = transform.position;
        if (moving)
        {
            Vector3 d = moveTarget - p; d.y = 0f;
            float m = d.magnitude;
            if (m < 0.05f) moving = false;
            else
            {
                Vector3 dir = d / m;
                float step = Mathf.Min(m, moveSpeed * dt);
                p += dir * step;
                if (!snapToGround) groundY = Mathf.MoveTowards(groundY, moveTarget.y, Mathf.Abs(moveTarget.y - groundY) / Mathf.Max(m, 0.01f) * step + 0.001f);
                if (shown && !facing) Turn(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, dt);
            }
        }
        if (shown && facing) Turn(faceYaw, dt * 0.6f);
        if (snapToGround && shown && Time.time >= nextGround)
        {
            nextGround = Time.time + (moving ? 0.25f : 2f);
            if (Physics.Raycast(new Vector3(p.x, p.y + 30f, p.z), Vector3.down, out var hit, 80f, groundMask, QueryTriggerInteraction.Ignore)) groundY = hit.point.y;
        }
        curSink = Mathf.MoveTowards(curSink, sink, 0.5f * dt);
        p.y = Mathf.Lerp(p.y, groundY - curSink, 1f - Mathf.Exp(-6f * dt));
        transform.position = p;
    }

    void Turn(float yaw, float dt)
    {
        float y = Mathf.MoveTowardsAngle(transform.eulerAngles.y, yaw, turnRate * dt);
        transform.rotation = Quaternion.Euler(0f, y, 0f);
    }

    // Clip time is kept here so both LOD copies stay in phase and windows can loop.
    void Drive(float dt)
    {
        int i = Level == 1 ? 1 : 0;
        float speed = current.speed <= 0f ? 1f : current.speed;
        if ((State == WildlifeState.Walk || State == WildlifeState.Flee) && walk.Valid && current.name == walk.name)
            speed *= moving ? Mathf.Clamp(moveSpeed / Mathf.Max(0.05f, walkSpeedRef), 0.4f, 2.2f) : 0f;
        var an = legacy[i];
        if (an)
        {
            var st = an[current.name];
            if (st == null) return;
            float a = current.start, b = current.end > current.start ? current.end : st.length;
            clipTime += dt * speed;
            if (clipTime >= b) clipTime = a + Mathf.Repeat(clipTime - a, Mathf.Max(0.01f, b - a));
            if (clipDirty)
            {
                st.wrapMode = WrapMode.Loop; st.speed = 0f; st.time = clipTime;
                an.CrossFade(current.name, 0.45f);
                clipDirty = false;
            }
            st.speed = 0f; st.time = clipTime;      // we own time: frozen frames cost nothing and LODs agree
            return;
        }
        var ar = animators[i];
        if (ar)
        {
            if (clipDirty) { ar.CrossFadeInFixedTime(current.name, 0.45f); clipDirty = false; }
            ar.speed = speed;
        }
    }
}
