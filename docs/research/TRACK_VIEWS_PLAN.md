# Track views plan: making every lap look like a postcard (TV-0, TV-MB, TV-SV, TV-VF, TV-CT, TV-R)

Written 2026-12-02 by a research agent with no Unity access. Nothing here has been run in the Editor. The owner asked:
"make the tracks look great views, and implement that on all tracks". The benchmark is Forza (Horizon 4/5,
Motorsport 2023).

**Scope.** This plan covers what the driver sees from the **chase camera**: the horizon, skylines and landmarks, the
layers of depth, the haze, the sun, the colour grade, and the moments where a view opens up. It builds on
`SCENERY_ART_DIRECTION.md` (SAD), `VICFALLS_SPEC.md` and `HD_VISUALS_PLAN.md`. It does not repeat them. Most SAD
content (trees, houses, Table Mountain, the falls) is already built and rated at least 7 in `AUDIT_TRACKER.md`. What
is left is **composition, light and the far distance**, which is what separates our frames from Forza's.

**Evidence.** I judged these captures, downscaled into the scratchpad: `Screenshots/FINAL_MB-01…14`,
`FINAL_SV-01…09`, `FINAL_VF-01…10`, `FINAL_CT-01…10`, `FINAL_SKY-01…04`, and the chase frames
`RV_R13_{MB_chase_1300, SV_chase_300, VF_chase_400, CT_chase_500}`. I also looked at the menu track cards
(`Assets/SunscarRun/Resources/UI/TrackShots/*.jpg`) and the main menu (`RV_R10_UI_after_menuflow`).

**Code anchors.** These are names in `AgentScripts/BuildScene.cs`. The file is being edited, so search by name, not
by line number.
- Track builders: `BuildScene.Savanna()`, `Mbare()`, `VicFalls()`, `CapeTown()`. Each one calls `SceneryV2.Apply(id)`
  and then `HDVisuals.Track(id)`, which runs `Materials`, `SkyPass`, `Probes` and `Bake`.
- Light: `Lighting()` (Savanna), `MbLighting()`, `VfLighting()`, `CtLighting()`.
- Post: `PostProfile()`, `MbPost()`, `VfPost()`, `CtPost()`.
- Sky: the HDRI table `HDVisuals.Skies` and `HDVisuals.SkyPass`.
- Ambient: `HDVisuals.AmbientTri`.
- Fog: `SceneryV2.For(id).fog/fogDensity` and `SceneryV2.Haze`.
- Far shapes: the B05 helpers `B05Grid`, `B05Rock`, `B05Piece`, and the CBD bands in the B05 Mbare section.
- Landmark checks: `Sv2Landmarks.Frame` and `Sv2Landmarks.Audit`.
- Captures: `Verify.RaceShot(d)` and `Verify.ShotCam(...)`.
- Far clip (the last argument of `SetupRace`): Savanna 3000, Mbare 2000, VF 2000, CT 3200.

**Perf baseline.**
- Player, Medium, AC, at R13: all four tracks hold 60 fps with p95 16.7 ms (vsync).
- GPU p95 is 13.5–14.6 ms, so there are **about 2 ms of GPU headroom**, and that is the budget for this whole plan.
- Editor PerfRace at R7 (batches mean / max): Mbare 1,162 / 2,011, Savanna 1,152 / 1,296, VF 2,306 / 2,825,
  CT 1,998 / 2,460. Mbare and VF are the heavy ones.

**Disk.** 3.6 GB free. **This plan needs no downloads.** The 9 HDRIs already in `Art/Textures/HDRI`, the B05 mesh
helpers and the generated shaders cover everything. Do not fetch new HDRIs or skybox packs.

---

## 0. Summary

**Current view scores** (my scores, 1–10, chase-cam views only, judged against FH5 / FM 2023 screenshots from memory):

