# Sunscar Run — Sketchfab Asset Shopping List (2026-11-29)

All facts below come from Sketchfab Data API v3 search and model metadata (nothing was downloaded).
**Faces** = Sketchfab triangle count. **Size** = the measured glb archive size from the API (the gltf
zip is usually 5–40 % smaller). URLs use the short form `https://sketchfab.com/models/<uid>`, which
redirects to the model page.

Legend: ★ = recommended pick · BY = CC Attribution 4.0 (commercial use OK, credit required) ·
CC0 = public domain · NC/SA = fallback only · ™ = real-brand vehicle (fine for personal/prototype
builds; **selling the game needs brand licensing or a de-badged/fictional re-skin**) ·
⚠rip = the uploader's other models or description suggest it was extracted from a commercial game
(Real Racing 3, Gran Turismo, NFS, Asphalt…). Their CC-BY tag does not give rights the uploader never
held, so use these only for prototypes.

> **Licence alarm on the current hero car.** `Assets/Models/Porsche992GT3R` (MattDoesBlender) is
> **CC-BY-NC-SA** (per its CREDITS.txt), so it is **not commercial-safe**. The ★ player pick below is the
> same author's **CC-BY** Porsche 911 GT3 R. That author also uploads names like `volk_gt7` and
> `exmods_saleen_s1`, so the geometry's origin is not verified. Treat it as ⚠rip until the author
> confirms they made it.

Very few commercially licensed (CC0/BY) Sketchfab models show Zimbabwean or South African architecture
(township houses, Matapi hostels, Cape Dutch, Bo-Kaap, the Vic Falls bridge). Section 6 lists the gaps.
For those, kit-bash these packs and repaint them, or keep the ProBuilder builds.

---

## 1. Cars — player + AI roster

| Pick | Name | URL | Author | License | Faces | Size (MB) | Wheels / rig | Notes | Replaces |
|---|---|---|---|---|---|---|---|---|---|
| ★ Player | Porsche 911 GT3 R (Porsche Motorsport livery) | https://sketchfab.com/models/a8e576ea58c3442ba51914717011546e | MattDoesBlender | BY | 120,844 | 8.4 | Probably separate (same author as the current GT3 R, whose nodes are `WHEEL_LF/RF/LR/RR`, `RIM_BLUR_*`, `EXT_Carpaint_Inst`); verify | ™ ⚠rip (author provenance). Above the 100k hero budget, so strip `INT_*` on the LOD. A commercial-licence route for the GT3 R hero | Player Porsche (NC-SA) |
| ★ AI (A) | 2021 BMW M4 GT3 | https://sketchfab.com/models/0bc3c533179f428db2838e573e0d0b92 | MattDoesBlender | BY | 52,970 | 9.4 (2K tex) | Likely the same `WHEEL_*` convention; verify | ™ ⚠rip (author). Liveried variants also exist at 74k, 4K tex: `6a9fe871b60a4423981aa2e1d65270fb` (BMW Motorsport), `acec1989c5954ef6bd77226a44943859` (Century) | AI Porsche clone #1 |
| ★ AI (C/B) | Porsche 911 (930) Turbo 1975 | https://sketchfab.com/models/de1ffd344c41481892511f7fd332c136 | Lexyc16 | BY | 61,232 | 4.6 | Unknown; inspect | ™. Self-made in Blender (1,415 likes), clean | AI clone #2 |
| ★ AI (B) | Nissan Skyline R34 GT-R | https://sketchfab.com/models/ff8fb2251dfa4bb9979e7022c5a6666c | Lexyc16 | BY | 62,484 | 5.0 | Unknown | ™. Self-made; the author says it has "geometry problems" (fine at AI distance) | AI clone #3 |
| ★ AI (C) | BMW E36 M3 | https://sketchfab.com/models/762b90efd3dc413cb61c3e3c8097b8ac | TinoD2 | BY | 67,390 | 5.1 | Unknown | ™. Self-made (Blender tag), 443 likes | AI clone #4 |
| ★ AI (S) | Koenigsegg One:1 | https://sketchfab.com/models/b4e5a4c5fa5d4d45acd6715d3325254f | OneSteven | BY | 25,682 | 3.1 | Unknown | ™. A light hypercar, good for an AI LOD | AI clone #5 |
| alt (S) | Free Bugatti Chiron | https://sketchfab.com/models/374890e62c5a44e9a739ca638b6e0a18 | ALIEEEN | BY | 97,531 | 6.0 | Unknown | ™. The author states commercial use is allowed; has a modelling timelapse (self-made) | Hypercar class |
| alt (A) | 2018 Ferrari 488 GT3 | https://sketchfab.com/models/bb14ee3833564f349a317d704a506cd3 | ddiaz-design | BY | 53,444 | 4.0 | Unknown | ™ ⚠rip: the description says "Model from: Real Racing 3". Prototype only | Class A |
| alt (A) | 2015 Lamborghini Huracán GT3 | https://sketchfab.com/models/3e229d0e0f1a43bfa33748c485e56939 | ddiaz-design | BY | 64,016 | 4.7 | Unknown | ™ ⚠rip (Real Racing 3) | Class A |
| alt (D) | BMW E30 1985 (low poly) | https://sketchfab.com/models/9dea494b447e442fafbddfc7eccbf158 | roh3d | BY | 13,076 | 13.7 (4K tex) | Unknown | ™. Ideal AI/distant poly count; 811 likes | Class C/D |
| alt (D) | Honda Civic Type R EK9 (stylized) | https://sketchfab.com/models/599b4155e11d41ee9ea9d8306b4b5cff | marksform | BY | 3,440 | 0.5 | Unknown | ™. Very low poly, stylized; may clash with "stylized realism" | Class D |
| alt (D) | 2020 Toyota GR Yaris | https://sketchfab.com/models/44cb958908b94aa5aad0d856994f35a3 | supercarmodels | BY | 26,419 | 2.4 | Unknown | ™ ⚠rip (this uploader's catalogue looks game-extracted) | Class D |
| alt (C) | Mitsubishi Lancer Evo 6 | https://sketchfab.com/models/c3d5dcd8ff724bc88c46760d92fc5188 | heynic (vecarz) | BY | 80,904 | 5.0 | Unknown | ™ | Class C |
| alt (C) | 1999 Subaru Impreza WRX STi | https://sketchfab.com/models/6a03d829b90347258cdc6eba35957f1e | supercarmodels | BY | 17,519 | 2.6 | Unknown | ™ ⚠rip | Class C |
| alt (A) | Porsche 911 GT2 RS Clubsport | https://sketchfab.com/models/97947fc2a58b4e8b8ffa95e827a792e6 | supercarmodels | BY | 78,977 | 8.2 | Unknown | ™ ⚠rip | Class A |
| alt | Porsche Cayman 987 | https://sketchfab.com/models/8317284f38a043cfbdc1dfef22bade65 | Car2022 | BY | 61,637 | 2.8 | Unknown | ™ ⚠rip (NFS MW "Baron") | Class C |
| ★ Traffic | Generic passenger car pack | https://sketchfab.com/models/20f9af9b8a404d5cb022ac6fe87f21f5 | comrade1280 | BY | 69,312 (7 cars, ~7k each) | 26.7 | Unknown | **Trademark-free by design** (the author says so). Sedan, wagon, hatch, compact, coupe, minivan… | Mushikashika taxis, parked cars, a safe base for fictional racers |

