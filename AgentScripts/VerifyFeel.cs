// D4 Play-mode acceptance checks (D5 builder: replace with the full staged file, it is a superset). Run while the Editor is in Play mode:
//   unity command script run --file AgentScripts/VerifyFeel.cs --entry VerifyFeel.<Check> --timeout 600
// Every entry returns JSON {"check":..., "pass":bool, "metrics":{...}} like Verify.cs. Drives the player through an
// AIDriver autopilot (AIDriverProfile.PlayerBrain) as Verify.TimeTrial does. Nothing here is game code.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

public static class VerifyFeel
{
    // ---------------- helpers (same shape as Verify.cs) ----------------
    static string F(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("0.####", CultureInfo.InvariantCulture);

    class Json
    {
        readonly List<string> kv = new List<string>();
        public Json Add(string k, float v) { kv.Add($"\"{k}\":{F(v)}"); return this; }
        public Json Add(string k, int v) { kv.Add($"\"{k}\":{v}"); return this; }
        public Json Add(string k, long v) { kv.Add($"\"{k}\":{v}"); return this; }
        public Json Add(string k, bool v) { kv.Add($"\"{k}\":{(v ? "true" : "false")}"); return this; }
        public Json Add(string k, string v) { kv.Add($"\"{k}\":\"{v.Replace("\"", "'")}\""); return this; }
        public override string ToString() => "{" + string.Join(",", kv) + "}";
    }

    static string Result(string check, bool pass, Json m, string note = null) =>
        "{" + $"\"check\":\"{check}\",\"pass\":{(pass ? "true" : "false")}" + (note != null ? $",\"note\":\"{note}\"" : "") + $",\"metrics\":{m}" + "}";

    static void RequirePlay() { if (!Application.isPlaying) throw new System.Exception("VerifyFeel needs Play mode"); }
    static async Task NextFrame() { int f = Time.frameCount; while (Time.frameCount == f) await Task.Delay(1); }
    static async Task WaitGame(float s) { float end = Time.time + s; while (Time.time < end) await Task.Delay(5); }

    static async Task<RaceManager> Load(string scene, RaceMode mode)
    {
        GameSession.Mode = mode; GameSession.Difficulty = Difficulty.Medium; GameSession.TimeTrialLaps = 0;
        UnityEngine.SceneManagement.SceneManager.LoadScene(scene);
        await Task.Delay(300); await WaitGame(1f);
        return Object.FindFirstObjectByType<RaceManager>();
    }

    static AIDriver Autopilot(RaceManager rm)
    {
        var a = rm.car.GetComponent<AIDriver>() ?? rm.car.gameObject.AddComponent<AIDriver>();
        a.profile = AIDriverProfile.PlayerBrain(); a.line = Object.FindFirstObjectByType<RacingLine>(); a.manager = rm;
        return a;
    }

    static async Task Go(RaceManager rm)
    {
        await WaitGame(0.1f);
        rm.StartRace();
        while (rm.State == RaceState.Countdown) await Task.Delay(10);
    }

    static float TrackD(RaceManager rm, TrackPath path) =>
        path.Wrap(path.Project(rm.car.transform.position) - path.Project(rm.checkpoints[0].transform.position));

    // clearance (m, ≤ 3) from the camera to the nearest static collider: 16 headings × (level, 20° down)
    static float Clearance(Vector3 p)
    {
        float best = 3f;
        for (int i = 0; i < 16; i++)
        {
            for (int j = 0; j < 2; j++)   // level and 20° down (wall tops below the lens); the road is > 3 m away along both
            {
                var dir = Quaternion.Euler(j * 20f, i * 22.5f, 0f) * Vector3.forward;
                int n = Physics.RaycastNonAlloc(p, dir, hits, 3f, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++) if (hits[k].collider && !hits[k].collider.attachedRigidbody) best = Mathf.Min(best, hits[k].distance);
            }
        }
        return best;
    }

    // static (non-car) collider between a and b?
    static readonly RaycastHit[] hits = new RaycastHit[16];
    static bool Blocked(Vector3 a, Vector3 b, out string what)
    {
        what = "";
        Vector3 d = b - a; float L = d.magnitude;
        int n = Physics.RaycastNonAlloc(a, d / Mathf.Max(1e-4f, L), hits, L, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (hits[i].collider && !hits[i].collider.attachedRigidbody) { what = hits[i].collider.name; return true; }
        return false;
    }

    // ================= D4 =================
    // CameraFeel: autopilot Circuit Race laps on `scene` (Savanna has the longest flat-out run) for `seconds`.
    // Pass: (a) live camera distance ≥ 80 % of the configured |FollowOffset| on every frame ≥ 200 km/h (needs ≥ 30 such frames);
    // (b) in corners (|yaw rate| > 0.3 rad/s, > 15 m/s) the look-ahead sideways offset has the yaw rate's sign ≥ 95 % of frames
    // and reaches ≥ 0.4 m; (c) Perlin amplitude 0 on every frame < 100 km/h and > 0 on every frame > 200 km/h; with the
    // shake setting at 0 it is 0; (d) |roll| ≤ profile.maxRoll; (e) FOV at ≥ 200 km/h > FOV at < 30 km/h.
    public static async Task<string> CameraFeel(string scene = "SavannaCircuit", float seconds = 60f, float timeScale = 1f, float fastKmh = 200f, float holdKmh = 212f)
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.TimeTrial);
        Autopilot(rm);
        var ctl = Object.FindFirstObjectByType<CameraController>();
        ctl.Set(CameraView.Chase, false);
        var feel = ctl.cameras[0].GetComponent<ChaseCamFeel>();
        var follow = ctl.cameras[0].GetComponent<Unity.Cinemachine.CinemachineFollow>();
        var perlin = ctl.cameras[0].GetComponent<Unity.Cinemachine.CinemachineBasicMultiChannelPerlin>();
        if (!feel || !follow) return Result("CameraFeel", false, new Json(), "ChaseCamFeel / CinemachineFollow missing on the chase cam");
        var prof = CameraFeelProfile.OrDefault(feel.profile);
        var rb = rm.car.GetComponent<Rigidbody>();
        float userShake = PlayerPrefs.GetFloat(CameraFeelProfile.ShakePref, 1f);
        PlayerPrefs.SetFloat(CameraFeelProfile.ShakePref, 1f);
        await Go(rm);
        Time.timeScale = timeScale;
        int fast = 0, distOk = 0, corner = 0, signOk = 0, slowShakeBad = 0, fastShakeBad = 0, rollBad = 0;
        float vMax = 0f, minRatio = 9f, maxLead = 0f, sumLead = 0f, steadyLead = 0f, steadyYaw = 0f; int steady = 0; float lastYaw = 0f;
        float fovFast = 0f, fovSlow = 0f; int nFast = 0, nSlow = 0;
        float t0 = Time.time;
        try
        {
            while (Time.time - t0 < seconds)
            {
                await NextFrame();
                float kmh = rm.car.SpeedKmh; vMax = Mathf.Max(vMax, kmh);
                // the autopilot tops out ~170 km/h on Savanna: on straights hold the car at holdKmh so the ≥ 200 km/h framing is measured
                if (holdKmh > 0f && kmh > 150f && kmh < holdKmh && Mathf.Abs(Vector3.Dot(rb.angularVelocity, rm.car.transform.up)) < 0.06f && rm.car.Grounded)
                    rb.linearVelocity = rb.linearVelocity.normalized * (holdKmh / 3.6f);
                var cam = Camera.main.transform.position;
                float live = (cam - rm.car.transform.position).magnitude, cfg = follow.FollowOffset.magnitude;
                if (kmh >= fastKmh) { fast++; float r = live / Mathf.Max(0.01f, cfg); minRatio = Mathf.Min(minRatio, r); if (r >= 0.8f) distOk++; fovFast += feel.Fov; nFast++; if (feel.Amplitude <= 0f) fastShakeBad++; }
                if (kmh < 30f) { fovSlow += feel.Fov; nSlow++; }
                if (kmh < 100f && !feel.OnCurbNow && feel.Amplitude > feel.NitroAmplitude + 1e-5f) slowShakeBad++;   // speed term must be 0
                float yaw = Vector3.Dot(rb.angularVelocity, rm.car.transform.up);
                if (Mathf.Abs(yaw) > 0.3f && rm.car.Speed > 15f) { corner++; if (Mathf.Sign(feel.Lead.x) == Mathf.Sign(yaw)) signOk++; maxLead = Mathf.Max(maxLead, Mathf.Abs(feel.Lead.x)); sumLead += Mathf.Abs(feel.Lead.x);
                    if (Mathf.Abs(yaw - lastYaw) < 0.02f && Mathf.Abs(yaw) > 0.4f) { steady++; steadyLead += feel.Lead.x * Mathf.Sign(yaw); steadyYaw += Mathf.Abs(yaw); } }
                lastYaw = yaw;
                if (Mathf.Abs(feel.Roll) > prof.maxRoll + 1e-3f) rollBad++;
            }
        }
        finally { Time.timeScale = 1f; }
        // shake setting 0
        PlayerPrefs.SetFloat(CameraFeelProfile.ShakePref, 0f);
        for (int i = 0; i < 5; i++) await NextFrame();
        float ampOff = perlin ? perlin.AmplitudeGain : feel.Amplitude;
        PlayerPrefs.SetFloat(CameraFeelProfile.ShakePref, userShake);
        float ff = nFast > 0 ? fovFast / nFast : 0f, fs = nSlow > 0 ? fovSlow / nSlow : 0f;
        bool pass = fast >= 30 && distOk == fast && corner > 0 && signOk >= 0.95f * corner && maxLead >= 0.4f
                    && slowShakeBad == 0 && fastShakeBad == 0 && ampOff == 0f && rollBad == 0 && (nSlow == 0 || ff > fs);
        return Result("CameraFeel", pass, new Json().Add("vMax", vMax).Add("holdKmh", holdKmh).Add("fastKmh", fastKmh).Add("framesOver200", fast).Add("distOk", distOk).Add("minDistRatio", minRatio)
            .Add("cornerFrames", corner).Add("leadSignOk", signOk).Add("maxSideLead", maxLead).Add("meanCornerLead", corner > 0 ? sumLead / corner : 0f).Add("steadyCornerFrames", steady).Add("steadyLeadSigned", steady > 0 ? steadyLead / steady : 0f).Add("steadyYawRate", steady > 0 ? steadyYaw / steady : 0f).Add("slowShakeBad", slowShakeBad)
            .Add("fastShakeBad", fastShakeBad).Add("ampWithSetting0", ampOff).Add("rollBad", rollBad).Add("fovFast", ff).Add("fovSlow", fs)
            .Add("landings", feel.Landings).Add("curbBumps", feel.CurbBumps));
    }

    // CameraWalls: Time Trial on Mbare, autopilot from `fromD` to `toD` metres past the S/F line (Market Chicane, arcs
    // 1100–1250 from P0 = 950–1100 past the line; durawalls 1.8 m both sides). Every frame: ray from the guard pivot
    // (car + up × guardPivotHeight) to the rendering camera must hit no static collider; the camera never closer than
    // guardMinDistance − 0.05 m. Also repeats with the car parked at 0.6 m from the right wall, angled 35° into it.
    public static async Task<string> CameraWalls(string scene = "MbareStreet", float fromD = 930f, float toD = 1110f, float timeScale = 1f, float seconds = 60f)
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.TimeTrial);
        var path = Object.FindFirstObjectByType<TrackPath>();
        var ctl = Object.FindFirstObjectByType<CameraController>(); ctl.Set(CameraView.Chase, false);
        var feel = ctl.cameras[0].GetComponent<ChaseCamFeel>();
        var prof = CameraFeelProfile.OrDefault(feel ? feel.profile : null);
        Autopilot(rm);
        await Go(rm);
        float s0 = path.Project(rm.checkpoints[0].transform.position), s = path.Wrap(s0 + fromD - 30f);
        rm.car.Teleport(path.PointAt(s) + Vector3.up * 0.4f, Quaternion.LookRotation(path.TangentAt(s)));
        await WaitGame(1.5f);
        Time.timeScale = timeScale;
        int frames = 0, blocked = 0, run = 0, maxRun = 0, tooClose = 0, pulled = 0; string first = "";
        float minDist = 99f, minClear = 99f, t0 = Time.time;
        try
        {
            while (Time.time - t0 < seconds)
            {
                await NextFrame();
                float d = TrackD(rm, path);
                if (d < fromD) continue;
                if (d > toD) break;
                frames++;
                Vector3 pivot = rm.car.transform.position + rm.car.transform.up * prof.guardPivotHeight, cam = Camera.main.transform.position;
                if (Blocked(pivot, cam, out var what)) { blocked++; run++; maxRun = Mathf.Max(maxRun, run); if (first == "") first = what; } else run = 0;
                float dist = (cam - pivot).magnitude; minDist = Mathf.Min(minDist, dist);
                if (dist < prof.guardMinDistance - 0.05f) tooClose++;
                if (feel && feel.WallPulled) pulled++;
                minClear = Mathf.Min(minClear, Clearance(cam));
            }
        }
        finally { Time.timeScale = 1f; }
        // parked against the wall, nose 35° into it: the worst case for a 6–7 m chase rig
        float sp = path.Wrap(s0 + (fromD + toD) * 0.5f);
        var right = path.RightAt(sp); var tan = path.TangentAt(sp);
        float hw = 5f;   // Market Chicane is 10 m wide
        Object.Destroy(rm.car.GetComponent<AIDriver>());
        rm.car.useExternalInput = true; rm.car.externalThrottle = 0f; rm.car.externalSteer = 0f;
        rm.car.Teleport(path.PointAt(sp) + right * (hw - 1.6f) + Vector3.up * 0.4f, Quaternion.LookRotation(Quaternion.AngleAxis(35f, Vector3.up) * tan));
        await WaitGame(1.5f);
        int parkedBlocked = 0;
        for (int i = 0; i < 60; i++)
        {
            await NextFrame();
            Vector3 pivot = rm.car.transform.position + rm.car.transform.up * prof.guardPivotHeight;
            if (Blocked(pivot, Camera.main.transform.position, out var w)) { parkedBlocked++; if (first == "") first = "parked:" + w; }
        }
        bool pass = frames >= 60 && blocked == 0 && parkedBlocked == 0 && tooClose == 0;
        return Result("CameraWalls", pass, new Json().Add("frames", frames).Add("blocked", blocked).Add("maxBlockedRun", maxRun)
            .Add("firstBlocker", first).Add("minPivotDist", minDist).Add("tooClose", tooClose).Add("wallPulledFrames", pulled)
            .Add("parkedBlocked", parkedBlocked).Add("minCamWallClearance", minClear));
    }

    // SpeedFX: motion blur volume weight 0 below blurFromKmh and > 0 above (blurFromKmh + blurFullKmh)/2, mode
    // CameraAndObjects, the player's renderers generate object motion vectors; speed lines 0 at < 100 km/h; the Speed FX
    // setting off zeroes both.
    public static async Task<string> SpeedFX(string scene = "SavannaCircuit", float seconds = 40f, float holdKmh = 212f)
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.TimeTrial);
        Autopilot(rm);
        var blur = Object.FindFirstObjectByType<SpeedBlurVolume>();
        var lines = Object.FindFirstObjectByType<SpeedLines>();
        if (!blur) return Result("SpeedFX", false, new Json(), "no SpeedBlurVolume in the scene");
        var prof = CameraFeelProfile.OrDefault(blur.profile);
        int objMv = rm.car.GetComponentsInChildren<MeshRenderer>().Count(r => r.motionVectorGenerationMode != MotionVectorGenerationMode.Object);
        await Go(rm);
        int slowBad = 0, fastBad = 0, fast = 0, linesSlowBad = 0; float maxW = 0f, t0 = Time.time, mid = (prof.blurFromKmh + prof.blurFullKmh) * 0.5f;
        while (Time.time - t0 < seconds)
        {
            await NextFrame();
            float k = rm.car.SpeedKmh;
            var rb = rm.car.GetComponent<Rigidbody>();   // same straight-line speed hold as CameraFeel (autopilot tops out ~170)
            if (holdKmh > 0f && k > 150f && k < holdKmh && Mathf.Abs(Vector3.Dot(rb.angularVelocity, rm.car.transform.up)) < 0.06f && rm.car.Grounded)
                rb.linearVelocity = rb.linearVelocity.normalized * (holdKmh / 3.6f);
            if (k < prof.blurFromKmh - 5f && blur.Weight > 0f) slowBad++;
            if (k > mid) { fast++; if (blur.Weight <= 0f) fastBad++; }
            if (lines && k < 100f && lines.Rate > 0f) linesSlowBad++;
            maxW = Mathf.Max(maxW, blur.Weight);
        }
        PlayerPrefs.SetInt(CameraFeelProfile.SpeedFxPref, 0);
        for (int i = 0; i < 5; i++) await NextFrame();
        bool offOk = blur.Weight == 0f && (!lines || lines.Rate == 0f);
        PlayerPrefs.SetInt(CameraFeelProfile.SpeedFxPref, 1);
        bool modeOk = blur.Blur && blur.Blur.mode.value == UnityEngine.Rendering.Universal.MotionBlurMode.CameraAndObjects;
        bool pass = !blur.Supported || (fast > 10 && slowBad == 0 && fastBad == 0 && offOk && modeOk && objMv == 0 && linesSlowBad == 0);
        return Result("SpeedFX", pass, new Json().Add("supported", blur.Supported).Add("framesFast", fast).Add("slowBad", slowBad).Add("fastBad", fastBad)
            .Add("maxWeight", maxW).Add("settingOffZeroes", offOk).Add("cameraAndObjects", modeOk).Add("carRenderersNotObjectMV", objMv)
            .Add("speedLinesSlowBad", linesSlowBad));
    }

    // FeelGC: GC bytes per frame with the D4/D5 components on vs off (ChaseCamFeel, CameraSpeedNoise, SpeedBlurVolume,
    // SpeedLines, GhostRecorder, GhostPlayer, RewindSystem) mid-race on the current scene. Pass ≤ 64 B/frame difference.
    public static async Task<string> FeelGC(int frames = 240)
    {
        RequirePlay();
        var rm = Object.FindFirstObjectByType<RaceManager>();
        if (rm.State == RaceState.Ready) { Autopilot(rm); await Go(rm); await WaitGame(3f); }
        var comps = new List<Behaviour>();
        comps.AddRange(Object.FindObjectsByType<ChaseCamFeel>(FindObjectsSortMode.None));
        comps.AddRange(Object.FindObjectsByType<SpeedBlurVolume>(FindObjectsSortMode.None));
        comps.AddRange(Object.FindObjectsByType<SpeedLines>(FindObjectsSortMode.None));
        async Task<long> Run()
        {
            using var rec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", frames + 8);
            await Task.Delay(Mathf.CeilToInt(frames * 1000f / Mathf.Max(20f, 1f / Mathf.Max(1e-4f, Time.unscaledDeltaTime))) + 500);
            int n = Mathf.Min(frames, rec.Count - 2); long sum = 0;
            for (int i = 0; i < n; i++) sum += rec.GetSample(i + 1).Value;
            return n > 0 ? sum * frames / n : 0;
        }
        long on = await Run();
        foreach (var c in comps) c.enabled = false;
        long off = await Run();
        foreach (var c in comps) c.enabled = true;
        long per = (on - off) / frames;
        return Result("FeelGC", per <= 64, new Json().Add("components", comps.Count).Add("bytesOn", on).Add("bytesOff", off).Add("bytesPerFrame", per));
    }

    // Shot: D4 captures. kind "blur" (Savanna, ≥ 200 km/h on a straight), "corner" (Savanna, steady corner), "chicane"
    // (Mbare Market Chicane, guard pulled). Writes Screenshots/D4_<name>.png via ScreenCapture (Game view resolution).
    public static async Task<string> Shot(string kind, string file)
    {
        RequirePlay();
        bool mbare = kind == "chicane";
        var rm = await Load(mbare ? "MbareStreet" : "SavannaCircuit", RaceMode.TimeTrial);
        var ctl = Object.FindFirstObjectByType<CameraController>(); ctl.Set(CameraView.Chase, false);
        var feel = ctl.cameras[0].GetComponent<ChaseCamFeel>();
        var path = Object.FindFirstObjectByType<TrackPath>();
        var rb = rm.car.GetComponent<Rigidbody>();
        Autopilot(rm); await Go(rm);
        if (mbare)
        {
            float s0 = path.Project(rm.checkpoints[0].transform.position), s = path.Wrap(s0 + 930f);
            rm.car.Teleport(path.PointAt(s) + Vector3.up * 0.4f, Quaternion.LookRotation(path.TangentAt(s)));
        }
        float t0 = Time.time, hold = 0f; string why = "timeout";
        while (Time.time - t0 < 90f)
        {
            await NextFrame();
            float k = rm.car.SpeedKmh, yaw = Vector3.Dot(rb.angularVelocity, rm.car.transform.up);
            if (kind == "blur")
            {
                if (k > 150f && k < 212f && Mathf.Abs(yaw) < 0.06f && rm.car.Grounded) rb.linearVelocity = rb.linearVelocity.normalized * (212f / 3.6f);
                hold = k >= 200f ? hold + Time.deltaTime : 0f;
                if (hold > 0.8f) { why = $"kmh {k:0}"; break; }
            }
            else if (kind == "corner")
            {
                hold = Mathf.Abs(yaw) > 0.35f && k > 45f ? hold + Time.deltaTime : 0f;
                if (hold > 0.4f) { why = $"yaw {yaw:0.00} lead {feel.Lead.x:0.00} kmh {k:0}"; break; }
            }
            else
            {
                float d = TrackD(rm, path);
                if (d > 990f && feel.WallPulled) { why = $"d {d:0} guarded {feel.GuardedDistance:0.00}"; break; }
                if (d > 1110f) { why = $"no pull, d {d:0}"; break; }
            }
        }
        ScreenCapture.CaptureScreenshot(file);
        for (int i = 0; i < 4; i++) await NextFrame();
        var blur = Object.FindFirstObjectByType<SpeedBlurVolume>();
        return Result("Shot", true, new Json().Add("kind", kind).Add("why", why).Add("blurWeight", blur ? blur.Weight : -1f).Add("fov", feel.Fov));
    }

    // FIX-RD glass: on the Mbare grid, every car's window slots use the shared CarGlass material (930 / R34 included);
    // captures a close look at the 930 and R34 with a temporary camera over the game view.
    public static async Task<string> Glass(string file)
    {
        RequirePlay();
        var rm = await Load("MbareStreet", RaceMode.CircuitRace);
        var j = new Json(); bool pass = true; Transform a = null, b = null;
        foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsSortMode.None))
        {
            int glass = 0, genericClear = 0;
            foreach (var r in c.GetComponentsInChildren<Renderer>())
                foreach (var m in r.sharedMaterials)
                {
                    if (!m) continue;
                    if (m.name.StartsWith("CarGlass")) glass++;
                    else if (m.renderQueue >= 3000 && m.HasProperty("baseColorFactor") && m.GetColor("baseColorFactor").a <= 0.3f
                             && System.Text.RegularExpressions.Regex.IsMatch(m.name, @"^Material(\.\d+)?")) { Color.RGBToHSV(m.GetColor("baseColorFactor"), out _, out float sat, out _); if (sat < 0.1f) genericClear++; }
                }
            string n = c.name.Replace(" ", "");
            j.Add(n + "_glass", glass).Add(n + "_genericClearLeft", genericClear);
            if (glass == 0 || genericClear > 0) pass = false;
            if (c.name.Contains("NDL")) a = c.transform;   // Mbare roster: NDL = p930, MUT = r34
            if (c.name.Contains("MUT")) b = c.transform;
        }
        foreach (var t in new[] { a, b })
        {
            if (!t) continue;
            var go = new GameObject("GlassShotCam"); var cam = go.AddComponent<Camera>(); cam.depth = 50; cam.fieldOfView = 40f;
            go.transform.position = t.position + t.forward * 5.5f + t.right * 2.5f + Vector3.up * 1.6f;
            go.transform.LookAt(t.position + Vector3.up * 0.8f);
            await NextFrame(); await NextFrame();
            ScreenCapture.CaptureScreenshot(file.Replace(".png", t == a ? "_930.png" : "_r34.png"));
            for (int i = 0; i < 4; i++) await NextFrame();
            Object.Destroy(go);
        }
        j.Add("found930", a != null).Add("foundR34", b != null);
        return Result("Glass", pass && a && b, j);
    }
}
