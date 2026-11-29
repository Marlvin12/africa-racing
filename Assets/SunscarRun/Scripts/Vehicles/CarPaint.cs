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

    static readonly int GltfBase = Shader.PropertyToID("baseColorFactor"); // glTFast shader graph
    static readonly int UrpBase = Shader.PropertyToID("_BaseColor");
    static readonly int GltfTex = Shader.PropertyToID("baseColorTexture");
    static readonly int UrpTex = Shader.PropertyToID("_BaseMap");

    void Awake() { CarGlass.Fix(gameObject); Apply(); }
    void OnValidate() => Apply();

    bool IsPaint(string n)
    {
        if (slots == null) return false;
        foreach (var s in slots)
            if (!string.IsNullOrEmpty(s) && n.IndexOf(s, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    public void Apply()
    {
        var mpb = new MaterialPropertyBlock();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!mats[i] || !IsPaint(mats[i].name)) continue;
                r.GetPropertyBlock(mpb, i);
                mpb.SetColor(GltfBase, color);
                mpb.SetColor(UrpBase, color);
                if (solid)
                {
                    if (mats[i].HasProperty(GltfTex) && mats[i].GetTexture(GltfTex)) mpb.SetTexture(GltfTex, Texture2D.whiteTexture);
                    if (mats[i].HasProperty(UrpTex) && mats[i].GetTexture(UrpTex)) mpb.SetTexture(UrpTex, Texture2D.whiteTexture);
                }
                r.SetPropertyBlock(mpb, i);
            }
        }
    }
}
