// KeyHintBar — the bottom-left prompt strip from the NFS garage ("[⏎] SELECT  [ESC] BACK  [C] VIEW CAR  [W] REV ENGINE").
// Each hint = glyph chip + uppercase caption on one glass strip. Glyphs swap live between keyboard keycaps, Xbox and
// PlayStation buttons when the last-used device changes (UIInputMode). Glyph PNGs: Resources/UI/Input/<set>/<file>
// (UIStaging/input, Kenney Input Prompts CC0). When a PNG is missing the chip is drawn: keycap sprite + key text.
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Tracks the last-used input family. Polled once per frame by whichever UI is alive (cheap: 3 device reads).</summary>
public static class UIInputMode
{
    public enum Family { Keyboard, Xbox, PlayStation, Touch }
    public static Family Current { get; private set; } = Family.Keyboard;
    public static event Action<Family> Changed;
    static int polledFrame = -1;

    public static void Poll()
    {
        if (polledFrame == Time.frameCount) return;
        polledFrame = Time.frameCount;
        var f = Current;
        var gp = Gamepad.current;
        if (gp != null && gp.wasUpdatedThisFrame && GamepadActive(gp))
            f = gp is UnityEngine.InputSystem.DualShock.DualShockGamepad ? Family.PlayStation : Family.Xbox;
        var kb = Keyboard.current; var ms = Mouse.current;
        if ((kb != null && kb.anyKey.wasPressedThisFrame) ||
            (ms != null && (ms.leftButton.wasPressedThisFrame || ms.delta.ReadValue().sqrMagnitude > 25f)))
            f = Family.Keyboard;
        var ts = Touchscreen.current;
        if (ts != null && ts.primaryTouch.press.wasPressedThisFrame) f = Family.Touch;
        if (f != Current) { Current = f; Changed?.Invoke(f); }
    }

    static bool GamepadActive(Gamepad gp)
    {
        if (gp.leftStick.ReadValue().sqrMagnitude > 0.25f || gp.rightStick.ReadValue().sqrMagnitude > 0.25f) return true;
        if (gp.leftTrigger.ReadValue() > 0.3f || gp.rightTrigger.ReadValue() > 0.3f) return true;
        foreach (var c in gp.allControls)
            if (c is UnityEngine.InputSystem.Controls.ButtonControl b && b.wasPressedThisFrame) return true;
        return false;
    }

    /// <summary>Force a family (tests / screenshots).</summary>
    public static void Set(Family f) { if (f != Current) { Current = f; Changed?.Invoke(f); } }
}

public class KeyHintBar : MonoBehaviour
{
    /// <summary>Logical actions; the glyph table maps each to a key per family.</summary>
    public enum Act { Select, Back, Navigate, NavigateH, TabLeft, TabRight, ViewCar, RevEngine, Buy, Pause, Restart, Reset, Nitro, Handbrake, Look }

