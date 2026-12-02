// UIWidgets — the small reusable pieces from the references:
//   TopBadges   : top-right "[car] 6   (R) 12   [$ 87,904,840]" (car count · rep/level ring · cash pill)
//   SlantBanner : the HUD's slanted glass banner with N cells ("POSITION 3/6 | LAP 2/3 | TIME 1:12.40")
//   StatBar     : garage PERFORMANCE bars (label, value, fill, optional "after upgrade" ghost fill)
//   Toast       : notification chip that slides in from the right (FASTEST LAP, NEW RECORD, BOOST READY)
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TopBadges : MonoBehaviour
{
    TMP_Text carCount, level, cash;
    Image levelRing;
    RectTransform cashPill;
    int shownCash = -1;

    public static TopBadges Create(Transform canvas)
    {
        var root = UIShapes.Glass(canvas, "Top Badges", new Vector2(1f, 1f), new Vector2(-UITheme.Gutter, -40f), new Vector2(430f, 56f), 0.72f, UITheme.SkewDeg);
        var b = root.gameObject.AddComponent<TopBadges>();
        // car icon + count
        UIShapes.Img(root.transform, "Car Icon", new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(30f, 30f), PaletteUI.Text, Resources.Load<Sprite>("UI/Icons/icon_car"));
        var cRt = UIShapes.RT(root.transform, "Cars", new Vector2(0f, 0.5f), new Vector2(58f, 0f), new Vector2(50f, 40f));
        b.carCount = UIShapes.Text(cRt, "6", UITheme.Role.H3, TextAlignmentOptions.Left);
        // level ring: thin ring track + amber radial fill (progress to next level), number inside
        var track = UIShapes.Img(root.transform, "Level Track", new Vector2(0f, 0.5f), new Vector2(124f, 0f), new Vector2(42f, 42f), PaletteUI.A(PaletteUI.Text, 0.2f), UIShapes.Ring(true));
        b.levelRing = UIShapes.Img(track.transform, "Level Fill", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(42f, 42f), PaletteUI.Amber, UIShapes.Ring(true));
        b.levelRing.type = Image.Type.Filled; b.levelRing.fillMethod = Image.FillMethod.Radial360; b.levelRing.fillOrigin = (int)Image.Origin360.Top;
        b.level = UIShapes.Text(track.transform, "1", UITheme.Role.Caption, TextAlignmentOptions.Center);
        b.level.fontSize = 20f; b.level.characterSpacing = 0f;
        var lvRt = UIShapes.RT(root.transform, "LV", new Vector2(0f, 0.5f), new Vector2(170f, 0f), new Vector2(30f, 20f));
        UIShapes.Text(lvRt, "LV", UITheme.Role.Micro, TextAlignmentOptions.Left, PaletteUI.TextDim);
        // cash pill: solid yellow, black text, "$" glyph -> "CR" (in-game currency name)
        var pill = UIShapes.Img(root.transform, "Cash Pill", new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(200f, 38f), PaletteUI.CashPill, UIShapes.Rounded(), true);
        b.cashPill = pill.rectTransform;
        b.cash = UIShapes.Text(pill.transform, "CR 0", UITheme.Role.H3, TextAlignmentOptions.Center, PaletteUI.TextOnLight);
        b.cash.fontSize = 28f; b.cash.characterSpacing = 1f;
        return b;
    }

    public void Set(int cars, int lvl, float lvl01, int credits, bool animate)
    {
        carCount.text = cars.ToString();
        level.text = lvl.ToString();
        if (animate) UITween.Fill(levelRing, lvl01, 0.6f); else levelRing.fillAmount = lvl01;
        if (animate && shownCash >= 0 && credits != shownCash)
        {
            UITween.CountUp(cash, shownCash, credits, 0.9f, Cash, v => UISfx.Play(UISfx.Cue.CashTick), () => UISfx.Play(UISfx.Cue.CashTotal));
            UITween.Punch(cashPill, 1.12f, 0.25f);
        }
        else cash.text = Cash(credits);
        shownCash = credits;
    }

    public static string Cash(int v) => "CR " + v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
}

public class SlantBanner : MonoBehaviour
{
    readonly List<TMP_Text> captions = new List<TMP_Text>(), values = new List<TMP_Text>();

    /// <summary>Top-centre slanted banner. cellWidth px per cell; thin white dividers lean with the slant.</summary>
    public static SlantBanner Create(Transform canvas, Vector2 anchor, Vector2 pos, string[] cellCaptions, float cellWidth = 200f, float height = 84f)
    {
        float w = cellWidth * cellCaptions.Length;
        var plate = UIShapes.Glass(canvas, "Slant Banner", anchor, pos, new Vector2(w, height), 0.72f);
        var b = plate.gameObject.AddComponent<SlantBanner>();
        for (int i = 0; i < cellCaptions.Length; i++)
        {
            var cell = UIShapes.RT(plate.transform, "Cell " + i, new Vector2(0f, 0.5f), new Vector2(i * cellWidth, 0f), new Vector2(cellWidth, height));
            var cRt = UIShapes.RT(cell, "Caption", new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(cellWidth, 22f));
            b.captions.Add(UIShapes.Text(cRt, cellCaptions[i], UITheme.Role.Caption, TextAlignmentOptions.Center, PaletteUI.TextDim));   // F2: Caption 20 floor (no Micro in the HUD)
            var vRt = UIShapes.RT(cell, "Value", new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(cellWidth, 52f));
            var v = UIShapes.Text(vRt, "-", UITheme.Role.Number, TextAlignmentOptions.Center);
            v.fontSize = 44f;
            b.values.Add(v);
            if (i > 0) UIShapes.Img(plate.transform, "Divider " + i, new Vector2(0f, 0.5f), new Vector2(i * cellWidth, 0f), new Vector2(1f, height - 20f), PaletteUI.A(PaletteUI.Text, 0.18f));
        }
        UISkew.Add(plate.gameObject, UITheme.SkewDeg, true);
        return b;
    }