| Track | Best view | Worst view | Mean | Single biggest gap |
|---|---|---|---|---|
| Mbare | 7 (FINAL_MB-06, wires leading to the Kopje) | 4 (FINAL_MB-09, flat roof grid to an empty plain) | 5.6 | A ruler-flat bare horizon. The CBD is seen from one sector only. High, white noon light |
| Savanna | 6.5 (FINAL_SV-02, kopje framed at the 150 board) | 4 (FINAL_SV-05, bare foreground) | 5.6 | Flat midday light on a landscape that should glow gold. The escarpment is faceted and mint-grey |
| Victoria Falls | 8 (FINAL_VF-01, falls + plume + rainbow + gantry) | 4 (FINAL_VF-07, woodland to a hard flat horizon line) | 6.1 | About 40 % of the lap (Mopane Flats, Kalahari West) has no view of the falls and nothing on the horizon |
| Cape Town | 7.5 (FINAL_CT-05, Table Mountain fills the screen) | 4 (FINAL_CT-06, Chapman's with no sea and a white sky) | 6.0 | You almost never see the Atlantic. The sky washes white at the horizon. The postcard frame is missing on the straight |

**What Forza frames have that ours do not.** These four things recur in every track:
1. **A finished horizon.** There is always something layered there: ridges, a city, a sea line, cloud. We have hard
   ground edges (VF-07, CT-06, MB-09), uniform ridge crowns (Savanna) or nothing at all (Mbare).
2. **Directional, low, coloured light.** Long shadows, a warm key and cool shade. We run three tracks with the sun at
   35–38° and neutral white, which gives short shadows and flat colour. Only VF is at 20°.
3. **Depth by value.** Each band back is lighter, bluer and lower in contrast. Our exp² fog is a single colour with no
   height falloff. Distant bands are either untouched (Mbare CBD in MB-05) or washed out (the aerials).
4. **A landmark at the end of each straight and a reveal after the slow corners.** We have some (the Kopje, the plume
   at the grid, Table Mountain at the hairpin), but long stretches of every lap have nothing ahead of the car.

**Top changes per track** (detail in §2):
- **Mbare:**
  - Golden late-afternoon sun at 26° with a warm grade.
  - A two-band Harare plateau horizon (suburb tree line with jacaranda purple, then far hills), plus a horizon skirt.
  - A CBD skyline "weenie" at the vanishing point of the Musika Straight.
- **Savanna:**
  - Golden hour, sun at 14° behind or beside the main straight.
  - Rebuild the escarpment as a soft, warm-to-violet band with one dominant granite dome on the straight's axis.
  - A warm dust haze with a sun-side tint (from the height-fog pass).
- **Victoria Falls:**
  - Make the plume read from 100 % of the lap: bigger, lit static cloud cards plus "windows" cut in Kalahari West.
  - A far Batoka/Zambian ridge band with a horizon skirt to kill the flat ground edge.
  - Gorge height mist, plus a local "wet zone" grade volume on the Rainforest sector.
- **Cape Town:**
  - Open the Atlantic on Chapman's: low seaside barrier, shoreline brought in, sea glitter.
  - Golden sun at 20° over the sea, lighting Table Mountain's face and rim-lighting Lion's Head.
  - A Twelve Apostles ridge band and a blue horizon gradient instead of white. Frame Table Mountain at the Harbour
    Bend exit.

**Batches** (§3): TV-0 shared infrastructure (≤ 120 min) → TV-MB → TV-SV → TV-VF → TV-CT (each ≤ 120 min) → TV-R
review gate (≈ 60 min, rebuilds the app and the menu track cards).

---

## 1. Principles for great racing views

These are numbered P1–P10. Each change in §2 cites them. Quotes are under 15 words. SAD §2 holds 20 scenery
principles; these ten are the **view-level** ones.

**P1. Every straight ends in something.** Put a landmark at or near the vanishing point of each long straight and
each braking zone. It gives orientation, a target and a reward. Disney calls these "weenies", landmarks that pull
visitors toward them (Scott Rogers' GDC talk on Disneyland level design, summarised in
https://boingboing.net/2009/03/27/gamedesign-lessons-f.html/amp and https://www.above-the-garage.com/wienies/).
WRC 7's designers gave every stage one to three landmarks and built "the roads in between"
(https://gamedeveloper.com/design/racing-level-design-the-rally-case). Midnight Club II used about a dozen landmarks
per city as focal points for orientation (Game Developer search summary; GameSpot designer diary,
https://www.gamespot.com/articles/midnight-club-ii-designer-diary/1100-2911351/). Distant mountains help players
sense their heading (rally case, above).
- *Check:* `Sv2Landmarks.Audit` reports a framed landmark for ≥ 80 % of braking zones and straights.

**P2. Hide, then reveal.** The strongest views are earned. Block a landmark briefly (a corner, a building, a tree
tunnel), then open it up closer and bigger. A landmark-design essay describes hiding a landmark around a corner and
revealing it "now closer to the player" (https://tancoque.design.blog/). VICFALLS_SPEC §3.9 already asks for the
canopy gap at the end of the Rainforest tunnel.
- *Check:* each track has 1–2 named reveal moments. The landmark covers less than 3 % of the frame 2 s before the
  reveal and more than 8 % at the reveal.

**P3. Open views need open sides.** WRC 7 removed walls and dense barriers to give artists "beautiful vista on the
level". The same article says that "vegetation means obstacle for the car and bad readability"
(https://gamedeveloper.com/design/racing-level-design-the-rally-case).
- *For us:* on the side where the view is (sea, gorge, valley), the barrier is low and see-through (a rail, tyres
  with a rail, a ≤ 0.9 m wall) and the first 30 m beyond it stay below eye height (chase eye at about 2.05 m,
  `FollowOffset (0, 2.05, -6.2)`).

**P4. Value and colour fall off with distance (atmospheric perspective).** Distant objects are "paler, less
detailed, and usually bluer" (https://www.britannica.com/art/aerial-perspective). The effect matters mostly beyond
about 1 km (https://eclecticlight.co/2015/04/23/making-space-4-aerial-perspective/). Three value bands
(foreground dark, mid-ground mid, background light) is SAD principle 3.
- *For us:* every far band is placed at a known fog fraction:
  - 30–45 % for the mid-ground skyline at 400–800 m;
  - 55–70 % for ridges at 1.2–2 km;
  - a slight blue shift of the band colour itself, not only the fog.

**P5. Low, directional, coloured light.** Low sun makes long shadows that "add depth to flat subjects". Side light
brings out texture. The warmth comes from the atmosphere scattering blue
(https://www.digitalcameraworld.com/au/features/when-is-the-golden-hour-and-why-is-it-called-that,
https://dev.to/picstack/golden-hour-mastery-why-the-first-and-last-hour-of-sunlight-transforms-ordinary-scenes-j46).
Backlight puts a rim on silhouettes, and "rim lighting" reads best against a darker background (same sources).
- Forza Horizon builds its lighting from captured HDR sky time-lapses (FH3 GDC 2017 talk,
  https://gdcvault.com/play/1024091/contactUs; FH4 capture coverage,
  https://www.inkl.com/news/how-forza-horizon-4-raced-to-the-heart-of-britain). FH5 has over 2,000 sky presets
  (https://videogameschronicle.com/news/forza-horizon-5s-art-team-explains-how-it-got-the-skies-to-look-so-realistic).
- *For us:* one chosen **hero time of day per track**, sun at 14–26°, and a matching HDRI and ambient. No noon
  lighting.

**P6. Frame the subject: leading lines and the vanishing point.** Placing the subject at the vanishing point is a
natural way to draw focus (https://gamedeveloper.com/design/composition-in-level-design). Lines (roads, wires,
walls, kerbs) lead the eye to a point of interest
(https://www.gamedeveloper.com/art/applying-the-elements-of-design-and-principles-of-design-in-level-art). Framing
blocks the rest of the image so the subject stands out. Make the focal point the area of highest contrast
(https://80.lv/articles/001agt-crafting-grand-well-balanced-environments).
- *For us:* trees, buildings or rock "wings" either side of the road at braking zones, with the landmark between them.
- MB-06 already works this way: ZESA wires converge on the Kopje.

**P7. Choose the composed viewpoints; do not try to compose everything.** The player keeps moving, so pick the
specific viewpoints where composition matters (https://80.lv/articles/environment-design-modularity-color-composition/).
Leave deliberately "boring" stretches so the eye can rest (same author, 80.lv).
- *For us:* each track gets 5–7 **named TV shots** (§3, TV-0). Those are composed and accepted. The rest of the lap
  only has to pass the "finished horizon" rule (P8).

**P8. No unfinished horizons.** The horizon is the largest edge in every frame. Hard ground-plane edges, ruler lines
and identical crowns read as "game" instantly. Horizon Chase gets most of its sense of place from backdrops (SAD P15,
https://80.lv/articles/the-creation-of-horizon-chase). Gran Turismo 7 checks its sky renders against real
photographs (https://www.gtplanet.net/pd-gdc2023-skysim-presentation-20230425/).
- *For us:* there are always 2–3 silhouette layers with irregular crowns. Where the land ends, a **horizon skirt**
  (vertical fog-coloured gradient) melts it into the sky.

**P9. Each place has one signature, seen from everywhere.** FH5 split Mexico into 11 researched biomes, each with its
own character (https://news.xbox.com/en-us/2021/07/26/exploring-the-biomes-and-seasons-of-forza-horizon-5/,
https://www.trustedreviews.com/news/how-forza-horizon-5-created-such-a-realistic-mexico-4172043). FH5's dust storms
are visible from a distance: "you can actually see it from a distance" (VGC, above).
- *For us:* the Victoria Falls plume (real height over 400 m; visible from 20–50 km), Table Mountain, the Harare
  Kopje with the CBD, and a granite dome for the Savanna. Each should be visible from most of its lap (§2).
- Sources for the plume: https://www.esa.int/ESA_Multimedia/Images/2020/03/Victoria_Falls,
  https://www.responsibletravel.com/holidays/botswana-and-zimbabwe/travel-guide/best-way-to-see-victoria-falls.

**P10. Per-place colour grade, cheaply.** One grade per track carries the time of day and the place's mood.
- In URP, every colour-grading override in a Volume (White Balance, Split Toning, Shadows Midtones Highlights,
  Curves, Color Lookup) is folded into one internal grading LUT. A full grade costs about the same as the grade we
  already run.
- If a hand-made LUT is used, URP's **Color Lookup** override needs the LUT size to match the pipeline asset (ours is
  `m_ColorGradingLutSize: 32`), sRGB off and no compression
  (https://docs.unity3d.com/Manual/urp/post-processing-color-lookup.html,
  https://learn.unity.com/course/unity-color-lookup/tutorial/applying-color-lookup).
- Forza Motorsport 2023 made time of day dynamic on every track and tied it to the look of each circuit
  (https://news.xbox.com/en-us/2022/06/12/the-all-new-forza-motorsport-is-the-most-technically-advanced-racing-game-ever-made/).
  We fake one hero time per track.

**Perf rules for views** (Mbare and VF are at the GPU edge):
- **Far = cheap.** Distant bands are single merged meshes with an unlit or vertex-lit shader, no shadows and no
  probes. That is one draw call each. Use impostors or cards beyond about 600 m. Impostors mainly serve
  background LODs (https://docs.unity3d.com/Packages/com.unity.industry.toolkit@3.0/manual/create-impostors.html).
- **Do not add GPU Resident Drawer or runtime instancing.** They were tried in PERF1 and cost +2–4 ms mean.
- URP has no volumetric fog. Height fog is one full-screen pass that reads the depth texture (already on:
  `m_RequireDepthTexture: 1`). The Full Screen Pass Renderer Feature is built in
  (https://docs.unity3d.com/Manual/urp/renderer-features/renderer-feature-full-screen-pass.html). An MIT reference
  implementation with height and distance modes exists (https://github.com/unitycoder/urpfog). Write our own HLSL;
  do not import the package.

---

## 2. Per-track plan

**Shot naming.**
- `TV-<T>-<n>` are the new named view shots, defined in TV-0 (§3) and captured with `Verify.TvShots(track)`.
- "d" is metres after checkpoint 0 for `Verify.RaceShot(d)`. TV-0 computes each d from the sector tables
  (`MbSectors`, `VfSectors`, `CtSectors`, and the Savanna zones from `Sv2Landmarks`), so it stays right if the lap
  changes.
- All acceptance checks use a 1920 × 1080 chase-cam capture with the HUD hidden.

**Cost scale** (GPU, player, Medium): ≈0 is under 0.05 ms; low is 0.05–0.2 ms; med is 0.2–0.5 ms.
- Batches are draw calls added per frame at the shot.
- Effort: S ≤ 25 min, M ≤ 50 min, L > 50 min.

**A trap to fix whenever the sun moves.** Several meshes bake the sun direction into vertex colour:
- `B05ToSun()` is hard-coded to 37.8°. It is used by the Mbare and Savanna kopjes, escarpments and CBD.
- `CtToSun` is hard-coded to 38°/112°. It is used by Table Mountain and Lion's Head.

Change these to read the final light (or the `HDVisuals.Skies` entry). If they stay hard-coded, the rocks will be lit
from the old sun. `HDVisuals.AmbientTri` was tuned for the current suns, so lower `sky` by about 20–30 % when the
sun drops below 25°.

---

### 2.1 Mbare Street Circuit (Harare): current mean 5.6, target 8

**Place reference.**
- Mbare lies just south of the CBD. The Kopje overlooks the city with a panorama of the CBD
  (https://www.excursionmania.com/ttd/5472/the-kopje-blg-5472).
- Jacarandas bloom purple in September and October (https://theworld.org/stories/2017/03/10/jacaranda-time-zimbabwe).
- Harare sits on the highveld plateau: low, wooded, granite-studded horizons, not mountains (TERRAIN_RESEARCH §1).
- The SAD story is "a Saturday afternoon at the end of October", and that is the time of day this plan uses.

**Viewpoint scores**

| Shot | Capture | Score | What I see |
|---|---|---|---|
| Grid | FINAL_MB-01 / FINAL_SKY-02 | 6 | The START truss, floodlight, stand and kombis are good. Beyond the barriers the land runs flat to a thin brown HDRI hill strip, and the sky takes 60 % of the frame with nothing under it |
| Jacaranda straight | FINAL_MB-03, RV_R13_MB_chase_1300 | 6 | A strong corridor: purple canopy, barber shop, wires. The road's end is a gap of empty sky with no skyline |
| CBD sector | FINAL_MB-05 | 6 | The CBD reads, but as close, same-value white towers with no haze stepping and no far band behind. It is in view only here |
| Wires to the Kopje | FINAL_MB-06 | 7 | The best frame: leading lines (wires, fences) converge on the Kopje. The Kopje is small (about 3 % of the frame) |
| Water towers | FINAL_MB-07 | 5 | The roofscape stops at about 250 m. A bare beige plain runs to a ruler horizon |
| Flats | FINAL_MB-08 | 6 | The near corridor is good. Above it is empty |
| Flats / ZESA bend | FINAL_MB-09 | 4 | An even grid of roofs. A flat plain to the horizon. A lone kopje statue |
| Main straight return | FINAL_MB-10 | 5 | Same as the grid |

**Diagnosis**
- The near corridor is now good (B09–B18). The views fail **above the walls and beyond 250 m**:
  - no horizon layers;
  - the CBD appears in one sector only;
  - noon-white light at 37.8° with short shadows;
  - no haze steps;
  - nothing at the end of the main straight.

**Changes, ranked by impact per cost**

1. **MB-L1: Golden late-afternoon light.** Impact very high. Cost ≈0. Effort S.
   - *What:*
     - `HDVisuals.Skies["mbare"]`: `matchElevation = false`, `sunPitch = 26`, `sunColour #FFD9A8`,
       `sunBlend 0.55`, exposure about 1.05.
     - Choose the light yaw so the sun is **behind-left of the camera on the Musika Straight**, which lights the CBD
       and the Kopje faces. Then rotate the HDRI with `SkyRotation` as now.
     - Lower `AmbientTri["mbare"].sky` by 25 % and warm `gnd`.
     - Fix `B05ToSun()` (see the trap above).
   - *Why:*
     - P5: long shadows across the tar and walls, a warm key, cool shade.
     - Harare at about 17.8° S at 16:45 in late October has the sun at roughly 20–28°. This is a [cheat, small].
   - *Where:* the whole lap.
   - *HDRI:* keep `waterkloof_farm_2k`. Its own sun disc sits at 37.8°, about 12° above the light. Keep it out of
     frame by putting the sun behind the main straight. If it shows, set the bloom clamp (`RW1Bloom`) lower on Mbare.
   - *Accept:*
     - On TV-MB-1 (grid) and TV-MB-3 (Musika Straight), shadows of the jersey barriers and the START truss legs run
       at least 2.5× their height.
     - Lit walls are warmer than shaded walls by at least 10 in hue-sat.
     - No sun disc and no bloom blob in any TV-MB shot.

2. **MB-H1: Harare plateau horizon (2 bands) + horizon skirt.** Impact very high. Cost low (+2–3 batches,
   about 25k tris). Effort M.
   - *What:* use `TrackViews.Band` from TV-0.
     - **Near band**, r 1.1–1.5 km: an irregular low suburb tree line 12–25 m high.
       - Vertex colour olive `#5E6440` with about 12 % purple `#8F6FC4` jacaranda flecks and a few water-tower and
         mast spikes.
       - Fog fraction about 45 %.
     - **Far band**, r 1.7–1.95 km (inside far clip 2000): low granite hills and kopjes, crest 40–90 m with 2–3
       domes.
       - Colour `#7E8592` shifting to the fog colour. About 65 % fogged.
     - **Horizon skirt** at r 1.95 km.
     - The existing beige ground plane must not show between bands. Where it does, tint it toward the band colour
       with the skirt.
   - *Why:* P8 and P4. It replaces the ruler-flat plain in MB-01/07/09/10.
   - *Accept:*
     - In TV-MB-1, TV-MB-4 and TV-MB-6, no straight horizon segment is longer than 15 % of the frame width.
     - At least 2 silhouette layers are visible above the walls, each lighter (in luminance) than the one in front.
     - No bare ground is visible between 300 m and the horizon in TV-MB-6 (the MB-09 angle).

3. **MB-W1: CBD weenie at the end of the Musika Straight.** Impact high. Cost low (+4–6 batches; reuses
   `MbCbdFar`/`CbdFacade`). Effort M.
   - *What:* run the landmark audit (TV-0) on the Musika Straight and the main straight.
     - If the CBD is more than 25° off the view axis at the start of the straight, place a **second far-band cluster**
       (6–9 towers, 2 heroes over 100 m, one crane) on the vanishing-point bearing at 900–1,300 m.
     - Give it about 45 % fog and a slight blue shift.
     - Add warm window-glint emission at 0.2 on the sun side only (no night lights).
   - *Note:* this is a geography cheat, the same kind Forza makes. The real CBD is north of Mbare, so put it north
     where it can be seen.
   - *Why:* P1 and P9.
   - *Accept:*
     - TV-MB-3 (Musika Straight, d = straight end − 150 m): the CBD silhouette sits within ±12% of frame width of the
       road's vanishing point.
     - Its top is in the upper 40 % of the frame.
     - It is visibly lighter and bluer than the near walls.

4. **MB-A1: Dust haze in depth: height fog + fog colour.** Impact high. Cost med (the shared fog pass, about
   0.3 ms, counted in TV-0). Effort S.
   - *What:* in the `TrackAtmosphere` settings for Mbare:
     - Height fog base y 0, falloff 25 m, warm dust colour `#D9C3A0`, density so that 400 m reads at about 25 %.
     - Keep exp² distance fog but shift its colour toward sky blue `#B9CBDA` so far bands go cool while the
       low-lying township goes warm and dusty.
     - Add a sun-side inscatter tint (the fog is warmer looking toward the sun).
   - *Why:* P4, and SAD §3.1 asks for "a warm dust tint near the ground (height fog)".
   - *Accept:* in TV-MB-6, the mean luminance of the 300 m roof band is at least 12 % above the 30 m roof band, and
     the far band is lighter again.

5. **MB-R1: Continuous far roofscape (150–900 m).** Impact high. Cost low (1 merged mesh per quadrant, about
   40–60k tris total, unlit vertex-colour, no shadows). Effort M.
   - *What:* one generated sawtooth of corrugated roofs per quadrant:
     - 3–4 m eaves on a jittered 12 × 18 m plot grid;
     - 70 / 20 / 10 % galvanised / rust / painted;
     - about 1 in 6 plots gets a tree-crown billboard: dark mango, jacaranda purple or msasa.
   - It fills the gap between the current houses (which stop at about 250 m) and MB-H1.
   - *Why:* P8; SAD §3.1 "Roofscape".
   - *Accept:* in TV-MB-4 and TV-MB-6, the band above the durawalls shows a broken roofline with no bare ground, and
     no two adjacent roofs read as an identical pair at 1080p.

6. **MB-S1: Smoke columns.** Impact medium. Cost low (3 cards or about 15 particles each). Effort S.
   - *What:* 3–4 thin cooking or brazier smoke columns:
     - one at the Musika market, rising behind the gantry;
     - one at the Kombi Rank;
     - two far, at 600–900 m.
   - Make them slow, leaning in the global wind direction, lit warm on the sun side.
   - *Why:* P5 (they catch the low light and show the light direction); SAD §3.1 "used as landmarks too".
   - *Accept:* at least one column is visible in TV-MB-1 and TV-MB-3, and it reads as a soft vertical against the sky
     with no hard card edge.

7. **MB-K1: Kopje bigger in its frame.** Impact medium. Cost ≈0. Effort S.
   - *What:* at the wires-to-Kopje straight (MB-06), the Kopje covers only about 3 % of the frame.
     - Scale it 1.3× or move it 25 % closer along the same bearing, keeping keep-outs.
     - Give it a back-rim (the low sun from MB-L1 behind-right).
   - *Why:* P1 and P6.
   - *Accept:* in TV-MB-5, the Kopje covers 5–8 % of the frame, framed by the wire lines.

8. **MB-G1: Grade.** Impact medium. Cost ≈0. Effort S.
   - *What:* in `MbPost()`:
     - Split toning: shadows `#3E5A7A` (cool), highlights `#E8B27A`, balance +15.
     - Shadows Midtones Highlights: shadows slightly cool, highlights warm.
     - Contrast 12, saturation 4 (down from 12; the accents carry colour), White Balance temperature 10.
   - *Why:* P10; SAD §3.1 asks for the ground to sit 20 % less saturated.
   - *Accept:* in TV-MB-1, the shadow side of the jersey barriers reads cool-grey and the lit side warm. Kerbs and
     jacarandas stay the most saturated things in frame.

**Perf budget (Mbare):**
- +40 batches mean, +100k tris visible;
- player GPU p95 ≤ 15.3 ms;
- p95 frame 16.7 ms held;
- Editor PerfRace batches max ≤ 2,150 (R7 2,011; the F-batch UI budget is separate).

**Regression shots:** FINAL_MB-01, MB-03, MB-06, MB-08, MB-12, MB-14; RV_R13_MB_chase_1300; `RV_R13_A089_*` (the
kombi-rank peds must not change).

---

### 2.2 Savanna Circuit: current mean 5.6, target 8

**Place reference.**
- The highveld has granite kopjes and whaleback dwalas, with balancing rocks formed along fault lines
  (https://en.wikipedia.org/wiki/Balancing_rocks_of_Zimbabwe, https://www.bradtguides.com/?p=18994).
- Grass heads turn "rusty-golden" in the low sun (https://www.heraldonline.co.zw/matopos-the-unparalleled-gem/).
- SAD §3.2 is "dry-season highveld bush". The FINAL_SKY-01 test was named "golden-hour sky", yet the sun is at 37.8°.

**Viewpoint scores**

| Shot | Capture | Score | What I see |
|---|---|---|---|
| Grid | FINAL_SV-01 / SKY-01 | 6 | Good bones: kopje on the axis, acacias, layered ridges. Flat white noon light; pale sky; the ridges are mint-grey |
| First braking zone | FINAL_SV-02, RV_R13_SV_chase_300 | 6.5 | The kopje is framed at the 150 board (P1 works). Ridges are uniform height all round, so the horizon reads as a ring |
| Baobab / kopje | FINAL_SV-03, SV-04 | 5.5 | Good heroes. A flat bright foreground with no shade |
| Wildlife | FINAL_SV-05 | 4 | Elephants are tiny on an empty plain. The faceted escarpment reads as low-poly |
| Long straight | FINAL_SV-06 | 5 | Run-off dust is nice. The horizon tree line is a row of same-size acacias |
| Aerial | FINAL_SV-07 | 3 | Haze wash (not a chase view; FAIL at FINAL) |

**Diagnosis**
- Savanna is the track that should look most like Forza Horizon (an open landscape, long views).
- It is lit at noon and its far band is cold and faceted.
- The lap is short (AI lap about 43 s), so 4–5 composed views cover it.

**Changes**

1. **SV-L1: Golden hour.** Impact very high. Cost ≈0. Effort S.
   - *What:*
     - `HDVisuals.Skies["savanna"]`: use the existing **`savanna_golden`** entry (`plains_sunset_2k`, already
       imported) but with `sunPitch = 14` (not 4°, which is too dark to race) and `matchElevation = false`. Exposure
       is about 0.6; tune until the tar is not crushed.
     - Sun yaw **across the main straight from the left-rear** (side light, P5). It must not be ahead of the car on
       the main straight.
     - Sun colour `#FFC48A`. `AmbientTri["savanna"].sky` down 30 %, with a warm ground bounce.
     - Fix `B05ToSun()`.
     - If `plains_sunset` shows a foreign horizon (A009 was about a European tree line on kloofendal), keep
       `waterkloof_farm` and only drop the light to 14° with a warm grade (fallback).
   - *Why:* P5. A 14° sun throws acacia shadows about 4× the tree height across the grass, which is the iconic
     savanna image.
   - *Accept:*
     - In TV-SV-1 (grid) and TV-SV-3 (straight), long shadows from acacias and barriers cross the ground.
     - The sky has a warm-to-blue gradient from horizon to top.
     - The tar is still mid-grey (mean luminance 0.18–0.35) and the road edges are readable.
     - No sun or bloom in frame at the first braking zone (TV-SV-2).

2. **SV-H1: Escarpment rebuild as a soft, layered horizon with one hero dome.** Impact very high. Cost ≈0 (same 2
   meshes, smoother). Effort M.
   - *What:* in `B05Savanna`:
     - Smooth the escarpment normals (or raise `nu` and add one blur pass on heights) so the facets disappear.
     - **Vary the crest:** multiply the height by a low-frequency envelope so 60 % of the ring is low (≤ 40 m), with
       2 rises and **one dominant granite dome or inselberg (150–220 m)** on the bearing of the main straight's
       vanishing point.
     - Colours:
       - near ring warm grey-ochre `#9A8A74`, shade side `#6E6A78`;
       - far ring violet-blue `#8C8FA6` (lit) to the fog colour.
     - Move `SceneryV2.For("savanna").fog` from cold `#CAD4D2` to warm haze `#D8CDB8`.
   - *Why:* P8, P4 and P9 (one signature).
   - *Accept:*
     - In TV-SV-1 and TV-SV-3, no visible flat-shaded facets on the ridges at 1080p.
     - The horizon has one clearly tallest shape within ±15 % of frame width of the vanishing point.
     - The far ring is bluer and lighter than the near ring.

3. **SV-A1: Warm dust haze with sun inscatter.** Impact high. Cost med (shared fog pass). Effort S.
   - *What:* height fog with a 15 m falloff, warm dust `#E2C9A0`, and a stronger sun-side tint. Toward the sun the
     air glows; away from it the shade is blue.
   - *Why:* P4 and P5.
   - *Accept:* looking toward the sun (TV-SV-4, the back straight), the distance glows warm and the ridges sit at
     about 50–65 % haze. Looking away (TV-SV-1), the ridges are cool and clear.

4. **SV-M1: Break the horizon tree line; add mid-ground silhouettes.** Impact medium-high. Cost low (+10–20
   batches). Effort M.
   - *What:*
     - Thin the even row of acacias at 300–600 m.
     - Replace it with 4–6 groves at varied distances (150, 280, 450, 700 m) in 3/5/7 counts with one hero.
     - Put 2–3 tall flat-top acacia or baobab silhouettes **on the near-ridge crest line** so they are rim-lit by the
       low sun (P5).
     - Add tall golden grass tufts (≤ 1 m) on the *outside* of corners at 8–20 m as framing wings (P6).
   - *Accept:*
     - In TV-SV-3, the tree line has at least three distinct distance layers (by size and value).
     - No more than 4 trees of similar size are evenly spaced in a row anywhere in frame.

5. **SV-D1: Dust and life in the distance.** Impact medium. Cost low. Effort S.
   - *What:*
     - 2 slow dust devils (SAD §3.2).
     - One low dust sheet (a card) behind the elephant herd so the herd reads as a silhouette against bright dust.
     - Move the herd 30 % closer to the viewing corner.
   - *Why:* P6 (contrast at the focal point), P9.
   - *Accept:* in TV-SV-5 (the SV-05 angle), the herd covers at least 1.5 % of the frame and reads dark against a
     lighter background.

6. **SV-C1: A cumulus bank over the hero dome.** Impact medium. Cost low (2–3 cloud cards, soft, unlit, fogged).
   Effort S.
   - *What:* a few towering fair-weather cumulus cards at 2.5–2.9 km over the dome, warm-lit on the sun side. They
     add scale above a low horizon.
   - *Accept:* the clouds read soft-edged and lit from the same side as the sun in TV-SV-1.

7. **SV-G1: Grade.** Impact medium. Cost ≈0. Effort S.
   - *What:* in `PostProfile()`:
     - White Balance +18.
     - Split toning: highlights `#F0B070`, shadows `#4A5E80`.
     - Shadows Midtones Highlights: lift midtones warm.
     - Saturation +4. Vignette 0.25.
   - *Accept:* grass reads gold, not orange or green. The barrier yellow and red stay distinct from the grass.

8. **SV-E1 (optional, not in TV-SV): a crest before the main straight.**
   - *What:* a 3–4 m road rise so the dome is revealed over the crest (P2).
   - *Not in this batch:* it changes physics, the AI racing line and the colliders. It is L effort and risky. File it
     as an owner decision.

**Perf budget (Savanna):**
- +30 batches, +80k tris;
- GPU p95 ≤ 15.0 ms;
- Savanna has the most headroom (Editor batches about 1,150–1,300).

**Regression shots:** FINAL_SV-01, SV-02, SV-04, SV-08, SKY-01; RV_R13_SV_chase_300.

---

### 2.3 Victoria Falls (Zambezi Circuit): current mean 6.1, target 8.5

**Place reference.**
- The spray usually rises over 400 m and is seen from 20–50 km
  (https://www.esa.int/ESA_Multimedia/Images/2020/03/Victoria_Falls,
  https://www.responsibletravel.com/holidays/botswana-and-zimbabwe/travel-guide/best-way-to-see-victoria-falls).
- VICFALLS_SPEC §2–§4 covers the rest: the late-afternoon sun at 20°, the rainbow at 42°, the S1–S8 shots.

**Viewpoint scores**

| Shot | Capture | Score | What I see |
|---|---|---|---|
| Grid / Rim Straight | FINAL_VF-01, VF-02, SKY-03 | 8 | The hero frame: curtain, plume and rainbow on the left, gantry, palms. The sky above is a flat saturated blue |
| Bridge approach | RV_R13_VF_chase_400 | 7.5 | Rainbow arc and plume; the gorge to the left; open woodland right. The ground runs to a flat line |
| Bridge / hairpin | FINAL_VF-03, VF-04 | 7 | Segmented falls, buttresses, tyre wall. Strong |
| Rainforest | FINAL_VF-05 | 5 | The plume is a white blob above the trees with a grey-white sky; the hotel is lit flat |
| Big Tree Esses | FINAL_VF-06 | 5 | The baobab is a good hero. Behind it is a pale empty sky; the black tyre wall dominates |
| Mopane Flats / Kalahari West | FINAL_VF-07 | 4 | Trees to a **hard flat ground edge**; the plume is a faint wisp at the far left; nothing ahead |

**Diagnosis**
- The first and last 600 m are excellent.
- The inland middle (Mopane Flats, Big Tree, Kalahari West, about 1,000 m or 40 % of the lap) has **no signature in
  view**: the plume is faint or off-axis and the horizon is the plateau plane's edge.
- The real plume is visible tens of kilometres away, so it must dominate those views (P9).

**Changes**

1. **VF-P1: A plume visible from the whole lap.** Impact very high. Cost low (static cards are 3–5 draws; no new
   particles). Effort M.
   - *What:*
     - Raise the static cloud cards from 3 to 5. Two new ones are tall back cards: about 350 × 480 m, top at
       420–480 m above the plateau, leaning downwind.
     - Lit side `#F6F3EC`, base and shade side `#AEBBC6` (spec §3.5).
     - Card edges soft (radial plus noise alpha); billboard on the vertical axis only.
     - Exclude them from fog or apply a reduced fog so they hold contrast at 1–1.5 km. The sky behind is blue, so the
       plume must be brighter than the sky by at least 15 % (spec §3.5).
   - *Why:* P9 and P1.
   - *Accept:*
     - The TV-0 landmark audit reports the plume visible (in the view cone, unoccluded) on at least 80 % of 25 m lap
       samples.
     - In TV-VF-4 (Mopane Flats) and TV-VF-5 (Kalahari West, heading toward the falls), the plume spans at least
       20 % of the frame height and reaches above 60 % of the frame height.
     - There is no straight card edge.

2. **VF-W1: Woodland windows toward the plume.** Impact high. Cost ≈0 (removes trees). Effort S.
   - *What:*
     - On Kalahari West and Mopane Flats, find the 2–3 places where the road heading points within 30° of the plume
       (TV-0 audit gives the arcs).
     - Thin trees in a 30–40 m-wide wedge on that bearing for 300 m. This makes a natural glade in the mopane with
       open grass and a termite mound.
     - Add a framing tree on each side (P6).
   - This repeats the spec §3.9 canopy-gap rule inland.
   - *Why:* P2 and P6: the plume reveal after the esses.
   - *Accept:* in TV-VF-5, no tree crown overlaps the plume base. Trees frame the window left and right.

3. **VF-H1: A far ridge band + horizon skirt.** Impact high. Cost low (1–2 draws). Effort S.
   - *What:*
     - `TrackViews.Band` at r 1.6–1.95 km on the inland (west and south) bearings: low basalt plateau edges and
       woodland crowns 15–35 m. Olive-grey `#6F7560` to blue haze, about 60 % fog.
     - A horizon skirt at 1.95 km.
     - The plateau quad's hard edge (FINAL_VF-07) must disappear behind band or skirt.
   - Do not put mountains here. The area is a flat plateau; low ridges only.
   - *Why:* P8.
   - *Accept:* in TV-VF-4 and TV-VF-6, there is no straight ground-to-sky edge longer than 10 % of frame width.

4. **VF-A1: Gorge mist (height fog) + spray drift.** Impact medium-high. Cost med (shared fog pass; local term
   only). Effort M.
   - *What:*
     - Height fog base at gorge level (y −110), top at about −20, so the gorge fills with soft layered haze. The
       existing sheets plus the fog together make the depth read (spec §3.5).
     - On the plateau, a very light warm height term (falloff 10 m) for afternoon heat haze.
     - A **local volume term inside the spray box** (x 610–760): fog colour `#E8EEF0`, density ×3. This gives a
       "local fog volume" box in the shader, one AABB, no extra pass.
   - *Why:* P4 and P9.
   - *Accept:*
     - In TV-VF-2 (bridge) and TV-VF-3 (hairpin), the gorge floor shows at least 2 haze steps.
     - The far wall is at least 20 % lighter than the near wall.
     - Spec S1, S3 and S5 still pass (re-capture `RV_*_VF_S1/S3/S5`).

5. **VF-G1: Two grades: dry woodland and wet rainforest (local Volume).** Impact medium. Cost ≈0 (URP blends
   volumes). Effort S.
   - *What:*
     - The global `VfPost()` gets a warm dry grade: WB +10, split toning highlights warm, saturation 0, and a softer
       sky contrast (Shadows Midtones Highlights: highlights down 0.1 so the flat blue sky reads deeper but less
       neon).
     - A **local box Volume** on the Rainforest, Rim Road and hairpin sector: WB −6, greener midtones, contrast −5,
       bloom +0.1, blend distance 60 m.
   - *Why:* P10 and VICFALLS_SPEC §3.9 "the edge of the wet": an abrupt change.
   - *Accept:* side-by-side, TV-VF-4 (dry) and TV-VF-1 (rainforest grid) are clearly different moods. The transition
     takes at least 2 s at race speed (no pop).

6. **VF-S1: Sky depth.** Impact medium. Cost ≈0. Effort S.
   - *What:*
     - Add 3–4 small fair-weather cumulus cards low on the horizon, away from the plume (on the inland side), so the
       sky has scale.
     - Shift the exp² fog colour so the horizon is pale warm (`#D6DCE0`) under the deep blue zenith. Spec §3.8:
       "pale and slightly warm at the horizon".
   - *Accept:* in TV-VF-6 (Big Tree), the sky has a visible horizon-to-zenith gradient and at least one cloud shape
     not counting the plume.

7. **VF-B1: Big Tree reveal.** Impact medium. Cost ≈0. Effort S.
   - *What:*
     - Re-seat the baobab so it sits at the vanishing point on entry to the esses, with the plume visible behind it
       (combine P1 and P9).
     - Lower the tyre-wall top 10–15 cm, or put a white or red band on it, so the black wall stops dominating the
       lower third (keep the collider and the catch fence).
   - *Accept:* in TV-VF-5b (esses entry), the baobab and the plume appear together, with the baobab trunk within ±15 %
     of frame width of the road axis.

**Perf budget (VF, the heaviest):**
- +15 batches, +40k tris, +0 particles (the plume cards are static);
- GPU p95 ≤ 15.4 ms;
- 1 hitch at most per 35 s player run (R13 had 1);
- Editor batches max ≤ 2,900.
- VF-W1 removes trees, so net batches may drop.

**Regression shots:** FINAL_VF-01, VF-03, VF-04, VF-06, SKY-03; RV_R13_VF_chase_400, `RV_R13_VF_chase_2483`;
VICFALLS_SPEC S1, S3, S5, S7.

---

### 2.4 Cape Town (Atlantic Circuit): current mean 6.0, target 8.5

**Place reference.**
- Bo-Kaap sits on the slopes of Signal Hill with views to Table Mountain. Its houses are vivid lime, lemon, sky blue
  and pink (https://www.capetown.travel/place/bo-kaap/,
  https://theculturetrip.com/africa/south-africa/articles/in-photos-the-colours-of-bo-kaap-cape-town).
- The tablecloth is an orographic cloud pushed up by the south-easter. It pours over the edge and evaporates on the
  way down (https://www.weather.com/news/weather/news/2023-03-08-weather-words-tablecloth,
  https://sites.calvin.edu/mkh2/za2009/the_effect_of_a_southeaster.html).
- Lion's Head sits between Table Mountain and Signal Hill
  (https://www.nationalgeographic.com/photo-of-the-day/photo/table-mountain-fog).
- The Atlantic seaboard faces west, so the late-afternoon sun sets over the sea and lights the mountains' west and
  north faces. This is [fact, geography]; SAD §3.4 already chose late afternoon.

**Viewpoint scores**

| Shot | Capture | Score | What I see |
|---|---|---|---|
| Grid / Waterfront | FINAL_CT-01, SKY-04 | 6.5 | Clock tower, harbour, Lion's Head on the right; good kit. Flat light. The sea is a sliver; Table Mountain is not in the postcard |
| Harbour Bend | FINAL_CT-02 | 6 | Silo and cranes are strong. Table Mountain is hidden; a low green hill fills the right |
| Bo-Kaap | FINAL_CT-03, RV_R13_CT_chase_500 | 6.5 | The colour corridor reads; a peak just above the roofs top-right; the street does not frame anything |
| Switchbacks | FINAL_CT-04 | 5 | Lion's Head small and pale; even rows of pines; the track is flat (y = 0), so a "hill" section has no view down |
| Table Mountain Hairpin | FINAL_CT-05 | 7.5 | The mountain fills the windscreen: cliff bands, tablecloth. The best CT frame |
| Chapman's | FINAL_CT-06 | 4 | Tall rock on the right is good. On the left there is **no sea**, a white sky and a flat grass strip to a faint line |

**Diagnosis**
- The landmarks are built.
- The views fail on:
  - **the sea, the defining view of the Atlantic seaboard, which is almost never visible from the car**;
  - a white-washed horizon sky (CT fog `#CBDCF6` plus exposure);
  - no postcard frame on the main straight;
  - flat, high light.

**Changes**

1. **CT-S1: Open the Atlantic on Chapman's and the Waterfront.** Impact very high. Cost low. Effort M.
   - *What:*
     - On the sea side of the Chapman's sector, **move the land/sea edge in** so the water starts 15–35 m beyond the
       barrier. Do this by moving the shoreline polyline (`CtSeaX`/`CtInSea` region) or by lowering the strip to a
       rocky foreshore at −1.5 m with granite boulders.
     - Swap the seaside `CtWall.Stone` wall for a **low armco rail on posts** (visual about 0.75 m). Keep the
       invisible catch fence (`WallV`, up to 2.6 m), so P009 out-of-bounds safety is unchanged.
     - Keep the 0–2 m shoulder clear; boulders below eye line.
     - On the Waterfront Straight, make sure the quay edge is visible (nothing taller than 1 m between road and water
       on the sea side).
   - *Why:* P3 and P9.
   - *Accept:*
     - In TV-CT-6 (Chapman's, d mid-sector) and TV-CT-1 (Waterfront), sea occupies at least 12 % of the frame.
     - A sea-sky horizon line is visible across at least 40 % of the width.
     - `Verify.OutOfBounds` passes 4/4 and the CT wall-jump scratch test does not regress.

2. **CT-L1: Golden afternoon over the sea.** Impact very high. Cost ≈0. Effort S.
   - *What:*
     - `HDVisuals.Skies["capetown"]`: `sunPitch = 20`. Sun yaw from the **west over the sea**, so that on Chapman's
       the sea glitters toward the sun ahead-left, and on the Table Mountain Hairpin the mountain's face is lit
       warm-gold.
     - Sun colour `#FFD2A0`. `AmbientTri["capetown"].sky` −20 %.
     - Fix `CtToSun`, which drives the baked lighting on the Table Mountain and Lion's Head meshes.
     - Keep `aristea_wreck_2k`. If its sun disc mismatches, `simons_town_road_2k` is staged as the alternative
       (SAD §3.4). Measure `sunU` with the existing HDVisuals method.
   - *Why:* P5. Lion's Head gets a rim light against the blue (P5 backlight).
   - *Accept:*
     - In TV-CT-5 (hairpin), the cliff face is warmer than the sky and has side-light texture on the bedding lines.
     - In TV-CT-6, a specular glitter path is on the water.
     - No bloom blob covers more than 2 % of the frame.

3. **CT-H1: Twelve Apostles ridge + blue horizon.** Impact high. Cost low (1–2 draws). Effort S.
   - *What:*
     - `TrackViews.Band` along the southern coast behind Chapman's (r 1.5–3 km, inside far clip 3200): a jagged
       sandstone ridge (Twelve Apostles style), crest 300–500 m with 8–12 buttress peaks.
       - Blue-grey `#7D8AA0`, 55–65 % fog.
       - It continues the Table Mountain massif southward so the mountain is a range, not one block.
     - Fog colour from `#CBDCF6` (almost white) to `#A9C4DE`, plus a horizon skirt over the sea that ends in a soft
       haze line. The sea horizon should be slightly lighter than the sea and darker than the sky above it.
   - *Why:* P8 and P4.
   - *Accept:* in TV-CT-6 and TV-CT-4, the sky luminance at the horizon is no more than 15 % above the sky at 30°
     elevation (no white band), and at least 2 ridge layers are visible.

4. **CT-F1: The postcard: Table Mountain framed at the Harbour Bend exit.**
   Impact high. Cost ≈0 (moves and removes). Effort M.
   - *What:*
     - The Waterfront Straight runs east with Table Mountain about 90° to the right, so it cannot be at the straight's
       vanishing point. The reveal is at the **Harbour Bend exit**, where the car turns south toward the city.
     - Run the TV-0 audit there. Clear any occluders on that bearing: the "low green hill" in FINAL_CT-02, tall
       trees, and the silo if needed (shift it 40–60 m along the quay).
     - Frame the mountain between the silo (left wing) and the first Bo-Kaap or city row (right wing).
     - Put the clock tower in the near-left third of the Waterfront braking-zone frame (SAD §3.4 "This is the postcard
       shot").
   - *Why:* P1, P2 and P6.
   - *Accept:* in TV-CT-2 (Harbour Bend exit, 2 s after the apex), Table Mountain's full width (the plateau edge plus
     the tablecloth) is in frame, covering at least 25 % of the frame width, with framing objects at both sides.

5. **CT-B1: Bo-Kaap street frames Lion's Head or Signal Hill.** Impact medium. Cost ≈0. Effort S.
   - *What:*
     - On the Bo-Kaap straight, rotate or position the Lion's Head mesh bearing (or add a hazed Signal Hill slope
       with a few houses climbing it) so the peak sits at the end of the street, between the terraces.
     - Add one small minaret silhouette, distant and respectful (TERRAIN_RESEARCH §3.8).
   - *Why:* P1 and P6. The colourful walls become leading lines.
   - *Accept:* in TV-CT-3, a distant peak sits within ±10 % of frame width of the vanishing point and is lighter and
     bluer than the façades.

6. **CT-T1: Switchbacks: look down, not up.** Impact medium. Cost low. Effort S/M.
   - *What:*
     - The road is flat, so make the surroundings fall away: lower the ground on the downhill (north) side of the
       switchbacks by 6–12 m beyond 15 m from the barrier (a `Sv2Ground` slope).
     - From the chase cam you then see over the edge to the city, harbour and sea.
     - Thin the pine rows into 1–3 groups (SAD §3.4).
   - *Why:* P3 and P8.
   - *Accept:* in TV-CT-4, the harbour or sea is visible beyond the outside barrier, and pines are not evenly spaced
     in a row.
   - *Note:* a real elevation for Signal Hill (road climbing 20–40 m) is out of scope. It changes physics and AI
     (owner decision, like SV-E1).

7. **CT-G1: Grade.** Impact medium. Cost ≈0. Effort S.
   - *What:* in `CtPost()`:
     - WB +6 (was −3).
     - Split toning: highlights `#F2C190`, shadows `#3D5C86`.
     - Shadows Midtones Highlights: shadows toward Atlantic blue.
     - Saturation 6. Contrast 12.
     - Bo-Kaap stays at about 75 % saturation on façades only (SAD).
   - *Accept:* the sea reads deep blue (not teal), the sky blue down to the haze line, and the warm light on stone.

**Perf budget (Cape Town):**
- +25 batches, +60k tris;
- GPU p95 ≤ 15.2 ms;
- p95 16.7 ms;
- ≤ 5 hitches per 35 s run (R13 had 5, max 34.4 ms; do not add more);
- Editor batches max ≤ 2,500.

**Regression shots:** FINAL_CT-01, CT-03, CT-05, CT-06, CT-08, SKY-04; RV_R13_CT_chase_500;
`RV_R8_CT_P011_hill_b` (the hill must not regress).

---

## 3. Batches for builders

**Rules** (from `FORZA_DAY_BACKLOG.md` and `AUDIT_TRACKER.md`): one Unity agent at a time.
- Snapshot and restore the `sunscar.*` PlayerPrefs.
- Restart the Editor between batches.
- Check the battery (`pmset -g batt`; ≥ 25 % or AC; perf only on AC).
- Do not run while the owner's `SunscarRun.app` is running.
- Each batch needs a clean compile, 0 new console errors, MenuFlow, GarageRoster, Hud, Cameras, NameTags, Race3Laps on
  the batch's track plus Savanna, a commit, and an `OVERNIGHT_LOG.md` line.
- Captures go to `Screenshots/TV_<batch>_<shot>.jpg` (jpg, 1920 × 1080).

**Perf method per batch.**
- Editor `Verify.PerfRace 600`: an A/B pair in the **same** fresh session (feature on vs off via the batch's toggle),
  at the track's peak shot. Report batches mean/max, SetPass, tris and GPU ms.
- Player numbers are measured only at TV-R.

### TV-0: shared infrastructure (≤ 120 min, do first)

Put everything in a new `public static class TrackViews` in `BuildScene.cs`, next to `HDVisuals`. Shaders go in
`Assets/SunscarRun/Shaders/`.

| # | Task | Min | Output |
|---|---|---|---|
| 0.1 | **TV shot table + capture.** `TrackViews.Shots[track]` lists `{id, sectorName, offsetFromSectorStart or End}` and resolves d at runtime from the sector tables. Add `Verify.TvShots(track, tag)`, which runs `RaceShot(d, 2.5f)` for each shot, hides the HUD panel, freezes time and saves `TV_<tag>_<id>.jpg`. Shots: Mbare 6 (grid, Musika Straight end, CBD sector, Matapi braking, wires to the Kopje, flats/ZESA), Savanna 5 (grid, first braking zone, straight, back straight toward the sun, wildlife corner), VF 6 (rim/grid, bridge, hairpin, Mopane Flats, Kalahari West toward the plume plus 5b esses entry, Big Tree), CT 6 (Waterfront, Harbour Bend exit, Bo-Kaap, switchbacks, hairpin, Chapman's) | 25 | **Baseline captures `TV_BASE_*` for all 4 tracks** (needed for before/after) |
| 0.2 | **View audit.** `TrackViews.Audit(track)`: sample the lap every 25 m, put a chase eye at `(0, 2.05, −6.2)` behind the car frame, and for each named landmark (`Sv2Landmark` list per track: Kopje, CBD, Rufaro floodlights; Savanna dome and kopjes; VF plume, bridge, baobab; CT Table Mountain, Lion's Head, clock tower) test whether it is inside a ±32° horizontal cone, above the horizon and unoccluded (raycast against non-trigger colliders and renderer bounds). Report % of the lap with ≥ 1 landmark ahead, and list the arc ranges with none ("blind stretches"). Log it in the build log | 25 | `TV_BASE` audit numbers in `OVERNIGHT_LOG` |
| 0.3 | **Far silhouette band.** `TrackViews.Band(name, center, rMin, rMax, angle0, angle1, crest(θ), colourLit, colourShade, fogFrac)` generalises `B05Grid`. It outputs one merged mesh with vertex colour (top-lit gradient, sun-side tint) and uses a new **`Sunscar/FarSilhouette`** shader: unlit plus vertex colour, a fog factor applied in the shader with a per-material extra-fog bias, no shadow cast or receive, no probes, `ReflectionProbeStatic` off. Also `TrackViews.Skirt(radius, height, colourBottom)`: an open cylinder with a vertical alpha gradient from the fog colour to transparent, drawn after the skybox (queue `Transparent-50`, ZWrite off), which hides ground-plane edges | 35 | 1 test band on Savanna (off by default) |
| 0.4 | **Height fog pass.** A HLSL fullscreen shader `Sunscar/HeightFog` used by URP's built-in **Full Screen Pass Renderer Feature**, added to `PC_Renderer`, `PC_Medium_Renderer` and `PC_Low_Renderer` (Low: disabled), at injection point **before transparents** (so spray, the plume and particles draw on top unfogged). It reconstructs world position from depth and applies `density · exp(−(y − base)/falloff)` integrated along the ray, plus a sun inscatter tint `pow(saturate(dot(viewDir, sunDir)), 8)`, plus an optional single AABB "local volume" (for the VF spray). It skips sky pixels (raw depth at far) except a 2° horizon blend. Parameters are global shader properties set by a tiny runtime `TrackAtmosphere` MonoBehaviour (in `Assets/SunscarRun/Scripts/Core/`) whose values each track build writes. **Kill switch:** a `TrackAtmosphere.enabled` toggle, and the feature off on Low | 35 | Mbare A/B GPU cost; **budget ≤ 0.4 ms at 1080p**; if it is over, ship with the distance tint only and file it |

- **Done when:**
  - the 4 baseline sets and the audit are logged;
  - the Band, Skirt and fog code compiles, with the fog feature active and set to neutral (density 0) on all tracks;
  - Race3Laps passes on Savanna and Mbare.
- **If over time:** 0.4 moves to the start of TV-MB, and the other batches use exp² only for that day.

### TV-MB: Mbare (≤ 120 min)

| Order | Change | Min |
|---|---|---|
| 1 | MB-L1 light + fix `B05ToSun` + ambient | 20 |
| 2 | MB-G1 grade | 10 |
| 3 | MB-H1 two bands + skirt | 25 |
| 4 | MB-A1 fog settings | 10 |
| 5 | MB-W1 CBD weenie (audit first) | 20 |
| 6 | MB-R1 far roofscape | 20 |
| 7 | MB-K1 Kopje scale, MB-S1 smoke (if time) | 15 |

- **Captures:** `TV_MB_*` (6 shots) and the regression set (§2.1).
- **Audit:** landmark-ahead ≥ 80 % of the lap.
- **Perf:** §2.1 budget.

### TV-SV: Savanna (≤ 120 min)

| Order | Change | Min |
|---|---|---|
| 1 | SV-L1 golden hour (+ `B05ToSun`, ambient, fallback test) | 25 |
| 2 | SV-G1 grade | 10 |
| 3 | SV-H1 escarpment smooth + envelope + hero dome + fog colour | 30 |
| 4 | SV-A1 haze | 10 |
| 5 | SV-M1 groves and ridge silhouettes, grass wings | 25 |
| 6 | SV-D1 herd and dust sheet, SV-C1 cumulus (if time) | 15 |

- **Captures:** `TV_SV_*` (5) plus regressions.
- **Audit:** ≥ 85 %.

### TV-VF: Victoria Falls (≤ 120 min)

| Order | Change | Min |
|---|---|---|
| 1 | VF-P1 plume cards (audit before and after) | 25 |
| 2 | VF-W1 woodland windows | 15 |
| 3 | VF-H1 band + skirt | 15 |
| 4 | VF-A1 gorge and local spray fog | 20 |
| 5 | VF-G1 dry global grade + wet local Volume | 15 |
| 6 | VF-S1 sky clouds and fog colour | 10 |
| 7 | VF-B1 Big Tree reveal + tyre-wall band | 10 |

- **Captures:** `TV_VF_*` (7) plus spec S1, S3, S5, S7 plus regressions.
- **Audit:** plume visible ≥ 80 %.
- Do not touch A133 (S8 aerial) here.

### TV-CT: Cape Town (≤ 120 min)

| Order | Change | Min |
|---|---|---|
| 1 | CT-L1 light + fix `CtToSun` + ambient | 20 |
| 2 | CT-G1 grade | 10 |
| 3 | CT-S1 open the sea on Chapman's and the Waterfront (then run `Verify.OutOfBounds`) | 35 |
| 4 | CT-H1 ridge, fog colour, sea skirt | 20 |
| 5 | CT-F1 Harbour Bend postcard (audit, clear occluders) | 20 |
| 6 | CT-B1 Bo-Kaap frame, CT-T1 switchback slope (if time) | 15 |

- **Captures:** `TV_CT_*` (6) plus regressions.
- **Audit:** ≥ 80 %.
- **Gate:** OutOfBounds must pass 4/4.

### TV-R: review gate (≈ 60–75 min, reviewer, fresh Editor)

1. Re-capture all `TV_*` shots and the regression set (`FINAL_*` ids listed per track, plus `RV_R13_*` chase frames,
   plus VF S1/S3/S5/S7). Put each next to its `TV_BASE_*`.
2. Score each TV shot 1–10 against the per-change acceptance lines. A track passes at a **mean of at least 7.5 with no
   TV shot below 6.5**, and no regression shot dropping more than 0.5 from its FINAL verdict.
3. Tests: Race3Laps on 4/4 tracks, OutOfBounds, MenuFlow, Hud, Cameras, NameTags; console 0 errors.
4. Build the app with `BuildPlayer.Mac`, then run player perf (`-perfAuto -perfSeconds 35 -gfx medium`, AC, owner app
   closed). Budgets:

   | Track | GPU p95 | Hitches > 25 ms / 35 s |
   |---|---|---|
   | Mbare | ≤ 15.3 ms | ≤ 1 |
   | Savanna | ≤ 15.0 ms | ≤ 1 |
   | VF | ≤ 15.4 ms | ≤ 2 |
   | CT | ≤ 15.2 ms | ≤ 5 |

   Every track must hold 60 fps and p95 16.7 ms.
5. **Menu cards:** replace `Assets/SunscarRun/Resources/UI/TrackShots/{mbare,savanna,vicfalls,capetown}.jpg` with the
   best accepted TV shot per track (HUD off, 16:9 crop to 392 × 220 aspect, jpg ≤ 120 KB). Suggestions: TV-MB-3 (CBD
   at the end of Musika), TV-SV-1 (golden grid), TV-VF-1 (Rim Straight rainbow), TV-CT-2 (Harbour Bend postcard). The
   current cards are mid-corridor frames with no landmark (Mbare, VF), so this is a cheap, Forza-like gain on the
   first screen the player sees.
6. **Send-backs:** a TV-FIX slot (≤ 60 min), then a re-check of only the failed shots.

---

## 4. Risks and notes

- **Bloom with a low sun.** A sun at 14–26° comes into frame more often. `RW1Bloom` has a clamp; check every TV shot
  that faces the sun. VICFALLS_SPEC §3.8 already says: raise the pitch to 24–26° if bloom hurts corner reading.
- **Road readability at golden hour.** Long shadows across the tar can hide the kerbs. The kerbs and braking boards
  must stay readable (SAD P14). If they do not, raise the pitch 3–4° on that track before touching exposure.
- **The fog pass and the transparent stack.** Injecting before transparents means the falls curtain (transparent) and
  the plume are not fogged by the pass. That is intended. Opaque basalt behind them is fogged. Verify spec S3 still
  shows "no bottom edge".
- **HDRI sun mismatch.** `matchElevation = false` leaves the HDRI's painted sun at its own elevation. Keep it behind
  the camera on hero shots, or hide it with lower bloom. Never show two suns.
- **Geography cheats** (CBD bearing, Lion's Head bearing): these are allowed for views, as Forza's condensed maps do
  (P1). Note each one in the build log as `[cheat]`, as VICFALLS_SPEC does.
- **Disk.** No downloads. New meshes are generated and small: each band is about 10–30k verts saved via `SaveMesh`.
- **Respect** (TERRAIN_RESEARCH §1.8, §3.8): smoke columns are cooking fires, not rubbish fires. The minaret is
  distant and never in a crash zone.

---

## 5. Sources

Racing and level design:
- https://gamedeveloper.com/design/racing-level-design-the-rally-case
- https://www.gamespot.com/articles/midnight-club-ii-designer-diary/1100-2911351/
- https://gamedeveloper.com/design/composition-in-level-design
- https://www.gamedeveloper.com/art/applying-the-elements-of-design-and-principles-of-design-in-level-art
- https://boingboing.net/2009/03/27/gamedesign-lessons-f.html/amp
- https://www.above-the-garage.com/wienies/
- https://tancoque.design.blog/

Composition and atmosphere:
- https://80.lv/articles/001agt-crafting-grand-well-balanced-environments
- https://80.lv/articles/environment-design-modularity-color-composition/
- https://80.lv/articles/the-creation-of-horizon-chase
- https://www.britannica.com/art/aerial-perspective
- https://eclecticlight.co/2015/04/23/making-space-4-aerial-perspective/
- https://www.digitalcameraworld.com/au/features/when-is-the-golden-hour-and-why-is-it-called-that
- https://dev.to/picstack/golden-hour-mastery-why-the-first-and-last-hour-of-sunlight-transforms-ordinary-scenes-j46

Forza, Gran Turismo and skies:
- https://news.xbox.com/en-us/2021/07/26/exploring-the-biomes-and-seasons-of-forza-horizon-5/
- https://www.trustedreviews.com/news/how-forza-horizon-5-created-such-a-realistic-mexico-4172043
- https://videogameschronicle.com/news/forza-horizon-5s-art-team-explains-how-it-got-the-skies-to-look-so-realistic
- https://gdcvault.com/play/1024091/contactUs (FH3 HDR time-lapse skies, GDC 2017)
- https://www.inkl.com/news/how-forza-horizon-4-raced-to-the-heart-of-britain
- https://news.xbox.com/en-us/2022/06/12/the-all-new-forza-motorsport-is-the-most-technically-advanced-racing-game-ever-made/
- https://www.gtplanet.net/pd-gdc2023-skysim-presentation-20230425/

Unity and URP:
- https://docs.unity3d.com/Manual/urp/renderer-features/renderer-feature-full-screen-pass.html
- https://github.com/unitycoder/urpfog
- https://docs.unity3d.com/Manual/urp/post-processing-color-lookup.html
- https://learn.unity.com/course/unity-color-lookup/tutorial/applying-color-lookup
- https://docs.unity3d.com/Packages/com.unity.industry.toolkit@3.0/manual/create-impostors.html

Places:
- https://www.excursionmania.com/ttd/5472/the-kopje-blg-5472
- https://theworld.org/stories/2017/03/10/jacaranda-time-zimbabwe
- https://en.wikipedia.org/wiki/Balancing_rocks_of_Zimbabwe
- https://www.bradtguides.com/?p=18994
- https://www.heraldonline.co.zw/matopos-the-unparalleled-gem/
- https://www.esa.int/ESA_Multimedia/Images/2020/03/Victoria_Falls
- https://www.responsibletravel.com/holidays/botswana-and-zimbabwe/travel-guide/best-way-to-see-victoria-falls
- https://www.weather.com/news/weather/news/2023-03-08-weather-words-tablecloth
- https://sites.calvin.edu/mkh2/za2009/the_effect_of_a_southeaster.html
- https://www.nationalgeographic.com/photo-of-the-day/photo/table-mountain-fog
- https://www.capetown.travel/place/bo-kaap/
- https://theculturetrip.com/africa/south-africa/articles/in-photos-the-colours-of-bo-kaap-cape-town

No game images were downloaded or embedded. Forza and GT are described and linked only.
