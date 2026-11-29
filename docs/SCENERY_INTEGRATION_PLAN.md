# Sunscar Run — Sketchfab scenery integration plan (2026-11-29)

Prepared while another agent owns the Editor (car integration). Nothing here has run in Unity yet. Everything was
measured from the glb files with Python (JSON chunk + vertex data, node transforms and skinning applied), and checked
with flat-shaded renders made outside Unity.

**Deliverables**

| File | What it is |
|---|---|
| `AgentScripts/Staging/Scenery/SceneryAssets.cs` | Static helper. Paste it into `BuildScene.cs`, because `script run` compiles one file. It compiles with C# 9 against the project's Unity 6000.3.29f1 assemblies, both on its own and pasted together with `BuildScene.cs`. That check used Unity's bundled Roslyn `csc`, not the Editor. |
| `AgentScripts/Staging/Scenery/prep_jacaranda.py` | Writes static copies of the 130 MB jacaranda, with the purple bloom recolour (§1.1). |
| `AgentScripts/Staging/Scenery/prep_retexture.py` | Repaints the textures of the township modules, kiosk and crowd to a clean primer (§3). |

Run both Python tools with `python3 -I`. They need numpy and Pillow. They write new files and never change
`SketchfabStaging/`.

---

## 0. Summary and blockers

1. **`tree_jacaranda.glb` should not be imported as it is.** 125 of its 130 MB is an Alembic wind bake: 249 morph
   targets × 41,419 vertices, driven by a 250-key weights clip. glTFast would make every tree a
   249-blend-shape SkinnedMeshRenderer. Use `prep_jacaranda.py` instead. It writes `tree_jacaranda_static.glb`
   (5.9 MB, 32,003 tris) and `tree_jacaranda_lod1.glb` (4.8 MB, 11,726 tris). Both are tested.
   - **The source tree reads lime-green, not purple.** The crown is lime leaf fronds plus a few purple petal cards. `--bloom` recolours the fronds to `Palette.Mbare.Jacaranda` / `JacarandaLight`.
   - **The source tree is short and wide:** 5.38 × 3.00 × 2.57 m, and the crown underside is at 0.29–0.41 of the height. Fitted to 10 m (×3.34), the crown is 18 m wide, with its underside at 2.9–4.1 m (§5.3).
2. **The male jogger pants in `people_casamance_pair.glb` (node `Object_610`) are broken.** Their vertex positions in the file are corrupt: they span 17 m in bind pose and in every clip. The table always hides them, and the plan puts the male vendor behind a counter. Because of those pants, the whole file's bounds read 12.6 × 18.4 × 9.2 m.
3. **`prop_fruit_market_stall.glb` is in centimetres and off-origin.** Raw it is 372 × 213 × 313 units, centred at (−81, 522). If you place it unfitted it will be about 370 m wide. `SceneryAssets` always fits it.
4. **The kombi carries real brand marks.** Its `BADGE CHROME` mesh is the Toyota emblem and the HIACE lettering, which breaks TERRAIN_RESEARCH §1.8 ("no real logos"), so it is always hidden. The front-right wheel is posed steered (~22°) and cambered, so `KombiWheels` squares all four wheels.
5. **The kiosk window shows real brands.** Its `vitea` texture is a photo of a magazine wall with Cyrillic and real brands. `prep_retexture.py --preset kiosk` blurs it.
6. **The crowd atlas is very dark.** `--preset crowd` lifts it. The only clip is a 1.2 s walk-in-place, so the default is a baked static pose plus the existing `Crowd` bob.
7. **Every pack needs sub-object extraction.**
   - Modular Slums: 36 modules in 7 stacked columns. The ground floor sits at y −1.
   - Market Props: 3 stalls under one `Market` node, with nodes named `polySurfaceNNN` only.
   - Traffic: 10 cars on a 19.3 m turntable disc. Wheel names repeat across cars.
   - Crowd: 18 figures, all driven by one clip.

   `SceneryAssets` handles all of this from its table.
8. **Renderer budget.** Each import has many renderers: kombi 27, fruit stall 205, market pack 371. `SceneryAssets` bakes each key into one mesh (a submesh per material and paint channel), so each placement is 1 renderer. With that, the 2,500-renderer budget (GAME_DESIGN_PLAN §2.8) is safe.
9. **Triangles are the real cost.** If every tree drew LOD0, Mbare would gain about +1.66 M static tris; with LODs it is about +0.5–0.7 M in UnityStats (§5). Mbare is already over the old 1.5 M clause (T09 note, frame time fine). Use LOD1 and the culling heights, and keep `--leaf-keep 0.6` in reserve.

Nothing is unusable. Wrong scale: the fruit stall (cm) and the traffic pack (root scale 0.00089, already 1:1 in metres
after import). Wrong pivot: the slums (y −1), the market pack and the fruit stall. `SceneryAssets` fixes all of these
from vertex bounds.

---

## 1. Per-asset inspection

Conventions:
- Sizes are W (x) × H (y) × D (z) in metres. They are measured from vertices after all node transforms (and skinning for people), in glTF space after the Sketchfab Z-up→Y-up root.
- glTFast imports by negating X (`Jobs.cs: tmp.x *= -1`), so +Z (front) stays +Z in Unity.
- Accessor min/max boxes overestimate rotated parts. For example the kombi wheel box says y −0.24, but the real vertices give −0.01. All sizes below use vertices.

