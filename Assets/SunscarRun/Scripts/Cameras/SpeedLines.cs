using UnityEngine;

// D4 speed lines (GAME_DESIGN_PLAN §6.4): one ParticleSystem parented to the rendering camera, a 12 × 7 × 1 box at z +14
// shooting stretched billboards at −40 m/s toward the lens. Rate by speed01 from the profile (0 under 0.75, 60/s at top
// speed, nitro rate while boosting), alpha ≤ speedLineAlpha, colour MbSunLight-ish (Palette.SunLight). Built once in Awake;
// per frame only the emission rate changes. Off with the Speed FX setting, during rewind scrubbing, and on the
// pipeline named by profile.blurOffOnPipeline (mobile). Needs an additive/alpha particle material (BuildScene passes the
// existing smoke or flame material family; without one the system is not built).
[AddComponentMenu("Sunscar Run/Speed Lines")]
// B16 (A117): the lines spawn on an elliptical band at the frame edge (cone base, inner 62 % empty) so they never cross
// the car or the screen centre, and their alpha doubles from 160 to 200 km/h (cap 0.85).
public class SpeedLines : MonoBehaviour
{
    public CameraFeelProfile profile;
    public CarController car;
    public Material material;
    [Tooltip("Camera to parent to (Main Camera when empty)")]
    public Camera cam;

    public float Rate { get; private set; }
    public ParticleSystem System => ps;

    ParticleSystem ps;
    bool supported = true;
    Color baseColor;

    // B18a (A117, R10 send-back): the B16 band sat mostly outside the frame (an ellipse of radius 9 at z 14 is wider than a
    // 60° frustum) and the rate keyed on Speed01 ≥ 0.75, so at 212 km/h only 2-3 specks showed. Now: the band is fitted
    // to the camera's real frustum at 2.6 m (inner 55 % empty), the rate keys on km/h (0 under 160, 90/s at 180, 230/s at 220+),
    // each line is a long streak (≈ 8-15 % of the screen height), alpha 0.3 → 0.55 from 160 to 210 km/h, and a second,
    // alpha-blended dark set on the upper arc reads over a bright sky where the additive lines vanish.
    ParticleSystem dark;
    Material darkMat;
    public ParticleSystem DarkSystem => dark;
    // 2.6 m in front of the lens: at 18 m the lower/side band sat under the road and inside the walls and was depth-culled
    // (URP particle shaders have no ZTest switch); sizes and speeds scale with Z so the on-screen look is the same.
    const float Z = 2.6f, K = Z / 18f;

    void Start()
    {
        if (!car) { var rm = FindFirstObjectByType<RaceManager>(); if (rm) car = rm.car; }
        if (!cam) cam = Camera.main;
        var p = CameraFeelProfile.OrDefault(profile);
        var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        supported = p.speedLines && !(rp && !string.IsNullOrEmpty(p.blurOffOnPipeline) && rp.name.Contains(p.blurOffOnPipeline));
        if (!cam || !material || !supported) return;
        Color c = Palette.SunLight; c.a = Mathf.Max(0.3f, p.speedLineAlpha);
        baseColor = c;
        ps = Build("Speed Lines", material, c, 360f, 0f, 200);
        darkMat = new Material(material) { name = "SpeedLineDark (runtime)" };
        darkMat.SetFloat("_Blend", 0f);
        darkMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        darkMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        darkMat.SetColor("_BaseColor", Color.white);
        dark = Build("Speed Lines Dark", darkMat, new Color(0.22f, 0.2f, 0.18f, 0.45f), 140f, 20f, 60);
    }

    ParticleSystem Build(string name, Material mat, Color c, float arc, float arcStartDeg, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Z);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, arcStartDeg);
        var s = go.AddComponent<ParticleSystem>();
        s.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = s.main;
        main.loop = true; main.playOnAwake = true; main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.28f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.16f * K, 0.26f * K);
        main.startColor = c;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = max;
        float halfH = Z * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        var shape = s.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 0f; shape.radius = halfH * 0.98f;
        shape.radiusThickness = 0.45f; shape.scale = new Vector3(Mathf.Max(1f, cam.aspect), 1f, 1f); shape.length = 0.5f;
        shape.arc = arc;
        var vel = s.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
        // radial (outward in the frame) + toward the lens: a line moving straight at the camera stretches along the view ray
        // and collapses to a dot on screen (the B16 "specks"); the radial part gives each streak its on-screen length.
        vel.x = new ParticleSystem.MinMaxCurve(0f); vel.y = new ParticleSystem.MinMaxCurve(0f); vel.z = new ParticleSystem.MinMaxCurve(-30f * K);
        vel.radial = new ParticleSystem.MinMaxCurve(22f * K, 34f * K);
        var col = s.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var em = s.emission; em.rateOverTime = 0f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.055f; r.lengthScale = 4f;   // ≈ 2.2-2.8 m streak at 12-18 m ≈ 8-15 % of the frame height
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        s.Play();
        return s;
    }

    void OnDestroy() { if (darkMat) Destroy(darkMat); }

    void LateUpdate()
    {
        if (!ps) return;
        var p = CameraFeelProfile.OrDefault(profile);
        float rate = 0f, kmh = car ? car.SpeedKmh : 0f;
        if (car && CameraFeelProfile.SpeedFx && Time.timeScale > 0f && !RewindSystem.Scrubbing)
        {
            float kmhRate = kmh < 160f ? 0f : kmh < 180f ? Mathf.Lerp(0f, 90f, (kmh - 160f) / 20f) : Mathf.Lerp(90f, 230f, Mathf.InverseLerp(180f, 220f, kmh));
            rate = Mathf.Max(p.speedLineRate.Evaluate(car.Speed01), kmhRate);
            if (car.Nitro && car.Nitro.Boost01 > 0f) rate = Mathf.Lerp(rate, Mathf.Max(rate, p.speedLineNitroRate), car.Nitro.Boost01);
        }
        Rate = rate;
        var em = ps.emission; em.rateOverTime = rate;
        if (dark) { var de = dark.emission; de.rateOverTime = rate * 0.3f; }
        if (car)
        {
            var main = ps.main;
            Color c = baseColor; c.a = Mathf.Lerp(baseColor.a, 0.7f, Mathf.InverseLerp(160f, 210f, kmh));
            main.startColor = c;
        }
    }
}
