# Sunscar Run — Game Design Plan (overnight build, 2026-11-29)

> Design side for builder agents. Architecture and task order live in docs/TECH_PLAN.md; where they
> conflict on *structure*, TECH_PLAN wins; on *numbers, layout, look, feel*, this file wins.
> Floors satisfied: craft-game-floors (art-direction, scene-lighting, camera-rigs, game-feel, vfx,
> game-audio, game-shell, playable-loop, visual-scorecard). Coordinates: metres, +X east, +Z north,
> yaw = atan2(dx, dz) in degrees (90 = heading east).

## 0. Tonight's priority (one Editor, ~7 h)
| P | Feature |
|---|---|
| P0 | Driving tune to §1 spec + test script · Mbare track geometry, walls, surfaces, gates, grid · 5 AI + positions · Circuit Race results · Quick Race menu · 3 cameras · HUD (pos, lap, timer, speed, gear, RPM) · skid marks, smoke, sparks, impact shake · engine/squeal/impact audio · per-track records saved |
| P1 | Mbare props pass (kombis, stalls, flats, jacarandas, ZESA poles, crowd) · nitro · Time Trial + sectors · cash/credits + garage paint · minimap · leaderboard tower · ambience |
| P2 | Ghost · finish slow-mo + orbit cam · speed-line particles · menu mbira loop · flags, billboards · AI mistake variety |

Never leave the game unplayable between tasks (playable-loop build discipline).

---

## 1. Driving feel spec — Porsche 992 GT3 R ("the benchmark car")

Feel statement: **planted, eager, forgiving at the limit**. Arcade grip 85/100. The car rotates on
corner entry under braking, grips on throttle, and drifts only when you ask (handbrake). A wall hit
costs time, never a flip.

### 1.1 Targets
| Metric | Target | Starting values to reach it (CarController / BuildCar) |
|---|---|---|
| Mass | 1300 kg (driver included) | rb.mass 1300, CoM (0, 0.30, 0.10) local — keep |
| 0–100 km/h | **3.4 ± 0.4 s** | motorTorque ≈ 3800 N·m total, rearBias 0.70, TCS on |
| 0–200 km/h | 11.0 ± 1.5 s | torque falloff `1-(v/vcap)^3` keep |
| Top speed (stock) | **232 ± 4 km/h** (topSpeed = 64.5 m/s) | — |
| Top speed (nitro) | 258 ± 5 km/h (cap ×1.12) | §6.3 |
| Speed at end of Mbare main straight (no nitro) | 205–215 km/h | — |
| 100–0 km/h braking | **30–38 m**, straight (heading drift < 2°) | brakeTorque 3200/wheel + ABS; front 60 % / rear 40 % brake split |
| 200–0 km/h | 115–145 m | — |
| Peak lateral grip (steady) | 1.25–1.40 g at 100 km/h | sideways stiffness 1.3 (keep), downforce 2.0 N/(m/s)² |
| Full-lock turn radius at 15 km/h | 5.0–7.0 m | maxSteerLow 30° (wheelbase ≈ 2.5 m) |
| Full-lock radius held at 60 km/h | **17–26 m**, no spin | steer limit at speed = lerp(30°, 8°, (v/50)^0.8) |
| Reverse max | 30–38 km/h | reverseSpeed 9.5 m/s |
| Engine braking (lift at 150) | ≈ 1.2 m/s² decel | coastBrake 120/wheel keep |

### 1.2 Gearbox and RPM (drives the HUD and audio; physics stays speed-based)
6-speed sequential, **auto by default**, manual on Q/E (gamepad LB/RB). Gear bands (km/h):
1: 0–78 · 2: 78–112 · 3: 112–146 · 4: 146–180 · 5: 180–212 · 6: 212+.
Idle 1200, redline 9000, rev limiter at 9100. RPM = lerp(4200, 9000, fraction within band) for
gears 2–6; gear 1 = lerp(1200, 9000, v/78), with a launch floor of 3800 rpm under throttle below 20 km/h.
Auto: upshift at 8700 rpm, downshift when the band's lower edge minus 6 km/h is crossed.
Shift event: 0.10 s torque cut (multiply drive torque by 0.2), camera pitch kick 0.6°, audio §6.6.

### 1.3 Assists (all on by default; toggles in Settings later)
- **ABS**: per wheel, if `forwardSlip < -0.22` then that wheel's brake torque × 0.35 for this step
  (natural 10–25 Hz pulse). A HUD "ABS" pip flashes amber while active.
- **TCS**: per wheel, if `forwardSlip > 0.25` then drive × 0.40 (the current code uses 0.5 at 0.35;
  tighten it). HUD "TCS" pip.
- **Speed-sensitive steering**: see 1.1. Keyboard: steer toward the input at 4.0/s and return to
  centre at 6.0/s. Gamepad: deadzone 0.12, response `sign(x)*|x|^1.4`, no smoothing.
- **Counter-steer assist** (yaw stabiliser): slip angle β = angle(forward, velocity). When β > 6°, the
  handbrake is not held and speed > 25 km/h, add steer = `clamp(β/30°,0,1) * 0.45` toward the velocity
  direction, plus yaw-damping torque `-ω.y * mass * 0.6`. This keeps lift-off and curb hits from spinning the car.
- **Lean (visual only)**: keep the existing body roll ≤ 2.5° and pitch; add brake dive of
  +1.2° under full brake.

### 1.4 Handbrake drift
- While held (> 30 km/h): rear sideways stiffness × 0.45 (keep), rear brake 5000 (keep), drive torque
  × 0.6. Counter-steer assist runs at 50 %.
- On release: ramp the rear stiffness back to 1.0 over **0.35 s**, not instantly; an instant return
  makes the car snap.
- The intended drift: handbrake at 70–110 km/h with full steer, held 0.4–0.8 s, gives 25–45° slip.
  Feathering the throttle holds the angle and steering out straightens it. Drifting with β > 15°
  above 50 km/h fills nitro (§6.3).

### 1.5 Scripted tests (AgentScripts/DriveTests.cs, run in Play mode via `useExternalInput`)
Run each test on Mbare's main straight (x −300→250, z 0, heading 90°) or on a temporary flat
2 km test pad. Each test logs one PASS/FAIL line with the measured value.
| # | Test | Drive | Pass |
|---|---|---|---|
| T1 | Launch | standstill, throttle 1 | 0–100 in 3.0–3.8 s; 0–200 in 9.5–12.5 s |
| T2 | Top speed | throttle 1 for 30 s on the pad | vmax 228–236 km/h; with nitro held 252–263 |
| T3 | Brake 100 | hold 100 (P-controller), then throttle −1 | stop in 30–38 m; heading Δ < 2°; no wheel slip < −0.5 for > 0.2 s |
| T4 | Brake 200 | same from 200 | 115–145 m |
| T5 | Lock radius | hold 60 km/h, steer 1 for 6 s | fitted circle R 17–26 m; β < 12° throughout |
| T6 | Walk lock | 15 km/h, steer 1 | R 5.0–7.0 m |
| T7 | Step steer | 120 km/h, steer 0→0.5 in 0.1 s | yaw rate settles in < 0.6 s; overshoot < 25 %; β < 10° |
| T8 | Slalom (no flip) | 100 km/h, steer = 0.6·sin(2π·0.8·t) for 8 s | max roll < 7°; `dot(up, worldUp)` > 0.95 every frame; all 4 wheels grounded ≥ 90 % of frames |
| T9 | Handbrake drift | 90 km/h, steer 1 + handbrake 0.7 s, release, throttle 0.6, steer 0 | peak β 25–50°; β < 8° within 2.5 s; total yaw < 150°; speed after ≥ 45 km/h |
| T10 | Lift-off | 150 km/h, steer 0.4, throttle 1→0 | no spin (β < 15°) |
| T11 | Wall hit | 120 km/h into a concrete wall at 25° | no flip; vertical velocity < 2 m/s; exit speed 50–90 km/h; car ends roughly parallel to the wall |
| T12 | Curb hop | cross the curb diagonally at 150 km/h | airborne ≤ 0.1 s; no spin |
| T13 | Creep | stationary 5 s, no input | drift < 0.05 m |
| T14 | Flow lap (after AI exists) | AI brain (Medium, cornering 0.85) drives the player car on Mbare | lap 78–90 s; 0 wall hits > 30 km/h |

