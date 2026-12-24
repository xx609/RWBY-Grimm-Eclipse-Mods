using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;

[assembly: AssemblyTitle("Hold to Sprint")]
[assembly: AssemblyVersion("1.0.1.0")]
[assembly: InternalsVisibleTo("SprintTests")]

public static class HoldToSprintPlugin
{
    private static HoldToSprint.Runner runner;

    public static void Start()
    {
        if (runner != null) return;
        GameObject root = new GameObject("Hold to Sprint");
        UnityEngine.Object.DontDestroyOnLoad(root);
        runner = root.AddComponent<HoldToSprint.Runner>();
        StartupCommands.Save(true);
    }

    public static void Stop()
    {
        StartupCommands.Save(false);
        if (runner == null) return;
        runner.enabled = false;
        UnityEngine.Object.Destroy(runner.gameObject);
        runner = null;
    }
}

namespace HoldToSprint
{
    public sealed class Runner : MonoBehaviour
    {
        private PlayerCharacter player;
        private Animation model;
        private SprintRig rig;
        private readonly Sprint sprint = new Sprint();
        private Camera playerCamera, widenedCamera;
        private float originalFov, appliedFov;
        private bool ownsSpeed;
        private bool focused = true;
        private Vector3 lastPosition;
        private float lastYaw, retryAt;

        private Settings settings;
        private string config;
        private DateTime lastWrite;
        private float nextCheck;

        private void Awake()
        {
            settings = Settings.Defaults();
            string folder = Path.Combine(Application.dataPath, "Plugins");
            config = Path.Combine(folder, "HoldToSprint.ini");
            // A local install can follow the project directly. The portable build
            // only needs its adjacent ini, or the defaults embedded in the DLL.
            string link = Path.Combine(folder, "HoldToSprint.project");
            try
            {
                if (File.Exists(link))
                {
                    string source = File.ReadAllText(link).Trim();
                    if (File.Exists(source)) config = source;
                }
            }
            catch (Exception error) { Debug.LogWarning("[Hold to Sprint] " + error.Message); }
            Debug.Log("[Hold to Sprint] Enabled. Settings file " + config);
            Reload();
        }

        private void Reload()
        {
            nextCheck = Time.realtimeSinceStartup + .75f;
            try
            {
                if (!File.Exists(config)) return;
                DateTime stamp = File.GetLastWriteTimeUtc(config);
                if (stamp == lastWrite) return;
                string text = File.ReadAllText(config);
                lastWrite = stamp;
                settings = new Settings(text);
                Debug.Log("[Hold to Sprint] Loaded " + config);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[Hold to Sprint] Keeping previous settings. " + error.Message);
            }
        }

        // Remove the previous frame's pose before Unity evaluates the next one,
        // including when Animation has culled the model or the game pauses.
        private void Update()
        {
            RestoreView();
            if (rig != null) rig.Restore();
            if (Time.realtimeSinceStartup >= nextCheck) Reload();
        }

        private void Release()
        {
            RestoreView();
            playerCamera = null;
            if (rig != null) rig.Restore();
            if (ownsSpeed && player != null) player.MovementSpeedModifier = 1;
            ownsSpeed = false;
            sprint.Reset();
        }

        private void OnEnable()
        {
            Camera.onPreCull += BeforeCamera;
            Camera.onPostRender += AfterCamera;
        }

        private void OnDisable()
        {
            Camera.onPreCull -= BeforeCamera;
            Camera.onPostRender -= AfterCamera;
            Release();
        }

        // Widen only the player's render. Read the game's current setting each
        // time so changes take effect immediately and the boost never stacks.
        private void BeforeCamera(Camera camera)
        {
            if (camera != playerCamera || widenedCamera != null || camera.orthographic) return;
            originalFov = camera.fieldOfView;
            appliedFov = sprint.FieldOfView(originalFov);
            widenedCamera = camera;
            camera.fieldOfView = appliedFov;
        }

        private void AfterCamera(Camera camera)
        {
            if (camera == widenedCamera) RestoreView();
        }

        private void RestoreView()
        {
            if (widenedCamera != null && Mathf.Approximately(widenedCamera.fieldOfView, appliedFov))
                widenedCamera.fieldOfView = originalFov;
            widenedCamera = null;
        }

        private void OnApplicationFocus(bool value)
        {
            focused = value;
            if (!focused) Release();
        }

        private void LateUpdate()
        {
            if (Time.realtimeSinceStartup < retryAt) return;
            try { Tick(); }
            catch (Exception error)
            {
                Release();
                retryAt = Time.realtimeSinceStartup + 3;
                Debug.LogException(error);
            }
        }

        private void Tick()
        {
            ApplicationManager app = gvkModAPI.ApplicationManager;
            if (app == null || !(app.State is GameState_Main) || Time.deltaTime <= 0 || !focused)
            {
                Release();
                return;
            }
            GameManager game = gvkModAPI.GameManager;
            PlayerInput input = app.PlayerInput;
            PlayerCharacter current = game == null ? null : game.LocalPlayer;
            if (current == null || !current.isActiveAndEnabled || !current.IsAlive ||
                input == null || !input.Enabled || !game.AllowPlayerControl || game.State.ForcePlayerWalking())
            {
                Release();
                return;
            }
            Transform root = current.transform;
            Vector3 position = root.position;
            float yaw = root.eulerAngles.y;
            if (current != player)
            {
                Release();
                player = current;
                rig = null;
                model = null;
                lastPosition = position;
                lastYaw = yaw;
            }

            Vector3 delta = position - lastPosition;
            delta.y = 0;
            float turn = Mathf.DeltaAngle(lastYaw, yaw);
            lastPosition = position;
            lastYaw = yaw;

            // Read the bound action, not a particular key or controller button.
            // The game owns WasPressed, its dodge cooldown and the Ultimate combo.
            bool held = input.Dodge.IsPressed;
            if (!held && !ownsSpeed && !sprint.WiderView) return;
            bool free = player.IsGrounded && !player.InAction && !player.InLightAction &&
                !player.IsHit && !player.IsTeamAttacking && !input.Interact.IsPressed &&
                !input.Jump.WasPressed;
            float distance = delta.magnitude;
            float speed = sprint.Step(settings, Time.deltaTime, held, free,
                input.Move.Vector.sqrMagnitude, distance, turn);
            RWBYCamera view = sprint.WiderView ? game.PlayerCamera : null;
            playerCamera = view != null && view.isActiveAndEnabled ? view.Camera : null;

            // PlayerCharacter.Update already applied its own gradual sprint. Replace
            // that multiplier for the next movement tick, leaving power-ups separate.
            if (held || ownsSpeed) player.MovementSpeedModifier = speed;
            ownsSpeed = held || sprint.Weight > 0;
            if (sprint.Weight <= 0 || !sprint.Moving) return;

            Animation animation = player.Animation;
            if (animation == null || !animation.isActiveAndEnabled) return;
            if (model != animation)
            {
                model = animation;
                rig = null;
                try { rig = new SprintRig(model); }
                catch (Exception error)
                {
                    Debug.LogWarning("[Hold to Sprint] Using normal run on this model. " + error.Message);
                }
            }
            if (rig != null) rig.Play(root, sprint, settings);
        }
    }
}
