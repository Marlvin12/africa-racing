using UnityEngine;

// Driver level (docs/UI_POLISH_PLAN.md §4.11, owner default §10a.3): XP = credits earned ÷ 10; going from level n to
// n + 1 needs 1000 · 1.25^n XP. Stored in PlayerPrefs (sunscar.xp = XP inside the current level, sunscar.level >= 1).
public static class PlayerLevel
{
    const string KXp = "sunscar.xp", KLevel = "sunscar.level";

    /// <summary>XP collected inside the current level.</summary>
    public static int Xp => Mathf.Max(0, PlayerPrefs.GetInt(KXp, 0));
    public static int Level => Mathf.Max(1, PlayerPrefs.GetInt(KLevel, 1));

    /// <summary>XP needed to go from level n to n + 1.</summary>
    public static int XpForLevel(int n) => Mathf.RoundToInt(1000f * Mathf.Pow(1.25f, Mathf.Max(1, n)));

    /// <summary>Progress toward the next level, 0..1.</summary>
    public static float Progress01 => Mathf.Clamp01(Xp / (float)XpForLevel(Level));

    /// <summary>Adds credits ÷ 10 XP, levels up as often as it fills, saves. Returns the number of level-ups.</summary>
    public static int Award(int credits)
    {
        int before = Level, level = before, xp = Xp + Mathf.Max(0, credits) / 10;
        while (xp >= XpForLevel(level)) { xp -= XpForLevel(level); level++; }
        PlayerPrefs.SetInt(KXp, xp); PlayerPrefs.SetInt(KLevel, level); PlayerPrefs.Save();
        return level - before;
    }
}
