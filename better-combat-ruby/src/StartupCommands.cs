using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

// Each plugin ships independently. GVK discovers disabled DLLs in Plugins
// and uses StartUpCommands.txt to decide which ones to start on launch.
internal static class StartupCommands
{
    private static readonly string Name = typeof(StartupCommands).Assembly.GetName().Name;

    // Only GVK's explicit Start/Stop callbacks change the saved choice.
    // Unity also runs OnDisable during shutdown, when the choice must stay put.
    internal static void Save(bool enabled)
    {
        try { Update(Path.Combine(Application.dataPath, "StartUpCommands.txt"), enabled); }
        catch (Exception error)
        {
            Debug.LogWarning("[" + Name + "] Could not save startup choice. " + error.Message);
        }
    }

    internal static void Update(string path, bool enabled)
    {
        bool exists = File.Exists(path);
        Encoding encoding = new UTF8Encoding(false, true);
        string text = "";
        if (exists)
        {
            using (var reader = new StreamReader(path, encoding, true))
            {
                text = reader.ReadToEnd();
                encoding = reader.CurrentEncoding;
            }
        }

        string command = "/loadPlugin " + Name + ".dll";
        var load = new Regex(@"^[ \t]*/?loadPlugin[ \t]+" + Regex.Escape(Name) + @"(?:\.dll)?[ \t]*(?:\r?\n|\z)",
            RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        MatchCollection matches = load.Matches(text);
        if (enabled && matches.Count == 1 && matches[0].Value.Trim() == command && HasCommandPrefix(text)) return;
        if (!enabled && matches.Count == 0) return;

        string next = load.Replace(text, "");
        if (enabled) next = command + (text.Contains("\n") && !text.Contains("\r\n") ? "\n" : "\r\n") + next;
        else if (!HasCommandPrefix(next)) next = next.TrimStart();

        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, next, encoding);
            if (exists) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    // GVK skips the whole file unless a letter appears in the first six characters.
    private static bool HasCommandPrefix(string text)
    {
        return Regex.IsMatch(text, @"\A[^a-zA-Z]{0,5}[a-zA-Z]");
    }
}
