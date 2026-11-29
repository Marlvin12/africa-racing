# Sunscar Run: scenery art direction (everything outside the racing surface)

Written 2026-11-29 for the builder agent. It is research and planning only: nothing here has run in Unity. The roads, HD textures and HDRIs belong to other plans (`ROADS_PLAN.md`, `HD_VISUALS_PLAN.md`). This document covers what sits beyond the kerb: the ground, foliage, buildings, skylines, landmarks, roadside kit and atmosphere.

**Files that go with this doc**
- `ArtRefs/`: 28 reference thumbnails in 6 folders. `ArtRefs/REFERENCES.md` gives the source URL, licence and reason for each. They are for internal reference only and must not be shipped.
- `AgentScripts/Staging/SceneryV2/`: compile-checked C# 9 code. Run `zsh AgentScripts/Staging/SceneryV2/check.sh`. It compiles with 0 errors and 0 warnings in both the player and Editor passes, together with the current `BuildScene.cs`. See §6.

The owner's score is 3/10. The target is a clean, intentional 8/10 on every track.

---

## 0. Summary

**Current scores** (1–10), from the latest captures: `RD_hud_*`, `T18_*`, `P23_*`, `SCENERY_*`, `T16_*`, `T17_*`, `T12b_*` and `D4_*`.

| Criterion | Mbare | Savanna | Victoria Falls | Cape Town |
|---|---|---|---|---|
| Composition / silhouette | 3 | 3 | 3 | 3 |
| Density and clustering | 3 | 2 | 3 | 2 |
| Colour harmony | 4 | 4 | 3 | 3 |
| Scale consistency | 4 | 3 | 3 | 2 |
| Ground / terrain | 2 | 2 | 2 | 2 |
| Vistas / landmarks | 3 | 2 | 4 | 3 |
| Roadside detail | 5 | 3 | 3 | 4 |
| Lighting integration | 5 | 4 | 3 | 4 |
| Authenticity | 5 | 4 | 4 | 3 |
| "Clean" factor | 3 | 3 | 3 | 3 |
| **Mean** | **3.7** | **3.0** | **3.1** | **2.9** |

**The causes, biggest first.** All four tracks share them.
1. **Flat, infinite ground.** Every track stands on one 4-vertex `PlaneMesh(1600/1800)` or a set of axis-aligned quads. The texture is 128 px noise tiled 60×. The horizon is a ruler-straight line where the plane ends. Nothing rises, dips or rolls.
2. **Primitive placeholders in the skyline.** Savanna's 26 squashed-sphere "Mountains". Cape Town's box Table Mountain with 39 sphere "tablecloth" puffs and pyramid peaks. Mbare's fallback box towers and sphere kopje. Victoria Falls' box gorge walls and flat white falls planes. The skyline is the biggest shape in every frame, so primitives there cheapen everything in front of them.
3. **Empty mid-ground.** At Mbare and Savanna there is a 50–400 m band of bare ground between the barrier and the backdrop. Props sit inside it like pieces on a board (`P23_mbare_flats`, `P23_mbare_terminus`, `SCENERY_mbare_market`).
4. **Uniform spacing and identical repeats.** Victoria Falls has one lollipop-tree mesh on a near-regular grid (`RD_hud_vicfalls`, `T16_rainforest`). Cape Town has a grid of tiny umbrella trees (`T18_capetown_peaks`). Mbare has three identical flats shoulder to shoulder and buses stacked in one line. Nothing is grouped and nothing layers into anything else.
5. **Hard seams where things meet the ground.** Walls, buildings and trees end in a hard line on the ground plane. There is no dirt build-up, contact shadow, grass skirt or verge.
6. **No atmospheric depth.** Far objects have the same value and saturation as near ones. On Mbare and Savanna, where it does exist, it is a single orange-yellow wash with no separation between bands.

**The top 10 changes for the biggest jump.** The full list is in §5.
1. Replace every ground plane with `Sv2Ground`: flat at the track, rolling beyond it, a drainage swale behind the barrier, a rising rim of hills at the edge, and a baked macro colour map plus the HD detail map. (All tracks: about +1.5.)
2. Remove the primitive skylines. Build 2–3 layered silhouette ridges that get lighter with distance, a real Table Mountain and tablecloth, and real cliff and falls geometry.
3. Use `Sv2Scatter` rules for groves of 3/5/7 with one hero tree, plus shrub skirts, verge grass and rock clusters. Density falls off with distance from the track. No two neighbours share the same mesh.
4. Set a per-track atmosphere: fog colour taken from the HDRI horizon, three value bands (foreground, mid-ground, background), and haze or spray where the place has it.
5. Ground the barriers and buildings: a wear band, a swale, contact-shadow strips and grass at the foot of walls.
6. Mbare: fill the mid-ground with a corrugated-roof roofscape, staggered flats with laundry, yard trees, and ZESA lines with wires.
7. Victoria Falls: rebuild the falls as a 1.7 km curtain of layered cascades and buttresses with a spray column, a dark wet basalt gorge with a green rim, and the rainforest as a layered canopy.
8. Cape Town: build a Table Mountain mesh with sandstone cliff bands and a flowing tablecloth. Rebuild Bo-Kaap as 1–2-storey terraces stepping up a slope. Add a fynbos ground cover.
9. Savanna: kopje outcrops, baobab heroes framed from braking zones, waterhole vignettes and a golden-grass verge.
10. Roadside kits along the track (poles and wires, signs, bollards, painted kerbs, crowds at corners), plus lived-in road-edge decals.

---

## 1. Audit: what reads as cheap, per track

### 1.1 Mbare (Harare): mean 3.7

The captures are `RD_hud_mbare`, `D4_chicane_wall`, `T18_mbare_jacaranda`, `T12b_kombirank`, `P23_mbare_terminus`, `P23_mbare_flats` and `SCENERY_mbare_market`.

**What works**
- The chase view is a corridor. Durawall and fence panels, jersey barriers and flag-colour kerbs line it.
- The MBARE MUSIKA gantry is a strong, authentic focal point.
- The jacarandas give a purple accent, and ZESA poles carry wires.
- The golden-hour warmth hangs together.
- The race-level ingredients are right: kombis, buses, market stalls, umbrellas.

**What reads as cheap**
- **Ground.** Off the track it is a saturated orange-red plane (`MbGround`, Perlin over 128 px tiled 60×) running flat to a straight horizon. `P23_mbare_terminus` shows it filling half the frame with nothing on it except three bushes.
- **Mid-ground void.** Behind the fences there is nothing until the CBD silhouettes. A township is the densest place in the game, yet it reads as emptier than the savanna.
- **Skyline.** The CBD is a row of same-value, flat-coloured boxes (`SCENERY_mbare_market`, `T12b_kombirank` right side). There is no rooftop detail, no depth layering and no lights. The kopje is sphere primitives.
- **Placement.**
  - Three identical flats stand in a row with no ground contact (`P23_mbare_flats`).
  - Buses are stacked in one line with no shelter or terminus around them.
  - The market stalls sit on bare ground with no paving or footprint.
- **Value.** Fences, walls and ground share one mid orange-brown value. Nothing separates the near plane from the far one except fog.
- **The fence corridor.** It is the only thing visible on straights (`RD_hud_mbare`), so the space *above* the walls (rooftops, trees, poles, signs, the skyline) carries the whole look. Right now that band is empty sky.

### 1.2 Savanna: mean 3.0

The captures are `SCENERY_savanna`, `D4_corner_lookahead`, `D4_blur_200kmh` and `P23_savanna_baobab`.

**What works**
- A strong warm palette.
- The baobab and acacia models are good hero shapes.
- The black-and-yellow barrier is readable.

**What reads as cheap**
- **Ground.** It is one flat orange plane everywhere (`P23_savanna_baobab`). The noise reads as a stretched cloud texture. There are no grass tufts, no dirt and grass blend, and no paths or erosion.
- **Backdrop.** Uniform half-dome "mountains" (squashed spheres) sit at an even distance on a ring. They are the same size, colour and spacing, so they read like a toy set.
- **Scatter.** It is uniform random. Acacias are dotted singly and evenly along the horizon, with no groves, no skirts under trees, and no termite mounds or rocks grouping into kopjes.
- **Scale.** A 1 m rock slab and an 18 m baobab look the same size because there is no mid-scale vegetation (2–5 m bushes) to measure them against.
- **Colour.** Sky, ground and road all sit in the orange-yellow range. There is no cool shadow and no value step. The road reads as maroon dirt merging with the verge (`SCENERY_savanna`).

### 1.3 Victoria Falls: mean 3.1

The captures are `RD_hud_vicfalls`, `T18_falls_after_wide`, `T16_bridge`, `T16_rainforest` and `P23_vicfalls`.

**What works**
- The bridge model has a good silhouette.
- The rainbow is a nice idea.
- The tyre walls and red run-off are readable.
- The sector list (bridge, cliffside, Big Tree, rainforest, falls hairpin) is a strong itinerary.

**What reads as cheap**
- **The falls.** They are a flat white rectangle wall, about 30 m tall as it reads, with dark slot gaps (`T18_falls_after_wide`). There are no buttresses, no lip, no plunge pool, no spray volume and no wet rock. It does not read as a 108 m drop over a 1.7 km front.
- **The gorge.** Matte black boxes with ruler edges (`T16_bridge`). There is no basalt columnar texture, no ledges, and no green rim spilling over.
- **The woodland.** One saturated lollipop tree on a near grid (`RD_hud_vicfalls`, `T16_rainforest`, `P23_vicfalls`). Mopane woodland should be olive, low and dense, with clumps and gaps, and should not look like a candy park.
- **Ground.** A flat grass-green plane. It does not match the "Kalahari red sand" palette away from the spray zone.
- **Light.** Flat noon blue. There is none of the misty morning the HDRI plan specifies, so the falls have nothing to be backlit against.

### 1.4 Cape Town: mean 2.9

The captures are `RD_hud_capetown`, `T18_capetown_peaks`, `P23_capetown_bokaap`, `T17_waterfront`, `T17_bokaap` and `T17_hairpin`.

**What works**
- The Ferris wheel, clock tower and harbour cranes are good landmark ideas.
- The red and white barrier reads clean.
- The crisp blue light is right.

**What reads as cheap**
- **Table Mountain.** It is an extruded box with a flat face and a single maroon band. The tablecloth is 39 spheres in a row. The flanking peaks are pyramids. This is the biggest shape in every Cape Town frame and the cheapest asset in the game.
- **Bo-Kaap.** Saturated tower blocks of 4–6 storeys are scattered on a field (`P23_capetown_bokaap`). The real Bo-Kaap is narrow 1–2-storey terraces climbing a slope in street rows.
- **Ground.** A flat green plane with 26 m tiling squares visible from above. Tiny umbrella trees sit on a grid. There is no fynbos texture, no granite and no slope.
- **Scale.** The tablecloth spheres are bigger than the city. The trees are too small against the mountain, and the Bo-Kaap houses are too tall.

---

## 2. Principles (from the reference research)

Sources were checked on 2026-11-29. **[F]** means I fetched the page; **[S]** means I only saw it in search results. The moodboard is in `ArtRefs/`.