The searches found no CC0 race cars worth using. A trademark-free roster needs the generic pack, or
commissioned or AI-assisted fictional bodies.

## 2. Kombis & traffic

| Pick | Name | URL | Author | License | Faces | Size (MB) | Wheels / rig | Notes | Replaces |
|---|---|---|---|---|---|---|---|---|---|
| ★ | Low Poly 2013 Toyota HiAce | https://sketchfab.com/models/f83b4ed4d8534efb81def77b6c1b642d | Alvin.Woodly | BY | 17,958 | 1.4 | Not rigged | ™. "Scaled to somewhat realistic measurements". **No textures** (material colours only), so add the white/blue band and route board in Unity | Primitive kombi (§2.7) |
| alt | Toyota HiAce Passenger Van 2020 | https://sketchfab.com/models/cddcf39773b84b62ac5f247d18eadda2 | aeroux | BY | 1,132 | 4.4 (4K tex) | — | ™. Ultra-low poly with a baked texture; good for parked rows | Kombi rank |
| alt | 2005 Toyota HiAce | https://sketchfab.com/models/a066fa74844c43878f7174d3ade85773 | supercarmodels | BY | 8,348 | 0.6 | — | ™ ⚠rip. The H200 body is the right Harare-era shape | Kombi |
| alt | Lagos Danfo Bus | https://sketchfab.com/models/41b71827dcc94339b627fb79d9a7adb7 | arcoma330 | BY | 40,922 | 14.6 | "Parts can be separated in Blender" | AI-generated (Meshy tag); has no glass. An African minibus look | Kombi variant |
| alt | Tulaga Ma3 Minibus (matatu) | https://sketchfab.com/models/037a598003964c22b252a9c3a33aa4dd | DoggFathera | BY | 90,394 | 12.5 | — | AI-generated, heavy for traffic | Future Nairobi |
| ★ | Generic Town Bus | https://sketchfab.com/models/14fe03d792914d51b6c6250b393c44fd | own.guest | BY | 55,542 | 4.0 | — | Generic (no brand). Repaint as a long-distance bus with a roof rack | Mbare Musika buses |
| ★ | Toyota Hilux Low Poly | https://sketchfab.com/models/87dc5e8d45724fe6b4b68b1f432976fc | sebodeweb | BY | 6,646 | 2.0 | — | ™. The bakkie | Parked traffic |
| alt | Toyota Hilux 1983 | https://sketchfab.com/models/d874f5e016fe41bd8461adb0c6d41ede | elkarimeldino | BY | 12,140 | 4.1 | — | ™. An older-fleet look | Bakkie |
| alt | Chevrolet C10 Pickup 1963 (low poly) | https://sketchfab.com/models/679354c151984747bb74310ec5af8995 | roh3d | BY | 16,527 | 32.9 | — | ™, 4K tex | Bakkie |
| ★ | LCT 3000 '95 truck | https://sketchfab.com/models/663a0953c038434a918cb85725c88ffa | DanielZhabotinsky | BY | 18,947 | 11.5 | — | Fictional brand; this author's whole fictional series is consistent and high quality (1.5k likes) | Lorry |
| alt | RUSTY TRUCK | https://sketchfab.com/models/0e44906698d74142a58cd90addbba927 | randombug | BY | 5,793 | 8.0 (8K tex) | — | A wreck for Siyaso "garage alley" | Set dressing |
| ★ | Honda CB750F 1970 | https://sketchfab.com/models/f121301624174b179ca4d50158797b03 | Alex.Ka. | BY | 37,041 | 2.5 | — | ™ | Motorbike |
| ★ | Wheelbarrow_13_MB | https://sketchfab.com/models/4bc60cee597d4330998d411d71ac58e3 | ahmagh2e | BY | 5,756 | 11.7 | — | Metal barrow, the type used in Mbare | Pushcarts |
| alt | Wheelbarrow | https://sketchfab.com/models/b6b571899d484eb1b0f8798d1ba30d80 | Peter.Nox | BY | 2,252 | 28.7 | — | Heavy textures | — |
| gap | Scotch cart / donkey cart | — | — | — | — | — | — | None found (only a "Cart and beer barrels", `b6e30643e3ab49e79c05702582a7684b`, BY 19.6k, 1.4 MB). Build it in ProBuilder | — |

## 3. People

