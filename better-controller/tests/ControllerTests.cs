using System;
using System.IO;
using System.Reflection;
using BetterController;
using InControl;
using Button = InControl.InputControlType;

internal static class ControllerTests
{
    static void Check(bool ok, string test)
    {
        if (!ok) throw new Exception("Failed: " + test);
    }

    static Button Read(PlayerAction action)
    {
        foreach (BindingSource source in action.Bindings)
            if (source is DeviceBindingSource) return ((DeviceBindingSource)source).Control;
        throw new Exception("No device binding for " + action.Name);
    }

    static void TestLayout()
    {
        Layout defaults = new Layout();
        Layout draft = defaults.Copy();
        int other;
        Check(draft.Assign(0, Button.Action1, out other) && other == 3, "swap attack and jump");
        Check(defaults[0] == Button.Action3 && draft[3] == Button.Action3, "draft isolation");
        Check(!draft.Assign(0, Button.Start, out other), "reserved Start");
        Check(!draft.Assign(Layout.Ultimate, Button.Action1, out other), "occupied single ultimate");
        Check(draft.Assign(0, Button.None, out other) && draft.Label(0, false) == "Unbound", "unassigned regular action");
        Check(draft.Occupant(Button.Action1) == -1, "freed button");
        Check(draft[Layout.LockOn] == Button.LeftStickButton, "lock-on default");
        Check(draft.Assign(Layout.LockOn, Button.RightStickButton, out other) && other == 8 &&
            draft[8] == Button.LeftStickButton, "swap lock and power-up");
        Check(draft.Assign(Layout.Ultimate, Button.DPadRight, out other), "dedicated ultimate");
        Check(Layout.Decode(draft.Encode()).Encode() == draft.Encode(), "saved buttons");
        string old = defaults.Encode().Substring(0, defaults.Encode().LastIndexOf(','));
        Check(Layout.Decode(old).Encode() == defaults.Encode(), "upgrade original layout");
        string custom = old.Substring(0, old.LastIndexOf(',') + 1) + (int)Button.LeftStickButton;
        Layout upgraded = Layout.Decode(custom);
        Check(upgraded.Encode().StartsWith(custom + ",") && upgraded[Layout.LockOn] == Button.DPadRight,
            "upgrade with left stick occupied");
        Check(Layout.Decode("2,7").Encode() == defaults.Encode(), "incomplete save");
        Check(Layout.Decode(defaults.Encode().Replace("17,", "18,")).Encode() == defaults.Encode(), "duplicate save");
        Console.WriteLine("Layout, conflicts and persistence passed.");
    }

