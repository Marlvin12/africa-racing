# Sunscar Run — Phase 2 + 3 Sketchfab integration plan (2026-11-29)

Prepared outside Unity while another agent owns the Editor. Nothing here has run in Unity. All numbers were measured
from the glb files with Python: the JSON chunk plus vertex data, with node transforms applied and skinning applied in
bind pose. Orientation, crops and brand removal were checked with flat-shaded renders made outside Unity
(`render_glb.py`).

**Deliverables**

| File | What it is |
|---|---|
| `SketchfabStaging/phase2/*.glb` (35), `SketchfabStaging/phase3/*.glb` (24) | Raw downloads (glb), 272 MB in total. `_meta/<name>.json` holds the API metadata for each. `CREDITS.txt` lists title — author — profile — licence — URL, followed by a list of changes. |
| `SketchfabStaging/phase{2,3}/prepped/*.glb` (63) | **The files to import.** They are game-ready copies made by `prep_phase23.py`. |
| `AgentScripts/Staging/Phase23/download_phase23.py` | Manifest (phase, name, uid) and API downloader. It checks the licence, needs 3 GB free, and extracts zips safely. Re-running it is safe. |
| `AgentScripts/Staging/Phase23/inspect_glb.py` | Inspector: hierarchy, triangles, vertex-accurate bounds, animations, materials, textures, brand words. |
| `AgentScripts/Staging/Phase23/render_glb.py` | Front / side / top preview renders. |
| `AgentScripts/Staging/Phase23/prep_phase23.py` | Per-asset `PRESETS`. Operations: keep/drop nodes, crop storeys, vertex-cluster decimation (LOD1), strip clips, clean/blur/fill textures, remove emissive, convert specGloss to metallic-roughness. |
| `AgentScripts/Staging/Phase23/Phase23Assets.cs` | C# helper. It adds about 120 `SceneryAssets` keys and 7 `CarModelProfile`s, plus the garage roster. It compiles against Unity 6000.3.29f1 with Roslyn `-langversion:9` together with `BuildScene.cs`, with 0 errors and 0 warnings in the new file. |

Run every Python tool with `python3 -I`. They need numpy and Pillow. They write new files and never change the raw downloads.

---

## 0. Summary, skipped items, blockers

- **Downloaded:** 59 of 59 listed items, 272 MB, all CC BY 4.0. Phase 2 is 35 files and 152 MB; Phase 3 is 24 files and 120 MB. Every item matched a uid in the per-category tables, or the uid written in the Phase-3 line (civil pack, Rusty Kiosk).
- **Skipped:** Shipping containers (`cc3f7136…`, 126 MB, optional), as briefed. No item failed on licence or matching.
- **Disk:** 13 GB free before the run and 9.4 GB after, though other processes also used disk. Unity import needs about 2.5× the download, roughly 0.65 GB.
- **Not registered, but kept on disk:**
  - `people_african_makehuman`: an unrigged T-pose, unusable without a Mixamo rig.
  - `building_casual_village`: medieval-stylised. It is registered only as optional distant filler.
- **Provenance risk (prototype only):**
  - Ferrari 488 GT3 and **Evo 6** share Real Racing 3 node naming (`LOD_A_*_mm_*`, `*_MODEL_R3.fbx`). Evo 6 was not flagged ⚠rip in ASSET_LIST; it should be.
  - GR Yaris, WRX STi and Cayman (NFS) are ⚠rip, as already listed.
  - Every roster car is a real brand (™). Badges are removed or blurred, but the body shapes are still recognisable.
- **Respectful depiction:**
  - The "Rusty Kiosk" was kept: its rust atlas is now a clean primer, painted ochre in Unity (`kiosk_painted`).
  - The danfo's dented, rust-flecked AI atlas is now primer and painted kombi white.
  - The graffiti panels on the urban fence are cleaned. The barbed wire and warning signs on the chain-link pack are removed.
  - The police sedan is removed from the civil pack. Animal attack and death clips are removed.
  - The yacht's ensign is now a plain pennant. The Pepsi/Sprite boards on the start gantry are now plain yellow/orange.
- **Diversity gap:** the 6 Lowpoly People 2 scans are mostly not Black African (ASSET_LIST §3 says the same). Use them only as distant pedestrians behind walls. Near the camera, keep the Phase-1 Casamance pair.

---

## 1. Import (for the Unity agent)

1. Copy each `prepped/*.glb` to the folder named by its path constant in `Phase23Assets.cs`.
   - Scenery goes to `Assets/SunscarRun/Art/Environment/<Folder>/`. Cars go to `Assets/SunscarRun/Art/Vehicles/<Folder>/`.
   - Put the phase's `CREDITS.txt` lines next to each file.
2. Paste `Phase23Assets.cs` at the end of `AgentScripts/BuildScene.cs`, after the inlined `SceneryAssets`. Then add:
   - `Phase23Assets.Register(d);` in `SceneryAssets.BuildTable()`, just before `return d;`.
   - `Phase23Assets.RegisterCars(Cars);` next to every `SceneryAssets.ResetCache()` call.
