using UnityEngine;

// Tints a car's body paint per instance without duplicating materials: every renderer slot
// whose material name contains one of `slots` (case-insensitive; default "Carpaint") gets a MaterialPropertyBlock colour. (Property
// blocks aren't saved with the scene, so this re-applies on load.)
public class CarPaint : MonoBehaviour
{
    public Color color = Color.white;
    [Tooltip("Material-name fragments (case-insensitive) of the body paint slots; set per car model by the builder")]
    public string[] slots = { "Carpaint" };
    [Tooltip("Solid paint: the paint slots' base texture (e.g. a factory livery) is swapped for plain white, so the colour reads " +
             "true instead of multiplying the livery (the GT3 R's dark livery turned every swatch navy). Player paint sets this.")]
    public bool solid;
    [Header("Finish (HD pass)")]
    [Tooltip("Gloss clear-coat look in URP Lit / glTFast: overrides the paint slots' smoothness and metallic per instance")]
    public bool finish = true;
    [Range(0f, 1f)] public float smoothness = 0.88f;   // 0.85-0.92 reads as clear coat under the reflection probes
    [Range(0f, 1f)] public float metallic = 0f;        // 0 solid paint; 0.5-0.7 metallic paint (no flake layer yet)
    [Header("Clear coat (B01, A003)")]
    [Tooltip("Race-light paint: deeper base (value down, saturation up) under a high-gloss coat with a little metallic, so a " +
             "swatch reads as lacquered paint, not chalk, under the HDRI sun. Overrides smoothness/metallic above when on.")]
    public bool clearCoat = true;
    [Range(0.5f, 1f)] public float coatValue = 0.72f;     // HSV value multiplier on the swatch
    [Range(1f, 1.5f)] public float coatSaturation = 1.15f;
    [Range(0f, 1f)] public float coatSmoothness = 0.93f;
    [Range(0f, 1f)] public float coatMetallic = 0.35f;
    [Header("Clear-coat lobe (B15, A003)")]
    [Tooltip("In Play / the build, swap each paint slot for an instance of Resources/CarPaintCoat (URP Complex Lit with the clear-coat " +
             "lobe): a sharp sky reflection on top of a satin metallic base, so a sunlit swatch keeps its colour and still shows a highlight.")]
    public bool coatLobe = true;
    [Range(0f, 1f)] public float coatBaseSmoothness = 0.62f;   // base layer under the coat (the coat itself is 0.96 in the material)

    static readonly int GltfBase = Shader.PropertyToID("baseColorFactor"); // glTFast shader graph
    static readonly int UrpBase = Shader.PropertyToID("_BaseColor");
    static readonly int GltfTex = Shader.PropertyToID("baseColorTexture");
    static readonly int UrpTex = Shader.PropertyToID("_BaseMap");
    static readonly int GltfMetal = Shader.PropertyToID("metallicFactor");
    static readonly int GltfRough = Shader.PropertyToID("roughnessFactor");
    static readonly int GltfMr = Shader.PropertyToID("metallicRoughnessTexture");
    static readonly int UrpMetal = Shader.PropertyToID("_Metallic");
    static readonly int UrpSmooth = Shader.PropertyToID("_Smoothness");

    void Awake() { CarGlass.Fix(gameObject); Apply(); }

    static Material coatTemplate; static bool coatLoaded;
    static readonly System.Collections.Generic.Dictionary<Material, Material> coats = new System.Collections.Generic.Dictionary<Material, Material>();
    // Paint slot -> clear-coat instance (one per source material; the livery texture is kept for non-solid AI paint).
    static Material Coat(Material src)
    {
        if (!coatLoaded) { coatTemplate = Resources.Load<Material>("CarPaintCoat"); coatLoaded = true; }
        if (!coatTemplate || !src) return src;
        if (coats.TryGetValue(src, out var m) && m) return m;
        m = new Material(coatTemplate) { name = src.name + " (coat)" };
        Texture t = src.HasProperty(GltfTex) ? src.GetTexture(GltfTex) : src.HasProperty(UrpTex) ? src.GetTexture(UrpTex) : null;
        if (t) m.SetTexture(UrpTex, t);
        coats[src] = m;
        return m;
    }
    void OnValidate() => Apply();

    bool IsPaint(string n)
    {
        if (slots == null) return false;
        foreach (var s in slots)
            if (!string.IsNullOrEmpty(s) && n.IndexOf(s, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    /// <summary>The colour the paint slots actually get for swatch `swatch` (clear coat deepens it).</summary>
    public Color RenderColor(Color swatch)
    {
        if (!clearCoat) return swatch;
        Color.RGBToHSV(swatch, out float h, out float sat, out float val);
        var c = Color.HSVToRGB(h, Mathf.Clamp01(sat * coatSaturation), val * coatValue); c.a = swatch.a;
        return c;
    }

    public void Apply()
    {
        var mpb = new MaterialPropertyBlock();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            if (coatLobe && clearCoat && Application.isPlaying)
            {
                bool swapped = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] && IsPaint(mats[i].name) && !mats[i].name.EndsWith(" (coat)")) { var c2 = Coat(mats[i]); if (c2 != mats[i]) { mats[i] = c2; swapped = true; } }
                if (swapped) r.sharedMaterials = mats;
            }
            for (int i = 0; i < mats.Length; i++)
            {
                if (!mats[i] || !IsPaint(mats[i].name)) continue;
                r.GetPropertyBlock(mpb, i);
                Color c = RenderColor(color);
                mpb.SetColor(GltfBase, c);
                mpb.SetColor(UrpBase, c);
                if (solid)
                {
                    if (mats[i].HasProperty(GltfTex) && mats[i].GetTexture(GltfTex)) mpb.SetTexture(GltfTex, Texture2D.whiteTexture);
                    if (mats[i].HasProperty(UrpTex) && mats[i].GetTexture(UrpTex)) mpb.SetTexture(UrpTex, Texture2D.whiteTexture);
                    if (finish && mats[i].HasProperty(GltfMr) && mats[i].GetTexture(GltfMr)) mpb.SetTexture(GltfMr, Texture2D.whiteTexture);
                }
                if (finish)
                {
                    // glTFast: roughness = factor x texture G; URP Lit: smoothness (no metallic map on the paint slots)
                    float sm = clearCoat ? coatSmoothness : smoothness, me = clearCoat ? coatMetallic : metallic;
                    mpb.SetFloat(GltfMetal, me); mpb.SetFloat(GltfRough, 1f - sm);
                    mpb.SetFloat(UrpMetal, me); mpb.SetFloat(UrpSmooth, mats[i].name.EndsWith(" (coat)") ? coatBaseSmoothness : sm);
                }
                r.SetPropertyBlock(mpb, i);
            }
        }
    }
}
