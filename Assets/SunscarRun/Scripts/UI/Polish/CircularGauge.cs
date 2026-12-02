// CircularGauge — the speedometer/tachometer cluster from the mobile reference, made "real car" grade:
//   * outer SPEED arc (blue gradient, 270° sweep from 225° to -45°) on a dim track ring
//   * inner TACH arc (white, thin) with a red redline segment from redline01 to 1, flashing above shiftAt01
//   * major/minor tick marks + numerals (km/h, every 40) generated once
//   * needle (white, amber tip) following SPEED with a critically-damped spring (PH1/P002: GaugeNeedle, exact closed-form
//     step, so a slow frame / hitch / rewind can no longer make it spin; see GaugeNeedle.cs)
//   * centre: speed digits (Number role, monospaced), "KM/H", gear letter in a small amber ring in the bottom gap
// Drive it with Set(speedKmh, rpm01, gear). ArcFill / TachFill are exposed for tests (RaceHUD.RpmBarFill should
// return TachFill so the existing Verify.cs check |fill - Rpm01| stays valid).
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CircularGauge : MonoBehaviour
{
    public float maxSpeedKmh = 300f;
    [Range(0f, 1f)] public float redline01 = 0.85f;
    [Range(0f, 1f)] public float shiftAt01 = 0.95f;
    public const float Sweep = 270f;            // degrees of arc
    const float StartDeg = 225f;                // 0 km/h at lower-left (clock 7:30), max at lower-right (4:30)

    Image speedTrack, speedArc, tachTrack, tachArc, redArc, needle, gearRing;
    TMP_Text speedText, unitText, gearText;
    public const float GearRingD = 80f;
    RectTransform needlePivot;
    GaugeNeedle needleSpring;   // PH1/P002 (was an explicit Euler spring: unstable for frames > 46 ms)
    int shownSpeed = -1, shownGear = int.MinValue;

    public float ArcFill { get; private set; }
    public float TachFill { get; private set; }
    public string GearText => gearText ? gearText.text : "";
    public string SpeedText => speedText ? speedText.text : "";
    /// <summary>Needle angle (math degrees, 225 = 0 km/h .. -45 = max). Tests.</summary>
    public float NeedleDeg => needleSpring.Value;
    /// <summary>Puts the needle on a speed at once (race start, reset to track). Never needed for stability.</summary>
    public void SnapNeedle(float speedKmh) => needleSpring.Snap(StartDeg - Mathf.Clamp01(speedKmh / maxSpeedKmh) * Sweep);

    /// <summary>Builds the gauge of <paramref name="diameter"/> px (HUD: 300) inside a round glass backplate.</summary>
    public static CircularGauge Create(Transform parent, Vector2 anchor, Vector2 pos, float diameter = 300f, float maxKmh = 300f)
    {
        var root = UIShapes.RT(parent, "Speedo", anchor, pos, new Vector2(diameter, diameter));
        var g = root.gameObject.AddComponent<CircularGauge>();
        g.maxSpeedKmh = maxKmh;
        g.Build(root, diameter);
        return g;
    }

    Image Arc(Transform p, string name, float size, Color c, bool thin)
    {
        var img = UIShapes.Img(p, name, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), c, UIShapes.Ring(thin));
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Radial360;
        img.fillOrigin = (int)Image.Origin360.Bottom;
        img.fillClockwise = true;
        // Radial360 from Bottom clockwise; rotate so fill starts at StartDeg (lower-left) — bottom is 270° in math angles,
        // clockwise in screen space; the arc's start sits 45° clockwise of bottom => rotate the image by -45° (z).
        img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
        img.fillAmount = 0f;
        return img;
    }

    void Build(RectTransform root, float d)
    {
        // backplate: round glass + subtle inner shadow ring
        var back = UIShapes.Img(root, "Back", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d, d), PaletteUI.A(PaletteUI.Glass, 0.72f), UIKit.Circle());
        UIShapes.Img(back.transform, "Rim", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d, d), PaletteUI.A(PaletteUI.GlassEdge, 0.10f), UIShapes.Ring(true));

        float so = d - 16f, ti = d - 64f;
        speedTrack = Arc(root, "Speed Track", so, PaletteUI.A(PaletteUI.Text, 0.12f), false); speedTrack.fillAmount = Sweep / 360f;
        speedArc = Arc(root, "Speed Arc", so, PaletteUI.SpeedArc, false);
        tachTrack = Arc(root, "Tach Track", ti, PaletteUI.A(PaletteUI.Text, 0.10f), true); tachTrack.fillAmount = Sweep / 360f;
        redArc = Arc(root, "Redline", ti, PaletteUI.A(PaletteUI.Redline, 0.55f), true);
        // redline segment: a second filled ring rotated to start at redline01
        redArc.fillAmount = (1f - redline01) * Sweep / 360f;
        redArc.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f - redline01 * Sweep);
        tachArc = Arc(root, "Tach Arc", ti, PaletteUI.TachArc, true);

        // ticks + numerals every 20 km/h (major every 40 with a number)
        for (int kmh = 0; kmh <= maxSpeedKmh + 0.1f; kmh += 20)
        {
            float t = kmh / maxSpeedKmh;
            float deg = StartDeg - t * Sweep;                         // math angle (CCW from +x)
            bool major = kmh % 40 == 0;
            float r = so * 0.5f - 22f;
            var dir = new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));
            var tick = UIShapes.Img(root, "Tick " + kmh, new Vector2(0.5f, 0.5f), dir * r, new Vector2(major ? 3f : 2f, major ? 14f : 8f),
                                    PaletteUI.A(PaletteUI.Text, major ? 0.8f : 0.4f));
            tick.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            tick.rectTransform.localRotation = Quaternion.Euler(0f, 0f, deg - 90f);
            if (major && kmh > 0 && kmh < maxSpeedKmh)
            {
                var nrt = UIShapes.RT(root, "Num " + kmh, new Vector2(0.5f, 0.5f), dir * (r - 26f), new Vector2(48f, 24f));
                var n = UIShapes.Text(nrt, kmh.ToString(), UITheme.Role.Caption, TextAlignmentOptions.Center, PaletteUI.TextDim);
                n.characterSpacing = 0f;   // F2 (BP P0-4): Caption 20 floor, no Micro in the HUD
            }
        }

        // needle: a 4 x (so/2 - 30) bar pivoting at the centre, amber tip
        needlePivot = UIShapes.RT(root, "Needle Pivot", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        float len = so * 0.5f - 30f;
        needle = UIShapes.Img(needlePivot, "Needle", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, len), PaletteUI.Text);
        needle.rectTransform.pivot = new Vector2(0.5f, 0f);
        UIShapes.Img(needle.transform, "Tip", new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(4f, 18f), PaletteUI.Amber).rectTransform.pivot = new Vector2(0.5f, 1f);
        UIShapes.Img(root, "Hub", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f), PaletteUI.Glass, UIKit.Circle());

        // centre readout (sits below the hub, like the reference's "120 KM/H")
        var sRt = UIShapes.RT(root, "Speed", new Vector2(0.5f, 0.5f), new Vector2(0f, -d * 0.12f), new Vector2(d * 0.6f, 70f));
        speedText = UIShapes.Text(sRt, "0", UITheme.Role.Number, TextAlignmentOptions.Center);
        speedText.fontSize = d * 0.22f;
        var uRt = UIShapes.RT(root, "Unit", new Vector2(0.5f, 0.5f), new Vector2(0f, -d * 0.25f), new Vector2(d * 0.5f, 24f));
        unitText = UIShapes.Text(uRt, "KM/H", UITheme.Role.Caption, TextAlignmentOptions.Center, PaletteUI.TextDim);

        // gear: amber ring in the open bottom gap of the 270° dial (6 o'clock), under the digits.
        // F2 (BP P0-4): the digit is H1 white inside a bigger ring (flashes Redline at the shift point).
        gearRing = UIShapes.Img(root, "Gear Ring", new Vector2(0.5f, 0.5f), new Vector2(0f, -d * 0.43f), new Vector2(GearRingD, GearRingD), PaletteUI.Amber, UIShapes.Ring(true));
        UIShapes.Img(gearRing.transform, "Gear Face", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(GearRingD - 8f, GearRingD - 8f), PaletteUI.A(PaletteUI.Glass, 0.9f), UIKit.Circle());
        gearText = UIShapes.Text(gearRing.transform, "N", UITheme.Role.H1, TextAlignmentOptions.Center, PaletteUI.Text);
        gearText.fontSize = UITheme.H1;
        needleSpring.Snap(StartDeg);
    }

    /// <summary>Per frame (unscaled dt is fine; the HUD hides while paused).</summary>
    public void Set(float speedKmh, float rpm01, int gear, float dt)
    {
        float s01 = Mathf.Clamp01(speedKmh / maxSpeedKmh);
        ArcFill = s01;
        speedArc.fillAmount = s01 * Sweep / 360f;
        speedArc.color = Color.Lerp(PaletteUI.SpeedArc, PaletteUI.SpeedArcEnd, s01);

        rpm01 = Mathf.Clamp01(rpm01);
        TachFill = rpm01;
        tachArc.fillAmount = rpm01 * Sweep / 360f;
        bool flash = rpm01 >= shiftAt01 && Mathf.Repeat(Time.unscaledTime * 8f, 1f) < 0.5f;
        tachArc.color = rpm01 >= redline01 ? (flash ? PaletteUI.A(PaletteUI.Redline, 0.35f) : PaletteUI.Redline) : PaletteUI.TachArc;
        gearRing.color = flash ? PaletteUI.Redline : PaletteUI.Amber;

        // needle: spring toward the speed angle (ω 18 rad/s, critically damped) — reads as a physical needle, never snaps.
        // PH1/P002: exact step (stable for any dt), dt capped, angle held on the dial, NaN-safe.
        float target = StartDeg - s01 * Sweep;
        float deg = needleSpring.Step(target, 18f, dt, StartDeg - Sweep, StartDeg);
        needlePivot.localRotation = Quaternion.Euler(0f, 0f, deg - 90f);

        int kmh = float.IsNaN(speedKmh) ? 0 : Mathf.RoundToInt(Mathf.Clamp(speedKmh, 0f, 999f));
        if (kmh != shownSpeed) { shownSpeed = kmh; speedText.SetText("<mspace=0.56em>{0}</mspace>", kmh); }   // SetText: no per-change string alloc
        if (gear != shownGear) { shownGear = gear; gearText.text = RaceHUD.GearLabel(gear); UITween.Punch(gearRing.transform, 1.18f, 0.18f); }
    }

    public void SetUnits(bool mph) { unitText.text = mph ? "MPH" : "KM/H"; }
}
