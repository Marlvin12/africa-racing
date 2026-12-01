// PerfLog (PERF2) — frame-time recorder for the built player. While a race is running it records every frame's
// unscaled time, the time spent in the fixed-update loop (physics + FixedUpdate scripts) and its step count, the
// FrameTimingManager CPU / GPU split and GC activity. One "[PERF]" line per race goes to Player.log and to
// <persistentDataPath>/perf.log when the race ends, the scene changes or the app quits.
// Also re-applies the render-height cap when the screen size changes.
// Command line (measurement runs): -perfAuto Scene1,Scene2  -perfSeconds 40  -gfx low|medium|high  -renderHeight 1200
//   -perfAuto loads each scene, puts the player car on the AI brain, records, then quits.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.SceneManagement;

public class PerfLog : MonoBehaviour
{
    static PerfLog inst;
    static long fixedTicks; static int fixedSteps; static long fixedStart;

    readonly List<float> dts = new List<float>(16384), fixedMs = new List<float>(16384), gpuMs = new List<float>(16384),
                         cpuMs = new List<float>(16384), rtMs = new List<float>(16384);
    readonly List<int> steps = new List<int>(16384);
    readonly FrameTiming[] ft = new FrameTiming[1];
    ProfilerRecorder gcAlloc;
    RaceManager rm; float nextFind; int lastW, lastH; int gc0; long gcBytes; string scene = ""; string runTag = "";
    string[] autoScenes; float autoSeconds = 40f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (inst) return;
        var go = new GameObject("PerfLog"); DontDestroyOnLoad(go); go.hideFlags = HideFlags.HideInHierarchy;
        inst = go.AddComponent<PerfLog>();
    }

    void Awake()
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            string v = i + 1 < args.Length ? args[i + 1] : "";
            if (args[i] == "-gfx") GameSettings.QualityOverride = v == "low" ? 0 : v == "medium" ? 1 : v == "high" ? 2 : -1;
            else if (args[i] == "-renderHeight" && int.TryParse(v, out int h)) GameSettings.RenderHeightOverride = h;
            else if (args[i] == "-perfSeconds" && float.TryParse(v, out float s)) autoSeconds = s;
            else if (args[i] == "-perfTag") runTag = v;
            else if (args[i] == "-perfAuto" && v.Length > 0) autoScenes = v.Split(',');
        }
        HookFixedLoop();
        gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        SceneManager.sceneUnloaded += s => Flush("sceneUnloaded");
        Application.quitting += () => Flush("quit");
    }

    void Start()
    {
        GameSettings.Apply();
        if (autoScenes != null) StartCoroutine(Auto());
    }

    // Two player-loop systems around the engine's FixedUpdate phase: its total time per rendered frame and step count.
    static void HookFixedLoop()
    {
        var loop = PlayerLoop.GetCurrentPlayerLoop();
        var subs = loop.subSystemList;
        for (int i = 0; i < subs.Length; i++)
        {
            if (subs[i].type != typeof(UnityEngine.PlayerLoop.FixedUpdate)) continue;
            var inner = new List<PlayerLoopSystem>(subs[i].subSystemList ?? new PlayerLoopSystem[0]);
            if (inner.Count > 0 && inner[0].type == typeof(PerfLog)) return;
            inner.Insert(0, new PlayerLoopSystem { type = typeof(PerfLog), updateDelegate = () => fixedStart = System.Diagnostics.Stopwatch.GetTimestamp() });
            inner.Add(new PlayerLoopSystem { type = typeof(PerfLog), updateDelegate = () => { fixedTicks += System.Diagnostics.Stopwatch.GetTimestamp() - fixedStart; fixedSteps++; } });
            subs[i].subSystemList = inner.ToArray();
        }
        loop.subSystemList = subs;
        PlayerLoop.SetPlayerLoop(loop);
    }

    void Update()
    {
        if (Screen.width != lastW || Screen.height != lastH) { lastW = Screen.width; lastH = Screen.height; GameSettings.ApplyRenderScale(); }
        float fms = fixedTicks * 1000f / System.Diagnostics.Stopwatch.Frequency; int st = fixedSteps;
        fixedTicks = 0; fixedSteps = 0;
        if (!rm && Time.unscaledTime >= nextFind) { nextFind = Time.unscaledTime + 1f; rm = FindFirstObjectByType<RaceManager>(); }
        bool running = rm && rm.State == RaceState.Running && !rm.Paused && Time.timeScale > 0f;
        if (!running) { if (dts.Count > 0 && rm && rm.State == RaceState.Finished) Flush("raceEnd"); return; }
        if (dts.Count == 0) { gc0 = GC.CollectionCount(0); gcBytes = 0; scene = SceneManager.GetActiveScene().name; }
        if (dts.Count >= 400000) return;
        dts.Add(Time.unscaledDeltaTime * 1000f); fixedMs.Add(fms); steps.Add(st);
        if (gcAlloc.Valid) gcBytes += gcAlloc.LastValue;
        FrameTimingManager.CaptureFrameTimings();
        if (FrameTimingManager.GetLatestTimings(1, ft) > 0)
        { gpuMs.Add((float)ft[0].gpuFrameTime); cpuMs.Add((float)ft[0].cpuMainThreadFrameTime); rtMs.Add((float)ft[0].cpuRenderThreadFrameTime); }
    }

    static float Pct(List<float> sorted, float p) => sorted.Count == 0 ? 0f : sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * p))];
    static string Dist(List<float> v)
    {
        if (v.Count == 0) return "n/a";
        var o = new List<float>(v); o.Sort();
        return $"{Pct(o, 0.5f):F1}/{Pct(o, 0.95f):F1}/{Pct(o, 0.99f):F1}/{o[o.Count - 1]:F1}";
    }

    void Flush(string why)
    {
        if (dts.Count < 60) { Clear(); return; }
        float total = 0f; int h25 = 0, h33 = 0, h50 = 0, h100 = 0, maxSteps = 0; float hitchFixed = 0f; long stepSum = 0;
        for (int i = 0; i < dts.Count; i++)
        {
            float d = dts[i]; total += d; stepSum += steps[i]; if (steps[i] > maxSteps) maxSteps = steps[i];
            if (d > 25f) h25++; if (d > 33.4f) { h33++; hitchFixed += fixedMs[i]; } if (d > 50f) h50++; if (d > 100f) h100++;
        }
        var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        float rs = rp ? rp.renderScale : 1f;
        var sb = new StringBuilder(512);
        sb.Append("[PERF] ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append(" scene=").Append(scene);
        if (runTag.Length > 0) sb.Append(" tag=").Append(runTag);
        sb.Append(" why=").Append(why)
          .Append(" preset=").Append(GameSettings.QualityNames[GameSettings.EffectiveQuality]).Append(" level=").Append(QualitySettings.names[QualitySettings.GetQualityLevel()])
          .Append($" screen={Screen.width}x{Screen.height} renderScale={rs:F2} render={Mathf.RoundToInt(Screen.width * rs)}x{Mathf.RoundToInt(Screen.height * rs)}")
          .Append($" vsync={QualitySettings.vSyncCount} hz={Screen.currentResolution.refreshRateRatio.value:F0} battery={SystemInfo.batteryStatus}")
          .Append($" frames={dts.Count} seconds={total / 1000f:F1} avgFps={dts.Count * 1000f / total:F1}")
          .Append(" frameMs(p50/p95/p99/max)=").Append(Dist(dts))
          .Append($" hitches>25ms={h25} >33ms={h33} >50ms={h50} >100ms={h100} hitchPerSec>33={h33 * 1000f / total:F2}")
          .Append(" fixedLoopMs=").Append(Dist(fixedMs)).Append($" stepsAvg={stepSum / (float)dts.Count:F2} stepsMax={maxSteps}")
          .Append($" fixedMsInHitches={(h33 > 0 ? hitchFixed / h33 : 0f):F1}")
          .Append(" cpuMainMs=").Append(Dist(cpuMs)).Append(" renderThreadMs=").Append(Dist(rtMs)).Append(" gpuMs=").Append(Dist(gpuMs))
          .Append($" gcCollections={GC.CollectionCount(0) - gc0} gcAllocKBperFrame={gcBytes / 1024f / dts.Count:F1}")
          .Append(" gpu=").Append(SystemInfo.graphicsDeviceName);
        string line = sb.ToString();
        Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", line);
        try { File.AppendAllText(Path.Combine(Application.persistentDataPath, "perf.log"), line + "\n"); } catch (Exception) { }
        Clear();
    }

    void Clear() { dts.Clear(); fixedMs.Clear(); steps.Clear(); gpuMs.Clear(); cpuMs.Clear(); rtMs.Clear(); }

    IEnumerator Auto()
    {
        foreach (var s in autoScenes)
        {
            SceneManager.LoadScene(s);
            yield return null;
            float t = 0f; RaceManager m = null;
            while (t < 20f && !(m = FindFirstObjectByType<RaceManager>())) { t += Time.unscaledDeltaTime; yield return null; }
            if (!m) continue;
            yield return new WaitForSecondsRealtime(1.5f);
            if (m.car)
            {
                var auto = m.car.gameObject.AddComponent<AIDriver>();
                auto.profile = AIDriverProfile.PlayerBrain(); auto.line = FindFirstObjectByType<RacingLine>(); auto.manager = m;
            }
            yield return new WaitForSecondsRealtime(0.2f);
            m.StartRace();
            t = 0f; while (m && m.State != RaceState.Running && t < 30f) { t += Time.unscaledDeltaTime; yield return null; }
            yield return new WaitForSecondsRealtime(5f);       // pack leaves the grid; shaders and textures warm
            Clear();
            yield return new WaitForSecondsRealtime(autoSeconds);
            Flush("auto");
        }
        Application.Quit();
    }
}
