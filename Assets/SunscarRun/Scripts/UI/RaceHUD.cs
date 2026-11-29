using TMPro;
using UnityEngine;
using UnityEngine.UI;

// uGUI + TextMeshPro HUD, built at runtime from the palette. Subscribes to RaceManager.
public class RaceHUD : MonoBehaviour
{
    public RaceManager loop;
    public CarController car;
    public PositionTracker tracker;

    TMP_Text posText, lapText, timeText, parText, speedText, bestText, bigText, subText, hintText, splitText;
    float splitTimer;
    /// <summary>The Time Trial split popup ("S2  −0.31"), empty when hidden.</summary>
    public string SplitText => splitText && splitTimer > 0f ? splitText.text : "";
    /// <summary>The credits line on the results screen (count-up), for tests.</summary>
    public string CreditsText => creditsText ? creditsText.text : "";
    GameObject panel;
    TMP_Text panelTitle, panelBody, panelHint;
    float bigTimer, bigPunch;

    // Bottom-right cluster (GAME_DESIGN_PLAN §6.6): speed, gear circle, 20-segment RPM bar, shift light, M / ABS / TCS.
    public const int RpmSegments = 20;
    TMP_Text gearText, manualText, absText, tcsText;
    Image shiftLight;
    readonly Image[] rpmSeg = new Image[RpmSegments];
    readonly float[] rpmLit = new float[RpmSegments];
    float absHold, tcsHold;
    int shownSpeed = -1, shownGear = int.MinValue, shownManual = -1;
    // Last values written to the top texts: strings are rebuilt only when these change (centiseconds for times).
    int shownLap = -1, shownLaps = -1, shownTime = int.MinValue, shownLeft = int.MinValue, shownBest = int.MinValue;
    int shownPos = -1, shownCount = -1, shownHint = int.MinValue;

    /// <summary>Text on the race position plate ("POS 3/6"), empty when there is no tracker.</summary>
    public string PosText => posText ? posText.text : "";
    /// <summary>Width the position text needs vs the width its plate gives it (preferred &lt;= available means no overflow).</summary>
    public float PosTextPreferredWidth => posText ? posText.GetPreferredValues(posText.text).x : 0f;
    public float PosTextAvailableWidth => posText ? posText.rectTransform.rect.width - 24f : 0f;

    static int Centis(float t) => Mathf.RoundToInt(Mathf.Clamp(t, -1e6f, 1e6f) * 100f);

    /// <summary>Text in the gear circle ("R", "N", "1".."6").</summary>
    public string GearText => gearText ? gearText.text : "";
    /// <summary>Lit fraction of the RPM bar, 0..1 (sum of the segments' lit fractions / segment count).</summary>
    public float RpmBarFill { get; private set; }
    public bool ShiftLightOn { get; private set; }
    /// <summary>SUNSCAR BOOST bar fill 0..1 (== the player's NitroSystem.Tank).</summary>
    public float NitroBarFill { get; private set; }
    const float NitroBarWidth = 300f;
    Image nitroFill, nitroBack;
    float nitroDeniedFlash, shownNitro = -1f, speedShake;
    NitroSystem nitro;
    ImpactFX impact;
    Vector2 speedBasePos;

    public static string GearLabel(int gear) => gear < 0 ? "R" : gear == 0 ? "N" : gear.ToString();