| Asset | Real size raw (m) | Scale → target | Fitted size | Pivot | Tris | Textures | Materials / notes |
|---|---|---|---|---|---|---|---|
| tree_jacaranda (prepped static) | 5.38 × 3.00 × 2.57 | ×3.34 → H 10 m (brief said 10–12; 11 m = ×3.67, 19.7 m wide) | 18.0 × 10.0 × 8.6 | trunk base at origin ✔ (bbox centre is (0.36, −0.15)) | 32,003 (crown 28,845 = 6,288 alpha cards; trunk 3,158); LOD1 11,726 | 3 × 1024² PNG (4.2 MB) | crown MASK 0.5, double-sided; bark with normal map. Source: specGloss + 249 morphs + 10.4 s clip + an animated empty `Object_4` |
| tree_acacia | 12.80 × 6.90 × 10.39 | ×1.159 → H 8 m | 14.8 × 8.0 × 12.0 | trunk base at origin ✔ | 8,123 (bark 7,195 + 928 branch cards) | 6 × 1024² PNG (7.5 MB) | bark OPAQUE, branches MASK. Crown underside 0.42–0.50 H (3.4 m at 8 m) |
| kombi_toyota_hiace | 2.28 × 1.92 × 4.74 (incl. mirrors) | ×0.991 → L 4.7 m | 2.26 × 1.90 × 4.70 | base centre ✔ (min y −0.01) | 17,910 (27 meshes; badge 1,904 hidden → 16,006) | none | 18 colour materials: `base` = body (grey 0.38) → livery; `secondary` / `bottom_black` black; glass BLEND (clearcoat/transmission ext.). Wheel nodes `front right wheel`, `rear right wheel`, `front left wheel.002`, `rear left wheel`. Front = +Z |
| traffic_generic_cars (pack) | 19.3 × 1.76 × 19.3 (10 cars round a disc) | ×1 (root scale 0.00089 already in the prefab) | per car, below | cars off-origin, rotated | 69,312 total | 39 × 1024² (body colour baked: cyan, blue, yellow, red, olive, green, mustard, red, black, pale teal; no logos, a "4X4" decal) | 41 materials. `Cylinder001` = turntable disc, hidden |
| building_modular_slums | 17.30 × 7.79 × 8.15 (whole display) | ×1.35 per module (2 m → 2.7 m storeys) | per module, §1.2 | **not base**: ground floor at y −1…1 | 16,661 | 36 × 512² base colour (JPEG/PNG) + 6 × 512² metal-rough | 36 materials, one per module (atlas: walls, door, windows, shutter all in one). Facades face +Z |
| building_kiosk_90s | 5.59 × 4.28 × 5.98 | ×0.70 → H 3.0 m | 3.92 × 3.00 × 4.19 | base y 0 ✔, centre z +0.34 (recentred) | 1,668 | 1 × 1024² + 6 × 512² + 1 × 128×256 | `hots3` plaster walls, `met2` blue rusty corrugated, `met4` rust-striped corrugated, `metall` door, `material` weathered planks (top), `vitea` magazine-wall photo (Cyrillic + brands), `win_transA__trans` glass 45 %. Serving windows face +Z |
| people_low_detail_crowd | 8.64 × 1.88 × 4.87 (block of 18) | ×0.96 → 1.75 m figures | figures 1.71–1.86 m, rows 1.64 m pitch | figure feet at y 0 ✔ | 10,254 (500–648 per figure) | 1 × 512² atlas (very dark) | 1 material. 18 skins × 16 Mixamo joints; 1 clip `Scene` 1.2 s walk-in-place (hips bob 5 cm). Faces +Z (toes at +z) |
| people_casamance_pair | F: 0.51 × 1.82 × 0.64, M: 1.81 tall (pants excluded) | F ×0.93 → 1.7 m; M ×0.95 fixed | — | feet at y 0, F at x +0.46, M at x −0.52 | 7,225 (F 3,961, M 3,264, of which pants 668) | 4 × 1024² + 1 × 512² + 1 × 1024² (JPEG/PNG) | 9 **unlit** materials (KHR_materials_unlit, flat PS2 look). 2 skins × 566 joints (face rig). Clips: `Armature(.F)\|look around fix` 2.37 s and `…idle bored fix` 13.37 s, per figure |
| prop_fruit_market_stall | 3.72 × 2.13 × 3.13 (**cm**: 372 × 213 × 313 units) | ×0.01128 → H 2.4 m | 4.19 × 2.40 × 3.53 | off-origin (−81, 522 cm), base −6 cm | 19,656 (205 meshes) | 1 × 1024² | 1 material (`lambert3`). Produce counter faces **−Z** → yaw 180 |
| prop_market_props | 22.41 × 5.32 × 5.74 (3 stalls) | ×0.53–0.55 → H 2.6 m | per stall, below | stalls at x −7.5 / +0.8 / +8 | 28,470 (371 meshes) | none | 15 colour materials (Green, Blue, Dark_Red, Fish, Gold…). Counters face −Z (awnings tilt that way) → yaw 180, verify |

### 1.1 Jacaranda: what `prep_jacaranda.py` does

```
python3 -I AgentScripts/Staging/Scenery/prep_jacaranda.py SketchfabStaging/tree_jacaranda.glb \
    Assets/SunscarRun/Art/Environment/TreeJacaranda --bloom            # add --leaf-keep 0.6 if tris are tight
```

- Drops the 249 morph targets, the weights clip and the animated empty `Object_4`.
- Bakes all node transforms into the vertices: metres, +Y up, trunk base at the origin.
- Converts KHR_materials_pbrSpecularGlossiness to metallic-roughness, so glTFast uses its default URP shader graph.
- Changes the crown from BLEND to MASK (cutoff 0.5). That removes sorting fights between 26 overlapping trees and makes shadows cut-out.
- `--bloom` recolours the lime frond block of the crown atlas (top-right 26 % × 66 %) to lavender, keeping the luminance ramp. Twig moss elsewhere stays green.
- LOD1 keeps 30 % of the crown cards (random, seeded 2626). Tested: 32,003 → 11,726 tris.
- Measured run (scratchpad): `tree_jacaranda_static.glb` 5.86 MB, `tree_jacaranda_lod1.glb` 4.81 MB, 93,294 texels recoloured. The renders show a purple crown.

