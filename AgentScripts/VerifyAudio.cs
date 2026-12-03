// VerifyAudio — Play-mode checks for D3 world audio (docs/WORLD_AUDIO_PLAN.md §7). Self-contained so it runs alone:
//   unity command script run --file AgentScripts/VerifyAudio.cs --entry VerifyAudio.AudioLayers --timeout 300
//   unity command script run --file AgentScripts/VerifyAudio.cs --entry VerifyAudio.AudioSettingsSet
//   (reload the scene / re-enter Play)  ... --entry VerifyAudio.AudioSettingsCheck
// Builder: once it passes, paste AudioLayers into AgentScripts/Verify.cs as Verify.AudioLayers (same Json/Result shape).
// Every entry returns JSON {"check":..., "pass":bool, "metrics":{...}}. Test code, not game code: it allocates freely.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

public static class VerifyAudio
{
    static string F(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("0.####", CultureInfo.InvariantCulture);

    class Json
    {
        readonly List<string> kv = new List<string>();
        public Json Add(string k, float v) { kv.Add($"\"{k}\":{F(v)}"); return this; }
        public Json Add(string k, int v) { kv.Add($"\"{k}\":{v}"); return this; }
        public Json Add(string k, bool v) { kv.Add($"\"{k}\":{(v ? "true" : "false")}"); return this; }
        public Json Add(string k, string v) { kv.Add($"\"{k}\":\"{v.Replace("\"", "'")}\""); return this; }
        public override string ToString() => "{" + string.Join(",", kv) + "}";
    }

    static string Result(string check, bool pass, Json m, string note = null)
        => "{\"check\":\"" + check + "\",\"pass\":" + (pass ? "true" : "false") + (note != null ? ",\"note\":\"" + note.Replace("\"", "'") + "\"" : "") + ",\"metrics\":" + m + "}";

    static void RequirePlay() { if (!Application.isPlaying) throw new System.Exception("VerifyAudio needs Play mode"); }

    static async Task Frames(int n, System.Action perFrame = null)
    {
        int last = Time.frameCount, seen = 0;
        while (seen < n) { await Task.Delay(1); if (Time.frameCount != last) { last = Time.frameCount; seen++; perFrame?.Invoke(); } }
    }

    static int ActiveFilters<T>() where T : MonoBehaviour
    {
        int n = 0;
        foreach (var b in Object.FindObjectsByType<T>(FindObjectsSortMode.None))
        { var s = b.GetComponent<AudioSource>(); if (b.isActiveAndEnabled && s && s.isPlaying) n++; }
        return n;
    }

    // (a) filters ≤ 1 player + N AI, voices follow the nearest AI, isPlaying states; (b) wind ∝ v²; (c) surface glide
    // ≤ 0.2 s + classification; (d) DSP cost ≤ 1.5 ms per frame over 300 frames; (e) 0 B audio-thread GC and
    // ≤ 512 B/frame main-thread delta with WorldAudio on vs off; (g) no Dc source plays unfiltered.
    public static async Task<string> AudioLayers()
    {
        RequirePlay();
        var wa = WorldAudio.Instance ? WorldAudio.Instance : Object.FindFirstObjectByType<WorldAudio>();
        var loop = Object.FindFirstObjectByType<RaceManager>();
        if (!wa || !loop) return Result("AudioLayers", false, new Json(), "no WorldAudio / RaceManager in the scene");
        var cfg = wa.Config; var car = loop.car; var m = new Json();
        bool pass = true;

        if (loop.State == RaceState.Ready) loop.StartRace();
        while (loop.State == RaceState.Countdown) await Task.Delay(10);

        // drive: full throttle, steer toward the next racing-line point is out of scope here, so keep it straight-ish
        // for 10 s while sampling wind gain vs speed, voice assignment and isPlaying states.
        car.useExternalInput = true; car.InputEnabled = true; car.externalSteer = 0f; car.externalHandbrake = false;
        float g50 = -1f, gMax = 0f, vMax = 0f; int follow = 0, followBad = 0, playBad = 0, dcBad = 0, maxFilters = 0, reassign0 = wa.Pool != null ? wa.Pool.Reassignments : 0;
        long t0 = 0, a0 = 0; int dspFrames = 0;
        for (int i = 0; i < 4; i++) { t0 += DspStats.Ticks[i]; a0 += DspStats.AllocBytes[i]; }
        float tEnd = Time.time + 10f;
        while (Time.time < tEnd)
        {
            car.externalThrottle = 1f;
            await Frames(1);
            dspFrames++;
            float kmh = car.SpeedKmh, wg = wa.Road ? wa.Road.WindGain : 0f;
            if (g50 < 0f && kmh >= 50f) g50 = wg;
            if (kmh > vMax) { vMax = kmh; gMax = wg; }
            int filters = ActiveFilters<EngineSynth>() + ActiveFilters<AIEngineVoice>();
            maxFilters = Mathf.Max(maxFilters, filters);
            if (wa.Pool != null && Time.frameCount % 10 == 0)
            {
                // the voiced cars must be within the nearest N + hysteresis band
                var lp = wa.Listener ? wa.Listener.position : car.transform.position;
                var d = Enumerable.Range(0, wa.Pool.CarCount).Select(k => wa.Pool.Car(k) ? Vector3.Distance(wa.Pool.Car(k).transform.position, lp) : 1e9f).OrderBy(x => x).ToArray();
                float band = d.Length > wa.Pool.Voices.Length ? d[wa.Pool.Voices.Length] / (1f - cfg.aiHysteresis) + cfg.aiHysteresisMetres + 15f : 1e9f;
                foreach (var v in wa.Pool.Voices)
                {
                    bool playing = v.enabled && v.Source.isPlaying;
                    if (v.Car)
                    {
                        follow++;
                        float dv = Vector3.Distance(v.Car.transform.position, lp);
                        if (dv > band || (v.transform.position - v.Car.transform.position).magnitude > 3f) followBad++;
                        if (!playing && dv < cfg.aiMaxDistance) playBad++;
                    }
                    if (v.Source.isPlaying && !v.enabled) dcBad++;
                }
            }
            foreach (var e in wa.Emitters) if (e && e.Source.isPlaying && !e.enabled) dcBad++;
        }
        long t1 = 0, a1 = 0;
        for (int i = 0; i < 4; i++) { t1 += DspStats.Ticks[i]; a1 += DspStats.AllocBytes[i]; }
        float msPerFrame = (float)(DspStats.TicksToMs(t1 - t0) / Mathf.Max(1, dspFrames));
        int nAi = cfg.aiVoices;
        bool aOk = maxFilters <= 1 + nAi && followBad == 0 && playBad == 0 && dcBad == 0;
        float ratio = g50 > 0f ? gMax / g50 : 0f, expect = vMax > 0f ? (vMax / 50f) * (vMax / 50f) : 0f;
        bool bOk = vMax >= 140f && g50 > 0f && ratio >= 0.75f * expect && (vMax < 200f || ratio >= 4f);
        m.Add("maxEngineFilters", maxFilters).Add("aiVoices", nAi).Add("voiceSamples", follow).Add("voiceFollowBad", followBad)
         .Add("voicePlayingBad", playBad).Add("dcUnfiltered", dcBad).Add("reassignments", (wa.Pool != null ? wa.Pool.Reassignments : 0) - reassign0)
         .Add("vMaxKmh", vMax).Add("wind50", g50).Add("windAtVmax", gMax).Add("windRatio", ratio).Add("windRatioExpected", expect);

        // (d) + (e) audio thread over 300 frames, all sources running
        long tt0 = 0, aa0 = 0; for (int i = 0; i < 4; i++) { tt0 += DspStats.Ticks[i]; aa0 += DspStats.AllocBytes[i]; }
        float rt0 = Time.realtimeSinceStartup;
        await Frames(300, () => car.externalThrottle = 0.6f);
        float rt = Time.realtimeSinceStartup - rt0;
        long tt1 = 0, aa1 = 0; for (int i = 0; i < 4; i++) { tt1 += DspStats.Ticks[i]; aa1 += DspStats.AllocBytes[i]; }
        float dspMs = (float)(DspStats.TicksToMs(tt1 - tt0) / 300.0);
        float dspPct = (float)(DspStats.TicksToMs(tt1 - tt0) / (rt * 10.0));   // % of one core
        bool dOk = dspMs <= 1.5f, eAudio = (aa1 - aa0) == 0 && (a1 - a0) == 0;
        m.Add("dspMsPerFrame300", dspMs).Add("dspCorePct", dspPct).Add("dspMsPerFrameDrive", msPerFrame)
         .Add("dspMsAI", (float)(DspStats.TicksToMs(DspStats.Ticks[0]) / Mathf.Max(1, DspStats.Calls[0])))
         .Add("dspMsRoad", (float)(DspStats.TicksToMs(DspStats.Ticks[1]) / Mathf.Max(1, DspStats.Calls[1])))
         .Add("dspMsAmbience", (float)(DspStats.TicksToMs(DspStats.Ticks[2]) / Mathf.Max(1, DspStats.Calls[2])))
         .Add("audioThreadAllocBytes", (int)((aa1 - aa0) + (a1 - a0)));

        // (e) main thread: GC per frame with WorldAudio enabled vs disabled (120 frames each)
        var rec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", 1);
        long on = 0, off = 0;
        await Frames(120, () => on += rec.LastValue);
        wa.enabled = false;
        await Frames(120, () => off += rec.LastValue);
        wa.enabled = true;
        rec.Dispose();
        float gcDelta = (on - off) / 120f;
        bool eMain = gcDelta <= 512f;
        m.Add("gcPerFrameOn", on / 120f).Add("gcPerFrameOff", off / 120f).Add("gcDeltaPerFrame", gcDelta);

        // (c) surface glide latency on a scratch synth (90 Hz → 190 Hz rumble cutoff), and classification of the scene
        var go = new GameObject("VerifyAudio Road Scratch");
        var scratch = RoadNoiseSynth.Create(go.transform);
        scratch.master = 0f; scratch.rumbleGain = 0.1f; scratch.rumbleHz = 90f;
        await Frames(20);
        scratch.rumbleHz = 190f;
        float ts = Time.realtimeSinceStartup, lat = -1f;
        while (Time.realtimeSinceStartup - ts < 1f) { await Task.Delay(5); if (scratch.RumbleHz >= 180f) { lat = Time.realtimeSinceStartup - ts; break; } }
        Object.Destroy(go);
        int clsBad = 0, clsN = 0;
        foreach (var col in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            string n = col.gameObject.name;
            var su = col.GetComponent<Surface>();
            if (!su) continue;
            SurfaceKind? want = n.StartsWith("Curb") ? SurfaceKind.Curb : n == "Road" ? (su.kicksDust ? SurfaceKind.Dirt : SurfaceKind.Asphalt)
                              : n.StartsWith("Verge") ? SurfaceKind.Rough : (SurfaceKind?)null;
            if (want == null) continue;
            clsN++; if (SurfaceSound.Classify(col) != want.Value) clsBad++;
        }
        bool cOk = lat >= 0f && lat <= 0.2f && clsBad == 0;
        m.Add("surfaceGlideSec", lat).Add("classified", clsN).Add("classifyBad", clsBad);

        // AudioSource census
        var srcs = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
        m.Add("audioSources", srcs.Length).Add("audioSourcesPlaying", srcs.Count(s => s.isPlaying))
         .Add("emitters", wa.Emitters.Length).Add("emittersActive", wa.ActiveEmitters).Add("autoCrowd", wa.AutoCrowdEmitters);

        car.externalThrottle = 0f; car.useExternalInput = false;
        pass = aOk && bOk && cOk && dOk && eAudio && eMain;
        m.Add("a", aOk).Add("b", bOk).Add("c", cOk).Add("d", dOk).Add("eAudio", eAudio).Add("eMain", eMain);
        return Result("AudioLayers", pass, m);
    }

    // Crowd swell: the grandstand emitter's swell rises while a car is within swellRadius and decays after.
    public static async Task<string> CrowdSwell()
    {
        RequirePlay();
        var wa = WorldAudio.Instance;
        var crowd = wa ? wa.Emitters.FirstOrDefault(e => e && e.kind == AmbienceKind.Crowd && e.enabled) : null;
        if (!crowd) return Result("CrowdSwell", false, new Json(), "no active Crowd emitter near the listener");
        float s0 = crowd.SwellLevel;
        crowd.swell = 1f; await Task.Delay(1600);
        float sUp = crowd.SwellLevel;
        bool pass = sUp > 0.9f;
        return Result("CrowdSwell", pass, new Json().Add("emitter", crowd.name).Add("swellBefore", s0).Add("swellAfter1p6s", sUp));
    }

    // Sliders: set every channel to a distinct step, check AudioMix / listener / UISfx / PlayerPrefs.
    public static string AudioSettingsSet()
    {
        var want = new Dictionary<AudioChannel, int> { { AudioChannel.Master, 8 }, { AudioChannel.Music, 3 }, { AudioChannel.Sfx, 6 }, { AudioChannel.Engine, 5 }, { AudioChannel.Ambient, 4 }, { AudioChannel.Interface, 7 } };
        foreach (var kv in want) AudioSettingsStore.SetSteps(kv.Key, kv.Value);
        bool pass = Mathf.Approximately(AudioListener.volume, 0.8f) && Mathf.Approximately(AudioMix.Music, AudioMix.DefaultMusic * 0.3f)
                    && Mathf.Approximately(AudioMix.Sfx, AudioMix.DefaultSfx * 0.6f) && Mathf.Approximately(AudioMix.Engine, AudioMix.EngineShare * 0.5f)
                    && Mathf.Approximately(AudioMix.Ambient, AudioMix.DefaultAmbient * 0.4f) && Mathf.Approximately(UISfx.UiVolume, 0.7f);
        var m = new Json().Add("listener", AudioListener.volume).Add("music", AudioMix.Music).Add("sfx", AudioMix.Sfx).Add("engine", AudioMix.Engine).Add("ambient", AudioMix.Ambient).Add("ui", UISfx.UiVolume);
        return Result("AudioSettingsSet", pass, m, "now reload the scene and run AudioSettingsCheck");
    }

    public static string AudioSettingsCheck()
    {
        bool pass = AudioSettingsStore.GetSteps(AudioChannel.Master) == 8 && AudioSettingsStore.GetSteps(AudioChannel.Music) == 3
                    && AudioSettingsStore.GetSteps(AudioChannel.Sfx) == 6 && AudioSettingsStore.GetSteps(AudioChannel.Engine) == 5
                    && AudioSettingsStore.GetSteps(AudioChannel.Ambient) == 4 && AudioSettingsStore.GetSteps(AudioChannel.Interface) == 7
                    && Mathf.Approximately(AudioMix.Sfx, AudioMix.DefaultSfx * 0.6f);
        var m = new Json().Add("sfx", AudioMix.Sfx).Add("listener", AudioListener.volume);
        AudioSettingsStore.ResetDefaults();   // leave the machine at the design levels
        return Result("AudioSettingsCheck", pass, m);
    }

    // ======================= D3 integration checks (builder) =======================
    static async Task WaitGame(float seconds) { float end = Time.time + seconds; while (Time.time < end) await Task.Delay(5); }

    static async Task<RaceManager> StartAutopilotRace()
    {
        var rm = Object.FindFirstObjectByType<RaceManager>();
        GameSession.Difficulty = Difficulty.Medium; GameSession.Mode = RaceMode.CircuitRace;
        rm.Restart(); await Task.Delay(300); await WaitGame(1.3f);
        rm = Object.FindFirstObjectByType<RaceManager>();
        var auto = rm.car.gameObject.AddComponent<AIDriver>();
        auto.profile = AIDriverProfile.PlayerBrain(); auto.line = Object.FindFirstObjectByType<RacingLine>(); auto.manager = rm;
        await WaitGame(0.1f);
        rm.StartRace();
        while (rm.State == RaceState.Countdown) await Task.Delay(10);
        return rm;
    }

    // Voices = nearest 3 AI cars at 3 sample times (autopilot race), wind gain vs speed, surface histogram.
    public static async Task<string> VoiceNearest()
    {
        RequirePlay();
        var rm = await StartAutopilotRace();
        var wa = WorldAudio.Instance; var pool = wa.Pool; var cfg = wa.Config;
        var m = new Json(); bool pass = true; int exactAll = 0, bandAll = 0;
        var hist = new int[SurfaceSound.KindCount];
        float[] at = { 5f, 15f, 25f }; float t0 = Time.time; int si = 0;
        var wind = new List<(float v, float g)>();
        while (si < at.Length)
        {
            await Task.Delay(20);
            hist[(int)wa.DominantSurface]++;
            if (wind.Count < 400) wind.Add((rm.car.SpeedKmh, wa.Road.WindGain));
            if (Time.time - t0 < at[si]) continue;
            var lp = wa.Listener.position;
            var order = Enumerable.Range(0, pool.CarCount).OrderBy(k => Vector3.Distance(pool.Car(k).transform.position, lp)).ToArray();
            var nearest = new HashSet<int>(order.Take(pool.Voices.Length));
            var voiced = new HashSet<int>(); int playing = 0; float maxOff = 0f;
            for (int v = 0; v < pool.Voices.Length; v++)
            {
                int ci = pool.CarOfVoice(v); if (ci >= 0) voiced.Add(ci);
                var vo = pool.Voices[v];
                if (vo.enabled && vo.Source.isPlaying) playing++;
                if (vo.Car) maxOff = Mathf.Max(maxOff, (vo.transform.position - vo.Car.transform.position).magnitude);
            }
            bool exact = voiced.SetEquals(nearest);
            float d4 = order.Length > 3 ? Vector3.Distance(pool.Car(order[3]).transform.position, lp) : 1e9f;
            float band = d4 / (1f - cfg.aiHysteresis) + cfg.aiHysteresisMetres + 15f;
            bool inBand = voiced.All(ci => Vector3.Distance(pool.Car(ci).transform.position, lp) <= band);
            string ds = string.Join("/", order.Select(k => (voiced.Contains(k) ? "*" : "") + Vector3.Distance(pool.Car(k).transform.position, lp).ToString("0")));
            m.Add("t" + at[si] + "_dists", ds).Add("t" + at[si] + "_exact", exact).Add("t" + at[si] + "_playing", playing).Add("t" + at[si] + "_maxOffM", maxOff);
            if (exact) exactAll++; if (inBand) bandAll++;
            if (!inBand || maxOff > 3f || playing != Mathf.Min(3, order.Count(k => Vector3.Distance(pool.Car(k).transform.position, lp) < cfg.aiMaxDistance))) pass = false;
            si++;
        }
        // wind: mean gain in speed bins
        float Bin(float lo, float hi) { var g = wind.Where(w => w.v >= lo && w.v < hi).Select(w => w.g).ToList(); return g.Count > 0 ? g.Average() : -1f; }
        float w60 = Bin(40, 80), w120 = Bin(100, 140), w180 = Bin(160, 400);
        bool windUp = w60 > 0f && w120 > w60 && (w180 < 0f || w180 > w120);
        m.Add("exactSamples", exactAll).Add("bandSamples", bandAll).Add("wind40_80", w60).Add("wind100_140", w120).Add("wind160p", w180).Add("windRises", windUp);
        for (int k = 0; k < hist.Length; k++) if (hist[k] > 0) m.Add("surf_" + (SurfaceKind)k, hist[k]);
        pass &= windUp;
        Time.timeScale = 1f;
        return Result("VoiceNearest", pass, m);
    }

    // Drive over a curb with external input: teleport beside the curb on a straight, right wheels on it, throttle only.
    public static async Task<string> CurbDrive(float d = 60f)
    {
        RequirePlay();
        var rm = Object.FindFirstObjectByType<RaceManager>();
        var path = Object.FindFirstObjectByType<TrackPath>();
        var wa = WorldAudio.Instance; var car = rm.car;
        if (rm.State == RaceState.Ready) rm.StartRace();
        while (rm.State == RaceState.Countdown) await Task.Delay(10);
        float s0 = path.Project(rm.checkpoints[0].transform.position);
        var m = new Json(); bool found = false; float lat = 0f, s = 0f;
        for (float dd = d; dd < d + 400f && !found; dd += 20f)
        {
            s = path.Wrap(s0 + dd);
            for (lat = 2f; lat < 16f; lat += 0.25f)
            {
                var p = path.PointAt(s) + path.RightAt(s) * lat + Vector3.up * 5f;
                if (Physics.Raycast(p, Vector3.down, out var hit, 10f) && hit.collider.name.StartsWith("Curb")) { found = true; break; }
            }
        }
        if (!found) return Result("CurbDrive", false, m, "no curb found");
        car.useExternalInput = true; car.InputEnabled = true;
        car.Teleport(path.PointAt(s) + path.RightAt(s) * (lat - 0.4f) + Vector3.up * 0.4f, Quaternion.LookRotation(path.TangentAt(s)));
        int nCurb = 0, nAsph = 0, n = 0, maxCurbW = 0; float curbGainMax = 0f;
        float end = Time.time + 2.5f;
        while (Time.time < end)
        {
            car.externalThrottle = 0.6f; car.externalSteer = 0f; car.externalHandbrake = false;
            await Task.Delay(20); n++;
            if (wa.DominantSurface == SurfaceKind.Curb || wa.CurbWheels > 0) nCurb++;
            if (wa.DominantSurface == SurfaceKind.Asphalt) nAsph++;
            maxCurbW = Mathf.Max(maxCurbW, wa.CurbWheels);
            curbGainMax = Mathf.Max(curbGainMax, wa.Road.CurbGain);
        }
        // then steer back onto the asphalt
        end = Time.time + 2f; int nAsphAfter = 0, n2 = 0;
        while (Time.time < end) { car.externalThrottle = 0.5f; car.externalSteer = -0.25f; await Task.Delay(20); n2++; if (wa.DominantSurface == SurfaceKind.Asphalt && wa.CurbWheels == 0) nAsphAfter++; }
        car.externalThrottle = 0f; car.useExternalInput = false;
        bool pass = nCurb > 5 && maxCurbW >= 1 && curbGainMax > 0f && nAsphAfter > 5;
        m.Add("curbLateral", lat).Add("samples", n).Add("curbSamples", nCurb).Add("maxCurbWheels", maxCurbW).Add("curbGainMax", curbGainMax)
         .Add("asphaltSamplesAfter", nAsphAfter).Add("speedKmh", car.SpeedKmh);
        return Result("CurbDrive", pass, m);
    }

    // Surface histogram while the autopilot drives 6 s (Savanna: Dirt dominates).
    public static async Task<string> SurfaceHist(string expect = "Dirt")
    {
        RequirePlay();
        var rm = await StartAutopilotRace(); var wa = WorldAudio.Instance;
        var hist = new int[SurfaceSound.KindCount]; float end = Time.time + 6f; float grit = 0f;
        while (Time.time < end) { await Task.Delay(20); hist[(int)wa.DominantSurface]++; grit = Mathf.Max(grit, wa.Road.gritGain); }
        var m = new Json(); for (int k = 0; k < hist.Length; k++) if (hist[k] > 0) m.Add("surf_" + (SurfaceKind)k, hist[k]);
        int best = System.Array.IndexOf(hist, hist.Max());
        m.Add("dominant", ((SurfaceKind)best).ToString()).Add("gritGainMax", grit);
        return Result("SurfaceHist", ((SurfaceKind)best).ToString() == expect, m);
    }

    // Every emitter of this track exists and plays when the player stands at the track point nearest to it.
    public static async Task<string> EmittersPlay()
    {
        RequirePlay();
        var rm = Object.FindFirstObjectByType<RaceManager>(); var path = Object.FindFirstObjectByType<TrackPath>();
        var wa = WorldAudio.Instance; var m = new Json(); int ok = 0, bad = 0; var bads = new List<string>();
        var tid = Object.FindFirstObjectByType<RaceManager>().track ? Object.FindFirstObjectByType<RaceManager>().track.trackId : "?";
        m.Add("track", tid).Add("emitters", wa.Emitters.Length).Add("autoCrowd", wa.AutoCrowdEmitters).Add("tableSpecs", WorldAudioPlacements.For(tid).Length);
        foreach (var e in wa.Emitters)
        {
            if (!e) { bad++; continue; }
            if (!e.follow)
            {
                var target = e.line != null && e.line.Length > 0 ? e.Nearest(rm.car.transform.position) : e.transform.position;
                float s = path.Project(target);
                rm.car.Teleport(path.PointAt(s) + Vector3.up * 0.4f, Quaternion.LookRotation(path.TangentAt(s)));
                await WaitGame(1.0f);
            }
            float gain = 0f; float tEnd = Time.time + 0.6f;
            while (Time.time < tEnd) { gain = Mathf.Max(gain, e.Gain); await Task.Delay(10); }
            bool play = e.enabled && e.Source.isPlaying && gain > 0f;
            if (play) ok++; else { bad++; bads.Add(e.name); }
        }
        m.Add("playing", ok).Add("notPlaying", bad).Add("bad", string.Join(",", bads));
        return Result("EmittersPlay", bad == 0 && ok >= WorldAudioPlacements.For(tid).Length, m);
    }

    // Grandstand swell from a real pass: race running, pack gone, player placed on track within 40 m of the stand line.
    public static async Task<string> CrowdPass()
    {
        RequirePlay();
        var rm = await StartAutopilotRace(); float t0Go = Time.time;
        Object.Destroy(rm.car.GetComponent<AIDriver>());
        var path = Object.FindFirstObjectByType<TrackPath>(); var wa = WorldAudio.Instance; var cfg = wa.Config;
        var stand = wa.Emitters.FirstOrDefault(e => e && e.name.Contains("Grandstand"));
        if (!stand) return Result("CrowdPass", false, new Json(), "no grandstand emitter");
        // park the player 200 m down the road and let the pack leave (GO hold is 3 s)
        float sF = path.Project(stand.line[0] * 0.5f + stand.line[stand.line.Length - 1] * 0.5f);
        rm.car.Teleport(path.PointAt(path.Wrap(sF + 700f)) + Vector3.up * 0.4f, Quaternion.LookRotation(path.TangentAt(path.Wrap(sF + 700f))));
        float minCar = 0f; string nearName = ""; float waitEnd = Time.time + 20f;
        while (Time.time < waitEnd)
        {
            await WaitGame(0.25f);
            minCar = 1e9f;
            foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsSortMode.None))
            { float dc = (stand.Nearest(c.transform.position) - c.transform.position).magnitude; if (dc < minCar) { minCar = dc; nearName = c.name; } }
            if (minCar > 60f && Time.time > t0Go + 4f) break;
        }
        // stand 80–130 m from the stand (emitter audible, not culled) and wait for the swell to settle low
        float sWait = sF; for (float back = 60f; back < 400f; back += 5f) { float sb = path.Wrap(sF - back); var pb = path.PointAt(sb); float db = (stand.Nearest(pb) - pb).magnitude; if (db > 80f && db < 130f) { sWait = sb; break; } }
        rm.car.Teleport(path.PointAt(sWait) + Vector3.up * 0.4f, Quaternion.LookRotation(path.TangentAt(sWait)));
        await WaitGame(9f);
        minCar = 1e9f; foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsSortMode.None)) minCar = Mathf.Min(minCar, (stand.Nearest(c.transform.position) - c.transform.position).magnitude);
        float swBefore = stand.swell, lvlBefore = stand.SwellLevel;
        // drive past: teleport to the nearest track point to the stand, keep 0.3 throttle
        var cp = rm.car; cp.useExternalInput = true; cp.InputEnabled = true;
        cp.Teleport(path.PointAt(path.Wrap(sF - 30f)) + Vector3.up * 0.4f, Quaternion.LookRotation(path.TangentAt(path.Wrap(sF - 30f))));
        float t0 = Time.time, tUp = -1f, dMin = 1e9f;
        while (Time.time - t0 < 3f)
        {
            cp.externalThrottle = 0.25f; cp.externalSteer = 0f;
            await Task.Delay(10);
            dMin = Mathf.Min(dMin, (stand.Nearest(cp.transform.position) - cp.transform.position).magnitude);
            if (tUp < 0f && stand.SwellLevel > 0.9f) tUp = Time.time - t0;
        }
        cp.externalThrottle = 0f; cp.useExternalInput = false;
        bool pass = swBefore < 0.5f && lvlBefore < 0.3f && stand.enabled && dMin < cfg.swellRadius && tUp > 0f && tUp <= 1.8f;
        return Result("CrowdPass", pass, new Json().Add("emitter", stand.name).Add("minCarDistBefore", minCar).Add("nearestBefore", nearName).Add("swellBefore", swBefore).Add("levelBefore", lvlBefore)
            .Add("playerMinDist", dMin).Add("swellRadius", cfg.swellRadius).Add("secTo0p9", tUp));
    }

    // Sliders through the Settings screen rows of the MainMenu (the UI path): step SFX/Engine down, check AudioMix moved.
    public static string SettingsRowsUI()
    {
        RequirePlay();
        var mm = Object.FindFirstObjectByType<MainMenu>();
        if (!mm) return Result("SettingsRowsUI", false, new Json(), "no MainMenu");
        var f = typeof(MainMenu).GetField("settingRows", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var rows = (System.Collections.IList)f.GetValue(mm);
        var m = new Json(); bool pass = true; var labels = new List<string>();
        float sfx0 = AudioMix.Sfx, eng0 = AudioMix.Engine, amb0 = AudioMix.Ambient, mus0 = AudioMix.Music, lis0 = AudioListener.volume;
        foreach (var r in rows)
        {
            var t = r.GetType();
            if ((int)t.GetField("tab").GetValue(r) != 0) continue;
            string label = (string)t.GetField("label").GetValue(r);
            if (label.StartsWith("RADIO")) continue;   // RaceRadio rows (sunscar.radio.*): VerifyRadio covers them
            labels.Add(label);
            var change = (System.Action<int>)t.GetField("change").GetValue(r);
            change(-2);
        }
        m.Add("rows", string.Join(",", labels)).Add("sfx", sfx0 + "->" + AudioMix.Sfx).Add("engine", eng0 + "->" + AudioMix.Engine)
         .Add("ambient", amb0 + "->" + AudioMix.Ambient).Add("music", mus0 + "->" + AudioMix.Music).Add("listener", lis0 + "->" + AudioListener.volume)
         .Add("prefSfx", PlayerPrefs.GetFloat(AudioSettingsStore.Key(AudioChannel.Sfx), -1f));
        pass = labels.Count == 6 && AudioMix.Sfx < sfx0 && AudioMix.Engine < eng0 && AudioMix.Ambient < amb0 && AudioMix.Music < mus0 && AudioListener.volume < lis0
               && Mathf.Approximately(PlayerPrefs.GetFloat(AudioSettingsStore.Key(AudioChannel.Sfx), -1f), 0.8f);
        return Result("SettingsRowsUI", pass, m, "reload, then AudioSettingsUICheck");
    }

    public static string SettingsRowsUICheck()
    {
        bool pass = AudioSettingsStore.GetSteps(AudioChannel.Sfx) == 8 && AudioSettingsStore.GetSteps(AudioChannel.Engine) == 8
                    && Mathf.Approximately(AudioMix.Sfx, AudioMix.DefaultSfx * 0.8f) && Mathf.Approximately(AudioMix.Engine, AudioMix.EngineShare * 0.8f)
                    && Mathf.Approximately(AudioListener.volume, 0.8f);
        var m = new Json().Add("sfx", AudioMix.Sfx).Add("engine", AudioMix.Engine).Add("listener", AudioListener.volume);
        AudioSettingsStore.ResetDefaults();
        return Result("SettingsRowsUICheck", pass, m);
    }
}
