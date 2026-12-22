using System.Collections.Generic;
using InControl;
using UnityEngine;
using Button = InControl.InputControlType;
using Object = UnityEngine.Object;

namespace BetterController
{
    // These are IDs of the game's InputBinding assets. Several prompts share
    // an action, while the same stock button can serve unrelated actions.
    internal sealed class Prompt
    {
        internal readonly string Name, StockKey;
        internal readonly Button StockButton;
        internal readonly PlayerAction Action;

        private Prompt(string name, PlayerAction action, string key, Button button)
        {
            Name = "InputBinding_" + name;
            Action = action;
            StockKey = key;
            StockButton = button;
        }

        internal static Prompt[] All(PlayerInput input)
        {
            return new Prompt[] {
                new Prompt("Back", input.MenuClose, "Key.Escape", Button.Action2),
                new Prompt("Controller_Special_LB", input.Special_Controller_LB, null, Button.LeftBumper),
                new Prompt("Controller_Special_RB", input.Special_Controller_RB, null, Button.RightBumper),
                new Prompt("Counter", input.Counter, "Key.F", Button.Action2),
                new Prompt("Interact", input.Interact, "Key.E", Button.RightBumper),
                new Prompt("Jump", input.Jump, "Key.Space", Button.Action1),
                new Prompt("Keyboard_Special", input.Special_Keyboard, "Key.Q", Button.None),
                new Prompt("Mute", input.Mute, "Key.M", Button.Action3),
                new Prompt("Powerup", input.UsePowerup, "Key.V", Button.RightStickButton),
                new Prompt("Progression", input.ProgressionMenu, "Key.C", Button.DPadUp),
                new Prompt("Select", input.MenuConfirm, "Mouse.LeftButton", Button.Action1),
                new Prompt("TeamAttack", input.Interact, "Key.E", Button.RightBumper),
                new Prompt("Turret_Select_Left", input.DPadLeft, "Key.LeftArrow", Button.DPadLeft),
                new Prompt("Turret_Select_Right", input.DPadRight, "Key.RightArrow", Button.DPadRight)
            };
        }

        internal BindingSource Keyboard
        {
            get { return Bindings.Keyboard(Action, StockKey == "Mouse.LeftButton"); }
        }

        internal static string KeyId(BindingSource source)
        {
            MouseBindingSource mouse = source as MouseBindingSource;
            if (!ReferenceEquals(mouse, null)) return "Mouse." + mouse.Control;
            KeyBindingSource key = source as KeyBindingSource;
            if (!ReferenceEquals(key, null) && key.Control.Count == 1) return "Key." + key.Control.Get(0);
            return "Unbound";
        }

        internal Button Controller
        {
            get
            {
                DeviceBindingSource source = Bindings.Source(Action);
                return ReferenceEquals(source, null) ? Button.None : source.Control;
            }
        }
    }

    // DynamicInputIcon asks the game for the appropriate sprite each frame.
    // Change only the in-memory lookup table, keeping device detection intact.
    internal sealed class PromptIcons
    {
        private sealed class Row
        {
            internal Prompt Prompt;
            internal InputBinding Asset;
            internal Sprite OriginalKey, Chord;
            internal Sprite[] OriginalPad;
            internal BindingSource LastKey;
            internal Button LastButton;
            internal bool Initialized;

            internal void SetController(Sprite[] sprites)
            {
                Asset.Gamepad_XBox360 = sprites[0];
                Asset.Gamepad_XBoxOne = sprites[1];
                Asset.Gamepad_Playstation3 = sprites[2];
                Asset.Gamepad_Playstation4 = sprites[3];
                Asset.Gamepad_Generic = sprites[4];
            }

            internal void ClearChord()
            {
                if (Chord == null) return;
                Object.Destroy(Chord.texture);
                Object.Destroy(Chord);
                Chord = null;
            }
        }

        internal readonly InputBindingDatabase Database;
        private readonly PlayerInput input;
        private readonly List<Row> rows = new List<Row>();
        private readonly Dictionary<string, Sprite> keys = new Dictionary<string, Sprite>();
        private readonly Dictionary<Button, Sprite[]> buttons = new Dictionary<Button, Sprite[]>();
        private readonly PromptAtlas atlas = new PromptAtlas();
        private Transform left, plus;
        private float nextHudCheck;