3. Run `SceneryAssets.ConfigureImporters()`. It sets the 4 animals and `worker_walk` to Legacy and everything else to None. Then run `Phase23Assets.Report(Cars)` to list missing files, and `SceneryAssets.Report()` for sizes.
4. Texture import max size:
   - 1K for every scenery asset. `building_european_pack` is already 512.
   - 1K for AI cars, and 2K for a car the player selects.
   - `tree_coconut_palm` (11.8 MB, 15 × 1K textures) and `animal_elephant` (9.6 MB) are the heaviest, so set 512 on them.
5. Paint and keep-out: same as Phase 1. `primer` keys must always get a Palette colour. `KeepOutViolations` applies to every model below 4.5 m.

## 2. Per-asset table

"Raw size" is the vertex bounds in file units, after node transforms: W × H × D. "cm" means the file is in centimetres (×0.01).
- **Fit** is the `SceneryAssets` rule: `H` = height, `L` = length (the longest horizontal side), `S` = uniform scale.
- **Axis fix** is `yaw`, so that the front faces +Z.
- Triangle counts are for the prepped LOD0, then LOD1 where one exists.
- No file carries a Z-up root problem: the Sketchfab root converts Z-up to Y-up, and glTFast keeps the root rotation (the inlined fix).

### 2.1 Phase 2 — Mbare

