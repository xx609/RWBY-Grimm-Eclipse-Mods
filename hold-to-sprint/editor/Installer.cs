using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace HoldToSprint
{
    // Shared by the editor and the installation tests. Never write to Managed.
    public static class Installer
    {
        private const string Plugin = "HoldToSprintPlugin.dll";
        private const string Description = "HoldToSprintPlugin_description.txt";
        private const string Link = "HoldToSprint.project";
        private const string UnpatchedGVK = "39C0AF373499E12356C32CCE649E20EB538CFC5010905DAF05BC22655D2FBD53";

        private static string Hash(string file)
        {
            using (var stream = File.OpenRead(file))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        }

        public static string Apply(string project, string game, bool remove)
        {
            if (string.IsNullOrEmpty(game)) throw new ArgumentException("Choose the RWBY_GE folder.");
            string data = Path.Combine(Path.GetFullPath(game), "rwby-ge_Data");
            string plugins = Path.Combine(data, "Plugins");
            string assembly = Path.Combine(data, "Managed", "Assembly-CSharp.dll");
            string commands = Path.Combine(data, "StartUpCommands.txt");
            if (!File.Exists(assembly) || !Directory.Exists(plugins))
                throw new IOException("Choose the RWBY_GE folder containing rwby-ge_Data.");
            if (Process.GetProcessesByName("rwby-ge").Length != 0)
                throw new IOException("Close RWBY before installing or removing the plugin.");

            string[] old = File.Exists(commands) ? File.ReadAllLines(commands) : new string[0];
            var keep = new List<string>();
            foreach (var line in old)
                if (!Regex.IsMatch(line, @"^\s*/?loadPlugin\s+HoldToSprintPlugin(\.dll)?\s*$", RegexOptions.IgnoreCase))
                    keep.Add(line);
            if (remove)
            {
                if (old.Length != keep.Count) File.WriteAllLines(commands, keep.ToArray());
                foreach (var file in new string[] { Plugin, Description, Link })
                    File.Delete(Path.Combine(plugins, file));
                return "Hold to Sprint removed. Your project settings are preserved.";
            }

            if (!File.Exists(Path.Combine(data, "Managed", "gvkModAPI.dll")))
                throw new IOException("This plugin requires the GVK mod loader.");
            string config = Path.Combine(Path.GetFullPath(project), "HoldToSprint.ini");
            string source = Path.Combine(project, "dist", "Plugins");
            string[] files = { Plugin, Description };
            if (!File.Exists(config)) throw new IOException("Missing " + config);
            foreach (var name in files)
                if (!File.Exists(Path.Combine(source, name))) throw new IOException("Missing " + Path.Combine(source, name));

            bool manual = Hash(assembly) == UnpatchedGVK;
            bool updating = File.Exists(Path.Combine(plugins, Plugin));
            foreach (var name in files)
            {
                string src = Path.Combine(source, name);
                string dst = Path.Combine(plugins, name);
                File.Copy(src, dst, true);
                if (Hash(src) != Hash(dst)) throw new IOException("Copy failed for " + name);
            }
            File.WriteAllText(Path.Combine(plugins, Link), config);
            if (manual) return "Installed. This GVK build needs /loadPlugin HoldToSprintPlugin.dll after each launch.";
            if (updating)
                return old.Length == keep.Count
                    ? "Updated. Hold to Sprint is still off. Turn it on in the GVK Plugins menu."
                    : "Updated. Hold to Sprint is still on.";

            // GVK checks the first six characters for a command.
            string load = "/loadPlugin " + Plugin;
            if (keep.Count > 0 && Regex.IsMatch(keep[0], @"^\s{0,3}/?[a-zA-Z]")) keep.Add(load);
            else keep.Insert(0, load);
            File.WriteAllLines(commands, keep.ToArray());
            return "Installed. Launch RWBY normally and hold Dodge while moving.";
        }
    }
}
