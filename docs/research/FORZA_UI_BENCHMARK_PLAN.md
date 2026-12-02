# Sunscar Run — Forza UI Benchmark + Adoption Plan

Prepared 2026-12-01 for the owner's new benchmark: "we want to be Forza good". Read-only research. No file under `Assets/` was touched, Unity was not opened, and nothing was committed.

**Scope.** This compares Forza Horizon 5 (FH5), Forza Horizon 4 (FH4) and Forza Motorsport 2023 (FM2023) with our current UI, screen by screen. It then turns the gaps into a backlog. We adopt *patterns*: layout, hierarchy, interaction, motion and feedback. We do **not** copy Forza's logos, fonts, pink/magenta brand colour, Wheelspin naming or art.

**Inputs from our side**
- `docs/UI_POLISH_PLAN.md` (style system, test contract, per-screen spec)
- `docs/AUDIT_TRACKER.md` (rows U1–U14 and A120–A131)
- `Assets/SunscarRun/Scripts/UI/` (`MainMenu`, `RaceHUD`, `UIKit`, `Polish/*`)
- Captures:
  - `Screenshots/FINAL_UI-01..05.jpg` (the newest, 2026-12-01)
  - `RV_R11_UI_*` and `RV_R12_UI_*`
  - `CMP_B17_A125/A126_*`
  - `docs/media/garage*.jpg`

**Evidence tags on Forza claims**
- **[DOC]**: official source (Xbox Wire, forza.net, Forza support) or an accessibility audit.
- **[REVIEW]**: press review.
- **[USER]**: forum or Steam post.
- **[UNSOURCED]**: my own recollection of the games, with no source found. Verify it in-game or in a video before relying on it.

Every Forza claim links its source inline. Quotes are under 15 words.

**Sources that could not be read**
- gameuidatabase.com, ArtStation, GTPlanet and direct fetches of support.forza.net all returned HTTP 403. Support-site content below comes from search excerpts.
- No GDC talk on Forza menus was found.
- No source documents Forza's UI motion timings, UI sound files, typefaces or PI-badge colours.

The benchmark therefore leans on *documented* patterns (accessibility, HUD options, upgrade model, event flow, reward types) and on reviewers' and players' criticisms. It does not lean on pixel measurements.

---

## 0. The verdict in one paragraph

Our UI is already structurally Forza-shaped, and our style system is tighter than most indie racers'. We have:
- a live 3D garage hub
- a tile front end
- slanted glass HUD plates
- corner gauges
- a podium/results card with an XP bar
- bumper-tabbed settings

Forza's lead is in four places, not in layout:
1. **Accessibility and player control over the UI.** FH5 and FM2023 are award-level here. We have no accessibility tab at all.
2. **Screen ownership.** When Forza shows results or a menu, nothing else competes with it. Our results and pause screens sit on top of a live race HUD.
3. **Reward ceremony.** Forza staggers each reward type (credits, XP, car XP, prizes) into its own beat. We print them as one card.
4. **Decision support.** Forza shows what each choice changes: class/PI, upgrade balance graphs, reward bonuses for difficulty and grid position. Our setup screens hide those consequences.

Forza's well-documented *faults* are things we should refuse to copy:
- menu depth
- notification spam
- icon-overloaded maps
- giant low-information thumbnails
- a sterile corporate tone

---

## 1. Forza cross-cutting patterns (with sources)

| # | Pattern | Evidence |
|---|---|---|
| F1 | An accessibility entry point on the very first screen, every launch | FH5 [DOC-audit] https://caniplaythat.com/2021/11/04/forza-horizon-5-accessibility-menu-deep-dive/ · offered each launch: https://www.familygamingdatabase.com/en-us/accessibility/Forza+Horizon+5 · FH4 "not buried under several layers" [REVIEW] https://www.linkedin.com/pulse/gaming-accessibility-we-yet-david-vosnacos · FM2023 shows accessibility and assists from the main menu at startup [DOC] https://support.forza.net/hc/en-us/articles/20964254277267-Forza-Motorsport-Accessibility-Support |
| F2 | FM2023's first launch walks through assists, accessibility and graphics before play | https://forza.net/news/forza-motorsport-preview |
| F3 | Text size up to 150 %; high contrast; separate colour-blind modes for UI and world; screen narrator; moving backgrounds off; notification duration | FH5 Xbox Wire https://news.xbox.com/en-us/2021/11/04/gaming-for-everyone-the-accessibility-features-of-forza-horizon-5/ · 150 %: https://caniplaythat.com/2021/11/04/forza-horizon-5-accessibility-menu-deep-dive/ |
| F4 | Colour-blind themes recolour **focus states** so the selection is never carried by hue alone; high contrast comes in tiers; HUD resizing is partial | FM2023 Xbox Wire https://news.xbox.com/en-us/2023/04/27/forza-motorsport-accessibility-features-blind-driving/ |
| F5 | Audio cues can be **previewed inside the menu**, each with its own volume and pitch (Blind Driving Assists) | same FM2023 Xbox Wire post · panned engine-tone turn cues: https://www.inverse.com/gaming/forza-motorsport-blind-driving-assists |
| F6 | No cursor needed: D-pad/stick navigation everywhere. Multi-value settings can open a **popout showing every option**, so you don't have to cycle left/right | https://www.familygamingdatabase.com/en-us/accessibility/Forza+Horizon+5 · https://caniplaythat.com/2021/11/04/forza-horizon-5-accessibility-review-can-i-play-that/ |
| F7 | Keyboard tab switching with PgUp/PgDn. FH4 menus "hard stop" and do not wrap | FH4 support excerpt https://support.forza.net/hc/en-us/articles/360001999047-FH4-Accessibility-Support · FH5 excerpt https://support.forza.net/hc/en-us/articles/46523995129747-Forza-Horizon-5-Accessibility-Support |
| F8 | A separate **UI volume** slider | https://caniplaythat.com/2021/11/04/forza-horizon-5-accessibility-menu-deep-dive/ |
| F9 | Horizon's tone is "bright colors and energetic fonts". Big white boxes hold information over busy imagery, and an option's size and position reflect how important it is | FH4 teardown https://mechanicsofmagic.com/?p=6144 |
| F10 | HUD corners are mostly transparent and essential-only, with speed in bold white numerals. The gear is small and green and flashes red at the rev limit | FH4 teardown https://mechanicsofmagic.com/?p=6144 |
| F11 | The skill chain sits near screen centre in bright yellow and takes priority over the scenery | FH4 teardown https://mechanicsofmagic.com/?p=6144 · chain rules: https://www.gamesradar.com/games/forza-horizon/forza-horizon-5-ultimate-skill-chain |
| F12 | Players can switch each HUD element off: speedo analogue/digital, map, skills, notifications | https://caniplaythat.com/2021/11/04/forza-horizon-5-accessibility-menu-deep-dive/ · https://kotaku.com/before-you-start-five-settings-to-change-in-forza-hori-1848004522 |
| F13 | Driving line in three colours (fast/slow/stop), optionally shown only in braking zones | https://kotaku.com/before-you-start-five-settings-to-change-in-forza-hori-1848004522 |
| F14 | Harder settings visibly pay more (credit bonus per assist turned off). FM2023 pays more for starting further back, but only on a podium | https://kotaku.com/before-you-start-five-settings-to-change-in-forza-hori-1848004522 · https://forza.net/news/forza-motorsport-builders-cup · https://www.esports.net/news/sports-games/forza-motorsport-everything-we-know/ |
| F15 | A **class letter plus a 0–999 performance number** (PI) summarises a car on every card, filter and event restriction | https://charlieintel.com/forza/forza-motorsport-pi-explained-what-is-performance-index-279227 · https://support.forza.net/hc/en-us/articles/360005372033-FH3-Performance-Index-and-Classes · event cards list the required class near the bottom [USER] https://steamcommunity.com/app/1551360/discussions/0/3193615072211109162 |
| F16 | FM2023 upgrades show each part's required car level and a **spider graph** of how the part shifts the car's balance | https://forza.net/news/forza-motorsport-builders-cup · https://forza.net/news/forza-motorsport-preview |
| F17 | FM2023 post-race shows a series-standing summary, then Series Points, Driver XP, Credits and Car XP as separate rewards | https://forza.net/news/forza-motorsport-builders-cup |
| F18 | Reward reveal as a slot-machine spin; Super Wheelspin spins three reels at once; prize tiers are colour-coded | https://kotaku.com/11-things-i-wish-i-knew-before-starting-forza-horizon-5-1848007497 · tier colours [USER, unconfirmed] https://dotesports.com/?p=515217 |
| F19 | FM2023 home is a rotating 3D garage bay showing your cars | https://en.wikipedia.org/wiki/Forza_Motorsport_(2023_video_game) |
| F20 | FM2023's event flow is practice, then choose your grid slot, then race. Practice is scored per corner against the limit | https://forza.net/news/forza-motorsport-builders-cup |
| F21 | Livery editing is layer-based: numbered layers, with higher layers drawn on top. Layers save as reusable groups. FH5 added matte/gloss vinyl textures and searchable community designs | FH3 FAQ https://forums.forza.net/t/forza-horizon-3-game-guide-faq/36955/51 · groups https://forums.forza.net/t/vinyl-group-management/601119 · FH5 textures https://forums.forza.net/t/new-vinyl-texture-feature/550631 |

