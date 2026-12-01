using UnityEngine;

// Tyre juice per car (GAME_DESIGN_PLAN §6.1). Trigger per wheel: grounded and (|sidewaysSlip| > 0.25 or
// |forwardSlip| > 0.45). Skid marks on any surface (colour = Surface.skidColor) through the shared SkidmarkManager;
// tyre smoke from each rear wheel on asphalt (Surface.kicksDust == false); on dirt CarController's existing dust
// plume does the job. Pooled: one world-space ParticleSystem per rear wheel, made once. No per-frame allocation.
// B16 (A113-A115): smoke and dust use the F5 4×4 flipbook (FxRes.Smoke, soft particles): smoke white-grey with lift and
// lateral spread on drift; the car's dust plume tinted per track/surface, larger and longer-lived with speed, raised to
// the rear, plus a grit roost on dirt. Skid strips fade in/out over their end quads; width follows slip. Particle caps:
// smoke 160, dust 150, grit 90 per car.
[RequireComponent(typeof(CarController))]
public class TyreFX : MonoBehaviour
{
    public Material smokeMaterial;
    public float sideSlip = 0.25f, forwardSlip = 0.45f;
    public float markStep = 0.25f;
    public float maxSmokeRate = 60f;

    CarController car;
    Rigidbody rb;
    readonly bool[] marking = new bool[4];
    readonly Vector3[] lastPoint = new Vector3[4], lastL = new Vector3[4], lastR = new Vector3[4];
    ParticleSystem smoke;   // one world-space system per car (one batch); both rear wheels Emit into it
    readonly float[] smokeAcc = new float[2];
    ParticleSystem grit;
    float gritAcc;
    Color dustBase;
    readonly int[] stripQuads = new int[4];
    readonly int[] lastQuad = { -1, -1, -1, -1 }, prevQuad = { -1, -1, -1, -1 };
    static readonly System.Collections.Generic.Dictionary<Collider, Surface> surfaces = new System.Collections.Generic.Dictionary<Collider, Surface>();

    /// <summary>Wheels currently laying rubber (tests).</summary>
    public int SkiddingWheels { get; private set; }
    public float SmokeRate { get; private set; }

    /// <summary>Ends every open skid strip (D5 rewind / teleports), so the next mark does not bridge the jump.</summary>
    public void BreakMarks() { for (int i = 0; i < marking.Length; i++) EndMark(i); }

