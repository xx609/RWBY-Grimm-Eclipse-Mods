using System;
using System.Collections.Generic;
using InControl;
using Button = InControl.InputControlType;

namespace BetterController
{
    internal sealed class Bindings
    {
        internal readonly PlayerInput Input;
        private readonly PlayerAction[] actions;
        private readonly Button[] original, refreshDefaults;
        private readonly DeviceBindingSource addedMenuBack;
        private readonly PlayerAction[] keyboard;
        private readonly KeyboardLayout defaults = new KeyboardLayout();
        private readonly KeyboardLayout originalKeys = new KeyboardLayout();
        internal KeyboardLayout Keys { get; private set; }
        private readonly Rebind[] shared;

        internal Bindings(PlayerInput input)
        {
            Input = input;
            actions = new PlayerAction[] {
                input.Attack, input.Heavy, input.Shoot, input.Jump, input.Dodge, input.Counter,
                input.Interact, input.CameraCenter, input.UsePowerup, input.Taunt, input.ProgressionMenu,
                input.Special_Controller_LB, input.Special_Controller_RB
            };
            // Snapshot before filling in missing buttons for keyboard-only
            // GVK profiles. Those temporary defaults must disappear on Stop.
            original = Array.ConvertAll<PlayerAction, Button>(actions, Control);
            Layout stock = new Layout();
            keyboard = KeyboardLayout.Actions(input);
            shared = new Rebind[keyboard.Length];
            for (int i = 0; i < keyboard.Length; i++)
            {
                PlayerAction action = keyboard[i];
                if (action == null) continue;
                if ((i < Layout.Ultimate || action == input.MenuClose) && ReferenceEquals(Source(action), null)
                    && !ReferenceEquals(Keyboard(action, false), null))
                {
                    var pad = new DeviceBindingSource(i < Layout.Ultimate ? stock[i] : Button.Action2);
                    if (action.AddBinding(pad) && action == input.MenuClose) addedMenuBack = pad;
                }
                originalKeys.Read(i, action);
                shared[i] = new Rebind(action);
            }
            Keys = originalKeys.Copy();
            refreshDefaults = Array.ConvertAll<PlayerAction, Button>(actions, Control);
        }

        internal void SetEnabled(bool enabled)
        {
            Input.ClearInputState();
            Input.Enabled = enabled;
        }

        internal static DeviceBindingSource Source(PlayerAction action)
        {
            for (int i = 0; i < action.Bindings.Count; ++i)
            {
                DeviceBindingSource source = action.Bindings[i] as DeviceBindingSource;
                if (!ReferenceEquals(source, null)) return source;
            }
            return null;
        }

        internal static BindingSource Keyboard(PlayerAction action, bool preferMouse)
        {
            BindingSource key = null;
            for (int i = 0; i < action.Bindings.Count; i++)
            {
                BindingSource binding = action.Bindings[i];
                if (binding is MouseBindingSource) return binding;
                if (binding is KeyBindingSource && ReferenceEquals(key, null))
                {
                    if (!preferMouse) return binding;
                    key = binding;
                }
            }
            return key;
        }

        // GVK clears the entire action before listening for one new input.
        // Keep the other device's binding. A tutorial can also clear an action
        // without ever listening, so never repopulate an empty action here.
        private sealed class Rebind
        {
            private readonly PlayerAction action;
            private readonly List<DeviceBindingSource> pads = new List<DeviceBindingSource>();
            private BindingSource key;
            private bool listening;

            internal Rebind(PlayerAction action)
            {
                this.action = action;
                Sync();
            }

            internal void Sync()
            {
                pads.Clear();
                foreach (BindingSource source in action.Bindings)
                    if (source is DeviceBindingSource) pads.Add((DeviceBindingSource)source);
                key = Keyboard(action, false);
                listening = false;
            }

            internal void Update(KeyboardLayout keys, int row)
            {
                if (action.IsListeningForBinding) { listening = true; return; }
                DeviceBindingSource currentPad = Source(action);
                BindingSource currentKey = Keyboard(action, false);
                if (!ReferenceEquals(currentKey, null) && (listening || !ReferenceEquals(key, currentKey)))
                {
                    if (ReferenceEquals(currentPad, null))
                        foreach (DeviceBindingSource pad in pads) action.AddBinding(pad);
                    if (listening || (ReferenceEquals(currentPad, null) && pads.Count > 0)) keys.Read(row, action);
                    Sync();
                }
                else if (listening && !ReferenceEquals(currentPad, null))
                {
                    foreach (BindingSource source in keys[row]) action.AddBinding(source);
                    Sync();
                }
                listening = false;
            }
        }

