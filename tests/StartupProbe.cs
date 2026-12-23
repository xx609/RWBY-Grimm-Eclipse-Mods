using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

internal static class StartupProbe
{
    const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    public static int Main()
    {
        try
        {
            string root = Path.GetDirectoryName(typeof(StartupProbe).Assembly.Location);
            Assembly game = typeof(PlayerInput).Assembly;
            game.GetType("GizmosQueueObj", true).GetField("StringInit", Static)
                .SetValue(null, root + Path.DirectorySeparatorChar);
            Type globals = game.GetType("TexturedText", true);
            var commands = (Dictionary<string, Action<string>>)globals.GetField("AnimationRoomSynced", Static).GetValue(null);
            List<string> names = new List<string>();
            // Run GVK's real startup parser and plugin type discovery. Stop before
            // calling Start(), which requires Unity's native scene and GameObjects.
            commands["loadPlugin"] = delegate(string value)
            {
                string arg = (string)globals.GetField("TransientGlow", Static).GetValue(null);
                if (arg != value) throw new Exception("Wrong argument from startup parser");
                names.Add(value);
                if (value != "BetterCombatRubyPlugin.dll") return;
                string path = Path.Combine(Path.Combine(root, "Plugins"), value);
                game.GetType("NetworkedSwitch", true).GetMethod("AllocatorUpdate", Static)
                    .Invoke(null, new object[] { path });
            };
            string other = null;
            commands["record"] = delegate(string value) { other = value; };
            game.GetType("AllPlayerTrigger", true).GetMethod("NodeLabel", Static).Invoke(null, null);
            if (names.Count != 3 || names[0] != "BetterControllerPlugin.dll" || names[1] != "HoldToSprintPlugin.dll" || names[2] != "BetterCombatRubyPlugin.dll"
                || other != "MiXeD argument") throw new Exception("Startup command mismatch");
            var plugins = (Dictionary<string, Type>)game.GetType("PodsPressDrag", true)
                .GetField("ToContains", Static).GetValue(null);
            if (plugins["BetterCombatRuby"].Name != "BetterCombatRubyPlugin") throw new Exception("Plugin discovery failed");
            Console.WriteLine("GVK recognized all three startup lines and discovered BetterCombatRubyPlugin in the installed DLL.");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