| Pick | Name | URL | Author | License | Faces | Size (MB) | Rig / anim | Notes | Replaces |
|---|---|---|---|---|---|---|---|---|---|
| ★ | Ps2-style Senegalese Casamance male & female | https://sketchfab.com/models/cd34fcf7d3e94368ac1364c97841af2e | humansoftheworld | BY | 7,225 | 17.2 | Rigged, **4 animations** | Respectful photo-painted West African characters, from a series built on real phenotypes. The best near-camera spectators, vendors and marshals found. Recolour the clothes for Zimbabwe | Capsule spectators near the track, touts, vendors |
| ★ | Low Detail Animated Crowd | https://sketchfab.com/models/4fe76fdec12d456f9b0db06b45cc53d6 | shahriyarshahrabi | BY | 10,254 | 1.7 | Rigged, 1 anim | Single material, "meant to be viewed from far away". Tint the skin and shirts in a shader | Grandstand and bank crowd blocks |
| alt | WIP – Lowpoly People – 2 | https://sketchfab.com/models/4cf6f452719c4363bab5faddbc221391 | norgeotloic | BY | 36,000 (~1,500 per person) | 9.1 | Static poses | Body scans; mixed ethnicities; 1,744 likes | Static spectators |
| alt | Low-Poly Construction workers (animated) | https://sketchfab.com/models/7b62e6e1b58c476f8b421dd007a4ff90 | jungle_jim | BY | 7,180 | 4.7 | Animated | Pothole-filler NPC, marshals | Pothole filler |
| alt | African MakeHuman Character (PBR) | https://sketchfab.com/models/1a88f2e4a0724c639e81e6fe92587b9c | gluttonia | BY | 24,832 | 21.0 | Not rigged | Black woman singer; the author says the textures are not optimal | Garage / podium NPC |

None of the CC0/BY crowd packs depict Black African people well. Medium-term, generate a crowd with
MakeHuman (CC0 output) or Mixamo, and use the Casamance pair for close shots.

## 4. Trees & vegetation

| Pick | Name | URL | Author | License | Faces | Size (MB) | Notes | Replaces |
|---|---|---|---|---|---|---|---|---|
| ★ | JACARANDA_TREE | https://sketchfab.com/models/380a2c4bfa6d4ac5b73dc6b001651b4c | RokoSama | BY | 32,003 | **153.1** (4K tex) | Purple flowering dome, 1 animation (probably wind). Over the 15k tree budget: use it as LOD0 and add a billboard LOD. Set the texture max size to 1K in Unity | Primitive jacarandas (Musika Straight, Jacaranda Hairpin) |
| alt | Realistic HD Blue jacaranda (37/40) | https://sketchfab.com/models/6dd4da2c2b2849fdb49ababc2b312db3 | PlantCatalog | BY | 40,474 | 13.7 (8K tex) | Correct species (*J. mimosifolia*), LODs included, but **juvenile, 3.9 m** tall (free samples are infants or juveniles). Scaling up looks spindly. Variants at 12–16k faces are 2.5 m infants: `502e2c6bf3f74e9b902e5bc6cdf24b68`, `f2c237c1669f4af1bd32ff6986942946`, `cfd58ab94e9149eb9f42536f25eaeb39` | Jacaranda fallback |
| ★ | Acacia tree | https://sketchfab.com/models/bb14c2bb679b4d0bb1c578a27e2ddabf | evolveduk | BY | 8,123 | 7.9 | Umbrella acacia, 287 likes, within budget | Savanna / Kopje / Vic Falls woodland |
| alt | Free Acacia African | https://sketchfab.com/models/8ecbf19fc881403c8183cfe3892371ea | horatimer | BY | 33,892 | 5.1 | Tagged for Unity | Acacia |
| alt | Acacia Trees FREE Low Poly | https://sketchfab.com/models/51ec4d9884584c3591c6e7e08ae0b18e | LadyLionStudios | BY | 14,640 (~4k each) | 11.9 | Several trees per file, alpha leaves | Acacia variety |
| ★ | Realistic HD African baobab (1/20) | https://sketchfab.com/models/d42e970e89ce43f9b06cfef4d466eb7f | PlantCatalog | BY | 40,163 | 8.1 | *Adansonia digitata*, infant 5.3 m; scale ×4 for a "Big Tree" read (a baobab's squat shape tolerates this) | Vic Falls Big Tree |
| alt | Realistic HD African baobab (11/20) | https://sketchfab.com/models/3a5e785df05e4b4f88954887e62b6bd2 | PlantCatalog | BY | 27,424 | 6.9 | Lighter variant | Baobab |
| ★ | Realistic HD Candelabra tree (1/40) | https://sketchfab.com/models/0ecb4a905ebb438fa989edae8de9c5dc | PlantCatalog | BY | 18,532 | 13.7 (8K tex) | Euphorbia candelabrum, an African succulent tree. A kopje / gorge-rim accent | Kopje Corner |
| ★ | Coconut Palm | https://sketchfab.com/models/26e787f2ff2e4c0fb004c3b0210805a3 | evolveduk | BY | 7,432 | 11.8 | 791 likes | Vic Falls palms (stand-in for ivory/wild date palms), Cape Town waterfront |
| alt | Realistic HD Date palm (17/78) | https://sketchfab.com/models/9a6e53a3c4a94c3c8144492709fca607 | PlantCatalog | BY | 29,650 | 19.6 | Closer to the wild date palm of the rainforest | Vic Falls rainforest |
| alt | Palm Tree Pack LOWPOLY | https://sketchfab.com/models/fd439b0f82c34497aabb21c68ad2fb34 | evan4129 | BY | 8,921 | 34.2 | Several palms | Palms |
| ★ | Umbrella Pine | https://sketchfab.com/models/0de584cdb07a408c8e411d892cb2c9a7 | rhcreations | BY | 13,208 | 2.1 | Stone-pine silhouette, alpha leaves | Cape Town roadside pines |
| ★ | Bush models pack (game-ready, LODs) | https://sketchfab.com/models/f2d9ffd3e6a94cf0b9464ccd66a4c2f8 | lolipop_1707 | BY | 23,301 | 8.0 | LODs included | Verge bushes, fynbos stand-in |
| ★ | Dry grass | https://sketchfab.com/models/d1484537470441b999d37077aeb9b47a | Pixel-bit | BY | 112 | 4.8 | Dry-season verge grass, 514 likes | Verges |
| alt | Grass Pack LP | https://sketchfab.com/models/3352f9d646ec4f25b8aeb28e4232814a | juhyt80 | BY | 324 | 1.4 | Green clumps | Rainy-season verges |
| ★ | Lowpoly Rocks – Free Download | https://sketchfab.com/models/c5da5675001f4bec9ecfbc8343453417 | norgeotloic | BY | 12,599 | 9.1 | Rock set, 1,781 likes | Kopje boulders, balancing rocks |
| alt | Free Pack – Rocks Stylized | https://sketchfab.com/models/7c60b4d1b8ab4187965f30c5e0212fc0 | polyone | BY | 3,076 | 7.9 | Rounded granite-like shapes | Balancing rocks |
| alt | Rockcliff | https://sketchfab.com/models/3e3b2d1cfda0493da4e1ec150f046c41 | bumstrum | BY | 7,152 | 8.0 | Cliff piece | Batoka Gorge, Chapman's Peak |
| gap | Msasa, mopane, flamboyant, mango, protea/fynbos, bougainvillea | — | — | — | — | — | No usable CC0/BY hits. Recolour the acacia or bush pack (msasa red flush, flamboyant red) or use SpeedTree / Unity Terrain trees | — |

