# D7 quick wins · D8 drift scoring mode (+ Spin Arena sketch)

Prep for a builder agent, 2026-11-29. Nothing here has run in Unity, and no file under `Assets/` was touched. The code is staged in `AgentScripts/Staging/QuickWins/` (D7) and `AgentScripts/Staging/Drift/` (D8).

What has been checked:
- The pure rules pass 51 headless checks on the Unity-bundled .NET 6. Seven deliberate code mutants are each caught.
- All the code compiles with Unity's Roslyn in six patch orders, with Editor and player defines, alongside the staged D4–D6 patches (§6).

Sources:
- RESEARCH_RACING_POLISH §4 #10–#12, §5 and §6.1
- UI_POLISH_PLAN §4.5, §4.9 and §4.11
- DAY_BACKLOG
- FEEL_GHOST_PLAN §3.4
- CONTROLS_ASSISTS_PLAN §4
- the current scripts

---

## 0. Summary for the builder

- **No BuildScene change and no scene rebuild.** Every new piece is created at runtime:
  - `RaceHUD.Start` calls `QuickWins.Attach(…)`.
  - `RaceManager.Start` calls `DriftMode.Attach(this)` when the mode is Drift.
- **Patches:**
  - D7 patches 1 file: `RaceHUD`.
  - D8 patches 6 files: `TrackConfig`, `RaceRecords`, `RaceManager`, `RaceHUD`, `MainMenu` and `GridIntro`. There is 1 more D8 patch for the D5 file `RewindSystem`, to apply once D5 is in.
  - None of these overlaps a D4–D6 hunk. D7 and D8 both patch RaceHUD; the two diffs apply in either order.
- **New folders:**
  - `Assets/SunscarRun/Scripts/QuickWins/`: 6 files.
  - `Assets/SunscarRun/Scripts/Drift/`: 4 files.
- **Tests:**
  - `VerifyQuickWins.cs`: 6 entries.
  - `VerifyDrift.cs`: 7 entries.
  - The headless `Tests/*LogicTests.cs` files run in `check.sh`.
- **Input:** no new input. No file polls `Keyboard.current` or `Gamepad.current`, which keeps the D6 rule; `check.sh` enforces it.

---

## 1. D7: the five quick wins

### 1.1 How they were chosen

These research items are excluded because D4–D6 already cover them:

| Item | Covered by |
|---|---|
| Deoccluder | D4 |
| Speed shake | D4 |
| Motion blur | D4 |
| Rumble | D6 |
| Steering curve | D6 |
| Colour-safe splits | D6 (the line colours, plus the ± sign already shown) |

These are excluded because D2 already did them, which the code confirms:

| Item | Where it is |
|---|---|
| FINAL LAP call-out and toast | `RaceHUD.OnLap` |
| Purple best-sector splits | `OnSplit` kind 2 |
| Minimap | `MinimapView` |
| Track-name card | `GridIntro` |

**The five picked:**
1. **WRONG WAY warning.** UI_POLISH_PLAN §4.9 specifies it, but it was never built.
2. **Correct lap toasts: PERSONAL BEST and NEW LAP RECORD with a delta.** This fixes a real bug, described in §1.3.
3. **Rival callouts.** For example "TENDAI 0.8 S BEHIND".
4. **AI name tags.**
5. **Podium confetti.** UI_POLISH_PLAN §4.11 says "(exists)", but no code has it; only Palette mentions confetti.

**Deferred:**
- **False-start penalty.** The car's input is off during the countdown, so detecting it needs the pre-GO throttle from D6's `DriverInput`. After D6 this is roughly 20 lines: read `car.Driver.Throttle` while `CountdownLeft < 0.3`, then apply a 1 s power cut and a toast.
- **Headlights at dusk and fictional plates.** Both need art and per-model anchor points.
- **AI brake lights.** These depend on each model's materials.

### 1.2 Files (`Staging/QuickWins/`)

