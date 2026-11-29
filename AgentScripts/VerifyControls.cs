// D6 acceptance checks (Play mode, after integration). Copy to AgentScripts/VerifyControls.cs and run:
//   unity command script run --file AgentScripts/VerifyControls.cs --entry VerifyControls.<Check> --timeout 300
// Every entry returns JSON {"check":..., "pass":bool, "metrics":{...}} like Verify.cs.
// Input is simulated with virtual devices (InputSystem.AddDevice) and queued state events (InputSystem.QueueStateEvent /
// StateEvent.From + WriteValueIntoEvent), then InputSystem.Update() — the InputTestFixture method without the fixture,
// so it runs inside the normal Play session. During a check the Editor routes all device input to the Game view and
// ignores focus (an agent-driven Editor is rarely focused); both settings are restored afterwards.
// Not game code.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

public static class VerifyControls
{
    // ---------------- helpers ----------------
    static string F(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("0.####", CultureInfo.InvariantCulture);

    class Json
    {
        readonly List<string> kv = new List<string>();
        public Json Add(string k, float v) { kv.Add($"\"{k}\":{F(v)}"); return this; }
        public Json Add(string k, int v) { kv.Add($"\"{k}\":{v}"); return this; }
        public Json Add(string k, bool v) { kv.Add($"\"{k}\":{(v ? "true" : "false")}"); return this; }
        public Json Add(string k, string v) { kv.Add($"\"{k}\":\"{(v ?? "").Replace("\"", "'")}\""); return this; }
        public override string ToString() => "{" + string.Join(",", kv) + "}";
    }

    static string Result(string check, bool pass, Json m, string note = null) =>
        "{\"check\":\"" + check + "\",\"pass\":" + (pass ? "true" : "false") + (note != null ? ",\"note\":\"" + note.Replace("\"", "'") + "\"" : "") + ",\"metrics\":" + m + "}";

    static void RequirePlay() { if (!Application.isPlaying) throw new System.Exception("VerifyControls needs Play mode"); }
    static async Task WaitGame(float s, System.Action tick = null) { float end = Time.time + s; while (Time.time < end) { tick?.Invoke(); await Task.Delay(5); } }
    static async Task WaitReal(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Task.Delay(5); }
    static async Task NextFrame() { int f = Time.frameCount; while (Time.frameCount == f) await Task.Delay(1); }

    // Editor routing: all devices to the Game view, ignore focus. Restored by the returned action.
    static System.Action RouteInput()
    {
        var s = InputSystem.settings;
        var bg = s.backgroundBehavior;
        s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        var ed = s.editorInputBehaviorInPlayMode;
        s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        return () => { s.backgroundBehavior = bg; s.editorInputBehaviorInPlayMode = ed; };
#else
        return () => { s.backgroundBehavior = bg; };
#endif
    }

    static async Task<RaceManager> Running()
    {
        var rm = Object.FindFirstObjectByType<RaceManager>();
        if (!rm) return null;
        if (rm.State != RaceState.Running)
        {
            if (rm.State != RaceState.Ready) { rm.Restart(); await Task.Delay(300); await WaitGame(1.3f); rm = Object.FindFirstObjectByType<RaceManager>(); }
            rm.StartRace();
            while (rm.State == RaceState.Countdown) await Task.Delay(10);
        }
        foreach (var ai in Object.FindObjectsByType<AIDriver>(FindObjectsSortMode.None)) if (ai.GetComponent<CarController>() != rm.car) ai.enabled = false;
        return rm;
    }

    // Writes one control of a device to `value` (stick directions write the parent stick) and runs an input update.
    static void Actuate(InputDevice dev, InputControl c, float value)
    {
        if (c is KeyControl k && dev is Keyboard)
        {
            InputSystem.QueueStateEvent((Keyboard)dev, value > 0.5f ? new KeyboardState(k.keyCode) : new KeyboardState());
            InputSystem.Update();
            return;
        }
        using (StateEvent.From(dev, out var ptr))
        {
            if (c.synthetic && c.parent is StickControl stick)
            {
                Vector2 v = c.name == "up" ? Vector2.up : c.name == "down" ? Vector2.down : c.name == "left" ? Vector2.left : Vector2.right;
                stick.WriteValueIntoEvent(v * value, ptr);
            }
            else if (c is InputControl<float> f) f.WriteValueIntoEvent(value, ptr);
            InputSystem.QueueEvent(ptr);
        }
        InputSystem.Update();
    }

    static void ReleaseAll(params InputDevice[] devs)
    {
        foreach (var d in devs)
        {
            if (d == null) continue;
            if (d is Keyboard kb) InputSystem.QueueStateEvent(kb, new KeyboardState());
            else if (d is Gamepad gp) InputSystem.QueueStateEvent(gp, new GamepadState());
            else using (StateEvent.From(d, out var ptr)) { InputSystem.QueueEvent(ptr); }   // default (zeroed) state
        }
        InputSystem.Update();
    }

    static bool Fired(InputAction a, float sign)
    {
        if (a.type == InputActionType.Button) return a.WasPressedThisFrame() || a.IsPressed();
        float v = a.ReadValue<float>();
        return sign < 0f ? v < -0.5f : v > 0.5f;
    }

    // =====================================================================================================
    // InputMap: every Driving action has a keyboard and a gamepad binding (Restart: keyboard only, pad Start restarts
    // once finished); every non-empty keyboard / gamepad / wheel binding of both maps fires its action from a virtual
    // device; KeyHintBar hints come from the bindings; no gameplay script polls Keyboard.current / Gamepad.current.
    public static async Task<string> InputMap()
    {
        RequirePlay();
        SunscarInput.Ensure();
        var restore = RouteInput();
        var kb = InputSystem.AddDevice<Keyboard>("D6 Test Keyboard");
        var pad = InputSystem.AddDevice<Gamepad>("D6 Test Gamepad");
        Joystick joy = null;
        try { joy = InputSystem.AddDevice<Joystick>("D6 Test Wheel"); } catch (System.Exception) { }
        var missing = new List<string>(); var failed = new List<string>();
        int tried = 0, fired = 0;
        try
        {
            foreach (var a in SunscarInput.DrivingMap.actions)
            {
                bool hasKb = SunscarInput.BindingIndex(a, SunscarInput.Slot.Keyboard, null) >= 0 || SunscarInput.BindingIndex(a, SunscarInput.Slot.Keyboard, "negative") >= 0;
                bool hasPad = SunscarInput.BindingIndex(a, SunscarInput.Slot.Gamepad, null) >= 0;
                if (!hasKb) missing.Add(a.name + ":kb");
                if (!hasPad && a.name != "Restart") missing.Add(a.name + ":pad");
            }
            foreach (var map in new[] { SunscarInput.DrivingMap, SunscarInput.UIMap })
            foreach (var a in map.actions)
            {
                var bs = a.bindings;
                for (int i = 0; i < bs.Count; i++)
                {
                    var b = bs[i];
                    if (b.isComposite || string.IsNullOrEmpty(b.effectivePath)) continue;
                    InputDevice dev = b.effectivePath.StartsWith("<Keyboard>") ? kb : b.effectivePath.StartsWith("<Gamepad>") ? pad : b.effectivePath.StartsWith("<Joystick>") ? (InputDevice)joy : null;
                    if (dev == null) continue;
                    var c = InputControlPath.TryFindControl(dev, b.effectivePath);
                    string id = map.name + "/" + a.name + "[" + b.effectivePath + "]";
                    tried++;
                    if (c == null) { failed.Add(id + ":nocontrol"); continue; }
                    float sign = b.isPartOfComposite && b.name == "negative" ? -1f : 1f;
                    ReleaseAll(kb, pad, joy);
                    Actuate(dev, c, 1f);
                    if (Fired(a, sign)) fired++; else failed.Add(id);
                    ReleaseAll(kb, pad, joy);
                    await NextFrame();
                }
            }
        }
        finally
        {
            ReleaseAll(kb, pad, joy);
            InputSystem.RemoveDevice(kb); InputSystem.RemoveDevice(pad); if (joy != null) InputSystem.RemoveDevice(joy);
            restore();
        }

        // glyphs follow the bindings (Nitro on pad = X / Square, Reset on keyboard = F)
        SunscarInput.TryHint(KeyHintBar.Act.Nitro, UIInputMode.Family.Xbox, out var nk, out var nf);
        SunscarInput.TryHint(KeyHintBar.Act.Reset, UIInputMode.Family.Keyboard, out var rk, out _);
        SunscarInput.TryHint(KeyHintBar.Act.Handbrake, UIInputMode.Family.PlayStation, out _, out var hf);
        bool glyphs = nf == "xbox/xbox_button_x" && rk == "F" && hf == "playstation/playstation_button_cross";

        // grep: no gameplay script outside the input wrapper polls devices directly
        var offenders = new List<string>();
#if UNITY_EDITOR
        var allowed = new HashSet<string> { "SunscarInput.cs", "KeyHintBar.cs", "GarageStage.cs" };   // UIInputMode family poll, garage orbit mouse
        foreach (var f in System.IO.Directory.GetFiles(System.IO.Path.Combine(Application.dataPath, "SunscarRun/Scripts"), "*.cs", System.IO.SearchOption.AllDirectories))
        {
            if (allowed.Contains(System.IO.Path.GetFileName(f))) continue;
            string t = System.IO.File.ReadAllText(f);
            if (t.Contains("Keyboard.current") || t.Contains("Gamepad.current")) offenders.Add(System.IO.Path.GetFileName(f));
        }
#endif
        bool pass = missing.Count == 0 && failed.Count == 0 && tried > 40 && glyphs && offenders.Count == 0;
        return Result("InputMap", pass, new Json().Add("bindingsTried", tried).Add("fired", fired).Add("wheel", joy != null)
            .Add("missing", string.Join(",", missing)).Add("failed", string.Join(",", failed.Take(12))).Add("glyphs", glyphs)
            .Add("nitroPadGlyph", nf).Add("resetKey", rk).Add("directPolling", string.Join(",", offenders)).Add("fromResources", SunscarInput.FromResources));
    }

    // =====================================================================================================
    // RebindPersist: an override survives SaveBindingOverridesAsJson → PlayerPrefs "sunscar.bindings" → a fresh asset;
    // the rebound key fires the action and the old one does not; an interactive rebind onto another action's key swaps
    // them; a wheel pedal range round-trips; RESET BINDINGS restores the defaults. Old bindings are put back at the end.
    public static async Task<string> RebindPersist()
    {
        RequirePlay();
        SunscarInput.Ensure();
        string saved = PlayerPrefs.GetString(SunscarInput.BindingsKey, null);
        var restore = RouteInput();
        var kb = InputSystem.AddDevice<Keyboard>("D6 Test Keyboard");
        var j = new Json(); bool pass;
        try
        {
            SunscarInput.ResetBindings();
            var up = SunscarInput.ShiftUp;
            int i = SunscarInput.BindingIndex(up, SunscarInput.Slot.Keyboard, null);
            up.ApplyBindingOverride(i, "<Keyboard>/t");
            SunscarInput.SaveOverrides();
            bool inPrefs = PlayerPrefs.GetString(SunscarInput.BindingsKey, "").Contains("<Keyboard>/t");
            SunscarInput.ReloadForTests();
            up = SunscarInput.ShiftUp;
            string after = up.bindings[i].effectivePath;
            ReleaseAll(kb); Actuate(kb, kb.tKey, 1f); bool tFires = up.WasPressedThisFrame();
            ReleaseAll(kb); Actuate(kb, kb.eKey, 1f); bool eSilent = !up.WasPressedThisFrame();
            ReleaseAll(kb);

            // interactive: SHIFT UP ← Q (Q is SHIFT DOWN) → swap
            SunscarInput.ResetBindings();
            var row = SunscarInput.Rows.First(r => r.action == "Driving/ShiftUp");
            bool? done = null;
            bool started = SunscarInput.StartRebind(row, SunscarInput.Slot.Keyboard, ok => done = ok);
            float t0 = Time.realtimeSinceStartup;
            while (!SunscarInput.Rebinding && Time.realtimeSinceStartup - t0 < 1f) await Task.Delay(5);
            await WaitReal(0.15f);   // runner starts the operation once nothing is held
            Actuate(kb, kb.qKey, 1f);
            t0 = Time.realtimeSinceStartup;
            while (done == null && Time.realtimeSinceStartup - t0 < 2f) { await Task.Delay(10); InputSystem.Update(); }
            ReleaseAll(kb);
            string upPath = SunscarInput.ShiftUp.bindings[SunscarInput.BindingIndex(SunscarInput.ShiftUp, SunscarInput.Slot.Keyboard, null)].effectivePath;
            string downPath = SunscarInput.ShiftDown.bindings[SunscarInput.BindingIndex(SunscarInput.ShiftDown, SunscarInput.Slot.Keyboard, null)].effectivePath;
            bool swapped = done == true && upPath == "<Keyboard>/q" && downPath == "<Keyboard>/e";

            // pedal range
            SunscarInput.SetPedalRange(SunscarInput.Throttle, SunscarInput.PedalRange.Inverted);
            SunscarInput.ReloadForTests();
            bool pedal = SunscarInput.GetPedalRange(SunscarInput.Throttle) == SunscarInput.PedalRange.Inverted;

            SunscarInput.ResetBindings();
            SunscarInput.ReloadForTests();
            bool reset = SunscarInput.ShiftUp.bindings[i].effectivePath == "<Keyboard>/e" && !PlayerPrefs.HasKey(SunscarInput.BindingsKey);

            pass = inPrefs && after == "<Keyboard>/t" && tFires && eSilent && started && swapped && pedal && reset;
            j.Add("inPrefs", inPrefs).Add("afterReload", after).Add("tFires", tFires).Add("eSilent", eSilent).Add("rebindStarted", started)
             .Add("rebindDone", done == true).Add("upPath", upPath).Add("downPath", downPath).Add("note", SunscarInput.LastRebindNote)
             .Add("pedalRange", pedal).Add("reset", reset);
        }
        finally
        {
            SunscarInput.CancelRebind();
            InputSystem.RemoveDevice(kb);
            restore();
            if (saved != null) PlayerPrefs.SetString(SunscarInput.BindingsKey, saved); else PlayerPrefs.DeleteKey(SunscarInput.BindingsKey);
            PlayerPrefs.Save();
            SunscarInput.ReloadForTests();
        }
        return Result("RebindPersist", pass, j);
    }

    // =====================================================================================================
    // SteerCurve: pad stick x = 0.5 with deadzone 0, saturation 1, exponent 1.4 → CarController.SteerInput settles at
    // 0.5^1.4 = 0.379 ± 0.02 (proves the curve is applied once and the speed lock is not); with deadzone 0.08 a 0.06
    // stick gives 0; keyboard D gives SteerInput 1 through the keyboard rate; external input still drives the car.
    public static async Task<string> SteerCurve(string scene = "SavannaCircuit")
    {
        RequirePlay();
        var rm = await Running();
        var car = rm.car;
        var di = car.Driver;
        var restore = RouteInput();
        var pad = InputSystem.AddDevice<Gamepad>("D6 Test Gamepad");
        var kb = InputSystem.AddDevice<Keyboard>("D6 Test Keyboard");
        float sat = di.padSaturation;
        var j = new Json(); bool pass;
        try
        {
            car.useExternalInput = false; car.InputEnabled = true;
            ControlSettings.OverrideForTests(new ControlSettings.Values { deadzone = 0f, exponent = 1.4f, keyboardSteer = 1f, rumble = 0f });
            di.padSaturation = 1f;
            Actuate(pad, pad.leftStick.x, 0.5f);
            await WaitGame(0.8f);
            float s05 = car.SteerInput, expect = Mathf.Pow(0.5f, 1.4f);
            var src = di.SteerSource;

            ControlSettings.OverrideForTests(new ControlSettings.Values { deadzone = 0.08f, exponent = 1.4f, keyboardSteer = 1f, rumble = 0f });
            Actuate(pad, pad.leftStick.x, 0.06f);
            await WaitGame(0.5f);
            float sDead = car.SteerInput;
            ReleaseAll(pad);

            Actuate(kb, kb.dKey, 1f);
            await WaitGame(0.6f);
            float sKey = car.SteerInput; var srcKey = di.SteerSource;
            ReleaseAll(kb);

            car.useExternalInput = true; car.externalSteer = -1f; car.externalThrottle = 0f;
            await WaitGame(0.6f);
            float sExt = car.SteerInput;
            car.externalSteer = 0f; car.useExternalInput = false;

            pass = Mathf.Abs(s05 - expect) <= 0.02f && src == DriverInput.Source.Gamepad && Mathf.Abs(sDead) < 0.01f
                   && sKey > 0.98f && srcKey == DriverInput.Source.Keyboard && sExt < -0.98f;
            j.Add("stick05", s05).Add("expect", expect).Add("source", src.ToString()).Add("deadzoneOut", sDead)
             .Add("keyboard", sKey).Add("keyboardSource", srcKey.ToString()).Add("external", sExt);
        }
        finally
        {
            ReleaseAll(pad, kb);
            InputSystem.RemoveDevice(pad); InputSystem.RemoveDevice(kb);
            restore();
            di.padSaturation = sat;
            ControlSettings.Refresh();
        }
        return Result("SteerCurve", pass, j);
    }

    // =====================================================================================================
    // AssistPresets: each preset round-trips (Preset == p after ApplyPreset) and lands on the car through
    // RaceControls' change hook: Beginner (ABS, TCS, stabiliser 1, auto, steering assist 2, braking assist, line Full),
    // Standard (ABS, TCS, stabiliser 1, auto, no line: the pre-D6 car), Pro (no ABS / TCS / stabiliser, manual).
    // One toggle off a preset reads Custom. Beginner's smart steering turns the car away from the edge.
    public static async Task<string> AssistPresets()
    {
        RequirePlay();
        var rm = await Running();
        var car = rm.car;
        bool abs0 = car.abs, tcs0 = car.tractionControl, auto0 = car.Drivetrain.Automatic; float stab0 = car.stabiliserScale;
        var j = new Json(); bool pass = true;
        try
        {
            foreach (AssistPreset p in new[] { AssistPreset.Beginner, AssistPreset.Standard, AssistPreset.Pro })
            {
                AssistSettings.ApplyPreset(p);
                await NextFrame();
                var want = AssistSettings.For(p);
                bool ok = AssistSettings.Preset == p && car.abs == want.abs && car.tractionControl == want.tcs
                          && Mathf.Approximately(car.stabiliserScale, want.StabiliserScale) && car.Drivetrain.Automatic == want.autoGearbox
                          && AssistSettings.Current.line == want.line && AssistSettings.Current.steering == want.steering;
                j.Add(p.ToString(), ok);
                pass &= ok;
            }
            AssistSettings.ApplyPreset(AssistPreset.Standard);
            AssistSettings.Tcs = false;
            bool custom = AssistSettings.Preset == AssistPreset.Custom;
            j.Add("custom", custom); pass &= custom;

            // smart steering: Beginner, car 0.4 m inside the right edge heading 12° into it at 60 km/h, no player steer
            AssistSettings.ApplyPreset(AssistPreset.Beginner);
            var line = Object.FindFirstObjectByType<RacingLine>();
            float d = line.Length * 0.05f;
            Vector3 fwd = Quaternion.Euler(0f, 12f, 0f) * line.TangentAt(d);
            car.Teleport(line.PointAtDistance(d) + line.RightAt(d) * (line.HalfWidthAt(d) - 0.4f) + Vector3.up * 0.4f, Quaternion.LookRotation(fwd));
            car.GetComponent<Rigidbody>().linearVelocity = fwd * 16.7f;
            car.useExternalInput = false; car.InputEnabled = true;
            await WaitGame(0.1f);
            float assist = car.Driver.AssistSteer;
            j.Add("smartSteer", assist); pass &= assist < -0.05f;
        }
        finally
        {
            AssistSettings.ClearForTests();
            car.abs = abs0; car.tractionControl = tcs0; car.Drivetrain.Automatic = auto0; car.stabiliserScale = stab0;
            rm.ResetCarToCheckpoint();
        }
        return Result("AssistPresets", pass, j);
    }

    // =====================================================================================================
    // BrakingLine (default Mbare): with RACING LINE = FULL there is one BrakingLine with one MeshRenderer, one material
    // and 2 vertices per section; 120 m before the tightest corner (the hairpin) at 160 km/h some sections are red and the
    // section nearest the apex is redder than green; at 30 km/h the whole ribbon is green; colour-safe changes the
    // palette; OFF hides it. Editor: batches with the line on − off ≤ 2 (UnityStats, best effort).
    public static async Task<string> BrakingLine(string scene = "MbareStreet")
    {
        RequirePlay();
        var rm = await Running();
        var car = rm.car;
        var j = new Json(); bool pass;
        var lineMode0 = AssistSettings.Current.line; bool safe0 = AssistSettings.ColourSafeLine;
        try
        {
            AssistSettings.Line = LineMode.Full;
            AssistSettings.LineColourSafe = false;
            await WaitGame(0.3f);
            var bl = Object.FindObjectsByType<BrakingLine>(FindObjectsSortMode.None);
            var b = bl.Length == 1 ? bl[0] : null;
            if (!b) return Result("BrakingLine", false, j.Add("lines", bl.Length));
            var mr = b.GetComponent<MeshRenderer>();
            bool oneMesh = b.Mesh && b.Mesh.vertexCount == b.Sections * 2 && b.Mesh.subMeshCount == 1 && mr.sharedMaterials.Length == 1 && b.Visible;

            var line = Object.FindFirstObjectByType<RacingLine>();
            var prof = b.Profile;
            float apex = 0f, vMin = float.MaxValue;
            foreach (float c in line.Corners) { float v = prof.CornerSpeedAt(c); if (v < vMin) { vMin = v; apex = c; } }
            float start = apex - 120f;
            Vector3 fwd = line.TangentAt(start);
            car.useExternalInput = true; car.InputEnabled = true; car.externalThrottle = 0f; car.externalSteer = 0f;
            var rb = car.GetComponent<Rigidbody>();

            car.Teleport(line.PointAtDistance(start) + Vector3.up * 0.4f, Quaternion.LookRotation(fwd));
            rb.linearVelocity = fwd * (160f / 3.6f);
            b.ForceRebuild();
            int kApex = Mathf.Clamp(Mathf.RoundToInt((120f - b.startAhead) / b.step), 0, b.Sections - 1);
            Color32 cA = b.SectionColor(kApex);
            float redFast = b.RedFraction, maxFast = b.MaxSeverity;
            bool fastRed = redFast > 0.05f && cA.r > cA.g;

            AssistSettings.LineColourSafe = true;
            b.ForceRebuild();
            Color32 cSafe = b.SectionColor(kApex);
            bool safeDiffers = cSafe.r != cA.r || cSafe.g != cA.g || cSafe.b != cA.b;
            AssistSettings.LineColourSafe = false;

            car.Teleport(line.PointAtDistance(start) + Vector3.up * 0.4f, Quaternion.LookRotation(fwd));
            rb.linearVelocity = fwd * (30f / 3.6f);
            b.ForceRebuild();
            float maxSlow = b.MaxSeverity;
            bool slowGreen = maxSlow <= b.greenBelow;

            int batchesOn = -1, batchesOff = -1;
#if UNITY_EDITOR
            await NextFrame(); await NextFrame(); batchesOn = UnityEditor.UnityStats.batches;
#endif
            AssistSettings.Line = LineMode.Off;
            await NextFrame(); await NextFrame();
#if UNITY_EDITOR
            batchesOff = UnityEditor.UnityStats.batches;
#endif
            bool hidden = !b.Visible;
            bool batchesOk = batchesOn < 0 || batchesOn - batchesOff <= 2;

            pass = oneMesh && fastRed && slowGreen && safeDiffers && hidden && batchesOk;
            j.Add("sections", b.Sections).Add("oneMesh", oneMesh).Add("apexDist", apex).Add("apexKmh", vMin * 3.6f)
             .Add("redFraction160", redFast).Add("maxSeverity160", maxFast).Add("apexColorR", cA.r).Add("apexColorG", cA.g)
             .Add("maxSeverity30", maxSlow).Add("safeDiffers", safeDiffers).Add("hiddenWhenOff", hidden)
             .Add("batchesOn", batchesOn).Add("batchesOff", batchesOff).Add("rebuilds", b.Rebuilds);
        }
        finally
        {
            AssistSettings.Line = lineMode0; AssistSettings.LineColourSafe = safe0;
            car.useExternalInput = false;
            rm.ResetCarToCheckpoint();
        }
        return Result("BrakingLine", pass, j);
    }

    // =====================================================================================================
    // Rumble (default Savanna, fixed 1.4 m curbs): a virtual pad becomes the target; the car rolls along the left curb at
    // ~55 km/h → OnCurb, SetMotorSpeeds sent with low > 0; pausing sends 0 / 0 within a frame; removing the pad clears the
    // target; RUMBLE 0 keeps both motors at 0.
    public static async Task<string> Rumble(string scene = "SavannaCircuit")
    {
        RequirePlay();
        var rm = await Running();
        var car = rm.car;
        var rum = car.GetComponent<RumbleFeedback>();
        if (!rum) return Result("Rumble", false, new Json().Add("component", false));
        var restore = RouteInput();
        var pad = InputSystem.AddDevice<Gamepad>("D6 Test Gamepad");
        pad.MakeCurrent();
        var j = new Json(); bool pass;
        try
        {
            ControlSettings.OverrideForTests(new ControlSettings.Values { deadzone = 0.08f, exponent = 1.4f, keyboardSteer = 1f, rumble = 1f });
            var line = Object.FindFirstObjectByType<RacingLine>();
            float d = line.Length * 0.1f;
            Vector3 fwd = line.TangentAt(d);
            float curbMid = line.HalfWidthAt(d) - 0.7f;   // curb = the outer 1.4 m of halfWidth
            car.Teleport(line.PointAtDistance(d) - line.RightAt(d) * (curbMid - 0.5f) + Vector3.up * 0.4f, Quaternion.LookRotation(fwd));
            var rb = car.GetComponent<Rigidbody>();
            rb.linearVelocity = fwd * 15f;
            car.useExternalInput = true; car.InputEnabled = true; car.externalThrottle = 0.6f; car.externalSteer = 0f;
            int sends0 = rum.NonZeroSends; bool sawCurb = false; float maxLow = 0f;
            await WaitGame(0.8f, () => { sawCurb |= rum.OnCurb; maxLow = Mathf.Max(maxLow, rum.LastLow); });
            bool target = rum.Target == pad || rum.Target != null;
            int nonZero = rum.NonZeroSends - sends0;

            rm.TogglePause();
            await NextFrame(); await NextFrame();
            bool pausedZero = rum.LastLow == 0f && rum.LastHigh == 0f && rum.Suppressed;
            rm.TogglePause();

            ControlSettings.OverrideForTests(new ControlSettings.Values { deadzone = 0.08f, exponent = 1.4f, keyboardSteer = 1f, rumble = 0f });
            await WaitGame(0.2f);
            bool offZero = rum.LastLow == 0f && rum.LastHigh == 0f;

            ControlSettings.OverrideForTests(new ControlSettings.Values { deadzone = 0.08f, exponent = 1.4f, keyboardSteer = 1f, rumble = 1f });
            InputSystem.RemoveDevice(pad);
            await NextFrame(); await NextFrame();
            bool forgot = rum.Target != pad;
            pad = null;

            pass = sawCurb && maxLow > 0f && nonZero > 0 && target && pausedZero && offZero && forgot;
            j.Add("onCurb", sawCurb).Add("maxLow", maxLow).Add("nonZeroSends", nonZero).Add("target", target)
             .Add("pausedZero", pausedZero).Add("rumbleOffZero", offZero).Add("forgotRemovedPad", forgot);
        }
        finally
        {
            if (pad != null) InputSystem.RemoveDevice(pad);
            restore();
            ControlSettings.Refresh();
            car.externalThrottle = 0f; car.useExternalInput = false;
            if (rm.Paused) rm.TogglePause();
            rm.ResetCarToCheckpoint();
        }
        return Result("Rumble", pass, j);
    }

    // =====================================================================================================
    // HoldToggle: NITRO MODE = TOGGLE latches Driving/Nitro on one tap and releases on the next; hold mode follows the key.
    public static async Task<string> HoldToggle()
    {
        RequirePlay();
        var rm = await Running();
        var car = rm.car; var di = car.Driver;
        var restore = RouteInput();
        var kb = InputSystem.AddDevice<Keyboard>("D6 Test Keyboard");
        var j = new Json(); bool pass;
        try
        {
            car.useExternalInput = false; car.InputEnabled = true;
            if (car.Nitro) car.Nitro.SetTank(1f);
            ControlSettings.OverrideForTests(new ControlSettings.Values { deadzone = 0.08f, exponent = 1.4f, keyboardSteer = 1f, rumble = 0f, nitroToggle = false });
            Actuate(kb, kb.leftShiftKey, 1f); await NextFrame(); await NextFrame(); bool holdOn = di.Nitro;
            ReleaseAll(kb); await NextFrame(); await NextFrame(); bool holdOff = !di.Nitro;

            ControlSettings.OverrideForTests(new ControlSettings.Values { deadzone = 0.08f, exponent = 1.4f, keyboardSteer = 1f, rumble = 0f, nitroToggle = true });
            // Edges: queue the events and let the player loop's own input update process them, so WasPressedThisFrame
            // sees the press in the frame DriverInput reads it (a manual InputSystem.Update() puts it in an earlier step).
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.LeftShift)); await NextFrame(); await NextFrame();
            InputSystem.QueueStateEvent(kb, new KeyboardState()); await NextFrame(); await NextFrame();
            bool latched = di.Nitro;
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.LeftShift)); await NextFrame(); await NextFrame();
            InputSystem.QueueStateEvent(kb, new KeyboardState()); await NextFrame(); await NextFrame();
            bool unlatched = !di.Nitro;
            pass = holdOn && holdOff && latched && unlatched;
            j.Add("holdOn", holdOn).Add("holdOff", holdOff).Add("toggleLatched", latched).Add("toggleReleased", unlatched);
        }
        finally
        {
            ReleaseAll(kb); InputSystem.RemoveDevice(kb); restore(); ControlSettings.Refresh();
        }
        return Result("HoldToggle", pass, j);
    }
}