    void Awake()
    {
        var root = UIKit.CreateCanvas(transform);

        // Top-left: lap + best
        var tl = UIKit.Plate(root, new Vector2(0, 1), new Vector2(40, -40), new Vector2(360, 130));
        lapText  = UIKit.Label(tl, "LAP 1/3", 54, TextAlignmentOptions.TopLeft, new Vector2(24, -12), Palette.CarSecondary, FontStyles.Bold);
        bestText = UIKit.Label(tl, "BEST LAP --:--.--", 26, TextAlignmentOptions.TopLeft, new Vector2(24, -80), Palette.Accent);

        // Next to it: race position
        if (tracker && !(loop && loop.TimeTrial))
        {
            // 300 px wide: "POS 6/6" at 54 px bold needs ~250 px plus the 24 px inset (240 overflowed at 1280×720).
            var tp = UIKit.Plate(root, new Vector2(0, 1), new Vector2(420, -40), new Vector2(300, 130));
            posText = UIKit.Label(tp, "POS -/-", 54, TextAlignmentOptions.TopLeft, new Vector2(24, -12), Palette.CarSecondary, FontStyles.Bold);
            UIKit.Label(tp, "POSITION", 26, TextAlignmentOptions.TopLeft, new Vector2(24, -80), Palette.Accent);
        }

        // Top-center: clock + par
        var tc = UIKit.Plate(root, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(440, 130));
        timeText = UIKit.Label(tc, "0:00.00", 64, TextAlignmentOptions.Top, new Vector2(0, -8), Palette.CarSecondary, FontStyles.Bold);
        parText  = UIKit.Label(tc, "TIME LEFT 3:00", 26, TextAlignmentOptions.Top, new Vector2(0, -84), Palette.Accent);
        // Time Trial split popup under the clock (green faster / red slower / purple best-ever sector)
        splitText = UIKit.Label(tc, "", 44, TextAlignmentOptions.Top, new Vector2(0, -150), Palette.CarSecondary, FontStyles.Bold);

        BuildCluster(root);

        // Center: big call-outs
        bigText = UIKit.Label(root, "", 150, TextAlignmentOptions.Center, new Vector2(0, 120), Palette.Accent, FontStyles.Bold, true);
        subText = UIKit.Label(root, "", 36, TextAlignmentOptions.Center, new Vector2(0, 20), Palette.CarSecondary, FontStyles.Normal, true);

        // Stuck hint, bottom centre
        hintText = UIKit.Label(root, "", 34, TextAlignmentOptions.Center, new Vector2(0, -380), Palette.Accent, FontStyles.Bold, true);

        // Title / end / pause panel
        panel = UIKit.Plate(root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 460)).gameObject;
        panelTitle = UIKit.Label(panel.transform, "", 96, TextAlignmentOptions.Top, new Vector2(0, -40), Palette.Accent, FontStyles.Bold);
        panelBody  = UIKit.Label(panel.transform, "", 34, TextAlignmentOptions.Top, new Vector2(0, -170), Palette.CarSecondary);
        panelHint  = UIKit.Label(panel.transform, "", 30, TextAlignmentOptions.Bottom, new Vector2(0, 36), Palette.Accent);
        panelHint.rectTransform.anchorMin = new Vector2(0.5f, 0); panelHint.rectTransform.anchorMax = new Vector2(0.5f, 0);
        panelHint.rectTransform.pivot = new Vector2(0.5f, 0);

        // Pause items (GAME_DESIGN_PLAN §7.4), selected = Accent fill + Shadow text
        for (int i = 0; i < pauseRows.Length; i++)
        {
            pauseRows[i] = UIKit.Rect(panel.transform, "Pause Item " + i, new Vector2(0.5f, 1f), new Vector2(0, -150 - i * 68), new Vector2(520, 58), Palette.WithAlpha(Palette.Shadow, 0.6f));
            pauseLabels[i] = UIKit.Label(pauseRows[i].transform, "", 36, TextAlignmentOptions.Center, Vector2.zero, Palette.CarSecondary, FontStyles.Bold);
            pauseRows[i].gameObject.SetActive(false);
        }

