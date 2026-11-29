# HD visuals pass: plan for the builder

Prep for a builder agent. Nothing here has run in Unity. The staged code is in `AgentScripts/Staging/HD/`, and the downloaded assets are in `HDStaging/` (project root, outside `Assets/`). The staged code compiles against the current game scripts, with the CarPaint patch applied, in both the Editor and the player pass (`zsh AgentScripts/Staging/HD/check.sh`).

**First step:** add `HDStaging/` to `.gitignore`. It holds 165 MB of source files. Only the copies that `HDVisuals.ImportAll` makes under `Assets/SunscarRun/Art/HD/` belong in the repo.

## 0. Why the game does not look HD (owner question)

The causes, biggest first. The fix for each is in brackets.

1. **Pixels.** The default player window is 1024×768 (`ProjectSettings.asset` `defaultScreenWidth/Height`, `resizableWindow: 0`). In the Editor, a Game view with **"Low Resolution Aspect Ratios"** ticked, or a scale above 1×, renders at half resolution on Retina. Every Editor capture so far has been taken from that view. [§1, §6.3]
2. **Surfaces.** Road, ground, verges, curbs and walls use 2–256 px textures generated in code (`BuildScene.Tex()/Noise()`). They are colour-only and filtered bilinear or point. There is no normal map, no roughness and no AO. At 1080p the road is a flat tinted plane. [§4]
3. **Light and reflections.** The sky is `Skybox/Procedural`, ambient is Trilight, there are no reflection probes, and there is no baked environment. The car paint, glass and wet road have nothing to reflect except a flat procedural sky. [§3, §4.4]
4. **Edges.** MSAA is off (`m_MSAA: 1`) and the cameras use SMAA only. Fences, poles, kerb edges and car silhouettes crawl. [§2.2]
5. **Shadows.** One 2048 shadow map covers 4 cascades out to 220 m, so the car's own shadow is soft and blocky. [§2.3]
6. Already fine: `macRetinaSupport: 1`, render scale 1, HDR on, Forward+, ACES. Anisotropic filtering is already **Forced On** in the PC quality level (`anisotropicTextures: 2`), and soft shadows are already High.

## 1. Player settings

`HDVisuals.ProjectSettings()` sets all of these. It is idempotent.

| Setting | Now | New |
|---|---|---|
| Default window | 1024×768, not resizable | **1920×1080, resizable** |
| Fullscreen | FullScreenWindow | FullScreenWindow at **native resolution** (`defaultIsNativeResolution`, 2560×1664 on this Mac) |
| Retina | on | on (keep) |

A settings menu with resolution and quality entries is a separate UI task. The build already respects `Screen.SetResolution`.

## 2. URP asset `Assets/Settings/PC_RPAsset.asset` and quality

### 2.1 Changes (made by `HDVisuals.ProjectSettings()`)
- **MSAA 4×** (`msaaSampleCount = 4`), render scale **1**, **HDR on**.
- **Main light shadow 4096**, **4 cascades**, splits **0.05 / 0.15 / 0.40**, which puts the cascade edges at 11 m, 33 m, 88 m and 220 m. The chase camera sits about 6–9 m behind the car, so the car and its shadow land in cascade 0 at about 370 texels/m (about 4× sharper than now). Shadow distance stays 220 m and cascade border 0.1.
- Soft shadows: already supported and already High (`m_SoftShadowQuality: 3`). Its setter is internal, so leave it alone.
- If you see acne on the normal-mapped road, raise depth bias 0.1 → 0.3 first, then normal bias. Check in the Mbare capture.
- Anisotropic: already Forced On. The imported textures also get aniso 8.
- Mobile asset: leave it unchanged.

### 2.2 Anti-aliasing: compare and pick (measure §6.2 for each)