| File | What it does |
|---|---|
| `Runtime/QuickWinRules.cs` | The pure rules (no UnityEngine): `WrongWayDetector`, `LapToastRules`, `RivalCalloutRules` (+ `ShortName`), `ConfettiRule` |
| `Runtime/QuickWins.cs` | `Attach(hud, hudCanvas, loop, car, tracker)` builds the parts. `QuickWins.Current` exposes them for the tests |
| `Runtime/WrongWayWarning.cs` | Glass chip, centre (0, 160), "WRONG WAY" in Redline H1, 3 Hz blink, `UISfx.Error` on show |
| `Runtime/RivalCallouts.cs` | Its own third toast slot at (−48, −292) top-right, so lap toasts never push it out |
| `Runtime/NameTags.cs` | One glass pill per AI car ("P2  TENDAI" + a livery bar), drawn under every other HUD plate |
| `Runtime/PodiumConfetti.cs` | Pool of 140 uGUI flakes in the flag colours plus amber and white, on its own canvas (sorting 10) |
| `patches/RaceHUD.diff` | The only D7 edit to game code |
| `VerifyQuickWins.cs` | Play-mode checks (§5) |
| `Tests/QuickWinsLogicTests.cs` | 26 headless checks |
| `check.sh` | Compile matrix + logic tests for D7 and D8 |

### 1.3 Each win: rules and patch notes

**1. WRONG WAY**
- **When it shows:** the car is driven *forward* (signed `CarController.Speed` > 5 m/s) with `dot(flat heading, TrackPath.TangentAt)` < −0.5 for 1.5 s.
- **When it clears:** the dot stays above 0 for 0.5 s.
- **What never triggers it:** reversing out of a wall, a sideways slide, or crawling below 5 m/s (the headless tests cover all three).
- **Pause and other states:** it is off in pause and in every state except Running.
- **Suppression:** `suppressed = true` turns it off for the arena (§4).

**2. Lap toasts.** The current `RaceHUD.OnLap` cannot show NEW RECORD mid-race, because `RaceManager.NewBest` is only set in `FinishPlayer`. Its FASTEST LAP toast fires when you beat your *own saved record*, and never when you set the fastest lap of the field.

The patch replaces those two lines with `LapToast(t)` → `LapToastRules.Pick`:

| Mode | Condition | Toast |
|---|---|---|
| Time Trial | `PersonalBests` went up, with a previous PB | **PERSONAL BEST** `1:22.08   -0.42`, Purple, StingRecord |
| Time Trial | `PersonalBests` went up, first time on this track | **TIME SET** |
| Race | Lap beats min(record at race start, your best this race) | **NEW LAP RECORD** `… -1.00`, Amber, StingRecord |
| Race | Otherwise, it beats your best and every other car's best, and there is more than 1 car | **FASTEST LAP** with delta, Purple |
| Other solo modes (Drift) | — | None |

The patch also:
- makes `ShowToast` public;
- adds `LastToast` ("TITLE|SUB") for the tests;
- caches the baselines at the end of `Start`, where `RaceManager.Start` has already run because of execution order −50.

The D5 rewind guard still works: a rewound Time Trial lap does not raise `PersonalBests`, so it shows no toast.

