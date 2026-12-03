# Forza day backlog: Sunscar Run (2026-12-02, owner at work)

**Owner's ask:** "we want to be Forza good". Keep building on our own while the owner is at work. This is the orchestrator's queue.

**Sources** (read these before each batch):
- `docs/research/FORZA_UI_BENCHMARK_PLAN.md`: the backlog P0/P1/P2, acceptance lines and principles §4. Called **BP** below.
- `docs/research/FORZA_WHY_PLAYERS_LOVE_IT.md` §6: lesson table #1–#20. Called **WL** below.
- `docs/UI_POLISH_PLAN.md` §1: the test contract. **Never break it.**

---

## Rules

These are the same as the overnight and day runs, plus the lessons from Dec 1.

**Unity**
- Only one Unity-driving agent at a time.
- Builder brief: `docs/TECH_PLAN.md` §6.1. Reviewer brief: §6.4.
- Every batch needs:
  - a clean compile
  - 0 new console errors
  - Verify tests passing: MenuFlow, GarageRoster, Hud, Cameras, NameTags, Race3Laps on Savanna and on one more track
  - a commit
  - a log line in `docs/OVERNIGHT_LOG.md`
- Restart the Editor between batches (`unity close <proj> --force`, then `unity open`). Swap fills the disk otherwise.

**Owner's progress is real now**
- Snapshot all `sunscar.*` PlayerPrefs before any test.
- Restore them after the test: import the snapshot, then delete only the keys that are absent from it. Re-check after the Editor quits.
- Never reset progress.
- Cloud Save stays untouched.

**The owner's app**
- If `pgrep -x "Sunscar Run"` finds it running, the owner is playing. Pause all Play and builds, and never quit the app.

**Disk** (owner rule, Dec 2)
- A watcher runs every 3 min: below 5 GB it cleans caches itself; if still below 2.5 GB it creates `~/Desktop/Code/africa_racing/.DISK_PAUSE`. **Before any Unity step (Play, build, perf, BuildScene) check for that file; if it exists, stop and report.**
- After every app build, delete `Library/Bee` and `Library/PlayerDataCache`.
- Screenshots are JPG, never PNG.
- Below 5 GB free: run `bash AgentScripts/disk_guardian.sh`.
- Below 3 GB: commit and hold for an Editor restart.
- Below 2 GB: no Unity work.
- Never delete the owner's worktrees.

**Other rules**
- No computer-use while the owner is away.
- No new downloads below 4 GB free.
- Licences: CC0/CC-BY only, with every asset credited in `docs/CREDITS.md`.
- **No Forza trademarks, fonts, art, pink/magenta accent or "Wheelspin"/"Drivatar" wording.** Borrow the patterns, keep our identity (BP §4 rule 10).
- Push to `github` after each review gate. Never push in the middle of a batch.

**Captures**
- Every UI item is proven with 1920×1080 captures named `Screenshots/FZ_<item>_*.jpg`.
- Each capture is scored against its BP acceptance lines.
- Record each capture as before/after.

**Timing (owner 06:25: "dont stop till i come back")**
- The core queue's final gate plus an app rebuild must be done by **17:30**, so a fresh `Builds/SunscarRun.app` is ready.
- After that, **keep going** through the stretch batches until the owner returns (their app starts, or they message). After every later gate, rebuild the app again so it is always fresh.
- Stop instantly (commit + pause) if `pgrep -x "Sunscar Run"` finds the owner playing.

Status: [ ] todo · [~] running · [x] done · [-] skipped · [!] failed

---

## Queue

### [x] FZ-PREP: Unity-free staging (DONE ~06:40 Dec 2; 6 files + 58 headless checks in AgentScripts/Staging/Forza, `zsh check.sh`)

**Notes for builders (from FZ-PREP):**
- F5: all 8 cars share GT3R physics → use `CarRating.ComputeSpec` with the menu specs (ratings: gt3r A 653, m4gt3 A 658, p930 C 422, r34 B 439, e36 C 413, one1 S 914, chiron S 859, ek9 D 253).
- F5: Hard pays ×1.5, so the label is "+50 %", not the plan's "+20 %". Assist bonuses: ABS/TCS off +5 % each, stability low +5 %/off +10 %, manual +10 %, Pro limited rewind +10 % (Pro total +40 %).
- F3: Barlow has no ▲▼◆ → use a fallback font or chevron icons. The braking-line toggle reuses the existing assist setting.
- F2: keep setting `RaceHUD.LastToast` when a toast is pushed.
- F7: `ChainReadout.Bind(DriftScoring)` replaces DriftHUD's combo box and popups.