1. **Evoke, don't detail.** Keep the large and medium shapes and drop the micro-detail. Art of Rally's look is a "minimalistic take on nature": "lush grass, smooth terrain and flatter coloring and bushy trees" ([F] https://gamingbolt.com/art-of-rally-interview-art-style-development-and-more). The models "evoke more than they detail" ([F] https://vice.com/en/article/art-of-rally-fun-selektor-nostalgia-realism-impessionism).
   - *For us:* clean means fewer, bigger, better-grouped shapes, not more props. `ArtRefs/racing/artofrally_*`.
2. **One iconic element per place, repeated.** Ghost of Tsushima used pampas-grass hills, and its team said "We just need to take things out" ([F] https://www.espn.com/esports/story/_/id/29524519/how-made-world-ghost-tsushima). FH5 gave each biome one signature feature ([F] https://news.xbox.com/en-us/2021/07/26/exploring-the-biomes-and-seasons-of-forza-horizon-5/).
   - *For us:* Mbare: corrugated roofs and hand-painted signs. Savanna: flat-top acacia and granite kopje. Victoria Falls: the spray column. Cape Town: the Table Mountain slab.
3. **Three value bands.** Foreground is darkest and most saturated, mid-ground is mid, background is light and desaturated. Keep values inside each band "very simple and subtle" ([F] https://80.lv/articles/take-a-walk-in-a-stylized-pacific-northwest-forest-visualized-in-3d). Firewatch layered bold colour in distinct depth planes ([S] https://www.thumbsticks.com/gdc-2015-the-art-of-firewatch).
4. **Atmospheric perspective is required.** Height fog plus distance fog tinted to the sky separate the layers ([F] https://80.lv/articles/creating-a-painterly-like-and-stylized-environment-inspired-by-howl-s-moving-castle). Local humidity sets the sky colour (FH5 [S]).
5. **No flat infinite planes.** Use gently undulating terrain, and set the road *into* the land rather than carving it out ([F] https://www.gamedeveloper.com/design/racing-level-design-the-rally-case; Kotaku's "gently undulating" on Art of Rally [F]).
6. **Ground in layers.**
   - A tiling base.
   - Vertex or mask blends for dirt, gravel and wet patches.
   - Clumps of decals for litter, leaves and grass.
   - Grass that takes its colour from the terrain.

   Grass that is too uniform looks fake (Howl breakdown [F]; PNW breakdown [F]).
7. **The savanna stays dry.** "Way too green to be called a savanna" was fixed by redder ground, thinner grass and small bushes for scale. One focal object fixes the scale ([F] https://80.lv/articles/creating-the-africa-fantasy-environment).
8. **Foliage in tiers.** Ground cover, then grass, then shrubs, then small trees, then hero trees. Every hero gets a shrub skirt, and plants get a bottom-to-top colour gradient (PNW [F]).
9. **Clusters, never grids.** Use small mixed-size groups in odd counts of 3, 5 or 7 with one dominant member. Separate groups by colour, with negative space between them, and avoid "wall-looking" clusters (PNW [F], Howl [F]).
10. **Density follows rules.** Species "fight for the ground." Vegetation is denser in valleys and along water and sparse on exposed ridges ([F] https://blog.playstation.com/2018/03/22/the-procedural-world-generation-of-far-cry-5/). Rules and painted density maps drive placement, including where wildlife and effects go ([F] https://www.guerrilla-games.com/read/gpu-based-procedural-placement-in-horizon-zero-dawn).
11. **Density falls with distance from the road.** Keep a clear shoulder, then a sparse low band, then mid-ground clusters, then a dense silhouette band. Vegetation close to the road is an "obstacle for the car and bad readability" (rally design [F]).
12. **A tight kit, widely varied.** Firewatch shipped 23 unique trees ([S] https://pcgamer.com/why-less-is-more-when-it-comes-to-firewatchs-beautiful-trees). Vary scale, yaw, tint and grouping instead of adding meshes.
13. **Landmark every track, near and far.** Distant landmarks should move from the side of the windscreen to the front as you turn. "The player can't have a trajectory if he can't see the entire curve" (rally design [F]).
14. **Corners must be legible.** Use shapes you recognise. Hazards must contrast with scenery, because "detail becomes noise" ([F] https://www.screenhype.co.uk/why-speed-will-make-or-break-star-wars-galactic-racer/).
15. **Skylines as layered silhouettes.** Use 2–3 parallax layers with a varied roofline rhythm, each lighter and bluer with distance. Horizon Chase gets its sense of place mostly from backdrops ([F] https://80.lv/articles/the-creation-of-horizon-chase).
16. **Realistic base, stylized accents.** NFS Unbound keeps the world grounded and stylizes only the effects ([S] https://jalopnik.com/heres-how-need-for-speed-unbounds-radical-art-style-cam-1849832310). For "stylized realism" that means real PBR materials (HD plan) on simplified shapes.
17. **Everything that can move, moves.** Use one global wind direction with Perlin gusts ([S] https://gdcvault.com/play/1027350/Blowing-from-the-West-Simulating). Add smoke, birds, spray, laundry and crowds that react.
18. **Storytelling vignettes where the player looks.** Braking zones and hairpins get the dense set dressing (vendors, a kombi rank, a curio stall). Straights get the big shapes.
19. **LOD discipline.** Use impostors or cards for distant clusters (PNW [F]) and instancing beyond the mid-ground. Mbare's p95 budget is 16.7 ms (HD plan §6.2).
20. **Colour script per track.** Pick a dominant hue, a support hue and one accent, roughly 60/30/10. Do not let the sky and ground split the frame "in half" with one value each (savanna breakdown [F]).

**Readability rule for this game.** The chase camera sits about 7 m behind the car at about 2.2 m. Keep these numbers:

| Zone (metres beyond the barrier face) | What goes there |
|---|---|
| 0–2 | Clear shoulder: dirt or wear band, low grass ≤ 0.4 m, no objects |
| 2–12 | Low layer: grass ≤ 1 m, small shrubs, roadside kit (poles, signs, fences). Nothing taller than 1.5 m in the 30 m before a corner on its inside |
| 12–60 | Mid-ground: tree groves, buildings, vignettes. Density peaks here |
| 60–300 | Silhouette band: dense tree lines, roofscapes, kopjes. Density falls with a half-life of about 100–150 m |
| 300+ | Backdrop: ridges, skyline, mountain. Fogged to 40–70 % |

---

## 3. Per-track art direction

### 3.1 Mbare Street Circuit (Harare)

**Story.** A busy, proud Saturday afternoon at the end of October. The jacarandas are in bloom, dust hangs gold over the market, and the whole township is out to watch.

**Colour script.** Colours are from `TERRAIN_RESEARCH.md` §1.6, with the role split tightened.

| Role | Share | Hex | Notes |
|---|---|---|---|
| Dominant (ground, walls, roofs) | 60 % | Laterite `#9C4F2E` desaturated to `#93573A`; grey-brown sand `#A08D74`; galvanised `#8E9196` | Pull the ground's saturation down about 20 % from today. It should sit *behind* the walls, not compete with the kerbs |
| Support (plaster, concrete) | 30 % | Concrete `#B9B4AA`, ochre plaster, mint, terracotta | Pastel, matte |
| Accent | 10 % | Jacaranda `#8F6FC4`, flamboyant `#C8361F`, sign yellow `#F2B705`, Zim flag colours on the jersey barriers | Saturate the accents only |
| Sky / haze | — | `#9EC3E0` dusty blue to a warm horizon `#E8D7B8` | HDRI `kloofendal_38d_partly_cloudy` (HD plan §3), sun at 38°. Fog: lerp `MbPost` fog 30 % towards `#F1F9FF`, then add a warm dust tint near the ground (height fog) |

**Landmarks and sightlines.** `Sv2Landmarks.Audit` should report at least 1 framed landmark per braking zone.
- **Rufaro floodlights** (4 lattice pylons about 40 m tall, SE of the track; a `floodlight` key exists). Frame them from the Musika Straight braking zone into the Matapi Hairpin, at yaw +10–20° and pitch 6–10°. Add an emissive head even in daylight. Behind them goes the bowl rim: the curved `stadium_seats` silhouette at 15 m.
- **Harare Kopje** (NW, about 640 m out). Replace the sphere with a granite dome mesh about 300 × 100 m with stacked boulders (`boulder_*` scaled ×8–15, plus a lichen tint). It is the backdrop for the Kopje Corner and Jacaranda Hairpin approaches.
- **CBD skyline** (north, 660–770 m). Use the `cbd_tower_*` models only and delete the box fallback. Arrange them as **3 depth layers**: near towers at 350–450 m in two-tone plaster, the main cluster at 660–770 m, and a hazed far band at 1–1.2 km as flat silhouette cards. Add 2–3 hero towers ≥ 100 m so the roofline has peaks, not a comb. Fog the far band to 60 %.
- **Mbare Musika terminus canopy.** Make it the hero of the start straight: a long sawtooth steel-and-corrugated canopy (60 × 12 m, 5 m tall) with buses nose-in under it in angled bays, not stacked in the open.
- **Matapi flats.** Use them as rhythm. Three-storey blocks are 40–60 m long, *staggered* in depth and angle, with laundry lines between them and satellite dishes on top.

**Density by sector** (`MbSectors`):

| Sector | Near band (2–12 m) | Mid-ground (12–60 m) | Silhouette (60–300 m) |
|---|---|---|---|
| Musika Straight | Vendor tables, umbrellas, crowd behind the jersey barriers | Bus terminus canopy and bays, shelters | CBD layers, Kopje |
| Matapi Hairpin | Tyre wall, crowd on the bank, KOMBI KING TYRES | Matapi flats (staggered) | Rufaro floodlights |
| Rufaro / Stadium | Painted striped wall, flag sellers | Stadium bowl, netball court, flamboyants | Floodlights, roofscape |
| Market Chicane | Stalls hard up against the fence, produce colour | Market hall, Mupedzanhamo clothes canopy | Roofscape, CBD |
| Kombi Rank | Kombis queued, conductors, a fuel kiosk | Rank shelters, mural wall | Second row of flats |
| Jacaranda Hairpin | Petal carpet decal, crowd | 8-tree jacaranda avenue (avoid perfect spacing: ±2.5 m, ±15 % scale) | Kopje |
| Flats / ZESA | ZESA poles with sagging wires every 40 ± 3 m | Single-storey houses, yard trees, washing | Flats, CBD |
| Kopje Corner | Billboard, tyre wall | Balancing-rock stack (hero) | Kopje dome |

**Ground treatment.**
- Use `Sv2Ground` with amplitude 2.5 m and wavelength 300 m. That gives gentle 1–3 % rises (TERRAIN_RESEARCH §1.1).
- Keep it flat for 4 m beyond the barrier, with a wear band 18 m wide in compacted dirt `#6B4A32`, a swale 0.35 m deep at 6 m, and a rim rising 30 m at the edge.
- For detail, use `red_laterite_soil_stones` (HD set).
- Decals:
  - Dark oil spots at the kombi bays.
  - Tyre-track arcs on the verges.
  - Soil-patched tar at junctions.
  - Swept dirt at stall fronts.
  - **No litter piles** (TERRAIN_RESEARCH §1.8).

**Roofscape: the fix for the mid-ground void.**
- Fill the 12–300 m band with **corrugated roofs at 3–4 m eaves**: the `township_*` and `village_*` modules, plus a generated low-roof kit.
- Arrange them in plots of 12 × 18 m along a jittered street grid with 6 m streets.
- Roof colours: about 70 % galvanised, 20 % rusted primer and 10 % painted red, green or blue.
- About 1 in 6 plots gets a tree: mango (dark round), jacaranda or msasa.
- From the car, the roofline should show as a busy sawtooth above the durawalls.

**Foliage recipe.**
- Yard trees: groves of 1–3 jacaranda and acacia (`Sv2Build` "Yard trees", spacing 70 m).
- Shrub skirts around them.
- Verge tufts: `bush_small_*`, spacing 6 m, 2–20 m beyond the barrier.
- Maize patches on open verges: a vertical-card kit, optional.

**Set-dressing story.** Life, commerce and pride, as TERRAIN_RESEARCH §1.8 says.
- Laundry between the flats, with a vertex-sway shader.
- Hand-painted shop bands with fictional brands.
- A pothole-filler NPC.
- Cooking smoke at the market: 3–4 thin columns, used as landmarks too.
- A dark robot (traffic light) at the kombi rank.
- Spectators clustered at braking zones and hairpins, not spread evenly.

**Lighting tie-in.**
- With the HDRI sun at 38° the shadows are shorter than today's golden hour. Keep `Palette.SunLight` warm and White Balance +12.
- Add a height fog band from 0 to 20 m in dust tone.
- Add 3–5 smoke and dust particle columns to give the light volume.

**Target 8/10.** From the car you see:
- A tight, busy corridor.
- Above the walls: a rhythmic roofscape, jacaranda and flamboyant canopies, sagging wires and painted signs.
- Beyond that, a two-layer hazy CBD with peaks, and the granite Kopje.

The ground is never visible as an empty plane. Every braking zone has a landmark (the floodlights, the Kopje or the terminus canopy). The palette is calm laterite, concrete and galvanised grey, with purple, red and flag accents.

### 3.2 Savanna Circuit

**Story.** Dry-season Zimbabwean highveld bush: golden grass, granite kopjes, baobabs and game at a waterhole.

**Colour script.**

| Role | Share | Hex |
|---|---|---|
| Dominant (grass) | 60 % | Golden dry grass `#B79A55`, pale straw `#D2BC7A` |
| Support (soil, rock) | 30 % | Red sand `#B5582F` on verges and paths only; granite `#8A8378` with ochre lichen `#B8923A` |
| Accent | 10 % | Acacia olive `#6E7A3E`, baobab bark `#9A8E80`, barrier yellow |
| Sky | — | Highveld `kloofendal_38d` (or `plains_sunset` for an evening event). Cool blue shadows are needed for value separation |

The ground is mostly **grass-gold, not red**. Red is the *verge and path* colour. This alone fixes the "everything is orange" problem.

**Landmarks.**
- **A baobab trio** at the start grid: one 18 m hero and two 13 m. Frame it from the first braking zone at yaw −15° and 300 m out.
- **Three granite kopjes** (40–70 m tall). Build each as a stacked `boulder_*` dome, 3–7 boulders with one dominant, plus `candelabra` and shrubs in the cracks. Place them on the outside of the two longest braking zones and on the far side of the main straight.
- **A waterhole vignette:** a 40 m mud-ringed pond with elephants and zebra (Phase 3 keys), clustered in 3s and seen from a corner exit.
- **The horizon:** the `Sv2Ground` rim (55 m, ridged 0.15) plus one or two hazed escarpment cards at 1.2 km. Remove the dome ring.

**Density.** Acacia groves (3–5, spacing 38 m) peak 30 m beyond the barrier with a 160 m half-life. Baobab heroes are sparse, at 140 m spacing. Kopje rock clusters are 3–7 at 70 m. Verge grass: 3.5 m spacing, 1.5–60 m. Termite mounds: 60 m. Grass patches are mask-driven (110 m scale, 55 % cover), so open plains alternate with bush.

**Ground.**
- `Sv2Ground`: amplitude 6 m, wavelength 260 m, ridged 0.15, rim 55 m.
- The ground collider stays (the savanna is drivable). The ground is flat for 3 m beyond the barrier, so the box collider still matches.
- If cars can leave the barriers, set `colliders = true`.
- Detail: `withered_grass`.
- Red-sand game paths (decal strips) curve off from the verge into the bush.

**Foliage recipe.**
- Grass carpet (needs the alpha fix in §5.4).
- Bush skirts at acacias.
- Dry-grass skirts at rocks.
- Single 2–4 m bushes between groves for scale.

**Set dressing.**
- A game-viewer Land Cruiser parked at the waterhole.
- Ranger signs.
- Dust devils: 2–3 slow particle columns.
- A herd of impala crossing far off: an animated card row.

**Lighting.**
- Highveld sun at 38°, cool shadow ambient (HDRI skybox ambient).
- Thin warm haze, with fog density raised slightly on the rim so the escarpment reads at 50–60 % fog.

**Target 8/10.** Golden rolling bush that fades to a hazy escarpment. Grouped acacias and granite kopjes give rhythm, and one baobab trio and one waterhole give place. The red appears only on paths and verges, so the yellow-black barriers pop.

### 3.3 Victoria Falls: Zambezi Circuit

**Story.** April high water at mid-morning. The air is wet, the spray column can be seen from everywhere, and the gorge drops to wet black basalt.

**Colour script.**

| Role | Share | Hex |
|---|---|---|
| Dominant | 60 % | Mopane olive `#7C8A3F` and dry-grass olive away from the falls; rainforest green `#2E5B2A` only inside the spray zone |
| Support | 30 % | Kalahari red sand `#B5582F` on verges; basalt `#3B3A3C`, wet `#26262A` |
| Accent | 10 % | Spray white `#E8EEF0`, flame lily `#E0452B`, bridge steel `#6E7275` |
| Sky | — | `kloofendal_28d_misty` 4K, sun at 28.6°, exposure 0.45. Fog `#FFFEFF`, heavier near the gorge |

**Landmarks.**
- **The spray column** is the orientation landmark for the whole lap. It stands 400 m tall from 4–6 stacked soft particle and height-fog volumes plus a cloud card. It should be visible from every sector (TERRAIN_RESEARCH §2.7).
- **The Zambezi Bridge:** frame it from the Bridge Approach braking zone.
- **Big Tree baobab:** 24 m, at the esses.
- **The falls curtain:** see from the Falls View Hairpin.

**Rebuilding the falls.**
- The front is 1.7 km at a scale that reads. Use 8–12 cascade segments 60–180 m wide.
- Separate them with **basalt buttresses**: generated prisms, dark, wet on the falls side.
- Each segment is 2–3 stacked scrolling cards at different speeds and widths, plus a lip foam strip at the top. A plunge zone at the bottom is hidden in a mist volume.
- Never show the bottom edge.
- The green rainforest rim spills over the opposite gorge lip.

**Gorge.**
- Replace the box walls with extruded basalt profiles: columnar jointing as vertical normal-map strips (the `basalt_dark_rock` HD set), 2–3 ledges with shrubs, and a ragged top edge with overhanging vegetation.
- The river below gets a white-water ribbon.

**Density by sector.**

| Sector | Look |
|---|---|
| Bridge Approach / Bridge | Curio-market vignette at the border-post booths. The bridge is clear of foliage |
| Cliffside Sweepers | Low scrub on the gorge side so the view stays open. Mopane on the inland side |
| Mopane Flats / Kalahari West | Mopane woodland groves of 3–7, spacing 22 m, half-life 140 m. Teak on red sand. Open glades |
| Big Tree Esses | Baobab hero on the inside, with a crowd and a curio stall |
| Rim Road / Rainforest / Falls View Hairpin | Dense layered canopy: palms in 3–5 clusters at 14 m, understorey skirts, wet road. Canopy may overhang at ≥ 3.2 m (the existing rule) |

**Ground.**
- `Sv2Ground` conforms to the existing plateau colliders, so the gorges stay open.
- Amplitude 3 m.
- Detail is `withered_grass` on the plateau. Use `red_laterite_soil_stones` (0.6) under the forest, and a wet darkening mask in the spray zone.

**Foliage recipe.**
- Mopane woodland: olive, *not* lollipop green.
- Retire the single primitive "lollipop" tree. Replace it with `acacia` plus a mopane model from the gap list in §7, or tint the existing tree olive and vary its scale 0.7–1.3.
- Palms and understorey only in the spray zone.

**Set dressing.**
- Stone and wood carving curio stalls.
- Guides at the viewpoints.
- A baboon troop on the rim wall: 3–5, in a cluster.
- Warthogs on the verge.
- Wet drip effects in the rainforest.

**Lighting.**
- Sun at 28.6° from the east, back-lighting the spray.
- The rainbow only when the sun is behind the camera (the existing logic).
- Heavier height fog in the gorge, so its depth reads as layered haze.

**Target 8/10.** Olive woodland running to a constant towering white plume. The gorge has dark wet basalt layers and a green rim. The falls are a vast, segmented, roaring curtain that disappears into mist, and the steel bridge is framed against it.

### 3.4 Cape Town: Atlantic Circuit

**Story.** A crisp, windy late afternoon. The Cape Doctor has cleared the air, the tablecloth pours over Table Mountain, the Bo-Kaap colours glow, and the Atlantic is deep blue.

**Colour script.**

| Role | Share | Hex |
|---|---|---|
| Dominant | 60 % | Fynbos grey-green `#6E7A4E`, sandstone `#8C8C88`, Atlantic `#1F5F7A` |
| Support | 30 % | Cape granite `#B8A48C`, Graafwater maroon `#7A4A45`, quay concrete |
| Accent | 10 % | Bo-Kaap set `#E85A9B` `#3FA7D6` `#7BC67B` `#F4C542`, protea pink `#D97A8A`, clock-tower red |
| Sky | — | `simons_town_road`, sun at 37.9°, exposure 1.5. Lerp fog 30 % towards `#BDDFFF` |

Hold the Bo-Kaap colours at about 75 % saturation and *only* on the façades. Roofs stay grey.

**Landmarks.**
- **Table Mountain** (330, 0, −2150), 3.35 km × 720 m. Build it as one sculpted mesh:
  - A sheer upper 600 m of sandstone with vertical buttress ribs and horizontal bedding lines.
  - The maroon Graafwater band.
  - Fynbos talus slopes with ravines.

  The plateau edge must be ragged, not a ruler line.
- **The tablecloth:** a flowing cloud sheet on top made of 6–10 overlapping soft cards with scrolling noise, plus a "pouring" curtain card down the north face that fades out by mid-cliff. **Delete the 39 spheres.**
- **Lion's Head** (−1350, 0, −1500): a 480 m peak with a rocky crown, and the flat-topped Signal Hill lower down. Replace the pyramids with sculpted profile meshes; `CtPrism` with 12–20 profile points and noise works.
- **The Waterfront clock tower, Ferris wheel and silo:** frame them from the Waterfront Straight braking zone, with Table Mountain behind them. This is the postcard shot.

**Rebuilding Bo-Kaap.**
- Terraces of 1–2 storeys, each 5 m wide, in **continuous rows** that follow the streets. Step them up the slope by 0.6–1 m per house.
- Flat parapet roofs, stoeps, and one or two minaret silhouettes (gap list). Keep the mosque and kramat out of crash zones (TERRAIN_RESEARCH §3.8).
- Colour order: no two neighbours share a colour, and the sequence repeats only after 7 or more houses.

**Density by sector.**

| Sector | Look |
|---|---|
| Waterfront Straight | Quay crowd and market. Boats in clusters of 3 |
| Harbour Bend | Cranes as a 3-group with varied heights |
| Bo-Kaap | Dense terraces, cobbles, people on stoeps |
| Signal Hill Switchbacks | Fynbos carpet, stone pines in 1–3 groups, granite boulders in 3–5 |
| Table Mountain Hairpin | Clear foreground so the mountain fills the windscreen. Low fynbos only |
| Chapman's Cliff Road | Sea side open. Rock face on the land side with a rockfall half-tunnel. Granite boulders by the water |

**Ground.**
- `Sv2Ground` conforms to the Land colliders (no ground over the sea).
- Amplitude 8 m, ridged 0.35, rim 80 m. The rim reads as the Twelve Apostles foothills.
- Detail: `withered_grass` at 0.7, with granite outcrops on slopes over 25° through the slope mask.

**Foliage recipe.**
- A fynbos carpet: `bush_small_*` plus grass at 4.5 m spacing, mask-patched.
- Protea clumps under the pines.
- Stone pines in 1–3 groups at 55 m spacing.
- No savanna acacias here. Swap any acacia for `umbrella_pine` or the fynbos kit.

**Set dressing.**
- Minibus taxis at the Waterfront.
- Street-food stalls.
- The Noon Gun battery: 2 black cannons on Signal Hill.
- Wind: stronger sway on pines and fynbos, plus a flag on the clock tower.

**Lighting.**
- Crisp sun at 37.9°, deep blue sky.
- Fog density 0.0002 is fine for clarity, but give the mountain a slight aerial tint (fog colour lerp) so it sits 3 km back.

**Target 8/10.** Table Mountain is a believable, layered stone giant with a pouring tablecloth. Bo-Kaap is a colourful row of small houses climbing the hill. The green-grey fynbos slopes roll down to granite and deep-blue sea. The Waterfront postcard is framed from the main braking zone.

---

## 4. Global scatter and placement rules (numbers for the builder)

| Rule | Value |
|---|---|
| Keep-out | No prop footprint within 2 m of the barrier's outer face (`minBeyond`). Trees within 4 m, rocks within 3 m. Poles and signs (along-rules) can stand at 1.5–2.5 m. The existing per-vertex keep-out assertion in `MbDress` stays the final gate |
| Corner inside (30 m before the apex) | Nothing taller than 1.5 m within 12 m beyond the barrier (sightline) |
| Poisson spacing at density 1 | Trees 14–40 m (by species), shrubs 4–8 m, grass 3–6 m, rocks 40–70 m |
| Density falloff | Peak 10–30 m beyond the barrier, half-life 60–160 m. Tree lines thicken again at 250–400 m only as silhouette cards |
| Clusters | Trees 3–7 (odd), radius 6–14 m, hero ×1.25, members ×0.8 ± 15 %. Rocks 3–7, hero ×1.6, members ×0.55 |
| Skirts | 2–4 shrubs per tree at 0.5–1.4 × the tree footprint, on a 200° arc (not a full ring). 2–3 grass tufts per rock |
| Patch mask | Perlin, 35–140 m scale, 40–65 % cover. Makes clearings and groves |
| Scale ranges | Trees 0.8–1.15, shrubs 0.7–1.2, grass 0.7–1.3, rocks 0.8–1.6 |
| Rotation | Random yaw. Trees lean ≤ 2°. Rocks align 0.8 to the ground normal and tilt ≤ 10°. Grass aligns 1.0 and tilts ≤ 5° |
| Sink | 0.15 m × scale for trees, 0.25 m × scale for rocks, 0.05 m for grass. Nothing floats on slopes |
| Repetition | Never the same mesh as the nearest neighbour in a layer (`avoidRepeat`). At most 3 identical buildings in a row; vary height ±1 storey and set back 0–3 m |
| Slope | Trees ≤ 22°, shrubs ≤ 28°, grass ≤ 35°, rocks ≤ 40° |
| Roadside along-rules | Poles every 40 ± 3 m with 5 % gaps. Signs every 150–250 m before braking zones (distance boards at 150, 100 and 50 m). Bollards every 8 m on the Cape Town cliff road |

---

## 5. Builder task list (ordered by visual impact)

Each item has an acceptance check. Capture before and after each one at 1920×1080 (HD plan §6.3). Use the same 4 shots per track: the grid, the main braking zone, one corner exit, and a high wide view.

### 5.1 Ground (all tracks): impact very high, about 1 day

1. Paste `Staging/SceneryV2/Runtime/*.cs` and `Editor/Sv2Build.cs` at the end of `AgentScripts/BuildScene.cs` without their `using` lines (§6).
2. Retrofit: open each scene and run `Sv2Build.Track(id)`, or `Sv2Build.All()`. Folded into BuildScene: call it after each `SaveScene` and **before** `HDVisuals.Track`.
3. Order:
   1. Savanna (simplest; check the box collider still matches inside the barrier).
   2. Mbare.
   3. Victoria Falls (conform mode keeps the gorges open; check the East Lip height).
   4. Cape Town (conform mode, no ground over the sea).
4. Acceptance:
   - No straight horizon line on the ground in any capture.
   - The ground is visible under props with no gaps.
   - `PerfRace` p95 is unchanged within ±0.5 ms. The ground is 64 tiles at 9.4k vertices each, receives shadows and does not cast them.
5. If the ground z-fights the run-off or verge ribbons, raise `sink` from 0.03 to 0.06.

### 5.2 Remove primitive skylines: very high, about 1 day

- **Savanna:** hide the `Mountain` primitives (the recipe does this). Add 1–2 escarpment silhouette cards or meshes at 1.1–1.3 km, ridged, fogged to 55 %.
- **Mbare:** use `cbd_tower_*` only, in the 3 depth layers of §3.1. Replace the kopje spheres with a dome mesh plus a `boulder_*` stack.
- **Cape Town:** build the Table Mountain mesh, a tablecloth of cards, and sculpted Lion's Head and Signal Hill (§3.4). Delete the sphere puffs and pyramids.
- **Victoria Falls:** rebuild the falls segments and buttresses, and the gorge basalt profiles (§3.3).
- **Acceptance:** no `PrimitiveType.Sphere`, `Cube` or pyramid appears in any backdrop at a screen height over 2 %. Grep the scene for `Mountain`, `Kopje Hill`, `CBD Tower` and `Tablecloth` and confirm they are inactive.

### 5.3 Atmosphere and value bands: high, half a day

- **Fog colour:** use the HDRI horizon colour (HD plan §3), then a per-track lerp.
- **Height fog:**
  - URP has no built-in height fog. Use a cheap full-screen height-fog renderer feature, or large soft fog cards at 150, 400 and 900 m on Mbare, Savanna and Victoria Falls.
  - Mbare: dust tone, 0–20 m.
  - Victoria Falls: spray-white, in the gorge.
- **Value check:** in a greyscale capture, the backdrop must be at least 25 % lighter than the mid-ground. Test with ImageMagick: `magick capture.png -colorspace Gray -crop ... -format %[mean] info:`.

### 5.4 Foliage layering and clustering: high, about 1 day

1. **Fix grass alpha first.** The `grass_*` and `dry_grass` packs render black (MbDress comment). Switch their materials to alpha-clip MASK 0.5, double-sided, the same fix as the jacaranda (PHASE23 §7). Without it, every grass layer has to fall back to small bushes.
2. **Run the `Sv2Build` recipes.** Retire the old uniform scatter loops: Savanna lines 146–160 and 195, MbDress "scatter behind the walls" (900 random tries), and the Victoria Falls and Cape Town tree loops. Line numbers shift; search for the comments.
3. **Retire the lollipop tree** at Victoria Falls and the tiny tree grid at Cape Town.
4. **Acceptance:**
   - `Sv2Scatter.Report` shows the cluster counts.
   - No two identical trees are adjacent (`avoidRepeat`).
   - Captures show groves with gaps, not evenly spaced dots.

### 5.5 Grounding seams: high, half a day

- **Wear band and swale.** `Sv2Ground` already supplies them: a wear-colour band, and a 0.35 m swale at 6 m.
- **Contact-shadow strips.** Lay a dark, soft-edged quad (alpha-blended, multiply 0.6), 1.2 m wide, along the outer foot of every barrier ribbon and building. Generate it from `WallV` and the merged-group bounds.
- **Grass and dirt skirts.** Put them at the feet of walls and buildings using a Skirt rule anchored on building footprints.
- **Acceptance:** a close capture of the wall base shows a soft transition, not a knife edge.

### 5.6 Landmarks and sightlines: high, about 1 day

1. Place or rebuild the landmarks listed in §3.
2. Run `Sv2Landmarks.Audit`, which `Sv2Build` logs. The target is **at least 1 framed landmark in every braking zone**: |yaw| ≤ 25°, pitch 2–15°, angular height ≥ 3°, not blocked.
3. Where a zone fails, use `Sv2Landmarks.Frame` to work out where a secondary landmark should go: a water tower, a billboard, a smoke column or a tall tree.

### 5.7 Mbare mid-ground roofscape: high for Mbare, about 1 day

- Build the plots, roofs, yard trees and lines described in §3.1.
- Stagger the flats, add laundry, and add satellite dishes.
- **Acceptance:** in `RD_hud_mbare` framing, the band above the walls has a roofline and canopies over at least 60 % of its width.

### 5.8 Victoria Falls curtain, spray and gorge: high for Victoria Falls, 1–1.5 days

Build §3.3. **Acceptance:** at the Falls View Hairpin, the falls read as several cascades, the bottom is hidden in mist, and the spray column is visible from every sector capture.

### 5.9 Cape Town mountain and Bo-Kaap: high for Cape Town, 1–1.5 days

Build §3.4. **Acceptance:** the Table Mountain silhouette has a ragged plateau and visible cliff banding. The tablecloth is a sheet, not puffs. Bo-Kaap houses are at most 2 storeys and in rows.

### 5.10 Roadside kits: medium-high, about 1 day

- ZESA poles at Mbare with **catenary wires**: a sag of 0.6–1.0 m, drawn as a 4-segment line mesh between poles.
- Distance boards (150/100/50) before braking zones.
- Painted-kerb variation.
- Crowds in clusters at braking zones and hairpins, 6–20 people per cluster, with gaps between clusters.
- Cape Town cliff-road bollards.
- Victoria Falls game-warning signs (fictional, SADC style).
- Lived-in decals: oil stains, tyre-mark arcs, sealed cracks, patched tar. **No litter piles.**

### 5.11 Colour pass: medium, half a day

- Apply the §3 colour scripts: desaturate the Mbare ground, make the Savanna ground grass-gold, change Victoria Falls' woodland from green to olive, and turn Cape Town's ground fynbos grey-green.
- Re-check that the barriers and kerbs remain the most saturated near-track elements.

### 5.12 Life and motion: medium, about 1 day

- Wind sway on foliage: a vertex shader or the glTF material wind, if available.
- Laundry cloth sway.
- Smoke columns.
- Birds (circling kites over Mbare, egrets at the Savanna waterhole).
- Dust devils.
- Wildlife idles in clusters of 3.

### 5.13 LOD and impostors: as needed for the budget

- Trees beyond 250 m become billboard impostors or cross-quads baked from the LOD1 model.
- The silhouette band beyond 400 m uses tree-line cards.
- Keep Mbare p95 ≤ 16.7 ms. Today it is 13.5 ms with 2.82 M triangles (PHASE23 §6), which leaves about 3 ms. Expect the ground to cost about 0.2 ms, and the scatter (once it uses impostors) 0.5–1.5 ms.

### What to remove (checklist)

- Savanna: the 26 `Mountain` spheres, and the uniform random acacia and kopje scatter.
- Mbare: the box `CBD Tower` fallback (once the models import), the `Kopje Hill`/`Kopje Boulder` spheres, three identical flats in a row, buses lined up in the open, and the 900-try uniform scatter.
- Victoria Falls: the lollipop tree mesh, the flat single-plane falls, and the box gorge walls.
- Cape Town: the sphere tablecloth, the box Table Mountain, the pyramid peaks, the tower-block Bo-Kaap, the tiny tree grid, and any acacia.
- Everywhere: identical props at fixed intervals (anything placed with `i += 23`-style stepping), and any prop floating above or sunk deep into the ground.

---

## 6. Code: `AgentScripts/Staging/SceneryV2/`

All files are in C# 9. Their `using` lines are a subset of BuildScene's, so they can be pasted at the end of `BuildScene.cs`. Compile check: `zsh AgentScripts/Staging/SceneryV2/check.sh`. The player pass covers game scripts plus Runtime. The Editor pass covers game scripts, `BuildScene.cs`, Runtime and Editor, and falls back to a `SceneryAssets` stub if BuildScene is mid-edit. The latest run is **COMPILE OK** with 0 SceneryV2 warnings. None of this code has run in Unity yet.

| File | What it does |
|---|---|
| `Runtime/Sv2TrackField.cs` | Distance field from the centreline. `Query(p)` returns the side, centre distance, **metres beyond the barrier's outer face**, arc, track height and right vector. It is exact near the track (segment projection seeded by a 4 m raster) and a lower bound beyond `reach`. `FromTrackPath(tp, mask)` finds each barrier's outer face by raycasting the wall colliders, so it works on any built scene. It also has exclusion zones (`Sv2CircleZone`, `Sv2BoxZone`, `Sv2FuncZone` wrapping `VfInGorge`/`CtInSea`) and `Sv2Occupancy`, a spatial hash shared by all layers |
| `Runtime/Sv2Ground.cs` | Chunked ground mesh (default 8×8 tiles × 96² quads). Height is **flat at track height up to `flatBeyond`**, then smoothstep-blended fBm relief (optionally ridged), plus a swale behind the barrier, a rising rim at the edge, and `extraHeight`/`hole`/`baseHeight` hooks. Vertex colours carry wear, vegetation, tint and slope. `BakeMacro()` bakes a top-down colour map (2048², ~0.8 m/px) for plain URP Lit plus HD Detail. `Height()`/`Normal()` are shared with the scatter. MeshColliders are optional |
| `Runtime/Sv2Scatter.cs` | `Sv2Rule` has three modes. **Poisson**: variable-radius Bridson. Density depends on distance beyond the barrier, a Perlin patch mask and a custom mask, with side and arc filters. Clusters of odd counts with a hero member. **Skirt**: rings a previous layer on a 200° arc. **Along**: roadside kits with jitter, gaps, both or alternating sides, facing the track. All modes share the footprint occupancy test, slope limit, ground alignment, sink, lean and `avoidRepeat`. `Report()` summarises the run |
| `Runtime/Sv2Landmarks.cs` | `Zones()` finds braking zones (heading change ≥ 45° in 80 m; braking point 90 m before) and straights ≥ 250 m. `Frame()` gives the position and height needed for a landmark at a given yaw and pitch from a zone. `Audit()` prints yaw, pitch, angular size and blocked/clear for each zone and landmark, with an occupancy-based blocker |
| `Editor/Sv2Build.cs` | Glue for the open scene. `Track("mbare"\|"savanna"\|"vicfalls"\|"capetown")` and `All()` do the following: build the field from the TrackPath; bake the macro map; create the ground material; spawn the ground tiles; hide the old ground renderers (the colliders stay); run the recipe rules through `SceneryAssets.Place` with tilt applied after the yaw; seed occupancy from the existing dressing; run the landmark audit; hide the listed primitives; save. Recipes hold the §3 numbers |

**Folding into BuildScene (instead of the retrofit).** Build `new Sv2TrackField(center, (i, s) => WallFace(i, s) + Thick(i, s))` from the arrays BuildScene already has. For the gorge and sea, pass `hole: p => VfInGorge(p, 0)` or `CtInSea(p, 0)`. Then use `PI(key, Matrix4x4.TRS(pos, rot, scale))` inside `MbDress` so placements merge per sector, which is cheaper than individual `Place` copies.

**Known limits**
- `FromTrackPath` raycasts can hit grid cars or gate poles if they have colliders. Run it before the cars spawn, or mask to the barrier layer.
- The macro bake calls `Height()` about 5M times, so expect tens of seconds per track.

---

## 7. Asset gaps (fetch next, or build procedurally)

**Licence policy:** CC0 or CC BY only. No NC or ND, and no ripped models. Licences and triangle counts below come from the Sketchfab search API on 2026-11-29. **Check each model page before downloading**, then run it through the existing `prep_phase23.py` (decimate, primer, brand check).

| Gap | In-game size | Tri budget (LOD0) | Candidate (uid, licence, faces) or build |
|---|---|---|---|
| Mopane / generic olive woodland tree (replaces the lollipop) | 8–12 m | ≤ 8k | "Acacia Trees FREE Low Poly", LadyLionStudios, `51ec4d9884584c3591c6e7e08ae0b18e`, CC BY, 14.6k. Or tint the existing `acacia` olive with a rounder crown. Second choice: "Free Acacia African", horatimer, `8ecbf19fc881403c8183cfe3892371ea`, CC BY, 33.9k (decimate) |
| Termite mound | 1.5–3 m | ≤ 2k | "Low Res Termite Mound", rawnsley, `66baff57f6374edc8bd7288eca62d4d9`, CC BY, 98k (decimate to 2k). Or procedural: a noisy cone with a laterite material |
| Stylized grass clump (alpha fix fallback) | 0.4–0.9 m | ≤ 300 | "Stylized Hand-Painted 3D Grass Clump", Manalishi, `c4dc827b54b04f158f476c2c52b71355`, CC BY, 756 |
| Rock and grass mixed kit | 0.5–4 m | ≤ 3k each | "Rock and Grass Pack – Low Poly", NiloJoe, `810950dc457a42679e40a75d5585d6fc`, CC BY, 19k total |
| Cliff modules (gorge, Chapman's) | 20–60 m | ≤ 6k | "Cliff \| Low-Poly \| Game-ready", keam.wf, `918dc8e1b1f0443993a251c1302510bf`, CC BY, 17.5k. "Desert Cliff 6", WireframeArt, `ed2e9c7e976e4768868481e4a5c63f6f`, CC BY, 13.9k. Or extruded basalt profiles (procedural, preferred for the gorge) |
| Table Mountain backdrop | 3.35 km × 720 m | ≤ 20k | "Table Mountain", re-lar, `e7f346475de845968628106b26b914cb`, CC BY, 21k. Check its shape against `ArtRefs/capetown/table_mountain_city.jpg`. Or procedural: sculpted profile extrusion with noise (§3.4) |
| Water tower (Mbare / Savanna landmark) | 15–25 m | ≤ 8k | "Water Tower", ahmagh2e, `4e98f8c8fe4e4e9fae250a026974fe99`, CC BY, 7.5k (same author as our stadium seats) |
| Minaret silhouette (Bo-Kaap, respectful, distant only) | 15–20 m | ≤ 5k | "Minaret V2", 1shxxn, `900f9acf0ba640e59c34535f93241b9e`, CC BY, 19.6k (decimate). Better: a simple procedural Cape-style minaret to match the Auwal Mosque's modest scale, then a local review |
| Laundry line | 4–8 m | ≤ 2k | "Laundry Day", jimbogies, `4992d6b6d6bf4e6db538eced710bf86f`, CC BY, 4.7k. Or procedural cloth quads on a catenary (preferred, so it can sway) |
| Roadside billboard | 6 × 3 m | ≤ 1k | "Low-poly Billboard Pack", staticcc, `f5da73b8050a4e7d9fce53b6171ccbc7`, CC BY, 2k. Fictional brands only |
| Power line pylon (Mbare edge, Savanna horizon) | 20–30 m | ≤ 4k | "Railway_ Power_lines", tennyson069, `ab1be435d7c34161b9611f0d37426243`, CC BY, 9.5k. Or procedural lattice |
| Warthog (Victoria Falls verge) | 1.4 m | ≤ 10k | "Warthog – Standard edition", joshuawatt811, `e2d23c845eb34df2a286915890bb621a`, CC BY, 38k (decimate; check rig) |
| Baboon (Victoria Falls rim) | 0.7–1 m | ≤ 10k | None found at an acceptable licence and size. "Baboon", danielpett, `8bf18c30f52142c58229728492f58016`, CC BY, is a 500k scan with no rig. **Gap**: use a distant silhouette card |
| Protea / fynbos shrub | 0.5–1.5 m | ≤ 1.5k | The scans are 0.5–0.85 M tris ("Pincushion Protea", David.Antalek, `d31ae4e0…`, CC BY). Too heavy. **Build procedurally**: cross-quad shrub, protea head as a low sphere with petal cards |
| Corrugated roof kit (Mbare roofscape) | 4×6 to 8×12 m | ≤ 300 each | **Procedural.** Box shell plus a corrugated detail (HD `corrugated_iron` set) and lean-to variants |
| Silhouette ridge and tree-line cards | 0.5–3 km wide | ≤ 2k | **Procedural.** Extruded noise profile, unlit-ish or fog-matched |
| Falls cascade cards, spray volumes, tablecloth sheet | — | Cards | **Procedural.** Scrolling noise and flow textures (128–512 px generated in BuildScene style) |
| Cape Town minibus taxi | 5 m | ≤ 10k | Reuse `kombi`/`danfo` with a white livery. Different paint from Zimbabwe |
| Distance boards, game-warning signs (SADC) | 1–2 m | ≤ 200 | **Procedural.** Box plus a generated texture |
| Pothole and oil decals | 0.5–2 m | Quads | **Procedural** textures, or Poly Haven CC0 (`asphalt_04` cracks are already staged) |

Total new download, if every model is taken: about 60–90 MB raw. All are small.

---

## 8. Moodboard index (`ArtRefs/`)

`ArtRefs/REFERENCES.md` has the full URLs and licences. Highlights, by principle:
- **Clusters, foliage layering, clean ribbon road:** `racing/artofrally_autumn_foliage.jpg`.
- **Warm atmospheric haze:** `racing/artofrally_wheat_haze.jpg`.
- **Ground blending, vista:** `racing/fh5_desert_coast.jpg`.
- **Landmark at the end of the road:** `racing/horizonchase_desert_landmark.jpg`, `savanna/matobo_road_kopje.jpg` (a road pointing straight at a granite kopje; the template for Savanna and Mbare kopje framing).
- **Realistic street with stylized effects:** `racing/nfsunbound_street_kit.jpg`.
- **Savanna:** `savanna/acacia_serengeti.jpg` (density falloff, lone acacias), `savanna/hwange_landscape.jpg` (bush ridges into haze, the value bands), `savanna/baobab_*`.
- **Victoria Falls:** `vicfalls/vicfalls_curtain.jpg` (scale and segmentation), `vicfalls/zambezi_gorge.jpg` (dark basalt with green rim), `vicfalls/vicfalls_bridge.jpg`, `vicfalls/vicfalls_rainbow.jpg`.
- **Cape Town:** `capetown/table_mountain_city.jpg` and `capetown/table_mountain_tablecloth.jpg` (the mesh and cloud targets), `capetown/bokaap_houses.jpg` (scale and rows), `capetown/chapmans_peak_drive.jpg`, `capetown/va_waterfront_clocktower.jpg`.
- **Harare:** `harare/harare_jacaranda_avenue.jpg`, `harare/harare_from_kopje.jpg` (the real skyline layering), `harare/chiremba_balancing_rocks.jpg`, `harare/mbare_market_2010.jpg`, `harare/mbare_bus_terminus.jpg`.
- **Stylized kits:** `stylized_env/*` (ArtStation covers, all rights reserved; for looking only).

**Research notes.** Pinterest needs a login, so I went to the sources behind the pins: Steam store screenshots, ArtStation, 80.lv, GDC and Wikimedia Commons. FH5, Art of Rally and Horizon Chase have not published per-location palette breakdowns, so the technique comes from 80.lv breakdowns, the HZD and Far Cry 5 procedural talks, and a rally level-design article. I found no stylized concept art of Victoria Falls or Cape Town, so photo references stand in for it. A Harare resident and a Cape Town resident should review the blockouts before release (TERRAIN_RESEARCH §4).

---

## N1 asset prep results

Done 2026-11-29 by the N1 agent with no Unity. Each model page was checked through `GET /v3/models/{uid}`: downloadable, licence, author, and the name, description and tags searched for rip signs. 13 models were downloaded, 47.8 MB raw. Disk was 16.6 GB free before the fetch.

- **Raw files:** `SketchfabStaging/scenery_v2/*.glb`.
- **Game-ready copies:** `SketchfabStaging/scenery_v2/prepped/*.glb` (all animation-free).
- **Credits:** `SketchfabStaging/scenery_v2/CREDITS.txt` (title, author, profile, licence, URL and the changes made).
- **Reports:** inspection JSON in `_inspect/` (raw) and `_inspect_prepped/`, renders in `_renders/` (`prepped_*.png` are front, side and top views).
- **Scripts:** `AgentScripts/Staging/SceneryV2/assets/`:
  - `fetch_meta.py` checks licences and rip signs.
  - `search.py` searches Sketchfab.
  - `download_n1.py` downloads, with a 6 GB disk floor and a 150 MB cap.
  - `prep_n1.py` makes the prepped copies. It reuses the Phase23 helpers and adds crop-radius, target-tris decimation, alpha mode, texture dilation and texture strip.
  - `dump_images.py` writes out the embedded images.

All files are licensed **CC Attribution**. None has animations or skins. "u" means glb units. The builder's `SceneryAssets.Spec` fit base-centres the model and scales it, so the **Fit** column gives the `fit`/`target` to use.

| Key (prepped file) | Source (author, uid) | Raw size (u) / units | Tris raw → prepped | Fit | Placement / builder notes |
|---|---|---|---|---|---|
| `tree_acacia_lowpoly` | Acacia Trees FREE Low Poly (LadyLionStudios, `51ec4d98…`) | 3 trees, each ~22 u wide × 23 u tall, ground at y = 3.18 | 14.6k → 12.9k (~4.3k per tree) | `Height` 8–12 | **Woodland tree #1.** Keep one tree per Spec: A = `Object_8`,`Object_10`,`Object_9` (z ≈ −24); B = `Object_6`,`Object_4`,`Object_5` (z ≈ 0); C = `Object_14`,`Object_12`,`Object_13` (z ≈ +27). Leaves are already `MASK`, tinted olive at 55 % and edge-padded. The backdrop sphere, ground planes and a 65 u boulder were dropped. Vary scale 0.7–1.3 and yaw. `trunkRadius` ≈ 0.25 m |
| `tree_acacia_african` | Free Acacia African (horatimer, `8ecbf19f…`) | 4 trees in a row along z, ~0.6 u tall (cm-ish) | 33.9k → 8.9k (~2.2k per tree) | `Height` 6–10 | **Woodland tree #2, the low and dense understorey.** Trees sit at z ≈ +80/0/−100/−165 (bark nodes `mossybark02*`, leaves `*branch*`). Two are leafy and two are bare (good for the dry season). The leaves were `BLEND` and are now `MASK` 0.4, tinted olive at 50 %. The bark was decimated by vertex clustering and looks coarse up close, so keep it more than 15 m from the road |
| `rock_termite_mound` | Low Res Termite Mound (rawnsley, `66baff57…`, photogrammetry) | 1.43 × 1.88 × 1.41 u after the crop / cm | 98.4k → 1.6k | `Height` 1.5–3 | A spire mound. Cropped to r = 0.7 u around the summit; the 10 m ground disc was removed. Sink 0.1 m, because the scan base is ragged. No collider is needed (verge only). Tint toward laterite `#A0522D` per track if it reads too pale |
| `veg_grass_clump` / `_green` | Stylized Hand-Painted 3D Grass Clump (Manalishi, `c4dc827b…`) | 0.26 × 0.32 × 0.33 m | 756 (over the 300 budget) | `Height` 0.4–0.9 | Modelled blades with **no alpha**, so it cannot render black. Straw tint (`veg_grass_clump`) and olive tint (`_green`). Pivot is ~0.1 m off-centre in x; the fit re-centres it. Over budget: use `staticBatch = false` + instancing and `cull` 0.04, or keep it within 30 m of the road and use the fixed cards (below) further out |
| `rock_cliff_lowpoly` | Cliff \| Low-Poly \| Game-ready (keam.wf, `918dc8e1…`) | 33.3 × 14.6 × 16.3 m | 17.5k → 5.4k | `Length` 20–60 | Grey rock with moss on top: the VicFalls gorge walls (moss reads as spray-fed growth). For basalt, paint channel `Scene_-_Root` toward `#3E3A36`. The face is the long x side. Base y = −6.1, so sink 1–2 m |
| `rock_desert_cliff6` | Desert Cliff 6 (WireframeArt, `ed2e9c7e…`) | 30 × 18.5 × 29.5 m (×0.01) | 13.9k → 5.1k | `Length` 20–60 | A red layered sandstone butte with a sand apron. Use it for Savanna kopje backs and the dry gorge rim, and tint it greyer for Chapman's (granite + sandstone). Only the 13k "High" LOD ships in the glb, so it was decimated here |
| `landmark_table_mountain` | Table Mountain (re-lar, `e7f34647…`) | 7050 × 2693 × 7159 u, horizontal ≈ 1 u = 1 m, **vertical exaggerated ×2.5** | 21k → 4.9k | **Non-uniform**: `(f, 0.40 f, f)` gives true height. The doc's 720 m backdrop is `(f, 0.27, f)` | **North (the city face) = −Z**, so face −Z toward the track. The flat table runs x ≈ −370 … +2690 u, z ≈ −2570 … −430 (north half). The scale bar, north arrow and caption mesh (`Object_6`) were dropped. **The satellite texture was removed** (third-party imagery, licence unclear), so the material is flat `#7D7B70`; give it a slope/height rock shader or the HD rock set. ⚠ The tile is a block with vertical skirt walls: the north edge stands up to 1500 u (median 790), so sink it ≥ 0.3 × height into haze or hide it behind a procedural foreground ridge or the city. The grid is ~140 m, so there are no cliff bands; it is good as a silhouette, and the procedural profile in §3.4 is still the fallback for the front face |
| `landmark_water_tower` | Water Tower (ahmagh2e, `4e98f8c8…`) | 0.98 × 3.0 × 1.14 u (×0.01) | 7.5k | `Height` 15–25 | US-style wooden tank on a lattice with a ladder. The "tower-defense" tag is the author's category, not a rip. The tank and legs share one atlas, so paint it galvanised or rust via the material colour if needed. The ladder is on one side; the facing does not matter at a distance. One per track as a landmark |
| `landmark_minaret_small` | Minaret (fr0m_1ns1d3, `bde6dcab…`) | 4.1 × 18.7 × 4.7 m (×0.01) | 1.4k | `Height` 15–20 | Maghreb-style slender hexagonal tower with a lantern. Distant Bo-Kaap silhouette only. Paint white with a green cap to suggest Cape mosques, and keep it out of crash zones (TERRAIN_RESEARCH §3.8). Base y = 0.51 u, which the fit handles. Needs a local review, as noted in §7 |
| `prop_clothesline` | Laundry Clothesline (ngdkh, `6f13cc3c…`) | ~20 × 5.5 × 16.5 u after the rack drop | 8.7k → 2.5k | `Length` 4–8 | Mbare and flats laundry. The main line with garments is node `*mat 4*` (decimated to 1.4k); `*mat 1*`, `*mat 2*` and `*mat 3*` are short extra lines, so keep `~mat 4` for the cheapest single line. The pole rack (4.6k) was dropped. Hang it between flats or poles; it has no sway (the procedural catenary in §7 is still preferred for motion) |
| `road_billboard_pack` | Low-poly Billboard Pack (staticcc, `f5da73b8…`) | 3 boards along x, 12.7 × 6.9 × 8.9 m (×0.01) | 1.9k | `Height` 6–7 per board | ⚠ The source posters were **real brands** (Pepsi, BMW, a car-dealer ad). The prepped copy replaces them with **blank** off-white panels. Each poster is its own 4-tri quad: `Object_2`/`lambert2SG`, `Object_3`/`lambert3SG`, `Object_4`/`lambert4SG`, ~3.6 × 3.3 m (square, not 6 × 3). Assign fictional Sunscar ad textures to those materials. The frame atlas is `Object_5`. Keep one board per Spec by keeping its poster quad plus the frame, and check which frame part each poster sits on |
| `road_power_pylon` | High Voltage Transmission Line Tower (tileable) (mednios, `cbeec33d…`) | tower 4.8 × 11.0 m + wires to z = −43.8 m | 2.8k | `Scale` 2.0 (22 m tower) | Lattice tower plus a sagging 3-wire span in one mesh, **tileable**: towers are 43.8 × f apart along −Z. The bounds include the wire span, so after the base-centre fit the tower sits +21.9 × f from the placed position along +Z: offset placement by that amount. Tinted galvanised grey (was navy). Replaces the miniature-railway "power lines" model in §7 (skipped below) |
| `animal_boar` | Boar (polynudj, `fdd9a3b9…`) | 1.59 × 2.71 × 4.66 m | 4.0k | `Length` 1.4 | **Warthog stand-in** (no CC-BY warthog animal exists on Sketchfab). It has tusks and a mane. Tinted grey-brown `#6B6058`. Front = **+Z** (snout at z = 4.1). Static pose, no rig. Use it at 20 m or more on the VicFalls verge in groups of 2–4 (sow plus piglets at 0.6×). Up close it reads as a European boar, not a warthog |

**Skipped or replaced (§7 candidates):**
- **"Warthog – Standard edition" (joshuawatt811, `e2d23c84…`).** It is the **Halo** vehicle (fan art: tags halo, 4x4, futuristic), not the animal, and it is third-party game IP. Every other "warthog" hit is also Halo or the A-10 plane. Replaced by `animal_boar`.
- **"Boar" (anru97580, `30e7851e…`).** Its description says "this model from Wild Zoo Animals Hunting City", a game rip.
- **"Wild Boar – Male" (Dakta.Grower.Nzl, `12f70803…`).** It has 73 animations and no description, so its origin is doubtful.
- **"Crash Bandicoot – Wild Boar" and "Turok: Evolution – Wild Boar".** Game rips.
- **"Laundry Day" (jimbogies, `4992d6b6…`).** It is an indoor **coin-operated laundromat** scene, not a washing line. Replaced by `prop_clothesline`.
- **"Railway_ Power_lines" (tennyson069, `ab1be435…`).** A model-railway **catenary mast** with no texture, not a pylon. Replaced by `road_power_pylon`.
- **"Minaret V2" (1shxxn, `900f9acf…`).** An Andalusian stone fortress tower at 19.6k tris, too heavy and not Cape-like. Replaced by `landmark_minaret_small` (1.4k).
- **"Rock and Grass Pack" (NiloJoe, `810950dc…`).** Not in the N1 list, and it is AI-generated (Nilo AI). Not downloaded.
- **Baboon, protea and the other §7 "procedural" rows.** Not fetched, as planned.

**Black grass (Phase 2 `veg_dry_grass` and `veg_grass_pack`): diagnosis and fix.** Diagnosed from the glb data and the glTFast 6.21 material code; **not verified in Unity**.

1. **`veg_dry_grass` (Pixel-bit).** The material is `alphaMode: BLEND`, so glTFast makes it transparent: ZWrite off, the DepthOnly pass disabled and no shadows. Its texture is 88 % alpha 0, and the RGB under those texels is black (mean RGB 6,5,3). Bilinear filtering and the mip chain mix that black into the thin blades, and overlapping blended cards stack it up. The result is near-black clumps at distance, plus sorting errors.
2. **`veg_grass_pack` (juhyt80).** This one is already `MASK` (cutoff 0.45, double-sided). Its RGB under alpha is grey, but the **albedo itself is very dark**: sRGB about (64, 47, 22), which is roughly 0.05 linear. With back-lit card faces it reads as black. The alpha also thins in the mips at cutoff 0.45, so the blades break up at distance.

**Fix, preferred: swap the files.** Use the fixed copies, which need no code change. glTFast then builds a cut-out material (`_AlphaClip = 1`, `_ALPHATEST_ON`, render queue AlphaTest 2450):
- `SketchfabStaging/scenery_v2/prepped/veg_dry_grass_fixed.glb`: `MASK` with `alphaCutoff` 0.35, RGB padded into the transparent texels.
- `SketchfabStaging/scenery_v2/prepped/veg_grass_pack_fixed.glb`: `MASK` with `alphaCutoff` 0.3, RGB padded, albedo lifted ×2.2.

Copy them over `Assets/SunscarRun/Art/Environment/Grass/veg_dry_grass.glb` and `veg_grass_pack.glb`, keeping the file names so the `.meta` GUIDs stay valid, then reimport. The node and material names are unchanged, so the existing `keep = T(g + "-material")` Specs still work.

**Fix in code instead.** If the builder keeps the old files, apply this to every material of those renderers before `Combine`:

```csharp
static void CutoutFoliage(Material m, float cutoff)   // glTFast glTF-pbrMetallicRoughness graph (URP)
{
    m.SetFloat("_Surface", 0f); m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
    m.SetOverrideTag("RenderType", "TransparentCutout");
    m.SetFloat("_SrcBlend", 1f); m.SetFloat("_DstBlend", 0f); m.SetFloat("_ZWrite", 1f);
    m.SetFloat("_AlphaClip", 1f); m.EnableKeyword("_ALPHATEST_ON");
    m.SetFloat("alphaCutoff", cutoff);                 // glTFast property name (URP Lit uses _Cutoff)
    m.SetShaderPassEnabled("DepthOnly", true); m.SetShaderPassEnabled("ShadowCaster", true);
    m.renderQueue = 2450;                              // AlphaTest
    m.SetFloat("_Cull", 0f);                           // double-sided cards
}
```

Use cutoff 0.35 for dry grass and 0.3 for the grass pack. `veg_grass_pack` also needs a brighter base colour: the glTF factor is capped at 1 in the file, but Unity accepts a `baseColorFactor` above 1, so set it to about (2.2, 2.2, 2.2, 1), or use the fixed glb. The black texels under alpha cannot be fixed in code, so the file swap is the better fix for dry grass. Also set `shadows = false` (already done) and keep `cull` 0.04.

**Verify in Unity (owner of the Editor).** Import the prepped glbs and check, in a capture at 10, 30 and 60 m, that:
- the leaves and grass show no black cards or fringes;
- the acacia leaves clip correctly (`MASK`);
- the Table Mountain skirt is hidden.

## N1b realism assets

Written 2026-11-29 (task N1b). The owner says the trees look fake (sphere/flattened-sphere canopies on cylinder trunks) and the houses are coloured blocks. This pass finds, downloads and preps realistic replacements and stages the C# key table. **Nothing here has run in Unity; nothing in `Assets/` changed.**

**Files**
- Downloads: `SketchfabStaging/realism/*.glb` (16 kept, 88 MB downloaded in all, 3 rejected and deleted). Licence, author and URL per file: `SketchfabStaging/realism/CREDITS.txt` (every model is **CC BY 4.0**, page licence checked through the API at download time); per-model metadata in `_meta/`, inspection reports in `_inspect/` and `_inspect_prepped/`, flat previews in `_renders/` and `_renders_prepped/`.
- Prepped copies (what goes into `Assets/`): `SketchfabStaging/realism/prepped/` (29 files, 67 MB, textures ≤ 1K).
- Scripts: `AgentScripts/Staging/Realism/` — `search.py` (likes-sorted, CC0/CC-BY only), `thumbs.py`, `userlist.py`, `download_realism.py` (≤ 250 MB, stops < 6 GB free), `prep_realism.py` (split, thin, decimate, zcap, keyed alpha, MASK, tint; reproducible), `RealismAssets.cs` (key table + roles + `Place`), `check.sh` (compile check: **COMPILE OK** with the current `BuildScene.cs`, editor defines).

### 1. Inventory: what is still built from primitives

Counts are from the code (seeded scatter, so "≈" where a loop's hit rate depends on keep-out rejects).

| Track | Builder (BuildScene.cs) | Recipe | What it makes | Count | Model today? |
|---|---|---|---|---|---|
| Cape Town | `CtDress` → local `Pine(h)` | cylinder trunk + 2 squashed spheres | umbrella pines: switchbacks (step 16), hairpin (14), cliff road (22), waterfront (30) both sides; infield 220×40 %; south hills 160×50 % | ≈ 250–300 | only the first **30 near** ones use `umbrella_pine`; everything else is the lollipop |
| Cape Town | `CtDress` → `Shrub(s)` | squashed sphere + protea sphere | fynbos: every 3.5 m along the whole lap, 0–30 m, plus infield/south | ≈ 1,500+ | none |
| Cape Town | `CtDress` Bo-Kaap block | 7 cubes per house (box, parapet, band, door, windows) | 2-storey terraces both sides of the Bo-Kaap sector (every 3rd sample) + kramat (cube + sphere dome) | ≈ 30–50 | none (the 8 *upper* blocks use `bokaap_block`) |
| Cape Town | Waterfront / Chapman's | cubes, cylinders | clock tower, wheel, silo, cranes, 8 boats, cliff slabs, 60 sphere boulders | — | landmarks, not in N1b scope (cliff: see `rockcliff`) |
| Victoria Falls | `VfDress` → `Palm(h)` | cylinder + 7 cube fronds | rainforest palms after the 40-model cap | most of the 30 % palm share | `palm_date`/`palm_coconut` for 40 |
| Victoria Falls | `VfDress` → `Broadleaf()`, `Ebony()` | cylinder + 1–2 spheres | rainforest canopy (5.5–9 m steps over 2068–2580 + straight + 410–640) | ≈ 250 | none |
| Victoria Falls | `VfDress` → `Mopane(h)` | sphere shrub, or cylinder + 2 spheres | mopane woodland 640–2068 (7 m + 14 m steps) + 160 infield | ≈ 450 | 8 acacias only |
| Victoria Falls | `VfDress` flame lilies | thin cylinder + sphere | 120 | 120 | none (keep: tiny) |
| Victoria Falls | `VfDress` hotel / border booth | cubes + cylinder colonnade | 1 hotel, booths | 3 | none |
| Victoria Falls | `VfDress` → `Baobab()` | cylinders + spheres | fallback only | 0–2 | `baobab` models |
| Mbare | `MbDress` → `Tree(false)` | 3 cylinders + 5 spheres | flamboyants (Rufaro 860/930/1000, Kopje 2000/2110, …) | ≈ 6–10 | none |
| Mbare | `MbDress` → `Tree(true)`, `House()`, `Flats()` | spheres / cubes | fallbacks only (jacaranda, township modules, flats models exist) | 0 | yes — but the township "modules" are primer cubes and read as blocks |
| Mbare | `Mbare()` CBD `Box(...)`, kopje spheres | cubes, spheres | fallback towers / the kopje | 0 towers / 1 kopje | towers: `cbd_tower_*` |
| Savanna | `Savanna()` → `Acacia()` via `AcaciaAny` | cylinder + 3 squashed spheres | **LOD1 of every model acacia** + fallback | 70 scatter + ≈ 40 run-off | `acacia` LOD0 only — the lollipop shows from mid-distance on |
| Savanna | `Kopje()`, "Mountain" | spheres | kopjes / backdrop | 30 / 26 | boulders over kopjes; mountains are §5 work |

Sketchfab models already in use (from `docs/CREDITS.md`): jacaranda (RokoSama), acacia (evolveduk), baobab ×2, candelabra, date palm (PlantCatalog), coconut palm (evolveduk), umbrella pine (rhcreations), bush pack (lolipop_1707), Modular Slums, double-brick / jade flats (novusod), urban city pack, Mediterranean kit (Bo-Kaap upper blocks), European pack, plus N1's acacia_african / acacia_lowpoly / grass clump (staged).

### 2. Chosen models

| Key (RealismAssets) | Prepped file | Source (author, CC BY 4.0) | Real size used | Tris LOD0 / LOD1 | Why |
|---|---|---|---|---|---|
| `stone_pine` | tree_pine_kcisa(+_lod1) | "KCISA … 소나무 (Fine Tree)" — kcisameta | H 13 m | 6.0k / 1.9k | flat, layered crown on a bare leaning trunk = Italian stone pine; alpha-cut needles |
| `umbrella_pine` (existing) | + tree_umbrella_pine_lod1 | "Umbrella Pine" — rhcreations | H 12 m | 13.2k / 5.3k | second silhouette; now has a LOD1 so it can replace every primitive pine |
| `thorn_acacia` | tree_acacia_lexram(+_lod1) | "AcaciaTree" — lex_ram | H 9 m | 13.1k / 5.1k | wide flat-topped umbrella thorn; leaves keyed from white → MASK, olive grade |
| `broadleaf_a/_b` | tree_broadleaf_a/_b(+_lod1) | "Trees (low-Poly, 4k Tris / Tree)" — Sereib | H 10 / 9 m | 4.7k / 1.9k | photo-textured broadleaf: Mbare yard trees, VF woodland |
| `flamboyant_a/_b` | same files | Sereib, leaf channel painted `LeafFlamboyant` | H 9 / 8.5 m | 4.7k / 1.9k | spreading crown + flame-red grade = Delonix regia |
| `canopy_a/_b` | tree_canopy_a/_b(+_lod1) | "Two Deciduous Trees (low-Poly)" — Sereib | H 15 / 14 m | 9.0k / 3.1k | dense, droopy rainforest canopy (waterberry / fig / ebony) |
| `woodland_tree` | tree_woodland(+_lod1) | "Acacia" (SpeedTree, Forest Riders) — scadl | H 9 m | 2.7k / 1.1k | open, rounded mopane / msasa silhouette, olive grade |
| `rain_plant_1..5` | veg_broadleaf_plants | "Broadleaf plants pack" — lolipop_1707 | H 0.9 m | 0.2–0.3k | rainforest floor |
| `rain_fern` | veg_fern | "Realistic HD Common polypody fern (43/55)" — PlantCatalog | H 1.0 m | 1.2k | rainforest floor |
| `fynbos_shrub` | veg_fynbos_lupine(+_lod1) | "Realistic HD Yellow bush lupine (21/25)" — PlantCatalog | H 1.1 m (×0.8–1.9) | 2.7k / 0.7k | dense grey-olive mound = fynbos mass |
| `fynbos_protea` | veg_fynbos_bottlebrush(+_lod1) | "Realistic HD Bottlebrush rigidus (6/20)" — PlantCatalog | H 1.4 m | 4.1k / 1.5k | red flower heads = pincushion / protea accent |
| `fynbos_restio` | veg_fynbos_rosemary | "Realistic HD Rosemary willow (31/99)" — PlantCatalog | H 0.9 m | 2.7k | fine, upright, restio-like texture |
| `tin_house` | bld_slum_house | "Slum House" — akshathrao26 | real metres (6.9 × 3.4 × 5.8 m) | 5.8k | single-storey plastered house, corrugated tin roof, meter box, door |
| `plaster_house` | bld_favela_house | "Favela brasileira" — iagoDev | H 7.6 m | 0.8k | 2-storey brick + plaster, flat roof; plaster channel (primer) takes Palette colours |
| `brick_shop` | bld_brick_shop | "Brick Shop Building" — Fridqeir | H 7.4 m | 1.9k | 2-storey brick shopfront |
| `trading_store` | bld_trading_store | "Low-Poly Street house" — FenixST | H 6.5 m (≈ 21 m wide) | 1.1k | parapet-front general dealer with veranda; sign reads the fictional "KANOPADO STORE" |
| `panel_flats` | bld_panel_flats | "Soviet panel house built in the 1970s" — UnkaII | H 15.5 m, 41 m long | 4.1k | 5-storey balcony block cut to 3 entrances (gable mirrored onto the cut); Harare low-rise flats |
| `rondavel` | bld_rondavel_hut(+_lod1) | "Hut with Thatched Pointed Roof" — rhcreations | H 5.6 m (≈ 7 m Ø) | 10.1k / 2.3k | thatched rondavel: lodge chalets, curio village |

**Not found (honest gaps).**
- **Bo-Kaap houses.** No CC-BY flat-roofed, parapeted, pastel terrace exists on Sketchfab (searched bo-kaap, Cape Town, Cape Dutch, terraced/row/town houses, Havana, Lisbon, Mexican, Greek, Portuguese, colonial, stucco, pastel). Stand-in: `plaster_house` (flat roof, plaster channel) painted with the six `BoKaap*` pastels via the `bokaap_terrace` role. Next best: a small hand-made kit (box + parapet + the HD `precast_concrete_wall` plaster with a pastel tint + real door/window meshes) — still better than flat colours.
- **Mopane, msasa, marula, protea, restio, Cape Dutch gables**: no species models. Stand-ins as listed.
- **Royal poinciana (flamboyant)** exists from PlantCatalog but the lightest variant is 81k tris; the tinted Sereib broadleaf is used instead.
- Rejected after download: *Modular Havana Street kit* (facades are single quads with derelict, AI-looking photo textures and shop lettering), *Mexican House 3/4* (textures are Google-Maps screenshots plus a poster: third-party imagery).

### 3. Replacement table

Use `RealismAssets.Place(role, pos, yawDeg, rng, index, parent, scaleCap)`; it returns null when nothing is imported, so the existing primitive call stays as the `else`. Pass a running `index` so neighbours use different variants. Keep every existing keep-out rule: trees through `SceneryAssets.KeepOutViolations(go, Clear, 3.2f)` (crowns may overhang above 3.2 m), buildings with `below = 4.5f`.

| Builder | Replace with role | Keys (variants) | Scale | Yaw | Tint | Notes |
|---|---|---|---|---|---|---|
| CT `Pine(h)` (all, not only the first 30) | `cape_pine` | stone_pine, umbrella_pine | 0.8–1.2 (≈ 10–15 m) | random | needles pre-graded | groups of 1–3, one hero per group (§2 p.9); `Fits(p, 6.5f)` as today; drop the 30-model cap |
| CT `Shrub(s)` | `cape_fynbos` | fynbos_shrub ×2, fynbos_restio, fynbos_protea | 0.8–1.9 | random | pre-graded grey-olive | **density down**: 1 per 8–10 m in 0–25 m (clusters of 3–5), the old 3.5 m step only for `bush_small_*` + grass cards; protea ≤ 1 in 4 |
| CT Bo-Kaap terrace cubes | `bokaap_terrace` | plaster_house | 0.95–1.0 | street-facing (`face`) | 6 BoKaap pastels cycled | front = +Z; check width (≈ 6 m at H 7.6) against the 3-sample spacing; kramat stays |
| VF `Broadleaf()` / `Ebony()` | `vf_canopy` | canopy_a, canopy_b, broadleaf_a | 0.75–1.15 (≈ 11–17 m) | random | LeafRainforest | near band (d < 25 m) shadows on; far band shadows off |
| VF `Palm(h)` fallback | `vf_palm` | palm_date, palm_coconut | 0.85–1.15 | random | — | lift the 40-palm cap (both have LOD via cull only; add a LOD1 later if the frame cost shows) |
| VF rainforest floor (new) | `vf_understorey` | rain_plant_1..5, rain_fern | 0.9–1.8 | random | — | 2–3 per canopy tree within 4 m of its trunk; no shadows; flame lilies stay |
| VF `Mopane(h)` h ≥ 3 | `vf_mopane` | woodland_tree ×2, broadleaf_b, thorn_acacia | 0.65–1.1 (≈ 6–10 m) | random | LeafOlive | groves of 3–7 with gaps (§3.3) |
| VF `Mopane(h)` h < 3 | `vf_mopane_shrub` | bush_medium_1/3, bush_big_2 (existing) | 0.8–1.3 | random | — | |
| VF hotel colonnade (extra) / curio village | `vf_lodge`, `vf_town_shop` | rondavel; trading_store, brick_shop | 0.9–1.1 / 1 | random / road-facing | — | 4–6 rondavels as a lodge cluster near the hotel terrace; one store by the border post |
| Mbare `Tree(false)` flamboyants | `mbare_flamboyant` | flamboyant_a/_b | 0.9–1.1 | random | LeafFlamboyant (default paint) | same keep-out as model jacarandas (trunk ≥ 5 m from the wall) |
| Mbare roofscape / yards (§3.1) | `mbare_house`, `mbare_yard_tree` | tin_house ×2, plaster_house; broadleaf_a, woodland_tree, jacaranda, broadleaf_b | 0.95–1.05 / 0.7–1.0 | street-facing ± 4° / random | plaster ochre/mint/terracotta | replace the township-module houses in Flats/ZESA with `mbare_house`, 1 yard tree per ~6 plots |
| Mbare shops (Kombi Rank, Market) | `mbare_shop` | brick_shop, trading_store | 1 | road-facing | — | the kiosk / township_shop modules stay for tuck shops |
| Mbare `Flats()` | `mbare_flats` | panel_flats, flats_brick, flats_jade | 1 | road-facing (stagger ± 8 m in depth) | cream / pale green / as-is | the panel block is 41 m long: one per Flats slot instead of three 13 m pieces |
| Savanna `AcaciaAny` LOD1 | — | pass the new key's own LOD1 | — | — | — | stop building the primitive LOD1 (`extraLod1`) once `thorn_acacia` / `acacia` LOD1s exist; mix keys with role `savanna_acacia` |

**LOD / cull settings** (in the spec rows): LOD1 at 0.12 screen height (≈ 95 m for a 13 m tree at FOV 60°), cull 0.010–0.012 for trees (≈ 0.9–1.1 km), 0.02–0.03 for fynbos and understorey (≈ 30–50 m), 0.006–0.008 for buildings. Far groups (`Pines Far`, `Mopane Far`, `Canopy Far`, infield fills) should pass a tighter cull (0.02 ≈ 560 m) through a copy of the spec or a post-place `LODGroup` edit. All foliage is `MASK`, double-sided; `staticBatch = false` so the SRP Batcher draws the repeats. For instancing, set `enableInstancing` on the imported (non-painted) glTF materials too (`Painted()` already does it for painted ones).

### 4. Perf estimate (visible triangles from the chase cam, worst corner)

| Track | Main new load | Estimate | vs. today |
|---|---|---|---|
| Cape Town | ≈ 15 pines at LOD0 (avg 9k) + ≈ 150 at LOD1 (avg 3.5k); ≈ 25 fynbos (avg 1.5k); ≈ 40 terraces × 0.8k | ≈ 0.75 M tris, +≈ 400 draw calls | today ≈ 0.2 M (merged primitives, few draws) |
| Victoria Falls | ≈ 20 canopy LOD0 (9k) + ≈ 100 LOD1 (3k); ≈ 150 woodland (avg 1.5k); ≈ 60 understorey (0.5k) | ≈ 0.75 M tris, +≈ 450 draws | today ≈ 0.25 M |
| Mbare | 6–10 flamboyants (4.7k), ≈ 12 houses (avg 4k), 3 flats (4.1k), shops | ≈ +0.12 M tris, +≈ 80 draws | small; Mbare's 16.7 ms p95 budget is the tightest, keep yard trees at cull 0.015 |
| Savanna | `thorn_acacia` mixed 50/50 with `acacia`: ≈ 10 LOD0 (13k) + 60 LOD1 (5k) | ≈ 0.45 M tris (the old primitive LOD1 goes away) | moderate; if the frame cost shows, thin the acacia LOD0 to 0.5 in `prep_realism.py` |

The prep script reproduces any copy with different thinning (`thin` fractions) in under a minute per model, so the budget can be tuned after the first profiled capture.

### 5. Verify in Unity (Editor owner)

Import `prepped/` into `Assets/SunscarRun/Art/Environment/Realism/<Family>/` (paths in `RealismAssets.cs`; the umbrella-pine LOD1 goes next to the existing pine in `TreeUmbrellaPine/`), copy each family's lines from `CREDITS.txt`, register, then capture each track at 10, 30 and 60 m and check:
- leaves clip cleanly (no white cards on the acacia, no black fringes on the Sereib leaves);
- building fronts face the street (+Z), and the panel-flats gable sits on the cut;
- `plaster_house` takes the pastel or plaster paint on the plaster only;
- add the new rows to `docs/CREDITS.md` ("In the game (scenery)"), marked modified.
