# Roads plan: diagnosis and rebuild (D9/D10, owner priority)

**Owner request:** "the Mbare road is showing glitches". The owner wants roads that look good.

**Status (2026-11-29):** research and staging only. Nothing under `Assets/` or `AgentScripts/BuildScene.cs` was changed.

Staged files, in `AgentScripts/Staging/Roads/`:

| File | What it is |
|---|---|
| `road_audit.py` | Offline geometry audit, no Unity needed. It re-implements BuildScene's centrelines and width tables for all 4 tracks, and ports `System.Random(1907)` exactly so the Mbare marking placement matches. |
| `audit_report.txt`, `audit_out.json`, `svg/*_folds.svg` | Output from the last audit run. |
| `RoadGen.cs` | The proposed road generator. It builds one welded, chunked road mesh per track. Paint is a submesh. Curbs are ramped. Colliders share boundary vertices. |
| `RoadExtras.cs` | URP decal helper (`RoadDecals`) and a per-wheel jitter probe (`RoadJitterProbe`). |
| `check.sh` | Compiles both C# files with Unity's bundled Roslyn (C# 9, Editor and player defines), then runs the audit. The last run printed **COMPILE OK** and **AUDIT OK**. |

**Coordination:** `docs/HD_VISUALS_PLAN.md` was published while this plan was being finished, and this plan follows it:
- **Materials and MSAA belong to HD_VISUALS_PLAN.** It sets MSAA 4× + SMAA Low (§2.2), the PBR sets per surface and their tilings (§4: Mbare road and run-off on asphalt_street_worn at 4.04 m), and a metre-UV rewrite.
- **This plan owns road geometry, markings, curbs, colliders and the curb-stripe base texture.**
- **One conflict, G1:** HD §4 keeps the procedural kerb stripe as the base map. That stripe must stop being a point-filtered 2×2 texture, or the mip band remains. P0.1 below fixes it.

Nothing was downloaded for this plan.

---

## 1. How the roads are built today

The Mbare builder is `BuildScene.Mbare` (around lines 1783–2160). Its helpers are `MbCentreline`, `MbVal`, `RibbonV` and `WallV`.

**Centreline:**
- A closed Catmull-Rom through 33 control points, with 200 points per segment.
- Resampled to about 2 m: 947 samples. On long straights the spacing reaches 3.4 m, because there are only 200 points per 300 m segment.
- Width, curb and run-off come from the sector table, lerped linearly over 25 m at each sector boundary.

**What gets stacked at each sample:**

| Height (y) | Layer | How it is built | Collider |
|---|---|---|---|
| 0.000 | Red-earth ground | One 1600 m quad, plus a BoxCollider | yes |
| 0.030 | Road | `RibbonV` | yes |
| 0.030–0.040 | Repair patches | 1 cm `Box` cubes, 21 of them | no |
| 0.040 | Run-off / verge | `RibbonV` per run | yes |
| 0.042 | Edge lines, centre dashes | Ribbons and quads | no |
| 0.034–0.046 | Manholes | Flattened cylinder primitives, 30 of them | no |
| 0.040–0.050 | Zebra, start line, grid marks | 1 cm `Box` cubes | no |
| 0.050 | Skid quads on road | Hit point 0.03 + `SkidmarkManager.lift` 0.02 | n/a |
| 0.060 | Curbs | Flat `RibbonV` with a 2×2 point-filtered stripe texture | yes |
| 0.060 / 0.080 | Skid quads on run-off / on curb | Hit point + 0.02 | n/a |
| 0.080+ | Braking line (D6) | Raycast height + 0.05 | n/a |

Savanna, Victoria Falls and Cape Town reuse `RibbonV` with the same heights.

**Depth buffer:** URP 17 uses a 32-bit float depth buffer with reversed Z on Metal. Android and Switch use D24 (see §3.5). Camera near planes are 0.2 / 0.1 / 0.05 (chase / hood / cockpit). The far plane is 1400–1800.

