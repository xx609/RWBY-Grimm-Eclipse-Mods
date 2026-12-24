using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BetterCombatRuby
{
    // UseAbility and Damage both look up the supplied ID again. Give only
    // this cast temporary database entries, leaving the equipped assets alone.
    internal sealed class DashUltimate
    {
        private readonly List<ScriptableObject> copies = new List<ScriptableObject>();
        private readonly Func<ScriptableObject, ScriptableObject> instantiate;
        private readonly Action<ScriptableObject> destroy;
        private List<AbilityData> abilities;
        private List<HitInfo> hits;
        internal AbilityData Ability { get; private set; }

        internal DashUltimate() : this(Object.Instantiate<ScriptableObject>, Object.Destroy) { }

        internal DashUltimate(Func<ScriptableObject, ScriptableObject> instantiate, Action<ScriptableObject> destroy)
        {
            this.instantiate = instantiate;
            this.destroy = destroy;
        }

        private T Copy<T>(T source) where T : ScriptableObject
        {
            T copy = (T)instantiate(source);
            copies.Add(copy);
            return copy;
        }

        private static void Scale(HitInfo hit)
        {
            hit.baseDamage *= .1f;
            hit.FullShieldHealthDamage = (int)Math.Round(hit.FullShieldHealthDamage * .1);
            hit.PartialShieldHealthDamage = (int)Math.Round(hit.PartialShieldHealthDamage * .1);
            hit.NoShieldHealthDamage = (int)Math.Round(hit.NoShieldHealthDamage * .1);
            hit.GuardDamage = (int)Math.Round(hit.GuardDamage * .1);
        }

        private HitInfo CopyHit(HitInfo source)
        {
            if (ReferenceEquals(source, null)) return null;
            HitInfo hit = Copy(source);
            hit.ID = "BetterCombatRuby.Dash." + source.ID + "." + hit.GetInstanceID();
            Scale(hit);
            hits.Add(hit);
            return hit;
        }

        private Attack CopyAttack(Attack source)
        {
            if (ReferenceEquals(source, null)) return null;
            Attack attack = Copy(source);
            attack.HitInfo = CopyHit(source.HitInfo);
            attack.CriticalHitInfo = CopyHit(source.CriticalHitInfo);
            return attack;
        }

        internal AbilityData Prepare(AbilityData equipped, GameplayDatabase database, float recoveryMultiplier)
        {
            abilities = (List<AbilityData>)database.AbilityDataDatabase.GetData();
            hits = (List<HitInfo>)database.HitInfo.GetData();
            Ability = Copy(equipped);
            Ability.ID = "BetterCombatRuby.Dash." + equipped.ID + "." + Ability.GetInstanceID();
            Ability.SpecialCost = 0;
            // The game waits this long after Crescendo finishes all its hits.
            Ability.CooldownSeconds *= recoveryMultiplier;
            Ability.PrimaryAttack = CopyAttack(equipped.PrimaryAttack);
            // Upgraded Crescendo uses the primary twice and the secondary once.
            Ability.SecondaryAttack = ReferenceEquals(equipped.SecondaryAttack, equipped.PrimaryAttack)
                ? Ability.PrimaryAttack : CopyAttack(equipped.SecondaryAttack);
            abilities.Add(Ability);
            return Ability;
        }

        internal void Release()
        {
            foreach (ScriptableObject copy in copies)
            {
                if (copy is AbilityData) abilities.Remove((AbilityData)copy);
                if (copy is HitInfo) hits.Remove((HitInfo)copy);
                destroy(copy);
            }
            copies.Clear();
            abilities = null;
            hits = null;
            Ability = null;
        }
    }
}
