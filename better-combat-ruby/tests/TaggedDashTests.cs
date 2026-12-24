using System;
using System.Collections.Generic;
using System.Reflection;
using BetterCombatRuby;
using UnityEngine;

internal static partial class RecoilTests
{
    static void TaggedShots()
    {
        Check(TaggedDash.Supported, "Required Ruby attack members missing");
        var direct = Bare<Attack>();
        direct.HitInfo = Bare<HitInfo>();
        direct.CriticalHitInfo = Bare<HitInfo>();
        var splash = Bare<Attack>();
        splash.HitInfo = Bare<HitInfo>();
        var chain = Bare<Attack>();
        chain.HitInfo = Bare<HitInfo>();
        direct.HitInfo.ChainAttack = chain;
        var bullet = Bare<Projectile>();
        typeof(Projectile).GetField("m_attack", Fields).SetValue(bullet, direct);
        typeof(Projectile).GetField("m_aoeSplashAttack", Fields).SetValue(bullet, splash);
        var shot = Bare<AbilityData>();
        shot.PrimaryProjectile = bullet;
        var victim = Bare<Beowolf>();
        var other = Bare<Ursa>();
        var tag = new ShotTag();
        foreach (string ability in new string[] { "BasicRanged", "BasicRanged", "LightCombo_03" })
        {
            shot.CoroutineName = ability;
            Check(!tag.Observe(shot) && !tag.Hit(other, direct.HitInfo, 0f), "Unexpected tag from " + ability);
        }
        shot.CoroutineName = "FinalRanged";
        Check(tag.Observe(shot) && ReferenceEquals(tag.Enemy, null), "Aiming or missing must not tag");
        Check(!tag.Hit(other, splash.HitInfo, 1f), "Splash granted a tag");
        Check(!tag.Hit(other, chain.HitInfo, 1f), "Electric chain granted a tag");
        Check(tag.Hit(victim, direct.HitInfo, 2f), "Direct hit missing");
        Check(!tag.Hit(other, direct.HitInfo, 2.1f), "A second hit stole the tag");
        Near(tag.Remaining(2f), 1.5f, "Timer starts on impact");
        Check(ReferenceEquals(tag.Take(3.499f), victim), "Wrong enemy or tag expired early");
        Check(ReferenceEquals(tag.Take(3.499f), null), "Tag reused");
        tag.Observe(shot);
        Check(tag.Hit(victim, direct.CriticalHitInfo, 4f), "Direct critical hit missing");
        Near(tag.Remaining(5.5f), 0f, "Tag timeout");
        Check(ReferenceEquals(tag.Take(5.5f), null), "Expired tag activated a dash");
        tag.Observe(shot);
        tag.Clear();
        Check(!tag.Hit(victim, direct.HitInfo, 6f), "Pending shot survived unbind");
        tag.Observe(shot);
        typeof(BaseEntity).GetField("m_isDead", Fields).SetValue(victim, true);
        Check(!tag.Hit(victim, direct.HitInfo, 6f), "Dead target tagged");

        // Bind the mechanic without any recoil listener, as at 1x.
        var dash = new TaggedDash();
        var ruby = Bare<Ruby>();
        var replacement = Bare<Ruby>();
        var hit = typeof(BaseEntity).GetField("event_OnHit", Fields);
        dash.Bind(ruby);
        dash.Bind(ruby);
        Check(((Delegate)hit.GetValue(ruby)).GetInvocationList().Length == 1, "Duplicate hit callback");
        Check(((Delegate)Activation.GetValue(ruby)).GetInvocationList().Length == 1, "Duplicate ability callback");
        ((BaseCharacter.ActivatedAbilityDelegate)Activation.GetValue(ruby))(shot, other, ruby);
        Check(!dash.Tagged, "Tagged the auto-aim target");
        dash.Bind(replacement);
        Check(hit.GetValue(ruby) == null && Activation.GetValue(ruby) == null, "Old player still subscribed");
        dash.Bind(null);
        Check(hit.GetValue(replacement) == null && Activation.GetValue(replacement) == null, "Disable leaked callbacks");
        Console.WriteLine("Direct finisher, splash/chain exclusion, expiry, consumption and player replacement passed.");
    }

