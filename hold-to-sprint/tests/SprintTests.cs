using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using HoldToSprint;
using InControl;

internal static class SprintTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Failed " + message);
    }

    private static void Near(float actual, float expected, string message)
    {
        Check(Math.Abs(actual - expected) < .0001f, message + " (" + actual + ", expected " + expected + ")");
    }

    private static void Input(Settings s)
    {
        // Populate InControl's post-update state without polling hardware in the headless host.
        var input = new PlayerInput();
        input.Dodge.ClearBindings();
        input.Dodge.AddBinding(new KeyBindingSource(Key.K));
        input.Dodge.AddBinding(new DeviceBindingSource(InputControlType.Action2));
        var down = new InputControlState();
        down.Set(true);
        const BindingFlags fields = BindingFlags.NonPublic | BindingFlags.Instance;
        var current = typeof(InputControlBase).GetField("thisState", fields);
        var last = typeof(InputControlBase).GetField("lastState", fields);
        var pad = new InputDevice("Sprint test");
        current.SetValue(pad.AddControl(InputControlType.Action2, "Changed Dodge"), down);
        Check(input.Dodge.Bindings[1].GetValue(pad) > 0, "remapped gamepad binding");
        current.SetValue(input.Dodge, down);
        var sprint = new Sprint();
        Check(input.Dodge.WasPressed && input.Dodge.IsPressed, "normal dodge press");
        Near(sprint.Step(s, .03f, input.Dodge.IsPressed, true, 1, .3f, 0), 1, "press");
        Check(input.Dodge.WasPressed, "press remains for the game");
        last.SetValue(input.Dodge, down);
        Check(!input.Dodge.WasPressed && input.Dodge.IsPressed, "held, no second dodge");
        for (int i = 0; i < 55; i++)
            Near(sprint.Step(s, .02f, input.Dodge.IsPressed, false, 1, .3f, 0), 1, "during dodge");
        sprint.Step(s, .02f, true, true, 1, .3f, 0);
        Check(sprint.Weight > 0, "flow out of dodge");
        Check(input.Dodge.Bindings.Count == 2, "unchanged bindings");
        Console.WriteLine("Remapped InControl action and dodge transition passed.");
    }

    private static void Motion(Settings s)
    {
        foreach (int fps in new int[] { 30, 60, 144 })
        {
            var sprint = new Sprint();
            float dt = 1f / fps;
            for (int i = 0; i < (int)(s.HoldSeconds * .7f * fps); i++)
                Near(sprint.Step(s, dt, true, true, 1, 10 * dt, 0), 1, "short tap");
            Near(sprint.Step(s, dt, false, true, 1, 10 * dt, 0), 1, "tap release");
            float speed = 1;
            for (int i = 0; i < 3 * fps; i++)
            {
                float next = sprint.Step(s, dt, true, true, 1, 15 * dt, 180 * dt);
                Check(next >= speed && next <= s.SpeedMultiplier + .00001f, "acceleration bounds");
                speed = next;
            }
            Near(speed, s.SpeedMultiplier, "top speed");
            Near(sprint.Bank, .5f, "turn lean");
            float phase = sprint.Phase;
            sprint.Step(s, dt, true, true, 1, 0, 0);
            Near(sprint.Phase, phase, "blocked against wall");
            for (int i = 0; i < fps; i++)
            {
                float next = sprint.Step(s, dt, false, true, 1, 10 * dt, 0);
                Check(next <= speed && next >= 1, "release bounds");
                speed = next;
            }
            Near(speed, 1, "release");
            for (int i = 0; i < 2 * fps; i++)
                Near(sprint.Step(s, dt, true, true, .001f, 0, 0), 1, "stick drift");
            for (int i = 0; i < fps; i++) sprint.Step(s, dt, true, true, 1, 15 * dt, 0);
            Near(sprint.Step(s, dt, true, false, 1, .1f, 0), 1, "action / airborne");
            Near(sprint.Weight, 0, "pose interrupted");
            sprint.Reset();
            Near(sprint.Step(s, dt, true, true, 1, .1f, 0), 1, "fresh hold after player change");
        }
        Console.WriteLine("Tap, hold, speed, steering, release and interruption passed at 30, 60 and 144 fps.");
    }

    private static void FieldOfView(Settings s)
    {
        foreach (int fps in new int[] { 30, 60, 144 })
        {
            var sprint = new Sprint();
            float dt = 1f / fps;
            float previous = 80;
            for (int i = 0; i < fps * 3; i++)
            {
                sprint.Step(s, dt, true, true, 1, 12 * dt, 0);
                float fov = sprint.FieldOfView(80);
                Near(fov, 80 + 12 * sprint.Weight, "FOV follows sprint acceleration");
                Check(fov >= previous && fov <= 92.0001f, "FOV increase");
                previous = fov;
            }
            Near(previous, 92, "15 percent FOV");
            Near(sprint.FieldOfView(60), 69, "changed FOV setting");
            Near(sprint.FieldOfView(170), 179, "upper FOV limit");
            for (int i = 0; i < fps; i++)
            {
                sprint.Step(s, dt, false, true, 1, 12 * dt, 0);
                float fov = sprint.FieldOfView(80);
                Near(fov, 80 + 12 * sprint.Weight, "FOV follows release");
                Check(fov <= previous && fov >= 80, "FOV decrease");
                previous = fov;
            }
            Near(previous, 80, "original FOV");
            for (int i = 0; i < fps * 2; i++) sprint.Step(s, dt, true, true, 1, 0, 0);
            Check(!sprint.WiderView, "blocked movement keeps normal FOV");
            sprint.Step(s, dt, true, true, 1, 12 * dt, 0);
            Check(sprint.FieldOfView(80) > 80 && sprint.FieldOfView(80) < 92, "smooth start after wall");
            for (int i = 0; i < fps * 2; i++) sprint.Step(s, dt, true, true, 1, 12 * dt, 0);
            sprint.Step(s, dt, false, false, 0, 0, 0);
            Check(sprint.Weight == 0 && sprint.WiderView && sprint.FieldOfView(80) < 92, "smooth interruption");
            for (int i = 0; i < fps; i++) sprint.Step(s, dt, false, false, 0, 0, 0);
            Check(!sprint.WiderView, "interruption restores view");
            for (int i = 0; i < fps * 3; i++) sprint.Step(s, dt, true, true, 1, 12 * dt, 0);
            sprint.Reset();
            Check(!sprint.WiderView, "reset restores view");
        }
        Console.WriteLine("Sprint FOV, live setting changes and smooth recovery passed at 30, 60 and 144 fps.");
    }

    private static void Cycle(Settings s)
    {
        foreach (Track track in new Track[] { s.FootTravel, s.FootLift, s.FootPitch, s.ArmDrive, s.ElbowBend })
        {
            Near(track.Sample(0), track.Sample(1), "loop seam");
            Near(track.Sample(.25f), track.Sample(1.25f), "phase wrap");
        }
        foreach (float ratio in new float[] { .40f, .46f, .5f, .53f })
        {
            for (int i = 0; i < 1024; i++)
            {
                float phase = i / 1024f;
                float hip = LegPose.HipHeight(s, phase);
                var pose = LegPose.Sample(s, phase, hip, ratio, 1 - ratio);
                Check(pose.Thigh >= pose.Calf && pose.Thigh - pose.Calf < 180, "finite forward knee");
                double thigh = pose.Thigh * Math.PI / 180, calf = pose.Calf * Math.PI / 180;
                double fwd = ratio * Math.Sin(thigh) + (1 - ratio) * Math.Sin(calf);
                double down = ratio * Math.Cos(thigh) + (1 - ratio) * Math.Cos(calf);
                float travel = s.FootTravel.Sample(phase);
                double drop = hip - s.FootLift.Sample(phase);
                Near((float)(Math.Atan2(fwd, down) * 180 / Math.PI), travel, "hip-to-ankle angle");
                double reach = Math.Sqrt(fwd * fwd + down * down);
                Check(reach <= 1.00001, "leg length");
                if (reach < .9999 && reach > Math.Abs(2 * ratio - 1) + .002)
                    Near((float)down, (float)drop, "ankle height");
            }
        }
        Console.WriteLine("Loop continuity and 4096 two-bone leg poses passed.");
    }

    private static void FootTravel(string text)
    {
        const string row = @"(?im)^[ \t]*FootTravel(?:Degrees)?[ \t]*=[^\r\n]*";
        string degrees = Regex.Replace(text, row,
            "FootTravelDegrees = -90, 0, 90, -60, 60, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0");
        var wide = new Settings(degrees);
        foreach (float upper in new float[] { .40f, .46f, .50f, .53f })
        {
            for (int i = 0; i <= 2; i += 2)
            {
                var pose = LegPose.Sample(wide, i / 16f, .92f, upper, 1 - upper);
                Near(pose.Thigh, (i - 1) * 90, "horizontal thigh");
                Near(pose.Calf, (i - 1) * 90, "horizontal calf");
            }
        }
        try { new Settings(degrees.Replace("-90,", "-91,")); throw new Exception("Accepted -91 degrees"); }
        catch (FormatException) { }
        var old = new Settings(Regex.Replace(text, row,
            "FootTravel = -.3, .3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0"));
        for (int i = 0; i < 2; i++)
        {
            float phase = i / 16f;
            float drop = LegPose.HipHeight(old, phase) - old.FootLift.Sample(phase);
            double distance = drop * Math.Tan(old.FootTravel.Sample(phase) * Math.PI / 180);
            Near((float)distance, i == 0 ? -.3f : .3f, "legacy foot travel");
        }
        Console.WriteLine("Foot travel endpoints and legacy distance conversion passed.");
    }

    private static void Elbows(string text)
    {
        string legacy = Regex.Replace(text, @"(?im)^[ \t]*ElbowBend[ \t]*=[^\r\n]*", "");
        var old = new Settings(legacy);
        var edited = new Settings(legacy + "\nElbowBend = -90, 0, 0, 0, 0, 0, 0, 0, 90, 0, 0, 0, 0, 0, 0, 0");
        for (int i = 0; i < 16; i++)
        {
            float phase = i / 16f;
            var before = LegPose.Sample(old, phase, .92f, .46f, .54f);
            var after = LegPose.Sample(edited, phase, .92f, .46f, .54f);
            Near(before.ElbowBend, 34 + 22 * before.Arm, "legacy elbow pose");
            Near(after.ElbowBend, i == 0 ? -90 : i == 8 ? 90 : 0, "elbow key");
            Near(after.Swing, before.Swing, "independent arm swing");
        }
        Console.WriteLine("Legacy elbow poses and independent bend keys passed.");
    }

    private static void Config()
    {
        var asm = typeof(HoldToSprintPlugin).Assembly;
        Check(typeof(HoldToSprintPlugin).GetMethod("Start").IsStatic &&
              typeof(HoldToSprintPlugin).GetMethod("Stop").IsStatic, "plugin entry points");
        string text = File.ReadAllText(Path.Combine(Path.GetDirectoryName(asm.Location), "HoldToSprint.ini"));
        FootTravel(text);
        Settings s = new Settings(text);
        Near(s.SpeedMultiplier, Settings.Defaults().SpeedMultiplier, "embedded settings");
        string extremes = System.Text.RegularExpressions.Regex.Replace(text,
            @"(?im)^\s*ArmDrive\s*=\s*[^,]+,[^,]+,", "ArmDrive = -2, 2,");
        extremes = System.Text.RegularExpressions.Regex.Replace(extremes,
            @"(?im)^\s*FootPitch\s*=\s*[^,]+,[^,]+,", "FootPitch = -180, 180,");
        var wide = new Settings(extremes);
        Elbows(extremes);
        for (int i = 0; i < 2; i++)
        {
            int sign = i == 0 ? -1 : 1;
            var key = LegPose.Sample(wide, i / 16f, .92f, .46f, .54f);
            Near(key.Foot, sign * 180, "wide toe pitch");
            Near(key.Swing, sign * 2 * wide.ArmSwing - wide.ArmTrail, "extended arm drive");
            Near(key.Arm, sign, "bounded twist");
        }
        try { new Settings(extremes.Replace("FootPitch = -180,", "FootPitch = -181,")); throw new Exception("Accepted out-of-range toe pitch"); }
        catch (FormatException) { }
        foreach (string invalid in new string[] { "NaN", "-1", "Infinity", "9", "nope" })
        {
            try { new Settings(System.Text.RegularExpressions.Regex.Replace(text, @"(?im)^\s*SpeedMultiplier\s*=", "SpeedMultiplier = " + invalid + " #")); }
            catch (FormatException) { continue; }
            throw new Exception("Accepted invalid speed " + invalid);
        }
        try { new Settings(text + "\nLean = 30"); throw new Exception("Accepted duplicate"); }
        catch (FormatException) { }
        try { new Settings(System.Text.RegularExpressions.Regex.Replace(text, "(?i)FootLift", "Typo")); throw new Exception("Accepted missing track"); }
        catch (FormatException) { }
        Console.WriteLine("GVK entry points and settings validation passed.");
    }

    private static void TestStartupChoice()
    {
        string file = Path.Combine(Path.GetDirectoryName(typeof(SprintTests).Assembly.Location), "toggle-test.txt");
        const string load = "/loadPlugin HoldToSprintPlugin.dll";
        const string others = "/loadPlugin BetterCombatRubyPlugin.dll\n/record MiXeD argument\n" +
            "/loadPlugin HoldToSprintPluginExtra.dll\n/loadPlugin BetterControllerPlugin.dll";

        File.WriteAllText(file, load + "\n\n\n\n\n\n" + others + "\n  loadPlugin HoldToSprintPlugin  ");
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
        Console.WriteLine("HoldToSprint startup choices passed.");
    }

    public static int Main()
    {
        try
        {
            TestStartupChoice();
            Settings s = Settings.Defaults();
            Config();
            Input(s);
            Motion(s);
            FieldOfView(s);
            Cycle(s);
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
