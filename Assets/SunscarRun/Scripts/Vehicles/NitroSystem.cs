using System;
using System.Collections.Generic;
using UnityEngine;

// "SUNSCAR BOOST" (GAME_DESIGN_PLAN §6.3). One per car; the player and the AI use the same rules and numbers
// (VehicleConfig nitro*). Hold Left Shift / gamepad West (or externalNitro when the car is externally driven).
// Tank 0..1 starts at nitroStart, drains nitroDrainPerSec while boosting, refills only when earned: drifting,
// drafting, overtakes, clean sectors. CarController reads TorqueScale; ChaseCamFX reads Boost01 for the FOV kick.
// Runs before CarController (and after AIDriver at -20) so this step's boost applies to this step's torque.
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(CarController))]
public class NitroSystem : MonoBehaviour
{
    [Tooltip("Exhaust flame material (additive, HDR tint); flames are skipped when empty. B01: only gates the flames now; " +
             "the cone flames use Resources/FX/NitroFlameCone (Sunscar/NitroFlame) and fall back to this as a particle look")]
    public Material flameMaterial;
    [Tooltip("Tailpipe positions in the car root's local space")]
    public Vector3[] tailpipes = { new Vector3(-0.32f, 0.42f, -2.28f), new Vector3(0.32f, 0.42f, -2.28f) };
    [Tooltip("Player only: whoosh + hiss (2D)")]
    public bool playAudio;

    public float Tank { get; private set; }
    public bool Active { get; private set; }
    /// <summary>0..1 eased boost amount (FOV, flames, audio).</summary>
    public float Boost01 { get; private set; }
    /// <summary>Drive-torque multiplier for CarController this physics step.</summary>
    public float TorqueScale { get; private set; } = 1f;
    public bool Wanted { get; private set; }
    /// <summary>Fires on a press with less than nitroMinActivation in the tank (HUD flashes red).</summary>
    public event Action Denied;
    public int Overtakes { get; private set; }
    public int CleanSectors { get; private set; }

    CarController car;
    Racer racer;
    Rigidbody rb;
    VehicleConfig cfg;
    RaceManager manager;
    PositionTracker tracker;
    readonly List<CarController> others = new List<CarController>();
    bool wasWanted;
    int lastPosition;
    int sectorIndex = int.MinValue;
    bool wallHitThisSector;
    ParticleSystem[] flames;
    // B01 (A004): cone-mesh flames (outer + hot inner core per tailpipe), flicker 0.8-1.2 at 30 Hz, exhaust-pop light
    Transform[] cones;
    Renderer[] coneRenderers;
    MaterialPropertyBlock coneMpb;
    Light popLight;
    // B16 (A004): camera-facing additive glow per pipe (blue-white hot spot + orange halo): from the chase cam the cones
    // point at the lens and read end-on as two small blobs; the glow is what sells it from behind.
    Transform[] glows;
    Renderer[] glowRenderers;
    static Mesh quadMesh;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    float popT = -1f, flickerT, flickerLen = 1f, flickerWide = 1f;
    bool wasActive;
    static Mesh coneMesh;
    static Material coneMaterial;
    static bool coneMaterialLooked;
    static readonly int BoostId = Shader.PropertyToID("_Boost");
    static readonly int SeedId = Shader.PropertyToID("_Seed");
    static readonly int CoreMixId = Shader.PropertyToID("_CoreMix");
    const float PopDuration = 0.14f;
    AudioSource whoosh, hiss;
    static AudioClip whooshClip, hissClip;

    /// <summary>Set by the driver (AI or tests) when the car is externally driven.</summary>
    public bool externalNitro;

    void Awake()
    {
        car = GetComponent<CarController>();
        racer = GetComponent<Racer>();
        rb = GetComponent<Rigidbody>();
        cfg = car.config ? car.config : ScriptableObject.CreateInstance<VehicleConfig>();
        Tank = cfg.nitroStart;
        // B01: the GT3 R's real twin pipes sit centred under the diffuser, not at the builder's generic +-0.32 m
        var skins = GetComponent<CarSkins>();
        if (skins && string.Equals(skins.Active, "gt3r", StringComparison.OrdinalIgnoreCase)) tailpipes = new[] { new Vector3(-0.065f, 0.36f, -2.25f), new Vector3(0.065f, 0.36f, -2.25f) };
        BuildFlames();
        if (playAudio) BuildAudio();
    }

    void Start()
    {
        manager = FindFirstObjectByType<RaceManager>();
        tracker = FindFirstObjectByType<PositionTracker>();
        foreach (var c in FindObjectsByType<CarController>(FindObjectsSortMode.None)) if (c != car) others.Add(c);
    }

    /// <summary>Wall contact this sector (ImpactFX): no clean-sector bonus.</summary>
    public void NotifyWallHit() => wallHitThisSector = true;

