# Wildlife plan (batch WL1)

Owner, 2026-11-29: *"plan for game and wildlife in the game — that's the best thing about Victoria Falls."*
Written by a prep agent (no Unity, no game code touched). Assets are staged in `SketchfabStaging/wildlife/`, code in
`AgentScripts/Staging/Wildlife/`. Victoria Falls positions use the frame of `docs/VICFALLS_SPEC.md` (lip at x ≈ 730,
river surface y −1.5, Rim Straight x 590–602), so **WL1 runs after B04a**.

## 0. The short version

1. **What you will see.** Elephants wading the Zambezi to Cataract Island above the falls; a fish eagle pair gliding the
   gorge beside the Rim Straight, calling as you pass; buffalo in the gold grass; a bull elephant feeding in the mopane;
   giraffe; hippos in a bay; hornbills over the rainforest. On Savanna: giraffes on the skyline, buffalo, ostriches,
   elephants by a baobab, vultures on a thermal.
2. **Two things you need to know before anything else.**
   - **The four animals already in the game (elephant, zebra, lion, hippo) look like extracted or re-uploaded commercial
     models, not CC-BY originals** (§2.1). They should come out of the build. That leaves no zebra and no lion until a
     clean model is found or bought.
   - **Clean, free, animated African animals are scarce.** After checking several dozen candidates, seven species passed:
     elephant, hippo, buffalo, giraffe, ostrich, fish eagle (a bald eagle standing in), kingfisher. **No clean baboon,
     vervet, warthog, zebra, lion, wildebeest, crocodile, impala or kudu was found** (§2.3). The moments for them are
     written and coded, and switch on by themselves when a model arrives.
3. **Never on the road.** Every animal is scenery behind the barrier line: no colliders, a fixed zone per herd, and a
   build-time check that fails the build if any spot, path or bird route breaks the keep-out (§4.3).
4. **Cost.** At most 30 animated animals per track, about 65k skinned triangles in the worst frame, GPU skinning (already
   on in the project), frozen poses and baked static copies in the distance. Target: no measurable change to p95 (§5).
5. **One honest limit.** The gorge is 105–127 m wide, so everything on the river is 150 m or more from the car. The
   crossing herd is a real sighting, not a close-up: a file of dark shapes about 10–20 px tall in the chase view. Hippos
   are too low in the water to see from the car at all; they are there for the grid fly-by, replays and their call.

## 1. What lives there

"Fact" = found in a source below. "Assumed" = commonly said, not confirmed in today's searches.

| Animal | Where, really | Source | In the game |
|---|---|---|---|
| **Elephant** | Zambezi National Park; they cross the Zambezi to the islands above the falls, mainly in the dry season. They used to walk into the rainforest at night; the current fence keeps them out | Fact: biologyinsights, victoriafalls-guide | Crossing to Cataract Island (VF-W1), a bull on Livingstone Island (VF-W2), a bull in the mopane (VF-E2). **None in the rainforest** |
| **Cape buffalo** | Zambezi National Park | Fact (secondary sources only; the ZimParks page does not list them) | Herd at the woodland edge (VF-B1) |
| **Hippo, Nile crocodile** | The upper Zambezi, above the falls; "frequently spotted in and along the water" | Fact: travel guide | Hippo pod in a bay ≥ 60 m above the lip (VF-H1; the VF spec asks for exactly this). Crocodile: no model |
| **Giraffe, zebra, sable, kudu, impala** | Zambezi National Park: "herds of sable, kudu, impala, zebra, giraffe" | Fact: ZimParks | Two giraffe far out in the woodland (VF-G1). The rest: no model |
| **Chacma baboon, vervet monkey** | Common in the rainforest and the Falls park; baboons live in town | Fact: victoriafalls-guide, TERRAIN_RESEARCH §2.2 | Troop on the bridge footway (VF-M1): **waiting for a model** |
| **Warthog** | Forage in the rainforest (they burrow under the fence) and on hotel lawns | Fact: victoriafalls-guide | Family on the Mopane Flats verge (VF-P1): **waiting for a model** |
| Bushbuck, banded mongoose | Resident in the rainforest; shy | Fact: victoriafalls-guide | Not planned (too small to read at speed) |
| **Lion, leopard** | Present in Zambezi National Park, rarely seen | Fact (secondary) | **Not on the Victoria Falls track** (TERRAIN_RESEARCH §2.8: no "safari theme park"). Pride on Savanna only |
| **African fish eagle** | Recorded at Victoria Falls; the river above the falls is the best birding | Fact: discoverafrica, siyabona | Pair over the First Gorge, with the call (VF-E1) |
| **Trumpeter hornbill** | In the rainforest canopy, "heard more than seen" | Fact: victoriafalls-guide | Two silhouettes across the canopy gap, wailing call (VF-R1) |
| Schalow's turaco, sunbirds | Rainforest | Fact: victoriafalls-guide | Not planned (invisible at speed) |
| Rock pratincole, black stork, Taita falcon | Batoka Gorge below the falls (up to 103 and 300 pratincoles counted; 7 pairs of black storks) | Fact: BirdLife | Not planned in WL1 |
| **Swifts / swallows in the spray** | — | **Assumed.** Not confirmed today | 14 small silhouettes in front of Main Falls (VF-S1). Drop it if nobody can confirm |
| Pied / giant kingfisher | — | **Assumed** | Model staged, no moment (too small to see across the gorge) |
| Vultures, marabou | — | **Assumed** for Savanna | Five silhouettes on a thermal (SV-V1) |
| Wildebeest | Not a Victoria Falls animal | — | Savanna only, with zebra (SV-Z1/Z2): waiting for models |

