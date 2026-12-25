using System;
using System.Reflection;

namespace BetterCombatRuby
{
    internal sealed class RecoilDodge
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo HitState = typeof(BaseEntity).GetField("m_hitState", Private);
        private static readonly FieldInfo StateChanged = typeof(BaseEntity).GetField("event_OnHitStateChanged", Private);
        private bool pending;
        private Ruby owner;
        private float remaining;

        internal float Seconds = RecoilSettings.DefaultInvincibilitySeconds;
        internal static bool Supported
        {
            get
            {
                return RubyLoadout.Supported && HitState != null && HitState.FieldType == typeof(BaseEntity.HitState)
                    && StateChanged != null && StateChanged.FieldType == typeof(BaseEntity.HitStateChangedDelegate);
            }
        }

        // GVK 1.9.0c has invalid parameter metadata for SetCurrentHitState.
        // Mirror its two operations so Mono can notify listeners without invoking it by reflection.
        internal static void SetHitState(Ruby ruby, BaseEntity.HitState next)
        {
            BaseEntity.HitState previous = ruby.CurrentHitState;
            if (previous == next) return;
            HitState.SetValue(ruby, next);
            var notify = (BaseEntity.HitStateChangedDelegate)StateChanged.GetValue(ruby);
            if (notify == null) return;
            // A failing listener must not stop the coroutine that expires protection.
            try { notify(previous, next); }
            catch (Exception error) { UnityEngine.Debug.LogException(error); }
        }

        internal void Arm(Ruby ruby, AbilityData shot)
        {
            if (Seconds <= 0f || !Supported) return;
            // The first two shots use BasicRanged. The ability is looked up again by ID
            // on activation, so match the equipped first slot across that lookup.
            PlayerCharacter.PlayerAbilities abilities = RubyLoadout.Read(ruby);
            if (abilities == null || abilities.RangedCombo == null || abilities.RangedCombo.Length == 0) return;
            AbilityData first = abilities.RangedCombo[0];
            pending = !ReferenceEquals(first, null) && !string.IsNullOrEmpty(first.ID) && first.ID == shot.ID;
        }

        internal void Tick(Ruby ruby, float speed, float step)
        {
            if (!ReferenceEquals(owner, null))
            {
                remaining -= step;
                if (remaining <= .000001f) Reset();
                return;
            }
            if (!pending || speed >= 0f) return;
            pending = false;
            if (ruby.CurrentHitState != BaseEntity.HitState.Vulnerable) return;

            // Use the dodge hit state alone. SetDodge also cancels the attack.
            owner = ruby;
            remaining = Seconds;
            ruby.event_OnHitStateChanged += OnHitStateChanged;
            SetHitState(ruby, BaseEntity.HitState.Invincible);
        }

        private void OnHitStateChanged(BaseEntity.HitState previous, BaseEntity.HitState current)
        {
            // Another effect took over. Relinquish the timer even if that
            // effect grants its own invincibility before the next fixed tick.
            if (current != BaseEntity.HitState.Invincible && !ReferenceEquals(owner, null)) Detach();
        }

        private void Detach()
        {
            owner.event_OnHitStateChanged -= OnHitStateChanged;
            owner = null;
        }

        internal void Reset()
        {
            pending = false;
            Ruby ruby = owner;
            if (ReferenceEquals(ruby, null)) return;
            Detach();
            if (ruby.IsAlive && ruby.CurrentHitState == BaseEntity.HitState.Invincible)
                SetHitState(ruby, BaseEntity.HitState.Vulnerable);
        }
    }
}
