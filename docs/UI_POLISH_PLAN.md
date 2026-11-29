# Sunscar Run — UI + UI Sound Polish Plan ("realistic, AAA")

Prepared 2026-11-29 for the Unity builder. Nothing here has touched `Assets/`, git or a running Editor.
Staged material:

- `UIStaging/` — fonts, icons, input glyphs, UI sounds, engine samples, garage 3D models. Not in git. Every file's source and licence is in `UIStaging/CREDITS.txt`.
- `AgentScripts/Staging/UI/*.cs` — the code skeleton, 10 files. Compiled clean on 2026-11-29 with Unity 6000.3's Roslyn (`-langversion:9.0`) against the project's current `Assembly-CSharp.dll`.

References: `~/Desktop/garage.jpg` (NFS Heat garage) and `~/Desktop/ui.jpg` (mobile racer HUD).

Sources: GDD §6, GAME_DESIGN_PLAN §6.5–§6.7 and §7, the current `UIKit` / `RaceHUD` / `MainMenu`, `Verify.cs`, and the
craft-game-floors shell and audio references.

---

## 0. Direction in one paragraph

"Realistic" means restraint, not decoration. The screens use dark smoked glass (`#0E1116` at 72–80 %) over a live 3D
world, white type and white line icons, and a single warm accent: Sunscar amber for cash, focus and highlights.

The type is a bold condensed italic, so the UI reads as fast before anything moves. Motion is physical: tiles pop with a
small overshoot, needles follow springs, and numbers count rather than jump.

Every interaction answers within 100 ms with a sound, and the sounds come from one family: crisp glassy ticks, soft
whooshes and steel-drum stings.

The flag stripe stays, but only as a 3 px, 60 % accent under titles and on the results and loading cards. It is no
longer a 24 px banner.

The violet `Shadow` plates and the outlined TMP text of today are retired in favour of glass. Glass gives contrast, so
labels need no outline.

---

## 1. Contract with the tests — do not break (read before touching MainMenu / RaceHUD)

`AgentScripts/Verify.cs` drives the UI only through these. Keep the names, signatures and semantics.

**MainMenu**

- Static API:
  - `StartQuickRace(string track, RaceMode, string car, Difficulty, int laps)`
  - `Swatches[]`
  - `Owned(i)`
- Instance API:
  - `Instance`
  - `Current`
  - `Selection`
  - `Transitioning`
  - `Navigate(dy, dx)`
  - `Submit()`
  - `Back()`
  - `SelectPaint(i)`
  - `ShowScreen(Screen)`
  - `PaintIndex`
  - `PaintCursor`
  - `CarColor`
  - `TrackIndex` / `Mode` / `Diff` / `LapIndex`
  - `ModelCredits`
- **`enum Screen { Title, Main, QuickRace, Garage, Settings }`.** `MenuShow` casts ints, so add new screens (`Credits`,
  `Career`) at the end only.
- **MenuFlow sequence that must keep passing:**
  1. On Title, `Submit` leads to Main. The test waits 0.45 s, then calls `Navigate(1,0)` twice.
  2. `Selection == 2` must be **GARAGE**.
  3. `Submit` leads to Garage. The test waits 0.45 s.
  4. `Navigate(0,1)` must give `PaintCursor == 1`, and `CarColor` must preview swatch 1.
  5. `Submit` wears paint 1.
  6. `Back` leads to Main with `Selection == 2`.
- **Consequences for this design:**
  - On Main, `dy` and `dx` both step through the tiles in reading order. Index 2 stays GARAGE.
  - Garage always opens with the **PAINT** category active and its swatch rail focused (row 0). In row 0, `dx` moves
    the paint cursor.
  - The CUSTOMIZE tiles are **category tabs**: Q/E, LB/RB, mouse click, or `dy` up to the tile row.
  - `Back` from the Garage goes straight to Main.
- **Transitions:** each one must swap the screen within 0.25 s, and `Transitioning` must be true only while the screen
  is covered (`ScreenTransition` does this).
- **StartQuickRace:** the test waits ≤ 6 s for the scene, then 0.8 s more. The loading card's 0.8 s "readable tip" hold
  is skipped when `ScreenTransition.FastMode` is set. Verify sets it.

**RaceHUD**

- Public members:
  - `PosText` must still return exactly `"POS {p}/{n}"`. Compute it from ints; the display can be rich text.
  - `PosTextPreferredWidth` / `PosTextAvailableWidth` measure the **displayed** position label against its cell.
  - `GearText`
  - `RpmBarFill`: return `CircularGauge.TachFill`, which is clamped `Rpm01`. The test checks `|fill − Rpm01|`.
  - `ShiftLightOn`
  - `NitroBarFill` must equal `Nitro.Tank`.
  - `SplitText` contains `+` or `-`.
  - `CreditsText`
  - `ResultRowsText` (`"POS|#|DRIVER|TEAM|TIME|BEST|FL"`)
  - `PauseMenuText` (`"RESUME|*RESTART|QUIT TO MENU"`)
  - `StandingsText()`
  - `static GearLabel(int)`
  - `RpmSegments`
- **Private fields read by reflection — keep these names and types:** `GameObject panel`, `TMP_Text resultsTitle`,
  `TMP_Text bestText`.

---

## 2. Style system

### 2.1 Palette.UI (new block; staged as `PaletteUI` in `UITheme.cs`)

