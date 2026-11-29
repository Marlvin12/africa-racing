using UnityEngine;

// D4 camera and speed feel: every tunable in one asset (BuildScene writes ScriptableObjects/CameraFeel.asset only when it is
// missing, so hand tuning survives rebuilds). Curves are keyed by speed in km/h. Read by ChaseCamFeel, CameraSpeedNoise,
// SpeedBlurVolume and SpeedLines. Defaults follow GAME_DESIGN_PLAN §5 / §6.4 and RESEARCH_RACING_POLISH #4 / #7.
[CreateAssetMenu(menuName = "Sunscar Run/Camera Feel Profile", fileName = "CameraFeel")]
public class CameraFeelProfile : ScriptableObject
{
    [Header("Chase framing by speed (km/h)")]
    [Tooltip("Follow distance behind the car (m, positive). Longer at speed reads faster.")]
    public AnimationCurve distance = new AnimationCurve(new Keyframe(0f, 6.2f), new Keyframe(150f, 6.6f), new Keyframe(260f, 7.0f));
    [Tooltip("Follow height above the car root (m). Lower at speed.")]
    public AnimationCurve height = new AnimationCurve(new Keyframe(0f, 2.05f), new Keyframe(150f, 1.9f), new Keyframe(260f, 1.75f));
    [Tooltip("Field of view (deg) before the nitro and kick terms. Matches the old 60 + 12·speed01² at the GT3 R's 232 km/h.")]
    public AnimationCurve fov = new AnimationCurve(new Keyframe(0f, 60f), new Keyframe(116f, 63f), new Keyframe(232f, 72f), new Keyframe(300f, 74f));
    [Tooltip("Extra distance at full SUNSCAR BOOST (m)")]
    public float nitroPullBack = 0.4f;
    [Tooltip("Extra FOV at full SUNSCAR BOOST when the car has no VehicleConfig (else VehicleConfig.nitroFov)")]
    public float nitroFov = 7f;
    [Tooltip("FOV kick on a checkpoint (lap = ×1.6), decays at 2.5 /s")]
    public float kickFov = 6f;
    public float fovSmoothing = 5f;
    [Tooltip("Distance change per m/s² of forward acceleration (+ = falls back under throttle, closes in under braking)")]
    public float accelLag = 0.06f;
    public float accelLagMax = 0.5f;
    [Tooltip("Smoothing (1/s) of distance and height toward the curves")]
    public float framingSmoothing = 3f;

    [Header("Look into the corner (RotationComposer.TargetOffset, look-target local space)")]
    [Tooltip("Sideways aim per rad/s of yaw rate (m)")]
    public float yawLead = 1.2f;
    [Tooltip("Sideways aim per unit of steering input (m)")]
    public float steerLead = 0.35f;
    public float maxSideLead = 1.2f;
    [Tooltip("Forward aim = speed × this (s), capped")]
    public float forwardLeadTime = 0.15f;
    public float maxForwardLead = 6f;
    [Tooltip("Lead smoothing time constant (s)")]
    public float leadSmoothing = 0.25f;

    [Header("Roll toward lateral g (Lens.Dutch)")]
    public float rollPerG = 0.8f;
    public float maxRoll = 2f;
    public float rollSmoothing = 0.3f;

