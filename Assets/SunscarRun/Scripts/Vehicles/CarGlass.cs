using UnityEngine;

// R-D: the Sketchfab car glass comes in as glTFast materials that URP renders frosty/white (GT3 R: opaque textured
// "GEN_Car_Glass"; others: white low-alpha BLEND / KHR transmission). Swap every window-glass slot for one shared
// URP Lit transparent glass: dark tint, high smoothness. Called from CarController.Awake and CarPaint.Awake (menu cars).
public static class CarGlass
{
    static Material shared;

    static bool IsGlass(string n)
    {
        n = n.ToLowerInvariant();
        if (n.Contains("light") || n.Contains("mirror")) return false;   // lamp lenses / mirrors keep their look
        return n == "glass" || n == "windows" || n == "windshield" || n.Contains("car_glass") || n.EndsWith("glass_01");
    }

    static Material Mat()
    {
        if (shared) return shared;
        shared = Resources.Load<Material>("CarGlass");
        if (shared) return shared;
        shared = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "CarGlass (runtime)" };
        shared.SetFloat("_Surface", 1f); shared.SetFloat("_Blend", 0f);
        shared.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        shared.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        shared.SetFloat("_ZWrite", 0f); shared.SetFloat("_Cull", 0f);
        shared.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        shared.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        shared.SetColor("_BaseColor", new Color(0.035f, 0.045f, 0.055f, 0.62f));
        shared.SetFloat("_Smoothness", 0.95f); shared.SetFloat("_Metallic", 0f);
        return shared;
    }

    public static void Fix(GameObject root)
    {
        if (!root) return;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials; bool changed = false;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] && mats[i] != shared && IsGlass(mats[i].name)) { mats[i] = Mat(); changed = true; }
            if (changed) r.sharedMaterials = mats;
        }
    }
}
