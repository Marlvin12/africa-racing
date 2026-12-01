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
    Toast[] toasts = new Toast[2];
    int nextToast;

    // ---- centre ----
    TMP_Text bigText, subText, hintText;
    float bigTimer, bigPunch;

    // ---- cluster ----
    public const int RpmSegments = 20;   // kept for API stability (the tach arc replaced the segment bar)
    CircularGauge gauge;
    RectTransform gaugeRt;
    Vector2 gaugeHome;
    Image nitroRing, nitroTrack;
    TMP_Text manualText, absText, tcsText;
    float absHold, tcsHold, nitroDeniedFlash, speedShake;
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

    // ---- minimap ----
    MinimapView minimap;
    Transform hudRoot;   // the HUD canvas (the RaceHUD object may carry other children, e.g. the engine synth)

    // ---- countdown gantry ----
    GameObject gantry;
    readonly Image[] pods = new Image[3], podGlow = new Image[3];
    float gantryHideAt = -1f;

    // ---- intro card (`panel`: Verify.RaceShot hides it by reflection) ----
    GameObject panel;
    TMP_Text panelTitle, panelBody, panelHint, panelCaption;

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

        // Top-centre slanted banner
        banner = SlantBanner.Create(root, new Vector2(0.5f, 1f), new Vector2(0f, -40f),
            race ? new[] { "POSITION", "LAP", "TIME" } : new[] { "LAP", "TIME", "BEST" }, 200f, 84f);
        if (race) { posText = banner.Value(0); lapText = banner.Value(1); timeText = banner.Value(2); }
        else { lapText = banner.Value(0); timeText = banner.Value(1); ttBestText = banner.Value(2); ttBestText.fontSize = 36f; }
        timeText.fontSize = 40f;

        // Delta chip under the banner
        var chip = UIShapes.Glass(root, "Delta Chip", new Vector2(0.5f, 1f), new Vector2(0f, -136f), new Vector2(220f, 44f), 0.8f);
        splitGroup = chip.gameObject.AddComponent<CanvasGroup>(); splitGroup.alpha = 0f;
        splitText = UIShapes.Text(chip.transform, "", UITheme.Role.Number, TextAlignmentOptions.Center);
        splitText.fontSize = 30f;

        // Top-left leaderboard (Circuit Race)
        if (race) BuildBoard(root);

        // Top-right BEST / LAST plate + toasts
        var tr = UIShapes.Glass(root, "Lap Plate", new Vector2(1f, 1f), new Vector2(-UITheme.HudGutter, -40f), new Vector2(300f, 84f), 0.72f, 0f, true);
        bestText = Txt(tr.transform, "Best", new Vector2(0f, 1f), new Vector2(20f, -10f), new Vector2(270f, 34f), "BEST LAP --:--.--", UITheme.Role.H3, TextAlignmentOptions.Left);
        bestText.fontSize = 28f; bestText.characterSpacing = 1f;
        lastText = Txt(tr.transform, "Last", new Vector2(0f, 0f), new Vector2(20f, 10f), new Vector2(270f, 28f), "LAST LAP --:--.--", UITheme.Role.Caption, TextAlignmentOptions.Left, PaletteUI.TextDim);
        lastText.characterSpacing = 4f;
        toasts[0] = Toast.Create(root, new Vector2(1f, 1f), new Vector2(-UITheme.HudGutter, -140f));
        toasts[1] = Toast.Create(root, new Vector2(1f, 1f), new Vector2(-UITheme.HudGutter, -216f));

        BuildCluster(root);

        // Minimap is built in Start (the racers list is final after RaceManager.Start).

        // Centre call-outs
        bigText = Txt(root, "Big", new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1600f, 240f), "", UITheme.Role.Hero, TextAlignmentOptions.Center);
        subText = Txt(root, "Sub", new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1600f, 60f), "", UITheme.Role.H3, TextAlignmentOptions.Center, PaletteUI.TextDim);
        hintText = Txt(root, "Stuck Hint", new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1400f, 50f), "", UITheme.Role.H3, TextAlignmentOptions.Center, PaletteUI.Amber);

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
        gauge = CircularGauge.Create(root, new Vector2(1f, 0f), new Vector2(-UITheme.HudGutter - 12f, UITheme.HudGutter + 12f), 300f, GameSettings.MphOn ? 200f : 300f);
        gauge.SetUnits(GameSettings.MphOn);   // Settings → Display → Units
        gaugeRt = (RectTransform)gauge.transform;
        gaugeHome = gaugeRt.anchoredPosition;
        // SUNSCAR BOOST: a thin 300° ring around the dial (324 Ø), Nitro → NitroFull
        nitroTrack = NitroArc(gaugeRt, "Nitro Track", PaletteUI.A(PaletteUI.Text, 0.12f));
        nitroTrack.fillAmount = NitroSweep / 360f;
        nitroRing = NitroArc(gaugeRt, "Nitro Ring", PaletteUI.Nitro);
        var boostRt = UIShapes.RT(gaugeRt, "Boost Label", new Vector2(0.5f, 0.5f), new Vector2(-150f, -170f), new Vector2(90f, 20f));
        UIShapes.Text(boostRt, "BOOST", UITheme.Role.Micro, TextAlignmentOptions.Right, PaletteUI.TextDim);
        // M badge right of the gear ring; ABS / TCS pips left of the dial
        manualText = Txt(gaugeRt, "Manual", new Vector2(0.5f, 0.5f), new Vector2(52f, -129f), new Vector2(40f, 30f), "", UITheme.Role.H3, TextAlignmentOptions.Center, PaletteUI.Amber);
        absText = Txt(root, "ABS", new Vector2(1f, 0f), new Vector2(-370f, 92f), new Vector2(60f, 24f), "ABS", UITheme.Role.Caption, TextAlignmentOptions.Right, PaletteUI.Amber);
        tcsText = Txt(root, "TCS", new Vector2(1f, 0f), new Vector2(-370f, 62f), new Vector2(60f, 24f), "TCS", UITheme.Role.Caption, TextAlignmentOptions.Right, PaletteUI.Amber);
        absText.characterSpacing = tcsText.characterSpacing = 4f;
        if (car) { nitro = car.Nitro ? car.Nitro : car.GetComponent<NitroSystem>(); impact = car.GetComponent<ImpactFX>(); }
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
        // B17 A125 (§8.2-A44): lower-third card (was a 960x440 block over the car): title, caption, 3 key hints, prompt.
        // The full control list lives in the pause screen's CONTROLS panel.
        var card = UIShapes.Glass(root, "Intro Card", new Vector2(0.5f, 0f), new Vector2(0f, 104f), new Vector2(960f, 192f), 0.72f, 0f, true);
        panel = card.gameObject;
        panelTitle = Txt(card.transform, "Title", new Vector2(0f, 1f), new Vector2(44f, -14f), new Vector2(880f, 64f), "", UITheme.Role.Display, TextAlignmentOptions.TopLeft);
        panelTitle.enableAutoSizing = true; panelTitle.fontSizeMin = 36f; panelTitle.fontSizeMax = 58f;
        panelCaption = Txt(card.transform, "Caption", new Vector2(0f, 1f), new Vector2(48f, -80f), new Vector2(880f, 26f), "", UITheme.Role.Caption, TextAlignmentOptions.TopLeft, PaletteUI.Amber);
        UIShapes.FlagStripe(card.transform, new Vector2(0f, 1f), new Vector2(48f, -110f), 200f);
        panelBody = Txt(card.transform, "Body", new Vector2(0f, 1f), new Vector2(48f, -120f), new Vector2(880f, 32f), "", UITheme.Role.Body, TextAlignmentOptions.TopLeft, PaletteUI.TextDim);
        panelBody.textWrappingMode = TextWrappingModes.NoWrap; panelBody.fontSize = 24f;
        panelHint = Txt(card.transform, "Hint", new Vector2(0f, 0f), new Vector2(48f, 14f), new Vector2(880f, 34f), "", UITheme.Role.H3, TextAlignmentOptions.BottomLeft);
        panelHint.fontSize = 26f;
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
                       "<color=#F2F2F2>F</color>   reset car   <color=#F2F2F2>C</color>   camera";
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
                string code = r.isPlayer ? "YOU" : !string.IsNullOrEmpty(r.code) ? r.code.ToUpperInvariant()
                            : r.driverName.Length > 3 ? r.driverName.Substring(0, 3).ToUpperInvariant() : r.driverName.ToUpperInvariant();
                codes[r] = code;
                var paint = r.GetComponentInChildren<CarPaint>();
                liveries[r] = r.isPlayer ? PaletteUI.Text : paint && paint.solid ? paint.color : fallback[k++ % fallback.Length];
            }
        var path = tracker && tracker.path ? tracker.path : FindFirstObjectByType<TrackPath>();
        if (path && path.Count > 2)
        {
            minimap = MinimapView.Create(hudRoot, new Vector2(0f, 0f), new Vector2(UITheme.HudGutter, UITheme.HudGutter), path, 220f);
            minimap.transform.SetSiblingIndex(1);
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
        var chip = UIShapes.Glass(root, "Rewind Chip", new Vector2(0f, 0f), new Vector2(UITheme.HudGutter, UITheme.HudGutter + 236f), new Vector2(220f, 42f), 0.78f);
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
                panel.SetActive(false); PauseMenuText = "";
                hints.gameObject.SetActive(false);
                break;
            case RaceState.Running:
                panel.SetActive(false); PauseMenuText = "";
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
        bigText.fontSize = UITheme.Hero * 1.4f;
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
            bigText.color = PaletteUI.Text; bigText.fontSize = UITheme.Hero;
            Call(n + 1 == loop.laps ? "FINAL LAP" : "LAP " + (n + 1), "LAP TIME " + RaceManager.FormatTime(t), 1.6f, 1.35f);
            if (n + 1 == loop.laps) ShowToast("FINAL LAP", "LAST TIME AROUND", PaletteUI.Text);
        }
        _ = best;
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

    public void ShowToast(string title, string sub, Color accent)
    {
        var t = toasts[nextToast]; nextToast = (nextToast + 1) % toasts.Length;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        LastToast = title + "|" + sub;
#endif
        if (t) t.Show(title, sub, accent);
    }

    void Call(string big, string sub, float seconds, float punch)
    {
        bigText.text = big; subText.text = sub; bigTimer = seconds; bigPunch = punch - 1f;
    }

    string TrackName => loop.track ? loop.track.displayName : "Savanna Circuit";

    string MedalLine()
    {
        var m = RaceRecords.Medals(loop.TrackId);
        return m.Length < 3 ? "BEAT YOUR BEST" : $"GOLD {m[0]:0.0}  ·  SILVER {m[1]:0.0}  ·  BRONZE {m[2]:0.0} S";
    }

    static readonly string[] DiffNames = { "EASY", "MEDIUM", "HARD" };

    void ShowIntro()
    {
        panel.SetActive(true);
        panelTitle.text = TrackName.ToUpperInvariant();
        int d = Mathf.Clamp((int)loop.Difficulty, 0, DiffNames.Length - 1);
        panelCaption.text = loop.TimeTrial
            ? $"TIME TRIAL  ·  {(loop.Unlimited ? "UNLIMITED LAPS" : loop.laps + " LAPS")}  ·  {MedalLine()}"
            : $"RACE  ·  {loop.laps} LAPS  ·  {DiffNames[d]}  ·  {Mathf.Max(1, loop.Racers.Count)} CARS  ·  PODIUM P1–P{loop.podiumPlaces}";
        panelBody.text = "<color=#F2F2F2>W/S</color>  drive      <color=#F2F2F2>A/D</color>  steer      <color=#F2F2F2>SHIFT</color>  boost      <size=80%>all controls in pause (ESC)</size>";
        panelHint.text = "PRESS  ENTER  TO RACE";
        hints.gameObject.SetActive(true);
        hints.SetHints((KeyHintBar.Act.Select, "START"), (KeyHintBar.Act.Pause, "PAUSE"));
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
    bool rewarded, cashDone, levelSting;
    int cashShown = -1;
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

        // Rewards card (right)
        var rw = UIShapes.Glass(rr, "Rewards", new Vector2(1f, 1f), new Vector2(-UITheme.Gutter, -284f), new Vector2(560f, h), 0.78f, 0f, true);
        rewardsRt = rw.rectTransform;
        Txt(rw.transform, "Head", new Vector2(0f, 1f), new Vector2(28f, -12f), new Vector2(500f, 26f), "REWARDS", UITheme.Role.Caption, TextAlignmentOptions.Left, PaletteUI.TextDim);
        rewardBig = Txt(rw.transform, "Big", new Vector2(0f, 1f), new Vector2(28f, -44f), new Vector2(504f, 96f), "", UITheme.Role.Display, TextAlignmentOptions.Left, PaletteUI.Amber);
        rewardBig.fontSize = 84f;
        creditsText = Txt(rw.transform, "Credits", new Vector2(0f, 1f), new Vector2(28f, -146f), new Vector2(504f, 80f), "", UITheme.Role.Body, TextAlignmentOptions.TopLeft);
        creditsText.font = UITheme.HeadingFont; creditsText.fontSize = 26f; creditsText.textWrappingMode = TextWrappingModes.Normal;
        rewardNote = Txt(rw.transform, "Note", new Vector2(0f, 1f), new Vector2(28f, -232f), new Vector2(504f, 60f), "", UITheme.Role.Body, TextAlignmentOptions.TopLeft, PaletteUI.TextDim);
        rewardNote.fontSize = 22f; rewardNote.textWrappingMode = TextWrappingModes.Normal;
        levelText = Txt(rw.transform, "Level", new Vector2(0f, 0f), new Vector2(28f, 44f), new Vector2(300f, 40f), "", UITheme.Role.H2, TextAlignmentOptions.BottomLeft);
        xpText = Txt(rw.transform, "XP", new Vector2(1f, 0f), new Vector2(-28f, 48f), new Vector2(220f, 28f), "", UITheme.Role.Caption, TextAlignmentOptions.BottomRight, PaletteUI.TextDim);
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
            sub = p == 1 ? $"P1  ·  VICTORY IN {TrackName.ToUpperInvariant()}" : $"RACE  ·  {TrackName.ToUpperInvariant()}  ·  {loop.laps} LAPS";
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
            cashShown = -1; cashDone = false; levelSting = false;
            gantry.SetActive(false);
            bigText.text = ""; subText.text = "";
            UITween.Punch(resultsTitle.transform, 1.25f, 0.35f);
            int p = loop.PlayerRacer ? loop.PlayerRacer.FinishPosition : 0;
            if ((!loop.TimeTrial && p >= 1 && p <= loop.podiumPlaces) || loop.NewMedal) UISfx.Play(UISfx.Cue.StingPodium);
            if (loop.NewBest) UISfx.Play(UISfx.Cue.StingRecord);
            if (!rewarded)
            {
                rewarded = true;
                award = new XpAward { levelBefore = PlayerLevel.Level, before01 = PlayerLevel.Progress01, xpGained = Mathf.Max(0, loop.CreditsEarned) / 10 };
                PlayerLevel.Award(loop.CreditsEarned);
                award.levelAfter = PlayerLevel.Level; award.after01 = PlayerLevel.Progress01;
            }
            levelText.text = $"LEVEL {award.levelBefore}";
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
        // credits count-up (0 → earned over 1.2 s), CashTick per shown change (UISfx rate-limits to 20 Hz), CashTotal at the end
        int earned = loop.CreditsEarned;
        float kc = Mathf.Clamp01((t - 0.6f) / 1.2f);
        int shown = Mathf.RoundToInt(earned * Ease.OutCubic(kc));
        if (shown != cashShown)
        {
            if (cashShown >= 0 && shown > 0) UISfx.Play(UISfx.Cue.CashTick);
            cashShown = shown;
            rewardBig.text = $"+{shown:N0} CR";
            string line = $"CREDITS  +{shown:N0} CR   ·   TOTAL {loop.CreditsBefore + shown:N0} CR";
            if (creditsText.text != line) creditsText.text = line;
        }
        if (kc >= 1f && !cashDone)
        {
            cashDone = true;
            if (earned > 0) { UISfx.Play(UISfx.Cue.CashTotal); UITween.Punch(rewardBig.transform, 1.12f, 0.25f); }
            rewardNote.text = "";   // the note already rides on the credits line (CreditsText format kept for Verify)
            if (loop.CreditsNote.Length > 0) creditsText.text += $"\n<size=22>{loop.CreditsNote}</size>";
        }
        // XP bar: fills from the old progress, wraps on each level-up (sting + punch)
        float kx = Mathf.Clamp01((t - 1.9f) / 1.0f);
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
                levelText.text = $"LEVEL {award.levelAfter}";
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
        AnimateResults();

        if (gantryHideAt > 0f && Time.unscaledTime > gantryHideAt) { gantryHideAt = -1f; gantry.SetActive(false); }
        if (panel.activeSelf) panelHint.alpha = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f / 1.6f));

        bool stuck = loop.State == RaceState.Running && loop.StuckSeconds > loop.stuckHintAfter;
        int hint = stuck ? Mathf.CeilToInt(loop.autoResetAfter - loop.StuckSeconds) : int.MinValue;
        if (hint != shownHint)
        {
            shownHint = hint;
            if (stuck) hintText.SetText("STUCK?  HOLD  S  TO REVERSE   ·   F  TO RESET   ({0})", hint);
            else hintText.text = "";
        }

        bigTimer -= dt;
        bigPunch = Mathf.MoveTowards(bigPunch, 0f, dt * 2.5f);
        float a = Mathf.Clamp01(bigTimer * 3f);
        bigText.alpha = a; subText.alpha = a;
        bigText.rectTransform.localScale = Vector3.one * (1f + bigPunch * bigPunch);
    }

    float posFlash;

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
        absHold = car.AbsActive ? 0.15f : absHold - dt;
        tcsHold = car.TcsActive ? 0.15f : tcsHold - dt;
        absText.alpha = absHold > 0f ? 1f : 0.2f;
        tcsText.alpha = tcsHold > 0f ? 1f : 0.2f;

        // big hit (v_n > 15 m/s): 0.15 s dial shake (GDD §6.2 — racing has no hit-stop)
        float since = impact ? Time.time - impact.LastBigHitTime : 10f;
        speedShake = since < 0.15f ? 1f - since / 0.15f : 0f;
        gaugeRt.anchoredPosition = gaugeHome + (speedShake > 0f
            ? new Vector2(Mathf.Sin(Time.unscaledTime * 90f), Mathf.Cos(Time.unscaledTime * 70f)) * 8f * speedShake : Vector2.zero);
    }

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
