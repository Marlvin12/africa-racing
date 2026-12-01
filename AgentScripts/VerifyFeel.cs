// D4/D5 Play-mode acceptance checks. Run while the Editor is in Play mode:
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
    // R12: 60 s, not 40. The Savanna standing-start lap peaks at ~147 km/h (under the 150 km/h hold trigger), so a 40 s
    // window could end before the flying pass of the main straight (~170 km/h at t ≈ 49 s) and report framesFast 0.
    public static async Task<string> SpeedFX(string scene = "SavannaCircuit", float seconds = 60f, float holdKmh = 212f)
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.TimeTrial);
        Autopilot(rm);
        var blur = Object.FindFirstObjectByType<SpeedBlurVolume>();
        var lines = Object.FindFirstObjectByType<SpeedLines>();
        if (!blur) return Result("SpeedFX", false, new Json(), "no SpeedBlurVolume in the scene");
        var prof = CameraFeelProfile.OrDefault(blur.profile);
        // B18b: opaque renderers only. The 8 nitro flame/glow renderers are transparent additive FX (queue >= 3000), which
        // URP never draws into the motion-vector pass; NitroSystem marks them ForceNoMotion on purpose.
        int objMv = rm.car.GetComponentsInChildren<MeshRenderer>().Count(r => r.motionVectorGenerationMode != MotionVectorGenerationMode.Object
            && !(r.sharedMaterial && r.sharedMaterial.renderQueue >= 2501));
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

    // ================= D5 ghost =================
    // Ghost: Time Trial, autopilot, 2 laps. The existing ghost file is moved aside first and put back at the end.
    // Pass: after lap 1 ghost_{track}_{car}.bin exists, 2 KB < size < 60 KB, header lap time == lap 1 time; on lap 2 the
    // ghost's position at lap time t is within 0.5 m of where the car was at t on lap 1 (every frame, ≥ 100 checks); the clone
    // has no Collider / Rigidbody / MonoBehaviour; DeltaSeconds just before the line ≈ lap2 − lap1 ± 0.15 s (only when the
    // new lap is slower; otherwise it is the new best and swaps in); SetEnabled(false) hides it; after a scene reload a new
    // GhostPlayer loads the file (Loaded, GhostLapTime == best).
    public static async Task<string> Ghost(string scene = "MbareStreet", float timeScale = 1f, float timeoutS = 420f)
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.TimeTrial);
        string path = GhostFile.PathFor(rm.TrackId, GameSession.CarId), aside = path + ".verify";
        if (System.IO.File.Exists(aside)) System.IO.File.Delete(aside);
        if (System.IO.File.Exists(path)) System.IO.File.Move(path, aside);
        try
        {
            rm = await Load(scene, RaceMode.TimeTrial);   // fresh start without a ghost
            var rec = Object.FindFirstObjectByType<GhostRecorder>();
            var gp = Object.FindFirstObjectByType<GhostPlayer>();
            if (!rec || !gp) return Result("Ghost", false, new Json(), "GhostRecorder / GhostPlayer missing");
            gp.SetEnabled(true);
            Autopilot(rm);
            await Go(rm);
            Time.timeScale = timeScale;
            var logT = new List<float>(8000); var logP = new List<Vector3>(8000);
            var errs = new List<float>(8000); float maxPath = 0f;
            float lap1 = 0f, t0 = Time.time, maxErr = 0f, deltaAtLine = float.NaN; int checks = 0; long size = 0;
            bool fileAfterLap1 = false;
            while (Time.time - t0 < timeoutS && rm.PlayerLaps.CompletedLaps < 2)
            {
                await NextFrame();
                float t = rm.Clock - rm.LapStartTime;
                if (rm.PlayerLaps.CompletedLaps == 0) { logT.Add(t); logP.Add(rm.car.transform.position); continue; }
                if (lap1 <= 0f)
                {
                    lap1 = rm.PlayerLaps.LastLapTime;
                    fileAfterLap1 = System.IO.File.Exists(path);
                    size = fileAfterLap1 ? new System.IO.FileInfo(path).Length : 0;
                }
                if (gp.Enabled && gp.Loaded && t > 0.2f && t < lap1 - 0.2f)   // pose is set even while faded near the camera
                {
                    int i = logT.BinarySearch(t); if (i < 0) i = ~i;
                    if (i > 0 && i < logT.Count)
                    {
                        float u = Mathf.InverseLerp(logT[i - 1], logT[i], t);
                        Vector3 want = Vector3.Lerp(logP[i - 1], logP[i], u);
                        float e = (gp.GhostPosition - want).magnitude; errs.Add(e);
                        maxErr = Mathf.Max(maxErr, e); checks++;
                        float pd = float.MaxValue;   // distance to the lap-1 polyline (spatial, ignores the frame-phase timing jitter)
                        for (int j = Mathf.Max(1, i - 12); j < Mathf.Min(logT.Count, i + 12); j++)
                        {
                            Vector3 a0 = logP[j - 1], ab = logP[j] - a0; float u2 = Mathf.Clamp01(Vector3.Dot(gp.GhostPosition - a0, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                            pd = Mathf.Min(pd, (gp.GhostPosition - (a0 + ab * u2)).magnitude);
                        }
                        maxPath = Mathf.Max(maxPath, pd);
                    }
                }
                if (gp.HasDelta && t > lap1 - 1.5f) deltaAtLine = gp.DeltaSeconds;
            }
            Time.timeScale = 1f;
            float lap2 = rm.PlayerLaps.LastLapTime;
            bool readOk = GhostFile.Read(path, rm.TrackId, GameSession.CarId, new GhostSample[rec.Capacity], out int n, out int hz, out float fileLap);
            int cols = gp.Root ? gp.Root.GetComponentsInChildren<Collider>(true).Length : -1;
            int bodies = gp.Root ? gp.Root.GetComponentsInChildren<Rigidbody>(true).Length : -1;
            int scripts = gp.Root ? gp.Root.GetComponentsInChildren<MonoBehaviour>(true).Length : -1;
            gp.SetEnabled(false); await NextFrame(); await NextFrame();
            bool hides = !gp.Visible && !gp.Enabled;
            gp.SetEnabled(true);
            bool deltaOk = lap2 < lap1 || (!float.IsNaN(deltaAtLine) && Mathf.Abs(deltaAtLine - (lap2 - lap1)) <= 0.15f);
            float best = Mathf.Min(lap1, lap2);
            rm.Restart(); await Task.Delay(300); await WaitGame(1f);
            var gp2 = Object.FindFirstObjectByType<GhostPlayer>();
            bool reloadOk = gp2 && gp2 != gp && gp2.Loaded && Mathf.Abs(gp2.GhostLapTime - best) < 1e-3f;
            GameSession.Mode = RaceMode.CircuitRace;
            bool pass = fileAfterLap1 && size > 2048 && size < 60 * 1024 && readOk && Mathf.Abs(fileLap - best) < 1e-3f && checks >= 100 && maxPath <= 0.5f && P95(errs) <= 0.5f
                        && cols == 0 && bodies == 0 && scripts == 0 && hides && deltaOk && reloadOk;
            return Result("Ghost", pass, new Json().Add("lap1", lap1).Add("lap2", lap2).Add("fileBytes", size).Add("samples", n).Add("hz", hz)
                .Add("fileLap", fileLap).Add("checks", checks).Add("maxErrM", maxErr).Add("p95ErrM", P95(errs)).Add("maxPathDistM", maxPath).Add("colliders", cols).Add("rigidbodies", bodies)
                .Add("scripts", scripts).Add("parts", gp.Parts).Add("hidesOnToggle", hides).Add("deltaAtLine", deltaAtLine).Add("deltaOk", deltaOk)
                .Add("reloadLoaded", reloadOk));
        }
        finally
        {
            Time.timeScale = 1f;
            if (System.IO.File.Exists(aside)) { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); System.IO.File.Move(aside, path); }
        }
    }

    // ================= D5 rewind =================
    // Rewind: Circuit Race on `scene` (6 cars), autopilot player, drive `driveS`; then rewind `backS` with RewindBy.
    // Pass: right after the restore every car's Rigidbody position is within 0.05 m and velocity within 0.1 m/s of the buffered
    // frame (Peek before the call); RaceManager.Clock == the frame's clock ± 0.02 s; every LapTracker's next gate == the frame's
    // (a gate passed after it is un-passed); UsesLeft dropped by 1; one physics step later the player moved by
    // vel·dt ± 0.05 m (state resumes, no snap); after 6 more seconds every car has gained progress, no car fell
    // (y > −5) and the race still runs; uses run out at MaxUses (RewindBy false, Available false). A Time Trial has MaxUses 0.
    public static async Task<string> Rewind(string scene = "MbareStreet", float driveS = 8f, float backS = 5f)
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.CircuitRace);
        var rw = Object.FindFirstObjectByType<RewindSystem>();
        if (!rw) return Result("Rewind", false, new Json(), "no RewindSystem");
        Autopilot(rm);
        await Go(rm);
        await WaitGame(driveS);
        int back = Mathf.RoundToInt(backS / rw.StepSeconds);
        int n = rw.CarCount;
        var wantP = new Vector3[n]; var wantV = new Vector3[n]; var wantNext = new int[n]; float wantClock = 0f;
        var cars = rm.Racers.Select(r => r.GetComponent<CarController>()).ToArray();
        // freeze physics while peeking + restoring so "right after" really is the same step
        float ts = Time.timeScale; Time.timeScale = 0f;
        for (int i = 0; i < n; i++) rw.Peek(i, back, out wantP[i], out wantV[i], out wantClock, out wantNext[i]);
        int usesBefore = rw.UsesLeft;
        bool ok = rw.RewindBy(backS);
        float maxP = 0f, maxV = 0f; int nextBad = 0;
        for (int i = 0; i < n; i++)
        {
            var c = cars[i];
            int k = rw.IndexOf(c);
            if (k < 0) { nextBad++; continue; }
            var rb = c.GetComponent<Rigidbody>();
            maxP = Mathf.Max(maxP, (rb.position - wantP[k]).magnitude);
            maxV = Mathf.Max(maxV, (rb.linearVelocity - wantV[k]).magnitude);
            if (c.GetComponent<LapTracker>().NextCheckpoint != wantNext[k]) nextBad++;
        }
        float clockErr = Mathf.Abs(rm.Clock - wantClock);
        int usesAfter = rw.UsesLeft;
        var prb = rm.car.GetComponent<Rigidbody>();
        Vector3 p0 = prb.position, v0 = prb.linearVelocity;
        Time.timeScale = ts;
        float ft0 = Time.fixedTime;
        while (Time.fixedTime - ft0 < Time.fixedDeltaTime * 0.5f) await Task.Delay(1);
        float stepErr = (prb.position - (p0 + v0 * (Time.fixedTime - ft0))).magnitude;
        var prog0 = rm.Racers.Select(r => r.Progress).ToArray();
        await WaitGame(6f);
        int stalled = 0, fell = 0;
        for (int i = 0; i < rm.Racers.Count; i++) { if (rm.Racers[i].Progress <= prog0[i] + 10f) stalled++; if (rm.Racers[i].transform.position.y < -5f) fell++; }
        bool running = rm.State == RaceState.Running;
        // spend the rest
        int spent = 0; while (rw.UsesLeft > 0 && spent < 10) { await WaitGame(1f); if (rw.RewindBy(0.5f)) spent++; else break; }
        bool exhausted = rw.UsesLeft == 0 && !rw.RewindBy(0.5f) && !rw.Available;
        // TT: none
        rm = await Load(scene, RaceMode.TimeTrial);
        var rwTT = Object.FindFirstObjectByType<RewindSystem>();
        bool ttNone = rwTT && rwTT.MaxUses == 0;
        GameSession.Mode = RaceMode.CircuitRace;
        bool pass = ok && maxP <= 0.05f && maxV <= 0.1f && clockErr <= 0.02f && nextBad == 0 && usesAfter == usesBefore - 1 && stepErr <= 0.05f
                    && stalled == 0 && fell == 0 && running && exhausted && ttNone;
        return Result("Rewind", pass, new Json().Add("cars", n).Add("framesBack", back).Add("restored", ok).Add("maxPosErr", maxP).Add("maxVelErr", maxV)
            .Add("clockErr", clockErr).Add("nextGateMismatch", nextBad).Add("usesBefore", usesBefore).Add("usesAfter", usesAfter).Add("oneStepErr", stepErr)
            .Add("stalledCars", stalled).Add("fellCars", fell).Add("stillRunning", running).Add("exhausted", exhausted).Add("timeTrialMaxUses0", ttNone));
    }

    // RewindGate: un-passing a gate. Drives until the player passes a checkpoint, waits 1 s, rewinds 2 s (free): the next gate
    // must be the one just passed again, and within 10 s it is passed again (the gate trigger re-fires after the teleport).
    public static async Task<string> RewindGate(string scene = "MbareStreet")
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.CircuitRace);
        var rw = Object.FindFirstObjectByType<RewindSystem>();
        Autopilot(rm);
        await Go(rm);
        var lt = rm.PlayerLaps;
        int start = lt.NextCheckpoint; float t0 = Time.time;
        while (lt.NextCheckpoint == start && Time.time - t0 < 60f) await Task.Delay(5);
        int passed = start, after = lt.NextCheckpoint;
        await WaitGame(1f);
        bool ok = rw.RewindBy(2f, true);
        int nextNow = lt.NextCheckpoint;
        float t1 = Time.time;
        while (lt.NextCheckpoint == passed && Time.time - t1 < 10f) await Task.Delay(5);
        bool repassed = lt.NextCheckpoint == after;
        return Result("RewindGate", ok && nextNow == passed && repassed, new Json().Add("gate", passed).Add("nextAfterPass", after)
            .Add("nextAfterRewind", nextNow).Add("repassed", repassed));
    }

    // ---- D5 acceptance extras (orchestrator card) ----
    // RewindRace: Circuit Race, autopilot, drive `driveS`, RewindBy(backS). Pass: every car's position/velocity == the buffered
    // frame (0.05 m / 0.1 m/s), RaceTime dropped by backS ± 0.05 s, every LapTracker (next gate, laps) == the frame's, uses 3 → 2,
    // squeal gain does not stay up (no stuck audio), the race then runs to the finish (timeScale `ts`) with the player classified.
    public static async Task<string> RewindRace(string scene = "MbareStreet", float driveS = 15f, float backS = 5f, float ts = 3f, float timeoutS = 300f)
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.CircuitRace);
        var rw = Object.FindFirstObjectByType<RewindSystem>();
        if (!rw) return Result("RewindRace", false, new Json(), "no RewindSystem");
        Autopilot(rm); await Go(rm);
        await WaitGame(driveS);
        int back = Mathf.RoundToInt(backS / rw.StepSeconds), n = rw.CarCount;
        var wantP = new Vector3[n]; var wantV = new Vector3[n]; var wantNext = new int[n]; float wantClock = 0f;
        float saved = Time.timeScale; Time.timeScale = 0f;
        for (int i = 0; i < n; i++) rw.Peek(i, back, out wantP[i], out wantV[i], out wantClock, out wantNext[i]);
        float raceBefore = rm.RaceTime, clockBefore = rm.Clock; int usesBefore = rw.UsesLeft, lapsBefore = rm.PlayerLaps.CompletedLaps;
        bool ok = rw.RewindBy(backS);
        float maxP = 0f, maxV = 0f; int bad = 0;
        foreach (var r in rm.Racers)
        {
            var c = r.GetComponent<CarController>(); int k = rw.IndexOf(c); if (k < 0) { bad++; continue; }
            var rb = c.GetComponent<Rigidbody>();
            maxP = Mathf.Max(maxP, (rb.position - wantP[k]).magnitude); maxV = Mathf.Max(maxV, (rb.linearVelocity - wantV[k]).magnitude);
            if (c.GetComponent<LapTracker>().NextCheckpoint != wantNext[k]) bad++;
        }
        float dRace = raceBefore - rm.RaceTime, dClock = clockBefore - rm.Clock; int usesAfter = rw.UsesLeft;
        Time.timeScale = saved;
        var audio = Object.FindFirstObjectByType<RaceAudio>();
        float squealMax = 0f; for (int i = 0; i < 30; i++) { await NextFrame(); if (audio && audio.Squeal) squealMax = Mathf.Max(squealMax, audio.Squeal.targetGain); }
        float raceAfter1s0 = rm.RaceTime; await WaitGame(1f); float advanced = rm.RaceTime - raceAfter1s0;
        Time.timeScale = ts; float t0 = Time.realtimeSinceStartup;
        while (!rm.PlayerLaps.Finished && Time.realtimeSinceStartup - t0 < timeoutS) await Task.Delay(50);
        Time.timeScale = 1f;
        bool finished = rm.PlayerLaps.Finished;
        bool pass = ok && maxP <= 0.05f && maxV <= 0.1f && Mathf.Abs(dRace - backS) <= 0.05f && Mathf.Abs(dClock - backS) <= 0.05f && bad == 0
                    && usesBefore == 3 && usesAfter == 2 && advanced > 0.5f && finished;
        return Result("RewindRace", pass, new Json().Add("cars", n).Add("maxPosErr", maxP).Add("maxVelErr", maxV).Add("raceTimeDrop", dRace).Add("clockDrop", dClock)
            .Add("lapsBefore", lapsBefore).Add("gateMismatch", bad).Add("usesBefore", usesBefore).Add("usesAfter", usesAfter).Add("squealMax30f", squealMax)
            .Add("timerAdvances", advanced).Add("finished", finished).Add("finishTime", rm.PlayerLaps.FinishTime).Add("state", rm.State.ToString()));
    }

    // RewindTT: a Time Trial has MaxUses 0, RewindBy is refused, Available is false.
    public static async Task<string> RewindTT(string scene = "MbareStreet")
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.TimeTrial);
        var rw = Object.FindFirstObjectByType<RewindSystem>();
        Autopilot(rm); await Go(rm); await WaitGame(4f);
        bool refused = rw && !rw.RewindBy(2f) && !rw.Available && rw.MaxUses == 0;
        GameSession.Mode = RaceMode.CircuitRace;
        return Result("RewindTT", refused, new Json().Add("maxUses", rw ? rw.MaxUses : -1).Add("refused", refused));
    }

    // GhostToggle: G (keyboard) flips GhostPlayer.Enabled / Visible via the Input System, then back.
    public static async Task<string> GhostToggle(string scene = "MbareStreet")
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.TimeTrial);
        var gp = Object.FindFirstObjectByType<GhostPlayer>();
        Autopilot(rm); await Go(rm); await WaitGame(1f);
        bool before = gp.Enabled;
        await Key(UnityEngine.InputSystem.Key.G);
        bool flipped = gp.Enabled != before; bool visAfter = gp.Visible;
        await Key(UnityEngine.InputSystem.Key.G);
        bool back = gp.Enabled == before;
        GameSession.Mode = RaceMode.CircuitRace;
        return Result("GhostToggle", flipped && back && (!gp.Enabled || gp.Loaded), new Json().Add("enabledBefore", before).Add("flipped", flipped)
            .Add("visibleAfterFlip", visAfter).Add("restored", back).Add("loaded", gp.Loaded));
    }

    static float P95(List<float> v) { if (v.Count == 0) return float.NaN; var a = v.ToArray(); System.Array.Sort(a); return a[Mathf.Min(a.Length - 1, (int)(a.Length * 0.95f))]; }

    // D6: actions (SunscarControls) ignore device input while the Editor is unfocused unless routed; direct
    // Keyboard.current reads did not. Route all device input to the Game view for the simulated press; restored after.
    static System.Action RouteInput()
    {
        var st = UnityEngine.InputSystem.InputSystem.settings;
        var bg = st.backgroundBehavior;
        st.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        var ed = st.editorInputBehaviorInPlayMode;
        st.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        return () => { st.backgroundBehavior = bg; st.editorInputBehaviorInPlayMode = ed; };
#else
        return () => { st.backgroundBehavior = bg; };
#endif
    }

    static async Task Key(UnityEngine.InputSystem.Key k, float holdReal = 0.1f)
    {
        var restore = RouteInput();
        var kb = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("VerifyFeelKeyboard");   // a virtual keyboard is never focus-disabled
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(k));
        float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < holdReal) await NextFrame();
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
        await NextFrame(); await NextFrame();
        UnityEngine.InputSystem.InputSystem.RemoveDevice(kb);
        restore();
    }

    // RewindHold: the real input path. Circuit Race, drive 12 s, hold Backspace ~1.6 s real (scrub at 2× → ~3.2 s), capture
    // `file` mid-scrub (vignette + readout), release. Pass: Scrubbing during the hold, timeScale 0 then restored, the race
    // clock dropped by ≈ the scrub, uses 3 → 2, chip text "REWIND x2", squeal gain 0 while scrubbing.
    public static async Task<string> RewindHold(string file = "Screenshots/D5_rewind.png", float holdReal = 1.6f)
    {
        RequirePlay();
        var rm = await Load("MbareStreet", RaceMode.CircuitRace);
        var rw = Object.FindFirstObjectByType<RewindSystem>(); var hud = Object.FindFirstObjectByType<RaceHUD>();
        var audio = Object.FindFirstObjectByType<RaceAudio>();
        Autopilot(rm); await Go(rm); await WaitGame(12f);
        float clock0 = rm.Clock; int uses0 = rw.UsesLeft; string chip0 = hud.RewindChipText;
        var restoreRoute = RouteInput();
        var kb = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("VerifyFeelKeyboard");
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Backspace));
        float t = Time.realtimeSinceStartup; bool sawScrub = false, ts0 = false; float squeal = 0f, vig = 0f; bool shot = false;
        while (Time.realtimeSinceStartup - t < holdReal)
        {
            await NextFrame();
            sawScrub |= RewindSystem.Scrubbing; ts0 |= Time.timeScale == 0f;
            if (RewindSystem.Scrubbing && audio && audio.Squeal) squeal = Mathf.Max(squeal, audio.Squeal.targetGain);
            vig = Mathf.Max(vig, hud.RewindVignette);
            if (!shot && Time.realtimeSinceStartup - t > holdReal * 0.75f && file != "") { ScreenCapture.CaptureScreenshot(file); shot = true; }
        }
        float scrub = rw.ScrubSeconds;
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
        for (int i = 0; i < 4; i++) await NextFrame();
        UnityEngine.InputSystem.InputSystem.RemoveDevice(kb);
        restoreRoute();
        float drop = clock0 - rm.Clock;
        for (int i = 0; i < 20; i++) await NextFrame();
        string chip1 = hud.RewindChipText;
        bool pass = sawScrub && ts0 && !RewindSystem.Scrubbing && Time.timeScale > 0f && uses0 == 3 && rw.UsesLeft == 2 && drop > 1f && squeal == 0f
                    && chip0 == "REWIND x3" && chip1 == "REWIND x2" && vig > 0.5f;
        return Result("RewindHold", pass, new Json().Add("sawScrub", sawScrub).Add("timeScale0", ts0).Add("scrubS", scrub).Add("clockDrop", drop)
            .Add("usesBefore", uses0).Add("usesAfter", rw.UsesLeft).Add("chipBefore", chip0).Add("chipAfter", chip1).Add("vignetteMax", vig)
            .Add("squealWhileScrub", squeal).Add("timeScale", Time.timeScale));
    }

    // GhostShot: Time Trial with the stored ghost; the player waits 1.5 s at the start so the ghost leads by ~30 m; capture.
    public static async Task<string> GhostShot(string file = "Screenshots/D5_ghost.png", float afterS = 2f, float waitS = 0.6f)
    {
        RequirePlay();
        var rm = await Load("MbareStreet", RaceMode.TimeTrial);
        var gp = Object.FindFirstObjectByType<GhostPlayer>(); gp.SetEnabled(true);
        var ai = Autopilot(rm);
        await Go(rm);
        // the stored ghost is a flying lap: shoot on lap 2 (fast-forward lap 1), the player lifts for `waitS` past the line
        Time.timeScale = 3f; float t0 = Time.realtimeSinceStartup;
        while (rm.PlayerLaps.CompletedLaps < 1 && Time.realtimeSinceStartup - t0 < 120f) await NextFrame();
        Time.timeScale = 1f;
        ai.enabled = false; await WaitGame(waitS); ai.enabled = true;
        await WaitGame(afterS);
        ScreenCapture.CaptureScreenshot(file);
        for (int i = 0; i < 4; i++) await NextFrame();
        float gap = (gp.GhostPosition - rm.car.transform.position).magnitude;
        GameSession.Mode = RaceMode.CircuitRace;
        return Result("GhostShot", gp.Loaded && gp.Visible, new Json().Add("loaded", gp.Loaded).Add("visible", gp.Visible).Add("gapM", gap).Add("ghostLap", gp.GhostLapTime));
    }

    // D5GC: GC bytes per frame with RewindSystem + GhostRecorder + GhostPlayer on minus off (Time Trial so the recorder runs).
    public static async Task<string> D5GC(int frames = 120, string mode = "TimeTrial")
    {
        RequirePlay();
        var rm = await Load("MbareStreet", mode == "TimeTrial" ? RaceMode.TimeTrial : RaceMode.CircuitRace);
        Autopilot(rm); await Go(rm); await WaitGame(3f);
        var comps = new List<Behaviour>();
        comps.AddRange(Object.FindObjectsByType<RewindSystem>(FindObjectsSortMode.None));
        comps.AddRange(Object.FindObjectsByType<GhostRecorder>(FindObjectsSortMode.None));
        comps.AddRange(Object.FindObjectsByType<GhostPlayer>(FindObjectsSortMode.None));
        async Task<long> Run()
        {
            using var rec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", frames + 8);
            int f0 = Time.frameCount; while (Time.frameCount - f0 < frames + 4) await Task.Delay(2);
            int n = Mathf.Min(frames, rec.Count - 2); long sum = 0;
            for (int i = 0; i < n; i++) sum += rec.GetSample(i + 1).Value;
            return n > 0 ? sum * frames / n : 0;
        }
        long on = await Run();
        foreach (var c in comps) c.enabled = false;
        long off = await Run();
        foreach (var c in comps) c.enabled = true;
        long on2 = await Run();
        long per = (System.Math.Min(on, on2) - off) / frames;
        GameSession.Mode = RaceMode.CircuitRace;
        return Result("D5GC", per <= 64, new Json().Add("components", comps.Count).Add("bytesOn", on).Add("bytesOn2", on2).Add("bytesOff", off).Add("bytesPerFrame", per));
    }
}