    // keyboard key text (drawn chip) + Kenney file names per family
    struct Glyph { public string key, kb, xbox, ps; }
    static readonly Dictionary<Act, Glyph> Map = new Dictionary<Act, Glyph>
    {
        { Act.Select,    new Glyph { key = "ENTER", kb = "keyboard/keyboard_enter",            xbox = "xbox/xbox_button_a",       ps = "playstation/playstation_button_cross" } },
        { Act.Back,      new Glyph { key = "ESC",   kb = "keyboard/keyboard_escape",           xbox = "xbox/xbox_button_b",       ps = "playstation/playstation_button_circle" } },
        { Act.Navigate,  new Glyph { key = "↑↓",    kb = "keyboard/keyboard_arrows_vertical",  xbox = "xbox/xbox_dpad_vertical",  ps = "playstation/playstation_dpad_vertical" } },
        { Act.NavigateH, new Glyph { key = "←→",    kb = "keyboard/keyboard_arrows_horizontal",xbox = "xbox/xbox_dpad_horizontal",ps = "playstation/playstation_dpad_horizontal" } },
        { Act.TabLeft,   new Glyph { key = "Q",     kb = "keyboard/keyboard_q",                xbox = "xbox/xbox_lb",             ps = "playstation/playstation_trigger_l1" } },
        { Act.TabRight,  new Glyph { key = "E",     kb = "keyboard/keyboard_e",                xbox = "xbox/xbox_rb",             ps = "playstation/playstation_trigger_r1" } },
        { Act.ViewCar,   new Glyph { key = "C",     kb = "keyboard/keyboard_c",                xbox = "xbox/xbox_button_y",       ps = "playstation/playstation_button_triangle" } },
        { Act.RevEngine, new Glyph { key = "W",     kb = "keyboard/keyboard_w",                xbox = "xbox/xbox_rt",             ps = "playstation/playstation_trigger_r2" } },
        { Act.Buy,       new Glyph { key = "SPACE", kb = "keyboard/keyboard_space",            xbox = "xbox/xbox_button_x",       ps = "playstation/playstation_button_square" } },
        { Act.Pause,     new Glyph { key = "ESC",   kb = "keyboard/keyboard_escape",           xbox = "xbox/xbox_button_menu",    ps = "playstation/playstation4_button_options" } },
        { Act.Restart,   new Glyph { key = "R",     kb = "keyboard/keyboard_r",                xbox = "xbox/xbox_button_view",    ps = "playstation/playstation_button_square" } },
        { Act.Reset,     new Glyph { key = "R",     kb = "keyboard/keyboard_r",                xbox = "xbox/xbox_button_y",       ps = "playstation/playstation_button_triangle" } },
        { Act.Nitro,     new Glyph { key = "SHIFT", kb = "keyboard/keyboard_shift",            xbox = "xbox/xbox_button_a",       ps = "playstation/playstation_button_cross" } },
        { Act.Handbrake, new Glyph { key = "SPACE", kb = "keyboard/keyboard_space",            xbox = "xbox/xbox_button_x",       ps = "playstation/playstation_button_square" } },
        { Act.Look,      new Glyph { key = "MOUSE", kb = "keyboard/mouse",                     xbox = "xbox/xbox_stick_r",        ps = "playstation/playstation_stick_r" } },
    };
    // NOTE (builder): verify Nitro / Handbrake / Reset against CarController's actual bindings before shipping the race hints.

    class Item { public Act act; public RectTransform root; public Image chip, glyph; public TMP_Text key, label; }

    readonly List<Item> items = new List<Item>();
    RectTransform strip;
    HorizontalLayoutGroup layout;
    static readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();

    /// <summary>Bottom-left bar at (64, 48) like the reference; call SetHints per screen.</summary>
    public static KeyHintBar Create(Transform canvas, Vector2? anchor = null, Vector2? pos = null)
    {
        Vector2 a = anchor ?? new Vector2(0f, 0f);
        var strip = UIShapes.Glass(canvas, "Key Hint Bar", a, pos ?? new Vector2(UITheme.Gutter, 48f), new Vector2(10f, UITheme.KeyHintHeight), 0.72f);
        var bar = strip.gameObject.AddComponent<KeyHintBar>();
        bar.strip = strip.rectTransform;
        var fit = strip.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        bar.layout = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
        bar.layout.padding = new RectOffset(8, 16, 6, 6);
        bar.layout.spacing = 20f;
        bar.layout.childAlignment = TextAnchor.MiddleLeft;
        bar.layout.childControlWidth = true; bar.layout.childControlHeight = false;
        bar.layout.childForceExpandWidth = false;
        return bar;
    }

    void OnEnable() { UIInputMode.Changed += OnFamily; SunscarInput.BindingsChanged += OnBindings; }
    void OnDisable() { UIInputMode.Changed -= OnFamily; SunscarInput.BindingsChanged -= OnBindings; }
    void OnBindings() => OnFamily(UIInputMode.Current);
    void Update() { UIInputMode.Poll(); }

    /// <summary>Replace the hints: SetHints((Act.Select, "SELECT"), (Act.Back, "BACK"), ...). Cross-fades 0.12 s.</summary>
    public void SetHints(params (Act act, string label)[] hints)
    {
        foreach (var it in items) Destroy(it.root.gameObject);
        items.Clear();
        foreach (var h in hints) items.Add(Build(h.act, h.label));
        OnFamily(UIInputMode.Current);
        var cg = GetComponent<CanvasGroup>(); if (!cg) cg = gameObject.AddComponent<CanvasGroup>();
        cg.alpha = 0f; UITween.Alpha(cg, 1f, UITheme.TFast);
    }

