# Sunscar Run: asset inventory and quality audit

Written 2026-11-29 (~17:00 CST) during Night 2 for the overnight scenery plan. Research only: no Unity, no edits under
`Assets/`, no git. Sources: the files under `Assets/SunscarRun/Art/**` and `Assets/Models/**`, `docs/CREDITS.md`,
`AgentScripts/BuildScene.cs` (7,872 lines, read for the primitive recipes), the build counts in `docs/OVERNIGHT_LOG.md`,
and **the captures themselves** (opened and looked at, newest first: `N2_*` 16:06–16:35, `RF_*`, `HD_*`, `D7_*`, `D5_*`,
`D4_*`, `P23_*`, `SCENERY_*`, `UI_*`, `T18_*`, `T17_*`, `T16_*`, `T13_*`, `T12b_*`, `CARS_*`).

**The question for every row:** "Does this look great in a modern racing game at 1080p?" The score is 1–10. 7 means it
holds up in a chase-cam frame and nobody would point at it, and 9–10 means it would pass in a Forza Horizon or GRID frame.
Each score cites the capture it is based on. "(no capture)" means nothing in `Screenshots/` shows the item clearly, so the
score is a code-based estimate and the item goes on the final capture checklist.

**Do not duplicate.** Upgrade paths refer to `docs/SCENERY_ART_DIRECTION.md` (SAD §n) and `docs/NIGHT2_BACKLOG.md` (N2–N5)
where those already cover the item. **N1b** (realistic trees and houses, `SketchfabStaging/realism/`, section
"## N1b realism assets" in SAD, still running at the time of writing and empty) owns the tree and house *models*. This audit
only says which rows N1b must replace and what "done" looks like. It does not name its own tree or house downloads.

Effort: S ≤ 1 h, M = 1–4 h, L > 4 h. Impact: 1–5 (5 = changes how the whole track reads). Step: N3 skylines and
landmarks, N4 trees, houses and scatter, N5 polish.

---

## 0. Summary

- **Inventoried: 158 rows.** That is 15 car and car-material rows, 40 imported scenery model rows (some group a pack),
  20 texture, HDRI and material rows (4 HDRIs, 10 PBR sets, 52 procedural `Tex()` textures and about 420 generated
  `.mat` files counted as families), 54 primitive-built scenery families, 11 VFX rows, 14 UI rows and 4 garage-scene
  rows. 147 are rated; 11 are unused imports or cross-references.
- **Rated below 7: 131 of 147 (89 %).** Only 16 score 7 or more: the GT3 R body, the baobab, the jersey barrier, the ZESA
  pole, the Mbare asphalt, the kerbs, the wall logo and 9 UI items. Every primitive-built family scores 6 or less, and only
  the Zambezi Bridge, the ZESA wires and the tyre-stack tops reach 6.
