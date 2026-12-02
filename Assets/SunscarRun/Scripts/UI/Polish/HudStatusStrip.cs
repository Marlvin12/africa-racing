// FZ-PREP / BP P0-4 (F2): the status strip under the gauge. One glass plate (HUD 0.72, or 0.92 under High Contrast)
// with three chips: ABS · TCS · BOOST. White line icon + Caption-20 label (no Micro anywhere in the HUD).
//   ABS / TCS: lit white while the assist is on; the chip floods Amber (ink → black) while it intervenes, held 0.15 s
//              like today's absHold/tcsHold, then fades back over 0.25 s. Assist off: label TextMute + "OFF".
//   BOOST:     fill bar along the chip's bottom (Nitro → NitroFull) + a state word, never colour alone:
//              READY    tank ≥ 0.99
//              CHARGING anything else that can fire or is refilling
//              EMPTY    tank < nitroMinActivation and not refilling
//              While boosting, the word reads BOOST and the chip floods NitroFull.
// RaceHUD (F2): replace absText/tcsText with this; in BuildCluster:
//     strip = HudStatusStrip.Create(root, new Vector2(1f, 0f), new Vector2(-UITheme.HudGutter - 12f, UITheme.HudGutter - 34f));
// and in UpdateCluster: strip.Tick(dt, car.AbsActive, car.TcsActive, nitro ? nitro.Tank : 0f,
//     car.config ? car.config.nitroMinActivation : 0.1f, nitro && nitro.Active);   (keep NitroBarFill == Nitro.Tank)
// Icons are the staged Tabler set in Resources/UI/Icons (wheel, wave-sine, flame); a missing sprite just leaves no icon.
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum BoostState { Empty, Charging, Ready, Active }

public class HudStatusStrip : MonoBehaviour
{
    public const float ChipH = 36f, ChipW = 104f, BoostW = 236f, Pad = 6f, HoldSeconds = 0.15f, FadeSeconds = 0.25f;
    public static readonly string[] BoostWords = { "EMPTY", "CHARGING", "READY", "BOOST" };

    struct Chip { public Image plate, icon; public TMP_Text label; public float hold, flash; public bool on; }
    Chip abs, tcs, boost;
    Image boostFill;
    TMP_Text boostWord;
    float lastTank = -1f;

    public BoostState Boost { get; private set; } = BoostState.Empty;
    public string BoostText => boostWord ? boostWord.text : "";
    /// <summary>Tests / Verify: chip currently flashing (intervening).</summary>
    public bool AbsLit => abs.flash > 0.5f;
    public bool TcsLit => tcs.flash > 0.5f;
    public RectTransform Rect => (RectTransform)transform;

    public static HudStatusStrip Create(Transform parent, Vector2 anchor, Vector2 pos)
    {
        float w = Pad * 4f + ChipW * 2f + BoostW, h = ChipH + Pad * 2f;
        var plate = UIShapes.Glass(parent, "Status Strip", anchor, pos, new Vector2(w, h), AccessibilitySettings.PlateAlpha(0.72f));
        var s = plate.gameObject.AddComponent<HudStatusStrip>();
        float x = Pad;
        s.abs = MakeChip(plate.transform, "ABS", "icon_wheel", x, ChipW); x += ChipW + Pad;
        s.tcs = MakeChip(plate.transform, "TCS", "icon_wave-sine", x, ChipW); x += ChipW + Pad;
        s.boost = MakeChip(plate.transform, "BOOST", "icon_flame", x, BoostW);
        // state word, right side of the boost chip
        var wRt = UIShapes.RT(s.boost.plate.transform, "State", new Vector2(1f, 0.5f), new Vector2(-10f, 1f), new Vector2(110f, ChipH));
        s.boostWord = UIShapes.Text(wRt, "EMPTY", UITheme.Role.Caption, TextAlignmentOptions.Right, AccessibilitySettings.Dim);
        // fill bar along the bottom
        var back = UIShapes.Img(s.boost.plate.transform, "Fill Back", new Vector2(0.5f, 0f), new Vector2(0f, 3f), new Vector2(BoostW - 16f, 4f), PaletteUI.A(PaletteUI.Text, 0.15f), UIShapes.Rounded(), true);
        s.boostFill = UIShapes.Img(back.transform, "Fill", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(BoostW - 16f, 4f), PaletteUI.Nitro, UIShapes.Rounded());
        s.boostFill.type = Image.Type.Filled; s.boostFill.fillMethod = Image.FillMethod.Horizontal; s.boostFill.fillAmount = 0f;
        s.SetAssists(true, true);
        return s;
    }

