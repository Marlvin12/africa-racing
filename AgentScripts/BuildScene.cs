// Scene builder for africa_racing. Run from the CLI:
//   unity command script run --file AgentScripts/BuildScene.cs --entry BuildScene.All
// Regenerates Assets/SunscarRun/Scenes/SavannaCircuit.unity and Assets/Generated/* from code, and creates
// Assets/SunscarRun/ScriptableObjects/Vehicles/GT3R.asset (VehicleConfig) if it is missing.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class BuildScene
{
    const string Gen = "Assets/Generated";
    const string ScenePath = "Assets/SunscarRun/Scenes/SavannaCircuit.unity";
    const string CarConfigPath = "Assets/SunscarRun/ScriptableObjects/Vehicles/GT3R.asset";
    const string TrackConfigPath = "Assets/SunscarRun/ScriptableObjects/Tracks/Savanna.asset";
    const string CarModel = "Assets/Models/Porsche992GT3R/porsche_992_gt3_r.glb";
    const float RoadWidth = 16f;
    const float CurbWidth = 1.4f;
    const float RunOff = 7f;          // savanna strip between curb and barrier
    const int CheckpointCount = 8;

    static readonly StringBuilder log = new StringBuilder();
    static string gen = Gen;   // generated-asset folder of the track being built (Savanna: Gen, Mbare: Gen/Mbare)

    public static string ImportTmp()
    {
        if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) return "TMP Essentials already present";
        string p = Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage");
        AssetDatabase.ImportPackage(p, false);
        return "TMP Essentials import started from " + p;
    }

    // Builds both tracks (Savanna, then Mbare, which stays open in the Editor).
    public static string All()
    {
        string a = Savanna();
        string b = Mbare();
        string c = VicFalls();
        string d = CapeTown();
        return a + "\n" + b + "\n" + c + "\n" + d;
    }

    // Sketchfab scenery models (SceneryAssets, docs/SCENERY_INTEGRATION_PLAN.md). true = primitive recipes only
    // (fallback); each placement also falls back to its primitive recipe when its glb is not imported.
    public static bool UsePrimitiveScenery = false;
    public static bool SceneryV2Enabled = true;
    public static bool B05Enabled = true;   // B05 skylines/kopjes (perf A/B: BuildScene.MbareNoB05)   // N2: SceneryV2 terrain + haze + ground transitions in every track build
    public static bool HDEnabled = true;   // D9 HD pass in every track build (needs Art/Textures/<set> from HDVisuals.ImportAll)
    static bool UseModel(string key) => !UsePrimitiveScenery && SceneryAssets.Available(key);

    static void BeginTrack(string folder)
    {
        log.Clear(); liteLogged = false;
        SceneryAssets.ResetCache(); instParts.Clear();
        Phase23Assets.RegisterCars(Cars);
        barrierPm = null; carBodyPm = null; dustMat = null;
        gen = folder;
        carCfg = EnsureVehicleConfig();
        Directory.CreateDirectory(gen);
        Directory.CreateDirectory(gen + "/Materials");
        Directory.CreateDirectory(gen + "/Meshes");
    }

    public static string Savanna()
    {
        BeginTrack(Gen);
        acaciaModels = 0; svGran = null; b10SkirtM = null;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---------- track geometry ----------
        var center = SampleTrack(out var tangents, out float length);
        log.AppendLine($"track length {length:F0} m, {center.Count} samples");

        var matRoad    = Mat("Road",    Palette.Road, Tex("RoadTex", 64, 64, (x, y) => Noise(x, y, Palette.Road, 0.12f, 6f, true)), new Vector2(1f / 16f, 1f / 16f), 0.15f);   // RoadGen metre UVs
        var savTex     = Tex("SavannaTex", 128, 128, (x, y) => Noise(x, y, Palette.Savanna, 0.14f, 10f, false));
        var matSavanna = Mat("Savanna", Palette.Savanna, savTex, new Vector2(120, 120), 0.05f);
        var matSavVerge = Mat("SavannaVerge", Palette.Savanna, savTex, new Vector2(1f / 15f, 1f / 15f), 0.05f);   // same 15 m tile as the ground plane
        var matCurb    = Mat("Curb",    Color.white, Tex("CurbTex", 2, 2, (x, y) => y == 0 ? Palette.Road : Palette.CarSecondary, point: true), new Vector2(1f, 1f / 8f), 0.2f);
        // B02 A008: sun-faded red/white blocks (was purple/black); 3 m blocks along the wall (v = dist / 6 m), HD adds precast grain
        var matBarrier = Mat("Barrier", Color.white, Tex("BarrierTex", 2, 2, (x, y) => y == 0 ? Palette.Hex("#B5432F") : Palette.Hex("#E4DED2"), point: true), Vector2.one, 0.25f);
        var matPole    = Mat("Pole",    Palette.CarSecondary, null, Vector2.one, 0.3f);
        var matBanner  = Mat("Banner",  Palette.Accent, null, Vector2.one, 0.3f, emissive: true);
        var matChecker = Mat("Checker", Color.white, Tex("CheckerTex", 8, 2, (x, y) => ((x + y) % 2 == 0) ? Palette.CarSecondary : Palette.Shadow, point: true), Vector2.one, 0.3f);
        var matBark    = Mat("Bark",    Palette.Bark, null, Vector2.one, 0.05f);
        var matLeaf    = Mat("Leaf",    Palette.Props, null, Vector2.one, 0.05f);
        var matRock    = Mat("Rock",    Palette.Rock, null, Vector2.one, 0.1f);
        var matMount   = Mat("Mountain", Palette.Mountain, null, Vector2.one, 0f);
        var matLine    = Mat("StartLine", Palette.CarSecondary, null, Vector2.one, 0.2f);

        var trackRoot = new GameObject("Track").transform;

        // Ground (off-road savanna slows you down)
        var ground = new GameObject("Savanna Ground");
        ground.transform.SetParent(trackRoot);
        ground.AddComponent<MeshFilter>().sharedMesh = SaveMesh(PlaneMesh(1800f), "Ground");
        ground.AddComponent<MeshRenderer>().sharedMaterial = matSavanna;
        var gcol = ground.AddComponent<BoxCollider>();
        gcol.center = new Vector3(0, -0.5f, 0); gcol.size = new Vector3(1800, 1, 1800);
        var gs = ground.AddComponent<Surface>(); gs.grip = 0.85f; gs.topSpeedFactor = 0.7f; gs.extraDrag = 0.3f;
        gs.skidColor = Palette.WithAlpha(Palette.Bark, 0.45f);

        // Road + curbs + savanna strip: D10 RoadGen (one welded mesh; ramped curbs; walls from the clamped faces — fixes the lap-574 m fold)
        EnsureDecalFeature();
        {
            int n = center.Count;
            float[] Fill(float v) => Enumerable.Repeat(v, n).ToArray();
            var rg = RoadSurface("Sv", center, Fill(RoadWidth / 2), Fill(CurbWidth), Fill(RunOff - 0.3f), Fill(RunOff - 0.3f), Fill(0.6f), Fill(0.6f),
                (i, side) => true, null, false, trackRoot, new[] { matRoad, matLine, matCurb, matSavVerge, matSavVerge }, (go, reg) =>
                {
                    var su = go.AddComponent<Surface>();
                    if (reg == RoadGen.Region.Road) { su.grip = 1f; su.topSpeedFactor = 1f; su.skidColor = Palette.WithAlpha(Palette.SkidLaterite, 0.6f); }
                    else if (reg == RoadGen.Region.CurbL || reg == RoadGen.Region.CurbR) { su.grip = 0.9f; su.topSpeedFactor = 0.95f; su.kicksDust = false; }
                    else { su.grip = 0.85f; su.topSpeedFactor = 0.7f; su.extraDrag = 0.3f; su.skidColor = Palette.WithAlpha(Palette.Bark, 0.45f); }
                }, dashes: false, edgeLines: false);
            // Barriers (striped walls) beyond the run-off, centred 0.3 m behind the (clamped) face
            foreach (int side in new[] { -1, 1 })
            {
                var face = side < 0 ? rg.faceL : rg.faceR;
                WallV(side < 0 ? "Barrier L" : "Barrier R", center, tangents, 0, n, i => side * (face[i] + 0.3f), 1.1f, 0.6f, 6f, matBarrier, trackRoot);
            }
        }

        // ---------- checkpoints ----------
        var cps = new List<Checkpoint>();
        var cpRoot = new GameObject("Checkpoints").transform;
        for (int k = 0; k < CheckpointCount; k++)
        {
            int i = k * center.Count / CheckpointCount;
            // Poles stand outside the barrier (FIX-R2a: MUT hit a pole that sat 1.2 m into the 7 m run-off).
            float gh = RoadWidth / 2 + CurbWidth + RunOff + 0.9f;
            cps.Add(Gate(k, center[i], tangents[i], k == 0 ? matChecker : matBanner, matPole, cpRoot, gh, gh, RoadWidth + 2 * (CurbWidth + RunOff), 0f, false));
        }
        // Start line painted across the road
        {
            RoadDecals.Flat("Start Line", cpRoot, center[0] + Vector3.up * 0.05f, tangents[0], new Vector2(RoadWidth, 1.2f), StartLineDecal("Sv", Palette.CarSecondary, Palette.Shadow));
            float gh = RoadWidth / 2 + CurbWidth + RunOff + 0.9f;
            StartGantryRig("Sv", cpRoot, center[0], tangents[0], gh, gh, Mat("SvGantry", Palette.ZimBlack, null, Vector2.one, 0.3f), Mat("SvStartPod", Palette.ZimRed, null, Vector2.one, 0.5f), null, 0);
        }

        // ---------- scenery ----------
        var scenery = new GameObject("Scenery").transform;
        var rng = new System.Random(1957);
        float keepOut = RoadWidth / 2 + CurbWidth + RunOff + 6f;
        int trees = 0, rocks = 0;
        b10Slots = new List<(Vector3 p, float spare, bool road)>();
        for (int tries = 0; tries < 4000 && (trees < 70 || rocks < 30); tries++)
        {
            var p = new Vector3((float)(rng.NextDouble() * 900 - 450), 0, (float)(rng.NextDouble() * 900 - 450));
            if (MinDist(p, center) < keepOut) continue;
            if (trees < 70) { if (AcaciaSlot(p, rng, scenery, matBark, matLeaf, MinDist(p, center) - keepOut, b10Slots, false)) trees++; }
            else { Kopje(p, rng, matRock, scenery); rocks++; }
        }
        // Termite mounds and rocks near the run-off for speed reference
        for (int i = 0; i < center.Count; i += 23)
        {
            int side = (i / 23) % 2 == 0 ? 1 : -1;
            Vector3 right = Vector3.Cross(Vector3.up, tangents[i]).normalized;
            var p = center[i] + right * side * (keepOut + 3f + (float)rng.NextDouble() * 8f);
            if (MinDist(p, center) < keepOut) continue;
            if (i % 2 == 0) AcaciaSlot(p, rng, scenery, matBark, matLeaf, MinDist(p, center) - keepOut, b10Slots, true); else Kopje(p, rng, matRock, scenery);
        }
        log.AppendLine($"scenery: {b10Slots.Count} acacia slots (B10 places the trees), {trees} scatter trees, {rocks} kopjes");
        // ---------- Phase 3 (docs/PHASE23_INTEGRATION_PLAN.md §4): baobabs, candelabra on the kopjes, boulder kopjes, bushes, wildlife ----------
        {
            var r3 = new System.Random(1980);   // own stream: the Phase-1 placements above keep their positions
            float R(float a, float b2) => a + (float)r3.NextDouble() * (b2 - a);
            int nBao = 0, nCan = 0, nBou = 0, nBush = 0, nAni = 0;
            var p3 = new GameObject("Phase3 Scenery").transform; p3.SetParent(scenery);
            for (int t = 0; t < 400 && nBao < 8 && UseModel("baobab"); t++)
            {
                var p = new Vector3(R(-450, 450), 0, R(-450, 450)); float d = MinDist(p, center);
                if (d < keepOut + 34f || d > 150f) continue;
                if (SceneryAssets.Place(nBao % 3 == 2 ? "baobab_small" : "baobab", p, R(0, 360), R(0.9f, 1.1f), p3)) nBao++;
            }
            // kopjes: boulder models over the primitive spheres (the sphere colliders stay, renderers off) + candelabra trees
            var kops = scenery.GetComponentsInChildren<Transform>().Where(t => t.name == "Kopje").ToList();
            b05Gran = new Dictionary<(Material, int), Material>();   // B05 A036: granite copies of the boulder materials
            string[] bk = { "boulder_03", "boulder_04", "boulder_05", "boulder_09" };
            foreach (var kop in kops)
            {
                if (!UseModel("boulder_04")) break;
                foreach (Transform sph in kop)
                {
                    var mr = sph.GetComponent<MeshRenderer>(); if (!mr) continue;
                    string key = bk[nBou % 4];
                    var go = SceneryAssets.Place(key, sph.position - Vector3.up * sph.localScale.y * 0.4f, R(0, 360), 1f, p3);
                    if (!go) continue;
                    var bb = go.GetComponentsInChildren<Renderer>().Select(x => x.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
                    if (B10Enabled && bb.size.y > 1.3f * Mathf.Max(bb.size.x, bb.size.z))
                    {   // B10 (A036): tall pack slabs read as standing stones; granite core-stones lie on their side (as B05Boulder)
                        go.transform.rotation = go.transform.rotation * Quaternion.Euler(88f, 0, 0);
                        bb = go.GetComponentsInChildren<Renderer>().Select(x => x.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
                    }
                    go.transform.localScale = Vector3.one * (Mathf.Max(sph.localScale.x, sph.localScale.z) / Mathf.Max(0.3f, Mathf.Max(bb.size.x, bb.size.z)));
                    // B05 A036: warm granite (not the pack's blue-grey), sunk 15-30 % of its height into the ground
                    var gb = B05Bounds(go); go.transform.position += Vector3.up * (-gb.min.y - gb.size.y * R(0.15f, 0.3f));
                    B05Granite(go, nBou % 3, "Svd");
                    if (B10Enabled && !B11Enabled) B10Skirt(go, gb);   // B10 (A036): dirt skirt at the foot (B11: removed, the baked apron seats the rock)
                    mr.enabled = false; nBou++;
                }
                // B10 (A066): candelabra in groups of 1-3 on the kopjes, mixed sizes (young 3.5 m to old 9 m)
                if (nCan < 26 && UseModel("candelabra") && MinDist(kop.position, center) > keepOut + 6f)
                {
                    int cn = 1 + r3.Next(3);
                    for (int q = 0; q < cn; q++)
                    {
                        float a = R(0, Mathf.PI * 2f), rr = q == 0 ? R(3f, 5f) : R(4f, 9f);
                        var cp = kop.position + new Vector3(Mathf.Cos(a) * rr, 0, Mathf.Sin(a) * rr);
                        if (MinDist(cp, center) < keepOut + 4f) continue;
                        var cg = SceneryAssets.Place("candelabra", cp, R(0, 360), q == 0 ? R(0.95f, 1.3f) : R(0.5f, 0.85f), p3);
                        if (cg) { foreach (var col in cg.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col); nCan++; }
                    }
                }
            }
            string[] bushes = { "bush_big_1", "bush_big_2", "bush_medium_1", "bush_medium_3", "bush_small_2", "bush_small_4", "bush_big_4", "bush_medium_5" };
            for (int t = 0; t < 1500 && nBush < 150 && UseModel("bush_big_1") && !B10Enabled; t++)   // B10: gumdrop bush pack replaced by B10Savanna scrub
            {
                int i = r3.Next(center.Count); int side = r3.NextDouble() < 0.5 ? -1 : 1;
                Vector3 right = Vector3.Cross(Vector3.up, tangents[i]).normalized;
                var p = center[i] + right * side * (keepOut + R(1f, 34f));
                if (MinDist(p, center) < keepOut) continue;
                if (SceneryAssets.Place(bushes[nBush % bushes.Length], p, R(0, 360), R(0.8f, 1.3f), p3)) nBush++;
            }
            // WL1: the Phase 3 zebra / elephant / lion herds are gone (game-extracted models, docs/CREDITS.md "Excluded assets");
            // wildlife is built by Wildlife.Build("savanna") after the terrain pass (docs/WILDLIFE_PLAN.md)
            log.AppendLine($"phase 3: {nBao} baobabs, {nCan} candelabra, {nBou} boulder models over {kops.Count} kopjes, {nBush} bushes, {nAni} animals");
        }
        if (B10Enabled) log.Append(B10Savanna(scenery, center, keepOut, b10Slots));   // B10: N1b acacia groves + lone trees, scrub, kopje skirts
        // Distant ranges in the haze
        for (int i = 0; i < 26; i++)
        {
            float ang = i / 26f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.2f;
            float r = 780f + (float)rng.NextDouble() * 120f;
            // B05 (A034): the 26 pink sphere "mountains" are gone (B05Savanna builds escarpment rings); the draws stay so the
            // later rng placements do not move
            rng.NextDouble(); rng.NextDouble(); _ = ang + r;
        }

        // ---------- track path (centreline, serialized) + racing line built from it ----------
        var pathGo = new GameObject("Track Path");
        var trackPath = pathGo.AddComponent<TrackPath>();
        trackPath.points = center.ToArray();
        trackPath.halfWidth = RoadWidth / 2 + CurbWidth;
        trackPath.wallOffset = RoadWidth / 2 + CurbWidth + RunOff;
        trackPath.Init();
        var lineGo = new GameObject("Racing Line");
        var racingLine = lineGo.AddComponent<RacingLine>();
        racingLine.source = trackPath;
        racingLine.halfWidth = RoadWidth / 2 + CurbWidth;
        racingLine.Init();

        // ---------- the grid: the 5-driver roster (GAME_DESIGN_PLAN §3.2) + the player ----------
        // 2 x 3 staggered grid behind the start line; slot 0 is pole. AI order by descending cornering;
        // the player starts in the Medium slot (P4; GameSession.For(Medium).playerGridSlot).
        var roster = AIDriverProfile.Roster().OrderByDescending(p => p.cornering).ToArray();
        float[] bias = { -1.2f, 1.0f, -0.6f, 1.4f, 0.4f };
        int playerSlot = GameSession.For(Difficulty.Medium).playerGridSlot;
        var allCars = new List<CarController>();
        var racers = new List<Racer>();
        CarController car = null;
        int ai = 0;
        for (int slot = 0; slot < 6; slot++)
        {
            int row = slot / 2, col = slot % 2;
            float back = 10f + row * 10f + col * 5f;
            float d = racingLine.Length - back;
            Vector3 fwd = racingLine.TangentAt(d);
            Vector3 pos = racingLine.PointAtDistance(d) + racingLine.RightAt(d) * (col == 0 ? -3.5f : 3.5f);
            if (slot == playerSlot)
            {
                car = BuildCar(pos, fwd, true, Palette.CarPrimary, $"Player Car ({PlayerCar.display})");
                var me = AIDriverProfile.PlayerBrain();
                var pr = car.gameObject.AddComponent<Racer>(); pr.driverName = me.driverName; pr.isPlayer = true;
                pr.number = me.number; pr.code = me.code; pr.team = me.team;
                racers.Add(pr);
                allCars.Add(car);
                continue;
            }
            var prof = roster[ai];
            var aiCar = BuildCar(pos, fwd, false, prof.paint, $"AI Car #{prof.number} {prof.code} ({prof.team})", CarFor(prof.code));
            var drv = aiCar.gameObject.AddComponent<AIDriver>();
            drv.profile = prof; drv.line = racingLine; drv.laneBias = bias[ai];
            var ar = aiCar.gameObject.AddComponent<Racer>(); ar.driverName = prof.driverName;
            ar.number = prof.number; ar.code = prof.code; ar.team = prof.team;
            racers.Add(ar);
            allCars.Add(aiCar);
            ai++;
        }
        log.AppendLine($"grid: {ai} AI + player in P{playerSlot + 1}");

        Lighting();
        log.Append(B05Savanna(scenery, center, tangents, keepOut));   // B05: escarpment rings + framed granite kopjes (+ landmark audit)
        var trackCfg = EnsureTrackConfig(TrackConfigPath, "savanna", "Savanna Circuit", "SavannaCircuit", Mathf.Ceil(length * 3 / 24f / 5f) * 5f, length); // par: ~24 m/s average + margin
        SetupRace(car, cps, racers, allCars, trackPath, trackCfg, PostProfile(), 3000f);   // B05: the far escarpment ring sits at 2-2.5 km

        EditorSceneManager.SaveScene(scene, ScenePath);
        if (SceneryV2Enabled) log.AppendLine(SceneryV2.Apply("savanna"));   // N2: terrain, re-seated props, ground transitions (before the HD probes)
        if (HDEnabled) log.AppendLine(HDVisuals.Track("savanna")); if (HDEnabled && B11Enabled) { log.AppendLine(HDVisuals.B11("savanna")); log.AppendLine(BuildScene.B11Savanna()); }   // B11: ground + surfaces   // D9: HD materials / sky / probes after every rebuild
        if (SceneryV2Enabled) log.AppendLine(SceneryV2.Haze("savanna"));    // N2: per-track haze over the HDRI sky
        if (B13Enabled) log.AppendLine(B13DistanceBoards(ScenePath));   // B13 (A091): 150/100/50 braking boards
        log.Append(Wildlife.Build("savanna"));                              // WL1: herds + birds on the final ground (throws on keep-out)
        log.Append(Wildlife.Acacia("SV-G1"));                               // WL1: the umbrella acacia beside the skyline giraffes
        if (B10Enabled) log.Append(B10Wildlife(center, keepOut));            // B10 (A068): trees clear of the herds + habitat dressing round each herd
        EnsureBuildScenes(ScenePath);
        AssetDatabase.SaveAssets();
        log.AppendLine("saved " + ScenePath);
        return log.ToString();
    }

    // Volume, cameras, race manager, HUD, audio, quality: shared by every track.
    // World audio (D3, docs/WORLD_AUDIO_PLAN.md §6): the tunables asset, created only if missing.
    const string WorldAudioPath = "Assets/SunscarRun/ScriptableObjects/Audio/WorldAudio.asset";
    static WorldAudioConfig EnsureWorldAudioConfig()
    {
        var c = AssetDatabase.LoadAssetAtPath<WorldAudioConfig>(WorldAudioPath);
        if (c) return c;
        if (!AssetDatabase.IsValidFolder("Assets/SunscarRun/ScriptableObjects/Audio")) AssetDatabase.CreateFolder("Assets/SunscarRun/ScriptableObjects", "Audio");
        c = ScriptableObject.CreateInstance<WorldAudioConfig>(); AssetDatabase.CreateAsset(c, WorldAudioPath); return c;
    }

    // Adds the WorldAudio component to the four built race scenes without a full rebuild (same wiring as SetupRace).
    public static string AddWorldAudio()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var path in new[] { "Assets/SunscarRun/Scenes/SavannaCircuit.unity", "Assets/SunscarRun/Scenes/MbareStreet.unity",
                                     "Assets/SunscarRun/Scenes/VictoriaFalls.unity", "Assets/SunscarRun/Scenes/CapeTown.unity" })
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var loop = Object.FindFirstObjectByType<RaceManager>();
            var audio = loop ? loop.GetComponent<RaceAudio>() : null;
            if (!loop || !audio) { sb.AppendLine(path + ": no RaceManager/RaceAudio"); continue; }
            var world = loop.GetComponent<WorldAudio>() ?? loop.gameObject.AddComponent<WorldAudio>();
            world.loop = loop; world.car = audio.car; world.config = EnsureWorldAudioConfig();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            sb.AppendLine(path + ": WorldAudio on " + loop.name + ", car " + (audio.car ? audio.car.name : "null"));
        }
        return sb.ToString();
    }

    // D5: adds RewindSystem / GhostRecorder / GhostPlayer to the four built race scenes without a full rebuild (same wiring as SetupRace).
    public static string AddRaceFeel()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var path in new[] { "Assets/SunscarRun/Scenes/SavannaCircuit.unity", "Assets/SunscarRun/Scenes/MbareStreet.unity",
                                     "Assets/SunscarRun/Scenes/VictoriaFalls.unity", "Assets/SunscarRun/Scenes/CapeTown.unity" })
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var loop = Object.FindFirstObjectByType<RaceManager>();
            if (!loop) { sb.AppendLine(path + ": missing RaceManager"); continue; }
            FeelBuild.SetupRaceFeel(loop);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            sb.AppendLine(path + ": rewind+ghost on " + loop.name);
        }
        return sb.ToString();
    }

    // D4: adds ChaseCamFeel / Speed FX Volume / SpeedLines to the four built race scenes without a full rebuild (same wiring as SetupRace).
    public static string AddCameraFeel()
    {
        var sb = new System.Text.StringBuilder();
        var prof = FeelBuild.EnsureProfile();
        foreach (var path in new[] { "Assets/SunscarRun/Scenes/SavannaCircuit.unity", "Assets/SunscarRun/Scenes/MbareStreet.unity",
                                     "Assets/SunscarRun/Scenes/VictoriaFalls.unity", "Assets/SunscarRun/Scenes/CapeTown.unity" })
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var loop = Object.FindFirstObjectByType<RaceManager>();
            var ctl = Object.FindFirstObjectByType<CameraController>();
            var cam = Camera.main;
            if (!loop || !ctl || !cam || !loop.car) { sb.AppendLine(path + ": missing RaceManager/CameraController/camera/car"); continue; }
            var old = GameObject.Find("Speed FX Volume"); if (old) Object.DestroyImmediate(old);
            var oldLines = cam.GetComponent<SpeedLines>(); if (oldLines) Object.DestroyImmediate(oldLines);
            FeelBuild.SetupCameras(ctl.cameras[0], null, null, loop, prof);
            FeelBuild.SetupSpeedFx(cam, loop.car, FeelBuild.SpeedLineMaterial(), prof);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            sb.AppendLine(path + ": feel on " + ctl.cameras[0].name + ", car " + loop.car.name);
        }
        return sb.ToString();
    }

    static void SetupRace(CarController car, List<Checkpoint> cps, List<Racer> racers, List<CarController> allCars,
                          TrackPath trackPath, TrackConfig trackCfg, VolumeProfile post, float farClip)
    {
        var volume = new GameObject("Global Volume").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = post;

        // ---------- camera ----------
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.farClipPlane = farClip; cam.nearClipPlane = 0.2f;
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<CinemachineBrain>();
        var camData = cam.GetUniversalAdditionalCameraData();
        camData.renderPostProcessing = true;
        camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; camData.antialiasingQuality = AntialiasingQuality.Low;   // D9: MSAA 2x + SMAA Low
        camGo.transform.SetPositionAndRotation(car.transform.TransformPoint(0, 2.5f, -7f), car.transform.rotation);

        camGo.GetComponent<CinemachineBrain>().DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);

        // Three views (GAME_DESIGN_PLAN §5) under a "Cameras" root; CameraController keeps exactly one active.
        BuildCameraTargets(car);
        var camsRoot = new GameObject("Cameras").transform;
        CinemachineCamera VCam(string n, float fov, float near)
        {
            var go = new GameObject(n);
            go.transform.SetParent(camsRoot, false);
            go.transform.SetPositionAndRotation(camGo.transform.position, camGo.transform.rotation);
            var v = go.AddComponent<CinemachineCamera>();
            var l = v.Lens; l.FieldOfView = fov; l.FarClipPlane = farClip; l.NearClipPlane = near; v.Lens = l;
            return v;
        }
        // Chase: follow the root with world up, compose on a look target ahead of the car.
        var vcam = VCam("Chase Cam", 60f, 0.2f);
        var vcamGo = vcam.gameObject;
        var follow = vcamGo.AddComponent<CinemachineFollow>();
        follow.FollowOffset = new Vector3(0f, 2.05f, -6.2f);
        var ts = follow.TrackerSettings;
        ts.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.LockToTargetWithWorldUp;
        ts.PositionDamping = new Vector3(0.30f, 0.25f, 0.15f);
        ts.RotationDamping = new Vector3(0f, 0.55f, 0f);
        follow.TrackerSettings = ts;
        var comp = vcamGo.AddComponent<CinemachineRotationComposer>();
        comp.Damping = new Vector2(0.15f, 0.15f);
        var fx = vcamGo.AddComponent<ChaseCamFX>();
        fx.baseFov = 60f; fx.speedFov = 12f;
        // Hood: hard-locked to the hood anchor, rotating with it.
        var hood = VCam("Hood Cam", 68f, 0.1f);
        hood.gameObject.AddComponent<CinemachineHardLockToTarget>().Damping = 0f;
        hood.gameObject.AddComponent<CinemachineRotateWithFollowTarget>().Damping = 0.05f;
        // Cockpit: the driver's eye (left-hand drive).
        var cockpit = VCam("Cockpit Cam", 72f, 0.05f);
        cockpit.gameObject.AddComponent<CinemachineHardLockToTarget>().Damping = 0f;
        cockpit.gameObject.AddComponent<CinemachineRotateWithFollowTarget>().Damping = 0.08f;
        // Impact shake (T13): every race camera listens to the player's CinemachineImpulseSource.
        foreach (var v in new[] { vcam, hood, cockpit }) v.gameObject.AddComponent<CinemachineImpulseListener>();
        // Skid marks (T14): one shared ring-buffer mesh for every car.
        var skidGo = new GameObject("Skidmarks", typeof(MeshFilter), typeof(MeshRenderer));
        skidGo.AddComponent<SkidmarkManager>();
        skidGo.GetComponent<MeshRenderer>().sharedMaterial = SkidMaterial();
        var camCtl = camsRoot.gameObject.AddComponent<CameraController>();
        camCtl.cameras = new[] { vcam, hood, cockpit };
        camCtl.Bind(car);
        camCtl.Set(CameraView.Chase, false);

        // ---------- race manager ----------
        var raceGo = new GameObject("Race");
        var loop = raceGo.AddComponent<RaceManager>();
        loop.track = trackCfg;
        loop.mode = RaceMode.CircuitRace;
        loop.car = car;
        loop.checkpoints = cps.ToArray();
        loop.racers = racers;
        loop.laps = trackCfg.laps;
        loop.parSeconds = trackCfg.parSeconds;
        var tracker = raceGo.AddComponent<PositionTracker>();
        tracker.path = trackPath; tracker.manager = loop;
        foreach (var c in allCars) { var drv = c.GetComponent<AIDriver>(); if (drv) drv.manager = loop; }
        var hud = raceGo.AddComponent<RaceHUD>(); hud.loop = loop; hud.car = car; hud.tracker = tracker;
        var audio = raceGo.AddComponent<RaceAudio>(); audio.loop = loop; audio.car = car;
        var world = raceGo.AddComponent<WorldAudio>(); world.loop = loop; world.car = car; world.config = EnsureWorldAudioConfig();
        fx.car = car; fx.loop = loop;
        // D4 camera & speed feel (docs/FEEL_GHOST_PLAN.md §2): ChaseCamFeel + Perlin on the chase cam, speed blur + lines.
        var feelProf = FeelBuild.EnsureProfile();
        FeelBuild.SetupCameras(vcam, null, null, loop, feelProf);   // hood / cockpit unchanged (no CameraSpeedNoise)
        FeelBuild.SetupSpeedFx(cam, car, FeelBuild.SpeedLineMaterial(), feelProf);
        FeelBuild.SetupRaceFeel(loop);   // D5 ghost + rewind
        log.AppendLine($"par {loop.parSeconds}s for {loop.laps} laps");

        // ---------- quality, HDR ----------
        var names = QualitySettings.names;
        QualitySettings.SetQualityLevel(names.Length - 1, true);
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            urp.supportsHDR = true;
            urp.shadowDistance = 220f;
            EditorUtility.SetDirty(urp);
            log.AppendLine($"quality '{names[names.Length - 1]}', URP asset {urp.name}, HDR on, shadow distance 220");
        }

    }

    // ================= camera targets =================
    // Body/CameraTargets/{ChaseCamera, HoodCamera, CockpitCamera} (GAME_DESIGN_PLAN §5), plus a "Steer Pivot" at the
    // steering wheel's centre so the wheel visual can turn about its column (the glb's STEER_HR node sits at the car
    // origin, so rotating it directly would swing the wheel around the car).
    static void BuildCameraTargets(CarController car)
    {
        var body = car.bodyVisual;
        var root = car.transform;
        var targets = new GameObject(CameraController.TargetsName).transform;
        targets.SetParent(body, false);
        Transform Anchor(string n, Vector3 local)
        {
            var t = new GameObject(n).transform;
            t.SetParent(targets, false);
            t.position = root.TransformPoint(local); t.rotation = root.rotation;
            return t;
        }
        Anchor("ChaseCamera", new Vector3(0f, 1.0f, 3.2f));
        Anchor("HoodCamera", new Vector3(0f, 1.04f, 0.70f));

        Vector3 eye = new Vector3(-0.36f, 1.02f, -0.15f);   // fallback (left-hand drive)
        var steer = body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "STEER_HR");
        if (steer)
        {
            var pts = new List<Vector3>();
            foreach (var mf in steer.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                foreach (var v in mf.sharedMesh.vertices) pts.Add(root.InverseTransformPoint(mf.transform.TransformPoint(v)));
            }
            if (pts.Count > 10)
            {
                Vector3 c = Vector3.zero; foreach (var p in pts) c += p; c /= pts.Count;
                // Rim bounds are dominated by the hub/paddles, so the column axis is taken as the driver's line of
                // sight to the wheel centre (eye 0.20 m up, 0.50 m back): the wheel faces the driver, as in the glb.
                eye = c + Vector3.up * 0.20f - Vector3.forward * 0.50f;
                Vector3 axis = (c - eye).normalized;
                var pivot = new GameObject("Steer Pivot").transform;
                pivot.SetParent(steer.parent, false);
                pivot.position = root.TransformPoint(c);
                pivot.rotation = root.rotation * Quaternion.LookRotation(axis, Vector3.up);
                steer.SetParent(pivot, true);
                log.AppendLine($"steering wheel centre {c.x:F2},{c.y:F2},{c.z:F2}, column axis {axis.x:F2},{axis.y:F2},{axis.z:F2}");
            }
        }
        else log.AppendLine("STEER_HR not found: cockpit eye uses the fallback");
        Anchor("CockpitCamera", eye);
        log.AppendLine($"cockpit eye {eye.x:F2},{eye.y:F2},{eye.z:F2}");
    }

    // ================= track =================
    static List<Vector3> SampleTrack(out List<Vector3> tangents, out float length)
    {
        Vector2[] ctrl =
        {
            new Vector2(0, 0), new Vector2(140, 0), new Vector2(225, 35), new Vector2(250, 125),
            new Vector2(205, 200), new Vector2(120, 215), new Vector2(70, 165), new Vector2(5, 185),
            new Vector2(-85, 210), new Vector2(-170, 160), new Vector2(-195, 70), new Vector2(-130, 5),
        };
        var dense = new List<Vector3>();
        int n = ctrl.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 p0 = ctrl[(i - 1 + n) % n], p1 = ctrl[i], p2 = ctrl[(i + 1) % n], p3 = ctrl[(i + 2) % n];
            for (int s = 0; s < 60; s++)
            {
                float t = s / 60f;
                Vector2 q = 0.5f * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t);
                dense.Add(new Vector3(q.x, 0, q.y));
            }
        }
        // Resample to ~2 m spacing
        var pts = new List<Vector3> { dense[0] };
        float acc = 0f; length = 0f;
        for (int i = 1; i <= dense.Count; i++)
        {
            Vector3 a = dense[i - 1], b = dense[i % dense.Count];
            float d = Vector3.Distance(a, b); length += d; acc += d;
            if (acc >= 2f && i < dense.Count) { pts.Add(b); acc = 0f; }
        }
        // Centre the circuit on the origin
        Vector3 mid = Vector3.zero; foreach (var p in pts) mid += p; mid /= pts.Count; mid.y = 0;
        for (int i = 0; i < pts.Count; i++) pts[i] -= mid;
        tangents = new List<Vector3>();
        for (int i = 0; i < pts.Count; i++)
            tangents.Add((pts[(i + 1) % pts.Count] - pts[(i - 1 + pts.Count) % pts.Count]).normalized);
        return pts;
    }

    static GameObject Ribbon(string name, List<Vector3> c, List<Vector3> tan, float l, float r, float yl, float yr,
                             float vTile, Material mat, Transform parent, bool collider)
    {
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        float dist = 0f; int n = c.Count;
        for (int i = 0; i <= n; i++)
        {
            int k = i % n;
            if (i > 0) dist += Vector3.Distance(c[i - 1], c[k]);
            Vector3 right = Vector3.Cross(Vector3.up, tan[k]).normalized;
            verts.Add(c[k] + right * l + Vector3.up * yl);
            verts.Add(c[k] + right * r + Vector3.up * yr);
            uvs.Add(new Vector2(0, dist / vTile)); uvs.Add(new Vector2(1, dist / vTile));
            if (i < n) { int b = i * 2; tris.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 }); }
        }
        var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, name.Replace(" ", ""));
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (collider) go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
        return go;
    }

    static void Wall(string name, List<Vector3> c, List<Vector3> tan, float offset, float h, float thick, Material mat, Transform parent)
    {
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        int n = c.Count; float dist = 0f;
        // Three faces (road side, top, far side), each with its own vertices so normals are clean.
        Vector3[,] face =
        {
            { new Vector3(offset - thick / 2, 0, 0), new Vector3(offset - thick / 2, h, 0) },
            { new Vector3(offset - thick / 2, h, 0), new Vector3(offset + thick / 2, h, 0) },
            { new Vector3(offset + thick / 2, h, 0), new Vector3(offset + thick / 2, 0, 0) },
        };
        for (int f = 0; f < 3; f++)
        {
            int start = verts.Count; dist = 0f;
            for (int i = 0; i <= n; i++)
            {
                int k = i % n;
                if (i > 0) dist += Vector3.Distance(c[i - 1], c[k]);
                Vector3 right = Vector3.Cross(Vector3.up, tan[k]).normalized;
                for (int e = 0; e < 2; e++)
                {
                    var o = face[f, e];
                    verts.Add(c[k] + right * o.x + Vector3.up * o.y);
                    uvs.Add(new Vector2(e, dist / 6f));
                }
                if (i < n)
                {
                    int a0 = start + i * 2, a1 = a0 + 1, b0 = a0 + 2, b1 = a0 + 3;
                    // Wind so the face points away from the wall's centre line
                    tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                }
            }
        }
        var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, name.Replace(" ", ""));
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        var mc = go.AddComponent<MeshCollider>();
        mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
        mc.sharedMaterial = BarrierPhysics();
    }

    static PhysicsMaterial barrierPm;
    static PhysicsMaterial BarrierPhysics()
    {
        if (barrierPm) return barrierPm;
        string path = gen + "/Barrier.physicMaterial";
        AssetDatabase.DeleteAsset(path);
        barrierPm = new PhysicsMaterial("Barrier") { dynamicFriction = 0f, staticFriction = 0f, bounciness = 0.15f,
            frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Average };
        AssetDatabase.CreateAsset(barrierPm, path);
        return barrierPm;
    }

    // B02 A013: checkpoint gates keep only the trigger (no cylinder poles or plank over the road); the start gantry carries the S/F visual.
    public static bool GateVisuals = false;
    const string BannerDir = "Assets/SunscarRun/Art/Textures/Banners/";
    static readonly string[] SponsorAds = { "sponsor_kweza_tyres_2048x512.png", "sponsor_dustline_motor_oil_2048x512.png", "sponsor_tsunga_energy_2048x512.png" };

    static Material BannerMat(string name, string file, bool flipV = false)
    {
        string tp = BannerDir + file;
        AssetDatabase.ImportAsset(tp, ImportAssetOptions.ForceSynchronousImport);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp) ?? throw new System.Exception("missing banner " + tp);
        var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
        if (ti.maxTextureSize != 2048 || ti.wrapMode != TextureWrapMode.Clamp || ti.anisoLevel != 4)
        { ti.maxTextureSize = 2048; ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 4; ti.SaveAndReimport(); }
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.92f));
        m.SetFloat("_Smoothness", 0.22f); m.SetFloat("_Metallic", 0f);
        if (flipV) { m.SetTextureScale("_BaseMap", new Vector2(1f, -1f)); m.SetTextureOffset("_BaseMap", new Vector2(0f, 1f)); }   // the glb sign UVs run top-down
        string path = $"{gen}/Materials/{name}.mat";
        AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // B02 A014/A017: shared start gantry = the race_starting_line truss model (as Mbare) with 5 light pods; the START sign can
    // carry a printed event banner (startBanner, 6.2:1) and the two ad panels get fictional sponsor prints (F7a). Box fallback
    // when the model is not imported. No floating TMP.
    static void StartGantryRig(string prefix, Transform cpRoot, Vector3 c0, Vector3 t0, float pl, float pr, Material matGantry, Material matPod, string startBanner, int adSeed)
    {
        var rot = Quaternion.LookRotation(t0);
        Vector3 r = Vector3.Cross(Vector3.up, t0).normalized;
        Vector3 g0 = c0 + t0 * 3f;
        var gantry = new GameObject("Start Gantry").transform; gantry.SetParent(cpRoot);
        Box("Gantry Post L", gantry, g0 - r * pl + Vector3.up * 4.25f, rot, new Vector3(0.8f, 8.5f, 0.8f), matGantry);
        Box("Gantry Post R", gantry, g0 + r * pr + Vector3.up * 4.25f, rot, new Vector3(0.8f, 8.5f, 0.8f), matGantry);
        Box("Gantry Beam", gantry, g0 + r * (pr - pl) / 2f + Vector3.up * 8.2f, rot, new Vector3(pl + pr + 0.8f, 0.9f, 0.9f), matGantry);
        float podY = 7.3f; Vector3 podBack = t0 * 0.3f;
        if (UseModel("start_gantry"))
        {
            float span = pl + pr + 2f;
            var gm = SceneryAssets.Place("start_gantry", g0 + r * (pr - pl) / 2f, rot.eulerAngles.y, span / 20f, gantry);
            if (gm)
            {
                foreach (var nm in new[] { "Gantry Post L", "Gantry Post R", "Gantry Beam" }) { var t = gantry.Find(nm); if (t) Object.DestroyImmediate(t.gameObject); }
                var gb = gm.GetComponentsInChildren<Renderer>().Select(x => x.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
                podY = gb.max.y * 0.70f; podBack = t0 * (gb.extents.z + 0.3f);
                int ads = 0;
                var adBoxes = new List<(Bounds b, Material m)>(); Bounds? signB = null;
                foreach (var mr in gm.GetComponentsInChildren<MeshRenderer>())
                {
                    var ms = mr.sharedMaterials; var mesh = mr.GetComponent<MeshFilter>().sharedMesh;
                    Bounds WB(int i) { var lb = mesh.GetSubMesh(i).bounds; var wb = new Bounds(mr.transform.TransformPoint(lb.center), Vector3.zero);
                        for (int k = 0; k < 8; k++) wb.Encapsulate(mr.transform.TransformPoint(lb.center + Vector3.Scale(lb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)))); return wb; }
                    for (int i = 0; i < ms.Length && i < mesh.subMeshCount; i++)
                    {
                        string n = ms[i] ? ms[i].name : "";
                        if (n.StartsWith("Ad_1")) { ms[i] = BannerMat(prefix + "GantryAd1", SponsorAds[adSeed % 3], true); adBoxes.Add((WB(i), ms[i])); ads++; }
                        else if (n.StartsWith("Ad_2")) { ms[i] = BannerMat(prefix + "GantryAd2", SponsorAds[(adSeed + 1) % 3], true); adBoxes.Add((WB(i), ms[i])); ads++; }
                        else if (n.StartsWith("Start_Texture")) signB = WB(i);
                    }
                    mr.sharedMaterials = ms;
                }
                // R1: hang the light pods directly under the START sign (they floated in front of the truss on Savanna and sat over the sign text on Mbare / CT)
                if (signB.HasValue) { podY = signB.Value.min.y - 0.42f; podBack = t0 * Vector3.Dot(g0 - signB.Value.center, t0); }
                if (signB.HasValue && startBanner != null)
                {   // event banner over the START sign, on the approach face (upright Unity quad UVs)
                    var sb2 = signB.Value; float dz = Mathf.Abs(Vector3.Dot(sb2.extents, t0));
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>());
                    q.name = "Event Banner"; q.transform.SetParent(gantry, true);
                    q.transform.SetPositionAndRotation(sb2.center - t0 * (dz + 0.04f), Quaternion.LookRotation(t0));
                    q.transform.localScale = new Vector3(Mathf.Abs(Vector3.Dot(sb2.size, r)), sb2.size.y, 1f);
                    q.GetComponent<Renderer>().sharedMaterial = BannerMat(prefix + "GantryStart", startBanner); ads++;
                }
                // the model's two ad panels face away from the grid: mirror them onto the approach face (Unity quads, upright UVs)
                if (signB.HasValue)
                    foreach (var (ab, am) in adBoxes)
                    {
                        float d = Vector3.Dot(ab.center - signB.Value.center, t0);
                        float w = Mathf.Abs(Vector3.Dot(ab.size, r)), h = ab.size.y;
                        var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>());
                        q.name = "Sponsor Panel"; q.transform.SetParent(gantry, true);
                        q.transform.SetPositionAndRotation(ab.center - t0 * (2f * d + Mathf.Sign(d) * 0.03f), Quaternion.LookRotation(t0));
                        q.transform.localScale = new Vector3(Mathf.Max(w, 0.5f), Mathf.Max(h, 0.3f), 1f);
                        var qm = new Material(am) { name = am.name + "Front" };
                        qm.SetTextureScale("_BaseMap", Vector2.one); qm.SetTextureOffset("_BaseMap", Vector2.zero);
                        string qp = $"{gen}/Materials/{qm.name}.mat"; AssetDatabase.DeleteAsset(qp); AssetDatabase.CreateAsset(qm, qp);
                        q.GetComponent<Renderer>().sharedMaterial = qm; ads++;
                    }
                log.AppendLine($"start gantry model: span {span:F1} m, height {gb.size.y:F1} m, light pods at {podY:F1} m, {ads} printed panels");
            }
        }
        for (int k = 0; k < 5; k++)
            Box($"Start Light {k + 1}", gantry, g0 + r * ((k - 2) * 1.3f) + Vector3.up * podY - podBack, rot, new Vector3(0.8f, 0.8f, 0.5f), matPod, false);
    }

    // poleL/poleR: pole distance left/right of the centreline; the trigger spans trigWidth centred at trigCx (+ = right).
    static Checkpoint Gate(int index, Vector3 pos, Vector3 tan, Material banner, Material pole, Transform parent,
                           float poleL, float poleR, float trigWidth, float trigCx, bool noPoleColliders)
    {
        var root = new GameObject(index == 0 ? "Checkpoint 0 (Start-Finish)" : $"Checkpoint {index}");
        root.transform.SetParent(parent);
        root.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(tan));
        if (!GateVisuals)
        {
            var tg = root.AddComponent<BoxCollider>();
            tg.isTrigger = true; tg.center = new Vector3(trigCx, 2.5f, 0); tg.size = new Vector3(trigWidth, 5f, 3f);
            var rs = new GameObject("Respawn").transform;
            rs.SetParent(root.transform, false); rs.localPosition = new Vector3(0, 0.3f, 4f);
            var c = root.AddComponent<Checkpoint>();
            c.index = index; c.banners = new Renderer[0]; c.respawnPoint = rs;
            return c;
        }
        foreach (int s in new[] { -1, 1 })
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            p.name = "Pole"; p.transform.SetParent(root.transform, false);
            if (noPoleColliders) Object.DestroyImmediate(p.GetComponent<Collider>());
            p.transform.localPosition = new Vector3(s < 0 ? -poleL : poleR, 3.2f, 0); p.transform.localScale = new Vector3(0.5f, 3.2f, 0.5f);
            p.GetComponent<Renderer>().sharedMaterial = pole;
        }
        var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        b.name = "Banner"; Object.DestroyImmediate(b.GetComponent<Collider>());
        b.transform.SetParent(root.transform, false);
        b.transform.localPosition = new Vector3((poleR - poleL) / 2, 6.0f, 0); b.transform.localScale = new Vector3(poleL + poleR + 0.6f, 1.1f, 0.3f);
        b.GetComponent<Renderer>().sharedMaterial = banner;
        var trig = root.AddComponent<BoxCollider>();
        trig.isTrigger = true; trig.center = new Vector3(trigCx, 2.5f, 0); trig.size = new Vector3(trigWidth, 5f, 3f);
        var resp = new GameObject("Respawn").transform;
        resp.SetParent(root.transform, false); resp.localPosition = new Vector3(0, 0.3f, 4f);
        var cp = root.AddComponent<Checkpoint>();
        cp.index = index; cp.banners = new[] { b.GetComponent<Renderer>() }; cp.respawnPoint = resp;
        return cp;
    }

    static float MinDist(Vector3 p, List<Vector3> c)
    {
        float best = float.MaxValue;
        for (int i = 0; i < c.Count; i += 2) best = Mathf.Min(best, (c[i] - p).sqrMagnitude);
        return Mathf.Sqrt(best);
    }

    // Sketchfab acacia (SceneryAssets "acacia", 8 m × scale) with the old primitive acacia as its LOD1; falls back to the
    // primitive. `spare` = distance beyond the scatter keep-out: the model canopy reaches 7.4 m × scale from the trunk, so
    // the scale is capped to keep the canopy outside the old 6 m margin (false = skipped).
    static int acaciaModels;
    static bool AcaciaAny(Vector3 p, System.Random rng, Material bark, Material leaf, Transform parent, float spare)
    {
        if (!UseModel("acacia")) { Acacia(p, rng, bark, leaf, parent); return true; }
        float s = 0.8f + (float)rng.NextDouble() * 0.4f;
        if (spare < 7.4f * s - 6f) { s = (spare + 6f) / 7.4f; if (s < 0.7f) return false; }
        float yaw = (float)rng.NextDouble() * 360f;
        var tmp = new GameObject("tmp").transform; tmp.SetParent(parent);
        Acacia(p, rng, bark, leaf, tmp);
        var prim = tmp.GetChild(0);
        foreach (var c in prim.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        var rs = prim.GetComponentsInChildren<Renderer>(true);
        foreach (var r in rs) r.shadowCastingMode = ShadowCastingMode.Off;
        var go = SceneryAssets.Place("acacia", p, yaw, s, parent, null, rs);
        if (!go) { prim.SetParent(parent, true); Object.DestroyImmediate(tmp.gameObject); return true; }
        prim.SetParent(go.transform, true); prim.name = "LOD1 (primitive)";
        Object.DestroyImmediate(tmp.gameObject);
        go.name = "Acacia";
        acaciaModels++;
        return true;
    }

    // ================= B10 (A064-A068, A036): Savanna trees, scrub, wildlife-area dressing =================
    // The Phase-1 scatter only records acacia slots now (its rng draws are kept, so the kopjes do not move). B10Savanna turns
    // each slot into a lone tree or a loose grove of 3/5/7 (thorn acacia = N1b lex_ram with its own LOD1, plus the scadl
    // woodland "acacia" as the rounder second silhouette), thinning with distance; roadside slots become single near trees with
    // a scrub clump. Scrub = grey-olive lupine mounds + khaki rosemary-willow tufts + dry grass: no gumdrop bush pack.
    // No primitive LOD1 anywhere; LOD1 shadows off, LOD0 shadows only on near / large trees; colliders stripped (behind walls).
    public static bool B10Enabled = true;
    static List<(Vector3 p, float spare, bool road)> b10Slots;
    static readonly Color B10Khaki = new Color(0.62f, 0.58f, 0.42f), B10Olive = new Color(0.84f, 0.86f, 0.66f);

    static bool AcaciaSlot(Vector3 p, System.Random rng, Transform parent, Material bark, Material leaf, float spare, List<(Vector3 p, float spare, bool road)> slots, bool road)
    {
        if (!B10Enabled || !UseModel("thorn_acacia")) return AcaciaAny(p, rng, bark, leaf, parent, spare);
        // same rng draws as AcaciaAny's model path (scale, yaw, then Acacia(): scale, yaw)
        float s = 0.8f + (float)rng.NextDouble() * 0.4f;
        if (spare < 7.4f * s - 6f) { s = (spare + 6f) / 7.4f; if (s < 0.7f) return false; }
        rng.NextDouble(); rng.NextDouble(); rng.NextDouble();
        slots.Add((p, spare, road));
        return true;
    }

    static Material b10SkirtM;
    static void B10Skirt(GameObject go, Bounds before)
    {
        var b = B05Bounds(go);
        if (!b10SkirtM) b10SkirtM = MbdMat("SvdBoulderSkirt", Palette.Hex("#7A6650"), null, 0.02f);
        var sk = GameObject.CreatePrimitive(PrimitiveType.Sphere); sk.name = "Dirt Skirt";
        Object.DestroyImmediate(sk.GetComponent<Collider>());
        sk.transform.SetParent(go.transform, true);
        sk.transform.position = new Vector3(b.center.x, 0.02f, b.center.z);
        sk.transform.rotation = Quaternion.identity;
        var w = go.transform.lossyScale;
        sk.transform.localScale = new Vector3(b.size.x * 1.35f / w.x, 0.14f / w.y, b.size.z * 1.35f / w.z);
        var r = sk.GetComponent<MeshRenderer>(); r.sharedMaterial = b10SkirtM; r.shadowCastingMode = ShadowCastingMode.Off;
    }

    // ================= B11 (A036, A067, A015, A036-Mbare): scene-level parts of the ground/surfaces pass =================
    // Run after HDVisuals.B11 in every build (and by HDVisuals.B11All as a retrofit). Idempotent.
    //   A036: the B10 flat cream 'Dirt Skirt' discs under the Savanna boulders are removed; the baked SceneryV2 dirt apron
    //         (dark dusty ground under every grounded prop) seats the rock instead.
    //   A067: the mint lupine mound was the most common Savanna clump. Every lupine becomes either nothing (sparser), a small
    //         thorn acacia sapling (thorny silhouette), or a dry olive-khaki tinted lupine; rosemary tufts get the same khaki.
    public static bool B11Enabled = true;
    static Material B11DryCopy(Material src)
    {
        if (!src || src.name.EndsWith("_B11Dry")) return src;
        string path = $"Assets/Generated/Materials/{src.name}_B11Dry.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
        m.CopyPropertiesFromMaterial(src); m.name = src.name + "_B11Dry";
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", src.GetColor("_BaseColor") * new Color(0.62f, 0.56f, 0.36f, 1f));   // mint-white leaves -> dry olive-khaki
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Min(0.1f, m.GetFloat("_Smoothness")));
        EditorUtility.SetDirty(m);
        return m;
    }
    public static string B11Savanna()
    {
        int skirts = 0, lupDel = 0, lupThorn = 0, lupTint = 0;
        bool lupDone = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(t => t.name == "Thorn scrub (B11)");
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t && t.name == "Dirt Skirt" && t.GetComponent<MeshRenderer>() && t.GetComponent<MeshRenderer>().sharedMaterial && t.GetComponent<MeshRenderer>().sharedMaterial.name.StartsWith("SvdBoulderSkirt")).ToList())
        { Object.DestroyImmediate(t.gameObject); skirts++; }
        var rng = new System.Random(1111);
        bool IsLupine(GameObject g) => g.GetComponentsInChildren<MeshFilter>(true).Any(f => f.sharedMesh && (f.sharedMesh.name.Contains("fynbos_shrub") || AssetDatabase.GetAssetPath(f.sharedMesh).Contains("lupine")));
        var cands = new List<GameObject>();
        foreach (var r in Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (IsLupine(r.gameObject)) cands.Add(r.gameObject);
        foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!f.sharedMesh || !(f.sharedMesh.name.Contains("fynbos_shrub") || AssetDatabase.GetAssetPath(f.sharedMesh).Contains("lupine"))) continue;
            if (f.GetComponentInParent<LODGroup>()) continue;   // covered above
            var pa = f.transform.parent;
            var top = pa && pa.childCount <= 3 && !pa.GetComponent<MeshFilter>() && pa.parent ? pa : f.transform;
            if (!cands.Contains(top.gameObject)) cands.Add(top.gameObject);
        }
        if (lupDone) cands.Clear();   // idempotent: a re-run does not thin the scrub again
        foreach (var g in cands)
        {
            if (!g) continue;
            double d = rng.NextDouble();
            if (d < 0.4) { Object.DestroyImmediate(g); lupDel++; continue; }
            if (d < 0.7 && UseModel("thorn_acacia"))
            {
                var p = g.transform.position; var par = g.transform.parent;
                var go = SceneryAssets.Place("thorn_acacia", p, (float)rng.NextDouble() * 360f, 0.16f + (float)rng.NextDouble() * 0.1f, par);
                if (go)
                {
                    go.name = "Thorn scrub (B11)";
                    foreach (var col in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
                    foreach (var rr in go.GetComponentsInChildren<Renderer>(true)) rr.shadowCastingMode = ShadowCastingMode.Off;
                    B9Cull(go, 0.03f);
                    Object.DestroyImmediate(g); lupThorn++; continue;
                }
            }
            foreach (var mr in g.GetComponentsInChildren<MeshRenderer>(true)) { var ms = mr.sharedMaterials; for (int k = 0; k < ms.Length; k++) ms[k] = B11DryCopy(ms[k]); mr.sharedMaterials = ms; }
            lupTint++;
        }
        return $"B11 Savanna: removed {skirts} boulder skirt discs (A036); lupine {cands.Count} → {lupDel} removed, {lupThorn} thorn saplings, {lupTint} dry-tinted (A067)";
    }

    // A015: VF tyre stacks read as a dark striped ribbon: worn-rubber material with a sheen + a little lift so the
    // individual tyres separate in the chase view (material copies, the merged meshes stay as built; no shadows added).
    public static string B11Tyres()
    {
        int n = 0; var done = new Dictionary<Material, Material>();
        foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.name.StartsWith("Wall Models Tyres")))
        {
            var ms = mr.sharedMaterials;
            for (int k = 0; k < ms.Length; k++)
            {
                var src = ms[k]; if (!src) continue;
                if (src.name.StartsWith("VfdTyreB11")) continue;
                if (!done.TryGetValue(src, out var cp))
                {
                    string path = $"Assets/Generated/VicFalls/Materials/VfdTyreB11_{done.Count}.mat";
                    cp = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (!cp) { cp = new Material(src); AssetDatabase.CreateAsset(cp, path); }
                    cp.CopyPropertiesFromMaterial(src); cp.name = $"VfdTyreB11_{done.Count}";
                    var c = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white;
                    if (c.grayscale > 0.6f) c = new Color(1.35f, 1.35f, 1.35f, 1f); else c = c * 1.35f;   // rubber is the darkest part: lift it, keep the paint
                    if (cp.HasProperty("_BaseColor")) cp.SetColor("_BaseColor", c);
                    if (cp.HasProperty("_Smoothness")) cp.SetFloat("_Smoothness", 0.42f);
                    cp.enableInstancing = true; EditorUtility.SetDirty(cp);
                    done[src] = cp;
                }
                ms[k] = cp;
            }
            mr.sharedMaterials = ms; n++;
        }
        return $"B11 VF tyres: {n} tyre-wall renderers → {done.Count} worn-rubber material copies (A015)";
    }

    // B13 (A091): printed F7b 150/100/50 braking boards on Savanna / Victoria Falls / Cape Town (Mbare builds its own in
    // MbDress). Braking zones from Sv2Landmarks.Zones on the scene's TrackPath (wall faces raycast), boards on the outside
    // of each corner, 3.4 m beyond the barrier (≥ 1.5 m at the angled board's inner edge), counting down to the turn-in. One merged renderer (2 materials), no
    // shadows, no colliders. Idempotent: replaces "B13 Distance Boards". Run on the open scene or a scene path.
    public static bool B13Enabled = true;
    public static string B13DistanceBoards(string scenePath = null)
    {
        if (!string.IsNullOrEmpty(scenePath) && EditorSceneManager.GetActiveScene().path != scenePath) EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        var scene = EditorSceneManager.GetActiveScene();
        var old = GameObject.Find("B13 Distance Boards"); if (old) Object.DestroyImmediate(old);
        var tp = Object.FindFirstObjectByType<TrackPath>(); if (!tp) return "B13 boards: no TrackPath in " + scene.name;
        Physics.SyncTransforms();
        var field = Sv2TrackField.FromTrackPath(tp, Physics.DefaultRaycastLayers);
        var zones = Sv2Landmarks.Zones(field).Where(z => z.kind == "brake").ToList();
        const string dir = "Assets/Generated/B13";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Generated", "B13");
        Material LoadOrMake(string name, System.Func<Material> make)
        {
            string p = $"{dir}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = make(); AssetDatabase.CreateAsset(m, p); }
            return m;
        }
        const string file = "distance_boards_atlas_1536x512.png", dst = "Assets/SunscarRun/Art/Textures/Campaign/" + file;
        if (!File.Exists(dst)) { File.Copy("HDStaging/campaign/signage_f7b/" + file, dst); AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport); }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        var baseMat = GraphicsSettings.currentRenderPipeline.defaultMaterial;
        var mBoard = LoadOrMake("B13DistanceBoardsAll", () => new Material(baseMat));
        mBoard.SetTexture("_BaseMap", tex); mBoard.SetColor("_BaseColor", Color.white); mBoard.SetFloat("_Smoothness", 0.3f);
        mBoard.EnableKeyword("_EMISSION"); mBoard.SetTexture("_EmissionMap", tex); mBoard.SetColor("_EmissionColor", Color.white * 0.08f); mBoard.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; mBoard.enableInstancing = true;
        var mPost = LoadOrMake("B13BoardSteel", () => new Material(baseMat));
        mPost.SetColor("_BaseColor", Palette.Hex("#5E646A")); mPost.SetFloat("_Smoothness", 0.35f); mPost.enableInstancing = true;
        EditorUtility.SetDirty(mBoard); EditorUtility.SetDirty(mPost);
        var tmpCube = GameObject.CreatePrimitive(PrimitiveType.Cube); var cube = tmpCube.GetComponent<MeshFilter>().sharedMesh; Object.DestroyImmediate(tmpCube);
        Mesh Quad(int k)
        {
            float u0 = k / 3f + 0.002f, u1 = (k + 1) / 3f - 0.002f;
            var q = new Mesh();
            q.SetVertices(new List<Vector3> { new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) });
            q.SetUVs(0, new List<Vector2> { new Vector2(u0, 0.002f), new Vector2(u1, 0.002f), new Vector2(u0, 0.998f), new Vector2(u1, 0.998f) });
            q.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0); q.SetNormals(Enumerable.Repeat(Vector3.forward, 4).ToList()); return q;
        }
        var quads = new[] { Quad(0), Quad(1), Quad(2) };
        var boards = new List<CombineInstance>(); var posts = new List<CombineInstance>();
        var placed = new List<Vector3>(); int n = 0, rejected = 0; var dbg = new StringBuilder();
        foreach (var z in zones)
        {
            int side = z.turnDeg > 0 ? -1 : 1;   // outside of the corner
            float turnIn = z.arc + 90f;
            for (int k = 0; k < 3; k++)
            {
                float s = turnIn - (150f - k * 50f);
                var p = field.SpotAt(s, side, 3.4f, out var face);
                int i = field.IndexAtArc(s); Vector3 tv = field.TangentAtIndex(i);
                face = Quaternion.LookRotation((face * Vector3.forward * 0.65f - tv * 0.76f).normalized);   // angled at the approach
                bool ok = true;
                float minB = 99f;
                foreach (var dx in new[] { -1.4f, 0f, 1.4f }) { var h = field.Query(p + face * new Vector3(dx, 0, 0)); minB = Mathf.Min(minB, h.beyond); if (h.beyond < 1.5f) ok = false; }
                if (placed.Any(q => (q - p).sqrMagnitude < 9f)) ok = false;
                if (!ok) { rejected++; if (dbg.Length < 400) dbg.Append($" [{s:F0}/{side} b{minB:F1} o{field.Outer(i, side):F1}]"); continue; }
                float gy = field.Point(i).y;
                if (Physics.Raycast(p + Vector3.up * 40f, Vector3.down, out var gh, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && Mathf.Abs(gh.point.y - gy) < 6f) gy = gh.point.y;
                p.y = gy; placed.Add(p);
                if (n == 1) { var cam = field.Point(field.IndexAtArc(s - 45f)); dbg.Append($" first board ({p.x:F0},{p.y:F1},{p.z:F0}); cam ({cam.x:F1},{cam.z:F1}) yaw {Mathf.Atan2(tv.x, tv.z) * Mathf.Rad2Deg:F0}"); }
                var M = Matrix4x4.TRS(p, face, Vector3.one);
                foreach (float x in new[] { -0.8f, 0.8f }) posts.Add(new CombineInstance { mesh = cube, transform = M * Matrix4x4.TRS(new Vector3(x, 1.9f, -0.12f), Quaternion.identity, new Vector3(0.12f, 3.8f + 0.3f, 0.12f)) });
                posts.Add(new CombineInstance { mesh = cube, transform = M * Matrix4x4.TRS(new Vector3(0, 2.5f, -0.04f), Quaternion.identity, new Vector3(2.7f, 2.7f, 0.05f)) });
                boards.Add(new CombineInstance { mesh = quads[k], transform = M * Matrix4x4.TRS(new Vector3(0, 2.5f, -0.01f), Quaternion.identity, new Vector3(2.6f, 2.6f, 1f)) });
                n++;
            }
        }
        if (n == 0) return $"B13 boards {scene.name}: 0 placed ({zones.Count} braking zones, {rejected} rejected){dbg}";
        var a = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; a.CombineMeshes(boards.ToArray(), true, true);
        var b = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; b.CombineMeshes(posts.ToArray(), true, true);
        var mesh = new Mesh { name = "B13Boards" + scene.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.CombineMeshes(new[] { new CombineInstance { mesh = a, transform = Matrix4x4.identity }, new CombineInstance { mesh = b, transform = Matrix4x4.identity } }, false, false);
        mesh.RecalculateBounds();
        string mp = $"{dir}/B13Boards{scene.name}.asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
        var go = new GameObject("B13 Distance Boards");
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { mBoard, mPost }; mr.shadowCastingMode = ShadowCastingMode.Off;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        return $"B13 boards {scene.name}: {n} boards at {zones.Count} braking zones ({rejected} rejected: inside the keep-out or crowded){dbg}";
    }

    // A036 (Mbare): the washed-out cream boulders (Scenery pack materials *_CCB59E) get the B05 granite recipe material.
    public static string B11MbareRocks()
    {
        var gran = AssetDatabase.LoadAssetAtPath<Material>("Assets/Generated/Mbare/Materials/MbdGraniteBoulder0.mat");
        if (!gran) return "B11 Mbare rocks: MbdGraniteBoulder0 missing";
        int n = 0; var names = new HashSet<string>();
        foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var ms = mr.sharedMaterials; bool ch = false;
            for (int k = 0; k < ms.Length; k++) if (ms[k] && ms[k].name.Contains("_CCB59E")) { names.Add(ms[k].name); ms[k] = gran; ch = true; }
            if (ch) { mr.sharedMaterials = ms; n++; }
        }
        return $"B11 Mbare rocks: {n} renderers {string.Join(",", names)} → MbdGraniteBoulder0";
    }

    static GameObject B10Tree(string key, Vector3 p, float yaw, float scale, bool shadow, float cull, Transform parent, Color[] paints, System.Func<Vector3, float> clear, ref int rejects)
    {
        if (!UseModel(key)) return null;
        var go = SceneryAssets.Place(key, p, yaw, scale, parent, paints);
        if (!go) return null;
        foreach (var col in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);   // no colliders behind walls
        if (SceneryAssets.KeepOutViolations(go, clear, 3.2f) > 0) { Object.DestroyImmediate(go); rejects++; return null; }
        if (!shadow) foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
        if (cull > 0f) B9Cull(go, cull);
        var lg = go.GetComponent<LODGroup>();
        if (lg)
        {   // GPU budget (B09 lesson): the 13k-tri LOD0 only up close (lodBias 2: 0.24 = ~65 m for a 9 m tree), 5k LOD1 beyond
            var ls = lg.GetLODs();
            if (ls.Length > 1) { ls[0].screenRelativeTransitionHeight = Mathf.Max(ls[0].screenRelativeTransitionHeight, 0.24f); lg.SetLODs(ls); }
        }
        return go;
    }

    static string B10Savanna(Transform scenery, List<Vector3> center, float keepOut, List<(Vector3 p, float spare, bool road)> slots)
    {
        var rng = new System.Random(2010);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        float wall = RoadWidth / 2 + CurbWidth + RunOff + 0.6f;
        float Clear(Vector3 q) => MinDist(q, center) - wall;
        var root = new GameObject("B10 Savanna Trees").transform; root.SetParent(scenery);
        var scrubRoot = new GameObject("B10 Savanna Scrub").transform; scrubRoot.SetParent(scenery);
        int nThorn = 0, nWood = 0, nLone = 0, nGrove = 0, nScrub = 0, nShadow = 0, rejects = 0;
        var olive = new[] { B10Olive }; var khaki = new[] { B10Khaki };
        var placed = new List<Vector3>();
        bool Free(Vector3 q, float r) { foreach (var x in placed) if ((x - q).sqrMagnitude < r * r) return false; return true; }
        GameObject Tree(Vector3 q, bool thorn, float s, bool hero)
        {
            float d = MinDist(q, center);
            if (d < keepOut) return null;
            bool shadow = d < 90f && (hero || s > 1.05f);
            float cull = d > 260f ? 0.03f : d > 140f ? 0.02f : 0.014f;   // lodBias 2: ~520 / 780 / 1100 m for a 9 m tree (haze 81 % at 800 m)
            var go = thorn ? B10Tree("thorn_acacia", q, R(0, 360), s, shadow, cull, root, null, Clear, ref rejects)
                           : B10Tree("woodland_tree", q, R(0, 360), s * 0.95f, shadow, cull, root, olive, Clear, ref rejects);
            if (!go) return null;
            go.name = thorn ? "Thorn acacia (B10 tree)" : "Woodland acacia (B10 tree)";
            if (thorn) nThorn++; else nWood++;
            if (shadow) nShadow++;
            placed.Add(q);
            return go;
        }
        void Scrub(Vector3 c, int n, float rMax)
        {
            for (int k = 0; k < n; k++)
            {
                var q = c + Quaternion.Euler(0, R(0, 360), 0) * Vector3.forward * R(0.5f, rMax);
                if (MinDist(q, center) < keepOut - 2f) continue;
                GameObject go;
                int kind = k % 4;
                if (kind == 0 && UseModel("fynbos_shrub"))
                {   // grey-olive scrub mound (the small woodland saplings read as conifers)
                    go = B10Tree("fynbos_shrub", q, R(0, 360), R(1.1f, 1.9f), false, 0.03f, scrubRoot, null, Clear, ref rejects);
                }
                else if (kind == 3 && UseModel("dry_grass"))
                    go = B10Tree("dry_grass", q, R(0, 360), R(1.0f, 1.8f), false, 0.04f, scrubRoot, null, Clear, ref rejects);
                else
                    go = B10Tree("fynbos_restio", q, R(0, 360), R(1.1f, 1.9f), false, 0.025f, scrubRoot, khaki, Clear, ref rejects);
                if (go) { go.name = "Scrub bush " + nScrub; nScrub++; }
            }
        }
        int idx = 0;
        foreach (var sl in slots)
        {
            idx++;
            float d = MinDist(sl.p, center);
            if (sl.road)
            {   // roadside speed reference: one tree (2 in 5 a thorn pair) + scrub at its foot
                var t = Tree(sl.p, idx % 4 != 3, R(0.85f, 1.2f), true);
                if (t) { nLone++; Scrub(sl.p, 3 + rng.Next(3), 5f); }
                if (idx % 5 < 2) { var q = sl.p + Quaternion.Euler(0, R(0, 360), 0) * Vector3.forward * R(7f, 11f); if (Free(q, 6f)) Tree(q, true, R(0.6f, 0.9f), false); }
                continue;
            }
            // groves of 3/5/7 (thinner far out) or a lone tree; members Poisson-spaced >= 6 m, 6-22 m from the grove centre
            double u = rng.NextDouble();
            int n = u < 0.35 ? 1 : u < 0.70 ? 3 : u < 0.90 ? 5 : 7;
            if (d > 300f) n = Mathf.Min(n, 3);
            if (n == 1) { if (Tree(sl.p, rng.NextDouble() < 0.75, R(1.0f, 1.3f), true)) { nLone++; Scrub(sl.p, 2, 6f); } continue; }
            nGrove++;
            int made = 0;
            for (int k = 0, tries = 0; made < n && tries < n * 6; tries++)
            {
                Vector3 q = k == 0 ? sl.p : sl.p + Quaternion.Euler(0, R(0, 360), 0) * Vector3.forward * R(6f, 10f + 2f * n);
                k++;
                if (!Free(q, 6f)) continue;
                bool thorn = made == 0 || rng.NextDouble() < 0.6;
                if (Tree(q, thorn, made == 0 ? R(1.0f, 1.3f) : R(0.6f, 1.05f), made == 0)) made++;
            }
            Scrub(sl.p, 3 + rng.Next(3), 12f);
        }
        // scrub clumps along the verge beyond the wall (the old 150 gumdrop bushes)
        for (int t = 0, c = 0; t < 900 && c < 60; t++)
        {
            int i = rng.Next(center.Count);
            Vector3 tan = (center[(i + 1) % center.Count] - center[i]).normalized, right = Vector3.Cross(Vector3.up, tan).normalized;
            var p = center[i] + right * (rng.NextDouble() < 0.5 ? -1 : 1) * (keepOut + R(0f, 30f));
            if (MinDist(p, center) < keepOut - 2f) continue;
            Scrub(p, 3 + rng.Next(3), 4f); c++;
        }
        return $"B10 Savanna: {nThorn} thorn acacias + {nWood} woodland acacias ({nLone} lone, {nGrove} groves), {nShadow} cast shadows, {nScrub} scrub/grass, {rejects} keep-out rejects, 0 primitive trees\n";
    }

    // after Wildlife.Build: no B10 tree trunk within 7 m of an animal; each Savanna herd gets 1-2 thorn acacias and scrub on its far side
    static string B10Wildlife(List<Vector3> center, float keepOut)
    {
        var wl = GameObject.Find("Wildlife"); if (!wl) return "B10 wildlife: none\n";
        var ags = wl.GetComponentsInChildren<WildlifeAgent>(true).Select(a => a.transform.position).ToList();
        int removed = 0, added = 0, rej = 0;
        foreach (var r in new[] { "B10 Savanna Trees", "B10 Savanna Scrub" })
        {
            var g = GameObject.Find(r); if (!g) continue;
            foreach (Transform t in g.transform.Cast<Transform>().ToList())
                if (ags.Any(a => new Vector2(a.x - t.position.x, a.z - t.position.z).sqrMagnitude < 49f)) { Object.DestroyImmediate(t.gameObject); removed++; }
        }
        var rng = new System.Random(2068);
        float wall = RoadWidth / 2 + CurbWidth + RunOff + 0.6f;
        float Clear(Vector3 q) => MinDist(q, center) - wall;
        var root = new GameObject("B10 Herd Dressing").transform; root.SetParent(wl.transform);
        var tp = Object.FindFirstObjectByType<TrackPath>();
        foreach (Transform h in wl.transform)
        {
            if (h.name.StartsWith("SV-G1")) continue;   // has the WL1 umbrella acacia
            var hs = h.GetComponentsInChildren<WildlifeAgent>(true); if (hs.Length < 2) continue;
            var c = hs.Aggregate(Vector3.zero, (a, g) => a + g.transform.position) / hs.Length;
            var outw = (c - tp.PointAt(tp.Project(c))); outw.y = 0; outw.Normalize();
            for (int k = 0; k < 2; k++)
            {
                var q = c + outw * (14f + 8f * k) + Vector3.Cross(Vector3.up, outw) * ((k == 0 ? 1 : -1) * (6f + (float)rng.NextDouble() * 8f));
                q.y = hs.Min(g => g.transform.position.y) - 0.15f;
                if (ags.Any(a => new Vector2(a.x - q.x, a.z - q.z).sqrMagnitude < 64f)) continue;
                var go = B10Tree("thorn_acacia", q, (float)rng.NextDouble() * 360f, 0.9f + (float)rng.NextDouble() * 0.35f, false, 0.008f, root, null, Clear, ref rej);
                if (go) { go.name = "Thorn acacia (B10 herd)"; added++; }
                for (int s = 0; s < 3; s++)
                {
                    var sq = q + Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0) * Vector3.forward * (2f + (float)rng.NextDouble() * 5f);
                    if (ags.Any(a => new Vector2(a.x - sq.x, a.z - sq.z).sqrMagnitude < 16f)) continue;
                    var sg = B10Tree(s == 2 ? "dry_grass" : "fynbos_restio", sq, (float)rng.NextDouble() * 360f, 1.2f + (float)rng.NextDouble() * 0.7f, false, 0.03f, root, s == 2 ? null : new[] { B10Khaki }, Clear, ref rej);
                    if (sg) added++;
                }
            }
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        return $"B10 wildlife: {removed} trees/scrub cleared off the herds, {added} herd-dressing models ({rej} rejects)\n";
    }

    static void Acacia(Vector3 p, System.Random rng, Material bark, Material leaf, Transform parent)
    {
        float s = 0.8f + (float)rng.NextDouble() * 0.8f;
        var root = new GameObject("Acacia").transform;
        root.SetParent(parent); root.position = p; root.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
        var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        trunk.transform.SetParent(root, false);
        trunk.transform.localPosition = new Vector3(0, 2.6f * s, 0); trunk.transform.localScale = new Vector3(0.5f * s, 2.6f * s, 0.5f * s);
        trunk.transform.localRotation = Quaternion.Euler(4f, 0, 6f);
        trunk.GetComponent<Renderer>().sharedMaterial = bark;
        // Flat-topped umbrella canopy: the acacia silhouette
        for (int k = 0; k < 3; k++)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(c.GetComponent<Collider>());
            c.transform.SetParent(root, false);
            c.transform.localPosition = new Vector3((k - 1) * 1.8f * s, (5.6f + k % 2 * 0.3f) * s, (k == 1 ? 0.8f : -0.4f) * s);
            c.transform.localScale = new Vector3(5.5f * s, 1.1f * s, 4.2f * s);
            c.GetComponent<Renderer>().sharedMaterial = leaf;
        }
    }

    static void Kopje(Vector3 p, System.Random rng, Material rock, Transform parent)
    {
        var root = new GameObject("Kopje").transform;
        root.SetParent(parent); root.position = p;
        int n = 2 + rng.Next(3);
        for (int k = 0; k < n; k++)
        {
            var r = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            r.transform.SetParent(root, false);
            float s = 2f + (float)rng.NextDouble() * 4f;
            r.transform.localPosition = new Vector3((float)rng.NextDouble() * 5 - 2.5f, s * 0.3f, (float)rng.NextDouble() * 5 - 2.5f);
            r.transform.localScale = new Vector3(s * 1.2f, s * 0.8f, s);
            r.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 20, (float)rng.NextDouble() * 360, 0);
            r.GetComponent<Renderer>().sharedMaterial = rock;
        }
    }

    // ================= car =================
    static PhysicsMaterial carBodyPm;
    static PhysicsMaterial CarBodyPhysics()
    {
        if (carBodyPm) return carBodyPm;
        AssetDatabase.DeleteAsset(gen + "/CarBody.physicMaterial");
        carBodyPm = new PhysicsMaterial("CarBody") { dynamicFriction = 0.2f, staticFriction = 0.2f, bounciness = 0.1f, frictionCombine = PhysicsMaterialCombine.Minimum };
        AssetDatabase.CreateAsset(carBodyPm, gen + "/CarBody.physicMaterial");
        return carBodyPm;
    }

    static VehicleConfig carCfg;

    // The GT3R tuning asset. Created with VehicleConfig's defaults (today's behaviour) only when missing, so
    // tuning done on the asset survives scene rebuilds.
    // Creates Savanna.asset only if missing (later tuning on the asset survives rebuilds); length is refreshed.
    public static TrackConfig EnsureTrackConfig(string path, string id, string display, string sceneName, float par, float length, float aiPace = 1f)
    {
        var cfg = AssetDatabase.LoadAssetAtPath<TrackConfig>(path);
        if (!cfg)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            cfg = ScriptableObject.CreateInstance<TrackConfig>();
            cfg.trackId = id; cfg.displayName = display; cfg.sceneName = sceneName;
            cfg.laps = 3; cfg.gridSize = 6; cfg.parSeconds = par; cfg.aiPace = aiPace;
            AssetDatabase.CreateAsset(cfg, path);
            log.AppendLine("created " + path);
        }
        if (!Mathf.Approximately(cfg.lengthMetres, length)) { cfg.lengthMetres = length; EditorUtility.SetDirty(cfg); }
        return cfg;
    }

    public static VehicleConfig EnsureVehicleConfig()
    {
        var cfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>(CarConfigPath);
        if (!cfg)
        {
            cfg = ScriptableObject.CreateInstance<VehicleConfig>();
            AssetDatabase.CreateAsset(cfg, CarConfigPath);
            log.AppendLine("created " + CarConfigPath);
        }
        if (!cfg.modelPrefab)
        {
            cfg.modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CarModel);
            EditorUtility.SetDirty(cfg);
        }
        return cfg;
    }

    // Adds (or re-enables) a scene in Build Settings, keeping every other existing scene; drops entries whose
    // file no longer exists (e.g. the pre-T02 Assets/Scenes/SavannaCircuit.unity).
    public static void EnsureBuildScenes(string path)
    {
        var list = EditorBuildSettings.scenes.Where(s => File.Exists(s.path)).ToList();
        int i = list.FindIndex(s => s.path == path);
        if (i < 0) list.Add(new EditorBuildSettingsScene(path, true));
        else list[i] = new EditorBuildSettingsScene(path, true);
        EditorBuildSettings.scenes = list.ToArray();
        log.AppendLine("build scenes: " + string.Join(", ", list.Select(s => s.path)));
    }

    // ================= car models (Sketchfab cars, 2026-11-29) =================
    // One entry per glb. Wheel parts are found by rule ("node:<substring of the node or an ancestor>" or
    // "mat:<exact material name>"; the FIRST rule is the tyre and sets the hub + radius). Every wheel-part triangle is
    // assigned to a corner by quadrant (x vs the wheel-set centre, z vs mid-wheelbase) and baked into a mesh under that
    // corner's pivot, so merged axles (911 GT3 R rear) and all-wheels-in-one meshes (R34, E36) spin and steer too.
    public class CarModelProfile
    {
        public string id, display, glb, configPath;
        public string[] wheels;          // wheel-part rules, tyre first
        public string[] hide = new string[0];    // node-name substrings or "mat:" names, hidden on every instance (LOD1+, ground planes)
        public string[] aiHide = new string[0];  // extra parts hidden on AI cars (interior)
        public string[] paintSlots;      // CarPaint material fragments; null = keep the model's livery
        public float length;             // real length (m) the model is scaled to
        public float importYaw;          // forward-axis fix (deg about Y) applied before detection; front must end up +Z
        public bool noToeFix;            // low-poly / round tyres: skip the steered-wheel axle search (it hits the ±30° limit)
        public string credit;            // title — author (CC BY 4.0)
    }

    const string ArtCars = "Assets/SunscarRun/Art/Vehicles/";
    const string CfgDir = "Assets/SunscarRun/ScriptableObjects/Vehicles/";
    public static readonly Dictionary<string, CarModelProfile> Cars = new Dictionary<string, CarModelProfile>
    {
        ["gt3r"] = new CarModelProfile { id = "GT3R", display = "Porsche 911 GT3 R", glb = ArtCars + "Porsche911GT3R/player_porsche_911_gt3r.glb", configPath = CarConfigPath,
            wheels = new[] { "mat:Porsche_911_GT3.R_2022_Wheels" }, hide = new[] { "LOD1", "CarShadowProjection", "CarTrail", "LigthEffect", "mat:CarLigth_Floor_MAT", "mat:CarRearLigth_Floor_MAT", "mat:AO_SP_Porsche_911_GT2_RS_Clubsport_25" },
            aiHide = new[] { "Driver_LOD0" }, paintSlots = new[] { "BasicLivery_CarPaint" }, length = 4.62f,
            credit = "Porsche 911 GT3 R (Porsche Motorsport) — MattDoesBlender" },
        ["gt3r992"] = new CarModelProfile { id = "GT3R992", display = "Porsche 992 GT3 R (alt, CC BY-NC-SA)", glb = CarModel, configPath = CfgDir + "GT3R992.asset",
            wheels = new[] { "node:WHEEL_" }, hide = new[] { "RIM_BLUR_" }, paintSlots = new[] { "Carpaint" }, length = 4.62f,
            credit = "Porsche 992 GT3 R — MattDoesBlender (CC BY-NC-SA 4.0)" },
        ["m4gt3"] = new CarModelProfile { id = "M4GT3", display = "BMW M4 GT3", glb = ArtCars + "BMWM4GT3/ai_bmw_m4_gt3.glb", configPath = CfgDir + "M4GT3.asset",
            wheels = new[] { "node:LOD_A_TYRE", "node:LOD_A_WHEEL", "node:LOD_A_ROTOR" }, hide = new[] { "LOD_B", "LOD_C", "LOD_D" },
            aiHide = new[] { "LOD_A_INTERIOR", "LOD_A_STEERING" }, paintSlots = null, length = 5.0f,
            credit = "2021 BMW M4 GT3 — MattDoesBlender" },
        ["p930"] = new CarModelProfile { id = "P930", display = "Porsche 911 (930) Turbo", glb = ArtCars + "Porsche930Turbo/ai_porsche_930_turbo.glb", configPath = CfgDir + "P930.asset",
            wheels = new[] { "node:Circle." }, paintSlots = new[] { "Material.001" }, length = 4.29f,
            credit = "Porsche 911 (930) Turbo 1975 — Lexyc16" },
        ["r34"] = new CarModelProfile { id = "R34", display = "Nissan Skyline R34 GT-R", glb = ArtCars + "NissanR34GTR/ai_nissan_r34_gtr.glb", configPath = CfgDir + "R34.asset",
            wheels = new[] { "mat:Material.010", "mat:Material.012" }, paintSlots = new[] { "Material.001" }, length = 4.6f,
            credit = "Nissan Skyline R34 GT-R — Lexyc16" },
        ["e36"] = new CarModelProfile { id = "E36M3", display = "BMW E36 M3", glb = ArtCars + "BMWE36M3/ai_bmw_e36_m3.glb", configPath = CfgDir + "E36M3.asset",
            wheels = new[] { "mat:Tire.001", "mat:SeconadryColor.001", "mat:Textures.001", "mat:MainColor.001" }, hide = new[] { "mat:Scene" },
            paintSlots = new[] { "CarPaint" }, length = 4.43f,
            credit = "BMW E36 M3 — TinoD2" },
        ["one1"] = new CarModelProfile { id = "ONE1", display = "Koenigsegg One:1", glb = ArtCars + "KoenigseggOne1/ai_koenigsegg_one1.glb", configPath = CfgDir + "ONE1.asset",
            wheels = new[] { "node:wheel." }, paintSlots = new[] { "material_17" }, length = 4.5f,
            credit = "Koenigsegg One:1 — OneSteven" },
    };

    // GAME_DESIGN_PLAN §3.2 roster → car (by driver code). The player drives "gt3r".
    static readonly Dictionary<string, string> AiCarByCode = new Dictionary<string, string>
        { ["MOY"] = "m4gt3", ["NDL"] = "p930", ["MUT"] = "r34", ["ASA"] = "e36", ["OKA"] = "one1" };
    public static CarModelProfile CarFor(string driverCode) => Cars[AiCarByCode.TryGetValue(driverCode, out var k) ? k : "gt3r"];
    public static CarModelProfile PlayerCar => Cars["gt3r"];

    // One VehicleConfig per car. Physics is copied from GT3R.asset on every build so every car is identical (fairness;
    // the GDD has no per-class numbers yet); only id, display name and model differ.
    public static VehicleConfig EnsureCarConfig(CarModelProfile p)
    {
        var baseCfg = EnsureVehicleConfig();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p.glb);
        if (!prefab) throw new System.Exception("Car model not imported: " + p.glb);
        if (p.configPath == CarConfigPath)
        {
            if (baseCfg.modelPrefab != prefab || baseCfg.displayName != p.display) { baseCfg.modelPrefab = prefab; baseCfg.displayName = p.display; EditorUtility.SetDirty(baseCfg); }
            return baseCfg;
        }
        var cfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>(p.configPath);
        if (!cfg) { cfg = ScriptableObject.CreateInstance<VehicleConfig>(); AssetDatabase.CreateAsset(cfg, p.configPath); log.AppendLine("created " + p.configPath); }
        EditorUtility.CopySerialized(baseCfg, cfg);
        cfg.name = Path.GetFileNameWithoutExtension(p.configPath);
        cfg.id = p.id; cfg.displayName = p.display; cfg.modelPrefab = prefab;
        EditorUtility.SetDirty(cfg);
        return cfg;
    }

    static bool NodeOrAncestor(Transform t, Transform stop, string sub)
    {
        for (var x = t; x && x != stop; x = x.parent) if (x.name.Contains(sub)) return true;
        return false;
    }

    static bool MatchRule(Renderer r, Transform model, string rule)
    {
        if (rule.StartsWith("mat:")) { string n = rule.Substring(4); return r.sharedMaterials.Any(m => m && m.name == n); }
        if (rule.StartsWith("node:")) return NodeOrAncestor(r.transform, model.parent, rule.Substring(5));
        return NodeOrAncestor(r.transform, model.parent, rule);
    }

    public class CarRig
    {
        public Transform[] pivots = new Transform[4];
        public Vector3[] hubs = new Vector3[4];
        public float[] radii = new float[4];
        public Bounds all;
        public float scale;
        public string report;
    }

    // World-space vertices of a renderer's mesh (cached per call site).
    static Vector3[] WorldVerts(MeshFilter mf)
    {
        var v = mf.sharedMesh.vertices; var m = mf.transform.localToWorldMatrix;
        for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
        return v;
    }

    // Corner index from a point: 0 LF, 1 RF, 2 LR, 3 RR (x < cx → left; z > cz → front).
    static int Corner(Vector3 p, Vector3 c) => (p.z > c.z ? 0 : 2) + (p.x < c.x ? 0 : 1);

    // RW1a (P012): the GT3 R's "GEN_Carbon_Glossy_Basic_NEW" slot (diffuser, undertray, wing parts) ships with its carbon-weave
    // NORMAL map in the base-colour slot (glb image 6, mean RGB 139/78/255), so it rendered lavender. B01's per-instance property
    // block hid it in the Editor but not in the built app. The slot is now swapped at build time for one shared URP Lit asset:
    // near-black glossy carbon with the weave in the normal slot (Art/Vehicles/Shared/carbon_weave_normal.png = that image,
    // re-centred). The same material sits in Resources so CarTrim swaps it at runtime in scenes built before this.
    public const string CarCarbonPath = "Assets/SunscarRun/Resources/CarCarbon.mat";
    const string CarCarbonNormal = "Assets/SunscarRun/Art/Vehicles/Shared/carbon_weave_normal.png";
    public static bool IsBrokenCarbon(Material m)
    {
        if (!m || !m.name.StartsWith("GEN_Carbon")) return false;
        return true;
    }
    public static Material EnsureCarCarbon()
    {
        var imp = AssetImporter.GetAtPath(CarCarbonNormal) as TextureImporter;
        if (!imp) { AssetDatabase.ImportAsset(CarCarbonNormal); imp = AssetImporter.GetAtPath(CarCarbonNormal) as TextureImporter; }
        if (imp && (imp.textureType != TextureImporterType.NormalMap || imp.wrapMode != TextureWrapMode.Repeat || imp.anisoLevel != 8))
        { imp.textureType = TextureImporterType.NormalMap; imp.wrapMode = TextureWrapMode.Repeat; imp.anisoLevel = 8; imp.mipmapEnabled = true; imp.SaveAndReimport(); }
        var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(CarCarbonNormal);
        var m = AssetDatabase.LoadAssetAtPath<Material>(CarCarbonPath);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "CarCarbon" }; AssetDatabase.CreateAsset(m, CarCarbonPath); }
        m.SetColor("_BaseColor", new Color(0.028f, 0.028f, 0.032f, 1f));
        m.SetFloat("_Metallic", 0.15f); m.SetFloat("_Smoothness", 0.86f);
        if (nor) { m.SetTexture("_BumpMap", nor); m.SetFloat("_BumpScale", 0.55f); m.EnableKeyword("_NORMALMAP"); m.SetTextureScale("_BumpMap", Vector2.one); }
        EditorUtility.SetDirty(m);
        return m;
    }
    static int SwapCarbon(Transform model)
    {
        int n = 0; Material carbon = null;
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            var ms = r.sharedMaterials; bool ch = false;
            for (int i = 0; i < ms.Length; i++) if (IsBrokenCarbon(ms[i])) { ms[i] = carbon ? carbon : (carbon = EnsureCarCarbon()); ch = true; n++; }
            if (ch) r.sharedMaterials = ms;
        }
        return n;
    }

    // Instantiates the profile's model under body (root at the origin, identity), hides parts, orients front to +Z,
    // scales to the real length, puts it on y = 0, and bakes the wheel parts into 4 hub pivots (children of root).
    static CarRig BuildVisual(CarModelProfile p, Transform root, Transform body, bool isPlayer)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p.glb);
        if (!prefab) throw new System.Exception("Car model not imported: " + p.glb);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.transform.SetParent(body, false);
        PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        var mt = model.transform;
        var hideRules = isPlayer ? p.hide : p.hide.Concat(p.aiHide).ToArray();
        foreach (var t in mt.GetComponentsInChildren<Transform>(true))
            foreach (var h in hideRules)
            {
                if (h.StartsWith("mat:")) { var r = t.GetComponent<Renderer>(); if (r && r.sharedMaterials.Any(m => m && m.name == h.Substring(4))) t.gameObject.SetActive(false); }
                else if (t != mt && t.name.Contains(h)) t.gameObject.SetActive(false);
            }
        SwapCarbon(mt);   // RW1a (P012)
        mt.rotation = Quaternion.Euler(0, p.importYaw, 0) * mt.rotation;

        Bounds B(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>(false);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }
        List<MeshFilter> Parts(int rule) => mt.GetComponentsInChildren<MeshRenderer>(false)
            .Where(r => r.GetComponent<MeshFilter>() && r.GetComponent<MeshFilter>().sharedMesh)
            .Where(r => rule < 0 ? p.wheels.Any(w => MatchRule(r, mt, w)) : MatchRule(r, mt, p.wheels[rule]))
            .Select(r => r.GetComponent<MeshFilter>()).ToList();
        // Per-corner bounds of the tyre rule's vertices
        Bounds[] CornerBounds(out Vector3 centre)
        {
            var verts = Parts(0).SelectMany(WorldVerts).ToList();
            if (verts.Count == 0) throw new System.Exception($"{p.id}: no wheel parts match {p.wheels[0]}");
            var cb = new Bounds(verts[0], Vector3.zero); foreach (var v in verts) cb.Encapsulate(v);
            centre = cb.center;
            var bs = new Bounds[4]; var has = new bool[4];
            foreach (var v in verts) { int k = Corner(v, centre); if (!has[k]) { bs[k] = new Bounds(v, Vector3.zero); has[k] = true; } else bs[k].Encapsulate(v); }
            for (int k = 0; k < 4; k++) if (!has[k]) throw new System.Exception($"{p.id}: no tyre vertices in corner {k}");
            return bs;
        }

        // Orient: front axle mid → +Z
        var cb0 = CornerBounds(out _);
        Vector3 axis = (cb0[0].center + cb0[1].center) - (cb0[2].center + cb0[3].center); axis.y = 0;
        mt.rotation = Quaternion.FromToRotation(axis.normalized, Vector3.forward) * mt.rotation;
        var all = B(mt);
        float scale = p.length / all.size.z;
        mt.localScale *= scale;
        all = B(mt);
        mt.position += new Vector3(-all.center.x, -all.min.y, -all.center.z);
        all = B(mt);

        var rig = new CarRig { all = all, scale = scale };
        var cbs = CornerBounds(out var wc);
        string[] ids = { "LF", "RF", "LR", "RR" };
        var toLocal = new Matrix4x4[4];
        var rep = new StringBuilder();
        for (int k = 0; k < 4; k++)
        {
            rig.hubs[k] = cbs[k].center; rig.radii[k] = cbs[k].extents.y;
            var pivot = new GameObject("Wheel Pivot " + ids[k]).transform;
            pivot.SetParent(root, false);
            pivot.position = rig.hubs[k]; pivot.rotation = root.rotation;
            rig.pivots[k] = pivot;
            // A wheel modelled steered/toed (One:1 fronts): the axle is the thinnest direction of the tyre's vertices.
            var tv = Parts(0).SelectMany(WorldVerts).Where(v => Corner(v, wc) == k).ToList();
            float best = 0f, bestVar = float.MaxValue;
            for (float a = -30f; a <= 30.01f; a += 0.5f)
            {
                var d = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad));
                double s = 0, s2 = 0; foreach (var v in tv) { double x = Vector3.Dot(v - rig.hubs[k], d); s += x; s2 += x * x; }
                double var = s2 / tv.Count - (s / tv.Count) * (s / tv.Count);
                if (var < bestVar) { bestVar = (float)var; best = a; }
            }
            // d(a) = (cos a, 0, sin a) is the axle; rotating the geometry by +a about Y maps it back onto X
            if (p.noToeFix) best = 0f;
            var fix = Mathf.Abs(best) >= 3f ? Quaternion.Euler(0f, best, 0f) : Quaternion.identity;
            toLocal[k] = Matrix4x4.Rotate(fix) * pivot.worldToLocalMatrix;
            rep.Append($"{ids[k]} r={rig.radii[k]:F3}{(Mathf.Abs(best) >= 3f ? $" toe-fix {best:F1}°" : "")}; ");
        }

        // Bake every wheel-part triangle near a hub into that corner's pivot; the rest stays on the body.
        int baked = 0, partIdx = 0;
        foreach (var mf in Parts(-1))
        {
            var mesh = mf.sharedMesh; var r = mf.GetComponent<MeshRenderer>();
            var wv = WorldVerts(mf);
            var keep = new List<int>[mesh.subMeshCount];
            var corner = new List<int>[4, mesh.subMeshCount];
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                keep[s] = new List<int>();
                for (int k = 0; k < 4; k++) corner[k, s] = new List<int>();
                var tri = mesh.GetTriangles(s);
                for (int i = 0; i < tri.Length; i += 3)
                {
                    var c = (wv[tri[i]] + wv[tri[i + 1]] + wv[tri[i + 2]]) / 3f;
                    int k = Corner(c, wc);
                    var dh = c - rig.hubs[k];
                    bool near = new Vector2(dh.y, dh.z).magnitude < rig.radii[k] * 1.15f && Mathf.Abs(dh.x) < rig.radii[k] * 1.2f;
                    var dst = near ? corner[k, s] : keep[s];
                    dst.Add(tri[i]); dst.Add(tri[i + 1]); dst.Add(tri[i + 2]);
                }
            }
            for (int k = 0; k < 4; k++)
            {
                var subs = Enumerable.Range(0, mesh.subMeshCount).Select(s => corner[k, s]).ToArray();
                if (subs.All(l => l.Count == 0)) continue;
                var go = new GameObject($"{ids[k]} {r.name}");
                go.transform.SetParent(rig.pivots[k], false);
                var m = BakeMesh(mesh, mf.transform.localToWorldMatrix, subs, toLocal[k], $"{p.id}_{ids[k]}_{partIdx}");
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var nr = go.AddComponent<MeshRenderer>();
                nr.sharedMaterials = Enumerable.Range(0, mesh.subMeshCount).Where(s => subs[s].Count > 0).Select(s => r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)]).ToArray();
                nr.shadowCastingMode = r.shadowCastingMode;
                baked++;
            }
            if (keep.All(l => l.Count == 0)) { Object.DestroyImmediate(r); Object.DestroyImmediate(mf); }
            else
            {
                var remain = BakeMesh(mesh, mf.transform.localToWorldMatrix, keep, mf.transform.worldToLocalMatrix, $"{p.id}_body_{partIdx}");
                var mats = r.sharedMaterials;
                r.sharedMaterials = Enumerable.Range(0, mesh.subMeshCount).Where(s => keep[s].Count > 0).Select(s => mats[Mathf.Min(s, mats.Length - 1)]).ToArray();
                mf.sharedMesh = remain;
            }
            partIdx++;
        }
        rig.report = $"{p.id}: scale {scale:F4}, bounds {all.size.x:F2} x {all.size.y:F2} x {all.size.z:F2} m, {baked} wheel parts baked; {rep}";
        log.AppendLine("car " + rig.report);
        return rig;
    }

    // Copies the listed triangles of src into a mesh asset in the space toLocal·srcL2W (positions, normals, tangents;
    // winding flipped under a mirroring matrix). The asset keeps its GUID across rebuilds, so earlier scenes stay valid.
    static Mesh BakeMesh(Mesh src, Matrix4x4 srcL2W, List<int>[] subs, Matrix4x4 toLocal, string name)
    {
        string dir = "Assets/Generated/Cars";
        Directory.CreateDirectory(dir);
        string path = $"{dir}/{name}.asset";
        var used = subs.SelectMany(l => l).Distinct().OrderBy(i => i).ToArray();
        var map = new Dictionary<int, int>(used.Length);
        for (int i = 0; i < used.Length; i++) map[used[i]] = i;
        var M = toLocal * srcL2W;
        var N = M.inverse.transpose;
        bool flip = M.determinant < 0f;
        var v0 = src.vertices; var nrm = src.normals; var tan = src.tangents; var uv = src.uv; var uv2 = src.uv2; var col = src.colors;
        int n = v0.Length;
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool create = !m;
        if (create) m = new Mesh();
        m.Clear();
        m.name = name;
        m.indexFormat = used.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        m.vertices = used.Select(i => M.MultiplyPoint3x4(v0[i])).ToArray();
        if (nrm != null && nrm.Length == n) m.normals = used.Select(i => N.MultiplyVector(nrm[i]).normalized).ToArray();
        if (tan != null && tan.Length == n) m.tangents = used.Select(i => { var t = M.MultiplyVector(tan[i]).normalized; return new Vector4(t.x, t.y, t.z, flip ? -tan[i].w : tan[i].w); }).ToArray();
        if (uv != null && uv.Length == n) m.uv = used.Select(i => uv[i]).ToArray();
        if (uv2 != null && uv2.Length == n) m.uv2 = used.Select(i => uv2[i]).ToArray();
        if (col != null && col.Length == n) m.colors = used.Select(i => col[i]).ToArray();
        var nonEmpty = subs.Where(l => l.Count > 0).ToArray();
        m.subMeshCount = nonEmpty.Length;
        for (int s = 0; s < nonEmpty.Length; s++)
        {
            var t = nonEmpty[s].Select(i => map[i]).ToArray();
            if (flip) for (int i = 0; i < t.Length; i += 3) { int a = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = a; }
            m.SetTriangles(t, s);
        }
        m.RecalculateBounds();
        if (create) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
        return m;
    }

    // isPlayer: the player's car (camera, audio and HUD hook onto it elsewhere).
    // paint: body colour for the profile's paint slots (null, or a profile without paint slots, keeps the model's livery).
    // prof: the car model (CarModelProfile); null = the player's 911 GT3 R.
    static CarController BuildCar(Vector3 pos, Vector3 fwd, bool isPlayer, Color? paint, string name, CarModelProfile prof = null)
    {
        prof ??= PlayerCar;
        var cfg = EnsureCarConfig(prof);

        var root = new GameObject(name);
        var body = new GameObject("Body").transform;
        body.SetParent(root.transform, false);
        var rig = BuildVisual(prof, root.transform, body, isPlayer);
        var model = body.GetChild(0).gameObject;
        var all = rig.all;
        string[] ids = { "LF", "RF", "LR", "RR" };
        var pivots = rig.pivots;
        var hubs = rig.hubs;
        float radius = rig.radii.Average();

        // T09: AI cars get the "lite" model (the cockpit view is player-only): no interior, no tiny parts,
        // shadows only from parts >= 0.5 m. The player keeps the full model.
        if (!isPlayer) { LiteStrip(model.transform, name); foreach (var pv in pivots) LiteStrip(pv, name, false); }

        // Physics
        var rb = root.AddComponent<Rigidbody>();
        rb.mass = cfg.mass; rb.linearDamping = 0f; rb.angularDamping = cfg.angularDamping;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var col = root.AddComponent<BoxCollider>();
        float clearance = radius * 0.9f;
        col.center = new Vector3(0, (clearance + all.max.y) / 2f, 0);
        col.size = new Vector3(all.size.x * 0.95f, all.max.y - clearance, all.size.z * 0.97f);
        col.sharedMaterial = CarBodyPhysics();

        var car = root.AddComponent<CarController>();
        car.wheelRadius = radius;
        car.bodyVisual = body;
        car.wheelVisuals = pivots;
        car.config = cfg;

        // Built-in WheelColliders on their own objects (siblings of the visual pivots). All suspension, tyre and
        // mass numbers come from the VehicleConfig; ApplyConfig() writes them onto the colliders below.
        // Per-axle sprung load from the CoM's position between the axles (CoM z +0.1 loads the front more).
        var com = cfg.centerOfMass;
        float zf = (hubs[0].z + hubs[1].z) * 0.5f, zr = (hubs[2].z + hubs[3].z) * 0.5f;
        float frontFrac = Mathf.Clamp01((com.z - zr) / (zf - zr));
        // Place each collider so the wheel settles exactly at the model's hub at rest (shared helper; measured in
        // T01: PhysX preloads the spring, so the rest drop is travel*(1-target) with no F/k term).
        float restDrop = cfg.ColliderAboveHub();
        var wcRoot = new GameObject("Wheel Colliders").transform;
        wcRoot.SetParent(root.transform, false);
        var wcs = new WheelCollider[4];
        for (int i = 0; i < 4; i++)
        {
            var go = new GameObject("WheelCollider " + ids[i]);
            go.transform.SetParent(wcRoot, false);
            go.transform.position = hubs[i] + Vector3.up * restDrop;
            var wc = go.AddComponent<WheelCollider>();
            wc.radius = rig.radii[i];
            wcs[i] = wc;
        }
        car.wheels = wcs;
        car.ApplyConfig();
        // Root is still at the origin with identity rotation here, so world hub positions are root-local.
        car.hubRestLocal = (Vector3[])hubs.Clone();
        if (isPlayer) log.AppendLine($"config {cfg.id} mass {cfg.mass} kg, wheel radius {radius:F3} m, front load {frontFrac:P0}, rest drop {restDrop:F3} m (unpreloaded sag would be F {cfg.UnpreloadedSag(true, frontFrac):F3} / R {cfg.UnpreloadedSag(false, frontFrac):F3}), hub y {hubs[0].y:F3}, WheelColliders placed");

        // Dust from the rear
        var dustGo = new GameObject("Dust");
        dustGo.transform.SetParent(root.transform, false);
        dustGo.transform.localPosition = new Vector3(0, 0.2f, -all.size.z / 2f);
        var ps = dustGo.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 1.6f; main.startSpeed = 1.2f; main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 3f);
        main.startColor = Palette.WithAlpha(Color.Lerp(Palette.Road, Palette.Savanna, 0.5f), 0.35f);
        main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 400; main.gravityModifier = -0.02f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(all.size.x, 0.2f, 0.5f);
        var em = ps.emission; em.rateOverTime = 0f;
        var col2 = ps.colorOverLifetime; col2.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                     new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
        col2.color = grad;
        var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.6f));
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = DustMaterial();
        car.dust = ps;

        // T13/T14 juice: tyre smoke + skid marks, sparks/impacts, SUNSCAR BOOST (flames at the tailpipes)
        root.AddComponent<TyreFX>().smokeMaterial = DustMaterial();
        var nitro = root.AddComponent<NitroSystem>();
        nitro.flameMaterial = FxMaterial("NitroFlame", 2.5f);
        float tailZ = -all.size.z / 2f + 0.06f;
        nitro.tailpipes = new[] { new Vector3(-0.32f, 0.42f, tailZ), new Vector3(0.32f, 0.42f, tailZ) };
        nitro.playAudio = isPlayer;
        var impact = root.AddComponent<ImpactFX>();
        impact.sparkMaterial = FxMaterial("Sparks", 3f);
        impact.playAudio = isPlayer;
        if (isPlayer) impact.impulse = root.AddComponent<CinemachineImpulseSource>();

        if (paint.HasValue && prof.paintSlots != null) { var cp = root.AddComponent<CarPaint>(); cp.slots = prof.paintSlots; cp.color = paint.Value; cp.solid = isPlayer; }
        if (isPlayer) AddPlayerSkins(root, body, rig, model, col, restDrop, prof);

        root.transform.SetPositionAndRotation(pos + Vector3.up * 0.1f, Quaternion.LookRotation(fwd));
        return car;
    }

    // Garage roster (Phase23Assets.GarageRoster): every other roster car is built as an inactive visual on the player car
    // (full model, like the player's own), with its hubs/radii/body box; CarSkins picks GameSession.CarId's at Awake.
    // Same VehicleConfig for all (fairness). The car-root must still be at the origin (BuildVisual works in world space).
    static string CarKey(CarModelProfile p) { foreach (var kv in Cars) if (kv.Value == p) return kv.Key; return p.id.ToLowerInvariant(); }
    static void AddPlayerSkins(GameObject root, Transform body, CarRig rig, GameObject model, BoxCollider col, float restDrop, CarModelProfile prof)
    {
        var skins = new List<CarSkins.Skin> { new CarSkins.Skin { id = CarKey(prof), model = model, pivots = (Transform[])rig.pivots.Clone(),
            hubs = (Vector3[])rig.hubs.Clone(), radii = (float[])rig.radii.Clone(), paintSlots = prof.paintSlots, boxCenter = col.center, boxSize = col.size } };
        var rep = new StringBuilder();
        foreach (var id in Phase23Assets.GarageRoster)
        {
            if (!Cars.TryGetValue(id, out var p) || p == prof || !AssetDatabase.LoadAssetAtPath<GameObject>(p.glb)) continue;
            var pp = new CarModelProfile { id = p.id + "_P", display = p.display, glb = p.glb, configPath = p.configPath, wheels = p.wheels, hide = p.hide,
                aiHide = p.aiHide, paintSlots = p.paintSlots, length = p.length, importYaw = p.importYaw, noToeFix = p.noToeFix, credit = p.credit };
            var r2 = BuildVisual(pp, root.transform, body, true);
            var m2 = body.GetChild(body.childCount - 1).gameObject;
            m2.name = "Skin " + id;
            float rad = r2.radii.Average(), clearance = rad * 0.9f;
            skins.Add(new CarSkins.Skin { id = id, model = m2, pivots = r2.pivots, hubs = r2.hubs, radii = r2.radii, paintSlots = p.paintSlots,
                boxCenter = new Vector3(0, (clearance + r2.all.max.y) / 2f, 0), boxSize = new Vector3(r2.all.size.x * 0.95f, r2.all.max.y - clearance, r2.all.size.z * 0.97f) });
            foreach (var pv in r2.pivots) { pv.name += " (" + id + ")"; pv.gameObject.SetActive(false); }
            m2.SetActive(false);
            rep.Append($"{id} r {rad:F3}; ");
        }
        var cs = root.AddComponent<CarSkins>(); cs.skins = skins.ToArray(); cs.restDrop = restDrop;
        log.AppendLine($"player garage skins: {skins.Count} ({rep})");
    }

    // Interior / cockpit nodes (by node or material name prefix, case-insensitive) are never seen on AI cars.
    static readonly string[] InteriorPrefixes = { "INT_", "SEAT", "BELT", "SPARCO", "STEER", "DISPLAY", "LED_", "COCKPIT", "CINTURE" };
    const float LiteMinDiagonal = 0.12f, LiteShadowDiagonal = 1.0f;   // card floor is 0.5 m; 1.0 m keeps body/doors/tyres casting
    static bool liteLogged;

    static bool IsInterior(string n)
    {
        foreach (var p in InteriorPrefixes) if (n.StartsWith(p, System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    static void LiteStrip(Transform model, string carName, bool logIt = true)
    {
        int dropInt = 0, dropTiny = 0, shadowOff = 0, kept = 0; long trisBefore = 0, trisAfter = 0;
        foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = r.GetComponent<MeshFilter>();
            long t = 0;
            if (mf && mf.sharedMesh) for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) t += mf.sharedMesh.GetIndexCount(i) / 3;
            trisBefore += t;
            bool interior = false;
            for (var p = r.transform; p && p != model; p = p.parent) if (IsInterior(p.name)) { interior = true; break; }
            if (!interior) foreach (var m in r.sharedMaterials) if (m && IsInterior(m.name)) { interior = true; break; }
            float diag = r.bounds.size.magnitude;
            if (interior || diag < LiteMinDiagonal)
            {
                if (interior) dropInt++; else dropTiny++;
                var go = r.gameObject;
                Object.DestroyImmediate(r);
                if (mf) Object.DestroyImmediate(mf);
                if (go.transform.childCount == 0 && go.GetComponents<Component>().Length == 1) Object.DestroyImmediate(go);
                continue;
            }
            if (diag < LiteShadowDiagonal) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; shadowOff++; }
            kept++; trisAfter += t;
        }
        if (logIt && !liteLogged)
        {
            liteLogged = true;
            log.AppendLine($"AI-lite ({carName}): dropped {dropInt} interior + {dropTiny} tiny renderers, kept {kept} ({shadowOff} without shadows), tris {trisBefore} -> {trisAfter}");
        }
    }

    static readonly Dictionary<string, Material> fxMats = new Dictionary<string, Material>();

    // Additive URP particle material with an HDR tint (x hdr) so sparks / flames clear the bloom threshold.
    static Material FxMaterial(string name, float hdr)
    {
        if (fxMats.TryGetValue(name, out var cached) && cached) return cached;
        var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var m = new Material(sh) { name = name };
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetColor("_BaseColor", new Color(hdr, hdr, hdr, 1f));
        m.SetTexture("_BaseMap", DustMaterial().GetTexture("_BaseMap"));
        return fxMats[name] = Save(m, name);
    }

    // Skid marks: vertex-coloured, alpha-blended, no texture (SkidmarkManager writes colour + alpha per quad).
    static Material SkidMaterial()
    {
        if (fxMats.TryGetValue("Skidmarks", out var cached) && cached) return cached;
        var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Skidmarks" };
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent - 50;
        m.SetColor("_BaseColor", Color.white);
        return fxMats["Skidmarks"] = Save(m, "Skidmarks");
    }

    static Material dustMat;   // one shared asset: re-saving it per car deleted the previous cars' material (magenta dust)

    static Material DustMaterial()
    {
        if (dustMat) return dustMat;
        var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (!sh) throw new System.Exception("URP particle shader missing");
        var m = new Material(sh) { name = "Dust" };
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetTexture("_BaseMap", Tex("DustTex", 32, 32, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 16f;
            return new Color(1, 1, 1, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d));
        }));
        return dustMat = Save(m, "Dust");
    }

    // ================= lighting =================
    static void Lighting()
    {
        var sunGo = new GameObject("Sun (late afternoon)");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional; sun.color = Palette.SunLight; sun.intensity = 1.3f;
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.85f;
        sunGo.transform.rotation = Quaternion.Euler(32f, -55f, 0f);

        var sky = new Material(Shader.Find("Skybox/Procedural")) { name = "SavannaSky" };
        sky.SetColor("_SkyTint", Color.Lerp(Palette.SkyTop, Palette.SkyHaze, 0.35f));
        sky.SetColor("_GroundColor", Palette.Savanna);
        sky.SetFloat("_AtmosphereThickness", 1.35f);
        sky.SetFloat("_Exposure", 1.15f);
        sky.SetFloat("_SunSize", 0.05f);
        RenderSettings.skybox = Save(sky, "SavannaSky");
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Palette.SkyTop;
        RenderSettings.ambientEquatorColor = Palette.Savanna * 0.6f;
        RenderSettings.ambientGroundColor = Palette.Shadow;
        RenderSettings.fog = true;
        // Exponential, not Linear: linear fog washed the whole frame white on this URP version.
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Palette.SkyHaze;
        RenderSettings.fogDensity = 0.0016f;
    }

    static VolumeProfile PostProfile()
    {
        string path = gen + "/SavannaPost.asset";
        AssetDatabase.DeleteAsset(path);
        var prof = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(prof, path);
        var tm = prof.Add<Tonemapping>(true); tm.mode.value = TonemappingMode.ACES;
        var bloom = prof.Add<Bloom>(true); bloom.intensity.value = 0.35f; bloom.threshold.value = 1.1f; bloom.scatter.value = 0.6f;
        var vig = prof.Add<Vignette>(true); vig.intensity.value = 0.22f; vig.color.value = Palette.Shadow;
        var ca = prof.Add<ColorAdjustments>(true); ca.saturation.value = 10f; ca.contrast.value = 8f; ca.postExposure.value = 0.1f;
        ca.colorFilter.overrideState = false; ca.hueShift.overrideState = false;
        var wb = prof.Add<WhiteBalance>(true); wb.temperature.value = 12f; wb.tint.value = 0f;
        foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
        EditorUtility.SetDirty(prof);
        return prof;
    }

    // ================= T11: main menu backdrop =================
    const string MenuScenePath = "Assets/SunscarRun/Scenes/MainMenu.unity";

    // MainMenu.unity: the Porsche on a turntable plinth under a warm key light, a camera that frames it to the right of the
    // menu column, and the MainMenu component (UI is built at runtime). Puts MainMenu at build index 0.
    public static string MainMenu()
    {
        BeginTrack(Gen + "/Menu");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        MenuGarage();   // D2: NFS-style warehouse garage hall replaces the floor / plinth / backdrop wall
        var turntable = new GameObject("Turntable").transform;
        turntable.position = new Vector3(0, 0.065f, 0);   // on the GaragePlatform pad (MainMenu builds it at runtime)

        // the car: visual only (no physics), oriented + scaled like BuildCar
        // Built at the origin (BuildVisual works in world space), then parented onto the turntable top.
        EnsureCarConfig(PlayerCar);
        var menuCars = new List<GameObject>(); var menuPaints = new List<CarPaint>(); var menuIds = new List<string>(); var menuNames = new List<string>();
        CarPaint paint = null;
        foreach (var id in Phase23Assets.GarageRoster)
        {
            if (!Cars.TryGetValue(id, out var mp) || !AssetDatabase.LoadAssetAtPath<GameObject>(mp.glb)) continue;
            var mpp = mp == PlayerCar ? mp : new CarModelProfile { id = mp.id + "_M", display = mp.display, glb = mp.glb, configPath = mp.configPath, wheels = mp.wheels,
                hide = mp.hide, aiHide = mp.aiHide, paintSlots = mp.paintSlots, length = mp.length, importYaw = mp.importYaw, noToeFix = mp.noToeFix, credit = mp.credit };
            var carRoot = new GameObject($"Menu Car ({mp.display})");
            var carBody = new GameObject("Body").transform; carBody.SetParent(carRoot.transform, false);
            BuildVisual(mpp, carRoot.transform, carBody, true);
            carRoot.transform.SetParent(turntable, false);
            carRoot.transform.localPosition = Vector3.zero;
            carRoot.transform.localRotation = Quaternion.Euler(0, 35f, 0);
            var cp = carRoot.AddComponent<CarPaint>(); cp.slots = mp.paintSlots ?? new string[0]; cp.color = Palette.CarPrimary; cp.solid = true;
            if (mp == PlayerCar) paint = cp; else carRoot.SetActive(false);
            menuCars.Add(carRoot); menuPaints.Add(cp); menuIds.Add(id); menuNames.Add(mp.display);
        }
        log.AppendLine("garage roster: " + string.Join(", ", menuIds));

        // lights (D2, plan §5.2): cool overhead key spots + cold rim spots behind the car + a warm practical, dim trilight
        var keyGo = new GameObject("Key Light (sun, soft)");
        var key = keyGo.AddComponent<Light>(); key.type = LightType.Directional; key.color = Palette.Mbare.SunLight; key.intensity = 0.35f;
        key.shadows = LightShadows.None;
        keyGo.transform.rotation = Quaternion.Euler(50f, -130f, 0f);
        Light Spot(string n, Vector3 pos, Vector3 at, Color c, float intensity, float angle, float range, bool shadows)
        {
            var go = new GameObject(n); var l = go.AddComponent<Light>();
            l.type = LightType.Spot; l.color = c; l.intensity = intensity; l.spotAngle = angle; l.innerSpotAngle = angle * 0.55f; l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            go.transform.position = pos; go.transform.LookAt(at);
            return l;
        }
        var tube = Palette.Hex("#EAF2FF");
        Spot("Key Spot A", new Vector3(0f, 4.6f, -1.2f), new Vector3(0f, 0f, 0.2f), tube, 55f, 70f, 9f, true);
        Spot("Key Spot B", new Vector3(-2.6f, 4.6f, 1.6f), new Vector3(0f, 0.4f, 0f), tube, 30f, 65f, 9f, false);
        Spot("Key Spot C", new Vector3(2.6f, 4.6f, 1.6f), new Vector3(0f, 0.4f, 0f), tube, 30f, 65f, 9f, false);
        var rimCol = Palette.Hex("#CFE1EA");
        Spot("Rim Spot L", new Vector3(-3.2f, 2.6f, 5.2f), new Vector3(0f, 0.7f, 0f), rimCol, 45f, 40f, 12f, false);
        Spot("Rim Spot R", new Vector3(3.4f, 2.6f, 5.0f), new Vector3(0f, 0.7f, 0f), rimCol, 45f, 40f, 12f, false);
        var warm = new GameObject("Warm Practical").AddComponent<Light>();
        warm.type = LightType.Point; warm.color = Palette.Accent; warm.intensity = 6f; warm.range = 9f; warm.shadows = LightShadows.None;
        warm.transform.position = new Vector3(-6.2f, 2.4f, 6.5f);
        var neonLight = new GameObject("Neon Fill").AddComponent<Light>();
        neonLight.type = LightType.Point; neonLight.color = Palette.Mbare.Jacaranda; neonLight.intensity = 8f; neonLight.range = 12f; neonLight.shadows = LightShadows.None;
        neonLight.transform.position = new Vector3(0f, 3.2f, 16.5f);
        var probe = new GameObject("Reflection Probe").AddComponent<ReflectionProbe>();
        probe.transform.position = new Vector3(0f, 1.5f, 0f);
        probe.mode = ReflectionProbeMode.Realtime; probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        probe.size = new Vector3(16f, 6f, 30f); probe.boxProjection = true; probe.resolution = 128;
        RenderSettings.skybox = null;
        RenderSettings.sun = key;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Palette.Hex("#3A4250");
        RenderSettings.ambientEquatorColor = Palette.Hex("#2A2F38");
        RenderSettings.ambientGroundColor = Palette.Hex("#15171C");
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Palette.Hex("#0E1116"); RenderSettings.fogDensity = 0.012f;

        // camera: the car sits right of the menu column (MainMenu slides it to centre on the title screen)
        var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Palette.Hex("#0E1116");
        cam.fieldOfView = 38f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
        camGo.AddComponent<AudioListener>();
        var camData = cam.GetUniversalAdditionalCameraData();
        camData.renderPostProcessing = true; camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; camData.antialiasingQuality = AntialiasingQuality.Low;   // D9: MSAA 2x + SMAA Low
        var look = new Vector3(0, 0.75f, 0);
        camGo.transform.position = new Vector3(-3.9f, 1.65f, -6.6f);   // inside the hall (x -8..8), front three-quarter
        camGo.transform.LookAt(look);
        camGo.transform.position -= camGo.transform.right * 1.9f;   // shift so the car lands right of centre
        var volume = new GameObject("Global Volume").AddComponent<Volume>();
        volume.isGlobal = true; volume.sharedProfile = PostProfile();
        {   // garage grade (plan §5.2): bloom catches the platform outline + neon, a touch more vignette
            var prof = volume.sharedProfile;
            if (prof.TryGet<Bloom>(out var bl)) { bl.intensity.value = 0.6f; bl.threshold.value = 1.0f; }
            if (prof.TryGet<Vignette>(out var vg)) { vg.intensity.value = 0.28f; vg.color.value = Palette.Hex("#07080B"); }
            if (prof.TryGet<WhiteBalance>(out var wbal)) wbal.temperature.value = -4f;
            var grain = prof.Add<FilmGrain>(true); grain.intensity.value = 0.15f; AssetDatabase.AddObjectToAsset(grain, prof);
            EditorUtility.SetDirty(prof);
        }

        // event system (Input System only) + menu
        new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
        var menuGo = new GameObject("Main Menu");
        var menu = menuGo.AddComponent<global::MainMenu>();
        menu.turntable = turntable; menu.carPaint = paint; menu.cameraRig = camGo.transform;
        menu.carModels = menuCars.ToArray(); menu.carPaints = menuPaints.ToArray(); menu.carIds = menuIds.ToArray(); menu.carNames = menuNames.ToArray();
        menu.tracks = new[] { AssetDatabase.LoadAssetAtPath<TrackConfig>(MbConfigPath), AssetDatabase.LoadAssetAtPath<TrackConfig>(TrackConfigPath), AssetDatabase.LoadAssetAtPath<TrackConfig>(VfConfigPath), AssetDatabase.LoadAssetAtPath<TrackConfig>(CtConfigPath) };

        EditorSceneManager.SaveScene(scene, MenuScenePath);
        EnsureBuildScenes(MenuScenePath);
        // MainMenu first, then Savanna, then Mbare
        var order = new[] { MenuScenePath, ScenePath, MbScenePath, VfScenePath, CtScenePath };
        var list = EditorBuildSettings.scenes.Where(x => File.Exists(x.path)).OrderBy(x => { int k = System.Array.IndexOf(order, x.path); return k < 0 ? 99 : k; }).ToArray();
        EditorBuildSettings.scenes = list;
        AssetDatabase.SaveAssets();
        log.AppendLine("build scenes (ordered): " + string.Join(", ", list.Select(x => x.path)));
        log.AppendLine("saved " + MenuScenePath);
        return log.ToString();
    }

    // D2 garage hall (plan §5.1): "Warehouse FBX Model Free" by Nicholas01 (CC BY 4.0) + roughdominator props (CC BY 4.0),
    // placed so the car pad sits 18 m from the far (+z) end; the Sunscar wall graphic + jacaranda neon are primitives.
    const string GarageArt = "Assets/SunscarRun/Art/Environment/Garage/";
    static void MenuGarage()
    {
        var root = new GameObject("Garage").transform;
        GameObject Place(string glb, Vector3 pos, float yaw, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GarageArt + glb + ".glb");
            if (!prefab) { log.AppendLine("garage: missing " + glb); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent, true);
            var holder = new GameObject(glb).transform; holder.SetParent(parent, false);
            holder.position = pos; holder.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.SetParent(holder, false);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.gameObject.isStatic = true; }
            return go;
        }
        Place("garage_warehouse_hall", new Vector3(8f, 0f, 18f), 0f, root);
        Place("garage_prop_carlift", new Vector3(-4.6f, 0f, 8.5f), 90f, root);
        Place("garage_prop_tire_rack", new Vector3(7.4f, 0f, 3.5f), 0f, root);
        Place("garage_prop_tire_rack", new Vector3(7.4f, 0f, 6.3f), 0f, root);
        Place("garage_prop_toolbox", new Vector3(6.6f, 0f, 9.6f), -90f, root);
        // jacaranda neon strip along the back wall (emissive x4 HDR) + amber under-strip
        var neon = Mat("GarageNeon", Palette.Mbare.Jacaranda, null, Vector2.one, 0.2f, true);
        neon.SetColor("_EmissionColor", Palette.Mbare.Jacaranda * 4f);
        var amberNeon = Mat("GarageAmber", Palette.Accent, null, Vector2.one, 0.2f, true);
        amberNeon.SetColor("_EmissionColor", Palette.Accent * 2.5f);
        GameObject Bar(string n, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = n;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root, false); go.transform.localPosition = pos; go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            go.isStatic = true;
            return go;
        }
        Bar("Neon Back", new Vector3(0f, 3.4f, 17.85f), new Vector3(12f, 0.08f, 0.08f), neon);
        Bar("Neon Back Low", new Vector3(0f, 0.35f, 17.85f), new Vector3(12f, 0.05f, 0.05f), amberNeon);
        Bar("Neon Left", new Vector3(-7.9f, 3.0f, 6f), new Vector3(0.06f, 0.06f, 10f), neon);
        // Sunscar wall graphic: flag-colour slash + logo type on the back wall (the NFS graffiti wall equivalent)
        Color[] flag = { Palette.ZimGreen, Palette.ZimYellow, Palette.ZimRed, Palette.ZimBlack };
        for (int i = 0; i < 4; i++)
        {
            var m = Mat("GarageFlag" + i, flag[i], null, Vector2.one, 0.3f);
            var slash = Bar("Flag Slash " + i, new Vector3(-1.2f + i * 0.55f, 1.9f, 17.9f), new Vector3(0.42f, 3.0f, 0.02f), m);
            slash.transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
        }
        var signGo = new GameObject("Sunscar Wall Logo");
        signGo.transform.SetParent(root, false);
        signGo.transform.localPosition = new Vector3(0.2f, 2.0f, 17.8f);
        signGo.transform.localRotation = Quaternion.identity;
        var sign = signGo.AddComponent<TMPro.TextMeshPro>();
        sign.text = "<i>SUNSCAR RUN</i>"; sign.fontSize = 14f; sign.alignment = TMPro.TextAlignmentOptions.Center;
        var font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/SunscarRun/Resources/UI/Fonts/BarlowCondensed-ExtraBoldItalic SDF.asset");
        if (font) sign.font = font;
        sign.color = Palette.White; sign.rectTransform.sizeDelta = new Vector2(12f, 3f);
        // flip to face the camera (TMP faces -z by default; the wall faces -z towards the car) — keep identity
        log.AppendLine("garage hall placed");
    }

    public static string OpenScene(string path)
    {
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        return "opened " + path;
    }

    // ================= assets =================
    static Material Mat(string name, Color color, Texture2D tex, Vector2 tiling, float smooth, bool emissive = false)
    {
        var baseMat = GraphicsSettings.currentRenderPipeline.defaultMaterial;
        var m = new Material(baseMat) { name = name };
        m.SetColor("_BaseColor", color);
        if (tex) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", tiling); }
        m.SetFloat("_Smoothness", smooth);
        if (emissive) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Palette.Accent); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
        return Save(m, name);
    }

    static Material Save(Material m, string name)
    {
        string path = $"{gen}/Materials/{name}.mat";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Mesh SaveMesh(Mesh mesh, string name)
    {
        string path = $"{gen}/Meshes/{name}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static Texture2D Tex(string name, int w, int h, System.Func<int, int, Color> f, bool point = false)
    {
        // D10 (ROADS_PLAN G1): "point" textures (2×2 curb stripes, 8×2 checker, 4×4 jersey…) are no longer point-filtered —
        // their 1×1 mip was the pink average and point filtering switched mips with a hard band. They are upscaled by
        // nearest-neighbour to ≥ 64 px and filtered bilinear + aniso with mipmaps: crisp stripes, no band.
        int up = point ? Mathf.Max(1, Mathf.CeilToInt(64f / Mathf.Min(w, h))) : 1;
        var t = new Texture2D(w * up, h * up, TextureFormat.RGBA32, true) { name = name };
        for (int y = 0; y < h * up; y++) for (int x = 0; x < w * up; x++) t.SetPixel(x, y, f(x / up, y / up));
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = point ? FilterMode.Trilinear : FilterMode.Bilinear;
        t.anisoLevel = point ? 8 : t.anisoLevel;
        t.Apply(true);
        string path = $"{gen}/{name}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(t, path);
        return t;
    }

    // ---------- D10 road helpers (docs/ROADS_PLAN.md) ----------
    // URP Decal renderer feature on the PC renderer (Screen Space technique, 250 m draw distance, no decal layers).
    static void EnsureDecalFeature()
    {
        var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
        if (!data) { log.AppendLine("decal feature: PC_Renderer not found"); return; }
        var feat = data.rendererFeatures.OfType<DecalRendererFeature>().FirstOrDefault();
        if (!feat)
        {
            feat = ScriptableObject.CreateInstance<DecalRendererFeature>(); feat.name = "Decal";
            AssetDatabase.AddObjectToAsset(feat, data);
            data.rendererFeatures.Add(feat);
            var so = new SerializedObject(data); so.Update();
            var maps = so.FindProperty("m_RendererFeatureMap");
            maps.arraySize = data.rendererFeatures.Count;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feat, out string _, out long lid);
            maps.GetArrayElementAtIndex(maps.arraySize - 1).longValue = lid;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        var fs = new SerializedObject(feat); fs.Update();
        var tech = fs.FindProperty("m_Settings.technique");
        int ss = System.Array.IndexOf(tech.enumNames, "ScreenSpace"); if (ss >= 0) tech.enumValueIndex = ss;
        fs.FindProperty("m_Settings.maxDrawDistance").floatValue = 250f;
        fs.FindProperty("m_Settings.decalLayers").boolValue = false;
        fs.ApplyModifiedPropertiesWithoutUndo();
        feat.SetActive(true);
        EditorUtility.SetDirty(feat); EditorUtility.SetDirty(data); AssetDatabase.SaveAssets();
    }

    static Material StartLineDecal(string prefix, Color a, Color b) =>
        DecalMat(prefix + "StartLineDecal", Tex(prefix + "StartLineTex", 128, 32, (x, y) => ((x / 16 + y / 16) % 2 == 0) ? a : b));
    static Material PlainDecal(string name, Color c) => DecalMat(name, Tex(name + "Tex", 4, 4, (x, y) => c));

    static Material DecalMat(string name, Texture2D tex)
    {
        var m = new Material(Shader.Find("Shader Graphs/Decal")) { name = name };
        m.SetTexture("Base_Map", tex);
        m.enableInstancing = true;
        return Save(m, name);
    }

    // Soft-edged alpha texture for decals (patch / manhole); f returns colour, alpha from the radial / box falloff.
    static Texture2D DecalTex(string name, int w, int h, System.Func<float, float, Color> f)
        => Tex(name, w, h, (x, y) => f((x + 0.5f) / w, (y + 0.5f) / h));

    static RoadGen.Output RoadSurface(string prefix, List<Vector3> center, float[] hw, float[] curb, float[] runL, float[] runR,
        float[] thL, float[] thR, System.Func<int, int, bool> verge, System.Func<int, bool> alt, bool paintL, Transform parent,
        Material[] mats, System.Action<GameObject, RoadGen.Region> onCollider, float dashFirst = 20f, bool dashes = true, bool edgeLines = true)
    {
        var rg = RoadGen.Build(new RoadGen.Input
        {
            centre = center, hw = hw, curb = curb, runL = runL, runR = runR, thL = thL, thR = thR, verge = verge, alt = alt,
            paintLSeparate = paintL, crown = 0.006f, runOffDrop = 0f, dashFirst = dashFirst, dashes = dashes, edgeLines = edgeLines,
        });
        log.AppendLine(rg.report);
        string bad = RoadGen.Validate(rg);
        if (bad.Length > 0) throw new System.Exception(prefix + " RoadGen: " + bad);
        RoadGen.Instantiate(rg, parent, mats, (m, nm) => SaveMesh(m, prefix + nm), onCollider);
        return rg;
    }

    // Subtle palette-tinted value noise (10–15% variation); optional tyre streaks along v.
    static Color Noise(int x, int y, Color c, float amount, float freq, bool streaks)
    {
        float n = Mathf.PerlinNoise(x / freq + 3.1f, y / freq + 7.7f) * 0.6f + Mathf.PerlinNoise(x / (freq * 0.35f), y / (freq * 0.35f)) * 0.4f;
        float v = 1f + (n - 0.5f) * 2f * amount;
        if (streaks)
        {
            float u = x / 64f;
            float track = Mathf.Exp(-Mathf.Pow((u - 0.3f) * 18f, 2)) + Mathf.Exp(-Mathf.Pow((u - 0.7f) * 18f, 2));
            v -= track * 0.12f;
        }
        return new Color(Mathf.Clamp01(c.r * v), Mathf.Clamp01(c.g * v), Mathf.Clamp01(c.b * v), 1f);
    }

    static Mesh PlaneMesh(float size)
    {
        float h = size / 2;
        var m = new Mesh { name = "Ground" };
        m.vertices = new[] { new Vector3(-h, 0, -h), new Vector3(-h, 0, h), new Vector3(h, 0, h), new Vector3(h, 0, -h) };
        m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    // ================= Mbare Street Circuit, Harare (GAME_DESIGN_PLAN §2, TECH_PLAN §3.2) =================
    const string MbScenePath = "Assets/SunscarRun/Scenes/MbareStreet.unity";
    const string MbConfigPath = "Assets/SunscarRun/ScriptableObjects/Tracks/Mbare.asset";
    const float MbStartArc = 150f;      // S/F line, metres from P0
    const float MbWallThick = 0.6f, MbTyreThick = 1.0f;

    enum MbWall { Jersey, Striped, Durawall, Tyre }
    enum MbRun { Asphalt, Verge }

    struct MbSector
    {
        public string name; public float from, to, width, curb, runL, runR; public MbRun run; public MbWall wallL, wallR;
        public MbSector(string n, float f, float t, float w, float c, float rl, float rr, MbRun k, MbWall wl, MbWall wr)
        { name = n; from = f; to = t; width = w; curb = c; runL = rl; runR = rr; run = k; wallL = wl; wallR = wr; }
    }

    // §2.3, in driving order (arc ranges wrap). Left-hand hairpins: the outside (run-off + tyre wall) is the right side.
    static readonly MbSector[] MbSectors =
    {
        new MbSector("Musika Straight",   2140,  560, 14, 1.0f, 3,   3,   MbRun.Asphalt, MbWall.Jersey,   MbWall.Jersey),
        new MbSector("Matapi Hairpin",     560,  760, 13, 1.2f, 2,   12,  MbRun.Asphalt, MbWall.Jersey,   MbWall.Tyre),
        new MbSector("Rufaro / Stadium",   760, 1100, 12, 1.0f, 5,   5,   MbRun.Verge,   MbWall.Striped,  MbWall.Striped),
        new MbSector("Market Chicane",    1100, 1250, 10, 0.8f, 1.2f, 1.2f, MbRun.Asphalt, MbWall.Durawall, MbWall.Durawall),
        new MbSector("Kombi Rank",        1250, 1570, 11, 1.0f, 2,   2,   MbRun.Asphalt, MbWall.Durawall, MbWall.Durawall),
        new MbSector("Jacaranda Hairpin", 1570, 1700, 12, 1.2f, 2,   10,  MbRun.Asphalt, MbWall.Jersey,   MbWall.Tyre),
        new MbSector("Flats / ZESA",      1700, 1990, 11, 1.0f, 2,   2,   MbRun.Asphalt, MbWall.Durawall, MbWall.Durawall),
        new MbSector("Kopje Corner",      1990, 2140, 13, 1.2f, 2,   8,   MbRun.Asphalt, MbWall.Jersey,   MbWall.Tyre),
    };

    static float WrapL(float d, float L) { d %= L; return d < 0f ? d + L : d; }

    static int MbSectorAt(float s, float L)
    {
        for (int k = 0; k < MbSectors.Length; k++)
            if (WrapL(s - MbSectors[k].from, L) < WrapL(MbSectors[k].to - MbSectors[k].from, L)) return k;
        return 0;
    }

    // Value at arc s, lerped over 25 m centred on each sector boundary.
    static float MbVal(float s, float L, System.Func<MbSector, float> f)
    {
        int n = MbSectors.Length, k = MbSectorAt(s, L);
        var c = MbSectors[k];
        float d0 = WrapL(s - c.from, L), d1 = WrapL(c.to - s, L);
        if (d0 < 12.5f) return Mathf.Lerp(f(MbSectors[(k - 1 + n) % n]), f(c), 0.5f + d0 / 25f);
        if (d1 < 12.5f) return Mathf.Lerp(f(c), f(MbSectors[(k + 1) % n]), 0.5f - d1 / 25f);
        return f(c);
    }

    // §2.1: closed Catmull-Rom through 33 control points, 200 samples per segment, resampled to 2 m, NOT recentred.
    static List<Vector3> MbCentreline(out List<float> arcs, out float length)
    {
        Vector2[] ctrl =
        {
            new Vector2(-300,0), new Vector2(0,0), new Vector2(250,0), new Vector2(306,4), new Vector2(330,22), new Vector2(332,50),
            new Vector2(312,66), new Vector2(276,70), new Vector2(226,76), new Vector2(176,94), new Vector2(132,136), new Vector2(118,200),
            new Vector2(126,270), new Vector2(112,330), new Vector2(84,356), new Vector2(52,356), new Vector2(28,378), new Vector2(-6,390),
            new Vector2(-150,400), new Vector2(-300,398), new Vector2(-350,384), new Vector2(-360,356), new Vector2(-340,334), new Vector2(-300,326),
            new Vector2(-262,306), new Vector2(-246,262), new Vector2(-262,214), new Vector2(-292,180), new Vector2(-282,136), new Vector2(-320,96),
            new Vector2(-380,64), new Vector2(-388,22), new Vector2(-352,2),
        };
        var dense = new List<Vector3>();
        int n = ctrl.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 p0 = ctrl[(i - 1 + n) % n], p1 = ctrl[i], p2 = ctrl[(i + 1) % n], p3 = ctrl[(i + 2) % n];
            for (int k = 0; k < 200; k++)
            {
                float t = k / 200f;
                Vector2 q = 0.5f * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t);
                dense.Add(new Vector3(q.x, 0, q.y));
            }
        }
        var pts = new List<Vector3> { dense[0] };
        arcs = new List<float> { 0f };
        float acc = 0f; length = 0f;
        for (int i = 1; i <= dense.Count; i++)
        {
            Vector3 a = dense[i - 1], b = dense[i % dense.Count];
            float d = Vector3.Distance(a, b); length += d; acc += d;
            if (acc >= 2f && i < dense.Count) { pts.Add(b); arcs.Add(length); acc = 0f; }
        }
        return pts;
    }

    // Contiguous runs (start, count) of equal key around a closed loop of n samples.
    static List<(int start, int count)> Runs(int n, System.Func<int, int> key)
    {
        var runs = new List<(int, int)>();
        int b = -1;
        for (int i = 0; i < n; i++) if (key(i) != key((i - 1 + n) % n)) { b = i; break; }
        if (b < 0) { runs.Add((0, n)); return runs; }
        int start = b, cnt = 0;
        for (int k = 0; k < n; k++)
        {
            int i = (b + k) % n;
            if (k > 0 && key(i) != key((i - 1 + n) % n)) { runs.Add((start, cnt)); start = i; cnt = 0; }
            cnt++;
        }
        runs.Add((start, cnt));
        return runs;
    }

    // Variable-width ribbon over samples i0 .. i0+count (wrapping; count = n closes the loop). l/r: signed offsets per sample.
    static GameObject RibbonV(string name, List<Vector3> c, List<Vector3> tan, int i0, int count, System.Func<int, float> l, System.Func<int, float> r,
                              float y, float vTile, Material mat, Transform parent, bool collider)
    {
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        int n = c.Count; float dist = 0f;
        for (int k = 0; k <= count; k++)
        {
            int i = (i0 + k) % n;
            if (k > 0) dist += Vector3.Distance(c[(i0 + k - 1) % n], c[i]);
            Vector3 right = Vector3.Cross(Vector3.up, tan[i]).normalized;
            verts.Add(c[i] + right * l(i) + Vector3.up * y);
            verts.Add(c[i] + right * r(i) + Vector3.up * y);
            uvs.Add(new Vector2(0, dist / vTile)); uvs.Add(new Vector2(1, dist / vTile));
            if (k < count) { int b = k * 2; tris.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 }); }
        }
        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, name.Replace(" ", "").Replace("/", ""));
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        else go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    // Wall ribbon (road face, top, far face) whose centre sits at the signed offset off(i); collider = barrier physics.
    static GameObject WallV(string name, List<Vector3> c, List<Vector3> tan, int i0, int count, System.Func<int, float> off,
                            float h, float thick, float vTile, Material mat, Transform parent)
    {
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        int n = c.Count;
        for (int f = 0; f < 3; f++)
        {
            int start = verts.Count; float dist = 0f;
            for (int k = 0; k <= count; k++)
            {
                int i = (i0 + k) % n;
                if (k > 0) dist += Vector3.Distance(c[(i0 + k - 1) % n], c[i]);
                Vector3 right = Vector3.Cross(Vector3.up, tan[i]).normalized;
                float o = off(i);
                Vector2 e0 = f == 0 ? new Vector2(o - thick / 2, 0) : f == 1 ? new Vector2(o - thick / 2, h) : new Vector2(o + thick / 2, h);
                Vector2 e1 = f == 0 ? new Vector2(o - thick / 2, h) : f == 1 ? new Vector2(o + thick / 2, h) : new Vector2(o + thick / 2, 0);
                verts.Add(c[i] + right * e0.x + Vector3.up * e0.y); uvs.Add(new Vector2(0, dist / vTile));
                verts.Add(c[i] + right * e1.x + Vector3.up * e1.y); uvs.Add(new Vector2(1, dist / vTile));
                if (k < count) { int a0 = start + k * 2; tris.AddRange(new[] { a0, a0 + 2, a0 + 1, a0 + 1, a0 + 2, a0 + 3 }); }
            }
        }
        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, name.Replace(" ", "").Replace("/", ""));
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mesh; mc.sharedMaterial = BarrierPhysics();
        // FIX-OOB (P009): the walls are 0.9-1.2 m and a car hitting one at ~25 deg / 180+ km/h climbed and vaulted it.
        // An invisible catch fence (collider only, Ignore Raycast layer so the chase camera and name tags skip it)
        // carries the barrier up to FenceTop above the wall foot.
        if (h < FenceTop)
        {
            var fv = new List<Vector3>(); var ft = new List<int>();
            for (int f = 0; f < 3; f++)
            {
                int start = fv.Count;
                for (int k = 0; k <= count; k++)
                {
                    int i = (i0 + k) % n;
                    Vector3 right = Vector3.Cross(Vector3.up, tan[i]).normalized;
                    float o = off(i), y0 = h - 0.05f;
                    Vector2 e0 = f == 0 ? new Vector2(o - thick / 2, y0) : f == 1 ? new Vector2(o - thick / 2, FenceTop) : new Vector2(o + thick / 2, FenceTop);
                    Vector2 e1 = f == 0 ? new Vector2(o - thick / 2, FenceTop) : f == 1 ? new Vector2(o + thick / 2, FenceTop) : new Vector2(o + thick / 2, y0);
                    fv.Add(c[i] + right * e0.x + Vector3.up * e0.y); fv.Add(c[i] + right * e1.x + Vector3.up * e1.y);
                    if (k < count) { int a0 = start + k * 2; ft.AddRange(new[] { a0, a0 + 2, a0 + 1, a0 + 1, a0 + 2, a0 + 3 }); }
                }
            }
            var fm = new Mesh { name = name + " Fence", indexFormat = IndexFormat.UInt32 };
            fm.SetVertices(fv); fm.SetTriangles(ft, 0); fm.RecalculateNormals(); fm.RecalculateBounds();
            var fence = new GameObject(name + " Fence") { layer = 2 };
            fence.transform.SetParent(go.transform, false);
            var fc = fence.AddComponent<MeshCollider>(); fc.sharedMesh = SaveMesh(fm, (name + "Fence").Replace(" ", "").Replace("/", "")); fc.sharedMaterial = BarrierPhysics();
        }
        return go;
    }
    const float FenceTop = 2.6f;   // FIX-OOB: catch-fence top above the wall foot (m)

    static GameObject Box(string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, bool shadows = true)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name; Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent); g.transform.SetPositionAndRotation(pos, rot); g.transform.localScale = scale;
        var r = g.GetComponent<Renderer>(); r.sharedMaterial = mat;
        if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
        return g;
    }

    public static string MbareNoB05() { B05Enabled = false; try { return Mbare(); } finally { B05Enabled = true; } }
    public static string Mbare()
    {
        BeginTrack(Gen + "/Mbare");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---------- centreline + per-sample widths (§2.1, §2.3) ----------
        var raw = MbCentreline(out var rawArcs, out float L);
        int n = raw.Count;
        int i0 = 0; while (i0 < n && rawArcs[i0] < MbStartArc) i0++;
        var center = new List<Vector3>(); var arc = new List<float>();
        for (int k = 0; k < n; k++) { center.Add(raw[(i0 + k) % n]); arc.Add(rawArcs[(i0 + k) % n]); }   // index 0 = S/F line
        var tangents = new List<Vector3>();
        for (int i = 0; i < n; i++) tangents.Add((center[(i + 1) % n] - center[(i - 1 + n) % n]).normalized);
        var hw = new float[n]; var curb = new float[n]; var runL = new float[n]; var runR = new float[n];
        var sector = new int[n];
        for (int i = 0; i < n; i++)
        {
            float s = arc[i];
            hw[i] = MbVal(s, L, x => x.width) / 2f; curb[i] = MbVal(s, L, x => x.curb);
            runL[i] = MbVal(s, L, x => x.runL); runR[i] = MbVal(s, L, x => x.runR);
            sector[i] = MbSectorAt(s, L);
        }
        float minX = center.Min(p => p.x), maxX = center.Max(p => p.x), minZ = center.Min(p => p.z), maxZ = center.Max(p => p.z);
        log.AppendLine($"Mbare track length {L:F0} m ({L / 1000f:F3} km, spec 2.182), {n} samples, bbox x {minX:F0}..{maxX:F0} z {minZ:F0}..{maxZ:F0}, S/F at arc {arc[0]:F1} ({center[0].x:F1},{center[0].z:F1})");
        float[] rgFaceL = null, rgFaceR = null;   // D10: RoadGen's opened / clamped wall faces (only ever ≤ the table values)
        float WallFace(int i, int side) => rgFaceL != null ? (side < 0 ? rgFaceL[i] : rgFaceR[i]) : hw[i] + curb[i] + (side < 0 ? runL[i] : runR[i]);
        float Thick(int i, int side) => (MbWall)(side < 0 ? (int)MbSectors[sector[i]].wallL : (int)MbSectors[sector[i]].wallR) == MbWall.Tyre ? MbTyreThick : MbWallThick;

        // ---------- self-overlap: facing wall faces of non-adjacent parts (> 60 m apart along the loop) ----------
        {
            float minD = float.MaxValue, minMargin = float.MaxValue; string at = "";
            var right = tangents.Select(t => Vector3.Cross(Vector3.up, t).normalized).ToArray();
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    float sep = Mathf.Abs(arc[i] - arc[j]); sep = Mathf.Min(sep, L - sep);
                    if (sep < 60f) continue;
                    Vector3 d = center[j] - center[i]; float dist = d.magnitude;
                    if (dist > 80f) continue;
                    int si = Vector3.Dot(d, right[i]) > 0 ? 1 : -1, sj = Vector3.Dot(-d, right[j]) > 0 ? 1 : -1;
                    float need = WallFace(i, si) + Thick(i, si) + WallFace(j, sj) + Thick(j, sj) + 4f;
                    if (dist < minD) minD = dist;
                    if (dist - need < minMargin) { minMargin = dist - need; at = $"arc {arc[i]:F0} vs {arc[j]:F0}: {dist:F1} m apart, needs {need:F1}"; }
                }
            bool ok = minMargin > 0f;
            log.AppendLine($"overlap check {(ok ? "PASSED" : "FAILED")}: min centre distance between non-adjacent samples {minD:F1} m; tightest margin {minMargin:F1} m ({at})");
            if (!ok) throw new System.Exception("Mbare self-overlap: " + at);
            // inside-fold: the inner wall must stay inside the local radius
            int folds = 0; float worstFold = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = center[(i - 3 + n) % n], b = center[i], c = center[(i + 3) % n];
                float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c), ca = Vector3.Distance(c, a);
                float cr = Vector3.Cross(b - a, c - a).y;
                float kap = 2f * Mathf.Abs(cr) / Mathf.Max(1e-4f, ab * bc * ca);
                if (kap < 1e-4f) continue;
                int inside = cr > 0 ? 1 : -1;   // D10 sign fix: in Unity's axes Cross(b-a, c-a).y > 0 = turning RIGHT (right side is inside)
                float m = 1f / kap - (WallFace(i, inside) + Thick(i, inside));
                if (m < worstFold) worstFold = m;
                if (m < 0.5f) folds++;
            }
            log.AppendLine($"inside-wall fold check: {folds} samples with < 0.5 m to the local centre of curvature (worst margin {worstFold:F1} m)");
            if (worstFold < 0f) throw new System.Exception($"Mbare inner wall folds (margin {worstFold:F1} m)");
        }

        // ---------- materials (§2.5; nothing is gray) ----------
        Color ash = Palette.Mbare.Asphalt;
        var matRoad   = Mat("MbRoad", ash, Tex("MbRoadTex", 64, 64, (x, y) => Noise(x, y, ash, 0.10f, 6f, true)), new Vector2(1f / 12f, 1f / 12f), 0.18f);   // RoadGen UVs are metres
        Color runC = Color.Lerp(ash, Palette.Mbare.AsphaltPatch, 0.35f);
        var matRunOff = Mat("MbRunOff", runC, Tex("MbRunOffTex", 64, 64, (x, y) => Noise(x, y, runC, 0.12f, 5f, false)), new Vector2(1f / 8f, 1f / 8f), 0.12f);
        var matVerge  = Mat("MbVerge", Palette.Mbare.Earth, Tex("MbVergeTex", 64, 64, (x, y) => Noise(x, y, Palette.Mbare.Earth, 0.16f, 4f, false)), new Vector2(1f / 8f, 1f / 8f), 0.04f);
        var groundTex = Tex("MbGroundTex", 128, 128, (x, y) =>
        {
            float g = Mathf.PerlinNoise(x / 22f + 11.3f, y / 22f + 4.1f);
            Color b = Color.Lerp(Palette.Mbare.Earth, Palette.Mbare.EarthGreyBrown, Mathf.SmoothStep(0f, 1f, (g - 0.45f) * 3f));
            return Noise(x, y, b, 0.12f, 7f, false);
        });
        var matGround = Mat("MbGround", Color.white, groundTex, new Vector2(60, 60), 0.03f);
        var matCurb   = Mat("MbCurb", Color.white, Tex("MbCurbTex", 2, 2, (x, y) => y == 0 ? Palette.Mbare.CurbRed : Palette.Mbare.LanePaint, point: true), new Vector2(1f, 0.5f), 0.2f);   // 1 m stripes on metre V
        Color[] flag = { Palette.ZimGreen, Palette.ZimYellow, Palette.ZimRed, Palette.ZimBlack };
        var matJersey = Mat("MbJersey", Color.white, Tex("MbJerseyTex", 4, 4, (x, y) => x < 2 ? Palette.Mbare.Concrete : flag[y], point: true), Vector2.one, 0.2f);
        var matStripe = Mat("MbStripedWall", Color.white, Tex("MbStripeTex", 2, 2, (x, y) => y == 0 ? Palette.Mbare.LanePaint : Palette.Mbare.CurbRed, point: true), Vector2.one, 0.2f);
        var matDura   = Mat("MbDurawall", Color.white, Tex("MbDurawallTex", 12, 16, (x, y) =>
        {
            Color c = Palette.Mbare.Concrete;
            if (y == 0) return c * 0.78f + new Color(0, 0, 0, 0.22f);           // post every 1.55 m
            return (x % 2 == 1 ? c * 0.9f : c) + new Color(0, 0, 0, 1f - (x % 2 == 1 ? 0.9f : 1f)); // 6 stacked panels
        }, point: true), Vector2.one, 0.1f);
        var matTyre   = Mat("MbTyreWall", Color.white, Tex("MbTyreTex", 16, 16, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(7.5f, 7.5f)) / 8f;
            Color t = Palette.Mbare.Tyre;
            if (d < 0.32f) return Color.Lerp(t, Palette.Shadow, 0.6f);
            if (d < 0.42f) return Color.Lerp(t, Palette.Mbare.LanePaint, 0.25f);
            if (d < 0.95f) return t;
            return Color.Lerp(t, Palette.Mbare.CurbRed, 0.35f);
        }), new Vector2(2, 1), 0.25f);
        var matLine   = Mat("MbLine", Palette.Mbare.LanePaint, null, Vector2.one, 0.25f);
        var matDash   = Mat("MbDash", Color.Lerp(ash, Palette.Mbare.LanePaint, 0.5f), null, Vector2.one, 0.2f);
        var matPatch  = Mat("MbPatch", Palette.Mbare.AsphaltPatch, null, Vector2.one, 0.1f);
        var matManhole= Mat("MbManhole", Palette.Mbare.Tyre, null, Vector2.one, 0.4f);
        var matPole   = Mat("MbPole", Palette.Mbare.Concrete, null, Vector2.one, 0.2f);
        var matBanner = Mat("MbBanner", Palette.Accent, null, Vector2.one, 0.3f, emissive: true);
        var matChecker= Mat("MbChecker", Color.white, Tex("MbCheckerTex", 8, 2, (x, y) => ((x + y) % 2 == 0) ? Palette.Mbare.LanePaint : Palette.ZimBlack, point: true), Vector2.one, 0.3f);
        var matGantry = Mat("MbGantry", Palette.ZimBlack, null, Vector2.one, 0.3f);
        var matPod    = Mat("MbStartPod", Palette.ZimRed, null, Vector2.one, 0.5f);
        matPod.EnableKeyword("_EMISSION"); matPod.SetColor("_EmissionColor", Palette.ZimRed * 0.6f); matPod.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        var matSky    = Mat("MbSkyline", Palette.Mbare.Skyline, null, Vector2.one, 0.1f);
        var matSky2   = Mat("MbSkylineLight", Color.Lerp(Palette.Mbare.Skyline, Palette.Mbare.Haze, 0.35f), null, Vector2.one, 0.1f);
        var matKopje  = Mat("MbKopje", Palette.Mbare.KopjeGranite, null, Vector2.one, 0.05f);
        var matLichen = Mat("MbLichen", Palette.Mbare.KopjeLichen, null, Vector2.one, 0.05f);
        var matHill   = Mat("MbHill", Color.Lerp(Palette.Mbare.KopjeGranite, Palette.Mbare.Earth, 0.35f), null, Vector2.one, 0.02f);

        var trackRoot = new GameObject("Track").transform;

        // ---------- ground: red earth, off-road ----------
        var ground = new GameObject("Red Earth Ground");
        ground.transform.SetParent(trackRoot);
        ground.transform.position = new Vector3(-25f, 0f, 200f);
        ground.AddComponent<MeshFilter>().sharedMesh = SaveMesh(PlaneMesh(1600f), "MbGround");
        ground.AddComponent<MeshRenderer>().sharedMaterial = matGround;
        var gcol = ground.AddComponent<BoxCollider>(); gcol.center = new Vector3(0, -0.5f, 0); gcol.size = new Vector3(1600, 1, 1600);
        var gs = ground.AddComponent<Surface>(); gs.grip = 0.6f; gs.topSpeedFactor = 0.5f; gs.extraDrag = 0.6f; gs.kicksDust = true;

        // ---------- road, curbs, run-off / verge (§2.3 surfaces): D10 RoadGen — one welded mesh, paint in its own submesh ----------
        EnsureDecalFeature();
        {
            var rgMats = new[] { matRoad, matLine, matCurb, matRunOff, matVerge };
            var rg = RoadSurface("Mb", center, hw, curb, runL, runR,
                Enumerable.Range(0, n).Select(i => Thick(i, -1)).ToArray(), Enumerable.Range(0, n).Select(i => Thick(i, 1)).ToArray(),
                (i, side) => MbSectors[sector[i]].run == MbRun.Verge, null, false, trackRoot, rgMats, (go, reg) =>
                {
                    var su = go.AddComponent<Surface>();
                    if (reg == RoadGen.Region.Road) { su.grip = 1f; su.topSpeedFactor = 1f; su.extraDrag = 0f; su.kicksDust = false; }
                    else if (reg == RoadGen.Region.CurbL || reg == RoadGen.Region.CurbR) { su.grip = 0.92f; su.topSpeedFactor = 0.97f; su.kicksDust = false; }
                    else if (reg == RoadGen.Region.VergeL || reg == RoadGen.Region.VergeR) { su.grip = 0.70f; su.topSpeedFactor = 0.75f; su.extraDrag = 0.4f; su.kicksDust = true; su.skidColor = Palette.WithAlpha(Palette.SkidLaterite, 0.6f); }
                    else { su.grip = 0.95f; su.topSpeedFactor = 1f; su.extraDrag = 0f; su.kicksDust = false; }
                });
            rgFaceL = rg.faceL; rgFaceR = rg.faceR;
        }

        // ---------- walls: jersey (flag blocks), striped concrete, 1.8 m durawall, tyre walls at hairpin outsides ----------
        var wallStats = new Dictionary<MbWall, float>();
        foreach (int side in new[] { -1, 1 })
        {
            int wi = 0;
            System.Func<int, int> key = i => (int)(side < 0 ? MbSectors[sector[i]].wallL : MbSectors[sector[i]].wallR);
            foreach (var run in Runs(n, key))
            {
                var type = (MbWall)key(run.start);
                float h = type == MbWall.Durawall ? 1.8f : type == MbWall.Tyre ? 1.2f : 1.0f;
                float th = type == MbWall.Tyre ? MbTyreThick : MbWallThick;
                Material m = type == MbWall.Jersey ? matJersey : type == MbWall.Striped ? matStripe : type == MbWall.Durawall ? matDura : matTyre;
                float vt = type == MbWall.Jersey ? 8f : type == MbWall.Striped ? 8f : type == MbWall.Durawall ? 1.55f : 0.6f;
                var w = WallV($"Wall {(side < 0 ? "L" : "R")}{wi} {type}", center, tangents, run.start, run.count, i => side * (WallFace(i, side) + th / 2f), h, th, vt, m, trackRoot);
                // Phase 2: jersey / tyre / durawall models are the visual (MbDress); the ribbon keeps only its collider
                if ((type == MbWall.Jersey && UseModel("jersey")) || (type == MbWall.Tyre && UseModel("tyre_stack")) || (type == MbWall.Durawall && UseModel("durawall_panelstyle_a")))
                    w.GetComponent<MeshRenderer>().enabled = false;
                wallStats[type] = (wallStats.TryGetValue(type, out var acc) ? acc : 0f) + run.count * 2f;
                wi++;
            }
        }
        log.AppendLine("walls: " + string.Join(", ", wallStats.Select(kv => $"{kv.Key} {kv.Value:F0} m")));

        // ---------- road markings (§2.3): edge lines, faded centre dashes, zebra, manholes, patches ----------
        // edge lines + centre dashes are RoadGen's paint submesh (exact 3 m dashes); one-offs below are URP decals
        var marks = new GameObject("Road Markings").transform;
        int IndexAtArc(float s) { int best = 0; float bd = float.MaxValue; for (int i = 0; i < n; i++) { float d = Mathf.Abs(arc[i] - s); d = Mathf.Min(d, L - d); if (d < bd) { bd = d; best = i; } } return best; }
        {
            int zi = IndexAtArc(1185f);
            int stripes = Mathf.FloorToInt((hw[zi] * 2f - 0.6f) / 1f);   // 0.5 m stripes on a 1 m pitch, symmetric margins (G8)
            var zTex = Tex("MbZebraTex", 32 * stripes, 8, (x, y) => { float f = ((x % 32) + 0.5f) / 32f; return f > 0.25f && f < 0.75f ? Palette.Mbare.LanePaint : new Color(1, 1, 1, 0); });
            RoadDecals.Flat("Zebra", marks, center[zi] + Vector3.up * 0.05f, tangents[zi], new Vector2(stripes * 1f, 3f), DecalMat("MbZebraDecal", zTex));
            log.AppendLine($"zebra crossing at arc {arc[zi]:F0}: {stripes} stripes (decal, {stripes * 1f:F1} m of {hw[zi] * 2f:F1} m)");
        }
        {
            var rng = new System.Random(1907);   // Harari township, 1907
            int holes = 0, patches = 0;
            var manholeDecal = DecalMat("MbManholeDecal", DecalTex("MbManholeTex", 64, 64, (u, v) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
                Color c = Palette.Mbare.Tyre; if (d > 0.82f && d < 0.92f) c = Color.Lerp(c, Palette.Shadow, 0.5f);
                if (((int)(u * 10) + (int)(v * 10)) % 2 == 0 && d < 0.7f) c = Color.Lerp(c, Palette.Shadow, 0.25f);
                c.a = Mathf.Clamp01((1f - d) * 20f); return c;
            }));
            var patchDecal = DecalMat("MbPatchDecal", DecalTex("MbPatchTex", 64, 64, (u, v) =>
            {
                Color c = Palette.Mbare.AsphaltPatch * (0.92f + 0.16f * Mathf.PerlinNoise(u * 9f, v * 9f)); 
                float e = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
                c.a = Mathf.Clamp01(e * 14f) * (0.85f + 0.15f * Mathf.PerlinNoise(u * 23f + 3f, v * 23f)); return c;
            }));
            for (float s = 40f; s < L; s += 60f + (float)rng.NextDouble() * 30f)
            {
                int i = IndexAtArc(WrapL(MbStartArc + s, L));
                Vector3 r = Vector3.Cross(Vector3.up, tangents[i]).normalized;
                float lat = ((float)rng.NextDouble() * 2f - 1f) * (hw[i] - 1.5f);
                if (Mathf.Abs(lat) < 0.6f) lat = (lat < 0 ? -1f : 1f) * 0.6f;   // G6: keep the 0.7 m disc off the centre dash
                RoadDecals.Flat("Manhole", marks, center[i] + r * lat + Vector3.up * 0.05f, tangents[i], new Vector2(0.75f, 0.75f), manholeDecal, (float)rng.NextDouble() * 90f);
                holes++;
                if (rng.NextDouble() < 0.5)
                {
                    int pi = IndexAtArc(WrapL(MbStartArc + s + 25f, L));
                    Vector3 pr = Vector3.Cross(Vector3.up, tangents[pi]).normalized;
                    float sz = 2f + (float)rng.NextDouble() * 2f;
                    float pl = ((float)rng.NextDouble() * 2f - 1f) * (hw[pi] - sz * 0.5f - 0.6f);
                    // G6: a patch stays inside one lane (clear of the centre dash and the edge line), small yaw
                    float laneIn = 0.25f, laneOut = hw[pi] - 0.65f, wMax = laneOut - laneIn;
                    float pw = Mathf.Min(sz, wMax - 0.3f), side = pl < 0 ? -1f : 1f;
                    pl = side * (laneIn + wMax * 0.5f + Mathf.Clamp(Mathf.Abs(pl) - (laneIn + wMax * 0.5f), -(wMax - pw) * 0.5f + 0.15f, (wMax - pw) * 0.5f - 0.15f));
                    float pyaw = (float)rng.NextDouble() * 6f - 3f;
                    RoadDecals.Flat("Repair Patch", marks, center[pi] + pr * pl + Vector3.up * 0.05f, tangents[pi], new Vector2(pw, sz * (0.8f + (float)rng.NextDouble() * 0.6f)), patchDecal, pyaw);
                    patches++;
                }
            }
            log.AppendLine($"markings: edge lines, centre dashes 3/6 m, {holes} manholes, {patches} repair patches");
        }

        // ---------- checkpoints (§2.4) ----------
        float[] cpArcs = { 150, 420, 720, 930, 1100, 1250, 1500, 1680, 1950, 2160 };
        var cps = new List<Checkpoint>();
        var cpRoot = new GameObject("Checkpoints").transform;
        for (int k = 0; k < cpArcs.Length; k++)
        {
            int i = k == 0 ? 0 : IndexAtArc(cpArcs[k]);
            float fl = WallFace(i, -1), fr = WallFace(i, 1);
            float pl = fl + Thick(i, -1) + 1.0f, pr = fr + Thick(i, 1) + 1.0f;
            cps.Add(Gate(k, center[i], tangents[i], k == 0 ? matChecker : matBanner, matPole, cpRoot, pl, pr, fl + fr, (fr - fl) / 2f, true));
        }
        log.AppendLine($"checkpoints: {cps.Count} at arcs " + string.Join(", ", cpArcs.Select((a, k) => $"{arc[k == 0 ? 0 : IndexAtArc(a)]:F0}")));
        // S/F line + start gantry with 5 light pods
        {
            var rot = Quaternion.LookRotation(tangents[0]);
            Vector3 r = Vector3.Cross(Vector3.up, tangents[0]).normalized;
            RoadDecals.Flat("Start Line", cpRoot, center[0] + Vector3.up * 0.05f, tangents[0], new Vector2(hw[0] * 2f, 1.2f),
                DecalMat("MbStartLineDecal", Tex("MbStartLineTex", 8 * 16, 2 * 16, (x, y) => ((x / 16 + y / 16) % 2 == 0) ? Palette.Mbare.LanePaint : Palette.ZimBlack)));
            float pl = WallFace(0, -1) + MbWallThick + 2.2f, pr = WallFace(0, 1) + MbWallThick + 2.2f;
            StartGantryRig("Mb", cpRoot, center[0], tangents[0], pl, pr, matGantry, matPod, null, 0);
        }

        // ---------- track path + racing line (variable half width) ----------
        var pathGo = new GameObject("Track Path");
        var trackPath = pathGo.AddComponent<TrackPath>();
        trackPath.points = center.ToArray();
        trackPath.halfWidth = Enumerable.Range(0, n).Min(i => hw[i] + curb[i]);
        trackPath.wallOffset = Enumerable.Range(0, n).Min(i => Mathf.Min(WallFace(i, -1), WallFace(i, 1)));
        trackPath.Init();
        var lineGo = new GameObject("Racing Line");
        var racingLine = lineGo.AddComponent<RacingLine>();
        racingLine.source = trackPath;
        racingLine.halfWidth = trackPath.halfWidth;
        racingLine.halfWidths = Enumerable.Range(0, n).Select(i => hw[i] + curb[i]).ToArray();
        racingLine.Init();
        log.AppendLine($"racing line {racingLine.Length:F0} m, {racingLine.Corners.Length} corners detected, half width {trackPath.halfWidth:F1}..{racingLine.halfWidths.Max():F1} m");

        // ---------- grid (§2.4 slots, 2 columns, 8 m stagger behind the S/F line) ----------
        Vector2[] slots = { new Vector2(-160, 3), new Vector2(-168, -3), new Vector2(-176, 3), new Vector2(-184, -3), new Vector2(-192, 3), new Vector2(-200, -3) };
        var roster = AIDriverProfile.Roster().OrderByDescending(p => p.cornering).ToArray();
        float[] bias = { -1.2f, 1.0f, -0.6f, 1.4f, 0.4f };
        int playerSlot = GameSession.For(Difficulty.Medium).playerGridSlot;
        var allCars = new List<CarController>(); var racers = new List<Racer>();
        CarController car = null; int ai = 0;
        var gridMarks = new GameObject("Grid Boxes").transform;
        var gridDecal = DecalMat("MbGridDecal", Tex("MbGridTex", 4, 4, (x, y) => Palette.Mbare.LanePaint));
        for (int slot = 0; slot < 6; slot++)
        {
            Vector3 sp = new Vector3(slots[slot].x, 0, slots[slot].y);
            float d = trackPath.Project(sp);
            Vector3 fwd = trackPath.TangentAt(d);
            Vector3 pos = trackPath.PointAt(d) + trackPath.RightAt(d) * Vector3.Dot(sp - trackPath.PointAt(d), trackPath.RightAt(d));
            // white L-mark: bar across the front of the box + a short leg back along the outer side
            var rot = Quaternion.LookRotation(fwd); Vector3 rr = trackPath.RightAt(d);
            float outer = Mathf.Sign(Vector3.Dot(sp - trackPath.PointAt(d), rr));
            RoadDecals.Flat("Grid Mark", gridMarks, pos + fwd * 3.0f + Vector3.up * 0.05f, fwd, new Vector2(2.4f, 0.25f), gridDecal);
            RoadDecals.Flat("Grid Mark", gridMarks, pos + fwd * 2.1f + rr * outer * 1.2f + Vector3.up * 0.05f, fwd, new Vector2(0.25f, 1.8f), gridDecal);
            if (slot == playerSlot)
            {
                car = BuildCar(pos, fwd, true, Palette.CarPrimary, $"Player Car ({PlayerCar.display})");
                var me = AIDriverProfile.PlayerBrain();
                var pr = car.gameObject.AddComponent<Racer>(); pr.driverName = me.driverName; pr.isPlayer = true;
                pr.number = me.number; pr.code = me.code; pr.team = me.team;
                racers.Add(pr); allCars.Add(car);
                continue;
            }
            var prof = roster[ai];
            var aiCar = BuildCar(pos, fwd, false, prof.paint, $"AI Car #{prof.number} {prof.code} ({prof.team})", CarFor(prof.code));
            var drv = aiCar.gameObject.AddComponent<AIDriver>();
            drv.profile = prof; drv.line = racingLine; drv.laneBias = bias[ai];
            var ar = aiCar.gameObject.AddComponent<Racer>(); ar.driverName = prof.driverName;
            ar.number = prof.number; ar.code = prof.code; ar.team = prof.team;
            racers.Add(ar); allCars.Add(aiCar);
            ai++;
        }
        log.AppendLine($"grid: {ai} AI + player in P{playerSlot + 1}, slots x -160..-200 (S/F x {center[0].x:F0})");

        // ---------- backdrop: Harare CBD skyline to the north + a granite kopje (no shadows, no colliders) ----------
        {
            new GameObject("Backdrop");   // B05 (A032/A033): B05Mbare builds the Harare Kopje and the CBD here after the lighting
        }

        // ---------- T12b dressing (§2.7–2.8): props behind the walls, no colliders, keep-out asserted ----------
        MbDress(center, tangents, arc, L, WallFace, Thick, matPole, matBanner, matKopje, matLine);

        // ---------- lighting (§2.6), race ----------
        MbLighting();
        if (B05Enabled) log.Append(B05Mbare(center));   // B05: Harare Kopje granite outcrop + CBD facade towers in 3 layers (+ landmark audit)
        var trackCfg = EnsureTrackConfig(MbConfigPath, "mbare", "Mbare Street Circuit", "MbareStreet", Mathf.Ceil(L * 3 / 22f / 5f) * 5f, L);
        SetupRace(car, cps, racers, allCars, trackPath, trackCfg, MbPost(), 2000f);   // B05: CBD far band at z 1000-1250
        log.AppendLine($"TrackConfig {MbConfigPath}: aiPace {trackCfg.aiPace}, laps {trackCfg.laps}, par {trackCfg.parSeconds}");

        EditorSceneManager.SaveScene(scene, MbScenePath);
        if (SceneryV2Enabled) log.AppendLine(SceneryV2.Apply("mbare"));   // N2: terrain, re-seated props, ground transitions (before the HD probes)
        if (HDEnabled) log.AppendLine(HDVisuals.Track("mbare")); if (HDEnabled && B11Enabled) { log.AppendLine(HDVisuals.B11("mbare")); log.AppendLine(BuildScene.B11MbareRocks()); }   // B11: ground + surfaces   // D9: HD materials / sky / probes after every rebuild
        if (SceneryV2Enabled) log.AppendLine(SceneryV2.Haze("mbare"));    // N2: per-track haze over the HDRI sky
        EnsureBuildScenes(MbScenePath);
        AssetDatabase.SaveAssets();
        log.AppendLine("saved " + MbScenePath);
        return log.ToString();
    }

    // ================= T12b: Mbare dressing (GAME_DESIGN_PLAN §2.7–2.8, TERRAIN_RESEARCH §1) =================
    // Everything here is behind the walls: no colliders, keep-out = local outer wall face + 1.5 m (asserted per vertex
    // below 4.5 m; overhead wires/banners/canopies above that are exempt). Static props are merged per sector group into
    // one mesh with a submesh per shared material; crowd blocks (20 people) are merged per block and bob (Crowd).
    class MbGroup { public string name, sector; public bool shadows, moving, exempt, gorgeOk; public Matrix4x4 origin = Matrix4x4.identity;
        public Dictionary<Material, List<CombineInstance>> parts = new Dictionary<Material, List<CombineInstance>>(); }
    static List<MbGroup> mbGroups;
    static MbGroup mbCur;
    static Matrix4x4 mbM = Matrix4x4.identity;
    static Mesh mbCube, mbCyl, mbSph, mbCone, mbSphS;
    static Dictionary<string, Dictionary<string, int>> mbCounts;

    // B09: window openings of the N1b tin_house in its placed frame (front = +Z), measured from the first capture; the brick shop front z
    static readonly (Vector3 c, float w, float h, float yaw)[] B9TinWindows = {
        (new Vector3(-2.08f, 1.84f, 2.97f), 1.45f, 0.9f, 0f),   // front pair of panes, left of the door
        (new Vector3(2.09f, 1.85f, 2.97f), 0.8f, 1.08f, 0f) };  // front single window, right of the door
    const float B9ShopFront = 3.78f;
    const bool B9BarsOnTin = false;
    static readonly Color B9DuraTint = new Color(0.86f, 0.86f, 0.86f);   // sunlit panels clipped to white at the Mbare exposure

    // B09: raise a placed model's LOD cull height (far yard/filler trees drop sooner); keeps the LOD heights descending
    static void B9Cull(GameObject go, float c)
    {
        var g = go ? go.GetComponent<LODGroup>() : null; if (!g) return;
        var l = g.GetLODs(); if (l.Length == 0) return;
        l[l.Length - 1].screenRelativeTransitionHeight = Mathf.Max(c, l[l.Length - 1].screenRelativeTransitionHeight);
        for (int i = l.Length - 2; i >= 0; i--) l[i].screenRelativeTransitionHeight = Mathf.Max(l[i].screenRelativeTransitionHeight, l[i + 1].screenRelativeTransitionHeight + 0.02f);
        g.SetLODs(l);
    }

    // =====================================================================================================
    // B12 (A060 A062 A063): procedural Mbare council house. One shared mesh per part per variant, merged into the
    // sector's Houses group by P() (no per-house renderer). Local frame: front (street) face at +z, floor at y = 0.
    //   walls   : plaster with real window/door openings + reveals (UV metres / 3.6, v 0 = foot so the grime band sits low)
    //   plinth  : cement band 0.35 m, 3 cm proud, + front step
    //   roof    : gable, 15° pitch, seated on the wall tops (underside passes through the outer wall line), 0.4 m eaves,
    //             0.3 m gable overhang, 3 cm sheets; UV metres / 3.04 so the 76 mm corrugation is the real pitch
    //   trim    : fascia + barge boards, steel window frames (mullion/transom), concrete sills
    //   glass   : dark glass panes with a curtain in the texture, recessed 9 cm
    //   door    : steel door leaf recessed 6 cm
    //   bars    : burglar bars inside the reveal, 3 cm behind the wall face (flush, never floating)
    // =====================================================================================================
    public const float B12WallH = 2.75f, B12Pitch = 15f, B12Eave = 0.4f, B12Gable = 0.3f;
    public struct B12Open { public int face; public float x, w, y0, h; public bool door; }
    public sealed class B12Var { public float W, D; public B12Open[] open; }
    public static readonly B12Var[] B12Vars = {
        new B12Var { W = 7.6f, D = 6.4f, open = new[] {
            new B12Open { face = 0, x = -2.35f, w = 1.5f, y0 = 0.95f, h = 1.15f }, new B12Open { face = 0, x = 0.1f, w = 0.9f, y0 = 0f, h = 2.05f, door = true },
            new B12Open { face = 0, x = 2.3f, w = 1.1f, y0 = 0.95f, h = 1.15f },
            new B12Open { face = 1, x = -1.6f, w = 0.9f, y0 = 1.25f, h = 0.85f }, new B12Open { face = 1, x = 1.9f, w = 0.85f, y0 = 0f, h = 2.0f, door = true },
            new B12Open { face = 2, x = 0.2f, w = 1.1f, y0 = 0.95f, h = 1.15f }, new B12Open { face = 3, x = -0.6f, w = 1.1f, y0 = 0.95f, h = 1.15f } } },
        new B12Var { W = 6.8f, D = 6.0f, open = new[] {
            new B12Open { face = 0, x = -2.05f, w = 0.9f, y0 = 0f, h = 2.05f, door = true }, new B12Open { face = 0, x = 0.05f, w = 1.5f, y0 = 0.95f, h = 1.15f },
            new B12Open { face = 0, x = 2.15f, w = 1.0f, y0 = 0.95f, h = 1.15f },
            new B12Open { face = 1, x = -1.2f, w = 1.1f, y0 = 0.95f, h = 1.15f }, new B12Open { face = 1, x = 1.6f, w = 0.6f, y0 = 1.4f, h = 0.6f },
            new B12Open { face = 2, x = -0.9f, w = 1.1f, y0 = 0.95f, h = 1.15f } } },
        new B12Var { W = 8.6f, D = 6.6f, open = new[] {
            new B12Open { face = 0, x = -2.9f, w = 1.5f, y0 = 0.95f, h = 1.15f }, new B12Open { face = 0, x = -0.9f, w = 1.1f, y0 = 0.95f, h = 1.15f },
            new B12Open { face = 0, x = 0.9f, w = 0.9f, y0 = 0f, h = 2.05f, door = true }, new B12Open { face = 0, x = 2.85f, w = 1.5f, y0 = 0.95f, h = 1.15f },
            new B12Open { face = 1, x = 0.5f, w = 1.5f, y0 = 0.95f, h = 1.15f }, new B12Open { face = 1, x = -2.6f, w = 0.6f, y0 = 1.4f, h = 0.6f },
            new B12Open { face = 2, x = 0f, w = 1.1f, y0 = 0.95f, h = 1.15f }, new B12Open { face = 3, x = 1.2f, w = 1.1f, y0 = 0.95f, h = 1.15f } } },
    };
    public static readonly string[] B12Parts = { "wall", "plinth", "roof", "trim", "glass", "door", "bars" };

    sealed class B12MB
    {
        public readonly Dictionary<string, (List<Vector3> v, List<Vector2> uv, List<int> t)> p = new Dictionary<string, (List<Vector3>, List<Vector2>, List<int>)>();
        bool flip;
        (List<Vector3> v, List<Vector2> uv, List<int> t) Get(string k) { if (!p.TryGetValue(k, out var e)) p[k] = e = (new List<Vector3>(), new List<Vector2>(), new List<int>()); return e; }
        // quad a-b-c-d counter-clockwise seen from the front (Unity: clockwise winding = front, so we emit a,c,b / b,c,d style)
        public void Quad(string k, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            var e = Get(k); int i = e.v.Count;
            e.v.AddRange(new[] { a, b, c, d }); e.uv.AddRange(new[] { ua, ub, uc, ud });
            e.t.AddRange(flip ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 } : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });   // a,b,c,d = bottom-left, bottom-right, top-right, top-left seen from outside
        }
        public void Tri(string k, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
        { var e = Get(k); int i = e.v.Count; e.v.AddRange(new[] { a, b, c }); e.uv.AddRange(new[] { ua, ub, uc }); e.t.AddRange(new[] { i, i + 2, i + 1 }); }
        // axis box (centre, size, rotation), UV in metres / uvm
        public void Box(string k, Vector3 c, Vector3 s, Quaternion r, float uvm = 1f)
        {
            flip = true; try {
            Vector3 h = s * 0.5f;
            Vector3 Q(float x, float y, float z) => c + r * new Vector3(x * h.x, y * h.y, z * h.z);
            Quad(k, Q(-1, -1, 1), Q(1, -1, 1), Q(1, 1, 1), Q(-1, 1, 1), new Vector2(0, 0), new Vector2(s.x / uvm, 0), new Vector2(s.x / uvm, s.y / uvm), new Vector2(0, s.y / uvm));      // +z
            Quad(k, Q(1, -1, -1), Q(-1, -1, -1), Q(-1, 1, -1), Q(1, 1, -1), new Vector2(0, 0), new Vector2(s.x / uvm, 0), new Vector2(s.x / uvm, s.y / uvm), new Vector2(0, s.y / uvm)); // -z
            Quad(k, Q(1, -1, 1), Q(1, -1, -1), Q(1, 1, -1), Q(1, 1, 1), new Vector2(0, 0), new Vector2(s.z / uvm, 0), new Vector2(s.z / uvm, s.y / uvm), new Vector2(0, s.y / uvm));      // +x
            Quad(k, Q(-1, -1, -1), Q(-1, -1, 1), Q(-1, 1, 1), Q(-1, 1, -1), new Vector2(0, 0), new Vector2(s.z / uvm, 0), new Vector2(s.z / uvm, s.y / uvm), new Vector2(0, s.y / uvm)); // -x
            Quad(k, Q(-1, 1, 1), Q(1, 1, 1), Q(1, 1, -1), Q(-1, 1, -1), new Vector2(0, 0), new Vector2(s.x / uvm, 0), new Vector2(s.x / uvm, s.z / uvm), new Vector2(0, s.z / uvm));      // +y
            Quad(k, Q(-1, -1, -1), Q(1, -1, -1), Q(1, -1, 1), Q(-1, -1, 1), new Vector2(0, 0), new Vector2(s.x / uvm, 0), new Vector2(s.x / uvm, s.z / uvm), new Vector2(0, s.z / uvm)); // -y
            } finally { flip = false; }
        }
        public Dictionary<string, Mesh> Build(string name)
        {
            var o = new Dictionary<string, Mesh>();
            foreach (var kv in p)
            {
                var m = new Mesh { name = name + "_" + kv.Key };
                m.SetVertices(kv.Value.v); m.SetUVs(0, kv.Value.uv); m.SetTriangles(kv.Value.t, 0);
                m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
                o[kv.Key] = m;
            }
            return o;
        }
    }

    // face 0 = front (+z), 1 = back (-z), 2 = +x side, 3 = -x side; x along the face measured from its centre, left→right seen from outside
    public static Dictionary<string, Mesh> B12HouseMesh(int vi)
    {
        var V = B12Vars[vi]; float W = V.W, D = V.D, H = B12WallH, tp = Mathf.Tan(B12Pitch * Mathf.Deg2Rad);
        const float U = 3.8f, rev = 0.16f, glassIn = 0.09f, doorIn = 0.06f, barIn = 0.03f;
        var mb = new B12MB();
        float ridge = H + D / 2f * tp;
        for (int f = 0; f < 4; f++)
        {
            float fw = f < 2 ? W : D;
            // frame of the face: origin at its bottom-centre, r = right seen from outside, n = outward normal
            Vector3 o, r, n;
            switch (f) { case 0: o = new Vector3(0, 0, D / 2f); r = Vector3.left; n = Vector3.forward; break;
                         case 1: o = new Vector3(0, 0, -D / 2f); r = Vector3.right; n = Vector3.back; break;
                         case 2: o = new Vector3(W / 2f, 0, 0); r = Vector3.forward; n = Vector3.right; break;
                         default: o = new Vector3(-W / 2f, 0, 0); r = Vector3.back; n = Vector3.left; break; }
            float uo = f * 2.3f;   // UV offset per face so faces do not repeat the same grime
            Vector3 Pt(float x, float y, float d = 0f) => o + r * x + Vector3.up * y - n * d;
            Vector2 Uv(float x, float y) => new Vector2((x + uo) / U, y / U);
            void Rect(float x0, float x1, float y0, float y1) { if (x1 - x0 < 1e-3f || y1 - y0 < 1e-3f) return; mb.Quad("wall", Pt(x0, y0), Pt(x1, y0), Pt(x1, y1), Pt(x0, y1), Uv(x0, y0), Uv(x1, y0), Uv(x1, y1), Uv(x0, y1)); }
            var ops = V.open.Where(q => q.face == f).OrderBy(q => q.x).ToList();
            float cx = -fw / 2f;
            foreach (var q in ops)
            {
                float x0 = q.x - q.w / 2f, x1 = q.x + q.w / 2f, y0 = q.y0, y1 = q.y0 + q.h;
                Rect(cx, x0, 0, H); Rect(x0, x1, 0, y0); Rect(x0, x1, y1, H); cx = x1;
                // reveals (plaster) — left, right, head, sill
                mb.Quad("wall", Pt(x0, y0), Pt(x0, y0, rev), Pt(x0, y1, rev), Pt(x0, y1), Uv(0, y0), Uv(rev, y0), Uv(rev, y1), Uv(0, y1));
                mb.Quad("wall", Pt(x1, y0, rev), Pt(x1, y0), Pt(x1, y1), Pt(x1, y1, rev), Uv(0, y0), Uv(rev, y0), Uv(rev, y1), Uv(0, y1));
                mb.Quad("wall", Pt(x0, y1), Pt(x0, y1, rev), Pt(x1, y1, rev), Pt(x1, y1), Uv(x0, 2.6f), Uv(x0, 2.6f + rev), Uv(x1, 2.6f + rev), Uv(x1, 2.6f));
                var fr = Quaternion.LookRotation(n);
                if (q.door)
                {
                    // steel door leaf recessed, uv 0..1 over the leaf; handle; concrete step in front
                    mb.Quad("door", Pt(x0, 0.02f, doorIn), Pt(x1, 0.02f, doorIn), Pt(x1, y1, doorIn), Pt(x0, y1, doorIn), new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
                    mb.Box("trim", Pt(x1 - 0.1f, 1.0f, doorIn - 0.03f), new Vector3(0.03f, 0.16f, 0.05f), fr);
                    mb.Box("plinth", Pt(q.x, 0.09f, -0.35f), new Vector3(q.w + 0.5f, 0.18f, 0.7f), fr, 1f);
                }
                else
                {
                    mb.Quad("wall", Pt(x1, y0), Pt(x1, y0, rev), Pt(x0, y0, rev), Pt(x0, y0), Uv(x1, 0.5f), Uv(x1, 0.5f + rev), Uv(x0, 0.5f + rev), Uv(x0, 0.5f));
                    mb.Quad("glass", Pt(x0, y0, glassIn), Pt(x1, y0, glassIn), Pt(x1, y1, glassIn), Pt(x0, y1, glassIn), new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
                    // steel window frame: outer frame, a mullion on wide windows, a transom at 2/3 height
                    const float fb = 0.045f, fd = 0.04f; float fz = glassIn - fd / 2f;
                    mb.Box("trim", Pt(q.x, y0 + fb / 2f, fz), new Vector3(q.w, fb, fd), fr); mb.Box("trim", Pt(q.x, y1 - fb / 2f, fz), new Vector3(q.w, fb, fd), fr);
                    mb.Box("trim", Pt(x0 + fb / 2f, (y0 + y1) / 2f, fz), new Vector3(fb, q.h, fd), fr); mb.Box("trim", Pt(x1 - fb / 2f, (y0 + y1) / 2f, fz), new Vector3(fb, q.h, fd), fr);
                    if (q.w > 1.2f) mb.Box("trim", Pt(q.x, (y0 + y1) / 2f, fz), new Vector3(0.035f, q.h, fd), fr);
                    if (q.h > 0.8f) mb.Box("trim", Pt(q.x, y0 + q.h * 0.68f, fz), new Vector3(q.w, 0.035f, fd), fr);
                    // concrete sill, proud of the face
                    mb.Box("plinth", Pt(q.x, y0 - 0.03f, -0.03f), new Vector3(q.w + 0.12f, 0.06f, rev + 0.06f), fr);
                    // burglar bars inside the reveal (flush with the opening, 3 cm in from the face)
                    float bx = q.w - 0.06f; int nb = Mathf.Max(3, Mathf.RoundToInt(bx / 0.13f));
                    for (int k = 1; k < nb; k++) mb.Box("bars", Pt(x0 + 0.03f + bx * k / nb, (y0 + y1) / 2f, barIn), new Vector3(0.016f, q.h - 0.02f, 0.016f), fr);
                    foreach (float yy in new[] { y0 + q.h * 0.33f, y0 + q.h * 0.66f }) mb.Box("bars", Pt(q.x, yy, barIn), new Vector3(q.w - 0.02f, 0.03f, 0.008f), fr);
                    // diamond flourish across the middle bay (the common Harare pattern)
                    mb.Box("bars", Pt(q.x, (y0 + y1) / 2f, barIn), new Vector3(0.012f, q.h * 0.42f, 0.012f), fr * Quaternion.Euler(0, 0, 35f));
                    mb.Box("bars", Pt(q.x, (y0 + y1) / 2f, barIn), new Vector3(0.012f, q.h * 0.42f, 0.012f), fr * Quaternion.Euler(0, 0, -35f));
                }
            }
            Rect(cx, fw / 2f, 0, H);
            // gable triangle on the side walls (ridge runs along x)
            if (f >= 2) mb.Tri("wall", Pt(-D / 2f, H), Pt(D / 2f, H), Pt(0, ridge), Uv(-D / 2f, H), Uv(D / 2f, H), Uv(0, ridge));
            // plinth band: 0.35 m, 3 cm proud, cut at door openings
            float px = -fw / 2f - 0.03f;
            var fr2 = Quaternion.LookRotation(n);
            foreach (var q in ops.Where(q => q.door).Concat(new[] { new B12Open { x = fw / 2f + 0.03f, w = 0f } }))
            {
                float e = q.x - q.w / 2f; if (e - px > 0.01f) mb.Box("plinth", Pt((px + e) / 2f, 0.175f, -0.015f), new Vector3(e - px, 0.35f, 0.03f), fr2, 1f);
                px = q.x + q.w / 2f;
            }
        }
        // ---- roof: two corrugated slopes seated on the wall tops ----
        float hy = 0.03f, xe = W / 2f + B12Gable, ze = D / 2f + B12Eave, ye = H - B12Eave * tp;
        float slope = ze / Mathf.Cos(B12Pitch * Mathf.Deg2Rad);
        const float RU = 3.04f;
        foreach (int s in new[] { 1, -1 })
        {
            // underside plane: (z = s·D/2, y = H) → ridge (0, ridge); sheet from the eave (z = s·ze) up to the ridge
            Vector3 eL = new Vector3(-xe, ye, s * ze), eR = new Vector3(xe, ye, s * ze), rL = new Vector3(-xe, ridge, 0), rR = new Vector3(xe, ridge, 0);
            Vector3 up = Vector3.Cross(eR - eL, rL - eL).normalized; if (up.y < 0) up = -up; Vector3 t = up * hy;
            Vector2 a = new Vector2(-xe / RU, 0), b = new Vector2(xe / RU, 0), c = new Vector2(xe / RU, slope / RU), d = new Vector2(-xe / RU, slope / RU);
            if (s < 0) { mb.Quad("roof", eL + t, eR + t, rR + t, rL + t, a, b, c, d); mb.Quad("roof", eR, eL, rL, rR, a, b, c, d); }
            else { mb.Quad("roof", eR + t, eL + t, rL + t, rR + t, a, b, c, d); mb.Quad("roof", eL, eR, rR, rL, a, b, c, d); }
            // fascia board under the eave edge
            mb.Box("trim", new Vector3(0, ye - 0.08f, s * (ze - 0.02f)), new Vector3(2f * xe, 0.17f, 0.025f), Quaternion.identity);
            // barge boards along the gable ends
            foreach (int gx in new[] { -1, 1 })
            {
                Vector3 m0 = new Vector3(gx * (xe - 0.015f), (ye + ridge) / 2f - 0.07f, s * ze / 2f);
                mb.Box("trim", m0, new Vector3(0.025f, 0.15f, slope), Quaternion.Euler(s * B12Pitch, 0, 0));
            }
        }
        // galvanised ridge cap (in the roof part)
        foreach (int s in new[] { 1, -1 })
        {
            Vector3 a0 = new Vector3(-xe, ridge + 0.045f, 0), a1 = new Vector3(xe, ridge + 0.045f, 0);
            Vector3 b0 = new Vector3(-xe, ridge + 0.045f - 0.16f * tp, s * 0.16f), b1 = new Vector3(xe, ridge + 0.045f - 0.16f * tp, s * 0.16f);
            if (s < 0) mb.Quad("roof", b0, b1, a1, a0, new Vector2(0.02f, 0.97f), new Vector2(0.4f, 0.97f), new Vector2(0.4f, 0.99f), new Vector2(0.02f, 0.99f));
            else mb.Quad("roof", b1, b0, a0, a1, new Vector2(0.02f, 0.97f), new Vector2(0.4f, 0.97f), new Vector2(0.4f, 0.99f), new Vector2(0.02f, 0.99f));
        }
        return mb.Build("B12House" + vi);
    }

    // periodic value noise (tiles over w × h pixels), cells = noise cells across the tile
    static float B12PN(float x, float y, int w, int h, int cells, int seed)
    {
        float fx = x / w * cells, fy = y / h * cells; int ix = Mathf.FloorToInt(fx), iy = Mathf.FloorToInt(fy);
        float tx = fx - ix, ty = fy - iy; tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
        float Hh(int a, int b) { a = ((a % cells) + cells) % cells; b = ((b % cells) + cells) % cells; uint q = (uint)(a * 73856093 ^ b * 19349663 ^ seed * 83492791); q ^= q >> 13; q *= 0x5bd1e995; q ^= q >> 15; return (q & 0xffff) / 65535f; }
        return Mathf.Lerp(Mathf.Lerp(Hh(ix, iy), Hh(ix + 1, iy), tx), Mathf.Lerp(Hh(ix, iy + 1), Hh(ix + 1, iy + 1), tx), ty);
    }
    static float B12FBM(float x, float y, int w, int h, int cells, int seed) =>
        B12PN(x, y, w, h, cells, seed) * 0.55f + B12PN(x, y, w, h, cells * 2, seed + 1) * 0.28f + B12PN(x, y, w, h, cells * 4, seed + 2) * 0.17f;

    // linear normal map from a height function (AG-packed for URP UnpackNormal: r = 1, g = y, a = x)
    static Texture2D B12NormalTex(string name, int w, int h, System.Func<int, int, Vector3> nf)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = name };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var n = nf(x, y).normalized; px[y * w + x] = new Color(1f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, n.x * 0.5f + 0.5f); }
        t.SetPixels(px); t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 8; t.Apply(true);
        string path = $"{gen}/{name}.asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(t, path);
        return t;
    }
    static Texture2D B12Tex(string name, int w, int h, System.Func<int, int, Color> f)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x, y);
        t.SetPixels(px); t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 8; t.Apply(true);
        string path = $"{gen}/{name}.asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(t, path);
        return t;
    }
    // corrugated sheet: 1024 px = 3.04 m both ways (40 corrugations of 76 mm across u); sheet laps every 0.76 m, purlin nail rows every ~0.9 m
    static Color B12Corr(int x, int y, bool rust, int seed)
    {
        const int N = 1024; float ph = x / 25.6f * Mathf.PI * 2f;
        float shade = 0.9f + 0.1f * Mathf.Cos(ph);                                   // baked crest/valley shading
        float big = B12FBM(x, y, N, N, 6, seed), fine = B12PN(x, y, N, N, 64, seed + 7);
        float streak = B12FBM(x * 6f % N, y * 0.25f, N, N, 8, seed + 3);              // rust runs down the slope (v)
        bool lap = (x % 256) < 3;                                                      // sheet side lap
        float nailRow = Mathf.Abs(((y + 40) % 300) - 150) < 3 && Mathf.Cos(ph) > 0.85f && (x % 128) < 26 ? 1f : 0f;
        Color galv = Color.Lerp(new Color(0.56f, 0.58f, 0.58f), new Color(0.42f, 0.44f, 0.44f), big);
        galv = Color.Lerp(galv, new Color(0.70f, 0.71f, 0.69f), Mathf.Clamp01((fine - 0.7f) * 2f));   // spangle / white rust
        Color rst = Color.Lerp(new Color(0.36f, 0.22f, 0.14f), new Color(0.24f, 0.15f, 0.10f), big);
        rst = Color.Lerp(rst, new Color(0.50f, 0.29f, 0.15f), Mathf.Clamp01((fine - 0.6f) * 1.4f));
        rst = Color.Lerp(rst, galv * 0.85f, Mathf.Clamp01((0.35f - big) * 2.5f));   // galvanised still showing through
        float rustAmt = rust ? Mathf.Clamp01(0.7f + (streak - 0.5f) * 1.4f) : Mathf.Clamp01((streak - 0.58f) * 2.2f) * 0.85f + nailRow * 0.6f;
        Color c = Color.Lerp(galv, rst, rustAmt);
        if (lap) c *= 0.72f;
        if (nailRow > 0) c *= 0.8f;
        c *= shade; c.a = 1f; return c;
    }
    static Vector3 B12CorrN(int x, int y)
    {
        float ph = x / 25.6f * Mathf.PI * 2f;
        float dh = 0.009f * (Mathf.PI * 2f / 0.076f) * Mathf.Sin(ph);                // d(height)/d(u metres), 18 mm deep profile
        bool lap = (x % 256) < 3;
        return new Vector3(lap ? -0.3f : dh * 0.8f, 0f, 1f);
    }
    // plaster: 256 px = 3.8 m; near-white render (tinted by the material), peeling patches showing grey cement,
    // rain streaks below the wall top (v ≈ 0.76) and a splash/dirt band up to ~0.5 m
    static Color B12Plaster(int x, int y, int seed, bool brick, bool foot = true)
    {
        const int N = 256; float v = y / (float)N;
        float big = B12FBM(x, y, N, N, 5, seed), fine = B12PN(x, y, N, N, 48, seed + 5);
        Color c;
        if (brick)
        {
            // common brick, 230 × 76 mm courses (~16 × 5.4 px), stretcher bond, grey mortar
            int row = Mathf.FloorToInt(y / 5.4f); float bxp = (x + (row % 2) * 8f) % 16f; float byp = y % 5.4f;
            bool mortar = bxp < 1.2f || byp < 1.0f;
            float bv = B12PN(Mathf.Floor((x + (row % 2) * 8f) / 16f) * 16f, row * 5.4f, N, N, 32, seed + 9);
            c = mortar ? new Color(0.40f, 0.38f, 0.35f) : Color.Lerp(new Color(0.46f, 0.25f, 0.17f), new Color(0.33f, 0.19f, 0.14f), bv);
            c *= 0.9f + fine * 0.15f;
        }
        else
        {
            c = Color.Lerp(new Color(0.72f, 0.71f, 0.69f), new Color(0.63f, 0.62f, 0.60f), big) * (0.94f + fine * 0.1f);
            float peel = B12FBM(x, y, N, N, 9, seed + 11);
            float pf = B12PN(x, y, N, N, 40, seed + 17);
            if (peel > 0.62f && v > 0.1f) c = Color.Lerp(c, new Color(0.62f, 0.62f, 0.62f), Mathf.Clamp01((peel - 0.62f) * 6f) * (0.35f + pf * 0.4f));   // faded/peeled to cement
        }
        float streak = B12FBM(x * 3f % N, y * 0.2f, N, N, 10, seed + 13);
        float run = v < 0.72f && v > 0.13f ? Mathf.Clamp01((streak - 0.55f) * 3f) * Mathf.Clamp01((0.72f - v) * 3f) * 0.22f : 0f;
        float footA = foot ? Mathf.Clamp01(1f - v / 0.13f) : 0f; footA = footA * footA * (0.6f + big * 0.5f);
        c = Color.Lerp(c, c * new Color(0.55f, 0.47f, 0.40f), Mathf.Clamp01(footA * 0.85f + run));
        c.a = 1f; return c;
    }


    // B12 (A082): vendor/market parasol canopy — 8 ribs, fabric sagging between them, scalloped rim, two-sided; u = 1 stripe repeat per panel
    public static Mesh B12Canopy()
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        const int ribs = 8, sub = 6, rings = 4; const float R = 0.5f, h = 0.22f, sag = 0.035f;
        for (int r = 0; r <= rings; r++)
            for (int a = 0; a <= ribs * sub; a++)
            {
                float tt = r / (float)rings, fr = (a % sub) / (float)sub, ang = a / (float)(ribs * sub) * Mathf.PI * 2f;
                float sc = Mathf.Sin(fr * Mathf.PI);
                float rad = R * tt * (1f - 0.07f * sc * tt * tt);
                float y = h * (1f - tt) - sag * sc * Mathf.Sin(tt * Mathf.PI * 0.9f) - 0.02f * sc * tt * tt;
                v.Add(new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad)); uv.Add(new Vector2(a / (float)sub, tt));
            }
        int W = ribs * sub + 1, nv = v.Count;
        for (int r = 0; r < rings; r++) for (int a = 0; a < ribs * sub; a++)
        { int i0 = r * W + a, i1 = i0 + 1, i2 = i0 + W, i3 = i2 + 1; t.AddRange(new[] { i0, i1, i2, i1, i3, i2 }); }
        // underside (reversed)
        for (int i = 0; i < nv; i++) { v.Add(v[i] - Vector3.up * 0.004f); uv.Add(uv[i]); }
        int tc = t.Count; for (int i = 0; i < tc; i += 3) t.AddRange(new[] { t[i] + nv, t[i + 2] + nv, t[i + 1] + nv });
        var m = new Mesh { name = "B12Canopy" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); return m;
    }
    // B12 (A080): Mbare Musika shed — two corrugated slopes over L × 2·half, rise at the ridge, UV metres / 3.04 (76 mm corrugation)
    public static Mesh B12ShedRoof(float L, float half, float rise)
    {
        var mb = new B12MB(); float slope = Mathf.Sqrt(half * half + rise * rise); const float RU = 3.04f;
        foreach (int s in new[] { 1, -1 })
        {
            Vector3 eL = new Vector3(-L / 2f, 0, s * half), eR = new Vector3(L / 2f, 0, s * half), rL = new Vector3(-L / 2f, rise, 0), rR = new Vector3(L / 2f, rise, 0), tk = Vector3.up * 0.03f;
            Vector2 a = new Vector2(-L / 2f / RU, 0), b = new Vector2(L / 2f / RU, 0), c = new Vector2(L / 2f / RU, slope / RU), d = new Vector2(-L / 2f / RU, slope / RU);
            if (s < 0) { mb.Quad("roof", eL + tk, eR + tk, rR + tk, rL + tk, a, b, c, d); mb.Quad("roof", eR, eL, rL, rR, a, b, c, d); }
            else { mb.Quad("roof", eR + tk, eL + tk, rL + tk, rR + tk, a, b, c, d); mb.Quad("roof", eL, eR, rR, rL, a, b, c, d); }
        }
        return mb.Build("B12ShedRoof")["roof"];
    }


    // B12 (A078): Mbare council flats — 4-storey gallery-access block (open walkways with solid parapets on the road face,
    // doors + windows off the walkway, an end stair tower, flat roof with parapet). Road face = -z (Flats() convention).
    // Parts: wall (plaster, real openings + reveals), gal (gallery parapets, painted), slab (cement: gallery slabs, columns,
    // plinth, sills, roof coping), trim (steel frames), glass, door. UV metres / 3.8.
    public const float B12FW = 34f, B12FD = 11f, B12FH = 3.0f; public const int B12FFloors = 4;
    public static Dictionary<string, Mesh> B12FlatsMesh()
    {
        float W = B12FW, D = B12FD, FH = B12FH, H = FH * B12FFloors + 0.6f; const float U = 3.8f, rev = 0.18f, gd = 1.7f;
        var mb = new B12MB();
        int bays = 9; float bw = W / bays;
        for (int f = 0; f < 4; f++)
        {
            float fw = f < 2 ? W : D;
            Vector3 o, r, n;
            switch (f) { case 0: o = new Vector3(0, 0, -D / 2f); r = Vector3.right; n = Vector3.back; break;      // road face
                         case 1: o = new Vector3(0, 0, D / 2f); r = Vector3.left; n = Vector3.forward; break;
                         case 2: o = new Vector3(W / 2f, 0, 0); r = Vector3.forward; n = Vector3.right; break;
                         default: o = new Vector3(-W / 2f, 0, 0); r = Vector3.back; n = Vector3.left; break; }
            Vector3 Pt(float x, float y, float d = 0f) => o + r * x + Vector3.up * y - n * d;
            float uo = f * 1.7f; Vector2 Uv(float x, float y) => new Vector2((x + uo) / U, y / U);
            var ops = new List<B12Open>();
            for (int fl = 0; fl < B12FFloors; fl++)
            {
                float y = fl * FH + 0.15f;
                if (f == 0) for (int b = 0; b < bays; b++) { float cx = -W / 2f + (b + 0.5f) * bw; ops.Add(new B12Open { x = cx - 0.95f, w = 0.9f, y0 = y, h = 2.05f, door = true }); ops.Add(new B12Open { x = cx + 0.75f, w = 1.3f, y0 = y + 0.95f, h = 1.1f }); }
                else if (f == 1) for (int b = 0; b < bays; b++) { float cx = -W / 2f + (b + 0.5f) * bw; ops.Add(new B12Open { x = cx - 0.7f, w = 1.3f, y0 = y + 0.95f, h = 1.1f }); ops.Add(new B12Open { x = cx + 1.0f, w = 0.6f, y0 = y + 1.45f, h = 0.6f }); }
                else ops.Add(new B12Open { x = 0.8f, w = 1.0f, y0 = y + 0.95f, h = 1.1f });
            }
            // wall pieces: vertical strips between all opening edges, each split round the openings it contains
            var xs = new List<float> { -fw / 2f, fw / 2f }; foreach (var q in ops) { xs.Add(q.x - q.w / 2f); xs.Add(q.x + q.w / 2f); }
            xs = xs.Distinct().OrderBy(x => x).ToList();
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                float xa = xs[i], xb = xs[i + 1]; if (xb - xa < 1e-3f) continue; float xm = (xa + xb) / 2f, yc = 0f;
                foreach (var q in ops.Where(q => Mathf.Abs(q.x - xm) < q.w / 2f).OrderBy(q => q.y0))
                { if (q.y0 > yc) mb.Quad("wall", Pt(xa, yc), Pt(xb, yc), Pt(xb, q.y0), Pt(xa, q.y0), Uv(xa, yc), Uv(xb, yc), Uv(xb, q.y0), Uv(xa, q.y0)); yc = q.y0 + q.h; }
                if (H > yc) mb.Quad("wall", Pt(xa, yc), Pt(xb, yc), Pt(xb, H), Pt(xa, H), Uv(xa, yc), Uv(xb, yc), Uv(xb, H), Uv(xa, H));
            }
            var fr = Quaternion.LookRotation(n);
            foreach (var q in ops)
            {
                float x0 = q.x - q.w / 2f, x1 = q.x + q.w / 2f, y0 = q.y0, y1 = q.y0 + q.h;
                mb.Quad("wall", Pt(x0, y0), Pt(x0, y0, rev), Pt(x0, y1, rev), Pt(x0, y1), Uv(0, y0), Uv(rev, y0), Uv(rev, y1), Uv(0, y1));
                mb.Quad("wall", Pt(x1, y0, rev), Pt(x1, y0), Pt(x1, y1), Pt(x1, y1, rev), Uv(0, y0), Uv(rev, y0), Uv(rev, y1), Uv(0, y1));
                mb.Quad("wall", Pt(x0, y1), Pt(x0, y1, rev), Pt(x1, y1, rev), Pt(x1, y1), Uv(x0, 2.6f), Uv(x0, 2.6f + rev), Uv(x1, 2.6f + rev), Uv(x1, 2.6f));
                if (q.door) { mb.Quad("door", Pt(x0, y0 + 0.01f, 0.07f), Pt(x1, y0 + 0.01f, 0.07f), Pt(x1, y1, 0.07f), Pt(x0, y1, 0.07f), new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1)); continue; }
                mb.Quad("wall", Pt(x1, y0), Pt(x1, y0, rev), Pt(x0, y0, rev), Pt(x0, y0), Uv(x1, 0.5f), Uv(x1, 0.5f + rev), Uv(x0, 0.5f + rev), Uv(x0, 0.5f));
                mb.Quad("glass", Pt(x0, y0, 0.1f), Pt(x1, y0, 0.1f), Pt(x1, y1, 0.1f), Pt(x0, y1, 0.1f), new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
                const float fb = 0.045f, fd = 0.04f; float fz = 0.08f;
                mb.Box("trim", Pt(q.x, y0 + fb / 2f, fz), new Vector3(q.w, fb, fd), fr); mb.Box("trim", Pt(q.x, y1 - fb / 2f, fz), new Vector3(q.w, fb, fd), fr);
                mb.Box("trim", Pt(x0 + fb / 2f, (y0 + y1) / 2f, fz), new Vector3(fb, q.h, fd), fr); mb.Box("trim", Pt(x1 - fb / 2f, (y0 + y1) / 2f, fz), new Vector3(fb, q.h, fd), fr);
                if (q.w > 1.2f) mb.Box("trim", Pt(q.x, (y0 + y1) / 2f, fz), new Vector3(0.035f, q.h, fd), fr);
                if (q.h > 0.8f) mb.Box("trim", Pt(q.x, y0 + q.h * 0.68f, fz), new Vector3(q.w, 0.035f, fd), fr);
                mb.Box("slab", Pt(q.x, y0 - 0.03f, -0.03f), new Vector3(q.w + 0.12f, 0.06f, rev + 0.06f), fr, 3.8f);
            }
            mb.Box("slab", Pt(0, 0.2f, -0.02f), new Vector3(fw + 0.08f, 0.4f, 0.04f), fr, 3.8f);   // plinth
        }
        // roof: slab + parapet coping
        mb.Quad("slab", new Vector3(-W / 2f, H - 0.5f, D / 2f), new Vector3(W / 2f, H - 0.5f, D / 2f), new Vector3(W / 2f, H - 0.5f, -D / 2f), new Vector3(-W / 2f, H - 0.5f, -D / 2f), new Vector2(0, 0), new Vector2(W / U, 0), new Vector2(W / U, D / U), new Vector2(0, D / U));
        mb.Box("slab", new Vector3(0, H + 0.04f, -D / 2f + 0.1f), new Vector3(W + 0.1f, 0.08f, 0.3f), Quaternion.identity, 3.8f);
        mb.Box("slab", new Vector3(0, H + 0.04f, D / 2f - 0.1f), new Vector3(W + 0.1f, 0.08f, 0.3f), Quaternion.identity, 3.8f);
        foreach (int sx in new[] { -1, 1 }) mb.Box("slab", new Vector3(sx * (W / 2f - 0.1f), H + 0.04f, 0), new Vector3(0.3f, 0.08f, D), Quaternion.identity, 3.8f);
        // galleries on the road face (floors 1..3): slab, solid parapet, columns at every bay line; ground floor gets a canopy-free walkway slab
        for (int fl = 0; fl < B12FFloors; fl++)
        {
            float y = fl * FH + 0.15f, zc = -D / 2f - gd / 2f;
            if (fl == 0) { mb.Box("slab", new Vector3(0, 0.08f, zc), new Vector3(W, 0.16f, gd), Quaternion.identity, 3.8f); continue; }
            mb.Box("slab", new Vector3(0, y - 0.1f, zc), new Vector3(W + 0.2f, 0.2f, gd + 0.1f), Quaternion.identity, 3.8f);
            mb.Box("gal", new Vector3(0, y + 0.5f, -D / 2f - gd), new Vector3(W + 0.2f, 1.0f, 0.12f), Quaternion.identity, 3.8f);
            mb.Box("slab", new Vector3(0, y + 1.04f, -D / 2f - gd), new Vector3(W + 0.3f, 0.08f, 0.2f), Quaternion.identity, 3.8f);
        }
        for (int b = 0; b <= bays; b++) mb.Box("slab", new Vector3(-W / 2f + b * bw, (FH * 3 + 0.15f) / 2f, -D / 2f - gd + 0.15f), new Vector3(0.25f, FH * 3 + 0.15f, 0.25f), Quaternion.identity, 3.8f);
        // stair tower at +x: open-sided concrete frame with breeze-block screen walls, runs 1.2 m above the roof
        float th = H + 1.2f, tx = W / 2f + 1.9f;
        mb.Box("gal", new Vector3(tx, th / 2f, -1.6f), new Vector3(3.8f, th, 0.2f), Quaternion.identity, 3.8f);
        mb.Box("gal", new Vector3(tx, th / 2f, 1.6f), new Vector3(3.8f, th, 0.2f), Quaternion.identity, 3.8f);
        mb.Box("wall", new Vector3(tx + 1.8f, th / 2f, 0), new Vector3(0.2f, th, 3.4f), Quaternion.identity, 3.8f);
        mb.Box("slab", new Vector3(tx, th + 0.06f, 0), new Vector3(4.0f, 0.12f, 3.6f), Quaternion.identity, 3.8f);
        for (int fl = 1; fl < B12FFloors; fl++) mb.Box("slab", new Vector3(tx, fl * FH, 0.6f), new Vector3(3.6f, 0.16f, 1.8f), Quaternion.identity, 3.8f);
        for (int fl = 0; fl < B12FFloors * 2; fl++) mb.Box("slab", new Vector3(tx - 0.3f, fl * FH / 2f + FH / 4f, -0.7f), new Vector3(2.6f, 0.14f, 1.2f), Quaternion.Euler(0, 0, fl % 2 == 0 ? 28f : -28f), 3.8f);
        return mb.Build("B12Flats");
    }

    static void MbCount(string sector, string kind, int k = 1)
    {
        if (!mbCounts.TryGetValue(sector, out var d)) mbCounts[sector] = d = new Dictionary<string, int>();
        d[kind] = (d.TryGetValue(kind, out var v) ? v : 0) + k;
    }

    static MbGroup MbBegin(string sector, string name, bool shadows = true, bool exempt = false)
    {
        var g = mbGroups.FirstOrDefault(x => x.name == name && x.sector == sector);
        if (g == null) { g = new MbGroup { name = name, sector = sector, shadows = shadows, exempt = exempt }; mbGroups.Add(g); }
        mbCur = g; return g;
    }

    static void P(Material m, Mesh mesh, Vector3 pos, Vector3 scale, Quaternion? rot = null)
    {
        if (!mbCur.parts.TryGetValue(m, out var l)) mbCur.parts[m] = l = new List<CombineInstance>();
        l.Add(new CombineInstance { mesh = mesh, transform = mbM * Matrix4x4.TRS(pos, rot ?? Quaternion.identity, scale) });
    }

    // ---- Phase 2/3: model copies merged into the current MbGroup (one renderer per group, not one per copy) ----
    static readonly Dictionary<string, (Mesh[] subs, Material[] mats, Bounds b)> instParts = new Dictionary<string, (Mesh[] subs, Material[] mats, Bounds b)>();
    static bool InstParts(string key, Color[] paints, out Mesh[] subs, out Material[] mats, out Bounds b)
    {
        string ck = key + (paints == null ? "" : string.Join(",", paints.Select(c => ColorUtility.ToHtmlStringRGB(c))));
        if (instParts.TryGetValue(ck, out var e)) { subs = e.subs; mats = e.mats; b = e.b; return true; }
        subs = null; mats = null; b = default;
        if (!UseModel(key)) return false;
        var go = SceneryAssets.Place(key, Vector3.zero, 0f, 1f, null, paints);
        if (!go) return false;
        var lod0 = go.transform.Find("LOD0");
        var mf = lod0 ? lod0.GetComponent<MeshFilter>() : null;
        if (!mf || !mf.sharedMesh) { Object.DestroyImmediate(go); return false; }
        var src = mf.sharedMesh; mats = lod0.GetComponent<MeshRenderer>().sharedMaterials; b = src.bounds;
        var v = src.vertices; var nr = src.normals; var tg = src.tangents; var uv = src.uv;
        subs = new Mesh[src.subMeshCount];
        for (int s = 0; s < src.subMeshCount; s++)
        {
            var tri = src.GetTriangles(s); var map = new Dictionary<int, int>(); var idx = new int[tri.Length];
            var vv = new List<Vector3>(); var nn = new List<Vector3>(); var tt = new List<Vector4>(); var uu = new List<Vector2>();
            for (int i = 0; i < tri.Length; i++)
            {
                if (!map.TryGetValue(tri[i], out int k))
                {
                    k = vv.Count; map[tri[i]] = k; vv.Add(v[tri[i]]);
                    if (nr.Length == v.Length) nn.Add(nr[tri[i]]);
                    if (tg.Length == v.Length) tt.Add(tg[tri[i]]);
                    if (uv.Length == v.Length) uu.Add(uv[tri[i]]);
                }
                idx[i] = k;
            }
            var m = new Mesh { name = key + "_sub" + s, indexFormat = vv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(vv); if (nn.Count == vv.Count) m.SetNormals(nn); if (tt.Count == vv.Count) m.SetTangents(tt); if (uu.Count == vv.Count) m.SetUVs(0, uu);
            m.SetTriangles(idx, 0); m.RecalculateBounds();
            subs[s] = m;
        }
        Object.DestroyImmediate(go);
        instParts[ck] = (subs, mats, b);
        return true;
    }

    // One copy of `key` at world matrix m into the current MbGroup. False when the model is not imported.
    static bool PI(string key, Matrix4x4 m, Color[] paints = null)
    {
        if (!InstParts(key, paints, out var subs, out var mats, out _)) return false;
        for (int s = 0; s < subs.Length; s++)
        {
            var mat = mats[Mathf.Min(s, mats.Length - 1)];
            if (!mbCur.parts.TryGetValue(mat, out var l)) mbCur.parts[mat] = l = new List<CombineInstance>();
            l.Add(new CombineInstance { mesh = subs[s], transform = m });
        }
        return true;
    }

    static Mesh MbLowCyl(int sides, bool cone)
    {
        var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
        for (int k = 0; k < sides; k++)
        {
            float a0 = k * Mathf.PI * 2f / sides, a1 = (k + 1) * Mathf.PI * 2f / sides;
            Vector3 p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * 0.5f, p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * 0.5f;
            int b = v.Count;
            if (cone) { v.AddRange(new[] { p0, p1, Vector3.up, Vector3.zero, p0, p1 }); t.AddRange(new[] { b, b + 2, b + 1, b + 3, b + 4, b + 5 }); uv.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.zero, Vector2.zero, Vector2.zero }); continue; }
            Vector3 d = Vector3.down * 0.5f, u = Vector3.up * 0.5f;
            v.AddRange(new[] { p0 + d, p1 + d, p0 + u, p1 + u }); uv.AddRange(new[] { new Vector2(k / (float)sides, 0), new Vector2((k + 1) / (float)sides, 0), new Vector2(k / (float)sides, 1), new Vector2((k + 1) / (float)sides, 1) });
            t.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
        }
        if (!cone)
        {
            int cu = v.Count; v.Add(Vector3.up * 0.5f); uv.Add(Vector2.zero);
            for (int k = 0; k < sides; k++) { float a = k * Mathf.PI * 2f / sides; v.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0.5f, Mathf.Sin(a) * 0.5f)); uv.Add(Vector2.zero); }
            int cd = v.Count; v.Add(Vector3.down * 0.5f); uv.Add(Vector2.zero);
            for (int k = 0; k < sides; k++) { float a = k * Mathf.PI * 2f / sides; v.Add(new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f)); uv.Add(Vector2.zero); }
            for (int k = 0; k < sides; k++)
            {
                int k1 = (k + 1) % sides;
                t.AddRange(new[] { cu, cu + 1 + k1, cu + 1 + k });
                t.AddRange(new[] { cd, cd + 1 + k, cd + 1 + k1 });
            }
        }
        var m = new Mesh { name = cone ? "MbdCone" : "MbdCyl" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    static Mesh MbLowSphere(int lon, int lat)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        for (int y = 0; y <= lat; y++) for (int x = 0; x <= lon; x++)
        {
            float th = Mathf.PI * y / lat, ph = Mathf.PI * 2f * x / lon;
            v.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)) * 0.5f);
        }
        for (int y = 0; y < lat; y++) for (int x = 0; x < lon; x++)
        {
            int a = y * (lon + 1) + x, b = a + lon + 1;
            t.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
        }
        var m = new Mesh { name = "MbdSphere" }; m.SetVertices(v); m.SetTriangles(t, 0); m.SetUVs(0, v.Select(p => new Vector2(p.x + 0.5f, p.y + 0.5f)).ToList());
        m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    static Material MbdMat(string name, Color c, Texture2D tex = null, float smooth = 0.15f)
    {
        var m = Mat(name, c, tex, Vector2.one, smooth);
        m.enableInstancing = true;
        return m;
    }

    static void MbText(Transform parent, string text, Vector3 pos, Quaternion rot, Vector2 size, Color color, float fontSize)
    {
        // T18: the TMP RectTransform's x/y were being reset to 0 (signs ended up at x = 0, y = 0, off their boards), so the
        // text now sits at the origin of a plain Transform anchor that carries the pose.
        var anchor = new GameObject("Sign " + text).transform;
        anchor.SetParent(parent); anchor.SetPositionAndRotation(pos, rot);
        var go = new GameObject("Text");
        go.transform.SetParent(anchor, false);
        var t = go.AddComponent<TMPro.TextMeshPro>();
        t.text = text; t.fontSize = fontSize; t.color = color; t.fontStyle = TMPro.FontStyles.Bold;
        t.alignment = TMPro.TextAlignmentOptions.Center; t.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        t.enableAutoSizing = true; t.fontSizeMin = 0.5f; t.fontSizeMax = fontSize;
        t.rectTransform.sizeDelta = size;
        t.rectTransform.localPosition = Vector3.zero; t.rectTransform.localRotation = Quaternion.identity;
        var r = go.GetComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
    }

    static void MbDress(List<Vector3> center, List<Vector3> tan, List<float> arc, float L,
                        System.Func<int, int, float> wallFace, System.Func<int, int, float> thick, Material concrete, Material lamp, Material rock, Material lineMat)
    {
        int n = center.Count;
        mbGroups = new List<MbGroup>(); mbCounts = new Dictionary<string, Dictionary<string, int>>(); mbM = Matrix4x4.identity;
        var tmpCube = GameObject.CreatePrimitive(PrimitiveType.Cube); mbCube = tmpCube.GetComponent<MeshFilter>().sharedMesh; Object.DestroyImmediate(tmpCube);
        mbCyl = SaveMesh(MbLowCyl(8, false), "MbdCyl"); mbCone = SaveMesh(MbLowCyl(8, true), "MbdCone"); mbSph = SaveMesh(MbLowSphere(8, 6), "MbdSphere"); mbSphS = SaveMesh(MbLowSphere(5, 3), "MbdSphereS");
        var rng = new System.Random(1896);   // Salisbury/Harare
        float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // ---------- keep-out: side-aware clearance to the outer face of the local wall ----------
        var right = tan.Select(t => Vector3.Cross(Vector3.up, t).normalized).ToArray();
        var grid = new Dictionary<(int, int), List<int>>();
        (int, int) Cell(Vector3 p) => (Mathf.FloorToInt(p.x / 25f), Mathf.FloorToInt(p.z / 25f));
        for (int i = 0; i < n; i++) { var c = Cell(center[i]); if (!grid.TryGetValue(c, out var l)) grid[c] = l = new List<int>(); l.Add(i); }
        float Clear(Vector3 p)
        {
            var c = Cell(p); float best = 999f;
            for (int dx = -2; dx <= 2; dx++) for (int dz = -2; dz <= 2; dz++)
            {
                if (!grid.TryGetValue((c.Item1 + dx, c.Item2 + dz), out var l)) continue;
                foreach (int i in l)
                {
                    Vector3 d = p - center[i]; d.y = 0;
                    int side = Vector3.Dot(d, right[i]) >= 0 ? 1 : -1;
                    float m = d.magnitude - (wallFace(i, side) + thick(i, side));
                    if (m < best) best = m;
                }
            }
            return best;
        }
        bool FitsBox(Vector3 pos, Quaternion rot, float sx, float sz)
        {
            for (int a = 0; a <= 4; a++) for (int b = 0; b <= 4; b++)
                if (Clear(pos + rot * new Vector3((a / 4f - 0.5f) * sx, 0, (b / 4f - 0.5f) * sz)) < 1.6f) return false;
            return true;
        }
        int Idx(float s) { int best = 0; float bd = float.MaxValue; for (int i = 0; i < n; i++) { float d = Mathf.Abs(arc[i] - s); d = Mathf.Min(d, L - d); if (d < bd) { bd = d; best = i; } } return best; }
        // A spot beyond the keep-out on one side at arc s; rot faces the track (local +z toward the road).
        Vector3 Spot(float s, int side, float extra, out Quaternion face)
        {
            int i = Idx(WrapL(s, L));
            face = Quaternion.LookRotation(-right[i] * side);
            return center[i] + right[i] * side * (wallFace(i, side) + thick(i, side) + 1.5f + extra);
        }
        int skipped = 0;
        // Push a footprint outward (away from the track) until it fits; false if it never does.
        bool Settle(ref Vector3 pos, Quaternion rot, float sx, float sz, Vector3 awayUnused, int tries = 6)
        {
            int nb = 0; float bd = float.MaxValue;
            for (int i = 0; i < n; i++) { Vector3 dd = pos - center[i]; dd.y = 0; if (dd.sqrMagnitude < bd) { bd = dd.sqrMagnitude; nb = i; } }
            Vector3 away = pos - center[nb]; away.y = 0; away.Normalize();
            for (int k = 0; k < tries; k++) { if (FitsBox(pos, rot, sx, sz)) return true; pos += away * 2f; }
            skipped++; return false;
        }

        // ---------- materials (Palette.Mbare + flag colours; shared, instanced) ----------
        var facadeTex = Tex("MbdFacadeTex", 96, 40, (x, y) =>
        {
            if (y >= 36) return Palette.White;                       // parapet
            int fy = y % 12, bay = x / 8, bx = x % 8;
            bool door = bay % 4 == 1;
            if (door && bx >= 2 && bx <= 5 && fy >= 1 && fy <= 9) return Palette.Mbare.Balcony;
            if (!door && bx >= 2 && bx <= 5 && fy >= 4 && fy <= 9) return Palette.Mbare.Glass;
            if (fy == 0) return Color.Lerp(Palette.White, Palette.Shadow, 0.15f);   // floor band
            return Palette.White;
        });
        var corrTex = Tex("MbdCorrTex", 16, 2, (x, y) => x % 2 == 0 ? Palette.White : Color.Lerp(Palette.White, Palette.Shadow, 0.22f), point: true);
        var flagTex = Tex("MbdFlagTex", 64, 32, (x, y) =>
        {
            float ty = 31 - y;
            float tri = 18f - Mathf.Abs(ty - 15.5f) * 1.1f;
            if (Vector2.Distance(new Vector2(x, ty), new Vector2(6.5f, 15.5f)) < 2.6f) return Palette.ZimRed;
            if (x < tri) return Palette.White;
            Color[] st = { Palette.ZimGreen, Palette.ZimYellow, Palette.ZimRed, Palette.ZimBlack, Palette.ZimRed, Palette.ZimYellow, Palette.ZimGreen };
            return st[Mathf.Clamp((int)(ty * 7f / 32f), 0, 6)];
        }, point: true);
        var mOchre = MbdMat("MbdPlasterOchre", Palette.Mbare.PlasterOchre, facadeTex);
        var mTerra = MbdMat("MbdPlasterTerracotta", Palette.Mbare.PlasterTerracotta, facadeTex);
        var mMint  = MbdMat("MbdPlasterMint", Palette.Mbare.PlasterMint, facadeTex);
        var mGalv  = MbdMat("MbdTinGalv", Palette.Mbare.TinGalv, corrTex, 0.35f);
        var mRust  = MbdMat("MbdTinRust", Palette.Mbare.TinRust, corrTex, 0.2f);
        var mBlue  = MbdMat("MbdTarpBlue", Palette.Mbare.TarpBlue);
        var mRed   = MbdMat("MbdTarpRed", Palette.Mbare.TarpRed);
        var mGreen = MbdMat("MbdTarpGreen", Palette.Mbare.TarpGreen);
        var mYel   = MbdMat("MbdZimYellow", Palette.ZimYellow);
        var mOrng  = MbdMat("MbdOrange", Palette.KenteOrange);
        var mBark  = MbdMat("MbdBark", Palette.Bark, null, 0.05f);
        var mWood  = MbdMat("MbdBalcony", Palette.Mbare.Balcony, null, 0.1f);
        var mGlass = MbdMat("MbdGlass", Palette.Mbare.Glass, null, 0.6f);
        var mWhite = MbdMat("MbdKombiWhite", Palette.Mbare.LanePaint, null, 0.45f);
        var mKBlue = MbdMat("MbdKombiBlue", Palette.Mbare.KombiBlue, null, 0.45f);
        var mBlack = MbdMat("MbdBlack", Palette.Mbare.Tyre, null, 0.2f);
        var mJac   = MbdMat("MbdJacaranda", Palette.Mbare.Jacaranda, null, 0.05f);
        var mJacL  = MbdMat("MbdJacarandaLight", Palette.Mbare.JacarandaLight, null, 0.05f);
        var mFlam  = MbdMat("MbdFlamboyant", Palette.FlameRed, null, 0.05f);
        var mFlag  = MbdMat("MbdFlag", Palette.White, flagTex, 0.2f);
        var mSkin1 = MbdMat("MbdSkin1", Palette.Mbare.Skin1, null, 0.3f);
        var mSkin2 = MbdMat("MbdSkin2", Palette.Mbare.Skin2, null, 0.3f);
        var mZGreen= MbdMat("MbdZimGreen", Palette.ZimGreen);
        Material[] tarps = { mBlue, mRed, mGreen, mYel };
        Material[] shirts = { mZGreen, mYel, mRed, mBlue, mWhite, mOrng, mGreen };
        Material[] plasters = { mOchre, mTerra, mMint };
        Material[] produce = { mRed, mOrng, mGreen, mYel };
        var root = new GameObject("Dressing").transform;
        var signs = new GameObject("Signs").transform; signs.SetParent(root);
        var models = new GameObject("Models").transform; models.SetParent(root);
        int modelViol = 0, modelCount = 0; string firstModelViol = "";
        // keep-out for placed models (separate renderers, not in the merged groups): vertices below `below` m
        void ModelCheck(GameObject go, float below)
        {
            int v = SceneryAssets.KeepOutViolations(go, Clear, below);
            if (v > 0) { modelViol += v; if (firstModelViol == "") firstModelViol = $"{go.name} ({go.transform.position.x:F1},{go.transform.position.z:F1})"; }
        }
        // place a model at the current recipe matrix mbM (+ local offset), yaw = recipe yaw + yawOff
        GameObject M(string key, Vector3 local, float yawOff = 0f, float scale = 1f, Color[] paints = null, float below = 4.5f)
        {
            var go = SceneryAssets.Place(key, mbM.MultiplyPoint3x4(local), mbM.rotation.eulerAngles.y + yawOff, scale, models, paints);
            if (go) { modelCount++; ModelCheck(go, below); }
            return go;
        }
        Color Livery() { double r = rng.NextDouble(); return r < 0.6 ? Palette.Mbare.LanePaint : r < 0.75 ? Palette.Mbare.KombiBlue : r < 0.85 ? Palette.Mbare.TarpGreen : r < 0.95 ? Palette.ZimYellow : Palette.Mbare.TarpRed; }
        Color[] wallCols = { Palette.Mbare.PlasterOchre, Palette.Mbare.PlasterTerracotta, Palette.Mbare.PlasterMint };

        // ---------- B09: township plots (durawall, steel gates, burglar bars), petal carpets, painted shop signs ----------
        Texture2D Weathered(string name, Color c, float amt) => Tex(name, 64, 128, (x, y) =>
        {
            Color b = Noise(x, y, c, amt, 6f, false);
            float g = Mathf.Clamp01(1f - y / 34f);                      // rain-splash dirt band at the foot (v 0 = bottom)
            float run = Mathf.PerlinNoise(x * 0.45f, 3.3f) > 0.62f ? Mathf.Clamp01((y - 96f) / 32f) * 0.18f : 0f;   // runs under the coping
            return Color.Lerp(b, b * new Color(0.62f, 0.52f, 0.44f), g * 0.55f + run);
        });
        var mDura = MbdMat("MbdDurawall", B9DuraTint, Weathered("MbdDurawallTex", Palette.Hex("#8F897F"), 0.10f), 0.12f);
        var mDuraPost = MbdMat("MbdDurawallPost", Color.white, Weathered("MbdDurawallPostTex", Palette.Hex("#857F75"), 0.08f), 0.12f);
        Material[] duraPaint = {
            MbdMat("MbdDurawallCream", B9DuraTint, Weathered("MbdDurawallCreamTex", Palette.Hex("#A69B81"), 0.08f), 0.12f),
            MbdMat("MbdDurawallOchre", B9DuraTint, Weathered("MbdDurawallOchreTex", Palette.Hex("#A57D4A"), 0.08f), 0.12f),
            MbdMat("MbdDurawallPink", B9DuraTint, Weathered("MbdDurawallPinkTex", Palette.Hex("#A6756E"), 0.08f), 0.12f),
            MbdMat("MbdDurawallSky", B9DuraTint, Weathered("MbdDurawallSkyTex", Palette.Hex("#80959C"), 0.08f), 0.12f) };
        Material[] gateCols = { MbdMat("MbdGateBlack", Palette.Hex("#1E1F21"), null, 0.35f), MbdMat("MbdGateGreen", Palette.Hex("#2F4A36"), null, 0.35f),
                                MbdMat("MbdGateMaroon", Palette.Hex("#5A2626"), null, 0.35f), MbdMat("MbdGateSlate", Palette.Hex("#3E4A56"), null, 0.35f) };
        var mBars = MbdMat("MbdBurglarBars", Palette.Hex("#26282A"), null, 0.3f);
        Texture2D CampaignTex(string src, string file, bool clamp)
        {
            const string dir = "Assets/SunscarRun/Art/Textures/Campaign";
            string dst = dir + "/" + file;
            if (!File.Exists(dst)) { if (!File.Exists(src)) throw new System.Exception("B09 texture missing: " + src); Directory.CreateDirectory(dir); File.Copy(src, dst); AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport); }
            var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
            var wrap = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (ti && (!ti.alphaIsTransparency || ti.wrapMode != wrap || ti.anisoLevel != 4 || !ti.mipmapEnabled))
            { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.wrapMode = wrap; ti.anisoLevel = 4; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }
        // A058: soft-edged petal carpet (generated from the F8 scatter by AgentScripts/Staging/B09/petal_carpet.py), transparent, no shadows
        var mPetal = MbdMat("MbdPetalCarpet", Color.white, CampaignTex("Assets/SunscarRun/Art/Textures/Campaign/jacaranda_petal_carpet_1024.png", "jacaranda_petal_carpet_1024.png", true), 0.05f);
        mPetal.SetFloat("_Surface", 1f); mPetal.SetFloat("_Blend", 0f); mPetal.SetFloat("_ZWrite", 0f);
        mPetal.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); mPetal.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mPetal.SetFloat("_SrcBlendAlpha", 1f); mPetal.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mPetal.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mPetal.SetOverrideTag("RenderType", "Transparent"); mPetal.renderQueue = 3000;
        mPetal.SetShaderPassEnabled("ShadowCaster", false);
        // B12 (A058): plain alpha blend, no preserved specular — the URP default (premultiply + preserve specular) added the sky
        // reflection over the whole quad, which showed as a pale square round every carpet
        mPetal.SetFloat("_BlendModePreserveSpecular", 0f); mPetal.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mPetal.SetFloat("_SpecularHighlights", 0f); mPetal.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        mPetal.SetFloat("_EnvironmentReflections", 0f); mPetal.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); mPetal.SetFloat("_Smoothness", 0f);
        EditorUtility.SetDirty(mPetal);
        Mesh petalQuad;
        {
            var pq = new Mesh { name = "MbdPetalQuad" };
            pq.SetVertices(new List<Vector3> { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f) });
            pq.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
            pq.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0); pq.SetNormals(Enumerable.Repeat(Vector3.up, 4).ToList()); pq.RecalculateBounds();
            petalQuad = SaveMesh(pq, "MbdPetalQuad");
        }
        // A061: painted corrugated tuckshop signboards (F7b, fictional, Shona/English)
        string[] kioskSigns = { "kiosk_sign_1_mai_tuckshop_1024x384.png", "kiosk_sign_2_fresh_barber_1024x384.png", "kiosk_sign_3_phone_repairs_1024x384.png", "kiosk_sign_4_sadza_stew_1024x384.png" };
        Mesh signQuad;   // vertical quad, front = +z, reads left-to-right from +z
        {
            var sq = new Mesh { name = "MbdSignQuad" };
            sq.SetVertices(new List<Vector3> { new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) });
            sq.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
            sq.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0); sq.SetNormals(Enumerable.Repeat(Vector3.forward, 4).ToList()); sq.RecalculateBounds();
            signQuad = SaveMesh(sq, "MbdSignQuad");
        }
        void SignBoard(Material sm, Vector3 c, float w, float h)
        {
            P(mGalv, mbCube, c + new Vector3(0, 0, -0.03f), new Vector3(w + 0.08f, h + 0.08f, 0.04f));   // galvanised backing sheet
            P(sm, signQuad, c + new Vector3(0, 0, 0.0f), new Vector3(w, h, 1f));
        }
        Material SignMat(int k) => MbdMat("MbdKioskSign" + (k + 1), Color.white, CampaignTex("HDStaging/campaign/signage_f7b/" + kioskSigns[k], kioskSigns[k], true), 0.25f);
        // ---------- B13 (A084–A094): atlas signage, crowd cards, cloth flags, lattice floodlight masts ----------
        // Load: posters share one atlas material, crowd figures one card material (merged per block, no shadows), signage and
        // masts cast no shadows. Textures: F7b (HDStaging/campaign/signage_f7b, fictional, CC0) + AgentScripts/Staging/B13/b13_tex.py.
        const string F7b = "HDStaging/campaign/signage_f7b/", CampDir = "Assets/SunscarRun/Art/Textures/Campaign/";
        AssetDatabase.ImportAsset("Assets/SunscarRun/Shaders/Card.shader");
        var cardSh = Shader.Find("Sunscar/Card") ?? throw new System.Exception("B13: Sunscar/Card shader missing");
        Material B13Card(string name, Texture2D tex, float bob, float wave, Vector2 cells)
        {
            var m = MbdMat(name, Color.white, tex, 0.1f);
            m.shader = cardSh; m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Cutoff", 0.5f);
            m.SetVector("_Cells", new Vector4(cells.x, cells.y, 0, 0)); m.SetFloat("_BobAmp", bob); m.SetFloat("_WaveAmp", wave);
            m.renderQueue = 2450; EditorUtility.SetDirty(m); return m;
        }
        foreach (var f in new[] { "b13_posters_atlas_2048.png", "b13_mural_atlas_2048x1024.png", "b13_terrace_512.png", "b13_lamp_bank_256.png", "b13_crowd_atlas_2048x1024.png" })
            if (AssetImporter.GetAtPath(CampDir + f) == null) AssetDatabase.ImportAsset(CampDir + f, ImportAssetOptions.ForceSynchronousImport);
        Material B13Sign(string name, string src, string file, float emis, float smooth = 0.3f, bool clamp = true)
        {
            var tex = CampaignTex(src + file, file, clamp);
            var m = MbdMat(name, Color.white, tex, smooth);
            if (emis > 0f) { m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", tex); m.SetColor("_EmissionColor", Color.white * emis); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            EditorUtility.SetDirty(m); return m;
        }
        var mPosters = B13Sign("B13Posters", CampDir, "b13_posters_atlas_2048.png", 0.12f);
        var mDistB = B13Sign("B13DistanceBoards", F7b, "distance_boards_atlas_1536x512.png", 0.08f);
        var mBannerP = B13Sign("B13BannerMusika", F7b, "banner_mbare_musika_2048x512.png", 0.06f);
        var mMural = B13Sign("B13Mural", CampDir, "b13_mural_atlas_2048x1024.png", 0f, 0.08f);
        var mTerrace = B13Sign("B13Terrace", CampDir, "b13_terrace_512.png", 0f, 0.1f, false);
        mTerrace.SetTextureScale("_BaseMap", new Vector2(2f, 5f));
        var mLampBank = B13Sign("B13LampBank", CampDir, "b13_lamp_bank_256.png", 1.6f, 0.5f);
        var mSteel = MbdMat("B13Steel", Color.white, Weathered("B13SteelTex", Palette.Hex("#6C7279"), 0.10f), 0.35f);
        var mSteelDark = MbdMat("B13SteelDark", Palette.Hex("#34383C"), null, 0.3f);
        var mBowlConc = MbdMat("B13BowlConcrete", Color.white, Weathered("B13BowlConcTex", Palette.Hex("#7F786E"), 0.14f), 0.1f);
        var mCrowdC = B13Card("B13Crowd", CampaignTex(CampDir + "b13_crowd_atlas_2048x1024.png", "b13_crowd_atlas_2048x1024.png", true), 0.14f, 0f, new Vector2(16, 4));
        var mFlagC = B13Card("B13Flag", CampaignTex(F7b + "flag_zimbabwe_faded_frayed_1024x512.png", "flag_zimbabwe_faded_frayed_1024x512.png", true), 0f, 0.16f, Vector2.one);
        mFlagC.SetFloat("_Cutoff", 0.35f);
        // vertical quad, front = +z, u = 0 at local x = +0.5 (the viewer's left from +z); segs columns; colour r = phase variant
        Mesh B13Quad(Rect r, int segs = 1, float ph = 0f)
        {
            var q = new Mesh { name = "B13Quad" }; var v = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>(); var cl = new List<Color>();
            for (int s = 0; s <= segs; s++)
            {
                float f = s / (float)segs, x = 0.5f - f;
                v.Add(new Vector3(x, -0.5f, 0)); v.Add(new Vector3(x, 0.5f, 0));
                uv.Add(new Vector2(r.xMin + f * r.width, r.yMin)); uv.Add(new Vector2(r.xMin + f * r.width, r.yMax));
                cl.Add(new Color(ph, 0, 0, 1)); cl.Add(new Color(ph, 0, 0, 1));
            }
            for (int s = 0; s < segs; s++) { int a = s * 2; tr.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 }); }
            q.SetVertices(v); q.SetUVs(0, uv); q.SetColors(cl); q.SetTriangles(tr, 0); q.SetNormals(Enumerable.Repeat(Vector3.forward, v.Count).ToList()); q.RecalculateBounds();
            return q;
        }
        Rect Inset(float x, float y, float w, float h, float px) => new Rect(x + px, y + px, w - 2 * px, h - 2 * px);
        var b13Poster = new Mesh[8];
        for (int k = 0; k < 8; k++) b13Poster[k] = B13Quad(Inset((k % 2) * 0.5f, 1f - (k / 2 + 1) * 0.25f, 0.5f, 0.25f, 0.001f));
        // ---------- B14 (A095–A105): kombi route boards + signwriting + mud (one alpha-clip atlas), dust pass on every parked
        // vehicle/kiosk/robot (cached tinted copies of the model materials: no new batches), Msasa Fuels, roadside kit.
        // Atlas: AgentScripts/Staging/B14/b14_atlas.py (F7b route boards + signwriting, generated mud band; all project-made CC0).
        var b14rng = new System.Random(1414);   // B14 draws never touch the shared rng (everything placed after stays put)
        float R14(float a, float b) => a + (float)b14rng.NextDouble() * (b - a);
        if (AssetImporter.GetAtPath(CampDir + "b14_kombi_atlas_2048x2048.png") == null) AssetDatabase.ImportAsset(CampDir + "b14_kombi_atlas_2048x2048.png", ImportAssetOptions.ForceSynchronousImport);
        var mKombiAtlas = B13Card("B14KombiAtlas", CampaignTex(CampDir + "b14_kombi_atlas_2048x2048.png", "b14_kombi_atlas_2048x2048.png", true), 0f, 0f, Vector2.one);
        mKombiAtlas.SetFloat("_Cutoff", 0.4f); mKombiAtlas.SetFloat("_Cull", 0f); EditorUtility.SetDirty(mKombiAtlas);
        var b14Route = new Mesh[6]; var b14Write = new Mesh[6]; var b14Mud = new Mesh[4];
        for (int k = 0; k < 6; k++) { b14Route[k] = B13Quad(Inset(0f, 1f - (k + 1) * 0.125f, 0.5f, 0.125f, 0.002f)); b14Write[k] = B13Quad(Inset(0.5f, 1f - (k + 1) * 0.125f, 0.5f, 0.125f, 0.002f)); }
        for (int k = 0; k < 4; k++) b14Mud[k] = B13Quad(Inset(k * 0.25f, 0f, 0.25f, 0.25f, 0.002f));
        var mCardboard = MbdMat("B14Cardboard", Color.white, Weathered("B14CardboardTex", Palette.Hex("#9C7A52"), 0.10f), 0.05f);
        var mStrap = MbdMat("B14Strap", Palette.Hex("#2A2622"), null, 0.2f);
        var mDrumGreen = MbdMat("B14DrumGreen", Color.white, Weathered("B14DrumGreenTex", Palette.Hex("#3F5E3A"), 0.16f), 0.2f);
        var mDrumBlue = MbdMat("B14DrumBlue", Color.white, Weathered("B14DrumBlueTex", Palette.Hex("#35506B"), 0.16f), 0.2f);
        var mMsasa = MbdMat("B14MsasaGreen", Color.white, Weathered("B14MsasaGreenTex", Palette.Hex("#2F6B45"), 0.08f), 0.3f);
        var mMsasaCream = MbdMat("B14MsasaCream", Color.white, Weathered("B14MsasaCreamTex", Palette.Hex("#D9D0BA"), 0.07f), 0.2f);
        var mForecourt = MbdMat("B14Forecourt", Color.white, Weathered("B14ForecourtTex", Palette.Hex("#77726A"), 0.12f), 0.12f);
        var mBrickRed = MbdMat("B14BrickRed", Color.white, Weathered("B14BrickRedTex", Palette.Hex("#8A4B38"), 0.12f), 0.1f);
        var mFascia = B13Sign("B14MsasaFascia", F7b, "fuel_msasa_canopy_fascia_2048x256.png", 0.10f);
        var mTotem = B13Sign("B14MsasaTotem", F7b, "fuel_msasa_price_totem_512x1024.png", 0.18f);
        var mPumpPanel = B13Sign("B14MsasaPump", F7b, "fuel_msasa_pump_panel_512.png", 0.05f);
        var b14Full = B13Quad(new Rect(0.002f, 0.002f, 0.996f, 0.996f));
        // dust pass: cached copy per source material, base colour pulled toward Mbare road dust, rougher; lights/glass untouched
        var b14Dust = new Dictionary<Material, Material>();
        if (!AssetDatabase.IsValidFolder("Assets/Generated/Mbare/B14")) AssetDatabase.CreateFolder("Assets/Generated/Mbare", "B14");
        GameObject Dust(GameObject go, float amt = 0.2f)
        {
            if (!go) return go;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    var src = ms[i]; if (!src) continue;
                    string ln = src.name.ToLowerInvariant();
                    if (ln.Contains("glass") || ln.Contains("light") || ln.Contains("window") || ln.Contains("chrome") || ln.StartsWith("b14dust")) continue;
                    if (!b14Dust.TryGetValue(src, out var cp))
                    {
                        string path = $"Assets/Generated/Mbare/B14/B14Dust_{b14Dust.Count:D3}.mat";
                        cp = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (!cp) { cp = new Material(src); AssetDatabase.CreateAsset(cp, path); }
                        cp.shader = src.shader; cp.CopyPropertiesFromMaterial(src); cp.name = "B14Dust_" + src.name;
                        Color dust = new Color(0.56f, 0.47f, 0.37f);
                        foreach (var prop in new[] { "baseColorFactor", "_BaseColor" })
                            if (cp.HasProperty(prop)) { var c = cp.GetColor(prop); var d = Color.Lerp(c, dust * Mathf.Max(0.35f, c.grayscale + 0.15f), amt); d.a = c.a; cp.SetColor(prop, d); }
                        if (cp.HasProperty("roughnessFactor")) cp.SetFloat("roughnessFactor", Mathf.Max(cp.GetFloat("roughnessFactor"), 0.72f));
                        if (cp.HasProperty("_Smoothness")) cp.SetFloat("_Smoothness", Mathf.Min(cp.GetFloat("_Smoothness"), 0.28f));
                        cp.enableInstancing = true; EditorUtility.SetDirty(cp);
                        b14Dust[src] = cp;
                    }
                    ms[i] = cp; ch = true;
                }
                if (ch) r.sharedMaterials = ms;
            }
            return go;
        }
        // where a model touches the ground (verts below 0.35 m, world): the pole foot of a robot, for a cast concrete plinth
        Vector3? Foot(GameObject go)
        {
            if (!go) return null;
            var mf = go.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f => f.sharedMesh); if (!mf) return null;
            var l2w = mf.transform.localToWorldMatrix; float y0 = go.transform.position.y; Vector3 s = Vector3.zero; int c = 0;
            foreach (var v in mf.sharedMesh.vertices) { var w = l2w.MultiplyPoint3x4(v); if (w.y < y0 + 0.35f) { s += w; c++; } }
            return c > 0 ? s / c : (Vector3?)null;
        }
        var b13Dist = new Mesh[3];   // 150, 100, 50
        for (int k = 0; k < 3; k++) b13Dist[k] = B13Quad(Inset(k / 3f, 0f, 1f / 3f, 1f, 0.002f));
        var b13Crowd = new Mesh[64, 4];
        for (int k = 0; k < 64; k++) for (int ph = 0; ph < 4; ph++) b13Crowd[k, ph] = B13Quad(Inset((k % 16) / 16f, 1f - (k / 16 + 1) / 4f, 1f / 16f, 0.25f, 0.002f), 1, ph / 4f);
        var b13FlagStrip = B13Quad(new Rect(0, 0, 1, 1), 12);
        var b13Banner = B13Quad(Inset(0, 0, 1, 1, 0.002f));
        string[] posterKeys = { "ZUVA COLA", "MUSIKA FRESH", "MBARE MOTORS", "SUNSCAR RUN", "KOMBI KING TYRES", "TAURA MOBILE", "SADZA STAR", "MUKAKA DAIRY" };
        int b13Cards = 0;
        // strut between two local points (box section t × t)
        void Strut(Material m, Vector3 a, Vector3 b, float t)
        {
            Vector3 d = b - a; if (d.sqrMagnitude < 1e-4f) return;
            P(m, mbCube, (a + b) / 2f, new Vector3(t, t, d.magnitude), Quaternion.LookRotation(d, Mathf.Abs(d.normalized.y) > 0.95f ? Vector3.forward : Vector3.up));
        }
        // square lattice tower at local origin: 4 tapered legs, horizontal rings + X bracing every `bay` m
        void Lattice(float H, float b0, float b1, float bay, float leg, float brace)
        {
            Vector3 C(int c, float y) { float hb = Mathf.Lerp(b0, b1, y / H); return new Vector3((c == 0 || c == 3) ? -hb : hb, y, c < 2 ? -hb : hb); }
            int[] ring = { 0, 1, 2, 3 };   // 0(-,-) 1(+,-) 2(+,+) 3(-,+)
            for (int c = 0; c < 4; c++) Strut(mSteel, C(c, 0), C(c, H), leg);
            int nb = Mathf.Max(1, Mathf.RoundToInt(H / bay));
            for (int k = 0; k <= nb; k++)
            {
                float y0 = H * k / nb, y1 = H * (k + 1) / nb;
                for (int c = 0; c < 4; c++)
                {
                    int c2 = (c + 1) % 4;
                    Strut(mSteel, C(c, y0), C(c2, y0), brace);
                    if (k < nb) Strut(mSteel, C(c, y0), C(c2, y1), brace * 0.8f);
                }
            }
        }
        // A086: floodlight mast — lattice tower, service platform, 2 × 9-lamp banks tilted toward local +z (the pitch / track)
        void Mast(float H)
        {
            Lattice(H, 0.95f, 0.45f, 2.6f, 0.16f, 0.07f);
            P(mSteelDark, mbCube, new Vector3(0, H + 0.05f, 0.2f), new Vector3(3.2f, 0.1f, 1.6f));
            Strut(mSteel, new Vector3(-1.6f, H + 0.05f, 1.0f), new Vector3(1.6f, H + 0.05f, 1.0f), 0.05f);
            for (int r = 0; r < 2; r++)
            {
                var tilt = Quaternion.Euler(18f, 0, 0);
                var c = new Vector3(0, H + 1.3f + r * 1.55f, 0.55f + r * 0.1f);
                P(mSteelDark, mbCube, c + tilt * new Vector3(0, 0, -0.16f), new Vector3(4.4f, 1.5f, 0.22f), tilt);
                P(mLampBank, b13Banner, c + tilt * new Vector3(0, 0, -0.04f), new Vector3(4.2f, 1.4f, 1f), tilt);
            }
            Strut(mSteelDark, new Vector3(-2.1f, H + 0.1f, 0.3f), new Vector3(-2.1f, H + 3.9f, 0.6f), 0.1f);
            Strut(mSteelDark, new Vector3(2.1f, H + 0.1f, 0.3f), new Vector3(2.1f, H + 3.9f, 0.6f), 0.1f);
        }
        // crowd card: one figure (atlas cell) standing at local `at` (feet), facing local +z
        void Card(Vector3 at, float scale, float yaw)
        {
            int cell = rng.Next(64), ph = rng.Next(4); bool mir = rng.NextDouble() < 0.5;
            P(mCrowdC, b13Crowd[cell, ph], at + new Vector3(0, 0.85f * scale, 0), new Vector3((mir ? -0.85f : 0.85f) * scale, 1.7f * scale, 1f), Quaternion.Euler(0, yaw, 0));
            b13Cards++;
        }
        var b9Occ = new List<(Vector3 p, float r)>();   // B09: building footprints trees must not stand in
        bool Occupied(Vector3 p, float pad) { foreach (var o in b9Occ) { Vector3 d = p - o.p; d.y = 0; if (d.magnitude < o.r + pad) return true; } return false; }
        // trees from the N1b roles (pass a running index so neighbours differ); cull = minimum LOD cull height, 0 = spec default
        // B09: a model tree whose low branches cross the keep-out is walked outward (away from the nearest centreline sample) up to 4 × 1.5 m
        GameObject SeatOut(GameObject go)
        {
            if (!go) return null;
            int nb = 0; float bd = float.MaxValue; Vector3 p0 = go.transform.position;
            for (int i = 0; i < n; i++) { Vector3 dd = p0 - center[i]; dd.y = 0; if (dd.sqrMagnitude < bd) { bd = dd.sqrMagnitude; nb = i; } }
            Vector3 away = p0 - center[nb]; away.y = 0; away.Normalize();
            for (int t = 0; t < 4 && SceneryAssets.KeepOutViolations(go, Clear, 3.2f) > 0; t++) go.transform.position += away * 1.5f;
            if (SceneryAssets.KeepOutViolations(go, Clear, 3.2f) > 0) { Object.DestroyImmediate(go); skipped++; return null; }
            return go;
        }
        GameObject RoleTree(string role, Vector3 pos, int idx, float minClear, float cull = 0f, bool shadows = true)
        {
            if (Clear(pos) < minClear || Occupied(pos, 1.2f)) { skipped++; return null; }
            var go = SeatOut(RealismAssets.Place(role, pos, 0f, rng, idx, models));
            if (!go) return null;
            modelCount++; ModelCheck(go, 3.2f);
            if (cull > 0f) B9Cull(go, cull);
            if (!shadows) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }
        // precast-panel durawall from a to b (local plot frame): posts every ~2.4 m, 1.8 m panels; some plots paint theirs
        void Durawall(Vector3 a, Vector3 b, int hk)
        {
            Vector3 d = b - a; d.y = 0; float len = d.magnitude; if (len < 0.6f) return;
            Vector3 u = d / len; var rot = Quaternion.LookRotation(u);
            int bays = Mathf.Max(1, Mathf.RoundToInt(len / 2.4f)); float bl = len / bays;
            var pm = hk % 3 == 1 ? duraPaint[(hk / 3) % duraPaint.Length] : mDura;
            for (int q = 0; q <= bays; q++) P(mDuraPost, mbCube, a + u * (q * bl) + Vector3.up * 1.0f, new Vector3(0.2f, 2.0f, 0.2f), rot);
            for (int q = 0; q < bays; q++)
            {
                P(pm, mbCube, a + u * ((q + 0.5f) * bl) + Vector3.up * 0.9f, new Vector3(0.07f, 1.8f, bl - 0.18f), rot);
                P(mDuraPost, mbCube, a + u * ((q + 0.5f) * bl) + Vector3.up * 1.82f, new Vector3(0.12f, 0.06f, bl - 0.18f), rot);   // coping lip
            }
        }
        // swing gate: frame, sheet lower half, vertical bars with a mid rail, gate pillars
        void Gate(Vector3 c, float w, int hk)
        {
            var gm = gateCols[hk % gateCols.Length];
            P(gm, mbCube, c + new Vector3(0, 1.72f, 0), new Vector3(w, 0.06f, 0.06f));
            P(gm, mbCube, c + new Vector3(0, 0.1f, 0), new Vector3(w, 0.06f, 0.06f));
            P(gm, mbCube, c + new Vector3(0, 0.92f, 0), new Vector3(w, 0.05f, 0.05f));
            P(gm, mbCube, c + new Vector3(0, 0.5f, 0), new Vector3(w - 0.1f, 0.8f, 0.025f));
            P(gm, mbCube, c + new Vector3(0, 0.9f, 0), new Vector3(0.05f, 1.66f, 0.06f));   // leaf split
            for (float x = -w / 2f + 0.07f; x < w / 2f; x += 0.13f) P(gm, mbCube, c + new Vector3(x, 1.32f, 0), new Vector3(0.022f, 0.8f, 0.022f));
            foreach (float s in new[] { -1f, 1f }) P(mDuraPost, mbCube, c + new Vector3(s * (w / 2f + 0.16f), 1.1f, 0), new Vector3(0.3f, 2.2f, 0.3f));
        }
        // burglar bars: a steel grille just proud of a window (local frame of the house, window centre + size)
        void Bars(Vector3 c, float w, float h, Quaternion r)
        {
            P(mBars, mbCube, c + r * new Vector3(0, h / 2f, 0), new Vector3(w, 0.04f, 0.04f), r);
            P(mBars, mbCube, c + r * new Vector3(0, -h / 2f, 0), new Vector3(w, 0.04f, 0.04f), r);
            P(mBars, mbCube, c, new Vector3(w, 0.025f, 0.025f), r);
            for (float x = -w / 2f; x <= w / 2f + 0.01f; x += w / Mathf.Max(3, Mathf.Round(w / 0.16f))) P(mBars, mbCube, c + r * new Vector3(x, 0, 0), new Vector3(0.022f, h, 0.022f), r);
        }
        // ---------- B12 (A060 A062 A063): procedural council houses — 3 shared mesh variants, 17 shared materials for all 36 plots ----------
        var b12rng = new System.Random(1212);
        float R12(float a, float b) => a + (float)b12rng.NextDouble() * (b - a);
        var b12Mesh = new Dictionary<string, Mesh>[B12Vars.Length];
        for (int v = 0; v < B12Vars.Length; v++) { b12Mesh[v] = B12HouseMesh(v); foreach (var kv in b12Mesh[v]) SaveMesh(kv.Value, $"B12House{v}_{kv.Key}"); }
        var b12PlTex = B12Tex("B12PlasterTex", 256, 256, (x, y) => B12Plaster(x, y, 3, false));
        var b12BrTex = B12Tex("B12BrickTex", 256, 256, (x, y) => B12Plaster(x, y, 4, true));
        Material[] b12Walls = {
            MbdMat("B12WallCream", Palette.Hex("#D6C49C"), b12PlTex, 0.08f), MbdMat("B12WallOchre", Palette.Hex("#C98F52"), b12PlTex, 0.08f),
            MbdMat("B12WallBlue", Palette.Hex("#8FB0C3"), b12PlTex, 0.08f), MbdMat("B12WallPink", Palette.Hex("#C79283"), b12PlTex, 0.08f),
            MbdMat("B12WallMint", Palette.Hex("#A1BB98"), b12PlTex, 0.08f), MbdMat("B12WallBrick", Color.white, b12BrTex, 0.06f) };
        var b12CorrN = B12NormalTex("B12CorrN", 1024, 16, (x, y) => B12CorrN(x, y));
        Material B12Roof(string nm, bool rust, int seed)
        {
            var m = MbdMat(nm, Color.white, B12Tex(nm + "Tex", 1024, 1024, (x, y) => B12Corr(x, y, rust, seed)), rust ? 0.2f : 0.45f);
            m.SetTexture("_BumpMap", b12CorrN); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Metallic", rust ? 0.1f : 0.5f); EditorUtility.SetDirty(m); return m;
        }
        Material[] b12Roofs = { B12Roof("B12RoofGalv", false, 21), B12Roof("B12RoofRust", true, 22), B12Roof("B12RoofGalvB", false, 23) };
        var b12Trim = MbdMat("B12Trim", Palette.Hex("#363A36"), null, 0.3f);
        var b12Cement = MbdMat("B12Cement", new Color(0.66f, 0.66f, 0.66f), Weathered("B12CementTex", Palette.Hex("#8C8982"), 0.12f), 0.1f);
        var b12GlassTex = B12Tex("B12GlassTex", 128, 128, (x, y) =>
        {
            float u = x / 127f, v = y / 127f, fold = 0.5f + 0.5f * Mathf.Sin(x * 0.9f);
            Color c = new Color(0.06f, 0.065f, 0.07f) * (0.8f + 0.4f * v);
            if (u < 0.36f) c = Color.Lerp(c, new Color(0.62f, 0.6f, 0.56f) * (0.75f + 0.25f * fold), 0.55f);       // net curtain
            else if (u > 0.82f) c = new Color(0.40f, 0.2f, 0.16f) * (0.55f + 0.45f * fold);                         // drape
            c.a = 1f; return c;
        });
        var b12Glass = MbdMat("B12Glass", Color.white, b12GlassTex, 0.9f);
        var b12DoorTex = B12Tex("B12DoorTex", 64, 128, (x, y) =>
        {
            bool edge = x < 4 || x > 59 || y < 3 || y > 124, rail = Mathf.Abs(y - 42) < 2 || Mathf.Abs(y - 86) < 2;
            float c = edge || rail ? 0.74f : 0.9f + B12PN(x, y, 64, 128, 8, 5) * 0.12f;
            float scuff = Mathf.Clamp01(1f - y / 22f) * 0.35f;
            var col = new Color(c, c, c) * (1f - scuff); col.a = 1f; return col;
        });
        Material[] b12Doors = { MbdMat("B12DoorMaroon", Palette.Hex("#6A2C26"), b12DoorTex, 0.35f), MbdMat("B12DoorGreen", Palette.Hex("#2F5240"), b12DoorTex, 0.35f),
                                MbdMat("B12DoorBlue", Palette.Hex("#34506A"), b12DoorTex, 0.35f) };
        int b12Houses = 0, b12Flats = 0;
        Material[] b12Laundry = { mRed, mYel, mBlue };   // load: 3 laundry colours per group (was the 7 shirt materials)
        var b12FlatMesh = B12FlatsMesh(); foreach (var kv in b12FlatMesh) SaveMesh(kv.Value, "B12Flats_" + kv.Key);
        var b12FlPlTex = B12Tex("B12FlatPlasterTex", 256, 256, (x, y) => B12Plaster(x, y, 6, false, false));
        Material[] b12FlatWalls = { MbdMat("B12FlatCream", Palette.Hex("#CDBB98"), b12FlPlTex, 0.08f), MbdMat("B12FlatOchre", Palette.Hex("#C08D5A"), b12FlPlTex, 0.08f),
                                    MbdMat("B12FlatJade", Palette.Hex("#93AE9C"), b12FlPlTex, 0.08f), MbdMat("B12FlatBrick", Color.white, b12BrTex, 0.06f) };
        Material[] b12FlatGal = { MbdMat("B12FlatGalBlue", Palette.Hex("#7E9DB2"), b12FlPlTex, 0.08f), MbdMat("B12FlatGalRose", Palette.Hex("#B98579"), b12FlPlTex, 0.08f),
                                  MbdMat("B12FlatGalCream", Palette.Hex("#D2C29F"), b12FlPlTex, 0.08f) };
        // B12 (A082): striped parasol fabric (F8), (A083) fictional graffiti decals (F8), alpha-clipped, no shadows
        var b12Canopy = SaveMesh(B12Canopy(), "B12Canopy");
        string[] b12Fab = { "striped_fabric_red_white_512.png", "striped_fabric_green_yellow_512.png", "striped_fabric_blue_white_512.png" };
        Material[] b12Fabric = b12Fab.Select((f, i) => { var m = MbdMat("B12Fabric" + i, Color.white, CampaignTex("HDStaging/campaign/striped_fabric/" + f, f, false), 0.12f); m.SetFloat("_Cull", 0f); EditorUtility.SetDirty(m); return m; }).ToArray();
        string[] b12Gr = { "graffiti_veld_bubble_1024x512.png", "graffiti_sunscar_chrome_1024x512.png", "graffiti_stencil_sun_1024x512.png", "graffiti_mauya_script_1024x512.png" };
        Material[] b12Graffiti = b12Gr.Select((f, i) =>
        {
            var m = MbdMat("B12Graffiti" + i, new Color(0.86f, 0.86f, 0.86f), CampaignTex("HDStaging/campaign/graffiti_decals/" + f, f, true), 0.15f);
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.45f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; m.SetOverrideTag("RenderType", "TransparentCutout");
            m.SetShaderPassEnabled("ShadowCaster", false); EditorUtility.SetDirty(m); return m;
        }).ToArray();
        void Canopy(Material m, Vector3 at, float diam, float yaw)
        {
            P(m, b12Canopy, at, new Vector3(diam, diam, diam), Quaternion.Euler(0, yaw, 0));
            for (int k = 0; k < 8; k++)   // ribs under the fabric
            {
                float ang = (k * 45f - yaw) * Mathf.Deg2Rad; Vector3 d = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                P(mBars, mbCube, at + d * diam * 0.25f + Vector3.up * (diam * 0.11f - 0.03f), new Vector3(0.015f, 0.015f, diam * 0.5f), Quaternion.LookRotation(d) * Quaternion.Euler(Mathf.Atan2(0.22f, 0.5f) * Mathf.Rad2Deg, 0, 0));
            }
        }

        // ---------- recipes (§2.7); each writes parts into the current group at matrix mbM ----------
        void Stall(bool tall)
        {
            float h = tall ? 2.9f : 2.4f;
            foreach (var c in new[] { new Vector2(-1.4f, -1.1f), new Vector2(1.4f, -1.1f), new Vector2(-1.4f, 1.1f), new Vector2(1.4f, 1.1f) })
                P(mBark, mbCyl, new Vector3(c.x, (c.y > 0 ? h + 0.3f : h) / 2f, c.y), new Vector3(0.12f, c.y > 0 ? h + 0.3f : h, 0.12f));
            P(rng.NextDouble() < 0.5 ? b12Roofs[0] : b12Roofs[1], mbCube, new Vector3(0, h + 0.15f, 0), new Vector3(3.0f, 0.03f, 2.5f), Quaternion.Euler(-8f, 0, 0));   // B12: 76 mm corrugation
            P(b12Cement, mbCube, new Vector3(0, 0.03f, 0), new Vector3(3.4f, 0.06f, 2.9f));   // A081: cast slab under the stall
            var tarp = tarps[rng.Next(tarps.Length)];
            P(tarp, mbCube, new Vector3(0, h * 0.55f, -1.2f), new Vector3(2.9f, h * 0.9f, 0.04f));
            P(tarp, mbCube, new Vector3(rng.NextDouble() < 0.5 ? -1.42f : 1.42f, h * 0.6f, -0.5f), new Vector3(0.04f, h * 0.7f, 1.3f));
            P(mWood, mbCube, new Vector3(0, 0.8f, 0.6f), new Vector3(2.6f, 0.1f, 1.0f));
            P(mWood, mbCube, new Vector3(0, 0.4f, 0.6f), new Vector3(2.4f, 0.8f, 0.9f));
            int k = 6 + rng.Next(5);
            for (int j = 0; j < k; j++) P(produce[rng.Next(produce.Length)], mbSphS, new Vector3(Rnd(-1.1f, 1.1f), 0.95f + Rnd(0, 0.12f), 0.6f + Rnd(-0.35f, 0.35f)), Vector3.one * 0.22f);
            P(mWood, mbCube, new Vector3(rng.NextDouble() < 0.5 ? -1.75f : 1.75f, 0.25f, Rnd(-0.8f, 0.8f)), new Vector3(0.5f, 0.5f, 0.4f), Quaternion.Euler(0, Rnd(-20, 20), 0));
        }
        void Kombi(bool luggage)
        {
            // (danfo not used: its glb imports with a null material = pink; the HiAce kombi stays the rank minibus)
            if (UseModel("kombi"))
            {
                var kg = M("kombi", Vector3.zero, 0f, 1f, new[] { Livery() });
                if (kg != null) { Dust(kg, 0.18f); KombiDress(); KombiRack(luggage, -0.35f); return; }
            }
            KombiPrim(luggage);
        }
        // B14 (A095): F7b route board on a roof stand (front), signwriting under the side windows + across the rear window,
        // mud splash along both sills. HiAce model: body sides at |x| ≈ 0.92, roof 1.91, ends at z ≈ ±2.35.
        // B14 (A100): kiosk foot grime band (front + sides), a vendor table at the side with a striped cloth, boxes and a drum bin
        void KioskKit()
        {
            P(mKombiAtlas, b14Mud[b14rng.Next(4)], new Vector3(0, 0.3f, 2.11f), new Vector3(3.9f, 0.6f, 1f));
            foreach (int sd in new[] { -1, 1 }) P(mKombiAtlas, b14Mud[b14rng.Next(4)], new Vector3(1.97f * sd, 0.3f, 0f), new Vector3(4.1f, 0.6f, 1f), Quaternion.Euler(0, 90f * sd, 0));
            VendorTable(new Vector3(2.75f, 0, 1.0f), R14(-8f, 8f));
            P(b14rng.NextDouble() < 0.5 ? mDrumGreen : mDrumBlue, mbCyl, new Vector3(-2.45f, 0.44f, 1.4f), new Vector3(0.58f, 0.44f, 0.58f));
        }
        void VendorTable(Vector3 c, float yaw)
        {
            var r = Quaternion.Euler(0, yaw, 0);
            P(mWood, mbCube, c + r * new Vector3(0, 0.78f, 0), new Vector3(1.3f, 0.05f, 0.75f), r);
            foreach (var l in new[] { new Vector2(-0.58f, -0.32f), new Vector2(0.58f, -0.32f), new Vector2(-0.58f, 0.32f), new Vector2(0.58f, 0.32f) })
                P(mWood, mbCube, c + r * new Vector3(l.x, 0.38f, l.y), new Vector3(0.05f, 0.76f, 0.05f), r);
            P(b12Fabric[b14rng.Next(b12Fabric.Length)], mbCube, c + r * new Vector3(0, 0.7f, 0.39f), new Vector3(1.34f, 0.2f, 0.01f), r);   // cloth drop
            P(b12Fabric[b14rng.Next(b12Fabric.Length)], mbCube, c + r * new Vector3(0, 0.81f, 0), new Vector3(1.34f, 0.01f, 0.79f), r);
            int nb = 2 + b14rng.Next(2);
            for (int j = 0; j < nb; j++) P(mCardboard, mbCube, c + r * new Vector3(-0.4f + j * 0.4f, 0.93f, R14(-0.1f, 0.1f)), new Vector3(0.34f, R14(0.18f, 0.28f), 0.3f), r * Quaternion.Euler(0, R14(-15f, 15f), 0));
            P(mCardboard, mbCube, c + r * new Vector3(0.2f, 0.16f, 0), new Vector3(0.5f, 0.32f, 0.4f), r * Quaternion.Euler(0, 20f, 0));
        }
        // B14 (A101): remap the gas-station glb's materials (white/neon) and dress it as Msasa Fuels in model space
        void MsasaFuels(GameObject go)
        {
            if (!go) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    string n = ms[i] ? ms[i].name : "";
                    if (n.StartsWith("Asphalt")) ms[i] = mForecourt;
                    else if (n.StartsWith("Concrete") || n.StartsWith("Tiles") || n.StartsWith("Office")) ms[i] = b12Cement;
                    else if (n.StartsWith("Sign")) ms[i] = mMsasa;
                    else if (n.StartsWith("MetalPlates")) ms[i] = mGalv;
                    else if (n.StartsWith("Roof")) ms[i] = b12Roofs[0];
                    else if (n.StartsWith("Plaster")) ms[i] = mMsasaCream;
                    else if (n.StartsWith("Brick")) ms[i] = mBrickRed;
                    else if (n.StartsWith("Metal_03")) ms[i] = mSteel;
                    else if (n.StartsWith("Fuel_pump")) ms[i] = mMsasaCream;
                }
                r.sharedMaterials = ms;
            }
            var keep = mbM; mbM = go.transform.localToWorldMatrix;
            var keepG = mbCur; MbBegin(mbCur.sector, "Fuel Signs", false);
            // fascia: 4 canopy edges (canopy deck x ±10.84, z 4.3–21.0, y ≈ 6.55 in model space), tiled at the texture's 8:1
            float fy = 6.1f, fh = 0.8f;
            for (int t = 0; t < 3; t++) foreach (int sd in new[] { -1, 1 })
            {
                float x = -10.84f + (t + 0.5f) * 21.68f / 3f;
                P(mFascia, b14Full, new Vector3(x, fy, sd > 0 ? 21.06f : 4.24f), new Vector3(21.68f / 3f, fh, 1f), Quaternion.Euler(0, sd > 0 ? 0f : 180f, 0));
            }
            for (int t = 0; t < 2; t++) foreach (int sd in new[] { -1, 1 })
            {
                float z = 4.3f + (t + 0.5f) * 16.7f / 2f;
                P(mFascia, b14Full, new Vector3(10.9f * sd, fy, z), new Vector3(16.7f / 2f, fh, 1f), Quaternion.Euler(0, 90f * sd, 0));
            }
            // pump panels on the outer face of each of the 4 dispensers (model pumps at x ≈ ±7.2, z ≈ 9.9 / 15.6, faces ±x)
            foreach (float z in new[] { 9.9f, 15.6f }) foreach (int sd in new[] { -1, 1 })
                P(mPumpPanel, b14Full, new Vector3(sd > 0 ? 7.36f : -7.57f, 1.95f, z), new Vector3(0.55f, 0.55f, 1f), Quaternion.Euler(0, 90f * sd, 0));
            mbM = keep; mbCur = keepG;
            Dust(go, 0.15f);
        }
        // B14 (A102): dusty signal head + a cast concrete plinth with a grime skirt where the pole meets the ground
        void Robot()
        {
            var go = Dust(M("robot", Vector3.zero, 90f), 0.15f);
            var f = Foot(go); if (!f.HasValue) return;
            var keep = mbM; mbM = Matrix4x4.identity;
            P(b12Cement, mbCube, f.Value + new Vector3(0, 0.1f, 0), new Vector3(0.62f, 0.26f, 0.62f), Quaternion.Euler(0, keep.rotation.eulerAngles.y, 0));
            mbM = keep;
        }
        void KombiDress()
        {
            int rt = b14rng.Next(6), sw = b14rng.Next(6);
            P(mBars, mbCube, new Vector3(0, 2.08f, 1.93f), new Vector3(1.56f, 0.42f, 0.03f));
            foreach (float x in new[] { -0.6f, 0.6f }) P(mBars, mbCube, new Vector3(x, 1.93f, 1.85f), new Vector3(0.04f, 0.14f, 0.2f));
            P(mKombiAtlas, b14Route[rt], new Vector3(0, 2.08f, 1.95f), new Vector3(1.5f, 0.375f, 1f));
            P(mKombiAtlas, b14Write[sw], new Vector3(0, 1.66f, -2.37f), new Vector3(1.4f, 0.35f, 1f), Quaternion.Euler(0, 180f, 0));
            foreach (int sd in new[] { -1, 1 })
            {
                var rot = Quaternion.Euler(0, 90f * sd, 0);
                P(mKombiAtlas, b14Write[sw], new Vector3(0.955f * sd, 1.0f, -0.35f), new Vector3(2.2f, 0.55f, 1f), rot);
                P(mKombiAtlas, b14Mud[b14rng.Next(4)], new Vector3(0.96f * sd, 0.42f, 0f), new Vector3(4.5f, 0.5f, 1f), rot);
            }
        }
        void KombiRack(bool luggage, float dy)
        {
            foreach (float x in new[] { -0.9f, 0.9f }) P(mBlack, mbCube, new Vector3(x, 2.4f + dy, -0.2f), new Vector3(0.06f, 0.06f, 3.8f));
            foreach (float z in new[] { -1.8f, -0.2f, 1.4f }) P(mBlack, mbCube, new Vector3(0, 2.3f + dy, z), new Vector3(1.86f, 0.06f, 0.06f));
            foreach (var c in new[] { new Vector2(-0.9f, -2f), new Vector2(0.9f, -2f), new Vector2(-0.9f, 1.6f), new Vector2(0.9f, 1.6f) })
                P(mBlack, mbCube, new Vector3(c.x, 2.25f + dy, c.y), new Vector3(0.06f, 0.3f, 0.06f));
            if (luggage)
            {
                int k = 2 + rng.Next(3);
                for (int j = 0; j < k; j++)
                {
                    // B14 (A096/A098): striped woven "China bag" bundles and taped cardboard boxes, strapped down (was tarp spheres/cubes)
                    int ti = j % 2 == 0 ? rng.Next(tarps.Length) : 0;
                    var m = j % 2 == 0 ? b12Fabric[ti % b12Fabric.Length] : mCardboard;
                    float bx = Rnd(-0.5f, 0.5f), sx = Rnd(0.7f, 1.0f), sy = Rnd(0.4f, 0.6f), sz = Rnd(0.6f, 0.8f);
                    var c = new Vector3(bx * 0.6f, 2.33f + dy + sy * 0.5f, -1.4f + j * 0.9f);
                    var r = Quaternion.Euler(0, R14(-12f, 12f), j % 2 == 0 ? R14(-4f, 4f) : 0f);
                    P(m, mbCube, c, new Vector3(sx, sy, sz), r);
                    if (j % 2 == 0) P(m, mbCube, c + new Vector3(R14(-0.15f, 0.15f), sy * 0.5f + 0.13f, 0), new Vector3(sx * 0.7f, 0.26f, sz * 0.8f), r * Quaternion.Euler(0, 25f, 0));
                    P(mStrap, mbCube, c + new Vector3(0, 0.01f, 0), new Vector3(1.9f, sy + 0.04f, 0.05f), r);
                }
            }
        }
        void KombiPrim(bool luggage)
        {
            P(mWhite, mbCube, new Vector3(0, 1.3f, -0.2f), new Vector3(2.0f, 1.6f, 4.3f));
            P(mWhite, mbCube, new Vector3(0, 1.05f, 2.05f), new Vector3(1.98f, 1.2f, 0.7f), Quaternion.Euler(-25f, 0, 0));
            P(mKBlue, mbCube, new Vector3(0, 1.0f, 0), new Vector3(2.02f, 0.35f, 4.72f));
            P(mGlass, mbCube, new Vector3(0, 1.75f, -0.1f), new Vector3(2.03f, 0.5f, 4.0f));
            P(mGlass, mbCube, new Vector3(0, 1.62f, 2.0f), new Vector3(1.8f, 0.55f, 0.6f), Quaternion.Euler(-25f, 0, 0));
            foreach (var w in new[] { new Vector2(-0.95f, 1.5f), new Vector2(0.95f, 1.5f), new Vector2(-0.95f, -1.5f), new Vector2(0.95f, -1.5f) })
                P(mBlack, mbCyl, new Vector3(w.x, 0.33f, w.y), new Vector3(0.66f, 0.25f, 0.66f), Quaternion.Euler(0, 0, 90));
            foreach (float x in new[] { -0.9f, 0.9f }) P(mBlack, mbCube, new Vector3(x, 2.4f, -0.2f), new Vector3(0.06f, 0.06f, 3.8f));
            foreach (float z in new[] { -1.8f, -0.2f, 1.4f }) P(mBlack, mbCube, new Vector3(0, 2.3f, z), new Vector3(1.86f, 0.06f, 0.06f));
            foreach (var c in new[] { new Vector2(-0.9f, -2f), new Vector2(0.9f, -2f), new Vector2(-0.9f, 1.6f), new Vector2(0.9f, 1.6f) })
                P(mBlack, mbCube, new Vector3(c.x, 2.25f, c.y), new Vector3(0.06f, 0.3f, 0.06f));
            if (luggage)
            {
                int k = 2 + rng.Next(3);
                for (int j = 0; j < k; j++)
                {
                    var m = j % 2 == 0 ? tarps[rng.Next(tarps.Length)] : mWood;
                    P(m, j % 2 == 0 ? mbSph : mbCube, new Vector3(Rnd(-0.5f, 0.5f), 2.6f, -1.4f + j * 0.9f), new Vector3(Rnd(0.7f, 1.0f), Rnd(0.4f, 0.6f), Rnd(0.6f, 0.8f)));
                }
            }
        }
        void Flats(Material plaster, bool balconiesOnPlusZ)   // 3 storeys (TERRAIN_RESEARCH: Matapi = 3-storey blocks), 36 × 13, road face = -z
        {
            {
                // A078 (B12): procedural gallery-access council block (shared mesh, plaster tint per block), laundry over the
                // parapets, water tanks on the roof — replaces 3 European-facade models per slot
                int fi = b12Flats++, gi = fi < 2 ? 0 : fi < 5 ? 1 : 2;   // load: one wall/parapet/door material per sector group (blocks 0-1, 2-4, 5-7)
                Material fw = b12FlatWalls[gi % b12FlatWalls.Length], fg = b12FlatGal[(gi + 1) % b12FlatGal.Length];
                void FP(string part, Material m) { if (b12FlatMesh.TryGetValue(part, out var me)) P(m, me, Vector3.zero, Vector3.one); }
                FP("wall", fw); FP("gal", fg); FP("slab", b12Cement);
                var keepF = mbCur; MbBegin(keepF.sector, keepF.name + " Detail", false);   // load: no shadow pass for frames/glass/doors/laundry/tanks
                FP("trim", b12Trim); FP("glass", b12Glass); FP("door", b12Trim);   // load: dark painted steel doors share the frame material
                float zp = -B12FD / 2f - 1.7f - 0.07f;
                for (int fl = 1; fl < B12FFloors; fl++)
                {
                    float y = fl * B12FH + 0.15f;
                    int nl = 7 + b12rng.Next(6);
                    for (int k = 0; k < nl; k++)   // laundry hung over the gallery parapet (towels, shirts, wrappers)
                    {
                        float x = R12(-B12FW / 2f + 0.6f, B12FW / 2f - 0.6f), h = R12(0.5f, 0.95f);
                        P(b12Laundry[b12rng.Next(2)], mbCube, new Vector3(x, y + 1.08f - h / 2f, zp), new Vector3(R12(0.5f, 1.1f), h, 0.02f));
                    }
                }
                float rh = B12FH * B12FFloors + 0.6f;
                int nt = 3 + b12rng.Next(2);
                for (int k = 0; k < nt; k++)
                {
                    float x = -B12FW / 2f + 4f + k * (B12FW - 8f) / (nt - 1) + R12(-1f, 1f), z = R12(-2.5f, 2.5f);
                    P(b12Cement, mbCube, new Vector3(x, rh + 0.4f, z), new Vector3(1.8f, 0.8f, 1.8f));
                    P(mGalv, mbCyl, new Vector3(x, rh + 1.65f, z), new Vector3(1.5f, 1.7f, 1.5f));
                }
                mbCur = keepF;
                return;
            }
            if (UseModel("flats_brick") && UseModel("flats_jade"))
            {
                int pi0 = plaster == mOchre ? 0 : plaster == mTerra ? 1 : 2;
                string[] fk = { "flats_brick", "flats_jade", "flats_brick" };
                float[] fx = { -12.8f, 0f, 12.8f };
                for (int q = 0; q < 3; q++)
                    M(fk[q], new Vector3(fx[q], 0, fk[q] == "flats_jade" ? 1.7f : 0f), 180f, 1f, new[] { wallCols[(pi0 + q) % 3] });
                return;
            }
            float H = 10.2f, W = 36f, D = 13f;
            P(plaster, mbCube, new Vector3(0, H / 2f, 0), new Vector3(W, H, D));
            P(plaster, mbCube, new Vector3(W / 2f + 2f, (H + 2.4f) / 2f, 0), new Vector3(4f, H + 2.4f, 5f));   // stair tower
            P(mRust, mbCube, new Vector3(W / 2f + 2f, H + 2.5f, 0), new Vector3(4.4f, 0.15f, 5.4f));
            for (int f = 0; f < 3; f++)
            {
                float y = 3.2f * f + (f == 0 ? 0.4f : 0f);
                if (f == 0) continue;   // ground floor: no balcony
                P(concrete, mbCube, new Vector3(0, y, -D / 2f - 0.65f), new Vector3(W - 1f, 0.15f, 1.3f));
                P(mWood, mbCube, new Vector3(0, y + 0.55f, -D / 2f - 1.28f), new Vector3(W - 1f, 0.06f, 0.05f));
                for (int k = 0; k < 9; k++) P(mWood, mbCube, new Vector3(-W / 2f + 1f + k * (W - 2f) / 8f, y + 0.3f, -D / 2f - 1.28f), new Vector3(0.06f, 0.6f, 0.05f));
                int laundry = 4 + rng.Next(5);
                for (int k = 0; k < laundry; k++)
                    P(shirts[rng.Next(shirts.Length)], mbCube, new Vector3(Rnd(-W / 2f + 1.5f, W / 2f - 1.5f), y + 0.25f, -D / 2f - 1.31f), new Vector3(Rnd(0.5f, 0.9f), 0.6f, 0.02f));
            }
            int tanks = 2 + rng.Next(2);
            for (int k = 0; k < tanks; k++)
            {
                float x = -W / 2f + 5f + k * 10f + Rnd(-1f, 1f);
                P(mGalv, mbCyl, new Vector3(x, H + 1.5f, Rnd(-3f, 3f)), new Vector3(1.6f, 1.8f, 1.6f));
                foreach (float o in new[] { -0.5f, 0.5f }) P(mWood, mbCube, new Vector3(x + o, H + 0.3f, 0), new Vector3(0.12f, 0.6f, 1.4f));
            }
        }
        void Tree(bool jac, float carpetR)
        {
            Material c0 = jac ? mJac : mFlam, c1 = jac ? mJacL : mOrng;
            P(mBark, mbCyl, new Vector3(0.25f, 2.4f, 0), new Vector3(0.5f, 5f, 0.5f), Quaternion.Euler(0, 0, -6f));
            P(mBark, mbCyl, new Vector3(1.4f, 5.2f, 0.2f), new Vector3(0.25f, 2.6f, 0.25f), Quaternion.Euler(0, 0, -35f));
            P(mBark, mbCyl, new Vector3(-0.8f, 5.0f, -0.2f), new Vector3(0.25f, 2.4f, 0.25f), Quaternion.Euler(0, 0, 35f));
            for (int k = 0; k < 5; k++)
            {
                float a = k * 72f * Mathf.Deg2Rad + Rnd(-0.3f, 0.3f), rr = k == 0 ? 0 : 2.6f;
                P(k < 3 ? c0 : c1, mbSph, new Vector3(0.4f + Mathf.Cos(a) * rr, 6.9f + Rnd(-0.3f, 0.3f), Mathf.Sin(a) * rr), new Vector3(Rnd(4.6f, 5.6f), 2.5f, Rnd(4.6f, 5.6f)));
            }
            if (jac && carpetR > 1.5f) P(mJacL, mbCyl, new Vector3(0, 0.06f, 0), new Vector3(carpetR * 2f, 0.01f, carpetR * 2f));
        }
        void Person(Vector3 at, float yaw)
        {
            float h = Rnd(0.92f, 1.08f);
            P(shirts[rng.Next(shirts.Length)], mbCyl, at + new Vector3(0, 0.62f * h, 0), new Vector3(0.48f, 1.24f * h, 0.36f), Quaternion.Euler(0, yaw, 0));
            P(rng.NextDouble() < 0.5 ? mSkin1 : mSkin2, mbSphS, at + new Vector3(0, 1.42f * h, 0), Vector3.one * 0.28f);
        }
        void Flag(float pole)
        {
            // A094 (B13): galvanised pole + finial, cloth strip (12 columns) with the faded F7b flag, waved in the vertex shader
            P(mSteel, mbCyl, new Vector3(0, pole / 2f, 0), new Vector3(0.1f, pole, 0.1f));
            P(mSteelDark, mbSph, new Vector3(0, pole + 0.06f, 0), Vector3.one * 0.16f);
            P(mFlagC, b13FlagStrip, new Vector3(1.55f, pole - 0.85f, 0), new Vector3(-3f, 1.5f, 1f));
        }
        void Umbrella(Material m)
        {
            P(mBars, mbCyl, new Vector3(0, 1.1f, 0), new Vector3(0.04f, 2.2f, 0.04f));
            Canopy(b12Fabric[b12rng.Next(b12Fabric.Length)], new Vector3(0, 1.72f, 0), 2.5f, R12(0, 45));   // A082: ribbed striped canopy, not a cone
            P(mWood, mbCube, new Vector3(0.4f, 0.4f, 0.3f), new Vector3(0.8f, 0.8f, 0.6f));
            P(b12Cement, mbCube, new Vector3(0, 0.02f, 0), new Vector3(2.0f, 0.04f, 2.0f), Quaternion.Euler(0, R12(-10, 10), 0));   // A081: swept slab
        }
        // B09 plot: 19 × 16 m, local +z = street. House set back ~4 m behind the front durawall.
        void Plot(int hk, bool back)
        {
            const float W = 13f, D = 14f; float zf = D / 2f;
            // B12: procedural council house (shared meshes, seated gable roof, real openings) instead of the N1b tin_house glb
            int vi = (hk * 5 + 1) % B12Vars.Length; var hv = B12Vars[vi]; var hm = b12Mesh[vi];
            if (hk < 36) { Rnd(-3f, 3f); Rnd(0.97f, 1.04f); }   // keep the shared rng sequence of the B09 plots (everything placed later stays put)
            float hx = ((hk * 7) % 3 - 1) * 0.4f, hy = R12(-3f, 3f);
            var hp = new Vector3(hx, 0, 0.2f); var hr = Quaternion.Euler(0, hy, 0);
            Material wm = b12Walls[(hk * 7 + 2) % b12Walls.Length], rm = b12Roofs[(hk + hk / 3) % 2];   // load: galvanised or rusty (2 materials)
            void HP(string part, Material m) { if (hm.TryGetValue(part, out var me)) P(m, me, hp, Vector3.one, hr); }
            HP("wall", wm); HP("roof", rm);
            // load: small parts go to a no-shadow "<group> Detail" renderer (the shadow pass of a sector-wide merged group is drawn in every cascade)
            var keepG = mbCur; MbBegin(keepG.sector, keepG.name + " Detail", false);
            HP("plinth", b12Cement); HP("trim", b12Trim); HP("glass", b12Glass); HP("door", b12Doors[hk % 2]);
            if (hk % 3 != 2) HP("bars", mBars);
            mbCur = keepG;
            b12Houses++;
            bool mirror = hk % 2 == 1;
            if (hk % 3 == 0)   // lean-to extension on the side: plastered block + mono-pitch corrugated roof with an overhang
            {
                float sx = (mirror ? 1f : -1f) * (hv.W / 2f + 1.25f) + hx;   // on the side away from the gate
                P(b12Walls[(hk / 3 + 1) % b12Walls.Length], mbCube, new Vector3(sx, 1.15f, -0.6f), new Vector3(2.4f, 2.3f, 3.6f), hr);
                P(b12Roofs[1], mbCube, new Vector3(sx, 2.42f, -0.5f), new Vector3(2.8f, 0.03f, 4.3f), hr * Quaternion.Euler(-7f, 0, 0));
                P(b12Doors[(hk + 1) % 2], mbCube, new Vector3(sx, 0.97f, 1.21f), new Vector3(0.8f, 1.9f, 0.03f), hr);
                P(b12Cement, mbCube, new Vector3(sx, 0.17f, -0.6f), new Vector3(2.46f, 0.34f, 3.66f), hr);
            }
            float gx = (hk % 2 == 0 ? 1f : -1f) * 4.6f, gw = 2.8f;
            Durawall(new Vector3(-W / 2f, 0, zf), new Vector3(gx - gw / 2f - 0.3f, 0, zf), hk);
            Durawall(new Vector3(gx + gw / 2f + 0.3f, 0, zf), new Vector3(W / 2f, 0, zf), hk);
            Gate(new Vector3(gx, 0, zf), gw, hk);
            Durawall(new Vector3(-W / 2f, 0, zf), new Vector3(-W / 2f, 0, -zf), hk + 1);   // shared side wall (the next plot's -x side closes this one)
            if (hk % 18 == 17) Durawall(new Vector3(W / 2f, 0, zf), new Vector3(W / 2f, 0, -zf), hk);
            if (!back) Durawall(new Vector3(-W / 2f, 0, -zf), new Vector3(W / 2f, 0, -zf), hk + 2);   // back wall once per back-to-back pair
            // drive: a parked car behind the gate on some plots; a water drum and a concrete step by others
            string[] cars = { "car_sedan", "car_pickup", "car_hatchback", "car_wagon" };
            if (hk % 4 == 2 && hk < 36 && UseModel(cars[(hk / 4) % 4])) Dust(M(cars[(hk / 4) % 4], new Vector3(gx, 0, zf - 3.0f), 0f, 1f));   // B12 load: no cars in the added rows
            else if (hk % 4 == 0) P(gateCols[1], mbCyl, new Vector3(-gx * 0.6f, 0.45f, zf - 1.2f), new Vector3(0.6f, 0.9f, 0.6f));
            var keepY = mbCur; MbBegin(keepY.sector, keepY.name + " Detail", false);
            // A062 (B12): yard life — a cement path from the gate to the front door, a washing line in the back yard on every other plot
            var fd = hv.open.First(o => o.face == 0 && o.door);
            Vector3 dpos = hp + hr * new Vector3(-fd.x, 0, hv.D / 2f + 0.75f), gpos = new Vector3(gx, 0, zf - 0.4f), dd = gpos - dpos;
            if (dd.magnitude > 0.5f) P(b12Cement, mbCube, (dpos + gpos) / 2f + Vector3.up * 0.02f, new Vector3(0.9f, 0.05f, dd.magnitude + 0.4f), Quaternion.LookRotation(dd));
            if (hk % 2 == 0)
            {
                float lz = -(hv.D / 2f + 0.2f + (zf - hv.D / 2f - 0.2f) * 0.5f) + 0.2f, lw = 7.5f;
                foreach (float x in new[] { -lw / 2f, lw / 2f }) P(mBars, mbCube, new Vector3(x, 0.95f, lz), new Vector3(0.05f, 1.9f, 0.05f));
                P(mBars, mbCube, new Vector3(0, 1.86f, lz), new Vector3(lw, 0.012f, 0.012f));
                int nc = 4 + hk % 3;
                for (int c = 0; c < nc; c++)
                {
                    float x = -lw / 2f + 0.8f + c * (lw - 1.6f) / (nc - 1) + R12(-0.2f, 0.2f), h = R12(0.45f, 0.8f);
                    P(b12Laundry[b12rng.Next(b12Laundry.Length)], mbCube, new Vector3(x, 1.86f - h / 2f, lz), new Vector3(R12(0.4f, 0.8f), h, 0.015f));
                }
            }
            mbCur = keepY;
        }
        void House(Material plaster)
        {
            P(plaster, mbCube, new Vector3(0, 1.5f, 0), new Vector3(6f, 3f, 4f));
            P(mRust, mbCube, new Vector3(0, 3.25f, -0.9f), new Vector3(6.4f, 0.08f, 2.6f), Quaternion.Euler(10f, 0, 0));
            P(mRust, mbCube, new Vector3(0, 3.25f, 0.9f), new Vector3(6.4f, 0.08f, 2.6f), Quaternion.Euler(-10f, 0, 0));
            P(mWood, mbCube, new Vector3(-1.5f, 1.0f, -2.01f), new Vector3(0.9f, 2.0f, 0.04f));
            P(mGlass, mbCube, new Vector3(1.3f, 1.7f, -2.01f), new Vector3(1.2f, 0.9f, 0.04f));
        }

        // Billboard: posts + concrete board + accent border; TMP text on the road face.
        // T18: bigger (12 × 3.8 m board centred 6.4 m up, was 9 × 2.8 at 5.6) so the text reads from the chase cam;
        // `approach` angles the board ~50° toward oncoming traffic (braking-cue boards).
        void Billboard(string sector, float s, int side, string text, Material border, Color ink, float extra = 2f, float w = 12f,
                       float h = 3.8f, float y = 6.4f, bool approach = false, Material board = null)
        {
            var pos = Spot(s, side, extra, out var face);
            if (approach) { Vector3 toRoad = face * Vector3.forward, tv = tan[Idx(WrapL(s, L))]; tv.y = 0; face = Quaternion.LookRotation((toRoad * 0.65f - tv.normalized * 0.76f).normalized); }
            if (!Settle(ref pos, face, w, approach ? 1.2f : 2.6f, face * Vector3.back)) return;
            MbBegin(sector, "Billboards", false);   // B13 load: signage casts no shadow
            mbM = Matrix4x4.TRS(pos, face, Vector3.one);
            if (approach)
            {
                // A091 (B13): printed F7b 150/100/50 board (square) on two galvanised posts, steel back plate
                int di = text == "150" ? 0 : text == "100" ? 1 : 2;
                float bw = 2.6f, by = 2.5f;
                foreach (float x in new[] { -0.8f, 0.8f }) P(mSteel, mbCube, new Vector3(x, (by + bw / 2f) / 2f, -0.12f), new Vector3(0.12f, by + bw / 2f, 0.12f));
                P(mSteelDark, mbCube, new Vector3(0, by, -0.04f), new Vector3(bw + 0.1f, bw + 0.1f, 0.05f));
                P(mDistB, b13Dist[di], new Vector3(0, by, -0.01f), new Vector3(bw, bw, 1f));
                mbM = Matrix4x4.identity;
                MbCount(sector, "braking boards");
                return;
            }
            // A090 (B13): steel-framed poster hoarding — 2 box-section legs with K bracing, back truss, frame, walkway + rail,
            // 2–3 lamp arms over the top (emissive heads), F7b fictional poster from the shared atlas (no TMP)
            int pk = System.Array.IndexOf(posterKeys, text); if (pk < 0) pk = 5 + (int)(s % 3);
            float bot = y - h / 2f;
            foreach (float x in new[] { -w * 0.3f, w * 0.3f })
            {
                P(mSteel, mbCube, new Vector3(x, bot / 2f, -0.5f), new Vector3(0.38f, bot, 0.38f));
                P(b12Cement, mbCube, new Vector3(x, 0.15f, -0.5f), new Vector3(0.9f, 0.3f, 0.9f));
                Strut(mSteel, new Vector3(x, bot * 0.25f, -0.5f), new Vector3(x, bot - 0.2f, -1.6f), 0.14f);
            }
            Strut(mSteel, new Vector3(-w * 0.3f, bot * 0.3f, -0.5f), new Vector3(w * 0.3f, bot - 0.3f, -0.5f), 0.12f);
            Strut(mSteel, new Vector3(w * 0.3f, bot * 0.3f, -0.5f), new Vector3(-w * 0.3f, bot - 0.3f, -0.5f), 0.12f);
            P(mSteelDark, mbCube, new Vector3(0, y, -0.32f), new Vector3(w + 0.2f, h + 0.2f, 0.36f));          // back truss box
            P(mPosters, b13Poster[pk], new Vector3(0, y, -0.13f), new Vector3(w, h, 1f));
            P(mSteel, mbCube, new Vector3(0, y + h / 2f + 0.09f, -0.12f), new Vector3(w + 0.4f, 0.18f, 0.26f));   // frame
            P(mSteel, mbCube, new Vector3(0, y - h / 2f - 0.09f, -0.12f), new Vector3(w + 0.4f, 0.18f, 0.26f));
            P(mSteel, mbCube, new Vector3(-w / 2f - 0.11f, y, -0.12f), new Vector3(0.18f, h + 0.36f, 0.26f));
            P(mSteel, mbCube, new Vector3(w / 2f + 0.11f, y, -0.12f), new Vector3(0.18f, h + 0.36f, 0.26f));
            P(mSteelDark, mbCube, new Vector3(0, bot - 0.3f, 0.2f), new Vector3(w, 0.06f, 0.8f));                   // walkway
            P(mSteel, mbCube, new Vector3(0, bot + 0.55f, 0.58f), new Vector3(w, 0.04f, 0.04f));                    // rail
            for (int r = 0; r <= 4; r++) P(mSteel, mbCube, new Vector3(-w / 2f + r * w / 4f, bot + 0.13f, 0.58f), new Vector3(0.04f, 0.86f, 0.04f));
            int nl = w > 8f ? 3 : 2;
            for (int l = 0; l < nl; l++)
            {
                float x = -w / 2f + w * (l + 0.5f) / nl;
                Strut(mSteelDark, new Vector3(x, y + h / 2f + 0.1f, -0.2f), new Vector3(x, y + h / 2f + 0.45f, 1.1f), 0.07f);
                P(mLampBank, mbCube, new Vector3(x, y + h / 2f + 0.38f, 1.15f), new Vector3(0.7f, 0.14f, 0.32f), Quaternion.Euler(-35f, 0, 0));
            }
            mbM = Matrix4x4.identity;
            MbCount(sector, "billboards");
        }
        int crowdBlocks = 0;
        // 20-person block (2 rows × 10) facing the track at spot; merged into one moving mesh with a Crowd bob.
        // A087/A088 (B13): crowd cards — varied 2D figures (64 atlas cells, mirrored, scaled, yawed), 2–3 staggered rows on a low
        // bank, each figure hops on its own phase in the Card shader; the block keeps its Crowd bob/excitement. No shadows.
        void CrowdBlock(string sector, Vector3 pos, Quaternion face, int people = 20, float tierRise = 0f)
        {
            if (!Settle(ref pos, face, 9.0f, 2.6f, face * Vector3.back)) return;
            var g = MbBegin(sector, $"Crowd {crowdBlocks++}", false);
            g.moving = true; g.origin = Matrix4x4.TRS(pos, face, Vector3.one);
            mbM = g.origin;
            int rows = people > 15 ? 3 : 2, per = Mathf.CeilToInt(people / (float)rows);
            float rise = tierRise > 0f ? tierRise : 0.35f;
            for (int k = 0; k < people; k++)
            {
                int row = k / per, col = k % per;
                float x = -3.8f + (col + (row % 2) * 0.5f) * (7.6f / per) + Rnd(-0.15f, 0.15f);
                Card(new Vector3(x, row * rise, 0.7f - row * 0.85f + Rnd(-0.12f, 0.12f)), Rnd(0.9f, 1.06f), Rnd(-14f, 14f));
            }
            mbM = Matrix4x4.identity;
            MbCount(sector, "spectators (cards)", people);
        }
        Vector3? Place(string sector, string group, string kind, Vector3 pos, Quaternion rot, float sx, float sz, System.Action build, bool shadows = true,
                       System.Func<Vector3, bool> accept = null)
        {
            Vector3 away = rot * Vector3.back;
            if (!Settle(ref pos, rot, sx, sz, away)) return null;
            if (accept != null && !accept(pos)) { skipped++; return null; }
            MbBegin(sector, group, shadows);
            mbM = Matrix4x4.TRS(pos, rot, Vector3.one); build(); mbM = Matrix4x4.identity;
            MbCount(sector, kind);
            // B12: buildings/stalls register their footprint so the behind-wall scatter clusters stay out of them
            if (group == "Houses" || group == "Houses Back" || group == "Flats" || group == "Market Hall" || group == "Market Stalls" || group == "Rank Shelters")
                b9Occ.Add((pos, group.StartsWith("Houses") ? 4.6f : Mathf.Max(sx, sz) * 0.5f + 0.5f));   // plots: the house body only (yard trees stay)
            return pos;
        }
        // A058: fallen-petal carpet = 2 overlapping soft-edged transparent quads (no hard rim, no shadow); visible petals stay inside r
        void Carpet(string sector, Vector3 pos, float r)
        {
            if (r < 1.5f) return;
            Rnd(0, 360);   // B12: keep the shared rng sequence (the B09 carpet drew its yaw from it)
            MbBegin(sector, "Petal Carpets", false, exempt: true);   // flat ground decal, no collider; alpha 0 in the quad corners
            // B12 (A058): 3 overlapping patches per tree, each with its own size, stretch and yaw, so no two carpets match
            int np = 2 + b12rng.Next(2);
            for (int q = 0; q < np; q++)
            {
                float yaw = R12(0, 360), k = q == 0 ? R12(0.85f, 1.1f) : R12(0.45f, 0.6f);
                Vector3 off = q == 0 ? Vector3.zero : Quaternion.Euler(0, R12(0, 360), 0) * Vector3.forward * r * R12(0.2f, 0.38f);
                mbM = Matrix4x4.TRS(pos + off + Vector3.up * (0.05f + q * 0.005f), Quaternion.Euler(0, yaw, 0), Vector3.one);
                P(mPetal, petalQuad, Vector3.zero, new Vector3(r * 2f * k * R12(0.8f, 1.15f), 1f, r * 2f * k * R12(0.8f, 1.15f)));
            }
            mbM = Matrix4x4.identity;
        }
        int flamIdx = 0, fillIdx = 0;
        void PlaceTree(string sector, Vector3 pos, bool jac)
        {
            if (Occupied(pos, 1.2f)) { skipped++; return; }
            float cl = Clear(pos);
            bool model = jac ? UseModel("jacaranda") : RealismAssets.Any("mbare_flamboyant");
            // model trees: trunk >= 5 m from the wall face; the crown may overhang above 3.2 m (no colliders)
            if (cl < (model ? 5f : 2.2f)) { skipped++; return; }
            float carpet = Mathf.Min(5f, cl - 1.7f);
            if (model && !jac)
            {
                // A057: Delonix regia = the broadleaf pair with the flame-red leaf grade, A2C leaves (B07 fix)
                var fg = SeatOut(RealismAssets.Place("mbare_flamboyant", pos, 0f, rng, flamIdx++, models));
                if (fg) { modelCount++; ModelCheck(fg, 3.2f); MbCount(sector, "flamboyants (model)"); return; }
            }
            if (model)
            {
                var go = SeatOut(SceneryAssets.Place("jacaranda", pos, Rnd(0, 360), Rnd(0.85f, 1.25f), models));   // B09: scale variety
                if (go)
                {
                    modelCount++; ModelCheck(go, 3.2f);
                    // B09 GPU budget: set-back trees (second row of the pairs) cast no shadow; their shade falls in the yards, not on the road
                    if (cl > 7.5f) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                    Carpet(sector, pos, carpet);
                    MbCount(sector, "jacarandas (model)");
                    return;
                }
            }
            MbBegin(sector, jac ? "Jacarandas" : "Flamboyants");
            mbM = Matrix4x4.TRS(pos, Quaternion.Euler(0, Rnd(0, 360), 0), Vector3.one); Tree(jac, carpet); mbM = Matrix4x4.identity;
            MbCount(sector, jac ? "jacarandas" : "flamboyants");
        }
        // ZESA poles along one side from arc a to b every `step`, wires as merged 8-point catenaries, transformer every 4th.
        void Zesa(string sector, float a, float b, int side, float step, float extra)
        {
            var tops = new List<(Vector3 p, Quaternion r)>();
            int k = 0;
            bool zesaModel = InstParts("zesa_pole", null, out _, out _, out var zb);
            float armX = zesaModel ? zb.extents.x * 0.92f : 0.75f, wireY = zesaModel ? zb.max.y * 0.93f : 8.9f;
            for (float s = a; s <= b; s += step, k++)
            {
                var pos = Spot(s, side, extra, out var face);
                if (Clear(pos) < 1.7f) continue;
                MbBegin(sector, "ZESA Poles");
                mbM = Matrix4x4.TRS(pos, face, Vector3.one);
                if (zesaModel && M("zesa_pole", Vector3.zero, 90f) != null)   // crossarms across the road line; wires hook onto the arm tips
                {
                    if (k % 4 == 3) { P(mGalv, mbCyl, new Vector3(0.38f, 7.0f, 0), new Vector3(0.7f, 1.1f, 0.7f)); MbCount(sector, "transformers"); }
                    mbM = Matrix4x4.identity;
                    tops.Add((pos, face)); MbCount(sector, "ZESA poles (model)");
                    continue;
                }
                P(mBark, mbCyl, new Vector3(0, 4.5f, 0), new Vector3(0.3f, 9f, 0.3f));
                P(mBark, mbCube, new Vector3(0, 8.6f, 0), new Vector3(1.8f, 0.14f, 0.14f));
                foreach (float x in new[] { -0.75f, 0f, 0.75f }) P(mWhite, mbCyl, new Vector3(x, 8.78f, 0), new Vector3(0.09f, 0.22f, 0.09f));
                if (k % 4 == 3) { P(mGalv, mbCyl, new Vector3(0, 7.0f, 0.35f), new Vector3(0.7f, 1.1f, 0.7f)); MbCount(sector, "transformers"); }
                mbM = Matrix4x4.identity;
                tops.Add((pos, face)); MbCount(sector, "ZESA poles");
            }
            MbBegin(sector, "ZESA Lines", false, exempt: true);
            float[] arms = zesaModel ? new[] { -armX, -armX * 0.45f, armX * 0.45f, armX } : new[] { -0.75f, 0f, 0.75f };
            // B14 (A105): a glazed insulator under every wire on every pole, wires hang from its top
            foreach (var t0 in tops)
                foreach (float x in arms)
                {
                    Vector3 o = zesaModel ? new Vector3(0, wireY - 0.06f, x) : new Vector3(x, 8.78f, 0);
                    P(mGlass, mbCyl, t0.p + t0.r * o, new Vector3(0.09f, 0.08f, 0.09f));
                    P(mWhite, mbCyl, t0.p + t0.r * (o + Vector3.up * 0.1f), new Vector3(0.13f, 0.03f, 0.13f));
                }
            for (int j = 0; j + 1 < tops.Count; j++)
                for (int ai = 0; ai < arms.Length; ai++)
                {
                    float x = arms[ai];
                    Vector3 o = zesaModel ? new Vector3(0, wireY + 0.06f, x) : new Vector3(x, 8.9f, 0);
                    Vector3 p0 = tops[j].p + tops[j].r * o, p1 = tops[j + 1].p + tops[j + 1].r * o;
                    if ((p1 - p0).magnitude > step * 2.2f) continue;
                    float sag = 0.6f + ((j * 3 + ai * 2) % 5) * 0.1f;   // B14 (A105): SAD §5.10 sag 0.6–1.0 m, varied per span and wire
                    Vector3 prev = p0;
                    for (int q = 1; q < 11; q++)
                    {
                        float t = q / 10f;
                        Vector3 cur = Vector3.Lerp(p0, p1, t) + Vector3.down * (sag * 4f * t * (1f - t));
                        Vector3 d = cur - prev;
                        P(mBlack, mbCube, (prev + cur) / 2f, new Vector3(0.028f, 0.028f, d.magnitude + 0.01f), Quaternion.LookRotation(d));
                        prev = cur;
                    }
                }
        }
        // Tyre-wall visuals: stacks of 3 tyres on the wall line (the ribbon keeps the collider), tops alternate white/red.
        void TyreStacks(string sector, float a, float b, int side)
        {
            if (UseModel("tyre_stack")) return;   // Phase 2: tyre_stack models on every tyre-wall run (wall pass below)
            MbBegin(sector, "Tyre Stacks", false, exempt: true);
            int k = 0;
            for (float s = a; s < b; s += 0.9f, k++)
            {
                int i = Idx(WrapL(s, L));
                Vector3 pos = center[i] + right[i] * side * (wallFace(i, side) + thick(i, side) / 2f - 0.04f);
                P(mBlack, mbCyl, pos + Vector3.up * 0.42f, new Vector3(1.1f, 0.84f, 1.1f));   // bottom two tyres
                P(k % 2 == 0 ? mWhite : mRed, mbCyl, pos + Vector3.up * 1.05f, new Vector3(1.06f, 0.42f, 1.06f));
            }
            MbCount(sector, "tyre stacks", k);
        }
        float Mid(float a, float b) => a + WrapL(b - a, L) / 2f;

        // ================= placement by sector (§2.8) =================
        // --- Musika Straight (arc 2140→560, heading east along z = 0; driver's left = north) ---
        {
            string S = "Musika Straight";
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < 12; k++)
                {
                    float s = 250f + k * 3.4f + (k >= 6 ? 6f : 0f);
                    var pos = Spot(s, -1, 1.5f + row * 4.2f, out var face);
                    string[] sk = { "fruit_stall", "market_fish", "market_pottery" };
                    int j = k / 2;
                    string key = sk[(j + row) % 3];
                    if (UseModel(key))
                    {
                        if (k % 2 == 1) continue;   // model stalls are ~4 m wide: every other slot (3.4 m pitch)
                        int jj = j, rr = row;
                        Place(S, "Market Stalls", "stalls (model)", pos, face, 4.4f, 3.6f, shadows: false, build: () =>
                        {
                            M(key, Vector3.zero);
                            P(b12Cement, mbCube, new Vector3(0, 0.03f, 0), new Vector3(4.2f, 0.06f, 3.4f));   // A081: cast slab under the stall
                            // hero vendors behind the front-row counters, facing the road
                            if (rr == 0 && (jj == 0 || jj == 2 || jj == 3 || jj == 5) && UseModel("vendor_female")) { var vgo = M("vendor_female", new Vector3(0.6f, 0, -0.7f)); if (vgo) MbCount(S, "vendors"); }
                            if (rr == 0 && (jj == 1 || jj == 4) && UseModel("vendor_male")) { var vgo = M("vendor_male", new Vector3(-0.5f, 0.70f, -0.7f)); if (vgo) MbCount(S, "vendors"); }
                        });
                        continue;
                    }
                    Place(S, "Market Stalls", "stalls", pos, face, 4.2f, 3.2f, () => Stall(false), false);   // B12 load: stalls sit behind the walls, no shadow pass
                }
            for (int k = 0; k < 6; k++) { var pos = Spot(330f + k * 25f, -1, 5f, out _); PlaceTree(S, pos, true); }
            for (int k = 0; k < 5; k++) if (RoleTree("mbare_jac_filler", Spot(342f + k * 25f, -1, 12f, out _), fillIdx++, 8f, 0.05f, false)) MbCount(S, "jacaranda filler (model)");   // A059
            foreach (var u in new[] { 236f, 292f, 318f }) Place(S, "Umbrellas", "vendor umbrellas", Spot(u, -1, 1.2f, out var f0), f0, 2.6f, 2.6f, () => Umbrella(tarps[rng.Next(4)]), false);
            Billboard(S, 40f, -1, "ZUVA COLA", mRed, Palette.ZimRed);
            Billboard(S, 200f, -1, "MUSIKA FRESH", mGreen, Palette.Mbare.TarpGreen);
            Billboard(S, 420f, -1, "MBARE MOTORS", mKBlue, Palette.Mbare.KombiBlue);
            Billboard(S, 520f, -1, "SUNSCAR RUN", mYel, Palette.ZimBlack);
            // grandstand on the right (south) around the S/F line: 3 stepped tiers, tin roof, 6 blocks = 120 people
            {
                float s0 = 212f; var pos = Spot(s0, 1, 1.0f, out var face);
                Vector3 back = face * Vector3.back;
                Place(S, "Grandstand", "grandstand", pos + back * 4f, face, 90f, 9f, () =>
                {
                    for (int t = 0; t < 3; t++) P(mBowlConc, mbCube, new Vector3(0, 0.5f + t * 0.5f, 2.5f - t * 2.6f), new Vector3(90f, 1f + t * 1f, 2.6f));   // B13: weathered, not white
                    for (int x = -45; x <= 45; x += 10) P(mBlack, mbCube, new Vector3(x, 3.6f, -4f), new Vector3(0.2f, 7.2f, 0.2f));
                    P(mGalv, mbCube, new Vector3(0, 7.3f, -0.5f), new Vector3(92f, 0.12f, 9.5f), Quaternion.Euler(-6f, 0, 0));
                    if (UseModel("stadium_seats"))
                        for (int t = 0; t < 3; t++) for (int q = 0; q < 6; q++) M("stadium_seats", new Vector3(-33.5f + q * 13.4f, 1f + t, 2.5f - t * 2.6f));
                });
                // A086 (B13): lattice floodlight masts (the untextured white floodlight glb is gone)
                foreach (float fxo in new[] { -50f, 50f })
                    Place(S, "Floodlight Masts", "floodlight masts", pos + back * 10f + face * new Vector3(fxo, 0, 0), face, 2.2f, 2.2f, () => Mast(22f), false);
                // A087 (B13): the stand ~55 % full along its whole length (crowd cards on each tier, static, no shadow), not 6 clumps
                {
                    var keep = mbCur; MbBegin(S, "Grandstand Crowd", false);
                    mbM = Matrix4x4.TRS(pos + back * 4f, face, Vector3.one);
                    int ng = 0;
                    for (int t = 0; t < 3; t++)
                        for (float x = -44f; x <= 44f; x += 0.72f)
                            if (rng.NextDouble() < 0.55) { Card(new Vector3(x + Rnd(-0.15f, 0.15f), 1f + t, 2.5f - t * 2.6f + 0.35f + Rnd(-0.1f, 0.1f)), Rnd(0.9f, 1.05f), Rnd(-12f, 12f)); ng++; }
                    mbM = Matrix4x4.identity; mbCur = keep;
                    MbCount(S, "grandstand crowd cards", ng);
                }
                // 8 parked kombis in two rows behind the stand
                for (int k = 0; k < 8; k++)
                {
                    var kp = pos + back * (16f + (k / 4) * 6f) + face * new Vector3(-30f + (k % 4) * 6f, 0, 0);
                    Place(S, "Parked Kombis", "kombis", kp, face * Quaternion.Euler(0, 90, 0), 2.2f, 5f, () => Kombi(rng.NextDouble() < 0.5));
                }
                for (int k = 0; k < 3; k++) Place(S, "Flags", "flags", pos + face * new Vector3(-52f + k * 4f, 0, 2f), face, 3.5f, 0.5f, () => Flag(6f));
            }
        }
        // --- Matapi Hairpin (560–760): flats inside + south of the straight, tyre wall, bank crowd, KOMBI KING ---
        {
            string S = "Matapi Hairpin";
            Place(S, "Flats", "flats (3-storey)", new Vector3(272f, 0, 36f), Quaternion.identity, 42f, 15f, () => Flats(mOchre, false));
            Place(S, "Flats", "flats (3-storey)", new Vector3(272f, 0, -46f), Quaternion.Euler(0, 180, 0), 42f, 15f, () => Flats(mMint, false));
            TyreStacks(S, 600f, 740f, 1);
            var cp = Spot(650f, 1, 3f, out var cf); CrowdBlock(S, cp, cf);
            cp = Spot(670f, 1, 3f, out cf); CrowdBlock(S, cp, cf);
            Billboard(S, 700f, 1, "KOMBI KING TYRES", mYel, Palette.ZimBlack, 6f);
            // T18: braking-cue distance boards angled at the approach to the three braking zones
            foreach (var (bs, bz) in new[] { (560f, "Matapi Hairpin"), (1100f, "Market Chicane"), (1570f, "Jacaranda Hairpin") })
            {
                Billboard(bz, bs - 150f, 1, "150", mRed, Palette.ZimBlack, 0.5f, 2.8f, 3.0f, 4.4f, true, mWhite);   // B13 (A091): + the 150 board
                Billboard(bz, bs - 100f, 1, "100", mRed, Palette.ZimBlack, 0.5f, 2.8f, 3.0f, 4.4f, true, mWhite);
                Billboard(bz, bs - 50f, 1, "50", mRed, Palette.ZimBlack, 0.5f, 2.8f, 3.0f, 4.4f, true, mWhite);
            }
        }
        // --- Rufaro / Stadium (760–1100): netball court + flamboyants inside, Rufaro bowl + floodlights outside ---
        {
            string S = "Rufaro / Stadium";
            Place(S, "Netball", "netball court", new Vector3(40f, 0, 200f), Quaternion.Euler(0, 90, 0), 32f, 17f, () =>
            {
                P(mBlue, mbCube, new Vector3(0, 0.03f, 0), new Vector3(30.5f, 0.04f, 15.25f));
                foreach (float x in new[] { -15.1f, -5.1f, 5.1f, 15.1f }) P(lineMat, mbCube, new Vector3(x, 0.06f, 0), new Vector3(0.1f, 0.02f, 15.25f));
                foreach (float z in new[] { -7.6f, 7.6f }) P(lineMat, mbCube, new Vector3(0, 0.06f, z), new Vector3(30.5f, 0.02f, 0.1f));
                foreach (float x in new[] { -14.6f, 14.6f }) { P(concrete, mbCyl, new Vector3(x, 1.53f, 0), new Vector3(0.1f, 3.05f, 0.1f)); P(mOrng, mbCyl, new Vector3(x + Mathf.Sign(-x) * 0.3f, 3.05f, 0), new Vector3(0.4f, 0.03f, 0.4f)); }
            }, false);
            foreach (var s in new[] { 860f, 930f, 1000f }) PlaceTree(S, Spot(s, -1, 4f, out _), false);
            Vector3 bowl = new Vector3(250f, 0, 260f);
            // A084/A085 (B13): Rufaro bowl — weathered concrete tier blocks behind a raked seating deck (faded painted bench
            // rows), ~45 % full of crowd cards facing the pitch, 4 lattice floodlight masts. The bowl seat glbs are gone.
            MbBegin(S, "Rufaro Stadium");
            // substructure under the raked deck (tops kept below the deck), outer facade wall with pilasters + parapet
            for (int k = 0; k < 24; k++)
            {
                float a = k * 15f;
                var rot = Quaternion.Euler(0, a, 0);
                if (Clear(bowl + rot * new Vector3(0, 0, 72f)) < 9.6f) continue;
                for (int t = 0; t < 3; t++)
                {
                    float r = 55f + t * 5f, h = 1.0f + (r - 2.5f - 50f) * (15.5f / 22f) - 0.3f;
                    P(mBowlConc, mbCube, bowl + rot * new Vector3(0, h / 2f, r), new Vector3(2f * r * Mathf.Tan(7.5f * Mathf.Deg2Rad) + 0.3f, h, 5f), rot);
                }
                float rf = 72.6f, wf = 2f * rf * Mathf.Tan(7.5f * Mathf.Deg2Rad) + 0.35f;
                P(mBowlConc, mbCube, bowl + rot * new Vector3(0, 8.85f, rf), new Vector3(wf, 17.7f, 0.8f), rot);
                P(mSteelDark, mbCube, bowl + rot * new Vector3(0, 8.85f, rf + 0.5f), new Vector3(0.9f, 17.7f, 0.5f), rot);          // pilaster
                P(b12Cement, mbCube, bowl + rot * new Vector3(0, 17.8f, rf), new Vector3(wf, 0.3f, 1.1f), rot);                     // parapet coping
                for (int b = 0; b < 3; b++) P(mBlack, mbCube, bowl + rot * new Vector3(-wf * 0.3f + b * wf * 0.3f, 3.2f + (b % 2) * 6f, rf + 0.41f), new Vector3(1.4f, 2.2f, 0.05f), rot);   // vent openings
            }
            // pitch: striped grass + red running track ring
            {
                var mGrass = MbdMat("B13Pitch", Color.white, Tex("B13PitchTex", 64, 64, (x, y) => Noise(x, y, (x / 8) % 2 == 0 ? Palette.Hex("#5E7A35") : Palette.Hex("#6B8A3C"), 0.06f, 8f, false)), 0.05f);
                var mTrack = MbdMat("B13RunTrack", Palette.Hex("#9A4A36"), null, 0.1f);
                P(mGrass, mbCube, bowl + Vector3.up * 0.06f, new Vector3(100f, 0.1f, 66f));
                for (int k = 0; k < 36; k++)
                {
                    float a0 = k * 10f * Mathf.Deg2Rad, a1 = (k + 1) * 10f * Mathf.Deg2Rad;
                    Vector3 E(float a) => bowl + new Vector3(Mathf.Sin(a) * 56f, 0.07f, Mathf.Cos(a) * 41f);
                    Vector3 p0 = E(a0), p1 = E(a1);
                    P(mTrack, mbCube, (p0 + p1) / 2f, new Vector3(7f, 0.1f, (p1 - p0).magnitude + 0.3f), Quaternion.LookRotation(p1 - p0));
                }
            }
            {
                const float r0 = 50f, y0 = 1.0f, r1 = 72f, y1 = 16.5f;
                float slope = (y1 - y0) / (r1 - r0), ang = Mathf.Atan(slope) * Mathf.Rad2Deg, len = Mathf.Sqrt((r1 - r0) * (r1 - r0) + (y1 - y0) * (y1 - y0));
                for (int k = 0; k < 24; k++)
                {
                    var rot = Quaternion.Euler(0, k * 15f, 0);
                    float rm = (r0 + r1) / 2f;
                    var pc = bowl + rot * new Vector3(0, (y0 + y1) / 2f, rm);
                    if (Clear(pc) < 1.6f + 8f || Clear(bowl + rot * new Vector3(0, 0, r1)) < 9.6f) continue;
                    MbBegin(S, "Rufaro Stadium");
                    float wd = 2f * rm * Mathf.Tan(7.5f * Mathf.Deg2Rad) + 0.4f;
                    P(mTerrace, mbCube, pc, new Vector3(wd, 0.4f, len), rot * Quaternion.Euler(-ang, 0, 0));
                    MbBegin(S, "Rufaro Crowd", false);
                    var faceIn = rot * Quaternion.Euler(0, 180f, 0);
                    for (int row = 0; row < 12; row++)
                    {
                        float r = r0 + 1.2f + row * (r1 - r0 - 2.4f) / 11f, yy = y0 + (r - r0) * slope + 0.2f / Mathf.Cos(ang * Mathf.Deg2Rad);
                        float hw = r * Mathf.Tan(7.5f * Mathf.Deg2Rad);
                        for (float x = -hw + 0.4f; x < hw - 0.3f; x += 0.75f)
                        {
                            if (rng.NextDouble() > 0.45) continue;
                            mbM = Matrix4x4.TRS(bowl + rot * new Vector3(x, yy, r), faceIn, Vector3.one);
                            Card(Vector3.zero, Rnd(0.92f, 1.05f), Rnd(-10f, 10f));
                            mbM = Matrix4x4.identity;
                        }
                    }
                }
                MbCount(S, "bowl crowd cards", b13Cards);
            }
            for (int k = 0; k < 4; k++)
            {
                var rot = Quaternion.Euler(0, 45f + k * 90f, 0);
                var p = bowl + rot * new Vector3(0, 0, 77f);
                Place(S, "Floodlight Masts", "floodlight masts", p, rot * Quaternion.Euler(0, 180f, 0), 2.2f, 2.2f, () => Mast(32f), false);
            }
            MbCount(S, "stadium bowl"); MbCount(S, "floodlight towers", 4);
            Billboard(S, 1040f, 1, "ZUVA COLA", mRed, Palette.ZimRed, 3f);
        }
        // --- Market Chicane (1100–1250): stalls hard up against the fence, market hall, MBARE MUSIKA banner gantry, crowd ---
        {
            string S = "Market Chicane";
            foreach (int side in new[] { -1, 1 })
                for (int k = 0; k < 10; k++)
                {
                    var pos = Spot(1110f + k * 13f, side, 0.1f, out var face);
                    Place(S, "Market Stalls", "stalls", pos, face, 4.2f, 3.2f, () => Stall(true), false);
                }
            Place(S, "Market Hall", "market hall", new Vector3(40f, 0, 300f), Quaternion.Euler(0, 20, 0), 60f, 30f, () =>
            {
                // A080 (B12): Mbare Musika is a steel portal-frame shed with a corrugated roof and open sides, not the Troyes hall
                {
                    const float L = 60f, half = 14f, eave = 5.2f, rise = 3.0f;
                    var shedRoof = SaveMesh(B12ShedRoof(L + 1.2f, half + 1.0f, rise + 1.0f * rise / half), "B12ShedRoof");
                    P(b12Roofs[2], shedRoof, new Vector3(0, eave - 1.0f * rise / half + 0.32f, 0), Vector3.one);

                    float rl = Mathf.Sqrt(half * half + rise * rise), ra = Mathf.Atan2(rise, half) * Mathf.Rad2Deg;
                    for (int q = 0; q <= 10; q++)
                    {
                        float x = -L / 2f + q * L / 10f;
                        foreach (int sd in new[] { -1, 1 })
                        {
                            P(b12Cement, mbCube, new Vector3(x, 0.6f, sd * half), new Vector3(0.45f, 1.2f, 0.45f));            // concrete plinth
                            P(mBars, mbCube, new Vector3(x, eave / 2f + 0.6f, sd * half), new Vector3(0.25f, eave - 1.2f, 0.3f)); // steel column
                            P(mBars, mbCube, new Vector3(x, eave + rise / 2f + 0.1f, sd * half / 2f), new Vector3(0.2f, 0.45f, rl), Quaternion.Euler(sd * ra, 0, 0)); // rafter
                            P(mBars, mbCube, new Vector3(x, eave - 0.5f, sd * (half - 1.0f)), new Vector3(0.12f, 0.12f, 2.6f), Quaternion.Euler(sd * -40f, 0, 0)); // haunch brace
                        }
                    }
                    for (int pp = 0; pp <= 6; pp++) foreach (int sd in new[] { -1, 1 })   // purlins
                        P(mBars, mbCube, new Vector3(0, eave + 0.35f + rise * pp / 6f, sd * half * (1f - pp / 6f)), new Vector3(L, 0.1f, 0.08f));
                    // long concrete trading tables under the roof, produce heaps, a few parasols at the open ends
                    var keepH = mbCur; MbBegin(S, "Market Hall Props", false);   // B12 load: floor slab + tables in the no-shadow group (roof + steel keep the shadow)
                    P(b12Cement, mbCube, new Vector3(0, 0.08f, 0), new Vector3(L + 2f, 0.16f, 2f * half + 2f));   // floor slab
                    for (int row = -2; row <= 2; row++)
                        for (int q = 0; q < 6; q++)
                        {
                            float x = -24f + q * 9.6f, z = row * 5f;
                            P(b12Cement, mbCube, new Vector3(x, 0.45f, z), new Vector3(7.5f, 0.9f, 1.4f));
                        }
                    mbCur = keepH;
                    for (int q = 0; q < 4; q++) foreach (int sd in new[] { -1, 1 }) P(mBars, mbCyl, new Vector3(sd * (L / 2f + 4f), 1.1f, -9f + q * 6f), new Vector3(0.05f, 2.2f, 0.05f));
                    MbBegin(S, "Market Hall Props", false);   // B12 load: produce + parasol canopies cast no shadow, 3 materials
                    for (int row = -2; row <= 2; row++)
                        for (int q = 0; q < 6; q++)
                        {
                            float x = -24f + q * 9.6f, z = row * 5f;
                            for (int j = 0; j < 10; j++) P(b12rng.Next(2) == 0 ? mRed : mOrng, mbSphS, new Vector3(x + R12(-3.3f, 3.3f), 1.0f, z + R12(-0.45f, 0.45f)), new Vector3(R12(0.4f, 0.7f), R12(0.2f, 0.35f), R12(0.4f, 0.6f)));
                        }
                    for (int q = 0; q < 4; q++) foreach (int sd in new[] { -1, 1 })
                    {
                        var cp = new Vector3(sd * (L / 2f + 4f), 0, -9f + q * 6f);
                        P(b12Fabric[0], b12Canopy, cp + Vector3.up * 1.75f, Vector3.one * 2.6f, Quaternion.Euler(0, q * 13f, 0));
                    }
                    M("lorry", new Vector3(20f, 0, 2f + half + 6f), 0f, 1f);
                    for (int q = 0; q < 6; q++) M("fruit_boxes", new Vector3(-13.5f + q * 2.6f, 0, half + 3f), 0f);
                    return;
                }
                if (UseModel("market_hall_musika") && M("market_hall_musika", Vector3.zero) != null)
                {
                    M("lorry", new Vector3(20f, 0, 2f), 0f, 1f);                                       // loading bay beside the hall
                    for (int q = 0; q < 8; q++) M("fruit_boxes", new Vector3(-13.5f, 0, -9f + q * 2.6f), 90f);
                    for (int q = 0; q < 4; q++) M("worker_walk", new Vector3(16.5f + (q % 2) * 1.5f, 0, -5f + q * 3f), q % 2 == 0 ? 0f : 180f);
                    return;
                }
                for (int x = -30; x <= 30; x += 10) foreach (float z in new[] { -15f, 15f }) P(mGalv, mbCube, new Vector3(x, 3f, z), new Vector3(0.4f, 6f, 0.4f));
                P(mRust, mbCube, new Vector3(0, 6.6f, -7.6f), new Vector3(62f, 0.1f, 16f), Quaternion.Euler(-9f, 0, 0));
                P(mRust, mbCube, new Vector3(0, 6.6f, 7.6f), new Vector3(62f, 0.1f, 16f), Quaternion.Euler(9f, 0, 0));
                for (int k = 0; k < 14; k++) P(produce[k % 4], mbSph, new Vector3(-26f + k * 4f, 0.4f, Rnd(-10f, 10f)), new Vector3(2.2f, 0.9f, 1.6f));
            });
            // overhead banner gantry at arc 1150: posts outside the walls, beam + banner above 5.5 m
            {
                int i = Idx(1150f);
                float pl = wallFace(i, -1) + thick(i, -1) + 2f, pr = wallFace(i, 1) + thick(i, 1) + 2f;
                var rot = Quaternion.LookRotation(tan[i]);
                // A092 (B13): lattice gantry legs + box-truss beam, printed F7b MBARE MUSIKA banner both faces (no TMP), no shadow
                pl += 0.6f; pr += 0.6f;
                MbBegin(S, "Banner Gantry", false);
                var mid = center[i] + right[i] * (pr - pl) / 2f;
                float span = pl + pr;
                foreach (var lp in new[] { center[i] - right[i] * pl, center[i] + right[i] * pr })
                { mbM = Matrix4x4.TRS(lp, rot, Vector3.one); Lattice(8.2f, 0.4f, 0.4f, 1.4f, 0.12f, 0.05f); P(b12Cement, mbCube, new Vector3(0, 0.15f, 0), new Vector3(1.3f, 0.3f, 1.3f)); }
                // beam: 4 chords along `right`, diagonals between the chord pairs
                mbM = Matrix4x4.TRS(mid, Quaternion.LookRotation(right[i]), Vector3.one);   // local z = across the road
                foreach (float cy in new[] { 7.6f, 8.2f }) foreach (float cx in new[] { -0.4f, 0.4f }) Strut(mSteel, new Vector3(cx, cy, -span / 2f), new Vector3(cx, cy, span / 2f), 0.1f);
                int nbay = Mathf.RoundToInt(span / 1.4f);
                for (int q = 0; q < nbay; q++)
                {
                    float z0 = -span / 2f + span * q / nbay, z1 = -span / 2f + span * (q + 1) / nbay;
                    foreach (float cx in new[] { -0.4f, 0.4f }) Strut(mSteel, new Vector3(cx, 7.6f, z0), new Vector3(cx, 8.2f, z1), 0.05f);
                    Strut(mSteel, new Vector3(-0.4f, 8.2f, z0), new Vector3(0.4f, 8.2f, z1), 0.05f);
                }
                float bh = Mathf.Min(2.4f, (span - 3f) / 4f), bw = bh * 4f;
                mbM = Matrix4x4.TRS(mid, rot, Vector3.one);   // local +z = along travel
                P(mSteelDark, mbCube, new Vector3(0, 7.45f - bh / 2f - 0.1f, 0), new Vector3(bw + 0.2f, bh + 0.2f, 0.06f));
                P(mBannerP, b13Banner, new Vector3(0, 7.45f - bh / 2f - 0.1f, -0.04f), new Vector3(bw, bh, 1f), Quaternion.Euler(0, 180f, 0));   // approach face
                P(mBannerP, b13Banner, new Vector3(0, 7.45f - bh / 2f - 0.1f, 0.04f), new Vector3(bw, bh, 1f));                                  // far face
                for (int q = 0; q < 4; q++) Strut(mSteelDark, new Vector3(-bw / 2f + q * bw / 3f, 7.45f, 0), new Vector3(-bw / 2f + q * bw / 3f, 7.6f, 0), 0.04f);
                mbM = Matrix4x4.identity;
                MbCount(S, "banner gantry");
            }
            foreach (var s in new[] { 1120f, 1175f, 1230f }) { var cp = Spot(s, s < 1200f ? -1 : 1, 3.5f, out var cf); CrowdBlock(S, cp, cf); }
            // T18: tall market parasols behind the stalls (canopy 4.4 m) so the market reads over the 1.8 m Durawall
            foreach (int side in new[] { -1, 1 })
                for (int k = 0; k < 6; k++)
                {
                    var tm = tarps[k % tarps.Length];
                    Place(S, "Market Parasols", "market parasols", Spot(1112f + k * 22f + (side > 0 ? 11f : 0f), side, 4.2f, out var pf), pf, 3.4f, 3.4f, shadows: false, build: () =>
                    {
                        P(mBars, mbCyl, new Vector3(0, 2.2f, 0), new Vector3(0.07f, 4.4f, 0.07f));
                        Canopy(b12Fabric[(k + (side > 0 ? 1 : 0)) % b12Fabric.Length], new Vector3(0, 3.6f, 0), 3.6f, k * 11f);   // A082
                    });
                }
        }
        // --- Kombi Rank (1250–1570, heading west at z ≈ 395): mural + ZESA poles inside (south), the rank outside (north) ---
        {
            string S = "Kombi Rank";
            // A093 (B13): painted mural panels of varied width (4–8 m) on stucco: 4 F7b-style flag/chevron/zigzag designs with
            // sun fade, peel to the plaster, rain streaks and foot grime (b13_mural_atlas), random crop per panel
            for (float ms = 1290f; ms < 1530f;)
            {
                float mw = Mathf.Round(Rnd(4f, 7f) * 2f) / 2f; int mv = rng.Next(4); float u0 = Rnd(0f, 1f - mw / 7.4f);   // 4 m tall: the painted wall shows over the 2.4 m fence
                var pos = Spot(ms + mw / 2f, -1, 0.2f, out var face);
                var mq = B13Quad(Inset((mv % 2) * 0.5f + u0 * 0.5f, 1f - (mv / 2 + 1) * 0.5f, 0.5f * mw / 7.4f, 0.5f, 0.001f));
                float mwc = mw;
                Place(S, "Mural Wall", "mural panels", pos, face, mw + 0.1f, 0.4f, () =>
                {
                    P(duraPaint[0], mbCube, new Vector3(0, 2.0f, 0), new Vector3(mwc + 0.02f, 4.0f, 0.25f));
                    P(b12Cement, mbCube, new Vector3(0, 4.06f, 0), new Vector3(mwc + 0.06f, 0.12f, 0.32f));   // coping
                    P(mMural, mq, new Vector3(0, 1.98f, 0.13f), new Vector3(mwc, 3.7f, 1f));
                });
                ms += mw;
            }
            Zesa(S, 1280f, 1550f, -1, 30f, 2.2f);
            // 14 kombis at 30° in two rows, 3 rank shelters, 20 touts/passengers
            for (int k = 0; k < 14; k++)
            {
                var pos = Spot(1300f + (k % 7) * 9f + (k / 7) * 4f, 1, 3f + (k / 7) * 8f, out var face);
                Place(S, "Rank Kombis", "kombis", pos, face * Quaternion.Euler(0, 120f, 0), 2.6f, 5.2f, () => Kombi(rng.NextDouble() < 0.5));
            }
            for (int k = 0; k < 3; k++)
            {
                var pos = Spot(1380f + k * 14f, 1, 5f, out var face);
                Place(S, "Rank Shelters", "rank shelters", pos, face, 10f, 4f, () =>
                {
                    foreach (var c in new[] { new Vector2(-4.5f, -1.6f), new Vector2(4.5f, -1.6f), new Vector2(-4.5f, 1.6f), new Vector2(4.5f, 1.6f) })
                        P(mBars, mbCube, new Vector3(c.x, 1.5f, c.y), new Vector3(0.12f, 3f, 0.12f));
                    foreach (float x in new[] { -4.5f, 0f, 4.5f }) P(mBars, mbCube, new Vector3(x, 3.02f, 0), new Vector3(0.1f, 0.14f, 3.9f), Quaternion.Euler(-6f, 0, 0));   // A082: steel rafters
                    P(b12Roofs[(k + 2) % 3], mbCube, new Vector3(0, 3.12f, 0), new Vector3(10.4f, 0.03f, 4.4f), Quaternion.Euler(-6f, 0, 0));
                    P(b12Cement, mbCube, new Vector3(0, 0.03f, 0), new Vector3(10.4f, 0.06f, 4.4f));
                    P(concrete, mbCube, new Vector3(0, 0.25f, 1.2f), new Vector3(8f, 0.5f, 0.5f));
                });
            }
            { var cp = Spot(1440f, 1, 2.5f, out var cf); CrowdBlock(S, cp, cf); }
            // tuckshops with hand-painted fictional signs + vendor umbrellas along the rank
            string[] shops = { "TINO'S TUCKSHOP", "AIRTIME * BREAD", "MAI RUDO SPAZA", "KOMBI KING TYRES" };
            for (int k = 0; k < 4; k++)
            {
                var pos = Spot(1460f + k * 22f, 1, 1.0f, out var face);
                if (UseModel("kiosk") && SceneryAssets.Available("brick_shop"))
                {
                    // B09 (A061): kiosks keep the kiosk model with an F7b painted corrugated signboard on the roof edge;
                    // the old yellow module pair becomes the N1b brick shopfront with a signboard over the door.
                    bool kiosk = k % 2 == 0; int kk = k;
                    var sm = SignMat(k % 4);
                    var pm = Place(S, "Tuckshops", kiosk ? "tuckshops (kiosk)" : "tuckshops (brick shop)", pos, face, kiosk ? 4.4f : 7.2f, kiosk ? 4.6f : 7.5f, () =>
                    {
                        if (kiosk)
                        {
                            Dust(M("kiosk", Vector3.zero, 0f, 1f, new[] { wallCols[kk % 3], kk % 4 == 0 ? Palette.ZimYellow : Palette.Mbare.TarpRed, Palette.Mbare.TinGalv, Palette.Mbare.TarpBlue }), 0.22f);
                            KioskKit();
                            foreach (float x in new[] { -1.3f, 1.3f }) P(mBars, mbCube, new Vector3(x, 3.15f, 1.95f), new Vector3(0.06f, 1.4f, 0.06f));
                            SignBoard(sm, new Vector3(0, 3.35f, 2.0f), 3.4f, 1.27f);
                        }
                        else
                        {
                            M("brick_shop", Vector3.zero, 0f, 1f);
                            SignBoard(sm, new Vector3(0, 3.35f, B9ShopFront + 0.06f), 4.2f, 1.58f);
                        }
                    });
                    if (pm.HasValue) b9Occ.Add((pm.Value + face * new Vector3(0, 0, -0.5f), kiosk ? 2.9f : 5.6f));
                    continue;
                }
                if (UseModel("kiosk") && UseModel("township_shop"))
                {
                    bool kiosk = k % 2 == 0; int kk = k;
                    var pm = Place(S, "Tuckshops", kiosk ? "tuckshops (kiosk)" : "tuckshops (shop pair)", pos, face, kiosk ? 4.4f : 6.4f, kiosk ? 4.6f : 3.8f, () =>
                    {
                        if (kiosk) M("kiosk", Vector3.zero, 0f, 1f, new[] { wallCols[kk % 3], kk % 4 == 0 ? Palette.ZimYellow : Palette.Mbare.TarpRed, Palette.Mbare.TinGalv, Palette.Mbare.TarpBlue });
                        else foreach (float x in new[] { -1.5f, 1.5f }) M("township_shop", new Vector3(x, 0, 0), 0f, 1f, new[] { x < 0 ? Palette.ZimYellow : Palette.Mbare.TarpBlue, Palette.Mbare.TinGalv });
                    });
                    if (pm.HasValue)
                        MbText(signs, shops[k], pm.Value + face * (kiosk ? new Vector3(0, 2.55f, 2.15f) : new Vector3(0, 2.9f, 1.75f)), face * Quaternion.Euler(0, 180f, 0), new Vector2(kiosk ? 3.6f : 5.4f, 0.6f), Palette.Mbare.TarpRed, 4f);
                    continue;
                }
                var placed = Place(S, "Tuckshops", "tuckshops", pos, face, 5.2f, 3.6f, () =>
                {
                    P(plasters[k % 3], mbCube, new Vector3(0, 1.4f, 0), new Vector3(5f, 2.8f, 3.4f));
                    P(mRust, mbCube, new Vector3(0, 2.95f, -0.3f), new Vector3(5.6f, 0.08f, 4.4f), Quaternion.Euler(-6f, 0, 0));
                    P(mGlass, mbCube, new Vector3(0, 1.3f, 1.72f), new Vector3(2f, 1f, 0.04f));
                    P(mYel, mbCube, new Vector3(0, 2.35f, 1.73f), new Vector3(4.6f, 0.7f, 0.04f));
                });
                if (placed.HasValue)
                    MbText(signs, shops[k], placed.Value + face * new Vector3(0, 2.35f, 1.77f), face * Quaternion.Euler(0, 180f, 0), new Vector2(4.4f, 0.65f), Palette.Mbare.TarpRed, 4f);
            }
            for (int k = 0; k < 4; k++) Place(S, "Umbrellas", "vendor umbrellas", Spot(1455f + k * 22f, 1, 5.5f, out var f1), f1, 2.6f, 2.6f, () => Umbrella(tarps[k % 4]), false);
            // parked cars between the tuckshops (generic traffic pack), parallel to the road
            {
                string[] cars = { "car_sedan", "car_pickup", "car_hatchback", "car_minivan", "car_wagon" };
                for (int k = 0; k < 5; k++)
                    if (UseModel(cars[k]))
                    {
                        string ck = cars[k];
                        Place(S, "Parked Cars", "parked cars", Spot(1449f + k * 22f, 1, 1.2f, out var cf2), cf2 * Quaternion.Euler(0, 90f, 0), 2.3f, 5.4f, () => Dust(M(ck, Vector3.zero)));
                    }
            }
            // second row of flats as a northern skyline
            for (int k = 0; k < 3; k++)
                Place(S, "Flats", "flats (3-storey)", new Vector3(-60f - k * 70f, 0, 500f), Quaternion.identity, 42f, 15f, () => Flats(plasters[k], false), false);   // B12 load: ~100 m behind the rank, no shadow pass
        }
        // --- Jacaranda Hairpin (1570–1700): avenue of 8 jacarandas inside, tyre wall + crowd + flag outside ---
        {
            string S = "Jacaranda Hairpin";
            // inside of the hairpin = left; walk the inside of both legs
            for (int k = 0; k < 8; k++) { var pos = Spot(1575f + k * 16f, -1, 4.5f, out _); PlaceTree(S, pos, true); }
            // T18: the avenue starts on the approach, on both sides, close behind the wall so the canopies overhang it
            for (int k = 0; k < 6; k++) foreach (int sd in new[] { -1, 1 }) { var pos = Spot(1470f + k * 18f + (sd > 0 ? 9f : 0f), sd, UseModel("jacaranda") ? 3.8f : 1.2f, out _); PlaceTree(S, pos, true); }
            // A059: overlapping pairs on the approach (second tree set back + offset), a gap every third bay, lilac filler behind both rows
            for (int k = 0; k < 6; k++) if (k % 3 != 2) foreach (int sd in new[] { -1, 1 }) PlaceTree(S, Spot(1477f + k * 18f + (sd > 0 ? 9f : 0f), sd, 8.5f, out _), true);
            for (int k = 0; k < 7; k++) foreach (int sd in new[] { -1, 1 })
                if (RoleTree("mbare_jac_filler", Spot(1468f + k * 21f + (sd > 0 ? 10f : 0f), sd, 14f, out _), fillIdx++, 9f, 0.05f, false)) MbCount(S, "jacaranda filler (model)");
            for (int k = 0; k < 6; k++) if (RoleTree("mbare_jac_filler", Spot(1582f + k * 20f, -1, 12f, out _), fillIdx++, 9f, 0.05f, false)) MbCount(S, "jacaranda filler (model)");
            TyreStacks(S, 1600f, 1690f, 1);
            { var cp = Spot(1630f, 1, 3f, out var cf); CrowdBlock(S, cp, cf, 15); cp = Spot(1650f, 1, 3f, out cf); CrowdBlock(S, cp, cf, 15); }
            Place(S, "Flags", "flags", Spot(1665f, 1, 2f, out var ff), ff, 3.5f, 0.5f, () => Flag(6f));
        }
        // --- Flats Carousel / ZESA bends (1700–1990): 3 flats inside (east), single-storey houses + painted walls + ZESA outside ---
        {
            string S = "Flats / ZESA";
            Material[] fl = { mTerra, mOchre, mMint };
            float[] fs = { 1740f, 1820f, 1900f };
            for (int k = 0; k < 3; k++)
            {
                var pos = Spot(fs[k], -1, 9f, out var face);
                Place(S, "Flats", "flats (3-storey)", pos, face * Quaternion.Euler(0, 180, 0), 42f, 15f, () => Flats(fl[k], false));
            }
            // A060/A062 (B09): township plots instead of the module boxes — N1b house (tin roof / plastered, 2-storey extension 1 in 3),
            // precast durawall on 3 sides, steel swing gate, burglar bars, yard tree every 3rd plot, a car in some drives.
            // Two rows back to back (the back row faces the next street), so the block reads from above too.
            bool plotModels = RealismAssets.Any("mbare_house");
            // A077 (B12): two more rows (a street, then another back-to-back pair) so the block reads as a roofscape from above
            float[] rowOff = { 7.5f, 22f, 40f, 54.5f };
            // B13 (A060/A062): on the inside of the bends the back rows fan into each other — drop any plot whose 13 × 14 m
            // footprint overlaps an earlier plot by more than ~1 m (SAT on 12.2 × 13 m boxes; shared side walls may touch; front rows win)
            var plotBoxes = new List<(Vector3 c, Vector3 ax, Vector3 az)>();
            bool PlotFree(Vector3 c, Quaternion r)
            {
                Vector3 ax = r * Vector3.right, az = r * Vector3.forward; ax.y = 0; az.y = 0;
                foreach (var o in plotBoxes)
                {
                    bool sep = false;
                    foreach (var axis in new[] { ax, az, o.ax, o.az })
                    {
                        float d = Mathf.Abs(Vector3.Dot(c - o.c, axis));
                        float ra = 6.1f * Mathf.Abs(Vector3.Dot(ax, axis)) + 6.5f * Mathf.Abs(Vector3.Dot(az, axis));
                        float rb = 6.1f * Mathf.Abs(Vector3.Dot(o.ax, axis)) + 6.5f * Mathf.Abs(Vector3.Dot(o.az, axis));
                        if (d >= ra + rb) { sep = true; break; }
                    }
                    if (!sep) return false;
                }
                plotBoxes.Add((c, ax, az)); return true;
            }
            int plotsDropped = 0;
            for (int row = 0; row < (plotModels ? 4 : 1) && plotModels; row++)
                for (int k = 0; k < 18; k++)
                {
                    int hk = k + row * 18; bool back = row % 2 == 1;
                    Vector3? placed = null; var rot = Quaternion.identity;
                    // B13: re-space before dropping — slide the plot up to ±7 m along the street / 4 m further back
                    foreach (float dOff in new[] { 0f, 4f })
                    {
                        foreach (float dArc in new[] { 0f, 4f, -4f, 7f, -7f })
                        {
                            var pos = Spot(1716f + k * 14.5f + row * 3f + dArc, 1, rowOff[row] + dOff, out var face);
                            var r0 = back ? face * Quaternion.Euler(0, 180f, 0) : face; rot = r0;
                            placed = Place(S, row > 0 ? "Houses Back" : "Houses", "township plots", pos, r0, 13f, 14f, () => Plot(hk, back), row == 0,
                                           accept: c => PlotFree(c, r0));
                            if (placed.HasValue) break;
                        }
                        if (placed.HasValue) break;
                    }
                    if (!placed.HasValue) plotsDropped++;
                    if (placed.HasValue && hk % 3 == 1 && row < 2)
                    {
                        var yp = placed.Value + rot * new Vector3(hk % 2 == 0 ? 4.3f : -4.3f, 0, -5f);
                        if (RoleTree("mbare_yard_tree", yp, hk, 6f, back ? 0.035f : 0.025f, !back)) MbCount(S, "yard trees (model)");
                    }
                }
            for (int k = 0; k < 12 && !plotModels; k++)
            {
                var pos = Spot(1715f + k * 22f, 1, 5f, out var face);
                var pl = plasters[rng.Next(3)];
                int hk = k;
                Place(S, "Houses", "single-storey houses", pos, face, 8.4f, 7.4f, () =>
                {
                    if (UseModel("township_house") && UseModel("township_house_gate") && UseModel("township_house_steps"))
                    {
                        Color roof = hk % 4 == 3 ? Palette.Mbare.TinRust : Palette.Mbare.TinGalv;
                        M("township_house", new Vector3(-1.45f, 0, 0), 0f, 1f, new[] { wallCols[hk % 3], roof });
                        M(hk % 2 == 0 ? "township_house_gate" : "township_house_steps", new Vector3(1.45f, 0, 0), 0f, 1f, new[] { wallCols[(hk + 1) % 3] });
                    }
                    else House(pl);
                    var wall = k % 2 == 0 ? mYel : (k % 3 == 0 ? mBlue : mGreen);
                    P(wall, mbCube, new Vector3(0, 0.75f, 3.2f), new Vector3(8f, 1.5f, 0.2f));   // painted boundary wall
                });
            }
            MbCount(S, "plots dropped (overlap, B13)", plotsDropped);
            Zesa(S, 1710f, 1980f, 1, 32f, 0.3f);
        }
        // --- Kopje Corner (1990–2140): SUNSCAR RUN billboard + giant flag inside, tyre wall + crowd + balancing rocks outside ---
        {
            string S = "Kopje Corner";
            Billboard(S, 2040f, -1, "SUNSCAR RUN", mYel, Palette.ZimBlack, 3f, 14f);
            Place(S, "Flags", "giant flag", Spot(2080f, -1, 3f, out var gf), gf, 7f, 1f, () =>
            {
                P(mSteel, mbCyl, new Vector3(0, 6f, 0), new Vector3(0.22f, 12f, 0.22f));
                P(mSteelDark, mbSph, new Vector3(0, 12.1f, 0), Vector3.one * 0.3f);
                P(mFlagC, b13FlagStrip, new Vector3(3.1f, 10.3f, 0), new Vector3(-6f, 3f, 1f));
            });
            TyreStacks(S, 2030f, 2130f, 1);
            { var cp = Spot(2060f, 1, 3f, out var cf); CrowdBlock(S, cp, cf, 15); cp = Spot(2085f, 1, 3f, out cf); CrowdBlock(S, cp, cf, 15); }
            foreach (var s in new[] { 2000f, 2110f }) PlaceTree(S, Spot(s, -1, 6f, out _), false);
            Place(S, "Balancing Rocks", "balancing rocks", new Vector3(-440f, 0, 30f), Quaternion.Euler(0, 30, 0), 12f, 12f, () =>
            {
                if (UseModel("boulder_09") && UseModel("boulder_05"))
                {
                    var r0 = M("boulder_09", Vector3.zero, 0f, 4.5f);
                    float top = r0 ? r0.GetComponentsInChildren<Renderer>().Max(x => x.bounds.max.y) : 5f;
                    var r1 = M("boulder_05", new Vector3(0.6f, top * 0.9f, 0.3f), 40f, 3.2f);
                    float top2 = r1 ? r1.GetComponentsInChildren<Renderer>().Max(x => x.bounds.max.y) : top + 3f;
                    M("boulder_03", new Vector3(0.2f, top2 * 0.94f, 0.4f), 75f, 2.2f);
                    return;
                }
                P(rock, mbSph, new Vector3(0, 2.5f, 0), new Vector3(11f, 5f, 9f));
                P(rock, mbSph, new Vector3(0.8f, 6.6f, 0.3f), new Vector3(6.5f, 3.6f, 5.5f), Quaternion.Euler(0, 40, 8));
                P(rock, mbSph, new Vector3(0.2f, 9.6f, 0.5f), new Vector3(3.6f, 2.6f, 3.2f), Quaternion.Euler(0, 75, -6));
            });
        }

        // ================= Phase 2 (docs/PHASE23_INTEGRATION_PLAN.md §3): vehicles, street furniture, wall visuals, scatter =================
        {
            // --- wall visuals over the collider ribbons (visual only; the WallV colliders are untouched) ---
            MbWall WT(int i, int side) { var sc = MbSectors[MbSectorAt(arc[i], L)]; return side < 0 ? sc.wallL : sc.wallR; }
            string SN(int i) => MbSectors[MbSectorAt(arc[i], L)].name;
            bool jm = InstParts("jersey", null, out _, out _, out var jb);
            bool tm = InstParts("tyre_stack", null, out _, out _, out var tb);
            bool dm = InstParts("durawall_panelstyle_a", null, out _, out _, out var db);
            bool cm = InstParts("chainlink_fence_straight", null, out _, out _, out var cb);
            int nJ = 0, nT = 0, nD = 0, nC = 0, nG = 0;
            foreach (int side in new[] { -1, 1 })
            {
                float acc = 0f; MbWall last = (MbWall)(-1); int q = 0;
                for (int i = 0; i < n; i++)
                {
                    var type = WT(i, side);
                    int j = (i + 1) % n;
                    float seg = Vector3.Distance(center[i], center[j]);
                    if (type != last) { acc = 0f; last = type; }
                    float pitch = type == MbWall.Jersey ? 1.8f : type == MbWall.Tyre ? 1.0f : type == MbWall.Durawall ? 4.0f : 3.05f;
                    acc += seg;
                    if (acc < pitch) continue;
                    acc -= pitch; q++;
                    float th = thick(i, side);
                    Vector3 dir = tan[i]; dir.y = 0; dir.Normalize();
                    var rot = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 90f, 0);   // model X (long axis) along the wall
                    float mid = wallFace(i, side) + th / 2f;
                    Vector3 Wp(float off) => center[i] + right[i] * side * off;
                    if (type == MbWall.Jersey && jm)
                    {
                        MbBegin(SN(i), "Wall Models Jersey", true, exempt: true);
                        PI("jersey", Matrix4x4.TRS(Wp(mid), rot, new Vector3(pitch / jb.size.x, 1.0f / jb.size.y, th / jb.size.z)));
                        nJ++;
                    }
                    else if (type == MbWall.Tyre && tm)
                    {
                        MbBegin(SN(i), "Wall Models Tyres", false, exempt: true);
                        // B14 (A103/A104): the model's own painted tops (primitive red/white discs dropped), stack height 0.88–1.15×,
                        // free yaw + a lean, and a scuffed old stack in every 5th slot, so no two neighbours repeat
                        mbM = Matrix4x4.identity;
                        float hy = 0.88f + ((q * 37) % 7) * 0.045f, yaw = q * 47f + ((q * 13) % 23);
                        var lean = Quaternion.Euler(((q * 7) % 5 - 2) * 0.8f, yaw, ((q * 11) % 5 - 2) * 0.8f);
                        if (q % 5 == 3 && InstParts("tyre_stack_old", null, out _, out _, out var tob))
                        {
                            float so = 0.98f / Mathf.Max(tob.size.x, tob.size.z);
                            PI("tyre_stack_old", Matrix4x4.TRS(Wp(mid), lean, new Vector3(so, so * hy * 0.9f, so)));
                        }
                        else
                        {
                            float s = 0.98f / Mathf.Max(tb.size.x, tb.size.z);
                            PI("tyre_stack", Matrix4x4.TRS(Wp(mid), lean, new Vector3(s, s * hy, s)));
                        }
                        nT++;
                    }
                    else if (type == MbWall.Durawall && dm)
                    {
                        MbBegin(SN(i), "Wall Models Durawall", true, exempt: true);
                        var seg0 = center[i] - dir * (pitch / 2f);
                        PI(q % 3 == 2 ? "durawall_panelstyle_b" : "durawall_panelstyle_a", Matrix4x4.TRS(Wp(wallFace(i, side) + 0.05f + db.size.z / 2f) - dir * (pitch / 2f), rot, new Vector3(pitch / db.size.x, 1f, 1f)));
                        PI("durawall_post_concrete", Matrix4x4.TRS(Wp(wallFace(i, side) + 0.1f), rot, Vector3.one));
                        nD++;
                        if (q % 6 == 2)   // A083 (B12): fictional graffiti on ~1 panel in 4, road face, varied size and height
                        {
                            MbBegin(SN(i), "Graffiti", false, exempt: true);
                            mbM = Matrix4x4.identity;
                            float gw = 2.6f + (q % 3) * 0.4f;
                            var gr = Quaternion.LookRotation(-right[i] * side);
                            P(b12Graffiti[(SN(i).Length + (q / 6) % 2) % b12Graffiti.Length], signQuad, Wp(wallFace(i, side) + 0.035f) - dir * (pitch / 2f) + Vector3.up * (0.25f + gw / 4f + (q % 2) * 0.1f), new Vector3(gw, gw / 2f, 1f), gr);
                            nG++;
                        }
                    }
                    else if (type == MbWall.Striped && cm)
                    {
                        MbBegin(SN(i), "Catch Fence", false, exempt: true);
                        PI("chainlink_fence_straight", Matrix4x4.TRS(Wp(mid) + Vector3.up * 1.0f - dir * (pitch / 2f), rot, new Vector3(pitch / cb.size.x, 1f, 1f)));
                        nC++;
                    }
                }
            }
            log.AppendLine($"wall models (visual only, colliders unchanged): {nJ} jersey, {nT} tyre stacks, {nD} durawall panels+posts, {nC} catch-fence panels, {nG} graffiti decals");

            // --- Mbare Musika long-distance bus terminus: 6 buses nose-in behind the grandstand, plus waiting passengers ---
            {
                string S = "Musika Straight";
                for (int k = 0; k < 6 && UseModel("town_bus"); k++)
                {
                    float s = 300f + (k / 3) * 60f;
                    var pos = Spot(s, 1, 15f + (k % 3) * 1.4f, out var face);   // B14 (A097): staggered noses
                    pos += face * Vector3.right * ((k % 3) * 5.6f);   // 5.6 m angled-bay pitch along the kerb (Spot snaps to 2 m samples)
                    if (k % 3 == 0)
                    {   // B14 (A097): one steel rank canopy over each 3-bay row (galvanised roof on lattice posts, cast slab)
                        var keepG = mbCur; MbBegin(S, "Bus Shelters", true);
                        mbM = Matrix4x4.TRS(pos + face * new Vector3(5.6f, 0, 0f), face, Vector3.one);
                        foreach (float x in new[] { -11.6f, 11.6f }) foreach (float z in new[] { -4.2f, 4.2f })
                            P(mSteel, mbCube, new Vector3(x, 2.5f, z), new Vector3(0.22f, 5.0f, 0.22f));
                        foreach (float x in new[] { -11.6f, -3.9f, 3.9f, 11.6f }) P(mSteel, mbCube, new Vector3(x, 5.05f, 0), new Vector3(0.16f, 0.3f, 9f), Quaternion.Euler(4f, 0, 0));
                        foreach (float z in new[] { -4.2f, 4.2f }) P(mSteel, mbCube, new Vector3(0, 4.95f + z * -0.07f, z), new Vector3(23.4f, 0.22f, 0.16f));
                        P(b12Roofs[k % 3], mbCube, new Vector3(0, 5.25f, 0), new Vector3(24f, 0.04f, 9.6f), Quaternion.Euler(4f, 0, 0));
                        P(b12Cement, mbCube, new Vector3(0, 0.03f, 0), new Vector3(23.6f, 0.06f, 9.2f));
                        mbM = Matrix4x4.identity; mbCur = keepG;
                    }
                    Place(S, "Bus Terminus", "town buses", pos, face * Quaternion.Euler(0, -30f, 0), 3.2f, 12.6f, () =>
                    {   // B12 load: the buses stand behind the grandstand (their shadow falls behind it); 20 materials each -> no shadow pass
                        var bgo = Dust(M("town_bus", Vector3.zero), 0.16f);
                        if (bgo) foreach (var br in bgo.GetComponentsInChildren<Renderer>()) br.shadowCastingMode = ShadowCastingMode.Off;
                    });
                    if (k % 3 == 1)
                        for (int pp = 0; pp < 5; pp++)
                        {
                            var ppos = Spot(s + (pp - 2) * 1.6f, 1, 7f + (pp % 2) * 0.8f, out var pf);
                            if (Clear(ppos) < 2.2f) continue;
                            var pg = SceneryAssets.Place("pedestrian_" + (1 + (k * 5 + pp) % 6), ppos, pf.eulerAngles.y + Rnd(-40f, 40f) + 180f, Rnd(0.92f, 1.08f), models);   // A089 (B13): height variety
                            if (pg) { modelCount++; ModelCheck(pg, 4.5f); MbCount(S, "pedestrians (model)"); }
                        }
                }
                if (UseModel("wheelbarrow")) Place(S, "Barrows", "wheelbarrows", Spot(300f, -1, 1.0f, out var wf), wf, 1.2f, 1.8f, () => M("wheelbarrow", Vector3.zero, 90f));
                if (UseModel("signal_pole")) Place(S, "Road Signs", "road signs", Spot(480f, -1, 0.5f, out var sf), sf, 1f, 1f, () => M("signal_pole", Vector3.zero));
                if (UseModel("robot")) Place("Matapi Hairpin", "Robots", "robots", Spot(540f, -1, 1.0f, out var rf), rf, 1.2f, 1.2f, () => Robot());
                if (UseModel("robot")) Place("Matapi Hairpin", "Robots", "robots", Spot(545f, 1, 1.0f, out var rf2), rf2, 1.2f, 1.2f, () => Robot());
                if (UseModel("signal_pole")) Place("Kopje Corner", "Road Signs", "road signs", Spot(2150f, -1, 0.5f, out var sf2), sf2, 1f, 1f, () => M("signal_pole", Vector3.zero));
            }
            // --- Matapi: loose tyres behind KOMBI KING TYRES ---
            {
                string[] tk = { "tyres_tirepile1", "tyres_tirestack1", "tyres_tirepile2", "tyres_tire5", "tyres_tirecluster1" };
                for (int k = 0; k < 8; k++)
                    if (UseModel(tk[k % 5])) Place("Matapi Hairpin", "Tyre Piles", "loose tyre piles", Spot(688f + k * 4f, 1, 9f + (k % 2) * 2.5f, out var tf), tf, 3f, 3f, () => M(tk[k % 5], Vector3.zero, k * 50f));
            }
            // --- Market Chicane: robots at the entry, barrows + carts behind the stalls ---
            {
                string S = "Market Chicane";
                foreach (int sd in new[] { -1, 1 })
                    if (UseModel("robot_pedestrian")) Place(S, "Robots", "pedestrian robots", Spot(1100f, sd, 0.5f, out var pf), pf, 1f, 1f, () => M("robot_pedestrian", Vector3.zero, 90f));
                if (UseModel("robot")) Place(S, "Robots", "robots", Spot(1096f, 1, 1.4f, out var rf), rf, 1.2f, 1.2f, () => Robot());
                for (int k = 0; k < 5; k++)
                    if (UseModel("wheelbarrow")) Place(S, "Barrows", "wheelbarrows", Spot(1123f + k * 22f, -1, 4.6f, out var wf), wf * Quaternion.Euler(0, Rnd(-30f, 30f), 0), 1.4f, 1.8f, () => M("wheelbarrow", Vector3.zero, 90f));
                for (int k = 0; k < 3; k++)
                    if (UseModel("vendor_cart")) Place(S, "Carts", "vendor carts", Spot(1112f + k * 44f, 1, 4.6f, out var cf), cf, 2.4f, 2.4f, () => M("vendor_cart", Vector3.zero));
            }
            // --- Kombi Rank: fuel station, robot, motorbikes, passengers under the rank shelters ---
            {
                string S = "Kombi Rank";
                if (UseModel("fuel_station"))
                {
                    // B14 (A101): Msasa Fuels (fictional; F7b canopy fascia, price totem, pump panels), the model's untextured
                    // white/neon materials replaced with weathered paint, cement, galvanised roof and forecourt concrete
                    var fp = Place(S, "Fuel Station", "fuel station", Spot(1420f, 1, 30f, out var ff), ff, 43f, 22.5f, () => MsasaFuels(M("fuel_station", Vector3.zero, 90f)));
                    if (fp.HasValue)
                    {
                        var tp = Spot(1404f, 1, 3.5f, out var tf);
                        Place(S, "Fuel Totem", "fuel price totem", tp, tf, 1.6f, 1.2f, () =>
                        {
                            foreach (float x in new[] { -0.75f, 0.75f }) P(mSteel, mbCube, new Vector3(x, 2.3f, 0), new Vector3(0.14f, 4.6f, 0.14f));
                            P(mMsasa, mbCube, new Vector3(0, 2.75f, 0), new Vector3(1.66f, 3.3f, 0.16f));
                            P(mTotem, b14Full, new Vector3(0, 2.75f, 0.085f), new Vector3(1.6f, 3.2f, 1f));
                            P(mTotem, b14Full, new Vector3(0, 2.75f, -0.085f), new Vector3(1.6f, 3.2f, 1f), Quaternion.Euler(0, 180f, 0));
                            P(b12Cement, mbCube, new Vector3(0, 0.2f, 0), new Vector3(2.0f, 0.4f, 0.6f));
                        });
                    }
                }
                if (UseModel("robot")) Place(S, "Robots", "robots", Spot(1415f, -1, 1.0f, out var rf), rf, 1.2f, 1.2f, () => Robot());
                foreach (float bs in new[] { 1454.3f, 1476.3f })
                    if (UseModel("motorbike")) Place(S, "Motorbikes", "motorbikes", Spot(bs, 1, 0.8f, out var mf), mf * Quaternion.Euler(0, 90f, 0), 1.0f, 2.3f, () => M("motorbike", Vector3.zero, 0f));
                for (int k = 0; k < 3; k++)
                    for (int pp = 0; pp < 5; pp++)
                    {
                        var ppos = Spot(1376f + k * 14f + pp * 1.9f, 1, 8.5f + (pp % 2) * 1.2f, out var pf);   // A089 (B13): further from the racing line (≥ ~20 m)
                        if (Clear(ppos) < 2.2f) continue;
                        var pg = SceneryAssets.Place("pedestrian_" + (1 + (k * 5 + pp) % 6), ppos, pf.eulerAngles.y + Rnd(-50f, 50f) + 180f, Rnd(0.92f, 1.08f), models);
                        if (pg) { modelCount++; ModelCheck(pg, 4.5f); MbCount(S, "pedestrians (model)"); }
                    }
            }
            // --- B14: roadside kit (street lights opposite the ZESA runs, drum bins + litter, vendor tables, loose tyres, kerbs) ---
            {
                void StreetLight()
                {
                    P(mSteel, mbCyl, new Vector3(0, 3.9f, 0), new Vector3(0.16f, 3.9f, 0.16f));
                    P(b12Cement, mbCube, new Vector3(0, 0.15f, 0), new Vector3(0.5f, 0.3f, 0.5f));
                    P(mSteel, mbCube, new Vector3(0, 7.7f, 1.0f), new Vector3(0.09f, 0.09f, 2.1f), Quaternion.Euler(-8f, 0, 0));
                    P(mSteelDark, mbCube, new Vector3(0, 7.86f, 2.1f), new Vector3(0.34f, 0.14f, 0.7f));
                    P(mLampBank, mbCube, new Vector3(0, 7.78f, 2.1f), new Vector3(0.26f, 0.03f, 0.56f));
                }
                void Bin()
                {
                    P(b14rng.NextDouble() < 0.5 ? mDrumGreen : mDrumBlue, mbCyl, new Vector3(0, 0.44f, 0), new Vector3(0.58f, 0.44f, 0.58f));
                    P(mRust, mbCyl, new Vector3(0, 0.89f, 0), new Vector3(0.6f, 0.02f, 0.6f));
                    int nl = 3 + b14rng.Next(4);   // litter: flattened boxes, plastic bags (striped offcuts), a bottle crate
                    for (int j = 0; j < nl; j++)
                    {
                        var lp = new Vector3(R14(-1.3f, 1.3f), 0, R14(-1.5f, -0.2f));   // litter behind the bin (away from the road)
                        bool box = j % 2 == 0;
                        P(box ? mCardboard : b12Fabric[b14rng.Next(b12Fabric.Length)], mbCube, lp + Vector3.up * (box ? 0.015f : 0.06f), box ? new Vector3(R14(0.3f, 0.6f), 0.03f, R14(0.25f, 0.5f)) : new Vector3(0.22f, 0.12f, 0.2f), Quaternion.Euler(box ? 0 : R14(-20f, 20f), R14(0, 360), 0));
                    }
                }
                int nL = 0, nB = 0, nV = 0;
                foreach (float ls in new[] { 1300f, 1340f, 1380f, 1420f })
                    if (Place("Kombi Rank", "Street Lights", "street lights", Spot(ls, 1, 0.4f, out var lf), lf, 0.6f, 0.6f, StreetLight, false).HasValue) nL++;
                foreach (float ls in new[] { 1735f, 1815f, 1895f, 1970f })
                    if (Place("Flats / ZESA", "Street Lights", "street lights", Spot(ls, -1, 0.4f, out var lf), lf, 0.6f, 0.6f, StreetLight, false).HasValue) nL++;
                foreach (float ls in new[] { 160f, 215f, 470f, 520f })
                    if (Place("Musika Straight", "Street Lights", "street lights", Spot(ls, -1, 0.4f, out var lf), lf, 0.6f, 0.6f, StreetLight, false).HasValue) nL++;
                foreach (var (bs, bsd, bsec) in new[] { (1310f, 1, "Kombi Rank"), (1395f, 1, "Kombi Rank"), (1500f, -1, "Kombi Rank"), (1135f, -1, "Market Chicane"), (1180f, 1, "Market Chicane"), (240f, -1, "Musika Straight"), (1760f, -1, "Flats / ZESA"), (1925f, -1, "Flats / ZESA") })
                    if (Place(bsec, "Bins", "drum bins + litter", Spot(bs, bsd, 1.0f, out var bf), bf, 1.4f, 3.4f, Bin, false).HasValue) nB++;
                foreach (var (vs, vsd, vsec) in new[] { (1325f, 1, "Kombi Rank"), (1360f, 1, "Kombi Rank"), (1150f, 1, "Market Chicane"), (1330f, -1, "Kombi Rank") })
                    if (Place(vsec, "Vendor Tables", "vendor tables", Spot(vs, vsd, 1.0f, out var vf), vf, 1.6f, 1.2f, () => VendorTable(Vector3.zero, R14(-10f, 10f)), false).HasValue) nV++;
                log.AppendLine($"B14 roadside kit: {nL} street lights, {nB} drum bins + litter, {nV} vendor tables");
            }
            // --- Flats / ZESA: bakkies at the kerb in the gaps between the blocks ---
            foreach (float hs in new[] { 1780f, 1860f, 1940f })
                if (UseModel("hilux")) Place("Flats / ZESA", "Bakkies", "bakkies", Spot(hs, -1, 1.4f, out var hf), hf * Quaternion.Euler(0, 90f, 0), 2.3f, 5.6f, () => Dust(M(UseModel("car_pickup") ? "car_pickup" : "hilux", Vector3.zero), 0.24f));   // B14 (A099): generic dusty pickup (the Hilux glb carries a real TOYOTA badge)
            // --- scatter behind the walls everywhere (merged per sector, no shadows): dry-season grass, bushes, rocks ---
            {
                string[] grass = { "bush_small_1", "bush_small_2", "bush_small_4", "bush_small_5" };   // grass packs render black (alpha) -> small bushes
                string[] bush = { "bush_big_1", "bush_medium_2", "bush_small_3", "bush_medium_4", "bush_big_5", "bush_small_1" };
                string[] rocks = { "rock_002", "rock_010", "rock_021", "rock_033", "rock_046", "rock_061", "rock_080", "rock_086" };
                // B12: replay the retired 900-try loop's draws from the shared rng so everything placed after it stays where it was
                for (int k0 = 0; k0 < 900; k0++)
                {
                    int i = rng.Next(n); int sd = rng.NextDouble() < 0.5 ? -1 : 1; double r = rng.NextDouble();
                    string key; float s;
                    if (r < 0.70) { key = grass[k0 % grass.Length]; s = Rnd(0.8f, 1.3f); }
                    else if (r < 0.90) { key = bush[k0 % bush.Length]; s = Rnd(0.8f, 1.2f); }
                    else { key = rocks[k0 % rocks.Length]; s = Rnd(1.5f, 3.5f); }
                    if (!InstParts(key, null, out _, out _, out var kb)) continue;
                    float need = 1.9f + Mathf.Max(Mathf.Abs(kb.min.x), Mathf.Abs(kb.max.x), Mathf.Abs(kb.min.z), Mathf.Abs(kb.max.z)) * s * 1.1f;
                    var pos = center[i] + right[i] * sd * (wallFace(i, sd) + thick(i, sd) + need + Rnd(0f, 10f));
                    if (Clear(pos) < need) continue;
                    Rnd(0, 360);
                }
                int ng = 0, nb = 0, nr = 0, nClusters = 0;
                // A079 (B12): Poisson-disc clusters (centres >= 14 m apart, 3-10 plants each, denser at the middle, a rock in
                // some) instead of 900 independent uniform tries that read as evenly sprinkled specks
                var cc = new List<Vector3>(); int k = 0;
                for (int tries = 0; tries < 2500 && cc.Count < 125; tries++)
                {
                    int i = b12rng.Next(n); int sd = b12rng.NextDouble() < 0.5 ? -1 : 1;
                    var c0 = center[i] + right[i] * sd * (wallFace(i, sd) + thick(i, sd) + 4f + R12(0f, 14f));
                    if (Clear(c0) < 3.5f || Occupied(c0, 2.5f)) continue;
                    bool near = false; foreach (var o in cc) { Vector3 dd = o - c0; dd.y = 0; if (dd.sqrMagnitude < 14f * 14f) { near = true; break; } }
                    if (near) continue;
                    cc.Add(c0); nClusters++;
                    int items = 3 + b12rng.Next(8); float rad = R12(2.5f, 6f);
                    for (int q = 0; q < items; q++, k++)
                    {
                        double r = q == 0 && b12rng.NextDouble() < 0.35 ? 0.95 : b12rng.NextDouble() * 0.9;
                        string key; float s;
                        if (r < 0.62) { key = grass[k % grass.Length]; s = R12(0.8f, 1.3f); }
                        else if (r < 0.90) { key = bush[k % bush.Length]; s = R12(0.8f, 1.25f); }
                        else { key = rocks[k % rocks.Length]; s = R12(1.5f, 3.2f); }
                        if (!InstParts(key, null, out _, out _, out var kb)) continue;
                        float need = 1.9f + Mathf.Max(Mathf.Abs(kb.min.x), Mathf.Abs(kb.max.x), Mathf.Abs(kb.min.z), Mathf.Abs(kb.max.z)) * s * 1.1f;
                        float a = R12(0, Mathf.PI * 2f), d = rad * Mathf.Pow((float)b12rng.NextDouble(), 0.75f);
                        var pos = c0 + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (q == 0 ? 0f : d);
                        if (Clear(pos) < need) continue;
                        if (r >= 0.90)
                        {   // B02 A016: granite tint, sunk 25 % of their height, shadows on, own group
                            MbBegin(SN(i), "Scatter Rocks", true);
                            InstParts(key, null, out var rs, out var rmats, out _);
                            var xf = Matrix4x4.TRS(pos - Vector3.up * (0.25f * kb.size.y * s), Quaternion.Euler((k % 5) * 3f - 6f, R12(0, 360), (k % 3) * 4f - 4f), Vector3.one * s);
                            for (int sm = 0; sm < rs.Length; sm++)
                            {
                                var gm = SceneryAssets.Painted(rmats[Mathf.Min(sm, rmats.Length - 1)], new Color(0.80f, 0.71f, 0.62f), false);
                                if (!mbCur.parts.TryGetValue(gm, out var gl)) mbCur.parts[gm] = gl = new List<CombineInstance>();
                                gl.Add(new CombineInstance { mesh = rs[sm], transform = xf });
                            }
                            nr++; continue;
                        }
                        MbBegin(SN(i), "Scatter", false);
                        if (!PI(key, Matrix4x4.TRS(pos, Quaternion.Euler(0, R12(0, 360), 0), Vector3.one * s))) continue;
                        if (r < 0.62) ng++; else nb++;
                    }
                }
                log.AppendLine($"scatter (merged per sector, behind the walls): {nClusters} clusters, {ng} small bushes, {nb} bushes, {nr} rocks");
            }
        }

        // ================= flush: one mesh per group (submesh per material); keep-out assertion per vertex =================
        int renderers = 0, verts = 0, violations = 0; string firstViol = "";
        var sectorRoots = new Dictionary<string, Transform>();
        foreach (var g in mbGroups)
        {
            if (g.parts.Count == 0) continue;
            if (!sectorRoots.TryGetValue(g.sector, out var sr)) { sr = new GameObject(g.sector).transform; sr.SetParent(root); sectorRoots[g.sector] = sr; }
            var inv = g.origin.inverse;
            var mats = g.parts.Keys.ToList();
            var subs = new List<CombineInstance>();
            foreach (var m in mats)
            {
                var sm = new Mesh { indexFormat = IndexFormat.UInt32 };
                sm.CombineMeshes(g.parts[m].Select(c => new CombineInstance { mesh = c.mesh, transform = inv * c.transform }).ToArray(), true, true);
                subs.Add(new CombineInstance { mesh = sm, transform = Matrix4x4.identity });
            }
            var mesh = new Mesh { name = "Mbd" + g.sector + g.name, indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(subs.ToArray(), false, false);
            foreach (var s in subs) Object.DestroyImmediate(s.mesh);
            mesh.RecalculateBounds();
            if (!g.exempt)
                foreach (var v in mesh.vertices)
                {
                    Vector3 w = g.origin.MultiplyPoint3x4(v);
                    if (w.y > 4.5f) continue;
                    float c = Clear(w);
                    if (c < 1.5f - 0.02f) { violations++; if (firstViol == "") firstViol = $"{g.sector}/{g.name} ({w.x:F1},{w.z:F1}) clear {c:F2}"; }
                }
            verts += mesh.vertexCount;
            var go = new GameObject(g.name);
            go.transform.SetParent(sr);
            go.transform.SetPositionAndRotation(g.origin.GetColumn(3), g.origin.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, ("Mbd" + g.sector + g.name).Replace(" ", "").Replace("/", "").Replace("(", "").Replace(")", ""));
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats.ToArray();
            mr.shadowCastingMode = g.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (g.moving)
            {
                var cr = go.AddComponent<Crowd>(); cr.freq = Rnd(0.6f, 1.4f); cr.phase = Rnd(0f, 1f); cr.amp = 0.05f;
            }
            else GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            renderers++;
        }
        int texts = signs.childCount;
        foreach (var kv in mbCounts) log.AppendLine($"dressing {kv.Key}: " + string.Join(", ", kv.Value.Select(x => $"{x.Value} {x.Key}")));
        int matCount = mbGroups.SelectMany(g => g.parts.Keys).Distinct().Count();
        log.AppendLine($"dressing totals: {renderers} merged renderers + {texts} TMP signs, {verts} verts, {matCount} materials, {crowdBlocks} crowd blocks, {skipped} placements skipped (keep-out), 0 colliders");
        log.AppendLine($"scenery models: {modelCount} placed ({(UsePrimitiveScenery ? "primitive fallback forced" : "Sketchfab")}), {models.GetComponentsInChildren<Renderer>(true).Length} renderers, keep-out {modelViol} violations (jacaranda crowns checked below 3.2 m, others below 4.5 m){(modelViol == 0 ? "" : ", first " + firstModelViol)}");
        violations += modelViol; if (firstViol == "" && modelViol > 0) firstViol = "model " + firstModelViol;
        bool ok = violations == 0;
        log.AppendLine($"keep-out assertion {(ok ? "PASSED" : "FAILED")}: every prop vertex below 4.5 m is > 1.5 m beyond the local outer wall face ({violations} violations{(ok ? "" : ", first " + firstViol)}); tyre stacks + ZESA wires exempt (wall line / overhead)");
        if (!ok) throw new System.Exception("Mbare keep-out violated: " + firstViol);
    }

    static void MbLighting()
    {
        var sunGo = new GameObject("Sun (Mbare, late October 16:45)");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional; sun.color = Palette.Mbare.SunLight; sun.intensity = 1.25f;
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.85f;
        sunGo.transform.rotation = Quaternion.Euler(35f, 70f, 0f);
        var sky = new Material(Shader.Find("Skybox/Procedural")) { name = "MbareSky" };
        sky.SetColor("_SkyTint", Color.Lerp(Palette.Mbare.SkyTop, Palette.Mbare.Haze, 0.4f));
        sky.SetColor("_GroundColor", Palette.Mbare.Earth);
        sky.SetFloat("_AtmosphereThickness", 1.5f);
        sky.SetFloat("_Exposure", 1.1f);
        sky.SetFloat("_SunSize", 0.06f);
        RenderSettings.skybox = Save(sky, "MbareSky");
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Palette.Mbare.SkyTop;
        RenderSettings.ambientEquatorColor = Palette.Mbare.PlasterOchre * 0.55f;
        RenderSettings.ambientGroundColor = Palette.Shadow;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Palette.Mbare.Haze;
        RenderSettings.fogDensity = 0.0022f;
    }

    static VolumeProfile MbPost()
    {
        string path = gen + "/MbarePost.asset";
        AssetDatabase.DeleteAsset(path);
        var prof = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(prof, path);
        var tm = prof.Add<Tonemapping>(true); tm.mode.value = TonemappingMode.ACES;
        var bloom = prof.Add<Bloom>(true); bloom.intensity.value = 0.4f; bloom.threshold.value = 1.1f; bloom.scatter.value = 0.6f;
        var vig = prof.Add<Vignette>(true); vig.intensity.value = 0.24f; vig.color.value = Palette.Shadow;
        var ca = prof.Add<ColorAdjustments>(true); ca.saturation.value = 12f; ca.contrast.value = 10f; ca.postExposure.value = 0.05f;
        ca.colorFilter.overrideState = false; ca.hueShift.overrideState = false;
        var wb = prof.Add<WhiteBalance>(true); wb.temperature.value = 15f; wb.tint.value = 4f;
        foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
        EditorUtility.SetDirty(prof);
        return prof;
    }

    // ================= T16: Victoria Falls — Zambezi Circuit (GDD §1, TERRAIN_RESEARCH §2) =================
    // A 2.8 km clockwise loop on the plateau west of a fictional First Gorge (the falls trench, x 630..730) whose outlet
    // gorge (x 380..630, |z| < 85) the Zambezi Bridge Straight crosses at x = 590. The falls drop from a raised east lip.
    const string VfScenePath = "Assets/SunscarRun/Scenes/VictoriaFalls.unity";
    const string VfConfigPath = "Assets/SunscarRun/ScriptableObjects/Tracks/VicFalls.asset";
    const float VfStartArc = 47f;
    const float VfWallThick = 0.6f, VfTyreThick = 1.0f;
    // B04a (VICFALLS_SPEC §3.2): the lip is at track level (was +30), the gorge 110 m deep and closed at both ends; VfTrenchX0 is the nominal rim only (VfRimX(z) is the edge).
    const float VfTrenchX0 = 603f, VfTrenchX1 = 730f, VfOutletX0 = 380f, VfOutletZ = 85f, VfGorgeDepth = 110f, VfLipY = -2f, VfRiverY = -1.5f, VfGorgeZ0 = -430f, VfGorgeZ1 = 520f;
    enum VfWall { Stone, Steel, Tyre, Rail }

    struct VfSector
    {
        public string name; public float from, to, width, curb, runL, runR; public bool wet, verge; public VfWall wallL, wallR;
        public VfSector(string n, float f, float t, float w, float c, float rl, float rr, bool wet, bool verge, VfWall wl, VfWall wr)
        { name = n; from = f; to = t; width = w; curb = c; runL = rl; runR = rr; this.wet = wet; this.verge = verge; wallL = wl; wallR = wr; }
    }

    // Driving order, arcs from P0 (590, 297). Left = east on the straight (the falls trench side).
    static readonly VfSector[] VfSectors =
    {
        new VfSector("Bridge Approach",      2571,  185, 14, 1.0f, 2.0f, 3.0f, false, false, VfWall.Stone, VfWall.Stone),
        new VfSector("Zambezi Bridge",        185,  410, 12, 0.5f, 0.6f, 0.6f, false, false, VfWall.Steel, VfWall.Steel),
        new VfSector("Cliffside Sweepers",    410,  640, 13, 1.2f, 4.0f, 3.0f, false, false, VfWall.Stone, VfWall.Stone),
        new VfSector("Mopane Flats",          640,  839, 14, 1.0f, 4.0f, 4.0f, false, true,  VfWall.Stone, VfWall.Stone),
        new VfSector("Big Tree Esses",        839, 1042, 13, 1.2f, 5.0f, 5.0f, false, true,  VfWall.Tyre,  VfWall.Tyre),
        new VfSector("Kalahari West",        1042, 1818, 14, 1.0f, 4.0f, 4.0f, false, true,  VfWall.Stone, VfWall.Stone),
        new VfSector("Rim Road",             1818, 2068, 14, 1.0f, 3.0f, 3.0f, false, false, VfWall.Stone, VfWall.Stone),
        new VfSector("Rainforest",           2068, 2443, 13, 1.0f, 2.5f, 2.5f, true,  false, VfWall.Stone, VfWall.Stone),
        new VfSector("Falls View Hairpin",   2443, 2571, 14, 1.2f, 9.0f, 2.0f, true,  false, VfWall.Tyre,  VfWall.Stone),
    };

    static int VfSectorAt(float s, float L)
    {
        for (int k = 0; k < VfSectors.Length; k++)
            if (WrapL(s - VfSectors[k].from, L) < WrapL(VfSectors[k].to - VfSectors[k].from, L)) return k;
        return 0;
    }

    static float VfVal(float s, float L, System.Func<VfSector, float> f)
    {
        int n = VfSectors.Length, k = VfSectorAt(s, L);
        var c = VfSectors[k];
        float d0 = WrapL(s - c.from, L), d1 = WrapL(c.to - s, L);
        if (d0 < 12.5f) return Mathf.Lerp(f(VfSectors[(k - 1 + n) % n]), f(c), 0.5f + d0 / 25f);
        if (d1 < 12.5f) return Mathf.Lerp(f(c), f(VfSectors[(k + 1) % n]), 0.5f - d1 / 25f);
        return f(c);
    }

    // B04b zigzag (spec §3.2): at the end of Leg A the gorge turns sharply south (Leg B), narrows to a slot and ends under mist.
    const float VfLegBZ = -270f;
    static float VfLegBX1(float z) => VfOutletX0 + Mathf.Lerp(66f, 30f, Mathf.Clamp01((-VfOutletZ - z) / (-VfOutletZ - VfLegBZ)));
    static bool VfInGorge(Vector3 p, float m)   // B04a: polygon test (ragged west rim, lip plan, closed ends) + the outlet gorge (+ B04b Leg B)
    {
        if (p.z > VfGorgeZ0 - m && p.z < VfGorgeZ1 + m && p.x > VfRimX(p.z) - m && p.x < VfLipX(p.z) + m) return true;
        if (p.z > VfLegBZ - m && p.z <= -VfOutletZ + m && p.x > VfOutletX0 - m && p.x < VfLegBX1(p.z) + m) return true;
        return p.x > VfOutletX0 - m && p.x < VfRimX(p.z) + m && Mathf.Abs(p.z) < VfOutletZ + m;
    }

    static List<Vector3> VfCentreline(out List<float> arcs, out float length)
    {
        Vector2[] ctrl =
        {
            new Vector2(590,297), new Vector2(590,150), new Vector2(590,0), new Vector2(590,-150), new Vector2(587,-189), new Vector2(568,-234),
            new Vector2(573,-288), new Vector2(560,-338), new Vector2(532,-364), new Vector2(480,-369), new Vector2(422,-351), new Vector2(370,-369),
            new Vector2(311,-396), new Vector2(260,-378), new Vector2(227,-342), new Vector2(189,-335), new Vector2(130,-360), new Vector2(59,-364),
            new Vector2(0,-333), new Vector2(-26,-270), new Vector2(-27,-160), new Vector2(-42,-60), new Vector2(-17,60), new Vector2(-15,160),
            new Vector2(7,216), new Vector2(46,270), new Vector2(98,297), new Vector2(169,288), new Vector2(234,310), new Vector2(298,351),
            new Vector2(370,360), new Vector2(441,342), new Vector2(499,369), new Vector2(545,414), new Vector2(568,454), new Vector2(597,450),
            new Vector2(602,405),
        };
        var dense = new List<Vector3>();
        int n = ctrl.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 p0 = ctrl[(i - 1 + n) % n], p1 = ctrl[i], p2 = ctrl[(i + 1) % n], p3 = ctrl[(i + 2) % n];
            for (int k = 0; k < 200; k++)
            {
                float t = k / 200f;
                Vector2 q = 0.5f * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t);
                dense.Add(new Vector3(q.x, 0, q.y));
            }
        }
        var pts = new List<Vector3> { dense[0] };
        arcs = new List<float> { 0f };
        float acc = 0f; length = 0f;
        for (int i = 1; i <= dense.Count; i++)
        {
            Vector3 a = dense[i - 1], b = dense[i % dense.Count];
            float d = Vector3.Distance(a, b); length += d; acc += d;
            if (acc >= 2f && i < dense.Count) { pts.Add(b); arcs.Add(length); acc = 0f; }
        }
        return pts;
    }

    // Particle material (URP Particles/Unlit), alpha-blended, double-sided; tex null = white.
    static Material VfFx(string name, Color c, Texture2D tex, bool additive = false)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = name };
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetColor("_BaseColor", c);
        if (tex) m.SetTexture("_BaseMap", tex);
        return Save(m, name);
    }

    static GameObject VfQuad(string name, Transform parent, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uvMax, Material mat, Color? col = null)
    {
        var mesh = new Mesh { name = name };
        mesh.vertices = new[] { a, b, c, d };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(uvMax.x, 0), new Vector2(uvMax.x, uvMax.y), new Vector2(0, uvMax.y) };
        if (col.HasValue) mesh.colors = new[] { col.Value, col.Value, col.Value, col.Value };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject(name); go.transform.SetParent(parent);
        go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, name.Replace(" ", ""));
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    public static string VicFalls()
    {
        BeginTrack(Gen + "/VicFalls");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---------- centreline + per-sample widths ----------
        var raw = VfCentreline(out var rawArcs, out float L);
        int n = raw.Count;
        int i0 = 0; while (i0 < n && rawArcs[i0] < VfStartArc) i0++;
        var center = new List<Vector3>(); var arc = new List<float>();
        for (int k = 0; k < n; k++) { center.Add(raw[(i0 + k) % n]); arc.Add(rawArcs[(i0 + k) % n]); }   // index 0 = S/F line
        var tangents = new List<Vector3>();
        for (int i = 0; i < n; i++) tangents.Add((center[(i + 1) % n] - center[(i - 1 + n) % n]).normalized);
        var hw = new float[n]; var curb = new float[n]; var runL = new float[n]; var runR = new float[n]; var sector = new int[n];
        for (int i = 0; i < n; i++)
        {
            float s = arc[i];
            hw[i] = VfVal(s, L, x => x.width) / 2f; curb[i] = VfVal(s, L, x => x.curb);
            runL[i] = VfVal(s, L, x => x.runL); runR[i] = VfVal(s, L, x => x.runR);
            sector[i] = VfSectorAt(s, L);
        }
        float minX = center.Min(p => p.x), maxX = center.Max(p => p.x), minZ = center.Min(p => p.z), maxZ = center.Max(p => p.z);
        log.AppendLine($"VicFalls track length {L:F0} m ({L / 1000f:F3} km), {n} samples, bbox x {minX:F0}..{maxX:F0} z {minZ:F0}..{maxZ:F0}, S/F at arc {arc[0]:F1} ({center[0].x:F1},{center[0].z:F1})");
        float[] rgFaceL = null, rgFaceR = null;   // D10: RoadGen's opened / clamped wall faces
        float WallFace(int i, int side) => rgFaceL != null ? (side < 0 ? rgFaceL[i] : rgFaceR[i]) : hw[i] + curb[i] + (side < 0 ? runL[i] : runR[i]);
        // B04a view windows W1-W3 + the sweepers (spec §3.9): the left stone wall becomes a see-through rail (same collider ribbon)
        bool InWindow(int i) { Vector3 p = center[i]; return p.x > 555f && ((p.z < 400f && p.z > 330f) || (p.z < 295f && p.z > 170f) || (p.z < 128f && p.z > 60f) || (p.z < -95f && p.z > -300f)); }
        VfWall WallType(int i, int side) { var t = side < 0 ? VfSectors[sector[i]].wallL : VfSectors[sector[i]].wallR; return side < 0 && t == VfWall.Stone && InWindow(i) ? VfWall.Rail : t; }
        float Thick(int i, int side) => WallType(i, side) == VfWall.Tyre ? VfTyreThick : VfWallThick;
        var rightV = tangents.Select(t => Vector3.Cross(Vector3.up, t).normalized).ToArray();

        // ---------- self-overlap + gorge: walls of non-adjacent parts must not touch; only the bridge may cross the gorge ----------
        vfRim = null; vfWallX = null; VfBuildRim(center, rightV, WallFace, Thick, i => false);
        {
            float minD = float.MaxValue, minMargin = float.MaxValue; string at = "";
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    float sep = Mathf.Abs(arc[i] - arc[j]); sep = Mathf.Min(sep, L - sep);
                    if (sep < 60f) continue;
                    Vector3 d = center[j] - center[i]; float dist = d.magnitude;
                    if (dist > 80f) continue;
                    int si = Vector3.Dot(d, rightV[i]) > 0 ? 1 : -1, sj = Vector3.Dot(-d, rightV[j]) > 0 ? 1 : -1;
                    float need = WallFace(i, si) + Thick(i, si) + WallFace(j, sj) + Thick(j, sj) + 4f;
                    if (dist < minD) minD = dist;
                    if (dist - need < minMargin) { minMargin = dist - need; at = $"arc {arc[i]:F0} vs {arc[j]:F0}: {dist:F1} m apart, needs {need:F1}"; }
                }
            bool ok = minMargin > 0f;
            log.AppendLine($"overlap check {(ok ? "PASSED" : "FAILED")}: min centre distance between non-adjacent samples {minD:F1} m; tightest margin {minMargin:F1} m ({at})");
            if (!ok) throw new System.Exception("VicFalls self-overlap: " + at);
            int bad = 0; float rimMin = float.MaxValue;
            for (int i = 0; i < n; i++)
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 w = center[i] + rightV[i] * side * (WallFace(i, side) + Thick(i, side));
                    bool bridge = VfSectors[sector[i]].name == "Zambezi Bridge";
                    if (!bridge && VfInGorge(w, 2f)) bad++;
                    if (!bridge && w.x > 540f && w.z > VfGorgeZ0 && w.z < VfGorgeZ1) rimMin = Mathf.Min(rimMin, VfRimX(w.z) - w.x);
                }
            log.AppendLine($"gorge check {(bad == 0 ? "PASSED" : "FAILED")}: {bad} wall samples within 2 m of the gorge outside the bridge; closest wall to the trench rim {rimMin:F1} m");
            if (bad > 0) throw new System.Exception("VicFalls: track over the gorge off the bridge");
        }

        // ---------- materials (Palette.VicFalls; nothing is gray) ----------
        Color tar = Palette.VicFalls.Tar, wet = Palette.VicFalls.WetTar;
        var matRoad = Mat("VfRoad", tar, Tex("VfRoadTex", 64, 64, (x, y) => Noise(x, y, tar, 0.10f, 6f, true)), new Vector2(1f / 12f, 1f / 12f), 0.2f);
        var matWet  = Mat("VfRoadWet", wet, Tex("VfRoadWetTex", 64, 64, (x, y) => Noise(x, y, wet, 0.08f, 6f, true)), new Vector2(1f / 12f, 1f / 12f), 0.62f);
        Color runC = Color.Lerp(tar, Palette.VicFalls.KalahariSand, 0.2f);
        var matRunOff = Mat("VfRunOff", runC, Tex("VfRunOffTex", 64, 64, (x, y) => Noise(x, y, runC, 0.12f, 5f, false)), new Vector2(1f / 8f, 1f / 8f), 0.15f);
        var matVerge = Mat("VfVerge", Palette.VicFalls.KalahariSand, Tex("VfVergeTex", 64, 64, (x, y) => Noise(x, y, Palette.VicFalls.KalahariSand, 0.16f, 4f, false)), new Vector2(1f / 8f, 1f / 8f), 0.04f);
        var groundTex = Tex("VfGroundTex", 128, 128, (x, y) =>
        {
            float g = Mathf.PerlinNoise(x / 20f + 5.3f, y / 20f + 9.1f);
            Color b = Color.Lerp(Palette.VicFalls.KalahariSand, Palette.VicFalls.MopaneDry, Mathf.SmoothStep(0f, 1f, (g - 0.4f) * 2.5f));
            return Noise(x, y, b, 0.12f, 7f, false);
        });
        var matGround = Mat("VfGround", Color.white, groundTex, Vector2.one, 0.03f);
        var forestTex = Tex("VfForestFloorTex", 64, 64, (x, y) => Noise(x, y, Color.Lerp(Palette.VicFalls.RainforestDeep, Palette.Bark, 0.35f), 0.18f, 5f, false));
        var matForestFloor = Mat("VfForestFloor", Color.white, forestTex, Vector2.one, 0.1f);
        var matCurb = Mat("VfCurb", Color.white, Tex("VfCurbTex", 2, 2, (x, y) => y == 0 ? Palette.VicFalls.FlameLily : Palette.VicFalls.HotelWhite, point: true), new Vector2(1f, 0.5f), 0.2f);
        var matStone = Mat("VfStoneWall", Color.white, Tex("VfStoneTex", 16, 8, (x, y) =>
        {
            int row = y / 2; bool joint = y % 2 == 1 || ((x + (row % 2) * 2) % 4 == 0);
            Color c = (x * 7 + row * 3) % 5 < 2 ? Palette.VicFalls.Basalt : Palette.VicFalls.StoneWall;
            return joint ? Color.Lerp(c, Palette.Shadow, 0.45f) : c;
        }, point: true), Vector2.one, 0.1f);
        var matSteel = Mat("VfSteelRail", Color.white, Tex("VfSteelRailTex", 8, 8, (x, y) => (y >= 6 || y == 0 || x % 4 == 0) ? Palette.VicFalls.Steel : new Color(0, 0, 0, 0), point: true), Vector2.one, 0.45f);
        matSteel.SetFloat("_AlphaClip", 1f); matSteel.EnableKeyword("_ALPHATEST_ON"); matSteel.SetFloat("_Cutoff", 0.5f); matSteel.SetFloat("_Cull", 0f);
        var matSteelSolid = Mat("VfSteel", Palette.VicFalls.Steel, null, Vector2.one, 0.4f);
        var matTyre = Mat("VfTyreWall", Color.white, Tex("VfTyreTex", 16, 16, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(7.5f, 7.5f)) / 8f;
            Color t = Palette.Mbare.Tyre;
            if (d < 0.32f) return Color.Lerp(t, Palette.Shadow, 0.6f);
            if (d < 0.95f) return t;
            return Color.Lerp(t, Palette.VicFalls.HotelWhite, 0.45f);
        }), new Vector2(2, 1), 0.25f);
        var matLine = Mat("VfLine", Palette.VicFalls.HotelWhite, null, Vector2.one, 0.25f);
        var matPole = Mat("VfPole", Palette.VicFalls.Steel, null, Vector2.one, 0.3f);
        var matBanner = Mat("VfBanner", Palette.Accent, null, Vector2.one, 0.3f, emissive: true);
        var matChecker = Mat("VfChecker", Color.white, Tex("VfCheckerTex", 8, 2, (x, y) => ((x + y) % 2 == 0) ? Palette.VicFalls.HotelWhite : Palette.ZimBlack, point: true), Vector2.one, 0.3f);
        var matGantry = Mat("VfGantry", Palette.VicFalls.Steel, null, Vector2.one, 0.4f);
        var matPod = Mat("VfStartPod", Palette.ZimRed, null, Vector2.one, 0.5f);
        matPod.EnableKeyword("_EMISSION"); matPod.SetColor("_EmissionColor", Palette.ZimRed * 0.6f); matPod.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        var basaltTex = Tex("VfBasaltTex", 64, 64, (x, y) =>
        {
            Color c = Noise(x, y, Palette.VicFalls.Basalt, 0.22f, 4f, false);
            if (x % 9 == 0) c = Color.Lerp(c, Palette.Shadow, 0.5f);          // columnar joints
            if ((y + (x / 9) * 5) % 23 == 0) c = Color.Lerp(c, Palette.Shadow, 0.35f);
            return c;
        });
        var matBasaltLong = Mat("VfBasaltLong", Color.white, basaltTex, new Vector2(40f, 2f), 0.08f);
        var matSprayLit = Mat("VfSprayFoam", Palette.VicFalls.Spray, null, Vector2.one, 0.3f);
        var matRail = Mat("VfRail", Palette.Hex("#8C948E"), null, Vector2.one, 0.55f); matRail.SetFloat("_Metallic", 0.7f); EditorUtility.SetDirty(matRail); AssetDatabase.SaveAssetIfDirty(matRail);
        var matKerb = Mat("VfRailKerb", Palette.Hex("#8A8378"), null, Vector2.one, 0.15f);

        var trackRoot = new GameObject("Track").transform;

        // ---------- road (dry tar / wet rainforest tar 0.95 grip), curbs, run-off / verge: D10 RoadGen (wet = alt slot) ----------
        EnsureDecalFeature();
        {
            var rg = RoadSurface("Vf", center, hw, curb, runL, runR,
                Enumerable.Range(0, n).Select(i => Thick(i, -1)).ToArray(), Enumerable.Range(0, n).Select(i => Thick(i, 1)).ToArray(),
                (i, side) => VfSectors[sector[i]].verge, i => VfSectors[sector[i]].wet, false, trackRoot,
                new[] { matRoad, matLine, matCurb, matRunOff, matVerge, matWet }, (go, reg) =>
                {
                    var su = go.AddComponent<Surface>();
                    if (reg == RoadGen.Region.Road || reg == RoadGen.Region.RoadAlt) { su.grip = reg == RoadGen.Region.RoadAlt ? 0.95f : 1f; su.topSpeedFactor = 1f; su.extraDrag = 0f; su.kicksDust = false; }
                    else if (reg == RoadGen.Region.CurbL || reg == RoadGen.Region.CurbR) { su.grip = 0.92f; su.topSpeedFactor = 0.97f; su.kicksDust = false; }
                    else if (reg == RoadGen.Region.VergeL || reg == RoadGen.Region.VergeR) { su.grip = 0.70f; su.topSpeedFactor = 0.75f; su.extraDrag = 0.4f; su.kicksDust = true; su.skidColor = Palette.WithAlpha(Palette.SkidLaterite, 0.6f); }
                    else { su.grip = 0.95f; su.topSpeedFactor = 1f; su.extraDrag = 0f; su.kicksDust = false; }
                }, dashes: false);
            rgFaceL = rg.faceL; rgFaceR = rg.faceR;
        }
        // walls: low rim stone wall, steel bridge railings, tyre walls at the esses and the hairpin outside
        var wallStats = new Dictionary<VfWall, float>();
        foreach (int side in new[] { -1, 1 })
        {
            int wi = 0;
            foreach (var run in Runs(n, i => (int)WallType(i, side)))
            {
                var type = WallType(run.start, side);
                float h = type == VfWall.Steel ? 1.25f : type == VfWall.Tyre ? 1.2f : 0.95f;
                float th = type == VfWall.Tyre ? VfTyreThick : VfWallThick;
                Material m = type == VfWall.Stone || type == VfWall.Rail ? matStone : type == VfWall.Steel ? matSteel : matTyre;
                float vt = type == VfWall.Stone || type == VfWall.Rail ? 3f : type == VfWall.Steel ? 1.2f : 0.6f;
                var w = WallV($"Wall {(side < 0 ? "L" : "R")}{wi} {type}", center, tangents, run.start, run.count, i => side * (WallFace(i, side) + th / 2f), h, th, vt, m, trackRoot);
                if (type == VfWall.Rail)   // B04a: visual only. The stone-wall collider ribbon above stays exactly where it was; its renderer is off.
                {
                    w.GetComponent<MeshRenderer>().enabled = false;
                    var kerb = WallV($"Rim Rail Kerb {wi}", center, tangents, run.start, run.count, i => side * (WallFace(i, side) + th / 2f), 0.3f, 0.5f, 3f, matKerb, trackRoot);
                    Object.DestroyImmediate(kerb.GetComponent<MeshCollider>());
                    var rv = new List<Vector3>(); var rt = new List<int>();
                    for (int k = 0; k < run.count; k++)
                    {
                        int i = (run.start + k) % n, j = (i + 1) % n;
                        Vector3 a = center[i] + rightV[i] * side * (WallFace(i, side) + th / 2f), b = center[j] + rightV[j] * side * (WallFace(j, side) + th / 2f);
                        foreach (float y in new[] { 0.66f, 1.02f }) VfAddBox(rv, rt, a + Vector3.up * y, b + Vector3.up * y, 0.07f, 0.07f);
                        if (k % 2 == 0) VfAddBox(rv, rt, a + Vector3.up * 0.3f, a + Vector3.up * 1.07f, 0.1f, 0.1f);
                    }
                    var rm = new Mesh { name = $"VfRimRail{wi}", indexFormat = IndexFormat.UInt32 }; rm.SetVertices(rv); rm.SetTriangles(rt, 0); rm.RecalculateNormals(); rm.RecalculateBounds();
                    var rgo = new GameObject($"Rim Rail {wi}"); rgo.transform.SetParent(trackRoot);
                    rgo.AddComponent<MeshFilter>().sharedMesh = SaveMesh(rm, $"VfRimRail{wi}");
                    rgo.AddComponent<MeshRenderer>().sharedMaterial = matRail;
                    GameObjectUtility.SetStaticEditorFlags(rgo, StaticEditorFlags.BatchingStatic);
                }
                if (type == VfWall.Steel)   // B04b (A029): the lattice wall hid Horseshoe Falls from the chase camera. Collider ribbon unchanged; three slim rails drawn over it.
                {
                    w.GetComponent<MeshRenderer>().enabled = false;
                    string sn = side < 0 ? "L" : "R";
                    var rv = new List<Vector3>(); var rt = new List<int>();
                    for (int k = 0; k < run.count; k++)
                    {
                        int i = (run.start + k) % n, j = (i + 1) % n;
                        Vector3 a = center[i] + rightV[i] * side * (WallFace(i, side) + th / 2f), b = center[j] + rightV[j] * side * (WallFace(j, side) + th / 2f);
                        foreach (float y in new[] { 0.42f, 0.78f, 1.14f }) VfAddBox(rv, rt, a + Vector3.up * y, b + Vector3.up * y, 0.09f, 0.11f);
                        VfAddBox(rv, rt, a + Vector3.up * 0.1f, b + Vector3.up * 0.1f, 0.5f, 0.2f);
                        if (k % 2 == 0) VfAddBox(rv, rt, a + Vector3.up * 0.2f, a + Vector3.up * 1.22f, 0.13f, 0.13f);
                    }
                    var rm = new Mesh { name = $"VfBridgeRail{sn}{wi}", indexFormat = IndexFormat.UInt32 }; rm.SetVertices(rv); rm.SetTriangles(rt, 0); rm.RecalculateNormals(); rm.RecalculateBounds();
                    var rgo = new GameObject($"Bridge Rail {sn}{wi}"); rgo.transform.SetParent(trackRoot);
                    rgo.AddComponent<MeshFilter>().sharedMesh = SaveMesh(rm, $"VfBridgeRail{sn}{wi}");
                    rgo.AddComponent<MeshRenderer>().sharedMaterial = matRail;
                    GameObjectUtility.SetStaticEditorFlags(rgo, StaticEditorFlags.BatchingStatic);
                }
                // B02 A015: race_tire_stack models over the collider ribbon (as Mbare "Wall Models Tyres"), merged per run
                if (type == VfWall.Tyre && InstParts("tyre_stack", null, out var tSubs, out var tMats, out var tb))
                {
                    float ts = 0.98f / Mathf.Max(tb.size.x, tb.size.z), tAcc = 0f; int tq = 0;
                    var xs = new List<Matrix4x4>();
                    for (int k = 0; k < run.count; k++)
                    {
                        int i = (run.start + k) % n, j = (i + 1) % n;
                        float segL = Vector3.Distance(center[i], center[j]);
                        Vector3 rr = Vector3.Cross(Vector3.up, tangents[i]).normalized;
                        float mid = WallFace(i, side) + th / 2f;
                        if (tAcc >= segL) { tAcc -= segL; continue; }
                        for (float u = tAcc; u < segL; u += 0.95f)   // one stack every 0.95 m (touching)
                        {
                            tq++;
                            Vector3 cp = Vector3.Lerp(center[i], center[j], u / segL);
                            xs.Add(Matrix4x4.TRS(cp + rr * side * mid, Quaternion.Euler(0, tq * 47f, 0), Vector3.one * ts));   // one row (perf: ~1.5 k tris a stack)
                            tAcc = u + 0.95f - segL;
                        }
                    }
                    if (xs.Count > 0)
                    {
                        var go = new GameObject($"Wall Models Tyres {(side < 0 ? "L" : "R")}{wi}"); go.transform.SetParent(trackRoot);
                        var parts = new List<CombineInstance>();
                        for (int sm = 0; sm < tSubs.Length; sm++)
                        {
                            var cm = new Mesh { indexFormat = IndexFormat.UInt32 };
                            cm.CombineMeshes(xs.Select(x => new CombineInstance { mesh = tSubs[sm], transform = x }).ToArray(), true, true);
                            parts.Add(new CombineInstance { mesh = cm, transform = Matrix4x4.identity });
                        }
                        var mesh = new Mesh { name = $"VfTyreWall{(side < 0 ? "L" : "R")}{wi}", indexFormat = IndexFormat.UInt32 };
                        mesh.CombineMeshes(parts.ToArray(), false, false);
                        foreach (var pc in parts) Object.DestroyImmediate(pc.mesh);
                        mesh.RecalculateBounds();
                        go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, mesh.name);
                        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = tSubs.Select((_, sm) => tMats[Mathf.Min(sm, tMats.Length - 1)]).ToArray();
                        mr.shadowCastingMode = ShadowCastingMode.Off;   // the ribbon's contact strip grounds it; saves a shadow pass of ~0.6 M tris
                        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                        w.GetComponent<MeshRenderer>().enabled = false;
                        log.AppendLine($"tyre wall {(side < 0 ? "L" : "R")}{wi}: {xs.Count} tyre_stack models over {run.count * 2} m");
                    }
                }
                wallStats[type] = (wallStats.TryGetValue(type, out var acc) ? acc : 0f) + run.count * 2f;
                wi++;
            }
        }
        log.AppendLine("walls: " + string.Join(", ", wallStats.Select(kv => $"{kv.Key} {kv.Value:F0} m")));
        // ---------- B04a ground + gorges (VICFALLS_SPEC §3.2, §3.4): built after the walls so the rim follows the final barrier faces ----------
        VfBuildRim(center, rightV, WallFace, Thick, i => false);
        {
            float rimMin = float.MaxValue; int bad = 0;
            for (int i = 0; i < n; i++)
            {
                bool bridge = VfSectors[sector[i]].name == "Zambezi Bridge";
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 w = center[i] + rightV[i] * side * (WallFace(i, side) + Thick(i, side));
                    if (!bridge && VfInGorge(w, 2f)) bad++;
                    if (!bridge && w.x > 540f && w.z > VfGorgeZ0 && w.z < VfGorgeZ1) rimMin = Mathf.Min(rimMin, VfRimX(w.z) - w.x);
                }
            }
            log.AppendLine($"gorge check (final wall faces) {(bad == 0 ? "PASSED" : "FAILED")}: {bad} wall samples within 2 m of the gorge outside the bridge; cliff edge at least {rimMin:F1} m beyond the barrier");
            if (bad > 0) throw new System.Exception("VicFalls: track over the gorge off the bridge (final faces)");
        }
        vfIslands.Clear();
        var matCliffWet = Mat("VfBasaltCliffWet", Palette.Hex("#3A2C24"), null, Vector2.one, 0.4f);   // wet brown-black (spec: sunlit #5E4A3A, shade #2A2420, wet #1E1B1A)
        var matCliffDry = Mat("VfBasaltCliff", Palette.Hex("#523D2F"), null, Vector2.one, 0.15f);
        var matRimRock = Mat("VfRimRock", Palette.Hex("#3E4A2A"), null, Vector2.one, 0.3f);
        {
            var gr = new GameObject("Ground").transform; gr.SetParent(trackRoot);
            void Surf(GameObject go)
            {
                var su = go.AddComponent<Surface>(); su.grip = 0.6f; su.topSpeedFactor = 0.5f; su.extraDrag = 0.6f; su.kicksDust = true;
                su.skidColor = Palette.WithAlpha(Palette.SkidLaterite, 0.6f);
            }
            const float E = 4.7f;   // the plateau collider stops this far short of a cliff edge: SceneryV2 cuts its ground on a 4 m grid
            float westX = VfOutletX0 - E;
            {
                var go = VfQuad("Plateau West", gr, new Vector3(-1000f, 0, -1100f), new Vector3(westX, 0, -1100f), new Vector3(westX, 0, 1100f), new Vector3(-1000f, 0, 1100f), new Vector2((westX + 1000f) / 26f, 2200f / 26f), matGround);
                var mf = go.GetComponent<MeshFilter>().sharedMesh;
                if (mf.normals[0].y < 0) { mf.triangles = mf.triangles.Reverse().ToArray(); mf.RecalculateNormals(); }
                var bc = go.AddComponent<BoxCollider>(); bc.center = new Vector3((westX - 1000f) / 2f, -0.5f, 0f); bc.size = new Vector3(westX + 1000f, 1f, 2200f);
                Surf(go);
            }
            float BankX(float z) => z > 492f ? Mathf.Min(1700f, VfTrenchX1 + (z - 492f) / 0.27f) : z < -412f ? Mathf.Min(1700f, VfTrenchX1 + (-412f - z) / 0.25f) : -1f;
            var gv = new List<Vector3>(); var guv = new List<Vector2>(); var gt = new List<int>();
            for (float z = -1100f; z < 1100f; z += 2f)
            {
                float zm = z + 1f; var spans = new List<(float a, float b)>();
                if (!(zm > VfGorgeZ0 - E && zm < VfGorgeZ1 + E)) spans.Add((westX, BankX(zm)));
                else
                {
                    if (Mathf.Abs(zm) >= VfOutletZ + E)
                    {
                        if (zm < 0f && zm > VfLegBZ - E) spans.Add((VfLegBX1(zm) + E, VfGroundEdge(zm)));   // B04b: Leg B
                        else spans.Add((westX, VfGroundEdge(zm)));
                    }
                    float bx = BankX(zm); if (bx > 0f) spans.Add((VfLipX(zm) + 1.5f, bx));
                }
                foreach (var (a, b) in spans)
                {
                    if (b - a < 0.5f) continue;
                    int q = gv.Count;
                    gv.Add(new Vector3(a, 0, z)); gv.Add(new Vector3(b, 0, z)); gv.Add(new Vector3(b, 0, z + 2f)); gv.Add(new Vector3(a, 0, z + 2f));
                    foreach (int k in new[] { q, q + 1, q + 2, q + 3 }) guv.Add(new Vector2(gv[k].x / 26f, gv[k].z / 26f));
                    gt.AddRange(new[] { q, q + 2, q + 1, q, q + 3, q + 2 });
                }
            }
            var pm = new Mesh { name = "VfPlateau", indexFormat = IndexFormat.UInt32 };
            pm.SetVertices(gv); pm.SetUVs(0, guv); pm.SetTriangles(gt, 0); pm.RecalculateNormals(); pm.RecalculateTangents(); pm.RecalculateBounds();
            var pgo = new GameObject("Plateau North"); pgo.transform.SetParent(gr);
            pgo.AddComponent<MeshFilter>().sharedMesh = SaveMesh(pm, "VfPlateau");
            var pr = pgo.AddComponent<MeshRenderer>(); pr.sharedMaterial = matGround; pr.shadowCastingMode = ShadowCastingMode.Off;
            pgo.AddComponent<MeshCollider>().sharedMesh = pm; Surf(pgo);
            var ff = VfQuad("Rainforest Floor", gr, new Vector3(240f, 0.008f, VfOutletZ + 1f), new Vector3(598f, 0.008f, VfOutletZ + 1f), new Vector3(598f, 0.008f, 600f), new Vector3(240f, 0.008f, 600f), new Vector2(15f, 20f), matForestFloor);
            var fm = ff.GetComponent<MeshFilter>().sharedMesh; if (fm.normals[0].y < 0) { fm.triangles = fm.triangles.Reverse().ToArray(); fm.RecalculateNormals(); }
            var ff2 = VfQuad("Rim Floor South", gr, new Vector3(520f, 0.008f, -420f), new Vector3(600f, 0.008f, -420f), new Vector3(600f, 0.008f, -VfOutletZ - 1f), new Vector3(520f, 0.008f, -VfOutletZ - 1f), new Vector2(4f, 13f), matForestFloor);
            var fm2 = ff2.GetComponent<MeshFilter>().sharedMesh; if (fm2.normals[0].y < 0) { fm2.triangles = fm2.triangles.Reverse().ToArray(); fm2.RecalculateNormals(); }
        }
        {
            var gz = new GameObject("Gorges (Batoka basalt)").transform; gz.SetParent(trackRoot);
            float bottom = -VfGorgeDepth + 2f, ry = -VfGorgeDepth + 4f;
            // --- the near rock: west end wall, north rim, Danger Point, Leg A, the Knife-Edge, south rim, east end wall (one mitred path) ---
            var path = new List<Vector3>(); var grp = new List<int>();
            const float capY = -1.2f;
            void PA(float x, float z, int g) { path.Add(new Vector3(x, capY, z)); grp.Add(g); }
            for (float x = VfLipX(VfGorgeZ1) + 6f; x > VfRimX(VfGorgeZ1) + 3f; x -= 6f) PA(x, VfGorgeZ1 + 1.5f * VfN(x / 14f, 1f), 0);
            for (float z = VfGorgeZ1; z > VfOutletZ + 1f; z -= 3f) PA(VfRimX(z), z, 1);
            PA(VfRimX(VfOutletZ), VfOutletZ, 1);                                                    // Danger Point
            for (float x = VfRimX(VfOutletZ) - 6f; x > VfOutletX0 + 3f; x -= 6f) PA(x, VfOutletZ + 1.8f * VfN(x / 17f, 5f), 2);
            PA(VfOutletX0, VfOutletZ, 2);
            for (float z = VfOutletZ - 6f; z > -VfOutletZ + 3f; z -= 6f) PA(VfOutletX0 - 1.8f * VfN(z / 17f, 8f), z, 3);
            // B04b: the bend. The west wall runs on south as Leg B, across its narrow end, back up its east wall to the south wall of Leg A
            for (float z = -VfOutletZ; z > VfLegBZ + 3f; z -= 6f) PA(VfOutletX0 - 1.8f * VfN(z / 17f, 8f), z, 3);
            PA(VfOutletX0, VfLegBZ, 7);
            for (float x = VfOutletX0 + 6f; x < VfLegBX1(VfLegBZ) - 3f; x += 6f) PA(x, VfLegBZ - 1.5f * VfN(x / 9f, 2f), 7);
            for (float z = VfLegBZ; z < -VfOutletZ - 3f; z += 6f) PA(VfLegBX1(z) + 1.8f * VfN(z / 17f, 13f), z, 7);
            PA(VfLegBX1(-VfOutletZ), -VfOutletZ, 4);
            for (float x = VfLegBX1(-VfOutletZ) + 6f; x < VfRimX(-VfOutletZ) - 3f; x += 6f) PA(x, -VfOutletZ - 1.8f * VfN(x / 17f, 11f), 4);
            PA(VfRimX(-VfOutletZ), -VfOutletZ, 5);                                                  // the Knife-Edge
            for (float z = -VfOutletZ - 3f; z > VfGorgeZ0; z -= 3f) PA(VfRimX(z), z, 5);
            for (float x = VfRimX(VfGorgeZ0); x < VfLipX(VfGorgeZ0) + 6f; x += 6f) PA(x, VfGorgeZ0 - 1.5f * VfN(x / 14f, 4f), 6);
            var cv = new List<Vector3>(); var cuv = new List<Vector2>(); var ct = new[] { new List<int>(), new List<int>() };
            var pn = VfCliff(path, -1, bottom, 1f, 1.5f, null, 1905, cv, cuv, ct, p => p.x < 596f ? 1 : 0);   // submesh 0 wet (First Gorge), 1 dry (Leg A)
            void CliffGo(string name, List<Vector3> v, List<Vector2> uv, List<int>[] t, Material[] mats)
            {
                var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                m.SetVertices(v); m.SetUVs(0, uv); if (vfCliffWN.Count == v.Count) m.SetUVs(1, vfCliffWN); m.subMeshCount = t.Length; for (int k = 0; k < t.Length; k++) m.SetTriangles(t[k], k);
                m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
                var go = new GameObject(name); go.transform.SetParent(gz);
                go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(m, "Vf" + name.Replace(" ", ""));
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
            }
            var gWet = VfBasaltMat("VfGorgeBasaltWet", true); var gDry = VfBasaltMat("VfGorgeBasaltDry", false);
            CliffGo("Rim Cliffs", cv, cuv, ct, new[] { gWet ?? matCliffWet, gDry ?? matCliffDry });
            // rim cap: bare wet rock from the barrier (or 9.5 m back) to the edge; flat by the barrier, then falling 1.2 m to the edge
            for (int g = 0; g <= 7; g++)
            {
                int a = grp.IndexOf(g), b = grp.LastIndexOf(g); if (a < 0) continue; if (a > 0) a--;
                int a0 = a, cnt = b - a + 1; if (cnt < 2) continue;
                Vector3 CapP(int i, int j)
                {
                    int k = a0 + i; Vector3 p = path[k], nn = pn[k];
                    if (j == 2) return p;
                    bool rimSeg = (grp[k] == 1 || grp[k] == 5) && Mathf.Abs(p.z) > VfOutletZ + 1f;
                    if (rimSeg) { float xi = VfCapInner(p.z); return new Vector3(j == 0 ? xi : Mathf.Max(xi + 1.3f, p.x - 2.5f), -0.02f, p.z); }
                    return new Vector3(p.x, -0.02f, p.z) - nn * (j == 0 ? 9.5f : 2.5f);
                }
                VfSheet($"Rim Cap {g}", gz, cnt, 3, CapP, (i, j) => { var p = CapP(i, j); return new Vector2(p.x, p.z); }, null, null, matRimRock, true);
            }
            // --- the falls wall (wet, sheer): follows the lip plan, buttresses and island faces stand proud, Devil's Cataract leans ---
            var fpath = new List<Vector3>();
            for (float z = VfGorgeZ0 - 6f; z <= VfGorgeZ1 + 6f; z += 3f) fpath.Add(new Vector3(VfLipX(z) - VfProud(z), VfLipTop(z), z));
            var fv = new List<Vector3>(); var fuv = new List<Vector2>(); var ft = new[] { new List<int>() };
            VfCliff(fpath, -1, bottom, 0.25f, 0.6f, p => VfChute(p.z), 1855, fv, fuv, ft, null);
            CliffGo("Falls Wall", fv, fuv, ft, new[] { VfBasaltMat("VfGorgeBasaltFalls", true, falls: true) ?? matCliffWet });
            VfSheet("Lip Sill", gz, fpath.Count, 3, (i, j) => { var p = fpath[i]; float lx = VfLipX(p.z); return j == 0 ? p : j == 1 ? new Vector3(lx + 2f, p.y, p.z) : new Vector3(lx + 10f, p.y - 2.6f, p.z); },
                (i, j) => new Vector2(fpath[i].z, j * 5f), null, null, matRimRock, true);
            log.AppendLine($"gorges: rim cliffs {cv.Count} verts along {path.Count} rim points, falls wall {fv.Count} verts; First Gorge z {VfGorgeZ0:F0}..{VfGorgeZ1:F0} closed at both ends, depth {VfGorgeDepth:F0} m, lip {VfLipY:F0} m; outlet x {VfOutletX0:F0}..rim |z| < {VfOutletZ:F0}");

            // --- water: the Zambezi above the falls (wide, glassy, sliding to the lip), the churn under the mist, Leg A ---
            var horizon = Palette.Hex("#B7C7D3");
            var matZam = WaterMat("VfZambezi", Palette.Hex("#35513F"), Palette.Hex("#6C7A4C"), horizon);
            var rip = WaterTex("water_normal_ripple_1k.png", true); if (rip) matZam.SetTexture("_NormalA", rip);
            matZam.SetFloat("_TileA", 18f); matZam.SetFloat("_TileB", 7f); matZam.SetVector("_FlowA", new Vector4(0.5f, 0.06f, 0, 0)); matZam.SetVector("_FlowB", new Vector4(0.32f, -0.05f, 0, 0));
            matZam.SetFloat("_NormalStrength", 0.45f); matZam.SetFloat("_ShoreMode", 1f); matZam.SetFloat("_DepthDist", 45f); matZam.SetFloat("_FoamWidth", 3.5f);
            matZam.SetFloat("_Caps", 0f); matZam.SetFloat("_Spec", 1.6f); matZam.SetFloat("_HorizonStart", 1100f); matZam.SetFloat("_HorizonEnd", 2600f);
            EditorUtility.SetDirty(matZam); AssetDatabase.SaveAssetIfDirty(matZam);   // set after Save(): written at once, or a later asset reload restores the shader defaults (the river went white)
            float[] offs = { 0f, 2f, 5f, 10f, 20f, 40f, 80f, 160f, 320f, 640f, 970f };
            Vector3 RivP(int i, int j)
            {
                float t = i / 95f, off = offs[j], wd = 14f * VfS(2f, 20f, off);
                float z0 = Mathf.Lerp(-412f, 492f, t), z = Mathf.Lerp(-412f - 0.25f * off - wd, 492f + 0.27f * off + wd, t);
                return new Vector3(VfTrenchX1 + off - 0.3f + (VfLipX(z0) - VfTrenchX1) * Mathf.Max(0f, 1f - off / 160f), VfRiverY, z);
            }
            VfSheet("Zambezi (above the falls)", gz, 96, offs.Length, RivP, null, (i, j) =>
            {
                float t = i / 95f, off = offs[j], wd = 14f * VfS(2f, 20f, off), width = 904f + 0.52f * off + 2f * wd;
                return new Vector2(Mathf.Min(off, Mathf.Max(0f, Mathf.Min(t, 1f - t) * width - wd) + 4f), 0f);
            }, null, matZam, true);
            var matGorgeW = WaterMat("VfGorgeRiver", Palette.Hex("#1F3A32"), Palette.Hex("#2F4F45"), horizon);
            matGorgeW.SetFloat("_TileA", 30f); matGorgeW.SetFloat("_TileB", 11f); matGorgeW.SetVector("_FlowA", new Vector4(6.5f, 0.6f, 0, 0)); matGorgeW.SetVector("_FlowB", new Vector4(4.5f, -0.8f, 0, 0));
            matGorgeW.SetFloat("_ShoreMode", 1f); matGorgeW.SetFloat("_DepthDist", 26f); matGorgeW.SetFloat("_FoamWidth", 9f); matGorgeW.SetFloat("_Caps", 0.55f); matGorgeW.SetFloat("_NormalStrength", 1.0f);
            EditorUtility.SetDirty(matGorgeW); AssetDatabase.SaveAssetIfDirty(matGorgeW);
            float[] lz = { -94f, -70f, -30f, 30f, 70f, 94f }, lb = { 0f, 14f, 50f, 50f, 14f, 0f };
            VfSheet("Zambezi (Leg A)", gz, 24, 6, (i, j) => new Vector3(368f + i * 10.5f, ry, lz[j]), null, (i, j) => new Vector2(lb[j], 0f), null, matGorgeW, true);
            float[] bz = { 0f, 0.1f, 0.9f, 1f };
            VfSheet("Zambezi (Leg B)", gz, 4, 12, (i, j) => { float z = -90f - j * 17.5f, x1 = VfLegBX1(Mathf.Max(z, VfLegBZ)) + 10f; return new Vector3(Mathf.Lerp(368f, x1, bz[i]), ry - 0.03f, z); },
                null, (i, j) => new Vector2(i == 0 || i == 3 ? 0f : 12f, 0f), null, matGorgeW, true);
            VfSheet("Zambezi (First Gorge)", gz, 2, 2, (i, j) => new Vector3(i == 0 ? 594f : 790f, ry - 0.05f, j == 0 ? VfGorgeZ0 - 14f : VfGorgeZ1 + 14f), null, (i, j) => new Vector2(2f, 0f), null, matGorgeW, true);

            // --- islands: Cataract Island and Livingstone Island on the lip, low flat river islands (more near the lip), pale rock islets ---
            var irng = new System.Random(1855);
            float IR(float a, float b) => a + (float)irng.NextDouble() * (b - a);
            vfIslands.Add((new Vector3(780f, VfRiverY, 415f), 104f, 62f, 2.8f, 1));
            vfIslands.Add((new Vector3(766f, VfRiverY, 80f), 72f, 34f, 2.4f, 2));
            for (int k = 0; k < 15; k++)
            {
                float u = IR(0f, 1f), len = IR(30f, 200f), x = Mathf.Max(790f + 760f * u * u, 765f + len / 2f);
                float z = IR(-412f - 0.25f * (x - VfTrenchX1) + 40f, 492f + 0.27f * (x - VfTrenchX1) - 40f);
                vfIslands.Add((new Vector3(x, VfRiverY, z), len, len * IR(0.22f, 0.4f), IR(0.6f, 1.5f), 0));
            }
            for (int k = 0, tries = 0; k < 9 && tries < 200; tries++)
            {
                float z = IR(-400f, 372f); if (VfWaterAt(z) < 0.3f) continue;
                vfIslands.Add((new Vector3(VfLipX(z) + IR(3f, 9f), VfRiverY, z), IR(5f, 12f), IR(3f, 6f), IR(0.4f, 0.9f), 3)); k++;
            }
            var iv = new List<Vector3>(); var it = new[] { new List<int>(), new List<int>() };
            float[] rr = { 0f, 0.55f, 0.85f, 1f, 1.05f }, hh = { 1f, 0.95f, 0.7f, 0.05f, -1f };
            foreach (var isl in vfIslands)
            {
                const int segs = 16; int q = iv.Count, sm = isl.kind == 3 ? 1 : 0;
                iv.Add(isl.c + Vector3.up * isl.h);
                for (int r = 1; r < rr.Length; r++)
                    for (int s = 0; s < segs; s++)
                    {
                        float a = s * Mathf.PI * 2f / segs, wob = 0.85f + 0.3f * VfN(isl.c.x * 0.07f + s * 0.9f, isl.c.z * 0.05f + r * 0.3f);
                        iv.Add(isl.c + new Vector3(Mathf.Cos(a) * isl.len / 2f * rr[r] * wob, hh[r] > 0f ? isl.h * hh[r] : hh[r], Mathf.Sin(a) * isl.wid / 2f * rr[r] * wob));
                    }
                for (int s = 0; s < segs; s++) it[sm].AddRange(new[] { q, q + 1 + (s + 1) % segs, q + 1 + s });
                for (int r = 1; r < rr.Length - 1; r++)
                    for (int s = 0; s < segs; s++)
                    {
                        int a1 = q + 1 + (r - 1) * segs + s, a2 = q + 1 + (r - 1) * segs + (s + 1) % segs, b1 = a1 + segs, b2 = a2 + segs;
                        it[sm].AddRange(new[] { a1, a2, b2, a1, b2, b1 });
                    }
            }
            var im = new Mesh { name = "VfIslands" }; im.SetVertices(iv); im.subMeshCount = 2; im.SetTriangles(it[0], 0); im.SetTriangles(it[1], 1); im.RecalculateNormals(); im.RecalculateBounds();
            var igo = new GameObject("Zambezi Islands (rock)"); igo.transform.SetParent(gz);
            igo.AddComponent<MeshFilter>().sharedMesh = SaveMesh(im, "VfIslands");
            var imr = igo.AddComponent<MeshRenderer>(); imr.shadowCastingMode = ShadowCastingMode.Off;
            imr.sharedMaterials = new[] { Mat("VfIsland", Palette.Hex("#566033"), null, Vector2.one, 0.08f), Mat("VfIslet", Palette.Hex("#A39A88"), null, Vector2.one, 0.25f) };
            // --- the far side: a low riverine tree line along both banks and across the far reach, a faint line of hills behind ---
            Material Unlit(string name, Color c) { var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name }; m.SetColor("_BaseColor", c); m.SetFloat("_Cull", 0f); return Save(m, name); }
            var matTree = Unlit("VfTreeLine", Palette.Hex("#42592F")); var matHills = Unlit("VfFarHills", Palette.Hex("#8C9CA0"));
            var bank = new List<Vector3>();   // starts 110 m upstream of the lip: the near banks carry real (primitive) trees from VfDress
            for (float x = 840f; x <= 1700f; x += 3f) bank.Add(new Vector3(x, 0, 492f + 0.27f * (x - VfTrenchX1) + 6f));
            for (float z = 492f + 0.27f * 970f; z >= -412f - 0.25f * 970f; z -= 3f) bank.Add(new Vector3(1700f, 0, z));
            for (float x = 1700f; x >= 840f; x -= 3f) bank.Add(new Vector3(x, 0, -412f - 0.25f * (x - VfTrenchX1) - 6f));
            VfSheet("Far Bank Tree Line", gz, bank.Count, 2, (i, j) => bank[i] + Vector3.up * (j == 0 ? VfRiverY - 0.5f : 7f + 6f * VfN(i * 0.11f, 2.2f) + 3f * VfN(i * 0.47f, 5.1f)), (i, j) => new Vector2(i, j), null, null, matTree);
            VfSheet("Far Hills", gz, 60, 2, (i, j) => new Vector3(2150f + 120f * Mathf.Sin(i * 0.4f), j == 0 ? -4f : 18f + 20f * VfN(i * 0.21f, 7.7f), -1700f + i * 58f), (i, j) => new Vector2(i, j), null, null, matHills);
            log.AppendLine($"river: Zambezi above the falls y {VfRiverY} from the lip to x 1700 (banks diverging), {vfIslands.Count(x => x.kind < 3)} islands + {vfIslands.Count(x => x.kind == 3)} lip islets, far-bank tree line {bank.Count} posts, Leg A + First Gorge water at y {ry:F0}");
        }

        var marks = new GameObject("Road Markings").transform;   // edge lines are RoadGen's paint submesh

        // ---------- checkpoints (10; none on the bridge, where poles would hang over the gorge) ----------
        int IndexAtArc(float s) { int best = 0; float bd = float.MaxValue; for (int i = 0; i < n; i++) { float d = Mathf.Abs(arc[i] - s); d = Mathf.Min(d, L - d); if (d < bd) { bd = d; best = i; } } return best; }
        float[] cpArcs = { VfStartArc, 470, 693, 875, 1061, 1288, 1538, 1838, 2114, 2388 };
        var cps = new List<Checkpoint>();
        var cpRoot = new GameObject("Checkpoints").transform;
        for (int k = 0; k < cpArcs.Length; k++)
        {
            int i = k == 0 ? 0 : IndexAtArc(cpArcs[k]);
            float fl = WallFace(i, -1), fr = WallFace(i, 1);
            float pl = fl + Thick(i, -1) + 1.0f, pr = fr + Thick(i, 1) + 1.0f;
            cps.Add(Gate(k, center[i], tangents[i], k == 0 ? matChecker : matBanner, matPole, cpRoot, pl, pr, fl + fr, (fr - fl) / 2f, true));
        }
        log.AppendLine($"checkpoints: {cps.Count} at arcs " + string.Join(", ", cpArcs.Select((a, k) => $"{arc[k == 0 ? 0 : IndexAtArc(a)]:F0}")));
        {
            var rot = Quaternion.LookRotation(tangents[0]);
            Vector3 r = Vector3.Cross(Vector3.up, tangents[0]).normalized;
            RoadDecals.Flat("Start Line", cpRoot, center[0] + Vector3.up * 0.05f, tangents[0], new Vector2(hw[0] * 2f, 1.2f), StartLineDecal("Vf", Palette.VicFalls.HotelWhite, Palette.ZimBlack));
            float pl = WallFace(0, -1) + VfWallThick + 2.2f, pr = WallFace(0, 1) + VfWallThick + 2.2f;
            StartGantryRig("Vf", cpRoot, center[0], tangents[0], pl, pr, matGantry, matPod, "start_zambezi_circuit_2048x330.png", 1);
        }

        // ---------- track path + racing line ----------
        var trackPath = new GameObject("Track Path").AddComponent<TrackPath>();
        trackPath.points = center.ToArray();
        trackPath.halfWidth = Enumerable.Range(0, n).Min(i => hw[i] + curb[i]);
        trackPath.wallOffset = Enumerable.Range(0, n).Min(i => Mathf.Min(WallFace(i, -1), WallFace(i, 1)));
        trackPath.Init();
        var racingLine = new GameObject("Racing Line").AddComponent<RacingLine>();
        racingLine.source = trackPath;
        racingLine.halfWidth = trackPath.halfWidth;
        racingLine.halfWidths = Enumerable.Range(0, n).Select(i => hw[i] + curb[i]).ToArray();
        racingLine.Init();
        log.AppendLine($"racing line {racingLine.Length:F0} m, {racingLine.Corners.Length} corners detected, half width {trackPath.halfWidth:F1}..{racingLine.halfWidths.Max():F1} m");

        // ---------- grid: 6 slots behind the S/F line, 2 columns, 8 m stagger (the straight runs south) ----------
        var roster = AIDriverProfile.Roster().OrderByDescending(p => p.cornering).ToArray();
        float[] bias = { -1.2f, 1.0f, -0.6f, 1.4f, 0.4f };
        int playerSlot = GameSession.For(Difficulty.Medium).playerGridSlot;
        var allCars = new List<CarController>(); var racers = new List<Racer>();
        CarController car = null; int ai = 0;
        var gridMarks = new GameObject("Grid Boxes").transform;
        var gridDecal = PlainDecal("VfGridDecal", Palette.VicFalls.HotelWhite);
        float sf = trackPath.Project(center[0]);
        for (int slot = 0; slot < 6; slot++)
        {
            float d = trackPath.Wrap(sf - (40f + slot * 8f));
            Vector3 fwd = trackPath.TangentAt(d), rr = trackPath.RightAt(d);
            float lat = slot % 2 == 0 ? 3f : -3f;
            Vector3 pos = trackPath.PointAt(d) + rr * lat;
            var rot = Quaternion.LookRotation(fwd);
            RoadDecals.Flat("Grid Mark", gridMarks, pos + fwd * 3.0f + Vector3.up * 0.05f, fwd, new Vector2(2.4f, 0.25f), gridDecal);
            RoadDecals.Flat("Grid Mark", gridMarks, pos + fwd * 2.1f + rr * Mathf.Sign(lat) * 1.2f + Vector3.up * 0.05f, fwd, new Vector2(0.25f, 1.8f), gridDecal);
            if (slot == playerSlot)
            {
                car = BuildCar(pos, fwd, true, Palette.CarPrimary, $"Player Car ({PlayerCar.display})");
                var me = AIDriverProfile.PlayerBrain();
                var pr = car.gameObject.AddComponent<Racer>(); pr.driverName = me.driverName; pr.isPlayer = true;
                pr.number = me.number; pr.code = me.code; pr.team = me.team;
                racers.Add(pr); allCars.Add(car);
                continue;
            }
            var prof = roster[ai];
            var aiCar = BuildCar(pos, fwd, false, prof.paint, $"AI Car #{prof.number} {prof.code} ({prof.team})", CarFor(prof.code));
            var drv = aiCar.gameObject.AddComponent<AIDriver>();
            drv.profile = prof; drv.line = racingLine; drv.laneBias = bias[ai];
            var ar = aiCar.gameObject.AddComponent<Racer>(); ar.driverName = prof.driverName;
            ar.number = prof.number; ar.code = prof.code; ar.team = prof.team;
            racers.Add(ar); allCars.Add(aiCar);
            ai++;
        }
        log.AppendLine($"grid: {ai} AI + player in P{playerSlot + 1}, 40..80 m behind the S/F line");

        // ---------- the falls: cascade curtain, lip foam, spray + mist particles, rainbow ----------
        VfFalls(trackRoot, matSprayLit);

        // ---------- bridge, vegetation, props (merged, no colliders, keep-out + gorge asserted) ----------
        VfDress(center, tangents, arc, L, WallFace, Thick, i => VfSectors[sector[i]].name, matSteelSolid, matStone);

        // ---------- lighting, race ----------
        VfLighting();
        var trackCfg = EnsureTrackConfig(VfConfigPath, "vicfalls", "Victoria Falls — Zambezi Circuit", "VictoriaFalls", Mathf.Ceil(L * 3 / 25f / 5f) * 5f, L);
        SetupRace(car, cps, racers, allCars, trackPath, trackCfg, VfPost(), 2000f);
        log.AppendLine($"TrackConfig {VfConfigPath}: aiPace {trackCfg.aiPace}, laps {trackCfg.laps}, par {trackCfg.parSeconds}");

        EditorSceneManager.SaveScene(scene, VfScenePath);
        if (SceneryV2Enabled) log.AppendLine(SceneryV2.Apply("vicfalls"));   // N2: terrain, re-seated props, ground transitions (before the HD probes)
        if (HDEnabled) log.AppendLine(HDVisuals.Track("vicfalls")); if (HDEnabled && B11Enabled) { log.AppendLine(HDVisuals.B11("vicfalls")); log.AppendLine(BuildScene.B11Tyres()); }   // B11: ground + surfaces   // D9: HD materials / sky / probes after every rebuild
        if (SceneryV2Enabled) log.AppendLine(SceneryV2.Haze("vicfalls"));    // N2: per-track haze over the HDRI sky
        if (B13Enabled) log.AppendLine(B13DistanceBoards(VfScenePath));   // B13 (A091): 150/100/50 braking boards
        log.Append(Wildlife.Build("vicfalls"));                              // WL1: herds + birds on the final ground (throws on keep-out)
        EnsureBuildScenes(VfScenePath);
        var order = new[] { MenuScenePath, ScenePath, MbScenePath, VfScenePath, CtScenePath };
        EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(x => File.Exists(x.path)).OrderBy(x => { int k = System.Array.IndexOf(order, x.path); return k < 0 ? 99 : k; }).ToArray();
        AssetDatabase.SaveAssets();
        log.AppendLine("build scenes (ordered): " + string.Join(", ", EditorBuildSettings.scenes.Select(x => x.path)));
        log.AppendLine("saved " + VfScenePath);
        return log.ToString();
    }

    // ================= B04a (docs/VICFALLS_SPEC.md §3.2–3.5): the place =================
    // Game +x = upstream, +z = the western (Zimbabwean) end. The lip is at track level; the west rim is a ragged line 2.5 m
    // behind the left barrier in the view windows; the First Gorge is closed at z -430 and +520; the only outlet is the gap.
    static float[] vfRim, vfWallX;                                   // per metre of z from VfGorgeZ0 - 10
    static readonly List<(Vector3 c, float len, float wid, float h, int kind)> vfIslands = new List<(Vector3, float, float, float, int)>();   // kind 0 river, 1 Cataract, 2 Livingstone, 3 pale islet
    static float VfS(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3f - 2f * t); }
    static float VfWin(float z, float a, float b, float e) => VfS(a - e, a + e, z) * (1f - VfS(b - e, b + e, z));
    static float VfN(float a, float b) => Mathf.PerlinNoise(a + 1031.7f, b + 517.3f);

    static float VfRimSpec(float z)
    {
        if (z <= -VfOutletZ) return 604f;
        if (z < VfOutletZ) return 603f;
        float[] cz = { 85, 130, 136, 150, 164, 170, 297, 304, 315, 326, 332, 350, 376, 400, 426, 455, 470, 500, 540 };   // promontories C2 (z 130..170) and C1 (z 300..330) carry the rim clumps
        float[] cx = { 603, 602.5f, 615, 616, 615, 602.5f, 603, 616, 618, 616, 606, 608, 612, 619, 623, 616, 622, 630, 632 };
        for (int k = 0; k < cz.Length - 1; k++) if (z <= cz[k + 1]) return Mathf.Lerp(cx[k], cx[k + 1], VfS(cz[k], cz[k + 1], z));
        return cx[cx.Length - 1];
    }
    static float VfTab(float[] t, float z) { float f = Mathf.Clamp(z - (VfGorgeZ0 - 10f), 0f, t.Length - 1.001f); int i = (int)f; return Mathf.Lerp(t[i], t[i + 1], f - i); }
    static float VfRimX(float z) => vfRim == null ? VfRimSpec(z) : VfTab(vfRim, z);
    static float VfWallAt(float z) { if (vfWallX == null) return -1e9f; float f = Mathf.Clamp(z - (VfGorgeZ0 - 10f), 0f, vfWallX.Length - 1f); return vfWallX[Mathf.RoundToInt(f)]; }
    static float VfCapInner(float z) { float rim = VfRimX(z), w = VfWallAt(z); return w > rim - 9.5f ? w - 0.3f : rim - 9.5f; }
    static float VfGroundEdge(float z) { float rim = VfRimX(z), w = VfWallAt(z); return (w > rim - 9.5f ? w - 0.1f : rim - 2.5f) - 2.2f; }

    // The rim follows the outer face of the left barrier (+2.5 m) wherever the spec line would come closer, so walls never move.
    static void VfBuildRim(List<Vector3> center, Vector3[] right, System.Func<int, int, float> face, System.Func<int, int, float> thick, System.Func<int, bool> bridge)
    {
        int len = (int)(VfGorgeZ1 - VfGorgeZ0) + 21; float zb = VfGorgeZ0 - 10f;
        var wall = new float[len]; for (int k = 0; k < len; k++) wall[k] = -1e9f;
        for (int i = 0; i < center.Count; i++)
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 w = center[i] + right[i] * side * (face(i, side) + thick(i, side));
                if (w.x < 540f) continue;
                int k0 = Mathf.FloorToInt(w.z - zb);
                for (int k = k0 - 4; k <= k0 + 5; k++) if (k >= 0 && k < len) wall[k] = Mathf.Max(wall[k], w.x);
            }
        var rim = new float[len];
        for (int k = 0; k < len; k++)
        {
            float z = zb + k, wl = Mathf.Abs(z) < VfOutletZ - 6f ? -1e9f : wall[k];
            float r = Mathf.Max(VfRimSpec(z), wl + 2.5f) + 1.5f * VfN(z / 9f, 3.3f);
            r = Mathf.Max(r, wl + 2.5f + 2.9f * VfWin(z, 244f, 256f, 3f));   // a small plinth for the start gantry leg
            rim[k] = r;
        }
        vfWallX = wall; vfRim = rim;
    }

    static float VfLipX(float z)
    {
        float x = VfTrenchX1 + 4f * Mathf.Sin(z / 37f + 1.3f) + 2.2f * Mathf.Sin(z / 13.7f + 0.4f);
        x += 12f * VfWin(z, 452f, 488f, 6f);                                                              // Devil's Cataract: the head of the chute
        if (Mathf.Abs(z) < 62f) x += 25f * Mathf.Pow(Mathf.Max(0f, 1f - (z / 62f) * (z / 62f)), 0.6f);    // Horseshoe Falls
        float az = (z + 245f) / 27f; if (Mathf.Abs(az) < 1f) x += 15f * Mathf.Pow(1f - az * az, 0.6f);    // Armchair
        return x;
    }
    // Water sections in real order, west (+z) to east (VICFALLS_SPEC §3.3): z from, z to, density.
    static readonly (float a, float b, float d)[] VfWaterSpans =
    {
        (452, 488, 1f),                                             // Devil's Cataract
        (384, 388, 0.35f), (441, 446, 0.4f),                        // veils at the edges of Cataract Island
        (102, 378, 0.88f),                                          // Main Falls
        (75, 79, 0.3f), (86, 89, 0.25f),                            // threads on Livingstone Island
        (-58, 58, 0.75f),                                           // Horseshoe Falls
        (-218, -64, 0.8f),                                          // Rainbow Falls
        (-268, -224, 0.5f),                                         // Armchair
        (-292, -273, 0.6f), (-323, -304, 0.5f), (-353, -336, 0.6f), (-385, -366, 0.5f), (-408, -396, 0.45f),   // Eastern Cataract ribbons
    };
    static readonly (float c, float hw, float proud)[] VfButtresses =
    {
        (310, 4, 5), (236, 6, 7), (160, 3.5f, 4.5f), (100, 3, 5), (60, 3, 6), (-61, 5, 7), (-112, 4.5f, 5), (-166, 3.5f, 4.5f), (-221, 4, 6), (-270.5f, 3, 5),
    };
    static float VfWaterBase(float z) { float d = 0f; foreach (var s in VfWaterSpans) d = Mathf.Max(d, s.d * VfWin(z, s.a, s.b, 1.5f)); return d; }
    static float VfWaterAt(float z)   // at the lip: the buttresses part the water; lower down the streams close over them (curtain alpha)
    {
        float d = VfWaterBase(z);
        foreach (var b in VfButtresses) d *= 1f - 0.8f * VfWin(z, b.c - b.hw, b.c + b.hw, 2f + 1.5f * VfN(z / 5f, b.c));
        return d;
    }
    static float VfButt(float z) { float p = 0f; foreach (var b in VfButtresses) p = Mathf.Max(p, VfWin(z, b.c - b.hw * 0.6f, b.c + b.hw * 0.6f, Mathf.Max(3f, b.hw))); return p; }
    static float VfProud(float z)   // metres the rock stands in front of the lip line
    {
        float p = 0f;
        foreach (var b in VfButtresses) p = Mathf.Max(p, b.proud * VfWin(z, b.c - b.hw * 0.6f, b.c + b.hw * 0.6f, Mathf.Max(3f, b.hw)));
        return Mathf.Max(p * 0.3f, 4f * Mathf.Max(VfWin(z, 380f, 450f, 3f), VfWin(z, 62f, 98f, 3f)));   // buttresses start as a low nose and grow with depth (VfChute)
    }
    static float VfIsleTop(float z) => Mathf.Max(VfWin(z, 381f, 449f, 3f), VfWin(z, 63f, 97f, 3f));
    static float VfLipTop(float z) => VfLipY - 0.2f + 3.6f * VfIsleTop(z) + 2.2f * Mathf.Max(VfS(489f, 493f, z), 1f - VfS(-413f, -409f, z)) + 1.2f * VfButt(z);
    static float VfChute(float z) => 0.5f * VfWin(z, 452f, 488f, 6f);                // Devil's Cataract slopes (about 63 deg)
    static float VfMistTop(float z) => -70f + 25f * VfWin(z, -240f, 400f, 40f);       // top of the gorge fill

    static Texture2D VfTex(string file, bool srgb)
    {
        string src = "HDStaging/campaign/vicfalls_f10/" + file, dst = WaterTexDir + "/" + file;
        if (!File.Exists(dst))
        {
            if (!File.Exists(src)) return null;
            Directory.CreateDirectory(WaterTexDir); File.Copy(src, dst);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport);
        }
        var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
        if (ti && (ti.sRGBTexture != srgb || ti.wrapMode != TextureWrapMode.Repeat || ti.anisoLevel != 8))
        {
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = srgb; ti.wrapMode = TextureWrapMode.Repeat; ti.mipmapEnabled = true; ti.anisoLevel = 8;
            ti.alphaIsTransparency = false; ti.maxTextureSize = 1024; ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
    }

    static Material VfFallsMat(string name, Texture2D tex, Color lit, Color shadow, float tileV, float speed, float pow, bool lum, float alpha, float soft, int queue,
                               float scrollU = 0f, float cut0 = 0f, float cut1 = 1f)
    {
        var sh = Shader.Find("Sunscar/Falls");
        if (!sh) { AssetDatabase.ImportAsset("Assets/SunscarRun/Shaders/Falls.shader", ImportAssetOptions.ForceSynchronousImport); sh = Shader.Find("Sunscar/Falls"); }
        if (!sh) throw new System.Exception("Sunscar/Falls shader missing");
        var m = new Material(sh) { name = name };
        if (tex) m.SetTexture("_MainTex", tex);
        m.SetColor("_Lit", lit); m.SetColor("_Shadow", shadow); m.SetFloat("_TileV", tileV); m.SetFloat("_Speed", speed); m.SetFloat("_Pow", pow);
        m.SetFloat("_Lum", lum ? 1f : 0f); m.SetFloat("_Alpha", alpha); m.SetFloat("_SoftDist", soft); m.SetFloat("_ScrollU", scrollU); m.SetFloat("_Cut0", cut0); m.SetFloat("_Cut1", cut1);
        m.SetFloat("_SunMix", lum ? 0.1f : 0.3f);
        m.renderQueue = queue;
        return Save(m, name);
    }

    // nu x nv grid sheet (i along, j across). Used for the curtain layers, the river, foam, fog sheets, caps and tree lines.
    static GameObject VfSheet(string name, Transform parent, int nu, int nv, System.Func<int, int, Vector3> pos, System.Func<int, int, Vector2> uv,
                              System.Func<int, int, Vector2> uv2, System.Func<int, int, Color> col, Material mat, bool faceUp = false)
    {
        var v = new Vector3[nu * nv]; var u0 = new Vector2[nu * nv]; var u1 = uv2 != null ? new Vector2[nu * nv] : null; var c = col != null ? new Color[nu * nv] : null;
        for (int j = 0; j < nv; j++)
            for (int i = 0; i < nu; i++)
            {
                int k = j * nu + i; v[k] = pos(i, j); u0[k] = uv != null ? uv(i, j) : new Vector2(v[k].x / 8f, v[k].z / 8f);
                if (u1 != null) u1[k] = uv2(i, j); if (c != null) c[k] = col(i, j);
            }
        var t = new List<int>((nu - 1) * (nv - 1) * 6);
        for (int j = 0; j < nv - 1; j++)
            for (int i = 0; i < nu - 1; i++) { int a = j * nu + i, b = a + 1, d = a + nu, e = d + 1; t.Add(a); t.Add(d); t.Add(b); t.Add(b); t.Add(d); t.Add(e); }
        var mesh = new Mesh { name = name, indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.vertices = v; mesh.uv = u0; if (u1 != null) mesh.uv2 = u1; if (c != null) mesh.colors = c; mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals();
        if (faceUp) { float sy = 0f; foreach (var q in mesh.normals) sy += q.y; if (sy < 0f) { t.Reverse(); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); } }
        mesh.RecalculateTangents(); mesh.RecalculateBounds();
        var go = new GameObject(name); go.transform.SetParent(parent);
        go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, "Vf" + new string(name.Where(char.IsLetterOrDigit).ToArray()));
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    static void VfAddBox(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, float w, float h)   // box along a -> b (centre line), w wide, h high
    {
        Vector3 f = (b - a).normalized, r = Vector3.Cross(Vector3.up, f).normalized; if (r.sqrMagnitude < 0.5f) r = Vector3.right;
        Vector3 u = Vector3.Cross(f, r).normalized; int q = v.Count;
        foreach (var p in new[] { a, b }) { v.Add(p - r * w / 2 - u * h / 2); v.Add(p + r * w / 2 - u * h / 2); v.Add(p + r * w / 2 + u * h / 2); v.Add(p - r * w / 2 + u * h / 2); }
        int[] idx = { 0, 4, 5, 0, 5, 1, 1, 5, 6, 1, 6, 2, 2, 6, 7, 2, 7, 3, 3, 7, 4, 3, 4, 0, 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6 };
        foreach (int k in idx) t.Add(q + k);
    }

    // Basalt cliff under a rim polyline: columns 3..8 m wide pushed in and out (vertical joints), 3 benches (one lava flow each),
    // flat-shaded. side: +1/-1 = which side of the travel direction the gorge is on. Returns the mitred outward normals.
    // B08 (A025/A028): `Sunscar/Basalt` — triplanar basalt_dark_rock at two scales, columnar joints, seep streaks (F10), moss on ledges
    // and cracks, a green fringe over the rim on the spray side, warm-lifted shade, wet sheen + mist at the foot in the First Gorge.
    static Material VfBasaltMat(string name, bool wet, bool falls = false)
    {
        var sh = Shader.Find("Sunscar/Basalt"); if (!sh) return null;
        var m = new Material(sh) { name = name };
        string dir = HDVisuals.TexDir + "/basalt_dark_rock/";
        m.SetTexture("_Albedo", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "dark_rock_diff_2k.jpg"));
        m.SetTexture("_Normal", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "dark_rock_nor_gl_2k.jpg"));
        var seep = VfTex("basalt_seep_streak_512x1024.png", false); if (seep) m.SetTexture("_Seep", seep);
        if (!b05Noise) b05Noise = CtNoiseTex();
        m.SetTexture("_Noise", b05Noise);
        var st = File.Exists(dir + "dark_rock_stats.txt") ? File.ReadAllText(dir + "dark_rock_stats.txt").Split(new[] { ' ', '\n', '\r', '\t' }, System.StringSplitOptions.RemoveEmptyEntries) : new string[0];
        if (st.Length >= 3) m.SetVector("_TexMean", new Vector4(float.Parse(st[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(st[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(st[2], System.Globalization.CultureInfo.InvariantCulture), 0f));
        // spec §3.2: sunlit #5E4A3A, shade #2A2420, wet #1E1B1A (smoothness 0.55) in the First Gorge, dry 0.15 in Legs A/B
        m.SetColor("_Sun", Palette.Hex(wet ? "#5E4A3A" : "#665446")); m.SetColor("_Dark", Palette.Hex(wet ? "#33291F" : "#3A3029"));   // RW1a: dark end lifted (shade was near-black)
        m.SetColor("_Rust", Palette.Hex("#7A4A2C"));
        m.SetColor("_Moss", Palette.Hex(wet ? "#4A5E24" : "#77703C")); m.SetColor("_MossDark", Palette.Hex(wet ? "#1F2E12" : "#454428"));   // dry legs: yellow grass / scrub on ledges
        m.SetFloat("_MossAmt", wet ? 0.85f : 0.55f); m.SetFloat("_Fringe", wet && !falls ? 1f : falls ? 0.25f : 0.5f);
        m.SetFloat("_Wet", wet ? (falls ? 1f : 0.75f) : 0.05f); m.SetFloat("_Smooth", 0.15f); m.SetFloat("_WetSmooth", 0.55f);
        m.SetColor("_ShadeLift", wet ? new Color(0.074f, 0.058f, 0.046f) : new Color(0.090f, 0.068f, 0.050f));   // RW1a
        m.SetFloat("_Ambient", 1.45f);
        m.SetFloat("_MistAmt", wet ? 0.65f : 0.15f); m.SetFloat("_MistTop", wet ? 50f : 80f);
        m.SetFloat("_Joint", falls ? 4.2f : 3.1f);
        m.enableInstancing = false;
        return Save(m, name);
    }

    static readonly List<Vector3> vfCliffWN = new List<Vector3>();   // RW1a: per-vertex smooth wall normal of the last VfCliff (→ uv1)
    static Vector3[] VfCliff(List<Vector3> path, int side, float bottomY, float bench, float joint, System.Func<Vector3, float> lean, int seed,
                             List<Vector3> v, List<Vector2> uv, List<int>[] tris, System.Func<Vector3, int> sub)
    {
        vfCliffWN.Clear();
        int n = path.Count; var nrm = new Vector3[n]; var cum = new float[n];
        for (int i = 0; i < n; i++)
        {
            Vector3 t0 = i > 0 ? path[i] - path[i - 1] : path[1] - path[0], t1 = i < n - 1 ? path[i + 1] - path[i] : path[n - 1] - path[n - 2];
            t0.y = 0; t1.y = 0; t0.Normalize(); t1.Normalize();
            Vector3 n0 = Vector3.Cross(Vector3.up, t0) * side, n1 = Vector3.Cross(Vector3.up, t1) * side, m = (n0 + n1).normalized;
            nrm[i] = m / Mathf.Max(0.6f, Vector3.Dot(m, n0));
            if (i > 0) cum[i] = cum[i - 1] + Vector3.Distance(path[i - 1], path[i]);
        }
        float total = cum[n - 1]; int seg = 0;
        void Eval(float s, out Vector3 p, out Vector3 nn)
        {
            while (seg < n - 2 && cum[seg + 1] < s) seg++;
            while (seg > 0 && cum[seg] > s) seg--;
            float t = Mathf.Clamp01((s - cum[seg]) / Mathf.Max(1e-4f, cum[seg + 1] - cum[seg]));
            p = Vector3.Lerp(path[seg], path[seg + 1], t); nn = Vector3.Lerp(nrm[seg], nrm[seg + 1], t);
        }
        var rng = new System.Random(seed);
        float R() => (float)rng.NextDouble();
        var profs = new List<(Vector3[] p, float s, Vector3 nn)>();
        float s0 = 0f;
        while (s0 < total - 0.01f)
        {
            float w = 2.2f + 3.4f * R(), s1 = Mathf.Min(total, s0 + w); if (total - s1 < 1.8f) s1 = total;   // B08: columns 2.2–5.6 m (was 3–8): columnar jointing
            float jc = (R() - 0.5f) * 2f * joint;
            float[] dB = new float[3], oB = new float[3], oM = new float[4];
            float[] jA = new float[4], jB = new float[4];   // B08: per-column in/out of the face between the benches (fractured, not one plane)
            for (int k = 0; k < 4; k++) { jA[k] = (R() - 0.5f) * 1.6f * Mathf.Max(0.4f, joint); jB[k] = (R() - 0.5f) * 1.6f * Mathf.Max(0.4f, joint); }
            for (int k = 0; k < 3; k++) { dB[k] = 25f + 30f * k + 7f * (VfN(s0 / 140f, k * 7.7f + seed) - 0.5f) + (R() - 0.5f) * 0.9f; /* near-level benches: one lava flow each */ oB[k] = bench * (1.2f + 3.2f * VfN(s0 / 60f, k * 3.1f + 9f + seed)) * (0.85f + 0.3f * R()); }   // RW1a: ledge depth varies smoothly along the wall (per-column random made stair blocks)
            for (int k = 0; k < 4; k++) oM[k] = (0.2f + 0.7f * R()) * Mathf.Min(1f, joint);
            foreach (float s in new[] { Mathf.Min(s0 + 0.2f, (s0 + s1) / 2f), Mathf.Max(s1 - 0.2f, (s0 + s1) / 2f) })
            {
                Eval(s, out var p, out var nn);
                float ln = lean != null ? lean(p) : 0f;
                var pr = new List<Vector3>(); float o = 0f, top = p.y;
                void Row(float d, float off) { float y = Mathf.Max(bottomY, top - d); pr.Add(new Vector3(p.x, y, p.z) + nn * (off + ln * (top - y))); }
                Row(0f, 0f); o = Mathf.Max(0.25f, 0.6f + jc); Row(1.2f, o);
                float prev = 1.2f;
                for (int k = 0; k < 3; k++)
                {
                    float d = Mathf.Max(prev + 6f, dB[k]);
                    float o0 = o;
                    Row(prev + (d - prev) * 0.3f, o0 + oM[k] * 0.15f + (prev > 2f ? jA[k] : 0f));
                    Row(prev + (d - prev) * 0.62f, o0 + oM[k] * 0.3f + jB[k]);
                    float drop = 0.3f + oB[k] * (0.55f + 0.5f * VfN(s0 / 45f, k * 5.3f + 2f + seed));   // RW1a: the ledge is a sloping, broken talus shelf, not a flat tread
                    o += oM[k] * 0.5f; Row(d - 0.8f, o + jA[k] * 0.3f); Row(d, o += oM[k] * 0.5f); Row(d + drop * 0.45f, o += oB[k] * 0.7f); Row(d + drop, o += oB[k] * 0.3f);
                    prev = d + drop;
                }
                Row(prev + ((top - bottomY) - prev) * 0.3f, o + jA[3]); Row((prev + (top - bottomY)) / 2f, o += oM[3] * 0.5f); Row(top - bottomY + 1f, o + oM[3] * 0.5f);
                profs.Add((pr.ToArray(), s, nn));
            }
            s0 = s1;
        }
        for (int k = 0; k < profs.Count - 1; k++)
        {
            var a = profs[k]; var b = profs[k + 1]; int rows = a.p.Length; float va = 0f, vb = 0f;
            int sm = sub != null ? sub((a.p[0] + b.p[0]) / 2f) : 0;
            for (int r = 0; r < rows - 1; r++)
            {
                float la = Vector3.Distance(a.p[r], a.p[r + 1]), lb = Vector3.Distance(b.p[r], b.p[r + 1]);
                int q = v.Count;
                v.Add(a.p[r]); v.Add(b.p[r]); v.Add(b.p[r + 1]); v.Add(a.p[r + 1]);
                { Vector3 wa = new Vector3(a.nn.x, 0, a.nn.z).normalized, wb = new Vector3(b.nn.x, 0, b.nn.z).normalized; vfCliffWN.Add(wa); vfCliffWN.Add(wb); vfCliffWN.Add(wb); vfCliffWN.Add(wa); }
                uv.Add(new Vector2(a.s, -va)); uv.Add(new Vector2(b.s, -vb)); uv.Add(new Vector2(b.s, -(vb + lb))); uv.Add(new Vector2(a.s, -(va + la)));
                Vector3 fn = Vector3.Cross(b.p[r] - a.p[r], a.p[r + 1] - a.p[r]) + Vector3.Cross(a.p[r + 1] - b.p[r + 1], b.p[r] - b.p[r + 1]);
                Vector3 outw = a.nn + b.nn + Vector3.up * 0.35f;
                if (Vector3.Dot(fn, outw) >= 0f) { tris[sm].Add(q); tris[sm].Add(q + 1); tris[sm].Add(q + 2); tris[sm].Add(q); tris[sm].Add(q + 2); tris[sm].Add(q + 3); }
                else { tris[sm].Add(q); tris[sm].Add(q + 2); tris[sm].Add(q + 1); tris[sm].Add(q); tris[sm].Add(q + 3); tris[sm].Add(q + 2); }
                va += la; vb += lb;
            }
        }
        return nrm;
    }

    // B04a (VICFALLS_SPEC §3.3, §3.5 gorge fill): the curtain in real section order. Layers back to front: the wet wall
    // (VicFalls), body sheet, ropes, the green-gold lip roll-over, veil particles; foam streaks on the river before the lip;
    // the foot is never drawn (sheets fade into stacked fog sheets). The 400 m plume, spray wall and rainbow are B04b.
    static void VfFalls(Transform parent, Material foam)
    {
        var root = new GameObject("Mosi-oa-Tunya (the falls)").transform; root.SetParent(parent);
        const float zA = -412f, zB = 492f; int nz = Mathf.RoundToInt((zB - zA) / 2.5f) + 1;
        float Z(int i) => Mathf.Lerp(zA, zB, i / (float)(nz - 1));
        var texBody = VfTex("waterfall_streak_body_512x1024.png", true); var texRopes = VfTex("waterfall_streak_ropes_512x1024.png", true);
        var texFoam = VfTex("river_foam_streak_512.png", false); var texFog = VfTex("fog_sheet_noise_512.png", false);
        if (!texBody || !texRopes || !texFoam || !texFog) throw new System.Exception("F10 textures missing (HDStaging/campaign/vicfalls_f10)");
        Color lit = new Color(1.12f, 1.13f, 1.13f, 1f), mistLit = Palette.Hex("#FBFAF6"), mistShade = Palette.Hex("#C2CDD6");
        var mBody = VfFallsMat("VfFallsBody", texBody, lit, Color.white, 2.0f, 0.40f, 0.65f, false, 1f, 0f, 3001);
        var mRopes = VfFallsMat("VfFallsRopes", texRopes, new Color(1.2f, 1.21f, 1.21f, 1f), Color.white, 1.6f, 0.42f, 0.65f, false, 1f, 0f, 3002);
        var mLip = VfFallsMat("VfFallsLip", texBody, lit, Color.white, 2.0f, 0.40f, 0.65f, false, 1f, 0f, 3003);
        var mFoam = VfFallsMat("VfRiverFoam", texFoam, new Color(1.05f, 1.06f, 1.05f, 1f), new Color(0.80f, 0.85f, 0.82f, 1f), 1f, 0.06f, 1f, true, 0.9f, 0f, 3000, 0f, 0.05f, 0.6f);
        var mFog = VfFallsMat("VfGorgeFog", texFog, mistLit, mistShade, 1f, 0.006f, 1f, true, 0.62f, 14f, 3005, 0.004f, 0.12f, 0.85f);
        var mFogFloor = VfFallsMat("VfGorgeFogFloor", texFog, mistLit, mistShade, 1f, 0f, 1f, true, 0.97f, 20f, 3004);
        // B04b: break the even white (ribbons of darker, thinner water from the ropes sheet) and shade the curtain by the sun (vertex colour)
        void Fix(Material fm) { EditorUtility.SetDirty(fm); AssetDatabase.SaveAssetIfDirty(fm); }
        foreach (var cm in new[] { mBody, mRopes }) { cm.SetTexture("_StreakTex", texRopes); cm.SetFloat("_VCol", 1f); cm.SetColor("_StreakCol", new Color(0.50f, 0.61f, 0.66f, 1f)); }
        mBody.SetFloat("_Streak", 0.85f); mRopes.SetFloat("_Streak", 0.35f); Fix(mBody); Fix(mRopes);
        Color Shade(float z, float d)
        {
            float sl = (VfLipX(z + 2f) - VfLipX(z - 2f)) / 4f;   // the sun shines along the gorge (toward -z): faces turned toward +z are lit, the others are in shade
            float l = Mathf.Clamp01(0.62f + 2.4f * sl + 0.8f * (VfN(z / 23f, 6.6f) - 0.5f));
            return Color.Lerp(new Color(0.64f, 0.74f, 0.80f), Color.white, l) * Mathf.Lerp(1f, 0.82f, VfS(8f, 60f, d));
        }
        float[] dRows = { 0f, 2f, 5f, 10f, 18f, 28f, 40f, 52f, 64f, 76f, 88f, 98f };
        float Fade(float y, float z) { float mt = VfMistTop(z); return VfS(mt - 25f, mt + 2f, y); }
        Vector3 CurtP(int i, int j, float o0, float o1) { float z = Z(i), d = dRows[j]; return new Vector3(VfLipX(z) - o0 - o1 * d - VfChute(z) * d, VfLipY - d, z); }
        VfSheet("Curtain Body", root, nz, dRows.Length, (i, j) => CurtP(i, j, 1.6f, 0.05f), (i, j) => new Vector2(Z(i) / 40f, dRows[j] / 105f), (i, j) => Vector2.right,
            (i, j) =>
            {
                // June water: separate streams with basalt between them near the lip, closing into one white wall lower down
                float z = Z(i), w = VfWaterAt(z), d = dRows[j];
                float a = w * (0.45f + 0.8f * VfN(z / 6f, 1.1f)) * (0.22f + 0.78f * VfS(0.30f, 0.44f, VfN(z / 3.1f, 8.8f)));
                a = Mathf.Lerp(a, VfWaterBase(z) * 1.05f, VfS(14f, 70f, d) * 0.7f);
                var c = Shade(z, d); c.a = Mathf.Clamp01(a * 1.2f) * Fade(VfLipY - d, z);
                return c;
            }, mBody);
        VfSheet("Curtain Ropes", root, nz, dRows.Length, (i, j) => CurtP(i, j, 3.0f, 0.07f), (i, j) => new Vector2(Z(i) / 55f + 0.37f, dRows[j] / 105f), (i, j) => Vector2.right,
            (i, j) => { var c = Color.Lerp(Shade(Z(i), dRows[j]), Color.white, 0.35f); c.a = Mathf.Clamp01(Mathf.Pow(Mathf.Lerp(VfWaterAt(Z(i)), VfWaterBase(Z(i)), VfS(20f, 70f, dRows[j])), 1.4f) * (0.7f + 0.6f * VfN(Z(i) / 11f, 4.4f))) * Fade(VfLipY - dRows[j], Z(i)) * VfS(0f, 6f, dRows[j]); return c; }, mRopes);
        // lip roll-over: the river bends over the edge on a 3 m radius, bottle green -> olive-gold -> white (spec §3.3 layer 2)
        Color cGreen = Palette.Hex("#4E6A55"), cGold = Palette.Hex("#8A8048"), cPale = Palette.Hex("#D2D4B4");
        float[] la = { 0f, 25f, 50f, 72f, 90f };
        Vector3 LipP(int i, int j)
        {
            float z = Z(i), lx = VfLipX(z);
            if (j < 5) { float a = la[j] * Mathf.Deg2Rad; return new Vector3(lx - 1.9f + 3f * (1f - Mathf.Sin(a)), VfRiverY + 0.03f - 3f * (1f - Mathf.Cos(a)), z); }
            float d = j == 5 ? 8f : 17f;
            return new Vector3(lx - 1.9f - 0.05f * d - VfChute(z) * d, VfLipY - d, z);
        }
        Color[] lc = { cGreen, Color.Lerp(cGreen, cGold, 0.6f), cGold, cGold, Color.Lerp(cGold, cPale, 0.4f), cPale, Color.white };
        float[] lmix = { 0f, 0.03f, 0.1f, 0.2f, 0.35f, 0.7f, 1f }, lal = { 1f, 1f, 1f, 1f, 1f, 0.9f, 0f };
        VfSheet("Lip Roll-over", root, nz, 7, LipP, (i, j) => new Vector2(Z(i) / 40f, Mathf.Max(0f, VfLipY - LipP(i, j).y) / 105f), (i, j) => new Vector2(lmix[j], 0f),
            (i, j) => { var c = lc[j]; c.a = lal[j] * Mathf.Clamp01(VfWaterAt(Z(i)) * 1.7f); return c; }, mLip);
        // white-water streaks start about 40 m before the lip and thicken to it
        float[] fx = { 0f, 6f, 14f, 26f, 42f };
        VfSheet("Lip Foam Streaks", root, nz, fx.Length, (i, j) => new Vector3(VfLipX(Z(i)) + 1.1f + fx[j], VfRiverY + 0.04f, Z(i)), (i, j) => new Vector2(Z(i) / 22f, (42f - fx[j]) / 34f), (i, j) => Vector2.right,
            (i, j) => new Color(1, 1, 1, Mathf.Clamp01(VfWaterAt(Z(i)) * 1.5f) * (1f - fx[j] / 42f)), mFoam);
        // gorge fill: 4 stacked fog sheets + an almost opaque floor, from rim to lip, thinning into the gap (soft depth fade at the walls)
        float FZ(int i) => Mathf.Lerp(VfGorgeZ0 - 4f, VfGorgeZ1 + 4f, i / 96f);
        for (int k = 0; k < 5; k++)
        {
            int kk = k; bool floor = k == 4;
            Vector3 FogP(int i, int j)
            {
                float z = FZ(i), t = j / 6f, x0 = VfRimX(z) - 3f - 50f * VfWin(z, -VfOutletZ, VfOutletZ, 14f), x1 = VfLipX(z) + 3f;
                return new Vector3(Mathf.Lerp(x0, x1, t), VfMistTop(z) - kk * 10f - (floor ? 6f : 0f) + 3f * Mathf.Sin(z / 60f + kk * 1.7f + t * 2f), z);
            }
            VfSheet($"Gorge Fog {k}", root, 97, 7, FogP, (i, j) => { var p = FogP(i, j); float sc = (1f + 0.3f * kk) / 150f; return new Vector2(p.x * sc + 0.31f * kk, p.z * sc + 0.17f * kk); },
                (i, j) => new Vector2(floor ? 0f : 1f, 0f),
                (i, j) =>
                {
                    float z = FZ(i), t = j / 6f;
                    Color c = floor ? mistShade * 0.96f : kk == 0 ? Color.white : Color.Lerp(mistShade, Color.white, 0.55f);
                    c.a = (0.55f + 0.45f * VfS(0f, 0.3f, t)) * Mathf.Lerp(1f, VfS(0.12f, 0.6f, t), VfWin(z, -VfOutletZ, VfOutletZ, 14f));
                    return c;
                }, floor ? mFogFloor : mFog);
        }

        var soft = Tex("VfMistTex", 32, 32, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 16f;
            float a = Mathf.Clamp01(1f - d); a = a * a * (0.85f + 0.15f * Mathf.PerlinNoise(x * 0.3f, y * 0.3f));
            return new Color(1, 1, 1, a);
        });
        var mistMat = VfFx("VfMist", Palette.WithAlpha(mistLit, 1f), soft); mistMat.renderQueue = 3010; EditorUtility.SetDirty(mistMat); AssetDatabase.SaveAssetIfDirty(mistMat);
        ParticleSystem Mist(string name, Vector3 pos, Vector3 box, float rate, Vector2 life, Vector2 size, Vector2 vy, float vx, float alpha, int max, float maxScreen)
        {
            var go = new GameObject(name); go.transform.SetParent(root); go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.prewarm = true; main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = Palette.WithAlpha(mistLit, alpha);
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = max; main.playOnAwake = true;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(vx * 0.5f, vx * 1.5f); vel.y = new ParticleSystem.MinMaxCurve(vy.x, vy.y); vel.z = new ParticleSystem.MinMaxCurve(-1f, 1f);
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = go.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = mistMat; pr.maxParticleSize = maxScreen;
            pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
            return ps;
        }
        float zc = (VfGorgeZ0 + VfGorgeZ1) / 2f, zl = VfGorgeZ1 - VfGorgeZ0;
        // ---------- B04b (spec §3.5): the spray wall, the smoke (plume) and the drift; <= 300 particles alive in total ----------
        var texPuff = VfTex("mist_puff_sheet_2x2_512.png", true);
        var puffMat = VfFx("VfMistPuff", Color.white, texPuff); puffMat.renderQueue = 3011; Fix(puffMat);
        Color mistBase = Palette.Hex("#AEBBC6"), mistSun = Palette.Hex("#F6F3EC");
        void Puff(ParticleSystem ps, float alpha)
        {
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = puffMat;
            var ts = ps.textureSheetAnimation; ts.enabled = true; ts.numTilesX = 2; ts.numTilesY = 2; ts.animation = ParticleSystemAnimationType.WholeSheet;
            ts.frameOverTime = new ParticleSystem.MinMaxCurve(0f); ts.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f); ts.cycleCount = 1;
            var main = ps.main; main.startColor = new ParticleSystem.MinMaxGradient(Palette.WithAlpha(Color.Lerp(mistBase, mistSun, 0.45f), alpha), Palette.WithAlpha(mistSun, alpha));
        }
        // gorge fill billows churning up through the fog sheets; the veil falling off the lip (kept from T18)
        Mist("Gorge Fill", new Vector3(676f, -64f, zc), new Vector3(70f, 12f, zl - 70f), 6.5f, new Vector2(9f, 12f), new Vector2(38f, 64f), new Vector2(2f, 4f), -1.0f, 0.4f, 70, 1.0f);
        Mist("Cascade Spray", new Vector3(VfTrenchX1 - 5f, VfLipY - 14f, zc), new Vector3(5f, 10f, zl - 70f), 14f, new Vector2(3.5f, 5f), new Vector2(7f, 13f), new Vector2(-26f, -20f), -1.5f, 0.3f, 60, 0.8f);
        Puff(Mist("Spray Wall", new Vector3(704f, -6f, zc + 20f), new Vector3(26f, 10f, zl - 150f), 4.6f, new Vector2(12f, 18f), new Vector2(50f, 90f), new Vector2(6f, 9f), -2.5f, 0.55f, 70, 2f), 0.55f);
        Puff(Mist("Plume", new Vector3(700f, 70f, 50f), new Vector3(50f, 40f, 760f), 1.2f, new Vector2(40f, 60f), new Vector2(80f, 160f), new Vector2(5f, 7.5f), -1.6f, 0.6f, 60, 3f), 0.6f);
        Puff(Mist("Rim Drift", new Vector3(600f, 3.2f, 150f), new Vector3(40f, 4.5f, 640f), 3.3f, new Vector2(10f, 14f), new Vector2(14f, 26f), new Vector2(0.2f, 1.2f), -2.5f, 0.2f, 40, 0.7f), 0.2f);

        // The plume and spray wall as soft noise cards (the silhouette must survive when particles are culled or sparse):
        // two spray banks in the chasm (the foot of the falls and the far wall dissolve; spray stands up over the lip),
        // two long plume cards along the falls and five cross cards so the smoke has depth when you look along the gorge.
        float Hump(float z) => Mathf.Max(Mathf.Exp(-Mathf.Pow((z - 240f) / 170f, 2f)), 0.92f * Mathf.Exp(-Mathf.Pow((z + 140f) / 150f, 2f)));   // over Main Falls and Rainbow Falls
        float Ends(float z) => VfS(VfGorgeZ0 - 40f, VfGorgeZ0 + 70f, z) * (1f - VfS(VfGorgeZ1 - 80f, VfGorgeZ1 + 30f, z));
        var mSpray = VfFallsMat("VfSprayWall", texFog, new Color(1.04f, 1.04f, 1.03f, 1f), new Color(0.84f, 0.88f, 0.92f, 1f), 1f, 0.035f, 1f, true, 1f, 16f, 3006, 0.004f, 0.08f, 0.9f);
        var mPlumeBack = VfFallsMat("VfPlumeBack", texFog, new Color(1.05f, 1.04f, 1.01f, 1f), new Color(0.80f, 0.85f, 0.90f, 1f), 1f, 0.02f, 1f, true, 1f, 40f, 2996, 0.003f, 0.12f, 0.85f);
        var mPlumeFront = VfFallsMat("VfPlumeFront", texFog, new Color(1.05f, 1.04f, 1.01f, 1f), new Color(0.80f, 0.85f, 0.90f, 1f), 1f, 0.02f, 1f, true, 1f, 40f, 3007, 0.003f, 0.12f, 0.85f);
        foreach (var pm in new[] { mSpray, mPlumeBack, mPlumeFront }) { pm.SetFloat("_FogMul", pm == mSpray ? 0.6f : 0.25f); pm.SetFloat("_EdgeFade", pm == mSpray ? 0.12f : 0.45f); Fix(pm); }
        const int ns = 96; float ZS(int i) => Mathf.Lerp(VfGorgeZ0 - 12f, VfGorgeZ1 + 12f, i / (ns - 1f));
        void SprayBank(string name, float back, float[] ys, float[] al, float hs, float uvS, float uvO, float mix)
        {
            Vector3 SP(int i, int j)
            {
                float z = ZS(i), y = ys[j] > 0f ? ys[j] * hs * (0.55f + 0.6f * Hump(z)) : ys[j];
                return new Vector3(VfLipX(z) - back - 0.22f * Mathf.Max(0f, y + 20f) + 4f * Mathf.Sin(z / 31f + j * 0.9f), y, z + 0.1f * Mathf.Max(0f, y));
            }
            VfSheet(name, root, ns, ys.Length, SP, (i, j) => { var q = SP(i, j); return new Vector2(q.z / uvS + uvO, q.y / uvS); }, (i, j) => new Vector2(mix, 0f),
                (i, j) =>
                {
                    var q = SP(i, j); var c = Color.Lerp(mistBase, mistSun, VfS(-45f, 25f, q.y));
                    c.a = al[j] * Ends(q.z) * (0.62f + 0.38f * Hump(q.z)) * (0.75f + 0.5f * VfN(q.z / 40f, j * 0.7f + back));
                    return c;
                }, mSpray);
        }
        SprayBank("Spray Wall Near", 14f, new[] { -62f, -42f, -24f, -10f, 0f, 9f, 20f, 34f, 52f, 76f, 108f }, new[] { 1f, 1f, 0.9f, 0.66f, 0.5f, 0.44f, 0.38f, 0.3f, 0.2f, 0.09f, 0f }, 1f, 170f, 0f, 0.8f);
        SprayBank("Spray Wall Mid", 50f, new[] { -80f, -56f, -38f, -24f, -13f, -5f, 5f, 16f, 30f, 46f }, new[] { 1f, 1f, 0.95f, 0.75f, 0.52f, 0.36f, 0.22f, 0.12f, 0.05f, 0f }, 1f, 115f, 0.37f, 0.7f);
        const int np = 58; float ZP(int i) => Mathf.Lerp(-540f, 630f, i / (np - 1f));
        float HTop(float z) => (90f + 320f * Hump(z)) * (0.35f + 0.65f * Ends(z));   // two humps to 380-410 m, merged at the base along the whole lip
        float[] tp = { 0f, 0.06f, 0.14f, 0.26f, 0.4f, 0.55f, 0.7f, 0.85f, 1f }, ap = { 0.3f, 0.6f, 0.85f, 0.9f, 0.85f, 0.72f, 0.52f, 0.26f, 0f };
        void PlumeCard(string name, float x0, float lean, float hk, float yFrom, float uvO, float aMul, Material mat)
        {
            Vector3 PP(int i, int j) { float z = ZP(i), y = Mathf.Lerp(yFrom, HTop(z) * hk, tp[j]); return new Vector3(VfLipX(Mathf.Clamp(z, VfGorgeZ0, VfGorgeZ1)) + x0 - lean * Mathf.Max(0f, y) + 9f * Mathf.Sin(z / 53f + j), y, z + 0.12f * Mathf.Max(0f, y)); }
            VfSheet(name, root, np, tp.Length, PP, (i, j) => { var q = PP(i, j); return new Vector2(q.z / 270f + uvO, q.y / 270f); }, (i, j) => new Vector2(j >= 6 ? 1f : 0.62f, 0f),
                (i, j) =>
                {
                    var q = PP(i, j); float z = ZP(i);
                    float side = Mathf.Clamp01(0.5f - (Hump(z + 20f) - Hump(z - 20f)) * 4f);   // the flank that faces the sun (+z) is lit
                    var c = Color.Lerp(mistBase, mistSun, Mathf.Clamp01(0.25f + 0.45f * VfS(15f, 230f, q.y) + 0.4f * side));
                    c.a = ap[j] * aMul * VfS(yFrom, yFrom + 60f, q.y + 0.01f) * VfS(-540f, -440f, z) * (1f - VfS(540f, 630f, z)) * (0.8f + 0.4f * VfN(z / 70f, j * 1.3f + uvO));
                    return c;
                }, mat);
        }
        PlumeCard("Plume Card Chasm", -30f, 0.15f, 1f, 6f, 0f, 1f, mPlumeFront);        // stands in the chasm, leans toward the rainforest rim
        PlumeCard("Plume Card River", 34f, 0.1f, 0.9f, 22f, 0.43f, 0.85f, mPlumeBack);   // behind the lip: starts above the palm-island horizon
        float[] crossZ = { 300f, 185f, 30f, -95f, -190f };
        for (int k = 0; k < crossZ.Length; k++)
        {
            float cz = crossZ[k], hc = HTop(cz) * 0.96f; int kk = k;
            Vector3 CP(int i, int j) { float y = Mathf.Lerp(8f, hc, j / 8f), u = i / 4f - 1f; return new Vector3(712f - 0.15f * y + u * (70f + 0.13f * y), y, cz + 6f * Mathf.Sin(y / 60f + kk)); }
            VfSheet($"Plume Cross {k}", root, 9, 9, CP, (i, j) => { var q = CP(i, j); return new Vector2(q.x / 200f + 0.29f * kk, q.y / 200f); }, (i, j) => new Vector2(0.7f, 0f),
                (i, j) =>
                {
                    float y = Mathf.Lerp(8f, hc, j / 8f), u = i / 4f - 1f;
                    var c = Color.Lerp(mistBase, mistSun, 0.45f + 0.55f * VfS(10f, 200f, y));
                    c.a = 0.62f * Mathf.Pow(Mathf.Max(0f, 1f - u * u), 1.5f) * VfS(14f, 85f, y) * (1f - VfS(0.68f * hc, hc, y));
                    return c;
                }, mPlumeFront);
        }
        // Leg B ends under mist (the gorge does not show a dead end)
        for (int k = 0; k < 3; k++)
        {
            int kk = k;
            VfSheet($"Leg B Mist {k}", root, 4, 8, (i, j) => new Vector3(Mathf.Lerp(366f, 452f, i / 3f), -22f - 16f * kk + 2f * Mathf.Sin(i + j), -175f - j * 16f),
                (i, j) => new Vector2(i * 0.2f + 0.3f * kk, j * 0.12f + 0.2f * kk), (i, j) => new Vector2(kk == 2 ? 0f : 1f, 0f),
                (i, j) => { var c = Color.Lerp(mistShade, Color.white, kk == 0 ? 0.8f : 0.4f); c.a = VfS(0f, 4f, j) * (kk == 2 ? 1f : 0.85f); return c; }, kk == 2 ? mFogFloor : mFog);
        }

        // ---------- B04b (spec §3.6, A030): one physically placed rainbow, 42 degrees round the anti-solar point, only where the view passes through spray ----------
        {
            var sh = Shader.Find("Sunscar/Rainbow");
            if (!sh) { AssetDatabase.ImportAsset("Assets/SunscarRun/Shaders/Rainbow.shader", ImportAssetOptions.ForceSynchronousImport); sh = Shader.Find("Sunscar/Rainbow"); }
            var ramp = VfTex("rainbow_spectral_ramp_256x8.png", true);
            if (!sh || !ramp) throw new System.Exception("rainbow shader or F10 ramp missing");
            var rmat = new Material(sh) { name = "VfRainbow" }; rmat.SetTexture("_MainTex", ramp); rmat.SetFloat("_Peak", 0.3f);
            rmat.SetVector("_BoxMin", new Vector4(610f, -110f, -430f, 0f)); rmat.SetVector("_BoxMax", new Vector4(760f, 150f, 520f, 0f)); rmat.SetFloat("_PathFull", 330f); rmat.SetFloat("_Near", 60f);
            rmat.renderQueue = 3009; Save(rmat, "VfRainbow");
            var rv = new List<Vector3>(); var ruv = new List<Vector2>(); var rc = new List<Color>(); var rt = new List<int>();
            void Ring(float d0, float d1, bool flip, float strength)
            {
                int q0 = rv.Count; const int seg = 120;
                for (int k = 0; k <= seg; k++)
                {
                    float ph = k / (float)seg * Mathf.PI * 2f;
                    for (int e = 0; e < 2; e++)
                    {
                        float r = (e == 0 ? d0 : d1) * Mathf.Deg2Rad;
                        rv.Add(new Vector3(Mathf.Sin(r) * Mathf.Cos(ph), Mathf.Sin(r) * Mathf.Sin(ph), Mathf.Cos(r)) * 30f);
                        ruv.Add(new Vector2(flip ? 1f - e : e, k / (float)seg)); rc.Add(new Color(1, 1, 1, strength));
                    }
                    if (k < seg) { int q = q0 + k * 2; rt.AddRange(new[] { q, q + 1, q + 2, q + 1, q + 3, q + 2 }); }
                }
            }
            Ring(39.4f, 43.0f, false, 1f);       // primary: violet inside, red outside
            Ring(49.8f, 54.2f, true, 0.22f);      // secondary: reversed, faint
            var rm = new Mesh { name = "VfRainbowRing" }; rm.SetVertices(rv); rm.SetUVs(0, ruv); rm.SetColors(rc); rm.SetTriangles(rt, 0);
            rm.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            var rgo = new GameObject("Vf Rainbow Bow"); rgo.transform.SetParent(root);
            rgo.AddComponent<MeshFilter>().sharedMesh = SaveMesh(rm, "VfRainbowRing");
            var rr = rgo.AddComponent<MeshRenderer>(); rr.sharedMaterial = rmat; rr.shadowCastingMode = ShadowCastingMode.Off; rr.receiveShadows = false;
            rgo.AddComponent<VfRainbow>().sunForward = Quaternion.Euler(20f, 180f, 0f) * Vector3.forward;
        }
        int water = 0; for (int i = 0; i < nz; i++) if (VfWaterAt(Z(i)) > 0.2f) water++;
        log.AppendLine($"falls: curtain z {zA:F0}..{zB:F0} ({zB - zA:F0} m, {100f * water / nz:F0} % water) in {VfWaterSpans.Length} water spans with {VfButtresses.Length} buttresses, lip y {VfLipY}, layers body + ropes + lip roll-over + veil; lip foam streaks; gorge fill 4 fog sheets + floor at {VfMistTop(200f):F0}/{VfMistTop(470f):F0} m; particles max 300 (gorge fill 70, veil 60, spray wall 70, plume 60, drift 40); B04b: 2 spray banks, 2 plume cards + 5 cross cards (humps to {HTop(240f):F0} / {HTop(-140f):F0} m), 42 deg rainbow ring (camera-centred, spray-masked), ribbons + sun shading on the curtain; no foam boxes");
    }

    static void VfDress(List<Vector3> center, List<Vector3> tan, List<float> arc, float L,
                        System.Func<int, int, float> wallFace, System.Func<int, int, float> thick, System.Func<int, string> sectorName, Material steel, Material stone)
    {
        int n = center.Count;
        mbGroups = new List<MbGroup>(); mbCounts = new Dictionary<string, Dictionary<string, int>>(); mbM = Matrix4x4.identity;
        var tmpCube = GameObject.CreatePrimitive(PrimitiveType.Cube); mbCube = tmpCube.GetComponent<MeshFilter>().sharedMesh; Object.DestroyImmediate(tmpCube);
        mbCyl = SaveMesh(MbLowCyl(8, false), "VfdCyl"); mbCone = SaveMesh(MbLowCyl(8, true), "VfdCone"); mbSph = SaveMesh(MbLowSphere(8, 6), "VfdSphere"); mbSphS = SaveMesh(MbLowSphere(5, 3), "VfdSphereS");
        var rng = new System.Random(1855);   // Livingstone's first sight of the falls
        float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var right = tan.Select(t => Vector3.Cross(Vector3.up, t).normalized).ToArray();
        var grid = new Dictionary<(int, int), List<int>>();
        (int, int) Cell(Vector3 p) => (Mathf.FloorToInt(p.x / 25f), Mathf.FloorToInt(p.z / 25f));
        for (int i = 0; i < n; i++) { var c = Cell(center[i]); if (!grid.TryGetValue(c, out var l)) grid[c] = l = new List<int>(); l.Add(i); }
        float Clear(Vector3 p)
        {
            var c = Cell(p); float best = 999f;
            for (int dx = -2; dx <= 2; dx++) for (int dz = -2; dz <= 2; dz++)
            {
                if (!grid.TryGetValue((c.Item1 + dx, c.Item2 + dz), out var l)) continue;
                foreach (int i in l)
                {
                    Vector3 d = p - center[i]; d.y = 0;
                    int side = Vector3.Dot(d, right[i]) >= 0 ? 1 : -1;
                    float m = d.magnitude - (wallFace(i, side) + thick(i, side));
                    if (m < best) best = m;
                }
            }
            return best;
        }
        int Idx(float s) { int best = 0; float bd = float.MaxValue; for (int i = 0; i < n; i++) { float d = Mathf.Abs(arc[i] - s); d = Mathf.Min(d, L - d); if (d < bd) { bd = d; best = i; } } return best; }
        bool Fits(Vector3 p, float rad) { for (int k = 0; k < 9; k++) { Vector3 q = k == 8 ? p : p + Quaternion.Euler(0, k * 45f, 0) * Vector3.forward * rad; if (Clear(q) < 1.6f || VfInGorge(q, 3f)) return false; } return true; }
        var mBark = MbdMat("VfdBark", Palette.Bark, null, 0.05f);
        var mBaobab = MbdMat("VfdBaobab", Palette.VicFalls.BaobabBark, null, 0.05f);
        var mRain = MbdMat("VfdRainforest", Palette.VicFalls.Rainforest, null, 0.12f);
        var mDeep = MbdMat("VfdRainforestDeep", Palette.VicFalls.RainforestDeep, null, 0.12f);
        var mPalm = MbdMat("VfdPalm", Palette.VicFalls.Palm, null, 0.15f);
        var mMop = MbdMat("VfdMopane", Palette.VicFalls.Mopane, null, 0.05f);
        var mMopD = MbdMat("VfdMopaneDry", Palette.VicFalls.MopaneDry, null, 0.05f);
        var mLily = MbdMat("VfdFlameLily", Palette.VicFalls.FlameLily, null, 0.2f);
        var mLilyY = MbdMat("VfdFlameLilyYellow", Palette.Accent, null, 0.2f);
        var mBasalt = MbdMat("VfdBasaltRock", Palette.VicFalls.Basalt, null, 0.1f);
        var mWhite = MbdMat("VfdHotelWhite", Palette.VicFalls.HotelWhite, null, 0.3f);
        var mPost = MbdMat("VfdBoomPost", Palette.Hex("#3C3F3A"), null, 0.3f);
        var mRoof = MbdMat("VfdRoof", Palette.VicFalls.Rainforest, null, 0.3f);
        var root = new GameObject("Dressing").transform;

        void Palm(float h)
        {
            var lean = Quaternion.Euler(Rnd(-6, 6), 0, Rnd(-6, 6));
            P(mBark, mbCyl, lean * new Vector3(0, h / 2f, 0), new Vector3(0.5f, h, 0.5f), lean);
            Vector3 top = lean * new Vector3(0, h, 0);
            for (int k = 0; k < 7; k++)
            {
                var yaw = Quaternion.Euler(0, k * 51f + Rnd(-10, 10), 0);
                P(mPalm, mbCube, top + yaw * new Vector3(0, -0.5f, 2.2f), new Vector3(0.9f, 0.08f, 4.6f), yaw * Quaternion.Euler(22f, 0, 0));
            }
        }
        void Broadleaf(bool deep, float h)   // waterberry / fig
        {
            P(mBark, mbCyl, new Vector3(0, h * 0.3f, 0), new Vector3(0.9f, h * 0.6f, 0.9f));
            var m = deep ? mDeep : mRain;
            P(m, mbSph, new Vector3(0, h * 0.75f, 0), new Vector3(h * 0.75f, h * 0.5f, h * 0.75f));
            P(deep ? mRain : mDeep, mbSph, new Vector3(Rnd(-1.5f, 1.5f), h * 0.92f, Rnd(-1.5f, 1.5f)), new Vector3(h * 0.5f, h * 0.35f, h * 0.5f));
        }
        void Ebony(float h)
        {
            P(mBark, mbCyl, new Vector3(0, h * 0.35f, 0), new Vector3(0.6f, h * 0.7f, 0.6f));
            P(mDeep, mbSph, new Vector3(0, h * 0.78f, 0), new Vector3(h * 0.38f, h * 0.55f, h * 0.38f));
        }
        void Mopane(float h)
        {
            if (h < 3f) { P(rng.NextDouble() < 0.5 ? mMop : mMopD, mbSph, new Vector3(0, h * 0.55f, 0), new Vector3(h * 1.1f, h, h * 1.1f)); return; }
            P(mBark, mbCyl, new Vector3(0, h * 0.3f, 0), new Vector3(0.4f, h * 0.6f, 0.4f));
            P(mMop, mbSph, new Vector3(0, h * 0.72f, 0), new Vector3(h * 0.55f, h * 0.4f, h * 0.55f));
            P(rng.NextDouble() < 0.4 ? mMopD : mMop, mbSph, new Vector3(Rnd(-1f, 1f), h * 0.86f, Rnd(-1f, 1f)), new Vector3(h * 0.4f, h * 0.3f, h * 0.4f));
        }
        void Baobab(float h, float girth)
        {
            P(mBaobab, mbCyl, new Vector3(0, h * 0.35f, 0), new Vector3(girth, h * 0.7f, girth));
            P(mBaobab, mbCyl, new Vector3(0, h * 0.75f, 0), new Vector3(girth * 0.7f, h * 0.15f, girth * 0.7f));
            for (int k = 0; k < 7; k++)
            {
                var yaw = Quaternion.Euler(0, k * 51f + Rnd(-12, 12), 0);
                var rot = yaw * Quaternion.Euler(Rnd(35f, 60f), 0, 0);
                float bl = Rnd(h * 0.18f, h * 0.3f);
                P(mBaobab, mbCyl, new Vector3(0, h * 0.8f, 0) + rot * new Vector3(0, bl / 2f, 0), new Vector3(girth * 0.18f, bl, girth * 0.18f), rot);
                if (k % 2 == 0) P(mMop, mbSphS, new Vector3(0, h * 0.8f, 0) + rot * new Vector3(0, bl, 0), Vector3.one * girth * 0.35f);
            }
        }
        int skipped = 0;
        bool Put(string sector, string group, string kind, Vector3 p, float rad, bool shadows, System.Action recipe)
        {
            if (!Fits(p, rad)) { skipped++; return false; }
            var g = MbBegin(sector, group, shadows);
            mbM = Matrix4x4.TRS(p, Quaternion.Euler(0, Rnd(0, 360), 0), Vector3.one);
            recipe(); mbM = Matrix4x4.identity; MbCount(sector, kind); return true;
        }
        // scatter along arcs [a,b): rows at both sides between dMin..dMax beyond the wall
        void Scatter(string sector, float a, float b, float step, float dMin, float dMax, int sides, System.Action<Vector3, bool> make)
        {
            for (float s = a; s < b; s += step * Rnd(0.6f, 1.4f))
                foreach (int side in new[] { -1, 1 })
                {
                    if (sides != 0 && side != sides) continue;
                    int i = Idx(WrapL(s, L));
                    float d = Rnd(dMin, dMax);
                    Vector3 p = center[i] + right[i] * side * (wallFace(i, side) + thick(i, side) + 1.6f + d) + tan[i] * Rnd(-3f, 3f);
                    make(p, d < 25f);
                }
        }
        // Phase 3 models (plan §4): palms in the rainforest, the Big Tree baobab. Crowns may overhang above 3.2 m (canopy rule).
        var p3root = new GameObject("Phase3 Models").transform; p3root.SetParent(root);
        int p3viol = 0, p3palms = 0;
        GameObject P3(string key, Vector3 p, float sc, string sector, string kind, float below = 3.2f)
        {
            if (!UseModel(key)) return null;
            var go = SceneryAssets.Place(key, p, Rnd(0, 360), sc, p3root);
            if (!go) return null;
            p3viol += SceneryAssets.KeepOutViolations(go, Clear, below);
            MbCount(sector, kind); return go;
        }
        // ---------- B08 (A049–A054, VICFALLS_SPEC §3.9): N1b models replace every primitive tree. Rainforest = canopy_a/_b +
        // broadleaf_a (waterberry / fig / ebony stand-ins) with date palms and an understorey of broadleaf plants, ferns and fan
        // palms; dry woodland = woodland_tree / broadleaf_b / thorn acacia in groves with gaps; islands = riverine palms + canopy.
        // Leaves: URP Lit alpha clip + alpha-to-coverage (SceneryAssets.FoliageMat, as B07's pines). No colliders. ----------
        var realRoot = new GameObject("Realism Models").transform; realRoot.SetParent(root);
        var isleRoot = new GameObject("Zambezi Islands").transform; isleRoot.SetParent(root);   // SceneryV2 skip root: islands keep their build height
        int realIdx = 0, nReal = 0;
        bool haveCanopy = !UsePrimitiveScenery && RealismAssets.Any("vf_canopy"), havePalm = !UsePrimitiveScenery && RealismAssets.Any("vf_palm");
        bool haveMop = !UsePrimitiveScenery && RealismAssets.Any("vf_mopane"), haveUnder = !UsePrimitiveScenery && RealismAssets.Any("vf_understorey");
        GameObject VfReal(string role, Vector3 p, string sector, string kind, float cullMin, bool castShadow, float scaleCap = 99f, Transform parent = null, bool check = true)
        {
            var go = RealismAssets.Place(role, p, 0f, rng, realIdx++, parent ?? realRoot, scaleCap);
            if (!go) return null;
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);   // no colliders behind walls
            if (check && SceneryAssets.KeepOutViolations(go, Clear, 3.2f) > 0) { Object.DestroyImmediate(go); skipped++; return null; }
            var lg = go.GetComponent<LODGroup>();
            if (lg && cullMin > 0f) { var ls = lg.GetLODs(); if (ls[ls.Length - 1].screenRelativeTransitionHeight < cullMin) { ls[ls.Length - 1].screenRelativeTransitionHeight = cullMin; lg.SetLODs(ls); } }
            if (!castShadow) foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            MbCount(sector, kind); nReal++; return go;
        }
        void Under(Vector3 c, int cnt, float rMin, float rMax, string sector)   // rainforest floor: broadleaf plants, ferns, fan palms round a trunk
        {
            if (!haveUnder) return;
            for (int k = 0; k < cnt; k++)
            {
                Vector3 q = c + Quaternion.Euler(0, Rnd(0, 360), 0) * Vector3.forward * Rnd(rMin, rMax);
                if (!Fits(q, 0.6f)) continue;
                VfReal("vf_understorey", q, sector, "understorey (model)", 0.065f, false);
            }
        }
        // rainforest: the strip between the straight and the trench rim, the rim road, the forest and the hairpin
        System.Action<Vector3, bool> rain = (p, near) =>
        {
            if (p.x > 598f || (p.x > 555f && p.z > 462f)) return;   // B04a rim windows (spec §3.9): nothing between the road and the edge, nor outside the hairpin
            if (haveCanopy && havePalm)
            {
                if (!near && rng.NextDouble() < 0.35) return;   // perf: thinner far band (the near band reads as the closed canopy)
                float cull = near ? 0.014f : 0.022f;   // the rim strip and islands must still read from the S8 aerial (0.03+ culled them)
                if (rng.NextDouble() < 0.24)
                {   // wild date palm clump: 1–3 stems
                    if (!Fits(p, 2.4f)) { skipped++; return; }
                    int c = 1 + rng.Next(3);
                    for (int k = 0; k < c; k++)
                    {
                        Vector3 q = k == 0 ? p : p + new Vector3(Rnd(-3.2f, 3.2f), 0, Rnd(-3.2f, 3.2f));
                        if (k > 0 && !Fits(q, 1.6f)) continue;
                        VfReal("vf_palm", q, "Rainforest", "date palm (model)", cull, near && k == 0 && rng.NextDouble() < 0.4, k == 0 ? 99f : 0.95f);
                    }
                    if (near) Under(p, 1, 1.5f, 4f, "Rainforest");
                    return;
                }
                if (!Fits(p, 3.0f)) { skipped++; return; }
                if (VfReal("vf_canopy", p, "Rainforest", "waterberry / fig / ebony (model)", cull, near && rng.NextDouble() < 0.3) != null && near) Under(p, 1 + rng.Next(2), 1.8f, 5f, "Rainforest");
                return;
            }
            double r = rng.NextDouble();
            if (r < 0.3 && p3palms < 40 && Fits(p, near ? 3.2f : 4.5f) && P3(near ? "palm_date" : "palm_coconut", p, Rnd(0.85f, 1.15f), "Rainforest", near ? "date palm (model)" : "coconut palm (model)") != null) { p3palms++; return; }
            if (r < 0.3) { float h = Rnd(9f, 15f); Put("Rainforest", near ? "Palms" : "Palms Far", "palm", p, 2.5f, near, () => Palm(h)); }
            else if (r < 0.75) { float h = Rnd(9f, 16f); Put("Rainforest", near ? "Canopy" : "Canopy Far", "waterberry/fig", p, h * 0.38f, near, () => Broadleaf(rng.NextDouble() < 0.4, h)); }
            else { float h = Rnd(12f, 18f); Put("Rainforest", near ? "Canopy" : "Canopy Far", "ebony", p, h * 0.2f, near, () => Ebony(h)); }
        };
        Scatter("Rainforest", 2068f, 2580f, 5.5f, 0f, 45f, 0, rain);
        Scatter("Rainforest", 2068f, 2580f, 9f, 45f, 110f, 0, rain);
        Scatter("Rainforest", 2571f, L + 185f, 9f, 0f, 60f, 1, rain);
        // B04a rim clumps C1 / C2 (spec §3.9): a tight evergreen clump on each promontory frames the view windows
        foreach (float zc in new[] { 315f, 150f })
            for (int k = 0; k < 7; k++)
            {
                float z = zc + (k - 3) * 3.6f + Rnd(-1f, 1f), h = Rnd(9f, 13f);
                var p = new Vector3(VfRimX(z) - (k % 2 == 0 ? 6.5f : 10.5f), 0, z);
                if (haveCanopy && havePalm)
                {
                    if (!Fits(p, 2.2f)) { skipped++; continue; }
                    if (k % 3 == 1) VfReal("vf_palm", p, "Rainforest", "date palm (rim clump, model)", 0.012f, true);
                    else VfReal("vf_canopy", p, "Rainforest", "fig / ebony (rim clump, model)", 0.012f, true, 0.95f);
                    Under(p, 2, 1.2f, 3.5f, "Rainforest");
                    continue;
                }
                if (k % 3 == 0) Put("Rainforest", "Canopy", "ebony (rim clump)", p, 2.2f, true, () => Ebony(h + 2f));
                else if (k % 3 == 1) Put("Rainforest", "Palms", "palm (rim clump)", p, 2.2f, true, () => Palm(h - 1f));
                else Put("Rainforest", "Canopy", "waterberry/fig (rim clump)", p, 3.0f, true, () => Broadleaf(true, h - 2f));
            }
        // B04a: riverine trees on the islands above the falls (primitives; B08 swaps in date palm / waterberry / fan palm models)
        {
            var ig = MbBegin("Zambezi Islands", "Riverine", false, exempt: true); ig.gorgeOk = true;
            int trees = 0;
            foreach (var isl in vfIslands)
            {
                if (isl.kind == 3) continue;
                int cnt = isl.kind == 1 ? 34 : isl.kind == 2 ? 12 : Mathf.Clamp(Mathf.RoundToInt(isl.len * isl.wid / 260f), 3, 22);
                if (haveCanopy && havePalm) cnt = Mathf.Max(3, cnt * 3 / 5);   // B08 perf: models fill more than the primitive domes did
                for (int k = 0; k < cnt; k++)
                {
                    float a = Rnd(0f, Mathf.PI * 2f), rr = Mathf.Sqrt(Rnd(0f, 1f)) * 0.72f;
                    Vector3 p = isl.c + new Vector3(Mathf.Cos(a) * isl.len / 2f * rr, isl.h * 0.6f, Mathf.Sin(a) * isl.wid / 2f * rr);
                    if (p.x < VfLipX(p.z) + 7f) continue;
                    if (haveCanopy && havePalm)
                    {   // riverine palm forest: date palm clumps, waterberry, a few tall palms as exclamation marks on the skyline
                        double rr2 = rng.NextDouble();
                        if (rr2 < (isl.kind == 1 ? 0.25 : 0.45)) VfReal("vf_palm", p, "Zambezi Islands", "riverine date palm (model)", 0.012f, false, 99f, isleRoot, false);
                        else if (rr2 < 0.55 && isl.kind != 1) { var tp = VfReal("vf_palm", p, "Zambezi Islands", "tall palm (model)", 0.012f, false, 99f, isleRoot, false); if (tp) tp.transform.localScale *= 1.45f; }
                        else VfReal("vf_canopy", p, "Zambezi Islands", "waterberry / fig (model)", 0.012f, false, isl.kind == 1 ? 1.1f : 0.85f, isleRoot, false);
                        trees++; continue;
                    }
                    mbCur = ig; mbM = Matrix4x4.TRS(p, Quaternion.Euler(0, Rnd(0, 360), 0), Vector3.one);
                    double r = rng.NextDouble();
                    if (r < (isl.kind == 1 ? 0.2 : 0.42)) Palm(Rnd(7f, 11f));
                    else if (r < 0.55 && isl.kind != 1) Palm(Rnd(15f, 20f));   // tall fan palms: exclamation marks on the skyline
                    else Broadleaf(rng.NextDouble() < 0.5, isl.kind == 1 ? Rnd(11f, 17f) : Rnd(7f, 12f));
                    mbM = Matrix4x4.identity; trees++;
                }
            }
            for (int sgn = -1; sgn <= 1; sgn += 2)   // the banks at both ends of the lip
                for (float x = 742f; x < 900f; x += (haveCanopy && havePalm) ? Rnd(6f, 11f) : Rnd(3.5f, 7f))
                {
                    float zb = sgn > 0 ? 492f + 0.27f * (x - VfTrenchX1) : -412f - 0.25f * (x - VfTrenchX1);
                    if (haveCanopy && havePalm)
                    {
                        var bp = new Vector3(x, 0f, zb + sgn * Rnd(6f, 26f));
                        if (rng.NextDouble() < 0.35) VfReal("vf_palm", bp, "Zambezi Islands", "bank date palm (model)", 0.012f, false, 99f, isleRoot, false);
                        else VfReal("vf_canopy", bp, "Zambezi Islands", "bank waterberry (model)", 0.012f, false, 0.9f, isleRoot, false);
                        trees++; continue;
                    }
                    mbCur = ig; mbM = Matrix4x4.TRS(new Vector3(x, 0f, zb + sgn * Rnd(6f, 26f)), Quaternion.Euler(0, Rnd(0, 360), 0), Vector3.one);
                    if (rng.NextDouble() < 0.3) Palm(Rnd(7f, 11f)); else Broadleaf(rng.NextDouble() < 0.5, Rnd(8f, 14f));
                    mbM = Matrix4x4.identity; trees++;
                }
            MbCount("Zambezi Islands", haveCanopy && havePalm ? "riverine trees (models)" : "riverine trees (primitive)", trees);
        }
        // flame lilies on the rainforest floor (low, small)
        // B08 (A054): clusters of 3–6 on the rainforest floor; each bloom = 6 reflexed petals (flame red, yellow base) round green anthers
        var mLilyR = MbdMat("VfdFlameLilyRed", Palette.Hex("#C8281A"), null, 0.35f);
        var mLilyG = MbdMat("VfdFlameLilyStem", Palette.Hex("#4E6B2A"), null, 0.2f);
        // RW1a (A054): 40 sparse clusters of "tulips on sticks" -> 85 denser clusters nearer the track; each plant is a leaning,
        // leafy scrambling stem (6 lance leaves with tendril tips), the bloom's six red petals have yellow margins and bases, and
        // every cluster sits in 2-4 fern rosettes so it never stands on bare ground. One merged mesh per group (no new renderers).
        var mFern = MbdMat("VfdFernFrond", Palette.Hex("#3F6A26"), null, 0.15f);
        var mFernLt = MbdMat("VfdFernFrondLight", Palette.Hex("#5E8A30"), null, 0.15f);
        for (int k = 0; k < 85; k++)
        {
            float s = Rnd(2068f, 2580f); int i = Idx(s); int side = rng.NextDouble() < 0.5 ? -1 : 1;
            Vector3 c0 = center[i] + right[i] * side * (wallFace(i, side) + thick(i, side) + 3.3f + Rnd(0f, 1f) * Rnd(0f, 13f));
            int cnt = 3 + rng.Next(5);
            int ferns = 2 + rng.Next(3);
            string lilyGrp = "Flame Lilies " + Mathf.Clamp((int)((s - 2068f) / 128f), 0, 3);   // 4 groups along the arc, so the frustum culls most of them
            for (int q = 0; q < ferns; q++)
            {
                Vector3 fp = c0 + new Vector3(Rnd(-1.1f, 1.1f), 0, Rnd(-1.1f, 1.1f)); float fs = Rnd(0.45f, 0.8f); float fy = Rnd(0f, 360f);
                Put("Rainforest", lilyGrp, "fern rosette", fp, 0.5f, false, () =>
                {
                    var flatF = Quaternion.Euler(90f, 0, 0);
                    for (int fr = 0; fr < 6; fr++)
                    {   // each frond: a rising blade + a drooping pointed tip (flattened cones)
                        var r0 = Quaternion.Euler(0, fy + fr * 60f + (fr % 2) * 14f, 0);
                        P(fr % 2 == 0 ? mFern : mFernLt, mbCube, r0 * new Vector3(0, fs * 0.2f, fs * 0.26f), new Vector3(fs * 0.22f, 0.012f, fs * 0.6f), r0 * Quaternion.Euler(-36f, 0, 0));
                        P(fr % 2 == 0 ? mFern : mFernLt, mbCone, r0 * new Vector3(0, fs * 0.37f, fs * 0.5f), new Vector3(fs * 0.22f, fs * 0.55f, 0.012f), r0 * Quaternion.Euler(14f, 0, 0) * flatF);
                    }
                });
            }
            for (int q = 0; q < cnt; q++)
            {
                Vector3 p = c0 + new Vector3(Rnd(-0.9f, 0.9f), 0, Rnd(-0.9f, 0.9f));
                float h = Rnd(0.5f, 0.95f);
                Put("Rainforest", lilyGrp, "flame lily", p, 0.4f, false, () =>
                {
                    // RW1a perf: thin boxes + flattened 8-side cones (a lily is ~300 tris; the B08 one was ~580) — the group is one mesh
                    var lean = Quaternion.Euler(Rnd(-22f, 22f), 0, Rnd(-22f, 22f));
                    var flat = Quaternion.Euler(90f, 0, 0);   // cone axis (y) -> local +z
                    P(mLilyG, mbCube, lean * new Vector3(0, h / 2f, 0), new Vector3(0.02f, h, 0.02f), lean);
                    for (int lf = 0; lf < 5; lf++)
                    {   // alternate lance leaves up the stem (pointed: the tendril tip)
                        var lr = lean * Quaternion.Euler(0, lf * 137f + 30f, 0) * Quaternion.Euler(-18f - lf * 4f, 0, 0);
                        P(mLilyG, mbCone, lean * new Vector3(0, h * (0.14f + 0.15f * lf), 0), new Vector3(0.075f, 0.3f, 0.012f), lr * flat);
                    }
                    Vector3 top = lean * new Vector3(0, h, 0);
                    for (int pt = 0; pt < 6; pt++)
                    {
                        var rot = Quaternion.Euler(0, pt * 60f + Rnd(-8f, 8f), 0) * Quaternion.Euler(-58f, 0, 0);   // reflexed: petals sweep up and back
                        P(mLilyY, mbCone, top + rot * new Vector3(0, -0.004f, 0f), new Vector3(0.062f, 0.15f, 0.012f), rot * flat);   // yellow base + margin under the red blade
                        P(mLilyR, mbCone, top + rot * new Vector3(0, 0.003f, 0.035f), new Vector3(0.04f, 0.135f, 0.016f), rot * flat);
                    }
                    P(mLilyG, mbCube, top + lean * new Vector3(0.03f, -0.05f, 0.02f), new Vector3(0.012f, 0.09f, 0.012f), lean * Quaternion.Euler(25f, 0, -40f));   // style + stamens
                });
            }
        }
        // mopane woodland: the south, the esses and the west (with a few teak-like taller trees), plus shrubs on poor soil
        System.Action<Vector3, bool> mop = (p, near) =>
        {
            if (haveMop)
            {   // groves of mopane / teak with gaps (spec §3.3, §3.9): a low-frequency mask thins the scatter into clumps
                float grove = VfN(p.x / 70f + 11f, p.z / 70f - 4f) + 0.25f * VfN(p.x / 18f, p.z / 18f + 7f);
                if (grove < 0.56f) { skipped++; return; }
                bool shrub = rng.NextDouble() < 0.28;
                if (!Fits(p, shrub ? 1.2f : 2.4f)) { skipped++; return; }
                if (shrub) VfReal("vf_mopane_shrub", p, "Mopane Woodland", "mopane shrub (model)", 0.06f, false);
                else VfReal("vf_mopane", p, "Mopane Woodland", "mopane / teak (model)", near ? 0.02f : 0.04f, near && rng.NextDouble() < 0.25);
                return;
            }
            float h = rng.NextDouble() < 0.3 ? Rnd(1.5f, 2.8f) : Rnd(6f, 13f);
            Put("Mopane Woodland", near ? "Mopane" : "Mopane Far", h < 3f ? "mopane shrub" : "mopane", p, h < 3f ? h * 0.6f : h * 0.3f, near && h > 3f, () => Mopane(h));
        };
        Scatter("Mopane Woodland", 640f, 2068f, 7f, 0f, 40f, 0, mop);
        Scatter("Mopane Woodland", 640f, 2068f, 14f, 40f, 140f, 0, mop);
        // interior fill (the infield west of the outlet gorge)
        for (int k = 0; k < 160; k++)
        {
            Vector3 p = new Vector3(Rnd(0f, 380f), 0, Rnd(-300f, 250f));
            float h = Rnd(5f, 12f);
            if (haveMop) { if (VfN(p.x / 70f + 11f, p.z / 70f - 4f) < 0.45f || !Fits(p, 2.4f)) { skipped++; continue; } VfReal("vf_mopane", p, "Mopane Woodland", "mopane (infield, model)", 0.045f, false); continue; }
            Put("Mopane Woodland", "Mopane Infield", "mopane (infield)", p, h * 0.3f, false, () => Mopane(h));
        }
        // the Big Tree (baobab) inside the esses + a second one on the west side
        {
            Vector3 bt = new Vector3(244f, 0, -300f);
            for (int k = 0; k < 10 && !Fits(bt, 7f); k++) bt += new Vector3(0, 0, 4f);
            if (!Fits(bt, 7f) || P3("baobab", bt, 1.33f, "Big Tree Esses", "baobab (Big Tree, model 24 m)") == null)
                Put("Big Tree Esses", "Baobab", "baobab (Big Tree, 24 m)", bt, 7f, true, () => Baobab(24f, 7f));
            Vector3 b2 = new Vector3(-94f, 0, -230f);
            if (!Fits(b2, 6f) || P3("baobab_small", b2, 1.45f, "Kalahari West", "baobab (model 19 m)") == null)
                Put("Kalahari West", "Baobab", "baobab", b2, 6f, true, () => Baobab(19f, 5.5f));
            log.AppendLine($"Big Tree at ({bt.x:F0},{bt.z:F0}), clear {Clear(bt):F1} m");
        }
        // B04b (A031, spec §3.2): boulder models in warm basalt, sunk 20-30 %, in small clusters on the hairpin promontory, by Danger Point
        // and on the Leg A / Leg B rims. No ellipsoids. The First Gorge view windows stay clear.
        {
            string[] bk = { "boulder_03", "boulder_04", "boulder_05", "boulder_09" };
            var bMats = new Dictionary<(Material, int), Material>(); int nb = 0;
            void Basalt(GameObject g, int tone)
            {
                foreach (var r in g.GetComponentsInChildren<Renderer>())
                {
                    var ms = r.sharedMaterials;
                    for (int q = 0; q < ms.Length; q++)
                    {
                        if (!ms[q]) continue;
                        if (!bMats.TryGetValue((ms[q], tone), out var gm))
                        {   // the pack's albedo is blue-grey: warm, darker copies give chocolate-brown basalt (spec: sunlit #5E4A3A)
                            gm = new Material(ms[q]);
                            Color c = tone == 0 ? new Color(0.72f, 0.54f, 0.42f) : new Color(0.56f, 0.44f, 0.36f);
                            foreach (string pn in new[] { "baseColorFactor", "_BaseColor", "_Color" }) if (gm.HasProperty(pn)) gm.SetColor(pn, c);
                            gm.enableInstancing = true;
                            bMats[(ms[q], tone)] = Save(gm, $"VfdBasaltBoulder{bMats.Count}");
                        }
                        ms[q] = gm;
                    }
                    r.sharedMaterials = ms;
                }
            }
            var spots = new List<Vector3>();
            for (int k = 0; k < 16; k++) spots.Add(new Vector3(Rnd(VfOutletX0 + 70f, VfTrenchX0 - 14f), 0, (k % 2 == 0 ? 1 : -1) * (VfOutletZ + Rnd(5f, 11f))));   // Leg A rims
            for (int k = 0; k < 6; k++) spots.Add(new Vector3(VfOutletX0 - Rnd(6f, 12f), 0, Rnd(-250f, 70f)));                                                      // west rim of the bend and Leg B
            for (int k = 0; k < 6; k++) spots.Add(new Vector3(VfLegBX1(-180f) + Rnd(8f, 16f), 0, Rnd(-260f, -110f)));                                               // east rim of Leg B
            for (int k = 0; k < 6; k++) spots.Add(new Vector3(Rnd(606f, 622f), 0, Rnd(462f, 505f)));                                                                // hairpin promontory (Devil's Cataract viewpoint)
            for (int k = 0; k < 4; k++) spots.Add(new Vector3(Rnd(596f, 600f), 0, Rnd(88f, 100f)));                                                                 // Danger Point
            foreach (var c0 in spots)
            {
                int cnt = 1 + rng.Next(3);
                for (int q = 0; q < cnt && UseModel("boulder_04"); q++)
                {
                    float sz = q == 0 ? Rnd(2.4f, 4.6f) : Rnd(1.1f, 2.2f);
                    Vector3 p = q == 0 ? c0 : c0 + new Vector3(Rnd(-3.5f, 3.5f), 0, Rnd(-3.5f, 3.5f));
                    if (Clear(p) < sz + 1.8f || VfInGorge(p, sz * 0.6f)) { skipped++; continue; }
                    var go = P3(bk[rng.Next(4)], p - Vector3.up * sz * Rnd(0.2f, 0.3f) * 0.6f, sz, "Gorge Rim", "basalt boulder (model)");
                    if (go) { nb++; Basalt(go, rng.Next(2)); }
                }
            }
            log.AppendLine($"basalt boulders (B04b A031): {nb} rock models on the Leg A / Leg B rims, the hairpin promontory and Danger Point, 0 ellipsoids");
        }
        // hotel terrace (fictional "Zambezi Terrace Hotel", Edwardian colonnade) on the north plateau, looking at the bridge
        {
            Vector3 hp = new Vector3(470f, 0, 225f);
            var g = MbBegin("Hotel Terrace", "Hotel", true);
            if (Fits(hp, 26f))
            {   // B08 (A055): Edwardian hotel in white stucco (HD plaster_stucco detail), terracotta hipped roof, sash windows, arcaded
                // veranda with a balustrade, steps, a clipped lawn edge with a low stone kerb; a lodge of thatched rondavels beside it
                var mStucco = MbdMat("VfdHotelStucco", Palette.Hex("#E3D7BE"), null, 0.2f);   // RW1a: warmer, was blown white
                var mTerra = MbdMat("VfdHotelRoofTerracotta", Palette.Hex("#9A4A30"), null, 0.25f);
                var mTrim = MbdMat("VfdHotelTrim", Palette.Hex("#F6F2E8"), null, 0.3f);
                var mWin = MbdMat("VfdHotelWindow", Palette.Hex("#22282A"), null, 0.7f);
                var mShut = MbdMat("VfdHotelShutter", Palette.Hex("#3E5A44"), null, 0.3f);
                var mLawn = MbdMat("VfdHotelLawn", Palette.Hex("#5E7A34"), null, 0.05f);
                var mKerb = MbdMat("VfdHotelKerb", Palette.Hex("#8E8476"), null, 0.1f);
                mbM = Matrix4x4.TRS(hp, Quaternion.Euler(0, 90f, 0), Vector3.one);
                P(mStucco, mbCube, new Vector3(0, 4.6f, 0), new Vector3(50f, 9.2f, 14f));                         // two storeys
                P(mStucco, mbCube, new Vector3(0, 5.6f, -1f), new Vector3(10f, 11.2f, 16f));                       // centre pavilion
                P(mTrim, mbCube, new Vector3(0, 9.3f, 0), new Vector3(50.6f, 0.45f, 14.6f));                        // cornice
                P(mTrim, mbCube, new Vector3(0, 11.3f, -1f), new Vector3(10.6f, 0.45f, 16.6f));
                foreach (float sd in new[] { -1f, 1f })   // hipped roof: two pitched planes + hip ends
                {
                    P(mTerra, mbCube, new Vector3(0, 11.0f, sd * 3.6f), new Vector3(48f, 0.35f, 8.6f), Quaternion.Euler(sd * 30f, 0, 0));
                    P(mTerra, mbCube, new Vector3(sd * 22.4f, 11.0f, 0), new Vector3(7.4f, 0.35f, 13.6f), Quaternion.Euler(0, 0, -sd * 30f));
                    P(mTerra, mbCube, new Vector3(0, 13.1f, -1f + sd * 2.4f), new Vector3(10.4f, 0.3f, 6.2f), Quaternion.Euler(sd * 34f, 0, 0));
                }
                P(mTerra, mbCube, new Vector3(0, 13.1f, 0), new Vector3(40f, 0.3f, 0.6f));                          // ridge
                for (int k = 0; k < 11; k++)
                {
                    float wx = -21f + k * 4.2f; if (Mathf.Abs(wx) < 5f) continue;
                    foreach (float fz in new[] { -7.03f, 7.03f })
                    {
                        P(mWin, mbCube, new Vector3(wx, 6.9f, fz), new Vector3(1.3f, 2.1f, 0.08f));                 // upper sash windows
                        P(mShut, mbCube, new Vector3(wx - 1.0f, 6.9f, fz), new Vector3(0.6f, 2.1f, 0.1f)); P(mShut, mbCube, new Vector3(wx + 1.0f, 6.9f, fz), new Vector3(0.6f, 2.1f, 0.1f));
                        P(mTrim, mbCube, new Vector3(wx, 8.05f, fz), new Vector3(1.7f, 0.2f, 0.14f));
                        P(mWin, mbCube, new Vector3(wx, 2.4f, fz), new Vector3(1.4f, 2.6f, 0.08f));                 // ground floor French windows
                    }
                }
                P(mWin, mbCube, new Vector3(0, 2.0f, -9.03f), new Vector3(2.4f, 3.2f, 0.1f));                       // entrance
                // arcaded veranda along the front (local -z): 12 columns, entablature, balustrade, terracotta lean-to roof, steps
                P(mTrim, mbCube, new Vector3(0, 0.25f, -10f), new Vector3(48f, 0.5f, 6f));
                for (int k = 0; k < 12; k++) { float cx = -22f + k * 4f; P(mTrim, mbCyl, new Vector3(cx, 2.6f, -12.4f), new Vector3(0.55f, 4.2f, 0.55f)); P(mTrim, mbCube, new Vector3(cx, 0.75f, -12.4f), new Vector3(0.9f, 0.5f, 0.9f)); P(mTrim, mbCube, new Vector3(cx, 4.8f, -12.4f), new Vector3(0.8f, 0.3f, 0.8f)); }
                P(mTrim, mbCube, new Vector3(0, 5.15f, -12.4f), new Vector3(46f, 0.5f, 0.9f));
                P(mTerra, mbCube, new Vector3(0, 5.9f, -10.6f), new Vector3(47f, 0.25f, 5.2f), Quaternion.Euler(-14f, 0, 0));
                for (int k = 0; k < 11; k++) { float cx = -20f + k * 4f; if (Mathf.Abs(cx) < 2f) continue; P(mTrim, mbCube, new Vector3(cx, 1.35f, -12.4f), new Vector3(3.2f, 0.12f, 0.25f)); for (int b = 0; b < 6; b++) P(mTrim, mbCyl, new Vector3(cx - 1.3f + b * 0.52f, 0.95f, -12.4f), new Vector3(0.14f, 0.7f, 0.14f)); }
                for (int st = 0; st < 3; st++) P(mKerb, mbCube, new Vector3(0, 0.12f + st * 0.15f - 0.3f, -13.4f - (2 - st) * 0.4f), new Vector3(4f, 0.3f, 0.5f));
                P(mLawn, mbCube, new Vector3(0, 0.03f, -21f), new Vector3(54f, 0.06f, 15f));                        // clipped lawn (the only lawn on the track)
                P(mKerb, mbCube, new Vector3(0, 0.1f, -28.6f), new Vector3(54f, 0.2f, 0.4f)); P(mKerb, mbCube, new Vector3(-27.1f, 0.1f, -21f), new Vector3(0.4f, 0.2f, 15.6f)); P(mKerb, mbCube, new Vector3(27.1f, 0.1f, -21f), new Vector3(0.4f, 0.2f, 15.6f));
                {   // RW1a (A055): it read as a flat white box close up and from the ends. Stone plinth + string course, framed and
                    // glazed windows on all four sides (surround, mullion, glazing bars, sills), tile courses on every roof plane,
                    // chimneys with pots, a pedimented entrance with panelled doors, lamps and planters on the veranda.
                    var mPlinth = MbdMat("VfdHotelPlinth", Palette.Hex("#9C8F7A"), null, 0.1f);
                    var mFrame = MbdMat("VfdHotelFrame", Palette.Hex("#FAF6EC"), null, 0.35f);
                    var mTileDk = MbdMat("VfdHotelRoofTileDark", Palette.Hex("#7A3823"), null, 0.2f);
                    var mTileLt = MbdMat("VfdHotelRoofTileLight", Palette.Hex("#B25C3C"), null, 0.2f);
                    var mDoor = MbdMat("VfdHotelDoor", Palette.Hex("#4A3020"), null, 0.4f);
                    var mBrass = MbdMat("VfdHotelLamp", Palette.Hex("#D8B26A"), null, 0.6f);
                    P(mPlinth, mbCube, new Vector3(0, 0.45f, 0), new Vector3(50.3f, 0.9f, 14.3f));
                    P(mPlinth, mbCube, new Vector3(0, 0.45f, -1f), new Vector3(10.3f, 0.9f, 16.3f));
                    P(mTrim, mbCube, new Vector3(0, 4.75f, 0), new Vector3(50.35f, 0.22f, 14.35f));                // string course between the storeys
                    foreach (float qx in new[] { -25f, 25f }) foreach (float qz in new[] { -7f, 7f })              // quoins on the four corners
                        for (int q = 0; q < 9; q++) P(mTrim, mbCube, new Vector3(qx, 1.3f + q * 0.9f, qz), new Vector3(q % 2 == 0 ? 0.9f : 0.6f, 0.45f, q % 2 == 0 ? 0.6f : 0.9f) + new Vector3(0.12f, 0, 0.12f));
                    void Win(Vector3 c, float w, float h, bool alongX, float outSign, bool french)
                    {   // c = centre of the glass on the wall plane; frame stands 6 cm proud
                        Vector3 o = alongX ? new Vector3(0, 0, outSign * 0.07f) : new Vector3(outSign * 0.07f, 0, 0);
                        Vector3 S(float a, float b, float d) => alongX ? new Vector3(a, b, d) : new Vector3(d, b, a);
                        Vector3 A(float a) => alongX ? new Vector3(a, 0, 0) : new Vector3(0, 0, a);
                        P(mFrame, mbCube, c + o + new Vector3(0, h / 2f + 0.09f, 0), S(w + 0.36f, 0.18f, 0.16f));           // head
                        P(mFrame, mbCube, c + o + A(-w / 2f - 0.09f), S(0.18f, h + 0.1f, 0.16f)); P(mFrame, mbCube, c + o + A(w / 2f + 0.09f), S(0.18f, h + 0.1f, 0.16f));
                        P(mFrame, mbCube, c + o * 1.6f + new Vector3(0, -h / 2f - 0.07f, 0), S(w + 0.5f, 0.14f, 0.3f));     // sill
                        P(mFrame, mbCube, c + o * 0.7f, S(0.07f, h, 0.1f));                                                 // centre mullion / meeting stile
                        int bars = french ? 3 : 1;
                        for (int b = 1; b <= bars; b++) P(mFrame, mbCube, c + o * 0.7f + new Vector3(0, -h / 2f + h * b / (bars + 1f), 0), S(w, 0.055f, 0.1f));
                    }
                    for (int k = 0; k < 11; k++)
                    {
                        float wx = -21f + k * 4.2f; if (Mathf.Abs(wx) < 5f) continue;
                        foreach (float fz in new[] { -7.03f, 7.03f }) { Win(new Vector3(wx, 6.9f, fz), 1.3f, 2.1f, true, Mathf.Sign(fz), false); Win(new Vector3(wx, 2.4f, fz), 1.4f, 2.6f, true, Mathf.Sign(fz), true); }
                    }
                    foreach (float ex in new[] { -25.03f, 25.03f }) foreach (float ez in new[] { -3.6f, 0f, 3.6f })   // the end walls were blank
                    {
                        P(mWin, mbCube, new Vector3(ex, 6.9f, ez), new Vector3(0.08f, 2.1f, 1.3f)); P(mWin, mbCube, new Vector3(ex, 2.5f, ez), new Vector3(0.08f, 2.4f, 1.3f));
                        Win(new Vector3(ex, 6.9f, ez), 1.3f, 2.1f, false, Mathf.Sign(ex), false); Win(new Vector3(ex, 2.5f, ez), 1.3f, 2.4f, false, Mathf.Sign(ex), true);
                        P(mShut, mbCube, new Vector3(ex, 6.9f, ez - 1.0f), new Vector3(0.1f, 2.1f, 0.55f)); P(mShut, mbCube, new Vector3(ex, 6.9f, ez + 1.0f), new Vector3(0.1f, 2.1f, 0.55f));
                    }
                    foreach (float pz in new[] { -9.03f, 7.03f }) for (int k = -1; k <= 1; k++)                       // pavilion upper windows (front + back)
                    { if (pz > 0 && k != 0) continue; P(mWin, mbCube, new Vector3(k * 3f, 8.2f, pz), new Vector3(1.3f, 2.2f, 0.08f)); Win(new Vector3(k * 3f, 8.2f, pz), 1.3f, 2.2f, true, Mathf.Sign(pz), false); }
                    // entrance: panelled double doors, fanlight, surround + pediment
                    P(mDoor, mbCube, new Vector3(-0.6f, 1.75f, -9.1f), new Vector3(1.1f, 2.5f, 0.1f)); P(mDoor, mbCube, new Vector3(0.6f, 1.75f, -9.1f), new Vector3(1.1f, 2.5f, 0.1f));
                    P(mBrass, mbSphS, new Vector3(-0.12f, 1.7f, -9.18f), Vector3.one * 0.09f); P(mBrass, mbSphS, new Vector3(0.12f, 1.7f, -9.18f), Vector3.one * 0.09f);
                    Win(new Vector3(0, 2.0f, -9.08f), 2.4f, 3.2f, true, -1f, false);
                    P(mTrim, mbCube, new Vector3(0, 3.95f, -9.2f), new Vector3(3.6f, 0.3f, 0.4f));
                    P(mTrim, mbCube, new Vector3(-0.85f, 4.35f, -9.2f), new Vector3(2.0f, 0.2f, 0.36f), Quaternion.Euler(0, 0, 24f)); P(mTrim, mbCube, new Vector3(0.85f, 4.35f, -9.2f), new Vector3(2.0f, 0.2f, 0.36f), Quaternion.Euler(0, 0, -24f));
                    // tile courses: raised ridges across each roof plane every 0.5 m, plus hip / ridge cappings
                    void Courses(Vector3 c, Vector3 size, Quaternion rot, bool slopeZ)
                    {
                        float len = slopeZ ? size.z : size.x; int nC = Mathf.Max(2, Mathf.RoundToInt(len / 0.5f));
                        for (int q = 0; q < nC; q++)
                        {
                            float t = -len / 2f + (q + 0.5f) * len / nC;
                            P(q % 3 == 0 ? mTileLt : mTileDk, mbCube, c + rot * (slopeZ ? new Vector3(0, size.y / 2f + 0.03f, t) : new Vector3(t, size.y / 2f + 0.03f, 0)), slopeZ ? new Vector3(size.x, 0.07f, 0.16f) : new Vector3(0.16f, 0.07f, size.z), rot);
                        }
                    }
                    foreach (float sd in new[] { -1f, 1f })
                    {
                        Courses(new Vector3(0, 11.0f, sd * 3.6f), new Vector3(48f, 0.35f, 8.6f), Quaternion.Euler(sd * 30f, 0, 0), true);
                        Courses(new Vector3(sd * 22.4f, 11.0f, 0), new Vector3(7.4f, 0.35f, 13.6f), Quaternion.Euler(0, 0, -sd * 30f), false);
                        Courses(new Vector3(0, 13.1f, -1f + sd * 2.4f), new Vector3(10.4f, 0.3f, 6.2f), Quaternion.Euler(sd * 34f, 0, 0), true);
                        P(mTileDk, mbCube, new Vector3(0, 9.42f, sd * 7.5f), new Vector3(49.4f, 0.16f, 0.3f));                                   // eaves gutter line
                    }
                    Courses(new Vector3(0, 5.9f, -10.6f), new Vector3(47f, 0.25f, 5.2f), Quaternion.Euler(-14f, 0, 0), true);
                    P(mTileLt, mbCyl, new Vector3(0, 13.32f, 0), new Vector3(0.36f, 40f, 0.36f), Quaternion.Euler(0, 0, 90f));                 // ridge capping
                    foreach (float cx in new[] { -18f, -8f, 8f, 18f })                                                                           // chimneys + pots
                    {
                        P(mStucco, mbCube, new Vector3(cx, 13.2f, 1.6f), new Vector3(1.5f, 3.4f, 0.9f)); P(mTrim, mbCube, new Vector3(cx, 14.95f, 1.6f), new Vector3(1.8f, 0.22f, 1.2f));
                        P(mTileLt, mbCyl, new Vector3(cx - 0.4f, 15.3f, 1.6f), new Vector3(0.3f, 0.5f, 0.3f)); P(mTileLt, mbCyl, new Vector3(cx + 0.4f, 15.3f, 1.6f), new Vector3(0.3f, 0.5f, 0.3f));
                    }
                    for (int k = 0; k < 6; k++)                                                                                                   // veranda: hanging lamps + planters between columns
                    {
                        float lx = -20f + k * 8f;
                        P(mPost, mbCyl, new Vector3(lx, 4.55f, -10.8f), new Vector3(0.03f, 0.7f, 0.03f)); P(mBrass, mbSphS, new Vector3(lx, 4.1f, -10.8f), new Vector3(0.3f, 0.36f, 0.3f));
                        P(mTerra, mbCyl, new Vector3(lx + 2f, 0.85f, -12.0f), new Vector3(0.6f, 0.7f, 0.6f)); P(mShut, mbSph, new Vector3(lx + 2f, 1.5f, -12.0f), new Vector3(0.9f, 0.8f, 0.9f));
                    }
                }
                mbM = Matrix4x4.identity; MbCount("Hotel Terrace", "hotel (stucco, terracotta hip roof, sash windows, arcaded veranda of 12, lawn)");
                // lodge: thatched rondavels in a loose arc behind the hotel
                if (!UsePrimitiveScenery && RealismAssets.Any("vf_lodge"))
                {
                    int nr = 0;
                    for (int k = 0; k < 10 && nr < 6; k++)
                    {
                        float a = Mathf.Deg2Rad * (-70f + k * 28f + Rnd(-6f, 6f));
                        Vector3 rp = hp + new Vector3(-48f + Mathf.Cos(a) * -10f, 0f, Mathf.Sin(a) * 34f);
                        if (!Fits(rp, 5f)) { skipped++; continue; }
                        var rg = VfReal("vf_lodge", rp, "Hotel Terrace", "lodge rondavel (thatched, model)", 0.008f, true, 99f, null, true);
                        if (rg) nr++;
                    }
                }
            }
            else skipped++;
        }

        // ---------- the Zambezi Bridge (B04b A029, spec §3.7): a shallow two-hinged crescent. Span 156 m, rise 27 m (0.175), the arch is the
        // bottom chord, a flat top chord runs under the deck, 20 panels with a vertical and one diagonal each (mirrored about the crown),
        // the two arch planes lean in (17 m apart at the springings, 9 m at the top), skewback seats part-way down the walls,
        // short braced girders to the banks, silver-grey-green paint, a yellow footway railing, one flush rail pair. ----------
        {
            float x = 590f, sp = 78f, crown = -6f, spring = -33f, top = -1.5f;
            float Y(float z) => crown + (spring - crown) * (z / sp) * (z / sp);
            float HX(float y) => 4.5f + 4f * Mathf.Clamp01((top - y) / (top - spring));
            var mBrSteel = MbdMat("VfdBridgeSteel", Palette.Hex("#AEB5A8"), null, 0.35f); mBrSteel.SetFloat("_Metallic", 0.3f); EditorUtility.SetDirty(mBrSteel); AssetDatabase.SaveAssetIfDirty(mBrSteel);
            var mBrDark = MbdMat("VfdBridgeSteelShade", Palette.Hex("#8E968C"), null, 0.3f); mBrDark.SetFloat("_Metallic", 0.3f); EditorUtility.SetDirty(mBrDark); AssetDatabase.SaveAssetIfDirty(mBrDark);
            var mYellow = MbdMat("VfdBridgeYellow", Palette.Hex("#D8B02A"), null, 0.3f);
            var mPlank = MbdMat("VfdBridgePlank", Palette.Hex("#7A6650"), null, 0.1f);
            var mRailDk = MbdMat("VfdBridgeTrackRail", Palette.Hex("#4A4744"), null, 0.55f);
            var g = MbBegin("Zambezi Bridge", "Steel", true, exempt: true);
            g.gorgeOk = true;
            void Bar(Material bm, Vector3 a, Vector3 b, float w, float h) { P(bm, mbCube, (a + b) / 2f, new Vector3(w, h, Vector3.Distance(a, b) + 0.1f), Quaternion.LookRotation(b - a)); }
            P(mBrDark, mbCube, new Vector3(x, -0.45f, 0), new Vector3(19.4f, 0.8f, 200f));                    // deck slab with footways outside the racing rails
            foreach (float sd in new[] { -1f, 1f })
            {
                P(mPlank, mbCube, new Vector3(x + sd * 8.6f, 0f, 0), new Vector3(1.7f, 0.08f, 200f));         // footway planks
                Bar(mBrSteel, new Vector3(x + sd * 4.5f, top, -100f), new Vector3(x + sd * 4.5f, top, 100f), 0.8f, 0.6f);   // flat top chord under the deck
                foreach (float ry in new[] { 0.6f, 1.1f }) P(mYellow, mbCube, new Vector3(x + sd * 9.5f, ry, 0), new Vector3(0.09f, 0.09f, 200f));
                for (int k = 0; k <= 50; k++) P(mYellow, mbCube, new Vector3(x + sd * 9.5f, 0.5f, -100f + k * 4f), new Vector3(0.1f, 1.3f, 0.1f));
            }
            foreach (float rx in new[] { -8.07f, -9.14f }) P(mRailDk, mbCube, new Vector3(x + rx, 0.07f, 0), new Vector3(0.07f, 0.07f, 200f));   // 1.07 m gauge rail pair, visual only
            const int panels = 20; float pl = 2f * sp / panels;
            foreach (float sd in new[] { -1f, 1f })
                for (int k = 0; k < panels; k++)
                {
                    float za = -sp + pl * k, zb = za + pl, ya = Y(za), yb = Y(zb);
                    Vector3 a = new Vector3(x + sd * HX(ya), ya, za), b = new Vector3(x + sd * HX(yb), yb, zb);
                    Vector3 ta = new Vector3(x + sd * 4.5f, top, za), tb = new Vector3(x + sd * 4.5f, top, zb);
                    Bar(mBrSteel, a, b, 1.0f, 1.2f);                                       // arch rib (bottom chord)
                    Bar(mBrSteel, a, ta, 0.5f, 0.6f);                                      // vertical at every panel point
                    if (k == panels - 1) Bar(mBrSteel, b, tb, 0.5f, 0.6f);
                    if (zb <= 0.01f) Bar(mBrDark, ta, b, 0.4f, 0.4f); else Bar(mBrDark, tb, a, 0.4f, 0.4f);   // one diagonal per panel: top of the outer vertical to the foot of the inner one
                }
            for (int k = 0; k <= panels; k++)
            {
                float z = -sp + pl * k, y = Y(z), hx = HX(y);
                Bar(mBrDark, new Vector3(x - hx, y, z), new Vector3(x + hx, y, z), 0.3f, 0.3f);              // strut between the ribs
                if (k < panels) { float z2 = z + pl, y2 = Y(z2), h2 = HX(y2), zs = k % 2 == 0 ? 1f : -1f; Bar(mBrDark, new Vector3(x - zs * hx, y, z), new Vector3(x + zs * h2, y2, z2), 0.25f, 0.25f); }
                Bar(mBrDark, new Vector3(x - 4.5f, top, z), new Vector3(x + 4.5f, top, z), 0.3f, 0.3f);      // floor beam
            }
            foreach (float e in new[] { -1f, 1f })
            {
                foreach (float sd in new[] { -1f, 1f })   // end spans: braced girders 3.8 m deep from the arch to the bank
                {
                    float xx = x + sd * 4.5f;
                    Bar(mBrSteel, new Vector3(xx, top - 3.8f, e * sp), new Vector3(xx, top - 3.8f, e * 100f), 0.6f, 0.6f);
                    for (int k = 0; k < 3; k++)
                    {
                        float za = e * (sp + k * 7.33f), zb = e * (sp + (k + 1) * 7.33f);
                        Bar(mBrSteel, new Vector3(xx, top, zb), new Vector3(xx, top - 3.8f, zb), 0.4f, 0.4f);
                        Bar(mBrDark, new Vector3(xx, top, za), new Vector3(xx, top - 3.8f, zb), 0.3f, 0.3f);
                    }
                }
                P(stone, mbCube, new Vector3(x, spring - 2.5f, e * (sp + 4f)), new Vector3(22f, 7f, 10f));   // skewback seat on the gorge wall (the wall carries on below)
            }
            // bungee platform mid-span, outside the yellow railing: a small steel cage, a rope coil and one figure
            P(mBrSteel, mbCube, new Vector3(x + 10.9f, -0.1f, 4f), new Vector3(2.8f, 0.2f, 3f));
            foreach (float cz in new[] { 2.6f, 5.4f }) { P(mYellow, mbCube, new Vector3(x + 12.2f, 0.55f, cz), new Vector3(0.08f, 1.1f, 0.08f)); }
            P(mYellow, mbCube, new Vector3(x + 12.2f, 1.1f, 4f), new Vector3(0.08f, 0.08f, 2.9f));
            P(mLily, mbCyl, new Vector3(x + 11f, 0.25f, 5f), new Vector3(0.7f, 0.25f, 0.7f));
            P(mBasalt, mbCyl, new Vector3(x + 11.2f, 0.85f, 3.6f), new Vector3(0.42f, 1.7f, 0.42f));
            MbCount("Zambezi Bridge", "crescent arch (span 156 m, rise 27 m, 20 panels, N-truss, leaning planes), end girders, skewback seats, yellow footway railing, rail pair, bungee cage");
            // border booths (fictional) at each end, behind the walls
            // B08 (A056): each post = a repainted kiosk booth (Rusty Kiosk, cream + green), a red/white striped boom gate on a post
            // and a counterweight, a flag pole; a trading store (veranda, parapet front) on the Zimbabwe side
            var mBoomR = MbdMat("VfdBoomRed", Palette.Hex("#B5261E"), null, 0.35f);
            var mBoomW = MbdMat("VfdBoomWhite", Palette.Hex("#EEEEE8"), null, 0.35f);
            // RW1a (A056) materials: stucco office, green corrugated canopy + fascia, glass, yellow bollards, galvanised fence
            var mBpStucco = MbdMat("VfdBorderStucco", Palette.Hex("#E4D8BC"), null, 0.15f);
            var mBpBand = MbdMat("VfdBorderBand", Palette.Hex("#2F5E46"), null, 0.3f);
            var mBpRoof = MbdMat("VfdBorderRoof", Palette.Hex("#7C8A84"), null, 0.45f);
            var mBpGlass = MbdMat("VfdBorderGlass", Palette.Hex("#27353C"), null, 0.85f);
            var mBpYellow = MbdMat("VfdBorderYellow", Palette.Hex("#E2B21E"), null, 0.3f);
            var mBpGalv = MbdMat("VfdBorderGalv", Palette.Hex("#9AA3A2"), null, 0.5f);
            var mBpSignBlue = MbdMat("VfdBorderSign", Palette.Hex("#1F4E79"), null, 0.3f);
            var borderSigns = new GameObject("Border Post Signs").transform; borderSigns.SetParent(root);
            foreach (float zs in new[] { -1f, 1f })
            {
                Vector3 bp = Vector3.zero; bool okB = false;
                foreach (var c in new[] { new Vector3(x + 24f, 0, zs * 124f), new Vector3(x - 24f, 0, zs * 124f), new Vector3(x + 22f, 0, zs * 134f), new Vector3(x - 22f, 0, zs * 134f), new Vector3(x + 28f, 0, zs * 118f), new Vector3(x - 28f, 0, zs * 118f), new Vector3(x + 20f, 0, zs * 146f), new Vector3(x - 20f, 0, zs * 146f), new Vector3(x + 15f, 0, zs * 118f), new Vector3(x - 15f, 0, zs * 116f) })
                    if (Fits(c, 8.5f) && !VfInGorge(c, 10f)) { bp = c; okB = true; break; }   // RW1a: room for the canopy lane first
                if (!okB) foreach (var c in new[] { new Vector3(x + 15f, 0, zs * 118f), new Vector3(x + 19f, 0, zs * 118f), new Vector3(x - 15f, 0, zs * 116f), new Vector3(x - 18f, 0, zs * 126f), new Vector3(x - 22f, 0, zs * 112f), new Vector3(x - 16f, 0, zs * 140f) })
                    if (Fits(c, 2.5f) && !VfInGorge(c, 4f)) { bp = c; okB = true; break; }
                if (!okB) { skipped++; log.AppendLine($"border post {zs}: no clear spot"); continue; }
                bool kiosk = UseModel("kiosk_painted") && P3("kiosk_painted", bp, 1f, "Zambezi Bridge", "border booth (kiosk model)", 4.5f) != null;
                if (kiosk)
                {
                    var kg = p3root.GetChild(p3root.childCount - 1).gameObject;
                    kg.transform.rotation = Quaternion.Euler(0, zs > 0 ? 180f : 0f, 0);   // window toward the road end of the bridge
                    foreach (var rr in kg.GetComponentsInChildren<Renderer>()) { var ms = rr.sharedMaterials; for (int q = 0; q < ms.Length; q++) ms[q] = SceneryAssets.Painted(ms[q], Palette.Hex("#E6DCC4"), false); rr.sharedMaterials = ms; }
                    p3viol += SceneryAssets.KeepOutViolations(kg, Clear, 4.5f);
                }
                MbBegin("Zambezi Bridge", "Border Booths", true);
                mbM = Matrix4x4.TRS(bp, Quaternion.identity, Vector3.one);
                if (!kiosk) { P(mWhite, mbCube, new Vector3(0, 1.4f, 0), new Vector3(3f, 2.8f, 3f)); P(mRoof, mbCube, new Vector3(0, 3.0f, 0), new Vector3(3.8f, 0.3f, 3.8f)); }
                // boom gate: post by the booth, the arm swung up beside the verge (raised, so it never crosses the racing line)
                Vector3 pivot = new Vector3(-2.6f, 1.0f, -zs * 2.4f);
                P(mPost, mbCube, new Vector3(pivot.x, 0.5f, pivot.z), new Vector3(0.35f, 1.0f, 0.35f));
                var armRot = Quaternion.Euler(0, 0, 0) * Quaternion.Euler(-78f, 0, 0);
                for (int sgm = 0; sgm < 8; sgm++) P(sgm % 2 == 0 ? mBoomR : mBoomW, mbCube, pivot + armRot * new Vector3(0, 0, 0.3f + sgm * 0.62f), new Vector3(0.14f, 0.14f, 0.62f), armRot);
                P(mPost, mbCube, pivot + armRot * new Vector3(0, 0, -0.5f), new Vector3(0.4f, 0.4f, 0.6f), armRot);   // counterweight
                P(mPost, mbCyl, new Vector3(2.2f, 3.5f, 0), new Vector3(0.08f, 7f, 0.08f));                           // flag pole (no flag: neutral)
                {   // RW1a (A056): one kiosk + a boom on open grass did not read as a border post. Now: a roofed inspection canopy over a
                    // lane beside the booth (steel columns, green fascia, sign), a lowered striped boom + STOP disc across that lane,
                    // a second booth under the canopy, a stucco immigration office behind (hip roof, window band, door, veranda),
                    // bollards, kerbs, a mesh fence run and two lamp masts. All fictional / neutral wording. Local +x·rs = toward the road.
                    const float rs = 1f;
                    int bci = 0; { float bd = float.MaxValue; for (int i = 0; i < n; i++) { float d = (center[i] - bp).sqrMagnitude; if (d < bd) { bd = d; bci = i; } } }
                    Vector3 toRoad = center[bci] - bp; toRoad.y = 0f; toRoad.Normalize();
                    var bq = Quaternion.FromToRotation(Vector3.right, toRoad);
                    var mbM0 = mbM; mbM = Matrix4x4.TRS(bp, bq, Vector3.one);
                    Vector3 W(Vector3 l) => bp + bq * l;
                    float room = Mathf.Min(Clear(W(new Vector3(0, 0, -6.2f))), Mathf.Min(Clear(bp), Clear(W(new Vector3(0, 0, 6.2f))))) - 2.7f;   // metres free toward the track
                    float cw = Mathf.Clamp(room, 0f, 6.5f);                         // canopy reach toward the road
                    bool lane = cw >= 4.6f;
                    if (!lane) cw = Mathf.Min(cw, 2.0f);
                    float cx0 = rs * (cw / 2f - 1.2f);                              // canopy centre (it also covers the booth)
                    float cW = cw + 2.4f, cL = 11f, cH = 4.6f;
                    P(mBpRoof, mbCube, new Vector3(cx0, cH + 0.32f, 0), new Vector3(cW + 0.8f, 0.14f, cL + 0.8f), Quaternion.Euler(0, 0, rs * 3f));     // corrugated roof, slight fall
                    P(mBpBand, mbCube, new Vector3(cx0, cH, 0), new Vector3(cW + 0.5f, 0.55f, cL + 0.5f));                                              // fascia box
                    P(mBoomW, mbCube, new Vector3(cx0, cH - 0.16f, 0), new Vector3(cW + 0.54f, 0.1f, cL + 0.54f));                                      // white stripe under the fascia
                    foreach (float ax in new[] { -1f, 1f }) foreach (float az in new[] { -1f, 0f, 1f })
                    {
                        Vector3 cp = new Vector3(cx0 + ax * (cW / 2f - 0.3f), 0, az * (cL / 2f - 0.5f));
                        P(mBpGalv, mbCube, cp + Vector3.up * (cH / 2f), new Vector3(0.24f, cH, 0.24f)); P(mBpYellow, mbCube, cp + Vector3.up * 0.5f, new Vector3(0.34f, 1.0f, 0.34f));
                        P(mPost, mbCube, cp + Vector3.up * 0.75f, new Vector3(0.35f, 0.16f, 0.35f));
                    }
                    for (int r2 = 0; r2 < 5; r2++) P(mBpGalv, mbCube, new Vector3(cx0, cH - 0.36f, -cL / 2f + 1f + r2 * (cL - 2f) / 4f), new Vector3(cW, 0.16f, 0.12f));   // purlins
                    // fascia signs (both approach directions) + lane sign
                    foreach (float sz in new[] { -1f, 1f })
                    {
                        P(mBpSignBlue, mbCube, new Vector3(cx0, cH + 0.02f, sz * (cL / 2f + 0.28f)), new Vector3(Mathf.Min(cW - 0.6f, 5.2f), 0.5f, 0.06f));
                        MbText(borderSigns, "BORDER POST", W(new Vector3(cx0, cH + 0.02f, sz * (cL / 2f + 0.32f))), bq * Quaternion.Euler(0, sz < 0 ? 0f : 180f, 0), new Vector2(Mathf.Min(cW - 1f, 4.6f), 0.42f), Palette.Hex("#F4F1E6"), 3.2f);
                    }
                    // lane under the canopy: kerbs, lowered boom + STOP disc, bollards
                    float lx = (1.7f + cw) / 2f;                                      // lane centre
                    if (lane)
                    {
                        P(mBpYellow, mbCube, new Vector3(1.75f, 0.09f, 0), new Vector3(0.25f, 0.18f, cL)); P(mBpYellow, mbCube, new Vector3(cw - 0.3f, 0.09f, 0), new Vector3(0.25f, 0.18f, cL));
                        Vector3 bpv = new Vector3(1.75f, 0, -3.2f);
                        P(mPost, mbCube, bpv + Vector3.up * 0.55f, new Vector3(0.4f, 1.1f, 0.4f));
                        int nseg = Mathf.Max(3, Mathf.FloorToInt((cw - 2.6f) / 0.6f));
                        for (int sgm = 0; sgm < nseg; sgm++) P(sgm % 2 == 0 ? mBoomR : mBoomW, mbCube, bpv + new Vector3(0.35f + sgm * 0.6f, 1.0f, 0), new Vector3(0.6f, 0.12f, 0.12f));
                        P(mBoomR, mbCyl, bpv + new Vector3(0.2f + nseg * 0.3f, 1.0f, -0.09f), new Vector3(0.55f, 0.03f, 0.55f), Quaternion.Euler(90f, 0, 0));                 // STOP disc on the arm
                        P(mBoomW, mbCyl, bpv + new Vector3(0.2f + nseg * 0.3f, 1.0f, -0.1f), new Vector3(0.38f, 0.035f, 0.1f), Quaternion.Euler(90f, 0, 0));
                        for (int bl = 0; bl < 5; bl++) { Vector3 q = new Vector3(1.75f, 0.45f, -cL / 2f + 0.4f + bl * (cL - 0.8f) / 4f); if (Mathf.Abs(q.z + 3.2f) < 0.6f) continue; P(mBpYellow, mbCyl, q, new Vector3(0.2f, 0.9f, 0.2f)); P(mPost, mbCyl, q + Vector3.up * 0.25f, new Vector3(0.21f, 0.12f, 0.21f)); }
                    }
                    {   // second booth under the canopy, behind the first
                        Vector3 b2 = new Vector3(-0.2f, 0, 3.4f);
                        P(mBpStucco, mbCube, b2 + Vector3.up * 1.3f, new Vector3(1.8f, 2.6f, 2.4f)); P(mBpBand, mbCube, b2 + Vector3.up * 0.45f, new Vector3(1.84f, 0.9f, 2.44f));
                        P(mBpGlass, mbCube, b2 + Vector3.up * 1.75f, new Vector3(1.86f, 0.9f, 1.9f)); P(mBpGlass, mbCube, b2 + Vector3.up * 1.75f, new Vector3(1.3f, 0.9f, 2.46f));
                        P(mBpRoof, mbCube, b2 + Vector3.up * 2.68f, new Vector3(2.3f, 0.14f, 2.9f));
                    }
                    // immigration + customs office behind the booth (away from the road)
                    Vector3 oc = new Vector3(-rs * 7.5f, 0, 0);
                    bool office = Fits(W(oc), 6.4f);
                    if (office)
                    {
                        P(mBpBand, mbCube, oc + Vector3.up * 0.4f, new Vector3(6.1f, 0.8f, 12.1f));                                   // painted dado
                        P(mBpStucco, mbCube, oc + Vector3.up * 2.0f, new Vector3(6f, 3.2f, 12f));
                        foreach (float hs in new[] { -1f, 1f }) P(mBpRoof, mbCube, oc + new Vector3(hs * 1.75f, 4.25f, 0), new Vector3(4.1f, 0.14f, 13.2f), Quaternion.Euler(0, 0, -hs * 22f));   // pitched tin roof with eaves
                        P(mBpRoof, mbCyl, oc + Vector3.up * 5.0f, new Vector3(0.22f, 13.2f, 0.22f), Quaternion.Euler(90f, 0, 0));
                        foreach (float gz in new[] { -6.02f, 6.02f }) P(mBpStucco, mbCube, oc + new Vector3(0, 4.05f, gz), new Vector3(4.2f, 1.1f, 0.1f));   // gable infill
                        float fx = rs * 3.03f;                                                                                           // the face toward the road
                        for (int w = 0; w < 4; w++)
                        {
                            float wz = -4.5f + w * 3f; if (w == 2) continue;
                            P(mBpGlass, mbCube, oc + new Vector3(fx, 2.2f, wz), new Vector3(0.08f, 1.3f, 1.7f));
                            P(mBoomW, mbCube, oc + new Vector3(fx + rs * 0.04f, 2.2f, wz), new Vector3(0.1f, 1.3f, 0.07f)); P(mBoomW, mbCube, oc + new Vector3(fx + rs * 0.04f, 2.2f, wz), new Vector3(0.1f, 0.07f, 1.7f));
                            P(mBoomW, mbCube, oc + new Vector3(fx + rs * 0.06f, 1.5f, wz), new Vector3(0.22f, 0.1f, 1.95f)); P(mBoomW, mbCube, oc + new Vector3(fx + rs * 0.04f, 2.9f, wz), new Vector3(0.14f, 0.12f, 1.95f));
                        }
                        P(mPost, mbCube, oc + new Vector3(fx, 1.45f, 1.5f), new Vector3(0.1f, 2.3f, 1.1f)); P(mBoomW, mbCube, oc + new Vector3(fx + rs * 0.03f, 2.72f, 1.5f), new Vector3(0.12f, 0.14f, 1.4f));   // door
                        // veranda on the road side: lean-to roof on 5 posts, a bench, a counter hatch sign
                        P(mBpRoof, mbCube, oc + new Vector3(rs * 4.3f, 3.25f, 0), new Vector3(2.8f, 0.1f, 12.4f), Quaternion.Euler(0, 0, -rs * 12f));
                        for (int vp = 0; vp < 5; vp++) P(mBoomW, mbCube, oc + new Vector3(rs * 5.4f, 1.5f, -5.8f + vp * 2.9f), new Vector3(0.14f, 3.0f, 0.14f));
                        P(mBpGalv, mbCube, oc + new Vector3(rs * 4.3f, 0.08f, 0), new Vector3(2.8f, 0.16f, 12.4f));
                        P(mPost, mbCube, oc + new Vector3(rs * 3.5f, 0.45f, -3f), new Vector3(0.45f, 0.08f, 1.8f)); P(mPost, mbCube, oc + new Vector3(rs * 3.5f, 0.22f, -3.7f), new Vector3(0.4f, 0.44f, 0.08f)); P(mPost, mbCube, oc + new Vector3(rs * 3.5f, 0.22f, -2.3f), new Vector3(0.4f, 0.44f, 0.08f));
                        P(mBpSignBlue, mbCube, oc + new Vector3(fx + rs * 0.05f, 3.25f, -1.5f), new Vector3(0.06f, 0.5f, 4.6f));
                        MbText(borderSigns, "IMMIGRATION  ·  CUSTOMS", W(oc + new Vector3(fx + rs * 0.09f, 3.25f, -1.5f)), bq * Quaternion.Euler(0, -90f, 0), new Vector2(4.3f, 0.36f), Palette.Hex("#F4F1E6"), 2.6f);
                    }
                    // mesh fence run + gate posts along the back, lamp masts
                    for (int fp = 0; fp < 9; fp++)
                    {
                        Vector3 q = new Vector3(-rs * (office ? 11.5f : 3.4f), 0, -9.6f + fp * 2.4f);
                        if (!Fits(W(q), 0.6f) || !Fits(W(q + new Vector3(0, 0, 2.4f)), 0.6f)) continue;
                        P(mBpGalv, mbCyl, q + Vector3.up * 1.1f, new Vector3(0.07f, 2.2f, 0.07f));
                        if (fp < 8) { P(mBpGalv, mbCube, q + new Vector3(0, 2.1f, 1.2f), new Vector3(0.04f, 0.04f, 2.4f)); P(mBpGalv, mbCube, q + new Vector3(0, 1.1f, 1.2f), new Vector3(0.015f, 1.9f, 2.4f)); P(mBpGalv, mbCube, q + new Vector3(0, 0.15f, 1.2f), new Vector3(0.04f, 0.04f, 2.4f)); }
                    }
                    foreach (float lz in new[] { -7.5f, 7.5f })
                    {
                        Vector3 q = new Vector3(-rs * 1.6f, 0, lz);
                        P(mBpGalv, mbCyl, q + Vector3.up * 3.2f, new Vector3(0.1f, 6.4f, 0.1f)); P(mBpGalv, mbCube, q + new Vector3(rs * 0.7f, 6.35f, 0), new Vector3(1.5f, 0.07f, 0.07f)); P(mBoomW, mbCube, q + new Vector3(rs * 1.35f, 6.27f, 0), new Vector3(0.5f, 0.1f, 0.24f));
                    }
                    mbM = mbM0;
                    log.AppendLine($"border post {zs} (RW1a A056): canopy {cW:F1} x {cL:F0} m, lane, lowered boom, lane {(lane ? "yes" : "no room")}, office {(office ? "yes" : "no room")}, clear {Clear(bp):F1} m at ({bp.x:F0},{bp.z:F0})");
                }
                mbM = Matrix4x4.identity; MbCount("Zambezi Bridge", "border post (booth, boom gate, flag pole)");
                if (zs > 0 && !UsePrimitiveScenery && RealismAssets.Any("vf_town_shop"))
                    for (int t = 0; t < 4; t++)
                    {
                        Vector3 sp2 = bp + new Vector3((bp.x < x ? -1f : 1f) * (16f + t * 6f), 0, zs * 8f);
                        if (!Fits(sp2, 11.5f)) continue;
                        if (VfReal("vf_town_shop", sp2, "Zambezi Bridge", "trading store by the border post (model)", 0.006f, true, 99f, null, true) is GameObject ts) { ts.transform.rotation = Quaternion.Euler(0, bp.x < x ? 270f : 90f, 0) * Quaternion.Euler(0, 180f, 0); break; }   // RW1a: shop front to the road (was its blank back wall)
                    }
            }
        }

        // ---------- B08 (VICFALLS_SPEC §5.5): plain stone viewpoint marker at the hairpin, engraved "MOSI-OA-TUNYA — THE SMOKE THAT
        // THUNDERS" (no Livingstone statue). Dressed sandstone slab on a plinth, the face turned to the road. ----------
        {
            Vector3 mp = Vector3.zero; bool found = false;
            foreach (var cand in new[] { new Vector3(611f, 0, 468f), new Vector3(608f, 0, 474f), new Vector3(614f, 0, 480f), new Vector3(606f, 0, 486f), new Vector3(617f, 0, 466f) })
                if (Fits(cand, 1.8f) && !VfInGorge(cand, 2.5f)) { mp = cand; found = true; break; }
            if (found)
            {
                int ci = 0; float bd = float.MaxValue; for (int i = 0; i < n; i++) { float d = (center[i] - mp).sqrMagnitude; if (d < bd) { bd = d; ci = i; } }
                Vector3 toRoad = center[ci] - mp; toRoad.y = 0f; toRoad.Normalize();
                var rot = Quaternion.LookRotation(-toRoad);   // local -z (the engraved face) toward the road
                var mStone = MbdMat("VfdMarkerStone", Palette.Hex("#C8B89E"), null, 0.12f);
                var mPlinth = MbdMat("VfdMarkerPlinth", Palette.Hex("#8A7C6A"), null, 0.1f);
                MbBegin("Mosi-oa-Tunya Marker", "Marker Stone", true);
                mbM = Matrix4x4.TRS(mp, rot, Vector3.one);
                P(mPlinth, mbCube, new Vector3(0, 0.15f, 0), new Vector3(2.5f, 0.3f, 1.1f));
                P(mPlinth, mbCube, new Vector3(0, 0.38f, 0.05f), new Vector3(2.2f, 0.16f, 0.85f));
                var lean = Quaternion.Euler(8f, 0, 0);
                P(mStone, mbCube, new Vector3(0, 0.46f, 0.1f) + lean * new Vector3(0, 0.66f, 0), new Vector3(2.0f, 1.32f, 0.42f), lean);
                P(mStone, mbCube, new Vector3(0, 0.46f, 0.1f) + lean * new Vector3(0, 1.34f, 0.02f), new Vector3(2.06f, 0.06f, 0.46f), lean);
                mbM = Matrix4x4.identity; MbCount("Mosi-oa-Tunya Marker", "viewpoint marker stone (engraved)");
                var mroot = new GameObject("Mosi-oa-Tunya Marker Text").transform; mroot.SetParent(root);
                Vector3 face = mp + rot * (new Vector3(0, 0.46f, 0.1f) + lean * new Vector3(0, 0.66f, -0.24f));
                Quaternion frot = rot * lean;
                var font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/SunscarRun/Resources/UI/Fonts/Barlow-Medium SDF.asset");
                void Engrave(string txt, float y, float size, Color c, Vector3 nudge)
                {
                    var tgo = new GameObject("Engraved " + txt); tgo.transform.SetParent(mroot);
                    tgo.transform.SetPositionAndRotation(face + frot * (new Vector3(0, y, 0) + nudge), frot);
                    var t = tgo.AddComponent<TMPro.TextMeshPro>();
                    if (font) t.font = font;
                    t.text = txt; t.fontSize = size; t.color = c; t.characterSpacing = 6f;
                    t.alignment = TMPro.TextAlignmentOptions.Center; t.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                    t.rectTransform.sizeDelta = new Vector2(1.9f, 0.4f);
                    var r = tgo.GetComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off;
                }
                // groove = dark cut letters + a pale lower lip 4 mm down (light from above catches the bottom edge of each cut)
                Engrave("MOSI-OA-TUNYA —", 0.2f, 1.9f, Palette.Hex("#EDE3D2"), new Vector3(0.003f, -0.007f, 0f));
                Engrave("MOSI-OA-TUNYA —", 0.2f, 1.9f, Palette.Hex("#3A322A"), new Vector3(0, 0, -0.003f));
                Engrave("THE SMOKE THAT THUNDERS", -0.2f, 1.2f, Palette.Hex("#EDE3D2"), new Vector3(0.003f, -0.006f, 0f));
                Engrave("THE SMOKE THAT THUNDERS", -0.2f, 1.2f, Palette.Hex("#3A322A"), new Vector3(0, 0, -0.003f));
                log.AppendLine($"viewpoint marker (spec §5.5) at ({mp.x:F0},{mp.z:F0}), clear {Clear(mp):F1} m, facing the road at arc index {ci}");
            }
            else log.AppendLine("viewpoint marker: no clear spot on the hairpin promontory (skipped)");
        }

        // ================= flush: one mesh per group; keep-out + gorge assertion per vertex =================
        // ---------- Sketchfab reuse (docs/SCENERY_INTEGRATION_PLAN.md §4.3): acacias among the mopane, a curio market by the hotel ----------
        var vfModels = new GameObject("Models").transform; vfModels.SetParent(root);
        int vfModelViol = 0;
        bool VfModel(string key, Vector3 p, float yaw, float sc, string sector, string kind)
        {
            if (!UseModel(key)) return false;
            var go = SceneryAssets.Place(key, p, yaw, sc, vfModels);
            if (!go) return false;
            vfModelViol += SceneryAssets.KeepOutViolations(go, Clear, 4.5f);
            MbCount(sector, kind); return true;
        }
        for (int k = 0, placedA = 0; k < 80 && placedA < 8 && UseModel("acacia"); k++)
        {
            float s = Rnd(660f, 2040f); int i = Idx(WrapL(s, L)); int side = rng.NextDouble() < 0.5 ? -1 : 1;
            float sc = Rnd(0.8f, 1.0f);
            Vector3 p = center[i] + right[i] * side * (wallFace(i, side) + thick(i, side) + 1.6f + 7.4f * sc + Rnd(2f, 20f));
            if (!Fits(p, 7.4f * sc + 0.5f)) continue;
            if (VfModel("acacia", p, Rnd(0, 360), sc, "Mopane Woodland", "acacia (model)")) placedA++;
        }
        {
            Vector3 hp = new Vector3(470f, 0, 225f);
            string[] curio = { "market_pottery", "fruit_stall", "market_pottery", "market_pottery" };
            for (int k = 0; k < 4; k++)
            {
                Vector3 p = hp + new Vector3(-32f, 0, -10.5f + k * 7f);   // B08: beyond the lawn kerb (the veranda now reaches -12.4)
                if (!Fits(p, 3f)) { skipped++; continue; }
                VfModel(curio[k], p, 270f, 1f, "Hotel Terrace", "curio market stall (model)");
            }
        }
        int renderers = 0, verts = 0, violations = 0, floating = 0; string firstViol = "", firstFloat = "";
        var sectorRoots = new Dictionary<string, Transform>();
        foreach (var g in mbGroups)
        {
            if (g.parts.Count == 0) continue;
            if (!sectorRoots.TryGetValue(g.sector, out var sr)) { sr = new GameObject(g.sector).transform; sr.SetParent(root); sectorRoots[g.sector] = sr; }
            var mats = g.parts.Keys.ToList();
            var subs = new List<CombineInstance>();
            foreach (var m in mats)
            {
                var sm = new Mesh { indexFormat = IndexFormat.UInt32 };
                sm.CombineMeshes(g.parts[m].ToArray(), true, true);
                subs.Add(new CombineInstance { mesh = sm, transform = Matrix4x4.identity });
            }
            var mesh = new Mesh { name = "Vfd" + g.sector + g.name, indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(subs.ToArray(), false, false);
            foreach (var s in subs) Object.DestroyImmediate(s.mesh);
            mesh.RecalculateBounds();
            foreach (var v in mesh.vertices)
            {
                if (!g.exempt && v.y <= 4.5f) { float c = Clear(v); if (c < 1.5f - 0.02f) { violations++; if (firstViol == "") firstViol = $"{g.sector}/{g.name} ({v.x:F1},{v.z:F1}) clear {c:F2}"; } }
                if (!g.gorgeOk && VfInGorge(v, 0f)) { floating++; if (firstFloat == "") firstFloat = $"{g.sector}/{g.name} ({v.x:F1},{v.y:F1},{v.z:F1})"; }
            }
            verts += mesh.vertexCount;
            var go = new GameObject(g.name); go.transform.SetParent(sr);
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, ("Vfd" + g.sector + g.name).Replace(" ", "").Replace("/", "").Replace("(", "").Replace(")", ""));
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats.ToArray();
            mr.shadowCastingMode = g.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (mesh.vertexCount < 64000) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);   // RW1a: static batching wraps 16-bit indices on a > 64k-vertex mesh (the lilies became 300 m red lines in Play)
            renderers++;
        }
        foreach (var kv in mbCounts) log.AppendLine($"dressing {kv.Key}: " + string.Join(", ", kv.Value.Select(x => $"{x.Value} {x.Key}")));
        int matCount = mbGroups.SelectMany(g => g.parts.Keys).Distinct().Count();
        log.AppendLine($"dressing totals: {renderers} merged renderers, {verts} verts, {matCount} materials, {skipped} placements skipped (keep-out / gorge), 0 colliders");
        // WL1: the two Phase 3 elephants are gone (game-extracted model); Wildlife.Build("vicfalls") places the herds after the terrain pass
        vfModelViol += p3viol;
        log.AppendLine($"phase 3: {p3palms} palm models, {p3root.childCount} models in all, keep-out {p3viol} violations (crowns checked below 3.2 m)");
        log.AppendLine($"B08 realism: {nReal} N1b/F3 models ({realRoot.childCount} land, {isleRoot.childCount} islands/banks), keep-out checked per model below 3.2 m (rejects counted in skipped); " + RealismAssets.Report());
        if (vfModelViol > 0) { violations += vfModelViol; if (firstViol == "") firstViol = "Sketchfab models"; }
        log.AppendLine($"scenery models: {vfModels.childCount} placed, keep-out {vfModelViol} violations");
        bool ok = violations == 0 && floating == 0;
        log.AppendLine($"keep-out assertion {(ok ? "PASSED" : "FAILED")}: prop vertices below 4.5 m > 1.5 m beyond the local outer wall face ({violations} violations{(violations == 0 ? "" : ", first " + firstViol)}); {floating} prop vertices over the gorge{(floating == 0 ? "" : ", first " + firstFloat)} (bridge exempt)");
        if (!ok) throw new System.Exception("VicFalls keep-out violated: " + firstViol + " " + firstFloat);
    }

    static void VfLighting()
    {
        var sunGo = new GameObject("Sun (Victoria Falls, June 16:15, clear dry season)");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional; sun.color = Palette.VicFalls.SunLight; sun.intensity = 1.35f;
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.75f;
        sunGo.transform.rotation = Quaternion.Euler(20f, 180f, 0f);   // B04a (spec §3.8): late afternoon, dead astern on the Rim Straight (light travels toward -z)
        var sky = new Material(Shader.Find("Skybox/Procedural")) { name = "VicFallsSky" };
        sky.SetColor("_SkyTint", Color.Lerp(Palette.VicFalls.SkyTop, Palette.VicFalls.Haze, 0.45f));
        sky.SetColor("_GroundColor", Palette.VicFalls.Rainforest);
        sky.SetFloat("_AtmosphereThickness", 0.85f);
        sky.SetFloat("_Exposure", 1.25f);
        sky.SetFloat("_SunSize", 0.07f);
        RenderSettings.skybox = Save(sky, "VicFallsSky");
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Color.Lerp(Palette.VicFalls.SkyTop, Palette.VicFalls.Haze, 0.4f);
        RenderSettings.ambientEquatorColor = Color.Lerp(Palette.VicFalls.Mopane, Palette.VicFalls.Haze, 0.4f);
        RenderSettings.ambientGroundColor = Palette.Shadow;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Palette.VicFalls.Haze;
        RenderSettings.fogDensity = 0.0013f;
    }

    static VolumeProfile VfPost()
    {
        string path = gen + "/VicFallsPost.asset";
        AssetDatabase.DeleteAsset(path);
        var prof = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(prof, path);
        var tm = prof.Add<Tonemapping>(true); tm.mode.value = TonemappingMode.ACES;
        var bloom = prof.Add<Bloom>(true); bloom.intensity.value = 0.5f; bloom.threshold.value = 1.05f; bloom.scatter.value = 0.7f;
        var vig = prof.Add<Vignette>(true); vig.intensity.value = 0.2f; vig.color.value = Palette.Shadow;
        var ca = prof.Add<ColorAdjustments>(true); ca.saturation.value = 8f; ca.contrast.value = 4f; ca.postExposure.value = 0.1f;
        ca.colorFilter.overrideState = false; ca.hueShift.overrideState = false;
        var wb = prof.Add<WhiteBalance>(true); wb.temperature.value = 4f; wb.tint.value = 2f;
        foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
        EditorUtility.SetDirty(prof);
        return prof;
    }

    // ================= T17: Cape Town — Atlantic Circuit (GDD §1, TERRAIN_RESEARCH §3) =================
    // A clockwise ~2.9 km loop: the Waterfront Straight runs east along the harbour (sea to the north), the Harbour Bend
    // turns south into the Bo-Kaap grid, the Signal Hill switchbacks zig-zag south to the Table Mountain Hairpin (the mesa
    // fills the windscreen on the approach), then the Chapman's-style cliff road runs west and north along the Atlantic
    // (sea on the left, rock face on the right) back to the straight. Flat (y = 0). All names fictional.
    const string CtScenePath = "Assets/SunscarRun/Scenes/CapeTown.unity";
    const string CtConfigPath = "Assets/SunscarRun/ScriptableObjects/Tracks/CapeTown.asset";
    const float CtScale = 1.00f, CtStartArc = 120f, CtWallThick = 0.6f, CtTyreThick = 1.0f;
    const float CtSeaX = -214f, CtSeaZ = 380f, CtSeaSouth = -550f, CtSeaY = -1.6f;   // shoreline (scaled metres)
    enum CtWall { Stone, Barrier, Tyre }

    struct CtSector
    {
        public string name; public int c0; public float width, curb, runL, runR; public bool cobble; public CtWall wallL, wallR;
        public CtSector(string n, int c0, float w, float c, float rl, float rr, bool cob, CtWall wl, CtWall wr)
        { name = n; this.c0 = c0; width = w; curb = c; runL = rl; runR = rr; cobble = cob; wallL = wl; wallR = wr; }
    }

    // Sector k spans control points [c0(k), c0(k+1)).
    static readonly CtSector[] CtSectors =
    {
        new CtSector("Waterfront Straight",    0, 15, 1.0f, 3.0f, 3.0f, false, CtWall.Stone,   CtWall.Barrier),
        new CtSector("Harbour Bend",           4, 14, 1.2f, 6.0f, 2.0f, false, CtWall.Tyre,    CtWall.Barrier),
        new CtSector("Bo-Kaap",                6, 11, 0.8f, 1.5f, 1.5f, true,  CtWall.Stone,   CtWall.Stone),
        new CtSector("Signal Hill Switchbacks",14, 12, 1.2f, 3.0f, 3.0f, false, CtWall.Barrier, CtWall.Barrier),
        new CtSector("Table Mountain Hairpin", 25, 13, 1.4f, 8.0f, 2.0f, false, CtWall.Tyre,    CtWall.Barrier),
        new CtSector("Chapman's Cliff Road",   31, 12, 0.8f, 2.0f, 1.5f, false, CtWall.Stone,   CtWall.Stone),
        new CtSector("Waterfront Straight",   42, 15, 1.0f, 3.0f, 3.0f, false, CtWall.Stone,   CtWall.Barrier),
    };

    static int CtSectorOfCtrl(int ci) { int k = 0; for (int j = 0; j < CtSectors.Length; j++) if (ci >= CtSectors[j].c0) k = j; return k; }

    static readonly Vector2[] CtCtrl =
    {
        new Vector2(-60,280), new Vector2(100,282), new Vector2(260,280), new Vector2(380,278), new Vector2(430,262), new Vector2(447,215),
        new Vector2(447,165), new Vector2(468,132), new Vector2(520,126), new Vector2(548,100), new Vector2(551,45), new Vector2(530,12),
        new Vector2(482,6), new Vector2(456,-20), new Vector2(455,-70), new Vector2(430,-110), new Vector2(360,-128), new Vector2(318,-148),
        new Vector2(322,-186), new Vector2(365,-198), new Vector2(430,-205), new Vector2(470,-228), new Vector2(468,-266), new Vector2(430,-283),
        new Vector2(330,-288), new Vector2(278,-305), new Vector2(262,-350), new Vector2(250,-395), new Vector2(228,-415), new Vector2(205,-400),
        new Vector2(200,-360), new Vector2(175,-335), new Vector2(100,-330), new Vector2(20,-312), new Vector2(-60,-282), new Vector2(-125,-225),
        new Vector2(-150,-140), new Vector2(-148,-50), new Vector2(-168,30), new Vector2(-152,110), new Vector2(-162,185), new Vector2(-140,248),
        new Vector2(-100,276),
    };

    static List<Vector3> CtCentreline(out List<float> arcs, out List<int> ctrlIdx, out float length)
    {
        var ctrl = CtCtrl.Select(v => v * CtScale).ToArray();
        var dense = new List<Vector3>(); var dIdx = new List<int>();
        int n = ctrl.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 p0 = ctrl[(i - 1 + n) % n], p1 = ctrl[i], p2 = ctrl[(i + 1) % n], p3 = ctrl[(i + 2) % n];
            for (int k = 0; k < 200; k++)
            {
                float t = k / 200f;
                Vector2 q = 0.5f * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t);
                dense.Add(new Vector3(q.x, 0, q.y)); dIdx.Add(i);
            }
        }
        var pts = new List<Vector3> { dense[0] };
        arcs = new List<float> { 0f }; ctrlIdx = new List<int> { 0 };
        float acc = 0f; length = 0f;
        for (int i = 1; i <= dense.Count; i++)
        {
            Vector3 a = dense[i - 1], b = dense[i % dense.Count];
            float d = Vector3.Distance(a, b); length += d; acc += d;
            if (acc >= 2f && i < dense.Count) { pts.Add(b); arcs.Add(length); ctrlIdx.Add(dIdx[i]); acc = 0f; }
        }
        return pts;
    }

    static bool CtInSea(Vector3 p, float m) => (p.z > CtSeaZ - m) || (p.x < CtSeaX + m && p.z > CtSeaSouth - m);

    // Convex profile (x,y, counter-clockwise seen from +z) extruded from z0 to z1, centred at c.
    static Mesh CtPrism(Vector2[] prof, float depth, string name)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        int n = prof.Length;
        // front (z = +depth/2, faces +z) and back faces as fans
        int f0 = v.Count; foreach (var p in prof) v.Add(new Vector3(p.x, p.y, depth / 2f));
        for (int k = 1; k < n - 1; k++) t.AddRange(new[] { f0, f0 + k + 1, f0 + k });
        int b0 = v.Count; foreach (var p in prof) v.Add(new Vector3(p.x, p.y, -depth / 2f));
        for (int k = 1; k < n - 1; k++) t.AddRange(new[] { b0, b0 + k, b0 + k + 1 });
        for (int k = 0; k < n; k++)
        {
            Vector2 a = prof[k], b = prof[(k + 1) % n]; int s = v.Count;
            v.AddRange(new[] { new Vector3(a.x, a.y, depth / 2f), new Vector3(b.x, b.y, depth / 2f), new Vector3(a.x, a.y, -depth / 2f), new Vector3(b.x, b.y, -depth / 2f) });
            t.AddRange(new[] { s, s + 1, s + 2, s + 1, s + 3, s + 2 });
        }
        var m = new Mesh { name = name }; m.SetVertices(v); m.SetTriangles(t, 0);
        m.SetUVs(0, v.Select(p => new Vector2(p.x / 50f, p.y / 50f)).ToList());
        m.RecalculateNormals(); m.RecalculateBounds();
        // make sure every face points outward (front faces +z): flip if the profile was clockwise
        if (m.normals[0].z < 0) { m.triangles = m.triangles.Reverse().ToArray(); m.RecalculateNormals(); }
        return SaveMesh(m, name);
    }

    public static string CapeTown()
    {
        BeginTrack(Gen + "/CapeTown");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---------- centreline + per-sample widths (sector by control-point span, smoothed ±12 m) ----------
        var raw = CtCentreline(out var rawArcs, out var rawCi, out float L);
        int n = raw.Count;
        int i0 = 0; while (i0 < n && rawArcs[i0] < CtStartArc) i0++;
        var center = new List<Vector3>(); var arc = new List<float>(); var ci = new List<int>();
        for (int k = 0; k < n; k++) { center.Add(raw[(i0 + k) % n]); arc.Add(rawArcs[(i0 + k) % n]); ci.Add(rawCi[(i0 + k) % n]); }
        var tangents = new List<Vector3>();
        for (int i = 0; i < n; i++) tangents.Add((center[(i + 1) % n] - center[(i - 1 + n) % n]).normalized);
        var sector = new int[n];
        for (int i = 0; i < n; i++) sector[i] = CtSectorOfCtrl(ci[i]);
        float[] Smooth(System.Func<CtSector, float> f)
        {
            var o = new float[n];
            for (int i = 0; i < n; i++) { float s = 0f; for (int d = -6; d <= 6; d++) s += f(CtSectors[sector[(i + d + n) % n]]); o[i] = s / 13f; }
            return o;
        }
        var hw = Smooth(x => x.width / 2f); var curb = Smooth(x => x.curb); var runL = Smooth(x => x.runL); var runR = Smooth(x => x.runR);
        // FIX-N1a: the Harbour Bend → Bo-Kaap funnel (race arc ~460–540 m) narrows from ±10 to ±7.8 m walls right into the
        // R29 left-hander; a lap-1 pack tangle there left an AI 'stuck' against the stone walls (1 reset per race). Keep 2.5 m
        // more run-off on both sides through the corner (cosine ramp in/out), so the street proper still starts narrow.
        for (int i = 0; i < n; i++)
        {
            float d = Mathf.Repeat(arc[i] - arc[0], L);
            float w = d < 440f || d > 580f ? 0f : d < 470f ? 0.5f - 0.5f * Mathf.Cos(Mathf.PI * (d - 440f) / 30f) : d <= 540f ? 1f : 0.5f + 0.5f * Mathf.Cos(Mathf.PI * (d - 540f) / 40f);
            runL[i] += 2.5f * w; runR[i] += 2.5f * w;
        }
        string SecName(int i) => CtSectors[sector[i]].name;
        float minX = center.Min(p => p.x), maxX = center.Max(p => p.x), minZ = center.Min(p => p.z), maxZ = center.Max(p => p.z);
        log.AppendLine($"CapeTown track length {L:F0} m ({L / 1000f:F3} km), {CtCtrl.Length} control points x{CtScale}, {n} samples, bbox x {minX:F0}..{maxX:F0} z {minZ:F0}..{maxZ:F0}, S/F at arc {arc[0]:F1} ({center[0].x:F1},{center[0].z:F1})");
        float[] rgFaceL = null, rgFaceR = null;   // D10: RoadGen's opened / clamped wall faces
        float WallFace(int i, int side) => rgFaceL != null ? (side < 0 ? rgFaceL[i] : rgFaceR[i]) : hw[i] + curb[i] + (side < 0 ? runL[i] : runR[i]);
        CtWall WallType(int i, int side) => side < 0 ? CtSectors[sector[i]].wallL : CtSectors[sector[i]].wallR;
        float Thick(int i, int side) => WallType(i, side) == CtWall.Tyre ? CtTyreThick : CtWallThick;
        var rightV = tangents.Select(t => Vector3.Cross(Vector3.up, t).normalized).ToArray();

        // ---------- self-overlap: walls of non-adjacent parts must not touch; walls never reach the sea ----------
        {
            float minD = float.MaxValue, minMargin = float.MaxValue; string at = "";
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    float sep = Mathf.Abs(arc[i] - arc[j]); sep = Mathf.Min(sep, L - sep);
                    if (sep < 60f) continue;
                    Vector3 d = center[j] - center[i]; float dist = d.magnitude;
                    if (dist > 80f) continue;
                    int si = Vector3.Dot(d, rightV[i]) > 0 ? 1 : -1, sj = Vector3.Dot(-d, rightV[j]) > 0 ? 1 : -1;
                    float need = WallFace(i, si) + Thick(i, si) + WallFace(j, sj) + Thick(j, sj) + 4f;
                    if (dist < minD) minD = dist;
                    if (dist - need < minMargin) { minMargin = dist - need; at = $"arc {arc[i]:F0} ({SecName(i)}) vs {arc[j]:F0} ({SecName(j)}): {dist:F1} m apart, needs {need:F1}"; }
                }
            bool ok = minMargin > 0f;
            log.AppendLine($"overlap check {(ok ? "PASSED" : "FAILED")}: min centre distance between non-adjacent samples {minD:F1} m; tightest margin {minMargin:F1} m ({at})");
            if (!ok) throw new System.Exception("CapeTown self-overlap: " + at);
            int bad = 0; float seaMin = float.MaxValue;
            for (int i = 0; i < n; i++)
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 w = center[i] + rightV[i] * side * (WallFace(i, side) + Thick(i, side));
                    if (CtInSea(w, 3f)) bad++;
                    seaMin = Mathf.Min(seaMin, Mathf.Min(CtSeaZ - w.z, w.z < CtSeaSouth ? 999f : w.x - CtSeaX));
                }
            log.AppendLine($"shore check {(bad == 0 ? "PASSED" : "FAILED")}: {bad} wall samples within 3 m of the sea; closest wall to the shoreline {seaMin:F1} m");
            if (bad > 0) throw new System.Exception("CapeTown: track in the sea");
        }

        // ---------- materials (Palette.CapeTown) ----------
        Color tar = Palette.CapeTown.Tar, cob = Palette.CapeTown.Cobble;
        var matRoad = Mat("CtRoad", tar, Tex("CtRoadTex", 64, 64, (x, y) => Noise(x, y, tar, 0.08f, 6f, true)), new Vector2(1f / 12f, 1f / 12f), 0.25f);
        var matCobble = Mat("CtCobble", Color.white, Tex("CtCobbleTex", 32, 32, (x, y) =>
        {
            int row = y / 4; bool joint = y % 4 == 3 || ((x + (row % 2) * 3) % 6 == 5);
            Color c = Noise(x, y, cob, 0.14f, 3f, false);
            return joint ? Color.Lerp(c, Palette.Shadow, 0.5f) : c;
        }, point: true), new Vector2(0.25f, 0.25f), 0.2f);   // metre UVs (RoadGen)
        HDVisuals.CtCobbleHD(matCobble);   // FIX-R6: the 32 px point-filtered Tex() read as a purple brick grid
        Color runC = Color.Lerp(tar, Palette.CapeTown.Granite, 0.25f);
        var matRunOff = Mat("CtRunOff", runC, Tex("CtRunOffTex", 64, 64, (x, y) => Noise(x, y, runC, 0.1f, 5f, false)), new Vector2(1f / 8f, 1f / 8f), 0.15f);
        var groundTex = Tex("CtGroundTex", 128, 128, (x, y) =>
        {
            float g = Mathf.PerlinNoise(x / 18f + 2.3f, y / 18f + 7.1f);
            Color b = Color.Lerp(Palette.CapeTown.Fynbos, Palette.CapeTown.FynbosDry, Mathf.SmoothStep(0f, 1f, (g - 0.35f) * 2.2f));
            return Noise(x, y, b, 0.12f, 7f, false);
        });
        var matGround = Mat("CtGround", Color.white, groundTex, Vector2.one, 0.03f);
        // B03 (A023): cast-concrete quay slabs with thin joints (the 16-px dark grid read as brown planks)
        Color quayC = Color.Lerp(Palette.CapeTown.Quay, Palette.Hex("#B9B6AE"), 0.6f) * 0.62f; quayC.a = 1f;
        var matQuayG = Mat("CtQuayGround", Color.white, Tex("CtQuayTex", 128, 128, (x, y) => (x % 64 == 0 || y % 64 == 0) ? Color.Lerp(quayC, Palette.Shadow, 0.22f) : Noise(x, y, quayC, 0.05f, 6f, false)), Vector2.one, 0.1f);
        var matCurb = Mat("CtCurb", Color.white, Tex("CtCurbTex", 2, 2, (x, y) => y == 0 ? Palette.CapeTown.BoKaapRed : Palette.CapeTown.Barrier, point: true), new Vector2(1f, 0.5f), 0.2f);
        var matStone = Mat("CtStoneWall", Color.white, Tex("CtStoneTex", 16, 8, (x, y) =>
        {
            int row = y / 2; bool joint = y % 2 == 1 || ((x + (row % 2) * 2) % 4 == 0);
            Color c = (x * 7 + row * 3) % 5 < 2 ? Palette.CapeTown.Granite : Palette.CapeTown.SeaWall;
            return joint ? Color.Lerp(c, Palette.Shadow, 0.4f) : c;
        }, point: true), Vector2.one, 0.1f);
        var matBarrier = Mat("CtBarrier", Color.white, Tex("CtBarrierTex", 8, 8, (x, y) => (y == 3 || y == 4) ? Palette.CapeTown.BoKaapRed : Palette.CapeTown.Barrier, point: true), Vector2.one, 0.35f);
        var matTyre = Mat("CtTyreWall", Color.white, Tex("CtTyreTex", 16, 16, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(7.5f, 7.5f)) / 8f;
            Color t = Palette.Mbare.Tyre;
            if (d < 0.32f) return Color.Lerp(t, Palette.Shadow, 0.6f);
            if (d < 0.95f) return t;
            return Color.Lerp(t, Palette.CapeTown.Barrier, 0.45f);
        }), new Vector2(2, 1), 0.25f);
        var matLine = Mat("CtLine", Palette.CapeTown.Barrier, null, Vector2.one, 0.25f);
        var matYellow = Mat("CtLineYellow", Palette.CapeTown.LaneYellow, null, Vector2.one, 0.25f);
        var matPole = Mat("CtPole", Palette.CapeTown.Barrier, null, Vector2.one, 0.3f);
        var matBanner = Mat("CtBanner", Palette.Accent, null, Vector2.one, 0.3f, emissive: true);
        var matChecker = Mat("CtChecker", Color.white, Tex("CtCheckerTex", 8, 2, (x, y) => ((x + y) % 2 == 0) ? Palette.CapeTown.Barrier : Palette.ZimBlack, point: true), Vector2.one, 0.3f);
        var matGantry = Mat("CtGantry", Palette.CapeTown.ClockRed, null, Vector2.one, 0.4f);
        var matPod = Mat("CtStartPod", Palette.ZimRed, null, Vector2.one, 0.5f);
        matPod.EnableKeyword("_EMISSION"); matPod.SetColor("_EmissionColor", Palette.ZimRed * 0.6f); matPod.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        // B03 (A023): the Atlantic is the Sunscar/Water shader (F2 scrolling normals, Fresnel sky, shore foam, shallow-to-deep tint)
        var matSea = WaterMat("CtAtlantic", Color.Lerp(Palette.CapeTown.AtlanticDeep, Palette.Shadow, 0.35f), Color.Lerp(Palette.CapeTown.Atlantic, Palette.Hex("#3FA7A0"), 0.38f), Palette.Hex("#CBDCF6"));
        matSea.SetVector("_Shore", new Vector4(CtSeaX, CtSeaZ, CtSeaSouth, 0f));

        var trackRoot = new GameObject("Track").transform;

        // ---------- ground (land with box colliders), quay strip, the Atlantic (no collider) ----------
        {
            var gr = new GameObject("Ground").transform; gr.SetParent(trackRoot);
            void G(string name, float x0, float x1, float z0, float z1, float y, Material m, float tile, bool col)
            {
                var go = VfQuad(name, gr, new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), new Vector2((x1 - x0) / tile, (z1 - z0) / tile), m);
                var mf = go.GetComponent<MeshFilter>().sharedMesh;
                if (mf.normals[0].y < 0) { mf.triangles = mf.triangles.Reverse().ToArray(); mf.RecalculateNormals(); }
                if (!col) return;
                var bc = go.AddComponent<BoxCollider>(); bc.center = new Vector3((x0 + x1) / 2f, y - 0.5f, (z0 + z1) / 2f); bc.size = new Vector3(x1 - x0, 1f, z1 - z0);
                var su = go.AddComponent<Surface>(); su.grip = 0.6f; su.topSpeedFactor = 0.5f; su.extraDrag = 0.6f; su.kicksDust = true;
                su.skidColor = Palette.WithAlpha(Palette.CapeTown.FynbosDry, 0.6f);
            }
            G("Land", CtSeaX, 2600f, -3200f, CtSeaZ, 0f, matGround, 26f, true);
            G("Land South-West", -3200f, CtSeaX, -3200f, CtSeaSouth, 0f, matGround, 26f, true);
            G("Quay", -120f, 640f, 320f, CtSeaZ, 0.008f, matQuayG, 16f, false);   // D10: ≥ 2 cm under the RoadGen surface
            G("Atlantic North", -3200f, 2600f, CtSeaZ, 3200f, CtSeaY, matSea, 1f, false);
            G("Atlantic West", -3200f, CtSeaX, CtSeaSouth, CtSeaZ, CtSeaY, matSea, 1f, false);
            // quay / sea wall faces down to the water (visual only)
            var matSeaWall = Mat("CtSeaWall", Color.Lerp(Palette.CapeTown.SeaWall, Palette.Shadow, 0.25f), null, Vector2.one, 0.15f);   // B03: the 0..1 box UVs smeared the stone texture over 900 m
            Box("Sea Wall North", gr, new Vector3((CtSeaX + 2600f) / 2f, (CtSeaY - 0.6f) / 2f + 0.3f, CtSeaZ + 0.6f), Quaternion.identity, new Vector3(2600f - CtSeaX, Mathf.Abs(CtSeaY) + 1.2f, 1.2f), matSeaWall, false);   // B03: was 3200 wide = 386 m of wall standing in the open sea west of the corner
            Box("Sea Wall West", gr, new Vector3(CtSeaX - 0.6f, (CtSeaY - 0.6f) / 2f + 0.3f, (CtSeaSouth + CtSeaZ) / 2f), Quaternion.identity, new Vector3(1.2f, Mathf.Abs(CtSeaY) + 1.2f, CtSeaZ - CtSeaSouth), matSeaWall, false);
            Box("Sea Wall South-West", gr, new Vector3((-3200f + CtSeaX) / 2f, (CtSeaY - 0.6f) / 2f + 0.3f, CtSeaSouth - 0.6f), Quaternion.identity, new Vector3(3200f + CtSeaX, Mathf.Abs(CtSeaY) + 1.2f, 1.2f), matSeaWall, false);
        }

        // ---------- road (fresh tar / Bo-Kaap cobble), curbs, run-off: D10 RoadGen (cobble = alt slot, yellow left line) ----------
        EnsureDecalFeature();
        {
            var rg = RoadSurface("Ct", center, hw, curb, runL, runR,
                Enumerable.Range(0, n).Select(i => Thick(i, -1)).ToArray(), Enumerable.Range(0, n).Select(i => Thick(i, 1)).ToArray(),
                null, i => CtSectors[sector[i]].cobble, true, trackRoot,
                new[] { matRoad, matLine, matCurb, matRunOff, matRunOff, matCobble, matYellow }, (go, reg) =>
                {
                    var su = go.AddComponent<Surface>();
                    if (reg == RoadGen.Region.Road || reg == RoadGen.Region.RoadAlt) { su.grip = reg == RoadGen.Region.RoadAlt ? 0.97f : 1f; su.topSpeedFactor = 1f; su.extraDrag = 0f; su.kicksDust = false; }
                    else if (reg == RoadGen.Region.CurbL || reg == RoadGen.Region.CurbR) { su.grip = 0.92f; su.topSpeedFactor = 0.97f; su.kicksDust = false; }
                    else { su.grip = 0.95f; su.topSpeedFactor = 1f; su.extraDrag = 0f; su.kicksDust = false; }
                }, dashes: false);
            rgFaceL = rg.faceL; rgFaceR = rg.faceR;
        }
        var wallStats = new Dictionary<CtWall, float>();
        foreach (int side in new[] { -1, 1 })
        {
            int wi = 0;
            foreach (var run in Runs(n, i => (int)WallType(i, side)))
            {
                var type = WallType(run.start, side);
                float h = type == CtWall.Tyre ? 1.2f : type == CtWall.Barrier ? 0.9f : 1.0f;
                float th = type == CtWall.Tyre ? CtTyreThick : CtWallThick;
                Material m = type == CtWall.Stone ? matStone : type == CtWall.Barrier ? matBarrier : matTyre;
                float vt = type == CtWall.Stone ? 3f : type == CtWall.Barrier ? 4f : 0.6f;
                WallV($"Wall {(side < 0 ? "L" : "R")}{wi} {type}", center, tangents, run.start, run.count, i => side * (WallFace(i, side) + th / 2f), h, th, vt, m, trackRoot);
                wallStats[type] = (wallStats.TryGetValue(type, out var acc) ? acc : 0f) + run.count * 2f;
                wi++;
            }
        }
        log.AppendLine("walls: " + string.Join(", ", wallStats.Select(kv => $"{kv.Key} {kv.Value:F0} m")));
        var marks = new GameObject("Road Markings").transform;   // edge lines are RoadGen's paint submesh (left yellow)

        // ---------- checkpoints (11, evenly spaced) ----------
        int IndexAtArc(float s) { int best = 0; float bd = float.MaxValue; for (int i = 0; i < n; i++) { float d = Mathf.Abs(arc[i] - s); d = Mathf.Min(d, L - d); if (d < bd) { bd = d; best = i; } } return best; }
        const int CtCps = 11;
        var cps = new List<Checkpoint>();
        var cpRoot = new GameObject("Checkpoints").transform;
        var cpAt = new List<string>();
        for (int k = 0; k < CtCps; k++)
        {
            int i = k == 0 ? 0 : IndexAtArc(WrapL(arc[0] + k * L / CtCps, L));
            float fl = WallFace(i, -1), fr = WallFace(i, 1);
            float pl = fl + Thick(i, -1) + 1.0f, pr = fr + Thick(i, 1) + 1.0f;
            cps.Add(Gate(k, center[i], tangents[i], k == 0 ? matChecker : matBanner, matPole, cpRoot, pl, pr, fl + fr, (fr - fl) / 2f, true));
            cpAt.Add($"{WrapL(arc[i] - arc[0], L):F0} ({SecName(i)})");
        }
        log.AppendLine($"checkpoints: {cps.Count} at lap metres " + string.Join(", ", cpAt));
        {
            var rot = Quaternion.LookRotation(tangents[0]);
            Vector3 r = Vector3.Cross(Vector3.up, tangents[0]).normalized;
            RoadDecals.Flat("Start Line", cpRoot, center[0] + Vector3.up * 0.05f, tangents[0], new Vector2(hw[0] * 2f, 1.2f), StartLineDecal("Ct", Palette.CapeTown.Barrier, Palette.ZimBlack));
            float pl = WallFace(0, -1) + CtWallThick + 2.2f, pr = WallFace(0, 1) + CtWallThick + 2.2f;
            StartGantryRig("Ct", cpRoot, center[0], tangents[0], pl, pr, matGantry, matPod, "start_atlantic_circuit_2048x330.png", 2);
        }

        // ---------- track path + racing line ----------
        var trackPath = new GameObject("Track Path").AddComponent<TrackPath>();
        trackPath.points = center.ToArray();
        trackPath.halfWidth = Enumerable.Range(0, n).Min(i => hw[i] + curb[i]);
        trackPath.wallOffset = Enumerable.Range(0, n).Min(i => Mathf.Min(WallFace(i, -1), WallFace(i, 1)));
        trackPath.Init();
        var racingLine = new GameObject("Racing Line").AddComponent<RacingLine>();
        racingLine.source = trackPath;
        racingLine.halfWidth = trackPath.halfWidth;
        racingLine.halfWidths = Enumerable.Range(0, n).Select(i => hw[i] + curb[i]).ToArray();
        racingLine.Init();
        int corners15 = 0;
        {   // corners > 15° of heading change, measured over a 40 m window, counted once per peak
            bool inC = false;
            for (int i = 0; i < n; i += 2)
            {
                float a = Vector3.Angle(tangents[(i - 10 + n) % n], tangents[(i + 10) % n]);
                if (!inC && a > 15f) { inC = true; corners15++; } else if (inC && a < 8f) inC = false;
            }
        }
        log.AppendLine($"racing line {racingLine.Length:F0} m, {racingLine.Corners.Length} corners detected (heading > 15°/40 m: {corners15}), half width {trackPath.halfWidth:F1}..{racingLine.halfWidths.Max():F1} m");

        // ---------- grid: 6 slots behind the S/F line, 2 columns, 8 m stagger ----------
        var roster = AIDriverProfile.Roster().OrderByDescending(p => p.cornering).ToArray();
        float[] bias = { -1.2f, 1.0f, -0.6f, 1.4f, 0.4f };
        int playerSlot = GameSession.For(Difficulty.Medium).playerGridSlot;
        var allCars = new List<CarController>(); var racers = new List<Racer>();
        CarController car = null; int ai = 0;
        var gridMarks = new GameObject("Grid Boxes").transform;
        var gridDecal = PlainDecal("CtGridDecal", Palette.CapeTown.Barrier);
        float sf = trackPath.Project(center[0]);
        for (int slot = 0; slot < 6; slot++)
        {
            float d = trackPath.Wrap(sf - (40f + slot * 8f));
            Vector3 fwd = trackPath.TangentAt(d), rr = trackPath.RightAt(d);
            float lat = slot % 2 == 0 ? 3f : -3f;
            Vector3 pos = trackPath.PointAt(d) + rr * lat;
            var rot = Quaternion.LookRotation(fwd);
            RoadDecals.Flat("Grid Mark", gridMarks, pos + fwd * 3.0f + Vector3.up * 0.05f, fwd, new Vector2(2.4f, 0.25f), gridDecal);
            RoadDecals.Flat("Grid Mark", gridMarks, pos + fwd * 2.1f + rr * Mathf.Sign(lat) * 1.2f + Vector3.up * 0.05f, fwd, new Vector2(0.25f, 1.8f), gridDecal);
            if (slot == playerSlot)
            {
                car = BuildCar(pos, fwd, true, Palette.CarPrimary, $"Player Car ({PlayerCar.display})");
                var me = AIDriverProfile.PlayerBrain();
                var pr = car.gameObject.AddComponent<Racer>(); pr.driverName = me.driverName; pr.isPlayer = true;
                pr.number = me.number; pr.code = me.code; pr.team = me.team;
                racers.Add(pr); allCars.Add(car);
                continue;
            }
            var prof = roster[ai];
            var aiCar = BuildCar(pos, fwd, false, prof.paint, $"AI Car #{prof.number} {prof.code} ({prof.team})", CarFor(prof.code));
            var drv = aiCar.gameObject.AddComponent<AIDriver>();
            drv.profile = prof; drv.line = racingLine; drv.laneBias = bias[ai];
            var ar = aiCar.gameObject.AddComponent<Racer>(); ar.driverName = prof.driverName;
            ar.number = prof.number; ar.code = prof.code; ar.team = prof.team;
            racers.Add(ar); allCars.Add(aiCar);
            ai++;
        }
        log.AppendLine($"grid: {ai} AI + player in P{playerSlot + 1}, 40..80 m behind the S/F line");

        // ---------- backdrop + props (merged, no colliders, keep-out asserted) ----------
        CtDress(center, tangents, arc, L, WallFace, Thick, SecName, matStone);

        // ---------- lighting, race ----------
        CtLighting();
        var trackCfg = EnsureTrackConfig(CtConfigPath, "capetown", "Cape Town — Atlantic Circuit", "CapeTown", Mathf.Ceil(L * 3 / 24f / 5f) * 5f, L);
        SetupRace(car, cps, racers, allCars, trackPath, trackCfg, CtPost(), 3200f);
        log.AppendLine($"TrackConfig {CtConfigPath}: aiPace {trackCfg.aiPace}, laps {trackCfg.laps}, par {trackCfg.parSeconds}");

        EditorSceneManager.SaveScene(scene, CtScenePath);
        if (SceneryV2Enabled) log.AppendLine(SceneryV2.Apply("capetown"));   // N2: terrain, re-seated props, ground transitions (before the HD probes)
        if (HDEnabled) log.AppendLine(HDVisuals.Track("capetown")); if (HDEnabled && B11Enabled) { log.AppendLine(HDVisuals.B11("capetown")); }   // B11: ground + surfaces   // D9: HD materials / sky / probes after every rebuild
        if (SceneryV2Enabled) log.AppendLine(SceneryV2.Haze("capetown"));    // N2: per-track haze over the HDRI sky
        if (B13Enabled) log.AppendLine(B13DistanceBoards(CtScenePath));   // B13 (A091): 150/100/50 braking boards
        EnsureBuildScenes(CtScenePath);
        var order = new[] { MenuScenePath, ScenePath, MbScenePath, VfScenePath, CtScenePath };
        EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(x => File.Exists(x.path)).OrderBy(x => { int k = System.Array.IndexOf(order, x.path); return k < 0 ? 99 : k; }).ToArray();
        AssetDatabase.SaveAssets();
        log.AppendLine("build scenes (ordered): " + string.Join(", ", EditorBuildSettings.scenes.Select(x => x.path)));
        log.AppendLine("saved " + CtScenePath);
        return log.ToString();
    }

    static void CtDress(List<Vector3> center, List<Vector3> tan, List<float> arc, float L,
                        System.Func<int, int, float> wallFace, System.Func<int, int, float> thick, System.Func<int, string> sectorName, Material stone)
    {
        int n = center.Count;
        mbGroups = new List<MbGroup>(); mbCounts = new Dictionary<string, Dictionary<string, int>>(); mbM = Matrix4x4.identity;
        var tmpCube = GameObject.CreatePrimitive(PrimitiveType.Cube); mbCube = tmpCube.GetComponent<MeshFilter>().sharedMesh; Object.DestroyImmediate(tmpCube);
        mbCyl = SaveMesh(MbLowCyl(8, false), "CtdCyl"); mbCone = SaveMesh(MbLowCyl(8, true), "CtdCone"); mbSph = SaveMesh(MbLowSphere(8, 6), "CtdSphere"); mbSphS = SaveMesh(MbLowSphere(5, 3), "CtdSphereS");
        var mCyl16 = SaveMesh(MbLowCyl(16, false), "CtdCyl16"); var mCone16 = SaveMesh(MbLowCyl(16, true), "CtdCone16");
        var rng = new System.Random(1652);   // the Cape's first fort
        float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var right = tan.Select(t => Vector3.Cross(Vector3.up, t).normalized).ToArray();
        var grid = new Dictionary<(int, int), List<int>>();
        (int, int) Cell(Vector3 p) => (Mathf.FloorToInt(p.x / 25f), Mathf.FloorToInt(p.z / 25f));
        for (int i = 0; i < n; i++) { var c = Cell(center[i]); if (!grid.TryGetValue(c, out var l)) grid[c] = l = new List<int>(); l.Add(i); }
        float Clear(Vector3 p)
        {
            var c = Cell(p); float best = 999f;
            for (int dx = -2; dx <= 2; dx++) for (int dz = -2; dz <= 2; dz++)
            {
                if (!grid.TryGetValue((c.Item1 + dx, c.Item2 + dz), out var l)) continue;
                foreach (int i in l)
                {
                    Vector3 d = p - center[i]; d.y = 0;
                    int side = Vector3.Dot(d, right[i]) >= 0 ? 1 : -1;
                    float m = d.magnitude - (wallFace(i, side) + thick(i, side));
                    if (m < best) best = m;
                }
            }
            return best;
        }
        int Idx(float s) { int best = 0; float bd = float.MaxValue; for (int i = 0; i < n; i++) { float d = Mathf.Abs(arc[i] - s); d = Mathf.Min(d, L - d); if (d < bd) { bd = d; best = i; } } return best; }
        bool Fits(Vector3 p, float rad, bool sea = false) { for (int k = 0; k < 9; k++) { Vector3 q = k == 8 ? p : p + Quaternion.Euler(0, k * 45f, 0) * Vector3.forward * rad; if (Clear(q) < 1.6f || (!sea && CtInSea(q, 1f))) return false; } return true; }
        var mBark = MbdMat("CtdPineBark", Palette.CapeTown.PineBark, null, 0.05f);
        var mPine = MbdMat("CtdPine", Palette.CapeTown.Pine, null, 0.08f);
        var mFyn = MbdMat("CtdFynbos", Palette.CapeTown.Fynbos, null, 0.05f);
        var mFynD = MbdMat("CtdFynbosDry", Palette.CapeTown.FynbosDry, null, 0.05f);
        var mProtea = MbdMat("CtdProtea", Palette.CapeTown.Protea, null, 0.2f);
        var mWhite = MbdMat("CtdWhite", Palette.CapeTown.Barrier, null, 0.3f);
        var mDark = MbdMat("CtdWindow", Palette.Mbare.Glass, null, 0.6f);
        var mClock = MbdMat("CtdClockRed", Palette.CapeTown.ClockRed, null, 0.2f);
        var mCrane = MbdMat("CtdCrane", Palette.CapeTown.CraneOrange, null, 0.3f);
        var mQuay = MbdMat("CtdQuay", Palette.CapeTown.Quay, null, 0.1f);
        var mGreen = MbdMat("CtdDomeGreen", Palette.CapeTown.BoKaapGreen, null, 0.3f);
        var mBlue = MbdMat("CtdHullBlue", Palette.CapeTown.BoKaapBlue, null, 0.3f);
        Material[] pastel =
        {
            MbdMat("CtdBoKaapPink", Palette.CapeTown.BoKaapPink, null, 0.2f), MbdMat("CtdBoKaapBlue", Palette.CapeTown.BoKaapBlue, null, 0.2f),
            MbdMat("CtdBoKaapGreen", Palette.CapeTown.BoKaapGreen, null, 0.2f), MbdMat("CtdBoKaapYellow", Palette.CapeTown.BoKaapYellow, null, 0.2f),
            MbdMat("CtdBoKaapPurple", Palette.CapeTown.BoKaapPurple, null, 0.2f), MbdMat("CtdBoKaapRed", Palette.CapeTown.BoKaapRed, null, 0.2f),
        };
        var root = new GameObject("Dressing").transform;
        int skipped = 0;

        void Pine(float h)
        {
            var lean = Quaternion.Euler(Rnd(-5, 5), 0, Rnd(-5, 5));
            P(mBark, mbCyl, lean * new Vector3(0, h / 2f, 0), new Vector3(0.6f, h, 0.6f), lean);
            Vector3 top = lean * new Vector3(0, h, 0);
            P(mPine, mbSph, top, new Vector3(h * 0.95f, h * 0.22f, h * 0.95f));
            P(mPine, mbSph, top + new Vector3(Rnd(-1.5f, 1.5f), h * 0.1f, Rnd(-1.5f, 1.5f)), new Vector3(h * 0.6f, h * 0.16f, h * 0.6f));
        }
        void Shrub(float s)
        {
            P(rng.NextDouble() < 0.6 ? mFyn : mFynD, mbSphS, new Vector3(0, s * 0.35f, 0), new Vector3(s, s * 0.8f, s));
            if (rng.NextDouble() < 0.35) P(mProtea, mbSphS, new Vector3(Rnd(-s, s) * 0.3f, s * 0.75f, Rnd(-s, s) * 0.3f), Vector3.one * s * 0.3f);
        }
        bool Put(string sector, string group, string kind, Vector3 p, float rad, bool shadows, System.Action recipe)
        {
            if (!Fits(p, rad)) { skipped++; return false; }
            MbBegin(sector, group, shadows);
            mbM = Matrix4x4.TRS(p, Quaternion.Euler(0, Rnd(0, 360), 0), Vector3.one);
            recipe(); mbM = Matrix4x4.identity; MbCount(sector, kind); return true;
        }
        void Scatter(string sectorLabel, string onlySector, float step, float dMin, float dMax, int sides, System.Action<Vector3, bool> make)
        {
            for (float s = 0; s < L; s += step * Rnd(0.6f, 1.4f))
            {
                int i = Idx(s); if (onlySector != null && sectorName(i) != onlySector) continue;
                foreach (int side in new[] { -1, 1 })
                {
                    if (sides != 0 && side != sides) continue;
                    float d = Rnd(dMin, dMax);
                    Vector3 p = center[i] + right[i] * side * (wallFace(i, side) + thick(i, side) + 1.6f + d) + tan[i] * Rnd(-3f, 3f);
                    make(p, d < 25f);
                }
            }
        }

        // ---------- Bo-Kaap (B07 A047/A048): terraced row houses, 1–2 storeys, flat roofs behind parapets, stucco in Bo-Kaap
        //            pastels, white cornice (F4 moulding) + coping + party-wall pilasters with pedestal caps, F4 doors and sash
        //            windows, raised stoep with a low wall and steps, a pavement of setts. Three rows up the slope: the street row
        //            on both sides of the cobbles, two back rows (these replace the 8 saturated 18 m Mediterranean blocks). ----------
        {
            int nh = 0, nStoep = 0;
            foreach (int side in new[] { -1, 1 })
                for (int row = 0; row < 2; row++)   // street row + one back row (a third row jumbled on the inner bends)
                {
                    Vector3? prevFront = null; int run = 0;
                    for (int i = 0; i < n; i += 3)
                    {
                        if (sectorName(i) != "Bo-Kaap") { prevFront = null; continue; }
                        float off = wallFace(i, side) + thick(i, side) + 3.6f + row * 13.5f;
                        Vector3 front = center[i] + right[i] * side * off;
                        float w = prevFront.HasValue ? Mathf.Clamp(Vector3.Distance(front, prevFront.Value) + 0.35f, 4.6f, 7.2f) : 5.8f;
                        prevFront = front;
                        var face = Quaternion.LookRotation(-right[i] * side);   // local +z faces the street
                        Vector3 pc = front - face * Vector3.forward * 4.5f;
                        bool fp = Fits(pc, w * 0.5f + 0.2f);
                        for (int fx = -1; fx <= 1 && fp; fx++) for (int fz = 0; fz <= 4 && fp; fz++) { Vector3 q = front + face * new Vector3(fx * (w / 2f + 0.1f), 0, 0.2f - fz * 2.3f); if (Clear(q) < 1.75f || CtInSea(q, 1f)) fp = false; }
                        if (!fp) { skipped++; run = 0; continue; }
                        bool stoep = row == 0;
                        bool Reach(float z) { foreach (float sx in new[] { -w / 2f, 0f, w / 2f }) if (Clear(front + face * new Vector3(sx, 0, z)) < 1.62f) return false; return true; }
                        if (stoep && !Reach(1.85f)) stoep = false;
                        bool setts = Reach(stoep ? 1.85f : 1.25f);
                        float h = row == 0 && rng.NextDouble() < 0.28 ? 4.3f : Rnd(7.1f, 7.6f);
                        MbBegin("Bo-Kaap", $"Terraces {(side > 0 ? "R" : "L")}{row}{(i / 72):D2}", row == 0);   // chunks of ~24 houses: frustum-cullable, few draws
                        mbM = Matrix4x4.TRS(front, face, Vector3.one);
                        B7House(w, h, nh * 5 + (side > 0 ? 2 : 0) + row * 3, stoep, rng, row > 0, setts);
                        mbM = Matrix4x4.identity;
                        nh++; run++; if (stoep) nStoep++;
                        MbCount("Bo-Kaap", "terrace house (kit)");
                    }
                }
            log.AppendLine($"B07 Bo-Kaap: {nh} terraced row houses in 2 rows ({nStoep} with stoeps), F4 doors/sash windows/cornice, stucco pastels");
            // B06 (A037): the kramat on the hill above, distant and respectful (out of every crash zone)
            Vector3 kp = new Vector3(640f, 0, 60f);
            if (Fits(kp, 7.5f))
            {
                MbBegin("Bo-Kaap", "Kramat", true);
                B6Kramat(kp, B7Plaster("CtdB7KramatStucco", Palette.Hex("#EEEBE3"), 0.2f, 0.9f), MbdMat("CtdKramatGreen", Palette.Hex("#3F8A55"), null, 0.35f), MbdMat("CtdKramatDoor", Palette.Hex("#2E5E3C"), null, 0.3f), MbdMat("CtdKramatGold", Palette.Hex("#C9A43A"), null, 0.6f), mDark);
                MbCount("Bo-Kaap", "kramat (octagonal shrine, green dome, walled court)");
            }
        }

        // ---------- Waterfront (B06 A038–A043): Victorian clock tower, observation wheel, silo + headhouse, STS lattice cranes over a
        //            feeder ship, the quay edge kit, moored boats on lofted hulls ----------
        log.AppendLine(B06Waterfront(Clear, mWhite, mDark));

        // ---------- Chapman's cliff (B03 A021): one sculpted rock strip per run of samples beyond the right wall — a cut
        //            sandstone face with two ledges, noise-displaced blocks, HD rock PBR (u along the road, v up the face),
        //            a fynbos cap and a back slope. The 83 flat slabs are gone. Boulders (A022) are placed after CtP3 below. ----------
        {
            var valid = new bool[n]; var dep = new float[n]; var offs = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (sectorName(i) != "Chapman's Cliff Road" || center[i].x > -40f || center[i].z > 200f) continue;
                offs[i] = wallFace(i, 1) + thick(i, 1) + 2.6f;
                float dd = 0f;
                for (float o = 0f; o <= 32f; o += 2f) { if (Clear(center[i] + right[i] * (offs[i] + o)) < 2.0f || CtInSea(center[i] + right[i] * (offs[i] + o), 1f)) break; dd = o; }
                dep[i] = dd;
            }
            for (int i = 0; i < n; i++) { float mn = dep[i]; for (int k = -4; k <= 4; k++) { int q = i + k; if (q >= 0 && q < n) mn = Mathf.Min(mn, dep[q] + Mathf.Abs(k) * 1.5f); } valid[i] = mn >= 9f; if (valid[i]) dep[i] = mn; }
            // profile: (offset fraction of depth, height fraction). 0..8 = rock face, 8..10 = fynbos cap, 10..12 = back slope
            const int R = 16;   // rock rows: strata in pairs (riser + ledge), leaning back 0.45 of the depth
            var pfl = new List<float> { 0f }; var phl = new List<float> { -0.06f };
            for (int r = 1; r <= R; r++) { float t = r / (float)R; pfl.Add(0.45f * Mathf.Pow(t, 1.25f)); phl.Add(Mathf.Pow(t, 0.95f)); }
            pfl.AddRange(new[] { 0.57f, 0.72f, 0.86f, 1.00f }); phl.AddRange(new[] { 1.05f, 1.00f, 0.55f, -0.05f });
            float[] pf = pfl.ToArray(), ph = phl.ToArray();
            int J = pf.Length, rockRows = R, runs = 0, cliffVerts = 0, viol = 0; float cliffLen = 0f, hMax = 0f;
            var cv = new List<Vector3>(); var cuv = new List<Vector2>(); var tRock = new List<int>(); var tTop = new List<int>();
            int i0 = 0;
            while (i0 < n)
            {
                if (!valid[i0]) { i0++; continue; }
                int i1 = i0; while (i1 + 1 < n && valid[i1 + 1]) i1++;
                if (i1 - i0 >= 10)
                {
                    runs++; cliffLen += arc[i1] - arc[i0];
                    int v0 = cv.Count;
                    for (int i = i0; i <= i1; i++)
                    {
                        float taper = Mathf.Min(CtSS(0f, 7f, i - i0), CtSS(0f, 7f, i1 - i));
                        float D = Mathf.Min(dep[i], 30f);
                        float hh = (19f + 17f * Mathf.PerlinNoise(arc[i] / 95f, 3.3f)) * Mathf.Lerp(0.12f, 1f, taper) * Mathf.Clamp(D / 16f, 0.55f, 1f);
                        hMax = Mathf.Max(hMax, hh);
                        float vlen = 0f; Vector3 prev = Vector3.zero;
                        for (int j = 0; j < J; j++)
                        {
                            float o = pf[j] * D, y = ph[j] * hh;
                            if (j >= 1 && j <= R + 1)
                            {
                                int st = (j + 1) / 2;
                                o += (Mathf.PerlinNoise(st * 7.31f, arc[i] / 70f) - 0.5f) * 3.4f * Mathf.Lerp(0.2f, 1f, taper) * Mathf.Min(1f, j / 3f);
                                float big = Mathf.PerlinNoise(arc[i] / 11f + 40f, y / 7f) - 0.5f, blk = Mathf.PerlinNoise(arc[i] / 3.6f, y / 2.4f + 9f);
                                o += (big * 5.5f + (Mathf.Round(blk * 3f) / 3f - 0.5f) * 1.8f) * Mathf.Lerp(0.3f, 1f, taper) * Mathf.Min(1f, j / 2f);
                                y += (Mathf.PerlinNoise(arc[i] / 6f, j * 1.7f) - 0.5f) * hh * 0.07f;
                                o = Mathf.Max(o, -0.35f);
                            }
                            Vector3 p = center[i] + right[i] * (offs[i] + o) + Vector3.up * y;
                            if (j > 0) vlen += Vector3.Distance(p, prev); prev = p;
                            cv.Add(p); cuv.Add(new Vector2(arc[i] / 9f, vlen / 9f));
                            if (p.y <= 4.5f && Clear(p) < 1.5f - 0.02f) viol++;
                        }
                    }
                    for (int i = 0; i < i1 - i0; i++) for (int j = 0; j < J - 1; j++)
                    {
                        int a = v0 + i * J + j, b = a + J, c = a + 1, d = b + 1;
                        (j < rockRows ? tRock : tTop).AddRange(new[] { a, b, c, b, d, c });
                    }
                }
                i0 = i1 + 1;
            }
            if (viol > 0) throw new System.Exception($"CapeTown keep-out violated: Chapman's cliff strip ({viol} vertices)");
            if (cv.Count > 0)
            {
                var cm = new Mesh { name = "CtChapmansCliff", indexFormat = cv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                {   // flat-shade the rock (one vertex per triangle corner): faceted blocks and crisp ledges instead of a smooth wall
                    var fv = new List<Vector3>(cv); var fu = new List<Vector2>(cuv); var ft = new List<int>(tRock.Count);
                    foreach (int ix in tRock) { ft.Add(fv.Count); fv.Add(cv[ix]); fu.Add(cuv[ix]); }
                    cv = fv; cuv = fu; tRock = ft;
                }
                cm.indexFormat = cv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                cm.SetVertices(cv); cm.SetUVs(0, cuv); cm.subMeshCount = 2; cm.SetTriangles(tRock, 0); cm.SetTriangles(tTop, 1);
                cm.RecalculateNormals(); cm.RecalculateTangents(); cm.RecalculateBounds();
                cliffVerts = cv.Count;
                // HD rock set, tinted to warm Table Mountain sandstone (same maths as HDVisuals.ApplyBase: tint = palette / albedo mean)
                var mRock = MbdMat("CtdCliffRock", Color.Lerp(Palette.CapeTown.SandstoneWarm, Palette.CapeTown.Granite, 0.35f), null, 0.12f);
                var set = HDVisuals.Sets.First(x => x.name == "basalt_dark_rock");
                var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(HDVisuals.Albedo(set));
                string stats = HDVisuals.TexDir + "/basalt_dark_rock/dark_rock_stats.txt";
                if (alb && File.Exists(stats))
                {
                    var f = File.ReadAllLines(stats)[0].Split(' ').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                    Color lin = mRock.GetColor("_BaseColor").linear;
                    var tint = new Color(Mathf.Min(40f, 0.60f * lin.r / Mathf.Max(1e-4f, f[0])), Mathf.Min(40f, 0.53f * lin.g / Mathf.Max(1e-4f, f[1])), Mathf.Min(40f, 0.45f * lin.b / Mathf.Max(1e-4f, f[2])), 1f);
                    mRock.SetColor("_BaseColor", tint.gamma); mRock.SetTexture("_BaseMap", alb); mRock.SetTextureScale("_BaseMap", new Vector2(1f, 1f));
                    var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(HDVisuals.Normal(set)); var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(HDVisuals.MaskMap(set));
                    if (nor) { mRock.SetTexture("_BumpMap", nor); mRock.SetFloat("_BumpScale", 1.0f); mRock.EnableKeyword("_NORMALMAP"); }
                    if (mask) { mRock.SetTexture("_OcclusionMap", mask); mRock.SetFloat("_OcclusionStrength", 1f); mRock.EnableKeyword("_OCCLUSIONMAP"); }
                    var det = AssetDatabase.LoadAssetAtPath<Texture2D>(HDVisuals.DetailMap(set));
                    if (det) { mRock.SetTexture("_DetailAlbedoMap", det); mRock.SetTextureScale("_DetailAlbedoMap", new Vector2(5f, 5f)); mRock.SetTexture("_DetailNormalMap", nor); mRock.SetFloat("_DetailNormalMapScale", 0.8f); mRock.EnableKeyword("_DETAIL_MULX2"); }
                    EditorUtility.SetDirty(mRock);
                }
                var mTop = MbdMat("CtdCliffTop", Color.white, Tex("CtCliffTopTex", 64, 64, (x, y) => Noise(x, y, Color.Lerp(Palette.CapeTown.Fynbos, Palette.CapeTown.FynbosDry, ((x * 13 + y * 7) % 11) / 11f * 0.6f), 0.14f, 5f, false)), 0.04f);
                mTop.SetTextureScale("_BaseMap", new Vector2(0.5f, 0.5f));
                var croot = new GameObject("Chapman's Cliff").transform; croot.SetParent(root);
                var go = new GameObject("Rock Face"); go.transform.SetParent(croot);
                go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(cm, "CtChapmansCliff");
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { mRock, mTop }; mr.shadowCastingMode = ShadowCastingMode.On;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            }
            MbCount("Chapman's Cliff", "sculpted rock strip", runs);
            log.AppendLine($"Chapman's cliff (B03): {runs} sculpted strips, {cliffLen:F0} m of face, up to {hMax:F0} m high, {cliffVerts} verts, HD rock PBR + fynbos cap, 0 slabs");
        }

        // Phase 3 models (plan §4): umbrella pines (near the road), upper Bo-Kaap blocks, a yacht, kiosks
        var ctP3 = new GameObject("Phase3 Models").transform; ctP3.SetParent(root);
        int ctP3viol = 0, ctPines = 0;
        GameObject CtP3(string key, Vector3 p, float yaw, float sc, string sector, string kind, Color[] paints = null, float below = 3.2f)
        {
            if (!UseModel(key)) return null;
            var go = SceneryAssets.Place(key, p, yaw, sc, ctP3, paints);
            if (!go) return null;
            ctP3viol += SceneryAssets.KeepOutViolations(go, Clear, below);
            MbCount(sector, kind); return go;
        }
        // ---------- granite boulders by the sea (B03 A022): rock models sunk 15–30 %, granite tint, in clusters of 2–4 ----------
        {
            string[] bk = { "boulder_03", "boulder_04", "boulder_05", "boulder_09" };
            Color[] gran = { Palette.CapeTown.Granite, Color.Lerp(Palette.CapeTown.Granite, Palette.CapeTown.Sandstone, 0.5f), Color.Lerp(Palette.CapeTown.Granite, Palette.Shadow, 0.25f) };
            int nb = 0;
            var granMats = new Dictionary<(Material, int), Material>();
            // the pack's albedo is blue-grey (B02 A016): warm copies of its materials give Cape granite (#B8A48C family)
            // B06 (A022 rework): HD granite PBR (grey-brown, albedo <= 0.55, rough, lichen/weathering detail) replaces the pack's
            // painted cream albedo that blew out and read as carved soap; a dark dirt skirt seats each rock
            var granB6 = new[] { B6GraniteMat(0), B6GraniteMat(1), B6GraniteMat(2) };
            var skirtM = MbdMat("CtdBoulderSkirt", Palette.Hex("#5E5646"), null, 0.02f);
            void Granite(GameObject g, int tone)
            {
                foreach (var r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterials = Enumerable.Repeat(granB6[tone], r.sharedMaterials.Length).ToArray();
            }
            for (int k = 0; k < 26 && UseModel("boulder_04"); k++)
            {
                Vector3 c0 = new Vector3(CtSeaX + Rnd(2f, 11f), 0, Rnd(CtSeaSouth + 20f, CtSeaZ - 60f));
                int cnt = 2 + rng.Next(3);
                for (int q = 0; q < cnt; q++)
                {
                    float sz = q == 0 ? Rnd(3.2f, 5.5f) : Rnd(1.4f, 3f);
                    Vector3 p = q == 0 ? c0 : c0 + new Vector3(Rnd(-4.5f, 4.5f), 0, Rnd(-4.5f, 4.5f));
                    if (Clear(p) < sz + 1.8f || CtInSea(p, -0.5f)) { skipped++; continue; }
                    var go = CtP3(bk[rng.Next(4)], p - Vector3.up * sz * Rnd(0.25f, 0.42f) * 0.6f, Rnd(0, 360), sz, "Chapman's Cliff", "granite boulder (model)", new[] { gran[rng.Next(3)] }, 4.5f);
                    if (go)
                    {
                        nb++; Granite(go, rng.Next(3));
                        var ls = go.transform.localScale; go.transform.localScale = Vector3.Scale(ls, new Vector3(Rnd(0.82f, 1f), Rnd(0.62f, 0.95f), Rnd(0.82f, 1f)));   // varied, squatter (shrink only: keep-out holds)
                        var sk = new GameObject("Dirt Skirt"); sk.transform.SetParent(go.transform, false);
                        sk.transform.position = new Vector3(go.transform.position.x, p.y + 0.03f, go.transform.position.z);
                        sk.transform.rotation = Quaternion.identity; sk.transform.localScale = Vector3.one; 
                        var w = go.transform.lossyScale; sk.transform.localScale = new Vector3(sz * 1.2f / w.x, 0.16f / w.y, sz * 1.2f / w.z);
                        sk.AddComponent<MeshFilter>().sharedMesh = mbSph; var skr = sk.AddComponent<MeshRenderer>(); skr.sharedMaterial = skirtM; skr.shadowCastingMode = ShadowCastingMode.Off;
                        GameObjectUtility.SetStaticEditorFlags(sk, StaticEditorFlags.BatchingStatic);
                    }
                }
            }
            log.AppendLine($"granite boulders (B03): {nb} rock models in clusters along the west shore, 0 spheres");
        }
        // ---------- B07 (A044–A046): Cape stone / umbrella pines (N1b models, groups of 1–3 with a hero) and fynbos (lupine mound,
        //            restio, bottlebrush 'protea' accent) — the primitive disc pines and gumdrop shrubs are gone when the models exist ----------
        int realIdx = 0, nPine = 0, nFyn = 0;
        bool havePine = RealismAssets.Any("cape_pine"), haveFyn = RealismAssets.Any("cape_fynbos");
        GameObject CtReal(string role, Vector3 p, string sector, string kind, float cullMin, bool castShadow, float scaleCap = 99f)
        {
            var go = RealismAssets.Place(role, p, 0f, rng, realIdx++, ctP3, scaleCap);
            if (!go) return null;
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);   // no colliders behind walls
            if (SceneryAssets.KeepOutViolations(go, Clear, 3.2f) > 0) { Object.DestroyImmediate(go); skipped++; return null; }
            var lg = go.GetComponent<LODGroup>();
            if (lg && cullMin > 0f) { var ls = lg.GetLODs(); var last = ls[ls.Length - 1]; if (last.screenRelativeTransitionHeight < cullMin) { ls[ls.Length - 1].screenRelativeTransitionHeight = cullMin; lg.SetLODs(ls); } }
            if (!castShadow) foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            MbCount(sector, kind); return go;
        }
        void PineAt(Vector3 p, bool near, float cullMin, string sector, string group, string kind)
        {
            if (!havePine) { float h = Rnd(9f, 15f); Put(sector, group, kind, p, h * 0.5f, near, () => Pine(h)); return; }
            if (!Fits(p, 2.2f)) { skipped++; return; }
            if (CtReal("cape_pine", p, sector, kind + " (model)", cullMin, near && rng.NextDouble() < 0.35) == null) return;   // perf: ~1/3 of the near heroes cast shadows
            nPine++;
            if (near && rng.NextDouble() < 0.5)   // a group: the hero plus 1–2 smaller pines 6–10 m off
                for (int e = 1 + rng.Next(2); e > 0; e--)
                {
                    Vector3 q = p + Quaternion.Euler(0, Rnd(0, 360), 0) * Vector3.forward * Rnd(6f, 10f);
                    if (Fits(q, 2.2f) && CtReal("cape_pine", q, sector, kind + " (model)", cullMin, false, 0.92f) != null) nPine++;
                }
        }
        void FynAt(Vector3 p, string sector, string group, string kind, float sMin, float sMax)
        {
            if (!haveFyn) { float s = Rnd(sMin, sMax); Put(sector, group, kind, p, s * 0.6f, false, () => Shrub(s)); return; }
            int cnt = 2 + rng.Next(3);   // clusters of 2–4 (perf: each model is its own LODGroup)
            for (int c = 0; c < cnt; c++)
            {
                Vector3 q = c == 0 ? p : p + new Vector3(Rnd(-2.6f, 2.6f), 0, Rnd(-2.6f, 2.6f));
                if (!Fits(q, 0.9f)) { skipped++; continue; }
                if (CtReal("cape_fynbos", q, sector, kind + " (model)", 0.035f, false) != null) nFyn++;   // cull ~30 m (draw calls)
            }
        }
        System.Action<Vector3, bool> pine = (p, near) => PineAt(p, near, near ? 0.012f : 0.024f, "Hillside", near ? "Pines" : "Pines Far", "cape pine");
        System.Action<Vector3, bool> fyn = (p, near) => FynAt(p, "Hillside", "Fynbos", "fynbos", 0.8f, 2.2f);
        Scatter("Hillside", "Signal Hill Switchbacks", 17f, 2f, 40f, 0, pine);
        Scatter("Hillside", "Table Mountain Hairpin", 15f, 2f, 40f, 0, pine);
        Scatter("Hillside", "Chapman's Cliff Road", 24f, 0f, 20f, -1, pine);
        Scatter("Hillside", "Waterfront Straight", 32f, 0f, 6f, 1, pine);
        if (haveFyn) Scatter("Hillside", null, 18f, 0f, 25f, 0, fyn); else Scatter("Hillside", null, 3.5f, 0f, 30f, 0, fyn);
        for (int k = 0; k < 220; k++)
        {
            Vector3 p = new Vector3(Rnd(-120f, 480f), 0, Rnd(-300f, 240f));
            if (rng.NextDouble() < 0.4) PineAt(p, false, 0.026f, "Infield", "Pines Infield", "cape pine (infield)");
            else if (!haveFyn || rng.NextDouble() < 0.3) FynAt(p, "Infield", "Fynbos Infield", "fynbos (infield)", 1f, 2.5f);
        }
        for (int k = 0; k < 160; k++)   // south and east hills toward the mountain
        {
            Vector3 p = new Vector3(Rnd(-600f, 1200f), 0, Rnd(-1100f, -480f));
            if (rng.NextDouble() < 0.5) PineAt(p, false, 0.026f, "Infield", "Pines South", "cape pine (south)");
            else if (!haveFyn) { float s = Rnd(1.5f, 3f); Put("Infield", "Fynbos South", "fynbos (south)", p, s * 0.6f, false, () => Shrub(s)); }
        }
        log.AppendLine($"B07 vegetation: {nPine} cape pines (stone/umbrella models), {nFyn} fynbos models; {RealismAssets.Report()}");

        // ---------- backdrop: Table Mountain (sheer sandstone over a maroon band over fynbos slopes) + tablecloth,
        //            Devil's Peak, Lion's Head, Signal Hill ----------
        var backdrop = new GameObject("Backdrop (Table Mountain)").transform; backdrop.SetParent(root);
        {
            Vector3 tm = new Vector3(330f, 0, -2150f);
            void Piece(string name, Mesh mesh, Material m, Vector3 pos, Quaternion rot)
            {
                var go = new GameObject(name); go.transform.SetParent(backdrop); go.transform.SetPositionAndRotation(pos, rot);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            // B03 (A018–A020): sculpted massif (height functions CtTmH / CtDpH / CtLhH / CtShH) with the Sunscar/BackdropRock
            // shader; the tablecloth is a shader cloud sheet (Sunscar/Tablecloth). The CtPrism box, pyramids and 39 spheres are gone.
            var noise = CtNoiseTex();
            Color haze = Palette.Hex("#CBDCF6");   // = SceneryV2 capetown fog
            Material Rock(string name, float cliffBase, float bandAmt, float vegTop, float vegFade, float vegSlope, float tilt, float warm)
            {
                var sh = Shader.Find("Sunscar/BackdropRock"); if (!sh) throw new System.Exception("Sunscar/BackdropRock shader missing");
                var m = new Material(sh) { name = name };
                m.SetTexture("_NoiseTex", noise);
                m.SetColor("_RockA", Color.Lerp(Palette.CapeTown.SandstoneLit, Color.white, 0.12f)); m.SetColor("_RockB", Color.Lerp(Palette.CapeTown.Sandstone, Palette.Shadow, 0.55f));
                m.SetColor("_Warm", Color.Lerp(Palette.CapeTown.SandstoneWarm, Color.white, 1f - warm)); m.SetColor("_Band", Palette.CapeTown.Graafwater);
                m.SetColor("_Veg", Palette.CapeTown.Fynbos); m.SetColor("_VegDark", Color.Lerp(Palette.CapeTown.Fynbos, Palette.Shadow, 0.55f));
                m.SetFloat("_CliffBase", cliffBase); m.SetFloat("_BandH", 46f); m.SetFloat("_BandAmt", bandAmt);
                m.SetFloat("_VegTop", vegTop); m.SetFloat("_VegFade", vegFade); m.SetFloat("_VegSlope", vegSlope); m.SetFloat("_Tilt", tilt);
                m.SetColor("_HazeColor", haze);
                return Save(m, name);
            }
            void Massif(string name, Mesh mesh, Material m, Vector3 pos)
            {
                Piece(name, mesh, m, pos, Quaternion.identity);
                var mr = backdrop.Find(name).GetComponent<MeshRenderer>();
                mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off; mr.receiveShadows = false;
            }
            var rowsTm = new List<float> { -640, -500, -380, -280, -200, -140, -95, -60, -35, -18, -8 };
            rowsTm.AddRange(CtRows(0f, 176f, 4.5f));
            rowsTm.AddRange(new float[] { 186, 200, 218, 240, 268, 302, 344, 396, 458, 530, 612, 700, 790, 870 });
            var tmMesh = CtMassif("CtTableMountain", -2050f, 2050f, 500, CtTmEdge, rowsTm.ToArray(), CtTmH, 10f);
            Massif("Table Mountain", tmMesh, Rock("CtdMassifTable", 392f, 0.42f, 400f, 110f, 0.66f, 0.012f, 0.55f), tm);
            Vector3 dp = tm + new Vector3(1720f, 0, 500f);   // north-east of the table, towards the city (was 150: 77 % fogged)
            Vector3 lh = new Vector3(-1350f, 0, -1500f), shp = new Vector3(-1150f, 0, -900f);
            var peakMat = Rock("CtdMassifPeak", 420f, 0.18f, 360f, 160f, 0.64f, 0.09f, 0.7f);
            var hillMat = Rock("CtdMassifHill", 900f, 0f, 400f, 100f, 0.36f, 0.05f, 0.7f);
            Massif("Devil's Peak", CtMassif("CtDevilsPeak", -800f, 1100f, 128, null, CtRows(-800f, 980f, 15f), CtDpH, 10f), peakMat, dp);
            Massif("Lion's Head", CtMassif("CtLionsHead", -660f, 660f, 122, null, CtRows(-660f, 660f, 11f), CtLhH, 10f), peakMat, lh);
            Massif("Signal Hill", CtMassif("CtSignalHill", -640f, 640f, 72, null, CtRows(-860f, 860f, 20f), CtShH, 10f), hillMat, shp);
            // tablecloth
            {
                var sh = Shader.Find("Sunscar/Tablecloth"); if (!sh) throw new System.Exception("Sunscar/Tablecloth shader missing");
                var cm = new Material(sh) { name = "CtdTableclothSheet" };
                cm.SetTexture("_NoiseTex", noise); cm.SetColor("_Lit", Palette.CapeTown.Tablecloth); cm.SetColor("_Shade", Color.Lerp(Palette.CapeTown.Tablecloth, Palette.Hex("#6F7F96"), 0.62f));
                Save(cm, "CtdTableclothSheet");
                Piece("Tablecloth", CtTableclothMesh("CtTablecloth"), cm, tm, Quaternion.identity);
                var mr = backdrop.Find("Tablecloth").GetComponent<MeshRenderer>();
                mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off; mr.receiveShadows = false;
            }
            MbCount("Backdrop", "sculpted massif meshes", 4); MbCount("Backdrop", "tablecloth cloud sheet", 1);
            log.AppendLine($"backdrop (B03): Table Mountain {tmMesh.vertexCount} verts (3 cliff tiers, talus, end buttresses) at z {tm.z:F0}, Devil's Peak, Lion's Head (crown), Signal Hill, tablecloth sheet (4 shells), 0 primitives");
        }

        // ================= flush: one mesh per group; keep-out assertion per vertex =================
        // ---------- Sketchfab reuse (docs/SCENERY_INTEGRATION_PLAN.md §4.4): harbour market, crowd and minibus taxis on the Waterfront ----------
        var ctModels = new GameObject("Models").transform; ctModels.SetParent(root);
        int ctModelViol = 0;
        {
            string[] seq = { "market_fish", "fruit_stall", "market_fish", "kombi", "market_fish", "fruit_stall", "kombi", "crowd", "crowd" };
            int q = 0;
            for (int i = 0; i < n && q < seq.Length; i += 9)
            {
                if (sectorName(i) != "Waterfront Straight") continue;
                foreach (int side in new[] { -1, 1 })
                {
                    if (q >= seq.Length) break;
                    string key = seq[q];
                    bool crowd = key == "crowd";
                    float extra = crowd ? 1.6f : key == "kombi" ? 2.8f : 3.6f;
                    Vector3 p = center[i] + right[i] * side * (wallFace(i, side) + thick(i, side) + 1.6f + extra);
                    float yaw = Quaternion.LookRotation(-right[i] * side).eulerAngles.y;
                    if (!Fits(p, crowd ? 4.6f : 3.4f)) continue;
                    GameObject go = null;
                    if (crowd) { if (UseModel("crowd_row_front")) { go = SceneryAssets.PlaceCrowd("crowd_row_front", p, yaw, ctModels, q); if (go) { var cr = go.AddComponent<Crowd>(); cr.freq = Rnd(0.6f, 1.4f); cr.phase = Rnd(0f, 1f); cr.amp = 0.05f; } } }
                    else if (key == "kombi") { if (UseModel("kombi")) go = SceneryAssets.PlaceKombi(p, yaw + 90f, ctModels, q % 2 == 0 ? Palette.Mbare.LanePaint : Palette.Mbare.KombiBlue); }
                    else if (UseModel(key)) go = SceneryAssets.Place(key, p, yaw, 1f, ctModels);
                    q++;
                    if (!go) continue;
                    ctModelViol += SceneryAssets.KeepOutViolations(go, Clear, 4.5f);
                    MbCount("Waterfront", crowd ? "spectators (model)" : key + " (model)", crowd ? 6 : 1);
                }
            }
        }
        int renderers = 0, verts = 0, violations = 0; string firstViol = "";
        var sectorRoots = new Dictionary<string, Transform>();
        foreach (var g in mbGroups)
        {
            if (g.parts.Count == 0) continue;
            if (!sectorRoots.TryGetValue(g.sector, out var sr)) { sr = new GameObject(g.sector).transform; sr.SetParent(root); sectorRoots[g.sector] = sr; }
            var mats = g.parts.Keys.ToList();
            var subs = new List<CombineInstance>();
            foreach (var m in mats)
            {
                var sm = new Mesh { indexFormat = IndexFormat.UInt32 };
                sm.CombineMeshes(g.parts[m].ToArray(), true, true);
                subs.Add(new CombineInstance { mesh = sm, transform = Matrix4x4.identity });
            }
            var mesh = new Mesh { name = "Ctd" + g.sector + g.name, indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(subs.ToArray(), false, false);
            foreach (var s in subs) Object.DestroyImmediate(s.mesh);
            mesh.RecalculateBounds();
            foreach (var v in mesh.vertices)
                if (v.y <= 4.5f && (!g.exempt || v.y > CtSeaY)) { float c = Clear(v); if (c < 1.5f - 0.02f) { violations++; if (firstViol == "") firstViol = $"{g.sector}/{g.name} ({v.x:F1},{v.y:F2},{v.z:F1}) clear {c:F2}"; } }
            verts += mesh.vertexCount;
            var go = new GameObject(g.name); go.transform.SetParent(sr);
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, ("Ctd" + g.sector + g.name).Replace(" ", "").Replace("/", "").Replace("(", "").Replace(")", "").Replace("'", "").Replace("-", ""));
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats.ToArray();
            mr.shadowCastingMode = g.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            renderers++;
        }
        foreach (var kv in mbCounts) log.AppendLine($"dressing {kv.Key}: " + string.Join(", ", kv.Value.Select(x => $"{x.Value} {x.Key}")));
        int matCount = mbGroups.SelectMany(g => g.parts.Keys).Distinct().Count();
        log.AppendLine($"dressing totals: {renderers} merged renderers + 4 massif meshes + tablecloth sheet, {verts} verts, {matCount} materials, {skipped} placements skipped (keep-out / sea), 0 colliders");
        {
            // upper Bo-Kaap: 6-storey kit blocks behind the 2-storey terraces, Bo-Kaap pastels (the terraces stay ProBuilder/primitive)
            Color[] bk = { Palette.CapeTown.BoKaapPink, Palette.CapeTown.BoKaapBlue, Palette.CapeTown.BoKaapGreen, Palette.CapeTown.BoKaapYellow, Palette.CapeTown.BoKaapPurple, Palette.CapeTown.BoKaapRed };
            int nb = 0; var placedBk = new List<Vector3>();
            for (int i = 0; i < n && nb < 8 && false; i += 6)   // B07 (A048): the 18 m kit blocks are replaced by the terrace back rows
            {
                if (sectorName(i) != "Bo-Kaap") continue;
                foreach (int side in new[] { -1, 1 })
                {
                    if (nb >= 8) break;
                    Vector3 p = center[i] + right[i] * side * (wallFace(i, side) + thick(i, side) + 2.2f + 9f + 3f + 8f);
                    if (!Fits(p, 11f) || placedBk.Any(q => (q - p).magnitude < 24f)) continue;
                    float yaw = Quaternion.LookRotation(-right[i] * side).eulerAngles.y;
                    placedBk.Add(p);
                    if (CtP3("bokaap_block", p, yaw, 1f, "Bo-Kaap", "upper Bo-Kaap block (model)", new[] { bk[nb % 6], bk[(nb + 3) % 6], Palette.CapeTown.Barrier }, 4.5f) != null) nb++;
                }
            }
            // a superyacht moored off the quay with the boats (one only: 70.8k tris)
            {
                Vector3 yp = B6YachtPos;   // B06 (A043): moored alongside the quay (lines to the bollards are drawn in B06Waterfront)
                if (Fits(new Vector3(yp.x, 0, yp.z), 6f, true)) CtP3("yacht", yp, 90f, 1f, "Waterfront", "yacht (model)", null, 4.5f);
            }
            // two painted kiosks at the Waterfront food stalls
            int nk = 0;
            for (int i = 0; i < n && nk < 2; i += 13)
            {
                if (sectorName(i) != "Waterfront Straight") continue;
                Vector3 p = center[i] + right[i] * (wallFace(i, 1) + thick(i, 1) + 1.6f + 9f);
                if (!Fits(p, 3.2f)) continue;
                float yaw = Quaternion.LookRotation(-right[i]).eulerAngles.y;
                if (CtP3("kiosk_painted", p, yaw, 1f, "Waterfront", "kiosk (model)", new[] { nk == 0 ? Palette.CapeTown.BoKaapBlue : Palette.CapeTown.BoKaapYellow }, 4.5f) != null) nk++;
            }
            ctModelViol += ctP3viol;
            log.AppendLine($"phase 3: {ctPines} umbrella pines, {nb} upper Bo-Kaap blocks, {ctP3.childCount} models in all, keep-out {ctP3viol} violations");
        }
        if (ctModelViol > 0) { violations += ctModelViol; if (firstViol == "") firstViol = "Sketchfab models"; }
        log.AppendLine($"scenery models: {ctModels.childCount} placed, keep-out {ctModelViol} violations");
        bool ok = violations == 0;
        log.AppendLine($"keep-out assertion {(ok ? "PASSED" : "FAILED")}: prop vertices below 4.5 m > 1.5 m beyond the local outer wall face ({violations} violations{(ok ? "" : ", first " + firstViol)})");
        if (!ok) throw new System.Exception("CapeTown keep-out violated: " + firstViol);
    }

    // ================= B06 (A037–A043): Cape Town waterfront + Bo-Kaap landmarks =================
    // Fictional names only (TERRAIN_RESEARCH): a Victorian "Harbour Clock" after ArtRefs va_waterfront_clocktower.jpg (cream
    // plinth, red body with white trims and gabled window hoods, iron balcony, hipped slate roof, clock lantern with 4 F8 faces,
    // spire + vane); the "Atlantic Wheel" (truss rims, cable spokes, 30 hanging cabins between the rims, A-frame legs, boarding
    // deck); a grain-elevator silo bank + headhouse with pillowed glass; STS container cranes with lattice booms over a moored
    // feeder ship; the quay edge (coping, timber fenders, bollards, ladders); moored boats from a lofted hull; the kramat.
    static Mesh b6Pyr, b6Quad;
    static readonly Vector3 B6YachtPos = new Vector3(200f, CtSeaY - 1.2f, CtSeaZ + 6.5f);
    static readonly Dictionary<string, (Mesh hull, Mesh deck)> b6Hulls = new Dictionary<string, (Mesh, Mesh)>();
    static Quaternion B6Dir(Vector3 d) => Mathf.Abs(d.normalized.y) > 0.98f ? Quaternion.LookRotation(d, Vector3.forward) : Quaternion.LookRotation(d);
    static void B6Beam(Material m, Vector3 a, Vector3 b, float w, float h) { var d = b - a; if (d.sqrMagnitude < 1e-6f) return; P(m, mbCube, (a + b) * 0.5f, new Vector3(w, h, d.magnitude), B6Dir(d)); }
    static void B6Tube(Material m, Vector3 a, Vector3 b, float dia, Mesh cyl = null) { var d = b - a; if (d.sqrMagnitude < 1e-6f) return; P(m, cyl ?? mbCyl, (a + b) * 0.5f, new Vector3(dia, d.magnitude, dia), Quaternion.FromToRotation(Vector3.up, d)); }
    // a box lattice girder a→b: 4 chords, battens at every bay, Warren diagonals on all 4 faces
    static void B6Truss(Material m, Vector3 a, Vector3 b, Vector3 up, float h, float w, int bays, float chord, float lace)
    {
        Vector3 dir = (b - a).normalized, side = Vector3.Cross(up, dir).normalized; up = Vector3.Cross(dir, side).normalized;
        Vector3[] c = { -side * w / 2, side * w / 2, side * w / 2 + up * h, -side * w / 2 + up * h };
        for (int k = 0; k < 4; k++) B6Beam(m, a + c[k], b + c[k], chord, chord);
        for (int i = 0; i <= bays; i++)
        {
            Vector3 p = Vector3.Lerp(a, b, i / (float)bays), q = Vector3.Lerp(a, b, (i + 1) / (float)bays);
            for (int k = 0; k < 4; k++)
            {
                B6Beam(m, p + c[k], p + c[(k + 1) % 4], lace, lace);
                if (i < bays) { if (i % 2 == 0) B6Beam(m, p + c[k], q + c[(k + 1) % 4], lace, lace); else B6Beam(m, p + c[(k + 1) % 4], q + c[k], lace, lace); }
            }
        }
    }
    static bool B6Ok(System.Func<Vector3, float> clear, Vector3 p, float rad, float need = 1.6f)
    {
        for (int k = 0; k < 9; k++) { Vector3 q = k == 8 ? p : p + Quaternion.Euler(0, k * 45f, 0) * Vector3.forward * rad; if (clear(q) < need) return false; }
        return true;
    }
    // lofted hull (local: z forward, y up, waterline y = 0): stations stern→bow, 7-point section deck edge → chine → keel
    static (Mesh hull, Mesh deck) B6Hull(float len, float beam, float depth, float free)
    {
        string key = $"{len:F1}_{beam:F1}_{depth:F1}_{free:F1}";
        if (b6Hulls.TryGetValue(key, out var e)) return e;
        const int S = 16; var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
        var dv = new List<Vector3>(); var dt = new List<int>();
        Vector3[] Sec(int s)
        {
            float tt = s / (float)S, z = -len / 2f + tt * len;
            float half = beam / 2f * (tt < 0.55f ? Mathf.Lerp(0.86f, 1f, Mathf.SmoothStep(0, 1, tt / 0.55f)) : Mathf.Max(0.015f, Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((tt - 0.55f) / 0.45f, 2f)))));
            float sh = free * (1f + 0.22f * tt * tt), keel = -depth * (tt > 0.8f ? Mathf.Lerp(1f, 0.15f, (tt - 0.8f) / 0.2f) : 1f);
            float rake = tt > 0.8f ? (tt - 0.8f) / 0.2f : 0f;   // the bow stem rakes forward with height
            Vector3 Pt(float x, float y) => new Vector3(x, y, z + rake * (y - keel) * 0.35f);
            return new[] { Pt(-half, sh), Pt(-half * 0.99f, 0f), Pt(-half * 0.8f, keel * 0.6f), Pt(0f, keel), Pt(half * 0.8f, keel * 0.6f), Pt(half * 0.99f, 0f), Pt(half, sh) };
        }
        var secs = Enumerable.Range(0, S + 1).Select(Sec).ToArray();
        for (int s = 0; s <= S; s++) for (int j = 0; j < 7; j++) { v.Add(secs[s][j]); uv.Add(new Vector2(s / (float)S, j / 6f)); }
        for (int s = 0; s < S; s++) for (int j = 0; j < 6; j++) { int a = s * 7 + j, b = a + 7; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
        int tc = v.Count; v.Add(new Vector3(0, free * 0.4f, -len / 2f)); uv.Add(Vector2.zero);   // transom
        int tr = v.Count; for (int j = 0; j < 7; j++) { v.Add(secs[0][j]); uv.Add(Vector2.zero); }
        for (int j = 0; j < 6; j++) t.AddRange(new[] { tc, tr + j + 1, tr + j });
        var hull = new Mesh { name = "CtdHull" + key }; hull.SetVertices(v); hull.SetUVs(0, uv); hull.SetTriangles(t, 0);
        hull.RecalculateNormals(); hull.RecalculateBounds();
        // fix winding if the normals point inward (mid-ship section: port deck-edge normal must point -x)
        if (hull.normals[(S / 2) * 7 + 1].x > 0f) { for (int i = 0; i < t.Count; i += 3) { int q = t[i]; t[i] = t[i + 1]; t[i + 1] = q; } hull.SetTriangles(t, 0); hull.RecalculateNormals(); }
        for (int s = 0; s <= S; s++) { dv.Add(secs[s][0] + Vector3.down * 0.05f); dv.Add(secs[s][6] + Vector3.down * 0.05f); }
        for (int s = 0; s < S; s++) { int a = s * 2; dt.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 }); }
        var deck = new Mesh { name = "CtdDeck" + key }; deck.SetVertices(dv); deck.SetUVs(0, dv.Select(p => new Vector2(p.x / 2f, p.z / 2f)).ToList()); deck.SetTriangles(dt, 0);
        deck.RecalculateNormals(); if (deck.normals[0].y < 0f) { for (int i = 0; i < dt.Count; i += 3) { int q = dt[i]; dt[i] = dt[i + 1]; dt[i + 1] = q; } deck.SetTriangles(dt, 0); deck.RecalculateNormals(); }
        deck.RecalculateBounds();
        e = (SaveMesh(hull, "CtdHull" + b6Hulls.Count), SaveMesh(deck, "CtdDeck" + b6Hulls.Count));
        b6Hulls[key] = e; return e;
    }

    // ---------- the Victorian clock tower (A038) ----------
    static void B6ClockTower(Vector3 at, float yaw, Material red, Material redDk, Material trim, Material slate, Material iron, Material glass, Material face, Material door, Mesh cyl16)
    {
        mbM = Matrix4x4.TRS(at, Quaternion.Euler(0, yaw, 0), Vector3.one);
        P(trim, mbCube, new Vector3(0, 0.2f, 0), new Vector3(7.7f, 0.4f, 7.7f));                // base course
        P(trim, mbCube, new Vector3(0, 1.8f, 0), new Vector3(7.2f, 3.2f, 7.2f));                // cream stucco plinth
        for (int k = 1; k <= 3; k++) P(redDk, mbCube, new Vector3(0, 0.4f + k * 0.78f, 0), new Vector3(7.24f, 0.05f, 7.24f));   // rusticated joints
        P(red, mbCube, new Vector3(0, 8.7f, 0), new Vector3(6.6f, 10.6f, 6.6f));               // red body 3.4 → 14.0
        foreach (float cx in new[] { -3.2f, 3.2f }) foreach (float cz in new[] { -3.2f, 3.2f }) P(redDk, mbCube, new Vector3(cx, 8.7f, cz), new Vector3(0.9f, 10.6f, 0.9f));
        P(trim, mbCube, new Vector3(0, 3.5f, 0), new Vector3(7.0f, 0.35f, 7.0f));
        P(trim, mbCube, new Vector3(0, 12.95f, 0), new Vector3(6.95f, 0.22f, 6.95f));
        P(trim, mbCube, new Vector3(0, 13.5f, 0), new Vector3(6.75f, 0.7f, 6.75f));              // frieze
        P(trim, mbCube, new Vector3(0, 14.05f, 0), new Vector3(7.5f, 0.4f, 7.5f));               // cornice
        P(trim, mbCube, new Vector3(0, 14.4f, 0), new Vector3(7.9f, 0.3f, 7.9f));
        for (int r = 0; r < 4; r++)
        {
            var q = Quaternion.Euler(0, r * 90f, 0); Vector3 F(float x, float y, float z) => q * new Vector3(x, y, z);
            // dentils under the cornice
            for (float x = -3.3f; x <= 3.31f; x += 0.55f) P(trim, mbCube, F(x, 13.8f, 3.42f), new Vector3(0.22f, 0.22f, 0.25f), q);
            // ground floor: arched doorway + two small arched windows
            P(door, mbCube, F(0, 1.35f, 3.6f), new Vector3(1.6f, 2.7f, 0.1f), q);
            P(door, cyl16, F(0, 2.7f, 3.6f), new Vector3(1.6f, 0.1f, 1.6f), q * Quaternion.Euler(90f, 0, 0));
            foreach (float jx in new[] { -0.95f, 0.95f }) P(trim, mbCube, F(jx, 1.4f, 3.66f), new Vector3(0.3f, 2.8f, 0.14f), q);
            for (int k = 0; k <= 6; k++) { float a = Mathf.PI * k / 6f; P(trim, mbCube, F(Mathf.Cos(a) * 0.95f, 2.75f + Mathf.Sin(a) * 0.95f, 3.66f), new Vector3(0.36f, 0.3f, 0.14f), q * Quaternion.Euler(0, 0, a * Mathf.Rad2Deg + 90f)); }
            foreach (float wx in new[] { -2.4f, 2.4f })
            {
                P(glass, mbCube, F(wx, 1.7f, 3.61f), new Vector3(0.8f, 1.5f, 0.06f), q);
                P(glass, cyl16, F(wx, 2.45f, 3.61f), new Vector3(0.8f, 0.06f, 0.8f), q * Quaternion.Euler(90f, 0, 0));
                P(trim, mbCube, F(wx, 0.9f, 3.68f), new Vector3(1.1f, 0.15f, 0.2f), q);
            }
            // tall arched windows with gabled hoods: 3 below the balcony, 2 above
            void Win(float wx, float y0, float w, float h)
            {
                P(glass, mbCube, F(wx, y0 + h / 2f, 3.32f), new Vector3(w, h, 0.08f), q);
                P(glass, cyl16, F(wx, y0 + h, 3.32f), new Vector3(w, 0.08f, w), q * Quaternion.Euler(90f, 0, 0));
                P(trim, mbCube, F(wx, y0 + h / 2f + 0.1f, 3.37f), new Vector3(0.07f, h + w * 0.4f, 0.05f), q);           // mullion
                P(trim, mbCube, F(wx, y0 + h * 0.62f, 3.37f), new Vector3(w, 0.07f, 0.05f), q);                          // transom
                P(trim, mbCube, F(wx, y0 - 0.1f, 3.42f), new Vector3(w + 0.4f, 0.18f, 0.3f), q);                         // sill
                foreach (float s in new[] { -1f, 1f }) P(trim, mbCube, F(wx + s * (w / 2f + 0.08f), y0 + h / 2f, 3.38f), new Vector3(0.16f, h, 0.14f), q);
                Vector3 l = F(wx - w / 2f - 0.35f, y0 + h + 0.25f, 3.42f), tip = F(wx, y0 + h + w * 0.5f + 0.7f, 3.42f), rr = F(wx + w / 2f + 0.35f, y0 + h + 0.25f, 3.42f);
                B6Beam(trim, l, tip, 0.18f, 0.2f); B6Beam(trim, tip, rr, 0.18f, 0.2f);
                P(redDk, mbCube, F(wx, y0 + h + 0.32f, 3.34f), new Vector3(w + 0.6f, 0.14f, 0.1f), q);
            }
            foreach (float wx in new[] { -1.8f, 0f, 1.8f }) Win(wx, 4.3f, 0.95f, 2.7f);
            foreach (float wx in new[] { -1.35f, 1.35f }) Win(wx, 9.4f, 1.1f, 2.3f);
            // balcony brackets + iron railing
            foreach (float bx in new[] { -2.6f, -0.9f, 0.9f, 2.6f }) B6Beam(iron, F(bx, 7.6f, 3.3f), F(bx, 8.6f, 4.35f), 0.1f, 0.14f);
            for (float x = -4.4f; x < 4.4f; x += 0.55f)
            {
                P(iron, mbCube, F(x, 9.4f, 4.4f), new Vector3(0.05f, 1.1f, 0.05f), q);
                B6Beam(iron, F(x, 9.0f, 4.4f), F(x + 0.55f, 9.8f, 4.4f), 0.025f, 0.025f);
                B6Beam(iron, F(x + 0.55f, 9.0f, 4.4f), F(x, 9.8f, 4.4f), 0.025f, 0.025f);
            }
            P(iron, mbCube, F(0, 9.95f, 4.4f), new Vector3(8.9f, 0.08f, 0.1f), q);
            P(iron, mbCube, F(0, 8.95f, 4.4f), new Vector3(8.9f, 0.06f, 0.06f), q);
            // lantern: clock face in a white bezel under a small gable
            P(trim, cyl16, F(0, 19.2f, 1.72f), new Vector3(2.75f, 0.14f, 2.75f), q * Quaternion.Euler(90f, 0, 0));
            P(face, b6Quad, F(0, 19.2f, 1.8f), new Vector3(2.5f, 2.5f, 1f), q * Quaternion.Euler(0, 180f, 0));
            B6Beam(trim, F(-1.85f, 21.3f, 1.8f), F(0, 22.5f, 1.8f), 0.16f, 0.18f); B6Beam(trim, F(0, 22.5f, 1.8f), F(1.85f, 21.3f, 1.8f), 0.16f, 0.18f);
            P(trim, mbCube, F(0, 17.3f, 1.78f), new Vector3(3.4f, 0.25f, 0.12f), q);
        }
        P(slate, b6Pyr, new Vector3(0, 14.55f, 0), new Vector3(11.2f, 3.6f, 11.2f), Quaternion.Euler(0, 45f, 0));     // hipped slate roof
        foreach (float cx in new[] { -1f, 1f }) foreach (float cz in new[] { -1f, 1f })
        {
            B6Beam(iron, new Vector3(cx * 3.95f, 14.6f, cz * 3.95f), new Vector3(0, 18.1f, 0), 0.14f, 0.14f);             // lead hip rolls
            B6Tube(iron, new Vector3(cx * 3.7f, 14.5f, cz * 3.7f), new Vector3(cx * 3.7f, 16.2f, cz * 3.7f), 0.12f);       // corner finials
            P(iron, mbSph, new Vector3(cx * 3.7f, 16.25f, cz * 3.7f), Vector3.one * 0.3f);
            P(trim, mbCube, new Vector3(cx * 1.6f, 19.2f, cz * 1.6f), new Vector3(0.32f, 4.2f, 0.32f));                    // lantern corner posts
        }
        P(red, mbCube, new Vector3(0, 19.1f, 0), new Vector3(3.4f, 4.2f, 3.4f));
        P(trim, mbCube, new Vector3(0, 17.1f, 0), new Vector3(3.8f, 0.3f, 3.8f));
        P(trim, mbCube, new Vector3(0, 21.3f, 0), new Vector3(4.4f, 0.22f, 4.4f));
        P(slate, b6Pyr, new Vector3(0, 21.4f, 0), new Vector3(6.0f, 3.1f, 6.0f), Quaternion.Euler(0, 45f, 0));
        B6Tube(iron, new Vector3(0, 24.2f, 0), new Vector3(0, 27.6f, 0), 0.14f);
        P(iron, mbSph, new Vector3(0, 25.0f, 0), Vector3.one * 0.42f);
        B6Beam(iron, new Vector3(-0.7f, 26.5f, 0), new Vector3(0.7f, 26.5f, 0), 0.05f, 0.05f);
        B6Beam(iron, new Vector3(0, 26.5f, -0.7f), new Vector3(0, 26.5f, 0.7f), 0.05f, 0.05f);
        B6Beam(iron, new Vector3(-0.7f, 27.1f, 0), new Vector3(0.6f, 27.1f, 0), 0.04f, 0.06f);
        P(iron, mbCube, new Vector3(-0.55f, 27.1f, 0), new Vector3(0.35f, 0.3f, 0.03f));
        mbM = Matrix4x4.identity;
    }

    // ---------- the observation wheel (A039) ----------
    static void B6Wheel(Vector3 hub, float yaw, Material white, Material steel, Material glass, Material cabin, Material conc, Material roof, Mesh cyl16)
    {
        mbM = Matrix4x4.TRS(hub, Quaternion.Euler(0, yaw, 0), Vector3.one);
        float R = 20f, Ri = 18.5f, Rp = 19.25f, zr = 1.9f, H = hub.y; const int N = 60;
        Vector3 Ring(float r, int k, float z) { float a = k * Mathf.PI * 2f / N; return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z); }
        foreach (float s in new[] { -1f, 1f })
        {
            float z = s * zr;
            for (int k = 0; k < N; k++)
            {
                B6Tube(white, Ring(R, k, z), Ring(R, k + 1, z), 0.4f);
                B6Tube(white, Ring(Ri, k, z), Ring(Ri, k + 1, z), 0.3f);
                B6Tube(white, Ring(R, k, z), Ring(Ri, k, z), 0.16f);
                if (k % 2 == 0) B6Tube(white, Ring(R, k, z), Ring(Ri, k + 1, z), 0.12f); else B6Tube(white, Ring(Ri, k, z), Ring(R, k + 1, z), 0.12f);
                // tangent cable spokes from the hub flange to the inner ring
                float a = k * Mathf.PI * 2f / N + (k % 2 == 0 ? 0.32f : -0.32f);
                B6Tube(steel, new Vector3(Mathf.Cos(a) * 1.4f, Mathf.Sin(a) * 1.4f, s * 2.7f), Ring(Ri, k, z), 0.07f);
                if (k % 2 == 1) B6Tube(white, Ring(R, k, -zr), Ring(R, k, zr), 0.18f);   // cross ties between the rims
            }
        }
        B6Tube(steel, new Vector3(0, 0, -3.3f), new Vector3(0, 0, 3.3f), 1.8f, cyl16);
        foreach (float s in new[] { -1f, 1f }) B6Tube(white, new Vector3(0, 0, s * 2.55f), new Vector3(0, 0, s * 2.85f), 3.1f, cyl16);
        // 30 cabins hanging between the rims (static: upright at every station)
        for (int k = 0; k < N; k += 2)
        {
            Vector3 pv = Ring(Rp, k, 0f), c = pv + Vector3.down * 1.85f;
            B6Tube(steel, pv + Vector3.back * zr, pv + Vector3.forward * zr, 0.14f);
            B6Tube(steel, pv, c + Vector3.up * 0.9f, 0.12f);
            P(cabin, cyl16, c + Vector3.down * 0.62f, new Vector3(2.1f, 0.62f, 2.1f));
            P(glass, cyl16, c + Vector3.up * 0.14f, new Vector3(2.04f, 0.9f, 2.04f));
            P(cabin, mbSph, c + Vector3.up * 0.6f, new Vector3(2.12f, 0.75f, 2.12f));
            P(cabin, cyl16, c + Vector3.down * 0.98f, new Vector3(1.6f, 0.14f, 1.6f));
            for (int m = 0; m < 6; m++) { float a = m * Mathf.PI / 3f; P(cabin, mbCube, c + new Vector3(Mathf.Cos(a) * 1.02f, 0.14f, Mathf.Sin(a) * 1.02f), new Vector3(0.07f, 0.9f, 0.07f)); }
        }
        // two A-frames (one each side of the wheel) + cross bracing, concrete feet, boarding deck + ticket kiosk
        Vector3 Leg(float sx, float sz, float t) => Vector3.Lerp(new Vector3(sx * 11f, -H, sz * 6.6f), new Vector3(0, 0, sz * 3.1f), t);
        foreach (float sz in new[] { -1f, 1f })
        {
            foreach (float sx in new[] { -1f, 1f }) { B6Tube(white, Leg(sx, sz, 0f), Leg(sx, sz, 1f), 1.05f, cyl16); P(conc, mbCube, Leg(sx, sz, 0f) + Vector3.up * 0.5f, new Vector3(2.6f, 1.0f, 2.6f)); }
            B6Tube(white, Leg(-1, sz, 0.45f), Leg(1, sz, 0.45f), 0.55f);
            B6Tube(white, Leg(-1, sz, 0.45f), Leg(1, sz, 0.08f), 0.3f); B6Tube(white, Leg(1, sz, 0.45f), Leg(-1, sz, 0.08f), 0.3f);
        }
        foreach (float sx in new[] { -1f, 1f })
        {
            B6Tube(white, Leg(sx, -1, 0.15f), Leg(sx, 1, 0.55f), 0.3f); B6Tube(white, Leg(sx, 1, 0.15f), Leg(sx, -1, 0.55f), 0.3f);
            B6Tube(white, Leg(sx, -1, 0.55f), Leg(sx, 1, 0.55f), 0.35f);
        }
        P(conc, mbCube, new Vector3(0, -H + 0.5f, 0), new Vector3(15f, 1.0f, 7.5f));
        for (int k = 0; k < 3; k++) P(conc, mbCube, new Vector3(0, -H + 0.17f + k * 0.33f, -3.75f - 0.9f + k * 0.3f), new Vector3(5f, 0.33f, 0.6f));
        for (float x = -7.4f; x <= 7.41f; x += 1.0f) foreach (float z in new[] { -3.7f, 3.7f }) if (Mathf.Abs(x) > 2.6f || z > 0) P(steel, mbCube, new Vector3(x, -H + 1.5f, z), new Vector3(0.05f, 1.0f, 0.05f));
        foreach (float z in new[] { -3.7f, 3.7f }) P(steel, mbCube, new Vector3(0, -H + 2.0f, z), new Vector3(14.9f, 0.06f, 0.06f));
        P(white, mbCube, new Vector3(12.5f, -H + 1.4f, -1f), new Vector3(4f, 2.8f, 3f));
        P(glass, mbCube, new Vector3(12.5f, -H + 1.7f, -2.52f), new Vector3(3.2f, 1.1f, 0.06f));
        P(roof, mbCube, new Vector3(12.5f, -H + 2.95f, -1.2f), new Vector3(4.6f, 0.25f, 3.8f));
        mbM = Matrix4x4.identity;
    }

    // ---------- grain silo bank + headhouse (A040) ----------
    static void B6Silo(Vector3 at, Material conc, Material concDk, Material glass, Material frame, Mesh cyl16)
    {
        mbM = Matrix4x4.TRS(at, Quaternion.identity, Vector3.one);
        P(concDk, mbCube, new Vector3(4f, 0.6f, 0), new Vector3(46f, 1.2f, 18f));                      // plinth
        P(conc, mbCube, new Vector3(-0.0f, 16.5f, 0), new Vector3(28f, 33f, 12f));                     // core behind the tubes
        for (int i = 0; i < 6; i++) for (int j = 0; j < 3; j++)
        {
            Vector3 c = new Vector3(-12.5f + i * 5f, 0, -5f + j * 5f);
            P(conc, cyl16, c + Vector3.up * 17f, new Vector3(5.3f, 32f, 5.3f));
            foreach (float y in new[] { 11f, 22f }) P(concDk, cyl16, c + Vector3.up * y, new Vector3(5.36f, 0.18f, 5.36f));
        }
        P(glass, mbCube, new Vector3(0, 2.6f, -7.75f), new Vector3(28f, 3.6f, 0.2f));                  // street-level glazing
        P(conc, mbCube, new Vector3(0, 35.5f, 0), new Vector3(31f, 5f, 16.5f));                        // top gallery
        P(concDk, mbCube, new Vector3(0, 38.1f, 0), new Vector3(31.4f, 0.4f, 16.9f));
        // headhouse tower with the pillowed (faceted, bulging) glass of the upper floors
        P(conc, mbCube, new Vector3(21f, 28.5f, 0), new Vector3(12f, 57f, 14f));
        P(conc, mbCube, new Vector3(21f, 59.5f, 1.5f), new Vector3(8f, 5f, 9f));
        P(concDk, mbCube, new Vector3(21f, 57.15f, 0), new Vector3(12.4f, 0.4f, 14.4f));
        void Pillow(Vector3 c, Vector3 outward, float s)
        {
            P(frame, mbCube, c, outward.x != 0 ? new Vector3(0.12f, s + 0.3f, s + 0.3f) : new Vector3(s + 0.3f, s + 0.3f, 0.12f));
            P(glass, b6Pyr, c + outward * 0.06f, new Vector3(s * 1.414f, 0.55f, s * 1.414f), Quaternion.FromToRotation(Vector3.up, outward) * Quaternion.Euler(0, 45f, 0));
        }
        for (int f = 0; f < 5; f++)
        {
            float y = 37.5f + f * 4f;
            for (int k = 0; k < 3; k++) { Pillow(new Vector3(21f - 3.6f + k * 3.6f, y, -7.02f), Vector3.back, 3.0f); Pillow(new Vector3(21f - 3.6f + k * 3.6f, y, 7.02f), Vector3.forward, 3.0f); }
            for (int k = 0; k < 3; k++) Pillow(new Vector3(27.02f, y, -4.2f + k * 4.2f), Vector3.right, 3.0f);
        }
        for (int k = 0; k < 8; k++) Pillow(new Vector3(-12.6f + k * 3.6f, 35.6f, -8.27f), Vector3.back, 3.0f);
        for (int f = 0; f < 6; f++) for (int k = 0; k < 4; k++) P(glass, mbCube, new Vector3(21f - 4.2f + k * 2.8f, 5f + f * 5.2f, -7.04f), new Vector3(0.7f, 3.4f, 0.08f));   // slit windows
        mbM = Matrix4x4.identity;
    }

    // ---------- STS container crane with a lattice boom (A041); local +z = seaward ----------
    static void B6Crane(Vector3 at, Material paint, Material paintDk, Material white, Material steel, Material glass, Material yellow)
    {
        mbM = Matrix4x4.TRS(at, Quaternion.identity, Vector3.one);
        foreach (float lx in new[] { -7.5f, 7.5f }) foreach (float lz in new[] { -6f, 6f })
        {
            B6Beam(paint, new Vector3(lx, 0.9f, lz), new Vector3(lx, 30f, lz), 1.3f, 1.3f);
            P(paintDk, mbCube, new Vector3(lx, 0.6f, lz), new Vector3(1.8f, 1.2f, 3.4f));   // bogie
        }
        foreach (float lz in new[] { -6f, 6f })
        {
            B6Beam(paint, new Vector3(-7.5f, 2.4f, lz), new Vector3(7.5f, 2.4f, lz), 1.0f, 1.5f);
            B6Beam(paint, new Vector3(-7.5f, 29.6f, lz), new Vector3(7.5f, 29.6f, lz), 1.2f, 1.6f);
            B6Beam(paint, new Vector3(-7.5f, 18f, lz), new Vector3(7.5f, 18f, lz), 0.8f, 1.0f);
        }
        foreach (float lx in new[] { -7.5f, 7.5f })
        {
            B6Beam(paint, new Vector3(lx, 29.6f, -6f), new Vector3(lx, 29.6f, 6f), 1.2f, 1.6f);
            B6Beam(paint, new Vector3(lx, 4f, -6f), new Vector3(lx, 17f, 6f), 0.5f, 0.5f); B6Beam(paint, new Vector3(lx, 4f, 6f), new Vector3(lx, 17f, -6f), 0.5f, 0.5f);
            B6Beam(paint, new Vector3(lx, 19f, -6f), new Vector3(lx, 28.5f, 6f), 0.45f, 0.45f); B6Beam(paint, new Vector3(lx, 19f, 6f), new Vector3(lx, 28.5f, -6f), 0.45f, 0.45f);
            // apex A-frame
            B6Beam(paint, new Vector3(lx, 30.4f, -6f), new Vector3(lx * 0.35f, 50f, 0f), 0.9f, 0.9f);
            B6Beam(paint, new Vector3(lx, 30.4f, 6f), new Vector3(lx * 0.35f, 50f, 0f), 0.9f, 0.9f);
        }
        B6Beam(paint, new Vector3(-2.6f, 50f, 0), new Vector3(2.6f, 50f, 0), 1.0f, 1.0f);
        B6Truss(paint, new Vector3(0, 30.6f, -24f), new Vector3(0, 30.6f, 50f), Vector3.up, 3.2f, 3.0f, 30, 0.42f, 0.16f);
        foreach (float sx in new[] { -1.4f, 1.4f })
        {
            foreach (float bz in new[] { 22f, 36f, 50f }) B6Beam(steel, new Vector3(sx * 0.8f, 50f, 0), new Vector3(sx, 33.8f, bz), 0.2f, 0.2f);
            B6Beam(steel, new Vector3(sx * 0.8f, 50f, 0), new Vector3(sx, 33.8f, -22f), 0.24f, 0.24f);
        }
        P(white, mbCube, new Vector3(0, 36.2f, -17f), new Vector3(7f, 4f, 9f));                        // machinery house
        P(paintDk, mbCube, new Vector3(0, 38.3f, -17f), new Vector3(7.3f, 0.25f, 9.3f));
        P(paint, mbCube, new Vector3(0, 29.6f, 14f), new Vector3(3.6f, 1.4f, 3.2f));                   // trolley
        P(white, mbCube, new Vector3(1.1f, 27.6f, 14f), new Vector3(2.2f, 2.4f, 2.8f));                 // operator cab
        P(glass, mbCube, new Vector3(1.1f, 27.4f, 15.42f), new Vector3(2.0f, 1.6f, 0.06f));
        foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f }) B6Tube(steel, new Vector3(sx, 28.9f, 14f + sz), new Vector3(sx * 1.2f, 16.6f, 14f + sz), 0.06f);
        P(yellow, mbCube, new Vector3(0, 16.1f, 14f), new Vector3(12.2f, 0.9f, 2.4f));                  // spreader
        mbM = Matrix4x4.identity;
    }

    // a boat recipe on a lofted hull, local origin at the waterline centre, +z = bow; returns bow / stern cleat points (local)
    static (Vector3 bow, Vector3 stern) B6Boat(int kind, Material hullM, Material deckM, Material white, Material glass, Material steel, Material canvas, Material dark, Mesh cyl16)
    {
        float len = kind == 0 ? 12f : kind == 1 ? 10.5f : kind == 2 ? 17f : 24f, beam = kind == 0 ? 3.8f : kind == 1 ? 3.5f : kind == 2 ? 5.4f : 8.2f;
        float depth = kind == 0 ? 1.5f : kind == 3 ? 3.2f : 1.6f, free = kind == 0 ? 1.0f : kind == 1 ? 1.2f : kind == 2 ? 1.7f : 2.2f;
        var (hull, deck) = B6Hull(len, beam, depth, free);
        P(hullM, hull, Vector3.zero, Vector3.one); P(deckM, deck, Vector3.zero, Vector3.one);
        if (kind == 0)
        {
            P(white, mbCube, new Vector3(0, free + 0.35f, -0.4f), new Vector3(2.3f, 0.7f, 4.2f));
            foreach (float s in new[] { -1f, 1f }) P(glass, mbCube, new Vector3(s * 1.16f, free + 0.42f, -0.2f), new Vector3(0.04f, 0.22f, 2.6f));
            B6Tube(steel, new Vector3(0, free + 0.6f, 0.9f), new Vector3(0, free + 15.5f, 0.9f), 0.17f);
            B6Tube(steel, new Vector3(0, free + 1.9f, 0.9f), new Vector3(0, free + 1.9f, -4.4f), 0.12f);
            B6Tube(canvas, new Vector3(0, free + 2.1f, 0.6f), new Vector3(0, free + 2.0f, -4.2f), 0.42f);
            B6Tube(steel, new Vector3(0, free + 15.4f, 0.9f), new Vector3(0, free + 0.4f, len / 2f - 0.3f), 0.03f);
            B6Tube(white, new Vector3(0, free + 0.7f, len / 2f - 0.6f), Vector3.Lerp(new Vector3(0, free + 0.4f, len / 2f - 0.3f), new Vector3(0, free + 15.4f, 0.9f), 0.75f), 0.2f);
            B6Tube(steel, new Vector3(0, free + 15.4f, 0.9f), new Vector3(0, free + 0.3f, -len / 2f + 0.3f), 0.03f);
            foreach (float s in new[] { -1f, 1f }) B6Tube(steel, new Vector3(0, free + 13f, 0.9f), new Vector3(s * beam * 0.47f, free, 0.9f), 0.03f);
        }
        else if (kind == 1)
        {
            P(white, mbCube, new Vector3(0, free + 0.7f, 0.2f), new Vector3(2.8f, 1.4f, 4.4f));
            P(glass, mbCube, new Vector3(0, free + 0.95f, 0.25f), new Vector3(2.84f, 0.5f, 4.0f));
            P(white, mbCube, new Vector3(0, free + 1.48f, -0.4f), new Vector3(2.6f, 0.16f, 3.4f));
            foreach (float s in new[] { -1f, 1f }) B6Beam(steel, new Vector3(s * 1.2f, free + 1.5f, -1.6f), new Vector3(s * 1.0f, free + 2.6f, -1.1f), 0.08f, 0.08f);
            B6Beam(steel, new Vector3(-1.0f, free + 2.6f, -1.1f), new Vector3(1.0f, free + 2.6f, -1.1f), 0.08f, 0.08f);
        }
        else if (kind == 2)
        {
            // B07 (A042 R3 rework): a working inshore trawler instead of a white box with blue rails — two-tier wheelhouse with a
            // raked, wrap-around window band, steel mast with radar + outrigger booms, red stern A-frame over a net drum, bow rail,
            // winch, hatch, life rings, rust weeps under the scuppers, white sheer stripe
            var rust = B7M("CtdB7Rust", Palette.Hex("#7A4A2E"), 0.15f); var aframe = B7M("CtdB7AFrame", Palette.Hex("#B8432F"), 0.35f);
            var net = B7M("CtdB7Net", Palette.Hex("#3F6A4A"), 0.05f); var ring = B7M("CtdB7Ring", Palette.Hex("#E8642A"), 0.3f);
            float fz = 1.6f;
            P(white, B7Box(new Vector3(3.6f, 1.5f, 4.4f)), new Vector3(0, free + 0.75f, fz), Vector3.one);
            P(white, B7Box(new Vector3(3.1f, 1.25f, 3.0f)), new Vector3(0, free + 2.12f, fz + 0.3f), Vector3.one);
            P(glass, B7Box(new Vector3(2.9f, 0.62f, 0.08f)), new Vector3(0, free + 2.25f, fz + 1.86f), Vector3.one, Quaternion.Euler(-14f, 0, 0));
            foreach (float sx in new[] { -1f, 1f }) P(glass, B7Box(new Vector3(0.06f, 0.55f, 2.4f)), new Vector3(sx * 1.56f, free + 2.25f, fz + 0.35f), Vector3.one);
            P(glass, B7Box(new Vector3(2.4f, 0.5f, 0.06f)), new Vector3(0, free + 2.25f, fz - 1.21f), Vector3.one);
            foreach (float sx in new[] { -1f, 1f }) P(glass, B7Box(new Vector3(0.06f, 0.42f, 0.7f)), new Vector3(sx * 1.81f, free + 0.95f, fz + 0.6f), Vector3.one);   // portholes band
            P(dark, B7Box(new Vector3(3.4f, 0.12f, 3.3f)), new Vector3(0, free + 2.8f, fz + 0.3f), Vector3.one);   // bridge roof
            foreach (float sx in new[] { -1f, 1f }) P(ring, cyl16, new Vector3(sx * 1.83f, free + 1.0f, fz - 1.2f), new Vector3(0.62f, 0.08f, 0.62f), Quaternion.Euler(0, 0, 90f));
            // mast, radar, lights, outrigger booms
            B6Tube(steel, new Vector3(0, free + 2.85f, fz + 0.2f), new Vector3(0, free + 9.5f, fz + 0.2f), 0.13f);
            B6Beam(steel, new Vector3(-1.2f, free + 4.2f, fz + 0.2f), new Vector3(1.2f, free + 4.2f, fz + 0.2f), 0.08f, 0.08f);
            P(white, B7Box(new Vector3(1.4f, 0.12f, 0.22f)), new Vector3(0, free + 3.3f, fz + 0.4f), Vector3.one);   // radar scanner
            P(white, mbSph, new Vector3(0.5f, free + 3.1f, fz - 0.4f), new Vector3(0.5f, 0.32f, 0.5f));               // radome
            foreach (float sx in new[] { -1f, 1f }) B6Tube(steel, new Vector3(sx * 0.2f, free + 3.0f, fz + 0.2f), new Vector3(sx * 6.5f, free + 7.8f, fz - 0.6f), 0.07f);
            foreach (float sx in new[] { -1f, 1f }) B6Tube(steel, new Vector3(0, free + 9.3f, fz + 0.2f), new Vector3(sx * 6.4f, free + 7.85f, fz - 0.6f), 0.02f);
            // stern A-frame + net drum, hatch, winch, bow rail
            foreach (float sx in new[] { -1f, 1f }) B6Beam(aframe, new Vector3(sx * 2.0f, free, -len / 2f + 1.1f), new Vector3(sx * 1.5f, free + 4.4f, -len / 2f + 0.3f), 0.2f, 0.2f);
            B6Beam(aframe, new Vector3(-1.6f, free + 4.4f, -len / 2f + 0.3f), new Vector3(1.6f, free + 4.4f, -len / 2f + 0.3f), 0.22f, 0.22f);
            P(net, cyl16, new Vector3(0, free + 1.0f, -len / 2f + 2.6f), new Vector3(1.5f, 2.6f, 1.5f), Quaternion.Euler(0, 0, 90f));
            foreach (float sx in new[] { -1f, 1f }) P(aframe, cyl16, new Vector3(sx * 1.35f, free + 1.0f, -len / 2f + 2.6f), new Vector3(1.9f, 0.08f, 1.9f), Quaternion.Euler(0, 0, 90f));
            P(dark, B7Box(new Vector3(1.8f, 0.4f, 1.8f)), new Vector3(0, free + 0.2f, -1.6f), Vector3.one);
            P(aframe, cyl16, new Vector3(0, free + 0.45f, fz + 3.2f), new Vector3(0.7f, 1.4f, 0.7f), Quaternion.Euler(0, 0, 90f));
            for (int k = 0; k < 6; k++)
            {
                float z = fz + 2.4f + k * 0.85f; float hw = beam / 2f * Mathf.Lerp(0.92f, 0.35f, k / 5f) - 0.1f;
                foreach (float sx in new[] { -1f, 1f }) B6Tube(steel, new Vector3(sx * hw, free, z), new Vector3(sx * hw, free + 0.95f, z), 0.03f);
                if (k < 5) { float hw2 = beam / 2f * Mathf.Lerp(0.92f, 0.35f, (k + 1) / 5f) - 0.1f; foreach (float sx in new[] { -1f, 1f }) B6Tube(steel, new Vector3(sx * hw, free + 0.95f, z), new Vector3(sx * hw2, free + 0.95f, z + 0.85f), 0.03f); }
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                P(hullM, B7Box(new Vector3(0.12f, 0.7f, len * 0.5f)), new Vector3(sx * (beam / 2f - 0.12f), free + 0.35f, -1.8f), Vector3.one);   // bulwarks, inboard of the sheer
                P(white, B7Box(new Vector3(0.04f, 0.14f, len * 0.86f)), new Vector3(sx * (beam / 2f + 0.01f), free - 0.12f, 0.1f), Vector3.one);   // sheer stripe
                for (int k = 0; k < 5; k++) P(rust, B7Box(new Vector3(0.03f, 0.7f + (k % 2) * 0.3f, 0.12f)), new Vector3(sx * (beam / 2f + 0.02f), free - 0.55f, -5f + k * 2.3f), Vector3.one);   // rust weeps
            }
        }
        else
        {
            P(white, mbCube, new Vector3(0, free + 1.4f, 2.5f), new Vector3(5.6f, 2.8f, 8f));
            P(white, mbCube, new Vector3(0, free + 3.9f, 3.5f), new Vector3(4.4f, 2.2f, 4.4f));
            P(glass, mbCube, new Vector3(0, free + 4.2f, 5.72f), new Vector3(4.0f, 0.9f, 0.06f));
            foreach (float s in new[] { -1f, 1f }) P(glass, mbCube, new Vector3(s * 2.22f, free + 4.2f, 3.6f), new Vector3(0.06f, 0.9f, 3.6f));
            foreach (float s in new[] { -1f, 1f }) P(dark, cyl16, new Vector3(s * 1.4f, free + 4.2f, 0.4f), new Vector3(0.9f, 3.0f, 0.9f));   // twin stacks
            B6Tube(steel, new Vector3(0, free + 5f, 4f), new Vector3(0, free + 10f, 4f), 0.2f);
            B6Beam(steel, new Vector3(-1.6f, free + 8.6f, 4f), new Vector3(1.6f, free + 8.6f, 4f), 0.12f, 0.12f);
            for (int k = -4; k <= 4; k++) P(dark, cyl16, new Vector3(Mathf.Sign(k + 0.1f) * beam * 0.49f, free * 0.6f, k * 2.2f), new Vector3(0.7f, 0.5f, 0.7f), Quaternion.Euler(0, 0, 90f));   // tyre fenders
        }
        return (new Vector3(0, free, len / 2f - 0.8f), new Vector3(0, free, -len / 2f + 0.8f));
    }

    // a mooring line between two world points with a little sag (2 segments)
    static void B6Line(Material rope, Vector3 a, Vector3 b)
    {
        Vector3 m = (a + b) / 2f + Vector3.down * Mathf.Min(0.8f, Vector3.Distance(a, b) * 0.08f);
        B6Tube(rope, a, m, 0.06f); B6Tube(rope, m, b, 0.06f);
    }

    // ================= B07 (A047/A048): Bo-Kaap terrace kit =================
    static readonly Dictionary<string, Mesh> b7Boxes = new Dictionary<string, Mesh>();
    static readonly Dictionary<string, Material> b7Mats = new Dictionary<string, Material>();
    static readonly Dictionary<string, List<(Mesh mesh, int sub, Material mat, Matrix4x4 m)>> b7Parts = new Dictionary<string, List<(Mesh, int, Material, Matrix4x4)>>();
    // Bo-Kaap pastels, a touch softer than the palette swatches (lime plaster, sun-faded), 8 for variety
    static readonly Color[] B7Pastels =
    {
        Palette.Hex("#D9679F"), Palette.Hex("#5FA9D3"), Palette.Hex("#8CC47E"), Palette.Hex("#F0C64E"), Palette.Hex("#A57DC9"),
        Palette.Hex("#D85A4A"), Palette.Hex("#62C1B3"), Palette.Hex("#F2A65E"),
    };

    // a box with metric UVs (1 UV = 2 m, the stucco texel scale) centred on the origin
    static Mesh B7Box(Vector3 sz)
    {
        string k = $"{sz.x:F2}_{sz.y:F2}_{sz.z:F2}";
        if (b7Boxes.TryGetValue(k, out var m) && m) return m;
        var v = new List<Vector3>(); var nn = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        Vector3 h = sz * 0.5f;
        void Face(Vector3 nrm, Vector3 u, Vector3 w, float uLen, float wLen)
        {
            int b = v.Count; Vector3 c = Vector3.Scale(nrm, h);
            Vector3 hu = u * uLen * 0.5f, hw = w * wLen * 0.5f;
            v.Add(c - hu - hw); v.Add(c + hu - hw); v.Add(c + hu + hw); v.Add(c - hu + hw);
            for (int q = 0; q < 4; q++) nn.Add(nrm);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(uLen / 2f, 0)); uv.Add(new Vector2(uLen / 2f, wLen / 2f)); uv.Add(new Vector2(0, wLen / 2f));
            if (Vector3.Dot(Vector3.Cross(u, w), nrm) > 0) t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 }); else t.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });   // Unity: clockwise = front
        }
        Face(Vector3.forward, Vector3.right, Vector3.up, sz.x, sz.y); Face(Vector3.back, Vector3.right, Vector3.up, sz.x, sz.y);
        Face(Vector3.right, Vector3.forward, Vector3.up, sz.z, sz.y); Face(Vector3.left, Vector3.forward, Vector3.up, sz.z, sz.y);
        Face(Vector3.up, Vector3.right, Vector3.forward, sz.x, sz.z); Face(Vector3.down, Vector3.right, Vector3.forward, sz.x, sz.z);
        m = new Mesh { name = "B7Box" + k }; m.SetVertices(v); m.SetNormals(nn); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateTangents(); m.RecalculateBounds();
        b7Boxes[k] = m; return m;
    }

    static Material B7M(string name, Color c, float smooth)
    {
        if (b7Mats.TryGetValue(name, out var g) && g) return g;
        g = MbdMat(name, c, null, smooth); b7Mats[name] = g; return g;
    }

    static Material B7Iron()
    {
        if (b7Mats.TryGetValue("iron", out var g) && g) return g;
        g = MbdMat("CtdB7Iron", Palette.Hex("#2A2A2C"), null, 0.35f); b7Mats["iron"] = g; return g;
    }

    static Material B7Glass()
    {
        if (b7Mats.TryGetValue("glass", out var g) && g) return g;
        g = MbdMat("CtdB7Glass", Palette.Hex("#2B3740"), null, 0.88f); b7Mats["glass"] = g; return g;
    }

    // stucco PBR (HD white_stucco albedo x pastel, normal), cached per colour
    static Material B7Plaster(string name, Color c, float smooth = 0.18f, float bump = 0.8f)
    {
        if (b7Mats.TryGetValue(name, out var m) && m) return m;
        var set = HDVisuals.Sets.First(x => x.name == "plaster_stucco");
        var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(HDVisuals.Albedo(set));
        var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(HDVisuals.Normal(set));
        m = MbdMat(name, c, alb, smooth);
        if (nor) { m.SetTexture("_BumpMap", nor); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP"); }
        EditorUtility.SetDirty(m);
        b7Mats[name] = m; return m;
    }

    // the F4 facade glbs as (mesh, submesh, material, local matrix); glass becomes an opaque dark reflective pane
    static List<(Mesh mesh, int sub, Material mat, Matrix4x4 m)> B7Parts(string file)
    {
        if (b7Parts.TryGetValue(file, out var l)) return l;
        l = new List<(Mesh, int, Material, Matrix4x4)>();
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(SceneryAssets.ArtEnv + "BoKaap/Facade/" + file);
        if (src)
        {
            var go = Object.Instantiate(src); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); go.transform.localScale = Vector3.one;
            var glass = B7Glass();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                for (int k = 0; k < mf.sharedMesh.subMeshCount; k++)
                {
                    var mat = k < r.sharedMaterials.Length ? r.sharedMaterials[k] : r.sharedMaterial;
                    if (mat && (mat.name.Contains("Glass") || mat.renderQueue >= 3000)) mat = glass;
                    else if (file.Contains("window") && mat) mat = mat.name == "Black" ? B7Iron() : B7Plaster("CtdB7Trim", Palette.Hex("#F1EEE6"), 0.25f, 0.5f);   // fewer materials per merged chunk
                    var mesh = mf.sharedMesh;
                    long mt = 0; for (int q = 0; q < mesh.subMeshCount; q++) mt += mesh.GetIndexCount(q) / 3;
                    if (mt > 240 && file.Contains("window")) { var lo = SceneryAssets.AutoLod(mesh, (int)Mathf.Max(120, mt / 3)); if (lo) mesh = lo; }   // perf: ~1/3 tris
                    l.Add((mesh, k, mat, go.transform.worldToLocalMatrix * r.transform.localToWorldMatrix));
                }
            }
            Object.DestroyImmediate(go);
        }
        b7Parts[file] = l; return l;
    }

    static bool B7Put(string file, Vector3 pos, Vector3 scale, Material whiteOverride = null)
    {
        var parts = B7Parts(file); if (parts.Count == 0) return false;
        var m = mbM * Matrix4x4.TRS(pos, Quaternion.identity, scale);
        foreach (var pt in parts)
        {
            var mat = whiteOverride ? whiteOverride : pt.mat;
            if (!mbCur.parts.TryGetValue(mat, out var l)) mbCur.parts[mat] = l = new List<CombineInstance>();
            l.Add(new CombineInstance { mesh = pt.mesh, subMeshIndex = pt.sub, transform = m * pt.m });
        }
        return true;
    }

    // One Bo-Kaap row house in the current MbGroup frame: origin = front wall centre at ground, +z = street, body to -z.
    static void B7House(float w, float h, int idx, bool stoep, System.Random rng, bool far = false, bool setts = true)
    {
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        const float D = 9f;
        Color pc = B7Pastels[((idx % B7Pastels.Length) + B7Pastels.Length) % B7Pastels.Length];
        string hex = ColorUtility.ToHtmlStringRGB(pc);
        var wall = B7Plaster("CtdB7Plaster" + hex, pc, 0.18f, 1.6f);
        var plinth = B7Plaster("CtdB7Plinth" + hex, Color.Lerp(pc, new Color(0.25f, 0.22f, 0.2f), 0.38f), 0.15f);
        var white = B7Plaster("CtdB7Trim", Palette.Hex("#F1EEE6"), 0.25f, 0.5f);
        var roof = B7Plaster("CtdB7Roof", Palette.Hex("#8E8A84"), 0.1f, 0.6f);
        var stoepM = B7Plaster("CtdB7Stoep", Palette.Hex("#8A4B3E"), 0.35f, 0.4f);   // red-oxide polished stoep
        var settsM = B7Plaster("CtdB7Setts", Palette.Hex("#6E665E"), 0.12f, 1.4f);
        var iron = B7Iron();
        var glassM = B7Glass();
        bool dbl = h > 6f;
        float par = 0.95f;
        P(wall, B7Box(new Vector3(w - 0.02f, h, D - 0.15f)), new Vector3(0, h / 2f, -(D + 0.15f) / 2f), Vector3.one);   // wall face recessed 0.15 m: doors/sashes sit in reveals
        P(plinth, B7Box(new Vector3(w, 0.55f, 0.06f)), new Vector3(0, 0.275f, 0.03f), Vector3.one);
        // parapet on three sides (flat roof hidden behind it) + roof slab
        P(wall, B7Box(new Vector3(w, par, 0.3f)), new Vector3(0, h + par / 2f, -0.15f), Vector3.one);
        foreach (float sx in new[] { -1f, 1f }) P(wall, B7Box(new Vector3(0.22f, 0.55f, D - 0.3f)), new Vector3(sx * (w / 2f - 0.11f), h + 0.275f, -D / 2f - 0.15f), Vector3.one);
        P(wall, B7Box(new Vector3(w, 0.55f, 0.22f)), new Vector3(0, h + 0.275f, -D + 0.11f), Vector3.one);
        P(roof, B7Box(new Vector3(w - 0.44f, 0.06f, D - 0.5f)), new Vector3(0, h + 0.03f, -D / 2f), Vector3.one);
        // white coping, cornice moulding (F4 run tiled along x), pilasters at the party walls with pedestal caps
        P(white, B7Box(new Vector3(w + 0.06f, 0.12f, 0.44f)), new Vector3(0, h + par + 0.06f, -0.12f), Vector3.one);
        int nc = Mathf.Max(1, Mathf.RoundToInt(w / 1.14f)); float cs = w / (nc * 1.14f);
        for (int k = 0; k < nc; k++)
            if (!B7Put("facade_cornice_straight.glb", new Vector3(-w / 2f + (k + 0.5f) * 1.14f * cs, h - 0.42f, 0.0f), new Vector3(cs, 1f, 1.4f), white))
                P(white, B7Box(new Vector3(w, 0.4f, 0.2f)), new Vector3(0, h - 0.2f, 0.1f), Vector3.one);
        P(white, B7Box(new Vector3(w, 0.1f, 0.08f)), new Vector3(0, h + 0.18f, 0.04f), Vector3.one);
        foreach (float sx in new[] { -1f, 1f })
        {
            P(white, B7Box(new Vector3(0.3f, h + par, 0.12f)), new Vector3(sx * (w / 2f - 0.15f), (h + par) / 2f, 0.06f), Vector3.one);
            P(white, B7Box(new Vector3(0.46f, 0.42f, 0.46f)), new Vector3(sx * (w / 2f - 0.1f), h + par + 0.33f, -0.12f), Vector3.one);
            P(white, B7Box(new Vector3(0.56f, 0.08f, 0.56f)), new Vector3(sx * (w / 2f - 0.1f), h + par + 0.58f, -0.12f), Vector3.one);
        }
        if (dbl) P(white, B7Box(new Vector3(w - 0.6f, 0.16f, 0.1f)), new Vector3(0, 3.7f, 0.05f), Vector3.one);   // floor string course
        // door (F4 worn red or double blue) with a white surround; the door side alternates
        float ds = (idx & 1) == 0 ? -1f : 1f;
        bool twin = false;   // facade_door_double_blue: a stray vertex ~3 m off the door plane (keep-out), so the single door only
        float dw = twin ? 1.5f : 0.92f, dh = twin ? 2.45f : 2.35f, dx = ds * (w / 2f - (twin ? 1.35f : 1.05f));
        float floorY = stoep ? 0.45f : 0.12f;
        if (!(twin ? B7Put("facade_door_double_blue.glb", new Vector3(dx, floorY, -0.06f), new Vector3(dw / 1.67f, dh / 2.6f, 1f))
                   : B7Put("facade_door_worn_red.glb", new Vector3(dx, floorY, -0.07f), new Vector3(dw / 0.81f, dh / 2.1f, 1f))))
            P(iron, B7Box(new Vector3(dw, dh, 0.1f)), new Vector3(dx, floorY + dh / 2f, 0f), Vector3.one);
        P(white, B7Box(new Vector3(dw + 0.36f, 0.22f, 0.1f)), new Vector3(dx, floorY + dh + 0.11f, 0.05f), Vector3.one);
        foreach (float sx in new[] { -1f, 1f }) P(white, B7Box(new Vector3(0.16f, dh, 0.08f)), new Vector3(dx + sx * (dw / 2f + 0.1f), floorY + dh / 2f, 0.04f), Vector3.one);
        P(white, B7Box(new Vector3(dw + 0.7f, 0.5f, 0.06f)), new Vector3(dx, floorY + dh + 0.55f, 0.03f), Vector3.one);   // fanlight panel
        // sash windows: one or two beside the door below, two (or three on wide houses) above
        void Window(float x, float sill)
        {
            if (far || !B7Put("facade_window_sash_white.glb", new Vector3(x, sill, -0.12f), new Vector3(0.95f, 1f, 1f)))
            {   // back rows: a light sash (frame, two panes, meeting rail) — the F4 window is 894 tris
                P(white, B7Box(new Vector3(1.06f, 1.7f, 0.08f)), new Vector3(x, sill + 0.85f, 0.0f), Vector3.one);
                P(glassM, B7Box(new Vector3(0.86f, 1.5f, 0.06f)), new Vector3(x, sill + 0.85f, 0.03f), Vector3.one);
                P(white, B7Box(new Vector3(0.9f, 0.07f, 0.06f)), new Vector3(x, sill + 0.85f, 0.065f), Vector3.one);
                P(white, B7Box(new Vector3(0.05f, 1.5f, 0.05f)), new Vector3(x, sill + 0.85f, 0.065f), Vector3.one);
            }
            P(white, B7Box(new Vector3(1.3f, 0.1f, 0.2f)), new Vector3(x, sill - 0.04f, 0.08f), Vector3.one);   // sill
            P(white, B7Box(new Vector3(1.3f, 0.16f, 0.1f)), new Vector3(x, sill + 1.85f, 0.05f), Vector3.one);  // head
        }
        float gx = -ds * (w / 2f - 1.35f);
        Window(gx, floorY + 0.75f);
        if (w > 6.4f && !twin) Window(gx + ds * 1.5f, floorY + 0.75f);
        if (dbl)
        {
            int nw = w > 6.3f ? 3 : 2;
            for (int k = 0; k < nw; k++) Window(-w / 2f + w * (k + 0.5f) / nw, 4.25f);
        }
        else P(white, B7Box(new Vector3(0.5f, 0.5f, 0.08f)), new Vector3(0, h - 1.0f, 0.04f), Vector3.one);   // vent plaque on single-storey
        // back facade (B07: row backs face the track on the bends): light sashes per floor, white sills, a plinth band, coping
        {
            float bz = -D - 0.04f;
            int nb = w > 6.3f ? 3 : 2;
            for (int fl = 0; fl < (dbl ? 2 : 1); fl++)
                for (int k = 0; k < nb; k++)
                {
                    float x = -w / 2f + w * (k + 0.5f) / nb, sill = fl == 0 ? 0.9f : 4.25f;
                    P(white, B7Box(new Vector3(1.0f, 1.6f, 0.08f)), new Vector3(x, sill + 0.8f, bz), Vector3.one);
                    P(glassM, B7Box(new Vector3(0.8f, 1.4f, 0.06f)), new Vector3(x, sill + 0.8f, bz - 0.03f), Vector3.one);
                    P(white, B7Box(new Vector3(0.84f, 0.06f, 0.06f)), new Vector3(x, sill + 0.8f, bz - 0.065f), Vector3.one);
                    P(white, B7Box(new Vector3(1.2f, 0.1f, 0.18f)), new Vector3(x, sill - 0.04f, bz - 0.06f), Vector3.one);
                }
            P(plinth, B7Box(new Vector3(w, 0.55f, 0.06f)), new Vector3(0, 0.275f, -D - 0.03f), Vector3.one);
            // side (gable) walls: exposed at row ends and on the bends — one sash per floor each side
            foreach (float sx in new[] { -1f, 1f })
                for (int fl = 0; fl < (dbl ? 2 : 1); fl++)
                {
                    float sill = fl == 0 ? 0.9f : 4.25f, x = sx * (w / 2f + 0.03f);
                    P(white, B7Box(new Vector3(0.08f, 1.6f, 1.0f)), new Vector3(x, sill + 0.8f, -D * 0.55f), Vector3.one);
                    P(glassM, B7Box(new Vector3(0.06f, 1.4f, 0.8f)), new Vector3(x + sx * 0.03f, sill + 0.8f, -D * 0.55f), Vector3.one);
                    P(white, B7Box(new Vector3(0.18f, 0.1f, 1.2f)), new Vector3(x + sx * 0.05f, sill - 0.04f, -D * 0.55f), Vector3.one);
                }
            P(white, B7Box(new Vector3(w + 0.06f, 0.12f, 0.3f)), new Vector3(0, h + 0.61f, -D + 0.11f), Vector3.one);
        }
        // downpipe at one party wall, wall lamp by the door
        P(iron, mbCyl, new Vector3(-ds * (w / 2f - 0.42f), (h + 0.2f) / 2f, 0.12f), new Vector3(0.1f, h + 0.2f, 0.1f));
        P(iron, B7Box(new Vector3(0.18f, 0.32f, 0.18f)), new Vector3(dx - ds * (dw / 2f + 0.45f), floorY + 2.25f, 0.16f), Vector3.one);
        // stoep: raised red-oxide platform, low pastel wall with a gap at the door, two steps; setts pavement in front
        if (stoep)
        {
            P(stoepM, B7Box(new Vector3(w, 0.45f, 1.3f)), new Vector3(0, 0.225f, 0.65f), Vector3.one);
            float gapL = dx - dw / 2f - 0.25f, gapR = dx + dw / 2f + 0.25f;
            if (gapL > -w / 2f + 0.1f) P(wall, B7Box(new Vector3(gapL + w / 2f, 0.6f, 0.2f)), new Vector3((-w / 2f + gapL) / 2f, 0.75f, 1.2f), Vector3.one);
            if (gapR < w / 2f - 0.1f) P(wall, B7Box(new Vector3(w / 2f - gapR, 0.6f, 0.2f)), new Vector3((w / 2f + gapR) / 2f, 0.75f, 1.2f), Vector3.one);
            foreach (float gx2 in new[] { gapL, gapR }) P(white, B7Box(new Vector3(0.26f, 0.1f, 0.26f)), new Vector3(gx2, 1.1f, 1.2f), Vector3.one);
            P(stoepM, B7Box(new Vector3(dw + 0.4f, 0.15f, 0.3f)), new Vector3(dx, 0.075f, 1.45f), Vector3.one);
            P(stoepM, B7Box(new Vector3(dw + 0.4f, 0.3f, 0.3f)), new Vector3(dx, 0.15f, 1.15f), Vector3.one);
            if (setts) P(settsM, B7Box(new Vector3(w, 0.05f, 0.5f)), new Vector3(0, 0.025f, 1.55f), Vector3.one);
        }
        else if (setts) P(settsM, B7Box(new Vector3(w, 0.05f, 1.2f)), new Vector3(0, 0.025f, 0.6f), Vector3.one);
    }

    // ---------- the kramat (A037): white octagonal shrine, green dome with a crescent finial, low walled court (distant) ----------
    static void B6Kramat(Vector3 at, Material white, Material green, Material greenDk, Material gold, Material iron)
    {
        mbM = Matrix4x4.TRS(at, Quaternion.identity, Vector3.one);
        for (int r = 0; r < 4; r++)
        {
            var q = Quaternion.Euler(0, r * 90f, 0); Vector3 F(float x, float y, float z) => q * new Vector3(x, y, z);
            if (r == 0) { foreach (float s in new[] { -1f, 1f }) { P(white, mbCube, F(s * 4.1f, 0.6f, -7f), new Vector3(5.8f, 1.2f, 0.4f), q); P(white, mbCube, F(s * 1.4f, 0.9f, -7f), new Vector3(0.6f, 1.8f, 0.6f), q); P(green, mbSph, F(s * 1.4f, 1.85f, -7f), Vector3.one * 0.5f); } }
            else P(white, mbCube, F(0, 0.6f, -7f), new Vector3(14.4f, 1.2f, 0.4f), q);
            P(white, mbCube, F(0, 1.25f, -7f), new Vector3(r == 0 ? 0.1f : 14.6f, 0.12f, 0.55f), q);
            // arched door on each face of the octagon (4 of 8)
            P(greenDk, mbCube, F(0, 1.25f, -3.42f), new Vector3(1.3f, 2.5f, 0.1f), q);
            P(greenDk, mbCyl, F(0, 2.5f, -3.42f), new Vector3(1.3f, 0.1f, 1.3f), q * Quaternion.Euler(90f, 0, 0));
            for (int k = 0; k <= 6; k++) { float a = Mathf.PI * k / 6f; P(white, mbCube, F(Mathf.Cos(a) * 0.8f, 2.5f + Mathf.Sin(a) * 0.8f, -3.5f), new Vector3(0.3f, 0.25f, 0.12f), q * Quaternion.Euler(0, 0, a * Mathf.Rad2Deg + 90f)); }
        }
        P(white, mbCube, new Vector3(0, 0.12f, -7.5f), new Vector3(3.0f, 0.24f, 1.2f));
        P(white, mbCyl, new Vector3(0, 0.25f, 0), new Vector3(8.4f, 0.5f, 8.4f), Quaternion.Euler(0, 22.5f, 0));
        P(white, mbCyl, new Vector3(0, 2.6f, 0), new Vector3(7.4f, 4.4f, 7.4f), Quaternion.Euler(0, 22.5f, 0));
        P(white, mbCyl, new Vector3(0, 4.9f, 0), new Vector3(8.0f, 0.3f, 8.0f), Quaternion.Euler(0, 22.5f, 0));
        // B07 (A037): plain moulded parapet ring instead of the sawtooth merlons that cut into the dome; taller drum
        P(white, mbCyl, new Vector3(0, 5.3f, 0), new Vector3(7.7f, 0.5f, 7.7f), Quaternion.Euler(0, 22.5f, 0));
        P(white, mbCyl, new Vector3(0, 5.6f, 0), new Vector3(7.9f, 0.1f, 7.9f), Quaternion.Euler(0, 22.5f, 0));
        P(white, mbCyl, new Vector3(0, 6.1f, 0), new Vector3(4.9f, 2.0f, 4.9f), Quaternion.Euler(0, 22.5f, 0));
        P(green, mbSph, new Vector3(0, 7.1f, 0), new Vector3(4.5f, 4.6f, 4.5f));   // inside the drum's inscribed circle: no zigzag
        B6Tube(gold, new Vector3(0, 9.3f, 0), new Vector3(0, 10.3f, 0), 0.09f);
        P(gold, mbSph, new Vector3(0, 9.7f, 0), Vector3.one * 0.32f);
        for (int k = 0; k < 7; k++) { float a = Mathf.Deg2Rad * (60f + k * 40f); P(gold, mbCube, new Vector3(Mathf.Cos(a) * 0.34f, 10.65f + Mathf.Sin(a) * 0.34f, 0), new Vector3(0.1f, 0.16f, 0.06f), Quaternion.Euler(0, 0, a * Mathf.Rad2Deg)); }
        P(B7Plaster("CtdB7Setts", Palette.Hex("#6E665E"), 0.12f, 1.4f), B7Box(new Vector3(15.2f, 0.08f, 15.2f)), new Vector3(0, 0.04f, 0), Vector3.one);   // paved court
        mbM = Matrix4x4.identity;
    }

    // granite PBR for the Cape boulders (A022 rework): HD rock maps, grey-brown albedo ≤ 0.55 sRGB, rough, lichen detail
    static Material B6GraniteMat(int tone) => B6GraniteMat(tone, "Ctd", null);
    // B10 (A036): the Savanna kopje boulders use the Cape granite recipe (salt-and-pepper base + HD rock relief) with their own
    // warm Matobo multipliers instead of the pack's painted-crack albedo (read butter-yellow / cream in the Savanna sun)
    static Material B6GraniteMat(int tone, string prefix, Color[] mul)
    {
        var set = HDVisuals.Sets.First(x => x.name == "basalt_dark_rock");
        var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(HDVisuals.Albedo(set));
        var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(HDVisuals.Normal(set)); var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(HDVisuals.MaskMap(set));
        string stats = HDVisuals.TexDir + "/basalt_dark_rock/dark_rock_stats.txt";
        Color target = tone == 0 ? new Color(0.50f, 0.47f, 0.43f) : tone == 1 ? new Color(0.43f, 0.41f, 0.38f) : new Color(0.52f, 0.47f, 0.40f);   // sRGB grey-brown granite
        var m = MbdMat($"{prefix}Granite{tone}", target, null, 0.1f);
        // the basalt albedo has white veins (reads as marble): Cape granite is speckled, so the base is a generated salt-and-pepper
        // granite (mean ~0.47 sRGB) and the HD rock set only gives the relief (normal + AO)
        // B07 (A022 R3 rework): the R3 charcoal read — base lifted to a light grey-brown (mean ~0.64 sRGB = ~0.38 linear), AO halved
        var gtex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{gen}/CtGraniteTex2.asset") ?? Tex("CtGraniteTex2", 256, 256, (x, y) =>
        {
            uint hsh = (uint)(x * 73856093) ^ (uint)(y * 19349663); hsh ^= hsh >> 13; hsh *= 0x5bd1e995; hsh ^= hsh >> 15; float r = (hsh & 1023) / 1023f;
            float lo = Mathf.PerlinNoise(x / 37f + 5f, y / 37f + 1f) * 0.6f + Mathf.PerlinNoise(x / 11f, y / 11f + 9f) * 0.4f;
            Color c = Color.Lerp(new Color(0.58f, 0.55f, 0.50f), new Color(0.71f, 0.67f, 0.61f), lo);
            if (r < 0.14f) c = Color.Lerp(c, new Color(0.20f, 0.19f, 0.18f), 0.7f);           // biotite flecks
            else if (r > 0.9f) c = Color.Lerp(c, new Color(0.84f, 0.81f, 0.76f), 0.7f);       // quartz / feldspar
            else if (r > 0.82f) c = Color.Lerp(c, new Color(0.74f, 0.62f, 0.55f), 0.5f);      // pinkish feldspar
            return c;
        });
        m.SetColor("_BaseColor", mul != null ? mul[tone] : tone == 0 ? new Color(1.25f, 1.23f, 1.2f) : tone == 1 ? new Color(1.12f, 1.12f, 1.13f) : new Color(1.28f, 1.21f, 1.1f));   // B07: lifted (R3: charcoal in shade)
        m.SetTexture("_BaseMap", gtex); m.SetTextureScale("_BaseMap", new Vector2(3f, 3f));
        if (nor) { m.SetTexture("_BumpMap", nor); m.SetFloat("_BumpScale", 1.5f); m.EnableKeyword("_NORMALMAP"); }
        if (mask) { m.SetTexture("_OcclusionMap", mask); m.SetFloat("_OcclusionStrength", 0.5f); m.EnableKeyword("_OCCLUSIONMAP"); }
        var lichen = AssetDatabase.LoadAssetAtPath<Texture2D>($"{gen}/CtLichenTex.asset") ?? Tex("CtLichenTex", 256, 256, (x, y) =>
        {
            float a = Mathf.PerlinNoise(x / 19f + 3.1f, y / 19f + 7.7f) * 0.7f + Mathf.PerlinNoise(x / 5f, y / 5f) * 0.3f;
            float d = Mathf.PerlinNoise(x / 31f + 11f, y / 9f + 2f);
            if (a > 0.6f) return Color.Lerp(new Color(0.5f, 0.5f, 0.5f), new Color(0.66f, 0.64f, 0.5f), Mathf.Clamp01((a - 0.6f) * 9f));   // pale ochre lichen
            if (d < 0.33f) return Color.Lerp(new Color(0.5f, 0.5f, 0.5f), new Color(0.36f, 0.35f, 0.33f), Mathf.Clamp01((0.33f - d) * 7f)); // weathering stains
            return new Color(0.5f, 0.5f, 0.5f);
        });
        m.SetTexture("_DetailAlbedoMap", lichen); m.SetTextureScale("_DetailAlbedoMap", new Vector2(2f, 2f));
        if (nor) { m.SetTexture("_DetailNormalMap", nor); m.SetFloat("_DetailNormalMapScale", 0.9f); }
        m.SetFloat("_DetailAlbedoMapScale", 1f); m.EnableKeyword("_DETAIL_MULX2");
        m.SetFloat("_Smoothness", 0.1f); m.SetFloat("_SmoothnessTextureChannel", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material B6ClockFaceMat()
    {
        const string dir = "Assets/SunscarRun/Art/Textures/Campaign";
        string src = "HDStaging/campaign/clock_faces/clock_face_1_512.png", dst = dir + "/clock_face_1_512.png";
        if (!File.Exists(dst))
        {
            if (!File.Exists(src)) throw new System.Exception("F8 clock face missing: " + src);
            Directory.CreateDirectory(dir); File.Copy(src, dst);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport);
        }
        var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
        if (ti && (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp || ti.anisoLevel != 4))
        { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 4; ti.SaveAndReimport(); }
        var m = MbdMat("CtdClockFace", Color.white, AssetDatabase.LoadAssetAtPath<Texture2D>(dst), 0.45f);
        m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON");
        EditorUtility.SetDirty(m);
        return m;
    }

    // all of B06 in the CapeTown build (called inside the dressing, before the merged groups are emitted)
    static string B06Waterfront(System.Func<Vector3, float> clear, Material mWhite, Material mDark)
    {
        var sb = new StringBuilder(); int skip = 0;
        b6Hulls.Clear();
        b6Pyr = SaveMesh(MbLowCyl(4, true), "CtdPyramid");
        { var tq = GameObject.CreatePrimitive(PrimitiveType.Quad); b6Quad = tq.GetComponent<MeshFilter>().sharedMesh; Object.DestroyImmediate(tq); }
        var cyl16 = SaveMesh(MbLowCyl(16, false), "CtdB6Cyl16");
        Texture2D Grime(string name, Color c, float amt) => Tex(name, 64, 128, (x, y) => Noise(x, y, c, amt, 5f, true));
        var red = MbdMat("CtdClockBrick", Color.white, Grime("CtClockBrickTex", Palette.Hex("#A8402E"), 0.07f), 0.18f);
        var redDk = MbdMat("CtdClockBrickDk", Palette.Hex("#8E3326"), null, 0.18f);
        var trim = MbdMat("CtdClockTrim", Palette.Hex("#E9E2D2"), null, 0.25f);
        var slate = MbdMat("CtdSlate", Palette.Hex("#59616A"), null, 0.35f);
        var iron = MbdMat("CtdIron", Palette.Hex("#22262A"), null, 0.4f);
        var glass = MbdMat("CtdB6Glass", Palette.Hex("#26343E"), null, 0.88f);
        var doorM = MbdMat("CtdClockDoor", Palette.Hex("#3A2A22"), null, 0.3f);
        var face = B6ClockFaceMat();
        var steelW = MbdMat("CtdWheelSteel", Palette.Hex("#EEF0F0"), null, 0.55f);
        var steel = MbdMat("CtdSteelGrey", Palette.Hex("#8A9096"), null, 0.5f);
        var cabin = MbdMat("CtdWheelCabin", Palette.Hex("#F3F4F2"), null, 0.6f);
        var cabGlass = MbdMat("CtdWheelGlass", Palette.Hex("#3E6A7A"), null, 0.9f);
        var conc = MbdMat("CtdQuayConcrete", Color.white, Grime("CtQuayConcTex", Palette.Hex("#B4AEA4"), 0.08f), 0.12f);
        var roof = MbdMat("CtdKioskRoof", Palette.Hex("#2E5E8A"), null, 0.4f);
        var silo = MbdMat("CtdSiloConcrete", Color.white, Grime("CtSiloTex", Palette.Hex("#BDB5A8"), 0.05f), 0.1f);
        var siloDk = MbdMat("CtdSiloConcreteDk", Palette.Hex("#8F887E"), null, 0.1f);
        var pillow = MbdMat("CtdSiloGlass", Palette.Hex("#4C6474"), null, 0.93f);
        var orange = MbdMat("CtdCraneOrange", Color.white, Grime("CtCraneTex", Palette.CapeTown.CraneOrange, 0.14f), 0.3f);
        var orangeDk = MbdMat("CtdCraneGrime", Color.Lerp(Palette.CapeTown.CraneOrange, Palette.Shadow, 0.55f), null, 0.2f);
        var yellow = MbdMat("CtdSpreader", Palette.CapeTown.LaneYellow, null, 0.3f);
        var teak = MbdMat("CtdTeak", Palette.Hex("#9A7A58"), null, 0.2f);
        var canvasB = MbdMat("CtdCanvasBlue", Palette.Hex("#1F3F66"), null, 0.15f);
        var antifoul = MbdMat("CtdBootTop", Palette.Hex("#1E1E22"), null, 0.3f);
        var rope = MbdMat("CtdRope", Palette.Hex("#D8CDB0"), null, 0.1f);
        var timber = MbdMat("CtdFenderTimber", Palette.Hex("#4A3A2C"), null, 0.1f);
        var bollard = MbdMat("CtdBollard", Palette.Hex("#1C1D1F"), null, 0.45f);
        Material[] hulls = { MbdMat("CtdHullWhite", Palette.Hex("#F2F2EE"), null, 0.7f), MbdMat("CtdHullNavy", Palette.Hex("#1E3550"), null, 0.65f),
            MbdMat("CtdHullRed", Palette.Hex("#A4302A"), null, 0.5f), MbdMat("CtdHullTeal", Palette.Hex("#2A6E6A"), null, 0.5f), MbdMat("CtdHullBlueW", Palette.Hex("#2D5F9A"), null, 0.5f) };
        Color[] boxCols = { Palette.Hex("#2F5D8C"), Palette.Hex("#9C3B2E"), Palette.Hex("#3E6B47"), Palette.Hex("#8A8D90"), Palette.Hex("#C46A2B"), Palette.Hex("#6B4C7A"), Palette.Hex("#B8A23A") };
        var ribs = Tex("CtContainerTex", 64, 16, (x, y) => (x % 4 == 0 ? new Color(0.62f, 0.62f, 0.62f) : Color.white) * (y == 0 || y == 15 ? 0.7f : 1f));
        var boxM = boxCols.Select((c, i) => MbdMat("CtdContainer" + i, c, ribs, 0.25f)).ToArray();
        foreach (var bm in boxM) bm.SetTextureScale("_BaseMap", new Vector2(3f, 1f));
        var rng = new System.Random(1882);

        // clock tower on the quay
        MbBegin("Waterfront", "Clock Tower", true);
        Vector3 ct = new Vector3(230f, 0, 352f);
        if (B6Ok(clear, ct, 5.5f)) { B6ClockTower(ct, 0f, red, redDk, trim, slate, iron, glass, face, doorM, cyl16); MbCount("Waterfront", "clock tower (Victorian, 27.6 m)"); } else skip++;
        // observation wheel
        MbBegin("Waterfront", "Wheel", false);   // perf (B06 A/B): the lattice casts ~1k shadow members
        Vector3 wc = new Vector3(40f, 23.8f, 362f);
        if (B6Ok(clear, new Vector3(wc.x, 0, wc.z), 8f)) { B6Wheel(wc, 0f, steelW, steel, cabGlass, cabin, conc, roof, cyl16); MbCount("Waterfront", "observation wheel (40 m, 30 cabins)"); } else skip++;
        // silo + headhouse: first clear spot from z 352 seaward
        MbBegin("Waterfront", "Silo", false);
        {
            bool placed = false;
            for (float z = 352f; z <= 366f && !placed; z += 2f)
            {
                var sp = new Vector3(466f, 0, z);
                bool ok = true;
                foreach (var o in new[] { new Vector3(-19f, 0, -9f), new Vector3(27f, 0, -9f), new Vector3(-19f, 0, 9f), new Vector3(27f, 0, 9f), new Vector3(4f, 0, -9f), new Vector3(4f, 0, 9f), new Vector3(-19f, 0, 0), new Vector3(27f, 0, 0) })
                    if (clear(sp + o) < 2f) { ok = false; break; }
                if (!ok) continue;
                B6Silo(sp, silo, siloDk, pillow, siloDk, cyl16); placed = true; MbCount("Waterfront", "grain silo + headhouse"); sb.Append($"silo at z {z:F0}; ");
            }
            if (!placed) skip++;
        }
        // cranes over a moored feeder ship
        MbBegin("Waterfront", "Harbour Cranes", false, exempt: true);   // perf: 150 m+ from the road, no shadow casting
        foreach (float x in new[] { 555f, 595f, 635f }) { B6Crane(new Vector3(x, 0, 372f), orange, orangeDk, cabin, steel, glass, yellow); MbCount("Waterfront", "STS crane (lattice boom)"); }
        {
            float len = 138f, beam = 21f; Vector3 sc = new Vector3(596f, CtSeaY, CtSeaZ + beam / 2f + 1.2f);
            mbM = Matrix4x4.TRS(sc, Quaternion.Euler(0, 90f, 0), Vector3.one);   // bow to +x
            var (hull, deck) = B6Hull(len, beam, 8f, 6f);
            P(hulls[1], hull, Vector3.zero, Vector3.one); P(antifoul, deck, Vector3.zero, Vector3.one);
            P(hulls[2], mbCube, new Vector3(0, 0.5f, -2f), new Vector3(beam * 0.995f, 1.0f, len * 0.8f));
            P(cabin, mbCube, new Vector3(0, 6f + 6.5f, -len / 2f + 10f), new Vector3(16f, 13f, 9f));
            for (int f = 0; f < 5; f++) { P(glass, mbCube, new Vector3(0, 7.5f + f * 2.5f, -len / 2f + 14.55f), new Vector3(15f, 0.8f, 0.06f)); foreach (float sx in new[] { -8.02f, 8.02f }) P(glass, mbCube, new Vector3(sx, 7.5f + f * 2.5f, -len / 2f + 10f), new Vector3(0.06f, 0.8f, 7.6f)); }
            P(glass, mbCube, new Vector3(0, 18.4f, -len / 2f + 14.4f), new Vector3(19f, 1.0f, 0.3f));
            P(cabin, mbCube, new Vector3(0, 18.4f, -len / 2f + 12f), new Vector3(20f, 1.6f, 5f));
            P(orangeDk, cyl16, new Vector3(0, 22f, -len / 2f + 6f), new Vector3(3.6f, 6f, 3.6f));
            for (float bz = -len / 2f + 20f; bz < len / 2f - 16f; bz += 12.8f)
                for (int row = -3; row <= 3; row++)
                {
                    int tiers = 1 + rng.Next(4); if (rng.NextDouble() < 0.12) continue;
                    P(boxM[rng.Next(boxM.Length)], mbCube, new Vector3(row * 2.5f, 6f + tiers * 1.3f, bz + 6.1f), new Vector3(2.44f, tiers * 2.6f, 12.2f));
                }
            mbM = Matrix4x4.identity; MbCount("Waterfront", "feeder container ship");
        }
        // quay edge kit along the north quay (z = CtSeaZ): coping, quay face, timber fender piles + walers, bollards, ladders
        MbBegin("Waterfront", "Quay Edge", false, exempt: true);
        int nB = 0, nP = 0; var bollards = new List<Vector3>();
        for (float x = -116f; x <= 636f; x += 4f)
        {
            Vector3 e = new Vector3(x, 0, CtSeaZ);
            if (!B6Ok(clear, e + Vector3.back * 0.6f, 0.4f)) { skip++; continue; }
            P(conc, mbCube, new Vector3(x + 2f, -0.95f, CtSeaZ + 0.3f), new Vector3(4.02f, 2.2f, 0.6f));            // quay face
            P(trim, mbCube, new Vector3(x + 2f, 0.12f, CtSeaZ - 0.25f), new Vector3(4.02f, 0.24f, 1.1f));           // coping
            P(yellow, mbCube, new Vector3(x + 2f, 0.245f, CtSeaZ - 0.85f), new Vector3(4.02f, 0.01f, 0.12f));      // edge line
            if (x < 520f || x > 640f) { B6Tube(timber, new Vector3(x + 2f, 0.3f, CtSeaZ + 0.85f), new Vector3(x + 2f, CtSeaY - 1.8f, CtSeaZ + 0.85f), 0.42f); nP++; }
            P(timber, mbCube, new Vector3(x + 2f, -0.3f, CtSeaZ + 1.12f), new Vector3(4.02f, 0.35f, 0.25f));
            if (((int)(x + 116f)) % 16 == 0)
            {
                Vector3 b = new Vector3(x, 0.24f, CtSeaZ - 0.4f);
                P(bollard, cyl16, b + Vector3.up * 0.3f, new Vector3(0.42f, 0.6f, 0.42f));
                P(bollard, cyl16, b + Vector3.up * 0.66f, new Vector3(0.62f, 0.12f, 0.62f));
                P(bollard, cyl16, b + Vector3.up * 0.05f, new Vector3(0.7f, 0.1f, 0.7f));
                bollards.Add(b + Vector3.up * 0.5f); nB++;
            }
            if (((int)(x + 116f)) % 64 == 32)
            {
                foreach (float s in new[] { -0.25f, 0.25f }) B6Beam(steel, new Vector3(x + s, 0.9f, CtSeaZ + 0.65f), new Vector3(x + s, CtSeaY - 1.5f, CtSeaZ + 0.65f), 0.06f, 0.06f);
                for (float y = CtSeaY - 1.2f; y < 0.2f; y += 0.3f) B6Beam(steel, new Vector3(x - 0.25f, y, CtSeaZ + 0.65f), new Vector3(x + 0.25f, y, CtSeaZ + 0.65f), 0.04f, 0.04f);
            }
        }
        MbCount("Waterfront", "quay edge bollard", nB); MbCount("Waterfront", "timber fender pile", nP);
        // boats moored alongside (bow/stern lines to the nearest bollards) + a few on swing moorings
        MbBegin("Waterfront", "Boats", false, exempt: true);
        int nBoat = 0;
        Vector3 Near(Vector3 p) => bollards.Count == 0 ? new Vector3(p.x, 0.7f, CtSeaZ - 0.4f) : bollards.OrderBy(b => (b - p).sqrMagnitude).First();
        var alongside = new (float x, int kind, int hull, bool flip)[] { (-92f, 0, 0, false), (-74f, 0, 1, true), (-50f, 1, 0, false), (88f, 2, 3, false), (110f, 2, 4, true), (138f, 1, 0, false), (330f, 0, 0, true), (352f, 2, 2, false), (470f, 3, 2, true) };
        foreach (var bt in alongside)
        {
            float beam = bt.kind == 0 ? 3.8f : bt.kind == 1 ? 3.5f : bt.kind == 2 ? 5.4f : 8.2f;
            Vector3 bp = new Vector3(bt.x, CtSeaY + 0.02f, CtSeaZ + 1.5f + beam / 2f);
            mbM = Matrix4x4.TRS(bp, Quaternion.Euler(0, bt.flip ? -90f : 90f, 0), Vector3.one);
            var (bow, stern) = B6Boat(bt.kind, hulls[bt.hull], bt.kind >= 2 ? hulls[0] : teak, cabin, glass, steel, canvasB, antifoul, cyl16);
            Vector3 wb = mbM.MultiplyPoint3x4(bow), ws = mbM.MultiplyPoint3x4(stern);
            mbM = Matrix4x4.identity;
            B6Line(rope, wb, Near(wb + (wb - ws).normalized * 4f)); B6Line(rope, ws, Near(ws - (wb - ws).normalized * 4f));
            nBoat++;
        }
        for (int k = 0; k < 5; k++)
        {
            Vector3 bp = new Vector3(-60f + k * 95f + (float)rng.NextDouble() * 30f, CtSeaY + 0.02f, CtSeaZ + 55f + (float)rng.NextDouble() * 70f);
            mbM = Matrix4x4.TRS(bp, Quaternion.Euler(0, 300f + (float)rng.NextDouble() * 40f, 0), Vector3.one);   // all swung to the same wind
            B6Boat(k % 3 == 2 ? 1 : 0, hulls[k % 2], teak, cabin, glass, steel, canvasB, antifoul, cyl16);
            P(roof, mbSph, new Vector3(0, 0.1f, 9f), Vector3.one * 0.7f);   // mooring buoy
            mbM = Matrix4x4.identity; nBoat++;
        }
        foreach (float s in new[] { -1f, 1f }) { Vector3 c = B6YachtPos + new Vector3(s * 12.5f, 3.6f, -2.2f); B6Line(rope, c, Near(c + Vector3.right * s * 5f)); }   // superyacht lines
        MbCount("Waterfront", "boat (lofted hull)", nBoat);
        sb.Append($"B06 waterfront: clock tower, wheel (30 cabins), silo, 3 STS cranes + feeder ship, {nB} bollards, {nP} fender piles, {nBoat} boats, {skip} skipped (keep-out)");
        return sb.ToString();
    }

    // ================= B03 (A018–A023): Cape Town landmarks — sculpted massif, tablecloth, sea, Chapman's cliff =================
    // The N1 `landmark_table_mountain` glb was not used: its 140 m DEM grid cannot carry cliff bands and its tile has vertical
    // skirt walls (SAD "N1 asset prep results"); the massif is the SAD §3.4 procedural fallback (height functions below).
    static float CtPn(float x, float y) => Mathf.PerlinNoise(x + 5137.3f, y + 3071.9f);
    static float CtFb(float x, float y, int oct) { float s = 0f, a = 0.5f, nrm = 0f; for (int o = 0; o < oct; o++) { s += a * CtPn(x, y); nrm += a; a *= 0.5f; x = x * 2.03f + 17.1f; y = y * 2.03f + 9.7f; } return s / nrm; }
    static float CtRidgeN(float x, float y) { float p = CtPn(x, y); return 1f - Mathf.Abs(2f * p - 1f); }   // 0..1, sharp crests at 1
    static float CtSS(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
    static readonly Vector3 CtToSun = -(Quaternion.Euler(38f, 112f, 0f) * Vector3.forward);   // HDVisuals.Skies["capetown"].sunPitch, CtLighting yaw

    // Table Mountain, local to (330, 0, -2150): +x east (Devil's Peak side), +z north (the city). The rim line wanders
    // (bays + buttress noses), the face drops in three cliff tiers with two ledges, then a concave talus with ravines.
    static float CtTmEdge(float x)
    {
        float e = 300f + 150f * (CtFb(x / 900f, 3.1f, 2) - 0.5f) + 75f * CtRidgeN(x / 230f, 7.7f) + 44f * (CtPn(x / 60f, 1.3f) - 0.5f);
        return e - 420f * CtSS(1150f, 1750f, Mathf.Abs(x));   // the ends curve back
    }
    static float CtTmH(float x, float z)
    {
        float d = z - CtTmEdge(x), ax = Mathf.Abs(x);
        float top = 720f + 26f * (CtFb(x / 420f, z / 420f, 3) - 0.5f) - 28f * Mathf.InverseLerp(0f, 1500f, ax) - Mathf.Max(0f, -d - 380f) * 0.9f;
        float w = 125f + 50f * (CtPn(x / 300f, 9.1f) - 0.5f);
        float cliffBase = 395f + 60f * (CtPn(x / 520f, 5.5f) - 0.5f);
        float u = d / w + 0.12f * (CtPn(x / 170f, 2.2f) - 0.5f);
        float s = (CtSS(0.00f, 0.20f, u) + CtSS(0.36f, 0.56f, u) + CtSS(0.74f, 0.96f, u)) / 3f;
        float h = Mathf.Lerp(top, cliffBase, s);
        if (u > 1f)
        {
            float t = Mathf.Clamp01((u - 1f) * w / 660f);
            float rav = CtRidgeN(x / 180f + 0.35f * CtPn(z / 220f, 4.4f), 12.3f);
            h = cliffBase * Mathf.Pow(1f - t, 1.55f) + ((rav - 0.55f) * 62f + (CtFb(x / 55f, z / 55f, 2) - 0.5f) * 16f) * Mathf.Sin(t * Mathf.PI) - 14f * t;
        }
        // the ends: a steep end buttress down to the saddle (east, Devil's Peak) / Kloof Nek (west, Lion's Head)
        float m = 1f - CtSS(1430f, 1560f, ax + 90f * (CtPn(z / 140f, x / 900f) - 0.5f));
        float sad = x > 0f ? 430f : 215f;
        float low = sad * (1f - CtSS(-120f, 620f, d)) * (1f - 0.35f * CtSS(1500f, 2000f, ax)) + (CtFb(x / 90f, z / 90f, 2) - 0.5f) * 22f - 14f * CtSS(500f, 700f, d);
        return Mathf.Lerp(low, h, m);
    }
    // Devil's Peak, local to its summit foot: a pointed, craggy peak with a long east shoulder (Minor Peak).
    static float CtDpH(float x, float z)
    {
        float wx = x + 150f * (CtFb(x / 420f + 2f, z / 420f + 8f, 2) - 0.5f), wz = z + 150f * (CtFb(x / 420f + 31f, z / 420f + 5f, 2) - 0.5f);
        float ax = wx > 0f ? wx / 1000f : wx / 700f, az = wz > 0f ? wz / 900f : wz / 700f;
        float cone = Mathf.Clamp01(1f - Mathf.Sqrt(ax * ax + az * az));
        cone *= 0.74f + 0.52f * CtRidgeN(x / 360f + 6f, z / 360f + 2f);   // buttress ridges and gullies: not a pyramid
        float h = 500f * Mathf.Pow(Mathf.Min(cone, 1.05f), 1.5f) + 150f * Mathf.Pow(Mathf.Min(cone, 1.05f), 6f);
        h += (CtRidgeN(x / 160f + 3f, z / 160f + 9f) - 0.5f) * 95f * Mathf.Sin(Mathf.Clamp01(cone * 1.25f) * Mathf.PI);
        h += 150f * Mathf.Exp(-((x - 430f) * (x - 430f) + (z - 40f) * (z - 40f)) / (190f * 190f)) * CtSS(0f, 0.3f, cone)
           + 120f * Mathf.Exp(-((x + 340f) * (x + 340f) + (z - 90f) * (z - 90f)) / (150f * 150f)) * CtSS(0f, 0.3f, cone);   // Minor Peak (east) and the knuckle above the saddle (west)
        return h + (CtFb(x / 45f, z / 45f, 2) - 0.5f) * 18f * CtSS(0f, 0.2f, cone) - 12f * (1f - CtSS(0f, 0.08f, cone));
    }
    // Lion's Head: a cone of fynbos with the steep sandstone crown on top.
    static float CtLhH(float x, float z)
    {
        float ang = Mathf.Atan2(z, x);
        float r = Mathf.Sqrt(x * x + z * z) / (560f * (1f + 0.14f * (CtPn(Mathf.Cos(ang) * 1.3f + 4f, Mathf.Sin(ang) * 1.3f + 4f) - 0.5f) * 2f));
        float cone = Mathf.Clamp01(1f - r);
        float h = 345f * Mathf.Pow(cone, 1.05f);
        float rc = Mathf.Sqrt((x - 12f) * (x - 12f) + z * z) + 34f * (CtPn(x / 45f, z / 45f) - 0.5f) * 2f;
        h += 138f * CtSS(150f, 62f, rc) * (0.9f + 0.1f * CtPn(x / 28f, z / 28f)) + 22f * CtSS(260f, 150f, rc);
        h += (CtRidgeN(x / 120f + 1f, z / 120f + 5f) - 0.5f) * 44f * Mathf.Sin(Mathf.Clamp01(cone * 1.4f) * Mathf.PI);
        return h + (CtFb(x / 40f, z / 40f, 2) - 0.5f) * 12f * CtSS(0f, 0.2f, cone) - 12f * (1f - CtSS(0f, 0.08f, cone));
    }
    // Signal Hill: the long, low, flat-topped "lion's rump" running north-north-east from Lion's Head.
    static float CtShH(float x, float z)
    {
        float along = x * 0.316f + z * 0.949f, across = x * 0.949f - z * 0.316f;
        float la = Mathf.Abs(along) / 760f, lc = Mathf.Abs(across) / (across > 0f ? 340f : 310f);
        float rr = Mathf.Pow(la, 2.6f) + lc * lc;
        float h = 212f * Mathf.Pow(Mathf.Clamp01(1f - rr), 0.75f);
        h += (CtFb(x / 150f, z / 150f, 3) - 0.5f) * 34f * CtSS(0f, 0.5f, 1f - rr) + 16f * Mathf.Sin(along / 190f) * CtSS(0f, 0.6f, 1f - rr);
        return h - 12f * (1f - CtSS(0f, 0.06f, 1f - rr));
    }

    // Heightfield on a warped grid: column i at x, row j at z = edge(x) + rows[j]. Vertex colour r = cavity AO, g = sun shadow
    // (both from the height function; the massif is far beyond the shadow distance).
    static Mesh CtMassif(string name, float x0, float x1, int nx, System.Func<float, float> edge, float[] rows, System.Func<float, float, float> H, float sink)
    {
        int nz = rows.Length;
        var v = new Vector3[nx * nz]; var col = new Color[nx * nz]; var uv = new Vector2[nx * nz];
        Vector3 sun = CtToSun;
        for (int i = 0; i < nx; i++)
        {
            float x = Mathf.Lerp(x0, x1, i / (nx - 1f)); float e = edge != null ? edge(x) : 0f;
            for (int j = 0; j < nz; j++)
            {
                float z = e + rows[j]; float h = H(x, z); int k = i * nz + j;
                v[k] = new Vector3(x, h - sink, z); uv[k] = new Vector2(x / 100f, z / 100f);
                float occ = 0f;
                foreach (float r in new[] { 35f, 90f, 200f })
                    for (int a = 0; a < 6; a++) occ += Mathf.Max(0f, H(x + Mathf.Cos(a * 1.047f) * r, z + Mathf.Sin(a * 1.047f) * r) - h) / r;
                float ao = 1f / (1f + occ * 0.22f);
                float sh = 1f, t = 14f;
                for (int s = 0; s < 22 && sh > 0f; s++, t *= 1.21f)
                {
                    Vector3 q = new Vector3(x, h, z) + sun * t;
                    sh = Mathf.Min(sh, Mathf.Clamp01(0.5f + (q.y - H(q.x, q.z)) / (t * 0.26f)));
                }
                col[k] = new Color(ao, sh, 0f, 1f);
            }
        }
        var tris = new List<int>((nx - 1) * (nz - 1) * 6);
        for (int i = 0; i < nx - 1; i++) for (int j = 0; j < nz - 1; j++)
        {
            int a = i * nz + j, b = (i + 1) * nz + j, c = a + 1, d = b + 1;
            tris.AddRange(new[] { a, c, b, b, c, d });
        }
        var m = new Mesh { name = name, indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.vertices = v; m.colors = col; m.uv = uv; m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return SaveMesh(m, name);
    }
    static float[] CtRows(float a, float b, float step) { var l = new List<float>(); for (float z = a; z <= b + 0.01f; z += step) l.Add(z); return l.ToArray(); }

    // The tablecloth: K shells draped over the plateau (a dilated rock surface, so the cloud leads off the rim and hangs in
    // front of the cliff), spilling down in tongues of different length. See Sunscar/Tablecloth for the vertex channels.
    static Mesh CtTableclothMesh(string name)
    {
        const int K = 4, nx = 132;
        float[] rows = { -560, -470, -390, -310, -240, -180, -125, -80, -45, -20, 0, 14, 28, 44, 62, 82, 104, 130, 160, 195, 235, 280 };
        int nz = rows.Length;
        var v = new List<Vector3>(); var col = new List<Color>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var tris = new List<int>();
        for (int k = 0; k < K; k++)
        {
            float thick = 14f + 17f * k, lead = 14f + 15f * k; int v0 = v.Count;
            for (int i = 0; i < nx; i++)
            {
                float x = Mathf.Lerp(-1680f, 1680f, i / (nx - 1f)); float e = CtTmEdge(x);
                float spill = 42f + 300f * CtSS(0.46f, 0.72f, CtFb(x / 330f + 7f + k * 0.17f, 0.5f, 3));   // mostly a short lip, a few tongues to ~340 m
                float endFade = 1f - CtSS(1330f, 1600f, Mathf.Abs(x) + 110f * (CtPn(x / 90f, 6.6f + k) - 0.5f));
                float flow = 0f; Vector3 prev = Vector3.zero;
                for (int j = 0; j < nz; j++)
                {
                    float d = rows[j], z = e + d, hr = 0f;
                    foreach (float q in new[] { 0f, 0.5f, 1f, 1.7f }) hr = Mathf.Max(hr, CtTmH(x, z - lead * q));
                    // a roll cloud: thickest just behind the rim and falling away over the plateau, lumps running along the mountain, so
                    // from below the front roll is one silhouette (separate lump crests read as ribbons with sky between them)
                    float lump = 34f * CtFb(x / 250f + k * 3.1f, z / 900f, 3) + 9f * CtPn(x / 70f, z / 300f + k * 1.7f);
                    float roll = Mathf.Lerp(0.25f, 1f, CtSS(-430f, -30f, d));
                    float y = hr + (thick + lump * (0.55f + 0.45f * k / (K - 1f))) * roll;
                    float drop = Mathf.Max(0f, 720f + thick + 12f - y);
                    float a = (1f - CtSS(0.40f, 1.0f, drop / spill)) * endFade * (k == K - 1 ? CtSS(-560f, -400f, d) : CtSS(-150f, -30f, d)) * (1f - 0.14f * k);
                    var p = new Vector3(x, y, z + lead * 0.6f);
                    if (j > 0) flow += Vector3.Distance(p, prev); prev = p;
                    v.Add(p); col.Add(new Color(Mathf.Clamp01(0.25f + 0.5f * k / (K - 1f) + 0.35f * (1f - Mathf.Clamp01(drop / spill))), 0f, 0f, a));
                    uv.Add(new Vector2(x / 1000f, flow / 1000f)); uv2.Add(new Vector2(k / (K - 1f), 0f));
                }
            }
            for (int i = 0; i < nx - 1; i++) for (int j = 0; j < nz - 1; j++)
            {
                int a = v0 + i * nz + j, b = v0 + (i + 1) * nz + j, c = a + 1, dd = b + 1;
                tris.AddRange(new[] { a, c, b, b, c, dd });
            }
        }
        var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.SetVertices(v); m.SetColors(col); m.SetUVs(0, uv); m.SetUVs(1, uv2); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return SaveMesh(m, name);
    }

    // Tileable RGBA noise (linear): R = broad fbm, G = medium fbm, B = ridged, A = fine. Shared by the massif and the cloud.
    static Texture2D CtNoiseTex()
    {
        const int S = 256;
        float Hash(int x, int y, int seed) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xFFFFFF) / 16777215f; } }
        float Val(float x, float y, int per, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int W(int q) => ((q % per) + per) % per;
            return Mathf.Lerp(Mathf.Lerp(Hash(W(xi), W(yi), seed), Hash(W(xi + 1), W(yi), seed), fx), Mathf.Lerp(Hash(W(xi), W(yi + 1), seed), Hash(W(xi + 1), W(yi + 1), seed), fx), fy);
        }
        float Fbm(float u, float w, int per, int oct, int seed, bool ridged)
        {
            float s = 0f, a = 0.5f, nrm = 0f;
            for (int o = 0; o < oct; o++) { int p = per << o; float q = Val(u * p, w * p, p, seed + o * 17); if (ridged) q = 1f - Mathf.Abs(2f * q - 1f); s += a * q; nrm += a; a *= 0.5f; }
            return s / nrm;
        }
        float St(float q, float gain) => Mathf.Clamp01((q - 0.5f) * gain + 0.5f);
        var t = new Texture2D(S, S, TextureFormat.RGBA32, true, true) { name = "CtNoiseRGBA", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
        var px = new Color[S * S];
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            float u = x / (float)S, w = y / (float)S;
            px[y * S + x] = new Color(St(Fbm(u, w, 3, 5, 11, false), 2.2f), St(Fbm(u, w, 6, 4, 23, false), 2.2f), St(Fbm(u, w, 5, 4, 37, true), 1.6f), St(Fbm(u, w, 24, 3, 51, false), 2.0f));
        }
        t.SetPixels(px); t.Apply(true);
        string path = $"{gen}/CtNoiseRGBA.asset";
        AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(t, path);
        return t;
    }

    // F2 water maps (HDStaging/campaign/water_f2, credits HDStaging/campaign/CREDITS.txt) -> Art/Textures/Water.
    public const string WaterTexDir = "Assets/SunscarRun/Art/Textures/Water";
    public static Texture2D WaterTex(string file, bool normal)
    {
        string src = "HDStaging/campaign/water_f2/" + file, dst = WaterTexDir + "/" + file;
        if (!File.Exists(dst))
        {
            if (!File.Exists(src)) return null;
            Directory.CreateDirectory(WaterTexDir); File.Copy(src, dst);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport);
        }
        var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
        if (ti && (ti.sRGBTexture || (normal && ti.textureType != TextureImporterType.NormalMap) || ti.wrapMode != TextureWrapMode.Repeat))
        {
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = false; ti.wrapMode = TextureWrapMode.Repeat; ti.mipmapEnabled = true; ti.anisoLevel = 8; ti.maxTextureSize = 1024;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
    }
    // The shared water material (sea here, the Zambezi in B04: set _ShoreMode 1 and put the bank distance in uv2.x).
    static Material WaterMat(string name, Color deep, Color shallow, Color horizon)
    {
        var sh = Shader.Find("Sunscar/Water"); if (!sh) throw new System.Exception("Sunscar/Water shader missing");
        var m = new Material(sh) { name = name };
        var nSea = WaterTex("water_normal_sea_1k.png", true); var nRip = WaterTex("water_normal_ripple_1k.png", true);
        var foam = WaterTex("foam_mask_acg_foam002_1k.png", false); var crest = WaterTex("foam_mask_crest_1k.png", false);
        if (nSea) m.SetTexture("_NormalA", nSea); if (nRip) m.SetTexture("_NormalB", nRip);
        if (foam) m.SetTexture("_FoamTex", foam); if (crest) m.SetTexture("_CrestTex", crest);
        m.SetColor("_Deep", deep); m.SetColor("_Shallow", shallow); m.SetColor("_Horizon", horizon);
        return Save(m, name);
    }

    static void CtLighting()
    {
        var sunGo = new GameObject("Sun (Cape Town, late afternoon over the Atlantic)");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional; sun.color = Palette.CapeTown.SunLight; sun.intensity = 1.35f;
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.8f;
        sunGo.transform.rotation = Quaternion.Euler(27f, 112f, 0f);   // low sun from the west-north-west
        var sky = new Material(Shader.Find("Skybox/Procedural")) { name = "CapeTownSky" };
        sky.SetColor("_SkyTint", Palette.CapeTown.SkyTop);
        sky.SetColor("_GroundColor", Palette.CapeTown.AtlanticDeep);
        sky.SetFloat("_AtmosphereThickness", 0.7f);
        sky.SetFloat("_Exposure", 1.2f);
        sky.SetFloat("_SunSize", 0.05f);
        RenderSettings.skybox = Save(sky, "CapeTownSky");
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Color.Lerp(Palette.CapeTown.SkyTop, Palette.CapeTown.Haze, 0.3f);
        RenderSettings.ambientEquatorColor = Color.Lerp(Palette.CapeTown.Fynbos, Palette.CapeTown.Haze, 0.5f);
        RenderSettings.ambientGroundColor = Palette.Shadow;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Palette.CapeTown.Haze;
        RenderSettings.fogDensity = 0.0002f;
    }

    static VolumeProfile CtPost()
    {
        string path = gen + "/CapeTownPost.asset";
        AssetDatabase.DeleteAsset(path);
        var prof = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(prof, path);
        var tm = prof.Add<Tonemapping>(true); tm.mode.value = TonemappingMode.ACES;
        var bloom = prof.Add<Bloom>(true); bloom.intensity.value = 0.35f; bloom.threshold.value = 1.1f; bloom.scatter.value = 0.65f;
        var vig = prof.Add<Vignette>(true); vig.intensity.value = 0.18f; vig.color.value = Palette.Shadow;
        var ca = prof.Add<ColorAdjustments>(true); ca.saturation.value = 12f; ca.contrast.value = 10f; ca.postExposure.value = 0.05f;
        ca.colorFilter.overrideState = false; ca.hueShift.overrideState = false;
        var wb = prof.Add<WhiteBalance>(true); wb.temperature.value = -3f; wb.tint.value = 0f;
        foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
        EditorUtility.SetDirty(prof);
        return prof;
    }

    // ===================== B05 (A032–A036): Mbare + Savanna skylines and kopjes =====================
    // Harare Kopje = a granite whaleback (exfoliation sheets, fracture noise, scrub in the cracks) crowned with boulder
    // stacks and balancing rocks; Harare CBD = towers built from the F8 facade atlas (Sunscar/CbdFacade) in 3 depth layers
    // (near mid-rise, main cluster with 4 hero towers + crane, hazed far band); Savanna = granite kopjes framed from the
    // braking zones (Sv2Landmarks) + two layered escarpment rings (replacing the 26 pink sphere "mountains").
    static float B05Fbm(float x, float z, int oct, float seed)
    {
        float a = 0.5f, f = 1f, s = 0f, norm = 0f;
        for (int o = 0; o < oct; o++) { s += a * Mathf.PerlinNoise(x * f + seed + o * 17.3f, z * f - seed + o * 9.1f); norm += a; a *= 0.5f; f *= 2.03f; }
        return s / norm;
    }
    static float B05Ridged(float x, float z, int oct, float seed)
    {
        float a = 0.5f, f = 1f, s = 0f, norm = 0f;
        for (int o = 0; o < oct; o++) { float r = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x * f + seed + o * 5.7f, z * f + seed * 0.5f + o * 3.3f) - 1f); s += a * r * r; norm += a; a *= 0.5f; f *= 2.1f; }
        return s / norm;
    }
    static Vector3 B05ToSun()
    {
        var l = RenderSettings.sun ? RenderSettings.sun : Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(x => x.type == LightType.Directional);
        float yaw = l ? l.transform.eulerAngles.y : 135f;
        return -(Quaternion.Euler(37.8f, yaw, 0f) * Vector3.forward);   // HDVisuals.Skies mbare/savanna: matchElevation 37.8°
    }

    // Grid mesh over a parameter space (xz(i, j) = world xz), heights from a world height function. Vertex colour r = cavity
    // AO, g = sun shadow ray-marched over H (the backdrop is beyond the shadow distance), like CtMassif.
    static Mesh B05Grid(string name, int nu, int nv, System.Func<int, int, Vector2> xz, System.Func<float, float, float> H, Vector3 origin, Vector3 toSun, float aoScale)
    {
        var v = new Vector3[nu * nv]; var col = new Color[nu * nv]; var uv = new Vector2[nu * nv];
        for (int i = 0; i < nu; i++)
            for (int j = 0; j < nv; j++)
            {
                var p = xz(i, j); float h = H(p.x, p.y); int k = i * nv + j;
                v[k] = new Vector3(p.x - origin.x, h - origin.y, p.y - origin.z); uv[k] = p / 100f;
                float occ = 0f;
                foreach (float r in new[] { 0.35f * aoScale, aoScale, 2.4f * aoScale })
                    for (int a = 0; a < 6; a++) occ += Mathf.Max(0f, H(p.x + Mathf.Cos(a * 1.047f) * r, p.y + Mathf.Sin(a * 1.047f) * r) - h) / r;
                float ao = 1f / (1f + occ * 0.22f);
                float sh = 1f, t = aoScale * 0.15f;
                for (int s = 0; s < 22 && sh > 0f; s++, t *= 1.21f)
                {
                    Vector3 q = new Vector3(p.x, h, p.y) + toSun * t;
                    sh = Mathf.Min(sh, Mathf.Clamp01(0.5f + (q.y - H(q.x, q.z)) / (t * 0.26f)));
                }
                col[k] = new Color(ao, sh, 0f, 1f);
            }
        var tris = new List<int>((nu - 1) * (nv - 1) * 6);
        for (int i = 0; i < nu - 1; i++) for (int j = 0; j < nv - 1; j++)
        {
            int a = i * nv + j, b = (i + 1) * nv + j, c = a + 1, d = b + 1;
            tris.AddRange(new[] { a, c, b, b, c, d });
        }
        var m = new Mesh { name = name, indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.vertices = v; m.colors = col; m.uv = uv; m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        // winding: make the normals face up (param spaces differ in handedness)
        if (m.normals.Length > 0 && m.normals.Average(nn => nn.y) < 0f) { tris.Reverse(); m.SetTriangles(tris, 0); m.RecalculateNormals(); }
        m.RecalculateBounds();
        return SaveMesh(m, name);
    }

    static Texture2D b05Noise;
    static Material B05Rock(string name, Color lit, Color dark, Color warm, Color veg, Color vegDark, float vegTop, float vegSlope, float strata, float tilt, Color haze, float fogMix, float hazeTop, float hazeAmt)
    {
        var sh = Shader.Find("Sunscar/BackdropRock"); if (!sh) throw new System.Exception("Sunscar/BackdropRock shader missing");
        var m = new Material(sh) { name = name };
        if (!b05Noise) b05Noise = CtNoiseTex();
        m.SetTexture("_NoiseTex", b05Noise);
        m.SetColor("_RockA", lit); m.SetColor("_RockB", dark); m.SetColor("_Warm", warm); m.SetColor("_Band", dark);
        m.SetColor("_Veg", veg); m.SetColor("_VegDark", vegDark);
        m.SetFloat("_CliffBase", -999f); m.SetFloat("_BandAmt", 0f); m.SetFloat("_VegTop", vegTop); m.SetFloat("_VegFade", 60f); m.SetFloat("_VegSlope", vegSlope);
        m.SetFloat("_Strata", strata); m.SetFloat("_Tilt", tilt); m.SetFloat("_Bump", 2.5f);
        m.SetColor("_HazeColor", haze); m.SetFloat("_FogMix", fogMix); m.SetFloat("_HazeTop", hazeTop); m.SetFloat("_HazeAmt", hazeAmt);
        return Save(m, name);
    }

    static GameObject B05Piece(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos)
    {
        var go = new GameObject(name); go.transform.SetParent(parent); go.transform.position = pos;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off; mr.receiveShadows = false;
        return go;
    }

    // Granite whaleback: an irregular outline, a steep-flanked dome profile, onion-skin exfoliation sheets on the upper part,
    // fracture noise, a few tor lumps. Below ground outside the outline (the skirt buries the edge).
    static float B05Dome(float x, float z, Vector3 c, float rx, float rz, float h, float yawDeg, float seed)
    {
        float yr = yawDeg * Mathf.Deg2Rad, cs = Mathf.Cos(yr), sn = Mathf.Sin(yr);
        float lx = (x - c.x) * cs - (z - c.z) * sn, lz = (x - c.x) * sn + (z - c.z) * cs;
        float ang = Mathf.Atan2(lz / rz, lx / rx);
        float rr = 1f + 0.36f * (B05Fbm(Mathf.Cos(ang) * 1.4f, Mathf.Sin(ang) * 1.4f, 3, seed) - 0.5f);
        float d = Mathf.Sqrt((lx / rx) * (lx / rx) + (lz / rz) * (lz / rz)) / rr;
        float prof = d < 1f ? Mathf.Pow(Mathf.Cos(d * Mathf.PI * 0.5f), 0.7f) : -(d - 1f) * 1.2f;
        float hh = h * prof;
        float up = Mathf.Clamp01(prof * 1.6f);
        float step = h * 0.085f, tq = hh / step, fl = Mathf.Floor(tq), fr = tq - fl;
        hh = Mathf.Lerp(hh, (fl + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, fr))) * step, 0.6f * up);   // sheet ledges
        hh += (B05Fbm(x * 0.012f, z * 0.012f, 4, seed) - 0.5f) * h * 0.22f * Mathf.Clamp01(prof + 0.3f);
        hh += B05Ridged(x * 0.03f, z * 0.03f, 3, seed + 3f) * h * 0.10f * up;                                          // fractures / gullies
        for (int t = 0; t < 4; t++)
        {   // tors: rounded lumps on the crest and shoulders
            float ta = seed * 1.7f + t * 2.1f, tr = 0.15f + 0.5f * Mathf.Repeat(seed * 0.37f + t * 0.29f, 1f);
            float tx = Mathf.Cos(ta) * tr * rx, tz = Mathf.Sin(ta) * tr * rz;
            float dd = ((lx - tx) * (lx - tx) + (lz - tz) * (lz - tz)) / (rx * rx * 0.03f);
            hh += h * (0.14f - t * 0.02f) * Mathf.Exp(-dd) * up;
        }
        return c.y + hh;
    }

    // own granite copies of the boulder pack's materials (blue-grey albedo → warm grey Harare granite; tone 2 = lichen ochre)
    static Dictionary<(Material, int), Material> b05Gran;
    static Material[] svGran;
    static void B05Granite(GameObject g, int tone, string prefix)
    {
        if (prefix == "Svd" && BuildScene.B10Enabled)
        {   // B10 (A036): Matobo granite: grey-brown with a warm (not cream) cast; pale ochre lichen from the detail map
            if (svGran == null || svGran.Any(x => !x))
            {
                var mul = new[] { new Color(1.05f, 1.0f, 0.94f), new Color(0.96f, 0.94f, 0.92f), new Color(1.10f, 1.0f, 0.86f) };
                svGran = new[] { B6GraniteMat(0, "Svd", mul), B6GraniteMat(1, "Svd", mul), B6GraniteMat(2, "Svd", mul) };
            }
            foreach (var r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterials = Enumerable.Repeat(svGran[tone % 3], r.sharedMaterials.Length).ToArray();
            return;
        }
        foreach (var r in g.GetComponentsInChildren<Renderer>())
        {
            var ms = r.sharedMaterials;
            for (int q = 0; q < ms.Length; q++)
            {
                if (!ms[q]) continue;
                if (!b05Gran.TryGetValue((ms[q], tone), out var gm))
                {
                    gm = new Material(ms[q]);
                    Color c = tone == 0 ? new Color(0.96f, 0.89f, 0.82f) : tone == 1 ? new Color(0.8f, 0.75f, 0.7f) : new Color(1.0f, 0.88f, 0.68f);
                    foreach (string pn in new[] { "baseColorFactor", "_BaseColor", "_Color" }) if (gm.HasProperty(pn)) gm.SetColor(pn, c);
                    gm.enableInstancing = true;
                    b05Gran[(ms[q], tone)] = Save(gm, $"{prefix}GraniteBoulder{b05Gran.Count}");
                }
                ms[q] = gm;
            }
            r.sharedMaterials = ms;
        }
    }
    // backdrop props: no LOD cull (they are 300-700 m away), LOD0 only
    static void B05NoLod(GameObject g)
    {
        var lg = g.GetComponent<LODGroup>(); if (lg) Object.DestroyImmediate(lg);
        var l1 = g.transform.Find("LOD1"); if (l1) Object.DestroyImmediate(l1.gameObject);
    }
    static Bounds B05Bounds(GameObject g)
    {
        var rs = g.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds); return b;
    }
    // one boulder model of about `size` metres, sunk `sink` of its height, LOD cull off (backdrop scale)
    static GameObject B05Boulder(string key, Vector3 basePos, float size, float yaw, float sink, int tone, Transform parent, string prefix)
    {
        var go = SceneryAssets.Place(key, basePos, yaw, 1f, parent);
        if (!go) return null;
        B05NoLod(go);
        var b = B05Bounds(go);
        if (b.size.y > 1.3f * Mathf.Max(b.size.x, b.size.z))
        {   // the pack's tall rocks read as standing stones at kopje scale: lay them on their side (granite core-stones are rounded, wider than tall)
            go.transform.rotation = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(88f, 0, 0);
            b = B05Bounds(go);
        }
        float s = size / Mathf.Max(0.2f, Mathf.Max(b.size.y * 1.25f, Mathf.Max(b.size.x, b.size.z)));
        go.transform.localScale = Vector3.one * s;
        b = B05Bounds(go);
        go.transform.position += Vector3.up * (basePos.y - b.min.y - b.size.y * sink);
        foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; }
        B05Granite(go, tone, prefix);
        return go;
    }
    // balancing stack: a base boulder, 1–2 smaller ones perched off-centre on top (Chiremba / Epworth)
    static int B05Stack(Vector3 p, float size, int levels, System.Random rng, Transform parent, string prefix)
    {
        string[] bk = { "boulder_03", "boulder_04", "boulder_05", "boulder_09" };
        int n = 0; float y = p.y; Vector3 at = p;
        for (int l = 0; l < levels; l++)
        {
            float sz = size * (l == 0 ? 1f : l == 1 ? 0.72f : 0.5f);
            var go = B05Boulder(bk[rng.Next(4)], new Vector3(at.x, y, at.z), sz, (float)rng.NextDouble() * 360f, l == 0 ? 0.22f : 0.06f, rng.Next(3), parent, prefix);
            if (!go) break;
            n++; var b = B05Bounds(go);
            y = b.max.y - b.size.y * 0.08f;
            at = new Vector3(b.center.x, 0, b.center.z) + new Vector3((float)rng.NextDouble() - 0.5f, 0, (float)rng.NextDouble() - 0.5f) * sz * 0.35f;
        }
        return n;
    }

    // ---------------- CBD towers (facade atlas) ----------------
    sealed class B05Mesh
    {
        public List<Vector3> v = new List<Vector3>(); public List<Vector3> n = new List<Vector3>(); public List<Color> c = new List<Color>();
        public List<Vector2> uv = new List<Vector2>(); public List<Vector2> cell = new List<Vector2>(); public List<int> t = new List<int>();
        public void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector2 uva, Vector2 uvc, Vector2 cl, Color col)
        {   // a b = bottom (left → right seen from outside), cc d = top (right, left)
            int k = v.Count; var nn = Vector3.Cross(d - a, b - a).normalized;
            v.Add(a); v.Add(b); v.Add(cc); v.Add(d);
            for (int q = 0; q < 4; q++) { n.Add(nn); c.Add(col); cell.Add(cl); }
            uv.Add(uva); uv.Add(new Vector2(uvc.x, uva.y)); uv.Add(uvc); uv.Add(new Vector2(uva.x, uvc.y));
            t.AddRange(new[] { k, k + 3, k + 2, k, k + 2, k + 1 });
        }
        public void Tri(Vector3 a, Vector3 b, Vector3 d, Color col)
        {
            int k = v.Count; var nn = Vector3.Cross(d - a, b - a).normalized;
            v.Add(a); v.Add(b); v.Add(d);
            for (int q = 0; q < 3; q++) { n.Add(nn); c.Add(col); cell.Add(new Vector2(-1, -1)); uv.Add(Vector2.zero); }
            t.AddRange(new[] { k, k + 2, k + 1 });
        }
        // box tier: centre xz, half sizes, yaw, y0..y1; facade from cell (col,row) at bayW x floorH; plain cap
        public void Box(Vector3 c0, float hw, float hd, float yaw, float y0, float y1, Vector2 cl, float bayW, float floorH, Color tint, Color roof, bool cap = true)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            Vector3 P(float x, float y, float z) => c0 + q * new Vector3(x, 0, z) + Vector3.up * y;
            Vector3[] cr = { P(-hw, 0, -hd), P(hw, 0, -hd), P(hw, 0, hd), P(-hw, 0, hd) };   // CCW from above → outward faces
            for (int s = 0; s < 4; s++)
            {
                Vector3 a = cr[s], b = cr[(s + 1) % 4];
                float w = Vector3.Distance(a, b); float bays = Mathf.Max(1f, Mathf.Round(w / bayW));
                var a0 = new Vector3(a.x, y0, a.z); var b0 = new Vector3(b.x, y0, b.z);
                var a1 = new Vector3(a.x, y1, a.z); var b1 = new Vector3(b.x, y1, b.z);
                if (cl.x < 0) Quad(a0, b0, b1, a1, Vector2.zero, Vector2.one, cl, tint);
                else Quad(a0, b0, b1, a1, new Vector2(0, y0 / floorH), new Vector2(bays, y1 / floorH), cl, tint);
            }
            if (cap)
            {
                var t0 = new Vector3(cr[0].x, y1, cr[0].z); var t1 = new Vector3(cr[1].x, y1, cr[1].z); var t2 = new Vector3(cr[2].x, y1, cr[2].z); var t3 = new Vector3(cr[3].x, y1, cr[3].z);
                Quad(t0, t1, t2, t3, Vector2.zero, Vector2.one, new Vector2(-1, -1), roof);
            }
        }
        public void Cyl(Vector3 c0, float r, float y0, float y1, int seg, Color col, float rTop = -1f)
        {
            if (rTop < 0f) rTop = r;
            for (int k = 0; k < seg; k++)
            {
                float a0 = k * Mathf.PI * 2f / seg, a1 = (k + 1) * Mathf.PI * 2f / seg;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                // outward face: seen from outside, d0 is on the left of d1
                Quad(c0 + d0 * r + Vector3.up * y0, c0 + d1 * r + Vector3.up * y0, c0 + d1 * rTop + Vector3.up * y1, c0 + d0 * rTop + Vector3.up * y1, Vector2.zero, Vector2.one, new Vector2(-1, -1), col);
            }
        }
        public Mesh Build(string name)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv); m.SetUVs(1, cell); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }
    }

    static Texture2D B05Atlas()
    {
        const string dir = "Assets/SunscarRun/Art/Textures/Campaign";
        string src = "HDStaging/campaign/cbd_facade_atlas/cbd_facade_atlas_1024.png", dst = dir + "/cbd_facade_atlas_1024.png";
        if (!File.Exists(dst))
        {
            if (!File.Exists(src)) throw new System.Exception("F8 facade atlas missing: " + src);
            Directory.CreateDirectory(dir); File.Copy(src, dst);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport);
        }
        var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
        if (ti && (ti.alphaIsTransparency || ti.anisoLevel != 4 || ti.maxTextureSize != 1024 || ti.wrapMode != TextureWrapMode.Clamp))
        {
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.alphaIsTransparency = false; ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 4; ti.maxTextureSize = 1024; ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
    }
    static Material B05FacadeMat(string name, Texture2D atlas, Color haze, Color glassSky, float hazeStart, float hazeEnd, float hazeMax, float fogMix)
    {
        var sh = Shader.Find("Sunscar/CbdFacade"); if (!sh) throw new System.Exception("Sunscar/CbdFacade shader missing");
        var m = new Material(sh) { name = name };
        m.SetTexture("_Atlas", atlas); m.SetColor("_HazeColor", haze); m.SetColor("_GlassSky", glassSky);
        m.SetFloat("_HazeStart", hazeStart); m.SetFloat("_HazeEnd", hazeEnd); m.SetFloat("_HazeMax", hazeMax); m.SetFloat("_FogMix", fogMix);
        return Save(m, name);
    }

    // one tower: kind 0 plain shaft + roof plant, 1 setback tiers, 2 pyramid crown, 3 slab with a mast, 4 hero RBZ-style
    static void B05Tower(B05Mesh m, Vector3 p, float w, float d, float h, float yaw, int kind, Vector2 cl, Color tint, System.Random rng, bool plant = true)
    {
        Color roof = Color.Lerp(tint, new Color(0.42f, 0.42f, 0.42f), 0.6f);
        Color plantC = new Color(0.55f, 0.55f, 0.54f), dark = new Color(0.16f, 0.18f, 0.2f, 1f);
        float fh = 3.6f, bw = cl.x == 3 ? 6f : 4f;
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var q = Quaternion.Euler(0, yaw, 0);
        float top = h;
        // podium: wider, ribbon glazing
        float pod = Mathf.Min(h * 0.18f, 4 * fh);
        if (h > 40f) m.Box(p, w * 0.5f + 3f, d * 0.5f + 3f, yaw, 0f, pod, new Vector2(2, 1), 4f, fh, Color.Lerp(tint, Color.white, 0.15f), roof);
        switch (kind)
        {
            case 1:
            {
                float h1 = Mathf.Round(h * 0.62f / fh) * fh, h2 = Mathf.Round(h * 0.86f / fh) * fh;
                m.Box(p, w * 0.5f, d * 0.5f, yaw, 0f, h1, cl, bw, fh, tint, roof);
                m.Box(p, w * 0.4f, d * 0.4f, yaw, h1, h2, cl, bw, fh, tint, roof);
                m.Box(p, w * 0.28f, d * 0.3f, yaw, h2, h, cl, bw, fh, tint, roof);
                break;
            }
            case 2:
            {
                m.Box(p, w * 0.5f, d * 0.5f, yaw, 0f, h, cl, bw, fh, tint, roof, false);
                Vector3 apex = p + Vector3.up * (h + Mathf.Min(w, d) * 0.55f);
                Vector3[] cr = { p + q * new Vector3(-w / 2, 0, -d / 2), p + q * new Vector3(w / 2, 0, -d / 2), p + q * new Vector3(w / 2, 0, d / 2), p + q * new Vector3(-w / 2, 0, d / 2) };
                for (int s = 0; s < 4; s++) m.Tri(cr[s] + Vector3.up * h, cr[(s + 1) % 4] + Vector3.up * h, apex, dark);
                top = apex.y; plant = false;
                break;
            }
            case 3:
            {
                m.Box(p, w * 0.5f, d * 0.5f, yaw, 0f, h, cl, bw, fh, tint, roof);
                m.Box(p + q * new Vector3(w * 0.2f, 0, 0), 0.6f, 0.6f, yaw, h, h + R(14f, 26f), new Vector2(-1, -1), 1f, 1f, new Color(0.75f, 0.74f, 0.72f), roof);
                break;
            }
            case 4:
            {   // hero: tall slim shaft with vertical ribbons, a set-back crown with a lantern and a mast
                m.Box(p, w * 0.5f, d * 0.5f, yaw, 0f, h * 0.9f, cl, bw, fh, tint, roof);
                m.Box(p, w * 0.36f, d * 0.36f, yaw, h * 0.9f, h, new Vector2(0, 3), 4f, fh, tint, roof);
                m.Box(p, w * 0.2f, d * 0.2f, yaw, h, h + 6f, new Vector2(-1, -1), 1f, 1f, Color.Lerp(tint, Color.white, 0.2f), roof);
                m.Box(p, 0.5f, 0.5f, yaw, h + 6f, h + 30f, new Vector2(-1, -1), 1f, 1f, new Color(0.8f, 0.78f, 0.76f), roof);
                plant = false; break;
            }
            default: m.Box(p, w * 0.5f, d * 0.5f, yaw, 0f, h, cl, bw, fh, tint, roof); break;
        }
        if (plant)
        {   // roof plant: lift motor room, water tanks, a/c boxes
            int np = 2 + rng.Next(3);
            for (int k = 0; k < np; k++)
            {
                Vector3 o = q * new Vector3(R(-w * 0.3f, w * 0.3f), 0, R(-d * 0.3f, d * 0.3f));
                float ph = R(2f, 5.5f);
                float tTop = kind == 1 ? top : h;
                float sx = kind == 1 ? Mathf.Min(R(1.5f, 4f), w * 0.12f) : R(1.5f, 4.5f);
                m.Box(p + (kind == 1 ? o * 0.35f : o), sx, R(1.5f, 3.5f), yaw, tTop, tTop + ph, new Vector2(-1, -1), 1f, 1f, plantC, plantC);
            }
        }
    }

    static string B05Mbare(List<Vector3> center)
    {
        var log = new StringBuilder();
        b05Gran = new Dictionary<(Material, int), Material>(); b05Noise = null;
        var back = GameObject.Find("Backdrop").transform;
        Vector3 toSun = B05ToSun();
        Color haze = Palette.Hex("#C8D2D2");   // = SceneryV2 mbare fog
        // ---- Harare Kopje: granite dome 330 x 230 m, ~78 m, crowned with boulder stacks; scrub (msasa) on the gentle slopes ----
        Vector3 kc = new Vector3(-640f, -6f, 560f);
        float krx = 170f, krz = 118f, kh = 78f, kyaw = 24f, kseed = 4.2f;
        System.Func<float, float, float> KH = (x, z) => B05Dome(x, z, kc, krx, krz, kh, kyaw, kseed);
        int kn = 120;
        var kmesh = B05Grid("MbHarareKopje", kn, kn, (i, j) => new Vector2(kc.x + (i / (kn - 1f) - 0.5f) * krx * 2.9f, kc.z + (j / (kn - 1f) - 0.5f) * krx * 2.9f), KH, kc, toSun, 22f);
        var kmat = B05Rock("MbdKopjeGranite", Palette.Hex("#A9A196"), Palette.Hex("#4E4A44"), Palette.Hex("#9C8E7E"), Palette.Hex("#525638"), Palette.Hex("#2C321E"), kc.y + kh * 0.62f, 0.80f, 0.06f, 0.15f, haze, 0.55f, 60f, 0.25f);
        B05Piece("Harare Kopje (granite dome)", back, kmesh, kmat, kc);
        // boulder crown: stacks on the crest and shoulders, a balancing stack on the skyline
        var rng = new System.Random(2603);
        int nb = 0;
        var kopRoot = new GameObject("Harare Kopje Boulders").transform; kopRoot.SetParent(back);
        for (int k = 0; k < 22 && UseModel("boulder_04"); k++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f, rr = Mathf.Sqrt((float)rng.NextDouble()) * 0.62f;
            float yr = kyaw * Mathf.Deg2Rad;
            float lx = Mathf.Cos(a) * rr * krx, lz = Mathf.Sin(a) * rr * krz;
            float x = kc.x + lx * Mathf.Cos(yr) + lz * Mathf.Sin(yr), z = kc.z - lx * Mathf.Sin(yr) + lz * Mathf.Cos(yr);
            float y = KH(x, z);
            if (y < kc.y + kh * 0.35f) continue;
            float sz = k < 4 ? 24f + (float)rng.NextDouble() * 10f : 12f + (float)rng.NextDouble() * 12f;
            nb += B05Stack(new Vector3(x, y, z), sz, k == 0 ? 3 : k < 3 ? 2 : 1, rng, kopRoot, "Mbd");
        }
        // scrub in the cracks: bush models ×3–5 (msasa / mukwa scrub reads as dark clumps at 650 m)
        int nbush = 0;
        string[] bushes = { "bush_big_1", "bush_big_2", "bush_big_4", "bush_medium_1" };
        for (int t = 0; t < 400 && nbush < 30 && UseModel("bush_big_1"); t++)
        {
            float x = kc.x + ((float)rng.NextDouble() - 0.5f) * krx * 2.2f, z = kc.z + ((float)rng.NextDouble() - 0.5f) * krz * 2.2f;
            float y = KH(x, z);
            float yx = KH(x + 4f, z) - y, yz = KH(x, z + 4f) - y;
            float slope = Mathf.Sqrt(yx * yx + yz * yz) / 4f;
            if (y < -1f || slope > 0.55f || y > kc.y + kh * 0.85f) continue;
            var go = SceneryAssets.Place(bushes[nbush % 4], new Vector3(x, y - 0.6f, z), (float)rng.NextDouble() * 360f, 3.2f + (float)rng.NextDouble() * 2.2f, kopRoot);
            if (!go) continue;
            B05NoLod(go);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            nbush++;
        }
        log.AppendLine($"B05 Harare Kopje: granite dome {kmesh.vertexCount} verts ({krx * 2:F0}x{krz * 2:F0} m, {kh:F0} m) at ({kc.x:F0},{kc.z:F0}), {nb} boulder models in stacks (1 balancing x3), {nbush} scrub clumps, 0 primitives");

        // ---- Harare CBD: 3 layers of facade-atlas towers ----
        var atlas = B05Atlas();
        Color glassSky = Palette.Hex("#9FB6C8");
        var matMain = B05FacadeMat("MbdCbdMain", atlas, haze, glassSky, 250f, 1300f, 0.42f, 0.55f);
        var matFar = B05FacadeMat("MbdCbdFar", atlas, haze, glassSky, 300f, 1300f, 0.68f, 0.8f);
        var matNear = B05FacadeMat("MbdCbdNear", atlas, haze, glassSky, 200f, 1300f, 0.3f, 0.5f);
        Color[] tints = { Palette.Hex("#D8CFC0"), Palette.Hex("#C9C1B2"), Palette.Hex("#BDB7AA"), Palette.Hex("#D6C6A8"), Palette.Hex("#B9BDBA"), Palette.Hex("#CDBBA0"), Palette.Hex("#E0D8C8") };
        var crng = new System.Random(1890);
        float CR(float a, float b) => a + (float)crng.NextDouble() * (b - a);
        var landmarks = new List<Sv2Landmark>();
        // main cluster (z 650–800): 4 heroes + fillers; heights peak in the middle like the real CBD (Kopje west, Avenues east)
        var main = new B05Mesh();
        var heroes = new (Vector3 p, float w, float d, float h, float yaw, int kind, Vector2 cl, Color tint, string name)[]
        {
            (new Vector3(-150f, 0, 700f), 24f, 22f, 120f, 8f, 4, new Vector2(2, 0), Palette.Hex("#D9D0BE"), "CBD hero tower (reserve bank)"),
            (new Vector3(-40f, 0, 735f), 26f, 26f, 102f, -6f, 0, new Vector2(0, 0), Palette.Hex("#B9BDBA"), "CBD hero tower (dark glass)"),
            (new Vector3(-270f, 0, 690f), 44f, 15f, 88f, 14f, 3, new Vector2(3, 3), Palette.Hex("#D6C6A8"), "CBD hero slab (louvres)"),
            (new Vector3(70f, 0, 760f), 28f, 28f, 82f, -12f, 2, new Vector2(1, 2), Palette.Hex("#C9C1B2"), "CBD hero tower (pyramid crown)"),
        };
        foreach (var hr in heroes)
        {
            B05Tower(main, hr.p, hr.w, hr.d, hr.h, hr.yaw, hr.kind, hr.cl, hr.tint, crng);
            landmarks.Add(new Sv2Landmark { name = hr.name, pos = hr.p, height = hr.h, radius = hr.w * 0.6f });
        }
        int nMain = heroes.Length;
        for (int k = 0; k < 34; k++)
        {
            var p = new Vector3(-520f + k * 25f + CR(-8f, 8f), 0, CR(650f, 800f));
            if (heroes.Any(hr => Vector3.Distance(hr.p, p) < hr.w * 0.5f + 22f)) continue;
            float mid = 1f - Mathf.Clamp01(Mathf.Abs(p.x + 100f) / 420f);
            float h = Mathf.Round(CR(20f, 40f) + mid * CR(10f, 45f));
            int kind = crng.NextDouble() < 0.25 ? 1 : crng.NextDouble() < 0.15 ? 3 : 0;
            B05Tower(main, p, CR(16f, 30f), CR(14f, 24f), h, CR(-12f, 12f), kind, new Vector2(crng.Next(4), crng.Next(4)), tints[crng.Next(tints.Length)], crng);
            nMain++;
        }
        // a tower crane over the cluster (the reference photo has one)
        {
            var cp = new Vector3(-95f, 0, 760f); Color cy = Palette.Hex("#D9B23A");
            main.Box(cp, 1.1f, 1.1f, 0f, 0f, 92f, new Vector2(-1, -1), 1f, 1f, cy, cy);
            main.Box(cp + new Vector3(18f, 0, 0), 26f, 0.8f, 0f, 92f, 94f, new Vector2(-1, -1), 1f, 1f, cy, cy);
            main.Box(cp + new Vector3(-9f, 0, 0), 7f, 0.9f, 0f, 90f, 93f, new Vector2(-1, -1), 1f, 1f, new Color(0.45f, 0.45f, 0.44f), cy);
            main.Box(cp, 1.4f, 1.4f, 0f, 94f, 99f, new Vector2(-1, -1), 1f, 1f, cy, cy);
        }
        var mainMesh = SaveMesh(main.Build("MbCbdMain"), "MbCbdMain");
        B05Piece("CBD Skyline (main cluster)", back, mainMesh, matMain, Vector3.zero);
        landmarks.Add(new Sv2Landmark { name = "CBD cluster", pos = new Vector3(-110f, 0, 720f), height = 70f, radius = 200f });
        // far band (z 1000–1250): Avenues and the northern suburbs' towers, hazed into silhouettes
        var far = new B05Mesh(); int nFar = 0;
        for (int k = 0; k < 40; k++)
        {
            var p = new Vector3(-900f + k * 42f + CR(-14f, 14f), 0, CR(1000f, 1250f));
            float h = Mathf.Round(CR(22f, 55f) + (crng.NextDouble() < 0.2 ? CR(20f, 40f) : 0f));
            B05Tower(far, p, CR(18f, 34f), CR(14f, 26f), h, CR(-15f, 15f), crng.NextDouble() < 0.2 ? 1 : 0, new Vector2(crng.Next(4), crng.Next(4)), tints[crng.Next(tints.Length)], crng);
            nFar++;
        }
        B05Piece("CBD Skyline (far band)", back, SaveMesh(far.Build("MbCbdFar"), "MbCbdFar"), matFar, Vector3.zero);
        // near layer (z 430–560): 4–8 storey office blocks / flats in two-tone plaster, only where well clear of the circuit
        var near = new B05Mesh(); int nNear = 0;
        for (int t = 0; t < 60 && nNear < 9; t++)
        {
            var p = new Vector3(CR(-460f, 320f), 0, CR(440f, 580f));
            if (MinDist(p, center) < 190f) continue;
            float h = Mathf.Round(CR(14f, 30f) / 3.6f) * 3.6f;
            B05Tower(near, p, CR(24f, 46f), CR(12f, 18f), h, CR(-20f, 20f), 0, new Vector2(crng.Next(2) + 1, crng.Next(4)), tints[crng.Next(tints.Length)], crng);
            nNear++;
        }
        if (nNear > 0) B05Piece("CBD Skyline (near blocks)", back, SaveMesh(near.Build("MbCbdNear"), "MbCbdNear"), matNear, Vector3.zero);
        log.AppendLine($"B05 Harare CBD: {nMain} main-cluster towers (4 heroes 82-120 m + crane), {nFar} far-band towers (z 1000-1250), {nNear} near blocks; facade atlas F8, 0 primitives, 3 renderers");
        landmarks.Add(new Sv2Landmark { name = "Harare Kopje", pos = kc, height = kh + 20f, radius = krx });
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name == "floodlight" && t.GetComponentInChildren<Renderer>())
                landmarks.Add(new Sv2Landmark { name = "floodlight", pos = t.position, height = B05Bounds(t.gameObject).size.y, radius = 3f });
        // ---- braking zones with no framed landmark: an Epworth-style balancing-rock outcrop on the Kopje Corner approach,
        //      suburban water towers elsewhere (SAD §5.6: water tower / smoke column / tall tree) ----
        var field = new Sv2TrackField(center, (i, side) => 12f, 220f);
        var zones = Sv2Landmarks.Zones(field).Where(z => z.kind == "brake").ToList();
        {   // Kopje Corner approach (arc ~1950, out of the south-west hairpin towards the S/F straight)
            int ia = field.IndexAtArc(1950f); Vector3 ta = field.TangentAtIndex(ia);
            zones.Add(new Sv2Zone { kind = "brake", arc = 1950f, apexArc = 2000f, turnDeg = 0f, eye = field.Point(ia) - ta * 7f + Vector3.up * 2.2f, look = ta, });
        }
        bool Framed(Sv2Zone z) => landmarks.Any(lm => { Sv2Landmarks.View(z, lm, out float yw, out float pt, out float ah, out _); return Mathf.Abs(yw) <= 22f && pt >= 2f && pt <= 15f && ah >= 3f; });
        var towers = new B05Mesh(); int nTow = 0, nOut = 0;
        Color conc = Palette.Hex("#625C53"), tank = Palette.Hex("#566A76"), band = Palette.Hex("#363F44"), rust = Palette.Hex("#57392A");   // B13: weathered, painted (was near-white)
        foreach (var z in zones)
        {
            bool outcrop = Mathf.Approximately(z.arc, 1950f);
            if (!outcrop && Framed(z)) continue;
            bool placed = false;
            foreach (float dist in outcrop ? new[] { 260f, 320f, 220f, 380f } : new[] { 240f, 300f, 200f, 360f, 170f })
            {
                foreach (float yo in new[] { 10f, -10f, 16f, -16f, 4f, -4f, 21f, -21f })
                {
                    float hgt = outcrop ? 34f : 36f;
                    var p = Sv2Landmarks.Frame(z, dist, yo, 4f, 0f, out _);
                    if (Mathf.Abs(p.x + 25f) > 720f || Mathf.Abs(p.z - 200f) > 720f) continue;
                    if (MinDist(p, center) < (outcrop ? 120f : 75f)) continue;
                    if (landmarks.Any(lm => Vector3.Distance(new Vector3(lm.pos.x, 0, lm.pos.z), p) < lm.radius + (outcrop ? 70f : 120f))) continue;
                    if (outcrop)
                    {   // granite whaleback 70 x 50 m with a heap of boulders and a 3-high balancing stack (Chiremba / Epworth)
                        var oc = new Vector3(p.x, -2f, p.z);
                        System.Func<float, float, float> OH = (x, zz) => B05Dome(x, zz, oc, 38f, 27f, 12f, 30f, 8.8f);
                        var om = B05Grid("MbEpworthOutcrop", 56, 56, (i, j) => new Vector2(oc.x + (i / 55f - 0.5f) * 110f, oc.z + (j / 55f - 0.5f) * 110f), OH, oc, toSun, 5f);
                        B05Piece("Balancing Rocks (granite outcrop)", back, om, kmat, oc);
                        nb += B05Stack(new Vector3(p.x, OH(p.x, p.z), p.z), 15f, 3, rng, kopRoot, "Mbd");
                        for (int b = 0; b < 9; b++)
                        {
                            float a = b * 0.7f + (float)rng.NextDouble(), rr = 0.25f + (float)rng.NextDouble() * 0.55f;
                            float x = p.x + Mathf.Cos(a) * rr * 38f, zz = p.z + Mathf.Sin(a) * rr * 27f;
                            if (B05Boulder(new[] { "boulder_03", "boulder_04", "boulder_05", "boulder_09" }[rng.Next(4)], new Vector3(x, OH(x, zz), zz), 7f + (float)rng.NextDouble() * 7f, (float)rng.NextDouble() * 360f, 0.3f, rng.Next(3), kopRoot, "Mbd")) nb++;
                        }
                        landmarks.Add(new Sv2Landmark { name = "Balancing Rocks", pos = p, height = hgt, radius = 38f });
                        nOut++;
                    }
                    else
                    {   // elevated concrete water tank: column, tank with a steel band, conical cap
                        var q0 = new Vector3(p.x, 0f, p.z);
                        // B13: 6 splayed concrete legs + 2 ring beams + a central riser pipe (was one plain white column)
                        towers.Cyl(q0, 0.9f, -1f, 25f, 8, band);
                        for (int lg = 0; lg < 6; lg++)
                        {
                            float la = lg * 60f * Mathf.Deg2Rad;
                            for (int sg = 0; sg < 5; sg++)
                            {
                                float y0 = -1f + sg * 5.2f, rr0 = Mathf.Lerp(6.2f, 4.6f, (y0 + 1f) / 26f);
                                towers.Cyl(q0 + new Vector3(Mathf.Cos(la), 0, Mathf.Sin(la)) * rr0, 0.55f, y0, y0 + 5.4f, 6, conc);
                            }
                        }
                        towers.Cyl(q0, 5.9f, 9.5f, 10.1f, 12, conc, 5.4f);
                        towers.Cyl(q0, 5.4f, 18.0f, 18.6f, 12, conc, 4.9f);
                        towers.Cyl(q0, 5.0f, 25f, 26.5f, 12, conc, 7.6f);
                        towers.Cyl(q0, 7.6f, 26.5f, 34f, 16, tank);
                        towers.Cyl(q0, 7.7f, 31.5f, 32.6f, 16, band);
                        towers.Cyl(q0, 7.6f, 34f, 37f, 16, rust, 0.6f);
                        landmarks.Add(new Sv2Landmark { name = "water tower", pos = p, height = hgt, radius = 8f });
                        nTow++;
                    }
                    placed = true; break;
                }
                if (placed) break;
            }
        }
        // perf (A/B p95 +1.5 ms): kopje boulders + scrub static-batched, no probes
        foreach (var r in kopRoot.GetComponentsInChildren<Renderer>()) { r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.receiveShadows = false; r.shadowCastingMode = ShadowCastingMode.Off; }
        foreach (var t in kopRoot.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        if (nTow > 0) B05Piece("Water Towers", back, SaveMesh(towers.Build("MbWaterTowers"), "MbWaterTowers"), Mat("MbWaterTowerConcrete", Palette.Hex("#7A746B"), null, Vector2.one, 0.12f), Vector3.zero);   // B13: lit grey concrete (the facade shader rendered them as white blobs)
        log.AppendLine($"B05 Mbare sightlines: {nOut} balancing-rock outcrop (Kopje Corner approach), {nTow} water towers for braking zones with no framed landmark");
        log.Append(B05Audit("mbare", center, landmarks));
        return log.ToString();
    }

    static string B05Audit(string id, List<Vector3> center, List<Sv2Landmark> lms)
    {
        var f = new Sv2TrackField(center, (i, side) => 12f, 220f);
        var zones = Sv2Landmarks.Zones(f);
        return $"B05 {id} " + Sv2Landmarks.Audit(zones, lms);
    }

    // Savanna: hero granite kopjes framed from the braking zones + two escarpment rings (near 1.15 km, far 2.0 km)
    static string B05Savanna(Transform scenery, List<Vector3> center, List<Vector3> tangents, float keepOut)
    {
        var log = new StringBuilder();
        if (b05Gran == null) b05Gran = new Dictionary<(Material, int), Material>();
        b05Noise = null;
        var root = new GameObject("Backdrop (B05)").transform;
        Vector3 toSun = B05ToSun();
        Color haze = Palette.Hex("#CAD4D2");   // = SceneryV2 savanna fog
        // ---- escarpment rings ----
        System.Func<float, float, float> Ring(float r0, float rc, float r1, float hBase, float hMin, float hMax, float seed, float y0)
        {
            return (x, z) =>
            {
                float r = Mathf.Sqrt(x * x + z * z), th = Mathf.Atan2(z, x);
                float cx = Mathf.Cos(th) * 3f, cz = Mathf.Sin(th) * 3f;   // seamless around the ring
                float crest = hMin + (hMax - hMin) * Mathf.Pow(B05Fbm(cx + seed, cz, 4, seed), 1.4f) * 1.6f;
                crest += hBase * B05Ridged(cx * 4f, cz * 4f + seed, 4, seed);
                crest *= 0.45f + 0.55f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.62f, B05Fbm(cx * 0.6f - seed, cz * 0.6f, 2, seed * 2f)));   // saddles / gaps
                float rcj = rc + (B05Fbm(cx * 1.5f, cz * 1.5f + seed, 3, seed) - 0.5f) * (r1 - r0) * 0.4f;
                float u = r < rcj ? Mathf.InverseLerp(r0, rcj, r) : 1f - Mathf.InverseLerp(rcj, r1, r) * 0.75f;
                float prof = r < rcj ? Mathf.Pow(Mathf.SmoothStep(0f, 1f, u), 1.7f) : u;
                float spur = (B05Ridged(x * 0.004f + seed, z * 0.004f, 3, seed) - 0.4f) * crest * 0.25f * Mathf.Clamp01(prof * 2f);
                return y0 + (crest * prof + spur) * (r > r1 * 0.995f ? 0.2f : 1f);
            };
        }
        int nu = 420;
        System.Func<int, int, Vector2> Polar(float r0, float r1, int nv) => (i, j) =>
        {
            float th = i / (nu - 1f) * Mathf.PI * 2f; float r = Mathf.Lerp(r0, r1, j / (nv - 1f));
            return new Vector2(Mathf.Cos(th) * r, Mathf.Sin(th) * r);
        };
        var nearH = Ring(760f, 1100f, 1450f, 45f, 70f, 150f, 3.1f, 6f);
        var farH = Ring(1650f, 2050f, 2500f, 70f, 120f, 270f, 7.7f, 10f);
        var nearMesh = B05Grid("SvEscarpmentNear", nu, 18, Polar(760f, 1450f, 18), nearH, Vector3.zero, toSun, 60f);
        var farMesh = B05Grid("SvEscarpmentFar", nu, 12, Polar(1650f, 2500f, 12), farH, Vector3.zero, toSun, 90f);
        // bush-covered highveld ridges with granite on the steep faces; value bands: near darker, far paler and bluer (hwange_landscape)
        var nearMat = B05Rock("SvdEscarpmentNear", Palette.Hex("#8F887C"), Palette.Hex("#4A4640"), Palette.Hex("#857C6E"), Palette.Hex("#4F5639"), Palette.Hex("#2B3122"), 2000f, 0.66f, 0.03f, 0.05f, haze, 0.66f, 260f, 0.35f);
        var farMat = B05Rock("SvdEscarpmentFar", Palette.Hex("#8C8A84"), Palette.Hex("#4E4D4C"), Palette.Hex("#807C74"), Palette.Hex("#4C5544"), Palette.Hex("#2F3630"), 2000f, 0.64f, 0.03f, 0.05f, Color.Lerp(haze, Palette.Hex("#AFC2D2"), 0.5f), 0.8f, 400f, 0.45f);
        nearMat.SetFloat("_Ambient", 0.8f); farMat.SetFloat("_Ambient", 0.85f);
        B05Piece("Escarpment (near, 1.2 km)", root, nearMesh, nearMat, Vector3.zero);
        B05Piece("Escarpment (far, 2 km)", root, farMesh, farMat, Vector3.zero);
        log.AppendLine($"B05 Savanna horizon: 26 sphere 'mountains' removed; escarpment rings near (r 760-1450, crest 1.1 km, {nearMesh.vertexCount} verts) + far (r 1650-2500, {farMesh.vertexCount} verts), fog share 0.66 / 0.80");

        // ---- hero kopjes: framed from braking zones (Sv2Landmarks.Frame), 40–70 m, granite dome + boulder crown + candelabra/bush ----
        var field = new Sv2TrackField(center, (i, side) => 12f, 220f);
        var zones = Sv2Landmarks.Zones(field);
        var arcs = new List<float> { 0f }; for (int i = 1; i < center.Count; i++) arcs.Add(arcs[i - 1] + Vector3.Distance(center[i - 1], center[i]));
        Vector3 AtArc(float s, float right)
        {
            int i = 0; while (i < arcs.Count - 1 && arcs[i] < s) i++;
            return center[i] + Vector3.Cross(Vector3.up, tangents[i]).normalized * right;
        }
        // WL1 moments (WildlifeSpawner SV-*): keep the herds off the rocks
        var wild = new List<Vector3> { AtArc(700, 140), AtArc(950, 110), AtArc(350, 170), AtArc(500, 210), AtArc(820, 150), AtArc(1080, 130), AtArc(1110, 150) };
        { int i = 0; while (i < arcs.Count - 1 && arcs[i] < 150f) i++; wild.Add(center[i] + tangents[i].normalized * 135f); }
        var rng = new System.Random(3307);
        var kops = new List<(Vector3 c, float rx, float h)>();
        var lms = new List<Sv2Landmark>();
        int nb = 0, nveg = 0;
        var kroot = new GameObject("Granite Kopjes").transform; kroot.SetParent(root);
        // bare grey-pink granite (Matobo / Epworth), dark bush only on the flats at the foot
        var kmat = B05Rock("SvdKopjeGranite", Palette.Hex("#8C8379"), Palette.Hex("#3E3A35"), Palette.Hex("#8A7C6E"), Palette.Hex("#56603A"), Palette.Hex("#2E3622"), 4f, 0.93f, 0.12f, 0.25f, haze, 0.4f, 20f, 0.1f);
        kmat.SetFloat("_Ambient", 1.1f); kmat.SetFloat("_Bump", 4f);   // shade side reads as grey granite, not a black blob, at 20-60 m
        foreach (var z in zones.Where(z => z.kind == "brake"))
        {
            bool framed = false;
            foreach (var k0 in kops)
            {
                Sv2Landmarks.View(z, new Sv2Landmark { pos = k0.c, height = k0.h, radius = k0.rx }, out float yw, out float pt, out float ah, out _);
                if (Mathf.Abs(yw) <= 22f && pt >= 2f && pt <= 15f && ah >= 3f) framed = true;
            }
            if (framed) continue;
            bool placed = false;
            foreach (float dist in new[] { 300f, 360f, 250f, 420f, 220f })
            {
                foreach (float yo in new[] { 12f, -12f, 18f, -18f, 6f, -6f })
                {
                    float hk = 40f + (float)rng.NextDouble() * 22f;
                    float pitch = Mathf.Atan2(hk * 0.6f - 2.2f, dist) * Mathf.Rad2Deg;
                    var p = Sv2Landmarks.Frame(z, dist, yo, pitch, 0f, out _);
                    float rx = hk * 1.25f;
                    if (Mathf.Abs(p.x) > 720f || Mathf.Abs(p.z) > 720f) continue;
                    if (MinDist(p, center) < keepOut + rx * 1.3f + 25f) continue;
                    if (wild.Any(w => Vector3.Distance(new Vector3(w.x, 0, w.z), p) < rx * 1.3f + 45f)) continue;
                    if (kops.Any(k1 => Vector3.Distance(k1.c, p) < k1.rx + rx + 120f)) continue;
                    kops.Add((p, rx, hk)); placed = true; break;
                }
                if (placed) break;
            }
        }
        string[] bk = { "boulder_03", "boulder_04", "boulder_05", "boulder_09" };
        for (int q = 0; q < kops.Count; q++)
        {
            var (c, rx, hk) = kops[q];
            float domeH = hk * 0.62f, seed = 11f + q * 3.3f, yaw = (float)rng.NextDouble() * 180f;
            rx = hk * 1.0f;
            var cc = new Vector3(c.x, -3f, c.z);
            System.Func<float, float, float> KH = (x, zz) => B05Dome(x, zz, cc, rx, rx * 0.72f, domeH, yaw, seed);
            var mesh = B05Grid($"SvKopje{q}", 64, 64, (i, j) => new Vector2(cc.x + (i / 63f - 0.5f) * rx * 2.9f, cc.z + (j / 63f - 0.5f) * rx * 2.9f), KH, cc, toSun, 8f);
            B05Piece($"Kopje {q} (granite dome)", kroot, mesh, kmat, cc);
            // crown: a heap of big half-buried boulders on the crest and flanks (the kopje's lumpy outline), one balancing pair
            int cnt = 9 + rng.Next(4);
            for (int b = 0; b < cnt && UseModel("boulder_04"); b++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, rr = b == 0 ? 0.08f : 0.15f + (float)rng.NextDouble() * 0.6f;
                float x = c.x + Mathf.Cos(a) * rr * rx, zz = c.z + Mathf.Sin(a) * rr * rx * 0.72f;
                float y = KH(x, zz);
                float sz = b == 0 ? hk * 0.38f : hk * (0.22f + (float)rng.NextDouble() * 0.2f) * (1.1f - rr * 0.6f);
                if (b == 0) nb += B05Stack(new Vector3(x, y, zz), sz, 2, rng, kroot, "Svd");
                else { if (B05Boulder(bk[rng.Next(4)], new Vector3(x, y, zz), sz, (float)rng.NextDouble() * 360f, 0.35f, rng.Next(3), kroot, "Svd")) nb++; }
            }
            // candelabra + bush in the cracks, dry-grass skirt at the foot
            for (int v = 0; v < 14; v++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, rr = 0.35f + (float)rng.NextDouble() * 0.75f;
                float x = c.x + Mathf.Cos(a) * rr * rx, zz = c.z + Mathf.Sin(a) * rr * rx * 0.72f;
                float y = Mathf.Max(0f, KH(x, zz));
                // B10: the gumdrop bush pack is gone; grey-olive scrub mounds + khaki rosemary-willow tufts in the cracks
                string key = v < 3 ? "candelabra" : !B10Enabled ? (v % 2 == 0 ? "bush_big_2" : "bush_medium_3") : v % 2 == 0 ? "fynbos_shrub" : "fynbos_restio";
                if (!UseModel(key)) continue;
                float vs = v < 3 ? 0.9f + (float)rng.NextDouble() * 0.3f : 1.2f + (float)rng.NextDouble() * 1.2f;
                var go = SceneryAssets.Place(key, new Vector3(x, y - 0.3f, zz), (float)rng.NextDouble() * 360f, vs, kroot,
                    key == "fynbos_restio" ? new[] { B10Khaki } : null);
                if (go)
                {
                    if (key == "candelabra" || !B10Enabled) B05NoLod(go); else { B9Cull(go, 0.02f); foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off; }
                    foreach (var col in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
                    nveg++;
                }
            }
            lms.Add(new Sv2Landmark { name = $"Kopje {q}", pos = c, height = hk, radius = rx });
        }
        log.AppendLine($"B05 Savanna kopjes: {kops.Count} granite kopjes (40-62 m) framed from {zones.Count(z => z.kind == "brake")} braking zones, {nb} boulder models, {nveg} candelabra/bushes; " +
                       string.Join(" ", kops.Select(k => $"({k.c.x:F0},{k.c.z:F0} h{k.h:F0})")));
        // existing baobabs as landmarks too (start-grid trio)
        foreach (Transform t in scenery.GetComponentsInChildren<Transform>()) if (t.name == "baobab") lms.Add(new Sv2Landmark { name = "baobab", pos = t.position, height = 18f, radius = 6f });
        log.Append(B05Audit("savanna", center, lms));
        return log.ToString();
    }
}

// ================= SceneryAssets (inlined from AgentScripts/Staging/Scenery/SceneryAssets.cs: script run compiles one file) =================
// SceneryAssets — places the Sketchfab scenery models (trees, kombis, township buildings, market stalls, crowd) from
// BuildScene, replacing the primitive recipes. Staged here (outside Assets) while another agent owns the Editor; see
// docs/SCENERY_INTEGRATION_PLAN.md for the import steps, the per-asset numbers and the replacement table.
//
// `unity command script run --file` compiles ONE file, so this class is meant to be PASTED at the end of
// AgentScripts/BuildScene.cs (its usings are a subset of BuildScene's). It also compiles on its own for the dry run:
//   unity command script run --file AgentScripts/Staging/Scenery/SceneryAssets.cs --entry SceneryAssets.Report --dry-run true
//
// What Place() does, per key (table below):
//   * loads the imported glb prefab from Assets/SunscarRun/Art/Environment/<Name>/<file>.glb (glTFast importer);
//   * keeps only the requested sub-objects (pack modules, one car of the traffic pack, one stall of the market pack);
//   * fits it to a real size (height / length / fixed scale) from its VERTICES (renderer AABBs of rotated parts lie),
//     puts the base centre on the origin (y = 0), applies the import yaw fix so the model's front faces +Z;
//   * static props are baked ONCE per build into one mesh with a submesh per (material, paint channel), cached as
//     Assets/Generated/Scenery/<key>.asset — 1 renderer per placement instead of 27 (kombi) / 205 (fruit stall) / 371
//     (market pack). glTFast meshes are readable (BuildScene.BakeMesh already reads the car meshes);
//   * paints channels with Palette colours through cached MATERIAL VARIANTS (saved .mat assets: serialized with the
//     scene, SRP-Batcher friendly). MaterialPropertyBlocks are NOT saved with a scene; pass usePropertyBlock = true
//     only together with a runtime re-applier (CarPaint does this for cars);
//   * strips colliders (adds a trunk capsule only where the spec asks: Savanna acacias had trunk colliders), sets
//     shadow casting, BatchingStatic where useful, and an optional LODGroup (LOD1 glb or caller renderers, cull %).
// Crowd: PlaceCrowd() samples the walk clip at a per-variant time, bakes the skinned figures into ONE static mesh
// (same idea as the primitive crowd blocks; add the Crowd bob component on the result), or keeps them animated.
//
// Pure editor code: no scene access at load time, nothing runs until called. C# 9-safe (no records/init/new()).

public static class SceneryAssets
{
    public const string ArtEnv = "Assets/SunscarRun/Art/Environment/";
    public const string GenDir = "Assets/Generated/Scenery";
    const string GenMatDir = GenDir + "/Materials";

    public enum Fit { Scale, Height, Length }   // Scale: target is a uniform scale; Length: longest horizontal side

    public class Spec
    {
        public string key, path;
        public Fit fit = Fit.Height;
        public float target = 1f;              // metres (Height / Length) or the uniform scale (Scale)
        public string[] keep;                  // tokens: renderer kept if it or an ancestor matches (null = all)
        public string[] hide;                  // tokens: dropped after keep
        public string carBody;                 // traffic pack: keep this body node + the wheel nodes nearest to it
        public string[][] channels;            // paint channels: tokens per channel (see Match)
        public Color[] defaultPaints;          // used when Place() gets no paints (primer assets must never stay white)
        public bool primer;                    // prepped with prep_retexture.py (near-white primer textures)
        public bool flatChannels;              // painted channels drop their texture entirely (flat colour)
        public bool animated;                  // skinned + Legacy clip; never merged
        public float cull = 0.01f;             // LODGroup cull height (screen fraction); 0 = no LODGroup
        public string lod1Path;                // optional LOD1 glb (same keep/fit rules)
        public float lod1At = 0.12f;           // LOD0 -> LOD1 transition height
        public bool shadows = true;
        public bool staticBatch = true;        // false for meshes repeated many times (instancing / SRP Batcher instead)
        public float yaw;                      // import fix (deg about Y) so the front faces +Z
        public bool alignLongAxisZ;            // rotate so the longest horizontal axis is Z (traffic pack cars)
        public float trunkRadius;              // > 0: CapsuleCollider trunk (Savanna acacias had trunk colliders)
        public System.Action<Transform> prep;  // fix-ups on the temp copy before baking (kombi wheels)
        public string credit;
        public int autoLod0, autoLod1;         // B07: > 0 = simplify LOD0 / build a LOD1 to about this many tris (MeshLodUtility)
        public bool foliage;                   // B07: alpha-clip / transparent leaf materials -> URP Lit cutout, alpha-to-coverage, coverage-kept mips
    }

    // ------------------------------------------------------------------------------------------------------------
    // Asset table. Paths are where the builder imports the files (plan §4). Sizes measured from the glb vertices.
    // ------------------------------------------------------------------------------------------------------------
    static string[] T(params string[] s) { return s; }
    static string[][] C(params string[][] s) { return s; }
    static Color[] P(params Color[] c) { return c; }

    const string CrJac = "JACARANDA_TREE — RokoSama (CC BY 4.0)";
    const string CrAca = "Acacia tree — evolveduk (CC BY 4.0)";
    const string CrKombi = "Low Poly 2013 Toyota HiAce — Alvin.Woodly (CC BY 4.0)";
    const string CrCars = "Generic passenger car pack — comrade1280 (CC BY 4.0)";
    const string CrTown = "Modular Slums — alexferrart3D (CC BY 4.0), repainted";
    const string CrKiosk = "Simple 90's Kiosk — Vagabondare (CC BY 4.0), repainted";
    const string CrCrowd = "Low Detail Animated Crowd — shahriyarshahrabi (CC BY 4.0)";
    const string CrPair = "Ps2 style Senegalese Casamance male and female — humansoftheworld (CC BY 4.0)";
    const string CrFruit = "fruit market stall — Isa_van_den_Bosch (CC BY 4.0)";
    const string CrMarket = "Market Props — shonesplash3 (CC BY 4.0)";

    const string PJac = ArtEnv + "TreeJacaranda/tree_jacaranda_static.glb";      // prep_jacaranda.py --bloom
    const string PJac1 = ArtEnv + "TreeJacaranda/tree_jacaranda_lod1.glb";
    const string PAca = ArtEnv + "TreeAcacia/tree_acacia.glb";
    const string PKombi = ArtEnv + "Kombi/kombi_toyota_hiace.glb";
    const string PCars = ArtEnv + "TrafficCars/traffic_generic_cars.glb";
    const string PTown = ArtEnv + "Township/township_modules.glb";              // prep_retexture.py --preset slums
    const string PKiosk = ArtEnv + "Kiosk/building_kiosk_90s_clean.glb";        // prep_retexture.py --preset kiosk
    const string PCrowd = ArtEnv + "Crowd/people_low_detail_crowd_bright.glb";  // prep_retexture.py --preset crowd
    const string PPair = ArtEnv + "VendorsCasamance/people_casamance_pair.glb";
    const string PFruit = ArtEnv + "MarketStall/prop_fruit_market_stall.glb";
    const string PMarket = ArtEnv + "MarketProps/prop_market_props.glb";

    // Market Props pack: three stalls side by side under node "Market" (polySurfaceNNN groups, no semantic names).
    const string MkProduce = "polySurface433-435,polySurface440-480,polySurface500-511,polySurface544-649";
    const string MkFish = "polySurface436-439,polySurface481,polySurface499,polySurface512-543,polySurface650-651";
    const string MkPottery = "polySurface482-498";

    static Dictionary<string, Spec> specs;
    public static Dictionary<string, Spec> Specs { get { if (specs == null) specs = BuildTable(); return specs; } }

    static Dictionary<string, Spec> BuildTable()
    {
        var l = new List<Spec>();
        // ---- trees (staticBatch off: 20+ copies of 32k-tri meshes would bloat the static batch; SRP Batcher draws them)
        l.Add(new Spec { key = "jacaranda", path = PJac, lod1Path = PJac1, fit = Fit.Height, target = 10f, cull = 0.07f, lod1At = 0.45f,   // B09: 32k LOD0 only up close (Mbare GPU budget)
           
            staticBatch = false, foliage = true, credit = CrJac });
        // B09 (A057): flamboyant (Delonix regia) = the same bipinnate-leaf crown painted flame red; the tinted Sereib broadleaf read brown
        l.Add(new Spec { key = "flamboyant_c", path = PJac, lod1Path = PJac1, fit = Fit.Height, target = 8.5f, cull = 0.045f, lod1At = 0.45f,
            staticBatch = false, foliage = true, channels = C(T("mat:Jacaranda_Crown")), defaultPaints = P(new Color(1f, 0.50f, 0.30f)), credit = CrJac });
        l.Add(new Spec { key = "acacia", path = PAca, fit = Fit.Height, target = 8f, cull = 0.015f, lod1At = 0.10f, staticBatch = false,
            trunkRadius = 0.3f, credit = CrAca });
        // ---- kombi: body material "base" takes the livery; "secondary" (black trim) stays. Front = +Z already.
        //      The BADGE CHROME mesh is the Toyota emblem + HIACE lettering (real brand marks): always hidden (−1.9k tris).
        l.Add(new Spec { key = "kombi", path = PKombi, fit = Fit.Length, target = 4.7f, cull = 0.03f,   /* B09: 17 materials each, Mbare batch budget */ lod1At = 0.10f, staticBatch = false,
            hide = T("HiAce Body_BADGE*"), channels = C(T("mat:base")), defaultPaints = P(Palette.Mbare.LanePaint), prep = KombiWheels, credit = CrKombi });
        // ---- traffic pack (real scale already ~1:1 after the pack's 0.00089 root scale; the turntable disc is dropped)
        foreach (var kv in new[] { ("car_compact", "Compact Body"), ("car_coupe", "Coupe Body"), ("car_hatchback", "Hatchback Body"),
                                   ("car_minivan", "minivan body"), ("car_offroad", "Offroad Body"), ("car_pickup", "Pickup Body"),
                                   ("car_sedan", "Sedan Body"), ("car_sport", "Sport body"), ("car_suv", "SUV Body"), ("car_wagon", "Wagon Body") })
            l.Add(new Spec { key = kv.Item1, path = PCars, carBody = kv.Item2, fit = Fit.Scale, target = 1f, alignLongAxisZ = true,
                hide = T("Cylinder001"), cull = 0.01f, staticBatch = false, credit = CrCars });
        // ---- township modules (2 m cubes; ×1.35 → 2.7 m storeys). Facades face +Z. One material per module, so a
        //      channel = a set of modules. Columns E (open frame E1), F (holed F5) and B (cage grille B2) are not used.
        Color[] town = P(Palette.Mbare.PlasterOchre, Palette.Mbare.TinGalv);
        l.Add(new Spec { key = "township_shop", path = PTown, keep = T("A6_30", "A5_31"), fit = Fit.Scale, target = 1.35f, primer = true,
            channels = C(T("A6_30"), T("A5_31")), defaultPaints = P(Palette.ZimYellow, Palette.Mbare.TinGalv), credit = CrTown });
        l.Add(new Spec { key = "township_house", path = PTown, keep = T("C5_20", "C4_21"), fit = Fit.Scale, target = 1.35f, primer = true,
            channels = C(T("C5_20"), T("C4_21")), defaultPaints = town, credit = CrTown });
        l.Add(new Spec { key = "township_house_gate", path = PTown, keep = T("F6_4"), fit = Fit.Scale, target = 1.35f, primer = true,
            channels = C(T("F6_4")), defaultPaints = P(Palette.Mbare.PlasterMint), credit = CrTown });
        l.Add(new Spec { key = "township_house_steps", path = PTown, keep = T("B5_25"), fit = Fit.Scale, target = 1.35f, primer = true,
            channels = C(T("B5_25")), defaultPaints = P(Palette.Mbare.PlasterTerracotta), credit = CrTown });
        l.Add(new Spec { key = "township_block_a", path = PTown, keep = T("A6_30", "A5_31", "A4_32", "A3_33", "A2_34", "A1_35"), fit = Fit.Scale,
            target = 1.35f, primer = true, channels = C(T("A6_30", "A4_32", "A2_34"), T("A5_31", "A3_33", "A1_35")), defaultPaints = town, credit = CrTown });
        l.Add(new Spec { key = "township_block_c", path = PTown, keep = T("C5_20", "C4_21", "C3_22", "C2_23", "C1_24"), fit = Fit.Scale,
            target = 1.35f, primer = true, channels = C(T("C5_20", "C3_22"), T("C4_21", "C2_23", "C1_24")), defaultPaints = town, credit = CrTown });
        l.Add(new Spec { key = "township_block_g", path = PTown, keep = T("G4_0", "G3_1", "G2_2", "G1_3"), fit = Fit.Scale,
            target = 1.35f, primer = true, channels = C(T("G4_0", "G2_2", "G1_3"), T("G3_1")), defaultPaints = town, credit = CrTown });
        // ---- kiosk (tuckshop). Front (serving windows) = +Z. 5.6 × 4.3 × 6.0 m raw → 3.0 m tall.
        l.Add(new Spec { key = "kiosk", path = PKiosk, fit = Fit.Height, target = 3.0f, primer = true,
            channels = C(T("mat:hots3"), T("mat:met2", "mat:met4"), T("mat:material"), T("mat:metall")),
            defaultPaints = P(Palette.Mbare.PlasterOchre, Palette.ZimYellow, Palette.Mbare.TinGalv, Palette.Mbare.TarpBlue), credit = CrKiosk });
        // ---- market (fronts face -Z in both glbs → yaw 180 so the counter faces +Z = the road; verify in the first shot)
        l.Add(new Spec { key = "fruit_stall", path = PFruit, fit = Fit.Height, target = 2.4f, yaw = 180f, cull = 0.01f, staticBatch = false, credit = CrFruit });
        l.Add(new Spec { key = "market_produce", path = PMarket, keep = Range(MkProduce), fit = Fit.Height, target = 2.6f, yaw = 180f, cull = 0.01f, credit = CrMarket });
        l.Add(new Spec { key = "market_fish", path = PMarket, keep = Range(MkFish), fit = Fit.Height, target = 2.6f, yaw = 180f, cull = 0.01f, credit = CrMarket });
        l.Add(new Spec { key = "market_pottery", path = PMarket, keep = Range(MkPottery), fit = Fit.Height, target = 2.6f, yaw = 180f, cull = 0.01f, credit = CrMarket });
        // ---- people. Crowd rows: 6 figures each, 1.6 m apart (x), facing +Z, walk-in-place clip 1.2 s.
        l.Add(new Spec { key = "crowd_row_front", path = PCrowd, keep = Arm(7, 12), fit = Fit.Height, target = 1.75f, animated = true,
            shadows = false, cull = 0.02f, credit = CrCrowd });
        l.Add(new Spec { key = "crowd_row_mid", path = PCrowd, keep = Arm(1, 6), fit = Fit.Height, target = 1.75f, animated = true,
            shadows = false, cull = 0.02f, credit = CrCrowd });
        l.Add(new Spec { key = "crowd_row_back", path = PCrowd, keep = Arm(13, 18), fit = Fit.Height, target = 1.75f, animated = true,
            shadows = false, cull = 0.02f, credit = CrCrowd });
        // Hero vendors (unlit PS2 style, 566-bone face rigs: keep to a handful). The male's jogger pants (Object_610)
        // have corrupt vertex data in the glb (spans 17 m) and are always hidden: place him behind a counter.
        l.Add(new Spec { key = "vendor_female", path = PPair, keep = T("Armature.F"), fit = Fit.Height, target = 1.7f, animated = true,
            cull = 0.03f, credit = CrPair });
        l.Add(new Spec { key = "vendor_male", path = PPair, keep = T("Armature"), hide = T("Object_610"), fit = Fit.Scale, target = 0.95f,
            animated = true, cull = 0.03f, credit = CrPair });
        var d = new Dictionary<string, Spec>();
        foreach (var s in l) d[s.key] = s;
        Phase23Assets.Register(d);
        RealismAssets.Register(d);   // B07: N1b realism keys (Cape Town pines, fynbos, plaster_house first)
        return d;
    }

    static string[] Arm(int a, int b)
    {
        var r = new List<string>();
        for (int i = a; i <= b; i++) r.Add("Armature." + i.ToString("000"));
        return r.ToArray();
    }

    // "polySurface433-435,polySurface500" -> exact tokens
    static string[] Range(string s)
    {
        var r = new List<string>();
        foreach (var part in s.Split(','))
        {
            int k = 0;
            while (k < part.Length && !char.IsDigit(part[k])) k++;
            string stem = part.Substring(0, k);
            var nums = part.Substring(k).Split('-');
            int a = int.Parse(nums[0]), b = nums.Length > 1 ? int.Parse(nums[1]) : a;
            for (int i = a; i <= b; i++) r.Add(stem + i);
        }
        return r.ToArray();
    }

    public static string[] Credits() { return Specs.Values.Select(s => s.credit).Where(c => !string.IsNullOrEmpty(c)).Distinct().ToArray(); }

    public static bool Available(string key)
    {
        Spec s;
        return Specs.TryGetValue(key, out s) && AssetDatabase.LoadAssetAtPath<GameObject>(s.path) != null;
    }

    // ------------------------------------------------------------------------------------------------------------
    // Baking: one normalised mesh per key per build.
    // ------------------------------------------------------------------------------------------------------------
    class Baked
    {
        public Mesh mesh, lod1;
        public Material[] mats, lod1Mats;
        public int[] channel, lod1Channel;   // per submesh: paint channel (-1 = none)
        public Vector3 size;                 // fitted size (m)
        public float factor;                 // applied uniform scale
        public long tris;
    }

    static readonly Dictionary<string, Baked> baked = new Dictionary<string, Baked>();
    static readonly Dictionary<string, Material> painted = new Dictionary<string, Material>();

    // Call at the start of each track build (BeginTrack) so meshes/materials are re-baked once per build.
    public static void ResetCache() { baked.Clear(); painted.Clear(); }

    static bool Match(string token, string name)
    {
        if (string.IsNullOrEmpty(token) || name == null) return false;
        if (token.EndsWith("*")) return name.StartsWith(token.Substring(0, token.Length - 1), System.StringComparison.OrdinalIgnoreCase);
        return string.Equals(token, name, System.StringComparison.OrdinalIgnoreCase);
    }

    static bool NodeMatch(Transform t, Transform stop, string[] tokens)
    {
        if (tokens == null) return false;
        for (var p = t; p != null && p != stop; p = p.parent)
            foreach (var k in tokens) if (!k.StartsWith("mat:") && Match(k, p.name)) return true;
        return false;
    }

    static int ChannelOf(Spec s, Renderer r, Material m, Transform root)
    {
        if (s.channels == null) return -1;
        for (int c = 0; c < s.channels.Length; c++)
            foreach (var k in s.channels[c])
            {
                if (k.StartsWith("mat:")) { if (m && Match(k.Substring(4), m.name)) return c; }
                else if (NodeMatch(r.transform, root, new[] { k })) return c;
            }
        return -1;
    }

    // Temp copy of the asset with only the wanted renderers left; spec.prep applied. Caller destroys it.
    static GameObject TempCopy(Spec s, string path)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!src) return null;
        var go = (GameObject)Object.Instantiate(src);
        go.name = "tmp " + s.key;
        // keep the prefab root's own rotation + scale: glTFast puts the Sketchfab Z-up root (and the traffic pack's
        // 0.00089 scale) on the prefab root itself; overwriting them lays models on their side / at 1000x.
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, s.yaw, 0) * src.transform.rotation);
        go.transform.localScale = src.transform.localScale;
        Prune(s, go.transform);
        if (s.prep != null) s.prep(go.transform);
        return go;
    }

    static void Prune(Spec s, Transform root)
    {
        HashSet<Transform> carKeep = null;
        if (!string.IsNullOrEmpty(s.carBody)) carKeep = CarParts(root, s.carBody);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            bool keep = s.keep == null || NodeMatch(r.transform, root, s.keep);
            if (carKeep != null) { keep = false; for (var p = r.transform; p != null && p != root; p = p.parent) if (carKeep.Contains(p)) { keep = true; break; } }
            if (keep && NodeMatch(r.transform, root, s.hide)) keep = false;
            if (keep) continue;
            var mf = r.GetComponent<MeshFilter>();
            Object.DestroyImmediate(r);
            if (mf) Object.DestroyImmediate(mf);
        }
        foreach (var col in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
    }

    // Traffic pack: wheels are siblings of the bodies (names repeat between cars), so each wheel node goes to the
    // body whose centre is nearest; the chosen body keeps its own.
    static HashSet<Transform> CarParts(Transform root, string body)
    {
        var bodies = new List<Transform>(); var wheels = new List<Transform>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.GetComponentsInChildren<Renderer>(true).Length == 0) continue;
            if (t.name.StartsWith("Wheel", System.StringComparison.OrdinalIgnoreCase) && t.GetComponent<Renderer>() == null) wheels.Add(t);
            else if (t.name.IndexOf("body", System.StringComparison.OrdinalIgnoreCase) >= 0 && t.GetComponent<Renderer>() == null) bodies.Add(t);
        }
        var keep = new HashSet<Transform>();
        var mine = bodies.FirstOrDefault(b => string.Equals(b.name, body, System.StringComparison.OrdinalIgnoreCase));
        if (mine == null) { Debug.LogWarning("SceneryAssets: car body not found: " + body); return keep; }
        keep.Add(mine);
        foreach (var w in wheels)
        {
            Vector3 wc = Centre(w);
            Transform best = null; float bd = float.MaxValue;
            foreach (var b in bodies) { Vector3 d = Centre(b) - wc; d.y = 0; if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; best = b; } }
            if (best == mine) keep.Add(w);
        }
        return keep;
    }

    static Vector3 Centre(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b.center;
    }

    // Kombi: the source poses the front-right wheel steered ~22° and cambered, the rears cambered ~4.5°. Parked
    // kombis get all four wheels square: left wheels copy the front-left pose, right wheels the same turned 180°.
    static void KombiWheels(Transform root)
    {
        Transform fl = null;
        var wheels = new List<Transform>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (!n.Contains("wheel") || t.GetComponent<Renderer>() != null) continue;
            wheels.Add(t);
            if (n.Contains("front left")) fl = t;
        }
        if (fl == null) { Debug.LogWarning("SceneryAssets: kombi front-left wheel not found; wheels left as imported"); return; }
        Quaternion left = fl.rotation, right = Quaternion.AngleAxis(180f, root.up) * fl.rotation;
        foreach (var w in wheels) if (w != fl) w.rotation = w.name.ToLowerInvariant().Contains("right") ? right : left;
    }

    // Vertex-accurate bounds of the kept renderers in `space` (renderer AABBs of rotated wheels/branches lie).
    static Bounds VertexBounds(GameObject go, Matrix4x4 space, out List<Vector3> horiz)
    {
        bool any = false; var b = new Bounds(); horiz = new List<Vector3>();
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!mf.sharedMesh || !mf.GetComponent<Renderer>()) continue;
            var m = space * mf.transform.localToWorldMatrix;
            var v = mf.sharedMesh.vertices;
            int step = Mathf.Max(1, v.Length / 4000);
            for (int i = 0; i < v.Length; i++)
            {
                var p = m.MultiplyPoint3x4(v[i]);
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                if (i % step == 0) horiz.Add(p);
            }
        }
        foreach (var sm in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!sm.sharedMesh) continue;
            var tmp = new Mesh(); sm.BakeMesh(tmp, false);
            var m = space * Matrix4x4.TRS(sm.transform.position, sm.transform.rotation, Vector3.one);
            foreach (var v in tmp.vertices) { var p = m.MultiplyPoint3x4(v); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); }
            Object.DestroyImmediate(tmp);
        }
        return b;
    }

    // Normalising matrix: yaw-align (optional) → base centre to origin → fit scale.
    static Matrix4x4 Normaliser(Spec s, GameObject go, out Vector3 size, out float factor)
    {
        List<Vector3> pts;
        var rot = Matrix4x4.identity;
        if (s.alignLongAxisZ)
        {
            VertexBounds(go, Matrix4x4.identity, out pts);
            float bestA = 0, bestW = float.MaxValue;
            for (int a = 0; a < 180; a++)
            {
                var q = Quaternion.Euler(0, a, 0); float lo = float.MaxValue, hi = float.MinValue;
                foreach (var p in pts) { float x = (q * p).x; if (x < lo) lo = x; if (x > hi) hi = x; }
                if (hi - lo < bestW) { bestW = hi - lo; bestA = a; }
            }
            rot = Matrix4x4.Rotate(Quaternion.Euler(0, bestA, 0));
        }
        var b = VertexBounds(go, rot, out pts);
        size = b.size;
        switch (s.fit)
        {
            case Fit.Height: factor = s.target / Mathf.Max(0.001f, b.size.y); break;
            case Fit.Length: factor = s.target / Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.z)); break;
            default: factor = s.target; break;
        }
        size *= factor;
        var baseCentre = new Vector3(b.center.x, b.min.y, b.center.z);
        return Matrix4x4.Scale(Vector3.one * factor) * Matrix4x4.Translate(-baseCentre) * rot;
    }

    static Baked Bake(Spec s, bool save = true)
    {
        Baked bk;
        if (baked.TryGetValue(s.key, out bk)) return bk;
        bk = new Baked();
        var go = TempCopy(s, s.path);
        if (!go) return null;
        try
        {
            Vector3 size; float factor;
            var norm = Normaliser(s, go, out size, out factor);
            bk.size = size; bk.factor = factor;
            Combine(s, go, norm, out bk.mesh, out bk.mats, out bk.channel, out bk.tris);
            if (!string.IsNullOrEmpty(s.lod1Path))
            {
                var g1 = TempCopy(s, s.lod1Path);
                if (g1)
                {
                    try { long t1; Combine(s, g1, norm, out bk.lod1, out bk.lod1Mats, out bk.lod1Channel, out t1); }
                    finally { Object.DestroyImmediate(g1); }
                }
            }
            // B07 (FIX-R3-CTPERF): generated LODs for heavy scan-like meshes (the 74k-tri boulders, the 71k yacht)
            if (s.autoLod1 > 0 && !bk.lod1) { var l1 = AutoLod(bk.mesh, s.autoLod1); if (l1) { bk.lod1 = l1; bk.lod1Mats = bk.mats; bk.lod1Channel = bk.channel; } }
            if (s.autoLod0 > 0) { var l0 = AutoLod(bk.mesh, s.autoLod0); if (l0) { l0.name = bk.mesh.name; Object.DestroyImmediate(bk.mesh); bk.mesh = l0; } }
            if (s.foliage)
            {
                bk.mats = bk.mats.Select(m => FoliageMat(m)).ToArray();
                if (bk.lod1Mats != null) bk.lod1Mats = bk.lod1Mats.Select(m => FoliageMat(m)).ToArray();
            }
        }
        finally { Object.DestroyImmediate(go); }
        if (save)
        {
            EnsureFolder(GenDir);
            bk.mesh = SaveAsset(bk.mesh, GenDir + "/" + s.key + ".asset");
            if (bk.lod1) bk.lod1 = SaveAsset(bk.lod1, GenDir + "/" + s.key + "_lod1.asset");
            baked[s.key] = bk;
        }
        return bk;
    }

    // B07: simplified copy of `src` (same submeshes) at about `target` triangles, from Unity's MeshLodUtility chain; vertices
    // are compacted so the copy is small. null when src is already under target.
    public static Mesh AutoLod(Mesh src, int target)
    {
        long tris = 0; for (int i = 0; i < src.subMeshCount; i++) tris += src.GetIndexCount(i) / 3;
        if (tris <= target) return null;
        var tmp = Object.Instantiate(src);
        MeshLodUtility.GenerateMeshLods(tmp, 16);
        int best = tmp.lodCount - 1;
        for (int l = 0; l < tmp.lodCount; l++)
        {
            long t = 0; for (int i = 0; i < tmp.subMeshCount; i++) t += tmp.GetLod(i, l).indexCount / 3;
            if (t <= target) { best = l; break; }
        }
        var v = tmp.vertices; var nr = tmp.normals; var tg = tmp.tangents; var uv = tmp.uv; var uv2 = tmp.uv2; var col = tmp.colors;
        var map = new Dictionary<int, int>();
        var vv = new List<Vector3>(); var nn = new List<Vector3>(); var tt = new List<Vector4>(); var u0 = new List<Vector2>(); var u1 = new List<Vector2>(); var cc = new List<Color>();
        var subs = new List<int[]>();
        for (int sm = 0; sm < tmp.subMeshCount; sm++)
        {
            var idx = tmp.GetIndices(sm, best, true);
            var o = new int[idx.Length];
            for (int i = 0; i < idx.Length; i++)
            {
                if (!map.TryGetValue(idx[i], out int k))
                {
                    k = vv.Count; map[idx[i]] = k; vv.Add(v[idx[i]]);
                    if (nr.Length == v.Length) nn.Add(nr[idx[i]]);
                    if (tg.Length == v.Length) tt.Add(tg[idx[i]]);
                    if (uv.Length == v.Length) u0.Add(uv[idx[i]]);
                    if (uv2.Length == v.Length) u1.Add(uv2[idx[i]]);
                    if (col.Length == v.Length) cc.Add(col[idx[i]]);
                }
                o[i] = k;
            }
            subs.Add(o);
        }
        Object.DestroyImmediate(tmp);
        var m = new Mesh { name = src.name + "_auto" + target, indexFormat = vv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.SetVertices(vv); if (nn.Count == vv.Count) m.SetNormals(nn); if (tt.Count == vv.Count) m.SetTangents(tt);
        if (u0.Count == vv.Count) m.SetUVs(0, u0); if (u1.Count == vv.Count) m.SetUVs(1, u1); if (cc.Count == vv.Count) m.SetColors(cc);
        m.subMeshCount = subs.Count;
        for (int sm = 0; sm < subs.Count; sm++) m.SetTriangles(subs[sm], sm);
        m.RecalculateBounds();
        return m;
    }

    // B07: leaf materials. glTFast alpha-clip / transparent leaves shimmer and shred (no alpha-to-coverage, mips lose coverage,
    // transparent cards sort badly). Replacement: URP Lit, alpha clip + AlphaToMask (MSAA 2x on PC), double-sided, the leaf
    // texture re-imported with mipMapsPreserveCoverage at the cutoff. Non-leaf materials pass through.
    static readonly Dictionary<Material, Material> foliageMats = new Dictionary<Material, Material>();
    public static Material FoliageMat(Material src)
    {
        if (!src) return src;
        bool clip = src.IsKeywordEnabled("_ALPHATEST_ON"), transp = src.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") || src.renderQueue >= 3000;
        if (!clip && !transp) return src;
        if (foliageMats.TryGetValue(src, out var done) && done) return done;
        Texture tex = null; Color c = Color.white;
        foreach (var tp in new[] { "baseColorTexture", "diffuseTexture", "_BaseMap", "_MainTex" }) if (src.HasProperty(tp) && src.GetTexture(tp)) { tex = src.GetTexture(tp); break; }
        foreach (var cp in new[] { "baseColorFactor", "diffuseFactor", "_BaseColor" }) if (src.HasProperty(cp)) { c = src.GetColor(cp); break; }
        float cut = clip && src.HasProperty("alphaCutoff") && src.GetFloat("alphaCutoff") > 0.01f ? src.GetFloat("alphaCutoff") : 0.4f;
        EnsureFolder(GenMatDir + "/Foliage");
        string nm = Safe(src.name + "_" + (tex ? tex.name : "flat") + "_" + Mathf.Abs(src.GetInstanceID()));
        Texture2D cov = tex ? CoverageTex(tex, cut, GenMatDir + "/Foliage/" + nm + ".png") : null;
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Fol_" + nm };
        if (cov) m.SetTexture("_BaseMap", cov);
        c.a = 1f; m.SetColor("_BaseColor", c);
        m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", cut); m.EnableKeyword("_ALPHATEST_ON");
        m.SetFloat("_AlphaToMask", 1f); m.SetFloat("_Cull", 0f); m.SetFloat("_Smoothness", 0.12f); m.SetFloat("_Metallic", 0f);
        m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = 2450; m.enableInstancing = true;
        string path = GenMatDir + "/Foliage/Fol_" + nm + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path)) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(m, path);
        foliageMats[src] = m;
        return m;
    }

    static Texture2D CoverageTex(Texture src, float cutoff, string path)
    {
        if (!File.Exists(path))
        {
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, false);
            t.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); t.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        if (ti && (!ti.mipMapsPreserveCoverage || Mathf.Abs(ti.alphaTestReferenceValue - cutoff) > 0.001f || !ti.alphaIsTransparency))
        {
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = cutoff;
            ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter; ti.anisoLevel = 2; ti.maxTextureSize = 1024;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void Combine(Spec s, GameObject go, Matrix4x4 norm, out Mesh mesh, out Material[] mats, out int[] chans, out long tris)
    {
        var groups = new Dictionary<(Material, int), List<CombineInstance>>();
        var order = new List<(Material, int)>();
        tris = 0;
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = r.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh) continue;
            var m = mf.sharedMesh; var sm = r.sharedMaterials;
            for (int i = 0; i < m.subMeshCount; i++)
            {
                if (m.GetTopology(i) != MeshTopology.Triangles) continue;   // line/point submeshes (some Phase 2/3 packs) cannot be combined
                var mat = i < sm.Length ? sm[i] : null;
                var k = (mat, ChannelOf(s, r, mat, go.transform));
                List<CombineInstance> l;
                if (!groups.TryGetValue(k, out l)) { groups[k] = l = new List<CombineInstance>(); order.Add(k); }
                l.Add(new CombineInstance { mesh = m, subMeshIndex = i, transform = norm * r.transform.localToWorldMatrix });
                tris += m.GetIndexCount(i) / 3;
            }
        }
        var subs = new List<CombineInstance>();
        foreach (var k in order)
        {
            var part = new Mesh { indexFormat = IndexFormat.UInt32 };
            part.CombineMeshes(groups[k].ToArray(), true, true);
            subs.Add(new CombineInstance { mesh = part, transform = Matrix4x4.identity });
        }
        // pick the index format BEFORE combining: changing it afterwards wiped the indices + submeshes (invisible models)
        int vc = subs.Sum(c => c.mesh.vertexCount);
        mesh = new Mesh { name = "Scn_" + s.key, indexFormat = vc < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 };
        mesh.CombineMeshes(subs.ToArray(), false, false);
        foreach (var c in subs) Object.DestroyImmediate(c.mesh);
        mesh.RecalculateBounds();
        mats = order.Select(k => k.Item1).ToArray();
        chans = order.Select(k => k.Item2).ToArray();
    }

    static Mesh SaveAsset(Mesh m, string path)
    {
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path)) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int k = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, k));
        AssetDatabase.CreateFolder(path.Substring(0, k), path.Substring(k + 1));
    }

    // ------------------------------------------------------------------------------------------------------------
    // Paint: cached material variants (serialized), or a MaterialPropertyBlock (not serialized; see header).
    // ------------------------------------------------------------------------------------------------------------
    static readonly int GltfBase = Shader.PropertyToID("baseColorFactor");    // glTFast shader graphs
    static readonly int UrpBase = Shader.PropertyToID("_BaseColor");          // URP Lit / Simple Lit
    static readonly int GltfTex = Shader.PropertyToID("baseColorTexture");
    static readonly int UrpTex = Shader.PropertyToID("_BaseMap");

    public static Material Painted(Material src, Color c, bool flat)
    {
        if (!src) return null;
        string key = src.GetInstanceID() + "_" + ColorUtility.ToHtmlStringRGB(c) + (flat ? "_flat" : "");
        Material m;
        if (painted.TryGetValue(key, out m) && m) return m;
        m = new Material(src) { name = src.name + "_" + ColorUtility.ToHtmlStringRGB(c) + (flat ? "_flat" : "") };
        if (m.HasProperty(GltfBase)) m.SetColor(GltfBase, c);
        if (m.HasProperty(UrpBase)) m.SetColor(UrpBase, c);
        if (flat) { if (m.HasProperty(GltfTex)) m.SetTexture(GltfTex, null); if (m.HasProperty(UrpTex)) m.SetTexture(UrpTex, null); }
        m.enableInstancing = true;
        EnsureFolder(GenMatDir);
        string path = GenMatDir + "/" + Safe(m.name) + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path)) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(m, path);
        painted[key] = m;
        return m;
    }

    static string Safe(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char ch in s) sb.Append(char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' ? ch : '_');
        return sb.ToString();
    }

    static Material[] PaintSet(Spec s, Material[] mats, int[] chans, Color[] paints)
    {
        var res = (Material[])mats.Clone();
        var p = (paints != null && paints.Length > 0) ? paints : s.defaultPaints;
        if (p == null) return res;
        for (int i = 0; i < res.Length; i++)
            if (chans[i] >= 0 && chans[i] < p.Length) res[i] = Painted(mats[i], p[chans[i]], s.flatChannels);
        return res;
    }

    // MPB variant (as CarPaint does). NOT saved in the scene: only for runtime use or with a re-applier component.
    public static void PaintWithPropertyBlock(Renderer r, int submesh, Color c)
    {
        var mpb = new MaterialPropertyBlock();
        r.GetPropertyBlock(mpb, submesh);
        mpb.SetColor(GltfBase, c);
        mpb.SetColor(UrpBase, c);
        r.SetPropertyBlock(mpb, submesh);
    }

    // ------------------------------------------------------------------------------------------------------------
    // Placement
    // ------------------------------------------------------------------------------------------------------------
    // Places `key` with its base centre at pos (y as given; pass ground height), facing yawDeg (model front = +Z →
    // the builder's `face` rotation works as is). scale multiplies the fitted size. paints: one colour per channel
    // (null = the spec defaults). Returns the root, or null when the asset is not imported (caller falls back to the
    // primitive recipe). lod1 / extraLod1: optional LOD1 renderers (e.g. the old primitive tree, built under root).
    public static GameObject Place(string key, Vector3 pos, float yawDeg, float scale, Transform parent,
                                   Color[] paints = null, Renderer[] extraLod1 = null, bool usePropertyBlock = false)
    {
        Spec s;
        if (!Specs.TryGetValue(key, out s)) { Debug.LogWarning("SceneryAssets: unknown key " + key); return null; }
        if (s.animated) return PlaceAnimated(s, pos, yawDeg, scale, parent);
        var bk = Bake(s);
        if (bk == null || !bk.mesh) return null;
        var root = new GameObject(key);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yawDeg, 0));
        root.transform.localScale = Vector3.one * scale;
        var lod0 = Part(root.transform, "LOD0", bk.mesh, bk.mats, bk.channel, s, paints, usePropertyBlock, s.shadows);
        MeshRenderer lod1 = null;
        if (bk.lod1) lod1 = Part(root.transform, "LOD1", bk.lod1, bk.lod1Mats, bk.lod1Channel, s, paints, usePropertyBlock, false);
        if (s.trunkRadius > 0f)
        {
            var cap = root.AddComponent<CapsuleCollider>();
            float h = bk.size.y * 0.42f;   // crown underside ≈ 0.42 H on the acacia
            cap.radius = s.trunkRadius; cap.height = h; cap.center = new Vector3(0, h / 2f, 0);
        }
        if (s.cull > 0f)
        {
            var lods = new List<LOD>();
            var r1 = new List<Renderer>();
            if (lod1) r1.Add(lod1);
            if (extraLod1 != null) r1.AddRange(extraLod1.Where(r => r));
            if (r1.Count > 0) { lods.Add(new LOD(s.lod1At, new Renderer[] { lod0 })); lods.Add(new LOD(s.cull, r1.ToArray())); }
            else lods.Add(new LOD(s.cull, new Renderer[] { lod0 }));
            var g = root.AddComponent<LODGroup>();
            g.SetLODs(lods.ToArray());
            g.RecalculateBounds();
        }
        var flags = s.staticBatch ? StaticEditorFlags.BatchingStatic : (StaticEditorFlags)0;
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
        return root;
    }

    static MeshRenderer Part(Transform root, string name, Mesh mesh, Material[] mats, int[] chans, Spec s, Color[] paints, bool mpb, bool shadows)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        if (mpb)
        {
            r.sharedMaterials = mats;
            var p = (paints != null && paints.Length > 0) ? paints : s.defaultPaints;
            if (p != null) for (int i = 0; i < chans.Length; i++) if (chans[i] >= 0 && chans[i] < p.Length) PaintWithPropertyBlock(r, i, p[chans[i]]);
        }
        else r.sharedMaterials = PaintSet(s, mats, chans, paints);
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        r.receiveShadows = true;
        return r;
    }

    // Animated people: a prefab instance (unpacked so unused figures can be removed), fitted through a child
    // transform, Legacy Animation left to play. Needs ConfigureImporters() (animationMethod = Legacy) first.
    static GameObject PlaceAnimated(Spec s, Vector3 pos, float yawDeg, float scale, Transform parent)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(s.path);
        if (!src) return null;
        var root = new GameObject(s.key);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yawDeg, 0));
        root.transform.localScale = Vector3.one * scale;
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, s.yaw, 0));
        inst.transform.localScale = Vector3.one;
        Prune(s, inst.transform);
        Vector3 size; float f;
        var norm = Normaliser(s, inst, out size, out f);
        inst.transform.SetParent(root.transform, false);
        // norm = S(f) · T(-c): apply as child transform (rotation part is the yaw already on inst)
        Vector3 c = -(Vector3)norm.GetColumn(3) / f;
        inst.transform.localScale = Vector3.one * f;
        inst.transform.localPosition = -c * f;
        inst.transform.localRotation = Quaternion.Euler(0, s.yaw, 0);
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = s.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            var sk = r as SkinnedMeshRenderer;
            if (sk) sk.updateWhenOffscreen = true;   // imported localBounds are in the 0.01-scaled bone space (cm): culled wrongly otherwise
        }
        if (s.cull > 0f)
        {
            var g = root.AddComponent<LODGroup>();
            g.SetLODs(new[] { new LOD(s.cull, inst.GetComponentsInChildren<Renderer>(true)) });
            g.RecalculateBounds();
        }
        return root;
    }

    // Crowd row baked to ONE static mesh at a sampled pose (variant picks the time): the cheap path that matches the
    // existing merged crowd blocks (add the Crowd bob component on the returned root). animated = true keeps the
    // skinned figures and the Legacy clip instead (12 skinned renderers per block).
    public static GameObject PlaceCrowd(string key, Vector3 pos, float yawDeg, Transform parent, int variant = 0, bool animated = false)
    {
        Spec s;
        if (!Specs.TryGetValue(key, out s)) return null;
        if (animated) return PlaceAnimated(s, pos, yawDeg, 1f, parent);
        string bkKey = key + "_pose" + (variant % 4);
        Baked bk;
        if (!baked.TryGetValue(bkKey, out bk))
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(s.path);
            if (!src) return null;
            var go = (GameObject)Object.Instantiate(src);
            try
            {
                Prune(s, go.transform);
                var clip = AssetDatabase.LoadAllAssetsAtPath(s.path).OfType<AnimationClip>().FirstOrDefault();
                if (clip) clip.SampleAnimation(go, clip.length * ((variant % 4) * 0.25f + 0.1f));
                Vector3 size; float f;
                var norm = Normaliser(s, go, out size, out f);
                bk = new Baked { size = size, factor = f };
                var parts = new Dictionary<Material, List<CombineInstance>>();
                foreach (var sm in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!sm.sharedMesh) continue;
                    var m = new Mesh(); sm.BakeMesh(m, false);   // false + TRS(pos,rot,1) = world (true double-applies the 0.01 armature scale)
                    var tr = norm * Matrix4x4.TRS(sm.transform.position, sm.transform.rotation, Vector3.one);
                    var mats = sm.sharedMaterials;
                    for (int i = 0; i < m.subMeshCount; i++)
                    {
                        var mat = i < mats.Length ? mats[i] : null;
                        List<CombineInstance> l;
                        if (!parts.TryGetValue(mat, out l)) parts[mat] = l = new List<CombineInstance>();
                        l.Add(new CombineInstance { mesh = m, subMeshIndex = i, transform = tr });
                        bk.tris += m.GetIndexCount(i) / 3;
                    }
                }
                var subs = new List<CombineInstance>();
                var order = parts.Keys.ToList();
                foreach (var mat in order) { var pm = new Mesh { indexFormat = IndexFormat.UInt32 }; pm.CombineMeshes(parts[mat].ToArray(), true, true); subs.Add(new CombineInstance { mesh = pm }); }
                var mesh = new Mesh { name = "Scn_" + bkKey, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(subs.ToArray(), false, false);
                foreach (var c in subs) Object.DestroyImmediate(c.mesh);
                foreach (var l in parts.Values) foreach (var c in l.Select(x => x.mesh).Distinct().ToList()) Object.DestroyImmediate(c);
                mesh.RecalculateBounds();   // BakeMesh normals are already correct
                EnsureFolder(GenDir);
                bk.mesh = SaveAsset(mesh, GenDir + "/" + bkKey + ".asset");
                bk.mats = order.ToArray();
                bk.channel = order.Select(x => -1).ToArray();
                baked[bkKey] = bk;
            }
            finally { Object.DestroyImmediate(go); }
        }
        var root = new GameObject(key);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yawDeg, 0));
        var r = Part(root.transform, "Figures", bk.mesh, bk.mats, bk.channel, s, null, false, s.shadows);
        if (s.cull > 0f) { var g = root.AddComponent<LODGroup>(); g.SetLODs(new[] { new LOD(s.cull, new Renderer[] { r }) }); g.RecalculateBounds(); }
        return root;
    }

    // Convenience: kombi with a livery colour (body "base" material); add the primitive roof rack/luggage on top.
    public static GameObject PlaceKombi(Vector3 pos, float yawDeg, Transform parent, Color body)
    {
        return Place("kombi", pos, yawDeg, 1f, parent, new[] { body });
    }

    // Keep-out check for a placed model: every vertex below `below` metres must be ≥ minClear from the walls
    // (BuildScene.MbDress Clear()). stride samples every n-th vertex. Returns the violation count.
    public static int KeepOutViolations(GameObject placed, System.Func<Vector3, float> clear, float below = 4.5f, float minClear = 1.48f, int stride = 7)
    {
        int bad = 0;
        foreach (var mf in placed.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!mf.sharedMesh) continue;
            var r = mf.GetComponent<Renderer>(); if (!r || !r.enabled) continue;
            var l2w = mf.transform.localToWorldMatrix; var v = mf.sharedMesh.vertices;
            for (int i = 0; i < v.Length; i += stride) { var w = l2w.MultiplyPoint3x4(v[i]); if (w.y <= below && clear(w) < minClear) bad++; }
        }
        return bad;
    }

    // Size the caller can use for Settle()/FitsBox() footprints (fitted, before the placement scale).
    public static Vector3 FittedSize(string key)
    {
        Spec s;
        if (!Specs.TryGetValue(key, out s) || !Available(key)) return Vector3.zero;
        if (s.animated)
        {
            var go = TempCopy(s, s.path);
            try { Vector3 size; float f; Normaliser(s, go, out size, out f); return size; } finally { Object.DestroyImmediate(go); }
        }
        var bk = Bake(s);
        return bk != null ? bk.size : Vector3.zero;
    }

    // ------------------------------------------------------------------------------------------------------------
    // Importer settings + report (run once after importing the glbs; both are safe to re-run).
    // ------------------------------------------------------------------------------------------------------------
    // glTFast ImportSettings.animationMethod: 0 None, 1 Legacy, 2 Mecanim. People → Legacy (auto-playing clip, and
    // AnimationClip.SampleAnimation for the baked crowd poses); everything else → None (the jacaranda source had a
    // 250-key morph clip; the cars were imported with 2 by the car agent and are not touched here).
    public static string ConfigureImporters()
    {
        var sb = new System.Text.StringBuilder();
        var paths = new Dictionary<string, int>();
        foreach (var s in Specs.Values)
        {
            paths[s.path] = s.animated ? 1 : 0;
            if (!string.IsNullOrEmpty(s.lod1Path)) paths[s.lod1Path] = 0;
        }
        foreach (var kv in paths)
        {
            var imp = AssetImporter.GetAtPath(kv.Key);
            if (imp == null) { sb.AppendLine("missing " + kv.Key); continue; }
            var so = new SerializedObject(imp);
            var p = so.FindProperty("importSettings.animationMethod");
            if (p == null) { sb.AppendLine("no importSettings.animationMethod on " + kv.Key + " (" + imp.GetType().Name + ")"); continue; }
            if (p.intValue == kv.Value) { sb.AppendLine("ok " + kv.Key + " animationMethod=" + p.intValue); continue; }
            p.intValue = kv.Value;
            so.ApplyModifiedPropertiesWithoutUndo();
            imp.SaveAndReimport();
            sb.AppendLine("set " + kv.Key + " animationMethod=" + kv.Value + " (reimported)");
        }
        return sb.ToString();
    }

    // Read-only report: for each key — imported?, fitted size, scale factor, triangles, renderers before merge.
    public static string Report()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var s in Specs.Values)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(s.path);
            if (!src) { sb.AppendLine($"{s.key,-22} MISSING {s.path}"); continue; }
            var go = TempCopy(s, s.path);
            try
            {
                int rcount = go.GetComponentsInChildren<Renderer>(true).Length;
                Vector3 size; float f;
                Normaliser(s, go, out size, out f);
                long tris = 0;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh && mf.GetComponent<Renderer>()) for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) tris += mf.sharedMesh.GetIndexCount(i) / 3;
                foreach (var sm in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (sm.sharedMesh) for (int i = 0; i < sm.sharedMesh.subMeshCount; i++) tris += sm.sharedMesh.GetIndexCount(i) / 3;
                sb.AppendLine($"{s.key,-22} size {size.x:F2}×{size.y:F2}×{size.z:F2} m  scale ×{f:F3}  tris {tris}  renderers {rcount}{(s.animated ? " (skinned)" : " -> 1 merged")}");
            }
            finally { Object.DestroyImmediate(go); }
        }
        return sb.ToString();
    }
}

// ================= Phase23Assets (inlined from AgentScripts/Staging/Phase23/Phase23Assets.cs; rip cars removed, see docs/CREDITS.md) =================
// Phase23Assets — the Phase 2 (finish Mbare) and Phase 3 (Victoria Falls, Cape Town, roster, wildlife) Sketchfab
// assets, as extra SceneryAssets keys and extra CarModelProfiles. Staged outside Assets/ while another agent owns the
// Editor; see docs/PHASE23_INTEGRATION_PLAN.md (§2 import, §3 per-asset table, §4 placements, §5 cars, §6 perf).
//
// `unity command script run --file` compiles ONE file, so paste this class at the end of AgentScripts/BuildScene.cs
// (after the inlined SceneryAssets) and add two calls:
//   1. SceneryAssets.BuildTable(), just before `return d;`:   Phase23Assets.Register(d);
//   2. BuildScene, first line of every track build (next to SceneryAssets.ResetCache()):   Phase23Assets.RegisterCars(Cars);
// Register() only ADDS keys (it never replaces a Phase-1 key); RegisterCars() only adds missing car ids.
//
// Every path below is a file from SketchfabStaging/<phase>/prepped/ (prep_phase23.py output), copied to the folder
// named in the path. Same rules as Phase 1: front = +Z after `yaw`, base centre on the origin, fitted from vertices.
// Pure editor code, C# 9-safe (no records / init / target-typed new), usings are a subset of BuildScene's.

public static class Phase23Assets
{
    const string Env = SceneryAssets.ArtEnv;                      // "Assets/SunscarRun/Art/Environment/"
    const string Veh = "Assets/SunscarRun/Art/Vehicles/";
    const string CarCfgDir = "Assets/SunscarRun/ScriptableObjects/Vehicles/";

    static string[] T(params string[] s) { return s; }
    static string[][] C(params string[][] s) { return s; }
    static Color[] P(params Color[] c) { return c; }

    // ---- paths (folder / prepped file) ----
    const string PDanfo = Env + "Danfo/kombi_danfo_bus.glb";
    const string PDanfo1 = Env + "Danfo/kombi_danfo_bus_lod1.glb";             // LOD1 copies (prep_phase23 vertex clustering)
    const string PTownBus = Env + "TownBus/traffic_town_bus.glb";
    const string PTownBus1 = Env + "TownBus/traffic_town_bus_lod1.glb";
    const string PHilux = Env + "Hilux/traffic_hilux.glb";
    const string PLct = Env + "Lorry/traffic_lct3000_truck.glb";
    const string PBike = Env + "Motorbike/traffic_honda_cb750.glb";
    const string PBike1 = Env + "Motorbike/traffic_honda_cb750_lod1.glb";
    const string PBarrow = Env + "Wheelbarrow/prop_wheelbarrow.glb";
    const string PBrick = Env + "Flats/building_double_brick_block.glb";       // cropped to 3 storeys
    const string PJade = Env + "Flats/building_jade_block.glb";                // cropped to 3 storeys
    const string PCity = Env + "Skyline/building_urban_city_pack.glb";
    const string PVillage = Env + "Village/building_casual_village.glb";
    const string PFuel = Env + "FuelStation/building_gas_station.glb";
    const string PHall = Env + "MarketHall/building_troyes_market_hall.glb";
    const string PJersey = Env + "Barriers/road_concrete_barrier.glb";
    const string PJerseyScan = Env + "Barriers/road_concrete_barrier_scan.glb";
    const string PTyreStack = Env + "TyreStacks/race_tire_stack.glb";
    const string PTyreStackOld = Env + "TyreStacks/race_tire_stack_old.glb";
    const string PRobot = Env + "Robots/road_traffic_lights.glb";
    const string PGantrySign = Env + "Robots/road_traffic_sign.glb";
    const string PPole = Env + "Poles/road_utility_pole.glb";
    const string PBarricade = Env + "Barricades/road_barricade_set.glb";
    const string PChain = Env + "Fences/prop_chainlink_fence.glb";
    const string PUrbanFence = Env + "Fences/prop_urban_fence.glb";
    const string PStart = Env + "StartGantry/race_starting_line.glb";
    const string PSeats = Env + "Stadium/race_stadium_seats.glb";
    const string PSeats1 = Env + "Stadium/race_stadium_seats_lod1.glb";
    const string PFlood = Env + "Stadium/race_stadium_light.glb";
    const string PBush = Env + "Bushes/veg_bush_pack.glb";
    const string PDryGrass = Env + "Grass/veg_dry_grass.glb";
    const string PGrass = Env + "Grass/veg_grass_pack.glb";
    const string PRocksLow = Env + "Rocks/rock_lowpoly_rocks.glb";
    const string PRocksSty = Env + "Rocks/rock_stylized_rocks.glb";
    const string PPeople = Env + "People/people_lowpoly_people2.glb";
    const string PWorker = Env + "People/people_construction_workers.glb";
    const string PFruitBox = Env + "MarketProps/prop_fruit_boxes.glb";
    const string PCart = Env + "MarketProps/prop_vendor_cart.glb";
    const string PTyres = Env + "TyreStacks/prop_loose_tires.glb";
    const string PBaobabA = Env + "TreeBaobab/tree_baobab_a.glb";
    const string PBaobabB = Env + "TreeBaobab/tree_baobab_b.glb";
    const string PCandel = Env + "TreeCandelabra/tree_candelabra.glb";
    const string PCoco = Env + "TreePalm/tree_coconut_palm.glb";
    const string PDate = Env + "TreePalm/tree_date_palm.glb";
    const string PPine = Env + "TreeUmbrellaPine/tree_umbrella_pine.glb";
    const string PCliff = Env + "Rocks/rock_cliff.glb";
    const string PMed = Env + "BoKaap/building_mediterranean_kit.glb";
    const string PEuro = Env + "Waterfront/building_european_pack.glb";
    const string PYacht = Env + "Waterfront/boat_frickies_yacht.glb";
    // WL1 wildlife (CC BY 4.0, prep_wildlife.py); the Phase 3 animal_* files were removed (docs/CREDITS.md "Excluded assets")
    const string WlDir = "Assets/SunscarRun/Art/Wildlife/";
    const string PCivil = Env + "TrafficCivil/traffic_civil_service_pack.glb";
    const string PKiosk2 = Env + "Kiosk/building_kiosk_painted.glb";          // the "Rusty Kiosk", cleaned + painted

    // ---- credits (CC BY 4.0; "repainted"/"modified" where prep_phase23.py changed textures or geometry) ----
    const string BY = " (CC BY 4.0)";
    const string Mod = " (CC BY 4.0), modified";

    public static void Register(Dictionary<string, SceneryAssets.Spec> d)
    {
        var l = new List<SceneryAssets.Spec>();
        var M = SceneryAssets.Fit.Length; var H = SceneryAssets.Fit.Height; var S = SceneryAssets.Fit.Scale;

        // ================= Phase 2: Mbare =================
        // vehicles (parked; staticBatch off: repeated meshes go through the SRP Batcher)
        l.Add(new SceneryAssets.Spec { key = "danfo", path = PDanfo, lod1Path = PDanfo1, lod1At = 0.1f, fit = M, target = 4.6f, yaw = -90f, primer = true, staticBatch = false,
            channels = C(T("mat:Material_0")), defaultPaints = P(Palette.Mbare.LanePaint), credit = "Lagos Danfo Bus — arcoma330" + Mod });
        l.Add(new SceneryAssets.Spec { key = "town_bus", path = PTownBus, lod1Path = PTownBus1, lod1At = 0.12f, fit = M, target = 12f, yaw = -90f, staticBatch = false, cull = 0.025f,   /* B09: 20 materials each */
            credit = "Generic Town Bus — own.guest" + Mod });
        l.Add(new SceneryAssets.Spec { key = "hilux", path = PHilux, fit = M, target = 5.3f, yaw = 180f, staticBatch = false,
            credit = "Toyota Hilux Low Poly — sebodeweb" + BY });
        l.Add(new SceneryAssets.Spec { key = "lorry", path = PLct, fit = M, target = 6.0f, yaw = -90f, staticBatch = false,
            channels = C(T("mat:lct3000_Bodymat")), defaultPaints = P(Palette.Mbare.TarpBlue), credit = "LCT 3000 '95 — DanielZhabotinsky" + Mod });
        l.Add(new SceneryAssets.Spec { key = "motorbike", path = PBike, lod1Path = PBike1, lod1At = 0.08f, fit = M, target = 2.16f, staticBatch = false,
            credit = "Honda CB 750 F Super Sport 1970 — Alex.Ka." + Mod });
        // street props
        l.Add(new SceneryAssets.Spec { key = "wheelbarrow", path = PBarrow, fit = M, target = 1.5f, staticBatch = false, shadows = false, cull = 0.02f,
            credit = "Wheelbarrow_13_MB — ahmagh2e" + BY });
        l.Add(new SceneryAssets.Spec { key = "vendor_cart", path = PCart, fit = H, target = 2.3f, staticBatch = false, cull = 0.02f,
            credit = "STREET FOOD VENDORS CART — ajith009" + BY });
        l.Add(new SceneryAssets.Spec { key = "fruit_boxes", path = PFruitBox, fit = S, target = 1f, shadows = false, cull = 0.02f,
            credit = "Low-Poly Fruit Box Assets — Bowen154" + BY });
        foreach (var t in new[] { "TirePile1", "TirePile2", "TireStack1", "Tire5", "TireCluster1" })
            l.Add(new SceneryAssets.Spec { key = "tyres_" + t.ToLowerInvariant(), path = PTyres, keep = T(t), fit = S, target = 1f, cull = 0.015f,
                credit = "Low-Poly Tires — commonspence" + BY });
        // Matapi flats: 3 storeys (cropped), ~10.3 × 12.5 m and 11 × 16.4 m footprints; facades are primer → plaster paint
        l.Add(new SceneryAssets.Spec { key = "flats_brick", path = PBrick, fit = H, target = 14.9f, primer = true,
            channels = C(T("mat:material45")), defaultPaints = P(Palette.Mbare.PlasterOchre), cull = 0.01f,
            credit = "Double Brick Apartment Block — novusod" + Mod });
        l.Add(new SceneryAssets.Spec { key = "flats_jade", path = PJade, fit = H, target = 15.1f, primer = true,
            channels = C(T("mat:material46")), defaultPaints = P(Palette.Mbare.PlasterMint), cull = 0.01f,
            credit = "Jade Apartment Block — novusod" + Mod });
        // CBD skyline (towers only; the pack is a 1:300 diorama → ×300 = 42–75 m towers), hazed toward Skyline
        for (int i = 1; i <= 9; i++)
            l.Add(new SceneryAssets.Spec { key = "cbd_tower_" + i, path = PCity, keep = T("Building_" + i), fit = S, target = 300f, shadows = false, cull = 0f,
                channels = C(T("mat:material")), defaultPaints = P(Palette.Mbare.Skyline), credit = "Free Low Poly Simple Urban City pack — moldydoldy" + BY });
        foreach (var v in new[] { "FarmCarrot", "FishermanMarket", "ForgeHouse", "Barracks" })   // optional, distant only (stylized)
            l.Add(new SceneryAssets.Spec { key = "village_" + v.ToLowerInvariant(), path = PVillage, keep = T(v), fit = S, target = 1f,
                credit = "Casual Village Buildings Pack — Kelni" + BY });
        l.Add(new SceneryAssets.Spec { key = "fuel_station", path = PFuel, fit = S, target = 1f, channels = C(T("mat:Sign")),
            defaultPaints = P(Palette.ZimYellow), cull = 0.008f, credit = "Gas station — Elbolilloduro" + Mod });
        l.Add(new SceneryAssets.Spec { key = "market_hall_musika", path = PHall, fit = H, target = 10f, cull = 0.005f,
            channels = C(T("mat:main")), defaultPaints = P(Palette.Mbare.TinGalv), credit = "Troyes Market Hall — Lost_Gecko" + BY });
        // road furniture / walls (VISUALS ONLY: the collider ribbons stay; Prune() strips colliders)
        l.Add(new SceneryAssets.Spec { key = "jersey", path = PJersey, keep = T("roadblock1"), fit = S, target = 0.01f, staticBatch = false, cull = 0.02f,
            channels = C(T("mat:roadblock1")), defaultPaints = P(Palette.Mbare.Concrete), credit = "Lowpoly Concrete Barrier — l0wpoly" + BY });
        l.Add(new SceneryAssets.Spec { key = "jersey_scan", path = PJerseyScan, fit = S, target = 1f, staticBatch = false, cull = 0.02f,
            credit = "Concrete road barrier (photoscanned) — widthRider" + BY });
        l.Add(new SceneryAssets.Spec { key = "tyre_stack", path = PTyreStack, fit = S, target = 1f, staticBatch = false, cull = 0.015f,
            credit = "Racetrack tire stack standard (v2) — mira9" + BY });
        l.Add(new SceneryAssets.Spec { key = "tyre_stack_old", path = PTyreStackOld, fit = S, target = 1f, staticBatch = false, cull = 0.015f,
            credit = "Old, dirty, stacked tires — ZiemniaQ" + BY });
        foreach (var t in new[] { "Fence_Straight", "Wall_Straight", "Curb_Straight", "SingkePost" })
            l.Add(new SceneryAssets.Spec { key = "chainlink_" + t.ToLowerInvariant(), path = PChain, keep = T(t), fit = S, target = 1f, staticBatch = false,
                cull = 0.015f, credit = "Chain link fence pack — TampaJoey" + Mod });
        foreach (var t in new[] { "PanelStyle_A", "PanelStyle_B", "Post_concrete" })
            l.Add(new SceneryAssets.Spec { key = "durawall_" + t.ToLowerInvariant(), path = PUrbanFence, keep = T(t), fit = S, target = 1f, staticBatch = false,
                primer = true, channels = C(T("mat:T_concrete", "mat:T_graffiti0", "mat:T_graffiti7", "mat:T_graffiti8")),
                defaultPaints = P(Palette.Mbare.Concrete), cull = 0.015f, credit = "Modular Urban Fence Pack — TampaJoey" + Mod });
        foreach (var t in new[] { "ConeTraffic", "A_Barricade_Traffic", "CrowdControl", "U_Barricade", "Barricade3L" })
            l.Add(new SceneryAssets.Spec { key = "barricade_" + t.ToLowerInvariant(), path = PBarricade, keep = T(t), fit = S, target = 1f, staticBatch = false,
                cull = 0.02f, credit = "Barricade Set — TampaJoey" + BY });
        // "robots" (traffic lights): vehicle signal on a mast arm; the overhead sign gantry + 2 signal poles
        l.Add(new SceneryAssets.Spec { key = "robot", path = PRobot, keep = T("Light_*"), fit = H, target = 5.5f, cull = 0.01f,
            credit = "Traffic Lights [Street Assets Vol. 02] — whisper.alt" + BY });
        l.Add(new SceneryAssets.Spec { key = "robot_pedestrian", path = PRobot, keep = T("Pedestrian_*"), fit = H, target = 3.0f, cull = 0.015f,
            credit = "Traffic Lights [Street Assets Vol. 02] — whisper.alt" + BY });
        l.Add(new SceneryAssets.Spec { key = "sign_gantry", path = PGantrySign, keep = T("hang*"), fit = M, target = 14f, cull = 0.01f,
            credit = "Road Traffic Sign — jacky15621419" + Mod });
        l.Add(new SceneryAssets.Spec { key = "signal_pole", path = PGantrySign, keep = T("m_light*"), fit = H, target = 5.5f, cull = 0.01f,
            credit = "Road Traffic Sign — jacky15621419" + Mod });
        l.Add(new SceneryAssets.Spec { key = "zesa_pole", path = PPole, fit = H, target = 9.5f, staticBatch = false, cull = 0.014f, autoLod1 = 1200, lod1At = 0.12f,   /* B09: 10k-tri pole, LOD1 */
            credit = "Rooftop Utility Pole — TomasKiniulis" + Mod });
        // race infrastructure
        l.Add(new SceneryAssets.Spec { key = "start_gantry", path = PStart, fit = M, target = 20f, cull = 0f,
            credit = "Starting Line — Yanez-Designs" + Mod });
        l.Add(new SceneryAssets.Spec { key = "stadium_seats", path = PSeats, lod1Path = PSeats1, lod1At = 0.08f, fit = S, target = 1f, yaw = 90f, cull = 0.006f,
            credit = "Stadium Seats_13_MB — ahmagh2e" + BY });
        l.Add(new SceneryAssets.Spec { key = "floodlight", path = PFlood, fit = H, target = 27f, shadows = false, cull = 0.003f,
            credit = "Stadium Light — thundermind" + Mod });
        // vegetation + rocks (scatter; staticBatch off, SRP Batcher + LODGroup cull)
        foreach (var size in new[] { "big", "medium", "small" })
            for (int i = 1; i <= 5; i++)
                l.Add(new SceneryAssets.Spec { key = "bush_" + size + "_" + i, path = PBush, keep = T("Bush_" + size + "_00" + i), fit = S, target = 1f,
                    staticBatch = false, shadows = size == "big", cull = size == "small" ? 0.03f : 0.02f,
                    credit = "Bush models pack (gameready, LODs) — lolipop_1707" + Mod });
        l.Add(new SceneryAssets.Spec { key = "dry_grass", path = PDryGrass, fit = S, target = 1f, staticBatch = false, shadows = false, cull = 0.04f,
            credit = "Dry grass — Pixel-bit" + BY });
        foreach (var g in new[] { "green", "mid", "yellow" })
            l.Add(new SceneryAssets.Spec { key = "grass_" + g, path = PGrass, keep = T(g + "-material"), fit = S, target = 1f, staticBatch = false,
                shadows = false, cull = 0.04f, credit = "Grass Pack LP — juhyt80" + BY });
        foreach (var r in new[] { "rock002_lod4", "rock010_lod4", "rock021_lod4", "rock033_lod4", "rock046_lod4", "rock061_lod4", "rock080_lod4", "rock086_lod4" })
            l.Add(new SceneryAssets.Spec { key = "rock_" + r.Substring(4, 3), path = PRocksLow, keep = T(r), fit = S, target = 0.01f, staticBatch = false,
                cull = 0.015f, credit = "Lowpoly Rocks — norgeotloic" + BY });
        foreach (var r in new[] { "SM_Rocks_03", "SM_Rocks_04", "SM_Rocks_05", "SM_Rocks_09" })
            l.Add(new SceneryAssets.Spec { key = "boulder_" + r.Substring(9), path = PRocksSty, keep = T(r), fit = S, target = 1f, staticBatch = false,
                cull = 0.015f, autoLod0 = 12000, autoLod1 = 1600, lod1At = 0.10f, /* B07 FIX-R3-CTPERF: was 74k tris, no LOD1 */ credit = "Free Pack - Rocks Stylized — polyone" + BY });
        // people: 6 static scans (pedestrians behind walls) + an animated worker (walk clip)
        for (int i = 1; i <= 6; i++)
            l.Add(new SceneryAssets.Spec { key = "pedestrian_" + i, path = PPeople, keep = T("0" + i + "_person.003"), fit = H, target = 1.72f,
                staticBatch = false, shadows = false, cull = 0.03f, credit = "WIP - Lowpoly People - 2 — norgeotloic" + BY });
        l.Add(new SceneryAssets.Spec { key = "worker_walk", path = PWorker, fit = H, target = 1.75f, animated = true, shadows = false, cull = 0.03f,
            credit = "Low-Poly Construction workers (animated) — jungle_jim" + BY });

        // ================= Phase 3 =================
        l.Add(new SceneryAssets.Spec { key = "baobab", path = PBaobabA, fit = H, target = 18f, staticBatch = false, cull = 0.01f, trunkRadius = 1.6f,
            credit = "Realistic HD African baobab (1/20) — PlantCatalog" + BY });
        l.Add(new SceneryAssets.Spec { key = "baobab_small", path = PBaobabB, fit = H, target = 13f, staticBatch = false, cull = 0.012f, trunkRadius = 1.2f,
            credit = "Realistic HD African baobab (11/20) — PlantCatalog" + BY });
        l.Add(new SceneryAssets.Spec { key = "candelabra", path = PCandel, fit = H, target = 7f, staticBatch = false, cull = 0.015f, autoLod1 = 3000, lod1At = 0.22f,   /* B10: LOD1 (GPU budget) */
            credit = "Realistic HD Candelabra tree (1/40) — PlantCatalog" + BY });
        l.Add(new SceneryAssets.Spec { key = "palm_coconut", path = PCoco, fit = H, target = 12f, staticBatch = false, cull = 0.015f, trunkRadius = 0.25f,
            credit = "Coconut Palm — evolveduk" + BY });
        l.Add(new SceneryAssets.Spec { key = "palm_date", path = PDate, fit = H, target = 5.5f, staticBatch = false, cull = 0.02f, foliage = true,
            credit = "Realistic HD Date palm (17/78) — PlantCatalog" + BY });
        l.Add(new SceneryAssets.Spec { key = "umbrella_pine", path = PPine, fit = H, target = 12f, staticBatch = false, cull = 0.012f, trunkRadius = 0.35f, foliage = true,
            credit = "Umbrella Pine — rhcreations" + BY });
        l.Add(new SceneryAssets.Spec { key = "rockcliff", path = PCliff, fit = H, target = 25f, cull = 0f,
            channels = C(T("mat:rockcliff")), defaultPaints = P(Palette.CapeTown.SandstoneWarm), credit = "Rockcliff — bumstrum" + BY });
        l.Add(new SceneryAssets.Spec { key = "bokaap_block", path = PMed, fit = H, target = 18f, primer = true, cull = 0.01f,
            channels = C(T("mat:Clay_plaster_01_0", "mat:Clay_plaster_01", "mat:SOLID_COLOR"), T("mat:stacco_01", "mat:stacco_02", "mat:stacco_03", "mat:stacco_04"),
                         T("mat:Gradient_01", "mat:Gradient_02")),
            defaultPaints = P(Palette.CapeTown.BoKaapPink, Palette.CapeTown.BoKaapBlue, Palette.CapeTown.Barrier),
            credit = "Modular modernist Mediterranean buildings kit — ChristosRami.studio" + Mod });
        l.Add(new SceneryAssets.Spec { key = "waterfront_row", path = PEuro, fit = S, target = 0.01f, shadows = false, cull = 0f,
            credit = "European Buildings Asset Pack 1 — EddyNL" + Mod });
        l.Add(new SceneryAssets.Spec { key = "yacht", path = PYacht, fit = M, target = 30f, cull = 0.006f, autoLod1 = 9000, lod1At = 0.08f, credit = "Frickie's yacht — dannzjs" + Mod });
        l.Add(new SceneryAssets.Spec { key = "kiosk_painted", path = PKiosk2, fit = H, target = 3.0f, primer = true,
            channels = C(T("mat:RustyKiosk01")), defaultPaints = P(Palette.Mbare.PlasterOchre), credit = "Rusty Kiosk 01 — randombug" + Mod });
        foreach (var v in new[] { "garbage_truck", "school_bus", "citybus", "towtruck", "rdservtruck", "postvan", "taxi", "ambulance", "fire_truck" })
            l.Add(new SceneryAssets.Spec { key = "civil_" + v, path = PCivil, keep = T(v), fit = S, target = 1f, alignLongAxisZ = true, staticBatch = false,
                cull = 0.01f, credit = "Generic civil service vehicles pack — comrade1280" + Mod });
        // WL1 wildlife (Legacy clips; WildlifeAgent owns LOD, culling and clip time, so no LODGroup: cull = 0). Keys = WildlifeSpawner model keys.
        void Wl(string key, string dir, float size, bool span, string credit) =>
            l.Add(new SceneryAssets.Spec { key = key, path = WlDir + dir + "/" + key + ".glb", fit = span ? M : H, target = size, animated = true, cull = 0f, credit = credit });
        Wl("wl_elephant_bull", "Elephant", 3.3f, false, "African Elephant Bull - Rigged & Animated — animalanimator" + Mod);
        Wl("wl_elephant_bull_lod1", "Elephant", 3.3f, false, "African Elephant Bull - Rigged & Animated — animalanimator" + Mod);
        Wl("wl_hippo", "Hippo", 1.5f, false, "Hippopotamus — Mehrus" + BY);
        Wl("wl_hippo_lod1", "Hippo", 1.5f, false, "Hippopotamus — Mehrus" + Mod);
        Wl("wl_buffalo", "Buffalo", 1.65f, false, "African Buffalo — kenchoo, from Stephengury" + Mod);
        Wl("wl_buffalo_lod1", "Buffalo", 1.65f, false, "African Buffalo — kenchoo, from Stephengury" + Mod);
        Wl("wl_giraffe", "Giraffe", 4.8f, false, "Giraffe — BlueMesh" + Mod);
        Wl("wl_ostrich", "Ostrich", 2.3f, false, "Ostrich — kenchoo, from Stephengury" + Mod);
        Wl("wl_ostrich_lod1", "Ostrich", 2.3f, false, "Ostrich — kenchoo, from Stephengury" + Mod);
        Wl("wl_fish_eagle", "FishEagle", 2.1f, true, "Bald Eagle - Med poly — Urielgc" + BY);
        Wl("wl_kingfisher", "Kingfisher", 0.45f, true, "Belted Kingfisher - in Flight — OSU.Multimedia" + BY);

        foreach (var s in l) if (!d.ContainsKey(s.key)) d[s.key] = s;
    }

    // ------------------------------------------------------------------------------------------------------------
    // Cars: 7 more CarModelProfiles. Physics is GT3R.asset for every car (BuildScene.EnsureCarConfig copies it): the
    // roster only changes looks. Wheel rules follow BuildVisual(): FIRST rule = the tyre (hub + radius), then every
    // other wheel part; triangles are split per corner by quadrant, so merged wheel meshes (Yaris, WRX) work as R34/E36.
    // ------------------------------------------------------------------------------------------------------------
    public static void RegisterCars(Dictionary<string, BuildScene.CarModelProfile> cars)
    {
        void Add(string key, BuildScene.CarModelProfile p) { if (!cars.ContainsKey(key)) cars[key] = p; }
        Add("chiron", new BuildScene.CarModelProfile { id = "CHIRON", display = "Bugatti Chiron", glb = Veh + "BugattiChiron/car_bugatti_chiron.glb",
            configPath = CarCfgDir + "CHIRON.asset", wheels = T("mat:Tire", "mat:Rims", "mat:Brake_rotor"),
            aiHide = T("Steering-wheel", "Seats", "Interior"), paintSlots = T("Body"), length = 4.54f, importYaw = 90f, noToeFix = true, credit = "Free Bugatti Chiron — ALIEEEN" });
        Add("ek9", new BuildScene.CarModelProfile { id = "EK9", display = "Honda Civic Type R (EK9)", glb = Veh + "HondaCivicEK9/car_honda_civic_ek9.glb",
            configPath = CarCfgDir + "EK9.asset", wheels = T("node:WHEEL_"), paintSlots = null, length = 4.18f, noToeFix = true,
            credit = "Honda Civic Type R EK9 (stylized) — marksform" });
    }

    // Garage order (player-selectable). "gt3r" stays the default (RaceRecords.DefaultCar). Same physics for all.
    public static readonly string[] GarageRoster = { "gt3r", "m4gt3", "p930", "r34", "e36", "one1", "chiron", "ek9" };

    // Extra AI liveries: a grid slot can swap its car for one of these (deterministic by seed) — same physics.
    public static readonly string[] ExtraAiCars = { "chiron", "ek9" };   // the 5 game-extracted cars are excluded (docs/CREDITS.md "Excluded assets")

    public static string AiCarForSlot(int slot, int seed) { return ExtraAiCars[(slot * 7 + seed) % ExtraAiCars.Length]; }

    // One-shot import step (plan §1.3): refresh the copied glbs, Legacy/None animation import, then list what resolves.
    public static string Import()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        return SceneryAssets.ConfigureImporters() + "\n" + Report(BuildScene.Cars);
    }

    // Read-only check after import: which new keys / cars resolve to an imported glb.
    public static string Report(Dictionary<string, BuildScene.CarModelProfile> cars)
    {
        var sb = new System.Text.StringBuilder();
        var d = new Dictionary<string, SceneryAssets.Spec>();
        Register(d);
        foreach (var kv in d)
            sb.AppendLine((AssetDatabase.LoadAssetAtPath<GameObject>(kv.Value.path) ? "ok      " : "MISSING ") + kv.Key + "  " + kv.Value.path);
        var c = new Dictionary<string, BuildScene.CarModelProfile>();
        RegisterCars(c);
        foreach (var kv in c)
            sb.AppendLine((AssetDatabase.LoadAssetAtPath<GameObject>(kv.Value.glb) ? "ok      car " : "MISSING car ") + kv.Key + "  " + kv.Value.glb);
        return sb.ToString();
    }
}

// ===== WL1 Wildlife (docs/WILDLIFE_PLAN.md §4.2): runs after SceneryV2 + HD + haze, on the final ground, then saves =====
// Ground = the terrain tiles (Sv2Ground), the Zambezi island rock, else the old plateau/ground meshes, found with temporary
// MeshColliders (the terrain carries no collider at run time; animals are seated here and never ray-cast while racing).
// Every herd spot, path and bird loop is checked by WildlifeSpawner (barrier + 10 m; birds 9 m over the road within 14 m):
// any violation throws, so a bad table can never ship.
public static class Wildlife
{
    public const string SilhouettePath = SceneryAssets.GenDir + "/Materials/WildlifeSilhouette.mat";

    public static Material Silhouette()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(SilhouettePath);
        if (m) return m;
        System.IO.Directory.CreateDirectory(SceneryAssets.GenDir + "/Materials");
        m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "WildlifeSilhouette", enableInstancing = true };
        var c = new Color(0x1E / 255f, 0x1B / 255f, 0x18 / 255f);
        m.SetColor("_BaseColor", c); m.color = c;
        m.SetFloat("_Cull", 0f);   // both faces: wing cards seen from below
        AssetDatabase.CreateAsset(m, SilhouettePath);
        return m;
    }

    static int Rank(string n) => n.Contains("Islands (rock)") ? 3 : n.StartsWith("Sv2Ground") ? 2 : (n.Contains("Plateau") || n.Contains("Ground")) ? 1 : 0;

    public static string Build(string id)
    {
        var scene = EditorSceneManager.GetActiveScene();
        var tp = Object.FindFirstObjectByType<TrackPath>(); if (!tp) return "wildlife: no TrackPath\n";
        tp.Init();
        var old = GameObject.Find("Wildlife"); if (old) Object.DestroyImmediate(old);
        var oldDir = Object.FindFirstObjectByType<WildlifeDirector>(); if (oldDir) Object.DestroyImmediate(oldDir.gameObject);
        var root = new GameObject("Wildlife").transform;
        var tmp = new List<MeshCollider>();
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            if (mf.sharedMesh && Rank(mf.name) > 0 && !mf.GetComponent<Collider>()) tmp.Add(mf.gameObject.AddComponent<MeshCollider>());
        Physics.SyncTransforms();
        float fallback = id == "vicfalls" ? WildlifeSpawner.VfRiverY : 0f;
        float Ground(float x, float z)
        {
            float best = float.NegativeInfinity; int br = 0;
            foreach (var h in Physics.RaycastAll(new Vector3(x, 400f, z), Vector3.down, 900f, ~0, QueryTriggerInteraction.Ignore))
            {
                int r = Rank(h.collider.name); if (r == 0) continue;
                if (r > br || (r == br && h.point.y > best)) { br = r; best = h.point.y; }
            }
            return br > 0 ? best : fallback;
        }
        var specs = new Dictionary<string, SceneryAssets.Spec>(); Phase23Assets.Register(specs);
        int made = 0;
        GameObject Make(string key)
        {
            if (!specs.TryGetValue(key, out var sp) || !AssetDatabase.LoadAssetAtPath<GameObject>(sp.path)) return null;
            var go = SceneryAssets.Place(key, Vector3.zero, 0f, 1f, null);
            if (!go) return null;
            FixBounds(go); made++;
            if (key.StartsWith("wl_buffalo")) Tint(go, 0.48f);   // Cape buffalo read near-black in the field; the source albedo goes pale grey under the HD sun
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            return go;
        }
        string log; int bad;
        try { log = WildlifeSpawner.Build(id, root, tp, Make, Ground, Silhouette(), out bad); }
        finally { foreach (var c in tmp) Object.DestroyImmediate(c); Physics.SyncTransforms(); }
        if (bad > 0) throw new System.Exception("wildlife keep-out violated on " + id + ":\n" + log);
        int cols = 0; foreach (var c in root.GetComponentsInChildren<Collider>(true)) { Object.DestroyImmediate(c); cols++; }
        float keep = tp.wallOffset + WildlifeSpawner.Keep, nearest = float.MaxValue;
        foreach (var ag in root.GetComponentsInChildren<WildlifeAgent>(true))
            nearest = Mathf.Min(nearest, WildlifeDirector.HorizontalDistanceToTrack(tp, ag.transform.position));
        if (nearest < keep) throw new System.Exception($"wildlife {id}: an animal is {nearest:F1} m from the centreline (keep {keep:F1})");
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        return log + $"wildlife {id}: {made} model instances, nearest animal {nearest:F1} m from the centreline (keep-out {keep:F1} m), {cols} colliders removed\n";
    }

    public static string Acacia(string momentId)
    {
        var holder = GameObject.Find("Wildlife")?.transform.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith(momentId));
        if (!holder) return "";
        var ags = holder.GetComponentsInChildren<WildlifeAgent>();
        if (ags.Length == 0) return "";
        var c = ags.Aggregate(Vector3.zero, (a, g) => a + g.transform.position) / ags.Length;
        var tp = Object.FindFirstObjectByType<TrackPath>();
        var p = c + (c - tp.PointAt(tp.Project(c))).normalized * 9f + Vector3.Cross(Vector3.up, (c - tp.PointAt(tp.Project(c))).normalized) * 7f;
        p.y = ags.Min(g => g.transform.position.y) - 0.1f;
        var go = SceneryAssets.Place("acacia", p, 40f, 1.25f, holder);
        if (!go) return "acacia: model missing\n";
        foreach (var col in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        return $"wildlife {momentId}: umbrella acacia at ({p.x:F0},{p.z:F0}), {WildlifeDirector.HorizontalDistanceToTrack(tp, p):F0} m from the centreline\n";
    }

    static readonly Dictionary<Material, Material> tinted = new Dictionary<Material, Material>();
    static void Tint(GameObject go, float k)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
            {
                var src = ms[i]; if (!src) continue;
                if (!tinted.TryGetValue(src, out var t) || !t)
                {
                    string path = SceneryAssets.GenDir + "/Materials/Wl_" + src.name.Replace("/", "_").Replace("|", "_") + "_tint.mat";
                    t = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (!t) { t = new Material(src); AssetDatabase.CreateAsset(t, path); }
                    foreach (var prop in new[] { "_BaseColor", "baseColorFactor", "_Color" })
                        if (t.HasProperty(prop)) { var c = src.GetColor(prop); t.SetColor(prop, new Color(c.r * k, c.g * k, c.b * k, c.a)); }
                    EditorUtility.SetDirty(t);
                    tinted[src] = t;
                }
                ms[i] = t;
            }
            r.sharedMaterials = ms;
        }
    }

    // Imported SkinnedMeshRenderer bounds are in the source's bone space (cm on some files): recompute them from the
    // baked pose in the root bone's space, padded 35 % for the clips, so culling is right with updateWhenOffscreen off.
    static void FixBounds(GameObject go)
    {
        foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!s.sharedMesh) continue;
            var m = new Mesh(); s.BakeMesh(m, true);      // useScale: true → TransformPoint gives the true world pose (false is off by the fit scale)
            var space = s.rootBone ? s.rootBone : s.transform;
            var vs = m.vertices; if (vs.Length == 0) { Object.DestroyImmediate(m); continue; }
            Vector3 mn = Vector3.positiveInfinity, mx = Vector3.negativeInfinity;
            for (int i = 0; i < vs.Length; i += 3)
            {
                var l = space.InverseTransformPoint(s.transform.TransformPoint(vs[i]));
                mn = Vector3.Min(mn, l); mx = Vector3.Max(mx, l);
            }
            s.localBounds = new Bounds((mn + mx) / 2f, (mx - mn) * 1.35f); s.updateWhenOffscreen = false;
            Object.DestroyImmediate(m);
        }
    }
}

// ===== D4 FeelBuild (from AgentScripts/Staging/Feel/Editor/FeelBuild.cs) =====
// D4/D5 scene-builder helpers. `unity command script run` compiles BuildScene.cs as ONE file, so on integration paste this
// class at the end of AgentScripts/BuildScene.cs (the way Phase23Assets / SceneryAssets were) and call it from SetupRace
// (docs/FEEL_GHOST_PLAN.md §4 has the exact lines). Kept separate here so the staged code compiles on its own.

public static class FeelBuild
{
    public const string ProfilePath = "Assets/SunscarRun/ScriptableObjects/CameraFeel.asset";
    public const string GhostMatPath = "Assets/Generated/Feel/GhostMat.mat";
    public const string BlurProfilePath = "Assets/Generated/Feel/SpeedBlurProfile.asset";
    public const string NoisePath = "Packages/com.unity.cinemachine/Presets/Noise/Handheld_normal_mild.asset";

    static void EnsureFolder(string path)
    {
        string dir = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        if (AssetDatabase.IsValidFolder(dir)) return;
        string parent = System.IO.Path.GetDirectoryName(dir).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(dir);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(dir));
    }

    /// <summary>The tuning asset, created with defaults only when missing (hand tuning survives rebuilds, like TrackConfig).</summary>
    public const string SpeedLinePath = "Assets/Generated/Feel/SpeedLine.mat";
    /// <summary>Additive URP particle material for the speed lines, created only when missing (never re-saves a shared
    /// FX asset: re-creating Generated/Materials/Dust.mat while a scene is open drops that scene's dust references).</summary>
    public static Material SpeedLineMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(SpeedLinePath);
        if (m) return m;
        EnsureFolder(SpeedLinePath);
        m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "SpeedLine" };
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetColor("_BaseColor", new Color(1.2f, 1.2f, 1.2f, 1f));
        var dust = AssetDatabase.LoadAssetAtPath<Material>("Assets/Generated/Materials/Dust.mat");
        if (dust) m.SetTexture("_BaseMap", dust.GetTexture("_BaseMap"));
        AssetDatabase.CreateAsset(m, SpeedLinePath);
        return m;
    }

    public static CameraFeelProfile EnsureProfile()
    {
        var p = AssetDatabase.LoadAssetAtPath<CameraFeelProfile>(ProfilePath);
        if (p) return p;
        EnsureFolder(ProfilePath);
        p = ScriptableObject.CreateInstance<CameraFeelProfile>();
        AssetDatabase.CreateAsset(p, ProfilePath);
        return p;
    }

    // D5: EnsureGhostMaterial + SetupRaceFeel come from AgentScripts/Staging/Feel/Editor/FeelBuild.cs with the ghost/rewind scripts.
    /// <summary>Chase: Perlin (Handheld_normal_mild, gain 0 until speed) + ChaseCamFeel (replaces ChaseCamFX's FOV).
    /// Hood / cockpit: Perlin + CameraSpeedNoise (cockpit × 0.5).</summary>
    public static void SetupCameras(CinemachineCamera chase, CinemachineCamera hood, CinemachineCamera cockpit, RaceManager loop, CameraFeelProfile prof)
    {
        var noise = AssetDatabase.LoadAssetAtPath<NoiseSettings>(NoisePath);
        CinemachineBasicMultiChannelPerlin Perlin(CinemachineCamera v)
        {
            var p = v.GetComponent<CinemachineBasicMultiChannelPerlin>() ?? v.gameObject.AddComponent<CinemachineBasicMultiChannelPerlin>();
            p.NoiseProfile = noise; p.AmplitudeGain = 0f; p.FrequencyGain = 1f;
            return p;
        }
        if (chase)
        {
            Perlin(chase);
            var f = chase.GetComponent<ChaseCamFeel>() ?? chase.gameObject.AddComponent<ChaseCamFeel>();
            f.profile = prof; f.loop = loop; f.ownFov = true;
            var legacy = chase.GetComponent<ChaseCamFX>();
            if (legacy) legacy.enabled = false;   // kept (Bind sets its car); ChaseCamFeel owns the FOV now
        }
        if (hood) { Perlin(hood); var n = hood.GetComponent<CameraSpeedNoise>() ?? hood.gameObject.AddComponent<CameraSpeedNoise>(); n.profile = prof; n.cockpit = false; }
        if (cockpit) { Perlin(cockpit); var n = cockpit.GetComponent<CameraSpeedNoise>() ?? cockpit.gameObject.AddComponent<CameraSpeedNoise>(); n.profile = prof; n.cockpit = true; }
    }

    /// <summary>"Speed FX Volume" (global, priority 10, MotionBlur-only profile asset, weight driven by speed) + speed lines on
    /// the rendering camera. lineMat: an additive particle material (BuildScene: FxMaterial("SpeedLine", 1.2f)).</summary>
    public static void SetupSpeedFx(Camera cam, CarController car, Material lineMat, CameraFeelProfile prof)
    {
        EnsureFolder(BlurProfilePath);
        AssetDatabase.DeleteAsset(BlurProfilePath);
        var vp = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(vp, BlurProfilePath);
        var mb = vp.Add<UnityEngine.Rendering.Universal.MotionBlur>(true);
        mb.mode.value = prof.blurObjects ? UnityEngine.Rendering.Universal.MotionBlurMode.CameraAndObjects : UnityEngine.Rendering.Universal.MotionBlurMode.CameraOnly;
        mb.quality.value = UnityEngine.Rendering.Universal.MotionBlurQuality.Low;
        mb.intensity.value = prof.blurIntensity; mb.clamp.value = prof.blurClamp;
        foreach (var c in vp.components) AssetDatabase.AddObjectToAsset(c, vp);
        EditorUtility.SetDirty(vp);
        var go = new GameObject("Speed FX Volume");
        var vol = go.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 10f; vol.weight = 0f; vol.sharedProfile = vp;
        var sb = go.AddComponent<SpeedBlurVolume>(); sb.profile = prof; sb.car = car;
        if (cam)
        {
            var sl = cam.gameObject.AddComponent<SpeedLines>();
            sl.profile = prof; sl.car = car; sl.material = lineMat; sl.cam = cam;
        }
        // CameraAndObjects needs per-object motion vectors on the player car (MeshRenderer default; make it explicit)
        if (car) foreach (var r in car.GetComponentsInChildren<MeshRenderer>(true)) r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
    }


    /// <summary>URP Unlit, alpha-blended car-primary at 35 % (saved, so the transparent variant ships in builds).</summary>
    public static Material EnsureGhostMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(GhostMatPath);
        if (m) return m;
        EnsureFolder(GhostMatPath);
        m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "GhostMat" };
        GhostPlayer.ConfigureTransparent(m, Palette.WithAlpha(Palette.CarPrimary, 0.35f));
        AssetDatabase.CreateAsset(m, GhostMatPath);
        return m;
    }

    /// <summary>RewindSystem + GhostRecorder + GhostPlayer on the Race object (RaceManager's GameObject).</summary>
    public static void SetupRaceFeel(RaceManager loop)
    {
        var go = loop.gameObject;
        var rw = go.GetComponent<RewindSystem>(); if (!rw) rw = go.AddComponent<RewindSystem>();
        rw.manager = loop; rw.bufferSeconds = 10f; rw.circuitRaceUses = 3; rw.timeTrialUses = 0;
        var rec = go.GetComponent<GhostRecorder>(); if (!rec) rec = go.AddComponent<GhostRecorder>();
        rec.manager = loop; rec.sampleHz = 20;
        var gp = go.GetComponent<GhostPlayer>(); if (!gp) gp = go.AddComponent<GhostPlayer>();
        gp.manager = loop; gp.recorder = rec; gp.ghostMaterial = EnsureGhostMaterial();
    }

}

// ================================================================================================================
// D9 HD pass (docs/HD_VISUALS_PLAN.md): PBR materials, HDRI sky, reflection probes, project settings. Called at the end of
// every track builder (after the scene is saved) so a rebuild never wipes it. Source files: HDStaging/ (gitignored).
// ================================================================================================================
public static class HDVisuals
{
    public const string Staging = "HDStaging";                       // project-relative, untracked (gitignore it)
    public const string ArtDir = "Assets/SunscarRun/Art";             // D9: textures under Art/Textures (CC0, docs/CREDITS.md)
    public const string TexDir = ArtDir + "/Textures";
    public const string SkyDir = ArtDir + "/Textures/HDRI";

    // ---------------- texture sets (Poly Haven ids; metres = physical size of one texture tile) ----------------
    public sealed class Set { public string name, ph; public float metres; public bool metal; public float hueKeep = 0.3f; }
    public static readonly Set[] Sets =
    {
        new Set { name = "asphalt_track",         ph = "asphalt_track",            metres = 2.00f },
        new Set { name = "asphalt_street_worn",   ph = "asphalt_04",               metres = 4.04f },
        new Set { name = "laterite_red",          ph = "red_laterite_soil_stones", metres = 2.00f, hueKeep = 0.5f },
        new Set { name = "grass_dry",             ph = "withered_grass",           metres = 2.00f, hueKeep = 0.4f },
        new Set { name = "concrete_precast",      ph = "precast_concrete_wall",    metres = 1.59f },
        new Set { name = "kerb_painted_concrete", ph = "painted_concrete_02",      metres = 4.00f, hueKeep = 0.0f },
        new Set { name = "corrugated_iron",       ph = "corrugated_iron_02",       metres = 2.70f, metal = true, hueKeep = 0.0f },
        new Set { name = "plaster_stucco",        ph = "white_stucco",             metres = 2.00f, hueKeep = 0.0f },
        new Set { name = "sand_coastal",          ph = "sand_03",                  metres = 2.00f },
        new Set { name = "basalt_dark_rock",      ph = "dark_rock",                metres = 2.42f, hueKeep = 0.2f },
    };
    static Set S(string n) => Sets.First(s => s.name == n);

    static string Dst(Set s, string suffix) => $"{TexDir}/{s.name}/{s.ph}_{suffix}";
    public static string Albedo(Set s) => Dst(s, "diff_2k.jpg");
    public static string Normal(Set s) => Dst(s, "nor_gl_2k.jpg");
    public static string MaskMap(Set s) => Dst(s, "mask_2k.png");      // R metallic, G AO, B 0, A smoothness (URP Lit layout)
    public static string DetailMap(Set s) => Dst(s, "detail_1k.png");  // linear grey, mean 0.5 (URP "Detail Albedo x2")
    static string StatsPath(Set s) => Dst(s, "stats.txt");              // linear mean RGB of the albedo

    // =====================================================================================================
    // 1. Import: copy colour + normal, pack rough/AO(/metal) into one mask map, bake a neutral detail map, write stats.
    // =====================================================================================================
    public static string ImportAll()
    {
        var log = new StringBuilder();
        foreach (var s in Sets) log.AppendLine(Import(s));
        foreach (var h in Skies.Values.Select(k => k.hdri).Distinct()) log.AppendLine(ImportHdri(h));
        AssetDatabase.Refresh();
        return log.ToString();
    }

    public static string Import(Set s)
    {
        string src = $"{Staging}/textures/{s.name}";
        if (!Directory.Exists(src)) return $"SKIP {s.name}: {src} missing";
        Directory.CreateDirectory($"{TexDir}/{s.name}");
        File.Copy($"{src}/{s.ph}_diff_2k.jpg", Albedo(s), true);
        File.Copy($"{src}/{s.ph}_nor_gl_2k.jpg", Normal(s), true);

        var rough = LoadJpg($"{src}/{s.ph}_rough_2k.jpg");
        var ao = File.Exists($"{src}/{s.ph}_ao_2k.jpg") ? LoadJpg($"{src}/{s.ph}_ao_2k.jpg") : null;
        var metal = s.metal && File.Exists($"{src}/{s.ph}_metal_2k.jpg") ? LoadJpg($"{src}/{s.ph}_metal_2k.jpg") : null;
        int w = rough.width, h = rough.height;
        var rp = rough.GetPixels32();
        var ap = ao != null && ao.width == w ? ao.GetPixels32() : null;
        var mp = metal != null && metal.width == w ? metal.GetPixels32() : null;
        var mask = new Color32[rp.Length];
        for (int i = 0; i < rp.Length; i++)
            mask[i] = new Color32(mp != null ? mp[i].r : (byte)0, ap != null ? ap[i].r : (byte)255, 0, (byte)(255 - rp[i].r));
        WritePng(MaskMap(s), w, h, mask);

        // albedo statistics (linear) + neutral detail map
        var alb = LoadJpg($"{src}/{s.ph}_diff_2k.jpg");
        var px = alb.GetPixels32();
        var lut = new float[256]; for (int i = 0; i < 256; i++) lut[i] = Mathf.GammaToLinearSpace(i / 255f);
        double r = 0, g = 0, b = 0;
        foreach (var p in px) { r += lut[p.r]; g += lut[p.g]; b += lut[p.b]; }
        r /= px.Length; g /= px.Length; b /= px.Length;
        File.WriteAllText(StatsPath(s), string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.######} {1:0.######} {2:0.######}\n", r, g, b));
        double lumMean = 0.2126 * r + 0.7152 * g + 0.0722 * b;
        int dw = alb.width / 2, dh = alb.height / 2;                   // 1K: 2×2 box filter of the 2K albedo
        var det = new Color32[dw * dh];
        for (int y = 0; y < dh; y++)
            for (int x = 0; x < dw; x++)
            {
                float lr = 0, lg = 0, lb = 0;
                for (int k = 0; k < 4; k++) { var p = px[(2 * y + (k >> 1)) * alb.width + 2 * x + (k & 1)]; lr += lut[p.r]; lg += lut[p.g]; lb += lut[p.b]; }
                lr /= 4; lg /= 4; lb /= 4;
                float lum = 0.2126f * lr + 0.7152f * lg + 0.0722f * lb;
                float n = (float)(0.5 * lum / lumMean);
                float cr = Mathf.Lerp(n, (float)(0.5 * lr / r), s.hueKeep), cg = Mathf.Lerp(n, (float)(0.5 * lg / g), s.hueKeep), cb = Mathf.Lerp(n, (float)(0.5 * lb / b), s.hueKeep);
                det[y * dw + x] = new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(cr * 255), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(cg * 255), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(cb * 255), 0, 255), 255);
            }
        WritePng(DetailMap(s), dw, dh, det);
        Object.DestroyImmediate(rough); Object.DestroyImmediate(alb);
        if (ao) Object.DestroyImmediate(ao);
        if (metal) Object.DestroyImmediate(metal);

        AssetDatabase.Refresh();
        Configure(Albedo(s), srgb: true, normal: false, max: 2048);
        Configure(Normal(s), srgb: false, normal: true, max: 2048);
        Configure(MaskMap(s), srgb: false, normal: false, max: 2048);
        Configure(DetailMap(s), srgb: false, normal: false, max: 1024);
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, "OK {0}: {1}x{2}, albedo linear mean {3:0.000} {4:0.000} {5:0.000}", s.name, w, h, r, g, b);
    }

    static Texture2D LoadJpg(string path)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!t.LoadImage(File.ReadAllBytes(path))) throw new System.Exception("cannot decode " + path);
        return t;
    }

    static void WritePng(string path, int w, int h, Color32[] px)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
        t.SetPixels32(px); t.Apply(false);
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }

    static void Configure(string path, bool srgb, bool normal, int max)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        ti.sRGBTexture = srgb;
        ti.mipmapEnabled = true;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.filterMode = FilterMode.Trilinear;
        ti.anisoLevel = 8;                                    // Quality "PC" forces aniso on anyway (anisotropicTextures: 2)
        ti.maxTextureSize = max;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;  // BC7 / BC5 on macOS
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = false;
        ti.streamingMipmaps = false;
        ti.SaveAndReimport();
    }

    static Vector3 Stats(Set s)
    {
        var f = File.ReadAllText(StatsPath(s)).Trim().Split(' ');
        return new Vector3(float.Parse(f[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(f[2], System.Globalization.CultureInfo.InvariantCulture));
    }

    // =====================================================================================================
    // 2. Per-track material swap.
    //    Base  : the PBR set replaces the procedural base map. _BaseColor = palette / albedo mean (linear), so the surface's
    //            mean colour is still the Palette colour (art bible) and the photo adds value + hue detail.
    //            metricUV: ribbon UVs are rewritten to metres (u = across, v = along), so tiling = 1 / set metres.
    //    Detail: the procedural base map stays (stripes, flag blocks, facades, macro ground variation) and the PBR set comes
    //            in as URP Lit Detail Albedo x2 + Detail Normal at its real-world scale.
    // =====================================================================================================
    public enum Mode { Base, Detail }
    public sealed class Surf
    {
        public string mat, set; public Mode mode;
        public float vTile;            // Base+metricUV: the ribbon's vTile (metres per v unit as built)
        public Vector2 uvMetres;       // Detail: metres per UV unit before the material's base tiling (0 = use fixedTiling)
        public Vector2 fixedTiling;    // Detail: detail tiling relative to the base UVs, when the mesh UVs are not metric
        public float smooth = 1f;      // Base: multiplier on the map smoothness (_Smoothness); Detail: scalar override (<0 keeps)
        public bool smoothFromMap = true;
        public float normal = 1f, detailAlbedo = 1f, metallic = -1f, tileMul = 1f, lift = 1f;   // lift: albedo × (dark tar read as a flat black void under ACES)
        public float tintKeep = 1f;    // Base: share of the old palette hue kept (B02 A007: Savanna road tint ≤ 35 % over the asphalt)
    }
    static Surf B(string mat, string set, float vTile, float smooth = 1f, float normal = 1f, float tileMul = 1f, float lift = 1f) =>
        new Surf { mat = mat, set = set, mode = Mode.Base, vTile = vTile, smooth = smooth, normal = normal, tileMul = tileMul, lift = lift };
    static Surf D(string mat, string set, float uvMu, float uvMv, float normal = 1f, float albedo = 1f, float smooth = -1f) =>
        new Surf { mat = mat, set = set, mode = Mode.Detail, uvMetres = new Vector2(uvMu, uvMv), normal = normal, detailAlbedo = albedo, smooth = smooth };
    static Surf DF(string mat, string set, float tu, float tv, float normal = 1f, float albedo = 1f, float smooth = -1f, float metallic = -1f) =>
        new Surf { mat = mat, set = set, mode = Mode.Detail, fixedTiling = new Vector2(tu, tv), normal = normal, detailAlbedo = albedo, smooth = smooth, metallic = metallic };

    // UV facts from BuildScene.cs: Ribbon/RibbonV/WallV: u 0..1 across, v = dist / vTile. PlaneMesh: 0..1 over the plane.
    // VfQuad/CtQuad grounds: one UV unit = 26 m (Quay 16 m). Box() = Unity cube, 0..1 per face (not metric -> fixedTiling).
    public static readonly Dictionary<string, (string gen, Surf[] surfs)> Tracks = new Dictionary<string, (string, Surf[])>
    {
        ["savanna"] = ("Assets/Generated", new[]
        {
            new Surf { mat = "Road", set = "asphalt_track", mode = Mode.Base, vTile = 16f, tileMul = 1.25f, tintKeep = 0.12f, lift = 0.5f },   // B02 A007: was flat saturated red
            D("Road", "laterite_red", 1f, 1f, normal: 0.5f, albedo: 0.3f),   // laterite grit through the tar (aggregate at 10 m)
            D("Barrier", "concrete_precast", 2.5f, 6f, normal: 0.6f),               // B02 A008: precast grain on the red/white barrier
            D("Savanna", "grass_dry", 1800f, 1800f, albedo: 0.8f),
            D("Curb", "kerb_painted_concrete", 1f, 1f, normal: 0.6f),          // RoadGen: curb UVs are metres
            D("SavannaVerge", "grass_dry", 1f, 1f, albedo: 0.8f),
        }),
        ["mbare"] = ("Assets/Generated/Mbare", new[]
        {
            new Surf { mat = "MbRoad", set = "asphalt_street_worn", mode = Mode.Base, vTile = 12f, lift = 1.7f },
            new Surf { mat = "MbRunOff", set = "asphalt_street_worn", mode = Mode.Base, vTile = 8f, smooth = 0.9f, lift = 1.4f },
            B("MbVerge", "laterite_red", 8f),
            D("MbGround", "laterite_red", 1600f, 1600f, albedo: 0.8f),
            D("MbCurb", "kerb_painted_concrete", 1f, 1f, normal: 0.6f),
            D("MbJersey", "concrete_precast", 1.0f, 8f),
            D("MbStripedWall", "concrete_precast", 1.0f, 8f),
            D("MbDurawall", "concrete_precast", 1.8f, 1.55f),
            // B09: plot durawalls (cube UVs = one panel per face) get the precast grain so sunlit panels keep texture
            DF("MbdDurawall", "concrete_precast", 1.2f, 1f, albedo: 0.9f), DF("MbdDurawallPost", "concrete_precast", 0.3f, 1f, albedo: 0.9f),
            DF("MbdDurawallCream", "concrete_precast", 1.2f, 1f, albedo: 0.9f), DF("MbdDurawallOchre", "concrete_precast", 1.2f, 1f, albedo: 0.9f),
            DF("MbdDurawallPink", "concrete_precast", 1.2f, 1f, albedo: 0.9f), DF("MbdDurawallSky", "concrete_precast", 1.2f, 1f, albedo: 0.9f),
            DF("MbdPlasterOchre", "plaster_stucco", 4f, 2f, normal: 0.7f),
            DF("MbdPlasterTerracotta", "plaster_stucco", 4f, 2f, normal: 0.7f),
            DF("MbdPlasterMint", "plaster_stucco", 4f, 2f, normal: 0.7f),
            DF("MbdTinGalv", "corrugated_iron", 2f, 2f, smooth: 0.45f, metallic: 0.6f),
            DF("MbdTinRust", "corrugated_iron", 2f, 2f, albedo: 1.2f),
        }),
        ["vicfalls"] = ("Assets/Generated/VicFalls", new[]
        {
            B("VfRoad", "asphalt_track", 12f, tileMul: 1.25f, lift: 2.7f),   // R-final: was a black void at 1.0
            new Surf { mat = "VfRoadWet", set = "asphalt_track", mode = Mode.Base, vTile = 12f, tileMul = 1.25f, smoothFromMap = false, smooth = 0.72f, normal = 0.6f, lift = 2.7f },
            B("VfRunOff", "asphalt_street_worn", 8f),
            B("VfVerge", "sand_coastal", 8f),
            D("VfGround", "grass_dry", 26f, 26f, albedo: 0.8f),
            D("VfForestFloor", "laterite_red", 26f, 26f, albedo: 0.6f),
            D("VfCurb", "kerb_painted_concrete", 1f, 1f, normal: 0.6f),
            DF("VfBasaltLong", "basalt_dark_rock", 10f, 8f),
            // B04a (A025/A028): the HD basalt on real cliff geometry with metre UVs, tinted warm brown-black (spec §3.2)
            new Surf { mat = "VfBasaltCliff", set = "basalt_dark_rock", mode = Mode.Base, vTile = 0f, tileMul = 4f, smoothFromMap = false, smooth = 0.15f, normal = 0.8f },
            new Surf { mat = "VfBasaltCliffWet", set = "basalt_dark_rock", mode = Mode.Base, vTile = 0f, tileMul = 4f, smoothFromMap = false, smooth = 0.4f, normal = 0.7f },
            new Surf { mat = "VfRimRock", set = "basalt_dark_rock", mode = Mode.Base, vTile = 0f, tileMul = 2f, smoothFromMap = false, smooth = 0.3f, normal = 1f },
            DF("VfBasaltShort", "basalt_dark_rock", 10f, 8f),
            DF("VfBasaltWet", "basalt_dark_rock", 10f, 8f, normal: 0.8f),
            DF("VfStoneWall", "basalt_dark_rock", 2f, 4f),
            DF("VfdHotelStucco", "plaster_stucco", 8f, 4f, normal: 0.6f),     // B08 (A055): stucco grain on the hotel
            DF("VfdMarkerStone", "plaster_stucco", 2f, 1.5f, normal: 0.9f),   // B08: dressed-stone grain on the viewpoint marker
        }),
        ["capetown"] = ("Assets/Generated/CapeTown", new[]
        {
            B("CtRoad", "asphalt_track", 12f, tileMul: 1.25f, lift: 2.7f),   // R-final: was a black void at 1.0
            B("CtRunOff", "asphalt_street_worn", 8f),
            D("CtGround", "grass_dry", 26f, 26f, albedo: 0.7f),
            D("CtQuayGround", "concrete_precast", 16f, 16f),
            D("CtCurb", "kerb_painted_concrete", 1f, 1f, normal: 0.6f),
            DF("CtBarrier", "concrete_precast", 1f, 5f, normal: 0.5f),
            DF("CtStoneWall", "concrete_precast", 2f, 4f),
            DF("CtdClockTrim", "plaster_stucco", 2f, 2f, normal: 0.6f),        // B06: stucco grain on the clock tower trims
            DF("CtdClockBrick", "plaster_stucco", 2f, 4f, normal: 0.6f),
            DF("CtdQuayConcrete", "concrete_precast", 2f, 2f, normal: 0.6f),
        }),
    };

    public static string Materials(string track)
    {
        var (gen, surfs) = Tracks[track];
        var log = new StringBuilder();
        var touched = new HashSet<Material>();
        foreach (var sf in surfs)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>($"{gen}/Materials/{sf.mat}.mat");
            if (!m) { log.AppendLine($"skip {sf.mat}: not found under {gen}/Materials"); continue; }
            var s = S(sf.set);
            if (!File.Exists(StatsPath(s))) throw new System.Exception($"run HDVisuals.ImportAll first ({s.name} missing)");
            if (sf.mode == Mode.Base) ApplyBase(m, s, sf); else ApplyDetail(m, s, sf);
            EditorUtility.SetDirty(m); touched.Add(m);
            log.AppendLine($"{sf.mode} {sf.mat} <- {s.name}  tiling {m.GetTextureScale(sf.mode == Mode.Base ? "_BaseMap" : "_DetailAlbedoMap")}  baseColor {m.GetColor("_BaseColor")}");
        }
        log.AppendLine(Meshes(surfs, touched));
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    static void ApplyBase(Material m, Set s, Surf sf)
    {
        // palette = what the surface averaged to before (base colour × mean of the procedural base map)
        Color pal = m.GetColor("_BaseColor");
        if (m.GetTexture("_BaseMap") is Texture2D old && old.isReadable && !AssetDatabase.GetAssetPath(old).StartsWith(ArtDir))
        {
            var mip = old.GetPixels(Mathf.Max(0, old.mipmapCount - 1));
            Color avg = Color.black; foreach (var c in mip) avg += c; avg /= Mathf.Max(1, mip.Length);
            pal = new Color(pal.r * avg.r, pal.g * avg.g, pal.b * avg.b, pal.a);
        }
        if (sf.tintKeep < 1f) { float l = pal.grayscale; pal = Color.Lerp(new Color(l, l, l, pal.a), pal, sf.tintKeep); }
        Vector3 mean = Stats(s); Color lin = pal.linear;
        var tint = new Color(Mathf.Min(40f, sf.lift * lin.r / Mathf.Max(1e-4f, mean.x)), Mathf.Min(40f, sf.lift * lin.g / Mathf.Max(1e-4f, mean.y)), Mathf.Min(40f, sf.lift * lin.b / Mathf.Max(1e-4f, mean.z)), pal.a);   // cap 40: asphalt_track's albedo mean is 0.018 (a cap of 4 left the tar black)
        m.SetColor("_BaseColor", tint.gamma);
        m.SetTexture("_BaseMap", Tex(Albedo(s)));
        float tile = s.metres * sf.tileMul;
        m.SetTextureScale("_BaseMap", new Vector2(1f / tile, 1f / tile));   // UVs are metres after Meshes() (metricUV)
        m.SetTextureOffset("_BaseMap", Vector2.zero);
        m.SetTexture("_BumpMap", Tex(Normal(s))); m.SetFloat("_BumpScale", sf.normal); m.EnableKeyword("_NORMALMAP");
        var mask = Tex(MaskMap(s));
        m.SetTexture("_OcclusionMap", mask); m.SetFloat("_OcclusionStrength", 1f); m.EnableKeyword("_OCCLUSIONMAP");
        if (sf.smoothFromMap)
        {
            m.SetTexture("_MetallicGlossMap", mask); m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_SmoothnessTextureChannel", 0f); m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            m.SetFloat("_Smoothness", Mathf.Clamp01(sf.smooth));
        }
        else
        {
            m.SetTexture("_MetallicGlossMap", null); m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Smoothness", Mathf.Clamp01(sf.smooth)); m.SetFloat("_Metallic", 0f);
        }
    }

    static void ApplyDetail(Material m, Set s, Surf sf)
    {
        Vector2 baseTiling = m.GetTexture("_BaseMap") ? m.GetTextureScale("_BaseMap") : Vector2.one;
        Vector2 t = sf.uvMetres.x > 0
            ? new Vector2(sf.uvMetres.x / Mathf.Max(1e-4f, baseTiling.x) / s.metres, sf.uvMetres.y / Mathf.Max(1e-4f, baseTiling.y) / s.metres)
            : sf.fixedTiling;   // URP: detailUV = (base-tiled UV) × _DetailAlbedoMap_ST
        m.SetTexture("_DetailAlbedoMap", Tex(DetailMap(s)));
        m.SetTextureScale("_DetailAlbedoMap", t); m.SetTextureOffset("_DetailAlbedoMap", Vector2.zero);
        m.SetTexture("_DetailNormalMap", Tex(Normal(s)));
        m.SetFloat("_DetailAlbedoMapScale", sf.detailAlbedo);
        m.SetFloat("_DetailNormalMapScale", sf.normal);
        bool scaled = !Mathf.Approximately(sf.detailAlbedo, 1f);
        SetKw(m, "_DETAIL_MULX2", !scaled); SetKw(m, "_DETAIL_SCALED", scaled);
        if (sf.smooth >= 0f) m.SetFloat("_Smoothness", sf.smooth);
        if (sf.metallic >= 0f) m.SetFloat("_Metallic", sf.metallic);
    }

    static void SetKw(Material m, string k, bool on) { if (on) m.EnableKeyword(k); else m.DisableKeyword(k); }

    // =====================================================================================================
    // B11 (A069-A076, A008, A015): ground and surfaces, material level only (no new renderers, no extra draw calls).
    //   * SceneryV2 ground → Sunscar/Ground: two-scale rotated detail (no 2 m grid), world macro overlay, per-track colour script.
    //   * Road tar → Sunscar/Surface (same URP Lit property names): macro second sample, tyre-wear bands, repair patches,
    //     cracks, oil; run-offs/verges get macro variation; walls get streaks + a dirt band at the foot; stone walls get an
    //     HD world-triplanar base instead of the Tex() brick (A076). Runs after Track() in every build, and as a retrofit.
    // =====================================================================================================
    public sealed class B11Ground { public Color dry, patch, grade = Color.white; public float dryAmt = 0.3f, patchAmt = 0.2f, sat = 1f, macroVar = 0.22f, detail = 0.8f, tile2 = 3.7f; }
    public static readonly Dictionary<string, B11Ground> B11Grounds = new Dictionary<string, B11Ground>
    {
        // Savanna: gold dry grass and red-brown bare earth patches (SAD §5.11 'grass-gold')
        ["savanna"]  = new B11Ground { dry = Pal("#B39556"), patch = Pal("#8E5A38"), dryAmt = 0.45f, patchAmt = 0.3f, sat = 0.95f, macroVar = 0.24f, grade = new Color(1.02f, 0.99f, 0.93f) },
        // Mbare: dusty, desaturated laterite with grey compacted and khaki grass patches (not a red void)
        ["mbare"]    = new B11Ground { dry = Pal("#8C8460"), patch = Pal("#77695A"), dryAmt = 0.35f, patchAmt = 0.35f, sat = 0.8f, macroVar = 0.24f, grade = new Color(0.97f, 0.95f, 0.95f) },
        // Victoria Falls: olive/khaki dry-season grass (no golf-course green), Kalahari sand patches
        ["vicfalls"] = new B11Ground { dry = Pal("#8E8452"), patch = Pal("#8A6444"), dryAmt = 0.45f, patchAmt = 0.25f, sat = 0.78f, macroVar = 0.22f, grade = new Color(1.03f, 0.98f, 0.9f) },
        // Cape Town: fynbos grey-green with pale sand patches
        ["capetown"] = new B11Ground { dry = Pal("#83866C"), patch = Pal("#A89C84"), dryAmt = 0.5f, patchAmt = 0.25f, sat = 0.7f, macroVar = 0.2f, grade = new Color(0.98f, 1.0f, 0.96f) },
    };
    static Color Pal(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    public sealed class B11Surf { public string mat; public float wear, patch, crack, oil, macroVar = 0.25f, macroTex = 0.35f, macroMul = 20f, streak, sat = 1f, dirtH = 0f; public string triSet; public Color triColour; public float triTile = 2f; public Color? baseColour; public float floor; }
    static B11Surf Tar(string m, float wear = 0.5f, float patch = 0.5f, float crack = 0.5f, float oil = 0.4f) => new B11Surf { mat = m, wear = wear, patch = patch, crack = crack, oil = oil, macroVar = 0.3f, macroTex = 0.45f, floor = 1f };
    static B11Surf Wall(string m, float streak = 0.6f, float sat = 0.9f, float dirtH = 0.45f, float macroTex = 0f) => new B11Surf { mat = m, streak = streak, sat = sat, dirtH = dirtH, macroVar = 0.28f, macroTex = macroTex };
    public static readonly Dictionary<string, B11Surf[]> B11Surfs = new Dictionary<string, B11Surf[]>
    {
        ["savanna"] = new[]
        {
            Tar("Road", wear: 0.45f, patch: 0.35f, crack: 0.45f, oil: 0.3f),
            // A008: sun-faded, dusty red/white precast (no toy blocks): lower saturation, streaks, red-dust foot
            new B11Surf { mat = "Barrier", streak = 0.8f, sat = 0.72f, dirtH = 0.55f, macroVar = 0.3f, baseColour = new Color(0.86f, 0.84f, 0.8f) },
            new B11Surf { mat = "SavannaVerge", macroVar = 0.3f, macroTex = 0f, sat = 0.9f },
        },
        ["mbare"] = new[]
        {
            Tar("MbRoad", wear: 0.45f, patch: 0.7f, crack: 0.6f, oil: 0.55f),
            new B11Surf { mat = "MbRunOff", patch = 0.5f, crack = 0.5f, oil = 0.2f, macroVar = 0.3f, macroTex = 0.4f, floor = 0.8f },
            new B11Surf { mat = "MbVerge", macroVar = 0.3f, macroTex = 0.4f, sat = 0.82f },
            Wall("MbJersey"), Wall("MbStripedWall", sat: 0.85f), Wall("MbDurawall", streak: 0.7f),
        },
        ["vicfalls"] = new[]
        {
            Tar("VfRoad"), Tar("VfRoadWet", wear: 0.35f, oil: 0.2f),
            new B11Surf { mat = "VfRunOff", patch = 0.4f, crack = 0.4f, macroVar = 0.3f, macroTex = 0.4f, floor = 0.8f },
            // A074: Kalahari sand verge, desaturated toward the ground and broken up (no hard red patches)
            new B11Surf { mat = "VfVerge", macroVar = 0.35f, macroTex = 0.45f, sat = 0.62f },
            // A076: basalt stone wall, HD world-triplanar (was a Tex() brick)
            new B11Surf { mat = "VfStoneWall", triSet = "basalt_dark_rock", triColour = Pal("#5C5046"), triTile = 2.4f, streak = 0.5f, dirtH = 0.4f, macroVar = 0.3f, macroTex = 0.4f, macroMul = 6f },
        },
        ["capetown"] = new[]
        {
            Tar("CtRoad", wear: 0.5f, patch: 0.4f, crack: 0.4f, oil: 0.35f),
            new B11Surf { mat = "CtRunOff", patch = 0.4f, crack = 0.4f, macroVar = 0.3f, macroTex = 0.4f, floor = 0.8f },
            Wall("CtBarrier", streak: 0.6f), Wall("CtSeaWall", streak: 0.7f),
            // A075 quay concrete: macro + streaks; A076 CT wall: HD plaster/concrete world-triplanar (was a Tex() brick)
            Wall("CtdQuayConcrete", streak: 0.5f, dirtH: 0f), 
            new B11Surf { mat = "CtStoneWall", triSet = "plaster_stucco", triColour = Pal("#B4A896"), triTile = 2f, streak = 0.7f, dirtH = 0.45f, macroVar = 0.3f, macroTex = 0.3f, macroMul = 6f },
        },
    };
    const string B11Noise = "Assets/Generated/CtNoiseRGBA.asset";
    // FIX-R6 (A071): minimum mean albedo (linear) of the tar per track = ~0.12 radiance / (sun + sky ambient). asphalt_track's
    // photo averages 0.016 (fresh black bitumen) and CtRoad's derived tint was 0.30-0.47, so the CT tar averaged 0.006 and the
    // VF tar 0.013: a black void. The floor only lifts (and half-desaturates the lift), so Savanna/Mbare stay as they were.
    public static readonly Dictionary<string, float> B11TarFloor = new Dictionary<string, float> { ["savanna"] = 0.022f, ["mbare"] = 0.02f, ["vicfalls"] = 0.055f, ["capetown"] = 0.055f };

    public static string B11(string track)
    {
        var log = new StringBuilder();
        var noise = AssetDatabase.LoadAssetAtPath<Texture2D>(B11Noise);
        if (!noise) return "B11: noise texture missing (" + B11Noise + ")";
        // ---- ground ----
        var gsh = Shader.Find("Sunscar/Ground");
        var gm = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Generated/SceneryV2/{track}/Sv2Ground.mat");
        if (gm && gsh && B11Grounds.TryGetValue(track, out var gp))
        {
            var det = gm.GetTexture("_DetailAlbedoMap"); var dn = gm.GetTexture("_DetailNormalMap");
            float dScale = gm.HasProperty("_DetailAlbedoMapScale") ? gm.GetFloat("_DetailAlbedoMapScale") : 0.8f;
            var macro = gm.GetTexture("_BaseMap"); var tint = gm.GetColor("_BaseColor");
            gm.shader = gsh;
            gm.SetTexture("_BaseMap", macro); gm.SetTextureScale("_BaseMap", Vector2.one); gm.SetColor("_BaseColor", tint);
            gm.SetTexture("_DetailAlbedoMap", det); gm.SetTexture("_DetailNormalMap", dn); gm.SetTexture("_Noise", noise);
            var set = Sets.First(x => x.name == (track == "mbare" ? "laterite_red" : "grass_dry"));
            gm.SetFloat("_Tile", set.metres); gm.SetFloat("_Tile2Mul", gp.tile2);
            gm.SetFloat("_DetailAlbedoMapScale", Mathf.Min(dScale, gp.detail)); gm.SetFloat("_DetailNormalMapScale", 0.8f);
            gm.SetFloat("_MacroTile", 38f); gm.SetFloat("_MacroVar", gp.macroVar);
            gm.SetColor("_DryColor", gp.dry); gm.SetFloat("_DryAmt", gp.dryAmt); gm.SetColor("_PatchColor", gp.patch); gm.SetFloat("_PatchAmt", gp.patchAmt);
            gm.SetColor("_Grade", gp.grade); gm.SetFloat("_Sat", gp.sat); gm.SetFloat("_Smoothness", 0.06f);
            gm.enableInstancing = true;
            EditorUtility.SetDirty(gm);
            log.AppendLine($"B11 ground {track}: Sunscar/Ground (detail {set.metres} m + {set.metres * gp.tile2:F1} m rotated, macro 38/163 m, sat {gp.sat})");
        }
        else log.AppendLine($"B11 ground {track}: skipped (mat {(gm ? "ok" : "missing")}, shader {(gsh ? "ok" : "missing")})");
        // ---- surfaces ----
        var ssh = Shader.Find("Sunscar/Surface");
        var (gen, _) = Tracks[track];
        foreach (var sf in B11Surfs[track])
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>($"{gen}/Materials/{sf.mat}.mat");
            if (!m) { log.AppendLine($"  skip {sf.mat}: not found"); continue; }
            // idempotent: the HD table says what the URP Lit keywords meant (keywords are dropped once the shader is switched)
            var hdS = Tracks[track].surfs.Where(x => x.mat == sf.mat).ToList();
            var dS = hdS.FirstOrDefault(x => x.mode == Mode.Detail);
            bool lit = m.shader != ssh;
            bool gloss = hdS.Count > 0 ? hdS.Any(x => x.mode == Mode.Base && x.smoothFromMap) : lit ? m.IsKeywordEnabled("_METALLICSPECGLOSSMAP") : m.GetFloat("_UseGlossMap") > 0.5f;
            float detA = dS != null ? dS.detailAlbedo : lit ? 0f : m.GetFloat("_DetailAlbedoMapScale");
            float detN = dS != null ? dS.normal : lit ? 0f : m.GetFloat("_DetailNormalMapScale");
            bool hadBump = m.GetTexture("_BumpMap");
            if (m.shader != ssh) m.shader = ssh;
            if (!hadBump && m.GetFloat("_Triplanar") < 0.5f) m.SetFloat("_BumpScale", 0f);
            m.SetFloat("_UseGlossMap", gloss ? 1f : 0f);
            m.SetFloat("_DetailAlbedoMapScale", detA); m.SetFloat("_DetailNormalMapScale", detN);
            m.SetTexture("_Noise", noise);
            if (sf.triSet != null)
            {
                var s = S(sf.triSet); Vector3 mean = Stats(s); Color lin = sf.triColour.linear;
                m.SetTexture("_BaseMap", Tex(Albedo(s))); m.SetTextureScale("_BaseMap", Vector2.one); m.SetTextureOffset("_BaseMap", Vector2.zero);
                m.SetTexture("_BumpMap", Tex(Normal(s))); m.SetFloat("_BumpScale", 0.9f);
                m.SetTexture("_OcclusionMap", Tex(MaskMap(s))); m.SetFloat("_OcclusionStrength", 1f);
                m.SetColor("_BaseColor", new Color(Mathf.Min(40f, lin.r / Mathf.Max(1e-4f, mean.x)), Mathf.Min(40f, lin.g / Mathf.Max(1e-4f, mean.y)), Mathf.Min(40f, lin.b / Mathf.Max(1e-4f, mean.z))).gamma);
                m.SetFloat("_Triplanar", 1f); m.SetFloat("_TriTile", sf.triTile);
                m.SetFloat("_DetailAlbedoMapScale", 0f); m.SetFloat("_DetailNormalMapScale", 0f);
                m.SetFloat("_Smoothness", 0.12f); m.SetFloat("_UseGlossMap", 0f);
            }
            else m.SetFloat("_Triplanar", 0f);
            if (sf.baseColour.HasValue) m.SetColor("_BaseColor", sf.baseColour.Value);
            string tarNote = "";
            var bS = hdS.FirstOrDefault(x => x.mode == Mode.Base);
            if (sf.floor > 0f && bS != null && sf.triSet == null)
            {
                Vector3 mean = Stats(S(bS.set)); Color bc = m.GetColor("_BaseColor"); Color lin = bc.linear;
                float lum = lin.r * mean.x * 0.2126f + lin.g * mean.y * 0.7152f + lin.b * mean.z * 0.0722f, want = B11TarFloor[track] * sf.floor;
                if (lum < want * 0.98f)
                {
                    float k = want / Mathf.Max(1e-5f, lum); float grey = (lin.r * mean.x + lin.g * mean.y + lin.b * mean.z) / 3f;
                    Color t = new Color(Mathf.Lerp(lin.r * mean.x, grey, 0.5f) * k / mean.x, Mathf.Lerp(lin.g * mean.y, grey, 0.5f) * k / mean.y, Mathf.Lerp(lin.b * mean.z, grey, 0.5f) * k / mean.z, bc.a);
                    m.SetColor("_BaseColor", t.gamma);
                    tarNote = $" tar floor {lum:F4} -> {want:F4}";
                }
            }
            m.SetFloat("_MacroVar", sf.macroVar); m.SetFloat("_MacroTex", sf.macroTex); m.SetFloat("_MacroMul", sf.macroMul);
            m.SetFloat("_Wear", sf.wear); m.SetFloat("_Patch", sf.patch); m.SetFloat("_Crack", sf.crack); m.SetFloat("_Oil", sf.oil);
            m.SetFloat("_Streak", sf.streak); m.SetFloat("_Sat", sf.sat);
            // dirt band: the median foot height of the renderers using this material in the open scene
            float dirtY = -1000f;
            if (sf.dirtH > 0f)
            {
                var ys = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.sharedMaterials.Contains(m)).Select(r => r.bounds.min.y).OrderBy(y => y).ToList();
                if (ys.Count > 0) dirtY = ys[ys.Count / 2];
            }
            m.SetFloat("_DirtY", dirtY); m.SetFloat("_DirtH", sf.dirtH);
            m.SetColor("_DirtColor", track == "capetown" ? Pal("#5E5546") : track == "vicfalls" ? Pal("#5A3F2C") : Pal("#6A4630"));
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            log.AppendLine($"  {sf.mat}: Sunscar/Surface wear {sf.wear} patch {sf.patch} crack {sf.crack} oil {sf.oil} streak {sf.streak} tri {sf.triSet ?? "-"} dirtY {dirtY:F2}{tarNote}");
        }
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    // FIX-R6: Bo-Kaap street setts = ambientCG PavingStones150 (CC0, HDStaging/campaign/cobble_paving150, 0.9 m tile), tinted
    // from beige to weathered grey-brown, with its normal + AO. Replaces the purple 32 px CtCobbleTex. Idempotent.
    const string CobbleSrc = "HDStaging/campaign/cobble_paving150", CobbleDir = ArtDir + "/Textures/cobble_paving150";
    public static string CtCobbleHD(Material m)
    {
        if (!m) return "CtCobble: material missing";
        if (!AssetDatabase.IsValidFolder(CobbleDir)) AssetDatabase.CreateFolder(ArtDir + "/Textures", "cobble_paving150");
        foreach (var k in new[] { "Color", "NormalGL", "AmbientOcclusion" })
        {
            string src = $"{CobbleSrc}/PavingStones150_1K-JPG_{k}.jpg", dst = $"{CobbleDir}/PavingStones150_1K-JPG_{k}.jpg";
            if (File.Exists(dst)) continue;
            if (!File.Exists(src)) return "CtCobble: " + src + " missing";
            File.Copy(src, dst);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport);
            var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
            if (k == "NormalGL") ti.textureType = TextureImporterType.NormalMap;
            if (k == "AmbientOcclusion") ti.sRGBTexture = false;
            ti.anisoLevel = 8; ti.SaveAndReimport();
        }
        m.SetTexture("_BaseMap", Tex($"{CobbleDir}/PavingStones150_1K-JPG_Color.jpg"));
        m.SetTextureScale("_BaseMap", new Vector2(1f / 0.9f, 1f / 0.9f)); m.SetTextureOffset("_BaseMap", Vector2.zero);   // RoadGen UVs are metres
        m.SetColor("_BaseColor", new Color(0.66f, 0.68f, 0.76f));   // beige (0.49 0.45 0.37) -> weathered grey setts
        m.SetTexture("_BumpMap", Tex($"{CobbleDir}/PavingStones150_1K-JPG_NormalGL.jpg")); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_OcclusionMap", Tex($"{CobbleDir}/PavingStones150_1K-JPG_AmbientOcclusion.jpg")); m.SetFloat("_OcclusionStrength", 1f); m.EnableKeyword("_OCCLUSIONMAP");
        m.SetFloat("_Smoothness", 0.22f); m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
        return "CtCobble: PavingStones150 HD (0.9 m tile, grey tint)";
    }

    public static string B11All(string only = "")
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var scenes = new Dictionary<string, string>
        {
            ["savanna"] = "Assets/SunscarRun/Scenes/SavannaCircuit.unity", ["mbare"] = "Assets/SunscarRun/Scenes/MbareStreet.unity",
            ["vicfalls"] = "Assets/SunscarRun/Scenes/VictoriaFalls.unity", ["capetown"] = "Assets/SunscarRun/Scenes/CapeTown.unity",
        };
        var log = new StringBuilder();
        foreach (var kv in scenes)
        {
            if (only.Length > 0 && only != kv.Key) continue;
            var sc = EditorSceneManager.OpenScene(kv.Value, OpenSceneMode.Single);
            log.AppendLine("== " + kv.Key); log.AppendLine(B11(kv.Key));
            if (kv.Key == "savanna") log.AppendLine(BuildScene.B11Savanna());
            if (kv.Key == "vicfalls") log.AppendLine(BuildScene.B11Tyres());
            if (kv.Key == "mbare") log.AppendLine(BuildScene.B11MbareRocks());
            EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc);
        }
        return log.ToString();
    }
    static Texture2D Tex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path) ?? throw new System.Exception("missing " + path);

    // Normal / detail maps need tangents (the ribbons and merged dressing meshes are built without them), and Base+metricUV
    // ribbons get metre UVs: per vertex pair (left, right) u = uv.x × pair width, v = uv.y × vTile. Idempotent (a mesh
    // whose u already exceeds 1.01 is left alone). Mesh assets are re-saved.
    static string Meshes(Surf[] surfs, HashSet<Material> touched)
    {
        var byMat = new Dictionary<Material, Surf>();
        foreach (var sf in surfs)
        {
            var m = touched.FirstOrDefault(x => x.name == sf.mat);
            if (m && !(byMat.TryGetValue(m, out var prev) && prev.mode == Mode.Base)) byMat[m] = sf;   // Base + Detail on one material: Base owns the UVs
        }
        int tang = 0, metric = 0;
        var done = new HashSet<Mesh>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var mf = r.GetComponent<MeshFilter>(); var mesh = mf ? mf.sharedMesh : null;
            if (!mesh || done.Contains(mesh)) continue;
            Surf sf = null;
            foreach (var mm in r.sharedMaterials) if (mm && byMat.TryGetValue(mm, out var x)) { sf = x; break; }
            if (sf == null) continue;
            string path = AssetDatabase.GetAssetPath(mesh);
            if (path.StartsWith("Library/") || path.StartsWith("Resources/unity_builtin")) { done.Add(mesh); continue; }  // built-in cube: has tangents
            bool uvChanged = sf.mode == Mode.Base && sf.vTile > 0 && MetricUV(mesh, sf.vTile);
            if (uvChanged) metric++;
            if (uvChanged || mesh.tangents == null || mesh.tangents.Length != mesh.vertexCount) { mesh.RecalculateTangents(); tang++; }
            if (!string.IsNullOrEmpty(path)) EditorUtility.SetDirty(mesh);
            done.Add(mesh);
        }
        return $"meshes: {metric} ribbons got metre UVs, {tang} got tangents";
    }

    static bool MetricUV(Mesh mesh, float vTile)
    {
        var uv = new List<Vector2>(); mesh.GetUVs(0, uv);
        var v = mesh.vertices;
        if (uv.Count != v.Length || v.Length % 2 != 0 || uv.Any(p => p.x > 1.01f)) return false;
        for (int i = 0; i < v.Length; i += 2)
        {
            float w = Vector3.Distance(v[i], v[i + 1]);
            uv[i] = new Vector2(uv[i].x * w, uv[i].y * vTile);
            uv[i + 1] = new Vector2(uv[i + 1].x * w, uv[i + 1].y * vTile);
        }
        mesh.SetUVs(0, uv);
        return true;
    }

    // =====================================================================================================
    // 3. Sky: Skybox/Panoramic from the HDRI, rotated so the HDRI sun sits behind the scene's directional light; ambient +
    //    default reflections from the skybox; sun pitch matched to the HDRI sun elevation; sun colour nudged to the HDRI.
    //    sunU / sunElev were measured from the files (luminance-weighted centroid of the top 0.01 % pixels), plan §3.
    // =====================================================================================================
    public sealed class Sky { public string hdri; public float sunU, sunElev, exposure; public Color sunColour; public float sunBlend = 0.35f; public bool matchElevation = true; public float sunPitch = -1f; }
    public static readonly Dictionary<string, Sky> Skies = new Dictionary<string, Sky>
    {
        // B02 (A009/A010/A012): F1 HDRIs (HDStaging/MANIFEST.json). waterkloof_farm = open veld to distant hills (no European
        // tree line) for Savanna + Mbare; aristea_wreck = open Atlantic band (no near-field cliffs) for Cape Town, sun pitch kept
        // at 38 (HDRI sun 47.4 behind thin cloud); safari_sunset = hazy bushveld low sun for Victoria Falls, game pitch 15 + warm key.
        ["savanna"]  = new Sky { hdri = "waterkloof_farm_2k.hdr", sunU = 0.5999f, sunElev = 37.8f, exposure = 1.2f, sunColour = new Color(1f, 0.97f, 0.92f) },
        ["mbare"]    = new Sky { hdri = "waterkloof_farm_2k.hdr", sunU = 0.5999f, sunElev = 37.8f, exposure = 1.2f, sunColour = new Color(1f, 0.97f, 0.92f), sunBlend = 0.2f },
        // B04a (A010, F9): clear deep-blue dry-season sky, sun 18.5 deg; no near-field trees (R1 "Never" item with safari_sunset). The lower half is mirrored sky: the scene covers the horizon.
        ["vicfalls"] = new Sky { hdri = "syferfontein_18d_clear_puresky_2k.hdr", sunU = 0.5994f, sunElev = 18.5f, exposure = 1.0f, sunColour = new Color(1f, 0.94f, 0.84f), sunBlend = 0.5f, matchElevation = false, sunPitch = 20f },
        ["capetown"] = new Sky { hdri = "aristea_wreck_2k.hdr",   sunU = 0.6243f, sunElev = 47.4f, exposure = 0.95f, sunColour = new Color(1f, 0.98f, 0.96f), matchElevation = false, sunPitch = 38f },   // B03: 1.3 blew the sunward half white (R1)
        // optional golden-hour variant (sun 4° above the horizon: only with a low key light, e.g. an evening event)
        ["savanna_golden"] = new Sky { hdri = "plains_sunset_2k.hdr", sunU = 0.6024f, sunElev = 4.0f, exposure = 0.35f, sunColour = new Color(1f, 0.53f, 0.18f), sunBlend = 0.5f },
    };
    // If the sky's sun disc shows up mirrored from the light in the first capture (it should not), set this to -1.
    public static float RotationSign = 1f;

    public static string ImportHdri(string file)
    {
        string src = $"{Staging}/hdri/{file}", dst = $"{SkyDir}/{file}";
        if (!File.Exists(src)) return $"SKIP {file}: {src} missing";
        Directory.CreateDirectory(SkyDir);
        if (!File.Exists(dst)) File.Copy(src, dst);
        AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport);
        var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
        ti.textureShape = TextureImporterShape.Texture2D;   // equirect 2D for Skybox/Panoramic (Latitude Longitude)
        ti.mipmapEnabled = false;                            // mips cause the vertical seam at u = 0/1 in Panoramic
        ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Bilinear;
        ti.maxTextureSize = 4096;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;  // BC6H
        ti.SaveAndReimport();
        return "OK " + dst;
    }

    public static float SkyRotation(Light sun, float sunU)
    {
        Vector3 toSun = -sun.transform.forward;
        float psi = Mathf.Atan2(toSun.z, toSun.x) * Mathf.Rad2Deg;          // Panoramic samples longitude = atan2(z, x)
        float phi = (0.5f - sunU) * 360f;                                    // tex u = 0.5 - longitude / 2π
        return Mathf.Repeat(RotationSign * (psi - phi), 360f);               // vertex rotation adds _Rotation to atan2(z, x)
    }

    // FIX-R6: the ambient probe baked from the HDRI skybox kept the HDRI sun, so its L1 band dominated: measured (up / side /
    // down) Mbare 5.0 / 0.16 / 0.0, Savanna 3.7 / 0.1-4.1 / 0.1, VF 0.16 / 0.15-0.54 / 0.08, CT 1.1 / 0.26 / 0.2. Vertical
    // faces that the sun misses got ~3 % of the sky (near-black Mbare house shade faces) and VF/CT upward tar got almost
    // nothing. The ambient is now a trilight per track (linear): sky = the old up value (unchanged look for lit ground),
    // equator ~0.55 x sky (a clear-sky horizon), ground = warm bounce. Reflections still come from the HDRI skybox.
    public static readonly Dictionary<string, (Color sky, Color eq, Color gnd)> AmbientTri = new Dictionary<string, (Color, Color, Color)>
    {
        ["savanna"]  = (new Color(3.55f, 3.65f, 3.75f), new Color(2.05f, 1.95f, 1.80f), new Color(0.85f, 0.66f, 0.46f)),
        ["mbare"]    = (new Color(4.60f, 4.70f, 4.75f), new Color(2.55f, 2.42f, 2.25f), new Color(0.95f, 0.70f, 0.52f)),
        ["vicfalls"] = (new Color(0.80f, 0.92f, 1.10f), new Color(0.55f, 0.58f, 0.62f), new Color(0.26f, 0.23f, 0.18f)),
        ["capetown"] = (new Color(1.02f, 1.08f, 1.18f), new Color(0.62f, 0.63f, 0.66f), new Color(0.28f, 0.25f, 0.21f)),
    };
    public static string Ambient(string track)
    {
        var (sky, eq, gnd) = AmbientTri[track.Replace("_golden", "")];
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.ambientSkyColor = sky.gamma; RenderSettings.ambientEquatorColor = eq.gamma; RenderSettings.ambientGroundColor = gnd.gamma;   // the setters take gamma colours
        DynamicGI.UpdateEnvironment();
        return $"ambient {track}: trilight sky {sky} eq {eq} gnd {gnd}";
    }

    public static string SkyPass(string track)
    {
        var k = Skies[track]; string gen = Tracks[track.Replace("_golden", "")].gen;
        if (!AssetDatabase.LoadAssetAtPath<Texture2D>($"{SkyDir}/{k.hdri}")) ImportHdri(k.hdri);   // B02: F1 HDRIs import on first use
        var hdr = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SkyDir}/{k.hdri}") ?? throw new System.Exception("run ImportAll: " + k.hdri);
        var sun = RenderSettings.sun ?? Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
        if (!sun) throw new System.Exception("no directional light in the open scene");
        if (k.matchElevation)
        {
            var e = sun.transform.eulerAngles;
            sun.transform.rotation = Quaternion.Euler(k.sunElev, e.y, 0f);
        }
        else if (k.sunPitch > 0f)
        {
            var e = sun.transform.eulerAngles;
            sun.transform.rotation = Quaternion.Euler(k.sunPitch, e.y, 0f);
        }
        sun.color = Color.Lerp(sun.color, k.sunColour, k.sunBlend);

        var sky = new Material(Shader.Find("Skybox/Panoramic")) { name = track + "HDSky" };
        sky.SetTexture("_MainTex", hdr);
        sky.SetFloat("_Mapping", 1f);       // Latitude Longitude Layout
        sky.SetFloat("_ImageType", 0f);     // 360°
        sky.SetFloat("_MirrorOnBack", 0f);
        sky.SetFloat("_Layout", 0f);
        sky.SetFloat("_Exposure", k.exposure);
        sky.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));   // neutral (Panoramic tint is ×2)
        float rot = SkyRotation(sun, k.sunU);
        sky.SetFloat("_Rotation", rot);
        string path = $"{gen}/Materials/{sky.name}.mat";
        AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(sky, path);

        RenderSettings.skybox = sky;
        RenderSettings.sun = sun;
        Ambient(track);   // FIX-R6: conditioned trilight ambient (the skybox-baked SH was sun-dominated, see Ambient())
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        RenderSettings.defaultReflectionResolution = 256;
        RenderSettings.reflectionIntensity = 1f;
        DynamicGI.UpdateEnvironment();
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, "sky {0}: {1} exposure {2} rotation {3:0.0}, sun pitch {4:0.0} yaw {5:0.0}", track, k.hdri, k.exposure, rot, sun.transform.eulerAngles.x, sun.transform.eulerAngles.y);
    }

    // =====================================================================================================
    // 4. Reflection probes along the TrackPath (baked: zero runtime cost; the car paint, glass and wet road reflect them).
    //    Environment renderers get ReflectionProbeStatic (cars excluded); then Lightmapping.Bake() with GI off bakes the
    //    probes + the ambient probe + the default reflection cubemap into the scene's LightingData.
    // =====================================================================================================
    public static string Probes(float spacing = 110f, int resolution = 128, float height = 1.6f)
    {
        var tp = Object.FindAnyObjectByType<TrackPath>() ?? throw new System.Exception("no TrackPath in the open scene");
        tp.Init();
        var old = GameObject.Find("HD Reflection Probes"); if (old) Object.DestroyImmediate(old);
        var root = new GameObject("HD Reflection Probes").transform;
        int n = Mathf.Max(4, Mathf.CeilToInt(tp.Length / spacing));
        float side = spacing * 1.4f, w = (tp.wallOffset + 25f) * 2f;
        for (int i = 0; i < n; i++)
        {
            float d = tp.Length * i / n;
            var go = new GameObject($"Probe {i:00}"); go.transform.SetParent(root);
            go.transform.position = tp.PointAt(d) + Vector3.up * height;
            var p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Baked;
            p.resolution = resolution; p.hdr = true;
            p.boxProjection = false;                  // axis-aligned boxes on a curving road: box projection would warp
            p.size = new Vector3(Mathf.Max(side, w), 60f, Mathf.Max(side, w));
            p.blendDistance = 12f; p.importance = 1;
            p.nearClipPlane = 0.3f; p.farClipPlane = 1500f;
            p.clearFlags = ReflectionProbeClearFlags.Skybox;
            p.shadowDistance = 150f;
        }
        int marked = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (r.GetComponentInParent<CarController>(true) || r.GetComponentInParent<CarPaint>(true)) continue;
            var go = r.gameObject;
            var f = GameObjectUtility.GetStaticEditorFlags(go);
            if ((f & StaticEditorFlags.ReflectionProbeStatic) == 0) { GameObjectUtility.SetStaticEditorFlags(go, f | StaticEditorFlags.ReflectionProbeStatic); marked++; }
        }
        return $"probes: {n} every {tp.Length / n:F0} m ({tp.Length:F0} m track), {marked} renderers marked ReflectionProbeStatic";
    }

    public static string Bake()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(scene.path)) throw new System.Exception("save the scene before baking");
        EditorSceneManager.SaveScene(scene);
        string lsPath = Path.ChangeExtension(scene.path, null) + "_HDLighting.lighting";
        var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(lsPath);
        if (!ls)
        {
            ls = new LightingSettings { name = Path.GetFileName(lsPath) };
            AssetDatabase.CreateAsset(ls, lsPath);
        }
        ls.bakedGI = false; ls.realtimeGI = false; ls.autoGenerate = false;   // environment + probes only (seconds, no lightmaps)
        Lightmapping.lightingSettings = ls;
        var t0 = System.Diagnostics.Stopwatch.StartNew();
        bool ok = Lightmapping.Bake();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        return $"bake {(ok ? "OK" : "FAILED")} in {t0.Elapsed.TotalSeconds:F1} s -> {Lightmapping.lightingDataAsset?.name}";
    }

    // =====================================================================================================
    // 5. Everything for the open track scene, in order.
    // =====================================================================================================
    public static string Track(string track)
    {
        var log = new StringBuilder();
        log.AppendLine(Materials(track));
        log.AppendLine(SkyPass(track));
        log.AppendLine(Probes());
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        log.AppendLine(Bake());
        return log.ToString();
    }

    // Opens each track scene and runs Track() on it (for a retrofit without rebuilding the scenes).
    public static string AllTracks()
    {
        var scenes = new Dictionary<string, string>
        {
            ["savanna"] = "Assets/SunscarRun/Scenes/SavannaCircuit.unity", ["mbare"] = "Assets/SunscarRun/Scenes/MbareStreet.unity",
            ["vicfalls"] = "Assets/SunscarRun/Scenes/VictoriaFalls.unity", ["capetown"] = "Assets/SunscarRun/Scenes/CapeTown.unity",
        };
        var log = new StringBuilder();
        foreach (var kv in scenes)
        {
            EditorSceneManager.OpenScene(kv.Value, OpenSceneMode.Single);
            log.AppendLine("== " + kv.Key); log.AppendLine(Track(kv.Key));
        }
        return log.ToString();
    }

    // =====================================================================================================
    // 6. Project settings (plan §1–2). Idempotent. MSAA is 4× here; the camera AA choice is in the plan §2.2.
    // =====================================================================================================
    public static string ProjectSettings()
    {
        PlayerSettings.defaultScreenWidth = 1920; PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.defaultIsNativeResolution = true;          // fullscreen = display native (2560×1664 on this Mac)
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.macRetinaSupport = true;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
        var log = new StringBuilder("player: 1920x1080 default, native fullscreen, resizable, retina on\n");
        foreach (var a in new[] { "Assets/Settings/PC_RPAsset.asset" })
        {
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(a);
            if (!rp) { log.AppendLine("missing " + a); continue; }
            rp.msaaSampleCount = 2;   // D9: 4x measured Cape Town p95 20-22 ms (mean 7.6) in the Editor; 2x = 13.8 ms. Shadows 4096→2048 made no difference
            rp.renderScale = 1f;
            rp.supportsHDR = true;
            rp.mainLightShadowmapResolution = 4096;
            rp.shadowCascadeCount = 4;
            rp.shadowDistance = 220f;
            rp.cascade4Split = new Vector3(0.05f, 0.15f, 0.40f);   // 11 m / 33 m / 88 m / 220 m
            rp.cascadeBorder = 0.1f;
            // soft shadows: already supported, quality High (m_SoftShadowQuality: 3); the setters are read-only / internal
            EditorUtility.SetDirty(rp);
            log.AppendLine($"{a}: MSAA 2x, render scale 1, HDR, shadows 4096 x 4 cascades (0.05/0.15/0.40) @ 220 m");
        }
        AssetDatabase.SaveAssets();
        return log.ToString();
    }
}

// ==================================================================================================================
// N2 (Night 2, Scenery V2): staged SceneryV2 runtime helpers (AgentScripts/Staging/SceneryV2/Runtime), pasted without usings.
// Sv2Ground gained settings.reliefMul (fades relief/rim/extra to 0 near pinned props, holes and kept-flat floors).
// ==================================================================================================================
// SceneryV2 — track distance field (docs/SCENERY_ART_DIRECTION.md §6.1).
// Answers "how far is this point beyond the barrier, on which side, near which centreline sample, at what track
// height?" fast enough for ~10^5 scatter queries. Exact near the track (polyline segment projection), raster beyond.
// Usings are a subset of BuildScene.cs so the file can be pasted at its end.

public sealed class Sv2TrackField
{
    public struct Hit
    {
        public int index;          // nearest centreline segment start
        public int side;           // +1 = right of travel, -1 = left
        public float centreDist;   // horizontal metres to the centreline
        public float beyond;       // metres beyond the outer face of the barrier on that side (< 0: inside the track)
        public float arc;          // metres along the loop at the projection
        public float trackY;       // centreline height at the projection
        public Vector3 right;      // unit right vector at the projection
        public bool far;           // farther than the raster reach; only beyond/centreDist are meaningful (lower bounds)
    }

    readonly Vector3[] c;
    readonly Vector3[] rightV;
    readonly float[] arc;
    readonly float[] outerL, outerR;   // centre → outer barrier face, per sample, per side
    public readonly float Length;
    public int Count => c.Length;
    public Vector3 Point(int i) => c[((i % c.Length) + c.Length) % c.Length];
    public Vector3 Right(int i) => rightV[((i % c.Length) + c.Length) % c.Length];
    public float Arc(int i) => arc[((i % c.Length) + c.Length) % c.Length];
    public float Outer(int i, int side) { i = ((i % c.Length) + c.Length) % c.Length; return side > 0 ? outerR[i] : outerL[i]; }

    // raster of nearest-segment indices (cell = res metres) covering bounds + reach
    readonly float res, reach;
    readonly Vector2 org;
    readonly int w, h;
    readonly int[] near;

    /// <param name="centre">closed loop centreline (BuildScene `center` or TrackPath.points)</param>
    /// <param name="outerFace">(sample, side) → metres from centre to the OUTER face of the barrier (wallFace + thick in BuildScene)</param>
    /// <param name="reach">exact answers up to this many metres from the centreline; beyond that Hit.far = true</param>
    public Sv2TrackField(IList<Vector3> centre, System.Func<int, int, float> outerFace, float reach = 220f, float res = 4f)
    {
        int n = centre.Count;
        c = new Vector3[n]; rightV = new Vector3[n]; arc = new float[n]; outerL = new float[n]; outerR = new float[n];
        for (int i = 0; i < n; i++) c[i] = centre[i];
        float acc = 0f;
        for (int i = 0; i < n; i++)
        {
            arc[i] = acc;
            acc += Flat(c[(i + 1) % n] - c[i]).magnitude;
            Vector3 t = Flat(c[(i + 1) % n] - c[(i - 1 + n) % n]).normalized;
            rightV[i] = Vector3.Cross(Vector3.up, t).normalized;
            outerL[i] = outerFace(i, -1); outerR[i] = outerFace(i, +1);
        }
        Length = acc;
        this.reach = reach; this.res = res;

        Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
        foreach (var p in c) { mn = Vector2.Min(mn, new Vector2(p.x, p.z)); mx = Vector2.Max(mx, new Vector2(p.x, p.z)); }
        org = mn - Vector2.one * reach;
        w = Mathf.CeilToInt((mx.x - mn.x + 2 * reach) / res) + 1;
        h = Mathf.CeilToInt((mx.y - mn.y + 2 * reach) / res) + 1;
        near = new int[w * h];
        var best = new float[w * h];
        for (int k = 0; k < near.Length; k++) { near[k] = -1; best[k] = float.MaxValue; }
        // stamp each segment into the cells within reach (exact segment distance)
        int rc = Mathf.CeilToInt(reach / res);
        for (int i = 0; i < n; i++)
        {
            Vector3 a = c[i], b = c[(i + 1) % n];
            int x0 = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - org.x) / res) - rc, x1 = Mathf.CeilToInt((Mathf.Max(a.x, b.x) - org.x) / res) + rc;
            int z0 = Mathf.FloorToInt((Mathf.Min(a.z, b.z) - org.y) / res) - rc, z1 = Mathf.CeilToInt((Mathf.Max(a.z, b.z) - org.y) / res) + rc;
            x0 = Mathf.Max(0, x0); z0 = Mathf.Max(0, z0); x1 = Mathf.Min(w - 1, x1); z1 = Mathf.Min(h - 1, z1);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector3(org.x + x * res, 0, org.y + z * res);
                    float d = SegDist2(p, a, b, out _);
                    if (d > reach * reach) continue;
                    int k = z * w + x;
                    if (d < best[k]) { best[k] = d; near[k] = i; }
                }
        }
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    static float SegDist2(Vector3 p, Vector3 a, Vector3 b, out float t)
    {
        float abx = b.x - a.x, abz = b.z - a.z, apx = p.x - a.x, apz = p.z - a.z;
        float l2 = abx * abx + abz * abz;
        t = l2 > 1e-6f ? Mathf.Clamp01((apx * abx + apz * abz) / l2) : 0f;
        float dx = apx - abx * t, dz = apz - abz * t;
        return dx * dx + dz * dz;
    }

    public Hit Query(Vector3 p)
    {
        int x = Mathf.RoundToInt((p.x - org.x) / res), z = Mathf.RoundToInt((p.z - org.y) / res);
        int seed = (x >= 0 && z >= 0 && x < w && z < h) ? near[z * w + x] : -1;
        if (seed < 0)
        {
            // outside the raster: a lower bound is all the scatter rules need
            float lb = reach;
            return new Hit { index = -1, side = 1, centreDist = lb, beyond = lb - 30f, arc = 0, trackY = 0, right = Vector3.right, far = true };
        }
        int n = c.Length, bi = seed; float bd = float.MaxValue, bt = 0;
        for (int k = -4; k <= 4; k++)   // refine around the raster seed (segments near a cell boundary)
        {
            int i = ((seed + k) % n + n) % n;
            float d = SegDist2(p, c[i], c[(i + 1) % n], out float t);
            if (d < bd) { bd = d; bi = i; bt = t; }
        }
        int j = (bi + 1) % n;
        Vector3 proj = Vector3.Lerp(c[bi], c[j], bt);
        Vector3 r = Vector3.Slerp(rightV[bi], rightV[j], bt).normalized;
        Vector3 d3 = Flat(p - proj);
        int side = Vector3.Dot(d3, r) >= 0 ? 1 : -1;
        float cd = Mathf.Sqrt(bd);
        float outer = Mathf.Lerp(side > 0 ? outerR[bi] : outerL[bi], side > 0 ? outerR[j] : outerL[j], bt);
        float segLen = Flat(c[j] - c[bi]).magnitude;
        return new Hit
        {
            index = bi, side = side, centreDist = cd, beyond = cd - outer,
            arc = arc[bi] + segLen * bt, trackY = proj.y, right = r, far = false
        };
    }

    /// Spot `beyond` metres outside the barrier at arc s on one side; rot looks at the track.
    public Vector3 SpotAt(float s, int side, float beyond, out Quaternion faceTrack)
    {
        int i = IndexAtArc(s);
        Vector3 rr = rightV[i] * side;
        faceTrack = Quaternion.LookRotation(-rr, Vector3.up);
        return c[i] + rr * (Outer(i, side) + beyond);
    }

    public int IndexAtArc(float s)
    {
        s %= Length; if (s < 0) s += Length;
        int lo = 0, hi = arc.Length - 1;
        while (lo < hi) { int mid = (lo + hi + 1) / 2; if (arc[mid] <= s) lo = mid; else hi = mid - 1; }
        return lo;
    }

    public Vector3 TangentAtIndex(int i)
    {
        int n = c.Length; i = ((i % n) + n) % n;
        return Flat(c[(i + 1) % n] - c[(i - 1 + n) % n]).normalized;
    }

    /// Signed heading change (deg) over the next `ahead` metres from sample i (+ = right turn).
    public float TurnAhead(int i, float ahead)
    {
        Vector3 t0 = TangentAtIndex(i);
        int j = IndexAtArc(Arc(i) + ahead);
        Vector3 t1 = TangentAtIndex(j);
        return Vector3.SignedAngle(t0, t1, Vector3.up);
    }

    /// Build from a scene's TrackPath when BuildScene's per-sample wall arrays are not at hand: the outer face is found
    /// by raycasting the barrier colliders sideways from the centreline (falls back to wallOffset + 1 m).
    public static Sv2TrackField FromTrackPath(TrackPath tp, LayerMask wallMask, float maxProbe = 60f, float reach = 220f)
    {
        var pts = tp.points;
        int n = pts.Length;
        var o = new float[n, 2];
        for (int i = 0; i < n; i++)
        {
            Vector3 t = Flat(pts[(i + 1) % n] - pts[(i - 1 + n) % n]).normalized;
            Vector3 r = Vector3.Cross(Vector3.up, t).normalized;
            for (int s = 0; s < 2; s++)
            {
                Vector3 dir = r * (s == 0 ? -1 : 1);
                Vector3 from = pts[i] + Vector3.up * 0.6f + dir * Mathf.Max(0.5f, tp.halfWidth - 1f);
                float face = tp.wallOffset + 1f;
                // first hit = inner face; the outer face = the exit point of a reverse ray from beyond
                if (Physics.Raycast(from, dir, out var hit, maxProbe, wallMask, QueryTriggerInteraction.Ignore))
                {
                    Vector3 back = hit.point + dir * 6f;
                    face = Vector3.Distance(Flat(pts[i]), Flat(hit.point)) + 0.6f;
                    if (hit.collider.Raycast(new Ray(back, -dir), out var exit, 6f)) face = Vector3.Distance(Flat(pts[i]), Flat(exit.point));
                }
                o[i, s] = face;
            }
        }
        return new Sv2TrackField(pts, (i, side) => o[i, side < 0 ? 0 : 1], reach);
    }
}

// ---------------------------------------------------------------------------------------------------------------
// Exclusion zones and an occupancy hash shared by every scatter layer (so shrubs never sit inside trees, etc.)
// ---------------------------------------------------------------------------------------------------------------
public interface ISv2Exclusion { bool Blocks(Vector3 p, float radius); }

public sealed class Sv2CircleZone : ISv2Exclusion
{
    public Vector3 centre; public float radius;
    public Sv2CircleZone(Vector3 c, float r) { centre = c; radius = r; }
    public bool Blocks(Vector3 p, float r) { float dx = p.x - centre.x, dz = p.z - centre.z; return dx * dx + dz * dz < (radius + r) * (radius + r); }
}

public sealed class Sv2BoxZone : ISv2Exclusion   // oriented box on the ground plane
{
    public Vector3 centre; public float yawDeg; public Vector2 half;
    public Sv2BoxZone(Vector3 c, float yaw, Vector2 size) { centre = c; yawDeg = yaw; half = size * 0.5f; }
    public bool Blocks(Vector3 p, float r)
    {
        Vector3 l = Quaternion.Euler(0, -yawDeg, 0) * (p - centre);
        return Mathf.Abs(l.x) < half.x + r && Mathf.Abs(l.z) < half.y + r;
    }
}

public sealed class Sv2FuncZone : ISv2Exclusion   // e.g. BuildScene.VfInGorge(p, m) or CtInSea(p, m)
{
    readonly System.Func<Vector3, float, bool> f;
    public Sv2FuncZone(System.Func<Vector3, float, bool> f) { this.f = f; }
    public bool Blocks(Vector3 p, float r) => f(p, r);
}

public sealed class Sv2Occupancy
{
    readonly float cell;
    readonly Dictionary<long, List<Vector4>> map = new Dictionary<long, List<Vector4>>();   // x, z, radius, layerTag
    public Sv2Occupancy(float cell = 8f) { this.cell = cell; }
    long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

    public void Add(Vector3 p, float r, int tag = 0)
    {
        int x = Mathf.FloorToInt(p.x / cell), z = Mathf.FloorToInt(p.z / cell);
        if (!map.TryGetValue(Key(x, z), out var l)) map[Key(x, z)] = l = new List<Vector4>();
        l.Add(new Vector4(p.x, p.z, r, tag));
    }

    /// true if a circle (p, r) overlaps any stored circle (scaled by `soft`: 0.6 lets a shrub tuck under a canopy edge)
    public bool Overlaps(Vector3 p, float r, float soft = 1f, float maxOther = 30f)
    {
        int rc = Mathf.CeilToInt((r + maxOther) / cell);
        int cx = Mathf.FloorToInt(p.x / cell), cz = Mathf.FloorToInt(p.z / cell);
        for (int dz = -rc; dz <= rc; dz++)
            for (int dx = -rc; dx <= rc; dx++)
            {
                if (!map.TryGetValue(Key(cx + dx, cz + dz), out var l)) continue;
                foreach (var o in l)
                {
                    float ex = p.x - o.x, ez = p.z - o.y, rr = (r + o.z) * soft;
                    if (ex * ex + ez * ez < rr * rr) return true;
                }
            }
        return false;
    }

    public IEnumerable<Vector4> Near(Vector3 p, float radius)
    {
        int rc = Mathf.CeilToInt(radius / cell);
        int cx = Mathf.FloorToInt(p.x / cell), cz = Mathf.FloorToInt(p.z / cell);
        for (int dz = -rc; dz <= rc; dz++)
            for (int dx = -rc; dx <= rc; dx++)
                if (map.TryGetValue(Key(cx + dx, cz + dz), out var l))
                    foreach (var o in l) if ((o.x - p.x) * (o.x - p.x) + (o.y - p.z) * (o.y - p.z) < radius * radius) yield return o;
    }
}
// SceneryV2 — undulating ground that is flat at the track and rolls away from it (docs/SCENERY_ART_DIRECTION.md §6.2).
// Replaces the single 4-vertex PlaneMesh(1600/1800) of every track. Produces:
//   * chunked tiles (default 8×8 tiles of 96×96 quads) so frustum culling works and no mesh passes 65k vertices,
//   * vertex colours R = wear (verge dirt), G = vegetation, B = macro tint noise, A = slope (for a custom blend shader),
//   * a baked top-down macro colour texture from the same masks, so plain URP Lit + Detail Albedo (HD plan §4.1) works
//     without a custom shader,
//   * an optional MeshCollider per tile where cars can actually reach the ground (Savanna; elsewhere the old flat
//     BoxCollider can stay because the ground is exactly flat inside `flatBeyond`).
// Usings are a subset of BuildScene.cs.

public sealed class Sv2GroundSettings
{
    public Vector2 centre = Vector2.zero;    // world XZ of the square's centre
    public float size = 1600f;               // metres
    public int tiles = 8;                    // tiles per side
    public int quads = 96;                   // quads per tile side (1600 / 8 / 96 = 2.08 m)
    public float lodDist = 200f; public int lodStep = 4;   // R-N1: far tiles (> lodDist m from the centreline) get quads / lodStep
    public int seed = 1;

    // --- height ---
    public float flatBeyond = 3f;            // metres beyond the barrier face kept at track height (verge / service strip)
    public float blend = 35f;                // metres over which relief fades in (smoothstep)
    public float sink = 0.03f;               // flat zone sits this far under the track ribbons (no z-fight)
    public float amp = 5f;                   // relief amplitude (m) once fully blended in
    public float wavelength = 220f;          // dominant relief wavelength (m)
    public int octaves = 4;
    public float ridged = 0f;                // 0 = rolling, 1 = ridged (kopje country)
    public float swaleDepth = 0.35f;         // drainage swale just outside the barrier (gives walls a grounded shadow line)
    public float swaleAt = 6f, swaleWidth = 5f;
    public float rimStart = 520f;            // distance from the square centre where the ground starts to rise ...
    public float rimHeight = 45f;            // ... to this many metres at the square edge: hides the plane's edge
    public System.Func<Vector3, float> extraHeight;   // add features: kopje mounds, gorge lips (metres, world xz)
    public System.Func<Vector3, bool> hole;           // true = no ground here (gorges, sea); triangles are dropped
    public System.Func<Vector3, float> baseHeight;    // far-field datum (default 0): e.g. Victoria Falls' raised East Lip
    public System.Func<Vector3, float> reliefMul;     // N2: 0..1 multiplier on relief/rim/extra (pinned props, hole edges, kept-flat floors)
    public System.Func<Vector3, float> rimMul;        // B04a: 0..1 multiplier on the edge rim only (Victoria Falls: no ridge behind the river)

    // --- colour masks ---
    public float wearWidth = 10f;            // dirt/wear band width beyond the barrier
    public float vegScale = 90f;             // vegetation patch size (m)
    public float vegCover = 0.45f;           // 0..1 share of ground with vegetation
    public float vegNearTrackFade = 14f;     // no vegetation colour within this many metres beyond the barrier

    // --- output ---
    public bool colliders = false;           // MeshCollider per tile (Savanna: the ground is drivable)
    public bool castShadows = false;         // ground receives, never casts (cheap)
    public bool vertexColors = false;        // R-N1: off (unused by URP Lit; −25 % per tile). Masks in vertex colours (R wear, G veg, B tint, A slope) for a custom blend shader; URP Lit ignores them — false saves 25 % per tile
}

public sealed class Sv2GroundPalette
{
    public Color soil = new Color(0.61f, 0.31f, 0.18f);       // Mbare #9C4F2E red verge soil
    public Color soilAlt = new Color(0.63f, 0.55f, 0.45f);    // #A08D74 grey-brown sand
    public Color vegetation = new Color(0.55f, 0.50f, 0.30f); // dry grass
    public Color wear = new Color(0.45f, 0.28f, 0.18f);       // compacted verge dirt
    public Color rock = new Color(0.54f, 0.51f, 0.47f);       // granite on steep slopes
    public float macroTint = 0.08f;                           // ± value variation of the macro noise
}

public sealed class Sv2Ground
{
    public readonly Sv2GroundSettings s;
    readonly Sv2TrackField field;
    readonly Vector2 off1, off2, off3;

    public Sv2Ground(Sv2GroundSettings settings, Sv2TrackField field)
    {
        s = settings; this.field = field;
        var r = new System.Random(s.seed);
        off1 = new Vector2((float)r.NextDouble() * 1000f, (float)r.NextDouble() * 1000f);
        off2 = new Vector2((float)r.NextDouble() * 1000f, (float)r.NextDouble() * 1000f);
        off3 = new Vector2((float)r.NextDouble() * 1000f, (float)r.NextDouble() * 1000f);
    }

    // ------------------------------------------------------------------ sampling (also used by the scatter)
    float Fbm(float x, float z, Vector2 o, float wl, int oct, float ridge)
    {
        float sum = 0, a = 1, norm = 0, f = 1f / wl;
        for (int k = 0; k < oct; k++)
        {
            float n = Mathf.PerlinNoise(x * f + o.x, z * f + o.y);
            if (ridge > 0) n = Mathf.Lerp(n, 1f - Mathf.Abs(n * 2f - 1f), ridge);
            sum += n * a; norm += a; a *= 0.5f; f *= 2.03f;
        }
        return sum / norm;   // 0..1
    }

    static float Smooth(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t); }

    public float Height(Vector3 p, out Sv2TrackField.Hit hit)
    {
        hit = field.Query(p);
        float beyond = hit.beyond;
        float wRel = Smooth(s.flatBeyond, s.flatBeyond + s.blend, beyond);
        float datum = s.baseHeight != null ? s.baseHeight(p) : 0f;
        float baseY = hit.far ? datum : Mathf.Lerp(hit.trackY, datum, wRel);   // track height at the barrier → datum far out
        float mul = s.reliefMul != null ? s.reliefMul(p) : 1f;
        float relief = (Fbm(p.x, p.z, off1, s.wavelength, s.octaves, s.ridged) - 0.45f) * 2f * s.amp * mul;
        float y = baseY - s.sink + relief * wRel;
        if (s.swaleDepth > 0 && !hit.far)
        {
            float t = (beyond - s.swaleAt) / Mathf.Max(0.1f, s.swaleWidth * 0.5f);
            if (Mathf.Abs(t) < 1f) y -= s.swaleDepth * (1f - t * t) * Smooth(s.flatBeyond, s.swaleAt, beyond);
        }
        float rd = Vector2.Distance(new Vector2(p.x, p.z), s.centre);
        float rimT = Smooth(s.rimStart, s.size * 0.5f, rd);
        y += rimT * mul * (s.rimMul != null ? s.rimMul(p) : 1f) * s.rimHeight * (0.6f + 0.8f * Fbm(p.x, p.z, off3, 160f, 2, 0.3f));
        if (s.extraHeight != null) y += mul * s.extraHeight(p) * Smooth(s.flatBeyond, s.flatBeyond + s.blend * 0.5f, beyond);
        return y;
    }

    public float Height(Vector3 p) => Height(p, out _);

    public Vector3 Normal(Vector3 p, float e = 1.5f)
    {
        float hx0 = Height(p - Vector3.right * e), hx1 = Height(p + Vector3.right * e);
        float hz0 = Height(p - Vector3.forward * e), hz1 = Height(p + Vector3.forward * e);
        return new Vector3(hx0 - hx1, 2f * e, hz0 - hz1).normalized;
    }

    /// R wear, G vegetation, B macro tint 0..1, A slope 0..1 (0 flat, 1 = 45°+)
    public Color Masks(Vector3 p, Sv2TrackField.Hit hit, Vector3 normal)
    {
        float beyond = hit.far ? 999f : hit.beyond;
        float jitter = (Fbm(p.x, p.z, off2, 9f, 2, 0) - 0.5f) * 0.6f * s.wearWidth;
        float wear = 1f - Smooth(0f, s.wearWidth, beyond + jitter);
        float vegN = Fbm(p.x, p.z, off2, s.vegScale, 3, 0);
        float veg = Smooth(1f - s.vegCover - 0.08f, 1f - s.vegCover + 0.08f, vegN) * Smooth(s.vegNearTrackFade * 0.5f, s.vegNearTrackFade * 1.5f, beyond);
        float tint = Fbm(p.x, p.z, off3, 60f, 3, 0);
        float slope = Mathf.Clamp01((1f - normal.y) / (1f - Mathf.Cos(45f * Mathf.Deg2Rad)));
        return new Color(wear, veg * (1f - wear), tint, slope);
    }

    public Color Albedo(Color m, Sv2GroundPalette pal)
    {
        Color c = Color.Lerp(pal.soil, pal.soilAlt, Smooth(0.35f, 0.75f, m.b));
        c = Color.Lerp(c, pal.vegetation, m.g);
        c = Color.Lerp(c, pal.wear, m.r * 0.85f);
        c = Color.Lerp(c, pal.rock, Smooth(0.35f, 0.8f, m.a));
        float v = 1f + (m.b - 0.5f) * 2f * pal.macroTint;
        return new Color(c.r * v, c.g * v, c.b * v, 1f);
    }

    // ------------------------------------------------------------------ mesh build
    public List<Mesh> BuildMeshes(string namePrefix)
    {
        var meshes = new List<Mesh>();
        float tileSize = s.size / s.tiles;
        Vector2 o = s.centre - Vector2.one * s.size * 0.5f;
        for (int tz = 0; tz < s.tiles; tz++)
            for (int tx = 0; tx < s.tiles; tx++)
            {
                // R-N1 LOD: tiles whose square is > lodDist (xz) from every centreline sample get quads / lodStep
                float tdist = float.MaxValue; float x0 = o.x + tx * tileSize, z0 = o.y + tz * tileSize;
                for (int i = 0; i < field.Count; i++) { var cp = field.Point(i); tdist = Mathf.Min(tdist, new Vector2(cp.x - Mathf.Clamp(cp.x, x0, x0 + tileSize), cp.z - Mathf.Clamp(cp.z, z0, z0 + tileSize)).magnitude); }
                int tq = tdist > s.lodDist && s.quads % s.lodStep == 0 ? s.quads / s.lodStep : s.quads, vpr = tq + 1; float q = tileSize / tq;
                var verts = new Vector3[vpr * vpr];
                var cols = new Color[vpr * vpr];
                var uv = new Vector2[vpr * vpr];
                var solid = new bool[vpr * vpr];
                for (int z = 0; z < vpr; z++)
                    for (int x = 0; x < vpr; x++)
                    {
                        var p = new Vector3(o.x + tx * tileSize + x * q, 0, o.y + tz * tileSize + z * q);
                        p.y = Height(p, out var hit);
                        int k = z * vpr + x;
                        verts[k] = p;
                        uv[k] = new Vector2((p.x - o.x) / s.size, (p.z - o.y) / s.size);   // 0..1 across the whole square (macro map)
                        solid[k] = s.hole == null || !s.hole(p);
                        cols[k] = Masks(p, hit, Vector3.up);   // slope patched after normals
                    }
                var tris = new List<int>(tq * tq * 6);
                for (int z = 0; z < tq; z++)
                    for (int x = 0; x < tq; x++)
                    {
                        int a = z * vpr + x, b = a + 1, c = a + vpr, d = c + 1;
                        if (!(solid[a] && solid[b] && solid[c] && solid[d])) continue;
                        // split along the shorter diagonal in height → fewer ridge artefacts
                        if (Mathf.Abs(verts[a].y - verts[d].y) <= Mathf.Abs(verts[b].y - verts[c].y))
                        { tris.Add(a); tris.Add(c); tris.Add(d); tris.Add(a); tris.Add(d); tris.Add(b); }
                        else
                        { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d); }
                    }
                if (tris.Count == 0) continue;
                var m = new Mesh { name = $"{namePrefix}_{tx}_{tz}", indexFormat = verts.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.vertices = verts; m.uv = uv; m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                var nrm = m.normals;
                for (int k = 0; k < cols.Length; k++)
                    cols[k].a = Mathf.Clamp01((1f - nrm[k].y) / (1f - Mathf.Cos(45f * Mathf.Deg2Rad)));
                if (s.vertexColors) m.colors = cols;   // N2: the macro bake carries the masks; colours off saves 25 % of every tile
                m.RecalculateTangents(); m.RecalculateBounds();
                meshes.Add(m);
            }
        return meshes;
    }

    /// Top-down macro colour map (res² px over the whole square, ~0.8 m/px at 2048 for 1600 m). Linear RGB24.
    public Texture2D BakeMacro(Sv2GroundPalette pal, int res = 2048)
    {
        var tex = new Texture2D(res, res, TextureFormat.RGB24, true, false) { name = "Sv2GroundMacro", wrapMode = TextureWrapMode.Clamp };
        var px = new Color[res * res];
        Vector2 o = s.centre - Vector2.one * s.size * 0.5f;
        float step = s.size / res;
        for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                var p = new Vector3(o.x + (x + 0.5f) * step, 0, o.y + (z + 0.5f) * step);
                p.y = Height(p, out var hit);
                // cheap slope: reuse a coarse normal every 4 px would be faster; exact is fine for an offline bake
                Vector3 nrm = (x % 2 == 0 && z % 2 == 0) ? Normal(p, step * 1.5f) : Vector3.up;
                px[z * res + x] = Albedo(Masks(p, hit, nrm), pal);
            }
        // fill odd pixels' slope from neighbours is unnecessary at this scale; mipmaps smooth it
        tex.SetPixels(px); tex.Apply(true);
        return tex;
    }

    /// Creates the tile GameObjects under `parent` with `mat` (URP Lit with the macro map as _BaseMap, HD detail set as
    /// Detail Albedo/Normal). Returns the root. Saving meshes as assets is the caller's job (BuildScene.SaveMesh).
    public GameObject Spawn(Transform parent, Material mat, System.Func<Mesh, Mesh> save, int layer = 0)
    {
        var root = new GameObject("Ground (SceneryV2)");
        root.transform.SetParent(parent, false);
        root.layer = layer;
        foreach (var m in BuildMeshes("Sv2Ground"))
        {
            var mesh = save != null ? save(m) : m;
            var go = new GameObject(m.name);
            go.transform.SetParent(root.transform, false);
            go.layer = layer;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = s.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
            if (s.colliders) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
        return root;
    }
}

// ==================================================================================================================
// N2 (docs/NIGHT2_BACKLOG.md, docs/SCENERY_ART_DIRECTION.md §5.1/§5.3/§5.4/§5.5): rolling terrain, re-seated props, haze,
// ground transitions. Runs inside every track build: SceneryV2.Apply(id) right after the scene's first SaveScene (before
// HDVisuals.Track so the probes see the new ground), SceneryV2.Haze(id) after HDVisuals.Track (fog over the HDRI sky).
//   * Terrain: Sv2Ground tiles, exactly flat (track height − 6 cm) out to flatBeyond past the barrier's outer face, then a
//     swale, fBm relief (large + medium + small octaves) and a rising ridged rim. Relief fades to 0 near pinned big props
//     (stadium, houses, backdrops), near holes (gorge, sea) and near kept-flat floors (quay, rainforest floor).
//     Old ground renderers are hidden; every old collider stays (cars never touch the new terrain: it has no colliders).
//   * Props: individual props move up/down by the terrain offset at their footprint (min of 5 samples, so nothing floats);
//     merged scatter groups get the offset per vertex (copied meshes). Walls, road, gates, cars, gorge, sea: untouched.
//   * Ground transitions: baked macro colour map (soil / alt soil / dry grass / wear / rock, per-track palette) with dark
//     dirt aprons under every grounded prop + an HD detail albedo/normal set; soft contact-shadow strips at the outer foot
//     of every barrier; grass/understorey clumps (fixed alpha-clip grass glbs) skirting props beyond the shoulder.
// ==================================================================================================================
public static class SceneryV2
{
    const string Out = "Assets/Generated/SceneryV2";
    public const float Sink = 0.06f;

    sealed class Cfg
    {
        public Sv2GroundSettings g; public Sv2GroundPalette pal;
        public string detailSet; public float detailStrength = 1f; public float albedoScale = 0.8f, saturation = 0.78f;   // the HDRI sun is bright: macro colours sit a step darker than the hex refs
        public string[] oldGround; public bool conform; public string[] keepFlat = new string[0];
        public string[] skipRoots = new string[0];   // subtrees left exactly as built (and pinned flat around)
        public string[] pinNames = new string[0];    // merged groups that stay rigid (relief fades to 0 around them)
        public Color fog; public float fogDensity;
        public Color groundTint = Color.white;   // R-N1: material multiply on the baked macro map (Mbare read as orange desert sand)
        public string[] grassKeys; public int grassCap = 350;
    }

    static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    // R-N1: SceneryV2 meshes are ~400 MB of text YAML in LFS and every rebuild re-uploads them. Medium compression
    // (quantised, ~mm error at these extents) roughly halves each asset; 16-bit indices where the vertex count allows.
    public static Mesh Pack(Mesh m)
    {
        if (m.vertexCount <= 65000 && m.indexFormat == IndexFormat.UInt32) { var t = Enumerable.Range(0, m.subMeshCount).Select(i => m.GetTriangles(i)).ToArray(); m.indexFormat = IndexFormat.UInt16; m.subMeshCount = t.Length; for (int i = 0; i < t.Length; i++) m.SetTriangles(t[i], i); }   // FIX-N1a: keep every submesh (the format switch left 1)
        MeshUtility.SetMeshCompression(m, ModelImporterMeshCompression.Medium);
        return m;
    }

    static Cfg For(string id)
    {
        switch (id)
        {
            case "savanna": return new Cfg
            {
                g = new Sv2GroundSettings { centre = Vector2.zero, size = 1800f, amp = 6f, wavelength = 260f, ridged = 0.15f, flatBeyond = 3f, blend = 40f,
                                            rimStart = 560f, rimHeight = 55f, vegCover = 0.6f, vegScale = 110f, wearWidth = 9f, seed = 1957 },
                pal = new Sv2GroundPalette { soil = Hex("#A8643A"), soilAlt = Hex("#B08A58"), vegetation = Hex("#A88C4C"), wear = Hex("#8A4A2A"), rock = Hex("#8A8378"), macroTint = 0.18f },
                detailSet = "grass_dry", albedoScale = 0.72f, oldGround = new[] { "Savanna Ground" }, skipRoots = new[] { "Mountain", "Backdrop (B05)" }, pinNames = new string[0],
                fog = Hex("#CAD4D2"), fogDensity = 0.0016f, grassKeys = new[] { "dry_grass", "grass_yellow", "grass_mid" }
            };
            case "mbare": return new Cfg
            {
                g = new Sv2GroundSettings { centre = new Vector2(-25f, 200f), size = 1600f, amp = 2.5f, wavelength = 300f, flatBeyond = 4f, blend = 45f,
                                            rimStart = 520f, rimHeight = 30f, ridged = 0.1f, vegCover = 0.25f, vegScale = 60f, wearWidth = 18f, seed = 1896,
                                            swaleDepth = 0.2f },   // urban verge: shallower drain (dense dressing sits in it)
                pal = new Sv2GroundPalette { soil = Hex("#93573A"), soilAlt = Hex("#A08D74"), vegetation = Hex("#8E8650"), wear = Hex("#6B4A32"), rock = Hex("#8A8378"), macroTint = 0.08f },
                detailSet = "laterite_red", albedoScale = 0.72f, oldGround = new[] { "Red Earth Ground" }, skipRoots = new[] { "Backdrop" },
                pinNames = new[] { "Rufaro Stadium", "Grandstand", "Houses", "Houses Back", "Houses Detail", "Houses Back Detail", "Market Stalls", "Market Parasols", "Netball", "Mural Wall", "Rank Shelters", "Catch Fence", "Billboards", "Banner Gantry", "ZESA Poles", "ZESA Lines", "Umbrellas", "Parked Kombis", "Rank Kombis", "Flags" },
                fog = Hex("#C8D2D2"), fogDensity = 0.0019f, groundTint = new Color(0.78f, 0.78f, 0.88f), grassKeys = new[] { "dry_grass", "grass_mid" }, grassCap = 250
            };
            case "vicfalls": return new Cfg
            {
                g = new Sv2GroundSettings { centre = Vector2.zero, size = 2000f, amp = 3f, wavelength = 240f, flatBeyond = 3f, blend = 40f, rimStart = 640f, rimHeight = 35f,
                                            vegCover = 0.6f, vegScale = 80f, wearWidth = 8f, seed = 1855,
                                            // B04a (spec §3.4): no 35 m ridge behind the falls; beyond the river there is only a low tree line
                                            rimMul = p => 1f - Mathf.SmoothStep(0f, 1f, (p.x - 560f) / 160f) * (1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(p.z - 45f) - 500f) / 200f)) },
                pal = new Sv2GroundPalette { soil = Hex("#A65A35"), soilAlt = Hex("#7C8A3F"), vegetation = Hex("#6B7240"), wear = Hex("#7A4630"), rock = Hex("#3B3A3C"), macroTint = 0.08f },
                detailSet = "grass_dry", oldGround = new[] { "Plateau North", "Plateau West" }, conform = true,
                keepFlat = new[] { "Rainforest Floor", "Rim Floor South" },
                skipRoots = new[] { "Gorges (Batoka basalt)", "Mosi-oa-Tunya (the falls)", "Zambezi Bridge", "Gorge Rim", "Zambezi Islands" },
                pinNames = new[] { "Hotel", "Border Booths", "Steel", "Basalt Boulders", "Marker Stone" },
                fog = Hex("#B7C7D3"), fogDensity = 0.0006f, grassKeys = new[] { "grass_green", "grass_mid" }   // B04a: light blue-grey (spec §3.5); cream fog erased the plume against the clear sky
            };
            case "capetown": return new Cfg
            {
                g = new Sv2GroundSettings { centre = Vector2.zero, size = 2400f, tiles = 10, amp = 8f, wavelength = 200f, ridged = 0.35f, flatBeyond = 3f, blend = 45f,
                                            rimStart = 820f, rimHeight = 80f, vegCover = 0.6f, vegScale = 70f, wearWidth = 8f, seed = 1652 },
                pal = new Sv2GroundPalette { soil = Hex("#8C7A5E"), soilAlt = Hex("#B8A48C"), vegetation = Hex("#6E7A4E"), wear = Hex("#7A6A55"), rock = Hex("#8C8C88"), macroTint = 0.08f },
                detailSet = "grass_dry", detailStrength = 0.8f, oldGround = new[] { "Land", "Land South-West" }, conform = true, keepFlat = new[] { "Quay" },
                skipRoots = new[] { "Backdrop (Table Mountain)", "Backdrop", "Atlantic North", "Atlantic West", "Sea Wall North", "Sea Wall West", "Sea Wall South-West", "Chapman's Cliff" },
                pinNames = new[] { "Terraces", "Kramat",  "Landmarks", "Harbour Cranes", "Clock Tower", "Wheel", "Silo", "Quay Edge", "Boats" }.Concat(Enumerable.Range(0, 200).SelectMany(k => new[] { "R", "L" }.SelectMany(sd => Enumerable.Range(0, 3).Select(r => $"Terraces {sd}{r}{k:D2}")))).ToArray(),
                fog = Hex("#CBDCF6"), fogDensity = 0.00042f, grassKeys = new[] { "grass_mid", "grass_yellow" }
            };
        }
        return null;
    }

    // ------------------------------------------------------------------ raster helper (2 m cells over the ground square)
    sealed class Grid
    {
        public readonly float cell; public readonly Vector2 org; public readonly int n;
        public Grid(Vector2 centre, float size, float cell) { this.cell = cell; org = centre - Vector2.one * size * 0.5f; n = Mathf.CeilToInt(size / cell) + 1; }
        public int Idx(Vector3 p) { int x = Mathf.Clamp(Mathf.RoundToInt((p.x - org.x) / cell), 0, n - 1), z = Mathf.Clamp(Mathf.RoundToInt((p.z - org.y) / cell), 0, n - 1); return z * n + x; }
        public bool Inside(Vector3 p) { float x = (p.x - org.x) / cell, z = (p.z - org.y) / cell; return x >= 0 && z >= 0 && x <= n - 1 && z <= n - 1; }
        public Vector3 Pos(int k) => new Vector3(org.x + (k % n) * cell, 0, org.y + (k / n) * cell);
        /// two-pass chamfer distance (metres) to the nearest seeded cell
        public float[] Distance(bool[] seed)
        {
            var d = new float[n * n]; const float BIG = 1e9f; float c1 = cell, c2 = cell * 1.4142f;
            for (int k = 0; k < d.Length; k++) d[k] = seed[k] ? 0f : BIG;
            for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
            {
                int k = z * n + x; float v = d[k];
                if (x > 0) v = Mathf.Min(v, d[k - 1] + c1);
                if (z > 0) { v = Mathf.Min(v, d[k - n] + c1); if (x > 0) v = Mathf.Min(v, d[k - n - 1] + c2); if (x < n - 1) v = Mathf.Min(v, d[k - n + 1] + c2); }
                d[k] = v;
            }
            for (int z = n - 1; z >= 0; z--) for (int x = n - 1; x >= 0; x--)
            {
                int k = z * n + x; float v = d[k];
                if (x < n - 1) v = Mathf.Min(v, d[k + 1] + c1);
                if (z < n - 1) { v = Mathf.Min(v, d[k + n] + c1); if (x < n - 1) v = Mathf.Min(v, d[k + n + 1] + c2); if (x > 0) v = Mathf.Min(v, d[k + n - 1] + c2); }
                d[k] = v;
            }
            return d;
        }
        public void StampBox(bool[] mask, Bounds b, float pad = 0f)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt((b.min.x - pad - org.x) / cell), 0, n - 1), x1 = Mathf.Clamp(Mathf.CeilToInt((b.max.x + pad - org.x) / cell), 0, n - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((b.min.z - pad - org.y) / cell), 0, n - 1), z1 = Mathf.Clamp(Mathf.CeilToInt((b.max.z + pad - org.y) / cell), 0, n - 1);
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) mask[z * n + x] = true;
        }
        public float Sample(float[] a, Vector3 p)   // bilinear
        {
            float fx = Mathf.Clamp((p.x - org.x) / cell, 0, n - 1.001f), fz = Mathf.Clamp((p.z - org.y) / cell, 0, n - 1.001f);
            int x = (int)fx, z = (int)fz; float tx = fx - x, tz = fz - z;
            float a0 = Mathf.Lerp(a[z * n + x], a[z * n + x + 1], tx), a1 = Mathf.Lerp(a[(z + 1) * n + x], a[(z + 1) * n + x + 1], tx);
            return Mathf.Lerp(a0, a1, tz);
        }
    }

    static float Smooth(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t); }

    // ------------------------------------------------------------------ track field from the scene (walls by raycast)
    static Sv2TrackField Field(TrackPath tp, out bool[,] wallHit)
    {
        var pts = tp.points; int n = pts.Length;
        var o = new float[n, 2]; wallHit = new bool[n, 2];
        float maxProbe = tp.wallOffset + 10f;
        for (int i = 0; i < n; i++)
        {
            Vector3 t = pts[(i + 1) % n] - pts[(i - 1 + n) % n]; t.y = 0; t.Normalize();
            Vector3 r = Vector3.Cross(Vector3.up, t).normalized;
            for (int s = 0; s < 2; s++)
            {
                Vector3 dir = r * (s == 0 ? -1 : 1);
                Vector3 from = pts[i] + Vector3.up * 0.5f + dir * Mathf.Max(0.5f, tp.halfWidth - 1f);
                float face = tp.wallOffset + 1.2f;
                var hits = Physics.RaycastAll(from, dir, maxProbe, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance);
                foreach (var h in hits)
                {
                    if (h.collider.attachedRigidbody || h.collider is WheelCollider) continue;
                    Vector3 back = h.point + dir * 4f;
                    face = HDist(pts[i], h.point) + 0.6f;
                    if (h.collider.Raycast(new Ray(back, -dir), out var exit, 4f)) face = HDist(pts[i], exit.point);
                    wallHit[i, s] = true;
                    break;
                }
                o[i, s] = face;
            }
        }
        return new Sv2TrackField(pts, (i, side) => o[i, side < 0 ? 0 : 1], 260f);
    }
    static float HDist(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }

    // ------------------------------------------------------------------ prop classification
    static readonly string[] CommonSkip = { "Road Surface", "Road Colliders", "Checkpoints", "Road Markings", "Grid Boxes", "Skidmarks", "Track Path", "Racing Line",
                                            "Cameras", "HD Reflection Probes", "SceneryV2", "Race", "Main Camera" };
    static bool Skipped(Transform t, Cfg c)
    {
        for (var x = t; x != null; x = x.parent)
        {
            string nm = x.name;
            if (CommonSkip.Contains(nm) || c.skipRoots.Contains(nm) || c.oldGround.Contains(nm) || c.keepFlat.Contains(nm)) return true;
            if (nm.StartsWith("Wall ") || nm.StartsWith("Barrier ") || nm.StartsWith("Checkpoint")) return true;
        }
        return t.GetComponentInParent<CarController>() != null;
    }

    static bool UnderAny(Transform t, string[] names) { for (var x = t; x != null; x = x.parent) if (names.Contains(x.name)) return true; return false; }

    sealed class Unit { public Transform t; public Bounds b; public float off; public bool tree; }

    // ------------------------------------------------------------------ main entry (open scene)
    public static string Apply(string id)
    {
        var c = For(id); if (c == null) return "SceneryV2: unknown track " + id;
        var log = new StringBuilder(); var sw = System.Diagnostics.Stopwatch.StartNew();
        var scene = EditorSceneManager.GetActiveScene();
        var tp = Object.FindFirstObjectByType<TrackPath>(); if (!tp) return "SceneryV2: no TrackPath";
        Physics.SyncTransforms();
        var field = Field(tp, out var wallHit);
        var old = GameObject.Find("SceneryV2"); if (old) Object.DestroyImmediate(old);
        var root = new GameObject("SceneryV2");
        string dir = $"{Out}/{id}"; Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(dir).Where(x => x.EndsWith(".asset") || x.EndsWith(".mat"))) AssetDatabase.DeleteAsset(f.Replace('\\', '/'));
        var s = c.g; var grid = new Grid(s.centre, s.size, 2f);
        int N = grid.n * grid.n;

        // 1. datum + holes from the old ground colliders (conform), kept-flat floors
        float[] datum = new float[N]; bool[] hole = new bool[N];
        if (c.conform)
        {
            var names = new HashSet<string>(c.oldGround);
            var g4 = new Grid(s.centre, s.size, 4f); var top = new float[g4.n * g4.n];
            for (int k = 0; k < top.Length; k++)
            {
                var p = g4.Pos(k); float v = float.NaN;
                foreach (var h in Physics.RaycastAll(new Vector3(p.x, 500f, p.z), Vector3.down, 1000f, ~0, QueryTriggerInteraction.Ignore))
                    if (names.Contains(h.collider.name)) { v = h.point.y; break; }
                top[k] = v;
            }
            for (int k = 0; k < N; k++) { float v = top[g4.Idx(grid.Pos(k))]; hole[k] = float.IsNaN(v); datum[k] = hole[k] ? 0f : v; }
        }
        // 2. pins: skipped/pinned big things that touch the ground + holes + kept-flat floors → relief fades out around them
        var pin = new bool[N]; var contact = new bool[N];
        for (int k = 0; k < N; k++) if (hole[k]) pin[k] = true;
        var units = new List<Unit>(); var merged = new List<MeshFilter>();
        var seenUnit = new HashSet<Transform>();
        int pinned = 0;
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!r.enabled) continue;
            var b = r.bounds; float d0 = 0f;
            bool skip = Skipped(r.transform, c);
            bool grounded = b.min.y < d0 + 1.5f && b.max.y > d0 - 1f;
            if (skip)
            {
                bool flatFloor = UnderAny(r.transform, c.keepFlat);
                if ((grounded || flatFloor) && (flatFloor || UnderAny(r.transform, c.skipRoots)) && b.size.x < 1200f && b.size.z < 1200f)
                { grid.StampBox(pin, b, 2f); pinned++; }
                continue;
            }
            if (!grid.Inside(b.center)) continue;
            var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
            bool big = b.size.x > 40f || b.size.z > 40f;
            if (big)
            {
                if (c.pinNames.Contains(r.name) || !mf.sharedMesh.isReadable) { if (grounded) { grid.StampBox(pin, b, 3f); grid.StampBox(contact, b, 0f); pinned++; } }
                else merged.Add(mf);
                continue;
            }
            // unit = highest ancestor whose renderers stay within 40 m (one placed prop) and is not a group node
            Transform u = r.transform;
            while (u.parent != null && !Skipped(u.parent, c))
            {
                var rs = u.parent.GetComponentsInChildren<Renderer>();
                var pb = rs[0].bounds; foreach (var x in rs) pb.Encapsulate(x.bounds);
                if (pb.size.x > 40f || pb.size.z > 40f || u.parent.parent == null) break;
                u = u.parent;
            }
            if (c.pinNames.Contains(u.name) || c.pinNames.Contains(r.name)) { if (grounded) { grid.StampBox(pin, b, 3f); grid.StampBox(contact, b, 0f); } continue; }
            if (seenUnit.Add(u))
            {
                var rs = u.GetComponentsInChildren<Renderer>(); var ub = rs[0].bounds; foreach (var x in rs) ub.Encapsulate(x.bounds);
                string ln = u.name.ToLowerInvariant();
                units.Add(new Unit { t = u, b = ub, tree = ln.Contains("acacia") || ln.Contains("baobab") || ln.Contains("tree") || ln.Contains("jacaranda") || ln.Contains("pine") || ln.Contains("palm") || ln.Contains("kopje") || ln.Contains("rock") || ln.Contains("boulder") || ln.Contains("bush") });
            }
        }
        var pinDist = grid.Distance(pin);
        var mulArr = new float[N];
        for (int k = 0; k < N; k++) mulArr[k] = Smooth(3f, 45f, pinDist[k]);
        if (c.conform) s.baseHeight = p => grid.Sample(datum, p);
        s.reliefMul = p => grid.Sample(mulArr, p);
        if (c.conform) s.hole = p => hole[grid.Idx(p)];
        s.sink = Sink;
        var g = new Sv2Ground(s, field);
        float Datum(Vector3 p) => c.conform ? grid.Sample(datum, p) : 0f;
        // terrain offset relative to the old flat ground; past the shoulder props also take the 6 cm corridor sink (no gap)
        float D(Vector3 p) { var h = field.Query(p); float w = h.far ? 1f : Smooth(s.flatBeyond, s.flatBeyond + 2f, h.beyond); return g.Height(p) - Datum(p) + Sink * (1f - w); }
        log.AppendLine($"SceneryV2 {id}: field {field.Count} samples, wall hits {Enumerable.Range(0, field.Count).Count(i => wallHit[i, 0] || wallHit[i, 1])}; {units.Count} props, {merged.Count} merged groups, {pinned} pinned");

        // 3. re-seat props: individual props by the min offset over their footprint; merged groups per vertex
        int moved = 0; float maxUp = 0, maxDown = 0;
        foreach (var u in units)
        {
            var b = u.b; float off8 = float.MaxValue, off6 = float.MaxValue;
            foreach (var q in Foot(b, 0.8f)) off8 = Mathf.Min(off8, D(q));
            foreach (var q in Foot(b, 0.6f)) off6 = Mathf.Min(off6, D(q));
            // FIX-N1a: a wide prop on a slope seated at its lowest outer corner sank up to 0.44 m on the uphill side;
            // cap the burial at the inner footprint to 0.2 m (the outer downhill corner may hover a little instead)
            float off = Mathf.Max(off8, off6 - 0.2f);
            u.off = off;
            if (Mathf.Abs(off) > 0.005f) { u.t.position += Vector3.up * off; moved++; maxUp = Mathf.Max(maxUp, off); maxDown = Mathf.Min(maxDown, off); }
            if (b.min.y < 1.5f) foreach (var q in Foot(b, 0.6f)) contact[grid.Idx(q)] = true;
        }
        int mv = 0; var mergedSrc = new List<(MeshFilter, Mesh)>();
        foreach (var mf in merged)
        {
            var src = mf.sharedMesh; var m = Object.Instantiate(src); m.name = src.name + "_sv2";
            var tr = mf.transform; var vs = m.vertices;
            for (int k = 0; k < vs.Length; k++)
            {
                var w = tr.TransformPoint(vs[k]);
                if (w.y < 1.2f && (k % 7 == 0)) contact[grid.Idx(w)] = true;
                w.y += D(w);
                vs[k] = tr.InverseTransformPoint(w);
            }
            m.vertices = vs; m.RecalculateBounds();
            mv += vs.Length;
            string path = $"{dir}/M{merged.IndexOf(mf):D3}_{Safe(src.name)}.asset";
            Pack(m); AssetDatabase.CreateAsset(m, path);
            mf.sharedMesh = m; mergedSrc.Add((mf, src));
            var mc = mf.GetComponent<MeshCollider>(); if (mc && mc.sharedMesh == src) mc.sharedMesh = m;
        }
        log.AppendLine($"  re-seated {moved}/{units.Count} props (offset {maxDown:F2}..{maxUp:F2} m), {merged.Count} merged groups ({mv} verts) displaced per vertex  [{sw.ElapsedMilliseconds} ms]");

        // 4. ground: macro colour bake (palette + masks + dirt aprons) and tiles
        var cDist = grid.Distance(contact);
        int res = 2048; var px = new Color[res * res]; float step = s.size / res;
        Vector2 o = s.centre - Vector2.one * s.size * 0.5f;
        var hrow = new float[res * res];
        for (int z = 0; z < res; z++) for (int x = 0; x < res; x++) hrow[z * res + x] = g.Height(new Vector3(o.x + (x + 0.5f) * step, 0, o.y + (z + 0.5f) * step));
        for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                var p = new Vector3(o.x + (x + 0.5f) * step, 0, o.y + (z + 0.5f) * step);
                var hit = field.Query(p);
                float hx = hrow[z * res + Mathf.Min(x + 1, res - 1)] - hrow[z * res + Mathf.Max(x - 1, 0)], hz = hrow[Mathf.Min(z + 1, res - 1) * res + x] - hrow[Mathf.Max(z - 1, 0) * res + x];
                var nrm = new Vector3(-hx, 4f * step, -hz).normalized;
                var mk = g.Masks(p, hit, nrm);
                var col = g.Albedo(mk, c.pal);
                float ap = 1f - Smooth(0f, 3.5f, grid.Sample(cDist, p));   // dirt apron + soft contact darkening under props
                col = Color.Lerp(col, c.pal.wear, 0.45f * ap); col *= (1f - 0.28f * ap) * c.albedoScale;
                float lum = col.r * 0.3f + col.g * 0.59f + col.b * 0.11f; col = Color.Lerp(new Color(lum, lum, lum), col, c.saturation); col.a = 1f;
                px[z * res + x] = col;
            }
        var macro = new Texture2D(res, res, TextureFormat.RGB24, true, false);
        macro.SetPixels(px); macro.Apply(true);
        string macroPath = $"{dir}/GroundMacro.png";
        File.WriteAllBytes(macroPath, macro.EncodeToPNG()); Object.DestroyImmediate(macro);
        AssetDatabase.ImportAsset(macroPath, ImportAssetOptions.ForceSynchronousImport);
        var ti = (TextureImporter)AssetImporter.GetAtPath(macroPath);
        ti.sRGBTexture = true; ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 8; ti.maxTextureSize = 2048; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport();
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Sv2Ground_" + id };
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(macroPath));
        mat.SetColor("_BaseColor", c.groundTint); mat.SetFloat("_Smoothness", 0.06f); mat.SetFloat("_Metallic", 0f);
        var set = HDVisuals.Sets.FirstOrDefault(x => x.name == c.detailSet);
        if (set != null)
        {
            var det = AssetDatabase.LoadAssetAtPath<Texture2D>(HDVisuals.DetailMap(set));
            var dn = AssetDatabase.LoadAssetAtPath<Texture2D>(HDVisuals.Normal(set));
            float rep = s.size / set.metres;
            if (det) { mat.SetTexture("_DetailAlbedoMap", det); mat.SetFloat("_DetailAlbedoMapScale", c.detailStrength); }
            if (dn) { mat.SetTexture("_DetailNormalMap", dn); mat.SetFloat("_DetailNormalMapScale", 0.8f); }
            mat.SetTextureScale("_DetailAlbedoMap", new Vector2(rep, rep));
            mat.SetTexture("_DetailMask", Texture2D.whiteTexture);
            mat.EnableKeyword("_DETAIL_MULX2");
        }
        mat.enableInstancing = true;
        AssetDatabase.CreateAsset(mat, $"{dir}/Sv2Ground.mat");
        int nTile = 0;
        var groundRoot = g.Spawn(root.transform, mat, m => { nTile++; Pack(m); AssetDatabase.CreateAsset(m, $"{dir}/{m.name}.asset"); return m; });
        foreach (var r in groundRoot.GetComponentsInChildren<MeshRenderer>()) { r.staticShadowCaster = false; GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic); }
        int hidden = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (c.oldGround.Contains(t.name) && t.GetComponent<Renderer>()) { t.GetComponent<Renderer>().enabled = false; hidden++; }
        log.AppendLine($"  ground: {nTile} tiles × {s.quads}² quads ({s.size / s.tiles / s.quads:F2} m), amp {s.amp} m λ {s.wavelength} m, rim {s.rimHeight} m, detail {c.detailSet}; hid {hidden} old ground renderers (colliders kept)  [{sw.ElapsedMilliseconds} ms]");

        // 5. contact-shadow strips at the outer foot of every barrier (only where a wall was hit)
        log.AppendLine("  " + WallStrips(id, field, wallHit, g, root.transform, dir));

        // 6. grass / understorey skirts around grounded props beyond the shoulder
        log.AppendLine("  " + Grass(c, field, g, units, root.transform));

        // 7. checks: corridor intrusion + floating / buried props
        log.AppendLine("  " + Check(id, tp, field, units, mergedSrc, Datum));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        log.AppendLine($"  SceneryV2 {id} done in {sw.ElapsedMilliseconds / 1000f:F1} s");
        lastReport[id] = log.ToString();
        return log.ToString();
    }

    public static readonly Dictionary<string, string> lastReport = new Dictionary<string, string>();
    static string Safe(string n) => new string(n.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());

    static IEnumerable<Vector3> Foot(Bounds b, float f)
    {
        var cc = b.center; float ex = b.extents.x * f, ez = b.extents.z * f;
        yield return cc;
        yield return cc + new Vector3(ex, 0, ez); yield return cc + new Vector3(-ex, 0, ez);
        yield return cc + new Vector3(ex, 0, -ez); yield return cc + new Vector3(-ex, 0, -ez);
    }

    static string WallStrips(string id, Sv2TrackField f, bool[,] hit, Sv2Ground g, Transform parent, string dir)
    {
        var tex = new Texture2D(64, 4, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "ContactStrip" };
        for (int x = 0; x < 64; x++) { float u = x / 63f; float a = Mathf.Pow(1f - u, 1.6f) * (1f - Mathf.Pow(1f - Mathf.Min(1f, u * 8f), 2f) * 0.3f); for (int y = 0; y < 4; y++) tex.SetPixel(x, y, new Color(1, 1, 1, a)); }
        tex.Apply(true);
        string texPath = $"{dir}/ContactStrip.png"; File.WriteAllBytes(texPath, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
        var ti = (TextureImporter)AssetImporter.GetAtPath(texPath); ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.sRGBTexture = true; ti.SaveAndReimport();
        var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Sv2ContactStrip" };
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        mat.SetColor("_BaseColor", new Color(0.10f, 0.07f, 0.05f, 0.62f));
        mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f); mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.SetOverrideTag("RenderType", "Transparent"); mat.renderQueue = 2990;
        AssetDatabase.CreateAsset(mat, $"{dir}/Sv2ContactStrip.mat");
        int total = 0;
        for (int side = -1; side <= 1; side += 2)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int n = f.Count; const float W = 1.5f;
            for (int i = 0; i <= n; i++)
            {
                int k = i % n; bool on = hit[k, side < 0 ? 0 : 1] && hit[(k + 1) % n, side < 0 ? 0 : 1];
                Vector3 c = f.Point(k), r = f.Right(k) * side; float face = f.Outer(k, side);
                Vector3 a = c + r * face, b = c + r * (face + W);
                a.y = g.Height(a) + 0.012f; b.y = g.Height(b) + 0.012f;
                int bi = v.Count; v.Add(a); v.Add(b); float vv = f.Arc(k) / 6f; uv.Add(new Vector2(0, vv)); uv.Add(new Vector2(1, vv));
                if (i > 0 && on && hit[(k - 1 + n) % n, side < 0 ? 0 : 1]) { t.Add(bi - 2); t.Add(bi); t.Add(bi + 1); t.Add(bi - 2); t.Add(bi + 1); t.Add(bi - 1); }
            }
            if (t.Count == 0) continue;
            var m = new Mesh { name = "ContactStrip" + (side < 0 ? "L" : "R"), indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            // both windings so it shows regardless of the side's handedness
            var tt = new List<int>(t); for (int q = 0; q < t.Count; q += 3) { tt.Add(t[q]); tt.Add(t[q + 2]); tt.Add(t[q + 1]); }
            m.SetTriangles(tt, 0);
            AssetDatabase.CreateAsset(m, $"{dir}/{m.name}.asset");
            var go = new GameObject(m.name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            total += t.Count / 6;
        }
        return $"contact strips: {total} quads (1.5 m, outer barrier foot)";
    }

    static string Grass(Cfg c, Sv2TrackField f, Sv2Ground g, List<Unit> units, Transform parent)
    {
        var keys = (c.grassKeys ?? new string[0]).Where(SceneryAssets.Available).ToArray();
        if (keys.Length == 0) return "grass: no grass keys imported";
        var par = new GameObject("Grass Skirts").transform; par.SetParent(parent, false);
        var rnd = new System.Random(c.g.seed + 7); int placed = 0, anchors = 0;
        foreach (var u in units.Where(x => x.tree && x.b.min.y < 1.5f + x.off).OrderBy(_ => rnd.Next()))
        {
            if (placed >= c.grassCap) break;
            var hc = f.Query(u.b.center); if (!hc.far && hc.beyond < 3f) continue;
            anchors++;
            float rad = Mathf.Max(0.8f, Mathf.Max(u.b.extents.x, u.b.extents.z) * 0.6f);
            int cnt = 2 + rnd.Next(3); float a0 = (float)rnd.NextDouble() * 360f;
            for (int k = 0; k < cnt; k++)
            {
                float a = (a0 + (float)rnd.NextDouble() * 200f) * Mathf.Deg2Rad, rr = rad * (0.6f + 0.8f * (float)rnd.NextDouble());
                var p = u.b.center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * rr;
                var hq = f.Query(p); if (!hq.far && hq.beyond < 2.5f) continue;
                if (c.g.hole != null && c.g.hole(p)) continue;
                p.y = g.Height(p) - 0.05f;
                var go = SceneryAssets.Place(keys[rnd.Next(keys.Length)], p, (float)rnd.NextDouble() * 360f, 0.7f + 0.6f * (float)rnd.NextDouble(), par);
                if (go) placed++;
            }
        }
        return $"grass skirts: {placed} clumps around {anchors} props ({string.Join("/", keys)})";
    }

    static string Check(string id, TrackPath tp, Sv2TrackField f, List<Unit> units, List<(MeshFilter, Mesh)> mergedSrc, System.Func<Vector3, float> datum)
    {
        // terrain colliders only for the check (removed after)
        var tiles = GameObject.Find("Ground (SceneryV2)").GetComponentsInChildren<MeshFilter>();
        var cols = tiles.Select(t => t.gameObject.AddComponent<MeshCollider>()).ToList();
        Physics.SyncTransforms();
        bool T(Vector3 p, out float y)
        {
            y = 0; var ray = new Ray(new Vector3(p.x, 600f, p.z), Vector3.down);
            foreach (var mc in cols) if (mc.bounds.min.x <= p.x && mc.bounds.max.x >= p.x && mc.bounds.min.z <= p.z && mc.bounds.max.z >= p.z && mc.Raycast(ray, out var h, 1200f)) { y = h.point.y; return true; }
            return false;
        }
        float RoadY(Vector3 p)
        {
            float best = float.NegativeInfinity;
            foreach (var h in Physics.RaycastAll(new Vector3(p.x, 30f, p.z), Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore))
                if (!cols.Contains(h.collider as MeshCollider) && !h.collider.attachedRigidbody) best = Mathf.Max(best, h.point.y);
            return float.IsNegativeInfinity(best) ? 0f : best;
        }
        // corridor: every 2nd centreline sample, both sides, out to the barrier's outer face + 2 m margin
        int samples = 0, bad = 0; float worst = float.NegativeInfinity; Vector3 worstAt = Vector3.zero;
        var pts = tp.points;
        for (int i = 0; i < pts.Length; i += 2)
            for (int side = -1; side <= 1; side += 2)
            {
                float outer = f.Outer(i, side) + 2f;
                for (float d = 0; d <= outer; d += 0.5f)
                {
                    var p = pts[i] + f.Right(i) * side * d;
                    if (!T(p, out float ty)) continue;
                    float ry = RoadY(p); samples++;
                    float m = ty - (ry - 0.05f);
                    if (m > worst) { worst = m; worstAt = p; }
                    if (m > 0f) bad++;
                }
            }
        // props
        int fl = 0, bu = 0, chk = 0; float wf = 0, wb = 0;
        foreach (var u in units)
        {
            var rs = u.t.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds);
            float oldBase = b.min.y - u.off; float dat = datum(b.center);
            if (oldBase - dat > 0.6f) continue;   // elevated by design (signs on walls, lamps): not a ground prop
            float tmin = float.MaxValue, tmax = float.MinValue; bool any = false;
            foreach (var q in Foot(b, 0.6f)) if (T(q, out float y)) { any = true; tmin = Mathf.Min(tmin, y); tmax = Mathf.Max(tmax, y); }
            if (!any) continue; chk++;
            float designSink = Mathf.Max(0f, dat - oldBase), designLift = Mathf.Max(0f, oldBase - dat);
            float floatBy = b.min.y - tmax - designLift;   // gap under the prop at the highest terrain point of its footprint
            float buryBy = (tmin - b.min.y) - designSink;  // extra burial at the lowest point, beyond the build's own sink
            if (floatBy > 0.1f) fl++; if (buryBy > 0.3f) bu++;
            wf = Mathf.Max(wf, floatBy); wb = Mathf.Max(wb, buryBy);
        }
        int vchk = 0, vfl = 0, vbu = 0; float vwf = 0, vwb = 0, vwBeyond = 0; Vector3 vwAt = Vector3.zero;
        foreach (var (mf, src) in mergedSrc)
        {
            var vs = mf.sharedMesh.vertices; var ov = src.vertices; var tr = mf.transform;
            for (int k = 0; k < vs.Length; k += 23)
            {
                var w = tr.TransformPoint(vs[k]); var ow = tr.TransformPoint(ov[k]);
                float oldRel = ow.y - datum(ow);
                if (oldRel > 0.15f || oldRel < -0.5f) continue;   // only vertices that sat on (or in) the old ground
                if (!T(w, out float ty)) continue;
                vchk++;
                float fb = (w.y - ty) - Mathf.Max(0f, oldRel), bb = (ty - w.y) - Mathf.Max(0f, -oldRel);
                if (fb > 0.1f) vfl++; if (bb > 0.3f) vbu++;
                if (fb > vwf) { vwf = fb; vwAt = w; vwBeyond = f.Query(w).beyond; }
                vwb = Mathf.Max(vwb, bb);
            }
        }
        foreach (var mc in cols) Object.DestroyImmediate(mc);
        Physics.SyncTransforms();
        string r = string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "CHECK corridor: {0} samples, {1} intrusions, worst terrain − (road − 0.05) = {2:+0.000;-0.000} m at ({3:F0},{4:F0}) | props: {5} ground props checked, floating>0.1 m: {6} (worst {7:F2}), buried>0.3 m: {8} (worst {9:F2}) | merged groups: {10} ground verts, floating>0.1 m: {11} (worst {12:F2} at ({15:F0},{16:F0}), {17:F1} m past the barrier), buried>0.3 m: {13} (worst {14:F2})",
            samples, bad, worst, worstAt.x, worstAt.z, chk, fl, wf, bu, wb, vchk, vfl, vwf, vbu, vwb, vwAt.x, vwAt.z, vwBeyond);
        checks[id] = (bad, worst, fl + vfl, bu + vbu, chk + vchk);
        return r;
    }
    public static readonly Dictionary<string, (int bad, float worst, int floating, int buried, int checkedProps)> checks = new Dictionary<string, (int, float, int, int, int)>();

    // ------------------------------------------------------------------ haze (after HDVisuals.SkyPass: atmospheric perspective tuned to the HDRI)
    public static string Haze(string id)
    {
        var c = For(id); if (c == null) return "";
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = c.fog; RenderSettings.fogDensity = c.fogDensity;
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        float d300 = 1f - Mathf.Exp(-Mathf.Pow(c.fogDensity * 300f, 2)), d800 = 1f - Mathf.Exp(-Mathf.Pow(c.fogDensity * 800f, 2));
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, "haze {0}: fog #{1} exp² {2} (300 m {3:P0}, 800 m {4:P0})", id, ColorUtility.ToHtmlStringRGB(c.fog), c.fogDensity, d300, d800);
    }

    /// Retrofit on a freshly built scene that has not had SceneryV2 yet (iteration only; track builds call Apply + Haze).
    public static string Retrofit(string id, string scenePath)
    {
        EditorSceneManager.OpenScene(scenePath);
        return Apply(id) + "\n" + Haze(id);
    }
    public static string Report() => string.Join("\n", lastReport.Values);
}

// B05: staged SceneryV2 Sv2Landmarks (AgentScripts/Staging/SceneryV2/Runtime/Sv2Landmarks.cs), pasted without usings.
// SceneryV2 — landmark placement and sightline checks (docs/SCENERY_ART_DIRECTION.md §6.4).
// 1. Finds braking zones from the centreline (heading change over the next 80 m).
// 2. Frames a landmark from a braking zone: "put it N metres away, X° off the driver's line of sight, so it sits in the
//    upper third of the frame" — the landmark becomes the aiming point / reward for the corner.
// 3. Audits: for every braking zone and long straight, which landmarks are in the chase camera's view cone and
//    whether something blocks them (a ray test against colliders, or a caller-supplied blocker function).
// Usings are a subset of BuildScene.cs.

public struct Sv2Zone
{
    public string kind;     // "brake" or "straight"
    public float arc;       // braking point (brake) or start (straight), metres along the lap
    public float apexArc;   // apex (brake) or end (straight)
    public float turnDeg;   // signed heading change through the corner (+ right)
    public Vector3 eye;     // chase-camera eye at the zone start
    public Vector3 look;    // look direction (unit, horizontal)
}

public struct Sv2Landmark
{
    public string name;
    public Vector3 pos;      // base position
    public float height;     // visible height (m) — the aim point is pos + up * height * 0.6
    public float radius;     // footprint radius, for keep-out and for the angular size report
}

public static class Sv2Landmarks
{
    /// Braking zones: points where the heading turns by ≥ minTurnDeg within `window` metres. The braking point is
    /// `lead` metres before the place where the turn starts. Straights: runs ≥ minStraight with |turn| < 6° per 80 m.
    public static List<Sv2Zone> Zones(Sv2TrackField f, float minTurnDeg = 45f, float window = 80f, float lead = 90f,
                                      float minStraight = 250f, float eyeHeight = 2.2f, float step = 5f)
    {
        var res = new List<Sv2Zone>();
        float L = f.Length;
        int nS = Mathf.CeilToInt(L / step);
        var turn = new float[nS];
        for (int k = 0; k < nS; k++) turn[k] = f.TurnAhead(f.IndexAtArc(k * step), window);

        // corners: local maxima of |turn| above the threshold, at least `window` apart
        float lastApex = -1e9f;
        for (int k = 0; k < nS; k++)
        {
            float a = Mathf.Abs(turn[k]);
            if (a < minTurnDeg) continue;
            if (a < Mathf.Abs(turn[(k - 1 + nS) % nS]) || a < Mathf.Abs(turn[(k + 1) % nS])) continue;
            float s = k * step;
            if (s - lastApex < window) continue;
            lastApex = s;
            float brake = s - lead;
            res.Add(Make(f, "brake", brake, s + window * 0.5f, turn[k], eyeHeight));
        }
        // straights
        float runStart = -1;
        for (int k = 0; k <= nS; k++)
        {
            bool straight = k < nS && Mathf.Abs(turn[k]) < 6f;
            if (straight && runStart < 0) runStart = k * step;
            if (!straight && runStart >= 0)
            {
                float len = k * step - runStart;
                if (len >= minStraight) res.Add(Make(f, "straight", runStart, k * step, 0, eyeHeight));
                runStart = -1;
            }
        }
        res.Sort((x, y) => x.arc.CompareTo(y.arc));
        return res;
    }

    static Sv2Zone Make(Sv2TrackField f, string kind, float arc, float apex, float turn, float eyeH)
    {
        int i = f.IndexAtArc(arc);
        Vector3 t = f.TangentAtIndex(i);
        // chase camera ≈ 7 m behind, eyeH up; looking along the road, yawed ~1/3 into the coming corner
        Vector3 look = Quaternion.Euler(0, turn / 3f, 0) * t;
        return new Sv2Zone { kind = kind, arc = arc, apexArc = apex, turnDeg = turn, eye = f.Point(i) - t * 7f + Vector3.up * eyeH, look = look.normalized };
    }

    /// Where to put a landmark so that, seen from `zone`, it sits `yawOffDeg` left/right of the look direction and its
    /// top lands `pitchDeg` above the horizon at distance `dist`. Returns the base position (y = groundY) and the height
    /// it needs to reach that pitch: h = eye.y + tan(pitch) × dist − groundY.
    public static Vector3 Frame(Sv2Zone zone, float dist, float yawOffDeg, float pitchDeg, float groundY, out float neededHeight)
    {
        Vector3 dir = Quaternion.Euler(0, yawOffDeg, 0) * zone.look;
        Vector3 p = zone.eye + dir * dist; p.y = groundY;
        neededHeight = zone.eye.y + Mathf.Tan(pitchDeg * Mathf.Deg2Rad) * dist - groundY;
        return p;
    }

    /// Angular position of a landmark in the zone's view: yaw (deg, + right), pitch of its aim point, angular height.
    public static void View(Sv2Zone z, Sv2Landmark lm, out float yaw, out float pitch, out float angularHeight, out float dist)
    {
        Vector3 aim = lm.pos + Vector3.up * lm.height * 0.6f;
        Vector3 d = aim - z.eye;
        Vector3 flat = new Vector3(d.x, 0, d.z);
        dist = flat.magnitude;
        yaw = Vector3.SignedAngle(z.look, flat, Vector3.up);
        pitch = Mathf.Atan2(d.y, Mathf.Max(0.01f, dist)) * Mathf.Rad2Deg;
        angularHeight = Mathf.Atan2(lm.height, Mathf.Max(0.01f, dist)) * Mathf.Rad2Deg;
    }

    /// true if the segment eye → landmark aim point is clear. `blocked` may be null; then Physics.Raycast is used against
    /// `mask` (the scene must have colliders on the blockers — the dressing has none, so pass a function that tests
    /// placed footprints, e.g. Sv2Occupancy, or bake temporary box colliders before the audit).
    public static bool Clear(Sv2Zone z, Sv2Landmark lm, System.Func<Vector3, Vector3, bool> blocked = null, int mask = ~0)
    {
        Vector3 aim = lm.pos + Vector3.up * lm.height * 0.6f;
        if (blocked != null) return !blocked(z.eye, aim);
        Vector3 d = aim - z.eye;
        return !Physics.Raycast(z.eye, d.normalized, d.magnitude - lm.radius, mask, QueryTriggerInteraction.Ignore);
    }

    /// Occupancy-based blocker: anything taller than the sight ray at its position blocks. `heightOf` maps a footprint
    /// radius to a height (trees ≈ 3 × radius, buildings their real height).
    public static System.Func<Vector3, Vector3, bool> OccupancyBlocker(Sv2Occupancy occ, System.Func<float, float> heightOf, float step = 6f)
    {
        return (a, b) =>
        {
            Vector3 d = b - a; float len = new Vector3(d.x, 0, d.z).magnitude;
            for (float t = 12f; t < len - 10f; t += step)   // ignore the first 12 m (the car) and the landmark itself
            {
                Vector3 p = a + d * (t / len);
                foreach (var o in occ.Near(p, 6f)) if (heightOf(o.z) > p.y) return true;
            }
            return false;
        };
    }

    /// Build-log table: per zone, every landmark inside the horizontal FOV, its yaw/pitch, angular size and whether
    /// it is clear. Rule of thumb (doc §2.5): each braking zone should see ≥ 1 landmark at |yaw| ≤ 25°, pitch 2–15°,
    /// angular height ≥ 3°.
    public static string Audit(List<Sv2Zone> zones, IList<Sv2Landmark> lms, System.Func<Vector3, Vector3, bool> blocked = null,
                               float hFov = 75f)
    {
        var sb = new System.Text.StringBuilder();
        int good = 0, brakeZones = 0;
        foreach (var z in zones)
        {
            if (z.kind == "brake") brakeZones++;
            bool ok = false;
            sb.Append($"  {z.kind,-8} arc {z.arc,6:F0} turn {z.turnDeg,5:F0}°: ");
            foreach (var lm in lms)
            {
                View(z, lm, out float yaw, out float pitch, out float ah, out float dist);
                if (Mathf.Abs(yaw) > hFov * 0.5f) continue;
                bool clear = Clear(z, lm, blocked);
                sb.Append($"[{lm.name} yaw {yaw:F0} pitch {pitch:F1} size {ah:F1}° {dist:F0} m {(clear ? "clear" : "BLOCKED")}] ");
                if (clear && Mathf.Abs(yaw) <= 25f && pitch >= 2f && pitch <= 15f && ah >= 3f) ok = true;
            }
            if (z.kind == "brake" && ok) good++;
            sb.AppendLine(ok ? "" : " — no framed landmark");
        }
        sb.Insert(0, $"landmark audit: {good}/{brakeZones} braking zones frame a landmark\n");
        return sb.ToString();
    }
}

// ================= RealismAssets (inlined in B07 from AgentScripts/Staging/Realism/RealismAssets.cs; foliage flag added) =================
public static class RealismAssets
{
    const string Env = SceneryAssets.ArtEnv + "Realism/";   // Assets/SunscarRun/Art/Environment/Realism/

    static string[] T(params string[] s) { return s; }
    static string[][] C(params string[][] s) { return s; }
    static Color[] P(params Color[] c) { return c; }

    // ---- paths (prepped file names = SketchfabStaging/realism/prepped/<name>.glb) ----
    const string PStonePine = Env + "TreeStonePine/tree_pine_kcisa.glb";
    const string PStonePine1 = Env + "TreeStonePine/tree_pine_kcisa_lod1.glb";
    const string PUmbrella1 = SceneryAssets.ArtEnv + "TreeUmbrellaPine/tree_umbrella_pine_lod1.glb";   // LOD1 for the Phase-3 pine
    const string PThorn = Env + "TreeAcaciaThorn/tree_acacia_lexram.glb";
    const string PThorn1 = Env + "TreeAcaciaThorn/tree_acacia_lexram_lod1.glb";
    const string PBroadA = Env + "TreeBroadleaf/tree_broadleaf_a.glb";
    const string PBroadA1 = Env + "TreeBroadleaf/tree_broadleaf_a_lod1.glb";
    const string PBroadB = Env + "TreeBroadleaf/tree_broadleaf_b.glb";
    const string PBroadB1 = Env + "TreeBroadleaf/tree_broadleaf_b_lod1.glb";
    const string PCanopyA = Env + "TreeCanopy/tree_canopy_a.glb";
    const string PCanopyA1 = Env + "TreeCanopy/tree_canopy_a_lod1.glb";
    const string PCanopyB = Env + "TreeCanopy/tree_canopy_b.glb";
    const string PCanopyB1 = Env + "TreeCanopy/tree_canopy_b_lod1.glb";
    const string PWood = Env + "TreeWoodland/tree_woodland.glb";
    const string PWood1 = Env + "TreeWoodland/tree_woodland_lod1.glb";
    const string PPlants = Env + "Understorey/veg_broadleaf_plants.glb";
    const string PFern = Env + "Understorey/veg_fern.glb";
    const string PLupine = Env + "Fynbos/veg_fynbos_lupine.glb";
    const string PLupine1 = Env + "Fynbos/veg_fynbos_lupine_lod1.glb";
    const string PBrush = Env + "Fynbos/veg_fynbos_bottlebrush.glb";
    const string PBrush1 = Env + "Fynbos/veg_fynbos_bottlebrush_lod1.glb";
    const string PRosemary = Env + "Fynbos/veg_fynbos_rosemary.glb";
    const string PTin = Env + "Township/bld_slum_house.glb";
    const string PFavela = Env + "Township/bld_favela_house.glb";
    const string PShop = Env + "Township/bld_brick_shop.glb";
    const string PStore = Env + "TradingStore/bld_trading_store.glb";
    const string PRondavel = Env + "Rondavel/bld_rondavel_hut.glb";
    const string PRondavel1 = Env + "Rondavel/bld_rondavel_hut_lod1.glb";
    const string PFlats = Env + "PanelFlats/bld_panel_flats.glb";
    const string PDateTall = Env + "TreeDatePalmTall/tree_date_palm_tall.glb";   // F3 (P-B): "Arabic Palmtree" — rodrigogelmi, 9 m, 1.8k tris
    const string PFanPalm = Env + "TreeDatePalmTall/tree_fan_palm_chamaerops.glb"; // F3 (P-B): Mediterranean fan palm — PlantCatalog, 2.2 m

    const string BY = " (CC BY 4.0)";
    const string Mod = " (CC BY 4.0), modified";

    // dry-season / regional leaf grades (multiplied over the leaf texture through the paint channel; white = as shot)
    public static readonly Color LeafAsShot = Color.white;
    public static readonly Color LeafOlive = new Color(0.86f, 0.88f, 0.70f);       // mopane / msasa dry-season olive
    public static readonly Color LeafRainforest = new Color(0.58f, 0.74f, 0.56f);  // spray-zone deep green (B08: darker, the as-shot leaf read lime in the sun)
    public static readonly Color LeafFlamboyant = new Color(1.00f, 0.42f, 0.26f);  // Delonix regia crown (Mbare)
    public static readonly Color LeafJacaranda = new Color(0.80f, 0.62f, 1.00f);   // B09: lilac grade for the jacaranda filler

    public static void Register(Dictionary<string, SceneryAssets.Spec> d)
    {
        var l = new List<SceneryAssets.Spec>();
        var H = SceneryAssets.Fit.Height; var S = SceneryAssets.Fit.Scale;
        string[][] leaves = C(T("mat:nature_leaves*"));

        // ================= trees (staticBatch off: SRP Batcher + LODGroup; crowns may overhang above 3.2 m) =================
        // Cape Town stone pine: flat layered crown; pairs with the Phase-3 "umbrella_pine" for 2 silhouettes
        l.Add(new SceneryAssets.Spec { key = "stone_pine", path = PStonePine, lod1Path = PStonePine1, lod1At = 0.12f, fit = H, target = 13f,
            staticBatch = false, cull = 0.010f, foliage = true, credit = "KCISA Suwon Hwaseong Haenggung pine (Fine Tree) — kcisameta" + Mod });
        l.Add(new SceneryAssets.Spec { foliage = true, key = "thorn_acacia", path = PThorn, lod1Path = PThorn1, lod1At = 0.12f, fit = H, target = 9f,
            staticBatch = false, cull = 0.010f, trunkRadius = 0.3f, credit = "AcaciaTree — lex_ram" + Mod });
        l.Add(new SceneryAssets.Spec { foliage = true, key = "broadleaf_a", path = PBroadA, lod1Path = PBroadA1, lod1At = 0.12f, fit = H, target = 10f,
            staticBatch = false, cull = 0.012f, channels = leaves, defaultPaints = P(LeafAsShot), credit = "Trees (low-Poly, 4k Tris / Tree) — Sereib" + Mod });
        l.Add(new SceneryAssets.Spec { foliage = true, key = "broadleaf_b", path = PBroadB, lod1Path = PBroadB1, lod1At = 0.12f, fit = H, target = 9f,
            staticBatch = false, cull = 0.012f, channels = leaves, defaultPaints = P(LeafAsShot), credit = "Trees (low-Poly, 4k Tris / Tree) — Sereib" + Mod });
        // Mbare flamboyants = the broadleaf pair with a flame-red leaf grade (spreading umbrella crown like Delonix regia)
        l.Add(new SceneryAssets.Spec { foliage = true, key = "flamboyant_a", path = PBroadA, lod1Path = PBroadA1, lod1At = 0.12f, fit = H, target = 9f,
            staticBatch = false, cull = 0.012f, channels = leaves, defaultPaints = P(LeafFlamboyant), credit = "Trees (low-Poly, 4k Tris / Tree) — Sereib" + Mod });
        l.Add(new SceneryAssets.Spec { foliage = true, key = "flamboyant_b", path = PBroadB, lod1Path = PBroadB1, lod1At = 0.12f, fit = H, target = 8.5f,
            staticBatch = false, cull = 0.012f, channels = leaves, defaultPaints = P(LeafFlamboyant), credit = "Trees (low-Poly, 4k Tris / Tree) — Sereib" + Mod });
        // B09 (A059): jacaranda avenue filler behind the RokoSama jacarandas = the broadleaf pair with a lilac leaf grade (no shadows, tight cull)
        l.Add(new SceneryAssets.Spec { foliage = true, key = "jac_filler_a", path = SceneryAssets.ArtEnv + "TreeJacaranda/tree_jacaranda_lod1.glb", fit = H, target = 9f, shadows = false,
            staticBatch = false, cull = 0.045f, credit = "JACARANDA_TREE — RokoSama (CC BY 4.0)" });   // the jacaranda LOD1 mesh as a cheap single-LOD filler (the lilac-graded broadleaf read grey-olive)
        l.Add(new SceneryAssets.Spec { foliage = true, key = "jac_filler_b", path = SceneryAssets.ArtEnv + "TreeJacaranda/tree_jacaranda_lod1.glb", fit = H, target = 7.5f, shadows = false,
            staticBatch = false, cull = 0.045f, credit = "JACARANDA_TREE — RokoSama (CC BY 4.0)" });
        // VF rainforest canopy (waterberry / fig / ebony stand-ins)
        l.Add(new SceneryAssets.Spec { foliage = true, key = "canopy_a", path = PCanopyA, lod1Path = PCanopyA1, lod1At = 0.15f, fit = H, target = 15f,
            staticBatch = false, cull = 0.010f, channels = leaves, defaultPaints = P(LeafRainforest), credit = "Two Deciduous Trees (low-Poly) — Sereib" + Mod });
        l.Add(new SceneryAssets.Spec { foliage = true, key = "canopy_b", path = PCanopyB, lod1Path = PCanopyB1, lod1At = 0.15f, fit = H, target = 14f,
            staticBatch = false, cull = 0.010f, channels = leaves, defaultPaints = P(LeafRainforest), credit = "Two Deciduous Trees (low-Poly) — Sereib" + Mod });
        // B08: Zambezi wild date palm (tall, leaning stems) + a low fan palm for the rainforest floor
        l.Add(new SceneryAssets.Spec { key = "palm_date_tall", path = PDateTall, fit = H, target = 11f, staticBatch = false, cull = 0.012f, foliage = true,
            credit = "Arabic Palmtree — rodrigogelmi" + Mod });
        l.Add(new SceneryAssets.Spec { key = "palm_fan", path = PFanPalm, fit = H, target = 2.0f, staticBatch = false, shadows = false, cull = 0.03f, foliage = true,
            credit = "Realistic HD Mediterranean fan palm (2/30) — PlantCatalog" + Mod });
        // mopane / msasa woodland (VF, Savanna mid-ground, Mbare yards)
        l.Add(new SceneryAssets.Spec { foliage = true, key = "woodland_tree", path = PWood, lod1Path = PWood1, lod1At = 0.12f, fit = H, target = 9f,
            staticBatch = false, cull = 0.012f, channels = C(T("mat:akatsia_Mat")), defaultPaints = P(LeafAsShot),
            credit = "Acacia — scadl (Forest Riders)" + Mod });
        // the Phase-3 umbrella pine gets the LOD1 it never had (so it can replace EVERY primitive pine, not 30)
        if (d.TryGetValue("umbrella_pine", out var up) && string.IsNullOrEmpty(up.lod1Path)) { up.lod1Path = PUmbrella1; up.lod1At = 0.12f; up.foliage = true; }

        // ================= understorey + fynbos (no shadows, aggressive cull) =================
        for (int i = 1; i <= 5; i++)
            l.Add(new SceneryAssets.Spec { foliage = true, key = "rain_plant_" + i, path = PPlants, keep = T("Broadleaf_plant_00" + i + "_LOD0*"), fit = H, target = 0.9f,
                staticBatch = false, shadows = false, cull = 0.03f, credit = "Broadleaf plants pack (gameready, LODs) — lolipop_1707" + Mod });
        l.Add(new SceneryAssets.Spec { foliage = true, key = "rain_fern", path = PFern, fit = H, target = 1.0f, staticBatch = false, shadows = false, cull = 0.03f,
            credit = "Realistic HD Common polypody fern (43/55) — PlantCatalog" + Mod });
        l.Add(new SceneryAssets.Spec { key = "fynbos_shrub", foliage = true, path = PLupine, lod1Path = PLupine1, lod1At = 0.06f, fit = H, target = 1.1f,
            staticBatch = false, shadows = false, cull = 0.02f, credit = "Realistic HD Yellow bush lupine (21/25) — PlantCatalog" + Mod });
        l.Add(new SceneryAssets.Spec { key = "fynbos_protea", foliage = true, path = PBrush, lod1Path = PBrush1, lod1At = 0.06f, fit = H, target = 1.4f,
            staticBatch = false, shadows = false, cull = 0.02f, credit = "Realistic HD Bottlebrush rigidus (6/20) — PlantCatalog" + Mod });
        l.Add(new SceneryAssets.Spec { key = "fynbos_restio", foliage = true, path = PRosemary, fit = H, target = 0.9f, staticBatch = false, shadows = false, cull = 0.025f,
            channels = C(T("mat:Salix_elaeag_leaf*")), defaultPaints = P(LeafAsShot), credit = "Realistic HD Rosemary willow (31/99) — PlantCatalog" + Mod });

        // ================= buildings (front = +Z after the yaw fix; verify in the first capture) =================
        // Mbare: tin-roof township house (single storey, real metres), unfinished-brick 2-storey, brick shop, trading store
        l.Add(new SceneryAssets.Spec { key = "tin_house", path = PTin, fit = S, target = 1f, cull = 0.015f, autoLod1 = 1400, lod1At = 0.15f,
            credit = "Slum House — akshathrao26" + Mod });
        l.Add(new SceneryAssets.Spec { key = "plaster_house", path = PFavela, fit = H, target = 7.6f, primer = true, cull = 0.008f,
            channels = C(T("mat:Materiais.002")), defaultPaints = P(Palette.Mbare.PlasterOchre), credit = "Favela brasileira — iagoDev" + Mod });
        l.Add(new SceneryAssets.Spec { key = "brick_shop", path = PShop, fit = H, target = 7.4f, cull = 0.008f, autoLod1 = 600, lod1At = 0.06f,
            credit = "Brick Shop Building | Lowpoly — Fridqeir" + BY });
        l.Add(new SceneryAssets.Spec { key = "trading_store", path = PStore, fit = H, target = 6.5f, cull = 0.006f,
            credit = "Low-Poly Street house — FenixST" + Mod });
        // Harare low-rise flats: 5-storey panel block cut to 3 entrances (~41 m), facade channel for a plaster wash
        l.Add(new SceneryAssets.Spec { key = "panel_flats", path = PFlats, fit = H, target = 15.5f, cull = 0.006f,
            channels = C(T("mat:Material.001", "mat:Material.002")), defaultPaints = P(Color.white),
            credit = "Soviet panel house built in the 1970s — UnkaII" + Mod });
        // Victoria Falls: thatched rondavel (lodge chalets, curio village)
        l.Add(new SceneryAssets.Spec { key = "rondavel", path = PRondavel, lod1Path = PRondavel1, lod1At = 0.10f, fit = H, target = 5.6f, cull = 0.008f,
            credit = "Hut with Thatched Pointed Roof — rhcreations" + Mod });

        foreach (var s in l) if (!d.ContainsKey(s.key)) d[s.key] = s;
    }

    // ------------------------------------------------------------------------------------------------------------
    // Roles: what replaces each primitive recipe. Variants are mixed per placement (no two neighbours share a mesh
    // when the caller passes its running index), scale / yaw jitter per role, optional paints per role.
    // ------------------------------------------------------------------------------------------------------------
    public class Role
    {
        public string[] keys;
        public float sMin = 0.85f, sMax = 1.15f;
        public bool randomYaw = true;      // trees: any yaw; buildings: caller's yaw ± yawJitter
        public float yawJitter = 0f;
        public Color[][] paints;           // per placement, cycled (null = spec defaults)
    }

    static Color[] Pc(params Color[] c) { return c; }

    public static readonly Dictionary<string, Role> Roles = new Dictionary<string, Role>
    {
        // Cape Town
        ["cape_pine"] = new Role { keys = T("stone_pine"), sMin = 0.75f, sMax = 1.25f },   // B07: the umbrella_pine crowns still read speckled grey; stone pine only
        ["cape_fynbos"] = new Role { keys = T("fynbos_shrub", "fynbos_restio", "fynbos_shrub", "fynbos_protea", "fynbos_shrub", "fynbos_restio", "fynbos_shrub", "fynbos_restio"), sMin = 0.8f, sMax = 1.9f },
        ["bokaap_terrace"] = new Role { keys = T("plaster_house"), sMin = 0.95f, sMax = 1.0f, randomYaw = false,
            paints = new[] { Pc(Palette.CapeTown.BoKaapPink), Pc(Palette.CapeTown.BoKaapBlue), Pc(Palette.CapeTown.BoKaapGreen),
                             Pc(Palette.CapeTown.BoKaapYellow), Pc(Palette.CapeTown.BoKaapPurple), Pc(Palette.CapeTown.BoKaapRed) } },
        // Victoria Falls
        ["vf_canopy"] = new Role { keys = T("canopy_a", "canopy_b", "broadleaf_a"), sMin = 0.75f, sMax = 1.15f },
        ["vf_palm"] = new Role { keys = T("palm_date_tall", "palm_date_tall", "palm_date"), sMin = 0.75f, sMax = 1.25f },   // B08: no coconut palms at the Zambezi
        ["vf_understorey"] = new Role { keys = T("rain_plant_1", "rain_fern", "rain_plant_3", "palm_fan", "rain_plant_5", "rain_fern", "rain_plant_2", "rain_plant_4", "palm_fan"), sMin = 0.9f, sMax = 1.8f },
        ["vf_mopane"] = new Role { keys = T("woodland_tree", "broadleaf_b", "thorn_acacia", "woodland_tree"), sMin = 0.65f, sMax = 1.1f,
            paints = new[] { Pc(LeafOlive) } },
        ["vf_mopane_shrub"] = new Role { keys = T("bush_medium_1", "bush_medium_3", "bush_big_2"), sMin = 0.8f, sMax = 1.3f },
        ["vf_lodge"] = new Role { keys = T("rondavel"), sMin = 0.9f, sMax = 1.1f, randomYaw = true },
        ["vf_town_shop"] = new Role { keys = T("trading_store", "brick_shop"), sMin = 1f, sMax = 1f, randomYaw = false },
        // Savanna
        ["savanna_acacia"] = new Role { keys = T("acacia", "thorn_acacia", "acacia", "thorn_acacia"), sMin = 0.8f, sMax = 1.25f },
        // Mbare
        ["mbare_flamboyant"] = new Role { keys = T("flamboyant_c"), sMin = 0.95f, sMax = 1.2f },   // B09: flame-red jacaranda-form crown (broadleaf flame grade read brown)
        ["mbare_yard_tree"] = new Role { keys = T("broadleaf_a", "woodland_tree", "broadleaf_b", "woodland_tree"), sMin = 0.7f, sMax = 1.0f },   // B09: no 32k jacaranda in yards
        ["mbare_jac_filler"] = new Role { keys = T("jac_filler_a", "jac_filler_b"), sMin = 0.8f, sMax = 1.15f },
        ["mbare_house"] = new Role { keys = T("tin_house", "tin_house", "plaster_house"), sMin = 0.95f, sMax = 1.05f, randomYaw = false, yawJitter = 4f,
            paints = new[] { Pc(Palette.Mbare.PlasterOchre), Pc(Palette.Mbare.PlasterMint), Pc(Palette.Mbare.PlasterTerracotta) } },
        ["mbare_shop"] = new Role { keys = T("brick_shop", "trading_store"), sMin = 1f, sMax = 1f, randomYaw = false },
        ["mbare_flats"] = new Role { keys = T("panel_flats", "flats_brick", "flats_jade"), sMin = 1f, sMax = 1f, randomYaw = false,
            paints = new[] { Pc(new Color(1f, 0.93f, 0.80f)), Pc(new Color(0.93f, 1f, 0.92f)), Pc(Color.white) } },
    };

    // First imported key of the role, rotated by `index` so neighbours differ. null = nothing imported (use the primitive).
    public static string KeyFor(string role, int index)
    {
        if (!Roles.TryGetValue(role, out var r)) return null;
        for (int k = 0; k < r.keys.Length; k++)
        {
            string key = r.keys[((index + k) % r.keys.Length + r.keys.Length) % r.keys.Length];
            if (SceneryAssets.Available(key)) return key;
        }
        return null;
    }

    public static bool Any(string role) => KeyFor(role, 0) != null;

    // Places one member of `role` at pos. yawDeg is used for buildings (front = +Z faces the street); trees get a random
    // yaw. Returns the placed root or null (caller keeps its primitive fallback). scaleCap limits the jittered scale
    // (e.g. canopy spare beyond the keep-out, as AcaciaAny does).
    public static GameObject Place(string role, Vector3 pos, float yawDeg, System.Random rng, int index, Transform parent, float scaleCap = 99f)
    {
        string key = KeyFor(role, index);
        if (key == null) return null;
        var r = Roles[role];
        float s = Mathf.Min(scaleCap, r.sMin + (float)rng.NextDouble() * (r.sMax - r.sMin));
        float yaw = r.randomYaw ? (float)rng.NextDouble() * 360f : yawDeg + ((float)rng.NextDouble() * 2f - 1f) * r.yawJitter;
        Color[] paints = r.paints != null && r.paints.Length > 0 ? r.paints[((index % r.paints.Length) + r.paints.Length) % r.paints.Length] : null;
        var go = SceneryAssets.Place(key, pos, yaw, s, parent, paints);
        if (go) go.name = key + " (" + role + ")";
        return go;
    }

    // Build-log line: which roles resolve to models in this project right now.
    public static string Report()
    {
        return "realism roles: " + string.Join(", ", Roles.Keys.Select(k =>
        {
            var have = Roles[k].keys.Distinct().Where(SceneryAssets.Available).ToArray();
            return $"{k} {have.Length}/{Roles[k].keys.Distinct().Count()}";
        }));
    }
}
