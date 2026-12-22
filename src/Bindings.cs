using System;
using InControl;
using Button = InControl.InputControlType;

namespace BetterController
{
    internal sealed class Bindings
    {
        internal readonly PlayerInput Input;
        private readonly PlayerAction[] actions;
        private readonly Button[] original;
        private readonly Rebind[] shared;

        internal Bindings(PlayerInput input)
        {
            Input = input;
            actions = new PlayerAction[] {
                input.Attack, input.Heavy, input.Shoot, input.Jump, input.Dodge, input.Counter,
                input.Interact, input.CameraCenter, input.UsePowerup, input.Taunt, input.ProgressionMenu,
                input.Special_Controller_LB, input.Special_Controller_RB
            };
            // A keyboard-only GVK profile may already be loaded at startup.
            Layout defaults = new Layout();
            shared = new Rebind[Layout.Ultimate + 1];
            for (int i = 0; i < Layout.Ultimate; i++)
                shared[i] = new Rebind(actions[i], defaults[i]);
            shared[Layout.Ultimate] = new Rebind(input.MenuClose, Button.Action2);
            original = new Button[actions.Length];
            for (int i = 0; i < actions.Length; i++)
                original[i] = RequiredSource(actions[i]).Control;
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
            private DeviceBindingSource pad;
            private BindingSource key;
            private bool listening;

            internal Rebind(PlayerAction action, Button fallback)
            {
                this.action = action;
                pad = Source(action) ?? new DeviceBindingSource(fallback);
                Update();
            }

            internal void Update()
            {
                if (action.IsListeningForBinding) { listening = true; return; }
                DeviceBindingSource currentPad = Source(action);
                BindingSource currentKey = Keyboard(action, false);
                if (!ReferenceEquals(currentKey, null))
                {
                    if (ReferenceEquals(currentPad, null) && (listening || !ReferenceEquals(key, currentKey)))
                        action.AddBinding(pad);
                    key = currentKey;
                }
                if (!ReferenceEquals(currentPad, null))
                {
                    pad = currentPad;
                    if (listening && ReferenceEquals(currentKey, null) && !ReferenceEquals(key, null))
                        action.AddBinding(key);
                }
                listening = false;
            }
        }

        internal void CheckRebinds()
        {
            foreach (Rebind binding in shared) binding.Update();
        }

        private static DeviceBindingSource RequiredSource(PlayerAction action)
        {
            DeviceBindingSource source = Source(action);
            if (ReferenceEquals(source, null))
                throw new InvalidOperationException("Missing controller binding for " + action.Name);
            return source;
        }

        // GVK can restore individual defaults, e.g. after its tutorial. Only
        // replace a restored binding. Leave deliberately disabled actions alone.
        internal void Refresh(Layout layout)
        {
            for (int i = 0; i < actions.Length; i++)
            {
                DeviceBindingSource source = Source(actions[i]);
                if (ReferenceEquals(source, null) || source.Control != original[i]) continue;
                Button wanted = i < Layout.Ultimate ? layout[i] : layout.Special(i == Layout.Ultimate);
                if (wanted != source.Control) Change(actions[i], source, wanted);
            }
        }

        private static void Change(PlayerAction action, DeviceBindingSource before, Button button)
        {
            if (!action.ReplaceBinding(before, new DeviceBindingSource(button)))
                throw new InvalidOperationException("Could not bind " + action.Name);
        }

        internal void Apply(Layout layout)
        {
            Button[] target = new Button[actions.Length];
            for (int i = 0; i < Layout.Ultimate; i++) target[i] = layout[i];
            // The game checks both inputs in the same frame. A single button can
            // supply both presses, or the normal timed combo can follow the two actions.
            target[Layout.Ultimate] = layout.Special(true);
            target[Layout.Ultimate + 1] = layout.Special(false);
            ApplyButtons(target);
        }

        internal void Restore() { ApplyButtons(original); }

        private void ApplyButtons(Button[] target)
        {
            DeviceBindingSource[] before = new DeviceBindingSource[actions.Length];
            for (int i = 0; i < actions.Length; ++i) before[i] = RequiredSource(actions[i]);
            int index = 0;
            try
            {
                for (; index < actions.Length; ++index)
                    if (before[index].Control != target[index])
                        Change(actions[index], before[index], target[index]);
            }
            catch
            {
                while (--index >= 0)
                    if (before[index].Control != target[index])
                        Change(actions[index], RequiredSource(actions[index]), before[index].Control);
                throw;
            }
            CheckRebinds();
        }
    }
}