        internal void CheckRebinds()
        {
            for (int i = 0; i < shared.Length; ++i)
                if (shared[i] != null) shared[i].Update(Keys, i);
        }

        private static Button Control(PlayerAction action)
        {
            DeviceBindingSource source = Source(action);
            return ReferenceEquals(source, null) ? Button.None : source.Control;
        }

        // GVK can restore individual defaults, e.g. after its tutorial. Only
        // replace a restored binding. Leave deliberately disabled actions alone.
        internal void Refresh(Layout layout)
        {
            for (int i = 0; i < actions.Length; i++)
            {
                if (actions[i].IsListeningForBinding || refreshDefaults[i] == Button.None || Control(actions[i]) != refreshDefaults[i]) continue;
                Button wanted = i < Layout.Ultimate ? layout[i] : layout.Special(i == Layout.Ultimate);
                if (wanted == refreshDefaults[i]) continue;
                Change(actions[i], wanted);
                if (i < Layout.Ultimate) shared[i].Sync();
            }
            for (int i = 0; i < keyboard.Length; ++i)
            {
                PlayerAction action = keyboard[i];
                if (action == null || action.IsListeningForBinding || action.Bindings.Count == 0) continue;
                if (!Keys.Matches(i, action) && defaults.Matches(i, action))
                {
                    SetKeys(action, Keys[i]);
                    shared[i].Sync();
                }
            }
        }

        // InControl's RemoveBinding leaves the old source visible until the
        // next input poll. Rebuild only the affected action for immediate edits.
        private static void SetKeys(PlayerAction action, BindingSource[] keys)
        {
            var other = new List<BindingSource>();
            foreach (BindingSource source in action.Bindings)
                if (!(source is KeyBindingSource || source is MouseBindingSource)) other.Add(source);
            action.ClearBindings();
            foreach (BindingSource key in keys) Add(action, key);
            foreach (BindingSource source in other) Add(action, source);
        }

        private static void Add(PlayerAction action, BindingSource source)
        {
            if (!action.AddBinding(source))
                throw new InvalidOperationException("Could not bind " + action.Name);
        }

        private static void Change(PlayerAction action, Button button)
        {
            DeviceBindingSource before = Source(action);
            if (button == Button.None)
            {
                var retained = new List<BindingSource>();
                foreach (BindingSource source in action.Bindings)
                    if (!(source is DeviceBindingSource)) retained.Add(source);
                action.ClearBindings();
                foreach (BindingSource source in retained) Add(action, source);
            }
            else if (ReferenceEquals(before, null)) Add(action, new DeviceBindingSource(button));
            else if (!action.ReplaceBinding(before, new DeviceBindingSource(button)))
                throw new InvalidOperationException("Could not bind " + action.Name);
        }

        internal void Apply(Layout layout)
        {
            Apply(layout, null);
        }

        internal void Apply(Layout layout, KeyboardLayout keys)
        {
            Button[] target = new Button[actions.Length];
            for (int i = 0; i < Layout.Ultimate; i++) target[i] = layout[i];
            // The game checks both inputs in the same frame. A single button can
            // supply both presses, or the normal timed combo can follow the two actions.
            target[Layout.Ultimate] = layout.Special(true);
            target[Layout.Ultimate + 1] = layout.Special(false);
            ApplyButtons(target, keys);
        }

        internal void Restore()
        {
            ApplyButtons(original, originalKeys);
            // MenuClose is outside the remappable gamepad actions.
            if (!ReferenceEquals(addedMenuBack, null) && ReferenceEquals(Source(Input.MenuClose), addedMenuBack))
                Change(Input.MenuClose, Button.None);
        }

        private void ApplyButtons(Button[] target, KeyboardLayout keys)
        {
            Button[] before = Array.ConvertAll<PlayerAction, Button>(actions, Control);
            KeyboardLayout prior = new KeyboardLayout();
            for (int i = 0; i < keyboard.Length; ++i)
                if (keyboard[i] != null) prior.Read(i, keyboard[i]);
            try
            {
                ApplyChanges(target, keys);
            }
            catch
            {
                ApplyChanges(before, prior);
                throw;
            }
            if (keys != null) Keys = keys.Copy();
            foreach (Rebind binding in shared)
                if (binding != null) binding.Sync();
        }

        private void ApplyChanges(Button[] buttons, KeyboardLayout keys)
        {
            for (int i = 0; i < actions.Length; ++i)
                if (Control(actions[i]) != buttons[i]) Change(actions[i], buttons[i]);
            if (keys == null) return;
            for (int i = 0; i < keyboard.Length; ++i)
                if (keyboard[i] != null && !keys.Matches(i, keyboard[i])) SetKeys(keyboard[i], keys[i]);
        }
    }
}
