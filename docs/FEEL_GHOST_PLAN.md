# D4 camera and speed feel · D5 Time Trial ghost and 10-second rewind

Prep for a builder agent. Nothing here has run in Unity. Everything is staged in `AgentScripts/Staging/Feel/`, and the staged code compiles against the current game scripts with the patches applied (§7). Sources: RESEARCH_RACING_POLISH #2, #3, #4, #7 and quick wins 1, 2 and 9; GAME_DESIGN_PLAN §4.2, §5 and §6.4; craft-game-floors `camera-rigs.md` and `game-feel.md`; urp-postprocessing; Cinemachine 3.1.8 source (`Library/PackageCache/com.unity.cinemachine@f2cd014d716e/Runtime`).

## 1. Files

| Staged file | Goes to | What it is |
|---|---|---|
| `Runtime/Camera/CameraFeelProfile.cs` | `Assets/SunscarRun/Scripts/Cameras/` | A ScriptableObject that holds every D4 tunable (speed curves, lead, roll, shake, impulses, wall guard, blur, speed lines). It also defines the PlayerPrefs keys `sunscar.camShake`, `sunscar.camFov` and `sunscar.speedFx`. |
| `Runtime/Camera/ChaseCamFeel.cs` | same | A `CinemachineExtension` on the Chase Cam. It drives distance, height, FOV, look-into-corner, roll, shake, landing and curb impulses, and the wall guard. |
| `Runtime/Camera/CameraSpeedNoise.cs` | same | Speed shake for the hood view (×1) and the cockpit view (×0.5). |
| `Runtime/Camera/SpeedBlurVolume.cs` | same | URP Motion Blur. A volume weight gates it by speed. |
| `Runtime/Camera/SpeedLines.cs` | same | Speed-line particles parented to the camera (GDP §6.4). None exist yet; FX/ has none. |
| `Runtime/Ghost/GhostData.cs` | `Assets/SunscarRun/Scripts/Ghost/` | `GhostSample` and `GhostFile`, the binary format and its IO. |
| `Runtime/Ghost/GhostRecorder.cs` | same | Records at 20 Hz and saves the best lap. |
| `Runtime/Ghost/GhostPlayer.cs` | same | The translucent clone, G toggle, and the gap to the ghost. |
| `Runtime/Rewind/RewindSystem.cs` | `Assets/SunscarRun/Scripts/Rewind/` | A 10 s ring buffer with scrub and resume, and a uses counter. |
| `patches/*.diff` (7) | applied to the game scripts | Additive capture/restore hooks. See §4.1. |
| `Editor/FeelBuild.cs` | pasted at the end of `AgentScripts/BuildScene.cs` | Scene-builder helpers. |
| `VerifyFeel.cs` | `AgentScripts/VerifyFeel.cs` | Play-mode acceptance checks (§6). |
| `check.sh`, `refs.rsp`, `src.rsp` | stay | The compile check. Not game code. |

## 2. D4: camera and speed feel

All of it lives on the existing rig: Chase = CinemachineFollow + RotationComposer + ImpulseListener + ChaseCamFX. `CameraController.Next()`, `Set()` and `Bind()` and the `CameraTargets` layout do not change, so `Verify.Cameras` and `Verify.CameraPersist` are unaffected. `ChaseCamFeel` gets the car from the parent `CameraController` every frame, so `Bind()` needs no edit.

**Why an extension.** `ChaseCamFeel` writes `FollowOffset`, `TargetOffset`, `Lens.FieldOfView` and the Perlin gains in `PrePipelineMutateCameraStateCallback`. That runs inside the camera's own update, whenever the brain's SmartUpdate decides. So there is no LateUpdate ordering race with the brain, which has no `DefaultExecutionOrder`.

