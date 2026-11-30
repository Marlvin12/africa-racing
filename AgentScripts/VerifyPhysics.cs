// PH1 Play-mode acceptance tests (handling + gauge). Editor-only harness like AgentScripts/Verify.cs; goes next to it
// (AgentScripts/VerifyPhysics.cs) when PH1 is integrated. Every check returns one JSON line {check, pass, metrics}.
// Run each with the car's VehicleConfig.steerModel = GripLimited (and once with Legacy for the "before" numbers):
//   VerifyPhysics.SlipCalib()        units + peak of WheelHit.sidewaysSlip (sets steerSlipSurplusDeg)
//   VerifyPhysics.StepSteer(60|120)  keyboard step: yaw t90, overshoot, release return-to-centre, oscillation
//   VerifyPhysics.TurnRadius(30|60|120) full keyboard lock: steady radius / lateral g / beta
//   VerifyPhysics.SlalomSine()       0.5 Hz sine at 100 km/h, then hands off
//   VerifyPhysics.DriftRecover()     handbrake flick at 100 km/h, then hands off and opposite-lock recovery
//   VerifyPhysics.Robust()          0.5 s hitch mid-corner, gear changes, reset, reverse, pose jumps (no NaN / spin)
//   VerifyPhysics.GaugeSweep()       synthetic 0-300-0 km/h through a real CircularGauge with frame hitches
//   VerifyPhysics.GaugeInRace()      the HUD gauge through accel, gear shifts, forced hitches, reverse, teleport, rewind-style pose jumps
//   VerifyPhysics.All()              everything above, one line each
// Targets are in docs/PHYSICS_PLAN.md §5; change them there and here together.
// It calls Verify.TestPad, and `script run` compiles one file, so run it combined with Verify.cs:
//   { cat AgentScripts/Verify.cs; grep -v '^using ' AgentScripts/VerifyPhysics.cs; } > AgentScripts/Scratch/VP.cs
//   unity command script run --file AgentScripts/Scratch/VP.cs --entry VerifyPhysics.All --timeout 600
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

public static class VerifyPhysics
{
    // ---------------- helpers (Verify's are private; same behaviour) ----------------
    static string F(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("0.###", CultureInfo.InvariantCulture);
    static string J(string check, bool pass, params (string k, object v)[] m) =>
        "{\"check\":\"" + check + "\",\"pass\":" + (pass ? "true" : "false") + ",\"metrics\":{" +
        string.Join(",", m.Select(x => "\"" + x.k + "\":" + (x.v is float f ? F(f) : x.v is bool b ? (b ? "true" : "false") : x.v is int i ? i.ToString() : "\"" + x.v + "\""))) + "}}";

    const float PadX = 5000f;
    static void RequirePlay() { if (!Application.isPlaying) throw new System.Exception("VerifyPhysics needs Play mode"); }
    static CarController Player()
    {
        var loop = Object.FindFirstObjectByType<RaceManager>();
        if (loop && loop.car) return loop.car;
        return Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).First(c => !c.GetComponent<AIDriver>());
    }
    static void Drive(CarController c, float th, float st, bool hb, DriverInput.Source src = DriverInput.Source.Keyboard)
    {
        c.useExternalInput = true; c.InputEnabled = true; c.externalSteerSource = src;
        c.externalThrottle = th; c.externalSteer = st; c.externalHandbrake = hb;
    }
    static void Release(CarController c)
    {
        c.externalThrottle = 0f; c.externalSteer = 0f; c.externalHandbrake = false;
        c.externalSteerSource = DriverInput.Source.None; c.useExternalInput = false;
    }
    static async Task WaitFixed() { float f = Time.fixedTime; while (Mathf.Approximately(Time.fixedTime, f)) await Task.Delay(1); }
    static async Task NextFrame() { int f = Time.frameCount; while (Time.frameCount == f) await Task.Delay(1); }
    static float Yaw(Rigidbody rb, CarController c) => Vector3.Dot(rb.angularVelocity, c.transform.up);
    static float Heading(CarController c) => Vector3.SignedAngle(Vector3.right, Vector3.ProjectOnPlane(c.transform.forward, Vector3.up), Vector3.up);
    static float HoldLane(CarController c) => Mathf.Clamp(-Heading(c) * 0.08f + c.transform.position.z * 0.02f, -1f, 1f);
    static float HoldSpeed(CarController c, float kmh, float bias = 0.3f) => Mathf.Clamp(bias + (kmh - c.SpeedKmh) * 0.15f, -1f, 1f);

