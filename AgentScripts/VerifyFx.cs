// B16 car-FX capture states (Play mode). Each entry leaves the race running with the FX live so the caller can
// `capture game_view` straight after: Boost (nitro on a straight), Drift (handbrake slide on tar), Dust (verge run),
// Scrape (side-swipe along a barrier), Cockpit (cockpit cam at speed), Confetti (results + burst). FxGC measures GC per
// frame with every car's FX on vs off. Nothing here is game code.
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

public static class VerifyFx
{
    static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    static async Task Wait(float s, System.Action tick = null)
    {
        float end = Time.time + s;
        while (Time.time < end) { tick?.Invoke(); await Task.Delay(5); }
    }

    static async Task<RaceManager> Running(string scene)
    {
        var rm = Object.FindFirstObjectByType<RaceManager>();
        if (scene != null && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != scene) rm = null;
        if (!rm || rm.State != RaceState.Running)
        {
            GameSession.Difficulty = Difficulty.Medium; GameSession.Mode = RaceMode.CircuitRace;
            if (scene != null) UnityEngine.SceneManagement.SceneManager.LoadScene(scene);
            else rm.Restart();
            await Task.Delay(400); await Wait(1.3f);
            rm = Object.FindFirstObjectByType<RaceManager>();
            rm.StartRace();
            while (rm.State == RaceState.Countdown) await Task.Delay(10);
        }
        var ai = rm.car.GetComponent<AIDriver>(); if (ai) Object.Destroy(ai);
        HidePanel();
        return rm;
    }