| Feature | Implementation (profile default) |
|---|---|
| Distance and height by speed | Curves by km/h: distance 6.2 → 6.6 (150) → 7.0 m (260), height 2.05 → 1.75 m. Boost adds 0.4 m. Acceleration lag is 0.06 m per m/s², capped at ±0.5 m. Smoothing 3 /s. |
| FOV | Curve 60 / 63 (116) / 72 (232), which is the old `60 + 12·s01²`. Nitro adds `VehicleConfig.nitroFov`. The checkpoint kick is 6° (×1.6 on a lap). The player offset `sunscar.camFov` is ±10°. `ChaseCamFX` is disabled at runtime and in the build; it stays on the camera because `Bind` sets its car. |
| Look into the corner | `RotationComposer.TargetOffset` (look-target local space): sideways = `clamp(yawRate·1.2 + steer·0.35·speed01, ±1.2 m)`, forward = `min(v·0.15 s, 6 m)`, time constant 0.25 s. |
| Roll | `Lens.Dutch` at the Finalize stage: `−latG·0.8°`, capped at ±2°, time constant 0.3 s. |
| Speed shake | `CinemachineBasicMultiChannelPerlin` with `Handheld_normal_mild`. Amplitude 0 below 120 km/h and 0.35 at 260. Frequency 1 → 2.2. Boost adds 0.08. While any wheel is on a collider named `*Curb*` above 40 km/h, add 0.25 and multiply frequency by 2.5. Everything is multiplied by `sunscar.camShake`, so 0 means none. |
| Landing and curb impulses | They go through the player's existing `CinemachineImpulseSource` (ImpactFX's Bump, 0.25 s). A landing needs at least 0.25 s of air and a fall faster than 2.5 m/s; force = 0.06 per m/s over that, plus 0.1, capped at 0.6. The first curb contact gives 0.12. |
| Wall guard | Custom, in `PostPipelineStageCallback(Body)`. A 0.3 m spherecast runs from a pivot 1.1 m above the car to the camera. Only colliders without an `attachedRigidbody` count. The camera pulls in at once and eases back out over 0.35 s. It never gets closer than 2.5 m; below that it rises 0.6 m per m. The RotationComposer runs after Body, so the framing is kept. |
| Motion blur | `SpeedBlurVolume`: a separate global volume ("Speed FX Volume", priority 10) with a MotionBlur-only profile. Its weight is `smoothstep(140, 260 km/h)`. Settings: CameraAndObjects, intensity 0.2, clamp 0.03, Low quality. Off on `Mobile_RPAsset`, off when `sunscar.speedFx` is 0, off while rewinding, and held at 0 for 3 frames after the car jumps more than 4 m (reset or rewind). |
| Speed lines | One ParticleSystem on the camera: a 12×7×1 box at z +14, −40 m/s, stretched (length 8), Palette.SunLight at alpha 0.18. Rate 0 below speed01 0.75, 60/s at top speed, 150/s on boost. Same gates as the blur. |

**Deoccluder decision.** This uses a custom pull-in, not `CinemachineDeoccluder` or `CinemachineDecollider`. Three reasons:
- `TagManager` has no custom layers, so cars, walls, props and checkpoints are all on Default. The Deoccluder and Decollider filter by layer or tag only, so they would pull the camera in for every AI car that passes between it and the target.
- camera-rigs.md lists a Deoccluder stack overflow in 6000.4–6000.6 and the camera flipping on slopes.
- Spherecasting for one camera with a preallocated hit array costs almost nothing.

If layers are added later (Cars, Walls), the Deoccluder becomes a drop-in alternative.

**Conflict with GAME_DESIGN_PLAN §5.** GDP §5 says "No deoccluder (open street, walls ≤ 1.1 m)". BuildScene actually builds 1.8 m Durawalls at Market Chicane, Kombi Rank and Flats / ZESA (`MbWall.Durawall`, h = 1.8), so the guard is on by default (`wallGuard`).

**Motion blur and the player car.** URP *Camera Only* rebuilds motion from depth and the camera matrices, as if every pixel were static world. The chase camera moves with the car, so the car's pixels pick up the whole camera motion and smear, worst on yaw through corners. *Camera And Objects* uses per-object motion vectors. The car moves with the camera, so its object motion is about 0 and it stays sharp while the road blurs. That is the mode staged here. `SetupSpeedFx` sets the player's renderers to `MotionVectorGenerationMode.Object`, and Rigidbody interpolation keeps their motion vectors smooth. With `blurObjects = false` it falls back to Camera Only at half intensity. The speed gate keeps it at 0 in slow corners, where yaw smear is worst. The cost is the motion-vector pass for moving renderers (the cars only). Measure it with `PerfRace`.