### 1.2 Modular Slums modules (node names; one material each, `material`…`material_35`)

The pack is a display of **7 stacked buildings (columns A–G)**, 2 m modules, stepping back in z as they rise:
- ground floor: y −1…1, z ≈ +1…+3
- first floor: y 1…3
- second floor: y 3…5

| Column | Nodes (tris) | What they are | Use? |
|---|---|---|---|
| A (x ≈ 0) | A6_30 (644) roller-shutter lock-up · A5_31 (12) flat slab · A4_32 (239) door + windows room · A3_33 (140) roof deck with gutter · A2_34 (636) room with **satellite dish** · A1_35 (156) corrugated roof | shop + 3-storey block | ✔ `township_shop` (A6+A5), `township_block_a` (all) |
| B (x ≈ −2.5) | B5_25 (364) door with curtain + front steps · B4_26 (140) deck · B3_27 (148) room · B2_28 (5,836) dense cage grille window · B1_29 (526) roof slab + water tank + cable | house | ✔ `township_house_steps` (B5 only). ✘ B2 (heavy grille reads as a cage, 5.8k tris) |
| C (x ≈ 2.5) | C5_20 (187) door + window, colourful · C4_21 (156) corrugated roof · C3_22 (428) windows + downpipe · C2_23 (12) slab · C1_24 (108) rooftop shelter | house + 2-storey block | ✔ `township_house` (C5+C4), `township_block_c` |
| D (x ≈ −5) | D5_15 (324) barred door · D4_16 (12) 6.2 m slab · D3_17 (420) open balcony room · D2_18 (234) room · D1_19 (364) corrugated roof | — | ✘ D4 overhangs 4 m (reads unfinished) |
| E (x ≈ 5) | E5_10 (231) · E4_11 (48) parapet ring · E3_12 (151) · E2_13 (140) · **E1_14 (180) open skeleton frame** | — | ✘ E1 reads as a ruin |
| F (x ≈ −7.5) | F6_4 (776) door + security gate + step · **F5_5 (227) box with gaping holes** · F4_6 (364) corrugated · F3_7 (48) parapet · F2_8 (312) two windows · F1_9 (156) corrugated | house | ✔ `township_house_gate` (F6 only). ✘ F5 |
| G (x ≈ 6.5) | G4_0 (2,358) shop: grille window + roller shutter · G3_1 (140) long slab · G2_2 (116) louvre window room · G1_3 (328) **arched windows + parapet** | 3-storey block | ✔ `township_block_g` |

Composite sizes at ×1.35 (W × H × D):
- `township_shop` 2.97 × 2.73 × 3.42 (656 tris)
- `township_house` 2.77 × 2.85 × 2.88 (343)
- `township_house_gate` 2.70 × 2.71 × 3.29 (776)
- `township_house_steps` 2.70 × 2.71 × 3.17 (364)
- `township_block_a` 3.41 × 8.97 × 8.67 (1,827)
- `township_block_c` 3.14 × 8.25 × 8.44 (891)
- `township_block_g` 2.97 × 8.34 × 8.82 (2,942)

They are narrow. Place them in pairs or rows to make a 5–6 m frontage.

### 1.3 Market Props stalls (all under `RootNode/Market`, node groups `polySurfaceNNN`)

| Key | polySurface ids | glTF x range | Raw size | Tris | Content |
|---|---|---|---|---|---|
| `market_produce` | 433–435, 440–480, 500–511, 544–649 | −11.2…−3.9 | 7.30 × 4.77 × 5.18 | 19,422 | teal-blue canopy, crates of produce (Green/Orange/Gold/Red) |
| `market_fish` | 436–439, 481, 499, 512–543, 650–651 | −2.8…+4.5 | 7.21 × 4.74 × 4.29 | 5,732 | maroon (`Dark_Red`) canopy, fish (`Fish`, `Grey_Brownfish`) on a table |
| `market_pottery` | 482–498 | +5.0…+11.2 | 6.24 × 4.90 × 4.29 | 3,316 | green canopy, dark-teal jars/pots (`Material.026`), baskets |

At H 2.6 m (×0.53–0.55) each stall is about 3.3–4.0 m wide and 2.3–2.8 m deep. Ids are matched by node name, so they
survive glTFast's X flip.

### 1.4 Traffic pack cars (keep the body node + the wheel nodes nearest to it; pack yaw = long axis vs +Z in glTF)

| Key | Body node | L × W × H (m) | Pack yaw | Tris body + wheels |
|---|---|---|---|---|
| car_compact | `Compact Body` | 3.26 × 1.61 × 1.31 | −37° | 5,101 + 2,156 |
| car_coupe | `Coupe Body` | 4.24 × 1.88 × 1.28 | −72° | 4,082 + 1,940 |
| car_hatchback | `Hatchback Body` | 3.96 × 1.74 × 1.36 | 35° | 4,540 + 2,268 |
| car_minivan | `minivan body` | 4.61 × 1.87 × 1.76 | −108° | 4,994 + 2,456 |
| car_offroad | `Offroad Body` | 3.94 × 1.96 × 1.57 | −108° | 4,334 + 2,168 |
| car_pickup | `Pickup Body` | 5.18 × 2.07 × 1.70 | 0° | 4,582 + 2,336 |
| car_sedan | `Sedan Body` | 4.36 × 1.94 × 1.34 | 0° | 4,754 + 2,368 |
| car_sport | `Sport body` | 3.91 × 1.77 × 1.04 | −36° | 3,856 + 2,412 |
| car_suv | `SUV Body` | 4.61 × 2.07 × 1.73 | −72° | 5,615 + 2,336 |
| car_wagon | `Wagon Body` | 4.38 × 1.95 × 1.38 | 35° | 4,614 + 2,368 |

