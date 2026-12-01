# Victoria Falls: authenticity and art-direction spec

Written 2026-11-29 after the owner's note: **"Victoria Falls doesn't look like Victoria Falls."**
Binding for campaign batch **B04** (rows A024–A031) and for every later Victoria Falls batch (B08, B11 and the VF rows of
B02/B18). Where this file and an older doc disagree (`SCENERY_ART_DIRECTION.md` §3.3, `TERRAIN_RESEARCH.md` §2,
`AUDIT_TRACKER.md` fix text), this file wins for Victoria Falls.

- Reference images: `ArtRefs/vicfalls/` (12 files, sources in `ArtRefs/vicfalls/SOURCES.md`). Internal only.
- The test for every shot in §4: **a Zimbabwean who has stood in the rainforest would name the place in two seconds, HUD off.**
- Tags: **[fact]** = sourced, **[build]** = a game decision, **[cheat]** = a deliberate departure from the real place.
- Nothing here was run in Unity. All positions come from reading `AgentScripts/BuildScene.cs` and re-computing the
  centreline; the builder must check them in the Editor.

---

## 0. The short version

1. The real falls are **looked down into and across**, from a rim at the same height as the lip, a stone's throw away.
   The game puts the lip 30 m *above* the track and the rim 30–40 m from the road, so the falls read as a white fence on a lawn.
2. Fix the relationship first: **lip at track level, rim 2.5 m behind a see-through barrier, mist filling the chasm**.
   Then rebuild the curtain as named sections, give it the plume, the river behind it and one correct rainbow.
3. Season and light: **falling high water (June), clear blue sky, late-afternoon sun from astern on the Rim Straight**.
4. B04 should be split into **B04a** (geometry, curtain, water) and **B04b** (mist, plume, rainbow, bridge, zigzag).

---

## 1. Why the current build does not read as Victoria Falls

Captures read: `T16_falls`, `T16_bridge`, `T16_grid`, `T16_rainforest`, `T18_falls_before/after/after_wide`,
`N2_vicfalls_a/b/c`, `RD_hud_vicfalls`, `P23_vicfalls`, `HD_vicfalls`, `RN1_vicfalls_*`, `CMP_B02_A014_*`.
Code read: `VicFalls()`, `VfFalls()`, `VfDress()`, `VfLighting()`, `HDVisuals.Skies`, the `SceneryV2` `vicfalls` config.

| # | What is wrong | Where it shows | Cause in the build |
|---|---|---|---|
| 1 | **The falls stand *on* the plateau instead of dropping *below* it.** From the car they are a white wall rising behind a lawn. You never look down into a chasm | `T18_falls_after_wide`, `RD_hud_vicfalls`, `HD_vicfalls` (left edge), `N2_vicfalls_a` (reads as a viaduct or a dam on the horizon) | `VfLipY = 30`: the lip is 30 m above the track. The rim is at x 630, 30 m beyond the wall, with a 1 m stone wall and trees in between. From the chase camera (eye about 2 m up) only the top 5 m of a level lip would be visible, so the lip was raised, and that created the fence |
| 2 | **The curtain is eight flat rectangles.** Ruler-straight top edge, vertical slot gaps, even white, a visible white bar at the foot | `T16_falls`, `T18_falls_after_wide`, `T16_bridge` | Three layers of quads per "cataract"; widths are random numbers (seed 1708), so there is no Devil's Cataract, Main Falls or Horseshoe; `Plunge Foam` and `Lip Foam` are literal boxes |
| 3 | **No "smoke that thunders".** The column is a thin grey chimney over one spot; from the far sectors there is nothing | `T16_falls` (looks like a factory stack), `N2_vicfalls_a/c` (not visible) | 300 particles of 50–95 m in a 40 m wide box, alpha 0.45, drawn white against a white-grey sky and washed again by fog `0.0013` |
| 4 | **The gorges are boxes, and the gorge under the bridge is a dead end.** A dead-straight 2.2 km trench with razor edges; the outlet stops at a wall 250 m away. No zigzag. Matte grey-black. A teal swimming-pool river that is clearly visible at the foot of the falls | `T16_bridge`, `T16_falls` | Six `Box()` walls; the first gorge runs to z ±1100 and the river runs out of both ends; `Outlet End (Boiling Pot)` is a flat wall at x 380 |
| 5 | **There is no Zambezi behind the falls.** No wide flat river, no palm islands on the skyline. Behind the curtain there is sky, or a ridge | every falls capture | The river quad sits 30 m up, edge-on to every camera; the `SceneryV2` rim rises 35 m beyond x 640 |
| 6 | **The rainbow is a hoop.** A full half-circle of seven hard flag-coloured bands standing on the ground at a fixed spot, visible from any angle, also when the sun is in front of the camera | `T16_bridge`, `T16_grid`, `HD_vicfalls`, `T18_falls_after_wide` | A world-fixed half annulus (r 140 m, centre (660, −40, 90)) coloured from UI palette swatches |
| 7 | **The bridge is the wrong arch.** Tall and near-semicircular, dark green, with spindly posts | `T16_bridge` | Rise 52 m over a 170 m span (0.31); the real arch is a shallow crescent (about 0.175), pale silver-grey, with an N-truss between arch and deck |
| 8 | **The plants are wrong and in the wrong place.** Lollipop trees on a mown green lawn, coconut palms, and the "rainforest" planted *between the road and the falls*, blocking the view. No contrast between the wet strip and the dry woodland | `T16_grid`, `T18_falls_after_wide`, `N2_vicfalls_b/c` | Scatter on the trench side of the straight; green ground tint; primitives (B08 replaces the models, but the *zoning* is set here) |
| 9 | **Three different skies, none of them right.** Flat noon blue (T16/T18), white-grey overcast (N2), sunset HDRI (B02) | compare `T16_falls`, `N2_vicfalls_c`, `CMP_B02_A014_vf_grid` | The postcard is a white plume and a rainbow against **deep blue**. A grey sky hides the plume; an orange one hides the rainbow |

Items 1–3 are the reason for the owner's sentence. Better textures on the current layout will not fix it.

---

## 2. The real place

### 2.1 Numbers

| Thing | Real figure | Source |
|---|---|---|
| Width of the falls | 1,708 m, one unbroken line | [fact] https://en.wikipedia.org/wiki/Victoria_Falls |
| Height | 108 m at the centre; the First Gorge is 80 m deep at its western end | [fact] same |
| Heights by section | Devil's Cataract 70 m, Main Falls 93 m, Horseshoe Falls 95 m, Rainbow Falls 108 m (highest), Eastern Cataract 101 m | [fact] https://www.zimfieldguide.com/sites/matabeleland-north/victoria-falls-unesco-world-heritage-natural-site |
| Sections, west to east | Devil's Cataract · Cataract (Boaruka) Island · Main Falls · Livingstone Island · Horseshoe Falls · Rainbow Falls · Armchair · Eastern Cataract. The first four water sections are in Zimbabwe; the Eastern Cataract is in Zambia | [fact] Wikipedia; zimfieldguide |
| Widths along the lip | Cataract Island about 300 m (984 ft); Main Falls about 460 m (1,509 ft); the channel beyond Livingstone Island about 530 m (1,739 ft). Devil's Cataract is a narrow chute, a few tens of metres (the source's figure is garbled) | [fact, older survey figures] https://www.newworldencyclopedia.org/entry/Victoria_Falls |
| Width of the chasm (First Gorge) | "About 400 feet" (≈ 120 m) in one source; other accounts give less. **Treat 60–120 m as the range.** It is always narrower than it is deep or about equal | [fact, sources disagree] newworldencyclopedia |
| The only outlet | A gap 110 m wide, about two-thirds of the way along from the western end; the whole river runs through it for about 150 m | [fact] Wikipedia |
| Boiling Pot | Where the river leaves the gap and turns sharply right into the Second Gorge; about 150 m across; "enormous, slow swirls" at high water | [fact] Wikipedia |
| Gorges below | Second Gorge 250 m south of the falls, 2.15 km long (the bridge spans it); Third 600 m south, 1.95 km; Fourth 1.15 km south, 2.25 km; Fifth 2.25 km south, 3.2 km; Songwe 5.3 km south, 3.3 km, 140 m deep | [fact] Wikipedia |
| Flow | Mean 1,088 m³/s. Mean monthly maximum about 3,000 m³/s (April); minimum about 300 m³/s (November), a tenth of April. Record 12,800 m³/s | [fact] Wikipedia |
| Spray | Normally rises above 400 m, sometimes twice that; visible from up to 50 km. In flood the foot and face of the falls cannot be seen | [fact] Wikipedia |
| River above the falls | Flows over a level basalt sheet in a shallow valley with low, distant sandstone hills; many tree-covered islands, more of them toward the lip; a flat plateau all round | [fact] Wikipedia |
| Rock | Jurassic basalt, thick horizontal lava flows | [fact] Wikipedia; zimfieldguide |
| Bridge | Steel, two-hinged, parabolic, spandrel-braced arch. 198 m long, main arch 156.5 m, deck 128 m above low water. Opened 12 September 1905. Designed by G. A. Hobson, built by Cleveland Bridge & Engineering. Since 1929: one rail line, two road lanes, two footways. Bungee 111 m | [fact] https://en.wikipedia.org/wiki/Victoria_Falls_Bridge · https://www.asce.org/about-civil-engineering/history-and-heritage/historic-landmarks/victoria-falls-bridge |