        internal PromptIcons(PlayerInput player, InputBindingDatabase database)
        {
            input = player;
            Database = database;
            Prompt[] prompts = Prompt.All(player);
            // Capture every original before applying any swaps.
            foreach (InputBinding asset in database.GetData())
            {
                if (asset == null) continue;
                foreach (Prompt prompt in prompts)
                {
                    if (prompt.Name != asset.name) continue;
                    Row row = new Row {
                        Prompt = prompt, Asset = asset, OriginalKey = asset.KeyboardAndMouse,
                        LastButton = prompt.StockButton,
                        OriginalPad = new Sprite[] { asset.Gamepad_XBox360, asset.Gamepad_XBoxOne,
                            asset.Gamepad_Playstation3, asset.Gamepad_Playstation4, asset.Gamepad_Generic }
                    };
                    rows.Add(row);
                    if (prompt.StockKey != null) keys[prompt.StockKey] = row.OriginalKey;
                    if (prompt.StockButton != Button.None) buttons[prompt.StockButton] = row.OriginalPad;
                    break;
                }
            }
            Debug.Log("[Better Controller] Tracking " + rows.Count + " action prompts.");
        }

        private Sprite KeyboardIcon(Row row, BindingSource source)
        {
            row.ClearChord();
            if (ReferenceEquals(source, null))
            {
                // Mute and turret navigation have baked keyboard hints with
                // no corresponding InControl key in the original game.
                PlayerAction action = row.Prompt.Action;
                if (action == input.Mute || action == input.DPadLeft || action == input.DPadRight)
                    return row.OriginalKey;
                return atlas.Get("Unbound");
            }
            KeyBindingSource key = source as KeyBindingSource;
            if (!ReferenceEquals(key, null) && key.Control.Count > 1)
            {
                row.Chord = atlas.Chord(key.Control);
                return row.Chord;
            }
            string id = Prompt.KeyId(source);
            if (id == row.Prompt.StockKey) return row.OriginalKey;
            Sprite sprite;
            return keys.TryGetValue(id, out sprite) && sprite != null ? sprite : atlas.Get(id);
        }

        private Sprite[] ControllerIcons(Button button)
        {
            Sprite[] sprites;
            if (buttons.TryGetValue(button, out sprites)) return sprites;
            Sprite xbox = atlas.Get("Xbox." + button);
            Sprite ps = atlas.Get("PS." + button);
            sprites = new Sprite[] { xbox, xbox, ps, ps, xbox };
            buttons.Add(button, sprites);
            return sprites;
        }

        internal void Refresh(bool inGame)
        {
            foreach (Row row in rows)
            {
                Prompt prompt = row.Prompt;
                if (prompt.Action.IsListeningForBinding) continue;
                BindingSource key = prompt.Keyboard;
                if (prompt.StockKey != null && (!row.Initialized || !ReferenceEquals(key, row.LastKey)))
                {
                    row.Asset.KeyboardAndMouse = KeyboardIcon(row, key);
                    row.LastKey = key;
                }
                Button button = prompt.Controller;
                if (prompt.StockButton != Button.None && button != row.LastButton)
                {
                    row.SetController(button == prompt.StockButton ? row.OriginalPad : ControllerIcons(button));
                    row.LastButton = button;
                }
                row.Initialized = true;
            }
            UpdateUltimate(inGame);
        }

        private void UpdateUltimate(bool inGame)
        {
            DeviceBindingSource a = Bindings.Source(input.Special_Controller_LB);
            DeviceBindingSource b = Bindings.Source(input.Special_Controller_RB);
            bool single = inGame && (ReferenceEquals(a, null) || ReferenceEquals(b, null) || a.Control == b.Control);
            if (!single) { RestoreCombo(); return; }
            if (left != null && plus != null || Time.realtimeSinceStartup < nextHudCheck) return;
            nextHudCheck = Time.realtimeSinceStartup + 1f;
            HUDPanel hud = Object.FindObjectOfType<HUDPanel>();
            if (hud == null || hud.AbilityLabelController == null) return;
            Transform label = hud.AbilityLabelController.transform;
            Transform first = label.Find("LeftButton"), separator = label.Find("Plus");
            if (first == null || separator == null) return;
            left = first;
            plus = separator;
            left.gameObject.SetActive(false);
            plus.gameObject.SetActive(false);
        }

        private void RestoreCombo()
        {
            if (left != null) left.gameObject.SetActive(true);
            if (plus != null) plus.gameObject.SetActive(true);
            left = plus = null;
        }

        internal void Dispose()
        {
            RestoreCombo();
            foreach (Row row in rows)
            {
                if (row.Asset != null)
                {
                    row.Asset.KeyboardAndMouse = row.OriginalKey;
                    row.SetController(row.OriginalPad);
                }
                row.ClearChord();
            }
            atlas.Dispose();
        }
    }
}
