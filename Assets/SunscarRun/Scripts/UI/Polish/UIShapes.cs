// UIShapes — procedural sprites (made once, cached) + the slant mesh effect + the glass panel builder.
// No art files needed: rounded 9-slice plate, ring (for radial gauges / level ring), soft glow, horizontal gradient,
// keycap. Every sprite is white; tint with Image.color.
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class UIShapes
{
    static Sprite rounded, ring, ringThin, glow, gradH, gradV, keycap;

    static Texture2D Tex(int w, int h, string name)
    {
        return new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
    }

    /// <summary>64x64 rounded rect (radius 12 px) with a 16 px 9-slice border. Use Image.type = Sliced and pixelsPerUnitMultiplier
    /// to change the visual radius (2 -> 6 px corners).</summary>
    public static Sprite Rounded()
    {
        if (rounded) return rounded;
        const int n = 64; const float r = 12f;
        var tex = Tex(n, n, "UI Rounded");
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, r, n - r), cy = Mathf.Clamp(y + 0.5f, r, n - r);
                float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                px[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01(r - d + 0.5f));
            }
        tex.SetPixels(px); tex.Apply(false, true);
        rounded = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(16, 16, 16, 16));
        rounded.name = "UI Rounded";
        return rounded;
    }

    /// <summary>256 px annulus (outer radius 128, thickness <paramref name="thick"/> px), anti-aliased. Use with
    /// Image.type = Filled / Radial360 for arcs (speedo, tach, level ring, nitro ring).</summary>
    public static Sprite Ring(bool thin = false)
    {
        if (!thin && ring) return ring;
        if (thin && ringThin) return ringThin;
        const int n = 256; float thick = thin ? 6f : 18f;
        var tex = Tex(n, n, thin ? "UI Ring Thin" : "UI Ring");
        var px = new Color[n * n];
        float ro = n * 0.5f - 1f, ri = ro - thick;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - n * 0.5f) * (x + 0.5f - n * 0.5f) + (y + 0.5f - n * 0.5f) * (y + 0.5f - n * 0.5f));
                float a = Mathf.Clamp01(ro - d + 0.5f) * Mathf.Clamp01(d - ri + 0.5f);
                px[y * n + x] = new Color(1, 1, 1, a);
            }
        tex.SetPixels(px); tex.Apply(false, true);
        var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        s.name = tex.name;
        if (thin) ringThin = s; else ring = s;
        return s;
    }

    /// <summary>128 px radial falloff (1 - d)^2: soft glow behind the selected tile, platform bloom fake, minimap player halo.</summary>
    public static Sprite Glow()
    {
        if (glow) return glow;
        const int n = 128;
        var tex = Tex(n, n, "UI Glow");
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f));
                float a = (1f - d); a *= a;
                px[y * n + x] = new Color(1, 1, 1, a);
            }
        tex.SetPixels(px); tex.Apply(false, true);
        glow = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        glow.name = "UI Glow";
        return glow;
    }

    /// <summary>Alpha gradient 1 -> 0 left to right (horizontal) or bottom to top (vertical). Used for the left-edge
    /// vignette behind menus and the bottom fade behind the key-hint bar.</summary>
    public static Sprite Gradient(bool vertical)
    {
        if (!vertical && gradH) return gradH;
        if (vertical && gradV) return gradV;
        const int n = 256;
        var tex = vertical ? Tex(1, n, "UI GradV") : Tex(n, 1, "UI GradH");
        var px = new Color[n];
        for (int i = 0; i < n; i++) { float k = 1f - i / (n - 1f); px[i] = new Color(1, 1, 1, k * k * (3f - 2f * k)); }
        tex.SetPixels(px); tex.Apply(false, true);
        var s = Sprite.Create(tex, vertical ? new Rect(0, 0, 1, n) : new Rect(0, 0, n, 1), new Vector2(0.5f, 0.5f), 100f);
        s.name = tex.name;
        if (vertical) gradV = s; else gradH = s;
        return s;
    }

    /// <summary>Keycap: rounded plate with a 2 px darker bottom lip (sliced). Tint white at 0.12 for the NFS-style chip.</summary>
    public static Sprite Keycap()
    {
        if (keycap) return keycap;
        const int n = 48; const float r = 8f;
        var tex = Tex(n, n, "UI Keycap");
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, r, n - r), cy = Mathf.Clamp(y + 0.5f, r, n - r);
                float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                float a = Mathf.Clamp01(r - d + 0.5f);
                float shade = y < 4 ? 0.55f : 1f;              // bottom lip
                px[y * n + x] = new Color(shade, shade, shade, a);
            }
        tex.SetPixels(px); tex.Apply(false, true);
        keycap = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(12, 12, 12, 12));
        keycap.name = "UI Keycap";
        return keycap;
    }

    // ================= builders =================

    public static RectTransform RT(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    public static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
    }

    public static Image Img(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Sprite sprite = null, bool sliced = false)
    {
        var rt = RT(parent, name, anchor, pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite; img.color = color; img.raycastTarget = false;
        if (sliced && sprite) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 2f; }
        return img;
    }

    public static TMP_Text Text(Transform parent, string text, UITheme.Role role, TextAlignmentOptions align, Color? color = null)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        Stretch(rt);
        var t = go.GetComponent<TextMeshProUGUI>();
        t.text = text; t.alignment = align; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        UITheme.Style(t, role, color);
        return t;
    }

    /// <summary>The glass plate: #0E1116 at <paramref name="alpha"/> (0.72 HUD, 0.78 menus), rounded 6 px, 1 px white top
    /// highlight at 10 %, optional slant (degrees, + leans right) and optional amber accent rail on the left edge.</summary>
    public static Image Glass(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size,
                              float alpha = 0.78f, float slantDeg = 0f, bool accentRail = false)
    {
        var plate = Img(parent, name, anchor, pos, size, PaletteUI.A(PaletteUI.Glass, alpha), Rounded(), true);
        var hl = Img(plate.transform, "Highlight", new Vector2(0.5f, 1f), new Vector2(0, -1), new Vector2(size.x - 8f, 1f), PaletteUI.A(PaletteUI.GlassEdge, 0.10f));
        hl.rectTransform.anchorMin = new Vector2(0f, 1f); hl.rectTransform.anchorMax = new Vector2(1f, 1f);
        hl.rectTransform.offsetMin = new Vector2(4f, -2f); hl.rectTransform.offsetMax = new Vector2(-4f, -1f);
        if (accentRail)
        {
            var rail = Img(plate.transform, "Rail", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, size.y), PaletteUI.Amber);
            rail.rectTransform.anchorMin = new Vector2(0f, 0f); rail.rectTransform.anchorMax = new Vector2(0f, 1f);
            rail.rectTransform.sizeDelta = new Vector2(4f, 0f);
        }
        if (Mathf.Abs(slantDeg) > 0.01f) UISkew.Add(plate.gameObject, slantDeg, true);
        return plate;
    }

    /// <summary>The flag motif, subtle: 4 equal segments, total <paramref name="width"/> x 3 px, 60 % alpha.</summary>
    public static RectTransform FlagStripe(Transform parent, Vector2 anchor, Vector2 pos, float width, float height = 3f, float alpha = 0.6f)
    {
        var root = RT(parent, "Flag Stripe", anchor, pos, new Vector2(width, height));
        var cols = PaletteUI.FlagStripe;
        float w = width / cols.Length;
        for (int i = 0; i < cols.Length; i++)
            Img(root, "Stripe " + i, new Vector2(0f, 0.5f), new Vector2(i * w, 0f), new Vector2(w, height), PaletteUI.A(cols[i], alpha));
        return root;
    }
}

