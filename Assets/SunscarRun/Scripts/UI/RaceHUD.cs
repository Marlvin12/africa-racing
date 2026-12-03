using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Race HUD (docs/UI_POLISH_PLAN.md §4.8–4.11): smoked-glass plates, Barlow Condensed italic type, white line icons.
//   top-centre slanted banner (POSITION · LAP · TIME, Time Trial: LAP · TIME · BEST) + delta chip, top-left mini
//   leaderboard, top-right BEST/LAST plate + toasts, bottom-right circular speedo/tach with a nitro ring, bottom-left
//   heading-up minimap, countdown light gantry, glass intro card, left pause rail, results table + rewards + XP bar.
// Per-frame work is allocation-free: numbers go through TMP SetText(format, float) / char buffers and only when the shown
// value changes; the leaderboard refreshes at 4 Hz from cached strings. Tweens (closures) run on events only.
public class RaceHUD : MonoBehaviour
{
    public RaceManager loop;
    public CarController car;
    public PositionTracker tracker;

    // ---- top banner ----
    SlantBanner banner;
    TMP_Text posText, lapText, timeText, ttBestText;
    string posString = "";
    /// <summary>Text of the race position ("POS 3/6"), empty when there is no tracker.</summary>
    public string PosText => posText ? posString : "";
    /// <summary>Width the displayed position label needs vs the width its banner cell gives it (no overflow when &lt;=).</summary>
    public float PosTextPreferredWidth => posText ? posText.GetPreferredValues(posText.text).x : 0f;
    public float PosTextAvailableWidth => posText ? posText.rectTransform.rect.width - 24f : 0f;

    // ---- delta chip (splits) ----
    TMP_Text splitText;
    CanvasGroup splitGroup;
    float splitTimer;
    /// <summary>The split delta chip ("S2  -0.31"), empty when hidden.</summary>
    public string SplitText => splitText && splitTimer > 0f ? splitText.text : "";

    // ---- top-right ----
    TMP_Text bestText, lastText;
    // F2 (BP P1-5, WL #12): one toast on screen. ToastQueue picks it (FINAL LAP > FASTEST LAP > NEW RECORD > callouts,
    // repeats collapse "×2", nothing but FINAL LAP during the final lap's last sector); this one Toast widget shows it.
    Toast toast;
    ToastQueue toastQ;
    /// <summary>Tests: the queue (Visible / PendingCount / ShownCount).</summary>
    public ToastQueue Toasts => toastQ;
    sealed class ToastView : IToastView
    {
        readonly Toast w;
        public ToastView(Toast w) { this.w = w; }
        public void Show(ToastItem item, bool refreshed)
        {
            if (!w) return;
            w.Show(item.Title, item.SubWithCount, item.Accent is Color c ? c : PaletteUI.Text, float.PositiveInfinity);
        }
        public void Hide() { if (w) w.Hide(); }
    }

    // ---- centre ----
    TMP_Text bigText, subText, hintText;
    CanvasGroup callGroup;
    GameObject hintPlateGo;
    const float CallTop = 190f, CallFont = 72f;
    float bigTimer, bigPunch;

    // ---- cluster ----
    public const int RpmSegments = 20;   // kept for API stability (the tach arc replaced the segment bar)
    CircularGauge gauge;
    RectTransform gaugeRt;
    Vector2 gaugeHome;
    Image nitroRing, nitroTrack;
    TMP_Text manualText;
    HudStatusStrip strip;
    /// <summary>F2 (BP P0-4): the ABS · TCS · BOOST strip under the gauge (BoostText reads READY / CHARGING / EMPTY / BOOST).</summary>
    public HudStatusStrip StatusStrip => strip;
    float nitroDeniedFlash, speedShake;
    int shownManual = -1;
    NitroSystem nitro;
    ImpactFX impact;
    public string GearText => gauge ? gauge.GearText : "";
    /// <summary>Lit fraction of the tach arc, 0..1 (== clamped Rpm01).</summary>
    public float RpmBarFill => gauge ? gauge.TachFill : 0f;
    public bool ShiftLightOn { get; private set; }
    /// <summary>SUNSCAR BOOST ring fill 0..1 (== the player's NitroSystem.Tank).</summary>
    public float NitroBarFill { get; private set; }
    const float NitroSweep = 300f;

    // ---- leaderboard ----
    const int BoardRows = 6;
    RectTransform board;
    readonly Image[] boardRow = new Image[BoardRows], boardLivery = new Image[BoardRows];
    readonly TMP_Text[] boardPos = new TMP_Text[BoardRows], boardCode = new TMP_Text[BoardRows], boardGap = new TMP_Text[BoardRows];
    readonly Racer[] boardRacer = new Racer[BoardRows];
    readonly int[] boardGapShown = new int[BoardRows];
    readonly bool[] boardIsPlayer = new bool[BoardRows];
    readonly Dictionary<Racer, string> codes = new Dictionary<Racer, string>();
    readonly Dictionary<Racer, Color> liveries = new Dictionary<Racer, Color>();
    readonly string[] gapCache = new string[1000];
    float boardNext;

    // ---- F1 (BP P0-1/P0-5): one owner for the race HUD. Hidden (alpha 0) on the pre-race event card and on results;
    // shown for Countdown/Running with a 0.22 s fade per corner, 0.04 s stagger (TL, TC, TR, BR, BL). ----
    CanvasGroup hudGroup;
    readonly CanvasGroup[] hudCorners = new CanvasGroup[5];
    RectTransform cornerTL, cornerTC, cornerTR, cornerBR, cornerBL;
    bool hudShown;
    float hudRevealAt = -10f;
    CanvasGroup gantryGroup;
    /// <summary>Tests: how visible the race HUD is (master alpha × the least-revealed corner), 0..1.</summary>
    public float HudAlpha
    {
        get
        {
            if (!hudGroup) return 0f;
            float m = 1f; foreach (var c in hudCorners) if (c) m = Mathf.Min(m, c.alpha);
            return hudGroup.alpha * m;
        }
    }

    // ---- minimap ----
    MinimapView minimap;
    Transform hudRoot;   // the HUD canvas (the RaceHUD object may carry other children, e.g. the engine synth)

    // ---- countdown gantry ----
    GameObject gantry;
    readonly Image[] pods = new Image[3], podGlow = new Image[3];
    float gantryHideAt = -1f;

    // ---- event card (`panel`: Verify.RaceShot hides it by reflection) ----
    GameObject panel;
    RectTransform panelRt;
    CanvasGroup panelGroup;
    Vector2 panelHome;
    bool introSliding;
    TMP_Text panelTitle, panelCaption;
    readonly TMP_Text[] colHead = new TMP_Text[3], colValue = new TMP_Text[3], colSub = new TMP_Text[3];
    Image rivalChip;
    /// <summary>Tests: the event card as shown ("TITLE|META|HEAD:VALUE:SUB|..."), empty when hidden.</summary>
    public string IntroCardText => panel && panel.activeSelf
        ? panelTitle.text + "|" + panelCaption.text + "|" + string.Join("|", System.Array.ConvertAll(new[] { 0, 1, 2 }, i => colHead[i].text + ":" + colValue[i].text + ":" + colSub[i].text))
        : "";

    // ---- pause rail ----
    GameObject pauseRoot;
    RectTransform pauseRail;
    TMP_Text pauseCaption, snapText;
    readonly Image[] pauseRows = new Image[4], pauseRails = new Image[4];
    readonly TMP_Text[] pauseLabels = new TMP_Text[4];
    bool wasPaused;
    int shownPauseIndex = -1;
    /// <summary>The pause menu as shown ("RESUME|*RESTART|QUIT TO MENU", * = selected), empty when hidden.</summary>
    public string PauseMenuText { get; private set; } = "";

    KeyHintBar hints;

    // ---- shown-value caches ----
    int shownLap = -1, shownLaps = -1, shownTime = int.MinValue, shownBest = int.MinValue, shownLast = int.MinValue;
    int shownPos = -1, shownCount = -1, shownHint = int.MinValue, shownTtBest = int.MinValue;
    readonly char[] timeBuf = new char[48];
    const string MonoOpen = "<mspace=0.56em>", MonoClose = "</mspace>";

    public static string GearLabel(int gear) => gear < 0 ? "R" : gear == 0 ? "N" : gear.ToString();
    static int Centis(float t) => Mathf.RoundToInt(Mathf.Clamp(t, -1e6f, 1e6f) * 100f);

    // ================= build =================
    void Awake()
    {
        UITheme.Ensure();
        var root = UIKit.CreateCanvas(transform);
        hudRoot = root;
        bool tt = loop && loop.TimeTrial;
        bool race = tracker && !tt;

        // F1: every race-HUD plate lives under one CanvasGroup, split per screen corner for the staggered reveal
        var grp = UIShapes.RT(root, "Race HUD", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        UIShapes.Stretch(grp);
        hudGroup = grp.gameObject.AddComponent<CanvasGroup>();
        hudGroup.alpha = loop ? 0f : 1f; hudGroup.blocksRaycasts = false; hudGroup.interactable = false;
        RectTransform Corner(int i, string n)
        {
            var rt = UIShapes.RT(grp, n, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UIShapes.Stretch(rt);
            var cg = hudCorners[i] = rt.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false; cg.interactable = false;
            return rt;
        }
        cornerBL = Corner(4, "Bottom Left");   // minimap + rewind chip (drawn first: under everything)
        cornerTL = Corner(0, "Top Left");
        cornerTC = Corner(1, "Top Centre");
        cornerTR = Corner(2, "Top Right");
        cornerBR = Corner(3, "Bottom Right");

        // Top-centre slanted banner
        banner = SlantBanner.Create(cornerTC, new Vector2(0.5f, 1f), new Vector2(0f, -40f),
            race ? new[] { "POSITION", "LAP", "TIME" } : new[] { "LAP", "TIME", "BEST" }, 200f, 84f);
        if (race) { posText = banner.Value(0); lapText = banner.Value(1); timeText = banner.Value(2); }
        else { lapText = banner.Value(0); timeText = banner.Value(1); ttBestText = banner.Value(2); ttBestText.fontSize = 36f; }
        timeText.fontSize = 40f;

        // Delta chip under the banner
        var chip = UIShapes.Glass(cornerTC, "Delta Chip", new Vector2(0.5f, 1f), new Vector2(0f, -136f), new Vector2(220f, 44f), 0.8f);
        splitGroup = chip.gameObject.AddComponent<CanvasGroup>(); splitGroup.alpha = 0f;
        splitText = UIShapes.Text(chip.transform, "", UITheme.Role.Number, TextAlignmentOptions.Center);
        splitText.fontSize = 30f;

        // Top-left leaderboard (Circuit Race)
        if (race) BuildBoard(cornerTL);

        // Top-right BEST / LAST plate + toasts
        var tr = UIShapes.Glass(cornerTR, "Lap Plate", new Vector2(1f, 1f), new Vector2(-UITheme.HudGutter, -40f), new Vector2(300f, 84f), 0.72f, 0f, true);
        bestText = Txt(tr.transform, "Best", new Vector2(0f, 1f), new Vector2(20f, -10f), new Vector2(270f, 34f), "BEST LAP --:--.--", UITheme.Role.H3, TextAlignmentOptions.Left);
        bestText.fontSize = 28f; bestText.characterSpacing = 1f;
        lastText = Txt(tr.transform, "Last", new Vector2(0f, 0f), new Vector2(20f, 10f), new Vector2(270f, 28f), "LAST LAP --:--.--", UITheme.Role.Caption, TextAlignmentOptions.Left, PaletteUI.TextDim);
        lastText.characterSpacing = 4f;
        toast = Toast.Create(cornerTR, new Vector2(1f, 1f), new Vector2(-UITheme.HudGutter, -140f));
        toastQ = new ToastQueue(new ToastView(toast), () => AccessibilitySettings.NotifySeconds);

        BuildCluster(cornerBR);

        // Minimap is built in Start (the racers list is final after RaceManager.Start).

        // Centre call-outs
        // F2 (BP P0-4 + P1-5): call-outs sit on a glass plate above the road's vanishing point (screen y 190-294 of 1080,
        // clear of the y 300-620 band); the stuck hint gets its own plate. Nothing sits directly on the road.
        var call = UIShapes.Glass(root, "Call Plate", new Vector2(0.5f, 1f), new Vector2(0f, -CallTop), new Vector2(640f, 104f), 0.8f);
        callGroup = call.gameObject.AddComponent<CanvasGroup>(); callGroup.alpha = 0f; callGroup.blocksRaycasts = false;
        bigText = Txt(call.transform, "Big", new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(620f, 72f), "", UITheme.Role.Display, TextAlignmentOptions.Center);
        bigText.fontSize = CallFont;
        subText = Txt(call.transform, "Sub", new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(620f, 28f), "", UITheme.Role.Caption, TextAlignmentOptions.Center, PaletteUI.TextDim);
        var hintPlate = UIShapes.Glass(root, "Stuck Hint Plate", new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1040f, 56f), 0.8f);
        hintPlateGo = hintPlate.gameObject; hintPlateGo.SetActive(false);
        hintText = Txt(hintPlate.transform, "Stuck Hint", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 50f), "", UITheme.Role.H3, TextAlignmentOptions.Center, PaletteUI.Amber);

        BuildGantry(root);
        BuildIntroCard(root);
        BuildPause(root);
        BuildResults(root);
        BuildRewind(root);
        hints = KeyHintBar.Create(root, new Vector2(0.5f, 0f), new Vector2(0f, 48f));
        hints.gameObject.SetActive(false);
    }

