// PH1 / P002: a gauge needle that cannot spin. Pure C# (no UnityEngine) so the headless logic tests run it.
//
// The bug it replaces (CircularGauge.Set, pre-PH1): an explicit (semi-implicit Euler) spring, omega 18 rad/s critically
// damped, integrated with Time.unscaledDeltaTime. That scheme is only stable while omega*dt < 2*sqrt(2) - 2 = 0.83, i.e.
// dt < 46 ms. Any run of frames below ~22 fps (Editor, HD scene, shader warm-up, alt-tab, rewind scrub) makes the needle
// error grow ~x(omega*dt)^2 per frame: one 0.5 s hitch while the needle is moving spins it ~4 turns, 1 s ~19 turns,
// sustained 20 fps grows without bound to Infinity/NaN (then the needle is garbage for the rest of the session).
// unscaledDeltaTime is NOT capped by Time.maximumDeltaTime.
//
// This version: the exact closed-form step of a critically damped spring (unconditionally stable for any dt), dt
// clamped, the angle clamped to the dial, and NaN/Infinity reset to the target.
public struct GaugeNeedle
{
    public float Value;      // current needle position (same unit as the target: degrees, or 0..1)
    public float Velocity;   // per second
    public bool Valid;

    /// <summary>Largest dt one Step integrates (s). Longer frames are treated as this (the needle is a display).</summary>
    public const float MaxDt = 0.1f;

    public void Snap(float target) { Value = target; Velocity = 0f; Valid = true; }

    /// <summary>Moves toward <paramref name="target"/> with a critically damped spring of natural frequency
    /// <paramref name="omega"/> (rad/s). Result always lies in [min, max] (min may be greater than max: the order is
    /// irrelevant), is finite, and never overshoots the target by more than a critically damped spring can.</summary>
    public float Step(float target, float omega, float dt, float min, float max)
    {
        if (min > max) { float t = min; min = max; max = t; }
        if (!IsFinite(target)) target = Valid ? Value : min;
        target = Clamp(target, min, max);
        if (!Valid || !IsFinite(Value) || !IsFinite(Velocity)) { Snap(target); return Value; }
        if (!IsFinite(dt) || dt <= 0f) return Value;
        if (dt > MaxDt) dt = MaxDt;
        if (!(omega > 0f)) { Snap(target); return Value; }

        // e(t) = (e0 + (v0 + w e0) t) e^{-w t};  v(t) = (v0 - w (v0 + w e0) t) e^{-w t}
        float e0 = Value - target, v0 = Velocity;
        float k = v0 + omega * e0;
        float ex = System.MathF.Exp(-omega * dt);
        float e = (e0 + k * dt) * ex;
        float v = (v0 - omega * k * dt) * ex;
        Value = target + e; Velocity = v;
        if (Value < min) { Value = min; if (Velocity < 0f) Velocity = 0f; }
        else if (Value > max) { Value = max; if (Velocity > 0f) Velocity = 0f; }
        return Value;
    }

    static bool IsFinite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
    static float Clamp(float x, float a, float b) => x < a ? a : x > b ? b : x;
}
