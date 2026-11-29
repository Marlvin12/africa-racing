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

    static void RequirePlay() { if (!Application.isPlaying) throw new System.Exception("Verify needs Play mode"); }

    static CarController Player()
    {
        var loop = Object.FindFirstObjectByType<RaceLoop>();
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
    public static async Task<string> Brake100()
    {
        RequirePlay();
        var c = Player();
        var rb = c.GetComponent<Rigidbody>();
        TestPad(c);
        await WaitGame(0.5f);
        bool reached = await AccelTo(c, 100f);
        Vector3 p0 = c.transform.position; float h0 = c.transform.eulerAngles.y; float v0 = c.SpeedKmh;
        float t0 = Time.time; int absTicks = 0, ticks = 0; float lockTime = 0f, last = Time.time;
        float minSlip = 0f;
        while (c.SpeedKmh > 0.5f && Time.time - t0 < 10f)
        {
            Drive(c, -1f, 0f, false);
            ticks++; if (c.AbsActive) absTicks++;
            float worst = 0f;
            foreach (var w in c.wheels) if (w.GetGroundHit(out var h)) worst = Mathf.Min(worst, h.forwardSlip);
            minSlip = Mathf.Min(minSlip, worst);
            if (worst < -0.5f) lockTime += Time.time - last;
            last = Time.time;
            if (Vector3.Dot(rb.linearVelocity, c.transform.forward) < 0.3f) break;
            await Task.Delay(2);
        }
        float dist = Vector3.Distance(new Vector3(p0.x, 0, p0.z), new Vector3(c.transform.position.x, 0, c.transform.position.z));
        float dHead = Mathf.Abs(Mathf.DeltaAngle(h0, c.transform.eulerAngles.y));
        float stopTime = Time.time - t0;
        Drive(c, 0f, 0f, false); Release(c);
        // Correct to exactly 100 km/h: d scales with v^2
        float d100 = dist * Mathf.Pow(100f / Mathf.Max(1f, v0), 2f);
        bool pass = reached && d100 >= 30f && d100 <= 38f && dHead < 2f && lockTime < 0.2f;
        var m = new Json().Add("v0", v0).Add("distance", dist).Add("distanceAt100", d100).Add("stopTime", stopTime)
            .Add("headingDeltaDeg", dHead).Add("absActiveFrac", ticks > 0 ? (float)absTicks / ticks : 0f)
            .Add("minForwardSlip", minSlip).Add("lockTimeBelowMinus05", lockTime);
        return Result("Brake100", pass, m);
    }

    // ---------------- ScriptedLap ----------------
    // Starts the race and drives the player round the centreline with pure pursuit at 20 m/s until lap 1
    // completes. Also samples the AI at 40 s of racing: every AI > 300 m along the line, none flipped.
    public static async Task<string> ScriptedLap()
    {
        RequirePlay();
        // Always start from a freshly loaded scene (earlier checks may have moved the car to the test pad).
        Object.FindFirstObjectByType<RaceLoop>().Restart();
        await Task.Delay(300);
        await WaitGame(1f);
        var loop = Object.FindFirstObjectByType<RaceLoop>();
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
                float maxSteer = Mathf.Lerp(c.maxSteerLow, c.maxSteerHigh, c.Speed01);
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
}
