using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using BetterCombatRuby;
using UnityEngine;

internal static class RecoilTests
{
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static readonly FieldInfo Activation = typeof(BaseCharacter).GetField("event_OnAbilityActivated", Fields);
    static readonly FieldInfo Speed = typeof(BaseCharacter).GetField("m_smoothPushSpeed", Fields);

    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static void Near(float actual, float expected, string message)
    {
        Check(Math.Abs(actual - expected) < .00001f, message + " got " + actual + ", expected " + expected);
    }

    // Exercise managed fields and events without running Unity's native constructors.
    static T Bare<T>()
    {
        return (T)FormatterServices.GetUninitializedObject(typeof(T));
    }

    static void Activate(Ruby ruby, string name)
    {
        var ability = Bare<AbilityData>();
        ability.CoroutineName = name;
        var handler = (BaseCharacter.ActivatedAbilityDelegate)Activation.GetValue(ruby);
        handler(ability, null, ruby);
    }

    // Read the actual movement accumulator used by BaseCharacter.Update.
    static float ExtraDistance(Recoil recoil, Ruby ruby, float multiplier, float step)
    {
        var motion = typeof(BaseCharacter).GetField("m_characterControlledMotion", Fields);
        motion.SetValue(ruby, new Vector3(.25f, -.5f, 0f));
        bool queued = recoil.Apply(new Vector3(0f, .1f, 1f), multiplier, step);
        Vector3 result = (Vector3)motion.GetValue(ruby);
        Check(queued == (result.z < 0), "Recoil confirmation must match queued movement");
        Near(result.x, .25f, "Preserve lateral movement");
        Near(result.y, -.5f, "Preserve vertical movement");
        return result.z;
    }

    static void Shots()
    {
        Check(Recoil.Supported, "Game push field unavailable");
        string folder = Path.GetDirectoryName(typeof(BetterCombatRubyPlugin).Assembly.Location);
        float installed = RecoilSettings.ReadMultiplier(Path.Combine(folder, "BetterCombatRuby.ini"));
        Near(installed, 3f, "Reinstalled project multiplier");
        var recoil = new Recoil();
        Ruby ruby = Bare<Ruby>();
        var action = typeof(BaseCharacter).GetField("m_inAction", Fields);
        var hit = typeof(BaseCharacter).GetField("<IsHit>k__BackingField", Fields);
        action.SetValue(ruby, true);
        recoil.Bind(ruby);
        recoil.Bind(ruby);
        Check(((Delegate)Activation.GetValue(ruby)).GetInvocationList().Length == 1, "Duplicate subscription");
        Speed.SetValue(ruby, -15f);
        Near(ExtraDistance(recoil, ruby, 1.5f, .02f), 0, "Before shooting");
        foreach (string attack in new string[] { "BasicRanged", "FinalRanged" })
        {
            Check(typeof(Ruby).GetMethod(attack, Fields) != null, "Missing ranged attack " + attack);
            Activate(ruby, attack);
            foreach (float step in new float[] { .01f, .02f, 1f / 30f })
            foreach (float speed in new float[] { -1f, -15f, -7.25f, -2f, 0f, 5f })
            {
                Speed.SetValue(ruby, speed);
                float extra = ExtraDistance(recoil, ruby, 1.5f, step);
                Near(speed * step + extra, speed * step * (speed < 0 ? 1.5f : 1f), attack);
                Near(ExtraDistance(recoil, ruby, 1f, step), 0, "Original strength");
                float fromInstall = ExtraDistance(recoil, ruby, installed, step);
                Near(speed * step + fromInstall, speed * step * (speed < 0 ? 3f : 1f), "Installed " + attack);
                Near((float)Speed.GetValue(ruby), speed, "Unmodified native push");
            }
        }
        Speed.SetValue(ruby, -10f);
        foreach (string name in new string[] { "LightCombo_03", "HeavyCombo_00", "DodgeAir", "Crescendo" })
        {
            Activate(ruby, "BasicRanged");
            Activate(ruby, name);
            Near(ExtraDistance(recoil, ruby, 2f, .02f), 0, name);
        }
        Activate(ruby, "BasicRanged");
        hit.SetValue(ruby, true);
        Near(ExtraDistance(recoil, ruby, 2f, .02f), 0, "Hit interruption");
        hit.SetValue(ruby, false);
        Near(ExtraDistance(recoil, ruby, 2f, .02f), 0, "No residual recoil after hit");
        Activate(ruby, "FinalRanged");
        action.SetValue(ruby, false);
        Near(ExtraDistance(recoil, ruby, 2f, .02f), 0, "End of action");
        action.SetValue(ruby, true);
        Activate(ruby, "BasicRanged");
        Near(ExtraDistance(recoil, ruby, 2f, .02f), -.2f, "New shot");
        var replacement = Bare<Ruby>();
        recoil.Bind(replacement);
        Check(!recoil.Shooting, "Recoil leaked to a new player");
        Check(Activation.GetValue(ruby) == null, "Old event still subscribed");
        recoil.Bind(null);
        Check(Activation.GetValue(replacement) == null, "Player event still subscribed");
        Near(ExtraDistance(recoil, ruby, 2f, .02f), 0, "Detached");
        Console.WriteLine("Ruby events, both ranged attacks, scaling, interruptions and detach passed.");
    }

    static void Settings()
    {
        string file = Path.Combine(Path.GetDirectoryName(typeof(RecoilTests).Assembly.Location), "test.ini");
        File.WriteAllText(file, "# Settings\n RecoilMultiplier = 1.75\n");
        Near(RecoilSettings.ReadMultiplier(file), 1.75f, "Custom setting");
        foreach (string invalid in new string[] { "0", "4.01", "NaN", "abc" })
        {
            File.WriteAllText(file, "RecoilMultiplier=" + invalid);
            try { RecoilSettings.ReadMultiplier(file); }
            catch (FormatException) { continue; }
            throw new Exception("Accepted " + invalid);
        }
        Console.WriteLine("Recoil settings passed.");
    }

    private static void TestStartupChoice()
    {
        string file = Path.Combine(Path.GetDirectoryName(typeof(RecoilTests).Assembly.Location), "toggle-test.txt");
        const string load = "/loadPlugin BetterCombatRubyPlugin.dll";
        const string others = "/loadPlugin BetterControllerPlugin.dll\n/record MiXeD argument\n" +
            "/loadPlugin BetterCombatRubyPluginExtra.dll\n/loadPlugin HoldToSprintPlugin.dll";

        File.WriteAllText(file, load + "\n\n\n\n\n\n" + others + "\n  loadPlugin BetterCombatRubyPlugin  ");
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
        Console.WriteLine("BetterCombatRuby startup choices passed.");
    }

    public static int Main()
    {
        try { TestStartupChoice(); Settings(); Shots(); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