**Anti-aliasing and filtering:** `PC_RPAsset` has MSAA off (`m_MSAA: 1`). The camera uses SMAA. Anisotropic filtering is Forced On, which raises levels 1–9 to 9.

## 2. Mbare glitch diagnosis

All locations are in lap metres from the S/F line, followed by world (x, z). Numbers come from `road_audit.py --track mbare`, using the screenshots and the code as evidence.

### Ruled out

**Folds on the inside of corners: none on Mbare.**
- The tightest radius is 15.6 m, at lap 1723 m (Flats/ZESA, (-292, 179)). The inside stack (road + curb + run-off + wall) there is 9.1 m.
- The worst inner margin anywhere is +6.5 m.
- The T12a log said "inside-wall fold check: 2 samples with −0.2 m". That was a **sign bug in the check**:
  - `BuildScene.cs:1835–1838` treats `Vector3.Cross(b-a, c-a).y > 0` as "turning left". In Unity's axes, a left turn gives a negative y, so the check measured the **outside** wall.
  - At the Matapi hairpin (lap 518 m, R 20.5 m) the outside stack is 6.5 + 1.2 + 12 + 1.0 = 20.7 m. That gives exactly the −0.2 m in the log.
  - The outside of a bend cannot fold, so nothing was wrong. But the real inner check never ran.
  - Fix: flip the sign. `RoadGen.SignedCurvature` documents the convention.

**Depth-precision z-fighting between layers at different heights: not the cause.** For a horizontal layer seen from eye height h at ground distance d, the separation along the view ray is about dy·d/h.

| Example (cockpit cam, d = 300 m) | Value |
|---|---|
| 2 mm gap, measured along the ray | 0.57 m |
| D24 depth resolution (worst case, near 0.05) | 0.11 m |
| D32F reversed-Z resolution (Metal default) | 0.00004 m |

Layers that are a few millimetres apart do not fight.

**Loop-closure gaps: none.**
- The ribbons reuse sample 0 to close the loop. The shortest segment is 1.74 m, at lap 2030 m.
- The road texture's V coordinate jumps by 0.83 of a tile at the S/F line, but the 1.2 m start-line box hides it.
- The curb phase error at the S/F line is 0.99 of a tile, which is visually seamless.

### Real glitches, roughly in order of how visible they are

