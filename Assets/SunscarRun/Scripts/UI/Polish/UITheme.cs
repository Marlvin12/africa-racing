// UITheme — the AAA front-end / HUD style sheet (docs/UI_POLISH_PLAN.md §2). Staged in AgentScripts/Staging/UI; the
// builder copies this folder to Assets/SunscarRun/Scripts/UI/Polish/. C# 9-safe (no records / init / target-typed new).
//
// Colours: PaletteUI is the "UI block" the plan adds to Palette. It is a separate static class so this folder compiles
// on its own; when integrating, either keep it, or paste its body into Palette.cs as `public static class UI { ... }`
// and replace "PaletteUI." with "Palette.UI." (one sed). Every colour still derives from Palette's family.
using TMPro;
using UnityEngine;

public static class PaletteUI
{
    // Glass panels (NFS-style dark translucent plates; replaces the dusk-violet Shadow plates in menus + HUD)
    public static readonly Color Glass        = Palette.Hex("#0E1116");   // use at 0.72-0.80 alpha
    public static readonly Color GlassRaised  = Palette.Hex("#171B22");   // hover / raised tile at 0.85
    public static readonly Color GlassEdge    = Palette.Hex("#FFFFFF");   // 1 px top highlight at 0.10
    public static readonly Color Scrim        = Palette.Hex("#07080B");   // full-screen dim behind modals at 0.55
    // Text
    public static readonly Color Text         = Palette.Hex("#FFFFFF");
    public static readonly Color TextDim      = Palette.Hex("#B8BEC8");   // secondary labels (at 1.0 — no alpha text)
    public static readonly Color TextMute     = Palette.Hex("#6E7581");   // disabled / locked
    public static readonly Color TextOnLight  = Palette.Hex("#0E1116");   // black text on the selected white tile
    // Accent: the Sunscar amber (= Palette.Accent family) for cash, highlights, focus rails
    public static readonly Color Amber        = Palette.Hex("#F2C14E");   // == Palette.Accent
    public static readonly Color AmberHot     = Palette.Hex("#FFB21E");   // pressed / redline glow
    public static readonly Color CashPill     = Palette.Hex("#FFD200");   // == Palette.ZimYellow, cash pill fill
    // Data colours (HUD)
    public static readonly Color SpeedArc     = Palette.Hex("#3FA7FF");   // speedo arc (the reference's blue)
    public static readonly Color SpeedArcEnd  = Palette.Hex("#8FD3FF");
    public static readonly Color TachArc      = Palette.Hex("#FFFFFF");
    public static readonly Color Redline      = Palette.Hex("#E8402F");   // ~ Palette.FlameRed
    public static readonly Color Positive     = Palette.Hex("#38C96B");   // delta faster / position up (ZimGreen, brighter for glass)
    public static readonly Color Negative     = Palette.Hex("#F0503C");   // delta slower / position down
    public static readonly Color Purple       = Palette.Hex("#B36BFF");   // personal / session best (F1 convention)
    public static readonly Color Nitro        = Palette.Hex("#2E86AB");   // == Palette.Mbare.TarpBlue
    public static readonly Color NitroFull    = Palette.Hex("#7FE3FF");
    public static readonly Color PlayerDot    = Palette.Hex("#FFFFFF");
    public static readonly Color MapRoad      = Palette.Hex("#E9ECF1");
    public static readonly Color MapRoadEdge  = Palette.Hex("#0E1116");
    // Garage platform outline (emissive; HDR intensity set on the material, not here)
    public static readonly Color PlatformGlow = Palette.Hex("#F4F1E8");
    // Flag stripe motif — kept, but subtle: 3 px total, 60 % alpha, only under screen titles and on the results header
    public static readonly Color[] FlagStripe = { Palette.ZimGreen, Palette.ZimYellow, Palette.ZimRed, Palette.ZimBlack };

    public static Color A(Color c, float a) { c.a = a; return c; }
}

/// <summary>Fonts, sizes, spacing and motion constants. Load once with <see cref="Ensure"/>.</summary>
public static class UITheme
{
    // ---- type scale @1920x1080 (px = TMP fontSize under the 1920x1080 CanvasScaler) ----
    public const float Hero = 168f;       // SUNSCAR RUN logo text, podium "P1"
    public const float Display = 96f;     // screen titles in the hub ("GARAGE"), countdown digits use Hero*1.4
    public const float H1 = 64f;          // HUD position "3", speed digits
    public const float H2 = 44f;          // tile labels on big tiles, panel titles
    public const float H3 = 32f;          // row labels, banner values
    public const float Body = 26f;        // descriptions
    public const float Caption = 20f;     // captions above values ("LAP", "POSITION"), key-hint text
    public const float Micro = 16f;       // unit labels ("KM/H"), legal footer

    // Letter spacing (TMP characterSpacing, em/100)
    public const float TrackDisplay = 2f, TrackCaption = 12f, TrackLabel = 4f;