    static TMP_Text Txt(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, string text, UITheme.Role role,
                        TextAlignmentOptions align, Color? color = null)
    {
        var rt = UIShapes.RT(parent, name, anchor, pos, size);
        return UIShapes.Text(rt, text, role, align, color);
    }

    void BuildBoard(Transform root)
    {
        board = UIShapes.RT(root, "Leaderboard", new Vector2(0f, 1f), new Vector2(UITheme.HudGutter, -40f), new Vector2(260f, BoardRows * 38f));
        for (int i = 0; i < BoardRows; i++)
        {
            var row = UIShapes.Glass(board, "Row " + i, new Vector2(0f, 1f), new Vector2(0f, -i * 38f), new Vector2(260f, 34f), 0.72f);
            boardRow[i] = row;
            boardPos[i] = Txt(row.transform, "Pos", new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(30f, 34f), (i + 1).ToString(), UITheme.Role.H3, TextAlignmentOptions.Center);
            boardPos[i].fontSize = 26f; boardPos[i].characterSpacing = 0f;
            boardLivery[i] = UIShapes.Img(row.transform, "Livery", new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(4f, 22f), PaletteUI.Text);
            boardCode[i] = Txt(row.transform, "Code", new Vector2(0f, 0.5f), new Vector2(58f, 0f), new Vector2(110f, 34f), "", UITheme.Role.H3, TextAlignmentOptions.Left);
            boardCode[i].fontSize = 24f; boardCode[i].characterSpacing = 2f;
            boardGap[i] = Txt(row.transform, "Gap", new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(90f, 34f), "", UITheme.Role.Caption, TextAlignmentOptions.Right, PaletteUI.TextDim);
            boardGap[i].characterSpacing = 2f;
            boardGapShown[i] = int.MinValue;
        }
    }

    void BuildCluster(Transform root)
    {
        // F2: the gauge sits higher so the status strip (and the bigger gear ring) fit under it
        gauge = CircularGauge.Create(root, new Vector2(1f, 0f), new Vector2(-UITheme.HudGutter - 12f, UITheme.HudGutter + StripLift), 300f, GameSettings.MphOn ? 200f : 300f);
        gauge.SetUnits(GameSettings.MphOn);   // Settings → Display → Units
        gaugeRt = (RectTransform)gauge.transform;
        gaugeHome = gaugeRt.anchoredPosition;
        // SUNSCAR BOOST: a thin 300° ring around the dial (324 Ø), Nitro → NitroFull
        nitroTrack = NitroArc(gaugeRt, "Nitro Track", PaletteUI.A(PaletteUI.Text, 0.12f));
        nitroTrack.fillAmount = NitroSweep / 360f;
        nitroRing = NitroArc(gaugeRt, "Nitro Ring", PaletteUI.Nitro);
        // M badge right of the gear ring (on the dial's glass)
        manualText = Txt(gaugeRt, "Manual", new Vector2(0.5f, 0.5f), new Vector2(66f, -118f), new Vector2(40f, 30f), "", UITheme.Role.H3, TextAlignmentOptions.Center, PaletteUI.Amber);
        // F2 (BP P0-4): ABS · TCS · BOOST chips on one glass plate under the gauge (replaces the floating pips + Micro label)
        strip = HudStatusStrip.Create(root, new Vector2(1f, 0f), new Vector2(-UITheme.HudGutter - 12f, UITheme.HudGutter - 22f));
        if (car) { nitro = car.Nitro ? car.Nitro : car.GetComponent<NitroSystem>(); impact = car.GetComponent<ImpactFX>(); }
        if (car) strip.SetAssists(car.abs, car.tractionControl);
        if (nitro) nitro.Denied += OnNitroDenied;
        UpdateCluster(0f);
    }

