using Unity.Cinemachine;
using UnityEngine;

// D4: speed shake for the hood and cockpit cameras (the chase camera's ChaseCamFeel does its own). Sets the camera's
// CinemachineBasicMultiChannelPerlin from the profile's speed curves × scale (hood 1, cockpit 0.5) × the shake setting.
// The car comes from the parent CameraController. Allocation-free.
[RequireComponent(typeof(CinemachineCamera))]
[AddComponentMenu("Sunscar Run/Camera Speed Noise")]
public class CameraSpeedNoise : CinemachineExtension
{
    public CameraFeelProfile profile;
    [Tooltip("× the profile's amplitude (hood = profile.hoodShakeScale, cockpit = profile.cockpitShakeScale when negative)")]
    public float scale = -1f;
    public bool cockpit;

    public float Amplitude { get; private set; }

    CameraController ctl;
    CinemachineBasicMultiChannelPerlin perlin;

    protected override void Awake()
    {
        base.Awake();
        ctl = GetComponentInParent<CameraController>();
        perlin = GetComponent<CinemachineBasicMultiChannelPerlin>();
    }

    public override void PrePipelineMutateCameraStateCallback(CinemachineVirtualCameraBase vcam, ref CameraState state, float deltaTime)
    {
        if (!perlin) return;
        var p = CameraFeelProfile.OrDefault(profile);
        var car = ctl ? ctl.car : null;
        float kmh = car ? car.SpeedKmh : 0f;
        float boost = car && car.Nitro ? car.Nitro.Boost01 : 0f;
        float k = scale >= 0f ? scale : cockpit ? p.cockpitShakeScale : p.hoodShakeScale;
        Amplitude = (p.shakeAmplitude.Evaluate(kmh) + p.nitroShake * boost) * k * CameraFeelProfile.ShakeSetting;
        perlin.AmplitudeGain = Amplitude;
        perlin.FrequencyGain = p.shakeFrequency.Evaluate(kmh);
    }
}
