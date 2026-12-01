using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// D4: URP Motion Blur gated by speed. A global Volume (priority above the track's post volume) whose profile holds only a
// MotionBlur override; this component drives Volume.weight = smoothstep(blurFromKmh, blurFullKmh) × the Speed FX setting,
// so the track profiles stay untouched and there is no per-frame allocation.
//
// Why CameraAndObjects (blurObjects): URP's Camera Only mode reconstructs motion from depth and the camera matrices only,
// treating every pixel as static world. The chase camera moves with the player car, so the car's pixels get the full camera
// motion and smear (worst on yaw in corners). Camera And Objects uses the per-object motion vectors (MeshRenderer default
// Per Object Motion, Rigidbody interpolation keeps them smooth): the car moves with the camera, its object motion ≈ 0, and it
// stays sharp while the road and walls blur. Falls back to CameraOnly with half intensity when blurObjects is off.
// Teleports (reset, rewind) would give one frame of huge object motion: the weight is forced to 0 for a few frames
// whenever the car jumps more than jumpMetres in a frame, or while RewindSystem is scrubbing.
[RequireComponent(typeof(Volume))]
[AddComponentMenu("Sunscar Run/Speed Blur Volume")]
public class SpeedBlurVolume : MonoBehaviour
{
    public CameraFeelProfile profile;
    public CarController car;
    public float jumpMetres = 4f;
    public int holdOffFrames = 3;

    public float Weight => volume ? volume.weight : 0f;
    public bool Supported { get; private set; } = true;
    public MotionBlur Blur { get; private set; }

    Volume volume;
    Vector3 lastPos;
    int holdOff;
    bool hasLast;

    void Awake()
    {
        volume = GetComponent<Volume>();
        volume.isGlobal = true;
        if (volume.priority <= 0f) volume.priority = 10f;
        var p = CameraFeelProfile.OrDefault(profile);
        if (!volume.sharedProfile)
        {
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            prof.name = "SpeedBlur (runtime)";
            volume.sharedProfile = prof;
        }
        var vp = volume.sharedProfile;
        if (!vp.TryGet(out MotionBlur mb)) mb = vp.Add<MotionBlur>(true);
        mb.mode.Override(p.blurObjects ? MotionBlurMode.CameraAndObjects : MotionBlurMode.CameraOnly);
        mb.quality.Override(MotionBlurQuality.Low);
        mb.intensity.Override(p.blurObjects ? p.blurIntensity : p.blurIntensity * 0.5f);
        mb.clamp.Override(p.blurClamp);
        Blur = mb;
        var rp = GraphicsSettings.currentRenderPipeline;
        Supported = p.motionBlur && !(rp && !string.IsNullOrEmpty(p.blurOffOnPipeline) && rp.name.Contains(p.blurOffOnPipeline));
        if (rp && rp.name.Contains("PC_Low")) Supported = false;   // PERF2: LOW preset has no motion blur
        volume.weight = 0f;
    }

    void Start()
    {
        if (!car) { var rm = FindFirstObjectByType<RaceManager>(); if (rm) car = rm.car; }
    }

    void LateUpdate()
    {
        var p = CameraFeelProfile.OrDefault(profile);
        float w = 0f;
        if (car && Supported && CameraFeelProfile.SpeedFx && Time.timeScale > 0f && !RewindSystem.Scrubbing)
        {
            Vector3 pos = car.transform.position;
            if (hasLast && (pos - lastPos).sqrMagnitude > jumpMetres * jumpMetres) holdOff = holdOffFrames;
            lastPos = pos; hasLast = true;
            if (holdOff > 0) holdOff--;
            else w = CameraFeelProfile.Smooth01(p.blurFromKmh, p.blurFullKmh, car.SpeedKmh);
        }
        else { hasLast = false; holdOff = holdOffFrames; }
        volume.weight = w;
    }
}