    static void TestDefaultsAndUnbind()
    {
        var player = new PlayerInput();
        var bindings = new Bindings(player);
        Layout defaults = new Layout();
        var keys = bindings.Keys.Copy();
        Check(keys.Encode() == new KeyboardLayout().Encode(), "default keys match PlayerInput");
        Check(KeyboardLayout.Decode("broken") == null, "malformed keyboard preferences");
        Layout draft = defaults.Copy();
        int other;
        draft.Assign(Layout.Dodge, Button.None, out other);
        Check(draft.Special(true) == Button.None && draft.Special(false) == Button.None, "disable incomplete combo");
        bindings.Apply(draft);
        Check(ReferenceEquals(Bindings.Source(player.Dodge), null) && !ReferenceEquals(Bindings.Keyboard(player.Dodge, false), null),
            "clear only pad");
        Check(player.Special_Controller_LB.Bindings.Count == 0 && player.Special_Controller_RB.Bindings.Count == 0,
            "clear both halves of incomplete combo");
        draft.Assign(Layout.Dodge, defaults[Layout.Dodge], out other);
        draft.Assign(Layout.Ultimate, Button.None, out other);
        draft.Assign(Layout.LockOn, Button.None, out other);
        keys.Unbind(3);
        keys.Unbind(Layout.LockOn);
        keys.Unbind(KeyboardLayout.AlternateLock);
        keys.Unbind(Layout.Ultimate);
        keys.Assign(5, new KeyBindingSource(Key.LeftControl, Key.K));
        keys.Assign(6, new MouseBindingSource(Mouse.Button4));
        Check(bindings.Keys[3].Length == 1, "keyboard draft isolation");
        KeyboardLayout loaded = KeyboardLayout.Decode(keys.Encode());
        Check(loaded.Encode() == keys.Encode() && loaded[3].Length == 0 && loaded[KeyboardLayout.AlternateLock].Length == 0,
            "keyboard shortcut persistence");
        Check(Layout.Decode(draft.Encode())[Layout.Ultimate] == Button.None && Layout.Decode(defaults.Encode())[Layout.Ultimate] == Layout.Combo,
            "unbound ultimate distinct from legacy combo");
        bindings.Apply(Layout.Decode(draft.Encode()), loaded);
        Check(Read(player.Jump) == Button.Action1 && ReferenceEquals(Bindings.Keyboard(player.Jump, false), null), "clear only keyboard");
        Check(player.Special_Keyboard.Bindings.Count == 0 && player.Special_Controller_LB.Bindings.Count == 0, "disable both ultimates");
        Check(Read(player.Dodge) == Button.LeftBumper, "reset one button");
        Check(((KeyBindingSource)Bindings.Keyboard(player.Counter, false)).Control.Count == 2 &&
            Prompt.KeyId(Bindings.Keyboard(player.Interact, false)) == "Mouse.Button4", "chord and mouse rebind");
        draft.Assign(3, Button.None, out other);
        bindings.Apply(draft, loaded);
        bindings.CheckRebinds();
        bindings.Refresh(draft);
        Check(player.Jump.Bindings.Count == 0, "both unbound");
        player.Jump.ResetBindings();
        player.Special_Keyboard.ResetBindings();
        player.Counter.ResetBindings();
        bindings.CheckRebinds();
        bindings.Refresh(draft);
        Check(player.Jump.Bindings.Count == 0 && player.Special_Keyboard.Bindings.Count == 0 &&
            ((KeyBindingSource)Bindings.Keyboard(player.Counter, false)).Control.Count == 2, "preserve clears across game reset");
        loaded.Reset(3);
        bindings.Apply(draft, loaded);
        bindings.CheckRebinds();
        Check(ReferenceEquals(Bindings.Source(player.Jump), null) && Prompt.KeyId(Bindings.Keyboard(player.Jump, false)) == "Key.Space",
            "reset one key with pad unbound");
        for (int i = 0; i < Layout.Actions.Length; ++i) draft.Assign(i, Button.None, out other);
        for (int i = 0; i <= KeyboardLayout.AlternateLock; ++i) loaded.Unbind(i);
        bindings.Apply(Layout.Decode(draft.Encode()), KeyboardLayout.Decode(loaded.Encode()));
        bindings.CheckRebinds();
        bindings.Refresh(draft);
        Check(player.Jump.Bindings.Count == 0 && player.Counter.Bindings.Count == 0 && player.MenuUp.Bindings.Count == 2 &&
            Read(player.MoveLeft) == Button.LeftStickLeft && Read(player.MenuClose) == Button.Action2, "clear all and keep navigation buttons");
        bindings.Apply(defaults, new KeyboardLayout());
        bindings.CheckRebinds();
        Check(Read(player.Jump) == Button.Action1 && Read(player.Special_Controller_RB) == Button.RightBumper &&
            player.MenuUp.Bindings.Count == 4 && player.MenuDown.Bindings.Count == 4, "restore both devices");
        Check(new Bindings(player).Keys.Encode() == new KeyboardLayout().Encode(), "all default keys restored");
        bindings.Restore();
        Console.WriteLine("Reset, unbind, keyboard persistence, multiple shortcuts and combo recovery passed.");
    }

    static void TestGame()
    {
        UnityEngine.Debug.logger.logEnabled = false;
        PlayerInput player = new PlayerInput();
        Bindings bindings = new Bindings(player);
        BindingSource mouse = player.Attack.Bindings[0];
        BindingSource key = player.Jump.Bindings[0];
        Layout layout = new Layout();
        PlayerAction[] gameActions = { player.Attack, player.Heavy, player.Shoot, player.Jump, player.Dodge,
            player.Counter, player.Interact, player.CameraCenter, player.UsePowerup, player.Taunt, player.ProgressionMenu };
        for (int i = 0; i < gameActions.Length; ++i)
            Check(Read(gameActions[i]) == layout[i], "stock " + Layout.Actions[i]);
        bindings.Apply(layout);
        Check(Read(player.Attack) == Button.Action3, "default light attack");
        int other;
        layout.Assign(0, Button.Action1, out other);
        layout.Assign(Layout.Dodge, Button.LeftTrigger, out other);
        bindings.Apply(layout);
        Check(Read(player.Attack) == Button.Action1 && Read(player.Jump) == Button.Action3, "real action swap");
        Check(Read(player.Dodge) == Button.LeftTrigger && Read(player.CameraCenter) == Button.LeftBumper, "trigger swap");
        Check(Read(player.Special_Controller_LB) == Button.LeftTrigger, "follow dodge");
        Check(Read(player.Special_Controller_RB) == Button.RightBumper, "follow interact");
        Check(ReferenceEquals(mouse, player.Attack.Bindings[0]) && ReferenceEquals(key, player.Jump.Bindings[0]), "mouse and keyboard untouched");
        Check(Read(player.MenuConfirm) == Button.Action1 && Read(player.MenuClose) == Button.Action2, "menu untouched");
        player.Attack.ResetBindings();
        bindings.Refresh(layout);
        Check(Read(player.Attack) == Button.Action1, "game reset recovered");
        layout.Assign(Layout.LockOn, Button.DPadLeft, out other);
        layout.Assign(Layout.Ultimate, Button.LeftStickButton, out other);
        bindings.Apply(layout);
        Check(Read(player.Special_Controller_LB) == Button.LeftStickButton && Read(player.Special_Controller_RB) == Button.LeftStickButton, "single ultimate");
        bindings.SetEnabled(false);
        Check(!player.Enabled, "suspend gameplay");
        bindings.SetEnabled(true);
        bindings.Restore();
        Check(player.Enabled && Read(player.Attack) == Button.Action3 && Read(player.Jump) == Button.Action1, "restore");
        Console.WriteLine("Game PlayerInput and InControl passed.");
    }