## 5. Roads & road furniture

| Pick | Name | URL | Author | License | Faces | Size (MB) | Notes | Replaces |
|---|---|---|---|---|---|---|---|---|
| ★ | Lowpoly Concrete Barrier | https://sketchfab.com/models/e0fb4ba5ee434433bbdb4a16aaa2f8fb | l0wpoly | BY | 82 | 0.9 | Jersey barrier, ideal for instancing | Concrete barriers |
| alt | Concrete road barrier (photoscanned) | https://sketchfab.com/models/a09622c043724a1b92e7920b22edb6bf | widthRider | BY | 5,138 | 5.1 | More realistic | Hero barriers near the start/finish |
| alt | Barrier & Traffic Cone Pack | https://sketchfab.com/models/23c4dfca76a24bf0b21894847867af2a | sabriayes | BY | 5,138 | 83.8 | Heavy textures | — |
| ★ | Barricade Set (low poly) | https://sketchfab.com/models/209e7dc032de483cae12eb5c3e7f1bcf | TampaJoey | BY | 8,157 | 0.7 | Cones, barricades | Cones, marshal barriers |
| ★ | Traffic Lights [Street Assets Vol. 02] | https://sketchfab.com/models/ab3efdd259a54d4aba5f878eacbe3f20 | whisper.alt | BY | 3,946 | 16.2 | Generic three-aspect head | "Robots" (one dark) |
| ★ | Road Traffic Sign | https://sketchfab.com/models/13eeb2da01c046a1a0fc8ce8a7e262ab | jacky15621419 | BY | 7,210 | 4.0 | 1,361 likes. Re-texture to SADC red/white | Road signs |
| ★ | Rooftop Utility Pole | https://sketchfab.com/models/9ed483258b8b45a898783270a6544286 | TomasKiniulis | BY | 15,892 | 14.7 | Closest pole with crossarm and insulators found. Swap in a wood material for ZESA | ZESA poles (keep the LineRenderer wires) |
| alt | Street Asset Pack | https://sketchfab.com/models/f3eb47d02e2e4ab290e66752fa354b48 | vmatthew | BY | 37,840 | **151.4** | Lamps, bins, hydrants… (1,585 likes); heavy | Street lamps, bollards |
| ★ | [FREE] Modular Road – CozySeries | https://sketchfab.com/models/c6232fcfe5de4ea18c94848e01d00c10 | SimplePolygon | BY | 17,745 | 0.8 | Stylized road kit; mainly useful for kerb/marking ideas, since the track itself stays on Unity Splines | Kerbs |
| gap | Asphalt / dirt PBR textures, manholes, armco | — | — | — | — | — | Sketchfab is a poor source for these. Use ambientCG / Poly Haven (CC0) textures | Road surface |

## 6. Buildings

| Pick | Name | URL | Author | License | Faces | Size (MB) | Notes | Replaces |
|---|---|---|---|---|---|---|---|---|
| ★ | Modular Slums | https://sketchfab.com/models/e2b6f532e1fe4f7280890971d78183f4 | alexferrart3D | BY | 17,328 | 4.3 (512 tex) | Corrugated-tin and block modules. **Tone risk**: built as a "slum" kit. Use the modules to make *tidy, painted* tuckshops and houses (cream/ochre walls, painted sign bands), never as ruin dressing (TERRAIN_RESEARCH §4) | Tuckshops, single-storey houses (Flats Carousel outside) |
| ★ | Simple 90's Kiosk | https://sketchfab.com/models/a04e69a838054f7cb39a635943ab9b0d | Vagabondare | BY | 1,668 | 3.4 | Small kiosk; add a hand-painted fictional sign band | Tuckshops / spaza |
| alt | LOWPOLY STYLIZED GHETTO CITY PACK | https://sketchfab.com/models/837d0d13a7224ea5a08b1fdc83bef432 | canakdemir | BY | 5,425 | 1.9 | Cartoon; **referenced from a "poor dirty houses" vector**, so it conflicts with the depiction rules. Only individual roofs/props are usable | — |
| alt | Asian Shop Pack Free Gameready | https://sketchfab.com/models/2f603ad8d5c640f7b9794f6916f9fbdd | abhayexe | BY | 39,203 | 22.7 | Well-made PBR shopfronts (778 likes); Hong Kong styling needs re-signing | Shopfront rows |
| alt | Casual Village Buildings Pack | https://sketchfab.com/models/3c4999b06eb04e89bea65144302cebcb | Kelni | BY | 17,546 | 1.0 | Stylized small houses | Houses |
| ★ | Double Brick Apartment Block | https://sketchfab.com/models/1c5ff0638a9a4c63bccce4510b76c66e | novusod | BY | 7,130 | 1.8 | A low-rise block; repaint two-tone, add walkways and laundry | Matapi-style flats |
| alt | Jade Apartment Block | https://sketchfab.com/models/4fcd254849a749c5b4e71b9f95dff22f | novusod | BY | 4,952 | 1.6 | Same series | Flats |
| alt | Free Low Poly Simple Urban City pack | https://sketchfab.com/models/310c806355814c3794f5e3022b38db85 | moldydoldy | BY | 37,780 | 2.6 | Blocky towers | Harare CBD skyline (z −600…−900) |
| ★ | Troyes Market Hall | https://sketchfab.com/models/704dee7fa5e54cbc88de174ea1272b60 | Lost_Gecko | BY | 4,618 | 2.0 | Open-sided hall; re-roof in rust tin | Market hall shed (Market Chicane) |
| ★ | Gas station | https://sketchfab.com/models/eeb913b90b4344ddbd7852f82a7ef160 | Elbolilloduro | BY | 51,967 | 10.8 | 918 likes; re-brand as "Ubuntu Fuel". Props pack `8fcd52f1b12e4b4296589b4c6328b777` (BY, 12.7k, 4.8 MB) | Fuel station |
| alt | Modular modernist Mediterranean buildings kit | https://sketchfab.com/models/77d55a1a3d144af2975b22b4b439d854 | ChristosRami.studio | BY | 14,750 | 1.5 | Flat-roofed whitewashed houses. Paint pink/blue/green as a **Bo-Kaap** stand-in | Bo-Kaap row |
| alt | European Buildings Asset Pack 1 | https://sketchfab.com/models/b35bb99dac624919b40fb3fdf59b438a | EddyNL | BY | 19,331 | 6.4 | Colonial-ish facades | V&A Waterfront, Vic Falls town |
| gap | Rufaro stadium, Victoria Falls steel arch bridge, Cape Dutch gables, Vic Falls Hotel, safari lodge, mosque/kramat | — | — | — | — | — | Nothing usable (CC0/BY, game-ready) found. Keep the ProBuilder builds. The bridge suits a procedural arch truss in code | — |

