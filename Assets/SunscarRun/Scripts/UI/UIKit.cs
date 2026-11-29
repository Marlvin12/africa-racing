using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Runtime uGUI builders shared by the HUD and the menus: a 1920x1080 overlay canvas, glass plates, TMP labels,
// plain rects and a procedural circle sprite. Every colour comes from Palette.
public static class UIKit
{
    public static Transform CreateCanvas(Transform parent, string name = "HUD Canvas", int sortingOrder = 0)
    {
        var canvasGo = new GameObject(name, typeof(UnityEngine.Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(parent, false);
        var canvas = canvasGo.GetComponent<UnityEngine.Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        return canvasGo.transform;
    }

    /// <summary>Smoked-glass plate (#0E1116 at 72 %, 6 px corners, 1 px top highlight — UI_POLISH_PLAN §2), anchored and
    /// pivoted at <paramref name="anchor"/>. Replaced the T11 Shadow-violet plate (D2).</summary>
    public static RectTransform Plate(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var img = UIShapes.Glass(parent, "Plate", anchor, pos, size, 0.72f);
        return img.rectTransform;
    }

    /// <summary>A solid (or sprite) Image rect, anchored and pivoted at <paramref name="anchor"/> inside its parent.</summary>
    public static Image Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Sprite sprite = null)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.color = color;
        if (sprite) img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>TMP label. Default: stretched over the parent (alignment places it); centered: a 1600x220 box at the parent centre.</summary>
    public static TMP_Text Label(Transform parent, string text, float size, TextAlignmentOptions align, Vector2 pos, Color color,
                                 FontStyles style = FontStyles.Normal, bool centered = false)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        if (centered) { rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(1600, 220); }
        else { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }
        rt.anchoredPosition = pos;
        var t = go.GetComponent<TextMeshProUGUI>();
        // D2: Barlow Condensed Bold Italic for bold labels, Barlow Medium for body copy; glass gives contrast, so no outline.
        UITheme.Ensure();
        bool bold = (style & FontStyles.Bold) != 0;
        t.font = bold ? UITheme.HeadingFont : UITheme.TextFont;
        t.text = text; t.fontSize = size; t.alignment = align; t.color = color; t.fontStyle = style & ~FontStyles.Bold;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.outlineWidth = 0f;
        t.raycastTarget = false;
        return t;
    }

    static Sprite circle;

    /// <summary>Anti-aliased white disc (128 px), made once; tint it with Image.color.</summary>
    public static Sprite Circle()
    {
        if (circle) return circle;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "UIKit Circle", wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        float r = n * 0.5f - 1f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - n * 0.5f) * (x + 0.5f - n * 0.5f) + (y + 0.5f - n * 0.5f) * (y + 0.5f - n * 0.5f));
                px[y * n + x] = Palette.WithAlpha(Palette.White, Mathf.Clamp01(r - d + 0.5f));
            }
        tex.SetPixels(px); tex.Apply(false, true);
        circle = Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        circle.name = "UIKit Circle";
        return circle;
    }
}
