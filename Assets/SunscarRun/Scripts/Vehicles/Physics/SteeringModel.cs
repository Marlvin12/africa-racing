// PH1 / P001: grip-limited steering, input shaping and an excess-yaw stabiliser. Pure C# (no UnityEngine) so the
// headless logic tests run it; CarController calls it from FixedUpdate when VehicleConfig.steerModel == GripLimited.
//
// Ported (re-written in C#, same maths) from OSDS, MIT licence, Copyright (c) 2026 OSDS contributors:
//   Source/OSDS/Private/Gameplay/OsdsDriverShaping.cpp  (AvailableSteeringRad, FrontAxleSlipAngleRad, RangeTowardRad,
//                                                        AdvanceSteering, KeyRackRateRadPerS, SmoothMin)
//   Source/OSDS/Private/Vehicle/OsdsVehicleSim.cpp       (ESC reference yaw rate + dead bands, after van Zanten,
//                                                        Bosch ESP, SAE 2000-01-1633)
// Full MIT notice: docs/CREDITS.md "Code" section. Deviations from OSDS are marked "PH1:".
// Conventions (Unity, left-handed, Y up): yaw rate r = dot(angularVelocity, up), + = turning right; lateral speed
// = dot(velocity, right), + = moving right; steer angle + = wheels to the right. Angles in degrees, speeds m/s.
using System;

public static class SteeringModel
{
    public const float G = 9.81f;
    const float Deg = 180f / MathF.PI, Rad = MathF.PI / 180f;

