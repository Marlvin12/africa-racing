// Race radio data (RaceRadio): the song table, the saved RADIO settings and the shuffle bag. No MonoBehaviour here.
//
// RadioTracks  file name (= AudioClip name in Resources/Music, no extension) → artist, title, licence and a loudness
//              trim. Trims bring every song to the quietest one (-15.7 LUFS integrated, ffmpeg ebur128, 2026-12-02), so
//              the radio level does not jump between a -6 LUFS club master and a -16 LUFS freestyle. A clip that is not
//              in the table still plays (title = its file name, trim 0.6).
// RadioSettings  Settings → AUDIO: RADIO on/off and RADIO VOLUME (0–10 steps) in PlayerPrefs "sunscar.radio.on" /
//              "sunscar.radio.volume". Cached in statics (RaceRadio reads them every frame). Other keys are untouched.
// RadioPlaylist  Fisher–Yates shuffle bag: every song once before any repeats; the next bag never opens with the song
//              that closed the last one, and a new race never opens with the song the last race opened with.
// Licences: only the iepmusic track (Pixabay Content License) may ship. The others are owner-supplied PROTOTYPE tracks
// (copyrighted, git-ignored in Resources/Music) and need a licence before any public build (docs/CREDITS.md).
using System;
using UnityEngine;

public enum RadioLicence { PrototypeOnly = 0, Pixabay = 1 }

public readonly struct RadioTrack
{
    public readonly string file, artist, title;
    public readonly RadioLicence licence;
    /// <summary>Linear gain that levels this song to the quietest one (≤ 1).</summary>
    public readonly float trim;

    public RadioTrack(string file, string artist, string title, RadioLicence licence, float trim)
    { this.file = file; this.artist = artist; this.title = title; this.licence = licence; this.trim = trim; }

    /// <summary>"Sane Wav — PANO" (no artist: the title alone).</summary>
    public string Display => string.IsNullOrEmpty(artist) ? title : artist + " — " + title;
    public bool Shippable => licence != RadioLicence.PrototypeOnly;
}

public static class RadioTracks
{
    /// <summary>Resources sub-folder the radio loads (Assets/SunscarRun/Resources/Music, git-ignored).</summary>
    public const string ResourcesFolder = "Music";
    /// <summary>Trim for a clip that is not in the table (unknown loudness: assume a loud master).</summary>
    public const float UnknownTrim = 0.6f;

    // trim = 10^((-15.7 - LUFS) / 20); measured LUFS in the comment.
    public static readonly RadioTrack[] All =
    {
        new RadioTrack("Sane-Wav-PANO", "Sane Wav", "PANO", RadioLicence.PrototypeOnly, 0.531f),                                         // -10.2
        new RadioTrack("Sane-Wav-Guta-Harare-Freestyle", "Sane Wav", "Guta Harare Freestyle", RadioLicence.PrototypeOnly, 1.000f),       // -15.7
        new RadioTrack("Sane-4MABABE-ft.-MuGaratia-Tocky-Vibes", "Sane ft. MuGaratia & Tocky Vibes", "4MABABE", RadioLicence.PrototypeOnly, 0.437f), // -8.5
        // ID3: title "Pullo (feat. Sane Wav & Holy Ten)", artist "Kayflow; Sane Wav; Holy Ten", album Nyamadrive 3.
        new RadioTrack("04-Pullo-feat.-Sane-Wav-Holy-Ten", "Kayflow ft. Sane Wav & Holy Ten", "Pullo", RadioLicence.PrototypeOnly, 0.343f), // -6.4
        // Owner brief: "Dhaza — Hulengende" (the file's ID3 tags have it the other way round).
        new RadioTrack("Hulengende-Dhaza", "Dhaza", "Hulengende", RadioLicence.PrototypeOnly, 0.684f),                                    // -12.4
        new RadioTrack("iepmusic-racing-racing-music-641797", "iepmusic", "Racing", RadioLicence.Pixabay, 0.750f),                        // -13.2
    };

