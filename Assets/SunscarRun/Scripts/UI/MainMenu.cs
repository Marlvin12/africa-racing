using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Front end (GAME_DESIGN_PLAN §7): Title → Main → Quick Race setup / Garage / Settings, built at runtime with UIKit.
// Keyboard (arrows/WASD + Enter/Esc), gamepad (D-pad + A/B) and mouse (hover/click through the EventSystem's
// InputSystemUIInputModule) all drive the same public selection API: Navigate / Submit / Back.
// Every colour reads from Palette. Fades run on unscaled time.
public class MainMenu : MonoBehaviour
{
    public enum Screen { Title, Main, QuickRace, Garage, Settings }

    [Header("Scene refs (BuildScene.MainMenu)")]
    public Transform turntable;
    public CarPaint carPaint;
    [Tooltip("Garage roster (BuildScene): one turntable model per car id, same order as carIds / carNames / carPaints")]
    public GameObject[] carModels;
    public CarPaint[] carPaints;
    public string[] carIds, carNames;
    public Transform cameraRig;
    public TrackConfig[] tracks;

    public static MainMenu Instance { get; private set; }
    public Screen Current { get; private set; } = Screen.Title;
    /// <summary>Selected row/item on the current screen.</summary>
    public int Selection { get; private set; }
    public bool Transitioning { get; private set; }

    // ---- choices (remembered in PlayerPrefs) ----
    const string KTrack = "sunscar.menu.track", KMode = "sunscar.menu.mode", KDiff = "sunscar.menu.difficulty",
                 KLaps = "sunscar.menu.laps", KPaint = "sunscar.paint", KCar = "sunscar.car";
    public static readonly int[] LapChoices = { 1, 3, 5 };
    public int TrackIndex { get; private set; }
    public RaceMode Mode { get; private set; } = RaceMode.CircuitRace;
    public Difficulty Diff { get; private set; } = Difficulty.Medium;
    public int LapIndex { get; private set; } = 1;
    /// <summary>Paint the car wears (owned); the garage cursor may preview a locked one.</summary>
    public int PaintIndex { get; private set; }
    public int CarIndex { get; private set; }
    /// <summary>The garage car (roster id) the next race uses; "gt3r" when the scene has no roster.</summary>
    public string SelectedCar => carIds != null && carIds.Length > 0 ? carIds[Mathf.Clamp(CarIndex, 0, carIds.Length - 1)] : RaceRecords.DefaultCar;
    public string SelectedCarName => carNames != null && carNames.Length > CarIndex ? carNames[CarIndex] : "Porsche 911 GT3 R";
    public int PaintCursor { get; private set; }

    // ---- garage paints (GAME_DESIGN_PLAN §7.3): 4 free + 4 premium bought with credits ----
    public struct Swatch { public string id, name; public Color color; public int price; }
    public static readonly Swatch[] Swatches =
    {
        new Swatch { id = "kente_teal", name = "KENTE TEAL", color = Palette.CarPrimary, price = 0 },
        new Swatch { id = "sunscar_green", name = "SUNSCAR GREEN", color = Palette.ZimGreen, price = 0 },
        new Swatch { id = "sand", name = "SAND", color = Palette.CarSecondary, price = 0 },
        new Swatch { id = "laterite", name = "LATERITE", color = Palette.Road, price = 0 },
        new Swatch { id = "midnight", name = "MIDNIGHT", color = Palette.PaintMidnight, price = 5000 },
        new Swatch { id = "jacaranda_chrome", name = "JACARANDA CHROME", color = Palette.Mbare.JacarandaLight, price = 8000 },
        new Swatch { id = "zambezi_mist", name = "ZAMBEZI MIST", color = Palette.PaintZambeziMist, price = 12000 },
        new Swatch { id = "gold_coast", name = "GOLD COAST", color = Palette.PaintGoldCoast, price = 15000 },
    };

    public static bool Owned(int i) => Swatches[i].price == 0 || RaceRecords.Data.ownedPaints.Contains(Swatches[i].id);

    struct TrackInfo { public string id, scene, name, place, km, corners, character; }
    static readonly TrackInfo[] TrackInfos =
    {
        new TrackInfo { id = "mbare", scene = "MbareStreet", name = "MBARE STREET CIRCUIT", place = "Harare, Zimbabwe", km = "2.18 km", corners = "14 corners", character = "Technical" },
        new TrackInfo { id = "savanna", scene = "SavannaCircuit", name = "SAVANNA CIRCUIT", place = "Open plains", km = "", corners = "", character = "Flowing" },
        new TrackInfo { id = "vicfalls", scene = "VictoriaFalls", name = "VICTORIA FALLS — ZAMBEZI CIRCUIT", place = "Zimbabwe", km = "2.68 km", corners = "14 corners", character = "Fast" },
        new TrackInfo { id = "capetown", scene = "CapeTown", name = "CAPE TOWN — ATLANTIC CIRCUIT", place = "South Africa", km = "", corners = "18 corners", character = "Expert" },
    };

    static readonly string[] MainItems = { "QUICK RACE", "TIME TRIAL", "GARAGE", "SETTINGS", "QUIT" };
    static readonly string[] DiffNames = { "EASY", "MEDIUM", "HARD" };
    static readonly string[] DiffLines = { "Forgiving rivals. Learn the streets.", "Club racers. Earn your podium.", "Mbare's best. No gifts." };
    static readonly string[] CamNames = { "CHASE", "HOOD", "COCKPIT" };

