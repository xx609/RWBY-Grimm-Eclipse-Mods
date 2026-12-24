using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

internal static class StartupProbe
{
    const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private static void Click(Assembly game, string filename)
    {
        Type menu = game.GetType("ScreenshotInverse", true);
        object panel = Activator.CreateInstance(menu, true);
        menu.GetField("FromCrossFade", Instance).SetValue(panel, new string[] { filename });
        menu.GetMethod("MinimapFullOptionComplex", Instance).Invoke(panel, null);
    }

    public static int Main()
    {
        try
        {
            string root = Path.GetDirectoryName(typeof(StartupProbe).Assembly.Location);
            string path = Path.Combine(root, "StartUpCommands.txt");
            string initial = File.ReadAllText(path);
            int phase = int.Parse(File.ReadAllText(Path.Combine(root, "phase.txt")));
            StartupCommandTests.Run("Example.TestPlugin");
            Assembly game = typeof(PlayerInput).Assembly;
            game.GetType("GizmosQueueObj", true).GetField("StringInit", Static)
                .SetValue(null, root + Path.DirectorySeparatorChar);
            Type globals = game.GetType("TexturedText", true);
            globals.GetField("TransientGlow", Static).SetValue(null, "");
            var commands = (Dictionary<string, Action<string>>)globals.GetField("AnimationRoomSynced", Static).GetValue(null);
            Type handler = game.GetType("DoObjectVignette", true);
            commands["loadPlugin"] = (Action<string>)Delegate.CreateDelegate(typeof(Action<string>),
                Activator.CreateInstance(handler, true),
                handler.GetMethod("SimpleActivatable", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance));
            string argument = null;
            commands["record"] = delegate(string value) { argument = value; };
            game.GetType("AllPlayerTrigger", true).GetMethod("NodeLabel", Static).Invoke(null, null);
            if (argument != "MiXeD argument") throw new Exception("Another startup argument changed.");
            var menu = game.GetType("PodsPressDrag", true);
            var states = (Dictionary<string, bool>)menu.GetField("LevelsStartSpline", Static).GetValue(null);
            var types = (Dictionary<string, Type>)menu.GetField("ToContains", Static).GetValue(null);
            if (types["GvkStartup"] != typeof(GvkStartupPlugin) || !states["GvkStartup"])
                throw new Exception("GVK Startup was not discovered.");
            bool wanted = phase == 2;
            if (Equals(AppDomain.CurrentDomain.GetData("ExampleEnabled"), true) != wanted)
                throw new Exception("Third-party plugin had the wrong startup state.");
            var field = typeof(GvkStartupPlugin).GetField("watcher", Static);
            var watcher = (GvkStartup.Watcher)field.GetValue(null);
            if (watcher == null) throw new Exception("GVK Startup did not start.");
            var tick = typeof(GvkStartup.Watcher).GetMethod("LateUpdate", Instance);
            tick.Invoke(watcher, null);
            if (File.ReadAllText(path) != initial) throw new Exception("Startup changed a saved choice.");
            if (phase == 0) {
                if (types.Count != 1) throw new Exception("Standalone install loaded other plugins.");
                Console.WriteLine("GVK Startup works with no other plugins installed.");
                return 0;
            }
            string plugin = Path.Combine(Path.Combine(root, "Plugins"), "Example.TestPlugin.dll");
            if (!states.ContainsKey("Example.Test")) states.Add("Example.Test", false);
            tick.Invoke(watcher, null);
            if (File.ReadAllText(path) != initial) throw new Exception("Opening the menu changed the file.");
            if (phase != 3) {
                Click(game, plugin);
                tick.Invoke(watcher, null);
                typeof(GvkStartup.Watcher).GetMethod("OnApplicationQuit", Instance).Invoke(watcher, null);
                if (Equals(AppDomain.CurrentDomain.GetData("ExampleEnabled"), true) == wanted ||
                    File.ReadAllText(path).Contains("/loadPlugin Example.TestPlugin.dll") == wanted)
                    throw new Exception("Menu toggle was not saved.");
            } else {
                string manager = Path.Combine(Path.Combine(root, "Plugins"), "GvkStartupPlugin.dll");
                Click(game, manager);
                if (field.GetValue(null) != null || File.ReadAllText(path).Contains("GvkStartupPlugin.dll"))
                    throw new Exception("Manager did not switch off.");
                Click(game, manager);
                if (field.GetValue(null) == null || File.ReadAllText(path) != initial)
                    throw new Exception("Manager did not switch back on.");
            }
            Console.WriteLine("Third-party menu and restart phase " + phase + " passed.");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