    static Chip MakeChip(Transform plate, string label, string icon, float x, float width)
    {
        var c = new Chip { on = true };
        c.plate = UIShapes.Img(plate, label + " Chip", new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(width, ChipH), PaletteUI.A(PaletteUI.Text, 0.06f), UIShapes.Rounded(), true);
        c.icon = UIShapes.Img(c.plate.transform, "Icon", new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(22f, 22f), PaletteUI.Text, Resources.Load<Sprite>("UI/Icons/" + icon));
        if (!c.icon.sprite) c.icon.enabled = false;
        var lRt = UIShapes.RT(c.plate.transform, "Label", new Vector2(0f, 0.5f), new Vector2(36f, 1f), new Vector2(width - 40f, ChipH));
        c.label = UIShapes.Text(lRt, label, UITheme.Role.Caption, TextAlignmentOptions.Left);
        c.label.characterSpacing = 4f;
        return c;
    }

    /// <summary>Assist switched on or off (Settings / preset). Off chips read "ABS OFF" in TextMute.</summary>
    public void SetAssists(bool absOn, bool tcsOn)
    {
        abs.on = absOn; tcs.on = tcsOn;
        abs.label.text = absOn ? "ABS" : "ABS OFF";
        tcs.label.text = tcsOn ? "TCS" : "TCS OFF";
        Paint(ref abs); Paint(ref tcs);
    }

    /// <summary>Pure rule for the boost word (see header). rising = the tank grew since last frame.</summary>
    public static BoostState BoostStateFor(float tank, float minActivation, bool rising, bool boosting)
    {
        if (boosting) return BoostState.Active;
        if (tank >= 0.99f) return BoostState.Ready;
        if (tank < minActivation && !rising) return BoostState.Empty;
        return BoostState.Charging;
    }

    /// <summary>Per frame (dt = unscaled or game dt; only the flash timing uses it).</summary>
    public void Tick(float dt, bool absActive, bool tcsActive, float tank, float minActivation, bool boosting)
    {
        Intervene(ref abs, absActive && abs.on, dt);
        Intervene(ref tcs, tcsActive && tcs.on, dt);

        bool rising = lastTank >= 0f && tank > lastTank + 1e-5f;
        lastTank = tank;
        var st = BoostStateFor(tank, minActivation, rising, boosting);
        boostFill.fillAmount = Mathf.Clamp01(tank);
        boostFill.color = Color.Lerp(PaletteUI.Nitro, PaletteUI.NitroFull, Mathf.Clamp01(tank));
        if (st != Boost)
        {
            Boost = st;
            boostWord.text = BoostWords[(int)st];
            boostWord.color = st == BoostState.Ready ? PaletteUI.NitroFull : st == BoostState.Active ? PaletteUI.TextOnLight
                            : st == BoostState.Empty ? PaletteUI.TextMute : AccessibilitySettings.Dim;
            boost.label.color = st == BoostState.Active ? PaletteUI.TextOnLight : PaletteUI.Text;
            boost.icon.color = boost.label.color;
            boost.plate.color = st == BoostState.Active ? PaletteUI.NitroFull : PaletteUI.A(PaletteUI.Text, 0.06f);
            if (st == BoostState.Ready) UITween.Punch(boost.plate.transform, 1.06f, UITheme.TMed);
        }
    }

    void Intervene(ref Chip c, bool active, float dt)
    {
        c.hold = active ? HoldSeconds : c.hold - dt;
        float target = c.hold > 0f ? 1f : 0f;
        // instant on (answers within a frame), 0.25 s fade off
        c.flash = target > c.flash ? 1f : Mathf.MoveTowards(c.flash, 0f, dt / FadeSeconds);
        Paint(ref c);
    }

    static void Paint(ref Chip c)
    {
        if (!c.plate) return;
        float k = c.flash;
        c.plate.color = Color.Lerp(PaletteUI.A(PaletteUI.Text, 0.06f), PaletteUI.Amber, k);
        Color ink = !c.on ? PaletteUI.TextMute : Color.Lerp(PaletteUI.Text, PaletteUI.TextOnLight, k);
        c.label.color = ink; c.icon.color = ink;
    }
}
