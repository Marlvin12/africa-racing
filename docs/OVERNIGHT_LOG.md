# Overnight log — Sunscar Run (2026-11-29, owner asleep until 08:00 CST)

Owner's ask: plan the game from docs/GDD_SunscarRun.md with agents, then build autonomously, with checker agents, until 8am CST.

## Rules for the night
- One Unity Editor → one Unity-driving builder at a time; reviewer after each task.
- Every task: clean compile, zero console errors, Play-mode eval check, git commit (no push).
- Disk gate: no player build unless ≥ 3 GB free; pause building if < 2 GB.
- Nothing outside ~/Desktop/Code/africa_racing is modified (except the disk-space agent's cache cleanup, which was started earlier).

## Timeline
- 00:27 — Starting point: commit 6947c28 (WheelCollider car, Savanna Circuit, 3-lap time trial). Disk 3.9 GB free.
- 00:30 — Planning agents started: TECH_PLAN.md (architecture + backlog) and GAME_DESIGN_PLAN.md (feel, Mbare layout, AI roster, UI, juice).
- 00:40 — Owner asked for real-place research and code to start in parallel. Started: terrain research agent (TERRAIN_RESEARCH.md: Mbare/Harare first, then Victoria Falls, Cape Town) and builder #1 (AI opponents on a racing line + race positions + 6-car grid). Builder #1 is the only agent driving the Unity Editor.
- 00:36 — TERRAIN_RESEARCH.md delivered (~4k words, sourced). Mbare: red + grey-brown soils, durawall 1.8 m barriers, Matapi 14×3-storey blocks, jacaranda/flamboyant streets, late-Oct golden hour; layout ideas: bus-terminus straight, roundabout hairpin, Market Chicane, Siyaso dirt shortcut, flats run, Mukuvisi river section.
- 00:38 — TECH_PLAN.md saved (planner was read-only; extracted verbatim). Key findings: ride-height bug is a sign error in restDrop; 100 Hz not persisted in TimeManager.asset; brakes ~2.4× grip limit, no ABS (explains slalom 120→8 km/h); Savanna too small for a 565 hp car. Queue written to docs/OVERNIGHT_BACKLOG.md (Mbare moved ahead of menus per owner's 'close to home').
- 00:40 — GAME_DESIGN_PLAN.md saved (extracted). Mbare: 2,182 m, 14 corners, 33 control points, Market Chicane T6–T8, 6-car grid; GT3R targets 0–100 3.4 s, 232 km/h; 5 named AI drivers; 14 drive tests; ten-race checklist. Note: model ≈489k tris → strip interiors on AI cars.
- 00:47 — Heartbeat: B1 (AI builder) still running (uncommitted work in progress). Disk 11 GB free (up from 3.9). No new builder started.
- 00:48 — Builder #1 done: AI opponents + race positions. New: Assets/Scripts/AI/RacingLine.cs (closed centreline, wrap-safe progress, Menger curvature → v = sqrt(g·a/κ)), AIDriverProfile.cs (Rookie/Pro/Ace presets; skill not power), AIDriver.cs (pure pursuit, braking-horizon target speed v² = vt² + 2ad, side-step avoidance + follow, reverse-out when stuck 2 s, teleport to line when flipped/>25 m off for 3 s, small random mistakes, drives only while Running), Racing/PositionTracker.cs (unwrapped line distance; AI laps from distance, player laps stay RaceLoop's), CarPaint.cs (MaterialPropertyBlock `baseColorFactor` on "Carpaint" slots). BuildScene: BuildCar(pos, fwd, isPlayer, paint, name), 2×3 staggered grid, player starts P6 (back row), 5 named AI in Palette.AiPaints. HUD: "POS x/6" plate + position line on the end panel. Tests (Play mode): 40 s → all 5 AI 875–1052 m, none flipped/stuck, positions 1..6; first AI lap at 43 s (lap counter 0→1); frame avg 5.2–6.5 ms (150–190 fps in Editor) with 6 Porsches; to the clock: all 5 AI finished 3 laps inside the 150 s par, AI stopped at Lost, panel "Position P6 of 6". Zero console errors. Issues: AI leader laps ~37–43 s vs par 50 s/lap (beats the par clock, so AI pace/difficulty needs tuning vs a human); lap-1 pack traffic still pushes cars into the run-off (~3 s/car, no recoveries needed); added gripCalibration 0.88 because the Ace's 1.35 g exceeded what the car holds (~1.2 g).
- 00:48 — B1 DONE (04651af): 5 AI on 6-car grid, POS x/6, 40 s check all AI 875–1052 m, frame 5–6.5 ms. Issues: AI too fast vs par clock (leader ~37–43 s laps), lap-1 pack pushes cars wide, gripCalibration 0.88. Starting T01.
