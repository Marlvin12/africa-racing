// D6 controls: the one place the game reads Input System devices for gameplay and menus.
// Owns the SunscarControls InputActionAsset (Resources/Input/SunscarControls.inputactions, falling back to the same JSON
// compiled in as SunscarControlsJson), its two maps (Driving, UI), rebinding with persistence in PlayerPrefs
// "sunscar.bindings" (SaveBindingOverridesAsJson), which device drove last (for rumble and glyphs), the menu read used by
// MainMenu, and the key-hint glyphs KeyHintBar shows. Everything else (CarController via DriverInput, NitroSystem,
// CameraController, RaceManager, MainMenu, RewindSystem, GhostPlayer, RaceRadio) reads actions from here, never Keyboard.current.
// Tests: AI cars and Verify keep driving through CarController.useExternalInput, which never touches this class.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public static class SunscarInput
{
    public const string BindingsKey = "sunscar.bindings";
    public const string ResourcePath = "Input/SunscarControls";
    public const string KeyboardGroup = "Keyboard", GamepadGroup = "Gamepad", WheelGroup = "Wheel";

    public static InputActionAsset Asset { get; private set; }
    public static InputActionMap DrivingMap { get; private set; }
    public static InputActionMap UIMap { get; private set; }
    /// <summary>True when the asset came from Resources (false: the compiled-in JSON fallback).</summary>
    public static bool FromResources { get; private set; }

    // Driving map
    public static InputAction Throttle, Brake, Steer, Handbrake, Nitro, ShiftUp, ShiftDown, ToggleAuto,
                              Camera, Reset, Rewind, Ghost, Pause, Restart, LookBack;
    /// <summary>Race radio: next song (N / pad D-pad up). Null only with an asset older than the radio.</summary>
    public static InputAction RadioNext;
    // UI map
    public static InputAction Up, Down, Left, Right, UpAlt, DownAlt, Submit, Cancel, Menu, TabLeft, TabRight, View, Rev, Quit;

    /// <summary>The gamepad that last moved a Driving or UI action (rumble target, glyph family). Null = none yet.</summary>
    public static Gamepad ActiveGamepad { get; private set; }
    /// <summary>Where rumble goes: the pad that drove last, else the most recently used pad (null = no pad).</summary>
    public static Gamepad RumbleTarget => ActiveGamepad ?? Gamepad.current;
    /// <summary>The device that last moved any action.</summary>
    public static InputDevice LastDevice { get; private set; }
    /// <summary>Fires after bindings change (rebind, reset, load). KeyHintBar / Settings rows refresh on it.</summary>
    public static event Action BindingsChanged;

    static readonly Dictionary<InputAction, InputDevice> lastDeviceByAction = new Dictionary<InputAction, InputDevice>();
    static bool deviceHooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        if (Asset) Dispose();
        Asset = null; ActiveGamepad = null; LastDevice = null; BindingsChanged = null;
        lastDeviceByAction.Clear(); pending = null; op = null;
    }

    /// <summary>Creates and enables the asset once. Cheap to call every frame.</summary>
    public static void Ensure()
    {
        if (Asset) return;
        var res = Resources.Load<InputActionAsset>(ResourcePath);
        FromResources = res;
        // A clone: binding overrides and Enable never touch the imported asset (the Editor keeps it clean).
        Asset = res ? UnityEngine.Object.Instantiate(res) : InputActionAsset.FromJson(SunscarControlsJson.Json);
        Asset.name = "SunscarControls";
        DrivingMap = Asset.FindActionMap("Driving", true);
        UIMap = Asset.FindActionMap("UI", true);
        InputAction D(string n) => DrivingMap.FindAction(n, true);
        InputAction U(string n) => UIMap.FindAction(n, true);
        Throttle = D("Throttle"); Brake = D("Brake"); Steer = D("Steer"); Handbrake = D("Handbrake"); Nitro = D("Nitro");
        ShiftUp = D("ShiftUp"); ShiftDown = D("ShiftDown"); ToggleAuto = D("ToggleAuto"); Camera = D("Camera");
        Reset = D("Reset"); Rewind = D("Rewind"); Ghost = D("Ghost"); Pause = D("Pause"); Restart = D("Restart"); LookBack = D("LookBack");
        RadioNext = DrivingMap.FindAction("RadioNext", false);
        Up = U("Up"); Down = U("Down"); Left = U("Left"); Right = U("Right"); UpAlt = U("UpAlt"); DownAlt = U("DownAlt");
        Submit = U("Submit"); Cancel = U("Cancel"); Menu = U("Menu"); TabLeft = U("TabLeft"); TabRight = U("TabRight");
        View = U("View"); Rev = U("Rev"); Quit = U("Quit");
        DrivingMap.actionTriggered += OnTriggered;
        UIMap.actionTriggered += OnTriggered;
        LoadOverrides(false);
        ControlSettings.ApplySystemDeadzone();
        if (!deviceHooked) { InputSystem.onDeviceChange += OnDeviceChange; deviceHooked = true; }
        Asset.Enable();
        if (Application.isPlaying) SunscarInputRunner.EnsureRunner();
    }

    /// <summary>Destroys the asset (tests reload it with <see cref="ReloadForTests"/>).</summary>
    public static void Dispose()
    {
        CancelRebind();
        if (!Asset) return;
        DrivingMap.actionTriggered -= OnTriggered;
        UIMap.actionTriggered -= OnTriggered;
        Asset.Disable();
        if (Application.isPlaying) UnityEngine.Object.Destroy(Asset); else UnityEngine.Object.DestroyImmediate(Asset);
        Asset = null;
        lastDeviceByAction.Clear();
    }

    /// <summary>Tests: throw the asset away and build it again from Resources/JSON + PlayerPrefs (a "game restart").</summary>
    public static void ReloadForTests() { Dispose(); Ensure(); }

    static void OnTriggered(InputAction.CallbackContext ctx)
    {
        var c = ctx.control;
        if (c == null) return;
        var dev = c.device;
        LastDevice = dev;
        lastDeviceByAction[ctx.action] = dev;
        if (dev is Gamepad g) ActiveGamepad = g;
    }

    static void OnDeviceChange(InputDevice d, InputDeviceChange change)
    {
        if (change != InputDeviceChange.Removed && change != InputDeviceChange.Disconnected) return;
        if (d == ActiveGamepad) ActiveGamepad = null;
        if (d == LastDevice) LastDevice = null;
    }

    /// <summary>The device that last triggered this action (null if none since load).</summary>
    public static InputDevice LastDeviceOf(InputAction a) => a != null && lastDeviceByAction.TryGetValue(a, out var d) ? d : null;

    public static bool PressedByGamepad(InputAction a) => a.WasPressedThisFrame() && LastDeviceOf(a) is Gamepad;

    // ===================================================================== menu read (MainMenu.Update)
    public struct MenuFrame { public int dy, dx; public bool submit, back, tabL, tabR, view, revHeld; }

    /// <summary>One frame of menu input. In the Garage W/S do not navigate (W revs the engine). Empty while rebinding.</summary>
    public static MenuFrame ReadMenu(bool garage)
    {
        Ensure();
        var f = new MenuFrame();
        if (Rebinding) return f;
        if (Up.WasPressedThisFrame() || (!garage && UpAlt.WasPressedThisFrame())) f.dy = -1;
        if (Down.WasPressedThisFrame() || (!garage && DownAlt.WasPressedThisFrame())) f.dy = 1;
        if (Left.WasPressedThisFrame()) f.dx = -1;
        if (Right.WasPressedThisFrame()) f.dx = 1;
        f.submit = Submit.WasPressedThisFrame() || Menu.WasPressedThisFrame();
        f.back = Cancel.WasPressedThisFrame();
        f.tabL = TabLeft.WasPressedThisFrame();
        f.tabR = TabRight.WasPressedThisFrame();
        f.view = View.WasPressedThisFrame();
        f.revHeld = Rev.ReadValue<float>() > 0.3f;
        return f;
    }

    // ===================================================================== persistence
    public static void SaveOverrides()
    {
        Ensure();
        string json = Asset.SaveBindingOverridesAsJson();
        if (string.IsNullOrEmpty(json) || json.IndexOf("\"path\"", StringComparison.Ordinal) < 0 && json.IndexOf("\"processors\"", StringComparison.Ordinal) < 0)
            PlayerPrefs.DeleteKey(BindingsKey);
        else PlayerPrefs.SetString(BindingsKey, json);
        PlayerPrefs.Save();
        BindingsChanged?.Invoke();
    }

    public static void LoadOverrides(bool notify = true)
    {
        if (!Asset) { Ensure(); return; }
        Asset.RemoveAllBindingOverrides();
        string json = PlayerPrefs.GetString(BindingsKey, "");
        if (!string.IsNullOrEmpty(json))
        {
            try { Asset.LoadBindingOverridesFromJson(json); }
            catch (Exception e) { Debug.LogWarning("SunscarInput: dropping unreadable " + BindingsKey + ": " + e.Message); PlayerPrefs.DeleteKey(BindingsKey); }
        }
        if (notify) BindingsChanged?.Invoke();
    }

    /// <summary>Settings → Controls → RESET BINDINGS.</summary>
    public static void ResetBindings()
    {
        Ensure();
        CancelRebind();
        Asset.RemoveAllBindingOverrides();
        PlayerPrefs.DeleteKey(BindingsKey); PlayerPrefs.Save();
        BindingsChanged?.Invoke();
    }

    // ===================================================================== rebinding (Settings → Controls)
    public enum Slot { Keyboard, Gamepad, Wheel }

    /// <summary>One remappable row. part = composite part ("negative" / "positive") for Steer on the keyboard, else null.</summary>
    public readonly struct RebindRow
    {
        public readonly string label, desc, action, part;
        public readonly bool wheel;   // has a Wheel slot
        public RebindRow(string label, string desc, string action, string part = null, bool wheel = false)
        { this.label = label; this.desc = desc; this.action = action; this.part = part; this.wheel = wheel; }
    }

    /// <summary>Rows for Settings → Controls, in display order. Names match UI_POLISH_PLAN §4.12.</summary>
    public static readonly RebindRow[] Rows =
    {
        new RebindRow("STEER LEFT", "Keyboard key / pad stick. A wheel steers on its main axis.", "Driving/Steer", "negative", true),
        new RebindRow("STEER RIGHT", "Keyboard key / pad stick.", "Driving/Steer", "positive"),
        new RebindRow("THROTTLE", "Accelerate. Wheel: press SUBMIT, then press the pedal.", "Driving/Throttle", null, true),
        new RebindRow("BRAKE / REVERSE", "Brake; hold at a stop to reverse.", "Driving/Brake", null, true),
        new RebindRow("HANDBRAKE", "Rear-wheel lock for hairpins and drifts.", "Driving/Handbrake", null, true),
        new RebindRow("BOOST", "SUNSCAR BOOST (needs throttle).", "Driving/Nitro", null, true),
        new RebindRow("SHIFT UP", "Manual gearbox: switches to manual.", "Driving/ShiftUp", null, true),
        new RebindRow("SHIFT DOWN", "Manual gearbox: switches to manual.", "Driving/ShiftDown", null, true),
        new RebindRow("AUTO / MANUAL", "Toggle the gearbox mode in a race.", "Driving/ToggleAuto"),
        new RebindRow("CAMERA", "Chase, hood, cockpit.", "Driving/Camera"),
        new RebindRow("LOOK BACK", "Hold to look behind.", "Driving/LookBack"),
        new RebindRow("RESET CAR", "Put the car back on the road.", "Driving/Reset"),
        new RebindRow("REWIND", "Hold to rewind up to 10 s (Circuit Race).", "Driving/Rewind"),
        new RebindRow("GHOST", "Show or hide the Time Trial ghost.", "Driving/Ghost"),
        new RebindRow("NEXT SONG", "Race radio: skip to the next song.", "Driving/RadioNext"),
    };

    /// <summary>A joystick-class device (wheel, flight stick) is connected: show the WHEEL rows.</summary>
    public static bool WheelConnected => Joystick.all.Count > 0;

    /// <summary>The slot SUBMIT on a Controls row rebinds: keyboard when the keyboard was used last, else the pad.</summary>
    public static Slot SlotFor(UIInputMode.Family f) => f == UIInputMode.Family.Keyboard || f == UIInputMode.Family.Touch ? Slot.Keyboard : Slot.Gamepad;

    static string GroupOf(Slot s) => s == Slot.Keyboard ? KeyboardGroup : s == Slot.Gamepad ? GamepadGroup : WheelGroup;
    static string DeviceOf(Slot s) => s == Slot.Keyboard ? "<Keyboard>" : s == Slot.Gamepad ? "<Gamepad>" : "<Joystick>";

    static bool InGroup(InputBinding b, string group)
    {
        string g = b.groups;
        if (string.IsNullOrEmpty(g)) return false;
        foreach (var part in g.Split(InputBinding.Separator)) if (part == group) return true;
        return false;
    }

    /// <summary>Index of the binding a row edits for a slot (first match), or -1.</summary>
    public static int BindingIndex(InputAction a, Slot slot, string part)
    {
        if (a == null) return -1;
        string group = GroupOf(slot);
        var bs = a.bindings;
        for (int i = 0; i < bs.Count; i++)
        {
            var b = bs[i];
            if (b.isComposite) continue;
            if (!InGroup(b, group)) continue;
            if (part == null ? b.isPartOfComposite : (!b.isPartOfComposite || !string.Equals(b.name, part, StringComparison.OrdinalIgnoreCase))) continue;
            return i;
        }
        // Steer on a pad / wheel is one axis binding, not composite parts.
        if (part != null) return BindingIndex(a, slot, null);
        return -1;
    }

    public static InputAction ActionOf(RebindRow r) { Ensure(); return Asset.FindAction(r.action, true); }

    /// <summary>"W", "RIGHT TRIGGER", "—" (unbound). Upper-case, for the Settings value column.</summary>
    public static string BindingText(RebindRow r, Slot slot)
    {
        var a = ActionOf(r);
        int i = BindingIndex(a, slot, r.part);
        if (i < 0) return "—";
        string s = a.GetBindingDisplayString(i, InputBinding.DisplayStringOptions.DontIncludeInteractions);
        return string.IsNullOrEmpty(s) ? "—" : s.ToUpperInvariant();
    }

    /// <summary>"W  ·  RT" style text for a Settings row (keyboard · pad).</summary>
    public static string RowText(RebindRow r) => BindingText(r, Slot.Keyboard) + "  ·  " + BindingText(r, Slot.Gamepad);

    static InputActionRebindingExtensions.RebindingOperation op;
    static PendingRebind pending;
    class PendingRebind { public InputAction action; public int index; public Slot slot; public string oldPath; public Action<bool> done; }

    public static bool Rebinding => op != null || pending != null;
    /// <summary>"SWAPPED WITH SHIFT DOWN" after a rebind that took another action's key; else "".</summary>
    public static string LastRebindNote { get; private set; } = "";

    /// <summary>Starts an interactive rebind once every key/button is released (so the SUBMIT press is not captured).
    /// Esc (keyboard) or Start (pad / wheel) cancels. Returns false when the row has no binding for that slot.</summary>
    public static bool StartRebind(RebindRow r, Slot slot, Action<bool> done = null)
    {
        Ensure();
        if (Rebinding) return false;
        var a = ActionOf(r);
        int i = BindingIndex(a, slot, r.part);
        if (i < 0) return false;
        pending = new PendingRebind { action = a, index = i, slot = slot, oldPath = a.bindings[i].effectivePath, done = done };
        LastRebindNote = "";
        return true;
    }

    public static void CancelRebind()
    {
        if (op != null) { op.Cancel(); return; }   // OnCancel finishes it
        if (pending != null) { var p = pending; pending = null; p.done?.Invoke(false); }
    }

    /// <summary>Runner tick: starts a pending rebind when nothing is held.</summary>
    internal static void Tick()
    {
        if (pending == null || op != null || !Asset) return;
        if (AnythingHeld()) return;
        var p = pending;
        Asset.Disable();   // PerformInteractiveRebinding needs the action disabled; also mutes menu input meanwhile
        var o = p.action.PerformInteractiveRebinding(p.index)
            .WithControlsHavingToMatchPath(DeviceOf(p.slot))
            .WithControlsExcluding("<Mouse>")
            .WithControlsExcluding("<Keyboard>/anyKey")
            .WithCancelingThrough(p.slot == Slot.Keyboard ? "<Keyboard>/escape" : "<Gamepad>/start")
            .OnMatchWaitForAnother(0.1f)
            .OnComplete(x => Finish(true))
            .OnCancel(x => Finish(false));
        if (p.slot == Slot.Wheel && p.action.expectedControlType == "Axis") o.WithExpectedControlType("Axis");
        op = o;
        o.Start();
    }

    static void Finish(bool ok)
    {
        var p = pending; pending = null;
        var o = op; op = null;
        o?.Dispose();
        if (ok && p != null) SwapConflicts(p);
        if (Asset) Asset.Enable();
        if (ok) SaveOverrides();
        p?.done?.Invoke(ok);
    }

    // A new key that another Driving action in the same slot already uses: give that action the old key (swap).
    static void SwapConflicts(PendingRebind p)
    {
        var nb = p.action.bindings[p.index];
        string path = nb.effectivePath;
        string group = GroupOf(p.slot);
        foreach (var other in DrivingMap.actions)
        {
            var bs = other.bindings;
            for (int i = 0; i < bs.Count; i++)
            {
                if (other == p.action && i == p.index) continue;
                var b = bs[i];
                if (b.isComposite || !InGroup(b, group)) continue;
                if (!string.Equals(b.effectivePath, path, StringComparison.OrdinalIgnoreCase)) continue;
                other.ApplyBindingOverride(i, string.IsNullOrEmpty(p.oldPath) ? "" : p.oldPath);
                LastRebindNote = "SWAPPED WITH " + other.name.ToUpperInvariant();
            }
        }
    }

    static bool AnythingHeld()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.anyKey.isPressed) return true;
        foreach (var g in Gamepad.all)
        {
            if (g.buttonSouth.isPressed || g.buttonEast.isPressed || g.startButton.isPressed || g.buttonWest.isPressed || g.buttonNorth.isPressed) return true;
        }
        return false;
    }

    /// <summary>Wheel pedals report in different ranges. Released→pressed: 0→1, −1→1, or +1→−1.</summary>
    public enum PedalRange { ZeroToOne, MinusOneToOne, Inverted }

    public static void SetPedalRange(InputAction pedal, PedalRange range)
    {
        Ensure();
        int i = BindingIndex(pedal, Slot.Wheel, null);
        if (i < 0) return;
        string proc = range == PedalRange.MinusOneToOne ? "normalize(min=-1,max=1)" : range == PedalRange.Inverted ? "normalize(min=1,max=-1)" : "";
        var b = pedal.bindings[i];
        pedal.ApplyBindingOverride(i, new InputBinding { overridePath = b.overridePath, overrideProcessors = proc });
        SaveOverrides();
    }

    public static PedalRange GetPedalRange(InputAction pedal)
    {
        int i = BindingIndex(pedal, Slot.Wheel, null);
        if (i < 0) return PedalRange.ZeroToOne;
        string p = pedal.bindings[i].overrideProcessors ?? "";
        return p.Contains("min=1") ? PedalRange.Inverted : p.Contains("min=-1") ? PedalRange.MinusOneToOne : PedalRange.ZeroToOne;
    }

    // ===================================================================== key-hint glyphs (KeyHintBar)
    /// <summary>Maps a KeyHintBar.Act to the bound key for a family: key text for the drawn keycap chip and a Kenney
    /// glyph file under Resources/UI/Input ("xbox/xbox_button_x"). Returns false for acts this asset does not own
    /// (Buy, Look), so KeyHintBar keeps its own table for those. A null file means "draw the chip with key text".</summary>
    public static bool TryHint(KeyHintBar.Act act, UIInputMode.Family family, out string key, out string file)
    {
        key = null; file = null;
        Ensure();
        InputAction a;
        switch (act)
        {
            case KeyHintBar.Act.Select: a = Submit; break;
            case KeyHintBar.Act.Back: a = Cancel; break;
            case KeyHintBar.Act.TabLeft: a = TabLeft; break;
            case KeyHintBar.Act.TabRight: a = TabRight; break;
            case KeyHintBar.Act.ViewCar: a = View; break;
            case KeyHintBar.Act.RevEngine: a = Rev; break;
            case KeyHintBar.Act.Pause: a = Pause; break;
            case KeyHintBar.Act.Restart: a = family == UIInputMode.Family.Keyboard ? Restart : Pause; break;   // pad: Start restarts once finished
            case KeyHintBar.Act.Reset: a = Reset; break;
            case KeyHintBar.Act.Nitro: a = Nitro; break;
            case KeyHintBar.Act.Handbrake: a = Handbrake; break;
            case KeyHintBar.Act.Navigate:
                key = "↑↓";
                file = family == UIInputMode.Family.Xbox ? "xbox/xbox_dpad_vertical" : family == UIInputMode.Family.PlayStation ? "playstation/playstation_dpad_vertical" : "keyboard/keyboard_arrows_vertical";
                return true;
            case KeyHintBar.Act.NavigateH:
                key = "←→";
                file = family == UIInputMode.Family.Xbox ? "xbox/xbox_dpad_horizontal" : family == UIInputMode.Family.PlayStation ? "playstation/playstation_dpad_horizontal" : "keyboard/keyboard_arrows_horizontal";
                return true;
            default: return false;
        }
        bool pad = family == UIInputMode.Family.Xbox || family == UIInputMode.Family.PlayStation;
        string path = FirstPath(a, pad ? GamepadGroup : KeyboardGroup);
        if (path == null) return false;
        string ctl = ControlName(path);
        if (pad)
        {
            key = PadText(ctl, family == UIInputMode.Family.PlayStation);
            file = PadGlyph(ctl, family == UIInputMode.Family.PlayStation);
        }
        else
        {
            key = KeyText(ctl);
            file = KeyGlyph(ctl);
        }
        return true;
    }

    static string FirstPath(InputAction a, string group)
    {
        var bs = a.bindings;
        for (int i = 0; i < bs.Count; i++)
        {
            var b = bs[i];
            if (b.isComposite || !InGroup(b, group)) continue;
            if (!string.IsNullOrEmpty(b.effectivePath)) return b.effectivePath;
        }
        return null;
    }

    /// <summary>"&lt;Gamepad&gt;/dpad/left" → "dpad/left".</summary>
    public static string ControlName(string path)
    {
        int s = path.IndexOf('/');
        return s < 0 ? path : path.Substring(s + 1);
    }

    static readonly Dictionary<string, string> KeyNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "escape", "ESC" }, { "enter", "ENTER" }, { "numpadEnter", "ENTER" }, { "space", "SPACE" }, { "leftShift", "SHIFT" },
        { "rightShift", "R SHIFT" }, { "backspace", "BKSP" }, { "tab", "TAB" }, { "leftCtrl", "CTRL" }, { "rightCtrl", "R CTRL" },
        { "leftAlt", "ALT" }, { "upArrow", "↑" }, { "downArrow", "↓" }, { "leftArrow", "←" }, { "rightArrow", "→" },
    };

    static readonly HashSet<string> KeyGlyphs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    { "a", "c", "d", "e", "f", "n", "p", "q", "r", "s", "w", "enter", "escape", "space", "shift", "backspace", "tab" };

    static string KeyText(string ctl) => KeyNames.TryGetValue(ctl, out var n) ? n : ctl.ToUpperInvariant();

    static string KeyGlyph(string ctl)
    {
        string k = ctl.ToLowerInvariant();
        if (k == "leftshift" || k == "rightshift") k = "shift";
        if (k == "numpadenter") k = "enter";
        if (k == "uparrow") return "keyboard/keyboard_arrow_up";
        if (k == "downarrow") return "keyboard/keyboard_arrow_down";
        if (k == "leftarrow") return "keyboard/keyboard_arrow_left";
        if (k == "rightarrow") return "keyboard/keyboard_arrow_right";
        return KeyGlyphs.Contains(k) ? "keyboard/keyboard_" + k : null;
    }

    static string PadText(string ctl, bool ps)
    {
        switch (ctl)
        {
            case "buttonSouth": return ps ? "CROSS" : "A";
            case "buttonEast": return ps ? "CIRCLE" : "B";
            case "buttonWest": return ps ? "SQUARE" : "X";
            case "buttonNorth": return ps ? "TRIANGLE" : "Y";
            case "leftShoulder": return ps ? "L1" : "LB";
            case "rightShoulder": return ps ? "R1" : "RB";
            case "leftTrigger": return ps ? "L2" : "LT";
            case "rightTrigger": return ps ? "R2" : "RT";
            case "start": return ps ? "OPTIONS" : "MENU";
            case "select": return ps ? "SHARE" : "VIEW";
            case "leftStickPress": return ps ? "L3" : "LS";
            case "rightStickPress": return ps ? "R3" : "RS";
            default: return ctl.Replace("dpad/", "D-PAD ").ToUpperInvariant();
        }
    }

    static string PadGlyph(string ctl, bool ps)
    {
        string x, p;
        switch (ctl)
        {
            case "buttonSouth": x = "xbox_button_a"; p = "playstation_button_cross"; break;
            case "buttonEast": x = "xbox_button_b"; p = "playstation_button_circle"; break;
            case "buttonWest": x = "xbox_button_x"; p = "playstation_button_square"; break;
            case "buttonNorth": x = "xbox_button_y"; p = "playstation_button_triangle"; break;
            case "leftShoulder": x = "xbox_lb"; p = "playstation_trigger_l1"; break;
            case "rightShoulder": x = "xbox_rb"; p = "playstation_trigger_r1"; break;
            case "leftTrigger": x = "xbox_lt"; p = "playstation_trigger_l2"; break;
            case "rightTrigger": x = "xbox_rt"; p = "playstation_trigger_r2"; break;
            case "start": x = "xbox_button_menu"; p = "playstation4_button_options"; break;
            case "select": x = "xbox_button_view"; p = null; break;
            case "dpad/up": x = "xbox_dpad_up"; p = "playstation_dpad_up"; break;
            case "dpad/down": x = "xbox_dpad_down"; p = "playstation_dpad_down"; break;
            case "dpad/left": x = "xbox_dpad_left"; p = "playstation_dpad_left"; break;
            case "dpad/right": x = "xbox_dpad_right"; p = "playstation_dpad_right"; break;
            case "leftStick": case "leftStick/x": case "leftStickPress": x = "xbox_stick_l"; p = "playstation_stick_l"; break;
            case "rightStick": case "rightStickPress": x = "xbox_stick_r"; p = "playstation_stick_r"; break;
            default: return null;
        }
        if (ps) return p == null ? null : "playstation/" + p;
        return "xbox/" + x;
    }
}

/// <summary>Hidden, persistent: ticks pending rebinds. Created by SunscarInput.Ensure in Play mode.</summary>
public class SunscarInputRunner : MonoBehaviour
{
    static SunscarInputRunner instance;

    internal static void EnsureRunner()
    {
        if (instance) return;
        var go = new GameObject("SunscarInputRunner") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SunscarInputRunner>();
    }

    void Update() => SunscarInput.Tick();
    void OnApplicationQuit() => SunscarInput.Dispose();
}
