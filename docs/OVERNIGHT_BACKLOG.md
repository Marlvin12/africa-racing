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
- [ ] T09 — Performance pass (6 Porsches; AI-lite prefab if over budget)
- [ ] R2 — Review gate
- [ ] T12 — Mbare Street Circuit: geometry/widths/walls/gates/grid from GAME_DESIGN_PLAN §2 (33 control points), dressing + palette from §2.5–2.8 cross-checked with TERRAIN_RESEARCH.md (moved before T10/T11: the owner asked for "close to home")
- [ ] T10 — Circuit Race + Time Trial modes, per-track records
- [ ] T11 — Main menu, Quick Race select, garage-lite
- [ ] ★T13 — Nitro
- [ ] ★T14 — Skid marks + tyre smoke
- [ ] ★T15 — macOS player build (only if ≥ 3 GB free)
- [ ] R3 — Final QA + morning summary (start by 07:35)
