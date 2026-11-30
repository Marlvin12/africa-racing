# Sunscar Run: physics plan PH1 (handling + gauge)

2026-11-29. Written for these owner complaints:

1. "The turning of the car doesn't feel natural."
2. "The odometer [speedometer needle] sometimes goes crazy, just circling around."
3. "Physics is important. Research the repos I gave you, look for others to clone and use, never reinvent the wheel."

The staged code is in `AgentScripts/Staging/Physics/`. It is not in `Assets/` yet.
- `zsh AgentScripts/Staging/Physics/check.sh` runs the headless logic tests and then compiles the game. The logic tests currently give 67/67. The compile uses the patched game, the runtime and `VerifyPhysics.cs`, with both the editor and player defines; both passes are currently OK.
- Tracker rows: AUDIT_TRACKER §1.4 (P001–P007).

---

## 1. Speedometer needle spin (P002): the root cause

**The bug is in `Assets/SunscarRun/Scripts/UI/Polish/CircularGauge.cs:130-135`.** The needle is a spring with ω = 18 rad/s and critical damping. It is stepped with explicit (semi-implicit Euler) integration:

```csharp
float acc = w * w * (target - needleDeg) - 2f * w * needleVel;
needleVel += acc * dt; needleDeg += needleVel * dt;
```

`dt` is `Time.unscaledDeltaTime` (`RaceHUD.cs:887`, passed into `UpdateCluster` and then `gauge.Set` at `RaceHUD.cs:1031`). Nothing clamps it: `Time.maximumDeltaTime` caps only the scaled `deltaTime`.

This integrator has a stability limit. Its eigenvalues stay inside the unit circle only while ω·dt < 2√2 − 2 = 0.83, so **dt must be under 46 ms**. Above that, the error is multiplied by about (ω·dt)² on every frame. I simulated it with the same maths in `Tests/PhysicsLogicTests.cs`, which keeps the old step verbatim as a proof:

| Situation | Old needle |
|---|---|
| 60 fps | fine |
| one 0.5 s hitch while the needle is moving (for example a reset from 150 km/h) | about 4 full turns |
| one 1 s hitch | about 19 turns |
| a sustained 20 fps (Editor, HD scene, shader warm-up, alt-tab, slow rewind scrub) | grows without limit to ±Infinity or NaN, after which the needle is garbage for the rest of the session |

That matches "sometimes goes crazy, just circling around". `Quaternion.Euler` wraps the huge angle, so you see spinning, not a pinned needle.

What I ruled out:
- `SpeedKmh` is `|forward·v|·3.6`, so it is never negative.
- `s01` is clamped.
- The tach arc `rpm01` is clamped.
- Gear changes only punch the gear ring.
- Teleport and rewind make the target jump, and a jump only spins the needle when it coincides with a slow frame, which is exactly when those happen.

**The fix** is `Runtime/GaugeNeedle.cs` plus `patches/CircularGauge.diff`. It keeps the same look (ω 18, critically damped, t90 = 0.22 s at 60 fps):
- an exact closed-form step: e(t) = (e₀ + (v₀ + ωe₀)t)·e^(−ωt), which is stable for any dt;
- dt clamped to 0.1 s;
- the angle clamped to the dial (225° … −45°);
- a NaN or Infinity state or target resets to the target;
- `SnapNeedle(kmh)` for race start and reset;
- the speed digits are NaN-safe.

Tests: 30 gauge checks in the logic tests, from 60 fps down to 5 fps, hitches of 0.1–10 s, a rewind-scrub target flipping every frame, reverse, and NaN/Infinity dt or targets. I also ran a mutant that puts the old integrator back: it fails 14 checks.

---

## 2. Why the turning does not feel natural (P001, P004–P006)

The six VehicleConfig assets all use the same steering numbers: maxSteerLow 30, maxSteerHigh 8, steerHighSpeed 50, exponent 0.8, steerSpeed 4, steerReturnSpeed 6, stabSteer 0.45, stabYawDamp 0.6, sideways stiffness 1.6. Wheelbase is 2.46 m and the measured skidpad grip is 1.27 g (`aiGripG`).