/// <summary>Shears a Graphic's mesh horizontally: x += (y - pivotY) * tan(angle). Works on Image (simple, sliced, filled)
/// and RawImage; for text use the italic fonts instead. Optional applyToChildren shears child Images too (a slanted
/// banner whose dividers lean with it).</summary>
[RequireComponent(typeof(RectTransform))]
public class UISkew : BaseMeshEffect
{
    public float angle = 12f;

    public static UISkew Add(GameObject go, float angleDeg, bool applyToChildren = false)
    {
        var s = go.GetComponent<UISkew>();
        if (!s) s = go.AddComponent<UISkew>();   // not ??: Unity's fake-null in the Editor defeats the null-coalescing operator
        s.angle = angleDeg;
        if (applyToChildren)
            foreach (var g in go.GetComponentsInChildren<Image>(true))
                if (g.gameObject != go && !g.GetComponent<UISkew>()) g.gameObject.AddComponent<UISkew>().angle = angleDeg;
        return s;
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;
        var rt = (RectTransform)transform;
        float k = Mathf.Tan(angle * Mathf.Deg2Rad);
        float cy = rt.rect.center.y;
        var v = new UIVertex();
        for (int i = 0; i < vh.currentVertCount; i++)
        {
            vh.PopulateUIVertex(ref v, i);
            v.position.x += (v.position.y - cy) * k;
            vh.SetUIVertex(v, i);
        }
    }

#if UNITY_EDITOR
    protected override void OnValidate() { base.OnValidate(); if (graphic) graphic.SetVerticesDirty(); }
#endif
}