| Key(s) | File (prepped) | Raw size | Target | Fit / scale | Axis fix | Tris | Notes |
|---|---|---|---|---|---|---|---|
| `danfo` | kombi_danfo_bus (+_lod1) | 2.00×0.90×0.95 u (one merged mesh) | L 4.6 m | ×2.3 | yaw −90 (front +X) | 40.9k / 18.1k | AI-generated (Meshy), no glass. Primer, livery channel `mat:Material_0`, default kombi white. Parked only |
| `town_bus` | traffic_town_bus (+_lod1) | 130.8×32.4×31.9 u | L 12 m | ×0.092 | yaw −90 | 55.5k / 10.5k | US transit shape, neutral livery. Destination text blurred |
| `hilux` | traffic_hilux | 0.22×0.19×0.62 u (toy scale) | L 5.3 m | ×8.5 | yaw 180 (front −Z) | 6.6k | Black body atlas (`Material_126`). Paint it only through a flat channel if a colour is wanted |
| `lorry` | traffic_lct3000_truck | 6.02×2.85×2.61 m | L 6.0 m | ×1.0 | yaw −90 | 18.9k | Fictional brand. Badge mesh dropped. Body channel `lct3000_Bodymat`, TarpBlue |
| `motorbike` | traffic_honda_cb750 (+_lod1) | 0.86×1.42×2.14 m | L 2.16 m | ×1.0 | 0 | 37.0k / 8.7k | HONDA tank badges, hub logo and poster blurred. ™ shape |
| `wheelbarrow` | prop_wheelbarrow | 2.33×0.85×0.97 m (long axis X) | L 1.5 m | ×0.64 | verify (long axis X) | 5.8k | Metal barrow. 4 K-ish PBR at 1K |
| `vendor_cart` | prop_vendor_cart | 6.4×10.5×9.4 u (umbrella pole 6.75) | H 2.3 m | ×0.22 | verify | 2.2k | Red/white food cart |
| `fruit_boxes` | prop_fruit_boxes | 2.68×0.30×0.60 m (6 crates) | as is | ×1 | — | 2.0k | Crates 0.3–0.6 m |
| `tyres_*` (5) | prop_loose_tires | 14.4×1.4×6.4 m pack | as is | ×1 | — | 0.2–2.3k each | TirePile1/2, TireStack1, Tire5, TireCluster1. MASK material |
| `flats_brick` | building_double_brick_block | 11.8×17.2×14.4 m (2.3 m plinth below grade) | H 14.9 m | ×0.87 | front +Z (verify) | 4.0k | **Cropped from 7 to 3 storeys**: the walls were cut at y 11.55 and the hip roof lowered 8.95 m. Primer, plaster channel `material45` |
| `flats_jade` | building_jade_block | 12.7×17.4×18.9 m | H 15.1 m | ×0.87 | verify | 3.6k | Cropped to 3 storeys (cut 11.64, roof −5.83 m). Primer, `material46` |
| `cbd_tower_1..9` | building_urban_city_pack | towers 0.14–0.25 u tall (a 1:300 diorama) | ×300 → 42–75 m | S 300 | — | 0.55–1.0k each | 85 vehicles and props dropped (trams, police, trash bags). Tinted Skyline, no shadows |
| `village_*` (4) | building_casual_village | 31.6×6.5×6.5 m | as is | ×1 | — | 2.1–7.7k | Medieval-stylised. Optional, beyond 200 m only |
| `fuel_station` | building_gas_station | 21.7×7.6×42.1 m after keep | as is (metres) | ×1 | verify | 4.3k (was 51.9k) | Kept: canopy, pillars, 4 pumps, shop shell, tiles, forecourt. 968 nodes dropped (store interior, 190 m ground, trees, backdrops). "6twelve" logo and sign meshes dropped, sign textures blurred. Sign channel ZimYellow; add a TMP "UBUNTU FUEL" sign |
| `market_hall_musika` | building_troyes_market_hall | 42.8×21.6×60.8 m | H 10 m | ×0.46 → 19.8×27.9 m | verify | 4.6k | specGloss converted to MR. MASK (open sides). Roof channel `main`, TinGalv (no rust: §0) |
| `jersey` | road_concrete_barrier | 181×85×50 cm block (+ a 0.9 m half block dropped) | ×0.01 | S 0.01 | long axis X | 36 | Concrete channel. Instance along the walls (1.8 m pitch) |
| `jersey_scan` | road_concrete_barrier_scan | 0.58×0.79×2.05 m | as is | ×1 | long axis Z | 5.1k | Hero barriers at the S/F only |
| `tyre_stack` / `tyre_stack_old` | race_tire_stack / _old | 0.72×0.94 m / 1.26×1.47 m | as is | ×1 | — | 960 / 2.5k | Instanced |
| `chainlink_*` (4) | prop_chainlink_fence | panels 3.04–3.1 m × 1.04–2.34 m | as is | ×1 | panel along X | 0.2–0.3k | Fence_Straight, Wall_Straight, Curb_Straight, SingkePost. Barbed wire, signs and the example row dropped |
| `durawall_*` (3) | prop_urban_fence | panel 4.0×2.57×0.09 m | as is | ×1 | panel along X | 0.84k | PanelStyle_A/B and Post_concrete. Graffiti cleaned to primer, Concrete paint |
| `barricade_*` (5) | road_barricade_set | 0.4–2.9 m pieces | as is | ×1 | — | 0.12–0.97k | Cones, traffic barricade, crowd-control rail, U barricade, Barricade3L |
| `robot`, `robot_pedestrian` | road_traffic_lights | mast 3.5 m, arm 4.9 m | H 5.5 / 3.0 m | ×1.57 | mast arm along +Z | 3.9k total | Vehicle signal on a mast arm, plus a pedestrian head |
| `sign_gantry`, `signal_pole` | road_traffic_sign | gantry 2.55×1.55 m raw (cm) | L 14 m / H 5.5 m | ≈×0.05 | — | 3.6k / 2.4k | Road slab dropped. Pictogram atlas is generic EU, no brands (re-texture to SADC later) |
| `zesa_pole` | road_utility_pole | 4.0×18.0×0.9 m raw (cm) | H 9.5 m | ×0.53 | crossarm along X | 10.3k | Wooden pole with 2 crossarms and insulators. **Guy-wire fans (19 m) dropped**. Keep the existing LineRenderer catenaries |
| `start_gantry` | race_starting_line | 3.71×1.59 u truss arch | L 20 m (scale per track width) | ×5.4 | arch spans X | 4.2k | START banner kept. Ad panels are plain ZimYellow / KenteOrange (fictional sponsor TMP text on top) |
| `stadium_seats` | race_stadium_seats (+_lod1) | 2.09×1.14×13.37 m bleacher row | as is | ×1 | yaw 90 (faces −X) | 20.6k / 1.6k | Stack 3 tiers per grandstand block |
| `floodlight` | race_stadium_light | pole 27.1 m (cm), plus a 100 m ground plane (dropped) | H 27 m | ×0.01 | — | 17.7k (was 67.1k) | Lamp spheres clustered at a 12 cm cell (66.2k → 16.8k). No textures (flat materials) |
| `bush_{big,medium,small}_{1..5}` | veg_bush_pack | big 1.2–1.6 m, medium 0.9–1.1 m, small 0.55–0.65 m | as is | ×1 | — | 0.15–2.2k | LOD0 only. Its LOD1/LOD2/billboard rows sit 6 m off in z, so they cannot be a `lod1Path`. Ground plane and "Man ref" dropped |
| `dry_grass` | veg_dry_grass | 1.37×0.95×1.08 m (7 clumps) | as is | ×1 | — | 112 | Dry-season verge |
| `grass_green/mid/yellow` | veg_grass_pack | clumps ~0.8 m | as is | ×1 | — | ~108 each | Rainy-season verge |
| `rock_002…086` (8) | rock_lowpoly_rocks | ~1 m each (cm), 84 rocks | ×0.01 (×1.5–4 per placement) | S 0.01 | — | 150 each | 256² textures. Kopje boulders = scale 3–6 |
| `boulder_03/04/05/09` | rock_stylized_rocks | 0.9–2.2 m | as is | ×1 | — | 68–1.4k | Rounded granite |
| `pedestrian_1..6` | people_lowpoly_people2 | 1.00 m tall raw (cm scans, ×100) | H 1.72 m | ×1.72 | face +Z (verify) | 1.5k each | 18 untextured duplicates dropped. Static poses |
| `worker_walk` | people_construction_workers | T-pose bind 3.2 m (skinned) | H 1.75 m | — | face +Z | 7.2k | 1 rigged figure in hi-vis, one 9.7 s clip `TempMotion` (rotation/translation/scale plus morph weights). Legacy |

### 2.2 Phase 3 — Victoria Falls, Cape Town, wildlife, traffic

