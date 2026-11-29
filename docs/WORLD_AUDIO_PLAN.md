# Sunscar Run — World Audio Plan (task D3)

Status: **staged, not integrated.** The code is in `AgentScripts/Staging/Audio/`, outside `Assets/`, so nothing has been imported and the Editor is untouched.

Sources: RESEARCH_RACING_POLISH #1 and §3.3, GAME_DESIGN_PLAN §6.7, UI_POLISH_PLAN §2.5, §4.10, §4.12, §6 and §10a.

The rules for this work:

- C# 9.
- No palette use.
- No allocation in any `OnAudioFilterRead` or per-frame path.
- All tunables live in one ScriptableObject, `WorldAudioConfig`.

**Compile check (2026-11-29).** All 13 staged files compile clean (0 errors, 0 warnings) with Unity 6000.3.29f1's bundled Roslyn (`-langversion:9.0`). Two passes were run:

- The Editor defines.
- The player defines, with `UNITY_EDITOR` and `DEBUG` removed.

Each pass compiled the files together with every game script in `Assembly-CSharp.csproj`. The staged `AudioMix.cs` replaced the original, so `RaceAudio`, `NitroSystem`, `ImpactFX` and `GarageStage` were checked against the new `AudioMix`.

The response files are kept next to the code. To re-run the check:

```
E=/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/Resources/Scripting
D=$(grep -o '<DefineConstants>[^<]*' Assembly-CSharp.csproj | sed 's/<DefineConstants>//')
$E/NetCoreRuntime/dotnet $E/DotNetSdkRoslyn/csc.dll -nologo -noconfig -nostdlib -target:library -langversion:9.0 \
  -define:"$D" -out:/tmp/check.dll @AgentScripts/Staging/Audio/refs.rsp @AgentScripts/Staging/Audio/src.rsp
```

**Offline DSP render (.NET 6, optimised build).** Every synth was driven through `OnAudioFilterRead` at 48 kHz stereo. Results:

- 0 NaN or Inf values.
- DC offset below 0.006.
- The wind gain at 200 km/h is 16× the gain at 50 km/h.
- The rumble cutoff glides from 90 Hz to 190 Hz and reaches 189 Hz after 0.2 s.

Measured cost per source, in ms of CPU per second of audio:

| Source | Cost |
|---|---|
| AI voice | 1.4 |
| Road + wind | 1.9–2.9 |
| Market bed | 1.8 |
| Crowd | 2.1–2.4 |
| Sea | 1.6 |
| Insects | 0.8 |
| Waterfall | 0.6 |
| Birds, gulls | 0.3 |

Expect 2–4× these figures under Mono in the Editor. Measure with **Code Optimization = Release**, using the bug icon in the Editor status bar.

---

## 0. Files and where they go

| Staged file | Copy to | What it is |
|---|---|---|
| `AudioMix.cs` | **replace** `Assets/SunscarRun/Scripts/Audio/AudioMix.cs` | The static gain layer. `Engine` changes from `const` to a field; the design defaults become named constants. |
| `AudioSettingsStore.cs` | `Scripts/Audio/` | The six Settings sliders: persistence, applying them, labels and descriptions. |
| `SynthDsp.cs` | `Scripts/Audio/` | Noise and filter structs, the fast sine, the shared DC clip, `SynthClip.MakeSource`, and the `DspStats` cost/GC counters with Profiler markers. |
| `WorldAudioConfig.cs` | `Scripts/Audio/` | The ScriptableObject that holds every tunable. |
| `SurfaceSound.cs` | `Scripts/Audio/` | `SurfaceKind`, the per-collider classifier (cached), and an optional override component. |
| `AIEngineVoice.cs` | `Scripts/Audio/` | The light engine synth: LOW + MID layers, 3D. |
| `AIEngineVoicePool.cs` | `Scripts/Audio/` | Picks the nearest 3 cars, with hysteresis, swap fades and doppler. |
| `RoadNoiseSynth.cs` | `Scripts/Audio/` | The player's speed layers in one 2D filter: wind, rumble, grit, cobble bumps, tyre roll, wet hiss and curb thrum. |
| `AmbienceEmitter.cs` | `Scripts/Audio/` | Ten procedural ambience kinds, including line sources. |
| `WorldAudioPlacements.cs` | `Scripts/Audio/` | The emitter table for each track (§3.2). |
| `WorldAudio.cs` | `Scripts/Audio/` | The orchestrator. It is the only component the builder adds. |
| `IdleSampleLayer.cs` | `Scripts/Audio/` | Optional CC0 idle layer (§5). Off by default. |
| `VerifyAudio.cs` | stays in `AgentScripts/Staging/Audio/` and is run with `script run` | The play-mode checks (§7). Once green, paste `AudioLayers` into `Verify.cs`. |
| `refs.rsp`, `src.rsp` | stay | Compile-check response files. Not game code. |

