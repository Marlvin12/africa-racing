using TMPro;
using UnityEngine;

// B16 (A005): race-cockpit dressing for the player car, built once by CameraController.Bind and shown only in the
// cockpit view. An emissive wheel display (Resources/FX/CockpitDisplay: rpm scale + labels) with a live rpm bar, gear
// and km/h (TextMeshPro, text set only when the value changes: no per-frame allocation), a 10-LED shift-light strip
// along the wheel top, and a small unshadowed cabin fill light so the dash, wheel and cage read instead of one black
// mass. Placed relative to the cockpit eye (the scene builder puts the eye 0.20 m above / 0.50 m behind the wheel
// centre; the GT3 R fallback eye sits ~0.6 m behind its wheel), parented to the Steer Pivot when the car has one.
public class CockpitDash : MonoBehaviour
{
    public CarController car;
    Transform root, rpmBar;
    float barWidth, barHeight;
    Renderer[] leds;
    MaterialPropertyBlock mpb;
    TextMeshPro gearText, speedText;
    Light fill;
    int shownGear = int.MinValue, shownKmh = -1, shownLeds = -1;
    bool shown;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static Mesh quad;

    public static CockpitDash Build(CarController car, Transform eye, Transform steerPivot)
    {
        var disp = Resources.Load<Material>("FX/CockpitDisplay");
        var led = Resources.Load<Material>("FX/CockpitLed");
        if (!car || !eye || !disp || !led) return null;
        var go = new GameObject("Cockpit Dash");
        var d = go.AddComponent<CockpitDash>();
        d.car = car;
        d.Make(eye, steerPivot, disp, led);
        d.Show(false);
        return d;
    }

