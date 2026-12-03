using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Race radio: licensed / owner-supplied songs during a race (the menu keeps its procedural MenuMusic).
//   * RaceManager.Start calls RaceRadio.Attach(this): no BuildScene or scene change. The clips come from
//     Resources/Music (git-ignored; import as Streaming, Vorbis 0.7, no preload: AgentScripts/RadioImport.cs).
//     No clips (fresh clone) or Settings → AUDIO → RADIO OFF: the component switches itself off. No sources, no card,
//     no log lines.
//   * Starts at GO! (RaceState.Running) on a random song (never the one the last race opened with), then a shuffle bag
//     (RadioPlaylist): every song once before any repeats. Two decks (AudioSources): 1.5 s equal-time crossfade into the
//     next song at the end of each one; NEXT SONG (Driving/RadioNext: N, pad D-pad up) skips with a 0.4 s crossfade.
//   * Now-playing card "♪ ARTIST — TITLE": its own small glass plate under the toast slot, top right (y 224–280 of
//     1080, clear of the y 300–620 centre band), 4 s, slide-in from the right (none under Reduce Motion). It does not
//     use the ToastQueue: a song change is not a race event and must never push FINAL LAP / records out of the slot.
//   * Mix (no AudioMixer in the project; AudioMix is the mixer): gain = song trim (loudness levelling, RadioTracks)
//     × mixTrim × AudioMix.Music (Settings MUSIC) × RadioSettings.Volume01 (RADIO VOLUME) × duck; Master is
//     AudioListener.volume. mixTrim 0.8 with MUSIC at 10 puts the radio near -24 LUFS, under the engine synth.
//   * Duck to 35 % under the countdown, the big call-outs (RaceHUD.CalloutShowing: GO!, LAP n, FINAL LAP) and the
//     results; pause = AudioSource.Pause with the pause menu, UnPause on resume.
// Per-frame work is allocation-free (strings are built on song changes only).
public class RaceRadio : MonoBehaviour
{
    public const float CrossfadeSeconds = 1.5f, SkipFadeSeconds = 0.4f, StartFadeSeconds = 0.6f;
    public const float DuckGain = 0.35f, DuckDownSeconds = 0.25f, DuckUpSeconds = 0.8f;
    public const float CardSeconds = 4f, CardSlideSeconds = 0.25f, CardFadeSeconds = 0.25f, CardSlide = 60f;
    public const float CardTop = 224f, CardW = 560f, CardH = 56f;

    public RaceManager loop;
    [Tooltip("Radio level under the engine (× MUSIC slider × RADIO VOLUME × song trim)")]
    [Range(0f, 1f)] public float mixTrim = 0.8f;

    /// <summary>Tests: clips used instead of Resources/Music (an empty list = a fresh clone). Null = Resources.</summary>
    public static List<AudioClip> TestClips;
    /// <summary>The radio of the loaded race (null outside races).</summary>
    public static RaceRadio Current { get; private set; }
    static string lastOpening;   // the clip the previous race opened with

    RaceHUD hud;
    readonly List<AudioClip> clips = new List<AudioClip>();
    readonly List<RadioTrack> tracks = new List<RadioTrack>();
    RadioPlaylist playlist;
    readonly AudioSource[] decks = new AudioSource[2];
    readonly float[] env = new float[2], envTarget = new float[2], envSeconds = { 1f, 1f }, trim = new float[2];
    int live = 1;
    float liveStartedAt;
    bool started, wasPaused;
    float duck = 1f;

    // card
    CanvasGroup cardGroup;
    RectTransform cardRt;
    TMP_Text cardText;
    Vector2 cardHome;
    bool cardIcon;
    float cardShownAt = -1f;

    // ---- read-outs (tests, debug) ----
    public bool HasClips => clips.Count > 0;
    public bool Started => started;
    public bool Playing => started && decks[live] && decks[live].isPlaying;
    public int SongsStarted { get; private set; }
    public int Skips { get; private set; }
    public int CardsShown { get; private set; }
    /// <summary>"♪ ARTIST — TITLE" of the last card (empty before the first).</summary>
    public string CardText { get; private set; } = "";
    public bool CardVisible => cardGroup && cardGroup.alpha > 0.5f;
    /// <summary>Clip name of the song on the live deck ("" before GO!).</summary>
    public string NowPlaying => started && decks[live] && decks[live].clip ? decks[live].clip.name : "";
    public float Duck => duck;
    /// <summary>Volume of the live deck (everything but AudioListener.volume).</summary>
    public float LiveVolume => decks[live] ? decks[live].volume : 0f;
    public AudioSource LiveDeck => decks[live];

