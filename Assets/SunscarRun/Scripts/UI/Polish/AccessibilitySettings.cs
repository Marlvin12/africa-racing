// FZ-PREP / BP P0-2 (F3): Settings → ACCESSIBILITY, persisted in PlayerPrefs "sunscar.a11y.*" (same pattern as
// AssistSettings: a cached struct for per-frame readers, refreshed by every setter, plus a Changed event).
//   text        0..3   → TextScale 1.00 / 1.15 / 1.30 / 1.50   (UITheme.Style multiplies every role's size)
//   hud         80..130 (percent, step 5) → HudScale 0.80–1.30 (RaceHUD scales its root RectTransforms, not the canvas)
//   contrast    0/1    → HighContrast: plates at 0.92 alpha, TextDim → Text
//   cb          0..3   → ColourBlind Off / Deuter / Protan / Tritan: swaps Positive / Negative / Purple (shapes stay)
//   motion      0/1    → ReduceMotion: OutBack → OutCubic, wipe → 0.16 s fade, no camera drift
//   notify      2/4/6  → NotifySeconds (ToastQueue duration)
//   hud.standings / hud.minimap / hud.names / hud.delta  0/1 (default 1 = shown)
//   seen        0/1    → the first-run prompt was answered (absent key = show the card before Title)
// The braking line is NOT stored here: it already lives in AssistSettings ("sunscar.settings.line", D6). BrakingLine
// below is a view onto that key (On = LineMode.Full), so the ASSISTS row and the HUD ELEMENTS row can never disagree.
// Glyphs: Barlow has no ▲ ▼ ◆ (checked: none of the 9 TTFs in Resources/UI/Fonts map U+25B2/25BC/25C6). Give the TMP
// fonts a fallback that does, or draw the cue with icon_chevron-up/-down sprites; see DeltaGlyph.
using System;
using UnityEngine;

public enum ColourBlindMode { Off, Deuter, Protan, Tritan }
public enum HudLine { Off, On, BrakingOnly }

/// <summary>The three data colours, per colour-blind mode. Shapes (▲ ▼ ◆) carry the meaning too (BP §4 rule 4).</summary>
public struct DataColours
{
    public Color Positive, Negative, Purple;
    public DataColours(Color pos, Color neg, Color best) { Positive = pos; Negative = neg; Purple = best; }
}

public struct A11yState
{
    public int textIndex, hudPercent, notifySeconds;
    public bool highContrast, reduceMotion, standings, minimap, nameTags, delta;
    public ColourBlindMode colourBlind;
}

public static class AccessibilitySettings
{
    const string P = "sunscar.a11y.";
    public static readonly float[] TextScales = { 1.00f, 1.15f, 1.30f, 1.50f };
    public static readonly string[] TextScaleNames = { "100 %", "115 %", "130 %", "150 %" };
    public const int HudMinPercent = 80, HudMaxPercent = 130, HudStepPercent = 5;
    public static readonly int[] NotifyOptions = { 2, 4, 6 };
    public static readonly string[] ColourBlindNames = { "OFF", "DEUTERANOPIA", "PROTANOPIA", "TRITANOPIA" };
    public static readonly string[] HudLineNames = { "OFF", "ON", "ONLY WHEN BRAKING" };
    public const float HighContrastPlateAlpha = 0.92f;

    /// <summary>Every key this class writes (tests snapshot / restore these; F3 "Testing").</summary>
    public static readonly string[] AllKeys =
    {
        P + "text", P + "hud", P + "contrast", P + "cb", P + "motion", P + "notify",
        P + "hud.standings", P + "hud.minimap", P + "hud.names", P + "hud.delta", P + "seen",
    };

    // ---- colour sets (Off = PaletteUI's tokens; the others from Okabe-Ito / Paul Tol safe sets, checked on glass) ----
    // Deuter / Protan (red-green): sky blue vs orange, best = reddish purple.  Tritan (blue-yellow): teal-green vs
    // vermillion, best = light magenta-pink (data colour only, never an accent).
    static readonly DataColours[] Sets =
    {
        new DataColours(Palette.Hex("#38C96B"), Palette.Hex("#F0503C"), Palette.Hex("#B36BFF")),   // Off (= PaletteUI)
        new DataColours(Palette.Hex("#56B4E9"), Palette.Hex("#E69F00"), Palette.Hex("#CC79A7")),   // Deuter
        new DataColours(Palette.Hex("#56B4E9"), Palette.Hex("#E69F00"), Palette.Hex("#CC79A7")),   // Protan (red reads dark: orange, not red)
        new DataColours(Palette.Hex("#3DD6B5"), Palette.Hex("#FF5A3C"), Palette.Hex("#F59BD8")),   // Tritan
    };

    public static DataColours ColoursFor(ColourBlindMode m) => Sets[Mathf.Clamp((int)m, 0, Sets.Length - 1)];

    // ---- cached state ----
    static A11yState cur;
    static bool loaded;
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { loaded = false; Changed = null; }

    static int Get(string k, int def) => PlayerPrefs.GetInt(P + k, def);
    static void Put(string k, int v) { PlayerPrefs.SetInt(P + k, v); PlayerPrefs.Save(); Refresh(); }

    public static void Ensure() { if (!loaded) Refresh(); }

    public static A11yState Current { get { Ensure(); return cur; } }

