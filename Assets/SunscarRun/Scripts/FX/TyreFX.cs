using UnityEngine;

// Tyre juice per car (GAME_DESIGN_PLAN §6.1). Trigger per wheel: grounded and (|sidewaysSlip| > 0.25 or
// |forwardSlip| > 0.45). Skid marks on any surface (colour = Surface.skidColor) through the shared SkidmarkManager;
// tyre smoke from each rear wheel on asphalt (Surface.kicksDust == false); on dirt CarController's existing dust
// plume does the job. Pooled: one world-space ParticleSystem per rear wheel, made once. No per-frame allocation.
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
    static readonly System.Collections.Generic.Dictionary<Collider, Surface> surfaces = new System.Collections.Generic.Dictionary<Collider, Surface>();

    /// <summary>Wheels currently laying rubber (tests).</summary>
    public int SkiddingWheels { get; private set; }
    public float SmokeRate { get; private set; }

    /// <summary>Ends every open skid strip (D5 rewind / teleports), so the next mark does not bridge the jump.</summary>
    public void BreakMarks() { for (int i = 0; i < marking.Length; i++) marking[i] = false; }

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
        if (smokeMaterial) smoke = BuildSmoke();
    }

    ParticleSystem BuildSmoke()
    {
        var go = new GameObject("Tyre Smoke");
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
        main.startSize = 1.0f;
        main.startColor = Palette.WithAlpha(Palette.Mbare.Smoke, 0.4f);
        main.gravityModifier = -0.03f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.2f;
        var em = ps.emission; em.rateOverTime = 0f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1f, 1, 3.5f));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = smokeMaterial;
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
                    if (!marking[i])
                    {
                        Vector3 dir0 = rb.linearVelocity; if (dir0.sqrMagnitude < 0.01f) dir0 = transform.forward;
                        mgr.Edge(p, n, dir0, out lastL[i], out lastR[i]);
                        lastPoint[i] = p; marking[i] = true;
                    }
                    else
                    {
                        Vector3 d = p - lastPoint[i];
                        if (d.sqrMagnitude >= markStep * markStep)
                        {
                            Color c = s ? s.skidColor : Palette.WithAlpha(Palette.SkidRubber, 0.55f);
                            mgr.Add(lastL[i], lastR[i], p, n, d, c, 0.5f + 0.5f * slipAmt, out lastL[i], out lastR[i]);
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
                        var ep = new ParticleSystem.EmitParams { position = hit.point + Vector3.up * 0.25f, applyShapeToPosition = true };
                        smoke.Emit(ep, k);
                    }
                    smokeMax = Mathf.Max(smokeMax, rate);
                }
            }
            if (!on) marking[i] = false;
        }
        SkiddingWheels = skidding;
        SmokeRate = smokeMax;
    }

}
