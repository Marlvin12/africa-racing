using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// D7 quick win 4: name tags over the AI cars ("P2  TENDAI" + livery bar), Circuit Race only. A glass pill floats
// `height` m above each car, scales from 1.0 to 0.7 with distance, fades out between fadeFrom and maxDistance, hides
// behind the camera, closer than minDistance (it would cover the car you are fighting) and behind walls (a linecast
// against static colliders every occlusionEvery s, round-robin). Hidden in pause and after the player's finish.
// Setting: PlayerPrefs sunscar.nameTags (1 on, default). Per frame: positions + alpha only; text changes only when a
// position changes (TMP SetText with a number, no garbage).
public class NameTags : MonoBehaviour
{
    public const string Pref = "sunscar.nameTags";
    public static bool On
    {
        get => PlayerPrefs.GetInt(Pref, 1) != 0;
        set { PlayerPrefs.SetInt(Pref, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public RaceManager loop;
    public float height = 1.75f, minDistance = 7f, fadeFrom = 35f, maxDistance = 70f, occlusionEvery = 0.1f;   // B18a (A130): was 60 / 90 m

    class Tag
    {
        public Racer racer;
        public RectTransform rt;
        public CanvasGroup cg;
        public TMP_Text pos;
        public int shownPos = -1;
        public bool occluded;
        public Vector2 screen;
        public float dist, alpha, scale = 1f;
    }

    readonly List<Tag> tags = new List<Tag>();
    Canvas canvas;
    RectTransform root;
    Camera cam;
    int occIndex;
    float occNext;
    int[] order = new int[0];   // tag indices far → near (sibling order: near tags draw on top)

    public int Count => tags.Count;
    /// <summary>Tags drawn this frame (alpha > 0).</summary>
    public int VisibleCount { get; private set; }

    /// <summary>Tag i: the racer, whether it is drawn, and its canvas position in screen pixels (tests).</summary>
    public Racer RacerAt(int i) => tags[i].racer;
    public bool VisibleAt(int i) => tags[i].cg.alpha > 0.001f;
    public Vector2 ScreenAt(int i) => tags[i].screen;
    /// <summary>Tag i would be drawn but is hidden because it overlaps a nearer car's tag.</summary>
    public bool DeclutteredAt(int i) => tags[i].alpha > 0.001f && tags[i].cg.alpha <= 0.001f;

    public static NameTags Create(Transform canvasTf, RaceManager loop)
    {
        var rootRt = UIShapes.RT(canvasTf, "Name Tags", new Vector2(0f, 0f), Vector2.zero, Vector2.zero);
        UIShapes.Stretch(rootRt);
        rootRt.SetAsFirstSibling();   // under every HUD plate
        var n = rootRt.gameObject.AddComponent<NameTags>();
        n.loop = loop; n.root = rootRt; n.canvas = canvasTf.GetComponentInParent<Canvas>();
        return n;
    }

    void Start()
    {
        if (!loop || loop.mode != RaceMode.CircuitRace) { enabled = false; return; }
        foreach (var r in loop.Racers)
        {
            if (!r || r.isPlayer) continue;
            var paint = r.GetComponentInChildren<CarPaint>();
            Color livery = paint && paint.solid ? paint.color : PaletteUI.Amber;
            var plate = UIShapes.Glass(root, "Tag " + r.driverName, new Vector2(0f, 0f), Vector2.zero, new Vector2(170f, 34f), 0.7f);
            plate.rectTransform.pivot = new Vector2(0.5f, 0f);
            var t = new Tag { racer = r, rt = plate.rectTransform, cg = plate.gameObject.AddComponent<CanvasGroup>() };
            t.cg.alpha = 0f; t.cg.blocksRaycasts = false; t.cg.interactable = false;
            UIShapes.Img(plate.transform, "Livery", new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(4f, 22f), livery);
            var pRt = UIShapes.RT(plate.transform, "Pos", new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(44f, 34f));
            t.pos = UIShapes.Text(pRt, "", UITheme.Role.H3, TextAlignmentOptions.Left);
            t.pos.fontSize = 22f;
            var nRt = UIShapes.RT(plate.transform, "Name", new Vector2(0f, 0.5f), new Vector2(58f, 0f), new Vector2(106f, 34f));
            var name = UIShapes.Text(nRt, r.BoardCode, UITheme.Role.Caption, TextAlignmentOptions.Left);   // B18a (A130): board code
            name.fontSize = 20f; name.characterSpacing = 4f;
            tags.Add(t);
        }
        order = new int[tags.Count];
        for (int i = 0; i < order.Length; i++) order[i] = i;
    }

    // B18a (A130): positioned in Canvas.willRenderCanvases (after Cinemachine has moved the camera in LateUpdate), not in
    // LateUpdate, so a tag never trails the camera by a frame (that lag made tags swim at speed and failed posBad).
    void OnEnable() { Canvas.willRenderCanvases += Tick; }
    void OnDisable() { Canvas.willRenderCanvases -= Tick; }
    int tickFrame = -1;

    void Tick()
    {
        if (tickFrame == Time.frameCount || !this || !isActiveAndEnabled) return;
        tickFrame = Time.frameCount;
        if (!cam || !cam.isActiveAndEnabled) cam = Camera.main;
        bool live = cam && On && (loop.State == RaceState.Running || loop.State == RaceState.Countdown) && !loop.Paused;
        float scale = canvas ? Mathf.Max(1e-4f, canvas.scaleFactor) : 1f;
        Vector3 camPos = cam ? cam.transform.position : Vector3.zero;

        // occlusion: one tag per step, round-robin
        if (live && tags.Count > 0 && Time.unscaledTime >= occNext)
        {
            occNext = Time.unscaledTime + occlusionEvery / tags.Count;
            occIndex = (occIndex + 1) % tags.Count;
            var ot = tags[occIndex];
            if (ot.racer)
            {
                Vector3 p = ot.racer.transform.position + Vector3.up * (height * 0.6f);
                ot.occluded = Physics.Linecast(camPos, p, out var hit, ~(1 << 2), QueryTriggerInteraction.Ignore) && hit.collider && !hit.collider.attachedRigidbody;
            }
        }

        int vis = 0;
        for (int i = 0; i < tags.Count; i++)
        {
            var t = tags[i];
            float alpha = 0f;
            if (live && t.racer && t.racer.gameObject.activeInHierarchy)
            {
                Vector3 w = t.racer.transform.position + Vector3.up * height;
                Vector3 sp = cam.WorldToScreenPoint(w);
                float dist = (w - camPos).magnitude;
                t.dist = dist;
                if (sp.z > 0f && dist >= minDistance && dist <= maxDistance && !t.occluded)
                {
                    alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeFrom, maxDistance, dist));
                    t.screen = new Vector2(sp.x, sp.y);
                    t.rt.anchoredPosition = t.screen / scale;
                    float s = Mathf.Lerp(1f, 0.62f, Mathf.InverseLerp(minDistance, maxDistance, dist));
                    t.scale = s;
                    t.rt.localScale = new Vector3(s, s, 1f);
                    int p = t.racer.Position;
                    if (p != t.shownPos) { t.shownPos = p; t.pos.SetText("P{0}", p); }
                }
            }
            t.alpha = alpha;
        }
        // declutter (R2; B18a A130: overlap box from each tag's real scaled size, 170 × 34 px): a tag that overlaps a
        // nearer car's tag is hidden, so a far pack does not merge into one strip
        for (int i = 0; i < tags.Count; i++)
        {
            var t = tags[i];
            float alpha = t.alpha;
            for (int j = 0; alpha > 0f && j < tags.Count; j++)
            {
                var o = tags[j];
                if (j != i && o.alpha > 0f && (o.dist < t.dist || (o.dist == t.dist && j < i))
                    && Mathf.Abs(o.screen.x - t.screen.x) < 85f * (t.scale + o.scale) * scale
                    && o.screen.y - t.screen.y < 36f * t.scale * scale && t.screen.y - o.screen.y < 36f * o.scale * scale) alpha = 0f;
            }
            if (!Mathf.Approximately(t.cg.alpha, alpha)) t.cg.alpha = alpha;
            if (alpha > 0.001f) vis++;
        }
        // depth sort (B18a, A130): far tags first in the sibling order so a nearer tag always draws on top; insertion sort
        // on a cached index array, SetSiblingIndex only for tags whose slot changed (no garbage, rare canvas rebuilds)
        for (int i = 1; i < order.Length; i++)
        {
            int k = order[i], j = i - 1;
            while (j >= 0 && tags[order[j]].dist < tags[k].dist) { order[j + 1] = order[j]; j--; }
            order[j + 1] = k;
        }
        for (int i = 0; i < order.Length; i++)
        {
            var rt = tags[order[i]].rt;
            if (rt.GetSiblingIndex() != i) rt.SetSiblingIndex(i);
        }
        VisibleCount = vis;
    }
}