| # | Glitch | Where | Root cause |
|---|---|---|---|
| G1 | **Curb stripes collapse into a flat salmon band partway down every straight, with a hard line that moves with the camera.** It shows in the zoomed crop of `P23_mbare_robots.png` and on the left of `T12b_jacaranda`. | Every curb from about 40–60 m ahead of the camera. Same on every track. | `matCurb` uses a **2×2 point-filtered texture with mipmaps** (`Tex(... point:true)`, `BuildScene.cs:1859` and `:1576`). The second mip is 1×1, the average of red and white, which is pink. Point filtering switches mips with a hard edge. The jersey (4×4) and checker (8×2) textures pop the same way. Close up, the stripes stair-step, because a 2-texel texture is magnified about 50× with point filtering. |
| G2 | **Uneven centre dashes**: 117 of 2 m, 49 of 3 m, 61 of 4 m and 12 of 5 m, against a 3 m spec. The pattern stutters and looks like flicker at speed. | The whole lap (239 dashes). | `BuildScene.cs:1963` decides at each **sample** (spaced 2–3.4 m) whether `s0 % 9 < 3`, then draws whole sample-to-sample quads. Dash length is whatever the sampling happens to give. |
| G3 | **Thin flickering seam at the inner edge of every curb**, a road-to-curb step with **no side face**. | Both curbs, the full lap. Worst at grazing angles 15–60 m ahead. | Road at 0.03 and curb at 0.06 meet at the same lateral offset with nothing in between. A ray dropping through that 3 cm gap goes under the curb, whose underside is back-face culled, and hits the red-earth ground at y = 0. On screen the gap is 0.5–1.5 px, so it shimmers. The curb-to-run-off edge (0.06 to 0.04) is a second, open 2 cm step. |
| G4 | **Exactly coplanar skid marks**: skid quads at 0.050 equal the tops of the zebra, start-line and grid-mark boxes (also 0.050). Launch wheelspin lays marks right on them, so they flicker every race start. | S/F lap 0; grid boxes at x −160…−200; zebra at lap 1034 m (18, 385) in the Market Chicane. | Skid lift is 0.02 (`SkidmarkManager.cs:15`). Box centres are at 0.045 with 0.01 thickness (`BuildScene.cs:1986`, `:2034`, `:2090`). The skid material has ZWrite off and ZTest LEqual, so equal depth flickers. Separately, skids on the run-off sit at 0.06, equal to the curb, when a 0.28 m skid quad straddles the curb's outer edge. |
| G5 | **Run-off and wall kinks of 14–19°**: the run-off edge and wall turn abruptly at both ends of each 25 m width lerp. | The worst six are listed under this table. Every hairpin entry and exit. | `MbVal` is a piecewise-linear lerp, so its slope jumps at both ends. Lerping runR from 2 m to 10–12 m over 25 m gives a slope change of about atan(0.4), roughly 20°. |
| G6 | **Repair patches and manholes look like stickers.** They are 1 cm boxes and cylinders with lit side faces and flat colour, no blend. Two manholes sit on a centre dash. Seven patches cut through centre dashes or edge lines and sit 2 mm under the paint. | The patches are listed under this table. | Box and cylinder primitives (`BuildScene.cs:2001`, `:2010`). They are not decals. |
| G7 | **WheelCollider pop at curbs and run-off**: 3 cm up onto the curb, 2 cm down to the run-off. The Unity docs say a wheel "is likely to clip and then pop up only as the center line crosses the step". | Every curb strike, especially Market Chicane (lap 950–1100) and the hairpins. | Three separate MeshColliders at different heights. There is no ramp. |
| G8 | **Asymmetric zebra crossing**: 9 stripes with a 0.5 m margin on the left and 1.0 m on the right. | Lap 1034 m. | Stripe count is `floor((2hw-1)/1)` and placement starts at `-hw+0.75`. |
| G9 | **Flat-looking road.** The asphalt is a 64×64 noise texture whose U stretches across the full 10–14 m width, tiled every 12 m. There is no normal map, no roughness variation and no wear. It reads as a black void (`P23_mbare_*`). | Everywhere. | Placeholder materials. |

**G5, the worst Mbare kinks (run-off edge and wall):**

| Lap (m) | Kink | Sector |
|---|---|---|
| 1408 | 19.1° | Kombi to Jacaranda |
| 1537 | 18.7° | Jacaranda to Flats |
| 1433 | 17.6° | |
| 1563 | 16.3° | |
| 1827 | 14.8° | Flats |
| 397 | 14.3° | Musika to Matapi |

**G6, patches that overlap paint:**

| Lap (m) | Overlaps |
|---|---|
| 64, 211, 776, 838, 919, 1063 | Centre dash |
| 715 | Edge line, at (153, 116) |

