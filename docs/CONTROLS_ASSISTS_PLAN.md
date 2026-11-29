# D6 controls and assists: Input Actions, remapping, steering curve, rumble, assist presets, braking line

This is prep for a builder agent. None of it has run in Unity yet. Everything is staged in `AgentScripts/Staging/Controls/`. The staged code compiles against the current game scripts, with and without the D4/D5 Feel patches (§9).

Sources:
- RESEARCH_RACING_POLISH: #5 and #6, quick wins 4, 5 and 8, §3.7 (accessibility and wheels) and §7.
- UI_POLISH_PLAN: §4.12 Settings, the §1 test contract and the KeyHintBar glyph swap.
- FEEL_GHOST_PLAN: §3.3 bindings, rewind and ghost.
- Every input read under `Assets/SunscarRun/Scripts/**`.
- The Input System 1.20.1 package source in `Library/PackageCache/com.unity.inputsystem@2436e68c60c4`.

## 1. Files

| Staged file | Goes to | What it is |
|---|---|---|
| `Runtime/SunscarControls.inputactions` | `Assets/SunscarRun/Resources/Input/SunscarControls.inputactions` | The InputActionAsset, as JSON. It has two maps: Driving (15 actions) and UI (14 actions). It has three control schemes: Keyboard, Gamepad and Wheel (`<Joystick>`). 76 bindings. |
| `Runtime/SunscarControlsJson.cs` | `Assets/SunscarRun/Scripts/Input/` | The same JSON as a C# string, generated from the asset. It is used only if the Resources asset is missing, so a forgotten import still gives working controls. |
| `Runtime/SunscarInput.cs` | same | The input wrapper. It owns the asset and caches every action. It handles persistence (`sunscar.bindings`), interactive rebinding with conflict swap, pedal ranges, the last-used pad, `ReadMenu` for MainMenu and `TryHint` for KeyHintBar. It also contains the hidden `SunscarInputRunner`. |
| `Runtime/ControlSettings.cs` | same | Settings → CONTROLS preferences (`sunscar.controls.*`): deadzone, curve, keyboard steer speed, rumble, and hold or toggle for boost and handbrake. It also holds the `SteerCurve` function and the Input System deadzone override. |
| `Runtime/AssistSettings.cs` | same | Settings → ASSISTS (`sunscar.settings.*`). It has the Beginner, Standard and Pro presets plus Custom, `ApplyToCar`, and the line mode and colour-safe flag. |
| `Runtime/DriverInput.cs` | same | The player car's input component. It reads the Driving map and applies the steering curve, the input rates, the smart-steering and braking assists, and hold or toggle. |
| `Runtime/SpeedProfile.cs` | same | The reference speed along the RacingLine: corner limits plus a braking envelope, worked out like AIDriver. It is shared by the line and the braking assist. |
| `Runtime/BrakingLine.cs` | same | One ribbon mesh about 150 m ahead, coloured by the required deceleration and rebuilt at 10 Hz. |
| `Runtime/RumbleFeedback.cs` | same | Rumble through `Gamepad.SetMotorSpeeds` from kerbs, ABS, the limiter, slip and impacts. It stops on pause, unload and disconnect. |
| `Runtime/LookBackView.cs` | same | While LookBack is held, the Main Camera looks behind the car. It runs after the CinemachineBrain. |
| `Runtime/RaceControls.cs` | same | `Attach(manager, car)`, called once from `RaceManager.Start`. It adds DriverInput, the rumble, the line and the look-back, and applies the assists. |
| `patches/*.diff` (6) | the game scripts | CarController, NitroSystem, CameraController, RaceManager, MainMenu and KeyHintBar. See §4. |
| `patches/feel/*.diff` (2) | `Scripts/Rewind/RewindSystem.cs`, `Scripts/Ghost/GhostPlayer.cs` | Rewind and Ghost read actions. Apply these only once D5 is integrated. |
| `VerifyControls.cs` | `AgentScripts/VerifyControls.cs` | The play-mode acceptance checks (§7). |
| `make_actions.py` | stays | Writes the asset and the fallback. `--from-asset F` regenerates only the `.cs` from an asset edited in Unity. |
| `check.sh`, `refs.rsp`, `src.rsp` | stay | The compile check (§9). It is not game code. |