    static async Task<bool> SettleAt(CarController c, float kmh, float startX = PadX - 1900f)
    {
        Verify.TestPad(c, startX);
        for (int i = 0; i < 40; i++) { Drive(c, 0f, 0f, false); await WaitFixed(); }
        float end = Time.time + 25f;
        while (Time.time < end)
        {
            Drive(c, Mathf.Clamp((kmh - c.SpeedKmh) * 0.2f, -1f, 1f), HoldLane(c), false, DriverInput.Source.None);
            if (Mathf.Abs(kmh - c.SpeedKmh) < 1.5f && Mathf.Abs(Yaw(c.GetComponent<Rigidbody>(), c)) < 0.02f) return true;
            await WaitFixed();
        }
        return false;
    }

    static float FitRadius(List<Vector2> pts)
    {
        double sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0, sxz = 0, syz = 0, sz = 0; int n = pts.Count;
        foreach (var p in pts) { double x = p.x, y = p.y, z = x * x + y * y; sx += x; sy += y; sxx += x * x; syy += y * y; sxy += x * y; sxz += x * z; syz += y * z; sz += z; }
        double[,] A = { { sxx, sxy, sx }, { sxy, syy, sy }, { sx, sy, n } }; double[] B = { sxz, syz, sz };
        for (int i = 0; i < 3; i++) for (int j = i + 1; j < 3; j++) { double f = A[j, i] / A[i, i]; for (int k = i; k < 3; k++) A[j, k] -= f * A[i, k]; B[j] -= f * B[i]; }
        double[] X = new double[3];
        for (int i = 2; i >= 0; i--) { double acc = B[i]; for (int k = i + 1; k < 3; k++) acc -= A[i, k] * X[k]; X[i] = acc / A[i, i]; }
        double cx = X[0] / 2, cy = X[1] / 2;
        return (float)System.Math.Sqrt(X[2] + cx * cx + cy * cy);
    }

    // ---------------- SlipCalib ----------------
    // Ramp steer at 70 km/h (0.02 /s of the input, tiny so the car stays near steady state) and log, per step: front
    // geometric slip angle (steer - betaFront, deg), WheelHit.sidewaysSlip of the outer front, lateral g. Reports the
    // slip-unit ratio (deg per unit of sidewaysSlip) and the geometric front slip at peak lateral g = steerSlipSurplusDeg.
    public static async Task<string> SlipCalib(float kmh = 70f)
    {
        RequirePlay();
        var c = Player(); var rb = c.GetComponent<Rigidbody>();
        bool ok = await SettleAt(c, kmh);
        float u = 0f, bestG = 0f, slipAtPeak = float.NaN; var ratios = new List<float>();
        try
        {
            while (u < 1f)
            {
                u += 0.02f * Time.fixedDeltaTime;
                Drive(c, HoldSpeed(c, kmh), u, false, DriverInput.Source.Wheel);
                await WaitFixed();
                float g = Mathf.Abs(Yaw(rb, c) * c.Speed) / 9.81f;
                float geo = c.SteerAngleDeg - c.FrontSlipDeg;
                if (c.wheels[0].GetGroundHit(out var h) && Mathf.Abs(h.sidewaysSlip) > 0.01f && Mathf.Abs(geo) > 0.5f && Mathf.Abs(geo) < 12f)
                    ratios.Add(Mathf.Abs(geo / h.sidewaysSlip));
                if (g > bestG) { bestG = g; slipAtPeak = Mathf.Abs(geo); }
                if (Mathf.Abs(c.SlipAngleDeg) > 10f) break;
            }
        }
        finally { Drive(c, 0f, 0f, false); Release(c); }
        ratios.Sort();
        float med = ratios.Count > 0 ? ratios[ratios.Count / 2] : float.NaN;
        return J("SlipCalib", ok && ratios.Count > 20, ("settled", ok), ("degPerSidewaysSlipUnit", med), ("peakLatG", bestG),
                 ("frontGeoSlipAtPeakDeg", slipAtPeak), ("suggestSurplusDeg", slipAtPeak), ("samples", ratios.Count));
    }

