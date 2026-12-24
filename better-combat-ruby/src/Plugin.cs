using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;

[assembly: AssemblyTitle("Better Combat Ruby")]
[assembly: AssemblyVersion("0.2.1.0")]
[assembly: InternalsVisibleTo("RecoilTests")]

// GVK discovers the global class with the same name as the plugin DLL.
public static class BetterCombatRubyPlugin
{
    private static BetterCombatRuby.Driver driver;

    public static void Start()
    {
        if (driver != null) return;
        GameObject root = new GameObject("Better Combat Ruby");
        UnityEngine.Object.DontDestroyOnLoad(root);
        driver = root.AddComponent<BetterCombatRuby.Driver>();
    }

    public static void Stop()
    {
        if (driver == null) return;
        driver.enabled = false;
        UnityEngine.Object.Destroy(driver.gameObject);
        driver = null;
    }
}

namespace BetterCombatRuby
{
    public sealed class Driver : MonoBehaviour
    {
        private readonly Recoil recoil = new Recoil();
        private readonly TaggedDash dash = new TaggedDash();

        private static Ruby LocalRuby()
        {
            ApplicationManager app = gvkModAPI.ApplicationManager;
            GameManager game = app != null && app.State is GameState_Main ? gvkModAPI.GameManager : null;
            Ruby ruby = game == null ? null : game.LocalPlayer as Ruby;
            return ruby != null && ruby.isActiveAndEnabled && game.AllowPlayerControl && ruby.IsAlive ? ruby : null;
        }

        private void OnEnable()
        {
            InControl.InputManager.OnUpdate += ReadShoot;
        }

        private void ReadShoot(ulong tick, float deltaTime)
        {
            if (!dash.Tagged || Time.timeScale == 0f) return;
            Ruby ruby = LocalRuby();
            if (ruby != null) dash.ReadShoot(ruby, gvkModAPI.ApplicationManager.PlayerInput);
        }

        private void LateUpdate()
        {
            dash.Bind(LocalRuby());
            dash.Tick();
        }

        private void OnGUI()
        {
            if (dash.Tagged && Event.current.type == EventType.Repaint)
                dash.DrawTag(gvkModAPI.PlayerCamera);
        }

        private IEnumerator Start()
        {
            string path = Path.Combine(Path.Combine(Application.dataPath, "Plugins"), "BetterCombatRuby.ini");
            if (!TaggedDash.Supported)
                Debug.LogWarning("[Better Combat Ruby] Cannot access Ruby's ranged attacks. Tagged dash disabled.");
            else
            {
                try { dash.RecoveryMultiplier = RecoilSettings.ReadDashRecoveryMultiplier(path); }
                catch (Exception error)
                {
                    Debug.LogWarning("[Better Combat Ruby] Using default dash recovery. " + error.Message);
                }
            }
            if (!Recoil.Supported)
            {
                Debug.LogWarning("[Better Combat Ruby] Cannot read the game's push speed. Recoil unchanged.");
                yield break;
            }

            float multiplier = RecoilSettings.DefaultMultiplier;
            try { multiplier = RecoilSettings.ReadMultiplier(path); }
            catch (Exception error)
            {
                Debug.LogWarning("[Better Combat Ruby] Using default recoil. " + error.Message);
            }
            Debug.Log("[Better Combat Ruby] Shoot recoil multiplier " + multiplier + " from " + path);
            if (multiplier == 1f) yield break;

            // Resume after BaseCharacter.FixedUpdate has smoothed this tick's
            // push, before BaseCharacter.Update submits movement for collision.
            WaitForFixedUpdate wait = new WaitForFixedUpdate();
            bool loggedPush = false;
            while (true)
            {
                yield return wait;
                Ruby ruby = LocalRuby();
                recoil.Bind(ruby);
                if (!recoil.Shooting || dash.Moving) continue;
                bool moved = recoil.Apply(ruby.transform.forward, multiplier, Time.fixedDeltaTime);
                if (moved && !loggedPush)
                {
                    Debug.Log("[Better Combat Ruby] Queued extra movement for Ruby's first shot at " + multiplier + "x.");
                    loggedPush = true;
                }
            }
        }

        private void OnDisable()
        {
            InControl.InputManager.OnUpdate -= ReadShoot;
            StopAllCoroutines();
            recoil.Bind(null);
            dash.Bind(null);
        }
    }

    internal sealed class Recoil
    {
        // The public PushSpeed is the target speed. The actual displacement
        // uses this filtered value for both Push and ScalePush.
        private static readonly FieldInfo SmoothSpeed = typeof(BaseCharacter).GetField(
            "m_smoothPushSpeed", BindingFlags.Instance | BindingFlags.NonPublic);
        private Ruby player;
        internal bool Shooting { get; private set; }

        internal static bool Supported
        {
            get { return SmoothSpeed != null && SmoothSpeed.FieldType == typeof(float); }
        }

        internal void Bind(Ruby current)
        {
            if (ReferenceEquals(player, current)) return;
            if (!ReferenceEquals(player, null)) player.event_OnAbilityActivated -= OnAbility;
            player = current;
            Shooting = false;
            if (!ReferenceEquals(player, null)) player.event_OnAbilityActivated += OnAbility;
        }

        private void OnAbility(AbilityData ability, BaseEntity target, BaseEntity caster)
        {
            // Some melee attacks also play ShootFX. Only the two ranged
            // coroutines belong to Shoot, regardless of its input binding.
            Shooting = ReferenceEquals(caster, player) && !ReferenceEquals(ability, null) &&
                (ability.CoroutineName == "BasicRanged" || ability.CoroutineName == "FinalRanged");
        }

        internal bool Apply(Vector3 forward, float multiplier, float step)
        {
            if (!Shooting || multiplier == 1f) return false;
            if (!player.InAction || player.IsHit || !player.IsAlive || player.IsTeamAttacking)
            {
                Shooting = false;
                return false;
            }
            float speed = (float)SmoothSpeed.GetValue(player);
            if (speed >= 0f) return false;

            // The game has already queued the original push. Add only the
            // horizontal difference so air shots retain their normal lift.
            forward.y = 0f;
            player.Move(forward * (speed * step * (multiplier - 1f)));
            return true;
        }
    }
}