    static void HidePanel()
    {
        var hud = Object.FindFirstObjectByType<RaceHUD>();
        var pf = typeof(RaceHUD).GetField("panel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (hud && pf?.GetValue(hud) is GameObject pg && pg.activeSelf) pg.SetActive(false);
    }

    // pure pursuit on the TrackPath centreline + lateral offset
    static void Steer(CarController c, TrackPath path, float lateral, float throttle, bool hb = false, float steerAdd = 0f)
    {
        float s = path.Project(c.transform.position);
        float look = Mathf.Max(8f, c.Speed * 0.6f);
        float t = path.Wrap(s + look);
        Vector3 target = path.PointAt(t) + path.RightAt(t) * lateral;
        Vector3 to = target - c.transform.position; to.y = 0f;
        Vector3 f = c.transform.forward; f.y = 0f;
        float ang = Vector3.SignedAngle(f, to, Vector3.up);
        c.useExternalInput = true; c.InputEnabled = true;
        c.externalThrottle = throttle; c.externalSteer = Mathf.Clamp(ang / 25f + steerAdd, -1f, 1f); c.externalHandbrake = hb;
    }

    static void Place(RaceManager rm, TrackPath path, float d, float lateral, float kmh)
    {
        float s = path.Wrap(path.Project(rm.checkpoints[0].transform.position) + d);
        var rot = Quaternion.LookRotation(path.TangentAt(s));
        rm.car.Teleport(path.PointAt(s) + path.RightAt(s) * lateral + Vector3.up * 0.4f, rot);
        rm.car.GetComponent<Rigidbody>().linearVelocity = path.TangentAt(s) * (kmh / 3.6f);
    }

    static string Ok(string check, CarController c, string extra = "") =>
        $"{{\"check\":\"{check}\",\"pass\":true,\"metrics\":{{\"kmh\":{F(c.SpeedKmh)}{extra}}}}}";

    public static async Task<string> Boost(string scene, float d, float seconds = 2.2f)
    {
        var rm = await Running(scene); var path = Object.FindFirstObjectByType<TrackPath>(); var c = rm.car;
        Place(rm, path, d, 0f, 120f);
        await Wait(seconds, () => { c.Nitro.SetTank(1f); c.Nitro.externalNitro = true; Steer(c, path, 0f, 1f); });
        return Ok("Boost", c, $",\"boost\":{F(c.Nitro.Boost01)},\"active\":{(c.Nitro.Active ? "true" : "false")}");
    }

    public static async Task<string> Drift(string scene, float d, float lateral = 0f, float kmh = 95f, float slide = 0.7f, float post = 0.35f)
    {
        var rm = await Running(scene); var path = Object.FindFirstObjectByType<TrackPath>(); var c = rm.car;
        Place(rm, path, d, lateral, kmh);
        await Wait(0.6f, () => Steer(c, path, lateral, 0.8f));
        await Wait(slide, () => Steer(c, path, lateral, 0.9f, true, 0.7f));
        var fx = c.GetComponent<TyreFX>();
        if (post > 0f) await Wait(post, () => Steer(c, path, lateral, 1f, false, -0.6f));
        return Ok("Drift", c, $",\"skidding\":{fx.SkiddingWheels},\"smokeRate\":{F(fx.SmokeRate)},\"quads\":{SkidmarkManager.Instance.QuadsAdded}");
    }

    public static async Task<string> Dust(string scene, float d, float lateral, float seconds = 2.5f)
    {
        var rm = await Running(scene); var path = Object.FindFirstObjectByType<TrackPath>(); var c = rm.car;
        Place(rm, path, d, lateral, 110f);
        await Wait(seconds, () => Steer(c, path, lateral, 1f));
        var s = c.LastSurface;
        return Ok("Dust", c, $",\"surface\":\"{(s ? s.name : "none")}\",\"kicksDust\":{(s && s.kicksDust ? "true" : "false")},\"dustAlive\":{(c.dust ? c.dust.particleCount : -1)}");
    }

    // side-swipe: parallel to the right-hand barrier 1.3 m off it at ~90 km/h, steered into it; capture while scraping
    public static async Task<string> Scrape(string scene, float d, float kmh = 90f, float seconds = 0.5f)
    {
        var rm = await Running(scene); var path = Object.FindFirstObjectByType<TrackPath>(); var c = rm.car;
        var fx = c.GetComponent<ImpactFX>(); int s0 = fx.SparksEmitted;
        float s = path.Wrap(path.Project(rm.checkpoints[0].transform.position) + d);
        Vector3 p = path.PointAt(s) + Vector3.up * 0.7f, right = path.RightAt(s), fwd = path.TangentAt(s);
        RaycastHit wall = default; bool found = false;
        foreach (var h in Physics.RaycastAll(p, right, 40f).OrderBy(h => h.distance))
            if (!h.collider.attachedRigidbody && Mathf.Abs(h.normal.y) < 0.6f) { wall = h; found = true; break; }
        if (!found) return "{\"check\":\"Scrape\",\"pass\":false,\"note\":\"no wall\"}";
        Vector3 start = wall.point - right * 1.4f; start.y = path.PointAt(s).y + 0.4f;
        c.Teleport(start, Quaternion.LookRotation(Quaternion.AngleAxis(6f, Vector3.up) * fwd));
        var rb = c.GetComponent<Rigidbody>(); rb.linearVelocity = fwd * (kmh / 3.6f) + right * 3f;
        await Wait(seconds, () => { c.useExternalInput = true; c.InputEnabled = true; c.externalThrottle = 1f; c.externalSteer = 0.35f; c.externalHandbrake = false; });
        return Ok("Scrape", c, $",\"sparks\":{fx.SparksEmitted - s0},\"wall\":\"{wall.collider.name}\"");
    }

    public static async Task<string> Cockpit(string scene, float d, float seconds = 3f)
    {
        var rm = await Running(scene); var path = Object.FindFirstObjectByType<TrackPath>(); var c = rm.car;
        Object.FindFirstObjectByType<CameraController>().Set(CameraView.Cockpit, false);
        Place(rm, path, d, 0f, 110f);
        await Wait(seconds, () => Steer(c, path, 0f, 1f));
        return Ok("Cockpit", c);
    }

    public static string Chase()
    {
        Object.FindFirstObjectByType<CameraController>().Set(CameraView.Chase, true);
        return "{\"check\":\"Chase\",\"pass\":true}";
    }

    // GC per frame while racing (autopilot pack), every car's FX components on vs off (8 blocks each); also counts
    // the live particle systems / particles for the caps.
    public static async Task<string> FxGC(int frames = 240)
    {
        var rm = Object.FindFirstObjectByType<RaceManager>();
        if (!rm || rm.State != RaceState.Running)
        {
            GameSession.Difficulty = Difficulty.Medium; rm.Restart(); await Task.Delay(400); await Wait(1.3f);
            rm = Object.FindFirstObjectByType<RaceManager>();
            var auto = rm.car.gameObject.AddComponent<AIDriver>();
            auto.profile = AIDriverProfile.PlayerBrain(); auto.line = Object.FindFirstObjectByType<RacingLine>(); auto.manager = rm;
            await Wait(0.1f); rm.StartRace();
            while (rm.State == RaceState.Countdown) await Task.Delay(10);
            await Wait(3f);
        }
        var comps = Object.FindObjectsByType<TyreFX>(FindObjectsSortMode.None).Cast<Behaviour>()
            .Concat(Object.FindObjectsByType<ImpactFX>(FindObjectsSortMode.None)).ToList();
        using var rec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", 4);
        long on = 0, off = 0; int nOn = 0, nOff = 0, last = Time.frameCount, k = 0;
        while (nOn + nOff < frames)
        {
            await Task.Delay(1);
            if (Time.frameCount == last) continue;
            last = Time.frameCount;
            bool blockOn = (k / 15) % 2 == 0; int inBlk = k % 15; k++;
            foreach (var b in comps) b.enabled = blockOn;
            if (inBlk < 3) continue;
            if (blockOn) { on += rec.LastValue; nOn++; } else { off += rec.LastValue; nOff++; }
        }
        foreach (var b in comps) b.enabled = true;
        int systems = 0, particles = 0;
        foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) { systems++; particles += ps.particleCount; }
        float gOn = nOn > 0 ? on / (float)nOn : -1, gOff = nOff > 0 ? off / (float)nOff : -1;
        return $"{{\"check\":\"FxGC\",\"pass\":{(gOn - gOff <= 64 ? "true" : "false")},\"metrics\":{{\"gcOn\":{F(gOn)},\"gcOff\":{F(gOff)},\"delta\":{F(gOn - gOff)},\"systems\":{systems},\"particles\":{particles}}}}}";
    }

