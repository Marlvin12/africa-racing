// ResultsCam — F1 (docs/research/FORZA_UI_BENCHMARK_PLAN.md P0-1): when the results open, cut from the chase view to a
// slow podium orbit on the player car: front three-quarter, 1.1 m up, 7.2 m out, sweeping 28° → 70° off the nose over
// 9 s (then holding). The aim point sits 1.75 m above the car so the car lands in the free lower band of the results
// screen (under the table and the rewards card). The car keeps rolling under the AI brain, so the pose is car-relative
// (heading smoothed so road bumps don't shake it). A camera of its own above the race rig (the GridIntro pattern), destroyed with the HUD.
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class ResultsCam : MonoBehaviour
{
    const float SweepSeconds = 9f, YawFrom = 28f, YawTo = 70f, Distance = 7.2f, Height = 1.1f, AimUp = 1.75f;
    Transform target;
    Camera cam;
    Vector3 heading;
    float t;

    public static ResultsCam Begin(Transform parent, Transform target)
    {
        if (!target) return null;
        var go = new GameObject("Results Camera");
        go.transform.SetParent(parent, false);
        var rc = go.AddComponent<ResultsCam>();
        rc.target = target;
        var main = Camera.main;
        var cam = rc.cam = go.AddComponent<Camera>();
        cam.depth = (main ? main.depth : 0f) + 9f;
        cam.fieldOfView = 40f; cam.nearClipPlane = 0.1f; cam.farClipPlane = main ? main.farClipPlane : 2000f;
        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        rc.heading = Flat(target.forward);
        rc.Place(0f);
        return rc;
    }

    public Camera Camera => cam;

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward; }

    void LateUpdate()
    {
        if (!target) { Destroy(gameObject); return; }
        float dt = Time.unscaledDeltaTime;
        t += dt;
        heading = Vector3.Slerp(heading, Flat(target.forward), 1f - Mathf.Exp(-dt * 3f));
        Place(t);
    }

    void Place(float time)
    {
        float k = Ease.InOutCubic(Mathf.Clamp01(time / SweepSeconds));
        float yaw = Mathf.Lerp(YawFrom, YawTo, k);
        Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * heading;
        Vector3 focus = target.position + Vector3.up * AimUp;
        transform.position = target.position + dir * Distance + Vector3.up * Height;
        transform.rotation = Quaternion.LookRotation(focus - transform.position, Vector3.up);
    }
}