`RaceAudio`, `EngineSynth`, `TyreSquealSynth` and `SynthClips` do not change. The player's engine stays the 2D `EngineSynth`.

## 1. AI engine voices

- **Recipe.** GAME_DESIGN_PLAN §6.7, "the same synth at half complexity":
  - LOW layer: square at f0/2 + saw at f0, LP 500 Hz.
  - MID layer: saw at f0 + sine at 2f0, LP 600 + 3500·throttle Hz.
  - Equal-power crossfade from LOW to MID over 3000–4500 rpm.
  - Burble at f0/3: depth 0.2–0.3, set per car.
  - Load: +4 dB on throttle, −6 dB off.
  - 18 Hz limiter chop.
  - 90 ms shift duck, detected by polling `car.Gear`, so no events are subscribed.
  - No HIGH layer, intake noise, crack or crackle.
  - f0 = rpm / 20 × per-car trim (±4 %, from `Racer.number`) × boost (+2 semitones) × doppler.
- **Pool.** 3 GameObjects, made once and parented to the Race object. Only these 3 run `OnAudioFilterRead`; AI cars carry no audio components.
- **Selection** runs every 0.1 s:
  - It measures the distance from the listener to each AI car.
  - A car that already has a voice competes with `d·(1 − 0.15) − 4 m`, so cars at similar range do not swap voices back and forth.
  - When a car leaves the nearest 3, its voice fades out over 80 ms, jumps to the new car, snaps its pitch and fades back in.
  - A voice with no car within 140 m (`aiMaxDistance` + 20) stops: the AudioSource is stopped and the filter disabled.
- **Spatialisation.** `spatialBlend` 1, min 5 m, max 120 m, custom inverse-distance rolloff with a tail fade to 0 at max.
  - The source plays a looping **DC clip** and the filter multiplies into it.
  - Without a clip, the output of `OnAudioFilterRead` gets no 3D attenuation or panning.
  - Unity's doppler resamples only the clip, so `dopplerLevel = 0` on the source. Doppler 0.5 is computed in `AIEngineVoicePool.Tick` from the radial velocities of the car and the listener, then applied to the pitch.
- **Safety rule.** A DC source must never play unfiltered, because that outputs full-scale DC. The code always stops the source before disabling the filter, and enables the filter before playing. `VerifyAudio` counts any violations (`dcUnfiltered`).

## 2. Wind, road and curbs (player car, one 2D filter)

`WorldAudio.UpdateRoad` reads the 4 wheels with `GetGroundHit` each frame. It classifies each collider once: the result is cached per collider and the cache is cleared on scene load. It then blends the surface presets by grounded-wheel share.

The audio thread glides every parameter over 40 ms.

| Layer | Recipe | Gain |
|---|---|---|
| Wind | Pink noise, 2-pole LP at 300 + 15·v Hz, gusts above 50 % speed | `windGain`·speed01² |
| Rumble | White noise, 2-pole LP at the preset `rumbleHz`, scaled ×0.8–1.2 by speed | preset·(v/30)^0.7 |
| Grit | HP clicks at `gritPerMetre`·v per second (dirt and verge) | preset·min(v/8, 1) |
| Cobble | Soft 140 Hz pulses at 6.5 per metre (±25 % jitter) | 0.14·cobble share |
| Tyre roll | Band noise at `rollHz` + 8·v, Q 1.4 | preset·min(v/40, 1) |
| Wet hiss | HP noise above 3 kHz | preset·min(v/30, 1) |
| Curb | 35 Hz + 70 Hz bursts (35 ms decay, HP 22 Hz) at v / 1.0 m | 0.25·(curb wheels / 2) |

