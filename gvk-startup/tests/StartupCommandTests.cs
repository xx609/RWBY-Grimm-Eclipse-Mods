using System;
using System.IO;

internal static class StartupCommandTests
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("Failed: " + message);
    }

    internal static void Run(string plugin)
    {
        string file = Path.Combine(Path.GetDirectoryName(typeof(StartupCommandTests).Assembly.Location), "toggle-test.txt");
        string load = "/loadPlugin " + plugin + ".dll";
        string others = "/loadPlugin AnotherPlugin.dll\n/record MiXeD argument\n" +
            "/loadPlugin " + plugin + "Extra.dll\n/loadPlugin ThirdPlugin.dll";

        File.WriteAllText(file, load + "\n\n\n\n\n\n" + others + "\n  loadPlugin " + plugin + "  ");
        StartupCommands.Update(file, plugin + ".dll", false);
        StartupCommands.Update(file, plugin + ".dll", false);
        Check(File.ReadAllText(file) == others + "\n", "disable removes only this plugin, including duplicate commands");
        StartupCommands.Update(file, plugin + ".dll", true);
        StartupCommands.Update(file, plugin + ".dll", true);
        Check(File.ReadAllText(file) == load + "\n" + others + "\n", "enable once and keep other commands");

        File.WriteAllText(file, others + "\r\n" + load);
        StartupCommands.Update(file, plugin + ".dll", true);
        Check(File.ReadAllText(file) == others + "\r\n" + load, "normal start leaves the command order intact");
        File.Delete(file);
        StartupCommands.Update(file, plugin + ".dll", true);
        Check(File.ReadAllText(file).Trim() == load, "enable with no startup file");
        StartupCommands.Update(file, plugin + ".dll", false);
        Check(File.ReadAllText(file) == "", "last plugin can be disabled");
        StartupCommands.Update(file, plugin + ".dll", true);
        Check(File.ReadAllText(file).Trim() == load, "enable again after all plugins were disabled");
        Console.WriteLine(plugin + " startup choices passed.");
    }
}