**Forza criticisms we must not inherit**

| # | Criticism | Evidence |
|---|---|---|
| X1 | Menu overload, with three layers to back out of before you drive. FM2023 menus are called slow and "visually exhausting" | [USER] https://forums.forza.net/t/everything-wrong-with-fh5-in-my-opinion/741893 · https://forums.forza.net/t/menu-system-is-exhausting/627950 |
| X2 | Notification and popup spam: XP alerts "every time you earn XP" | https://kotaku.com/before-you-start-five-settings-to-change-in-forza-hori-1848004522 · [USER] https://forums.forza.net/t/the-little-things-that-annoy-you-about-fh5/786773 |
| X3 | A map "covered in an overwhelming amount of icons" | [REVIEW] https://mobilesyrup.com/2021/11/04/forza-horizon-5-xbox-series-x-review/ |
| X4 | The HUD "blends into the background too easily", with no background panels and tiny text in places | https://caniplaythat.com/2021/11/04/forza-horizon-5-accessibility-review-can-i-play-that/ |
| X5 | Huge thumbnails with little information, in horizontal rails | [USER] https://steamcommunity.com/app/2440510/discussions/0/3881597531960969083/?l=english · FH4's "Windows 8-style" tiles https://steamcommunity.com/app/1293830/discussions/0/3726198599699661014/?l=german |
| X6 | A sterile tone: "menus are too slick, too professional" | [REVIEW] https://waytoomany.games/2023/10/17/review-forza-motorsport-2023/ |
| X7 | Long load to the menu and when changing cars | [USER] https://forums.forza.net/t/game-takes-incredibly-long-time-to-load-to-the-main-menu-post-v3-pc/657502 · https://forums.forza.net/t/ps5-pro-very-long-loading-times-when-changing-cars-or-accessing-collection-slow-tune-loading/773542 |
| X8 | Motion blur in menus that can't be turned off | https://caniplaythat.com/2021/11/04/forza-horizon-5-accessibility-review-can-i-play-that/ |

---

## 2. Screen by screen

Scores are 1–10 on five axes: **Cl**arity, **Hi**erarchy, **Po**lish/motion, **Fe**edback and **Id**entity. A Forza score reflects the documented state, including its criticisms. Ours is judged from the 1920×1080 captures named in each section.

### 2.1 Boot / title

**Forza**
- Accessibility shortcut on the first screen (F1).
- FM2023 has a first-run setup flow (F2).
- A studio ident with an engine-sound sting: headlights scan, then the logo reveals: https://www.avid.wiki/Turn_10_Studios and https://territorystudio.com/project/turn-10-logo-animation/
- Title music sets the tone: https://www.asoundeffect.com/forza-5-game-audio/
- Weakness: slow boot-to-drive (X7).

**Ours** (`RV_R11_UI_splash.jpg`, `RV_R11_UI_screen0.jpg`)
- Splash: a clean white wordmark on black, an amber rail plus flag stripe, and a legal line. The `StingLogo` cue exists.
- Title:
  - The live garage sits behind a big two-line logo on the left with the subtitle "STREET RACING ACROSS AFRICA".
  - There is a "PRESS ENTER" plate.
  - The footer is micro text, about 11 px when scaled down, so hard to read at 1080p.

**Gaps**
1. No accessibility or first-run setup entry.
2. **The logo appears twice** on the title: the left wordmark and the wall graphic behind the car, which also uses the same type.
3. "PRESS ENTER" sits on a low-contrast plate and doesn't swap glyphs until the pad is touched.
4. Nothing moves except the camera. There is no logo-to-world handoff.

| | Cl | Hi | Po | Fe | Id |
|---|---|---|---|---|---|
| Forza | 8 | 8 | 9 | 8 | 9 |
| Ours | 7 | 6 | 6 | 6 | 7 |

### 2.2 Main / front-end hub

**Forza**
- FH5's hub is the world itself plus a pause map with tabs (Campaign, Cars, My Horizon …). RB opens map filters: https://kotaku.com/11-things-i-wish-i-knew-before-starting-forza-horizon-5-1848007497
- FH4 had big white info boxes, sized by importance (F9).
- FM2023's home is a rotating garage bay (F19). Its modes are listed in https://forza.net/news/forza-motorsport-preview
- FH5 animated menu backgrounds can be switched off: https://caniplaythat.com/2021/11/04/forza-horizon-5-accessibility-menu-deep-dive/
- Praise: "quicker to navigate" [REVIEW] https://www.windowscentral.com/forza-horizon-5-review
- Criticism: X1 and X3.

**Ours** (`FINAL_UI-01.jpg`, `RV_R12_UI_screen1.jpg`)
- Six tiles along the bottom: RACE (hero, white, with a context line "6 CARS · LAST: SAVANNA CIRCUIT · 1 LAP"), TIME TRIAL, GARAGE, CAREER (locked), SETTINGS, and QUIT as text.
- Top-right badges: car count, level ring, yellow CR pill.
- Key-hint bar.

**Gaps**
1. **The tile row covers the lower half of the hero car.** In `FINAL_UI-01` the Civic's wheels and bumper sit behind the TIME TRIAL and GARAGE tiles. Forza never puts the car behind chrome.
2. **The platform's white outline cuts across the tiles** as hard diagonal lines. A124 already notes this as a weakness.
3. **The logo appears three times**: the top-left wordmark, the wall graphic, and the wall wordmark.
4. Nothing tells you what to do next. Forza hubs always surface a next event or progress, but our CAREER tile is a dead "COMING SOON".
5. The level badge reads as "9 LV" in about 14 px type. There is no XP-to-next indicator.
6. The context line on RACE is Micro (16 px). Forza puts that information at H3 size.

| | Cl | Hi | Po | Fe | Id |
|---|---|---|---|---|---|
| Forza | 6 | 7 | 9 | 8 | 9 |
| Ours | 7 | 6 | 6 | 7 | 6 |

### 2.3 Car select / garage / car presentation

**Forza**
- A class letter plus PI number on every car (F15).
- Cars are bought through the Autoshow/outpost: [REVIEW] https://mobilesyrup.com/2021/11/04/forza-horizon-5-xbox-series-x-review/
- FM2023 lists cars as huge thumbnails in horizontal rails, which players hate (X5).
- FH5 car-change loads can take 30 s (X7).
- The showroom turntable/orbit with stat bars is **[UNSOURCED]**.

**Ours** (`FINAL_UI-02.jpg`, `docs/media/garage*.jpg`)
- Top-left switcher: ◂ class chip "D", "LIMPOPO DASSIE R", "CLASS D · 158 HP · 1,050 KG", "8 / 8" ▸.
- PAINT panel on the right with 8 swatches and lock badges.
- CUSTOMIZE tiles: CAR SELECT, PAINT, LIVERY (locked), WHEELS (locked), PERFORMANCE, EXHAUST SOUND.
- The live car sits on the pad.