    static Mesh Quad()
    {
        if (quad) return quad;
        quad = new Mesh
        {
            name = "Cockpit Quad",
            vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) },
            uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) },
            normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
            triangles = new[] { 0, 2, 1, 1, 2, 3 },
        };
        return quad;
    }

    Renderer Panel(string n, Transform parent, Vector3 lp, Vector2 size, Material m)
    {
        var go = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp; go.transform.localScale = new Vector3(size.x, size.y, 1f);
        go.GetComponent<MeshFilter>().sharedMesh = Quad();
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        return r;
    }

    TextMeshPro Text(string n, Transform parent, Vector3 lp, float size, Color c, TextAlignmentOptions al)
    {
        var go = new GameObject(n);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        var t = go.AddComponent<TextMeshPro>();
        var font = Resources.Load<TMP_FontAsset>("UI/Fonts/BarlowCondensed-ExtraBoldItalic SDF");
        if (font) t.font = font;
        t.fontSize = size; t.color = c; t.alignment = al; t.enableWordWrapping = false;
        t.rectTransform.sizeDelta = new Vector2(0.06f, 0.04f);
        t.text = "";
        return t;
    }

    void Make(Transform eye, Transform steerPivot, Material disp, Material ledMat)
    {
        mpb = new MaterialPropertyBlock();
        root = transform;
        // display: along the eye's view, 0.47 m out and 0.20 m down, facing the eye
        Vector3 p = eye.position + eye.forward * 0.47f - eye.up * 0.205f + eye.right * 0.012f;
        root.SetParent(steerPivot ? steerPivot : eye.parent, true);
        root.position = p;
        root.rotation = Quaternion.LookRotation(p - eye.position, eye.up);
        const float W = 0.118f, H = 0.059f;
        Panel("Display", root, Vector3.zero, new Vector2(W, H), disp);
        // rpm bar inside the printed scale (texture px 28..484 x 44..76 of 512x256): left-anchored, scaled in x
        float bx0 = -W * 0.5f + W * 30f / 512f, bw = W * (482f - 30f) / 512f, by = H * 0.5f - H * 60f / 256f, bh = H * 28f / 256f;
        rpmBar = new GameObject("Rpm Bar").transform;
        rpmBar.SetParent(root, false);
        rpmBar.localPosition = new Vector3(bx0, by, -0.0006f);
        var bar = Panel("Bar", rpmBar, new Vector3(0.5f, 0f, 0f), Vector2.one, ledMat);
        rpmBar.localScale = new Vector3(bw, bh, 1f); barWidth = bw; barHeight = bh;
        bar.GetPropertyBlock(mpb); mpb.SetColor(BaseColorId, new Color(0.35f, 1.6f, 2.2f, 1f)); bar.SetPropertyBlock(mpb);
        gearText = Text("Gear", root, new Vector3(0.0f, -H * 0.06f, -0.0008f), 0.32f, new Color(1.6f, 1.25f, 0.4f, 1f), TextAlignmentOptions.Center);
        speedText = Text("Kmh", root, new Vector3(W * 0.33f, -H * 0.06f, -0.0008f), 0.17f, new Color(1.2f, 1.25f, 1.3f, 1f), TextAlignmentOptions.Center);
        // shift lights: 10 LEDs in an arc 2.2 cm above the display
        leds = new Renderer[10];
        for (int i = 0; i < leds.Length; i++)
        {
            float u = (i + 0.5f) / leds.Length - 0.5f;
            var r = Panel("Led " + i, root, new Vector3(u * W * 1.05f, H * 0.5f + 0.014f - u * u * 0.012f, -0.0004f), new Vector2(0.0075f, 0.0075f), ledMat);
            leds[i] = r;
        }
        // cabin fill: warm-neutral, no shadows, only in the cockpit view
        var lg = new GameObject("Cabin Fill");
        lg.transform.SetParent(eye.parent, false);
        lg.transform.position = eye.position + eye.forward * 0.2f - eye.up * 0.2f + eye.right * 0.15f;
        fill = lg.AddComponent<Light>();
        fill.type = LightType.Point; fill.range = 1.1f; fill.intensity = 0.35f; fill.color = new Color(1f, 0.93f, 0.85f);
        fill.shadows = LightShadows.None; fill.renderMode = LightRenderMode.ForcePixel;
    }

    public void Show(bool on)
    {
        shown = on;
        root.gameObject.SetActive(on);
        if (fill) fill.enabled = on;
        shownGear = int.MinValue; shownKmh = -1; shownLeds = -1;
    }

    static Color LedColor(int i, bool lit)
    {
        Color c = i < 4 ? new Color(0.2f, 2.2f, 0.4f) : i < 7 ? new Color(2.4f, 1.5f, 0.1f) : i < 9 ? new Color(2.6f, 0.25f, 0.15f) : new Color(0.4f, 0.6f, 2.8f);
        return lit ? c : new Color(c.r * 0.06f + 0.02f, c.g * 0.06f + 0.02f, c.b * 0.06f + 0.02f, 1f);
    }

    void LateUpdate()
    {
        if (!shown || !car) return;
        float r01 = car.Rpm01;
        rpmBar.localScale = new Vector3(barWidth * Mathf.Lerp(0.04f, 1f, r01), barHeight, 1f);
        int g = car.Gear;
        if (g != shownGear) { shownGear = g; if (g < 0) gearText.SetText("R"); else if (g == 0) gearText.SetText("N"); else gearText.SetText("{0}", g); }
        int kmh = Mathf.RoundToInt(car.SpeedKmh);
        if (kmh != shownKmh) { shownKmh = kmh; speedText.SetText("{0}", kmh); }
        int lit = Mathf.Clamp(Mathf.FloorToInt((r01 - 0.55f) / 0.4f * leds.Length + 0.5f), 0, leds.Length);
        if (lit != shownLeds)
        {
            shownLeds = lit;
            for (int i = 0; i < leds.Length; i++) { leds[i].GetPropertyBlock(mpb); mpb.SetColor(BaseColorId, LedColor(i, i < lit)); leds[i].SetPropertyBlock(mpb); }
        }
    }
}