    static Image NitroArc(Transform parent, string name, Color c)
    {
        var img = UIShapes.Img(parent, name, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(324f, 324f), c, UIShapes.Ring(true));
        img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Radial360;
        img.fillOrigin = (int)Image.Origin360.Bottom; img.fillClockwise = true;
        img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -30f);   // 300° arc, open 60° gap at the bottom
        img.fillAmount = 0f;
        return img;
    }

    void BuildGantry(Transform root)
    {
        var g = UIShapes.Glass(root, "Light Gantry", new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(420f, 110f), 0.8f);
        gantry = g.gameObject;
        gantryGroup = gantry.AddComponent<CanvasGroup>();
        for (int i = 0; i < pods.Length; i++)
        {
            var x = (i - 1) * 120f;
            podGlow[i] = UIShapes.Img(g.transform, "Pod Glow " + i, new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(150f, 150f), PaletteUI.A(PaletteUI.Redline, 0f), UIShapes.Glow());
            UIShapes.Img(g.transform, "Pod Rim " + i, new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(80f, 80f), PaletteUI.A(PaletteUI.Text, 0.12f), UIShapes.Ring(true));
            pods[i] = UIShapes.Img(g.transform, "Pod " + i, new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(72f, 72f), PodOff, UIKit.Circle());
        }
        gantry.SetActive(false);
    }

    static Color PodOff => Color.Lerp(PaletteUI.Glass, PaletteUI.Redline, 0.18f);

    void BuildIntroCard(Transform root)
    {
        // F1 (BP P0-5): the event card, a broadcast lower-third that owns the screen until GO (the race HUD is hidden behind
        // it): track name, a meta line, then three facts: YOUR GRID SLOT · RIVAL (livery chip) · PODIUM PAYS. The controls
        // are the key-hint chips under it; the full control list lives in the pause screen's CONTROLS panel.
        panelHome = new Vector2(0f, 124f);
        var card = UIShapes.Glass(root, "Intro Card", new Vector2(0.5f, 0f), panelHome, new Vector2(1280f, 262f), 0.8f, 0f, true);
        panel = card.gameObject; panelRt = card.rectTransform;
        panelGroup = panel.AddComponent<CanvasGroup>();
        panelTitle = Txt(card.transform, "Title", new Vector2(0f, 1f), new Vector2(44f, -14f), new Vector2(1190f, 64f), "", UITheme.Role.Display, TextAlignmentOptions.TopLeft);
        panelTitle.enableAutoSizing = true; panelTitle.fontSizeMin = 36f; panelTitle.fontSizeMax = 58f;
        panelCaption = Txt(card.transform, "Caption", new Vector2(0f, 1f), new Vector2(48f, -82f), new Vector2(1190f, 26f), "", UITheme.Role.Caption, TextAlignmentOptions.TopLeft, PaletteUI.Amber);
        UIShapes.FlagStripe(card.transform, new Vector2(0f, 1f), new Vector2(48f, -116f), 200f);
        float[] x = { 48f, 388f, 868f }, w = { 300f, 440f, 380f };
        for (int i = 0; i < 3; i++)
        {
            float pad = i == 1 ? 22f : 0f;   // the rival column starts after its livery chip
            colHead[i] = Txt(card.transform, "Head " + i, new Vector2(0f, 1f), new Vector2(x[i], -134f), new Vector2(w[i], 24f), "", UITheme.Role.Caption, TextAlignmentOptions.TopLeft, PaletteUI.TextDim);
            colValue[i] = Txt(card.transform, "Value " + i, new Vector2(0f, 1f), new Vector2(x[i] + pad, -156f), new Vector2(w[i] - pad, 56f), "", UITheme.Role.H2, TextAlignmentOptions.Left);
            colSub[i] = Txt(card.transform, "Sub " + i, new Vector2(0f, 1f), new Vector2(x[i] + pad, -212f), new Vector2(w[i] - pad, 26f), "", UITheme.Role.Caption, TextAlignmentOptions.TopLeft, PaletteUI.TextDim);
            if (i > 0) UIShapes.Img(card.transform, "Divider " + i, new Vector2(0f, 1f), new Vector2(x[i] - 22f, -134f), new Vector2(1f, 104f), PaletteUI.A(PaletteUI.Text, 0.14f));
        }
        rivalChip = UIShapes.Img(card.transform, "Rival Livery", new Vector2(0f, 1f), new Vector2(x[1], -162f), new Vector2(8f, 74f), PaletteUI.Amber, UIShapes.Rounded(), true);
        panel.SetActive(false);
    }

    void BuildPause(Transform root)
    {
        var rootRt = UIShapes.RT(root, "Pause", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        UIShapes.Stretch(rootRt);
        pauseRoot = rootRt.gameObject;
        var scrim = UIShapes.Img(rootRt, "Scrim", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, PaletteUI.A(PaletteUI.Scrim, 0.55f));
        UIShapes.Stretch(scrim.rectTransform);
        var rail = UIShapes.Glass(rootRt, "Pause Rail", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(520f, 1080f), 0.85f);
        pauseRail = rail.rectTransform;
        pauseRail.anchorMin = new Vector2(0f, 0f); pauseRail.anchorMax = new Vector2(0f, 1f); pauseRail.pivot = new Vector2(0f, 0.5f);
        pauseRail.sizeDelta = new Vector2(520f, 0f); pauseRail.anchoredPosition = Vector2.zero;
        Txt(rail.transform, "Title", new Vector2(0f, 1f), new Vector2(64f, -120f), new Vector2(440f, 110f), "PAUSED", UITheme.Role.Display, TextAlignmentOptions.BottomLeft);
        pauseCaption = Txt(rail.transform, "Caption", new Vector2(0f, 1f), new Vector2(68f, -236f), new Vector2(420f, 28f), "", UITheme.Role.Caption, TextAlignmentOptions.TopLeft, PaletteUI.Amber);
        UIShapes.FlagStripe(rail.transform, new Vector2(0f, 1f), new Vector2(68f, -276f), 160f);
        for (int i = 0; i < pauseRows.Length; i++)
        {
            var row = UIShapes.Img(rail.transform, "Pause Item " + i, new Vector2(0f, 1f), new Vector2(48f, -320f - i * 76f), new Vector2(420f, 64f),
                                   PaletteUI.A(PaletteUI.Glass, 0.6f), UIShapes.Rounded(), true);
            pauseRows[i] = row;
            pauseRails[i] = UIShapes.Img(row.transform, "Rail", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 64f), PaletteUI.Amber);
            pauseLabels[i] = Txt(row.transform, "Label", new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(380f, 64f), "", UITheme.Role.H3, TextAlignmentOptions.Left);
            row.gameObject.SetActive(false);
        }
        // Race snapshot card (right side)
        var snap = UIShapes.Glass(rootRt, "Snapshot", new Vector2(1f, 0.5f), new Vector2(-96f, 0f), new Vector2(460f, 220f), 0.78f, 0f, true);
        snapText = Txt(snap.transform, "Snapshot Text", new Vector2(0f, 1f), new Vector2(32f, -24f), new Vector2(400f, 180f), "", UITheme.Role.H3, TextAlignmentOptions.TopLeft);
        snapText.lineSpacing = 18f;
        // B17 A125: the full key list (moved off the pre-race card)
        // (in the rail's empty lower half, under the menu items: a right-side panel sat on the speedo)
        Txt(rail.transform, "Controls Title", new Vector2(0f, 1f), new Vector2(68f, -600f), new Vector2(420f, 30f), "CONTROLS", UITheme.Role.Caption, TextAlignmentOptions.TopLeft, PaletteUI.Amber);
        var ctlText = Txt(rail.transform, "Controls Text", new Vector2(0f, 1f), new Vector2(68f, -640f), new Vector2(420f, 240f), "", UITheme.Role.Body, TextAlignmentOptions.TopLeft, PaletteUI.TextDim);
        ctlText.fontSize = 22f; ctlText.lineSpacing = 10f;
        ctlText.text = "<color=#F2F2F2>W/S  ↑/↓</color>   throttle / brake\n<color=#F2F2F2>A/D  ←/→</color>   steer\n<color=#F2F2F2>SPACE</color>   handbrake\n" +
                       "<color=#F2F2F2>SHIFT</color>   boost\n<color=#F2F2F2>Q/E</color>   shift gears   <color=#F2F2F2>M</color>   auto / manual\n" +
                       "<color=#F2F2F2>F</color>   reset car   <color=#F2F2F2>C</color>   camera\n<color=#F2F2F2>N</color>   next song (radio)";
        pauseRoot.SetActive(false);
    }

    // ================= lifecycle =================
    void Start()
    {
        HookRewind();
        // racer codes + livery colours (cached once: no per-frame string work for the leaderboard)
        var list = loop ? loop.Racers : null;
        Color[] fallback = { PaletteUI.Amber, PaletteUI.Positive, PaletteUI.Redline, PaletteUI.Purple, PaletteUI.SpeedArc, PaletteUI.NitroFull };
        int k = 0;
        if (list != null)
            foreach (var r in list)
            {
                if (!r || codes.ContainsKey(r)) continue;
                string code = r.BoardCode;
                codes[r] = code;
                var paint = r.GetComponentInChildren<CarPaint>();
                liveries[r] = r.isPlayer ? PaletteUI.Text : paint && paint.solid ? paint.color : fallback[k++ % fallback.Length];
            }
        var path = tracker && tracker.path ? tracker.path : FindFirstObjectByType<TrackPath>();
        if (path && path.Count > 2)
        {
            minimap = MinimapView.Create(cornerBL, new Vector2(0f, 0f), new Vector2(UITheme.HudGutter, UITheme.HudGutter), path, 220f);
            minimap.transform.SetSiblingIndex(0);
            if (list != null)
                foreach (var r in list)
                    if (r) minimap.AddRacer(r.transform, liveries.TryGetValue(r, out var c) ? c : PaletteUI.Text, r.isPlayer);
        }
        // D7 quick wins: lap-toast baselines, then wrong-way, rival callouts, name tags, podium confetti
        if (loop) { lapRecordAtStart = loop.BestLap; lapPrevBest = loop.BestLap; lapPbSeen = loop.PersonalBests; }
        QuickWins.Attach(this, hudRoot, loop, car, tracker);
    }

    void OnEnable()
    {
        if (!loop) return;
        loop.StateChanged += OnState;
        loop.CountdownTick += OnTick;
        loop.CheckpointPassed += OnCheckpoint;
        loop.LapCompleted += OnLap;
        loop.RacerFinished += OnRacerFinished;
        loop.ResultsChanged += OnResultsChanged;
        loop.SplitPassed += OnSplit;
        loop.PauseSelectionChanged += OnPauseSelection;
        loop.ResultsSkip = SkipResults;
    }

    void OnDisable()
    {
        if (!loop) return;
        loop.StateChanged -= OnState;
        loop.CountdownTick -= OnTick;
        loop.CheckpointPassed -= OnCheckpoint;
        loop.LapCompleted -= OnLap;
        loop.RacerFinished -= OnRacerFinished;
        loop.ResultsChanged -= OnResultsChanged;
        loop.SplitPassed -= OnSplit;
        loop.PauseSelectionChanged -= OnPauseSelection;
        if (loop.ResultsSkip == (System.Func<bool>)SkipResults) loop.ResultsSkip = null;
    }

    void OnDestroy() { if (nitro) nitro.Denied -= OnNitroDenied; UnhookRewind(); }


    // ---- D5 rewind / ghost (RewindSystem + GhostPlayer contract, docs/FEEL_GHOST_PLAN.md §3.4) ----
    RewindSystem rewind; GhostPlayer ghost;
    CanvasGroup rewindChipGroup, vignetteGroup; TMP_Text rewindChipText, rewindReadout;
    int shownUses = -2, shownScrubDs = -1;
    /// <summary>Tests: the chip text ("REWIND x3"), "" when hidden; the vignette alpha.</summary>
    public string RewindChipText => rewindChipGroup && rewindChipGroup.alpha > 0.5f && rewindChipText ? rewindChipText.text : "";
    public float RewindVignette => vignetteGroup ? vignetteGroup.alpha : 0f;

    void BuildRewind(Transform root)
    {
        // edge vignette (4 soft gradients, cool tint) + "<< 3.2 s" readout while scrubbing
        var vig = UIShapes.RT(root, "Rewind Vignette", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        UIShapes.Stretch(vig);
        vignetteGroup = vig.gameObject.AddComponent<CanvasGroup>(); vignetteGroup.alpha = 0f; vignetteGroup.blocksRaycasts = false;
        Color tint = PaletteUI.A(PaletteUI.Glass, 0.85f);
        void Edge(string n, Vector2 aMin, Vector2 aMax, Vector2 size, bool vertical, Vector3 scale)
        {
            var im = UIShapes.Img(vig, n, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, tint, UIShapes.Gradient(vertical));
            var rt = im.rectTransform; rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(aMin.x == aMax.x ? aMin.x : 0.5f, aMin.y == aMax.y ? aMin.y : 0.5f);
            rt.sizeDelta = size; rt.anchoredPosition = Vector2.zero; rt.localScale = scale; im.raycastTarget = false;
        }
        Edge("Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(520f, 0f), false, Vector3.one);
        Edge("Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(520f, 0f), false, new Vector3(-1f, 1f, 1f));
        Edge("Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 300f), true, Vector3.one);
        Edge("Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 300f), true, new Vector3(1f, -1f, 1f));
        rewindReadout = Txt(vig, "Readout", new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(800f, 90f), "", UITheme.Role.Display, TextAlignmentOptions.Center, PaletteUI.SpeedArc);

        // "REWIND x3" chip, bottom-left above the minimap (Circuit Race only)
        var chip = UIShapes.Glass(cornerBL, "Rewind Chip", new Vector2(0f, 0f), new Vector2(UITheme.HudGutter, UITheme.HudGutter + 236f), new Vector2(220f, 42f), 0.78f);
        rewindChipGroup = chip.gameObject.AddComponent<CanvasGroup>(); rewindChipGroup.alpha = 0f;
        rewindChipText = UIShapes.Text(chip.transform, "", UITheme.Role.H3, TextAlignmentOptions.Center);
        rewindChipText.fontSize = 24f; rewindChipText.characterSpacing = 3f;
    }

    void HookRewind()
    {
        rewind = FindFirstObjectByType<RewindSystem>();
        ghost = FindFirstObjectByType<GhostPlayer>();
        if (rewind) { rewind.Rewound += OnRewound; rewind.Denied += OnRewindDenied; }
        if (ghost) ghost.Toggled += OnGhostToggled;
    }
    void UnhookRewind()
    {
        if (rewind) { rewind.Rewound -= OnRewound; rewind.Denied -= OnRewindDenied; }
        if (ghost) ghost.Toggled -= OnGhostToggled;
    }
    void OnRewound(float secs) { ShowToast("REWIND", $"-{secs:0.0} S", PaletteUI.SpeedArc); }
    void OnRewindDenied() { if (rewind && rewind.MaxUses > 0) ShowToast("REWIND", rewind.UsesLeft > 0 ? "NOT READY" : "NONE LEFT", PaletteUI.Negative); }
    void OnGhostToggled(bool on) { ShowToast("GHOST", on ? "ON" : "OFF", PaletteUI.Purple); }

    void UpdateRewind(float dt)
    {
        bool show = rewind && rewind.MaxUses > 0 && loop.State == RaceState.Running && !loop.Paused;
        rewindChipGroup.alpha = Mathf.MoveTowards(rewindChipGroup.alpha, show ? 1f : 0f, dt * 6f);
        int uses = rewind ? rewind.UsesLeft : -1;
        if (uses != shownUses)
        {
            shownUses = uses;
            rewindChipText.SetText("REWIND x{0}", Mathf.Max(0, uses));
            rewindChipText.color = uses > 0 ? PaletteUI.Text : PaletteUI.TextDim;
        }
        bool scrub = RewindSystem.Scrubbing;
        vignetteGroup.alpha = Mathf.MoveTowards(vignetteGroup.alpha, scrub ? 1f : 0f, dt * (scrub ? 8f : 4f));
        int ds = scrub && rewind ? Mathf.RoundToInt(rewind.ScrubSeconds * 10f) : -1;
        if (ds != shownScrubDs) { shownScrubDs = ds; if (ds < 0) rewindReadout.text = ""; else rewindReadout.SetText("<<  {0:1} S", ds * 0.1f); }
    }

    // ================= events =================
    void OnSplit(int sector, float t, float delta, int kind)
    {
        splitText.text = loop.LastSplitText;
        splitText.color = float.IsNaN(delta) ? PaletteUI.Text : kind == 2 ? PaletteUI.Purple : kind == 1 ? PaletteUI.Positive : PaletteUI.Negative;
        splitTimer = 3f;
        UITween.Punch(splitText.transform, 1.15f, 0.2f);
        // WL #12: no toasts in the final lap's last sector (FINAL LAP excepted); released on the line
        if (toastQ != null && !loop.Unlimited && loop.Lap >= loop.laps && sector >= RaceRecords.Sectors - 1) toastQ.Hold = true;
    }

    void OnPauseSelection()
    {
        if (loop && loop.Paused && loop.PauseIndex != shownPauseIndex) UISfx.Play(UISfx.Cue.Move);
        RefreshPause();
    }

    void OnResultsChanged() { if (loop.State == RaceState.Finished && !loop.Paused) ShowResults(); }

    void OnRacerFinished(Racer r, int position) { if (loop.State == RaceState.Finished && !loop.Paused) ShowResults(); }

    void OnState(RaceState s)
    {
        if (loop.Paused != wasPaused)
        {
            wasPaused = loop.Paused;
            UISfx.Play(wasPaused ? UISfx.Cue.PanelOpen : UISfx.Cue.PanelClose);
        }
        if (loop.Paused)
        {
            resultsPanel.SetActive(false);
            panel.SetActive(false);
            ShowPause();
            return;
        }
        HidePause();
        switch (s)
        {
            case RaceState.Ready:
                ShowIntro();
                break;
            case RaceState.Countdown:
                HideIntro(true); PauseMenuText = "";
                hints.gameObject.SetActive(false);
                break;
            case RaceState.Running:
                HideIntro(false); PauseMenuText = "";
                hints.gameObject.SetActive(false);
                break;
            case RaceState.Finished:
                ShowResults();
                break;
        }
    }

    void OnTick(int t)
    {
        if (t > 0)
        {
            gantry.SetActive(true); gantryHideAt = -1f;
            int lit = Mathf.Clamp(pods.Length + 1 - t, 0, pods.Length);   // 3 → 1 pod, 2 → 2, 1 → 3
            for (int i = 0; i < pods.Length; i++)
            {
                bool on = i < lit;
                pods[i].color = on ? PaletteUI.Redline : PodOff;
                podGlow[i].color = PaletteUI.A(PaletteUI.Redline, on ? 0.55f : 0f);
            }
            if (lit > 0) UITween.Punch(pods[lit - 1].transform, 1.15f, 0.18f);
            return;
        }
        for (int i = 0; i < pods.Length; i++) { pods[i].color = PodOff; podGlow[i].color = PaletteUI.A(PaletteUI.Redline, 0f); }
        gantryHideAt = Time.unscaledTime + 0.6f;
        bigText.color = PaletteUI.Positive;
        bigText.fontSize = CallFont;
        gantryHideAt = Time.unscaledTime + 0.05f;   // F2: GO! takes the gantry's place (one layer at a time)
        Call("GO!", "", 0.8f, 1.6f);
    }

    void OnCheckpoint(int i)
    {
        subText.SetText("CHECKPOINT  {0}/{1}", i, loop.checkpoints.Length - 1);
        bigText.text = ""; bigTimer = 0.9f;
    }

    void OnLap(int n, float t)
    {
        bool best = t > 0f && Mathf.Approximately(t, loop.BestLap);
        if (!loop.TimeTrial && n < loop.laps)
        {
            bigText.color = PaletteUI.Text; bigText.fontSize = CallFont;
            Call(n + 1 == loop.laps ? "FINAL LAP" : "LAP " + (n + 1), "LAP TIME " + RaceManager.FormatTime(t), 1.6f, 1.35f);
            if (n + 1 == loop.laps) ShowToast("FINAL LAP", "LAST TIME AROUND", PaletteUI.Text);
        }
        _ = best;
        if (toastQ != null) toastQ.Hold = false;
        LapToast(t);
    }

    // ---- D7 lap toasts (LapToastRules): PERSONAL BEST / TIME SET in Time Trial, NEW LAP RECORD / FASTEST LAP in a race ----
    float lapRecordAtStart, lapPrevBest, lapMyBest;
    int lapPbSeen;

    void LapToast(float t)
    {
        bool tt = loop.TimeTrial;
        if (!tt && loop.mode != RaceMode.CircuitRace) return;   // other solo modes (Drift) have no lap toasts
        float others = 0f;
        var list = loop.Racers;
        for (int i = 0; i < list.Count; i++)
        {
            var r = list[i];
            if (!r || r == loop.PlayerRacer || r.Laps.BestLap <= 0f) continue;
            if (others <= 0f || r.Laps.BestLap < others) others = r.Laps.BestLap;
        }
        var kind = LapToastRules.Pick(tt, t, lapPbSeen, loop.PersonalBests, lapPrevBest, lapRecordAtStart, lapMyBest, others, list.Count, out float delta);
        lapPbSeen = loop.PersonalBests;
        if (tt) lapPrevBest = loop.BestLap;
        if (lapMyBest <= 0f || t < lapMyBest) lapMyBest = t;
        if (kind == LapToastKind.None) return;
        string time = RaceManager.FormatTime(t), d = LapToastRules.Delta(delta);
        string sub = d.Length > 0 ? time + "   " + d : time;
        switch (kind)
        {
            case LapToastKind.PersonalBest: ShowToast("PERSONAL BEST", sub, PaletteUI.Purple); UISfx.Play(UISfx.Cue.StingRecord); break;
            case LapToastKind.TimeSet: ShowToast("TIME SET", sub, PaletteUI.Text); break;
            case LapToastKind.LapRecord: ShowToast("NEW LAP RECORD", sub, PaletteUI.Amber); UISfx.Play(UISfx.Cue.StingRecord); break;
            case LapToastKind.FastestLap: ShowToast("FASTEST LAP", sub, PaletteUI.Purple); break;
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// <summary>Last toast shown as "TITLE|SUB" (tests).</summary>
    public string LastToast { get; private set; } = "";
#endif

    /// <summary>Pushes a toast into the queue (one on screen; see ToastQueue for priority, collapse and hold).</summary>
    public void ShowToast(string title, string sub, Color accent)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        LastToast = title + "|" + sub;
#endif
        toastQ?.Push(title, sub, accent, Time.unscaledTime);
    }

    /// <summary>Tests: Toast widgets in this HUD currently on screen (the queue keeps it at ≤ 1).</summary>
    public int ToastsOnScreen
    {
        get { int n = 0; foreach (var t in GetComponentsInChildren<Toast>(true)) if (t.Showing) n++; return n; }
    }

    /// <summary>RaceRadio ducks under this: a big call-out (GO!, LAP n, FINAL LAP) is on screen. A checkpoint sub alone
    /// (big text empty) does not count. Allocation-free (reads the stored text).</summary>
    public bool CalloutShowing => callGroup && callGroup.alpha > 0.05f && bigText && !string.IsNullOrEmpty(bigText.text);

    void Call(string big, string sub, float seconds, float punch)
    {
        bigText.text = big; subText.text = sub; bigTimer = seconds; bigPunch = punch - 1f;
    }

    string TrackName => loop.track ? loop.track.displayName : "Savanna Circuit";

    static readonly string[] DiffNames = { "EASY", "MEDIUM", "HARD" };

    void ShowIntro()
    {
        panel.SetActive(true);
        introSliding = false;
        UITween.Kill(panelRt, UITween.Ch.Pos); UITween.Kill(panelGroup, UITween.Ch.Alpha);
        panelRt.anchoredPosition = panelHome; panelGroup.alpha = 1f;
        panelTitle.text = TrackName.ToUpperInvariant();
        int d = Mathf.Clamp((int)loop.Difficulty, 0, DiffNames.Length - 1);
        string laps = loop.Unlimited ? "UNLIMITED LAPS" : loop.laps + (loop.laps == 1 ? " LAP" : " LAPS");
        int cars = Mathf.Max(1, loop.Racers.Count);
        rivalChip.gameObject.SetActive(false);
        for (int i = 0; i < 3; i++) colHead[i].text = colValue[i].text = colSub[i].text = "";
        if (loop.TimeTrial)
        {
            panelCaption.text = $"TIME TRIAL  ·  {laps}";
            colHead[0].text = "YOUR BEST LAP";
            colValue[0].text = RaceManager.FormatTime(loop.BestLap);
            colSub[0].text = loop.Medal > 0 ? RaceRecords.MedalName(loop.Medal) + " MEDAL HELD" : "THIS TRACK  ·  THIS CAR";
            var m = RaceRecords.Medals(loop.TrackId);
            if (m.Length >= 3)
            {
                colHead[1].text = "MEDAL TIMES";
                colValue[1].text = $"{m[0]:0.0}  /  {m[1]:0.0}  /  {m[2]:0.0}";
                colSub[1].text = "GOLD  /  SILVER  /  BRONZE  ·  SECONDS";
            }
            colHead[2].text = "MEDALS PAY";
            colValue[2].text = $"{RaceManager.MedalPayout(3):N0}  /  {RaceManager.MedalPayout(2):N0}  /  {RaceManager.MedalPayout(1):N0}";
            colValue[2].color = PaletteUI.Amber;
            colSub[2].text = "CR  ·  FIRST TIME EACH";
        }
        else
        {
            panelCaption.text = $"RACE  ·  {laps}  ·  {DiffNames[d]}  ·  {cars} CARS  ·  PODIUM P1–P{loop.podiumPlaces}";
            // grid slot = order along the start line's forward axis (the GridIntro order); rival = the car directly ahead
            var grid = new List<Racer>();
            foreach (var r in loop.Racers) if (r) grid.Add(r);
            var start = loop.checkpoints != null && loop.checkpoints.Length > 0 ? loop.checkpoints[0].transform : null;
            Vector3 fwd = start ? start.forward : (car ? car.transform.forward : Vector3.forward);
            grid.Sort((a, b) => Vector3.Dot(b.transform.position, fwd).CompareTo(Vector3.Dot(a.transform.position, fwd)));   // front first
            int slot = grid.IndexOf(loop.PlayerRacer);
            if (slot >= 0)
            {
                colHead[0].text = "YOUR GRID SLOT";
                colValue[0].text = $"P{slot + 1}<size=60%><color=#B8BEC8>  OF {grid.Count}</color></size>";
                colSub[0].text = slot == 0 ? "POLE POSITION" : "STANDING START";
                var rival = grid.Count > 1 ? grid[slot > 0 ? slot - 1 : 1] : null;
                if (rival)
                {
                    colHead[1].text = slot > 0 ? "RIVAL  ·  AHEAD OF YOU" : "RIVAL  ·  ON YOUR TAIL";
                    colValue[1].text = ShortName(rival.driverName);
                    colSub[1].text = ((rival.number > 0 ? "#" + rival.number + "  ·  " : "") + (string.IsNullOrEmpty(rival.team) ? "PRIVATEER" : rival.team)).ToUpperInvariant();
                    var paint = rival.GetComponentInChildren<CarPaint>();
                    rivalChip.color = paint ? paint.color : PaletteUI.Amber;
                    rivalChip.gameObject.SetActive(true);
                }
            }
            if (loop.mode == RaceMode.CircuitRace)
            {
                var pays = new List<string>();
                for (int p = 1; p <= Mathf.Min(3, loop.podiumPlaces); p++) pays.Add(RaceManager.PodiumPayout(loop.Difficulty, p).ToString("N0"));
                colHead[2].text = "PODIUM PAYS";
                colValue[2].text = string.Join("  /  ", pays);
                colValue[2].color = PaletteUI.Amber;
                colSub[2].text = "CR  ·  P1  /  P2  /  P3";
            }
        }
        hints.gameObject.SetActive(true);
        hints.SetHints((KeyHintBar.Act.Select, "START RACE"), (KeyHintBar.Act.Nitro, "BOOST"), (KeyHintBar.Act.Pause, "PAUSE  ·  CONTROLS"));
    }

    /// <summary>"Tendai Moyo" → "T. MOYO" (a single name stays whole).</summary>
    static string ShortName(string n)
    {
        n = (n ?? "").Trim();
        int sp = n.LastIndexOf(' ');
        return (sp > 0 ? n.Substring(0, 1) + ". " + n.Substring(sp + 1) : n).ToUpperInvariant();
    }

    // F1: Enter → the card drops out of frame (0.22 s) while the HUD fades in behind it.
    void HideIntro(bool slide)
    {
        if (!panel.activeSelf || introSliding) return;
        if (!slide) { panel.SetActive(false); return; }
        introSliding = true;
        UITween.Alpha(panelGroup, 0f, UITheme.TMed, Ease.InCubic);
        UITween.Move(panelRt, panelHome + new Vector2(0f, -320f), UITheme.TMed, Ease.InCubic, () =>
        {
            panel.SetActive(false); introSliding = false;
            panelRt.anchoredPosition = panelHome; panelGroup.alpha = 1f;
        });
    }

    // ================= pause =================
    void ShowPause()
    {
        bool first = !pauseRoot.activeSelf;
        pauseRoot.SetActive(true);
        if (board) board.gameObject.SetActive(false);   // the left rail sits where the standings tower is
        pauseCaption.text = TrackName.ToUpperInvariant() + "  ·  " + (loop.TimeTrial ? "TIME TRIAL" : "RACE");
        int pos = tracker && !loop.TimeTrial ? tracker.PlayerPosition : 0;
        snapText.text = (pos > 0 ? $"<color=#B8BEC8><size=60%>POSITION</size></color>  {pos}/{tracker.CarCount}\n" : "") +
                        $"<color=#B8BEC8><size=60%>LAP</size></color>  {Mathf.Min(loop.Lap, loop.laps)}{(loop.Unlimited ? "" : "/" + loop.laps)}\n" +
                        $"<color=#B8BEC8><size=60%>BEST LAP</size></color>  {RaceManager.FormatTime(loop.BestLap)}";
        if (first)
        {
            pauseRail.anchoredPosition = new Vector2(-520f, 0f);
            UITween.Move(pauseRail, Vector2.zero, UITheme.TMed, Ease.OutCubic);
            hints.gameObject.SetActive(true);
            hints.SetHints((KeyHintBar.Act.Select, "SELECT"), (KeyHintBar.Act.Navigate, "NAVIGATE"), (KeyHintBar.Act.Back, "RESUME"));
        }
        shownPauseIndex = -1;
        RefreshPause();
    }

    void HidePause()
    {
        if (!pauseRoot.activeSelf) return;
        pauseRoot.SetActive(false);
        if (board) board.gameObject.SetActive(true);
        PauseMenuText = "";
        hints.gameObject.SetActive(false);
    }

    static string PauseLabel(RaceManager.PauseItem p) => p switch
    {
        RaceManager.PauseItem.EndSession => "END SESSION",
        RaceManager.PauseItem.Resume => "RESUME",
        RaceManager.PauseItem.Restart => "RESTART",
        _ => "QUIT TO MENU",
    };

    void RefreshPause()
    {
        bool on = loop && loop.Paused;
        var items = on ? loop.PauseItems : new RaceManager.PauseItem[0];
        var parts = new List<string>();
        for (int i = 0; i < pauseRows.Length; i++)
        {
            bool vis = i < items.Length && (items[i] != RaceManager.PauseItem.QuitToMenu || RaceManager.MenuAvailable);
            pauseRows[i].gameObject.SetActive(vis);
            if (!vis) continue;
            bool sel = i == loop.PauseIndex;
            pauseLabels[i].text = PauseLabel(items[i]);
            pauseLabels[i].color = sel ? PaletteUI.TextOnLight : PaletteUI.A(PaletteUI.Text, 0.85f);
            pauseRows[i].color = sel ? PaletteUI.Text : PaletteUI.A(PaletteUI.Glass, 0.6f);
            pauseRails[i].enabled = sel;
            if (sel && i != shownPauseIndex) UITween.Scale(pauseRows[i].transform, 1.04f, UITheme.TMed, k => Ease.OutBack(k));
            else if (!sel) pauseRows[i].transform.localScale = Vector3.one;
            parts.Add((sel ? "*" : "") + pauseLabels[i].text);
        }
        if (on) shownPauseIndex = loop.PauseIndex;
        PauseMenuText = string.Join("|", parts);
    }

    // ================= results =================
    const int MaxRows = 6;
    const float RowH = 58f, TableW = 1100f;
    static readonly float[] ColX = { 18f, 78f, 150f, 450f, 720f, 890f };
    static readonly float[] ColW = { 54f, 64f, 290f, 260f, 160f, 140f };
    GameObject resultsPanel;
    TMP_Text resultsTitle, resultsSub, creditsText, rewardBig, rewardNote, levelText, xpText;
    RectTransform tableRt, rewardsRt;
    Image xpFill;
    readonly Image[] rowBg = new Image[MaxRows];
    readonly CanvasGroup[] rowGroup = new CanvasGroup[MaxRows];
    readonly TMP_Text[,] cells = new TMP_Text[MaxRows, 6];
    readonly Image[] flChip = new Image[MaxRows];
    float resultsShownAt = -1f;
    bool rewarded, cashDone, levelSting, resultsSkipped;
    int cashShown = -1;
    // F1 (BP P0-1): the "Kombi rank" tally: each line item drops in like a destination board, then TOTAL (pill pulses),
    // then the XP bar / LEVEL UP. Enter jumps to the end state (RaceManager.ResultsSkip); the next Enter = RACE AGAIN.
    const int MaxItems = 5;
    const float RewardsH = 520f;
    const float ItemsStart = 0.9f, ItemGap = 0.45f, ItemIn = 0.22f, ItemCount = 0.3f, TotalCount = 0.8f, XpFill = 1.0f;
    struct RewardItem { public string label; public int amount; public bool earned; }
    readonly List<RewardItem> items = new List<RewardItem>();
    readonly RectTransform[] itemRt = new RectTransform[MaxItems];
    readonly CanvasGroup[] itemGroup = new CanvasGroup[MaxItems];
    readonly TMP_Text[] itemLabel = new TMP_Text[MaxItems], itemValue = new TMP_Text[MaxItems];
    readonly int[] itemShown = new int[MaxItems];
    readonly bool[] itemCued = new bool[MaxItems];
    Image totalPill;
    TMP_Text totalLabel;
    string vsLast = ""; Color vsLastColor;
    ResultsCam resultsCam;
    float TotalAt => ItemsStart + items.Count * ItemGap + 0.1f;
    float XpAt => TotalAt + TotalCount + 0.25f;
    float RevealEnd => XpAt + XpFill + 0.1f;
    /// <summary>Tests: the staged reward lines as shown ("LABEL=VALUE", hidden ones skipped) and the reveal clock (s).</summary>
    public string RewardItemsText
    {
        get
        {
            var parts = new List<string>();
            for (int i = 0; i < items.Count && i < MaxItems; i++) if (itemGroup[i].alpha > 0.5f) parts.Add(itemLabel[i].text + "=" + itemValue[i].text);
            if (totalPill && totalPill.gameObject.activeSelf && cashShown >= 0 && Time.unscaledTime - resultsShownAt >= TotalAt) parts.Add("TOTAL=" + rewardBig.text);
            return string.Join("|", parts);
        }
    }
    public float ResultsClock => resultsShownAt < 0f ? -1f : Time.unscaledTime - resultsShownAt;
    public Camera ResultsCamera => resultsCam ? resultsCam.Camera : null;
    public string LevelTextShown => levelText ? levelText.text : "";
    struct XpAward { public int xpGained, levelBefore, levelAfter; public float before01, after01; public int LevelUps => levelAfter - levelBefore; }
    XpAward award;
    /// <summary>The credits line on the results screen (count-up), for tests.</summary>
    public string CreditsText => creditsText ? creditsText.text : "";
    /// <summary>One string per visible results row ("POS|#|DRIVER|TEAM|TIME|BEST|FL"), for tests.</summary>
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public readonly List<string> ResultRowsText = new List<string>();
#endif

    void BuildResults(Transform root)
    {
        var rr = UIShapes.RT(root, "Results", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        UIShapes.Stretch(rr);
        resultsPanel = rr.gameObject;
        var scrim = UIShapes.Img(rr, "Scrim", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, PaletteUI.A(PaletteUI.Scrim, 0.35f));
        UIShapes.Stretch(scrim.rectTransform);
        var vig = UIShapes.Img(rr, "Left Vignette", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1300f, 0f), PaletteUI.A(PaletteUI.Glass, 0.7f), UIShapes.Gradient(false));
        vig.rectTransform.anchorMin = new Vector2(0f, 0f); vig.rectTransform.anchorMax = new Vector2(0f, 1f); vig.rectTransform.sizeDelta = new Vector2(1300f, 0f);

        resultsTitle = Txt(rr, "Title", new Vector2(0f, 1f), new Vector2(UITheme.Gutter, -36f), new Vector2(1500f, 170f), "", UITheme.Role.Hero, TextAlignmentOptions.BottomLeft);
        resultsTitle.enableAutoSizing = true; resultsTitle.fontSizeMin = 64f; resultsTitle.fontSizeMax = 150f;
        resultsSub = Txt(rr, "Subtitle", new Vector2(0f, 1f), new Vector2(UITheme.Gutter + 4f, -212f), new Vector2(1200f, 36f), "", UITheme.Role.H3, TextAlignmentOptions.TopLeft, PaletteUI.Amber);
        UIShapes.FlagStripe(rr, new Vector2(0f, 1f), new Vector2(UITheme.Gutter + 4f, -256f), 240f);

        // Table (left)
        float h = 48f + RowH * MaxRows + 12f;
        var table = UIShapes.Glass(rr, "Results Table", new Vector2(0f, 1f), new Vector2(UITheme.Gutter, -284f), new Vector2(TableW, h), 0.78f);
        tableRt = table.rectTransform;
        string[] head = { "POS", "#", "DRIVER", "TEAM", "TIME / GAP", "BEST LAP" };
        for (int c = 0; c < head.Length; c++)
            Txt(table.transform, "Head " + c, new Vector2(0f, 1f), new Vector2(ColX[c] + 12f, -12f), new Vector2(ColW[c], 26f), head[c], UITheme.Role.Caption, TextAlignmentOptions.Left, PaletteUI.TextDim);
        for (int r = 0; r < MaxRows; r++)
        {
            var bg = UIShapes.Img(table.transform, "Row " + r, new Vector2(0f, 1f), new Vector2(12f, -48f - r * RowH), new Vector2(TableW - 24f, RowH - 6f),
                                  PaletteUI.A(PaletteUI.GlassRaised, r % 2 == 0 ? 0.6f : 0.25f), UIShapes.Rounded(), true);
            rowBg[r] = bg;
            rowGroup[r] = bg.gameObject.AddComponent<CanvasGroup>();
            for (int c = 0; c < 6; c++)
            {
                var cell = Txt(bg.transform, "Cell " + c, new Vector2(0f, 0.5f), new Vector2(ColX[c], 0f), new Vector2(ColW[c], RowH - 6f), "",
                               c == 2 || c == 0 ? UITheme.Role.H3 : UITheme.Role.Body, TextAlignmentOptions.Left);
                if (c != 2 && c != 0) { cell.font = UITheme.HeadingFont; cell.fontSize = 28f; }
                cell.overflowMode = TextOverflowModes.Ellipsis;
                cells[r, c] = cell;
            }
            var chip = UIShapes.Img(bg.transform, "Fastest Lap", new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(48f, 30f), PaletteUI.Purple, UIShapes.Rounded(), true);
            UIShapes.Text(chip.transform, "FL", UITheme.Role.Caption, TextAlignmentOptions.Center).characterSpacing = 2f;
            flChip[r] = chip;
        }

        // Rewards card (right): line items, TOTAL pill, credits line (CreditsText), "+X vs last time", level + XP bar
        var rw = UIShapes.Glass(rr, "Rewards", new Vector2(1f, 1f), new Vector2(-UITheme.Gutter, -284f), new Vector2(560f, RewardsH), 0.8f, 0f, true);
        rewardsRt = rw.rectTransform;
        Txt(rw.transform, "Head", new Vector2(0f, 1f), new Vector2(28f, -12f), new Vector2(500f, 26f), "REWARDS", UITheme.Role.Caption, TextAlignmentOptions.Left, PaletteUI.TextDim);
        for (int i = 0; i < MaxItems; i++)
        {
            var row = UIShapes.Img(rw.transform, "Item " + i, new Vector2(0f, 1f), new Vector2(20f, -46f - i * 46f), new Vector2(520f, 40f),
                                   PaletteUI.A(PaletteUI.GlassRaised, 0.7f), UIShapes.Rounded(), true);
            itemRt[i] = row.rectTransform;
            itemGroup[i] = row.gameObject.AddComponent<CanvasGroup>(); itemGroup[i].alpha = 0f;
            UIShapes.Img(row.transform, "Tab", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, 40f), PaletteUI.Amber);
            itemLabel[i] = Txt(row.transform, "Label", new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(330f, 40f), "", UITheme.Role.Caption, TextAlignmentOptions.Left);
            itemLabel[i].fontSize = 22f;
            itemValue[i] = Txt(row.transform, "Value", new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(170f, 40f), "", UITheme.Role.H3, TextAlignmentOptions.Right, PaletteUI.Amber);
            itemValue[i].font = UITheme.HeadingFont; itemValue[i].fontSize = 30f;
        }
        totalLabel = Txt(rw.transform, "Total Label", new Vector2(0f, 1f), new Vector2(28f, -300f), new Vector2(120f, 30f), "TOTAL", UITheme.Role.H3, TextAlignmentOptions.Left);
        totalPill = UIShapes.Img(rw.transform, "Total Pill", new Vector2(1f, 1f), new Vector2(-20f, -276f), new Vector2(370f, 78f), PaletteUI.CashPill, UIShapes.Rounded(), true);
        totalPill.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        totalPill.rectTransform.anchoredPosition = new Vector2(-20f - 185f, -276f - 39f);
        rewardBig = Txt(totalPill.transform, "Big", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(350f, 78f), "", UITheme.Role.Display, TextAlignmentOptions.Center, PaletteUI.TextOnLight);
        rewardBig.fontSize = 60f;
        creditsText = Txt(rw.transform, "Credits", new Vector2(0f, 1f), new Vector2(28f, -366f), new Vector2(504f, 28f), "", UITheme.Role.Caption, TextAlignmentOptions.TopLeft, PaletteUI.TextDim);
        creditsText.fontSize = 22f;
        rewardNote = Txt(rw.transform, "Vs Last", new Vector2(0f, 1f), new Vector2(28f, -398f), new Vector2(504f, 28f), "", UITheme.Role.Caption, TextAlignmentOptions.TopLeft, PaletteUI.TextDim);
        rewardNote.fontSize = 22f;
        levelText = Txt(rw.transform, "Level", new Vector2(0f, 0f), new Vector2(28f, 42f), new Vector2(330f, 52f), "", UITheme.Role.H2, TextAlignmentOptions.BottomLeft);
        xpText = Txt(rw.transform, "XP", new Vector2(1f, 0f), new Vector2(-28f, 48f), new Vector2(180f, 28f), "", UITheme.Role.Caption, TextAlignmentOptions.BottomRight, PaletteUI.TextDim);
        var xpBack = UIShapes.Img(rw.transform, "XP Back", new Vector2(0f, 0f), new Vector2(28f, 24f), new Vector2(504f, 10f), PaletteUI.A(PaletteUI.Text, 0.15f), UIShapes.Rounded(), true);
        xpFill = UIShapes.Img(xpBack.transform, "XP Fill", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(504f, 10f), PaletteUI.Amber, UIShapes.Rounded());
        xpFill.type = Image.Type.Filled; xpFill.fillMethod = Image.FillMethod.Horizontal; xpFill.fillAmount = 0f;

        resultsPanel.SetActive(false);
    }

    void ShowResults()
    {
        if (board) board.gameObject.SetActive(false);   // the podium title + table own the left side now
        string title, sub;
        if (loop.TimeTrial)
        {
            title = loop.NewMedal ? $"{RaceRecords.MedalName(loop.Medal)} MEDAL!" : loop.NewBest ? "NEW RECORD!"
                  : loop.Medal > 0 ? $"SESSION OVER  ·  {RaceRecords.MedalName(loop.Medal)}" : "SESSION OVER";
            sub = $"TIME TRIAL  ·  {TrackName.ToUpperInvariant()}  ·  BEST {RaceManager.FormatTime(loop.BestLap)}";
        }
        else
        {
            int p = loop.PlayerRacer ? loop.PlayerRacer.FinishPosition : 0;
            title = p == 1 ? "MAKOROKOTO!" : loop.Result == PlayerResult.Won ? $"PODIUM  P{p}" : $"FINISHED  P{p}";
            sub = p == 1 ? $"P1  ·  VICTORY IN {TrackName.ToUpperInvariant()}" : $"RACE  ·  {TrackName.ToUpperInvariant()}  ·  {loop.laps} {(loop.laps == 1 ? "LAP" : "LAPS")}";
        }
        panel.SetActive(false);
        HidePause();
        bool first = !resultsPanel.activeSelf;
        resultsPanel.SetActive(true);
        resultsTitle.text = title; resultsSub.text = sub;
        FillResults();
        if (first)
        {
            resultsShownAt = Time.unscaledTime;
            cashShown = -1; cashDone = false; levelSting = false; resultsSkipped = false;
            gantry.SetActive(false);
            bigText.text = ""; subText.text = ""; hintText.text = ""; if (hintPlateGo) hintPlateGo.SetActive(false);
            UITween.Punch(resultsTitle.transform, 1.25f, 0.35f);
            int p = loop.PlayerRacer ? loop.PlayerRacer.FinishPosition : 0;
            // WL #2: a distinct sting per podium place (the steel-drum StingPodium, a whole step lower per place)
            if (!loop.TimeTrial && p >= 1 && p <= loop.podiumPlaces) UISfx.Play(UISfx.Cue.StingPodium, 1f, p == 1 ? 1f : p == 2 ? 0.891f : 0.794f);
            else if (loop.NewMedal) UISfx.Play(UISfx.Cue.StingPodium);
            if (loop.NewBest) UISfx.Play(UISfx.Cue.StingRecord);
            if (!rewarded)
            {
                rewarded = true;
                award = new XpAward { levelBefore = PlayerLevel.Level, before01 = PlayerLevel.Progress01, xpGained = Mathf.Max(0, loop.CreditsEarned) / 10 };
                PlayerLevel.Award(loop.CreditsEarned);
                award.levelAfter = PlayerLevel.Level; award.after01 = PlayerLevel.Progress01;
                VsLastTime();
            }
            BuildRewardItems();
            if (!resultsCam && car) resultsCam = ResultsCam.Begin(transform, car.transform);
            levelText.text = $"LEVEL {award.levelBefore}";
            levelText.color = PaletteUI.Text;
            xpText.text = $"+{award.xpGained:N0} XP";
            xpFill.fillAmount = award.before01;
            hints.gameObject.SetActive(true);
            if (RaceManager.MenuAvailable)
                hints.SetHints((KeyHintBar.Act.Select, "RACE AGAIN"), (KeyHintBar.Act.Restart, "RESTART"), (KeyHintBar.Act.TabLeft, "MAIN MENU"));
            else hints.SetHints((KeyHintBar.Act.Select, "RACE AGAIN"), (KeyHintBar.Act.Restart, "RESTART"));
        }
    }

    void FillResults()
    {
        var rows = loop.Results();
        float fastest = float.MaxValue;
        foreach (var row in rows) if (row.racer.Laps.BestLap > 0f) fastest = Mathf.Min(fastest, row.racer.Laps.BestLap);
        float lead = rows.Count > 0 ? rows[0].time : 0f;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        ResultRowsText.Clear();
#endif
        for (int i = 0; i < MaxRows; i++)
        {
            bool on = i < rows.Count;
            rowBg[i].gameObject.SetActive(on);
            if (!on) continue;
            var row = rows[i]; var r = row.racer;
            string time;
            if (loop.TimeTrial) time = $"{r.Laps.CompletedLaps} lap{(r.Laps.CompletedLaps == 1 ? "" : "s")}";
            else if (row.time <= 0f) time = $"lap {Mathf.Min(r.Laps.Lap, loop.laps)}/{loop.laps}";
            else if (i == 0 || lead <= 0f) time = RaceManager.FormatTime(row.time);
            else time = $"+{row.time - lead:0.00}";
            if (row.projected) time += "*";
            float best = r.Laps.BestLap;
            bool fl = best > 0f && Mathf.Approximately(best, fastest);
            string[] vals = { (i + 1).ToString(), r.number > 0 ? r.number.ToString() : "", r.isPlayer ? "YOU" : r.driverName, r.team, time, RaceManager.FormatTime(best) };
            Color ink = r.isPlayer ? PaletteUI.TextOnLight : PaletteUI.Text;
            for (int c = 0; c < 6; c++)
            {
                var cell = cells[i, c];
                cell.text = c == 2 || c == 3 ? vals[c].ToUpperInvariant() : vals[c];
                cell.color = c == 3 && !r.isPlayer ? PaletteUI.TextDim : ink;
            }
            rowBg[i].color = r.isPlayer ? PaletteUI.Text : PaletteUI.A(PaletteUI.GlassRaised, i % 2 == 0 ? 0.6f : 0.25f);
            flChip[i].gameObject.SetActive(fl);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            ResultRowsText.Add(string.Join("|", vals) + (fl ? "|FL" : ""));
#endif
        }
    }

    // WL #2: "+X vs last time", per track + mode (PlayerPrefs sunscar.lastPayout.<track>.<mode>).
    void VsLastTime()
    {
        string key = $"sunscar.lastPayout.{loop.TrackId}.{loop.ModeId}";
        bool had = PlayerPrefs.HasKey(key);
        int prev = PlayerPrefs.GetInt(key, 0), now = Mathf.Max(0, loop.CreditsEarned);
        PlayerPrefs.SetInt(key, now);   // saved with PlayerLevel's next Save (and on quit)
        PlayerPrefs.Save();
        int d = now - prev;
        if (!had) { vsLast = "FIRST PAYOUT ON THIS TRACK"; vsLastColor = PaletteUI.TextDim; }
        else if (d > 0) { vsLast = $"+{d:N0} CR VS LAST TIME"; vsLastColor = PaletteUI.Positive; }
        else if (d < 0) { vsLast = $"-{-d:N0} CR VS LAST TIME"; vsLastColor = PaletteUI.Negative; }
        else { vsLast = "SAME PAYOUT AS LAST TIME"; vsLastColor = PaletteUI.TextDim; }
    }

    // Line items from RaceManager.CreditItems: the place award splits into POSITION (base) + DIFFICULTY ×n (the
    // multiplier's share); bonuses keep their own line; a race always lists FASTEST LAP (— when missed).
    void BuildRewardItems()
    {
        items.Clear();
        RewardItem? diff = null;
        bool fastest = false;
        foreach (var (why, amount) in loop.CreditItems)
        {
            if (!loop.TimeTrial && why.Length >= 2 && why[0] == 'P' && char.IsDigit(why[1]) && int.TryParse(why.Substring(1), out int p))
            {
                int b = RaceManager.PlaceBase(p);
                items.Add(new RewardItem { label = $"POSITION  ·  P{p}", amount = b, earned = true });
                int d = Mathf.Clamp((int)loop.Difficulty, 0, DiffNames.Length - 1);
                diff = new RewardItem { label = $"DIFFICULTY  ×{RaceManager.DifficultyMult(loop.Difficulty):0.0#}  ·  {DiffNames[d]}", amount = amount - b, earned = true };
                continue;
            }
            fastest |= why == "fastest lap";
            items.Add(new RewardItem { label = why.ToUpperInvariant(), amount = amount, earned = true });
        }
        if (!loop.TimeTrial && !fastest) items.Insert(Mathf.Min(1, items.Count), new RewardItem { label = "FASTEST LAP", earned = false });
        if (diff.HasValue) items.Add(diff.Value);
        if (loop.TimeTrial)
        {
            if (!items.Exists(x => x.label == "PERSONAL BEST")) items.Add(new RewardItem { label = "PERSONAL BEST", earned = false });
            if (!items.Exists(x => x.label.EndsWith("MEDAL"))) items.Add(new RewardItem { label = "NEW MEDAL", earned = false });
        }
        if (items.Count > MaxItems) items.RemoveRange(MaxItems, items.Count - MaxItems);
        for (int i = 0; i < MaxItems; i++)
        {
            bool on = i < items.Count;
            itemRt[i].gameObject.SetActive(on);
            itemGroup[i].alpha = 0f; itemShown[i] = int.MinValue; itemCued[i] = false;
            if (!on) continue;
            itemLabel[i].text = items[i].label;
            itemLabel[i].color = items[i].earned ? PaletteUI.Text : PaletteUI.TextMute;
            itemValue[i].color = !items[i].earned ? PaletteUI.TextMute : items[i].amount < 0 ? PaletteUI.Negative : PaletteUI.Amber;
            itemValue[i].text = "";
        }
        rewardBig.text = ""; creditsText.text = ""; rewardNote.text = "";
        totalPill.transform.localScale = Vector3.one;
        // the TOTAL block sits right under the last line item; the card shrinks to fit (level + XP stay at its foot)
        float dy = (MaxItems - Mathf.Max(3, items.Count)) * 46f;
        rewardsRt.sizeDelta = new Vector2(rewardsRt.sizeDelta.x, RewardsH - dy);
        ((RectTransform)totalLabel.rectTransform.parent).anchoredPosition = new Vector2(28f, -300f + dy);   // Txt = text in a holder RT
        totalPill.rectTransform.anchoredPosition = new Vector2(-205f, -315f + dy);
        ((RectTransform)creditsText.rectTransform.parent).anchoredPosition = new Vector2(28f, -366f + dy);
        ((RectTransform)rewardNote.rectTransform.parent).anchoredPosition = new Vector2(28f, -398f + dy);
    }

    /// <summary>Enter during the reveal: jump to its end state. False once the reveal is over (Enter = RACE AGAIN).</summary>
    bool SkipResults()
    {
        if (!resultsPanel || !resultsPanel.activeSelf || resultsShownAt < 0f) return false;
        if (Time.unscaledTime - resultsShownAt >= RevealEnd) return false;
        resultsShownAt = Time.unscaledTime - RevealEnd - 0.01f;
        resultsSkipped = true;
        UISfx.Play(UISfx.Cue.Confirm);
        return true;
    }

    static string Signed(int v) => v < 0 ? $"-{-v:N0}" : $"+{v:N0}";

    void AnimateResults()
    {
        if (!resultsPanel || !resultsPanel.activeSelf || resultsShownAt < 0f) return;
        float t = Time.unscaledTime - resultsShownAt;
        // rows: staggered slide-in after the podium moment
        for (int i = 0; i < MaxRows; i++)
        {
            float k = Mathf.Clamp01((t - 0.3f - i * 0.06f) / 0.3f);
            float e = Ease.OutCubic(k);
            rowGroup[i].alpha = e;
            var rt = rowBg[i].rectTransform;
            rt.anchoredPosition = new Vector2(12f + (1f - e) * 120f, rt.anchoredPosition.y);
        }
        // line items: each drops in like a rank destination board (scale-y flap + slide), then counts up with CashTick
        for (int i = 0; i < items.Count && i < MaxItems; i++)
        {
            float ti = ItemsStart + i * ItemGap;
            float k = Mathf.Clamp01((t - ti) / ItemIn);
            if (k <= 0f) continue;
            itemGroup[i].alpha = Mathf.Clamp01(k * 2f);
            float e = Ease.OutBack(k, 1.6f);
            itemRt[i].localScale = new Vector3(1f, Mathf.Max(0.05f, e), 1f);
            itemRt[i].anchoredPosition = new Vector2(20f + (1f - Ease.OutCubic(k)) * 60f, itemRt[i].anchoredPosition.y);
            if (!itemCued[i]) { itemCued[i] = true; if (!resultsSkipped) UISfx.Play(UISfx.Cue.TileSlide, 0.7f); }
            var it = items[i];
            int v = it.earned ? Mathf.RoundToInt(it.amount * Ease.OutCubic(Mathf.Clamp01((t - ti - 0.08f) / ItemCount))) : 0;
            if (v != itemShown[i])
            {
                if (itemShown[i] != int.MinValue && v != 0 && !resultsSkipped) UISfx.Play(UISfx.Cue.CashTick, 0.6f);
                itemShown[i] = v;
                itemValue[i].text = !it.earned ? "—" : Signed(v);
            }
        }
        // TOTAL: counts 0 → earned, CashTotal + pill pulse at the end; CreditsText keeps its "CREDITS +x CR · TOTAL y CR" format
        int earned = loop.CreditsEarned;
        float kc = Mathf.Clamp01((t - TotalAt) / TotalCount);
        int shown = t < TotalAt ? -1 : Mathf.RoundToInt(earned * Ease.OutCubic(kc));
        if (shown >= 0 && shown != cashShown)
        {
            if (cashShown >= 0 && shown > 0 && !resultsSkipped) UISfx.Play(UISfx.Cue.CashTick);
            cashShown = shown;
            rewardBig.text = $"+{shown:N0} CR";
            string line = $"CREDITS  +{shown:N0} CR   ·   TOTAL {loop.CreditsBefore + shown:N0} CR";
            if (creditsText.text != line) creditsText.text = line;
        }
        if (kc >= 1f && !cashDone)
        {
            cashDone = true;
            if (earned > 0) UISfx.Play(UISfx.Cue.CashTotal);
            UITween.Punch(totalPill.transform, 1.12f, 0.3f);
            rewardNote.text = vsLast; rewardNote.color = vsLastColor;
        }
        // XP bar: fills from the old progress, wraps on each level-up (sting + punch, LEVEL in amber H2)
        float kx = Mathf.Clamp01((t - XpAt) / XpFill);
        if (kx > 0f)
        {
            int ups = award.LevelUps;
            float total = ups + award.after01 - award.before01;
            float pos = award.before01 + total * Ease.OutCubic(kx);
            int lvl = award.levelBefore + Mathf.Min(ups, Mathf.FloorToInt(pos));
            float frac = ups > 0 && kx >= 1f ? award.after01 : Mathf.Repeat(pos, 1f);
            if (kx >= 1f) { lvl = award.levelAfter; frac = award.after01; }
            xpFill.fillAmount = frac;
            if (lvl > award.levelBefore && !levelSting)
            {
                levelSting = true;
                levelText.text = $"LEVEL {award.levelAfter}  <size=60%>LEVEL UP</size>";
                levelText.color = PaletteUI.Amber;
                UISfx.Play(UISfx.Cue.StingLevelUp);
                UITween.Punch(levelText.transform, 1.3f, 0.3f);
                ShowToast($"LEVEL {award.levelAfter}", "LEVEL UP", PaletteUI.Amber);
            }
        }
    }

    // ================= per frame =================
    readonly System.Text.StringBuilder sb = new System.Text.StringBuilder();
    public string StandingsText()
    {
        sb.Clear();
        if (!tracker) return "";
        foreach (var e in tracker.Standings)
        {
            var r = e.racer;
            string name = r.isPlayer ? "YOU" : r.driverName;
            string time = r.Finished ? RaceManager.FormatTime(r.Laps.FinishTime) : $"lap {Mathf.Min(r.Laps.Lap, loop.laps)}/{loop.laps}";
            sb.Append(r.isPlayer ? "<b>" : "").Append($"P{e.position}  {name}  ·  {time}").Append(r.isPlayer ? "</b>" : "").Append('\n');
        }
        return sb.ToString();
    }

    void Update()
    {
        if (!loop) return;
        float dt = Time.unscaledDeltaTime;

        int lap = Mathf.Min(loop.Lap, loop.laps);
        if (lap != shownLap || loop.laps != shownLaps)
        {
            shownLap = lap; shownLaps = loop.laps;
            if (loop.Unlimited) lapText.SetText("{0}", lap);
            else lapText.SetText("{0}<size=60%>/{1}</size>", lap, loop.laps);
        }

        float raceT = Mathf.Max(0.001f, RewindSystem.Scrubbing && rewind ? loop.RaceTime - (loop.Clock - rewind.PreviewClock) : loop.RaceTime);
        if (rewindChipGroup) UpdateRewind(dt);
        int cs = Centis(raceT);
        if (cs != shownTime) { shownTime = cs; SetTime(timeText, raceT, false); }

        cs = Centis(loop.BestLap);
        if (cs != shownBest) { shownBest = cs; bestText.text = $"BEST LAP {RaceManager.FormatTime(loop.BestLap)}"; }
        cs = Centis(loop.LastLapTime);
        if (cs != shownLast) { shownLast = cs; lastText.text = $"LAST LAP {RaceManager.FormatTime(loop.LastLapTime)}"; }
        if (ttBestText)
        {
            cs = Centis(loop.BestLap);
            if (cs != shownTtBest) { shownTtBest = cs; SetTime(ttBestText, loop.BestLap, true); }
        }

        if (posText)
        {
            int pos = tracker.PlayerPosition, count = tracker.CarCount;
            if (pos != shownPos || count != shownCount)
            {
                if (shownPos > 0 && pos > 0 && loop.State == RaceState.Running)
                {
                    if (pos < shownPos) { UISfx.Play(UISfx.Cue.PositionUp); UITween.Punch(posText.transform, 1.35f, 0.25f); }
                    posText.color = pos < shownPos ? PaletteUI.Positive : PaletteUI.Negative;
                    posFlash = 0.6f;
                }
                shownPos = pos; shownCount = count;
                posString = "POS " + pos + "/" + count;
                posText.SetText("{0}<size=60%>/{1}</size>", pos, count);
            }
            if (posFlash > 0f) { posFlash -= dt; if (posFlash <= 0f) posText.color = PaletteUI.Text; }
        }

        splitTimer -= dt;
        splitGroup.alpha = Mathf.Clamp01(splitTimer * 3f);

        if (board && Time.unscaledTime >= boardNext) { boardNext = Time.unscaledTime + 0.25f; RefreshBoard(); }

        UpdateCluster(dt);
        if (toastQ != null)
        {
            if (toastQ.Hold && (loop.State != RaceState.Running)) toastQ.Hold = false;
            toastQ.Tick(Time.unscaledTime);
        }
        AnimateResults();

        if (gantryHideAt > 0f && Time.unscaledTime > gantryHideAt) { gantryHideAt = -1f; gantry.SetActive(false); }
        UpdateHudGroup(dt);

        bool stuck = loop.State == RaceState.Running && loop.StuckSeconds > loop.stuckHintAfter;
        int hint = stuck ? Mathf.CeilToInt(loop.autoResetAfter - loop.StuckSeconds) : int.MinValue;
        if (hint != shownHint)
        {
            shownHint = hint;
            if (stuck) hintText.SetText("STUCK?  HOLD  S  TO REVERSE   ·   F  TO RESET   ({0})", hint);
            else hintText.text = "";
            if (hintPlateGo) hintPlateGo.SetActive(stuck);
        }

        bigTimer -= dt;
        bigPunch = Mathf.MoveTowards(bigPunch, 0f, dt * 2.5f);
        float a = Mathf.Clamp01(bigTimer * 3f);
        if (callGroup) callGroup.alpha = a;
        bigText.rectTransform.localScale = Vector3.one * (1f + bigPunch * bigPunch);
    }

    float posFlash;

    // F1: the HUD shows only while racing (Countdown / Running, pause included): hidden behind the event card and the
    // results. On: master alpha 1, corners fade in 0.22 s each, 0.04 s apart; the gantry follows. Off: 0.22 s fade.
    void UpdateHudGroup(float dt)
    {
        bool want = loop.State == RaceState.Countdown || loop.State == RaceState.Running;
        if (want != hudShown)
        {
            hudShown = want;
            if (want) { hudRevealAt = Time.unscaledTime; hudGroup.alpha = 1f; foreach (var c in hudCorners) c.alpha = 0f; }
        }
        if (!hudShown) { hudGroup.alpha = Mathf.MoveTowards(hudGroup.alpha, 0f, dt / UITheme.TMed); return; }
        float t = Time.unscaledTime - hudRevealAt;
        for (int i = 0; i < hudCorners.Length; i++) hudCorners[i].alpha = Ease.OutCubic(Mathf.Clamp01((t - i * UITheme.Stagger) / UITheme.TMed));
        if (gantryGroup) gantryGroup.alpha = Mathf.Clamp01((t - 0.16f) / UITheme.TFast);
    }

    // Writes "<mspace>m:ss.cc</mspace>" (or --:--.--) into a reused char buffer: no garbage.
    void SetTime(TMP_Text label, float t, bool small)
    {
        int n = 0;
        for (int i = 0; i < MonoOpen.Length; i++) timeBuf[n++] = MonoOpen[i];
        if (t <= 0f)
        {
            const string dash = "--:--.--";
            for (int i = 0; i < dash.Length; i++) timeBuf[n++] = dash[i];
        }
        else
        {
            int total = Mathf.RoundToInt(t * 100f);
            int m = total / 6000, s = total / 100 % 60, c = total % 100;
            if (m >= 10) timeBuf[n++] = (char)('0' + m / 10 % 10);
            timeBuf[n++] = (char)('0' + m % 10);
            timeBuf[n++] = ':';
            timeBuf[n++] = (char)('0' + s / 10); timeBuf[n++] = (char)('0' + s % 10);
            timeBuf[n++] = '.';
            timeBuf[n++] = (char)('0' + c / 10); timeBuf[n++] = (char)('0' + c % 10);
        }
        for (int i = 0; i < MonoClose.Length; i++) timeBuf[n++] = MonoClose[i];
        label.SetText(timeBuf, 0, n);
    }

    string Gap(int tenths)
    {
        tenths = Mathf.Clamp(tenths, 0, gapCache.Length - 1);
        return gapCache[tenths] ??= "+" + (tenths / 10) + "." + (tenths % 10);
    }

    void RefreshBoard()
    {
        var order = tracker.Standings;
        int n = order.Count;
        float leadProg = n > 0 ? order[0].progress : 0f;
        float leadSpeed = n > 0 && order[0].car ? Mathf.Max(15f, order[0].car.Speed) : 15f;
        for (int i = 0; i < BoardRows; i++)
        {
            bool on = i < n;
            if (boardRow[i].gameObject.activeSelf != on) boardRow[i].gameObject.SetActive(on);
            if (!on) continue;
            var e = order[i];
            var r = e.racer;
            if (r != boardRacer[i])
            {
                boardRacer[i] = r;
                boardCode[i].text = r && codes.TryGetValue(r, out var code) ? code : "";
                boardLivery[i].color = r && liveries.TryGetValue(r, out var col) ? col : PaletteUI.Text;
                bool pl = r && r.isPlayer;
                boardIsPlayer[i] = pl;
                boardRow[i].color = pl ? PaletteUI.Text : PaletteUI.A(PaletteUI.Glass, 0.72f);
                Color ink = pl ? PaletteUI.TextOnLight : PaletteUI.Text;
                boardPos[i].color = ink; boardCode[i].color = ink;
                boardGap[i].color = pl ? PaletteUI.A(PaletteUI.TextOnLight, 0.75f) : PaletteUI.TextDim;
                if (pl) boardLivery[i].color = PaletteUI.Amber;
                boardGapShown[i] = int.MinValue;
            }
            int tenths = i == 0 ? -1 : r && r.Finished ? -2 : Mathf.Max(0, Mathf.RoundToInt((leadProg - e.progress) / leadSpeed * 10f));
            if (tenths != boardGapShown[i])
            {
                boardGapShown[i] = tenths;
                boardGap[i].text = tenths == -1 ? "LEADER" : tenths == -2 ? "FINISHED" : Gap(tenths);
            }
        }
    }

    void UpdateCluster(float dt)
    {
        if (!car) return;
        var d = car.Drivetrain;
        int gear = car.Gear;
        gauge.Set(GameSettings.MphOn ? car.SpeedKmh * 0.621371f : car.SpeedKmh, car.Rpm01, gear, dt);
        int manual = d != null && !d.Automatic ? 1 : 0;
        if (manual != shownManual) { shownManual = manual; manualText.text = manual == 1 ? "M" : ""; }

        ShiftLightOn = d != null && gear > 0 && gear < d.GearCount && car.Rpm >= d.config.autoUpRpm - 400f;

        UpdateNitro(dt);
        if (car.abs != stripAbs || car.tractionControl != stripTcs) { stripAbs = car.abs; stripTcs = car.tractionControl; strip.SetAssists(stripAbs, stripTcs); }
        strip.Tick(dt, car.AbsActive, car.TcsActive, NitroBarFill, car.config ? car.config.nitroMinActivation : 0.1f, nitro && nitro.Active);

        // big hit (v_n > 15 m/s): 0.15 s dial shake (GDD §6.2 — racing has no hit-stop)
        float since = impact ? Time.time - impact.LastBigHitTime : 10f;
        speedShake = since < 0.15f ? 1f - since / 0.15f : 0f;
        gaugeRt.anchoredPosition = gaugeHome + (speedShake > 0f
            ? new Vector2(Mathf.Sin(Time.unscaledTime * 90f), Mathf.Cos(Time.unscaledTime * 70f)) * 8f * speedShake : Vector2.zero);
    }

    bool stripAbs = true, stripTcs = true;
    const float StripLift = 44f;   // gauge bottom above the HUD gutter (the status strip + gear ring sit under it)

    void OnNitroDenied() => nitroDeniedFlash = 0.4f;

    void UpdateNitro(float dt)
    {
        float tank = nitro ? nitro.Tank : 0f;
        NitroBarFill = tank;
        nitroRing.fillAmount = tank * NitroSweep / 360f;
        nitroDeniedFlash -= dt;
        Color c = Color.Lerp(PaletteUI.Nitro, PaletteUI.NitroFull, tank);
        if (tank >= 0.999f) c = Color.Lerp(c, PaletteUI.Text, 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f)));
        if (nitro && nitro.Active) c = Color.Lerp(c, PaletteUI.Text, 0.3f);
        nitroRing.color = c;
        nitroTrack.color = nitroDeniedFlash > 0f && Mathf.Repeat(nitroDeniedFlash * 10f, 1f) < 0.5f
            ? PaletteUI.A(PaletteUI.Redline, 0.85f) : PaletteUI.A(PaletteUI.Text, 0.12f);
    }
}
