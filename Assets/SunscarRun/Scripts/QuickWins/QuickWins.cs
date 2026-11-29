using UnityEngine;

// D7 entry point. RaceHUD.Start calls QuickWins.Attach once (patches/RaceHUD.diff), after the minimap is built, so no
// BuildScene or scene change is needed: every piece is created at runtime on the HUD canvas.
//   1 WrongWayWarning   all modes (needs a TrackPath)
//   2 lap toasts        inside RaceHUD.OnLap (LapToastRules); nothing to attach
//   3 RivalCallouts     Circuit Race
//   4 NameTags          Circuit Race
//   5 PodiumConfetti    all modes, own canvas above the results
public static class QuickWins
{
    public struct Parts
    {
        public WrongWayWarning wrongWay;
        public RivalCallouts callouts;
        public NameTags tags;
        public PodiumConfetti confetti;
    }

    /// <summary>The parts attached to the current race HUD (tests read them).</summary>
    public static Parts Current;

    public static Parts Attach(RaceHUD hud, Transform hudCanvas, RaceManager loop, CarController car, PositionTracker tracker)
    {
        var parts = new Parts();
        if (!hud || !hudCanvas || !loop) return Current = parts;
        var path = tracker && tracker.path ? tracker.path : Object.FindFirstObjectByType<TrackPath>();
        parts.tags = NameTags.Create(hudCanvas, loop);
        if (car && path && path.Count > 2) parts.wrongWay = WrongWayWarning.Create(hudCanvas, loop, car, path);
        if (tracker) parts.callouts = RivalCallouts.Create(hudCanvas, loop, tracker);
        parts.confetti = PodiumConfetti.Create(hud.transform, loop);   // a root canvas (nested canvases ignore sortingOrder)
        return Current = parts;
    }
}