## 3. D5: ghost and rewind

### 3.1 Ghost

- **Recorder.** Runs in LateUpdate, order 100. It reads the car's render pose (Rigidbody interpolation) on the lap clock `RaceManager.Clock − LapStartTime`, which is the clock the official lap time uses. Each 20 Hz sample is interpolated between the two frames on either side of its nominal time, so sampling jitter does not move the path. The array is preallocated: 300 s × 20 Hz.
- **When a lap is saved.** On `LapCompleted`, a lap is a new best if it:
  - was recorded from its start,
  - was never rewound,
  - is 300 s or shorter,
  - and is faster than the stored file's lap or this session's best.

  The best lap is copied into the best buffer, written to disk, and `BestChanged` fires. The recorder runs in Time Trial only (`recordInRace`).
- **File.** `Application.persistentDataPath/ghost_{track}_{car}.bin`:
  - Header: `SSGH`, version 1, hz, flags, lap time, count, track, car, ticks.
  - Each sample is 22 bytes: position in cm as 3 × i32, rotation as smallest-three (1 + 3 × i16), steer as i8, speed as u16 in 0.1 km/h.
  - An 80 s Mbare lap is about 35 KB; Cape Town's ~110 s is about 48 KB.
  - The write goes to a temp file and is then renamed over the old one.
  - Rotation round-trip error is 0.004° at most (checked over 100k random quaternions).
- **Player.**
  - **Clone.** On Start it builds a stripped copy of the player car: MeshFilter and MeshRenderer only, parts over 0.25 m, skipping particles and `CameraTargets`. If every mesh is readable it combines them into one mesh (one draw call). Otherwise it makes one renderer per part, sharing the meshes; glTF-imported meshes may not be readable in a player build.
  - **Look and pose.** URP Unlit, transparent, ZWrite on, in Palette.CarPrimary at alpha 0.35 (GDP §4.2). The pose is interpolated from the samples at the current lap time.
  - **Fade and toggle.** It fades out between 7 m and 2.5 m from the camera. G or gamepad D-pad left toggles it (`sunscar.ghost`, default on). It is on automatically in Time Trial and off in Circuit Race.
  - **Gap.** `DeltaSeconds` = lap time now − the ghost's time at the player's position (nearest sample, windowed, projected onto the segment). Positive means behind.
  - **Swapping.** It switches to a new best the moment one is saved.

### 3.2 Rewind

- **Capture.** `[DefaultExecutionOrder(-1000)] FixedUpdate` runs before AIDriver (−20), NitroSystem (−10) and CarController, so each frame is the state at the start of a step. The project steps at **100 Hz** (`TimeManager` 0.01 s), so 10 s is 1,000 frames. Six cars at about 400 B each is about 2.4 MB, all preallocated on the first running step.
- **Per car:**
  - Rigidbody position, rotation, velocity and angular velocity.
  - CarController steer and handbrake blend, plus Drivetrain gear, rpm, shift cut, shift age (relative to `Time.time`), flare and limiter.
  - NitroSystem tank, boost, active flag, sector bonus state and overtakes.
  - The whole LapTracker.
  - The AIDriver brain: line hint, timers, offsets, noise, mistakes and nitro roll.
  - `Racer.Progress`.
  - The four wheel-visual poses.
- **Race state.** `RaceManager` Clock, RaceTime, StuckSeconds and the three lap splits.
- **Controls.**
  - **Hold** Backspace or gamepad **East** (B / Circle). `Time.timeScale = 0`, cars are posed from the ring at 2× real time, Rigidbody interpolation is off, and the brain runs in LateUpdate with `IgnoreTimeScale` so the camera keeps damping.
  - **Release** to restore that frame: `CarController.RestorePose` and the per-system `RestoreRewind`, `Physics.SyncTransforms`, `TyreFX.BreakMarks`, PositionTracker hints reset to −1, `CinemachineCore.OnTargetObjectWarped`, and the frames after it are discarded.
  - **Tap** (under 0.2 s) to rewind 3 s.
  - Pausing during a scrub commits at that point without resuming time.