    public static void Refresh()
    {
        loaded = true;
        int n = Get("notify", 4);
        cur = new A11yState
        {
            textIndex = Mathf.Clamp(Get("text", 0), 0, TextScales.Length - 1),
            hudPercent = SnapHud(Get("hud", 100)),
            notifySeconds = Array.IndexOf(NotifyOptions, n) >= 0 ? n : 4,
            highContrast = Get("contrast", 0) == 1,
            reduceMotion = Get("motion", 0) == 1,
            colourBlind = (ColourBlindMode)Mathf.Clamp(Get("cb", 0), 0, 3),
            standings = Get("hud.standings", 1) == 1,
            minimap = Get("hud.minimap", 1) == 1,
            nameTags = Get("hud.names", 1) == 1,
            delta = Get("hud.delta", 1) == 1,
        };
        Changed?.Invoke();
    }

    static int SnapHud(int pct)
    {
        pct = Mathf.Clamp(pct, HudMinPercent, HudMaxPercent);
        return HudMinPercent + Mathf.RoundToInt((pct - HudMinPercent) / (float)HudStepPercent) * HudStepPercent;
    }

    // ---- settings (Settings rows) ----
    public static int TextScaleIndex { get => Current.textIndex; set => Put("text", Mathf.Clamp(value, 0, TextScales.Length - 1)); }
    /// <summary>Multiplier on every UITheme role size (1.0 / 1.15 / 1.3 / 1.5).</summary>
    public static float TextScale => TextScales[Current.textIndex];
    public static int HudScalePercent { get => Current.hudPercent; set => Put("hud", SnapHud(value)); }
    /// <summary>0.8–1.3, applied to the HUD's root RectTransforms (the test widths are measured in local units).</summary>
    public static float HudScale => Current.hudPercent / 100f;
    public static bool HighContrast { get => Current.highContrast; set => Put("contrast", value ? 1 : 0); }
    public static ColourBlindMode ColourBlind { get => Current.colourBlind; set => Put("cb", Mathf.Clamp((int)value, 0, 3)); }
    public static bool ReduceMotion { get => Current.reduceMotion; set => Put("motion", value ? 1 : 0); }
    public static int NotifySeconds { get => Current.notifySeconds; set => Put("notify", Array.IndexOf(NotifyOptions, value) >= 0 ? value : 4); }
    /// <summary>Settings ‹ › on NOTIFICATION TIME: steps 2 → 4 → 6 (clamped).</summary>
    public static void StepNotify(int d) { int i = Array.IndexOf(NotifyOptions, NotifySeconds); NotifySeconds = NotifyOptions[Mathf.Clamp(i + d, 0, NotifyOptions.Length - 1)]; }

    // HUD ELEMENTS
    public static bool ShowStandings { get => Current.standings; set => Put("hud.standings", value ? 1 : 0); }
    public static bool ShowMinimap { get => Current.minimap; set => Put("hud.minimap", value ? 1 : 0); }
    public static bool ShowNameTags { get => Current.nameTags; set => Put("hud.names", value ? 1 : 0); }
    public static bool ShowDelta { get => Current.delta; set => Put("hud.delta", value ? 1 : 0); }

    /// <summary>View onto AssistSettings.Line (one key for both rows). On = LineMode.Full.</summary>
    public static HudLine BrakingLine
    {
        get { var l = AssistSettings.Line; return l == LineMode.Full ? HudLine.On : l == LineMode.BrakingOnly ? HudLine.BrakingOnly : HudLine.Off; }
        set
        {
            AssistSettings.Line = value == HudLine.On ? LineMode.Full : value == HudLine.BrakingOnly ? LineMode.BrakingOnly : LineMode.Off;
            Changed?.Invoke();
        }
    }

    // ---- first-run prompt ----
    /// <summary>False while the key is absent: MainMenu shows the overlay card before Title (no new Screen value).</summary>
    public static bool Seen { get => PlayerPrefs.GetInt(P + "seen", 0) == 1; set { PlayerPrefs.SetInt(P + "seen", value ? 1 : 0); PlayerPrefs.Save(); } }
    public static bool SeenKeyExists => PlayerPrefs.HasKey(P + "seen");

    // ---- derived helpers for the hooks ----
    public static DataColours Colours => ColoursFor(Current.colourBlind);
    public static Color Positive => Colours.Positive;
    public static Color Negative => Colours.Negative;
    public static Color Purple => Colours.Purple;

    /// <summary>Plate alpha after High Contrast (0.92 floor when on).</summary>
    public static float PlateAlpha(float designAlpha) => Current.highContrast ? Mathf.Max(designAlpha, HighContrastPlateAlpha) : designAlpha;
    /// <summary>Secondary label colour: TextDim, or Text under High Contrast.</summary>
    public static Color Dim => Current.highContrast ? PaletteUI.Text : PaletteUI.TextDim;

    /// <summary>Select / pop ease: OutBack(1.4), or OutCubic under Reduce Motion (no overshoot).</summary>
    public static float SelectEase(float t) => Current.reduceMotion ? Ease.OutCubic(t) : Ease.OutBack(t);

    /// <summary>Shape cue for a colour-coded delta. good = gain / faster. Always returns a glyph (BP §4 rule 4 says
    /// colour is never the only signal); callers that only want it in colour-blind modes check ColourBlind.</summary>
    public static string DeltaGlyph(bool good) => good ? "▲" : "▼";
    /// <summary>Time delta (seconds, negative = faster): ▲ when faster, ▼ when slower, "" at exactly 0.</summary>
    public static string DeltaGlyph(float deltaSeconds) => deltaSeconds < 0f ? "▲" : deltaSeconds > 0f ? "▼" : "";
    /// <summary>Personal / session best marker.</summary>
    public const string BestGlyph = "◆";

    /// <summary>Tests: forget every a11y key (back to defaults; the prompt shows again).</summary>
    public static void ClearForTests()
    {
        foreach (var k in AllKeys) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.Save();
        Refresh();
    }
}