        BuildResults(root);
    }

    readonly Image[] pauseRows = new Image[4];
    readonly TMP_Text[] pauseLabels = new TMP_Text[4];
    /// <summary>The pause menu as shown ("RESUME|*RESTART|QUIT TO MENU", * = selected), empty when hidden.</summary>
    public string PauseMenuText { get; private set; } = "";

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
        var parts = new System.Collections.Generic.List<string>();
        for (int i = 0; i < pauseRows.Length; i++)
        {
            bool vis = i < items.Length && (items[i] != RaceManager.PauseItem.QuitToMenu || RaceManager.MenuAvailable);
            pauseRows[i].gameObject.SetActive(vis);
            if (!vis) continue;
            bool sel = i == loop.PauseIndex;
            pauseLabels[i].text = PauseLabel(items[i]);
            pauseLabels[i].color = sel ? Palette.Shadow : Palette.WithAlpha(Palette.CarSecondary, 0.8f);
            pauseLabels[i].outlineWidth = sel ? 0f : 0.15f;
            pauseRows[i].color = sel ? Palette.Accent : Palette.WithAlpha(Palette.Shadow, 0.6f);
            pauseRows[i].rectTransform.localScale = Vector3.one * (sel ? 1.06f : 1f);
            parts.Add((sel ? "*" : "") + pauseLabels[i].text);
        }
        PauseMenuText = string.Join("|", parts);
    }

    // ---- Results table (GAME_DESIGN_PLAN §4.1): POS · # · DRIVER · TEAM · TIME / GAP · BEST LAP ----
    const int MaxRows = 6;
    const float RowH = 58f, TableW = 1400f;
    static readonly float[] ColX = { 28f, 120f, 220f, 640f, 1000f, 1210f };
    GameObject resultsPanel;
    TMP_Text resultsTitle, resultsHint, creditsText;
    readonly Image[] rowBg = new Image[MaxRows];
    readonly CanvasGroup[] rowGroup = new CanvasGroup[MaxRows];
    readonly TMP_Text[,] cells = new TMP_Text[MaxRows, 6];
    readonly Image[] flChip = new Image[MaxRows];
    float resultsShownAt = -1f;
    /// <summary>One string per visible results row ("POS|#|DRIVER|TEAM|TIME|BEST|FL"), for tests.</summary>
    public readonly System.Collections.Generic.List<string> ResultRowsText = new System.Collections.Generic.List<string>();

    void BuildResults(Transform root)
    {
        float h = 190f + RowH * (MaxRows + 1) + 120f;
        var plate = UIKit.Plate(root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(TableW, h));
        resultsPanel = plate.gameObject;
        resultsTitle = UIKit.Label(plate, "", 84, TextAlignmentOptions.Top, new Vector2(0, -28), Palette.Accent, FontStyles.Bold);
        string[] head = { "POS", "#", "DRIVER", "TEAM", "TIME / GAP", "BEST LAP" };
        float top = -150f;
        for (int c = 0; c < head.Length; c++)
            UIKit.Label(plate, head[c], 26, TextAlignmentOptions.TopLeft, new Vector2(ColX[c], top), Palette.Accent, FontStyles.Bold);
        for (int r = 0; r < MaxRows; r++)
        {
            var bg = UIKit.Rect(plate, "Row " + r, new Vector2(0.5f, 1f), new Vector2(0, top - 44f - r * RowH), new Vector2(TableW - 40f, RowH - 6f),
                                Palette.WithAlpha(Palette.Shadow, r % 2 == 0 ? 0.55f : 0.3f));
            rowBg[r] = bg;
            rowGroup[r] = bg.gameObject.AddComponent<CanvasGroup>();
            for (int c = 0; c < 6; c++)
                cells[r, c] = UIKit.Label(bg.transform, "", 32, TextAlignmentOptions.MidlineLeft, new Vector2(ColX[c] - 20f, 0), Palette.CarSecondary,
                                          c == 2 ? FontStyles.Bold : FontStyles.Normal);
            // Fastest-lap chip next to the best lap
            var chip = UIKit.Rect(bg.transform, "Fastest Lap", new Vector2(0f, 0.5f), new Vector2(ColX[5] + 95f, 0f), new Vector2(54f, 36f), Palette.ZimBlack);
            UIKit.Label(chip.transform, "FL", 24, TextAlignmentOptions.Center, Vector2.zero, Palette.Accent, FontStyles.Bold);
            flChip[r] = chip;
        }
        resultsHint = UIKit.Label(plate, "", 30, TextAlignmentOptions.Bottom, new Vector2(0, 28), Palette.Accent);
        creditsText = UIKit.Label(plate, "", 34, TextAlignmentOptions.Bottom, new Vector2(0, 78), Palette.CarSecondary, FontStyles.Bold);
        resultsPanel.SetActive(false);
    }

    void FillResults()
    {
        var rows = loop.Results();
        float fastest = float.MaxValue;
        foreach (var row in rows) if (row.racer.Laps.BestLap > 0f) fastest = Mathf.Min(fastest, row.racer.Laps.BestLap);
        float lead = rows.Count > 0 ? rows[0].time : 0f;
        ResultRowsText.Clear();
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
            Color text = r.isPlayer ? Palette.Shadow : Palette.CarSecondary;
            // Player row: Accent fill with Shadow text (GAME_DESIGN_PLAN §4.1), every cell bold so none reads pale.
            for (int c = 0; c < 6; c++)
            {
                var cell = cells[i, c];
                cell.text = vals[c]; cell.color = text;
                cell.fontStyle = r.isPlayer || c == 2 ? FontStyles.Bold : FontStyles.Normal;
                cell.outlineWidth = r.isPlayer ? 0.2f : 0.15f; cell.outlineColor = Palette.Shadow;
            }
            rowBg[i].color = r.isPlayer ? Palette.Accent : Palette.WithAlpha(Palette.Shadow, i % 2 == 0 ? 0.55f : 0.3f);
            flChip[i].gameObject.SetActive(fl);
            ResultRowsText.Add(string.Join("|", vals) + (fl ? "|FL" : ""));
        }
    }

    void AnimateResults()
    {
        if (!resultsPanel || !resultsPanel.activeSelf || resultsShownAt < 0f) return;
        float t = Time.unscaledTime - resultsShownAt;
        // Credits count-up (GAME_DESIGN_PLAN §4.4): 0 → earned over 1.2 s after the rows land.
        int earned = loop.CreditsEarned;
        float kc = Mathf.Clamp01((t - 0.4f) / 1.2f);
        int shown = Mathf.RoundToInt(earned * (1f - Mathf.Pow(1f - kc, 3f)));
        string line = $"CREDITS  +{shown:N0} CR   ·   TOTAL {loop.CreditsBefore + shown:N0} CR";
        if (kc >= 1f && loop.CreditsNote.Length > 0) line += $"\n<size=24>{loop.CreditsNote}</size>";
        if (creditsText.text != line) creditsText.text = line;
        for (int i = 0; i < MaxRows; i++)
        {
            float k = Mathf.Clamp01((t - i * 0.06f) / 0.3f);
            float e = 1f - Mathf.Pow(1f - k, 3f); // OutCubic
            rowGroup[i].alpha = e;
            var rt = rowBg[i].rectTransform;
            rt.anchoredPosition = new Vector2((1f - e) * 120f, rt.anchoredPosition.y);
        }
    }

    void BuildCluster(Transform root)
    {
        var br = UIKit.Plate(root, new Vector2(1, 0), new Vector2(-40, 40), new Vector2(420, 220));
        // Shift light: a strip across the top of the plate
        shiftLight = UIKit.Rect(br, "Shift Light", new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(372, 8), Palette.WithAlpha(Palette.Accent, 0.15f));
        // Gear in a circle (Accent ring, ZimBlack face)
        var ring = UIKit.Rect(br, "Gear Ring", new Vector2(0, 1), new Vector2(24, -26), new Vector2(116, 116), Palette.Accent, UIKit.Circle());
        var face = UIKit.Rect(ring.transform, "Gear Face", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104, 104), Palette.ZimBlack, UIKit.Circle());
        gearText = UIKit.Label(face.transform, "1", 72, TextAlignmentOptions.Center, new Vector2(0, 2), Palette.CarSecondary, FontStyles.Bold);
        // M badge + assist pips, right of the gear circle
        manualText = UIKit.Label(br, "", 34, TextAlignmentOptions.TopLeft, new Vector2(152, -24), Palette.ZimYellow, FontStyles.Bold);
        absText = UIKit.Label(br, "ABS", 24, TextAlignmentOptions.TopLeft, new Vector2(152, -72), Palette.Amber, FontStyles.Bold);
        tcsText = UIKit.Label(br, "TCS", 24, TextAlignmentOptions.TopLeft, new Vector2(152, -102), Palette.Amber, FontStyles.Bold);
        // Speed 96 px + km/h
        speedText = UIKit.Label(br, "0", 96, TextAlignmentOptions.TopRight, new Vector2(-24, -14), Palette.CarSecondary, FontStyles.Bold);
        UIKit.Label(br, "km/h", 30, TextAlignmentOptions.TopRight, new Vector2(-26, -118), Palette.Accent);
        // RPM bar: 20 segments, ZimGreen 0-60 %, ZimYellow 60-85 %, ZimRed 85-100 %
        const float left = 24f, width = 372f, gap = 3f, height = 26f;
        float seg = (width - gap * (RpmSegments - 1)) / RpmSegments;
        for (int i = 0; i < RpmSegments; i++)
            rpmSeg[i] = UIKit.Rect(br, "Rpm " + i, Vector2.zero, new Vector2(left + i * (seg + gap), 24f), new Vector2(seg, height), SegmentColor(i));
        // SUNSCAR BOOST bar (GDD §6.3): 300 x 18 under the RPM bar, MbTarpBlue → Accent at ≥ 90 %, pulses when full,
        // flashes red on a not-enough-boost press.
        nitroBack = UIKit.Rect(br, "Nitro Back", Vector2.zero, new Vector2(left, 4f), new Vector2(NitroBarWidth, 18f), Palette.WithAlpha(Palette.ZimBlack, 0.55f));
        nitroFill = UIKit.Rect(nitroBack.transform, "Nitro Fill", Vector2.zero, Vector2.zero, new Vector2(0f, 18f), Palette.Mbare.TarpBlue);
        UIKit.Label(br, "BOOST", 18, TextAlignmentOptions.BottomRight, new Vector2(-24, 3), Palette.Accent, FontStyles.Bold);
        speedBasePos = speedText.rectTransform.anchoredPosition;
        if (car) { nitro = car.Nitro ? car.Nitro : car.GetComponent<NitroSystem>(); impact = car.GetComponent<ImpactFX>(); }
        if (nitro) nitro.Denied += OnNitroDenied;
        UpdateCluster(0f);
    }

    static Color SegmentColor(int i)
    {
        float f = (i + 0.5f) / RpmSegments;
        return f < 0.6f ? Palette.ZimGreen : f < 0.85f ? Palette.ZimYellow : Palette.ZimRed;
    }

    void UpdateCluster(float dt)
    {
        if (!car) return;
        int kmh = Mathf.RoundToInt(car.SpeedKmh);
        if (kmh != shownSpeed) { shownSpeed = kmh; speedText.text = kmh.ToString(); }
        var d = car.Drivetrain;
        int gear = car.Gear;
        if (gear != shownGear) { shownGear = gear; gearText.text = GearLabel(gear); }
        int manual = d != null && !d.Automatic ? 1 : 0;
        if (manual != shownManual) { shownManual = manual; manualText.text = manual == 1 ? "M" : ""; }

        float rpm01 = car.Rpm01, fill = 0f;
        bool flash = rpm01 > 0.95f && Mathf.Repeat(Time.unscaledTime * 8f, 1f) < 0.5f;
        for (int i = 0; i < RpmSegments; i++)
        {
            float lit = Mathf.Clamp01(rpm01 * RpmSegments - i);
            rpmLit[i] = lit; fill += lit;
            float a = 0.16f + 0.84f * lit;
            if (flash && i >= RpmSegments * 0.85f) a *= 0.35f;
            rpmSeg[i].color = Palette.WithAlpha(SegmentColor(i), a);
        }
        RpmBarFill = fill / RpmSegments;

        ShiftLightOn = d != null && gear > 0 && gear < d.GearCount && car.Rpm >= d.config.autoUpRpm - 400f;
        shiftLight.color = ShiftLightOn
            ? Palette.WithAlpha(Palette.Accent, 0.6f + 0.4f * Mathf.PingPong(Time.unscaledTime * 12f, 1f))
            : Palette.WithAlpha(Palette.Accent, 0.15f);

        UpdateNitroBar(dt);
        absHold = car.AbsActive ? 0.15f : absHold - dt;
        tcsHold = car.TcsActive ? 0.15f : tcsHold - dt;
        absText.alpha = absHold > 0f ? 1f : 0.2f;
        tcsText.alpha = tcsHold > 0f ? 1f : 0.2f;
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

    void OnSplit(int sector, float t, float delta, int kind)
    {
        splitText.text = loop.LastSplitText;
        splitText.color = float.IsNaN(delta) ? Palette.CarSecondary : kind == 2 ? Palette.Jacaranda : kind == 1 ? Palette.ZimGreen : Palette.ZimRed;
        splitTimer = 2.5f;
    }

    void OnPauseSelection() => RefreshPause();

    void OnResultsChanged() { if (loop.State == RaceState.Finished && !loop.Paused) ShowResults(); }

    void OnState(RaceState s)
    {
        if (loop.Paused)
        {
            resultsPanel.SetActive(false);
            ShowPanel("PAUSED", "", "↑/↓  choose     ENTER  select     Esc  resume", 300f + loop.PauseItems.Length * 68f);
            RefreshPause();
            return;
        }
        switch (s)
        {
            case RaceState.Ready:
                ShowPanel("AFRICA RACING",
                    (loop.TimeTrial ? $"{TrackName}  ·  TIME TRIAL  ·  {(loop.Unlimited ? "unlimited laps" : $"{loop.laps} laps")}  ·  {MedalLine()}\n"
                                    : $"{TrackName}  ·  {loop.laps} laps  ·  {Mathf.Max(1, loop.Racers.Count)} cars, podium = P1–P{loop.podiumPlaces}\n") +
                    "W/S or ↑/↓  throttle & brake     A/D or ←/→  steer\nSpace  handbrake     Q/E  shift (M  auto)     F  reset\nC  camera     Esc  pause",
                    "Press  ENTER  to race");
                break;
            case RaceState.Countdown:
            case RaceState.Running:
                panel.SetActive(false); PauseMenuText = "";
                break;
            case RaceState.Finished:
                ShowResults();
                break;
        }
    }

    string TrackName => loop.track ? loop.track.displayName : "Savanna Circuit";

    string MedalLine()
    {
        var m = RaceRecords.Medals(loop.TrackId);
        return m.Length < 3 ? "beat your best" : $"gold {m[0]:0.0}  silver {m[1]:0.0}  bronze {m[2]:0.0} s";
    }

    // End screen: the results table, refreshed as the AI finish and when still-running cars get projected times.
    void ShowResults()
    {
        string title;
        if (loop.TimeTrial)
            title = loop.NewMedal ? $"{RaceRecords.MedalName(loop.Medal)} MEDAL!" : loop.NewBest ? "NEW RECORD!"
                  : loop.Medal > 0 ? $"SESSION OVER  ·  {RaceRecords.MedalName(loop.Medal)}" : "SESSION OVER";
        else
        {
            int p = loop.PlayerRacer ? loop.PlayerRacer.FinishPosition : 0;
            title = p == 1 ? "YOU WIN!" : loop.Result == PlayerResult.Won ? $"PODIUM  P{p}" : $"FINISHED  P{p}";
        }
        panel.SetActive(false);
        bool first = !resultsPanel.activeSelf;
        resultsPanel.SetActive(true);
        if (first) resultsShownAt = Time.unscaledTime;
        resultsTitle.text = title;
        FillResults();
        bool anyProjected = false;
        foreach (var row in loop.Results()) anyProjected |= row.projected;
        resultsHint.text = (anyProjected ? "* projected finish     " : "") + "Press  R  or  ENTER  to race again" + (RaceManager.MenuAvailable ? "     Q  main menu" : "");
    }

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

    void OnRacerFinished(Racer r, int position)
    {
        if (loop.State == RaceState.Finished && !loop.Paused) ShowResults();
    }

    string PositionLine(string verb) =>
        tracker && tracker.CarCount > 1 ? $"{verb}  P{tracker.PlayerPosition} of {tracker.CarCount}\n" : "";

    void OnTick(int t) => Call(t == 0 ? "GO!" : t.ToString(), "", 0.9f);
    void OnCheckpoint(int i) => Call("", $"CHECKPOINT  {i}/{loop.checkpoints.Length - 1}", 0.9f);
    void OnLap(int n, float t)
    {
        if (n < loop.laps) Call($"LAP {n + 1}", $"lap time {RaceManager.FormatTime(t)}" + (Mathf.Approximately(t, loop.BestLap) ? "  ·  best!" : ""), 1.6f);
    }

    void Call(string big, string sub, float seconds)
    {
        bigText.text = big; subText.text = sub; bigTimer = seconds; bigPunch = 1f;
    }

    void ShowPanel(string title, string body, string hint, float height = 460f, float bodySize = 34f)
    {
        panel.SetActive(true);
        if (!loop.Paused) { foreach (var r in pauseRows) if (r) r.gameObject.SetActive(false); PauseMenuText = ""; }
        ((RectTransform)panel.transform).sizeDelta = new Vector2(900, height);
        panelBody.fontSize = bodySize;
        panelTitle.text = title; panelBody.text = body; panelHint.text = hint;
    }

    void Update()
    {
        if (!loop) return;
        int lap = Mathf.Min(loop.Lap, loop.laps);
        if (lap != shownLap || loop.laps != shownLaps) { shownLap = lap; shownLaps = loop.laps; lapText.text = loop.Unlimited ? $"LAP {lap}" : $"LAP {lap}/{loop.laps}"; }
        splitTimer -= Time.unscaledDeltaTime;
        splitText.alpha = Mathf.Clamp01(splitTimer * 2f);
        float raceT = Mathf.Max(0.001f, loop.RaceTime);
        int cs = Centis(raceT);
        if (cs != shownTime) { shownTime = cs; timeText.text = RaceManager.FormatTime(raceT); }
        // Time Trial: the par countdown. Circuit Race: the current lap's time (no par pressure).
        float left = loop.HasPar ? loop.TimeLeft : float.MaxValue;
        float leftT = loop.HasPar ? Mathf.Max(0.001f, left) : Mathf.Max(0.001f, loop.State == RaceState.Running ? loop.RaceTime - loop.LapStartTime : loop.LastLapTime);
        cs = Centis(leftT) * (loop.HasPar ? 1 : -1);
        if (cs != shownLeft) { shownLeft = cs; parText.text = loop.HasPar ? $"TIME LEFT {RaceManager.FormatTime(leftT)}" : $"LAP TIME {RaceManager.FormatTime(leftT)}"; }
        parText.color = left < 15f && loop.State == RaceState.Running
            ? Color.Lerp(Palette.Accent, Palette.Road, Mathf.PingPong(Time.time * 3f, 1f)) : Palette.Accent;
        cs = Centis(loop.BestLap);
        if (cs != shownBest) { shownBest = cs; bestText.text = $"BEST LAP {RaceManager.FormatTime(loop.BestLap)}"; }
        if (posText)
        {
            int pos = tracker.PlayerPosition, count = tracker.CarCount;
            if (pos != shownPos || count != shownCount) { shownPos = pos; shownCount = count; posText.text = $"POS {pos}/{count}"; }
        }
        UpdateCluster(Time.unscaledDeltaTime);
        AnimateResults();

        bool stuck = loop.State == RaceState.Running && loop.StuckSeconds > loop.stuckHintAfter;
        int hint = stuck ? Mathf.CeilToInt(loop.autoResetAfter - loop.StuckSeconds) : int.MinValue;
        if (hint != shownHint)
        {
            shownHint = hint;
            hintText.text = stuck ? $"Stuck?  Hold  S  to reverse   ·   F  to reset   ({hint})" : "";
        }

        bigTimer -= Time.unscaledDeltaTime;
        bigPunch = Mathf.MoveTowards(bigPunch, 0f, Time.unscaledDeltaTime * 4f);
        float a = Mathf.Clamp01(bigTimer * 3f);
        bigText.alpha = a; subText.alpha = a;
        bigText.rectTransform.localScale = Vector3.one * (1f + 0.35f * bigPunch * bigPunch);
    }

    void OnNitroDenied() => nitroDeniedFlash = 0.4f;

    void OnDestroy() { if (nitro) nitro.Denied -= OnNitroDenied; }

    void UpdateNitroBar(float dt)
    {
        if (!nitroFill) return;
        float tank = nitro ? nitro.Tank : 0f;
        NitroBarFill = tank;
        if (Mathf.Abs(tank - shownNitro) > 0.0005f)
        {
            shownNitro = tank;
            nitroFill.rectTransform.sizeDelta = new Vector2(NitroBarWidth * tank, 18f);
        }
        nitroDeniedFlash -= dt;
        Color c = tank >= 0.9f ? Palette.Accent : Palette.Mbare.TarpBlue;
        if (tank >= 0.999f) c = Color.Lerp(c, Palette.CarSecondary, 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI)));   // 0.5 Hz pulse
        if (nitro && nitro.Active) c = Color.Lerp(c, Palette.SunLight, 0.3f);
        nitroFill.color = c;
        nitroBack.color = nitroDeniedFlash > 0f && Mathf.Repeat(nitroDeniedFlash * 10f, 1f) < 0.5f
            ? Palette.WithAlpha(Palette.ZimRed, 0.85f) : Palette.WithAlpha(Palette.ZimBlack, 0.55f);
        // Big hit (v_n > 15 m/s): 0.15 s speed-text shake (GDD §6.2 - racing has no hit-stop)
        float since = impact ? Time.time - impact.LastBigHitTime : 10f;
        speedShake = since < 0.15f ? 1f - since / 0.15f : 0f;
        speedText.rectTransform.anchoredPosition = speedBasePos + (speedShake > 0f
            ? new Vector2(Mathf.Sin(Time.unscaledTime * 90f), Mathf.Cos(Time.unscaledTime * 70f)) * 8f * speedShake : Vector2.zero);
    }
}
