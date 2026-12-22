using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

// The headless host cannot create Unity objects. Use a test plugin with the
// packaged filename so that Start() can be observed without a running scene.
public static class StartupProbePlugin
{
    public static void Start() { AppDomain.CurrentDomain.SetData("PluginStarted", true); }
    public static void Stop() { }
}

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
            globals.GetField("TransientGlow", Static).SetValue(null, "");
            var commands = (Dictionary<string, Action<string>>)globals.GetField("AnimationRoomSynced", Static).GetValue(null);
            Type handler = game.GetType("DoObjectVignette", true);
            commands["loadPlugin"] = (Action<string>)Delegate.CreateDelegate(typeof(Action<string>),
                Activator.CreateInstance(handler, true),
                handler.GetMethod("SimpleActivatable", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance));
            string argument = null;
            commands["record"] = delegate(string value) { argument = value; };
            game.GetType("AllPlayerTrigger", true).GetMethod("NodeLabel", Static).Invoke(null, null);
            if (!Equals(AppDomain.CurrentDomain.GetData("PluginStarted"), true)) throw new Exception("Plugin did not start.");
            if (argument != "MiXeD argument") throw new Exception("Another startup argument changed.");
            Console.WriteLine("GVK loaded the test plugin and preserved the next command's argument.");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
