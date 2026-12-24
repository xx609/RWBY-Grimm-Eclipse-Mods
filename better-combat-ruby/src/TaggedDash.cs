using System;
using System.Reflection;
using UnityEngine;

namespace BetterCombatRuby
{
    internal sealed class TaggedDash
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo Loadout = typeof(PlayerCharacter).GetField("m_playerAbilities", Private);
        private static readonly FieldInfo PushDirection = typeof(BaseCharacter).GetField("m_pushDirection", Private);
        private static readonly MethodInfo ShootFX = typeof(PlayerCharacter).GetMethod("ShootFX", Private);
        private static readonly MethodInfo FireBullet = typeof(PlayerCharacter).GetMethod("FireBullet", Private);
        private static readonly MethodInfo RevertHitState = typeof(BaseEntity).GetMethod("RevertToDefaultHitState", Private);
        private readonly ShotTag tag = new ShotTag();
        private readonly DashUltimate ultimate = new DashUltimate();
        private Ruby player;
        private GrimmCharacter target;
        private AbilityData shot, special;
        private bool finisher, loggedTag, loggedCast;
        private float fireAt, speed, clearance;

        internal static bool Supported
        {
            get { return ShotTag.Supported && Loadout != null && PushDirection != null &&
                ShootFX != null && FireBullet != null && RevertHitState != null; }
        }
        internal float RecoveryMultiplier = RecoilSettings.DefaultDashRecoveryMultiplier;
        internal bool Tagged { get { return !ReferenceEquals(tag.Enemy, null); } }
        internal bool Moving { get { return !ReferenceEquals(target, null); } }
        private bool Casting { get { return !ReferenceEquals(ultimate.Ability, null); } }

        internal void Bind(Ruby current)
        {
            if (!Supported || ReferenceEquals(player, current)) return;
            if (!ReferenceEquals(player, null))
            {
                player.event_OnAbilityActivated -= OnAbility;
                player.event_OnHit -= OnHit;
                Reset();
            }
            player = current;
            if (!ReferenceEquals(player, null))
            {
                player.event_OnAbilityActivated += OnAbility;
                player.event_OnHit += OnHit;
            }
        }

        private void OnAbility(AbilityData ability, BaseEntity aim, BaseEntity caster)
        {
            if (!ReferenceEquals(caster, player)) return;
            // A replacement action owns the player now. Never cancel it.
            if (Moving) EndDash();
            if (Casting && !ReferenceEquals(ability, ultimate.Ability)) ultimate.Release();
            finisher = tag.Observe(ability);
        }

        private void OnHit(BaseEntity victim, BaseEntity attacker, HitInfo hit)
        {
            if (!ReferenceEquals(attacker, player) || !tag.Hit(victim, hit, Time.time)) return;
            // Other clients cannot resolve the temporary ability and damage IDs.
            if (PhotonNetwork.otherPlayers.Length != 0) { tag.Clear(); return; }
            if (!loggedTag)
            {
                Debug.Log("[Better Combat Ruby] Tagged Ruby's first direct finisher hit for 1.5 seconds.");
                loggedTag = true;
            }
        }

        private static bool Alive(GrimmCharacter enemy)
        {
            return enemy != null && enemy.isActiveAndEnabled && enemy.IsAlive;
        }

        private static float Radius(BaseCharacter character)
        {
            CharacterController controller = character.GetComponent<CharacterController>();
            return controller == null ? character.Radius : controller.radius;
        }

        internal void ReadShoot(Ruby current, PlayerInput input)
        {
            if (!ReferenceEquals(current, player) || input == null || !input.Enabled ||
                !(input.Shoot.WasPressed || input.Shoot.WasRepeated) || player.IsHit ||
                player.IsTeamAttacking || (player.InAction && !finisher) ||
                !Alive(tag.Enemy) || PhotonNetwork.otherPlayers.Length != 0) return;

            PlayerCharacter.PlayerAbilities abilities = (PlayerCharacter.PlayerAbilities)Loadout.GetValue(player);
            if (abilities == null || abilities.RangedCombo == null || abilities.RangedCombo.Length == 0 ||
                abilities.RangedCombo[0] == null || abilities.RangedCombo[0].PrimaryAttack == null ||
                abilities.SpecialAttack == null || abilities.SpecialAttack.CoroutineName != "Crescendo") return;

            target = tag.Take(Time.time);
            if (!Moving) return;
            input.Shoot.ClearInputState();
            finisher = false;
            shot = abilities.RangedCombo[0];
            special = abilities.SpecialAttack;
            try { BeginDash(); }
            catch (Exception error) { Abort(error); }
        }

        private void BeginDash()
        {
            // A close hit can land during FinalRanged's recovery. Remove its
            // cooldown and queued input before taking over the action.
            player.CancelFunctions();
            player.Cancel();
            // Cancel defers stopping the original push until landing in air.
            if (!player.IsGrounded) PushDirection.SetValue(player, BaseCharacter.PushState.None);
            player.InAction = true;
            fireAt = Time.time + .05f;
            speed = Math.Max(30f, Vector3.Distance(player.transform.position, target.transform.position) / .18f);
            clearance = Radius(player) + Radius(target) + .25f;
            AnimationClip clip = player.IsGrounded ? shot.PrimaryAnimation : shot.SecondaryAnimation;
            player.Animation[clip.name].layer = player.IsGrounded ? 1 : 3;
            player.Animation.CrossFadeQueued(clip.name, .05f, QueueMode.PlayNow, PlayMode.StopAll);
        }

