// WildlifeSpawner — builds the wildlife "moments" of a track from tables (WL1, docs/WILDLIFE_PLAN.md §3–§4).
// Called by the track builder (BuildScene) after the scenery pass:
//
//     var log = WildlifeSpawner.Build("vicfalls", wildlifeRoot, trackPath, key => MyInstantiate(key), (x, z) => GroundY(x, z), silhouetteMat, out int bad);
//     if (bad > 0) throw new System.Exception("wildlife keep-out: " + log);
//
// `make(key)` returns a new instance of the prepped model `key` (SketchfabStaging/wildlife/prepped/<key>.glb once
// imported), already scaled so that its standing height (or wingspan, for birds) is Species.size metres, pivot on the
// ground, facing +z, or null when the model is not in the project. A moment whose model is missing is skipped and
// logged, so the asset gaps (baboon, warthog, zebra, lion, wildebeest, crocodile) do not block the rest.
//
// Safety, checked here for every moment (violations are counted and the moment is not built):
//   * every home spot, waypoint and the whole flee zone is at least wallOffset + Keep metres from the centreline
//   * every bird path point within BirdLateral metres of the centreline is at least BirdClear metres above the road
// Coordinates: Victoria Falls uses the docs/VICFALLS_SPEC.md frame (lip x ≈ 730, river surface y −1.5, Rim Straight
// x 590–602). Rebuild the tables if B04 moves the rim, the islands or the river level: RiverY and the island spots
// are the only numbers that depend on it. Savanna spots are relative to the centreline, so they follow the track.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public static class WildlifeSpawner
{
    public const float Keep = 10f;            // metres beyond the barrier that stay animal-free
    public const float BirdLateral = 14f, BirdClear = 9f;
    public const float VfStartArc = 47f;      // BuildScene.VfStartArc: raw arc of the start line
    public const float VfRiverY = -1.5f;      // VICFALLS_SPEC §3.4

    public class Species
    {
        public string key, lod0, lod1;
        public float size;                    // standing height, or wingspan for birds (metres)
        public ClipRef idle, idleAlt, graze, walk;
        public float walkSpeedRef = 1f, lod1Distance = 60f, farDistance = 220f, hideDistance = 900f, animDistance = 260f;
    }

    public static readonly Dictionary<string, Species> Table = new Dictionary<string, Species>
    {
        ["elephant"] = new Species { key = "elephant", lod0 = "wl_elephant_bull", lod1 = "wl_elephant_bull_lod1", size = 3.3f,
            idle = new ClipRef("01_Idle"), graze = new ClipRef("04_Eating"), walk = new ClipRef("02_Walk"), walkSpeedRef = 1.05f,
            lod1Distance = 70f, farDistance = 260f, hideDistance = 1200f, animDistance = 320f },
        ["hippo"] = new Species { key = "hippo", lod0 = "wl_hippo", lod1 = "wl_hippo_lod1", size = 1.5f,
            idle = new ClipRef("Hippo_Armature|Iddle2"), idleAlt = new ClipRef("Hippo_Armature|Iddle1"), walk = new ClipRef("Hippo_Armature|Walk"), walkSpeedRef = 0.9f,
            lod1Distance = 50f, farDistance = 200f, hideDistance = 700f, animDistance = 240f },
        ["buffalo"] = new Species { key = "buffalo", lod0 = "wl_buffalo", lod1 = "wl_buffalo_lod1", size = 1.65f,
            idle = new ClipRef("Animation"), lod1Distance = 55f, farDistance = 200f, hideDistance = 900f, animDistance = 240f },
        ["giraffe"] = new Species { key = "giraffe", lod0 = "wl_giraffe", lod1 = null, size = 4.8f,
            idle = new ClipRef("Take 01"), lod1Distance = 9999f, farDistance = 260f, hideDistance = 1500f, animDistance = 300f },
        ["ostrich"] = new Species { key = "ostrich", lod0 = "wl_ostrich", lod1 = "wl_ostrich_lod1", size = 2.3f,
            idle = new ClipRef("Animation"), lod1Distance = 50f, farDistance = 200f, hideDistance = 900f, animDistance = 240f },
        // no clean model yet (docs/WILDLIFE_PLAN.md §2.3): the moments are defined, the spawner skips them until a key resolves
        ["baboon"] = new Species { key = "baboon", lod0 = "wl_baboon", size = 0.75f, idle = new ClipRef("Idle"), walk = new ClipRef("Walk"), lod1Distance = 9999f, farDistance = 120f, hideDistance = 400f, animDistance = 110f },
        ["warthog"] = new Species { key = "warthog", lod0 = "wl_warthog", size = 0.7f, idle = new ClipRef("Idle"), walk = new ClipRef("Walk"), walkSpeedRef = 2.2f, lod1Distance = 9999f, farDistance = 120f, hideDistance = 400f, animDistance = 110f },
        ["zebra"] = new Species { key = "zebra", lod0 = "wl_zebra", size = 1.35f, idle = new ClipRef("Idle"), walk = new ClipRef("Walk"), lod1Distance = 9999f, farDistance = 200f, hideDistance = 900f, animDistance = 220f },
        ["wildebeest"] = new Species { key = "wildebeest", lod0 = "wl_wildebeest", size = 1.35f, idle = new ClipRef("Idle"), walk = new ClipRef("Walk"), lod1Distance = 9999f, farDistance = 200f, hideDistance = 900f, animDistance = 220f },
        ["lion"] = new Species { key = "lion", lod0 = "wl_lion", size = 1.15f, idle = new ClipRef("Idle"), lod1Distance = 9999f, farDistance = 200f, hideDistance = 900f, animDistance = 220f },
    };

    public enum Anchor { World, Arc, Ahead }

    /// <summary>One scene. Positions: World = (x, z); Arc = (metres from the start line, metres to the right);
    /// Ahead = (arc, metres straight on along the tangent at that arc).</summary>
    public class Moment
    {
        public string id, name, species;
        public Anchor anchor = Anchor.World;
        public Vector2 at;                       // see Anchor
        public float y = float.NaN;              // NaN = ground under the spot
        public int count = 1;
        public float spread = 12f;               // herd scatter radius (Stay)
        public float[] scales;                   // per member (cow 0.86, calf 0.5 …); null = 0.94–1.06
        public WildlifePathMode mode = WildlifePathMode.Stay;
        public Vector3[] path;                   // world; y = level; NaN y = ground
        public float[] sink;
        public float speed = 1f, startDelay, fileGap = 8f;
        public Vector2 pause = new Vector2(30f, 60f);
        public float alert = 45f; public bool flee; public float fleeAt = 22f, fleeSpeed = 4.5f, zone = 30f, graze = 0.6f;
        public bool farOnly;                     // never closer than lod1Distance: skip the LOD0 copy (memory)
        public Vector2 submerge;                 // hippos: (surfaced sink, dived sink) metres; (0,0) = off
        public Vector3[] perch;                  // fixed spots behind a barrier (baboons on the bridge footway): world, y given
        public float perchLateral = 8f;          // perch spots must be at least this far from the centreline
        public WildlifeCall? voice; public Vector2 voiceEvery = new Vector2(30f, 70f); public float voiceRange = 400f, voiceTrigger;
        // birds
        public bool bird; public string birdModel; public float span = 1f; public Vector3[] loop;
        public float birdSpeed = 13f, flap = 2.5f, glide = 7f; public string flapClip = "";
        public float flockLateral, flockLift;
    }

    // ---------------------------------------------------------------- Victoria Falls
    public static Moment[] VicFalls()
    {
        float w = VfRiverY;
        return new[]
        {
            // The signature moment: a breeding herd wades the channel above Devil's Cataract to Cataract Island and back.
            // Seen from the hairpin (cars are slow there) and window W1, 150–190 m away, against the river and the palms.
            new Moment { id = "VF-W1", name = "Elephants crossing above the falls", species = "elephant", count = 5, farOnly = true,
                scales = new[] { 0.88f, 0.84f, 0.5f, 0.86f, 1f },             // matriarch leads, calf in the middle, bull last
                mode = WildlifePathMode.PingPong, speed = 1f, fileGap = 9f, startDelay = 20f, pause = new Vector2(35f, 60f),
                // WL1 (after B04a/b): re-derived from the built river. Zimbabwe bank (Plateau North, y 0) ends at z ≈ 508 for x 790–800;
                // open water y −1.5 in between; Cataract Island rock (centre 780, 415; 104 × 62 m) is dry from z ≈ 446 down. Lip x ≈ 742 here.
                path = new[] { new Vector3(806, float.NaN, 540), new Vector3(798.5f, float.NaN, 509.5f), new Vector3(797, w, 506), new Vector3(789, w, 485), new Vector3(780, w, 463), new Vector3(772, w, 449), new Vector3(766, float.NaN, 432), new Vector3(761, float.NaN, 410) },
                sink = new[] { 0f, 0f, 0.3f, 1.3f, 1.2f, 0.5f, 0f, 0f },   // B08 (W003): ground-seated bank-edge point at z 509.5 (the bank ends at z ≈ 508): no lerp to water level across 34 m of bank
                alert = 0f, zone = 0f, graze = 0.8f,
                voice = WildlifeCall.Rumble, voiceEvery = new Vector2(40f, 90f), voiceRange = 420f },
            // A lone bull feeding on Livingstone Island: the skyline above Horseshoe Falls as you enter the bridge.
            new Moment { id = "VF-W2", name = "Bull on Livingstone Island", species = "elephant", count = 1, farOnly = true, scales = new[] { 1f },
                at = new Vector2(770, 82), alert = 0f, zone = 0f, graze = 1f },
            // Hippo pod in a calm bay between islands, 75 m above the lip (the spec asks for 60 m or more).
            new Moment { id = "VF-H1", name = "Hippos in the bay", species = "hippo", count = 3, at = new Vector2(808, 258), y = w, spread = 7f, farOnly = true,
                submerge = new Vector2(1.05f, 1.8f), alert = 0f, zone = 0f, graze = 0f,
                voice = WildlifeCall.Hippo, voiceEvery = new Vector2(35f, 80f), voiceRange = 520f },
            // Fish eagle pair over the First Gorge: south along the rim with the cars, back north along the curtain.
            new Moment { id = "VF-E1", name = "Fish eagle over the gorge", bird = true, birdModel = "wl_fish_eagle", span = 2.1f, count = 2,
                flapClip = "Armature|ArmatureAction", birdSpeed = 12f, flap = 2.5f, glide = 8f, flockLateral = 12f, flockLift = 14f,
                loop = new[] { new Vector3(640, 14, 380), new Vector3(648, 18, 300), new Vector3(655, 22, 200), new Vector3(650, 16, 110), new Vector3(630, 26, 40),
                               new Vector3(642, 32, -60), new Vector3(690, 34, -40), new Vector3(705, 26, 60), new Vector3(700, 20, 180), new Vector3(695, 16, 300),
                               new Vector3(680, 12, 400), new Vector3(655, 10, 432) },
                voice = WildlifeCall.FishEagle, voiceEvery = new Vector2(40f, 75f), voiceRange = 450f, voiceTrigger = 110f },
            // Buffalo grazing in the gold grass outside the long west straight: the nearest big herd to the road.
            new Moment { id = "VF-B1", name = "Buffalo at the woodland edge", species = "buffalo", count = 7, anchor = Anchor.Arc, at = new Vector2(1500 - VfStartArc, -62), spread = 22f,
                alert = 55f, zone = 24f, graze = 0.7f },
            // One bull browsing in the mopane behind the Big Tree esses: the only animal close enough to fill its LOD0.
            new Moment { id = "VF-E2", name = "Bull in the mopane", species = "elephant", count = 1, scales = new[] { 1f }, anchor = Anchor.Arc, at = new Vector2(985 - VfStartArc, -58),
                alert = 70f, zone = 6f, graze = 1f, voice = WildlifeCall.Rumble, voiceEvery = new Vector2(50f, 110f), voiceRange = 260f },
            // Two giraffe in a shrub-mopane clearing far out (Zambezi National Park lists giraffe).
            new Moment { id = "VF-G1", name = "Giraffe in the teak", species = "giraffe", count = 2, anchor = Anchor.Arc, at = new Vector2(1200 - VfStartArc, -120), spread = 9f, alert = 0f, zone = 12f },
            // Trumpeter hornbills crossing the canopy gap of the rainforest tunnel (silhouettes; heard more than seen).
            new Moment { id = "VF-R1", name = "Hornbills over the rainforest", bird = true, span = 1.1f, count = 2, birdSpeed = 11f, flap = 1.2f, glide = 1.4f, flockLateral = 5f, flockLift = 1.5f,
                loop = new[] { new Vector3(330, 26, 395), new Vector3(385, 24, 330), new Vector3(450, 27, 300), new Vector3(520, 30, 350), new Vector3(470, 28, 410), new Vector3(395, 25, 420) },
                voice = WildlifeCall.Hornbill, voiceEvery = new Vector2(30f, 60f), voiceRange = 260f },
            // Swifts hawking insects in the spray in front of Main Falls (not sourced: see the plan, drop on review if doubted).
            new Moment { id = "VF-S1", name = "Swifts in the spray", bird = true, span = 0.42f, count = 14, birdSpeed = 17f, flap = 1f, glide = 0.6f, flockLateral = 9f, flockLift = 5f,
                loop = new[] { new Vector3(645, 6, 330), new Vector3(690, 18, 300), new Vector3(700, 4, 240), new Vector3(660, -4, 200), new Vector3(640, 10, 160), new Vector3(680, 22, 190), new Vector3(695, 12, 270), new Vector3(660, 0, 300) } },
            // ---- defined, waiting for a clean model ----
            // Troop on the footway and the yellow pedestrian railing, outside the racing rails at both bridge ends
            // (deck centre x 590; rails at about 7 m; spots at 8.6 m). They sit, groom and watch the cars. They never move.
            new Moment { id = "VF-M1", name = "Baboons on the bridge", species = "baboon", alert = 35f, zone = 0f, graze = 0.3f, perchLateral = 8f,
                scales = new[] { 1f, 0.8f, 0.8f, 0.45f, 1f, 0.8f, 0.6f },
                perch = new[] { new Vector3(598.6f, 1.1f, 97f), new Vector3(598.6f, 1.1f, 93.5f), new Vector3(598.9f, 0.05f, 88f), new Vector3(598.8f, 0.05f, 87.2f),
                                new Vector3(581.4f, 1.1f, -86f), new Vector3(581.2f, 0.05f, -92f), new Vector3(581.3f, 0.05f, -93f) },
                voice = WildlifeCall.Baboon, voiceEvery = new Vector2(45f, 90f), voiceRange = 160f },
            new Moment { id = "VF-P1", name = "Warthog family on the verge", species = "warthog", count = 4, scales = new[] { 1f, 0.92f, 0.55f, 0.55f }, anchor = Anchor.Arc, at = new Vector2(760 - VfStartArc, -44), spread = 5f,
                alert = 45f, flee = true, fleeAt = 32f, fleeSpeed = 5.5f, zone = 12f, graze = 0.8f },
        };
    }

    // ---------------------------------------------------------------- Savanna (anticlockwise: the outside is on the right)
    public static Moment[] Savanna()
    {
        return new[]
        {
            // Three giraffe and an umbrella acacia dead ahead at the end of the start straight: the braking-zone skyline.
            new Moment { id = "SV-G1", name = "Giraffes on the skyline", species = "giraffe", count = 3, scales = new[] { 1f, 0.9f, 0.62f }, anchor = Anchor.Ahead, at = new Vector2(150, 135), spread = 12f, alert = 0f, zone = 16f },
            new Moment { id = "SV-B1", name = "Buffalo herd", species = "buffalo", count = 8, anchor = Anchor.Arc, at = new Vector2(700, 140), spread = 26f, alert = 0f, zone = 30f, graze = 0.75f },
            new Moment { id = "SV-O1", name = "Ostriches", species = "ostrich", count = 3, scales = new[] { 1f, 0.9f, 0.9f }, anchor = Anchor.Arc, at = new Vector2(950, 110), spread = 12f, alert = 0f, zone = 14f },
            new Moment { id = "SV-E1", name = "Elephant family by the baobab", species = "elephant", count = 3, scales = new[] { 0.88f, 0.5f, 0.85f }, farOnly = true, anchor = Anchor.Arc, at = new Vector2(350, 170), spread = 12f,
                alert = 0f, zone = 14f, graze = 0.8f, voice = WildlifeCall.Rumble, voiceEvery = new Vector2(60f, 120f), voiceRange = 380f },
            // Vultures on a thermal: five silhouettes wheeling slowly, high up. Glide only.
            new Moment { id = "SV-V1", name = "Vultures on a thermal", bird = true, span = 2.4f, count = 5, birdSpeed = 9f, flap = 0f, glide = 60f, flockLateral = 22f, flockLift = 14f, anchor = Anchor.Arc, at = new Vector2(500, 210) },
            // ---- defined, waiting for a clean model ----
            new Moment { id = "SV-L1", name = "Lion pride under the acacia", species = "lion", count = 4, scales = new[] { 1f, 0.85f, 0.85f, 0.5f }, anchor = Anchor.Arc, at = new Vector2(820, 150), spread = 5f, alert = 0f, zone = 6f, graze = 0f },
            new Moment { id = "SV-Z1", name = "Zebra and wildebeest", species = "zebra", count = 8, anchor = Anchor.Arc, at = new Vector2(1080, 130), spread = 24f, alert = 0f, zone = 28f, graze = 0.7f },
            new Moment { id = "SV-Z2", name = "Wildebeest with the zebra", species = "wildebeest", count = 6, anchor = Anchor.Arc, at = new Vector2(1110, 150), spread = 20f, alert = 0f, zone = 24f, graze = 0.7f },
        };
    }

    public static Moment[] For(string track) => track == "vicfalls" ? VicFalls() : track == "savanna" ? Savanna() : new Moment[0];

    // ---------------------------------------------------------------- build
    public static string Build(string track, Transform root, TrackPath path, Func<string, GameObject> make, Func<float, float, float> groundY, Material silhouette, out int violations)
    {
        var log = new StringBuilder();
        violations = 0;
        int built = 0, skipped = 0, animals = 0, birds = 0;
        var dir = WildlifeDirector.Ensure();
        dir.track = path;
        dir.transform.SetParent(root, false);
        var rng = new System.Random(7411);
        float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        float G(float x, float z, float fallback) => groundY != null ? groundY(x, z) : fallback;
        float keep = path ? path.wallOffset + Keep : 0f;

        foreach (var m in For(track))
        {
            var holder = new GameObject(m.id + " " + m.name).transform;
            holder.SetParent(root, false);
            string why = m.bird ? BuildBird(m, holder, path, make, silhouette, ref birds) : BuildHerd(m, holder, path, make, G, R, keep, ref animals);
            if (why == null) { built++; log.AppendLine($"wildlife {m.id} {m.name}: built"); continue; }
            UnityEngine.Object.DestroyImmediate(holder.gameObject);
            if (why.StartsWith("KEEP-OUT")) { violations++; log.AppendLine($"wildlife {m.id} {m.name}: {why}"); }
            else { skipped++; log.AppendLine($"wildlife {m.id} {m.name}: skipped ({why})"); }
        }
        log.AppendLine($"wildlife {track}: {built} moments, {animals} animals, {birds} birds, {skipped} skipped, {violations} keep-out violations (budget: {dir.maxAnimated} animated)");
        return log.ToString();
    }

    static Vector3 Resolve(Moment m, TrackPath path)
    {
        if (m.anchor == Anchor.World || !path) return new Vector3(m.at.x, 0f, m.at.y);
        if (m.anchor == Anchor.Arc) return path.PointAt(path.Wrap(m.at.x)) + path.RightAt(path.Wrap(m.at.x)) * m.at.y;
        return path.PointAt(path.Wrap(m.at.x)) + path.TangentAt(path.Wrap(m.at.x)).normalized * m.at.y;
    }

    static bool Clear(TrackPath path, Vector3 p, float keep) => !path || WildlifeDirector.HorizontalDistanceToTrack(path, p) >= keep;

    static string BuildHerd(Moment m, Transform holder, TrackPath path, Func<string, GameObject> make, Func<float, float, float, float> ground, Func<float, float, float> rand, float keep, ref int animals)
    {
        if (!Table.TryGetValue(m.species, out var sp)) return "unknown species " + m.species;
        Vector3 centre = Resolve(m, path);
        centre.y = float.IsNaN(m.y) ? ground(centre.x, centre.z, 0f) : m.y;

        // keep-out: every waypoint, or the spot with its zone, or (perches) each fixed spot behind its barrier
        Vector3[] wp = null;
        int count = m.count;
        if (m.perch != null)
        {
            count = m.perch.Length;
            foreach (var q in m.perch)
                if (!Clear(path, q, m.perchLateral)) return $"KEEP-OUT perch ({q.x:F1},{q.z:F1}) is inside {m.perchLateral:F1} m of the centreline";
            centre = m.perch[0];
        }
        else if (m.path != null && m.path.Length >= 2)
        {
            wp = new Vector3[m.path.Length];
            for (int i = 0; i < wp.Length; i++)
            {
                Vector3 p = m.path[i];
                if (float.IsNaN(p.y)) p.y = ground(p.x, p.z, 0f);
                if (!Clear(path, p, keep)) return $"KEEP-OUT waypoint {i} ({p.x:F0},{p.z:F0})";
                wp[i] = p;
            }
            centre = wp[0];
        }
        else if (!Clear(path, centre, keep + Mathf.Max(m.zone, m.spread)))
            return $"KEEP-OUT centre ({centre.x:F0},{centre.z:F0}) with zone {Mathf.Max(m.zone, m.spread):F0} m is inside {keep:F0} m of the track";

        var probe = make(sp.lod0);
        if (!probe) return "no model " + sp.lod0;
        UnityEngine.Object.DestroyImmediate(probe);

        var group = holder.gameObject.AddComponent<WildlifeGroup>();
        group.momentId = m.id; group.mode = wp != null ? m.mode : WildlifePathMode.Stay;
        group.path = wp ?? new Vector3[0]; group.sinkAt = m.sink ?? new float[0];
        group.speed = m.speed; group.pauseAtEnds = m.pause; group.startDelay = m.startDelay; group.grazeShare = m.graze;
        group.alertDistance = m.alert; group.canFlee = m.flee && m.perch == null; group.fleeDistance = m.fleeAt; group.fleeSpeed = m.fleeSpeed;
        group.zoneCentre = centre; group.zoneRadius = m.zone;
        if (m.alert <= 0f) group.scan = 3600f;                       // far herds never react: no scans at all

        var members = new List<WildlifeGroup.Member>();
        for (int k = 0; k < count; k++)
        {
            float scale = m.scales != null && k < m.scales.Length ? m.scales[k] : rand(0.94f, 1.06f);
            Vector3 pos = centre;
            if (m.perch != null) pos = m.perch[k];
            else if (wp == null && count > 1)
            {
                // scatter inside the spread, at least 0.9 body heights apart, and still clear of the track
                for (int t = 0; t < 40; t++)
                {
                    float a = rand(0f, 6.2831853f), r = Mathf.Sqrt(rand(0f, 1f)) * m.spread;
                    Vector3 q = centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    bool ok = Clear(path, q, keep);
                    foreach (var o in members) if ((o.agent.transform.position - q).sqrMagnitude < sp.size * sp.size * 0.8f) ok = false;
                    if (ok) { pos = q; break; }
                }
                pos.y = float.IsNaN(m.y) ? ground(pos.x, pos.z, centre.y) : m.y;
            }
            var go = new GameObject($"{sp.key} {k + 1}");
            go.transform.SetParent(holder, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, rand(0f, 360f), 0f));
            GameObject l0 = m.farOnly && sp.lod1 != null ? null : make(sp.lod0);
            GameObject l1 = sp.lod1 != null ? make(sp.lod1) : null;
            if (m.farOnly && l1) { l0 = l1; l1 = null; }             // one skinned copy only
            foreach (var part in new[] { l0, l1 })
            {
                if (!part) continue;
                part.transform.SetParent(go.transform, false);
                part.transform.localPosition = Vector3.zero; part.transform.localRotation = Quaternion.identity;
                part.transform.localScale *= scale;
                // eyes and other parts under 8 % of the body height are separate draw calls nobody can see past 60 m
                if (m.farOnly)
                    foreach (var smr in part.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        if (smr.bounds.size.magnitude < 0.08f * sp.size * scale) smr.gameObject.SetActive(false);
            }
            var ag = go.AddComponent<WildlifeAgent>();
            ag.lod0 = l0; ag.lod1 = l1;
            ag.idle = sp.idle; ag.idleAlt = sp.idleAlt; ag.graze = sp.graze; ag.walk = sp.walk; ag.walkSpeedRef = sp.walkSpeedRef * scale;
            ag.lod1Distance = l1 ? sp.lod1Distance : 99999f; ag.farDistance = sp.farDistance; ag.hideDistance = sp.hideDistance; ag.animDistance = sp.animDistance;
            ag.snapToGround = false;   // seated on the build-time ground (the terrain has no collider at run time)
            ag.sink = m.submerge.x * scale;
            if (m.submerge.y > m.submerge.x) { var dive = go.AddComponent<WildlifeDive>(); dive.surfaced = m.submerge.x * scale; dive.dived = m.submerge.y * scale; }
            members.Add(new WildlifeGroup.Member { agent = ag, delay = k * m.fileGap / Mathf.Max(0.1f, m.speed), slot = (count - 1 - k) * sp.size * scale * 1.1f, lateral = wp != null ? rand(-1.2f, 1.2f) : 0f, pace = scale < 0.7f ? 1.08f : 1f });
            animals++;
        }
        group.members = members.ToArray();
        AddVoice(m, holder, centre + Vector3.up * sp.size);
        return null;
    }

    static string BuildBird(Moment m, Transform holder, TrackPath path, Func<string, GameObject> make, Material silhouette, ref int birds)
    {
        Vector3[] loop = m.loop;
        if (loop == null)
        {
            // a wheeling circle (vultures): 10 points, radius 60 m, 70–110 m up
            Vector3 c = Resolve(m, path);
            loop = new Vector3[10];
            for (int i = 0; i < 10; i++) { float a = i / 10f * 6.2831853f; loop[i] = c + new Vector3(Mathf.Cos(a) * 60f, 90f + 20f * Mathf.Sin(a * 2f), Mathf.Sin(a) * 60f); }
        }
        if (path)
            for (int i = 0; i < loop.Length; i++)
            {
                Vector3 a = loop[i], b = loop[(i + 1) % loop.Length];
                for (int k = 0; k < 8; k++)
                {
                    Vector3 p = Vector3.Lerp(a, b, k / 8f);
                    float d = WildlifeDirector.HorizontalDistanceToTrack(path, p);
                    float lowest = p.y - Mathf.Abs(m.flockLift) - 1f;
                    if (d < BirdLateral + Mathf.Abs(m.flockLateral) && lowest < path.PointAt(path.Project(p)).y + BirdClear)
                        return $"KEEP-OUT bird path near ({p.x:F0},{p.y:F0},{p.z:F0}) is {d:F0} m from the centreline and under {BirdClear:F0} m above the road";
                }
            }
        Transform first = null;
        for (int k = 0; k < m.count; k++)
        {
            GameObject go; Transform wl = null, wr = null;
            if (!string.IsNullOrEmpty(m.birdModel))
            {
                go = make(m.birdModel);
                if (!go) return "no model " + m.birdModel;
            }
            else
            {
                if (!silhouette) return "no silhouette material";
                go = BirdFlight.CreateSilhouette("bird", m.span, m.span * 0.42f, m.span * 0.2f, silhouette, out wl, out wr);
            }
            go.name = $"{m.id} bird {k + 1}";
            go.transform.SetParent(holder, false);
            var f = go.AddComponent<BirdFlight>();
            f.points = loop; f.speed = m.birdSpeed * (1f + 0.04f * (k % 3 - 1)); f.phase = m.count > 1 ? (k / (float)m.count + 0.37f * (k % 2)) % 1f : 0.08f;
            f.lateral = k == 0 ? 0f : m.flockLateral * (((k * 7919) % 100) / 50f - 1f);
            f.lift = k == 0 ? 0f : m.flockLift * (((k * 104729) % 100) / 100f);
            f.flapClip = m.flapClip; f.flapSeconds = m.flap; f.glideSeconds = m.glide; f.wingL = wl; f.wingR = wr;
            f.beatHz = m.span < 0.6f ? 7f : m.span < 1.5f ? 4f : 2.2f;
            if (m.span > 2.2f) f.glideDihedral = 10f;
            if (!first) first = go.transform;
            birds++;
        }
        if (m.voice.HasValue && first) AddVoice(m, first, first.position);
        return null;
    }

    static void AddVoice(Moment m, Transform parent, Vector3 at)
    {
        if (!m.voice.HasValue) return;
        var go = new GameObject(m.id + " voice");
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        go.SetActive(false);                       // fields first: WildlifeVoice.Awake builds its source from them
        var v = go.AddComponent<WildlifeVoice>();
        v.call = m.voice.Value; v.interval = m.voiceEvery; v.maxDistance = m.voiceRange; v.minDistance = Mathf.Max(8f, m.voiceRange * 0.06f); v.triggerDistance = m.voiceTrigger;
        go.SetActive(true);
    }
}