    public TMP_Text Value(int i) => values[i];
    public void Set(int i, string rich) { if (values[i].text != rich) values[i].text = rich; }
}

public class StatBar : MonoBehaviour
{
    Image fill, ghost; TMP_Text value;

    public static StatBar Create(Transform parent, Vector2 pos, string label, float width = 420f)
    {
        var root = UIShapes.RT(parent, "Stat " + label, new Vector2(0f, 1f), pos, new Vector2(width, 44f));
        var s = root.gameObject.AddComponent<StatBar>();
        var lRt = UIShapes.RT(root, "Label", new Vector2(0f, 1f), Vector2.zero, new Vector2(width * 0.5f, 22f));
        UIShapes.Text(lRt, label, UITheme.Role.Caption, TextAlignmentOptions.Left, PaletteUI.TextDim);
        var vRt = UIShapes.RT(root, "Value", new Vector2(1f, 1f), Vector2.zero, new Vector2(width * 0.5f, 22f));
        s.value = UIShapes.Text(vRt, "", UITheme.Role.Caption, TextAlignmentOptions.Right);
        var back = UIShapes.Img(root, "Back", new Vector2(0f, 0f), new Vector2(0f, 4f), new Vector2(width, 6f), PaletteUI.A(PaletteUI.Text, 0.12f));
        s.ghost = UIShapes.Img(back.transform, "Ghost", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width, 6f), PaletteUI.A(PaletteUI.Positive, 0.8f));
        s.fill = UIShapes.Img(back.transform, "Fill", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width, 6f), PaletteUI.Text);
        foreach (var im in new[] { s.ghost, s.fill }) { im.sprite = UIShapes.Rounded(); im.type = Image.Type.Filled; im.fillMethod = Image.FillMethod.Horizontal; im.fillAmount = 0f; }
        return s;
    }

    /// <summary>value01 = current, after01 = preview (upgrade or other car), shown as a green ghost when larger.</summary>
    public void Set(float value01, float after01, string valueText)
    {
        UITween.Fill(fill, Mathf.Clamp01(value01), UITheme.TSlow);
        UITween.Fill(ghost, Mathf.Clamp01(Mathf.Max(value01, after01)), UITheme.TSlow);
        value.text = valueText;
    }
}

public class Toast : MonoBehaviour
{
    TMP_Text title, sub; Image chip; CanvasGroup cg; RectTransform rt; Vector2 home; float hideAt = -1f;

    public static Toast Create(Transform canvas, Vector2 anchor, Vector2 pos)
    {
        var plate = UIShapes.Glass(canvas, "Toast", anchor, pos, new Vector2(380f, 72f), 0.8f, 0f, true);   // F2: 72 tall so title and sub never touch
        var t = plate.gameObject.AddComponent<Toast>();
        t.rt = plate.rectTransform; t.chip = plate; t.home = t.rt.anchoredPosition;
        t.cg = plate.gameObject.AddComponent<CanvasGroup>(); t.cg.alpha = 0f;
        var a = UIShapes.RT(plate.transform, "Title", new Vector2(0f, 1f), new Vector2(20f, -6f), new Vector2(340f, 32f));
        t.title = UIShapes.Text(a, "", UITheme.Role.H3, TextAlignmentOptions.TopLeft);
        var b = UIShapes.RT(plate.transform, "Sub", new Vector2(0f, 0f), new Vector2(20f, 8f), new Vector2(340f, 22f));
        t.sub = UIShapes.Text(b, "", UITheme.Role.Caption, TextAlignmentOptions.BottomLeft, PaletteUI.TextDim);
        return t;
    }

    /// <summary>accent: Purple = fastest lap, Amber = record/reward, Positive = position gained, Negative = warning.</summary>
    public void Show(string titleText, string subText, Color accent, float seconds = 2.2f)
    {
        title.text = titleText; sub.text = subText;
        var rail = chip.transform.Find("Rail"); if (rail) rail.GetComponent<Image>().color = accent;
        rt.anchoredPosition = home + new Vector2(60f, 0f);
        UITween.Move(rt, home, UITheme.TMed, Ease.OutCubic);
        UITween.Alpha(cg, 1f, UITheme.TFast);
        UISfx.Play(UISfx.Cue.PanelOpen, 0.7f);
        hideAt = Time.unscaledTime + seconds;
    }

    /// <summary>F2: the ToastQueue owns the timing (Show with seconds = infinity, then Hide).</summary>
    public void Hide() { hideAt = -1f; if (cg) UITween.Alpha(cg, 0f, UITheme.TMed); }
    /// <summary>Tests: on screen (alpha above half).</summary>
    public bool Showing => cg && cg.alpha > 0.5f;

    void Update() { if (hideAt > 0f && Time.unscaledTime > hideAt) { hideAt = -1f; UITween.Alpha(cg, 0f, UITheme.TMed); } }
}