**Goal:** write the C# skeletons for F3 and F5 in `AgentScripts/Staging/Forza/`, so those batches start from compiled code.

**Files**
- `AccessibilitySettings.cs`: a PlayerPrefs `sunscar.a11y.*` store with these settings: TextScale, HudScale, HighContrast, ColourBlind, ReduceMotion, NotifySeconds, and the HUD element toggles.
- `CarRating.cs`: SR 100–999 from `VehicleConfig`, plus class bands.
- `PayoutTable.cs`: payout per place and difficulty, plus assist multipliers.
- `ToastQueue.cs`: priority queue, one toast visible, collapse repeats.
- `HudStatusStrip.cs`
- `ChainReadout.cs` (for D8)

**Check:** compile against `Assembly-CSharp.dll` with Unity's Roslyn, as in the UI_POLISH_PLAN staging, plus headless rule checks for SR, payout and the queue.

**Cap:** 90 min.

### [x] F1: Screen ownership (results + pre-race) — DONE 709b3896 (self: P0-1 a–e PASS, P0-5 a–d PASS; CLEAN RACE + UNLOCKED not built: no system yet)

Covers BP **P0-1**, **P0-5**, plus WL #1 and #2.

**Shared HUD group**
- Add one `CanvasGroup hudGroup` in `RaceHUD` around the banner, standings, BEST plate, gauge, nitro, ABS/TCS, minimap and toasts.
- Name tags go through their own owner.

**Pre-race**
- The HUD is at 0 during `GridIntro` and the intro card.
- The intro card becomes the **event card**: track, then meta, then GRID SLOT, then RIVAL with a livery chip, then PODIUM PAYS P1/P2/P3.
- Show 3 key-hint chips and no mixed-case text.
- On Enter: the card slides out, the HUD fades in (0.22 s, 0.04 s stagger), then the gantry starts.

