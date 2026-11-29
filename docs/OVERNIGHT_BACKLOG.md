# Overnight backlog — execution queue (orchestrator-owned)

Source of truth for task cards: docs/TECH_PLAN.md §5 (architecture/process) + docs/GAME_DESIGN_PLAN.md (feel/content) + docs/TERRAIN_RESEARCH.md (Mbare/Harare authenticity).
Rules: one Unity-driving agent at a time · builder brief = TECH_PLAN §6.1 · reviewer brief = §6.4 · stop new builders after 07:35 → R3.

Status legend: [ ] todo · [~] running · [x] done · [-] skipped · [!] failed

- [x] B1 (00:40–00:58, commit 04651af) — AI opponents: RacingLine + AIDriver + PositionTracker + 5 AI Porsches on a 6-car grid + POS on HUD. Overlaps TECH_PLAN T06–T08; later tasks refine it rather than rewrite it.
- [x] T01 (456e3cb) — Ride height (rest drop = travel·(1−target), PhysX preloads springs), persist 100 Hz (TimeManager.asset), ABS-lite + brake torque, slalom diagnosis, AgentScripts/Verify.cs harness
- [x] T02 (see git log) — Move code to Assets/SunscarRun (AssetDatabase.MoveAsset), VehicleConfig SO (GT3R), CarController.ApplyConfig, EnsureBuildScenes, EngineSynth split
- [x] T03 (see git log) — Drivetrain (torque curve, 6-speed), aero drag/downforce, ABS/TC, feel tuning. DECISION: feel targets come from GAME_DESIGN_PLAN §1 (0–100 3.4 s, vmax 232 km/h, 100–0 30–38 m, gearbox bands §1.2, assists §1.3–1.4, tests §1.5) — not TECH_PLAN's 300 km/h. Savanna ×1.5 scaling is optional (skip if short on time).
- [x] T04 (see git log) — HUD gear/RPM/shift light, RPM-driven engine audio, manual shifting (+ UIKit, Zim palette, squeal, magenta-dust fix)
- [x] T05 (see git log) — Cameras chase/hood/cockpit, C to cycle, persisted (CameraController, Verify.Cameras/CameraPersist)
- [x] R1 — Review gate (B1, T01–T05): all PASS / PASS-WITH-NOTES; fixed player paint (Kente Teal); see log 02:05
- [x] FIX-R1a (≤ 20 min, before T06′) — small review findings: (1) RaceHUD.Update builds 5–6 strings every frame (lap/time/par/best/POS/hint): update only on change (cache last int/centisecond); (2) "POS 6/6" overflows its 160 px plate at 1280×720 (widen plate or 56 px font); (3) Verify.Brake100 reports absActiveFrac 0 while minForwardSlip −0.43 < −absSlip: check AbsActive is sampled in the same step it is set (or ABS is never engaging) and make the check assert ABS engaged; (4) PositionTracker.Start dereferences `line` without a null guard; (5) CarController.surfaceCache is static and never cleared: clear it on sceneLoaded (stale destroyed Colliders accumulate per restart). Verify: Brake100, Hud, ScriptedLap, Race restart ×3 with 0 errors.
- [x] T06′ (see git log) — Racing refactor to RaceManager/LapTracker/PositionTracker/TrackPath/TrackConfig, keeping B1's AI working
- [x] T07′/T08′ (T08, see log) — (R1 numbers: AI flying laps Rookie 37.1, Pro 35.2, Ace 35.1 s; 3-lap totals 109–117 s vs 150 s par; player ScriptedLap 62 s. Ace ≈ Pro ⇒ the corner-g knob barely matters on Savanna (straights dominate, vmax 180–186): implement GDD §3.3 paceScale/brakeScale + §3.4 presets and calibrate so Medium median lap ≈ 1.07 × a human flow lap — target ≈ 42–44 s Medium, 46–48 s Easy, 39–40 s Hard; first-lap pack ~4 s slower. Never touch torque/topSpeed.) Bring B1's AI up to TECH_PLAN §2 (elastic-band line, speed profile from aiGripG, avoidance, recovery, mistakes, results table) + driver roster from GAME_DESIGN_PLAN
- [x] T09 — Performance pass (6 Porsches; AI-lite prefab if over budget)
- [x] R2 — Review gate (B1-era → T09): all PASS / PASS-WITH-NOTES; fixed Ready panel "0 cars"; see log 03:05
- [x] FIX-R2a (done with T10, see log) (deferred until after T12a/T12b — Mbare first) (≤ 15 min, before T12) — (1) First-corner contact on Medium: in the R2 soak MUT (#11) hit the gate-2 pillar at ~13 s and lost ~150 m / 8 s (no reset fired: it reversed out), player autopilot was pushed to lat 5.5 m at the barrier (Screenshots/R2_firstcorner.png). Check the gate posts sit outside the racing surface + run-off, and give AIDriver avoidance a lateral margin vs other cars in the first 400 m. (2) Results hint shows "* projected finish" whenever ResultsFinal, even when no row is projected: show it only if some row.projected. (3) Player results row: TEAM/TIME/BEST cells are pale on the Accent fill (only POS/DRIVER use the dark text) — use Shadow text for every cell of the player row. (4) HUD BEST LAP shows 0:35.33, a PlayerPrefs record set by the pre-T08 (faster) autopilot: key the record per track + mode (T10 does per-track records — fold in there if T10 is next). Verify: Race3Laps, Hud, Restart3.
- [x] T12a (see log; Mbare 2,182 m, AI median 85.0 s) — (geometry, walls, surfaces, gates, grid, lighting, TrackConfig, AI on Mbare) · Mbare Street Circuit: geometry/widths/walls/gates/grid from GAME_DESIGN_PLAN §2 (33 control points), dressing + palette from §2.5–2.8 cross-checked with TERRAIN_RESEARCH.md (moved before T10/T11: the owner asked for "close to home")
- [x] T12b (see log; 53 merged renderers + 13 signs, keep-out PASSED, p95 4.2 ms) — Mbare dressing pass: flats, Mbare Musika market stalls, kombi rank, jacarandas, ZESA poles, durawalls, Rufaro stadium, grandstand + crowd, flags, fictional billboards, Kopje backdrop (GAME_DESIGN_PLAN §2.7–2.8 + TERRAIN_RESEARCH.md)
- [x] T10 (see log; TT solo + sectors/medals/credits, records per track+mode+car) — Circuit Race + Time Trial modes, per-track records
- [x] T11 (see log; MenuFlow pass) — Main menu, Quick Race select, garage-lite
- [x] ★T13 — Nitro
- [x] ★T14 — Skid marks + tyre smoke
- [x] ★T15 — macOS player build (only if ≥ 3 GB free) — DONE 10:48 (220.5 MB, 173.5 s)
- [x] R2.5 — regression after juice pass + AI recalibration with nitro: all PASS, no recalibration needed (Savanna Med 42.7 s, Mbare Med 84.1 s); spark lens fix; skid +5 batches accepted; see log
- [x] T16 — Victoria Falls "Zambezi Circuit" greybox (GDD §1; TERRAIN_RESEARCH Victoria Falls section) — DONE 05:18 (2.68 km, 14 corners, AI median 95.95 s; see log)
- [x] T17 — Cape Town "Atlantic Circuit" greybox + light dressing (GDD §1; TERRAIN_RESEARCH §3) — DONE 05:45 (2.71 km, 18 corners, AI median 109.6 s — over the 95–105 band; see log)
- [x] T18 — visual polish: Victoria Falls water (scrolling streak curtains, lip foam, denser plunge spray), Cape Town peaks tinted (fynbos + warm sandstone), Mbare boards readable + braking-cue boards + parasols/jacarandas over the walls — DONE 06:10 (see log)
- [ ] R3 — Final QA + morning summary (start by 07:35)

## Orchestrator notes for R3
- Test runs have written fake progress into PlayerPrefs (credits ~17k, TT records, migrated 0:35.33) and the anonymous Cloud Save. R3 must reset test-generated local progress (PlayerPrefs keys `sunscar.*`, `africa_racing.*`) so the owner starts clean, and note that the cloud slot may hold test values.
- Race3Laps on Mbare needs `--args [420,2,3]`.