## 7. Market & street props

| Pick | Name | URL | Author | License | Faces | Size (MB) | Notes | Replaces |
|---|---|---|---|---|---|---|---|---|
| ★ | fruit market stall | https://sketchfab.com/models/2ec1f5d7b3c840b3a9d010bd24e482d8 | Isa_van_den_Bosch | BY | 19,656 | 2.8 | A full stall with produce. Swap the roof for corrugated tin | Primitive market stalls |
| ★ | Market Props | https://sketchfab.com/models/224de833ac6441f095d04df0074c1135 | shonesplash3 | BY | 29,176 | 2.2 (no tex) | Crates, barrels, pots, baskets, rugs, fruit | Produce piles, crates |
| alt | Fruit Stall | https://sketchfab.com/models/acf6ea360b0e4bf1bb342bd91651c773 | zainn3820 | BY | 28,644 | 4.2 | Tagged Unity | Stall variant |
| alt | Vietnamese Meat Market stall | https://sketchfab.com/models/0cd04f3c727347d9899b52b9b88be871 | ngdkh | BY | 3,689 | 1.9 | Low-poly table stall | Butchery stall |
| alt | Low-Poly Fruit Box Assets | https://sketchfab.com/models/9c66e47273b14057a1c6a646336cffda | Bowen154 | BY | 1,996 | 18.7 | Fruit crates, 679 likes | Crates |
| ★ | Street food vendor's cart | https://sketchfab.com/models/d835c7a31e504efc8877d03278ed42a7 | ajith009 | BY | 2,180 | 0.6 | Pushcart | Pushcarts |
| ★ | Low-Poly Tires | https://sketchfab.com/models/ee5c23e22d754841ab101fa3f6f55a9e | commonspence | BY | 8,016 | 1.9 | Loose tyres | Siyaso garage alley |
| ★ | Modular Urban Fence Pack (graffiti) | https://sketchfab.com/models/1cf3690327bd449881ba6857d8fe7caf | TampaJoey | BY | 39,031 | 22.5 | Concrete panel walls: re-texture as durawall | Durawalls / mural wall |
| alt | Chain link fence pack | https://sketchfab.com/models/777e50cd6e5d4db99d70bf7b20370f7a | TampaJoey | BY | 17,554 | 10.9 | — | Catch fencing |
| gap | Plastic chairs, umbrellas/parasols, water tanks (JoJo), billboards | — | — | — | — | — | Keep the primitives / TMP billboards; water tanks are simple cylinders | — |

## 8. Race infrastructure

| Pick | Name | URL | Author | License | Faces | Size (MB) | Notes | Replaces |
|---|---|---|---|---|---|---|---|---|
| ★ | Racetrack tire stack standard (v2) | https://sketchfab.com/models/65cc7bcf581646a3bc42cf31d0580bcb | mira9 | BY | 960 | 1.6 | Race tyre stack. Instance it; keep the ribbon collider | Tyre walls |
| alt | Old, dirty, stacked tires (PBR) | https://sketchfab.com/models/f9d64bd1fdde49fe8571f83f59114663 | ZiemniaQ | BY | 2,478 | 8.1 | Grungier | Garage alley stacks |
| ★ | Starting Line | https://sketchfab.com/models/ecb35b3e5b424f9dbf54174e6c5907de | Yanez-Designs | BY | 4,248 | 0.4 | Start arch | S/F gantry |
| ★ | Stadium Seats_13_MB | https://sketchfab.com/models/aa6b8b710ed348a8990e2cf876024d15 | ahmagh2e | BY | 20,730 | 12.5 | Seating module | Grandstand tiers |
| ★ | Stadium Light | https://sketchfab.com/models/425625d154084a29a194dd2b0bb52fd5 | thundermind | BY | 67,482 | 5.0 | Heavy for a light tower; decimate | Rufaro floodlights |
| gap | Pit garages, marshal posts, flags | — | — | — | — | — | Keep ProBuilder builds | — |

## 9. Optional — animals, boats, cranes