    [Header("Speed shake (BasicMultiChannelPerlin)")]
    [Tooltip("Perlin amplitude gain by km/h: 0 under 120, 0.35 at 260 (RESEARCH quick win #2)")]
    public AnimationCurve shakeAmplitude = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(120f, 0f), new Keyframe(260f, 0.35f));
    public AnimationCurve shakeFrequency = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(260f, 2.2f));
    public float nitroShake = 0.08f;
    [Tooltip("Added amplitude while any wheel is on a curb (collider name contains \"Curb\") above curbMinKmh")]
    public float curbShake = 0.25f;
    public float curbFrequencyMul = 2.5f;
    public float curbMinKmh = 40f;
    [Tooltip("Hood view multiplier; cockpit uses cockpitShakeScale")]
    public float hoodShakeScale = 1f;
    public float cockpitShakeScale = 0.5f;

    [Header("Impulses (through the player's CinemachineImpulseSource)")]
    [Tooltip("A landing needs this much airtime (s)")]
    public float landingMinAir = 0.25f;
    [Tooltip("…and at least this downward speed at touchdown (m/s)")]
    public float landingMinVy = 2.5f;
    [Tooltip("Impulse force per m/s of downward speed above the threshold, capped")]
    public float landingForcePerMps = 0.06f;
    public float landingMaxForce = 0.6f;
    [Tooltip("A one-off bump when a wheel first touches a curb above curbMinKmh")]
    public float curbHitForce = 0.12f;

    [Header("Wall guard (custom spherecast pull-in; static colliders only, cars ignored)")]
    public bool wallGuard = true;
    public float guardRadius = 0.3f;
    [Tooltip("Never closer than this to the pivot (m); below it the camera rises instead")]
    public float guardMinDistance = 2.5f;
    [Tooltip("Pivot height above the car root (m)")]
    public float guardPivotHeight = 1.1f;
    [Tooltip("Gap kept to the hit surface (m)")]
    public float guardMargin = 0.1f;
    [Tooltip("Ease-out time back to full distance after the wall clears (s). Pull-in is immediate.")]
    public float guardRelease = 0.35f;
    [Tooltip("Rise per metre the min distance overrides the wall (m/m)")]
    public float guardLift = 0.6f;
    public LayerMask guardMask = ~0;

    [Header("Motion blur (URP, speed-gated volume weight)")]
    public bool motionBlur = true;
    [Tooltip("CameraAndObjects keeps the player car sharp (it moves with the camera, so its object motion ≈ 0). CameraOnly smears it.")]
    public bool blurObjects = true;
    [Range(0f, 1f)] public float blurIntensity = 0.2f;
    [Range(0f, 0.2f)] public float blurClamp = 0.03f;
    public float blurFromKmh = 140f, blurFullKmh = 260f;
    [Tooltip("Never on a render pipeline asset whose name contains this (Mobile_RPAsset)")]
    public string blurOffOnPipeline = "Mobile";

    [Header("Speed lines (GAME_DESIGN_PLAN §6.4)")]
    public bool speedLines = true;
    [Tooltip("Emission (/s) by speed01: 0 under 0.75, 60 at top speed")]
    public AnimationCurve speedLineRate = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.75f, 0f), new Keyframe(1f, 60f));
    public float speedLineNitroRate = 150f;
    [Range(0f, 1f)] public float speedLineAlpha = 0.18f;

    // ---- player settings (PlayerPrefs; the Settings UI owner adds the sliders) ----
    public const string ShakePref = "sunscar.camShake";        // 0..1, default 1
    public const string FovOffsetPref = "sunscar.camFov";      // −10..+10 deg, default 0
    public const string SpeedFxPref = "sunscar.speedFx";       // 0/1, default 1 (motion blur + speed lines)

    public static float ShakeSetting => GameSettings.ShakeOn ? Mathf.Clamp01(PlayerPrefs.GetFloat(ShakePref, 1f)) : 0f;   // Settings SHAKE toggle wins
    public static float FovOffset => Mathf.Clamp(PlayerPrefs.GetFloat(FovOffsetPref, 0f), -10f, 10f);
    public static bool SpeedFx => PlayerPrefs.GetInt(SpeedFxPref, 1) != 0;

    static CameraFeelProfile fallback;
    /// <summary>The asset when assigned, else one shared default instance (so the components work unconfigured).</summary>
    public static CameraFeelProfile OrDefault(CameraFeelProfile p)
    {
        if (p) return p;
        if (!fallback) { fallback = CreateInstance<CameraFeelProfile>(); fallback.hideFlags = HideFlags.DontSave; }
        return fallback;
    }

    public static float Smooth01(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / Mathf.Max(1e-3f, b - a)); return t * t * (3f - 2f * t); }
}
