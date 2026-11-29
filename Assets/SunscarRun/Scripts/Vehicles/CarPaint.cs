using UnityEngine;

// Tints a car's body paint per instance without duplicating materials: every renderer slot
// whose material name contains "Carpaint" gets a MaterialPropertyBlock colour. (Property
// blocks aren't saved with the scene, so this re-applies on load.)
public class CarPaint : MonoBehaviour
{
    public Color color = Color.white;

    static readonly int GltfBase = Shader.PropertyToID("baseColorFactor"); // glTFast shader graph
    static readonly int UrpBase = Shader.PropertyToID("_BaseColor");

    void Awake() => Apply();
    void OnValidate() => Apply();

    public void Apply()
    {
        var mpb = new MaterialPropertyBlock();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!mats[i] || !mats[i].name.Contains("Carpaint")) continue;
                r.GetPropertyBlock(mpb, i);
                mpb.SetColor(GltfBase, color);
                mpb.SetColor(UrpBase, color);
                r.SetPropertyBlock(mpb, i);
            }
        }
    }
}
