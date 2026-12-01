// D2 UI asset builder (docs/UI_POLISH_PLAN.md §7). Run from the CLI:
//   unity command script run --file AgentScripts/BuildUI.cs --entry BuildUI.Import
// Sets import settings for the UI sprites (icons, input glyphs), UI sounds and garage samples, and generates the
// TMP SDF font assets (dynamic, sampling 90, padding 9, SDFAA) next to the Barlow TTFs in Resources/UI/Fonts.
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

public static class BuildUI
{
    const string Root = "Assets/SunscarRun/Resources/UI";
    static readonly string[] Fonts = { "BarlowCondensed-ExtraBoldItalic", "BarlowCondensed-BoldItalic", "BarlowCondensed-SemiBoldItalic", "BarlowCondensed-Bold", "Barlow-Medium" };

    public static string Import()
    {
        var log = new StringBuilder();
        int sprites = 0, sounds = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var dir in new[] { Root + "/Icons", Root + "/Input" })
                foreach (var f in Directory.GetFiles(dir, "*.png", SearchOption.AllDirectories))
                {
                    var ti = AssetImporter.GetAtPath(f.Replace('\\', '/')) as TextureImporter;
                    if (!ti) continue;
                    ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
                    ti.mipmapEnabled = true; ti.alphaIsTransparency = true; ti.maxTextureSize = 256;
                    ti.textureCompression = TextureImporterCompression.Uncompressed; ti.wrapMode = TextureWrapMode.Clamp;
                    ti.SaveAndReimport(); sprites++;
                }
            foreach (var dir in new[] { Root + "/Sfx", Root + "/Engine" })
                foreach (var f in Directory.GetFiles(dir))
                {
                    if (f.EndsWith(".meta")) continue;
                    var ai = AssetImporter.GetAtPath(f.Replace('\\', '/')) as AudioImporter;
                    if (!ai) continue;
                    ai.forceToMono = true;
                    var s = ai.defaultSampleSettings;
                    bool sting = Path.GetFileName(f).StartsWith("sting") || dir.EndsWith("Engine");
                    s.loadType = sting ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                    s.compressionFormat = sting ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
                    s.quality = 0.7f; s.preloadAudioData = true;
                    ai.defaultSampleSettings = s;
                    ai.SaveAndReimport(); sounds++;
                }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        log.AppendLine($"sprites {sprites}, sounds {sounds}");

        foreach (var name in Fonts)
        {
            string ttfPath = $"{Root}/Fonts/{name}.ttf", faPath = $"{Root}/Fonts/{name} SDF.asset";
            var font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (!font) { log.AppendLine("missing " + ttfPath); continue; }
            AssetDatabase.DeleteAsset(faPath);
            var fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = name + " SDF";
            AssetDatabase.CreateAsset(fa, faPath);
            fa.atlasTextures[0].name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            fa.material.name = name + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            // pre-warm the glyphs every screen uses so the first frame doesn't stall
            fa.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,:;!?+-–—/·%()'\"#&*<>_@");
            EditorUtility.SetDirty(fa);
            log.AppendLine("font " + faPath);
        }
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    /// <summary>Glyph check: the five fonts load and are not the TMP default.</summary>
    public static string CheckFonts()
    {
        var sb = new StringBuilder();
        foreach (var n in Fonts)
        {
            var fa = Resources.Load<TMP_FontAsset>("UI/Fonts/" + n + " SDF");
            sb.Append(n).Append(fa ? " ok " : " MISSING ").Append(fa ? fa.characterTable.Count.ToString() : "").Append('\n');
        }
        return sb.ToString();
    }
    // Track thumbnails (plan §7): Resources/UI/TrackMaps/<id>.png (512 px white minimap, MinimapView.BakeTexture) and
    // Resources/UI/TrackShots/<id>.png (800x450 hero frame from behind/above the grid, rendered by an editor camera).
    static readonly string[,] Tracks = { { "mbare", "MbareStreet" }, { "savanna", "SavannaCircuit" }, { "vicfalls", "VictoriaFalls" }, { "capetown", "CapeTown" } };

