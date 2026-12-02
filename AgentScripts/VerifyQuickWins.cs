// D7 Play-mode acceptance checks (staged; copy next to Verify.cs on integration). Run while the Editor is in Play mode:
//   unity command script run --file AgentScripts/VerifyQuickWins.cs --entry VerifyQuickWins.<Check> --timeout 600
// Every entry returns JSON {"check":..., "pass":bool, "metrics":{...}} like Verify.cs / VerifyFeel.cs.
// Entries that touch saved records back up PlayerPrefs "sunscar.records.v2" first and restore it (credits included).
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using UnityEngine;

public static class VerifyQuickWins
{
    // ---------------- helpers (same shape as VerifyFeel) ----------------
    static string F(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("0.####", CultureInfo.InvariantCulture);

    class Json
    {
        readonly List<string> kv = new List<string>();
        public Json Add(string k, float v) { kv.Add($"\"{k}\":{F(v)}"); return this; }
        public Json Add(string k, int v) { kv.Add($"\"{k}\":{v}"); return this; }
        public Json Add(string k, long v) { kv.Add($"\"{k}\":{v}"); return this; }
        public Json Add(string k, bool v) { kv.Add($"\"{k}\":{(v ? "true" : "false")}"); return this; }
        public Json Add(string k, string v) { kv.Add($"\"{k}\":\"{(v ?? "").Replace("\"", "'")}\""); return this; }
        public override string ToString() => "{" + string.Join(",", kv) + "}";
    }

    static string Result(string check, bool pass, Json m, string note = null) =>
        "{" + $"\"check\":\"{check}\",\"pass\":{(pass ? "true" : "false")}" + (note != null ? $",\"note\":\"{note}\"" : "") + $",\"metrics\":{m}" + "}";

    static void RequirePlay() { if (!Application.isPlaying) throw new System.Exception("VerifyQuickWins needs Play mode"); RaceRecords.CloudEnabled = false; }   // FIX-RF1-1: tests never touch Cloud Save
    static async Task NextFrame() { int f = Time.frameCount; while (Time.frameCount == f) await Task.Delay(1); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) await NextFrame(); }
    static async Task WaitGame(float s) { float end = Time.time + s; while (Time.time < end) await Task.Delay(5); }
    static async Task WaitReal(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Task.Delay(5); }

    static async Task<RaceManager> Load(string scene, RaceMode mode, Difficulty diff = Difficulty.Medium, int laps = 0)
    {
        GameSession.Mode = mode; GameSession.Difficulty = diff; GameSession.TimeTrialLaps = 0; GameSession.Laps = laps;
        UnityEngine.SceneManagement.SceneManager.LoadScene(scene);
        await Task.Delay(300); await WaitGame(1f);
        return Object.FindFirstObjectByType<RaceManager>();
    }

    static AIDriver Autopilot(RaceManager rm)
    {
        var a = rm.car.GetComponent<AIDriver>();
        if (!a) a = rm.car.gameObject.AddComponent<AIDriver>();
        a.profile = AIDriverProfile.PlayerBrain(); a.line = Object.FindFirstObjectByType<RacingLine>(); a.manager = rm;
        a.enabled = true;
        return a;
    }

    static void StopAutopilot(RaceManager rm) { var a = rm.car.GetComponent<AIDriver>(); if (a) Object.Destroy(a); }

    static void Drive(CarController c, float throttle, float steer, bool handbrake)
    {
        c.useExternalInput = true; c.InputEnabled = true;
        c.externalThrottle = throttle; c.externalSteer = steer; c.externalHandbrake = handbrake;
    }

    static async Task Go(RaceManager rm)
    {
        await WaitGame(0.1f);
        rm.StartRace();
        while (rm.State == RaceState.Countdown) await Task.Delay(10);
    }

    static string backup;
    static void BackupRecords() { backup = PlayerPrefs.GetString(RaceRecords.PrefKey, ""); }
    static void RestoreRecords()
    {
        if (backup == null) return;
        PlayerPrefs.SetString(RaceRecords.PrefKey, backup); PlayerPrefs.Save();
        RaceRecords.ReloadLocal(); backup = null;
    }

    static async Task<long> GcPerFrame(int frames)
    {
        using var rec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", frames + 8);
        await Task.Delay(Mathf.CeilToInt(frames * 1000f / Mathf.Max(20f, 1f / Mathf.Max(1e-4f, Time.unscaledDeltaTime))) + 500);
        long sum = 0; int n = Mathf.Min(rec.Count, frames);
        for (int i = rec.Count - n; i < rec.Count; i++) sum += rec.GetSample(i).Value;
        return n > 0 ? sum / n : -1;
    }

    // ================= 1. Wrong way =================
    // Pass: (a) 0 frames shown during `cleanSeconds` of autopilot driving (no false positive); (b) flipped 180° on the
    // track and driven forward, the banner shows within 2.0 s of the car passing 5 m/s; (c) pausing hides it; (d) turned
    // back the right way it clears within 1.0 s.
    public static async Task<string> WrongWay(string scene = "SavannaCircuit", float cleanSeconds = 20f)
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.TimeTrial);
        var ww = QuickWins.Current.wrongWay;
        var m = new Json();
        if (!ww) return Result("WrongWay", false, m, "no WrongWayWarning (RaceHUD patch / QuickWins.Attach missing?)");
        Autopilot(rm);
        await Go(rm);
        int falseFrames = 0; float t0 = Time.time;
        while (Time.time - t0 < cleanSeconds) { await NextFrame(); if (ww.Showing) falseFrames++; }
        StopAutopilot(rm);
        await NextFrame();
        var c = rm.car;
        c.Teleport(c.transform.position + Vector3.up * 0.3f, Quaternion.LookRotation(-c.transform.forward, Vector3.up));
        float fast = -1f, shown = -1f; t0 = Time.time;
        while (Time.time - t0 < 6f && shown < 0f)
        {
            Drive(c, 0.7f, 0f, false);
            await NextFrame();
            if (fast < 0f && c.Speed > 5f) fast = Time.time;
            if (ww.Showing) shown = Time.time;
        }
        float lag = fast > 0f && shown > 0f ? shown - fast : float.NaN;
        rm.TogglePause(); await Frames(3);
        bool hiddenInPause = !ww.Showing;
        rm.TogglePause(); await Frames(2);
        c.Teleport(c.transform.position + Vector3.up * 0.3f, Quaternion.LookRotation(-c.transform.forward, Vector3.up));
        float cleared = -1f; t0 = Time.time;
        while (Time.time - t0 < 3f)
        {
            Drive(c, 0.5f, 0f, false);
            await NextFrame();
            if (!ww.Showing) { cleared = Time.time - t0; break; }
        }
        c.useExternalInput = false;
        bool pass = falseFrames == 0 && !float.IsNaN(lag) && lag <= 2.0f && hiddenInPause && cleared >= 0f && cleared <= 1.0f;
        return Result("WrongWay", pass, m.Add("falseFrames", falseFrames).Add("showLag", lag).Add("hiddenInPause", hiddenInPause)
            .Add("clearedAfter", cleared).Add("headingDot", ww.HeadingDot));
    }

    // ================= 2. Lap toasts =================
    // Time Trial: with a slow fake PB stored, an autopilot lap shows "PERSONAL BEST|<time>   -x.xx".
    // Circuit Race (1 lap): with a slow fake lap record stored, the finishing lap shows "NEW LAP RECORD|...".
    // Records and credits are restored afterwards.
    public static async Task<string> LapToasts(string scene = "SavannaCircuit", float timeScale = 2f)
    {
        RequirePlay();
        var m = new Json();
        BackupRecords();
        string tt = "", race = "";
        try
        {
            // ---- Time Trial ----
            var rm = await Load(scene, RaceMode.TimeTrial);
            var rec = RaceRecords.GetOrAdd(rm.TrackId, RaceRecords.TT, GameSession.CarId);
            rec.bestLap = 999f; RaceRecords.Save();
            rm = await Load(scene, RaceMode.TimeTrial);
            var hud = Object.FindFirstObjectByType<RaceHUD>();
            Autopilot(rm);
            await Go(rm);
            Time.timeScale = timeScale;
            float t0 = Time.time;
            while (Time.time - t0 < 200f && rm.PlayerLaps.CompletedLaps < 1) await Task.Delay(20);
            Time.timeScale = 1f;
            await Frames(2);
            tt = hud.LastToast;
            m.Add("ttLaps", rm.PlayerLaps.CompletedLaps).Add("ttLap", rm.PlayerLaps.LastLapTime).Add("ttPbs", rm.PersonalBests)
             .Add("ttBest", rm.BestLap).Add("huds", Object.FindObjectsByType<RaceHUD>(FindObjectsSortMode.None).Length).Add("ttMode", rm.mode.ToString());
            // ---- Circuit Race, 1 lap ----
            rm = await Load(scene, RaceMode.CircuitRace, Difficulty.Easy, 1);
            rec = RaceRecords.GetOrAdd(rm.TrackId, RaceRecords.Race, GameSession.CarId);
            rec.bestLap = 999f; RaceRecords.Save();
            rm = await Load(scene, RaceMode.CircuitRace, Difficulty.Easy, 1);
            hud = Object.FindFirstObjectByType<RaceHUD>();
            Autopilot(rm);
            await Go(rm);
            Time.timeScale = timeScale;
            t0 = Time.time;
            while (Time.time - t0 < 200f && rm.State != RaceState.Finished) await Task.Delay(20);
            Time.timeScale = 1f;
            await Frames(2);
            race = hud.LastToast;
        }
        finally { Time.timeScale = 1f; RestoreRecords(); }
        bool ttOk = tt.StartsWith("PERSONAL BEST|") && tt.Contains("-");
        bool raceOk = race.StartsWith("NEW LAP RECORD|") && race.Contains("-");
        return Result("LapToasts", ttOk && raceOk, m.Add("ttToast", tt).Add("raceToast", race));
    }

    // ================= 3. Rival callouts =================
    // Circuit Race with autopilot for `seconds`. Pass: every frame, RivalCallouts.Measure's gaps equal the leaderboard formula
    // recomputed from PositionTracker (±0.05 s, where a neighbour exists); callouts are ≥ 8 s apart and never in the first 8 s; each
    // callout names a driver in the field. The count is reported (it depends on the race).
    public static async Task<string> Callouts(string scene = "MbareStreet", float seconds = 120f, float timeScale = 2f)
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.CircuitRace, Difficulty.Medium, 3);
        var rc = QuickWins.Current.callouts;
        var m = new Json();
        if (!rc) return Result("Callouts", false, m, "no RivalCallouts");
        var tracker = Object.FindFirstObjectByType<PositionTracker>();
        var names = new HashSet<string>();
        foreach (var r in rm.Racers) if (r && !r.isPlayer) names.Add(r.BoardCode);
        Autopilot(rm);
        await Go(rm);
        Time.timeScale = timeScale;
        string last = ""; var times = new List<float>(); int gapChecks = 0, gapBad = 0, badName = 0;
        float t0 = Time.time;
        try
        {
            while (Time.time - t0 < seconds && rm.State == RaceState.Running)
            {
                await NextFrame();
                if (rc.LastCallout != last)
                {
                    last = rc.LastCallout; times.Add(rm.RaceTime);
                    string who = last.Split(' ')[0];
                    if (!names.Contains(who)) badName++;
                }
                // the component's gaps vs the leaderboard formula recomputed here, on the same frame
                if (!rc.Measure(out _, out _)) continue;
                var order = tracker.Standings; int me = -1;
                for (int i = 0; i < order.Count; i++) if (order[i].racer.isPlayer) { me = i; break; }
                if (me < 0) continue;
                if (me + 1 < order.Count && !order[me + 1].racer.Finished)
                {
                    var b = order[me + 1];
                    float g = (order[me].progress - b.progress) / Mathf.Max(15f, b.car.Speed);
                    gapChecks++; if (Mathf.Abs(g - rc.GapBehind) > 0.05f) gapBad++;
                }
                if (me > 0 && !order[me - 1].racer.Finished)
                {
                    var a = order[me - 1];
                    float g = (a.progress - order[me].progress) / Mathf.Max(15f, order[me].car.Speed);
                    gapChecks++; if (Mathf.Abs(g - rc.GapAhead) > 0.05f) gapBad++;
                }
            }
        }
        finally { Time.timeScale = 1f; }
        int spacingBad = 0, early = 0;
        for (int i = 0; i < times.Count; i++) { if (times[i] < 8f) early++; if (i > 0 && times[i] - times[i - 1] < 8f - 0.3f) spacingBad++; }
        bool pass = spacingBad == 0 && early == 0 && badName == 0 && gapChecks > 0 && gapBad == 0;
        return Result("Callouts", pass, m.Add("callouts", times.Count).Add("spacingBad", spacingBad).Add("early", early).Add("badName", badName)
            .Add("gapChecks", gapChecks).Add("gapBad", gapBad).Add("last", last));
    }

    // ================= 4. Name tags =================
    // Circuit Race, 4 s after GO, 150 frames. Pass: one tag per AI car; every drawn tag sits within 2 px of the car's
    // projected roof point and is in front of the camera; every AI car in front, 7–55 m away, with a clear line of sight
    // has a drawn tag on ≥ 95 % of frames; pause hides every tag; sunscar.nameTags = 0 hides every tag; GC per frame with
    // tags on minus off ≤ 64 B.
    public static async Task<string> NameTags(string scene = "MbareStreet")
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.CircuitRace, Difficulty.Medium, 3);
        var tags = QuickWins.Current.tags;
        var m = new Json();
        if (!tags) return Result("NameTags", false, m, "no NameTags");
        bool userOn = global::NameTags.On; global::NameTags.On = true;
        Autopilot(rm);
        await Go(rm);
        await WaitGame(4f);
        int ai = 0; foreach (var r in rm.Racers) if (r && !r.isPlayer) ai++;
        int drawn = 0, posBad = 0, behindCam = 0, expect = 0, expectMet = 0;
        var cam = Camera.main;
        // B18a: sampled in Canvas.willRenderCanvases, right after NameTags positions its tags for the frame being drawn
        // (sampling from a Task continuation mixed last frame's camera with this frame's car positions: posBad by design).
        void Check()
        {
            for (int i = 0; i < tags.Count; i++)
            {
                var r = tags.RacerAt(i);
                Vector3 w = r.transform.position + Vector3.up * tags.height;
                Vector3 sp = cam.WorldToScreenPoint(w);
                float dist = (w - cam.transform.position).magnitude;
                bool vis = tags.VisibleAt(i);
                if (vis)
                {
                    drawn++;
                    if (sp.z <= 0f) behindCam++;
                    else if ((new Vector2(sp.x, sp.y) - tags.ScreenAt(i)).magnitude > 2f) posBad++;
                }
                bool clear = !Physics.Linecast(cam.transform.position, r.transform.position + Vector3.up * (tags.height * 0.6f), out var hit, ~0, QueryTriggerInteraction.Ignore)
                             || (hit.collider && hit.collider.attachedRigidbody);
                if (sp.z > 0f && dist >= tags.minDistance + 0.5f && dist <= 55f && clear && !tags.DeclutteredAt(i)   // R2: a tag under a nearer car's tag is hidden on purpose
                    && sp.x > 0f && sp.x < Screen.width && sp.y > 0f && sp.y < Screen.height) { expect++; if (vis) expectMet++; }
            }
        }
        Canvas.WillRenderCanvases h = Check;
        Canvas.willRenderCanvases += h;
        try { await Frames(150); } finally { Canvas.willRenderCanvases -= h; }
        rm.TogglePause(); await Frames(3);
        int inPause = tags.VisibleCount;
        rm.TogglePause(); await Frames(3);
        global::NameTags.On = false; await Frames(3);
        int whenOff = tags.VisibleCount;
        long gcOff = await GcPerFrame(120);
        global::NameTags.On = true; await Frames(3);
        long gcOn = await GcPerFrame(120);
        global::NameTags.On = userOn;
        bool pass = tags.Count == ai && posBad == 0 && behindCam == 0 && (expect == 0 || expectMet >= 0.95f * expect) && inPause == 0 && whenOff == 0 && gcOn - gcOff <= 64;
        return Result("NameTags", pass, m.Add("tags", tags.Count).Add("ai", ai).Add("drawn", drawn).Add("posBad", posBad).Add("behindCam", behindCam)
            .Add("expected", expect).Add("expectedDrawn", expectMet).Add("inPause", inPause).Add("whenOff", whenOff).Add("gcOn", gcOn).Add("gcOff", gcOff));
    }

    // ================= 5. Confetti =================
    // (a) Burst(): ≥ 80 % of the flakes alive after 0.5 s, all gone after lifetime + 1 s, GC during the burst ≤ 64 B/frame
    // over the baseline; (b) a 1-lap Easy race with the autopilot: Fired == ConfettiRule(result) 2 s after the finish.
    public static async Task<string> Confetti(string scene = "SavannaCircuit", float timeScale = 2f)
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.CircuitRace, Difficulty.Easy, 1);
        var cf = QuickWins.Current.confetti;
        var m = new Json();
        if (!cf) return Result("Confetti", false, m, "no PodiumConfetti");
        long gcBase = await GcPerFrame(60);
        cf.Burst();
        await WaitReal(0.5f);
        int alive = cf.ActiveCount;
        long gcBurst = await GcPerFrame(60);
        await WaitReal(cf.lifetime + 1f);
        int after = cf.ActiveCount;
        // race
        rm = await Load(scene, RaceMode.CircuitRace, Difficulty.Easy, 1);
        cf = QuickWins.Current.confetti;
        BackupRecords();
        bool want, fired;
        int pos;
        try
        {
            Autopilot(rm);
            await Go(rm);
            Time.timeScale = timeScale;
            float t0 = Time.time;
            while (Time.time - t0 < 200f && rm.State != RaceState.Finished) await Task.Delay(20);
            Time.timeScale = 1f;
            await WaitReal(2f);
            pos = rm.PlayerRacer.FinishPosition;
            want = ConfettiRule.ShouldFire(true, pos, rm.podiumPlaces, rm.NewBest, rm.NewMedal);
            fired = cf.Fired;
        }
        finally { Time.timeScale = 1f; RestoreRecords(); }
        bool pass = alive >= 0.8f * cf.count && after == 0 && gcBurst - gcBase <= 64 && want == fired;
        return Result("Confetti", pass, m.Add("aliveAt0.5s", alive).Add("count", cf.count).Add("aliveAfter", after).Add("gcBase", gcBase).Add("gcBurst", gcBurst)
            .Add("finishPos", pos).Add("shouldFire", want).Add("fired", fired));
    }

    // ================= all D7 parts: GC =================
    // Circuit Race on Mbare with autopilot: GC per frame with the D7 components enabled minus disabled ≤ 64 B.
    public static async Task<string> QuickWinsGC(string scene = "MbareStreet")
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.CircuitRace, Difficulty.Medium, 3);
        var p = QuickWins.Current;
        Autopilot(rm);
        await Go(rm);
        await WaitGame(3f);
        void Set(bool on) { if (p.wrongWay) p.wrongWay.enabled = on; if (p.callouts) p.callouts.enabled = on; if (p.tags) p.tags.enabled = on; if (p.confetti) p.confetti.enabled = on; }
        Set(false); await Frames(3);
        long off = await GcPerFrame(120);
        Set(true); await Frames(3);
        long on = await GcPerFrame(120);
        return Result("QuickWinsGC", on - off <= 64, new Json().Add("gcOn", on).Add("gcOff", off));
    }
}
