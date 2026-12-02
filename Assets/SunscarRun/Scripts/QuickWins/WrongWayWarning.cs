using TMPro;
using UnityEngine;

// D7 quick win 1: WRONG WAY banner (UI_POLISH_PLAN §4.9: Redline H1 on a glass chip at (0, 160) from the centre, 3 Hz
// blink). Rules in WrongWayDetector (QuickWinRules.cs). Runs only while Running and not paused; resets otherwise.
// The logic sits on its own object so it keeps running while the chip is hidden. No per-frame allocation.
public class WrongWayWarning : MonoBehaviour
{
    public RaceManager loop;
    public CarController car;
    public TrackPath path;
    /// <summary>Set by a mode that must never show the banner (the planned Spin Arena bowl has no direction).</summary>
    public bool suppressed;
    public readonly WrongWayDetector Detector = new WrongWayDetector();

    GameObject chip;
    TMP_Text label;
    int hint = -1;

    /// <summary>The banner is on screen.</summary>
    public bool Showing => chip && chip.activeSelf;
    /// <summary>Last heading · tangent dot (tests).</summary>
    public float HeadingDot { get; private set; }

    public static WrongWayWarning Create(Transform canvas, RaceManager loop, CarController car, TrackPath path)
    {
        // R-F1: top slot y 186-298 (the call-out slot), clear of the y 300-620 vanishing-point band (BP P1-5).
        var plate = UIShapes.Glass(canvas, "Wrong Way", new Vector2(0.5f, 1f), new Vector2(0f, -186f), new Vector2(560f, 112f), 0.82f);
        UIShapes.Img(plate.transform, "Rail", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(560f, 4f), PaletteUI.Redline);
        var a = UIShapes.RT(plate.transform, "Label", new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(540f, 70f));
        var label = UIShapes.Text(a, "WRONG WAY", UITheme.Role.H1, TextAlignmentOptions.Center, PaletteUI.Redline);
        var b = UIShapes.RT(plate.transform, "Sub", new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(540f, 24f));
        UIShapes.Text(b, "TURN AROUND", UITheme.Role.Caption, TextAlignmentOptions.Center, PaletteUI.TextDim);
        plate.gameObject.SetActive(false);

        var host = new GameObject("Wrong Way Logic");
        host.transform.SetParent(canvas, false);
        var w = host.AddComponent<WrongWayWarning>();
        w.loop = loop; w.car = car; w.path = path; w.chip = plate.gameObject; w.label = label;
        return w;
    }

    void Update()
    {
        if (!loop || !car || !path || !chip) return;
        bool live = loop.State == RaceState.Running && !loop.Paused && !suppressed;
        if (!live) { if (Detector.Showing) Detector.Reset(); if (chip.activeSelf) chip.SetActive(false); return; }
        float d = path.Project(car.transform.position, ref hint);
        Vector3 fwd = car.transform.forward; fwd.y = 0f;
        HeadingDot = fwd.sqrMagnitude > 1e-4f ? Vector3.Dot(fwd.normalized, path.TangentAt(d)) : 1f;
        bool was = Detector.Showing;
        bool on = Detector.Step(Time.deltaTime, car.Speed, HeadingDot);
        if (on != chip.activeSelf) chip.SetActive(on);
        if (on && !was) { UISfx.Play(UISfx.Cue.Error); UITween.Punch(chip.transform, 1.12f, 0.2f); }
        if (on) label.alpha = Mathf.Repeat(Time.unscaledTime * 3f, 1f) < 0.6f ? 1f : 0.35f;
    }
}
