using TMPro;
using UnityEngine;
using UnityEngine.UI;

// uGUI + TextMeshPro HUD, built at runtime from the palette. Subscribes to RaceLoop.
public class RaceHUD : MonoBehaviour
{
    public RaceLoop loop;
    public CarController car;
    public PositionTracker tracker;

    TMP_Text posText, lapText, timeText, parText, speedText, bestText, bigText, subText, hintText;
    GameObject panel;
    TMP_Text panelTitle, panelBody, panelHint;
    float bigTimer, bigPunch;

    void Awake()
    {
        var canvasGo = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var root = canvasGo.transform;

        // Top-left: lap + best
        var tl = Plate(root, new Vector2(0, 1), new Vector2(40, -40), new Vector2(360, 130));
        lapText  = Label(tl, "LAP 1/3", 54, TextAlignmentOptions.TopLeft, new Vector2(24, -12), Palette.CarSecondary, FontStyles.Bold);
        bestText = Label(tl, "BEST LAP --:--.--", 26, TextAlignmentOptions.TopLeft, new Vector2(24, -80), Palette.Accent);

        // Next to it: race position
        if (tracker)
        {
            var tp = Plate(root, new Vector2(0, 1), new Vector2(420, -40), new Vector2(240, 130));
            posText = Label(tp, "POS -/-", 54, TextAlignmentOptions.TopLeft, new Vector2(24, -12), Palette.CarSecondary, FontStyles.Bold);
            Label(tp, "POSITION", 26, TextAlignmentOptions.TopLeft, new Vector2(24, -80), Palette.Accent);
        }

        // Top-center: clock + par
        var tc = Plate(root, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(440, 130));
        timeText = Label(tc, "0:00.00", 64, TextAlignmentOptions.Top, new Vector2(0, -8), Palette.CarSecondary, FontStyles.Bold);
        parText  = Label(tc, "TIME LEFT 3:00", 26, TextAlignmentOptions.Top, new Vector2(0, -84), Palette.Accent);

        // Bottom-right: speed
        var br = Plate(root, new Vector2(1, 0), new Vector2(-40, 40), new Vector2(320, 140));
        speedText = Label(br, "0", 84, TextAlignmentOptions.Right, new Vector2(-110, 0), Palette.CarSecondary, FontStyles.Bold);
        Label(br, "km/h", 30, TextAlignmentOptions.Right, new Vector2(-24, -14), Palette.Accent);

        // Center: big call-outs
        bigText = Label(root, "", 150, TextAlignmentOptions.Center, new Vector2(0, 120), Palette.Accent, FontStyles.Bold, true);
        subText = Label(root, "", 36, TextAlignmentOptions.Center, new Vector2(0, 20), Palette.CarSecondary, FontStyles.Normal, true);

        // Stuck hint, bottom centre
        hintText = Label(root, "", 34, TextAlignmentOptions.Center, new Vector2(0, -380), Palette.Accent, FontStyles.Bold, true);

        // Title / end / pause panel
        panel = Plate(root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 460)).gameObject;
        panelTitle = Label(panel.transform, "", 96, TextAlignmentOptions.Top, new Vector2(0, -40), Palette.Accent, FontStyles.Bold);
        panelBody  = Label(panel.transform, "", 34, TextAlignmentOptions.Top, new Vector2(0, -170), Palette.CarSecondary);
        panelHint  = Label(panel.transform, "", 30, TextAlignmentOptions.Bottom, new Vector2(0, 36), Palette.Accent);
        panelHint.rectTransform.anchorMin = new Vector2(0.5f, 0); panelHint.rectTransform.anchorMax = new Vector2(0.5f, 0);
        panelHint.rectTransform.pivot = new Vector2(0.5f, 0);
    }

    void OnEnable()
    {
        if (!loop) return;
        loop.StateChanged += OnState;
        loop.CountdownTick += OnTick;
        loop.CheckpointPassed += OnCheckpoint;
        loop.LapCompleted += OnLap;
    }

    void OnDisable()
    {
        if (!loop) return;
        loop.StateChanged -= OnState;
        loop.CountdownTick -= OnTick;
        loop.CheckpointPassed -= OnCheckpoint;
        loop.LapCompleted -= OnLap;
    }

    void OnState(RaceState s)
    {
        if (loop.Paused) { ShowPanel("PAUSED", "", "Esc  resume      R  restart"); return; }
        switch (s)
        {
            case RaceState.Ready:
                ShowPanel("AFRICA RACING",
                    $"Savanna Circuit  ·  {loop.laps} laps  ·  beat the clock: {RaceLoop.FormatTime(loop.parSeconds)}\n" +
                    "W/S or ↑/↓  throttle & brake     A/D or ←/→  steer\nSpace  handbrake     F  reset car     Esc  pause",
                    "Press  ENTER  to race");
                break;
            case RaceState.Countdown:
            case RaceState.Running:
                panel.SetActive(false);
                break;
            case RaceState.Won:
                ShowPanel(loop.NewBest ? "NEW RECORD!" : "FINISHED!",
                    PositionLine("Finished") + $"Race  {RaceLoop.FormatTime(loop.RaceTime)}\nBest race  {RaceLoop.FormatTime(loop.BestRace)}     Best lap  {RaceLoop.FormatTime(loop.BestLap)}",
                    "Press  R  or  ENTER  to race again");
                break;
            case RaceState.Lost:
                ShowPanel("OUT OF TIME",
                    PositionLine("Position") + $"Reached lap {loop.Lap} of {loop.laps}\nBest lap  {RaceLoop.FormatTime(loop.BestLap)}",
                    "Press  R  or  ENTER  to try again");
                break;
        }
    }

    string PositionLine(string verb) =>
        tracker && tracker.CarCount > 1 ? $"{verb}  P{tracker.PlayerPosition} of {tracker.CarCount}\n" : "";

    void OnTick(int t) => Call(t == 0 ? "GO!" : t.ToString(), "", 0.9f);
    void OnCheckpoint(int i) => Call("", $"CHECKPOINT  {i}/{loop.checkpoints.Length - 1}", 0.9f);
    void OnLap(int n, float t)
    {
        if (n < loop.laps) Call($"LAP {n + 1}", $"lap time {RaceLoop.FormatTime(t)}" + (Mathf.Approximately(t, loop.BestLap) ? "  ·  best!" : ""), 1.6f);
    }

    void Call(string big, string sub, float seconds)
    {
        bigText.text = big; subText.text = sub; bigTimer = seconds; bigPunch = 1f;
    }

    void ShowPanel(string title, string body, string hint)
    {
        panel.SetActive(true);
        panelTitle.text = title; panelBody.text = body; panelHint.text = hint;
    }

    void Update()
    {
        if (!loop) return;
        lapText.text = $"LAP {Mathf.Min(loop.Lap, loop.laps)}/{loop.laps}";
        timeText.text = RaceLoop.FormatTime(Mathf.Max(0.001f, loop.RaceTime));
        float left = loop.TimeLeft;
        parText.text = $"TIME LEFT {RaceLoop.FormatTime(Mathf.Max(0.001f, left))}";
        parText.color = left < 15f && loop.State == RaceState.Running
            ? Color.Lerp(Palette.Accent, Palette.Road, Mathf.PingPong(Time.time * 3f, 1f)) : Palette.Accent;
        bestText.text = $"BEST LAP {RaceLoop.FormatTime(loop.BestLap)}";
        if (posText) posText.text = $"POS {tracker.PlayerPosition}/{tracker.CarCount}";
        if (car) speedText.text = Mathf.RoundToInt(car.SpeedKmh).ToString();

        bool stuck = loop.State == RaceState.Running && loop.StuckSeconds > loop.stuckHintAfter;
        hintText.text = stuck ? $"Stuck?  Hold  S  to reverse   ·   F  to reset   ({Mathf.CeilToInt(loop.autoResetAfter - loop.StuckSeconds)})" : "";

        bigTimer -= Time.unscaledDeltaTime;
        bigPunch = Mathf.MoveTowards(bigPunch, 0f, Time.unscaledDeltaTime * 4f);
        float a = Mathf.Clamp01(bigTimer * 3f);
        bigText.alpha = a; subText.alpha = a;
        bigText.rectTransform.localScale = Vector3.one * (1f + 0.35f * bigPunch * bigPunch);
    }

    // --- builders ---------------------------------------------------------
    RectTransform Plate(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject("Plate", typeof(RectTransform), typeof(Image));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        go.GetComponent<Image>().color = Palette.WithAlpha(Palette.Shadow, 0.72f);
        return rt;
    }

    TMP_Text Label(Transform parent, string text, float size, TextAlignmentOptions align, Vector2 pos, Color color,
                   FontStyles style = FontStyles.Normal, bool centered = false)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        if (centered) { rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(1600, 220); }
        else { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }
        rt.anchoredPosition = pos;
        var t = go.GetComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.alignment = align; t.color = color; t.fontStyle = style;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.outlineWidth = 0.15f; t.outlineColor = Palette.Shadow;
        return t;
    }
}
