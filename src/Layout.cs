using System;
using System.Globalization;
using Button = InControl.InputControlType;

namespace BetterController
{
    // The order of these rows is part of the v1 save format.
    internal sealed class Layout
    {
        internal const int Dodge = 4, Interact = 6, Ultimate = 11, LockOn = 12;
        internal static readonly string[] Actions = {
            "Light attack", "Heavy attack", "Ranged attack", "Jump",
            "Dodge / sprint", "Counter", "Interact / revive", "Center camera",
            "Use power-up", "Taunt", "Skills", "Ultimate", "Lock on / release"
        };
        internal static readonly Button[] Buttons = {
            Button.Action1, Button.Action2, Button.Action3, Button.Action4,
            Button.LeftBumper, Button.RightBumper, Button.LeftTrigger, Button.RightTrigger,
            Button.LeftStickButton, Button.RightStickButton, Button.DPadUp,
            Button.DPadRight, Button.DPadDown, Button.DPadLeft
        };
        private static readonly string[] Xbox = {
            "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "LS click", "RS click",
            "D-pad up", "D-pad right", "D-pad down", "D-pad left"
        };
        private static readonly string[] PlayStation = {
            "Cross", "Circle", "Square", "Triangle", "L1", "R1", "L2", "R2", "L3", "R3",
            "D-pad up", "D-pad right", "D-pad down", "D-pad left"
        };
        private readonly Button[] values = {
            Button.Action3, Button.Action4, Button.RightTrigger, Button.Action1,
            Button.LeftBumper, Button.Action2, Button.RightBumper, Button.LeftTrigger,
            Button.RightStickButton, Button.DPadDown, Button.DPadUp, Button.None, Button.LeftStickButton
        };

        internal Button this[int index] { get { return values[index]; } }

        internal Layout Copy()
        {
            Layout copy = new Layout();
            values.CopyTo(copy.values, 0);
            return copy;
        }

        internal string Label(int row, bool ps)
        {
            return ButtonLabel(values[row], ps);
        }

        internal string ButtonLabel(Button button, bool ps)
        {
            if (button == Button.None) return Label(Dodge, ps) + " + " + Label(Interact, ps);
            return (ps ? PlayStation : Xbox)[Array.IndexOf(Buttons, button)];
        }

        internal int Occupant(Button button)
        {
            return button == Button.None ? -1 : Array.IndexOf(values, button);
        }

        internal Button Special(bool left)
        {
            return values[Ultimate] == Button.None ? values[left ? Dodge : Interact] : values[Ultimate];
        }

        // A taken button swaps places. An unassigned Ultimate has no spare button to exchange.
        internal bool Assign(int row, Button button, out int other)
        {
            other = -1;
            if (button == Button.None && row == Ultimate)
            {
                values[row] = button;
                return true;
            }
            if (Array.IndexOf(Buttons, button) < 0) return false;
            if (values[row] == button) return true;
            other = Occupant(button);
            if (other >= 0)
            {
                if (values[row] == Button.None) return false;
                values[other] = values[row];
            }
            values[row] = button;
            return true;
        }

        internal string Encode()
        {
            string[] codes = new string[values.Length];
            for (int i = 0; i < values.Length; ++i)
                codes[i] = ((int)values[i]).ToString(CultureInfo.InvariantCulture);
            return string.Join(",", codes);
        }

        internal static Layout Decode(string saved)
        {
            Layout result = new Layout();
            if (string.IsNullOrEmpty(saved)) return result;
            string[] codes = saved.Split(',');
            if (codes.Length != Actions.Length && codes.Length != LockOn) return result;
            for (int i = 0; i < codes.Length; ++i)
            {
                int code;
                if (!int.TryParse(codes[i], NumberStyles.None, CultureInfo.InvariantCulture, out code))
                    return new Layout();
                Button button = (Button)code;
                if (i == Ultimate && button == Button.None) continue;
                if (Array.IndexOf(Buttons, button) < 0 || Array.IndexOf(result.values, button, 0, i) >= 0)
                    return new Layout();
                result.values[i] = button;
            }
            // Earlier layouts have twelve rows. Keep every existing assignment,
            // including a dedicated Ultimate on the left stick, when upgrading.
            if (codes.Length == LockOn && result.Occupant(Button.LeftStickButton) != LockOn)
            {
                result.values[LockOn] = Button.None;
                foreach (Button button in Buttons)
                    if (result.Occupant(button) < 0) { result.values[LockOn] = button; break; }
            }
            return result;
        }
    }
}
