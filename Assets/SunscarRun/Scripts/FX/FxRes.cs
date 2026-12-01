using UnityEngine;

// B16: shared FX assets from Resources/FX (F5 flipbooks: Kenney Particle Pack smoke CC0, generated spark/ember/grit),
// loaded once and cached. Missing assets return null and callers keep their scene-built look.
public static class FxRes
{
    static Material smoke, grit, streak, ember;
    static Texture2D tread;
    static bool looked;

    static void Look()
    {
        if (looked) return;
        looked = true;
        smoke = Resources.Load<Material>("FX/SmokeFlipbook");
        grit = Resources.Load<Material>("FX/GritRoost");
        streak = Resources.Load<Material>("FX/SparkStreak");
        ember = Resources.Load<Material>("FX/SparkEmber");
        tread = Resources.Load<Texture2D>("FX/SkidTread");
    }

    public static Material Smoke { get { Look(); return smoke; } }
    public static Material Grit { get { Look(); return grit; } }
    public static Material SparkStreak { get { Look(); return streak; } }
    public static Material SparkEmber { get { Look(); return ember; } }
    public static Texture2D SkidTread { get { Look(); return tread; } }

    /// <summary>4×4 flipbook over the particle's life (frame 2 → 15: the first frames of the Kenney sheet are specks).</summary>
    public static void Flipbook(ParticleSystem ps, float from = 0.12f)
    {
        var ts = ps.textureSheetAnimation;
        ts.enabled = true; ts.mode = ParticleSystemAnimationMode.Grid;
        ts.numTilesX = 4; ts.numTilesY = 4; ts.animation = ParticleSystemAnimationType.WholeSheet;
        ts.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, from, 1f, 0.999f));
        ts.cycleCount = 1;
    }

    /// <summary>Dust base colour per track (laterite on Savanna, red-grey street dust in Mbare, pale sand elsewhere).</summary>
    public static Color TrackDust(string scene)
    {
        if (scene.Contains("Savanna")) return new Color(0.84f, 0.68f, 0.52f);
        if (scene.Contains("Mbare")) return new Color(0.66f, 0.56f, 0.46f);
        if (scene.Contains("Victoria")) return new Color(0.70f, 0.64f, 0.54f);
        return new Color(0.80f, 0.74f, 0.64f);
    }
}
