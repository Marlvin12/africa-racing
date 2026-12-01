// MinimapView — circular minimap (the reference's top-left disc under the speedo). The TrackPath centreline is
// rasterised ONCE into a Texture2D (anti-aliased thick polyline: dark edge 14 px under a light road 8 px, start/finish
// tick in amber), shown in a RawImage masked by a circle. B18a (A129): widths baked for ~7 px core + outline on screen,
// a mid-grey inner field under the map, bigger dots, rivals outside the zoom window pinned to the rim. Racers are UI dots updated per frame:
//   AI 12 px in their livery colour; player = 18 px white chevron with a dark outline, always on top.
// Modes: NorthUp (map fixed, chevron rotates) or HeadingUp (map rotates around the player, chevron fixed) — default
// HeadingUp with a 2.2x zoom window like modern racers; Quick Race cards use BakeTexture for a static thumbnail.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MinimapView : MonoBehaviour
{
    public enum Mode { NorthUp, HeadingUp }
    public Mode mode = Mode.HeadingUp;
    /// <summary>World metres visible across the disc in HeadingUp mode (NorthUp shows the whole track).</summary>
    public float windowMetres = 420f;
    public const int TexSize = 512;

    RectTransform disc, mapRt, dotLayer;
    RawImage map;
    Rect worldBounds;                 // x,z bounds of the track (+ margin), mapped to the full texture
    readonly Dictionary<Transform, Image> dots = new Dictionary<Transform, Image>();
    Transform player;
    RectTransform playerChevron;

    /// <summary>Builds a minimap of <paramref name="diameter"/> px (HUD: 220) for <paramref name="path"/>.</summary>
    public static MinimapView Create(Transform parent, Vector2 anchor, Vector2 pos, TrackPath path, float diameter = 220f)
    {
        var rt = UIShapes.RT(parent, "Minimap", anchor, pos, new Vector2(diameter, diameter));
        var mv = rt.gameObject.AddComponent<MinimapView>();
        mv.Build(rt, path, diameter);
        return mv;
    }

    void Build(RectTransform rt, TrackPath path, float d)
    {
        disc = rt;
        UIShapes.Img(rt, "Back", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d, d), PaletteUI.A(PaletteUI.Glass, 0.72f), UIKit.Circle());
        // B18a (A129): a mid-grey inner field so the track's dark outline reads (it vanished on the dark glass)
        UIShapes.Img(rt, "Field", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d - 8f, d - 8f), PaletteUI.A(Palette.Hex("#4A5260"), 0.55f), UIKit.Circle());
        // circular mask (stencil) — Mask with showMaskGraphic false on a circle Image
        var maskImg = UIShapes.Img(rt, "Mask", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d - 8f, d - 8f), Color.white, UIKit.Circle());
        var mask = maskImg.gameObject.AddComponent<Mask>(); mask.showMaskGraphic = false;

        var pts = path ? path.points : new Vector3[0];
        // B18a (A129): bake the road so it lands at ~7 px white core + 2.5 px dark outline ON SCREEN at the HeadingUp zoom
        // (B-era fixed 8/14 texel widths came out ~3 px thin once the 512 texture was squeezed into the 212 px disc).
        float texToScreen = (d - 8f) / TexSize * Mathf.Max(1f, mode == Mode.HeadingUp ? SpanOf(pts) / windowMetres : 1f);
        float roadPx = Mathf.Clamp(7f / texToScreen, 6f, 40f), edgePx = Mathf.Clamp(12f / texToScreen, 10f, 64f);
        var tex = bakedTex = BakeTexture(pts, TexSize, out worldBounds, roadPx, edgePx);
        ringR = (d - 8f) * 0.5f - 9f;
        mapRt = UIShapes.RT(maskImg.transform, "Map", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d - 8f, d - 8f));
        map = mapRt.gameObject.AddComponent<RawImage>();
        map.texture = tex; map.raycastTarget = false;
        dotLayer = UIShapes.RT(mapRt, "Dots", new Vector2(0.5f, 0.5f), Vector2.zero, mapRt.sizeDelta);
        UIShapes.Img(rt, "Rim", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d, d), PaletteUI.A(PaletteUI.GlassEdge, 0.14f), UIShapes.Ring(true));
        // N marker on the rim (NorthUp) — hidden in HeadingUp
    }

    /// <summary>Register racers once (RaceHUD.Awake: every Racer in the scene). Colour = the car's paint.</summary>
    public void AddRacer(Transform t, Color color, bool isPlayer)
    {
        if (!t || dots.ContainsKey(t)) return;
        if (isPlayer)
        {
            player = t;
            // B18a (A129): amber halo + dark-outlined white chevron (24 px), always on top
            var halo = UIShapes.Img(dotLayer, "Player Halo", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f), PaletteUI.A(PaletteUI.Amber, 0.5f), UIShapes.Glow());
            var chevSprite = Resources.Load<Sprite>("UI/Icons/icon_navigation-filled");
            var outline = UIShapes.Img(halo.transform, "Player Outline", new Vector2(0.5f, 0.5f), new Vector2(0f, -0.5f), new Vector2(31f, 31f), PaletteUI.MapRoadEdge, chevSprite ? chevSprite : UIKit.Circle());
            var chev = UIShapes.Img(halo.transform, "Player", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f), PaletteUI.PlayerDot, chevSprite);
            if (!chev.sprite) { chev.sprite = UIKit.Circle(); chev.rectTransform.sizeDelta = new Vector2(16f, 16f); outline.rectTransform.sizeDelta = new Vector2(21f, 21f); }
            playerChevron = halo.rectTransform;
            dots[t] = chev;
        }
        else
        {
            var edge = UIShapes.Img(dotLayer, "Racer Edge", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(17f, 17f), PaletteUI.MapRoadEdge, UIKit.Circle());
            var dot = UIShapes.Img(edge.transform, "Racer", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f), color, UIKit.Circle());
            dots[t] = dot;
        }
        if (playerChevron) playerChevron.SetAsLastSibling();
    }

    static float SpanOf(Vector3[] pts)
    {
        if (pts == null || pts.Length < 2) return 1f;
        float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
        foreach (var p in pts) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z); }
        return Mathf.Max(maxX - minX, maxZ - minZ) * 1.12f;
    }

    float ringR = 100f;   // disc-space radius past which a racer dot is pinned to the rim (B18a: off-window rivals stay visible)

    Vector2 WorldToTex01(Vector3 p) => new Vector2((p.x - worldBounds.xMin) / worldBounds.width, (p.z - worldBounds.yMin) / worldBounds.height);

    Texture2D bakedTex;
    void OnDestroy() { if (bakedTex) Destroy(bakedTex); }   // FIX-RD: baked per race load; free it with the HUD

    void LateUpdate()
    {
        if (!mapRt) return;
        Vector2 size = mapRt.sizeDelta;
        float zoom = 1f; Vector2 centre01 = new Vector2(0.5f, 0.5f); float rot = 0f;
        if (mode == Mode.HeadingUp && player)
        {
            zoom = Mathf.Max(1f, Mathf.Max(worldBounds.width, worldBounds.height) / windowMetres);
            centre01 = WorldToTex01(player.position);
            rot = Mathf.Atan2(player.forward.x, player.forward.z) * Mathf.Rad2Deg;   // yaw, 0 = +Z (north)
        }
        // map texture: scale + offset so centre01 sits at the disc centre, rotate by +yaw so heading points up
        map.uvRect = new Rect(0f, 0f, 1f, 1f);
        mapRt.sizeDelta = size;
        mapRt.localScale = Vector3.one * zoom;
        mapRt.localRotation = Quaternion.Euler(0f, 0f, rot);
        mapRt.anchoredPosition = Quaternion.Euler(0f, 0f, rot) * (-(centre01 - new Vector2(0.5f, 0.5f)) * size * zoom);

        foreach (var kv in dots)
        {
            if (!kv.Key) continue;
            var host = (RectTransform)kv.Value.transform.parent == dotLayer ? kv.Value.rectTransform : (RectTransform)kv.Value.transform.parent;
            Vector2 p01 = WorldToTex01(kv.Key.position);
            Vector2 local = (p01 - new Vector2(0.5f, 0.5f)) * size;
            float pin = 1f;
            if (kv.Key != player && mode == Mode.HeadingUp)
            {
                // disc-space position = R(rot) · (p01 − centre01) · size · zoom; past the rim → pinned to the rim, 80 %
                Vector2 rel = (p01 - centre01) * size * zoom;
                float r = rel.magnitude;
                if (r > ringR) { rel *= ringR / r; local = (centre01 - new Vector2(0.5f, 0.5f)) * size + rel / zoom; pin = 0.8f; }
            }
            host.anchoredPosition = local;
            host.localScale = Vector3.one * (pin / zoom);           // dots keep their pixel size under map zoom
            if (kv.Key == player)
            {
                float yaw = Mathf.Atan2(kv.Key.forward.x, kv.Key.forward.z) * Mathf.Rad2Deg;
                host.localRotation = Quaternion.Euler(0f, 0f, -yaw);   // in map space; with HeadingUp the map's +yaw cancels it
            }
        }
    }

    /// <summary>Rasterises a closed centreline (x,z) into a square texture. Static: also used for Quick Race track cards
    /// (editor-bake to Resources/UI/TrackMaps/&lt;trackId&gt;.png from each scene's TrackPath).</summary>
    public static Texture2D BakeTexture(Vector3[] pts, int size, out Rect bounds, float roadPx = 8f, float edgePx = 14f)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Minimap", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[size * size];
        bounds = new Rect(0, 0, 1, 1);
        if (pts == null || pts.Length < 2) { tex.SetPixels32(px); tex.Apply(); return tex; }

        float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
        foreach (var p in pts) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z); }
        float span = Mathf.Max(maxX - minX, maxZ - minZ) * 1.12f;             // square, 6 % margin each side
        float cx = (minX + maxX) * 0.5f, cz = (minZ + maxZ) * 0.5f;
        bounds = new Rect(cx - span * 0.5f, cz - span * 0.5f, span, span);

        var pp = new Vector2[pts.Length];
        for (int i = 0; i < pts.Length; i++) pp[i] = new Vector2((pts[i].x - bounds.xMin) / span * size, (pts[i].z - bounds.yMin) / span * size);

        // distance field to the polyline, per pixel within a band (O(N * band area) — fine for <= 2k points at 512)
        var dist = new float[size * size];
        for (int i = 0; i < dist.Length; i++) dist[i] = 1e9f;
        int band = Mathf.CeilToInt(edgePx * 0.5f + 2f);
        for (int i = 0; i < pp.Length; i++)
        {
            Vector2 a = pp[i], b = pp[(i + 1) % pp.Length];
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x)) - band), x1 = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x)) + band);
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y)) - band), y1 = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y)) + band);
            Vector2 ab = b - a; float len2 = Mathf.Max(1e-6f, ab.sqrMagnitude);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                    float dd = (p - (a + ab * t)).magnitude;
                    int k = y * size + x;
                    if (dd < dist[k]) dist[k] = dd;
                }
        }
        Color edge = PaletteUI.MapRoadEdge, road = PaletteUI.MapRoad;
        for (int i = 0; i < px.Length; i++)
        {
            float dd = dist[i];
            float aEdge = Mathf.Clamp01(edgePx * 0.5f - dd + 0.5f) * 0.85f;
            float aRoad = Mathf.Clamp01(roadPx * 0.5f - dd + 0.5f);
            Color c = Color.Lerp(PaletteUI.A(edge, aEdge), road, aRoad);
            c.a = Mathf.Max(aEdge, aRoad);
            px[i] = c;
        }
        // start/finish tick: amber bar across the road at pts[0]
        Vector2 s0 = pp[0], dir = (pp[1] - pp[0]).normalized, nrm = new Vector2(-dir.y, dir.x);
        for (float u = -edgePx * 0.7f; u <= edgePx * 0.7f; u += 0.5f)
            for (float v = -1.5f; v <= 1.5f; v += 0.5f)
            {
                Vector2 q = s0 + nrm * u + dir * v;
                int x = Mathf.RoundToInt(q.x), y = Mathf.RoundToInt(q.y);
                if (x >= 0 && y >= 0 && x < size && y < size) px[y * size + x] = PaletteUI.Amber;
            }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }
}