    static void DashMovement()
    {
        var ruby = Bare<Ruby>();
        var motion = typeof(BaseCharacter).GetField("m_characterControlledMotion", Fields);
        Vector3 front = new Vector3(0f, 0f, 1f);
        foreach (Vector3 start in new Vector3[] { front * 12f, -front * 8f, new Vector3(9f, 4f, 0f) })
        {
            Vector3 offset = start;
            bool arrived = false;
            for (int i = 0; i < 60 && !arrived; ++i)
            {
                motion.SetValue(ruby, Vector3.zero);
                arrived = TaggedDash.MoveToFront(ruby, offset, front, 1.5f, .5f);
                Vector3 request = (Vector3)motion.GetValue(ruby);
                Check(request.magnitude <= .50001f, "Dash overshot its step");
                if (arrived) Near(request.magnitude, 0f, "Still moving on arrival");
                offset += request;
                Check(new Vector3(offset.x, 0f, offset.z).magnitude > 1.2f, "Moved through enemy");
            }
            Check(arrived && (offset - front * 1.5f).magnitude <= .21f, "Failed to reach the enemy's front");
            Check(!TaggedDash.MoveToFront(ruby, offset, Vector3.right, 1.5f, .5f), "Ignored enemy rotation");
        }
        Check(!TaggedDash.MoveToFront(ruby, front * 8f, front, 1.5f, 15f), "Cast before motion was resolved");
        Check(!TaggedDash.MoveToFront(ruby, front * 8f, front, 1.5f, 15f), "Cast despite a blocked dash");
        Console.WriteLine("Ground, air and rear approach, turning target and blocked movement passed.");
    }

    // Only Unity's native instantiate/destroy are stand-ins. Use the game's
    // actual database lookup and the same shared attack layout as Crescendo.
    static ScriptableObject CloneAsset(ScriptableObject asset)
    {
        return (ScriptableObject)typeof(object).GetMethod("MemberwiseClone", Fields).Invoke(asset, null);
    }

    static void UltimateDamage()
    {
        var database = Bare<GameplayDatabase>();
        database.AbilityDataDatabase = Bare<AbilityDataDatabase>();
        database.HitInfo = Bare<HitInfoDatabase>();
        var original = Bare<AbilityData>();
        original.ID = "equipped";
        original.CoroutineName = "Crescendo";
        original.SpecialCost = 1;
        original.CooldownSeconds = .6f;
        original.PrimaryAttack = Bare<Attack>();
        var hit = original.PrimaryAttack.HitInfo = Bare<HitInfo>();
        hit.ID = "base";
        hit.baseDamage = 600f;
        hit.GuardDamage = 100;
        var final = Bare<Attack>();
        final.HitInfo = Bare<HitInfo>();
        final.HitInfo.ID = "final";
        final.HitInfo.baseDamage = 400f;
        database.AbilityDataDatabase.SetData(new AbilityData[] { original });
        database.HitInfo.SetData(new HitInfo[] { hit, final.HitInfo });
        var destroyed = new List<ScriptableObject>();
        var cast = new DashUltimate(CloneAsset, destroyed.Add);
        foreach (Attack secondary in new Attack[] { null, original.PrimaryAttack, final })
        {
            original.SecondaryAttack = secondary;
            original.FullChargeTimeSeconds = ReferenceEquals(secondary, null) ? 0f : .3f;
            hit.baseDamage = ReferenceEquals(secondary, null) ? 600f : 260f;
            float before = hit.baseDamage;
            AbilityData copy = cast.Prepare(original, database, RecoilSettings.DefaultDashRecoveryMultiplier);
            Check(ReferenceEquals(database.AbilityDataDatabase.Find(copy.ID), copy), "Cast ID missing");
            Check(copy.SpecialCost == 0 && original.SpecialCost == 1 && copy.CoroutineName == "Crescendo", "Cost or ability changed");
            Near(copy.CooldownSeconds, .15f, "Dash recovery");
            Near(database.AbilityDataDatabase.Find(original.ID).CooldownSeconds, .6f, "Paid recovery during dash");
            Near(copy.FullChargeTimeSeconds, original.FullChargeTimeSeconds, "Wrong ultimate variant");
            string id = copy.PrimaryAttack.HitInfo.ID;
            Near(database.HitInfo.Find(id).baseDamage, before * .1f, "Primary damage");
            Check(copy.PrimaryAttack.HitInfo.GuardDamage == 10 && hit.GuardDamage == 100, "Guard damage");
            if (!ReferenceEquals(secondary, null))
                Near(database.HitInfo.Find(copy.SecondaryAttack.HitInfo.ID).baseDamage,
                    secondary.HitInfo.baseDamage * .1f, "Final damage");
            Near(database.HitInfo.Find(hit.ID).baseDamage, before, "Paid ultimate was modified");
            Near(final.HitInfo.baseDamage, 400f, "Paid final hit was modified");
            cast.Release();
            cast.Release();
            Near(database.AbilityDataDatabase.Find(original.ID).CooldownSeconds, .6f, "Paid recovery after dash");
            Check(ReferenceEquals(database.AbilityDataDatabase.Find(copy.ID), null) &&
                ReferenceEquals(database.HitInfo.Find(id), null), "Temporary entries survived cleanup");
            Check(destroyed.Count == (ReferenceEquals(secondary, final) ? 5 : 3), "Leaked temporary assets");
            destroyed.Clear();
        }
        Near(cast.Prepare(original, database, .5f).CooldownSeconds, .3f, "Custom dash recovery");
        cast.Release();
        Near(original.CooldownSeconds, .6f, "Custom recovery changed the equipped ultimate");
        Console.WriteLine("Free Crescendo, 10% single and multi-hit damage, shorter recovery, normal cast isolation and cleanup passed.");
    }
}