    // ---- UI ----
    Transform root;
    CanvasGroup fade;
    readonly Dictionary<Screen, GameObject> screens = new Dictionary<Screen, GameObject>();
    readonly List<Image> itemBg = new List<Image>();       // per-screen selectable rows (rebuilt on screen change)
    readonly List<TMP_Text> itemText = new List<TMP_Text>();
    TMP_Text pressEnter, creditsText, footer;

    /// <summary>Car + scenery model attributions (Sketchfab, CC BY 4.0); the full list incl. non-car assets is docs/CREDITS.md.</summary>
    public const string ModelCredits =
        "CREDITS — 3D car models from Sketchfab, CC BY 4.0 (creativecommons.org/licenses/by/4.0)\n" +
        "Porsche_911_GT3_R_Porsche_Motorsport — MattDoesBlender — sketchfab.com/3d-models/porsche-911-gt3-r-porsche-motorsport-a8e576ea58c3442ba51914717011546e\n" +
        "2021 BMW M4 GT3 — MattDoesBlender — sketchfab.com/3d-models/2021-bmw-m4-gt3-0bc3c533179f428db2838e573e0d0b92\n" +
        "Porsche 911 (930) Turbo 1975 — Lexyc16 — sketchfab.com/3d-models/porsche-911-930-turbo-1975-de1ffd344c41481892511f7fd332c136\n" +
        "Nissan Skyline R34 GT-R — Lexyc16 — sketchfab.com/3d-models/nissan-skyline-r34-gt-r-ff8fb2251dfa4bb9979e7022c5a6666c\n" +
        "BMW E36 M3 — TinoD2 — sketchfab.com/3d-models/bmw-e36-m3-762b90efd3dc413cb61c3e3c8097b8ac\n" +
        "Koenigsegg One:1 — OneSteven — sketchfab.com/3d-models/koenigsegg-one1-b4e5a4c5fa5d4d45acd6715d3325254f\n" +
        "Free Bugatti Chiron — ALIEEEN — sketchfab.com/3d-models/374890e62c5a44e9a739ca638b6e0a18 (modified: badges blurred)\n" +
        "Honda Civic Type R EK9 (stylized) — marksform — sketchfab.com/3d-models/599b4155e11d41ee9ea9d8306b4b5cff (modified: lettering blurred)\n" +
        "Scenery: JACARANDA_TREE — RokoSama · Acacia tree — evolveduk · Low Poly 2013 Toyota HiAce — Alvin.Woodly · Generic passenger car pack — comrade1280 · Modular Slums — alexferrart3D (repainted)\n" +
        "Simple 90's Kiosk — Vagabondare (repainted) · Low Detail Animated Crowd — shahriyarshahrabi · Ps2 style Senegalese Casamance male and female — humansoftheworld · fruit market stall — Isa_van_den_Bosch · Market Props — shonesplash3\n" +
        "Phase 2/3 scenery (CC BY 4.0, some modified): arcoma330 · own.guest · sebodeweb · DanielZhabotinsky · Alex.Ka. · ahmagh2e · ajith009 · Bowen154 · commonspence · novusod · moldydoldy · Elbolilloduro · Lost_Gecko · l0wpoly\n" +
        "mira9 · TampaJoey · whisper.alt · jacky15621419 · TomasKiniulis · Yanez-Designs · thundermind · lolipop_1707 · Pixel-bit · juhyt80 · norgeotloic · polyone · jungle_jim · PlantCatalog · evolveduk · rhcreations · bumstrum · ChristosRami.studio · EddyNL · dannzjs · randombug · planeta-elefante (titles: docs/CREDITS.md)\n" +
        "Brand names and liveries belong to their owners; prototype use only.";
    // Quick Race
    readonly Image[] trackCards = new Image[TrackInfos.Length];
    readonly TMP_Text[] trackTexts = new TMP_Text[TrackInfos.Length], trackRecords = new TMP_Text[TrackInfos.Length];
    TMP_Text modeValue, modeLine, diffValue, diffLine, lapsValue, lapsLine;
    GameObject diffRow, lapsRow;
    // Garage
    readonly Image[] swatchRing = new Image[8], swatchDot = new Image[8];
    readonly TMP_Text[] swatchPrice = new TMP_Text[8];
    TMP_Text paintName, paintStatus, carTitle, carRow;
    float shakeT;
    // Settings
    TMP_Text volValue, camValue;
    Image volFill;

    float camBlend;   // 0 = title framing (car centred), 1 = menu framing (car to the right)
    Vector3 camTitlePos, camMenuPos;

