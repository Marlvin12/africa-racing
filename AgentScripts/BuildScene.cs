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
        return a + "\n" + b;
    }

    static void BeginTrack(string folder)
    {
        log.Clear(); liteLogged = false;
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

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---------- track geometry ----------
        var center = SampleTrack(out var tangents, out float length);
        log.AppendLine($"track length {length:F0} m, {center.Count} samples");

        var matRoad    = Mat("Road",    Palette.Road, Tex("RoadTex", 64, 64, (x, y) => Noise(x, y, Palette.Road, 0.12f, 6f, true)), new Vector2(1, 1), 0.15f);
        var matSavanna = Mat("Savanna", Palette.Savanna, Tex("SavannaTex", 128, 128, (x, y) => Noise(x, y, Palette.Savanna, 0.14f, 10f, false)), new Vector2(120, 120), 0.05f);
        var matCurb    = Mat("Curb",    Color.white, Tex("CurbTex", 2, 2, (x, y) => y == 0 ? Palette.Road : Palette.CarSecondary, point: true), Vector2.one, 0.2f);
        var matBarrier = Mat("Barrier", Color.white, Tex("BarrierTex", 2, 2, (x, y) => y == 0 ? Palette.Accent : Palette.Shadow, point: true), Vector2.one, 0.25f);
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

        // Road
        var road = Ribbon("Road", center, tangents, -RoadWidth / 2, RoadWidth / 2, 0.03f, 0.03f, RoadWidth, matRoad, trackRoot, true);
        var rs = road.AddComponent<Surface>(); rs.grip = 1f; rs.topSpeedFactor = 1f;

        // Curbs both sides (striped every 4 m)
        foreach (int side in new[] { -1, 1 })
        {
            float a = side * RoadWidth / 2, b = side * (RoadWidth / 2 + CurbWidth);
            var curb = Ribbon(side < 0 ? "Curb L" : "Curb R", center, tangents, Mathf.Min(a, b), Mathf.Max(a, b), 0.06f, 0.06f, 8f, matCurb, trackRoot, true);
            var cs = curb.AddComponent<Surface>(); cs.grip = 0.9f; cs.topSpeedFactor = 0.95f; cs.kicksDust = false;
        }

        // Barriers (striped walls) beyond the run-off
        foreach (int side in new[] { -1, 1 })
            Wall(side < 0 ? "Barrier L" : "Barrier R", center, tangents, side * (RoadWidth / 2 + CurbWidth + RunOff), 1.1f, 0.6f, matBarrier, trackRoot);

        // ---------- checkpoints ----------
        var cps = new List<Checkpoint>();
        var cpRoot = new GameObject("Checkpoints").transform;
        for (int k = 0; k < CheckpointCount; k++)
        {
            int i = k * center.Count / CheckpointCount;
            float gh = RoadWidth / 2 + CurbWidth + 1.2f;
            cps.Add(Gate(k, center[i], tangents[i], k == 0 ? matChecker : matBanner, matPole, cpRoot, gh, gh, RoadWidth + 2 * (CurbWidth + RunOff), 0f, false));
        }
        // Start line painted across the road
        {
            var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            line.name = "Start Line";
            Object.DestroyImmediate(line.GetComponent<Collider>());
            line.transform.SetParent(cpRoot);
            line.transform.SetPositionAndRotation(center[0] + Vector3.up * 0.04f, Quaternion.LookRotation(tangents[0]));
            line.transform.localScale = new Vector3(RoadWidth, 0.02f, 1.2f);
            line.GetComponent<Renderer>().sharedMaterial = matChecker;
        }

        // ---------- scenery ----------
        var scenery = new GameObject("Scenery").transform;
        var rng = new System.Random(1957);
        float keepOut = RoadWidth / 2 + CurbWidth + RunOff + 6f;
        int trees = 0, rocks = 0;
        for (int tries = 0; tries < 4000 && (trees < 70 || rocks < 30); tries++)
        {
            var p = new Vector3((float)(rng.NextDouble() * 900 - 450), 0, (float)(rng.NextDouble() * 900 - 450));
            if (MinDist(p, center) < keepOut) continue;
            if (trees < 70) { Acacia(p, rng, matBark, matLeaf, scenery); trees++; }
            else { Kopje(p, rng, matRock, scenery); rocks++; }
        }
        // Termite mounds and rocks near the run-off for speed reference
        for (int i = 0; i < center.Count; i += 23)
        {
            int side = (i / 23) % 2 == 0 ? 1 : -1;
            Vector3 right = Vector3.Cross(Vector3.up, tangents[i]).normalized;
            var p = center[i] + right * side * (keepOut + 3f + (float)rng.NextDouble() * 8f);
            if (MinDist(p, center) < keepOut) continue;
            if (i % 2 == 0) Acacia(p, rng, matBark, matLeaf, scenery); else Kopje(p, rng, matRock, scenery);
        }
        // Distant ranges in the haze
        for (int i = 0; i < 26; i++)
        {
            float ang = i / 26f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.2f;
            float r = 780f + (float)rng.NextDouble() * 120f;
            var m = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(m.GetComponent<Collider>());
            m.name = "Mountain"; m.transform.SetParent(scenery);
            m.transform.position = new Vector3(Mathf.Cos(ang) * r, -20f, Mathf.Sin(ang) * r);
            m.transform.localScale = new Vector3(160 + (float)rng.NextDouble() * 160, 60 + (float)rng.NextDouble() * 90, 120);
            m.transform.rotation = Quaternion.Euler(0, -ang * Mathf.Rad2Deg, 0);
            m.GetComponent<Renderer>().sharedMaterial = matMount;
            m.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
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
                car = BuildCar(pos, fwd, true, Palette.CarPrimary, "Player Car (Porsche 992 GT3 R)");
                var me = AIDriverProfile.PlayerBrain();
                var pr = car.gameObject.AddComponent<Racer>(); pr.driverName = me.driverName; pr.isPlayer = true;
                pr.number = me.number; pr.code = me.code; pr.team = me.team;
                racers.Add(pr);
                allCars.Add(car);
                continue;
            }
            var prof = roster[ai];
            var aiCar = BuildCar(pos, fwd, false, prof.paint, $"AI Car #{prof.number} {prof.code} ({prof.team})");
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
        var trackCfg = EnsureTrackConfig(TrackConfigPath, "savanna", "Savanna Circuit", "SavannaCircuit", Mathf.Ceil(length * 3 / 24f / 5f) * 5f, length); // par: ~24 m/s average + margin
        SetupRace(car, cps, racers, allCars, trackPath, trackCfg, PostProfile(), 1400f);

        EditorSceneManager.SaveScene(scene, ScenePath);
        EnsureBuildScenes(ScenePath);
        AssetDatabase.SaveAssets();
        log.AppendLine("saved " + ScenePath);
        return log.ToString();
    }

    // Volume, cameras, race manager, HUD, audio, quality: shared by every track.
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
        camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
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
        fx.car = car; fx.loop = loop;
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

    // poleL/poleR: pole distance left/right of the centreline; the trigger spans trigWidth centred at trigCx (+ = right).
    static Checkpoint Gate(int index, Vector3 pos, Vector3 tan, Material banner, Material pole, Transform parent,
                           float poleL, float poleR, float trigWidth, float trigCx, bool noPoleColliders)
    {
        var root = new GameObject(index == 0 ? "Checkpoint 0 (Start-Finish)" : $"Checkpoint {index}");
        root.transform.SetParent(parent);
        root.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(tan));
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

    // isPlayer: the player's car (camera, audio and HUD hook onto it elsewhere).
    // paint: body colour for the "Carpaint" material slots (null keeps the model's own).
    static CarController BuildCar(Vector3 pos, Vector3 fwd, bool isPlayer, Color? paint, string name)
    {
        var cfg = carCfg ? carCfg : EnsureVehicleConfig();
        var prefab = cfg.modelPrefab ? cfg.modelPrefab : AssetDatabase.LoadAssetAtPath<GameObject>(CarModel);
        if (!prefab) throw new System.Exception("Car model not imported: " + CarModel);

        var root = new GameObject(name);

        var body = new GameObject("Body").transform;
        body.SetParent(root.transform, false);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.transform.SetParent(body, false);
        // Unpack so the wheel nodes can be re-parented onto hub pivots
        PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        // Hide the motion-blur rim duplicates
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("RIM_BLUR_")) t.gameObject.SetActive(false);

        Transform Find(string n) => model.GetComponentsInChildren<Transform>(true).First(t => t.name == n);
        Bounds B(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>(false);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        // Orient: front wheels toward +Z
        Vector3 lf = B(Find("WHEEL_LF")).center, lr = B(Find("WHEEL_LR")).center;
        Vector3 axis = lf - lr; axis.y = 0;
        model.transform.rotation = Quaternion.FromToRotation(axis.normalized, Vector3.forward) * model.transform.rotation;
        // Scale to a real GT3 R length (4.62 m)
        var all = B(model.transform);
        float scale = 4.62f / all.size.z;
        model.transform.localScale *= scale;
        all = B(model.transform);
        // Centre on the root, bottom at y = 0
        model.transform.position += new Vector3(-all.center.x, -all.min.y, -all.center.z);
        all = B(model.transform);
        if (isPlayer) log.AppendLine($"car bounds {all.size.x:F2} x {all.size.y:F2} x {all.size.z:F2} m (scale {scale:F4})");

        // Wheel pivots at each hub
        string[] ids = { "LF", "RF", "LR", "RR" };
        var pivots = new Transform[4];
        var hubs = new Vector3[4];
        float radius = 0.35f;
        for (int i = 0; i < 4; i++)
        {
            var wheel = Find("WHEEL_" + ids[i]);
            var wb = B(wheel);
            radius = wb.extents.y;
            var pivot = new GameObject("Wheel Pivot " + ids[i]).transform;
            pivot.SetParent(root.transform, false);
            pivot.position = wb.center; pivot.rotation = root.transform.rotation;
            wheel.SetParent(pivot, true);
            pivots[i] = pivot; hubs[i] = wb.center;
        }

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
            wc.radius = radius;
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

        if (paint.HasValue) root.AddComponent<CarPaint>().color = paint.Value;

        root.transform.SetPositionAndRotation(pos + Vector3.up * 0.1f, Quaternion.LookRotation(fwd));
        return car;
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
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name };
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) t.SetPixel(x, y, f(x, y));
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = point ? FilterMode.Point : FilterMode.Bilinear;
        t.Apply(true);
        string path = $"{gen}/{name}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(t, path);
        return t;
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
        return go;
    }

    static GameObject Box(string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, bool shadows = true)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name; Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent); g.transform.SetPositionAndRotation(pos, rot); g.transform.localScale = scale;
        var r = g.GetComponent<Renderer>(); r.sharedMaterial = mat;
        if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
        return g;
    }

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
        float WallFace(int i, int side) => hw[i] + curb[i] + (side < 0 ? runL[i] : runR[i]);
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
                int inside = cr > 0 ? -1 : 1;   // cross.y > 0 = turning left (left side is inside)
                float m = 1f / kap - (WallFace(i, inside) + Thick(i, inside));
                if (m < worstFold) worstFold = m;
                if (m < 0.5f) folds++;
            }
            log.AppendLine($"inside-wall fold check: {folds} samples with < 0.5 m to the local centre of curvature (worst margin {worstFold:F1} m)");
        }

        // ---------- materials (§2.5; nothing is gray) ----------
        Color ash = Palette.Mbare.Asphalt;
        var matRoad   = Mat("MbRoad", ash, Tex("MbRoadTex", 64, 64, (x, y) => Noise(x, y, ash, 0.10f, 6f, true)), Vector2.one, 0.18f);
        Color runC = Color.Lerp(ash, Palette.Mbare.AsphaltPatch, 0.35f);
        var matRunOff = Mat("MbRunOff", runC, Tex("MbRunOffTex", 64, 64, (x, y) => Noise(x, y, runC, 0.12f, 5f, false)), Vector2.one, 0.12f);
        var matVerge  = Mat("MbVerge", Palette.Mbare.Earth, Tex("MbVergeTex", 64, 64, (x, y) => Noise(x, y, Palette.Mbare.Earth, 0.16f, 4f, false)), Vector2.one, 0.04f);
        var groundTex = Tex("MbGroundTex", 128, 128, (x, y) =>
        {
            float g = Mathf.PerlinNoise(x / 22f + 11.3f, y / 22f + 4.1f);
            Color b = Color.Lerp(Palette.Mbare.Earth, Palette.Mbare.EarthGreyBrown, Mathf.SmoothStep(0f, 1f, (g - 0.45f) * 3f));
            return Noise(x, y, b, 0.12f, 7f, false);
        });
        var matGround = Mat("MbGround", Color.white, groundTex, new Vector2(60, 60), 0.03f);
        var matCurb   = Mat("MbCurb", Color.white, Tex("MbCurbTex", 2, 2, (x, y) => y == 0 ? Palette.Mbare.CurbRed : Palette.Mbare.LanePaint, point: true), Vector2.one, 0.2f);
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

        // ---------- road, curbs, run-off / verge (§2.3 surfaces) ----------
        var road = RibbonV("Road", center, tangents, 0, n, i => -hw[i], i => hw[i], 0.03f, 12f, matRoad, trackRoot, true);
        { var r = road.AddComponent<Surface>(); r.grip = 1f; r.topSpeedFactor = 1f; r.extraDrag = 0f; r.kicksDust = false; }
        foreach (int side in new[] { -1, 1 })
        {
            string sn = side < 0 ? "L" : "R";
            var cg = side < 0
                ? RibbonV("Curb L", center, tangents, 0, n, i => -(hw[i] + curb[i]), i => -hw[i], 0.06f, 2f, matCurb, trackRoot, true)
                : RibbonV("Curb R", center, tangents, 0, n, i => hw[i], i => hw[i] + curb[i], 0.06f, 2f, matCurb, trackRoot, true);
            { var c = cg.AddComponent<Surface>(); c.grip = 0.92f; c.topSpeedFactor = 0.97f; c.kicksDust = false; }
            int ri = 0;
            foreach (var run in Runs(n, i => (int)MbSectors[sector[i]].run))
            {
                bool verge = MbSectors[sector[run.start]].run == MbRun.Verge;
                System.Func<int, float> a = i => side * (hw[i] + curb[i]);
                System.Func<int, float> b = i => side * WallFace(i, side);
                var go = side < 0
                    ? RibbonV($"{(verge ? "Verge" : "RunOff")} {sn}{ri}", center, tangents, run.start, run.count, b, a, 0.04f, 8f, verge ? matVerge : matRunOff, trackRoot, true)
                    : RibbonV($"{(verge ? "Verge" : "RunOff")} {sn}{ri}", center, tangents, run.start, run.count, a, b, 0.04f, 8f, verge ? matVerge : matRunOff, trackRoot, true);
                var su = go.AddComponent<Surface>();
                if (verge) { su.grip = 0.70f; su.topSpeedFactor = 0.75f; su.extraDrag = 0.4f; su.kicksDust = true; }
                else { su.grip = 0.95f; su.topSpeedFactor = 1f; su.extraDrag = 0f; su.kicksDust = false; }
                ri++;
            }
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
                wallStats[type] = (wallStats.TryGetValue(type, out var acc) ? acc : 0f) + run.count * 2f;
                wi++;
            }
        }
        log.AppendLine("walls: " + string.Join(", ", wallStats.Select(kv => $"{kv.Key} {kv.Value:F0} m")));

        // ---------- road markings (§2.3): edge lines, faded centre dashes, zebra, manholes, patches ----------
        var marks = new GameObject("Road Markings").transform;
        RibbonV("Edge Line L", center, tangents, 0, n, i => -(hw[i] - 0.3f), i => -(hw[i] - 0.5f), 0.042f, 4f, matLine, marks, false);
        RibbonV("Edge Line R", center, tangents, 0, n, i => hw[i] - 0.5f, i => hw[i] - 0.3f, 0.042f, 4f, matLine, marks, false);
        {
            var verts = new List<Vector3>(); var tris = new List<int>();
            for (int i = 0; i < n; i++)
            {
                float s0 = arc[i] - MbStartArc; if (s0 < 0) s0 += L;
                if (s0 < 20f || (s0 % 9f) >= 3f) continue;       // 3 m dash / 6 m gap; none on the grid box
                int j = (i + 1) % n;
                Vector3 ri = Vector3.Cross(Vector3.up, tangents[i]).normalized, rj = Vector3.Cross(Vector3.up, tangents[j]).normalized;
                int b = verts.Count;
                verts.Add(center[i] - ri * 0.075f + Vector3.up * 0.042f); verts.Add(center[i] + ri * 0.075f + Vector3.up * 0.042f);
                verts.Add(center[j] - rj * 0.075f + Vector3.up * 0.042f); verts.Add(center[j] + rj * 0.075f + Vector3.up * 0.042f);
                tris.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
            var mesh = new Mesh { name = "CentreDashes", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Centre Dashes"); go.transform.SetParent(marks);
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, "MbCentreDashes");
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = matDash; mr.shadowCastingMode = ShadowCastingMode.Off;
        }
        int IndexAtArc(float s) { int best = 0; float bd = float.MaxValue; for (int i = 0; i < n; i++) { float d = Mathf.Abs(arc[i] - s); d = Mathf.Min(d, L - d); if (d < bd) { bd = d; best = i; } } return best; }
        {
            int zi = IndexAtArc(1185f);
            Vector3 t = tangents[zi], r = Vector3.Cross(Vector3.up, t).normalized;
            var rot = Quaternion.LookRotation(t);
            int stripes = Mathf.FloorToInt((hw[zi] * 2f - 1f) / 1f);
            for (int k = 0; k < stripes; k++)
            {
                float lat = -hw[zi] + 0.75f + k * 1f;
                Box("Zebra", marks, center[zi] + r * lat + Vector3.up * 0.045f, rot, new Vector3(0.5f, 0.01f, 3f), matLine, false);
            }
            log.AppendLine($"zebra crossing at arc {arc[zi]:F0}: {stripes} stripes");
        }
        {
            var rng = new System.Random(1907);   // Harari township, 1907
            int holes = 0, patches = 0;
            for (float s = 40f; s < L; s += 60f + (float)rng.NextDouble() * 30f)
            {
                int i = IndexAtArc(WrapL(MbStartArc + s, L));
                Vector3 r = Vector3.Cross(Vector3.up, tangents[i]).normalized;
                float lat = ((float)rng.NextDouble() * 2f - 1f) * (hw[i] - 1.5f);
                var m = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                m.name = "Manhole"; Object.DestroyImmediate(m.GetComponent<Collider>());
                m.transform.SetParent(marks); m.transform.position = center[i] + r * lat + Vector3.up * 0.04f;
                m.transform.localScale = new Vector3(0.7f, 0.006f, 0.7f);
                m.GetComponent<Renderer>().sharedMaterial = matManhole; m.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                holes++;
                if (rng.NextDouble() < 0.5)
                {
                    int pi = IndexAtArc(WrapL(MbStartArc + s + 25f, L));
                    Vector3 pr = Vector3.Cross(Vector3.up, tangents[pi]).normalized;
                    float sz = 2f + (float)rng.NextDouble() * 2f;
                    float pl = ((float)rng.NextDouble() * 2f - 1f) * (hw[pi] - sz * 0.5f - 0.6f);
                    Box("Repair Patch", marks, center[pi] + pr * pl + Vector3.up * 0.035f, Quaternion.LookRotation(tangents[pi]) * Quaternion.Euler(0, (float)rng.NextDouble() * 20f - 10f, 0),
                        new Vector3(sz, 0.01f, sz * (0.8f + (float)rng.NextDouble() * 0.6f)), matPatch, false);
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
            Box("Start Line", cpRoot, center[0] + Vector3.up * 0.045f, rot, new Vector3(hw[0] * 2f, 0.01f, 1.2f), matChecker, false);
            float pl = WallFace(0, -1) + MbWallThick + 2.2f, pr = WallFace(0, 1) + MbWallThick + 2.2f;
            Vector3 g0 = center[0] + tangents[0] * 3f;
            var gantry = new GameObject("Start Gantry").transform; gantry.SetParent(cpRoot);
            Box("Gantry Post L", gantry, g0 - r * pl + Vector3.up * 4.25f, rot, new Vector3(0.8f, 8.5f, 0.8f), matGantry);
            Box("Gantry Post R", gantry, g0 + r * pr + Vector3.up * 4.25f, rot, new Vector3(0.8f, 8.5f, 0.8f), matGantry);
            Box("Gantry Beam", gantry, g0 + r * (pr - pl) / 2f + Vector3.up * 8.2f, rot, new Vector3(pl + pr + 0.8f, 0.9f, 0.9f), matGantry);
            for (int k = 0; k < 5; k++)
                Box($"Start Light {k + 1}", gantry, g0 + r * ((k - 2) * 1.3f) + Vector3.up * 7.3f - tangents[0] * 0.3f, rot, new Vector3(0.8f, 0.8f, 0.5f), matPod, false);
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
        for (int slot = 0; slot < 6; slot++)
        {
            Vector3 sp = new Vector3(slots[slot].x, 0, slots[slot].y);
            float d = trackPath.Project(sp);
            Vector3 fwd = trackPath.TangentAt(d);
            Vector3 pos = trackPath.PointAt(d) + trackPath.RightAt(d) * Vector3.Dot(sp - trackPath.PointAt(d), trackPath.RightAt(d));
            // white L-mark: bar across the front of the box + a short leg back along the outer side
            var rot = Quaternion.LookRotation(fwd); Vector3 rr = trackPath.RightAt(d);
            float outer = Mathf.Sign(Vector3.Dot(sp - trackPath.PointAt(d), rr));
            Box("Grid Mark", gridMarks, pos + fwd * 3.0f + Vector3.up * 0.045f, rot, new Vector3(2.4f, 0.01f, 0.25f), matLine, false);
            Box("Grid Mark", gridMarks, pos + fwd * 2.1f + rr * outer * 1.2f + Vector3.up * 0.045f, rot, new Vector3(0.25f, 0.01f, 1.8f), matLine, false);
            if (slot == playerSlot)
            {
                car = BuildCar(pos, fwd, true, Palette.CarPrimary, "Player Car (Porsche 992 GT3 R)");
                var me = AIDriverProfile.PlayerBrain();
                var pr = car.gameObject.AddComponent<Racer>(); pr.driverName = me.driverName; pr.isPlayer = true;
                pr.number = me.number; pr.code = me.code; pr.team = me.team;
                racers.Add(pr); allCars.Add(car);
                continue;
            }
            var prof = roster[ai];
            var aiCar = BuildCar(pos, fwd, false, prof.paint, $"AI Car #{prof.number} {prof.code} ({prof.team})");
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
            var back = new GameObject("Backdrop").transform;
            var rng = new System.Random(1890);
            int towers = 0;
            for (int k = 0; k < 26; k++)
            {
                float x = -480f + k * 28f + (float)rng.NextDouble() * 14f;
                float z = 660f + (float)rng.NextDouble() * 110f;
                bool tall = k % 4 == 1 || k == 13;
                float h = tall ? 70f + (float)rng.NextDouble() * 55f : 22f + (float)rng.NextDouble() * 32f;
                float w = 16f + (float)rng.NextDouble() * 22f, dd = 14f + (float)rng.NextDouble() * 18f;
                Box("CBD Tower", back, new Vector3(x, h / 2f, z), Quaternion.Euler(0, (float)rng.NextDouble() * 20f - 10f, 0), new Vector3(w, h, dd), tall ? matSky : matSky2, false);
                towers++;
            }
            // Harare Kopje: a low granite hill with balancing boulders, off to the north-west
            Vector3 kc = new Vector3(-640f, 0f, 560f);
            var hill = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hill.name = "Kopje Hill"; Object.DestroyImmediate(hill.GetComponent<Collider>());
            hill.transform.SetParent(back); hill.transform.position = kc + Vector3.down * 12f; hill.transform.localScale = new Vector3(300f, 95f, 200f);
            hill.GetComponent<Renderer>().sharedMaterial = matHill; hill.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Vector3[] boulders = { new Vector3(-20, 38, 0), new Vector3(8, 52, 6), new Vector3(-6, 68, 2), new Vector3(30, 36, -10), new Vector3(-50, 28, 8) };
            float[] bs = { 30f, 24f, 16f, 20f, 18f };
            for (int k = 0; k < boulders.Length; k++)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                b.name = "Kopje Boulder"; Object.DestroyImmediate(b.GetComponent<Collider>());
                b.transform.SetParent(back); b.transform.position = kc + boulders[k];
                b.transform.localScale = new Vector3(bs[k] * 1.3f, bs[k] * 0.75f, bs[k]);
                b.transform.rotation = Quaternion.Euler(0, k * 37f, k * 5f);
                b.GetComponent<Renderer>().sharedMaterial = k == 3 ? matLichen : matKopje;
                b.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            log.AppendLine($"backdrop: {towers} CBD towers at z 660-770, kopje at ({kc.x:F0},{kc.z:F0})");
        }

        // ---------- lighting (§2.6), race ----------
        MbLighting();
        var trackCfg = EnsureTrackConfig(MbConfigPath, "mbare", "Mbare Street Circuit", "MbareStreet", Mathf.Ceil(L * 3 / 22f / 5f) * 5f, L);
        SetupRace(car, cps, racers, allCars, trackPath, trackCfg, MbPost(), 1800f);
        log.AppendLine($"TrackConfig {MbConfigPath}: aiPace {trackCfg.aiPace}, laps {trackCfg.laps}, par {trackCfg.parSeconds}");

        EditorSceneManager.SaveScene(scene, MbScenePath);
        EnsureBuildScenes(MbScenePath);
        AssetDatabase.SaveAssets();
        log.AppendLine("saved " + MbScenePath);
        return log.ToString();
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
}
