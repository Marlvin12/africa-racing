# Sunscar Run: audit campaign tracker (all 131 below-7 items)


> **BATTERY RULE (added 19:20 Nov 29 — Mac unplugged):** before starting any Unity-driving agent run `pmset -g batt`. If on battery and < 25 %, do NOT start new Unity work (let a running agent finish and commit); resume when 'AC Power'/charging. Perf p95 measured on battery is INVALID (macOS throttles) — log it as invalid and re-measure on AC.
Written 2026-11-29 17:20 CST. **Owner order (17:14): "the plan is to fix everything, all 131 of the items, even if it takes 2 days".**
Source of every row: `docs/ASSET_QUALITY_AUDIT.md` (158 inventoried, 147 rated, 131 < 7, 16 ≥ 7). This file is the single
status board for the campaign. It replaces N3, N4, N5, R-N2 and R-N-final in `docs/NIGHT2_BACKLOG.md` (mapping in §5), so
nothing is done twice.

**Naming.** Rows are `A001`…`A131` (tracker IDs). The audit's own upgrade-path IDs (`A1`…`A50` in audit §8.2) are written
as **§8.2-A1** etc. so the two never get confused. "Audit row" is the inventory ID (C2, E10, P39 …). Shot IDs (MB-01, SV-07,
CAR-01 …) are the audit §9 final checklist.

**Status values:** `TODO` · `IN-PROGRESS` (a builder has it) · `DONE` (a reviewer re-rated it ≥ 7 and cited the capture) ·
`BLOCKED` (reason in the Notes log at the bottom; see §6). Only a reviewer sets `DONE`.

**Asset column key.** `Assets:` = already imported under `Assets/SunscarRun/Art/…` (HD sets are in `Art/Textures/<set>`,
HDRIs in `Art/Textures/HDRI`). `N1:` = staged, not imported, in `SketchfabStaging/scenery_v2/prepped/`. `N1b:` = staged,
not imported, in `SketchfabStaging/realism/prepped/` (role table in `AgentScripts/Staging/Realism/RealismAssets.cs`).
`F1`…`F8` = **needs a fetch or offline generation first** (list in §3). `none` = code or material only.

**Effort** S ≤ 1 h, M 1–4 h, L > 4 h. **Impact** 1–5. Values come from audit §8.2 where it has them; rows the audit sent to
§8.1 (covered by SAD/N-steps) carry a tracker estimate.

---

## 0. Summary

| | |
|---|---|
| Items | 131 below 7 (A001–A131) · 16 OK (must not regress, §1.2) · 11 unrated (§1.3) |
| Batches | **18 builder batches** (B01–B18) + **9 reviewer gates** (R1–R9) + 1 morning checkpoint build (CK1) + rework slots (RW1–RW4) + R-FINAL |
| Order | B01 cars + boost FX → B02 track quick fixes (Savanna road, skies, gates, VF gantry + tyre walls) → B03 CT Table Mountain + coast → B04 VF falls + gorge → B05 Mbare + Savanna skylines → B06 CT waterfront landmarks → B07–B10 N4 realistic trees and houses (CT, VF, Mbare, Savanna) → B11–B14 ground and set dressing → B15–B18 cars, FX, garage/UI, final sweep |
| Fetch / prep needs | F1 HDRIs (before B02), F2 water normals (before B03), F3 palm (before B08), F4 Bo-Kaap door/window parts (before B07), F5 FX flipbooks (before B16), F6 Civic replacement (before B15), F7 generated sponsor and poster art (F7a before B02, F7b before B13), F8 generated detail maps (before B01) |
| Estimate | Best case (no rework) all batches + final gate by **Dec 1 ~05:25 CST**. Expected, with ~25 % first-pass fails reworked: **Dec 1 ~12:40 CST**. Hard stop Dec 1 23:59 (≈ 11 h of slack) |

---

## 1. Item table

### 1.1 Below-7 items (131)

