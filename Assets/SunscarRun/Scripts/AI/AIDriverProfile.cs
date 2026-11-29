using System;
using UnityEngine;

public enum AIDifficulty { Rookie, Pro, Ace }

// Who is driving. Difficulty changes skill, never engine power: every AI car has the same
// CarController numbers as the player.
[Serializable]
public class AIDriverProfile
{
    public string driverName = "Driver";
    public Color paint = Color.white;
    [Range(0f, 1f)] public float cornering = 0.5f;     // → lateral grip the driver dares use, 0.9–1.4 g
    [Range(0f, 1f)] public float brakingSkill = 0.5f;  // → how late/hard they brake, 6–10 m/s² planned decel
    [Range(0f, 1f)] public float aggression = 0.5f;    // → follow gap, how far they swing out to pass
    [Range(0.05f, 1f)] public float reactionTime = 0.3f; // seconds: launch delay, avoidance response
    [Range(0f, 0.2f)] public float mistakeChance = 0.03f; // chance per second of a small error

    public float LateralG => Mathf.Lerp(0.9f, 1.4f, cornering);
    public float PlannedDecel => Mathf.Lerp(6f, 10f, brakingSkill);

    public static AIDriverProfile Preset(AIDifficulty d, string name, Color paint)
    {
        var p = new AIDriverProfile { driverName = name, paint = paint };
        switch (d)
        {
            case AIDifficulty.Rookie:
                p.cornering = 0.3f; p.brakingSkill = 0.3f; p.aggression = 0.25f; p.reactionTime = 0.45f; p.mistakeChance = 0.06f; break;
            case AIDifficulty.Pro:
                p.cornering = 0.6f; p.brakingSkill = 0.6f; p.aggression = 0.5f; p.reactionTime = 0.3f; p.mistakeChance = 0.03f; break;
            case AIDifficulty.Ace:
                p.cornering = 0.9f; p.brakingSkill = 0.9f; p.aggression = 0.8f; p.reactionTime = 0.18f; p.mistakeChance = 0.01f; break;
        }
        return p;
    }
}