| Option | Edges | Cost on Apple silicon at 1080p | Risk |
|---|---|---|---|
| A. SMAA High only (now) | Good on contrast edges, weak on thin poles and wires, no sub-pixel help | ~0.3–0.5 ms | Crawling thin geometry |
| **B. MSAA 4× + camera AA None** | Best geometric edges, stable in motion | Cheap on the tile-based GPU (resolve stays on tile). Expect +0.5–1.5 ms because URP's opaque-texture copy (`m_RequireOpaqueTexture: 1`) forces a resolve | Normal-map specular shimmer is not covered |
| **C. MSAA 4× + SMAA Low** (recommended start) | B plus cleanup of specular and alpha edges | B + ~0.3 ms | None known |
| D. TAA (camera AA = TAA, quality High) | Smoothest stills, fixes specular shimmer | ~0.5–1 ms, MSAA must be off | **Ghosting on fast cars, thin wires and the HUD-tracked car**. RESEARCH §3.4 advises against TAA for the race camera |
| E. STP at render scale 0.77 | "Performance" preset only | Saves GPU | Same TAA ghosting |

Start with **C**. Set the camera AA in `BuildScene.cs` lines 383 and 1440 to `AntialiasingMode.SubpixelMorphologicalAntiAliasing` with `camData.antialiasingQuality = AntialiasingQuality.Low`, or keep High if the budget allows. If p95 goes over budget, drop to B. Do not ship TAA on the chase camera.

## 3. Sky, ambient, reflections, sun (HDRI-driven)

Four CC0 HDRIs are in `HDStaging/hdri/`. I measured each file's sun position (luminance-weighted centroid of the top 0.01 % pixels) and colours offline.

| Track | HDRI | Res / MB | Sun elevation (HDRI) | Game sun now (pitch) | Sky exposure | Why |
|---|---|---|---|---|---|---|
| Mbare | `kloofendal_38d_partly_cloudy` (Johannesburg highveld) | 2K / 6.4 | **38.1°** | 35° (16:45) | 1.0 | Highveld sky over red-soil koppies, a close match for Harare. Partly cloudy, high contrast |
| Savanna | same file | (shared) | 38.1° | 32° | 1.0 | Same highveld light. The warm cast comes from `Palette.SunLight` and the White Balance +12 that stays in post |
| Victoria Falls | `kloofendal_28d_misty` | **4K** / 24.9 | **28.6°** | 50° | 0.45 | Humid, hazy morning with mist in the valley. The only 4K file, because it is the only one at or under 25 MB |
| Cape Town | `simons_town_road` (False Bay coast road) | 2K / 6.2 | **37.9°** | 27° | 1.5 | A real Cape Town coastal afternoon: clear, deep blue, high contrast |
| (optional) Savanna golden | `plains_sunset` (dry-grass veld) | 2K / 6.7 | 4.0° | — | 0.35 | True golden hour. Only for an evening event with a low key light; at 4° the shadows are very long |

The sun sits at `u ≈ 0.600` in all four files (Poly Haven aligns them), and `HDVisuals.Skies` holds the measured values. Sky average luminance at exposure 1: kloofendal_38d 0.35, misty 0.98, Simon's Town 0.19, plains_sunset 1.23. The exposures above bring the skybox ambient to about 0.3–0.45. Against the existing key-light intensities (1.2–1.35), that is a sky-to-sun ratio of about 1:3–1:4.

`HDVisuals.SkyPass(track)` does the following:
- **Skybox = `Skybox/Panoramic`.** Latitude-longitude, 360°, tint neutral. The HDR is imported as a 2D texture with mipmaps **off** (avoids the seam at u = 0/1), wrap U repeat / V clamp, BC6H, max 4096.
- **`_Rotation`** is solved so that the HDRI sun sits exactly behind the scene's existing directional light azimuth. Shadow directions and track layouts stay as tuned. The formula is derived from the Panoramic shader (longitude = atan2(z, x), u = 0.5 − lon/2π, vertex rotation adds `_Rotation`): `rot = atan2(toSun.z, toSun.x) − (0.5 − u)·360`. Check the first capture: the sun disc or glow must sit where the shadows come from. If it is mirrored, set `HDVisuals.RotationSign = -1`.
- **Sun pitch = HDRI elevation** (`matchElevation`). This changes Victoria Falls from 50° to 28.6° (longer shadows into the gorge, more morning feel) and Cape Town from 27° to 37.9°. Yaw is kept. Set `matchElevation = false` per track if a layout reads worse. Sun colour moves 20–35 % towards the HDRI sun, so the palette's warm key colour mostly stays.
- **Environment lighting:** `ambientMode = Skybox`, `defaultReflectionMode = Skybox` at 256 px.
- **Fog:** colour and density stay as BuildScene sets them (art bible). If the horizon seam shows, lerp `fogColor` 30 % towards the HDRI horizon colour. Measured, normalised: kloofendal_38d `#F1F9FF`, misty `#FFFEFF`, Simon's Town `#BDDFFF`.
- The HDRI's own sun is very bright (peak luminance 4×10⁴–1.4×10⁵). It blooms past the 1.05–1.1 threshold, which suits golden hour. It also shows as a second specular highlight next to the directional light's highlight on the paint. That is physically plausible. If it looks doubled, lower bloom intensity or clamp the HDR in import.

