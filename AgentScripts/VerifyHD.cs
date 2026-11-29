// HD visuals acceptance checks (docs/HD_VISUALS_PLAN.md §6, D9). Run, e.g.
//   unity command script run --file AgentScripts/VerifyHD.cs --entry VerifyHD.Settings --timeout 120
//   (open a track scene)  ... --entry VerifyHD.Scene        (Edit mode)
//   (Play mode, race running) ... --entry VerifyHD.Paint
// Every entry returns JSON {"check":..., "pass":bool, "metrics":{...}} like Verify.cs. Not game code.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class VerifyHD
{
    static string F(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("0.####", CultureInfo.InvariantCulture);
    class Json
    {
        readonly List<string> kv = new List<string>();
        public Json Add(string k, float v) { kv.Add($"\"{k}\":{F(v)}"); return this; }
        public Json Add(string k, int v) { kv.Add($"\"{k}\":{v}"); return this; }
        public Json Add(string k, bool v) { kv.Add($"\"{k}\":{(v ? "true" : "false")}"); return this; }
        public Json Add(string k, string v) { kv.Add($"\"{k}\":\"{(v ?? "").Replace("\"", "'")}\""); return this; }
        public override string ToString() => "{" + string.Join(",", kv) + "}";
    }
    static string Result(string check, bool pass, Json m) => "{\"check\":\"" + check + "\",\"pass\":" + (pass ? "true" : "false") + ",\"metrics\":" + m + "}";

    // Player + URP + quality settings (plan §1–2).
    public static string Settings()
    {
        var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        bool player = PlayerSettings.defaultScreenWidth == 1920 && PlayerSettings.defaultScreenHeight == 1080 && PlayerSettings.resizableWindow
                      && PlayerSettings.defaultIsNativeResolution && PlayerSettings.macRetinaSupport;
        bool urp = rp && rp.msaaSampleCount >= 2 && rp.mainLightShadowmapResolution >= 4096 && rp.shadowCascadeCount == 4 && rp.supportsHDR
                   && Mathf.Approximately(rp.renderScale, 1f) && rp.supportsSoftShadows;
        bool aniso = QualitySettings.anisotropicFiltering == AnisotropicFiltering.ForceEnable;
        var m = new Json().Add("w", PlayerSettings.defaultScreenWidth).Add("h", PlayerSettings.defaultScreenHeight).Add("resizable", PlayerSettings.resizableWindow)
            .Add("msaa", rp ? rp.msaaSampleCount : 0).Add("shadowRes", rp ? rp.mainLightShadowmapResolution : 0).Add("cascades", rp ? rp.shadowCascadeCount : 0)
            .Add("renderScale", rp ? rp.renderScale : 0f).Add("aniso", aniso);
        return Result("HD.Settings", player && urp && aniso, m);
    }

    // Open track scene, Edit mode: sky, ambient, probes, PBR materials, tangents.
    public static string Scene()
    {
        var sky = RenderSettings.skybox;
        bool panoramic = sky && sky.shader && sky.shader.name == "Skybox/Panoramic" && sky.GetTexture("_MainTex");
        bool ambientSky = RenderSettings.ambientMode == AmbientMode.Skybox;
        var sh = RenderSettings.ambientProbe; float shDc = 0f;
        for (int c = 0; c < 3; c++) shDc += Mathf.Abs(sh[c, 0]);
        bool ambientBaked = shDc > 0.02f;                                // a black probe = environment never baked

        // the sky's sun direction vs the light (same mapping as HDVisuals.SkyRotation; sunU ~0.60 for every chosen HDRI)
        float sunErr = -1f;
        var sun = RenderSettings.sun;
        if (panoramic && sun)
        {
            float rot = sky.GetFloat("_Rotation"), phi = (0.5f - 0.6f) * 360f + rot;
            var light = -sun.transform.forward;
            float psi = Mathf.Atan2(light.z, light.x) * Mathf.Rad2Deg;
            sunErr = Mathf.Abs(Mathf.DeltaAngle(psi, phi));
        }

        var probes = Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
        int baked = probes.Count(p => p.mode == ReflectionProbeMode.Baked && p.bakedTexture);
        var tp = Object.FindAnyObjectByType<TrackPath>();
        int want = tp ? Mathf.Max(4, Mathf.CeilToInt(tp.Length / 130f)) : 4;

        int hdMats = 0, missingTangents = 0, noNormalKw = 0;
        var seen = new HashSet<Material>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            var mf = r.GetComponent<MeshFilter>();
            foreach (var mat in r.sharedMaterials)
            {
                if (!mat || !UsesHD(mat)) continue;
                if (seen.Add(mat))
                {
                    hdMats++;
                    if (!mat.IsKeywordEnabled("_NORMALMAP") && !mat.IsKeywordEnabled("_DETAIL_MULX2") && !mat.IsKeywordEnabled("_DETAIL_SCALED")) noNormalKw++;
                }
                if (mf && mf.sharedMesh && (mf.sharedMesh.tangents == null || mf.sharedMesh.tangents.Length != mf.sharedMesh.vertexCount)) missingTangents++;
            }
        }
        bool pass = panoramic && ambientSky && ambientBaked && sunErr >= 0f && sunErr < 3f && baked >= want && hdMats >= 3 && missingTangents == 0 && noNormalKw == 0;
        var m = new Json().Add("panoramic", panoramic).Add("ambientSkybox", ambientSky).Add("ambientSH", shDc).Add("sunAzimuthErrDeg", sunErr)
            .Add("probesBaked", baked).Add("probesWanted", want).Add("hdMaterials", hdMats).Add("renderersMissingTangents", missingTangents).Add("hdMatsNoNormalKw", noNormalKw)
            .Add("skybox", sky ? sky.name : "none");
        return Result("HD.Scene", pass, m);
    }

    static bool UsesHD(Material m)
    {
        foreach (var p in new[] { "_BaseMap", "_DetailAlbedoMap" })
            if (m.HasProperty(p) && m.GetTexture(p) && AssetDatabase.GetAssetPath(m.GetTexture(p)).StartsWith("Assets/SunscarRun/Art/Textures")) return true;
        return false;
    }

    // Play mode: every CarPaint has the finish on, and the property block carries the gloss (MPB survives, menu swatches too).
    public static string Paint()
    {
        if (!Application.isPlaying) return Result("HD.Paint", false, new Json().Add("error", "needs Play mode"));
        var paints = Object.FindObjectsByType<CarPaint>(FindObjectsSortMode.None);
        int ok = 0, slots = 0; var mpb = new MaterialPropertyBlock();
        foreach (var cp in paints)
        {
            bool good = true;
            foreach (var r in cp.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i] || cp.slots == null || !cp.slots.Any(s => !string.IsNullOrEmpty(s) && mats[i].name.IndexOf(s, System.StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                    slots++;
                    r.GetPropertyBlock(mpb, i);
                    if (mpb.GetFloat("_Smoothness") < 0.85f && mpb.GetFloat("roughnessFactor") > 0.15f) good = false;
                }
            }
            if (good) ok++;
        }
        return Result("HD.Paint", paints.Length > 0 && ok == paints.Length && slots > 0, new Json().Add("cars", paints.Length).Add("ok", ok).Add("paintSlots", slots));
    }
}
