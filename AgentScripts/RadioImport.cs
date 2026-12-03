// Race radio import settings (Editor, not game code). Run once after copying the songs into Resources/Music, and again
// whenever a song is added (a fresh import uses Unity's defaults: Decompress On Load, preloaded = ~40 MB of PCM each):
//   unity command script run --file AgentScripts/RadioImport.cs --entry RadioImport.Apply --timeout 600
//   unity command script run --file AgentScripts/RadioImport.cs --entry RadioImport.Check
// Every clip under Assets/SunscarRun/Resources/Music: Streaming, Vorbis quality 0.7, preload off, load in background,
// stereo kept, sample rate preserved, no per-platform overrides. Streaming keeps one small decode buffer per playing
// deck instead of whole songs in memory; Vorbis 0.7 keeps the six songs near 25 MB in the player.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class RadioImport
{
    public const string Dir = "Assets/SunscarRun/Resources/Music";
    const float Quality = 0.7f;
    static readonly string[] Platforms = { "Standalone", "iPhone", "Android", "WebGL" };

    static string[] Paths() => AssetDatabase.IsValidFolder(Dir)
        ? AssetDatabase.FindAssets("t:AudioClip", new[] { Dir }).Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p).ToArray()
        : new string[0];

    public static string Apply()
    {
        var paths = Paths();
        var done = new List<string>();
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var p in paths)
            {
                if (!(AssetImporter.GetAtPath(p) is AudioImporter ai)) continue;
                ai.forceToMono = false;
                ai.loadInBackground = true;
                foreach (var plat in Platforms) if (ai.ContainsSampleSettingsOverride(plat)) ai.ClearSampleSettingOverride(plat);
                var s = ai.defaultSampleSettings;
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = Quality;
                s.preloadAudioData = false;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                ai.defaultSampleSettings = s;
                ai.SaveAndReimport();
                done.Add(System.IO.Path.GetFileName(p));
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.Refresh();
        return "{\"check\":\"RadioImportApply\",\"pass\":" + (paths.Length == done.Count ? "true" : "false") +
               ",\"metrics\":{\"folder\":" + (AssetDatabase.IsValidFolder(Dir) ? "true" : "false") + ",\"clips\":" + done.Count +
               ",\"files\":\"" + string.Join(",", done).Replace("\"", "'") + "\"}}";
    }

    /// <summary>Pass = every clip in the folder has the radio settings and a RadioTracks entry (else it shows its file name).</summary>
    public static string Check()
    {
        var paths = Paths();
        var bad = new List<string>(); var unknown = new List<string>();
        foreach (var p in paths)
        {
            var ai = AssetImporter.GetAtPath(p) as AudioImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(p);
            if (!ai) { bad.Add(name + ":noimporter"); continue; }
            var s = ai.defaultSampleSettings;
            if (s.loadType != AudioClipLoadType.Streaming || s.compressionFormat != AudioCompressionFormat.Vorbis
                || Mathf.Abs(s.quality - Quality) > 0.01f || s.preloadAudioData || ai.forceToMono
                || Platforms.Any(ai.ContainsSampleSettingsOverride)) bad.Add(name);
            if (!RadioTracks.TryGet(name, out _)) unknown.Add(name);
        }
        bool pass = bad.Count == 0 && unknown.Count == 0;
        return "{\"check\":\"RadioImportCheck\",\"pass\":" + (pass ? "true" : "false") + ",\"metrics\":{\"clips\":" + paths.Length +
               ",\"wrongSettings\":\"" + string.Join(",", bad) + "\",\"notInTable\":\"" + string.Join(",", unknown) + "\"}}";
    }
}