**The same audit on the other three tracks:**
- **Savanna** has a **real fold**: the inner wall's far face folds at lap 574 m, (42, 68), in the R 21 m right-hander. Savanna also has G1, G3, G4 and G7.
- **Victoria Falls** has no folds. It has wall kinks of 10–15° (Rainforest, Falls View, Bridge Approach). Wall thickness switches without a transition at Mopane and Big Tree, giving a 0.4 m step.
- **Cape Town** has no folds. It has kinks of 11–15° (Chapman's, Table Mountain, Bo-Kaap, Harbour). Its shortest segment is 0.50 m, at lap 2585 m, the Catmull-Rom closing segment. Its curb V-phase is 0.54 of a tile, so the curb stripes visibly break at the S/F line.

## 3. Research digest

The research ran through a sub-agent. It opened three pages itself, marked [opened] below. The rest come from search-result summaries and should be confirmed before relying on them.

### 3.1 Spline road tools

**Unity Splines `SplineExtrude`** [opened], https://docs.unity3d.com/Packages/com.unity.splines@2.8/manual/extrude-component.html
- It offers Road and Spline Profile shapes, segments per unit, and collider updates.
- It does not handle width-varying UVs, and Unity's own `LoftRoadBehaviour` sample has a won't-fix UV bug with uneven widths: https://issuetracker.unity3d.com/issues/uv-coordinates-are-incorrectly-generated-when-width-is-uneven-and-low-segmentation-is-used
- Conclusion: generate the mesh ourselves. Use Splines only for authoring, if at all.

**EasyRoads3D** (manual mirror): https://nlp.fi.muni.cz/aiproject/ui/hutta_peter2019/pa026-project/Assets/EasyRoads3D/html/general_settings.html
- It keeps resolution up in bends with an angle threshold of about 5.
- Extra UV channels go in UV4.
- Crossings are prefabs.

**Other tools:**
- Road Architect is unmaintained: https://github.com/MicroGSD/RoadArchitect/wiki/Documentation
- CiDy 2 builds roads in the Editor only: https://assetstore.unity.com/packages/tools/level-design/cidy-2-55298

### 3.2 Tight corners

**The theory:** an offset curve folds wherever the local radius is smaller than the offset. The standard fix is to trim or clamp the offset there.
- https://gershon.cs.technion.ac.il/papers/offset_crv_trim.pdf
- https://web.mit.edu/hyperbook/Patrikalakis-Maekawa-Cho/node220.html

**What other tools do:** BeamNG's documentation tells authors to reduce curvature where the road overlaps itself: https://documentation.beamng.com/world_editor/tools/road_architect/troubleshooting

**What RoadGen does:**
- It caps the inner wall's far face at 0.85·R.
- It runs an un-fold pass that checks the forward ratio of every edge.
- It then applies a **morphological opening** (min-filter, then raised-cosine smoothing) to the run-off. The result is a smooth bay, never a notch, and never wider than the input.

### 3.3 Cross-section

**Crown:**
- Typical road crown is 1.5–2% (https://www.txdot.gov/manuals/des/rdw/chapter-4--basic-design-criteria/4-10-cross-sectional-elements/4-10-4-pavement-cross-slope.html).
- RoadGen defaults to 1%, which puts the crown 5–7 cm above the edges on a racing surface.

**Kerbs:**
- F1 "sausage" kerbs are up to about 12 cm, behind wide low kerbs: https://www.autosport.com/f1/news/the-problem-sausage-kerbs-continue-to-cause/10339787/
- Road rumble strips are 6–13 mm: https://highways.dot.gov/safety/rwd/keep-vehicles-road/rumble-strips/design-construction
- RoadGen uses a 3.5 cm curb that ramps up over 0.25 m on the inside and down over 0.10 m on the outside.
- Rumble stays visual: a stripe texture plus a normal map, and the existing RumbleFeedback for feel. Sawtooth collision geometry would make the WheelCollider jitter.

**Verge blending:** no source was found. The plan is vertex colour (RoadGen writes colour R, §5) blended with a height-blend Shader Graph.

### 3.4 Markings in URP

**URP Decal Renderer Feature, Unity 6.3** [opened], https://docs.unity.com/en-us/engine/6000.3/manual/visual-effects/decals/renderer-feature-decal/reference
- The **DBuffer** technique needs a depth-normal prepass and does not run on OpenGL.
- The **Screen Space** technique is the cheaper option on tile-based GPUs, and has a Max Draw Distance setting.
- **Use Rendering Layers** forces the depth-normal prepass.

**Mesh decals:** a Decal Shader Graph on a mesh gets View Bias or Depth Bias. Unity treats z-fighting at the same position as expected and says to raise the bias.
- https://docs.unity3d.com/Manual/urp/decal-shader-graph-reference.html
- https://issuetracker.unity3d.com/issues/urp-decal-produces-z-fighting-with-parallel-surfaces-when-the-decals-material-uses-a-normal-from-height-node

**ShaderLab `Offset -1, -1`:** https://docs.unity3d.com/6000.5/Documentation/Manual/SL-Offset.html

**Choice:**
- Lines and dashes become a paint submesh on the road's own vertices. There is no overlap, so no z-fighting and no decal cost.
- The few one-off markings become URP decals: zebra, start line, grid boxes, patches, manholes, puddles.

### 3.5 Depth

- Unity uses reversed Z on DX11/12, Metal and consoles: https://docs.unity3d.com/ScriptReference/SystemInfo-usesReversedZBuffer.html
- URP 17's default depth format is D32 float on everything except Android and Switch (D24): https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.0/api/UnityEngine.Rendering.Universal.DepthFormat.html
- Why reversed Z helps: https://www.reedbeta.com/blog/depth-precision-visualized/
- Surfaces that are exactly coplanar fight whatever the precision. That is G4.

### 3.6 Filtering and anti-aliasing

- Anisotropic filtering is "typically for road textures": https://docs.unity3d.com/ScriptReference/Texture-anisoLevel.html
- URP's anti-aliasing page: https://docs.unity.com/en-us/engine/6000.3/manual/render-pipelines/universal-render-pipeline/anti-aliasing
  - MSAA fixes edges of thin geometry but not aliasing inside a texture.
  - SMAA alone leaves the 0.15–0.2 m lines crawling.
  - The project renders Forward+, so MSAA is allowed.
- UVs: V = arc length × (round(L/P)·P / L), so the lap closes on a whole period P (RoadGen sets `vScale`).

### 3.7 Wear, chunking and level of detail

- rFactor 2 keeps separate RaceGroove (rubbered-in line) and marbles layers: https://www.studio-397.com/wp-content/uploads/2016/12/rF2_Track_Technologyv3.pdf
- MotoGP uses a fixed-size pool of skid geometry: https://www.shawnhargreaves.com/blog/motogp-skidmarks.html
- Split long meshes into chunks so frustum culling can skip them: https://github.com/artnas/Unity-PMS
- RoadGen makes chunks of 100 m and writes a racing-line wear mask into vertex colour R.

### 3.8 Physics

**WheelCollider is a single raycast**, so geometry must be as smooth as possible. Steps cause pops [opened]: https://docs.unity.com/en-us/engine/current/manual/physics-section/physics-overview/collision-section/collider-shapes/wheel-colliders/introduction

**Advice from the 2019 docs:** build a separate, smooth collision mesh: https://docs.unity3d.com/2019.2/Documentation/Manual/class-WheelCollider.html

**Weld seams:**
- https://discussions.unity.com/t/discontinuity-on-mesh-collider-seams/99193
- Cooking options: https://docs.unity3d.com/ScriptReference/MeshColliderCookingOptions.html

**Mesh-edge contact fixes:** these matter for car bodies and walls, not for wheel raycasts.
- https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/physics/contactmodifyevent
- https://docs.unity3d.com/Packages/com.unity.physics@1.4/manual/ghost-collisions.html

## 4. Prioritised fix list

Work in this order. Each item lists its acceptance check. P0 and P1 are Mbare first, then the same builder call on the other three tracks.

### P0: quick fixes, no new generator (15–30 min, any track)

1. **Curb, jersey and checker textures (G1).**
   - Make the stripe textures at least 64 px along the stripe direction, Bilinear, with mipmaps (stop using `point:true`).
   - Or use `HDStaging/textures/kerb_painted_concrete` (§5) tinted by a stripe mask.
   - Set curb V tiling so the lap closes on a whole number of stripes.
   - Check: no visible band at any distance in the 1920×1080 captures (§6.4).
2. **Skid lift (G4).**
   - Set `SkidmarkManager.lift` to 0.012.
   - Until P1 lands, also raise the zebra, start-line and grid boxes to a centre of 0.047 (top 0.052).
   - Check: no coplanar pairs in the layer table (`road_audit.py` prints them).
3. **MSAA 4× + SMAA Low** (G1–G3 shimmer). This is already step 1 of HD_VISUALS_PLAN §2.2. Do not duplicate it here: just confirm it has landed before judging the road captures.
4. **Fix the inner-fold check sign** (`BuildScene.cs:1838`, `inside = cr > 0 ? 1 : -1`). Make it **throw** if a fold is found.

### P1: rebuild the road surface with RoadGen (Mbare, then Savanna, Victoria Falls, Cape Town)

5. **Replace** the following with one `RoadGen.Build` + `RoadGen.Instantiate` call:
   - the Road, Curb L/R, RunOff/Verge ribbons
   - the edge lines and centre dashes

   What RoadGen does:
   - One cross-section grid of 16 columns: wall foot, curb (outer, top-outer, top-inner), road edge, edge line (outer, inner), dash, mirrored.
   - Rows at every sample, plus exact rows at every dash start and end, so dashes are exactly 3 m (fixes G2).
   - Paint is **submesh 1** over the same vertices. Nothing is stacked (fixes G4, G6 for paint).
   - The curb inner edge sits at road height and ramps 3.5 cm up over 0.25 m. The outer edge is flush with the run-off. There are no open risers (fixes G3 and G7).
   - The road has a 1% crown.
   - The run-off is opened (min-filter + raised-cosine, 15 m). There are no kinks, and walls never move outward (fixes G5). The audit shows Mbare's run-off and wall-face kinks of 14–19° all fall below 4° (the audit threshold), with **+0.000 m** widening. The only kinks left are the wall-type changes (jersey to tyre), where it is a different wall object anyway.
   - Inner offsets are clamped to 0.85·R, with an un-fold pass. This fixes Savanna's real fold at lap 574 m (audit "after": 0 folds).
   - V is metre-based and closes on a whole period. Normals are computed from the global grid, so there are no lighting seams between the 100 m chunks.
   - Colliders: one MeshCollider each for Road (including paint), Curb L, Curb R and each RunOff/Verge run. They are cut from the same grid, so boundary vertices are identical, and use the cooking options Weld + Clean + FastMidphase. `Surface` is attached through the `onCollider` callback with today's grip values.
   - **Walls must use `out.faceL[i]` / `out.faceR[i]`** in place of `WallFace(i, side)` for the wall offset. Also pass them to the overlap check and to `MbDress` through the existing `WallFace` lambda: `float WallFace(int i, int side) => side < 0 ? rg.faceL[i] : rg.faceR[i];`. The opening never widens anything, so scenery keep-out stays valid.
   - **AI is unaffected:** `hw[]` and `curb[]` are passed through unchanged, so `trackPath.halfWidth`, `racingLine.halfWidths` and `TrackPath.points` are bit-identical. `trackPath.wallOffset` can only shrink, and the audit shows the minimum is the unchanged 1.2 m chicane run-off.
   - **Watch the grid spawn:** the crown raises the road by up to 7 cm at the centreline. Spawn cars from a downward raycast, as BrakingLine already does, or set `crown = 0` for a first pass.

   Sketch of the call, inside `Mbare()` after the hw/curb/runL/runR arrays:
   ```csharp
   var rg = RoadGen.Build(new RoadGen.Input {
       centre = center, hw = hw, curb = curb, runL = runL, runR = runR,
       thL = Enumerable.Range(0, n).Select(i => Thick(i, -1)).ToArray(), thR = Enumerable.Range(0, n).Select(i => Thick(i, 1)).ToArray(),
       verge = (i, side) => MbSectors[sector[i]].run == MbRun.Verge,
       dashFirst = 20f, racingLat = null /* fill after racingLine.Init() if wear is wanted */ });
   log.AppendLine(rg.report);
   string bad = RoadGen.Validate(rg); if (bad.Length > 0) throw new System.Exception("RoadGen: " + bad);
   RoadGen.Instantiate(rg, trackRoot, new[] { matRoad, matLine, matCurb, matRunOff, matVerge }, (m, nm) => SaveMesh(m, "Mb" + nm),
       (go, reg) => { var su = go.AddComponent<Surface>(); /* road 1/1/0, curb 0.92/0.97, run-off 0.95, verge 0.70/0.75/0.4 + dust, as today */ });
   ```
6. **Decals for one-off markings (G4, G6, G8).**
   - Add a **Decal** renderer feature to `PC_Renderer` with the Screen Space technique, Max Draw Distance 250 m and no rendering layers. On Mobile, D24 and tile-based GPUs, Screen Space is also the recommended technique.
   - Replace the zebra (one decal with a striped texture, symmetric), start line, grid boxes, repair patches and manholes with `RoadDecals.Flat`.
   - Optionally add oil stains and puddles.
   - Decal materials use `Shader Graphs/Decal`, with alpha-blended edges and a normal map for patches.
7. **Racing-line wear (G9).**
   - After `racingLine.Init()`, pass `racingLat[i]` (the lateral offset of the line at sample i) and rebuild.
   - RoadGen writes colour R as exp(−d²/2σ²) with σ = 1.1 m.
   - A small Shader Graph asphalt (Lit plus a lerp to a darker, smoother "rubbered" colour by vertex colour R) shows it. Until that shader exists, the data costs nothing.

### P2: materials (with HD_VISUALS_PLAN)

8. **Asphalt:** follow HD_VISUALS_PLAN §4.
   - Mbare: `asphalt_street_worn` at 4.04 m.
   - The other tracks: `asphalt_track`.
   - RoadGen's metre UVs take the tiling directly.
   - Later, add a macro variation (second sample at 1/40 tiling) so the repeat breaks up.
9. **Curb:** `kerb_painted_concrete` normal/rough/AO, with the albedo multiplied by a 2-stripe red/white mask texture (64×256, bilinear, mipmaps). Stripes are 1 m (Mbare, as today) or 2 m.
10. **Verge and run-off:** `laterite_red` for the Mbare verge and red-earth ground. Run-off uses the asphalt set with a lighter, dustier tint. Blend at the run-off/ground border with the same Shader Graph (vertex alpha), or with a 1 m alpha-faded decal strip.
11. **Paint:** off-white (0.85) and smoothness 0.35 so it does not bloom. Cape Town's left edge line stays yellow (`matYellow`). Because paint is a submesh, Cape Town passes a per-side paint material: split slot 1 into Paint L / Paint R, or tint by vertex colour.

### P3: polish

12. **LOD:** chunks already cull. If profiling shows the road among the top 10 draws, add an LOD1 per chunk that keeps every other row and drops the paint columns, at 150 m and beyond.
13. **Victoria Falls wall-thickness steps:** lerp the wall thickness over 4 m where wall types meet, or cap each run's ends.
14. **Cape Town 0.50 m closing segment:** drop the last resampled point when it is within 1 m of point 0, the same rule as BuildScene's resample.

## 5. HDStaging texture map

**HD_VISUALS_PLAN §4 is the authority.** Use its tilings and its `_BaseColor = palette ÷ albedo mean` rule. The table below only adds what RoadGen needs.

RoadGen's UV0 is already in metres:
- U = signed lateral metres.
- V = arc metres × vScale.

HD's metre-UV rewrite skips any mesh whose u > 1.01, so it skips RoadGen chunks, which is correct. Set the material tiling to 1/tile metres (for example 1/4.04).

The paint submesh (slot 1) and the curb stripe mask are RoadGen's. The rest follows HD.

| Surface | Set in `HDStaging/textures/` | Notes |
|---|---|---|
| Mbare asphalt | `asphalt_street_worn/asphalt_04_*_2k.jpg` | Tile 6 m, roughness 0.75, vertex-R wear makes it darker and smoother |
| Savanna, Victoria Falls, Cape Town asphalt | `asphalt_track/asphalt_track_*_2k.jpg` | Victoria Falls wet run: smoothness +0.25, darker albedo |
| Curb | `kerb_painted_concrete/painted_concrete_02_*` | Multiply by the red/white stripe mask |
| Mbare verge and ground | `laterite_red/red_laterite_soil_stones_*` | Ground tiling about 8 m, plus a macro noise |
| Savanna ground | `grass_dry/withered_grass_*` | |
| Cape Town cobbles | none staged | Keep the procedural texture until the HD plan picks one |
| Jersey and durawall (wall ribbons) | `concrete_precast/precast_concrete_wall_*` | The models are the visual on Mbare. This covers the fallbacks. |

## 6. Acceptance checks a builder can script

1. **Mesh validity:** `RoadGen.Validate(rg) == ""`. It checks:
   - no flipped, steep or degenerate triangles in any chunk;
   - forward ratio > 0 on every column, so no folds;
   - lateral column gap > 0, so no overlapping triangles in the road mesh;
   - first row equals last row, so the loop closes;
   - V at the seam is a whole period.

   Log `rg.report`. Expect a minimum forward ratio > 0.2 and a minimum lateral gap ≥ 0.05 m.
2. **No coplanar layers within 2 cm** under the road surface. Collect every Renderer whose bounds intersect the road corridor and whose world-space top is within 0.02 m of the road surface. After P1 the only ones allowed are the decal projectors and the skid and braking-line meshes. Add this as `Verify.RoadLayers`.
3. **Offline:** `zsh AgentScripts/Staging/Roads/check.sh` must report COMPILE OK and AUDIT OK. In `road_audit.py --after`, every track must show 0 folds and no run-off kink above 4°, except wall-type changes.
4. **1920×1080 captures at the glitch spots**, chase cam and cockpit, before and after:

   | Lap (m) | Spot |
   |---|---|
   | 0 | S/F, with launch skids on the start line |
   | 64 | Patch over the dash |
   | 397 | Musika→Matapi kink |
   | 518 | Matapi apex |
   | 715 | Patch on the edge line |
   | 1034 | Zebra |
   | 1408 / 1433 | Kombi→Jacaranda kinks |
   | 1723 | Tightest radius |
   | 1827 | Flats kink |

   Also capture a 200 m look down Musika Straight (curb mip band, G1). Compare by eye, and save as `Screenshots/RD2_mbare_<lap>_{before,after}.png`.
5. **Wheel jitter:** add `RoadJitterProbe` to the player car for one autopilot lap of Mbare. Pass if every wheel's RMS is < 4 mm and no frame-to-frame step is > 15 mm, curb strikes included. Today's 3 cm curb step should fail this, which makes it a useful baseline.
6. **Regression:**
   - `Race3Laps` passes on all four tracks: all finish, 0 resets, AI median flying lap within ±3% of today's (Mbare 85.0 s).
   - `DecorColliders` passes.
   - `Mbare keep-out` passes (walls only move inward).
   - Console shows 0 new errors.
   - `TrackPath.points`, `racingLine.halfWidths` and `trackPath.halfWidth` are identical before and after. Dump them to a text file and diff.

## 7. Notes and risks

- **Victoria Falls road runs:** it builds wet and dry road as separate runs with different materials. With RoadGen, wet becomes a material choice per row range. Either add a `Slot.Wet`, or swap slot 0 per chunk and split the chunks at the wet/dry boundaries. Not implemented in the stage.
- **Bridge and gorge:** the Victoria Falls bridge deck is under the road ribbon. RoadGen's surface is the same height, so nothing changes there.
- **Curb grip:** curbs become ramps rather than a step, so the `Surface` collider split still works. The wheel ray hits the Curb collider anywhere on the ramp.
- **Skid marks** follow the hit normal. On the ramped curb a 0.28 m skid quad can dip under the ramp's crest. This is cosmetic. Keep lift at 0.012–0.02.
- **Braking line (D6):** it raycasts heights once at Start, so it follows the crown and curb automatically.
- **Precision:** `road_audit.py` uses float64 where C# uses float32. Sample counts can differ by ±1, and positions by less than 1 mm.