    // ---------------- StepSteer ----------------
    // Straight at kmh, keyboard full step for 2.5 s (speed held), then release for 2 s.
    // Pass: yaw t90 ≤ 0.45 s (60) / 0.55 s (120); overshoot ≤ 15 %; |beta| < 10°; after release |yaw| < 10 % of steady
    // within 0.8 s and at most 1 sign change of yaw (no fishtail); no NaN.
    public static async Task<string> StepSteer(float kmh = 60f)
    {
        RequirePlay();
        var c = Player(); var rb = c.GetComponent<Rigidbody>();
        bool ok = await SettleAt(c, kmh);
        var yaws = new List<float>(); var times = new List<float>(); float maxBeta = 0f; bool nan = false;
        float t0 = Time.fixedTime;
        try
        {
            while (Time.fixedTime - t0 < 2.5f)
            {
                Drive(c, HoldSpeed(c, kmh), 1f, false); await WaitFixed();
                yaws.Add(Yaw(rb, c)); times.Add(Time.fixedTime - t0);
                maxBeta = Mathf.Max(maxBeta, Mathf.Abs(c.SlipAngleDeg)); nan |= float.IsNaN(rb.position.x);
            }
            float steady = yaws.Skip(yaws.Count * 3 / 4).Average();
            float t90 = float.NaN; for (int i = 0; i < yaws.Count; i++) if (yaws[i] >= 0.9f * steady) { t90 = times[i]; break; }
            float peak = yaws.Max(), overshoot = steady > 1e-3f ? (peak - steady) / steady : float.NaN;
            float tr = Time.fixedTime, tBack = float.NaN; int flips = 0; float last = steady;
            while (Time.fixedTime - tr < 2f)
            {
                Drive(c, HoldSpeed(c, kmh), 0f, false); await WaitFixed();
                float y = Yaw(rb, c);
                if (float.IsNaN(tBack) && Mathf.Abs(y) < 0.1f * Mathf.Abs(steady)) tBack = Time.fixedTime - tr;
                if (Mathf.Abs(y) > 0.02f && Mathf.Sign(y) != Mathf.Sign(last)) { flips++; last = y; }
                maxBeta = Mathf.Max(maxBeta, Mathf.Abs(c.SlipAngleDeg));
            }
            float t90Max = kmh <= 80f ? 0.45f : 0.55f;
            bool pass = ok && !nan && t90 <= t90Max && overshoot <= 0.15f && maxBeta < 10f && tBack <= 0.8f && flips <= 1;
            return J("StepSteer" + (int)kmh, pass, ("settled", ok), ("yawT90", t90), ("t90Max", t90Max), ("overshoot", overshoot),
                     ("steadyYaw", steady), ("steadyLatG", Mathf.Abs(steady * kmh / 3.6f / 9.81f)), ("maxBetaDeg", maxBeta),
                     ("returnT", tBack), ("yawSignFlips", flips), ("steerDegSteady", c.MaxSteerAngle), ("nan", nan));
        }
        finally { Drive(c, 0f, 0f, false); Release(c); }
    }

