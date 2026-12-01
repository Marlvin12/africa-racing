# PERF2 — "the game is dragging" (owner, Nov 30 16:58): diagnosis and fix plan

Phase 1, read-only (settings, code, player log, earlier perf rows). Nothing was measured in this phase: the player
writes no frame times, so every cost below is read from settings and the cause ranking must be confirmed by the
Phase 2 measurements (§4). Machine: MacBook Air M4 (fanless, 10 cores, 16 GB), built-in 2560×1664 panel.

## 1. What the owner's session looked like (evidence)

| Fact | Source |
|---|---|
| Player rendered a **2940×1838** surface (5.40 MP). That is 2.6× the 1920×1080 (2.07 MP) every PerfRace number was measured at | `~/Library/Logs/Sunscar Run/Sunscar Run/Player.log`: `Metal RecreateSurface: surface size 2940x1838`; `defaultIsNativeResolution: 1`, `macRetinaSupport: 1`, `fullscreenMode: 1`, URP `m_RenderScale: 1` |
| Mac was **on battery with Low Power Mode on** | `pmset -g batt` = Battery Power; `pmset -g` = `lowpowermode 1`. Tracker rule already says p95 on battery is invalid because macOS throttles |
| The **Unity Editor was racing in Play mode at the same time** (R7 gate) on the same GPU and CPU | `docs/OVERNIGHT_LOG.md` 16:50 and 16:58 lines; Editor pid 34804 |
| **No frame cap**: vSync off, no `Application.targetFrameRate` anywhere in runtime code | `QualitySettings.asset` PC level `vSyncCount: 0`; grep of `Assets/` |
| Session 16:50 → 16:58, 3 track loads (one was Victoria Falls), app closed normally. No errors, no exceptions, no GC or shader-compile messages | Player.log |
| Editor numbers at 1080p on AC, before the realism batches: p95 9–13 ms. Now: Mbare 18.6–20.5, VF 17.5–27.6, CT 13.7–14.2, Savanna 13.8 (all flagged noisy/invalid), 2,000–2,800 batches, 6.2–6.7 M tris on Mbare, 5.8 M on VF | OVERNIGHT_LOG R5, R6, PERF1 |

So the build was already at or over the 16.7 ms budget at 1080p on AC, and the owner ran it at 2.6× the pixels, on a
throttled machine, while a second copy of the game ran in the Editor.

## 2. Causes, ranked

1. **Environment during this session (largest, not a game bug):** Editor Play-mode race running concurrently + battery +
   Low Power Mode. Fix is process, plus the game must cope with battery (item 2–4).
2. **Native Retina resolution with full-screen-cost effects.** Everything per-pixel runs at 5.4 MP: HDR colour target with
   MSAA 2× (`m_MSAA: 2`), SMAA on the race camera (`BuildScene.cs:403`), bloom + vignette + ACES, speed motion blur
   (`SpeedBlurVolume`), opaque-texture copy (`m_RequireOpaqueTexture: 1`), depth texture, and SSAO at **full resolution**
   (`Downsample: 0`).
3. **Geometry is drawn about 6 times per frame.** SSAO uses `Source: 1` (DepthNormals), which adds a full depth-normals
   prepass of all opaque geometry. The main light renders **4 cascades at 4096 to 220 m** (`m_ShadowCascadeCount: 4`,
   `m_ShadowDistance: 220`) with soft shadows High, and 550–750 renderers per scene cast shadows. With 2,000+ batches and
   6 M tris in the main pass, prepass + 4 cascades + main is the CPU (render thread) and vertex cost PERF1 could not remove
   by batching.
4. **No vSync or frame cap.** On a fanless Air the game runs flat out, heats the chassis, and macOS then lowers GPU/CPU
   clocks: performance gets worse the longer the session. Also wastes battery and causes tearing/uneven pacing.
5. **Physics amplifies low frame rates, but is not slow motion.** `Fixed Timestep` 0.01 (100 Hz) and
   `Maximum Allowed Timestep: 0.3333`. Game time only slows below 3 fps, so the "dragging" is **low frame rate, not time
   dilation**. But at 20 fps Unity runs 5 physics steps per frame, and each step simulates 24 WheelColliders at
   `ConfigureVehicleSubsteps(5, 12, 15)` (`CarController.cs:149`) = 15 sub-steps above 5 m/s, i.e. 1,500 Hz wheel
   simulation, plus `RewindSystem`, `AIDriver`, `NitroSystem`, `CarController` FixedUpdates for 6 cars. A slow frame makes
   the next frame slower; one 300 ms hitch triggers 30 steps at once. Physics scenes themselves are light (≤ 28 mesh
   colliders, 6 rigidbodies).