| Key | File (prepped) | Raw size | Target | Fit | Axis | Tris | Notes |
|---|---|---|---|---|---|---|---|
| `baobab` | tree_baobab_a | 7.0×6.0×6.8 m (juvenile, leafy crown) | H 18 m (Big Tree ×1.33 = 24 m) | ×3.0 | — | 40.2k | 4 BLEND leaf materials → set MASK 0.5 in the material if sorting flickers. Trunk capsule 1.6 m |
| `baobab_small` | tree_baobab_b | 6.75×4.64×6.45 m | H 13 m | ×2.8 | — | 27.4k | — |
| `candelabra` | tree_candelabra | 0.67×0.93×0.52 u | H 7 m | ×7.5 | — | 18.5k | *Euphorbia candelabrum*; flower cards BLEND |
| `palm_coconut` | tree_coconut_palm | 6.3×6.3×4.0 m (twin trunk) | H 12 m | ×1.9 | — | 6.6k | 15 × 1K textures: set the import to 512 |
| `palm_date` | tree_date_palm | 1.67×1.41×1.67 u (bush form) | H 5.5 m | ×3.9 | — | 29.7k | Wild-date-palm clump for the rainforest verge |
| `umbrella_pine` | tree_umbrella_pine | 8.1×8.0×8.3 m | H 12 m | ×1.5 | — | 13.2k | Leaves BLEND, set to MASK |
| `rockcliff` | rock_cliff | 2.39×5.09×3.95 m raw (cm) | H 25 m | ×4.9 (of m) | — | 7.2k | SandstoneWarm channel. Use several overlapping pieces, rotated |
| `bokaap_block` | building_mediterranean_kit | 10.9×9.0×6.3 m raw (cm), one 6-storey block | H 18 m | ×2 | verify | 13.9k | Facade textures cleaned to primer. 3 channels (plaster, stucco, gradient) → Bo-Kaap pastels plus Barrier white |
| `waterfront_row` | building_european_pack | 215×35.6×82.6 m (cm → ×0.01) | as is | S 0.01 | — | 19.1k | A whole SketchUp town (758 nodes named `group_N`), so it cannot be split reliably. Backdrop only (V&A Waterfront / Vic Falls town), no shadows |
| `yacht` | boat_frickies_yacht | 0.44×0.63×1.98 u | L 30 m | ×15 | bow +Z | 70.8k | Superyacht. Ensign → plain pennant. Heavy: 1–2 copies, cull 0.006 |
| `kiosk_painted` | building_kiosk_painted | 3.76×3.40×3.31 m | H 3.0 m | ×0.88 | verify | 289 | The "Rusty Kiosk", cleaned to primer and painted PlasterOchre (§0) |
| `civil_*` (9) | traffic_civil_service_pack | 4.2–10 m vehicles on a turntable layout | as is (m) | ×1, alignLongAxisZ | front unresolved (as Phase-1 traffic) | 6.0–12.7k | garbage truck, school bus, city bus, tow truck, road-service truck, post van, taxi, ambulance, fire truck. Police sedan dropped. Lettering decals blurred |
| `elephant` | animal_elephant | skinned (bind ~0.05 u) | H 3.2 m | — | — | 4.8k | Clips: Stand_01 (default), Loco_WalkSlow, Stand_00. 17 clips removed (attack, death, roar…) |
| `zebra` | animal_zebra | skinned | H 1.45 m | — | — | 2.1k | idleBreathe, walk |
| `lion` | animal_lion | skinned | H 1.2 m | — | — | 4.0k | Idle, Walk |
| `hippo` | animal_hippo | skinned | H 1.5 m | — | — | 6.6k | Idle, Walk, Eating |

Animals: the mesh bind poses are in 0.01-scaled bone space (the same cm armature trap as the Phase-1 crowd).
`PlaceAnimated` fits from `BakeMesh`, so the height rule still works. Keep `updateWhenOffscreen = true`, as the
inlined code does.

### 2.3 Brands and logos found and handled

| Asset | Found | Action |
|---|---|---|
| race_starting_line | Pepsi and Sprite boards | Replaced with flat colour |
| building_gas_station | "6twelve" (7-Eleven parody) logo and sign meshes, sign textures | Meshes dropped, textures blurred |
| traffic_honda_cb750 | HONDA tank badges, hub logo, period poster | Box-blurred |
| traffic_lct3000_truck | `Body_Badges` (fictional LCT) | Mesh dropped |
| traffic_town_bus | Destination-board lettering | Blurred |
| traffic_civil_service_pack | FIRE DEPT / AMBULANCE / POSTAL SERVICE / STOP decals, police livery | Decals blurred, police sedan dropped |
| car_ferrari_488_gt3 | Prancing horse, Scuderia shields, Goodyear Eagle tyres, Ferrari banner | Badge meshes dropped, 4 atlases blurred |
| car_mitsubishi_evo6 | Mitsubishi diamonds, LANCER, RALLIART | Badge meshes dropped, 4 atlases blurred |
| car_bugatti_chiron | BUGATTI badge, "B" rim caps, engine logo | Logo mesh dropped, badge blurred, rim centres blurred |
| car_toyota_gr_yaris | GR-FOUR / YARIS lettering, Toyota rim cap | Blurred |
| car_subaru_wrx_sti | SUBARU / WRX / STI decals on the livery atlas | All lettering atlases blurred |
| car_honda_civic_ek9 | Shields on the livery, tyre lettering | Box-blurred |
| car_porsche_cayman | Material named `brembo` (no logo texture; the model has a single atlas) | None needed |
| prop_urban_fence | Graffiti tags | Cleaned to primer |
| boat_frickies_yacht | National ensign | Plain pennant |

---

## 3. Mbare — replacement and placement table