**3. Rival callouts** (Circuit Race only)
- **Sampling:** 4 Hz. The gaps use the leaderboard formula: progress difference ÷ max(15 m/s, the trailing car's speed).
- **Arming:** a rival arms when its gap is ≥ 1.5 s.
- **Firing:** it fires when an armed rival is under 1.0 s:
  - car behind: **"TENDAI  0.8 S BEHIND · DEFEND"**, Negative rail;
  - car ahead: **"KWAME  0.9 S AHEAD · CHASE"**, Positive rail.
- **Limits:**
  - one callout per 8 s;
  - none in the first 8 s;
  - the car you just passed is silent, because it was never armed.
- **Names:** `ShortName` turns "Tendai \"Tidza\" Moyo" into "TENDAI".

**4. Name tags** (Circuit Race only)
- **Placement:** each tag sits 1.75 m above the car.
- **Scale:** 1.0 → 0.7 with distance.
- **Fade:** it fades out over 60–90 m.
- **Hidden when:**
  - the car is closer than 7 m (it would cover the car you are fighting);
  - the car is behind the camera;
  - a wall is in the way (a round-robin linecast against static colliders, 10 per second in total);
  - the game is paused or the player has finished.
- **Per-frame cost:** only position and alpha change each frame. `SetText("P{0}", pos)` runs only when the position changes, so there is no garbage.
- **Setting:** `sunscar.nameTags` (default on). The Settings → DISPLAY row for the UI owner:
  ```csharp
  Choice(1, "NAME TAGS", "Driver names and positions over the other cars.", () => NameTags.On ? "‹  ON  ›" : "‹  OFF  ›", d => NameTags.On = !NameTags.On);
  ```

**5. Podium confetti**
- **When it fires:** once per scene, 0.35 s after the results appear:
  - in a race, for P1–P3;
  - in Time Trial or Drift, only for a new best or a new medal or star.
- **Motion:** cannons at the top corners plus a curtain across the top. Gravity is mostly cancelled by drag, there is flutter and spin, and each flake lives 3.8 s.
- **Timing and cost:** it runs on unscaled time and allocates nothing after `Awake`.
- **Why its own root canvas:** a nested canvas ignores `sortingOrder`.

### 1.4 The patch (`patches/RaceHUD.diff`, +43 / −3)

| Where | Change |
|---|---|
| End of `Start` | Baselines for the lap toasts, then `QuickWins.Attach(this, hudRoot, loop, car, tracker);` |
| `OnLap` | The two toast lines become `LapToast(t);`; the new `LapToast` method and its 4 fields follow `OnLap` |
| `ShowToast` | `public`. It sets `LastToast`, which is test-only and guarded with `#if UNITY_EDITOR \|\| DEVELOPMENT_BUILD` like the HUD's other test members. `DriftHUD.LastPopup` is guarded the same way |

---

## 2. D8: Drift mode

### 2.1 Game design

**Format:**
- A new **DRIFT** value on the Quick Race MODE row: RACE → TIME TRIAL → DRIFT.
- The run uses any of the four circuits. Savanna is the recommended first track because of its wide flowing layout.
- It is solo: the AI is removed, as in Time Trial.
- Laps are unlimited. A **90 s clock** starts at GO (`DriftMode.RunSeconds`).
- END SESSION on the pause rail also ends the run.
- Rewind is off in Drift (§2.5).

**Scoring** (`DriftScoring`, pure C#, stepped from `FixedUpdate`, so it is independent of frame rate and time scale):

| Rule | Value |
|---|---|
| A drift | \|slip angle\| ≥ **15°** at ≥ **40 km/h**, on the ground, ≤ 110° (own ±180° slip from the Rigidbody; `CarController.SlipAngleDeg` reads 0 when rolling backwards) |
| Raw points per second | 400 × angle factor (0.25 at 15° → 1.0 at 45°+) × speed factor (km/h ÷ 100, clamped 0.4–2.0) |
| Grace | A lapse under 0.5 s (a flick at the apex) is the same drift |
| **Combo timer** | 2.0 s after a drift ends. A new drift before it empties **links** at multiplier +1 |
| Hold bonus | +1 multiplier for every 2 s of one held drift. Cap ×10 |
| **Bank** | When the combo timer empties: banked += round(raw) × multiplier. Banked points are never lost |
| **Break** | A **wall hit**, a **spin** (> 110°) or a reset loses the unbanked chain and resets ×1 |
| Wall hit | Non-car contact with a mostly horizontal normal at ≥ 3 m/s, or a scrape at ≥ 6 m/s for 0.25 s (the same filter as ImpactFX, with a lower floor) |
| Buzzer | The clock or END SESSION banks an open chain |

**Records and rewards:**
- **Records:** per track and car, in `RaceRecords` mode id `"Drift"`:
  - `bestScore` and `bestCombo` are new, additive fields on `TrackRecord`, so old saves read 0 and no migration is needed;
  - the existing `medal` field holds the stars, 0–3;
  - the cloud merge takes the max of each.
- **Stars:** provisional, for a 90 s run:

  | Track | Bronze | Silver | Gold |
  |---|---|---|---|
  | Savanna | 10k | 25k | 45k |
  | Mbare | 9k | 22k | 40k |
  | Other tracks | 10k | 24k | 42k |

  Retune them from playtests. `VerifyDrift.Calibrate` reports what the grip autopilot scores, as a floor.
- **Credits:**
  - 10 % of the score, capped at 5,000;
  - 1,000 for beating a previous record;
  - each new star pays the Time Trial medal amounts (500 / 1,000 / 2,000), once.
- **Result:** `Won` means at least 1 star, which feeds XP and confetti.

### 2.2 HUD (UI kit: `UIShapes`, `UITheme`, `SlantBanner`, `PaletteUI`; own canvas at sorting 1)

**Top-centre slanted banner: SCORE · TIME LEFT · BEST.** It replaces the RaceHUD banner, which the patch hides in Drift along with the BEST/LAST lap plate.
- SCORE rolls up to the banked total in about 0.4 s.
- BEST turns **Purple** once this run is ahead of the record.
- TIME LEFT turns Redline for the last 10 s, with a tick and a punch on each of the last 5 s.

**Combo cluster, bottom centre (0, 220):** glass, 560 × 128. It holds:
- the pending points "+12,450" (Number, 66 px);
- an amber **×N** chip, which punches on each step;
- the angle readout "38°  ANGLE", which reads "LINK THE NEXT DRIFT" between drifts;
- the combo bar, which drains and turns Redline under 30 %.

The cluster fades in and out with the chain.

**Popups** (5 pooled, centre, rising and fading over 1.1 s):

| Popup | Colour | Sound |
|---|---|---|
| DRIFT! | White | — |
| ×N | Amber | `Tab` with rising pitch |
| BANKED +n | Positive | `CashTotal` |
| COMBO BROKEN −n / SPUN OUT / RESET | Negative | `Error` + a shake |

**Formatting:** numbers are written into a reused `char[]` with thousands separators, so there is no per-frame garbage. Only the test string `LastPopup` allocates, once per event.

**Visibility:** the HUD is hidden in pause and on the results screen.

**Results:** RaceHUD shows them through the patch:
- title **NEW DRIFT RECORD!**, **GOLD DRIFT**, or **RUN OVER**;
- subtitle `DRIFT · TRACK · SCORE n · BEST n · TOP COMBO n`;
- the table's time column reads `12,450 pts`.

### 2.3 Files (`Staging/Drift/`)

| File | What it does |
|---|---|
| `Runtime/DriftScoring.cs` | Pure rules plus events (`ChainStarted`, `MultiplierUp`, `ChainBanked`, `ChainBroken`) |
| `Runtime/DriftScorer.cs` | On the player car: its own slip angle, wall and scrape collisions, teleport detection, and `Step` in `FixedUpdate` |
| `Runtime/DriftMode.cs` | `Attach(rm)` adds the scorer and the HUD; runs the clock → `rm.EndSession()`; `Finalise(rm, …)` is called by RaceManager |
| `Runtime/DriftHUD.cs` | §2.2 |
| `patches/*.diff` | §2.4 |
| `patches/feel/RewindSystem.diff` | For the D5 file once it is integrated |
| `VerifyDrift.cs` | Play-mode checks (§5) |
| `Tests/DriftLogicTests.cs` | 25 headless checks |
| `check.sh` | Calls `QuickWins/check.sh` |

### 2.4 Exact patches (apply from the project root with `patch -p1 < …`)

| File | Edit |
|---|---|
| `TrackConfig.cs` | `enum RaceMode { CircuitRace, TimeTrial, Drift }`. Append only, because the menu saves the int |
| `RaceRecords.cs` | `TrackRecord.bestScore`, `bestCombo`; `DriftId = "Drift"`; `ModeId` maps Drift; `DriftStars(track)` and `DriftStarsFor(track, score)`; `SyncFromCloud` merges the max of both new fields |
| `RaceManager.cs` | See the list below the table |
| `RaceHUD.cs` | See the list below the table |
| `MainMenu.cs` | See the list below the table |
| `GridIntro.cs` | The mode line reads `DRIFT · 90 S` |
| `feel/RewindSystem.cs` (after D5) | `MaxUses = manager.Solo ? timeTrialUses : circuitRaceUses;` |

**RaceManager.cs:**
- New `Drift` and `Solo` (≠ CircuitRace) properties.
- New `DriftScore`, `DriftBestChain`, `DriftMaxMultiplier` and `DriftStars` properties.
- `Awake`: every solo mode removes the AI, and only Time Trial reads `TimeTrialLaps`.
- `Unlimited`, `EndSession` and `PauseItems` (END SESSION) now use `Solo`.
- `Start`: `if (Drift) DriftMode.Attach(this);` after `CreditsBefore`.
- `OnCheckpoint`: Drift laps are not lap records.
- `FinishPlayer`: `if (Drift) FinishDrift(); else if (TimeTrial) …`. `FinishDrift` is new (§2.1, rewards).

**RaceHUD.cs:**
- `tt = loop.Solo`.
- Drift hides the banner and the lap plate.
- The lap call-out uses `!loop.Solo`.
- The intro, pause and results text are Drift-aware.
- The results time column shows `pts`.

**MainMenu.cs:**
- The `KMode` clamp becomes 0..2.
- The MODE row cycles with dx: −1 goes back.
- New `ModeTitle()` for the 3 title sites.
- The record line reads `BEST DRIFT 45,210 · GOLD`.
- The mode value is `‹  DRIFT  ›` with the line "Chain drifts for points · 90 s".
- The loading-card text reads `DRIFT · 90 S`.
- `RowVisible` already hides DIFFICULTY and LAPS for every non-race mode.

**Compatibility:**
- **MenuFlow:** the D2 contract still holds. Only the Quick Race MODE value changes; the indices, screens and `StartQuickRace` signature are the same.
- **D6 hunks:** the D6 `MainMenu.diff` (Update) and `RaceManager.diff` (using, `ApplyAssists`, Update) hunks are untouched. Both orders were tested.
- **If MainMenu has drifted:** hand-apply the edits using the anchors quoted in the diff.

### 2.5 Interplay with D4–D6

- **Rewind (D5).** Without the follow-up patch Drift would get 3 rewinds, and rewinding does not rewind the score, so a player could re-score the same drift. Apply `Drift/patches/feel/RewindSystem.diff` after D5 and the D6 feel patches; they touch other lines.
- **Ghost (D5).** It records and plays only when `TimeTrial` is true, so it is off in Drift. That is fine.
- **Input (D6).** Nothing new to bind. A "drift-hold assist" (research #10, the PD yaw torque) would belong in `AssistSettings`. It is not built: tune the mode first.
- **NitroSystem** already refills while drifting (8 %/s), so boost-into-drift play works with no change.

---

## 3. Integration steps (builder; the Editor is yours)

**Step 1. D4–D6 first, if they are scheduled first.** Run the steps in FEEL_GHOST_PLAN §4 and CONTROLS_ASSISTS_PLAN §6. The D7/D8 patches apply either way: combos E and F in §6.

**Step 2. D7:**
1. Run `patch -p1 < AgentScripts/Staging/QuickWins/patches/RaceHUD.diff`.
2. Copy `Staging/QuickWins/Runtime/*.cs` to `Assets/SunscarRun/Scripts/QuickWins/`.

**Step 3. D8:**
1. Apply `Staging/Drift/patches/{TrackConfig,RaceRecords,RaceManager,RaceHUD,MainMenu,GridIntro}.diff`.
2. If D5 is in, also apply `patches/feel/RewindSystem.diff`.
3. Copy `Staging/Drift/Runtime/*.cs` to `Assets/SunscarRun/Scripts/Drift/`.

**Step 4. No BuildScene change and no scene rebuild.** Both features attach at runtime, so a plain recompile is enough. Optional: add the NAME TAGS Settings row from §1.3.

**Step 5. Tests:**
1. Copy `VerifyQuickWins.cs` and `VerifyDrift.cs` to `AgentScripts/`.
2. Run the checks in §5.
3. Run the regression set: `Race3Laps` (4 tracks), `MenuFlow`, `TimeTrial`, `Hud`, `HudGC`, `PerfRace`, `Cameras`.
4. If D4/D5 are in, also run `VerifyFeel.Rewind`.

**Step 6. Results-screen QA by eye.** Check the following with `UIRaceShot` or `HudShot`:
- the WRONG WAY chip against the call-outs at (0, 120);
- the third toast slot under the other two;
- the name tags on Mbare's flats;
- the drift banner and combo cluster against the speedo and minimap.

**Step 7. Before R-final.** Both harnesses back up and restore `sunscar.records.v2`, which avoids R-D note 4 (tests that add credits). Still reset local progress as R-final says.

---

## 4. Spin Arena event: design sketch (plan only, not built)

**Name:** "Shay' iMoto Bowl". It is inspired by the South African spinning scene: Soweto, the 1980s, recognised by Motorsport South Africa since 2014. It is presented as the sport it is today, as RESEARCH §6.1 asks.

- **Arena.** A concrete bowl about 60 × 40 m, closed by tyre-wall barriers. Spectators stand *on top of* the walls, behind a fence line: crowd blocks reused from Mbare, plus a `Crowd` proximity bounce. There is a DJ booth and one entry gate.
  - It is a night event: sodium floodlights, warm haze, and the URP volume from `MbPost` with more bloom.
  - It is built as a `BuildScene.SpinArena()` primitive recipe, in the same style as Mbare's walls.
  - It has no checkpoints and no TrackPath. `WrongWayWarning.suppressed = true`, there are no name tags, and RaceManager runs a "lap" of 1 that never completes; it ends on the clock, like Drift.
- **Car.** The "Gush 325": fictional, boxy, a late-1980s rear-drive saloon. It has **no BMW name or badge**; the "325" is a nod, not a trademark.
  - It is a new `VehicleConfig` with low rear grip, a high-torque straight-six `EngineSynth` preset, a locked differential (`rearBias = 1`), a shorter top gear and a handbrake tuned for initiation.
  - TyreFX smoke limits are raised **in this scene only**, to about 3× the particles with a longer lifetime, plus a smoke-density budget check in `PerfRace`.
- **Routine.** 90 s, scored by three judge cards (0–10 each, shown at the end like gymnastics) built from `DriftScoring` plus four arena metrics:

| Category | Measure (reuses DriftScoring and the scorer's slip and yaw) |
|---|---|
| **Donut** | \|β\| > 60° with yaw rate ≥ 1.5 rad/s, centre drift < 3 m/s: time held × rotations |
| **Figure-8** | Two donuts of opposite yaw sign around the two centre markers, inside 8 s |
| **Smoke** | Time × rear wheelspin (rear slip > 0.5), capped so that standing still scores nothing |
| **Proximity** | 1/distance to the wall while \|β\| > 30°, 0.5–4 m; contact = a break, as in Drift |
| **Style (camera moment)** | Hold a button: the camera cuts to a cinematic side shot and the score ×1.5 while the drift holds. *The driver never leaves the car*: it is a nod to the scene's window stunts, shown by the camera only |

- **Crowd and sound.** The crowd's `AmbienceEmitter` gain follows the live score: louder, plus air-horn one-shots on each judge-card band. Sunscar FM's Joburg station plays amapiano or gqom when #8 exists.
- **Respect and credits.** An intro card credits the real sport and its official status. Sources are in RESEARCH §6.1. Consult spinners, paid and credited, on the event's language, music and car modifications before shipping. Do not frame its origin as a crime story.
- **Build order, about 2–3 days after D8:**
  1. A `SpinScoring` built on `DriftScoring`: a new class that owns the four arena metrics and the judge mapping, keeping the D8 rules intact.
  2. The arena recipe and the Gush 325 config.
  3. The judges' results card.
  4. `VerifySpin`: a scripted donut on the pad gives donut > 0 and ≥ 2 rotations; a figure-8 is detected; standing still with wheelspin gives 0 smoke points; a wall touch breaks the chain; the score is independent of time scale (within 5 %).

---

## 5. Acceptance checks

Run them in Play mode with `unity command script run --file AgentScripts/<File>.cs --entry <Class>.<Entry> --timeout 600`. Each returns JSON `{check, pass, metrics}`.

**VerifyQuickWins**

| Entry | Pass when |
|---|---|
| `WrongWay("SavannaCircuit")` | 0 frames shown during 20 s of autopilot. Flipped 180° and driven forward, the banner shows **≤ 2.0 s** after the car passes 5 m/s. Pause hides it. Turned back, it clears in **≤ 1.0 s** |
| `LapToasts("SavannaCircuit")` | With a 999 s fake PB, an autopilot Time Trial lap toasts `PERSONAL BEST|… -x.xx`. With a 999 s fake record, a 1-lap race toasts `NEW LAP RECORD|… -x.xx`. Records are restored |
| `Callouts("MbareStreet", 120)` | Every frame, `RivalCallouts.Measure` equals the board formula recomputed from PositionTracker (±0.05 s, ahead and behind). Callouts are ≥ 8 s apart, none in the first 8 s, and each names a driver in the field. The count is reported |
| `NameTags("MbareStreet")` | Tags == AI cars. Every drawn tag is within **2 px** of the projected roof point and in front of the camera. ≥ 95 % of the AI cars in view, 7–55 m away with line of sight, are drawn. Pause and `sunscar.nameTags = 0` show 0. GC on − off ≤ 64 B per frame |
| `Confetti("SavannaCircuit")` | `Burst()`: ≥ 80 % of the flakes alive at 0.5 s and 0 after lifetime + 1 s; burst GC − baseline ≤ 64 B per frame. 1-lap Easy race: `Fired == ConfettiRule(finish position, NewBest, NewMedal)` |
| `QuickWinsGC("MbareStreet")` | All D7 parts on − off ≤ 64 B per frame |

**VerifyDrift** (the scripted drifts run on a 2 km flat pad at x = +8000 that the harness makes)

| Entry | Pass when |
|---|---|
| `Drift()` | A handbrake drift from 95 km/h: chain seen with \|β\| ≥ 15°, **banks > 0 after the exit** with no break. The cluster showed `+n` and `×m`. The banner SCORE equals the banked total ("N0" format) within 1.5 s |
| `Wall()` | During an open chain a static wall is put 7 m ahead. A wall hit counts, **banked is unchanged, Pending = 0**, the chain is closed, and a `COMBO BROKEN` popup shows |
| `TimeScale()` | The same scripted drift at timeScale 1 and 2: both > 0 and **within 5 %** |
| `EndOfRun()` | A 14 s run ends on the clock (±0.35 s). `DriftScore` == the final banked total. The saved `bestScore` == score and survives a `ReloadLocal`. The results row has `pts`. Stars == `DriftStarsFor`. A 0-point second run keeps the record. Records are restored |
| `Menu()` | The MODE row steps RACE → TT → DRIFT → RACE (+1) and back (−1). `StartQuickRace("savanna", Drift, …)`: 1 racer, 1 car, 0 AIDriver, DriftMode and DriftHUD present, the race banner hidden, rewind MaxUses ≤ 0 (if D5 is in) |
| `DriftGC()` | During a drift, HUD and scorer on − off ≤ 64 B per frame |
| `Calibrate()` | Report only: the autopilot's 90 s scores per track next to the star thresholds |

**Headless, inside `check.sh`.** No Editor is needed:
- `QuickWinsLogicTests`: 26 checks.
- `DriftLogicTests`: 25 checks, including step-size independence at 30/50/100/120 Hz within 2 %. The measured scores were 7,876 / 7,908 / 7,896 / 7,876.

---

## 6. Compile check (done 2026-11-29; re-run before integrating)

Run `zsh AgentScripts/Staging/QuickWins/check.sh`, or the same thing through `Drift/check.sh`. Add `quick` to run only combo E.

**How it works:**
- It copies the game scripts to `$QW_TMP` (default `$TMPDIR/qw_check`) and patches them there. It never writes to `Assets/` or the other staging folders.
- It compiles with the Unity 6000.3.29f1 Roslyn (`-langversion:9.0`), with the Editor defines (plus `Verify.cs` and every staged `Verify*.cs`) and with the player defines.
- It runs the logic tests and greps for device polling.

| Combo | Order | Result |
|---|---|---|
| A | game + D7 | OK / OK |
| B | game + D8 | OK / OK |
| C | game + D7 + D8 | OK / OK |
| D | game + D8 + D7 | OK / OK |
| E | game + D4/D5 + D6 (+ D6 feel) + D7 + D8 + D8 feel | OK / OK |
| F | game + D7 + D8, then D4/D5 + D6 + D8 feel | OK / OK |

**Notes on the result:**
- The warnings are not from D7/D8: the existing `Verify.cs(1723)` CS0219 (Editor pass) and CS0162 in the player pass from the integrator's new `GridIntro.Skip` const.
- Apple's `patch` does not report offsets, so the content of each combo was confirmed with marker greps.
- **Mutation check:** 7 mutants (wall break no-op, no grace, no linking, a fixed dt, abs(speed) for wrong way, no cooldown, always armed) are each caught by at least one logic test. The first version of the cooldown test let its mutant through, and the test was tightened.
- **Integration was in progress while this was prepared.** D4's camera files had landed in `Scripts/Cameras/`, and RaceHUD and GridIntro had gained `#if UNITY_EDITOR || DEVELOPMENT_BUILD` guards. The RaceHUD and GridIntro diffs were regenerated against those files at the end.
- **How `check.sh` copes with a partial integration:**
  - it skips a patch that is already in the sources (reverse dry-run);
  - it keeps integrated runtime files (`cp -n`);
  - if `Scripts/Rewind/RewindSystem.cs` exists, it treats D4–D6 as already integrated.

---

## 7. Open choices for the owner

1. **Drift star thresholds.** They are guesses until a human plays: set them from 3–5 playtest runs per track.
2. **Drift run length.** 90 s is the default. Alternatives are 60 s, or "2 laps" for a FH-style drift zone.
3. **Drift credits.** 10 % of the score, capped at 5,000, which is about a P1 race. It may need a cap per day if it becomes the fastest way to earn.
4. **Name tags default.** On by default. Some players want a clean screen, and the Settings row exists for that.
5. **Next quick win after D6:** the false-start penalty (§1.1).