UNESCO lists the site as Mosi-oa-Tunya / Victoria Falls (https://whc.unesco.org/en/list/509/). The page refused an
automated read, so no figure in this file comes from it.

### 2.2 How it is actually seen

- **Face-on, across the chasm, from the rainforest rim.** The Zimbabwean side has 16 viewpoints that "take you right to the
  lip". You stand at the cliff edge at about the height of the lip and look *across* at the water and *down* into the mist.
  [fact] https://www.victoriafalls-guide.net/taking-photographs-at-victoria-falls.html
- **Along the gorge.** The best-known photographs look down the length of the chasm with the falls on one side and the
  rainforest cliff on the other: `ref_main_falls_double_rainbow.jpg`, `ref_main_falls_faceon.jpg`.
- **Behind the lip there is a horizon**: a thin band of river, islands with palms standing above them, and a low tree line.
  The falls are the edge of a flat world, not a wall (`ref_main_falls_double_rainbow.jpg`, `ref_aerial_panorama_full_width.jpg`).
- **Devil's Cataract comes first.** It is the western end, next to the Livingstone statue: a narrow, lower, sloping chute,
  cut off from Main Falls by tree-covered Cataract Island (`ref_devils_cataract.jpg`). [fact] zimfieldguide
- **From far away you see only the smoke.** A white column over flat woodland.
- **From the air** it is a slot cut across a wide river, with knife-cut zigzag gorges below it
  (`ref_plan_falls_gap_bridge.jpg`, `ref_aerial_zigzag_gorges.jpg`).

### 2.3 Season: which water level the game shows

| | High water, March–May (peak April) | **Falling high water, June–July (chosen)** | Low water, October–November |
|---|---|---|---|
| Curtain | One wall of white, full width | Full width still flowing, but in ropes with basalt showing between them | Dark basalt face; separate streams; the Eastern Cataract and often Horseshoe dry |
| Mist | Hides the face and the foot; viewpoints are a white-out | Fills the chasm, hides the foot, leaves the upper face clear | Little |
| Plume | Tallest | Still tall | Thin |
| Sky | End of the rains, often cloudy | Dry season: clear deep blue | Hot, hazy, dusty |
| Woodland | Green | Turning gold and copper on red sand | Bare |

Sources: Wikipedia (flood February–May, peak April, minimum November; in flood the face cannot be seen; up to half the
face dry in the dry season); victoriafalls-guide ("from May the water recedes, so visibility improves"; "October and
November… parts of the falls stop flowing, especially the eastern cataract"); zimfieldguide (Horseshoe "often dries up
between October and January").

**[build] The game shows June.** Reasons:
1. April is the biggest, but what you actually see in April is white. A game cannot sell "you can't see it".
2. November reads as a cliff with taps running. It is the least recognisable state.
3. June keeps every section flowing and the plume tall, shows the basalt buttresses that give the falls their rhythm, and
   comes with a cloudless sky, which is what the plume and the rainbow need behind them.
4. The dry-season woodland (gold grass, copper mopane, red Kalahari sand) is already the palette in `Palette.VicFalls`.

`ref_main_falls_faceon.jpg` (July) is the density reference. This replaces "April high water" in SAD §3.3.

### 2.4 Rainbows

- A rainbow is a circle 42° from the point opposite the sun. Red is on the outside. A second, fainter bow sits at 51° with
  the colours reversed, and the sky between the two is darker. [fact, optics]
- At the falls the chasm runs roughly east–west, "you need the sun behind you", and the good positions come "from about
  2 pm onward" on the Zimbabwean side; in the morning you look west from the Zambian end. No sun, no rainbow. [fact]
  victoriafalls-guide
- Because you look *down* into spray, bows appear inside the gorge, below the horizon, even with a high sun
  (`ref_aerial_lip_rainbow_lowwater.jpg`). What people remember is **one limb rising out of the mist against the water**
  (`ref_main_falls_double_rainbow.jpg`), not a hoop in the sky.
- A moonbow shows at full moon in high water. [fact] Wikipedia. Not for this build.

### 2.5 The bridge

- Shape: a **shallow crescent**. The arch is the bottom chord; a flat top chord runs under the deck; verticals and single
  diagonals join them. The truss is thin at the crown and deep at the ends (`ref_bridge_arch_truss.jpg`). The two arch
  planes lean toward each other, wider apart at the springings than at the top.
- The arch springs from ledges cut **part-way down** the gorge walls, not from the river. Short straight girder spans
  ("braced girders 12 ft 6 in deep") carry the deck from each bank to the arch. [fact]
  https://wondersofworldengineering.com/victoria-falls.html (via search summary)
- [approx., not verified today] rise about 27 m (90 ft); about 20 panels in the arch; end spans about 19 m and 27 m.
  The total (156.5 + 46 ≈ 202 m) agrees with the 198 m figure. Use these as proportions, not as claims.
- Colour: **pale silver-grey with a green cast**, rust-stained, with a **yellow** deck railing in recent photographs
  (`ref_bridge_arch_truss.jpg`). Not dark green.
- Rhodes asked for it to be built "where the trains, as they pass, will catch the spray of the Falls". [fact] Wikipedia.
  So spray drifting across the deck is correct.

### 2.6 Rock, river, plants

- **Basalt:** warm brown-black, not neutral grey. Sunlit faces are chocolate to rust brown; wet or shadowed faces are
  near-black. It breaks in horizontal benches (one lava flow each) with vertical joints (`ref_devils_cataract.jpg`,
  `ref_aerial_zigzag_gorges.jpg`).
- **Water:** above the falls, bottle green to olive, glassy, with pale flat rock islets on the lip. It goes over the edge
  **green-gold and clear for the first few metres**, then turns white (`ref_main_falls_double_rainbow.jpg`,
  `ref_aerial_lip_rainbow_lowwater.jpg`). In the gorges below: dark green with white rapids.
- **Rainforest:** only where the spray lands, as a dense evergreen strip on the rim facing the falls: pod mahogany, ebony,
  ivory palm, wild date palm, batoko plum, figs, creepers and lianas. [fact] Wikipedia; zimfieldguide ("mahogany, fig and
  date palm groves"). It stops abruptly. Fifty metres back it is dry bush (`ref_plan_falls_gap_bridge.jpg`,
  `ref_aerial_lip_rainbow_lowwater.jpg`).
- **Above the falls:** "riverine palm forest" on the banks and islands. [fact] Wikipedia
- **Everywhere else:** mopane woodland savannah. [fact] Wikipedia. No coconut palms anywhere.
- **Town cues** (B08, optional): the Livingstone statue by Devil's Cataract; a colonial hotel lawn that looks down the
  gorge at the bridge (the game's fictional "Zambezi Terrace Hotel"); curio carvers; baboons on the wall. No real logos.

---

## 3. Spec for the game

### 3.1 The layout, and how the real map sits on it

The centreline does not change. Recomputed from `VfCentreline`: **length 2,680 m**, start/finish at raw arc 47
(590, 250). "Raw arc" below is metres from control point 0 (590, 297); `Verify.RaceShot(d)` takes `d = raw − 47`.
Headings are Unity yaw (0 = +z, 90 = +x, 180 = −z).

| Raw arc | Sector | Position | Heading | What it is, in real terms |
|---|---|---|---|---|
| 2075–2475 | Rainforest | (217, 302) → (558, 439) | 50–110°: **east, straight at the falls** | The walk in through the rainforest; you see spray above the trees, not water |
| 2475–2550 | Falls View Hairpin | (558, 439) → (602, 426), outermost x ≈ 602 | 23° → 75° → 144° → 179° | **Devil's Cataract viewpoint**, the western end |
| 2550 → 185 | **Rim Straight** (the Hairpin exit plus Bridge Approach; includes the grid) | x 590–602, z 426 → 112 | 172–180°: south, **falls parallel on the left** | The rainforest path past Cataract Island and **Main Falls** to **Danger Point** |
| 185–410 | Zambezi Bridge | x 590, z 112 → −113 | 180° | The gap and the bridge |
| 410–640 | Cliffside Sweepers | (590, −113) → (562, −336) | 150–190° | The Knife-Edge side, past Rainbow Falls to the Eastern Cataract |
| 640–1818 | Mopane Flats, Big Tree Esses, Kalahari West | west and south loop | — | Dry woodland; only the plume is visible |
| 1818–2075 | Rim Road | (3, 208) → (217, 302) | 25–100°: turning **east** | The first sight of the smoke from far off |

**Compass mapping [build].** The game's falls face −x (toward the track). So: game **+x = upstream**, game **+z = the
western (Zimbabwean) end**, game **−z = the eastern (Zambian) end**. Driving the Rim Straight is walking east along the
rainforest with the falls on your left, which is exactly the view in `ref_main_falls_double_rainbow.jpg`.

**Scale [cheat].** Heights are 1:1. The length of the falls is compressed to **950 m** (56 %), because nothing longer can
be seen from the track. Length to height stays above 8:1 (real 16:1), which keeps it reading as a *line*, not a waterfall.
The bridge sits 13 m from the gap instead of about 400 m, because the track fixes it there.

### 3.2 Gorge geometry (A025, A028)

**The rule that fixes reason 1.** From a camera with eye height *e*, at a lateral distance *d* from the cliff edge, across
a chasm of width *W*, you can see `e × W ÷ d` metres down the far wall. With the chase camera (*e* ≈ 2.0 m,
`CameraFeelProfile.height`) and the current rim (*d* ≈ 40 m, *W* = 100 m) that is **5 m**. With the edge 12 m from the
centreline and a 127 m chasm it is **21 m** from mid-track and **34 m** from the left lane; with a see-through barrier and
a verge that falls away to the edge it is **30–50 m**. So:

| Item | Now | Spec |
|---|---|---|
| Lip height `VfLipY` | +30 | **−2** (river surface −1.5). The far side is level with the track, slightly below the eye |
| Depth `VfGorgeDepth` | 95 | **110** (river in the gorge at −106). Drop 104–108 m |
| Falls wall | x 730, straight | Stays at **x ≈ 730** (the audio line source at x 726 stays valid), but follows the lip plan in §3.3 |
| West rim (track side) | x 630, straight | **A ragged line 2.5 m behind the left barrier** in the view windows, pushed out to 14–18 m on promontories. Control points (z → x): 500 → 630, 470 → 622, 455 → 616, 426 → 623, 400 → 619, 376 → 612, 350 → 608, 326 → 605, 315 → 618 (clump C1), 297 → 603, 170 → 602.5, 150 → 616 (clump C2), 130 → 602.5, 85 → 603 (Danger Point). Add ±1.5 m noise, wavelength 20–40 m. South of the gap: 604 from z −85 to −300, easing to the east end |
| Chasm width | 100 m | **105–127 m.** Do not go wider: it must stay narrower than about 1.2 × its depth |
| Ends of the First Gorge | Runs to z ±1100, river flowing out of both ends | **Closed at both ends**: west end wall at z **+520**, east end wall at z **−430**. The only way out is the gap |
| Verge beyond the barrier (windows) | Flat lawn with trees | Bare wet basalt and short grass, **falling 1.5–2 m toward the edge**. Nothing taller than 0.6 m |
| Left barrier, Rim Straight (windows) | 1 m stone wall | **Steel posts with two rails or cables on a 0.3 m kerb** (see-through). Keep the collider as it is. Stone wall stays at the clumps |
| Gap (under the bridge) | Box, 170 m wide | Same footprint (the bridge fixes it). Walls lean in 6–8 m over the top 35 m. The north corner (603, 85) is **Danger Point**: bare black rock, no rail, no trees. The south corner (604, −85) is the **Knife-Edge**: a thin blade |
| Gorge below the gap | Straight box, dead end at x 380 | **Leg A** (the existing footprint, x 603 → 395) then a **sharp bend**, then **Leg B** at 60–90° to it for ≥ 200 m inside the infield, then a second bend out of sight. See "Zigzag" below |

**`VfInGorge` becomes a polygon test.** Everything else (ground holes, prop keep-out, the wall check) already calls it,
so one function carries the new shape. Keep the existing assertion: no wall sample within 2 m of a gorge outside the bridge.

**Zigzag [build, with a known compromise].** The real river runs on for 100 km. In the game the gorge below the bridge is
inside the circuit and cannot leave it without a second bridge. So: from the bridge, looking right, the gorge runs about
200 m and **turns a corner**, which is how it really looks. Leg B runs toward −z, parallel to the First Gorge, for 200–250 m
and stays ≥ 70 m from any track wall. The last leg narrows to a slot and ends under mist and riverine trees. From the
track this is invisible (the same `e × W ÷ d` rule hides it). From the air it is not, so aerial shot S8 is framed to keep
the end out. A second crossing that lets the gorge leave the circuit is an owner decision, not B04 (§5.4).

**Walls.**
- Section: vertical, with **2–3 horizontal benches** 2–5 m wide at about −25, −55 and −85 m (±6 m noise), and vertical
  joint columns 3–8 m wide that push the face in and out ±1.5 m. Ragged top edge. Not one flat plane anywhere longer than 12 m.
- Mesh: generated strips, one sample every 6 m along the rim, 8–10 rows down. About 10k triangles for all gorges.
  `rock_cliff_lowpoly` modules are optional noses on 5–8 promontories.
- Material: the `basalt_dark_rock` HD set, triplanar or metre UVs (12 m tile), **tinted warm and lifted**. Targets:
  sunlit `#5E4A3A`, shade `#2A2420`, wet `#1E1B1A` with smoothness 0.55 (First Gorge and gap), dry smoothness 0.15
  (Legs A and B). This replaces neutral `#3B3A3C` and the tracker's `#3E3A36`.
- A generated seep-streak overlay (dark vertical stains under the benches), and vertex colour that fades the bottom third
  toward the mist colour in the First Gorge.
- Rims: on the rainforest side, a green fringe hangs over the edge (ferns, grass, creepers; B08 adds the trees).
  On Legs A and B the top 20–25 m is a 45° scree slope with dry yellow grass and scrub, then the cliff
  (`ref_aerial_zigzag_gorges.jpg`).
- Boulders (A031): `boulder_*` models in the same warm basalt, sunk 20–30 %, only on Danger Point, the hairpin
  promontory and the Leg A rims. No black ellipsoids.

### 3.3 The curtain (A024)

**Sections, in game z, from the western end.** Lip line x = 730 unless noted, with ±6 m of plan noise so no stretch is
ruler-straight.

| z from → to | Section | Width | Lip | Look |
|---|---|---|---|---|
| +520 → +490 | West end wall | 30 | — | Dry basalt, green rim |
| +490 → +450 | **Devil's Cataract** | 40 | **12 m lower** (y −14), set back to x 742 | A **sloping chute** (about 65°), the heaviest water per metre, never broken. Directly across from the outside of the hairpin |
| +450 → +380 | **Cataract Island** | 70 | — | Dry face, thin veils at its edges. **Dense tall trees on top** (the green cap in `ref_devils_cataract.jpg`) |
| +380 → +100 | **Main Falls** | 280 | y −2 | The longest unbroken curtain. 85–90 % water. Heaviest mist. Opposite the grid and the start line |
| +100 → +60 | **Livingstone Island** | 40 | — | A rock buttress with a low green cap; a few threads of water |
| +60 → −60 | **Horseshoe Falls** | 120 | Recessed upstream to x 755 in a U | Opposite the gap: this is what the bridge looks at. 75 % water |
| −60 → −220 | **Rainbow Falls** | 160 | y −2 | The full 108 m. 80 % water |
| −220 → −270 | **Armchair** | 50 | Recessed to x 745, a bowl | 50 % water, rock showing |
| −270 → −410 | **Eastern Cataract** | 140 | y −2 | 4–5 separate ribbons, 55 % water, basalt between |
| −410 → −430 | East end wall | 20 | — | Dry basalt |

Between sections: **basalt buttresses** 6–20 m wide that stand 4–8 m proud of the water. Two to four smaller ones inside
Main Falls and Rainbow Falls. Widths are fixed by this table, not by a random seed.

**Layers, back to front.**
1. **Wet basalt wall** (opaque, §3.2 material).
2. **Lip roll-over**: a curved strip, radius about 3 m, where the river bends over the edge. Lit, smoothness 0.85.
   Colour runs from river green `#4E6A55` through **olive-gold `#8A8048`** to white over the top 4–6 m. This glassy
   coloured lip is one of the strongest "that's Vic Falls" cues and the build has none.
3. **Body sheet**, 1 m in front of the wall: scrolling streak texture; alpha from a per-section density (vertex colour).
4. **Ropes**, 2–3 m in front: a second scrolling layer, brighter, with long comet-shaped plumes. This is where the water
   stops being a sheet.
5. **Veil**: soft particles falling off the lip (the existing `Cascade Spray`, kept).

**Motion.** A feature takes **4.5–5.5 s** lip to mist on layer 3 and about 3.8 s on layer 4 (108 m of free fall is 4.7 s).
Map v with a power (about 0.65) so streaks stretch as they fall. Two layers at different speeds are enough; a third
is optional.

**Colour.** Lit water `#F2F5F4`; shadowed water `#B9C8CC` (cool, never flat white, never the current `#9DB9B5` green).
Texture: generated, ≥ 512 × 1024, tileable in v, two octaves. No dark slot gaps in the texture: gaps come from buttresses.

**The bottom is never drawn.** The sheets fade to zero alpha between −45 and −70 m (vertex alpha) inside the mist
(§3.5). Delete the `Plunge Foam` and `Lip Foam` boxes.

**Shader.** The existing `URP/Particles/Unlit` + `ScrollUV` + vertex colour is enough. A small unlit waterfall shader with
two samples and a depth fade is better if B03's water shader work makes it cheap. No refraction, no tessellation.

### 3.4 The river (A026)

**Above the falls (new: this fixes reason 5).**
- A water plane at y −1.5 from the lip to x 1700, at least from z −650 to +750, banks diverging upstream.
  **Remove the 35 m rise beyond x 640** in the `SceneryV2` `vicfalls` ground (`rimStart`/`rimHeight`) and the raised
  `East Lip` plateau: beyond the river there is a low tree line and a faint line of hills ≤ 1.5° high. Nothing else.
- B03 water shader with the F2 **`water_normal_ripple_1k`**: two layers, tiling about 1/18 m and 1/7 m, scrolling toward
  the lip at 0.3–0.6 m/s, three times faster in the last 60 m. Smoothness 0.9. Colour `#4E6A55` near, sky reflection far.
- White-water streaks (the F2 `foam_mask`) start 30–40 m before the lip and thicken to it.
- **Islands:** 14–18 low flat islands, 30–200 m long, stretched along the flow, tops 0.5–1.5 m above the water, more of
  them near the lip. Two are named and sit *on* the lip: Cataract Island and Livingstone Island. Also 6–10 bare pale rock
  islets on the lip itself.
- B04 builds the islands as rock and grass. **B08 plants them**: wild date palm clumps, waterberry, and a few tall fan
  palms as exclamation marks on the skyline (`tree_date_palm`, `tree_date_palm_tall`, `tree_fan_palm_chamaerops`).

**In the First Gorge.** Under the mist. Only white churn shows, and only at the gap.

**Through the gap and below.** B03 shader, deep bottle green `#2F4F45`, fast (6–8 m/s visual), with foam streaks and
standing-wave lines. At the first bend a **Boiling Pot**: a slow 90 m swirl of foam. Legs A and B: dark green with white
rapids every 80–120 m. No teal.

`animal_hippo` (tracker E35): hippos live above the falls, not in the gorge. If used, 2–3 in a calm bay between islands,
60 m or more from the lip. Otherwise delete.

### 3.5 Mist, spray and the plume (A027)

Four parts. URP has no volumetric fog, so all of it is cards and large soft particles. **Fewer, bigger, softer** than now.

| Part | Where | Size and motion | How | Count |
|---|---|---|---|---|
| **Gorge fill** | Inside the First Gorge, river level up to **−45 m** at Main and Rainbow Falls, −70 m at the Eastern Cataract and Devil's Cataract, thinning to nothing in the gap | Still, slowly churning | 3–4 stacked horizontal fog sheets (tileable noise, alpha about 0.35 each, slow scroll, depth fade) plus soft billboards 40–70 m rising at 3–6 m/s | ≤ 120 particles |
| **Spray wall** | Rising out of the chasm along Main Falls and Rainbow Falls | To 60–120 m above the rim, leaning toward the track | Soft billboards 50–90 m, life 12–18 s, rising 6–9 m/s | ≤ 80 |
| **The smoke (plume)** | Two humps, over Main Falls (z ≈ +240) and Rainbow Falls (z ≈ −140), merged at the base along the whole lip | Top at **380–420 m** above the plateau; base as wide as the falls; top sheared downwind | 40–60 very large billboards (80–160 m, 2×2 puff sheet, life 40–60 s) **plus 3 static cloud cards** (about 300 × 420 m, vertical-axis billboards, alpha about 0.5) so the silhouette survives when particles are culled. Custom bounds; always simulate | ≤ 60 + 3 |
| **Rim drift** | Over the Rim Straight, the hairpin, the bridge deck and the first 120 m of the Rainforest sector | Thin veils crossing the road at 1–6 m | The existing `Rim Drift`, widened; alpha ≤ 0.15 so the road stays readable | ≤ 40 |

- **Drift [build]:** everything leans toward the rainforest rim (game −x) with a little +z, about 2.5 m/s. The spray falls
  on that rim, which is why the forest is there.
- **Colour:** lit side `#F6F3EC` (slightly warm in the low sun), shadow side and base `#AEBBC6`. Never one flat value: use
  a vertical gradient and a 2×2 sheet with darker undersides.
- **Total alive ≤ 300** (the build caps about 1,000 now). At most about 8 mist layers over any pixel. Check p95 ≤ 16.7 ms
  on the Rim Straight and on the bridge.
- Soft particles and the rainbow need the camera depth texture. Confirm it is on in the URP asset.
- **Fog (A011):** density ≤ 0.0006, colour a light blue-grey `#B7C7D3`. Near-white fog erases the plume.
- **Readability rule:** in greyscale, the lit side of the plume is at least 15 % brighter than the sky behind it in S7,
  and its top leaves the frame in S1.

### 3.6 Rainbow (A030)

Delete the fixed hoop. One physically placed bow:

- **Geometry:** a ring around the direction opposite the sun, **inner radius 40°, outer 42.5°**, red outside. Camera-centred
  (a small script sets position = camera, forward = sun direction each `LateUpdate`). Optional second ring at 50–53°,
  reversed, at 25 % of the first.
- **Mask:** only where the view ray passes through spray. Use the box x 610–760, y −110–+150, z −430–+520, and scale
  alpha by the path length inside it. Fade to nothing within 60 m of the camera (use scene depth) so it never paints the car,
  the barrier or near trees.
- **Strength:** peak alpha 0.35, additive, soft on both edges. Colours from a generated spectral ramp, not palette swatches.
- **Result with the §3.8 sun:** on the Rim Straight the bow is centred on the road's vanishing point with its apex 22°
  up. Its **left limb stands in the gorge against the curtain** (about 39° left at the horizon, continuing down into the
  mist). The right half is over dry forest, has no spray behind it, and fades out. Heading east through the Rainforest
  sector there is no rainbow, which is correct: the sun is beside you.
- **Fallback** if the shader does not fit the batch: two world-fixed arc *segments* (not hoops), each ≤ 40° of arc, built
  with the same 42° geometry for the S1 and S5 camera positions, both ends faded, alpha 0.3.

### 3.7 The bridge (A029)

The deck, colliders and the 200 m length stay. Rebuild the steel under it.

| Part | Now | Spec |
|---|---|---|
| Arch | Springs at y −58, crown −6: rise 52 over 170 (0.31), near-semicircular | **Span 156 m** (springings at z ±78), **rise 27 m**: crown bottom chord at y −6, springings at y −33. Parabolic. Rise ÷ span ≈ 0.175 |
| Springings | Buried in a stone block to the gorge floor | **Skewback ledges** on the gorge walls at y −33: a short masonry or concrete seat, the wall continuing below |
| Top chord | A solid deck girder | A flat chord at y −1.5 under the deck, full length |
| Web | Posts every 10 m, one diagonal | **20 panels of 7.8 m.** A vertical at every panel point; **one diagonal per panel**, mirrored about the crown (check the direction against `ref_bridge_arch_truss.jpg`). Truss depth 4.5 m at the crown, 31 m at the springings |
| End spans | — | z ±78 → ±100: straight braced girders about 3.8 m deep on the abutments |
| Arch planes | Parallel, 10 m apart | **Leaning in**: 9 m apart at the top chord, 17 m at the springings. Cross-bracing (K or X) between them at every panel |
| Member sizes | 1.6 × 3.2 m ribs | Ribs 1.2 × 1.0 m, top chord 0.8 × 0.6, verticals 0.6 × 0.5, diagonals 0.4, cross-bracing 0.25. Thinner reads as steel |
| Paint | Flat dark green | **Silver-grey-green `#AEB5A8`**, metallic 0.3, smoothness 0.35, with the F8 `rust_streak` detail at about 25 %. Shade side about `#7F8A80` |
| Deck | Road, steel rails | Add: a **yellow `#D8B02A` pedestrian railing** outside the racing rails; **one flush rail pair** (1.07 m gauge, visual only, no bump) along one side; footway planks outside the barrier |
| Bungee platform | A plate and a red cylinder | A small steel cage platform at mid-span with a rope coil and one figure. Keep it small |
| Border booths | White boxes | B08 (A056) |

Triangle budget about 12k. The bridge keeps `gorgeOk`.

### 3.8 Light and sky (ties to A010, A011)

- **Time:** a clear dry-season **late afternoon**, about 16:15.
- **Sun:** elevation **18–20°**. Direction: **dead astern on the Rim Straight**, light travelling toward −z:
  `Quaternion.Euler(20, 180, 0)`, allowed range yaw 165–195. This is the sun looking down the length of the gorge, which
  is honest for a late afternoon near the equinoxes and puts the rainbow where §3.6 says. [cheat, small] With June water
  the real sun would sit about 25° further toward the falls side.
- **Why not the misty morning of SAD §3.3:** a backlit plume against a pale sky is the one combination in which neither
  the plume nor a rainbow can be seen. `N2_vicfalls_a/c` are that mistake.
- **Sky:** deep blue above 20°, pale and slightly warm at the horizon, almost no cloud. Preferred HDRI:
  Poly Haven **`syferfontein_18d_clear_puresky`** (CC0; sun at 18°, clear, no ground to clash). See F9 in §5.3.
  Fallback: keep `safari_sunset_2k` only if the sky above 20° is blue and S7 passes the readability rule; otherwise
  `kloofendal_38d_partly_cloudy_2k` (already staged) with the light pitch at 20°.
- **Exposure:** the white water must not clip. Lit water ≤ 0.95 after tonemapping, with detail still visible in the ropes.
- **Check:** on Kalahari West (heading +z) the sun is ahead and low. If bloom hurts corner reading there, raise the pitch
  to 24–26°. The rainbow apex drops by the same amount.
- **Shadows:** the near (track-side) gorge wall is in shade and the falls wall is lit or glowing. That contrast is the
  depth cue; do not fill it with ambient.

### 3.9 Vegetation zones (rules for B08; B04 only clears and zones)

| Zone | Where | What |
|---|---|---|
| **Rim windows** (clear) | Left of the Rim Straight: **W1** z 400 → 330, **W2** z 295 → 170 (the grid and start line), **W3** z 130 → 85; left of Cliffside Sweepers z −95 → −300; outside of the hairpin | Wet rock, short grass, ferns ≤ 0.6 m. **No trees, no palms.** B04 removes the `Scatter("Rainforest", …, −1, …)` call on the trench side of the straight and of the sweepers |
| **Rim clumps** | Promontories **C1** z 330 → 300 and **C2** z 170 → 130 | A tight evergreen clump each (fig, ebony, date palms), 30–40 m long, with a tiny railed viewpoint in front. They frame the windows |
| **Rainforest** | The *inland* side of the Rim Straight and hairpin, and the Rainforest sector from x ≥ 470 (within about 130 m of the rim) | Closed canopy 12–20 m, dark glossy green, date-palm clumps and ferns below, lianas, wet tar. Overhang rule unchanged (≥ 3.2 m) |
| **The edge of the wet** | 30–50 m wide, at about x 440–470 in the Rainforest sector | An abrupt change, not a gradient: green wall on one side, gold on the other |
| **Lip and islands** | Cataract Island, Livingstone Island, the river islands and banks | Riverine palm forest: date palm clumps, waterberry, a few tall fan palms |
| **Dry woodland** | Everything else | Mopane and teak on red Kalahari sand, gold grass, copper and olive leaves (June). No palms. No green lawn (B11 A073) |
| **Gorge rims downstream** | Legs A and B | Dry scrub and yellow grass on the scree. No rainforest: there is no spray there |

In the Rainforest sector, between raw arc 2200 and 2330 the road points straight at the falls. Keep a **30 m wide gap in
the canopy on the road axis** there, so the spray wall and plume stand at the end of the green tunnel.

### 3.10 Audio (exists; small retune, not B04)

`WORLD_AUDIO_PLAN.md` has `Amb Falls Roar` as a line source at x 726, z −430 → 450, range 60–1100 m, about 0.46 of full
level at the nearest track point and 0.08 at the far side. With this spec:
- Extend the line to z **+490** (Devil's Cataract).
- The Rim Straight is now about 125 m from the water with nothing in between. Aim for about **0.6** there and on the
  bridge, still about 0.08 at Kalahari West. The roar should be audible, low, on every sector: it is half of the name.
- Later, if cheap: a spray hiss within 80 m of the windows, and river rush from below on the bridge.

---

## 4. Signature shots and pass/fail

The reviewer (gate R2, and again after B08) captures all eight at 1920 × 1080 as `Screenshots/RV_R2_VF_S<n>.png`, HUD
off unless noted, and puts each next to its reference image. "Chase" = `Verify.RaceShot(d)`; "Cam" =
`Verify.ShotCam(x, y, z, yaw, pitch, fov)`. Positions assume §3.2; if the rim moved, keep the *relationship* described.

| # | Name | Camera | Reference | Pass only if |
|---|---|---|---|---|
| **S1** | **Rim Straight** (the signature shot) | Chase, raw arc 2600, `d = 2553`, car at about (599, 376) heading south; HUD on and off | `ref_main_falls_double_rainbow.jpg` | The curtain runs along the left of the frame to the vanishing point, **dropping below the road level into mist**. At least 25 m of falling water is visible below the lip. The lip is at or below eye level, with river and palm islands behind it. The plume leaves the top of the frame. The sky is blue. One rainbow limb stands in the gorge. No tree, wall or lawn between the road and the edge |
| **S2** | **Grid under Main Falls** | Chase, raw arc 60, `d = 13`, HUD on | `ref_main_falls_faceon.jpg` | From the start line the falls are plainly there on the left as water going *down*, not a wall going up. Gantry and falls in one frame |
| **S3** | **The tourist photograph** | Cam at the rim edge in W2: (603, 1.7, 240), yaw 90, pitch −12, fov 60 | `ref_main_falls_faceon.jpg`, `vicfalls_curtain.jpg` | Face-on Main Falls: green-gold glassy lip, white ropes, at least two basalt buttresses, the foot lost in mist, **no bottom edge anywhere**, a flat river horizon with palms. No straight lip line longer than 40 m. No rectangle |
| **S4** | **Devil's Cataract** | Cam (620, 2, 440), yaw 75, pitch −15, fov 60; and Chase raw arc 2530, `d = 2483` | `ref_devils_cataract.jpg` | A separate, narrow, lower, sloping chute at the end of the gorge; tree-covered Cataract Island between it and Main Falls; the closed end wall of the gorge; warm brown-black benched basalt with a green rim |
| **S5** | **Through the gap** | Chase, raw arc 200, `d = 153` (car entering the bridge); and Cam (594, 2.2, 60), yaw 150, pitch −12, fov 65 | `ref_plan_falls_gap_bridge.jpg` | Through the gap the **full height** of Horseshoe and Rainbow Falls is visible down to the mist, with green water and foam pouring out under the bridge. To the right the gorge runs away and **turns a corner**. Yellow railing and silver-grey steel in frame |
| **S6** | **The bridge and the smoke** | Cam inside Leg A: (440, −20, 40), yaw 85, pitch 3, fov 55 | `ref_bridge_arch_truss.jpg`, `vicfalls_bridge.jpg` | A **shallow crescent** arch with an N-truss, thin at the crown, springing from ledges part-way down the walls; pale silver-grey-green; the falls and spray seen through and above it. No semicircle, no dark green, no box walls |
| **S7** | **The smoke from the woodland** | Chase, raw arc 1950, `d = 1903` (Rim Road, heading east, about 640 m from the falls) | — (the name: Mosi-oa-Tunya) | A white plume stands over the trees dead ahead, brighter than the sky, reaching the top of the frame, wider at the base than a chimney, leaning one way. Also visible in a chase frame from Mopane Flats and from Kalahari West (two extra captures) |
| **S8** | **Flight of Angels** (aerial) | Cam (300, 420, −520), yaw 35, pitch −32, fov 55 | `ref_aerial_panorama_full_width.jpg`, `ref_aerial_zigzag_gorges.jpg` | In one frame: a wide river with islands, a slot cut across it with white along one side, the gap, the bridge, a gorge that bends at least once, a green strip on the near rim and gold woodland beyond, the plume. Someone could draw the map from it. The end of the last gorge leg is not in frame |

**Automatic fails ("never" list), in any Victoria Falls capture:**
- The falls lip more than 3 m above the track plateau, or any view where the falls stand up from the ground like a wall.
- A visible bottom edge of the water, or the foot of the falls drawn sharp.
- A flat white rectangle, a ruler-straight lip, or evenly spaced slot gaps.
- A rainbow hoop with feet on the ground; a rainbow when the sun is in front of the camera; a rainbow painted over the car.
- A grey-white or orange sky behind the plume. A plume thinner than it is tall by more than 4:1.
- A gorge wall that is one flat plane, neutral grey, or longer than 12 m without a break. A visible dead-end wall.
- Teal water. A river that flows out of the ends of the First Gorge.
- Coconut palms. Trees between the Rim Straight and the edge inside a window. A green lawn.
- A semicircular or dark green bridge.

**Scoring.** A row goes `DONE` at ≥ 7 as usual. In addition, **A024 and A027 cannot pass unless S1 and S3 pass**, and
A025 cannot pass unless S4 and S6 pass. The reviewer writes one sentence per shot answering: *would someone from Victoria
Falls town say "that's home"?* If the honest answer is "it's a waterfall", the shot fails.

---

## 5. Effort plan

### 5.1 B04 is two batches

The tracker already allows a split ("if it runs over 100 min, split A029–A031"). The work in §3 is more than that.
Split by dependency instead:

**B04a — the place (about 100 min). Must come first; nothing else reads without it.**

| Step | Work | Rows |
|---|---|---|
| a1 | Constants: `VfLipY` −2, `VfGorgeDepth` 110. Remove the raised `East Lip` and the 35 m `SceneryV2` rim beyond the falls | A024 |
| a2 | `VfRimX(z)` ragged west rim; closed ends at z +520 and −430; `VfInGorge` as a polygon test; rerun the gorge and keep-out assertions | A025 |
| a3 | Cliff meshes with benches and joints, warm basalt material, seep streaks, verge falling to the edge | A025, A028 |
| a4 | See-through barrier in windows W1–W3; remove the trench-side rainforest scatter on the straight and the sweepers | A025 (zoning for B08) |
| a5 | Curtain by the §3.3 section table: buttresses, lip roll-over, body sheet, ropes, fade-out; delete the foam boxes | A024 |
| a6 | River above the falls with islands (rock only) and the F2 ripple normal; gap and Leg A river with the B03 shader and foam | A026 |
| a7 | Minimum mist so the foot is hidden: the gorge fill only | A027 (part) |
| a8 | Captures `CMP_B04a_S1`, `_S3`, `_S5`; Race3Laps; p95 | — |

**B04b — the air and the steel (about 80–100 min).**

| Step | Work | Rows |
|---|---|---|
| b1 | Spray wall, plume (particles + 3 cloud cards), rim drift; fog colour and density | A027, with A011 |
| b2 | Sun and sky per §3.8 (HDRI F9 if delivered) | with A010 |
| b3 | Rainbow ring shader and script (or the arc-segment fallback); delete the hoop | A030 |
| b4 | Bridge: arch re-proportioned, N-truss, splayed planes, skewbacks, paint, yellow railing, rail pair | A029 |
| b5 | Zigzag: bend at the end of Leg A, Leg B, Boiling Pot swirl, scree rims | A025 |
| b6 | Rim boulders | A031 |
| b7 | Captures `CMP_B04b_S2`, `_S4`, `_S6`, `_S7`, `_S8`; Race3Laps; p95 | — |

If only one batch slot exists, do B04a plus b1 and b3's fallback, and move b4–b6 to RW1. **Do not** spend the slot on
the bridge paint and boulders while the lip is still 30 m in the air.

### 5.2 Later Victoria Falls batches

| Batch | Must follow |
|---|---|
| **B02** (if not finished) | A010/A011: sky and haze per §3.8 and §3.5, not "warm low sun so the spray is backlit" |
| **B08** | §3.9 zoning: windows stay clear; clumps C1 and C2; the abrupt wet/dry edge; islands planted with palms; the 30 m canopy gap on the road axis at raw arc 2200–2330; optional Livingstone statue silhouette at the hairpin and a hotel lawn sight-line to the bridge. Re-capture S1, S3, S4, S8 |
| **B11** | VF ground: red sand and gold grass on the dry side, wet dark rock and moss in the windows (A073, A074, A076: the rim wall becomes the rail in windows) |
| **B18** | Track-select thumbnail and any intro fly-by use S8 or S1 framing. Audio retune from §3.10 |

### 5.3 Assets

Nothing ripped; CC0 or CC BY only. Two additions for `AUDIT_TRACKER.md` §3 (rows F9 and F10 appended there):

| ID | What | Licence | Fallback |
|---|---|---|---|
| **F9** | Poly Haven HDRI `syferfontein_18d_clear_puresky`, 2K, to `HDStaging/hdri/` with a credits line (https://polyhaven.com/a/syferfontein_18d_clear_puresky; listed by the Poly Haven API on 2026-11-29; by Greg Zaal and Jarod Guest) | CC0 | `kloofendal_38d_partly_cloudy_2k` or `safari_sunset_2k`, already staged |
| **F10** | Generated textures, `HDStaging/campaign/vicfalls_f10/`: waterfall streak sheets ×2 (512 × 1024, tileable in v); mist puff sheet 2×2 (512); tileable fog-sheet noise (512); basalt seep-streak overlay (512 × 1024); spectral rainbow ramp (256 × 8); river foam streak (512) | generated | The builder makes them in `Tex()` at ≥ 512 px |

Already delivered and used here: F2 `water_normal_ripple_1k` and `foam_mask_*` (A026), F8 `rust_streak` (A029),
F3 `tree_date_palm_tall` and `tree_fan_palm_chamaerops` (B08), N1 `rock_cliff_lowpoly` (optional), `basalt_dark_rock`.

No model needs fetching. A photoscanned cliff set is optional and only if the generated walls score below 7 at S4.

### 5.4 Open decisions for the owner

1. **Gorge exit.** The gorge below the bridge is inside the circuit and has to end there (§3.2). The honest fix is a
   second crossing so it can leave. That changes the track, so it is not in B04.
2. **Livingstone statue** at the hairpin (B08): a strong local cue, but a colonial monument. Include, replace with a plain
   viewpoint marker, or leave out.

---

## 6. Sources

- Victoria Falls, Wikipedia: https://en.wikipedia.org/wiki/Victoria_Falls
- Victoria Falls Bridge, Wikipedia: https://en.wikipedia.org/wiki/Victoria_Falls_Bridge
- ASCE historic landmark, Victoria Falls Bridge: https://www.asce.org/about-civil-engineering/history-and-heritage/historic-landmarks/victoria-falls-bridge
- Wonders of World Engineering, Victoria Falls Bridge: https://wondersofworldengineering.com/victoria-falls.html
- Zimbabwe Field Guide, Victoria Falls: https://www.zimfieldguide.com/sites/matabeleland-north/victoria-falls-unesco-world-heritage-natural-site
- Victoria Falls Guide, photography: https://www.victoriafalls-guide.net/taking-photographs-at-victoria-falls.html
- New World Encyclopedia, Victoria Falls: https://www.newworldencyclopedia.org/entry/Victoria_Falls
- UNESCO World Heritage List 509 (not readable by the fetch tool): https://whc.unesco.org/en/list/509/
- Poly Haven: https://polyhaven.com/a/syferfontein_18d_clear_puresky
- Photographs: `ArtRefs/vicfalls/SOURCES.md`

Not reached today: Britannica (403), ZimParks, Zambia Tourism. Figures that rest on one source or on memory are tagged
in §2 and should not be quoted outside the team.

### 5.5 Orchestrator decisions (owner away, full autonomy granted; reversible)
1. **Gorge exit:** no track change tonight. B04 closes the gorge inside the circuit with a bend out of sight and mist
   (as §3.2), so the lap and AI lines stay validated. A second crossing is logged as a future idea for the owner.
2. **Livingstone statue:** replaced with a plain stone viewpoint marker reading "MOSI-OA-TUNYA — THE SMOKE THAT
   THUNDERS" (the falls' Kololo/Lozi name). Keeps a strong local cue without centring a colonial monument.

---

## 7. Gorge rebuild with scans (A025, A028; prep run P-E, 2026-11-30)

**Why.** Four reviews failed the procedural walls (stacked concrete → black slabs → checkerboard → "bark/timber planks"
at S6; flat green rectangles and ruler-straight legs at S8). Noise on extruded strips cannot fake fractured basalt. Real
scans carry the right silhouette (columns, blocky joints, ledges) at every distance, so the shader only has to unify colour.

### 7.1 What is staged (all CC0 / CC BY 4.0, credits in each folder's `CREDITS.txt`)

Models: `SketchfabStaging/campaign/vf_gorge/prepped/` (`_LOD0.glb` ≤ 150k tris + 2048 albedo, `_LOD1.glb` ≤ 20k + 1024;
+Y up, **face → +Z**, pivot bottom-centre, metres). Sources in `src/`, API metadata in `_meta/`, renders in `previews/`.

| Module | Size X×Y×Z m | LOD0 / LOD1 tris | Use |
|---|---|---|---|
| `vfg_columnar_organs` | 52 × 30 × 13 | 150k / 20k | Main wall: tall vertical columns (Réunion basalt). Ragged left/right edges = overlap them |
| `vfg_columnar_quarry` | 38 × 30 × 13 | 150k / 20k | Main wall: columns over a rubbly base, **mossy/green top** → top tier and benches only |
| `vfg_blocky_face` | 24 × 25 × 9 | 122k / 20k | Blocky jointed face with moss streaks → spray zone, lower tiers, Danger Point |
| `vfg_buttress_nose` | 53 × 30 × 28 | 119k / 20k | Promontory / buttress nose (has a small cave: face it away from the road or bury it in mist) |
| `vfg_scree_slope_cap` | 60 × 33 × 60 | 150k / 20k | 30–35° grassy slope with rock outcrops → the dry **scree cap** on Legs A/B (§3.2 "top 20–25 m 45° scree") and gorge-edge topology from the air |
| `vfg_column_ledge` | 10 × 4 × 11 | 100k / 20k | Hexagonal column tops → dressing on benches and the Knife-Edge; optional |

Textures: `HDStaging/campaign/vf_gorge/` (2K, Color/NormalGL/Roughness/AO/**Displacement**): `acg_Rock031_2k` (dark basalt,
the wall), `acg_Rock037_2k` (black wet rock with moss leaks, spray zone), `ph_cliff_side_2k` (red-brown blocky, dry Legs).
Preview `_preview_vf_gorge_textures.jpg`. Grain of Rock031/037 runs ~25° diagonal: rotate the wall-plane projection so it lies horizontal.

Mock (crude CPU render, no fog/lighting): `previews/mock_wall_4tiers_backing.jpg` reads as a fractured rock wall;
`mock_wall_no_backing_FAIL.jpg` shows why the backing core below is mandatory (scan outlines are ragged, sky shows through).

### 7.2 Assembly recipe (BuildScene, not hand-placed)

1. **Keep the existing generated wall as a backing core** (it already follows the `VfInGorge` polygon, the rim control points,
   the colliders and the "no wall within 2 m" check). Push it **3 m back** from the rim line, drop its noise/streak layers, give it
   plain triplanar Rock031 at value ~`#2A2420`. It only fills gaps; it must never be the visible surface in S4/S6.
2. **Scan skin.** Walk the rim polyline in steps of **0.7 × module width** (≈ 30–35 % overlap). At each step place a module
   facing into the chasm (`+Z` = inward normal of the rim segment), foot on the tier height, front 0–2 m proud of the core:
   - 100 m wall = **4 tiers** at about −104, −82, −60, −38 (relative to the lip at −2), each tier 30 m modules scaled 0.9–1.15
     so tiers interlock ~8 m. The §3.2 benches at −25/−55/−85 fall between tiers: set the tier above **2–5 m further back**
     so a ledge shows; put `vfg_column_ledge` + fern decals on it.
   - Pick per tier: bottom two tiers `organs`/`blocky`/`quarry` (no mossy top); top tier `organs`/`quarry` (mossy top = rim green);
     a `buttress_nose` every 4–6 steps and on every promontory/clump (C1, C2), Danger Point and the hairpin.
   - Per instance: seeded yaw ±15°, mirror X 50 %, scale 0.9–1.15, small Z jitter ±1.5 m. Seed from rim arc length so rebuilds are stable.
   - Top of the top tier sits 0.5–2 m **below** the rim ground so the terrain/verge overlaps it; never let a scan stick above the rim.
3. **Zig-zag plan.** Do not draw Legs A/B as straight lines (R8 fail). Build each leg's rim from control points at 25–40 m spacing with
   ±6–10 m lateral noise and 2–3 kinks of 10–25°; at each bend put a `buttress_nose` on the outside corner (the real gorges bend at
   sharp noses). Chasm width stays 105–127 m (§3.2).
4. **Dry legs (A/B).** Same wall recipe but only 3 tiers of cliff, then `vfg_scree_slope_cap` instances along the rim, rotated so the
   slope falls into the gorge, overlapping the top tier by ~5 m; their top edge blends into the terrain (see 7.4).
5. **Lip slabs in Devil's Cataract (R8):** delete the floating dark slabs; use 2–3 `blocky_face` LOD1 pieces, half-sunk, in the chute instead.

### 7.3 Material (one shader, `Sunscar/Basalt` reworked or a new `Sunscar/BasaltScan`)

- Base = the scan's own baked albedo (already white-balanced). **Unify** all modules: convert to luminance, then
  `lerp(scanAlbedo, lum * tint, 0.6)`; tints: sunlit dry `#5E4A3A`, wet `#1E1B1A` (targets from §3.2).
- Overlay triplanar **Rock031** (normal + height) at 4 m and 23 m tiling, height-blended (`Displacement`) over the scan at 50 %:
  the scan gives the big shapes, Rock031 the 10 cm–1 m fracture. No streak noise — that is what read as bark.
- **Wetness mask** = f(distance to falls line x≈730, height below lip, spray-side): spray zone → blend in **Rock037**, smoothness 0.55,
  albedo × 0.55. Bottom third of the First Gorge fades to the mist colour (keep the existing vertex-colour fade, now in world Y).
- **Dry legs** far from spray: blend `cliff_side` (red-brown) at 30–50 % on sun-facing faces, smoothness 0.15.
- Moss/fern: world-normal-up mask (ledges, top 3 m) × wetness → green `#4F6B2E`; plus 6–10 fern/creeper **decal or card clumps**
  per 100 m on ledges and in the overlap seams (seams are where the eye catches repetition — hide them with plants and mist).

### 7.4 Aerial (S8): no flat rectangles

- The plateau "flat green rectangles" are terrain patches with hard borders. Replace with: (a) terrain heights that **dip 2–6 m
  toward the rim** over the last 15–25 m (gorge-edge topology), sampled from the rim polyline distance field; (b) a **rainforest
  canopy band**: a strip mesh 15–40 m wide along the spray-side rim (irregular width from noise, height 12–25 m, dark green
  billboards/canopy blobs with a soft alpha edge), so from the air the rim reads as a ragged dark-green ribbon, as in
  `ref_aerial_zigzag_gorges.jpg`; (c) away from the spray, terrain splat fades rim green → gold/khaki woodland over 60–120 m
  with noise, never a straight edge. No splat or patch edge may be a straight line longer than 30 m.
- Legs A/B: the scree caps give the sloped shoulder seen in the aerial refs; terrain must meet their top edge (raise/lower terrain to the cap, not the other way).

### 7.5 Budget and LOD

- Spacing 0.7 × width ⇒ about **1 module per 25 m of rim per tier**. First Gorge (both walls) + gap + Legs A/B ≈ 2.2 km of wall face
  ⇒ ~90 cols × 3.5 tiers ≈ **300 instances**. Use LOD1 (20k) as the default and LOD0 only within ~120 m of the road (S4/S6 walls,
  Danger Point), so the typical view holds ~10 LOD0 + ~100 LOD1 ≈ 3.5M tris before culling — too much for PERF2 Low.
  Therefore: **LODGroup per instance: LOD0 0–120 m, LOD1 120–600 m, cull beyond** (the backing core covers the far view);
  GPU instancing on (6 meshes × 2 LODs, one material + per-instance tint/wetness via MaterialPropertyBlock); static batching off for these.
  If p95 regresses, add a LOD2 by running `prep2.py --lod0 20000 --lod1 5000` on the LOD1 outputs (5 min, no Blender needed).
- Low preset: LOD bias 0.6, Rock031 overlay single tiling, no Rock037 height blend.
- Textures: 6 × 2048 + 6 × 1024 albedo (~40 MB in VRAM uncompressed; use BC7/ASTC) + 3 PBR sets.
- Colliders: keep the existing simple wall colliders; scans get **no** mesh colliders.

### 7.6 Pass check (same shots, §4)

S4: warm brown-black benched basalt with a green rim, no floating slabs. S6: near wall reads as fractured columnar rock
(not planks/bark) at 20–60 m, ledges with plants. S8: ragged dark-green rim ribbon, gorge bends at least twice with noses,
no straight patch edges. Reviewer writes the one-sentence "would a Zimbabwean recognise it?" line per shot.

### 7.7 Prep notes

No Blender on this Mac; prep used Python (trimesh + fast-simplification + xatlas) in `AgentScripts/Staging/CampaignPE/prep2.py`.
Meshes are welded by position before decimation (decimating Sketchfab's 65k-vertex parts separately tore holes), then re-unwrapped
and the albedo re-baked from the source (texture or, for `columnar_quarry`, vertex colour). No normal maps were baked; the shader's
triplanar Rock031 normal supplies surface detail. If Blender becomes available, baking a high→low normal map for LOD0 is a cheap upgrade.

### 7.8 As built (RW2-VF, 2026-12-01)

Built in `BuildScene.cs` (`VfScanImport`, `VfScanSkin`, `VfScanMat`, `VfLegAN/AS/BW/BE`), shader `Sunscar/BasaltScan`, runtime `GorgeScanCuller`,
check `Verify.VfScanSkin`. Differences from 7.2–7.5: the core steps back 8 m (3 m in the legs) below the rim edge instead of 3 m, because
the organs scan is 13 m deep and concave; First Gorge shows 3 tiers (the bottom one is under the mist), legs 4 + scree caps scaled 0.3–0.4
and pitched 10–17° with their top buried under the rim; LOD0 only on 34 hero instances (Leg A by the bridge, the gap, Danger Point,
Knife-Edge), LOD1 < 110–260 m, generated LOD2 (~2k) to 700–900 m, plus facing/distance culling — the 0–120 / 120–600 scheme alone was
+1.9 M triangles at the grid; leg outline is kinked inward only; no chute rocks, column ledges, fern clumps, terrain dip or canopy band yet.
Numbers and captures: `docs/AUDIT_TRACKER.md` "RW2-VF builder".