    static void TestPrompts()
    {
        PlayerInput player = new PlayerInput();
        Bindings bindings = new Bindings(player);
        var prompts = new System.Collections.Generic.Dictionary<string, Prompt>();
        foreach (Prompt prompt in Prompt.All(player))
        {
            prompts.Add(prompt.Name.Substring("InputBinding_".Length), prompt);
            Check(prompt.Controller == prompt.StockButton, "stock button " + prompt.Name);
            if (!ReferenceEquals(prompt.Keyboard, null))
                Check(Prompt.KeyId(prompt.Keyboard) == prompt.StockKey, "stock key " + prompt.Name + " " + Prompt.KeyId(prompt.Keyboard));
        }
        Check(prompts.Count == 14, "all game prompts");
        Layout layout = new Layout();
        int other;
        layout.Assign(3, Button.Action2, out other);
        layout.Assign(Layout.Interact, Button.RightTrigger, out other);
        bindings.Apply(layout);
        Check(prompts["Jump"].Controller == Button.Action2 && prompts["Counter"].Controller == Button.Action1,
            "swapped prompts");
        Check(prompts["Select"].Controller == Button.Action1 && prompts["Back"].Controller == Button.Action2,
            "independent menu prompts");
        Check(prompts["TeamAttack"].Controller == Button.RightTrigger && prompts["Interact"].Controller == Button.RightTrigger &&
            prompts["Controller_Special_RB"].Controller == Button.RightTrigger, "shared interact and combo");
        layout.Assign(Layout.Ultimate, Button.DPadRight, out other);
        bindings.Apply(layout);
        Check(prompts["Controller_Special_LB"].Controller == Button.DPadRight &&
            prompts["Controller_Special_RB"].Controller == Button.DPadRight, "dedicated ultimate prompt");

        // GVK clears all bindings, listens across frames and adds just one input.
        // Set the listener directly because ListenForBinding polls Unity devices.
        FieldInfo listener = typeof(PlayerActionSet).GetField("listenWithAction",
            BindingFlags.Instance | BindingFlags.NonPublic);
        PlayerAction jump = player.Jump;
        jump.ClearBindings();
        listener.SetValue(player, jump);
        bindings.CheckRebinds();
        Check(jump.Bindings.Count == 0, "leave capture alone");
        jump.AddBinding(new KeyBindingSource(Key.K));
        jump.StopListeningForBinding();
        bindings.CheckRebinds();
        Check(Prompt.KeyId(prompts["Jump"].Keyboard) == "Key.K" && prompts["Jump"].Controller == Button.Action2,
            "keyboard change retains swapped button");
        jump.ClearBindings();
        listener.SetValue(player, jump);
        bindings.CheckRebinds();
        jump.AddBinding(new DeviceBindingSource(Button.LeftTrigger));
        jump.StopListeningForBinding();
        bindings.CheckRebinds();
        Check(Prompt.KeyId(prompts["Jump"].Keyboard) == "Key.K" && prompts["Jump"].Controller == Button.LeftTrigger,
            "controller change retains key");
        player.Interact.ClearBindings();
        player.Interact.AddBinding(new MouseBindingSource(Mouse.MiddleButton));
        bindings.CheckRebinds();
        Check(Prompt.KeyId(prompts["TeamAttack"].Keyboard) == "Mouse.MiddleButton" &&
            prompts["Interact"].Controller == Button.RightTrigger, "mouse and team attack");
        player.Counter.ClearBindings();
        bindings.CheckRebinds();
        Check(player.Counter.Bindings.Count == 0, "respect tutorial restrictions");
        player.Counter.ResetBindings();
        bindings.Refresh(layout);
        bindings.CheckRebinds();
        Check(prompts["Counter"].Controller == Button.Action1, "button restored after tutorial");
        BindingSource unchangedKey = prompts["Counter"].Keyboard;
        player.Counter.ClearBindings();
        player.Counter.AddBinding(unchangedKey);
        bindings.CheckRebinds();
        Check(prompts["Counter"].Controller == Button.None, "leave disabled button alone when key did not change");
        player.Counter.ResetBindings();
        bindings.Apply(new Layout());
        Check(prompts["Jump"].Controller == Button.Action1 && Prompt.KeyId(prompts["Jump"].Keyboard) == "Key.K",
            "pad reset leaves changed key");
        player.Jump.ClearBindings();
        player.Jump.AddBinding(new KeyBindingSource(Key.LeftControl, Key.P));
        player.MenuClose.ClearBindings();
        player.MenuClose.AddBinding(new KeyBindingSource(Key.Escape));
        var keyboardOnly = new Bindings(player);
        keyboardOnly.Apply(layout);
        Check(((KeyBindingSource)prompts["Jump"].Keyboard).Control.Count == 2 &&
            prompts["Jump"].Controller == Button.Action2, "keyboard-only profile at startup");
        keyboardOnly.Restore();
        Check(prompts["Jump"].Controller == Button.None && player.Jump.Bindings.Count == 1 &&
            ((KeyBindingSource)prompts["Jump"].Keyboard).Control.Count == 2 &&
            ReferenceEquals(Bindings.Source(player.MenuClose), null) && player.MenuClose.Bindings.Count == 1,
            "turning off restores a keyboard-only profile");

        var assembly = typeof(Prompt).Assembly;
        using (var stream = assembly.GetManifestResourceStream("Prompts.png"))
            Check(stream.Length > 0 && stream.ReadByte() == 137, "embedded PNG");
        using (var reader = new System.IO.StreamReader(assembly.GetManifestResourceStream("Prompts.txt")))
        {
            string[] ids = reader.ReadToEnd().Split(new char[] { '\r', '\n' });
            foreach (Button button in Layout.Buttons)
                foreach (string family in new string[] { "Xbox.", "PS." })
                    Check(Array.IndexOf(ids, family + button) >= 0, "icon " + family + button);
            foreach (Type type in new Type[] { typeof(Key), typeof(Mouse) })
                foreach (string code in Enum.GetNames(type))
                    if (code != "None") Check(Array.IndexOf(ids, type.Name + "." + code) >= 0, "icon " + code);
        }
        Console.WriteLine("All 14 prompt mappings, keyboard/mouse and controller rebinding, and icon coverage passed.");
    }