**Gaps**
1. **No single performance number.** "Class D" is a letter only, with no 0–999 style rating, so cars in the same class can't be compared at a glance.
2. **The stats are a text line.** Bars (with a ghost delta) exist only inside the PERFORMANCE tab. Forza-style presentation puts four or five bars on the car card itself.
3. The car is again partly behind the tile row, and the platform outline crosses the PAINT panel.
4. Car switching is instant and silent visually. There is no "reveal" beat: no light sweep, name slam or engine start.
5. Locked categories (LIVERY, WHEELS) take two of six tiles: a third of the screen is dead ends.

| | Cl | Hi | Po | Fe | Id |
|---|---|---|---|---|---|
| Forza | 8 | 8 | 9 | 8 | 8 |
| Ours | 6 | 6 | 6 | 6 | 7 |

### 2.4 Upgrades / tuning

**Forza**
- FM2023 has per-car levels, Car Points, a required level shown per part, and a spider graph of balance; parts can be uninstalled for a refund (F16).
- After a backlash, the unlock levels were cut: https://www.thedrive.com/news/forza-motorsport-walks-back-controversial-car-upgrade-system-after-backlash.md
- FH5 has auto-upgrade to a target class [USER-guide]: https://sirusgaming.com/forza-horizon-5-how-to-upgrade-cars/
- FH5 has a telemetry HUD: https://progameguides.com/forza-horizon-5/how-to-turn-on-telemetry-in-forza-horizon-5/
- A live PI delta on hover is **[UNSOURCED]**. A forum bug about the stat card's PI disagreeing after an upgrade implies the card shows PI: https://forums.forza.net/t/ui-menus-stock-pi-shown-when-car-is-upgraded-3887076/591571

**Ours**
- There is no upgrade system. PERFORMANCE shows read-only `StatBar`s.

**Gaps**
- The whole screen is missing. This is a game-design decision first and a UI decision second, so the UI items are P2 and gated on the owner.

| | Cl | Hi | Po | Fe | Id |
|---|---|---|---|---|---|
| Forza | 7 | 8 | 8 | 9 | 7 |
| Ours | n/a | n/a | n/a | n/a | n/a |

### 2.5 Paint / livery

**Forza**
- A layer-based editor with groups, matte/gloss textures and community search (F21).

**Ours**
- PAINT: 8 solid swatches with names such as "SUNSCAR GREEN · ON THE CAR". Locked swatches show a padlock. The car previews the swatch live, so the feedback is good.
- LIVERY: locked.

**Gaps**
1. There is no finish choice (gloss, matte, metallic, chrome), even though "Jacaranda Chrome" is already a named paint.
2. There are no secondary colours or rims.
3. No livery layers.
4. There is no purchase confirmation beat beyond a sound.

| | Cl | Hi | Po | Fe | Id |
|---|---|---|---|---|---|
| Forza | 7 | 7 | 8 | 8 | 8 |
| Ours | 8 | 7 | 6 | 7 | 7 |

### 2.6 Race setup / event card

**Forza**
- Event cards state the required class near the bottom (F15).
- Harder settings visibly pay more (F14).
- FM2023 lets you choose starting position, AI difficulty, damage and rules: https://forza.net/news/forza-motorsport-builders-cup
- EventLab events can carry a custom event-flyer image: https://forza.net/news/forza-horizon-5-horizon-creatives

**Ours** (`RV_R12_UI_screen2.jpg`)
- Four track cards with real preview shots and minimap thumbnails.
- MODE / DIFFICULTY / LAPS rows with ‹ › values and a one-line description each.
- An amber START button.
- An info panel with the track name, "OPEN PLAINS · 1.17 KM · FLOWING", the lap record and a big map.
- This is our strongest menu.

