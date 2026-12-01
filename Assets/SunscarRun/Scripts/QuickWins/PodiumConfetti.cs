using UnityEngine;
using UnityEngine.UI;

// D7 quick win 5: podium confetti in the flag colours (UI_POLISH_PLAN §4.11 calls for it; it was never built). A pool of
// `count` uGUI flakes on its own overlay canvas (sorting order 10, above the results). Fires once per scene, `delay` s
// after the results first show, when ConfettiRule says so (podium in a race; new best / new medal in Time Trial and Drift).
// Simulated in unscaled time: gravity, air drag, a side-to-side flutter and spin. No allocation after Awake.
// B16 (A119): drawn by one ConfettiMesh graphic (one quad per flake) instead of 140 Image GameObjects: GC 560-750 B/frame
// from the per-Image canvas rebuilds → 0.
public class PodiumConfetti : MonoBehaviour
{
    public RaceManager loop;
    public int count = 140;
    public float lifetime = 3.8f, delay = 0.35f, gravity = 900f, drag = 1.6f;

    ConfettiMesh mesh;
    Vector2[] p;
    Color32[] baseCol;
    Vector2[] vel;
    float[] spin, phase, born;
    bool[] live;
    bool armed = true;
    float fireAt = -1f, startedAt = -1f;
    Vector2 size;

    public bool Fired { get; private set; }
    public int ActiveCount { get; private set; }

    public static PodiumConfetti Create(Transform parent, RaceManager loop)
    {
        var canvas = UIKit.CreateCanvas(parent, "Confetti Canvas", 10);
        canvas.GetComponent<GraphicRaycaster>().enabled = false;
        var c = canvas.gameObject.AddComponent<PodiumConfetti>();
        c.loop = loop;
        // AddComponent ran OnEnable before loop was set, so it never subscribed: the podium burst never fired (R10).
        if (loop && c.isActiveAndEnabled) loop.StateChanged += c.OnState;
        return c;
    }

    void Awake()
    {
        var rt = (RectTransform)transform;
        Color[] cols = { Palette.ZimGreen, Palette.ZimYellow, Palette.ZimRed, Palette.ZimBlack, PaletteUI.Amber, PaletteUI.Text };
        float[] weight = { 0.24f, 0.24f, 0.22f, 0.08f, 0.12f, 0.10f };
        vel = new Vector2[count]; p = new Vector2[count]; baseCol = new Color32[count]; live = new bool[count];
        spin = new float[count]; phase = new float[count]; born = new float[count];
        var go = new GameObject("Confetti Mesh", typeof(RectTransform));
        var mrt = (RectTransform)go.transform;
        mrt.SetParent(rt, false);
        mrt.anchorMin = Vector2.zero; mrt.anchorMax = Vector2.one; mrt.pivot = Vector2.zero; mrt.offsetMin = mrt.offsetMax = Vector2.zero;
        mesh = go.AddComponent<ConfettiMesh>();
        mesh.raycastTarget = false;
        mesh.count = count;
        mesh.pos = p; mesh.half = new Vector2[count]; mesh.angle = new float[count]; mesh.flutter = new float[count]; mesh.cols = new Color32[count];
        for (int i = 0; i < count; i++)
        {
            float pick = Random.value, acc = 0f; int k = 0;
            for (; k < cols.Length - 1; k++) { acc += weight[k]; if (pick <= acc) break; }
            mesh.half[i] = new Vector2(Random.Range(9f, 14f), Random.Range(16f, 24f)) * 0.5f;
            baseCol[i] = cols[k];
            mesh.cols[i] = new Color32(0, 0, 0, 0);
        }
        go.SetActive(false);
    }

    void OnEnable() { if (loop) loop.StateChanged += OnState; }
    void OnDisable() { if (loop) loop.StateChanged -= OnState; }

    void OnState(RaceState s)
    {
        if (!armed || s != RaceState.Finished || loop.Paused) return;
        armed = false;
        bool circuit = loop.mode == RaceMode.CircuitRace;
        int p = loop.PlayerRacer ? loop.PlayerRacer.FinishPosition : 0;
        if (ConfettiRule.ShouldFire(circuit, p, loop.podiumPlaces, loop.NewBest, loop.NewMedal)) fireAt = Time.unscaledTime + delay;
    }

    /// <summary>Starts a burst now (also used by the tests).</summary>
    public void Burst()
    {
        var rt = (RectTransform)transform;
        size = rt.rect.size;
        if (size.x < 1f) size = new Vector2(1920f, 1080f);
        startedAt = Time.unscaledTime; Fired = true;
        for (int i = 0; i < count; i++)
        {
            // two cannons at the top corners plus a curtain across the top
            Vector2 p; Vector2 v;
            int lane = i % 3;
            if (lane == 0) { p = new Vector2(-20f, size.y * 0.72f); v = new Vector2(Random.Range(500f, 1100f), Random.Range(300f, 900f)); }
            else if (lane == 1) { p = new Vector2(size.x + 20f, size.y * 0.72f); v = new Vector2(-Random.Range(500f, 1100f), Random.Range(300f, 900f)); }
            else { p = new Vector2(Random.Range(0f, size.x), size.y + Random.Range(10f, 220f)); v = new Vector2(Random.Range(-60f, 60f), -Random.Range(40f, 160f)); }
            this.p[i] = p;
            mesh.angle[i] = Random.Range(0f, 360f); mesh.flutter[i] = 1f;
            vel[i] = v; spin[i] = Random.Range(-540f, 540f); phase[i] = Random.Range(0f, 6.28f);
            born[i] = startedAt + (lane == 2 ? Random.Range(0f, 0.5f) : Random.Range(0f, 0.12f));
            mesh.cols[i] = new Color32(0, 0, 0, 0);   // shown once born
            live[i] = true;
        }
        mesh.gameObject.SetActive(true);
        mesh.SetVerticesDirty();
        UISfx.Play(UISfx.Cue.WhooshShort, 0.6f);
    }

    void Update()
    {
        if (fireAt > 0f && Time.unscaledTime >= fireAt) { fireAt = -1f; Burst(); }
        if (startedAt < 0f) return;
        float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        int alive = 0;
        var mc = mesh.cols;
        for (int i = 0; i < count; i++)
        {
            if (!live[i]) continue;
            float age = now - born[i];
            if (age < 0f) { alive++; continue; }   // waiting to drop (curtain lane): counts as alive, not drawn yet
            if (age > lifetime || p[i].y < -40f) { live[i] = false; mc[i].a = 0; continue; }
            alive++;
            var v = vel[i];
            v.y -= gravity * 0.35f * dt;              // paper falls slowly: gravity is mostly cancelled by drag
            v *= 1f - Mathf.Clamp01(drag * dt);
            vel[i] = v;
            float sway = Mathf.Sin(age * 6f + phase[i]) * 90f;
            p[i] += new Vector2(v.x + sway, v.y) * dt;
            mesh.angle[i] = spin[i] * age;
            mesh.flutter[i] = Mathf.Max(0.12f, Mathf.Abs(Mathf.Cos(Mathf.Sin(age * 9f + phase[i]) * 70f * Mathf.Deg2Rad * 1.25f)));
            var c = baseCol[i];
            if (age > lifetime - 0.6f) c.a = (byte)(255f * Mathf.Clamp01((lifetime - age) / 0.6f));
            mc[i] = c;
        }
        ActiveCount = alive;
        mesh.SetVerticesDirty();
        if (alive == 0 && now - startedAt > 0.6f) { startedAt = -1f; mesh.gameObject.SetActive(false); }
    }
}