    public static float SmoothStep(float a, float b, float x)
    {
        float t = b == a ? (x >= b ? 1f : 0f) : Math.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>Polynomial smooth minimum (k = blend width). OSDS SmoothMin.</summary>
    public static float SmoothMin(float a, float b, float k)
    {
        if (k <= 0f) return MathF.Min(a, b);
        float h = Math.Clamp(0.5f + 0.5f * (b - a) / k, 0f, 1f);
        return b + (a - b) * h - k * h * (1f - h);
    }

    /// <summary>Full-lock angle available at this speed: the kinematic (Ackermann) angle for
    /// <paramref name="assistLateralG"/> plus the front tyre's slip angle at peak grip, never more than the lock.
    /// Replaces lerp(maxSteerLow, maxSteerHigh, (v/vHigh)^p), which asks for 5-10 g above 60 km/h.</summary>
    public static float AvailableDeg(float speed, float wheelbase, float assistLateralG, float slipSurplusDeg, float lockDeg, float blendDeg = 3f)
    {
        float v2 = MathF.Max(speed * speed, 0.01f);
        float limit = MathF.Atan(wheelbase * assistLateralG * G / v2) * Deg + slipSurplusDeg;
        return MathF.Max(0.5f, SmoothMin(lockDeg, limit, blendDeg));
    }

    /// <summary>Slip angle of the front axle's velocity (deg, + = the front axle moves to the right of the nose).
    /// Steering the wheels to this angle points them where the front of the car is going (zero front slip).</summary>
    public static float FrontSlipDeg(float forwardSpeed, float lateralSpeed, float yawRate, float cgToFront, float minForward = 5f)
    {
        if (forwardSpeed <= minForward) return 0f;
        return MathF.Atan2(lateralSpeed + yawRate * cgToFront, MathF.Max(forwardSpeed, 3f)) * Deg;
    }

    /// <summary>PH1: "tail out" = the front axle slips opposite to the rotation (oversteer). OSDS treats any
    /// |betaFront| above the threshold as catchable, which also matches ordinary cornering; this is stricter.</summary>
    public static bool TailOut(float betaFrontDeg, float yawRate, float minBetaDeg) =>
        MathF.Abs(betaFrontDeg) > minBetaDeg && betaFrontDeg * yawRate < 0f;

    /// <summary>Lock allowed toward <paramref name="dir"/> (+1 right, -1 left): the available angle, or, when the car
    /// slides that way, enough to follow the front axle's velocity plus the slip surplus (opposite lock).</summary>
    public static float RangeTowardDeg(float capDeg, float betaFrontDeg, float dir, float slipSurplusDeg, float lockDeg, float minBetaDeg = 2f)
    {
        if (dir * betaFrontDeg <= minBetaDeg) return capDeg;
        return MathF.Max(capDeg, MathF.Min(MathF.Abs(betaFrontDeg) + slipSurplusDeg, lockDeg));
    }

    /// <summary>Keyboard rate at the wheels (deg/s): quick when parking, slower at speed (OSDS KeyRackRate).</summary>
    public static float KeyRateDeg(float speed, float lowSpeedRateDeg, float highSpeedRateDeg) =>
        lowSpeedRateDeg + (highSpeedRateDeg - lowSpeedRateDeg) * SmoothStep(5f, 25f, MathF.Abs(speed));

    static float MoveToward(float from, float to, float delta) =>
        MathF.Abs(to - from) <= delta ? to : from + MathF.Sign(to - from) * delta;

    /// <summary>Rate-limited steering: unwind toward centre at <paramref name="returnRate"/> first (also when the
    /// target is on the other side), then the remaining time toward the target at <paramref name="applyRate"/>.
    /// OSDS AdvanceSteering. The pre-PH1 code used the slower apply rate for a full left-right swing.</summary>
    public static float Advance(float current, float target, float dt, float applyRate, float returnRate)
    {
        if (!(dt > 0f)) return current;
        float unwindTarget = current * target < 0f ? 0f : target;
        if (MathF.Abs(unwindTarget) < MathF.Abs(current))
        {
            float r = MathF.Max(returnRate, 1e-4f);
            float unwindS = MathF.Abs(current - unwindTarget) / r;
            current = MoveToward(current, unwindTarget, dt * r);
            dt = MathF.Max(0f, dt - unwindS);
        }
        return MoveToward(current, target, dt * applyRate);
    }

    /// <summary>Steady-state yaw rate the steering asks for (rad/s): single-track model with understeer gradient K,
    /// held to what the grip allows (frictionMargin x mu g / v). OSDS / van Zanten ESC reference.</summary>
    public static float ReferenceYaw(float speed, float steerDeg, float wheelbase, float understeerDegPerG, float mu, float frictionMargin = 1.1f)
    {
        float v = MathF.Max(MathF.Abs(speed), 1f);
        float k = understeerDegPerG * Rad / G;
        float r = v * MathF.Tan(steerDeg * Rad) / (wheelbase + k * v * v);
        float lim = frictionMargin * mu * G / v;
        return Math.Clamp(r, -lim, lim);
    }

    /// <summary>Oversteer measure (rad/s, ≥ 0): yaw beyond the reference past a dead band, plus a body side-slip term
    /// past a speed-dependent limit. Zero in ordinary driving, so the stabiliser never fights a clean turn-in.</summary>
    public static float Oversteer(float yawRate, float refYaw, float betaDeg, float speed,
                                  float deadbandAbs = 0.05f, float deadbandFrac = 0.15f,
                                  float betaLimitLowDeg = 8f, float betaLimitHighDeg = 4f, float betaGain = 2f)
    {
        float turn = MathF.Abs(yawRate) > 0.02f ? MathF.Sign(yawRate) : 0f;
        if (turn == 0f) return 0f;
        float excess = turn * (yawRate - refYaw);
        float over = MathF.Max(excess - (deadbandAbs + deadbandFrac * MathF.Abs(refYaw)), 0f);
        // tail out turning right: velocity left of the nose (beta < 0)
        float betaLimit = betaLimitLowDeg + (betaLimitHighDeg - betaLimitLowDeg) * SmoothStep(10f, 30f, MathF.Abs(speed));
        over += betaGain * MathF.Max(-turn * betaDeg - betaLimit, 0f) * Rad;
        return over;
    }

    /// <summary>One physics step of the whole steering chain. Pure function of its inputs + the previous angle.</summary>
    public struct Params
    {
        public float wheelbase, cgToFront, lockDeg, assistLateralG, slipSurplusDeg;
        public float applyRateDeg, returnRateDeg, catchRateDeg, countersteerMinBetaDeg;
        public float autoCountersteer;           // 0..1 share of betaFront added when tail out (stabiliser), 0 = off
        public float autoCsStartDeg, autoCsFullDeg;
    }

    public struct Result { public float steerDeg, capDeg, rangeLeft, rangeRight, betaFrontDeg; public bool catching, autoCs; }

    public static Result Step(in Params p, float prevSteerDeg, float input, float forwardSpeed, float lateralSpeed,
                              float yawRate, float betaDeg, float dt)
    {
        var r = new Result();
        input = Math.Clamp(float.IsNaN(input) ? 0f : input, -1f, 1f);
        r.capDeg = AvailableDeg(forwardSpeed, p.wheelbase, p.assistLateralG, p.slipSurplusDeg, p.lockDeg);
        r.betaFrontDeg = FrontSlipDeg(forwardSpeed, lateralSpeed, yawRate, p.cgToFront);
        r.rangeRight = RangeTowardDeg(r.capDeg, r.betaFrontDeg, 1f, p.slipSurplusDeg, p.lockDeg, p.countersteerMinBetaDeg);
        r.rangeLeft = RangeTowardDeg(r.capDeg, r.betaFrontDeg, -1f, p.slipSurplusDeg, p.lockDeg, p.countersteerMinBetaDeg);
        float target = input * (input > 0f ? r.rangeRight : r.rangeLeft);

        bool tail = TailOut(r.betaFrontDeg, yawRate, p.countersteerMinBetaDeg);
        // Auto counter-steer: only while the player is NOT already steering toward the slide (pre-PH1 it was added on
        // top of the player's own opposite lock: double correction, then a snap the other way), and faded in smoothly
        // from autoCsStartDeg (pre-PH1: a step at 6 deg).
        if (p.autoCountersteer > 0f && tail && target * r.betaFrontDeg <= 0f)
        {
            float w = SmoothStep(p.autoCsStartDeg, p.autoCsFullDeg, MathF.Abs(betaDeg));
            if (w > 0f) { target += r.betaFrontDeg * w * p.autoCountersteer; r.autoCs = true; }
        }
        target = Math.Clamp(target, -r.rangeLeft, r.rangeRight);

        float apply = p.applyRateDeg, ret = p.returnRateDeg;
        r.catching = tail && target * r.betaFrontDeg > 0f;
        if (r.catching) { apply = MathF.Max(apply, p.catchRateDeg); ret = MathF.Max(ret, p.catchRateDeg); }
        float prev = float.IsNaN(prevSteerDeg) || float.IsInfinity(prevSteerDeg) ? 0f : prevSteerDeg;
        r.steerDeg = Math.Clamp(Advance(prev, target, dt, apply, ret), -p.lockDeg, p.lockDeg);
        return r;
    }
}
