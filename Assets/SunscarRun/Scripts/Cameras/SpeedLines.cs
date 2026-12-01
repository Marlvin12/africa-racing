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

    void Start()
    {
        if (!car) { var rm = FindFirstObjectByType<RaceManager>(); if (rm) car = rm.car; }
        if (!cam) cam = Camera.main;
        var p = CameraFeelProfile.OrDefault(profile);
        var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        supported = p.speedLines && !(rp && !string.IsNullOrEmpty(p.blurOffOnPipeline) && rp.name.Contains(p.blurOffOnPipeline));
        if (!cam || !material || !supported) return;
        var go = new GameObject("Speed Lines");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, 14f);
        go.transform.localRotation = Quaternion.identity;
        ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.playOnAwake = true; main.duration = 1f;
        main.startLifetime = 0.35f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
        Color c = Palette.SunLight; c.a = p.speedLineAlpha;
        main.startColor = c;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 120;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 0f; shape.radius = 9f;
        shape.radiusThickness = 0.38f; shape.scale = new Vector3(1.75f, 1f, 1f); shape.length = 0.5f;
        baseColor = c;
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f); vel.y = new ParticleSystem.MinMaxCurve(0f); vel.z = new ParticleSystem.MinMaxCurve(-40f);
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var em = ps.emission; em.rateOverTime = 0f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0f; r.lengthScale = 8f;
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        ps.Play();
    }

    void LateUpdate()
    {
        if (!ps) return;
        var p = CameraFeelProfile.OrDefault(profile);
        float rate = 0f;
        if (car && CameraFeelProfile.SpeedFx && Time.timeScale > 0f && !RewindSystem.Scrubbing)
        {
            rate = p.speedLineRate.Evaluate(car.Speed01);
            if (car.Nitro && car.Nitro.Boost01 > 0f) rate = Mathf.Lerp(rate, p.speedLineNitroRate, car.Nitro.Boost01);
        }
        Rate = rate;
        var em = ps.emission; em.rateOverTime = rate;
        if (car)
        {
            var main = ps.main;
            Color c = baseColor; c.a = Mathf.Min(0.85f, baseColor.a * Mathf.Lerp(1f, 2f, Mathf.InverseLerp(160f, 200f, car.SpeedKmh)));
            main.startColor = c;
        }
    }
}
