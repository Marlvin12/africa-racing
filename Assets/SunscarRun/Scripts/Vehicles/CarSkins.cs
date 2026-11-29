using UnityEngine;

// Garage roster: the player car carries one visual per selectable model (built by BuildScene, all but one inactive).
// Awake shows the model for GameSession.CarId and moves the wheel colliders / body box to that model's hubs, as an AI
// car of the same model is built. The VehicleConfig is the same for every car (fairness): only looks and wheel
// geometry change. Runs before CarController.Awake so the drivetrain reads the chosen wheel radius.
[DefaultExecutionOrder(-200)]
public class CarSkins : MonoBehaviour
{
    [System.Serializable]
    public class Skin
    {
        public string id;
        public GameObject model;                       // child of the car's Body visual
        public Transform[] pivots = new Transform[4];  // wheel hub pivots LF, RF, LR, RR
        public Vector3[] hubs = new Vector3[4];        // hub centres at rest, car-root local
        public float[] radii = new float[4];
        public string[] paintSlots;                    // CarPaint material fragments (empty = keep the livery)
        public Vector3 boxCenter, boxSize;             // body BoxCollider for this model
    }

    public Skin[] skins = new Skin[0];
    public float restDrop;                             // wheel collider above the hub (VehicleConfig.ColliderAboveHub)
    public string Active { get; private set; }

    void Awake() => Apply(GameSession.CarId);

    public void Apply(string id)
    {
        if (skins == null || skins.Length == 0) return;
        Skin pick = skins[0];
        foreach (var s in skins) if (s.id == id) pick = s;
        foreach (var s in skins)
        {
            if (s.model) s.model.SetActive(s == pick);
            foreach (var p in s.pivots) if (p) p.gameObject.SetActive(s == pick);
        }
        var car = GetComponent<CarController>();
        if (car)
        {
            float r = 0f;
            for (int i = 0; i < 4; i++)
            {
                car.wheelVisuals[i] = pick.pivots[i];
                car.hubRestLocal[i] = pick.hubs[i];
                if (car.wheels[i])
                {
                    car.wheels[i].transform.localPosition = pick.hubs[i] + Vector3.up * restDrop;
                    car.wheels[i].radius = pick.radii[i];
                }
                r += pick.radii[i] / 4f;
            }
            car.wheelRadius = r;
        }
        var box = GetComponent<BoxCollider>();
        if (box) { box.center = pick.boxCenter; box.size = pick.boxSize; }
        var paint = GetComponent<CarPaint>();
        if (paint) { paint.slots = pick.paintSlots ?? new string[0]; paint.Apply(); }
        Active = pick.id;
    }
}