    // Rows on each screen, in order (the selectable items Navigate moves through)
    int RowCount => Current switch
    {
        Screen.Title => 1,
        Screen.Main => MainItems.Length,
        Screen.QuickRace => 5,       // TRACK, MODE, DIFFICULTY, LAPS, START
        Screen.Garage => 3,          // PAINT, CAR, BACK
        Screen.Settings => 3,        // VOLUME, CAMERA, BACK
        _ => 1,
    };

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        GameSession.ApplySettings();
        TrackIndex = Mathf.Clamp(PlayerPrefs.GetInt(KTrack, 0), 0, TrackInfos.Length - 1);
        Mode = (RaceMode)Mathf.Clamp(PlayerPrefs.GetInt(KMode, 0), 0, 1);
        Diff = (Difficulty)Mathf.Clamp(PlayerPrefs.GetInt(KDiff, 1), 0, 2);
        LapIndex = Mathf.Clamp(PlayerPrefs.GetInt(KLaps, 1), 0, LapChoices.Length - 1);
        string pid = PlayerPrefs.GetString(KPaint, Swatches[0].id);
        PaintIndex = 0;
        for (int i = 0; i < Swatches.Length; i++) if (Swatches[i].id == pid && Owned(i)) PaintIndex = i;
        PaintCursor = PaintIndex;
        GameSession.Paint = Swatches[PaintIndex].color;
        CarIndex = carIds != null ? Mathf.Max(0, System.Array.IndexOf(carIds, PlayerPrefs.GetString(KCar, RaceRecords.DefaultCar))) : 0;
        ShowCar(CarIndex);
        GameSession.CarId = SelectedCar;
        if (cameraRig) { camMenuPos = cameraRig.position; camTitlePos = camMenuPos + cameraRig.right * 2.2f + cameraRig.up * 1.6f; }
        EnsureEventSystem();
        Build();
        ApplyPaint(PaintIndex);
        Show(Screen.Title, false);
        StartCoroutine(Fade(1f, 0f, 0.3f));
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    static void EnsureEventSystem()
    {
        if (EventSystem.current) return;
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
        es.transform.SetParent(null);
    }

    // ================= public API (also used by tests) =================

    /// <summary>Sets up GameSession and loads the track after a 0.3 s fade. track: "mbare" | "savanna" | "vicfalls" | "capetown"; car: "gt3r".</summary>
    public static void StartQuickRace(string track, RaceMode mode, string car, Difficulty difficulty, int laps)
    {
        int ti = System.Array.FindIndex(TrackInfos, t => t.id == track);
        if (ti < 0) { Debug.LogWarning($"MainMenu: unknown track '{track}'"); return; }
        GameSession.TrackId = track;
        GameSession.Mode = mode;
        GameSession.CarId = string.IsNullOrEmpty(car) ? RaceRecords.DefaultCar : car;
        GameSession.Difficulty = difficulty;
        GameSession.Laps = mode == RaceMode.CircuitRace ? Mathf.Max(1, laps) : 0;
        GameSession.TimeTrialLaps = 0;   // Time Trial: unlimited laps until END SESSION
        var m = Instance;
        if (m)
        {
            m.TrackIndex = ti; m.Mode = mode; m.Diff = difficulty;
            int li = System.Array.IndexOf(LapChoices, laps); if (li >= 0) m.LapIndex = li;
            m.SaveChoices();
            GameSession.Paint = Swatches[m.PaintIndex].color;
            m.StartCoroutine(m.FadeAndLoad(TrackInfos[ti].scene));
        }
        else SceneManager.LoadScene(TrackInfos[ti].scene);
    }

    /// <summary>Navigate the current screen: dy moves between rows (+1 = down), dx changes the row's value.</summary>
    public void Navigate(int dy, int dx)
    {
        if (Transitioning) return;
        if (dy != 0)
        {
            int n = RowCount, s = Selection;
            do { s = ((s + dy) % n + n) % n; } while (!RowVisible(s) && s != Selection);
            Selection = s;
        }
        if (dx != 0) Change(dx);
        Refresh();
    }

    public void Submit()
    {
        if (Transitioning) return;
        switch (Current)
        {
            case Screen.Title: Show(Screen.Main); break;
            case Screen.Main:
                switch (Selection)
                {
                    case 0: Mode = RaceMode.CircuitRace; Show(Screen.QuickRace); break;
                    case 1: Mode = RaceMode.TimeTrial; Show(Screen.QuickRace); break;
                    case 2: Show(Screen.Garage); break;
                    case 3: Show(Screen.Settings); break;
                    case 4: Quit(); break;
                }
                break;
            case Screen.QuickRace:
                if (Selection == 4 || Selection == 0) StartQuickRace(TrackInfos[TrackIndex].id, Mode, SelectedCar, Diff, LapChoices[LapIndex]);
                else Change(1);
                break;
            case Screen.Garage:
                if (Selection == 0) SelectPaint(PaintCursor); else if (Selection == 1) SelectCar(CarIndex + 1); else Back();
                break;
            case Screen.Settings:
                if (Selection == 2) Back(); else Change(1);
                break;
        }
        Refresh();
    }

    public void Back()
    {
        if (Transitioning) return;
        switch (Current)
        {
            case Screen.Main: Show(Screen.Title); break;
            case Screen.QuickRace: SaveChoices(); Show(Screen.Main, true, Mode == RaceMode.TimeTrial ? 1 : 0); break;
            case Screen.Garage: PaintCursor = PaintIndex; ApplyPaint(PaintIndex); Show(Screen.Main, true, 2); break;
            case Screen.Settings: Show(Screen.Main, true, 3); break;
        }
    }

