using Unity.Cinemachine;
using UnityEngine;

// Impacts (GAME_DESIGN_PLAN §6.2). Barrier (any non-car contact whose normal is mostly horizontal) above 6 m/s:
// 20-40 sparks at the contact, plus 80/s while scraping above 8 m/s. Car-to-car above 4 m/s: sparks x 0.5, thud,
// shake x 0.5. Shake (player only, through the CinemachineImpulseSource on the car and the listeners on the race
// cameras): amplitude clamp01((v_n - 3) / 25) x 0.7, 0.25 s. Thud / scrape tones are pre-baked (SynthClips).
[RequireComponent(typeof(CarController))]
public class ImpactFX : MonoBehaviour
{
    [Tooltip("Spark material (additive, HDR x3 tint so sparks clear the bloom threshold)")]
    public Material sparkMaterial;
    [Tooltip("Player only: camera shake + 2D audio")]
    public CinemachineImpulseSource impulse;
    public bool playAudio;
    public float barrierMinSpeed = 6f, carMinSpeed = 4f, scrapeMinSpeed = 8f;

    public int LastImpactFrame { get; private set; } = -1;
    public int LastImpulseFrame { get; private set; } = -1;
    public float LastImpulseAmplitude { get; private set; }
    public float LastNormalSpeed { get; private set; }
    public int SparksEmitted { get; private set; }
    /// <summary>Time.time of the last v_n > 15 m/s hit (HUD speed-text shake).</summary>
    public float LastBigHitTime { get; private set; } = -10f;

    CarController car;
    Rigidbody rb;
    NitroSystem nitro;
    ParticleSystem sparks, embers;
    AudioSource oneShot, scrape;
    static AudioClip concreteClip, carClip, scrapeClip;
    float scrapeAcc, scrapeTarget, lastThud = -1f;
    int scrapeFrame = -1;

    void Awake()
    {
        car = GetComponent<CarController>();
        rb = GetComponent<Rigidbody>();
        nitro = GetComponent<NitroSystem>();
        if (FxRes.SparkStreak) sparkMaterial = FxRes.SparkStreak;
        if (sparkMaterial) sparks = BuildSparks();
        if (FxRes.SparkEmber) embers = BuildEmbers();
        if (impulse)
        {
            var d = impulse.ImpulseDefinition;
            d.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            d.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            d.ImpulseDuration = 0.25f;
            impulse.ImpulseDefinition = d;
            impulse.DefaultVelocity = new Vector3(0.6f, -1f, 0f);
        }
        if (playAudio)
        {
            if (!concreteClip) { concreteClip = SynthClips.ImpactConcrete(); carClip = SynthClips.ImpactCar(); scrapeClip = SynthClips.ScrapeLoop(); }
            var go = new GameObject("Impact Audio");
            go.transform.SetParent(transform, false);
            oneShot = go.AddComponent<AudioSource>(); oneShot.playOnAwake = false; oneShot.spatialBlend = 0f;
            scrape = go.AddComponent<AudioSource>(); scrape.playOnAwake = false; scrape.loop = true; scrape.clip = scrapeClip; scrape.spatialBlend = 0f; scrape.volume = 0f;
        }
    }