- **Uses and limits.**
  - Circuit Race allows 3 uses (`circuitRaceUses`) and Time Trial 0 (`timeTrialUses`).
  - If Time Trial uses are turned on, the RaceManager patch sets `LapRewound`, so that lap's PB and best sectors are not stored, and the recorder drops the lap.
  - The ring is **cleared when the player completes a lap or any car finishes**, so a rewind never undoes a lap line, a lap record or a finish order.
  - Rewind is off once the player has finished.
- **Known approximations.**
  - PhysX keeps WheelCollider spin internally and it cannot be set. After a restore the wheels catch up to the road within a few steps, with a brief bit of slip.
  - The AI's `System.Random` stream is not rewound, so the replayed seconds can differ, which is acceptable.
  - The race clock advances in Update, so a frame's clock can be up to one render frame off its physics step.
  - An AI lap completion inside the window fires `RacerLap` again when it is re-driven.

### 3.3 Key bindings (checked against every reader)

| Input | Used by now | D4/D5 |
|---|---|---|
| W/A/S/D, arrows, Space, Left Shift, Q/E, M | CarController / NitroSystem | — |
| C / Select | CameraController | — |
| R / Start (when over) | RaceManager restart | — |
| F / North (Y) | RaceManager reset car | — |
| Esc / Start | pause | — |
| Enter / Space / South | start, pause menu | — |
| **G / D-pad left** | free in a race (D-pad up/down only while paused) | ghost toggle |
| **Backspace / East (B)** | free in a race (MainMenu uses them as Back, in another scene) | rewind hold |

RESEARCH quick win 7 proposes Backspace for "restart while paused". Rewind is off while paused, so the two can coexist, but pick one meaning before shipping.

### 3.4 HUD contract (the UI owner reads these; no HUD file is touched)

- `RewindSystem.Instance`:
  - `Available`, `UsesLeft`, `MaxUses`, `HintText` (cached `"REWIND  (3 LEFT)"` / `"NO REWINDS LEFT"`; the HUD adds the key glyph through KeyHintBar).
  - `Scrubbing` (static), `ScrubSeconds`, `Scrub01` (overlay bar), `PreviewClock` (timer while scrubbing).
  - Events: `Changed`, `ScrubStarted`, `Rewound(float seconds)`, `Denied` (flash).
  - Suggested overlay while scrubbing: desaturate and vignette, plus a "◀◀ 3.2 s" readout.
- `GhostPlayer`: `Enabled`, `Visible`, `Loaded`, `GhostLapTime`, `HasDelta`, `DeltaSeconds` (show as `+0.42` / `−0.31` in Palette blue and orange), and the event `Toggled(bool)` for a "GHOST ON/OFF" toast.
- `CameraFeelProfile` PlayerPrefs for Settings: `sunscar.camShake` (0–1 slider), `sunscar.camFov` (±10°), `sunscar.speedFx` (toggle). They are read every frame, so they apply live with no event needed.

## 4. Integration steps (builder, Editor owned by you)

> **D4 is integrated (11:20).** In the game now: `Scripts/Cameras/{CameraFeelProfile,ChaseCamFeel,CameraSpeedNoise,SpeedBlurVolume,SpeedLines}.cs`, `ScriptableObjects/CameraFeel.asset`, `Generated/Feel/{SpeedBlurProfile.asset,SpeedLine.mat}`, a D4-only `FeelBuild` at the end of `BuildScene.cs` (+ `FeelBuild.SpeedLineMaterial()`; `EnsureGhostMaterial`/`SetupRaceFeel` left out) and `BuildScene.AddCameraFeel` (retrofit entry). Hood/cockpit got no `CameraSpeedNoise` (kept unchanged). **D5 builder:** apply the 7 patches, copy Ghost/ + Rewind/, paste `EnsureGhostMaterial` + `SetupRaceFeel` into the BuildScene FeelBuild, un-comment `// D5 patch point: FeelBuild.SetupRaceFeel(loop);` in SetupRace, restore `&& !RewindSystem.Scrubbing` where `SpeedBlurVolume`/`SpeedLines` carry a `// D5:` comment, and replace `AgentScripts/VerifyFeel.cs` with the staged superset (keep the D4 `holdKmh` speed hold, `Clearance`, `Shot` and `Glass` entries). Never call `BuildScene.FxMaterial` from a retrofit entry: it re-creates `Generated/Materials/Dust.mat` and the open scene loses its dust material (magenta).

