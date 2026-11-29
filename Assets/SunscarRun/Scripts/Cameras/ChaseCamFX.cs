using Unity.Cinemachine;
using UnityEngine;

// Speed-based FOV on the Cinemachine chase camera, plus a kick on checkpoints and laps.
[RequireComponent(typeof(CinemachineCamera))]
public class ChaseCamFX : MonoBehaviour
{
    public CarController car;
    public RaceManager loop;
    public float baseFov = 60f;
    public float speedFov = 12f;
    public float kickFov = 6f;
    [Tooltip("Extra FOV at full SUNSCAR BOOST (VehicleConfig.nitroFov when the car has a config)")]
    public float nitroFov = 7f;

    CinemachineCamera cam;
    float kick;

    void Awake() => cam = GetComponent<CinemachineCamera>();

    void OnEnable()
    {
        if (!loop) return;
        loop.CheckpointPassed += Kick;
        loop.LapCompleted += KickLap;
    }

    void OnDisable()
    {
        if (!loop) return;
        loop.CheckpointPassed -= Kick;
        loop.LapCompleted -= KickLap;
    }

    void Kick(int _) => kick = 1f;
    void KickLap(int a, float b) => kick = 1.6f;

    void LateUpdate()
    {
        kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * 2.5f);
        float s = car ? car.Speed01 : 0f;
        var lens = cam.Lens;
        float boost = car && car.Nitro ? car.Nitro.Boost01 * (car.config ? car.config.nitroFov : nitroFov) : 0f;
        float target = baseFov + speedFov * s * s + kickFov * kick + boost;
        lens.FieldOfView = Mathf.Lerp(lens.FieldOfView, target, 1f - Mathf.Exp(-5f * Time.deltaTime));
        cam.Lens = lens;
    }
}