    public void SetTank(float t) => Tank = Mathf.Clamp01(t);

    // D5 rewind. wasWanted (the input edge) is deliberately not restored, so a rewind never fakes a press.
    public struct RewindState { public float tank, boost; public bool active, wallHit; public int lastPosition, sectorIndex, overtakes, cleanSectors; }

    public RewindState CaptureRewind() => new RewindState
    {
        tank = Tank, boost = Boost01, active = Active, wallHit = wallHitThisSector,
        lastPosition = lastPosition, sectorIndex = sectorIndex, overtakes = Overtakes, cleanSectors = CleanSectors,
    };

    public void RestoreRewind(in RewindState s)
    {
        Tank = s.tank; Boost01 = s.boost; Active = s.active; wallHitThisSector = s.wallHit;
        lastPosition = s.lastPosition; sectorIndex = s.sectorIndex; Overtakes = s.overtakes; CleanSectors = s.cleanSectors;
        TorqueScale = 1f;
    }

    bool ReadInput()
    {
        if (!car.InputEnabled) return false;
        if (car.useExternalInput) return externalNitro;
        return car.Driver.Nitro;   // D6: Driving/Nitro (Left Shift / pad X), hold or toggle (ControlSettings)
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        bool want = ReadInput();
        Wanted = want;
        bool pressed = want && !wasWanted;
        wasWanted = want;
        bool racing = manager == null || racer == null || manager.IsRacing(racer);

        if (pressed && !Active && Tank < cfg.nitroMinActivation) Denied?.Invoke();
        bool canStart = Tank >= cfg.nitroMinActivation;
        Active = want && racing && Tank > 0f && (Active || canStart) && car.Throttle > 0.1f;
        if (Active) Tank = Mathf.Max(0f, Tank - cfg.nitroDrainPerSec * dt);
        else if (racing) Refill(dt);
        float speed = car.Speed;
        TorqueScale = Active && speed < car.topSpeed * cfg.nitroSpeedCapMul ? cfg.nitroTorqueMul : 1f;
    }

    void Refill(float dt)
    {
        float kmh = car.SpeedKmh;
        if (car.Grounded && kmh > cfg.nitroDriftMinKmh && Mathf.Abs(car.SlipAngleDeg) > cfg.nitroDriftSlipDeg)
            Tank += cfg.nitroDriftRefill * dt;
        if (kmh > 30f && Drafting()) Tank += cfg.nitroDraftRefill * dt;
        if (racer)
        {
            int pos = racer.Position;
            if (lastPosition > 0 && pos > 0 && pos < lastPosition && manager && manager.State == RaceState.Running)
            { Tank += cfg.nitroOvertakeBonus * (lastPosition - pos); Overtakes += lastPosition - pos; }
            lastPosition = pos;
            float L = tracker && tracker.path ? tracker.path.Length : 0f;
            if (L > 1f && racer.Progress > 0f)
            {
                int sec = Mathf.FloorToInt(racer.Progress / (L / 3f));
                if (sectorIndex == int.MinValue) sectorIndex = sec;
                else if (sec > sectorIndex)
                {
                    if (!wallHitThisSector) { Tank += cfg.nitroCleanSectorBonus; CleanSectors++; }
                    sectorIndex = sec; wallHitThisSector = false;
                }
            }
        }
        Tank = Mathf.Clamp01(Tank);
    }

    bool Drafting()
    {
        Vector3 p = transform.position, f = transform.forward;
        float range2 = cfg.nitroDraftRange * cfg.nitroDraftRange, cosCone = Mathf.Cos(cfg.nitroDraftConeDeg * Mathf.Deg2Rad);
        for (int i = 0; i < others.Count; i++)
        {
            var o = others[i];
            if (!o) continue;
            Vector3 d = o.transform.position - p;
            float d2 = d.sqrMagnitude;
            if (d2 > range2 || d2 < 1f) continue;
            if (Vector3.Dot(d, f) / Mathf.Sqrt(d2) >= cosCone) return true;
        }
        return false;
    }

    void Update()
    {
        Boost01 = Mathf.MoveTowards(Boost01, Active ? 1f : 0f, Time.deltaTime * 5f);   // 0.2 s tween
        if (flames != null)
            for (int i = 0; i < flames.Length; i++)
            {
                var em = flames[i].emission;
                em.rateOverTime = Active ? 90f : 0f;
            }
        if (cones != null) UpdateCones();
        if (hiss)
        {
            float bus = AudioMix.Master * AudioMix.Sfx;
            hiss.volume = 0.35f * bus * Boost01;
            if (Active && !hiss.isPlaying) hiss.Play();
            else if (!Active && Boost01 <= 0f && hiss.isPlaying) hiss.Stop();
            if (Active && Boost01 < 0.25f && whoosh && !whoosh.isPlaying) whoosh.PlayOneShot(whooshClip, 0.7f * bus);
        }
    }