    void EndMark(int i)
    {
        if (marking[i] && SkidmarkManager.Instance) SkidmarkManager.Instance.FadeEnd(lastQuad[i], prevQuad[i]);
        marking[i] = false; stripQuads[i] = 0; lastQuad[i] = prevQuad[i] = -1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache()
    {
        surfaces.Clear();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoad;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoad;
    }
    static void OnLoad(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => surfaces.Clear();

    static Surface SurfaceOf(Collider c)
    {
        if (!surfaces.TryGetValue(c, out var s)) { s = c.GetComponentInParent<Surface>(); surfaces[c] = s; }
        return s;
    }

    void Awake()
    {
        car = GetComponent<CarController>();
        rb = GetComponent<Rigidbody>();
        if (FxRes.Smoke) smokeMaterial = FxRes.Smoke;
        if (smokeMaterial) smoke = BuildSmoke();
        dustBase = FxRes.TrackDust(gameObject.scene.name);
        if (car.dust && FxRes.Smoke) SetupDust(car.dust);
    }

    // B16 (A113): re-dresses the scene-built dust plume (CarController drives its rate) and adds the grit roost.
    void SetupDust(ParticleSystem d)
    {
        d.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var t = d.transform; var lp = t.localPosition; lp.y = 0.75f; t.localPosition = lp;
        var main = d.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2.0f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.04f;   // the plume rises off the road instead of lying on it as flat smudges
        main.maxParticles = 150;
        main.startColor = Palette.WithAlpha(dustBase, 0.5f);
        var shape = d.shape; shape.shapeType = ParticleSystemShapeType.Box; var sc = shape.scale; sc.y = 0.3f; shape.scale = sc;
        var inh = d.inheritVelocity; inh.enabled = true; inh.mode = ParticleSystemInheritVelocityMode.Initial; inh.curveMultiplier = 0.55f;
        var dl = d.limitVelocityOverLifetime; dl.enabled = true; dl.limit = 60f; dl.drag = 1.1f; dl.multiplyDragByParticleSize = false;
        var vel = d.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f); vel.y = new ParticleSystem.MinMaxCurve(0.5f, 1.4f); vel.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
        var col = d.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.92f, 0.9f, 0.88f), 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.55f, 0.55f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sol = d.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.9f));
        var rot = d.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
        FxRes.Flipbook(d);
        var r = d.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = FxRes.Smoke; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        r.maxParticleSize = 0.6f;   // overdraw cap: a puff never covers more than 60 % of the screen height
        d.Play();
        if (FxRes.Grit) grit = BuildGrit();
    }

    ParticleSystem BuildGrit()
    {
        var go = new GameObject("Grit Roost");
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
        main.gravityModifier = 1.3f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 90;
        var em = ps.emission; em.rateOverTime = 0f;
        var shape = ps.shape; shape.enabled = false;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.03f; r.lengthScale = 1.6f;
        r.sharedMaterial = FxRes.Grit; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    ParticleSystem BuildSmoke()
    {
        var go = new GameObject("Tyre Smoke");
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.86f, 0.86f, 0.87f, 0.55f);
        main.gravityModifier = -0.07f;   // lift
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 160;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.2f;
        var em = ps.emission; em.rateOverTime = 0f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.9f, 0.9f, 0.92f), 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 0.7f, 1, 3.4f));
        var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
        var drag = ps.limitVelocityOverLifetime; drag.enabled = true; drag.limit = 50f; drag.drag = 1.2f; drag.multiplyDragByParticleSize = false;
        if (smokeMaterial == FxRes.Smoke) FxRes.Flipbook(ps);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = smokeMaterial; r.maxParticleSize = 1.5f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    void Update()
    {
        var mgr = SkidmarkManager.Instance;
        int skidding = 0; float smokeMax = 0f;
        for (int i = 0; i < 4; i++)
        {
            var w = car.wheels[i];
            bool on = false; float slipAmt = 0f;
            Surface s = null;
            if (w && w.GetGroundHit(out var hit))
            {
                float ss = Mathf.Abs(hit.sidewaysSlip), fs = Mathf.Abs(hit.forwardSlip);
                on = (ss > sideSlip || fs > forwardSlip) && Mathf.Abs(car.Speed) > 1.5f;
                slipAmt = Mathf.Clamp01(Mathf.Max(Mathf.InverseLerp(sideSlip, 0.8f, ss), Mathf.InverseLerp(forwardSlip, 1f, fs)));
                s = SurfaceOf(hit.collider);
                if (on && mgr)
                {
                    Vector3 p = hit.point, n = hit.normal;
                    float wScale = Mathf.Lerp(0.75f, 1.15f, slipAmt);   // width by slip
                    if (!marking[i])
                    {
                        Vector3 dir0 = rb.linearVelocity; if (dir0.sqrMagnitude < 0.01f) dir0 = transform.forward;
                        mgr.Edge(p, n, dir0, wScale, out lastL[i], out lastR[i]);
                        lastPoint[i] = p; marking[i] = true; stripQuads[i] = 0;
                    }
                    else
                    {
                        Vector3 d = p - lastPoint[i];
                        if (d.sqrMagnitude >= markStep * markStep)
                        {
                            Color c = s ? s.skidColor : Palette.WithAlpha(Palette.SkidRubber, 0.55f);
                            if (s && !s.kicksDust) { float a = c.a; c = Color.Lerp(c, Palette.SkidRubber, 0.55f); c.a = a; }   // tar: mostly rubber, a hint of the track's dust
                            // faded start: the first three quads ramp 0 → 1
                            float a0 = Mathf.Min(1f, stripQuads[i] / 3f), a1 = Mathf.Min(1f, (stripQuads[i] + 1) / 3f);
                            prevQuad[i] = lastQuad[i];
                            lastQuad[i] = mgr.Add(lastL[i], lastR[i], p, n, d, c, 0.45f + 0.55f * slipAmt, wScale, a0, a1, out lastL[i], out lastR[i]);
                            stripQuads[i]++;
                            lastPoint[i] = p;
                        }
                    }
                    skidding++;
                }
                if (i >= 2 && smoke)
                {
                    bool asphalt = s == null || !s.kicksDust;
                    float rate = on && asphalt ? maxSmokeRate * Mathf.Max(0.25f, slipAmt) : 0f;
                    smokeAcc[i - 2] += rate * Time.deltaTime;
                    int k = (int)smokeAcc[i - 2];
                    if (k > 0)
                    {
                        smokeAcc[i - 2] -= k;
                        // lateral spread on drift: puffs carry part of the car's sideways velocity plus a little lift
                        Vector3 lat = Vector3.Project(rb.linearVelocity, transform.right) * 0.35f + rb.linearVelocity * 0.2f;
                        for (int e = 0; e < k; e++)
                        {
                            var ep = new ParticleSystem.EmitParams
                            {
                                position = hit.point + Vector3.up * 0.3f, applyShapeToPosition = true,
                                velocity = lat + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0.4f, 1.1f), Random.Range(-0.6f, 0.6f)),
                            };
                            smoke.Emit(ep, 1);
                        }
                    }
                    smokeMax = Mathf.Max(smokeMax, rate);
                }
            }
            if (!on && marking[i]) EndMark(i);
        }
        SkiddingWheels = skidding;
        SmokeRate = smokeMax;
        UpdateDust();
    }

    // Dust plume look by speed and surface (the rate stays CarController's); grit roost on dirt above ~35 km/h.
    void UpdateDust()
    {
        var d = car.dust;
        if (!d || !grit) return;
        float s01 = car.Speed01;
        var main = d.main;
        float kmh = car.SpeedKmh;
        // B18a (A113, R10 send-back): above 120 km/h the plume grows ×1.3 and gets denser, and it inherits MORE of the car's
        // velocity with less drag, so in world space it trails 2-3 car lengths behind the car instead of being left behind
        // the chase camera within a tenth of a second at 50 m/s (why the 181 km/h frame showed no plume).
        float hi = Mathf.InverseLerp(120f, 180f, kmh);
        main.startSizeMultiplier = Mathf.Lerp(0.75f, 1.6f, s01) * Mathf.Lerp(1f, 1.3f, hi);
        main.startLifetimeMultiplier = Mathf.Lerp(0.8f, 1.45f, s01);
        var inh = d.inheritVelocity; inh.curveMultiplier = Mathf.Lerp(0.55f, 0.8f, hi);
        var lim = d.limitVelocityOverLifetime; lim.drag = 1.1f * Mathf.Pow(0.027f, hi);   // drag is ×velocity (quadratic): 1.1 at 44 m/s stopped a puff in ~0.2 s
        float rk = Mathf.Lerp(1f, 1.8f, hi); var rise = d.velocityOverLifetime; rise.y = new ParticleSystem.MinMaxCurve(0.5f * rk, 1.4f * rk);
        float sk = Mathf.Lerp(0.8f, 2.4f, hi); rise.x = new ParticleSystem.MinMaxCurve(-sk, sk); rise.z = new ParticleSystem.MinMaxCurve(-sk, sk);   // billows wider than the car at speed   // a rising plume, not a smear on the sand
        var surf = car.LastSurface;
        Color c = dustBase;
        if (surf && surf.grip < 0.65f) c = Color.Lerp(c, new Color(0.56f, 0.53f, 0.40f), 0.35f);   // grass / scrub verge
        // On pale ground the plume was the same colour as the sand: shade it darker and greyer than the ground (more at speed).
        float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
        if (lum > 0.5f)
        {
            var shade = new Color(lum * 0.58f, lum * 0.55f, lum * 0.5f);
            c = Color.Lerp(c, shade, Mathf.Lerp(0.35f, 0.55f, hi));
        }
        main.startColor = Palette.WithAlpha(c, Mathf.Lerp(0.6f, 0.85f, hi));
        bool dusty = car.Grounded && (surf == null || surf.kicksDust);
        float rate = dusty && kmh > 35f ? Mathf.Lerp(10f, 55f, s01) * (car.Drifting ? 1.6f : 1f) : 0f;
        gritAcc += rate * Time.deltaTime;
        int n = (int)gritAcc;
        if (n <= 0) return;
        gritAcc -= n;
        Vector3 back = -transform.forward, up = transform.up, right = transform.right;
        Vector3 v0 = rb.linearVelocity;
        Color gc = c * 0.55f; gc.a = 1f;
        for (int e = 0; e < n; e++)
        {
            float side = (e & 1) == 0 ? -0.75f : 0.75f;
            var ep = new ParticleSystem.EmitParams
            {
                position = transform.position + right * side + back * 1.9f + up * 0.25f,
                velocity = v0 * 0.55f + back * Random.Range(2f, 5f) + up * Random.Range(2.5f, 5f) + right * (side * Random.Range(0.5f, 2.5f)),
                startColor = gc,
            };
            grit.Emit(ep, 1);
        }
    }

}
