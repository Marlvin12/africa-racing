# Cities and landmarks plan: national sites on today's tracks, 7 cities "coming soon" (LM-*, CS-1)

Written 2026-12-02 by a planning agent with no Unity access. Nothing here has been run in the Editor.

**The owner's direction (12-02, verbatim):**
- "instead of just making it capetown etc we can add other national sites on those tracks to make it better: also
  create lagos, accra other 5 famous cities and lock them"
- Then: "lock them all thats our future plan coming soon ... once we master these tracks we working on we will take
  the same blue print to other tracks"

**What this plan therefore covers.**
- **Part A (the build work now):** national landmarks on Mbare, Savanna, Victoria Falls and Cape Town, placed to fill
  the blind stretches that the TV-* batches left. Batches LM-0 → LM-R (§A5).
- **Part B1 (one small batch now):** 7 locked "COMING SOON" city cards in the track select. No scenes. Batch CS-1 (§B1).
- **Part B2 (later):** the reusable track recipe learned from the 4 tracks, a brief per city, the future unlock rule,
  and the disk budget. No batch list for the cities yet, as the owner asked.

**Evidence I read.**
- `docs/research/TRACK_VIEWS_PLAN.md` (TV plan, §3 batch style).
- `docs/OVERNIGHT_LOG.md`, the TV-0, TV-MB, TV-MB2, TV-SV, TV-VF and TV-CT entries (the last 6 lines, 661–666).
- `AgentScripts/BuildScene.cs`: grepped for each landmark name, and read the sector tables `MbSectors`, `VfSectors`
  and `CtSectors`.
- `RaceRecords.cs`, `PlayerLevel.cs`, `MainMenu.cs`, `UITile.cs`, `RaceManager.cs` (credits), and `Verify.MenuFlow`.
- Disk: `df`, plus `du` of `Assets/Generated`, `Library` and the scenes.
- Sketchfab licences: checked through the public API (`api.sketchfab.com/v3/models/<uid>`, field `license.label`) on
  2026-12-02.

---

## 0. Summary

**Part A: landmarks per existing track.** Each one targets a measured blind stretch.

| Track | Audit now | Blind stretches left (d, m) | New national sites |
|---|---|---|---|
| Mbare | 90 % | 475–500, 1300–1425 Kombi Rank, 1550–1575, 1725–1750, 1925–1950 | Heroes Acre (hill, tower, statue group), Reserve Bank tower as the CBD hero, Kopje eternal flame + Zimbabwe-bird column, the Chiremba "banknote" balancing rocks (upgrade the far kopje) |
| Savanna | 98 % | 200–225 | Great Zimbabwe Great Enclosure on a hill (conical tower, chevron frieze), the Matobo "Mother and Child" balancing stack, Zimbabwe-bird pillars at the grid, a Malindidzimu-style bald dome |
| Victoria Falls | 67 % | 275–650 Cliffside, 750–950 Big Tree, 975–1250 Kalahari West, 2450–2475 | Upper Zambezi reach with a sundowner riverboat and palm islands (west), a Big Tree reveal on the esses axis, Devil's Pool swimmers on the lip, a Victoria Falls Bridge bungee moment, an elephant crossing card |
| Cape Town | 79 % | 350–400, 500–625 Bo-Kaap, 725–750, 1050–1225 switchbacks, 1975–2050, 2150–2225, 2475–2525 | Robben Island on the sea horizon, the Cape Point lighthouse on the Sentinel headland, a Boulders-style penguin cove, Cape Town Stadium (Green Point), the Table Mountain cableway |

- **Already built, so do not duplicate:** the Harare Kopje, the CBD Musika cluster, the Rufaro floodlights and the far
  kopje (Epworth balancing rocks); the Savanna kopjes, hero inselberg and W/SW rises; the VF falls, plume, Devil's
  Cataract, the bridge you drive on and the Big Tree baobab in the esses; the CT Table Mountain, Lion's Head, Signal
  Hill, Bo-Kaap, V&A clock tower, Chapman's Peak road, Twelve Apostles ridge and the Green Point lighthouse.
- **Rejected:** Chinhoyi Caves. The blue pool sits inside a sinkhole about 46 m down, so no one can see it from a road.
  It would only work as a fake surface pond, and that misrepresents the site.

**Part B1: teaser.** 7 locked city cards (Lagos, Accra, Nairobi, Johannesburg, Dakar, Marrakech, Cairo) sit in one
strip on the RACE screen. Each card has a flat skyline silhouette built from UI rectangles, the existing
`icon_lock.png` and the text "COMING SOON". The cards cannot be selected. They add no scenes, no textures and no save
keys. Batch CS-1 takes 60 minutes or less.

**Part B2: future.**
- The 5 extra cities are Nairobi, Cairo, Marrakech, Dakar and Johannesburg (reasons in §B2.2).
- Unlock rule, later: **Tour Stars** derived from records that already exist, so the owner's progress counts at once
  and is never wiped (§B2.4).
- Estimates per city: playable v1 about 12–16 h, polished about 35–45 h, after an 8–10 h shared city kit. All 7:
  about 95–120 h for v1, about 260–330 h polished.
- Disk per city, built the current way: about 330–380 MB in `Assets` plus 150–250 MB in `Library` plus 200–300 MB in
  the player. With the "lean city" rules in §B2.5 the target is ≤ 90 MB in Assets, ≤ 120 MB in Library and ≤ 120 MB in
  the player.

**Hours for the work now.**
- Part A: LM-0 to LM-R is about 11–12 h (6 batches plus a fix slot).
- CS-1: 1 h.

---

# Part A: national landmarks on the 4 existing tracks

## A1. Placement rules (apply to every landmark)

These extend TRACK_VIEWS_PLAN P1 ("every straight ends in something") and P4 (atmospheric perspective).

**R1. Aim at a blind stretch, not at a pretty spot.**
- For each blind stretch [d0, d1], LM-0 computes the **mean chase heading** and the **heading spread** (max − min yaw)
  from the lap spline.
- The landmark goes on that mean heading at the chosen distance r from the stretch midpoint.
- If the spread is over 50° (a corner), aim at the heading at d0 + 0.3·(d1 − d0), which is the braking/turn-in view.
- **Acceptance:** `TrackViews.AuditAll` marks the stretch as no longer blind, and no other stretch loses coverage.

**R2. Distance bands.** Use one band per role.

| Role | Distance from the line | Fog fraction (P4) | Typical size |
|---|---|---|---|
| Near prop | 15–80 m | 0 | eye height to 15 m |
| Mid landmark | 250–700 m | 0.25–0.45 | 25–80 m tall |
| Far icon | 900 m to (far clip − 200 m) | 0.5–0.7 | 60–250 m, or an island/headland |

**Far-clip limits:**
- Mbare and VF: 2,000 m. VF-0.3 showed that raising the far clip shows the `Haze Floor` dome walls, so do not raise it.
- CT: 3,200 m. Savanna: 3,000 m.