- Wheel node names repeat across cars (`Wheel_E` ×2, `Wheel_A` ×2, `Wheel_G001` ×2), so wheels are assigned to the nearest body by centre distance.
- `alignLongAxisZ` turns each car so its length runs along Z. Front or back is not resolved. For parked cars that is fine; check with one screenshot and add 180° if it matters.

### 1.5 Crowd figures (`Armature.NNN` per figure, mesh under `Armature.NNN/Object_*/Object_*`)

| Key | Armatures | Row z (glTF) |
|---|---|---|
| `crowd_row_front` | .007–.012 | ≈ 0 |
| `crowd_row_mid` | .001–.006 | ≈ −2.2 |
| `crowd_row_back` | .013–.018 | ≈ −4.4 |

- Each row is 6 different figures, 1.64 m apart, 8.6 m long.
- A two-row block (front + mid, the second row offset 0.8 m back and 0.8 m sideways) is 12 people on 8.6 × 1.6 m. The primitive blocks are 20 people on 7.4 × 1.6 m.
- `people_casamance_pair`: female = everything under `Armature.F` (meshes `Object_15…28`); male = everything under `Armature` (meshes `Object_604…615`, pants `Object_610` hidden).

---

## 2. Import settings (glTFast 6.21, `com.unity.cloud.gltfast`)

Import each file into `Assets/SunscarRun/Art/Environment/<Folder>/`. Add a `CREDITS.txt` per folder, the same
pattern as `Art/Vehicles/*`; `SceneryAssets.Credits()` also returns the lines for the in-game credits.

| Folder / file | Source → how |
|---|---|
| `TreeJacaranda/tree_jacaranda_static.glb`, `tree_jacaranda_lod1.glb` | `prep_jacaranda.py … --bloom` (§1.1). **Do not import the 130 MB original.** |
| `TreeAcacia/tree_acacia.glb` | copy |
| `Kombi/kombi_toyota_hiace.glb` | copy |
| `TrafficCars/traffic_generic_cars.glb` | copy |
| `Township/township_modules.glb` | `prep_retexture.py SketchfabStaging/building_modular_slums.glb …/Township/township_modules.glb --preset slums` (5.5 MB). The asset name leaves out "slums"; the credit keeps the original title. |
| `Kiosk/building_kiosk_90s_clean.glb` | `prep_retexture.py … --preset kiosk` (1.4 MB) |
| `Crowd/people_low_detail_crowd_bright.glb` | `prep_retexture.py … --preset crowd` (1.9 MB) |
| `VendorsCasamance/people_casamance_pair.glb` | copy (17 MB) |
| `MarketStall/prop_fruit_market_stall.glb` | copy |
| `MarketProps/prop_market_props.glb` | copy |

Then run `SceneryAssets.ConfigureImporters()` once, through a scratch `script run` or pasted into `BuildScene`. Through
`SerializedObject` it sets `importSettings.animationMethod`:
- people (crowd, casamance): Legacy (1). The clip then auto-plays, and `AnimationClip.SampleAnimation` can pose the crowd for baking.
- everything else: None (0).

It reimports only what changed. Leave `nodeNameMethod` at the car default (OriginalUnique): every token in the table
is a unique node name.

---

## 3. Respectful depiction (TERRAIN_RESEARCH §1.8 and §4)

The rules applied:
- Show commerce, colour and pride.
- No trash, no decay, no "burnt-out" set dressing.
- No real logos or brands.

**Township modules ("Modular Slums").** Of the 36 base-colour atlases, about 55 % of the area is baked black (interiors and box tops) or grime. Several are visibly stained or rusted:

| Texture (image) | Module | What it shows |
|---|---|---|
| `material` (img 0) | G4 | stained concrete + rust |
| `material_8` (8) | F2 | weathered planks |
| `material_25` (25) | B5 | streaked concrete |
| `material_34` (38) | A2 | grimy concrete |
| 15, 18, 20, 22, 27, 28 | various | brick with dirt |
| 1, 7, 13, 26, 36 | roofs | rusty corrugated |

- A colour multiply on these gives muddy walls. `prep_retexture.py --preset slums` turns all 36 base-colour images into a clean near-white primer: grayscale, median 3, a flat base where surfaces go to 0.92 and openings stay dark, plus 60 % of the high-pass detail. Panel lines, doors, shutters and corrugation stay; low-frequency stains and rust go.
- `SceneryAssets` then tints each module with a Palette colour (plan below).
- Checked on the outer shells: about 80 % of each ground module's outer area is light primer, and the dark rest is the box top or bottom.

Excluded modules, which read as decay or a cage:
- **E1_14** (open skeleton frame)
- **F5_5** (box with holes)
- **B2_28** (cage grille, 5.8k tris)
- **D4_16** (bare 4 m slab overhang)

Recolour plan (from `Palette.Mbare`; the walls stay bright and every shop gets a painted band):

