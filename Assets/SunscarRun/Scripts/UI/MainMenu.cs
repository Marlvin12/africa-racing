using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Front end (GAME_DESIGN_PLAN §7, D2 UI_POLISH_PLAN §4–§5): boot splash → Title → Main (NFS-style tiles) → Quick Race
// setup / 3D Garage / Settings (tabs) → Credits, built at runtime on the smoked-glass style kit (UIShapes / UITheme /
// UITile / TopBadges / KeyHintBar) over the live 3D garage hall (BuildScene.MainMenu). Keyboard (arrows + Enter/Esc,
// Q/E tabs), gamepad (D-pad + A/B, LB/RB) and mouse (hover/click through the InputSystemUIInputModule) all drive the same
// public selection API: Navigate / Submit / Back. Every interaction plays a UISfx cue. Screen changes go through
// ScreenTransition (fade in-menu, slanted wipe to/from the garage, loading card into a race). Unscaled time throughout.
public class MainMenu : MonoBehaviour
{
    public enum Screen { Title, Main, QuickRace, Garage, Settings, Credits }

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
    /// <summary>True while a transition covers the screen (input ignored) or a race is loading.</summary>
    public bool Transitioning => ScreenTransition.Busy || ScreenTransition.Loading || loadingRace;
    bool loadingRace;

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
    public string SelectedCarName => carNames != null && carNames.Length > CarIndex ? carNames[CarIndex] : "Nyika Chui GT3";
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
        new TrackInfo { id = "mbare", scene = "MbareStreet", name = "MBARE STREET CIRCUIT", place = "HARARE · ZIMBABWE", km = "2.18 KM", corners = "14 CORNERS", character = "TECHNICAL" },
        new TrackInfo { id = "savanna", scene = "SavannaCircuit", name = "SAVANNA CIRCUIT", place = "OPEN PLAINS", km = "", corners = "", character = "FLOWING" },
        new TrackInfo { id = "vicfalls", scene = "VictoriaFalls", name = "ZAMBEZI CIRCUIT", place = "VICTORIA FALLS · ZIMBABWE", km = "2.68 KM", corners = "14 CORNERS", character = "FAST" },
        new TrackInfo { id = "capetown", scene = "CapeTown", name = "ATLANTIC CIRCUIT", place = "CAPE TOWN · SOUTH AFRICA", km = "", corners = "18 CORNERS", character = "EXPERT" },
    };

    static readonly string[] Tips =
    {
        "Brake in a straight line, then turn. ABS lets you keep steering, but the tyres only have so much grip.",
        "SUNSCAR BOOST refills while you drift, draft and overtake. Save it for the exit of a slow corner.",
        "Clean thirds of a lap top up your boost. Walls cost you more than time.",
        "Purple sector = your best ever. Green = faster than your last. Chase the purple.",
        "Hold your line in the Market Chicane: the kerbs are friendly, the Durawall is not.",
        "Press C to switch between chase, hood and cockpit cameras.",
    };

    static readonly string[] DiffNames = { "EASY", "MEDIUM", "HARD" };
    static readonly string[] DiffLines = { "Forgiving rivals. Learn the streets.", "Club racers. Earn your podium.", "Mbare's best. No gifts." };
    static readonly string[] CamNames = { "CHASE", "HOOD", "COCKPIT" };

    // Real-world spec flavour for the car switcher (in-game physics are the GT3 R baseline for every car).
    struct CarSpec { public string cls; public int hp, kg, top; public float zeroTo100; }
    static readonly Dictionary<string, CarSpec> Specs = new Dictionary<string, CarSpec>
    {
        { "gt3r", new CarSpec { cls = "A", hp = 565, kg = 1300, top = 290, zeroTo100 = 3.0f } },
        { "m4gt3", new CarSpec { cls = "A", hp = 590, kg = 1300, top = 290, zeroTo100 = 3.0f } },
        { "p930", new CarSpec { cls = "C", hp = 260, kg = 1140, top = 250, zeroTo100 = 5.4f } },
        { "r34", new CarSpec { cls = "B", hp = 276, kg = 1560, top = 250, zeroTo100 = 4.9f } },
        { "e36", new CarSpec { cls = "C", hp = 286, kg = 1460, top = 250, zeroTo100 = 5.4f } },
        { "one1", new CarSpec { cls = "S", hp = 1341, kg = 1360, top = 440, zeroTo100 = 2.8f } },
        { "chiron", new CarSpec { cls = "S", hp = 1479, kg = 1995, top = 420, zeroTo100 = 2.4f } },
        { "ek9", new CarSpec { cls = "D", hp = 158, kg = 1050, top = 215, zeroTo100 = 7.4f } },
    };
    CarSpec Spec => Specs.TryGetValue(SelectedCar, out var s) ? s : Specs["gt3r"];

    /// <summary>Car + scenery model attributions (Sketchfab, CC BY 4.0); the full list incl. non-car assets is docs/CREDITS.md.</summary>
    public const string ModelCredits =
        "CREDITS — 3D car models from Sketchfab, CC BY 4.0 (creativecommons.org/licenses/by/4.0)\n" +
        "Nyika Chui GT3 — model by MattDoesBlender — sketchfab.com/3d-models/a8e576ea58c3442ba51914717011546e\n" +
        "Matopo Kudu GT3 — model by MattDoesBlender — sketchfab.com/3d-models/0bc3c533179f428db2838e573e0d0b92\n" +
        "Nyika Duma 75 Turbo — model by Lexyc16 — sketchfab.com/3d-models/de1ffd344c41481892511f7fd332c136\n" +
        "Sahel Addax GT-S — model by Lexyc16 — sketchfab.com/3d-models/ff8fb2251dfa4bb9979e7022c5a6666c\n" +
        "Matopo Bushbuck TC — model by TinoD2 — sketchfab.com/3d-models/762b90efd3dc413cb61c3e3c8097b8ac\n" +
        "Sahel Simoom R — model by OneSteven — sketchfab.com/3d-models/b4e5a4c5fa5d4d45acd6715d3325254f\n" +
        "Limpopo Mopane 16 — model by ALIEEEN — sketchfab.com/3d-models/374890e62c5a44e9a739ca638b6e0a18\n" +
        "Limpopo Dassie R — model by rifdanzz — sketchfab.com/3d-models/f81da34570b145deb463fa091604d251\n" +
        "All cars modified for Sunscar Run: badges, brand text and sponsor logos removed, renamed, repainted, wheels split\n" +
        "Scenery: JACARANDA_TREE — RokoSama · Acacia tree — evolveduk · Low Poly 2013 Toyota HiAce — Alvin.Woodly · Generic passenger car pack — comrade1280 · Modular Slums — alexferrart3D (repainted)\n" +
        "Simple 90's Kiosk — Vagabondare (repainted) · Low Detail Animated Crowd — shahriyarshahrabi · Ps2 style Senegalese Casamance male and female — humansoftheworld · fruit market stall — Isa_van_den_Bosch · Market Props — shonesplash3\n" +
        "Phase 2/3 scenery (CC BY 4.0, some modified): arcoma330 · own.guest · sebodeweb · DanielZhabotinsky · Alex.Ka. · ahmagh2e · ajith009 · Bowen154 · commonspence · novusod · moldydoldy · Elbolilloduro · Lost_Gecko · l0wpoly\n" +
        "mira9 · TampaJoey · whisper.alt · jacky15621419 · TomasKiniulis · Yanez-Designs · thundermind · lolipop_1707 · Pixel-bit · juhyt80 · norgeotloic · polyone · jungle_jim · PlantCatalog · evolveduk · rhcreations · bumstrum · ChristosRami.studio · EddyNL · dannzjs · randombug · planeta-elefante (titles: docs/CREDITS.md)\n" +
        "Car names and makers are fictional.";

    /// <summary>D2 UI assets (fonts, icons, input glyphs, sounds, garage hall) — shown on the Credits screen.</summary>
    public const string UiCredits =
        "Garage: \"Warehouse FBX Model Free\" — Nicholas01 — CC BY 4.0 — sketchfab.com/3d-models/warehouse-fbx-model-free-daa7fd3ff88945298d00045ca40a4c03\n" +
        "\"Carlift\", \"Tire Rack\", \"Toolbox\" — roughdominator — CC BY 4.0 — sketchfab.com/roughdominator\n" +
        "Barlow typeface © 2017 The Barlow Project Authors — SIL Open Font License 1.1\n" +
        "Icons: Tabler Icons (MIT) by Paweł Kuna · Input prompts: Kenney (CC0)\n" +
        "UI sounds: Kenney Interface Sounds, UI Audio, Impact Sounds, Music Jingles (CC0) · \"Swishes Sound Pack\" — artisticdude (CC0) · \"Air whoosh\" — pyranostudios (CC0)\n" +
        "Garage engine: \"racing car engine sound loops\" — domasx2 (CC0) · \"Car engine start\" — looneybits (CC0) · \"Car Sound Effects Pack\" — ggbotnet (CC0)\n" +
        "Menu music: procedural mbira loop (Karplus–Strong), made for Sunscar Run";

    // ================= UI state =================
    Transform root;
    CanvasGroup uiGroup;
    readonly Dictionary<Screen, GameObject> screens = new Dictionary<Screen, GameObject>();
    TopBadges badges;
    KeyHintBar hints;
    Image vignette, bottomShade;
    // title
    TMP_Text pressText; Image pressGlyph; RectTransform pressRow;
    CanvasGroup splash; float splashT = -1f; RectTransform splashMask, splashRail; CanvasGroup splashFlag, splashLegal;
    static bool splashShown;
    // main
    readonly List<UITile> mainTiles = new List<UITile>();
    TMP_Text quitText; Image quitBg;
    // quick race
    readonly List<Image> cardFrame = new List<Image>();
    readonly List<RectTransform> cardRt = new List<RectTransform>();
    readonly List<Image> cardRail = new List<Image>();
    TMP_Text qrTitle, infoName, infoStats, infoRecord, modeValue, modeLine, diffValue, diffLine, lapsValue, lapsLine, startText;
    RawImage infoMap;
    Row modeRow, diffRow, lapsRow; Image startBg;
    // garage
    public enum Category { CarSelect, Paint, Livery, Wheels, Performance, Exhaust }
    /// <summary>Active CUSTOMIZE tab (Q/E, LB/RB, mouse); opens on PAINT.</summary>
    public Category GarageCategory { get; private set; } = Category.Paint;
    readonly List<UITile> garageTiles = new List<UITile>();
    readonly Dictionary<Category, GameObject> panels = new Dictionary<Category, GameObject>();
    RectTransform panelRt; Image switcherBg, switcherRail; TMP_Text switcherName, switcherCount, switcherClass, switcherStats;
    readonly Image[] swatchRing = new Image[8], swatchDot = new Image[8];
    readonly RectTransform[] swatchRt = new RectTransform[8];
    TMP_Text paintName, paintStatus, carListText, revHint; Image revRing;
    StatBar[] perfBars; TMP_Text perfNote;
    GaragePlatform platform; GarageOrbitCam orbit; RevPreview rev; AudioSource garageOneShot; MenuMusic music;
    Transform carPivot; bool viewCar;
    // settings
    static readonly string[] SettingTabs = { "AUDIO", "DISPLAY", "CONTROLS", "ASSISTS", "CREDITS" };
    int settingsTab;
    readonly List<TMP_Text> tabTexts = new List<TMP_Text>();
    readonly List<Image> tabBgs = new List<Image>();
    readonly List<SRow> settingRows = new List<SRow>();
    TMP_Text settingsDesc, settingsDescTitle;
    // credits
    RectTransform creditsContent; float creditsScroll;

    // A glass selectable row (value rows, settings rows): plate + amber rail + label + value; white when selected.
    class Row
    {
        public Image bg, rail; public TMP_Text label, value, line; public RectTransform rt; public bool locked;
        public void Set(bool sel)
        {
            UITween.Color(bg, sel ? PaletteUI.Text : PaletteUI.A(PaletteUI.Glass, 0.78f), UITheme.TFast);
            Color ink = sel ? PaletteUI.TextOnLight : locked ? PaletteUI.TextMute : PaletteUI.Text;
            if (label) label.color = sel ? PaletteUI.A(PaletteUI.TextOnLight, 0.75f) : PaletteUI.TextDim;
            if (value) value.color = ink;
            if (line) line.color = sel ? PaletteUI.A(PaletteUI.TextOnLight, 0.7f) : PaletteUI.TextDim;
            if (rail) rail.enabled = sel;
            UITween.Scale(rt, sel ? 1.02f : 1f, UITheme.TFast);
        }
    }

    class SRow
    {
        public int tab; public string label, desc; public bool locked;
        public System.Func<string> value; public System.Func<int> slider; public System.Action<int> change; public System.Action submit;
        public Row row; public Image[] segs;
    }

    int RowCount => Current switch
    {
        Screen.Title => 1,
        Screen.Main => 6,            // RACE, TIME TRIAL, GARAGE, CAREER, SETTINGS, QUIT
        Screen.QuickRace => 5,       // TRACK, MODE, DIFFICULTY, LAPS, START
        Screen.Garage => 2,          // active category control (paint rail …), car switcher
        Screen.Settings => Mathf.Max(1, TabRows().Count),
        _ => 1,
    };

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        GameSession.ApplySettings();
        UITheme.Ensure();
        ScreenTransition.Ensure();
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
        BuildStage();
        EnsureEventSystem();
        Build();
        ApplyPaint(PaintIndex);
        Show(Screen.Title, false);
        if (!splashShown && !ScreenTransition.FastMode) StartSplash(); else if (splash) splash.gameObject.SetActive(false);
        splashShown = true;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    static void EnsureEventSystem()
    {
        if (EventSystem.current) return;
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
        es.transform.SetParent(null);
    }

    // The 3D side (plan §5.3): the car faces the decorated far wall's camera side, sits on the glowing platform, and the
    // menu camera becomes an orbit camera whose pose follows the screen / focused tile.
    void BuildStage()
    {
        if (turntable)
        {
            turntable.rotation = Quaternion.Euler(0f, 180f, 0f);
            carPivot = new GameObject("Car Pivot").transform;
            carPivot.SetPositionAndRotation(new Vector3(turntable.position.x, 0f, turntable.position.z), turntable.rotation * Quaternion.Euler(0f, 35f, 0f));
            platform = GaragePlatform.Create(null, carPivot.position);
            platform.transform.rotation = carPivot.rotation * Quaternion.Euler(0f, 90f, 0f);
        }
        if (cameraRig && carPivot)
        {
            orbit = cameraRig.GetComponent<GarageOrbitCam>();
            if (!orbit) orbit = cameraRig.gameObject.AddComponent<GarageOrbitCam>();
            orbit.target = carPivot; orbit.userInput = false;
            orbit.SetPose(-40f, 6f, 7.4f, 1.7f, 1.5f); orbit.Snap();
        }
        var revGo = new GameObject("Rev Preview");
        revGo.transform.SetParent(transform, false);
        var loop = revGo.AddComponent<AudioSource>();
        loop.clip = Resources.Load<AudioClip>("UI/Engine/oga_domasx2_loop_2_0"); loop.spatialBlend = 0f; loop.playOnAwake = false;
        rev = revGo.AddComponent<RevPreview>(); rev.loop = loop.clip ? loop : null; rev.body = turntable;
        rev.rollAxis = Quaternion.Euler(0f, 35f, 0f) * Vector3.forward;   // menu cars sit at 35° on the turntable
        garageOneShot = revGo.AddComponent<AudioSource>(); garageOneShot.spatialBlend = 0f; garageOneShot.playOnAwake = false;
        music = MenuMusic.Create(transform);
    }

    // ================= public API (also used by tests) =================

    /// <summary>Sets up GameSession and loads the track behind the loading card. track: "mbare" | "savanna" | "vicfalls" | "capetown"; car: "gt3r".</summary>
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
            m.loadingRace = true;
            GridIntro.Pending = true;
            var info = TrackInfos[ti];
            string place = info.place + (mode == RaceMode.TimeTrial ? "  ·  TIME TRIAL" : $"  ·  {Mathf.Max(1, laps)} LAP{(laps == 1 ? "" : "S")}  ·  {DiffNames[(int)difficulty]}");
            ScreenTransition.Ensure().LoadScene(info.scene, info.name, place, Tips[Random.Range(0, Tips.Length)],
                Resources.Load<Texture2D>("UI/TrackShots/" + info.id), Resources.Load<Texture2D>("UI/TrackMaps/" + info.id));
        }
        else SceneManager.LoadScene(TrackInfos[ti].scene);
    }

    /// <summary>Navigate the current screen: dy moves between rows (+1 = down), dx changes the row's value. On Main both
    /// step through the tiles in reading order.</summary>
    public void Navigate(int dy, int dx)
    {
        if (Transitioning) return;
        switch (Current)
        {
            case Screen.Title: return;
            case Screen.Main:
            {
                int step = dy != 0 ? dy : dx;
                if (step == 0) break;
                Selection = ((Selection + step) % 6 + 6) % 6;
                UISfx.Play(UISfx.Cue.Move);
                PoseCamera();
                break;
            }
            case Screen.Credits:
                creditsScroll += dy * 120f;
                if (dy != 0) UISfx.Play(UISfx.Cue.Move);
                break;
            default:
                if (dy != 0)
                {
                    int n = RowCount, s = Selection;
                    do { s = ((s + dy) % n + n) % n; } while (!RowVisible(s) && s != Selection);
                    Selection = s;
                    UISfx.Play(UISfx.Cue.Move);
                }
                if (dx != 0) Change(dx);
                break;
        }
        Refresh();
    }

    public void Submit()
    {
        if (Transitioning) return;
        switch (Current)
        {
            case Screen.Title:
                UISfx.Play(UISfx.Cue.Confirm);
                if (splash) splash.gameObject.SetActive(false);
                Show(Screen.Main);
                break;
            case Screen.Main:
                if (Selection < mainTiles.Count && !mainTiles[Selection].Press()) break;   // CAREER: locked cue + shake
                switch (Selection)
                {
                    case 0: Mode = RaceMode.CircuitRace; Show(Screen.QuickRace); break;
                    case 1: Mode = RaceMode.TimeTrial; Show(Screen.QuickRace); break;
                    case 2: Show(Screen.Garage); break;
                    case 4: Show(Screen.Settings); break;
                    case 5: UISfx.Play(UISfx.Cue.Confirm); Quit(); break;
                }
                break;
            case Screen.QuickRace:
                if (Selection == 4 || Selection == 0)
                {
                    UISfx.Play(UISfx.Cue.Confirm);
                    if (startBg) UITween.Punch(startBg.transform, 1.08f, 0.2f);
                    StartQuickRace(TrackInfos[TrackIndex].id, Mode, SelectedCar, Diff, LapChoices[LapIndex]);
                }
                else Change(1);
                break;
            case Screen.Garage:
                if (Selection == 1) SelectCar(CarIndex + 1);
                else if (GarageCategory == Category.Paint) SelectPaint(PaintCursor);
                else if (GarageCategory == Category.CarSelect) SelectCar(CarIndex + 1);
                else if (GarageCategory == Category.Livery || GarageCategory == Category.Wheels) { UISfx.Play(UISfx.Cue.Locked); UITween.Shake(panelRt, 8f, 0.3f); }
                else UISfx.Play(UISfx.Cue.Select);
                break;
            case Screen.Settings:
            {
                var rows = TabRows();
                if (Selection < rows.Count)
                {
                    var r = rows[Selection];
                    if (r.locked) { UISfx.Play(UISfx.Cue.Locked); UITween.Shake(r.row.rt, 8f, 0.3f); }
                    else if (r.submit != null) { UISfx.Play(UISfx.Cue.Confirm); r.submit(); }
                    else Change(1);
                }
                break;
            }
            case Screen.Credits: Back(); return;
        }
        Refresh();
    }

    public void Back()
    {
        if (Transitioning) return;
        switch (Current)
        {
            case Screen.Title: return;
            case Screen.Main: UISfx.Play(UISfx.Cue.Back); Show(Screen.Title); break;
            case Screen.QuickRace: UISfx.Play(UISfx.Cue.Back); SaveChoices(); Show(Screen.Main, true, Mode == RaceMode.TimeTrial ? 1 : 0); break;
            case Screen.Garage:
                UISfx.Play(UISfx.Cue.Back);
                if (viewCar) ToggleViewCar();
                PaintCursor = PaintIndex; ApplyPaint(PaintIndex); Show(Screen.Main, true, 2); break;
            case Screen.Settings: UISfx.Play(UISfx.Cue.Back); Show(Screen.Main, true, 4); break;
            case Screen.Credits: UISfx.Play(UISfx.Cue.Back); settingsTab = 4; Show(Screen.Settings, true, 0); break;
        }
    }

    /// <summary>Garage: choose paint i. Owned → applied and saved. Locked → buys it when credits allow (else the price shakes).
    /// Returns true when the car now wears paint i.</summary>
    public bool SelectPaint(int i)
    {
        i = Mathf.Clamp(i, 0, Swatches.Length - 1);
        PaintCursor = i;
        bool bought = false;
        if (!Owned(i))
        {
            if (RaceRecords.Credits < Swatches[i].price)
            {
                UISfx.Play(UISfx.Cue.Error);
                if (paintStatus) UITween.Shake(paintStatus.rectTransform, 10f, 0.35f);
                ApplyPaint(PaintIndex); Refresh(); return false;
            }
            RaceRecords.AddCredits(-Swatches[i].price);
            RaceRecords.Data.ownedPaints.Add(Swatches[i].id);
            RaceRecords.Save();
            bought = true;
        }
        UISfx.Play(bought ? UISfx.Cue.Purchase : UISfx.Cue.Select);
        if (bought && platform) platform.Pulse();
        PaintIndex = i;
        PlayerPrefs.SetString(KPaint, Swatches[i].id); PlayerPrefs.Save();
        GameSession.Paint = Swatches[i].color;
        ApplyPaint(i);
        RefreshBadges(bought);
        Refresh();
        return true;
    }

    /// <summary>Jump to a screen (tests / screenshots).</summary>
    public void ShowScreen(Screen s) => Show(s, false);

    public Color CarColor => carPaint ? carPaint.color : Palette.CarPrimary;

    /// <summary>Garage: switch the CUSTOMIZE tab (Q/E, LB/RB, tile click).</summary>
    public void SetCategory(Category c, bool sound = true)
    {
        if (c == GarageCategory && sound) return;
        GarageCategory = c;
        if (sound) { UISfx.Play(UISfx.Cue.Tab); UISfx.Play(UISfx.Cue.WhooshShort, 0.6f); }
        foreach (var kv in panels) kv.Value.SetActive(kv.Key == c);
        if (panelRt)
        {
            var home = new Vector2(-UITheme.Gutter, 360f);
            panelRt.anchoredPosition = home + new Vector2(60f, 0f);
            UITween.Move(panelRt, home, UITheme.TMed, Ease.OutCubic);
        }
        if (orbit && Current == Screen.Garage)
        {
            var f = c == Category.Wheels ? GarageOrbitCam.Focus.Wheels : c == Category.Exhaust ? GarageOrbitCam.Focus.Exhaust
                  : c == Category.Paint ? GarageOrbitCam.Focus.Paint : GarageOrbitCam.Focus.Hero;
            orbit.SetFocus(f); orbit.screenShift = 0f; orbit.idleDriftDegPerSec = 4f;
        }
        if (c != Category.Paint) { PaintCursor = PaintIndex; ApplyPaint(PaintIndex); }
        Refresh();
    }

    // ================= input =================
    void Update()
    {
        bool garage = Current == Screen.Garage;
        var mf = SunscarInput.ReadMenu(garage);   // D6: SunscarControls UI map (empty while a rebind is listening)
        int dy = mf.dy, dx = mf.dx; bool submit = mf.submit, back = mf.back, tabL = mf.tabL, tabR = mf.tabR, viewKey = mf.view, revHeld = mf.revHeld;
        UIInputMode.Poll();
        if (splashT >= 0f && (submit || back) && Time.unscaledTime - splashT > 0.8f) { EndSplash(); submit = back = false; }
        if (Current == Screen.Title && (dy != 0 || dx != 0)) { dy = dx = 0; }
        if (garage && viewCar && (dy != 0 || dx != 0 || submit)) { dy = dx = 0; submit = false; }
        if (dy != 0 || dx != 0) Navigate(dy, dx);
        if (submit) Submit();
        else if (back) { if (garage && viewCar) ToggleViewCar(); else Back(); }
        if (!Transitioning && (tabL || tabR))
        {
            if (garage) SetCategory((Category)(((int)GarageCategory + (tabR ? 1 : -1) + 6) % 6));
            else if (Current == Screen.Settings) SetTab((settingsTab + (tabR ? 1 : -1) + SettingTabs.Length) % SettingTabs.Length);
        }
        if (garage && viewKey && !Transitioning) ToggleViewCar();

        // garage engine: idle loop while in the garage, W / RT revs it (any tab); music ducks under it
        if (rev && rev.loop)
        {
            if (garage) { if (!rev.loop.isPlaying) rev.loop.Play(); rev.Drive(revHeld); }
            else if (rev.loop.isPlaying) rev.loop.Stop();
            if (music) music.Duck(garage ? Mathf.Lerp(0.55f, 0.25f, rev.Rev01) : 1f);
        }
        Animate(Time.unscaledDeltaTime);
    }

    void ToggleViewCar()
    {
        viewCar = !viewCar;
        UISfx.Play(viewCar ? UISfx.Cue.WhooshShort : UISfx.Cue.PanelOpen);
        UITween.Alpha(uiGroup, viewCar ? 0f : 1f, UITheme.TMed);
        if (orbit) { orbit.userInput = viewCar; orbit.SetFocus(viewCar ? GarageOrbitCam.Focus.Free : GarageOrbitCam.Focus.Hero); }
    }

    // Mouse on glass rows / swatches / cards: hover moves the selection (+ tick), click submits or picks.
    class RowHover : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public MainMenu menu; public int row; public System.Action click;
        public void OnPointerEnter(PointerEventData e)
        {
            UISfx.Play(UISfx.Cue.Hover);
            if (menu.Selection != row && !menu.Transitioning) { menu.Selection = row; menu.Refresh(); }
        }
        public void OnPointerClick(PointerEventData e)
        {
            if (menu.Transitioning) return;
            menu.Selection = row;
            if (click != null) { click(); menu.Refresh(); } else menu.Submit();
        }
    }

    RowHover Hover(Graphic g, int row, System.Action click = null)
    {
        g.raycastTarget = true;
        var h = g.gameObject.AddComponent<RowHover>(); h.menu = this; h.row = row; h.click = click;
        return h;
    }

    // ================= screens =================
    void Show(Screen s, bool animate = true, int select = 0)
    {
        if (!animate) { Swap(s, select); return; }
        var st = ScreenTransition.Ensure();
        bool big = s == Screen.Garage || Current == Screen.Garage;
        if (big) st.Wipe(() => Swap(s, select)); else st.Fade(() => Swap(s, select));
    }

    void Swap(Screen s, int select)
    {
        Current = s; Selection = select;
        foreach (var kv in screens) kv.Value.SetActive(kv.Key == s);
        bool shell = s != Screen.Title;
        badges.gameObject.SetActive(shell && s != Screen.Credits);
        hints.gameObject.SetActive(shell);
        vignette.enabled = s != Screen.Garage;
        bottomShade.enabled = s == Screen.Garage;
        switch (s)
        {
            case Screen.Main:
                hints.SetHints((KeyHintBar.Act.Select, "SELECT"), (KeyHintBar.Act.Back, "BACK"), (KeyHintBar.Act.NavigateH, "NAVIGATE"));
                for (int i = 0; i < mainTiles.Count; i++) { mainTiles[i].SetSelected(i == Selection, true); mainTiles[i].Intro(i * UITheme.Stagger); }
                break;
            case Screen.QuickRace:
                hints.SetHints((KeyHintBar.Act.Select, "START"), (KeyHintBar.Act.Back, "BACK"), (KeyHintBar.Act.NavigateH, "CHANGE"), (KeyHintBar.Act.Navigate, "NAVIGATE"));
                qrTitle.text = Mode == RaceMode.TimeTrial ? "TIME TRIAL" : "RACE";
                for (int i = 0; i < cardRt.Count; i++) IntroRt(cardRt[i], i * UITheme.Stagger);
                break;
            case Screen.Garage:
                hints.SetHints((KeyHintBar.Act.Select, "SELECT"), (KeyHintBar.Act.Back, "BACK"), (KeyHintBar.Act.TabLeft, "PREV TAB"), (KeyHintBar.Act.TabRight, "NEXT TAB"),
                               (KeyHintBar.Act.ViewCar, "VIEW CAR"), (KeyHintBar.Act.RevEngine, "REV ENGINE"));
                PaintCursor = PaintIndex;
                GarageCategory = Category.Paint;
                SetCategory(Category.Paint, false);
                for (int i = 0; i < garageTiles.Count; i++) garageTiles[i].Intro(i * UITheme.Stagger);
                if (garageOneShot) { var c = Resources.Load<AudioClip>("UI/Engine/oga_ggbotnet_car_engine_start_up"); if (c) garageOneShot.PlayOneShot(c, 0.55f * AudioMix.Sfx); }
                break;
            case Screen.Settings:
                SettingsHints();
                SetTab(settingsTab, false);
                break;
            case Screen.Credits:
                hints.SetHints((KeyHintBar.Act.Back, "BACK"), (KeyHintBar.Act.Navigate, "SCROLL"));
                creditsScroll = 0f;
                break;
        }
        PoseCamera(true);
        RefreshBadges(false);
        Refresh();
    }

    static void IntroRt(RectTransform rt, float delay)
    {
        var cg = rt.GetComponent<CanvasGroup>(); if (!cg) cg = rt.gameObject.AddComponent<CanvasGroup>();
        Vector2 home = rt.anchoredPosition; cg.alpha = 0f;
        float total = delay + UITheme.TMed;
        UITween.Run(cg, UITween.Ch.Alpha, total, Ease.Linear, k =>
        {
            float e = Ease.OutCubic(Mathf.Clamp01((k * total - delay) / UITheme.TMed));
            cg.alpha = e; rt.anchoredPosition = home + new Vector2(0f, -24f * (1f - e));
        });
    }

    // Camera framing per screen (plan §4.3): the selected main tile nudges the orbit (RACE pushes in, GARAGE swings to
    // the flank, SETTINGS pulls back).
    void PoseCamera(bool snapShift = false)
    {
        if (!orbit) return;
        orbit.userInput = Current == Screen.Garage && viewCar;
        switch (Current)
        {
            case Screen.Title: orbit.SetPose(-40f, 6f, 7.4f, 1.7f, 1.5f); break;
            case Screen.Main:
                if (Selection == 0) orbit.SetPose(-32f, 5f, 6.0f, 1.3f, 0f);
                else if (Selection == 2) orbit.SetPose(-85f, 5f, 6.6f, 1.4f, 0f);
                else if (Selection == 4) orbit.SetPose(-50f, 11f, 8.6f, 1.9f, 0f);
                else orbit.SetPose(-44f, 7f, 7.0f, 1.5f, 0f);
                break;
            case Screen.QuickRace: orbit.SetPose(-44f, 9f, 8.6f, 2.4f, 0f); break;
            case Screen.Garage: break;   // SetCategory chose the focus preset
            default: orbit.SetPose(-55f, 10f, 8.2f, 2.3f, 2f); break;
        }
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
                if (Selection == 0) { TrackIndex = (TrackIndex + dx + TrackInfos.Length) % TrackInfos.Length; UISfx.Play(UISfx.Cue.TileSlide); }
                else
                {
                    if (Selection == 1) Mode = Mode == RaceMode.CircuitRace ? RaceMode.TimeTrial : RaceMode.CircuitRace;
                    else if (Selection == 2) Diff = (Difficulty)Mathf.Clamp((int)Diff + dx, 0, 2);
                    else if (Selection == 3) LapIndex = Mathf.Clamp(LapIndex + dx, 0, LapChoices.Length - 1);
                    UISfx.Play(UISfx.Cue.Move, 1f, dx > 0 ? 1.03f : 0.97f);
                    if (Selection == 1) qrTitle.text = Mode == RaceMode.TimeTrial ? "TIME TRIAL" : "RACE";
                }
                SaveChoices();
                break;
            case Screen.Garage:
                if (Selection == 1 || GarageCategory == Category.CarSelect) SelectCar(CarIndex + dx);
                else if (GarageCategory == Category.Paint)
                {
                    PaintCursor = (PaintCursor + dx + Swatches.Length) % Swatches.Length; ApplyPaint(PaintCursor);
                    UISfx.Play(UISfx.Cue.TileSlide);
                }
                else UISfx.Play(UISfx.Cue.Move);
                break;
            case Screen.Settings:
            {
                var rows = TabRows();
                if (Selection < rows.Count)
                {
                    var r = rows[Selection];
                    if (r.locked) { UISfx.Play(UISfx.Cue.Locked); UITween.Shake(r.row.rt, 8f, 0.3f); }
                    else if (r.change != null) { r.change(dx); UISfx.Play(r.slider != null ? UISfx.Cue.SliderTick : UISfx.Cue.Toggle); }
                    else UISfx.Play(UISfx.Cue.Select);   // info rows (controls table) still answer
                }
                break;
            }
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
        UISfx.Play(UISfx.Cue.TileSlide);
        if (garageOneShot && Application.isPlaying)
        {
            var c = Resources.Load<AudioClip>("UI/Engine/oga_ggbotnet_car_door_close");
            if (c) garageOneShot.PlayOneShot(c, 0.5f * AudioMix.Sfx);
        }
        if (platform) platform.Pulse();
        if (switcherName) UITween.Punch(switcherName.transform, 1.06f, 0.2f);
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

    void RefreshBadges(bool animate)
    {
        if (!badges) return;
        badges.Set(carIds != null && carIds.Length > 0 ? carIds.Length : 1, PlayerLevel.Level, PlayerLevel.Progress01, RaceRecords.Credits, animate);
    }

    // ================= build =================
    static Sprite Icon(string name) => Resources.Load<Sprite>("UI/Icons/icon_" + name);

    void Build()
    {
        root = UIKit.CreateCanvas(transform, "Menu Canvas");
        uiGroup = root.gameObject.AddComponent<CanvasGroup>();

        // left glass gradient so type sits on something (900 px), and a bottom shade for the garage tiles
        vignette = UIShapes.Img(root, "Left Vignette", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1000f, 0f), PaletteUI.A(PaletteUI.Glass, 0.85f), UIShapes.Gradient(false));
        vignette.rectTransform.anchorMin = new Vector2(0f, 0f); vignette.rectTransform.anchorMax = new Vector2(0f, 1f); vignette.rectTransform.sizeDelta = new Vector2(1000f, 0f);
        bottomShade = UIShapes.Img(root, "Bottom Shade", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 520f), PaletteUI.A(PaletteUI.Glass, 0.8f), UIShapes.Gradient(true));
        bottomShade.rectTransform.anchorMin = new Vector2(0f, 0f); bottomShade.rectTransform.anchorMax = new Vector2(1f, 0f); bottomShade.rectTransform.sizeDelta = new Vector2(0f, 520f);

        BuildTitle(Group("Title"));
        BuildMain(Group("Main"));
        BuildQuickRace(Group("QuickRace"));
        BuildGarage(Group("Garage"));
        BuildSettings(Group("Settings"));
        BuildCredits(Group("Credits"));

        badges = TopBadges.Create(root);
        hints = KeyHintBar.Create(root);
        BuildSplash();
    }

    Transform Group(string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(root, false);
        UIShapes.Stretch(rt);
        screens[(Screen)System.Enum.Parse(typeof(Screen), name)] = go;
        return rt;
    }

    static TMP_Text Text(Transform parent, string text, UITheme.Role role, Vector2 anchor, Vector2 pos, Vector2 size, TextAlignmentOptions align, Color? color = null)
    {
        var rt = UIShapes.RT(parent, "T " + (text.Length > 12 ? text.Substring(0, 12) : text), anchor, pos, size);
        return UIShapes.Text(rt, text, role, align, color);
    }

    // Screen title: Display/H2 type with the 3 px flag stripe under it (top-left, 64 px gutter).
    static void Header(Transform parent, string text, out TMP_Text t, float size = UITheme.Display)
    {
        t = Text(parent, text, UITheme.Role.Display, new Vector2(0f, 1f), new Vector2(UITheme.Gutter, -28f), new Vector2(900f, size * 1.1f), TextAlignmentOptions.TopLeft);
        t.fontSize = size;
        UIShapes.Img(parent, "Header Rail", new Vector2(0f, 1f), new Vector2(UITheme.Gutter + 4f, -36f - size * 1.05f), new Vector2(120f, 4f), PaletteUI.Amber);
        UIShapes.FlagStripe(parent, new Vector2(0f, 1f), new Vector2(UITheme.Gutter + 4f, -44f - size * 1.05f), 120f);
    }

    // ---- boot splash (plan §4.1): wordmark wipes in behind a slanted mask, amber rail + flag stripe, StingLogo ----
    void BuildSplash()
    {
        var c = UIShapes.RT(root, "Splash", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero); UIShapes.Stretch(c);
        splash = c.gameObject.AddComponent<CanvasGroup>();
        var bg = UIShapes.Img(c, "Black", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, PaletteUI.Scrim); UIShapes.Stretch(bg.rectTransform);
        bg.raycastTarget = true;
        splashMask = UIShapes.RT(c, "Mask", new Vector2(0.5f, 0.5f), new Vector2(-560f, 60f), new Vector2(0f, 220f));
        splashMask.pivot = new Vector2(0f, 0.5f); splashMask.anchoredPosition = new Vector2(-560f, 60f);
        splashMask.gameObject.AddComponent<RectMask2D>();
        var word = Text(splashMask, "SUNSCAR RUN", UITheme.Role.Hero, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1120f, 220f), TextAlignmentOptions.Center);
        word.rectTransform.pivot = new Vector2(0f, 0.5f);
        splashRail = UIShapes.Img(c, "Rail", new Vector2(0.5f, 0.5f), new Vector2(-560f, -60f), new Vector2(0f, 4f), PaletteUI.Amber).rectTransform;
        splashRail.pivot = new Vector2(0f, 0.5f); splashRail.anchoredPosition = new Vector2(-560f, -60f);
        var flag = UIShapes.FlagStripe(c, new Vector2(0.5f, 0.5f), new Vector2(0f, -72f), 1120f);
        splashFlag = flag.gameObject.AddComponent<CanvasGroup>(); splashFlag.alpha = 0f;
        var legal = Text(c, "Fan prototype. Car models © their authors (CC BY 4.0). Brand names belong to their owners.", UITheme.Role.Body,
                         new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(1400f, 40f), TextAlignmentOptions.Center, PaletteUI.TextDim);
        legal.fontSize = 22f;
        splashLegal = legal.gameObject.AddComponent<CanvasGroup>(); splashLegal.alpha = 0f;
    }

    void StartSplash() { splashT = Time.unscaledTime; splash.gameObject.SetActive(true); splash.alpha = 1f; }

    /// <summary>Settings: open tab t (0 AUDIO … 4 CREDITS).</summary>
    public void SetSettingsTab(int t) => SetTab(t);

    /// <summary>Replays the boot splash (captures).</summary>
    public void ReplaySplash() => StartSplash();

    void EndSplash()
    {
        if (splashT < 0f) return;
        splashT = -1f;
        UITween.Alpha(splash, 0f, 0.3f, Ease.OutCubic, () => splash.gameObject.SetActive(false));
        UISfx.Play(UISfx.Cue.Whoosh);
    }

    void AnimateSplash()
    {
        if (splashT < 0f) return;
        float t = Time.unscaledTime - splashT;
        if (t >= 0.25f && t - Time.unscaledDeltaTime < 0.25f) UISfx.Play(UISfx.Cue.StingLogo);
        float w = Ease.OutCubic(Mathf.Clamp01((t - 0.25f) / 0.3f));
        splashMask.sizeDelta = new Vector2(1120f * w, 220f);
        splashRail.sizeDelta = new Vector2(1120f * Ease.OutCubic(Mathf.Clamp01((t - 0.3f) / 0.25f)), 4f);
        splashFlag.alpha = Mathf.Clamp01((t - 0.55f) / 0.3f);
        splashLegal.alpha = Mathf.Clamp01((t - 0.9f) / 0.3f);
        splashMask.localScale = Vector3.one * (1f + 0.03f * Mathf.Clamp01((t - 0.9f) / 1f));
        if (t > 2.6f) EndSplash();
    }

    // ---- Title (plan §4.2) ----
    void BuildTitle(Transform g)
    {
        var logo = Text(g, "SUNSCAR\nRUN", UITheme.Role.Hero, new Vector2(0f, 0f), new Vector2(116f, 420f), new Vector2(1000f, 330f), TextAlignmentOptions.BottomLeft);
        logo.lineSpacing = -28f;
        UIShapes.Img(g, "Logo Rail", new Vector2(0f, 0f), new Vector2(124f, 404f), new Vector2(240f, 6f), PaletteUI.Amber);
        UIShapes.FlagStripe(g, new Vector2(0f, 0f), new Vector2(124f, 394f), 240f);
        Text(g, "STREET RACING ACROSS AFRICA", UITheme.Role.Caption, new Vector2(0f, 0f), new Vector2(124f, 344f), new Vector2(800f, 30f), TextAlignmentOptions.TopLeft, PaletteUI.TextDim)
            .fontSize = 24f;
        pressRow = UIShapes.RT(g, "Press", new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(420f, 56f));
        var plate = UIShapes.Glass(pressRow, "Press Plate", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 56f), 0.72f, UITheme.SkewDeg);
        Hover(plate, 0);
        pressText = Text(pressRow, "PRESS  ENTER", UITheme.Role.H3, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 50f), TextAlignmentOptions.Center);
        pressGlyph = UIShapes.Img(pressRow, "Glyph", new Vector2(0.5f, 0.5f), new Vector2(44f, 0f), new Vector2(44f, 44f), PaletteUI.Text);
        pressGlyph.preserveAspect = true;
        var foot = Text(g, "NYIKA CHUI GT3 — MODEL BY MATTDOESBLENDER (CC BY 4.0, MODIFIED) · ALL CREDITS IN SETTINGS › CREDITS · v0.4", UITheme.Role.Micro,
                        new Vector2(0f, 0f), new Vector2(UITheme.Gutter, 28f), new Vector2(1400f, 24f), TextAlignmentOptions.BottomLeft, PaletteUI.TextMute);
        foot.fontSize = 15f;
    }

    // ---- Main (plan §4.3) ----
    void BuildMain(Transform g)
    {
        Text(g, "SUNSCAR RUN", UITheme.Role.H2, new Vector2(0f, 1f), new Vector2(UITheme.Gutter, -36f), new Vector2(500f, 50f), TextAlignmentOptions.TopLeft);
        UIShapes.FlagStripe(g, new Vector2(0f, 1f), new Vector2(UITheme.Gutter + 2f, -92f), 160f);
        Text(g, "PLAY", UITheme.Role.Caption, new Vector2(0f, 0f), new Vector2(UITheme.Gutter, 372f), new Vector2(300f, 26f), TextAlignmentOptions.BottomLeft, PaletteUI.TextDim);
        string[] labels = { "RACE", "TIME TRIAL", "GARAGE", "CAREER", "SETTINGS" };
        string[] icons = { "flag-3", "stopwatch", "tool", "trophy", "settings" };
        float x = UITheme.Gutter;
        for (int i = 0; i < labels.Length; i++)
        {
            float w = i == 0 ? 520f : 290f;
            var tile = UITile.Create(g, i, labels[i], Icon(icons[i]), new Vector2(0f, 0f), new Vector2(x, 140f), new Vector2(w, 220f), i == 3, i == 3 ? "COMING SOON" : "");
            if (i == 0)
            {   // hero tile: bigger label, lifted to make room for the sub-line
                tile.label.fontSize = 48f;
                ((RectTransform)tile.label.transform.parent).anchoredPosition = new Vector2(0f, 46f);
                ((RectTransform)tile.label.transform.parent).sizeDelta = new Vector2(500f, 56f);
                tile.icon.rectTransform.anchoredPosition = new Vector2(0f, 40f);
            }
            tile.Hovered += t => { if (!Transitioning && Current == Screen.Main && Selection != t.index) { Selection = t.index; PoseCamera(); Refresh(); } };
            tile.Clicked += t => { if (Transitioning || Current != Screen.Main) return; Selection = t.index; Submit(); };
            mainTiles.Add(tile);
            x += w + UITheme.Gap;
        }
        // RACE sub-line (last track / laps from PlayerPrefs)
        var sub = Text(mainTiles[0].transform, "", UITheme.Role.Caption, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(500f, 24f), TextAlignmentOptions.Center, PaletteUI.TextDim);
        sub.fontSize = 18f; sub.characterSpacing = 6f;
        mainTiles[0].caption = sub;
        // QUIT: small text button bottom-right
        var qrt = UIShapes.RT(g, "Quit", new Vector2(1f, 0f), new Vector2(-UITheme.Gutter, 48f), new Vector2(150f, 44f));
        quitBg = UIShapes.Img(qrt, "Quit Plate", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 44f), PaletteUI.A(PaletteUI.Glass, 0.72f), UIShapes.Rounded(), true);
        Hover(quitBg, 5);
        UIShapes.Img(qrt, "Quit Icon", new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(24f, 24f), PaletteUI.Text, Icon("logout"));
        quitText = Text(qrt, "QUIT", UITheme.Role.Caption, new Vector2(0f, 0.5f), new Vector2(48f, 0f), new Vector2(90f, 30f), TextAlignmentOptions.Left);
    }

    // ---- Quick Race (plan §4.5) ----
    void BuildQuickRace(Transform g)
    {
        Header(g, "RACE", out qrTitle, 80f);
        for (int i = 0; i < TrackInfos.Length; i++)
        {
            int idx = i;
            var info = TrackInfos[i];
            var card = UIShapes.Glass(g, "Track Card " + i, new Vector2(0f, 1f), new Vector2(UITheme.Gutter + i * 420f, -190f), new Vector2(400f, 300f), 0.82f);
            Hover(card, 0, () => { if (TrackIndex != idx) { TrackIndex = idx; UISfx.Play(UISfx.Cue.TileSlide); SaveChoices(); } });
            cardRt.Add(card.rectTransform);
            var shotRt = UIShapes.RT(card.transform, "Shot", new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(392f, 220f));
            shotRt.gameObject.AddComponent<RectMask2D>();
            var shot = UIShapes.RT(shotRt, "Img", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(392f, 220f)).gameObject.AddComponent<RawImage>();
            shot.texture = Resources.Load<Texture2D>("UI/TrackShots/" + info.id); shot.raycastTarget = false;
            var mapBack = UIShapes.Img(card.transform, "Map Back", new Vector2(1f, 1f), new Vector2(-10f, -126f), new Vector2(96f, 96f), PaletteUI.A(PaletteUI.Glass, 0.7f), UIKit.Circle());
            var map = UIShapes.RT(mapBack.transform, "Map", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(86f, 86f)).gameObject.AddComponent<RawImage>();
            map.texture = Resources.Load<Texture2D>("UI/TrackMaps/" + info.id); map.raycastTarget = false;
            Text(card.transform, info.name, UITheme.Role.H3, new Vector2(0f, 0f), new Vector2(16f, 34f), new Vector2(370f, 36f), TextAlignmentOptions.BottomLeft).fontSize = 28f;
            Text(card.transform, info.place, UITheme.Role.Micro, new Vector2(0f, 0f), new Vector2(17f, 12f), new Vector2(370f, 22f), TextAlignmentOptions.BottomLeft, PaletteUI.TextDim);
            var rail = UIShapes.Img(card.transform, "Rail", new Vector2(0f, 0.5f), new Vector2(-10f, 0f), new Vector2(5f, 300f), PaletteUI.Amber);
            cardRail.Add(rail);
            var frame = UIShapes.Img(card.transform, "Frame", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(406f, 306f), PaletteUI.Text, UIShapes.Rounded(), true);
            frame.fillCenter = false;
            cardFrame.Add(frame);
        }
        modeRow = ValueRow(g, "MODE", 1, -530f, out modeValue, out modeLine);
        diffRow = ValueRow(g, "DIFFICULTY", 2, -606f, out diffValue, out diffLine);
        lapsRow = ValueRow(g, "LAPS", 3, -682f, out lapsValue, out lapsLine);
        // START: amber button, white when selected
        var srt = UIShapes.RT(g, "Start", new Vector2(0f, 1f), new Vector2(UITheme.Gutter + 500f, -770f), new Vector2(360f, 88f));
        startBg = UIShapes.Img(srt, "Start Plate", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360f, 88f), PaletteUI.Amber, UIShapes.Rounded(), true);
        Hover(startBg, 4);
        startText = Text(srt, "START  ›", UITheme.Role.Display, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(340f, 88f), TextAlignmentOptions.Center, PaletteUI.TextOnLight);
        startText.fontSize = 60f;
        // info panel (right)
        var infoPlate = UIShapes.Glass(g, "Track Info", new Vector2(1f, 1f), new Vector2(-UITheme.Gutter, -520f), new Vector2(560f, 460f), 0.8f, 0f, true);
        infoName = Text(infoPlate.transform, "", UITheme.Role.H2, new Vector2(0f, 1f), new Vector2(24f, -18f), new Vector2(520f, 50f), TextAlignmentOptions.TopLeft);
        infoName.fontSize = 38f;
        infoStats = Text(infoPlate.transform, "", UITheme.Role.Caption, new Vector2(0f, 1f), new Vector2(26f, -70f), new Vector2(510f, 26f), TextAlignmentOptions.TopLeft, PaletteUI.TextDim);
        infoStats.enableAutoSizing = true; infoStats.fontSizeMin = 13f; infoStats.fontSizeMax = UITheme.Caption; infoStats.characterSpacing = 6f;
        infoRecord = Text(infoPlate.transform, "", UITheme.Role.H3, new Vector2(0f, 1f), new Vector2(26f, -104f), new Vector2(520f, 36f), TextAlignmentOptions.TopLeft, PaletteUI.Amber);
        infoRecord.fontSize = 28f;
        infoMap = UIShapes.RT(infoPlate.transform, "Map", new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(300f, 300f)).gameObject.AddComponent<RawImage>();
        infoMap.raycastTarget = false;
    }

    Row ValueRow(Transform parent, string label, int row, float y, out TMP_Text value, out TMP_Text line)
    {
        var r = MakeRow(parent, new Vector2(0f, 1f), new Vector2(UITheme.Gutter, y), new Vector2(860f, 64f), label, row);
        value = r.value; line = r.line;
        return r;
    }

    Row MakeRow(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string label, int row)
    {
        var r = new Row();
        r.bg = UIShapes.Glass(parent, "Row " + label, anchor, pos, size, 0.78f);
        r.rt = r.bg.rectTransform;
        Hover(r.bg, row);
        r.rail = UIShapes.Img(r.bg.transform, "Rail", new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(6f, size.y), PaletteUI.Amber);
        r.label = Text(r.bg.transform, label, UITheme.Role.Caption, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(220f, 30f), TextAlignmentOptions.Left, PaletteUI.TextDim);
        r.value = Text(r.bg.transform, "", UITheme.Role.H3, new Vector2(0f, 0.5f), new Vector2(240f, 0f), new Vector2(300f, 40f), TextAlignmentOptions.Left);
        r.line = Text(r.bg.transform, "", UITheme.Role.Body, new Vector2(0f, 0.5f), new Vector2(540f, 0f), new Vector2(size.x - 556f, 34f), TextAlignmentOptions.Left, PaletteUI.TextDim);
        r.line.fontSize = 22f;
        return r;
    }

    // ---- Garage (plan §5.4) ----
    void BuildGarage(Transform g)
    {
        Header(g, "GARAGE", out _, 56f);
        // car switcher (top-left 640x96): class chip, name, n / 8, caret buttons
        switcherBg = UIShapes.Glass(g, "Car Switcher", new Vector2(0f, 1f), new Vector2(UITheme.Gutter, -132f), new Vector2(640f, 104f), 0.8f);
        Hover(switcherBg, 1);
        switcherRail = UIShapes.Img(switcherBg.transform, "Rail", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 104f), PaletteUI.Amber);
        var chip = UIShapes.Img(switcherBg.transform, "Class", new Vector2(0f, 1f), new Vector2(64f, -14f), new Vector2(44f, 44f), PaletteUI.Text, UIShapes.Rounded(), true);
        switcherClass = Text(chip.transform, "A", UITheme.Role.H2, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f), TextAlignmentOptions.Center, PaletteUI.TextOnLight);
        switcherClass.fontSize = 34f;
        switcherName = Text(switcherBg.transform, "", UITheme.Role.H2, new Vector2(0f, 1f), new Vector2(122f, -12f), new Vector2(420f, 50f), TextAlignmentOptions.TopLeft);
        switcherName.fontSize = 38f; switcherName.enableAutoSizing = true; switcherName.fontSizeMin = 24f; switcherName.fontSizeMax = 38f;
        switcherStats = Text(switcherBg.transform, "", UITheme.Role.Caption, new Vector2(0f, 0f), new Vector2(124f, 12f), new Vector2(440f, 26f), TextAlignmentOptions.BottomLeft, PaletteUI.TextDim);
        switcherCount = Text(switcherBg.transform, "", UITheme.Role.Caption, new Vector2(1f, 0f), new Vector2(-62f, 12f), new Vector2(90f, 26f), TextAlignmentOptions.BottomRight, PaletteUI.TextDim);
        var left = UIShapes.Img(switcherBg.transform, "Prev", new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(32f, 32f), PaletteUI.Text, Icon("caret-left-filled"));
        Hover(left, 1, () => SelectCar(CarIndex - 1));
        var right = UIShapes.Img(switcherBg.transform, "Next", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(32f, 32f), PaletteUI.Text, Icon("caret-right-filled"));
        Hover(right, 1, () => SelectCar(CarIndex + 1));

        // CUSTOMIZE tiles (tabs)
        Text(g, "CUSTOMIZE", UITheme.Role.H3, new Vector2(0f, 0f), new Vector2(UITheme.Gutter, 312f), new Vector2(400f, 40f), TextAlignmentOptions.BottomLeft);
        string[] labels = { "CAR SELECT", "PAINT", "LIVERY", "WHEELS", "PERFORMANCE", "EXHAUST SOUND" };
        string[] icons = { "car", "palette", "layers-subtract", "wheel", "gauge", "engine" };
        for (int i = 0; i < labels.Length; i++)
        {
            bool locked = i == 2 || i == 3;
            var tile = UITile.Create(g, i, labels[i], Icon(icons[i]), new Vector2(0f, 0f), new Vector2(UITheme.Gutter + i * (250f + UITheme.Gap), 140f),
                                     new Vector2(250f, 160f), locked, locked ? "COMING SOON" : "");
            tile.Clicked += t =>
            {
                if (Transitioning || Current != Screen.Garage) return;
                if (t.Locked) { t.Press(); SetCategory((Category)t.index); return; }
                SetCategory((Category)t.index); Selection = 0; Refresh();
            };
            garageTiles.Add(tile);
        }

        // category panel (right, 520x360 at (-64, 360) from BR)
        var panel = UIShapes.Glass(g, "Category Panel", new Vector2(1f, 0f), new Vector2(-UITheme.Gutter, 360f), new Vector2(520f, 380f), 0.82f, 0f, true);
        panelRt = panel.rectTransform;
        Hover(panel, 0);
        GameObject P(Category c, string title)
        {
            var p = UIShapes.RT(panel.transform, "Panel " + c, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero); UIShapes.Stretch(p);
            Text(p, title, UITheme.Role.H2, new Vector2(0f, 1f), new Vector2(28f, -18f), new Vector2(460f, 50f), TextAlignmentOptions.TopLeft).fontSize = 40f;
            panels[c] = p.gameObject;
            return p.gameObject;
        }
        // PAINT: 8 discs on a rail, name, price/status
        var paint = P(Category.Paint, "PAINT").transform;
        for (int i = 0; i < 8; i++)
        {
            int idx = i;
            var holder = UIShapes.RT(paint, "Swatch " + i, new Vector2(0f, 1f), new Vector2(28f + i * 58f + 4f, -96f), new Vector2(56f, 56f));
            swatchRt[i] = holder;
            swatchRing[i] = UIShapes.Img(holder, "Ring", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f), PaletteUI.Text, UIShapes.Ring(true));
            swatchDot[i] = UIShapes.Img(holder, "Dot", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(42f, 42f), Swatches[i].color, UIKit.Circle());
            if (Swatches[i].price > 0) UIShapes.Img(holder, "Lock", new Vector2(1f, 0f), new Vector2(4f, -4f), new Vector2(18f, 18f), PaletteUI.Text, Icon("lock")).name = "Lock";
            Hover(swatchDot[i], 0, () =>
            {
                if (GarageCategory != Category.Paint) SetCategory(Category.Paint);
                if (PaintCursor == idx) SelectPaint(idx); else { PaintCursor = idx; ApplyPaint(idx); UISfx.Play(UISfx.Cue.TileSlide); }
            });
        }
        paintName = Text(paint, "", UITheme.Role.H3, new Vector2(0f, 1f), new Vector2(28f, -176f), new Vector2(460f, 40f), TextAlignmentOptions.TopLeft);
        paintStatus = Text(paint, "", UITheme.Role.Caption, new Vector2(0f, 1f), new Vector2(29f, -222f), new Vector2(460f, 28f), TextAlignmentOptions.TopLeft, PaletteUI.Amber);
        Text(paint, "←→ CHOOSE  ·  ENTER EQUIP / BUY", UITheme.Role.Micro, new Vector2(0f, 0f), new Vector2(29f, 22f), new Vector2(460f, 22f), TextAlignmentOptions.BottomLeft, PaletteUI.TextDim);
        // CAR SELECT: roster list
        var cars = P(Category.CarSelect, "CAR SELECT").transform;
        carListText = Text(cars, "", UITheme.Role.Caption, new Vector2(0f, 1f), new Vector2(29f, -78f), new Vector2(460f, 280f), TextAlignmentOptions.TopLeft, PaletteUI.TextDim);
        carListText.fontSize = 22f; carListText.lineSpacing = 10f; carListText.textWrappingMode = TextWrappingModes.NoWrap;
        // LIVERY / WHEELS: locked stubs
        foreach (var c in new[] { Category.Livery, Category.Wheels })
        {
            var p = P(c, c == Category.Livery ? "LIVERY" : "WHEELS").transform;
            UIShapes.Img(p, "Lock", new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(72f, 72f), PaletteUI.TextMute, Icon("lock"));
            Text(p, "COMING SOON", UITheme.Role.H3, new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(460f, 40f), TextAlignmentOptions.Center, PaletteUI.TextDim);
        }
        // PERFORMANCE: stat bars (spec sheet) + physics note
        var perf = P(Category.Performance, "PERFORMANCE").transform;
        string[] stat = { "POWER", "WEIGHT", "TOP SPEED", "0–100 KM/H" };
        perfBars = new StatBar[stat.Length];
        for (int i = 0; i < stat.Length; i++) perfBars[i] = StatBar.Create(perf, new Vector2(28f, -80f - i * 58f), stat[i], 464f);
        perfNote = Text(perf, "SPEC SHEET · IN-GAME HANDLING: CHUI GT3 BASELINE", UITheme.Role.Micro, new Vector2(0f, 0f), new Vector2(29f, 16f), new Vector2(460f, 22f), TextAlignmentOptions.BottomLeft, PaletteUI.TextMute);
        // EXHAUST SOUND: hold W to rev, live tach ring
        var ex = P(Category.Exhaust, "EXHAUST SOUND").transform;
        var ringBack = UIShapes.Img(ex, "Rev Track", new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(200f, 200f), PaletteUI.A(PaletteUI.Text, 0.12f), UIShapes.Ring(false));
        ringBack.type = Image.Type.Filled; ringBack.fillMethod = Image.FillMethod.Radial360; ringBack.fillOrigin = (int)Image.Origin360.Bottom; ringBack.fillAmount = 0.75f;
        ringBack.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
        revRing = UIShapes.Img(ex, "Rev", new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(200f, 200f), PaletteUI.Text, UIShapes.Ring(false));
        revRing.type = Image.Type.Filled; revRing.fillMethod = Image.FillMethod.Radial360; revRing.fillOrigin = (int)Image.Origin360.Bottom; revRing.fillAmount = 0f;
        revRing.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
        revHint = Text(ex, "HOLD  W  TO REV", UITheme.Role.H3, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(180f, 40f), TextAlignmentOptions.Center);
        revHint.fontSize = 26f;
        // PERFORMANCE / EXHAUST also host a car silhouette? no — the car is the 3D model
    }

    // ---- Settings (plan §4.12) ----
    void BuildSettings(Transform g)
    {
        Header(g, "SETTINGS", out _, 80f);
        for (int i = 0; i < SettingTabs.Length; i++)
        {
            int idx = i;
            var bg = UIShapes.Img(g, "Tab " + SettingTabs[i], new Vector2(0f, 1f), new Vector2(UITheme.Gutter + i * 180f, -170f), new Vector2(170f, 48f),
                                  PaletteUI.A(PaletteUI.Glass, 0.78f), UIShapes.Rounded(), true);
            Hover(bg, 0, () => SetTab(idx));
            tabBgs.Add(bg);
            tabTexts.Add(Text(bg.transform, SettingTabs[i], UITheme.Role.H3, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170f, 48f), TextAlignmentOptions.Center));
            tabTexts[i].fontSize = 26f;
        }
        // rows (all tabs, shown per tab)
        void Slider(int tab, string label, string desc, System.Func<int> get, System.Action<int> set)
            => settingRows.Add(new SRow { tab = tab, label = label, desc = desc, slider = get, change = d => set(get() + d), value = () => "" });
        void Choice(int tab, string label, string desc, System.Func<string> value, System.Action<int> change, bool locked = false, System.Action submit = null)
            => settingRows.Add(new SRow { tab = tab, label = label, desc = desc, value = value, change = change, locked = locked, submit = submit });

        // AUDIO rows (UI_POLISH_PLAN §4.12 order): labels, descriptions and storage come from AudioSettingsStore (D3).
        for (int ai = 0; ai <= (int)AudioChannel.Interface; ai++)
        {
            var ch = (AudioChannel)ai;
            Slider(0, AudioSettingsStore.Label(ch), AudioSettingsStore.Description(ch), () => AudioSettingsStore.GetSteps(ch),
                   v => { AudioSettingsStore.SetSteps(ch, v); if (ch == AudioChannel.Interface) UISfx.Play(UISfx.Cue.Confirm); });
        }
        // Race radio (RaceRadio): on/off + its own level inside MUSIC, saved as sunscar.radio.on / sunscar.radio.volume.
        Choice(0, "RADIO", "In-race music from GO!. NEXT SONG (N / D-pad up) skips a song.", () => RadioSettings.On ? "ON" : "OFF", d => RadioSettings.On = !RadioSettings.On);
        Slider(0, "RADIO VOLUME", "Radio level inside MUSIC. The engine always sits on top.", () => RadioSettings.VolumeSteps, v => RadioSettings.VolumeSteps = v);
        Choice(1, "QUALITY", "Graphics preset. Lower it if the frame rate dips.", () => "‹  " + GameSettings.QualityNames[GameSettings.Quality] + "  ›",
               d => GameSettings.Quality = Mathf.Clamp(GameSettings.Quality + d, 0, GameSettings.QualityNames.Length - 1));
        Choice(1, "FULLSCREEN", "Fullscreen or windowed (desktop builds).", () => UnityEngine.Screen.fullScreen ? "ON" : "OFF", d => UnityEngine.Screen.fullScreen = !UnityEngine.Screen.fullScreen);
        Choice(1, "UNITS", "Speed in kilometres or miles per hour.", () => GameSettings.Mph ? "‹  MPH  ›" : "‹  KM/H  ›", d => GameSettings.Mph = !GameSettings.Mph);
        Choice(1, "CAMERA", "The camera a race starts in (C switches during a race).", () => "‹  " + CamNames[Mathf.Clamp(PlayerPrefs.GetInt(CameraController.PrefKey, 0), 0, 2)] + "  ›",
               d => { int c = (PlayerPrefs.GetInt(CameraController.PrefKey, 0) + d + CamNames.Length) % CamNames.Length; PlayerPrefs.SetInt(CameraController.PrefKey, c); PlayerPrefs.Save(); });
        Choice(1, "CAMERA SHAKE", "Shake on big hits and boost.", () => GameSettings.CameraShake ? "ON" : "OFF", d => GameSettings.CameraShake = !GameSettings.CameraShake);
        // ---- CONTROLS (tab 2, D6): one row per remappable action; SUBMIT rebinds the last-used family's slot ----
        foreach (var rr in SunscarInput.Rows)
        {
            var row = rr;
            Choice(2, row.label, row.desc + "  SUBMIT, then press the new key or button (Esc / Start cancels).",
                   () => SunscarInput.Rebinding && rebindLabel == row.label ? "PRESS A KEY…" : SunscarInput.RowText(row), null, false,
                   () =>
                   {
                       rebindLabel = row.label;
                       if (SunscarInput.StartRebind(row, SunscarInput.SlotFor(UIInputMode.Current), ok => { rebindLabel = null; UISfx.Play(ok ? UISfx.Cue.Confirm : UISfx.Cue.Back); SettingsHints(); Refresh(); }))
                           hints.SetHints((KeyHintBar.Act.Back, "CANCEL"));
                       Refresh();
                   });
        }
        Slider(2, "STEER DEADZONE", "Pad stick: how far it moves before the car steers.", () => ControlSettings.DeadzoneStep, v => ControlSettings.DeadzoneStep = v);
        Slider(2, "STEER CURVE", "Pad stick: left is linear, right is gentler near the centre.", () => ControlSettings.CurveStep, v => ControlSettings.CurveStep = v);
        Slider(2, "KEYBOARD STEER SPEED", "How fast keys turn the wheel and let it return.", () => ControlSettings.KeyboardSteerStep, v => ControlSettings.KeyboardSteerStep = v);
        Slider(2, "RUMBLE", "Controller vibration on kerbs, ABS, slides and impacts.", () => ControlSettings.RumbleStep, v => ControlSettings.RumbleStep = v);
        Choice(2, "BOOST MODE", "Hold the button, or tap to switch boost on and off.", () => ControlSettings.NitroToggle ? "‹  TOGGLE  ›" : "‹  HOLD  ›", d => ControlSettings.NitroToggle = !ControlSettings.NitroToggle);
        Choice(2, "HANDBRAKE MODE", "Hold the button, or tap to lock and tap again to release.", () => ControlSettings.HandbrakeToggle ? "‹  TOGGLE  ›" : "‹  HOLD  ›", d => ControlSettings.HandbrakeToggle = !ControlSettings.HandbrakeToggle);
        if (SunscarInput.WheelConnected)
        {
            foreach (var rr in SunscarInput.Rows) if (rr.wheel)
            {
                var row = rr;
                Choice(2, "WHEEL: " + row.label, "Press SUBMIT, then move the wheel / pedal / paddle.", () => SunscarInput.Rebinding && rebindLabel == row.label ? "MOVE IT…" : SunscarInput.BindingText(row, SunscarInput.Slot.Wheel), null, false,
                       () => { rebindLabel = row.label; SunscarInput.StartRebind(row, SunscarInput.Slot.Wheel, ok => { rebindLabel = null; Refresh(); }); Refresh(); });
            }
            Choice(2, "THROTTLE PEDAL RANGE", "Flip this if the car accelerates with the pedal up.", () => "‹  " + SunscarInput.GetPedalRange(SunscarInput.Throttle).ToString().ToUpperInvariant() + "  ›",
                   d => SunscarInput.SetPedalRange(SunscarInput.Throttle, (SunscarInput.PedalRange)(((int)SunscarInput.GetPedalRange(SunscarInput.Throttle) + d + 3) % 3)));
            Choice(2, "BRAKE PEDAL RANGE", "Flip this if the car brakes with the pedal up.", () => "‹  " + SunscarInput.GetPedalRange(SunscarInput.Brake).ToString().ToUpperInvariant() + "  ›",
                   d => SunscarInput.SetPedalRange(SunscarInput.Brake, (SunscarInput.PedalRange)(((int)SunscarInput.GetPedalRange(SunscarInput.Brake) + d + 3) % 3)));
        }
        Choice(2, "RESET CONTROLS", "Default keys, buttons and control settings.", () => "›", null, false, () => { SunscarInput.ResetBindings(); ControlSettings.ResetDefaults(); Refresh(); });

        // ---- ASSISTS (tab 3, D6) ----
        Choice(3, "PRESET", "Beginner: every aid and the full racing line. Standard: ABS, TCS, stability. Pro: none.", () => "‹  " + AssistSettings.PresetNames[(int)AssistSettings.Preset] + "  ›", d => AssistSettings.StepPreset(d));
        Choice(3, "ABS", "Anti-lock brakes: keep steering under heavy braking.", () => AssistSettings.Abs ? "ON" : "OFF", d => AssistSettings.Abs = !AssistSettings.Abs);
        Choice(3, "TRACTION CONTROL", "Cuts wheelspin on throttle.", () => AssistSettings.Tcs ? "ON" : "OFF", d => AssistSettings.Tcs = !AssistSettings.Tcs);
        Choice(3, "STABILITY", "Counter-steer and yaw damping that catch a slide.", () => "‹  " + AssistSettings.LevelNames[AssistSettings.Stability] + "  ›", d => AssistSettings.Stability = (AssistSettings.Stability + d + 3) % 3);
        Choice(3, "STEERING ASSIST", "Nudges the car away from the edge of the road.", () => "‹  " + AssistSettings.LevelNames[AssistSettings.SteeringAssist] + "  ›", d => AssistSettings.SteeringAssist = (AssistSettings.SteeringAssist + d + 3) % 3);
        Choice(3, "BRAKING ASSIST", "Brakes for you when you arrive at a corner too fast.", () => AssistSettings.BrakingAssist ? "ON" : "OFF", d => AssistSettings.BrakingAssist = !AssistSettings.BrakingAssist);
        Choice(3, "GEARBOX", "Automatic, or manual with Q / E (M toggles in a race).", () => AssistSettings.AutoGearbox ? "‹  AUTO  ›" : "‹  MANUAL  ›", d => AssistSettings.AutoGearbox = !AssistSettings.AutoGearbox);
        Choice(3, "RACING LINE", "Green: go. Yellow: lift. Red: brake.", () => "‹  " + AssistSettings.LineNames[(int)AssistSettings.Line] + "  ›", d => AssistSettings.Line = (LineMode)(((int)AssistSettings.Line + d + 3) % 3));
        Choice(3, "LINE COLOURS", "Colour-safe: blue, yellow, orange, and a wider red zone.", () => AssistSettings.LineColourSafe ? "‹  COLOUR-SAFE  ›" : "‹  STANDARD  ›", d => AssistSettings.LineColourSafe = !AssistSettings.LineColourSafe);
        Choice(4, "VIEW CREDITS", "Everyone whose work is in Sunscar Run.", () => "›", null, false, () => Show(Screen.Credits));

        int[] perTab = new int[SettingTabs.Length];
        foreach (var r in settingRows)
        {
            int idx = perTab[r.tab]++;
            r.row = MakeRow(g, new Vector2(0f, 1f), new Vector2(UITheme.Gutter, -250f - idx * 76f), new Vector2(860f, 64f), r.label, idx);
            r.row.locked = r.locked;
            ((RectTransform)r.row.label.transform.parent).sizeDelta = new Vector2(300f, 30f);
            ((RectTransform)r.row.value.transform.parent).anchoredPosition = new Vector2(330f, 0f);
            ((RectTransform)r.row.value.transform.parent).sizeDelta = new Vector2(500f, 40f);
            if (r.slider != null)
            {
                r.segs = new Image[10];
                for (int s = 0; s < 10; s++)
                {
                    int step = s + 1; var row = r;
                    r.segs[s] = UIShapes.Img(r.row.bg.transform, "Seg " + s, new Vector2(0f, 0.5f), new Vector2(330f + s * 34f, 0f), new Vector2(28f, 12f), PaletteUI.Text);
                    Hover(r.segs[s], idx, () => { row.change(step - row.slider()); UISfx.Play(UISfx.Cue.SliderTick); });
                }
            }
        }
        var desc = UIShapes.Glass(g, "Description", new Vector2(1f, 0f), new Vector2(-UITheme.Gutter, 110f), new Vector2(560f, 230f), 0.95f, 0f, true);   // B17 A126: bottom-right on the floor (top-right sat on the 3D wall logo, which read through the help text)
        settingsDescTitle = Text(desc.transform, "", UITheme.Role.H2, new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(500f, 50f), TextAlignmentOptions.TopLeft);
        settingsDescTitle.fontSize = 38f;
        settingsDesc = Text(desc.transform, "", UITheme.Role.Body, new Vector2(0f, 1f), new Vector2(29f, -84f), new Vector2(500f, 200f), TextAlignmentOptions.TopLeft, PaletteUI.TextDim);
        settingsDesc.textWrappingMode = TextWrappingModes.Normal;
    }

    List<SRow> TabRows()
    {
        tabRows.Clear();
        foreach (var r in settingRows) if (r.tab == settingsTab) tabRows.Add(r);
        return tabRows;
    }
    readonly List<SRow> tabRows = new List<SRow>();
    const int SettingsVisibleRows = 9;
    void SettingsHints() => hints.SetHints((KeyHintBar.Act.Select, "SELECT"), (KeyHintBar.Act.Back, "BACK"), (KeyHintBar.Act.TabLeft, "PREV TAB"), (KeyHintBar.Act.TabRight, "NEXT TAB"), (KeyHintBar.Act.NavigateH, "CHANGE"));
    string rebindLabel;   // the CONTROLS row whose rebind is listening (shows "PRESS A KEY…")

    void SetTab(int t, bool sound = true)
    {
        settingsTab = Mathf.Clamp(t, 0, SettingTabs.Length - 1);
        if (sound) UISfx.Play(UISfx.Cue.Tab);
        Selection = Mathf.Min(Selection, Mathf.Max(0, TabRows().Count - 1));
        if (sound) Selection = 0;
        foreach (var r in settingRows) r.row.bg.gameObject.SetActive(r.tab == settingsTab);
        Refresh();
    }

    // ---- Credits (plan §4.13) ----
    void BuildCredits(Transform g)
    {
        UIShapes.Glass(g, "Credits Plate", new Vector2(0f, 0.5f), new Vector2(UITheme.Gutter, 20f), new Vector2(1240f, 900f), 0.82f, 0f, true);
        var view = UIShapes.RT(g, "Viewport", new Vector2(0f, 0.5f), new Vector2(UITheme.Gutter + 48f, 20f), new Vector2(1160f, 860f));
        view.gameObject.AddComponent<RectMask2D>();
        creditsContent = UIShapes.RT(view, "Content", new Vector2(0f, 1f), Vector2.zero, new Vector2(1160f, 100f));
        var sb = new System.Text.StringBuilder();
        sb.Append("<size=150>SUNSCAR RUN</size>\n");
        sb.Append("<color=#B8BEC8><size=30>STREET RACING ACROSS AFRICA</size></color>\n\n\n");
        void Section(string title, string body)
        {
            sb.Append("<color=#F2C14E><size=34>").Append(title).Append("</size></color>\n");
            sb.Append("<color=#FFFFFF><size=24>").Append(body).Append("</size></color>\n\n");
        }
        Section("DESIGN & CODE", "Sunscar Run team · built with Unity 6 and Claude Code agents");
        Section("3D MODELS — CARS & SCENERY", ModelCredits.Replace("CREDITS — ", ""));
        Section("GARAGE", UiCredits.Split('\n')[0] + "\n" + UiCredits.Split('\n')[1]);
        Section("TYPE", UiCredits.Split('\n')[2]);
        Section("ICONS & PROMPTS", UiCredits.Split('\n')[3]);
        Section("SOUND", UiCredits.Split('\n')[4] + "\n" + UiCredits.Split('\n')[5] + "\nRace engines, tyres, crowds: procedural synthesis");
        Section("MUSIC", UiCredits.Split('\n')[6] + "\n" + RadioTracks.CreditsText);
        Section("FULL LIST", "docs/CREDITS.md · licences: CC BY 4.0, CC0 1.0, SIL OFL 1.1, MIT");
        var t = Text(creditsContent, sb.ToString(), UITheme.Role.H3, new Vector2(0f, 1f), Vector2.zero, new Vector2(1160f, 100f), TextAlignmentOptions.TopLeft);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.richText = true;
        var h = t.GetPreferredValues(sb.ToString(), 1160f, 0f).y;
        var trt = (RectTransform)t.transform.parent;
        trt.sizeDelta = new Vector2(1160f, h + 40f);
        creditsContent.sizeDelta = new Vector2(1160f, h + 40f);
    }

    // ================= refresh / animate =================
    void Refresh()
    {
        switch (Current)
        {
            case Screen.Main:
                for (int i = 0; i < mainTiles.Count; i++) mainTiles[i].SetSelected(i == Selection);
                {
                    var last = TrackInfos[TrackIndex];
                    mainTiles[0].caption.text = $"6 CARS  ·  LAST: {last.name}  ·  {LapChoices[LapIndex]} {(LapChoices[LapIndex] == 1 ? "LAP" : "LAPS")}";
                    mainTiles[0].caption.color = Selection == 0 ? PaletteUI.A(PaletteUI.TextOnLight, 0.7f) : PaletteUI.TextDim;
                }
                bool qs = Selection == 5;
                quitBg.color = qs ? PaletteUI.Text : PaletteUI.A(PaletteUI.Glass, 0.72f);
                quitText.color = qs ? PaletteUI.TextOnLight : PaletteUI.Text;
                quitBg.transform.parent.GetChild(1).GetComponent<Image>().color = qs ? PaletteUI.TextOnLight : PaletteUI.Text;
                break;
            case Screen.QuickRace: RefreshQuickRace(); break;
            case Screen.Garage: RefreshGarage(); break;
            case Screen.Settings: RefreshSettings(); break;
        }
    }

    void RefreshQuickRace()
    {
        for (int i = 0; i < TrackInfos.Length; i++)
        {
            bool chosen = i == TrackIndex, sel = chosen && Selection == 0;
            cardFrame[i].enabled = chosen;
            cardFrame[i].color = sel ? PaletteUI.Text : PaletteUI.A(PaletteUI.Text, 0.45f);
            cardRail[i].enabled = chosen;
            UITween.Scale(cardRt[i], sel ? 1.03f : chosen ? 1.01f : 1f, UITheme.TMed, sel ? (System.Func<float, float>)(k => Ease.OutBack(k)) : Ease.OutCubic);
        }
        var info = TrackInfos[TrackIndex];
        string km = info.km;
        if (km == "" && tracks != null)
            foreach (var tc in tracks) if (tc && tc.trackId == info.id && tc.lengthMetres > 0) km = $"{tc.lengthMetres / 1000f:0.00} KM";
        infoName.text = info.name;
        infoStats.text = string.Join("  ·  ", new[] { info.place, km, info.corners, info.character }.Where(s => s != ""));
        var rec = RaceRecords.Get(info.id, RaceRecords.ModeId(Mode), SelectedCar);
        string medal = Mode == RaceMode.TimeTrial && rec.medal > 0 ? $"  ·  {RaceRecords.MedalName(rec.medal)}" : "";
        infoRecord.text = rec.bestLap > 0 ? $"LAP RECORD  {RaceManager.FormatTime(rec.bestLap)}{medal}" : "NO RECORD YET";
        infoMap.texture = Resources.Load<Texture2D>("UI/TrackMaps/" + info.id);
        bool race = Mode == RaceMode.CircuitRace;
        diffRow.bg.gameObject.SetActive(race); lapsRow.bg.gameObject.SetActive(race);
        modeValue.text = race ? "‹  CIRCUIT RACE  ›" : "‹  TIME TRIAL  ›";
        modeLine.text = race ? "6 cars · standing start" : "Just you and the clock";
        diffValue.text = $"‹  {DiffNames[(int)Diff]}  ›";
        diffLine.text = DiffLines[(int)Diff];
        lapsValue.text = $"‹  {LapChoices[LapIndex]}  ›";
        lapsLine.text = LapChoices[LapIndex] == 1 ? "One-lap sprint" : $"{LapChoices[LapIndex]} laps";
        modeRow.Set(Selection == 1); diffRow.Set(Selection == 2); lapsRow.Set(Selection == 3);
        bool st = Selection == 4;
        startBg.color = st ? PaletteUI.Text : PaletteUI.Amber;
        UITween.Scale(startBg.transform.parent, st ? UITheme.SelectScale : 1f, UITheme.TMed, st ? (System.Func<float, float>)(k => Ease.OutBack(k)) : Ease.OutCubic);
        // START sits under the rows that are visible
        ((RectTransform)startBg.transform.parent).anchoredPosition = new Vector2(UITheme.Gutter + 500f, race ? -770f : -618f);
    }

    void RefreshGarage()
    {
        for (int i = 0; i < garageTiles.Count; i++) garageTiles[i].SetSelected(i == (int)GarageCategory);
        bool swSel = Selection == 1 || GarageCategory == Category.CarSelect;
        switcherRail.enabled = Selection == 1;
        switcherBg.color = Selection == 1 ? PaletteUI.A(PaletteUI.GlassRaised, 0.92f) : PaletteUI.A(PaletteUI.Glass, 0.8f);
        _ = swSel;
        var spec = Spec;
        switcherName.text = SelectedCarName.ToUpperInvariant();
        switcherClass.text = spec.cls;
        switcherStats.text = $"CLASS {spec.cls}  ·  {spec.hp:N0} HP  ·  {spec.kg:N0} KG";
        int n = carIds != null && carIds.Length > 0 ? carIds.Length : 1;
        switcherCount.text = $"{CarIndex + 1} / {n}";
        // paint
        for (int i = 0; i < 8; i++)
        {
            bool cursor = i == PaintCursor && Selection == 0, worn = i == PaintIndex, owned = Owned(i);
            swatchRing[i].enabled = cursor || worn;
            swatchRing[i].color = cursor ? PaletteUI.Text : PaletteUI.A(PaletteUI.Amber, 0.9f);
            UITween.Scale(swatchRt[i], cursor ? 1.15f : 1f, UITheme.TFast);
            var lockImg = swatchRt[i].Find("Lock");
            if (lockImg) lockImg.gameObject.SetActive(!owned);
        }
        var s = Swatches[PaintCursor];
        paintName.text = s.name;
        if (Owned(PaintCursor)) paintStatus.text = PaintCursor == PaintIndex ? "ON THE CAR" : "OWNED  ·  ENTER TO EQUIP";
        else paintStatus.text = RaceRecords.Credits >= s.price ? $"BUY  {s.price:N0} CR  ·  ENTER" : $"LOCKED  ·  {s.price:N0} CR";
        paintStatus.color = !Owned(PaintCursor) && RaceRecords.Credits < s.price ? PaletteUI.Negative : PaletteUI.Amber;
        // car list
        if (carListText && carNames != null)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < carNames.Length; i++)
            {
                bool cur = i == CarIndex;
                string cls = carIds != null && Specs.TryGetValue(carIds[i], out var cs) ? cs.cls : "-";
                sb.Append(cur ? "<color=#FFFFFF>›  " : "<color=#B8BEC8>    ").Append(cls).Append("   ").Append(carNames[i].ToUpperInvariant()).Append("</color>\n");
            }
            carListText.text = sb.ToString();
        }
        if (perfBars != null)
        {
            perfBars[0].Set(spec.hp / 1500f, 0f, $"{spec.hp:N0} HP");
            perfBars[1].Set(spec.kg / 2000f, 0f, $"{spec.kg:N0} KG");
            perfBars[2].Set(spec.top / 450f, 0f, $"{spec.top} KM/H");
            perfBars[3].Set(Mathf.Clamp01(1f - (spec.zeroTo100 - 2f) / 6f), 0f, $"{spec.zeroTo100:0.0} S");
        }
    }

    void RefreshSettings()
    {
        for (int i = 0; i < tabBgs.Count; i++)
        {
            bool on = i == settingsTab;
            tabBgs[i].color = on ? PaletteUI.Text : PaletteUI.A(PaletteUI.Glass, 0.78f);
            tabTexts[i].color = on ? PaletteUI.TextOnLight : PaletteUI.TextDim;
        }
        var rows = TabRows();
        int first = Mathf.Clamp(Selection - (SettingsVisibleRows - 1), 0, Mathf.Max(0, rows.Count - SettingsVisibleRows));
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]; bool sel = i == Selection;
            bool shown = i >= first && i < first + SettingsVisibleRows;   // D6: the CONTROLS tab scrolls (≈ 21 rows)
            r.row.bg.gameObject.SetActive(shown);
            var p = r.row.rt.anchoredPosition; p.y = -250f - (i - first) * 76f; r.row.rt.anchoredPosition = p;
            r.row.Set(sel);
            r.row.value.text = r.value != null ? r.value() : "";
            if (r.segs != null)
            {
                int v = r.slider();
                for (int s = 0; s < 10; s++)
                    r.segs[s].color = s < v ? (sel ? PaletteUI.TextOnLight : PaletteUI.Text) : (sel ? PaletteUI.A(PaletteUI.TextOnLight, 0.15f) : PaletteUI.A(PaletteUI.Text, 0.15f));
            }
            if (sel) { settingsDescTitle.text = r.label; settingsDesc.text = r.desc; }
        }
    }

    void Animate(float dt)
    {
        AnimateSplash();
        if (Current == Screen.Title)
        {
            float a = Mathf.Lerp(0.5f, 1f, 0.5f + 0.5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f / 1.6f));
            pressText.alpha = a; pressGlyph.color = PaletteUI.A(PaletteUI.Text, a);
            var fam = UIInputMode.Current;
            bool pad = fam == UIInputMode.Family.Xbox || fam == UIInputMode.Family.PlayStation;
            string file = fam == UIInputMode.Family.Xbox ? "xbox/xbox_button_a" : "playstation/playstation_button_cross";
            pressGlyph.enabled = pad;
            if (pad && (!pressGlyph.sprite || pressGlyph.sprite.name != file.Substring(file.IndexOf('/') + 1))) pressGlyph.sprite = Resources.Load<Sprite>("UI/Input/" + file);
            string want = pad ? "PRESS" : "PRESS  ENTER";
            if (pressText.text != want) { pressText.text = want; pressText.rectTransform.parent.GetComponent<RectTransform>().anchoredPosition = new Vector2(pad ? -24f : 0f, 0f); }
        }
        if (Current == Screen.Credits && creditsContent)
        {
            creditsScroll += 40f * dt;
            float max = creditsContent.sizeDelta.y + 200f;
            if (creditsScroll > max) creditsScroll = -860f;
            if (creditsScroll < -860f) creditsScroll = -860f;
            creditsContent.anchoredPosition = new Vector2(0f, creditsScroll);
        }
        if (Current == Screen.Garage && revRing && rev)
        {
            var fam = UIInputMode.Current;
            string revWant = fam == UIInputMode.Family.Xbox ? "HOLD  RT  TO REV" : fam == UIInputMode.Family.PlayStation ? "HOLD  R2  TO REV" : "HOLD  W  TO REV";
            if (revHint.text != revWant) revHint.text = revWant;
            revRing.fillAmount = rev.Rev01 * 0.75f;
            revRing.color = rev.Rev01 > 0.85f ? PaletteUI.Redline : PaletteUI.Text;
        }
    }
}
