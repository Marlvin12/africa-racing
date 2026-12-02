using System.Collections.Generic;
using UnityEngine;

// D7 quick win 3: rival callouts, Circuit Race only. "TENDAI  0.8 S BEHIND · DEFEND" when an armed rival closes inside
// 1.0 s from behind, "KWAME  0.9 S AHEAD · CHASE" when you close on the car ahead. Rules: RivalCalloutRules
// (QuickWinRules.cs). Gaps use the leaderboard's formula (progress difference / max(15 m/s, the trailing car's speed)),
// sampled at 4 Hz. F2 (BP P1-5): callouts go through RaceHUD's ToastQueue at Callout priority (one toast on screen);
// the own toast slot is only a fallback when there is no RaceHUD.
public class RivalCallouts : MonoBehaviour
{
    public RaceManager loop;
    public PositionTracker tracker;
    public readonly RivalCalloutRules Rules = new RivalCalloutRules();
    public float sampleEvery = 0.25f;

    Toast toast;
    RaceHUD hud;
    readonly Dictionary<Racer, int> ids = new Dictionary<Racer, int>();
    readonly List<string> names = new List<string>();
    float next;

    /// <summary>Last callout as "TITLE|SUB" (tests), empty before the first.</summary>
    public string LastCallout { get; private set; } = "";
    /// <summary>Gaps from the last sample (s; -1 = no car there). Tests compare them with the board.</summary>
    public float GapAhead { get; private set; } = -1f;
    public float GapBehind { get; private set; } = -1f;

    public static RivalCallouts Create(Transform canvas, RaceManager loop, PositionTracker tracker)
    {
        var go = new GameObject("Rival Callouts");
        go.transform.SetParent(canvas, false);
        var c = go.AddComponent<RivalCallouts>();
        c.loop = loop; c.tracker = tracker;
        c.hud = canvas.GetComponentInParent<RaceHUD>();
        if (!c.hud) c.toast = Toast.Create(canvas, new Vector2(1f, 1f), new Vector2(-UITheme.HudGutter, -292f));
        return c;
    }

    void Start()
    {
        if (!loop || !tracker || loop.mode != RaceMode.CircuitRace) { enabled = false; return; }
        foreach (var r in loop.Racers)
        {
            if (!r || ids.ContainsKey(r)) continue;
            ids[r] = names.Count;
            names.Add(r.BoardCode);   // B18a (A130): the board's 3-letter code, not the first name
        }
    }

    void Update()
    {
        if (loop.State != RaceState.Running || loop.Paused || Time.unscaledTime < next) return;
        next = Time.unscaledTime + sampleEvery;
        if (!Measure(out int aId, out int bId)) return;
        var kind = Rules.Evaluate(loop.RaceTime, aId, GapAhead, bId, GapBehind, out int rival, out float gap);
        if (kind == CalloutKind.None || rival < 0 || rival >= names.Count) return;
        string title = $"{names[rival]}  {gap:0.0} S {(kind == CalloutKind.Behind ? "BEHIND" : "AHEAD")}";
        string sub = kind == CalloutKind.Behind ? "DEFEND" : "CHASE";
        LastCallout = title + "|" + sub;
        var accent = kind == CalloutKind.Behind ? PaletteUI.Negative : PaletteUI.Positive;
        if (hud) hud.ShowToast(title, sub, accent);
        else if (toast) toast.Show(title, sub, accent, 2.4f);
    }

    /// <summary>Samples the gaps to the cars directly ahead / behind the player (sets GapAhead / GapBehind, -1 = none).
    /// False when the player is not racing. Public so the tests can compare it with the board formula on the same frame.</summary>
    public bool Measure(out int aId, out int bId)
    {
        aId = bId = -1;
        GapAhead = GapBehind = -1f;
        var order = tracker.Standings;
        int me = -1;
        for (int i = 0; i < order.Count; i++) if (order[i].racer && order[i].racer.isPlayer) { me = i; break; }
        if (me < 0 || order[me].racer.Finished) return false;
        var mine = order[me];
        if (me > 0)
        {
            var a = order[me - 1];
            if (a.racer && !a.racer.Finished && ids.TryGetValue(a.racer, out aId))
                GapAhead = (a.progress - mine.progress) / Mathf.Max(15f, mine.car ? mine.car.Speed : 15f);
            else aId = -1;
        }
        if (me + 1 < order.Count)
        {
            var b = order[me + 1];
            if (b.racer && !b.racer.Finished && ids.TryGetValue(b.racer, out bId))
                GapBehind = (mine.progress - b.progress) / Mathf.Max(15f, b.car ? b.car.Speed : 15f);
            else bId = -1;
        }
        return true;
    }
}
