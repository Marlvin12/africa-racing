using UnityEngine;

// All tuning numbers for one car. CarController.ApplyConfig() copies them onto the controller, its Rigidbody
// and its WheelColliders; the scene builder reads the same asset for collider placement. AI cars use the
// same asset as the player (difficulty never changes the car).
[CreateAssetMenu(menuName = "Sunscar Run/Vehicle Config", fileName = "VehicleConfig")]
public class VehicleConfig : ScriptableObject
{
    [Header("Identity")]
    public string id = "GT3R";
    public string displayName = "Porsche 992 GT3 R";
    public string carClass = "A";
    public GameObject modelPrefab;

    [Header("Mass & body")]
    public float mass = 1300f;
    public Vector3 centerOfMass = new Vector3(0f, 0.3f, 0.1f);   // root-local, root at ground level
    public float angularDamping = 0.3f;

    [Header("Drive")]
    public float topSpeed = 46f;            // m/s (~165 km/h)
    public float motorTorque = 2600f;       // N·m total at the wheels
    [Range(0f, 1f)] public float rearBias = 0.7f;
    public float reverseSpeed = 14f;
    public float coastBrake = 120f;         // engine braking per wheel when off throttle

    [Header("Brakes & assists")]
    public float brakeTorque = 1300f;       // average per wheel (front 1560 / rear 1040 at 60/40)
    [Range(0f, 1f)] public float frontBrakeShare = 0.6f;
    public bool abs = true;
    public float absSlip = 0.35f;           // just under the forward-friction extremum (0.4)
    public float absRelease = 0.35f;
    public float handbrakeTorque = 5000f;   // rear wheels
    public float tractionSlip = 0.35f;

    [Header("Steering")]
    public float maxSteerLow = 32f;
    public float maxSteerHigh = 12f;
    public float steerSpeed = 3.5f;

    [Header("Stability & aero")]
    public float antiRoll = 9000f;          // N per unit of travel difference, per axle
    public float downforce = 2.2f;          // N per (m/s)²
    public float driftRearStiffness = 0.45f;

    [Header("Suspension (per wheel)")]
    public float travel = 0.15f;            // WheelCollider.suspensionDistance
    public float spring = 50000f;           // N/m
    public float damper = 4000f;            // N·s/m
    [Range(0f, 1f)] public float targetPosition = 0.5f;
    public float forceAppPointDistance = 0.15f;
    public float wheelMass = 25f;
    public float wheelDampingRate = 0.5f;

    [Header("Tyres")]
    public TyreCurve forwardFriction = new TyreCurve(0.4f, 1f, 0.8f, 0.6f, 1.4f);
    public TyreCurve sidewaysFriction = new TyreCurve(0.2f, 1f, 0.5f, 0.75f, 1.3f);

    // ---- shared suspension helpers (builder + controller) ----

    // Height of the WheelCollider pivot above the hub at rest. Measured in T01: PhysX preloads each spring with
    // its sprung weight, so at rest the wheel sits AT targetPosition whatever the load. There is deliberately
    // no F/k term here (TECH_PLAN §0 #1 / §1.3's "− m·g/k" is wrong; both signs put the body 0.06 m off).
    public static float ColliderAboveHub(float travel, float targetPosition) => travel * (1f - targetPosition);
    public float ColliderAboveHub() => ColliderAboveHub(travel, targetPosition);

    // Static load on one corner of an axle; frontFraction = share of the car's weight on the front axle.
    public float CornerMass(bool front, float frontFraction) => mass * (front ? frontFraction : 1f - frontFraction) * 0.5f;

    // What a non-preloaded spring would sag under that corner load (for logs and tuning only).
    public float UnpreloadedSag(bool front, float frontFraction) => CornerMass(front, frontFraction) * 9.81f / spring;
}

// Serializable mirror of WheelFrictionCurve (whose fields are private, so it does not serialize on a ScriptableObject).
[System.Serializable]
public struct TyreCurve
{
    public float extremumSlip, extremumValue, asymptoteSlip, asymptoteValue, stiffness;

    public TyreCurve(float extremumSlip, float extremumValue, float asymptoteSlip, float asymptoteValue, float stiffness)
    {
        this.extremumSlip = extremumSlip; this.extremumValue = extremumValue;
        this.asymptoteSlip = asymptoteSlip; this.asymptoteValue = asymptoteValue; this.stiffness = stiffness;
    }

    public WheelFrictionCurve ToWheelFriction() => new WheelFrictionCurve
    {
        extremumSlip = extremumSlip, extremumValue = extremumValue,
        asymptoteSlip = asymptoteSlip, asymptoteValue = asymptoteValue, stiffness = stiffness
    };
}