    // ---------------- TurnRadius ----------------
    // Full keyboard lock 6 s at a held speed, circle fitted over the last 4 s.
    // Targets: 30 km/h R ≤ 11 m; 60 km/h 17-26 m (= Verify.LockRadius60's band); 120 km/h lateral g 0.95-1.95
    // (S2: the 1.35 cap assumed the 92 km/h skidpad g; with downforce the GT3 R holds 1.78 g at 120, beta 5.7°); beta < 10°; no spin.
    public static async Task<string> TurnRadius(float kmh = 60f)
    {
        RequirePlay();
        var c = Player(); var rb = c.GetComponent<Rigidbody>();
        bool ok = await SettleAt(c, kmh, PadX - 200f);
        var pts = new List<Vector2>(); float maxBeta = 0f, gSum = 0f; int gN = 0; float t0 = Time.fixedTime;
        // PH1 S2: at 120 km/h the car pulls ~1.8 g (R ~60 m), so a 6 s circle leaves the 200 m pad after ~4.5 s and
        // the off-pad slide (beta 15-18 deg) polluted the fit. Fast runs: 4 s, sampled from 1.5 s (stays on the pad).
        float dur = kmh > 80f ? 4f : 6f, from = kmh > 80f ? 1.5f : 2f;
        try
        {
            while (Time.fixedTime - t0 < dur)
            {
                Drive(c, HoldSpeed(c, kmh), 1f, false); await WaitFixed();
                if (Time.fixedTime - t0 > from)
                {
                    pts.Add(new Vector2(c.transform.position.x, c.transform.position.z));
                    maxBeta = Mathf.Max(maxBeta, Mathf.Abs(c.SlipAngleDeg));
                    gSum += Mathf.Abs(Yaw(rb, c) * c.Speed) / 9.81f; gN++;
                }
            }
        }
        finally { Drive(c, 0f, 0f, false); Release(c); }
        float R = pts.Count > 10 ? FitRadius(pts) : float.NaN, g = gN > 0 ? gSum / gN : 0f;
        bool inBand = kmh <= 40f ? R <= 11f : kmh <= 80f ? R >= 17f && R <= 26f : g >= 0.95f && g <= 1.95f;   // PH1 S2: upper 1.35 → 1.95 (measured limit at 120 incl. downforce)
        return J("TurnRadius" + (int)kmh, ok && inBand && maxBeta < 10f, ("settled", ok), ("radius", R), ("latG", g),
                 ("maxBetaDeg", maxBeta), ("lockDeg", c.MaxSteerAt(kmh / 3.6f)));
    }

    // ---------------- SlalomSine ----------------
    // 100 km/h, keyboard steer = sign(sin(2π·0.5·t)) (a player tapping left/right) for 8 s, then hands off 2 s.
    // Pass: |beta| < 8° throughout, no spin, beta < 2° within 1.5 s of hands off, stabiliser never flips the car's yaw
    // against the input for more than 0.3 s.
    public static async Task<string> SlalomSine(float kmh = 100f)
    {
        RequirePlay();
        var c = Player(); var rb = c.GetComponent<Rigidbody>();
        bool ok = await SettleAt(c, kmh);
        float maxBeta = 0f, against = 0f, maxAgainst = 0f, t0 = Time.fixedTime, settle = float.NaN;
        try
        {
            while (Time.fixedTime - t0 < 8f)
            {
                float s = Mathf.Sign(Mathf.Sin(Mathf.PI * (Time.fixedTime - t0)));
                Drive(c, HoldSpeed(c, kmh), s, false); await WaitFixed();
                maxBeta = Mathf.Max(maxBeta, Mathf.Abs(c.SlipAngleDeg));
                // yaw opposite to a steer that has been held > 0.6 s = the car not answering the wheel
                float phase = Mathf.Repeat(Time.fixedTime - t0, 1f);
                bool held = phase > 0.6f;
                against = held && Yaw(rb, c) * s < -0.05f ? against + Time.fixedDeltaTime : 0f;
                maxAgainst = Mathf.Max(maxAgainst, against);
            }
            float tr = Time.fixedTime;
            while (Time.fixedTime - tr < 2f)
            {
                Drive(c, HoldSpeed(c, kmh), 0f, false); await WaitFixed();
                if (float.IsNaN(settle) && Mathf.Abs(c.SlipAngleDeg) < 2f && Mathf.Abs(Yaw(rb, c)) < 0.05f) settle = Time.fixedTime - tr;
            }
        }
        finally { Drive(c, 0f, 0f, false); Release(c); }
        bool pass = ok && maxBeta < 8f && settle <= 1.5f && maxAgainst <= 0.3f;
        return J("SlalomSine", pass, ("settled", ok), ("maxBetaDeg", maxBeta), ("handsOffSettleS", settle), ("maxYawAgainstInputS", maxAgainst));
    }

