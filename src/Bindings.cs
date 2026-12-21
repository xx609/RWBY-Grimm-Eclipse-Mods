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

        internal Bindings(PlayerInput input)
        {
            Input = input;
            actions = new PlayerAction[] {
                input.Attack, input.Heavy, input.Shoot, input.Jump, input.Dodge, input.Counter,
                input.Interact, input.CameraCenter, input.UsePowerup, input.Taunt, input.ProgressionMenu,
                input.Special_Controller_LB, input.Special_Controller_RB
            };
            original = new Button[actions.Length];
            for (int i = 0; i < actions.Length; i++)
                original[i] = RequiredSource(actions[i]).Control;
        }

        internal void SetEnabled(bool enabled)
        {
            Input.ClearInputState();
            Input.Enabled = enabled;
        }

        private static DeviceBindingSource Source(PlayerAction action)
        {
            for (int i = 0; i < action.Bindings.Count; ++i)
            {
                DeviceBindingSource source = action.Bindings[i] as DeviceBindingSource;
                if (!ReferenceEquals(source, null)) return source;
            }
            return null;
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
        }
    }
}