| Part | Colours |
|---|---|
| House walls | PlasterOchre / PlasterTerracotta / PlasterMint, plus ZimYellow, TarpBlue, TarpGreen for a painted-shop look (TERRAIN_RESEARCH §1.7 "painted shop signs on yellow, red or blue bands") |
| Shop fronts (`township_shop`, roller shutter) | ZimYellow, TarpRed, TarpBlue, TarpGreen. Add the existing `MbText` fictional sign above: "TINO'S TUCKSHOP", "AIRTIME * BREAD", "MAI RUDO SPAZA" |
| Roofs and slabs | TinGalv (clean galvanised). Use at most 1 in 4 roofs in TinRust, so the street does not read as rusted |
| Boundary walls (keep the primitive painted walls from `MbDress`) | ZimYellow / TarpBlue / TarpGreen |

The `channels` in the table are per module: walls, then roof. `Place(key, …, paints: new[]{ wall, roof })`.

**Kiosk.**
- The primer preset cleans `hots3`, the rusty `met2`, the rust-striped `met4`, the door `metall` and the planks `material`.
- It **blurs `vitea`**, the magazine wall photo with Cyrillic text and real brand covers. The colour blobs read as a stocked tuckshop; nothing is legible.
- Paint channels: walls (`hots3`) = plaster, band (`met2`, `met4`) = ZimYellow / TarpRed, top (`material`) = TinGalv, door (`metall`) = TarpBlue.

**Kombi.** The Toyota emblem and the HIACE letters (`HiAce Body_BADGE CHROME_0`) are hidden.

**Liveries.** Body (`base`):

| Colour | Share |
|---|---|
| LanePaint (white) | about 60 % |
| KombiBlue | about 15 % |
| TarpGreen | about 10 % |
| ZimYellow | about 10 % |
| TarpRed | about 5 % |

Harare kombis are mostly white with colour accents. Keep the primitive roof rack and the 50 % luggage on top (§6.1).

**People.**
- The crowd atlas is dark and drab, so `--preset crowd` applies levels plus 1.35× saturation.
- The clip is walking in place. Nothing begs or loiters; the "idle bored" vendor clip is a look-around idle.
- Prefer `look around fix` (2.37 s) for vendors who face the road.
- The casamance pair is West African (Senegal), not Zimbabwean, and wears sportswear. As two hero vendors among many generic figures that is fine. Do not label them; the owner's "close to home" review (TERRAIN_RESEARCH §4) decides.

**Traffic pack.** Generic and fictional, with no logos. Only a "4X4" decal on the offroad car.

---

## 4. Replacement tables

Placement code stays where it is: `Spot` / `Settle` / `Place` / `PlaceTree` in `MbDress`. Inside the recipe callbacks,
call `SceneryAssets.Place(...)` at `mbM`'s pose, or right after the `Place(...)` returns its position, instead of the
`P(...)` primitive calls.
- `Place` returns `null` when an asset is not imported. Fall back to the primitive recipe in that case, so the builder never breaks.
- Model front = +Z, the same as the `face` rotation (`Spot` gives "local +z toward the road").
- Models are separate renderers, not merged into the `MbGroup` mesh. **Add their keep-out check yourself:** use `SceneryAssets.KeepOutViolations(go, Clear, …)` and add the count to `violations` before the assertion.

### 4.1 Mbare (MbDress, GAME_DESIGN_PLAN §2.7–2.8)