1. **Patch the game scripts.** From the project root, run `patch -p1 < AgentScripts/Staging/Feel/patches/<X>.diff` for each of CarController, Drivetrain, NitroSystem, LapTracker, RaceManager, AIDriver and TyreFX. Every hunk only adds lines, except two one-line guards in `RaceManager.Split` and `RecordTimeTrialLap`. If someone has edited a file since, re-apply by hand; the anchors are named in each hunk.
2. **Copy the runtime files.** Copy `Runtime/Camera/*` to `Assets/SunscarRun/Scripts/Cameras/`, `Runtime/Ghost/*` to `Scripts/Ghost/`, and `Runtime/Rewind/*` to `Scripts/Rewind/`.
3. **Add FeelBuild.** Paste `Editor/FeelBuild.cs` (drop the `#if UNITY_EDITOR` wrapper) at the end of `AgentScripts/BuildScene.cs`.
4. **Call it from SetupRace.** In `BuildScene.SetupRace`, right after `fx.car = car; fx.loop = loop;`:
   ```csharp
   var feelProf = FeelBuild.EnsureProfile();                          // ScriptableObjects/CameraFeel.asset (only if missing)
   FeelBuild.SetupCameras(vcam, hood, cockpit, loop, feelProf);       // Perlin ×3, ChaseCamFeel, CameraSpeedNoise ×2; ChaseCamFX disabled
   FeelBuild.SetupSpeedFx(cam, car, FxMaterial("SpeedLine", 1.2f), feelProf);   // Speed FX Volume + SpeedLines on Main Camera
   FeelBuild.SetupRaceFeel(loop);                                     // RewindSystem + GhostRecorder + GhostPlayer (GhostMat asset)
   ```
   The track post profiles (`PostProfile`, `MbPost`, `VfPost`, `CtPost`) are **not** changed; the blur lives on its own volume.
5. **Rebuild the four tracks.** Run `BuildScene.All`, or the per-track entries. The menu scene is unaffected.
6. **Install the checks.** Copy `VerifyFeel.cs` to `AgentScripts/` and run §6. Then run the regression set: `Race3Laps` (4 tracks), `MenuFlow`, `TimeTrial`, `Cameras`, `CameraPersist`, `Hud`, `HudGC`, `PerfRace`, `Nitro`, `Skids`.

## 5. Tuning notes

- If the look-into-corner feels seasick, lower `yawLead` to 0.8 before touching smoothing.
- If the camera feels detached on braking, lower `accelLag`.
- If curb shake is too busy on Mbare's 0.8–1.2 m curbs, lower `curbShake` to 0.15 (it stacks with the speed shake).
- If the wall guard bobs, raise `guardRelease`. If it clips wall tops, raise `guardRadius` to 0.4.
- Blur: keep `blurIntensity` at 0.25 or below. If the Camera And Objects pass is too expensive in `PerfRace`, try `blurObjects = false`; the gate then keeps Camera Only off below 140 km/h, where yaw smear is worst.

## 6. Acceptance checks (`VerifyFeel`, Play mode)