**Reflection probes** (`HDVisuals.Probes()`):
- One **baked** probe every ~110 m along the `TrackPath`: Mbare ≈ 20, the others scale with length. Each sits 1.6 m above the road (car height).
- 128 px, HDR, boxes ≈ 150 m × 60 m, blend distance 12 m, **box projection off**. Probe boxes are axis-aligned, and box projection warps on a curving road. Mbare's street canyon can try it on later.
- Environment renderers get the `ReflectionProbeStatic` flag. Cars, particles, trails and lines are excluded, so the grid cars are not baked into the probes. URP probe blending and box projection are already enabled in the URP asset.
- Baked means zero runtime cost. A real-time player-car probe (RESEARCH #13: 128 px, time-sliced) is a later, separate item.

**Bake** (`HDVisuals.Bake()`): a `LightingSettings` asset per scene with baked GI **off**, realtime GI **off** and auto-generate off, then `Lightmapping.Bake()`. This produces only the ambient SH probe, the default reflection cubemap and the reflection probes, with no lightmaps. Expect seconds per scene. Without this bake, skybox ambient stays black or stale, and `VerifyHD.Scene` catches that (`ambientSH`).

## 4. Integration steps (in order)

1. `.gitignore`: add `HDStaging/`.
2. **Disk:** check `df -h /System/Volumes/Data` (17 GB free at prep time). The import adds about 190 MB under `Assets/` plus the Library cache.
3. **Patch CarPaint** (§5): `patch -p1 < AgentScripts/Staging/HD/patches/carpaint_finish.diff`, then recompile.
4. **Helper:** `script run --file` compiles ONE file. Either:
   - **retrofit (no rebuild):** copy `AgentScripts/Staging/HD/HDVisuals.cs` to `AgentScripts/HDVisuals.cs` and run its entries standalone, or
   - **builder integration:** paste the `HDVisuals` class at the end of `AgentScripts/BuildScene.cs` (its usings are a subset of BuildScene's).
5. `--entry HDVisuals.ImportAll`, run once (~1–2 min). For each set it:
   - copies the colour and normal maps into `Assets/SunscarRun/Art/HD/Textures/<set>/`,
   - packs **rough/AO/metal → `*_mask_2k.png`** (R metallic, G AO, A smoothness = 1 − rough; one texture serves `_MetallicGlossMap` and `_OcclusionMap`),
   - bakes a linear, mean-0.5 **detail map** at 1K (`*_detail_1k.png`, for URP Detail Albedo ×2),
   - writes the albedo's linear mean (`*_stats.txt`),
   - sets the importer (sRGB only on colour, NormalMap type, BC7/BC5 HQ, trilinear, aniso 8, mipmaps).

   It also imports the HDRIs into `Assets/SunscarRun/Art/HD/Sky/`.
6. `--entry HDVisuals.ProjectSettings`.
7. **Per track** (retrofit): open the scene, then `--entry HDVisuals.Track` with `"mbare"`, `"savanna"`, `"vicfalls"` or `"capetown"`. Or run `HDVisuals.AllTracks` (opens all four in turn). It runs the material swap, mesh UVs/tangents, sky, probes, bake and save.
   **Builder integration:** in BuildScene, add `HDVisuals.Track("savanna")` right after `EditorSceneManager.SaveScene(scene, ScenePath)` (l. 290). Do the same after the Mbare save (l. 2159, `"mbare"`), the Victoria Falls save (l. 3700, `"vicfalls"`) and the Cape Town save (l. 4588, `"capetown"`). BuildScene recreates every material and the procedural sky on each rebuild, so the HD pass must run after every rebuild.
8. Set the camera AA (§2.2) in BuildScene lines 383 and 1440, rebuild, then capture and measure (§6).

### 4.1 Material swap (`HDVisuals.Tracks`; materials are found by name in `<gen>/Materials/`)
Two modes. In both, **palette colours stay the art bible's**:
- **Base:** the PBR set *replaces* the procedural base map on plain surfaces (roads, run-off, verges). `_BaseColor = palette_linear ÷ albedo_linear_mean` (computed per set at import). The surface still averages to the exact `Palette` colour, and the photo adds detail. The palette is the old `_BaseColor` × mean of the old procedural texture. The material gets `_BumpMap`, the mask map (smoothness × `_Smoothness`, AO) and the keywords `_NORMALMAP`, `_METALLICSPECGLOSSMAP` and `_OCCLUSIONMAP`.
  - **Metre UVs:** ribbons are built with u = 0..1 across a *variable* width and v = dist / vTile. `HDVisuals` rewrites them per vertex pair: u = width in m, v = v × vTile. That makes tiling exactly 1 / set size, with no stretch where Mbare narrows. Triplanar is not needed.
- **Detail:** the procedural base map *stays* where it carries art: kerb stripes, Zim-flag jersey blocks, durawall panels, facades with windows, corrugation stripes, and the macro colour variation of 1.6–1.8 km ground planes that breaks up tiling. The PBR set comes in as URP Lit **Detail Albedo ×2 + Detail Normal** at its real size. URP computes detail UV = base-tiled UV × `_DetailAlbedoMap_ST`, so the helper divides by the base tiling. Keyword `_DETAIL_MULX2`, or `_DETAIL_SCALED` when the albedo strength is not 1.
- All touched meshes get `RecalculateTangents()`. The ribbons and merged dressing meshes have none, and without tangents normal maps render wrong. Mesh assets are re-saved.

| Track | Base (photo replaces procedural) | Detail (procedural kept + PBR detail) |
|---|---|---|
| Savanna | Road ← asphalt_track (2.5 m) | Savanna ground ← grass_dry (15 m macro → 2 m), Curb ← kerb_painted_concrete |
| Mbare | MbRoad ← **asphalt_street_worn** (4.04 m, cracked, dry), MbRunOff ← same, MbVerge ← **laterite_red** (2 m) | MbGround ← laterite_red; MbCurb ← kerb; MbJersey / MbStripedWall / MbDurawall ← concrete_precast (1.59 m); MbdPlaster{Ochre,Terracotta,Mint} ← plaster_stucco; MbdTinGalv (metallic 0.6) / MbdTinRust ← corrugated_iron |
| Victoria Falls | VfRoad ← asphalt_track; **VfRoadWet** ← asphalt_track, scalar smoothness 0.72 (wet sheen, now reflecting the probes); VfRunOff ← asphalt_street_worn; VfVerge ← sand_coastal (Kalahari sand) | VfGround ← grass_dry; VfForestFloor ← laterite_red (0.6); VfBasaltLong / Short / **Wet** ← **basalt_dark_rock**; VfStoneWall ← basalt; VfCurb ← kerb |
| Cape Town | CtRoad ← asphalt_track; CtRunOff ← asphalt_street_worn | CtGround (fynbos) ← grass_dry (0.7); CtQuayGround ← concrete_precast; CtCurb ← kerb; CtBarrier / CtStoneWall ← concrete_precast |

Notes:
- `sand_coastal` was asked for Cape Town, but the current Cape Town build has no beach or sand surface. It is used on the Victoria Falls Kalahari-sand verge and is ready for a Cape Town beach later.
- CtCobble keeps its procedural cobbles, because no cobble set was fetched. Poly Haven `cobblestone_floor_08` would be the pick.
- Box-primitive surfaces (basalt walls, dressing cubes) have 0..1 UVs per face, so their detail tiling is fixed (`DF(...)`). Eyeball them in the captures.
- Jersey, tyre and durawall ribbons are collider-only where the Sketchfab models are in use, so their swap only matters in the primitive fallback.
- Sketchfab scenery and car models keep their own textures.
- Every number is one table row. Tune in the table, not in the scene.

### 4.2 Memory
- 10 sets × (2K BC7 albedo ≈ 5.3 MB + 2K BC5 normal ≈ 5.3 MB + 2K BC7 mask ≈ 5.3 MB + 1K detail ≈ 1.3 MB) ≈ **170 MB** of VRAM if every set were loaded in one scene. Each scene uses only 4–7 sets, so expect about 70–120 MB.
- HDRI: 2K BC6H ≈ 4 MB; the 4K misty file ≈ 16 MB.
- If memory is tight, drop the detail-only sets' normals to 1K with the importer max size.

## 5. Car paint: clear-coat look (`patches/carpaint_finish.diff`)
`CarPaint` gains `finish` (default on), `smoothness = 0.88` and `metallic = 0`. `Apply()` writes them into the same per-slot `MaterialPropertyBlock` as the colour:
- glTFast: `metallicFactor`, and `roughnessFactor = 1 − smoothness`.
- URP Lit: `_Metallic` and `_Smoothness`.
- With `solid`, it also swaps `metallicRoughnessTexture` to white, so the finish is uniform.
- Use 0.85–0.92 smoothness. For metallic swatches, set `metallic` 0.5–0.7 per swatch (e.g. from `CarSkins`).

The paint reflects the baked probes from §3, and that reflection is most of the "HD car" look. A true two-layer clear coat (URP Complex Lit `_ClearCoat`, mask 1, smoothness 0.95) plus a flake normal is RESEARCH #13. It needs a material swap on the paint slots and costs more, so it is a follow-up. CarGlass is unchanged; its smoothness of 0.95 now reflects the probes too.

## 6. Acceptance

### 6.1 Checks (`AgentScripts/Staging/HD/VerifyHD.cs`; copy to `AgentScripts/`)
- `VerifyHD.Settings` passes when: 1920×1080, resizable, native fullscreen, Retina, MSAA 4, shadow ≥ 4096, 4 cascades, HDR, render scale 1, aniso Forced On.
- `VerifyHD.Scene` passes, per track scene in Edit mode, when:
  - the skybox is Panoramic with a texture,
  - ambient is Skybox with a non-black baked SH,
  - the sky sun azimuth is within < 3° of the light,
  - there are ≥ ceil(L / 130 m) baked probes,
  - there are ≥ 3 HD materials, every one with the normal or detail keyword,
  - no renderer that uses an HD material has a mesh without tangents.
- `VerifyHD.Paint` passes in Play mode when every `CarPaint` slot has MPB smoothness ≥ 0.85.
- Existing checks must still pass: `Verify.*`, especially `MenuFlow` paint swatches (MPB) and `PerfRace`.

### 6.2 Performance budget
- **Mbare p95 ≤ 16.7 ms in the Editor** at 1920×1080. Use `Verify.PerfRace` (300 frames, warm-up 4 s). The current gate is 20 ms; this pass must meet 16.7.
- Run it before and after each step, in this order: settings (MSAA + 4096 shadows), then materials, then sky and probes. You then know which step costs what.
- If over budget, in this order:
  1. shadows 4096 → 2048 with the 0.05/0.15/0.40 splits (still sharper than now),
  2. AA C → B,
  3. probes 128 px is already minimal; reduce their count only if load time matters,
  4. albedo max size 2048 → 1024 on Detail-only sets.
- Re-verify Savanna, Victoria Falls and Cape Town p95 too, and record all four.

### 6.3 Captures (acceptance images)
- Game view at **1920×1080 fixed resolution**, scale 1×, **"Low Resolution Aspect Ratios" unticked**. Then: `unity command capture game_view --width 1920 --height 1080`.
- Per track: the chase camera on the grid; one corner with the sun ahead (sky, bloom, paint reflection); one side view of a wall or kerb (detail normals); one top-down road close-up (asphalt grain, no stretch). For Victoria Falls, also the wet section and the basalt gorge; for Mbare, a facade and tin roofs.
- Compare before and after side by side. Confirm the palette still reads per track (art bible): mean colours should be unchanged by construction.

## 7. Risks and checks
- **Sky rotation sign:** derived from the shader source, not yet seen. Confirm in the first capture (§3).
- **Metre-UV rewrite** touches only ribbons with Base materials (Road, RunOff, Verge). It is idempotent, skipping a mesh whose u is already > 1.01. Nothing else reads road UVs (skidmarks are their own meshes), but check `SkidmarkManager` and `ScrollUV` once.
- **Bake needs the scene saved.** `Bake()` saves first. It is synchronous and blocks the Editor for seconds per scene.
- **Rebuild wipes it.** BuildScene recreates the materials and sky, so the HD pass must be hooked in (§4 step 7).
- **Memory and repo size:** ~190 MB of new files under `Assets/` (PNG mask and detail maps). Use LFS if the repo cares.
- **Fog vs HDRI horizon:** a seam can appear on Cape Town's very low fog density (0.0002). Tune the fog colour (§3).

## 8. Downloads and credits
- **Downloaded:** 171 MB in total (budget 400 MB). Kept: 165 MB. The unused `zwartkops_curve_sunset` (6.4 MB), a 5° sunset, was deleted.
- All files are Poly Haven per-map 2K JPGs, so there were no zips to extract. Each file's magic bytes were checked and the URLs were pinned to `dl.polyhaven.org`.
- `HDStaging/MANIFEST.json` has per-file sources, sizes, physical tile sizes and the measured sun values. `HDStaging/CREDITS.txt` has the same credits as below.
- Free disk at prep: 17 GB.

**CREDITS.** All assets are **CC0 1.0** (public domain) from Poly Haven (https://polyhaven.com/license). Credit is optional; this list is a courtesy. Add it to `docs/CREDITS.md`.

| Use | Asset | Authors |
|---|---|---|
| texture asphalt_track | [Asphalt Track](https://polyhaven.com/a/asphalt_track) | Dimitrios Savva |
| texture asphalt_street_worn | [Asphalt 04](https://polyhaven.com/a/asphalt_04) | Sergej Majboroda (photo), Jenelle van Heerden (processing) |
| texture laterite_red | [Red Laterite Soil Stones](https://polyhaven.com/a/red_laterite_soil_stones) | Amal Kumar |
| texture grass_dry | [Withered Grass](https://polyhaven.com/a/withered_grass) | Charlotte Baglioni |
| texture concrete_precast | [Precast Concrete Wall](https://polyhaven.com/a/precast_concrete_wall) | Dimitrios Savva |
| texture kerb_painted_concrete | [Painted Concrete 02](https://polyhaven.com/a/painted_concrete_02) | Rob Tuytel |
| texture corrugated_iron | [Corrugated Iron 02](https://polyhaven.com/a/corrugated_iron_02) | Sergej Majboroda, Jenelle van Heerden |
| texture plaster_stucco | [White Stucco](https://polyhaven.com/a/white_stucco) | Amal Kumar |
| texture sand_coastal | [Sand 03](https://polyhaven.com/a/sand_03) | Charlotte Baglioni |
| texture basalt_dark_rock | [Dark Rock](https://polyhaven.com/a/dark_rock) | Amal Kumar |
| HDRI Mbare + Savanna | [Kloofendal 38d Partly Cloudy](https://polyhaven.com/a/kloofendal_38d_partly_cloudy) | Greg Zaal |
| HDRI Victoria Falls | [Kloofendal 28d Misty](https://polyhaven.com/a/kloofendal_28d_misty) | Jenelle van Heerden (photo), Greg Zaal (processing) |
| HDRI Cape Town | [Simon's Town Road](https://polyhaven.com/a/simons_town_road) | Greg Zaal |
| HDRI Savanna golden (optional) | [Plains Sunset](https://polyhaven.com/a/plains_sunset) | Dimitrios Savva (photo), Jarod Guest (processing) |

## 9. Files
- `AgentScripts/Staging/HD/HDVisuals.cs`: Editor helper. Entries: `ImportAll`, `ProjectSettings`, `Materials(track)`, `SkyPass(track)`, `Probes()`, `Bake()`, `Track(track)`, `AllTracks()`.
- `AgentScripts/Staging/HD/VerifyHD.cs`: acceptance checks (§6.1).
- `AgentScripts/Staging/HD/patches/carpaint_finish.diff`: the CarPaint finish (§5).
- `AgentScripts/Staging/HD/check.sh`: compile check (Unity-bundled Roslyn, C# 9, Editor + player defines).
- `HDStaging/textures/<set>/*_{diff,nor_gl,rough,ao[,metal]}_2k.jpg`, `HDStaging/hdri/*.hdr`, `HDStaging/MANIFEST.json`, `HDStaging/CREDITS.txt`.
