# SUNSCAR RUN — Game Design Document & Technical Roadmap (owner-provided, 2026-11-29)

> Source: pasted by the owner. Image links removed. This is the product direction for the
> `africa_racing` Unity project (the game's name is **Sunscar Run**). Track specs and vehicle
> numbers are proposed gameplay values, not real-world data.

| Category | Direction |
|---|---|
| Genre | Arcade racing with simulation-inspired handling |
| Engine | Unity 6 · C# · URP |
| Setting | Africa |
| Initial platform | PC (expansion: WebGL, Android, iOS) |
| Perspective | Third-person, cockpit and hood |
| Initial vehicles | 3–5 |
| Initial circuits | 3 |
| Players | Single-player initially, multiplayer later |
| Visual direction | Stylized realism |

## 1. The three signature circuits (fictional specs)
- **Harare — Mbare Street Circuit** (Zimbabwe · technical urban): 3.8 km, 18 corners, Hard. Narrow market streets, tight hairpins, concrete barriers, kombis, colorful stalls, shortcuts. Signature: Mbare Market Chicane.
- **Victoria Falls — Zambezi Circuit** (high-speed scenic): 5.6 km, 15 corners, Medium. Waterfall mist, bridge crossings, elevation changes, forest roads, cliffside corners. Signature: Zambezi Bridge Straight.
- **Cape Town — Atlantic Circuit** (professional street): 6.2 km, 22 corners, Expert. Coastal highways, mountain switchbacks, waterfront straights, colorful neighborhoods. Signature: Table Mountain Hairpin.

## 2. Core gameplay loop
Earn in-game currency by winning races, beating lap records and completing challenges → buy vehicles, customize cars, unlock events.

| Mode | Description | Priority |
|---|---|---|
| Circuit Race | Six-car, three-lap race | P0 |
| Time Trial | Beat personal and global records | P0 |
| Quick Race | Choose a vehicle and circuit | P0 |
| Drift Challenge | Points for controlled drifting | P1 |
| Elimination | Last place eliminated periodically | P1 |
| Career | African racing championships | P1 |
| Free Roam | Explore cities | P2 |
| Online Racing | Real-time races vs players | P2 |
| Police Pursuit | Escape AI police (fictional events) | P3 |

## 3. Vehicle system
The (green) Porsche 992 GT3 R is the first fully functional vehicle and the benchmark for every later car.

Prefab architecture:
```
Porsche_GT3_R
├── Rigidbody, VehicleController, VehicleAudio, VehicleEffects, CollisionBody
├── Visuals (Body, Interior, Spoiler, Windows, Headlights, BrakeLights)
├── Wheels (FrontLeft, FrontRight, RearLeft, RearRight)
├── WheelColliders (FL, FR, RL, RR)
├── CameraTargets (ChaseCamera, CockpitCamera, HoodCamera)
└── Effects (Exhaust, TireSmoke, SkidMarks)
```
GT3 R tuning prototype (gameplay values): 565 hp, 1250 kg, 452 hp/t, target top speed 300 km/h, arcade grip 85/100.

Physics requirements: acceleration, braking, reverse, automatic + manual transmission, torque curves, speed-sensitive steering, suspension, traction control, ABS, drifting, aero downforce, nitrous boost, surface-dependent tyre friction. Start with Unity's WheelCollider.

## 4. Vehicle roster (design references; real branding needs licenses)
- Class D Street: Golf GTI, Civic Type R, GR Yaris
- Class C Performance: M3, WRX STI, Evo
- Class B Super Street: GT-R, Supra, R8
- Class A Motorsport: Porsche GT3 R, BMW M4 GT3, Ferrari 296 GT3
- Class S Hypercar: Jesko, Chiron, Senna

## 5. Track production pipeline
Build the raceable roads and what the driver sees, not whole cities.
1 Reference · 2 Greyboxing · 3 Driving test (corner speeds, flow) · 4 Road generation with Unity Splines · 5 Environment (modular buildings, markets, vegetation) · 6 Race infrastructure (barriers, checkpoints, pit lane, starting grid) · 7 Lighting (baked, reflections, atmosphere) · 8 Optimization (LODs, batching, occlusion) · 9 Testing (collisions, AI navigation, performance).
Mbare needs a reusable Zimbabwean asset library: kombis, market stalls, corrugated roofs, shops, traffic lights, vending tables, roadside signs, concrete walls, power lines, trees, spectators (reusable for Gweru, Bulawayo, Mutare).

## 6. UI / screens
Main menu (Play, Career, Garage, Leaderboards, Settings) · Garage (selection, paint, wheels, upgrades, stats) · Circuit select (preview, difficulty, weather, laps, records) · Racing HUD (speedometer, gear, RPM, position, lap, minimap, boost, timer).

## 7. Tech stack
Unity 6 LTS, C#, URP, WheelCollider, Cinemachine, Input System (keyboard/controller/touch), Unity Splines (roads + AI racing lines), ProBuilder (greybox), Shader Graph, glTFast, Addressables, Blender, FMOD or Unity Audio, Git + LFS, Unity Multiplayer Services (later).

## 8. Folder architecture
```
Assets/SunscarRun/
  Art/{Vehicles,Buildings,Roads,Vegetation,Props}  Audio/{Engines,Music,Environment}
  Materials/  Prefabs/{Vehicles,Environment,Gameplay}
  Scenes/{Bootstrap,MainMenu,Garage,TestTrack,Harare_Mbare,VictoriaFalls,CapeTown}.unity
  Scripts/{Core,Vehicles,Physics,Racing,AI,Cameras,Economy,Networking,UI}
  ScriptableObjects/  Shaders/  Tests/  Settings/
```

## 9. Core scripts
VehicleController, VehicleConfig (SO), PlayerInput, AIDriver, RacingLine, RaceManager, CheckpointSystem, LapTracker, PositionTracker, CameraController, NitroSystem, GarageManager, SaveManager, AudioController, TrackConfig (SO). Use ScriptableObjects so adding a car needs no gameplay code changes.

## 10. AI opponents
Configurable aggression, braking skill, reaction time, cornering, overtaking, error probability. First AI: follow spline racing line, compute corner entry speeds, brake before sharp turns, avoid nearby cars, overtake, recover after leaving track, respect checkpoints/boundaries. Difficulty changes skill, not engine power.

## 11. Environment
One lighting condition per circuit first (golden hour, night, rain, waterfall mist later). Weather later affects grip/braking/visibility. Audio: RPM layers, turbo, shifts, tyre squeal, wind, collisions, backfires, city ambience.

## 12. Career & economy
"African Racing Championship": Mbare Underground (Harare, street) → Zambezi Grand Prix (Victoria Falls) → Atlantic Championship (Cape Town) → future Nairobi, Lagos, Grand Championship. Unlock via reputation and achievements. Customization: paint, liveries, rims, spoilers, exhausts, suspension, performance. No pay-to-win.

## 13. Six-month roadmap (estimate)
M1 driving prototype (Porsche, physics, cameras, test track, controls) · M2 race systems (AI, laps, checkpoints, timers, positions) · M3 Harare Mbare circuit · M4 garage & progression (selection, customization, saving, menus, audio) · M5 Victoria Falls + Cape Town initial · M6 public alpha. Part-time: prioritize a polished Mbare demo.

## 14. Performance targets
60 FPS desktop / 30 low-end · 6 cars · 3–4 vehicle LODs · hero car 50–100k tris, distant 5–15k · textures 1–2K (hero up to 4K) · track load < 15 s. The detailed Porsche needs profiling/optimization before 6 copies race.

## 15. Sprint 01 checklist (14 days)
Create URP project + Git · Install Input System, Cinemachine, glTFast · Import green Porsche · Verify scale/materials/orientation · Configure four wheel meshes · Rigidbody + collision · WheelColliders · Accel/brake/steer · Tune suspension + tyre friction · Chase, hood and cockpit cameras · Simple test circuit · Checkpoints + lap timing · One AI opponent · Build and playtest first executable.

## 16. MVP
One excellent Mbare circuit · three playable vehicles · five AI opponents · three camera views · circuit racing + time trials · functional garage · satisfying physics and sound · reliable performance and saved lap records. No multiplayer, open world, police or complex economy yet.

## 17. Vision
A recognizable African racing franchise. Biggest risk is scope creep. **First milestone: one car, one circuit, five opponents, with driving good enough that someone voluntarily plays ten consecutive races.**
