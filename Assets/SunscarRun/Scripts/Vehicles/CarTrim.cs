using System.Collections.Generic;
using UnityEngine;

// B01 (A001, A005) + RW1a (P012): trim slots of the Sketchfab cars that render wrong in URP.
// RW1a: B01 fixed these with per-instance MaterialPropertyBlocks. That held in the Editor, but in the built app the GT3 R
// diffuser still rendered its lavender carbon-weave NORMAL map as base colour (owner, garage, Nov 30). Now the slots are
// SWAPPED for real materials (the way CarGlass does, which is proven in the build): no property blocks.
//  - "GEN_Carbon*" (GT3 R diffuser / undertray / wing parts): the glb has the weave normal map in the base-colour slot.
//    Swapped for Resources/CarCarbon (URP Lit near-black glossy carbon, weave in the normal slot; made by
//    BuildScene.EnsureCarCarbon, which also swaps it at build time).
//  - "GEN_Black" (roll cage, interior shell): white factor + metallic 1 + no texture = flat grey. Now satin black.
//  - "GEN_BlackPlastic_Shiny" (dash top) / "_Mat" (trims): their shared grunge atlas read dusty beige in the sun; tinted
//    down so the cockpit reads black/carbon with a satin dash.
// B15: brand-logo meshes the textures cannot de-badge are switched off here (scenes built before B15 get it too).
// Called from CarGlass.Fix, so every car (race, AI, menu, garage) gets it.
public static class CarTrim
{
    static readonly int GltfBase = Shader.PropertyToID("baseColorFactor");
    static readonly int GltfMetal = Shader.PropertyToID("metallicFactor");
    static readonly int GltfRough = Shader.PropertyToID("roughnessFactor");
    static readonly int UrpBase = Shader.PropertyToID("_BaseColor");
    static readonly int UrpMetal = Shader.PropertyToID("_Metallic");
    static readonly int UrpSmooth = Shader.PropertyToID("_Smoothness");

    struct Look { public Color color; public float smooth; public bool carbon, matteCarbon; }
    static readonly Dictionary<Material, Material> swaps = new Dictionary<Material, Material>();
    static Material carbon, matteCarbon;

    static bool Match(string n, out Look look)
    {
        look = default;
        if (n.StartsWith("GEN_Carbon")) { look = new Look { carbon = true }; return true; }
        if (n == "GEN_Black" || n.StartsWith("GEN_Black ")) { look = new Look { color = new Color(0.075f, 0.075f, 0.08f), smooth = 0.35f }; return true; }
        // B15 (A005): the satin dash top mirrored the sky into a pale grey slab in the cockpit cam; now a matte, darker
        // suede-black dash and trims (the carbon parts stay glossy).
        if (n.StartsWith("GEN_BlackPlastic_Mat")) { look = new Look { color = new Color(0.085f, 0.085f, 0.09f), smooth = 0.22f }; return true; }
        // B16 (A005): dash top → matte carbon weave (CarCarbon's weave normal, low gloss so it does not mirror the sky)
        if (n.StartsWith("GEN_BlackPlastic_Shiny")) { look = new Look { matteCarbon = true, color = new Color(0.05f, 0.05f, 0.055f), smooth = 0.3f }; return true; }   // dash top
        return false;
    }

    static Material Carbon()
    {
        if (carbon) return carbon;
        carbon = Resources.Load<Material>("CarCarbon");
        if (carbon) return carbon;
        carbon = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "CarCarbon (runtime)" };
        carbon.SetColor(UrpBase, new Color(0.028f, 0.028f, 0.032f, 1f)); carbon.SetFloat(UrpMetal, 0.15f); carbon.SetFloat(UrpSmooth, 0.86f);
        return carbon;
    }

    static Material Swap(Material src, Look look)
    {
        if (look.carbon) return Carbon();
        if (look.matteCarbon)
        {
            if (matteCarbon) return matteCarbon;
            matteCarbon = new Material(Carbon()) { name = "CarCarbon Matte (trim)" };
            matteCarbon.SetColor(UrpBase, look.color); matteCarbon.SetFloat(UrpSmooth, look.smooth);
            var tex = matteCarbon.GetTexture("_BumpMap");
            if (tex) { matteCarbon.SetTextureScale("_BaseMap", new Vector2(16f, 16f)); matteCarbon.SetFloat("_BumpScale", 0.45f); }
            return matteCarbon;
        }
        if (swaps.TryGetValue(src, out var m) && m) return m;
        m = new Material(src) { name = src.name + " (trim)" };   // " (trim)" keeps Match from running twice (and CarPaint slot names intact)
        if (m.HasProperty(GltfBase)) m.SetColor(GltfBase, look.color);
        if (m.HasProperty(UrpBase)) m.SetColor(UrpBase, look.color);
        if (m.HasProperty(GltfMetal)) m.SetFloat(GltfMetal, 0f);
        if (m.HasProperty(GltfRough)) m.SetFloat(GltfRough, 1f - look.smooth);
        if (m.HasProperty(UrpMetal)) m.SetFloat(UrpMetal, 0f);
        if (m.HasProperty(UrpSmooth)) m.SetFloat(UrpSmooth, look.smooth);
        swaps[src] = m;
        return m;
    }

    public static void Fix(GameObject root)
    {
        if (!root) return;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            if (r.name.Contains("Engine_Logo")) { r.enabled = false; continue; }   // B15: the hyper car's maker logo mesh
            var mats = r.sharedMaterials; bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!mats[i] || mats[i].name.EndsWith(" (trim)") || !Match(mats[i].name, out var look)) continue;
                mats[i] = Swap(mats[i], look); changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }
}
