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
    [Tooltip("Reference top speed (m/s): AI speed cap, Speed01 normalisation, base for a surface's topSpeedFactor cap. The real vmax comes from power vs drag.")]
    public float topSpeed = 64.5f;          // 232 km/h (GAME_DESIGN_PLAN §1.1)
    [Range(0f, 1f)] public float rearBias = 0.7f;
    public float reverseSpeed = 9.5f;       // m/s (34 km/h)
    public float coastBrake = 120f;         // engine braking per wheel when off throttle

    [Header("Engine (T03)")]
    [Tooltip("Engine torque (N·m) by rpm: 992 GT3 R-like, ≈421 kW at 8 500 rpm before torqueScale")]
    public AnimationCurve torqueCurve = new AnimationCurve(
        new Keyframe(1000f, 300f), new Keyframe(3000f, 390f), new Keyframe(5000f, 445f),
        new Keyframe(6000f, 470f), new Keyframe(8500f, 473f), new Keyframe(9400f, 430f));
    [Tooltip("Arcade power scale on the torque curve (tuned so 0-100 / 0-200 / vmax land on the GDD targets)")]
    public float torqueScale = 0.85f;
    public float drivetrainEfficiency = 0.9f;
    public float idleRpm = 1200f, redlineRpm = 9000f, limiterRpm = 9100f;
    [Tooltip("Clutch-slip rpm floor under throttle in 1st below launchFloorSpeedKmh, and until road rpm reaches it")]
    public float launchRpm = 3800f, launchFloorSpeedKmh = 20f;
    public float rpmSlewPerSec = 30000f;

    [Header("Gearbox (6-speed sequential, auto by default)")]
    [Tooltip("Chosen so autoUpRpm lands on the GDD §1.2 band tops 78/112/146/180/212 km/h (r = 0.34 m, final 3.45)")]
    public float[] gearRatios = { 4.19f, 2.92f, 2.24f, 1.82f, 1.54f, 1.33f };
    public float reverseRatio = 3.0f;
    public float finalDrive = 3.45f;
    public float autoUpRpm = 8800f;
    public float downshiftMarginKmh = 6f;   // downshift when 6 km/h below the lower gear's upshift speed
    public float shiftTime = 0.10f;         // torque cut duration
    [Range(0f, 1f)] public float shiftCut = 0.2f;
    public float minShiftInterval = 0.5f;   // no gear hunting

    [Header("Brakes & assists")]
    public float brakeTorque = 1300f;       // average per wheel (front 1560 / rear 1040 at 60/40)
    [Range(0f, 1f)] public float frontBrakeShare = 0.6f;
    public bool abs = true;
    public float absSlip = 0.35f;           // just under the forward-friction extremum (0.4); GDD's 0.22 cost 4 m (T01)
    public float absRelease = 0.35f;
    public float handbrakeTorque = 5000f;   // rear wheels
    public bool tcs = true;
    public float tractionSlip = 0.25f;      // TCS: forward slip above this ...
    [Range(0f, 1f)] public float tractionCut = 0.4f; // ... multiplies that wheel's drive by this

    [Header("Steering")]
    public float maxSteerLow = 30f;
    public float maxSteerHigh = 8f;
    [Tooltip("Steer limit = lerp(low, high, (v / steerHighSpeed)^steerSpeedExponent)")]
    public float steerHighSpeed = 50f;
    public float steerSpeedExponent = 0.8f;
    public float steerSpeed = 4f;           // toward the input, per second
    public float steerReturnSpeed = 6f;     // back to centre, per second

    [Header("PH1 steering model (docs/PHYSICS_PLAN.md)")]
    [Tooltip("Legacy = lerp(maxSteerLow, maxSteerHigh) lock + normalised slew. GripLimited = lock from a target lateral g plus the tyre's peak slip angle (OSDS AvailableSteeringRad), rate-limited at the wheels, opposite lock follows the slide, stabiliser acts on excess yaw only.")]
    public SteerModel steerModel = SteerModel.Legacy;
    [Tooltip("m; 0 = measured from the WheelColliders (front z - rear z)")]
    public float wheelbase = 0f;
    [Tooltip("Lateral g the full-lock angle is sized for (kinematic part). ~0.9 x the measured skidpad g (aiGripG).")]
    public float steerAssistLateralG = 1.15f;
    [Tooltip("Front slip angle at peak grip, added on top (deg). Calibrate with VerifyPhysics.SlipCalib.")]
    public float steerSlipSurplusDeg = 6f;
    [Tooltip("Keyboard rate at the wheels (deg/s) below 5 m/s and above 25 m/s (× the KEYBOARD STEER SPEED setting)")]
    public float keySteerRateLowDeg = 90f, keySteerRateHighDeg = 20f;
    [Tooltip("Keyboard return = max(rate × this, keyReturnMinDeg)")]
    public float keyReturnFactor = 1.6f, keyReturnMinDeg = 40f;
    [Tooltip("Pad: fractions of the available angle per second, toward / back")]
    public float padApplyPerS = 5f, padReturnPerS = 8f;
    [Tooltip("Rate allowed while steering into a slide (catching it), deg/s")]
    public float catchRateDeg = 60f;
    public float countersteerMinBetaDeg = 2f;
    [Tooltip("Excess-yaw stabiliser: understeer gradient of the yaw reference (deg/g)")]
    public float understeerDegPerG = 1.5f;
    [Tooltip("Angular acceleration per rad/s of oversteer (1/s), × stabiliserScale")]
    public float stabYawGain = 4f;
    public float stabYawDeadband = 0.05f, stabYawDeadbandFrac = 0.15f;
    public float stabBetaLimitLowDeg = 8f, stabBetaLimitHighDeg = 4f, stabBetaGain = 2f;

    [Header("Counter-steer / yaw stabiliser (GDD §1.3)")]
    public bool stabiliser = true;
    public float stabSlipDeg = 6f, stabFullDeg = 30f, stabSteer = 0.45f, stabYawDamp = 0.6f, stabMinSpeedKmh = 25f;

    [Header("Handbrake drift (GDD §1.4)")]
    public float driftRearStiffness = 0.45f;
    public float handbrakeDriveScale = 0.6f;
    public float handbrakeMinSpeedKmh = 30f;
    public float handbrakeReleaseTime = 0.35f;
    [Range(0f, 1f)] public float handbrakeStabiliserScale = 0.5f;

    [Header("Stability & aero")]
    public float antiRoll = 9000f;          // N per unit of travel difference, per axle
    public float downforce = 2.0f;          // N per (m/s)²
    [Range(0f, 1f)] public float downforceFrontShare = 0.45f;
    public float dragCdA = 1.8f;            // m², F = ½ρ·CdA·v²
    public float airDensity = 1.225f;
    public float rollingResistance = 0.015f;

    [Header("AI")]
    [Tooltip("Steady lateral g this car holds, measured by Verify.Skidpad (50 m radius); AIDriver scales its corner speeds by it")]
    public float aiGripG = 1.2f;

    [Header("Nitro - SUNSCAR BOOST (GDD §6.3)")]
    [Range(0f, 1f)] public float nitroStart = 0.35f;        // tank at the start of a race
    [Range(0f, 1f)] public float nitroMinActivation = 0.10f;
    public float nitroDrainPerSec = 0.25f;                  // a full bar lasts 4 s
    public float nitroDriftRefill = 0.08f;                  // per s while |β| > nitroDriftSlipDeg above nitroDriftMinKmh
    public float nitroDriftSlipDeg = 15f, nitroDriftMinKmh = 50f;
    public float nitroDraftRefill = 0.06f;                  // per s within nitroDraftRange behind a car, inside the cone
    public float nitroDraftRange = 12f, nitroDraftConeDeg = 10f;
    public float nitroOvertakeBonus = 0.10f;
    public float nitroCleanSectorBonus = 0.15f;             // a third of a lap with no wall hit
    public float nitroTorqueMul = 1.4f;                     // drive torque while boosting
    public float nitroSpeedCapMul = 1.12f;                  // boost torque only below topSpeed x this
    public float nitroFov = 7f;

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

public enum SteerModel { Legacy = 0, GripLimited = 1 }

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