Tone: respectful and realistic. No chases, no kills, no comic reactions, no elephant trumpet as a jump scare. Animals
look up, stop feeding, or (warthogs only) trot away with their tails up.

## 2. Assets

### 2.1 What is already in the game, and why it should go

Phase 3 imported four animals to `Assets/SunscarRun/Art/Environment/Wildlife/`, all from one Sketchfab account,
**planeta-elefante**, marked CC-BY. Savanna places 8 zebra, 3 elephants and 2 lions; Victoria Falls places 2 elephants;
the hippo is imported and unplaced (tracker E35). Attack, death and hit clips were already removed in Phase 3
(`prep_phase23.py`): elephant keeps `Stand_01`, `Loco_WalkSlow`, `Stand_00`; zebra `idleBreathe`, `walk`; lion `Idle`,
`Walk`; hippo `Idle`, `Walk`, `Eating`. Quality is acceptable for a far backdrop (2–7k triangles, one texture each).

The licence on the page is not the problem. The origin is:

| File | What the file itself says | Reading |
|---|---|---|
| `animal_elephant` | Mesh `AfricanElephant_M_LOD2`, 20 clips named `Loco_Sprint`, `Attack_1`, `Trans_Stand_To_Lying`, `Add_Look_Left`. The identical model (4,806 faces, 20 clips) is posted by **jimmyho905**, whose other uploads are "Planet Zoo", Pokémon and Fortnite models | A game or store asset, posted twice by people who did not make it |
| `animal_lion`, `animal_hippo` | Unity scene objects are still in the hierarchy: `Player`, `Models`, `forwardTrigger (3)`, `RedLight (5)`. Bones `Lion_ROOTSHJnt`, mesh `Hipol_Msh_HP`, clips `Attack Jaw`, `Roarning`, `Death` | Pulled out of a Unity game that used a commercial animal pack |
| `animal_zebra` | Nodes `Level`, `stars` ×3 (a stun effect), clips `zebrastomp`, `attack` | Pulled out of a game |
| the account | Dozens of animals with Wikipedia text as the description; several have the same face counts as other people's uploads | A re-uploader, not an author |

I cannot prove which product each came from. But these are the signs the brief says to reject on, so the plan treats all
four as **not cleared** (decision D1 in §8). Nothing in WL1 uses them.

### 2.2 The staged set (7 species, all CC BY 4.0, 27 MB downloaded, 19 MB game-ready)

`SketchfabStaging/wildlife/prepped/`, credits in `SketchfabStaging/wildlife/CREDITS.txt`, inspection reports in
`_inspect/` and `_inspect_prepped/`, previews in `_preview/`.

