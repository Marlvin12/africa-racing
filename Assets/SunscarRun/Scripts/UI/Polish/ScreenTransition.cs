// ScreenTransition — one full-screen overlay canvas (sorting order 1000, DontDestroyOnLoad) for every screen change:
//   Fade  : #07080B alpha 0 -> 1 -> 0 (0.16 s in, OutCubic; 0.20 s out) — screen-to-screen inside a menu
//   Wipe  : a slanted (12°) glass band sweeps right-to-left covering the screen (0.24 s InOutCubic), the swap happens
//           under it, then it exits left (0.28 s OutCubic) — menu -> garage, results -> menu; plays UISfx Whoosh
//   Load  : Wipe in, then the LOADING card (track name, location, tip, progress bar) holds until the scene reports ready
// All on unscaled time. Busy (input blocked) ONLY while covering: it clears one frame after the swap, so the exit half
// never eats input. Verify.MenuFlow calls Submit then waits 0.45 s before Navigate — every in-menu transition must swap
// by <= 0.25 s (Fade 0.16 in, Wipe 0.24 in). MainMenu.Transitioning should read ScreenTransition.Busy.
using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ScreenTransition : MonoBehaviour
{
    public static ScreenTransition Instance { get; private set; }
    public static bool Busy => Instance && Instance.busy;
    /// <summary>Tests / batch captures: skip the 0.8 s readable-tip hold on the loading card.</summary>
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static bool FastMode;
#else
    public const bool FastMode = false;
#endif

    CanvasGroup fadeGroup, loadGroup;
    RectTransform band;
    Image blocker;
    TMP_Text loadTitle, loadPlace, loadTip;
    Image loadBar;
    RawImage loadShot, loadMap;
    RectTransform loadShotRt;
    bool busy;
    /// <summary>True from LoadScene until the new scene is uncovered (MainMenu.Transitioning).</summary>
    public static bool Loading => Instance && Instance.loading;
    bool loading;

    public static ScreenTransition Ensure()
    {
        if (Instance) return Instance;
        var go = new GameObject("Screen Transition");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<ScreenTransition>();
        Instance.Build();
        return Instance;
    }

    void Build()
    {
        var canvas = UIKit.CreateCanvas(transform, "Transition Canvas", 1000);
        blocker = UIShapes.Img(canvas, "Blocker", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0));
        UIShapes.Stretch(blocker.rectTransform); blocker.raycastTarget = false;

        var fade = UIShapes.Img(canvas, "Fade", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, PaletteUI.Scrim);
        UIShapes.Stretch(fade.rectTransform);
        fadeGroup = fade.gameObject.AddComponent<CanvasGroup>(); fadeGroup.alpha = 0f; fadeGroup.blocksRaycasts = false;

        // the wipe band is 1.5x screen wide so the slanted edges never show a gap
        var b = UIShapes.Img(canvas, "Wipe Band", new Vector2(0.5f, 0.5f), new Vector2(3000f, 0f), new Vector2(2900f, 1300f), PaletteUI.A(PaletteUI.Glass, 0.98f));
        UISkew.Add(b.gameObject, UITheme.SkewDeg);
        var edge = UIShapes.Img(b.transform, "Amber Edge", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, 1300f), PaletteUI.Amber);
        UISkew.Add(edge.gameObject, UITheme.SkewDeg);
        band = b.rectTransform;

        // loading screen: the track's hero frame full-bleed (darkened, slow zoom), a glass band, the white minimap right
        var loadRoot = UIShapes.RT(canvas, "Loading Screen", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        UIShapes.Stretch(loadRoot);
        loadGroup = loadRoot.gameObject.AddComponent<CanvasGroup>(); loadGroup.alpha = 0f;
        var shotRt = UIShapes.RT(loadRoot, "Shot", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
        var aspect = shotRt.gameObject.AddComponent<AspectRatioFitter>(); aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; aspect.aspectRatio = 16f / 9f;
        loadShot = shotRt.gameObject.AddComponent<RawImage>(); loadShot.raycastTarget = false; loadShot.color = new Color(1f, 1f, 1f, 1f);
        loadShotRt = shotRt;
        var dim = UIShapes.Img(loadRoot, "Dim", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, PaletteUI.A(PaletteUI.Scrim, 0.45f)); UIShapes.Stretch(dim.rectTransform);
        var grad = UIShapes.Img(loadRoot, "Band", new Vector2(0f, 0f), Vector2.zero, new Vector2(1300f, 0f), PaletteUI.A(PaletteUI.Glass, 0.85f), UIShapes.Gradient(false));
        grad.rectTransform.anchorMin = new Vector2(0f, 0f); grad.rectTransform.anchorMax = new Vector2(0f, 1f); grad.rectTransform.sizeDelta = new Vector2(1300f, 0f);
        var mapBack = UIShapes.Img(loadRoot, "Map Back", new Vector2(1f, 0.5f), new Vector2(-UITheme.Gutter - 20f, 40f), new Vector2(460f, 460f), PaletteUI.A(PaletteUI.Glass, 0.55f), UIKit.Circle());
        var mapRt = UIShapes.RT(mapBack.transform, "Map", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 400f));
        loadMap = mapRt.gameObject.AddComponent<RawImage>(); loadMap.raycastTarget = false;
        var load = UIShapes.RT(loadRoot, "Loading", new Vector2(0f, 0f), new Vector2(UITheme.Gutter, 96f), new Vector2(1100f, 260f));
        var tRt = UIShapes.RT(load, "Title", new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(1100f, 110f));
        loadTitle = UIShapes.Text(tRt, "", UITheme.Role.Display, TMPro.TextAlignmentOptions.BottomLeft);
        var pRt = UIShapes.RT(load, "Place", new Vector2(0f, 1f), new Vector2(4f, -116f), new Vector2(1100f, 36f));
        loadPlace = UIShapes.Text(pRt, "", UITheme.Role.Caption, TMPro.TextAlignmentOptions.TopLeft, PaletteUI.Amber);
        UIShapes.FlagStripe(load, new Vector2(0f, 1f), new Vector2(4f, -160f), 160f);
        var tipRt = UIShapes.RT(load, "Tip", new Vector2(0f, 0f), new Vector2(4f, 40f), new Vector2(1000f, 36f));
        loadTip = UIShapes.Text(tipRt, "", UITheme.Role.Body, TMPro.TextAlignmentOptions.BottomLeft, PaletteUI.TextDim);
        var barBack = UIShapes.Img(load, "Bar Back", new Vector2(0f, 0f), new Vector2(4f, 0f), new Vector2(640f, 4f), PaletteUI.A(PaletteUI.Text, 0.15f));
        loadBar = UIShapes.Img(barBack.transform, "Bar", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(640f, 4f), PaletteUI.Amber, UIShapes.Rounded());
        loadBar.type = Image.Type.Filled; loadBar.fillMethod = Image.FillMethod.Horizontal; loadBar.fillAmount = 0f;
    }

    // ---------------- API ----------------

    /// <summary>Fade out, run <paramref name="swap"/> while black, fade in. ~0.4 s total.</summary>
    public void Fade(Action swap, float inSec = 0.16f, float outSec = 0.20f) => StartCoroutine(FadeCo(swap, inSec, outSec));

    /// <summary>Slanted wipe with a whoosh; swap runs while the band covers the screen.</summary>
    public void Wipe(Action swap) => StartCoroutine(WipeCo(swap, null));

    /// <summary>Wipe in → loading card → LoadSceneAsync → hold ≥ 0.8 s (tip readable) → wipe out in the new scene.</summary>
    public void LoadScene(string scene, string title, string place, string tip) => LoadScene(scene, title, place, tip, null, null);

    /// <summary>Loading screen with the track's hero frame (full-bleed) and minimap (right).</summary>
    public void LoadScene(string scene, string title, string place, string tip, Texture shot, Texture map)
    {
        loadShot.texture = shot; loadShot.enabled = shot; loadMap.texture = map; loadMap.enabled = map;
        loading = true;
        StartCoroutine(LoadCo(scene, title, place, tip));
    }

    IEnumerator FadeCo(Action swap, float inSec, float outSec)
    {
        busy = true; blocker.raycastTarget = true;
        yield return Tween(k => fadeGroup.alpha = k, inSec, Ease.OutCubic);
        swap?.Invoke();
        yield return null;
        busy = false; blocker.raycastTarget = false;
        yield return Tween(k => fadeGroup.alpha = 1f - k, outSec, Ease.OutCubic);
    }

    IEnumerator WipeCo(Action swap, Func<IEnumerator> hold)
    {
        busy = true; blocker.raycastTarget = true;
        UISfx.Play(UISfx.Cue.Whoosh);
        yield return Tween(k => band.anchoredPosition = new Vector2(Mathf.Lerp(3000f, 0f, k), 0f), 0.24f, Ease.InOutCubic);
        swap?.Invoke();
        if (hold != null) yield return hold();
        yield return null;
        busy = false; blocker.raycastTarget = false;
        yield return Tween(k => band.anchoredPosition = new Vector2(Mathf.Lerp(0f, -3000f, k), 0f), 0.28f, Ease.OutCubic);
        band.anchoredPosition = new Vector2(3000f, 0f);
    }

    IEnumerator LoadCo(string scene, string title, string place, string tip)
    {
        loadTitle.text = title; loadPlace.text = place; loadTip.text = tip; loadBar.fillAmount = 0f;
        yield return WipeCo(null, () => LoadHold(scene));
        loading = false;
    }

    IEnumerator LoadHold(string scene)
    {
        yield return Tween(k => loadGroup.alpha = k, 0.2f, Ease.OutCubic);
        float t0 = Time.unscaledTime;
        var op = SceneManager.LoadSceneAsync(scene);
        while (op != null && !op.isDone)
        {
            if (loadShotRt) loadShotRt.localScale = Vector3.one * (1f + 0.04f * Mathf.Clamp01((Time.unscaledTime - t0) / 4f));
            loadBar.fillAmount = Mathf.MoveTowards(loadBar.fillAmount, Mathf.Clamp01(op.progress / 0.9f), Time.unscaledDeltaTime * 2f);
            yield return null;
        }
        while (loadBar.fillAmount < 1f) { loadBar.fillAmount = Mathf.MoveTowards(loadBar.fillAmount, 1f, Time.unscaledDeltaTime * 3f); yield return null; }
        while (!FastMode && Time.unscaledTime - t0 < 0.8f)
        {
            if (loadShotRt) loadShotRt.localScale = Vector3.one * (1f + 0.04f * Mathf.Clamp01((Time.unscaledTime - t0) / 4f));
            yield return null;
        }
        yield return Tween(k => loadGroup.alpha = 1f - k, 0.15f, Ease.OutCubic);
    }

    static IEnumerator Tween(Action<float> step, float seconds, Func<float, float> ease)
    {
        float t = 0f;
        while (t < seconds) { step(ease(t / seconds)); yield return null; t += Time.unscaledDeltaTime; }
        step(1f);
    }
}
