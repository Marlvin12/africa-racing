using System;
using UnityEngine;

// Engine + 6-speed sequential gearbox (GAME_DESIGN_PLAN §1.2). Plain C# owned by CarController.
// Engine rpm follows the driven wheels (wheel rpm × gear × final drive) with a launch floor; torque comes from the
// config's torque curve; auto mode upshifts at autoUpRpm and downshifts when speed falls 6 km/h below the next-lower
// gear's upshift speed. Each shift cuts drive torque for shiftTime. The rev limiter cuts torque above limiterRpm.
// HUD / audio (T04) read Gear, Rpm, Rpm01 and listen to Shifted; manual mode uses ShiftUp/ShiftDown.
public class Drivetrain
{
    public readonly VehicleConfig config;
    readonly float wheelRadius;

    // 1..N forward gears, 0 = neutral (unused), -1 = reverse.
    public int Gear { get; private set; } = 1;
    public float Rpm { get; private set; }
    public float Rpm01 => Mathf.Clamp01((Rpm - config.idleRpm) / (config.redlineRpm - config.idleRpm));
    public bool Automatic { get; set; } = true;
    public bool Shifting => cutTimer > 0f;
    public bool Limiter { get; private set; }
    public int GearCount => config.gearRatios.Length;
    /// <summary>(fromGear, toGear) on every gear change.</summary>
    public event Action<int, int> Shifted;

    float cutTimer, lastShiftTime = -10f, flare;
    const float FlareDecay = 1000f;

    public Drivetrain(VehicleConfig config, float wheelRadius)
    {
        this.config = config;
        this.wheelRadius = Mathf.Max(0.1f, wheelRadius);
        Rpm = config.idleRpm;
    }

    float Ratio(int gear) => gear < 0 ? config.reverseRatio : config.gearRatios[Mathf.Clamp(gear - 1, 0, GearCount - 1)];

    // Road speed (m/s) at a given engine rpm in a forward gear.
    public float SpeedAtRpm(int gear, float rpm) => rpm * Mathf.PI / 30f * wheelRadius / (Ratio(gear) * config.finalDrive);
    public float UpshiftSpeed(int gear) => SpeedAtRpm(gear, config.autoUpRpm);
    float RoadRpm(int gear, float speed) => Mathf.Abs(speed) / wheelRadius * 30f / Mathf.PI * Ratio(gear) * config.finalDrive;

    public void ShiftUp() { if (Gear < 0) SetGear(1); else if (Gear < GearCount) SetGear(Gear + 1); }
    public void ShiftDown() { if (Gear > 1) SetGear(Gear - 1); else if (Gear == 1) SetGear(-1); }

    void SetGear(int g)
    {
        if (g == Gear) return;
        int from = Gear;
        Gear = g;
        cutTimer = config.shiftTime;
        lastShiftTime = Time.time;
        Shifted?.Invoke(from, g);
    }

    // Call once per physics step. drivenWheelRpm: torque-weighted mean rpm of the driven wheels;
    // forwardSpeed: m/s along the car; throttle -1..1 (negative = brake / reverse request).
    // Returns the total drive torque at the wheels (N·m, + forward, − reverse) before the axle split.
    public float Step(float dt, float drivenWheelRpm, float forwardSpeed, float throttle)
    {
        var c = config;
        float speed = forwardSpeed;
        bool reverseRequest = throttle < -0.01f && speed < 1f;

        // Gear selection: reverse when backing up from (almost) rest, back to 1st on throttle.
        if (Automatic)
        {
            if (reverseRequest && Gear > 0 && speed < 0.5f) SetGear(-1);
            else if (throttle > 0.01f && Gear < 0 && speed > -1f) SetGear(1);
            else if (Gear > 0 && Time.time - lastShiftTime > c.minShiftInterval)
            {
                if (RoadRpm(Gear, speed) >= c.autoUpRpm && Gear < GearCount && throttle > 0.01f) SetGear(Gear + 1);
                else if (Gear > 1 && speed < UpshiftSpeed(Gear - 1) - c.downshiftMarginKmh / 3.6f) SetGear(Gear - 1);
            }
        }

        // Engine speed from road speed (the PhysX tyres run 10-20 % slip under power, which would make wheel-rpm-based
        // shifting early and hunt), plus a little visible flare when the driven wheels spin up; clutch-slip floor at
        // launch and idle at rest.
        float road = RoadRpm(Gear, speed);
        float wheelRpm = Mathf.Abs(drivenWheelRpm) * Ratio(Gear) * c.finalDrive;
        // The flare decays at FlareDecay rpm/s (slower than road rpm climbs under power) so the note never dips in a gear.
        flare = Mathf.Max(Mathf.Clamp(wheelRpm - road * 1.2f, 0f, 800f), flare - FlareDecay * dt);
        float wheelLocked = road + flare;
        float floor = c.idleRpm;
        // The clutch keeps slipping until road rpm catches the floor, so engine rpm (and the engine note) never falls
        // while accelerating in 1st.
        if (throttle > 0.01f && Gear == 1)
        {
            float clutch = Mathf.Lerp(c.idleRpm, c.launchRpm, throttle);
            if (Mathf.Abs(speed) < c.launchFloorSpeedKmh / 3.6f || road < clutch) floor = clutch;
        }
        float target = Mathf.Clamp(Mathf.Max(wheelLocked, floor), c.idleRpm, c.limiterRpm + 200f);
        Rpm = Mathf.MoveTowards(Rpm, target, c.rpmSlewPerSec * dt);

        cutTimer -= dt;
        Limiter = road >= c.limiterRpm;
        if (Mathf.Abs(throttle) < 0.01f) return 0f;

        float engineT = c.torqueCurve.Evaluate(Mathf.Min(Rpm, c.redlineRpm + 400f)) * c.torqueScale;
        float wheelT = engineT * Ratio(Gear) * c.finalDrive * c.drivetrainEfficiency;
        if (Limiter) wheelT = 0f;
        if (cutTimer > 0f) wheelT *= c.shiftCut;

        if (Gear < 0)
        {
            if (!reverseRequest || speed < -c.reverseSpeed) return 0f;
            return -wheelT * -throttle;
        }
        return throttle > 0f ? wheelT * throttle : 0f;
    }

    // D5 rewind: everything Step() carries between steps. shiftAge is relative so it survives Time.time moving on.
    // Automatic is the player's setting (M), so it is not part of the snapshot. Restore never fires Shifted.
    public struct State { public int gear; public float rpm, cut, shiftAge, flare; public bool limiter; }

    public State Capture() => new State { gear = Gear, rpm = Rpm, cut = cutTimer, shiftAge = Time.time - lastShiftTime, flare = flare, limiter = Limiter };

    public void Restore(in State s)
    {
        Gear = s.gear == 0 ? 1 : s.gear; Rpm = s.rpm; cutTimer = s.cut; lastShiftTime = Time.time - s.shiftAge; flare = s.flare; Limiter = s.limiter;
    }

    public void ResetState()
    {
        Gear = 1; Rpm = config.idleRpm; cutTimer = 0f; Limiter = false; flare = 0f;
    }
}
