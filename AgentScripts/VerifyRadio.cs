// VerifyRadio — Play-mode checks for the race radio (RaceRadio). Self-contained so it runs alone (Editor in Play mode):
//   unity command script run --file AgentScripts/VerifyRadio.cs --entry VerifyRadio.Radio --timeout 300
//   (parts: VerifyRadio.NoClips, VerifyRadio.RacePlay)
// Builder: once it passes, paste Radio (+ its helpers) into AgentScripts/Verify.cs as Verify.Radio (same Json/Result).
// Every entry returns JSON {"check":..., "pass":bool, "metrics":{...}}. Test code, not game code: it allocates freely.
//
// It never needs the real songs: RaceRadio.TestClips feeds three 12 s procedural clips named after table entries, so
// the check also runs on a fresh clone (Resources/Music is git-ignored). Savanna Circuit, Time Trial, autopilot.
//   NoClips   an empty clip list: no source plays, no card is built or shown, 0 errors/exceptions logged.
//   RacePlay  (a) nothing plays on the grid or in the countdown; it starts on Running (GO!) on the live deck;
//             (b) the card shows once: visible at +0.6 s with "♪ ARTIST — TITLE" from the table, gone at +5 s, 1 card;
//             (c) skip: a virtual keyboard N (Driving/RadioNext) starts another song and a second card;
//             (d) GC: ≤ 64 B/frame with the radio on vs off over 240 frames mid-race (steady state);
//             (e) pause: both decks stop with the pause menu and resume after;
//             (f) results: Esc → END SESSION → the radio keeps playing ducked to 0.35 (±0.05).
// Saves and restores sunscar.radio.on / sunscar.radio.volume; Cloud Save off (FIX-RF1-1).
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public static class VerifyRadio
{
    static string F(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("0.####", CultureInfo.InvariantCulture);

    class Json
    {
        readonly List<string> kv = new List<string>();
        public Json Add(string k, float v) { kv.Add($"\"{k}\":{F(v)}"); return this; }
        public Json Add(string k, int v) { kv.Add($"\"{k}\":{v}"); return this; }
        public Json Add(string k, long v) { kv.Add($"\"{k}\":{v}"); return this; }
        public Json Add(string k, bool v) { kv.Add($"\"{k}\":{(v ? "true" : "false")}"); return this; }
        public Json Add(string k, string v) { kv.Add($"\"{k}\":\"{(v ?? "").Replace("\"", "'")}\""); return this; }
        public Json Raw(string k, string json) { kv.Add($"\"{k}\":{json}"); return this; }
        public override string ToString() => "{" + string.Join(",", kv) + "}";
    }

    static string Result(string check, bool pass, Json m, string note = null)
        => "{\"check\":\"" + check + "\",\"pass\":" + (pass ? "true" : "false") + (note != null ? ",\"note\":\"" + note.Replace("\"", "'") + "\"" : "") + ",\"metrics\":" + m + "}";

    static void RequirePlay() { if (!Application.isPlaying) throw new System.Exception("VerifyRadio needs Play mode"); RaceRecords.CloudEnabled = false; }   // FIX-RF1-1
    static async Task NextFrame() { int f = Time.frameCount; while (Time.frameCount == f) await Task.Delay(1); }
    static async Task WaitGame(float s) { float end = Time.time + s; while (Time.time < end) await Task.Delay(5); }
    static async Task WaitReal(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Task.Delay(5); }

    static async Task<RaceManager> Load(string scene = "SavannaCircuit")
    {
        GameSession.Mode = RaceMode.TimeTrial; GameSession.Difficulty = Difficulty.Medium; GameSession.TimeTrialLaps = 0;   // unlimited: END SESSION ends it
        UnityEngine.SceneManagement.SceneManager.LoadScene(scene);
        await Task.Delay(300); await WaitGame(1f);
        return Object.FindFirstObjectByType<RaceManager>();
    }

    static void Autopilot(RaceManager rm)
    {
        var a = rm.car.GetComponent<AIDriver>() ?? rm.car.gameObject.AddComponent<AIDriver>();
        a.profile = AIDriverProfile.PlayerBrain(); a.line = Object.FindFirstObjectByType<RacingLine>(); a.manager = rm;
    }

    // Editor routing: all devices to the Game view, ignore focus (as VerifyControls). Restored by the returned action.
    static System.Action RouteInput()
    {
        var s = InputSystem.settings;
        var bg = s.backgroundBehavior;
        s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        var ed = s.editorInputBehaviorInPlayMode;
        s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        return () => { s.backgroundBehavior = bg; s.editorInputBehaviorInPlayMode = ed; };
#else
        return () => { s.backgroundBehavior = bg; };
#endif
    }

    // 12 s quiet two-tone clips named after RadioTracks entries (so the card text comes from the table).
    static List<AudioClip> MakeClips()
    {
        var list = new List<AudioClip>();
        string[] names = { "Sane-Wav-PANO", "Hulengende-Dhaza", "iepmusic-racing-racing-music-641797" };
        float[] hz = { 220f, 277f, 330f };
        const int rate = 22050; int n = rate * 12;
        for (int k = 0; k < names.Length; k++)
        {
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = 0.2f * Mathf.Sin(2f * Mathf.PI * hz[k] * i / rate) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 2f * i / rate));
            var c = AudioClip.Create(names[k], n, 1, rate, false);
            c.SetData(d, 0);
            list.Add(c);
        }
        return list;
    }

    // ---- prefs + error capture ----
    struct Saved { public bool hasOn, hasVol; public int on; public float vol; }
    static Saved SavePrefs() => new Saved
    {
        hasOn = PlayerPrefs.HasKey(RadioSettings.OnKey), on = PlayerPrefs.GetInt(RadioSettings.OnKey, 1),
        hasVol = PlayerPrefs.HasKey(RadioSettings.VolumeKey), vol = PlayerPrefs.GetFloat(RadioSettings.VolumeKey, 1f),
    };
    static void RestorePrefs(Saved s)
    {
        if (s.hasOn) PlayerPrefs.SetInt(RadioSettings.OnKey, s.on); else PlayerPrefs.DeleteKey(RadioSettings.OnKey);
        if (s.hasVol) PlayerPrefs.SetFloat(RadioSettings.VolumeKey, s.vol); else PlayerPrefs.DeleteKey(RadioSettings.VolumeKey);
        PlayerPrefs.Save();
        RadioSettings.Reload();
    }

    static int errors;
    static readonly List<string> errorText = new List<string>();
    static void OnLog(string msg, string stack, LogType t)
    {
        if (t != LogType.Error && t != LogType.Exception && t != LogType.Assert) return;
        errors++; if (errorText.Count < 3) errorText.Add(msg.Length > 120 ? msg.Substring(0, 120) : msg);
    }

    // ===================================================================================================== entries
    /// <summary>Everything: NoClips, then RacePlay. Pass = both pass.</summary>
    public static async Task<string> Radio()
    {
        RequirePlay();
        string a = await NoClips();
        string b = await RacePlay();
        bool pass = a.Contains("\"pass\":true") && b.Contains("\"pass\":true");
        return Result("Radio", pass, new Json().Raw("noClips", a).Raw("racePlay", b));
    }

    /// <summary>Fresh clone: no clips → silence, no card, no errors.</summary>
    public static async Task<string> NoClips()
    {
        RequirePlay();
        var saved = SavePrefs();
        errors = 0; errorText.Clear();
        Application.logMessageReceived += OnLog;
        var m = new Json(); bool pass = false;
        try
        {
            RadioSettings.On = true; RadioSettings.VolumeSteps = RadioSettings.Steps;
            RaceRadio.TestClips = new List<AudioClip>();
            var rm = await Load();
            if (!rm) return Result("RadioNoClips", false, m, "no RaceManager");
            Autopilot(rm);
            rm.StartRace();
            while (rm.State == RaceState.Countdown) await Task.Delay(10);
            await WaitGame(2.5f);
            var radio = RaceRadio.Current;
            int playing = 0, sources = 0;
            if (radio) foreach (var s in radio.GetComponentsInChildren<AudioSource>(true)) { sources++; if (s.isPlaying) playing++; }
            bool card = radio && radio.transform.Find("Radio Canvas");
            m.Add("radio", radio != null).Add("hasClips", radio && radio.HasClips).Add("enabled", radio && radio.enabled)
             .Add("sources", sources).Add("playing", playing).Add("songs", radio ? radio.SongsStarted : 0)
             .Add("cards", radio ? radio.CardsShown : 0).Add("cardBuilt", card).Add("state", rm.State.ToString())
             .Add("errors", errors).Add("firstErrors", string.Join(" | ", errorText));
            pass = rm.State == RaceState.Running && (!radio || (!radio.HasClips && !radio.enabled && playing == 0 && radio.SongsStarted == 0 && radio.CardsShown == 0 && !card))
                   && errors == 0;
        }
        finally
        {
            Application.logMessageReceived -= OnLog;
            RaceRadio.TestClips = null;
            RestorePrefs(saved);
        }
        return Result("RadioNoClips", pass, m);
    }

    /// <summary>Starts on Running, card once, skip key, GC, pause, results duck.</summary>
    public static async Task<string> RacePlay()
    {
        RequirePlay();
        var saved = SavePrefs();
        errors = 0; errorText.Clear();
        Application.logMessageReceived += OnLog;
        var restoreInput = RouteInput();
        Keyboard kb = null;
        var m = new Json(); bool pass = false;
        try
        {
            RadioSettings.On = true; RadioSettings.VolumeSteps = RadioSettings.Steps;
            AudioSettingsStore.ApplyAll();
            RaceRadio.TestClips = MakeClips();
            var rm = await Load();
            if (!rm) return Result("RadioRacePlay", false, m, "no RaceManager");
            var radio = RaceRadio.Current;
            if (!radio) return Result("RadioRacePlay", false, m, "RaceRadio not attached (RaceManager.Start patch missing?)");
            var hud = Object.FindFirstObjectByType<RaceHUD>();
            Autopilot(rm);

            // (a) silent on the grid and through the countdown; starts at GO!
            bool silentReady = !radio.Started && radio.SongsStarted == 0;
            rm.StartRace();
            bool silentCountdown = true;
            while (rm.State == RaceState.Countdown) { if (radio.Started || radio.SongsStarted > 0) silentCountdown = false; await Task.Delay(10); }
            await NextFrame(); await NextFrame();
            float tGo = Time.unscaledTime;
            bool startedOnRunning = rm.State == RaceState.Running && radio.Started && radio.SongsStarted == 1 && radio.Playing;
            bool calloutAtGo = hud && hud.CalloutShowing;
            await WaitReal(0.3f);
            float duckAtGo = radio.Duck;
            string first = radio.NowPlaying;
            m.Add("silentReady", silentReady).Add("silentCountdown", silentCountdown).Add("startedOnRunning", startedOnRunning)
             .Add("first", first).Add("calloutAtGo", calloutAtGo).Add("duckAtGo", duckAtGo);

            // (b) the card: visible at +0.6 s, gone by +5 s, exactly one
            await WaitReal(Mathf.Max(0f, 0.6f - (Time.unscaledTime - tGo)));
            bool cardUp = radio.CardVisible;
            string cardText = radio.CardText;
            RadioTracks.TryGet(first, out var track);
            bool cardTextOk = cardText == "♪ " + track.Display.ToUpperInvariant() && cardText.Contains(" — ");
            await WaitReal(Mathf.Max(0f, 5f - (Time.unscaledTime - tGo)));
            bool cardGone = !radio.CardVisible;
            bool cardOnce = radio.CardsShown == 1 && radio.SongsStarted == 1;
            float duckRunning = radio.Duck, volRunning = radio.LiveVolume;
            m.Add("cardUpAt0.6", cardUp).Add("cardText", cardText).Add("cardTextOk", cardTextOk).Add("cardGoneAt5", cardGone)
             .Add("cardsShown", radio.CardsShown).Add("duckRunning", duckRunning).Add("liveVolume", volRunning);

            // (c) skip with the bound key (Driving/RadioNext → <Keyboard>/n by default)
            var act = SunscarInput.RadioNext;
            int bi = act != null ? SunscarInput.BindingIndex(act, SunscarInput.Slot.Keyboard, null) : -1;
            string binding = bi >= 0 ? act.bindings[bi].effectivePath : "";
            int songs0 = radio.SongsStarted, cards0 = radio.CardsShown;
            kb = InputSystem.AddDevice<Keyboard>("Radio Test Keyboard");
            var keyCtl = string.IsNullOrEmpty(binding) ? null : InputControlPath.TryFindControl(kb, binding) as UnityEngine.InputSystem.Controls.KeyControl;
            InputSystem.QueueStateEvent(kb, new KeyboardState(keyCtl != null ? keyCtl.keyCode : Key.N));   // the owner may have rebound it
            for (int i = 0; i < 6 && radio.SongsStarted == songs0; i++) await NextFrame();
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            await NextFrame();
            bool keySkip = radio.SongsStarted == songs0 + 1 && radio.Skips == 1;
            await WaitReal(0.6f);
            string second = radio.NowPlaying;
            bool skipOk = keySkip && second != first && radio.CardsShown == cards0 + 1 && radio.CardVisible;
            m.Add("radioNextBinding", binding).Add("keySkip", keySkip).Add("second", second).Add("skipOk", skipOk);

            // (d) GC per frame, radio on vs off, steady state mid-race
            async Task<long> Run(int frames)
            {
                using var rec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", frames + 8);
                await Task.Delay(Mathf.CeilToInt(frames * 1000f / Mathf.Max(20f, 1f / Mathf.Max(1e-4f, Time.unscaledDeltaTime))) + 500);
                int n = Mathf.Min(frames, rec.Count - 2); long sum = 0;
                for (int i = 0; i < n; i++) sum += rec.GetSample(i + 1).Value;
                return n > 0 ? sum * frames / n : 0;
            }
            const int Frames = 240;
            long on = await Run(Frames);
            radio.enabled = false;
            long off = await Run(Frames);
            radio.enabled = true;
            long per = (on - off) / Frames;
            m.Add("gcBytesOn", on).Add("gcBytesOff", off).Add("gcBytesPerFrame", per);

            // (e) pause menu pauses both decks, resume plays again
            rm.TogglePause();
            await WaitReal(0.3f);
            int playingPaused = 0;
            foreach (var s in radio.GetComponentsInChildren<AudioSource>()) if (s.isPlaying) playingPaused++;
            bool cardHiddenPaused = !radio.CardVisible;
            rm.TogglePause();
            await WaitReal(0.3f);
            bool resumed = radio.Playing;
            bool pauseOk = playingPaused == 0 && cardHiddenPaused && resumed;
            m.Add("playingWhilePaused", playingPaused).Add("resumed", resumed).Add("pauseOk", pauseOk);

            // (f) results: END SESSION → Finished → duck 0.35, still playing, no card
            int cardsBeforeEnd = radio.CardsShown;
            rm.EndSession();
            await WaitReal(1.2f);
            float duckResults = radio.Duck, volResults = radio.LiveVolume;
            bool duckOk = rm.State == RaceState.Finished && Mathf.Abs(duckResults - RaceRadio.DuckGain) <= 0.05f && radio.Playing && !radio.CardVisible;
            m.Add("state", rm.State.ToString()).Add("duckResults", duckResults).Add("liveVolumeResults", volResults).Add("duckOk", duckOk)
             .Add("cardsAfterEnd", radio.CardsShown - cardsBeforeEnd);

            // engine stays on top: metrics only (the engine synth gain vs the radio deck volume, both before the listener)
            var ra = Object.FindFirstObjectByType<RaceAudio>();
            m.Add("engineTargetGain", ra && ra.Engine ? ra.Engine.targetGain : -1f).Add("musicBus", AudioMix.Music)
             .Add("errors", errors).Add("firstErrors", string.Join(" | ", errorText));

            pass = silentReady && silentCountdown && startedOnRunning && cardUp && cardTextOk && cardGone && cardOnce
                   && duckRunning >= 0.99f && skipOk && per <= 64 && pauseOk && duckOk && errors == 0;
        }
        finally
        {
            if (kb != null) InputSystem.RemoveDevice(kb);
            restoreInput();
            Application.logMessageReceived -= OnLog;
            RaceRadio.TestClips = null;
            RestorePrefs(saved);
        }
        return Result("RadioRacePlay", pass, m);
    }
}