**(a) The steering lock is far beyond the tyres at every speed above ~40 km/h. This is the main cause.**

`CarController.MaxSteerAt` (`CarController.cs:179-180`) is `lerp(30°, 8°, (v/50)^0.8)`. The table compares it with the new grip-limited lock. "g it asks for" is the lateral acceleration a kinematic bicycle model demands from that angle after subtracting a 6° peak slip angle: v²·tan(δ − 6°)/L.

| km/h | Old lock | g it asks for | New lock (grip-limited) | g it asks for |
|---|---|---|---|---|
| 30 | 24.8° | 1.0 | 27.7° | 1.15 |
| 60 | 20.9° | **3.1** | 11.7° | 1.15 |
| 90 | 17.4° | **5.2** | 8.5° | 1.15 |
| 120 | 14.1° | **6.5** | 7.4° | 1.15 |
| 200 | 8.0° | **4.5** | 6.5° | 1.15 |

On the keyboard a key press is a full-lock request (±1). Each tap therefore drives the front tyres deep past their friction peak. Unity's sideways curve has its extremum at 0.2 and its asymptote at 0.5 → 0.75, so past the peak the front grip falls by 25 %. Here is what that does:
- The car first ploughs (understeer).
- The yaw then arrives late and all at once.
- The stabiliser steps in, and the player has no proportional control: the response is the same whether the key is held for 80 ms or 400 ms. A real car, and every good arcade racer, sizes the lock to what the tyres can use.

Existing test evidence: `Verify.LockRadius60` passes at R 17–26 m with 20.9° of lock. Kinematically, 20.9° gives R = 6.4 m, so two thirds of the lock is wasted slip.

**(b) The yaw stabiliser fights the player (P006).** `CarController.cs:233-241` has four problems:
- Once |β| > 6° it applies yaw damping proportional to the whole yaw rate, `−ω·m·0.6`. That damps the turn the player asked for, not just the excess.
- It switches on as a step at 6°, so the counter-steer add jumps from 0 to 9 % of lock.
- It adds counter-steer on top of the player's own opposite lock. That double correction makes the car fishtail back the other way.
- It does not know what yaw the steering requested.

**(c) The keyboard steering slew is in normalised units (P004).**
- 4/s toward and 6/s back means 0.25 s to full lock at every speed. At 120 km/h that is 56°/s at the wheels for an angle that is already 2× too big.
- When reversing direction (from +0.8 to −1), `toCentre` is false, so the whole swing through centre uses the slower apply rate (`CarController.cs:227-230`). Left-right transitions feel sticky.

**(d) There is no return to centre other than input slew.** Unity WheelColliders have no self-aligning torque. Pad and wheel players get no "the car wants to straighten" cue. A faster return rate and the excess-yaw stabiliser partly stand in for it.

**(e) The chase camera's yaw lag adds to the effect (P005).**
- `BuildScene.cs:415-416` sets `LockToTargetWithWorldUp` with a yaw `RotationDamping` of 0.55 s, plus a `RotationComposer` damping of 0.15 s.
- The camera follows the car's heading, not its velocity. On turn-in the car visibly pivots about its centre on screen before the camera follows, so it reads as "rotating on a pin".
- In a slide the camera swings with the nose, not with the direction of travel.

**(f) Smaller items:**
- All six cars share identical handling (P007).
- The front and rear tyre curves are the same, and the front and rear anti-roll bars are equal, so the balance comes only from the CoM (+0.1 m) and 70 % rear drive. This is fine, and it should stay that way until (a) and (b) are fixed.
- The speedometer reads forward speed only, so it drops during big slides. That is fine; real cars read wheel speed.

---

## 3. What to reuse (research)

Licences were checked from each repository's LICENSE file or README, or from the GitHub licence field. Clones are shallow, under `~/Desktop/Code/`, with blobs over 300 KB skipped.

