// Play-mode verification harness for Sunscar Run. Run while the Editor is in Play mode:
//   unity command script run --file AgentScripts/Verify.cs --entry Verify.<Check> --timeout 300
// Every entry returns JSON {"check":..., "pass":bool, "metrics":{...}}.
// Nothing here is game code: it drives the player car through CarController's external-input override.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

public static class Verify
{
    // ---------------- helpers ----------------
    static string F(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("0.####", CultureInfo.InvariantCulture);

    class Json
    {
        readonly List<string> kv = new List<string>();
        public Json Add(string k, float v) { kv.Add($"\"{k}\":{F(v)}"); return this; }
        public Json Add(string k, int v) { kv.Add($"\"{k}\":{v}"); return this; }
        public Json Add(string k, bool v) { kv.Add($"\"{k}\":{(v ? "true" : "false")}"); return this; }
        public Json Add(string k, string v) { kv.Add($"\"{k}\":\"{v.Replace("\"", "'")}\""); return this; }
        public Json Raw(string k, string json) { kv.Add($"\"{k}\":{json}"); return this; }
        public override string ToString() => "{" + string.Join(",", kv) + "}";
    }

    static string Result(string check, bool pass, Json metrics, string note = null)
    {
        var j = new Json().Add("check", check).Add("pass", pass);
        if (note != null) j.Add("note", note);
        return j.Raw("metrics", metrics.ToString()).ToString();
    }

    static void RequirePlay() { if (!Application.isPlaying) throw new System.Exception("Verify needs Play mode"); RaceRecords.CloudEnabled = false; }   // FIX-RF1-1: tests never touch Cloud Save

    static CarController Player()
    {
        var loop = Object.FindFirstObjectByType<RaceManager>();
        if (loop && loop.car) return loop.car;
        return Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).First(c => !c.GetComponent<AIDriver>());
    }

    // Waits for game time to pass (the Editor keeps pumping between polls).
    static async Task WaitGame(float seconds, System.Action perTick = null)
    {
        float end = Time.time + seconds;
        while (Time.time < end) { perTick?.Invoke(); await Task.Delay(5); }
    }

    static void Drive(CarController c, float throttle, float steer, bool handbrake)
    {
        c.useExternalInput = true; c.InputEnabled = true;
        c.externalThrottle = throttle; c.externalSteer = steer; c.externalHandbrake = handbrake;
    }

    static void Release(CarController c)
    {
        c.externalThrottle = 0f; c.externalSteer = 0f; c.externalHandbrake = false;
        c.useExternalInput = false;
    }

    static float SlipDeg(Rigidbody rb, Transform t)
    {
        Vector3 v = rb.linearVelocity; v.y = 0f;
        if (v.magnitude < 3f) return 0f;
        Vector3 f = t.forward; f.y = 0f;
        return Vector3.Angle(f, v);
    }

    // ---------------- TestPad ----------------
    const float PadX = 5000f, PadTop = 1f;
    static BoxCollider pad;

    // Play mode only: a 4 km x 200 m flat box at x = +5000 with Surface{grip = 1}; the car goes on it heading +X.
    // Play-mode objects vanish when Play mode stops.
    public static BoxCollider TestPad(CarController c, float startX = PadX - 1900f)
    {
        RequirePlay();
        if (!pad)
        {
            var go = GameObject.Find("Verify TestPad");
            if (!go) go = new GameObject("Verify TestPad");
            pad = go.GetComponent<BoxCollider>();
            if (!pad) pad = go.AddComponent<BoxCollider>();
            go.transform.position = new Vector3(PadX, PadTop - 0.5f, 0f);
            pad.size = new Vector3(4000f, 1f, 200f);
            var s = go.GetComponent<Surface>();
            if (!s) s = go.AddComponent<Surface>();
            s.grip = 1f; s.topSpeedFactor = 1f; s.extraDrag = 0f; s.kicksDust = false;
        }
        c.Teleport(new Vector3(startX, PadTop + 0.05f, 0f), Quaternion.LookRotation(Vector3.right));
        return pad;
    }

    // Hold heading +X while bringing the car to a target speed (P-controller on throttle).
    static async Task<bool> AccelTo(CarController c, float kmh, float timeout = 25f)
    {
        float end = Time.time + timeout;
        while (Time.time < end)
        {
            float err = kmh - c.SpeedKmh;
            float heading = Vector3.SignedAngle(Vector3.right, Vector3.ProjectOnPlane(c.transform.forward, Vector3.up), Vector3.up);
            float lat = c.transform.position.z;
            Drive(c, Mathf.Clamp(err * 0.2f, -1f, 1f), Mathf.Clamp(-heading * 0.08f + lat * 0.02f, -1f, 1f), false);
            if (Mathf.Abs(err) < 1.5f) return true;
            await Task.Delay(5);
        }
        return false;
    }

    // ---------------- RideHeight ----------------
    // Waits 2 s game time (race in Ready), then for every car: wheel pose vs stored hub rest position,
    // body clearance vs the model's design clearance, residual speed.
    public static async Task<string> RideHeight()
    {
        RequirePlay();
        await WaitGame(2f);
        var cars = Object.FindObjectsByType<CarController>(FindObjectsSortMode.InstanceID);
        bool pass = cars.Length > 0;
        var per = new List<string>();
        float worstHub = 0f, worstClear = 0f, worstV = 0f;
        foreach (var c in cars)
        {
            var rb = c.GetComponent<Rigidbody>();
            float maxHub = 0f;
            float hubBottomLocal = 0f;
            for (int i = 0; i < 4; i++)
            {
                c.wheels[i].GetWorldPose(out var p, out _);
                Vector3 rest = c.transform.TransformPoint(c.hubRestLocal[i]);
                maxHub = Mathf.Max(maxHub, Mathf.Abs(Vector3.Dot(p - rest, c.transform.up)));
                hubBottomLocal += (c.hubRestLocal[i].y - c.wheels[i].radius) / 4f;
            }
            // Lowest body renderer (wheels live under their own pivots, not under Body)
            var rs = c.bodyVisual.GetComponentsInChildren<Renderer>(false);
            float bodyMinWorld = rs.Min(r => r.bounds.min.y);
            float bodyMinLocal = rs.Min(r => c.transform.InverseTransformPoint(r.bounds.center - Vector3.up * r.bounds.extents.y).y);
            float design = bodyMinLocal - hubBottomLocal;
            float road = float.NaN;
            var hits = Physics.RaycastAll(c.transform.position + Vector3.up * 2f, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.rigidbody != rb).OrderBy(h => h.distance).ToArray();
            if (hits.Length > 0) road = hits[0].point.y;
            float clear = bodyMinWorld - road;
            float v = rb.linearVelocity.magnitude;
            bool ok = maxHub < 0.008f && Mathf.Abs(clear - design) < 0.01f && v < 0.02f;
            pass &= ok;
            worstHub = Mathf.Max(worstHub, maxHub);
            worstClear = Mathf.Max(worstClear, Mathf.Abs(clear - design));
            worstV = Mathf.Max(worstV, v);
            per.Add(new Json().Add("car", c.name.Split('(')[0].Trim())
                .Add("hubErr", maxHub).Add("bodyClear", clear).Add("design", design).Add("speed", v).Add("ok", ok).ToString());
        }
        var m = new Json().Add("cars", cars.Length).Add("worstHubErr", worstHub).Add("worstClearErr", worstClear)
            .Add("worstSpeed", worstV).Add("fixedDeltaTime", Time.fixedDeltaTime).Raw("perCar", "[" + string.Join(",", per) + "]");
        return Result("RideHeight", pass, m);
    }

    // ---------------- Slalom ----------------
    // On the test pad at 120 km/h: full-lock handbrake alternating every 1.2 s for 6 s; then the same with
    // handbrake and no steer (must not behave like a brake lock: speed after 3 s > 40 km/h).
    public static async Task<string> Slalom()
    {
        RequirePlay();
        var c = Player();
        var rb = c.GetComponent<Rigidbody>();
        var box = c.GetComponent<BoxCollider>();

        // Part A: alternating full lock + handbrake
        var padCol = TestPad(c);
        await WaitGame(0.5f);
        bool reachedA = await AccelTo(c, 120f);
        float vStartA = c.SpeedKmh;
        float maxYaw = 0f, maxSlip = 0f, maxDy = 0f; int roadContacts = 0; bool nan = false;
        float lastY = c.transform.position.y; float minUp = 1f;
        float t0 = Time.time;
        await WaitGame(6f, () =>
        {
            float t = Time.time - t0;
            float s = ((int)(t / 1.2f)) % 2 == 0 ? 1f : -1f;
            Drive(c, 0f, s, true);
            Vector3 p = c.transform.position;
            if (float.IsNaN(p.x) || float.IsNaN(rb.linearVelocity.x)) nan = true;
            maxYaw = Mathf.Max(maxYaw, Mathf.Abs(rb.angularVelocity.y));
            maxSlip = Mathf.Max(maxSlip, SlipDeg(rb, c.transform));
            maxDy = Mathf.Max(maxDy, Mathf.Abs(p.y - lastY)); lastY = p.y;
            minUp = Mathf.Min(minUp, Vector3.Dot(c.transform.up, Vector3.up));
            if (Physics.ComputePenetration(box, box.transform.position, box.transform.rotation,
                padCol, padCol.transform.position, padCol.transform.rotation, out _, out _)) roadContacts++;
        });
        float vEndA = c.SpeedKmh;

        // Part B: straight handbrake, no steer
        TestPad(c);
        await WaitGame(0.5f);
        bool reachedB = await AccelTo(c, 120f);
        float vStartB = c.SpeedKmh;
        float maxSlipB = 0f;
        await WaitGame(3f, () => { Drive(c, 0f, 0f, true); maxSlipB = Mathf.Max(maxSlipB, SlipDeg(rb, c.transform)); });
        float vAfter3 = c.SpeedKmh;
        Release(c);
        Drive(c, 0f, 0f, false); Release(c);

        bool passA = roadContacts == 0 && !nan && maxYaw < 6f && maxDy < 0.3f;
        bool passB = vAfter3 > 40f;
        var m = new Json().Add("reached120", reachedA && reachedB).Add("vStartA", vStartA).Add("vEndA", vEndA)
            .Add("maxYawRate", maxYaw).Add("maxSlipDeg", maxSlip).Add("spin", maxSlip > 90f ? "spin (normal)" : "no spin")
            .Add("roadContacts", roadContacts).Add("nan", nan).Add("maxDyStep", maxDy).Add("minUpDot", minUp)
            .Add("vStartB", vStartB).Add("handbrakeStraightAfter3s", vAfter3).Add("maxSlipB", maxSlipB)
            .Add("passSlalom", passA).Add("passHandbrakeStraight", passB);
        c.Teleport(c.transform.position, Quaternion.LookRotation(Vector3.right));
        return Result("Slalom", passA && passB, m);
    }

    // ---------------- Brake100 (GAME_DESIGN_PLAN §1.5 T3) ----------------
    // Two stops from 100 km/h on the pad.
    // 1) Stock brakes: 30-38 m (scaled to exactly 100), heading Δ < 2°, no lock. At the stock 1300 N·m the brake sits
    //    below the tyre limit (slip ≈ −0.25 at speed), so ABS correctly stays idle; the check asserts that no wheel
    //    goes past −absSlip above 10 km/h without ABS engaged (slip near the stop is meaningless: v→0, brake 0).
    // 2) Over-braked (absTestTorque, above the grip limit): ABS must engage (≥ 10 % of samples above 10 km/h),
    //    still no lock (< 0.2 s past −0.5 above 10 km/h) and heading Δ < 2°.
    public const float AbsTestTorque = 2000f;

    public static async Task<string> Brake100(float brakeTorqueOverride = 0f)
    {
        RequirePlay();
        var c = Player();
        if (brakeTorqueOverride > 0f)
        {
            var only = await BrakeRun(c, brakeTorqueOverride);
            return Result("Brake100", only.reached, only.ToJson(c));
        }
        var stock = await BrakeRun(c, 0f);
        var over = await BrakeRun(c, AbsTestTorque);
        bool stockOk = stock.reached && stock.d100 >= 30f && stock.d100 <= 38f && stock.dHead < 2f && stock.lockTime < 0.2f
            && stock.unprotectedTicks == 0;
        bool absOk = over.reached && over.AbsFracFast >= 0.10f && over.lockTime < 0.2f && over.dHead < 2f;
        var m = new Json().Raw("stock", stock.ToJson(c).ToString()).Raw("overBraked", over.ToJson(c).ToString())
            .Add("stockPass", stockOk).Add("absEngagedPass", absOk);
        return Result("Brake100", stockOk && absOk, m);
    }

    class BrakeStats
    {
        public bool reached; public float torque, v0, dist, d100, stopTime, dHead, lockTime, minSlip, minSlipFast;
        public int ticks, ticksFast, absTicks, absTicksFast, unprotectedTicks;
        public float AbsFracFast => ticksFast > 0 ? (float)absTicksFast / ticksFast : 0f;
        public Json ToJson(CarController c) => new Json().Add("brakeTorque", torque).Add("v0", v0).Add("distance", dist)
            .Add("distanceAt100", d100).Add("stopTime", stopTime).Add("headingDeltaDeg", dHead)
            .Add("absActiveFrac", ticks > 0 ? (float)absTicks / ticks : 0f).Add("absActiveFracAbove10", AbsFracFast)
            .Add("minForwardSlip", minSlip).Add("minForwardSlipAbove10", minSlipFast).Add("absSlip", c.absSlip)
            .Add("unprotectedTicks", unprotectedTicks).Add("lockTimeBelowMinus05", lockTime);
    }

    static async Task<BrakeStats> BrakeRun(CarController c, float torque)
    {
        var st = new BrakeStats();
        float brakeWas = c.brakeTorque;
        if (torque > 0f) c.brakeTorque = torque;
        st.torque = c.brakeTorque;
        try
        {
            var rb = c.GetComponent<Rigidbody>();
            TestPad(c);
            await WaitGame(0.5f);
            st.reached = await AccelTo(c, 100f);
            Vector3 p0 = c.transform.position; float h0 = c.transform.eulerAngles.y; st.v0 = c.SpeedKmh;
            float t0 = Time.time, last = Time.time;
            while (c.SpeedKmh > 0.5f && Time.time - t0 < 10f)
            {
                Drive(c, -1f, 0f, false);
                // Sample once per physics step: CarController sets AbsActive in FixedUpdate from the same ground hits.
                await WaitFixed();
                float worst = 0f;
                foreach (var w in c.wheels) if (w.GetGroundHit(out var h)) worst = Mathf.Min(worst, h.forwardSlip);
                bool fast = c.SpeedKmh > 10f;
                st.ticks++; if (c.AbsActive) st.absTicks++;
                if (fast)
                {
                    st.ticksFast++; if (c.AbsActive) st.absTicksFast++;
                    st.minSlipFast = Mathf.Min(st.minSlipFast, worst);
                    if (worst < -c.absSlip - 0.02f && !c.AbsActive) st.unprotectedTicks++;
                }
                st.minSlip = Mathf.Min(st.minSlip, worst);
                if (fast && worst < -0.5f) st.lockTime += Time.time - last;   // above 10 km/h: slip ratio is meaningless near the stop
                last = Time.time;
                if (Vector3.Dot(rb.linearVelocity, c.transform.forward) < 0.3f) break;
            }
            st.dist = Vector3.Distance(new Vector3(p0.x, 0, p0.z), new Vector3(c.transform.position.x, 0, c.transform.position.z));
            st.dHead = Mathf.Abs(Mathf.DeltaAngle(h0, c.transform.eulerAngles.y));
            st.stopTime = Time.time - t0;
            // Correct to exactly 100 km/h: d scales with v^2
            st.d100 = st.dist * Mathf.Pow(100f / Mathf.Max(1f, st.v0), 2f);
        }
        finally
        {
            Drive(c, 0f, 0f, false); Release(c);
            c.brakeTorque = brakeWas;
        }
        return st;
    }

    // ---------------- Restart3 (FIX-R1a) ----------------
    // RaceManager.Restart() three times in one Play session. After each reload: the static Collider→Surface cache
    // must not grow (it is cleared on sceneLoaded) and hold no destroyed Colliders; the tracker has every car;
    // the HUD shows "POS 6/6" (player on the back row) and the text fits its plate.
    public static async Task<string> Restart3()
    {
        RequirePlay();
        var counts = new List<int>(); int stale = 0; bool posOk = true, fitOk = true; string posTexts = "";
        float worstFit = 0f;
        for (int i = 0; i < 3; i++)
        {
            Object.FindFirstObjectByType<RaceManager>().Restart();
            await Task.Delay(300);
            await WaitGame(1f);
            counts.Add(CarController.SurfaceCacheCount);
            foreach (var col in SurfaceCacheKeys()) if (!col) stale++;
            var hud = Object.FindFirstObjectByType<RaceHUD>();
            var tr = Object.FindFirstObjectByType<PositionTracker>();
            await NextFrame();
            posTexts += (i > 0 ? "," : "") + hud.PosText;
            posOk &= tr && tr.CarCount == 6 && hud.PosText == $"POS {tr.PlayerPosition}/{tr.CarCount}";
            float need = hud.PosTextPreferredWidth, have = hud.PosTextAvailableWidth;
            worstFit = Mathf.Max(worstFit, need - have);
            fitOk &= need <= have;
        }
        bool noGrowth = counts[2] <= counts[0] && counts[1] <= counts[0];
        bool pass = noGrowth && stale == 0 && posOk && fitOk;
        var m = new Json().Add("surfaceCacheCounts", string.Join("/", counts)).Add("staleKeys", stale).Add("posTexts", posTexts)
            .Add("posOk", posOk).Add("posNeedMinusHavePx", worstFit).Add("fitOk", fitOk);
        return Result("Restart3", pass, m);
    }

    static IEnumerable<Collider> SurfaceCacheKeys()
    {
        var f = typeof(CarController).GetField("surfaceCache", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        return f != null && f.GetValue(null) is Dictionary<Collider, Surface> d ? new List<Collider>(d.Keys) : new List<Collider>();
    }

    // ---------------- ScriptedLap ----------------
    // Starts the race and drives the player round the centreline with pure pursuit at 20 m/s until lap 1
    // completes. Also samples the AI at 40 s of racing: every AI > 300 m along the line, none flipped.
    public static async Task<string> ScriptedLap()
    {
        RequirePlay();
        // Always start from a freshly loaded scene (earlier checks may have moved the car to the test pad).
        Object.FindFirstObjectByType<RaceManager>().Restart();
        await Task.Delay(300);
        await WaitGame(1f);
        var loop = Object.FindFirstObjectByType<RaceManager>();
        var line = Object.FindFirstObjectByType<RacingLine>();
        var tracker = Object.FindFirstObjectByType<PositionTracker>();
        var c = loop.car;
        loop.StartRace();
        while (loop.State == RaceState.Countdown) await Task.Delay(10);
        float tRace = Time.time;
        int hint = -1; bool lapDone = false; float lapTime = 0f;
        void OnLap(int n, float t) { if (n == 1) { lapDone = true; lapTime = t; } }
        loop.LapCompleted += OnLap;
        bool aiChecked = false; string aiJson = "[]"; bool aiOk = false;
        float maxV = 0f;
        try
        {
            while (!lapDone && Time.time - tRace < 150f && loop.State == RaceState.Running)
            {
                Vector3 pos = c.transform.position;
                float prog = line.Progress(pos, ref hint);
                float v = Mathf.Max(0f, c.Speed);
                float L = 8f + 0.6f * v;
                Vector3 target = line.PointAtDistance(prog + L);
                Vector3 local = c.transform.InverseTransformPoint(target);
                float alpha = Mathf.Atan2(local.x, local.z);
                float steerDeg = Mathf.Atan2(2f * 2.46f * Mathf.Sin(alpha), L) * Mathf.Rad2Deg;
                float maxSteer = c.MaxSteerAngle;
                float throttle = Mathf.Clamp((20f - v) * 0.3f, -1f, 1f);
                Drive(c, throttle, Mathf.Clamp(steerDeg / maxSteer, -1f, 1f), false);
                maxV = Mathf.Max(maxV, v);
                if (!aiChecked && Time.time - tRace >= 40f)
                {
                    aiChecked = true; aiOk = true;
                    var rows = new List<string>();
                    foreach (var ai in Object.FindObjectsByType<AIDriver>(FindObjectsSortMode.InstanceID))
                    {
                        var car = ai.GetComponent<CarController>();
                        float d = tracker ? tracker.Distance(car) : 0f;
                        bool ok = d > 300f && !car.Flipped;
                        aiOk &= ok;
                        rows.Add(new Json().Add("name", ai.profile.driverName).Add("dist", d).Add("flipped", car.Flipped)
                            .Add("recoveries", ai.Recoveries).Add("ok", ok).ToString());
                    }
                    aiJson = "[" + string.Join(",", rows) + "]";
                }
                await Task.Delay(5);
            }
            // If the lap finished before 40 s (it should not at 20 m/s), keep waiting for the AI sample.
            while (!aiChecked && loop.State == RaceState.Running && Time.time - tRace < 45f) await Task.Delay(20);
        }
        finally
        {
            loop.LapCompleted -= OnLap;
            Drive(c, 0f, 0f, false); Release(c); c.InputEnabled = loop.State == RaceState.Running;
        }
        bool pass = lapDone && aiChecked && aiOk;
        var m = new Json().Add("lapDone", lapDone).Add("lapTime", lapTime).Add("maxSpeedMs", maxV).Add("state", loop.State.ToString())
            .Add("aiChecked", aiChecked).Add("aiOk", aiOk).Raw("ai", aiJson);
        return Result("ScriptedLap", pass, m);
    }

    // ---------------- T06: RaceManager / LapTracker / PositionTracker ----------------
    // Full 3-lap Circuit Race with the player on autopilot (an AIDriver with a Pro profile on the player car).
    // Before GO: every car's progress < 0 (grid behind the line). At 5 Hz: positions are a permutation of 1..N and
    // every car's progress never drops by more than 2 m (samples across a ResetRacer are skipped and counted).
    // End: State == Finished, the player's LapTracker.CompletedLaps == 3 and every AI completed 3 laps by checkpoints.
    public static async Task<string> Race3Laps(float timeoutS = 260f, float timeScale = 2f, int maxResets = 3)
    {
        RequirePlay();
        GameSession.Difficulty = Difficulty.Medium; GameSession.CatchUp = true; GameSession.Mode = RaceMode.CircuitRace;
        Object.FindFirstObjectByType<RaceManager>().Restart();
        await Task.Delay(300);
        await WaitGame(1.3f);
        var rm = Object.FindFirstObjectByType<RaceManager>();
        var line = Object.FindFirstObjectByType<RacingLine>();
        var racers = rm.Racers.ToList();
        float worstGrid = racers.Max(r => r.Progress);
        bool gridNeg = racers.All(r => r.Progress < 0f);
        var auto = rm.car.gameObject.AddComponent<AIDriver>();
        auto.profile = AIDriverProfile.PlayerBrain();
        auto.line = line; auto.manager = rm;
        await WaitGame(0.1f);
        rm.StartRace();
        while (rm.State == RaceState.Countdown) await Task.Delay(10);
        Time.timeScale = timeScale;
        float playerFinishAt = -1f, playerSpeedAfter = -1f; bool playerDrivenAfter = false;
        float t0 = Time.time, nextSample = Time.time;
        var last = racers.ToDictionary(r => r, r => r.Progress);
        var resets = racers.ToDictionary(r => r, r => r.Laps.Resets);
        int samples = 0, permFails = 0, monoFails = 0, resetSkips = 0; float worstDrop = 0f; string monoAt = "";
        int lapEvents = 0; var aiLapTimes = new List<float>();
        var resetLog = new List<string>(); var lastPos = new Dictionary<Racer, Vector3>();
        void OnRacerLap(Racer r, int n, float t) { lapEvents++; if (!r.isPlayer && n >= 2) aiLapTimes.Add(t); }
        rm.RacerLap += OnRacerLap;
        try
        {
            while (Time.time - t0 < timeoutS && (!racers.All(r => r.Finished) || playerSpeedAfter < 0f))
            {
                if (playerFinishAt < 0f && rm.PlayerRacer.Finished) playerFinishAt = Time.time;
                if (playerFinishAt > 0f && playerSpeedAfter < 0f && Time.time - playerFinishAt > 3f)
                {
                    playerSpeedAfter = rm.car.SpeedKmh;
                    var b = rm.car.GetComponent<AIDriver>(); playerDrivenAfter = b && b.Driving && b.CoolingDown && rm.car.InputEnabled;
                }
                if (Time.time >= nextSample)
                {
                    nextSample += 0.2f; samples++;
                    var pos = racers.Select(r => r.Position).OrderBy(x => x).ToArray();
                    for (int i = 0; i < pos.Length; i++) if (pos[i] != i + 1) { permFails++; break; }
                    foreach (var r in racers)
                    {
                        if (r.Laps.Resets != resets[r])
                        {   // FIX-N1a: where/why each reset happened (car, arc metre before the reset, position, AI reason)
                            resets[r] = r.Laps.Resets; resetSkips++;
                            var ai = r.GetComponent<AIDriver>(); float L = line ? line.Length : 1f;
                            var lp = lastPos.TryGetValue(r, out var q) ? q : r.transform.position;
                            resetLog.Add($"{r.driverName}@{Time.time - t0:F1}s arc {Mathf.Repeat(last[r], L):F0}m ({lp.x:F0},{lp.y:F1},{lp.z:F0}) {(ai ? ai.LastRecovery : "player")}");
                            last[r] = r.Progress; continue;
                        }
                        float drop = last[r] - r.Progress;
                        if (drop > worstDrop) worstDrop = drop;
                        if (drop > 2f) { monoFails++; if (monoAt == "") monoAt = $"{r.driverName}@{Time.time - t0:F1}s {last[r]:F1}->{r.Progress:F1}"; }
                        last[r] = r.Progress; lastPos[r] = r.transform.position;
                    }
                }
                await Task.Delay(10);
            }
        }
        finally { rm.RacerLap -= OnRacerLap; Time.timeScale = 1f; }
        await WaitGame(0.3f);
        var hud = Object.FindFirstObjectByType<RaceHUD>();
        var tableRows = hud.ResultRowsText.ToList();
        var fo = rm.Results().Select(x => x.racer.driverName).ToList();
        bool tableOk = tableRows.Count == 6 && racers.All(r => r.Finished)
                       && rm.Results().Select((x, i) => x.racer.FinishPosition == i + 1).All(b => b)
                       && tableRows.Count(t => t.EndsWith("|FL")) >= 1 && tableRows.All(t => !t.Contains("*"));
        if (auto) Object.Destroy(auto);
        var pl = rm.PlayerRacer;
        var rows = new List<string>();
        foreach (var r in racers.OrderBy(r => r.Position))
            rows.Add(new Json().Add("name", r.driverName).Add("pos", r.Position).Add("laps", r.Laps.CompletedLaps)
                .Add("finish", r.Laps.FinishTime).Add("best", r.Laps.BestLap).Add("resets", r.Laps.Resets).ToString());
        bool aiLaps = racers.Where(r => !r.isPlayer).All(r => r.Laps.CompletedLaps == 3 && r.Finished);
        int totalResets = racers.Sum(r => r.Laps.Resets);
        bool pass = gridNeg && rm.State == RaceState.Finished && pl.Laps.CompletedLaps == 3 && aiLaps && permFails == 0 && monoFails == 0
                    && racers.Count == 6 && tableOk && playerSpeedAfter > 30f && playerDrivenAfter && totalResets <= maxResets;
        var m = new Json().Add("gridAllNegative", gridNeg).Add("gridMaxProgress", worstGrid).Add("state", rm.State.ToString())
            .Add("result", rm.Result.ToString()).Add("playerLaps", pl.Laps.CompletedLaps).Add("playerFinishPos", pl.FinishPosition)
            .Add("playerRaceTime", rm.RaceTime).Add("aiAll3Laps", aiLaps).Add("samples", samples).Add("permFails", permFails)
            .Add("monoFails", monoFails).Add("worstDropM", worstDrop).Add("monoAt", monoAt).Add("resetSkips", resetSkips)
            .Add("lapEvents", lapEvents).Add("tableOk", tableOk).Add("table", string.Join(" / ", tableRows))
            .Add("playerKmh3sAfterFinish", playerSpeedAfter).Add("playerBrainDriving", playerDrivenAfter).Add("totalResets", totalResets)
            .Add("resetsAt", string.Join(" / ", resetLog)).Add("track", rm.track ? rm.track.trackId : "?").Add("aiMedianFlyingLap", Median(aiLapTimes)).Add("aiFlyingLaps", aiLapTimes.Count)
            .Add("standingsText", Object.FindFirstObjectByType<RaceHUD>().StandingsText().Replace("\n", " | "))
            .Raw("racers", "[" + string.Join(",", rows) + "]");
        return Result("Race3Laps", pass, m);
    }

    // ---------------- FIX-OOB (P009): off-track auto-reset on every track ----------------
    // Per track (loaded via MainMenu.StartQuickRace): race running, then (1) the player and (2) one AI car are put 6 m
    // past the barrier face (the remembered "last spot on the road" re-armed at that arc). Pass: each comes back within
    // 1.8-4.5 s, OutOfBounds reports "outside", the car is inside the drivable width, and the LapTracker's lap / next
    // checkpoint / completed laps are unchanged. shots=1 captures Screenshots/FIX_OOB_<track>_out/_back.png (player).
    public static async Task<string> OutOfBounds(string tracks = "savanna,mbare,vicfalls,capetown", int shots = 0)
    {
        RequirePlay();
        var scenes = new Dictionary<string, string> { ["savanna"] = "SavannaCircuit", ["mbare"] = "MbareStreet", ["vicfalls"] = "VictoriaFalls", ["capetown"] = "CapeTown" };
        var rows = new List<string>(); bool all = true;
        foreach (var id in tracks.Split(','))
        {
            MainMenu.StartQuickRace(id, RaceMode.CircuitRace, "gt3r", Difficulty.Medium, 3);
            bool loaded = await WaitScene(scenes[id]);
            await WaitGame(1.3f);
            var rm = Object.FindFirstObjectByType<RaceManager>();
            var path = Object.FindFirstObjectByType<TrackPath>();
            if (!loaded || !rm || !path) { all = false; rows.Add(new Json().Add("track", id).Add("loaded", false).ToString()); continue; }
            rm.StartRace();
            while (rm.State == RaceState.Countdown) await Task.Delay(10);
            await WaitGame(3f);
            var oob = global::OutOfBounds.Instance;
            var ai = rm.Racers.First(r => r != rm.PlayerRacer);
            var tj = new Json().Add("track", id).Add("guard", oob != null);
            bool ok = oob != null;
            foreach (var (who, frac, side) in new[] { (rm.PlayerRacer, 0.37f, 1), (ai, 0.62f, -1) })
            {
                if (!oob) break;
                string tag = who == rm.PlayerRacer ? "player" : "ai";
                float s = path.Length * frac;
                Vector3 c = path.PointAt(s), right = path.RightAt(s) * side;
                float face = 40f;
                foreach (var h in Physics.RaycastAll(c + Vector3.up * 1.5f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore).Where(h => !h.collider.attachedRigidbody).OrderBy(h => h.distance).Take(1))
                    c.y = h.point.y;
                foreach (var h in Physics.RaycastAll(c + Vector3.up * 0.6f, right, 45f, ~0, QueryTriggerInteraction.Ignore).Where(h => !h.collider.attachedRigidbody && Vector3.Dot(h.normal, Vector3.up) < 0.7f).OrderBy(h => h.distance).Take(1))
                    face = h.distance;
                Vector3 outP = c + right * (face + 6f);
                float gy = c.y;
                foreach (var h in Physics.RaycastAll(outP + Vector3.up * 30f, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore).Where(h => !h.collider.attachedRigidbody && h.collider.gameObject.layer != 2).OrderBy(h => h.distance).Take(1))
                    gy = h.point.y;
                outP.y = gy + 0.6f;
                var lt = who.Laps; int lap0 = lt.Lap, next0 = lt.NextCheckpoint, done0 = lt.CompletedLaps, resets0 = oob.Resets;
                who.Car.Teleport(outP, Quaternion.LookRotation(path.TangentAt(s)));
                await WaitGame(0.05f);
                oob.Rearm(who, s - 20f);
                float t0 = Time.time; bool captured = false;
                while (oob.Resets == resets0 && Time.time - t0 < 6f)
                {
                    if (shots > 0 && !captured && tag == "player" && Time.time - t0 > 0.8f) { captured = true; ScreenCapture.CaptureScreenshot($"Screenshots/FIX_OOB_{id}_out.png"); }
                    await Task.Delay(5);
                }
                float took = Time.time - t0;
                await WaitGame(0.6f);
                if (shots > 0 && tag == "player") { ScreenCapture.CaptureScreenshot($"Screenshots/FIX_OOB_{id}_back.png"); await WaitGame(0.2f); }
                Vector3 p = who.transform.position; float sp = path.Project(p);
                float lat = Mathf.Abs(Vector3.Dot(p - path.PointAt(sp), path.RightAt(sp)));
                bool back = oob.Resets == resets0 + 1 && took >= 1.8f && took <= 4.5f && oob.LastReason.EndsWith(":outside");
                bool inside = lat <= path.halfWidth + 1.5f;
                bool state = lt.Lap == lap0 && lt.NextCheckpoint == next0 && lt.CompletedLaps == done0;
                ok &= back && inside && state;
                tj.Add(tag + "Face", face).Add(tag + "ResetAfterS", took).Add(tag + "Reason", oob.LastReason).Add(tag + "LatAfter", lat)
                  .Add(tag + "Back", back).Add(tag + "Inside", inside).Add(tag + "LapStateKept", state);
            }
            all &= ok;
            rows.Add(tj.Add("pass", ok).ToString());
        }
        return Result("OutOfBounds", all, new Json().Raw("tracks", "[" + string.Join(",", rows) + "]"));
    }

    // ---------------- T08: AI pace calibration + recovery ----------------
    static float Median(List<float> xs) { if (xs.Count == 0) return 0f; var o = xs.OrderBy(x => x).ToList(); int n = o.Count; return n % 2 == 1 ? o[n / 2] : 0.5f * (o[n / 2 - 1] + o[n / 2]); }

    public static string SetPreset(int d, float pace, float brake, float throttleRate)
    {
        var p = GameSession.Presets[d]; p.paceScale = pace; p.brakeScale = brake; p.throttleRate = throttleRate; GameSession.Presets[d] = p;
        return $"{(Difficulty)d}: pace {pace} brake {brake} thr {throttleRate}";
    }

    // One race at a difficulty (0 Easy, 1 Medium, 2 Hard) with the player parked outside the barrier, catch-up off.
    // Logs every AI lap; flying laps = laps 2..N. trims: optional per-AI paceTrim overrides (calibration sweeps).
    public static async Task<string> AICalib(int difficulty = 1, float timeScale = 3f, string trims = "")
    {
        RequirePlay();
        var diff = (Difficulty)difficulty;
        GameSession.Difficulty = diff; GameSession.CatchUp = false;
        Object.FindFirstObjectByType<RaceManager>().Restart();
        await Task.Delay(300);
        await WaitGame(1.2f);
        var rm = Object.FindFirstObjectByType<RaceManager>();
        var path = Object.FindFirstObjectByType<TrackPath>();
        var ais = Object.FindObjectsByType<AIDriver>(FindObjectsSortMode.InstanceID).ToList();
        if (!string.IsNullOrEmpty(trims))
        {
            var t = trims.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            for (int i = 0; i < ais.Count && i < t.Length; i++) ais[i].paceTrim = t[i];
        }
        float sg = path.Project(rm.car.transform.position);
        rm.car.Teleport(path.PointAt(sg) - path.RightAt(sg) * 24f + Vector3.up * 0.6f, Quaternion.LookRotation(path.TangentAt(sg)));
        var laps = new Dictionary<Racer, List<float>>();
        void OnLap(Racer r, int n, float lt) { if (r.isPlayer) return; if (!laps.ContainsKey(r)) laps[r] = new List<float>(); laps[r].Add(lt); }
        rm.RacerLap += OnLap;
        rm.StartRace();
        while (rm.State == RaceState.Countdown) await Task.Delay(10);
        Time.timeScale = timeScale;
        float t0 = Time.time;
        var aiR = rm.Racers.Where(r => !r.isPlayer).ToList();
        try { while (Time.time - t0 < 260f && !aiR.All(r => r.Finished)) await Task.Delay(20); }
        finally { rm.RacerLap -= OnLap; Time.timeScale = 1f; GameSession.CatchUp = true; }
        var flying = new List<float>(); var first = new List<float>();
        var rows = new List<string>();
        foreach (var r in aiR)
        {
            var l = laps.ContainsKey(r) ? laps[r] : new List<float>();
            if (l.Count > 0) first.Add(l[0]);
            flying.AddRange(l.Skip(1));
            var d = r.GetComponent<AIDriver>();
            rows.Add(new Json().Add("name", r.code).Add("trim", d.paceTrim).Add("laps", string.Join("/", l.Select(x => x.ToString("0.0", CultureInfo.InvariantCulture))))
                .Add("resets", r.Laps.Resets).Add("reversals", d.Reversals).Add("mistakes", d.Mistakes).ToString());
        }
        float med = Median(flying), med1 = Median(first);
        float lo = diff == Difficulty.Easy ? 46f : diff == Difficulty.Medium ? 42f : 39f;
        float hi = diff == Difficulty.Easy ? 48f : diff == Difficulty.Medium ? 44f : 40f;
        bool pass = aiR.All(r => r.Finished) && med >= lo - 1f && med <= hi + 1f;
        var m = new Json().Add("difficulty", diff.ToString()).Add("medianFlyingLap", med).Add("medianLap1", med1).Add("band", $"{lo}-{hi}")
            .Add("allFinished", aiR.All(r => r.Finished)).Add("corners", Object.FindFirstObjectByType<RacingLine>().Corners.Length)
            .Raw("ai", "[" + string.Join(",", rows) + "]");
        return Result("AICalib", pass, m);
    }

    // Forces both recovery paths. (1) An AI is teleported into the savanna run-off with its nose 1 m from the barrier,
    // facing it: it must be back on the road, moving forward > 5 m/s along the track, within 8 s.
    // (2) An AI is turned upside down: it must be reset to its last checkpoint (ResetRacer) within 4 s.
    public static async Task<string> AIRecover()
    {
        RequirePlay();
        GameSession.Difficulty = Difficulty.Medium;
        Object.FindFirstObjectByType<RaceManager>().Restart();
        await Task.Delay(300);
        await WaitGame(1.2f);
        var rm = Object.FindFirstObjectByType<RaceManager>();
        var path = Object.FindFirstObjectByType<TrackPath>();
        // Park the player outside the barrier so nobody queues behind a car with no driver.
        float sg = path.Project(rm.car.transform.position);
        rm.car.Teleport(path.PointAt(sg) - path.RightAt(sg) * 24f + Vector3.up * 0.6f, Quaternion.LookRotation(path.TangentAt(sg)));
        rm.StartRace();
        while (rm.State == RaceState.Countdown) await Task.Delay(10);
        await WaitGame(4f);
        var ais = Object.FindObjectsByType<AIDriver>(FindObjectsSortMode.InstanceID).Where(a => a.gameObject != rm.car.gameObject).ToList();
        var lead = rm.Racers.OrderByDescending(r => r.Progress).First();
        // (1) barrier
        var a1 = ais.First(a => a.GetComponent<Racer>().Position == rm.Racers.Count || a == ais.Last());
        var c1 = a1.GetComponent<CarController>(); var r1 = a1.GetComponent<Racer>();
        int hint = -1; float sLead = path.Project(lead.transform.position, ref hint);
        float s = sLead + 220f;
        float lat = path.wallOffset - 2.3f - 1f;  // car half-length ≈ 2.3 m, nose 1 m from the wall
        c1.Teleport(path.PointAt(s) + path.RightAt(s) * lat + Vector3.up * 0.6f, Quaternion.LookRotation(path.RightAt(s)));
        int rev0 = a1.Reversals, rec0 = a1.Recoveries, res0 = r1.Laps.Resets;
        await WaitGame(0.05f); float stuckAtStart = a1.StuckSeconds;
        float t0 = Time.time, recoveredAt = -1f; hint = -1;
        while (Time.time - t0 < 12f)
        {
            float p = path.Project(c1.transform.position, ref hint);
            float latNow = Vector3.Dot(c1.transform.position - path.PointAt(p), path.RightAt(p));
            if (Mathf.Abs(latNow) < path.halfWidth && c1.Speed > 5f && Vector3.Dot(c1.transform.forward, path.TangentAt(p)) > 0.7f) { recoveredAt = Time.time - t0; break; }
            await Task.Delay(10);
        }
        string how = (a1.Recoveries > rec0 ? "reset:" + a1.LastRecovery : a1.Reversals > rev0 ? "reverse" : "drove");
        bool barrierOk = recoveredAt >= 0f && recoveredAt <= 8f;
        // (2) flipped
        var a2 = ais.First(a => a != a1);
        var c2 = a2.GetComponent<CarController>(); var r2 = a2.GetComponent<Racer>();
        int rec2 = a2.Recoveries, res2 = r2.Laps.Resets;
        c2.Teleport(c2.transform.position + Vector3.up * 1.5f, Quaternion.LookRotation(c2.transform.forward, Vector3.down));
        float t1 = Time.time, resetAt = -1f;
        while (Time.time - t1 < 6f) { if (r2.Laps.Resets > res2) { resetAt = Time.time - t1; break; } await Task.Delay(10); }
        await WaitGame(1.5f);
        bool flipOk = resetAt > 0f && resetAt <= 4f && !c2.Flipped && a2.Recoveries > rec2;
        var m = new Json().Add("barrierDriver", r1.code).Add("barrierRecoveredS", recoveredAt).Add("barrierHow", how).Add("stuckAtStart", stuckAtStart)
            .Add("barrierReversals", a1.Reversals - rev0).Add("barrierResets", r1.Laps.Resets - res0)
            .Add("flipDriver", r2.code).Add("flipResetS", resetAt).Add("flipUprightAfter", !c2.Flipped).Add("flipResets", r2.Laps.Resets - res2);
        return Result("AIRecover", barrierOk && flipOk, m);
    }

    // Teleports the player 15 m before gate 3 (skipping gates 1–2) and drives through it: gate 3 must not count
    // and progress stays capped at gate 1. Positive control: then from 15 m before gate 1, gate 1 must count.
    public static async Task<string> OutOfOrder()
    {
        RequirePlay();
        Object.FindFirstObjectByType<RaceManager>().Restart();
        await Task.Delay(300);
        await WaitGame(1f);
        var rm = Object.FindFirstObjectByType<RaceManager>();
        var path = Object.FindFirstObjectByType<TrackPath>();
        var c = rm.car; var lt = rm.PlayerLaps;
        int cpEvents = 0; void OnCp(int i) => cpEvents++;
        rm.CheckpointPassed += OnCp;
        rm.StartRace();
        while (rm.State == RaceState.Countdown) await Task.Delay(10);
        float s0 = path.Project(rm.checkpoints[0].transform.position);
        float GateS(int i) => path.Project(rm.checkpoints[i].transform.position);
        float cp1 = path.Wrap(GateS(1) - s0);
        async Task DriveThrough(int gate)
        {
            float s = GateS(gate) - 15f;
            c.Teleport(path.PointAt(s) + Vector3.up * 0.6f, Quaternion.LookRotation(path.TangentAt(s)));
            int hint = -1;
            await WaitGame(2.5f, () =>
            {
                float p = path.Project(c.transform.position, ref hint);
                Vector3 local = c.transform.InverseTransformPoint(path.PointAt(p + 12f));
                Drive(c, Mathf.Clamp((14f - c.Speed) * 0.3f, -1f, 1f), Mathf.Clamp(Mathf.Atan2(local.x, local.z) * 2f, -1f, 1f), false);
            });
        }
        int nextAfterSkip, lapsAfterSkip, eventsAfterSkip, lastAfterSkip; float progAfterSkip;
        try
        {
            await DriveThrough(3);
            nextAfterSkip = lt.NextCheckpoint; lapsAfterSkip = lt.CompletedLaps; eventsAfterSkip = cpEvents;
            lastAfterSkip = lt.LastPassed.index; progAfterSkip = rm.PlayerRacer.Progress;
            await DriveThrough(1);
        }
        finally { rm.CheckpointPassed -= OnCp; Drive(c, 0f, 0f, false); Release(c); }
        bool skipIgnored = nextAfterSkip == 1 && lapsAfterSkip == 0 && eventsAfterSkip == 0 && lastAfterSkip == 0 && progAfterSkip <= cp1 + 2.01f;
        bool controlCounted = lt.NextCheckpoint == 2 && lt.LastPassed.index == 1 && cpEvents == 1;
        var m = new Json().Add("nextAfterSkip", nextAfterSkip).Add("lastPassedAfterSkip", lastAfterSkip).Add("cpEventsAfterSkip", eventsAfterSkip)
            .Add("progressAfterSkip", progAfterSkip).Add("gate1S", cp1).Add("nextAfterGate1", lt.NextCheckpoint).Add("cpEventsTotal", cpEvents);
        return Result("OutOfOrder", skipIgnored && controlCounted, m);
    }

    // ---------------- Config (T02) ----------------
    // Every car (player + AI) points at the same VehicleConfig and its Rigidbody mass/spring match it.
    // Works in edit or play mode.
    public static string Config()
    {
        var cars = Object.FindObjectsByType<CarController>(FindObjectsSortMode.InstanceID);
        bool pass = cars.Length > 0; VehicleConfig first = null; int mismatches = 0;
        foreach (var c in cars)
        {
            var rb = c.GetComponent<Rigidbody>();
            if (!c.config) { pass = false; mismatches++; continue; }
            if (!first) first = c.config;
            bool ok = c.config == first && Mathf.Abs(rb.mass - c.config.mass) < 0.01f
                && Mathf.Abs(c.wheels[0].suspensionSpring.spring - c.config.spring) < 0.01f
                && Mathf.Abs(c.brakeTorque - c.config.brakeTorque) < 0.01f;
            if (!ok) { pass = false; mismatches++; }
        }
        var m = new Json().Add("cars", cars.Length).Add("mismatches", mismatches)
            .Add("config", first ? first.name : "null").Add("mass", first ? first.mass : 0f)
            .Add("rbMass", cars.Length > 0 ? cars[0].GetComponent<Rigidbody>().mass : 0f);
        return Result("Config", pass, m);
    }

    // ---------------- T03: drivetrain / feel (GAME_DESIGN_PLAN §1.1, §1.5) ----------------
    static float HoldLaneSteer(CarController c, float laneZ = 0f)
    {
        float heading = Vector3.SignedAngle(Vector3.right, Vector3.ProjectOnPlane(c.transform.forward, Vector3.up), Vector3.up);
        return Mathf.Clamp(-heading * 0.08f + (c.transform.position.z - laneZ) * 0.02f, -1f, 1f);
    }

    static async Task SettleOnPad(CarController c, float startX)
    {
        TestPad(c, startX);
        await WaitGame(0.8f, () => Drive(c, 0f, 0f, false));
    }

    // Launch (T1): standstill, throttle 1 on the pad. 0-100 3.4 ± 0.4 s, 0-200 11.0 ± 1.5 s; gears 1→6 used in order
    // with ≥ 0.5 s between shifts (no hunting); rear wheel slip never > 0.5 for more than 0.3 s.
    public static async Task<string> Launch()
    {
        RequirePlay();
        var c = Player();
        await SettleOnPad(c, PadX - 1980f);
        var dt = c.Drivetrain;
        var shifts = new List<string>(); float lastShift = -10f, minGap = 99f; bool down = false;
        void OnShift(int a, int b) { float t = Time.time; minGap = Mathf.Min(minGap, t - lastShift); lastShift = t; if (b < a) down = true;
            shifts.Add($"{a}>{b}@{c.SpeedKmh:0}"); }
        dt.Shifted += OnShift;
        float t0 = Time.time, t100 = -1f, t200 = -1f, slipRun = 0f, maxSlipRun = 0f, last = Time.time;
        int maxGear = 1; float maxRpm = 0f; bool tcsSeen = false;
        try
        {
            lastShift = t0;
            while (Time.time - t0 < 20f && t200 < 0f)
            {
                Drive(c, 1f, HoldLaneSteer(c), false);
                float now = Time.time, step = now - last; last = now;
                float v = c.SpeedKmh;
                if (t100 < 0f && v >= 100f) t100 = now - t0;
                if (t200 < 0f && v >= 200f) t200 = now - t0;
                float rs = 0f;
                for (int i = 2; i < 4; i++) if (c.wheels[i].GetGroundHit(out var h)) rs = Mathf.Max(rs, h.forwardSlip);
                slipRun = rs > 0.5f ? slipRun + step : 0f; maxSlipRun = Mathf.Max(maxSlipRun, slipRun);
                maxGear = Mathf.Max(maxGear, dt.Gear); maxRpm = Mathf.Max(maxRpm, dt.Rpm); tcsSeen |= c.TcsActive;
                await Task.Delay(2);
            }
        }
        finally { dt.Shifted -= OnShift; Drive(c, 0f, 0f, false); Release(c); }
        bool pass = t100 >= 3.0f && t100 <= 3.8f && t200 >= 9.5f && t200 <= 12.5f && !down && minGap >= 0.5f && maxSlipRun <= 0.3f;
        var m = new Json().Add("t0to100", t100).Add("t0to200", t200).Add("maxGearBy200", maxGear).Add("maxRpm", maxRpm)
            .Add("minShiftGap", minGap).Add("downshifts", down).Add("rearSlipOver05MaxRun", maxSlipRun).Add("tcsSeen", tcsSeen)
            .Add("shifts", string.Join(" ", shifts));
        return Result("Launch", pass, m);
    }

    // TopSpeed (T2): 60 s of full throttle from rest on the pad. vmax 232 ± 4 km/h; reaches 6th.
    public static async Task<string> TopSpeed()
    {
        RequirePlay();
        var c = Player();
        await SettleOnPad(c, PadX - 1980f);
        float t0 = Time.time, vmax = 0f, tAt228 = -1f; int maxGear = 1; float rpmAtMax = 0f; bool limiter = false;
        try
        {
            while (Time.time - t0 < 60f && c.transform.position.x < PadX + 1950f)
            {
                Drive(c, 1f, HoldLaneSteer(c), false);
                float v = c.SpeedKmh;
                if (v > vmax) { vmax = v; rpmAtMax = c.Rpm; }
                if (tAt228 < 0f && v >= 228f) tAt228 = Time.time - t0;
                maxGear = Mathf.Max(maxGear, c.Gear); limiter |= c.Drivetrain.Limiter;
                await Task.Delay(5);
            }
        }
        finally { Drive(c, 0f, 0f, false); Release(c); }
        float ran = Time.time - t0;
        bool pass = vmax >= 228f && vmax <= 236f && maxGear == c.Drivetrain.GearCount;
        var m = new Json().Add("vmaxKmh", vmax).Add("secondsRun", ran).Add("tTo228", tAt228).Add("maxGear", maxGear)
            .Add("rpmAtVmax", rpmAtMax).Add("limiterHit", limiter).Add("endX", c.transform.position.x - PadX);
        return Result("TopSpeed", pass, m);
    }

    // Kåsa least-squares circle fit on the ground plane; returns the radius.
    static float FitRadius(List<Vector2> pts, out Vector2 centre)
    {
        double sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0, sxz = 0, syz = 0, sz = 0; int n = pts.Count;
        foreach (var p in pts) { double x = p.x, y = p.y, z = x * x + y * y; sx += x; sy += y; sxx += x * x; syy += y * y; sxy += x * y; sxz += x * z; syz += y * z; sz += z; }
        // Solve [sxx sxy sx; sxy syy sy; sx sy n] [a b c] = [sxz syz sz]  (x²+y² = a x + b y + c)
        double[,] A = { { sxx, sxy, sx }, { sxy, syy, sy }, { sx, sy, n } }; double[] B = { sxz, syz, sz };
        for (int i = 0; i < 3; i++) { for (int j = i + 1; j < 3; j++) { double f = A[j, i] / A[i, i]; for (int k = i; k < 3; k++) A[j, k] -= f * A[i, k]; B[j] -= f * B[i]; } }
        double[] X = new double[3];
        for (int i = 2; i >= 0; i--) { double acc = B[i]; for (int k = i + 1; k < 3; k++) acc -= A[i, k] * X[k]; X[i] = acc / A[i, i]; }
        double cx = X[0] / 2, cy = X[1] / 2; centre = new Vector2((float)cx, (float)cy);
        return (float)System.Math.Sqrt(X[2] + cx * cx + cy * cy);
    }

    // LockRadius60 (T5): hold 60 km/h, steer 1 for 6 s; circle fitted over the last 4 s: R 17–26 m; β < 12°; no spin.
    public static async Task<string> LockRadius60()
    {
        RequirePlay();
        var c = Player();
        var rb = c.GetComponent<Rigidbody>();
        await SettleOnPad(c, PadX - 200f);
        bool reached = await AccelTo(c, 60f);
        var pts = new List<Vector2>(); float t0 = Time.time, maxBeta = 0f, minV = 999f, maxV = 0f, yaw = 0f, lastT = Time.time;
        try
        {
            while (Time.time - t0 < 6f)
            {
                float err = 60f - c.SpeedKmh;
                Drive(c, Mathf.Clamp(0.3f + err * 0.15f, -1f, 1f), 1f, false);
                float now = Time.time; yaw += Mathf.Abs(rb.angularVelocity.y) * (now - lastT); lastT = now;
                if (now - t0 > 2f)
                {
                    pts.Add(new Vector2(c.transform.position.x, c.transform.position.z));
                    maxBeta = Mathf.Max(maxBeta, Mathf.Abs(c.SlipAngleDeg));
                    minV = Mathf.Min(minV, c.SpeedKmh); maxV = Mathf.Max(maxV, c.SpeedKmh);
                }
                await Task.Delay(5);
            }
        }
        finally { Drive(c, 0f, 0f, false); Release(c); }
        float R = pts.Count > 10 ? FitRadius(pts, out _) : float.NaN;
        bool pass = reached && R >= 17f && R <= 26f && maxBeta < 12f;
        var m = new Json().Add("radius", R).Add("maxBetaDeg", maxBeta).Add("vMinKmh", minV).Add("vMaxKmh", maxV)
            .Add("steerLimitDeg", c.MaxSteerAt(60f / 3.6f)).Add("samples", pts.Count);
        return Result("LockRadius60", pass, m);
    }

    // Skidpad: 50 m radius circle on the pad, pure pursuit on the circle while target speed ramps up 0.35 m/s per s;
    // steady lateral g = v²/r averaged over 1 s windows while the car holds the circle (|r−50| < 2 m). Pass 1.25–1.40 g.
    // Writes the value into VehicleConfig.aiGripG when writeConfig is true (Play-mode edits to an SO asset persist;
    // the caller saves the asset after Play mode stops).
    public static async Task<string> Skidpad(bool writeConfig = true)
    {
        RequirePlay();
        var c = Player();
        var rb = c.GetComponent<Rigidbody>();
        const float R = 50f;
        Vector3 C = new Vector3(PadX, PadTop, 0f);
        TestPad(c, PadX);   // creates the pad
        c.Teleport(C + new Vector3(0f, 0.05f, -R), Quaternion.LookRotation(Vector3.right));
        await WaitGame(0.8f, () => Drive(c, 0f, 0f, false));
        float vTarget = 14f, t0 = Time.time, last = Time.time;
        float winSum = 0f, winT = 0f, best = 0f, bestV = 0f, maxBeta = 0f; bool lost = false;
        try
        {
            while (Time.time - t0 < 70f)
            {
                Vector3 p = c.transform.position - C; p.y = 0f;
                float r = p.magnitude;
                float th = Mathf.Atan2(p.x, -p.z);
                float v = Mathf.Max(1f, c.Speed);
                float look = Mathf.Clamp(6f + 0.5f * v, 6f, 25f);
                float th2 = th + look / R;
                Vector3 aim = C + new Vector3(Mathf.Sin(th2) * R, 0f, -Mathf.Cos(th2) * R);
                Vector3 local = c.transform.InverseTransformPoint(aim);
                float alpha = Mathf.Atan2(local.x, Mathf.Max(0.5f, local.z));
                float steerDeg = Mathf.Atan2(2f * 2.46f * Mathf.Sin(alpha), Mathf.Max(1f, local.magnitude)) * Mathf.Rad2Deg;
                float steer = Mathf.Clamp(steerDeg / c.MaxSteerAngle, -1f, 1f);
                float now = Time.time, step = now - last; last = now;
                if (now - t0 > 6f) vTarget += 0.35f * step;
                float err = vTarget - c.Speed;
                Drive(c, Mathf.Clamp(0.25f + err * 0.4f, -1f, 1f), steer, false);
                Vector3 vel = rb.linearVelocity; vel.y = 0f;
                if (Mathf.Abs(r - R) < 2f && now - t0 > 6f)
                {
                    winSum += vel.sqrMagnitude / r * step; winT += step;
                    maxBeta = Mathf.Max(maxBeta, Mathf.Abs(c.SlipAngleDeg));
                    if (winT >= 1f) { float g = winSum / winT / 9.81f; if (g > best) { best = g; bestV = vel.magnitude * 3.6f; } winSum = 0f; winT = 0f; }
                }
                else { winSum = 0f; winT = 0f; }
                if (now - t0 > 6f && r - R > 6f) { lost = true; break; }   // pushed wide: past the limit
                await Task.Delay(2);
            }
        }
        finally { Drive(c, 0f, 0f, false); Release(c); }
        bool pass = best >= 1.25f && best <= 1.40f;
        if (writeConfig && best > 0.5f && c.config) c.config.aiGripG = Mathf.Round(best * 1000f) / 1000f;
        var m = new Json().Add("steadyLateralG", best).Add("atKmh", bestV).Add("radius", R).Add("maxBetaDeg", maxBeta)
            .Add("endedPushedWide", lost).Add("aiGripG", c.config ? c.config.aiGripG : 0f);
        return Result("Skidpad", pass, m);
    }

    // ---------------- T04: HUD cluster, engine audio, manual shifting ----------------
    static async Task WaitFixed() { float f = Time.fixedTime; while (Mathf.Approximately(Time.fixedTime, f)) await Task.Delay(1); }
    static async Task NextFrame() { int f = Time.frameCount; while (Time.frameCount == f) await Task.Delay(1); }

    // Hud: full throttle 8 s on the pad (auto box). Gear ≥ 4; HUD gear text == gear every frame; RPM bar fill == Rpm01
    // ± 0.02; EngineSynth.targetFreq never falls within a gear (> 2 Hz, outside 0.15 s after a shift) and rises across
    // each completed gear. Then externalShift = +1 must switch to manual and add a gear; -1 takes it back.
    public static async Task<string> Hud()
    {
        RequirePlay();
        var c = Player();
        var hud = Object.FindFirstObjectByType<RaceHUD>();
        var audio = Object.FindFirstObjectByType<RaceAudio>();
        var dt = c.Drivetrain;
        dt.Automatic = true;
        await SettleOnPad(c, PadX - 1980f);
        int frames = 0, gearMismatch = 0, gearsRising = 0, gearsFalling = 0;
        float maxFillErr = 0f, maxDropHz = 0f, lastShiftT = Time.time, maxSquealGain = 0f, maxEngineGain = 0f;
        float gearStartF = -1f, gearMaxF = 0f, gearLastF = 0f; int gearNow = dt.Gear;
        bool shiftLightSeen = false; string firstMismatch = "", dropAt = "";
        var rises = new List<string>();
        try
        {
            float t0 = Time.time;
            while (Time.time - t0 < 8f)
            {
                Drive(c, 1f, HoldLaneSteer(c), false);
                await NextFrame();
                frames++;
                string want = RaceHUD.GearLabel(c.Gear);
                if (hud.GearText != want) { gearMismatch++; if (firstMismatch == "") firstMismatch = $"{hud.GearText}!={want}"; }
                maxFillErr = Mathf.Max(maxFillErr, Mathf.Abs(hud.RpmBarFill - c.Rpm01));
                shiftLightSeen |= hud.ShiftLightOn;
                maxSquealGain = Mathf.Max(maxSquealGain, audio.Squeal.targetGain);
                maxEngineGain = Mathf.Max(maxEngineGain, audio.Engine.Gain);
                float f = audio.Engine.targetFreq;
                if (c.Gear != gearNow)
                {
                    if (gearStartF >= 0f) { rises.Add($"g{gearNow}:{gearStartF:0}>{gearLastF:0}"); if (gearLastF > gearStartF + 20f) gearsRising++; else gearsFalling++; }
                    gearNow = c.Gear; lastShiftT = Time.time; gearStartF = -1f;
                }
                if (Time.time - lastShiftT > 0.15f)
                {
                    if (gearStartF < 0f) { gearStartF = f; gearMaxF = f; }
                    if (gearMaxF - f > maxDropHz) { maxDropHz = gearMaxF - f; dropAt = $"g{c.Gear}@{c.SpeedKmh:0}kmh {gearMaxF:0}>{f:0}"; }
                    gearMaxF = Mathf.Max(gearMaxF, f); gearLastF = f;
                }
            }
        }
        finally { }
        int gearAfter8 = c.Gear;
        // Manual: +1 then -1 through externalShift (throttle still held)
        int g0 = c.Gear;
        c.externalShift = 1;
        await WaitGame(0.05f, () => Drive(c, 1f, HoldLaneSteer(c), false));
        await NextFrame();
        int g1 = c.Gear; bool manual = !dt.Automatic; string hudAfterUp = hud.GearText;
        c.externalShift = -1;
        await WaitGame(0.05f, () => Drive(c, 1f, HoldLaneSteer(c), false));
        int g2 = c.Gear;
        dt.Automatic = true;
        Drive(c, 0f, 0f, false); Release(c);
        bool pass = gearAfter8 >= 4 && gearMismatch == 0 && maxFillErr <= 0.02f && maxDropHz <= 2f && gearsRising >= 3 && gearsFalling == 0
            && g1 == g0 + 1 && manual && hudAfterUp == RaceHUD.GearLabel(g1) && g2 == g0;
        var m = new Json().Add("frames", frames).Add("gearAfter8s", gearAfter8).Add("gearTextMismatches", gearMismatch).Add("firstMismatch", firstMismatch)
            .Add("maxRpmFillErr", maxFillErr).Add("maxInGearFreqDropHz", maxDropHz).Add("dropAt", dropAt).Add("gearsRising", gearsRising).Add("gearsFalling", gearsFalling)
            .Add("freqPerGear", string.Join(" ", rises)).Add("shiftLightSeen", shiftLightSeen)
            .Add("manualUp", $"{g0}>{g1}").Add("manualDown", $"{g1}>{g2}").Add("manualMode", manual).Add("hudAfterUp", hudAfterUp)
            .Add("maxEngineGain", maxEngineGain).Add("maxSquealGain", maxSquealGain);
        return Result("Hud", pass, m);
    }

    // HudShot: restart, start the race and drive the track (pure pursuit at 34 m/s) for 6 s, then leave a gentle
    // throttle on so `capture game_view` shows a live cluster. Call ReleasePlayer afterwards.
    public static async Task<string> HudShot()
    {
        RequirePlay();
        Object.FindFirstObjectByType<RaceManager>().Restart();
        await Task.Delay(300);
        await WaitGame(1f);
        var loop = Object.FindFirstObjectByType<RaceManager>();
        var line = Object.FindFirstObjectByType<RacingLine>();
        var c = loop.car;
        loop.StartRace();
        while (loop.State == RaceState.Countdown) await Task.Delay(10);
        int hint = -1; float t0 = Time.time;
        while (Time.time - t0 < 6f)
        {
            float prog = line.Progress(c.transform.position, ref hint);
            float v = Mathf.Max(0f, c.Speed), L = 8f + 0.6f * v;
            Vector3 local = c.transform.InverseTransformPoint(line.PointAtDistance(prog + L));
            float steerDeg = Mathf.Atan2(2f * 2.46f * Mathf.Sin(Mathf.Atan2(local.x, local.z)), L) * Mathf.Rad2Deg;
            Drive(c, Mathf.Clamp((34f - v) * 0.3f, -1f, 1f), Mathf.Clamp(steerDeg / c.MaxSteerAngle, -1f, 1f), false);
            await Task.Delay(5);
        }
        var hud = Object.FindFirstObjectByType<RaceHUD>();
        return Result("HudShot", true, new Json().Add("kmh", c.SpeedKmh).Add("gear", hud.GearText).Add("rpm01", c.Rpm01).Add("fill", hud.RpmBarFill));
    }

    // ---------------- T05 cameras ----------------
    // Cameras: cycle CameraController.Next() 3x and check the brain's active camera each time; in cockpit the
    // rendering camera must sit inside the player's body collider with near clip 0.05. Restores the start view.
    public static async Task<string> Cameras()
    {
        RequirePlay();
        var ctl = Object.FindFirstObjectByType<CameraController>();
        var brain = Object.FindFirstObjectByType<Unity.Cinemachine.CinemachineBrain>();
        var c = Player();
        var box = c.GetComponent<BoxCollider>();
        var start = ctl.Current;
        bool namesOk = true, cockpitInside = false, oneActive = true; float cockpitNear = -1f;
        var seen = new List<string>();
        for (int i = 0; i < 3; i++)
        {
            ctl.Next();
            for (int f = 0; f < 3; f++) await NextFrame();
            string want = ctl.ActiveCamera.name;
            string got = brain.ActiveVirtualCamera != null ? brain.ActiveVirtualCamera.Name : "null";
            int active = ctl.cameras.Count(v => v.gameObject.activeInHierarchy);
            oneActive &= active == 1;
            namesOk &= got == want;
            seen.Add($"{ctl.Current}:{got}");
            if (ctl.Current == CameraView.Cockpit)
            {
                var cam = Camera.main;
                Vector3 lp = box.transform.InverseTransformPoint(cam.transform.position) - box.center;
                Vector3 h = box.size * 0.5f;
                cockpitInside = Mathf.Abs(lp.x) <= h.x && Mathf.Abs(lp.y) <= h.y && Mathf.Abs(lp.z) <= h.z;
                cockpitNear = cam.nearClipPlane;
                seen.Add($"eyeLocal({lp.x + box.center.x:0.00},{lp.y + box.center.y:0.00},{lp.z + box.center.z:0.00})");
            }
        }
        bool backToStart = ctl.Current == start;
        int pref = PlayerPrefs.GetInt(CameraController.PrefKey, -1);
        bool pass = namesOk && oneActive && cockpitInside && Mathf.Abs(cockpitNear - 0.05f) < 1e-4f && backToStart && pref == (int)start;
        return Result("Cameras", pass, new Json().Add("sequence", string.Join(" ", seen)).Add("namesMatch", namesOk).Add("exactlyOneActive", oneActive)
            .Add("cockpitInsideBody", cockpitInside).Add("cockpitNear", cockpitNear).Add("pref", pref).Add("start", start.ToString()));
    }

    // CameraPersist: set a view, reload the scene, and read the view the new CameraController starts in.
    public static async Task<string> CameraPersist(int view = 1)
    {
        RequirePlay();
        var ctl = Object.FindFirstObjectByType<CameraController>();
        var before = ctl.Current;
        ctl.Set((CameraView)view);
        Object.FindFirstObjectByType<RaceManager>().Restart();
        await Task.Delay(500);
        for (int f = 0; f < 5; f++) await NextFrame();
        var ctl2 = Object.FindFirstObjectByType<CameraController>();
        bool fresh = ctl2 && ctl2 != ctl;
        var brain = Object.FindFirstObjectByType<Unity.Cinemachine.CinemachineBrain>();
        string got = brain.ActiveVirtualCamera != null ? brain.ActiveVirtualCamera.Name : "null";
        string after = ctl2.Current.ToString();
        bool pass = fresh && (int)ctl2.Current == view && got == ctl2.ActiveCamera.name;
        ctl2.Set(before);
        return Result("CameraPersist", pass, new Json().Add("reloaded", fresh).Add("after", after).Add("active", got).Add("restored", before.ToString()));
    }

    // CamShot: switch to (and persist) a view, then run HudShot (race start + 6 s of driving) so a capture shows the view at speed.
    public static async Task<string> CamShot(int view)
    {
        RequirePlay();
        Object.FindFirstObjectByType<CameraController>().Set((CameraView)view);   // persisted, so the restart keeps it
        var r = await HudShot();
        var ctl = Object.FindFirstObjectByType<CameraController>();
        return r.Replace("\"metrics\":{", $"\"metrics\":{{\"view\":\"{ctl.Current}\",");
    }

    public static string ReleasePlayer()
    {
        var c = Player();
        Drive(c, 0f, 0f, false); Release(c);
        return Result("ReleasePlayer", true, new Json());
    }

    // ---------------- T09: performance ----------------
    // Edit or Play mode: per-car renderer/material/triangle/shadow-caster counts (active, enabled renderers only).
    public static string PerfCars()
    {
        var rows = new List<string>(); long sceneCarTris = 0;
        foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).OrderBy(c => c.name))
        {
            var rs = c.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToList();
            var mats = new HashSet<Material>(); long tris = 0; int casters = 0;
            foreach (var r in rs)
            {
                foreach (var m in r.sharedMaterials) if (m) mats.Add(m);
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) casters++;
                Mesh mesh = r is MeshRenderer ? r.GetComponent<MeshFilter>()?.sharedMesh : (r as SkinnedMeshRenderer)?.sharedMesh;
                if (!mesh) continue;
                for (int i = 0; i < mesh.subMeshCount; i++) tris += mesh.GetIndexCount(i) / 3;
            }
            sceneCarTris += tris;
            bool painted = c.GetComponent<CarPaint>() != null;
            rows.Add(new Json().Add("car", c.name).Add("renderers", rs.Count).Add("materials", mats.Count).Add("tris", (int)tris)
                .Add("shadowCasters", casters).Add("painted", painted).ToString());
        }
        int sceneTris = 0;
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            var r = mf.GetComponent<MeshRenderer>(); if (!r || !r.enabled || !r.gameObject.activeInHierarchy || !mf.sharedMesh) continue;
            for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) sceneTris += (int)(mf.sharedMesh.GetIndexCount(i) / 3);
        }
        var m2 = new Json().Add("carTris", (int)sceneCarTris).Add("sceneMeshTris", sceneTris)
            .Add("engineSynths", Object.FindObjectsByType<EngineSynth>(FindObjectsSortMode.None).Length)
            .Raw("cars", "[" + string.Join(",", rows) + "]");
        return Result("PerfCars", true, m2);
    }

    // Play mode: starts a Medium race (player on autopilot), lets the pack get going, then samples 300 rendered
    // frames: UnityStats batches/setPass/triangles and mean/p95 unscaled frame time. Budget per TECH_PLAN §4.
    // TV-MB: offRoot = a GameObject name to deactivate after the restart (a batch's view layers) and, with fogOff, the
    // TrackAtmosphere height fog set neutral: the "feature off" half of a same-session A/B.
    public static async Task<string> PerfRace(int frames = 300, float warmS = 4f, string offRoot = "", bool fogOff = false)
    {
        RequirePlay();
        GameSession.Difficulty = Difficulty.Medium;
        var rm = Object.FindFirstObjectByType<RaceManager>();
        rm.Restart();
        await Task.Delay(300); await WaitGame(1.3f);
        rm = Object.FindFirstObjectByType<RaceManager>();   // Restart reloads the scene
        if (!string.IsNullOrEmpty(offRoot)) { var off = GameObject.Find(offRoot); if (off) off.SetActive(false); }
        var taOff = fogOff ? Object.FindFirstObjectByType<TrackAtmosphere>() : null; if (taOff) taOff.enabled = false;
        var auto = rm.car.gameObject.AddComponent<AIDriver>();
        auto.profile = AIDriverProfile.PlayerBrain(); auto.line = Object.FindFirstObjectByType<RacingLine>(); auto.manager = rm;
        await WaitGame(0.1f);
        rm.StartRace();
        while (rm.State == RaceState.Countdown) await Task.Delay(10);
        await WaitGame(warmS);
        var dts = new List<float>(); var batches = new List<int>(); var setp = new List<int>(); var tris = new List<int>();
        var gcs = new List<long>();   // B16: "GC Allocated In Frame" (Editor: includes Editor-side allocations, compare before/after)
        var gcRec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
        int lastFrame = Time.frameCount;
        while (dts.Count < frames)
        {
            await Task.Delay(1);
            if (Time.frameCount == lastFrame) continue;
            lastFrame = Time.frameCount;
            gcs.Add(gcRec.LastValue);
            dts.Add(Time.unscaledDeltaTime * 1000f);
            batches.Add(UnityEditor.UnityStats.batches); setp.Add(UnityEditor.UnityStats.setPassCalls); tris.Add(UnityEditor.UnityStats.triangles);
        }
        if (auto) Object.Destroy(auto);
        var o = dts.OrderBy(x => x).ToList();
        float p95 = o[Mathf.Min(o.Count - 1, (int)(o.Count * 0.95f))];
        float mean = dts.Average();
        int bMax = batches.Max(), tMax = tris.Max();
        bool pass = tMax <= 1500000 && bMax <= 2500 && p95 <= 20f;
        var m = new Json().Add("frames", dts.Count).Add("meanMs", mean).Add("p95Ms", p95).Add("maxMs", o[o.Count - 1])
            .Add("batchesMean", (float)batches.Average()).Add("batchesMax", bMax).Add("setPassMean", (float)setp.Average())
            .Add("setPassMax", setp.Max()).Add("trisMean", (float)tris.Average()).Add("trisMax", tMax)
            .Add("srpBatcher", UnityEngine.Rendering.GraphicsSettings.useScriptableRenderPipelineBatching)
            .Add("gameViewPx", $"{Screen.width}x{Screen.height}").Add("raceState", rm.State.ToString())
            .Add("gcMeanB", (float)gcs.Average()).Add("gcMedianB", (float)gcs.OrderBy(x => x).ElementAt(gcs.Count / 2))
            .Add("gcZeroFrames", gcs.Count(x => x == 0)).Add("scene", UnityEngine.SceneManagement.SceneManager.GetActiveScene().name)
            .Add("offRoot", offRoot).Add("fogOff", fogOff);
        gcRec.Dispose();
        return Result("PerfRace", pass, m);
    }

    // T12a: every non-trigger collider that is not track surface / wall / ground / car must sit outside the walls
    // (distance to the centreline > TrackPath.wallOffset + 1.5 m at its closest bounds point). Edit or Play mode.
    public static string DecorColliders()
    {
        var path = Object.FindFirstObjectByType<TrackPath>();
        var line = Object.FindFirstObjectByType<RacingLine>();
        int checkedN = 0, inside = 0; string first = "";
        foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (c.isTrigger || c.GetComponentInParent<CarController>() || c is WheelCollider) continue;
            if (c.GetComponent<Surface>()) continue;                                    // road, curbs, run-off, verge, ground
            var mc = c as MeshCollider; if (mc && c.name.StartsWith("Wall")) continue;  // barrier ribbons
            if (c.name.StartsWith("Barrier")) continue;
            checkedN++;
            var b = c.bounds;
            float s = path.Project(b.center);
            Vector3 cp = path.PointAt(s); cp.y = b.center.y;
            float lat = Vector3.Distance(b.ClosestPoint(cp), cp);
            float lim = line && line.halfWidths != null && line.halfWidths.Length == path.Count ? line.HalfWidthAt(s) + 1.5f : path.wallOffset;
            if (lat < lim) { inside++; if (first == "") first = $"{c.name}@{F(s)}m lat {F(lat)}"; }
        }
        var m = new Json().Add("checked", checkedN).Add("inside", inside).Add("first", first);
        return Result("DecorColliders", inside == 0, m);
    }

    // T12a captures: put the player car at distance d (m past the S/F line along the TrackPath), settle, then the
    // caller captures the Game view. Pre-race (Ready), so nothing moves.
    public static async Task<string> PlaceAt(float d, float lateral = 0f)
    {
        RequirePlay();
        var rm = Object.FindFirstObjectByType<RaceManager>();
        var path = Object.FindFirstObjectByType<TrackPath>();
        var cps = rm.checkpoints;
        float s0 = path.Project(cps[0].transform.position);
        float s = path.Wrap(s0 + d);
        rm.car.Teleport(path.PointAt(s) + path.RightAt(s) * lateral + Vector3.up * 0.4f, Quaternion.LookRotation(path.TangentAt(s)));
        await WaitGame(2.5f);
        return Result("PlaceAt", true, new Json().Add("d", d).Add("x", rm.car.transform.position.x).Add("z", rm.car.transform.position.z));
    }

    // T12b captures: race running (autopilot player, Medium), player teleported to distance d past the S/F line, driven
    // for driveS seconds so the chase camera is at speed and behind the car; the pre-race HUD panel is hidden.
    // Leaves the race running; caller captures, then stops Play mode.
    public static async Task<string> RaceShot(float d, float driveS = 2.5f)
    {
        RequirePlay();
        var rm = Object.FindFirstObjectByType<RaceManager>();
        if (rm.State != RaceState.Running)
        {
            GameSession.Difficulty = Difficulty.Medium;
            rm.Restart(); await Task.Delay(300); await WaitGame(1.3f);
            rm = Object.FindFirstObjectByType<RaceManager>();
            var auto = rm.car.gameObject.AddComponent<AIDriver>();
            auto.profile = AIDriverProfile.PlayerBrain(); auto.line = Object.FindFirstObjectByType<RacingLine>(); auto.manager = rm;
            await WaitGame(0.1f);
            rm.StartRace();
            while (rm.State == RaceState.Countdown) await Task.Delay(10);
        }
        var path = Object.FindFirstObjectByType<TrackPath>();
        float s0 = path.Project(rm.checkpoints[0].transform.position);
        float s = path.Wrap(s0 + d);
        rm.car.Teleport(path.PointAt(s) + Vector3.up * 0.4f, Quaternion.LookRotation(path.TangentAt(s)));
        await WaitGame(driveS);
        int hidden = 0;
        var hud = Object.FindFirstObjectByType<RaceHUD>();
        var pf = typeof(RaceHUD).GetField("panel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (hud && pf?.GetValue(hud) is GameObject pg && pg.activeSelf) { pg.SetActive(false); hidden++; }
        await WaitGame(0.1f);
        return Result("RaceShot", true, new Json().Add("d", d).Add("kmh", rm.car.SpeedKmh).Add("x", rm.car.transform.position.x).Add("z", rm.car.transform.position.z).Add("panelsHidden", hidden));
    }

    // T16 captures: a fixed "ShotCam" (URP post on) at a world pose, for `capture game_view --source camera --camera ShotCam`.
    public static string ShotCam(float x, float y, float z, float yaw, float pitch, float fov = 60f)
    {
        RequirePlay();
        var go = GameObject.Find("ShotCam");
        if (!go)
        {
            go = new GameObject("ShotCam");
            var c = go.AddComponent<Camera>(); c.farClipPlane = 4000f; c.nearClipPlane = 0.3f; c.depth = -5;
            var d = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(c); d.renderPostProcessing = true;
        }
        go.GetComponent<Camera>().fieldOfView = fov;
        go.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(pitch, yaw, 0f));
        return Result("ShotCam", true, new Json().Add("x", x).Add("y", y).Add("z", z));
    }

    // B04b captures: HUD off for the spec's signature shots (VICFALLS_SPEC §4). on = true restores it.
    public static string HudCanvases(bool on = false)
    {
        RequirePlay(); int nC = 0;
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (c.renderMode != RenderMode.WorldSpace) { c.enabled = on; nC++; } }
        return Result("HudCanvases", true, new Json().Add("canvases", nC).Add("on", on));
    }

    // ---------------- T10: modes + records ----------------
    // Loads a track scene in Play mode with the given mode (0 Circuit Race, 1 Time Trial); returns the racer count.
    public static async Task<string> LoadTrack(string scene, int mode = 0)
    {
        RequirePlay();
        GameSession.Mode = (RaceMode)mode;
        UnityEngine.SceneManagement.SceneManager.LoadScene(scene);
        await Task.Delay(300); await WaitGame(1f);
        var rm = Object.FindFirstObjectByType<RaceManager>();
        int cars = Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).Length;
        return Result("LoadTrack", rm && rm.mode == (RaceMode)mode, new Json().Add("scene", scene).Add("mode", rm ? rm.mode.ToString() : "?")
            .Add("racers", rm ? rm.Racers.Count : 0).Add("cars", cars));
    }

    static string Arr(float[] a) => "[" + string.Join(",", (a ?? new float[0]).Select(F)) + "]";

    // Time Trial on a track (default Mbare): 1 racer only; an autopilot lap stores RaceRecords.Get(track,"TT").bestLap > 0;
    // a split delta text shows on lap 2; END SESSION shows the results + credits; after a scene reload (and a fresh read
    // of PlayerPrefs) the record is still there; the other track's record is not what this HUD shows.
    public static async Task<string> TimeTrial(string scene = "MbareStreet", float timeScale = 2f, float timeoutS = 400f)
    {
        RequirePlay();
        GameSession.Difficulty = Difficulty.Medium; GameSession.TimeTrialLaps = 0;
        string load = await LoadTrack(scene, 1);
        var rm = Object.FindFirstObjectByType<RaceManager>();
        var hud = Object.FindFirstObjectByType<RaceHUD>();
        string track = rm.TrackId;
        int racers = rm.Racers.Count, cars = Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).Length;
        int aiDrivers = Object.FindObjectsByType<AIDriver>(FindObjectsSortMode.None).Length;
        float before = RaceRecords.Get(track, "TT").bestLap;
        string otherTrack = track == "mbare" ? "savanna" : "mbare";
        int creditsBefore = RaceRecords.Credits;
        var auto = rm.car.gameObject.AddComponent<AIDriver>();
        auto.profile = AIDriverProfile.PlayerBrain(); auto.line = Object.FindFirstObjectByType<RacingLine>(); auto.manager = rm;
        await WaitGame(0.1f);
        rm.StartRace();
        while (rm.State == RaceState.Countdown) await Task.Delay(10);
        Time.timeScale = timeScale;
        var splits = new List<string>(); string lap2Split = ""; float lap1 = 0f, lap2 = 0f;
        void OnSplit(int sec, float t, float d, int kind) { splits.Add($"L{rm.Lap}:{rm.LastSplitText}:{kind}"); }
        rm.SplitPassed += OnSplit;
        float t0 = Time.time; string hudSplitSeen = "";
        try
        {
            while (Time.time - t0 < timeoutS && rm.PlayerLaps.CompletedLaps < 2)
            {
                if (rm.PlayerLaps.CompletedLaps == 1 && lap1 <= 0f) lap1 = rm.PlayerLaps.LastLapTime;
                if (rm.Lap == 2 && hud.SplitText.Length > 0 && (hud.SplitText.Contains("+") || hud.SplitText.Contains("-")) && hudSplitSeen == "")
                    hudSplitSeen = hud.SplitText;
                await Task.Delay(10);
            }
            lap2 = rm.PlayerLaps.LastLapTime;
        }
        finally { rm.SplitPassed -= OnSplit; Time.timeScale = 1f; }
        lap2Split = string.Join(" ", splits.Where(x => x.StartsWith("L2:") || x.StartsWith("L3:")));
        var rec = RaceRecords.Get(track, "TT");
        float stored = rec.bestLap;
        string storedSplits = Arr(rec.bestSplits), storedSectors = Arr(rec.bestSectors);
        rm.TogglePause(); await NextFrame();
        rm.EndSession();
        await WaitGame(2.5f);
        string title = ((TMPro.TMP_Text)typeof(RaceHUD).GetField("resultsTitle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(hud)).text;
        string credits = hud.CreditsText.Replace("\n", " | ");
        var rows = hud.ResultRowsText.ToList();
        int earned = rm.CreditsEarned;
        bool ended = rm.State == RaceState.Finished;
        // persistence: drop the in-memory copy, reload the scene, read again
        RaceRecords.ReloadLocal();
        rm.Restart(); await Task.Delay(300); await WaitGame(1f);
        rm = Object.FindFirstObjectByType<RaceManager>(); hud = Object.FindFirstObjectByType<RaceHUD>();
        await NextFrame();
        float reloaded = RaceRecords.Get(track, "TT").bestLap;
        string bestHud = ((TMPro.TMP_Text)typeof(RaceHUD).GetField("bestText", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(hud)).text;
        float other = RaceRecords.Get(otherTrack, "TT").bestLap, otherRace = RaceRecords.Get(otherTrack, "Race").bestLap;
        bool hudOwn = bestHud == $"BEST LAP {RaceManager.FormatTime(reloaded)}";
        bool noLeak = (other <= 0f || bestHud != $"BEST LAP {RaceManager.FormatTime(other)}") && (otherRace <= 0f || bestHud != $"BEST LAP {RaceManager.FormatTime(otherRace)}");
        int racersAfter = rm.Racers.Count;
        GameSession.Mode = RaceMode.CircuitRace;
        bool pass = racers == 1 && cars == 1 && aiDrivers == 0 && stored > 0f && Mathf.Approximately(reloaded, stored) && hudSplitSeen != ""
                    && ended && rows.Count == 1 && (before > 0f || earned > 0) && RaceRecords.Credits == creditsBefore + earned && hudOwn && noLeak && racersAfter == 1;
        var m = new Json().Raw("load", load).Add("track", track).Add("racers", racers).Add("cars", cars).Add("aiDrivers", aiDrivers)
            .Add("recordBefore", before).Add("lap1", lap1).Add("lap2", lap2).Add("storedBestLap", stored).Add("bestSplits", storedSplits)
            .Add("bestSectors", storedSectors).Add("reloadedBestLap", reloaded).Add("splitsLap2", lap2Split).Add("hudSplitLap2", hudSplitSeen)
            .Add("allSplits", string.Join(" ", splits)).Add("ended", ended).Add("title", title).Add("rows", string.Join(" / ", rows))
            .Add("creditsEarned", earned).Add("creditsLine", credits).Add("creditsTotal", RaceRecords.Credits).Add("hudBest", bestHud)
            .Add("hudShowsOwnRecord", hudOwn).Add("otherTrackTT", other).Add("otherTrackRace", otherRace).Add("noLeak", noLeak)
            .Add("racersAfterReload", racersAfter).Add("medal", RaceRecords.Get(track, "TT").medal);
        return Result("TimeTrial", pass, m);
    }

    // FIX-R2a soak: Medium Circuit Race on the open track, autopilot player. Until every car finishes lap 1: min distance
    // (xz) of every car centre to every gate pole, pole-to-road-edge clearance, car-car min distance in the first 400 m,
    // positions a permutation of 1..N at 5 Hz. Pass: no car within 2.0 m of a pole centre, positions valid, 0 resets.
    public static async Task<string> PillarSoak(float timeoutS = 90f)
    {
        RequirePlay();
        GameSession.Difficulty = Difficulty.Medium; GameSession.CatchUp = true; GameSession.Mode = RaceMode.CircuitRace;
        Object.FindFirstObjectByType<RaceManager>().Restart();
        await Task.Delay(300); await WaitGame(1.3f);
        var rm = Object.FindFirstObjectByType<RaceManager>();
        var path = Object.FindFirstObjectByType<TrackPath>();
        var racers = rm.Racers.ToList();
        var poles = new List<Vector3>();
        float minPoleLat = float.MaxValue;
        foreach (var cp in rm.checkpoints)
            foreach (Transform ch in cp.transform)
                if (ch.name == "Pole")
                {
                    poles.Add(ch.position);
                    float s = path.Project(ch.position);
                    minPoleLat = Mathf.Min(minPoleLat, Mathf.Abs(Vector3.Dot(ch.position - path.PointAt(s), path.RightAt(s))));
                }
        var auto = rm.car.gameObject.AddComponent<AIDriver>();
        auto.profile = AIDriverProfile.PlayerBrain(); auto.line = Object.FindFirstObjectByType<RacingLine>(); auto.manager = rm;
        await WaitGame(0.1f);
        rm.StartRace();
        while (rm.State == RaceState.Countdown) await Task.Delay(10);
        float t0 = Time.time, next = t0, minPole = float.MaxValue, minCarCar = float.MaxValue; string minPoleWho = "", carCarWho = "";
        int samples = 0, permFails = 0;
        var rows = new List<string>();
        foreach (var r in racers) { var d = r.GetComponent<AIDriver>(); rows.Add($"{r.code}:row{(d ? d.GridRow : -1)}"); }
        while (Time.time - t0 < timeoutS && !racers.All(r => r.Laps.CompletedLaps >= 1))
        {
            foreach (var r in racers)
            {
                if (r.Laps.CompletedLaps >= 1) continue;
                Vector3 p = r.transform.position; p.y = 0f;
                foreach (var q in poles)
                {
                    Vector3 qq = q; qq.y = 0f;
                    float d = (p - qq).magnitude;
                    if (d < minPole) { minPole = d; minPoleWho = $"{r.code}@{Time.time - t0:F1}s"; }
                }
                if (r.Progress < 400f)
                    foreach (var o in racers)
                        if (o != r && o.Progress < 400f)
                        {
                            float d = (r.transform.position - o.transform.position).magnitude;
                            if (d < minCarCar) { minCarCar = d; carCarWho = $"{r.code}-{o.code}@{Time.time - t0:F1}s"; }
                        }
            }
            if (Time.time >= next)
            {
                next += 0.2f; samples++;
                var pos = racers.Select(r => r.Position).OrderBy(x => x).ToArray();
                for (int i = 0; i < pos.Length; i++) if (pos[i] != i + 1) { permFails++; break; }
            }
            await Task.Delay(5);
        }
        float lap1All = Time.time - t0;
        int resets = racers.Sum(r => r.Laps.Resets);
        bool allLap1 = racers.All(r => r.Laps.CompletedLaps >= 1);
        if (auto) Object.Destroy(auto);
        bool pass = allLap1 && minPole > 2.0f && permFails == 0 && resets == 0 && racers.Count == 6;
        var m = new Json().Add("track", rm.TrackId).Add("racers", racers.Count).Add("poles", poles.Count).Add("minPoleLateralFromCentre", minPoleLat)
            .Add("halfWidthPlusRunOff", path.wallOffset).Add("minCarPoleDist", minPole).Add("minCarPoleWho", minPoleWho)
            .Add("minCarCarFirst400m", minCarCar).Add("carCarWho", carCarWho).Add("samples", samples).Add("permFails", permFails)
            .Add("resets", resets).Add("allLap1", allLap1).Add("lap1AllS", lap1All).Add("gridRows", string.Join(" ", rows))
            .Add("lap1Times", string.Join(" ", racers.Select(r => $"{r.code}:{r.Laps.LastLapTime:F1}")));
        return Result("PillarSoak", pass, m);
    }

    // ---------------- T11: main menu ----------------
    static async Task<MainMenu> LoadMenu()
    {
        ScreenTransition.FastMode = true;   // D2: no boot splash / readable-tip hold in tests
        GridIntro.Skip = true;              // D2: menu-started races go straight to Ready
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "MainMenu")
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
            await Task.Delay(300);
        }
        await WaitReal(0.6f);
        return Object.FindFirstObjectByType<MainMenu>();
    }

    static async Task WaitReal(float seconds) { float end = Time.realtimeSinceStartup + seconds; while (Time.realtimeSinceStartup < end) await Task.Delay(5); }

    static async Task<bool> WaitScene(string name, float timeoutS = 6f)
    {
        float end = Time.realtimeSinceStartup + timeoutS;
        while (Time.realtimeSinceStartup < end)
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == name && Object.FindFirstObjectByType<RaceManager>() != null || 
                (name == "MainMenu" && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == name)) { await WaitReal(0.8f); return true; }
            await Task.Delay(10);
        }
        return false;
    }

    /// Menu flow: keyboard path through the public selection API (Update maps arrows/WASD/Enter/Esc onto exactly these
    /// calls): Title →Enter→ Main →↓↓ GARAGE →Enter→ Garage →→ paint 1 →Enter (owned, applied) →Esc→ Main; then
    /// StartQuickRace("mbare", CircuitRace, gt3r, Medium, 3) → MbareStreet, 6 racers, 3 laps, player paint = swatch 1;
    /// Esc pause → QUIT TO MENU (selection API) → MainMenu; StartQuickRace("savanna", TimeTrial) → 1 racer; Q quit → menu.
    public static async Task<string> MenuFlow()
    {
        RequirePlay();
        var menu = await LoadMenu();
        var m = new Json();
        if (!menu) return Result("MenuFlow", false, m, "no MainMenu");
        var es = UnityEngine.EventSystems.EventSystem.current;
        string module = es && es.currentInputModule ? es.currentInputModule.GetType().Name : (es ? es.GetComponent<UnityEngine.EventSystems.BaseInputModule>()?.GetType().Name ?? "none" : "none");
        bool hasStandalone = Object.FindFirstObjectByType<UnityEngine.EventSystems.StandaloneInputModule>() != null;
        string s0 = menu.Current.ToString();
        menu.Submit(); await WaitReal(0.45f);
        string s1 = menu.Current.ToString();
        menu.Navigate(1, 0); menu.Navigate(1, 0);
        int selGarage = menu.Selection;
        menu.Submit(); await WaitReal(0.45f);
        string s2 = menu.Current.ToString();
        menu.Navigate(0, 1);
        int cursor = menu.PaintCursor;
        Color preview = menu.CarColor;
        menu.Submit();
        int worn = menu.PaintIndex;
        Color chosen = MainMenu.Swatches[worn].color;
        menu.Back(); await WaitReal(0.45f);
        string s3 = menu.Current.ToString(); int sel3 = menu.Selection;
        bool navOk = s0 == "Title" && s1 == "Main" && selGarage == 2 && s2 == "Garage" && cursor == 1 && worn == 1 && s3 == "Main" && sel3 == 2
                     && preview == MainMenu.Swatches[1].color;

        MainMenu.StartQuickRace("mbare", RaceMode.CircuitRace, "gt3r", Difficulty.Medium, 3);
        bool loadedMbare = await WaitScene("MbareStreet");
        var rm = Object.FindFirstObjectByType<RaceManager>();
        string sceneA = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        int racersA = rm ? rm.Racers.Count : 0, lapsA = rm ? rm.laps : 0;
        var cp = rm && rm.car ? rm.car.GetComponent<CarPaint>() : null;
        bool paintOk = cp && cp.color == chosen;
        // the renderer really carries it
        bool mpbOk = false;
        if (cp)
        {
            var mpb = new MaterialPropertyBlock();
            foreach (var r in cp.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length && !mpbOk; i++)
                    if (mats[i] && cp.slots.Any(sl => mats[i].name.IndexOf(sl, System.StringComparison.OrdinalIgnoreCase) >= 0)) { r.GetPropertyBlock(mpb, i); mpbOk = mpb.GetColor("_BaseColor") == cp.RenderColor(chosen); }   // B01: clear coat deepens the swatch
                if (mpbOk) break;
            }
        }
        // pause → QUIT TO MENU through the pause selection
        rm.StartRace(); await WaitReal(0.3f);
        rm.TogglePause(); await NextFrame();
        var hud = Object.FindFirstObjectByType<RaceHUD>();
        string pauseMenu = hud ? hud.PauseMenuText : "";
        rm.PauseMove(1); rm.PauseMove(1);
        var item = rm.PauseItems[rm.PauseIndex];
        string pauseMenu2 = hud ? hud.PauseMenuText : "";
        rm.PauseActivate(item);
        bool backA = await WaitScene("MainMenu");
        await WaitReal(0.4f);
        menu = Object.FindFirstObjectByType<MainMenu>();
        bool scaleOk = Time.timeScale == 1f;

        MainMenu.StartQuickRace("savanna", RaceMode.TimeTrial, "gt3r", Difficulty.Medium, 3);
        bool loadedSav = await WaitScene("SavannaCircuit");
        rm = Object.FindFirstObjectByType<RaceManager>();
        string sceneB = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        int racersB = rm ? rm.Racers.Count : 0;
        bool ttB = rm && rm.TimeTrial;
        rm.QuitToMenu();
        bool backB = await WaitScene("MainMenu");
        bool menuRemembers = false;
        menu = Object.FindFirstObjectByType<MainMenu>();
        if (menu) menuRemembers = menu.TrackIndex == 1 && menu.Mode == RaceMode.TimeTrial && menu.PaintIndex == 1;
        // T16: the third card starts Victoria Falls (Circuit Race, 6 racers), then back to the menu
        MainMenu.StartQuickRace("vicfalls", RaceMode.CircuitRace, "gt3r", Difficulty.Medium, 3);
        bool loadedVf = await WaitScene("VictoriaFalls");
        rm = Object.FindFirstObjectByType<RaceManager>();
        int racersC = rm ? rm.Racers.Count : 0;
        string trackC = rm && rm.track ? rm.track.trackId : "?";
        if (rm) rm.QuitToMenu();
        bool backC = await WaitScene("MainMenu");
        // T17: the fourth card starts Cape Town (Circuit Race, 6 racers), then back to the menu
        MainMenu.StartQuickRace("capetown", RaceMode.CircuitRace, "gt3r", Difficulty.Medium, 3);
        bool loadedCt = await WaitScene("CapeTown");
        rm = Object.FindFirstObjectByType<RaceManager>();
        int racersD = rm ? rm.Racers.Count : 0;
        string trackD = rm && rm.track ? rm.track.trackId : "?";
        if (rm) rm.QuitToMenu();
        bool backD = await WaitScene("MainMenu");
        // Phase 3 roster: GARAGE → CAR row → cycle to the Bugatti Chiron → the race spawns that model on the same VehicleConfig
        menu = Object.FindFirstObjectByType<MainMenu>();
        string newCar = "", activeSkin = ""; bool carOk = false, sameCfg = false; float carR = 0f; int selCar = -1;
        if (menu)
        {
            menu.ShowScreen(MainMenu.Screen.Garage); await WaitReal(0.45f);
            menu.Navigate(1, 0);   // PAINT → CAR
            selCar = menu.Selection;
            for (int k = 0; k < 10 && menu.SelectedCar != "chiron"; k++) menu.Navigate(0, 1);
            newCar = menu.SelectedCar;
            menu.Back(); await WaitReal(0.45f);
            MainMenu.StartQuickRace("savanna", RaceMode.CircuitRace, menu.SelectedCar, Difficulty.Medium, 1);
            if (await WaitScene("SavannaCircuit"))
            {
                rm = Object.FindFirstObjectByType<RaceManager>();
                var sk = rm && rm.car ? rm.car.GetComponent<CarSkins>() : null;
                activeSkin = sk ? sk.Active : "none";
                carR = rm && rm.car ? rm.car.wheels[0].radius : 0f;
                sameCfg = rm && rm.car && rm.car.config && rm.car.config.id == "GT3R";
                var skin = sk ? sk.skins.FirstOrDefault(s => s.id == "chiron") : null;
                carOk = selCar == 1 && newCar == "chiron" && activeSkin == "chiron" && skin != null && skin.model && skin.model.activeInHierarchy
                        && skin.pivots.All(p => p && p.gameObject.activeInHierarchy) && Mathf.Abs(carR - 0.369f) < 0.02f;
                if (rm) rm.QuitToMenu();
                await WaitScene("MainMenu");
            }
            menu = Object.FindFirstObjectByType<MainMenu>();
            if (menu) menu.SelectCar(0);   // back to the default car (saved in PlayerPrefs)
        }

        bool pass = carOk && sameCfg && navOk && loadedMbare && sceneA == "MbareStreet" && racersA == 6 && lapsA == 3 && paintOk && mpbOk
                    && item == RaceManager.PauseItem.QuitToMenu && backA && scaleOk && loadedSav && racersB == 1 && ttB && backB
                    && module == "InputSystemUIInputModule" && !hasStandalone && menuRemembers && loadedVf && racersC == 6 && trackC == "vicfalls" && backC
                    && loadedCt && racersD == 6 && trackD == "capetown" && backD;
        m.Add("module", module).Add("standalone", hasStandalone).Add("nav", $"{s0}>{s1}>sel{selGarage}>{s2}>cursor{cursor}>worn{worn}>{s3}/sel{sel3}").Add("navOk", navOk)
         .Add("sceneA", sceneA).Add("racersA", racersA).Add("lapsA", lapsA).Add("paintOk", paintOk).Add("mpbOk", mpbOk)
         .Add("pauseMenu", pauseMenu).Add("pauseMenuAfterMove", pauseMenu2).Add("pauseItem", item.ToString()).Add("backToMenuA", backA)
         .Add("sceneB", sceneB).Add("racersB", racersB).Add("timeTrialB", ttB).Add("backToMenuB", backB).Add("menuRemembers", menuRemembers)
         .Add("loadedVicFalls", loadedVf).Add("racersC", racersC).Add("trackC", trackC).Add("backToMenuC", backC)
         .Add("loadedCapeTown", loadedCt).Add("racersD", racersD).Add("trackD", trackD).Add("backToMenuD", backD)
         .Add("garageCarRow", selCar).Add("garageCar", newCar).Add("raceSkin", activeSkin).Add("raceWheelR", carR).Add("sameConfig", sameCfg).Add("carOk", carOk);
        // leave the session as a direct track play would see it
        GameSession.Mode = RaceMode.CircuitRace; GameSession.Laps = 0; GameSession.Paint = null; GameSession.Difficulty = Difficulty.Medium;
        // and the menu as a fresh player finds it (Mbare, Circuit Race, Kente Teal)
        PlayerPrefs.SetInt("sunscar.menu.track", 0); PlayerPrefs.SetInt("sunscar.menu.mode", 0); PlayerPrefs.SetString("sunscar.paint", "kente_teal"); PlayerPrefs.Save();
        return Result("MenuFlow", pass, m);
    }

    /// Shows a menu screen for a capture (0 Title, 1 Main, 2 QuickRace, 3 Garage, 4 Settings); garage cursor on paint i.
    /// D2 capture helper: menu screen (0 Title … 5 Credits), then `steps` Navigate(0,1) on Main / paint rail, garage category
    /// or settings tab `sub`, input family (0 kb, 1 xbox, 2 ps); `splash` replays the boot splash.
    public static async Task<string> UIShot(int screen, int steps = 0, int sub = -1, int family = 0, bool splash = false)
    {
        RequirePlay();
        var menu = await LoadMenu();
        UIInputMode.Set((UIInputMode.Family)family);
        menu.ShowScreen((MainMenu.Screen)screen);
        if (screen == 3 && sub >= 0) menu.SetCategory((MainMenu.Category)sub);
        if (screen == 4 && sub >= 0) menu.SetSettingsTab(sub);
        for (int i = 0; i < steps; i++) { menu.Navigate(screen == 1 ? 0 : 0, 1); await WaitReal(0.05f); }
        if (splash) { menu.ReplaySplash(); await WaitReal(0.95f); }
        else await WaitReal(1.0f);
        return Result("UIShot", true, new Json().Add("screen", menu.Current.ToString()).Add("selection", menu.Selection).Add("lastCue", UISfx.LastCue.HasValue ? UISfx.LastCue.Value.ToString() : "none"));
    }

    /// D2 race-side captures. kind: 0 loading card (from the menu), 1 countdown, 2 HUD mid-race (chase), 3 HUD cockpit,
    /// 4 pause, 5 grid intro. Leaves the scene in that state for `capture game_view`.
    public static async Task<string> UIRaceShot(int kind)
    {
        RequirePlay();
        var j = new Json();
        if (kind == 0 || kind == 5)
        {
            var menu = await LoadMenu();
            ScreenTransition.FastMode = kind == 5;
            GridIntro.Skip = kind != 5;
            MainMenu.StartQuickRace("mbare", RaceMode.CircuitRace, "gt3r", Difficulty.Medium, 3);
            if (kind == 0) { await WaitReal(0.9f); return Result("UIRaceShot", true, j.Add("kind", kind)); }
            await WaitScene("MbareStreet");
            await WaitReal(2.2f);
            return Result("UIRaceShot", GridIntro.Active, j.Add("kind", kind).Add("introActive", GridIntro.Active));
        }
        var rm = Object.FindFirstObjectByType<RaceManager>();
        if (!rm) return Result("UIRaceShot", false, j, "no race");
        if (kind == 1)
        {
            if (rm.State != RaceState.Ready) { rm.Restart(); await Task.Delay(300); await WaitGame(1.0f); rm = Object.FindFirstObjectByType<RaceManager>(); }
            rm.StartRace();
            float t0 = Time.realtimeSinceStartup;
            while (rm.State == RaceState.Countdown && Time.realtimeSinceStartup - t0 < 1.4f) await Task.Delay(10);
            return Result("UIRaceShot", rm.State == RaceState.Countdown, j.Add("kind", kind).Add("state", rm.State.ToString()));
        }
        if (kind == 2 || kind == 3)
        {
            await RaceShot(900f, 4f);
            var cc = Object.FindFirstObjectByType<CameraController>();
            if (cc) cc.Set(kind == 3 ? CameraView.Cockpit : CameraView.Chase, false);
            await WaitGame(1.0f);
            return Result("UIRaceShot", true, j.Add("kind", kind));
        }
        if (kind == 4)
        {
            if (!rm.Paused) rm.TogglePause();
            await WaitReal(0.5f);
            return Result("UIRaceShot", rm.Paused, j.Add("kind", kind));
        }
        return Result("UIRaceShot", false, j, "kind?");
    }

    /// D2: HUD allocation over `frames` frames mid-race (GC.GetAllocatedBytesForCurrentThread delta, HUD Update only
    /// is not isolable — this is the whole main thread, so compare against the HUD disabled).
    public static async Task<string> HudGC(int frames = 120)
    {
        RequirePlay();
        var rm = Object.FindFirstObjectByType<RaceManager>();
        if (!rm || rm.State != RaceState.Running) await RaceShot(600f, 2f);
        var hud = Object.FindFirstObjectByType<RaceHUD>();
        // "GC Allocated In Frame" (Profiler counter, Editor + dev players) kept as a per-frame history; the test waits with
        // ONE Task.Delay so its own polling does not pollute the frames it measures. HUD on vs HUD off.
        async Task<long> Run()
        {
            using var rec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", frames + 8);
            int f0 = Time.frameCount;
            await Task.Delay(Mathf.CeilToInt(frames * 1000f / Mathf.Max(20f, 1f / Mathf.Max(1e-4f, Time.unscaledDeltaTime))) + 500);
            int n = Mathf.Min(frames, rec.Count - 2);
            long sum = 0;
            for (int i = 0; i < n; i++) sum += rec.GetSample(i + 1).Value;   // skip the first (partial) frame
            return n > 0 ? sum * frames / n : 0;
        }
        long withHud = await Run();
        hud.enabled = false;
        long without = await Run();
        hud.enabled = true;
        long perFrame = (withHud - without) / frames;
        return Result("HudGC", perFrame <= 512,   // Editor TMP/uGUI rebuild noise; HUD code itself builds no per-frame strings
            new Json().Add("frames", frames).Add("bytesWithHud", withHud).Add("bytesWithoutHud", without).Add("hudBytesPerFrame", perFrame));
    }

    /// D2 sound sweep: every menu interaction (Navigate / Submit / Back / tab / category / paint / car) must play a UISfx cue.
    public static async Task<string> UISound()
    {
        RequirePlay();
        var menu = await LoadMenu();
        var silent = new List<string>(); int steps = 0;
        async Task Step(string name, System.Action a)
        {
            await WaitReal(0.3f);
            int before = UISfx.PlayCount; a(); steps++;
            await WaitReal(0.05f);
            if (UISfx.PlayCount == before) silent.Add(name + "@" + menu.Current);
        }
        await Step("submit-title", menu.Submit); await WaitReal(0.4f);
        for (int i = 0; i < 6; i++) await Step("nav-main", () => menu.Navigate(0, 1));
        await Step("nav-main-up", () => menu.Navigate(-1, 0));
        while (menu.Selection != 3) menu.Navigate(0, 1);
        await Step("submit-career-locked", menu.Submit);
        while (menu.Selection != 2) menu.Navigate(0, -1);
        await Step("submit-garage", menu.Submit); await WaitReal(0.5f);
        await Step("paint-right", () => menu.Navigate(0, 1));
        await Step("paint-submit", menu.Submit);
        for (int c = 0; c < 6; c++) await Step("category", () => menu.SetCategory((MainMenu.Category)((c + 2) % 6)));
        await Step("row-down", () => menu.Navigate(1, 0));
        await Step("car-right", () => menu.Navigate(0, 1));
        await Step("car-left", () => menu.Navigate(0, -1));
        await Step("back-garage", menu.Back); await WaitReal(0.5f);
        while (menu.Selection != 0) menu.Navigate(0, -1);
        await Step("submit-race", menu.Submit); await WaitReal(0.4f);
        await Step("track-right", () => menu.Navigate(0, 1));
        await Step("row-down", () => menu.Navigate(1, 0));
        await Step("mode", () => menu.Navigate(0, 1));
        await Step("mode-back", () => menu.Navigate(0, -1));
        await Step("back-qr", menu.Back); await WaitReal(0.4f);
        while (menu.Selection != 4) menu.Navigate(0, 1);
        await Step("submit-settings", menu.Submit); await WaitReal(0.4f);
        for (int t = 0; t < 5; t++)
        {
            int tt = t;
            await Step("tab", () => menu.SetSettingsTab(tt));
            await Step("row", () => menu.Navigate(1, 0));
            await Step("change", () => menu.Navigate(0, 1));
            await Step("change-back", () => menu.Navigate(0, -1));
        }
        await Step("back-settings", menu.Back); await WaitReal(0.4f);
        await Step("back-main", menu.Back); await WaitReal(0.4f);
        // restore defaults the sweep touched
        menu.SelectPaint(0); menu.SelectCar(0);
        PlayerPrefs.SetInt("sunscar.menu.track", 0); PlayerPrefs.SetInt("sunscar.menu.mode", 0); PlayerPrefs.Save();
        return Result("UISound", silent.Count == 0, new Json().Add("steps", steps).Add("silent", string.Join(",", silent)).Add("plays", UISfx.PlayCount));
    }

    // ---------------- B15: de-badged roster ----------------
    // Garage car-cycle check: 8 roster cars, fictional names only (no real maker / model word), no CC BY-NC-SA 992, and
    // SelectCar(i) shows exactly car i. The saved garage car (shared PlayerPrefs with the built app) is restored after.
    static readonly string[] BrandWords = { "porsche", "bmw", "nissan", "skyline", "koenigsegg", "bugatti", "chiron", "honda", "civic",
                                            "911", "930", "992", "m4", "e36", "m3", "r34", "gt-r", "one:1", "ek9", "eg6", "michelin", "bridgestone" };
    public static async Task<string> GarageRoster()
    {
        RequirePlay();
        var menu = await LoadMenu();
        var m = new Json();
        if (!menu || menu.carIds == null) return Result("GarageRoster", false, m, "no MainMenu roster");
        string saved = PlayerPrefs.GetString("sunscar.car", RaceRecords.DefaultCar);
        menu.ShowScreen(MainMenu.Screen.Garage); await WaitReal(0.3f);
        var bad = new List<string>(); int shownOk = 0;
        for (int i = 0; i < menu.carIds.Length; i++)
        {
            string n = menu.carNames[i].ToLowerInvariant();
            foreach (var w in BrandWords) if (System.Text.RegularExpressions.Regex.IsMatch(n, "(^|[^a-z0-9])" + System.Text.RegularExpressions.Regex.Escape(w) + "($|[^a-z0-9])")) bad.Add(menu.carNames[i] + ":" + w);
            menu.SelectCar(i); await WaitReal(0.15f);
            int active = 0; bool mine = menu.carModels[i] && menu.carModels[i].activeSelf;
            foreach (var go in menu.carModels) if (go && go.activeSelf) active++;
            if (mine && active == 1 && menu.SelectedCar == menu.carIds[i] && GameSession.CarId == menu.carIds[i]) shownOk++;
        }
        bool no992 = !menu.carIds.Any(id => id.Contains("992")) && !menu.carNames.Any(n => n.Contains("992"));
        int back = System.Array.IndexOf(menu.carIds, saved); menu.SelectCar(back < 0 ? 0 : back);
        m.Add("cars", menu.carIds.Length).Add("shownOk", shownOk).Add("brandHits", bad.Count).Add("no992", no992)
         .Add("names", string.Join(" | ", menu.carNames)).Add("restored", PlayerPrefs.GetString("sunscar.car", ""));
        return Result("GarageRoster", menu.carIds.Length == 8 && shownOk == 8 && bad.Count == 0 && no992, m, bad.Count > 0 ? string.Join(", ", bad) : null);
    }

    // B15 close-ups: garage car i on the turntable (UI off), ShotCam at view 0 front 3/4, 1 rear 3/4, 2 side, 3 nose low,
    // 4 cockpit (driver's eye); then `capture game_view --source camera --camera ShotCam`. Restore with GarageRoster/SelectCar.
    public static async Task<string> GarageCarShot(int i, int view)
    {
        RequirePlay();
        var menu = await LoadMenu();
        if (menu.Current != MainMenu.Screen.Garage) { menu.ShowScreen(MainMenu.Screen.Garage); await WaitReal(0.3f); }
        if (menu.CarIndex != i) { menu.SelectCar(i); await WaitReal(0.3f); }
        HudCanvases(false);
        var car = menu.carModels[i];
        var b = new Bounds(car.transform.position, Vector3.zero);
        foreach (var r in car.GetComponentsInChildren<Renderer>()) if (r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer)) b.Encapsulate(r.bounds);
        Vector3 f = car.transform.forward; f.y = 0; f.Normalize(); Vector3 rt = Vector3.Cross(Vector3.up, f);
        float L = Mathf.Max(b.size.x, b.size.z); Vector3 c = b.center; Vector3 eye; Vector3 look = c; float fov = 40f;
        switch (view)
        {
            case 0: eye = c + (f * 0.85f + rt * 0.55f).normalized * L * 1.05f + Vector3.up * 0.55f; break;
            case 1: eye = c + (-f * 0.85f - rt * 0.55f).normalized * L * 1.05f + Vector3.up * 0.65f; break;
            case 2: eye = c + rt * L * 1.15f + Vector3.up * 0.15f; break;
            case 3: eye = c + f * L * 0.62f + Vector3.up * -0.05f; look = c + f * L * 0.3f; fov = 50f; break;
            default: eye = c + f * L * 0.02f + rt * -0.28f + Vector3.up * (b.size.y * 0.35f); look = eye + f * 2f + Vector3.down * 0.35f; fov = 70f; break;
        }
        var rot = Quaternion.LookRotation(look - eye);
        ShotCam(eye.x, eye.y, eye.z, rot.eulerAngles.y, rot.eulerAngles.x, fov);
        var sc = GameObject.Find("ShotCam").GetComponent<Camera>(); sc.depth = 50; sc.nearClipPlane = view == 4 ? 0.05f : 0.2f;
        await WaitReal(0.25f);
        return Result("GarageCarShot", true, new Json().Add("car", menu.carIds[i]).Add("name", menu.carNames[i]).Add("view", view));
    }

    public static async Task<string> MenuShow(int screen, int paintCursor = -1)
    {
        RequirePlay();
        var menu = await LoadMenu();
        menu.ShowScreen((MainMenu.Screen)screen);
        if (paintCursor >= 0) { menu.Navigate(0, 0); for (int i = menu.PaintCursor; i != paintCursor; i = menu.PaintCursor) menu.Navigate(0, 1); }
        await WaitReal(0.7f);
        return Result("MenuShow", true, new Json().Add("screen", menu.Current.ToString()).Add("selection", menu.Selection));
    }

    // ---------------- T13 / T14: juice ----------------
    // Puts the race into Running (nitro only works while racing) with the AI parked, then the player on the pad.
    static async Task<CarController> JuiceSetup(float startX)
    {
        var rm = Object.FindFirstObjectByType<RaceManager>();
        if (rm.State != RaceState.Running)
        {
            if (rm.State != RaceState.Ready) { rm.Restart(); await Task.Delay(300); await WaitGame(1.3f); rm = Object.FindFirstObjectByType<RaceManager>(); }
            rm.StartRace();
            while (rm.State == RaceState.Countdown) await Task.Delay(10);
        }
        foreach (var ai in Object.FindObjectsByType<AIDriver>(FindObjectsSortMode.None)) if (ai.GetComponent<CarController>() != rm.car) ai.enabled = false;
        var c = rm.car;
        await SettleOnPad(c, startX);
        return c;
    }

    static async Task<bool> ToSpeed(CarController c, float kmh)
    {
        float t0 = Time.time;
        while (c.SpeedKmh < kmh && Time.time - t0 < 20f) { Drive(c, 1f, HoldLaneSteer(c), false); await Task.Delay(1); }
        return c.SpeedKmh >= kmh;
    }

    static async Task<float> AccelOver(CarController c, float seconds, bool nitro)
    {
        var n = c.Nitro;
        float v0 = c.Speed, t0 = Time.time;
        while (Time.time - t0 < seconds) { Drive(c, 1f, HoldLaneSteer(c), false); n.externalNitro = nitro; await Task.Delay(2); }
        n.externalNitro = false;
        return (c.Speed - v0) / (Time.time - t0);
    }

    // T13 Nitro: 2 s at 150 km/h with vs without boost (>= 10 % more acceleration), tank drains 25 %/s, refills from a
    // drift, HUD bar == tank, a press below 10 % is denied.
    public static async Task<string> Nitro()
    {
        RequirePlay();
        var c = await JuiceSetup(PadX - 1980f);
        var n = c.Nitro; var hud = Object.FindFirstObjectByType<RaceHUD>();
        int denied = 0; void OnDenied() => denied++;
        n.Denied += OnDenied;
        float aOff, aOn, tankBefore, tankAfter, hudErrMax = 0f, refill0, refill1, maxBoostKmh;
        bool reached1, reached2;
        try
        {
            reached1 = await ToSpeed(c, 150f);
            aOff = await AccelOver(c, 2f, false);
            TestPad(c, PadX - 1980f); await WaitGame(0.5f, () => Drive(c, 0f, 0f, false));
            reached2 = await ToSpeed(c, 150f);
            n.SetTank(1f); tankBefore = n.Tank;
            float t0 = Time.time; maxBoostKmh = 0f;
            float v0 = c.Speed;
            while (Time.time - t0 < 2f)
            {
                Drive(c, 1f, HoldLaneSteer(c), false); n.externalNitro = true;
                if (Time.time - t0 > 0.1f) hudErrMax = Mathf.Max(hudErrMax, Mathf.Abs(hud.NitroBarFill - n.Tank));
                await Task.Delay(2);
            }
            aOn = (c.Speed - v0) / (Time.time - t0);
            n.externalNitro = false;
            tankAfter = n.Tank;
            // denied press below the minimum
            n.SetTank(0.05f); n.externalNitro = false; await WaitGame(0.1f, () => Drive(c, 1f, HoldLaneSteer(c), false));
            await WaitGame(0.2f, () => { Drive(c, 1f, HoldLaneSteer(c), false); n.externalNitro = true; });
            n.externalNitro = false;
            // drift refill: 100 km/h, handbrake + full lock for 1.5 s
            n.SetTank(0.2f);
            TestPad(c, PadX - 1500f); await WaitGame(0.5f, () => Drive(c, 0f, 0f, false));
            await AccelTo(c, 100f);
            refill0 = n.Tank;
            await WaitGame(1.5f, () => Drive(c, 0.6f, 1f, true));
            refill1 = n.Tank;
            await WaitGame(0.2f);
            hudErrMax = Mathf.Max(hudErrMax, Mathf.Abs(hud.NitroBarFill - n.Tank));
        }
        finally { n.Denied -= OnDenied; n.externalNitro = false; Drive(c, 0f, 0f, false); Release(c); }
        float gain = aOff > 0.01f ? aOn / aOff - 1f : 0f;
        float drain = tankBefore - tankAfter;
        bool pass = reached1 && reached2 && gain >= 0.10f && drain > 0.4f && drain < 0.6f && refill1 > refill0 + 0.02f && hudErrMax < 0.02f && denied >= 1;
        var m = new Json().Add("accelOff", aOff).Add("accelOn", aOn).Add("gain", gain).Add("tankBefore", tankBefore).Add("tankAfter2s", tankAfter)
            .Add("reached150a", reached1).Add("reached150b", reached2).Add("drain2s", drain).Add("driftRefillFrom", refill0).Add("driftRefillTo", refill1).Add("hudErrMax", hudErrMax).Add("denied", denied);
        return Result("Nitro", pass, m);
    }

    // T14 Skids: a handbrake turn on the pad lays > 50 quads; batches +<= 3 vs driving straight; the manager allocates
    // < 1 KB over 60 frames while skidding.
    public static async Task<string> Skids(int which = 0)
    {
        RequirePlay();
        var c = await JuiceSetup(PadX - 1500f);
        var mgr = SkidmarkManager.Instance; var fx = c.GetComponent<TyreFX>();
        var baseB = new List<int>(); var skidB = new List<int>();
        int q0, q1; long a0 = 0, a1 = 0; int maxWheels = 0; float maxSmoke = 0f;
        try
        {
            await AccelTo(c, 90f);
            int last = Time.frameCount;
            while (baseB.Count < 30) { Drive(c, 0.3f, HoldLaneSteer(c), false); await Task.Delay(1); if (Time.frameCount != last) { last = Time.frameCount; baseB.Add(UnityEditor.UnityStats.batches); } }
            q0 = mgr.QuadsAdded; baseB.Clear();
            var fxR = new List<Renderer> { mgr.GetComponent<MeshRenderer>() };
            fxR.AddRange(c.GetComponentsInChildren<ParticleSystemRenderer>());
            if (which == 1) fxR.RemoveRange(1, fxR.Count - 1); else if (which == 2) fxR.RemoveAt(0);
            int frames2 = 0;
            float t0 = Time.time; int frames = 0; bool measuring = false;
            while (Time.time - t0 < 2.5f)
            {
                Drive(c, 0.6f, 1f, true);
                await Task.Delay(1);
                if (Time.frameCount == last) continue;
                last = Time.frameCount;
                // FX renderers on/off in 8-frame blocks (first 2 frames of a block skipped): isolates the FX batches
                // from the camera swinging round during the turn.
                int blk = (frames2++ / 8) % 2, inBlk = (frames2 - 1) % 8;
                if (inBlk >= 2) (blk == 0 ? skidB : baseB).Add(UnityEditor.UnityStats.batches);
                foreach (var r in fxR) r.enabled = blk == 0;
                maxWheels = Mathf.Max(maxWheels, fx.SkiddingWheels); maxSmoke = Mathf.Max(maxSmoke, fx.SmokeRate);
                if (!measuring && Time.time - t0 > 0.3f) { measuring = true; a0 = mgr.AllocatedBytes; frames = 0; }
                if (measuring && ++frames == 60) a1 = mgr.AllocatedBytes;
            }
            if (a1 == 0) a1 = mgr.AllocatedBytes;
            foreach (var r in fxR) r.enabled = true;
            q1 = mgr.QuadsAdded;
        }
        finally { Drive(c, 0f, 0f, false); Release(c); }
        float bBase = (float)baseB.Average(); float bMax = (float)skidB.Average();
        int quads = q1 - q0; long alloc = a1 - a0;
        bool pass = quads > 50 && bMax - bBase <= 3f && alloc < 1024;
        var m = new Json().Add("quads", quads).Add("liveQuads", mgr.LiveQuads).Add("batchesBase", bBase).Add("batchesSkidMean", bMax)
            .Add("batchesDelta", bMax - bBase).Add("allocBytes60f", (int)alloc).Add("maxSkiddingWheels", maxWheels).Add("maxSmokeRate", maxSmoke);
        return Result("Skids", pass, m);
    }

    static bool WallAhead(CarController c, Vector3 from, Vector3 dir, out RaycastHit hit)
    {
        foreach (var h in Physics.RaycastAll(from, dir, 60f).OrderBy(h => h.distance))
        {
            if (h.collider.attachedRigidbody || Mathf.Abs(h.normal.y) > 0.6f) continue;
            hit = h; return true;
        }
        hit = default; return false;
    }

    // T13 Sparks: a forced 15 m/s barrier hit (on the track) emits sparks and fires the impulse within 6 frames.
    public static async Task<string> Sparks()
    {
        RequirePlay();
        var rm = Object.FindFirstObjectByType<RaceManager>();
        if (rm.State != RaceState.Running) { await JuiceSetup(PadX - 1500f); rm = Object.FindFirstObjectByType<RaceManager>(); }
        var c = rm.car; var fx = c.GetComponent<ImpactFX>(); var rb = c.GetComponent<Rigidbody>();
        var path = Object.FindFirstObjectByType<TrackPath>();
        float s = path.Wrap(path.Project(rm.checkpoints[0].transform.position) + 60f);
        Vector3 p = path.PointAt(s) + Vector3.up * 0.4f, right = path.RightAt(s);
        if (!WallAhead(c, p + Vector3.up * 0.3f, right, out var wall)) return Result("Sparks", false, new Json(), "no wall found");
        Vector3 start = wall.point - right * 4.0f; start.y = p.y;
        c.Teleport(start, Quaternion.LookRotation(right));
        await WaitGame(0.3f, () => Drive(c, 0f, 0f, false));
        int sparks0 = fx.SparksEmitted, f0 = Time.frameCount, impulse0 = fx.LastImpulseFrame;
        rb.linearVelocity = right * 15f;
        float t0 = Time.time; bool listened = false; int contactFrame = -1;
        while (Time.time - t0 < 1.5f)
        {
            Drive(c, 0f, 0f, false);
            await Task.Delay(1);
            if (contactFrame < 0 && fx.LastImpactFrame > f0) contactFrame = fx.LastImpactFrame;
            if (Unity.Cinemachine.CinemachineImpulseManager.Instance.GetImpulseAt(c.transform.position, false, -1, out var dp, out _) && dp.sqrMagnitude > 1e-6f) listened = true;
            if (contactFrame > 0 && listened && Time.frameCount - contactFrame > 6) break;
        }
        Release(c);
        int emitted = fx.SparksEmitted - sparks0;
        int lag = fx.LastImpulseFrame > impulse0 && contactFrame > 0 ? fx.LastImpulseFrame - contactFrame : -1;
        bool pass = contactFrame > 0 && emitted >= 15 && lag >= 0 && lag <= 6 && fx.LastImpulseAmplitude > 0.2f && listened;
        var m = new Json().Add("wallDist", wall.distance).Add("normalSpeed", fx.LastNormalSpeed).Add("sparks", emitted)
            .Add("impulseLagFrames", lag).Add("impulseAmp", fx.LastImpulseAmplitude).Add("listenerDisplaced", listened);
        return Result("Sparks", pass, m);
    }

    // Capture setups (leave the moment running; caller captures, then stops Play mode). kind 0 boost, 1 skids, 2 sparks.
    public static async Task<string> JuiceShot(int kind, float d = 80f)
    {
        RequirePlay();
        await RaceShot(d, 2f);
        var rm = Object.FindFirstObjectByType<RaceManager>(); var c = rm.car;
        foreach (var ai in c.GetComponents<AIDriver>()) Object.Destroy(ai);
        await WaitGame(0.05f);
        var path = Object.FindFirstObjectByType<TrackPath>();
        if (kind == 0)
        {
            c.Nitro.SetTank(1f);
            await WaitGame(0.9f, () => { Drive(c, 1f, 0f, false); c.Nitro.externalNitro = true; });
        }
        else if (kind == 1)
        {
            await WaitGame(1.6f, () => Drive(c, 0.7f, 1f, true));
            await WaitGame(0.8f, () => Drive(c, -1f, 0f, false));
        }
        else
        {
            float s = path.Project(c.transform.position);
            Vector3 right = path.RightAt(s);
            if (WallAhead(c, c.transform.position + Vector3.up * 0.7f, right, out var wall))
            {
                Vector3 start = wall.point - right * 1.6f; start.y = c.transform.position.y;
                c.Teleport(start, Quaternion.LookRotation(path.TangentAt(s)));
                c.GetComponent<Rigidbody>().linearVelocity = path.TangentAt(s) * 28f;
                await WaitGame(0.6f, () => Drive(c, 1f, 0.35f, false));
            }
        }
        Drive(c, kind == 1 ? -1f : 1f, kind == 2 ? 0.35f : 0f, false);
        return Result("JuiceShot", true, new Json().Add("kind", kind).Add("kmh", c.SpeedKmh).Add("tank", c.Nitro.Tank)
            .Add("quads", SkidmarkManager.Instance ? SkidmarkManager.Instance.QuadsAdded : -1).Add("sparks", c.GetComponent<ImpactFX>().SparksEmitted));
    }

    // B03 (A018–A023): Cape Town landmarks. In the CapeTown scene (Play or Edit): the massif is 4 sculpted meshes with the
    // Sunscar/BackdropRock shader, the tablecloth is one Sunscar/Tablecloth sheet, the sea uses Sunscar/Water, Chapman's is a
    // sculpted strip, and no backdrop / cliff renderer is a Unity primitive or a low-poly sphere/prism.
    public static string CtLandmarks()
    {
        var back = GameObject.Find("Backdrop (Table Mountain)");
        int massif = 0, minVerts = int.MaxValue, prims = 0; bool cloth = false, sea = false, cliff = false; string bad = "";
        if (back)
            foreach (var mr in back.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = mr.GetComponent<MeshFilter>().sharedMesh; string sh = mr.sharedMaterial ? mr.sharedMaterial.shader.name : "";
                if (sh == "Sunscar/BackdropRock") { massif++; minVerts = Mathf.Min(minVerts, mesh.vertexCount); }
                else if (sh == "Sunscar/Tablecloth") cloth = mesh.vertexCount > 4000;
                else { prims++; bad = mr.name; }
            }
        foreach (var n in new[] { "Atlantic North", "Atlantic West" })
        {
            var g = GameObject.Find(n); var mr = g ? g.GetComponent<MeshRenderer>() : null;
            sea = mr && mr.sharedMaterial && mr.sharedMaterial.shader.name == "Sunscar/Water" && mr.sharedMaterial.GetTexture("_NormalA");
            if (!sea) break;
        }
        var cr = GameObject.Find("Chapman's Cliff");
        if (cr)
        {
            var rf = cr.transform.Find("Rock Face"); var mf = rf ? rf.GetComponent<MeshFilter>() : null;
            cliff = mf && mf.sharedMesh && mf.sharedMesh.vertexCount > 5000 && cr.GetComponentsInChildren<MeshRenderer>().Length == 1;
        }
        bool pass = massif == 4 && minVerts > 3000 && cloth && sea && cliff && prims == 0;
        return Result("CtLandmarks", pass, new Json().Add("massifMeshes", massif).Add("minMassifVerts", minVerts == int.MaxValue ? 0 : minVerts).Add("tableclothSheet", cloth)
            .Add("seaWaterShader", sea).Add("cliffStrip", cliff).Add("otherBackdropRenderers", prims).Add("first", bad));
    }

    // B04a (VICFALLS_SPEC §3.2-3.5): the place. Lip at track level, sculpted cliffs, section curtain on the Falls shader,
    // river behind the lip on the water shader, gorge fog, see-through rim rail over the unchanged collider ribbon; the old
    // foam boxes, box walls and the hoop rainbow are gone; mist particle budget <= 300.
    // RW2-VF (A025/A028, VICFALLS_SPEC §7): the gorge walls are a skin of scan modules. Edit or Play mode, VictoriaFalls open.
    // Pass: >= 300 instances, each with a LODGroup of 2-3 levels on Sunscar/BasaltScan, no collider anywhere in the skin (the
    // cars never touch it; the driving colliders are unchanged), every module top below the rim ground (y <= 0.6; scree caps
    // and the island faces of the falls wall <= 2.0), the GorgeScanCuller is wired to all of them, and the backing core + rim cap use the same shader.
    public static string VfScanSkin()
    {
        var gorge = GameObject.Find("Gorges (Batoka basalt)"); var skin = GameObject.Find("Scan Skin (CC BY scans)");
        int inst = 0, badLod = 0, badShader = 0, colliders = 0, aboveRim = 0, lod0 = 0; float maxTop = float.MinValue; long trisLow = 0;
        var kinds = new Dictionary<string, int>();
        if (skin)
        {
            colliders = skin.GetComponentsInChildren<Collider>(true).Length;
            foreach (Transform t in skin.transform)
            {
                inst++; kinds[t.name] = (kinds.TryGetValue(t.name, out int kc) ? kc : 0) + 1;
                var lg = t.GetComponent<LODGroup>(); var lods = lg ? lg.GetLODs() : new LOD[0];
                if (lods.Length < 2 || lods.Length > 3) badLod++;
                if (lods.Length == 3) lod0++;
                float top = float.MinValue;
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r.sharedMaterial || r.sharedMaterial.shader.name != "Sunscar/BasaltScan") badShader++;
                    top = Mathf.Max(top, r.bounds.max.y);
                }
                if (lods.Length > 0 && lods[lods.Length - 1].renderers.Length > 0) trisLow += lods[lods.Length - 1].renderers[0].GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3;
                if (top > (t.name.Contains("scree") ? 2.0f : t.position.x > 700f ? 2.0f : 0.6f)) aboveRim++;   // falls wall: the island lips stand up to 1.6 m above the rim
                maxTop = Mathf.Max(maxTop, top);
            }
        }
        var cu = gorge ? gorge.GetComponent<GorgeScanCuller>() : null;
        bool culler = cu && cu.modules != null && cu.modules.Length == inst && cu.lodGroups != null && cu.lodGroups.Length == inst;
        string coreSh = ""; var rc = gorge ? gorge.transform.Find("Rim Cliffs") : null;
        if (rc) coreSh = rc.GetComponent<MeshRenderer>().sharedMaterial.shader.name;
        bool pass = inst >= 300 && badLod == 0 && badShader == 0 && colliders == 0 && aboveRim == 0 && culler && coreSh == "Sunscar/BasaltScan";
        var m = new Json().Add("instances", inst).Add("withLod0", lod0).Add("badLod", badLod).Add("badShader", badShader).Add("colliders", colliders)
            .Add("aboveRim", aboveRim).Add("maxTopY", maxTop).Add("culler", culler).Add("coreShader", coreSh).Add("allFarLodTris", (int)trisLow)
            .Add("kinds", string.Join(" ", kinds.Select(k => k.Key + ":" + k.Value)));
        return Result("VfScanSkin", pass, m);
    }

    public static string VfFalls()
    {
        var falls = GameObject.Find("Mosi-oa-Tunya (the falls)"); var gorge = GameObject.Find("Gorges (Batoka basalt)");
        float lipTop = float.MinValue, plumeTop = 0f; int layers = 0, fog = 0, maxParticles = 0, boxes = 0, plumeCards = 0, sprayBanks = 0; bool hoop = false, foamBox = false, bow = false;
        if (falls)
        {
            foreach (var mr in falls.GetComponentsInChildren<MeshRenderer>())
            {
                string sh = mr.sharedMaterial ? mr.sharedMaterial.shader.name : "";
                if (mr.name.StartsWith("Curtain") || mr.name == "Lip Roll-over") { if (sh == "Sunscar/Falls") layers++; lipTop = Mathf.Max(lipTop, mr.bounds.max.y); }
                if (mr.name.StartsWith("Gorge Fog") && sh == "Sunscar/Falls") fog++;
                if (mr.name == "Rainbow") hoop = true;
                // B04b: the smoke (noise cards that keep the silhouette), the spray banks in the chasm, one camera-centred 42 degree bow
                if (mr.name.StartsWith("Plume C") && sh == "Sunscar/Falls") { plumeCards++; plumeTop = Mathf.Max(plumeTop, mr.bounds.max.y); }
                if (mr.name.StartsWith("Spray Wall") && sh == "Sunscar/Falls") sprayBanks++;
                if (mr.name == "Vf Rainbow Bow") bow = sh == "Sunscar/Rainbow" && mr.GetComponent<VfRainbow>();
                if (mr.name == "Lip Foam" || mr.name == "Plunge Foam") foamBox = true;
            }
            foreach (var ps in falls.GetComponentsInChildren<ParticleSystem>()) maxParticles += ps.main.maxParticles;
        }
        int cliffVerts = 0; bool river = false, islands = false; float riverY = 99f;
        if (gorge)
            foreach (var mr in gorge.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = mr.GetComponent<MeshFilter>().sharedMesh;
                if (mesh && mesh.name == "Cube") boxes++;
                if (mr.name == "Rim Cliffs" || mr.name == "Falls Wall") cliffVerts += mesh.vertexCount;
                if (mr.name == "Zambezi (above the falls)") { river = mr.sharedMaterial && mr.sharedMaterial.shader.name == "Sunscar/Water" && mr.sharedMaterial.GetFloat("_ShoreMode") > 0.5f; riverY = mr.bounds.max.y; }
                if (mr.name == "Zambezi Islands (rock)") islands = mesh.vertexCount > 500;
            }
        int rails = 0, railColliders = 0, hiddenWalls = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (t.name.StartsWith("Rim Rail ") && !t.name.Contains("Kerb")) { rails++; if (t.GetComponent<Collider>()) railColliders++; }
            if (t.name.StartsWith("Wall L") && t.name.EndsWith("Rail") && t.GetComponent<MeshCollider>() && !t.GetComponent<MeshRenderer>().enabled) hiddenWalls++;
        }
        int bridgeRails = 0; bool legB = false;
        foreach (var t in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (t.name.StartsWith("Bridge Rail ") && !t.GetComponent<Collider>()) bridgeRails++;
            if (t.name == "Zambezi (Leg B)") legB = true;
        }
        var sky = RenderSettings.skybox ? RenderSettings.skybox.GetTexture("_MainTex") : null;
        bool clearSky = sky && sky.name.Contains("syferfontein");
        bool pass = falls && gorge && lipTop < 1f && lipTop > -6f && layers == 3 && fog == 5 && !hoop && !foamBox && boxes == 0 && cliffVerts > 20000 && river && riverY < 0f && islands
                    && maxParticles <= 300 && rails >= 3 && railColliders == 0 && hiddenWalls == rails && clearSky
                    && plumeCards >= 3 && plumeTop >= 380f && plumeTop <= 430f && sprayBanks == 2 && bow && bridgeRails == 2 && legB;
        return Result("VfFalls", pass, new Json().Add("lipTopY", lipTop).Add("curtainLayers", layers).Add("fogSheets", fog).Add("hoopRainbow", hoop).Add("foamBoxes", foamBox)
            .Add("boxWalls", boxes).Add("cliffVerts", cliffVerts).Add("riverWaterShader", river).Add("riverY", riverY).Add("islands", islands).Add("maxMistParticles", maxParticles)
            .Add("rimRails", rails).Add("railColliders", railColliders).Add("colliderWallsKept", hiddenWalls).Add("clearSkyHdri", clearSky)
            .Add("plumeCards", plumeCards).Add("plumeTopY", plumeTop).Add("sprayBanks", sprayBanks).Add("rainbowBow", bow).Add("bridgeRails", bridgeRails).Add("legB", legB));
    }

    // ---------------- TV-0 (TRACK_VIEWS_PLAN §3): named view shots + height-fog A/B ----------------
    static readonly Dictionary<string, string> TvScene = new Dictionary<string, string>
    { ["mbare"] = "MbareStreet", ["savanna"] = "SavannaCircuit", ["vicfalls"] = "VictoriaFalls", ["capetown"] = "CapeTown" };

    static List<(string id, float d)> TvShotList(string track)
    {
        var res = new List<(string, float)>();
        foreach (var line in System.IO.File.ReadAllLines("AgentScripts/tv_shots.tsv"))
        {
            if (line.StartsWith("#") || line.Trim() == "") continue;
            var c = line.Split('\t');
            if (c[0] == track) res.Add((c[1], float.Parse(c[2], CultureInfo.InvariantCulture)));
        }
        return res;
    }

    static async Task TvEnsureScene(string track)
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == TvScene[track]) return;
        GameSession.Mode = RaceMode.CircuitRace;
        UnityEngine.SceneManagement.SceneManager.LoadScene(TvScene[track]);
        await Task.Delay(300); await WaitGame(1f);
    }

    // Chase camera → 1920×1080 JPEG (real JPEG bytes, URP post on, HUD canvases are overlays so they are not in it).
    static string TvGrab(string file)
    {
        var cam = Camera.main;
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
        var prev = cam.targetTexture;
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
        var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        var act = RenderTexture.active; RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply(); RenderTexture.active = act;
        System.IO.Directory.CreateDirectory("Screenshots");
        System.IO.File.WriteAllBytes(file, tex.EncodeToJPG(90));
        Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
        return file;
    }

    // TvShots("mbare", "BASE") → Screenshots/TV_BASE_MB-1.jpg … for every shot of the track in AgentScripts/tv_shots.tsv
    // (written by TrackViews.WriteShots). Each shot: RaceShot(d, 2.5 s), HUD panel hidden, time frozen, then captured.
    public static async Task<string> TvShots(string track, string tag = "BASE")
    {
        RequirePlay();
        await TvEnsureScene(track);
        var files = new List<string>(); var kmh = new List<string>();
        foreach (var (id, d) in TvShotList(track))
        {
            Time.timeScale = 1f;
            await RaceShot(d, 2.5f);
            HudCanvases(false);
            Time.timeScale = 0f;
            await NextFrame(); await NextFrame();
            files.Add(TvGrab($"Screenshots/TV_{tag}_{id}.jpg"));
            var rm = Object.FindFirstObjectByType<RaceManager>(); kmh.Add($"{id}@{F(d)}m {F(rm.car.SpeedKmh)}kmh");
            Time.timeScale = 1f;
            HudCanvases(true);
        }
        return Result("TvShots", files.Count > 0, new Json().Add("track", track).Add("shots", files.Count).Add("detail", string.Join(" | ", kmh)));
    }

    // TV-MB regression captures: chase frames at arbitrary d with the TvShots recipe → Screenshots/TV_<tag>_<name>.jpg
    public static async Task<string> TvShotsAt(string tag, string names, string ds)
    {
        RequirePlay();
        var n = names.Split(','); var d = ds.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        var files = new List<string>();
        for (int i = 0; i < n.Length; i++)
        {
            Time.timeScale = 1f;
            await RaceShot(d[i], 2.5f);
            HudCanvases(false); Time.timeScale = 0f;
            await NextFrame(); await NextFrame();
            files.Add(TvGrab($"Screenshots/TV_{tag}_{n[i]}.jpg"));
            Time.timeScale = 1f; HudCanvases(true);
        }
        return Result("TvShotsAt", files.Count == n.Length, new Json().Add("files", string.Join(",", files)));
    }

    static List<UnityEngine.Rendering.Universal.ScriptableRendererFeature> FogFeatures()
    {
        var res = new List<UnityEngine.Rendering.Universal.ScriptableRendererFeature>();
        foreach (var p in new[] { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/PC_Medium_Renderer.asset", "Assets/Settings/PC_Low_Renderer.asset" })
        {
            var data = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>(p);
            if (data) res.AddRange(data.rendererFeatures.Where(f => f && f.name == "SunscarHeightFog"));
        }
        return res;
    }

    // TV-0 0.4 A/B: at shot d (frozen frame, HUD off), alternate {feature off, on + neutral, on + density} for `rounds`
    // rounds of `frames` frames; GPU ms from FrameTimingManager (Editor: includes Editor views, compare the deltas).
    public static async Task<string> FogAB(float d = 470f, float density = 0.002f, int frames = 120, int rounds = 3)
    {
        RequirePlay();
        await RaceShot(d, 2.5f);
        HudCanvases(false);
        Time.timeScale = 0f;
        var feats = FogFeatures();
        var was = feats.Select(f => f.isActive).ToList();
        var ta = Object.FindFirstObjectByType<TrackAtmosphere>();
        float d0 = ta ? ta.density : 0f;
        var gpu = new Dictionary<string, List<float>> { ["off"] = new List<float>(), ["neutral"] = new List<float>(), ["fog"] = new List<float>() };
        var dt = new Dictionary<string, List<float>> { ["off"] = new List<float>(), ["neutral"] = new List<float>(), ["fog"] = new List<float>() };
        var ft = new FrameTiming[1];
        try
        {
            for (int r = 0; r < rounds; r++)
                foreach (var mode in new[] { "off", "neutral", "fog" })
                {
                    for (int i = 0; i < feats.Count; i++) feats[i].SetActive(mode != "off" && was[i]);
                    if (ta) { ta.density = mode == "fog" ? density : 0f; ta.Push(); }
                    for (int w = 0; w < 20; w++) await NextFrame();
                    for (int i = 0; i < frames; i++)
                    {
                        await NextFrame();
                        FrameTimingManager.CaptureFrameTimings();
                        if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0) gpu[mode].Add((float)ft[0].gpuFrameTime);
                        dt[mode].Add(Time.unscaledDeltaTime * 1000f);
                    }
                }
        }
        finally
        {
            for (int i = 0; i < feats.Count; i++) feats[i].SetActive(was[i]);
            if (ta) { ta.density = d0; ta.Push(); }
            Time.timeScale = 1f; HudCanvases(true);
        }
        float Med(List<float> x) => Median(x);
        var m = new Json().Add("d", d).Add("density", density).Add("features", feats.Count).Add("activeBefore", string.Join(",", was))
            .Add("gpuOffMed", Med(gpu["off"])).Add("gpuNeutralMed", Med(gpu["neutral"])).Add("gpuFogMed", Med(gpu["fog"]))
            .Add("gpuOffMean", gpu["off"].Count > 0 ? gpu["off"].Average() : 0f).Add("gpuNeutralMean", gpu["neutral"].Count > 0 ? gpu["neutral"].Average() : 0f)
            .Add("gpuFogMean", gpu["fog"].Count > 0 ? gpu["fog"].Average() : 0f).Add("gpuSamples", gpu["off"].Count + gpu["neutral"].Count + gpu["fog"].Count)
            .Add("frameOffMed", Med(dt["off"])).Add("frameFogMed", Med(dt["fog"])).Add("gameViewPx", $"{Screen.width}x{Screen.height}")
            .Add("deltaFogMs", Med(gpu["fog"]) - Med(gpu["off"])).Add("deltaNeutralMs", Med(gpu["neutral"]) - Med(gpu["off"]));
        return Result("FogAB", feats.Count > 0, m);
    }
}
