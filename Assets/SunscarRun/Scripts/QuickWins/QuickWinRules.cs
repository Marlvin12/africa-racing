// D7 quick wins: the decision rules, kept free of UnityEngine so Tests/QuickWinsLogicTests.cs can run them headless
// (Unity-bundled dotnet, see check.sh). The MonoBehaviours in this folder only feed them numbers and draw the result.
using System;

/// <summary>WRONG WAY (UI_POLISH_PLAN §4.9, RESEARCH #11): the car is driven forward (signed forward speed above
/// <see cref="minSpeed"/>) with its heading against the track tangent (dot below <see cref="dotOn"/>) for
/// <see cref="onSeconds"/>. It clears once the heading has pointed along the track (dot above <see cref="dotOff"/>) for
/// <see cref="offSeconds"/>. Reversing out of a wall (forward speed negative) never triggers it.</summary>
public sealed class WrongWayDetector
{
    public float onSeconds = 1.5f, offSeconds = 0.5f, minSpeed = 5f, dotOn = -0.5f, dotOff = 0f;
    float wrongT, rightT;
    public bool Showing { get; private set; }

    public void Reset() { wrongT = rightT = 0f; Showing = false; }

    /// <param name="forwardSpeed">CarController.Speed (m/s, signed along the car's heading)</param>
    /// <param name="headingDot">dot(flat heading, track tangent) in -1..1</param>
    public bool Step(float dt, float forwardSpeed, float headingDot)
    {
        if (dt <= 0f) return Showing;
        bool wrong = forwardSpeed > minSpeed && headingDot < dotOn;
        wrongT = wrong ? wrongT + dt : 0f;
        rightT = headingDot > dotOff ? rightT + dt : 0f;
        if (!Showing && wrongT >= onSeconds) { Showing = true; rightT = 0f; }
        else if (Showing && rightT >= offSeconds) { Showing = false; wrongT = 0f; }
        return Showing;
    }
}

public enum LapToastKind { None, TimeSet, PersonalBest, LapRecord, FastestLap }

/// <summary>Which toast a completed player lap earns (replaces RaceHUD.OnLap's NEW RECORD / FASTEST LAP pair, whose
/// NEW RECORD branch could never fire mid-race because RaceManager.NewBest is only set at the finish).</summary>
public static class LapToastRules
{
    /// <param name="timeTrial">Time Trial (PB logic) vs Circuit Race (record / fastest-lap logic)</param>
    /// <param name="lap">the lap just completed (s)</param>
    /// <param name="pbCountBefore">RaceManager.PersonalBests before this lap</param>
    /// <param name="pbCountAfter">RaceManager.PersonalBests after it (TT: +1 means this lap is a new PB)</param>
    /// <param name="prevBest">TT: the PB lap before this one (0 = none). Race: unused.</param>
    /// <param name="recordAtStart">Race: the saved lap record when the race started (0 = none)</param>
    /// <param name="playerBestBefore">Race: the player's best lap of this race before this one (0 = none)</param>
    /// <param name="othersBest">Race: the fastest lap any other car has set so far (0 = none)</param>
    /// <param name="cars">cars in the race (the fastest-lap toast needs a field)</param>
    /// <param name="delta">this lap minus the time it beat (negative), NaN when there is nothing to compare</param>
    public static LapToastKind Pick(bool timeTrial, float lap, int pbCountBefore, int pbCountAfter, float prevBest,
                                    float recordAtStart, float playerBestBefore, float othersBest, int cars, out float delta)
    {
        delta = float.NaN;
        if (lap <= 0f) return LapToastKind.None;
        if (timeTrial)
        {
            if (pbCountAfter <= pbCountBefore) return LapToastKind.None;
            if (prevBest <= 0f) return LapToastKind.TimeSet;
            delta = lap - prevBest;
            return LapToastKind.PersonalBest;
        }
        float mine = playerBestBefore > 0f ? playerBestBefore : float.MaxValue;
        if (recordAtStart > 0f)
        {
            float target = Math.Min(recordAtStart, mine);
            if (lap < target) { delta = lap - target; return LapToastKind.LapRecord; }
        }
        if (cars > 1 && lap < mine && (othersBest <= 0f || lap < othersBest))
        {
            float beat = Math.Min(mine, othersBest > 0f ? othersBest : float.MaxValue);
            if (beat < float.MaxValue) delta = lap - beat;
            return LapToastKind.FastestLap;
        }
        return LapToastKind.None;
    }