    // Frame time with every car's particle renderers on vs off (alternating 20-frame blocks, autopilot race running).
    public static async Task<string> FrameAB(int frames = 400)
    {
        var rm = Object.FindFirstObjectByType<RaceManager>();
        if (!rm || rm.State != RaceState.Running)
        {
            GameSession.Difficulty = Difficulty.Medium; rm.Restart(); await Task.Delay(400); await Wait(1.3f);
            rm = Object.FindFirstObjectByType<RaceManager>();
            var auto = rm.car.gameObject.AddComponent<AIDriver>();
            auto.profile = AIDriverProfile.PlayerBrain(); auto.line = Object.FindFirstObjectByType<RacingLine>(); auto.manager = rm;
            await Wait(0.1f); rm.StartRace();
            while (rm.State == RaceState.Countdown) await Task.Delay(10);
            await Wait(3f);
        }
        var rs = Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).SelectMany(c => c.GetComponentsInChildren<ParticleSystemRenderer>()).ToList();
        var on = new System.Collections.Generic.List<float>(); var off = new System.Collections.Generic.List<float>();
        int last = Time.frameCount, k = 0;
        while (on.Count + off.Count < frames)
        {
            await Task.Delay(1);
            if (Time.frameCount == last) continue;
            last = Time.frameCount;
            bool blockOn = (k / 20) % 2 == 0; int inBlk = k % 20; k++;
            foreach (var r in rs) r.enabled = blockOn;
            if (inBlk < 3) continue;
            (blockOn ? on : off).Add(Time.unscaledDeltaTime * 1000f);
        }
        foreach (var r in rs) r.enabled = true;
        float P95(System.Collections.Generic.List<float> l) { var o = l.OrderBy(x => x).ToList(); return o[(int)(o.Count * 0.95f)]; }
        int parts = Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Sum(p => p.particleCount);
        return $"{{\"check\":\"FrameAB\",\"pass\":true,\"metrics\":{{\"meanOn\":{F(on.Average())},\"p95On\":{F(P95(on))},\"meanOff\":{F(off.Average())},\"p95Off\":{F(P95(off))},\"renderers\":{rs.Count},\"particles\":{parts},\"scene\":\"{rm.gameObject.scene.name}\"}}}}";
    }
}