**R3. Silhouette first.** At 1080p a far icon is a few dozen pixels.
- It must read by **outline alone**: a cone, a tower with a flame, a lighthouse, a stacked rock.
- Use `Sunscar/FarSilhouette` (vertex colour, unlit, fog bias) for anything beyond 900 m. It costs 1 draw call and casts
  no shadow.
- Mid landmarks use lit URP materials from the shared palette.

**R4. Never in a crash zone.**
- Keep 6 m or more beyond any wall.
- No colliders on anything beyond 80 m.
- Near props get primitive colliders only, behind the existing barrier.
- After each track, run `Verify.OutOfBounds` (CT) or Race3Laps (the others).

**R5. Respect.**
- Heroes Acre is a burial ground. Show it only as a distant hill monument: no ads near it, no smoke, no crash props.
- Great Zimbabwe is a UNESCO site. Show it as a ruin on its hill and never as a track-side prop.
- Robben Island is a prison memorial. Show it as a far island and lighthouse only.
- TERRAIN_RESEARCH's respect notes still apply.

**R6. Honesty.**
- Each geography cheat gets a `[cheat]` tag in the build log and a one-line comment in code, as VICFALLS_SPEC does.
- The track's in-game description stays true: "inspired by", not "map-accurate".

**R7. Name it in the audit.**
- Every landmark root is registered in the per-track list in `TrackViews` (the dictionary at BuildScene ~L13761,
  `["capetown"] = new[] { ("Table Mountain", …), … }`).
- The audit then measures it.

