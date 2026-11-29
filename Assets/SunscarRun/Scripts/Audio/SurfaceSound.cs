// SurfaceSound — what a wheel is rolling on, for the road layers (RoadNoiseSynth). D3, docs/WORLD_AUDIO_PLAN.md §2.
// Classification is cached per collider (first sight only touches the name / components; later lookups are a
// Dictionary hit with no allocation). Add a SurfaceSound component to a surface collider to override the guess.
// Fallback rules match what BuildScene creates today:
//   name contains "Curb" → Curb · "(cobble)" → Cobble (Cape Town Bo-Kaap) · "(wet)" → Wet (Vic Falls rainforest)
//   no Surface → Rough · Surface.topSpeedFactor < 0.9 → Rough (ground, verge) · Surface.kicksDust → Dirt (Savanna laterite road)
//   otherwise Asphalt (Mbare / Vic Falls / Cape Town tar and asphalt run-off).
using System.Collections.Generic;
using UnityEngine;

public enum SurfaceKind { Asphalt = 0, Wet = 1, Cobble = 2, Curb = 3, Dirt = 4, Rough = 5 }

public class SurfaceSound : MonoBehaviour
{
    public SurfaceKind kind = SurfaceKind.Asphalt;

    public const int KindCount = 6;
    static readonly Dictionary<Collider, SurfaceKind> cache = new Dictionary<Collider, SurfaceKind>(64);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        cache.Clear();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => cache.Clear();

    public static int CacheCount => cache.Count;

    public static SurfaceKind Classify(Collider col)
    {
        if (!col) return SurfaceKind.Rough;
        if (cache.TryGetValue(col, out var k)) return k;
        k = Guess(col);
        cache[col] = k;
        return k;
    }

    static SurfaceKind Guess(Collider col)
    {
        var o = col.GetComponentInParent<SurfaceSound>();
        if (o) return o.kind;
        string n = col.gameObject.name;
        if (n.IndexOf("Curb", System.StringComparison.OrdinalIgnoreCase) >= 0) return SurfaceKind.Curb;
        if (n.IndexOf("cobble", System.StringComparison.OrdinalIgnoreCase) >= 0) return SurfaceKind.Cobble;
        if (n.IndexOf("(wet)", System.StringComparison.OrdinalIgnoreCase) >= 0) return SurfaceKind.Wet;
        var s = col.GetComponentInParent<Surface>();
        if (!s) return SurfaceKind.Rough;
        if (s.topSpeedFactor < 0.9f) return SurfaceKind.Rough;
        if (s.kicksDust) return SurfaceKind.Dirt;
        return SurfaceKind.Asphalt;
    }
}