    /// <summary>Garage: choose paint i. Owned → applied and saved. Locked → buys it when credits allow (else the price shakes).
    /// Returns true when the car now wears paint i.</summary>
    public bool SelectPaint(int i)
    {
        i = Mathf.Clamp(i, 0, Swatches.Length - 1);
        PaintCursor = i;
        if (!Owned(i))
        {
            if (RaceRecords.Credits < Swatches[i].price) { shakeT = 0.4f; ApplyPaint(PaintIndex); Refresh(); return false; }
            RaceRecords.AddCredits(-Swatches[i].price);
            RaceRecords.Data.ownedPaints.Add(Swatches[i].id);
            RaceRecords.Save();
        }
        PaintIndex = i;
        PlayerPrefs.SetString(KPaint, Swatches[i].id); PlayerPrefs.Save();
        GameSession.Paint = Swatches[i].color;
        ApplyPaint(i);
        Refresh();
        return true;
    }

    /// <summary>Jump to a screen (tests / screenshots).</summary>
    public void ShowScreen(Screen s) => Show(s, false);

    public Color CarColor => carPaint ? carPaint.color : Palette.CarPrimary;

    // ================= input =================
    void Update()
    {
        var kb = Keyboard.current; var gp = Gamepad.current;
        int dy = 0, dx = 0; bool submit = false, back = false;
        if (kb != null)
        {
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) dy = -1;
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) dy = 1;
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) dx = -1;
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) dx = 1;
            submit |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
            back |= kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame;
        }
        if (gp != null)
        {
            if (gp.dpad.up.wasPressedThisFrame) dy = -1;
            if (gp.dpad.down.wasPressedThisFrame) dy = 1;
            if (gp.dpad.left.wasPressedThisFrame) dx = -1;
            if (gp.dpad.right.wasPressedThisFrame) dx = 1;
            submit |= gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame;
            back |= gp.buttonEast.wasPressedThisFrame;
        }
        if (Current == Screen.Title && (dy != 0 || dx != 0)) { dy = dx = 0; }
        if (dy != 0 || dx != 0) Navigate(dy, dx);
        if (submit) Submit();
        else if (back) Back();

        Animate(Time.unscaledDeltaTime);
    }

    // Mouse: hover selects, click submits (raycast through the EventSystem's InputSystemUIInputModule).
    class Hover : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public MainMenu menu; public int row; public int value = -1;
        public void OnPointerEnter(PointerEventData e) { if (menu.Selection != row) { menu.Selection = row; menu.Refresh(); } }
        public void OnPointerClick(PointerEventData e)
        {
            menu.Selection = row;
            if (value >= 0 && menu.Current == Screen.Garage) { menu.SelectPaint(value); return; }
            if (value >= 0 && menu.Current == Screen.QuickRace && row == 0) { menu.TrackIndex = value; menu.Refresh(); return; }
            menu.Submit();
        }
    }

    // ================= screens =================
    void Show(Screen s, bool fadeIt = true, int select = 0)
    {
        if (fadeIt) { StartCoroutine(Cross(s, select)); return; }
        Current = s; Selection = select;
        foreach (var kv in screens) kv.Value.SetActive(kv.Key == s);
        RebuildItems();
        Refresh();
    }

    IEnumerator Cross(Screen s, int select)
    {
        Transitioning = true;
        yield return Fade(0f, 1f, 0.15f);
        Show(s, false, select);
        yield return Fade(1f, 0f, 0.15f);
        Transitioning = false;
    }

    IEnumerator Fade(float from, float to, float seconds)
    {
        fade.blocksRaycasts = true;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            fade.alpha = Mathf.Lerp(from, to, t / seconds);
            yield return null;
        }
        fade.alpha = to;
        fade.blocksRaycasts = to > 0.5f;
    }

    IEnumerator FadeAndLoad(string scene)
    {
        Transitioning = true;
        yield return Fade(fade.alpha, 1f, 0.3f);
        SceneManager.LoadScene(scene);
    }

    void Quit()
    {
#if UNITY_EDITOR
        Debug.Log("MainMenu: QUIT (ignored in the Editor)");
#else
        Application.Quit();
#endif
    }

    void SaveChoices()
    {
        PlayerPrefs.SetInt(KTrack, TrackIndex); PlayerPrefs.SetInt(KMode, (int)Mode);
        PlayerPrefs.SetInt(KDiff, (int)Diff); PlayerPrefs.SetInt(KLaps, LapIndex); PlayerPrefs.Save();
    }

    bool RowVisible(int row) => Current != Screen.QuickRace || Mode == RaceMode.CircuitRace || (row != 2 && row != 3);

    void Change(int dx)
    {
        switch (Current)
        {
            case Screen.QuickRace:
                if (Selection == 0) TrackIndex = (TrackIndex + dx + TrackInfos.Length) % TrackInfos.Length;
                else if (Selection == 1) Mode = Mode == RaceMode.CircuitRace ? RaceMode.TimeTrial : RaceMode.CircuitRace;
                else if (Selection == 2) Diff = (Difficulty)Mathf.Clamp((int)Diff + dx, 0, 2);
                else if (Selection == 3) LapIndex = Mathf.Clamp(LapIndex + dx, 0, LapChoices.Length - 1);
                SaveChoices();
                break;
            case Screen.Garage:
                if (Selection == 0) { PaintCursor = (PaintCursor + dx + Swatches.Length) % Swatches.Length; ApplyPaint(PaintCursor); }
                else if (Selection == 1) SelectCar(CarIndex + dx);
                break;
            case Screen.Settings:
                if (Selection == 0) GameSession.MasterVolume = Mathf.Round((GameSession.MasterVolume + dx * 0.1f) * 10f) / 10f;
                else if (Selection == 1)
                {
                    int c = (PlayerPrefs.GetInt(CameraController.PrefKey, 0) + dx + CamNames.Length) % CamNames.Length;
                    PlayerPrefs.SetInt(CameraController.PrefKey, c); PlayerPrefs.Save();
                }
                break;
        }
    }

    /// <summary>Garage: show and choose roster car i (wraps). Every car has the same physics; the choice is saved.</summary>
    public void SelectCar(int i)
    {
        int n = carIds != null ? carIds.Length : 0;
        if (n == 0) return;
        CarIndex = ((i % n) + n) % n;
        PlayerPrefs.SetString(KCar, carIds[CarIndex]); PlayerPrefs.Save();
        GameSession.CarId = carIds[CarIndex];
        ShowCar(CarIndex);
        ApplyPaint(Current == Screen.Garage ? PaintCursor : PaintIndex);
        Refresh();
    }

    void ShowCar(int i)
    {
        if (carModels == null || carModels.Length == 0) return;
        for (int k = 0; k < carModels.Length; k++) if (carModels[k]) carModels[k].SetActive(k == i);
        if (carPaints != null && i < carPaints.Length && carPaints[i]) carPaint = carPaints[i];
    }

    void ApplyPaint(int i)
    {
        if (!carPaint) return;
        carPaint.color = Swatches[i].color;
        carPaint.solid = true;
        carPaint.Apply();
    }

    // ================= build =================
    void Build()
    {
        root = UIKit.CreateCanvas(transform, "Menu Canvas");

        // Title
        var title = Group("Title");
        var t1 = UIKit.Label(title, "SUNSCAR RUN", 150, TextAlignmentOptions.Center, new Vector2(0, 108), Palette.Accent, FontStyles.Bold, true);
        t1.characterSpacing = 8f; t1.outlineWidth = 0.22f;
        FlagStripe(title, new Vector2(0.5f, 0.5f), new Vector2(0, 30), 560f);
        UIKit.Label(title, "STREET RACING ACROSS AFRICA", 30, TextAlignmentOptions.Center, new Vector2(0, -10), Palette.WithAlpha(Palette.CarSecondary, 0.7f), FontStyles.Bold, true).characterSpacing = 8f;
        var pePlate = UIKit.Rect(title, "Press Plate", new Vector2(0.5f, 0.5f), new Vector2(0, -270), new Vector2(420, 70), Palette.WithAlpha(Palette.Shadow, 0.85f));
        pressEnter = UIKit.Label(pePlate.transform, "PRESS ENTER", 40, TextAlignmentOptions.Center, Vector2.zero, Palette.CarSecondary, FontStyles.Bold);
        pressEnter.characterSpacing = 8f;
        pePlate.raycastTarget = true; pePlate.gameObject.AddComponent<Hover>().menu = this;

        // Main
        var main = Group("Main");
        Header(main, "SUNSCAR RUN");
        for (int i = 0; i < MainItems.Length; i++) Item(main, MainItems[i], i, new Vector2(120, 160 - i * 86), new Vector2(460, 70), 44);

        // Quick Race
        var qr = Group("QuickRace");
        Header(qr, "QUICK RACE");
        float cardStep = 1700f / TrackInfos.Length, cardW = cardStep - 20f;   // T17: four cards share the 1700 px row
        for (int i = 0; i < TrackInfos.Length; i++)
        {
            var card = UIKit.Rect(qr, "Track Card " + i, new Vector2(0f, 0.5f), new Vector2(120 + i * cardStep, 210), new Vector2(cardW, 230), Palette.WithAlpha(Palette.Shadow, 0.85f));
            card.raycastTarget = true; var h = card.gameObject.AddComponent<Hover>(); h.menu = this; h.row = 0; h.value = i;
            trackCards[i] = card;
            trackTexts[i] = UIKit.Label(card.transform, "", 28, TextAlignmentOptions.TopLeft, new Vector2(24, -20), Palette.CarSecondary, FontStyles.Bold);
            trackTexts[i].textWrappingMode = TextWrappingModes.Normal;
            trackTexts[i].rectTransform.offsetMax = new Vector2(-24, -20);
            trackRecords[i] = UIKit.Label(card.transform, "", 24, TextAlignmentOptions.BottomLeft, new Vector2(24, 18), Palette.Accent, FontStyles.Bold);
        }
        var modeRow = ValueRow(qr, "MODE", 1, 20, out modeValue, out modeLine);
        diffRow = ValueRow(qr, "DIFFICULTY", 2, -90, out diffValue, out diffLine);
        lapsRow = ValueRow(qr, "LAPS", 3, -200, out lapsValue, out lapsLine);
        Item(qr, "START", 4, new Vector2(120, -330), new Vector2(460, 80), 48);
        UIKit.Label(qr, "↑/↓  choose     ←/→  change     ENTER  start     Esc  back", 24, TextAlignmentOptions.BottomLeft, new Vector2(120, 90), Palette.WithAlpha(Palette.CarSecondary, 0.8f));
        _ = modeRow;

        // Garage
        var gar = Group("Garage");
        Header(gar, "GARAGE");
        var gp = UIKit.Rect(gar, "Garage Plate", new Vector2(0f, 0.5f), new Vector2(120, -10), new Vector2(760, 640), Palette.WithAlpha(Palette.Shadow, 0.85f));
        carTitle = UIKit.Label(gp.transform, SelectedCarName.ToUpperInvariant(), 44, TextAlignmentOptions.TopLeft, new Vector2(32, -28), Palette.CarSecondary, FontStyles.Bold);
        string[] stat = { "POWER", "WEIGHT", "TOP SPEED", "GRIP" };
        string[] val = { "565 hp", "1,300 kg", "232 km/h", "85" };
        float[] frac = { 0.8f, 0.6f, 0.75f, 0.85f };
        for (int i = 0; i < 4; i++)
        {
            float y = -110 - i * 46;
            UIKit.Label(gp.transform, stat[i], 24, TextAlignmentOptions.TopLeft, new Vector2(32, y), Palette.Accent, FontStyles.Bold);
            UIKit.Rect(gp.transform, "Bar Bg", new Vector2(0f, 1f), new Vector2(230, y - 6), new Vector2(340, 16), Palette.WithAlpha(Palette.CarSecondary, 0.18f));
            UIKit.Rect(gp.transform, "Bar", new Vector2(0f, 1f), new Vector2(230, y - 6), new Vector2(340 * frac[i], 16), Palette.Accent);
            UIKit.Label(gp.transform, val[i], 24, TextAlignmentOptions.TopLeft, new Vector2(590, y), Palette.CarSecondary, FontStyles.Bold);
        }
        UIKit.Label(gp.transform, "PAINT", 26, TextAlignmentOptions.TopLeft, new Vector2(32, -310), Palette.Accent, FontStyles.Bold).characterSpacing = 8f;
        Item(gp.transform, "", 0, new Vector2(16, -350), new Vector2(728, 210), 1, new Vector2(0f, 1f));   // the swatch row's highlight
        for (int i = 0; i < 8; i++)
        {
            float x = 60 + (i % 4) * 176, y = -380 - (i / 4) * 96;
            var ring = UIKit.Rect(gp.transform, "Swatch Ring " + i, new Vector2(0f, 1f), new Vector2(x - 6, y + 6), new Vector2(76, 76), Palette.Accent, UIKit.Circle());
            var dot = UIKit.Rect(gp.transform, "Swatch " + i, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(64, 64), Swatches[i].color, UIKit.Circle());
            dot.raycastTarget = true; var h = dot.gameObject.AddComponent<Hover>(); h.menu = this; h.row = 0; h.value = i;
            swatchRing[i] = ring; swatchDot[i] = dot;
            swatchPrice[i] = UIKit.Label(gp.transform, Swatches[i].price > 0 ? $"{Swatches[i].price / 1000}K" : "", 22, TextAlignmentOptions.TopLeft,
                                         new Vector2(x + 84, y - 20), Palette.CarSecondary, FontStyles.Bold);
        }
        paintName = UIKit.Label(gp.transform, "", 30, TextAlignmentOptions.TopLeft, new Vector2(32, -572), Palette.CarSecondary, FontStyles.Bold);
        paintStatus = UIKit.Label(gp.transform, "", 24, TextAlignmentOptions.TopRight, new Vector2(-32, -576), Palette.Accent, FontStyles.Bold);
        carRow = Item(gar, "CAR", 1, new Vector2(120, -400), new Vector2(760, 64), 32);
        Item(gar, "BACK", 2, new Vector2(900, -400), new Vector2(260, 64), 36);   // beside the CAR row (the bottom-left corner stays free)

        // Settings
        var set = Group("Settings");
        Header(set, "SETTINGS");
        ValueRow(set, "MASTER VOLUME", 0, 160, out volValue, out _);
        volFill = UIKit.Rect(set, "Volume Fill", new Vector2(0f, 0.5f), new Vector2(620, 160), new Vector2(0, 14), Palette.Accent);
        ValueRow(set, "DEFAULT CAMERA", 1, 50, out camValue, out _);
        Item(set, "BACK", 2, new Vector2(120, -80), new Vector2(300, 64), 36);

        // Always: credits top right, footer, fade overlay
        var crPlate = UIKit.Rect(root, "Credits Plate", new Vector2(1f, 1f), new Vector2(-40, -40), new Vector2(300, 64), Palette.WithAlpha(Palette.Shadow, 0.85f));
        creditsText = UIKit.Label(crPlate.transform, "", 32, TextAlignmentOptions.Center, Vector2.zero, Palette.Accent, FontStyles.Bold);
        footer = UIKit.Label(root, ModelCredits, 13, TextAlignmentOptions.BottomRight, new Vector2(-24, 14),
                             Palette.WithAlpha(Palette.CarSecondary, 0.75f));
        var f = UIKit.Rect(root, "Fade", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000, 3000), Palette.Shadow);
        fade = f.gameObject.AddComponent<CanvasGroup>(); fade.alpha = 1f;
    }

    Transform Group(string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(root, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        screens[(Screen)System.Enum.Parse(typeof(Screen), name)] = go;
        return rt;
    }

    void Header(Transform parent, string text)
    {
        var h = UIKit.Label(parent, text, 64, TextAlignmentOptions.TopLeft, new Vector2(120, -70), Palette.Accent, FontStyles.Bold);
        h.characterSpacing = 8f;
        FlagStripe(parent, new Vector2(0f, 1f), new Vector2(120, -158), 360f);
    }

    // 4-stripe flag bar (ZimGreen, ZimYellow, ZimRed, ZimBlack; 6 px each) under every screen title.
    static void FlagStripe(Transform parent, Vector2 anchor, Vector2 pos, float width)
    {
        Color[] c = { Palette.ZimGreen, Palette.ZimYellow, Palette.ZimRed, Palette.ZimBlack };
        for (int i = 0; i < 4; i++)
            UIKit.Rect(parent, "Flag Stripe " + i, anchor, pos + new Vector2(0, -i * 6), new Vector2(width, 6), c[i]);
    }

    static void RowLabel(Transform parent, string text, Vector2 pos)
    {
        UIKit.Label(parent, text, 24, TextAlignmentOptions.TopLeft, new Vector2(pos.x, pos.y - 540), Palette.Accent, FontStyles.Bold).characterSpacing = 8f;
    }

    readonly List<int> itemRow = new List<int>();
    readonly List<Screen> itemScreen = new List<Screen>();
    readonly List<Vector3> itemBaseScale = new List<Vector3>();

    // A selectable row: Shadow plate (unselected) / Accent fill with Shadow text (selected).
    TMP_Text Item(Transform parent, string text, int row, Vector2 pos, Vector2 size, float fontSize, Vector2? anchor = null)
    {
        var a = anchor ?? new Vector2(0f, 0.5f);
        var bg = UIKit.Rect(parent, "Item " + text, a, pos, size, Palette.WithAlpha(Palette.Shadow, 0.85f));
        bg.raycastTarget = true;
        var h = bg.gameObject.AddComponent<Hover>(); h.menu = this; h.row = row;
        var t = UIKit.Label(bg.transform, text, fontSize, TextAlignmentOptions.MidlineLeft, new Vector2(28, 0), Palette.CarSecondary, FontStyles.Bold);
        t.characterSpacing = 4f;
        allItems.Add((parent, bg, t, row));
        return t;
    }

    readonly List<(Transform parent, Image bg, TMP_Text text, int row)> allItems = new List<(Transform, Image, TMP_Text, int)>();

    // A label + value row (MODE  < CIRCUIT RACE >  description).
    GameObject ValueRow(Transform parent, string label, int row, float y, out TMP_Text value, out TMP_Text line)
    {
        var t = Item(parent, label, row, new Vector2(120, y), new Vector2(980, 96), 30);
        t.alignment = TextAlignmentOptions.TopLeft; t.rectTransform.anchoredPosition = new Vector2(28, -12);
        value = UIKit.Label(t.transform.parent, "", 34, TextAlignmentOptions.TopLeft, new Vector2(330, -10), Palette.CarSecondary, FontStyles.Bold);
        line = UIKit.Label(t.transform.parent, "", 24, TextAlignmentOptions.TopLeft, new Vector2(330, -56), Palette.WithAlpha(Palette.CarSecondary, 0.8f));
        return t.transform.parent.gameObject;
    }

    void RebuildItems()
    {
        itemBg.Clear(); itemText.Clear(); itemRow.Clear();
        var active = screens[Current].transform;
        foreach (var it in allItems)
        {
            if (!it.bg.transform.IsChildOf(active)) continue;
            itemBg.Add(it.bg); itemText.Add(it.text); itemRow.Add(it.row);
        }
    }

    // ================= refresh / animate =================
    void Refresh()
    {
        creditsText.text = $"CR {RaceRecords.Credits:N0}";
        // generic rows
        for (int i = 0; i < itemBg.Count; i++)
        {
            bool sel = itemRow[i] == Selection;
            var bg = itemBg[i];
            bool swatchRow = Current == Screen.Garage && itemRow[i] == 0;
            bg.color = sel ? (swatchRow ? Palette.WithAlpha(Palette.Accent, 0.22f) : Palette.Accent) : Palette.WithAlpha(Palette.Shadow, swatchRow ? 0f : 0.85f);
            Color tc = sel && !swatchRow ? Palette.Shadow : Palette.WithAlpha(Palette.CarSecondary, 0.8f);
            foreach (var t in bg.GetComponentsInChildren<TMP_Text>(true))
            {
                t.color = tc; t.outlineWidth = sel && !swatchRow ? 0f : 0.15f;
            }
        }
        if (Current == Screen.QuickRace) RefreshQuickRace();
        if (Current == Screen.Garage) RefreshGarage();
        if (Current == Screen.Settings)
        {
            float v = GameSession.MasterVolume;
            volValue.text = $"{Mathf.RoundToInt(v * 100)} %";
            volFill.rectTransform.sizeDelta = new Vector2(440f * v, 14);
            camValue.text = "‹  " + CamNames[Mathf.Clamp(PlayerPrefs.GetInt(CameraController.PrefKey, 0), 0, 2)] + "  ›";
            volFill.color = Selection == 0 ? Palette.Shadow : Palette.Accent;
        }
    }

    void RefreshQuickRace()
    {
        string modeId = RaceRecords.ModeId(Mode);
        for (int i = 0; i < TrackInfos.Length; i++)
        {
            var info = TrackInfos[i];
            string km = info.km;
            if (km == "" && tracks != null)
                foreach (var tc in tracks) if (tc && tc.trackId == info.id && tc.lengthMetres > 0) km = $"{tc.lengthMetres / 1000f:0.00} km";
            string facts = string.Join(" · ", new[] { info.place, km, info.corners, info.character }.Where(s => s != ""));
            trackTexts[i].text = $"{info.name}\n<size=22>{facts}</size>";
            var rec = RaceRecords.Get(info.id, modeId, SelectedCar);
            string medal = Mode == RaceMode.TimeTrial && rec.medal > 0 ? $"  ·  {RaceRecords.MedalName(rec.medal)}" : "";
            trackRecords[i].text = rec.bestLap > 0 ? (medal != "" ? "RECORD " : "LAP RECORD ") + $"{RaceManager.FormatTime(rec.bestLap)}{medal}" : "NO RECORD YET";
            bool chosen = i == TrackIndex, sel = chosen && Selection == 0;
            trackCards[i].color = sel ? Palette.Accent : chosen ? Palette.WithAlpha(Palette.Accent, 0.35f) : Palette.WithAlpha(Palette.Shadow, 0.85f);
            trackTexts[i].color = sel ? Palette.Shadow : Palette.CarSecondary;
            trackTexts[i].outlineWidth = sel ? 0f : 0.15f;
            trackRecords[i].color = sel ? Palette.Shadow : Palette.Accent;
            trackRecords[i].outlineWidth = sel ? 0f : 0.15f;
        }
        bool race = Mode == RaceMode.CircuitRace;
        diffRow.SetActive(race); lapsRow.SetActive(race);
        modeValue.text = race ? "‹  CIRCUIT RACE  ›" : "‹  TIME TRIAL  ›";
        modeLine.text = race ? "6 cars · standing start" : "Just you and the clock";
        diffValue.text = $"‹  {DiffNames[(int)Diff]}  ›";
        diffLine.text = DiffLines[(int)Diff];
        lapsValue.text = $"‹  {LapChoices[LapIndex]}  ›";
        lapsLine.text = LapChoices[LapIndex] == 1 ? "One lap sprint" : $"{LapChoices[LapIndex]} laps";
        // value texts follow their row's selection colours
        TintRow(modeValue, modeLine, Selection == 1); TintRow(diffValue, diffLine, Selection == 2); TintRow(lapsValue, lapsLine, Selection == 3);
    }

    static void TintRow(TMP_Text value, TMP_Text line, bool sel)
    {
        value.color = sel ? Palette.Shadow : Palette.CarSecondary;
        line.color = sel ? Palette.Shadow : Palette.WithAlpha(Palette.CarSecondary, 0.8f);
        value.outlineWidth = line.outlineWidth = sel ? 0f : 0.15f;
    }

    void RefreshGarage()
    {
        for (int i = 0; i < 8; i++)
        {
            bool cursor = i == PaintCursor && Selection == 0, worn = i == PaintIndex;
            swatchRing[i].enabled = cursor || worn;
            swatchRing[i].color = cursor ? Palette.Accent : Palette.WithAlpha(Palette.CarSecondary, 0.6f);
            bool owned = Owned(i);
            swatchPrice[i].text = owned ? (Swatches[i].price > 0 ? "OWNED" : "") : $"{Swatches[i].price / 1000}K";
            swatchPrice[i].color = owned ? Palette.WithAlpha(Palette.CarSecondary, 0.7f) : Palette.Accent;
            swatchDot[i].color = owned ? Swatches[i].color : Palette.WithAlpha(Swatches[i].color, 0.45f);
        }
        if (carTitle) carTitle.text = SelectedCarName.ToUpperInvariant();
        if (carRow) carRow.text = carIds != null && carIds.Length > 1 ? $"CAR   ‹  {SelectedCarName}  ›   {CarIndex + 1}/{carIds.Length}" : "CAR";
        var s = Swatches[PaintCursor];
        paintName.text = s.name;
        if (Owned(PaintCursor)) paintStatus.text = PaintCursor == PaintIndex ? "ON THE CAR" : "ENTER  APPLY";
        else paintStatus.text = RaceRecords.Credits >= s.price ? $"BUY {s.price:N0} CR" : $"LOCKED · {s.price:N0} CR";
        paintStatus.color = !Owned(PaintCursor) && RaceRecords.Credits < s.price ? Palette.ZimRed : Palette.Accent;
    }

    void Animate(float dt)
    {
        if (turntable) turntable.Rotate(0f, 10f * dt, 0f, Space.World);
        if (pressEnter) pressEnter.alpha = Mathf.Lerp(0.5f, 1f, 0.5f + 0.5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f / 1.6f));
        // selected rows grow to 1.06 (OutBack-ish via critically damped approach)
        for (int i = 0; i < itemBg.Count; i++)
        {
            bool sel = itemRow[i] == Selection && !(Current == Screen.Garage && itemRow[i] == 0);
            float target = sel ? 1.06f : 1f;
            var rt = itemBg[i].rectTransform;
            float s = Mathf.Lerp(rt.localScale.x, target, 1f - Mathf.Exp(-dt / 0.04f));
            rt.localScale = new Vector3(s, s, 1f);
        }
        if (shakeT > 0f && paintStatus)
        {
            shakeT -= dt;
            paintStatus.rectTransform.anchoredPosition = new Vector2(-32 + Mathf.Sin(Time.unscaledTime * 70f) * 8f * Mathf.Clamp01(shakeT / 0.4f), -576);
        }
        if (cameraRig)
        {
            camBlend = Mathf.MoveTowards(camBlend, Current == Screen.Title ? 0f : 1f, dt / 0.5f);
            float e = camBlend * camBlend * (3f - 2f * camBlend);
            cameraRig.position = Vector3.Lerp(camTitlePos, camMenuPos, e);
        }
    }
}