**R8. Budget per track for all of Part A** (inside TV's ~2 ms GPU headroom, most of which is still unused):
- ≤ +40 batches;
- ≤ +80k tris at the worst shot;
- ≤ +0.15 ms GPU;
- ≤ 15 MB of new `Assets/Generated` per track (see §B2.5 for why that matters).

## A2. Shared kit (built once in LM-0)

New `public static class Landmarks` in `BuildScene.cs`, next to `TrackViews`. Every helper returns one merged mesh,
saved with `SaveMesh` under `Assets/Generated/Landmarks/<track>/`, and has a `name` for the audit.

| Helper | Makes | Used by | Tris |
|---|---|---|---|
| `Drum(r, h, taper, segs)` | a tapered cylinder (conical tower, lighthouse, tower shafts) | GZ tower, Cape Point, Heroes Acre tower, stadium | 0.2–1k |
| `CoursedWall(path, h, thick, chevronBand)` | a dry-stone wall along a polyline, with optional chevron frieze vertex colour on top | Great Enclosure | 3–8k |
| `BoulderStack(n, seed, sizes)` | 2–5 rounded granite blocks stacked on a pivot | Chiremba, Mother and Child | 1–3k |
| `Lattice(h, w, levels)` | a lattice mast (already similar to the Mbare floodlights; reuse that code) | cable car pylons | 1–2k |
| `Island(outline, h, beach)` | a low flat island: skirt to the waterline, beach rim, dark scrub top | Robben Island, Zambezi islands | 1–3k |
| `Card(name, atlasCell, size)` | an upright alpha card on `Sunscar/Card` (exists from B13) | swimmers, bungee jumper, penguins at range, statue figures | 2 each |
| `Flame(pos, h)` | a small additive flicker card plus point light (no shadows) | Kopje eternal flame, Heroes Acre | 4 |

Notes:
- **Textures:** none new. Colour comes from vertex colour and the shared palette.
- **One exception:** a small 512² `lm_cards_atlas.png` (CC0, made by a PIL script like `b13_tex.py`), for the swimmer,
  bungee, penguin and statue cards. It is about 0.4 MB on disk.

## A3. Per-track landmarks

**How to read the tables:**
- "Stretch" is the blind range the landmark fills.
- "Bearing" means "on the stretch's mean heading (R1)".
- Tri and batch costs are estimates for Medium quality.

### A3.1 Mbare (Harare): 90 % → target ≥ 97 %

Sectors in driving order: Musika Straight 2140–560 (wraps), Matapi Hairpin 560–760, Rufaro/Stadium 760–1100,
Market Chicane 1100–1250, Kombi Rank 1250–1570, Jacaranda Hairpin 1570–1700, Flats/ZESA 1700–1990, Kopje Corner
1990–2140.

| # | Landmark | Stretch | Position | Build | Cost | Honesty |
|---|---|---|---|---|---|---|
| MB-N1 | **Heroes Acre**: a hill with the tall tower and flame on top, the stepped terraces and a bronze statue group at its foot (a 3-figure silhouette card) | 1300–1425 Kombi Rank | Far icon, r 1.3–1.6 km on the bearing. The hill is a `TrackViews.Band` bump 60 m high, 400 m wide | Procedural: `Drum` tower (≈ 40 m, a flat-sided obelisk shape, an amber `Flame` on top), 3 terrace steps, 1 statue `Card` | ≈ 3k tris, 3 batches | [cheat] Heroes Acre is about 7 km west of the CBD, so roughly north-west of Mbare. Place it in the real NW quadrant if the Kombi Rank bearing allows (within ±40°); otherwise cheat the bearing and log it |
| MB-N2 | **Reserve Bank of Zimbabwe tower** as the hero of the CBD cluster: the tallest slab, banded floors | 475–500 (Matapi braking) and the Musika VP | Mid/far, inside `CBD Skyline (Musika cluster)` at (1120, 0, −20); replace one of the 2 heroes | Procedural, the existing facade atlas, plus a lighter crown band | +0.5k tris, 0 batches (merged) | [cheat] already logged: the CBD sits north, the cluster east. Note: it is real, and the tallest building in Harare |
| MB-N3 | **Kopje eternal flame and a Zimbabwe-bird column** on the Kopje summit | 1925–1950 (Kopje Corner exit) and 1725–1750 | On the existing Kopje dome at (−640, 560), at the summit. Visible at 300–600 m | `Flame` + a 6 m `Drum` plinth. The bird is the CC-BY model "The Zimbabwean bird" by tadiwa.edrick (8,678 faces, decimated to ≈ 2k), on a 4 m column, scaled so the bird + column read at 12 m | ≈ 2.5k tris, 2 batches, 1 small additive light | The Kopje flame is real (lit in 1980). The bird on a column is a stylised tribute, not a real Kopje statue: log it as [stylised] |
| MB-N4 | **Chiremba "banknote" balancing rocks**: upgrade the existing `Far Kopje (balancing rocks)` into the recognisable three-stone stack from the old Zimbabwe dollar notes | 1550–1575 and 1725–1750 | Same spot (its bearing already covers Flats/Kopje Corner). Bring it in from about 1.5 km to 1.1–1.2 km and darken it (TV-MB2 found it reads pale) | `BoulderStack(3)` with the real proportions (a wide base, a big middle block, a small cap), `_HeightFog` 0.2 | +1.5k tris, 0 batches (replaces) | [cheat] already logged (Epworth is SE of the CBD) |

- **Mbare total:** +7k tris, +5 batches. The flame adds one point light, which needs no shadows.
- **Rule:** if the audit still shows d 1300–1425 blind after MB-N1 (because the Kombi Rank walls occlude it), lift
  the hill to 90 m before adding anything else.

### A3.2 Savanna (Zimbabwe highveld, Matobo-style): 98 %. The goal here is identity, not coverage.

Savanna is already almost fully covered. Its weak point is that it says "generic savanna", not "Zimbabwe". These sites
give it a national story.

| # | Landmark | Stretch / view | Position | Build | Cost | Honesty |
|---|---|---|---|---|---|---|
| SV-N1 | **Great Zimbabwe: the Great Enclosure** (an elliptical dry-stone wall, a chevron frieze along the top of the NE section, the conical tower visible over the wall), on a low granite hill with the Hill Complex boulders behind | 200–225 (the last blind bit) plus the back straight | Far icon at 1.0–1.4 km on the 200–225 bearing, on its own 25 m granite rise (`B05Dome`, low) | Procedural. `CoursedWall` ellipse about 90 × 70 m (half real scale, so it still reads at 1 km), wall 9–11 m, chevron vertex-colour band. `Drum` conical tower 9 m tall, 5 m base, taper 0.6. Granite boulders from the existing B05 helpers | ≈ 8k tris, 3 batches | **[cheat, big]**: Great Zimbabwe is near Masvingo, about 280 km from the Matobo Hills. Real data: walls up to 11 m high and about 250 m long; conical tower about 10 m (UNESCO, Wikipedia; see §5). Say in the track description: "a tour of Zimbabwe's highveld" |
| SV-N2 | **Matobo "Mother and Child"-style balancing stack** on a dome by the first braking zone | The first braking zone (d ≈ 150, which already scores 7) | Mid, r 250–400 m, on top of an existing kopje (choose the one the `Sv2Landmarks` brake-zone frame uses) | `BoulderStack(4)`, warm granite with lichen vertex tint | ≈ 2k tris, 1 batch | Honest: Matobo is famous for these balancing stacks. It is "style of", not a copy of one named formation |
| SV-N3 | **Zimbabwe-bird pillars** at the start gantry: two 3 m soapstone birds on stone pillars either side of the grid | Grid shots TV-SV-1 and SKY-01 | Near prop, 8 m beyond the grid walls | The same CC-BY bird model as MB-N3 (one import serves both tracks), soapstone-green material | ≈ 4k tris, 2 batches, shadows on | Stylised: real birds are about 40 cm. A national emblem, used respectfully, not as a brand |
| SV-N4 | **Malindidzimu-style bald dome** ("World's View"): a huge smooth granite whaleback on the far ring | Back straight toward the sun | Far band: one dome in the `TrackViews.Band` crest, 1.6–2 km | Edit the crest function only. No new mesh | 0 | Honest landscape type. **Do not** model the Rhodes grave on top (colonial, and contested) |

- **Savanna total:** ≈ +14k tris, +6 batches.

### A3.3 Victoria Falls (Zambezi Circuit): 67 % → target ≥ 85 %

The TV-VF log found that the blind stretches **head west, with the falls behind**. In reality the upper Zambezi lies
upstream, to the west and north-west of the falls. So a river landmark to the west is the honest fix, and also the
biggest one.

Sectors: Bridge Approach 2571–185, Zambezi Bridge 185–410, Cliffside Sweepers 410–640, Mopane Flats 640–839, Big
Tree Esses 839–1042, Kalahari West 1042–1818, Rim Road 1818–2068, Rainforest 2068–2443, Falls View Hairpin 2443–2571.

| # | Landmark | Stretch | Position | Build | Cost | Honesty |
|---|---|---|---|---|---|---|
| VF-N1 | **The upper Zambezi at sunset**: a wide, glassy river reach on the western horizon, 2–3 low palm islands, and a double-deck **sundowner riverboat** moving slowly across it. The sun sits low over the river (warm glint) | 275–650 Cliffside and 975–1250 Kalahari West | Far, r 1.2–1.8 km west of the lap; the river strip 300–500 m wide, running N–S across both bearings. The water surface is visible only where the ground band dips. Cut a **low "river window"** (crest −15 m) in the existing west band | River: one quad strip on the existing B03 water shader (no new shader) with the fog bias. Islands: `Island` ×3 + 6–10 palm cards. Riverboat: procedural box hull, 2 decks, awning, 24 × 6 m, about 1.5k tris, moving 2 m/s on a looped path (a script on 1 transform). If a model is wanted instead: Kenney "Watercraft Pack" (CC0, kenney.nl), but check for a river-cruiser shape first | ≈ 6k tris, 4 batches | Mostly honest: the river is upstream to the west. [cheat] it is compressed: the real reach is 2–5 km away |
| VF-N2 | **Big Tree reveal**: move or duplicate the existing Big Tree baobab so it sits **on the esses exit axis**, framed by the two tyre walls (TV plan VF-B1, never done) | 750–950 | Mid, 120–200 m ahead of the Big Tree Esses exit, raised 2 m on a termite-mound rise | Reuse the `baobab` model (exists). Add a small "THE BIG TREE" stone marker card | +0 to 2k tris, 1 batch | Honest: the Big Tree is a real baobab (about 1,000+ years old, girth about 20 m) on Zambezi Drive, upstream of the falls |
| VF-N3 | **Devil's Pool swimmers**: 3–4 tiny figures in a rock pool on the very lip, beside Livingstone Island, plus one guide on a rock | Rim Road and Falls View Hairpin (already in view, so this adds wonder, not coverage) | On the lip at about (750, 80), next to the existing Livingstone Island buttress | 4 `Card`s (atlas: swimmer heads and arms, a guide in a red jacket), plus a lighter-blue pool decal on the lip | 10 tris, 1 batch | Honest, with one note: Devil's Pool is on the **Zambian** side and is swimmable only at low water (about Aug–Jan). Our dry-season grade fits |
| VF-N4 | **Bungee jumper on the Victoria Falls Bridge**: a jumper card bouncing below the deck on a 4 s loop, seen when you **approach** the bridge | 2450–2475 and the Bridge Approach | Under the existing bridge, on the gorge side | 1 `Card` + 1 line renderer (the cord) + a sine bob script | ≈ 20 tris, 2 batches | Honest: the bridge has had a commercial bungee jump (111 m) since the 1990s |
| VF-N5 | **Elephant crossing on the far bank** of the upper river (VF-N1): a herd of 5 cards wading | Kalahari West 1250–1818 (already partly covered) | In the VF-N1 river, 1.4 km | Reuse the `wl_elephant` LOD1 (exists in Art/Wildlife) at range, or cards rendered from it | ≈ 5–10k tris (LOD1 ×5), or 10 tris as cards, 1–5 batches | Honest (WILDLIFE_PLAN: elephants cross the upper Zambezi). If there is time, build it as cards so it costs nothing |

- **VF total:** ≈ +10–20k tris, +9–13 batches.
- **Watch VF's batch max**: it is 2,979 against a 2,900 budget, and that excess is pre-existing. **Merge VF-N1 into 2
  meshes.**
- **Expected audit:** Cliffside and Kalahari West mostly clear, so roughly 67 → 85–88 %.

### A3.4 Cape Town (Atlantic Circuit): 79 % → target ≥ 90 %

Sectors: Waterfront Straight, Harbour Bend, Bo-Kaap, Signal Hill Switchbacks, Table Mountain Hairpin, Chapman's Cliff
Road, Waterfront Straight (control-point indices, not metres).

| # | Landmark | Stretch | Position | Build | Cost | Honesty |
|---|---|---|---|---|---|---|
| CT-N1 | **Robben Island**: a long, flat, low island on the sea horizon, with its lighthouse (white tower, red lantern) and a strip of low buildings | 350–400 and 1975–2050, 2150–2225 (any stretch with the sea ahead) | Far, r 2.4–3.0 km, inside the 3.2 km far clip, out at sea **north-west**, beyond `CT Horizon Skirt` (r 2.3 km). Move the skirt out to 3.1 km, or draw the island before the skirt in queue order | `Island` (about 900 × 300 m, 8 m high) + a `Drum` lighthouse 18 m + 6 box buildings, all on `FarSilhouette` | ≈ 2k tris, 2 batches | Direction honest (Robben Island is NNW of the V&A, in Table Bay). [cheat] distance: real about 7–11 km. Show it with respect (R5) |
| CT-N2 | **Cape Point lighthouse**: the tip of the existing `CT Sentinel Headland` becomes a high cliff point with a white lighthouse and keeper's buildings on top | 2475–2525 and the Chapman's south views | Far, at the headland tip (bearing 258–290 from the lap centre) | `Drum` lighthouse + 2 boxes on the existing headland mesh, plus a darker cliff face | ≈ 1k tris, 1 batch | **[cheat, big]** Cape Point is about 50 km south. Already cheated as "Sentinel", so log it once |
| CT-N3 | **Boulders-style penguin cove**: a small granite-boulder beach below the Chapman's sea wall, with 15–25 African penguins | 1975–2050, 2150–2225 (sea-side, down-left) | Near/mid, 20–60 m below and outside the sea wall on a strip already cleared by TV-CT S1 | Penguins: the CC-BY model "African penguin (Spheniscus demersus) Low poly" by majorgalah (4,124 faces; GPU-instanced ×8 near, the rest as cards). Boulders: the existing `boulder_0x` LODs | ≈ 35k tris near (8 × 4.1k), 3 batches (instancing) | [cheat] the real colony is at Simon's Town on False Bay, about 40 km away. African penguins are endangered: a good, gentle detail |
| CT-N4 | **Cape Town Stadium** (Green Point): the white woven drum of the 2010 World Cup, with a low glowing rim | 500–625 Bo-Kaap, 350–400 | Mid/far, 600–900 m on the Bo-Kaap bearing, standing between the city and the sea | `Drum(r 120, h 45, taper 0.97)` with a vertical-slat vertex-colour weave + a roof ring, `FarSilhouette` beyond 600 m | ≈ 3k tris, 2 batches | Honest in place (Green Point sits between the V&A and Signal Hill). Show it without sponsor names |
| CT-N5 | **Table Mountain Aerial Cableway**: a cable line up the mountain face, with a rotating red-and-white cabin gliding along it (a loop of about 90 s) | 1050–1225 switchbacks (look up toward the mountain) | On the existing Table Mountain mesh: a lower station at its foot and an upper station on the rim edge | 2 line renderers (cables), 2 small box stations, 1 cabin (`Drum` short, 1.5k tris), a mover script | ≈ 2k tris, 4 batches | Honest: the real cableway runs up the front face. The cabin colour fits the real one |

- **CT total:** ≈ +40k tris (mostly the penguins), +12 batches.
- **CT is the batch-heavy track** (max about 2,960, also pre-existing). Keep the penguins GPU-instanced, and the far
  pieces on one material.

## A4. Costs and disk for Part A

| Track | + tris (worst shot) | + batches | New disk (Assets/Generated + art) |
|---|---|---|---|
| Mbare | ≈ 7k | ≈ 5 | ≈ 3 MB (+ bird model ≈ 1 MB, shared) |
| Savanna | ≈ 14k | ≈ 6 | ≈ 4 MB |
| VF | ≈ 10–20k | ≈ 9–13 | ≈ 4 MB |
| CT | ≈ 40k | ≈ 12 | ≈ 4 MB (+ penguin ≈ 1 MB) |

- **Imports:** 2 CC-BY models (the bird and the penguin) and 1 CC0 atlas, about 3 MB in total.
- **Library:** about +20–40 MB.
- **Player build:** about +15–25 MB.
- **Time:** each track rebuild churns Library/Bee. TV-CT stopped on the 2.3 GB disk rule, so run `disk_guardian`
  before each LM batch (see §A5 rules).

**Credits** (add to `docs/CREDITS.md` and `MainMenu.ModelCredits`):
- "The Zimbabwean bird" by tadiwa.edrick, CC BY 4.0,
  https://sketchfab.com/3d-models/861a7980780c4efbb889a54fafedd14a
- "African penguin (Spheniscus demersus) Low poly" by majorgalah, CC BY 4.0,
  https://sketchfab.com/3d-models/9e59070815fe451d93398e2ebdb9bb92
- Re-check the licence label on the model page at download time.

## A5. Batches for builders (Part A)

**Rules:** the same as TRACK_VIEWS_PLAN §3.
- One Unity agent at a time.
- Snapshot and restore the `sunscar.*` PlayerPrefs.
- Restart the Editor between batches.
- Battery ≥ 25 % or AC; perf only on AC.
- Do not run while the owner's `SunscarRun.app` is running.
- Each batch needs a clean compile, 0 new console errors, MenuFlow, GarageRoster, Hud, Cameras, NameTags, Race3Laps
  on the batch's track plus Savanna, a commit, and an `OVERNIGHT_LOG.md` line.
- **Disk:** start only with ≥ 3.5 GB free, and stop at 2.5 GB (as TV-CT did).

**Captures:** `Screenshots/LM_<track>_<id>.jpg`, plus re-shoot the `TV_<track>_*` set for regressions.

| Batch | Contents | Min | Done when |
|---|---|---|---|
| **LM-0** shared | (1) `Landmarks` helpers (§A2). (2) **`TrackViews.BlindBearings(track)`**: for each blind stretch from `AuditAll`, the mean heading, the spread, the R1 aim heading and a suggested world position at r = 400 / 1200 / 1800 m, written to `AgentScripts/lm_bearings.tsv`. This is the input every later batch uses. (3) Import the 2 CC-BY models (decimate the bird to ≈ 2k), `lm_cards_atlas.png` (PIL script, CC0), credits. (4) Register a test `Drum` on Savanna, inactive | 100 | tsv for 4 tracks logged; helpers compile; Race3Laps Savanna PASS |
| **LM-MB** | MB-N1 → N4 in that order; audit after each | 110 | Audit ≥ 95 %; the Kombi Rank stretch is clear; `LM_MB_*` captures; perf A/B (views on vs off) |
| **LM-SV** | SV-N1 → N4 | 90 | Audit 100 %; GZ reads as "ruin with a cone" at 1 km in the capture (≥ 25 px tall at 1080p) |
| **LM-VF** | VF-N1 (river window first, then the river, islands and boat), N2, N4, N3, N5 (as cards) | 120 | Audit ≥ 85 %; VF batch max no higher than its own views-off number + 15 |
| **LM-CT** | CT-N1 (and move the horizon skirt), N4, N5, N3, N2 | 120 | Audit ≥ 90 %; OutOfBounds 4/4; penguins instanced |
| **LM-R** review (fresh Editor, reviewer) | Re-shoot all TV + LM shots. Score them (the TV-R gate: mean ≥ 7.5, no shot < 6.5, no regression worse than −0.5). Player build + player perf (TV-R budgets) **only if disk allows a build** (needs about 2.5 GB of headroom; otherwise do Editor perf and note it). Refresh the menu track cards if a landmark shot beats the current card | 75 | Verdict per track in the log |
| LM-FIX | send-backs | ≤ 60 | Only the failed shots re-checked |

- **Order:** LM-MB and LM-CT have the most blind metres, so run them first if time is short.
- **Fit with TV:** LM can run interleaved with the unfinished TV work (TV-MB K1/S1, TV-CT F1/B1/T1, TV-VF B1 = VF-N2),
  but **never two Unity batches at once**. Suggested: finish the open TV items for a track in the same session as its
  LM batch, so the track is rebuilt once.

---

# Part B1: "COMING SOON" city teaser (one batch, now)

## B1.1 What the player sees

**Where:** a strip on the **RACE / TIME TRIAL track select** (`Screen.QuickRace`). It is labelled "THE TOUR CONTINUES
· COMING SOON", with 7 small locked cards in the planned unlock order:
1. LAGOS · NIGERIA
2. ACCRA · GHANA
3. NAIROBI · KENYA
4. JOHANNESBURG · SOUTH AFRICA
5. DAKAR · SENEGAL
6. MARRAKECH · MOROCCO
7. CAIRO · EGYPT

**Each card has:**
- A glass plate at 0.55 alpha: the existing `UITile` locked look (`UITile.cs` line 5 documents this style).
- A **flat skyline silhouette** made of 4–10 `Image` rectangles and triangles in `PaletteUI.TextMute` at 0.6 alpha, over
  a vertical `UIShapes.Gradient` (dusk amber → glass). Per city:

  | City | Silhouette |
  |---|---|
  | Lagos | a long low bridge deck with cable fans, plus 3 towers |
  | Accra | a square arch with a star on top |
  | Nairobi | a tall cylinder with a cone cap (KICC), plus towers |
  | Johannesburg | a needle tower with a pod, plus a cable-stayed bridge |
  | Dakar | a giant statue silhouette on a hill (simplified to 3 shapes) |
  | Marrakech | a square minaret with a small lantern, plus a crenellated wall |
  | Cairo | 3 pyramids, plus a lattice tower |

- The existing `Resources/UI/Icons/icon_lock.png`, top-right.
- The city name in Caption style, and "COMING SOON" in Micro style in amber.

**Art: none new.** No textures, no scenes and no models. Everything is UI primitives that already exist (`UIShapes.Img`,
`Rounded`, `Gradient`, `Icon("lock")`).
- Triangles: make one 64×64 white-triangle `Sprite` at runtime (the same pattern as `UIShapes.Rounded()`), or use
  rotated squares.

**Layout:** reference resolution 1920 × 1080.
- 4 track cards span x 64 → 1744, y −190 → −490.
- The value rows and START sit at x 64–924, y down to about −860.
- The info plate is on the right, at x 1296–1856, y −520 → −980.
- So the strip sits **bottom-left**, x 64 → ≈ 1180, y ≈ −885 → −1010: 7 cards of 150 × 108 with a 12 px gap.
- The builder confirms there is no overlap from a capture. If it is tight, use cards of 140 × 96 with a 10 px gap.

**Behaviour:**
- **Not selectable.** The cards are **not** in `TrackInfos`, **not** in the keyboard `Selection` rows
  (`Screen.QuickRace => 5` stays 5), and do not change `TrackIndex` or `sunscar.menu.track`.
- Mouse hover: a small lift and a tooltip line ("Lagos · coming soon").
- Click: `UISfx.Cue.Locked` + `UITween.Shake` (the same as a locked garage tile).
- No navigation and no save writes.

## B1.2 Batch CS-1 (≤ 60 min, one Unity agent)

| # | Task | Min |
|---|---|---|
| 1 | In `MainMenu.cs`: a `static readonly CitySoon[] SoonCities` table `{id, name, country, shape[]}`, where `shape` is a list of `(type rect/tri, x, y, w, h)` in a 0–1 card space. Add `BuildComingSoon(Transform g)`, called at the end of `BuildQuickRace`. It touches nothing else | 25 |
| 2 | New `Verify.ComingSoon()`: on Screen.QuickRace, assert 7 cards named `Soon Card <id>`, each with a lock image. `TrackInfos.Length` is still 4. Simulate a click on each card and check that `TrackIndex`, `Current` and `Selection` are unchanged and the Locked cue fired. Snapshot all `sunscar.*` keys before and after and require them byte-identical | 15 |
| 3 | Run MenuFlow, GarageRoster, Hud and ComingSoon. Capture `Screenshots/CS1_quickrace.jpg`. Log the batch, commit | 15 |

**Guards:**
- **MenuFlow** checks `TrackIndex == 1` after a race, and cards 3 and 4 start VF and CT. Both stay true, because
  `TrackInfos` is untouched.
- **GarageRoster** never reads the RACE screen.
- **Owner saves:** no reads and no writes. The test proves it with the byte-identical snapshot.
- **No player build is needed** for this batch. It ships with the next LM-R or TV-R build.

---

# Part B2: future blueprint (no batches yet)

## B2.1 The track recipe (learned from the 4 tracks)

The goal: a new city is a fixed sequence of steps, each with a measured exit gate. The steps below are the order the
4 tracks should have been built in. Each line cites where it was learned.

1. **Place brief first** (½ day, no Unity), as VICFALLS_SPEC did: real geography, 4–6 landmarks, hero time of day,
   respect notes, and the list of cheats. *Learned:* the VF falls were rebuilt from a "white fence on a lawn" after the
   spec (OVERNIGHT_LOG 18:57).
2. **Lap and sectors as data:** an `XxSectors` table `{name, from, to, width, walls}` like `MbSectors`/`VfSectors`.
   Every later system (TV shot table, audit, scatter, walls) keys off sector names.
3. **Playable greybox:** road, walls, checkpoints, AI line. Exit gate: **Race3Laps PASS with 0 resets** and
   `OutOfBounds` PASS before any scenery.
4. **Light and sky before scenery** (TV lesson):
   - one hero time of day, sun at 14–26°, an HDRI with a **clear sky toward the sun** (CT had to switch HDRI);
   - key light strong enough to cast readable shadows on the tar (Mbare key 1.25 → 3.6);
   - `AmbientTri` sky lowered;
   - any baked-sun helper (`B05ToSun`, `CtToSun`) **reads the final sky entry**, never a constant.
5. **Far layers by recipe** (TV-0 kit): `TrackViews.Band` near (r 0.8–1.2 km) and far (r 1.3–1.7 km, inside the far
   clip − 300 m), plus `Skirt`, plus `TrackAtmosphere` height fog (≤ 0.4 ms) with `_HeightFog` weights per band.
   *Learned:* exp² fog at 1 km = 97 % hid every far layer (TV-MB A1); bands far beyond the far clip vanish (TV-VF H1).
6. **Landmarks by audit, not by eye:**
   - run `TrackViews.AuditAll` on the greybox with the bands;
   - run `BlindBearings` (LM-0);
   - put one landmark per blind stretch using rules R1–R8;
   - target ≥ 90 % before any close detail.
   *Learned:* VF's west-heading stretches cannot see the falls, so a second landmark family was needed.
7. **Mid and near scenery from the shared street kit**: Mbare roofscape, CBD facade atlas, kombi/danfo, kiosks, crowd
   atlas, B13 posters, fences, tyre walls, trees by role.
8. **Views pass:** TV shot table (5–6 shots), `Verify.TvShots`, self-score. Gate: mean ≥ 7.5, no shot < 6.5.
9. **Perf A/B** in a fresh session on AC, with views on vs off. Budgets: batches mean ≤ 1,600, max ≤ 2,200 (the lighter
   tracks' class); GPU p95 ≤ 15.3 ms player.
10. **Menu card and map**: a TrackShots jpg (392 × 220, ≤ 120 KB) and a TrackMaps png.

**Traps to bake into the recipe:**
- Decal colours: the brown "repair patch" rectangle on Mbare.
- Orphan foliage materials after a rebuild: delete them.
- Build churn on fonts, QualitySettings and B13 boards: `git checkout` them.
- The disk rule: stop at 2.5 GB.

## B2.2 The 7 cities

**Owner-named:** Lagos and Accra.

**Proposed 5:** Nairobi, Cairo, Marrakech, Dakar and Johannesburg.
- **Why these:** they cover every region. West: Lagos, Accra, Dakar. North: Cairo, Marrakech. East: Nairobi. South:
  Johannesburg.
- Each has a world-famous silhouette that reads at 1 km.
- Johannesburg is South Africa's motorsport home: Kyalami hosted the South African Grand Prix.
- Nairobi and Lagos are already promised in GDD §12 ("future Nairobi, Lagos, Grand Championship"; the brief called it
  §94).
- **Swap considered:** Addis Ababa instead of Johannesburg, because South Africa already has Cape Town. I kept
  Johannesburg for the racing heritage and the strong skyline. Owner decision D3.

**Brief per city.** Lap figures are targets. Hours are for one builder in 2-hour batches, after the shared city kit.

| City | Concept | Landmarks from the line (4–6) | Sky / time | Local flavour | v1 h | Polished h |
|---|---|---|---|---|---|---|
| **Lagos** | Mixed street + causeway, about 3.0 km. Signature: a long flat-out run on a lagoon bridge deck, a tight hairpin under a flyover, a Lekki-style toll-plaza chicane | Third Mainland Bridge (the long lagoon causeway), Lekki-Ikoyi Link Bridge (cable-stayed), Eko Atlantic towers on reclaimed land, Marina/CMS skyline, the National Theatre (military-cap roof) | Hazy harmattan late afternoon, sun 18°, orange-grey haze | Yellow danfo buses (the danfo model is already imported; fix its null material), okada bikes, keke, roadside traders | 14 | 40 |
| **Accra** | Coastal boulevard, about 2.6 km. Signature: a sweep around Black Star Square, a coast-road kink by the lighthouse, a slow market section | Independence Arch / Black Star Gate, Black Star Square stands, Kwame Nkrumah Memorial Park, Jamestown lighthouse (red/white), fishing canoes on the beach | Golden evening, sun 16° over the Gulf of Guinea | Tro-tros, painted canoes, kente-coloured bunting | 13 | 38 |
| **Nairobi** | Mixed CBD + parkway, about 2.8 km. Signature: an uphill CBD climb past KICC, then a fast Uhuru-Highway-style flowing section with the park edge | KICC (cylinder + cone), the CBD skyline, Nairobi National Park grassland with giraffes against the skyline, the Ngong Hills on the horizon | Clear highland morning, sun 22° | Painted matatus (the CC-BY "Kenyan Bus/nganya" model, about 20k faces), boda bodas | 13 | 38 |
| **Johannesburg** | Fast street circuit, about 3.2 km. Signature: across the Nelson Mandela Bridge, a sweeper past the mine dumps, a downtown grid | Hillbrow Tower, Nelson Mandela Bridge (cable-stayed), Ponte City (cylinder), yellow mine dumps, Sentech tower | Highveld storm light, late afternoon, sun 20°, cumulus | Minibus taxis (reuse the kombi), jacarandas (reuse) | 12 | 35 |
| **Dakar** | Coastal Corniche, about 3.0 km. Signature: cliff-top Corniche curves, a hairpin below the monument hill | African Renaissance Monument (a hill statue, 49 m), the Corniche cliffs, Gorée Island on the horizon, Les Mamelles lighthouse, colourful pirogues | Bright Atlantic afternoon, sun 25°, a deep blue sea | Car rapides (a painted bus kit), Casamance figures (the CC-BY pair is already imported) | 13 | 38 |
| **Marrakech** | Mixed medina-wall + palm boulevard, about 2.7 km. Signature: a run along the red ramparts, a gate chicane, an avenue of palms | Koutoubia minaret, medina walls + Bab Agnaou gate, Jemaa el-Fnaa smoke and stalls, Menara-style pavilion, the snowy Atlas range on the horizon | Warm dusk, sun 14°, pink walls, snow glow | Petit taxis, mopeds, carts | 13 | 38 |
| **Cairo** | Grand finale, mixed Nile corniche + desert road, about 3.4 km. Signature: a Nile-side straight, the 6th October bridge, a desert sweep toward the pyramids | Pyramids of Giza (backdrop), Cairo Tower (lattice cylinder), the Nile with feluccas, Qaitbay-style minarets, the Citadel dome | Hazy golden hour, sun 12°, dusty | Black-and-white taxis, microbuses, feluccas | 15 | 45 |

**Model notes** (licences checked 2026-12-02 via the Sketchfab API):

| Model | Creator | Licence | Faces | Use |
|---|---|---|---|---|
| "Kenyan Bus/nganya" | oluocharnold2005 | CC BY | 20k | Nairobi near traffic: good |
| "cairo tower" | ellithy24 | CC BY | 1.09M | **too heavy**: build procedurally |
| "Marrakech minaret tower" (Koutoubia) | 333DDD-oficial | CC BY | 199k, 8K texture, photogrammetry | **too heavy for disk**: build procedurally |
| "The Great Pyramid of Giza Egypt" | Chenzoss | CC BY | 40k | not needed: a pyramid is 4 triangles |

- **No downloadable models found** for Independence Arch, the African Renaissance Monument, Third Mainland Bridge or
  the Lekki bridge. They are procedural by default, and all are simple shapes.
- **Brands:** real logos and adverts only on prototypes. Matatu and danfo graffiti or brand art gets blurred or
  replaced, as with the existing kombi.

**Totals:**

| Item | v1 | Polished |
|---|---|---|
| Shared city kit (once) | 8–10 h | — |
| 7 cities | 93 h | 272 h |
| **Overall** | **≈ 100–120 h** | **≈ 270–330 h** |

- **v1** means playable: lap, walls, AI, light, bands, landmarks, the street kit and tests pass. It reaches a view
  score of about 6.
- **Polished** means the TV-R gate of 7.5, perf A/B, wildlife/crowd and audio.
- For scale: each current track took 10+ two-hour batches, and none has passed TV-R yet.

**Shared city kit (first, when cities start):**
- Generalise the Mbare street kit to a `CityKit` (facade atlas tints per city, roof styles, kiosks, wires, poles).
- A `Corniche` coastal-road kit, derived from the CT Chapman's sea wall and quay.
- A `CableBridge` generator (Lagos, Johannesburg, Cairo).
- A vehicle swap table (kombi → danfo / tro-tro / matatu / car rapide).

## B2.3 Reuse map

| System | Source | Cities |
|---|---|---|
| Sector table → walls, run-off, scatter | `MbSectors` pattern | all |
| `TrackViews` bands, skirt, height fog, shots, audit, `BlindBearings` | TV-0, LM-0 | all |
| `Landmarks` helpers (drum, wall, stack, lattice, island, card) | LM-0 | all |
| Roofscape, CBD facade atlas, wires, kiosks, B13 posters, crowd atlas | Mbare B05/B12–B14, TV-MB R1/W1 | Lagos, Accra, Nairobi, Johannesburg, Cairo |
| Sea wall, shore, quay, horizon skirt | CT S1/H1 | Accra, Dakar, Lagos, Cairo (Nile banks) |
| Kombi / danfo / town bus / people | `Art/Environment/*` | all |
| Water shader B03 | VF river | Lagos, Cairo |
| HDRIs (9 on disk) | `Art/Textures/HDRI` | all: pick per city, **no downloads** |

## B2.4 Lock and unlock design (later; today everything is "coming soon")

**How the game works now** (read 12-02):
- The track select is a fixed `MainMenu.TrackInfos[4]`. The chosen index is saved as `sunscar.menu.track`.
- Credits are in `RaceRecords` (`sunscar.records.v2`): per track/mode/car `bestLap`, `bestRace`, `medal` 0–3, plus
  `credits` and `ownedPaints`.
- Races pay 5,000 / 3,500 / 2,500 / … × difficulty. Time Trial medals pay 500 / 1,000 / 2,000.
- `PlayerLevel` gives XP = credits ÷ 10 (`sunscar.level`, `sunscar.xp`).
- The CAREER tile is a locked placeholder. Garage LIVERY and WHEELS are "COMING SOON" tiles.
- The owner currently has records on all 4 tracks and about 400k credits.

**Proposed rule: Tour Stars.** They are derived, so there is nothing new to lose.
- **Stars per track:**
  - the Time Trial medal on any car (bronze 1, silver 2, gold 3);
  - +1 for any Circuit Race podium, +1 for a win (Medium or harder).
  - That is up to 5 stars per track, 20 across today's 4 tracks.
- **Unlock order and thresholds:**

  | City | Stars needed |
  |---|---|
  | Lagos | 4 |
  | Accra | 7 |
  | Nairobi | 10 |
  | Johannesburg | 13 |
  | Dakar | 16 |
  | Marrakech | 19 |
  | Cairo | finish the "Pan-African Championship" (a race at each unlocked city) |

  New cities add their own stars, so the later thresholds can count stars from earlier cities too.
- **Why stars rather than credits:**
  - the owner already has 400k credits, so a credit gate would unlock everything at once;
  - credits are also the paint currency, and a gate should not compete with spending;
  - stars reward mastering tracks, which is exactly the owner's "master these tracks first" plan.
- **Reputation:** use `PlayerLevel` as a soft secondary gate only (for example Lagos also needs level ≥ 3), or skip it.
  Owner decision D4.

**Data:**
- Medals already exist.
- **Podium/win is not stored today:** `TrackRecord` has times only. Add `int bestPlace` (0 = none) to
  `TrackRecord`.
  - It is set in `RaceManager` at race end.
  - Merge it with cloud by **min non-zero**, like the times.
  - Old saves read 0, so nothing changes for them.
- Add `List<string> unlocked` and `List<string> revealSeen` to `SaveData`.
  - These are write-once records: a city, once unlocked, **never re-locks**, even if the rule changes.
  - Cloud merge = union (the same as `ownedPaints`).
- **No new PlayerPrefs key:** everything lives inside `sunscar.records.v2`. `SaveData.version` goes 2 → 3, with a
  migration that only adds fields.
- **Never wipe:**
  - no code path deletes or rewrites existing records;
  - the migration is additive;
  - a test asserts that a v2 JSON fixture of the owner's shape round-trips with every old field byte-identical.

**UI:**
- Locked city cards look like the B1 teaser, plus a requirement line ("★ 7 TOUR STARS · YOU HAVE 5").
- An unlocked city gets a full track card. `TrackInfos` grows by **appending**, so `sunscar.menu.track` indices for
  the 4 current tracks stay valid.
- A one-time "NEW CITY UNLOCKED" reveal is recorded in `revealSeen`.

**Tests bypass:**
- Add `RaceRecords.UnlockAllOverride` (a static bool, default false), set in `RequirePlay()` next to the existing
  `CloudEnabled = false`. It is never written to disk.
- Add a command line `-unlockAll` for player perf runs (`-perfAuto`).
- MenuFlow keeps using indices 0–3.

## B2.5 Disk: what a city costs, and how to keep it small

**Measured today (12-02):**
- 4.6 GB free on a 228 GB disk; TV-CT stopped at 2.3 GB.
- `Library` 5.5 GB (`Artifacts` 3.1 GB, `Bee` 223 MB).
- `Assets` 2.3 GB, of which `Assets/Generated` is 1.5 GB.
- The last app was 2,056 MB (R13); the Builds folder currently holds no app.

**Per track, today:**

| Item | Mbare | VF | CT | Savanna |
|---|---|---|---|---|
| Scene YAML | 14.2 MB | 18.5 MB | 13.4 MB | 12.5 MB |
| Scene folder (probes / lighting) | 8.2 MB | 8.6 MB | 8.7 MB | 5.0 MB |
| `Assets/Generated/<track>` | 361 MB, of which **304 MB is meshes** | 304 MB | 305 MB | (in Scenery/SceneryV2) |

- **Why the meshes are so big:**
  - the project is `m_SerializationMode: 2` (Force Text), so every saved mesh is hex text YAML, about 2× the binary
    size;
  - the builders bake **unique merged meshes per sector** (`MbdMatapiHairpinWallModelsTyres.asset` alone is 18 MB).

**Estimate per new city, built the current way:**

| Item | Size |
|---|---|
| Scene YAML | 13–18 MB |
| Scene folder | 5–9 MB |
| `Assets/Generated` | 300–350 MB |
| New art | 5–20 MB |
| **Total in Assets** | **≈ 330–380 MB** |
| Library import (binary artifacts + shader variants) | ≈ 150–250 MB |
| Player build | **≈ +200–300 MB per city** (2,056 MB ÷ 4 tracks + menu, shared assets counted once) |

**7 cities would add about 3.5–6 GB on disk and 1.4–2 GB to the app. That is impossible on this Mac without changes.**

**Lean-city rules:** the target per city is ≤ 90 MB in Assets, ≤ 120 MB in Library and ≤ 120 MB in the player.
1. **Instance, do not bake.**
   - Walls, tyre stacks, fences, poles, kiosks and houses are a few shared meshes placed by transform, with GPU
     instancing or static batching at build time.
   - Merged per-sector meshes only for terrain, road and far bands.
   - This is the biggest lever. Most of the 300 MB is repeated geometry baked flat.
2. **Generate at load for the far field.**
   - Bands, skirts and roofscape quadrants can be rebuilt from a seed by a runtime `CityBuilder` component in about
     100 ms instead of being saved (0 MB).
   - The trade-off: no baked lightmaps for them, which is fine because `FarSilhouette` is unlit.
3. **One material set for all cities.** Facade, roof and tar atlases are tinted by a per-city palette, with no new
   texture per city. One 2K city atlas at most.
4. **No scans and no photogrammetry.** Use models under 30k faces, with ≤ 2K textures. All the city landmarks above are
   simple procedural shapes.
5. **No new HDRIs.** Reuse the 9 on disk.
6. **Player build:** keep the city scenes out of the build list while they are "coming soon" (the teaser needs none).
   Build with LZ4HC.
7. **Housekeeping before each city:**
   - delete `Library/Bee` after builds (it rebuilds, about 220 MB);
   - keep only one `.app`;
   - consider moving `Screenshots/` and `HDStaging/` off the boot disk.
8. **Retrofit option** (owner decision D5): apply rule 1 to Mbare, VF and CT. It could free about 0.5–0.8 GB of
   `Assets/Generated` plus its Library share. It is risky because it means a full rebuild and a lightmap/probe re-bake
   of each track.

---

## Owner decisions (open)

1. **D1. Geography cheats.** May national icons appear where they are not, for example Great Zimbabwe on Savanna, Cape
   Point and Boulders penguins on the Cape Town lap? The default is yes, logged as [cheat], with tracks described as
   "inspired by".
2. **D2. Heroes Acre on Mbare.** It is a national shrine with political weight. Include it as a distant monument, or
   leave it out? The default is to include it, distant, with no crash or ad props near it.
3. **D3. Fifth city.** Johannesburg (motorsport heritage, Kyalami) or Addis Ababa (East African highlands; avoids a
   second South African city)?
4. **D4. Future unlock rule.** Tour Stars alone, or stars plus a driver-level gate? Should the owner's current records
   count at once? The default is stars only, and yes.
5. **D5. Disk.** Move screenshots or staging off the Mac, or retrofit the "instance, do not bake" rule on the 3 heavy
   tracks, before any city work starts?
6. **D6. Teaser placement.** The RACE track select only (default), or also a "COMING SOON" banner on the CAREER tile?

---

## 5. Sources

Landmarks (facts used for sizes and positions):
- Great Zimbabwe (UNESCO): https://whc.unesco.org/en/list/364/ ; walls and conical tower:
  https://en.wikipedia.org/wiki/Great_Zimbabwe
- Matobo Hills (UNESCO): https://whc.unesco.org/en/list/306/
- Heroes Acre, Harare: https://en.wikipedia.org/wiki/Heroes%27_Acre_(Zimbabwe)
- Chiremba balancing rocks (Epworth): https://en.wikipedia.org/wiki/Epworth_Balancing_Rocks
- Zimbabwe Bird: https://en.wikipedia.org/wiki/Zimbabwe_Bird
- Chinhoyi Caves (why rejected): https://en.wikipedia.org/wiki/Chinhoyi_Caves
- Victoria Falls Bridge and bungee: https://en.wikipedia.org/wiki/Victoria_Falls_Bridge
- Devil's Pool / Livingstone Island: https://en.wikipedia.org/wiki/Livingstone_Island
- Robben Island (UNESCO): https://whc.unesco.org/en/list/916/
- Cape Point: https://en.wikipedia.org/wiki/Cape_Point
- Boulders Beach: https://en.wikipedia.org/wiki/Boulders_Beach
- Cape Town Stadium: https://en.wikipedia.org/wiki/Cape_Town_Stadium
- Table Mountain Aerial Cableway: https://en.wikipedia.org/wiki/Table_Mountain_Aerial_Cableway
- Kyalami: https://en.wikipedia.org/wiki/Kyalami
- African Renaissance Monument: https://en.wikipedia.org/wiki/African_Renaissance_Monument
- Independence Arch, Accra: https://en.wikipedia.org/wiki/Independence_Arch
- Third Mainland Bridge: https://en.wikipedia.org/wiki/Third_Mainland_Bridge
- KICC: https://en.wikipedia.org/wiki/Kenyatta_International_Convention_Centre
- Koutoubia: https://en.wikipedia.org/wiki/Kutubiyya_Mosque
- Cairo Tower: https://en.wikipedia.org/wiki/Cairo_Tower

Models (licence labels read from `https://api.sketchfab.com/v3/models/<uid>` on 2026-12-02):
- Zimbabwean bird (CC BY): https://sketchfab.com/3d-models/861a7980780c4efbb889a54fafedd14a
- African penguin low poly (CC BY): https://sketchfab.com/3d-models/9e59070815fe451d93398e2ebdb9bb92
- Kenyan Bus/nganya (CC BY): https://sketchfab.com/3d-models/ba7429ec5c534804bcf02f88f631dd8b
- Cairo Tower (CC BY, 1.09M faces; rejected for size): https://sketchfab.com/3d-models/ef1d34efdcb54d22a3b3a0748b1eca0d
- Marrakech minaret (CC BY, 199k faces; rejected for size): https://sketchfab.com/3d-models/b70c5c9ad1ab4ebfab108e02b5e165be
- Great Pyramid (CC BY, 40k; not needed): https://sketchfab.com/3d-models/99bb947b9a9f4884ba249aec1be779eb
- Kenney Watercraft Pack (CC0, optional riverboat base): https://kenney.nl/assets/watercraft-pack

Project sources: `docs/research/TRACK_VIEWS_PLAN.md` §1–§3, `docs/OVERNIGHT_LOG.md` lines 661–666 (TV-0 … TV-CT),
`docs/GDD_SunscarRun.md` §12, `docs/CREDITS.md`, `Assets/SunscarRun/Scripts/Core/RaceRecords.cs`,
`Assets/SunscarRun/Scripts/UI/MainMenu.cs`, `Assets/SunscarRun/Scripts/UI/Polish/{UITile,PlayerLevel}.cs`,
`Assets/SunscarRun/Scripts/Racing/RaceManager.cs`, `AgentScripts/Verify.cs` (`MenuFlow`).