Arc values follow `MbSectors`. Every model goes through `M(key, …)` or `SceneryAssets.Place`. Primitives are replaced
only when `UseModel(key)` is true, so the primitive fallback stays. **Walls: visuals only.** The collider ribbons from
`WallV` stay exactly where they are. Model walls are placed 0.05 m behind the wall face, without colliders (Prune
strips them).

| What | Key(s) | Where (sector / arc / side) | Count | Replaces | Notes |
|---|---|---|---|---|---|
| Long-distance buses at the Mbare Musika bus terminus | `town_bus` | Musika Straight, behind the grandstand (south), bays at arc 260–420, 15 m back | 6 (3 + 3, nose-in, 4 m pitch) | 4 of the 8 primitive kombis behind the stand | Paint: ZimYellow / TarpGreen / LanePaint through a flat body channel later. Roof racks stay primitive |
| Danfo-style minibuses | `danfo` | Kombi Rank (1250–1570, north); and behind the stand | 8 | Remaining primitive kombis, mixed with the Phase-1 `kombi` | `Livery()` colours. Mix about 50/50 with HiAce `kombi` so the rank does not read Lagos |
| Bakkie parked | `hilux` | Siyaso side street off the Market Chicane; and Flats / ZESA kerbside | 3 | — | Yaw 180 is already applied |
| Lorry parked | `lorry` | Market Chicane loading bay behind the market hall | 1 | — | TarpBlue body |
| Motorbike | `motorbike` | Kombi Rank kerb, Market Chicane stall row | 2 | — | Parked on its side stand |
| Wheelbarrows, vendor carts | `wheelbarrow`, `vendor_cart` | Market Chicane and Musika Straight stall rows (behind the durawall) | 6 + 3 | Primitive pushcarts | Keep-out 1.5 m from the wall face |
| Matapi flats (3 storeys) | `flats_brick`, `flats_jade` | The 2 Matapi Hairpin blocks (272, 36 / −46) and the 3 Flats / ZESA blocks | 3 per 36 m primitive block → about 15 | `Flats()` primitive boxes | Each 36 × 13 m footprint becomes 3 blocks side by side (10.3 + 11 + 10.3 m, 1.5 m gaps). Plaster channel: Ochre / Mint / Terracotta rotation. Keep the primitive balconies and laundry lines (they read as Matapi), moved 0.3 m out to the new facade |
| CBD skyline | `cbd_tower_1..9` | Backdrop, x −480…+250, z 660–770 | 26 (reuse 9 meshes, random yaw, scale 0.8–1.2) | The 26 `CBD Tower` boxes | Haze via the Skyline channel. No shadows, no LODGroup (always visible) |
| Mbare Musika hall | `market_hall_musika` | Market Chicane, `Place(S, "Market Hall", …)` at (40, 0, 300), yaw 20 | 1 | Primitive market hall shed | 19.8 × 27.9 m. Keep the MBARE MUSIKA banner gantry |
| Fuel station | `fuel_station` | Kombi Rank, north side near arc 1400, set back 12 m | 1 | — (new) | TMP "UBUNTU FUEL" on the canopy fascia (TERRAIN_RESEARCH §4) |
| Concrete barriers | `jersey` (+ `jersey_scan` at the S/F) | Every `MbWall.Jersey` run (Musika Straight, Matapi/Jacaranda/Kopje insides) | about 1,000 m / 1.8 m ≈ 550 | Jersey wall visual material | Hide the wall mesh renderer (keep the collider), or keep it and place the models flush. Instanced (SRP Batcher, staticBatch off) |
| Tyre walls | `tyre_stack`, `tyre_stack_old` | Every `MbWall.Tyre` run and the existing `TyreStacks()` spots | about 300 m → 0.75 m pitch ≈ 400 | Tyre wall visual and primitive stacks | Red/white tops: keep the CurbRed band on the primitive wall top |
| Durawalls | `durawall_panelstyle_a/b`, `durawall_post_concrete` | Every `MbWall.Durawall` run (Market Chicane, Kombi Rank, Flats / ZESA) | about 900 m / 4 m ≈ 225 panels + posts | Durawall texture wall visual | Height 2.57 m vs the 1.8 m collider: fine, because only the visual is taller. Mural wall: keep the existing mural primitive |
| Chain-link catch fence | `chainlink_fence_straight`, `chainlink_singkepost` | Rufaro / Stadium striped-wall run, on top of the wall | about 340 m / 3 m ≈ 115 | — (new) | Sits on the 1.0 m striped wall top |
| Robots (traffic lights) | `robot` (+ `robot_pedestrian`) | Rank Hairpin roundabout approach (one robot dark = §1.9), Market Chicane entry, Kombi Rank crossing | 5 + 2 | Primitive robots, if any | The mast arm must clear the road by more than 5.5 m. Place the pole outside the keep-out, arm over the verge only |
| Road signs | `sign_gantry`, `signal_pole` | Musika Straight before the Rank Hairpin (arc 480); Kopje Corner exit | 1 + 2 | — | Pictograms are EU-style; later, re-texture to SADC red/white |
| ZESA poles | `zesa_pole` | `Zesa()` positions (Kombi Rank 1280–1550 / 30 m, Flats / ZESA 1710–1980 / 32 m) | about 19 | Primitive pole + crossarm (keep the LineRenderer wires: hook them to the crossarm-tip offsets, ±1.6 m at 0.93 H) | Transformer every 4th: keep the primitive can |
| Start/finish gantry | `start_gantry` | S/F, `Start Gantry` | 1 | Primitive posts and beam (keep the 5 light pods, re-parented to the truss beam at 0.85 H) | Scale the X span to `pl + pr + 2` |
| Grandstand seats | `stadium_seats` | Musika Straight grandstand (s 212): 3 tiers × 7 modules (13.4 m); Rufaro bowl: 24 modules | 21 + 24 | The tier boxes (keep the tin roof and posts) | LOD1 at 1.6k beyond about 60 m. CrowdBlocks stay on top |
| Rufaro floodlights | `floodlight` | The 4 Rufaro corners plus 2 at the grandstand | 6 | Primitive floodlight towers | No shadows. Cull 0.003 means visible from about 1 km (landmark) |
| Verge scatter | `bush_*`, `dry_grass`, `grass_*`, `rock_*`, `boulder_*` | Every `MbRun.Verge` run (Rufaro), the kopje backdrop, behind walls everywhere | bushes about 120, grass about 600, rocks about 60 | Primitive shrubs and kopje boulders (keep the hill sphere) | Dry-season set: dry_grass + grass_yellow. Rocks at scale 3–6 for the Harare Kopje balancing rocks |
| Pedestrians behind walls | `pedestrian_1..6`, `worker_walk` | Behind the durawalls of the Market Chicane and Kombi Rank, on the Matapi walkways | 40 static + 6 animated | Some capsule spectators away from the stands | The keep-out rule applies. Workers: walk clip with a slow root slide script, or idle in place |
| Fruit boxes, tyres | `fruit_boxes`, `tyres_*` | Under the stall counters and beside stalls; Siyaso "garage alley" | 30 + 12 | Primitive crates and tyre piles | — |