    public static RaceRadio Attach(RaceManager loop)
    {
        if (!loop) return null;
        var r = loop.GetComponentInChildren<RaceRadio>();
        if (r) return r;
        var go = new GameObject("Race Radio");
        go.transform.SetParent(loop.transform, false);
        r = go.AddComponent<RaceRadio>();
        r.loop = loop;
        return r;
    }

    void Awake() => Current = this;

    void OnDestroy() { if (Current == this) Current = null; }

    void Start()
    {
        if (!loop || !RadioSettings.On || !LoadClips()) { enabled = false; return; }
        hud = FindFirstObjectByType<RaceHUD>();
        SunscarInput.Ensure();
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject("Radio Deck " + (char)('A' + i));
            go.transform.SetParent(transform, false);
            var s = decks[i] = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = false; s.spatialBlend = 0f; s.dopplerLevel = 0f;
            s.bypassReverbZones = true; s.priority = 32; s.volume = 0f;
        }
        int avoid = -1;
        for (int i = 0; i < clips.Count; i++) if (clips[i].name == lastOpening) avoid = i;
        playlist = new RadioPlaylist(clips.Count, unchecked(System.Environment.TickCount * 31 + clips.Count), avoid);
        BuildCard();
    }

    bool LoadClips()
    {
        clips.Clear(); tracks.Clear();
        if (TestClips != null) { foreach (var c in TestClips) if (c) clips.Add(c); }
        else
        {
            var all = Resources.LoadAll<AudioClip>(RadioTracks.ResourcesFolder);
            // table order first (stable), then any extra clip dropped into the folder
            foreach (var t in RadioTracks.All)
                foreach (var c in all) if (c && string.Equals(c.name, t.file, System.StringComparison.OrdinalIgnoreCase)) { clips.Add(c); break; }
            foreach (var c in all) if (c && !clips.Contains(c)) clips.Add(c);
        }
        foreach (var c in clips) tracks.Add(RadioTracks.For(c.name));
        return clips.Count > 0;
    }

    void Update()
    {
        if (!started)
        {
            if (loop.State == RaceState.Running && !loop.Paused) Begin();
            return;
        }
        float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;

        bool paused = loop.Paused;
        if (paused != wasPaused)
        {
            wasPaused = paused;
            for (int i = 0; i < 2; i++) { if (paused) decks[i].Pause(); else decks[i].UnPause(); }
            if (paused) { cardShownAt = -1f; if (cardGroup) cardGroup.alpha = 0f; }
        }
        if (paused) return;

        var nextAction = SunscarInput.RadioNext;
        if (nextAction != null && loop.State == RaceState.Running && nextAction.WasPressedThisFrame()) Skip();

        // end of song → crossfade into the next one (also when a deck stopped on its own)
        var d = decks[live];
        if (d.clip)
        {
            bool ending = d.isPlaying && d.clip.length - d.time <= CrossfadeSeconds;
            bool stopped = !d.isPlaying && now - liveStartedAt > 1f;
            if (ending || stopped) PlayNext(CrossfadeSeconds);
        }

        bool duckNow = loop.State == RaceState.Countdown || loop.State == RaceState.Finished || (hud && hud.CalloutShowing);
        float target = duckNow ? DuckGain : 1f;
        duck = Mathf.MoveTowards(duck, target, dt * (1f - DuckGain) / (duckNow ? DuckDownSeconds : DuckUpSeconds));

        float bus = mixTrim * AudioMix.Music * RadioSettings.Volume01 * duck;
        for (int i = 0; i < 2; i++)
        {
            var s = decks[i];
            if (!s.isPlaying && env[i] <= 0f) continue;
            env[i] = Mathf.MoveTowards(env[i], envTarget[i], dt / Mathf.Max(0.01f, envSeconds[i]));
            // equal-power-ish: sin curve on the envelope keeps the crossfade from dipping in the middle
            s.volume = Mathf.Sin(env[i] * Mathf.PI * 0.5f) * trim[i] * bus;
            if (env[i] <= 0f && envTarget[i] <= 0f && s.isPlaying) s.Stop();
        }

        UpdateCard(dt, now);
    }

    void Begin()
    {
        started = true;
        int idx = playlist.Current;
        lastOpening = clips[idx].name;
        StartTrack(idx, StartFadeSeconds, 0f);
    }

    /// <summary>Next song now (NEXT SONG key; tests). Ignored before GO!, while paused and after the finish.</summary>
    public void Skip()
    {
        if (!started || !enabled || loop.Paused || loop.State != RaceState.Running) return;
        Skips++;
        PlayNext(SkipFadeSeconds);
    }

    void PlayNext(float fade) => StartTrack(playlist.Next(), fade, fade);

    void StartTrack(int idx, float fadeIn, float fadeOut)
    {
        if (idx < 0 || idx >= clips.Count) return;
        int old = live;
        live = 1 - live;
        if (decks[old].isPlaying) { envTarget[old] = 0f; envSeconds[old] = Mathf.Max(0.01f, fadeOut); }
        var s = decks[live];
        s.Stop();
        s.clip = clips[idx];
        s.time = 0f;
        trim[live] = tracks[idx].trim;
        env[live] = fadeIn <= 0f ? 1f : 0f; envTarget[live] = 1f; envSeconds[live] = Mathf.Max(0.01f, fadeIn);
        s.volume = 0f;
        s.Play();
        liveStartedAt = Time.unscaledTime;
        SongsStarted++;
        ShowCard(tracks[idx]);
    }

    // ================= now-playing card =================
    void BuildCard()
    {
        UITheme.Ensure();
        var canvas = UIKit.CreateCanvas(transform, "Radio Canvas");
        var plate = UIShapes.Glass(canvas, "Now Playing", new Vector2(1f, 1f), new Vector2(-UITheme.HudGutter, -CardTop),
                                   new Vector2(CardW, CardH), AccessibilitySettings.PlateAlpha(0.8f), 0f, true);
        cardRt = plate.rectTransform; cardHome = cardRt.anchoredPosition;
        cardGroup = plate.gameObject.AddComponent<CanvasGroup>();
        cardGroup.alpha = 0f; cardGroup.blocksRaycasts = false; cardGroup.interactable = false;
        var icon = UIShapes.Img(plate.transform, "Icon", new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(26f, 26f),
                                PaletteUI.Amber, Resources.Load<Sprite>("UI/Icons/icon_music"));
        cardIcon = icon.sprite;
        if (!cardIcon) icon.enabled = false;   // no icon sprite: the text keeps its "♪ " (TMP fallback font)
        float x = cardIcon ? 56f : 20f;
        var tRt = UIShapes.RT(plate.transform, "Song", new Vector2(0f, 0.5f), new Vector2(x, 1f), new Vector2(CardW - x - 16f, CardH));
        cardText = UIShapes.Text(tRt, "", UITheme.Role.H3, TextAlignmentOptions.MidlineLeft);
        cardText.fontSize = 28f; cardText.characterSpacing = 1f;
        cardText.enableAutoSizing = true; cardText.fontSizeMin = UITheme.Caption; cardText.fontSizeMax = 28f;   // long features shrink, never below Caption 20
        cardText.overflowMode = TextOverflowModes.Ellipsis;
    }

    void ShowCard(in RadioTrack t)
    {
        CardText = RadioTracks.CardLine(t);
        if (!cardText || loop.State != RaceState.Running) return;   // results / countdown: no card
        cardText.text = cardIcon ? CardText.Substring(2) : CardText;   // the icon stands in for "♪ "
        cardShownAt = Time.unscaledTime;
        CardsShown++;
    }

    void UpdateCard(float dt, float now)
    {
        if (!cardGroup) return;
        if (cardShownAt >= 0f && (now - cardShownAt >= CardSeconds || loop.State != RaceState.Running)) cardShownAt = -1f;
        if (cardShownAt < 0f)
        {
            if (cardGroup.alpha > 0f) cardGroup.alpha = Mathf.MoveTowards(cardGroup.alpha, 0f, dt / CardFadeSeconds);
            return;
        }
        float e = Ease.OutCubic(Mathf.Clamp01((now - cardShownAt) / CardSlideSeconds));
        cardGroup.alpha = e;
        float slide = AccessibilitySettings.ReduceMotion ? 0f : (1f - e) * CardSlide;
        cardRt.anchoredPosition = new Vector2(cardHome.x + slide, cardHome.y);
    }
}
