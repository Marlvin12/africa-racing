// D6 look-back: while Driving/LookBack is held (B / right-stick click), the Main Camera looks behind the car from a
// point ahead of it. Runs after the CinemachineBrain (order 1000; the brain has no execution order) and overrides the
// camera transform and FOV for that frame only, so the virtual cameras keep updating and the view snaps straight back
// on release (no blend, no damping catch-up). Off while paused, rewinding (timeScale 0) or before the car has input.
using UnityEngine;

[DefaultExecutionOrder(1000)]
[RequireComponent(typeof(Camera))]
public class LookBackView : MonoBehaviour
{
    public CarController car;
    public float ahead = 5.5f, height = 1.9f, pitchDown = 6f, fov = 62f;

    public bool Active { get; private set; }
    Camera cam;

    void Awake() => cam = GetComponent<Camera>();

    void LateUpdate()
    {
        bool want = car && car.InputEnabled && Time.timeScale > 0f && SunscarInput.Asset && SunscarInput.LookBack.IsPressed();
        Active = want;
        if (!want) return;
        Vector3 fwd = car.transform.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
        fwd.Normalize();
        Vector3 pos = car.transform.position + fwd * ahead + Vector3.up * height;
        transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-fwd) * Quaternion.Euler(pitchDown, 0f, 0f));
        cam.fieldOfView = fov;
    }
}
