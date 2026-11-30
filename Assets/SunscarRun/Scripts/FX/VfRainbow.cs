using UnityEngine;
using UnityEngine.Rendering;

// B04b (A030): keeps the rainbow ring centred on whichever camera is rendering, with its axis on the anti-solar direction
// (the ring mesh is built around +Z at 40..42.5 degrees). The shader masks it to the spray (Sunscar/Rainbow).
[ExecuteAlways]
public class VfRainbow : MonoBehaviour
{
    public Vector3 sunForward = new Vector3(0f, -0.342f, -0.940f);   // direction the sunlight travels (fallback when there is no RenderSettings.sun)

    void OnEnable() { RenderPipelineManager.beginCameraRendering += Place; }
    void OnDisable() { RenderPipelineManager.beginCameraRendering -= Place; }

    void Place(ScriptableRenderContext ctx, Camera cam)
    {
        if (!cam) return;
        var sun = RenderSettings.sun;
        Vector3 f = sun ? sun.transform.forward : sunForward;
        if (f.sqrMagnitude < 1e-4f) return;
        transform.SetPositionAndRotation(cam.transform.position, Quaternion.LookRotation(f.normalized, Mathf.Abs(f.y) > 0.99f ? Vector3.forward : Vector3.up));
    }
}
