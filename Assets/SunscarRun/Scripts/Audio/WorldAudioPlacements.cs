// WorldAudioPlacements — the ambience emitters per track (D3, docs/WORLD_AUDIO_PLAN.md §3, table 3.2).
// Coordinates are world metres, computed from the AgentScripts/BuildScene.cs centrelines (same Catmull-Rom + 2 m
// resample; Savanna recentred, the others not) at the arcs / sides listed in the plan. `snap` = raycast to the
// ground at runtime and add `h`; otherwise y is absolute (falls curtain, sea level).
// WorldAudio spawns these at Start for the TrackConfig.trackId, plus up to maxAutoCrowd Crowd emitters clustered from
// the scene's Crowd components (hairpin and waterfront spectators) that are not already covered by a table entry.
using UnityEngine;

public struct AmbienceSpec
{
    public string name;
    public AmbienceKind kind;
    public Vector3 pos;
    public float level, minDistance, maxDistance;
    public bool follow, snap;
    public Vector3[] line;   // world space; for snap specs y is a height above ground
}

public static class WorldAudioPlacements
{
    static AmbienceSpec P(string n, AmbienceKind k, float x, float z, float h, float level, float min, float max)
        => new AmbienceSpec { name = n, kind = k, pos = new Vector3(x, h, z), level = level, minDistance = min, maxDistance = max, snap = true };

    static AmbienceSpec Line(string n, AmbienceKind k, float level, float min, float max, bool snap, params Vector3[] pts)
        => new AmbienceSpec { name = n, kind = k, pos = pts[0], level = level, minDistance = min, maxDistance = max, snap = snap, line = pts };

    static AmbienceSpec Bed(string n, AmbienceKind k, float level)
        => new AmbienceSpec { name = n, kind = k, level = level, minDistance = 1f, maxDistance = 1000f, follow = true };

    // Mbare Street Circuit, Harare. Raw arcs from P0 (-300,0); TrackPath d = raw − 150 (S/F).
    static readonly AmbienceSpec[] Mbare =
    {
        P("Amb Musika Market", AmbienceKind.MarketBed, -30f, 16f, 1.6f, 1.0f, 15f, 180f),          // raw 250–300, north of the straight
        P("Amb Market Chicane", AmbienceKind.MarketBed, 45f, 363f, 1.6f, 0.9f, 12f, 150f),         // raw 1100–1250, stalls both sides
        P("Amb Kombi Rank", AmbienceKind.KombiRank, -182f, 417f, 1.2f, 1.0f, 15f, 220f),           // raw 1410, outside (north)
        Line("Amb Grandstand", AmbienceKind.Crowd, 1.0f, 12f, 200f, true,                          // raw 212, south, 90 m stand
             new Vector3(-129f, 3f, -24f), new Vector3(-49f, 3f, -24f)),
        Bed("Amb Harare Bed", AmbienceKind.CityHum, 0.35f),
    };

    // Savanna Circuit (recentred loop, d = arc from P0).
    static readonly AmbienceSpec[] Savanna =
    {
        Bed("Amb Savanna Wind", AmbienceKind.SavannaWind, 0.9f),
        P("Amb Insects East", AmbienceKind.Insects, 125f, -137f, 1.0f, 1.0f, 8f, 90f),            // d 150, right 40 m
        P("Amb Insects West", AmbienceKind.Insects, -266f, 19f, 1.0f, 1.0f, 8f, 90f),             // d 900, right 40 m
        P("Amb Insects Infield", AmbienceKind.Insects, 88f, 50f, 1.0f, 0.8f, 8f, 90f),            // d 560, left 45 m
        P("Amb Birds Kopje", AmbienceKind.Birds, 142f, 47f, 4.0f, 1.0f, 10f, 140f),               // d 400, left 60 m
        P("Amb Birds Baobab", AmbienceKind.Birds, -160f, -157f, 5.0f, 1.0f, 10f, 140f),           // d 1050, right 60 m
    };

    // Victoria Falls. Raw arcs from ctrl[0] (590,297); TrackPath d = raw − 47. Falls curtain at x ≈ 726, z −430..450.
    static readonly AmbienceSpec[] VicFalls =
    {
        Line("Amb Falls Roar", AmbienceKind.Waterfall, 1.0f, 60f, 1100f, false,
             new Vector3(726f, 15f, -430f), new Vector3(726f, 15f, 450f)),
        P("Amb Bridge Wind", AmbienceKind.SavannaWind, 590f, -2f, 8f, 0.7f, 10f, 120f),          // raw 300, Zambezi Bridge
        P("Amb Rainforest Birds", AmbienceKind.Birds, 328f, 346f, 5f, 1.0f, 10f, 140f),           // raw 2200, right 12 m
        P("Amb Rainforest Insects", AmbienceKind.Insects, 466f, 362f, 1f, 0.9f, 8f, 90f),        // raw 2350, left 12 m
        P("Amb Mopane Insects", AmbienceKind.Insects, 480f, -344f, 1f, 1.0f, 8f, 90f),           // raw 740, right 25 m
        P("Amb Big Tree Birds", AmbienceKind.Birds, 293f, -373f, 6f, 1.0f, 10f, 140f),           // raw 940, right 20 m
        P("Amb Kalahari Insects", AmbienceKind.Insects, 3f, -204f, 1f, 1.0f, 8f, 90f),            // raw 1400, right 30 m
        P("Amb Kalahari Birds", AmbienceKind.Birds, -56f, 3f, 5f, 0.8f, 10f, 140f),               // raw 1600, left 25 m
    };

    // Cape Town. Raw arcs from ctrl[0] (−60,280); TrackPath d = raw − 120. Sea: z > 380, and x < −214 south to z −550.
    static readonly AmbienceSpec[] CapeTown =
    {
        Line("Amb Atlantic", AmbienceKind.SeaWaves, 1.0f, 40f, 600f, false,
             new Vector3(2600f, 0f, 381f), new Vector3(-215f, 0f, 381f), new Vector3(-215f, 0f, -550f)),
        P("Amb Gulls Quay", AmbienceKind.Gulls, 120f, 395f, 12f, 1.0f, 15f, 250f),
        P("Amb Gulls Harbour", AmbienceKind.Gulls, 380f, 392f, 14f, 1.0f, 15f, 250f),
        P("Amb Gulls Cliff", AmbienceKind.Gulls, -225f, 0f, 12f, 0.8f, 15f, 250f),
        P("Amb Harbour Market", AmbienceKind.MarketBed, 200f, 296f, 1.6f, 0.6f, 12f, 140f),       // raw ~300, Waterfront north side
        P("Amb Bo-Kaap", AmbienceKind.CityHum, 470f, 60f, 3f, 0.7f, 15f, 160f),                  // Bo-Kaap cobbles (ctrl 6–14)
        P("Amb Chapman's Wind", AmbienceKind.SavannaWind, -168f, -57f, 6f, 0.8f, 15f, 200f),      // raw 2300, sea side
    };

    static readonly AmbienceSpec[] None = new AmbienceSpec[0];

    public static AmbienceSpec[] For(string trackId)
    {
        switch (trackId)
        {
            case "mbare": return Mbare;
            case "savanna": return Savanna;
            case "vicfalls": return VicFalls;
            case "capetown": return CapeTown;
            default: return None;
        }
    }
}
