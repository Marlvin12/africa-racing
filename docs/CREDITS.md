# Sunscar Run — Third-party asset credits

All models below come from [Sketchfab](https://sketchfab.com) under **Creative Commons Attribution 4.0** (CC BY 4.0,
https://creativecommons.org/licenses/by/4.0/). Credit is required wherever the game is shown or distributed; the
in-game main-menu footer lists the car models. No changes to the licences; the models were rescaled, re-oriented, had
their wheels split into separate meshes and (AI cars) were repainted in Unity.

Trademarks (B15, owner decision 19:2x Nov 30): the roster cars are **de-badged and renamed** in the game. AgentScripts/debadge_cars.py
(originals kept untouched in SketchfabStaging/cars_originals/) paints maker logos, model lettering, real sponsor/tyre/wheel brand text and
a photo watermark out of the embedded textures and removes modelled badge meshes; the UI shows fictional makers and models only
(table below). The body shapes still resemble the real cars (trade-dress risk, not a licence one). Provenance of the MattDoesBlender
models (game-helper planes; the M4's `LOD_A_*_mm_*` node naming matches the Real Racing 3 pattern) should be checked before a
commercial release.

| Asset (internal id, unchanged) | In-game name | Modifications (CC BY 4.0 "indicate changes") |
|---|---|---|
| player_porsche_911_gt3r (gt3r) | Nyika Chui GT3 | maker plate + "MOTORSPORT" band, livery maker/oil-sponsor/"GT3R" lettering, team-name decal, tyre brand band removed; renamed; repainted |
| ai_bmw_m4_gt3 (m4gt3) | Matopo Kudu GT3 | roundel + model badges, livery maker/sponsor strips, URL lettering, cockpit wheel/display logos, tyre + wheel-maker text removed; renamed |
| ai_porsche_930_turbo (p930) | Nyika Duma 75 Turbo | maker lettering on the rear reflector, headlamp maker text removed; renamed; repainted |
| ai_nissan_r34_gtr (r34) | Sahel Addax GT-S | maker emblem mesh + model-badge meshes/letters removed, grille badge texture blanked, tyre-wall brand text removed; renamed; repainted |
| ai_bmw_e36_m3 (e36) | Matopo Bushbuck TC | roundels, wheel-maker and model badge decals, tyre-wall text removed; renamed; repainted |
| ai_koenigsegg_one1 (one1) | Sahel Simoom R | no legible marks found; renamed; repainted |
| car_bugatti_chiron (chiron) | Limpopo Mopane 16 | (earlier: logo mesh, badge/rim-cap textures blurred) rear maker badge mesh, logo mesh, dash maker logos and a website watermark removed; renamed; repainted |
| car_civic_eg6 (ek9 slot) | Limpopo Dassie R | (F6 prep: number plate blurred, no badges) renamed; repainted. Replaces the stylized EK9 (file kept, unused) |

## In the game (cars)

| Asset | Title | Author | Licence | Source | Used as |
|---|---|---|---|---|---|
| player_porsche_911_gt3r | Porsche_911_GT3_R_Porsche_Motorsport | [MattDoesBlender](https://sketchfab.com/MattDoesBlender) | CC BY 4.0 | https://sketchfab.com/3d-models/porsche-911-gt3-r-porsche-motorsport-a8e576ea58c3442ba51914717011546e | Player car (Assets/SunscarRun/Art/Vehicles/Porsche911GT3R) |
| ai_bmw_m4_gt3 | 2021 BMW M4 GT3 | [MattDoesBlender](https://sketchfab.com/MattDoesBlender) | CC BY 4.0 | https://sketchfab.com/3d-models/2021-bmw-m4-gt3-0bc3c533179f428db2838e573e0d0b92 | AI car — Tendai "Tidza" Moyo #7 (Art/Vehicles/BMWM4GT3) |
| ai_porsche_930_turbo | Porsche 911 (930) Turbo 1975 | [Lexyc16](https://sketchfab.com/Lexyc16) | CC BY 4.0 | https://sketchfab.com/3d-models/porsche-911-930-turbo-1975-de1ffd344c41481892511f7fd332c136 | AI car — Chipo Ndlovu #22 (Art/Vehicles/Porsche930Turbo) |
| ai_nissan_r34_gtr | Nissan Skyline R34 GT-R | [Lexyc16](https://sketchfab.com/Lexyc16) | CC BY 4.0 | https://sketchfab.com/3d-models/nissan-skyline-r34-gt-r-ff8fb2251dfa4bb9979e7022c5a6666c | AI car — Farai Mutasa #11 (Art/Vehicles/NissanR34GTR) |
| ai_bmw_e36_m3 | BMW E36 M3 | [TinoD2](https://sketchfab.com/TinoD2) | CC BY 4.0 | https://sketchfab.com/3d-models/bmw-e36-m3-762b90efd3dc413cb61c3e3c8097b8ac | AI car — Kwame Asante #33 (Art/Vehicles/BMWE36M3) |
| ai_koenigsegg_one1 | Koenigsegg One:1 | [OneSteven](https://sketchfab.com/OneSteven) | CC BY 4.0 | https://sketchfab.com/3d-models/koenigsegg-one1-b4e5a4c5fa5d4d45acd6715d3325254f | AI car — Amara Okafor #5 (Art/Vehicles/KoenigseggOne1) |

## In the game (scenery, Assets/SunscarRun/Art/Environment/*, CREDITS.txt per folder)

Modified copies: jacaranda = static copy + LOD1 + purple crown (prep_jacaranda.py); township modules, kiosk and crowd = repainted / brightened textures, kiosk magazine photo blurred (prep_retexture.py); kombi badge hidden at build time.

| Asset | Title | Author | Licence | Source |
|---|---|---|---|---|
| traffic_generic_cars | Generic passenger car pack | [comrade1280](https://sketchfab.com/comrade1280) | CC BY 4.0 | https://sketchfab.com/3d-models/generic-passenger-car-pack-20f9af9b8a404d5cb022ac6fe87f21f5 |
| kombi_toyota_hiace | Low Poly 2013 Toyota HiAce | [Alvin.Woodly](https://sketchfab.com/Alvin.Woodly) | CC BY 4.0 | https://sketchfab.com/3d-models/low-poly-2013-toyota-hiace-f83b4ed4d8534efb81def77b6c1b642d |
| tree_jacaranda | JACARANDA_TREE | [RokoSama](https://sketchfab.com/RokoSama) | CC BY 4.0 | https://sketchfab.com/3d-models/jacaranda-tree-380a2c4bfa6d4ac5b73dc6b001651b4c |
| tree_acacia | Acacia tree | [evolveduk](https://sketchfab.com/evolveduk) | CC BY 4.0 | https://sketchfab.com/3d-models/acacia-tree-bb14c2bb679b4d0bb1c578a27e2ddabf |
| building_modular_slums | Modular Slums | [alexferrart3D](https://sketchfab.com/alexferrart3D) | CC BY 4.0 | https://sketchfab.com/3d-models/modular-slums-e2b6f532e1fe4f7280890971d78183f4 |
| building_kiosk_90s | Simple 90's Kiosk | [Vagabondare](https://sketchfab.com/Vagabondare) | CC BY 4.0 | https://sketchfab.com/3d-models/simple-90s-kiosk-a04e69a838054f7cb39a635943ab9b0d |
| people_low_detail_crowd | Low Detail Animated Crowd | [shahriyarshahrabi](https://sketchfab.com/shahriyarshahrabi) | CC BY 4.0 | https://sketchfab.com/3d-models/low-detail-animated-crowd-4fe76fdec12d456f9b0db06b45cc53d6 |
| people_casamance_pair | Ps2 style Senegalese Casamance male and female | [humansoftheworld](https://sketchfab.com/humansoftheworld) | CC BY 4.0 | https://sketchfab.com/3d-models/ps2-style-senegalese-casamance-male-and-female-cd34fcf7d3e94368ac1364c97841af2e |
| prop_fruit_market_stall | fruit market stall | [Isa_van_den_Bosch](https://sketchfab.com/Isa_van_den_Bosch) | CC BY 4.0 | https://sketchfab.com/3d-models/fruit-market-stall-2ec1f5d7b3c840b3a9d010bd24e482d8 |
| prop_market_props | Market Props | [shonesplash3](https://sketchfab.com/shonesplash3) | CC BY 4.0 | https://sketchfab.com/3d-models/market-props-224de833ac6441f095d04df0074c1135 |


## In the game (Phase 2/3 cars — garage roster, same physics as every car)

| Asset | Title | Author | Licence | Source | Used as |
|---|---|---|---|---|---|
| car_civic_eg6 | 1991 Honda Civic EG6 | [rifdanzz](https://sketchfab.com/rifdanzz) | CC BY 4.0 | https://sketchfab.com/3d-models/1991-honda-civic-eg6-f81da34570b145deb463fa091604d251 | Garage car "Limpopo Dassie R" (Art/Vehicles/CivicEG6), B15; modified: rescaled, re-oriented, wheels split, plate blurred, renamed |
| car_bugatti_chiron | Free Bugatti Chiron | [ALIEEEN](https://sketchfab.com/ALIEEEN) | CC BY 4.0 | https://sketchfab.com/3d-models/free-bugatti-chiron-374890e62c5a44e9a739ca638b6e0a18 | Garage car (Art/Vehicles/BugattiChiron); modified: logo mesh removed, badge/rim-cap textures blurred |
| car_honda_civic_ek9 | Honda Civic Type R (EK9) - Low Poly & Stylized | [marksform](https://sketchfab.com/marksform) | CC BY 4.0 | https://sketchfab.com/3d-models/honda-civic-type-r-ek9-low-poly-stylized-599b4155e11d41ee9ea9d8306b4b5cff | **Not in the game since B15** (replaced by the EG6; file kept in Art/Vehicles/HondaCivicEK9). Was: Garage car (Art/Vehicles/HondaCivicEK9); modified: tyre lettering and shields blurred |

## In the game (Phase 2/3 scenery, Assets/SunscarRun/Art/Environment/*, CREDITS.txt per folder)

Modified copies (AgentScripts/Staging/Phase23/prep_phase23.py, see SketchfabStaging/phase{2,3}/CREDITS.txt "Changes"): flats cut to 3 storeys + primer facades; city pack towers only; gas station forecourt only with logo/sign meshes removed and sign textures blurred; motorbike badges/poster blurred; lorry badge removed; bus destination text blurred; start-line ad panels replaced with plain colour; urban fence graffiti cleaned; chain-link barbed wire/signs removed; utility-pole guy wires removed; stadium light decimated; Bo-Kaap kit facades cleaned to primer and repainted; yacht ensign replaced with a plain pennant; Rusty Kiosk cleaned to primer and repainted; animal attack/death clips removed. Recoloured in Unity with Palette colours.

| Asset | Title | Author | Licence | Source |
|---|---|---|---|---|
| traffic_town_bus | Generic Town Bus | [own.guest](https://sketchfab.com/own.guest) | CC BY 4.0 | https://sketchfab.com/3d-models/generic-town-bus-14fe03d792914d51b6c6250b393c44fd |
| traffic_hilux | Toyota Hilux Low Poly | [sebodeweb](https://sketchfab.com/sebodeweb) | CC BY 4.0 | https://sketchfab.com/3d-models/toyota-hilux-low-poly-87dc5e8d45724fe6b4b68b1f432976fc |
| traffic_lct3000_truck | LCT 3000 '95 - Low poly model | [DanielZhabotinsky](https://sketchfab.com/DanielZhabotinsky) | CC BY 4.0 | https://sketchfab.com/3d-models/lct-3000-95-low-poly-model-663a0953c038434a918cb85725c88ffa |
| traffic_honda_cb750 | Honda CB 750 F Super Sport 1970💛 | [Alex.Ka.](https://sketchfab.com/Alex.Ka.) | CC BY 4.0 | https://sketchfab.com/3d-models/honda-cb-750-f-super-sport-1970-f121301624174b179ca4d50158797b03 |
| prop_wheelbarrow | Wheelbarrow_13_MB | [ahmagh2e](https://sketchfab.com/ahmagh2e) | CC BY 4.0 | https://sketchfab.com/3d-models/wheelbarrow-13-mb-4bc60cee597d4330998d411d71ac58e3 |
| prop_vendor_cart | STREET FOOD VENDORS CART | [ajith009](https://sketchfab.com/ajith009) | CC BY 4.0 | https://sketchfab.com/3d-models/street-food-vendors-cart-d835c7a31e504efc8877d03278ed42a7 |
| prop_fruit_boxes | Low-Poly Fruit Box Assets | [Bowen154](https://sketchfab.com/Bowen154) | CC BY 4.0 | https://sketchfab.com/3d-models/low-poly-fruit-box-assets-9c66e47273b14057a1c6a646336cffda |
| prop_loose_tires | Low-Poly Tires | [commonspence](https://sketchfab.com/commonspence) | CC BY 4.0 | https://sketchfab.com/3d-models/low-poly-tires-ee5c23e22d754841ab101fa3f6f55a9e |
| building_double_brick_block | Double Brick Apartment Block | [novusod](https://sketchfab.com/novusod) | CC BY 4.0 | https://sketchfab.com/3d-models/double-brick-apartment-block-1c5ff0638a9a4c63bccce4510b76c66e |
| building_jade_block | Jade Appartment Block | [novusod](https://sketchfab.com/novusod) | CC BY 4.0 | https://sketchfab.com/3d-models/jade-appartment-block-4fcd254849a749c5b4e71b9f95dff22f |
| building_urban_city_pack | Free Low Poly Simple Urban City 3D Asset Pack | [moldydoldy](https://sketchfab.com/moldydoldy) | CC BY 4.0 | https://sketchfab.com/3d-models/free-low-poly-simple-urban-city-3d-asset-pack-310c806355814c3794f5e3022b38db85 |
| building_gas_station | Gas station | [Elbolilloduro](https://sketchfab.com/Elbolilloduro) | CC BY 4.0 | https://sketchfab.com/3d-models/gas-station-eeb913b90b4344ddbd7852f82a7ef160 |
| building_troyes_market_hall | Troyes Market Hall [France] | [Lost_Gecko](https://sketchfab.com/Lost_Gecko) | CC BY 4.0 | https://sketchfab.com/3d-models/troyes-market-hall-france-704dee7fa5e54cbc88de174ea1272b60 |
| road_concrete_barrier | Lowpoly Concrete Barrier | [l0wpoly](https://sketchfab.com/l0wpoly) | CC BY 4.0 | https://sketchfab.com/3d-models/lowpoly-concrete-barrier-e0fb4ba5ee434433bbdb4a16aaa2f8fb |
| race_tire_stack | Racetrack tire stack standard (v2) | [mira9](https://sketchfab.com/mira9) | CC BY 4.0 | https://sketchfab.com/3d-models/racetrack-tire-stack-standard-v2-65cc7bcf581646a3bc42cf31d0580bcb |
| prop_chainlink_fence | Chain link fence pack (low poly game ready) | [TampaJoey](https://sketchfab.com/TampaJoey) | CC BY 4.0 | https://sketchfab.com/3d-models/chain-link-fence-pack-low-poly-game-ready-777e50cd6e5d4db99d70bf7b20370f7a |
| prop_urban_fence | Modular Urban Fence Pack (w/ graffiti textures) | [TampaJoey](https://sketchfab.com/TampaJoey) | CC BY 4.0 | https://sketchfab.com/3d-models/modular-urban-fence-pack-w-graffiti-textures-1cf3690327bd449881ba6857d8fe7caf |
| road_traffic_lights | Traffic Lights [Street Assets Vol. 02] | [whisper.alt](https://sketchfab.com/whisper.alt) | CC BY 4.0 | https://sketchfab.com/3d-models/traffic-lights-street-assets-vol-02-ab3efdd259a54d4aba5f878eacbe3f20 |
| road_traffic_sign | Road Traffic Sign | [jacky15621419](https://sketchfab.com/jacky15621419) | CC BY 4.0 | https://sketchfab.com/3d-models/road-traffic-sign-13eeb2da01c046a1a0fc8ce8a7e262ab |
| road_utility_pole | Rooftop Utility Pole | [TomasKiniulis](https://sketchfab.com/TomasKiniulis) | CC BY 4.0 | https://sketchfab.com/3d-models/rooftop-utility-pole-9ed483258b8b45a898783270a6544286 |
| race_starting_line | Starting Line | [Yanez-Designs](https://sketchfab.com/Yanez-Designs) | CC BY 4.0 | https://sketchfab.com/3d-models/starting-line-ecb35b3e5b424f9dbf54174e6c5907de |
| race_stadium_seats | Stadium Seats_13_MB | [ahmagh2e](https://sketchfab.com/ahmagh2e) | CC BY 4.0 | https://sketchfab.com/3d-models/stadium-seats-13-mb-aa6b8b710ed348a8990e2cf876024d15 |
| race_stadium_light | Stadium Light | [thundermind](https://sketchfab.com/thundermind) | CC BY 4.0 | https://sketchfab.com/3d-models/stadium-light-425625d154084a29a194dd2b0bb52fd5 |
| veg_bush_pack | Bush models pack (gameready, LODs) | [lolipop_1707](https://sketchfab.com/lolipop_1707) | CC BY 4.0 | https://sketchfab.com/3d-models/bush-models-pack-gameready-lods-f2d9ffd3e6a94cf0b9464ccd66a4c2f8 |
| rock_lowpoly_rocks | Lowpoly Rocks - Free Download | [norgeotloic](https://sketchfab.com/norgeotloic) | CC BY 4.0 | https://sketchfab.com/3d-models/lowpoly-rocks-free-download-c5da5675001f4bec9ecfbc8343453417 |
| rock_stylized_rocks | Free Pack - Rocks Stylized | [polyone](https://sketchfab.com/polyone) | CC BY 4.0 | https://sketchfab.com/3d-models/free-pack-rocks-stylized-7c60b4d1b8ab4187965f30c5e0212fc0 |
| people_lowpoly_people2 | WIP - Lowpoly People - 2 | [norgeotloic](https://sketchfab.com/norgeotloic) | CC BY 4.0 | https://sketchfab.com/3d-models/wip-lowpoly-people-2-4cf6f452719c4363bab5faddbc221391 |
| people_construction_workers | Low-Poly Construction workers (animated) | [jungle_jim](https://sketchfab.com/jungle_jim) | CC BY 4.0 | https://sketchfab.com/3d-models/low-poly-construction-workers-animated-7b62e6e1b58c476f8b421dd007a4ff90 |
| tree_baobab_a | Realistic HD African continental baobab (1/20) | [PlantCatalog](https://sketchfab.com/PlantCatalog) | CC BY 4.0 | https://sketchfab.com/3d-models/realistic-hd-african-continental-baobab-120-d42e970e89ce43f9b06cfef4d466eb7f |
| tree_baobab_b | Realistic HD African continental baobab (11/20) | [PlantCatalog](https://sketchfab.com/PlantCatalog) | CC BY 4.0 | https://sketchfab.com/3d-models/realistic-hd-african-continental-baobab-1120-3a5e785df05e4b4f88954887e62b6bd2 |
| tree_candelabra | Realistic HD Candelabra tree (1/40) | [PlantCatalog](https://sketchfab.com/PlantCatalog) | CC BY 4.0 | https://sketchfab.com/3d-models/realistic-hd-candelabra-tree-140-0ecb4a905ebb438fa989edae8de9c5dc |
| tree_coconut_palm | Coconut Palm | [evolveduk](https://sketchfab.com/evolveduk) | CC BY 4.0 | https://sketchfab.com/3d-models/coconut-palm-26e787f2ff2e4c0fb004c3b0210805a3 |
| tree_date_palm | Realistic HD Date palm (17/78) | [PlantCatalog](https://sketchfab.com/PlantCatalog) | CC BY 4.0 | https://sketchfab.com/3d-models/realistic-hd-date-palm-1778-9a6e53a3c4a94c3c8144492709fca607 |
| tree_umbrella_pine | Umbrella Pine | [rhcreations](https://sketchfab.com/rhcreations) | CC BY 4.0 | https://sketchfab.com/3d-models/umbrella-pine-0de584cdb07a408c8e411d892cb2c9a7 |
| tree_pine_kcisa (B07, modified) | KCISA Suwon Hwaseong Haenggung pine (Fine Tree) | [kcisameta](https://sketchfab.com/kcisameta) | CC BY 4.0 | https://sketchfab.com/3d-models/kcisa--fine-tree-3acb4031a6234a7590ea9ed78ad7c8bd |
| veg_fynbos_lupine (B07, modified) | Realistic HD Yellow bush lupine (21/25) | [PlantCatalog](https://sketchfab.com/PlantCatalog) | CC BY 4.0 | https://sketchfab.com/3d-models/realistic-hd-yellow-bush-lupine-2125-6533bddc1d4a423ab8817c9219d44ba0 |
| veg_fynbos_bottlebrush (B07, modified) | Realistic HD Bottlebrush rigidus (6/20) | [PlantCatalog](https://sketchfab.com/PlantCatalog) | CC BY 4.0 | https://sketchfab.com/3d-models/realistic-hd-bottlebrush-rigidus-620-3624ef0bcfe44c80a9fb55fcacb3a505 |
| veg_fynbos_rosemary (B07, modified) | Realistic HD Rosemary willow (31/99) | [PlantCatalog](https://sketchfab.com/PlantCatalog) | CC BY 4.0 | https://sketchfab.com/3d-models/realistic-hd-rosemary-willow-3199-d49044c897ba4d3182a53b1c02c27e88 |
| bld_favela_house (B07 import, modified) | Favela brasileira | [iagoDev](https://sketchfab.com/iagoDev) | CC BY 4.0 | https://sketchfab.com/3d-models/favela-brasileira-b9797c38e4e645b39f0cda8c05bebd5f |
| facade_door_worn_red (B07) | Worn Red Door | [FinleySearle](https://sketchfab.com/FinleySearle) | CC BY 4.0 | https://sketchfab.com/3d-models/worn-red-door-f0733c41fdf94391b4b699806858dc39 |
| facade_window_sash_white (B07, decimated) | Double-Hung White Window | [Sacapuntas96](https://sketchfab.com/Sacapuntas96) | CC BY 4.0 | https://sketchfab.com/3d-models/double-hung-white-window-58848fe0bc1b45bcb9779d93c5652289 |
| facade_cornice_straight (B07) | Building Cornice (Crown) Model | [Nana.philip](https://sketchfab.com/Nana.philip) | CC BY 4.0 | https://sketchfab.com/3d-models/building-cornice-crown-model-3f600689c70c4f4b9f48e9459e603634 |
| tree_canopy_a / tree_canopy_b (B08, modified: split, leaves MASK, cards thinned, LOD1) | Two Deciduous Trees (low-Poly) | [Sereib](https://sketchfab.com/Sereib) | CC BY 4.0 | https://sketchfab.com/3d-models/two-deciduous-trees-low-poly-0ca0c7b2a7ae4f62aca6b04bcacf2594 |
| tree_broadleaf_a / tree_broadleaf_b (B08, modified: split, leaves MASK, LOD1) | Trees (low-Poly, 4k Tris / Tree) | [Sereib](https://sketchfab.com/Sereib) | CC BY 4.0 | https://sketchfab.com/3d-models/trees-low-poly-4k-tris-tree-6fad6d1b2d7e4b2187ea6e6a721606ff |
| tree_woodland_scadl (B08, modified: bark decimated, leaves MASK + olive grade, LOD1) | Acacia | [scadl](https://sketchfab.com/scadl) | CC BY 4.0 | https://sketchfab.com/3d-models/acacia-6ebb011b88ce43e6b7f8b21ac3a6af96 |
| tree_acacia_lexram (B08, modified: metal-rough, leaf alpha keyed, olive grade, LOD1) | AcaciaTree | [lex_ram](https://sketchfab.com/lex_ram) | CC BY 4.0 | https://sketchfab.com/3d-models/acaciatree-a5f1cf12dd08415e9fa20060ce4ad3aa |
| veg_broadleaf_plants (B08, modified: LOD0 rows only, MASK) | Broadleaf plants pack (gameready, LODs) | [lolipop_1707](https://sketchfab.com/lolipop_1707) | CC BY 4.0 | https://sketchfab.com/3d-models/broadleaf-plants-pack-gameready-lods-67ec484b217647a8b7ba2994fbe2283c |
| veg_fern_polypody (B08, modified: metal-rough, MASK) | Realistic HD Common polypody fern (43/55) | [PlantCatalog](https://sketchfab.com/PlantCatalog) | CC BY 4.0 | https://sketchfab.com/3d-models/realistic-hd-common-polypody-fern-4355-891b474098c54e8db9d5fb07b372e2c9 |
| tree_date_palm_tall (B08, F3, modified: metal-rough, fronds MASK) | Arabic Palmtree | [rodrigogelmi](https://sketchfab.com/rodrigogelmi) | CC BY 4.0 | https://sketchfab.com/3d-models/arabic-palmtree-d76f0654b92d4cf994b528555525219b |
| tree_fan_palm_chamaerops (B08, F3, modified: metal-rough, fronds MASK) | Realistic HD Mediterranean fan palm (2/30) | [PlantCatalog](https://sketchfab.com/PlantCatalog) | CC BY 4.0 | https://sketchfab.com/3d-models/realistic-hd-mediterranean-fan-palm-230-e9a28a9d71b243d6ade9f0a644b679a5 |
| bld_rondavel_hut (B08, modified: LOD1 copy) | Hut with Thatched Pointed Roof | [rhcreations](https://sketchfab.com/rhcreations) | CC BY 4.0 | https://sketchfab.com/3d-models/hut-with-thatched-pointed-roof-f1bfdb0889564acd837bc95e8472c70b |
| bld_trading_store (B08, modified: textures capped at 1K) | Low-Poly Street house | [FenixST](https://sketchfab.com/FenixST) | CC BY 4.0 | https://sketchfab.com/3d-models/low-poly-street-house-7eeaab60fcf24085b705937696d7a51b |
| bld_slum_house (B09 import, modified: bundled pavement/back wall dropped) | Slum House | [akshathrao26](https://sketchfab.com/akshathrao26) | CC BY 4.0 | https://sketchfab.com/3d-models/slum-house-2473e58947004b3fadc5daa6fad6afeb |
| bld_brick_shop (B09 import) | Brick Shop Building \| Lowpoly | [Fridqeir](https://sketchfab.com/Fridqeir) | CC BY 4.0 | https://sketchfab.com/3d-models/brick-shop-building-lowpoly-548d4a0e62b54efcab4483fb6d0c3611 |
| building_mediterranean_kit | Modular modernist mediterranean buildings kit | [ChristosRami.studio](https://sketchfab.com/ChristosRami.studio) | CC BY 4.0 | https://sketchfab.com/3d-models/modular-modernist-mediterranean-buildings-kit-77d55a1a3d144af2975b22b4b439d854 |
| boat_frickies_yacht | Frickie's yacht | [dannzjs](https://sketchfab.com/dannzjs) | CC BY 4.0 | https://sketchfab.com/3d-models/frickies-yacht-1afd320662384bc0910f1778e9cb5eae |
| building_rusty_kiosk | Rusty Kiosk 01 | [randombug](https://sketchfab.com/randombug) | CC BY 4.0 | https://sketchfab.com/3d-models/rusty-kiosk-01-882bfc1b677f48eb82d6dc9f7516c299 |

Imported but not placed yet (kept on disk, credited because they ship in the project): kombi_danfo_bus — "Lagos Danfo Bus" by arcoma330 (https://sketchfab.com/3d-models/lagos-danfo-bus-41b71827dcc94339b627fb79d9a7adb7); road_concrete_barrier_scan — "concrete road barrier photoscanned" by widthRider (https://sketchfab.com/3d-models/concrete-road-barrier-photoscanned-a09622c043724a1b92e7920b22edb6bf); race_tire_stack_old — "Old, dirty, stacked tires, PBR textures [free]" by ZiemniaQ (https://sketchfab.com/3d-models/old-dirty-stacked-tires-pbr-textures-free-f9d64bd1fdde49fe8571f83f59114663); road_barricade_set — "Barricade Set (low poly, game ready)" by TampaJoey (https://sketchfab.com/3d-models/barricade-set-low-poly-game-ready-209e7dc032de483cae12eb5c3e7f1bcf); veg_dry_grass — "Dry grass" by Pixel-bit (https://sketchfab.com/3d-models/dry-grass-d1484537470441b999d37077aeb9b47a); veg_grass_pack — "Grass Pack LP" by juhyt80 (https://sketchfab.com/3d-models/grass-pack-lp-3352f9d646ec4f25b8aeb28e4232814a); rock_cliff — "Rockcliff" by bumstrum (https://sketchfab.com/3d-models/rockcliff-3e3b2d1cfda0493da4e1ec150f046c41); building_european_pack — "European Buildings Asset Pack 1" by EddyNL (https://sketchfab.com/3d-models/european-buildings-asset-pack-1-b35bb99dac624919b40fb3fdf59b438a). The danfo is not placed because its glb imports with a null material (renders pink); the grass packs render black (alpha) and were swapped for small bushes.


## In the game (RW2-VF Victoria Falls gorge walls, Assets/SunscarRun/Art/Environment/VicFallsGorge/, CREDITS.txt in the folder)

Photogrammetry scans from Sketchfab, licence read from each model page at download time (prep run P-E, 2026-11-30). All six are
**modified**: re-oriented, rescaled, welded and decimated to two LODs (a third is generated in Unity), re-unwrapped, albedo re-baked and
white-balanced (`AgentScripts/Staging/CampaignPE/prep2.py`); in the game they are re-tinted by the `Sunscar/BasaltScan` shader.

- "Basalt organs (photogrammetry)" by photogrammetryblender3D, CC BY 4.0, modified — https://sketchfab.com/3d-models/basalt-organs-photogrammetry-397bfb89ddbe4b37916e1073a21e8df0 (`vfg_columnar_organs`)
- "Disyunción columnar en Boscarro Sud" by ljbordehore, CC BY 4.0, modified — https://sketchfab.com/3d-models/disyuncion-columnar-en-boscarro-sud-412c95b8fe38486db5b83eb43302063c (`vfg_columnar_quarry`)
- "Blocky Rock Cliff Face (photogrammetry)" by djisaacryan, CC BY 4.0, modified — https://sketchfab.com/3d-models/blocky-rock-cliff-face-photogrammetry-e38a0bdbd1a544d881fee946bf83cdfc (`vfg_blocky_face`)
- "Cliff Face" by myvirtualworld, CC BY 4.0, modified — https://sketchfab.com/3d-models/cliff-face-f26cc0629f9f42729a78de81f2489230 (`vfg_buttress_nose`)
- "Columbia River Gorge Rock Cliffs - Drone Imagery" by roberterdt, CC BY 4.0, modified — https://sketchfab.com/3d-models/columbia-river-gorge-rock-cliffs-drone-imagery-61b7b5d6fefc4fbe95fbfeb699c714cc (`vfg_scree_slope_cap`)
- "Каменные столбы, мыс Столбчатый, о. Кунашир" by mgv, CC BY 4.0, modified — https://sketchfab.com/3d-models/2857beb0153447b9b3b891880d4886cf (`vfg_column_ledge`; imported, not placed yet)

PBR sets in the same folder (CC0, no attribution required, credited anyway): ambientCG "Rock 031" (colour, normal, height) and "Rock 037"
(colour) — https://ambientcg.com/view?id=Rock031, https://ambientcg.com/view?id=Rock037; Poly Haven "Cliff Side" by James Ray Cock +
Dario Barresi (photography), Jenelle van Heerden (processing) — https://polyhaven.com/a/cliff_side (colour).

## In the game (WL1 wildlife, Assets/SunscarRun/Art/Wildlife/<species>/, CREDITS.txt per folder)

All CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/), from Sketchfab, licence checked on the model page 2026-11-29.
Modified by `AgentScripts/Staging/Wildlife/prep_wildlife.py` where noted (clips removed, decimated LOD1, LOD1 textures 512 px).
Animal calls are synthesized in code (`Assets/SunscarRun/Scripts/Wildlife/WildlifeAudio.cs`): nothing to credit.

| Asset | Title | Author | Licence | Source | Changes |
|---|---|---|---|---|---|
| wl_elephant_bull, wl_elephant_bull_lod1 | African Elephant Bull - Rigged & Animated | [animalanimator](https://sketchfab.com/animalanimator) — https://animalanimator.com, https://animalanimator.com/the-ultimate-african-elephant-for-animal-animators/ | CC BY 4.0 | https://sketchfab.com/3d-models/african-elephant-bull-rigged-animated-436483857ce84c77bd0f6c76fb3d4d2d | clips 03_Run, 05_Attack removed; 85,704 → 28,000 / 8,000 triangles |
| wl_hippo, wl_hippo_lod1 | Hippopotamus | [Mehrus](https://sketchfab.com/Mehrus) | CC BY 4.0 | https://sketchfab.com/3d-models/hippopotamus-e3244268216244808d2603d23ef37310 | LOD1 10,608 → 3,499 triangles |
| wl_buffalo, wl_buffalo_lod1 | African Buffalo | [kenchoo](https://sketchfab.com/kenchoo) (rig + animation), from "African Buffalo" by [Stephengury](https://sketchfab.com/Stephengury) | CC BY 4.0 | https://sketchfab.com/3d-models/african-buffalo-10430df80e6446f2a77cb0ba93ed5cd1 · https://sketchfab.com/3d-models/african-buffalo-0a3069416678435e967735e05c71c3b1 | morph targets removed; 51,792 → 11,998 / 3,999 triangles; albedo darkened ×0.48 in game |
| wl_ostrich, wl_ostrich_lod1 | Ostrich | [kenchoo](https://sketchfab.com/kenchoo) (animation), from "Ostrich（Struthio camelus）" by [Stephengury](https://sketchfab.com/Stephengury) | CC BY 4.0 | https://sketchfab.com/3d-models/ostrich-878b929ac77e4af7a5cb068c1a06ee50 · https://sketchfab.com/3d-models/ostrich-7c1ba7c48a9c485b848ae4d48487a423 | morph targets removed; 63,794 → 10,000 / 3,499 triangles |
| wl_giraffe | Giraffe | [BlueMesh](https://sketchfab.com/BlueMesh) | CC BY 4.0 | https://sketchfab.com/3d-models/giraffe-522c042aad9f4348a74c2985ec3f99f9 | ground disc and scene lamps removed |
| wl_fish_eagle | Bald Eagle - Med poly (stands in for the African fish eagle) | [Urielgc](https://sketchfab.com/Urielgc) | CC BY 4.0 | https://sketchfab.com/3d-models/bald-eagle-med-poly-31c6a60a650745faa173ce488a542b58 | none |
| wl_kingfisher | Belted Kingfisher - in Flight (imported, not placed) | [OSU.Multimedia](https://sketchfab.com/OSU.Multimedia) | CC BY 4.0 | https://sketchfab.com/3d-models/belted-kingfisher-in-flight-14286cc021d34a5798c9e46319717551 | none |

## In the game (D2 UI + sound: garage hall, fonts, icons, input prompts, UI sounds, garage engine samples)

| Asset (in Assets/SunscarRun/) | Title | Author | Licence | Source |
|---|---|---|---|---|
| Art/Environment/Garage/garage_warehouse_hall.glb | Warehouse FBX Model Free | Nicholas01 | CC BY 4.0 | https://sketchfab.com/3d-models/warehouse-fbx-model-free-daa7fd3ff88945298d00045ca40a4c03 |
| Art/Environment/Garage/garage_prop_carlift.glb | Carlift | roughdominator | CC BY 4.0 | https://sketchfab.com/3d-models/carlift-2dfad5340895423b8ec58fc392e4af32 |
| Art/Environment/Garage/garage_prop_tire_rack.glb | Tire Rack | roughdominator | CC BY 4.0 | https://sketchfab.com/3d-models/tire-rack-3e4fdc69fe5f428082242a32a343c28a |
| Art/Environment/Garage/garage_prop_toolbox.glb | Toolbox | roughdominator | CC BY 4.0 | https://sketchfab.com/3d-models/toolbox-7cbe6ce8acc4422dbdd2c00ae5f6d370 |
| Resources/UI/Fonts/Barlow*.ttf (+ TMP SDF assets) | Barlow, Barlow Condensed | Jeremy Tribby / The Barlow Project Authors | SIL OFL 1.1 (OFL-Barlow.txt shipped beside them) | https://github.com/jpt/barlow |
| Resources/UI/Icons/icon_*.png | Tabler Icons (outline, rasterised white) | Paweł Kuna | MIT (LICENSE-tabler-icons-MIT.txt) | https://github.com/tabler/tabler-icons |
| Resources/UI/Input/{keyboard,xbox,playstation}/*.png | Input Prompts 1.5A | Kenney | CC0 1.0 | https://kenney.nl/assets/input-prompts |
| Resources/UI/Sfx/ui_*.wav, sting_*.wav | derived from Interface Sounds, UI Audio, Impact Sounds, Music Jingles | Kenney | CC0 1.0 | https://kenney.nl/assets (per UIStaging/CREDITS.txt mapping) |
| Resources/UI/Sfx/ui_tile_slide.wav, ui_whoosh_short.wav | Swishes Sound Pack | artisticdude | CC0 1.0 | https://opengameart.org/content/swishes-sound-pack |
| Resources/UI/Sfx/ui_whoosh.wav (+ sting_logo layer) | Air whoosh | pyranostudios | CC0 1.0 | https://opengameart.org/content/air-whoosh |
| Resources/UI/Engine/oga_domasx2_loop_2_0.wav | racing car engine sound loops | domasx2 | CC0 1.0 | https://opengameart.org/content/racing-car-engine-sound-loops |
| Resources/UI/Engine/oga_looneybits_engine_start_up_01.wav | Car engine start 01 | looneybits | CC0 1.0 | https://opengameart.org/content/car-engine-start-01 |
| Resources/UI/Engine/oga_ggbotnet_car_*.ogg | Car Sound Effects Pack (Low Quality) | ggbotnet | CC0 1.0 | https://opengameart.org/content/car-sound-effects-pack-low-quality |
| Resources/FX/SmokeFlipbook.png (B16 dust + tyre smoke) | 4×4 flipbook assembled from Kenney "Particle Pack" 1.1 smoke sprites (F5) | Kenney | CC0 1.0 | https://kenney.nl/assets/particle-pack |
| Resources/FX/GritRoost.png (B16 grit roost) | from Kenney "Particle Pack" 1.1 dirt sprites (F5) | Kenney | CC0 1.0 | https://kenney.nl/assets/particle-pack |
| Resources/FX/SparkStreak.png, SparkEmber.png (B16 sparks) | generated (F5, HDStaging/campaign/_generators/f5_fx.py) | made for Sunscar Run | — | — |
| Resources/FX/SkidTread.png, CockpitDisplay.png (B16 skids, cockpit display) | generated (Python/PIL; display labels in Barlow Bold, OFL) | made for Sunscar Run | — | — |
| (code) Audio/MenuMusic.cs | Menu music: procedural mbira-style loop (Karplus–Strong) | made for Sunscar Run | — | — |

Alternative garage room (not imported, stays in UIStaging): "Empty old Garage room" by NEYCER, CC BY 4.0 —
https://sketchfab.com/3d-models/empty-old-garage-room-778f5663b0c244508342bdc0f7a1db38

## Race radio (Assets/SunscarRun/Resources/Music — git-ignored, owner-supplied)

| File (Resources/Music/) | Title | Artist | Licence | Source |
|---|---|---|---|---|
| iepmusic-racing-racing-music-641797.mp3 | Racing | iepmusic | Pixabay Content License (free for commercial use, no attribution required; credited anyway) | https://pixabay.com/music/racing-racing-music-641797/ (URL inferred from the file name — confirm) |
| Sane-Wav-PANO.mp3 | PANO | Sane Wav | © the artist — **prototype only — needs licence before release** | owner-supplied |
| Sane-Wav-Guta-Harare-Freestyle.mp3 | Guta Harare Freestyle | Sane Wav | © the artist — **prototype only — needs licence before release** | owner-supplied |
| Sane-4MABABE-ft.-MuGaratia-Tocky-Vibes.mp3 | 4MABABE | Sane ft. MuGaratia & Tocky Vibes | © the artists — **prototype only — needs licence before release** | owner-supplied |
| 04-Pullo-feat.-Sane-Wav-Holy-Ten.mp3 | Pullo | Kayflow ft. Sane Wav & Holy Ten (per ID3 tags) | © the artists — **prototype only — needs licence before release** | owner-supplied |
| Hulengende-Dhaza.mp3 | Hulengende | Dhaza | © the artist — **prototype only — needs licence before release** | owner-supplied |

The five copyrighted songs must be removed from Resources/Music (or licensed) before any public build: everything in a
Resources folder ships in the player. Code: Audio/RaceRadio.cs, Audio/RadioTracks.cs (made for Sunscar Run).

## Excluded assets (not integrated)

Orchestrator decision 2026-11-29: cars that look ripped from commercial games are not integrated, even though Sketchfab labels them CC BY. They stay only in SketchfabStaging/ (not in Assets/, not in any scene or build).

| Asset | Title | Author | Why excluded |
|---|---|---|---|
| car_ferrari_488_gt3 | 2018 Ferrari 488 GT3 | [ddiaz-design](https://sketchfab.com/ddiaz-design) | Real Racing 3 node naming (`LOD_A_*_mm_*`, `*_MODEL_R3.fbx`): game extraction |
| car_mitsubishi_evo6 | Mitsubishi Lancer Evolution 6  | www.vecarz.com | [heynic](https://sketchfab.com/heynic) | Real Racing 3 node naming (same RR3 structure as the Ferrari): game extraction |
| car_toyota_gr_yaris | 2020 Toyota GR Yaris | [supercarmodels](https://sketchfab.com/supercarmodels) | flagged ⚠rip in ASSET_LIST (game-extracted model) |
| car_subaru_wrx_sti | 1999 Subaru Impreza WRX STi Ver.VI Custom | [supercarmodels](https://sketchfab.com/supercarmodels) | flagged ⚠rip in ASSET_LIST (game-extracted model) |
| car_porsche_cayman | Porsche Cayman 987 (Baron) | [Car2022](https://sketchfab.com/Car2022) | flagged ⚠rip in ASSET_LIST (Need for Speed extraction) |
| people_african_makehuman | African Makehuman Character with PBR Textures | [gluttonia](https://sketchfab.com/gluttonia) | unrigged MakeHuman T-pose character: unusable without a rig (not a licence issue) |
| building_casual_village | Casual Village Buildings Pack | [Kelni](https://sketchfab.com/Kelni) | medieval-stylised; optional distant filler only, not needed |
| traffic_civil_service_pack | Generic civil service vehicles pack | [comrade1280](https://sketchfab.com/comrade1280) | optional Cape Town traffic; not needed this pass (no licence issue) |
| animal_elephant | African Bush Elephant | [planeta-elefante](https://sketchfab.com/planeta-elefante) (https://sketchfab.com/3d-models/african-bush-elephant-a0f877427dcf492a8dc7bcac4751f0a8) | **Removed from the game in WL1** (2026-11-30, decision D1, docs/WILDLIFE_PLAN.md §2.1): mesh `AfricanElephant_M_LOD2` with 20 game clips; the identical model is posted by a Planet Zoo / Pokémon rip uploader: likely game or store extraction |
| animal_zebra | Zebra | [planeta-elefante](https://sketchfab.com/planeta-elefante) (https://sketchfab.com/3d-models/zebra-98011fb6420246b0b2ddf56170316871) | **Removed in WL1**: nodes `Level`, `stars` (stun effect), clips `zebrastomp`, `attack`: pulled out of a game |
| animal_lion | Lion | [planeta-elefante](https://sketchfab.com/planeta-elefante) (https://sketchfab.com/3d-models/lion-e5adb6265b944c5990031a9aa93ee316) | **Removed in WL1**: Unity scene objects `Player`, `forwardTrigger (3)` in the file: likely game extraction (commercial animal pack) |
| animal_hippo | Hippopotamus | [planeta-elefante](https://sketchfab.com/planeta-elefante) (https://sketchfab.com/3d-models/hippopotamus-c5c2aefc123241dfa5a77f8a3a345796) | **Removed in WL1**: mesh `Hipol_Msh_HP`, scene objects `RedLight (5)`: likely game extraction |

## Kept as an alternative (not used by default)

| Asset | Title | Author | Licence | Notes |
|---|---|---|---|---|
| Assets/Models/Porsche992GT3R | Porsche 992 GT3 R | MattDoesBlender | **CC BY-NC-SA 4.0** (non-commercial) | Previous player car. **B15: out of the playable roster** — the `gt3r992` profile and the `CarModel` default were removed from AgentScripts/BuildScene.cs; no scene, config or build references it. Files kept. Not commercial-safe. |

## HD pass textures and skies (D9, CC0)

All **CC0 1.0** (public domain) from [Poly Haven](https://polyhaven.com/license); credit is optional, listed as a courtesy. Imported by `HDVisuals.ImportAll` (in `AgentScripts/BuildScene.cs`) into `Assets/SunscarRun/Art/Textures/<set>/` (2K colour + normal, packed mask and detail maps) and `Assets/SunscarRun/Art/Textures/HDRI/`. Source files and URLs: `HDStaging/MANIFEST.json` (gitignored).

| Use | Asset | Authors |
|---|---|---|
| asphalt_track (Savanna, Victoria Falls, Cape Town road) | [Asphalt Track](https://polyhaven.com/a/asphalt_track) | Dimitrios Savva |
| asphalt_street_worn (Mbare road, run-offs) | [Asphalt 04](https://polyhaven.com/a/asphalt_04) | Sergej Majboroda, Jenelle van Heerden |
| laterite_red (Mbare verge and ground) | [Red Laterite Soil Stones](https://polyhaven.com/a/red_laterite_soil_stones) | Amal Kumar |
| grass_dry (savanna, fynbos, VF ground) | [Withered Grass](https://polyhaven.com/a/withered_grass) | Charlotte Baglioni |
| concrete_precast (walls, quay) | [Precast Concrete Wall](https://polyhaven.com/a/precast_concrete_wall) | Dimitrios Savva |
| kerb_painted_concrete (kerbs) | [Painted Concrete 02](https://polyhaven.com/a/painted_concrete_02) | Rob Tuytel |
| corrugated_iron (Mbare tin roofs) | [Corrugated Iron 02](https://polyhaven.com/a/corrugated_iron_02) | Sergej Majboroda, Jenelle van Heerden |
| plaster_stucco (Mbare plaster) | [White Stucco](https://polyhaven.com/a/white_stucco) | Amal Kumar |
| sand_coastal (VF Kalahari-sand verge) | [Sand 03](https://polyhaven.com/a/sand_03) | Charlotte Baglioni |
| basalt_dark_rock (Batoka gorge) | [Dark Rock](https://polyhaven.com/a/dark_rock) | Amal Kumar |
| HDRI (until B02 Mbare + Savanna; still imported) | [Kloofendal 38d Partly Cloudy](https://polyhaven.com/a/kloofendal_38d_partly_cloudy) | Greg Zaal |
| HDRI (until B02 Victoria Falls; still imported) | [Kloofendal 28d Misty](https://polyhaven.com/a/kloofendal_28d_misty) | Jenelle van Heerden, Greg Zaal |
| HDRI (until B02 Cape Town; still imported) | [Simon's Town Road](https://polyhaven.com/a/simons_town_road) | Greg Zaal |
| HDRI Savanna golden hour (imported, optional, not used by default) | [Plains Sunset](https://polyhaven.com/a/plains_sunset) | Dimitrios Savva, Jarod Guest |
| HDRI Mbare + Savanna (B02, F1) | [Waterkloof Farm](https://polyhaven.com/a/waterkloof_farm) | Jenelle van Heerden |
| HDRI Cape Town (B02, F1) | [Aristea Wreck](https://polyhaven.com/a/aristea_wreck) | Greg Zaal |
| HDRI Victoria Falls (B02, F1) | [Safari Sunset](https://polyhaven.com/a/safari_sunset) | Dimitrios Savva, Jarod Guest |
| HDRI Victoria Falls + Cape Town (B04a / TV-CT; TV-P: `syferfontein_18d_clear_puresky_nodisc_2k.hdr` is a CC0 derivative with the sun disc and halo painted out by `AgentScripts/hdri_clamp_sun.py`) | [Syferfontein 18d Clear Pure Sky](https://polyhaven.com/a/syferfontein_18d_clear_puresky) | Poly Haven (author on the asset page) |

### Water maps (B03, F2)

`Assets/SunscarRun/Art/Textures/Water/` (imported by `BuildScene.WaterTex`, used by the `Sunscar/Water` shader: Cape Town sea, B04 Zambezi):
`water_normal_sea_1k.png`, `water_normal_ripple_1k.png` and `foam_mask_crest_1k.png` were generated offline by the project (prep run P-B,
`HDStaging/campaign/water_f2/`, CC0); `foam_mask_acg_foam002_1k.png` is levels-remapped from ambientCG
[Foam 002](https://ambientcg.com/view?id=Foam002) (CC0 1.0). The Chapman's cliff uses the Poly Haven `basalt_dark_rock` set above, tinted sandstone.
The Table Mountain massif, peaks and tablecloth are procedural (project-made meshes and shaders, no third-party data; the staged Sketchfab
"Table Mountain" model was not used).

### Bo-Kaap street setts (FIX-R6)

`Assets/SunscarRun/Art/Textures/cobble_paving150/` (colour, normal GL, AO; from `HDStaging/campaign/cobble_paving150/`): ambientCG
[Paving Stones 150](https://ambientcg.com/view?id=PavingStones150) (CC0 1.0), tinted grey on the `CtCobble` material.

### Campaign banners (B02, F7a): generated, fictional

`Assets/SunscarRun/Art/Textures/Banners/`: sponsor_kweza_tyres, sponsor_dustline_motor_oil, sponsor_tsunga_energy, gantry_zambezi_circuit,
gate_sunscar_paddock (2048×512) were generated offline by the project (prep run P-A, Python/PIL, `HDStaging/campaign/banners_f7a/`);
start_zambezi_circuit and start_atlantic_circuit (2048×330, the START-sign aspect) were derived from them by the B02 builder (PIL; macOS
Impact / DIN Condensed rasterised into the image, no font files shipped). All brands are fictional (Kweza, Dustline, Tsunga, Zambezi
Circuit, Atlantic Circuit are event/brand names made up for Sunscar Run). Dedicated CC0.

### Mbare signboards and petal carpet (B09, F7b/F8): generated, fictional

`Assets/SunscarRun/Art/Textures/Campaign/`: kiosk_sign_{1..4}_*_1024x384.png (Mai Rudo tuckshop, fresh barber, phone repairs, sadza &
stew; painted corrugated sheet) are the F7b prep-run images (`HDStaging/campaign/signage_f7b/`, Python/PIL, macOS system fonts rasterised,
no font files shipped); jacaranda_petal_carpet_1024.png was made by the B09 builder from the F8 petal scatter
(`AgentScripts/Staging/B09/petal_carpet.py`: 4×4 tiles in a lobed, thinning disc). Brands fictional. Dedicated CC0.
The B09 durawalls, steel gates, burglar bars and lean-to extensions are procedural (project-made meshes and generated textures).

## Code (PH1 physics, staged in AgentScripts/Staging/Physics/; in the game once integrated, see docs/PHYSICS_PLAN.md)

| Our file | Ported from | Author | Licence | Source |
|---|---|---|---|---|
| `SteeringModel.cs` (grip-limited lock, front-axle slip, opposite-lock range, unwind-first slew, key rate by speed, ESC reference yaw + dead bands) | `Source/OSDS/Private/Gameplay/OsdsDriverShaping.cpp`, `Source/OSDS/Private/Vehicle/OsdsVehicleSim.cpp` (C# rewrite of the same maths) | OSDS contributors | MIT | OSDS repository (local copy `~/Desktop/Code/osds`) |

Read for patterns and numbers only (no code copied): [Randomation Vehicle Physics](https://github.com/JustInvoke/Randomation-Vehicle-Physics) (MIT), [ArcadeCarPhysics](https://github.com/SergeyMakeev/ArcadeCarPhysics) (MIT), [Tork](https://github.com/adrenak/tork) (MIT). librecorsa (AGPL-3.0): published tyre/telemetry facts only (`docs/physics/README.md`), no code.

OSDS licence notice (required by MIT):

> MIT License
>
> Copyright (c) 2026 OSDS contributors (named OSDS contributors until November 2026)
>
> Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:
>
> The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.
>
> THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

- **B10 (Savanna, 2026-11-30):** reuses already-credited models only — AcaciaTree (lex_ram), Acacia (scadl), Realistic HD Yellow bush lupine + Rosemary willow (PlantCatalog), Dry grass (Pixel-bit), Realistic HD Candelabra tree (PlantCatalog; now modified: auto-generated LOD1), Free Pack - Rocks Stylized (polyone; Savanna copies re-materialled with the B07 granite recipe). All CC BY 4.0. The Savanna no longer places the Bush models pack (lolipop_1707) or the evolveduk acacia scatter (the evolveduk acacia stays for the SV-G1 giraffe moment).

- B11 (2026-11-30): no new third-party assets. Sunscar/Ground + Sunscar/Surface shaders are original; they reuse the already-credited Poly Haven CC0 sets (withered_grass, red_laterite_soil_stones, asphalt_track/asphalt_04, precast_concrete_wall, white_stucco, dark_rock, sand_03) and the existing N1b thorn acacia.

- B12 (Mbare, 2026-11-30): no new third-party assets. Procedural council houses, gallery-access flats, the Mbare Musika portal-frame shed, parasol canopies and all their textures (plaster, brick, 76 mm corrugated iron albedo + normal, glass/curtain, steel door) are generated in `BuildScene.cs`. Uses the project-generated CC0 F8 maps from `HDStaging/campaign/` (striped_fabric ×3, graffiti_decals ×4 — fictional words/brands, see that folder's CREDITS.txt). The Troyes market hall (Sketchfab) and the N1b `tin_house`/`flats_brick`/`flats_jade` models are no longer placed in Mbare (their credit lines stay: other code paths can still use them).

- B13 (Mbare + braking boards on all 4 tracks, 2026-11-30): no new third-party assets. Uses the project-made CC0 F7b signage (`HDStaging/campaign/signage_f7b/`: 8 fictional posters, 150/100/50 boards atlas, MBARE MUSIKA banner, faded Zimbabwe flag — public-domain national flag design), copied into `Assets/SunscarRun/Art/Textures/Campaign/`. Generated by `AgentScripts/Staging/B13/b13_tex.py` (Python/PIL, dedicated CC0): `b13_posters_atlas_2048.png` (the F7b posters packed 2×4), `b13_crowd_atlas_2048x1024.png` (64 drawn spectator figures), `b13_mural_atlas_2048x1024.png` (4 flag/chevron/zigzag murals with peel and grime), `b13_lamp_bank_256.png`, `b13_terrace_512.png`. `Sunscar/Card` shader, lattice floodlight masts, billboard frames, gantry truss, Rufaro bowl and the water-tower legs are procedural (`BuildScene.cs`). The `race_stadium_light` (thundermind) and `race_stadium_seats` models are no longer placed in the Rufaro bowl / for the grandstand floodlights (credit lines kept: the grandstand still places the seats).
- B14 (Mbare vehicles, kiosks, fuel station, roadside kit, 2026-11-30): no new third-party assets. Uses the project-made CC0 F7b signage (`HDStaging/campaign/signage_f7b/`: kombi route boards + signwriting atlases, Msasa Fuels canopy fascia / price totem / pump panel — "Msasa Fuels" is fictional). `AgentScripts/Staging/B14/b14_atlas.py` (Python/PIL, dedicated CC0) packs route boards + signwriting with a generated mud-splash band into `Assets/SunscarRun/Art/Textures/Campaign/b14_kombi_atlas_2048x2048.png`. Bus canopies, street lights, drum bins, litter, vendor tables, insulators and the fuel totem are procedural (`BuildScene.cs`). The Mbare Flats/ZESA bakkies now use the generic traffic-pack pickup instead of the Hilux glb (credit line kept: the glb stays imported).
- RW1a (2026-11-30): no new third-party assets. `Art/Vehicles/Shared/carbon_weave_normal.png` is the GT3 R model's own carbon-weave normal map (glb image 6, re-centred), so it carries that model's credit and licence (Porsche 911 GT3 R — MattDoesBlender; replace with the model in B15). Everything else (basalt shader changes, hotel/border-post/Bo-Kaap details, flame lilies, ferns, hill + fynbos scrub) is procedural, project-made.
- RW1b (Mbare/Savanna/VF ground + street kit, 2026-11-30): no new third-party assets. The kombi/kiosk mud-splash band (`b14_kombi_atlas_2048x2048.png`, regenerated by `AgentScripts/Staging/B14/b14_atlas.py`), the netball-court markings, dirt-skirt decal and lens/plate materials are procedural, project-made (CC0).
- RW2a (Mbare leftovers, 2026-12-01): no new third-party assets. `b13_crowd_atlas_2048x1024.png` regenerated with shaded figures and faces by `AgentScripts/Staging/RW2a/crowd_atlas.py` (Python/PIL, project-made, dedicated CC0). The vendor-cart canopy print `rw2a_cart_canopy_1024.png` ("MAI RUDO'S SADZA & NYAMA", fictional; replaces the glb's Devanagari art on the same CC BY vendor-cart model) is generated by `AgentScripts/Staging/RW2a/cart_canopy.py` (project-made, CC0; fonts are only rasterised into the image). Tarp, contact-shadow, scrub-patch and grime textures, bottle crates, bread, sacks and luggage bundles are procedural (`BuildScene.cs`).
