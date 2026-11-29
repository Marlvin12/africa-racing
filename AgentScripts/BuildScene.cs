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

    public static string ImportTmp()
    {
        if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) return "TMP Essentials already present";
        string p = Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage");
        AssetDatabase.ImportPackage(p, false);
        return "TMP Essentials import started from " + p;
    }

    public static string All()
    {
        log.Clear(); liteLogged = false;
        barrierPm = null; carBodyPm = null;
        carCfg = EnsureVehicleConfig();
        Directory.CreateDirectory(Gen);
        Directory.CreateDirectory(Gen + "/Materials");
        Directory.CreateDirectory(Gen + "/Meshes");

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
            cps.Add(Gate(k, center[i], tangents[i], k == 0 ? matChecker : matBanner, matPole, cpRoot));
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

        // ---------- lighting, sky, post ----------
        Lighting();
        var volume = new GameObject("Global Volume").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = PostProfile();

        // ---------- camera ----------
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.farClipPlane = 1400f; cam.nearClipPlane = 0.2f;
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
            var l = v.Lens; l.FieldOfView = fov; l.FarClipPlane = 1400f; l.NearClipPlane = near; v.Lens = l;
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
        var trackCfg = EnsureTrackConfig(Mathf.Ceil(length * 3 / 24f / 5f) * 5f, length); // par: ~24 m/s average + margin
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

        EditorSceneManager.SaveScene(scene, ScenePath);
        EnsureBuildScenes(ScenePath);
        AssetDatabase.SaveAssets();
        log.AppendLine("saved " + ScenePath);
        return log.ToString();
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
        string path = Gen + "/Barrier.physicMaterial";
        AssetDatabase.DeleteAsset(path);
        barrierPm = new PhysicsMaterial("Barrier") { dynamicFriction = 0f, staticFriction = 0f, bounciness = 0.15f,
            frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Average };
        AssetDatabase.CreateAsset(barrierPm, path);
        return barrierPm;
    }

    static Checkpoint Gate(int index, Vector3 pos, Vector3 tan, Material banner, Material pole, Transform parent)
    {
        var root = new GameObject(index == 0 ? "Checkpoint 0 (Start-Finish)" : $"Checkpoint {index}");
        root.transform.SetParent(parent);
        root.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(tan));
        float half = RoadWidth / 2 + CurbWidth + 1.2f;
        foreach (int s in new[] { -1, 1 })
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            p.name = "Pole"; p.transform.SetParent(root.transform, false);
            p.transform.localPosition = new Vector3(s * half, 3.2f, 0); p.transform.localScale = new Vector3(0.5f, 3.2f, 0.5f);
            p.GetComponent<Renderer>().sharedMaterial = pole;
        }
        var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        b.name = "Banner"; Object.DestroyImmediate(b.GetComponent<Collider>());
        b.transform.SetParent(root.transform, false);
        b.transform.localPosition = new Vector3(0, 6.0f, 0); b.transform.localScale = new Vector3(half * 2 + 0.6f, 1.1f, 0.3f);
        b.GetComponent<Renderer>().sharedMaterial = banner;
        var trig = root.AddComponent<BoxCollider>();
        trig.isTrigger = true; trig.center = new Vector3(0, 2.5f, 0); trig.size = new Vector3(RoadWidth + 2 * (CurbWidth + RunOff), 5f, 3f);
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
        AssetDatabase.DeleteAsset(Gen + "/CarBody.physicMaterial");
        carBodyPm = new PhysicsMaterial("CarBody") { dynamicFriction = 0.2f, staticFriction = 0.2f, bounciness = 0.1f, frictionCombine = PhysicsMaterialCombine.Minimum };
        AssetDatabase.CreateAsset(carBodyPm, Gen + "/CarBody.physicMaterial");
        return carBodyPm;
    }

    static VehicleConfig carCfg;

    // The GT3R tuning asset. Created with VehicleConfig's defaults (today's behaviour) only when missing, so
    // tuning done on the asset survives scene rebuilds.
    // Creates Savanna.asset only if missing (later tuning on the asset survives rebuilds); length is refreshed.
    public static TrackConfig EnsureTrackConfig(float par, float length)
    {
        var cfg = AssetDatabase.LoadAssetAtPath<TrackConfig>(TrackConfigPath);
        if (!cfg)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(TrackConfigPath));
            cfg = ScriptableObject.CreateInstance<TrackConfig>();
            cfg.trackId = "savanna"; cfg.displayName = "Savanna Circuit"; cfg.sceneName = "SavannaCircuit";
            cfg.laps = 3; cfg.gridSize = 6; cfg.parSeconds = par;
            AssetDatabase.CreateAsset(cfg, TrackConfigPath);
            log.AppendLine("created " + TrackConfigPath);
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
        string path = Gen + "/SavannaPost.asset";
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
        string path = $"{Gen}/Materials/{name}.mat";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Mesh SaveMesh(Mesh mesh, string name)
    {
        string path = $"{Gen}/Meshes/{name}.asset";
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
        string path = $"{Gen}/{name}.asset";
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
}
