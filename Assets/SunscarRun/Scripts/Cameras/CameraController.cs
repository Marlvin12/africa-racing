using Unity.Cinemachine;
using UnityEngine;

public enum CameraView { Chase = 0, Hood = 1, Cockpit = 2 }

// Chase / hood / cockpit views (GAME_DESIGN_PLAN §5). Exactly one CinemachineCamera GameObject is active at a time;
// C / gamepad Select cycles, and the choice persists in PlayerPrefs "sunscar.camera".
// ChaseCamFX lives on the chase camera, so it only runs while chase is active.
public class CameraController : MonoBehaviour
{
    public const string PrefKey = "sunscar.camera";
    public const string TargetsName = "CameraTargets";

    public CarController car;
    [Tooltip("Indexed by CameraView: chase, hood, cockpit.")]
    public CinemachineCamera[] cameras = new CinemachineCamera[3];

    [Header("Targets (children of the car's Body; set by Bind)")]
    public Transform chaseLook, hoodTarget, cockpitTarget;
    [Tooltip("Pivot at the steering wheel's centre, local Z along the column (created by the scene builder).")]
    public Transform steeringWheel;

    [Header("Hood")]
    public float hoodFov = 68f, hoodSpeedFov = 8f, hoodPitch = 2f;
    [Header("Cockpit")]
    public float cockpitFov = 72f;
    public float lookIntoTurnDeg = 6f;
    public float headRollPerG = 1.5f, headRollMax = 3f;
    [Tooltip("Wheel rotation at full steer input (B18b: ~270°, a GT3 wheel's lock; was 90° as wheelLockDeg).")]
    public float wheelLockDegrees = 270f;

    public CameraView Current { get; private set; }
    public CinemachineCamera ActiveCamera => cameras[(int)Current];

    Quaternion cockpitBase = Quaternion.identity, wheelBase = Quaternion.identity;
    CockpitDash dash;   // B16 (A005): wheel display, shift lights, cabin fill (cockpit view only)
    float headRoll;
    Rigidbody rb;

    void Awake()
    {
        if (car) Bind(car);
        Set((CameraView)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0), 0, cameras.Length - 1), false);
    }

    /// <summary>Point the three cameras at a car's CameraTargets (Body/CameraTargets/{ChaseCamera,HoodCamera,CockpitCamera}).</summary>
    public void Bind(CarController target)
    {
        car = target;
        rb = car ? car.GetComponent<Rigidbody>() : null;
        if (!car) return;
        var body = car.bodyVisual ? car.bodyVisual : car.transform;
        var targets = body.Find(TargetsName);
        if (targets)
        {
            chaseLook = targets.Find("ChaseCamera");
            hoodTarget = targets.Find("HoodCamera");
            cockpitTarget = targets.Find("CockpitCamera");
        }
        if (!steeringWheel) steeringWheel = FindDeep(body, "Steer Pivot");
        if (!steeringWheel && cockpitTarget) steeringWheel = SteerWheelSplit.Make(car, cockpitTarget);   // B18b: baked-in wheel
        if (cameras[0]) { cameras[0].Follow = car.transform; cameras[0].LookAt = chaseLook; }
        if (cameras[1]) { cameras[1].Follow = hoodTarget; cameras[1].LookAt = null; }
        if (cameras[2]) { cameras[2].Follow = cockpitTarget; cameras[2].LookAt = null; }
        if (hoodTarget) hoodTarget.localRotation = Quaternion.Euler(hoodPitch, 0f, 0f);
        if (cockpitTarget) cockpitBase = cockpitTarget.localRotation;
        if (steeringWheel) wheelBase = steeringWheel.localRotation;
        if (dash) Destroy(dash.gameObject);
        dash = cockpitTarget ? CockpitDash.Build(car, cockpitTarget, steeringWheel) : null;
        if (dash) dash.Show(Current == CameraView.Cockpit);
        var fx = cameras[0] ? cameras[0].GetComponent<ChaseCamFX>() : null;
        if (fx) fx.car = car;
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }

    public void Next() => Set((CameraView)(((int)Current + 1) % cameras.Length));

    public void Set(CameraView view, bool save = true)
    {
        Current = view;
        for (int i = 0; i < cameras.Length; i++)
            if (cameras[i]) cameras[i].gameObject.SetActive(i == (int)view);
        if (dash) dash.Show(view == CameraView.Cockpit);
        if (save) { PlayerPrefs.SetInt(PrefKey, (int)view); PlayerPrefs.Save(); }
    }

    void Update()
    {
        SunscarInput.Ensure();
        if (SunscarInput.Camera.WasPressedThisFrame()) Next();   // D6: Driving/Camera (C / pad View)
    }

    void LateUpdate()
    {
        if (!car) return;
        float steer = car.SteerInput;
        if (steeringWheel) steeringWheel.localRotation = wheelBase * Quaternion.Euler(0f, 0f, -steer * wheelLockDegrees);

        if (Current == CameraView.Hood && cameras[1])
        {
            float s = car.Speed01;
            var lens = cameras[1].Lens;
            lens.FieldOfView = hoodFov + hoodSpeedFov * s * s;
            cameras[1].Lens = lens;
        }
        else if (Current == CameraView.Cockpit && cockpitTarget)
        {
            // Look into the turn, and roll the head against lateral g (yaw rate × speed).
            float latG = rb ? rb.angularVelocity.y * car.Speed / 9.81f : 0f;
            float roll = Mathf.Clamp(-latG * headRollPerG, -headRollMax, headRollMax);
            headRoll = Mathf.Lerp(headRoll, roll, 1f - Mathf.Exp(-6f * Time.deltaTime));
            cockpitTarget.localRotation = cockpitBase * Quaternion.Euler(0f, steer * lookIntoTurnDeg, headRoll);
        }
    }
}