Not placed in Mbare: `village_*` (optional), Phase 3 keys.

## 4. Savanna, Victoria Falls, Cape Town placements

| Track | What | Key(s) | Where | Count | Notes |
|---|---|---|---|---|---|
| Savanna | Baobabs | `baobab`, `baobab_small` | Among the acacias, 40–150 m off the track (`AcaciaAny` scatter slots, 1 in 6) | 8 | Trunk capsule only when within 25 m |
| Savanna | Candelabra trees | `candelabra` | On and beside the `Kopje()` rock piles | 10 | — |
| Savanna | Rocks | `rock_*`, `boulder_*` | Replace the primitive Kopje spheres (keep the colliders' positions) | about 30 piles | Scale 2–5 |
| Savanna | Bushes, dry grass | `bush_*`, `dry_grass` | Verge scatter 6–40 m | 150 + 400 | — |
| Savanna | Wildlife backdrop | `elephant` ×3, `zebra` ×8, `lion` ×2, `hippo` ×0 | 120–400 m away (zebra herd and elephants on the far plain, lions under one acacia) | 13 | Animated Legacy (idle default). Never near the track. Counts small (skinned) |
| Victoria Falls | Big Tree | `baobab` at scale 1.33 (24 m) | Replaces `Baobab(24f, 7f)` in Big Tree Esses and `Baobab(19f, 5.5f)` in Kalahari West | 2 | Keep the primitive as LOD1 through `extraLod1` |
| Victoria Falls | Palms | `palm_coconut`, `palm_date` | Replace `Palm(h)` in the Rainforest scatter (30 % of slots) and Falls View Hairpin | about 40 | Date palm on the near verge, coconut further back |
| Victoria Falls | Gorge cliffs | `rockcliff` | Batoka Gorge rim beyond the trench, below the road (rotated, scaled 1–2.5) | 12 | BasaltWet / Basalt channel colour instead of SandstoneWarm |
| Victoria Falls | Wildlife | `elephant` ×2 (Mopane Flats, far side), `hippo` ×3 (Zambezi above the falls, in the water) | far backdrop | 5 | TERRAIN_RESEARCH §2.8: no "safari theme park", so keep it to these |
| Cape Town | Umbrella pines | `umbrella_pine` | Replace `Pine(h)` along the Waterfront Straight, Signal Hill Switchbacks and Chapman's approach | about 30 | — |
| Cape Town | Bo-Kaap | `bokaap_block` | Upper Bo-Kaap (behind the 2-storey terrace row) and Signal Hill lower slope | 6–10 | **The terraces themselves stay ProBuilder** (2 storeys, as the research describes). The 6-storey kit is wrong for the Bo-Kaap street front. Paint: BoKaapPink/Blue/Green/Yellow/Purple/Red rotation. Keep the mosque and kramat out of crash zones |
| Cape Town | Waterfront backdrop | `waterfront_row` | North of the Waterfront Straight, behind the quay, z beyond the clock tower | 1–2 | No shadows. 215 m wide |
| Cape Town | Yacht | `yacht` | Moored at the quay beside the existing boats | 1 | 70.8k tris: one only, cull 0.006 |
| Cape Town | Chapman's cliff | `rockcliff` | Seaward face below the cliff road, and the rock-fall shelter side | 10 | SandstoneWarm / Granite (lower) |
| Cape Town | Traffic | `civil_school_bus`, `civil_taxi`, `civil_postvan`, `civil_citybus` | Waterfront parking | 4 | Optional |
| Cape Town | Kiosk | `kiosk_painted` | Waterfront food stalls | 2 | BoKaap colours |

## 5. Cars — garage roster and AI liveries

All cars use **the same physics**. `EnsureCarConfig` copies GT3R.asset into every car's config. Only id, display name
and model differ.

- **Garage:** add a CAR row to the Garage screen (MainMenu `Screen.Garage`). It cycles `Phase23Assets.GarageRoster` (13 cars) and stores the choice in `GameSession.CarId`.
- **Player-car build:** the scenes are pre-built, so the build must bake one player-car prefab per roster id. Use `BuildCar(…, isPlayer: true, prof: Cars[id])`, saved as `Assets/Generated/CarPrefabs/<id>.prefab`. A small runtime spawner swaps the player car's `Body` visual and wheel pivots for the prefab matching `GameSession.CarId`. The Rigidbody, colliders and config stay; the wheel radius comes from the rig.
- **AI liveries:** `AiCarByCode` keeps the 5 Phase-1 cars. For more variety, grid slot `i` may take `Phase23Assets.AiCarForSlot(i, raceSeed)`. That covers 7 extra models, all running the same GT3R config.

| Car | Key | File | Raw size | Real length | Wheel rules (tyre first) | Wheels in file | Paint slot | AI hide | Tris | Notes |
|---|---|---|---|---|---|---|---|---|---|---|
| Ferrari 488 GT3 | `f488` | car_ferrari_488_gt3 | 0.02×0.01×0.05 u (RR3 rip, tiny units) | 4.71 m | `node:LOD_A_TYRE`, `node:LOD_A_WHEEL`, `node:LOD_A_ROTOR` | **Separate** (4 tyre nodes `LOD_A_TYRE{,_REAR}_mm_tyre{,1}`, 4 wheels, 4 rotors), plus 4 calipers (stay on the body) | `phong4` (exterior) | `LOD_A_INT_`, `LOD_A_INTERIOR` | 50.0k | ⚠rip. 12 badge/bonnet-cam nodes dropped |
| Bugatti Chiron | `chiron` | car_bugatti_chiron | 3.11×0.84×1.53 u (long axis X) | 4.54 m | `mat:Tire`, `mat:Rims`, `mat:Brake_rotor` | **Separate** nodes `Wheel-FL/FR/BL/BR` (Tire + Rims) and `Brake_rotor_*`. Calipers stay | `Body` | `Steering-wheel`, `Seats`, `Interior` | 97.3k | The heaviest. LiteStrip it hard on AI. Front axis is found from the wheels (BuildVisual), so the X-long layout is fine |
| Toyota GR Yaris | `gryaris` | car_toyota_gr_yaris | 7.64×5.52×15.39 u, off-origin (−79, −46) | 3.995 m | `mat:Whbody…10041Mtl` | **Merged**: all 4 wheels in one mesh (`Object_9`, 5.9k), split by quadrant like the R34/E36 | `Intbody`, `Bonnet` | — | 26.4k | ⚠rip. Baked emissive removed (it would glow). Number plate hidden |
| Honda Civic EK9 | `ek9` | car_honda_civic_ek9 | 1.25×0.91×2.82 m (stylised, short) | 4.18 m | `node:WHEEL_` | **Separate** `FLWHEEL_2`, `FRWHEEL_5`, `RLWHEEL_4`, `RRWHEEL_6` | none (keeps its yellow livery) | — | 3.4k | Stylised low-poly. Scaling ×1.48 to 4.18 m makes it tall. Consider length 3.9 |
| Subaru WRX STi | `wrx` | car_subaru_wrx_sti | 7.15×5.27×17.08 u | 4.35 m | `mat:Subarugc…wh0031Mtl` | **Merged** (one 6.9k wheel mesh) | none (livery blurred; add `Bodyunrefunblend11Mtl` for a solid paint) | — | 17.5k | ⚠rip. Body BLEND → OPAQUE, emissive removed |
| Mitsubishi Evo 6 | `evo6` | car_mitsubishi_evo6 | 0.02×0.01×0.04 u (RR3) | 4.35 m | `node:LOD_A_TYRE`, `node:LOD_A_WHEEL`, `node:LOD_A_ROTOR` | **Separate** (4 + 4 + 4) | `material` (exterior) | `LOD_A_INT_`, `LOD_A_INTERIOR` | 75.8k | **⚠rip (Real Racing 3 naming)**, not flagged in ASSET_LIST. Badges and bonnet cam dropped |
| Porsche Cayman 987 | `cayman` | car_porsche_cayman | 1.96×1.27×4.50 m | 4.35 m | `mat:llantas` (tyres), `mat:rines`, `mat:tapa_rines`, `mat:frenos` | **Merged per axle set**: each material mesh holds all 4 corners (`BBS_STYLE04…`), split by quadrant | `carroceria` | `KIT00_INTERIOR` | 61.6k | ⚠rip (NFS). `brembo` calipers stay on the body |

Wheel risks:
- Chiron and Cayman: the `Brake_rotor`/`frenos` discs are smaller than the tyre (Chiron rotor 0.26 vs tyre 0.50 raw), so BuildVisual's `near` test (within 1.15 × the tyre radius of the hub) keeps them on the wheel pivot. The Chiron/Cayman `aiHide` tokens (`Seats`, `Interior`, `KIT00_INTERIOR`) are node-name substrings. If a token matches nothing, it is harmless.
- RR3 models (Ferrari, Evo) contain `BONNETCAM_*` duplicates. They are dropped in prep. If any remain, add `"BONNETCAM"` to `hide`.
- After import, run one `BuildCar` per new profile and read the `car …` log line. It should report 4 corners and a radius of 0.30–0.36 m.

## 6. Performance (Mbare: 13.5 ms p95, 2.82 M tris; budget p95 ≤ 16.7 ms)

The cost is per placement, at the counts in §3. "In view" is the typical chase-camera frame, after culling and LOD.

| Group | LOD0 tris each | Count | Scene total | In view (estimate) | Cull height / distance |
|---|---|---|---|---|---|
| Town buses | 55.5k / LOD1 10.5k | 6 | 333k | about 30k (2 at LOD1) | LOD1 < 0.12 (≈ 70 m), cull 0.01 (≈ 800 m) |
| Danfos | 40.9k / 18.1k | 8 | 327k | about 55k | LOD1 < 0.10 (≈ 30 m) |
| Flats (brick/jade) | 3.6–4.0k | 15 | 57k | 30k | cull 0.01 |
| CBD towers | 0.55–1.0k | 26 | 20k | 20k | never |
| Jersey | 36 | 550 | 20k | 6k | 0.02 |
| Tyre stacks | 960–2.5k | 400 | 480k | about 60k | 0.015 (≈ 60 m) — **the biggest risk**. Use `tyre_stack` (960), not `_old`, for runs. Expect +150 draw calls before SRP batching |
| Durawall panels | 840 | 225 | 189k | 40k | 0.015 |
| Chain-link | 240 | 115 | 28k | 10k | 0.015 |
| ZESA poles | 10.3k | 19 | 196k | 40k | 0.008 — the pole is detailed (bolts). Decimate (cell 2 cm) if over budget |
| Stadium seats | 20.6k / 1.6k | 45 | 926k LOD0 | about 120k (most at LOD1) | LOD1 < 0.05 |
| Floodlights | 17.7k | 6 | 106k | 70k | 0.003 |
| Market hall, fuel station, gantry, robots, signs | 3.6–4.6k | about 12 | 50k | 25k | — |
| Vegetation + rocks | 0.1–2.2k | about 780 | about 250k | about 60k | 0.02–0.04 (grass ≈ 25 m) |
| People (static + animated) | 1.5k / 7.2k skinned | 46 | 103k | 30k (+ 6 skinned) | 0.03 |
| Props (barrows, carts, boxes, tyres, bike, bakkie, lorry) | 0.2k–37k | about 60 | 230k | 40k | 0.02 |
| **Removed primitives** | — | — | about −150k (flats, CBD boxes, poles, tier boxes, stacks) | −60k | — |
| **Net** | | | **≈ +3.3 M scene / ≈ +0.55 M in view** | | |

**Estimate:** Mbare would go from 2.82 M to about 3.4 M triangles in UnityStats (in view), with about 250–350 extra
draw calls before the SRP Batcher. Phase 1 measured that triangles cost little at this level (13.5 ms at 2.82 M). The
expected p95 is **about 15–16 ms**: inside 16.7 ms, but with under 1 ms of headroom.

In priority order if the profile goes over:
1. Tyre walls: use `tyre_stack` at a 1.0 m pitch, merge each wall run into one static mesh (`staticBatch` true for that key), or keep the primitive tyre wall beyond 60 m.
2. ZESA pole: decimate (add a `zesa_pole_lod1` preset, cell ≈ 4 cm).
3. Stadium seats: LOD1 at 0.08 instead of 0.05.
4. Danfo: a lower LOD1 (cell 0.05 u ≈ 10k tris).
5. Grass: cull at 0.05.

Savanna, Victoria Falls and Cape Town add less: at most 150–300k in view, mostly trees. Two items need care:
- **Yacht (70.8k):** place 1.
- **Baobab (40k) and date palm (29.7k):** keep them out of the first 30 m, or LOD them to the old primitive through `extraLod1` (the Phase-1 acacia pattern).

Cars: the Chiron (97k) and Evo 6 (76k) as AI add about 120k each before LiteStrip. Limit the extra AI liveries to 2 per race.

## 7. Open items

- **Front/back to verify in the first screenshot:** wheelbarrow, vendor cart, market hall, fuel station, flats (assumed +Z), the civil vehicles, pedestrians.
- **Worker clip:** check that `TempMotion` is a walk, not an idle. If it is a T-pose shuffle, use the baked-pose path.
- **Leaf alpha:** the BLEND leaf materials (baobab, pine, candelabra flowers, date palm fronds) should be switched to MASK 0.5 after import, as the jacaranda was.
- **Sign gantry atlas** is EU-style: re-texture to SADC.
- **Hilux** is black (texture). If a colour is wanted, use a flat paint channel.
- **Local review:** a Harare resident should look at the bus terminus and the Matapi replacement (TERRAIN_RESEARCH §4).
- **Licences:** before any sale, the ⚠rip cars (Ferrari, Evo 6, GR Yaris, WRX, Cayman) must be replaced, and all real-brand shapes de-badged or licensed.