    public static bool TryGet(string clipName, out RadioTrack track)
    {
        for (int i = 0; i < All.Length; i++)
            if (string.Equals(All[i].file, clipName, StringComparison.OrdinalIgnoreCase)) { track = All[i]; return true; }
        track = default;
        return false;
    }

    /// <summary>The table entry, or a stand-in for an unknown clip (title = file name).</summary>
    public static RadioTrack For(string clipName) =>
        TryGet(clipName, out var t) ? t : new RadioTrack(clipName, "", clipName, RadioLicence.PrototypeOnly, UnknownTrim);

    /// <summary>The now-playing card line: "♪ SANE WAV — PANO".</summary>
    public static string CardLine(in RadioTrack t) => "♪ " + t.Display.ToUpperInvariant();

    static string credits;
    /// <summary>Credits screen → MUSIC (one line per song, prototype tracks marked).</summary>
    public static string CreditsText
    {
        get
        {
            if (credits != null) return credits;
            var sb = new System.Text.StringBuilder("Race radio:");
            foreach (var t in All)
                sb.Append('\n').Append(t.Display).Append(t.Shippable ? " (Pixabay Content License)" : " (prototype only, not licensed for release)");
            return credits = sb.ToString();
        }
    }
}

public static class RadioSettings
{
    public const string Prefix = "sunscar.radio.";
    public const string OnKey = Prefix + "on", VolumeKey = Prefix + "volume";
    public const int Steps = 10;

    static bool loaded, on = true;
    static float volume = 1f;

    /// <summary>Raised after RADIO or RADIO VOLUME changes.</summary>
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { loaded = false; Changed = null; }

    static void Ensure()
    {
        if (loaded) return;
        loaded = true;
        on = PlayerPrefs.GetInt(OnKey, 1) != 0;
        volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
    }

    /// <summary>Re-read PlayerPrefs (tests restore keys behind the cache).</summary>
    public static void Reload() => loaded = false;

    public static bool On
    {
        get { Ensure(); return on; }
        set { Ensure(); on = value; PlayerPrefs.SetInt(OnKey, value ? 1 : 0); PlayerPrefs.Save(); Changed?.Invoke(); }
    }

    /// <summary>0..1 (1 = full radio level inside the MUSIC slider).</summary>
    public static float Volume01
    {
        get { Ensure(); return volume; }
        set { Ensure(); volume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(VolumeKey, volume); PlayerPrefs.Save(); Changed?.Invoke(); }
    }

    public static int VolumeSteps
    {
        get => Mathf.RoundToInt(Volume01 * Steps);
        set => Volume01 = Mathf.Clamp(value, 0, Steps) / (float)Steps;
    }
}

/// <summary>Shuffle bag over song indices 0..count-1. Plain C# (no UnityEngine), allocation-free after construction.</summary>
public sealed class RadioPlaylist
{
    readonly int[] order;
    readonly System.Random rng;
    int pos;

    public int Count => order.Length;
    /// <summary>The song playing now (-1 when empty).</summary>
    public int Current => order.Length > 0 ? order[pos] : -1;
    /// <summary>Songs handed out so far (tests).</summary>
    public int Served { get; private set; }

    /// <param name="avoidFirst">Index that must not open the bag (the last race's opener); -1 = none.</param>
    public RadioPlaylist(int count, int seed, int avoidFirst = -1)
    {
        order = new int[Math.Max(0, count)];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        rng = new System.Random(seed);
        Shuffle(avoidFirst);
        if (order.Length > 0) Served = 1;
    }

    /// <summary>Advances to the next song; a new bag starts once every song has played.</summary>
    public int Next()
    {
        if (order.Length == 0) return -1;
        if (++pos >= order.Length) { int last = order[order.Length - 1]; Shuffle(last); pos = 0; }
        Served++;
        return order[pos];
    }

    void Shuffle(int avoidFirst)
    {
        for (int i = order.Length - 1; i > 0; i--) { int j = rng.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
        if (order.Length > 1 && order[0] == avoidFirst)
        {
            int j = 1 + rng.Next(order.Length - 1);
            (order[0], order[j]) = (order[j], order[0]);
        }
    }
}