    static void TestCamera()
    {
        float center = Targeting.Score(.5f, .5f, 10, 12, 0, 0, 0);
        Check(center < Targeting.Score(.1f, .5f, 5, 4, 0, 0, 0), "prefer center");
        Check(center > Targeting.Score(.5f, .5f, 5, 4, 0, 0, 0), "break ties by range");
        Check(float.IsInfinity(Targeting.Score(.5f, .5f, -1, 5, 0, 0, 0)), "behind camera");
        Check(float.IsInfinity(Targeting.Score(1.1f, .5f, 4, 5, 0, 0, 0)), "off screen");
        Check(float.IsInfinity(Targeting.Score(.5f, .5f, 40, 31, 0, 0, 0)), "out of range");
        Check(float.IsInfinity(Targeting.Score(.2f, .5f, 4, 5, 1, .5f, .5f)), "wrong side");
        Check(Targeting.Score(.4f, .5f, 4, 5, -1, .5f, .5f) <
            Targeting.Score(.1f, .5f, 4, 5, -1, .5f, .5f), "nearest left neighbor");
        bool armed = false;
        Check(Targeting.Flick(.9f, ref armed) == 0 && Targeting.Flick(0, ref armed) == 0 &&
            Targeting.Flick(-.9f, ref armed) == -1 && Targeting.Flick(-.9f, ref armed) == 0 &&
            Targeting.Flick(.2f, ref armed) == 0 && Targeting.Flick(.8f, ref armed) == 1, "one switch per flick");
        Check(Targeting.Heading(0, 0, 53) == 53 && Targeting.Heading(1, 0, 0) == 90 &&
            Targeting.Heading(-1, 0, 0) == -90, "orbit heading");
        PlayerInput player = new PlayerInput();
        // Simulate axes already read from hardware. Pressing a real control
        // calls Unity's native frame clock, unavailable in the Mono host.
        const BindingFlags fields = BindingFlags.NonPublic | BindingFlags.Instance;
        var x = typeof(TwoAxisInputControl).GetField("<X>k__BackingField", fields);
        var y = typeof(TwoAxisInputControl).GetField("<Y>k__BackingField", fields);
        x.SetValue(player.AnalogCamera, .95f);
        y.SetValue(player.MouseCamera, .8f);
        Check(player.AnalogCamera.X > .8f, "deflected stick");
        EnemyLock.ConsumeLook(player, .016f);
        Check(player.AnalogCamera.X == 0 && player.MouseCamera.Y == 0, "consume look only");
        Check(Read(player.AnalogCameraRight) == Button.RightStickRight, "normal look binding retained");
        Check(InputDevice.Null.RightStick != null && InputDevice.Null.RightStick.X == 0, "keyboard-only stick");
        Console.WriteLine("Target selection, switching, orbit and camera input passed.");
    }