| Pick | Name | URL | Author | License | Faces | Size (MB) | Anim | Notes |
|---|---|---|---|---|---|---|---|---|
| ★ | African Bush Elephant | https://sketchfab.com/models/a0f877427dcf492a8dc7bcac4751f0a8 | planeta-elefante | BY | 4,806 | 11.0 | 20 | Same author has Lion, Hippo and Zebra, a consistent set |
| ★ | Zebra | https://sketchfab.com/models/98011fb6420246b0b2ddf56170316871 | planeta-elefante | BY | 2,094 | 1.4 | 5 | Savanna backdrop |
| ★ | Lion | https://sketchfab.com/models/e5adb6265b944c5990031a9aa93ee316 | planeta-elefante | BY | 3,984 | 1.8 | 11 | — |
| alt | Hippopotamus | https://sketchfab.com/models/c5c2aefc123241dfa5a77f8a3a345796 | planeta-elefante | BY | 6,566 | 1.7 | 9 | Zambezi |
| ★ | Frickie's yacht | https://sketchfab.com/models/1afd320662384bc0910f1778e9cb5eae | dannzjs | BY | 70,770 | 6.6 | — | Cape Town harbour (tagged South Africa) |
| alt | Shipping containers | https://sketchfab.com/models/cc3f7136710f4905905eae1d10ac50b7 | jeandiz | BY | 48 | **126.0** (4K) | — | Waterfront; textures are the cost |
| gap | Giraffe, baboon, harbour crane | — | — | — | — | — | — | None found in CC0/BY with downloads |

---

## Download sets

Sizes are glb archives as reported by the API. In Unity, the imported Library cache roughly doubles
or triples disk use, so budget **~2.5× the download**.

### Phase 1 — highest visual impact (≈ 256 MB download, ≈ 650 MB on disk after import)

| # | Asset | uid | License | Faces | glb MB |
|---|---|---|---|---|---|
| 1 | Porsche 911 GT3 R (player) | a8e576ea58c3442ba51914717011546e | BY | 120,844 | 8.4 |
| 2 | 2021 BMW M4 GT3 | 0bc3c533179f428db2838e573e0d0b92 | BY | 52,970 | 9.4 |
| 3 | Porsche 911 (930) Turbo | de1ffd344c41481892511f7fd332c136 | BY | 61,232 | 4.6 |
| 4 | Nissan Skyline R34 GT-R | ff8fb2251dfa4bb9979e7022c5a6666c | BY | 62,484 | 5.0 |
| 5 | BMW E36 M3 | 762b90efd3dc413cb61c3e3c8097b8ac | BY | 67,390 | 5.1 |
| 6 | Koenigsegg One:1 | b4e5a4c5fa5d4d45acd6715d3325254f | BY | 25,682 | 3.1 |
| 7 | Generic passenger car pack (traffic) | 20f9af9b8a404d5cb022ac6fe87f21f5 | BY | 69,312 | 26.7 |
| 8 | Low Poly 2013 Toyota HiAce (kombi) | f83b4ed4d8534efb81def77b6c1b642d | BY | 17,958 | 1.4 |
| 9 | JACARANDA_TREE | 380a2c4bfa6d4ac5b73dc6b001651b4c | BY | 32,003 | 153.1 |
| 10 | Acacia tree | bb14c2bb679b4d0bb1c578a27e2ddabf | BY | 8,123 | 7.9 |
| 11 | Modular Slums (tin house/shop modules) | e2b6f532e1fe4f7280890971d78183f4 | BY | 17,328 | 4.3 |
| 12 | Simple 90's Kiosk (tuckshop) | a04e69a838054f7cb39a635943ab9b0d | BY | 1,668 | 3.4 |
| 13 | Low Detail Animated Crowd | 4fe76fdec12d456f9b0db06b45cc53d6 | BY | 10,254 | 1.7 |
| 14 | Ps2 Senegalese Casamance male & female | cd34fcf7d3e94368ac1364c97841af2e | BY | 7,225 | 17.2 |
| 15 | fruit market stall | 2ec1f5d7b3c840b3a9d010bd24e482d8 | BY | 19,656 | 2.8 |
| 16 | Market Props | 224de833ac6441f095d04df0074c1135 | BY | 29,176 | 2.2 |
| | **Total** | | | | **≈ 256.3** |

If the 153 MB jacaranda is too heavy, swap in PlantCatalog jacaranda 37/40 (`6dd4da2c2b2849fdb49ababc2b312db3`,
13.7 MB). That brings Phase 1 to ≈ 117 MB, but the tree is a 3.9 m juvenile.

### Phase 2 — finish Mbare (≈ 235 MB)
Danfo bus (14.6) · Generic Town Bus (4.0) · Hilux Low Poly (2.0) · LCT 3000 truck (11.5) · Honda CB750 (2.5) ·
Wheelbarrow_13_MB (11.7) · Double Brick + Jade apartment blocks (3.4) · Simple Urban City skyline (2.6) ·
Casual Village Buildings (1.0) · Gas station (10.8) · Troyes Market Hall (2.0) · Lowpoly Concrete Barrier (0.9) ·
photoscanned barrier (5.1) · Racetrack tire stack (1.6) · old stacked tires (8.1) · Traffic Lights Vol. 02 (16.2) ·
Road Traffic Sign (4.0) · Rooftop Utility Pole (14.7) · Barricade Set (0.7) · Chain link fence (10.9) ·
Modular Urban Fence (22.5) · Starting Line (0.4) · Stadium Seats (12.5) · Stadium Light (5.0) · Bush pack (8.0) ·
Dry grass (4.8) · Grass Pack LP (1.4) · Lowpoly Rocks (9.1) · Rocks Stylized (7.9) · Lowpoly People 2 (9.1) ·
Construction workers (4.7) · Low-Poly Fruit Box (18.7) · vendor cart (0.6) · Low-Poly Tires (1.9).

### Phase 3 — Victoria Falls, Cape Town, roster expansion, wildlife (≈ 207 MB; ≈ 333 MB with containers)
Baobab 1/20 + 11/20 (15.0) · Candelabra tree (13.7) · Coconut Palm (11.8) · Date palm (19.6) · Umbrella Pine (2.1) ·
Rockcliff (8.0) · Mediterranean kit (1.5) · European Buildings (6.4) · Frickie's yacht (6.6) · Elephant/Zebra/Lion/Hippo (15.9) ·
Ferrari 488 GT3 (4.0) · Bugatti Chiron (6.0) · GR Yaris (2.4) · Civic EK9 (0.5) · WRX STi (2.6) · Evo 6 (5.0) · Cayman (2.8) ·
Generic civil service vehicles pack (56.0, `8ff2a13f30914932a70c7950cfa58465`) · Rusty Kiosk (6.1, `882bfc1b677f48eb82d6dc9f7516c299`) ·
African MakeHuman character (21.0) · optional Shipping containers (126.0).

