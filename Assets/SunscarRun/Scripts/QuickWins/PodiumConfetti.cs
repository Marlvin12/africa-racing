using UnityEngine;
using UnityEngine.UI;

// D7 quick win 5: podium confetti in the flag colours (UI_POLISH_PLAN §4.11 calls for it; it was never built). A pool of
// `count` uGUI flakes on its own overlay canvas (sorting order 10, above the results). Fires once per scene, `delay` s
// after the results first show, when ConfettiRule says so (podium in a race; new best / new medal in Time Trial and Drift).
// Simulated in unscaled time: gravity, air drag, a side-to-side flutter and spin. No allocation after Awake.
public class PodiumConfetti : MonoBehaviour
{
    public RaceManager loop;
    public int count = 140;
    public float lifetime = 3.8f, delay = 0.35f, gravity = 900f, drag = 1.6f;

    RectTransform[] flakes;
    Image[] imgs;
    Vector2[] vel;
    float[] spin, phase, born;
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
        return c;
    }

    void Awake()
    {
        var rt = (RectTransform)transform;
        Color[] cols = { Palette.ZimGreen, Palette.ZimYellow, Palette.ZimRed, Palette.ZimBlack, PaletteUI.Amber, PaletteUI.Text };
        float[] weight = { 0.24f, 0.24f, 0.22f, 0.08f, 0.12f, 0.10f };
        flakes = new RectTransform[count]; imgs = new Image[count]; vel = new Vector2[count];
        spin = new float[count]; phase = new float[count]; born = new float[count];
        for (int i = 0; i < count; i++)
        {
            float pick = Random.value, acc = 0f; int k = 0;
            for (; k < cols.Length - 1; k++) { acc += weight[k]; if (pick <= acc) break; }
            var img = UIShapes.Img(rt, "Flake", new Vector2(0f, 0f), Vector2.zero, new Vector2(Random.Range(9f, 14f), Random.Range(16f, 24f)), cols[k]);
            img.gameObject.SetActive(false);
            flakes[i] = img.rectTransform; imgs[i] = img;
        }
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
            flakes[i].anchoredPosition = p;
            flakes[i].localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            vel[i] = v; spin[i] = Random.Range(-540f, 540f); phase[i] = Random.Range(0f, 6.28f);
            born[i] = startedAt + (lane == 2 ? Random.Range(0f, 0.5f) : Random.Range(0f, 0.12f));
            imgs[i].gameObject.SetActive(true);
            var c = imgs[i].color; c.a = 1f; imgs[i].color = c;
        }
        UISfx.Play(UISfx.Cue.WhooshShort, 0.6f);
    }

    void Update()
    {
        if (fireAt > 0f && Time.unscaledTime >= fireAt) { fireAt = -1f; Burst(); }
        if (startedAt < 0f) return;
        float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        int alive = 0;
        for (int i = 0; i < count; i++)
        {
            if (!imgs[i].gameObject.activeSelf) continue;
            float age = now - born[i];
            if (age < 0f) continue;
            if (age > lifetime || flakes[i].anchoredPosition.y < -40f) { imgs[i].gameObject.SetActive(false); continue; }
            alive++;
            var v = vel[i];
            v.y -= gravity * 0.35f * dt;              // paper falls slowly: gravity is mostly cancelled by drag
            v *= 1f - Mathf.Clamp01(drag * dt);
            vel[i] = v;
            float sway = Mathf.Sin(age * 6f + phase[i]) * 90f;
            flakes[i].anchoredPosition += new Vector2(v.x + sway, v.y) * dt;
            flakes[i].localRotation = Quaternion.Euler(0f, Mathf.Sin(age * 9f + phase[i]) * 70f, spin[i] * age);
            if (age > lifetime - 0.6f) { var c = imgs[i].color; c.a = Mathf.Clamp01((lifetime - age) / 0.6f); imgs[i].color = c; }
        }
        ActiveCount = alive;
        if (alive == 0 && now - startedAt > 0.6f) startedAt = -1f;
    }
}