    // ---------------- DriftRecover ----------------
    // 100 km/h: steer right + handbrake 0.7 s (drift initiation), release; A) hands off: with the stabiliser (Standard
    // preset) |beta| < 5° within 2.0 s; B) player opposite lock (steer -0.6 for 0.8 s, then 0): < 5° within 1.6 s,
    // and the yaw must not swing past -50 % of its peak (no tank-slapper). Both: beta peak ≥ 15° (it did drift), no spin.
    public static async Task<string> DriftRecover(float kmh = 100f)
    {
        RequirePlay();
        var c = Player(); var rb = c.GetComponent<Rigidbody>();
        var res = new List<(string, object)>(); bool pass = true;
        for (int mode = 0; mode < 2; mode++)
        {
            bool ok = await SettleAt(c, kmh);
            float peakBeta = 0f, peakYaw = 0f, minYaw = 0f, rec = float.NaN; bool spin = false;
            float t0 = Time.fixedTime;
            try
            {
                while (Time.fixedTime - t0 < 0.7f)
                {
                    Drive(c, 0.4f, 1f, true); await WaitFixed();
                    peakBeta = Mathf.Max(peakBeta, Mathf.Abs(c.SlipAngleDeg)); peakYaw = Mathf.Max(peakYaw, Yaw(rb, c));
                }
                float tr = Time.fixedTime;
                while (Time.fixedTime - tr < 3f)
                {
                    float t = Time.fixedTime - tr;
                    float st = mode == 1 && t < 0.8f ? -0.6f : 0f;
                    Drive(c, 0.4f, st, false); await WaitFixed();
                    float b = Mathf.Abs(c.SlipAngleDeg), y = Yaw(rb, c);
                    peakBeta = Mathf.Max(peakBeta, b); peakYaw = Mathf.Max(peakYaw, y); minYaw = Mathf.Min(minYaw, y);
                    if (b > 90f || Vector3.Dot(c.transform.forward, rb.linearVelocity) < 0f) spin = true;
                    if (float.IsNaN(rec) && t > 0.2f && b < 5f) rec = t;
                }
            }
            finally { Drive(c, 0f, 0f, false); Release(c); }
            float limit = mode == 0 ? 2.0f : 1.6f;
            bool p = ok && peakBeta >= 15f && !spin && rec <= limit && (mode == 0 || minYaw > -0.5f * peakYaw);
            pass &= p;
            string tag = mode == 0 ? "handsOff" : "oppositeLock";
            res.Add((tag + "PeakBeta", peakBeta)); res.Add((tag + "RecoverS", rec)); res.Add((tag + "Spin", spin));
            res.Add((tag + "YawSwing", peakYaw > 0f ? -minYaw / peakYaw : 0f)); res.Add((tag + "Pass", p));
        }
        return J("DriftRecover", pass, res.ToArray());
    }

    // ---------------- Gauge ----------------
    static bool NeedleOk(float d) => !float.IsNaN(d) && d >= -45f - 0.01f && d <= 225f + 0.01f;

    // A real CircularGauge on a temporary canvas, driven 0 → 300 → 0 km/h at 60 fps with hitches of 0.3 / 0.6 / 1.5 s
    // (dt fed in) and a 20 fps stretch. Pass: needle always on the dial, finite, total travel ≤ 1.15 × the dial's travel
    // (no circling), per-frame jump ≤ 120°, final error < 1°.
    public static async Task<string> GaugeSweep()
    {
        RequirePlay();
        var go = new GameObject("PH1 Gauge Canvas", typeof(Canvas));
        try
        {
            var g = CircularGauge.Create(go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, 300f, 300f);
            await NextFrame();
            float last = g.NeedleDeg, travel = 0f, maxJump = 0f; bool okAll = true; int n = 0;
            var seq = new List<(float dt, float kmh)>();
            for (int i = 0; i <= 600; i++) seq.Add((1f / 60f, i * 0.5f));                 // 0 → 300 in 10 s
            seq.Insert(200, (0.3f, 100f)); seq.Insert(400, (0.6f, 200f)); seq.Insert(500, (1.5f, 250f));
            for (int i = 0; i < 60; i++) seq.Add((1f / 20f, 300f - i * 5f));               // 20 fps stretch 300 → 0
            for (int i = 0; i < 120; i++) seq.Add((1f / 60f, 0f));
            float path = 0f, prevK = 0f;
            foreach (var (dt, kmh) in seq)
            {
                g.Set(kmh, kmh / 300f, 1 + (int)(kmh / 50f), dt);
                float d = g.NeedleDeg; okAll &= NeedleOk(d);
                maxJump = Mathf.Max(maxJump, Mathf.Abs(d - last)); travel += Mathf.Abs(d - last); last = d; n++;
                path += Mathf.Abs(kmh - prevK) / 300f * 270f; prevK = kmh;
            }
            float finalErr = Mathf.Abs(g.NeedleDeg - 225f);
            bool pass = okAll && travel <= 1.15f * path + 5f && maxJump <= 120f && finalErr < 1f;
            return J("GaugeSweep", pass, ("onDial", okAll), ("travelDeg", travel), ("targetPathDeg", path), ("maxJumpDeg", maxJump), ("finalErrDeg", finalErr), ("frames", n));
        }
        finally { Object.Destroy(go); }
    }