No scene rebuild and no BuildScene edit are needed: `RaceControls.Attach` adds everything at runtime.

## 2. The action maps (defaults)

| Driving action | Type | Keyboard | Pad (Xbox / PS) | Wheel (`<Joystick>`) |
|---|---|---|---|---|
| Throttle | Value | W, ↑ | RT / R2 | unbound slot (rebind + pedal range) |
| Brake | Value | S, ↓ | LT / L2 | unbound slot |
| Steer | Value | A/D and ←/→ (two 1DAxis composites) | left stick x | `stick/x` |
| Handbrake | Button | Space | A / Cross | slot |
| Nitro | Button | Left Shift | X / Square | slot |
| ShiftUp / ShiftDown | Button | E / Q | RB / LB | slots (paddles) |
| ToggleAuto | Button | M | D-pad right | — |
| Camera | Button | C | View / Share | — |
| Reset | Button | F | Y / Triangle | — |
| Rewind | Button | Backspace (hold) | B / Circle (hold) | — |
| Ghost | Button | G | D-pad left | — |
| Pause | Button | Esc | Menu / Options | — |
| Restart | Button | R | (pad Start when finished: RaceManager logic, as before) | — |
| LookBack | Button | B (hold) | right-stick click | — |

UI map:
- Up, Down, Left and Right: arrows, A/D, the D-pad and the left-stick directions.
- UpAlt and DownAlt: W and S. They navigate everywhere except the Garage, where W revs the engine.
- Submit: Enter, Numpad Enter, Space and South. Menu: pad Start.
- Cancel: Esc, Backspace and East.
- TabLeft and TabRight: Q / E and LB / RB.
- View: C and North. Rev: W and RT. Quit: Q.

These are the bindings every reader uses today (FEEL_GHOST_PLAN §3.3), plus two new ones: ToggleAuto on the D-pad right and LookBack on B or the right-stick click. Neither collides in a race: the D-pad up and down are read only while paused, and the D-pad left is the ghost.

KeyHintBar's own table has three slips: pad Nitro = A, pad Handbrake = X and keyboard Reset = R. `TryHint` derives every hint from the real bindings, which fixes them.

**Open choice:** RESEARCH quick win 7 proposes Backspace for "restart while paused". Backspace is now Rewind in a race and Cancel in menus. Keep Restart on R / Start.

## 3. Design

### 3.1 Input path

`SunscarInput.Ensure()` loads `Resources/Input/SunscarControls` and clones it with `Object.Instantiate`, so overrides never touch the imported asset. If the asset is missing it falls back to `InputActionAsset.FromJson(SunscarControlsJson.Json)`. It then applies the saved overrides and enables both maps.

The project-wide `InputSystem_Actions` (template) and the `InputSystemUIInputModule` defaults are left alone. Mouse hover and click still go through the UI module.

