using System.Reflection;
using InControl;
using UnityEngine;

namespace BetterController
{
    internal sealed class EnemyLock
    {
        // Use the game's camera pivot. RWBYCamera.LateUpdate still follows the
        // player, handles camera collisions, and positions the camera boom.
        // SetLockState also suppresses jump and dodge, so leave it untouched.
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly FieldInfo WorldMask = typeof(RWBYCamera).GetField("m_layerMask", Private);
        private static readonly FieldInfo LastLook = typeof(RWBYCamera).GetField("m_lastCameraAdjustmentTime", Private);
        private static readonly FieldInfo Centering = typeof(RWBYCamera).GetField("m_isCentering", Private);
        private static readonly FieldInfo Follow = typeof(RWBYCamera).GetField("m_targetEntity", Private);

        private PlayerCharacter owner;
        private RWBYCamera rig;
        private GrimmCharacter target;
        private int mask;
        private float yawVelocity, pitchVelocity, blockedFor, nextScroll;
        private bool stickArmed, lockHeld;
        internal float MissUntil { get; private set; }
        internal bool Active { get { return !ReferenceEquals(target, null); } }

        internal void Release()
        {
            target = null;
            rig = null;
            owner = null;
            yawVelocity = pitchVelocity = blockedFor = nextScroll = MissUntil = 0;
            stickArmed = false;
        }

        private static bool Alive(GrimmCharacter enemy)
        {
            return enemy != null && enemy.isActiveAndEnabled && enemy.IsAlive;
        }

        private bool Visible(GrimmCharacter enemy, Vector3 point)
        {
            RaycastHit hit;
            return !Physics.Linecast(rig.Camera.transform.position, point, out hit, mask, QueryTriggerInteraction.Ignore)
                || hit.transform.IsChildOf(enemy.transform);
        }

        private GrimmCharacter Select(GameManager game, int direction)
        {
            Vector3 current = direction == 0 ? Vector3.zero : rig.Camera.WorldToViewportPoint(target.Center());
            Vector3 origin = owner.transform.position;
            float best = float.PositiveInfinity;
            GrimmCharacter choice = null;
            foreach (BaseEntity entity in game.Entities)
            {
                GrimmCharacter enemy = entity as GrimmCharacter;
                if (!Alive(enemy) || enemy == target) continue;
                float distance = Vector3.Distance(enemy.transform.position, origin);
                if (distance > Targeting.AcquireRange) continue;
                Vector3 point = enemy.Center();
                Vector3 screen = rig.Camera.WorldToViewportPoint(point);
                float score = Targeting.Score(screen.x, screen.y, screen.z, distance, direction, current.x, current.y);
                if (score >= best || !Visible(enemy, point)) continue;
                choice = enemy;
                best = score;
            }
            return choice;
        }

        private void Track(GrimmCharacter enemy)
        {
            target = enemy;
            blockedFor = yawVelocity = pitchVelocity = 0;
            MissUntil = 0;
        }

        internal void Tick(PlayerInput input, Layout layout, KeyboardLayout keys)
        {
            InputDevice pad = input.Device ?? InputManager.ActiveDevice;
            bool pressed = keys.LockPressed(pad);
            bool toggle = (pressed && !lockHeld) || (layout[Layout.LockOn] != InputControlType.None &&
                pad.GetControl(layout[Layout.LockOn]).WasPressed);
            lockHeld = pressed;
            if (!Active && !toggle) return;
            if (Active && (toggle || input.CameraCenter.WasPressed)) { Release(); return; }

            GameManager game = gvkModAPI.GameManager;
            if (game == null || !(game.State is GameState_Main) || !game.AllowPlayerControl ||
                game.LocalPlayer == null || !game.LocalPlayer.IsAlive || game.Entities == null ||
                game.PlayerCamera == null || !game.PlayerCamera.isActiveAndEnabled ||
                game.PlayerCamera.Camera == null || !game.PlayerCamera.Camera.isActiveAndEnabled ||
                game.PlayerCamera.LockOnTarget != null || (BaseEntity)Follow.GetValue(game.PlayerCamera) != game.LocalPlayer)
            {
                Release();
                return;
            }

            if (!Active)
            {
                owner = game.LocalPlayer;
                rig = game.PlayerCamera;
                mask = (LayerMask)WorldMask.GetValue(rig);
                Track(Select(game, 0));
                if (target == null) { Release(); MissUntil = Time.unscaledTime + 1f; return; }
                Centering.SetValue(rig, false);
            }
            else if (owner != game.LocalPlayer || rig != game.PlayerCamera)
            {
                Release();
                return;
            }
            else if (!Alive(target))
            {
                Track(Select(game, 0));
                if (target == null) { Release(); return; }
            }
            else
            {
                int direction = Targeting.Flick(pad.RightStick.X, ref stickArmed);
                float scroll = Input.mouseScrollDelta.y;
                if (scroll != 0 && Time.unscaledTime >= nextScroll)
                {
                    direction = scroll > 0 ? 1 : -1;
                    nextScroll = Time.unscaledTime + .16f;
                }
                if (Input.GetKeyDown(KeyCode.LeftArrow)) direction = -1;
                if (Input.GetKeyDown(KeyCode.RightArrow)) direction = 1;
                if (direction != 0)
                {
                    GrimmCharacter next = Select(game, direction);
                    if (next != null) Track(next);
                }
            }

            Vector3 aim = target.Center();
            blockedFor = Visible(target, aim) ? 0 : blockedFor + Time.deltaTime;
            if (blockedFor > Targeting.ObstructionGrace ||
                Vector3.Distance(owner.transform.position, target.transform.position) > Targeting.ReleaseRange)
            {
                Release();
                return;
            }
            Orbit(aim, input);
        }

        private void Orbit(Vector3 aim, PlayerInput input)
        {
            Transform pivot = rig.transform;
            Vector3 angles = pivot.eulerAngles;
            Vector3 offset = aim - pivot.position;
            float heading = Targeting.Heading(offset.x, offset.z, angles.y);
            float yaw = Mathf.SmoothDampAngle(angles.y, heading, ref yawVelocity, .105f, 480f);

            // Use the actual view, including its boom offset, to keep the
            // enemy slightly above screen center and the player below it.
            Vector3 local = rig.Camera.transform.InverseTransformPoint(aim);
            float pitch = Mathf.DeltaAngle(0, angles.x);
            if (local.z > .5f)
            {
                float error = Mathf.Atan2(local.y, local.z) * Mathf.Rad2Deg - rig.Camera.fieldOfView * .08f;
                pitch = Mathf.SmoothDampAngle(pitch, Mathf.Clamp(pitch - error, -20, 35), ref pitchVelocity, .18f, 160f);
            }
            pivot.rotation = Quaternion.Euler(pitch, yaw, 0);
            LastLook.SetValue(rig, Time.time);
            ConsumeLook(input, Time.deltaTime);
        }

        // Filter the game's two look actions to neutral for just this tick.
        // Raw stick input remains available for switching targets.
        internal static void ConsumeLook(PlayerInput input, float dt)
        {
            input.AnalogCamera.Filter(InputDevice.Null.RightStick, dt);
            input.MouseCamera.Filter(InputDevice.Null.RightStick, dt);
        }

        internal bool Marker(out Vector3 screen)
        {
            screen = Vector3.zero;
            if (!Alive(target) || rig == null || rig.Camera == null || blockedFor > .1f) return false;
            screen = rig.Camera.WorldToScreenPoint(target.Center());
            return screen.z > 0;
        }
    }

}