### Total disk
≈ **0.83 GB of downloads** for all three phases, or **≈ 2–2.5 GB** after Unity import (Library cache, plus
optional extracted textures). The disk had 2.6 GB free this morning and about 6 GB now. Free more space
before Phase 2 using `~/Desktop/DISK_CLEANUP_REPORT_2026-11-29.md`.

---

## Attribution block (credits screen) — ★ picks

```
3D models from Sketchfab, licensed under Creative Commons Attribution 4.0 (CC BY 4.0) unless noted.
Porsche 911 GT3 R (Porsche Motorsport) — MattDoesBlender — CC BY 4.0 — https://sketchfab.com/models/a8e576ea58c3442ba51914717011546e
2021 BMW M4 GT3 — MattDoesBlender — CC BY 4.0 — https://sketchfab.com/models/0bc3c533179f428db2838e573e0d0b92
Porsche 911 (930) Turbo 1975 — Lexyc16 — CC BY 4.0 — https://sketchfab.com/models/de1ffd344c41481892511f7fd332c136
Nissan Skyline R34 GT-R — Lexyc16 — CC BY 4.0 — https://sketchfab.com/models/ff8fb2251dfa4bb9979e7022c5a6666c
BMW E36 M3 — TinoD2 — CC BY 4.0 — https://sketchfab.com/models/762b90efd3dc413cb61c3e3c8097b8ac
Koenigsegg One:1 — OneSteven — CC BY 4.0 — https://sketchfab.com/models/b4e5a4c5fa5d4d45acd6715d3325254f
Generic passenger car pack — comrade1280 — CC BY 4.0 — https://sketchfab.com/models/20f9af9b8a404d5cb022ac6fe87f21f5
Low Poly 2013 Toyota HiAce — Alvin.Woodly — CC BY 4.0 — https://sketchfab.com/models/f83b4ed4d8534efb81def77b6c1b642d
Generic Town Bus — own.guest — CC BY 4.0 — https://sketchfab.com/models/14fe03d792914d51b6c6250b393c44fd
Toyota Hilux Low Poly — sebodeweb — CC BY 4.0 — https://sketchfab.com/models/87dc5e8d45724fe6b4b68b1f432976fc
LCT 3000 '95 — DanielZhabotinsky — CC BY 4.0 — https://sketchfab.com/models/663a0953c038434a918cb85725c88ffa
Honda CB 750 F Super Sport 1970 — Alex.Ka. — CC BY 4.0 — https://sketchfab.com/models/f121301624174b179ca4d50158797b03
Wheelbarrow_13_MB — ahmagh2e — CC BY 4.0 — https://sketchfab.com/models/4bc60cee597d4330998d411d71ac58e3
Ps2 style Senegalese Casamance male and female — humansoftheworld — CC BY 4.0 — https://sketchfab.com/models/cd34fcf7d3e94368ac1364c97841af2e
Low Detail Animated Crowd — shahriyarshahrabi — CC BY 4.0 — https://sketchfab.com/models/4fe76fdec12d456f9b0db06b45cc53d6
JACARANDA_TREE — RokoSama — CC BY 4.0 — https://sketchfab.com/models/380a2c4bfa6d4ac5b73dc6b001651b4c
Acacia tree — evolveduk — CC BY 4.0 — https://sketchfab.com/models/bb14c2bb679b4d0bb1c578a27e2ddabf
Realistic HD African continental baobab (1/20) — PlantCatalog — CC BY 4.0 — https://sketchfab.com/models/d42e970e89ce43f9b06cfef4d466eb7f
Realistic HD Candelabra tree (1/40) — PlantCatalog — CC BY 4.0 — https://sketchfab.com/models/0ecb4a905ebb438fa989edae8de9c5dc
Coconut Palm — evolveduk — CC BY 4.0 — https://sketchfab.com/models/26e787f2ff2e4c0fb004c3b0210805a3
Umbrella Pine — rhcreations — CC BY 4.0 — https://sketchfab.com/models/0de584cdb07a408c8e411d892cb2c9a7
Bush models pack (gameready, LODs) — lolipop_1707 — CC BY 4.0 — https://sketchfab.com/models/f2d9ffd3e6a94cf0b9464ccd66a4c2f8
Dry grass — Pixel-bit — CC BY 4.0 — https://sketchfab.com/models/d1484537470441b999d37077aeb9b47a
Lowpoly Rocks — norgeotloic — CC BY 4.0 — https://sketchfab.com/models/c5da5675001f4bec9ecfbc8343453417
Lowpoly Concrete Barrier — l0wpoly — CC BY 4.0 — https://sketchfab.com/models/e0fb4ba5ee434433bbdb4a16aaa2f8fb
Barricade Set — TampaJoey — CC BY 4.0 — https://sketchfab.com/models/209e7dc032de483cae12eb5c3e7f1bcf
Traffic Lights [Street Assets Vol. 02] — whisper.alt — CC BY 4.0 — https://sketchfab.com/models/ab3efdd259a54d4aba5f878eacbe3f20
Road Traffic Sign — jacky15621419 — CC BY 4.0 — https://sketchfab.com/models/13eeb2da01c046a1a0fc8ce8a7e262ab
Rooftop Utility Pole — TomasKiniulis — CC BY 4.0 — https://sketchfab.com/models/9ed483258b8b45a898783270a6544286
[FREE] Modular Road - CozySeries — SimplePolygon — CC BY 4.0 — https://sketchfab.com/models/c6232fcfe5de4ea18c94848e01d00c10
Modular Slums — alexferrart3D — CC BY 4.0 — https://sketchfab.com/models/e2b6f532e1fe4f7280890971d78183f4
Simple 90's Kiosk — Vagabondare — CC BY 4.0 — https://sketchfab.com/models/a04e69a838054f7cb39a635943ab9b0d
Double Brick Apartment Block — novusod — CC BY 4.0 — https://sketchfab.com/models/1c5ff0638a9a4c63bccce4510b76c66e
Troyes Market Hall — Lost_Gecko — CC BY 4.0 — https://sketchfab.com/models/704dee7fa5e54cbc88de174ea1272b60
Gas station — Elbolilloduro — CC BY 4.0 — https://sketchfab.com/models/eeb913b90b4344ddbd7852f82a7ef160
fruit market stall — Isa_van_den_Bosch — CC BY 4.0 — https://sketchfab.com/models/2ec1f5d7b3c840b3a9d010bd24e482d8
Market Props — shonesplash3 — CC BY 4.0 — https://sketchfab.com/models/224de833ac6441f095d04df0074c1135
STREET FOOD VENDORS CART — ajith009 — CC BY 4.0 — https://sketchfab.com/models/d835c7a31e504efc8877d03278ed42a7
Low-Poly Tires — commonspence — CC BY 4.0 — https://sketchfab.com/models/ee5c23e22d754841ab101fa3f6f55a9e
Modular Urban Fence Pack — TampaJoey — CC BY 4.0 — https://sketchfab.com/models/1cf3690327bd449881ba6857d8fe7caf
Racetrack tire stack standard (v2) — mira9 — CC BY 4.0 — https://sketchfab.com/models/65cc7bcf581646a3bc42cf31d0580bcb
Starting Line — Yanez-Designs — CC BY 4.0 — https://sketchfab.com/models/ecb35b3e5b424f9dbf54174e6c5907de
Stadium Seats_13_MB — ahmagh2e — CC BY 4.0 — https://sketchfab.com/models/aa6b8b710ed348a8990e2cf876024d15
Stadium Light — thundermind — CC BY 4.0 — https://sketchfab.com/models/425625d154084a29a194dd2b0bb52fd5
African Bush Elephant — planeta-elefante — CC BY 4.0 — https://sketchfab.com/models/a0f877427dcf492a8dc7bcac4751f0a8
Zebra — planeta-elefante — CC BY 4.0 — https://sketchfab.com/models/98011fb6420246b0b2ddf56170316871
Lion — planeta-elefante — CC BY 4.0 — https://sketchfab.com/models/e5adb6265b944c5990031a9aa93ee316
Frickie's yacht — dannzjs — CC BY 4.0 — https://sketchfab.com/models/1afd320662384bc0910f1778e9cb5eae
```
CC BY also requires stating if changes were made (e.g. "recoloured, re-roofed"). Add "Modified by the
Sunscar Run team" after any asset you repaint. Keep a `CREDITS.txt` next to each glb, as the Porsche folder does.

