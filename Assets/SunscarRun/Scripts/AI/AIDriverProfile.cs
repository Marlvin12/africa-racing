using System;
using UnityEngine;

// Who is driving (GAME_DESIGN_PLAN §3.2). Skill, never engine power: every AI car has the same CarController
// numbers as the player. Difficulty (GameSession) scales these on top.
[Serializable]
public class AIDriverProfile
{
    public string driverName = "Driver";
    public int number;
    public string code = "AI";
    public string team = "";
    public Color paint = Palette.White;
    [Range(0f, 1f)] public float cornering = 0.88f;     // μ_ai = aiGripG × (0.84 + 0.16·cornering) × paceScale
    [Range(0f, 1f)] public float braking = 0.86f;       // a_b = lerp(6.5, 10.5, braking) × brakeScale
    [Range(0f, 1f)] public float aggression = 0.5f;     // pass swing, follow gap, late-braking bonus
    [Range(0.05f, 1f)] public float reactionTime = 0.25f; // s: launch delay; steering low-pass = reaction × 0.5
    [Range(0f, 0.2f)] public float mistakePerCorner = 0.025f; // outbrake 50 % / lift 30 % / wobble 20 %
    public float launchReactionScale = 1f;              // Amara: great starts (× 0.6)
    [Range(0f, 1f)] public float nitroUse = 0.5f;       // chance to boost on a long straight (TECH_PLAN §2); same NitroSystem as the player

    public float CornerFactor => 0.84f + 0.16f * cornering;
    public float BaseDecel => Mathf.Lerp(6.5f, 10.5f, braking);

    /// <summary>The five rivals, in GAME_DESIGN_PLAN §3.2 order.</summary>
    public static AIDriverProfile[] Roster() => new[]
    {
        new AIDriverProfile { driverName = "Tendai \"Tidza\" Moyo", number = 7,  code = "MOY", team = "Musika Motorsport", paint = Palette.AiZimYellow,
                              cornering = 0.94f, braking = 0.90f, aggression = 0.60f, reactionTime = 0.18f, mistakePerCorner = 0.015f, nitroUse = 0.70f },
        new AIDriverProfile { driverName = "Chipo Ndlovu",         number = 22, code = "NDL", team = "Kopje Racing",      paint = Palette.Jacaranda,
                              cornering = 0.90f, braking = 0.96f, aggression = 0.30f, reactionTime = 0.20f, mistakePerCorner = 0.010f, nitroUse = 0.45f },
        new AIDriverProfile { driverName = "Farai Mutasa",         number = 11, code = "MUT", team = "Zambezi Speed",     paint = Palette.FallsBlue,
                              cornering = 0.86f, braking = 0.78f, aggression = 0.85f, reactionTime = 0.22f, mistakePerCorner = 0.050f, nitroUse = 0.85f },
        new AIDriverProfile { driverName = "Kwame Asante",         number = 33, code = "ASA", team = "Gold Coast GT",     paint = Palette.KenteOrange,
                              cornering = 0.88f, braking = 0.86f, aggression = 0.50f, reactionTime = 0.25f, mistakePerCorner = 0.025f, nitroUse = 0.55f },
        new AIDriverProfile { driverName = "Amara Okafor",         number = 5,  code = "OKA", team = "Lagos Lightning",   paint = Palette.FlameRed,
                              cornering = 0.82f, braking = 0.84f, aggression = 0.70f, reactionTime = 0.30f, mistakePerCorner = 0.060f, launchReactionScale = 0.6f, nitroUse = 0.75f },
    };

    /// <summary>Mid-pack brain for the player's car (after the finish, and the test autopilot). No mistakes.</summary>
    public static AIDriverProfile PlayerBrain() => new AIDriverProfile
    {
        driverName = "You", number = 1, code = "YOU", team = "Sunscar Independent", paint = Palette.CarPrimary,
        cornering = 0.88f, braking = 0.86f, aggression = 0.4f, reactionTime = 0.2f, mistakePerCorner = 0f, nitroUse = 0.6f,
    };
}
