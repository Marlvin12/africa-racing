# Day backlog — Sunscar Run (2026-11-29, owner away 08:30 → 14:00 CST)

Owner's ask: keep building autonomously until 2pm CST. Orchestrator-owned queue. Same rules as overnight:
one Unity-driving agent at a time · builder brief = docs/TECH_PLAN.md §6.1 · reviewer brief = §6.4 ·
every task: clean compile, 0 new console errors, Play-mode checks, commit (no push), log line in docs/OVERNIGHT_LOG.md ·
disk gate: pause Unity work if < 2 GB free · no new downloads if < 4 GB free · stop new builders at 14:15 → final QA + summary by ~15:00 (owner moved it: HD pass today, 11:55).
Disk rule: NEVER delete the unverified/orphaned worktrees (owner said keep them, 08:50). if free space < 5 GB at a heartbeat, run `bash AgentScripts/disk_guardian.sh` (regenerable caches only) once the disk guardian has created it; if still < 3 GB, spawn a new disk-guardian pass before any Unity work. After D1 commits, Phase 2/3 SketchfabStaging may be deleted; after D2 commits, UIStaging may be deleted (assets live in Assets/).
Licence rule: no ripped/game-extracted models; CC0/CC-BY only; credit everything in docs/CREDITS.md.

Status: [ ] todo · [~] running · [x] done · [-] skipped · [!] failed

- [x] D1 (c87b3d1; perf numbers invalid — measured with game app running + on battery; re-measure in R-D) — Phase 2/3 assets integration (docs/PHASE23_INTEGRATION_PLAN.md) — builder running since 08:05
- [x] D2-prep (done 08:45; defaults for §10 recorded in UI_POLISH_PLAN §10a) — UI + UI-sound design and asset gathering (docs/UI_POLISH_PLAN.md, UIStaging/) — design agent running
- [x] D2 (DONE-with-notes 10:05: 50ffbea, 3b936e6 + polish; 3-light countdown, no pause DoF, HUD-layout/scale/resolution/motion-blur settings not built) — UI + sound overhaul, start to finish (title, main menu tiles, NFS-style 3D garage, quick race, loading, grid intro, countdown, HUD with circular speedo/tach + minimap + slanted banner, pause, results/podium, settings, credits) per docs/UI_POLISH_PLAN.md; owner references: ~/Desktop/garage.jpg, ~/Desktop/ui.jpg
- [x] D3 (DONE 10:20, see OVERNIGHT_LOG; prep done 09:4x: AgentScripts/Staging/Audio + docs/WORLD_AUDIO_PLAN.md; builder next after D2) — World audio (RESEARCH_RACING_POLISH #1): 3D engines on nearest 3 AI cars, wind, surface rumble, crowd/ambience per track, Master/Music/SFX/Ambient sliders; real engine samples layered if D2-prep found licence-safe ones
- [x] R-D (DONE 10:45, 2986808: all regressions PASS, p95 4.6–12.9 ms on all 4 tracks, glass + keycaps fixed, minimap was a stale capture) — Review gate (D1–D3): full regression, perf per track (AC power, no game app running), screenshots, code review. Known UI issues from orchestrator review of D2 captures: (1) car glass renders frosty/white on the GT3 R (glTFast transmission/transparent material under URP — fix material), (2) keycap glyph labels in the key-hint bar are unreadably small, (3) minimap not visible in UI_hud_race.png, (4) test runs re-added credits (CR 45k) — R-final must reset local progress, (5) HUD GC re-measure in a player build
- [x] FIX-RD (11:05, 0946261: generic-name glass heuristic, minimap tex freed, hooks dev-only) (small, from R-D) — (a) Porsche 930 + R34 glass use generic glTF names ("Material.013", "Material", KHR transmission) so CarGlass skips them: add per-profile glass material names (CarModelProfile) and check them in a grid shot; (b) MinimapView bakes a 2 MB track texture on every race load and never destroys it — load the BuildUI-baked Resources/UI TrackMaps png or Destroy(tex) in OnDestroy; (c) wrap test hooks GridIntro.Skip / ScreenTransition.FastMode / RaceHUD ResultRowsText in #if UNITY_EDITOR || DEVELOPMENT_BUILD
- [x] D4 (11:20 DONE; see log) (prep done ~10:05: Staging/Feel + docs/FEEL_GHOST_PLAN.md) — Camera & speed feel (research #3): look-into-corner, speed-based distance/FOV, wall avoidance, high-speed shake, motion blur excluding player car
- [x] D5 (11:45 DONE; see log) (prep done ~10:05: same plan; rewind = hold Backspace / pad B, 3 per race) — Time Trial ghost + 10 s rewind (research #2)
- [x] D6 (12:04 DONE; see log) (prep done ~10:40: Staging/Controls + docs/CONTROLS_ASSISTS_PLAN.md) — Controls & assists (research #4): rebindable InputActions, steering curve, rumble, Beginner/Standard/Pro assist presets, optional braking line
- [ ] D7 (prep done: Staging/QuickWins, docs/QUICKWINS_DRIFT_PLAN.md) — Quick wins from docs/RESEARCH_RACING_POLISH.md (pick the 5 highest-impact < 1 h items)
- [ ] D8 (prep done: Staging/Drift, same doc) — Drift scoring mode (research #5) — stretch
- [~] D9-prep — HD visuals prep (CC0 2K PBR textures + HDRIs, docs/HD_VISUALS_PLAN.md) — running
- [~] D10-prep — Road research + Mbare road glitch diagnosis (docs/ROADS_PLAN.md) — running
- [ ] D9+D10 — HD pass + road rebuild (owner priority, runs right after D6): native-res fullscreen, MSAA, PBR road/ground/walls, reflection probes, HDRI skies, clear-coat paint; road mesh fixes (no z-fighting/folds/gaps), proper markings/curbs
- [ ] R-final (~14:15–15:00) — regression on all 4 tracks, rebuild macOS app, git clean check, morning-style summary for the owner at the top of docs/OVERNIGHT_LOG.md ("Day summary")
