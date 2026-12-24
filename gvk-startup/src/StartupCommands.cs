using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

// Used both in game and by the installer. GVK identifies the DLL by its
// filename, which can differ from the assembly name and the menu label.
public static class StartupCommands
{
    public static void Update(string path, string filename, bool enabled)
    {
        if (string.IsNullOrEmpty(filename) || Path.GetFileName(filename) != filename ||
            !filename.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
            filename.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("Expected a plugin DLL filename.", "filename");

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

        string command = "/loadPlugin " + filename;
        var load = new Regex(@"^[ \t]*/?loadPlugin[ \t]+" + Regex.Escape(Path.GetFileNameWithoutExtension(filename)) + @"(?:\.dll)?[ \t]*(?:\r?\n|\z)",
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