    // The race HUD's gauge, real frames: 8 s full throttle (gear shifts), three forced main-thread hitches (0.25, 0.6,
    // 1.2 s, i.e. real unscaled frames), reverse 3 s, Teleport (reset) at speed, RestorePose jumps 0 ↔ 50 m/s every
    // frame for 1 s (rewind scrub), at 60 fps and under a forced ~15 fps (Application.targetFrameRate).
    // Pass: needle on the dial and finite every frame; never more than 1.1 turns of travel in any 1 s window.
    public static async Task<string> GaugeInRace()
    {
        RequirePlay();
        var c = Player(); var rb = c.GetComponent<Rigidbody>();
        var g = Object.FindFirstObjectByType<CircularGauge>();
        if (!g) return J("GaugeInRace", false, ("note", "no CircularGauge in the scene (needs a race scene with the HUD)"));
        int fpsBefore = Application.targetFrameRate;
        var window = new Queue<(float t, float d)>(); float worstWindow = 0f, last = g.NeedleDeg; bool okAll = true; int frames = 0;
        void Sample()
        {
            float d = g.NeedleDeg; okAll &= NeedleOk(d); frames++;
            float now = Time.realtimeSinceStartup, step = Mathf.Abs(d - last); last = d;
            window.Enqueue((now, step));
            while (window.Count > 0 && now - window.Peek().t > 1f) window.Dequeue();
            worstWindow = Mathf.Max(worstWindow, window.Sum(w => w.d) / 360f);
        }
        async Task For(float seconds, System.Action each)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) { each(); await NextFrame(); Sample(); }
        }
        try
        {
            foreach (int fps in new[] { -1, 15 })
            {
                Application.targetFrameRate = fps;
                Verify.TestPad(c, PadX - 1900f);
                await For(8f, () => Drive(c, 1f, HoldLane(c), false));
                foreach (int ms in new[] { 250, 600, 1200 }) { System.Threading.Thread.Sleep(ms); await NextFrame(); Sample(); await For(0.3f, () => Drive(c, 1f, HoldLane(c), false)); }
                await For(2f, () => Drive(c, -1f, 0f, false));                               // brake to a stop
                await For(3f, () => Drive(c, -1f, 0f, false));                               // reverse
                c.Teleport(c.transform.position + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.right)); // reset at speed
                await For(0.5f, () => Drive(c, 0f, 0f, false));
                Vector3 pos = c.transform.position; Quaternion rot = c.transform.rotation; int k = 0;
                await For(1f, () => { c.RestorePose(pos, rot, (k++ % 2 == 0 ? 50f : 0f) * c.transform.forward, Vector3.zero); });
                await For(1f, () => Drive(c, 0f, 0f, false));
            }
        }
        finally { Application.targetFrameRate = fpsBefore; Drive(c, 0f, 0f, false); Release(c); }
        bool pass = okAll && worstWindow <= 1.1f;
        return J("GaugeInRace", pass, ("onDialEveryFrame", okAll), ("worstTurnsPerSecond", worstWindow), ("frames", frames));
    }

    // ---------------- Robust (PH1 S2) ----------------
    // Car-side robustness of the steering model: a 100 km/h half-lock turn with a forced 0.5 s main-thread hitch
    // mid-corner, manual gear changes mid-corner, reverse at full lock, Teleport (reset) mid-turn, RestorePose jumps.
    // Pass: no NaN anywhere, no spin (beta < 60°, still moving forward after the hitch), steer angle back to 0 after the
    // reset, reverse speed > 5 km/h, |steer| never above the lock.
    public static async Task<string> Robust(float kmh = 100f)
    {
        RequirePlay();
        var c = Player(); var rb = c.GetComponent<Rigidbody>();
        bool ok = await SettleAt(c, kmh); bool nan = false, spin = false; float maxBeta = 0f, maxSteer = 0f;
        void Probe() { nan |= float.IsNaN(rb.position.x) || float.IsNaN(c.SteerAngleDeg) || float.IsNaN(rb.angularVelocity.y);
                       maxBeta = Mathf.Max(maxBeta, Mathf.Abs(c.SlipAngleDeg)); maxSteer = Mathf.Max(maxSteer, Mathf.Abs(c.SteerAngleDeg)); }
        float steerAfterReset = float.NaN, revKmh = 0f;
        try
        {
            float t0 = Time.fixedTime;
            while (Time.fixedTime - t0 < 1f) { Drive(c, HoldSpeed(c, kmh), 0.5f); await WaitFixed(); Probe(); }
            System.Threading.Thread.Sleep(500); await NextFrame();
            t0 = Time.fixedTime;
            while (Time.fixedTime - t0 < 1.5f) { Drive(c, HoldSpeed(c, kmh), 0.5f); await WaitFixed(); Probe(); }
            spin |= maxBeta > 60f || Vector3.Dot(c.transform.forward, rb.linearVelocity) < 0f;
            c.externalShift = -1; t0 = Time.fixedTime;
            while (Time.fixedTime - t0 < 0.8f) { Drive(c, HoldSpeed(c, kmh), 0.5f); await WaitFixed(); Probe(); }
            c.externalShift = 1; t0 = Time.fixedTime;
            while (Time.fixedTime - t0 < 0.8f) { Drive(c, HoldSpeed(c, kmh), 0.5f); await WaitFixed(); Probe(); }
            spin |= maxBeta > 60f;
            if (c.Drivetrain != null) c.Drivetrain.Automatic = true;   // externalShift switched to manual
            c.Teleport(c.transform.position + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.right));
            steerAfterReset = c.SteerAngleDeg;
            Verify.TestPad(c, PadX - 1900f);
            for (int i = 0; i < 60; i++) { Drive(c, -1f, 0f, false); await WaitFixed(); Probe(); }
            t0 = Time.fixedTime;
            while (c.SpeedKmh > 1f && Time.fixedTime - t0 < 20f) { Drive(c, -1f, 0f, false); await WaitFixed(); }
            t0 = Time.fixedTime;
            while (Time.fixedTime - t0 < 3f) { Drive(c, -1f, 1f, false); await WaitFixed(); Probe(); revKmh = Mathf.Max(revKmh, -Vector3.Dot(rb.linearVelocity, c.transform.forward) * 3.6f); }
            Vector3 pos = c.transform.position; Quaternion rot = c.transform.rotation;
            for (int i = 0; i < 30; i++) { c.RestorePose(pos, rot, (i % 2 == 0 ? 40f : 0f) * c.transform.forward, Vector3.zero); await WaitFixed(); Probe(); }
        }
        finally { Drive(c, 0f, 0f, false); Release(c); c.externalShift = 0; if (c.Drivetrain != null) c.Drivetrain.Automatic = true; }
        bool pass = ok && !nan && !spin && Mathf.Abs(steerAfterReset) < 0.01f && revKmh > 5f && maxSteer <= c.maxSteerLow + 0.01f;
        return J("Robust", pass, ("settled", ok), ("nan", nan), ("spin", spin), ("maxBetaDeg", maxBeta), ("maxSteerDeg", maxSteer),
                 ("steerAfterReset", steerAfterReset), ("reverseKmh", revKmh), ("steerModel", c.config ? c.config.steerModel.ToString() : "?"));
    }
    static void Drive(CarController c, float th, float st) => Drive(c, th, st, false);

    public static async Task<string> All()
    {
        var lines = new List<string>
        {
            await SlipCalib(), await StepSteer(60f), await StepSteer(120f), await TurnRadius(30f), await TurnRadius(60f),
            await TurnRadius(120f), await SlalomSine(), await DriftRecover(), await Robust(), await GaugeSweep(), await GaugeInRace(),
        };
        return string.Join("\n", lines);
    }
}
#endif
