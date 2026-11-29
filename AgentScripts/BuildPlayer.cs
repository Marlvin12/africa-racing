// Player builder for africa_racing (T15). Run from the CLI while the Editor holds the project:
//   unity command script run --file AgentScripts/BuildPlayer.cs --entry BuildPlayer.Mac --timeout 1500
// Builds the enabled EditorBuildSettings scenes to Builds/SunscarRun.app (StandaloneOSX) and returns
// the BuildReport summary as JSON. Builds/ is gitignored.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildPlayer
{
    const string Output = "Builds/SunscarRun.app";

    public static string Mac()
    {
        if (PlayerSettings.productName != "Sunscar Run") PlayerSettings.productName = "Sunscar Run";
        if (PlayerSettings.companyName == "DefaultCompany") PlayerSettings.companyName = "Sunscar Run";

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
        var opts = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Output,
            target = BuildTarget.StandaloneOSX,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        var s = report.summary;
        var msgs = report.steps.SelectMany(st => st.messages).ToArray();
        int errors = msgs.Count(m => m.type == LogType.Error || m.type == LogType.Exception);
        int warnings = msgs.Count(m => m.type == LogType.Warning);
        var firstErrors = msgs.Where(m => m.type == LogType.Error || m.type == LogType.Exception)
            .Take(5).Select(m => "\"" + m.content.Replace("\\", "/").Replace("\"", "'").Replace("\n", " ") + "\"");
        return "{\"result\":\"" + s.result + "\",\"totalSizeMB\":" + (s.totalSize / 1048576.0).ToString("F1") +
               ",\"durationSec\":" + s.totalTime.TotalSeconds.ToString("F1") +
               ",\"errors\":" + errors + ",\"warnings\":" + warnings +
               ",\"summaryErrors\":" + s.totalErrors + ",\"summaryWarnings\":" + s.totalWarnings +
               ",\"scenes\":[" + string.Join(",", scenes.Select(x => "\"" + x + "\"")) + "]" +
               ",\"output\":\"" + s.outputPath + "\",\"firstErrors\":[" + string.Join(",", firstErrors) + "]}";
    }
}
