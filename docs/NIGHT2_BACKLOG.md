# Night 2 backlog — Scenery V2 (2026-11-29 ~15:00 → 2026-11-30 08:00 CST)

Owner's ask (12:45): "run it overnight right after the final build" — Scenery V2 from docs/SCENERY_ART_DIRECTION.md
(current scores: Mbare 3.7, Savanna 3.0, Victoria Falls 3.1, Cape Town 2.9 → target ≥ 7/10 each).

Rules (same as before): starts only after the day's R-final is committed · one Unity-driving agent at a time ·
builder brief docs/TECH_PLAN.md §6.1, reviewer §6.4 · clean compile, 0 new console errors, Play-mode checks
(Race3Laps per touched track; Mbare [420,2,3]), perf p95 ≤ 16.7 ms per track (AC power, no SunscarRun.app running — NEVER quit or kill the app yourself, the owner may be playing it; if it's running, log perf as invalid and re-measure later),
commit per stage (no push), log lines in docs/OVERNIGHT_LOG.md · disk: run AgentScripts/disk_guardian.sh if < 5 GB,
pause Unity work if < 2 GB · licence: CC0/CC-BY only, verify each Sketchfab model page licence before import, no
ripped/game-extracted models, credit in docs/CREDITS.md · never delete the unverified worktrees ·
captures at 1920×1080 for every visual change and the builder must LOOK at them and compare with ArtRefs/ moodboard.

Status: [ ] todo · [~] running · [x] done · [-] skipped · [!] failed

- [x] N1 (done 13:1x: 13 models, 47.8 MB, CC-BY; swaps + grass fix in SCENERY_ART_DIRECTION.md) — Asset fetch for scenery gaps (doc's asset-gap list: woodland tree, termite mound, grass clump, cliffs,
      Table Mountain, water tower, minaret, laundry line, billboard, power pylon, warthog; ~60–90 MB) — download +
      inspect + prep (no Unity), verify licences on the model pages, credits
- [x] N2 (done 16:45; perf invalid — owner app running; looks still ~4/10, see log) — Terrain + haze + ground transitions on all 4 tracks (SceneryV2 terrain generator: flat at track, dip behind
      barrier, rising hills; per-track haze/fog colour script; dirt bands + contact shadows at wall/building bases;
      fix black grass alpha) — top-3 items of the doc
- [x] R-N1 (done 17:20; PASS-WITH-NOTES, see log) — Review gate (scores re-rated by the reviewer against the doc's rubric with captures)
- [ ] FIX-N1a — Cape Town Race3Laps: 1 reset again (worst drop 0.86 m; N2 also 1, D10 had 0) — find the reset spot (prop/terrain/merged group near the line?) and the 2 props buried 0.44 m on the slope; target 0 resets
- [ ] FIX-N1b — Perf re-check on AC power: R-N1 measured on BATTERY (Editor Game view 843×465); after the LOD fix p95 Mb 9.2 / Sv 4.3 / VF 3.9 / CT 12.8 ms (CT max 28 ms spikes = MSAA, known). Tris still 2–6 M (Mbare 6.1 M mean: non-terrain — shadows/merged scatter); re-measure at 1920×1080 on AC before N4 adds real trees/houses (budget LODs/impostors there)
- [x] N1b (done 17:0x: 88 MB CC-BY; stone pines, rainforest broadleaf + ferns, woodland, rondavel, 2nd acacia, Mbare tin-roof/plaster houses, shops, balcony flats) — Realistic trees + houses asset fetch (owner 16:31: trees look fake — primitive umbrella/lollipop trees; houses are coloured blocks) → SketchfabStaging/realism, SCENERY_ART_DIRECTION '## N1b realism assets' (no Unity)
- [ ] N3 — Skylines + landmarks (replace primitive skylines: layered ridges, real Table Mountain + flowing tablecloth,
      Lion's Head/Signal Hill, VicFalls separate cascades + rock + visible spray column, Mbare Kopje + CBD silhouette,
      Savanna kopjes/baobab groves at a waterhole); landmark visible from every braking zone (helper reports gaps)
- [ ] N4 — OWNER PRIORITY: replace EVERY primitive tree and block house on all tracks with the N1b realistic models (textured houses with windows/doors/roofs, real trees with leaves) · Clustered scatter + per-track set dressing (Poisson clusters of 3/5/7 with understorey, density falloff,
      no identical neighbours; Mbare roofscape + staggered flats + laundry; Cape Town Bo-Kaap terraces up a slope +
      fynbos; Savanna woodland; roadside kits: sagging power lines, distance boards, crowds at corners); remove
      leftover primitives
- [ ] R-N2 — Review gate + re-score all tracks (target ≥ 7/10), perf check, captures
- [ ] N5 — Polish leftovers if time: app size 1.59 GB (was 220 MB) — set texture compression/max sizes for the 2K PBR sets and HDRIs (e.g. HDRI 2K→1K cubemap, ASTC/BC7, crunch off), target < 600 MB; Mbare floating boulder (merged scatter — fix in rebuild); Cape Town MSAA spikes (consider MSAA off + SMAA Medium on Cape Town only or globally); Cloud Save test values can return via max-credits merge — reset the cloud slot via PlayerSave or change merge for credits;  D7 confetti GC + far name-tag overlap + callout codes; D8 Drift mode (staged)
- [ ] R-N-final (by 07:30) — full regression on 4 tracks, reset local test progress, rebuild macOS app (native res),
      revert build churn, clean git, "Night 2 summary" at the top of docs/OVERNIGHT_LOG.md with before/after scores and
      captures list

## Audit additions (asset quality)

Source: docs/ASSET_QUALITY_AUDIT.md (17:00; 158 rows inventoried, 147 rated, **131 below 7/10**; every rating cites a capture). Items
already in N2–N5 or SCENERY_ART_DIRECTION §5 are not repeated here. N1b owns the tree and house models; the audit gives N4's acceptance criteria.

- [ ] N3+ (add to N3) — Skies: the Cape Town HDRI `simons_town_road` shows giant near-field cliffs and trees above the scenery
      (N2_capetown_b/c) → swap it for an open-horizon CC0 HDRI or hide its lower band behind the N3 mountain (audit A3). The Kloofendal horizon
      shows a European tree line on Savanna (N2_savanna_a) → hide it behind the N3 ridges or use `plains_sunset` (A4). VF: haze to
      ~50 %, a warm low sun to backlight the spray (A5).
- [ ] N3+ — Landmarks the doc does not cover: VF start gantry → `race_starting_line` truss with a printed banner, no floating TMP (A7);
      Chapman's rock face → N1 `rock_desert_cliff6`/`rock_cliff_lowpoly` strata (A40); sea + Zambezi water shader (2 normal maps,
      Fresnel, shore foam) (A41/A42); Waterfront clock tower, silo, STS cranes, Ferris wheel and kramat as procedural detail
      builds (A35–A38); bridge weathered-steel material (A31); softer rainbow (A32).
- [ ] N4+ (add to N4) — Wall and prop swaps: VF tyre walls → `race_tire_stack` models (A8); every boulder_* → HD basalt/granite material,
      sunk with a dirt skirt (A25/A34); Musika hall → a tin portal shed (A22); billboards, braking boards and the Musika banner → N1
      `road_billboard_pack` with fictional poster art (A27); Rufaro bowl → seat modules (A28); flats → plaster set + laundry + tanks (A20);
      crowd → MPB shirt colours + per-person bob phase (A23); VF coconut palms → date palms (A24); kombi and bus signwriting (A19).
- [ ] N5+ (add to N5, do A1 first) — **A1 player GT3 R purple rear diffuser** (in every chase capture → carbon black);
      **A2 Savanna road flat red** (tint ≤ 35 % over asphalt or a laterite-gravel blend); checkpoint gate planks on all
      tracks → delete the visual or use a truss + banner (A6); nitro flame cone (A10); dust flipbook (A11); sparks burst (A12); tyre smoke (A13);
      paint clear-coat in race light (A15); menu windscreen frosted (A16); garage hall light + floor (A43); pre-race card (A44);
      Savanna barrier scheme (A9); remove unused imports from the build (danfo, hippo, european pack, barricades, old tyres, barrier scan).
- [ ] R-N-final+ — Re-shoot the 4 menu TrackShots from the new hero viewpoints (A45). **Capture checklist: ASSET_QUALITY_AUDIT §9** —
      65 named 1920×1080 shots (Mbare MB-01..14, Savanna SV-01..09, Victoria Falls VF-01..10, Cape Town CT-01..10,
      CAR-01..09, FX-01..04, UI-01..05, SKY-01..04) saved as Screenshots/FINAL_<track>_<id>.png. The reviewer opens every file;
      any "never" item fails the shot: a primitive silhouette, a lollipop tree, a block house, a floating or sunk prop, black or speckled foliage,
      a straight horizon, an identical evenly spaced row, a purple diffuser, an HDRI near-field object, z-fighting, floating text, a pink material. Pass also needs
      3 value bands, grounded objects, a landmark in frame, sharp textures and p95 ≤ 16.7 ms logged.