    // B18a (A131): the TrackShots are now chase frames captured in Play from the current scenery (savanna d 60, mbare d 1250,
    // vicfalls d 1900, capetown d 600; HUD off, 1600x900 -> 800x450) because an Edit-mode render misses runtime dressing.
    // BakeTracks therefore re-bakes only the maps unless shots = true.
    public static string BakeTracks(bool shots = false)
    {
        var log = new StringBuilder();
        Directory.CreateDirectory(Root + "/TrackMaps"); Directory.CreateDirectory(Root + "/TrackShots");
        for (int i = 0; i < Tracks.GetLength(0); i++)
        {
            string id = Tracks[i, 0], scene = "Assets/SunscarRun/Scenes/" + Tracks[i, 1] + ".unity";
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scene, UnityEditor.SceneManagement.OpenSceneMode.Single);
            var path = Object.FindFirstObjectByType<TrackPath>();
            if (!path || path.points.Length < 2) { log.AppendLine(id + ": no TrackPath"); continue; }
            var map = MinimapView.BakeTexture(path.points, 512, out _, 10f, 18f);
            File.WriteAllBytes($"{Root}/TrackMaps/{id}.png", map.EncodeToPNG());
            if (!shots) { log.AppendLine($"{id}: map"); continue; }
            // hero frame: 14 m behind + 6 m above the grid's lead car (the player car), looking 40 m down the road
            var rm = Object.FindFirstObjectByType<RaceManager>();
            Transform car = rm && rm.car ? rm.car.transform : null;
            Vector3 p0 = car ? car.position : path.points[0], fwd = car ? car.forward : (path.points[1] - path.points[0]).normalized;
            var camGo = new GameObject("Shot Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 52f; cam.nearClipPlane = 0.2f; cam.farClipPlane = 4000f;
            var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            data.renderPostProcessing = true; data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camGo.transform.position = p0 - fwd * 9f + Vector3.up * 3.2f + Vector3.Cross(Vector3.up, fwd) * 2.5f;
            camGo.transform.LookAt(p0 + fwd * 30f + Vector3.up * 0.5f);
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.Render();
            var big = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            RenderTexture.active = rt; big.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); big.Apply(); RenderTexture.active = null;
            // 2x box downsample -> 800x450 (cheap supersampling)
            var shot = new Texture2D(800, 450, TextureFormat.RGB24, false);
            var src = big.GetPixels(); var dst = new Color[800 * 450];
            for (int y = 0; y < 450; y++) for (int x = 0; x < 800; x++)
                dst[y * 800 + x] = (src[(2 * y) * 1600 + 2 * x] + src[(2 * y) * 1600 + 2 * x + 1] + src[(2 * y + 1) * 1600 + 2 * x] + src[(2 * y + 1) * 1600 + 2 * x + 1]) * 0.25f;
            shot.SetPixels(dst); shot.Apply();
            File.WriteAllBytes($"{Root}/TrackShots/{id}.jpg", shot.EncodeToJPG(88));
            cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(camGo);
            log.AppendLine($"{id}: map + shot ({path.points.Length} pts)");
        }
        AssetDatabase.Refresh();
        foreach (var dir in new[] { Root + "/TrackMaps", Root + "/TrackShots" })
            foreach (var f in Directory.GetFiles(dir))
            {
                if (f.EndsWith(".meta")) continue;
                var ti = AssetImporter.GetAtPath(f.Replace('\\', '/')) as TextureImporter;
                if (!ti) continue;
                ti.textureType = TextureImporterType.Default; ti.mipmapEnabled = false; ti.wrapMode = TextureWrapMode.Clamp;
                ti.alphaIsTransparency = dir.EndsWith("TrackMaps"); ti.maxTextureSize = 1024; ti.npotScale = TextureImporterNPOTScale.None;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/SunscarRun/Scenes/MainMenu.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
        return log.ToString();
    }
}
