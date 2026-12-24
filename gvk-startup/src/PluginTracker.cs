using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace GvkStartup
{
    internal sealed class PluginTracker
    {
        private readonly Dictionary<string, bool> states;
        private readonly Dictionary<string, Type> loaded;
        private readonly Dictionary<string, bool> saved = new Dictionary<string, bool>();
        private readonly string commands, folder;

        internal PluginTracker(string dataPath)
        {
            commands = Path.Combine(dataPath, "StartUpCommands.txt");
            folder = Path.GetFullPath(Path.Combine(dataPath, "Plugins"));
            // These are GVK 1.9.0c's menu flags and discovered entry points.
            // A menu visit adds false flags for every DLL, even unloaded ones.
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Type menu = typeof(PlayerInput).Assembly.GetType("PodsPressDrag", true);
            states = (Dictionary<string, bool>)menu.GetField("LevelsStartSpline", flags).GetValue(null);
            loaded = (Dictionary<string, Type>)menu.GetField("ToContains", flags).GetValue(null);
        }

        internal void Sync()
        {
            // The dictionaries are updated on the Unity thread. Only a change
            // needs reflection on a plugin type or access to the startup file.
            foreach (KeyValuePair<string, Type> entry in loaded)
            {
                bool enabled, previous;
                if (entry.Value == null || !states.TryGetValue(entry.Key, out enabled)) continue;
                if (saved.TryGetValue(entry.Key, out previous) && previous == enabled) continue;

                string path = entry.Value.Assembly.Location;
                // GVK's /loadPlugin command looks directly under Plugins.
                if (string.Equals(Path.GetDirectoryName(path), folder, StringComparison.OrdinalIgnoreCase))
                    StartupCommands.Update(commands, Path.GetFileName(path), enabled);
                saved[entry.Key] = enabled;
            }
        }
    }
}