Surface classification (`SurfaceSound.Classify`) follows what BuildScene names things today:

- `Curb L` / `Curb R` → Curb.
- `Road (cobble)` → Cobble (Cape Town, Bo-Kaap).
- `Road (wet)` → Wet (Vic Falls, rainforest).
- A collider with no `Surface`, or with `topSpeedFactor` < 0.9, → Rough (ground, verge).
- `kicksDust` → Dirt (Savanna's laterite road).
- Everything else → Asphalt.

To force a kind, add a `SurfaceSound` component to the collider.

## 3. Ambience

### 3.1 Recipes (`AmbienceEmitter.kind`)

| Kind | Recipe |
|---|---|
| MarketBed | Brown noise LP 800 Hz. Chatter: noise through 700 / 1200 Hz band-passes, 0.15–0.5 s bursts, about 6 per second, 4 talkers with syllable AM. |
| KombiRank | Light chatter. Horn: 300 + 375 Hz square dyad, LP 1.8 kHz, 0.35 s or a double toot, every 6–15 s. Plus a 24 Hz diesel idle. |
| Crowd | Murmur bed. Swell: noise LP 2.5 kHz plus claps, 1.5 s attack / 2 s release. |
| SavannaWind | Pink noise, LP 220–820 Hz on a random gust (2–5 s), plus grass rustle. |
| Insects | Cicada: 4.6 kHz band, 48 Hz pulse train, 4–9 s phrases. Cricket: 4.2 kHz, 3 × 18 ms chirps. |
| Birds | Chirp phrases of 2–6 notes, 2.2–3.6 kHz sweeps. A Cape turtle dove coo now and then. |
| Waterfall | Brown noise LP 450 Hz ×1.3 + pink LP 1.8 kHz ×0.45, slow 0.08 Hz surge. |
| SeaWaves | Two overlapping 7–12 s swells (breaking LP sweep 300→2500 Hz, backwash fizz) over a brown bed. |
| Gulls | "Kyow" calls (1.4 → 1.8 → 0.95 kHz, harmonics, 55 Hz roughness), 1–4 per phrase every 3–10 s. |
| CityHum | Brown noise LP 300 Hz, a slow traffic swell, a far horn every 10–25 s. |

**Crowd swell.** A crowd emitter swells while any car is within 40 m of it; for the grandstand, the distance is measured to the 80 m line along the stand. It also holds the swell for:

- 4 s when the player finishes (emitters within 150 m),
- 2 s when an AI car finishes (emitters within 150 m of the finish line),
- 3 s at GO (emitters within 200 m of the S/F line).

**Culling.** Emitters beyond `maxDistance` + 15 m are stopped and their filter disabled. The check runs at 4 Hz.

**Line sources.** The emitter moves each frame to the point on its polyline nearest the listener. This is how the falls, the shore and the grandstand are done.

**Pause.** Ambience is ducked 6 dB while paused. Engines, wind and road go silent.

### 3.2 Placements per track

The builder does not place anything by hand. `WorldAudio` spawns the table for `TrackConfig.trackId` at Start.

Coordinates are world (x, z). They were computed from the `BuildScene.cs` centrelines with the same Catmull-Rom spline and 2 m resample:

- Savanna is recentred on (33.1, 99.4).
- The other tracks are not recentred.

"Raw" is the arc from ctrl[0]. TrackPath d = raw − start arc: Mbare 150, Vic Falls 47, Cape Town 120. "snap" means a raycast to the ground plus h.

**Mbare.**

| Emitter | Kind | Position | Distance | Where |
|---|---|---|---|---|
| Amb Musika Market | MarketBed | (−30, 16), snap + 1.6 | 15–180 | Raw 250–300, north of the straight (stalls) |
| Amb Market Chicane | MarketBed ×0.9 | (45, 363), snap + 1.6 | 12–150 | Raw 1100–1250 |
| Amb Kombi Rank | KombiRank | (−182, 417), snap + 1.2 | 15–220 | Raw 1410, outside (north) |
| Amb Grandstand | Crowd, line | (−129, −24) → (−49, −24), snap + 3 | 12–200 | Raw 212, the 90 m stand south of the S/F |
| Amb Harare Bed | CityHum ×0.35 | 2D, follows the listener | — | — |
| auto crowds | Crowd | clusters of `Crowd` blocks (35 m), ≤ 5 | 12–160 | Matapi, Market Chicane, Rufaro, Jacaranda, Kopje |

**Savanna.**

| Emitter | Kind | Position | Distance | Where |
|---|---|---|---|---|
| Amb Savanna Wind | SavannaWind ×0.9 | 2D | — | — |
| Amb Insects East | Insects | (125, −137) + 1 | 8–90 | d 150, 40 m right |
| Amb Insects West | Insects | (−266, 19) + 1 | 8–90 | d 900, 40 m right |
| Amb Insects Infield | Insects ×0.8 | (88, 50) + 1 | 8–90 | d 560, 45 m left |
| Amb Birds Kopje | Birds | (142, 47) + 4 | 10–140 | d 400, 60 m left |
| Amb Birds Baobab | Birds | (−160, −157) + 5 | 10–140 | d 1050, 60 m right |

**Victoria Falls.**

| Emitter | Kind | Position | Distance | Where |
|---|---|---|---|---|
| Amb Falls Roar | Waterfall ×1.2, line | x 726, y 15, z −430 → 450 (absolute) | 60–1100 | The cascade curtain. 0.46 of full level at the nearest track point (~125 m), about 0.08 at the far side (~750 m). |
| Amb Bridge Wind | SavannaWind ×0.7 | (590, −2) + 8 | 10–120 | Raw 300, Zambezi Bridge |
| Amb Rainforest Birds | Birds | (328, 346) + 5 | 10–140 | Raw 2200 |
| Amb Rainforest Insects | Insects ×0.9 | (466, 362) + 1 | 8–90 | Raw 2350 |
| Amb Mopane Insects | Insects | (480, −344) + 1 | 8–90 | Raw 740 |
| Amb Big Tree Birds | Birds | (293, −373) + 6 | 10–140 | Raw 940 |
| Amb Kalahari Insects | Insects | (3, −204) + 1 | 8–90 | Raw 1400 |
| Amb Kalahari Birds | Birds ×0.8 | (−56, 3) + 5 | 10–140 | Raw 1600 |

**Cape Town.**

| Emitter | Kind | Position | Distance | Where |
|---|---|---|---|---|
| Amb Atlantic | SeaWaves, line | (2600, 381) → (−215, 381) → (−215, −550), y 0 | 40–600 | The shoreline (`CtSeaX` / `CtSeaZ`) |
| Amb Gulls Quay | Gulls | (120, 395), snap + 12 | 15–250 | — |
| Amb Gulls Harbour | Gulls | (380, 392), snap + 14 | 15–250 | — |
| Amb Gulls Cliff | Gulls ×0.8 | (−225, 0), snap + 12 | 15–250 | — |
| Amb Harbour Market | MarketBed ×0.6 | (200, 296), snap + 1.6 | 12–140 | Waterfront |
| Amb Bo-Kaap | CityHum ×0.7 | (470, 60), snap + 3 | 15–160 | — |
| Amb Chapman's Wind | SavannaWind ×0.8 | (−168, −57), snap + 6 | 15–200 | — |
| auto crowds | Crowd | from the Waterfront `Crowd` models | — | — |

If BuildScene changes a centreline, regenerate the coordinates. The helper script was a throwaway: rerun the same Catmull-Rom and resample in Python, or ask for a TrackPath-arc version of the table.

## 4. Mixer layer and Settings sliders

`AudioMixer` assets **cannot be created from script.** The only path is the internal `UnityEditor.Audio.AudioMixerController`, which is unsupported. So the static `AudioMix` layer stays the mixer, as GAME_DESIGN_PLAN §6.7 intended, and it is extended:

- **Master** = `AudioListener.volume`, set through `GameSession.MasterVolume` (key `sunscar.volume`).
  - Applied once, it covers every source.
  - `AudioMix.Master` stays 1, so there is no double attenuation.
  - The existing MainMenu volume row stays in sync with the new slider.
- **Music, SFX, Ambient** = the design default × slider/10. The defaults are 0.5, 0.8 and 0.35.
- **Engine** = 0.55 × slider/10. It is a share inside SFX, so the SFX slider also lowers engines.
- **Interface** = `UISfx.UiVolume`.

PlayerPrefs keys are `sunscar.settings.audio.{music,sfx,engine,ambient,interface}`. They are applied at `BeforeSceneLoad`.

The UI builder binds the AUDIO rows in UI_POLISH_PLAN §4.12 in this order:

```csharp
// row order: Master, Music, SFX, Engine, Ambient, Interface (UI_POLISH_PLAN §4.12)
for (int i = 0; i <= (int)AudioChannel.Interface; i++) {
    var ch = (AudioChannel)i;
    row.label = AudioSettingsStore.Label(ch);              // "MASTER" … "INTERFACE"
    row.description = AudioSettingsStore.Description(ch);
    row.steps = AudioSettingsStore.GetSteps(ch);            // 0..10 → the 10-segment bar
}
// on left/right: AudioSettingsStore.SetSteps(ch, steps ± 1); UISfx.Play(UISfx.Cue.SliderTick);
// SFX row previews with a SliderTick; the Interface row previews with UISfx.Cue.Confirm.
```

Sources that are already wired: `RaceAudio` (engine, squeal, cues), `NitroSystem`, `ImpactFX`, `GarageStage`, `UISfx` and all D3 sources. Music has no source yet; `AudioMix.Music` waits for Radio (#8).

## 5. Optional: CC0 idle layer (A/B before enabling)

The candidate is `UIStaging/engine/oga_domasx2_loop_1_0.wav` (domasx2, CC0, 0.86 s loop). Its autocorrelation measures **f0 ≈ 60.2 Hz**, which matches the synth's idle f0 (1200 rpm / 20). `loop_0` is 43 Hz and would need pitch 1.4 at idle, so it was rejected.

- **Import:** `Assets/SunscarRun/Resources/Audio/Garage/oga_domasx2_loop_1_0.wav`. Force Mono, Decompress On Load, PCM.
- **Layer behaviour** (`IdleSampleLayer`, made by WorldAudio only when `config.idleLayer` or `IdleSampleLayer.Force == 1`):
  - pitch = (rpm / 20) / 60.
  - level = 0.35 × (1 − smoothstep(idle + 200, idle + 1300, rpm)), ×0.4 on throttle.
  - It is silent above about 2500 rpm, so the race sound stays the synth.
- **A/B protocol:**
  1. Play mode on Mbare's grid during the countdown, plus 10 s of idle and three throttle blips.
  2. Toggle `IdleSampleLayer.Force` between 0 and 1 every 5 s, running `script run` with a one-liner. Record both with the Unity Recorder (audio) or capture the system output.
  3. Two listeners, blind, rate "which sounds like a real car at idle" and "which blends better on the blip".
- **Ship rule:** ship it (`idleLayer = true` on the asset) only if both prefer ON in at least 2 of 3 trials **and** no one hears a seam at the loop point or a level jump at 1500–2500 rpm. Otherwise leave it off.
- If it ships, add the CREDITS line: "Engine idle: 'racing car engine sound loops' by domasx2 (CC0)".

## 6. Builder integration steps

1. Copy the files per §0. `AudioMix.cs` overwrites the original. Wait for a clean recompile.
2. In `BuildScene.SetupRace`, right after the `RaceAudio` line, add:

   ```csharp
   var world = raceGo.AddComponent<WorldAudio>(); world.loop = loop; world.car = car; world.config = EnsureWorldAudioConfig();
   ```

   Add the helper, which creates the asset only if it is missing:

   ```csharp
   const string WorldAudioPath = "Assets/SunscarRun/ScriptableObjects/Audio/WorldAudio.asset";
   static WorldAudioConfig EnsureWorldAudioConfig() {
       var c = AssetDatabase.LoadAssetAtPath<WorldAudioConfig>(WorldAudioPath);
       if (c) return c;
       if (!AssetDatabase.IsValidFolder("Assets/SunscarRun/ScriptableObjects/Audio")) AssetDatabase.CreateFolder("Assets/SunscarRun/ScriptableObjects", "Audio");
       c = ScriptableObject.CreateInstance<WorldAudioConfig>(); AssetDatabase.CreateAsset(c, WorldAudioPath); return c;
   }
   ```

3. Rebuild the four tracks with `BuildScene.All`. The MainMenu has no RaceManager, so no WorldAudio is needed there.
4. Optional §5: import the idle clip, then run the A/B.
5. Run §7. Then the standard done gate (RideHeight, ScriptedLap, Race6) and commit.

## 7. Acceptance checks

These are in `VerifyAudio.cs`. Run them in Play mode, on Mbare unless noted:

```
unity command script run --file AgentScripts/Staging/Audio/VerifyAudio.cs --entry VerifyAudio.AudioLayers --timeout 300
```

**AudioLayers (one run).** It starts the race, drives the player at full throttle for 10 s, then 300 frames at 0.6 throttle.

- **(a) Voice and filter counts.**
  - Active engine filters (`EngineSynth` + `AIEngineVoice`) stay at or below 4.
  - Every voiced car is within the nearest-3 band: the 4th-nearest distance / 0.85 + 4 m, + 15 m for the 0.1 s selection lag.
  - Every voice sits within 3 m of its car.
  - A voiced car within 120 m always has `enabled && isPlaying` true.
  - `dcUnfiltered == 0`.
- **(b) Wind.** Wind gain at the top speed reached is at least 0.75 × (v/50)² of the gain at 50 km/h, and at least 4× when 200 km/h is reached. Offline, it is 16×.
- **(c) Surfaces.** The rumble cutoff glides 90 → 190 Hz within 0.2 s (offline: 189 Hz at 0.2 s), and every `Curb*`, `Road` and `Verge*` collider classifies as expected.
- **(d) DSP cost.** The `DspStats` Stopwatch total over 300 frames is ≤ 1.5 ms per frame. The run also reports `dspCorePct` and the per-category ms per callback.
  - Cross-check in the Profiler: the markers `WorldAudio.AIEngine`, `WorldAudio.Road` and `WorldAudio.Ambience` show on the audio thread with Deep Profile off.
  - Unity's own "Audio" module DSP CPU should be < 5 %.
- **(e) GC.**
  - Audio-thread allocation is 0 B (`GC.GetAllocatedBytesForCurrentThread` inside each callback).
  - Main-thread "GC Allocated In Frame" with WorldAudio on minus off is ≤ 512 B per frame.
- **Census (reported, not gated).** AudioSource count and how many are playing, emitters and active emitters, auto-crowd count.

  Expected on Mbare at the grid: about 15 sources. That is RaceAudio's 3, NitroSystem's sources, 3 AI voices, 1 road, 5 table emitters and up to 5 auto crowds. 4–6 play at once.

**Other entries.**

- `VerifyAudio.CrowdSwell`: the first active Crowd emitter's swell reaches more than 0.9 within 1.6 s. Run it at the grid, where the grandstand is active.
- Sliders, in two steps:
  1. `VerifyAudio.AudioSettingsSet`: sets 8/3/6/5/4/7 and checks the listener volume, `AudioMix` and `UISfx` values.
  2. Stop and re-enter Play (or load the scene), then run `VerifyAudio.AudioSettingsCheck`. It checks that the values persisted, then resets everything to 10.

**Manual ear checks.** Do one lap per track.

- **AI voices.** They pan as AI cars pass. At most 3 are audible. A voice swap is inaudible, with no click and no pitch jump.
- **Curbs.** They thrum faster with speed.
- **Savanna dirt.** It ticks with grit. The verge is rougher.
- **Mbare.** Kombi horns sound at the rank, and the grandstand roars when you pass it.
- **Victoria Falls.** The falls grow louder toward Rim Road and Falls View.
- **Cape Town.** Waves are audible on the Waterfront and on Chapman's.
- **Pause.** Ambience is ducked 6 dB and engines are silent.

## 8. Known limits and follow-ups

- **Speed.** `car.Speed` is forward speed, so wind under-reads in big drifts. That is acceptable for now; to fix it, expose `Rigidbody.linearVelocity`.
- **No reverb zones yet.** Mbare's market hall and Vic Falls' rainforest could use `AudioReverbZone`s; that is a cheap follow-up.
- **Placements are hard-coded.** If tracks move, either regenerate the coordinates or switch the table to TrackPath (d, side, lateral) resolved at runtime with `PointAt` and `RightAt`.
- **Per-car engine presets.** For a car-specific sound later, move `aiPitchSpread` and burble into `VehicleConfig`. They are not there now so VehicleConfig stays untouched for this task.