| Key | Source (author) | Triangles LOD0 / LOD1 | Clips kept | MB | Fit | Notes |
|---|---|---|---|---|---|---|
| `wl_elephant_bull` | "African Elephant Bull" (animalanimator) | 28,000 / 8,000 (from 85,704) | `01_Idle` 10 s (ears flap), `02_Walk` 3.6 s, `04_Eating` 10 s. **Removed: `03_Run`, `05_Attack`** | 5.4 / 2.8 | 3.3 m | The best asset here: real African proportions, PBR. Author asks for two links in the credits. Also used scaled for cows (0.84–0.88) and calves (0.5): a calf is not a small bull, so calves stay far away |
| `wl_hippo` | "Hippopotamus" (Mehrus) | 10,608 / 3,499 | 3 idles (one is the yawn), 2 walks | 2.8 / 1.1 | 1.5 m | Original sculpt, PBR |
| `wl_buffalo` | "African Buffalo" (kenchoo, a rig of Stephengury's model) | 11,998 / 3,999 (from 51,792) | `Animation` 14.6 s: standing, shifting weight, a few steps on the spot. **No walk** | 1.6 / 0.7 | 1.65 m | Herds stand and graze. Credit both authors |
| `wl_giraffe` | "Giraffe" (BlueMesh) | 3,932 / — | `Take 01` 4 s: a quiet idle. **No walk** | 1.7 | 4.8 m | Low-poly but reads well at 100 m. Pivot is at mid-body: seat by bounds |
| `wl_ostrich` | "Ostrich" (kenchoo, from Stephengury) | 10,000 / 3,499 (from 63,794) | `Animation` 9.8 s idle. **No walk** | 1.5 / 0.6 | 2.3 m | Male plumage |
| `wl_fish_eagle` | "Bald Eagle - Med poly" (Urielgc) | 2,312 / — | 5 s soaring loop, slow wingbeats | 0.7 | span 2.1 m | Same genus as the fish eagle; white head and tail. Breast should be repainted white, belly chestnut (not done) |
| `wl_kingfisher` | "Belted Kingfisher - in Flight" (OSU.Multimedia) | 2,260 / — | wing flap 2.5 s | 1.4 | span 0.45 m | Stands in for the giant kingfisher (same genus). No moment yet |

How they were prepared (`prep_wildlife.py`, the raw files are untouched): aggressive clips removed; morph targets,
cameras, lamps and a ground disc removed; LODs made by vertex clustering that keeps skin weights and UV seams; LOD1
textures 512 px. `anim_profile.py` measured every clip: all loop cleanly (0° seam) except the ostrich (4.6°, invisible
at range). Walks are in place, so the agent sets the ground speed.

Units differ per file (the hippo and the eagle are in centimetres), so import with the usual fit-to-height.

### 2.3 Gaps

| Wanted | What was found | Way forward |
|---|---|---|
| Baboon, vervet | Nothing usable (horror-game "baboons", museum statues) | Buy or commission. Baboons on the bridge is the one near-road moment, so this is the gap that matters most |
| Warthog | Only the rejected set (Halo vehicles and aircraft fill the search) | Buy or commission |
| Zebra | Every hit was the rejected set, a rig of it, a cartoon, NC-licensed, or a file from an old commercial 3DS library | Buy or commission |
| Lion | NC-licensed or a rip | Buy or commission |
| Wildebeest, impala, kudu | One run cycle of unknown origin; scans with 300k+ triangles | Buy or commission; impala first (the commonest antelope) |
| Nile crocodile | NC-licensed low poly; 75k–2M triangle sculpts | Low priority: it cannot be seen across the gorge |
| Vultures, hornbills, swifts | Nothing | **Covered in code**: a 10-triangle flat silhouette with flapping wing pivots (`BirdFlight.CreateSilhouette`). Right for birds that are only ever seen against sky or spray |
| African elephant cow and calf | One clean walk-cycle elephant, but it is an Asian elephant (small ears, domed back): rejected | The bull scaled down, far away |

The straightforward legitimate route for the mammals is a paid animal pack with a game licence (the rejected files
appear to come from such packs, so the same animals exist for sale). Price not checked: owner decision D2.

### 2.4 Rejected

Full list with model ids and reasons: `AgentScripts/Staging/Wildlife/download_wildlife.py` (`REJECTED`). In short:
- **hendrikReyneke** (13 downloaded: elephant family, buffalo, giraffe, hippo, zebra, wildebeest, warthog, lion, lioness,
  crocodile, eagle): 60+ animals published on one day with no descriptions; meshes named `Lion_HP`, `Zebra_SHP`,
  `Hipol_Msh_SHP`, the same naming and rig as the extracted Phase 3 hippo. A store pack re-uploaded. Also rejected:
  kenchoo's Gazelle and NoaSeller's "Zebra - Rigged", which are rigs of that set.
- victorberdugo1 zebra (`ZEBRA_L.3DS`, an old commercial library file); adt104105 wildebeest (unknown origin).
- Licence: kenchoo's zebra, lion, lioness, crocodile (non-commercial), hornbill ("Free Standard", not CC).
- Not usable: an Asian-looking elephant, a 956-triangle giraffe, an untextured "vervet", a cartoon marabou.
All rejected files were deleted from staging.

## 3. The moments

"Seen from" distances are to the racing line. Elephant heights on screen assume the chase camera at 1080p, fov 60.

### 3.1 Victoria Falls (after B04a)

| ID | Moment | Where (x, z) | Seen from | Animals | What they do |
|---|---|---|---|---|---|
| **VF-W1** | **Elephants crossing the Zambezi above the falls** | Path from the Zimbabwe bank (796, 558) through the channel above Devil's Cataract (790, 512 → 781, 470 → 771, 438) to the upstream shore of Cataract Island (763, 414 → 758, 392). 40–50 m upstream of the chute | The hairpin (cars are slowest here) and window W1; 155–190 m | 5: matriarch, cow, calf, cow, bull last (bull model scaled 0.88 / 0.84 / 0.5 / 0.86 / 1.0), LOD1 only | Wade in single file at 1 m/s, 9 s apart, sunk to 1.3 m mid-channel; gather and feed on the island for 35–60 s; wade back. First crossing starts 20 s into the race, so laps 1 and 2 see it in progress. Low rumble now and then |
| VF-W2 | Bull on Livingstone Island | (770, 82) | Entering the bridge, window W3; 180 m | 1 bull | Feeds. The skyline above Horseshoe Falls |
| VF-H1 | Hippos in the bay | (808, 258), a calm bay between islands, 75 m above the lip | Grid fly-by, replays. From the car: heard, not seen | 3 | Backs and heads only; each sinks for 6–14 s and resurfaces; one yawns. Wheeze-honk every 35–80 s, audible on the Rim Straight |
| **VF-E1** | **Fish eagle over the gorge** | A 900 m loop inside the First Gorge: south along the rim at x 640–655, y +14…+22, level with the cars and 40–60 m to their left; turn over the gap; back north along the curtain at x 695–705 | The whole Rim Straight, the grid, the bridge entry | 2 (a pair; the second flies higher and wider) | Glide 8 s, flap 2.5 s, bank into turns, 12 m/s (you overtake it: 4–6 s in view per pass). **Calls when a car comes within 110 m**, at most every 18 s |
| VF-B1 | Buffalo at the woodland edge | Outside the long west straight near raw arc 1500: centre about (−98, −116) | Kalahari West; nearest animal 38 m | 7 | Graze; when a car is within 55 m most lift their heads and turn toward it, for 6 s |
| VF-E2 | Bull in the mopane | Outside the Big Tree esses near raw arc 985: about (205, −405) | The esses; 46–58 m | 1 bull, full LOD0 | Feeds (trunk to mouth, ears flapping); looks up at 70 m. The only large animal near the road |
| VF-G1 | Giraffe in the teak | Outside the south loop near raw arc 1200: about (25, −479) | Kalahari West entry; 108–120 m | 2 | Stand in a shrub-mopane clearing, heads above the scrub |
| VF-R1 | Hornbills over the rainforest | A loop across the canopy gap, y +24…+30, between (330, 395) and (520, 350) | The rainforest tunnel, against the spray | 2 silhouettes, span 1.1 m | Flap-flap-glide across the road well above it (lowest 22 m). Wailing call every 30–60 s |
| VF-S1 | Swifts in the spray (assumed, §1) | In front of Main Falls: x 640–700, z 160–330, y −4…+22 | Window W2 and the grid | 14 silhouettes, span 0.42 m | Fast loops (17 m/s) |
| VF-M1 | **Baboons on the bridge** (no model) | Seven fixed spots on the footway and the yellow pedestrian railing, outside the racing rails at both ends of the bridge: x 598.6–598.9, z 87–97 and x 581.2–581.4, z −86…−93 | The bridge; 8.6–9 m | 7: two adults, females, juveniles | Sit, groom, watch. Heads follow a car inside 35 m. They never move from their spots. "Wa-hoo" bark, rarely |
| VF-P1 | Warthog family on the verge (no model) | Outside Mopane Flats near raw arc 760: about (438, −401) | Mopane Flats; 32–44 m | 4: two adults, two piglets | Graze on their knees; trot directly away, tails up, when a car is within 32 m; walk back |

This replaces the two random elephants the Victoria Falls build places today. Eleven moments, six with large animals,
spread round a 2.7 km lap: it stays a place where animals live, not a safari park.

**If B04 changes the geometry:** only VF-W1, VF-W2, VF-H1 and the three bird loops use fixed coordinates. They depend on
the lip (x 730), the river level (−1.5, `WildlifeSpawner.VfRiverY`), Cataract Island (z 380–450) and Livingstone Island
(z 60–100). The island shore points have no height in the table: the builder passes a ground function and they land on
the island mesh. Move the first waypoint (796, 558) onto the real bank.

### 3.2 Savanna

The track runs anticlockwise, so the outside is on the right. Spots are relative to the centreline and follow the track.

| ID | Moment | Where | Animals | What they do |
|---|---|---|---|---|
| **SV-G1** | **Giraffes on the skyline** | 185 m straight on from arc 150 (the end of the start straight): about (296, −80), 79–95 m beyond the corner | 3: adult, adult, calf (1.0 / 0.9 / 0.62) | Stand beside an umbrella acacia, dead ahead in the braking zone |
| SV-B1 | Buffalo herd | 140 m outside arc 700 (north of the back straight) | 8 | Graze |
| SV-O1 | Ostriches | 110 m outside arc 950 (west end) | 3 | Stand, heads up |
| SV-E1 | Elephant family by the baobab | 170 m outside arc 350 (east) | 3: cow, calf, cow | Feed; a rumble every minute or two |
| SV-V1 | Vultures on a thermal | A 60 m circle, 70–110 m up, 210 m outside arc 500 | 5 silhouettes, span 2.4 m | Wheel slowly, wings in a shallow V, no flapping |
| SV-L1 | Lion pride under the acacia (no model) | 150 m outside arc 820 | 4: male, two females, cub | Lie in the shade |
| SV-Z1, SV-Z2 | Zebra and wildebeest (no models) | 130–150 m outside arc 1080–1110 | 8 + 6 | Graze in a mixed herd |

The builder plants one umbrella acacia at SV-G1 and SV-L1 and seats SV-E1 at the nearest baobab.

### 3.3 Elsewhere, later

Cape Town: 6–8 pale gull silhouettes over the shoreline with the existing `Gulls` ambience (the same `BirdFlight`
silhouette, pale material). Mbare: none. Not in WL1.

## 4. Behaviour and code

Staged in `AgentScripts/Staging/Wildlife/Runtime/` (C# 9, 1,500 lines). `check.sh` compiles it with the game scripts
under Editor and player defines (**COMPILE OK**) and runs `check_tables.py` (**TABLES OK**: 19 moments, 0 violations).

### 4.1 Components

| File | What it does |
|---|---|
| `WildlifeAgent.cs` | One animal. Four representations: LOD0 skinned → LOD1 skinned → **static mesh baked from LOD1** (no skinning) → hidden, with 6 % hysteresis. Clips: idle, alternate idle, graze, walk, with optional time windows. Owns the clip time, so LOD copies stay in phase and a frozen animal costs nothing. Walk clip speed follows ground speed (no sliding). Legacy `Animation` → `cullingType = BasedOnRenderers`; `Animator` → `cullingMode = CullUpdateTransforms`. Ground follow by ray for land animals; path height plus a sink depth for waders |
| `WildlifeGroup.cs` | A herd. `Stay` (graze on the spot), `PingPong` (walk a path, pause, walk back: the crossing), `Loop`. Each member has its own start delay and rest slot, so a file strings out and gathers with no teleporting. One car scan per group every 0.25 s: inside `alertDistance` most members stop and turn toward the car; inside `fleeDistance` (warthogs only) they trot away, clamped to the herd's zone, then walk home |
| `BirdFlight.cs` | A closed spline flight path at constant speed, banking with the turn rate, flap-and-glide cycle driving a flap clip or two wing pivots. Flocks are several birds on one path with phase, side and height offsets. Includes the 10-triangle silhouette builder |
| `WildlifeDirector.cs` | One per scene. Sorts agents by camera distance every 0.25 s, gives animation to the nearest 30 that are on screen and in range, freezes the rest. Holds the car list and the track for the flee guard. Counters for Verify: `Animated`, `Lod0`, `Lod1`, `Far`, `Hidden`, `Birds` |
| `WildlifeAudio.cs`, `WildlifeVoice.cs` | Six synthesized calls and a 3D one-shot player (timer and/or car proximity, cooldown, Ambient bus) |
| `WildlifeDive.cs` | Hippos sink and resurface |
| `WildlifeSpawner.cs` | The moment tables of §3 and the builder: places herds, paths, birds and voices, and enforces the keep-out |

### 4.2 Integration (builder, in order)

1. Copy `SketchfabStaging/wildlife/prepped/wl_*.glb` to `Assets/SunscarRun/Art/Environment/Wildlife/` with their credit
   blocks. Importer: Legacy animation (as the Phase 3 animals), textures max 512 (1024 for `wl_elephant_bull`).
2. Copy `Runtime/*.cs` to `Assets/SunscarRun/Scripts/Wildlife/`.
3. Register the eleven keys in `SceneryAssets` with fit = height (table §2.2; birds by wingspan).
4. In `VicFalls()` and `Savanna()`, after the scenery pass:
   `log.Append(WildlifeSpawner.Build("vicfalls", root, trackPath, key => Instantiate(key), GroundY, silhouetteMat, out int bad)); if (bad > 0) throw …;`
   `make(key)` must return null for a key that is not imported. The agent root keeps scale 1.
5. Remove the Savanna `Herd("zebra"/"elephant"/"lion")` calls and the "Phase 3 wildlife: two elephants" block in
   Victoria Falls (decision D1). Close tracker row E35 (hippo): replaced by `wl_hippo` in VF-H1.
6. Silhouette material: unlit, `#1E1B18`, no shadows, GPU instancing on.
7. Give the grid fly-by (`GridIntro`) one cut toward the river on Victoria Falls, so hippos and the crossing are seen once.

### 4.3 Why nothing can reach the road

- No wildlife object has a collider or a rigidbody.
- `WildlifeSpawner.Build` refuses any herd whose spot plus zone, or any waypoint, is closer than barrier + 10 m to the
  centreline, and any bird path that comes within 14 m of the centreline lower than 9 m above the road. It returns the
  violation count; the build throws on > 0.
- Fleeing is clamped to the herd's zone, and each flee target is checked against the track again at run time.
- Baboons are the one exception by design: fixed perches on the bridge footway, 8.6 m or more from the centreline, behind
  the racing rail. They cannot move.

Offline check today (`check_tables.py`, wall offsets assumed 18.2 m and 16.4 m): nearest large animal to the centreline is
the buffalo herd at 38 m; warthogs 32 m; eagles never closer than 40 m; hornbills cross 22 m above the road.

## 5. Performance budget

Project settings already have GPU skinning on (`gpuSkinning: 1`, `meshDeformation: 2`). Do not change them.

| Limit | Value | How it is held |
|---|---|---|
| Animated skinned animals at once | **≤ 30** | `WildlifeDirector.maxAnimated`; nearest first; off-screen and out-of-range animals are frozen |
| Skinned animals placed | Victoria Falls 21 now (32 with baboons and warthogs); Savanna 17 (35 with lion, zebra, wildebeest) | Tables |
| Skinned triangles in one frame | **≤ 180k**; expected worst case about 65k (hairpin: 6 elephants at LOD1, 3 hippos, 2 eagles) | Herds beyond `lod1Distance` use LOD1; river animals never load LOD0 |
| Skinned distance | LOD1 from 50–70 m; static baked mesh from 200–260 m; hidden from 700–1,500 m | Per species in `WildlifeSpawner.Table` |
| Animation distance | 240–320 m, and only while a renderer is visible | `animDistance`, `isVisible` |
| Shadows | Within 90 m only; never on LOD-far or birds | `shadowDistance` |
| Draw calls | ≤ 60 for wildlife | One material per animal; the elephant's two eye meshes are switched off on far-only copies; silhouettes instanced |
| Script cost | ≤ 0.3 ms per frame | Director and group scans at 4 Hz; no allocation after Start; far herds never scan for cars |
| Audio | ≤ 4 wildlife voices audible | One-shot clips, no DSP callbacks; range-culled by the source |
| Quality switch | `WildlifeDirector.distanceScale` (0.6 on Low) | One multiplier on every distance |
| **Frame time** | **p95 ≤ 16.7 ms, and no more than +0.5 ms against the same track measured just before WL1** | `Verify.PerfRace` on both tracks, AC power, 1920 × 1080 |

If the budget is missed: lower `maxAnimated` to 20, then drop VF-S1 and VF-W2, then make the Savanna herds static.

## 6. Audio

All synthesized in `WildlifeAudio.cs` (nothing downloaded, nothing to credit), played as 3D one-shots on the Ambient bus.

| Call | Recipe | Used by | When |
|---|---|---|---|
| Fish eagle | One long falling yelp and four shorter, lower ones ("weee-ah, hyo-hyo-hyo"), 2.6 → 1.8 kHz, three harmonics, slight roughness | VF-E1 | Car within 110 m (cooldown 18 s) and every 40–75 s; range 450 m |
| Elephant rumble | 18–26 Hz fundamental with the 60–140 Hz harmonics carrying it, 9 Hz flutter, 2.8 s | VF-W1, VF-E2, SV-E1 | Every 40–120 s; range 260–420 m |
| Elephant trumpet | 420 → 620 → 500 Hz, harsh, 1.3 s | **Not placed.** Kept for a later, calm use | — |
| Hippo wheeze-honk | Breathy wheeze, then five slowing grunts at 95 → 70 Hz | VF-H1 | Every 35–80 s; range 520 m (reaches the Rim Straight under the falls roar) |
| Trumpeter hornbill | Three nasal wails, 520–640 Hz, vibrato | VF-R1 | Every 30–60 s; range 260 m |
| Baboon bark | Two-syllable "wa-hoo" | VF-M1 | Every 45–90 s; range 160 m |

These are written from descriptions of the calls and have **not been listened to** (no Unity today). The builder must
audition each one; the fish eagle cry is the one people know, so if it does not sound right, replace it with a CC0 or
CC-BY field recording (Wikimedia Commons has fish eagle recordings; check each file's licence). The falls roar is 0.6 of
full level on the Rim Straight (VF spec §3.10), so calls there are tuned to sit just above it.

## 7. Reviewer shots and pass criteria

Capture at 1920 × 1080 as `Screenshots/RV_WL1_<id>.png`. "Chase" = `Verify.RaceShot(d)` (d = raw arc − 47 on Victoria
Falls); "Cam" = `Verify.ShotCam(x, y, z, yaw, pitch, fov)`.

| # | Shot | Camera | Pass only if |
|---|---|---|---|
| **WS1** | **Elephants crossing the Zambezi above the falls** | Cam (606, 2.2, 446), yaw 82, pitch −1, **fov 20**, 80–140 s after the start; and Chase raw arc 2500 (`d = 2453`) | Long lens: at least four elephants in file in the water, sunk to the belly, legs moving in step with their speed (no sliding), a small one between adults, river and palm islands behind. Chase: the herd reads as a line of dark animals at least 10 px tall. Nobody on the lip, in the mist wall, or closer than 20 m to the chute |
| **WS2** | **Fish eagle over the gorge** | Cam (604, 3, 250), yaw 80, pitch 8, fov 40, when a bird is within 70 m; and a Chase frame on the Rim Straight with a bird in view | A white-headed eagle with dark wings, at least 40 px across, wings level or slightly banked, against the curtain or the mist. Not a T-pose, not flapping like a pigeon. Its cry is heard once as the car passes (`WildlifeVoice.Calls` goes up by 1), not again within 18 s |
| **WS3** | **Baboons on the bridge** (when a model exists) | Chase raw arc 195 (`d = 148`) | At least three baboons sitting on the yellow railing or the footway, all outside the racing rail; they turn to watch the car; sizes differ |
| **WS4** | **Giraffes on the Savanna skyline** | Savanna Chase `d = 120` | Three giraffes of different heights break the horizon beside an umbrella acacia, ahead in the braking zone, at least 30 px tall, feet on the ground, no pop as the car closes |
| WS5 | Buffalo at the woodland edge | Chase raw arc 1500 (`d = 1453`) | A herd of seven in gold grass 40–80 m left of the road; at least two lift their heads toward the car; none inside the barrier line + 10 m |
| WS6 | Bull in the mopane | Chase raw arc 985 (`d = 938`) | One bull feeding, ears moving, the right size beside the mopane and the 24 m Big Tree |
| WS7 | Hippo bay | Cam (700, 6, 258), yaw 90, pitch −4, fov 25 | Two or three backs and heads in calm water between islands, 60 m or more above the lip; one sinks and resurfaces inside 40 s; the call is audible from (600, 2, 250) |
| WS8 | Budget | `WildlifeDirector` counters during Race3Laps on both tracks; `PerfRace` | `Animated` never above 30; p95 ≤ 16.7 ms and within +0.5 ms of the pre-WL1 run; 0 keep-out violations in the build log; 0 new console errors |

**Never, in any capture:** an animal on the road, the run-off or inside the barriers; an animal in the gorge or on the
lip; feet sliding; a T-pose; a chase, a kill or a comic reaction; a lion on the Victoria Falls track; elephants in the
rainforest; any of the four Phase 3 animal files or anything on the §2.4 list in a shipped build.

The one-sentence test, as in the VF spec: *would a guide from Victoria Falls say "yes, that's what you see"?*

## 8. Batch WL1, decisions, dependencies

**WL1 (about 90 min, after B04a; Victoria Falls and Savanna rebuilt once each).** Steps in §4.2, then WS1, WS2, WS4–WS8.
If B04a has not landed, do Savanna and the Victoria Falls land moments (VF-B1, VF-E2, VF-G1, VF-R1) and leave the river
moments for the next Victoria Falls slot.

| # | Decision | Recommendation |
|---|---|---|
| **D1** | Remove the four Phase 3 animals from the build (§2.1) | **Yes.** It costs the Savanna zebra and lions until D2 |
| **D2** | Buy or commission baboon, warthog, zebra, lion, impala, wildebeest (and proper elephant cow and calf) | Yes for baboon, warthog, zebra, lion: they carry three planned moments. Spend not estimated |
| D3 | Swifts in the spray (not confirmed) | Keep unless someone who knows the falls objects |
| D4 | Repaint the eagle's breast and belly to fish-eagle colours | Yes, small texture job |
| D5 | Fish eagle cry: synthesized or a recording | Audition first (§6) |

## 9. Sources

- ZimParks, Zambezi National Park ("herds of sable, kudu, impala, zebra, giraffe"; over 400 bird species): https://www.zimparks.org.zw/zambezi-national-park
- Zambezi National Park, Wikipedia: https://en.wikipedia.org/wiki/Zambezi_National_Park
- Victoria Falls Guide, animals in the rainforest (baboons, vervets, warthogs under the fence, bushbuck, banded mongoose, trumpeter hornbill, Schalow's turaco; elephants now fenced out): https://www.victoriafalls-guide.net/animals-in-the-rainforest.html
- National Geographic, Victoria Falls National Park (the fence keeps most large animals out of the Falls park): https://www.nationalgeographic.com/travel/article/everything-you-need-to-know-victoria-falls-national-park-zimbabwe
- Biology Insights, animals of Victoria Falls (elephants cross to the islands in the dry season). A weak source: https://biologyinsights.com/what-animals-live-in-victoria-falls/
- Discover Africa, wildlife at Victoria Falls (African fish eagle among recorded birds): https://discoverafrica.com/safaris/victoria-falls/what-wildlife-can-i-see-vic-falls
- Siyabona Africa, Victoria Falls birding (best birding: the river above the falls and the rainforest): https://www.siyabona.com/explore-victoria-falls-birding.html
- BirdLife, Batoka Gorge (Taita falcon, rock pratincole): https://datazone.birdlife.org/site/factsheet/batoka-gorge-iba-zimbabwe/text
- BirdLife, Mosi-oa-Tunya National Park and Batoka Gorge (black stork, rock pratincole): https://datazone.birdlife.org/site/factsheet/mosi-oa-tunya-national-park-and-batoka-gorge-iba-zambia/text
- BirdLife Zimbabwe, Batoka Gorge: https://www.birdlifezimbabwe.org/z012-bakota-gorge/
- Project documents: `docs/VICFALLS_SPEC.md`, `docs/TERRAIN_RESEARCH.md` §2, `docs/PHASE23_INTEGRATION_PLAN.md`, `docs/WORLD_AUDIO_PLAN.md`.

Not checked today: call recordings, prices of paid animal packs, a Victoria Falls bird checklist (BirdLife Zimbabwe has a
2017 PDF). Most wildlife sources above are travel guides, not surveys.
