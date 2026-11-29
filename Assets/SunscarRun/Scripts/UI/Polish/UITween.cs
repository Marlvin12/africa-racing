// UITween — tiny tween + ease library on UNSCALED time (menus, pause and results run at timeScale 0).
// No DOTween dependency. Each tween is a coroutine on a shared hidden runner, keyed by (target, channel) so a new tween
// on the same channel replaces the old one (no fighting between hover-in and hover-out).
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class Ease
{
    public static float Linear(float t) => t;
    public static float OutCubic(float t) { t = 1f - t; return 1f - t * t * t; }
    public static float InCubic(float t) => t * t * t;
    public static float InOutCubic(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
    public static float OutQuint(float t) { t = 1f - t; return 1f - t * t * t * t * t; }
    public static float OutExpo(float t) => t >= 1f ? 1f : 1f - Mathf.Pow(2f, -10f * t);
    /// <summary>Overshoot ~6 % with s = 1.4 (selection pops); s = 1.70158 is the classic 10 %.</summary>
    public static float OutBack(float t, float s = 1.4f) { t -= 1f; return 1f + (s + 1f) * t * t * t + s * t * t; }
    /// <summary>Critically-damped-looking settle for numbers/needles (no overshoot).</summary>
    public static float OutSine(float t) => Mathf.Sin(t * Mathf.PI * 0.5f);
}

public static class UITween
{
    sealed class Runner : MonoBehaviour { }
    static Runner runner;
    static readonly Dictionary<(int, int), Coroutine> live = new Dictionary<(int, int), Coroutine>();

    public enum Ch { Scale, Color, Alpha, Pos, Fill, Value, Custom }

    static Runner R()
    {
        if (runner) return runner;
        var go = new GameObject("UITween Runner") { hideFlags = HideFlags.HideAndDontSave };
        UnityEngine.Object.DontDestroyOnLoad(go);
        runner = go.AddComponent<Runner>();
        return runner;
    }

    /// <summary>Generic tween: calls step(eased 0..1) every frame for <paramref name="seconds"/> of unscaled time.</summary>
    public static void Run(UnityEngine.Object target, Ch ch, float seconds, Func<float, float> ease, Action<float> step, Action done = null)
    {
        if (!target) return;
        var key = (target.GetInstanceID(), (int)ch);
        if (live.TryGetValue(key, out var c) && c != null && runner) runner.StopCoroutine(c);
        if (seconds <= 0f || !Application.isPlaying) { step(1f); done?.Invoke(); live.Remove(key); return; }
        live[key] = R().StartCoroutine(Co(target, key, seconds, ease ?? Ease.OutCubic, step, done));
    }

    static IEnumerator Co(UnityEngine.Object target, (int, int) key, float seconds, Func<float, float> ease, Action<float> step, Action done)
    {
        float t = 0f;
        while (t < seconds)
        {
            if (!target) { live.Remove(key); yield break; }
            step(ease(t / seconds));
            yield return null;
            t += Time.unscaledDeltaTime;
        }
        if (target) { step(1f); done?.Invoke(); }
        live.Remove(key);
    }

    public static void Kill(UnityEngine.Object target, Ch ch)
    {
        if (!target) return;
        var key = (target.GetInstanceID(), (int)ch);
        if (live.TryGetValue(key, out var c) && c != null && runner) runner.StopCoroutine(c);
        live.Remove(key);
    }

    // ---- common shorthands ----
    public static void Scale(Transform t, float to, float seconds, Func<float, float> ease = null)
    {
        if (!t) return;
        Vector3 from = t.localScale, target = Vector3.one * to;
        Run(t, Ch.Scale, seconds, ease ?? Ease.OutCubic, k => t.localScale = Vector3.LerpUnclamped(from, target, k));
    }

    public static void Color(Graphic g, Color to, float seconds, Func<float, float> ease = null)
    {
        if (!g) return;
        Color from = g.color;
        Run(g, Ch.Color, seconds, ease ?? Ease.OutCubic, k => g.color = UnityEngine.Color.LerpUnclamped(from, to, k));
    }

    public static void Alpha(CanvasGroup cg, float to, float seconds, Func<float, float> ease = null, Action done = null)
    {
        if (!cg) return;
        float from = cg.alpha;
        Run(cg, Ch.Alpha, seconds, ease ?? Ease.OutCubic, k => cg.alpha = Mathf.LerpUnclamped(from, to, k), done);
    }

    public static void Move(RectTransform rt, Vector2 to, float seconds, Func<float, float> ease = null, Action done = null)
    {
        if (!rt) return;
        Vector2 from = rt.anchoredPosition;
        Run(rt, Ch.Pos, seconds, ease ?? Ease.OutCubic, k => rt.anchoredPosition = Vector2.LerpUnclamped(from, to, k), done);
    }

    public static void Fill(Image img, float to, float seconds, Func<float, float> ease = null)
    {
        if (!img) return;
        float from = img.fillAmount;
        Run(img, Ch.Fill, seconds, ease ?? Ease.OutCubic, k => img.fillAmount = Mathf.LerpUnclamped(from, to, k));
    }

    /// <summary>Count-up ticker ("CR 12,500"): formats every frame and fires onTick when the shown integer changes
    /// (UISfx.Cue.CashTick, rate-limited inside UISfx).</summary>
    public static void CountUp(TMP_Text label, int from, int to, float seconds, Func<int, string> format, Action<int> onTick = null, Action done = null)
    {
        if (!label) return;
        int last = from;
        label.text = format(from);
        Run(label, Ch.Value, seconds, Ease.OutQuint, k =>
        {
            int v = Mathf.RoundToInt(Mathf.LerpUnclamped(from, to, k));
            if (v == last) return;
            last = v; label.text = format(v); onTick?.Invoke(v);
        }, done);
    }

    /// <summary>Punch: scale up to <paramref name="peak"/> instantly then settle to 1 with OutBack (position gained, cash added).</summary>
    public static void Punch(Transform t, float peak = 1.35f, float seconds = 0.25f)
    {
        if (!t) return;
        t.localScale = Vector3.one * peak;
        Run(t, Ch.Scale, seconds, k => Ease.OutBack(k), k => t.localScale = Vector3.LerpUnclamped(Vector3.one * peak, Vector3.one, k));
    }

    /// <summary>Horizontal shake (locked item / can't afford), amplitude px, decays over seconds.</summary>
    public static void Shake(RectTransform rt, float amplitude = 10f, float seconds = 0.35f)
    {
        if (!rt) return;
        Vector2 basePos = rt.anchoredPosition;
        Run(rt, Ch.Pos, seconds, Ease.Linear, k => rt.anchoredPosition = basePos + new Vector2(Mathf.Sin(k * 40f) * amplitude * (1f - k), 0f),
            () => rt.anchoredPosition = basePos);
    }
}