| Sector (code) | Primitive today | Replace with | Instances | Tris each (LOD0 / LOD1) | Notes |
|---|---|---|---|---|---|
| Musika Straight: `PlaceTree(S, pos, true)` ×6 | `Tree(true, carpet)` ≈ 610 tris | `jacaranda` + keep the blossom-carpet cylinder | 6 | 32.0k / 11.7k | random yaw, scale 0.9–1.1. Clear ≥ 5 m (§5.3) |
| Jacaranda Hairpin: avenue ×8 + approach ×12 | same | `jacaranda` | 20 | 32.0k / 11.7k | the T18 overhang still works (canopy above 3.2 m) |
| Musika Straight: Market Stalls 2 × 12 (`Stall(false)`) | 4 posts, roof, tarps, table, produce ≈ 400 tris | `fruit_stall` ×8, `market_fish` ×8, `market_pottery` ×8 (alternate) | 24 | 19.7k / 5.7k / 3.3k | footprint 4.2 × 3.5 fits the 4.2 × 3.2 Settle box (use 4.4 × 3.6) |
| Market Chicane: stalls 2 × 10 (`Stall(true)`) | tall stall | keep the primitive (the durawall hides ground stalls; T12b note), **or** `market_fish` / `market_pottery` ×10 | 0–10 | 5.7k / 3.3k | the parasols (canopy 4.4 m) stay primitive; they read over the wall |
| Musika Straight: Parked Kombis ×8 (`Kombi(luggage)`) | ≈ 12 prims | `kombi` + the primitive roof rack and luggage (y + 1.90 instead of 2.25) | 8 | 16.0k | LOD1 = the old primitive kombi (`extraLod1`) at 0.10 |
| Kombi Rank: Rank Kombis ×14 | same | `kombi`, livery mix §3 | 14 | 16.0k | the rank reads as the set-piece (TERRAIN_RESEARCH §1.7 #7) |
| Kombi Rank: Tuckshops ×4 (`P(plasters…)` box + rust roof + sign) | 5 prims | `kiosk` (2 of 4) + `township_shop` pairs (2 of 4); keep the `MbText` signs (raise to 2.6 m on the kiosk band) | 4 | 1.7k / 1.3k per pair | the kiosk footprint 3.9 × 4.2 fits 5.2 × 3.6 if rotated 90°, or use Settle 4.4 × 4.6 |
| Flats / ZESA: Houses ×12 (`House(pl)` + painted boundary wall) | 5 + 1 prims | `township_house` + `township_house_gate` side by side (5.5 m frontage), or `township_house_steps`; keep the painted boundary wall box | 12 | ≈ 1.1k per pair | alternate the plaster colours per §3 |
| Kombi Rank north skyline + Flats / ZESA infill | flats boxes | keep the Flats (TERRAIN_RESEARCH: Matapi blocks). Add `township_block_a/c/g` as terraces of 3–4 between the flats and the houses | 6–9 | 0.9–2.9k | optional; cheap |
| Grandstand crowd ×6 blocks + 10 bank / hairpin / chicane blocks (`CrowdBlock`) | 20 people (cyl + sphere), merged + `Crowd` bob | `PlaceCrowd("crowd_row_front", …, variant)` + `PlaceCrowd("crowd_row_mid", pos − face·0.8 m + side·0.8 m, …)`. Add the `Crowd` component on each returned root (same freq/phase code); `tierRise` = y offset of the second row | 16 blocks × 2 rows | ≈ 3.4k per row (baked, 1 renderer) | 4 pose variants so the blocks don't move in sync. `animated: true` only for the grandstand front row if wanted |
| Market Chicane / Musika stalls: hero vendors | — | `vendor_female` behind 4 stalls, `vendor_male` behind 2 counters (legs hidden by the counter) | 6 | 4.0k / 3.3k skinned | animated, look-around clip |
| (new) parked cars at the Kombi Rank / Flats | — | `car_sedan`, `car_pickup`, `car_hatchback`, `car_minivan` | 4–6 | 6–8k | optional |
| Flamboyants (Rufaro 3, Kopje 2) | primitive | **keep the primitive**. The jacaranda mesh tinted red would go muddy; `prep_jacaranda` without `--bloom` keeps the lime source | 5 | — | — |

### 4.2 Savanna (BuildScene.Savanna "scenery")

| Code | Today | Replace with | Instances | Tris |
|---|---|---|---|---|
| `Acacia(p, rng, …)` in the 70-tree scatter + the near-run-off pass (`i += 23`, even) | trunk cylinder **with collider** + 3 spheres ≈ 2.4k tris (Unity primitives) | `Place("acacia", p, yaw, 0.8–1.4, scenery, extraLod1: the old primitive renderers)`; the trunk capsule is added (`trunkRadius` 0.3) | ≈ 84 | 8.1k LOD0 / 2.4k LOD1 |
| keep-out | `MinDist ≥ 22.4 m` | the canopy reaches 7.4 m × scale from the trunk: use `MinDist ≥ RoadWidth/2 + Curb + RunOff + 1.5 + 7.4·s` (≈ 25–28 m), or keep 22.4 and accept canopy over the barrier above 3.4 m | — | — |
| `Kopje` | spheres | keep (no rock model) | — | — |

### 4.3 Victoria Falls (VfDress) — reuse

| Where | Use |
|---|---|
| Mopane Flats / Kalahari West | 6–10 `acacia` among the mopane (acacia woodland is native to the Zambezi valley). Do not put them in the rainforest |
| Border booths on the bridge approach | a queue of `car_*` (4–6) + 2 `kombi` (white / KombiBlue). The cars sit outside the walls, so keep the keep-out and gorge checks |
| Falls View Hairpin / bungee platform | 2–3 crowd blocks (`PlaceCrowd`) |
| Hotel Terrace | a curio market: `market_pottery` ×3 + `fruit_stall` ×1 (Vic Falls craft market) |
| Not used | jacaranda (wrong biome), township modules (Vic Falls town is not Mbare) |

### 4.4 Cape Town (CtDress) — reuse

| Where | Use |
|---|---|
| Waterfront Straight / quay | `market_fish` ×3 + `fruit_stall` ×2 (harbour market), 2–3 crowd blocks, 2 `kombi` (white minibus taxis are iconic in Cape Town too) |
| Bo-Kaap cobbles | 4–6 parked `car_*` along the terraces. **Do not use the township modules in Bo-Kaap**: it is a heritage district with its own architecture (TERRAIN_RESEARCH §3.8) |
| Not used | jacaranda (a Pretoria tree), acacia (not fynbos) |

---

## 5. Performance

### 5.1 Static triangles added (all LOD0, worst case) — Mbare

| Item | Count × tris | Total |
|---|---|---|
| Jacarandas | 26 × 32.0k | 832k (LOD1: 26 × 11.7k = 304k) |
| Kombis | 22 × 16.0k | 352k |
| Musika stalls | 8 × 19.7k + 8 × 5.7k + 8 × 3.3k | 229k |
| Crowd | 32 rows × 3.4k | 109k (primitive today ≈ 20k) |
| Vendors | 4 × 4.0k + 2 × 3.3k | 23k |
| Tuckshops + houses + township blocks | — | ≈ 35k |
| **Sum** | — | **≈ 1.58 M**, minus ≈ 40k of removed primitives |

What is drawn with LOD and culling, from the chase cam (FOV ~60°; LODGroup size = largest dimension):

| Asset | LOD0 range | LOD1 / cull |
|---|---|---|
| Jacaranda (18 m) | LOD0 < ~97 m (0.16) | LOD1 to ~620 m (cull 0.025) |
| Kombi | LOD0 < ~40 m | primitive LOD1 after that |
| Stalls | — | culled ~350 m |

- Worst view (the Jacaranda Hairpin approach): about 6 jacaranda LOD0 + 12 LOD1 + 4 kombis = 192k + 140k + 64k ≈ 0.4 M.
- Plus shadows: LOD1 does not cast; four cascades roughly double the LOD0 casters. That gives **≈ +0.5–0.7 M in UnityStats** on Mbare (5.9 M today).
- Frame time had large headroom (p95 4.2–7.5 ms), so this is acceptable. Re-run `Verify.PerfRace` Mbare after step 1.

If it is too much, the levers in order:
1. Rebuild the jacaranda with `--leaf-keep 0.6` (LOD0 ≈ 20.5k).
2. Set jacaranda `lod1At` to 0.25.
3. Turn kombi LOD0 shadows off (`shadows = false` in its spec).
4. Use the primitive stalls in the second Musika row.

`Verify.PerfCars`' "scene mesh tris" sums every enabled MeshRenderer, so LOD0 and LOD1 both count. Judge by UnityStats in
PerfRace instead.

### 5.2 Renderers, batches, memory

| Measure | Mbare figure |
|---|---|
| Renderers | +≈ 26×2 (tree LODs) + 22×1 + 24 + 32 + 6 + ≈ 30 ≈ +170, on 661 today (budget 2,500 ✔) |
| Materials | shared glTFast materials + a handful of cached paint variants (`Assets/Generated/Scenery/Materials`) |
| Batching | the SRP Batcher draws them. `staticBatch` is off for trees, kombis and stalls: static-batching 26 copies of a 41k-vertex crown would duplicate about 1 M vertices into the batch buffer. Buildings stay BatchingStatic |
| Disk / import | ≈ 45 MB of glbs (instead of 130 MB for the jacaranda alone) |
| Baked meshes | ≈ 15 MB in `Assets/Generated/Scenery` |

### 5.3 Keep-out and the jacaranda crown (decision)

Crown underside by radius, after ×3.34:

| Radius from trunk | Underside height |
|---|---|
| 0–1.7 m | 2.9 m |
| 1.7–3.3 m | 3.1 m |
| 3.3–5 m | 3.3 m |
| 5–6.7 m | 3.7 m |
| 6.7–8.3 m | 3.9 m |
| 8.3–10 m | 4.1 m |

The MbDress assertion checks every vertex below 4.5 m. So a crown would need its trunk about 11.5 m beyond the wall,
and the T18 avenue overhang would be lost.

Proposed (builder default):
- Treat tree canopy like the overhead banners: assert jacaranda vertices **below 3.2 m** with ≥ 1.5 m clearance (`KeepOutViolations(go, Clear, below: 3.2f)`).
- Require `Clear(trunk) ≥ 5 m`, up from 2.2 m.
- Cars are ≤ 1.4 m and the chase cam sits ≈ 2–3.3 m high, so a canopy at 3.3–4.1 m over the run-off clears it.

Get the owner's or reviewer's OK on this rule. The alternative is a non-uniform scale (XZ ×2.4, Y ×3.6: 10.8 m tall,
13 m wide, underside 3.1–4.4 m), passed as `scale` per axis on the returned root.

---

## 6. Builder steps (ordered by visual impact)

**Before any step:**
- Paste `SceneryAssets` at the end of `BuildScene.cs`. Its usings are already in BuildScene.
- Call `SceneryAssets.ResetCache()` in `BeginTrack`.
- After the imports, run `SceneryAssets.ConfigureImporters()`, then `SceneryAssets.Report()`. The report should list every key with a size close to §1 and no `MISSING`.

**After every step:**
- Rebuild the track.
- Take a `Verify.RaceShot` of the sector.
- Run `Verify.PerfRace` Mbare.
- Run Race3Laps Mbare [420, 2, 3].
- Check the keep-out assertion passes.

**Step 1 — Mbare jacarandas + kombis + crowd (the biggest look change).**

1. Run `prep_jacaranda.py --bloom` into `Art/Environment/TreeJacaranda/`, then import.
2. In `PlaceTree`, when `jac && SceneryAssets.Available("jacaranda")`:
   - raise the clearance gate to `cl ≥ 5f`;
   - keep the carpet cylinder (P into the "Jacarandas" group);
   - call `var go = SceneryAssets.Place("jacaranda", pos, Rnd(0,360), Rnd(0.9f,1.1f), dressingRoot);`
   - add `violations += SceneryAssets.KeepOutViolations(go, Clear, 3.2f)`;
   - `MbCount`.
3. Kombi (Musika ×8, Rank ×14):
   - Inside the `Place(..., () => Kombi(lug))` lambda, call `SceneryAssets.PlaceKombi(pos, yaw, root, livery)`.
   - Build only the roof rack and luggage with `P(...)`, offset −0.35 m in y to sit on the 1.90 m roof.
   - Pass the old full primitive kombi as LOD1 only if you build it as separate renderers. Otherwise skip LOD1; the 0.01 cull suffices.
   - Liveries by `rng` per §3.
4. Crowd:
   - Copy the CrowdBlock signature into `CrowdBlockModel(sector, pos, face, people, tierRise)`.
   - After `Settle(…, 8.8f, 1.6f, …)`, place `PlaceCrowd("crowd_row_front", pos, yaw, root, crowdBlocks % 4)` and the mid row, 0.8 m back, offset 0.8 m to the side, with y += tierRise.
   - Add `Crowd` with the same freq/phase/amp.
   - For 15-person blocks use only the front row (6) plus the mid row (6) = 12. Counts are logged as 12 per block.
5. Re-run the perf and keep-out checks. Screenshot Jacaranda Hairpin, the Kombi Rank and the grandstand.

**Step 2 — market stalls + props + vendors.**

1. Musika `Stall(false)` ×24: rotate through `fruit_stall`, `market_fish` and `market_pottery`, each `Place(...)` with yaw = face.
   - Keep 1 in 3 primitive umbrellas.
   - Settle box 4.4 × 3.6.
   - First screenshot: confirm the counters face the road. If not, set `yaw = 0` in the three specs.
2. Chicane: keep the primitives (hidden by the durawall), or swap 10 for the cheap fish/pottery stalls.
3. Vendors: 4 × `vendor_female` 0.6 m behind a stall's counter line facing +Z; 2 × `vendor_male` behind the fish/pottery counters (no pants: the counter hides the legs).
   - Skinned, look-around clip.
   - Check the clip plays in Play mode. With Legacy import the root has an `Animation` component.

**Step 3 — buildings.**

1. Run `prep_retexture.py --preset slums` and `--preset kiosk`, then import.
2. Kombi Rank tuckshops ×4: 2 × `kiosk` (paints: plaster, ZimYellow / TarpRed band, TinGalv, TarpBlue) and 2 × `township_shop` pairs (5.9 m frontage) in ZimYellow / TarpBlue. Keep the `MbText` signs.
   - On the kiosk, move the sign to y 2.55 m at z +2.15 (front band).
   - On the shop pair, move it to y 2.9 m at z +1.75.
3. Flats/ZESA houses ×12: `township_house` + `township_house_gate` (or `_steps`) side by side with alternating plasters. Keep the painted boundary wall primitive at z +3.2.
4. Optional: rows of 3–4 `township_block_a/c/g` between the Flats as terraces (ochre / mint / terracotta, TinGalv roofs).

**Step 4 — Savanna acacias.**

1. Wrap `Acacia(...)`: if `SceneryAssets.Available("acacia")`:
   - build the old primitive acacia under the returned root;
   - pass its renderers as `extraLod1`;
   - remove its trunk collider (the model root has a capsule).
2. Widen the scatter keep-out to `keepOut + 7.4·s − 6`, or accept canopy above 3.4 m over the barrier.
3. Check Race3Laps Savanna and PerfRace Savanna.

**Step 5 — Vic Falls / Cape Town reuse (§4.3–4.4).** Cheap: about 10–20 placements per track. Keep-out, gorge and sea checks as in their dressers.

**Finally:**
- Add the 10 credit lines (`SceneryAssets.Credits()`) to the credits screen and to each folder's `CREDITS.txt`.
- All assets are CC BY 4.0: attribution is required, and "repainted" / "static copy" is noted for the modified ones.

---

## 7. `SceneryAssets` API (AgentScripts/Staging/Scenery/SceneryAssets.cs)

| Member | Use |
|---|---|
| `Place(key, pos, yawDeg, scale, parent, Color[] paints = null, Renderer[] extraLod1 = null, bool usePropertyBlock = false)` | Static props. Bakes once per build: keep/hide/car extraction, vertex-accurate fit, base centre → origin, one mesh with a submesh per (material, channel). Then root (pos, yaw, scale) → `LOD0` (+ `LOD1`) child, painted material variants, colliders stripped, shadow mode, BatchingStatic per spec, LODGroup. Returns `null` when the asset is missing. |
| `PlaceKombi(pos, yaw, parent, bodyColour)` | Kombi with a livery. |
| `PlaceCrowd(key, pos, yaw, parent, variant, animated = false)` | Crowd row baked to one static mesh at pose `variant % 4`, or the skinned animated row. |
| `Specs` | The key → `Spec` table: path, fit (Height / Length / Scale), target, keep / hide tokens, `carBody`, paint `channels` + `defaultPaints`, yaw fix, `alignLongAxisZ`, LOD (`lod1Path`, `lod1At`, `cull`), shadows, `staticBatch`, `trunkRadius`, `prep` hook, credit. |
| `Available(key)` / `FittedSize(key)` | Fallback tests and Settle footprints. |
| `KeepOutViolations(go, clear, below, minClear, stride)` | Per-vertex keep-out for placed models. |
| `Painted(mat, colour, flat)` / `PaintWithPropertyBlock(r, submesh, colour)` | Paint. Both set `baseColorFactor` (glTFast) and `_BaseColor` (URP). Material variants are saved and serialized. Property blocks are **not saved with the scene**, so use them only with a runtime re-applier, as `CarPaint` does. |
| `ConfigureImporters()` / `Report()` / `ResetCache()` / `Credits()` | Setup and verification. |

Token rules:
- `"Name"` matches a node exactly, on the renderer or any ancestor.
- `"Prefix*"` matches by prefix.
- `"mat:Name"` matches an exact material name (paint channels only).

Animated people are prefab instances, unpacked so unused figures can be removed. Bones are never destroyed; only
renderers are.

Compile check:
```
unity command script run --file AgentScripts/Staging/Scenery/SceneryAssets.cs --entry SceneryAssets.Report --dry-run true
```
It was pre-checked offline: Unity's Roslyn, `-langversion:9`, Unity 6000.3.29f1 Managed + `Assembly-CSharp.dll`, alone
and together with `BuildScene.cs`. 0 errors in both; 0 warnings for `SceneryAssets.cs` on its own.

## 8. Open items and risks

- **Facing.** Kombi, kiosk, modules and crowd were measured as +Z. The stalls are assumed −Z, so their yaw is 180. Check each in the first screenshot.
- **Traffic car front/back** is not resolved; add 180° per car if it matters.
- **Crowd clip.** A walk-in-place clip played live looks like marching. That is why the default is the baked static pose plus the `Crowd` bob. Try `animated: true` on one block and judge.
- **Casamance unlit materials** look flat next to lit props. For two hero vendors behind counters that is fine. If they stand out, swap the shader to glTF-pbrMetallicRoughness with the same texture.
- **`ConfigureImporters` property path.** It assumes `importSettings.animationMethod`, which is what the car glb `.meta` shows. If it reports "no importSettings.animationMethod", set Animation = Legacy in the importer Inspector instead.
- **Keep-out rule for tree canopies (§5.3)** needs a decision.
- **Local review.** A Harare resident should look at the township street before release (TERRAIN_RESEARCH §4).