    // ---- spacing / geometry ----
    public const float Gutter = 64f;              // safe margin from the screen edge (title-safe 5 % at 1920 = 96; HUD uses 48)
    public const float HudGutter = 48f;
    public const float Gap = 12f;                 // between tiles
    public const float Radius = 6f;               // corner radius on glass plates
    public const float SkewDeg = 12f;             // slant of banners / wipes (positive leans right, like italic type)
    public static readonly Vector2 TileBig = new Vector2(300f, 220f);   // main-menu tiles
    public static readonly Vector2 TileGarage = new Vector2(250f, 160f);// garage CUSTOMIZE row (NFS ref ~205x112 @1200 -> 1920)
    public const float KeyHintHeight = 44f;

    // ---- motion (seconds, unscaled) ----
    public const float TFast = 0.12f;     // hover in, press
    public const float TMed = 0.22f;      // select, panel slide
    public const float TSlow = 0.40f;     // screen transition half, results row stagger total
    public const float Stagger = 0.04f;   // per tile on screen enter
    public const float HoverScale = 1.04f, SelectScale = 1.06f, PressScale = 0.97f;

    // ---- fonts ----
    // Builder: create TMP font assets (dynamic, 90/9 sampling, SDF AA) from UIStaging/fonts and save them as
    // Assets/SunscarRun/Resources/UI/Fonts/<name> SDF.asset. Ensure() falls back to building them at runtime from the
    // TTFs (Resources/UI/Fonts/<name>.ttf) and finally to the TMP default so nothing ever renders null.
    public static TMP_FontAsset DisplayFont { get; private set; }  // Barlow Condensed ExtraBold Italic
    public static TMP_FontAsset HeadingFont { get; private set; }   // Barlow Condensed Bold Italic
    public static TMP_FontAsset LabelFont { get; private set; }     // Barlow Condensed SemiBold Italic
    public static TMP_FontAsset NumericFont { get; private set; }   // Barlow Condensed Bold (upright; tabular via <mspace>)
    public static TMP_FontAsset TextFont { get; private set; }      // Barlow Medium (body copy)
    static bool loaded;

    public static void Ensure()
    {
        if (loaded) return;
        loaded = true;
        DisplayFont = Load("BarlowCondensed-ExtraBoldItalic");
        HeadingFont = Load("BarlowCondensed-BoldItalic");
        LabelFont = Load("BarlowCondensed-SemiBoldItalic");
        NumericFont = Load("BarlowCondensed-Bold");
        TextFont = Load("Barlow-Medium");
    }

    static TMP_FontAsset Load(string name)
    {
        var fa = Resources.Load<TMP_FontAsset>("UI/Fonts/" + name + " SDF");
        if (fa) return fa;
        var ttf = Resources.Load<Font>("UI/Fonts/" + name);
        if (ttf)
        {
            fa = TMP_FontAsset.CreateFontAsset(ttf);
            if (fa) { fa.name = name + " SDF (runtime)"; return fa; }
        }
        return TMP_Settings.defaultFontAsset;
    }

    /// <summary>Applies a role to a TMP label (font, size, spacing, colour). Never sets an outline: glass gives contrast.</summary>
    public static TMP_Text Style(TMP_Text t, Role role, Color? color = null)
    {
        Ensure();
        switch (role)
        {
            case Role.Hero: t.font = DisplayFont; t.fontSize = Hero; t.characterSpacing = TrackDisplay; break;
            case Role.Display: t.font = DisplayFont; t.fontSize = Display; t.characterSpacing = TrackDisplay; break;
            case Role.H1: t.font = HeadingFont; t.fontSize = H1; t.characterSpacing = 0f; break;
            case Role.H2: t.font = HeadingFont; t.fontSize = H2; t.characterSpacing = TrackLabel; break;
            case Role.H3: t.font = HeadingFont; t.fontSize = H3; t.characterSpacing = TrackLabel; break;
            case Role.Caption: t.font = LabelFont; t.fontSize = Caption; t.characterSpacing = TrackCaption; break;
            case Role.Micro: t.font = LabelFont; t.fontSize = Micro; t.characterSpacing = TrackCaption; break;
            case Role.Number: t.font = NumericFont; t.fontSize = H1; t.characterSpacing = 0f; break;
            default: t.font = TextFont; t.fontSize = Body; t.characterSpacing = 0f; break;
        }
        // Callers pass UPPERCASE copy for every role but Body (no auto-upper: it would break rich-text tags).
        t.outlineWidth = 0f;
        t.color = color ?? PaletteUI.Text;
        return t;
    }

    public enum Role { Hero, Display, H1, H2, H3, Caption, Micro, Number, Body }

    /// <summary>Wraps digits in a monospace tag so ticking numbers don't jitter (Barlow digits are proportional).</summary>
    public static string Mono(string s, float em = 0.56f) => "<mspace=" + em.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "em>" + s + "</mspace>";
}
