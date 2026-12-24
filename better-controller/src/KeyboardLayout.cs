using System;
using System.Collections.Generic;
using InControl;

namespace BetterController
{
    // One row can have multiple default shortcuts, e.g. W and Up for menu up.
    // The two lock shortcuts have separate rows so either can be cleared.
    internal sealed class KeyboardLayout
    {
        internal static readonly string[] MoreActions = {
            "Move left", "Move right", "Move forward", "Move back", "Chat",
            "Toggle mouse look", "Scoreboard", "Menu back", "Menu up", "Menu down", "Lock on / alternate"
        };
        internal const int AlternateLock = 23;
        private static readonly BindingSource[] Empty = new BindingSource[0];
        private readonly BindingSource[][] keys = {
            MouseButton(Mouse.LeftButton), MouseButton(Mouse.RightButton), Single(Key.R), Single(Key.Space),
            Single(Key.LeftShift), Single(Key.F), Single(Key.E), Empty, Single(Key.V), Single(Key.Key1),
            Single(Key.C), Single(Key.Q), Single(Key.G),
            Single(Key.A), Single(Key.D), Single(Key.W), Single(Key.S), Single(Key.T), Single(Key.LeftControl),
            Single(Key.Tab), Single(Key.Escape),
            new BindingSource[] { new KeyBindingSource(Key.W), new KeyBindingSource(Key.UpArrow) },
            new BindingSource[] { new KeyBindingSource(Key.S), new KeyBindingSource(Key.DownArrow) },
            MouseButton(Mouse.MiddleButton)
        };

        private static BindingSource[] Single(Key key) { return new BindingSource[] { new KeyBindingSource(key) }; }
        private static BindingSource[] MouseButton(Mouse mouse) { return new BindingSource[] { new MouseBindingSource(mouse) }; }

        internal static PlayerAction[] Actions(PlayerInput input)
        {
            return new PlayerAction[] {
                input.Attack, input.Heavy, input.Shoot, input.Jump, input.Dodge, input.Counter,
                input.Interact, input.CameraCenter, input.UsePowerup, input.Taunt, input.ProgressionMenu,
                input.Special_Keyboard, null,
                input.MoveLeft, input.MoveRight, input.MoveUp, input.MoveDown, input.Chat,
                input.MouseCameraLockToggle, input.Scoreboard, input.MenuClose, input.MenuUp, input.MenuDown, null
            };
        }

        internal BindingSource[] this[int row] { get { return keys[row]; } }
        internal void Unbind(int row) { keys[row] = Empty; }
        internal void Reset(int row) { keys[row] = new KeyboardLayout()[row]; }
        internal void Assign(int row, BindingSource key) { keys[row] = new BindingSource[] { key }; }

        internal KeyboardLayout Copy()
        {
            KeyboardLayout copy = new KeyboardLayout();
            keys.CopyTo(copy.keys, 0);
            return copy;
        }

        internal void Read(int row, PlayerAction action)
        {
            List<BindingSource> found = new List<BindingSource>();
            foreach (BindingSource source in action.Bindings)
                if (source is KeyBindingSource || source is MouseBindingSource) found.Add(source);
            keys[row] = found.ToArray();
        }

        internal bool Matches(int row, PlayerAction action)
        {
            int i = 0;
            for (int j = 0; j < action.Bindings.Count; j++)
            {
                BindingSource source = action.Bindings[j];
                if (!(source is KeyBindingSource || source is MouseBindingSource)) continue;
                if (i == keys[row].Length || !source.Equals(keys[row][i++])) return false;
            }
            return i == keys[row].Length;
        }

        internal string Label(int row)
        {
            if (keys[row].Length == 0) return "Unbound";
            string[] names = new string[keys[row].Length];
            for (int i = 0; i < names.Length; i++)
            {
                MouseBindingSource mouse = keys[row][i] as MouseBindingSource;
                if (ReferenceEquals(mouse, null)) names[i] = keys[row][i].Name;
                else if (mouse.Control == Mouse.LeftButton) names[i] = "Left click";
                else if (mouse.Control == Mouse.RightButton) names[i] = "Right click";
                else if (mouse.Control == Mouse.MiddleButton) names[i] = "Middle click";
                else names[i] = "Mouse " + mouse.Control.ToString().Replace("Button", "");
            }
            return string.Join(" / ", names);
        }

        internal bool LockPressed(InputDevice pad)
        {
            return Pressed(Layout.LockOn, pad) || Pressed(AlternateLock, pad);
        }

        private bool Pressed(int row, InputDevice pad)
        {
            foreach (BindingSource source in keys[row])
                if (source.GetState(pad)) return true;
            return false;
        }

        private static string Code(BindingSource source)
        {
            if (source is MouseBindingSource) return "Mouse." + ((MouseBindingSource)source).Control;
            KeyCombo combo = ((KeyBindingSource)source).Control;
            string[] parts = new string[combo.Count];
            for (int i = 0; i < parts.Length; i++) parts[i] = combo.Get(i).ToString();
            return string.Join("+", parts);
        }

        internal string Encode()
        {
            string[] rows = new string[keys.Length];
            for (int i = 0; i < keys.Length; i++)
                rows[i] = string.Join(",", Array.ConvertAll<BindingSource, string>(keys[i], Code));
            return string.Join(";", rows);
        }

        private static BindingSource Parse(string value)
        {
            if (value.StartsWith("Mouse.", StringComparison.Ordinal))
            {
                string mouse = value.Substring(6);
                if (!Enum.IsDefined(typeof(Mouse), mouse) || mouse == "None") return null;
                return new MouseBindingSource((Mouse)Enum.Parse(typeof(Mouse), mouse));
            }
            string[] names = value.Split('+');
            if (names.Length > 8) return null;
            Key[] combo = new Key[names.Length];
            for (int i = 0; i < names.Length; ++i)
            {
                if (!Enum.IsDefined(typeof(Key), names[i]) || names[i] == "None") return null;
                combo[i] = (Key)Enum.Parse(typeof(Key), names[i]);
            }
            return new KeyBindingSource(combo);
        }

        // A missing or malformed preference leaves the game's live bindings intact.
        internal static KeyboardLayout Decode(string saved)
        {
            if (string.IsNullOrEmpty(saved)) return null;
            KeyboardLayout result = new KeyboardLayout();
            string[] rows = saved.Split(';');
            if (rows.Length != result.keys.Length) return null;
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i].Length == 0) { result.Unbind(i); continue; }
                BindingSource[] sources = Array.ConvertAll<string, BindingSource>(rows[i].Split(','), Parse);
                for (int j = 0; j < sources.Length; ++j)
                    if (ReferenceEquals(sources[j], null) || Array.IndexOf(sources, sources[j]) != j) return null;
                result.keys[i] = sources;
            }
            return result;
        }
    }
}
