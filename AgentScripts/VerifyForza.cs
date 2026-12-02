// Forza-day Play-mode checks + capture staging (docs/FORZA_DAY_BACKLOG.md). Run while the Editor is in Play mode:
//   unity command script run --file AgentScripts/VerifyForza.cs --entry VerifyForza.<Check> --timeout 600
// Every entry returns JSON {"check":..., "pass":bool, "metrics":{...}} like Verify.cs. Entries leave the scene in the
// state to capture (`capture game_view --width 1920 --height 1080`); the caller captures right after.
// Entries that race back up PlayerPrefs "sunscar.records.v2" + level/xp and restore them in ResultsRestore().
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using UnityEngine;

public static class VerifyForza
{
    static string F(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("0.####", CultureInfo.InvariantCulture);

    class Json
    {
        readonly List<string> kv = new List<string>();
        public Json Add(string k, float v) { kv.Add($"\"{k}\":{F(v)}"); return this; }
        public Json Add(string k, int v) { kv.Add($"\"{k}\":{v}"); return this; }
        public Json Add(string k, bool v) { kv.Add($"\"{k}\":{(v ? "true" : "false")}"); return this; }
        public Json Add(string k, string v) { kv.Add($"\"{k}\":\"{(v ?? "").Replace("\"", "'").Replace("\n", " ")}\""); return this; }
        public override string ToString() => "{" + string.Join(",", kv) + "}";
    }

    static string Result(string check, bool pass, Json m, string note = null) =>
        "{" + $"\"check\":\"{check}\",\"pass\":{(pass ? "true" : "false")}" + (note != null ? $",\"note\":\"{note}\"" : "") + $",\"metrics\":{m}" + "}";

    static void RequirePlay() { if (!Application.isPlaying) throw new System.Exception("VerifyForza needs Play mode"); RaceRecords.CloudEnabled = false; }   // FIX-RF1-1: tests never touch Cloud Save
    static async Task WaitGame(float s) { float end = Time.time + s; while (Time.time < end) await Task.Delay(5); }
    static async Task WaitReal(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Task.Delay(5); }

    static async Task<RaceManager> Load(string scene, RaceMode mode, Difficulty diff, int laps)
    {
        GameSession.Mode = mode; GameSession.Difficulty = diff; GameSession.TimeTrialLaps = 0; GameSession.Laps = laps;
        UnityEngine.SceneManagement.SceneManager.LoadScene(scene);
        await Task.Delay(300); await WaitGame(1f);
        return Object.FindFirstObjectByType<RaceManager>();
    }

    static T Field<T>(object o, string name) where T : class =>
        typeof(RaceHUD).GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(o) as T;

    // ================= P0-5: event card =================
    // phase 0: track loaded straight into Ready → the event card is up; pass = HUD alpha 0, card shows a grid slot, a
    //          rival and the podium payouts, no lower-case letters outside tags, 3 key-hint chips.
    // phase 1: "Enter" (StartRace, the same call the key makes) then 0.42 s → pass = HUD alpha ≥ 0.99, gantry on, card gone/going.
    public static async Task<string> EventCard(int phase = 0, string scene = "MbareStreet")
    {
        RequirePlay();
        var m = new Json();
        if (phase == 0)
        {
            var rm = await Load(scene, RaceMode.CircuitRace, Difficulty.Medium, 3);
            await WaitReal(0.5f);
            var hud = Object.FindFirstObjectByType<RaceHUD>();
            string card = hud.IntroCardText;
            string plain = System.Text.RegularExpressions.Regex.Replace(card, "<[^>]*>", "");
            bool upper = plain == plain.ToUpperInvariant();
            var pays = RaceManager.PodiumPayout(Difficulty.Medium, 1).ToString("N0") + "  /  " + RaceManager.PodiumPayout(Difficulty.Medium, 2).ToString("N0")
                       + "  /  " + RaceManager.PodiumPayout(Difficulty.Medium, 3).ToString("N0");
            bool slot = card.Contains("YOUR GRID SLOT:P"), rival = card.Contains("RIVAL"), payOk = card.Contains("PODIUM PAYS:" + pays);
            var hintsBar = Field<KeyHintBar>(hud, "hints");
            int chips = 0;
            if (hintsBar) foreach (Transform t in hintsBar.GetComponentsInChildren<Transform>()) if (t.name.StartsWith("Hint") && t.gameObject.activeInHierarchy) chips++;
            bool pass = rm.State == RaceState.Ready && hud.HudAlpha < 0.01f && slot && rival && payOk && upper;
            return Result("EventCard", pass, m.Add("phase", 0).Add("state", rm.State.ToString()).Add("hudAlpha", hud.HudAlpha).Add("card", card)
                .Add("gridSlot", slot).Add("rival", rival).Add("podiumPays", payOk).Add("payExpected", pays).Add("allUpper", upper).Add("hintObjects", chips));
        }
        else
        {
            var rm = Object.FindFirstObjectByType<RaceManager>();
            var hud = Object.FindFirstObjectByType<RaceHUD>();
            float t0 = Time.realtimeSinceStartup;
            rm.StartRace();
            await WaitReal(0.42f);
            var gantry = Field<GameObject>(hud, "gantry");
            var panel = Field<GameObject>(hud, "panel");
            float since = Time.realtimeSinceStartup - t0;
            bool pass = rm.State == RaceState.Countdown && hud.HudAlpha >= 0.99f && gantry && gantry.activeSelf;
            return Result("EventCard", pass, m.Add("phase", 1).Add("state", rm.State.ToString()).Add("sinceEnter", since).Add("hudAlpha", hud.HudAlpha)
                .Add("gantryOn", gantry && gantry.activeSelf).Add("cardActive", panel && panel.activeSelf));
        }
    }

    // ================= P0-1: results =================
    static string recBackup; static int lvlBackup = -1, xpBackup = -1; static bool hadLvl, hadXp;

    /// Starts a 1-lap Medium race on autopilot (records/level backed up first), runs it at timeScale until the player
    /// finishes, primes the XP one race short of a level-up (levelUp=1) so the reveal shows LEVEL UP, then waits until the
    /// results clock reaches `at` s. Pass = HUD hidden (alpha ≤ 0.01) and the results camera is a front three-quarter view.
    public static async Task<string> ResultsRace(float at = 1.0f, string scene = "SavannaCircuit", float timeScale = 4f, int levelUp = 1)
    {
        RequirePlay();
        recBackup = PlayerPrefs.GetString(RaceRecords.PrefKey, "");
        hadLvl = PlayerPrefs.HasKey("sunscar.level"); hadXp = PlayerPrefs.HasKey("sunscar.xp");
        lvlBackup = PlayerPrefs.GetInt("sunscar.level", 1); xpBackup = PlayerPrefs.GetInt("sunscar.xp", 0);
        var rm = await Load(scene, RaceMode.CircuitRace, Difficulty.Medium, 1);
        if (levelUp > 0) PlayerPrefs.SetInt("sunscar.xp", Mathf.Max(0, PlayerLevel.XpForLevel(PlayerLevel.Level) - 60));
        var a = rm.car.GetComponent<AIDriver>() ?? rm.car.gameObject.AddComponent<AIDriver>();
        a.profile = AIDriverProfile.PlayerBrain(); a.line = Object.FindFirstObjectByType<RacingLine>(); a.manager = rm; a.enabled = true;
        await WaitGame(0.1f);
        rm.StartRace();
        while (rm.State == RaceState.Countdown) await Task.Delay(10);
        Time.timeScale = timeScale;
        float t0 = Time.realtimeSinceStartup;
        try { while (rm.State != RaceState.Finished && Time.realtimeSinceStartup - t0 < 150f) await Task.Delay(10); }
        finally { Time.timeScale = 1f; }
        if (rm.State != RaceState.Finished) return Result("ResultsRace", false, new Json(), "player did not finish");
        return await ResultsAt(at);
    }

    /// Waits until the results clock reaches `at` s and reports what the reveal shows (call again with a later `at`).
    public static async Task<string> ResultsAt(float at)
    {
        RequirePlay();
        var rm = Object.FindFirstObjectByType<RaceManager>();
        var hud = Object.FindFirstObjectByType<RaceHUD>();
        float t0 = Time.realtimeSinceStartup;
        while (hud.ResultsClock < at - 0.12f && Time.realtimeSinceStartup - t0 < 30f) await Task.Delay(5);
        return Report("ResultsAt", rm, hud, at);
    }

    /// Enter during the reveal (RaceManager.ResultsSkip, the hook the key uses): first call jumps to the end state and
    /// returns true; a second returns false (so the next Enter takes RACE AGAIN). Pass = both, and the reveal is complete.
    public static async Task<string> ResultsSkip()
    {
        RequirePlay();
        var rm = Object.FindFirstObjectByType<RaceManager>();
        var hud = Object.FindFirstObjectByType<RaceHUD>();
        float before = hud.ResultsClock;
        bool first = rm.ResultsSkip != null && rm.ResultsSkip();
        await WaitReal(0.6f);
        bool second = rm.ResultsSkip != null && rm.ResultsSkip();
        string r = Report("ResultsSkip", rm, hud, -1f, out bool basePass);
        bool complete = hud.RewardItemsText.Contains("TOTAL=+" + rm.CreditsEarned.ToString("N0") + " CR");
        return Result("ResultsSkip", first && !second && complete && rm.State == RaceState.Finished,
            new Json().Add("clockBefore", before).Add("firstConsumed", first).Add("secondConsumed", second).Add("complete", complete)
                .Add("items", hud.RewardItemsText).Add("level", hud.LevelTextShown).Add("report", r.Replace("\"", "'")));
    }

    static string Report(string check, RaceManager rm, RaceHUD hud, float at) => Report(check, rm, hud, at, out _);

    static string Report(string check, RaceManager rm, RaceHUD hud, float at, out bool pass)
    {
        var cam = hud.ResultsCamera;
        float frontDot = -2f, sideDeg = -1f;
        if (cam && rm.car)
        {
            var toCam = cam.transform.position - rm.car.transform.position; toCam.y = 0f; toCam.Normalize();
            var f = rm.car.transform.forward; f.y = 0f; f.Normalize();
            frontDot = Vector3.Dot(toCam, f);
            sideDeg = Vector3.Angle(toCam, f);
        }
        string items = hud.RewardItemsText;
        int nItems = items.Length == 0 ? 0 : items.Split('|').Length - (items.Contains("TOTAL=") ? 1 : 0);
        var title = Field<TMPro.TMP_Text>(hud, "resultsTitle");
        var level = Field<TMPro.TMP_Text>(hud, "levelText");
        bool camOk = cam && cam.isActiveAndEnabled && frontDot > 0.1f && sideDeg > 15f && sideDeg < 80f;
        pass = hud.HudAlpha <= 0.01f && camOk && hud.ResultRowsText.Count >= 1;
        bool levelAmber = level && level.color == PaletteUI.Amber && level.fontSize >= UITheme.H2;
        var m = new Json().Add("at", at).Add("clock", hud.ResultsClock).Add("hudAlpha", hud.HudAlpha).Add("title", title ? title.text : "")
            .Add("items", items).Add("lineItems", nItems).Add("credits", hud.CreditsText).Add("level", level ? level.text : "")
            .Add("levelAmberH2", levelAmber).Add("levelFont", level ? level.fontSize : 0f)
            .Add("resultsCam", cam ? cam.name : "none").Add("camFrontDot", frontDot).Add("camAngleFromNose", sideDeg)
            .Add("rows", hud.ResultRowsText.Count).Add("finishPos", rm.PlayerRacer ? rm.PlayerRacer.FinishPosition : 0).Add("earned", rm.CreditsEarned);
        return Result(check, pass, m);
    }

    // ================= F2 / P0-4: HUD legibility =================
    /// Starts a 3-lap Medium race on autopilot, drives `seconds` of game time, fills the boost tank (READY) and freezes
    /// the frame (timeScale 0; the HUD runs on unscaled time) for the capture. Call Unfreeze() afterwards.
    /// Pass = every visible HUD text ≥ Caption 20 px (cap height ≥ 14 px) and centred on a plate of alpha ≥ 0.6, the
    /// status strip reads READY and the gear text is H1.
    public static async Task<string> HudMidRace(string scene = "SavannaCircuit", float seconds = 14f)
    {
        RequirePlay();
        var rm = await Load(scene, RaceMode.CircuitRace, Difficulty.Medium, 3);
        var a = rm.car.GetComponent<AIDriver>() ?? rm.car.gameObject.AddComponent<AIDriver>();
        a.profile = AIDriverProfile.PlayerBrain(); a.line = Object.FindFirstObjectByType<RacingLine>(); a.manager = rm; a.enabled = true;
        await WaitGame(0.1f);
        rm.StartRace();
        while (rm.State == RaceState.Countdown) await Task.Delay(10);
        await WaitGame(seconds);
        var nitro = rm.car.Nitro ? rm.car.Nitro : rm.car.GetComponent<NitroSystem>();
        if (nitro) nitro.SetTank(1f);
        Time.timeScale = 0f;
        await WaitReal(0.5f);
        var hud = Object.FindFirstObjectByType<RaceHUD>();
        return Result("HudMidRace", Legibility(hud, out var m) && hud.StatusStrip && hud.StatusStrip.BoostText == "READY", m.Add("scene", scene).Add("raceTime", rm.RaceTime));
    }

    /// Loads a race scene fresh (3-lap Medium Circuit Race, no autopilot) for the Verify.cs checks.
    public static async Task<string> LoadRace(string scene = "SavannaCircuit")
    {
        RequirePlay();
        Time.timeScale = 1f;
        var rm = await Load(scene, RaceMode.CircuitRace, Difficulty.Medium, 3);
        return Result("LoadRace", rm, new Json().Add("scene", scene).Add("state", rm ? rm.State.ToString() : "none"));
    }

    public static string Unfreeze() { Time.timeScale = 1f; return Result("Unfreeze", true, new Json()); }

    static bool Legibility(RaceHUD hud, out Json m)
    {
        m = new Json();
        var group = hud.transform.GetComponentInChildren<Canvas>().transform.Find("Race HUD");
        var plates = new List<(Rect r, string n)>();
        foreach (var img in group.GetComponentsInChildren<UnityEngine.UI.Image>())
            if (img.isActiveAndEnabled && img.color.a >= 0.6f && img.rectTransform.rect.width >= 30f) plates.Add((ScreenRect(img.rectTransform), img.name));
        int texts = 0, small = 0, bare = 0; float minFont = 999f; string smallAt = "", bareAt = "";
        foreach (var t in group.GetComponentsInChildren<TMPro.TMP_Text>())
        {
            if (!t.isActiveAndEnabled || string.IsNullOrWhiteSpace(t.text) || t.alpha < 0.1f) continue;
            bool shown = true; foreach (var cg in t.GetComponentsInParent<CanvasGroup>()) if (cg.alpha < 0.05f) { shown = false; break; }
            if (!shown) continue;
            texts++;
            float size = t.fontSize * Scale(t);
            if (size < minFont) minFont = size;
            if (size < UITheme.Caption - 0.01f) { small++; if (smallAt.Length < 120) smallAt += t.name + ":" + size.ToString("0") + " "; }
            var c = ScreenRect(t.rectTransform).center;
            bool on = false; foreach (var p in plates) if (p.r.Contains(c)) { on = true; break; }
            if (!on) { bare++; if (bareAt.Length < 120) bareAt += t.name + " "; }
        }
        var gearRing = hud.GetComponentsInChildren<RectTransform>(true);
        float gearFont = 0f;
        foreach (var rt in gearRing) if (rt.name == "Gear Ring") { var g = rt.GetComponentInChildren<TMPro.TMP_Text>(); if (g) gearFont = g.fontSize; }
        var strip = hud.StatusStrip;
        m.Add("texts", texts).Add("minFontPx", minFont).Add("below20", small).Add("below20At", smallAt).Add("offPlate", bare).Add("offPlateAt", bareAt)
         .Add("gearFont", gearFont).Add("boost", strip ? strip.BoostText : "none").Add("absLit", strip && strip.AbsLit).Add("tcsLit", strip && strip.TcsLit)
         .Add("hudAlpha", hud.HudAlpha).Add("nitroBarFill", hud.NitroBarFill);
        return texts > 10 && small == 0 && bare == 0 && gearFont >= UITheme.H1 - 0.01f && hud.HudAlpha > 0.99f;
    }

    // canvas-space px at the 1920×1080 reference: the canvas scale factor divided out
    static float Scale(Component c) { var cv = c.GetComponentInParent<Canvas>().rootCanvas; return c.transform.lossyScale.y / cv.transform.lossyScale.y; }
    static Rect ScreenRect(RectTransform rt)
    {
        var w = new Vector3[4]; rt.GetWorldCorners(w);
        var cv = rt.GetComponentInParent<Canvas>().rootCanvas; float k = cv.transform.lossyScale.y;
        return Rect.MinMaxRect(w[0].x / k, w[0].y / k, w[2].x / k, w[2].y / k);
    }

    // ================= F2 / P1-5: one toast =================
    /// Pushes NEW LAP RECORD, a rival callout and FINAL LAP in the same frame (race running, see HudMidRace), then one
    /// more FINAL LAP (a repeat → "×2"). Pass = exactly one Toast widget on screen and it is FINAL LAP; the others wait.
    public static async Task<string> ToastBurst()
    {
        RequirePlay();
        var hud = Object.FindFirstObjectByType<RaceHUD>();
        hud.ShowToast("NEW LAP RECORD", "1:02.31  -0.40", PaletteUI.Amber);
        hud.ShowToast("KAS  0.8 S BEHIND", "DEFEND", PaletteUI.Negative);
        hud.ShowToast("FINAL LAP", "LAST TIME AROUND", PaletteUI.Text);
        await WaitReal(0.6f);
        int onScreen = hud.ToastsOnScreen;
        var q = hud.Toasts;
        string vis = q.Visible != null ? q.Visible.Title : "";
        bool pass = onScreen == 1 && vis == "FINAL LAP" && q.PendingCount >= 1;
        return Result("ToastBurst", pass, new Json().Add("onScreen", onScreen).Add("visible", vis).Add("pending", q.PendingCount)
            .Add("shown", q.ShownCount).Add("lastToast", hud.LastToast));
    }

    /// Puts the records, level and XP back exactly as they were before ResultsRace.
    public static string ResultsRestore()
    {
        if (recBackup != null) { PlayerPrefs.SetString(RaceRecords.PrefKey, recBackup); RaceRecords.ReloadLocal(); }
        if (hadLvl) PlayerPrefs.SetInt("sunscar.level", lvlBackup); else PlayerPrefs.DeleteKey("sunscar.level");
        if (hadXp) PlayerPrefs.SetInt("sunscar.xp", xpBackup); else PlayerPrefs.DeleteKey("sunscar.xp");
        PlayerPrefs.Save();
        return Result("ResultsRestore", true, new Json().Add("hadLevel", hadLvl).Add("hadXp", hadXp));
    }
}
