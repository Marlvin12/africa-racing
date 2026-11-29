// UITile — the NFS Heat-style square tile: white line icon over an uppercase italic label on dark glass.
//   Normal   : glass #0E1116 @ 0.78, icon + label white @ 0.85, scale 1.00
//   Hover    : glass #171B22 @ 0.88, white 1.0, scale 1.04 (0.12 s OutCubic), hover tick
//   Selected : SOLID WHITE plate, icon + label #0E1116, scale 1.06 (0.22 s OutBack), amber 4 px underline, select tick
//   Locked   : glass @ 0.55, icon/label #6E7581, lock glyph top-right, "COMING SOON" caption; Submit -> Locked cue + shake
// Selection is owned by the screen (MainMenu / Garage) — tiles only render state and raise pointer events, so the
// keyboard/gamepad/mouse paths stay one code path (MainMenu.Navigate / Submit / Back), exactly like today's rows.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UITile : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IPointerDownHandler, IPointerUpHandler
{
    public enum State { Normal, Hover, Selected, Locked }

    public Image plate, icon, underline, lockIcon, glow;
    public TMP_Text label, caption;
    public State Current { get; private set; } = State.Normal;
    public bool Locked { get; private set; }
    public int index;

    /// <summary>Pointer hover → the screen should move its selection here (do not change visual state directly).</summary>
    public event Action<UITile> Hovered;
    /// <summary>Pointer click → the screen should Submit this index.</summary>
    public event Action<UITile> Clicked;

    bool hovered;

    /// <summary>Builds a tile. <paramref name="iconSprite"/> = Resources/UI/Icons/icon_&lt;name&gt; (256 px white PNG,
    /// import: Sprite (2D and UI), mipmaps on, alpha is transparency). Label is uppercased by the caller.</summary>
    public static UITile Create(Transform parent, int index, string labelText, Sprite iconSprite, Vector2 anchor, Vector2 pos, Vector2 size,
                                bool locked = false, string captionText = "")
    {
        var plate = UIShapes.Glass(parent, "Tile " + labelText, anchor, pos, size, 0.78f);
        plate.raycastTarget = true;
        var tile = plate.gameObject.AddComponent<UITile>();
        tile.index = index; tile.plate = plate;

        // soft glow behind the plate, only visible when selected
        tile.glow = UIShapes.Img(plate.transform, "Glow", new Vector2(0.5f, 0.5f), Vector2.zero, size * 1.5f, PaletteUI.A(PaletteUI.Text, 0f), UIShapes.Glow());
        tile.glow.transform.SetAsFirstSibling();

        float iconSize = Mathf.Min(size.x, size.y) * 0.36f;
        tile.icon = UIShapes.Img(plate.transform, "Icon", new Vector2(0.5f, 0.5f), new Vector2(0, size.y * 0.10f), new Vector2(iconSize, iconSize), PaletteUI.Text, iconSprite);
        tile.icon.preserveAspect = true;

        var labelRt = UIShapes.RT(plate.transform, "Label", new Vector2(0.5f, 0f), new Vector2(0, size.y * 0.12f), new Vector2(size.x - 16f, 40f));
        tile.label = UIShapes.Text(labelRt, labelText, size.x >= 280f ? UITheme.Role.H3 : UITheme.Role.Caption, TextAlignmentOptions.Center);
        if (size.x < 280f) { tile.label.fontSize = 24f; tile.label.font = UITheme.HeadingFont; tile.label.characterSpacing = 2f; }

        if (!string.IsNullOrEmpty(captionText))
        {
            var capRt = UIShapes.RT(plate.transform, "Caption", new Vector2(0.5f, 0f), new Vector2(0, 10f), new Vector2(size.x - 16f, 22f));
            tile.caption = UIShapes.Text(capRt, captionText, UITheme.Role.Micro, TextAlignmentOptions.Center, PaletteUI.TextDim);
        }

        tile.underline = UIShapes.Img(plate.transform, "Underline", new Vector2(0.5f, 0f), new Vector2(0, -8f), new Vector2(size.x * 0.4f, 4f), PaletteUI.Amber);
        tile.underline.rectTransform.localScale = new Vector3(0f, 1f, 1f);

        tile.lockIcon = UIShapes.Img(plate.transform, "Lock", new Vector2(1f, 1f), new Vector2(-12f, -12f), new Vector2(28f, 28f), PaletteUI.TextMute,
                                     Resources.Load<Sprite>("UI/Icons/icon_lock"));
        tile.SetLocked(locked);
        tile.Apply(State.Normal, true);
        return tile;
    }

    public void SetLocked(bool locked)
    {
        Locked = locked;
        if (lockIcon) lockIcon.gameObject.SetActive(locked);
        Apply(Current, true);
    }

    /// <summary>Called by the owning screen every Refresh (selected = this index is the screen's Selection).</summary>
    public void SetSelected(bool selected, bool instant = false)
    {
        var s = selected ? State.Selected : hovered ? State.Hover : State.Normal;
        if (s == Current && !instant) return;
        if (s == State.Selected && !instant) UISfx.Play(UISfx.Cue.Move);
        Apply(s, instant);
    }

    void Apply(State s, bool instant)
    {
        Current = s;
        bool sel = s == State.Selected, hov = s == State.Hover;
        Color plateCol = sel ? (Locked ? PaletteUI.A(PaletteUI.TextDim, 0.92f) : PaletteUI.Text)
                       : hov ? PaletteUI.A(PaletteUI.GlassRaised, 0.88f)
                       : PaletteUI.A(PaletteUI.Glass, Locked ? 0.55f : 0.78f);
        Color ink = sel ? PaletteUI.TextOnLight : Locked ? PaletteUI.TextMute : PaletteUI.A(PaletteUI.Text, hov ? 1f : 0.85f);
        float scale = sel ? UITheme.SelectScale : hov ? UITheme.HoverScale : 1f;
        float d = instant ? 0f : sel ? UITheme.TMed : UITheme.TFast;
        Func<float, float> ease = sel ? (Func<float, float>)(k => Ease.OutBack(k)) : Ease.OutCubic;

        UITween.Color(plate, plateCol, d);
        if (icon) UITween.Color(icon, ink, d);
        if (label) label.color = ink;
        if (caption) caption.color = sel ? PaletteUI.A(PaletteUI.TextOnLight, 0.7f) : PaletteUI.TextDim;
        if (glow) UITween.Color(glow, PaletteUI.A(PaletteUI.Text, sel && !Locked ? 0.10f : 0f), d);
        UITween.Scale(transform, scale, d, ease);
        if (underline)
        {
            var u = underline.rectTransform;
            float from = u.localScale.x, to = sel && !Locked ? 1f : 0f;
            UITween.Run(u, UITween.Ch.Custom, d, Ease.OutCubic, k => u.localScale = new Vector3(Mathf.Lerp(from, to, k), 1f, 1f));
        }
    }

    /// <summary>Submit feedback: press squash then the cue (Confirm, or Locked + shake). Returns false when locked.</summary>
    public bool Press()
    {
        if (Locked)
        {
            UISfx.Play(UISfx.Cue.Locked);
            UITween.Shake((RectTransform)transform, 8f, 0.3f);
            return false;
        }
        UISfx.Play(UISfx.Cue.Confirm);
        transform.localScale = Vector3.one * UITheme.PressScale;
        UITween.Scale(transform, UITheme.SelectScale, UITheme.TMed, k => Ease.OutBack(k));
        return true;
    }

    /// <summary>Screen-enter stagger: slide up 24 px + fade, delayed by index * Stagger.</summary>
    public void Intro(float delay)
    {
        var cg = GetComponent<CanvasGroup>();
        if (!cg) cg = gameObject.AddComponent<CanvasGroup>();
        var rt = (RectTransform)transform;
        Vector2 home = rt.anchoredPosition;
        cg.alpha = 0f; rt.anchoredPosition = home + new Vector2(0f, -24f);
        float total = delay + UITheme.TMed;
        UITween.Run(cg, UITween.Ch.Alpha, total, Ease.Linear, k =>
        {
            float t = Mathf.Clamp01((k * total - delay) / UITheme.TMed);
            float e = Ease.OutCubic(t);
            cg.alpha = e; rt.anchoredPosition = home + new Vector2(0f, -24f * (1f - e));
        });
    }

    public void OnPointerEnter(PointerEventData e) { hovered = true; UISfx.Play(UISfx.Cue.Hover); Hovered?.Invoke(this); if (Current == State.Normal) Apply(State.Hover, false); }
    public void OnPointerExit(PointerEventData e) { hovered = false; if (Current == State.Hover) Apply(State.Normal, false); }
    public void OnPointerDown(PointerEventData e) { UITween.Scale(transform, UITheme.PressScale, UITheme.TFast * 0.5f); }
    public void OnPointerUp(PointerEventData e) { UITween.Scale(transform, Current == State.Selected ? UITheme.SelectScale : UITheme.HoverScale, UITheme.TFast); }
    public void OnPointerClick(PointerEventData e) { Clicked?.Invoke(this); }
}