        private void FireBackward()
        {
            foreach (SoundEffect sound in shot.DefaultSoundEffects)
                if (sound != null) SoundEffect.Create3DAudioInstance(sound, player.transform.position,
                    null, false, SoundEffect.ESoundPriorty.High);
            ShootFX.Invoke(player, new object[] { player.HardPoints.MuzzlePrimary });
            // Null aim makes the game's ray follow Ruby's facing, bypassing auto-targeting.
            FireBullet.Invoke(player, new object[] { null, shot.PrimaryAttack });
            shot = null;
        }

        // Approach the enemy's forward side in short arcs if the straight
        // path would cross its collider. Re-evaluate as the enemy turns.
        private static Vector3 Approach(Vector3 offset, Vector3 forward, float radius)
        {
            offset.y = forward.y = 0f;
            Vector3 front = forward.normalized;
            Vector3 side = offset.normalized;
            if (side.sqrMagnitude > 0f && Vector3.Dot(side, front) < .7071f)
            {
                Vector3 tangent = new Vector3(side.z, 0f, -side.x);
                if (Vector3.Dot(tangent, front) < 0f) tangent = -tangent;
                front = (side + tangent).normalized;
            }
            return front * radius;
        }

        internal static bool MoveToFront(Ruby ruby, Vector3 offset, Vector3 forward, float radius, float step)
        {
            Vector3 delta = Approach(offset, forward, radius) - offset;
            if (delta.x * delta.x + delta.z * delta.z <= .04f && Math.Abs(delta.y) <= .8f) return true;
            // BaseCharacter.Update resolves this once against the scene.
            // Wait for actual arrival before committing the ultimate.
            ruby.Move(Vector3.ClampMagnitude(delta, step));
            return false;
        }

        internal void Tick()
        {
            if (!Tagged && !Moving && !Casting) return;
            if (PhotonNetwork.otherPlayers.Length != 0 || ((Moving || Casting) && (player.IsHit || player.IsTeamAttacking)))
            {
                Reset();
                return;
            }
            if (Tagged && (!Alive(tag.Enemy) || tag.Remaining(Time.time) <= 0f)) tag.Clear();
            if (Casting && !player.InAction) ultimate.Release();
            if (!Moving || Time.timeScale == 0f) return;
            try { AdvanceDash(); }
            catch (Exception error) { Abort(error); }
        }

        private void AdvanceDash()
        {
            if (!player.InAction || !Alive(target) || Time.time > fireAt + .65f)
            {
                Reset();
                return;
            }

            Vector3 offset = player.transform.position - target.transform.position;
            Vector3 back = new Vector3(offset.x, 0f, offset.z);
            if (back.sqrMagnitude > .001f) player.transform.forward = back;
            if (Time.time < fireAt) return;
            if (shot != null) FireBackward();

            if (!MoveToFront(player, offset, target.transform.forward, clearance, speed * Time.deltaTime)) return;
            player.transform.forward = -back;
            // Starting the ability directly skips PlayerCharacter.Update's
            // Special button meter deduction and keeps the normal cast lifecycle.
            AbilityData ability = ultimate.Prepare(special, gvkModAPI.GameplayDatabase, RecoveryMultiplier);
            player.UseAbility(ability, target, null);
            // The local UseAbility callback ends movement synchronously.
            if (Moving) { Reset(); return; }
            if (!loggedCast)
            {
                Debug.Log("[Better Combat Ruby] Started Ruby's first free dash Crescendo at 10% damage.");
                loggedCast = true;
            }
        }

        private void Abort(Exception error)
        {
            Debug.LogWarning("[Better Combat Ruby] Cancelled tagged dash. " + error);
            Reset();
        }

        private void EndDash()
        {
            target = null;
            shot = special = null;
        }

        private void Reset()
        {
            tag.Clear();
            finisher = false;
            if ((Moving || Casting) && player != null && player.isActiveAndEnabled && player.IsAlive &&
                player.InAction && !player.IsHit && !player.IsTeamAttacking)
            {
                player.CancelFunctions();
                player.Cancel();
                if (Casting && player.CurrentHitState == BaseEntity.HitState.Invincible)
                    RevertHitState.Invoke(player, null);
            }
            EndDash();
            if (Casting) ultimate.Release();
        }

        internal void DrawTag(RWBYCamera rig)
        {
            GrimmCharacter enemy = tag.Enemy;
            float remaining = tag.Remaining(Time.time);
            if (remaining <= 0f || !Alive(enemy) || rig == null || rig.Camera == null) return;
            Vector3 point = enemy.HealthBarTransform != null ? enemy.HealthBarTransform.position : enemy.Center();
            Vector3 screen = rig.Camera.WorldToScreenPoint(point);
            if (screen.z <= 0f) return;
            float x = screen.x - 22f, y = Screen.height - screen.y - 42f;
            Color previous = GUI.color;
            GUI.color = new Color(.18f, .01f, .04f, .9f);
            GUI.DrawTexture(new Rect(x, y, 44f, 22f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(x + 8f, y, 40f, 20f), "TAG");
            GUI.color = new Color(1f, .14f, .28f);
            GUI.DrawTexture(new Rect(x, y + 19f, 44f * remaining / ShotTag.Duration, 3f), Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
