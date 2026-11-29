// GridIntro — the pre-race grid fly-by (docs/UI_POLISH_PLAN.md §4.7): a low dolly pass along the grid from the back
// car to the front (3 s), a 1.2 s hero shot of the player car, then hand back to the race cameras. Lower-third driver
// cards slide in as the camera passes each car; a top-centre title names the track and the race. Runs only after
// MainMenu.StartQuickRace (Pending) and only while RaceManager is in Ready — Enter/A (which starts the countdown), any
// state change, or Skip ends it. Tests that load tracks directly never see it; Verify sets Skip for menu flows.
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GridIntro : MonoBehaviour
{
    /// <summary>Set by MainMenu.StartQuickRace; consumed by the next race scene load.</summary>
    public static bool Pending;
    /// <summary>Tests: never play the intro.</summary>
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static bool Skip;
#else
    public const bool Skip = false;
#endif
    public static bool Active => instance;
    static GridIntro instance;

    const float PassSeconds = 3f, HeroSeconds = 1.2f;
    RaceManager rm;
    Camera cam;
    readonly List<Racer> grid = new List<Racer>();
    Vector3 fwd, side;
    float t;
    int shownCard = -1;
    RectTransform card; CanvasGroup cardGroup, titleGroup;
    TMP_Text chipText, nameText, teamText; Image liveryBar;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; }

    static void OnLoaded(Scene s, LoadSceneMode mode)
    {
        if (!Pending) return;
        Pending = false;
        if (Skip) return;
        var rm = Object.FindFirstObjectByType<RaceManager>();
        if (!rm || rm.Racers.Count == 0) return;
        var go = new GameObject("Grid Intro");
        var gi = go.AddComponent<GridIntro>();
        gi.rm = rm;
    }

    void Start()
    {
        instance = this;
        foreach (var r in rm.Racers) if (r) grid.Add(r);
        var start = rm.checkpoints != null && rm.checkpoints.Length > 0 ? rm.checkpoints[0].transform : null;
        fwd = start ? start.forward : (rm.car ? rm.car.transform.forward : Vector3.forward);
        fwd.y = 0f; fwd.Normalize();
        side = Vector3.Cross(Vector3.up, fwd);
        grid.Sort((a, b) => Vector3.Dot(a.transform.position, fwd).CompareTo(Vector3.Dot(b.transform.position, fwd)));   // back of the grid first

        var camGo = new GameObject("Intro Camera");
        camGo.transform.SetParent(transform, false);
        cam = camGo.AddComponent<Camera>();
        var main = Camera.main;
        cam.depth = (main ? main.depth : 0f) + 10f;
        cam.fieldOfView = 46f; cam.nearClipPlane = 0.1f; cam.farClipPlane = main ? main.farClipPlane : 2000f;
        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        BuildUI();
        var hud = Object.FindFirstObjectByType<RaceHUD>();
        if (hud) foreach (var c in hud.GetComponentsInChildren<Canvas>()) if (c.enabled) { c.enabled = false; hidden.Add(c); }
        rm.StateChanged += OnState;
        UISfx.Play(UISfx.Cue.Whoosh, 0.6f);
        Place(0f);
    }

    readonly List<Canvas> hidden = new List<Canvas>();

    void OnDestroy()
    {
        foreach (var c in hidden) if (c) c.enabled = true;
        if (rm) rm.StateChanged -= OnState;
        if (instance == this) instance = null;
    }

    void OnState(RaceState s) { if (s != RaceState.Ready) End(); }

    void End() { if (this) Destroy(gameObject); }

    void BuildUI()
    {
        var canvas = UIKit.CreateCanvas(transform, "Intro Canvas", 50);
        // top-centre title
        var title = UIShapes.RT(canvas, "Title", new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1200f, 110f));
        titleGroup = title.gameObject.AddComponent<CanvasGroup>();
        string trackName = rm.track ? rm.track.displayName.ToUpperInvariant() : "SUNSCAR RUN";
        var tRt = UIShapes.RT(title, "Name", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1200f, 60f));
        UIShapes.Text(tRt, trackName, UITheme.Role.H2, TextAlignmentOptions.Top);
        string mode = rm.TimeTrial ? "TIME TRIAL" : $"RACE  ·  {rm.laps} LAP{(rm.laps == 1 ? "" : "S")}  ·  {GameSession.Difficulty.ToString().ToUpperInvariant()}";
        var mRt = UIShapes.RT(title, "Mode", new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(1200f, 30f));
        UIShapes.Text(mRt, mode, UITheme.Role.Caption, TextAlignmentOptions.Top, PaletteUI.Amber);
        UIShapes.FlagStripe(title, new Vector2(0.5f, 1f), new Vector2(-80f, -96f), 160f);
        // lower-third driver card (slanted glass 520x72 at (64, 160))
        var plate = UIShapes.Glass(canvas, "Driver Card", new Vector2(0f, 0f), new Vector2(UITheme.Gutter, 160f), new Vector2(520f, 72f), 0.8f);
        card = plate.rectTransform;
        cardGroup = plate.gameObject.AddComponent<CanvasGroup>(); cardGroup.alpha = 0f;
        liveryBar = UIShapes.Img(plate.transform, "Livery", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 72f), PaletteUI.Amber);
        var chip = UIShapes.Img(plate.transform, "Chip", new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(64f, 52f), PaletteUI.Text, UIShapes.Rounded(), true);
        chipText = UIShapes.Text(chip.transform, "P1", UITheme.Role.H3, TextAlignmentOptions.Center, PaletteUI.TextOnLight);
        var nRt = UIShapes.RT(plate.transform, "Name", new Vector2(0f, 1f), new Vector2(98f, -6f), new Vector2(410f, 36f));
        nameText = UIShapes.Text(nRt, "", UITheme.Role.H3, TextAlignmentOptions.TopLeft);
        var tmRt = UIShapes.RT(plate.transform, "Team", new Vector2(0f, 0f), new Vector2(99f, 8f), new Vector2(410f, 24f));
        teamText = UIShapes.Text(tmRt, "", UITheme.Role.Caption, TextAlignmentOptions.BottomLeft, PaletteUI.TextDim);
        UISkew.Add(plate.gameObject, UITheme.SkewDeg, true);
        // key hint: skip
        var hints = KeyHintBar.Create(canvas);
        hints.SetHints((KeyHintBar.Act.Select, "SKIP"));
    }

    void Update()
    {
        if (!rm || rm.State != RaceState.Ready) { End(); return; }
        t += Time.unscaledDeltaTime;
        Place(t);
        if (t > PassSeconds + HeroSeconds + 0.3f)
        {
            UITween.Alpha(cardGroup, 0f, UITheme.TMed);
            End();
        }
    }

    // Camera: dolly at 0.9 m, 3.2 m off the grid's left edge, from 6 m behind the last car to 6 m ahead of the first,
    // aiming at the car being passed; then the hero shot (front three-quarter of the player car).
    void Place(float time)
    {
        if (grid.Count == 0 || !cam) return;
        if (time < PassSeconds)
        {
            float k = Ease.InOutCubic(Mathf.Clamp01(time / PassSeconds));
            float back = Vector3.Dot(grid[0].transform.position, fwd) - 6f, front = Vector3.Dot(grid[grid.Count - 1].transform.position, fwd) + 4f;
            float along = Mathf.Lerp(back, front, k);
            Vector3 centre = Vector3.zero; foreach (var r in grid) centre += r.transform.position; centre /= grid.Count;
            float lateralMin = float.MaxValue; foreach (var r in grid) lateralMin = Mathf.Min(lateralMin, Vector3.Dot(r.transform.position - centre, side));
            Vector3 basePos = centre + fwd * (along - Vector3.Dot(centre, fwd)) + side * (lateralMin - 3.2f) + Vector3.up * 0.9f;
            // the car whose along-track position is nearest ahead of the camera
            int idx = 0; float best = float.MaxValue;
            for (int i = 0; i < grid.Count; i++)
            {
                float d = Vector3.Dot(grid[i].transform.position, fwd) - along;
                float score = Mathf.Abs(d - 3f);
                if (score < best) { best = score; idx = i; }
            }
            var target = grid[idx].transform.position + Vector3.up * 0.6f;
            cam.transform.position = basePos;
            var look = Quaternion.LookRotation((target - basePos).normalized, Vector3.up);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation == Quaternion.identity ? look : cam.transform.rotation, look, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 8f));
            ShowCard(idx);
        }
        else
        {
            var player = rm.PlayerRacer ? rm.PlayerRacer.transform : grid[grid.Count - 1].transform;
            float h = Mathf.Clamp01((time - PassSeconds) / HeroSeconds);
            Vector3 pf = player.forward; pf.y = 0f; pf.Normalize();
            Vector3 ps = Vector3.Cross(Vector3.up, pf);
            float yaw = Mathf.Lerp(-40f, -20f, h);
            Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * pf;
            cam.transform.position = player.position + dir * 5.6f + Vector3.up * 1.1f + ps * 0.2f;
            cam.transform.LookAt(player.position + Vector3.up * 0.5f);
            ShowCard(grid.IndexOf(rm.PlayerRacer));
        }
    }

    void ShowCard(int idx)
    {
        if (idx < 0 || idx >= grid.Count || idx == shownCard) return;
        shownCard = idx;
        var r = grid[idx];
        int gridPos = grid.Count - idx;   // grid sorted back-to-front
        chipText.text = "P" + gridPos;
        nameText.text = (r.isPlayer ? "YOU" : r.driverName).ToUpperInvariant() + (r.number > 0 ? $"  <size=70%><color=#B8BEC8>#{r.number}</color></size>" : "");
        teamText.text = (string.IsNullOrEmpty(r.team) ? "SUNSCAR RUN" : r.team).ToUpperInvariant();
        var paint = r.GetComponentInChildren<CarPaint>();
        liveryBar.color = paint ? paint.color : PaletteUI.Amber;
        var home = new Vector2(UITheme.Gutter, 160f);
        card.anchoredPosition = home + new Vector2(-60f, 0f);
        UITween.Move(card, home, UITheme.TMed, Ease.OutCubic);
        cardGroup.alpha = 0f; UITween.Alpha(cardGroup, 1f, UITheme.TFast);
        UISfx.Play(UISfx.Cue.WhooshShort, 0.5f);
    }
}