`DriverInput` (`DefaultExecutionOrder(-50)`, so it runs before CarController's Update) reads the actions each frame. It does the following:

- **Throttle and Brake.** They are read separately. CarController still combines them as `throttle − brake`.
- **Steer source.** The steer source comes from `Steer.activeControl.device`. When the stick is released, the last source is kept, so centring uses that device's rate.
- **Pad.** The raw value goes through `ControlSettings.SteerCurve(x, deadzone, saturation 0.97, exponent)`.
- **Keyboard and wheel.** These are not curved: the keyboard gives ±1, and the wheel is linear 1:1.
- **Rates.** CarController's slew becomes:
  - keyboard: `steerSpeed` / `steerReturnSpeed` × KEYBOARD STEER SPEED (0.5–1.5);
  - pad: 12 /s;
  - wheel: 40 /s.
- **Speed-sensitive lock.** It stays only in `CarController.MaxSteerAt`. DriverInput never scales by speed, so it is not applied twice.
- **Input System stick deadzone.** The stock deadzone (axisDeadzone 0.125 / 0.925) would stack with the player's. `ControlSettings.ApplySystemDeadzone()` lowers the runtime `InputSystem.settings` to 0.02 / 0.98, so the DEADZONE slider (default 0.08) is the one that matters. It never writes into a saved InputSettings asset; the project has none.
- **Hold or toggle.**
  - Boost toggle: a tap latches it. The latch lets go on the next tap, when the tank is empty, or 0.25 s after a press that never started a boost.
  - Handbrake toggle: a tap latches it. The latch lets go on the next tap, or below 8 km/h with throttle, so it never holds the car at a standstill.
- **Shifting.** ShiftUp, ShiftDown and ToggleAuto edges are counted in Update. CarController consumes them in its own Update, as before.
- **External input.** `useExternalInput` returns before any of this runs. AI, Verify and future network input are unchanged, and DriverInput is added only the first time a non-external read happens (lazy `CarController.Driver`).

### 3.2 Rebinding and persistence

`SunscarInput.Rows` lists 14 remappable rows. `StartRebind(row, slot)` waits until every key and button is released, so the SUBMIT press is not captured. It then:

1. disables the asset (rebinding needs disabled actions, and this also mutes the menus);
2. runs `PerformInteractiveRebinding(bindingIndex)` with these options:
   - `WithControlsHavingToMatchPath(<Keyboard>|<Gamepad>|<Joystick>)`;
   - mouse and `anyKey` excluded;
   - cancel through Esc on the keyboard slot, or Start on the pad and wheel slots;
   - `OnMatchWaitForAnother(0.1)`;
   - `WithExpectedControlType("Axis")` for wheel pedals;
3. on completion, gives any Driving action in the same slot that already used the new control the old one (a swap; `LastRebindNote` = "SWAPPED WITH SHIFTDOWN");
4. re-enables the asset;
5. saves with `SaveBindingOverridesAsJson` to PlayerPrefs `sunscar.bindings`.

`ResetBindings()` removes every override and the key.

`SetPedalRange(action, ZeroToOne | MinusOneToOne | Inverted)` stores an override processor on the Wheel binding (`normalize(min=1,max=-1)` and so on). It is saved with the bindings.

### 3.3 Assists (AssistSettings)

| Toggle | Drives | Beginner | Standard (= the pre-D6 car) | Pro |
|---|---|---|---|---|
| ABS (`sunscar.settings.abs`, the existing key) | `CarController.abs` | on | on | off |
| TCS (`tcs`) | new `CarController.tractionControl`, AND-ed with `VehicleConfig.tcs` | on | on | off |
| Stability 0/1/2 (`stability`) | new `CarController.stabiliserScale` 0 / 0.5 / 1. This scales the existing counter-steer and yaw damping. | full | full | off |
| Gearbox (`auto`, the existing key) | `Drivetrain.Automatic` | auto | auto | manual |
| Steering assist 0/1/2 (`steerAssist`) | DriverInput smart steering, with strength 0 / 0.5 / 1. If the position predicted 0.6 s ahead is within 1.5 m of `RacingLine.HalfWidthAt`, it adds up to 0.25 × strength of steer back toward the centre. | high | off | off |
| Braking assist (`brakeAssist`) | DriverInput. Above the SpeedProfile target × 1.08 it applies up to 0.7 brake and cuts the throttle. | on | off | off |
| Racing line (`line`) | BrakingLine Off / Braking only / Full | full | off | off |
| Line colours (`lineSafe`) | standard, or colour-safe | — | — | — |

- **Custom.** `Preset` returns Custom when the toggles match none of the presets.
- **When values apply.** `ApplyToCar` applies only keys the player has stored, as `GameSettings.ApplyAssists` did. A test machine with no prefs therefore drives the exact pre-D6 car.
- **Why the new fields are per car.** ScriptableObject flags (`VehicleConfig.tcs` / `.stabiliser`) are shared with the AI cars, so they are never written. The two new CarController fields are per car instead.

### 3.4 Braking line

**Speed profile.** `SpeedProfile` builds the profile once per track:
- the corner limit `v_c = RacingLine.MaxSpeedAt(d, aiGripG × 0.92, topSpeed)`;
- a braking envelope at 8.5 m/s², run backwards twice round the loop. The car manages about 11 m/s² at full brake.

**Colour.** `BrakingLine` places one section every 2 m, from 4 m to 150 m ahead (74 sections). Each section's colour is set by `RequiredDecel(x)`: the maximum over the next 200 m of `(v² − v_c(y)²) / 2(y − x)` at the car's current speed, divided by 8.5. The bands are:
- green up to 0.3;
- green to yellow up to 0.65;
- red at 1.0.

So the hairpin's braking zone turns red as you arrive fast, and the ribbon stays green when you are slow.

**Mesh and cost.**
- One MeshRenderer and one material, with vertex colours: one batch.
- Geometry and colours are rebuilt at 10 Hz into preallocated arrays.
- Ground heights for the whole loop are raycast once at Start (cars and triggers are ignored).
- The material is the SkidmarkManager's (vertex-coloured, alpha-blended, already in the build). If that is missing it falls back to a runtime URP Particles/Unlit material.
- The ribbon fades in over 8 m and out over 25 m.

**Modes and the colour-safe option.**
- Braking only hides the green parts.
- Colour-safe uses Okabe–Ito blue → yellow → vermillion. The ribbon also widens up to 1.5× with severity, so the cue does not rely on hue alone.
- The line is hidden outside Countdown and Running. While paused or rewinding (timeScale 0) it keeps the last mesh.

### 3.5 Rumble

**Motors.**
- Low motor:
  - kerb (any wheel on a collider named `*Curb*` above 20 km/h): 0.35;
  - ABS: a 14 Hz pulse of 0.22;
  - limiter: 0.10;
  - impacts: half the impact envelope.
- High motor:
  - tyre slip past TyreFX's thresholds: up to 0.30;
  - impacts: `ImpactFX.LastNormalSpeed × 0.05`, with 0.25 s decay.

Both motors are multiplied by RUMBLE (0–10, default 8).

**Sending.** A value is sent only when it changes by more than 0.02. The target is the pad that drove last (`SunscarInput.RumbleTarget`).

**Stopping.** It sends 0 / 0:
- while paused, counting down, finished or at timeScale 0 (rewind);
- when the window loses focus;
- on pause.

`ResetHaptics` runs on disable and destroy, which covers a scene unload. A pad that disconnects is forgotten (`InputSystem.onDeviceChange`).

### 3.6 Look-back and wheels

**Look-back.** While LookBack is held, `LookBackView` (order 1000, after the CinemachineBrain, which has no execution order) sets the Main Camera 5.5 m ahead and 1.9 m up, facing back, with FOV 62. The vcams keep updating, so the view snaps straight back on release. The Feel speed blur may smear for one frame on the cut; accept that or gate `SpeedBlurVolume` on `LookBackView.Active`.

**Wheels.** Generic HID wheels show up as `Joystick`, and steering is bound to `<Joystick>/stick/x` (linear). Pedals and paddles vary by vendor, so they are unbound slots that the player fills by rebinding. PEDAL RANGE then fixes the direction.

Force feedback is out of scope (RESEARCH §7).

## 4. Exact edits to existing scripts

Apply these from the project root with `patch -p1 < AgentScripts/Staging/Controls/patches/<X>.diff`. They apply on either side of the Feel patches: `check.sh` tests Feel then D6, and D6 then Feel was tested by hand.

The UI owner is editing **MainMenu** and **KeyHintBar** right now. If those diffs no longer apply, make the edits by hand; the anchors are given below.

| File | Edit |
|---|---|
| `CarController.cs` (+28 / −36) | **(a)** Drop `using UnityEngine.InputSystem`. **(b)** Add `public bool tractionControl = true;` and `[Range(0,1)] public float stabiliserScale = 1f;` after `public bool abs = true;`. **(c)** Add a lazy `public DriverInput Driver` property after `int pendingShift;`. **(d)** In `ReadInput`, after the external-input return, replace the Keyboard/Gamepad block with `var d = Driver; throttle = d.Throttle - d.Brake; steerIn = d.Steer; handbrake = d.Handbrake;`. **(e)** Steering slew: `rateIn/rateOut` default to `steerSpeed / cfg.steerReturnSpeed`, and `driver.SteerRates(ref …)` runs when not external. **(f)** Stabiliser: `cfg.stabiliser && stabiliserScale > 0f && …`, with `scale *= stabiliserScale`. **(g)** TCS: `cfg.tcs && tractionControl && hit && …`. **(h)** `ReadShiftInput`: `pendingShift += d.ConsumeShift(); if (d.ConsumeToggleAuto()) Automatic = !Automatic;`. When input is external it drains the edges. |
| `NitroSystem.cs` | `ReadInput` returns `car.Driver.Nitro` after the external check. Drop the InputSystem using. |
| `CameraController.cs` | `Update`: `SunscarInput.Ensure(); if (SunscarInput.Camera.WasPressedThisFrame()) Next();`. |
| `RaceManager.cs` | **(a)** In `Start`, `GameSettings.ApplyAssists(car);` becomes `RaceControls.Attach(this, car);`, which is a superset. **(b)** In `Update`, the Keyboard/Gamepad reads become actions: Submit, Restart, Pause, Reset and Quit, with pause navigation on Up/UpAlt/Down/DownAlt. Pad Start keeps its two meanings through `SunscarInput.PressedByGamepad(Pause)`: restart when finished, otherwise pause. |
| `MainMenu.cs` | In `Update`, the 25-line kb/gp block becomes `var mf = SunscarInput.ReadMenu(garage);` plus one line unpacking it into the same locals (`dy, dx, submit, back, tabL, tabR, viewKey, revHeld`). Everything below is unchanged, so MenuFlow is unaffected: it drives `Navigate`/`Submit`/`Back` directly. |
| `KeyHintBar.cs` | **(a)** In `OnFamily`, after `var g = Map[it.act];`, if `SunscarInput.TryHint(it.act, f, out key, out file)` returns true, override `g.key` and that family's file. **(b)** In `OnEnable`/`OnDisable`, subscribe to `SunscarInput.BindingsChanged`, so the glyphs follow a rebind. `UIInputMode.Poll` stays as is: it is the UI's family detector. |
| `RewindSystem.cs` (D5) | `bool down = SunscarInput.Rewind.IsPressed();` |
| `GhostPlayer.cs` (D5) | `SunscarInput.Ghost.WasPressedThisFrame()` replaces the G / D-pad-left read. |

After these edits, `Keyboard.current` and `Gamepad.current` appear under `Scripts/` only in `SunscarInput.cs` (`AnythingHeld`, `RumbleTarget`) and in the UI-owned `KeyHintBar` (UIInputMode) and `GarageStage` (orbit mouse). `check.sh` fails if any other file still has them.

## 5. Settings tabs (for the UI owner)

Keep the tab names (AUDIO · DISPLAY · **CONTROLS** · **ASSISTS** · CREDITS) and the existing `Slider` / `Choice` row builders in `MainMenu.BuildSettings`. Replace the tab 2 and tab 3 rows with the code below. Every value applies and saves immediately (§4.12).

```csharp
// ---- CONTROLS (tab 2) ----
foreach (var rr in SunscarInput.Rows)
{
    var row = rr;   // value "W  ·  RT"; SUBMIT rebinds the slot of the last-used family (keyboard or pad); Esc / Start cancels
    Choice(2, row.label, row.desc, () => SunscarInput.Rebinding ? "PRESS A KEY…" : SunscarInput.RowText(row), null, false,
           () => SunscarInput.StartRebind(row, SunscarInput.SlotFor(UIInputMode.Current), ok => { UISfx.Play(ok ? UISfx.Cue.Confirm : UISfx.Cue.Back); Refresh(); }));
}
Slider(2, "STEER DEADZONE", "Pad stick: how far it moves before the car steers.", () => ControlSettings.DeadzoneStep, v => ControlSettings.DeadzoneStep = v);
Slider(2, "STEER CURVE", "Pad stick: left is linear, right is gentler near the centre.", () => ControlSettings.CurveStep, v => ControlSettings.CurveStep = v);
Slider(2, "KEYBOARD STEER SPEED", "How fast keys turn the wheel and let it return.", () => ControlSettings.KeyboardSteerStep, v => ControlSettings.KeyboardSteerStep = v);
Slider(2, "RUMBLE", "Controller vibration on kerbs, ABS, slides and impacts.", () => ControlSettings.RumbleStep, v => ControlSettings.RumbleStep = v);
Choice(2, "BOOST MODE", "Hold the button, or tap to switch boost on and off.", () => ControlSettings.NitroToggle ? "‹  TOGGLE  ›" : "‹  HOLD  ›", d => ControlSettings.NitroToggle = !ControlSettings.NitroToggle);
Choice(2, "HANDBRAKE MODE", "Hold the button, or tap to lock and tap again to release.", () => ControlSettings.HandbrakeToggle ? "‹  TOGGLE  ›" : "‹  HOLD  ›", d => ControlSettings.HandbrakeToggle = !ControlSettings.HandbrakeToggle);
if (SunscarInput.WheelConnected)   // WHEEL rows: rebind on the Wheel slot, then pick the pedal range
{
    foreach (var rr in SunscarInput.Rows) if (rr.wheel) { var row = rr;
        Choice(2, "WHEEL: " + row.label, "Press SUBMIT, then move the wheel / pedal / paddle.", () => SunscarInput.BindingText(row, SunscarInput.Slot.Wheel), null, false,
               () => SunscarInput.StartRebind(row, SunscarInput.Slot.Wheel, ok => Refresh())); }
    Choice(2, "THROTTLE PEDAL RANGE", "Flip this if the car accelerates with the pedal up.", () => SunscarInput.GetPedalRange(SunscarInput.Throttle).ToString().ToUpperInvariant(),
           d => SunscarInput.SetPedalRange(SunscarInput.Throttle, (SunscarInput.PedalRange)(((int)SunscarInput.GetPedalRange(SunscarInput.Throttle) + d + 3) % 3)));
    // same row for BRAKE PEDAL RANGE with SunscarInput.Brake
}
Choice(2, "RESET CONTROLS", "Default keys, buttons and control settings.", () => "›", null, false, () => { SunscarInput.ResetBindings(); ControlSettings.ResetDefaults(); Refresh(); });

// ---- ASSISTS (tab 3) ----
Choice(3, "PRESET", "Beginner: every aid and the full line. Pro: none.", () => "‹  " + AssistSettings.PresetNames[(int)AssistSettings.Preset] + "  ›", d => AssistSettings.StepPreset(d));
Choice(3, "ABS", "Anti-lock brakes: keep steering under heavy braking.", () => AssistSettings.Abs ? "ON" : "OFF", d => AssistSettings.Abs = !AssistSettings.Abs);
Choice(3, "TRACTION CONTROL", "Cuts wheelspin on throttle.", () => AssistSettings.Tcs ? "ON" : "OFF", d => AssistSettings.Tcs = !AssistSettings.Tcs);
Choice(3, "STABILITY", "Counter-steer and yaw damping that catch a slide.", () => "‹  " + AssistSettings.LevelNames[AssistSettings.Stability] + "  ›", d => AssistSettings.Stability = (AssistSettings.Stability + d + 3) % 3);
Choice(3, "STEERING ASSIST", "Nudges the car away from the edge of the road.", () => "‹  " + AssistSettings.LevelNames[AssistSettings.SteeringAssist] + "  ›", d => AssistSettings.SteeringAssist = (AssistSettings.SteeringAssist + d + 3) % 3);
Choice(3, "BRAKING ASSIST", "Brakes for you when you arrive at a corner too fast.", () => AssistSettings.BrakingAssist ? "ON" : "OFF", d => AssistSettings.BrakingAssist = !AssistSettings.BrakingAssist);
Choice(3, "GEARBOX", "Automatic, or manual with Q / E (M toggles in a race).", () => AssistSettings.AutoGearbox ? "‹  AUTO  ›" : "‹  MANUAL  ›", d => AssistSettings.AutoGearbox = !AssistSettings.AutoGearbox);
Choice(3, "RACING LINE", "Green: go. Yellow: lift. Red: brake.", () => "‹  " + AssistSettings.LineNames[(int)AssistSettings.Line] + "  ›", d => AssistSettings.Line = (LineMode)(((int)AssistSettings.Line + d + 3) % 3));
Choice(3, "LINE COLOURS", "Colour-safe: blue, yellow, orange, and a wider red zone.", () => AssistSettings.LineColourSafe ? "‹  COLOUR-SAFE  ›" : "‹  STANDARD  ›", d => AssistSettings.LineColourSafe = !AssistSettings.LineColourSafe);
```

- **Value text in the rows.** Most row labels already exist (ABS, GEARBOX, TRACTION CONTROL, RACING LINE). The new rows return value text in the same `‹  X  ›` style.
- **Old ABS and GEARBOX rows.** They wrote `GameSettings.Abs` / `.AutoGearbox` to the same keys, so moving them to `AssistSettings` changes no saved data.
- **Height.** The CONTROLS tab now has about 21 rows (14 binds + 7). At 76 px per row the list must scroll: keep the focused row in view with `offset = max(0, idx − 8) × 76`, or split the binds onto a "BINDINGS ›" sub-page.
- **Rebind hint.** During a rebind, show `KeyHintBar` with `(Act.Back, "CANCEL")`. KeyHintBar takes its glyphs from the bindings, so the race hints are right after the §4 KeyHintBar edit.

## 6. Integration steps (builder; the Editor is yours)

1. **Import the asset.** Copy `Runtime/SunscarControls.inputactions` to `Assets/SunscarRun/Resources/Input/`. Leave "Generate C# class" off.
2. **Copy the scripts.** Copy the other `Runtime/*.cs` files to `Assets/SunscarRun/Scripts/Input/`.
3. **Patch the game scripts.** Apply the six `patches/*.diff`, and `patches/feel/*.diff` if D5 is in. If MainMenu or KeyHintBar has drifted, hand-edit them using §4.
4. **Rebuild the menu rows.** Make the Settings rows in §5 (UI owner).
5. **Install the checks.** Copy `VerifyControls.cs` to `AgentScripts/` and run §7.
6. **Run the regression set.** Run `Race3Laps` (4 tracks), `MenuFlow`, `TimeTrial`, `Cameras`, `CameraPersist`, `Hud`, `HudGC`, `PerfRace`, `Nitro`, `Skids` and `Brake100`. `Hud` also covers the `externalShift` gearbox path. If D4/D5 is in, also run `VerifyFeel.Rewind`.

If you later edit the asset in Unity, run `python3 -I AgentScripts/Staging/Controls/make_actions.py --from-asset Assets/SunscarRun/Resources/Input/SunscarControls.inputactions` and copy the regenerated `SunscarControlsJson.cs`.

## 7. Acceptance checks (`VerifyControls`, Play mode)

**How the input is simulated.** Every check uses virtual devices: `InputSystem.AddDevice<Keyboard/Gamepad/Joystick>`. It queues `InputSystem.QueueStateEvent(kb, new KeyboardState(key))`, or `StateEvent.From` plus `WriteValueIntoEvent` for pad and stick controls, and then calls `InputSystem.Update()`. This is the InputTestFixture method, without the fixture. During a check the input routing is switched to `IgnoreFocus` / `AllDeviceInputAlwaysGoesToGameView` and restored afterwards, because an agent-driven Editor is rarely focused.

| Entry | Pass when |
|---|---|
| `InputMap()` (any race scene) | Every Driving action has a keyboard binding and a pad binding; Restart is exempt on the pad, because pad Start restarts once finished. **Every** non-empty keyboard, pad and wheel binding of both maps fires its action from a virtual device: more than 40 bindings, with composite parts giving the right sign and stick directions written through the stick. The hint glyphs follow the bindings: pad Nitro = `xbox/xbox_button_x`, keyboard Reset = `F`, PS Handbrake = cross. No file under `Assets/SunscarRun/Scripts` except SunscarInput, KeyHintBar and GarageStage contains `Keyboard.current` or `Gamepad.current`. |
| `RebindPersist()` | **Override persistence.** ShiftUp → T is saved to `sunscar.bindings`. After `ReloadForTests()`, which rebuilds the asset from Resources and PlayerPrefs like a restart, the binding is still `<Keyboard>/t`, T fires ShiftUp and E does not. **Interactive rebind.** A rebind of SHIFT UP to Q swaps SHIFT DOWN to E. **Pedal range.** Inverted survives a reload. **Reset.** RESET BINDINGS restores `<Keyboard>/e` and deletes the key. The player's own bindings are restored at the end. |
| `SteerCurve()` | Pad stick x = 0.5, with deadzone 0, saturation 1 and exponent 1.4, gives `SteerInput` 0.5^1.4 = **0.379 ± 0.02**, and the source is Gamepad. This proves the curve runs once and the speed lock is not applied twice. A stick at 0.06 with deadzone 0.08 gives 0. Keyboard D gives 1, with source Keyboard. `externalSteer = −1` still steers, so there is no AI or test regression. |
| `AssistPresets()` | After `ApplyPreset(p)` for Beginner, Standard and Pro, `Preset == p`. RaceControls' change hook puts `abs`, `tractionControl`, `stabiliserScale` and `Drivetrain.Automatic` on the car with the expected values, and the line and steering flags match. One toggle off a preset reads Custom. Beginner smart steering at 60 km/h, 0.4 m inside the right edge and heading 12° into it, gives `AssistSteer < −0.05`. All keys are cleared at the end. |
| `BrakingLine("MbareStreet")` | With RACING LINE = FULL there is exactly one BrakingLine: 1 MeshRenderer, 1 material, 1 sub-mesh, 2 vertices per section, visible. At the tightest corner (the hairpin), 120 m before the apex at 160 km/h, more than 5 % of the sections are red and the apex section has R > G. At 30 km/h `MaxSeverity` ≤ 0.3, which is all green. Colour-safe changes the apex colour. OFF hides the line. In the Editor, `UnityStats.batches` on − off ≤ 2. |
| `Rumble("SavannaCircuit")` | A virtual pad is the target. The car rolls with its left wheels on the 1.4 m curb at about 54 km/h, which gives `OnCurb`, `LastLow > 0` and at least one non-zero `SetMotorSpeeds`. Pausing gives 0 / 0 within 2 frames. RUMBLE 0 gives 0 / 0. Removing the pad clears the target. |
| `HoldToggle()` | Hold mode follows Left Shift. Toggle mode latches on one tap and releases on the next. |

These checks cover the research #5 and #6 acceptance items: a binding per device, the JSON round trip, the 0.38 steer value, external steer, the grep check, rumble at 0 on pause and unload, presets, toggles that persist, and line batches ≤ 2.

Two #6 items are not covered:
- **The wall-contact comparison.** Beginner with ±0.4 steering noise should give ≤ 1 wall contact; Pro should give ≥ 3. Build it on `Verify.Race3Laps`'s autopilot with noise on `externalSteer` and the smart-steering correction added by hand, because external input skips DriverInput by design.
- **The Time Trial record storing the assist preset.** This needs a SaveData field in `RaceRecords` (follow-up).

## 8. Tuning notes

| Symptom | Change |
|---|---|
| Pad steering feels twitchy | Raise STEER CURVE, or lower `analogSteerRate` to 9. |
| Pad steering feels laggy | Raise `analogSteerRate` to 16. |
| Smart steering fights deliberate kerb use | Lower `smartMargin` to 1.0, or `smartMaxSteer` to 0.18. |
| The line goes red too early | Raise `profileDecel` to 9.5. |
| The line goes red too late | Lower `profileGripScale` to 0.88. |
| ABS rumble is too busy | Set `absHz` to 10. |
| Kerbs are too strong on Mbare | Lower `curbLow` to 0.25. |

## 9. Compile check (done; re-run before integrating)

`zsh AgentScripts/Staging/Controls/check.sh` uses the same method as Staging/Feel and Staging/Audio:

1. It regenerates `SunscarControlsJson.cs` from the asset.
2. It copies every `Assets/SunscarRun` script to `$CONTROLS_TMP`.
3. It applies the Feel patches, places the Feel runtime at its integrated paths, and applies the D6 patches and the D6 Feel patches. `Assets/` is never touched.
4. It fails if any direct `Keyboard.current` or `Gamepad.current` read is left.
5. It compiles all of this, plus the D6 runtime, `VerifyControls.cs`, `FeelBuild.cs` and `VerifyFeel.cs`, with the Unity-bundled Roslyn (C# 9). References are the `Assembly-CSharp.csproj` HintPaths, including `Unity.InputSystem.dll` and Cinemachine, plus `PlayerSave.dll` and `PlayerAuthentication.dll`.
6. It compiles twice: once with the Editor defines, adding `AgentScripts/Verify.cs` to prove the existing tests still compile against the patched CarController, and once with the player defines.

`--no-feel` does the same without D4/D5.

**Result on 2026-11-29:**
- `COMPILE OK` for both passes in both modes, with no warnings from the staged files.
- The D6 → Feel patch order also applies cleanly.
- `Staging/Feel/check.sh` still passes.
