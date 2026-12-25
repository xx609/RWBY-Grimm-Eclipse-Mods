using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using BetterCombatRuby;
using UnityEngine;

internal static partial class RecoilTests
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

    static void Activate(Ruby ruby, string name, string id)
    {
        var ability = Bare<AbilityData>();
        ability.CoroutineName = name;
        ability.ID = id;
        var handler = (BaseCharacter.ActivatedAbilityDelegate)Activation.GetValue(ruby);
        handler(ability, null, ruby);
    }

    static void Activate(Ruby ruby, string name)
    {
        Activate(ruby, name, name);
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

    static void OpeningKick()
    {
        Check(RecoilDodge.Supported, "Opening kick support unavailable");
        Ruby ruby = Bare<Ruby>();
        var abilities = Bare<PlayerCharacter.PlayerAbilities>();
        abilities.RangedCombo = new AbilityData[] { Bare<AbilityData>(), Bare<AbilityData>(), Bare<AbilityData>() };
        abilities.RangedCombo[0].ID = "opening";
        abilities.RangedCombo[1].ID = "second";
        abilities.RangedCombo[2].ID = "finisher";
        typeof(PlayerCharacter).GetField("m_playerAbilities", Fields).SetValue(ruby, abilities);
        var action = typeof(BaseCharacter).GetField("m_inAction", Fields);
        var changed = typeof(BaseEntity).GetField("event_OnHitStateChanged", Fields);
        action.SetValue(ruby, true);
        var recoil = new Recoil();
        recoil.Bind(ruby);
        foreach (float multiplier in new float[] { 1f, 3f })
        {
            Activate(ruby, "BasicRanged", "opening");
            Speed.SetValue(ruby, 0f);
            ExtraDistance(recoil, ruby, multiplier, .02f);
            Check(ruby.CanBeDamaged(), "Windup must be vulnerable");
            Speed.SetValue(ruby, -15f);
            for (int i = 0; i < 5; ++i)
            {
                ExtraDistance(recoil, ruby, multiplier, .02f);
                Check(!ruby.CanBeDamaged() && ruby.InAction, "Protection during first 100 ms");
            }
            ExtraDistance(recoil, ruby, multiplier, .02f);
            Check(ruby.CanBeDamaged(), "Protection must expire at 100 ms");
            ExtraDistance(recoil, ruby, multiplier, .02f);
            Check(ruby.CanBeDamaged() && changed.GetValue(ruby) == null, "No refresh during recoil");
            Activate(ruby, "BasicRanged", "second");
            ExtraDistance(recoil, ruby, multiplier, .02f);
            Check(ruby.CanBeDamaged(), "Second BasicRanged must be vulnerable");
            Activate(ruby, "FinalRanged", "finisher");
            ExtraDistance(recoil, ruby, multiplier, .02f);
            Check(ruby.CanBeDamaged(), "Finisher must be vulnerable");
        }

        Activate(ruby, "BasicRanged", "opening");
        ExtraDistance(recoil, ruby, 3f, .02f);
        Activate(ruby, "DodgeLand");
        Check(ruby.CanBeDamaged(), "Released before a replacement ability takes over");
        RecoilDodge.SetHitState(ruby, BaseEntity.HitState.Invincible);
        Activate(ruby, "BasicRanged", "opening");
        ExtraDistance(recoil, ruby, 3f, .02f);
        recoil.Bind(null);
        Check(!ruby.CanBeDamaged(), "Existing invincibility must survive detach");
        RecoilDodge.SetHitState(ruby, BaseEntity.HitState.Vulnerable);
        recoil.Bind(ruby);
        Activate(ruby, "BasicRanged", "opening");
        ExtraDistance(recoil, ruby, 3f, .02f);
        RecoilDodge.SetHitState(ruby, BaseEntity.HitState.Guarded);
        RecoilDodge.SetHitState(ruby, BaseEntity.HitState.Invincible);
        ExtraDistance(recoil, ruby, 3f, .2f);
        Check(!ruby.CanBeDamaged() && changed.GetValue(ruby) == null, "Overlapping game effect owns its hit state");
        RecoilDodge.SetHitState(ruby, BaseEntity.HitState.Vulnerable);

        Activate(ruby, "BasicRanged", "opening");
        ExtraDistance(recoil, ruby, 3f, .02f);
        action.SetValue(ruby, false);
        ExtraDistance(recoil, ruby, 3f, .02f);
        Check(ruby.CanBeDamaged(), "Released on interruption");
        action.SetValue(ruby, true);
        Activate(ruby, "BasicRanged", "opening");
        ExtraDistance(recoil, ruby, 3f, .02f);
        Check(!ruby.CanBeDamaged(), "Fresh combo opens another window");
        recoil.Bind(Bare<Ruby>());
        Check(ruby.CanBeDamaged() && changed.GetValue(ruby) == null, "Released on player change");
        recoil.Bind(ruby);
        int notifications = 0;
        BaseEntity.HitStateChangedDelegate listener = delegate(BaseEntity.HitState before, BaseEntity.HitState after)
        {
            if (before != after && ruby.CurrentHitState == after) notifications++;
        };
        ruby.event_OnHitStateChanged += listener;
        recoil.Dodge.Seconds = .04f;
        Activate(ruby, "BasicRanged", "opening");
        ExtraDistance(recoil, ruby, 3f, .02f);
        Speed.SetValue(ruby, 0f);
        ExtraDistance(recoil, ruby, 3f, .02f);
        Check(!ruby.CanBeDamaged(), "Short window expired early");
        ExtraDistance(recoil, ruby, 3f, .02f);
        Check(ruby.CanBeDamaged() && notifications == 2, "Notify once on start and expiry, even when motion ends");
        ruby.event_OnHitStateChanged -= listener;
        Speed.SetValue(ruby, -15f);
        recoil.Dodge.Seconds = 0f;
        Activate(ruby, "BasicRanged", "opening");
        Check(ExtraDistance(recoil, ruby, 3f, .02f) < 0 && ruby.CanBeDamaged(), "Disable only protection");
        recoil.Bind(null);
        Console.WriteLine("Opening kick, damage eligibility, expiry, interruptions and overlapping protection passed.");
    }

    static void Settings()
    {
        string file = Path.Combine(Path.GetDirectoryName(typeof(RecoilTests).Assembly.Location), "test.ini");
        File.WriteAllText(file, "# Settings\n RecoilMultiplier = 1.75\n");
        Near(RecoilSettings.ReadMultiplier(file), 1.75f, "Custom setting");
        Near(RecoilSettings.ReadDashRecoveryMultiplier(file), .25f, "Dash recovery with an older INI");
        Near(RecoilSettings.ReadInvincibilitySeconds(file), .1f, "Opening kick with an older INI");
        File.WriteAllText(file, "RecoilInvincibilitySeconds=0");
        Near(RecoilSettings.ReadInvincibilitySeconds(file), 0f, "Disable opening protection");
        File.WriteAllText(file, "RecoilInvincibilitySeconds=0.25");
        Near(RecoilSettings.ReadInvincibilitySeconds(file), .25f, "Maximum protection");
        foreach (string invalid in new string[] { "-0.01", "0.26", "NaN", "abc" })
        {
            File.WriteAllText(file, "RecoilInvincibilitySeconds=" + invalid);
            try { RecoilSettings.ReadInvincibilitySeconds(file); }
            catch (FormatException) { continue; }
            throw new Exception("Accepted invincibility " + invalid);
        }
        File.WriteAllText(file, "DashRecoveryMultiplier = 0.5\nRecoilMultiplier=1");
        Near(RecoilSettings.ReadDashRecoveryMultiplier(file), .5f, "Custom dash recovery");
        Near(RecoilSettings.ReadMultiplier(file), 1f, "Independent recoil");
        foreach (string invalid in new string[] { "-0.01", "1.01", "NaN", "abc" })
        {
            File.WriteAllText(file, "DashRecoveryMultiplier=" + invalid);
            try { RecoilSettings.ReadDashRecoveryMultiplier(file); }
            catch (FormatException) { continue; }
            throw new Exception("Accepted dash recovery " + invalid);
        }
        foreach (string invalid in new string[] { "0", "4.01", "NaN", "abc" })
        {
            File.WriteAllText(file, "RecoilMultiplier=" + invalid);
            try { RecoilSettings.ReadMultiplier(file); }
            catch (FormatException) { continue; }
            throw new Exception("Accepted " + invalid);
        }
        Console.WriteLine("Recoil, opening kick and dash recovery settings passed.");
    }

    public static int Main()
    {
        try
        {
            Settings();
            Shots();
            OpeningKick();
            TaggedShots();
            DashMovement();
            UltimateDamage();
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