    void UpdateCones()
    {
        if (Active && !wasActive) popT = 0f;   // exhaust pop on ignition
        wasActive = Active;
        // flicker: new random length/width scale 0.8-1.2 every 1/30 s
        flickerT -= Time.deltaTime;
        if (flickerT <= 0f) { flickerT = 1f / 30f; flickerLen = UnityEngine.Random.Range(0.8f, 1.2f); flickerWide = UnityEngine.Random.Range(0.9f, 1.1f); }
        float b = Boost01;
        bool on = b > 0.01f;
        for (int i = 0; i < cones.Length; i++)
        {
            var r = coneRenderers[i];
            if (r.enabled != on) r.enabled = on;
            if (!on) continue;
            bool core = (i & 1) == 1;
            float len = (core ? 0.7f : 1.7f) * Mathf.Lerp(0.35f, 1f, b) * (core ? Mathf.Lerp(flickerLen, 1f, 0.5f) : flickerLen);
            float wide = (core ? 0.55f : 1f) * flickerWide;
            cones[i].localScale = new Vector3(wide, wide, len);
            r.GetPropertyBlock(coneMpb);
            coneMpb.SetFloat(BoostId, b);
            r.SetPropertyBlock(coneMpb);
        }
        if (popLight)
        {
            if (popT >= 0f)
            {
                popT += Time.deltaTime;
                float k = 1f - popT / PopDuration;
                popLight.enabled = k > 0f;
                popLight.intensity = 9f * Mathf.Max(0f, k);
                if (k <= 0f) popT = -1f;
            }
            else if (popLight.enabled) popLight.enabled = false;
        }
    }