    Item Build(Act act, string label)
    {
        var it = new Item { act = act };
        it.root = UIShapes.RT(strip, "Hint " + act, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, 40f));
        var row = it.root.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 8f; row.childAlignment = TextAnchor.MiddleLeft; row.childControlWidth = true; row.childControlHeight = false; row.childForceExpandWidth = false;
        var fit = it.root.gameObject.AddComponent<ContentSizeFitter>(); fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        it.chip = UIShapes.Img(it.root, "Chip", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(48f, 38f), PaletteUI.A(PaletteUI.Text, 0.14f), UIShapes.Keycap(), true);
        var chipLe = it.chip.gameObject.AddComponent<LayoutElement>(); chipLe.minWidth = 40f; chipLe.preferredHeight = 38f;
        it.key = UIShapes.Text(it.chip.transform, "", UITheme.Role.Micro, TextAlignmentOptions.Center);
        it.key.fontSize = 22f; it.key.characterSpacing = 1f; it.key.fontStyle = FontStyles.Bold;   // R-D: legible at 1280x720
        it.glyph = UIShapes.Img(it.chip.transform, "Glyph", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f), PaletteUI.Text);
        it.glyph.preserveAspect = true;

        var lab = UIShapes.RT(it.root, "Label", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, 38f));
        it.label = UIShapes.Text(lab, label, UITheme.Role.Caption, TextAlignmentOptions.Left, PaletteUI.Text);
        it.label.characterSpacing = 6f; it.label.fontSize = 24f;
        var le = lab.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = it.label.GetPreferredValues(label).x + 4f;
        return it;
    }

    void OnFamily(UIInputMode.Family f)
    {
        foreach (var it in items)
        {
            var g = Map[it.act];
            // D6: the bound key / button from SunscarControls (follows rebinding); Buy / Look keep this table
            if (SunscarInput.TryHint(it.act, f, out var hintKey, out var hintFile))
            {
                g.key = hintKey;
                if (f == UIInputMode.Family.Xbox) g.xbox = hintFile; else if (f == UIInputMode.Family.PlayStation) g.ps = hintFile; else g.kb = hintFile;
            }
            // keyboard: always the drawn keycap chip with text (Barlow has the arrow glyphs); pads: the Kenney glyph PNG
            string file = f == UIInputMode.Family.Xbox ? g.xbox : f == UIInputMode.Family.PlayStation ? g.ps : null;
            // Keyboard: draw the NFS-style chip with text (crisper than the PNG at 30 px); pads: the glyph PNG.
            var sprite = file != null ? Load(file) : null;
            bool useGlyph = sprite != null;
            it.glyph.sprite = sprite;
            it.glyph.gameObject.SetActive(useGlyph);
            it.chip.color = useGlyph ? PaletteUI.A(PaletteUI.Text, 0f) : PaletteUI.A(PaletteUI.Text, 0.14f);
            it.key.text = useGlyph ? "" : g.key;
            float w = useGlyph ? 40f : Mathf.Max(40f, it.key.GetPreferredValues(g.key).x + 22f);
            var le = it.chip.GetComponent<LayoutElement>(); le.preferredWidth = w; le.minWidth = w;
        }
        LayoutRebuilder.MarkLayoutForRebuild(strip);
    }

    static Sprite Load(string file)
    {
        if (spriteCache.TryGetValue(file, out var s)) return s;
        s = Resources.Load<Sprite>("UI/Input/" + file);
        spriteCache[file] = s;
        return s;
    }

    /// <summary>Tests: the hint row as text ("ENTER SELECT|ESC BACK"), glyph files shown as [file].</summary>
    public string Describe()
    {
        var parts = new List<string>();
        foreach (var it in items) parts.Add((it.glyph.gameObject.activeSelf && it.glyph.sprite ? "[" + it.glyph.sprite.name + "]" : it.key.text) + " " + it.label.text);
        return string.Join("|", parts);
    }
}