---

## 2. Mbare Street Circuit (Harare, Zimbabwe)

**Specs:** 2,182 m (scaled from the GDD's 3.8 km) · 14 corners · flat · counter-clockwise ·
widths 10–14 m. Estimated ideal lap 65–69 s; a good player laps in 80–88 s and Medium AI averages
about 84 s. Signature corner: **Mbare Market Chicane** (T6–T8).

### 2.1 Control points (closed Catmull-Rom loop, the same evaluator as BuildScene.SampleTrack)
Use **200 samples per segment** before resampling to 2 m, and **do not recentre** (the plan's
coordinates are absolute). P0 is arc 0.
```
(-300,0) (0,0) (250,0) (306,4) (330,22) (332,50) (312,66) (276,70) (226,76) (176,94)
(132,136) (118,200) (126,270) (112,330) (84,356) (52,356) (28,378) (-6,390) (-150,400)
(-300,398) (-350,384) (-360,356) (-340,334) (-300,326) (-262,306) (-246,262) (-262,214)
(-292,180) (-282,136) (-320,96) (-380,64) (-388,22) (-352,2)
```
Verified: length 2182 m; bounding box x −391…342, z 0…400; closest gap between non-adjacent parts
of the track 67 m centre to centre (the legs of the Jacaranda Hairpin). Ground plane 1600 × 1600
centred on (−25, 200). Camera far clip 1800.

### 2.2 Corner by corner (arc = metres from P0; R = centreline radius; v = target speed at μ ≈ 1.3)
| T | Name | Dir | Apex arc / position | R (m) | ≈ v (km/h) | Notes |
|---|---|---|---|---|---|---|
| — | **Musika Straight** (main) | — | 2138 → 596 | — | 210 | S/F line at arc 150 (x −150); grid behind it |
| 1 | **Matapi Hairpin** | L | 668 · (331, 52) | 22 | 60 | Heavy braking from 210; 12 m outside run-off + tyre wall; the overtaking spot |
| 2 | Rufaro Kink | R | 824 · (184, 90) | 98 | 125 | Flat with a good exit |
| 3 | Rufaro Sweeper | R | 893 · (132, 135) | 73 | 110 | Lift; dirt verge outside |
| 4 | Stadium Kink | R | 965 · (118, 205) | 97 | 125 | Flat |
| 5 | Stadium Left | L | 1027 · (126, 266) | 91 | 120 | Sets up the chicane |
| 6 | **Market Chicane — Musika Entry** | L | ≈1130 · (110, 330) | 34 | 75 | Road narrows to 10 m; walls 1.2 m off the curb |
| 7 | **Market Chicane — Stall Right** | R | 1163 · (53, 356) | 18 | 55 | Slowest point of the lap |
| 8 | **Market Chicane — Exit** | L | 1211 · (17, 386) | 31 | 72 | Exit speed carries down the Kombi Rank Straight |
| — | **Kombi Rank Straight** | — | 1240 → 1570 | — | 185 | Heading west into the low sun (glare moment) |
| 9 | **Jacaranda Hairpin** | L | 1614 · (−360, 355) | 24 | 63 | ~175°; 10 m outside run-off + tyre wall; purple canopy over the run-off |
| 10 | Flats Carousel | R | 1724–1831 · (−265,309)→(−264,210) | 41–53 | 85 | Long constant right past the Mbare flats |
| 11 | ZESA Left | L | 1873 · (−292, 179) | 18 | 55 | Tight S, part 1 |
| 12 | ZESA Right | R | 1915 · (−281, 139) | 21 | 58 | Tight S, part 2 |
| 13 | Chaminuka Kink | R | 1980 · (−324, 93) | 86 | 115 | Flat |
| 14 | **Kopje Corner** | L | 2043 → 2090 · (−380,64)→(−387,20) | 34 → 22 | 65 | Double-apex left onto the main straight; exit decides the lap |

### 2.3 Width, curbs, run-off and walls (lerp each value over 25 m at sector boundaries)
| Arc range | Sector | Road width | Curb (each side) | Run-off L / R before wall | Wall type |
|---|---|---|---|---|---|
| 2140–560 | Musika Straight | 14 | 1.0 | 3 / 3 asphalt | Concrete jersey 1.0 m + 3 m catch fence; flag-colour blocks |
| 560–760 | Matapi Hairpin | 13 | 1.2 | outside 12 (R side of approach) asphalt; inside 2 | Tyre wall 1.2 m outside; concrete inside |
| 760–1100 | Rufaro / Stadium | 12 | 1.0 | 5 / 5 red-earth verge (dirt Surface) | Concrete 1.0 m, white/red 4 m stripes |
| 1100–1250 | Market Chicane | **10** | 0.8 | 1.2 / 1.2 asphalt | Concrete 1.1 m + chain-link fence 3 m; stalls right behind |
| 1250–1570 | Kombi Rank | 11 | 1.0 | 2 / 2 | Painted mural wall (interior side), concrete (kombi side) |
| 1570–1700 | Jacaranda Hairpin | 12 | 1.2 | outside 10 asphalt; inside 2 | Tyre wall outside, concrete inside |
| 1700–1990 | Flats / ZESA | 11 | 1.0 | 2 / 2 | Concrete 1.0 m, painted adverts |
| 1990–2140 | Kopje Corner | 13 | 1.2 | outside 8; inside 2 | Tyre wall outside |

Wall height 1.0–1.1 m, thickness 0.6 m, barrier physics material as now (friction 0, bounce 0.15).
Tyre walls use the same collider ribbon; the visuals are stacked cylinders (§2.6).

Surfaces (`Surface` component values):
| Surface | grip | topSpeedFactor | extraDrag | kicksDust |
|---|---|---|---|---|
| asphalt | 1.0 | 1.0 | 0 | false |
| curb | 0.92 | 0.97 | 0 | false |
| asphalt run-off | 0.95 | 1.0 | 0 | false |
| red-earth verge | 0.70 | 0.75 | 0.4 | true |

Ground outside the walls is red earth and never driveable.

Road markings (one texture or decal quads):
- Faded dashed centre line, `MbLanePaint` at 50 % alpha, 3 m dash / 6 m gap.
- White edge line 0.2 m wide, 0.3 m inside each curb.
- A zebra crossing at arc 1185.
- Dark manhole discs (r 0.35) every 60–90 m.
- Lighter repair patches (2–4 m squares).

Curbs: 1 m red/white stripes (`MbCurbRed` / `MbLanePaint`).

### 2.4 Gates, grid and sectors
- **Checkpoints (10)** at arc 150 (S/F, index 0), 420, 720, 930, 1100, 1250, 1500, 1680, 1950, 2160.
  Each trigger spans road, curbs and run-off; respawn 4 m past the gate, on the centreline.
- **Time-trial sectors:** S1 = 150→930 · S2 = 930→1680 · S3 = 1680→150.
- **Start/finish** at (−150, 0), heading 90°. The overhead gantry carries 5 start-light pods (§7.6).
- **Grid** (6 cars, 2 columns, 8 m stagger):

  | Slot | Position (x, z) |
  |---|---|
  | P1 | (−160, +3) |
  | P2 | (−168, −3) |
  | P3 | (−176, +3) |
  | P4 | (−184, −3) |
  | P5 | (−192, +3) |
  | P6 | (−200, −3) |

  Grid boxes are painted as white L-marks; slot numbers use TMP world text on the road.
- **Savanna Circuit** gets the same treatment: a 6-slot grid 10 m behind its line (lanes ±3.5 m on
  the 16 m road), and AI on its centreline.

### 2.5 Art bible — Mbare (extends Palette.cs as a nested `Palette.Mbare` class)
**Style:** "Sun-baked low-poly Harare street race: flat-shaded chunky blocks of concrete, tin and
tarp, jacaranda purple and flag colours against warm charcoal asphalt; nothing is gray."
**Mood:** October jacaranda season, about 16:45. The sun is low in the west-southwest, warm and
amber, throwing long building shadows across the road. Shadows bounce violet, and a dusty orange
city haze softens the CBD skyline.

| Name | Hex | Role |
|---|---|---|
| MbAsphalt | `#4A4344` | road base (warm charcoal) |
| MbAsphaltPatch | `#6A5E58` | repair patches, worn racing line (lighter) |
| MbLanePaint | `#F4EFE6` | lines, curb white, kombi white |
| MbCurbRed | `#D43A2F` | curb red, tyre-wall tops |
| MbEarth | `#A8553A` | red-earth verge and ground (Harare soil) |
| MbConcrete | `#D8C7A8` | jersey walls, kerbs, plinths |
| MbPlasterOchre | `#E3B98A` | flats walls A |
| MbPlasterTerracotta | `#C9826B` | flats walls B |
| MbPlasterMint | `#B7C4B0` | flats walls C (Mbare pastel) |
| MbBalcony | `#8C5A3C` | balcony slabs, doors, crates |
| MbTinRust | `#A65E3A` | rusted corrugated roofs |
| MbTinGalv | `#B9B2A6` | galvanised roofs, rank shelters (warm silver) |
| MbTarpBlue | `#2E86AB` | market tarps, signage |
| MbTarpRed | `#E94F37` | tarps, tomatoes |
| MbTarpGreen | `#3BA55C` | tarps, produce |
| MbJacaranda | `#8E6CC7` | canopy base |
| MbJacarandaLight | `#B497E0` | canopy highlight, blossom carpet |
| MbKombiBlue | `#2B5FA8` | kombi stripe |
| MbGlass | `#33404D` | window bands, windscreens |
| MbTyre | `#1F1B1C` | tyres, power lines (warm black) |
| ZimGreen | `#319B42` | flag, RPM bar low band |
| ZimYellow | `#FFD200` | flag, RPM mid band |
| ZimRed | `#D40000` | flag, RPM high band, wrong-way |
| ZimBlack | `#1C1A1A` | flag, flag-stripe UI motif |
| MbSunLight | `#FFC98F` | key light (warmer than SunLight) |
| MbSkyTop | `#7F9CC9` | ambient sky |
| MbHaze | `#E9B98C` | fog, horizon, skyline tint |
| MbSkyline | `#9C7E8E` | distant CBD towers (violet haze) |
| MbSmoke | `#EADFD3` | tyre smoke on asphalt |
| MbSkin1 / 2 / 3 | `#5A3825` / `#7B4A2E` / `#3E2618` | spectator heads |

Kept from the existing palette: Shadow `#4A3B5C`, Accent `#F2C14E`, CarSecondary `#F4E3C1`, Bark `#6B4A32`, Rock `#A0705A`.

### 2.6 Lighting and post (Mbare)
- **Sun:** directional, colour MbSunLight, intensity 1.25, soft shadows, strength 0.85,
  rotation **Euler(35, 70, 0)** (light comes from the west-southwest; 35° is the floor minimum).
  You drive into the sun on the Kombi Rank Straight and have it behind you on the main straight.
  Shadow distance 220.
- **Ambient (Trilight):** sky MbSkyTop · equator MbPlasterOchre × 0.55 · ground Shadow.
- **Fog:** ExponentialSquared, colour MbHaze, density **0.0022** (city haze, heavier than the savanna's).
- **Skybox:** Procedural; tint lerp(MbSkyTop, MbHaze, 0.4), ground MbEarth, atmosphere thickness 1.5,
  exposure 1.1, sun size 0.06.
- **Volume:** ACES · Bloom 0.4 at threshold 1.1 · Vignette 0.24 tinted Shadow ·
  Color Adjustments saturation +12, contrast +10, post-exposure 0.05 · White Balance temperature +15, tint +4.
- **Light-story elements:** emissive start lights; emissive shop signs at the market (intensity
  1.5, above the bloom threshold). Keep it to one glowing thing per frame.

### 2.7 Primitive recipes (exaggerate the silhouettes ~30 %)
- **Kombi** (Toyota HiAce read):
  - Body box 4.7 × 1.95 × 2.0 (L × H × W), MbLanePaint.
  - Blue band 4.72 × 0.35 × 2.02 at y 1.0.
  - Window band (MbGlass) 4.0 × 0.5 at y 1.45.
  - Sloped nose: box pitched −25° at the front.
  - 4 wheels: cylinders r 0.33 in MbTyre.
  - **Roof rack:** 4 rails + 3 crossbars at y 2.05, height raised 30 % for silhouette.
  - 50 % of kombis carry luggage: 2–4 boxes or tarp bundles in tarp colours.
  - About 12 primitives; combine meshes per parked group.
- **Market stall:**
  - 4 posts (cylinder r 0.06, 2.4 m) in Bark.
  - Corrugated roof 3.0 × 0.05 × 2.5, pitched 8°, using a 16 × 2 stripe texture (MbTinGalv / MbTinRust).
  - Back and side tarps in a random tarp colour.
  - Table 2.6 × 0.8 × 1.0 (top at 0.85 m).
  - Produce: 6–10 spheres (0.2 m) in tomato red, orange, green and yellow.
  - Crates in MbBalcony.
- **Mbare flats** (4 storeys):
  - Box 36 × 13 × 10 m, pastel plaster.
  - Procedural facade texture: a window grid of 3.2 m floors, MbGlass windows, MbBalcony doors.
  - A balcony slab on each floor along the road face: 0.15 thick, 1.3 deep, with a rail.
  - Laundry: coloured 0.6 m quads on the rails.
  - A stair tower box at one end.
  - 2–3 rooftop water tanks (cylinders, MbTinGalv), very Harare.
- **Jacaranda:**
  - Trunk: cylinder in Bark leaning 6°, plus 2 branch cylinders at ±35°.
  - Canopy: 5 flattened spheres (spread 9 m, canopy thickness 2.5 m, top at 8 m), 3 in MbJacaranda and 2 in MbJacarandaLight.
  - A blossom carpet on the ground: cylinder r 5, height 0.01, MbJacarandaLight at 0.8 alpha.
- **ZESA pole:**
  - Wood cylinder (Bark) 9 m tall.
  - Crossarm box 1.8 m wide.
  - 3 insulators (MbLanePaint).
  - Lines: LineRenderer between poles, 8-point catenary with 0.6 m sag, width 0.05, MbTyre.
  - Every 4th pole carries a transformer drum (cylinder, MbTinGalv).
- **Tyre wall:**
  - Stacks of 3 cylinders (r 0.32, h 0.25) every 0.65 m in MbTyre.
  - Top tyre alternates MbLanePaint / MbCurbRed.
  - Collider: the wall ribbon, not the tyres.
- **Spectator:**
  - Body capsule 0.5 × 1.7 in a shirt colour (flag or tarp colours).
  - Head sphere 0.28 in a skin tone.
  - Built in 20-person blocks with merged meshes.
  - A Crowd component bobs each block (sine, 0.6–1.4 Hz, ±0.05 m), and blocks bob ×3 for 1.5 s when a car passes within 40 m.
- **Zimbabwe flag:**
  - A 3 × 1.5 box on a 6 m pole.
  - 64 × 32 texture: 7 horizontal stripes (green, yellow, red, black, red, yellow, green) plus a white hoist triangle with a red star dot.
- **Billboards** (fictional brands, TMP world text on a MbConcrete board with an accent border):
  "ZUVA COLA", "MUSIKA FRESH", "KOMBI KING TYRES", "MBARE MOTORS", "SUNSCAR RUN".

### 2.8 Prop placement by sector (what lines which stretch)
| Sector / area | Left side (driver's left) | Right side | Beyond |
|---|---|---|---|
| Musika Straight (z ≈ 0, heading east) | z +12…+32: 24 market stalls in 2 rows (Mbare Musika), 6 jacarandas every 25 m, catch fence, 4 billboards | z −12…−36: **grandstand** x −200…−100 (3 stepped tiers, tin roof, 120 spectators); 8 parked kombis in two rows behind; S/F gantry at x −150; 3 Zim flags on poles | South, z −600…−900: Harare CBD skyline of 14 blocky towers (40–120 m, MbSkyline, no shadows) |
| Matapi Hairpin (x ≈ 330) | inside: 2 flats blocks (ochre, mint) at (280, 30) and (270, −40) | outside: tyre wall, 40 spectators on a bank, "KOMBI KING" billboard | — |
| Rufaro / Stadium (x ≈ 120–180) | inside: netball court (flat MbTarpBlue + white lines) at (40, 200); 3 jacarandas | outside: **Rufaro Stadium** bowl centred (250, 260), r 55 m (ring of 3 stepped boxes, 14 m tall, MbConcrete) with 4 floodlight towers | — |
| Market Chicane | both sides: stalls hard up against the fence (10 per side); produce piles; market hall shed (60 × 30 m, rust tin) inside at (40, 300); overhead "MBARE MUSIKA" banner gantry at arc 1150; 60 spectators; zebra crossing | | |
| Kombi Rank Straight (z ≈ 395, heading west) | inside (south): painted mural wall (6 m flag-stripe blocks), ZESA poles every 30 m with lines | outside (north) z 410–470: **kombi rank**, 14 kombis parked at 30°, 3 rank shelters (galvanised roof on posts), 20 touts and passengers | North: a second row of flats as a skyline |
| Jacaranda Hairpin | inside: an avenue of 8 jacarandas between the hairpin legs (47 m gap); blossom carpets | outside: tyre wall, 30 spectators, flag | — |
| Flats Carousel / ZESA bends | inside: 3 Matapi-style flats (terracotta, ochre, mint) along x −200…−150 | outside: single-storey houses (6 × 4 × 3 m boxes, rust tin roofs) with painted boundary walls; ZESA transformer pole at (−300, 160) | — |
| Kopje Corner | inside: billboard "SUNSCAR RUN" + giant flag | outside: tyre wall, 30 spectators; **balancing rocks** (3 stacked squashed spheres, Rock) at (−440, 30) | West: Harare **Kopje** granite dome, scaled sphere 240 × 70 × 170 at (−600, 160) |

Budgets: < 2,500 renderers in total. Merge the crowd, stalls and kombis per sector group, and enable
GPU instancing on shared materials. Static flags on all props.

---

## 3. AI opponents

All six cars share the same physics and the same CarController numbers. **Difficulty changes skill,
never engine power** (GDD §10). AI cars reuse the Porsche: clone `EXT_Carpaint_Inst` once per paint
colour. For performance, strip interior renderers on AI cars (node names starting `INT_`, `SEAT`,
`BELT`, `SPARCO`, `STEER`, `DISPLAY`, `PHISICS_DASH`, `LED_`) and keep the `RIM_BLUR_` nodes hidden.

### 3.1 Paint override (all cars, the player included)
The glb's `EXT_Carpaint_Inst` is a near-matte light grey (base colour 0.8, roughness 0.96), so every
car needs this override. Find the renderers whose `sharedMaterials` names start with
`EXT_Carpaint_Inst`, create one `new Material(src)` per colour, then:
- If `HasProperty("baseColorFactor")` (glTFast shader), set it; if `HasProperty("_BaseColor")`, set that as well.
- Set roughness to about 0.35: `roughnessFactor` 0.35, or `_Smoothness` 0.65.

### 3.2 Roster
| # | Driver | Code | Team (home) | Paint | Cornering | Braking | Aggression | Reaction (s) | Mistake / corner | Personality |
|---|---|---|---|---|---|---|---|---|---|---|
| 7 | Tendai "Tidza" Moyo | MOY | Musika Motorsport (Harare) | ZimYellow `#FFD200` | 0.94 | 0.90 | 0.60 | 0.18 | 0.015 | Local hero; quick everywhere, defends the Market Chicane |
| 22 | Chipo Ndlovu | NDL | Kopje Racing (Bulawayo) | Jacaranda `#7E57C2` | 0.90 | 0.96 | 0.30 | 0.20 | 0.010 | Metronome; brakes perfectly, rarely attacks |
| 11 | Farai Mutasa | MUT | Zambezi Speed (Victoria Falls) | Falls Blue `#1E6FD9` | 0.86 | 0.78 | 0.85 | 0.22 | 0.050 | Late braker; dives at T1 and T9, sometimes runs wide |
| 33 | Kwame Asante | ASA | Gold Coast GT (Accra) | Kente Orange `#E8772E` | 0.88 | 0.86 | 0.50 | 0.25 | 0.025 | Smooth; strong in the fast Rufaro sweepers |
| 5 | Amara Okafor | OKA | Lagos Lightning (Lagos) | Flame Red `#D43A2F` | 0.82 | 0.84 | 0.70 | 0.30 | 0.060 | Hot-headed; great starts (reaction × 0.6 at launch), error-prone |
| 1 | **You** | YOU | Sunscar Independent | Kente Teal `#2A9D8F` (default) | — | — | — | — | — | — |

If the player picks an AI's colour in the Garage, that AI takes the player's previous colour.

### 3.3 Parameter meaning (AIDriver)
- **Racing line.** Start from the centreline, offset laterally by
  `-sign(κ) · clamp(|κ|·400, 0, 1) · (halfWidth − 1.8 m)`, smoothed with a ±40 m moving average.
  This gives outside–inside–outside. Lateral noise σ = (1 − cornering) × 1.0 m, re-rolled every 150 m.
- **Target speed profile.** Precompute per 2 m sample `v = sqrt(μ_ai · g · R_line)`, where
  `μ_ai = μ_measured × (0.84 + 0.16·cornering) × paceScale`. μ_measured is the steady lateral g from
  test T5 divided by g. Then cap with a backward pass using braking decel
  `a_b = lerp(6.5, 10.5, braking) × brakeScale` and a forward pass using a = 5 m/s². Cap at topSpeed.
- **Steering.** Pure pursuit on the line with look-ahead `8 + 0.55·v` m. Steering output is
  low-passed with time constant = reaction × 0.5.
- **Throttle and brake.** PI on speed error (kp 0.25 per m/s); brake when the error is below −1.5 m/s.
- **Aggression** controls:
  - Overtake attempts: when the car ahead is < 15 m away and our profile speed is > 1.5 m/s faster, pick
    the side with more room and offset ±3.5 m. Attempt probability per second = aggression.
  - Late-braking bonus: a_b × (1 + 0.08·aggression) for the corner after an overtake attempt.
  - Contact tolerance: low aggression lifts when a car alongside overlaps > 50 %.
- **Reaction.** Launch delay after GO is `reaction ± 0.05` s. It also sets the steering filter.
- **Mistakes.** On each corner (the apex list in §2.2), roll the mistake chance (× difficulty
  multiplier) and apply one of three:
  - (a) **outbrake** (50 %): target speed × 1.10 for that corner, so the car runs wide or brushes the wall.
  - (b) **lift** (30 %): × 0.85.
  - (c) **wobble** (20 %): steer noise ±0.15 for 1.2 s.
  No mistakes on lap 1 before T1 (this prevents pile-ups).
- **Avoidance.** 3 forward sphere-casts (centre, ±1.6 m) of 20 m. If blocked, offset toward the free
  side; if all three are blocked, brake to the blocker's speed − 1 m/s.
- **Recovery.**
  - Speed < 3 m/s for 2.5 s: reverse 1.2 s with opposite steer.
  - Still stuck at 6 s, or flipped for 2 s: teleport to the last checkpoint respawn, but only if the
    player's camera is > 40 m away.
  - Off the line by more than halfWidth + 2 m: steer back with doubled look-ahead.
- **Progress and positions.** Each car tracks its nearest centreline sample with a windowed search
  (±30 samples). `progress = lapsCompleted × L + arc`. Rank every 0.1 s. Wrong-way: heading
  · tangent < −0.3 for 1.0 s.

### 3.4 Difficulty presets
| | Easy | Medium | Hard |
|---|---|---|---|
| paceScale (target corner speed) | 0.90 | 0.96 | 1.00 |
| brakeScale | 0.85 | 0.95 | 1.00 |
| Mistake multiplier | × 2.0 | × 1.0 | × 0.5 |
| Reaction added | +0.25 s | +0.10 s | 0 |
| Aggression multiplier | × 0.5 | × 0.85 | × 1.0 |
| Catch-up band (cornering only; when > 6 s from the player; off on the final half lap) | ±4 % | ±2.5 % | ±1 % |
| Player grid slot (base) | P3 | P4 | P5 |
| Calibration target, Mbare median AI lap | 90 ± 2 s | 84 ± 2 s | 80 ± 1.5 s (Tendai ≈ 79) |
| Calibration target, Savanna median AI lap | measure; set so a Medium AI lap ≈ 1.07 × the T14-style flow lap | | |

**Grid promotion** (a replay hook): next race's player slot = base + 1 after a win, −1 after
finishing P5–P6, clamped to P2–P6. AI grid order is by descending cornering, shuffled ±1.

---

## 4. Race formats

### 4.1 Circuit Race (P0)
- 6 cars, 3 laps (Quick Race lets you choose 1 / 3 / 5), standing start from the grid with lights.
- No par clock. The opponents are the pressure.
- **Win** = finishing P1–P3 (`RaceState.Won`, podium moment). **Lose** = P4–P6 (`Lost`). Both end on
  the results screen.
- Lap 3 start shows the "FINAL LAP" banner and bell. After the player crosses the line:
  - 0.8 s slow-mo (timeScale 0.5) and a switch to the orbit cam.
  - AI keep racing for up to 12 s while the results update live. Cars still running then get a
    projected time `t + remaining_m / avg_speed`, marked `*`.
- The player car is driven by the AI brain after the finish (it keeps rolling instead of stopping dead).
- Results table columns: **POS · # · DRIVER · TEAM · TIME / GAP · BEST LAP · CREDITS**.
  - The player row is filled Accent with Shadow text.
  - The fastest lap of the race is marked with a purple `ZimBlack` star chip.
  - Rows slide in one by one, 60 ms apart, using OutCubic.

### 4.2 Time Trial (P0 without ghost, P1 with ghost)
- Solo, no AI. Standing start from P1 slot, then **unlimited laps** until Esc → "END SESSION".
- 3 sectors (§2.4) with a split popup: green "−0.31" if faster than your personal best, red "+0.42" if
  slower, purple for a best-ever sector.
- Live delta to the best lap, updated per 2 m sample.
- **Medals (Mbare):** Gold 80.0 s · Silver 84.0 · Bronze 90.0. Savanna: Gold = 0.97 × Medium AI
  median lap, Silver 1.02 ×, Bronze 1.10 × (computed once and written as constants).
- **Ghost (P1):**
  - Record position and rotation at 20 Hz for the best lap and save it as JSON in
    `Application.persistentDataPath/ghost_{track}.json` (about 50 KB).
  - Replay on a stripped Porsche clone with a transparent teal material, alpha 0.35, no colliders.
  - Toggle with G.

### 4.3 Records (saved per track)
Keys:
- `sunscar.{track}.ttBestLap`
- `sunscar.{track}.raceBestLap`
- `sunscar.{track}.bestRace.{easy|medium|hard}`
- `sunscar.{track}.medal`

Keep the existing cloud-save path; extend its payload to the same per-track fields. A new record
fires the "NEW RECORD" moment (§6.5).

### 4.4 Credits stub (economy later)
| Position | 1st | 2nd | 3rd | 4th | 5th | 6th |
|---|---|---|---|---|---|---|
| Credits (CR) | 5,000 | 3,500 | 2,500 | 1,500 | 1,000 | 500 |

- Bonuses: fastest lap +500 · clean race (no wall hit > 30 km/h) +750 · new lap record +1,000.
- Difficulty multiplier: Easy × 0.75 · Medium × 1.0 · Hard × 1.5.
- Time Trial: +250 per personal-best lap; medals pay once (Bronze 500 / Silver 1,000 / Gold 2,000).
- Spend (Garage stub): 4 free paints plus 4 premium paints at 5,000 / 8,000 / 12,000 / 15,000 CR, so a
  new paint is reachable within 2–3 races.
- Save `credits` and `ownedPaints` with the records.

---

## 5. Cameras (Cinemachine 3.1.8; the car is 4.62 m long and ~1.28 m tall)
Each camera is a `CinemachineCamera`. Switch with **C** / gamepad **View/Select**, using priorities
20 (active) and 0 (others) and the Brain default blend **Cut**. Blend Title Orbit → Chase over
1.0 s EaseInOut, and Race → Finish Orbit over 0.8 s EaseInOut.

| Camera | Body | Aim | Values | FOV |
|---|---|---|---|---|
| **Chase** (default) | CinemachineFollow, LockToTargetWithWorldUp, offset **(0, 2.05, −6.2)**, position damping (0.30, 0.25, 0.15), yaw damping 0.55 | RotationComposer on a look target at local (0, 1.0, 3.2), damping (0.15, 0.15) | car's centre sits on the lower third | 60 base, + 12·speed01², + 7 nitro, + kick (existing ChaseCamFX) |
| **Hood** | CinemachineHardLockToTarget on child `HoodCamTarget` at local **(0, 1.04, 0.70)** | CinemachineRotateWithFollowTarget, damping 0.05; pitch −2° | near clip 0.1 | 68 base, + 8·speed01² |
| **Cockpit** | HardLockToTarget on `CockpitCamTarget`: eye = `STEER_HR` world position + carUp × 0.20 − carFwd × 0.50 (fallback local (−0.36, 1.02, −0.15); the GT3 R is left-hand drive) | RotateWithFollowTarget, damping 0.08 | near clip **0.05**; head roll = −lateral g × 1.5° (max 3°); look-into-turn yaw = steer × 6°; rotate the `STEER_HR` visual ±90° with steer | 72 |
| **Title orbit** | CinemachineOrbitalFollow radius 9, height 1.6, auto-rotate 5°/s around the grid car | look target local (0, 0.8, 0) | rule of thirds: car left of centre | 50 |
| **Finish orbit** | OrbitalFollow radius 7, height 2.0, 12°/s | car | — | 55 |

Noise and impulse:
- **Speed noise** (chase and hood): BasicMultiChannelPerlin with
  `Packages/com.unity.cinemachine/Presets/Noise/Handheld_normal_mild.asset`, amplitude
  0.02 + 0.30·speed01², frequency 1.2. Cockpit uses amplitude × 0.5.
- Put a CinemachineImpulseListener on all race cameras. The shake source is §6.2.
- Verify per the camera-rigs floor: the measured camera distance must be ≥ 80 % of the configured
  distance at 200 km/h. No deoccluder (open street, walls ≤ 1.1 m).

---

## 6. Feedback and juice (every state change answered within 100 ms)

### 6.1 Tyres
- **Smoke** (per wheel, pooled, one ParticleSystem per wheel):
  - Emit when grounded on asphalt and (|sidewaysSlip| > 0.25 or |forwardSlip| > 0.45).
  - Rate 0–60/s by slip.
  - Lifetime 1.2–2.0 s; size 1.0 → 3.5; start colour MbSmoke, alpha 0.4 fading to 0.
  - Rises at gravity −0.03; world simulation space.
  - On dirt, use the existing dust instead.
- **Skid marks:**
  - One dynamic mesh ring buffer of 1,500 quads shared by all cars.
  - Same trigger as smoke. Add a 0.28 m-wide quad every 0.25 m at the contact point + 0.02 up.
  - Colour `#231E1F` alpha 0.55 (URP Unlit transparent); the oldest quads are overwritten.

### 6.2 Impacts
- **Sparks:**
  - On OnCollisionEnter with a barrier or car where relativeVelocity > 6 m/s: `Emit(20–40)` at the
    contact point, plus 80/s while scraping (OnCollisionStay, > 8 m/s).
  - Stretched billboards, lifetime 0.35 s, speed 6–12, gravity 1.
  - Colour `#FFD36B` → `#FF7A2B`, HDR × 3 (above the bloom threshold), additive.
- **Shake:** impulse amplitude = `clamp01((v_n − 3)/25) × 0.7`, duration 0.25 s, where v_n is the
  normal impact speed. Curbs add a 0.05 noise bump while on a curb.
- **Hit-stop:** none (racing). Instead, a 0.15 s HUD speed-text shake on a big hit (v_n > 15).
- Car-to-car contact > 4 m/s: sparks × 0.5, thud, shake × 0.5.

### 6.3 Nitro — "SUNSCAR BOOST" (P1)
- **Controls:** hold Left Shift / gamepad West (X). Minimum activation 10 %.
- **Bar:** 0–100 %. Start each race at 35 %.
- **Drain:** 25 %/s, so a full bar lasts 4 s.
- **Refill:**
  - Drifting (β > 15° above 50 km/h): 8 %/s.
  - Drafting (within 12 m behind a car, inside a 10° cone): 6 %/s.
  - Overtake: +10 %.
  - Clean sector (no wall hit): +15 %.
  - Passive: 0 (it must be earned).
- **Effect:**
  - Drive torque × 1.4, speed cap × 1.12.
  - FOV +7.
  - Exhaust flames: 2 cone particle emitters at the tailpipes, ZimYellow core → MbCurbRed, lifetime 0.12 s.
  - Speed lines (§6.4) at full rate.
  - Chromatic Aberration 0 → 0.25 (Volume weight tween over 0.2 s).
  - Audio: whoosh + hiss loop, engine + 2 semitones.
- **HUD:** bar 300 × 18 px under the RPM bar, filled MbTarpBlue → Accent when ≥ 90 %. Pulses at
  0.5 Hz when full. Flashes red on a "not enough boost" attempt.

### 6.4 Speed
- FOV as in §5.
- **Speed lines:**
  - A camera-child ParticleSystem with a box emitter 12 × 7 × 1 at z +14.
  - Particle velocity −40 m/s toward the lens, stretched billboards with length scale 8.
  - Colour MbSunLight, alpha 0.18.
  - Rate 0 below speed01 0.75, up to 60/s at top speed, 150/s with nitro.
- Wind audio follows speed01².

### 6.5 Moments (milestone template: flash, sting, banner, payoff, hold)
- **Countdown / start lights:** see §7.6.
- **Position gained:** big "P3" punch (scale 1.35 → 1, 0.25 s OutBack), Accent flash on the
  position plate, and the up sting. Lost: plate flashes ZimRed and the down tone plays.
- **Final lap:** banner "FINAL LAP" plus a bell.
- **Fastest lap:** purple chip "FASTEST LAP 1:22.84".
- **Finish:** flash, then the finish sting and slow-mo. The banner reads:
  - P1: "MAKOROKOTO!" with the subtitle "VICTORY IN MBARE" (Shona for "congratulations"; owner to confirm).
  - P2–P3: "PODIUM".
  - P4–P6: "FINISHED P5".
  Then confetti in the 4 flag colours (40 particles, 1.2 s), and the results table slides in with a
  credits count-up ticker.
- **New record:** gold flash, "NEW RECORD" banner, record time counting up.

### 6.6 HUD (uGUI + TMP, built at runtime like RaceHUD; 1920 × 1080 reference; plates use Shadow at 72 %)
| Anchor | Element | Size and style |
|---|---|---|
| Top-left (40, −40) | **Position** "3/6" (the "3" at 110 px bold Accent, "/6" at 48 px CarSecondary) | plate 300 × 140 |
| Below it | **Leaderboard tower**: 6 rows of 300 × 34 (team-colour chip, code, gap to leader "+1.4"); player row Accent; rows reorder with a 0.25 s tween | P1 |
| Top-centre (0, −40) | **LAP 2/3** (54 px) · race time (64 px) · last / best lap (26 px) · live delta ±0.00 (green/red) | plate 480 × 150 |
| Top-right (−40, −40) | **Minimap** 260 × 260 (P1): RawImage of the centreline polyline drawn once into a texture (6 px CarSecondary, S/F tick Accent), car dots 12 px in team colours, player 18 px with an outline, north-up | |
| Bottom-right (−40, 40) | **Speed** 96 px + "km/h" · **Gear** in a 72 px circle (N/R/1–6) · **RPM bar**: 20 segments, 0–60 % ZimGreen, 60–85 % ZimYellow, 85–100 % ZimRed, flashing at > 95 % · **Boost bar** · ABS/TCS pips (amber, 0.15 s flash) | plate 420 × 220 |
| Bottom-centre (0, 160) | Messages: "WRONG WAY" (ZimRed, flashing 3 Hz), the stuck hint (existing), "BOOST READY" | |
| Centre | Countdown and call-outs (existing bigText) | |

Every number animates: position punches, gaps tween over 0.2 s, credits count up.

### 6.7 Sound (all synthesized; static gain layer Master / Music / SFX / Ambient, since mixer authoring is editor-UI work)
Mix: Master 1.0 · SFX 0.8 (engine 0.55 of that) · Ambient 0.35 · Music 0.5 (menus and results only).
Every clip gets a 5 ms fade at each end.

**Engine (rework EngineSynth to be RPM-driven):**
- Fundamental f0 = rpm / 20 (flat-six firing rate): 60 Hz at idle, 450 Hz at redline.
- 3 layers with equal-power crossfade:
  - LOW (< 4500 rpm): square at f0/2 + saw at f0, one-pole LP at 500 Hz.
  - MID (3000–7500): saw at f0 + sine at 2f0, LP cutoff 600 + 3500·throttle.
  - HIGH (> 6000): 2f0 and 3f0 detuned +4 cents, plus band-passed intake noise at 2.5 kHz scaled by throttle·rpm.
- Flat-six burble: amplitude modulation at f0/3, depth 0.25.
- Load: on throttle +4 dB and brighter; off throttle −6 dB.
- Overrun crackle: after lifting from > 6000 rpm, 10 ms noise pops at 3–8/s for 0.8 s.
- Rev limiter: 18 Hz gain chop at 9100 rpm.
- **Shift:** 90 ms gain duck to 0.25; 15 ms noise "crack" (HP 3 kHz) on upshift; on downshift a
  throttle-blip rpm overshoot of 400 rpm over 80 ms.

**Tyres and contact:**
- **Squeal:** band-passed noise (1.2 kHz, Q 4) + sine 980 Hz with 6 Hz ±30 Hz vibrato. Gain =
  smoothstep(0.25, 0.7, max slip) × speed factor; pitch +10 % at full slip. ABS chirp: the same at
  1.5 kHz, gated at 12 Hz.
- **Impacts** (3 variants pre-baked with AudioClip.Create):
  - Concrete: 50 Hz sine thump (decay 0.25 s) + noise burst (LP 1.2 kHz, 0.12 s) + metallic ring
    (523 / 1187 / 1873 Hz, decay 0.4 s).
  - Tyre wall: thump plus a 120 Hz "boing".
  - Car-to-car: mid thump plus a plastic crack (HP noise, 30 ms).
  - Volume scales with v_n.
- **Scrape loop:** HP noise at 1.5 kHz with random amplitude jitter, gain ∝ tangential speed.
- **Wind:** pink noise, LP cutoff 300 + 15·v Hz, gain ∝ speed01².
- **Curb rumble:** 35 Hz + 70 Hz pulses at a rate of speed / 1.0 m.
- **AI engines:** the same synth at half complexity (LOW + MID), 3D, spatialBlend 1, min 5 m /
  max 120 m, doppler 0.5. That is 5 OnAudioFilterRead sources.

**Ambience (3D emitters):**
- 4 emitters: market (main straight north), chicane, kombi rank, grandstand.
- Market bed: brown noise, LP 800 Hz.
- Chatter: noise through two band-passes (700 / 1200 Hz), bursts of 0.15–0.5 s at about 6 per second.
- Kombi horn: 300 + 375 Hz square dyad, 0.35 s, every 6–15 s at the rank.
- Crowd swell: noise LP 2.5 kHz, 1.5 s attack / 2 s release, when a car passes within 40 m of the
  grandstand and at the finish.

**UI:**
- Hover: 8 ms HP noise tick.
- Confirm: 660 → 990 Hz, 80 ms each. Back: 990 → 660.
- Error: 140 Hz square, 120 ms.
- Credits tick: 1760 Hz, 15 ms, at 20 Hz.
- Position up: 784 → 1047. Position down: 523 → 392.
- Final-lap bell: 3 strikes, inharmonic 1568 / 2350 / 3140 Hz.
- Start-light beeps: 660 Hz per light, 990 Hz at GO (reuse RaceAudio tones).

**Menu music (P2):** an "mbira-inspired" loop.
- Karplus-Strong plucks (decay 0.996), 120 BPM in 12/8.
- Pentatonic notes A3 220, C4 261.6, D4 293.7, E4 329.6, G4 392, A4 440, in an interlocking 2-voice pattern.
- Hosho-style shaker: HP-noise 30 ms bursts on every pulse, accented every third.
- 8-bar loop.

---

## 7. Front-end (uGUI + TMP built at runtime, same Plate/Label builders as RaceHUD)
- **Style:** panels Shadow at 85 % alpha; headers Accent, uppercase, letter spacing 8, bold; body CarSecondary.
- **Selection:** the selected item is filled Accent with Shadow text and scales to 1.06 (0.12 s OutBack).
  Unselected items use CarSecondary text at 80 %.
- **Signature motif:** a 4-stripe flag bar (ZimGreen, ZimYellow, ZimRed, ZimBlack, 6 px each)
  under every screen title.
- **Transitions:** every screen change crosses a 0.3 s Shadow fade on unscaled time.
- **Input:** keyboard arrows/WASD + Enter/Esc; gamepad stick/D-pad + A/B; mouse hover/click.

### 7.1 Title / Main menu (backdrop: live Mbare scene, Title Orbit cam over the grid, HUD hidden)
- "SUNSCAR RUN" at 60 % height, 150 px, Accent with a Shadow drop. Subtitle "STREET RACING ACROSS
  AFRICA" in 30 px CarSecondary at 70 %.
- "PRESS ENTER" at 25 % height, alpha pulsing 0.5 ↔ 1.0 every 1.6 s.
- After Enter, a left column at x 120 holds the menu: **QUICK RACE · TIME TRIAL · GARAGE ·
  SETTINGS · QUIT**.
- Top right shows `CR 12,500`.
- Footer: "Porsche 992 GT3 R model by MattDoesBlender · CC BY-NC-SA 4.0".

### 7.2 Quick Race setup (also opened by Time Trial with mode preset)
Three stacked selector rows, changed with left/right, plus a big START button.
- **TRACK** — cards 520 × 300 with a minimap thumbnail:
  - "MBARE STREET CIRCUIT — Harare, Zimbabwe · 2.18 km · 14 corners · Technical"
  - "SAVANNA CIRCUIT — Open plains · 1.17 km · Flowing"
  - Each card shows "LAP RECORD 1:23.41" or "NO RECORD YET", plus the medal icon.
- **MODE:** CIRCUIT RACE ("6 cars · standing start") / TIME TRIAL ("Just you and the clock").
- **DIFFICULTY:** EASY "Forgiving rivals. Learn the streets." · MEDIUM "Club racers. Earn your
  podium." · HARD "Mbare's best. No gifts." Hidden in Time Trial.
- **LAPS:** 1 / 3 / 5 (Race only).
- **START** → fade → grid. Remember the last choices in PlayerPrefs.

### 7.3 Garage (stub)
- The car sits on a turntable (10°/s) on the grid.
- 8 paint swatches (64 px circles):
  - 4 free: Kente Teal `#2A9D8F`, Sunscar Green `#319B42`, Sand `#F4E3C1`, Laterite `#B5562E`.
  - 4 premium: Midnight `#253057` 5k · Jacaranda Chrome `#B497E0` 8k · Zambezi Mist `#8FD3E8` 12k ·
    Gold Coast `#E8A33D` 15k.
- Locked swatches show a lock and their price. "BUY 8,000 CR" confirms; if you can't afford it, the
  error tone plays and the price shakes.
- Stats bars (static): POWER 565 hp · WEIGHT 1,300 kg · TOP SPEED 232 km/h · GRIP 85.
- "BACK" (Esc).

### 7.4 Pause (Esc / Start; timeScale 0; ambience −6 dB)
Centred 600 × 420 panel: **RESUME · RESTART RACE · SETTINGS · QUIT TO MENU**, with "PAUSED" as the
header. Settings: Master / Music / SFX sliders on the gain layer, camera-shake toggle, assists
toggle, units km/h | mph.

### 7.5 Results
- Header moment (§6.5), then the table (§4.1).
- On the right, a 360 px credits breakdown that counts up: position, then bonuses, then the
  difficulty multiplier, then the total.
- Buttons: **RACE AGAIN** (default focus, Enter, keeps the settings, applies grid promotion) ·
  **CHANGE RACE** (Quick Race setup) · **MAIN MENU**.
- Tip line rotating from:
  - "Brake before the Matapi Hairpin. The wall doesn't."
  - "Drift to fill your boost."
  - "Tendai defends the Market Chicane — pass him on the Kombi Rank Straight."
  - "Exit speed from Kopje Corner is lap time."
- Time Trial results: best lap, medal earned, sector bests, "TRY AGAIN".

### 7.6 Start sequence
1. 5 red light pods on the gantry (emissive MbCurbRed × 3) plus a mirrored 5-dot row on the HUD.
2. One light comes on every 0.6 s, with the 660 Hz beep.
3. All 5 hold for a random 0.3–0.8 s.
4. All go out: "GO!" in ZimGreen and the 990 Hz tone.
5. Input enables on "out". Total time is 3.3–3.8 s, so RACE AGAIN to green takes under 6 s.

---

## 8. The "ten consecutive races" checklist (reviewer agent)
The reviewer drives runs headlessly: Play mode, `script eval`, AI brain on the player car
("autopilot", Medium, cornering 0.85) at `Time.timeScale = 3`. fixedDeltaTime is unchanged, so the
physics is identical.

| # | Quality | Target | How to check |
|---|---|---|---|
| 1 | **Short races** | 3-lap Mbare race 4:00–4:40 | autopilot race time 240–280 s |
| 2 | **Fast restart** | results → green light < 6 s | time from Restart() to State == Running |
| 3 | **Close racing** | Medium autopilot finishes P2–P4 in ≥ 7 of 10 races; leader-to-last gap < 25 s; ≥ 6 position changes per race | run 10 races, log positions |
| 4 | **Feel passes** | all of T1–T14 PASS | DriveTests output |
| 5 | **No stuck states** | 0 cars stuck > 8 s without recovery in 10 races; 0 flips that aren't recovered | per-car StuckSeconds max, flip count |
| 6 | **Fair AI** | AI torque, topSpeed and grip equal the player's; catch-up stays within the preset band | eval: compare CarController fields; log the max catch-up factor used |
| 7 | **AI personality** | Farai makes ≥ 1 visible outbrake per 3 races; Chipo has the lowest lap-time standard deviation; Medium averages 1–4 mistakes per race across the field | mistake log per driver |
| 8 | **Feedback in 100 ms** | overtake → punch + sting; wall hit → sparks + shake + thud; drift → smoke + squeal | eval: force each event and assert particleCount > 0, impulse fired and AudioSource played within 6 frames |
| 9 | **Progress persists** | records and credits survive a scene reload and a play-mode restart; credits added exactly once per race | read PlayerPrefs before and after; finish two races and compare the totals |
| 10 | **Clarity** | position, lap, timer, gap and speed are visible from the first frame of Running; wrong-way shows within 1 s | screen-source capture at 2 s; force a reverse heading and assert the message |
| 11 | **Readable track** | every corner has a visible wall, curb and braking cue (tyre wall or board) | captures at arc 600 (T1 approach), 1150 (chicane), 1590 (Jacaranda), 2030 (Kopje): camera on the centreline 1.2 m up, looking along the tangent |
| 12 | **Look floor** | visual scorecard ≥ 3 on all 6 axes; 0 Default-Material; 0 untinted particles; no `Color.` literals outside Palette | the scorecard eval scans + 3 captures (grid start, chicane, results) |
| 13 | **Never silent** | engine, ambience and tyre sources playing; engine pitch rises monotonically with rpm | eval AudioSource.isPlaying; sample the engine f0 at 3 speeds |
| 14 | **Performance** | ≥ 60 fps average in the Game view with 6 cars on the grid at 1080p | sample Time.smoothDeltaTime over 10 s at the start and in the chicane |
| 15 | **Clean second run** | after RACE AGAIN: lap 1, timers 0, positions reset, no leftover AI state or particles, boost 35 % | eval after restart |
| 16 | **Reason to go again** | results show the PB delta, credits toward the next paint ("3,000 CR to Jacaranda Chrome"), and the next grid slot | capture the results screen and assert the strings |