    static void TestCapture()
    {
        // No Unity frame clock in the test host. Supply one frame of simulated
        // hardware state to InControl, then use the real capture and binding APIs.
        FieldInfo current = typeof(InputControlBase).GetField("thisState", BindingFlags.NonPublic | BindingFlags.Instance);
        FieldInfo last = typeof(InputControlBase).GetField("lastState", BindingFlags.NonPublic | BindingFlags.Instance);
        InputControlState down = new InputControlState();
        down.Set(true);
        Check(Editor.ReadButton(InputDevice.Null, false) == Button.None, "no controller");
        PlayerInput player = new PlayerInput();
        Bindings bindings = new Bindings(player);
        foreach (Button button in Layout.Buttons)
        {
            InputDevice pad = new InputDevice("Test Pad");
            InputControl control = pad.AddControl(button, button.ToString());
            current.SetValue(control, down);
            Button captured = Editor.ReadButton(pad, false);
            Check(captured == button, "capture " + button);
            Layout layout = new Layout();
            int other;
            layout.Assign(0, captured, out other);
            bindings.Apply(layout);
            Check(player.Attack.Bindings[1].GetValue(pad) > 0, "routed " + button);
            last.SetValue(control, down);
            Check(Editor.ReadButton(pad, true) == button, "hold " + button);
            Check(Editor.ReadButton(pad, false) == Button.None, "ignore held " + button);
        }
        Console.WriteLine("Simulated press, hold and routing passed for all 14 controller buttons.");
    }

    private static void TestStartupChoice()
    {
        string file = Path.Combine(Path.GetDirectoryName(typeof(ControllerTests).Assembly.Location), "toggle-test.txt");
        const string load = "/loadPlugin BetterControllerPlugin.dll";
        const string others = "/loadPlugin BetterCombatRubyPlugin.dll\n/record MiXeD argument\n" +
            "/loadPlugin BetterControllerPluginExtra.dll\n/loadPlugin HoldToSprintPlugin.dll";

        File.WriteAllText(file, load + "\n\n\n\n\n\n" + others + "\n  loadPlugin BetterControllerPlugin  ");
        StartupCommands.Update(file, false);
        StartupCommands.Update(file, false);
        Check(File.ReadAllText(file) == others + "\n", "disable removes only this plugin, including duplicate commands");
        StartupCommands.Update(file, true);
        StartupCommands.Update(file, true);
        Check(File.ReadAllText(file) == load + "\n" + others + "\n", "enable once and keep other commands");

        File.WriteAllText(file, others + "\r\n" + load);
        StartupCommands.Update(file, true);
        Check(File.ReadAllText(file) == others + "\r\n" + load, "normal start leaves the command order intact");
        File.Delete(file);
        StartupCommands.Update(file, true);
        Check(File.ReadAllText(file).Trim() == load, "enable with no startup file");
        StartupCommands.Update(file, false);
        Check(File.ReadAllText(file) == "", "last plugin can be disabled");
        StartupCommands.Update(file, true);
        Check(File.ReadAllText(file).Trim() == load, "enable again after all plugins were disabled");
        Console.WriteLine("BetterController startup choices passed.");
    }

    static int Main()
    {
        try { TestStartupChoice(); TestLayout(); TestGame(); TestCapture(); TestCamera(); TestPrompts(); TestDefaultsAndUnbind(); return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