| Source | Licence | Used | What it gives us |
|---|---|---|---|
| **OSDS** (owner's repo, `~/Desktop/Code/osds`), `Source/OSDS/Private/Gameplay/OsdsDriverShaping.cpp`, `Vehicle/OsdsVehicleSim.cpp` | **MIT** | **Ported** to `Runtime/SteeringModel.cs` (C# rewrite, same maths, credited) | See the OSDS list below. |
| **librecorsa** (owner's repo), `docs/physics/README.md`, `DRIVING.md` | **AGPL-3.0** | Facts only, no code | GT3 front peak slip angle 6.1° at 4 kN, GT3 understeer gradient 1.42–1.44°/g, sustained GT3 lateral g 1.7–2.0. These set our default `steerSlipSurplusDeg` 6° and `understeerDegPerG` 1.5. |
| [Randomation Vehicle Physics](https://github.com/JustInvoke/Randomation-Vehicle-Physics) (cloned) | MIT (README "Code is licensed under the MIT License"; GitHub shows no licence field) | Pattern only | `VehicleAssist.ApplySpinAssist`: drift yaw assist drives the yaw rate toward a target (`targetTurnSpeed − ω`) instead of damping it to 0. The same idea as our excess-yaw stabiliser. `SteeringControl.steerCurve`: lock × curve by speed (1 → 0.1 over 30 m/s). |
| [ArcadeCarPhysics](https://github.com/SergeyMakeev/ArcadeCarPhysics) (cloned) | MIT | Numbers cross-check | Steer limit curve 35° at 0 → 5° at 100 km/h. Steer speed and reset speed both fall with speed. This confirms that our 21° at 60 km/h is far outside the arcade norm. |
| [Tork](https://github.com/adrenak/tork) (cloned) | MIT | Numbers cross-check | `MaxSteerAngleVsSpeed`: 35° at 0 → 5° at 250 km/h. |
| [TLabVehiclePhysics](https://github.com/TLabAltoh/TLabVehiclePhysics) (cloned) | MIT | Not adopted | A Pacejka tyre on a custom wheel (replaces WheelCollider). Kept as the option if WheelCollider tuning ever runs out, but it is a full physics rewrite and not minimal-risk. |
| [UDrive](https://github.com/sowa705/UDrive) | LGPL-3.0 | No | Custom raycast wheel; licence not worth the friction. |
| [Unity VehicleTools](https://github.com/Unity-Technologies/VehicleTools) | no licence file | No | Reference only. |
| [Unity WheelCollider tutorial](https://docs.unity3d.com/2022.1/Documentation/Manual/WheelColliderTutorial.html) | docs | Reference | Standard setup, which we already follow. |
| Vehicle Physics Pro CE (Edy), NWH Wheel Controller 3D | Asset Store EULA / paid | No | Not cloned; would replace WheelCollider wholesale. |

From OSDS (MIT, Unreal, calibrated to road tests):
- **The lock limited by lateral g:** `AvailableSteeringRad = SmoothMin(lock, atan(L·a_assist·g/v²) + slipSurplus)`.
- **Front-axle slip** and an opposite-lock range: `RangeTowardRad`, where the allowance is |β_front| + surplus.
- **Unwinding first:** `AdvanceSteering` returns to centre at the return rate, then applies at the apply rate.
- **A key rate that falls with speed:** `KeyRackRateRadPerS`.
- **A faster rate when catching a slide:** 40°/s.
- **The van Zanten ESC reference yaw:** r_ref = v·δ/(L + K·v²), held to 1.1·μg/v, with dead bands of 0.05 rad/s + 15 % and a β limit of 8° → 4°. The stabiliser acts only on oversteer beyond the reference.

The common thread in all of them: limit the lock by grip rather than by a hand-tuned lerp, make the slew rate fall with speed, unwind faster than you apply, let opposite lock follow the slide, and have assists act on the error rather than the signal.

---

## 4. The plan (minimal risk, staged, reversible per car)

Everything sits behind `VehicleConfig.steerModel` (Legacy | GripLimited), and the default is **Legacy**. Integrating the code changes nothing until a car asset is flipped. Rollback is one field per asset.

New tunables, all in VehicleConfig under the "PH1 steering model" header:

| Group | Fields |
|---|---|
| Geometry | `wheelbase` (0 = measured from the colliders) |
| Lock | `steerAssistLateralG` 1.15, `steerSlipSurplusDeg` 6 |
| Keyboard | `keySteerRateLowDeg` / `keySteerRateHighDeg` 90 / 20 °/s, `keyReturnFactor` 1.6, `keyReturnMinDeg` 40 |
| Pad | `padApplyPerS` / `padReturnPerS` 5 / 8 (fractions of the available angle per second) |
| Slides | `catchRateDeg` 60, `countersteerMinBetaDeg` 2 |
| Stabiliser | `understeerDegPerG` 1.5, `stabYawGain` 4, the dead bands, the β limits |

The existing `stabSteer`, `stabSlipDeg` / `stabFullDeg`, `stabMinSpeedKmh` and `handbrakeStabiliserScale` keep their meaning. AssistSettings needs no change: `stability` 0/1/2 already maps to `stabiliserScale`, which scales both the auto counter-steer and the yaw torque. Pro gets neither but keeps the natural opposite-lock range, because that is input shaping, not an assist. AI and tests use the pre-PH1 normalised slew in degrees of the new lock, so `AIDriver`'s `steerDeg / MaxSteerAngle` stays consistent.

| Stage | What | Gate |
|---|---|---|
| **S0** (P002, ~15 min, Unity) | Apply `patches/CircularGauge.diff` and add `Runtime/GaugeNeedle.cs` → `Assets/SunscarRun/Scripts/Vehicles/Physics/` (or `UI/Polish/`). Independent of the rest; ship first. | `VerifyPhysics.GaugeSweep`, `GaugeInRace`; `Verify.Hud` (RpmBarFill / GearText unchanged) |
| **S1** (P001 code, behaviour unchanged) | Apply `patches/VehicleConfig.diff` + `patches/CarController.diff`, add `Runtime/SteeringModel.cs`, copy `VerifyPhysics.cs` to `AgentScripts/`. All assets stay Legacy. | Full Verify regression is identical to before (Launch, Brake100, Slalom, LockRadius60, Skidpad, Race3Laps); 0 console errors |
| **S2** (GT3R only) | `VerifyPhysics.SlipCalib` → set `steerSlipSurplusDeg` to the measured front slip at peak g. Flip **GT3R** to GripLimited. Run `VerifyPhysics.All` Legacy-vs-GripLimited and log both. Tune `steerAssistLateralG` (0.95–1.25) until TurnRadius60 is in 17–26 m and StepSteer passes. Owner drive test on Mbare. | §5 targets; owner says it feels right |
| **S3** (all cars + AI) | Flip the other five assets. `Verify.AICalib` on 3 difficulties, `Race3Laps` on all 4 tracks, `Skidpad` re-measures `aiGripG` (expected unchanged ±0.03). | AI lap times within ±2 % of before, 0 extra resets |
| **S4** (optional) | P005 camera: chase yaw `RotationDamping` 0.55 → 0.30 s in BuildScene + `CameraFeel`, and blend the look target toward the velocity direction when \|β\| > 8° (`ChaseCamFeel`). P007: per-car steering and tyre identity once the base is right. | Owner A/B |

---

## 5. Acceptance tests

**Headless** (`Tests/PhysicsLogicTests.cs`, runs in check.sh): 67 checks.
- **Gauge:** 60/30/20/15/10/5 fps sweeps, hitches of 0.1–10 s mid-move, rewind scrub, reverse, NaN/Infinity, first frame, t90 0.15–0.35 s.
- **Steering model:**
  - the available lock falls monotonically with speed, ~30° at parking, 9–14° at 60 km/h and 6.5–9° at 120 km/h, with the kinematic share equal to assistG;
  - unwinding goes first;
  - keyboard t90 is 0.15–0.40 s at 60/120 km/h, with no overshoot and a return in ≤ 0.25 s;
  - in a tail-out slide the player gets the catch rate, the extended range, and no double counter-steer;
  - with hands off the counter-steer is automatic; a clean corner is untouched; the fade-in has no step;
  - the oversteer measure is 0 in a clean corner and > 0 when spinning;
  - all of it is NaN-safe.

**Play mode** (`VerifyPhysics.cs`, needs the Editor; compile-checked only so far). The before/after numbers have not been measured yet: that is S2's first job.

| Check | Target |
|---|---|
| SlipCalib | reports units and peak (sets the surplus) |
| StepSteer 60 / 120 (keyboard full step) | yaw t90 ≤ 0.45 s / 0.55 s; yaw overshoot ≤ 15 %; \|β\| < 10°; after release yaw < 10 % within 0.8 s; ≤ 1 yaw sign flip |
| TurnRadius 30 / 60 / 120 (full lock) | 30: R ≤ 11 m · 60: R 17–26 m · 120: 0.95–1.95 g (S2: was 1.35, which assumed the 92 km/h skidpad g; with downforce the GT3 R holds 1.78 g at 120 with β 5.7°, and the old 6 s run left the 200 m pad, so fast runs now last 4 s, sampled from 1.5 s); β < 10° |
| SlalomSine (100 km/h, 0.5 Hz key taps) | \|β\| < 8°; hands-off settle ≤ 1.5 s; yaw against a held input ≤ 0.3 s |
| DriftRecover (100 km/h handbrake flick) | β peak ≥ 15°; no spin; hands off < 5° within 2.0 s; opposite lock < 5° within 1.6 s; yaw swing back < 50 % of the peak |
| Robust (S2, 100 km/h) | 0.5 s main-thread hitch mid-corner, manual down/up shift mid-corner, Teleport mid-turn, reverse at full lock, RestorePose 0↔40 m/s: no NaN, no spin, steer 0 after reset, reverse > 5 km/h |
| GaugeSweep (real CircularGauge, 0–300–0 with 0.3/0.6/1.5 s hitches + 20 fps) | needle on the dial, finite, travel ≤ 1.15× the path, jump ≤ 120°/frame, final error < 1° |
| GaugeInRace (HUD gauge; 60 fps and forced 15 fps; accel + shifts, real main-thread hitches of 0.25/0.6/1.2 s, reverse, Teleport at speed, RestorePose 0↔50 m/s every frame) | on the dial every frame; ≤ 1.1 turns in any 1 s window |

Regression: these existing checks must not get worse: Verify Launch, Brake100, Slalom (part A thresholds), LockRadius60, Skidpad, Hud, Race3Laps, AICalib.

---

## 6. Risks

- **The units of WheelHit.sidewaysSlip** (tangent vs radians vs degrees-ish) are not documented precisely. That is why `steerSlipSurplusDeg` is measured by SlipCalib rather than derived from the 0.2 extremum.
- **AI pace may shift slightly** with the new lock, because pure pursuit asks for bigger angles than grip allows anyway. S3 measures this before any asset other than GT3R is flipped.
- **A Verify check that reads the old lock** is `LockRadius60`. It only *reports* `MaxSteerAt(60)` (it will show ~11.7 instead of 20.9); its pass band is radius-based.

---

## 7. Credits (appended to docs/CREDITS.md "Code" section)

OSDS (MIT, © 2026 OSDS contributors): the steering shaping and ESC reference maths in `SteeringModel.cs`. The full notice is in CREDITS.md. librecorsa (AGPL-3.0) was read for published tyre and telemetry facts only; no code was copied. Randomation, ArcadeCarPhysics and Tork (MIT) were read for patterns and numbers; no code was copied.