    static Mesh QuadMesh()
    {
        if (quadMesh) return quadMesh;
        quadMesh = new Mesh
        {
            name = "Nitro Glow Quad",
            vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) },
            uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) },
            triangles = new[] { 0, 2, 1, 1, 2, 3 },
        };
        quadMesh.bounds = new Bounds(Vector3.zero, Vector3.one);
        return quadMesh;
    }

    void LateUpdate()
    {
        if (glows == null) return;
        bool on = Boost01 > 0.01f;
        var cam = on ? Camera.main : null;
        for (int i = 0; i < glows.Length; i++)
        {
            var r = glowRenderers[i];
            if (r.enabled != (on && cam)) r.enabled = on && cam;
            if (!r.enabled) continue;
            bool hot = (i & 1) == 1;
            var t = glows[i];
            Vector3 toCam = cam.transform.position - t.position;
            t.rotation = Quaternion.LookRotation(-toCam, cam.transform.up);
            // the glow is strongest seen from behind (looking down the pipe), smaller from the side
            float behind = Mathf.Clamp01(Vector3.Dot(toCam.normalized, -transform.forward) * 0.7f + 0.45f);
            float pop = popT >= 0f ? 1f + 0.8f * (1f - popT / PopDuration) : 1f;
            float sz = (hot ? 0.34f : 0.66f) * Boost01 * behind * pop * (hot ? flickerWide : flickerLen);
            t.localScale = new Vector3(sz, sz, sz);
        }
    }

    static Material ConeMaterial()
    {
        if (!coneMaterialLooked) { coneMaterial = Resources.Load<Material>("FX/NitroFlameCone"); coneMaterialLooked = true; }
        return coneMaterial;
    }

    // Open cone along +Z (nozzle at z 0, tip at z 1), flared like a jet plume: r = 0.075 at the nozzle, widest ~0.11 at
    // 30 %, closing to a point. UV.x around, UV.y along. Normals radial (the shader's facing term needs them).
    static Mesh ConeMesh()
    {
        if (coneMesh) return coneMesh;
        const int seg = 18, rings = 10;
        var v = new Vector3[(seg + 1) * (rings + 1)]; var n = new Vector3[v.Length]; var uv = new Vector2[v.Length];
        var tri = new int[seg * rings * 6];
        int k = 0;
        for (int j = 0; j <= rings; j++)
        {
            float t = j / (float)rings;
            float rad = Mathf.Lerp(0.075f, 0.11f, Mathf.Sin(Mathf.Min(t / 0.3f, 1f) * Mathf.PI * 0.5f)) * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
            for (int i = 0; i <= seg; i++, k++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                v[k] = dir * rad + Vector3.forward * t;
                n[k] = (dir + Vector3.forward * 0.45f).normalized;
                uv[k] = new Vector2(i / (float)seg, t);
            }
        }
        k = 0;
        for (int j = 0; j < rings; j++)
            for (int i = 0; i < seg; i++)
            {
                int a = j * (seg + 1) + i, b = a + seg + 1;
                tri[k++] = a; tri[k++] = b; tri[k++] = a + 1;
                tri[k++] = a + 1; tri[k++] = b; tri[k++] = b + 1;
            }
        coneMesh = new Mesh { name = "Nitro Flame Cone", vertices = v, normals = n, uv = uv, triangles = tri };
        coneMesh.bounds = new Bounds(new Vector3(0f, 0f, 0.6f), new Vector3(0.5f, 0.5f, 1.6f));   // x len scale (<= 2.1) via the transform
        return coneMesh;
    }

    void BuildCones(Material mat)
    {
        coneMpb = new MaterialPropertyBlock();
        cones = new Transform[tailpipes.Length * 2];
        coneRenderers = new Renderer[cones.Length];
        for (int i = 0; i < cones.Length; i++)
        {
            bool core = (i & 1) == 1;
            var go = new GameObject(core ? "Nitro Flame Core " + (i / 2) : "Nitro Flame " + (i / 2), typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = tailpipes[i / 2];
            go.transform.localRotation = Quaternion.LookRotation(Vector3.back);
            go.GetComponent<MeshFilter>().sharedMesh = ConeMesh();
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.GetPropertyBlock(coneMpb);
            coneMpb.SetFloat(SeedId, i * 0.271f + (GetInstanceID() & 255) * 0.013f);
            coneMpb.SetFloat(BoostId, 0f);
            coneMpb.SetFloat(CoreMixId, core ? 1f : 0f);
            r.SetPropertyBlock(coneMpb);
            r.enabled = false;
            cones[i] = go.transform;
            coneRenderers[i] = r;
        }
        var gm = FxRes.SparkEmber;
        if (gm)
        {
            glows = new Transform[tailpipes.Length * 2];
            glowRenderers = new Renderer[glows.Length];
            for (int i = 0; i < glows.Length; i++)
            {
                bool hot = (i & 1) == 1;
                var go = new GameObject(hot ? "Nitro Glow Core " + (i / 2) : "Nitro Glow Halo " + (i / 2), typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.transform.localPosition = tailpipes[i / 2] + Vector3.back * (hot ? 0.06f : 0.12f);
                go.GetComponent<MeshFilter>().sharedMesh = QuadMesh();
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = gm;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor(BaseColorId, hot ? new Color(0.7f, 1.0f, 3.2f, 1f) : new Color(2.2f, 0.75f, 0.2f, 0.7f));
                r.SetPropertyBlock(mpb);
                r.enabled = false;
                glows[i] = go.transform; glowRenderers[i] = r;
            }
        }
        // exhaust-pop flash: one small point light between the pipes, off except for 0.14 s on ignition
        var lg = new GameObject("Nitro Pop Light");
        lg.transform.SetParent(transform, false);
        Vector3 mid = Vector3.zero; foreach (var p in tailpipes) mid += p; mid /= Mathf.Max(1, tailpipes.Length);
        lg.transform.localPosition = mid + Vector3.back * 0.35f;
        popLight = lg.AddComponent<Light>();
        popLight.type = LightType.Point; popLight.range = 4.5f; popLight.color = new Color(1f, 0.62f, 0.32f);
        popLight.shadows = LightShadows.None; popLight.renderMode = LightRenderMode.ForcePixel; popLight.enabled = false;
    }

    // ---- exhaust flames: B01 cone meshes (above); legacy fallback: 2 cone emitters, ZimYellow core → MbCurbRed ----
    void BuildFlames()
    {
        if (!flameMaterial) return;
        var cm = ConeMaterial();
        if (cm) { BuildCones(cm); return; }
        flames = new ParticleSystem[tailpipes.Length];
        for (int i = 0; i < tailpipes.Length; i++)
        {
            var go = new GameObject("Nitro Flame " + i);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = tailpipes[i];
            go.transform.localRotation = Quaternion.LookRotation(Vector3.back);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f; main.loop = true; main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
            main.startColor = Palette.ZimYellow;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 40;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 6f; shape.radius = 0.04f;
            var em = ps.emission; em.rateOverTime = 0f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Palette.ZimYellow, 0f), new GradientColorKey(Palette.Mbare.CurbRed, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1f, 1, 0.3f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = flameMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
            flames[i] = ps;
        }
    }

    void BuildAudio()
    {
        if (!whooshClip) whooshClip = SynthClips.Whoosh();
        if (!hissClip) hissClip = SynthClips.Hiss();
        var go = new GameObject("Nitro Audio");
        go.transform.SetParent(transform, false);
        whoosh = go.AddComponent<AudioSource>(); whoosh.playOnAwake = false; whoosh.spatialBlend = 0f;
        hiss = go.AddComponent<AudioSource>(); hiss.playOnAwake = false; hiss.loop = true; hiss.clip = hissClip; hiss.spatialBlend = 0f; hiss.volume = 0f;
    }
}