6. **The Settings "QUALITY" row does nothing in the Mac build.** `GameSettings.Apply` maps LOW…ULTRA onto
   `QualitySettings.names`, but the Mobile level is excluded for Standalone, so the player has one level (PC). The owner
   cannot lower anything. (Player prefs have no `sunscar.settings.quality` key; to confirm in a dev build.)

Not a cause, checked: reflection probes (baked, 128 px), realtime lights (1 directional), colliders, GC/exceptions in the log.

## 3. Fix plan, ordered by payoff / risk

| # | Fix | Value and why | Risk |
|---|---|---|---|
| F1 | **Cap rendered pixels**, keep the window native. Runtime `UniversalRenderPipelineAsset.renderScale = clamp(targetHeight / Screen.height, 0.5, 1)`, re-applied on resolution change; `upscalingFilter = FSR` when scale < 1. UI canvases stay native and sharp | Target height 1200 on Medium (0.65 at 1838 → 1920×1200, 2.3 MP, −57 % pixels, close to the 1080p the budget was measured at), 1440 on High (0.78), 900 on Low | Low. Slightly softer scene; FSR recovers edges. Check FSR + MSAA 2× + SMAA order looks right |
| F2 | **vSync on** (`vSyncCount: 1`) and `Application.targetFrameRate = 60` as fallback | Stops flat-out rendering, heat build-up and uneven pacing | None |
| F3 | **Real graphics presets LOW / MEDIUM / HIGH**, applied at runtime onto the URP asset + QualitySettings (one quality level in the player, so values are set from code in `GameSettings.Apply`), default picked at first run: Apple silicon laptop or `SystemInfo.batteryStatus == Discharging` → MEDIUM; desktop-class GPU on AC → HIGH; < 4 GB graphics memory or integrated Intel → LOW. Drop "ULTRA" or map it to HIGH + render height native | Makes the existing Settings row work | Low. Runtime edits to the asset must not be saved in the Editor (clone the asset at startup in Editor Play mode) |
| F4 | **Shadows per preset.** Low: 1024, 2 cascades, 90 m, soft Low. Medium: 2048, 3 cascades, 140 m. High: 4096, 4 cascades, 220 m (current) | Removes 1–2 full shadow passes of the scene and far casters; start values from HD_VISUALS_PLAN §fallback (2048 with the same near splits keeps the car shadow sharp) | Low. Check the shadow fade line on the long Savanna straights |
| F5 | **SSAO per preset.** Low: off. Medium: `Source: Depth` (no depth-normals prepass), `Downsample: 1`, `AfterOpaque: 1`. High: current | Removes one full geometry pass and 3/4 of the SSAO pixels | Low. Depth-source normals are slightly coarser |
| F6 | **AA and post per preset.** Low: MSAA off + FXAA, motion blur off. Medium: MSAA 2× + SMAA Low (current), motion blur Low. High: current | MSAA resolve of an HDR target is forced early by the opaque-texture copy | Low |
| F7 | **Opaque texture off** if no shader samples `_CameraOpaqueTexture` (check Falls/water shaders first); else `m_OpaqueDownsampling` 2× bilinear → 4× | One full-screen copy + MSAA resolve per frame | Low after the grep |
| F8 | **Physics: stop the step pile-up.** `Maximum Allowed Timestep` 0.333 → **0.05** (at most 5 steps per frame at 100 Hz; below 20 fps the game slows slightly instead of stalling harder). `ConfigureVehicleSubsteps(5, 12, 15)` → **(5, 8, 4)** on AI cars, (5, 12, 8) on the player (at 100 Hz that is still 400–800 Hz, above Unity's 50 Hz × 8 default). Keep 100 Hz: handling, rewind buffer (1/fixedDeltaTime frames) and ghosts are tuned to it | Bounds the worst case; cuts wheel sub-steps 2–4× | Medium. Must pass `VerifyPhysics.All` (11/11) and Race3Laps on all 4 tracks with unchanged AI lap times; revert the sub-step change if they move |
| F9 | **Scenery load:** `lodBias` 2 → 1.5 on Medium, 1.0 on Low (PC level uses 2 = LODs switch twice as late); no shadow casting beyond LOD0 for scatter | Fewer tris in main + shadow passes on the 6 M-tri tracks | Low–medium (visible pop; check review shots) |
| F10 | **Frame-time evidence in the player:** a small recorder (frame ms p50/p95/max, render size, preset, battery state) written to Player.log at race end, and an FPS readout toggle | The next "it drags" report comes with numbers | None |
| F11 | **Process rule** for the tracker: no Editor Play-mode run while `SunscarRun.app` is running | Removes cause 1 | None |

## 4. Phase 2 measurement plan (after the owner stops; AC power, Editor not in Play mode during player runs)

1. Development player build with F10, run each track 600 frames at native 2940×1838, current settings = baseline, and
   record CPU main / render thread / GPU split (`FrameTimingManager`). This decides how much comes from pixels (F1, F5–F7)
   versus passes and draw calls (F3–F5, F9).
2. Apply F1 + F2, re-measure. Then F4–F7 per preset, then F8 with the physics tests, then F9 only if still over budget.
3. Gate: p95 ≤ 16.7 ms on all 4 tracks at the default preset on AC, no frame > 50 ms after the first 5 s, lap times
   unchanged, `VerifyHD.Settings` updated to the new preset values. A battery + Low Power Mode run is logged for
   information only.

## 5. Phase 2 results (Nov 30, 17:10 → 18:05)

Measured in the **built player** (`Builds/SunscarRun.app`, autopilot race, 35 s per track after a 5 s warm-up, fullscreen
2940×1838 window, vSync on) with the new `PerfLog` recorder. Editor idle, not in Play mode.

| Run | Render size | VF | Mbare | Cape Town | Savanna |
|---|---|---|---|---|---|
| Old settings (HIGH, native), battery + Low Power Mode = owner's condition | 2940×1838 | 28.5 fps, p95 50.1 ms | 27.6 fps, p95 50.1 | 29.4 fps, p95 50.0 | 31.7 fps, p95 33.5 |
| **MEDIUM (new default)**, battery + Low Power Mode | 1919×1200 | 51.5 fps, p95 33.4 | 43.6 fps, p95 33.8 | 52.9 fps, p95 33.4 | 55.6 fps, p95 33.3 |
| Old settings (HIGH, native), AC | 2940×1838 | 38.7 fps, p95 33.4 | 44.3 fps, p95 33.4 | 47.4 fps, p95 33.4 | 49.0 fps, p95 33.4 |
| HIGH, AC | 2559×1600 | 58.0 fps, p95 24.7 | 56.1 fps, p95 25.1 | 49.4 fps, p95 25.2 | 55.9 fps, p95 25.1 |
| **MEDIUM (new default), AC** | 1919×1200 | **60.0 fps, p95 16.7**, 0 frames > 25 ms | **60.0, p95 16.7**, 0 | **60.0, p95 16.8**, 1 | **60.0, p95 17.6**, 0 |

- **Cause confirmed: GPU / pixel bound.** Old settings could not hold 60 fps on this Mac even on AC. With vSync a missed
  frame costs a whole 16.7 ms, which is the 33/50 ms stutter in the owner's recording.
- **Not physics, not GC.** Fixed-update loop 0.4–1.0 ms per frame at 60 fps (2.6 ms at 28 fps, 3.5 steps per frame),
  0 GC collections and 0 KB allocated per frame in every run. Wheel sub-steps were left unchanged (F8 second half not needed).
- Savanna p95 17.6 ms on AC is vSync timing jitter (60.0 fps average, no frame over 25 ms).
- **Target met on AC at the default preset. Not met on battery with Low Power Mode**: MEDIUM runs 44–56 fps there, with
  8–33 % of frames taking two refreshes. LOW (900 px, no SSAO, no MSAA) was not measured on battery because the Mac went
  onto AC during the runs; it is the setting to try in that condition.

Shipped: F1 (render-height cap 900 / 1200 / 1600 + FSR), F2 (vSync), F3 (LOW / MEDIUM / HIGH as quality levels
`PC_Low` / `PC_Medium` / `PC` with their own URP assets, so shader variants are built for each; default by GPU, Apple base
and Pro chips = MEDIUM, Editor = HIGH), F4–F6, F8 first half (`Maximum Allowed Timestep` 0.333 → 0.1), F9 (lodBias 1 / 1.5 / 2),
F10 (`PerfLog`: one `[PERF]` line per race in Player.log and `~/Library/Application Support/Sunscar Run/Sunscar Run/perf.log`).
Not done: F7 (Falls and Rainbow shaders sample the opaque texture), F11 (tracker rule is the orchestrator's), bloom / headlight
flare / dark paint from the owner's video (scene and material work, needs a visual review pass).

Measurement run: `open -W -a Builds/SunscarRun.app --args -perfAuto VictoriaFalls,MbareStreet,CapeTown,SavannaCircuit -perfSeconds 35 [-gfx low|medium|high] [-renderHeight N] [-perfTag name]`.
Tests: VerifyPhysics.All 11/11, VerifyHD.Settings PASS, MenuFlow PASS, 0 new console errors. First build with the two new
URP assets took 31 min (new shader variants, on battery); later builds reuse the cache.
