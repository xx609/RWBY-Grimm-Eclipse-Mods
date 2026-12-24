using System;
using System.Reflection;

namespace BetterCombatRuby
{
    internal sealed class ShotTag
    {
        internal const float Duration = 1.5f;
        // OnTriggerEnter uses m_attack for the collider it struck. Splash and
        // electric chains have their own attacks, even on the same physics tick.
        private static readonly FieldInfo DirectAttack = typeof(Projectile).GetField(
            "m_attack", BindingFlags.Instance | BindingFlags.NonPublic);
        private Attack pending;
        private float expires;
        internal GrimmCharacter Enemy { get; private set; }
        internal static bool Supported
        {
            get { return DirectAttack != null && DirectAttack.FieldType == typeof(Attack); }
        }

        internal bool Observe(AbilityData ability)
        {
            if (ReferenceEquals(ability, null) || ability.CoroutineName != "FinalRanged") return false;
            Projectile bullet = ability.PrimaryProjectile;
            pending = ReferenceEquals(bullet, null) ? null : (Attack)DirectAttack.GetValue(bullet);
            return true;
        }

        internal bool Hit(BaseEntity victim, HitInfo hit, float now)
        {
            if (ReferenceEquals(pending, null) || ReferenceEquals(hit, null) ||
                (!ReferenceEquals(hit, pending.HitInfo) && !ReferenceEquals(hit, pending.CriticalHitInfo)))
                return false;

            pending = null;
            Enemy = victim as GrimmCharacter;
            if (ReferenceEquals(Enemy, null) || !Enemy.IsAlive) { Clear(); return false; }
            expires = now + Duration;
            return true;
        }

        internal float Remaining(float now)
        {
            return ReferenceEquals(Enemy, null) ? 0f : Math.Max(0f, expires - now);
        }

        internal GrimmCharacter Take(float now)
        {
            GrimmCharacter result = Remaining(now) > 0f ? Enemy : null;
            Clear();
            return result;
        }

        internal void Clear()
        {
            pending = null;
            Enemy = null;
        }
    }
}
