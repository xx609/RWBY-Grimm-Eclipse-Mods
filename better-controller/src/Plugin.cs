using System;
using System.Reflection;
using InControl;
using UnityEngine;
using UnityEngine.EventSystems;

// GVK finds a type ending in Plugin and calls these two static methods.
public static class BetterControllerPlugin
{
    private static BetterController.Editor editor;

    public static void Start()
    {
        if (editor != null) return;
        GameObject root = new GameObject("Better Controller");
        UnityEngine.Object.DontDestroyOnLoad(root);
        editor = root.AddComponent<BetterController.Editor>();
        StartupCommands.Save(true);
        Debug.Log("[Better Controller] Enabled. Open with F7 or hold both bumpers in a menu.");
    }

    public static void Stop()
    {
        StartupCommands.Save(false);
        if (editor == null) return;
        editor.enabled = false;
        UnityEngine.Object.Destroy(editor.gameObject);
        editor = null;
    }
}

namespace BetterController
{
    public sealed partial class Editor : MonoBehaviour
    {
        private const string Pref = "BetterController.v1";
        private const string KeyPref = "BetterController.Keyboard.v1";
        private static readonly FieldInfo PausePanel = typeof(GameState_Main).GetField(
            "m_inGameMenuController", BindingFlags.NonPublic | BindingFlags.Instance);
        private Bindings bindings;
        private PromptIcons prompts;
        private float promptRetryAt;
        private readonly EnemyLock enemyLock = new EnemyLock();
        private Layout saved, draft;
        private KeyboardLayout draftKeys;
        private GameState state;
        private MainMenuPanel mainPanel;
        private PanelController pause;
        private bool available, opened, closing, wasEnabled;
        private bool navigation, mouse, cursorVisible;
        private CursorLockMode lockMode;
        private IMECompositionMode previousIME;
        private EventSystem events;
        private InControlInputModule module;
        private float holdStart = -1, retryAt, refreshAt;
        private bool holdConsumed, ps;
        private InputDevice device;
        private string status;
        private float statusUntil;

        private void Awake()
        {
            saved = Layout.Decode(PlayerPrefs.GetString(Pref, ""));
        }

        private void OnEnable()
        {
            InputManager.OnUpdate += UpdateLock;
        }

        private void OnDisable()
        {
            InputManager.OnUpdate -= UpdateLock;
            enemyLock.Release();
            Close();
            ClearPrompts();
            if (bindings != null)
            {
                try { bindings.Restore(); }
                catch (Exception e) { Debug.LogException(e); }
                bindings = null;
            }
        }

        private void ClearPrompts()
        {
            if (prompts != null) prompts.Dispose();
            prompts = null;
        }

        private void UpdatePrompts(ApplicationManager app)
        {
            if (Time.realtimeSinceStartup < promptRetryAt) return;
            try
            {
                GameplayDatabase game = app.GameplayDatabase;
                InputBindingDatabase database = game == null ? null : game.InputBindingDatabase;
                if (prompts != null && prompts.Database != database) ClearPrompts();
                if (database == null) return;
                if (prompts == null) prompts = new PromptIcons(bindings.Input, database);
                prompts.Refresh(state is GameState_Main);
            }
            catch (Exception e)
            {
                // Keep input and the editor available even if HUD setup fails.
                Debug.LogException(e);
                promptRetryAt = Time.realtimeSinceStartup + 5;
                ClearPrompts();
            }
        }

        // Run after InControl has read the device, before the game positions
        // its camera in LateUpdate. Do not intercept input in a menu or chat.
        private void UpdateLock(ulong tick, float deltaTime)
        {
            try
            {
                if (!(state is GameState_Main) || opened || available || bindings == null ||
                    !bindings.Input.Enabled || Time.timeScale == 0)
                {
                    enemyLock.Release();
                    return;
                }
                enemyLock.Tick(bindings.Input, saved, bindings.Keys);
            }
            catch (Exception e)
            {
                enemyLock.Release();
                Debug.LogException(e);
            }
        }

        private bool CanEdit(GameState current)
        {
            if (current is GameState_MainMenu)
            {
                // GVK hides these buttons while its own dialogs use the screen.
                if (mainPanel == null) mainPanel = FindObjectOfType<MainMenuPanel>();
                return mainPanel != null && mainPanel.OptionsButton != null && mainPanel.OptionsButton.isActiveAndEnabled;
            }
            if (current is GameState_Settings) return true;
            if (!(current is GameState_Main) || PausePanel == null) return false;
            if (pause == null) pause = PausePanel.GetValue(current) as PanelController;
            return pause != null && !pause.AllowPlayerControl;
        }

