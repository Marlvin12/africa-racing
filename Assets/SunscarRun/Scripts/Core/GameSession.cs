using System;

public enum Difficulty { Easy, Medium, Hard }

// What one difficulty level changes. Skill only, never the car (GAME_DESIGN_PLAN §3.4): corner speed the AI
// dares, braking decel, how fast it opens the throttle out of corners, mistakes, reaction, aggression.
// paceScale/brakeScale/throttleRate are calibrated on Savanna (T08, Verify.AICalib: median flying AI lap Easy ~47 s,
// Medium ~43 s, Hard ~39.5 s). The GDD's 0.90/0.96/1.00 were guesses: measured, Savanna lap time moves ~25 s per
// unit of μ and only weakly with throttle rate, so the spread needs these lower corner-speed scales.
[Serializable]
public struct DifficultyPreset
{
    public float paceScale;       // × the corner-speed grip μ_ai
    public float brakeScale;      // × planned braking decel
    public float throttleRate;    // max throttle rise per second (slow = gentle corner exits)
    public float mistakeMul;      // × each driver's mistake chance per corner
    public float reactionAdd;     // s added to launch reaction
    public float aggressionMul;   // × each driver's aggression
    public float catchUpBand;     // ± fraction on cornering when > 6 s from the player (off on the final half lap)
    public int playerGridSlot;    // 0-based grid slot for the player (P3 / P4 / P5)
}

// Settings for the current race, readable/writable by the (future) menu. Default Medium.
public static class GameSession
{
    public static Difficulty Difficulty = Difficulty.Medium;
    /// <summary>Circuit Race (6 cars, track laps) or Time Trial (solo). RaceManager reads it on scene load.</summary>
    public static RaceMode Mode = RaceMode.CircuitRace;
    /// <summary>Time Trial lap count; 0 = unlimited (the session ends with Esc → END SESSION).</summary>
    public static int TimeTrialLaps = 0;
    /// <summary>Car id the records are keyed on (one car tonight).</summary>
    public static string CarId = "gt3r";
    /// <summary>Circuit Race lap count; 0 = the track's default (TrackConfig.laps). The menu sets 1 / 3 / 5.</summary>
    public static int Laps = 0;
    /// <summary>Player body paint chosen in the garage; null keeps the scene's own (Kente Teal).</summary>
    public static UnityEngine.Color? Paint = null;
    /// <summary>Track id the menu last started ("savanna" / "mbare").</summary>
    public static string TrackId = "";

    public const string VolumeKey = "sunscar.volume";
    /// <summary>Master volume 0..1 (PlayerPrefs), applied on AudioListener.volume so every source follows it.</summary>
    public static float MasterVolume
    {
        get => UnityEngine.Mathf.Clamp01(UnityEngine.PlayerPrefs.GetFloat(VolumeKey, 1f));
        set { UnityEngine.PlayerPrefs.SetFloat(VolumeKey, UnityEngine.Mathf.Clamp01(value)); UnityEngine.PlayerPrefs.Save(); ApplySettings(); }
    }
    public static void ApplySettings() { UnityEngine.AudioListener.volume = MasterVolume; GameSettings.Apply(); }

    /// <summary>Cornering catch-up band on/off (calibration runs turn it off).</summary>
    public static bool CatchUp = true;

    public static DifficultyPreset Preset => For(Difficulty);

    public static DifficultyPreset For(Difficulty d) => Presets[(int)d];

    /// <summary>Easy, Medium, Hard (tunable at runtime; the menu only reads them).</summary>
    public static readonly DifficultyPreset[] Presets =
    {
        new DifficultyPreset { paceScale = 0.42f, brakeScale = 0.65f, throttleRate = 0.5f, mistakeMul = 2f, reactionAdd = 0.25f, aggressionMul = 0.5f, catchUpBand = 0.04f, playerGridSlot = 2 },
        new DifficultyPreset { paceScale = 0.51f, brakeScale = 0.85f, throttleRate = 0.9f, mistakeMul = 1f, reactionAdd = 0.10f, aggressionMul = 0.85f, catchUpBand = 0.025f, playerGridSlot = 3 },
        new DifficultyPreset { paceScale = 0.62f, brakeScale = 1.00f, throttleRate = 2.0f, mistakeMul = 0.5f, reactionAdd = 0f, aggressionMul = 1f, catchUpBand = 0.01f, playerGridSlot = 4 },
    };
}