| Entry | Pass when |
|---|---|
| `CameraFeel("SavannaCircuit")` | Camera distance is at least **80 % of the configured `|FollowOffset|` on every frame at 200 km/h or more**, over at least 30 frames. In corners, the sideways lead has the yaw rate's sign on at least 95 % of frames and reaches 0.4 m. Shake amplitude is 0 on every frame below 100 km/h and above 0 on every frame above 200 km/h, and 0 with `sunscar.camShake = 0`. Roll stays within ±maxRoll. FOV at speed is greater than FOV at rest. |
| `CameraWalls("MbareStreet", 930, 1110)` | Autopilot through the **Market Chicane** (arcs 1100–1250 from P0, i.e. 950–1100 m past the S/F line; Durawalls on both sides). On every frame, a **raycast from the pivot (car + up × 1.1 m) to the rendering camera hits no static collider**, and the camera never gets closer than 2.45 m. The same must hold with the car parked 1.6 m from the wall, nose 35° into it, for 60 frames. |
| `SpeedFX("SavannaCircuit")` | Blur weight is 0 below 135 km/h and above 0 above 200 km/h. The mode is CameraAndObjects. Every player MeshRenderer is set to Object motion vectors. Speed-line rate is 0 below 100 km/h. `sunscar.speedFx = 0` sets both to 0. (Passes trivially on the Mobile pipeline.) |
| `FeelGC()` | GC bytes per frame with all seven components on minus off is **64 B or less**. |
| `Ghost("MbareStreet")` | The old ghost file is moved aside and restored afterwards. **After lap 1 the ghost file exists, is between 2 KB and 60 KB, and its header lap time equals the best lap.** On lap 2 the **ghost is within 0.5 m of the lap-1 path at the same lap time**, over at least 100 frame checks. The clone has 0 Colliders, Rigidbodies and MonoBehaviours. The gap just before the line is lap2 − lap1 ± 0.15 s. `SetEnabled(false)` hides it. After a scene reload a new GhostPlayer loads the file with `GhostLapTime` = best. |
| `Rewind("MbareStreet", 8, 5)` | Six cars, 8 s of driving, then `RewindBy(5)`. **Right after, every car's position is within 0.05 m and velocity within 0.1 m/s of the buffered frame.** The clock is within 0.02 s. Every LapTracker's next gate matches the frame. Uses drop by 1. **One physics step later the player has moved v·dt ± 0.05 m, so the race continues.** After 6 s every car has gained more than 10 m of progress, none has fallen, and the state is Running. Uses run out at MaxUses (`RewindBy` returns false and `Available` is false). Time Trial has MaxUses 0. |
| `RewindGate()` | Rewinding 2 s after a gate un-passes it, and the car re-passes it within 10 s. |

The checks the research doc asked for are covered: 60 KB file limit, ghost has no Collider or Rigidbody, HUD gap at the line, rewind within 0.05 m / 0.1 m/s with the timer equal to the snapshot, checkpoints un-passed, uses counter, and the 80 % distance rule.

Two checks are left to the existing harness:
- `Race3Laps` with a rewind every 30 s: add `Object.FindFirstObjectByType<RewindSystem>().RewindBy(3f, true)` on a timer.
- `PerfRace`: the p95 change from ghost and blur should be under 1.0 ms.

## 7. Compile check (done; re-run before integrating)

`zsh AgentScripts/Staging/Feel/check.sh` works in five steps:
1. Copies every `Assets/SunscarRun` script (plus `TutorialInfo/Readme.cs`) to `$FEEL_TMP` (default `$TMPDIR/feel_check`).
2. Applies `patches/*.diff` to the copies. `Assets/` is never touched.
3. Adds `Runtime/**`, `Editor/FeelBuild.cs` and `VerifyFeel.cs`.
4. Compiles with the Unity-bundled Roslyn (`NetCoreRuntime/dotnet DotNetSdkRoslyn/csc.dll`, C# 9), the same method as Staging/Audio. References come from `Assembly-CSharp.csproj` HintPaths plus `PlayerSave.dll` and `PlayerAuthentication.dll`.
5. Compiles twice, once with the Editor defines and once with the player defines (no `UNITY_EDITOR*` or `DEBUG`).

Result on 2026-11-29: **`COMPILE OK` for both passes**, with no warnings in the staged files. `check.sh --baseline` (the unpatched game alone) also passes. `refs.rsp` and `src.rsp` are rewritten on every run.