        private void LateUpdate()
        {
            if (Time.realtimeSinceStartup < retryAt) return;
            try { Tick(); }
            catch (Exception e)
            {
                Close();
                available = false;
                Debug.LogException(e);
                retryAt = Time.realtimeSinceStartup + 5;
            }
        }

        private void Tick()
        {
            ApplicationManager app = gvkModAPI.ApplicationManager;
            PlayerInput input = app == null ? null : app.PlayerInput;
            if (input == null || bindings == null || !ReferenceEquals(input, bindings.Input))
            {
                enemyLock.Release();
                Close();
                ClearPrompts();
                available = false;
                if (bindings != null) bindings.Restore();
                bindings = null;
                if (input == null) return;
                Bindings next = new Bindings(input);
                next.Apply(saved, KeyboardLayout.Decode(PlayerPrefs.GetString(KeyPref, "")));
                bindings = next;
                Debug.Log("[Better Controller] Player bindings ready.");
            }

            if (state != app.State)
            {
                enemyLock.Release();
                Close();
                state = app.State;
                pause = null;
                mainPanel = null;
                refreshAt = 0;
                holdStart = -1;
            }
            bindings.CheckRebinds();
            if (Time.realtimeSinceStartup >= refreshAt)
            {
                refreshAt = Time.realtimeSinceStartup + 1;
                bindings.Refresh(saved);
            }
            UpdatePrompts(app);
            available = CanEdit(state);
            if (!available)
            {
                holdStart = -1;
                Close();
                return;
            }

            InputDevice pad = InputManager.ActiveDevice;
            if (pad != device)
            {
                device = pad;
                string name = pad.Name ?? "";
                ps = name.IndexOf("PlayStation", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     name.IndexOf("DualShock", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     name.IndexOf("DualSense", StringComparison.OrdinalIgnoreCase) >= 0;
            }

            bool both = pad.LeftBumper.IsPressed && pad.RightBumper.IsPressed;
            if (!both) { holdStart = -1; holdConsumed = false; }
            if (!opened)
            {
                if (both && holdStart < 0) holdStart = Time.realtimeSinceStartup;
                if (Input.GetKeyDown(KeyCode.F7) ||
                    (both && !holdConsumed && Time.realtimeSinceStartup - holdStart >= 0.7f))
                    Open();
                return;
            }

            if (closing) { Close(); return; }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            HandleInput(pad);
        }

        private void Open()
        {
            enemyLock.Release();
            draft = saved.Copy();
            draftKeys = bindings.Keys.Copy();
            page = Page.Controller;
            selected = 0;
            mode = Mode.Browse;
            status = null;
            holdConsumed = true;
            wasEnabled = bindings.Input.Enabled;
            cursorVisible = Cursor.visible;
            lockMode = Cursor.lockState;
            previousIME = Input.imeCompositionMode;
            Input.imeCompositionMode = IMECompositionMode.Off;
            events = EventSystem.current;
            if (events != null)
            {
                navigation = events.sendNavigationEvents;
                events.sendNavigationEvents = false;
                module = events.GetComponent<InControlInputModule>();
                if (module != null)
                {
                    mouse = module.allowMouseInput;
                    module.allowMouseInput = false;
                }
            }
            opened = true;
            bindings.SetEnabled(false);
        }

        private void Close()
        {
            if (!opened) return;
            opened = closing = false;
            if (events != null) events.sendNavigationEvents = navigation;
            if (module != null) module.allowMouseInput = mouse;
            events = null;
            module = null;
            Cursor.lockState = lockMode;
            Cursor.visible = cursorVisible;
            Input.imeCompositionMode = previousIME;
            if (bindings != null) bindings.SetEnabled(wasEnabled);
        }

        private void Save()
        {
            KeyboardLayout previousKeys = bindings.Keys;
            try
            {
                bindings.Apply(draft, draftKeys);
                PlayerPrefs.SetString(Pref, draft.Encode());
                PlayerPrefs.SetString(KeyPref, draftKeys.Encode());
                PlayerPrefs.Save();
                saved = draft;
                closing = true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Notify("Save failed. Your previous bindings are still active.");
                bindings.Apply(saved, previousKeys);
                PlayerPrefs.SetString(Pref, saved.Encode());
                PlayerPrefs.SetString(KeyPref, previousKeys.Encode());
            }
        }

        private void Notify(string text)
        {
            status = text;
            statusUntil = Time.realtimeSinceStartup + 3.5f;
        }
    }
}