Columns: **ID** · **Audit row** · **Item** · **Track/area** · **Score** (audit) · **Evidence capture** (audit) · **Upgrade path** ·
**Assets needed** · **Eff** · **Imp** · **Batch** · **Status** · **New score** · **Proof capture** (planned shot → replaced by
the reviewer's file name when DONE).

| ID | Audit row | Item | Track/area | Score | Evidence capture | Upgrade path | Assets needed | Eff | Imp | Batch | Status | New score | Proof capture |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| A001 | C2 | Player GT3 R rear diffuser (purple) | Car | 3 | `N2_mbare_b`, `N2_savanna_b`, `N2_vicfalls_b`, `N2_capetown_b`, `RF_mbare_grid`, `D7_callout` | §8.2-A1: find the submesh that `CarPaint`/palette tint hits, set carbon black `#1A1A1A` sm 0.4 in the GT3R `CarModelProfile`; check all 8 cars in chase view | none | S | 5 | B01 | DONE | 8 (R1) | `RV_R1_CAR-01_rear_diffuser.png`, `RV_R1_SV-01_chase.png` — diffuser carbon black in close-up and chase, no purple on any track |
| A002 | C12 | Car glass: menu windscreen frosted white | Car / Menu | 4 | `UI_mainmenu` | §8.2-A16: apply the FIXRD glass fix to the menu and garage car copies (`CarGlass.mat`); make sure the garage instance does not keep the old material | none | S | 3 | B01 | DONE | 7 (R1) | `RV_R1_UI-01_mainmenu.png`, `RV_R1_UI-02_garage_paint.png`, `RV_R1_UI-02_garage_carselect.png` — windscreen + side glass dark-clear, cage visible, in menu and garage (fresh Play start and after track loads); the pale quarter window of `CMP_B01_A002_garage.png` did not reproduce in 3 garage captures — B17 re-checks it in the built app |
| A003 | C3 | Player paint flat/chalky in race light | Car | 6 | `HD_car_closeup`, `HD_garage`, `N2_mbare_c` | §8.2-A15: clear-coat look (sm 0.9, 512 px flake detail map, darker base per swatch); optional Complex Lit `_ClearCoat` (HD §5) | F8 (flake map, generated) | S | 3 | B15 | TODO | 6 (R1) | `RV_R1_CAR-01_rear_diffuser.png` (fail), `RV_R1_MB-02_CAR-01_front34.png` (shade side OK) — plan: MB-02, UI-02 |
| A004 | V5 | Nitro flames (two blobs) | Car FX | 3 | `T13_boost` | §8.2-A10: cone mesh + scrolling noise, blue-white core → orange tip, flicker 0.8–1.2 at 30 Hz, additive glow, exhaust-pop light flash | F8 (noise tex, generated) | M | 3 | B16 | TODO | 6 (R1) | `RV_R1_FX-01_nitro_chase.png` (fail) — plan: FX-01 |
| A005 | C13 | Cockpit interior grey/untextured | Car | 4 | `UI_hud_cockpit` | §8.2-A18: carbon interior, tinted dash; keep the cockpit cam out of marketing shots | none | S | 1 | B15 | TODO | 5 (R1) | `RV_R1_A005_cockpit.png` (fail) — plan: cockpit cam |
| A006 | C14 | Ghost car material noisy over the road | Car FX | 6 | `D5_ghost` | (tracker) Fresnel rim + lower base alpha, depth prepass so it does not self-overdraw; keep the green | none | S | 2 | B01 | DONE | 7 (R1) | `RV_R1_A006_ghost.png` — clean translucent green shell with rim light, no self-overdraw noise |
| A007 | T3 | Savanna road flat saturated red | Savanna | 3 | `N2_savanna_b/c`, `D4_blur_200kmh` | §8.2-A2: `Road` tint ≤ 35 % over `asphalt_track`, or laterite gravel-asphalt blend (`laterite_red` detail 0.3); aggregate visible at 10 m, value within ±15 % of Mbare tar | Assets: `asphalt_track`, `laterite_red` | S | 5 | B02 | DONE | 7 (R1) | `RV_R1_SV-01_chase.png`, `RV_R1_SV-06_chase.png` — neutral-warm tar with visible aggregate, no flat red |
| A008 | T18 | Savanna barrier stripes (purple/yellow) + black wall | Savanna | 5 | `N2_savanna_b/c` | §8.2-A9: desaturated yellow/black or red/white sponsor scheme; black wall gets `concrete_precast` + stripe decal | Assets: `concrete_precast` | S | 2 | B11 | TODO | 6 (R1) | `RV_R1_SV-01_chase.png`, `RV_R1_SV-01_barrier_close.png` (fail) — plan: SV-01 |
| A009 | T11 | Kloofendal HDRI: European tree line on the horizon | Savanna (+Mbare) | 6 | `N2_savanna_a`, `N2_mbare_b` | §8.2-A4: Savanna to an open-horizon HDRI (F1) or `plains_sunset`; B05 ridges then hide what is left of the band | Assets: `plains_sunset` (imported, unused); F1 | S | 3 | B02 | DONE | 7 (R1) | `RV_R1_SKY-02_savanna.png`, `RV_R1_SV-07_wide.png`, `RV_R1_SKY-01_mbare.png` — open veld horizon + cirrus, no tree line from race level or the 25 m wide view (pastel domes = B05; from ≥ 60 m the HDRI farmland shows past the terrain edge, B05 ridges must cover it) |
| A010 | T12 | VF misty HDRI flat white-grey | Victoria Falls | 4 | `N2_vicfalls_a/c` | §8.2-A5: warm low sun so the spray is backlit; keep the misty HDRI only if the falls read against it; F1 alternative if not | Assets: `kloofendal_28d_misty`; F1 (optional) | S | 4 | B04a | READY-FOR-REVIEW | 7 (self) | `CMP_B04a_S1.png`, `CMP_B04a_S2.png`, `CMP_B04a_S5.png` (chase), `CMP_B04a_S3.png` — F9 `syferfontein_18d_clear_puresky_2k` (clear deep blue, no near-field trees), exposure 1.0, sun pitch 20 / yaw 180 (dead astern on the Rim Straight, VICFALLS_SPEC §3.8), fog `#B7C7D3` 0.0006. The mirrored lower half is covered: SceneryV2 rim west/north/south, far-bank tree line + faint hills east. Weak: road and tree shade are dark (low sun); the interim spray reads as soft smears in the sky until B04b |
| A011 | T17 | Per-track haze washes VF white | All (VF worst) | 5 | `N2_mbare_a`, `N2_vicfalls_a` | §8.2-A5: VF haze density to ~50 % (0.0012 → ~0.0006); SAD §5.3 greyscale value-band check on all 4 | none | S | 4 | B02 | DONE | 7 (R1) | `RV_R1_VF-08_wide.png`, `RV_R1_VF-01_chase.png`, `RV_R1_MB-11_wide.png` — VF frame no longer washed white, spray column readable; Sv/Mb/CT haze sits with the new horizons |
| A012 | T13 | Cape Town HDRI near-field cliffs/trees at giant scale | Cape Town | 3 | `N2_capetown_b/c` | §8.2-A3: swap to an open-horizon CC0 coastal HDRI; re-solve rotation, sun pitch, exposure in `HDVisuals.Skies` | **F1 (needs fetch)** | S | 4 | B02 | DONE | 7 (R1) | `RV_R1_SKY-04_ct.png`, `RV_R1_CT-01_chase.png` — open Atlantic horizon, no near-field cliffs; sunward half is blown white at exp 1.3 (`RV_R1_CT-05_chase.png`): B03 re-solves exposure with the mountain |
| A013 | P4 | Checkpoint gates: cylinder + plank (all 4 tracks) | All | 3 | `N2_savanna_c`, `N2_vicfalls_a/c`, `HD_vicfalls` | §8.2-A6: hide the visual, keep the trigger (preferred); or thin truss + printed banner. No plank across the road | Assets: `StartGantry` truss parts; F7a banner | S–M | 4 | B02 | DONE | 7 (R1) | `RV_R1_SV-06_chase.png`, `RV_R1_VF-06_chase_a.png`, `RV_R1_CT-05_chase.png`, `RV_R1_MB-04_matapi_chase.png` — no pole/plank gate on any track; S/F truss on all 4 (`RV_R1_SKY-02_savanna.png`, `RV_R1_SKY-04_ct.png`; R1 moved the light pods under the sign) |
| A014 | P38 | VF start gantry: grey boxes + floating TMP | Victoria Falls | 3 | `HD_vicfalls` | §8.2-A7: reuse `race_starting_line` truss with pods (as Mbare), "ZAMBEZI CIRCUIT" printed on the banner texture | Assets: `StartGantry`; F7a banner | S | 3 | B02 | DONE | 7 (R1) | `RV_R1_SKY-03_vf.png` — truss gantry, printed ZAMBEZI CIRCUIT banner + Tsunga/Dustline panels, no floating text |
| A015 | T19 | VF tyre walls: flat tyre print on a wall | Victoria Falls | 3 | `N2_vicfalls_b` | §8.2-A8: `race_tire_stack` model visuals over the collider ribbon (Mbare `Wall Models Tyres` path) | Assets: `TyreStacks` | S | 3 | B11 | TODO | 5 (R1) | `RV_R1_VF-06_chase_a.png`, `RV_R1_VF-06_chase_b.png` (fail) — plan: VF-06 |
| A016 | E10 | Mbare floating blue boulder by the grid | Mbare | 2 | `HD_car_closeup`, `P23_mbare_terminus` | N5: locate it (N2's float check found none > 0.1 m, so it may be a blue tint + no contact shadow + scale); granite material, sink 25 %, dirt skirt, or delete | Assets: `Rocks` | S | 3 | B02 | DONE | 7 (R1) | `RV_R1_MB-04_matapi_chase.png`, `RV_R1_MB-02_CAR-01_front34.png` — behind-wall rocks granite-toned, sunk, shadowed; no blue floating boulder at the grid |
| A017 | E21 | START truss ad panels plain colour | Mbare | 6 | `RF_mbare_grid` | §8.2-A26: fictional Sunscar sponsor panel textures | F7a (generated) | S | 2 | B02 | DONE | 7 (R1) | `RV_R1_MB-01_grid_chase.png`, `RV_R1_SKY-01_mbare.png` — Dustline + Kweza printed panels, START readable (pods now under the sign) |
| A018 | P39 | Table Mountain box with maroon band | Cape Town | 1 | `N2_capetown_a`, `T17_waterfront` | N3 / SAD §5.2, §5.9: N1 glb (non-uniform fit `(f, 0.27, f)`, city face −Z, sink skirt ≥ 0.3 h into haze or behind a foreground ridge) + slope/height rock shader (HD rock set tinted sandstone/grey) + procedural cliff bands on the front face; delete `CtPrism` box | N1: `landmark_table_mountain.glb` | L | 5 | B03 | READY-FOR-REVIEW | 7 (self) | `CMP_B03_A018_wide.png`, `CMP_B03_A018_chase.png` (CT-05, hairpin approach), `CMP_B03_A019_tablecloth.png` (face close-up) — sculpted heightfield mesh (32.5k verts): ragged rim with buttress noses and bays, 3 cliff tiers + 2 ledges, sandstone bedding, maroon Graafwater band, fynbos talus with ravines, end buttresses to the saddle / Kloof Nek, baked sun shadow + AO, scene fog + foot haze. Procedural (SAD §3.4 fallback), the N1 glb was not used (140 m grid, skirt walls). Weak: the talus is one plain apron; bedding is regular up close |
| A019 | P40 | Tablecloth of 39 sphere puffs | Cape Town | 1 | `N2_capetown_a`, `T17_waterfront` | N3 / SAD §3.4: procedural tablecloth card sheet with scrolling noise spilling over the edge; delete the spheres | none (generated cloud tex) | M | 5 | B03 | READY-FOR-REVIEW | 7 (self) | `CMP_B03_A019_tablecloth.png`, `CMP_B03_A018_wide.png`, `CMP_B03_A020_wide.png` — one shader cloud sheet (4 shells, `Sunscar/Tablecloth`): a roll cloud on the rim, tongues pouring 40–340 m down the face, scrolling noise erosion (flows in Play). 0 spheres. Weak: the top outline is a fairly hard edge against the sky from the hairpin; reads best from the waterfront |
| A020 | P41 | Devil's Peak / Lion's Head / Signal Hill pyramids | Cape Town | 2 | `N2_capetown_a`, `T17_waterfront`, `N2_capetown_b` | N3 / SAD §3.4: sculpted noise-profile meshes (Lion's Head dome + ridge, Devil's Peak saw ridge), rock + fynbos slope shader; delete prisms | N1: `rock_desert_cliff6.glb` (cliff accents) | M | 4 | B03 | READY-FOR-REVIEW | 7 (self) | `CMP_B03_A020_wide.png` (Devil's Peak left, Lion's Head + Signal Hill right, as from the waterfront), `CMP_B03_A020_devils.png`, `CMP_B03_A020_lionshead.png`, `CMP_B03_A020_chase.png` (CT-04) — sculpted meshes: Devil's Peak pointed with ridges and two shoulders (moved 350 m north so it is not fogged out), Lion's Head cone + rock crown, Signal Hill whaleback; same rock/fynbos shader. 0 prisms. Weak: Signal Hill is plain (faint contour banding), the N1 `rock_desert_cliff6` accents were not placed |
| A021 | P51 | Chapman's rock face (83 flat slabs) | Cape Town | 2 | `N2_capetown_c` | §8.2-A40: `rock_desert_cliff6` (granite-grey tint) + `rock_cliff_lowpoly` in overlapping strata 20–60 m, fynbos on the ledges | N1: `rock_desert_cliff6.glb`, `rock_cliff_lowpoly.glb` | M | 4 | B03 | READY-FOR-REVIEW | 7 (self) | `CMP_B03_A021_cliff.png` (close), `CMP_B03_A021_chase.png` (CT-06), `CMP_B03_A021_cliff_wide.png` — one sculpted rock strip, 525 m long, up to 33 m: 8 strata (riser + ledge), noise-displaced blocks, flat-shaded, Poly Haven `dark_rock` PBR tinted sandstone, fynbos cap, back slope. 0 slabs. Weak: no fynbos tufts on the ledges, no rockfall half-tunnel; the N1 cliff glbs were not needed |
| A022 | P52 | CT granite boulders (spheres) | Cape Town | 4 | (no capture) | §8.2-A34/A25: `boulder_*` models, granite tint of the HD rock, sink 15–30 %, dirt skirt | Assets: `Rocks`, `basalt_dark_rock` | S | 2 | B03 | READY-FOR-REVIEW | 7 (self) | `CMP_B03_A022_boulders.png`, `CMP_B03_A022_boulders_b.png` — 69 `boulder_*` rock models in clusters of 2–4, granite-tinted copies of the pack material (3 tones), sunk 15–30 %, shadows on. 0 spheres. Weak: stylised facets; no dirt skirt |
| A023 | P53 | Atlantic sea: flat teal plane + quay planks | Cape Town | 3 | `T17_waterfront` | §8.2-A41: URP water material (2 scrolling normals, Fresnel to sky, shore depth tint, foam band at quay and rocks); quay planks → `concrete_precast` | F2 (water normals) or generated fallback | M | 4 | B03 | READY-FOR-REVIEW | 7 (self) | `CMP_B03_A023_sea_shore.png`, `CMP_B03_A023_sea_wide.png`, `CMP_B03_A020_wide.png` (from above), `CMP_B03_A023_chase.png` — `Sunscar/Water` shader: 2 scrolling F2 normals + swell, Fresnel to the sky probe, sun glitter, turquoise-to-deep tint by shore distance, breathing foam band + whitecaps, horizon haze blend. Quay is cast-concrete slabs (no planks); the smeared sea-wall texture is replaced; 386 m of sea wall that stood in open water is cut. Weak: from the chase camera the sea is a thin strip (CT-01); foam is only at the two straight shorelines, not round boats/boulders (opaque shader, no depth read); far water shows fine horizontal aliasing |
| A024 | P29 | Falls curtain: flat white panels with gaps | Victoria Falls | 3 | `T18_falls_after_wide`, `N2_vicfalls_a/c`, `HD_vicfalls` | N3 / SAD §3.3, §5.8: separate cascades between basalt buttresses, curved lip with foam, layered flow cards, plunge hidden in mist; reads as a 108 m drop | N1: `rock_cliff_lowpoly.glb`; generated flow tex | L | 5 | B04a | READY-FOR-REVIEW | 6 (self) | `CMP_B04a_S3.png` (tourist photograph), `CMP_B04a_S1.png`, `CMP_B04a_S2.png`, `CMP_B04a_A026_river_along.png` (along the gorge), `CMP_B04a_S4cam.png` (Devil's Cataract), `CMP_B04a_S8.png` — lip at track level (`VfLipY` −2, was +30); 904 m curtain in real order: Devil's Cataract chute at the hairpin, Cataract Island (trees), Main Falls, Livingstone Island, Horseshoe (U recess), Rainbow Falls, Armchair, Eastern Cataract ribbons; 10 buttresses; new `Sunscar/Falls` shader: F10 body + ropes sheets scrolling with stretch (≈ 5 s lip to mist), green-gold lip roll-over, foam streaks before the lip; streams part round the buttresses at the lip and close lower down; foot fades into the gorge fog (no bottom edge); foam boxes + hoop rainbow deleted. **Spec verdict (would a Zimbabwean recognise it?): S1 layout yes (falls drop below the road, river + palm islands behind, blue sky) but no plume or rainbow yet (B04b); S3 borderline: reads as a very wide plateau-edge fall with the right horizon, still CG-soft and even.** Weak: curtain is uniform white (little rope detail at distance); buttress gaps are narrow vertical wedges; lip gold band is thin; from the chase camera only the top ~20–25 m shows |
| A025 | P30 | Gorge walls: black box slabs | Victoria Falls | 2 | `T16_bridge` | N3 / SAD §5.8: extruded basalt profiles or `rock_cliff_lowpoly` modules (paint `#3E3A36`), green spray-fed rim | N1: `rock_cliff_lowpoly.glb`; Assets: `basalt_dark_rock` | M | 5 | B04a | READY-FOR-REVIEW | 6 (self) | `CMP_B04a_S4cam.png`, `CMP_B04a_A026_river_along.png` (near rim, sunlit), `CMP_B04a_S8.png`, `CMP_B04a_S5cam.png` — the 6 box walls are gone: one mitred rim path (west end wall, ragged north rim 2.5 m behind the barrier with promontories C1/C2 and a gantry plinth, Danger Point, Leg A, Knife-Edge, south rim, east end wall) + the falls wall, 47.8k verts, flat-shaded columns 3–8 m (joints) with 3 near-level benches; First Gorge closed at z +520 / −430; `VfInGorge` is a polygon test (gorge + keep-out assertions pass, cliff edge ≥ 2.7 m beyond the barrier); rim cap falls 1.2 m to the edge; see-through steel rail on a kerb in windows W1–W3 + sweepers (366 m) over the **unchanged** stone-wall collider ribbon; trench-side scatter removed, rim clumps C1/C2 planted. Weak: faces are large and read near-black in shade; no green fringe on the rim (B08); Leg A still ends at the x 380 wall (bend + Leg B = B04b); seep-streak overlay not applied |
| A026 | P31 | Zambezi river: flat teal ribbon | Victoria Falls | 3 | `T16_bridge` | §8.2-A42: B03 water shader with flow direction and a white-water band below the falls | F2 / B03 shader | S | 3 | B04a | READY-FOR-REVIEW | 7 (self) | `CMP_B04a_S3.png`, `CMP_B04a_A026_river_along.png`, `CMP_B04a_S8.png` — `Sunscar/Water` (B03) river at y −1.5 from the lip to x 1700 with diverging banks: olive-green, F2 ripple normals flowing to the lip, foam band at the lip, Cataract + Livingstone Island on the lip, 15 low river islands with primitive palms / waterberry (B08 swaps models), 9 pale lip islets, far-bank tree line + faint hills; the raised East Lip and the 35 m SceneryV2 ridge behind the falls are gone (`rimMul`). Gorge water dark bottle green with whitecaps (Leg A), churn under the mist. Weak: islands are plain green domes; the far tree line is a flat card; no Boiling Pot swirl (B04b) |
| A027 | P34 | Spray column / plunge mist barely visible | Victoria Falls | 4 | `N2_vicfalls_a/c` | N3 / SAD §5.8 + §8.2-A5: tall soft-particle spray column readable from every sector, backlit; plunge mist cards; keep the particle cap | none (generated soft tex) | M | 4 | B04a → B04b | IN-PROGRESS (B04a part READY-FOR-REVIEW) | 5 (self, row as a whole) | `CMP_B04a_S3.png`, `CMP_B04a_A026_river_along.png`, `CMP_B04a_S4cam.png` — B04a part only (spec step a7): gorge fill = 4 stacked F10 fog sheets + a near-opaque floor (top −45 m at Main/Rainbow, −70 m at the ends, thinning into the gap, soft depth fade) + ≤ 120 billows; the foot of the falls is hidden everywhere. Particle cap 1000 → 300. The old column is kept only as a thin interim haze. **Not done (B04b): spray wall, the 400 m plume + cloud cards, rim drift retune** |
| A028 | T10 | `basalt_dark_rock` reads as matte black slab | Victoria Falls | 3 | `T16_bridge` | Comes with A025: the texture on real cliff geometry with proper UVs or triplanar, lifted value | Assets: `basalt_dark_rock` | S | 3 | B04a | READY-FOR-REVIEW | 6 (self) | `CMP_B04a_A026_river_along.png` (sunlit brown), `CMP_B04a_S4cam.png` (wet, shade), `CMP_B04a_S5cam.png` — `basalt_dark_rock` as Base map with metre UVs (9.7 m tile) on the sculpted cliffs: wet `#3A2C24` smoothness 0.4 in the First Gorge, dry `#523D2F` 0.15 in Leg A; sunlit faces read chocolate brown, shade near-black. Weak: the tile pattern shows on big flat faces; shade side is neutral black rather than warm |
| A029 | P32 | Zambezi Bridge flat dark green | Victoria Falls | 6 | `T16_bridge` | §8.2-A31: weathered painted steel (green-grey + rust-streak detail) + a rail pair on the deck | F8 (rust detail, generated) | S | 2 | B04 | TODO | — | plan: VF-02 |
| A030 | P33 | Rainbow too saturated, hard edges | Victoria Falls | 5 | `HD_vicfalls`, `T16_bridge`, `N2_vicfalls_c` | §8.2-A32: half the saturation, radial fade at both ends and the inner edge, only on falls-facing sightlines | none | S | 2 | B04 | TODO | — | plan: VF-03 |
| A031 | P37 | Basalt boulders on the rim (black ellipsoids) | Victoria Falls | 4 | `HD_vicfalls` | §8.2-A34: `boulder_*` models in basalt material, sunk, dirt skirt | Assets: `Rocks` | S | 2 | B04 | TODO | — | plan: VF-02 |
| A032 | P8 | Harare Kopje: sphere hill + egg boulders | Mbare | 2 | `HD_car_closeup`, `N2_mbare_a/b`, `P23_mbare_robots` | N3 / SAD §5.2: noise-displaced dome mesh + `boulder_*` balancing stack (granite, §8.2-A25), trees on the slopes; framed from Kopje Corner | Assets: `Rocks`; N1: `rock_desert_cliff6.glb` (grey tint) | M | 4 | B05 | TODO | — | plan: MB-10, MB-11 |
| A033 | E16 | CBD towers: flat beige boxes in haze | Mbare | 3 | `N2_mbare_a/b`, `SCENERY_mbare_tuckshops`, `T12b_kombirank` | N3 / SAD §3.1, §5.2: 3 depth layers, generated window/facade detail, rooftop kit (tanks, masts), varied heights | Assets: `Skyline` (urban pack); F8 facade tex | M | 4 | B05 | TODO | — | plan: MB-03, MB-11 |
| A034 | P3 | Savanna "mountain" ring of 26 spheres | Savanna | 3 | `N2_savanna_a/b` | N3 / SAD §5.2: hide the spheres; 1–2 ridged escarpment meshes/cards at 1.1–1.3 km fogged 55 %; they also hide the HDRI horizon band (A009) | none (procedural); N1: `rock_desert_cliff6.glb` for near buttes | M | 4 | B05 | TODO | — | plan: SV-06, SV-07 |
| A035 | P2 | Savanna kopjes (sphere colliders, E9 visuals) | Savanna | 4 | `N2_savanna_b` | Keep colliders; visible kopje = sunk boulder clusters + `rock_desert_cliff6` backs + candelabra + grass skirt; one kopje framed at the first braking zone (SAD §5.6) | Assets: `Rocks`; N1: `rock_desert_cliff6.glb` | M | 3 | B05 | TODO | — | plan: SV-02, SV-04 |
| A036 | E9 | Low-poly rocks: flat grey, wrong value | Savanna / Mbare | 4 | `N2_savanna_b`, `P23_savanna_baobab` | §8.2-A25: re-material every `boulder_*` (basalt at VF, granite tint at Sv/Mb), sink 15–30 %, dirt skirt | Assets: `Rocks`, `basalt_dark_rock` | S | 3 | B05 | TODO | — | plan: SV-04 |
| A037 | P45 | Kramat: box + green dome | Cape Town | 3 | `N2_capetown_a` | §8.2-A35: procedural shrine (white `plaster_stucco`, green dome with crescent finial, low wall), distant and respectful (TERRAIN_RESEARCH §3.8); `landmark_minaret_small` only as a distant silhouette | Assets: `plaster_stucco`; N1: `landmark_minaret_small.glb` | S | 1 | B06 | TODO | — | plan: CT-03 |
| A038 | P46 | Clock tower: red box + cone (toy) | Cape Town | 3 | `T17_waterfront` | §8.2-A36: procedural Victorian tower (brick-tinted `concrete_precast`, white bands, 4 generated clock faces, pitched roof + finial; ArtRefs `va_waterfront_clocktower.jpg`) | F8 (clock face, generated) | M | 2 | B06 | TODO | — | plan: CT-01 |
| A039 | P47 | Ferris wheel: flat colours, thick spokes | Cape Town | 5 | `T17_waterfront` | §8.2-A37: thinner spokes, real cabin shapes, 0.3 rpm rotation, white painted steel | none | S | 2 | B06 | TODO | — | plan: CT-01 |
| A040 | P48 | Silo tower: box columns | Cape Town | 3 | `P23_capetown_bokaap` | §8.2-A38: 4×n bank of rounded cylinders + headhouse (Zeitz MOCAA silhouette), `concrete_precast` | Assets: `concrete_precast` | M | 3 | B06 | TODO | — | plan: CT-02 |
| A041 | P49 | Harbour cranes: stick figures | Cape Town | 3 | `P23_capetown_bokaap` | §8.2-A38: procedural STS crane lattice (legs, boom, cabin), orange paint + grime | none | M | 3 | B06 | TODO | — | plan: CT-02 |
| A042 | P50 | Boats: primitive hulls | Cape Town | 4 | (no capture) | §8.2-A39: the yacht model for all 8, varied scale + hull paint, 0.2 Hz bob | Assets: `Waterfront` (`boat_frickies_yacht`) | S | 2 | B06 | TODO | — | plan: CT-02 |
| A043 | E37 | Yacht model | Cape Town | 5 | (no capture) | §8.2-A39: hull grime, mooring lines, bob; capture it | Assets: `Waterfront` | S | 2 | B06 | TODO | — | plan: CT-02 |
| A044 | P42 | Primitive umbrella pines (≈ 250–300 lollipops) | Cape Town | 2 | `N2_capetown_b/c` | N4 / N1b: `cape_pine` role (stone_pine + umbrella_pine LOD1) for **every** pine, groups of 1–3 with a hero, drop the 30-model cap, Sv2Scatter clusters | N1b: `tree_pine_kcisa(+_lod1).glb`, `tree_umbrella_pine_lod1.glb` | M | 5 | B07 | TODO | — | plan: CT-04, CT-08 |
| A045 | E7 | `tree_umbrella_pine` speckled grey-white crowns | Cape Town | 3 | `N2_capetown_b` | N4 / N1b: alpha-clip MASK + padded RGB + mip-preserving coverage (same class as the black grass); new LOD1; also fix the dark spiky Phase-3 tree cards N2 saw at CT | N1b: `tree_umbrella_pine_lod1.glb`; Assets: `TreeUmbrellaPine` | S | 4 | B07 | TODO | — | plan: CT-08 |
| A046 | P43 | Fynbos/protea gumdrops (≈ 1,700) | Cape Town | 3 | `N2_capetown_a/b/c` | N4 / N1b: `cape_fynbos` role (lupine ×2, restio, protea ≤ 1 in 4), 1 per 8–10 m in clusters of 3–5, grass cards between | N1b: `veg_fynbos_lupine(+_lod1)`, `veg_fynbos_rosemary`, `veg_fynbos_bottlebrush(+_lod1)` | M | 4 | B07 | TODO | — | plan: CT-10, CT-06 |
| A047 | P44 | Bo-Kaap terraces: pastel boxes | Cape Town | 2 | `N2_capetown_a`, `P23_capetown_bokaap` | N4 / N1b: `bokaap_terrace` role (plaster_house, 6 BoKaap pastels) in rows up the slope, ≤ 2 storeys. No CC-BY terrace exists: if CT-09 fails, build the hand-made kit (box + parapet + `plaster_stucco` pastel + door/window meshes) | N1b: `bld_favela_house.glb`; **F4** (door/window/parapet parts) | M–L | 5 | B07 | TODO | — | plan: CT-03, CT-09 |
| A048 | E36 | Mediterranean kit blocks (8 saturated 4–6-storey) | Cape Town | 3 | `N2_capetown_a`, `P23_capetown_bokaap` | Replace with the A047 terrace kit at ≤ 2 storeys (SAD §1.4); if kept as distant upper-slope fill, `plaster_stucco` + window detail, desaturated | as A047; Assets: `BoKaap` | S | 4 | B07 | TODO | — | plan: CT-03, CT-07 |
| A049 | P25 | VF broadleaf waterberry/fig/ebony lollipops | Victoria Falls | 2 | `N2_vicfalls_b/c`, `HD_vicfalls` | N4 / N1b: `vf_canopy` (canopy_a/b, broadleaf_a; near band shadows on) + `vf_understorey` 2–3 per tree | N1b: `tree_canopy_a/_b(+_lod1)`, `tree_broadleaf_a(+_lod1)`, `veg_broadleaf_plants`, `veg_fern` | M | 5 | B08 | TODO | — | plan: VF-05 |
| A050 | P26 | VF mopane woodland (745 sphere crowns) | Victoria Falls | 2 | `N2_vicfalls_a` | N4 / N1b: `vf_mopane` (woodland_tree ×2, broadleaf_b, thorn_acacia) in groves of 3–7 with gaps; `vf_mopane_shrub` below 3 m; far band tighter cull/impostors | N1b: `tree_woodland(+_lod1)`, `tree_broadleaf_b(+_lod1)`, `tree_acacia_lexram(+_lod1)`; N1: `tree_acacia_lowpoly`, `tree_acacia_african` | M | 5 | B08 | TODO | — | plan: VF-07, VF-08, VF-09 |
| A051 | P27 | Primitive palms (plank fronds) | Victoria Falls | 3 | `HD_vicfalls`, `T18_falls_after_wide` | N4 / N1b: `vf_palm`, lift the 40-model cap; no primitive palm left | Assets: `TreePalm` (date); F3 | S | 3 | B08 | TODO | — | plan: VF-05 |
| A052 | E5 | Coconut palms (wrong species for the Zambezi) | Victoria Falls | 4 | `HD_vicfalls`, `T18_falls_after_wide` | §8.2-A24: remove coconut palms at VF → date palm + F3 fan palm if found | F3 (optional) | S | 2 | B08 | TODO | — | plan: VF-05 |
| A053 | E6 | `tree_date_palm` mixed with primitives | Victoria Falls | 5 | `HD_vicfalls` | Becomes the main VF palm: scale/tint/lean variety, small groups, understorey at the base | Assets: `TreePalm`; F3 | S | 2 | B08 | TODO | — | plan: VF-05 |
| A054 | P28 | Flame lilies (low primitives) | Victoria Falls | 4 | (no capture) | Keep tiny (N1b says keep): cluster on the rainforest floor, better petal tint; or red-tinted `veg_broadleaf_plants`; capture at 5 m | N1b: `veg_broadleaf_plants` | S | 1 | B08 | TODO | — | plan: VF-05 |
| A055 | P35 | Hotel colonnade (12 columns) | Victoria Falls | 4 | (no capture) | §8.2-A33: `plaster_stucco`, terracotta roof, lawn edge + `vf_lodge` rondavel cluster (4–6) | N1b: `bld_rondavel_hut(+_lod1)`; Assets: `plaster_stucco` | M | 2 | B08 | TODO | — | plan: VF-10 |
| A056 | P36 | Border booths (boxes) | Victoria Falls | 3 | `T18_falls_after_wide` | §8.2-A33: `building_rusty_kiosk` repainted + striped boom gate; `vf_town_shop` trading_store by the post | Assets: `Kiosk`; N1b: `bld_trading_store.glb` | S | 2 | B08 | TODO | — | plan: VF-10 |
| A057 | P6 | Flamboyants: orange mushroom lollipops | Mbare | 2 | `HD_car_closeup`, `N2_mbare_b`, `T13_sparks` | N4 / N1b: `mbare_flamboyant` (flamboyant_a/b, LeafFlamboyant paint), trunk ≥ 5 m from the wall | N1b: `tree_broadleaf_a/_b(+_lod1)` | S | 4 | B09 | TODO | — | plan: MB-05, MB-10 |
| A058 | P7 | Jacaranda blossom-carpet discs (paint spills) | Mbare | 4 | `CARS_pack` | Replace the flat purple discs with soft-edged petal decals / scattered petal cards under each crown | F8 (petal tex, generated) | S | 2 | B09 | TODO | — | plan: MB-08 |
| A059 | E1 | `tree_jacaranda` crowns thin and sparse | Mbare | 6 | `N2_mbare_b`, `SCENERY_mbare_tuckshops`, `D5_ghost` | Denser avenue (overlapping pairs, scale variety, purple-tinted broadleaf filler behind), with A058 carpet, rhythm with gaps | Assets: `TreeJacaranda`; N1b: `tree_broadleaf_a` | S | 3 | B09 | TODO | — | plan: MB-08, MB-12 |
| A060 | P9 | Single-storey houses: coloured blocks | Mbare | 3 | `SCENERY_mbare_tuckshops` | N4 / N1b: `mbare_house` (tin_house ×2, plaster_house), street-facing ±4°, boundary walls, a yard tree per ~6 plots | N1b: `bld_slum_house.glb`, `bld_favela_house.glb` | M | 5 | B09 | TODO | — | plan: MB-09, MB-13 |
| A061 | P10 | Tuckshops: yellow box + sign | Mbare | 4 | `SCENERY_mbare_tuckshops` | N4 / N1b: kiosk/township shop with HD plaster + corrugated + fictional painted signboard; `mbare_shop` (brick_shop, trading_store) at the rank | N1b: `bld_brick_shop.glb`, `bld_trading_store.glb`; Assets: `Kiosk` | S | 3 | B09 | TODO | — | plan: MB-07 |
| A062 | E13 | `township_modules` read as low boxes | Mbare | 4 | `N2_mbare_a`, `SCENERY_mbare_tuckshops` | N4 / N1b: replace the module houses in Flats/ZESA with `mbare_house`; any module kept gets `plaster_stucco` + `corrugated_iron` + dirt gradient | N1b houses; Assets: `Township` | M | 4 | B09 | TODO | — | plan: MB-09, MB-11 |
| A063 | T9 | `corrugated_iron` / `plaster_stucco` barely visible | Mbare (+CT) | 5 | (barely visible) | Put them on every Mbare roof and plaster surface (A060–A062), the flats (A078) and the Bo-Kaap kit (A047) | Assets: `corrugated_iron`, `plaster_stucco` | S | 2 | B09 | TODO | — | plan: MB-13 |
| A064 | P1 | Primitive acacia (LOD1 of every model acacia + fallback) | Savanna (+CT, VF) | 3 | `N2_savanna_a`, `N2_capetown_a` | N4 / N1b: stop `extraLod1`; `savanna_acacia` role (thorn_acacia + acacia with their own LOD1s, 50/50), impostor cards beyond 250 m (SAD §5.13); no acacia left at CT | N1b: `tree_acacia_lexram(+_lod1)`; N1: `tree_acacia_lowpoly`, `tree_acacia_african` | M | 4 | B10 | TODO | — | plan: SV-07, SV-08 |
| A065 | E2 | `tree_acacia` single and evenly spaced | Savanna / VF | 6 | `N2_savanna_a/c`, `D4_blur_200kmh` | §8.2-A50: Sv2Scatter Poisson clusters of 3/5/7 + lone acacias with density falloff (SAD §3.2), `avoidRepeat` with thorn_acacia | Assets: `TreeAcacia`; N1b as A064 | S | 3 | B10 | TODO | — | plan: SV-03, SV-07 |
| A066 | E4 | `tree_candelabra` | Savanna | 6 | `N2_savanna_b` | §8.2-A50: cluster on the kopjes (with A035), scale variety; close capture | Assets: `TreeCandelabra` | S | 1 | B10 | TODO | — | plan: SV-04 |
| A067 | E8 | `veg_bush_pack` small, sparse, same meshes | Savanna / Mbare | 5 | `N2_savanna_b/c`, `P23_mbare_terminus` | §8.2-A50 / SAD §5.4: Skirt-mode understorey rings, mixed with N1 grass clumps, `tree_acacia_african` understorey and termite mounds | Assets: `Bushes`; N1: `veg_grass_clump(_green)`, `tree_acacia_african`, `rock_termite_mound` | S | 3 | B10 | TODO | — | plan: SV-03, SV-06 |
| A068 | E34 | Zebra/elephant/lion: idle loops only | Savanna / VF | 6 | `N2_savanna_a` | SAD §5.12: herds in clusters of 3+ at 120–400 m, grounded, desynced idles; boar groups (2–4) on the VF verge ≥ 20 m | Assets: `Wildlife`; N1: `animal_boar.glb` | S | 2 | B10 | TODO | — | plan: SV-05 |
| A069 | P5 | Savanna ground: visible tiling, no grass | Savanna | 4 | `N2_savanna_a` | §8.1: `BakeMacro` overlay + grass-gold colour script (SAD §5.11) + grass-clump skirts | Assets: `grass_dry`; N1: grass clumps | S | 4 | B11 | TODO | — | plan: SV-07 |
| A070 | P54 | Cape Town ground: golf-course green | Cape Town | 4 | `N2_capetown_a` | §8.1: fynbos grey-green tint (SAD §5.11) + macro overlay | Assets: `grass_dry` | S | 4 | B11 | TODO | — | plan: CT-07 |
| A071 | T2 | `asphalt_track` uniform grey sheet (VF, CT) | VF / CT / Sv | 6 | `N2_vicfalls_b`, `N2_capetown_b` | ROADS P2.8: macro variation (second sample at 1/40 tiling); racing-line wear shader (ROADS P1.7, data already in RoadGen colour R) | Assets: `asphalt_track` | M | 4 | B11 | TODO | — | plan: VF-01, CT-01 |
| A072 | T5 | `laterite_red` covers km of ground: a void | Mbare | 4 | `N2_mbare_a`, `P23_mbare_terminus` | §8.1: macro variation + desaturate (SAD §5.11), paving/grass patches; B12 roofscape fills the rest | Assets: `laterite_red` | S | 3 | B11 | TODO | — | plan: MB-11 |
| A073 | T6 | `grass_dry` tiling + golf-course tint at CT/VF | Sv / VF / CT | 4 | `N2_capetown_a`, `N2_vicfalls_a` | §8.1: macro overlay; drop the CT/VF green tint to olive/khaki | Assets: `grass_dry` | S | 4 | B11 | TODO | — | plan: SV-07, VF-08, CT-07 |
| A074 | T7 | `sand_coastal` VF verge: hard red patches | Victoria Falls | 5 | `N2_vicfalls_a` | Soft-falloff Kalahari patches, vertex-alpha or decal-strip blend at the border (ROADS P2.10) | Assets: `sand_coastal` | S | 2 | B11 | TODO | — | plan: VF-07 |
| A075 | T8 | `concrete_precast` walls and quay | Mbare / CT | 5 | `N2_capetown_c`, `T17_waterfront` | Macro variation, dirt-gradient AO at the base, stain decals; check tiling scale | Assets: `concrete_precast` | S | 2 | B11 | TODO | — | plan: CT-01, CT-06 |
| A076 | T20 | VF rim stone wall / CT brick wall: low-res `Tex()` brick | VF / CT | 5 | `N2_vicfalls_c`, `N2_capetown_c` | Replace the `Tex()` brick noise with an HD base at metre UVs (basalt for VF stone, concrete/plaster for CT) | Assets: `basalt_dark_rock`, `concrete_precast`, `plaster_stucco` | S | 2 | B11 | TODO | — | plan: VF-02, CT-06 |
| A077 | P24 | Mbare ground: vast flat orange field | Mbare | 3 | `N2_mbare_a` | SAD §5.7 roofscape: plots, roofs, yard trees, lines; roofline/canopy over ≥ 60 % of the band above the walls (`RD_hud_mbare` framing) | N1b: houses, broadleaf; N1: `prop_clothesline.glb` | L | 5 | B12 | TODO | — | plan: MB-11 |
| A078 | E15 | Flats: untextured pastel primer, no laundry/tanks | Mbare | 5 | `N2_mbare_c` | §8.2-A20 + N1b `mbare_flats` (panel_flats one per slot, flats_brick/jade), `plaster_stucco`, base dirt AO, clothesline + roof tanks, stagger ±8 m | N1b: `bld_panel_flats.glb`; N1: `prop_clothesline.glb`; Assets: `Flats` | M | 3 | B12 | TODO | — | plan: MB-04 |
| A079 | P23 | Behind-wall scatter: ~900 uniform specks | Mbare | 4 | `P23_mbare_terminus`, `N2_mbare_a` | SAD §5.4: retire the 900-try loop; Sv2Scatter Poisson clusters (yard trees, bushes, grass) | N1b broadleaf; N1 grass clumps; Assets: `Bushes` | M | 3 | B12 | TODO | — | plan: MB-11 |
| A080 | E18 | Troyes market hall standing in for Mbare Musika | Mbare | 4 | (no clear capture) | §8.2-A22: procedural steel portal-frame shed, `corrugated_iron` roof, open sides, concrete posts (ArtRefs `mbare_market_2010.jpg`) | Assets: `corrugated_iron`, `concrete_precast` | M | 3 | B12 | TODO | — | plan: MB-06 |
| A081 | E29 | Market stalls/props sit on bare ground | Mbare / VF / CT | 6 | `SCENERY_mbare_market` | Paving/concrete footprint decals under stalls, dirt skirt, tarp shade | Assets: `MarketProps`, `MarketStall` | S | 2 | B12 | TODO | — | plan: MB-03, MB-06 |
| A082 | P15 | Rank shelters, vendor umbrellas, parasols: flat cones | Mbare | 4 | `N2_mbare_a`, `SCENERY_mbare_tuckshops` | §8.2-A29: 8-segment canopy with sag and scalloped edge, striped fabric texture, slight sway; shelters → steel + corrugated | F8 (fabric tex, generated) | S | 2 | B12 | TODO | — | plan: MB-03, MB-07 |
| A083 | E24 | Durawall/catch-fence panels repeat identically | Mbare | 6 | `N2_mbare_c`, `P23_mbare_robots` | Per-segment variation (UV offset, tint, 3–4 fictional graffiti decals), weathering | F8 (graffiti decals, generated, fictional) | S | 2 | B12 | TODO | — | plan: MB-04 |
| A084 | P14 | Rufaro bowl (white cube ring) + flat netball court | Mbare | 3 | `N2_mbare_a` | §8.2-A28: `race_stadium_seats` modules around a bowl + the floodlights; painted court lines + perimeter fence | Assets: `Stadium`, `Fences` | M | 2 | B13 | TODO | — | plan: MB-05 |
| A085 | E19 | `race_stadium_seats` (crowd is the weak part) | Mbare | 6 | `D7_callout` | Re-rate after A087; sun-fade/dirt tint, roof shadow | Assets: `Stadium` | S | 2 | B13 | TODO | — | plan: MB-14 |
| A086 | E20 | `race_stadium_light` | Mbare | 6 | `D7_callout`, `RF_mbare_grid` | Grounded bases, lamp emissive, check from MB-05 | Assets: `Stadium` | S | 1 | B13 | TODO | — | plan: MB-05 |
| A087 | E27 | Crowd: dark mannequin rows mid-stride | Mbare | 4 | `D7_callout` | §8.2-A23: MPB shirt colours per instance, flag-waver + phone-holder variant, per-person bob phase | Assets: `Crowd` | M | 3 | B13 | TODO | — | plan: MB-14, MB-01 |
| A088 | V10 | Crowd bob in sync per row | Mbare | 4 | `D7_callout` | §8.2-A46 (with A087): per-person phase and amplitude | none | S | 2 | B13 | TODO | — | plan: MB-14 |
| A089 | E28 | Vendors/passengers/workers PS2-style | Mbare | 5 | `SCENERY_mbare_market`, `P23_mbare_terminus` | §8.2-A49: keep ≥ 20 m from the racing line, vary scale and tint | Assets: `People`, `VendorsCasamance` | S | 1 | B13 | TODO | — | plan: MB-07 |
| A090 | P11 | Billboards: cube posts + flat panel + TMP | Mbare | 5 | `HD_car_closeup` | §8.2-A27: `road_billboard_pack` frame + generated fictional poster art (sun-faded, weathered edge) | N1: `road_billboard_pack.glb`; **F7b** posters | M | 3 | B13 | TODO | — | plan: MB-10 |
| A091 | P12 | Braking-distance boards 100/50 | Mbare (+all tracks) | 5 | `SCENERY_mbare_tuckshops`, `UI_results` | §8.2-A27: printed 150/100/50 art on proper post frames, on all 4 tracks (SAD §5.10) | F7b | S | 2 | B13 | TODO | — | plan: MB-04 |
| A092 | P13 | MBARE MUSIKA banner gantry (cubes + TMP) | Mbare | 5 | (no recent capture) | §8.2-A27: truss + printed banner texture, no TMP | Assets: `StartGantry` parts; F7b | S | 2 | B13 | TODO | — | plan: MB-06 |
| A093 | P16 | Flag-stripe mural panels: flat | Mbare | 5 | `P23_mbare_robots` | `plaster_stucco` detail under the paint, peel/weathering mask, varied widths | Assets: `plaster_stucco` | S | 1 | B13 | TODO | — | plan: MB-04 |
| A094 | P17 | Flags: rigid cube | Mbare | 4 | (no clear capture) | §8.2-A30: cloth quad strip + vertex-wave shader, Zimbabwe flag texture | F7b (flag tex) | S | 2 | B13 | TODO | — | plan: MB-01 |
| A095 | C15 | Kombi/traffic liveries: flat colour, no signwriting | Mbare | 5 | `T12b_kombirank`, `P23_mbare_terminus` | §8.2-A19: generated route boards + signwriting (fictional "MBARE–CHITUNGWIZA"), roof-rack grime, sill dirt gradient | F7b | M | 2 | B14 | TODO | — | plan: MB-07 |
| A096 | E30 | `kombi_toyota_hiace` low poly + primitive racks | Mbare | 5 | `T12b_kombirank`, `CARS_pack` | Grime pass (§8.2-A48), racks with real luggage (market props, bags, tarp), parked under shelters | Assets: `Kombi`, `MarketProps` | S | 2 | B14 | TODO | — | plan: MB-07 |
| A097 | E31 | Town buses stacked nose to tail in the open | Mbare | 5 | `P23_mbare_terminus`, `N2_mbare_a`, `D5_ghost` | SAD §1.1: angled bays under shelters, staggered, grime | Assets: `TownBus` | S | 2 | B14 | TODO | — | plan: MB-07 |
| A098 | P20 | Kombi roof racks/luggage: cubes | Mbare | 5 | `T12b_kombirank` | Replace the cubes with market props/boxes/bags + tarp (with A096) | Assets: `MarketProps` | S | 1 | B14 | TODO | — | plan: MB-07 |
| A099 | E32 | Hilux, LCT truck, CB750, generic cars | Mbare | 5 | (no clear capture) | §8.2-A48 dust/grime pass, parked in context; capture | F8 (grime gradient, generated) | S | 1 | B14 | TODO | — | plan: MB-07 |
| A100 | E14 | Kiosks (90s / rusty) | Mbare / CT | 5 | (no clear capture) | §8.2-A48 grime + fictional signage; capture | Assets: `Kiosk`; F7b | S | 1 | B14 | TODO | — | plan: MB-07 |
| A101 | E17 | Fuel station: neon pink/cyan stripes | Mbare | 5 | `P23_mbare_robots` | §8.2-A21: fictional Zimbabwean brand colours, no neon | F7b (brand panel) | S | 1 | B14 | TODO | — | plan: MB-04 |
| A102 | E26 | Traffic lights / signs | Mbare | 6 | `N2_mbare_a` | Grime, grounded pole bases, emissive light cycle; capture | Assets: `Robots` | S | 1 | B14 | TODO | — | plan: MB-04 |
| A103 | E23 | `race_tire_stack` | Mbare | 6 | (no clear capture) | Vary rotation/stack height, scuffs, no identical rows; capture | Assets: `TyreStacks` | S | 1 | B14 | TODO | — | plan: MB-04 |
| A104 | P21 | Tyre-stack red/white tops (cylinders) | Mbare | 6 | — | With A103: use the model's tops, drop the primitive cylinders if the model shows | Assets: `TyreStacks` | S | 1 | B14 | TODO | — | plan: MB-04 |
| A105 | P22 | ZESA catenary wires | Mbare | 6 | `N2_mbare_c` | Sag 0.6–1.0 m (SAD §5.10), thinner anti-aliased lines, insulators; capture | none | S | 1 | B14 | TODO | — | plan: MB-07, MB-09 |
| A106 | C4 | AI BMW M4 GT3 | Car | 6 | `D7_callout`, `CARS_pack` | CarPaint finish on AI cars (as A003), livery and slot check, close capture | none | S | 2 | B15 | TODO | — | plan: CAR-02 |
| A107 | C5 | AI Porsche 930 Turbo | Car | 6 | (no clear capture) | As A106 | none | S | 2 | B15 | TODO | — | plan: CAR-03 |
| A108 | C6 | AI Nissan R34 GT-R: dark, low specular | Car | 6 | `CARS_pack` | As A106 + lift albedo/specular | none | S | 2 | B15 | TODO | — | plan: CAR-04 |
| A109 | C7 | AI BMW E36 M3 | Car | 6 | `D7_callout` | As A106 | none | S | 2 | B15 | TODO | — | plan: CAR-05 |
| A110 | C8 | AI Koenigsegg One:1: body lit from inside | Car | 6 | `HD_car_closeup` | Check emissive, flipped normals, double-sided glass; fix | none | S | 2 | B15 | TODO | — | plan: CAR-06 |
| A111 | C9 | Garage Bugatti Chiron | Car | 6 | `D4_blur_200kmh` | As A106; close capture | none | S | 1 | B15 | TODO | — | plan: CAR-07 |
| A112 | C10 | Honda Civic EK9: stylized low-poly in a realistic roster | Car | 4 | `P23_garage_newcar` | §8.2-A17: realistic CC-BY Civic (rip check) **or** relabel as a "retro" class **or** drop from the roster. Owner choice if no clean model | **F6** | M | 2 | B15 | TODO | — | plan: CAR-08 |
| A113 | V1 | Dust: soft orange smudges | FX | 4 | `D4_blur_200kmh`, `N2_savanna_b/c` | §8.2-A11: soft-particle flipbook tinted per surface, larger and longer at speed, raised to the car's rear, grit roost | **F5** (CC0 flipbook or generated 4×4) | M | 3 | B16 | TODO | — | plan: FX-03, SV-06 |
| A114 | V2 | Tyre smoke: default puffs | FX | 5 | `T13_skids` | §8.2-A13: same flipbook, white-grey, lift + lateral spread on drift | F5 | S | 2 | B16 | TODO | — | plan: FX-03 |
| A115 | V3 | Skidmarks | FX | 6 | `T13_skids` | Faded ends, width by slip, surface-dependent colour; capture | none | S | 1 | B16 | TODO | — | plan: FX-03 |
| A116 | V4 | Sparks: long single streaks | FX | 5 | `T13_sparks` | §8.2-A12: burst of 20–40 short streaks + 3–5 bouncing embers (gravity, collision), keep the 1.5 m lens guard | F5 (spark tex) or generated | S | 2 | B16 | TODO | — | plan: FX-02 |
| A117 | V6 | Speed lines barely visible | FX | 5 | `D4_blur_200kmh` | §8.2-A14: more opacity above 180 km/h, fade in from the screen edge only | none | S | 1 | B16 | TODO | — | plan: SV-06 |
| A118 | V7 | Speed blur | FX | 6 | `D4_blur_200kmh` | Tune onset/strength together with A117; capture at 200 km/h | none | S | 1 | B16 | TODO | — | plan: SV-06 |
| A119 | V8 | Podium confetti (+ GC 560–750 B/frame) | FX | 5 | (no capture) | N5: particle system instead of 140 moving uGUI Images (GC ≤ 64 B/frame), capture | none | S | 1 | B16 | TODO | — | plan: FX-04 |
| A120 | E39 | Garage hall: dark, reads as a barn | Menu | 5 | `UI_mainmenu`, `HD_garage` | §8.2-A43: warm 4,000 K overhead strips, lifted ambient, cleaner wall material, 2–3 more props | Assets: `Garage` | M | 3 | B17 | TODO | — | plan: UI-01 |
| A121 | E40 | Garage props: dark red silhouettes | Menu | 6 | `UI_mainmenu`, `HD_garage` | §8.2-A43 lighting; covered second car + workbench | Assets: `Garage` | S | 1 | B17 | TODO | — | plan: UI-01 |
| A122 | G1 | Garage hall + lighting: purple-blue cast | Menu | 5 | `UI_mainmenu`, `HD_garage` | §8.2-A43 (with A120) | none | M | 3 | B17 | TODO | — | plan: UI-01, UI-02 |
| A123 | G2 | Garage floor: cloudy "snow/ice" look | Menu | 4 | `UI_mainmenu`, `HD_garage` | §8.2-A43: `concrete_precast` polished (sm 0.6) + a real reflection probe | Assets: `concrete_precast` | S | 3 | B17 | TODO | — | plan: UI-01 |
| A124 | G3 | Turntable glowing outline | Menu | 6 | `UI_mainmenu` | Thinner, softer glow that sits on the new floor | none | S | 1 | B17 | TODO | — | plan: UI-01 |
| A125 | U7 | Pre-race card: dense key list over the car | UI | 5 | `RF_mbare_grid` | §8.2-A44: 3 key hints max (rest in pause), lower third | none | S | 2 | B17 | TODO | — | plan: UI-03 |
| A126 | U13 | Splash, title, loading, pause, settings, credits | UI | 6 | `UI_splash`, `UI_loading`, `UI_pause` | Re-check each at 1920×1080 after HD; fix scaling/contrast | none | S | 1 | B17 | TODO | — | plan: CMP_B17_ui_{splash,loading,pause,settings,credits} |
| A127 | T15 | Procedural `Tex()` textures (≤ 128 px noise) | All | 4 | `N2_savanna_b`, `N2_vicfalls_b` | §8.2-A47: after B01–B17, grep every remaining `Tex()` use on a non-signage surface and swap it for the nearest HD set + tint | Assets: HD sets | M | 3 | B18 | TODO | — | plan: all track shots |
| A128 | T16 | ~420 generated flat materials (no normal/AO) | All | 4 | all primitive shots | §8.2-A47: every surviving primitive family gets an HD set + palette tint; list what is left | Assets: HD sets | M | 3 | B18 | TODO | — | plan: all track shots |
| A129 | U6 | Minimap: thin line, no racer dots | UI | 6 | `N2_*_b` | Racer dots, outlined thicker line, player arrow | none | S | 1 | B18 | TODO | — | plan: UI-04 |
| A130 | U12 | Callouts + name tags: far tags overlap | UI | 6 | `D7_callout`, `D7_nametags` | N5: declutter far tags (fade/stack), callouts use the board's 3-letter codes | none | S | 1 | B18 | TODO | — | plan: UI-04 |
| A131 | U11 | Menu track previews show the old primitives | Menu | 4 | (shows current scenery) | §8.2-A45: re-capture the 4 TrackShots from the new hero viewpoints after every scenery batch is DONE | none | S | 3 | B18 | TODO | — | plan: UI-01 |
| A132 | U3 | Garage key-hint bar: "Q" keycap with no label (owner, 18:3x) | Menu / Garage | 5 | `CMP_B01_A002_garage.png` | (tracker) label both tab keys | none | S | 2 | R1 | DONE | 7 (R1) | `RV_R1_UI-02_garage_paint.png` — R1 fix: Q PREV TAB · E NEXT TAB (MainMenu.cs hint list) |

### 1.2 OK items (16, score ≥ 7): must not regress

Each gate re-captures the shots in the "Watch" column for the batches it reviews. A drop below 7 is a **blocker** (§4).

| Audit row | Item | Score | Evidence | Watch shot | Batches that touch it |
|---|---|---|---|---|---|
| C1 | Player Porsche 911 GT3 R body (decals still say PORSCHE: trademark note in ASSET_LIST) | 7 | `HD_car_closeup` | MB-02, CAR-01 | B01, B15 |
| E3 | `tree_baobab_a/b` | 7 | `P23_savanna_baobab`, `N2_savanna_a` | SV-03 | B10, B11 |
| E22 | `road_concrete_barrier` (jersey) | 7 | `HD_car_closeup`, `D7_callout` | MB-01, MB-02 | B02, B13, B14 |
| E25 | `road_utility_pole` (ZESA) | 7 | `N2_mbare_c`, `P23_mbare_robots` | MB-07 | B14 |
| T1 | `asphalt_street_worn` (Mbare road) | 7 | `N2_mbare_b/c`, `HD_car_closeup` | MB-01, MB-03 | B11 |
| T4 | `kerb_painted_concrete` (kerbs) | 7 | all `N2_*_b` | MB-04, SV-01 | B02, B11 |
| U1 | Fonts Barlow / Barlow Condensed | 8 | `UI_mainmenu`, `UI_results` | UI-01, UI-05 | B17, B18 |
| U2 | Tabler icons | 8 | `UI_mainmenu`, `HD_garage` | UI-01 | B17 |
| U3 | Kenney input prompts (small at 1080p) | 7 | `UI_mainmenu`, `HD_garage` | UI-01, UI-03 | B17 |
| U4 | Race HUD | 7 | `N2_*_b` | UI-04 | B18 |
| U5 | Speedometer + gear + ABS/TCS/BOOST (labels tiny: UI-04 checks legibility) | 7 | `N2_*_b` | UI-04 | B18 |
| U8 | Results / podium | 7 | `UI_results` | UI-05 | B16 (confetti), B18 |
| U9 | Main menu tiles + wordmark | 7 | `UI_mainmenu` | UI-01 | B17, B18 |
| U10 | Garage UI | 7 | `HD_garage` | UI-02 | B17 |
| U14 | Sector split popup | 7 | `D4_blur_200kmh` | SV-06 | B16 |
| G4 | Garage wall logo decal | 7 | `UI_mainmenu` | UI-01 | B17 |

### 1.3 Unrated rows (11): housekeeping only

Not part of the 131. Handled as riders in B18 (app size, N5) unless noted.

| Audit row | Item | Action |
|---|---|---|
| C11 | Porsche 992 GT3 R (CC BY-NC-SA) | Keep out of every build; confirm in R-FINAL |
| E11 | `rock_cliff` (not placed) | Use in B03/B04 if it helps, else remove from the build |
| E12 | `veg_dry_grass`, `veg_grass_pack` (black grass) | Fixed glbs already copied by N2; B10/B11 check no black cards |
| E33 | `kombi_danfo_bus` (null material, pink) | Fix or delete (B18) |
| E35 | `animal_hippo` (not placed) | Place at the VF river in B04 if it reads, else delete (B18) |
| E38 | `building_european_pack`, `road_concrete_barrier_scan`, `race_tire_stack_old`, `road_barricade_set` | Delete from the build (B18, app size) |
| T14 | HDRI `plains_sunset` | Used by A009 if F1 has nothing better; else delete (B18) |
| P18 | Flats primitive fallback | Not used; the laundry and tanks come back in A078 |
| P19 | Primitive crowd fallback | Not used |
| V9 | Falls spray and mist | = A027 |
| V11 | Ghost | = A006 |

### 1.4 PH1 — handling + gauge (owner: "turning doesn't feel natural", "the speedometer goes crazy, circling") — added 2026-11-29

Not part of the 131 (physics, not visuals). Plan, root causes, sources and acceptance targets: docs/PHYSICS_PLAN.md. Staged code:
AgentScripts/Staging/Physics/ (`check.sh`: 67/67 logic tests, compile OK editor + player). Batch PH1 (§2, §7) runs after R1.

| ID | Item | Area | Score | Evidence | Upgrade path | Eff | Imp | Batch | Status | New score | Proof capture |
|---|---|---|---|---|---|---|---|---|---|---|---|
| P001 | Steering feel: speed lock `lerp(30°,8°)` asks 3–6.5 g above 60 km/h (grip 1.27 g), so keyboard taps saturate the fronts → plough then late yaw | Car physics | 3 | CarController.cs:179-180; PHYSICS_PLAN §2a table | PLAN S1–S3: `SteeringModel` (OSDS port, MIT): grip-limited lock, rate by speed, opposite-lock range; `steerModel = GripLimited` per car | M | 5 | PH1 | READY-FOR-REVIEW | — (self 7) | PH1 S2/S3 (Mbare pad, GT3R; all 6 cars GripLimited): StepSteer60 overshoot 32 %→0.4 % (t90 0.43–0.44 s), StepSteer120 overshoot 92 %→14 %, β 13.2→5.7°; lock @60 20.9→9.2° at the same R 17.26 m; TurnRadius120 R 62 m 1.78 g β 5.7°; SlalomSine β 35→5.6°; DriftRecover spin→peak 18°, recover 0.4 s; Robust PASS |
| P002 | Speedometer needle spins: explicit-Euler spring ω 18 on uncapped `unscaledDeltaTime`, unstable for frames > 46 ms (→ turns, Infinity/NaN) | HUD | 2 | CircularGauge.cs:130-135, RaceHUD.cs:887/1031 | PLAN S0: `GaugeNeedle` exact critically-damped step, dt cap, dial clamp, NaN reset (`patches/CircularGauge.diff`) | S | 5 | PH1 | READY-FOR-REVIEW | — (self 8) | commit 2f46109: GaugeSweep PASS (travel 537° vs 543° path, max jump 4.5°/frame), GaugeInRace PASS (≤ 0.81 turns/s, on dial every frame at 60 + 15 fps, 0.25/0.6/1.2 s hitches, reverse, teleport, rewind scrub); old step = ~4 turns per 0.5 s hitch (logic proof) |
| P003 | Calibrate front peak slip (WheelHit.sidewaysSlip units) for the lock surplus | Car physics | — | PHYSICS_PLAN §6 | VerifyPhysics.SlipCalib → VehicleConfig.steerSlipSurplusDeg | S | 3 | PH1 | READY-FOR-REVIEW | — | SlipCalib: 45–60° per sidewaysSlip unit, front geometric slip at peak 2.6–3.8° → steerSlipSurplusDeg 3.5 (plan default 6 gave R60 15.8 m, overshoot120 41 %) |
| P004 | Keyboard slew in normalised units (0.25 s to full lock at any speed) and slow through centre on left↔right (`toCentre` false) | Input | 4 | CarController.cs:227-230 | Unwind-first `SteeringModel.Advance`, deg/s rates falling with speed (comes with P001) | S | 4 | PH1 | READY-FOR-REVIEW | — | keySteerRateLow/High 140/30 °/s, unwind-first; StepSteer return-to-centre 0.55→0.18 s @60, 0.52→0.20 s @120; 0 yaw sign flips |
| P005 | Chase cam yaw lag 0.55 s, heading-locked (car pivots on screen at turn-in; camera swings with the nose in slides) | Camera | 5 | BuildScene.cs:415-416 | PLAN S4 (optional): yaw RotationDamping 0.30, look-target blend toward velocity when \|β\| > 8° | S | 3 | PH1 | TODO | — | owner A/B |
| P006 | Stabiliser fights the player: damps total yaw once β > 6° (step), adds counter-steer on top of the player's opposite lock (double correction → fishtail) | Car physics | 3 | CarController.cs:233-241 | Excess-yaw stabiliser (van Zanten reference, dead bands), auto counter-steer only hands-off, smooth fade-in (comes with P001) | M | 4 | PH1 | READY-FOR-REVIEW | — | excess-yaw stabiliser (stabYawGain 14, handbrakeStabiliserScale 0.15): SlalomSine yaw-against-input 0.4→0 s, hands-off settle — →0.41 s; DriftRecover opposite-lock swing 0.44 (< 0.5), no spin |
| P007 | All 6 cars share identical handling numbers | Car physics | 5 | ScriptableObjects/Vehicles/*.asset | After S3: per-car steer/tyre identity (later batch) | M | 2 | PH1+ | TODO | — | — |

### 1.5 WL1 — wildlife (owner: "plan for game and wildlife in the game — that's the best thing about Victoria Falls") — added 2026-11-29

Not part of the 131. Plan, sources, asset provenance, moment tables, budget and reviewer shots: docs/WILDLIFE_PLAN.md. Staged code:
AgentScripts/Staging/Wildlife/ (`check.sh`: compile OK editor + player, 19 moments checked against both centrelines, 0 keep-out
violations). Staged assets: SketchfabStaging/wildlife/ (7 species, CC-BY, 19 MB prepped; `CREDITS.txt`).

| ID | Item | Area | Score | Evidence | Upgrade path | Eff | Imp | Batch | Status | New score | Proof capture |
|---|---|---|---|---|---|---|---|---|---|---|---|
| W001 | The 4 Phase 3 animals (`animal_elephant/zebra/lion/hippo`, account planeta-elefante) show game-extraction / store re-upload signs (Unity scene objects `Player`, `forwardTrigger (3)` in the files; the elephant is also posted by a Planet Zoo/Pokémon rip uploader) | Assets / licence | — | WILDLIFE_PLAN §2.1 | Owner decision D1: remove the 4 files, the Savanna `Herd(...)` calls and the VF "two elephants" block; closes E35 | S | 5 | WL1 | TODO | — | build log: 0 `animal_*` placements |
| W002 | Import the 11 staged `wl_*.glb` (elephant, hippo, buffalo, giraffe, ostrich, fish eagle, kingfisher; LOD0 + LOD1) and the 8 runtime scripts; credits copied | Assets / code | — | WILDLIFE_PLAN §2.2, §4.2 | Steps 1–3 of §4.2 (Legacy animation, textures 512, fit by height) | S | 4 | WL1 | TODO | — | `Phase23Assets.Report` / clean compile |
| W003 | No wildlife scene on Victoria Falls beyond 2 random elephants: "elephants crossing the Zambezi above the falls" (VF-W1), bull on Livingstone Island (VF-W2), hippo bay (VF-H1) | Victoria Falls | — | VICFALLS_SPEC §3.4 (islands, hippo note) | `WildlifeSpawner.Build("vicfalls", …)`; river moments need B04a | M | 5 | WL1 | TODO | — | `RV_WL1_WS1`, `RV_WL1_WS7` |
| W004 | Fish eagle pair over the First Gorge with the cry; hornbills over the rainforest; swifts in the spray | Victoria Falls | — | WILDLIFE_PLAN §3.1 (VF-E1, VF-R1, VF-S1) | `BirdFlight` loops + `WildlifeVoice`; silhouette material | S | 5 | WL1 | TODO | — | `RV_WL1_WS2` |
| W005 | Land animals on Victoria Falls: buffalo at the woodland edge (look up at cars), bull in the mopane, giraffe in the teak | Victoria Falls | — | WILDLIFE_PLAN §3.1 (VF-B1, VF-E2, VF-G1) | same build call; no B04a dependency | S | 4 | WL1 | TODO | — | `RV_WL1_WS5`, `RV_WL1_WS6` |
| W006 | Savanna wildlife from clean assets: giraffes on the skyline, buffalo, ostriches, elephant family, vultures | Savanna | — | WILDLIFE_PLAN §3.2 | `WildlifeSpawner.Build("savanna", …)`; one umbrella acacia at SV-G1 | S | 4 | WL1 | TODO | — | `RV_WL1_WS4` |
| W007 | Wildlife audio: 6 synthesized calls never auditioned (written without Unity) | Audio | — | WILDLIFE_PLAN §6 | Audition each; retune or replace the fish eagle cry with a CC0/CC-BY recording if it does not convince (D5) | S | 4 | WL1 | TODO | — | reviewer listen at (600, 2, 250) |
| W008 | Budget and safety gate: ≤ 30 animated, p95 within +0.5 ms, 0 keep-out violations, nothing on the road in Race3Laps | Perf / safety | — | WILDLIFE_PLAN §4.3, §5 | `WildlifeDirector` counters + `PerfRace` on both tracks | S | 5 | WL1 | TODO | — | `RV_WL1_WS8` (JSON) |
| W009 | **BLOCKED (no clean model):** baboons on the bridge (VF-M1), warthog family on the verge (VF-P1) | Victoria Falls | — | WILDLIFE_PLAN §2.3 | Owner decision D2 (buy or commission); the moments are coded and switch on when `wl_baboon` / `wl_warthog` resolve | M | 5 | WL1+ | BLOCKED | — | `RV_WL1_WS3` |
| W010 | **BLOCKED (no clean model):** lion pride, zebra, wildebeest on Savanna (SV-L1, SV-Z1, SV-Z2); impala/kudu and crocodile not planned yet | Savanna | — | WILDLIFE_PLAN §2.3 | Owner decision D2 | M | 4 | WL1+ | BLOCKED | — | — |


---

## 2. Batches

Each batch is **one builder agent run, ~60–100 min, ≤ 12 items, one rebuild per touched track**. Builder brief: TECH_PLAN
§6.1 plus the NIGHT2_BACKLOG rules (one Unity agent at a time, clean compile, 0 new console errors, Race3Laps on every
touched track, perf p95 ≤ 16.7 ms with no `SunscarRun.app` running (never quit it; log "invalid" and re-measure), commit per
batch (no push), log line in OVERNIGHT_LOG, disk guardian below 5 GB, CC0/CC-BY only, credits in docs/CREDITS.md).
Builder steps per batch:

1. Set the batch's rows to `IN-PROGRESS` here.
2. Import any staged assets the batch needs (N1/N1b go into `Assets/SunscarRun/Art/Environment/...` per the SAD notes; copy their CREDITS lines).
3. Make the changes in `AgentScripts/BuildScene.cs` (and helpers) so a rebuild keeps them. Rebuild each touched track once.
4. Take the **planned proof shot** for every row at 1920×1080 as `Screenshots/CMP_<Bnn>_<shot>.png`, look at each one, and compare with the ArtRefs moodboard.
5. Leave rows at `IN-PROGRESS`, write the capture file name into "Proof capture" with "(builder)", commit, log. The reviewer moves them to `DONE` or back to `TODO`.

Visual priority = impact × how often it is on screen. The order below follows the owner's brief: quick high-visibility fixes →
N3 landmarks/skylines → N4 realistic trees/houses (N1b) → scatter and set dressing → remaining props/VFX/UI.

| Batch | Phase | Scope (one rebuild covers) | Items | # | Fetch first? | Notes |
|---|---|---|---|---|---|---|
| **B01** | Quick | Cars + boost FX (car prefabs, `CarModelProfile`, `CarGlass`, `CarPaint`, `NitroSystem`; no track rebuild, MainMenu + Mbare for shots) | A001 A002 A003 A004 A005 A006 | 6 | F8 (flake + noise maps, generated offline) | Diffuser first: it is in every chase frame |
| **B02** | Quick | Track quick fixes, all 4 tracks rebuilt once (gate recipe is shared) | A007 A008 A009 A010 A011 A012 A013 A014 A015 A016 A017 | 11 | **F1** HDRIs, **F7a** banners | Longest quick batch (4 rebuilds); if it overruns, A016/A017 slide to B05. **Rider FIX-N1b:** PerfRace p95 on all 4 tracks at 1920×1080 on AC power (R-N1 measured on battery at 843×465) = the perf baseline before N4 |
| **PH1** | Physics | Handling + speedometer (after R1): `CircularGauge`, `CarController`, `VehicleConfig` (+ staged `GaugeNeedle`, `SteeringModel`); no track rebuild | P001 P002 P003 P004 P005 P006 | 6 | none | docs/PHYSICS_PLAN.md §4 stages S0–S4; gate = §5 targets + Verify regression; S0 (gauge) can ship alone |
| **B03** | N3 | Cape Town: Table Mountain, tablecloth, peaks, Chapman's, boulders, sea | A018 A019 A020 A021 A022 A023 | 6 | **F2** water normals (generated fallback OK) | Imports N1 `landmark_table_mountain`, `rock_desert_cliff6`, `rock_cliff_lowpoly`. Builds the shared water shader used by B04. **Rider FIX-N1a:** find the Cape Town Race3Laps reset spot (worst drop 0.86 m) and the 2 props buried 0.44 m on the slope; target 0 resets |
| **B04** | N3 | Victoria Falls: falls, gorge, river, spray, bridge, rainbow, rim boulders | A024 A025 A026 A027 A028 A029 A030 A031 + R1 rework A010 (B04a, with F9) | 9 | F2 (from B03) | Heaviest N3 batch: if it runs over 100 min, split A029–A031 into RW1 |
| **WL1** | Wildlife | Wildlife layer (owner: "plan for game and wildlife in the game — that's the best thing about Victoria Falls"): Victoria Falls + Savanna rebuilt once each; new `Scripts/Wildlife/` (staged), 11 `wl_*.glb` | W001 W002 W003 W004 W005 W006 W007 W008 | 8 | none (assets staged: `SketchfabStaging/wildlife/prepped/`) | docs/WILDLIFE_PLAN.md. **Runs after B04a** (river at y −1.5, islands): if B04a has not landed, do Savanna + the VF land moments and leave the river moments. Keep-out is enforced by the build (`WildlifeSpawner.Build` must report 0 violations). Budget ≤ 30 animated, p95 within +0.5 ms of the pre-WL1 run. Blocked rows W009–W010 wait for owner decision D2 |
| **B05** | N3 | Mbare + Savanna skylines and kopjes; `Sv2Landmarks.Audit` on all 4 tracks | A032 A033 A034 A035 A036 | 5 | none | Place N1 `landmark_water_tower` where a braking zone has no framed landmark |
| **B06** | N3 | Cape Town waterfront + Bo-Kaap landmarks | A037 A038 A039 A040 A041 A042 A043 | 7 | F8 (clock face) | Kramat and minaret: distant and respectful only |
| **B07** | N4 | Cape Town realistic pines, fynbos, Bo-Kaap houses (first N1b import) | A044 A045 A046 A047 A048 | 5 | **F4** Bo-Kaap door/window parts | First use of `RealismAssets.Place` + Sv2Scatter; owner's original complaint was a Cape Town frame |
| **B08** | N4 | Victoria Falls realistic canopy, mopane, palms, understorey, lodge + border buildings | A049 A050 A051 A052 A053 A054 A055 A056 | 8 | **F3** palm (optional) | Perf: +≈ 0.75 M tris est. (N1b §4): measure p95 |
| **B09** | N4 | Mbare realistic trees + houses + shops | A057 A058 A059 A060 A061 A062 A063 | 7 | F8 (petal tex) | Mbare has the tightest perf budget; yard trees at cull 0.015 |
| **B10** | N4 | Savanna acacias (no primitive LOD1), clusters, bushes, wildlife | A064 A065 A066 A067 A068 | 5 | none | Run `PerfRace` on all 4 tracks here (end of N4) |
| **B11** | Scatter | Ground and surfaces, all 4 tracks (macro overlay, colour scripts, asphalt variation, walls) | A069 A070 A071 A072 A073 A074 A075 A076 + R1 rework A008 A015 | 10 | none | SAD §5.11 colour pass; re-check barriers/kerbs stay the most saturated near-track elements |
| **B12** | Scatter | Mbare roofscape, flats, behind-wall scatter, Musika shed, market | A077 A078 A079 A080 A081 A082 A083 | 7 | F8 (fabric, graffiti) | SAD §5.7 acceptance: roofline over ≥ 60 % of the band above the walls |
| **B13** | Scatter | Mbare stadium, crowd, billboards, boards (all tracks), banner, murals, flags | A084 A085 A086 A087 A088 A089 A090 A091 A092 A093 A094 | 11 | **F7b** posters, boards, flag | A091 touches all 4 tracks (boards are a shared recipe) |
| **B14** | Scatter | Mbare vehicles, kiosks, fuel station, roadside kit | A095 A096 A097 A098 A099 A100 A101 A102 A103 A104 A105 | 11 | F7b (signwriting, brand panel), F8 (grime) | Mostly S items: grime pass is one shared material helper |
| **B15** | Remaining | Car roster (8 front three-quarter shots + AI pack) | A106 A107 A108 A109 A110 A111 A112 + R1 rework A003 A005 | 9 | **F6** Civic | A112 may need an owner decision (§6) |
| **B16** | Remaining | Car FX: dust, smoke, skids, sparks, speed lines/blur, confetti | A113 A114 A115 A116 A117 A118 A119 + R1 rework A004 | 8 | **F5** flipbooks | Measure GC for A119 (≤ 64 B/frame) |
| **B17** | Remaining | Garage scene + menu/UI screens | A120 A121 A122 A123 A124 A125 A126 | 7 | none | Rider: N5 Cloud Save test credits (reset the cloud slot or change the merge) |
| **B18** | Remaining | Final sweep: leftover `Tex()`/flat materials, minimap, name tags, menu previews | A127 A128 A129 A130 A131 | 5 | none | Riders (not in the 131): N5 app size < 600 MB (texture max sizes, HDRI 2K → 1K cubemap, delete §1.3 unused imports), Cape Town MSAA spikes |

**Count check:** 6+11+6+8+5+7+5+8+7+5+8+7+11+11+7+7+7+5 = **131**.

---

## 3. Fetch and prep needs (prep agents, no Unity, run in parallel ahead of the builders)

Rules: CC0 or CC BY only, check the model/asset page licence before downloading, no NC/ND, no ripped or game-extracted
assets, rip-sign check like N1 (`fetch_meta.py`), credits file next to the files, total campaign fetch ≤ 150 MB (disk is
9.7 GB free at 17:15; stop below 6 GB). Generated textures are made offline (Python/PIL), contain **fictional brands only**,
and go to `HDStaging/campaign/<name>/`. Models go to `SketchfabStaging/campaign/`, HDRIs to `HDStaging/hdri/`.

| ID | Needed by | Deadline (start of batch) | What | Fallback if nothing clean exists |
|---|---|---|---|---|
| **F1** | B02 (A009, A010, A012) | Nov 29 ~19:00 | 2–3 CC0 Poly Haven HDRIs, 2K: (a) Cape Town: open coastal/clear sky, **no near-field cliffs, trees or buildings** in the lower band; (b) Savanna/Mbare: open highveld or veld horizon with no European tree line/buildings; (c) optional VF: warm low-sun hazy morning. Render a lat-long preview of each and check the band below 10° elevation; measure sun elevation like HD §3 (`MANIFEST.json`) | (a) raise the horizon cut so the band sits behind the B03 mountain; (b) `plains_sunset` (staged) or hide the band with B05 ridges;  (c) keep the misty HDRI + warm sun. **Delivered (P-A 11-29):** `HDStaging/hdri/aristea_wreck_2k.hdr` (CT, clean open-sea band; partly overcast, sun u 0.624 / el 47.4°, soft; rec. exposure 0.4, keep pitch ~38°), `waterkloof_farm_2k.hdr` (Savanna+Mbare, flat veld to distant hills, no trees/buildings; sun u 0.600 / el 37.8°, exposure 1.2, matchElevation on), `safari_sunset_2k.hdr` (VF optional, hazy bushveld; sun u 0.602 / el 4.0°, exposure 0.35, keep pitch ~15°); previews `HDStaging/hdri/previews/`, entries in `HDStaging/MANIFEST.json`, credits `HDStaging/CREDITS.txt` |
| **F7a** | B02 (A013, A014, A017) | Nov 29 ~19:00 | Generated banner textures: 2–3 fictional Sunscar sponsor panels for the START truss, "ZAMBEZI CIRCUIT" gantry banner, optional gate banner; 2048×512, sun-faded print | Plain Sunscar wordmark panels. **Delivered (P-A 11-29):** `HDStaging/campaign/banners_f7a/` sponsor_kweza_tyres, sponsor_dustline_motor_oil, sponsor_tsunga_energy, gantry_zambezi_circuit, gate_sunscar_paddock (all 2048×512, fictional) |
| **F8** | B01, B04, B05, B06, B09, B12, B14 | flake + flame noise before B01 (~17:30, or the builder generates them), the rest before the batch that uses each | Generated detail maps: 512 px flake normal (A003), flame noise (A004), rust-streak detail (A029), CBD facade/window atlas (A033), 4 clock faces (A038), jacaranda petal decal (A058), striped fabric (A082), 3–4 fictional graffiti decals (A083), 256 px grime gradient (A099) | The builder generates them in BuildScene `Tex()` style at ≥ 512 px. **Delivered (P-A 11-29):** `HDStaging/campaign/` flake_normal/, flame_noise/ (B01, `READY_B01.txt`), rust_streak/, cbd_facade_atlas/ (+emissive), clock_faces/ (4 + atlas), jacaranda_petals/, striped_fabric/ (3), graffiti_decals/ (4), grime_gradient/; usage notes in `HDStaging/campaign/CREDITS.txt` |
| **F2** | B03 (A023), B04 (A026) | Nov 29 ~21:10 | Two tileable water normal maps (1K, CC0, e.g. Poly Haven/ambientCG) + a foam mask | Generated scrolling noise normals. **Delivered (P-B 11-29), fallback used for the normals:** Poly Haven/ambientCG have no water normals, so `HDStaging/campaign/water_f2/water_normal_sea_1k.png` (A023, FFT wind-wave, tileable) and `water_normal_ripple_1k.png` (A026, river ripples) are generated (OpenGL, sRGB off; `_generators/f2_water.py`); foam: `foam_mask_acg_foam002_1k.png` (ambientCG Foam002, CC0) + `foam_mask_crest_1k.png` (generated, matches the sea normal); seam previews `water_f2/_preview_*.png`; credits `HDStaging/campaign/CREDITS.txt` |
| **F4** | B07 (A047, A048) | Nov 30 ~04:30 | CC-BY/CC0 door, sash-window and parapet/moulding meshes (or a modular facade kit) ≤ 1k tris each to dress `plaster_house` and a procedural terrace kit; optional CC0 cobblestone set for CtCobble | Procedural door/window insets (box + frame + glass) on the terrace kit. **Delivered (P-B 11-29):** `SketchfabStaging/campaign/prepped/` facade_door_worn_red (0.81×2.10 m, 556 tris), facade_door_double_blue (1.67×2.60, 824), facade_window_sash_white (1.11×1.75, 894, untextured + glass), facade_cornice_straight (1.14×0.55 m crown-moulding run along +X, 20 tris; tile for parapets); all CC-BY, pivot bottom-centre, fronts +Z; sources + `CREDITS.txt` + `previews/` in `SketchfabStaging/campaign/`; cobble: `HDStaging/campaign/cobble_paving150/` (ambientCG PavingStones150, CC0, 1K) |
| **F3** | B08 (A051–A053) | Nov 30 ~06:00 | A CC-BY African fan palm (Hyphaene/ilala, Borassus) or a second date-palm variant, ≤ 8k tris, alpha-clip fronds | Date palm only, with scale/lean/tint variety. **Delivered (P-B 11-29), second date-palm variant (no CC-BY Hyphaene/Borassus exists on Sketchfab):** `SketchfabStaging/campaign/prepped/tree_date_palm_tall.glb` (rodrigogelmi "Arabic Palmtree", CC-BY, 9 m, 1812 tris, fronds MASK 0.5, pivot trunk base); optional `tree_fan_palm_chamaerops.glb` (PlantCatalog Chamaerops humilis, N-African fan palm, CC-BY, 2.2 m, 7972 tris, MASK, tex 512); credits `SketchfabStaging/campaign/CREDITS.txt` |
| **F7b** | B13, B14 (A090–A092, A094, A095, A100, A101) | Nov 30 ~16:15 | Generated: 6–8 fictional billboard posters (sun-faded, weathered edge), 150/100/50 boards, MBARE MUSIKA banner, Zimbabwe flag texture (public-domain design), kombi route boards + signwriting, a fictional fuel brand panel, kiosk signs | Simpler flat-colour fictional art at the same sizes |
| **F6** | B15 (A112) | Nov 30 ~19:55 | A realistic CC-BY Honda Civic (or comparable compact) car model with a clean page (no RR3/NFS/Forza rip signs), ≤ 60k tris, prepped like Phase23 cars | Owner decision: relabel "retro" or drop the car (§6) |
| **F5** | B16 (A113, A114, A116) | Nov 30 ~21:25 | CC0 smoke/dust flipbook and spark textures (e.g. Kenney Particle Pack, CC0) | Generated 4×4 soft-noise flipbook |
| **F9** | B04 (A027, A030; with A010 if B02 has not closed it) | Nov 29 ~22:40 (start of B04) | Added by `docs/VICFALLS_SPEC.md` §3.8/§5.3: Poly Haven HDRI `syferfontein_18d_clear_puresky`, 2K, CC0 (clear deep-blue dry-season sky, sun at 18°, no ground band) to `HDStaging/hdri/` + credits line. Needed so the white plume and the rainbow have blue behind them | `kloofendal_38d_partly_cloudy_2k` (staged) with the light pitch at 20°, or keep `safari_sunset_2k` only if the sky above 20° is blue and spec shot S7 passes **Delivered (F9 11-29):** `HDStaging/hdri/syferfontein_18d_clear_puresky_2k.hdr` (CC0 verified, by Greg Zaal + Jarod Guest; sun u 0.5994 / az +35.8° / el 18.5°, peak agrees; sky above 20° cloudless deep blue `#83B0FF`–`#88B2FF`, horizon `#EEF9FF`; 0–10° band clean except one faint blurred edit smudge at u 0.287 (el −2…+4°, 112° left of the sun); lower hemisphere is mirrored sky, so terrain must cover below the horizon; exposure start 0.5); preview `HDStaging/hdri/previews/syferfontein_18d_clear_puresky_2k.png`, entry in `HDStaging/MANIFEST.json`, credits `HDStaging/CREDITS.txt` + `hdri/CREDITS.txt` |
| **F10** | B04 (A024, A025, A027, A030, A026) | Nov 29 ~22:40 (start of B04) | Added by `docs/VICFALLS_SPEC.md` §5.3: generated textures to `HDStaging/campaign/vicfalls_f10/`: waterfall streak sheets ×2 (512×1024, tileable in v, no slot gaps), mist puff sheet 2×2 (512), tileable fog-sheet noise (512), basalt seep-streak overlay (512×1024), spectral rainbow ramp (256×8, red outside), river foam streak (512) | The B04 builder generates them in `Tex()` at ≥ 512 px. **Delivered (F10 11-29):** `HDStaging/campaign/vicfalls_f10/` waterfall_streak_body_512x1024, waterfall_streak_ropes_512x1024 (RGBA, tileable u+v, body A ≥ 0.57 = no slot gaps), mist_puff_sheet_2x2_512, fog_sheet_noise_512 (L), basalt_seep_streak_512x1024 (RGBA), rainbow_spectral_ramp_256x8 (u 0 = inner violet, u 1 = outer red), river_foam_streak_512 (L, streaks along v); seam preview `_preview_tiling.png`; generator `_generators/f10_vicfalls.py`; credits/usage `HDStaging/campaign/CREDITS.txt` |

Suggested prep-agent runs: **P-A now** (F1 + F7a + F8), **P-B tonight** (F2 + F4 + F3), **P-C Nov 30 morning** (F7b + F6 + F5).

---

## 4. Reviewer gate (after every 2 batches)

Gates: **R1** after B01+B02, **R2** B03+B04, **R3** B05+B06, **R4** B07+B08, **R5** B09+B10, **R6** B11+B12, **R7** B13+B14,
**R8** B15+B16, **R9** B17+B18 + the full audit §9 checklist (all 65 shots, ~90 min). Reviewer brief: TECH_PLAN §6.4. The
reviewer is the one Unity agent while it runs. It does not edit code.

1. Check out the latest batch commit. Clean compile, 0 new console errors.
2. For every row of the two batches, take the planned shot **at 1920×1080** (HUD on for chase shots, off for hero/wide; `Verify.RaceShot` / `Verify.ShotCam`) as `Screenshots/RV_<Rn>_<shot>.png`. A builder `CMP_` shot may be reused only if it was taken after the final commit from the planned viewpoint.
3. Open every file. Rate each row 1–10 with the audit rubric ("Does this look great in a modern racing game at 1080p?").
4. **`DONE` only when the new score is ≥ 7 and the row cites the capture file.** Below 7 → back to `TODO` with a one-line reason in the Notes log; it goes into the next batch of the same track if one is still ahead (keeping it ≤ 12 items), otherwise into a rework batch RW1–RW4.
5. "Never" items (audit §9) seen in any shot fail the row they belong to, even if the rest scores ≥ 7.
6. **Regression check on the OK items (§1.2):** re-shoot their "Watch" shots for the touched areas. Any OK item below 7 is a **blocker**: the next batch does not start until a ≤ 30 min fix slot or a revert brings it back, and R-gate re-checks it.
7. Also a blocker: Race3Laps fails on a touched track, a new console error, or a **valid** perf p95 > 16.7 ms (invalid when `SunscarRun.app` is running: log it and re-measure at the next gate).
8. Update this file (status, new score, proof capture), commit, and add one log line: `Rn: x DONE, y back to TODO, z BLOCKED, regressions none/…, p95 per track`.

---

## 5. Mapping of the Night-2 steps (nothing done twice)

| Night-2 step | Where it lives now |
|---|---|
| N3 skylines + landmarks | **B03, B04, B05, B06** (+ the N3+ sky items A009–A012 and the VF gantry A014 in B02) |
| N3+ audit additions | Skies → B02; VF gantry → B02; Chapman's A021 + sea A023 → B03; Zambezi water A026, bridge A029, rainbow A030 → B04; clock tower, silo, cranes, Ferris wheel, kramat A037–A041 → B06 |
| N4 trees + houses (owner priority) | **B07** (CT), **B08** (VF), **B09** (Mbare), **B10** (Savanna), using the N1b staged models |
| N4 scatter + set dressing | **B11, B12, B13, B14** (Bo-Kaap up a slope + fynbos sit in B07, Savanna woodland in B10) |
| N4+ audit additions | VF tyre walls A015 → B02; boulders A022/A031/A036 → B03/B04/B05; Musika hall A080 + flats A078 → B12; billboards/boards/banner A090–A092, Rufaro A084, crowd A087/A088 → B13; VF palms A051–A053 → B08; kombi signwriting A095 → B14 |
| N5 polish | Diffuser/windscreen/paint/nitro → B01; Savanna road, barrier, gates, floating boulder → B02; FX + confetti GC → B16; garage, pre-race card, Cloud Save rider → B17; name tags/callout codes, app size, MSAA spikes, unused imports → B18. **D8 Drift mode** is not an audit item: only after the campaign if time remains |
| R-N1 (done 17:20, a60c630) | Rated tracks, not rows (means Mb 3.8 / Sv 3.3 / VF 3.6 / CT 3.8), so the audit row scores stand. Its follow-ups ride along: **FIX-N1b** (AC perf at 1920×1080) in B02, **FIX-N1a** (CT reset + buried props) in B03. R-N1 also tinted the Mbare ground (`Cfg.groundTint`): B11/B12 start from that |
| R-N2 review | Replaced by gates R1–R9 |
| R-N-final (was "by 07:30") | Replaced by **CK1** (Nov 30 ~08:30–09:15: Race3Laps ×4, reset test progress, macOS app build, Night 2 summary with before/after scores) and **R-FINAL** at the end of the campaign (same plus the 65-shot list). CK1 is after R4 on purpose so the morning build already has the CT + VF trees; if the owner needs a build by 07:30, run CK1 right after R3 (~04:50) instead |
| R-N-final+ (TrackShots, 65-shot checklist) | A131 in B18; the full checklist in R9 |

---

## 6. BLOCKED handling

A row is `BLOCKED` only when it cannot reach 7 without something the campaign does not have. The reviewer writes the reason in
the Notes log. Then, in this order:

1. **Procedural build.** Most gaps already have a procedural fallback in SAD §7 (tablecloth, ridges, cascades, fynbos, Bo-Kaap kit, roof kit, cranes). Queue it in the next rework slot.
2. **A clean stand-in** that scores ≥ 7 even if it is not species-exact (the N1b approach: stone pine for umbrella pine, tinted broadleaf for flamboyant, boar for warthog). Note it in the row.
3. **Commission note.** If 1 and 2 cannot reach 7, add the item to a "Commission list" at the bottom of this file (what, in-game size, tri budget, reference image in `ArtRefs/`, licence needed: CC BY or owned) for the owner to decide, and keep the best version in the game.
4. **Owner decisions** (for example A112 Civic: keep realistic, relabel retro, or drop) are asked once in the log and the row stays `BLOCKED` until answered; work continues on other rows.

**Never** use NC/ND, ripped or game-extracted assets, real brands or real-world trademarks, or third-party imagery (the
N1 Table Mountain satellite texture was removed for this reason), whatever the deadline.

---

## 7. Timeline (one Unity agent at a time; ~1.5 h per batch incl. checks; reviewer ~40 min)

R-N1 ended 17:20 (a60c630), so B01 starts ~17:30. Prep agents (no Unity) run in parallel. Times are CST.

| Slot | Start → end | Work |
|---|---|---|
| — | Nov 29 17:30 | R-N1 done (17:20); start P-A prep (F1, F7a, F8) in parallel with B01 |
| B01 | 17:30 → 19:00 | Cars + boost FX |
| B02 | 19:00 → 20:30 | Track quick fixes, all 4 tracks |
| R1 | 20:30 → 21:10 | Gate |
| PH1 | after R1 (~45–90 min, one Unity agent) | Handling + gauge: S0 gauge fix, S1 steering code (Legacy, no change), S2 GT3R GripLimited + VerifyPhysics, S3 all cars + AI regression (P001–P006; docs/PHYSICS_PLAN.md). Added 2026-11-29; the slot times below were not re-planned |
| B03 | 21:10 → 22:40 | CT mountain + coast (P-B prep: F2, F4, F3) |
| B04 | 22:40 → Nov 30 00:10 | VF falls + gorge |
| R2 | 00:10 → 00:50 | Gate |
| B05 | 00:50 → 02:20 | Mbare + Savanna skylines |
| B06 | 02:20 → 03:50 | CT waterfront landmarks |
| R3 | 03:50 → 04:30 | Gate |
| B07 | 04:30 → 06:00 | CT trees + Bo-Kaap |
| B08 | 06:00 → 07:30 | VF trees + buildings |
| R4 | 07:30 → 08:10 | Gate |
| CK1 | 08:10 → 08:55 | Morning checkpoint build for the owner (P-C prep: F7b, F6, F5) |
| B09 | 08:55 → 10:25 | Mbare trees + houses |
| B10 | 10:25 → 11:55 | Savanna trees + perf on all 4 |
| R5 | 11:55 → 12:35 | Gate (all four N4 tracks done) |
| B11 | 12:35 → 14:05 | Ground + surfaces, all 4 |
| B12 | 14:05 → 15:35 | Mbare roofscape + market |
| R6 | 15:35 → 16:15 | Gate |
| B13 | 16:15 → 17:45 | Mbare stadium, crowd, signage |
| B14 | 17:45 → 19:15 | Mbare vehicles + roadside |
| R7 | 19:15 → 19:55 | Gate |
| B15 | 19:55 → 21:25 | Car roster |
| B16 | 21:25 → 22:55 | Car FX |
| R8 | 22:55 → 23:35 | Gate |
| B17 | 23:35 → Dec 1 01:05 | Garage + menu/UI |
| B18 | 01:05 → 02:35 | Final sweep + TrackShots |
| R9 | 02:35 → 04:05 | Gate + full 65-shot checklist |
| RW1–RW4 | 04:05 → ~11:25 | Rework of rows sent back to `TODO` (assumes ~25 % first-pass fails ≈ 30 rows in 4 batches + 2 gates) |
| R-FINAL | ~11:25 → ~12:40 | Full regression on 4 tracks, reset progress, macOS build, campaign summary at the top of OVERNIGHT_LOG |

**Estimated finish: Dec 1 ~12:40 CST** (best case ~05:25 Dec 1 with no rework). Slack to the Dec 1 23:59 hard stop is
~11 h (≈ 7 more batch slots) for overruns: B02, B04 and B12 are the batches most likely to run long. If the campaign falls
more than 2 slots behind, the order of what slips is: B18 riders → A126/A129/A130 (impact 1) → low-impact Mbare roadside
rows; impact ≥ 4 rows never slip.

---

## 8. Notes log (reviewers and builders append here)

- 2026-11-29 17:30 — Tracker created. All 131 rows `TODO`. Baseline scores are the audit's (17:00); R-N1 (17:20) re-rated tracks only, so they stand. FIX-N1a → B03 rider, FIX-N1b → B02 rider.

### Orchestrator notes for R1 (owner viewed B01 captures, 18:3x)
- CMP_B01_A002_garage.png: the GT3 R side window still reads pale/frosted in the garage — A002 must be judged on the garage view too.
- Key-hint bar in the garage shows a blank "Q" keycap (no label) — add as a new row (A132, UI) if not already covered; must be fixed before the final.
- Credits counter shows CR 139,250 from test runs — R-final/campaign final must reset local progress (and the cloud slot merge issue).
- Owner (18:4x): "Victoria Falls doesn't look like Victoria Falls" → B04 (and later VF batches) must follow docs/VICFALLS_SPEC.md (being written by a Fable art-direction agent): face-on ~1.7 km curtain across a narrow gorge, Mosi-oa-Tunya spray column, rainbows, zigzag Batoka gorges, the 1905 steel-arch bridge, rainforest on the spray side. R2 must capture the spec's signature shots and judge "would a Zimbabwean who has been there recognise it".

- VF spec delivered (docs/VICFALLS_SPEC.md): B04 is split into **B04a** (rim at track level, ragged cliff edge + see-through barrier, chasm closed + mist-filled, 950 m curtain in real section order with Devil's Cataract at the hairpin, green-gold lip, Zambezi + palm islands behind) and **B04b** (400 m 'smoke' plume, one physically placed 42° rainbow, silver-grey truss arch bridge, gorge bending out of sight). New fetch rows F9 (clear-sky HDRI) + F10 (generated textures) in §3 — deliver before B04a. Decisions §5.5 made by the orchestrator.

- 2026-11-29 — **WL1 wildlife planned and staged** (prep agent, no Unity): docs/WILDLIFE_PLAN.md, §1.5 rows W001–W010, batch WL1 after B04. Two things the owner should see first: (1) the 4 Phase 3 animals in the build look like game/store extractions and should be removed (W001, decision D1); (2) no clean baboon, warthog, zebra, lion, wildebeest, antelope or crocodile exists as CC0/CC-BY, so "baboons on the bridge" and the Savanna pride are blocked on a purchase or commission (W009/W010, decision D2). Ready now: elephants crossing above the falls, fish eagle over the gorge, buffalo, giraffe, hippos, ostriches, vultures/hornbills as code-built silhouettes.
- 2026-11-29 20:20 — B02 builder: A007–A017 READY-FOR-REVIEW (self 7/6/7/6/7/7/7/7/6/6/7). Perf p95 at 1080p looks environmentally degraded (Sv 28 ms at B01's 2.0 M tris): R1 must re-measure (FIX-N1b still open). Hud/Cameras/MenuFlow not re-run by B02.

### R1 gate (2026-11-29 ~20:00 CST, reviewer) — B01 + B02
**11 of 17 DONE** (A001 8, A002 7, A006 7, A007 7, A009 7, A011 7, A012 7, A013 7, A014 7, A016 7, A017 7) + new row **A132 DONE** (7) · **6 back to TODO** · 0 BLOCKED. Captures: `Screenshots/RV_R1_*.png` (31 files, all opened at 1920×1080).

Back to TODO (one line each, new batch in the row):
- **A003** paint 6 → B15: sunlit faces are still a flat pastel mint with no highlight or flake (`RV_R1_CAR-01_rear_diffuser.png`); only the shaded side and the garage read as clear coat.
- **A004** nitro 6 → B16: two short overlapping orange cones, no blue-white core or glow visible from the chase cam (`RV_R1_FX-01_nitro_chase.png`).
- **A005** cockpit 5 → B15: the dash is still a pale grey blurred slab and the wheel/display is a black block (`RV_R1_A005_cockpit.png`).
- **A008** Savanna barrier 6 → B11: flat colour blocks on the left, a grey/maroon wall with a visible tiling pattern on the right; no sponsor scheme, still toy-like (`RV_R1_SV-01_chase.png`).
- **A010** VF sky 5 → B04a (with the F9 clear-sky HDRI): safari_sunset shows its bare near-field trees at giant scale above the scenery = a "Never" item (`RV_R1_VF-06_chase_b.png`, `RV_R1_VF-08_wide.png`); away from the sun the sky is a dull blue-grey and the scene is underlit.
- **A015** VF tyre walls 5 → B11: from the chase cam the stacks read as a dark striped ribbon, not as tyres; no shadows, no red/white top band (`RV_R1_VF-06_chase_a.png`).

R1 fixes (≤ 20 lines, in the R1 commit):
- **A132 (new row, DONE):** garage hint bar now reads `Q PREV TAB · E NEXT TAB` (was a Q keycap with an empty label next to `E CATEGORY`). `MainMenu.cs`, 1 line.
- **Start light pods:** `StartGantryRig` hung the 5 pods at 70 % of the truss height in front of it, so they floated as loose cubes on Savanna and covered the START / ATLANTIC CIRCUIT text on Mbare and Cape Town. Now they hang directly under the sign (`BuildScene.cs`, 2 lines). Savanna, Mbare and Cape Town rebuilt; Victoria Falls gets it at its next rebuild (B04a) — its pods already sat under the banner.

Orchestrator notes, answered:
- Garage side window: dark-clear in three garage captures (fresh Play start, and after track loads). The pale quarter window of `CMP_B01_A002_garage.png` did not reproduce, so A002 is DONE on the Editor evidence; B17 should look at it once in the built app. At grazing angles in low sun the quarter window mirrors the sky (`RV_R1_VF-06_tyres_close2.png`), which is plausible for glass.
- Credits now read CR 155,250 (test runs keep adding): reset stays with R-final.

Regression check (§1.2 items touched by B01/B02): C1 body 8 (`RV_R1_MB-02_CAR-01_front34.png`), E22 jersey barrier 7, T4 kerbs 7 (`RV_R1_MB-04_matapi_chase.png`, `RV_R1_SV-01_chase.png`); menu/garage UI (U2, U3, U9, U10, G4) and race HUD (U4, U5) unchanged. **No regressions.**

Seen, not in any row yet (for the batch that owns the area):
- Mbare: a pale rectangular patch lies on the road after the grid (`RV_R1_MB-03_musika_chase.png`) → B11 (asphalt variation).
- Savanna: the start line is drawn as a thin purple stripe (`RV_R1_SKY-02_savanna.png`) → B11.
- Savanna: drift dust shows as orange smudges on the tar (`RV_R1_SV-06_chase.png`) → already A113-range in B16.

Tests (Editor, after the three rebuilds): MenuFlow PASS (fresh Play start from MainMenu), Hud PASS, Cameras PASS (Mbare), Race3Laps Mbare [420,2,3] PASS P4 261.9 s 0 resets, Savanna [400,2,4] PASS P3 132.5 s, Cape Town [400,2,3] PASS P5 339.4 s (run twice, same result); Victoria Falls not rebuilt, not re-run. Console: 0 game errors (2 Pipeline transport errors from a CLI timeout of mine at 01:22Z).

Perf: the gate started on battery (invalid), the Mac went onto AC at about 19:58 CST, so PerfRace was measured then (1920×1080, `SunscarRun.app` not running): **p95 Mbare 10.9 ms, Savanna 9.2 ms, Victoria Falls 8.2 ms, Cape Town 20.6 / 11.5 / 13.4 ms** (three runs; the first was 300 frames straight after plugging in, the other two 600 frames; max 31–33 ms each = the known Cape Town spikes, B18 rider). All four are under 16.7 ms on the repeat runs, so B02's 26–41 ms figures were environmental. "pass": false in the JSON is only the old tris > 1.5 M budget. Not a blocker; R2 re-measures Cape Town after B03.

### PH1 builder (2026-11-29 ~20:52 CST) — handling + gauge, READY-FOR-REVIEW
- **S0 gauge** (2f46109): `GaugeNeedle` in CircularGauge. GaugeSweep / GaugeInRace PASS; Verify.Hud PASS.
- **S1 code** (10baab0): `SteeringModel` (OSDS MIT port) behind `VehicleConfig.steerModel`; with Legacy the regression was identical (Launch 3.22/11.86 s, Brake100 33.1 m, LockRadius60 17.24 m, Slalom, Skidpad 1.268 g).
- **S2 GT3 R** (7d644a6) and **S3 all 6 cars** (this commit): GripLimited with assistG 1.15, surplus 3.5° (SlipCalib), key rate 140→30 °/s, stabYawGain 14, handbrakeStabiliserScale 0.15. VerifyPhysics.All PASS (Legacy → GripLimited): StepSteer60 overshoot 32 %→0.4 %, t90 0.25→0.43–0.44 s (limit 0.45, thin margin); StepSteer120 overshoot 92 %→14 %, β 13.2→5.7°; TurnRadius 30/60/120 = 6.2 m / 17.26 m / 62 m at 1.78 g; SlalomSine β 35°→5.6°; DriftRecover spin → peak 18°, recovery 0.4 s, opposite-lock swing 0.44; Robust (0.5 s hitch mid-corner, shifts, reset, reverse, pose jumps) PASS.
- **Test changes (reviewer, please check):** TurnRadius fast runs now last 4 s and are sampled from 1.5 s, because the 6 s run left the 200 m pad at 1.8 g and the off-pad slide (β 15–18°) polluted the fit; the 120 km/h band is now 0.95–1.95 g instead of 1.35 (1.35 assumed the 92 km/h skidpad g, and downforce gives 1.78 g at β 5.7°). New check: `VerifyPhysics.Robust`. VerifyPhysics has to be combined with Verify.cs before `script run` (see its header).
- **AI / regression:** Race3Laps Mbare P3 260.7 s, AI median 85.29 (was 84.7, +0.7 %); Savanna P3 132.6 s, 42.99; VF 296.4 s, 96.58 (+0.6 %); CT 338.0 s, 110.37. All 4 tracks had 0 resets and worstDrop ≤ 0.0002 m. AI calibration unchanged. Launch, Brake100, RideHeight, Hud, Cameras, VerifyControls (SteerCurve, AssistPresets, InputMap), VerifyFeel.Rewind and MenuFlow (fresh start) PASS. Console 0 new errors (cursor 869→874).
- **Perf INVALID:** PerfRace Mbare p95 45.2 ms on AC, but CGPDFService was using 95 % CPU (another process); re-measure at the reviewer gate.
- **Not done:** P005 (camera yaw lag, optional S4, needs an owner A/B), P007 (per-car identity: all 6 cars still share the numbers). The owner has not done a drive test yet.

### B03 builder (2026-11-29 20:53 → 22:10 CST) — Cape Town landmarks, READY-FOR-REVIEW (A018–A023)
- **What was built** (all inside `BuildScene.CapeTown`, 1 rebuild ≈ 55 s): the massif is 4 sculpted heightfield meshes from height functions (`CtTmH`, `CtDpH`, `CtLhH`, `CtShH`; Table Mountain 32.5k verts on a grid that follows the wandering rim, so the buttresses are real geometry) with a new world-space shader `Sunscar/BackdropRock` (bedding, joints, Graafwater band, fynbos by slope and height, sun shadow + AO baked per vertex from the height function because the massif is beyond the shadow distance, scene fog at 78 % + a foot haze). The tablecloth is one mesh of 4 draped shells with `Sunscar/Tablecloth` (scrolling noise erosion, tongues of different length). The sea is `Sunscar/Water` (F2 maps imported to `Art/Textures/Water`). Chapman's is one sculpted, flat-shaded rock strip with the `dark_rock` PBR set. Boulders are `boulder_*` models with granite-tinted material copies. Layout as seen from the waterfront: Devil's Peak left (east), Table Mountain centre, Lion's Head then Signal Hill right (west) — `CMP_B03_A020_wide.png`.
- **Deviations from the planned upgrade path:** (1) the N1 `landmark_table_mountain.glb` was **not** imported: its 140 m grid has no cliff bands and its tile has skirt walls; the SAD §3.4 procedural fallback gives the cliff tiers. (2) N1 `rock_desert_cliff6` / `rock_cliff_lowpoly` were not imported either (the sculpted strip covers A021; E11 `rockcliff` is still unplaced). (3) Devil's Peak moved from `tm + (1850, 150)` to `tm + (1720, 500)`: at the old spot it was 77 % fogged. (4) Cape Town sky exposure 1.3 → 0.95 (R1 asked B03 to re-solve it: the sunward half was blown white). **A012 (DONE) is touched by this: please re-check `SKY-04`.** (5) Removed, with their assets: `CtPrism` backdrop pieces, the 39 sphere puffs, 83 cliff slabs, 60 sphere boulders, 7 unused materials.
- **For B04:** `BuildScene.WaterMat(name, deep, shallow, horizon)` returns the shared water material; for the Zambezi set `_ShoreMode` 1 and write the bank distance (m) into `uv2.x`, flow with `_FlowA` / `_FlowB` (m/s, xz). Shader defaults are copied into the material when it is created, so a default changed in the `.shader` needs a rebuild to show.
- **Self-scores:** A018 7 · A019 7 · A020 7 · A021 7 · A022 7 · A023 7 (weak points are written in each row). Captures: 15 files `Screenshots/CMP_B03_*.png` (1920×1080; wide = `Verify.ShotCam`, chase = `Verify.RaceShot(d)` with d 1500 hairpin approach, 1150 switchbacks, 2150 and 2450 cliff road).
- **Tests (Editor, final scene):** new `Verify.CtLandmarks` PASS (4 massif meshes, tablecloth sheet, water shader on both sea quads, cliff strip, 0 other backdrop renderers). Race3Laps Cape Town ×2 PASS: P4 337.8 s and P6 340.0 s, **0 resets**, worstDrop 0, AI median 110.25 / 110.16 (PH1: 110.37). Mbare PASS P3 261.0 s, 0 resets, AI median 85.17. Hud PASS (Cape Town). MenuFlow PASS (fresh Play start from MainMenu). Build keep-out assertion PASSED (0 violations). Console: 0 new errors (cursor 875 → 904). The races and Hud ran on the build before the last one; the last rebuild only dropped 7 unused materials and their code, then CtLandmarks, perf and MenuFlow ran on it.
- **Perf (AC power, `SunscarRun.app` not running, 1920×1080, 600 frames ×3):** Cape Town p95 **13.3 / 11.9 / 13.8 ms** (R1: 20.6 / 11.5 / 13.4), mean 8.4 / 8.2 / 9.2, max 30.1–30.6 (the known spikes, B18). Not worse. Tris mean 2.83 M (the old > 1.5 M budget flag still says "pass": false).
- **Not done / left for later:** FIX-N1a rider needed nothing (PH1 already measured 0 resets, worstDrop ≤ 0.0002 m; same here). Fynbos tufts on the cliff ledges and the rockfall half-tunnel (SAD §3.4) are not built. No foam ring round boats and boulders (the water shader is opaque and does not read depth). Victoria Falls, Savanna and Mbare were not rebuilt. `SunscarRun.app` was not rebuilt.

- Orchestrator note (22:1x, from CMP_B03_A020_chase.png): nearby Cape Town stone-pine leaves render noisy/shredded (alpha-cutout mip/AA issue) → check in R2 and fix in B07 (alpha-to-coverage or mip bias / proper cutout threshold); toy Ferris wheel + coloured block houses still visible → B06/B07.

### B04a builder (2026-11-29 22:06 → 23:20 CST) — Victoria Falls, the place (A024–A028 part + A010)
- **What was built** (all inside `BuildScene.VicFalls`, 1 rebuild ≈ 45–120 s): VICFALLS_SPEC §5.1 steps a1–a8. Lip at track level; ragged west rim from `VfRimX(z)` (spec control points, never closer than 2.5 m to the final barrier face); First Gorge closed at both ends; sculpted basalt cliffs; the curtain in real section order on the new `Sunscar/Falls` shader (`Assets/SunscarRun/Shaders/Falls.shader`, F10 textures imported to `Art/Textures/Water`); the Zambezi with islands behind the lip on `Sunscar/Water`; gorge fog fill; see-through rim rail; F9 clear-sky HDRI. New check `Verify.VfFalls` PASS.
- **Track untouched:** centreline, widths, wall offsets and every collider ribbon are as before (overlap PASSED, same 10 checkpoints). In the windows the stone wall's renderer is off and a kerb + 2-rail steel fence (no collider) is drawn over the same ribbon.
- **Self-scores:** A010 7 · A024 6 · A025 6 · A026 7 · A028 6 · A027 5 (part; stays IN-PROGRESS for B04b). **Honest read against `ArtRefs/vicfalls`:** the relationship is now right (you look across and down, the river and palm islands stand behind the lip, the sky is blue) and the aerial reads as the map; the curtain and rock are still CG-soft, so S3 is borderline until the plume, rainbow (B04b) and real trees (B08) land.
- **For B04b (nothing is blocked):** plume / spray wall / drift = replace `Mist("Spray Column")` and `Mist("Rim Drift")` in `VfFalls` (budget left: 90 of 300 if both go); rainbow: the hoop is deleted, the F10 ramp is staged, mask box per spec §3.6; bridge: `VfDress` bridge block untouched (still the old arch + alpha-clip rail); zigzag: the rim path in `VicFalls` (`PA(...)` groups 2–4) is where Leg A ends at x 380, `VfInGorge` needs the Leg B polygon; boulders (A031): the 25 rim ellipsoids on the First Gorge are removed, 15 remain on the Leg A rims.
- **Seen, not in a row:** 18 `palm_coconut` models are still scattered in the rainforest (spec: no coconut palms) → B08 (A051–A053). Rainforest trees on the inland side are still lollipops → B08. The bridge railing blocks much of the view of Horseshoe Falls from the chase camera (`CMP_B04a_S5.png`) → B04b (A029).
- **Tests (Editor, final scene):** Race3Laps Victoria Falls ×2 PASS: P3 296.0 s and P4 297.4 s, **0 resets** both, worstDrop ≤ 0.0002 m, AI median flying lap 96.37 / 96.40 s (PH1 96.58, −0.2 %). Mbare PASS: P4 262.2 s, 0 resets, AI median 84.90 s (PH1 85.29). Hud PASS. MenuFlow PASS (fresh Play start from MainMenu). Build: overlap, gorge (polygon) and keep-out assertions PASSED, SceneryV2 corridor check 0 intrusions. Console: 0 new errors (error count 284 before and after; cursor 904 → 922).
- **Perf (AC power, `SunscarRun.app` not running, 1920×1080, 600 frames ×3):** Victoria Falls p95 **9.4 / 9.5 / 10.3 ms**, mean 7.8 / 8.0 / 8.5, max 11.2–14.6 in a fresh Play session; tris mean 4.58 M (the old > 1.5 M budget flag still says "pass": false). The same check run straight after a 3-lap Race3Laps (time scale 2) + Hud in one session gave p95 18.6 / 15.2 / 18.3 ms, mean 11.4–11.8: **the reviewer should re-measure**; switching the falls, fog, particles and island trees off in Play mode did not lower the frame time, so the new geometry is not the cost (R1: p95 8.2 ms).
- **Not done / left:** seep-streak overlay (F10 staged), gorge wall vertex fade (URP Lit ignores vertex colour: the fog sheets do this job), viewpoints at the clumps, audio line extension to z +490 (spec §3.10, B18). `SunscarRun.app` was not rebuilt. `AgentScripts/Staging/SceneryV2` copies do not have the new `rimMul` hook (BuildScene.cs is the build path).