    /// <summary>"-0.42" / "+0.10" (ASCII sign: the HUD fonts' minus is the hyphen); empty for NaN.</summary>
    public static string Delta(float d) => float.IsNaN(d) ? "" : (d < 0f ? "-" : "+") + Math.Abs(d).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
}

public enum CalloutKind { None, Behind, Ahead }

/// <summary>Rival callouts ("TENDAI  0.8 S BEHIND"). A rival arms once its gap is at or above <see cref="rearmGap"/> and
/// fires when it comes inside <see cref="triggerGap"/>, so a car you just passed (tiny gap, never armed) is silent.
/// One callout per <see cref="cooldown"/> s, none in the first <see cref="quietStart"/> s (the start pack).</summary>
public sealed class RivalCalloutRules
{
    public float triggerGap = 1.0f, rearmGap = 1.5f, cooldown = 8f, quietStart = 8f;
    int aheadId = -1, behindId = -1;
    bool aheadArmed, behindArmed;
    float lastAt = -1e9f;
    public int Fired { get; private set; }

    public void Reset() { aheadId = behindId = -1; aheadArmed = behindArmed = false; lastAt = -1e9f; Fired = 0; }

    /// <summary>ids: any stable per-racer int (-1 = no car there). gaps in seconds (ignored when the id is -1).</summary>
    public CalloutKind Evaluate(float raceTime, int aheadRival, float gapAhead, int behindRival, float gapBehind, out int rival, out float gap)
    {
        rival = -1; gap = 0f;
        if (aheadRival != aheadId) { aheadId = aheadRival; aheadArmed = false; }
        if (behindRival != behindId) { behindId = behindRival; behindArmed = false; }
        if (aheadId >= 0 && gapAhead >= rearmGap) aheadArmed = true;
        if (behindId >= 0 && gapBehind >= rearmGap) behindArmed = true;
        if (raceTime < quietStart || raceTime - lastAt < cooldown) return CalloutKind.None;
        // a car closing from behind is the more urgent of the two
        if (behindId >= 0 && behindArmed && gapBehind < triggerGap)
        {
            behindArmed = false; lastAt = raceTime; Fired++; rival = behindId; gap = gapBehind;
            return CalloutKind.Behind;
        }
        if (aheadId >= 0 && aheadArmed && gapAhead < triggerGap)
        {
            aheadArmed = false; lastAt = raceTime; Fired++; rival = aheadId; gap = gapAhead;
            return CalloutKind.Ahead;
        }
        return CalloutKind.None;
    }

    /// <summary>"Tendai \"Tidza\" Moyo" → "TENDAI" (first word, no nickname quotes).</summary>
    public static string ShortName(string driverName)
    {
        if (string.IsNullOrEmpty(driverName)) return "";
        string s = driverName.Trim();
        int sp = s.IndexOf(' ');
        if (sp > 0) s = s.Substring(0, sp);
        return s.Trim('"', '\'').ToUpperInvariant();
    }
}

/// <summary>Podium confetti fires on a Circuit Race podium, and in solo modes (Time Trial, Drift) on a new best or a
/// new medal. Never on a plain finish.</summary>
public static class ConfettiRule
{
    public static bool ShouldFire(bool circuitRace, int finishPosition, int podiumPlaces, bool newBest, bool newMedal) =>
        circuitRace ? finishPosition >= 1 && finishPosition <= podiumPlaces : newBest || newMedal;
}