**Results**
- The HUD fades out.
- A podium/orbit camera runs on the player car.
- Staged line items: POSITION → CLEAN RACE → FASTEST LAP → DIFFICULTY ×n → TOTAL CR (the pill pulses) → XP bar → LEVEL UP → UNLOCKED card (if any).
- Add a distinct sting per podium place and a "+X vs last time" line (WL #2).
- Enter skips to the end. RACE AGAIN stays the default.

**Contract**
- Keep `panel`, `resultsTitle`, `bestText` and `ResultRowsText`.
- Payout values come from `PayoutTable` (if FZ-PREP is done) or the current credits logic.

**Proof:** `FZ_P0-1_*` at +1.0 s, +3.5 s, and after level-up; `FZ_P0-5_*` during the card and 0.5 s after Enter.

**Cap:** 120 min.

### [x] F2: HUD legibility + toast discipline — DONE 58540ffd (self: P0-4 a–d PASS, P1-5 one-toast PASS; lit ABS/TCS chip not captured; QuickWins.LapToasts TT half fails on owner TT record, pre-existing)

Covers BP **P0-4** and **P1-5** (the toast part), plus WL #12.

**HUD**
- Add `HudStatusStrip` under the gauge: ABS, TCS and BOOST chips on glass. BOOST has READY / CHARGING / EMPTY states.
- The gear digit goes to H1 inside the ring.
- Every HUD text sits on a plate with alpha ≥ 0.6.
- Minimum HUD type is Caption 20; no Micro text in the HUD.

**Toasts**
- `ToastQueue`: one visible, priority FINAL LAP > FASTEST LAP > NEW RECORD > callouts.
- Keep the y 300–620 centre band clear.

**Contract:** keep `NitroBarFill`, `GearText`, `RpmBarFill` and `ShiftLightOn`.

**Proof:** `FZ_P0-4_*` race frames on Mbare and Savanna, and `FZ_P1-5_toast_*`.

**Cap:** 90 min.

### [~] F-A133: Victoria Falls aerial (owner 06:25: "fix it") — PARTIAL cab7a73b (self 7 borderline; talus/spit/islands fixed at S8; regression tests + perf-after NOT run: disk 2.5 GB stop)

Audit row A133, rated 6 at R13 (`RV_R13_A133_S8.jpg`). Remaining faults: a pale flat talus wedge, flat-plate islands, a straight spit at S8. Spec: `docs/VICFALLS_SPEC.md` §7.4 a/b. Pose S8 = (300, 420, −520), yaw 35, pitch 32, fov 55 via `Verify.ShotCam`.

- Islands become low mounds with reeds; break the spit into a ragged edge; give the talus wedge rock detail and shading (no flat pale plane).
- Do not regress S4/S6 or the chase views. Mbare/VF perf budget: +40 batches.
- **Proof:** `FZ_A133_S8.jpg` plus S4/S6/chase regression shots. Target rating 7.

**Cap:** 90 min.

### [x] R-F1: Review gate (F1 + F2 + F-A133) — DONE (see result line)

**Gate result (R-F1, reviewer, fresh Editor, captures `Screenshots/RV_RF1_*.jpg`):** F1 PASS-WITH-NOTES · F2 PASS-WITH-NOTES · F-A133 PASS (A133 7 → DONE). P0-5 a/b/c/d PASS (card: no HUD, grid slot P4 OF 6, rival K. ASANTE + chip, PODIUM PAYS 5,000/3,500/2,500, all caps, 3 chips; +0.43 s HUD alpha 1 + gantry). P0-1 a PASS (HUD 0 at +1 s, front 3/4 results cam 30°), b PASS (3 items + TOTAL pill H2+ at +3.5 s), c PASS (LEVEL 2 amber ~44 px), d PASS, e PASS (rows 6); ResultsSkip PASS (Enter #1 skips, #2 not consumed). P0-4 a PASS-WITH-NOTE (41 texts, min 20 px, 0 off-plate; but the gauge face is translucent: on Mbare the kerb stripes show through behind 120/200/240), b PASS, c PASS (READY, Savanna + Mbare), d PASS (Hud); lit TCS chip now captured (`RV_RF1_P0-4_tcs_lit.jpg`, amber). P1-5 toast PASS (1 on screen = FINAL LAP, 2 queued). Fix made: WRONG WAY plate moved from y 324–436 (inside the 300–620 band) to the top slot y 186–298 (WrongWay test PASS). Tests: MenuFlow, GarageRoster, Hud, Cameras, NameTags (posBad 0, memory check PASS), WrongWay, EventCard ×2, ResultsRace/At/Skip, HudMidRace ×2, ToastBurst PASS; OutOfBounds per-track pass; Race3Laps VF (P5), Savanna (P4), Mbare (P3) all finished 3 laps (the pass flag itself was cut off by my output trimming — re-confirm at the next gate); 0 console errors. Perf (Editor, PerfRace 600, VF): batchesMax 2946 → 2970 (+24, budget +40) PASS; p95 31.9 ms (Editor under swap; PerfRace's own pass flag false on time, not batches). Owner PlayerPrefs restored byte-identical after the Editor quit (10 test keys deleted, credits 400,875).

**FIX items from R-F1 (for F-FIX before R-F2):**
- FIX-RF1-1 (**owner data, high**): Play-mode tests write the owner's **Cloud Save**. `RaceRecords.Save()` pushes the whole local slot via `PlayerSave.SaveAsync` and the Editor is signed in (UGS session token in prefs); tests then restore PlayerPrefs only. Local credits reached 436,000 during this gate vs the owner's 400,875, and `SyncFromCloud` keeps the max credits, so the owner may receive test credits on the next sync. Fix: a Verify-only switch that stubs cloud save/load (e.g. `RaceRecords.CloudEnabled = false` set by every Verify entry), then ask the owner about the cloud slot. Nothing in Cloud Save was touched by the reviewer.
- FIX-RF1-2: `QuickWins.LapToasts` TT half fails — **not caused by F2**. `RaceManager.LoadCloudBest()` pulls the owner's cloud Savanna TT record (42.71) back over the test's 999 reset, so no PB happens (`ttPbs 0`). Same root cause as FIX-RF1-1 (expired premise: the test assumes signed out). Race half PASS.
- FIX-RF1-3: gauge face plate alpha → ≥ 0.6 (road shows through behind the numerals on Mbare).
- FIX-RF1-4: at +1.0 s the TOTAL pill shows as an empty solid amber block before its beat; hide it until the TOTAL line.
- Note: CLEAN RACE and UNLOCKED beats are still not built (no system yet). VF haze bowl reads as a hard band when looking up from the gorge (not on the race line).

The reviewer works in a fresh Editor:
1. Re-rate the BP acceptance lines from the `FZ_*` captures.
2. Run the full regression.
3. Run Editor perf on Mbare against the R13 baseline. The budget is +20 batches for UI.
4. Push.

No app build at this gate. Send-backs go to F-FIX before R-F2.

### [x] TV-RESEARCH (DONE 07:2x; docs/research/TRACK_VIEWS_PLAN.md; view scores MB 5.6 SV 5.6 VF 6.1 CT 6.0): track views (owner 07:10: "make the tracks look great views ... do that next and implement that on all tracks")

A Unity-free research agent is writing `docs/research/TRACK_VIEWS_PLAN.md`: view principles with sources, per-track scores and changes, and builder batches TV-0 (shared), TV-MB, TV-SV, TV-VF, TV-CT and a TV-R gate.

### [ ] TV batches: track views on all 4 tracks (run NEXT, right after R-F1, before F3)

Use the batch cards from `TRACK_VIEWS_PLAN.md`, one Unity builder at a time, ≤ 120 min each, with perf budgets per track. Gate TV-R, then rebuild the app. F3–F5 continue after TV-R.

- [x] **TV-0 DONE** (17:0x Dec 2): TrackViews shot table + `Verify.TvShots` (24 `TV_BASE_*` baselines), `TrackViews.Audit` (lap with a landmark ahead: Mbare 59 %, Savanna 67 %, VF 30 %, CT 39 %), Band/Skirt + `Sunscar/FarSilhouette` (Savanna test band off), `Sunscar/HeightFog` full-screen pass (PC + Medium on, Low off; neutral on all tracks; A/B Δ ≈ 0 ms on Mbare). Open: MenuFlow navOk failed twice (pointer not parked; re-check in TV-R). Next: TV-MB.
- [~] **TV-MB PARTIAL** (17:3x Dec 2): L1 light (21.5°, yaw 145, `B05ToSun(track)`), G1 grade, H1 two bands + skirt + far kopje, A1 fog (exp² 0.0012 cool + height fog 0.0007 warm), W1 Musika CBD cluster, R1 roofscape (51k tris); K1/S1 skipped. Audit 59 → 90 %. Self mean 6.25 (target 8): shadows don't read on the tar, far kopje too pale, near band weak. Editor batches max 2,200 (> 2,150, pre-existing: views-off 2,188–2,201); fog Δ +0.09 ms. MenuFlow navOk still FAIL.
- [~] **TV-MB2 PARTIAL** (00:0x Dec 3): road rectangle = `Repair Patch` decal (#6A5E58), fixed (#2C2926, alpha ≤ 0.70); shadows rendered all along but the ambient swamped the key → Mbare key 3.6, ambient ×0.4/0.55/0.7, post +0.25: shadows read, tar near-black. Sky exposure 0.85 + split-tone softened: MB-2 cream glow remains (HDRI clouds). Far kopje/near band darker, but both are still pale/weak (the height fog creams the kopje base). K1 not done. Self mean 6.25 → 6.33: the TV-R gate is NOT met. Next: tar albedo/exposure balance, HDRI yaw offset, exclude FarSilhouette from the height fog (stencil) or lower its maxOpacity, K1.
- [~] **TV-SV PARTIAL** (19:4x Dec 2): step 0 shared fix: far silhouettes (`Sunscar/FarSilhouette`, `Sunscar/BackdropRock`) write stencil bit 64, the `SunscarHeightFog` pass skips it (feature `bindDepthStencilAttachment`), and they apply the same fog themselves through `SrHeightFog.hlsl` × a per-material `_HeightFog` weight (default 1 = old output). Mbare weights near 0.6 / far 0.35 / far kopje 0.3: MB-6 far kopje cream → light grey (small gain). Savanna: L1 (14° key, yaw 150, key 3.4, ambient cut; plains_sunset rejected for a flat sepia sky → waterkloof fallback 0.9), G1, H1 (low ring + hero inselberg 180 m on the main-straight VP + W/SW rises 140/130 m, smoother crests, warm/violet colours, warm fog #D8CDB8 0.0011), A1 (height fog #E2C9A0 0.0008/15 m, inscatter 0.85) done; M1 partial (crest acacias only); D1/C1 skipped. Audit 67 % → 98 %. Self mean 6.9 (gate 7.5 NOT met). Next: near ring/ground reads as sand dunes (needs dry-grass olive tones + bush texture), tar still dark (lum < 0.18), bright cloud field toward the sun at SV-08/chase_300, M1 groves, D1, C1.
- [~] **TV-VF PARTIAL** (18:4x Dec 2): no rebuild; `TrackViews.VfViews()` (root `TV-VF Views`, via `TrackViews.ApplyVicFalls`). P1: 2 tall back plume cards (top 440-480 m) + a 3-card downwind drift trail to the NW (dry-season SE wind), soft vertex-alpha cards on `Sunscar/FarSilhouette` (skirt mode, fog bias 0.08). H1: far band r 1250-1500 around the circuit centre (S→W→N only) + skirt r 1560. A1: VF height fog #E8EEF0 base y −110 falloff 25 (≈7 %/km on the plateau) + spray-box volume 0.0003. S1: 4 cumulus (body + 2 lobes) W/SW/S/NW; exp² fog #B7C7D3 → #CFD8DE. G1: local wet Volume on the Rainforest only (global grade NOT changed: hero risk). W1 + B1 skipped. **Audit 30 % → 67 % (plume 25 → 64 %)**; 80 % is out of reach while the plume stays at the falls: Cliffside / Mopane / Big Tree / early Kalahari head west with the falls behind (d 275-650, 750-950, 975-1250). Self mean 6.4 (gate 7.5 NOT met). Next: VF-5 heads north into the sun glare (needs a sun-yaw/HDRI decision, not allowed here); cumulus read a little sticker-like; plan's far band r 1.6-1.95 km is past the 2 km far plane (the B04 Haze Floor dome needs that plane — raising it shows the dome walls).
- [~] **TV-CT PARTIAL** (19:3x Dec 2): L1 sun 20° WNW + `CtToSun` reads `Skies` + key 2.4 / ambient ×0.6, HDRI → syferfontein clear sky (aristea's overcast half creamed every west/south frame), G1 grade, S1 shore −214 → −188 + 0.7 m sea parapet on Chapman's (catch fence kept) + fewer shore rocks/pines, H1 Twelve Apostles ridge + Sentinel headland + foothills + sea skirt + fog #A9C4DE, Green Point lighthouse at the Chapman's VP. Audit 39 → 79 %. Self mean 5.9 → 6.75 (gate 7.5 not met: sea < 12 % on CT-6, F1/B1/T1 not done, west-heading sun glow). OutOfBounds 4/4, Race3Laps CT + SV PASS; MenuFlow FAIL on carOk. Stopped on disk < 3 GB.
- [~] **TV-P PARTIAL** (20:5x Dec 2): no-disc clear sky for VF + CT (`hdri_clamp_sun.py`, `HDVisuals.SkyOnly`), VF drift bank + western bushfire smoke, Mbare tar floor 0.05 + sky rotOffset 90 + darker far kopje / near band, CT Table Mountain fill, Savanna far bushveld ground blend + lighter haze + sky exposure 0.78, B13 boards box-tested against scenery (CT 36 → 21, VF 24 → 23), owner Chibuku billboard on the Musika straight (prototype art, git-ignored). Means MB 6.83, SV 7.4, VF 7.14, CT 6.92; below 6.5: CT-2 (shot pose looks 94° away from Table Mountain: move it to ~d 450). All tests PASS incl. MenuFlow.
- [ ] TV-CT2 (fix pass): F1 Harbour Bend postcard, lowered foreshore / armco on Chapman's for sea ≥ 12 %, B1 Bo-Kaap frame, T1 switchback slope, sun glow at d ~1800
- [x] **TV-R gate DONE** (21:3x Dec 2): reviewer means MB 6.75 FAIL, SV 7.3 FAIL, VF 6.64 FAIL (VF-4/5/5b at 6), CT 7.0 FAIL vs the 7.5 gate; no regressions, all better than TV_BASE → shipped in the app. CT-2 shot moved to d 445 (7.5). Chibuku billboard + B13 Bo-Kaap board PASS. Menu cards replaced (MB-2, SV-5, VF-2, CT-3). Tests PASS except NameTags GC check (×2). Send-backs → TV-FIX below.
- [ ] TV-FIX (send-backs from TV-R): boost FX off in TvShots; MB horizon white strip + pale far kopje + cream cloud field; SV dune-like far ring/inselberg + ploughed bushveld rows + near-black tar; VF sticker cumulus + smoke smear + horizon skirt line + VF-3 white wedge + VF-5 landmark; CT white shapes behind foothills (CT-4/5) + CT-1 horizon band + CT-6 sea + tablecloth

### [ ] F3: Accessibility tab + first-run prompt + HUD toggles

Covers BP **P0-2**, plus WL #5 (toggles) and WL #6.

**Settings tab**
- Add an `ACCESSIBILITY` entry to `SettingTabs`, inserted **before CREDITS**. Check that the Q/E tab tests still pass.
- Rows:
  - TEXT SIZE 100/115/130/150
  - HUD SCALE 80–130
  - HIGH CONTRAST
  - COLOUR-BLIND UI (Off/Deuter/Protan/Tritan, with a ▲▼ shape cue on deltas)
  - REDUCE MOTION
  - NOTIFICATION TIME 2/4/6 s
  - HUD ELEMENTS: standings, minimap, name tags, delta, braking line. Each is On/Off, plus an "only when braking" option for the line.

**Hooks**
- `UITheme` gets a TextScale multiplier.
- `PaletteUI` gets a colour-set swap.
- `UITween` and `ScreenTransition` honour ReduceMotion: OutBack → OutCubic, and the wipe becomes a 0.16 s fade.
- `RaceHUD` applies the toggles and HudScale to the root RectTransforms, not the canvas.

**First-run prompt:** an overlay card shown before Title when `sunscar.a11y.seen` is absent. Do **not** add a `Screen` enum value. Keep MenuFlow passing.

**Testing:** snapshot and restore the a11y keys too. The owner must not see the prompt again on their next launch unless it is new for them. Decide: show it once, and mark it seen during the tests' restore only if the owner's snapshot had it.

**Proof:** `FZ_P0-2_*`, covering acceptance lines (a)–(f).

**Cap:** 150 min.

### [ ] F4: The car is the hero + title + one-press continue

Covers BP **P0-3**, **P1-8**, plus WL #7.

**Composition**
- Reframe the camera so the car's full silhouette sits above the tile row on Main, Garage, Race setup and Settings.
- Tile height 220 → 168.
- Mask or fade the platform outline where it crosses UI.
- One brand mark per screen. Drop the top-left wordmark on Main.

**Title**
- Glyph-aware PRESS prompt.
- Footer at Caption size.
- Logo hand-off from the splash.

**Continue**
- On Main, a key hint `[R]/Ⓨ CONTINUE` relaunches the last setup through `StartQuickRace(...)` with the stored prefs.
- **Do not add or reorder tiles.** Index 2 must stay GARAGE (MenuFlow).

**Proof:** `FZ_P0-3_*` on main, garage and race setup (wheels visible, no outline crossing glass, one logo), and `FZ_P1-8_title`.

**Cap:** 120 min.

### [ ] F5: Show the consequence before you commit

Covers BP **P1-1**, **P1-7**, plus WL #3 and #4.

**Garage**
- An SR rating next to the class chip ("D 412").
- 5 StatBars on every Garage tab, with ghost deltas when browsing.

**Race setup**
- The info panel adds REWARDS P1/P2/P3 and a difficulty bonus line, plus a 6-chip opponent strip.
- One focus signal on track cards: drop the amber rail.
- Add a CAR row **after LAPS, before START**. First check the plan §4.5 row semantics and any Verify that indexes START. If a test indexes START, put the car as a line in the info panel instead.

**Rewind (WL #3)**
- Unlimited on the Beginner and Standard assist presets. Pro keeps 3 with a payout bonus.
- Records flag "rewind used".
- This is reversible. Put it behind `GameSettings`, defaulting to the new behaviour, and **list it for the owner's OK**.

**Payout multiplier (WL #4):** show a live multiplier next to DIFFICULTY and each ASSIST row.

**Proof:** `FZ_P1-1_*` and `FZ_P1-7_*`.

**Cap:** 120 min.

### [ ] R-F2: Final gate + rebuild (by 17:30)

1. Gate F3–F5 and any F-FIX.
2. Run the full regression on all 4 tracks.
3. Restore the owner's PlayerPrefs.
4. Rebuild `Builds/SunscarRun.app`.
5. Run player perf on Medium with AC power, Editor idle. The target is 60 fps on all 4 tracks.
6. Write a **"Forza day summary"** at the top of `OVERNIGHT_LOG.md`:
   - what changed
   - before/after capture pairs
   - which BP items are done
   - the owner decisions below
7. Push.

---

### [x] RADIO: in-race music radio (Dec 2, 22:3x–22:5x)

Applied `RadioStaging/` per its INTEGRATION.md: `Audio/RaceRadio.cs` + `Audio/RadioTracks.cs`, `RaceManager.Start` attaches it, RaceHUD `CalloutShowing` duck, Settings → AUDIO rows RADIO / RADIO VOLUME (`sunscar.radio.on`, `sunscar.radio.volume`), new `Driving/RadioNext` (N, pad D-pad up; NEXT SONG rebind row, pause rail hint). 6 songs in git-ignored `Resources/Music/` (Streaming, Vorbis 0.7; 5 are prototype-only, see CREDITS). Tests PASS: VerifyRadio.Radio, InputMap (70 bindings), RebindPersist, SettingsRowsUI + Check, AudioLayers, Hud, HudGC, MenuFlow, ToastBurst, WrongWay, Race3Laps Savanna. Mix: radio 8–10 dB under the engine + world at mixTrim 0.8 (kept). Card: `Screenshots/RADIO_card.jpg`. **Owner to confirm:** the two song names (Pullo credits, Hulengende/Dhaza order), and that copyrighted songs never ship in a public build.

---

## Stretch (only if R-F2 can still finish by 17:30)

### [ ] F6: Celebration + hub progress

Covers BP **P1-2** (car reveal beat on switch), **P1-3** (NEXT UP on the RACE tile, XP bar in TopBadges, CAREER progress teaser) and **P1-4 partial** (pause: DoF blur, hide the HUD, CONTROLS as a hint grid).

Do **not** add the SETTINGS item, because that changes `PauseMenuText`. It waits for the owner.

**Cap:** 90 min.

### [ ] F7: D8 drift scoring + chain readout

Covers BP **P1-6** and WL #9.

- Use the staged `AgentScripts/Staging/Drift/` code.
- The centre-low chain readout uses our own move names (SLIDE, NEAR MISS, KOMBI DODGE).
- Points bank on a clean end. A crash means LOST.

**Cap:** 120 min.

### [ ] F8: Credits redesign + loading stakes

Covers BP **P2-4** (no URL hashes, role groups) and **P2-6** (sharp loading art, 8 px bar, grid slot and payouts on the loading card).

**Cap:** 60 min.

---

## Not today (owner decisions first)

These are listed in the summary for the owner:

1. **Pause SETTINGS item:** extends `PauseMenuText` to `RESUME|*RESTART|SETTINGS|QUIT TO MENU`. Is it OK to change the test?
2. **Unlimited rewind on Beginner/Standard (F5):** keep it or revert?
3. **Upgrades / car progression (BP P2-3, WL #10):** do we want it, and is it per-car level (FM2023) or credits-only (FH)?
4. **Career ladder (WL #11):** "Mbare Underground → Zambezi GP → Atlantic". Approve the structure?
5. **Livery editor v1 (BP P2-2), paint finishes (BP P2-1), Sunscar FM radio (WL #14)** — radio part DONE as RADIO (see above); livery/finishes still open
6. ~~A133~~: owner said fix it (now batch F-A133).

---

## Heartbeat

Every 30 min, append a line to `OVERNIGHT_LOG.md` in this form:

`HH:MM Dec 2 — Forza heartbeat: <batch> running. <battery>; <disk>`

At each heartbeat:
- Check `pgrep -x "Sunscar Run"` (the owner's app).
- Check free disk.
- Check swap.