| Token | Hex | Alpha | Use |
|---|---|---|---|
| Glass | `#0E1116` | 0.72 HUD / 0.78 menus | every plate, tile, banner |
| GlassRaised | `#171B22` | 0.88 | hovered tile |
| GlassEdge | `#FFFFFF` | 0.10 | 1 px top highlight on plates |
| Scrim | `#07080B` | 0.55 modal, 1.0 fade | dim + transitions |
| Text | `#FFFFFF` | 1 | all primary type and icons |
| TextDim | `#B8BEC8` | 1 | captions ("LAP", "POSITION"), secondary |
| TextMute | `#6E7581` | 1 | locked / disabled |
| TextOnLight | `#0E1116` | 1 | ink on the selected white tile |
| Amber (= Palette.Accent) | `#F2C14E` | 1 | focus rail, underline, gear ring, level ring, loading bar |
| CashPill (= ZimYellow) | `#FFD200` | 1 | cash pill fill (black text), like NFS's yellow |
| SpeedArc → SpeedArcEnd | `#3FA7FF` → `#8FD3FF` | 1 | speedo arc (the reference's blue) |
| Redline | `#E8402F` | 1 | tach redline, shift flash, WRONG WAY |
| Positive / Negative | `#38C96B` / `#F0503C` | 1 | delta, position change |
| Purple | `#B36BFF` | 1 | personal / session best sector and lap |
| Nitro → NitroFull | `#2E86AB` → `#7FE3FF` | 1 | boost arc |
| FlagStripe | Zim green / yellow / red / black | 0.6 | 3 px motif |

Paste it into `Palette.cs` as `public static class UI { … }` and run `sed s/PaletteUI\./Palette.UI./`. Or keep the file
as it is. Either way, every colour still traces to Palette.

### 2.2 Type

All fonts are OFL and live in `UIStaging/fonts`. Make **TMP SDF font assets**: dynamic, sampling 90, padding 9,
SDFAA. Save them to `Assets/SunscarRun/Resources/UI/Fonts/<File> SDF.asset`. `UITheme.Ensure()` loads them, or builds
them from the TTFs at runtime as a fallback.

| Role | Face | Size @1080p | Tracking | Example |
|---|---|---|---|---|
| Hero | Barlow Condensed ExtraBold *Italic* | 168 | +2 | SUNSCAR RUN, podium "P1", countdown (×1.4) |
| Display | ExtraBold Italic | 96 | +2 | screen titles: GARAGE, RESULTS |
| H1 | Bold Italic | 64 | 0 | HUD position "3" |
| H2 | Bold Italic | 44 | +4 | panel titles, big tile labels |
| H3 | Bold Italic | 32 | +4 | row labels, banner values, cash |
| Caption | SemiBold Italic | 20 | +12 | "LAP", "POSITION", key-hint words |
| Micro | SemiBold Italic | 16 | +12 | KM/H, legal |
| Number | Barlow Condensed Bold (upright) | 44–66 | 0 | speed, times; always wrapped in `<mspace=0.56em>` via `UITheme.Mono()` so digits don't jitter |
| Body | Barlow Medium | 26 | 0 | descriptions, tips (sentence case) |

Everything except Body is UPPERCASE. Labels have no outline, no drop shadow, no gradient.

### 2.3 Geometry

- Reference resolution: 1920×1080. Scaler match is 0.5 (unchanged).
- Margins: menus use a 64 px gutter, the HUD uses 48 px. The key-hint bar sits at (64, 48) from the bottom-left.
- Corners: 6 px radius, from a rounded 9-slice sprite generated by `UIShapes.Rounded`.
- **Slant:** 12° (`UISkew` mesh shear). Used on:
  - the HUD top banner
  - the top-right badges
  - the transition wipe
  - the results position chips

  Never on tiles or body text.
- Tile sizes:
  - Main menu tiles: 300×220 (hero tile 612×220).
  - Garage CUSTOMIZE tiles: 250×160.
  - Gap between tiles: 12 px.
  - Icons sit at 36 % of the tile's short side.

### 2.4 Motion (all unscaled time; `UITween` / `Ease`)

| Event | Duration | Curve | Detail |
|---|---|---|---|
| Hover in/out | 0.12 s | OutCubic | scale 1.04, plate → GlassRaised |
| Select | 0.22 s | OutBack(1.4) | scale 1.06, plate → solid white, ink → black, amber underline grows from centre |
| Press | 0.06 s down, 0.22 s up | OutCubic / OutBack | 0.97 → 1.06 |
| Screen enter | 0.22 s per tile + 0.04 s stagger | OutCubic | tiles rise 24 px + fade |
| Screen change (in-menu) | 0.16 s in / 0.20 s out | OutCubic | Scrim fade; swap at the black |
| Big change (menu ↔ garage, to race, to menu) | 0.24 s in / 0.28 s out | InOutCubic / OutCubic | slanted glass wipe, amber leading edge, whoosh |
| Number count-up | 0.9 s | OutQuint | cash tick every integer change, rate-limited to 20 Hz |
| Punch | 0.25 s | OutBack | position gained ×1.35, cash ×1.12, gear ×1.18 |
| Shake (locked / can't afford) | 0.30–0.35 s | linear decay | ±8–10 px horizontal |
| Speedo needle | spring ω = 18 rad/s, critically damped | | never snaps |
| Leaderboard reorder | 0.25 s | OutCubic | rows slide; changed row flashes Positive / Negative |

### 2.5 Sound palette (files in `UIStaging/ui_cues`; mapping in `UISfx.Cue`)

| Cue | File | Trim | When |
|---|---|---|---|
| Hover | ui_hover (Kenney tick) | 0.45, ±4 % pitch, ≥35 ms gap | pointer enters a tile/row |
| Move | ui_move | 0.55 | keyboard/pad moves the selection |
| Select / Confirm | ui_select / ui_confirm | 0.7 / 0.8 | Submit on a row / on a tile that opens something |
| Back | ui_back | 0.7 | Esc / B |
| Error / Locked | ui_error / ui_locked | 0.75 / 0.65 | can't afford / locked tile (+ shake) |
| Toggle / SliderTick | ui_toggle / ui_slider_tick | 0.6 / 0.4 | settings |
| Tab | ui_tab | 0.6 | garage category / settings tab |
| TileSlide | ui_tile_slide (swish) | 0.35 | car switcher arrows, swatch rail scroll |
| Whoosh / WhooshShort | ui_whoosh / ui_whoosh_short | 0.55 / 0.5 | wipe transition / panel slide |
| PanelOpen / Close | ui_panel_open / close | 0.6 | pause, modals, toasts (0.7×) |
| CashTick / CashTotal | ui_cash_tick / ui_cash_total | 0.3 / 0.85 | count-up / count finished |
| Purchase | ui_purchase | 0.85 | bought a paint / car |
| StingLogo | sting_logo (whoosh + punch + hit jingle) | 0.9 | boot splash |
| StingLevelUp / Podium / Record | steel-drum + hit jingles | 0.85 | level up / P1-P3 / new record |
| PositionUp | sting_position_up | 0.55 | in race, position gained (keep the synth 523→392 Hz for lost) |

Rules:

- UI sounds are 2D. They play through a pool of 8 voices with `ignoreListenerPause`, so they still play in pause.
- Gain is `AudioMix.Master × AudioMix.Sfx × UISfx.UiVolume × trim`.
- A missing file falls back to the synthesized GAME_DESIGN_PLAN §6.7 recipe. Never silent.
- Countdown beeps (660 Hz per light, 990 Hz at GO) and the final-lap bell stay synthesized in `RaceAudio`. They are the
  race's own voice.

---

## 3. Flow

```
Boot splash ─► Title (PRESS ENTER) ─► Main ─┬─► Quick Race setup ─► Loading ─► Grid intro ─► Countdown ─► RACE (HUD)
   2.6 s         live backdrop              │       (Time Trial = same, mode preset)                         │  ▲
                                            ├─► Garage (3D)                                                  │  │
                                            ├─► Career  (locked: COMING SOON)            Pause ◄─────────────┤  │
                                            ├─► Settings ◄── also from Pause                                 ▼  │
                                            └─► Credits (from Settings)                  Results / Podium ──┘ (RACE AGAIN)
```

---

## 4. Screens

Pixel positions are at 1920×1080. "(x, y) from TL" means anchor and pivot are both top-left.

### 4.1 Boot / splash (new, 2.6 s, skippable after 0.8 s with any key)

| Time | Visual | Sound |
|---|---|---|
| 0.0 s | black (Scrim) | — |
| 0.25 s | studio / "SUNSCAR RUN" wordmark (Hero, white) wipes in left → right behind a slanted 12° mask. Amber 4 px rail slides under it. Flag stripe fades in under the rail (3 px, 0.6). | `StingLogo` (whoosh, then the punch lands at 0.52 s exactly as the rail stops) |
| 0.9–1.9 s | hold. Subtle 1.00 → 1.03 scale drift. | — |
| 1.9 s | wipe out (`ScreenTransition.Wipe`) into Title | Whoosh is part of the wipe |

Also shown once per launch: a legal card for 1.2 s (Body, TextDim) — "Fan prototype. Car models © their authors (CC BY 4.0). Brand names belong to their owners."

### 4.2 Title (live 3D backdrop)

- **Backdrop:**
  - Live Mbare grid (MainMenu scene).
  - Title Orbit cam at 5°/s around the player car, framed off-centre (car on the right third).
  - Depth of field: focus 6 m, aperture 2.8. The car stays sharp and the street goes soft.
- **Vignette:** a left-side glass gradient (`UIShapes.Gradient(false)`, Glass at 0.85 → 0) over the left 900 px, so
  the type sits on something.
- **Logo:**
  - "SUNSCAR RUN": Hero 168, white, two lines ("SUNSCAR" / "RUN"), left-aligned.
  - Anchored bottom-left at (120, 420).
  - Amber rail 6×240 under it, then the flag stripe 3 px × 240.
- **Subtitle:** "STREET RACING ACROSS AFRICA", Caption at TextDim, (124, 380).
- **Prompt:**
  - Keyboard: "PRESS ENTER". Pad: "PRESS Ⓐ" (glyph swap, `KeyHintBar` logic).
  - H3, bottom-centre at (0, 140).
  - Alpha pulses 0.5 ↔ 1.0 over 1.6 s.
  - On press: flash to 1.0, then `Confirm` and a wipe to Main.
- **Footer:**
  - Micro, TextMute, bottom-left at (64, 32).
  - Text: car credit (`ModelCredits` first line) plus "v0.x".
- **Music:** menu loop. The mbira-inspired Karplus–Strong synth stays as P2. For now an ambient city bed under the
  title, at Ambient 0.35.

### 4.3 Main menu (NFS-style tiles over the same live backdrop)

```
┌──────────────────────────────────────────────────────────────────────────────────────────────┐
│  SUNSCAR RUN (H2 small logo)                                   ⟋[🚗 1  (◔12) LV  ▉CR 12,500]⟋ │  y 40
│  ▬▬▬▬ flag                                                                                     │
│                                                                                                │
│                                     (car + street, live)                                       │
│                                                                                                │
│  PLAY                                                                                          │  caption
│  ┌───────────────────────────┐┌─────────────┐┌─────────────┐┌─────────────┐┌─────────────┐     │
│  │  🏁   RACE                │ │  ⏱          ││  🔧          ││  🏆 🔒       ││  ⚙          │     │  tiles 220 h
│  │  6 cars · Mbare           │ │ TIME TRIAL  ││  GARAGE     ││  CAREER     ││  SETTINGS   │     │
│  └───────────────────────────┘└─────────────┘└─────────────┘└─COMING SOON─┘└─────────────┘     │
│  [⏎] SELECT  [ESC] BACK  [↑↓] NAVIGATE                                            QUIT ⏻      │  y 48
└──────────────────────────────────────────────────────────────────────────────────────────────┘
```

- **Tiles:** a row at bottom-left. The first tile's bottom-left is at (64, 140). Sizes:
  - RACE: 612×220. It is the hero tile.
  - The others: 300×220. Gap 12 px.
- **Tile contents:**
  - Icon (Tabler): flag-3, stopwatch, tool, trophy, settings.
  - RACE has a sub-line in Caption (TextDim): "6 CARS · LAST: MBARE · 3 LAPS". It is read from `PlayerPrefs`.
  - CAREER has `Locked = true` and the caption "COMING SOON".
- **Indices:** 0 RACE, 1 TIME TRIAL, **2 GARAGE**, 3 CAREER, 4 SETTINGS, 5 QUIT.
  - QUIT is a small text button at bottom-right (64, 48), not a tile.
  - Update `Submit`'s switch and `Back`'s return indices: Settings → 4, QuickRace → 0 or 1, Garage → 2.
  - CAREER Submit gives `Locked` cue + shake, and stays on Main.
- **Navigation:** `Navigate(dy, dx)` steps by `dy != 0 ? dy : dx`, wrapping, and skips nothing. A locked tile can be
  focused.
- **Selected state:** a solid white tile with black icon and text, plus a soft white glow 1.5× behind it.
  - The camera reacts to the selected tile, a 0.6 s ease:
    - RACE: pushes toward the car.
    - GARAGE: swings to the car's flank.
    - SETTINGS: pulls back.
- **Top-right badges** (`TopBadges`, slanted glass 430×56 at (−64, −40) from TR):
  - car count: owned cars, `RaceRecords.Data.ownedCars.Count`, 1 today
  - level ring with the number: XP progress, §4.11
  - **cash pill**: yellow, black "CR 12,500"
- **Key hints** (`KeyHintBar`): SELECT · BACK · NAVIGATE. Glyphs swap to Ⓐ Ⓑ ✚ (Xbox) or ✕ ○ (PlayStation) when the
  pad is touched.
- **Sound:**
  - Selection move: `Move`.
  - Pointer hover: `Hover`.
  - Submit: `Confirm`, then the transition's whoosh.

### 4.4 Garage — see §5 (its own section)

### 4.5 Quick Race setup (Race and Time Trial)

```
 RACE  ▬▬▬                                                         ⟋[badges]⟋
 ┌─────────────── TRACK (row 0) ───────────────────────────────────────────────────────┐
 │ ┌────────────┐ ┌────────────┐ ┌────────────┐ ┌────────────┐                         │
 │ │ [preview]  │ │            │ │            │ │            │   cards 400×300          │
 │ │  ⌒map⌒     │ │            │ │            │ │            │   selected = white frame │
 │ │ MBARE      │ │ SAVANNA    │ │ VIC FALLS  │ │ CAPE TOWN  │   + 1.06 + amber rail    │
 │ │ HARARE·ZW  │ │            │ │            │ │            │                          │
 │ └────────────┘ └────────────┘ └────────────┘ └────────────┘                         │
 ├──────────────────────────────────────────────┬──────────────────────────────────────┤
 │ MODE        ◂ CIRCUIT RACE ▸                  │  MBARE STREET CIRCUIT                │
 │ DIFFICULTY  ◂ MEDIUM ▸   Club racers. Earn…  │  2.18 KM · 14 CORNERS · TECHNICAL    │
 │ LAPS        ◂ 3 ▸                             │  LAP RECORD 1:23.41  🥇              │
 │                                               │  [ big minimap thumbnail 360×360 ]   │
 │                          ┌──────────────┐     │                                      │
 │                          │   START  ▸   │     │                                      │
 └──────────────────────────┴──────────────┴─────┴──────────────────────────────────────┘
 [⏎] START  [ESC] BACK  [←→] CHANGE  [↑↓] NAVIGATE
```

- **Rows keep today's semantics:** 0 TRACK, 1 MODE, 2 DIFFICULTY, 3 LAPS, 4 START. Submit on 0 or 4 starts. DIFFICULTY
  and LAPS stay hidden in Time Trial.
- **Track cards:**
  - Size 400×300, 12 px gap, at (64, −220) from TL.
  - Background: a **preview image**, 16:9 at the card top, 400×225. The builder captures each track's `ShotCam` hero
    frame to `Resources/UI/TrackShots/<id>.png`.
  - Over the image, at bottom-right: the white **minimap thumbnail** 96×96, from `MinimapView.BakeTexture` baked
    editor-side to `Resources/UI/TrackMaps/<id>.png`.
  - Name in H3 and place in Caption (TextDim) on the glass strip below.
  - Selected: white 3 px frame, scale 1.06, amber rail on the left.
  - Locked tracks, if ever: greyed out with a lock.
- **Value rows:**
  - Glass 860×64. Label in Caption (TextDim) at x 24.
  - Value in H3 with ◂ ▸ carets (Tabler caret-filled icons, 24 px). The carets flash amber when pressed.
  - Description in Body (TextDim) to the right.
- **Info panel:** at (−64, −560) from TR, 560×460 glass. Name in H2. A stats line. Record and medal. A big 360×360
  minimap.
- **START button:** 360×88, amber fill with black Display-size "START" and a ▸ arrow. Selected: white.
- **Sound:**
  - Changing a value: `Move` (pitch +3 % right, −3 % left).
  - Changing card: `TileSlide`.
  - START: `Confirm`, then the loading wipe.

### 4.6 Loading

This is `ScreenTransition.LoadScene(scene, title, place, tip)`. The wipe covers the screen, then the card fades in.

- **Background:** the track's preview image, full-bleed and darkened (Scrim 0.45), with a slow 1.00 → 1.04 zoom. Behind
  it, the glass band.
- **Card** (bottom-left, (64, 96)):
  - Track name in Display ("MBARE STREET CIRCUIT").
  - Location in Caption, amber ("HARARE · ZIMBABWE").
  - Flag stripe 160×3.
  - Tip in Body (TextDim), rotating from GAME_DESIGN_PLAN §7.5.
  - 640×4 amber progress bar.
- **Right side:** the track's minimap drawn in white at 420×420, with the S/F tick. Optional sector colours.
- **Timing:** hold ≥ 0.8 s so the tip can be read (skipped in `FastMode`), then wipe out into the grid intro.

### 4.7 Pre-race grid intro (new, 4.5 s, skippable with Enter/A → jump to countdown)

- **Cameras:**
  - Cinemachine dolly: a low pass along the grid from P6 to P1, 3 s.
  - Then a 1.2 s hero shot of the player car.
  - Then a blend into the chase cam.
- **Lower-third driver cards:**
  - Slanted glass, 520×72, bottom-left (64, 160). One per car as the camera passes it, 0.5 s each.
  - Content: position chip "P4" (white tile, black H3), driver name (H3), team (Caption TextDim), livery colour bar
    6 px on the left.
  - Each slides in from the left (0.22 s OutCubic) with a `WhooshShort` at 0.5 gain.
- **Top-centre title:** track name (H2) plus "RACE · 3 LAPS · MEDIUM" (Caption).
- **Sound:** crowd swell (existing synth) plus engines idling (AI engines exist). Music ducks −6 dB.
- **Hook:** add `RaceState.Intro`? No. Keep the RaceManager states and run the intro in `Ready` before
  `BeginCountdown()`. Tests that start races directly should set `GridIntro.Skip = true`.

### 4.8 Countdown — "big lights"

- **HUD lights:** a top-centre gantry at (0, −150): five 72 px light pods on a glass bar 520×110.
  - Unlit: `#2A0E0E` with a dim rim.
  - Lit: Redline with a 1.5× glow sprite.
- **Sequence:** one pod lights every 0.6 s, each with the 660 Hz beep (existing). All five hold for 0.3–0.8 s. On "out",
  all go dark and **GO!** appears:
  - Hero ×1.4, Positive green.
  - Punch from ×1.6, then fade over 0.6 s.
  - The 990 Hz tone plays.
- **Hook:** this maps onto `CountdownTick` 3, 2, 1, 0. Light index = `5 − tick·…`. GAME_DESIGN_PLAN §7.6 wants 5
  lights at 0.6 s; it is a RaceManager change (`countdownSeconds = 3.3` + random hold), owned by the builder. Until
  then, 3 lights with 3 ticks.
- **World:** the gantry in the world mirrors it (emissive `CurbRed ×3`).

### 4.9 Race HUD

```
┌──────────────────────────────────────────────────────────────────────────────────────────────┐
│ ┌ STANDINGS ┐               ⟋ POSITION │  LAP   │   TIME     ⟋              ┌ BEST 1:23.41 ┐ │
│ │1 ▌TND      │               ⟋   3/6   │  2/3   │  1:12.40   ⟋              │ LAST 1:24.02 │ │
│ │2 ▌CHP +0.8 │                           ┌ −0.31 ┐  (delta chip)           └──────────────┘ │
│ │3 ▌YOU +1.4 │                                                                   [toasts]   │
│ │4 ▌FAR +2.0 │                                                                               │
│ │…           │                       WRONG WAY  /  BOOST READY (0, 160)                     │
│ └────────────┘                                                                               │
│                                                                                ╭── 300 ──╮   │
│   ╭ minimap ╮                                                                 │ ◜ speedo◝│   │
│   │ 220 Ø   │                                                                 │   186    │   │
│   ╰─────────╯                                                                 │  KM/H (4)│   │
│                                                                    [BOOST arc]╰──────────╯   │
└──────────────────────────────────────────────────────────────────────────────────────────────┘
```

I chose the racer-standard layout (speedo bottom-right, map bottom-left) over the mobile reference's top-left speedo.
The reason is that the eyes rest on the road's vanishing point and the lower corners. Offer a `HudLayout.Reference`
toggle in Settings → Display for anyone who wants the speedo and map stacked top-left exactly as in `ui.jpg`.

- **Top-centre slanted banner** (`SlantBanner`):
  - Size 600×84 at (0, −40) from TC.
  - Cells: POSITION · LAP · TIME, 200 px each.
  - Captions in Micro (TextDim). Values in Number 44.
  - Position shows as "**3**<size=60%>/6</size>".
  - Time Trial shows LAP · TIME · BEST.
  - Position gained: the cell punches ×1.35 and flashes Positive (`PositionUp` sting). Position lost: it flashes
    Negative (synth down-tone).
- **Delta chip:**
  - Size 140×40 under the banner at (0, −136).
  - Text "−0.31" in Positive or "+0.18" in Negative. Purple for a personal-best sector.
  - It shows for 3 s after each split; Time Trial and Race both have splits. Its text feeds `SplitText`.
- **Mini leaderboard** (top-left (48, −40)):
  - 6 rows of 260×34 glass.
  - Each row: position number (H3), livery chip 4×22, driver code, gap to leader ("+1.4") in Caption.
  - The player row is white with black text.
  - Reorder slide 0.25 s.
- **Top-right:** BEST / LAST lap plate 260×84. The `bestText` field lives here (keep the name). Toasts stack under it
  (`Toast`, 380×64, slide-in): FASTEST LAP (purple rail), NEW RECORD (amber), FINAL LAP (white, plus the bell).
- **Bottom-right speedometer** (`CircularGauge`, 300 Ø at (−48, 48) from BR):
  - 270° blue speed arc; inner white tach arc with a red redline from 85 %, flashing above 95 %.
  - Needle on a spring. Speed digits. KM/H. Gear in an amber ring in the bottom gap.
  - The ring flashes red at the shift point; that drives `ShiftLightOn`.
  - ABS and TCS pips sit left of the dial, (−360, 60): Caption, Amber, flashing for 0.15 s.
  - "M" for the manual gearbox sits above the gear ring.
- **Boost:**
  - A 300° nitro arc *around* the speedo: 324 Ø, thin ring, Nitro → NitroFull colour.
  - It pulses when full and flashes red on a denied press.
  - Its fill feeds `NitroBarFill`.
- **Bottom-left minimap** (`MinimapView`, 220 Ø at (48, 48) from BL):
  - Heading-up, 420 m window.
  - AI dots in livery colours; the player is a white chevron.
- **Centre:**
  - Call-outs keep today's `bigText` but in Hero type.
  - WRONG WAY: Redline H1 on a glass chip at (0, 160), 3 Hz blink.
  - BOOST READY: amber, 1.2 s.
  - The stuck hint uses `KeyHintBar` with "[R] RESET".
- **Pause** (`panel`, keep the name): see §4.10.
- **Data the HUD needs that doesn't exist yet:**
  - wrong-way detection: `LapTracker` progress decreasing for more than 1.5 s above 5 m/s
  - gap to leader: from `Racer.Progress` divided by the leader's speed

### 4.10 Pause (Esc / Start; timeScale 0; ambience −6 dB; `PanelOpen` / `PanelClose`)

- **Backdrop:** the frozen game, Scrim 0.55, with a URP DoF bump so the background blurs. Use a separate volume weight
  tween on unscaled time.
- **Left panel:**
  - Glass 520×full height, rail-style, at (0, 0) from left, sliding in from −520 (0.22 s).
  - Header "PAUSED" in Display. Under it: track and mode in Caption, and the flag stripe.
- **Items:** 64 px rows, keeping today's `PauseItems`, labels and `PauseMenuText` format: RESUME · RESTART · SETTINGS ·
  QUIT TO MENU (END SESSION in Time Trial). Selected row: white with black text, a 6 px amber left rail, 1.04.
- **Right side:** a race-snapshot card — position, lap, best lap, and a minimap with dots frozen.
- **Key hints:** SELECT · BACK (RESUME).

### 4.11 Results / podium

- **Sequence:**

  | Time | Event |
  |---|---|
  | 0 | finish flash |
  | +0.4 s | slow-mo (exists) |
  | +1.2 s | **podium moment** |
  | +2.6 s | results table slides in |
  | +3.2 s | rewards count up |
  | +4.4 s | XP bar |

- **Podium moment:**
  - The camera orbits the player car.
  - Huge "P1" (Hero ×1.3, white with an amber "1"), or "MAKOROKOTO!" for P1 with "VICTORY IN MBARE" in H3.
  - For P2–P3, "PODIUM". For P4+, "FINISHED P5" in H1 (no sting).
  - `StingPodium` plays, plus confetti in the flag colours (exists).
  - `resultsTitle` holds this text. Keep the name.
- **Table:**
  - Left 1100 px glass, rows of 58 px, staggered 0.06 s.
  - Columns stay as today and keep the `ResultRowsText` format.
  - The player row is white with black text. The fastest-lap row gets a purple "FL" chip.
- **Rewards card** (right, 520×560):
  - Line items count up one after another: POSITION, CLEAN RACE, FASTEST LAP, DIFFICULTY ×1.2, then **TOTAL CR**.
    `CashTick` plays per step, `CashTotal` at the end, and the cash pill pulses.
  - The total feeds `CreditsText`.
- **XP / level bar** (new): 520×10 under the rewards.
  - XP = credits ÷ 10 (plan). Level thresholds: 1000 · 1.25^n.
  - On level up: the bar fills, flashes white, and shows "LEVEL 4" (H2, amber) with `StingLevelUp` and a level-ring
    punch in `TopBadges`.
  - Needs `SaveData.xp` + `SaveData.level` (v3 migration, default 0 / 1).
- **New record:** amber toast "NEW RECORD 1:22.84" plus `StingRecord`.
- **Buttons** (white tiles 300×80, bottom-right): RACE AGAIN (default) · CHANGE RACE · MAIN MENU. Key hints SELECT ·
  BACK.
- **Time Trial:** best lap, medal earned (medal icon tinted gold/silver/bronze), sector bests with purple PBs, TRY
  AGAIN.

### 4.12 Settings

- **Layout:**
  - Tabs across the top (`Tab` cue on Q/E or LB/RB): **AUDIO · DISPLAY · CONTROLS · ASSISTS · CREDITS**.
  - Left: a list of 860×64 glass rows.
  - Right: a description panel 560 wide, explaining the focused row (Body).
- **Rows:**
  - **AUDIO:**
    - Master, Music, SFX, Engine, Ambient, Interface: sliders 0–10 that bind the `AudioMix` statics + `UISfx.UiVolume`.
      Each step plays `SliderTick`, and the SFX/Interface slider previews its own sound.
  - **DISPLAY:**
    - Quality preset (Low / Medium / High / Ultra → URP assets)
    - Resolution, Fullscreen
    - Units km/h | mph
    - HUD layout (Standard / Reference)
    - HUD scale 80–120 %
    - Camera shake on/off
    - Motion blur on/off
  - **CONTROLS:**
    - Current bindings table (keyboard / pad glyphs). "REMAP — COMING SOON" (Locked).
    - Later: InputSystem rebinding UI.
  - **ASSISTS:** ABS, TCS, Steering assist, Auto gearbox, Racing line (later). Toggles use the `Toggle` cue.
  - **CREDITS:** opens the Credits screen.
- **Sliders:** 10 segments, each 28×10, white when filled and Glass when empty — like a real car's settings menu.
- **Persistence:** `PlayerPrefs` (`sunscar.settings.*`). Applied immediately, no confirm dialog.

### 4.13 Credits

A slow auto-scroll at 40 px/s (pad/arrow scrubs). Hero "SUNSCAR RUN", then these sections:

- Design & code
- 3D models: `ModelCredits`, plus `docs/CREDITS.md`, plus the garage models from `UIStaging/CREDITS.txt`
- Fonts (Barlow, OFL)
- Icons (Tabler, MIT)
- Sounds (Kenney CC0, OpenGameArt CC0 authors)
- Music

The backdrop is the garage with a slow orbit. BACK returns to Settings.

### 4.14 Mobile touch layout (spec only — later, toggled when `UIInputMode.Touch` or `Application.isMobilePlatform`)

- **Driving controls** (all 72 % glass circles with a white icon and an 8 px white ring that fills on press):
  - Bottom-left: ◀ ▶ buttons, 150 Ø, at (80, 80) and (260, 80).
  - Bottom-right: **ACCEL** 180 Ø, green ring Positive, double-chevron icon, at (−80, 80).
  - **BRAKE** 150 Ø, red ring, at (−290, 70).
  - **NITRO** 110 Ø, bolt icon, at (−170, 300), with the boost ring around it.
- **Top-left:** pause button 72×72 (player-pause icon). Speedo and minimap move to the reference layout: speedo 220 Ø at
  (32, −32), map 180 Ø under it.
- **Optional:** tilt steering and auto-accelerate (Assists).
- **Hit targets** ≥ 120 px. Multi-touch through `EnhancedTouch`. Haptics on impacts (`Handheld.Vibrate` later).

---

## 5. Garage (the centrepiece)

### 5.1 Environment

- **Primary environment:** `UIStaging/garage/garage_warehouse_hall.glb` — "Warehouse FBX Model Free" by Nicholas01,
  CC BY 4.0.
  - 11.1k tris, 4.2 MB.
  - 16 × 5 × 46 m arched hall with fluorescent strip-light rows and a wet, reflective concrete floor. This is exactly
    the NFS mood.
- **Props**, all by roughdominator, CC BY 4.0, "for personal and commercial projects":
  - Carlift (red two-post lift, 3.3k tris): one, back-left.
  - Tire rack: two, right wall.
  - Toolbox (red roll cab): one, near the right lift.
- **Alternative:** `garage_alt_old_garage_room.glb` — "Empty old Garage room" by NEYCER, CC BY 4.0, 19.7k tris,
  15.9 MB. A gritty concrete parking-level look; use it if the hall reads too clean.
- **Rejected:** NFS / Asphalt / Burnout "garage" uploads on Sketchfab. They are ripped game assets, and the CC BY label
  can't make them legal.
- **Import (same pipeline as Phase23):**
  - glTFast, front = +Z.
  - Place the hall so the car pad sits 18 m in, with the open end behind the camera.
  - Static, lightmapped (bake), or realtime with reflection probes.
- **African touch** (art bible: "nothing is gray"):
  - A big Sunscar wall graphic: a decal quad, flag-colour slash plus logo, like the NFS graffiti wall.
  - A kombi bumper sticker poster.
  - A warm amber practical light (lamp) against the cool fluorescent tubes.
  - A jacaranda-purple neon strip along the back wall. Emissive `Mbare.Jacaranda` ×4 HDR; it is the NFS pink-neon
    equivalent.

### 5.2 Lighting & post (URP)

- **Key light:** the existing ceiling tubes. Make them emissive ×3, plus three rectangular area lights baked, or
  three realtime spots with soft shadows.
- **Rim lights:** two cold rim spots behind the car (`#CFE1EA`, intensity 3) so the paint's edges pop.
- **Reflections:** one reflection probe at the car (box, 18×6×18, realtime-on-awake), plus planar-ish sheen through floor
  smoothness 0.85 with a puddle mask.
- **Post:**
  - Bloom: threshold 1.0, intensity 0.6. It catches the platform outline and the neon.
  - Vignette 0.25.
  - Tonemapping ACES.
  - DoF: focus on the car, aperture 4.
  - Mild film grain 0.15.
- **Scene choice:** a new `Garage` scene loaded **additively** when Garage opens, with the MainMenu backdrop disabled.
  Or, simpler, build the garage inside the MainMenu scene 200 m away and move the menu camera there during the wipe.
  Recommended: the second option. No scene load, instant, and one `MainMenu` instance survives for the tests.

### 5.3 Platform & camera (`GarageStage.cs`)

- **`GaragePlatform`:**
  - Pad 6.2 × 3.4 m, dark tread metal.
  - **Emissive white outline**, HDR ×2.5. It pulses ×1.8 on purchase or car switch.
  - A soft point light under the sills.
- **`GarageOrbitCam`:**
  - Hero framing: front three-quarter, yaw −35°, pitch 9°, 6.4 m, FOV 38. That is the reference's framing.
  - Right-drag or right stick orbits. The wheel zooms 4.2–9 m.
  - After 3 s idle it drifts at 4°/s.
  - **C / Y = VIEW CAR:** hides the whole UI (CanvasGroup 0.22 s) and switches to free orbit. C again restores.
  - Focus presets per category:
    - Wheels: low side.
    - Exhaust: rear three-quarter.
    - Paint: high full-body.
- **Turntable:** the existing turntable stays, at 10°/s, but only in Hero focus with no user input.

### 5.4 Garage UI (the reference, adapted)

```
 GARAGE ▬▬                                                         ⟋[🚗 1 (◔12) ▉CR 12,500]⟋
 ┌───────────────┐
 │ ◂  PORSCHE 911 GT3 R  ▸ │  ← car switcher (top-left, 640×96): class chip "A", name H2, "1 / 13", arrows
 │ CLASS A · 565 HP · 1,300 KG │
 └───────────────┘
                                    [ car on glowing platform ]
                                                                     ┌ PAINT ─────────────┐ (panel, right)
                                                                     │ ● ● ● ● ● ● ● ●    │ swatch rail, row 0
                                                                     │ JACARANDA CHROME   │
                                                                     │ 🔒 8,000 CR  [SPACE] BUY │
                                                                     └────────────────────┘
 CUSTOMIZE
 ┌────────┐┌────────┐┌────────┐┌────────┐┌────────┐┌────────┐
 │  🚗    ││  🎨    ││  ⧉ 🔒  ││  ◎ 🔒  ││  ⌚    ││  ≋     │   250×160 tiles at (64, 140)
 │CAR SELECT││ PAINT ││ LIVERY ││ WHEELS ││PERFORMANCE││EXHAUST SOUND│
 └────────┘└────────┘└────────┘└────────┘└────────┘└────────┘
 [⏎] SELECT  [ESC] BACK  [Q][E] CATEGORY  [C] VIEW CAR  [W] REV ENGINE
```

- **Tiles:**
  - CUSTOMIZE header in Caption (TextDim) at (64, 312).
  - Six `UITile`s with Tabler icons: car, palette, layers-subtract, wheel, gauge, engine (or wind).
  - The active category is the solid white tile.
  - LIVERY and WHEELS are `Locked` stubs with "COMING SOON" captions.
- **Category panel:** right side, glass 520×360 at (−64, 140) from BR, sliding in from +60 px (0.22 s) on category
  change, with `Tab` + `WhooshShort`.
  - **CAR SELECT:**
    - `dx` cycles the roster (`TileSlide`). The car model swaps under a 0.15 s platform pulse plus a quick white
      flash.
    - Locked cars show a silhouette (black material) with "UNLOCK AT LEVEL n" or a price.
    - Roster, current 6: GT3 R (player), M4 GT3, 930 Turbo, R34 GT-R, E36 M3, One:1.
    - Roster, upcoming 7 (Phase 3): Ferrari 488 GT3, Chiron, GR Yaris, Civic EK9, WRX STI, Evo VI, Cayman.
    - Count shows as "1 / 13". Stats come from `VehicleConfig`.
  - **PAINT** (default; row 0):
    - Today's 8 swatches as 56 px discs on a rail. The focused one gets a white ring and a 1.15 scale.
    - Name in H3, price/lock line below.
    - Owned: Enter equips (`Confirm`).
    - Locked: Enter/Space buys (`Purchase` + cash count-down + platform pulse), or `Error` + price shake when
      unaffordable.
    - The car previews the cursor colour live (`CarColor`).
  - **LIVERY / WHEELS:** locked stubs.
  - **PERFORMANCE:** `StatBar`s for POWER (hp), WEIGHT (kg), TOP SPEED (km/h), GRIP, 0–100 km/h. When browsing another
    car, a green ghost shows the difference.
  - **EXHAUST SOUND:** the panel says "HOLD [W] TO REV" with a live rev meter (the `CircularGauge` tach ring only,
    200 Ø).
- **Rev engine (W / RT, all categories):** `RevPreview` revs the car's EngineSynth if present; otherwise it uses the
  sample loop (`UIStaging/engine/oga_domasx2_loop_2_0.wav`), pitching 0.8 → 2.1 with a 1.2° torque roll.
- **Car switch sound:** door-close (`oga_ggbotnet_car_door_close`) plus a short start-up blip.
- **Top-left car switcher:** 640×96 glass with ◂ ▸ caret buttons (mouse), class chip (white tile, black letter), name
  in H2, "n / 13" in Caption.
- **Key hints:** SELECT · BACK · CATEGORY · VIEW CAR · REV ENGINE. With a pad: Ⓐ Ⓑ LB/RB Ⓨ RT.
- **Test contract (again):**
  - Entering Garage sets the category to PAINT, `Selection = 0`, `PaintCursor = PaintIndex`.
  - `Navigate(0, ±1)` in row 0 moves `PaintCursor`. `Submit` gives `SelectPaint(PaintCursor)`.
  - `Back` (from any category) gives Main with selection 2.
  - Category change does not use Navigate/Submit (Q/E, LB/RB, mouse, or `dy` to row 1 = the tile row then `dx`), so
    MenuFlow is untouched.
- **Data:** cars owned is a new `SaveData.ownedCars` (default `["gt3r"]`). The selected car is `PlayerPrefs`
  `sunscar.car`, which feeds `GameSession.CarId`. Car prices and level unlocks are the owner's call; proposal in §10.

---

## 6. Sound — beyond the UI clicks

- **Engine in race:** keep `EngineSynth`, the RPM-driven, multi-layer recipe in §6.7.
  - The downloaded CC0 engine samples are modest: a 2011 public-domain cut, low-quality packs. No licence-safe
    multi-RPM on-load/off-load racing set was reachable without a freesound login.
  - Use them for the garage and menu: start-up, door, idle loop, rev preview.
  - **Upgrade path:** a freesound.org account → pick CC0 on-load/off-load loops at ~2k/4k/6k/8k rpm and crossfade by RPM
    (the slots exist in EngineSynth's three layers). Or license a commercial pack. Flag it for the owner.
- **Tyres / impacts:** keep `TyreSquealSynth`. The Kenney Impact Sounds (`impactMetal_heavy_*`, `impactPlate_heavy_*`)
  can layer onto `ImpactFX` concrete and car hits: 30 % sample + 70 % existing synth. The builder decides by ear.
- **Menu music:** none downloaded on purpose. The owner should pick between the mbira synth (P2 in GAME_DESIGN_PLAN)
  and licensed amapiano/afrobeats. Until then, a city ambience bed at Ambient 0.35.
- **Ducking:**
  - Pause: −6 dB ambience (exists).
  - Results podium sting: music −8 dB for 2 s.
  - UI cues never duck.
- **Loudness:** cues are peak-normalised (−3 to −12 dBFS by role), with 5 ms in and 12 ms out fades applied in
  `ui_cues`. Final balance comes from the `UISfx` trims.

---

## 7. Staged assets → where they go

All import paths are under `Assets/SunscarRun/`. Total staged: **≈ 38 MB**. Garage 26 MB, of which 15.9 MB is the
optional alternative.

| Staged | Import to | Settings |
|---|---|---|
| `fonts/*.ttf` (9 files) | `Resources/UI/Fonts/` + TMP SDF assets beside them | §2.2; ship `OFL-Barlow.txt` |
| `icons/png/256/icon_*.png` (88) | `Resources/UI/Icons/` | Sprite (2D and UI), mipmaps on, alpha is transparency, max 256 |
| `icons/svg/` | keep in UIStaging (sources) | — |
| `input/{keyboard,xbox,playstation}/*.png` | `Resources/UI/Input/<set>/` | Sprite, mipmaps on |
| `ui_cues/*.wav` (23) | `Resources/UI/Sfx/` | Force Mono; < 0.2 s: Decompress On Load + PCM; stings: Compressed in Memory, Vorbis 70; Preload on |
| `sfx/` raw packs | stay in UIStaging (pick more cues later) | — |
| `engine/*` | `Audio/Garage/` (only the ones used: loop_2_0, start-ups, door close) | Vorbis 70, Streaming for > 3 s |
| `garage/*.glb` | `Art/Environment/Garage/` | glTFast; generate lightmap UVs; static |

- **Credits:** append the `[ATTRIB]` lines from `UIStaging/CREDITS.txt` to `docs/CREDITS.md` and the in-game Credits
  screen.
- **Track thumbnails:** the builder bakes them, in an editor script per track scene:
  - `Resources/UI/TrackMaps/<id>.png`, 512 px, via `MinimapView.BakeTexture(path.points, 512, out _)` →
    `EncodeToPNG`.
  - `Resources/UI/TrackShots/<id>.png`, 800×450, from the existing ShotCam hero pose.

---

## 8. Code skeleton (`AgentScripts/Staging/UI/`) and migration

| File | What it is |
|---|---|
| `UITheme.cs` | `PaletteUI` colours, type scale, spacing, motion constants, font loading (`UITheme.Ensure/Style/Mono`) |
| `UITween.cs` | `Ease` curves + `UITween` (Run / Scale / Color / Alpha / Move / Fill / CountUp / Punch / Shake), unscaled, channel-keyed so tweens replace instead of fight |
| `UIShapes.cs` | procedural sprites: Rounded 9-slice, Ring, Glow, Gradient, Keycap. Builders: `RT`, `Img`, `Text`, **`Glass`** (plate + highlight + optional rail + slant), `FlagStripe`. **`UISkew`**: a `BaseMeshEffect` shear for slanted panels |
| `UISfx.cs` | 8-voice 2D pool, `Cue` enum → `Resources/UI/Sfx/<file>`, per-cue trim / rate-limit / pitch jitter, synth fallbacks, `LastCue` for tests |
| `UITile.cs` | NFS tile: Normal / Hover / Selected / Locked, tweens, glow, amber underline, `Press()` (confirm or locked + shake), `Intro(delay)` stagger, pointer events → screen |
| `KeyHintBar.cs` | `UIInputMode` (last-used device: Keyboard / Xbox / PlayStation / Touch, polled) + the hint bar with glyph swap, `SetHints((Act, "LABEL"), …)`, `Describe()` for tests |
| `CircularGauge.cs` | speedo + tach + redline + ticks + spring needle + digits + gear ring; `Set(kmh, rpm01, gear, dt)`; `ArcFill`, `TachFill`, `GearText` |
| `MinimapView.cs` | circular masked minimap, heading-up / north-up, racer dots + player chevron; static `BakeTexture` for thumbnails |
| `ScreenTransition.cs` | persistent overlay: `Fade`, `Wipe` (slanted glass + whoosh), `LoadScene` (loading card + async + progress); `Busy`, `FastMode` |
| `UIWidgets.cs` | `TopBadges` (car count · level ring · cash pill with count-up), `SlantBanner`, `StatBar`, `Toast` |
| `GarageStage.cs` | `GaragePlatform` (emissive outline + pulse), `GarageOrbitCam` (focus presets, idle drift), `RevPreview` |

**Migration, in order.** Each step keeps Verify green; run `MenuFlow`, `HudShot`, `RaceShot`, `T10` after each.

1. **Drop-in.**
   - Copy the folder to `Assets/SunscarRun/Scripts/UI/Polish/`.
   - Import fonts, icons, glyphs and cues (§7).
   - Add the Palette UI block.
   - Nothing uses them yet, so the build is unchanged.
2. **UIKit bridge.** Change `UIKit.Plate` to `UIShapes.Glass(...)` (Glass 0.72) and `UIKit.Label` to set
   `UITheme.HeadingFont` with no outline. Every existing screen instantly gets glass and type with zero layout changes.
   Check captures for overflow, since condensed type is narrower: good.
3. **ScreenTransition.**
   - `MainMenu.Cross/Fade/FadeAndLoad` become `ScreenTransition.Fade/Wipe/LoadScene`.
   - `Transitioning` becomes `ScreenTransition.Busy`.
   - Verify sets `ScreenTransition.FastMode = true`.
4. **Sound.**
   - Call `UISfx.Play` in `MainMenu.Navigate` (Move), `Submit` (Confirm/Select), `Back` (Back), `SelectPaint`
     (Purchase/Error), `Hover.OnPointerEnter` (Hover).
   - In RaceHUD: results count-up (CashTick/Total), pause open/close, position up.
5. **Main menu tiles.** Rebuild `Screen.Main` with `UITile`, `TopBadges`, `KeyHintBar` and the §4.3 indices. Navigate
   on Main steps by `dy` or `dx`.
6. **RaceHUD cluster.**
   - Replace the RPM segments + gear circle + speed text with `CircularGauge`.
   - `RpmBarFill => gauge.TachFill`, `GearText => gauge.GearText`.
   - Keep the `RpmSegments` const (unused) for API stability.
   - The nitro bar becomes a nitro arc. `NitroBarFill` keeps its meaning.
7. **RaceHUD top.**
   - `SlantBanner` (POSITION / LAP / TIME). Keep `posText` as the displayed position label; `PosText` computed.
   - Leaderboard tower. Delta chip, whose text backs `SplitText`. Toasts. `bestText` moves to the top-right plate.
   - `MinimapView` (register racers from `PositionTracker` entries).
8. **Garage 3D + UI** (§5): environment, platform, orbit cam, tiles-as-tabs, PAINT panel (existing logic), CAR SELECT
   panel (needs `ownedCars` + car spawn swap in the menu scene), PERFORMANCE stats, EXHAUST rev.
9. **Quick Race cards + loading card + grid intro + 5-light countdown + results podium/XP + Settings tabs + Credits +
   Boot splash.**
10. **Polish pass:**
    - capture every screen at 1920×1080 and 1280×720 (§9)
    - check every interaction plays a cue (`UISfx.LastCue`)
    - keyboard → pad → keyboard glyph swap
    - no text overflow (`GetPreferredValues` vs rect, like the `PosText` check)

---

## 9. Builder steps (ordered, with acceptance)

| # | Do | Accept when |
|---|---|---|
| 1 | Copy `AgentScripts/Staging/UI/*.cs` to `Assets/SunscarRun/Scripts/UI/Polish/`. Import §7 assets. Make the 5 TMP font assets. Add `Palette.UI`. | Console has 0 errors. `UITheme.Ensure()` gives 5 non-default fonts (eval). |
| 2 | UIKit bridge (§8 step 2) | MenuFlow + HudShot pass; captures show glass plates and italic condensed type |
| 3 | ScreenTransition + UISfx hooks | MenuFlow passes with `FastMode`; every Navigate/Submit/Back sets `UISfx.LastCue` |
| 4 | Main menu tiles + badges + hint bar | MenuFlow `selGarage == 2`, `sel3 == 2`; capture matches §4.3; pad glyphs after `UIInputMode.Set(Xbox)` |
| 5 | CircularGauge + nitro arc | HudShot / gear test: `|RpmBarFill − Rpm01| < 0.02`, GearText matches; capture |
| 6 | Banner, leaderboard, delta, minimap, toasts | Position test still `POS p/n` with no overflow; SplitText test; capture mid-race |
| 7 | Garage scene + platform + cam + tiles/panels + rev | MenuFlow paint steps pass; capture hero framing matches the reference's composition; W revs audibly |
| 8 | Quick Race cards (+ baked maps/shots), loading, grid intro (skippable), 5 lights | 4-track `StartQuickRace` loop passes within the 6 s waits |
| 9 | Results podium + rewards count-up + XP/level (SaveData v3), Settings tabs, Credits, Boot splash | T10 records test passes; CreditsText count-up ends at the right total; a settings value persists after reload |
| 10 | Full capture sweep + sound sweep (§8 step 10) | All screens captured at 1080p and 720p, no overflow, no silent interaction |

---

## 10. Owner decisions (open)

1. **HUD layout default:** Standard (speedo bottom-right, map bottom-left; recommended) or the mobile reference
   (top-left stack)?
2. **Currency name:** "CR" (current) or "$" like NFS? The pill is yellow either way.
3. **XP / level:** adopt the XP = credits ÷ 10 and 1000·1.25^n levels plan, and what unlocks per level (cars? paints?).
4. **Car prices / unlocks for the 13-car roster.** Proposal: class D 0–20k, C 35k, B 60k, A 90k, S 250k, or level
   gates.
5. **Menu music:** mbira synth, or license a track?
6. **Engine sound quality:** create a freesound account for CC0 multi-RPM sets (or buy a pack)? The current CC0 samples
   are garage-grade only.
7. **Garage look:** clean warehouse hall (primary) or the gritty old garage room (alternative)?

### 10a. Orchestrator defaults (owner away 08:30–14:00; reversible — owner to confirm)
1. HUD: **Standard** (speedo bottom-right, minimap bottom-left); mobile top-left stack only in the future touch layout.
2. Currency: **CR** (fictional "Sunscar credits"; avoids implying real money).
3. XP: **adopt** XP = credits ÷ 10, level n needs 1000·1.25^n; level unlocks = paints first, then cars (no gameplay advantages from levels).
4. Prices: **class-based** D 0–20k, C 35k, B 60k, A 90k, S 250k; starter car free; no level gates tonight.
5. Menu music: **mbira-inspired synth loop** (procedural, per GAME_DESIGN_PLAN §6.7) — no licensed track yet.
6. Engine: **keep the procedural synth for racing**; use CC0 samples only for garage idle/start-up. Recommend the owner creates a freesound account or buys a pack later.
7. Garage: **clean warehouse hall** (primary), gritty room kept as an alternative.