---

## Integration notes

- **Import (glTFast).** Download the **glb** (single file) rather than the gltf zip. Put each asset under
  `Assets/SunscarRun/Art/<Category>/<Name>/` with a `CREDITS.txt`. Set texture import max size per asset:
  1K for AI cars, props and trees; 2K for the hero car. Several picks ship 4K–8K textures (PlantCatalog
  8K, JACARANDA 4K), so downscale them or disk, VRAM and build size balloon.
- **Car wheels.** `AgentScripts/BuildScene.cs` currently finds wheels by exact name: `WHEEL_LF`,
  `WHEEL_RF`, `WHEEL_LR`, `WHEEL_RR`. It also hides `RIM_BLUR_*` and paints `EXT_Carpaint_Inst*`. Only the
  MattDoesBlender cars are likely to follow this convention, and that is unconfirmed: no model's
  metadata or tags reveal its node names. For every other car:
  1. after import, list the hierarchy (a one-off editor script that logs transform names);
  2. add per-car wheel node names (and a paint-material name) to `VehicleConfig`, instead of the hard-coded
     `"WHEEL_" + id`;
  3. if the wheels are merged into the body (common in low-poly and ripped models), split them in Blender
     into four objects with the hub at the origin before import. Check the Koenigsegg, Civic EK9, HiAce
     and generic pack first; low-poly uploads are the most likely to have merged wheels.
- **Scale and orientation.** Most uploads give no real-world scale (only the HiAce says "somewhat realistic").
  Keep the existing approach: orient by the front/rear wheel axis, then scale by a known length (GT3 R 4.62 m;
  use the real length per car, e.g. HiAce H200 ≈ 4.7 m, E36 ≈ 4.43 m, R34 ≈ 4.6 m). Normalise trees by height
  (jacaranda 8–10 m, acacia 6–8 m, baobab ×4 to about 20 m) and people to 1.6–1.8 m.
- **Performance.** Six cars: the hero at 121k plus five AI at 25–67k is about 400k car triangles. Run the
  existing `LiteStrip` on AI cars, and generate LOD1/LOD2 (Unity LOD Group with decimated meshes, or
  gltfpack/Blender Decimate) so distant cars land at 5–15k. The jacaranda (32k) and PlantCatalog trees
  (13–40k) exceed the 15k tree budget, so use LOD0 near the track and billboard impostors beyond about 60 m.
  The PlantCatalog models include LODs. Turn on GPU instancing for stalls, barriers and tyre stacks. The
  "Low Detail Animated Crowd" is skinned, so spawning hundreds is costly: bake its animation to a vertex
  animation texture, or keep it to a few dozen and fill the stands with static `Lowpoly People 2`.
- **Consistency.** The look is mixed: Lexyc16/TinoD2/MattDoesBlender cars are realistic, while the market
  props, kiosk and slum modules are stylized low-poly. Unify them with shared URP materials (one palette from
  TERRAIN_RESEARCH §1.6), the same roughness range and baked AO, rather than mixing very different texel
  densities.
- **Respectful depiction (TERRAIN_RESEARCH §4).** Repaint every building pack clean and lived-in, and
  re-sign all brands with the fictional names. Have a Harare resident review the kombi rank and market
  dressing.
- **Trademarks.** Every ★ car except the generic pack is a real brand. Fine for the prototype; before any
  sale, de-badge and rename (e.g. "Stuttgart GT3"), or license.
