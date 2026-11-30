using UnityEngine;

// B01 (A001, A005): trim slots of the Sketchfab cars that render wrong in URP, fixed per instance with property blocks
// (no material copies, nothing saved). Called from CarGlass.Fix, so every car (race, AI, menu, garage) gets it.
//  - "GEN_Carbon*" (GT3 R diffuser / undertray): its base texture is a purple/blue map and the slot is metallic 1, so the
//    diffuser read bright purple in every chase frame. Now carbon black #1A1A1A, smoothness 0.4, non-metal.
//  - "GEN_Black" (roll cage, interior shell): white factor + metallic 1 + no texture = flat grey. Now satin black.
//  - "GEN_BlackPlastic_Shiny" (dash top) / "_Mat" (trims): their shared grunge atlas read dusty beige in the sun; tinted
//    down so the cockpit reads black/carbon with a satin dash.
public static class CarTrim
{
    static readonly int GltfBase = Shader.PropertyToID("baseColorFactor");
    static readonly int GltfTex = Shader.PropertyToID("baseColorTexture");
    static readonly int GltfMetal = Shader.PropertyToID("metallicFactor");
    static readonly int GltfRough = Shader.PropertyToID("roughnessFactor");
    static readonly int UrpBase = Shader.PropertyToID("_BaseColor");
    static readonly int UrpMetal = Shader.PropertyToID("_Metallic");
    static readonly int UrpSmooth = Shader.PropertyToID("_Smoothness");

    struct Look { public Color color; public float smooth; public bool dropTexture; }

    static bool Match(string n, out Look look)
    {
        look = default;
        if (n.StartsWith("GEN_Carbon")) { look = new Look { color = new Color(0.102f, 0.102f, 0.102f), smooth = 0.4f, dropTexture = true }; return true; }
        if (n == "GEN_Black" || n.StartsWith("GEN_Black ")) { look = new Look { color = new Color(0.075f, 0.075f, 0.08f), smooth = 0.35f }; return true; }
        if (n.StartsWith("GEN_BlackPlastic_Mat")) { look = new Look { color = new Color(0.16f, 0.16f, 0.17f), smooth = 0.3f }; return true; }
        if (n.StartsWith("GEN_BlackPlastic_Shiny")) { look = new Look { color = new Color(0.13f, 0.13f, 0.14f), smooth = 0.55f }; return true; }   // dash top
        return false;
    }

    public static void Fix(GameObject root)
    {
        if (!root) return;
        var mpb = new MaterialPropertyBlock();
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!mats[i] || !Match(mats[i].name, out var look)) continue;
                r.GetPropertyBlock(mpb, i);
                mpb.SetColor(GltfBase, look.color); mpb.SetColor(UrpBase, look.color);
                if (look.dropTexture && mats[i].HasProperty(GltfTex) && mats[i].GetTexture(GltfTex)) mpb.SetTexture(GltfTex, Texture2D.whiteTexture);
                mpb.SetFloat(GltfMetal, 0f); mpb.SetFloat(GltfRough, 1f - look.smooth);
                mpb.SetFloat(UrpMetal, 0f); mpb.SetFloat(UrpSmooth, look.smooth);
                r.SetPropertyBlock(mpb, i);
            }
        }
    }
}