    ParticleSystem BuildSparks()
    {
        var go = new GameObject("Sparks");
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 10f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.12f);
        main.startColor = new Color(1f, 0.5f, 0.18f);   // orange after ACES (the streak texture is warm yellow)
        main.gravityModifier = 1.6f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Hemisphere; shape.radius = 0.05f;
        var em = ps.emission; em.rateOverTime = 0f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Palette.SparkHot, 0f), new GradientColorKey(Palette.SparkCool, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        // B16 (A116): short streaks (≈0.25-0.6 m at speed) instead of long single lines
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.012f; r.lengthScale = 1.5f; r.maxParticleSize = 0.035f;
        r.sharedMaterial = sparkMaterial;
        var shape2 = ps.shape; shape2.shapeType = ParticleSystemShapeType.Cone; shape2.angle = 55f; shape2.radius = 0.08f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    // B16 (A116): 3-5 glowing embers per burst that fall and bounce off the road (world collision, low quality, ≤ 24 alive).
    ParticleSystem BuildEmbers()
    {
        var go = new GameObject("Embers");
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.12f);
        main.startColor = Palette.SparkHot;
        main.gravityModifier = 1.6f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 24;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 40f; shape.radius = 0.05f;
        var em = ps.emission; em.rateOverTime = 0f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Palette.SparkHot, 0.3f), new GradientColorKey(Palette.SparkCool, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.4f));
        var c = ps.collision; c.enabled = true; c.type = ParticleSystemCollisionType.World; c.mode = ParticleSystemCollisionMode.Collision3D;
        c.quality = ParticleSystemCollisionQuality.Low; c.bounce = new ParticleSystem.MinMaxCurve(0.35f, 0.55f); c.dampen = 0.25f;
        c.lifetimeLoss = 0.15f; c.radiusScale = 0.5f; c.maxCollisionShapes = 8; c.enableDynamicColliders = false;
        c.collidesWith = ~(1 << 2);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = FxRes.SparkEmber; r.maxParticleSize = 0.06f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    static bool IsCar(Collision c, out CarController other)
    {
        other = c.rigidbody ? c.rigidbody.GetComponent<CarController>() : null;
        return other;
    }

    // B18a (A116, R10 send-back): the B16 cone (55°, 4-10 m/s along the contact normal) sprayed streaks 20-50 m out and up
    // over the stands. Each spark now gets an explicit velocity: 80 % of the car's along-wall velocity plus a 2.5-7 m/s
    // backward fan (≤ 35° spread), ≤ 3 m/s up, a small push off the wall, gravity ×1.6 and 0.10-0.26 s life, so the spray
    // stays a short fan trailing from the contact along the ground and the barrier face.
    void Burst(Vector3 point, Vector3 normal, int count)
    {
        if (!sparks || count <= 0) return;
        // No sparks within 1.5 m of the camera: one stretched spark streaks across the whole lens (R2.5).
        var cam = Camera.main;
        if (cam && (cam.transform.position - point).sqrMagnitude < 2.25f) return;
        Vector3 n = normal; n.y = 0f; if (n.sqrMagnitude < 1e-4f) n = -transform.right; n.Normalize();
        Vector3 v = rb ? rb.linearVelocity : Vector3.zero;
        Vector3 along = Vector3.ProjectOnPlane(v, n); along.y = 0f;
        float vt = along.magnitude;
        Vector3 dir = vt > 0.5f ? along / vt : Vector3.Cross(n, Vector3.up);
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        // world velocity = 80 % of the car's along-wall velocity (not the full car velocity) + a short backward fan relative
        // to the car: on screen the streaks trail back from the contact for 2-4 m instead of racing past the chase camera
        Vector3 carPart = dir * (vt * 0.8f);
        var ep = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            float yaw = Random.Range(-35f, 35f) * Mathf.Deg2Rad;
            Vector3 d = -dir * Mathf.Cos(yaw) + side * Mathf.Sin(yaw);
            ep.position = point + Vector3.up * Random.Range(-0.05f, 0.1f);
            ep.velocity = carPart + d * Random.Range(2.5f, 7f) + n * Random.Range(0.3f, 1.4f) + Vector3.up * Random.Range(0.2f, 3f);
            ep.startLifetime = Random.Range(0.1f, 0.26f);
            sparks.Emit(ep, 1);
        }
        SparksEmitted += count;
        if (embers && (count >= 8 || Random.value < 0.06f))
        {
            int k = Random.Range(3, 6);
            for (int i = 0; i < k; i++)
            {
                ep.position = point + n * 0.05f;
                ep.velocity = carPart * Random.Range(0.6f, 0.8f) + n * Random.Range(0.5f, 1.8f) + Vector3.up * Random.Range(0.8f, 2.6f);
                ep.startLifetime = Random.Range(0.6f, 1f);
                embers.Emit(ep, 1);
            }
        }
    }

    void OnCollisionEnter(Collision c)
    {
        if (c.contactCount == 0) return;
        var cp = c.GetContact(0);
        bool isCar = IsCar(c, out _);
        if (!isCar && Mathf.Abs(cp.normal.y) > 0.6f) return;   // ground / curb tops
        Vector3 rel = c.relativeVelocity;
        float vn = Mathf.Abs(Vector3.Dot(rel, cp.normal));
        float v = rel.magnitude;
        float min = isCar ? carMinSpeed : barrierMinSpeed;
        if (v < min) return;
        if (!isCar && nitro) nitro.NotifyWallHit();
        LastImpactFrame = Time.frameCount;
        LastNormalSpeed = vn;
        float k = isCar ? 0.5f : 1f;
        int n = Mathf.RoundToInt(Mathf.Lerp(20f, 40f, Mathf.Clamp01((v - min) / 20f)) * k);
        Burst(cp.point, cp.normal, n);
        float amp = Mathf.Clamp01((vn - 3f) / 25f) * 0.7f * k;
        if (impulse && amp > 0.001f && GameSettings.ShakeOn)   // Settings → Display → Camera shake
        {
            impulse.GenerateImpulseWithForce(amp);
            LastImpulseFrame = Time.frameCount; LastImpulseAmplitude = amp;
        }
        if (vn > 15f) LastBigHitTime = Time.time;
        if (oneShot && Time.time - lastThud > 0.08f)
        {
            lastThud = Time.time;
            float vol = Mathf.Clamp01(0.25f + vn / 20f) * AudioMix.Master * AudioMix.Sfx;
            oneShot.pitch = isCar ? 1f : Random.Range(0.92f, 1.08f);
            oneShot.PlayOneShot(isCar ? carClip : concreteClip, vol);
        }
    }

    void OnCollisionStay(Collision c)
    {
        if (c.contactCount == 0) return;
        var cp = c.GetContact(0);
        bool isCar = IsCar(c, out _);
        if (!isCar && Mathf.Abs(cp.normal.y) > 0.6f) return;
        Vector3 rel = c.relativeVelocity;
        float tangential = Vector3.ProjectOnPlane(rel, cp.normal).magnitude;
        if (!isCar && nitro) nitro.NotifyWallHit();
        if (tangential < scrapeMinSpeed) return;
        scrapeAcc += 140f * (isCar ? 0.5f : 1f) * Time.fixedDeltaTime;   // B16: 80 → 140/s, max 200 alive
        int n = (int)scrapeAcc;
        if (n > 0) { scrapeAcc -= n; Burst(cp.point, cp.normal, n); }
        scrapeTarget = Mathf.Max(scrapeTarget, Mathf.Clamp01(tangential / 30f));
        scrapeFrame = Time.frameCount;
    }

    void Update()
    {
        if (!scrape) return;
        if (Time.frameCount - scrapeFrame > 2) scrapeTarget = 0f;
        float target = scrapeTarget * 0.6f * AudioMix.Master * AudioMix.Sfx;
        scrape.volume = Mathf.MoveTowards(scrape.volume, target, Time.deltaTime * 4f);
        if (scrape.volume > 0.001f && !scrape.isPlaying) scrape.Play();
        else if (scrape.volume <= 0.001f && scrape.isPlaying) scrape.Stop();
    }
}