- **The 10 worst** (score, capture):
  1. Cape Town Table Mountain box with a maroon band, 1 (`N2_capetown_a`, `T17_waterfront`)
  2. Cape Town tablecloth of 39 sphere puffs, 1 (`N2_capetown_a`)
  3. Victoria Falls lollipop woodland (745 mopane + 225 broadleaf, sphere crowns on sticks), 2 (`N2_vicfalls_a/b/c`)
  4. Cape Town primitive umbrella pines (199 flat discs on sticks, the owner's "lollipops"), 2 (`N2_capetown_b/c`)
  5. Cape Town Bo-Kaap: 45 box terraces plus the 8 saturated kit blocks (the owner's "coloured blocks"), 2 (`N2_capetown_a`, `P23_capetown_bokaap`)
  6. Mbare floating blue boulder by the grid, 2 (`HD_car_closeup`)
  7. Cape Town pyramid peaks (Devil's Peak, Lion's Head, Signal Hill), 2 (`N2_capetown_a`, `T17_waterfront`)
  8. Victoria Falls box gorge walls, 2 (`T16_bridge`)
  9. Cape Town Chapman's rock face (83 flat slabs), 2 (`N2_capetown_c`)
  10. Mbare kopje of sphere boulders, 2 (`HD_car_closeup`, `N2_mbare_a`)
- **New findings not in SAD or the backlog** (details in §8):
  - The player GT3 R has a **bright purple rear diffuser** in every chase capture.
  - **The Cape Town HDRI shows near-field cliffs and trees** that sit behind the track at giant scale and with no parallax.
  - **The Kloofendal HDRI shows a European tree line and buildings** on the Savanna horizon.
  - The **Savanna road is flat saturated red** with no visible texture.
  - The **Victoria Falls start gantry** is grey boxes with floating text.
  - **Checkpoint gates on every track are cylinder-and-box planks.**
  - The **Victoria Falls tyre walls are a flat tyre texture on a wall**.
  - **Nitro flames are blobs**.
  - The **menu car's windscreen looks frosted white**.
  - **Cockpit interior** surfaces are grey and untextured.
  - The **menu track preview images** will show the old primitives until they are re-shot.

---

## 1. Cars and car materials

| # | Asset | Source / licence | Score | Evidence | Verdict |
|---|---|---|---|---|---|
| C1 | Player Porsche 911 GT3 R (`player_porsche_911_gt3r.glb`) | MattDoesBlender, CC BY | 7 | `HD_car_closeup` | Good up close: crisp body, real wheels, decals. Brand decals ("PORSCHE MOTORSPORT") are still visible (trademark, see ASSET_LIST) |
| C2 | Player car **rear diffuser** | same | **3** | `N2_mbare_b`, `N2_savanna_b`, `N2_vicfalls_b`, `N2_capetown_b`, `RF_mbare_grid`, `D7_callout` | Saturated purple in every chase frame. It reads as a wrong material or paint slot. It is the most-seen pixel group in the game after the road |
| C3 | Player paint (CarPaint.solid, 8 swatches) | generated | 6 | `HD_car_closeup`, `HD_garage`, `N2_*_b` | Glossy in the garage, but **flat and chalky in race light** (teal reads like matte plastic in `N2_mbare_c`). No flakes, no clear-coat variation |
| C4 | AI BMW M4 GT3 | MattDoesBlender, CC BY | 6 | `D7_callout` (distant), `CARS_pack` | Fine at a distance. No close capture |
| C5 | AI Porsche 930 Turbo | Lexyc16, CC BY | 6 | (no clear capture) | — |
| C6 | AI Nissan R34 GT-R | Lexyc16, CC BY | 6 | `CARS_pack` | Reads as a car. Dark, with low specular |
| C7 | AI BMW E36 M3 | TinoD2, CC BY | 6 | `D7_callout` (red, distant) | — |
| C8 | AI Koenigsegg One:1 | OneSteven, CC BY | 6 | `HD_car_closeup` (background) | Livery OK. The body looks slightly lit from inside at the grid |
| C9 | Garage Bugatti Chiron | ALIEEEN, CC BY | 6 | `D4_blur_200kmh` | Dark blue reads well. Logo removed |
| C10 | Garage Honda Civic EK9 ("low poly and stylized") | marksform, CC BY | 4 | `P23_garage_newcar` | **A style mismatch:** a stylized low-poly car in a roster of realistic models |
| C11 | Porsche 992 GT3 R (alternative, not used) | MattDoesBlender, **CC BY-NC-SA** | n/a | — | Not commercial-safe. Keep it out of builds |
| C12 | Car glass (`Resources/CarGlass.mat`) | generated | 4 | `UI_mainmenu` (frosted white windscreen); FIXRD_glass_* | The menu car's windscreen reads as frosted or snow-covered. In race it is OK (`HD_car_closeup`) |
| C13 | Cockpit interior (player GT3 R) | model | 4 | `UI_hud_cockpit` | A grey untextured dash, a low-res mirror and no gauges. Fine for an optional view, weak if shown in marketing |
| C14 | Ghost car material | `CameraFeel.EnsureGhostMaterial` | 6 | `D5_ghost` | A readable translucent green, but noisy over the road |
| C15 | Kombi / traffic liveries (white plus palette) | generated | 5 | `T12b_kombirank`, `P23_mbare_terminus` | Flat colours with no grime, no signwriting and no route boards |

## 2. Imported scenery models (Assets/SunscarRun/Art/Environment)

| # | Asset (key) | Source / licence | Where | Score | Evidence | Verdict |
|---|---|---|---|---|---|---|
| E1 | `tree_jacaranda` (static + LOD1) | RokoSama, CC BY | Mbare ×25 | 6 | `N2_mbare_b`, `SCENERY_mbare_tuckshops`, `D5_ghost` | The best tree in the game. The purple reads right, but the crowns are thin and sparse and there is no blossom carpet under the models |
| E2 | `tree_acacia` | evolveduk, CC BY | Savanna ×79, VF ×8 | 6 | `N2_savanna_a/c`, `D4_blur_200kmh` | A good silhouette. It is single and evenly spaced, with the primitive LOD1 swapping in at range (see P1) |
| E3 | `tree_baobab_a/b` | PlantCatalog, CC BY | Savanna ×8, VF ×2 | 7 | `P23_savanna_baobab`, `N2_savanna_a` | Good. Note it is a bottle-shaped baobab (closer to *A. madagascariensis*) |
| E4 | `tree_candelabra` | PlantCatalog, CC BY | Savanna ×10 | 6 | `N2_savanna_b` (small) | OK |
| E5 | `tree_coconut_palm` | evolveduk, CC BY | VF ×40 | 4 | `HD_vicfalls`, `T18_falls_after_wide` | Thin plank fronds, low poly, and wrong for the Zambezi (coconut palms do not grow there; real palms are ilala/date palms) |
| E6 | `tree_date_palm` | PlantCatalog, CC BY | VF | 5 | `HD_vicfalls` | OK shape, but mixed with E5 and the primitive palms |
| E7 | `tree_umbrella_pine` | rhcreations, CC BY | CT ×30 | **3** | `N2_capetown_b` | **Crowns render as speckled grey-white noise**, which looks like an alpha or mip problem on the leaf cards (the same class as the black grass). Part of the owner's complaint |
| E8 | `veg_bush_pack` (8 variants) | lolipop_1707, CC BY | Savanna ×150, Mbare scatter | 5 | `N2_savanna_b/c`, `P23_mbare_terminus` | Small, sparse and the same few meshes everywhere |
| E9 | `rock_lowpoly_rocks` / `rock_stylized_rocks` (boulder_03…09) | norgeotloic / polyone, CC BY | Savanna kopjes ×117, Mbare kopje | 4 | `N2_savanna_b` (grey slab), `P23_savanna_baobab` (black monolith) | Stylized low-poly rock in a PBR scene: flat grey, no granite texture, wrong value |
| E10 | Mbare grid boulder (one of E9) | — | Mbare S/F | **2** | `HD_car_closeup`, `P23_mbare_terminus` (left edge) | **Floats in mid-air and is tinted blue.** Already in N5 ("Mbare floating boulder") |
| E11 | `rock_cliff` | bumstrum, CC BY | not placed | n/a | — | Not placed |
| E12 | `veg_dry_grass`, `veg_grass_pack` | Pixel-bit, juhyt80, CC BY | not placed (render black) | n/a | — | The fix is staged (SAD "N1 asset prep results"): swap in the `_fixed.glb` files |
| E13 | `township_modules` (Modular Slums) | alexferrart3D, CC BY | Mbare ×12 pairs + 2 shops | 4 | `N2_mbare_a` (distant), `SCENERY_mbare_tuckshops` | They read as low boxes from the track. Owner: "houses look like coloured blocks" |
| E14 | `building_kiosk_90s` / `building_rusty_kiosk` | Vagabondare / randombug, CC BY | Mbare ×2, CT ×2 | 5 | (no clear capture) | — |
| E15 | `building_double_brick_block`, `building_jade_block` (flats) | novusod, CC BY | Mbare ×24 | 5 | `N2_mbare_c` | Real windows and cornices, but **untextured pastel primer** (no brick, no grime, no balcony clutter, no laundry) and European neoclassical, not 1950s Harare council flats |
| E16 | `building_urban_city_pack` (CBD towers) | moldydoldy, CC BY | Mbare ×26 | **3** | `N2_mbare_a/b`, `SCENERY_mbare_tuckshops`, `T12b_kombirank` | Flat beige boxes in the haze, with no windows visible and no rooftop kit |
| E17 | `building_gas_station` | Elbolilloduro, CC BY | Mbare ×1 | 5 | `P23_mbare_robots` | OK form, but neon pink and cyan stripes, which read as American |
| E18 | `building_troyes_market_hall` | Lost_Gecko, CC BY | Mbare (Musika hall) | 4 | (no clear capture) | A French timber hall stands in for Mbare Musika (real: a concrete and steel shed) |
| E19 | `race_stadium_seats` + LOD1 | ahmagh2e, CC BY | Mbare grandstand + Rufaro | 6 | `D7_callout` | A convincing stand. The crowd in it is the weak part (E27) |
| E20 | `race_stadium_light` | thundermind, CC BY | Mbare ×6 | 6 | `D7_callout`, `RF_mbare_grid` | OK |
| E21 | `race_starting_line` (START truss) | Yanez-Designs, CC BY | Mbare | 6 | `RF_mbare_grid` | OK. Its ad panels are plain colour, so it needs Sunscar sponsor art |
| E22 | `road_concrete_barrier` (jersey) | l0wpoly, CC BY | Mbare ×660 | 7 | `HD_car_closeup`, `D7_callout` | Good, with a worn red and white texture |
| E23 | `race_tire_stack` | mira9, CC BY | Mbare ×226 | 6 | (no clear capture) | — |
| E24 | `prop_chainlink_fence`, `prop_urban_fence` (Durawall and catch fence) | TampaJoey, CC BY | Mbare ×378 / ×222 | 6 | `N2_mbare_c`, `P23_mbare_robots` | The Durawall with graffiti looks real. The panels repeat identically |
| E25 | `road_utility_pole` (ZESA) | TomasKiniulis, CC BY | Mbare ×18 | 7 | `N2_mbare_c`, `P23_mbare_robots` | Good, with wires |
| E26 | `road_traffic_lights` / `road_traffic_sign` | whisper.alt / jacky15621419, CC BY | Mbare ×5 / ×2 | 6 | `N2_mbare_a` | OK |
| E27 | `people_low_detail_crowd` (bright) | shahriyarshahrabi, CC BY | Mbare 16 blocks | 4 | `D7_callout` | Dark mannequin rows baked mid-stride, with no colour variety and no flags or arms |
| E28 | `people_casamance_pair`, `people_lowpoly_people2`, `people_construction_workers` | CC BY | Mbare vendors, passengers, workers | 5 | `SCENERY_mbare_market`, `P23_mbare_terminus` | PS2-style figures. OK beyond 20 m |
| E29 | `prop_fruit_market_stall`, `prop_market_props`, `prop_vendor_cart`, `prop_fruit_boxes`, `prop_wheelbarrow`, `prop_loose_tires` | CC BY | Mbare, VF curio market, CT stalls | 6 | `SCENERY_mbare_market` | Good set dressing that sits on bare ground (no paving, no footprint) |
| E30 | `kombi_toyota_hiace` | Alvin.Woodly, CC BY | Mbare ×22 | 5 | `T12b_kombirank` (distant), `CARS_pack` | Low poly, with primitive roof racks and luggage |
| E31 | `traffic_town_bus` + LOD1 | own.guest, CC BY | Mbare ×6 | 5 | `P23_mbare_terminus`, `N2_mbare_a`, `D5_ghost` | Stacked nose to tail in the open (SAD §1.1) |
| E32 | `traffic_hilux`, `traffic_lct3000_truck`, `traffic_honda_cb750`, `traffic_generic_cars` | CC BY | Mbare | 5 | (no clear capture) | — |
| E33 | `kombi_danfo_bus` | arcoma330, CC BY | not placed (null material = pink) | n/a | — | Fix the material or delete it |
| E34 | `animal_zebra/elephant/lion` | planeta-elefante, CC BY | Savanna 13, VF 2 | 6 | `N2_savanna_a` | They read at range. Idle loops only |
| E35 | `animal_hippo` | planeta-elefante, CC BY | not placed | n/a | — | — |
| E36 | `building_mediterranean_kit` (Bo-Kaap) | ChristosRami.studio, CC BY | CT ×8 | **3** | `N2_capetown_a`, `P23_capetown_bokaap` | Saturated untextured 4–6-storey blocks, the wrong typology (SAD §1.4). The owner's "coloured blocks" |
| E37 | `boat_frickies_yacht` | dannzjs, CC BY | CT ×1 | 5 | (no clear capture) | — |
| E38 | `building_european_pack`, `road_concrete_barrier_scan`, `race_tire_stack_old`, `road_barricade_set` | CC BY | on disk, not placed | n/a | — | — |
| E39 | Garage hall `garage_warehouse_hall` | Nicholas01, CC BY | MainMenu / Garage | 5 | `UI_mainmenu`, `HD_garage` | Dark and murky, with bare plank walls. It reads as a barn |
| E40 | Garage props: carlift, tire rack, toolbox | roughdominator, CC BY | MainMenu / Garage | 6 | `UI_mainmenu`, `HD_garage` | OK. The lifts are dark red silhouettes |

## 3. Textures, materials, skies

| # | Asset | Source | Score | Evidence | Verdict |
|---|---|---|---|---|---|
| T1 | `asphalt_street_worn` (Mbare road, run-offs) | Poly Haven CC0 2K | 7 | `N2_mbare_b/c`, `HD_car_closeup` | Cracks visible, good |
| T2 | `asphalt_track` (VF, CT) | Poly Haven CC0 2K | 6 | `N2_vicfalls_b`, `N2_capetown_b` | Clean but very uniform. It reads as a flat grey sheet at chase height |
| T3 | **Savanna road** (palette `Road` red over the HD set) | generated tint | **3** | `N2_savanna_b/c`, `D4_blur_200kmh` | **Flat saturated red with no visible grain.** It looks like a plastic toy track, and the HD detail is lost under the tint |
| T4 | `kerb_painted_concrete` (kerbs) | Poly Haven CC0 | 7 | all `N2_*_b` | Crisp |
| T5 | `laterite_red` (Mbare verge and ground) | Poly Haven CC0 | 4 | `N2_mbare_a`, `P23_mbare_terminus` | It is fine as a texture, but it covers kilometres of flat ground with no variation, so it reads as a void |
| T6 | `grass_dry` (savanna, fynbos, VF ground) | Poly Haven CC0 | 4 | `N2_capetown_a`, `N2_vicfalls_a` | Visible tile repetition from height, and green-tinted to a golf-course colour at Cape Town and Victoria Falls |
| T7 | `sand_coastal` (VF verge) | Poly Haven CC0 | 5 | `N2_vicfalls_a` (red patches) | — |
| T8 | `concrete_precast` (walls, quay) | Poly Haven CC0 | 5 | `N2_capetown_c` (wall), `T17_waterfront` | OK |
| T9 | `corrugated_iron`, `plaster_stucco` | Poly Haven CC0 | 5 | (barely visible) | Only on Mbare roofs and plaster. Should also go on E13, E15 and the Bo-Kaap |
| T10 | `basalt_dark_rock` (gorge) | Poly Haven CC0 | 3 | `T16_bridge` | It is on box walls (P30), so it reads as a matte black slab |
| T11 | HDRI `kloofendal_38d_partly_cloudy` (Mbare, Savanna) | Poly Haven CC0 | 6 | `N2_savanna_a`, `N2_mbare_b` | A good sky, but **a European tree line, a water tower and buildings show on the horizon band** (`N2_savanna_a`, centre) |
| T12 | HDRI `kloofendal_28d_misty` (VF) | Poly Haven CC0 | 4 | `N2_vicfalls_a/c` | Flat white-grey overcast, so the falls have nothing to stand out against (SAD §1.3 asks for a backlit misty morning) |
| T13 | HDRI `simons_town_road` (CT) | Poly Haven CC0 | **3** | `N2_capetown_b/c` | **The HDRI's near-field cliff, bushes and trees fill the upper frame at giant scale**, behind the track and with no parallax. It fights the in-scene Table Mountain |
| T14 | HDRI `plains_sunset` | Poly Haven CC0 | n/a | — | Imported, not used. A candidate for Savanna golden hour |
| T15 | Procedural `Tex()` textures (52: Noise roads, verges, checker, barrier stripes, curb, dust, start-line, Mb/Vf/Ct prop textures ≤ 128 px) | generated | 4 | `N2_savanna_b` (barrier stripes), `N2_vicfalls_b` (tyre-wall texture) | Low-res flat noise. They still show on barriers and walls next to the 2K PBR road |
| T16 | Generated materials (~420 `.mat` in `Assets/Generated/**`: Scenery 87, Mbare 57, CapeTown 50, VicFalls 48, Materials 20, Menu 10, SceneryV2 8, Feel 2) | generated | 4 | all primitive shots | Mostly flat `Palette` albedo with smoothness only: no normal, no AO, no variation |
| T17 | Per-track haze (N2 `SceneryV2.Haze`) | generated | 5 | `N2_mbare_a`, `N2_vicfalls_a` | Mbare reads as dusty (good). At Victoria Falls it washes the whole frame white-grey and kills the mid-ground |
| T18 | Savanna barrier stripes (purple/yellow) + black wall | `Tex()` | 5 | `N2_savanna_b/c` | Readable, but saturated toy colours. The black wall is a pure void |
| T19 | Victoria Falls tyre walls (tyre-pattern texture on a wall ribbon) | `Tex()` | **3** | `N2_vicfalls_b` | A flat repeating tyre print. Reads as wallpaper |
| T20 | Victoria Falls rim stone wall / Cape Town brick wall | `Tex()` + HD | 5 | `N2_vicfalls_c`, `N2_capetown_c` | Low-res brick noise |

## 4. Primitive-built scenery (BuildScene.cs and helpers)

Counts come from the build logs in `OVERNIGHT_LOG.md` (T12b, T16, T17, SCENERY, D1). Function names are from `BuildScene.cs`.

### 4.1 Savanna (`Savanna()`)
| # | Item (function) | Count | Score | Evidence | Verdict |
|---|---|---|---|---|---|
| P1 | Primitive acacia (`Acacia`: 1 cylinder + 3 squashed spheres), used as **LOD1 of every model acacia** and as the fallback | 79 LOD1 + scatter | 3 | `N2_savanna_a` (flat green discs on the far plain), `N2_capetown_a` (acacia-like discs at Cape Town) | Lollipop discs at range. Every distant acacia is one of these |
| P2 | Kopje (`Kopje`: 2–4 spheres; renderers off under the boulder models) | 39 | 4 | `N2_savanna_b` | The colliders are spheres; the visible part is E9 |
| P3 | "Mountain" ring (26 `CreatePrimitive(Sphere)`, 160–320 × 60–150 m) | 26 | 3 | `N2_savanna_a/b` | N2 hides some, but pink-beige domes and sand-dune ridges remain, evenly spaced around a ring |
| P4 | Checkpoint gates (`Gate`: 2 cylinders + 1 cube banner) — **all 4 tracks** | ~40 | **3** | `N2_savanna_c`, `N2_vicfalls_a/c`, `HD_vicfalls` | Grey poles and a plank across the track. They read like scaffolding. No sponsor art, no lights |
| P5 | Ground `PlaneMesh` → `Sv2Ground` (N2) | 1 | 4 | `N2_savanna_a` | Rolling now, but visible tiling and no grass |

### 4.2 Mbare (`Mbare()`, `MbDress`)
| # | Item | Count | Score | Evidence | Verdict |
|---|---|---|---|---|---|
| P6 | Flamboyant trees (`Tree(jac:false)`: 3 cylinders + 5 squashed spheres, orange) | ~7 (chicane, Rufaro, Kopje) | **2** | `HD_car_closeup`, `N2_mbare_b`, `T13_sparks` | Orange mushroom lollipops |
| P7 | Primitive jacaranda fallback + blossom-carpet discs (`Tree(jac:true)`) | carpets ×25 | 4 | `CARS_pack` (purple discs on the ground) | The flat purple discs read as paint spills |
| P8 | Harare Kopje (sphere hill + sphere balancing boulders, `Mbare()` ~l.2186) | 1 hill + ~6 boulders | **2** | `HD_car_closeup`, `N2_mbare_a/b`, `P23_mbare_robots` | A smooth beige dome with egg-shaped stones. Reads as dessert |
| P9 | Single-storey houses (`House`: plaster cube + 2 tin slabs + door + window) | 12 (fallback / extras) | 3 | `SCENERY_mbare_tuckshops` | Coloured blocks |
| P10 | Tuckshops (cube + MbText sign) | 4 | 4 | `SCENERY_mbare_tuckshops` | Yellow box |
| P11 | Billboards (`Billboard`: 2 cube posts + cube border + board + TMP) | 4 + Sunscar | 5 | `HD_car_closeup` (ZUVA COLA) | Flat colour panel with plain text; no printed art, no lighting |
| P12 | Braking-distance boards (100/50) | ~9 | 5 | `SCENERY_mbare_tuckshops`, `UI_results` | OK function, plain |
| P13 | MBARE MUSIKA banner gantry (cube posts + beam + TMP) | 1 | 5 | (no recent capture) | — |
| P14 | Rufaro stadium bowl (cube tiers) + netball court | 1 + 1 | 3 | `N2_mbare_a` (white ring wall, flat blue court) | A blank white wall ring |
| P15 | Rank shelters (cubes), vendor umbrellas (`Umbrella`: cone + cylinder), market parasols | 3 / 8 / ~12 | 4 | `N2_mbare_a`, `SCENERY_mbare_tuckshops` | Flat cones |
| P16 | Flag-stripe mural panels | 40 | 5 | `P23_mbare_robots` | Fine as colour, but flat |
| P17 | Flags (`Flag`: cylinder + cube) incl. giant flag | 4 | 4 | (no clear capture) | A rigid cube flag, no cloth |
| P18 | Flats primitive fallback (`Flats`: cube shell, balconies, laundry quads, cylinder tanks) | 0 when models import | n/a | — | Not used, but the **laundry and water tanks were lost** in the model swap (E15) |
| P19 | Primitive crowd fallback (`Person`: cylinder + sphere) | 0 when models import | n/a | — | — |
| P20 | Kombi roof racks and luggage (cubes) | 22 | 5 | `T12b_kombirank` | OK at a distance |
| P21 | Tyre-stack red/white tops (cylinders) | 226 | 6 | — | Fine |
| P22 | ZESA catenary wires (merged 8-point lines) | 18 spans | 6 | `N2_mbare_c` | Good |
| P23 | Behind-wall scatter (~900 bushes and rocks, uniform) | ~900 | 4 | `P23_mbare_terminus`, `N2_mbare_a` | Specks on a void |
| P24 | Mbare ground (`MbGround` → `Sv2Ground`) | 1 | 3 | `N2_mbare_a` | A vast flat orange field |

### 4.3 Victoria Falls (`VicFalls()`, `VfFalls`, `VfDress`)
| # | Item | Count | Score | Evidence | Verdict |
|---|---|---|---|---|---|
| P25 | Broadleaf "waterberry/fig" and "ebony" (`Broadleaf`: cylinder + sphere clusters) | 148 + 77 | **2** | `N2_vicfalls_b/c`, `HD_vicfalls` | Lollipops on a grid |
| P26 | Mopane woodland (same recipe, olive/yellow) | 745 | **2** | `N2_vicfalls_a` | A candy park: identical sphere-crown trees evenly spaced over a green lawn |
| P27 | Primitive palms (cylinder + plank fronds) | 105 | 3 | `HD_vicfalls`, `T18_falls_after_wide` | Plank fronds |
| P28 | Flame lilies (low primitives) | 117 | 4 | (no capture) | — |
| P29 | Falls curtain: 8 cataracts × 3 layers of quads, scrolling `VfCascade`/`VfCascadeFront`, `VfLipFoam` | 24 quads | 3 | `T18_falls_after_wide`, `N2_vicfalls_a/c`, `HD_vicfalls` | Flat white panels with dark gaps. No lip, no plunge, no volume |
| P30 | Gorge walls (box walls, basalt texture) + floor | ~12 boxes | **2** | `T16_bridge` | Black ruler-edged slabs |
| P31 | Zambezi river ribbon (teal flat) | 1 | 3 | `T16_bridge` | Flat teal plastic with no flow or foam. White band at the falls foot |
| P32 | Zambezi Bridge (2 ribs × 30 segments, 34 spandrel posts, braces, railings, bungee platform) | 1 | 6 | `T16_bridge` | The best primitive build. The silhouette is right; the material is flat dark green |
| P33 | Rainbow (`VfRainbowMat`, 7 translucent bands) | 1 | 5 | `HD_vicfalls`, `T16_bridge`, `N2_vicfalls_c` | A nice idea, but too saturated and too sharp-edged close up |
| P34 | Spray column / plunge mist / rim drift (`Mist` particle systems, max ~640) | 4 systems | 4 | `N2_vicfalls_a/c` (barely visible) | It does not read as "the smoke that thunders" from the track |
| P35 | Hotel colonnade (12 columns) | 1 | 4 | (no capture) | — |
| P36 | Border booths | 2 | 3 | `T18_falls_after_wide` (green-roofed box) | A box |
| P37 | Basalt boulders on the gorge rim | 35 | 4 | `HD_vicfalls` (black blobs) | Black ellipsoids |
| P38 | Start gantry (grey box frame + checker beam + 5 red cube lights + floating TMP "ZAMBEZI CIRCUIT") | 1 | **3** | `HD_vicfalls` | Grey CAD boxes, with the text floating in the air above the beam |

### 4.4 Cape Town (`CapeTown()`, `CtDress`, `CtPrism`)
| # | Item | Count | Score | Evidence | Verdict |
|---|---|---|---|---|---|
| P39 | Table Mountain (`CtPrism` box, 3.35 km × 720 m, one maroon band) | 1 | **1** | `N2_capetown_a`, `T17_waterfront` | A grey extruded box. The single cheapest-looking asset in the game |
| P40 | Tablecloth (39 spheres) | 39 | **1** | `N2_capetown_a`, `T17_waterfront` | A row of snowballs |
| P41 | Devil's Peak / Lion's Head / Signal Hill (prisms) | 3 | **2** | `N2_capetown_a`, `T17_waterfront`, `N2_capetown_b` | Pyramids |
| P42 | Umbrella pines (primitive: cylinder + 2 flat discs) | 199 | **2** | `N2_capetown_b/c` | **The owner's lollipops.** Identical, evenly spaced |
| P43 | Fynbos / protea shrubs (low faceted spheres + pink dot) | ~1,700 | 3 | `N2_capetown_a/b/c` | Faceted green gumdrops with a pink pip |
| P44 | Bo-Kaap terraces (box + flat roof, pastel) | 45 | **2** | `N2_capetown_a`, `P23_capetown_bokaap` | Coloured blocks with no windows, doors or parapets |
| P45 | Kramat (box + green dome) | 1 | 3 | `N2_capetown_a` (white box, left) | — |
| P46 | Clock tower (red box + cone + clock discs, 29 m) | 1 | 3 | `T17_waterfront` | A toy |
| P47 | Ferris wheel (40 m, rim + spokes + gondola cubes) | 1 | 5 | `T17_waterfront` | Good silhouette; flat colours |
| P48 | Silo tower (box columns) | 1 | 3 | `P23_capetown_bokaap` | — |
| P49 | Harbour cranes (box lattice, orange) | 3 | 3 | `P23_capetown_bokaap` | Stick figures |
| P50 | Boats (primitive hulls) | 8 | 4 | (no clear capture) | — |
| P51 | Chapman's rock-face slabs | 83 | **2** | `N2_capetown_c` | A faceted brown fence of slabs, not a cliff |
| P52 | Granite boulders | 60 | 4 | (no clear capture) | — |
| P53 | Atlantic sea plane (flat teal/blue) + quay planks | 1 + 1 | 3 | `T17_waterfront` | Flat blue, with no waves, foam line or reflection detail |
| P54 | Cape Town ground (`Sv2Ground`, green `grass_dry` tint) | 1 | 4 | `N2_capetown_a` | Golf-course green with dark blotches |

## 5. VFX

| # | Effect | Score | Evidence | Verdict |
|---|---|---|---|---|
| V1 | Dust (`DustMaterial`, `DustTex`, CarController dust on dirt) | 4 | `D4_blur_200kmh`, `N2_savanna_b/c` (faint orange smudges) | Soft orange blobs that are hard to read |
| V2 | Tyre smoke (`TyreFX`, one system per car) | 5 | `T13_skids` | Generic default puffs |
| V3 | Skidmarks (`SkidmarkManager`, 2,048-quad ring) | 6 | `T13_skids` | OK |
| V4 | Sparks (`ImpactFX`, HDR ×3) | 5 | `T13_sparks` | Long single streaks. No spark cluster, no debris |
| V5 | Nitro flames (NitroSystem) | **3** | `T13_boost` | Two orange blobs at the exhausts. No cone, no flicker, no heat shimmer |
| V6 | Speed lines (`SpeedLines`, `SpeedLineMaterial`) | 5 | `D4_blur_200kmh` | Barely visible |
| V7 | Speed blur (`SpeedBlurVolume`) | 6 | `D4_blur_200kmh` | OK |
| V8 | Podium confetti (`PodiumConfetti`) | 5 | (no capture) | GC 560–750 B/frame is already in N5 |
| V9 | Falls spray and mist | see P34 | | |
| V10 | Crowd bob (`Crowd`) | 4 | `D7_callout` | Whole rows bob in sync |
| V11 | Ghost (`GhostPlayer`) | see C14 | | |

## 6. UI art

| # | Asset | Source | Score | Evidence | Verdict |
|---|---|---|---|---|---|
| U1 | Fonts Barlow / Barlow Condensed (TMP SDF) | OFL | 8 | `UI_mainmenu`, `UI_results` | Strong |
| U2 | Tabler icons (89) | MIT | 8 | `UI_mainmenu`, `HD_garage` | Clean |
| U3 | Kenney input prompts (keyboard 52, Xbox 24, PS 23) | CC0 | 7 | `UI_mainmenu`, `HD_garage` | OK, but small at 1080p |
| U4 | Race HUD (position, lap, time, leaderboard, best-lap panel) | own | 7 | `N2_*_b` | Good |
| U5 | Speedometer + gear + ABS/TCS/BOOST | own | 7 | `N2_*_b` | Good. The ABS/TCS/BOOST labels are tiny and low-contrast |
| U6 | Minimap (`TrackMaps` ×4) | own | 6 | `N2_*_b` | A thin line, no racer dots in N2. OK |
| U7 | Pre-race card (title + key list) | own | 5 | `RF_mbare_grid` | A dense key list over a translucent box. It covers the car |
| U8 | Results / podium | own | 7 | `UI_results` | Strong. The HUD stays visible underneath |
| U9 | Main menu tiles + logo wordmark | own | 7 | `UI_mainmenu` | Good |
| U10 | Garage UI (paint swatches, categories) | own | 7 | `HD_garage` | Good |
| U11 | Track preview images (`TrackShots` ×4) | captures | 4 | (they show the current primitive scenery) | **Re-shoot them after N4** |
| U12 | Callouts and name tags (D7) | own | 6 | `D7_callout`, `D7_nametags` | Far tags overlap (in N5) |
| U13 | Splash, title, loading, pause, settings, credits | own | 6 | `UI_splash`, `UI_loading`, `UI_pause` | Not re-checked at 1080p after HD |
| U14 | Sector split popup | own | 7 | `D4_blur_200kmh` | Good |

## 7. Garage scene

| # | Item | Score | Evidence | Verdict |
|---|---|---|---|---|
| G1 | Hall + lighting (`MenuGarage`) | 5 | `UI_mainmenu`, `HD_garage` | Too dark. Purple-blue cast, bare plank walls |
| G2 | Floor (generated cube + reflective material) | 4 | `UI_mainmenu`, `HD_garage` | A cloudy, blotchy blue-grey "wet" look; it reads as snow or ice |
| G3 | Turntable outline (glowing frame) | 6 | `UI_mainmenu` | OK |
| G4 | Wall logo decal | 7 | `UI_mainmenu` | Good |

---

## 8. Upgrade paths for every item scored below 7

Existing plan items are referenced and not repeated. **N4/N1b** means N1b supplies the model and N4 places it; the acceptance
criteria here are what the reviewer checks in R-N2.

### 8.1 Already covered elsewhere (reference only)
| Items | Where it is planned |
|---|---|
| P5, P24, P54, T5, T6 (ground) | N2 / SAD §5.1 (running). After N2, **T6 still tiles**: add a macro-variation overlay (SAD §5.1 BakeMacro) and drop the CT/VF green tint toward olive and khaki (SAD §5.11) |
| P3 (Savanna mountains) | N3 / SAD §5.2 |
| P39–P41 (Table Mountain, tablecloth, peaks) | N3 / SAD §5.2, §5.9, with the N1 `landmark_table_mountain` glb plus a procedural tablecloth card sheet |
| P29–P31, P34 (falls, gorge, river, spray) | N3 / SAD §5.8, with the N1 `rock_cliff_lowpoly` for the walls |
| P8, E16 (Mbare kopje, CBD) | N3 / SAD §5.2 (dome mesh + boulder stack; 3 depth layers) |
| P1, P6, P7, P25–P27, P42, E7 (all primitive trees + broken pine) | **N4 / N1b** (owner priority) |
| P9, P10, P44, E13, E36 (houses, tuckshops, Bo-Kaap) | **N4 / N1b** (owner priority) |
| P23, P43, E8 (scatter, fynbos, bushes) | N4 / SAD §5.4 |
| E10 (floating boulder) | N5 |
| V8 (confetti GC), U12 (name tags) | N5 |
| E12 (black grass) | N2 / SAD "Black grass" (swap in the `_fixed.glb` files) |

### 8.2 New upgrade paths (not in SAD or the backlog)
| ID | Item (score) | Upgrade path | Effort | Impact | Step |
|---|---|---|---|---|---|
| A1 | C2 Player purple diffuser (3) | Find the submesh that takes the purple (probably a livery or carbon slot that `CarPaint` or a palette tint hits). Set it to carbon black (`#1A1A1A`, smoothness 0.4) in the GT3R `CarModelProfile`. Re-check all 8 cars in the chase view | S | 5 | N5 (do first: it is in every frame) |
| A2 | T3 Savanna road (3) | Drop the `Road` palette tint to ≤ 35 % over `asphalt_track`, or use a red-laterite *gravel-asphalt* blend (HD `laterite_red` detail at 0.3). Target: visible aggregate at 10 m and value within ±15 % of Mbare tar | S | 5 | N5 |
| A3 | T13 Cape Town HDRI (3) | Swap to an open-horizon CC0 HDRI with no near cliffs (Poly Haven, e.g. a coastal or clear-sky set), or raise the horizon cut so the HDRI's lower band sits behind the N3 mountain mesh | S | 4 | N3 |
| A4 | T11 Kloofendal horizon (6) | Hide the HDRI's horizon band behind the N3 ridge silhouettes, or use `plains_sunset` (T14, already imported) for Savanna golden hour | S | 3 | N3 |
| A5 | T12 VF misty HDRI + T17 VF haze (4) | Lower the VF haze density to about 50 %. Add a warm, low sun so the spray column is backlit (SAD §1.3 "misty morning"). Keep the misty HDRI only if the falls read against it in `VF-falls-view` (§9) | S | 4 | N3 |
| A6 | P4 Checkpoint gates, all tracks (3) | Either delete the visual and keep the trigger (the minimap and HUD already show progress), or replace it with a thin truss and printed sponsor banners using `race_starting_line`'s truss parts. No plank beams across the road | S–M | 4 | N5 |
| A7 | P38 VF start gantry (3) | Reuse the Mbare `race_starting_line` truss model with pods (like Mbare), and print "ZAMBEZI CIRCUIT" on the banner texture instead of floating TMP | S | 3 | N3 |
| A8 | T19 VF tyre walls (3) | Use the `race_tire_stack` model visuals over the collider ribbon, as Mbare does (`Wall Models Tyres`) | S | 3 | N4 |
| A9 | T18 Savanna barrier stripes + black wall (5) | Desaturate to a yellow/black or red/white sponsor scheme. Give the black wall the concrete HD set with a stripe decal | S | 2 | N5 |
| A10 | V5 Nitro flames (3) | A cone mesh with a scrolling noise texture, blue-white core to orange tip, flicker scale 0.8–1.2 at 30 Hz, plus heat-distortion-free additive glow. Add a short exhaust-pop light flash | M | 3 | N5 |
| A11 | V1 Dust (4) | A soft-particle sprite sheet (CC0, e.g. Kenney particle pack smoke, or a generated 4×4 flipbook), tinted per surface (laterite, sand, grass). Larger and longer-lived at speed, and raised to the car's rear. Add a roost of small grit particles | M | 3 | N5 |
| A12 | V4 Sparks (5) | Burst 20–40 short streaks plus 3–5 bouncing embers with gravity and collision, and keep the 1.5 m lens guard | S | 2 | N5 |
| A13 | V2 Tyre smoke (5) | The same flipbook as A11, white-grey, with lift and lateral spread on drift | S | 2 | N5 |
| A14 | V6 Speed lines (5) | Raise the opacity above 180 km/h and fade in from the screen edge only. Check it in `D4`-style capture | S | 1 | N5 |
| A15 | C3 Paint in race light (6) | Add a clear-coat look: URP Lit smoothness 0.9 + a subtle metallic flake detail map (generated noise, 512 px) and a darker base per swatch so it does not read as chalk under the HDRI | S | 3 | N5 |
| A16 | C12 Menu windscreen frosted (4) | Apply the FIXRD glass fix to the menu and garage car copies (same `CarGlass.mat`, check the garage instance does not use the old material) | S | 3 | N5 |
| A17 | C10 Civic EK9 style mismatch (4) | Keep it but label it as a "retro" class, or swap it for a realistic CC-BY Civic (verify there are no RR3/NFS rip signs), or drop it from the roster | M | 2 | N5 |
| A18 | C13 Cockpit (4) | Darken the interior to carbon and tint the dash; hide the cockpit camera from marketing shots | S | 1 | N5 |
| A19 | C15 Kombi and bus liveries (5) | Add generated route-board and signwriting textures ("MBARE–CHITUNGWIZA", fictional), roof-rack grime and a dirt gradient at the sills | M | 2 | N4 |
| A20 | E15 Flats (5) | Put the HD `plaster_stucco` set on the facades (with the palette tint), a dirt-gradient AO at the base, plus `prop_clothesline` (N1) and the water tanks back on the roofs (they were lost from the fallback) | M | 3 | N4 |
| A21 | E17 Fuel station stripes (5) | Repaint the canopy stripes in a fictional Zimbabwean brand colour (no neon pink/cyan) | S | 1 | N5 |
| A22 | E18 Troyes hall as Mbare Musika (4) | Replace it with a procedural steel portal-frame shed with `corrugated_iron` roof sheets (open sides, concrete posts), which matches `ArtRefs/harare/mbare_market_2010.jpg` | M | 3 | N4 |
| A23 | E27 Crowd (4) | Randomise shirt colours per instance (MPB), add flag-wavers and phone-holders as a second variant, and desync the bob phase per person, not per row | M | 3 | N4 (roadside kits) |
| A24 | E5 Coconut palms (4) | Replace them at VF with `tree_date_palm` (E6) plus N1b palms, if any. No coconut palms on the Zambezi | S | 2 | N4 |
| A25 | E9 Low-poly rocks (4) | Re-material all boulder_* to the HD `basalt_dark_rock` (VF) or a granite tint of it (Savanna, Mbare). Sink 15–30 % into the ground and add a dirt skirt | S | 3 | N4 |
| A26 | E21 START truss ads (6) | Print fictional Sunscar sponsor panels (generated textures) | S | 2 | N5 |
| A27 | P11, P12, P13 Billboards, boards, Musika banner (5) | Use the N1 `road_billboard_pack` frame with generated poster art (fictional brands, sun-faded print, a weathered edge) instead of cube boards with TMP | M | 3 | N4 |
| A28 | P14 Rufaro bowl + netball court (3) | Replace the white cube ring with `race_stadium_seats` modules around a bowl, plus floodlights (already there). Give the court a painted line texture and a perimeter fence | M | 2 | N4 |
| A29 | P15 Umbrellas and parasols (4) | 8-segment canopy with sag and scalloped edges, a striped fabric texture and a slight wind sway | S | 2 | N4 |
| A30 | P17 Flags (4) | A cloth quad strip with a vertex-wave shader (sin over u), Zimbabwe flag texture | S | 2 | N5 |
| A31 | P32 Bridge material (6) | Weathered painted-steel material (dark green-grey + rust streak detail), plus a rail-track pair on the deck to match the real bridge | S | 2 | N3 |
| A32 | P33 Rainbow (5) | Halve the saturation and add a radial fade on both ends and the inner edge. Show it only from the falls-facing sightlines | S | 2 | N3 |
| A33 | P35, P36 Hotel colonnade + border booths (4/3) | Booths: the `building_rusty_kiosk` model repainted with a striped boom gate. Hotel: keep the colonnade but give it the `plaster_stucco` set, a terracotta roof and a lawn edge | M | 2 | N4 |
| A34 | P37, P52 Basalt and granite boulders (4) | As A25 | S | 2 | N4 |
| A35 | P45 Kramat (3) | A small procedural shrine: white `plaster_stucco` walls, a green dome with a crescent finial, a low wall. Distant and respectful (see TERRAIN_RESEARCH §3.8) | S | 1 | N3 |
| A36 | P46 Clock tower (3) | A procedural Victorian tower: red brick-tinted `concrete_precast` body, white stone bands, 4 clock faces (generated texture), a pitched roof with a finial (ArtRefs `capetown/va_waterfront_clocktower.jpg`) | M | 2 | N3 |
| A37 | P47 Ferris wheel (5) | Thin the spokes, give the gondolas proper cabin shapes, a slow rotation (0.3 rpm) and white painted steel | S | 2 | N3 |
| A38 | P48, P49 Silo + cranes (3) | Cranes: proper STS crane lattice (procedural trusses, legs, boom, cabin). Silo: rounded cylinders in a 4×n bank with a headhouse block (Zeitz MOCAA silo silhouette) | M | 3 | N3 |
| A39 | P50, E37 Boats (4/5) | Use the yacht model for all 8 with varied scale and hull paint, plus a slight bob (sin 0.2 Hz) | S | 2 | N4 |
| A40 | P51 Chapman's rock face (2) | Use N1 `rock_desert_cliff6` (tinted granite-grey over sandstone) and `rock_cliff_lowpoly` modules in overlapping strata, 20–60 m, with fynbos on the ledges | M | 4 | N3 |
| A41 | P53 Sea (3) | A URP water material: 2 scrolling normal maps (CC0 Poly Haven or generated), Fresnel to the sky colour, depth tint at the shore, plus a white foam band where the quay and rocks meet the water | M | 4 | N3 |
| A42 | P31 River (3) | The same water shader, with a flow direction and a white-water band below the falls | S (after A41) | 3 | N3 |
| A43 | E39, G1, G2 Garage hall + floor (5/4) | Brighter key light (warm 4,000 K overhead strips), lift the ambient, and replace the cloudy floor with the `concrete_precast` set (polished, smoothness 0.6, real reflection probe). Add 2–3 more props (a parked second car under a cover, a workbench with tools) | M | 3 | N5 |
| A44 | U7 Pre-race card (5) | Shorter text (3 key hints max, the rest in pause), and move it to the lower third so the car shows | S | 2 | N5 |
| A45 | U11 Menu track previews (4) | Re-capture the 4 TrackShots from the new R-N-final hero viewpoints (§9) after N4 | S | 3 | R-N-final |
| A46 | V10 Crowd bob sync (4) | See A23 (desync per person) | — | — | N4 |
| A47 | T15, T16 Low-res procedural textures and flat materials (4) | For each surviving primitive family after N4: give it the nearest HD set (`plaster_stucco`, `concrete_precast`, `corrugated_iron`, `basalt_dark_rock`) with the palette tint, and keep `Tex()` only for signage | M | 3 | N5 |
| A48 | E14, E17, E30–E32 Traffic and kiosks (5) | A dirt and dust detail pass (generated grime gradient, 256 px) on all parked vehicles and kiosks | S | 1 | N5 |
| A49 | E28 Vendors and passengers (5) | Keep them beyond 20 m of the racing line (already mostly the case); vary their scale and tint | S | 1 | N4 |
| A50 | E2, E4, E6, E8 Model trees and bushes at 5–6 | No swap needed if N1b covers better species. Otherwise group them in 3/5/7 (SAD §5.4) and kill the P1 primitive LOD1 by replacing it with a baked impostor card (SAD §5.13) | M | 3 | N4 |

**Delete outright (no replacement needed):** the `kombi_danfo_bus` (pink null material) unless it is fixed; the `animal_hippo`,
`building_european_pack`, `road_barricade_set`, `race_tire_stack_old` and `road_concrete_barrier_scan` are unused imports
(N5 app-size pass: they ship in the project and keep the credits list long); the Porsche 992 (NC licence) from any build.

---

## 9. Final capture checklist (R-N-final)

Every shot is 1920×1080 from the built game or the Editor Game view at native resolution, with the HUD **on** for chase
shots and **off** for hero and wide shots (`Verify.RaceShot` / `Verify.ShotCam`). Save them as
`Screenshots/FINAL_<track>_<id>.png`. The reviewer opens every file and ticks the criteria. A shot fails if any
"never" item is visible.

**"Never" items (fail any shot):**
- a sphere, cylinder or cube silhouette that reads as a primitive;
- a lollipop tree (a single ball crown on a stick);
- a block house with no windows or roof;
- a floating or deeply sunk prop;
- a black or speckled foliage card;
- a ruler-straight horizon;
- identical props in an evenly spaced row;
- a purple diffuser;
- HDRI near-field objects visible above the scenery;
- z-fighting or shadow acne;
- text floating off its board;
- a pink (missing) material.

**"Looks great" criteria (all shots):**
- three value bands (dark foreground, mid, light hazy background);
- every object grounded (contact shadow or dirt skirt);
- varied silhouettes (no two neighbours the same);
- at least one landmark or focal point in frame;
- textures sharp at 1080p (no visible 128 px noise);
- colour harmony with the track's palette (SAD §3);
- 60 fps held during the capture (p95 ≤ 16.7 ms, logged).

### Mbare Street Circuit
| ID | Viewpoint | Must show / criteria |
|---|---|---|
| MB-01 | Grid, chase cam, P4 slot | START truss with sponsor art, grandstand + crowd in varied colours, no floating boulder (E10), car diffuser black |
| MB-02 | Grid, low front three-quarter of the player car (`HD_car_closeup` angle) | Car paint has a clear-coat highlight; the jersey barriers and the background are grounded |
| MB-03 | Musika Straight at 200 km/h, chase | Market stalls and parasols above the wall line, jacaranda canopy over the wall, CBD in 3 hazy layers at the end of the road |
| MB-04 | Matapi Hairpin braking zone (arc ~540) | Flats with laundry and tanks, the KOMBI KING tyre piles, robots, braking boards with printed art |
| MB-05 | Rufaro / Stadium exit (arc ~900) | The stadium bowl reads as seats, not a white wall; floodlights; no orange lollipop flamboyants |
| MB-06 | Market Chicane (arc ~1150) | MBARE MUSIKA banner gantry, the Musika hall as a tin shed, crowds |
| MB-07 | Kombi Rank (arc ~1400) | Kombis with signwriting under shelters, tuckshops as textured buildings, ZESA wires |
| MB-08 | Jacaranda Hairpin apex (arc ~1630) | The jacaranda avenue with a blossom carpet that is not a flat disc |
| MB-09 | Flats / ZESA bends (arc ~1850) | Textured township houses (N1b) with roofs, doors and boundary walls, never blocks |
| MB-10 | Kopje Corner approach (arc ~2100) | The Harare Kopje as granite rock (N3), no spheres; the SUNSCAR RUN billboard |
| MB-11 | High wide view over the circuit (like `N2_mbare_a`) | The roofscape fills the mid-ground; no bare orange field; the horizon broken by ridges and CBD |
| MB-12 | Tree close-up: a jacaranda at 8 m | Leaves, not cards; purple bloom; trunk grounded |
| MB-13 | House close-up: a township house at 10 m | Windows, door, corrugated roof texture, dirt at the base |
| MB-14 | Crowd close-up: a grandstand at 15 m | Varied shirts, desynced motion |

### Savanna Circuit
| ID | Viewpoint | Must show / criteria |
|---|---|---|
| SV-01 | Grid, chase | The road reads as textured tar or laterite (not flat red), the barrier scheme is not a toy, no plank gate in view |
| SV-02 | First braking zone | A landmark kopje or baobab framed at the end of the braking zone (SAD §5.6) |
| SV-03 | Baobab grove (P23 baobab spot) | 3/5/7 cluster with understorey and grass skirt |
| SV-04 | Kopje close (20 m) | Granite boulders with texture, sunk into the ground, candelabra trees |
| SV-05 | Wildlife sightline | Zebra/elephant herd at 120–400 m, readable, grounded |
| SV-06 | Long straight at 200 km/h | Dust readable behind the AI cars; speed lines visible; horizon with ridged escarpments, no domes |
| SV-07 | High wide view (like `N2_savanna_a`) | No visible ground tiling; woodland density falls off with distance; no European tree line on the horizon |
| SV-08 | Tree close-up: acacia at 8 m | No primitive LOD1 visible; leaves clip correctly |
| SV-09 | Golden-hour sky | Sun disc, warm-to-cool gradient, haze in 3 bands |

### Victoria Falls: Zambezi Circuit
| ID | Viewpoint | Must show / criteria |
|---|---|---|
| VF-01 | Grid, chase | Truss start gantry with a printed banner (no floating text), no lollipop trees in frame |
| VF-02 | Bridge Approach | The bridge in weathered steel; the gorge as basalt cliffs with a green rim |
| VF-03 | On the bridge, looking upstream (`T16_bridge` angle) | Cascades with buttresses and a lip, a plunge pool, a spray column, a water shader on the river, a soft rainbow |
| VF-04 | Falls View Hairpin (`T18_falls_after_wide` angle) | The falls read as a 108 m drop, segmented; spray backlit; no flat white panels |
| VF-05 | Rainforest sector, chase | Layered canopy of N1b trees, wet tar, mist drift visible |
| VF-06 | Big Tree Esses | Baobab hero framed; tyre walls are tyre models, not a texture |
| VF-07 | Mopane Flats at speed | Olive woodland with clumps and gaps, red Kalahari sand patches |
| VF-08 | High wide view (`N2_vicfalls_a` angle) | Haze does not wash out the frame; the spray column is visible from the whole circuit |
| VF-09 | Tree close-up: mopane at 8 m | Real leaves; no sphere crowns |
| VF-10 | Hotel / border booth close-up | Textured buildings, never boxes |

### Cape Town: Atlantic Circuit
| ID | Viewpoint | Must show / criteria |
|---|---|---|
| CT-01 | Grid / Waterfront Straight, chase | Clock tower and Ferris wheel as landmarks, a real sea with a shoreline foam band |
| CT-02 | Harbour Bend | Container cranes as lattices, the silo with rounded cylinders, boats bobbing |
| CT-03 | Bo-Kaap sector, chase | 1–2-storey terraces in rows up a slope, windows, doors and parapets, the kramat, never blocks |
| CT-04 | Signal Hill Switchbacks | Umbrella pines (N1b) with real crowns; Lion's Head as a sculpted peak, not a pyramid |
| CT-05 | Table Mountain Hairpin approach | Table Mountain mesh with cliff bands and a flowing tablecloth (no spheres) filling the windscreen; no HDRI cliffs above it |
| CT-06 | Chapman's Cliff Road | A layered rock cliff with fynbos ledges on the right, the sea and granite boulders on the left |
| CT-07 | High wide view (`N2_capetown_a` angle) | City → slopes → mountain value layering; no box mountain; no grid of trees |
| CT-08 | Tree close-up: umbrella pine at 8 m | No speckled or noisy crowns; no flat discs |
| CT-09 | House close-up: Bo-Kaap terrace at 10 m | Windows, door, parapet, a plaster texture in the right pastel |
| CT-10 | Fynbos close-up at 5 m | Shrubs with protea heads, not gumdrops |

### Cars, VFX and UI (any track)
| ID | Viewpoint | Must show / criteria |
|---|---|---|
| CAR-01..08 | Each roster car, front three-quarter at the grid (8 shots) | No odd materials (purple diffuser, frosted glass, pink); clear-coat highlight; wheels seated |
| CAR-09 | AI pack at the first corner, chase | 5 AI cars readable; liveries distinct |
| FX-01 | Nitro boost, rear chase | A flame cone, not blobs |
| FX-02 | Wall scrape | A spark burst with embers |
| FX-03 | Drift on Savanna laterite | Dust plume readable, not smudges |
| FX-04 | Podium confetti | Confetti over the podium, no hitch |
| UI-01 | Main menu | Clear windscreen; brighter garage; previews show the new scenery |
| UI-02 | Garage paint | Swatch matches the car in race light |
| UI-03 | Pre-race card | Car visible; 3 key hints |
| UI-04 | Race HUD at 1080p | All labels legible (ABS/TCS/BOOST) |
| UI-05 | Results | Clean over a blurred background |
| SKY-01..04 | Sky and horizon per track, camera pitched up 10° from the grid | HDRI with no near-field objects above the scenery; sun direction matches the shadows; horizon broken by ridges, not a straight line |
