using TMPro;
using UnityEngine;
using UnityEngine.UI;

// uGUI + TextMeshPro HUD, built at runtime from the palette. Subscribes to RaceManager.
public class RaceHUD : MonoBehaviour
{
    public RaceManager loop;
    public CarController car;
    public PositionTracker tracker;

    TMP_Text posText, lapText, timeText, parText, speedText, bestText, bigText, subText, hintText;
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

    public static string GearLabel(int gear) => gear < 0 ? "R" : gear == 0 ? "N" : gear.ToString();

    void Awake()
    {
        var root = UIKit.CreateCanvas(transform);

        // Top-left: lap + best
        var tl = UIKit.Plate(root, new Vector2(0, 1), new Vector2(40, -40), new Vector2(360, 130));
        lapText  = UIKit.Label(tl, "LAP 1/3", 54, TextAlignmentOptions.TopLeft, new Vector2(24, -12), Palette.CarSecondary, FontStyles.Bold);
        bestText = UIKit.Label(tl, "BEST LAP --:--.--", 26, TextAlignmentOptions.TopLeft, new Vector2(24, -80), Palette.Accent);

        // Next to it: race position
        if (tracker)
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
    }

    void OnDisable()
    {
        if (!loop) return;
        loop.StateChanged -= OnState;
        loop.CountdownTick -= OnTick;
        loop.CheckpointPassed -= OnCheckpoint;
        loop.LapCompleted -= OnLap;
        loop.RacerFinished -= OnRacerFinished;
    }

    void OnState(RaceState s)
    {
        if (loop.Paused) { ShowPanel("PAUSED", "", "Esc  resume      R  restart"); return; }
        switch (s)
        {
            case RaceState.Ready:
                ShowPanel("AFRICA RACING",
                    $"{TrackName}  ·  {loop.laps} laps  ·  " +
                    (loop.HasPar ? $"beat the clock: {RaceManager.FormatTime(loop.parSeconds)}\n" : $"{(tracker ? tracker.CarCount : 1)} cars, podium = P1–P{loop.podiumPlaces}\n") +
                    "W/S or ↑/↓  throttle & brake     A/D or ←/→  steer\nSpace  handbrake     Q/E  shift (M  auto)     F  reset\nC  camera     Esc  pause",
                    "Press  ENTER  to race");
                break;
            case RaceState.Countdown:
            case RaceState.Running:
                panel.SetActive(false);
                break;
            case RaceState.Finished:
                ShowResults();
                break;
        }
    }

    string TrackName => loop.track ? loop.track.displayName : "Savanna Circuit";

    // End panel: the player's finish position, their times and the standings (refreshed as the AI finish).
    void ShowResults()
    {
        string title;
        if (loop.HasPar) title = loop.Result == PlayerResult.Won ? (loop.NewBest ? "NEW RECORD!" : "INSIDE PAR!") : "OVER PAR";
        else
        {
            int p = loop.PlayerRacer ? loop.PlayerRacer.FinishPosition : 0;
            title = p == 1 ? "YOU WIN!" : loop.Result == PlayerResult.Won ? $"PODIUM  P{p}" : $"FINISHED  P{p}";
        }
        ShowPanel(title,
            PositionLine("Finished") + $"Race  {RaceManager.FormatTime(loop.RaceTime)}     Best lap  {RaceManager.FormatTime(loop.BestLap)}" +
            (loop.HasPar ? $"     Par  {RaceManager.FormatTime(loop.parSeconds)}" : "") + "\n" + StandingsText(),
            "Press  R  or  ENTER  to race again", 700f, 30f);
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
        ((RectTransform)panel.transform).sizeDelta = new Vector2(900, height);
        panelBody.fontSize = bodySize;
        panelTitle.text = title; panelBody.text = body; panelHint.text = hint;
    }

    void Update()
    {
        if (!loop) return;
        int lap = Mathf.Min(loop.Lap, loop.laps);
        if (lap != shownLap || loop.laps != shownLaps) { shownLap = lap; shownLaps = loop.laps; lapText.text = $"LAP {lap}/{loop.laps}"; }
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
}
