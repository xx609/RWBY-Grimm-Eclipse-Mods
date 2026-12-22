using System;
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
        Check(!draft.Assign(0, Button.None, out other), "unassigned regular action");
        Check(!draft.Assign(Layout.Ultimate, Button.Action1, out other), "occupied single ultimate");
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

    static int Main()
    {
        try { TestLayout(); TestGame(); TestCapture(); TestCamera(); return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