**Gaps**
1. **No reward preview.** You can't see what P1, P2 or P3 pays, and you can't see what DIFFICULTY changes in credits (Forza's "harder pays more").
2. **No opponents preview.** We have a named roster (Tendai "Tidza" Moyo and others) that nobody sees before the race.
3. There is no car line, so you can't see which car you are taking. A "CAR: Limpopo Dassie R · D" row with a jump to the garage would fix that.
4. The info panel overlaps the live car and the platform lines (a composition problem again).
5. The selected track card's white frame and the amber left rail compete. Two focus signals is one too many.

| | Cl | Hi | Po | Fe | Id |
|---|---|---|---|---|---|
| Forza | 7 | 7 | 8 | 8 | 8 |
| Ours | 8 | 7 | 7 | 6 | 8 |

### 2.7 Loading

**Forza**
- Loading-screen music: https://www.asoundeffect.com/forza-5-game-audio/
- Weakness: long loads (X7).
- No source describes the loading-screen visuals (tips, art); **[UNSOURCED]**.

**Ours** (`CMP_B17_A126_ui_loading.jpg`, an older capture)
- A full-bleed darkened track shot, the track name in Display size, "HARARE · ZIMBABWE · 3 LAPS · MEDIUM" in amber, the flag stripe, a tip line, a thin progress bar, and a minimap on a glass disc.

**Gaps**
1. In that capture the backdrop is an upscaled, soft, older shot. It needs re-capturing (A131 did the menu cards, so check that loading uses the same shots).
2. The progress bar is 4 px and nearly invisible.
3. There is no "your car / your grid slot / opponents" information. Loading is the best moment to show the event's stakes.

| | Cl | Hi | Po | Fe | Id |
|---|---|---|---|---|---|
| Forza | 7 | 7 | 7 | 6 | 8 |
| Ours | 7 | 7 | 6 | 5 | 8 |

### 2.8 Pre-race grid intro

**Forza**
- FM2023 has practice with a lap target, per-corner scores and a choice of grid slot (F20).
- The FH5 race-start camera and countdown are **[UNSOURCED]**.

**Ours** (`FINAL_UI-03.jpg`, `RV_R11_UI_prerace_card.jpg`)
- `GridIntro` (a dolly pass with driver lower-thirds) exists.
- After it comes a lower-third intro card: "MBARE STREET CIRCUIT", a caption line, three key hints, "PRESS ENTER TO RACE", and a key-hint bar.
- The **whole race HUD is already live behind it**: the 6-row standings, the POSITION/LAP/TIME banner, BEST LAP, the minimap, and the speedo at 0 with ABS/TCS labels.

**Gaps**
1. **There are three overlapping layers on screen** (HUD, intro card, key-hint bar), so nothing is the hero. Forza-style broadcast intros own the screen until GO.
2. The key hints read "W/S drive A/D steer" in mixed case at Body size, inconsistent with the uppercase caption system.
3. You can't see your grid slot or your rival before GO.

| | Cl | Hi | Po | Fe | Id |
|---|---|---|---|---|---|
| Forza | 7 | 8 | 8 | 7 | 8 |
| Ours | 5 | 4 | 6 | 6 | 7 |

### 2.9 In-race HUD

**Forza**
- Corners are transparent and essential-only. Speed is in bold white, and the gear flashes at the limit (F10).
- The skill chain sits centre-screen in yellow (F11).
- Elements can be toggled (F12). There is a driving line (F13), plus a GPS route line and voice: https://www.gamepressure.com/forza-horizon-5/gps-voice-how-to-turn-it-off/zcf132
- Notification duration is adjustable (F3).
- FM2023's HUD is "relatively minimalistic" [REVIEW]: https://bleacherreport.com/articles/10091640-forza-motorsport-review-gameplay-videos-impressions-features-and-modes
- Weaknesses: X2 and X4.

**Ours** (`FINAL_UI-04.jpg`)
- Top-centre slanted banner (POSITION 4/6, LAP 1/3, TIME).
- Top-left 6-row standings with 3-letter codes, livery chips and gaps; the player row is white.
- Top-right BEST/LAST plate.
- Bottom-left heading-up minimap with a player chevron.
- Bottom-right 300 px gauge: blue speed arc, white/red tach, big digits, gear in an amber ring.
- ABS/TCS/BOOST labels; a "REWIND ×3" chip; rival name tags in the world.

**Gaps**
1. **The ABS/TCS/BOOST labels are illegible.** They are dim amber and grey at Caption/Micro size, about 10–12 px tall in the 1280 crop, sitting on the road with no plate. U5 already flags this. It is the X4 failure.
2. The **boost meter has no clear state**. A thin ring around the dial plus a "BOOST" micro label doesn't read at speed.
3. The standings list is always on, and the HUD has no element toggles or HUD scale. Forza lets you turn things off.
4. There is no driving line in the HUD yet (staged as an assist).
5. There is no skill or drift chain (D8 is staged).
6. All four corners and the top centre are occupied at once. Forza keeps the top band emptier.

| | Cl | Hi | Po | Fe | Id |
|---|---|---|---|---|---|
| Forza | 7 | 8 | 9 | 9 | 8 |
| Ours | 7 | 7 | 7 | 6 | 6 |

### 2.10 Pause

**Forza**
- The FH5 pause menu doubles as the hub/map with tabs; Page Up/Down switches tabs (F7).
- An in-race pause layout is **[UNSOURCED]**.

**Ours** (`CMP_B17_A126_ui_pause.jpg`)
- A left glass rail with "PAUSED", a track/mode caption, RESUME / RESTART / QUIT TO MENU, and a CONTROLS list.
- A right snapshot card (POSITION, LAP, BEST LAP).
- The race HUD is still visible.

**Gaps**
1. **There is no SETTINGS entry**, although the plan (§4.10) specifies one. Forza puts assists, HUD and audio one press from pause.
2. The live HUD under the scrim duplicates the snapshot card: two POSITION 4/6 readouts.
3. There is no depth-of-field blur on the background (the plan asks for it).
4. The CONTROLS list is mixed-case Body text, and it is the densest thing on the screen.

| | Cl | Hi | Po | Fe | Id |
|---|---|---|---|---|---|
| Forza | 7 | 7 | 8 | 7 | 8 |
| Ours | 7 | 6 | 6 | 6 | 7 |

### 2.11 Results / podium / reward reveal

**Forza**
- Separate reward types (F17).
- A slot-reel reveal with tier colours (F18).
- 1,876 Accolades feed XP: https://www.tomsguide.com/reviews/forza-horizon-5

**Ours** (`FINAL_UI-05.jpg`)
- "PODIUM P3" in Hero type with a "RACE · MBARE STREET CIRCUIT · 3 LAPS" caption.
- A 6-row table (POS, #, DRIVER, TEAM, TIME/GAP, BEST LAP, FL chip); the player row is white.
- A REWARDS card: "+2,500 CR", a credits line, "LEVEL 9" with an XP bar and "+250 XP".
- Key hints: RACE AGAIN, RESTART, MAIN MENU.

**Gaps**
1. **The race HUD stays on during results.** The banner (3/6, 3/3, 4:20.01), BEST LAP, minimap and speedo at 45 km/h all compete. The "PODIUM P3" title runs into the banner.
2. **The rewards are one card printed at once.** The plan's staged line items (POSITION, CLEAN RACE, FASTEST LAP, DIFFICULTY ×) and the podium camera moment don't come through in the capture.
3. There is no "what this unlocked" beat: paint, car or track progress.
4. There is no car or driver presentation. The camera stays on the car's rear in chase view.

| | Cl | Hi | Po | Fe | Id |
|---|---|---|---|---|---|
| Forza | 8 | 8 | 9 | 9 | 8 |
| Ours | 6 | 5 | 5 | 6 | 7 |

### 2.12 Settings / accessibility

**Forza**
- F3–F8. FH5 won The Game Awards 2021 for Innovation in Accessibility. Can I Play That gave it 9/10 and two awards: https://caniplaythat.com/2021/12/13/can-i-play-that-accessibility-awards-2021-the-winners/
- FM2023 was called the "gold standard" for physical access: https://inverse.com/gaming/forza-motorsport-review-accessbility-settings-disability-controls
- Its weak spots are a narrator that is "largely unhelpful" in places and no motion-blur toggle at FH5's launch (X8).

**Ours** (`RV_R12_UI_screen4.jpg`)
- Tabs AUDIO · DISPLAY · CONTROLS · ASSISTS · CREDITS, switched with Q/E.
- 860 px rows with 10-segment sliders; the selected row is white.
- A description panel on the right ("MASTER — Overall volume of the game.").
- AUDIO already has six channels including INTERFACE, which matches F8.

**Gaps**
1. **No ACCESSIBILITY tab.** We are missing: text size, HUD scale, high-contrast plates, colour-blind UI theme (focus not by hue), reduce motion (static backdrop, no wipes, no camera drift), notification duration, and HUD element toggles.
2. The selected-row state is white fill plus an amber rail. It depends on luminance, so it is colour-safe, but nothing announces the state change for colour-blind players beyond that.
3. Multi-value rows cycle with ‹ ›. Forza's popout list (F6) is faster for QUALITY or CAMERA.
4. There are no cue previews for audio (F5): the INTERFACE slider plays Confirm, but the others are silent.

| | Cl | Hi | Po | Fe | Id |
|---|---|---|---|---|---|
| Forza | 8 | 7 | 8 | 9 | 7 |
| Ours | 8 | 7 | 7 | 6 | 6 |

### 2.13 Credits

**Forza**
- No source describes Forza's credits screens **[UNSOURCED]**. Professional practice is role-grouped columns on a slow scroll.

**Ours** (`RV_R11_UI_screen5.jpg`)
- A glass panel with Hero "SUNSCAR RUN", then a wall of Body text: full Sketchfab URLs with 32-character hashes, about 14 lines per section, auto-scrolling.

**Gaps**
1. The URL hashes are unreadable noise.
2. There is no grouping hierarchy beyond amber headers.
3. Nothing honours the people (Design & code is one line).
4. The density means the screen reads as a licence dump. Fine for legality, but poor craft.

| | Cl | Hi | Po | Fe | Id |
|---|---|---|---|---|---|
| Forza (unsourced) | 7 | 7 | 7 | 5 | 7 |
| Ours | 4 | 4 | 5 | 5 | 6 |

### 2.14 Score summary

Each cell is the mean of the five axes.

| Screen | Forza | Ours | Δ | Biggest single gap |
|---|---|---|---|---|
| Boot / title | 8.4 | 6.4 | 2.0 | no accessibility entry, the logo shown twice |
| Main hub | 7.8 | 6.4 | 1.4 | car hidden behind tiles, no "next up" |
| Garage / car | 8.2 | 6.2 | 2.0 | no performance number, no reveal |
| Upgrades | 7.8 | — | — | system absent (owner decision) |
| Paint / livery | 7.6 | 7.0 | 0.6 | no finishes or layers |
| Race setup | 7.6 | 7.2 | 0.4 | no reward / opponent preview |
| Loading | 7.0 | 6.6 | 0.4 | no stakes shown |
| Grid intro | 7.6 | 5.6 | 2.0 | the HUD is live under the intro card |
| HUD | 8.2 | 6.6 | 1.6 | illegible assist and boost labels, no toggles |
| Pause | 7.4 | 6.4 | 1.0 | no SETTINGS, duplicate readouts |
| Results | 8.4 | 5.8 | **2.6** | the HUD stays on, no staged reveal |
| Settings / a11y | 7.8 | 6.8 | 1.0 (a11y alone: ~4) | no accessibility tab |
| Credits | 6.6 | 4.8 | 1.8 | a URL wall |

---

## 3. Adoption backlog

**Conventions**
- Every item is checkable on a 1920×1080 capture taken by the existing capture harness, unless noted.
- Script names are under `Assets/SunscarRun/Scripts/UI/`.
- **Test contract:** every item must keep `docs/UI_POLISH_PLAN.md` §1 intact:
  - the `Screen` enum may only be appended to
  - `PosText`, `PauseMenuText` and `ResultRowsText` keep their formats
  - `panel`, `resultsTitle` and `bestText` keep their names
- Effort: S ≤ ½ day, M 1–2 days, L 3+ days.

### P0: do first (the biggest perceived-quality gaps, all low-risk)

**P0-1 · Results: own the screen, then stage the reward reveal**
- **Change**
  - When results open, fade out every race-HUD group over 0.22 s: banner, BEST/LAST, minimap, gauge, nitro, ABS/TCS, name tags and toasts.
  - Cut to a podium/orbit camera on the player car.
  - Then stage the rewards as separate beats, each with its own count-up and cue: POSITION → CLEAN RACE → FASTEST LAP → DIFFICULTY ×n → **TOTAL CR** (the pill pulses) → XP bar → LEVEL UP (if any) → UNLOCKED card (paint or car, if any).
  - Enter skips to the end state, and a second Enter takes the default button.
- **Forza pattern:** FM2023 separates reward types (F17); FH turns a reveal into a ceremony (F18).
- **Keep it original:** no slot reel and no "spin". Our reveal is a **"Kombi rank" tally**: each line item slides in like a destination board at a taxi rank, printed on our glass in amber. The P1 title stays "MAKOROKOTO!". Use the steel-drum `StingPodium` and `CashTick`.
- **Unity**
  - `RaceHUD.ShowResults()` and its update block (the stagger code around lines 826–870).
  - Add a `CanvasGroup hudGroup` that wraps everything built in `BuildBoard` / `BuildCluster` / the banner. Fade it with `UITween.Alpha`.
  - The orbit camera reuses `GarageOrbitCam` logic, or a light `ResultsCam` on the race camera rig.
  - Line items use `UITween.CountUp` plus `UISfx.Cue.CashTick` / `CashTotal`.
  - Keep `resultsTitle` and `ResultRowsText` unchanged.
- **Effort:** M
- **Acceptance**
  - (a) A capture 1.0 s into results shows no banner, gauge, minimap, standings or BEST plate.
  - (b) A capture at +3.5 s shows ≥ 3 separate reward line items, each with a label and a value, and a TOTAL row in H2 or larger.
  - (c) A capture after level-up shows the LEVEL text in amber at ≥ H2.
  - (d) The camera is not the chase view; the car's side or front three-quarter is visible.
  - (e) The `ResultRowsText` test still passes.

**P0-2 · Accessibility tab and first-run prompt**
- **Change**
  - Add an **ACCESSIBILITY** tab to Settings, placed before CREDITS, with these rows:
    - TEXT SIZE 100/115/130/150 %
    - HUD SCALE 80–130 %
    - HIGH CONTRAST (plates at 0.92 alpha, TextDim → Text)
    - COLOUR-BLIND UI (Off / Deuter / Protan / Tritan): swaps Positive/Negative/Purple to a safe set, and adds a shape cue (▲▼◆) to every colour-coded delta
    - REDUCE MOTION (static title camera, fades instead of wipes, no tile overshoot, no camera drift)
    - NOTIFICATION TIME (2/4/6 s)
    - HUD ELEMENTS (standings, minimap, name tags, delta chip: each On/Off)
  - On first launch, before Title, show a one-screen card: "Set up text size, contrast and motion?" with [ACCESSIBILITY] and [LATER].
  - The Title footer gets a permanent "ⓨ/F1 ACCESSIBILITY" hint.
- **Forza pattern:** F1–F4, F12.
- **Keep it original:** use our glass rows, our segmented sliders, and our own wording and icons. Include a sample HUD readout that updates live in the description panel.
- **Unity**
  - `MainMenu.BuildSettings` (`SettingTabs`) gets new `Choice`/`Slider` rows.
  - New `AccessibilitySettings` static (PlayerPrefs `sunscar.a11y.*`).
  - `UITheme` gets a `TextScale` multiplier applied in `UITheme`'s text factory.
  - `PaletteUI` gets a `ColourSet` swap.
  - `ScreenTransition` and `UITween` read `ReduceMotion` (OutBack → OutCubic, wipe → 0.16 s fade).
  - `RaceHUD` reads the element toggles and `HudScale` (scale the root `RectTransform`s, not the canvas, so the test widths still hold).
  - The first-run card goes through `MainMenu.BuildSplash`.
  - Don't renumber `Screen`; the card is an overlay.
- **Effort:** M–L
- **Acceptance**
  - (a) A Settings capture shows six tabs including ACCESSIBILITY, with the rows listed above.
  - (b) At TEXT SIZE 150 %, the main-menu RACE context line measures ≥ 24 px cap height and still fits its tile.
  - (c) COLOUR-BLIND Deuter: a HUD capture with a delta chip shows a ▲/▼ glyph next to the number.
  - (d) REDUCE MOTION: two Title captures 2 s apart are pixel-identical in the camera region.
  - (e) HUD ELEMENTS standings OFF: a race capture shows no standings list.
  - (f) A first-launch capture (with PlayerPrefs cleared) shows the prompt card.

**P0-3 · The car is the hero: menu composition pass**
- **Change**
  - On Main, Garage, Race setup and Settings, re-frame so the car's full silhouette (wheels included) sits in the band between the screen title and the top of the tile row, and no UI plate overlaps the car's bounding box.
  - Lower the tile height from 220 to 168 and put the tile row 24 px lower.
  - Hide or shorten the platform outline where it crosses UI: mask it to the pad, or fade it at the camera's near edge.
  - **Remove duplicate logos.** Keep the wall graphic as the brand, drop the top-left "SUNSCAR RUN" text on Main, and keep the big wordmark only on Title (or the wall only).
- **Forza pattern:** F9 (box size and position reflect importance); F19 (the car is the centre of the home screen).
- **Keep it original:** keep our NFS-style tiles and garage hall. The rule is ours: *one brand mark per screen, the car never under chrome.*
- **Unity**
  - `MainMenu.BuildStage` camera anchors and the per-screen camera targets ("camera reacts to the selected tile", plan §4.3).
  - `GarageOrbitCam.Focus.Hero` framing: yaw, pitch, distance and FOV, plus a screen-space offset so the car centre sits at about (960, 430).
  - The `UITile` size constant in `UITheme` / `MainMenu.BuildMain`.
  - The `GaragePlatform` outline material (alpha fade by view angle), or a shorter outline on the camera side.
  - Keep the tile order and index 2 = GARAGE.
- **Effort:** M
- **Acceptance**
  - (a) In `UI_mainmenu` and `HD_garage` captures, both front-wheel contact patches are visible and above the top edge of the tile row.
  - (b) No white platform line intersects any glass plate.
  - (c) Each screen capture shows the Sunscar wordmark at most once (counting the wall graphic as one).
  - (d) MenuFlow still passes.

**P0-4 · HUD legibility and plates (assist, boost, gear)**
- **Change**
  - Replace the floating ABS/TCS/BOOST text with a **status strip** on a glass plate under the gauge: three 44×28 icon chips (ABS, TCS, BOOST), white icon plus 20 px Caption label.
  - Each chip flashes Amber when it intervenes. BOOST shows a fill bar with READY / CHARGING / EMPTY states.
  - The gear digit moves to H1 white inside the ring. The ring flashes Redline at the shift point (keep `ShiftLightOn`).
  - Give every HUD text a plate. Nothing sits directly on the road.
  - Raise the minimum HUD type to Caption 20 px; Micro is banned in the HUD.
- **Forza pattern:** F10 (essential-only, bold speed, gear flashes at the limit), fixing Forza's own weakness X4 (background panels).
- **Keep it original:** our slanted glass and our amber/teal set. Boost keeps the Sunscar name and the TarpBlue→NitroFull gradient, a nod to Mbare market tarps.
- **Unity**
  - `RaceHUD.BuildCluster` and `UpdateCluster` / `UpdateNitro`.
  - `CircularGauge` (gear label size; the shift flash already exists).
  - New `HudStatusStrip` in `UIWidgets.cs`.
  - Icons come from the staged Tabler set (`UIStaging`).
  - Keep `NitroBarFill == Nitro.Tank`, `GearText` and `RpmBarFill`.
- **Effort:** S–M
- **Acceptance**
  - (a) In a `N2_*_b` race capture at 1920×1080, every HUD glyph has cap height ≥ 14 px and sits on a plate of alpha ≥ 0.6.
  - (b) A reviewer can read ABS, TCS and BOOST from the full frame at 100 %, without zooming in.
  - (c) With boost full, the strip reads READY in a capture.
  - (d) The HUD tests pass.

**P0-5 · Pre-race: one layer at a time (grid intro → event card → GO)**
- **Change**
  - While `GridIntro.Active` or the intro card is up, the race HUD group is hidden (alpha 0).
  - The intro card becomes a proper **event card**, a lower-third: track name, then a meta line (RACE · 3 LAPS · MEDIUM), then **YOUR GRID SLOT P4 of 6**, then **RIVAL: T. MOYO (MUSIKA MOTORSPORT)** with a livery chip, then **PODIUM PAYS 2,500 / 1,800 / 1,200 CR**.
  - Controls collapse to one line of three KeyHintBar chips (no mixed-case text).
  - On Enter: the card slides out, the HUD fades in at 0.22 s with a 0.04 s stagger per corner, and then the gantry lights start.
- **Forza pattern:** F20 (FM2023's grid stage makes the starting slot a fact); F14 (stakes visible before the race).
- **Keep it original:** a broadcast lower-third in our glass with a livery bar, and Shona/Ndebele place and driver names. No Forza "Drivatar" terminology; say "rival".
- **Unity**
  - `RaceHUD.BuildIntroCard` / `ShowIntro` (keep the `panel` name and reflection fields).
  - Hide/show the HUD `CanvasGroup` from P0-1.
  - `GridIntro` lower-thirds already exist; add the grid slot.
  - Reward values come from the existing credits formula in `RaceManager` / `loop.CreditsEarned` logic (expose a static `PodiumPayout(diff)`).
  - Rival = the AI directly ahead, or the roster's named rival.
- **Effort:** S–M
- **Acceptance**
  - (a) A capture during the intro card shows no standings, banner, gauge or minimap.
  - (b) The card shows a grid slot, a rival name and podium payouts.
  - (c) No mixed-case control text on the card.
  - (d) A capture 0.5 s after Enter shows the HUD fully back, with the gantry visible.

### P1: next (Forza-grade decision support and feedback)

**P1-1 · Car card: performance rating + stat bars on the card (Garage, Race setup)**
- **Change**
  - Add a **Sunscar Rating (SR) 100–999** next to the class letter, computed from `VehicleConfig`: power-to-weight, grip, top speed. The class bands map to SR ranges.
  - Show 5 `StatBar`s (SPEED, ACCEL, HANDLING, BRAKING, GRIP) under the switcher on every Garage tab, not only PERFORMANCE. When browsing, a green or red ghost segment shows the delta versus the equipped car.
  - The Race setup gets a CAR row showing "Limpopo Dassie R · D 412" that jumps to the Garage (CAR SELECT).
- **Forza pattern:** F15 (class + number); F16 (visualise the change before committing).
- **Keep it original:** our own scale name and range, and the class chip in our white tile style. Don't use Forza's class colours or letters beyond the D/C/B/A/S convention we already have.
- **Unity:** `MainMenu.BuildGarage` / `RefreshGarage`; `StatBar` in `UIWidgets.cs`; a new static `CarRating.Compute(VehicleConfig)`; `BuildQuickRace` gets a row (append it after LAPS and before START, then re-check the row semantics in plan §4.5; START index tests).
- **Effort:** M
- **Acceptance:**
  - (a) A Garage capture shows "D ###" plus 5 bars with numbers.
  - (b) Browsing to another car shows ghost deltas.
  - (c) The Race setup capture shows the CAR row.

**P1-2 · Car reveal beat on switch**
- **Change:** when switching cars, run a 0.6 s beat:
  1. the platform light dips
  2. the new car fades in under a light sweep (rim lights pulse ×1.8)
  3. the name slams in at H2 with OutBack
  4. the exhaust plays a start-up blip (`RevPreview`)
  5. the `TileSlide` + door-close cue plays
- **Forza pattern:** Autoshow and garage presentation ceremony (FM2023 home bay F19). The exact Forza timing is [UNSOURCED].
- **Keep it original:** the garage hall, jacaranda neon and our cue family.
- **Unity:** `MainMenu.ShowCar`, `GaragePlatform` pulse, `RevPreview`, `UISfx`.
- **Effort:** S
- **Acceptance:** two captures 0.15 s and 0.6 s after a switch differ (sweep visible, then the settled name). The car is never missing for more than 0.2 s.

**P1-3 · Main hub "NEXT UP" + progress**
- **Change**
  - The RACE hero tile shows a **next-up event**: the last track, or the first unbeaten podium, with its reward.
  - A slim XP bar under the level ring in TopBadges reads "LV 9 · 62 %".
  - The CAREER tile shows a progress teaser instead of "COMING SOON": for example "PODIUMS 3 / 12 TRACK-MODE COMBOS".
- **Forza pattern:** Forza hubs always surface the next activity and progression (FM2023 home modes; FH Accolades feeding progress). Avoid X2 and X3: one suggestion, not twenty.
- **Unity:** `MainMenu.BuildMain`, `RefreshBadges`, `TopBadges` (`UIWidgets.cs`), `PlayerLevel.Progress01`, `RaceRecords`.
- **Effort:** S–M
- **Acceptance:** a Main capture shows a reward value on the RACE tile and an XP progress fill at TopBadges.

**P1-4 · Pause: SETTINGS entry, background blur, no duplicates**
- **Change**
  - Add SETTINGS between RESTART and QUIT. Ask whether the `PauseMenuText` test can be extended; if not, add it as the 4th item only after updating Verify with the owner.
  - It opens the same Settings screen as an overlay (AUDIO / ASSISTS / ACCESSIBILITY).
  - The URP DoF weight goes to 1 on unscaled time.
  - The race HUD group fades to 0 while paused (the snapshot card carries the data).
  - CONTROLS becomes a KeyHint grid in Caption uppercase.
- **Forza pattern:** settings reachable from pause; F7 tab switching.
- **Unity:** `RaceHUD.BuildPause` / `ShowPause` / `RefreshPause`; the Settings builder is shared out of `MainMenu`. Factor `BuildSettings` into a `SettingsPanel` class both can host.
- **Effort:** M (the contract change needs owner sign-off)
- **Acceptance:** a pause capture shows 4 items including SETTINGS, a blurred background, and no second POSITION readout.

**P1-5 · Driving line + notification discipline**
- **Change**
  - Ship the staged `BrakingLine` assist (green/yellow/red, colour-safe variant).
  - Toasts: maximum 1 on screen; a queue with priority (FINAL LAP > FASTEST LAP > NEW RECORD > callouts); duration from P0-2.
  - Callouts never cover the road's vanishing point: keep the band y 300–620 clear.
- **Forza pattern:** F13; it avoids X2.
- **Unity:** `RaceHUD.ShowToast` queue; `BrakingLine` per `CONTROLS_ASSISTS_PLAN.md`.
- **Effort:** M
- **Acceptance:** on the Mbare hairpin approach with FULL, the capture shows red sections. A capture with two triggers at once shows one toast only.

**P1-6 · Skill / drift chain readout (when D8 ships)**
- **Change:** a centre-low chain readout appears only while a chain is live:
  - the chain score in Number 66 Amber
  - the multiplier as a ring that fills toward the next ×
  - the last move name in Caption ("SLIDE", "NEAR MISS", "KOMBI DODGE")
  - on bank: "BANKED +4,250" in Positive, then fly into the cash pill
  - on a crash: a Negative shake, "LOST"
- **Forza pattern:** F11 (centre-screen chain with priority over scenery). Rules: the chain banks only if it ends cleanly (GamesRadar link in F11).
- **Keep it original:** our move names from local driving culture, and our amber. No "skill song" mechanic.
- **Unity:** the D8 staged scripts (`AgentScripts/Staging/Drift/`); new `ChainReadout` widget in `UIWidgets.cs`; `UITween.Punch` / `Shake`.
- **Effort:** M
- **Acceptance:** a drift capture shows the score, the multiplier ring and the move name, within the centre-low safe area (y 160–360 from the bottom).

**P1-7 · Race setup: reward + opponent preview, one focus signal**
- **Change**
  - The info panel adds REWARDS (P1/P2/P3 CR) and a DIFFICULTY bonus line ("HARD +20 % CR").
  - It adds a 6-face grid strip: livery chip + 3-letter code per opponent.
  - The selected track card keeps the white frame only; drop the amber rail.
- **Forza pattern:** F14 and F15.
- **Unity:** `MainMenu.BuildQuickRace` / `RefreshQuickRace`.
- **Effort:** S
- **Acceptance:** the capture shows payouts that change when DIFFICULTY changes, plus 5–6 opponent chips.

**P1-8 · Title polish**
- **Change**
  - The PRESS prompt is glyph-aware from the first frame (show the keyboard and pad glyphs together until one is used).
  - Bump the footer to Caption.
  - A logo→world handoff: the wordmark scales from the splash position to the title position over 0.4 s while the wipe reveals the garage.
- **Forza pattern:** title as a tone-setter plus quick access (F1).
- **Unity:** `MainMenu.BuildTitle` / `BuildSplash`; `KeyHintBar`.
- **Effort:** S
- **Acceptance:** the Title capture shows both glyphs, and footer text cap height ≥ 12 px.

### P2: later (bigger systems, or owner decisions first)

**P2-1 · Paint finishes + secondary colour + rims**
- **Change:** GLOSS / MATTE / METALLIC / CHROME as a second rail under the swatches; a SECONDARY rail; rim colour.
- **Forza pattern:** layered customisation (F21).
- **Keep it original:** swatch names from places, such as "Zambezi Mist" and "Gold Coast".
- **Unity:** `MainMenu.BuildGarage` PAINT; car material smoothness/metallic per finish.
- **Effort:** M
- **Acceptance:** a matte car capture shows no specular highlight on the roof.

**P2-2 · Livery editor v1 (pattern stamps, not free vinyls)**
- **Change:** 3 layers (base, pattern, number), drawn from an **original African pattern library**:
  - geometric house-painting style
  - wax-print-like circles
  - shweshwe-like micro patterns
  - flag-stripe slashes
  - all drawn in-house or CC0
- **Forza pattern:** the layer and group model (F21), scaled down.
- **Unity:** a new decal projector on the car; the LIVERY tile unlocks.
- **Effort:** L
- **Acceptance:** a garage capture shows a pattern layer on the car, with a layer list (1–3) in the panel.

**P2-3 · Upgrades (if the owner wants progression)**
- **Change:** a part list; each part shows cost, SR delta (+18 → B), and a five-axis balance graph before purchase. Uninstall refunds.
- **Forza pattern:** F16, learning from the FM2023 backlash (don't gate basics behind high levels): https://www.thedrive.com/news/forza-motorsport-walks-back-controversial-car-upgrade-system-after-backlash.md
- **Unity:** new `UpgradePanel` in the Garage PERFORMANCE tab; `VehicleConfig` modifiers; `SaveData` migration.
- **Effort:** L
- **Acceptance:** a capture shows a highlighted part with an SR delta and a graph overlay (current vs. new).

**P2-4 · Credits redesign**
- **Change:**
  - Role-grouped two-column layout: Hero, then DESIGN & CODE, then 3D MODELS (model name · author · licence, **no URL hashes**), then FONTS · ICONS · SOUND · MUSIC.
  - Add a footnote "full links in CREDITS.md / in-game QR".
  - Scroll at 40 px/s, and hold 1.5 s on each section header.
- **Unity:** `MainMenu.BuildCredits`; `ModelCredits` gets a short-form formatter.
- **Effort:** S
- **Acceptance:** the capture shows no string longer than 40 characters without spaces, and section headers at H2.

**P2-5 · Popout option lists + audio cue previews in Settings**
- **Change:**
  - Enter on a multi-value row opens a vertical list of all values (F6).
  - Every audio slider previews its channel (music sting, engine blip, ambient bed, UI tick).
  - ASSISTS rows preview the line and ABS chips in the description panel.
- **Unity:** `MainMenu.BuildSettings` / `RefreshSettings`; `UISfx`; `AudioMix`.
- **Effort:** S–M
- **Acceptance:** a capture with QUALITY open shows the Low–Ultra list.

**P2-6 · Loading: stakes + re-captured art**
- **Change:**
  - Re-capture the loading backdrops from the A131 hero viewpoints.
  - Thicken the bar to 8 px with a percent readout.
  - Add the P0-5 grid-slot, rival and payout block on the right under the minimap.
- **Unity:** `ScreenTransition` Load card; `Resources/UI/TrackShots`.
- **Effort:** S
- **Acceptance:** the loading capture is sharp (no upscale softness at 100 % crop) and shows the grid slot and payouts.

**P2-7 · First-run setup flow**
- **Change:** extend the P0-2 prompt into a 3-card flow: ACCESSIBILITY → ASSIST PRESET (the existing `PRESET` row) → QUALITY.
- **Forza pattern:** F2.
- **Effort:** S (after P0-2)

---

## 4. Sunscar UI design principles

1. **One hero per screen.** The car, the race or the result owns the frame. When a menu, intro card or results card opens, everything else (especially the race HUD) fades to 0 within 0.22 s. The car is never covered by chrome, and the brand mark appears at most once per screen.

2. **Type scale is fixed and has a floor.** It is the `UITheme` scale:
   - Hero 168, Display 96, H1 64, H2 44, H3 32, Body 26, Caption 20, Micro 16, all at 1080p.
   - The face is Barlow Condensed italic for every role except Body (Barlow Medium) and Numbers (upright, `UITheme.Mono`).
   - **Caption 20 is the minimum anywhere in the HUD and on any actionable control.** Micro is for legal and footers only.
   - Everything is UPPERCASE except Body.
   - Accessibility text scale multiplies all roles, up to 150 %.

3. **Colour tokens: one warm accent, data colours mean one thing each.** All tokens come from `PaletteUI` / `Palette`:
   - Glass `#0E1116` (0.72 HUD / 0.78 menu) plus GlassEdge.
   - Text `#FFFFFF`, TextDim `#B8BEC8`, TextMute `#6E7581`.
   - **Amber `#F2C14E`** is the only accent: focus rail, cash, rewards, level.
   - CashPill `#FFD200` is for money only.
   - Positive `#38C96B` / Negative `#F0503C` for deltas, Purple `#B36BFF` for personal best, Redline `#E8402F` for limits and warnings.
   - Nitro `#2E86AB` → `#7FE3FF` for boost only.
   - Never use magenta or pink as an accent. That is Horizon's brand.

4. **Colour is never the only signal.** Every colour-coded state also has a shape, position or word: ▲/▼ on deltas, white fill for focus (a luminance change), and READY/EMPTY words on boost. The colour-blind sets swap hues but keep the shapes.

5. **Every input answers within 100 ms, with sound and motion from one family.**
   - Hover 0.12 s OutCubic ×1.04
   - Select 0.22 s OutBack(1.4) ×1.06
   - Press 0.06 s ↓ / 0.22 s ↑
   - Screen enter 0.22 s + 0.04 s stagger
   - In-menu screen change 0.16 / 0.20 s
   - Big change: a 0.24 / 0.28 s slanted wipe
   - Count-ups 0.9 s OutQuint
   - No blocking animation longer than 0.4 s, and every sequence can be skipped with Enter/Ⓐ.
   - Reduce Motion swaps OutBack for OutCubic and wipes for fades.

6. **Cues are mapped, not decorative** (`UISfx.Cue`):
   - Move or Hover for focus, Confirm or Select for commit, Back for retreat
   - Error/Locked always with a ±8–10 px shake
   - Tab for category, CashTick at 20 Hz max then CashTotal
   - steel-drum stings (`StingPodium`, `StingLevelUp`, `StingRecord`) only for earned moments
   - UI sounds play during pause and follow the INTERFACE slider.

7. **Three presses to drive.** From Title, Enter → RACE → START must reach the loading screen. RACE AGAIN is the default results button. Any new screen must not add a press to this path, which is Forza's biggest documented complaint (X1).

8. **Show the consequence before the commitment.** Any choice that changes rewards, performance or difficulty shows its effect on the same screen before confirm: payouts per difficulty, SR delta, stat-bar ghosts, grid slot. Hidden maths is not allowed.

9. **The HUD is essential-only, on plates, and switchable.** The corners hold position and lap (top), speed, gear and boost (bottom right), and the map (bottom left). Everything else is transient and queued: one toast at a time, a centre band kept clear. Every HUD text sits on Glass ≥ 0.6. Every element can be turned off in Accessibility.

10. **African identity is in content and craft, not in stickers.**
    - Place names, driver names and local words for the big moments (MAKOROKOTO!).
    - Palette names from the land (jacaranda, Zambezi Mist, laterite).
    - Steel-drum and mbira-like stings.
    - Patterns drawn from African textile and wall-painting geometry (made in-house or CC0) in livery and loading art.
    - The flag stripe stays a 3 px, 60 % motif under titles only. It is never a banner, and never more than one per screen.

---

## 5. Suggested order and review

1. **Day 1:** P0-1 (results) and P0-5 (pre-race) share the new HUD `CanvasGroup`, so do them together. Then P0-4 (HUD plates).
2. **Day 2:** P0-3 (composition: camera and tile height), then start P0-2 (accessibility; its `TextScale` and `ReduceMotion` hooks touch `UITheme`/`UITween`, so land them before the P1 widgets).
3. **Then:** P1-1, P1-7 and P1-3 (decision support), then P1-4 (needs the owner's OK to extend `PauseMenuText`), then P1-5 and P1-6 (gated on the staged assists and D8).

Review each item with a 1920×1080 capture pair (before/after) named `FZ_<item>_*.jpg` in `Screenshots/`, scored against its acceptance lines. Re-run Verify MenuFlow plus the HUD tests after every item that touches `MainMenu` or `RaceHUD`.

---

## Appendix A — Forza sources used (all links)

- Xbox Wire, FH5 accessibility: https://news.xbox.com/en-us/2021/11/04/gaming-for-everyone-the-accessibility-features-of-forza-horizon-5/
- Xbox Wire, FM2023 accessibility / Blind Driving Assists: https://news.xbox.com/en-us/2023/04/27/forza-motorsport-accessibility-features-blind-driving/
- Can I Play That, FH5 menu deep dive: https://caniplaythat.com/2021/11/04/forza-horizon-5-accessibility-menu-deep-dive/
- Can I Play That, FH5 review: https://caniplaythat.com/2021/11/04/forza-horizon-5-accessibility-review-can-i-play-that/
- Can I Play That, 2021 awards: https://caniplaythat.com/2021/12/13/can-i-play-that-accessibility-awards-2021-the-winners/
- Family Gaming Database, FH5: https://www.familygamingdatabase.com/en-us/accessibility/Forza+Horizon+5
- Forza support, FM2023 accessibility (excerpt): https://support.forza.net/hc/en-us/articles/20964254277267-Forza-Motorsport-Accessibility-Support
- Forza support, FH5 accessibility (excerpts):
  - https://support.forza.net/hc/en-us/articles/4409280058259-Forza-Horizon-5-Accessibility-Support
  - https://support.forza.net/hc/en-us/articles/46523995129747-Forza-Horizon-5-Accessibility-Support
- Forza support, FH4 accessibility (excerpt): https://support.forza.net/hc/en-us/articles/360001999047-FH4-Accessibility-Support
- Forza support, PI and classes: https://support.forza.net/hc/en-us/articles/360005372033-FH3-Performance-Index-and-Classes
- forza.net, FM2023 Builders Cup: https://forza.net/news/forza-motorsport-builders-cup
- forza.net, FM2023 preview: https://forza.net/news/forza-motorsport-preview
- forza.net, FH5 Horizon Creatives: https://forza.net/news/forza-horizon-5-horizon-creatives
- Inverse, Blind Driving Assists: https://www.inverse.com/gaming/forza-motorsport-blind-driving-assists
- Inverse, FM accessibility review: https://inverse.com/gaming/forza-motorsport-review-accessbility-settings-disability-controls
- Kotaku, FH5 settings to change: https://kotaku.com/before-you-start-five-settings-to-change-in-forza-hori-1848004522
- Kotaku, FH5 things I wish I knew: https://kotaku.com/11-things-i-wish-i-knew-before-starting-forza-horizon-5-1848007497
- Mechanics of Magic, FH4 UI analysis: https://mechanicsofmagic.com/?p=6144
- GamesRadar, FH5 skill chain: https://www.gamesradar.com/games/forza-horizon/forza-horizon-5-ultimate-skill-chain
- GamePressure, FH5 GPS voice: https://www.gamepressure.com/forza-horizon-5/gps-voice-how-to-turn-it-off/zcf132
- GamePressure, FH5 controls: https://www.gamepressure.com/forza-horizon-5/controls-keybinds/zcf1b3
- Pro Game Guides, FH5 telemetry: https://progameguides.com/forza-horizon-5/how-to-turn-on-telemetry-in-forza-horizon-5/
- Pro Game Guides, FH5 Super Wheelspins: https://progameguides.com/forza-horizon-5/how-to-get-super-wheelspins-in-forza-horizon-5/
- Charlie Intel, PI explained: https://charlieintel.com/forza/forza-motorsport-pi-explained-what-is-performance-index-279227
- The Drive, FM upgrade walk-back: https://www.thedrive.com/news/forza-motorsport-walks-back-controversial-car-upgrade-system-after-backlash.md
- Wikipedia, FM2023: https://en.wikipedia.org/wiki/Forza_Motorsport_(2023_video_game)
- A Sound Effect, FH5 audio: https://www.asoundeffect.com/forza-5-game-audio/
- Turn 10 ident:
  - https://www.avid.wiki/Turn_10_Studios
  - https://territorystudio.com/project/turn-10-logo-animation/
- Reviews:
  - https://www.windowscentral.com/forza-horizon-5-review
  - https://mobilesyrup.com/2021/11/04/forza-horizon-5-xbox-series-x-review/
  - https://waytoomany.games/2023/10/17/review-forza-motorsport-2023/
  - https://bleacherreport.com/articles/10091640-forza-motorsport-review-gameplay-videos-impressions-features-and-modes
  - https://www.tomsguide.com/reviews/forza-horizon-5
  - https://www.linkedin.com/pulse/gaming-accessibility-we-yet-david-vosnacos
- Forum, Steam and fan sources (user opinion):
  - https://forums.forza.net/t/everything-wrong-with-fh5-in-my-opinion/741893
  - https://forums.forza.net/t/menu-system-is-exhausting/627950
  - https://forums.forza.net/t/the-little-things-that-annoy-you-about-fh5/786773
  - https://forums.forza.net/t/game-takes-incredibly-long-time-to-load-to-the-main-menu-post-v3-pc/657502
  - https://forums.forza.net/t/ps5-pro-very-long-loading-times-when-changing-cars-or-accessing-collection-slow-tune-loading/773542
  - https://forums.forza.net/t/ui-menus-stock-pi-shown-when-car-is-upgraded-3887076/591571
  - https://forums.forza.net/t/forza-horizon-3-game-guide-faq/36955/51
  - https://forums.forza.net/t/vinyl-group-management/601119
  - https://forums.forza.net/t/new-vinyl-texture-feature/550631
  - https://steamcommunity.com/app/2440510/discussions/0/3881597531960969083/?l=english
  - https://steamcommunity.com/app/1293830/discussions/0/3726198599699661014/?l=german
  - https://steamcommunity.com/app/1551360/discussions/0/3193615072211109162
  - https://sirusgaming.com/forza-horizon-5-how-to-upgrade-cars/
  - https://dotesports.com/?p=515217

**Not reachable (403):** gameuidatabase.com, ArtStation (Playground UI artist portfolios: https://williamemery.artstation.com/projects/LR51b5), GTPlanet. A follow-up pass with a browser or with video capture should fill the [UNSOURCED] rows: the HUD pixel layout, the event-card layout, Wheelspin timing and sound, and the livery-editor layout.
