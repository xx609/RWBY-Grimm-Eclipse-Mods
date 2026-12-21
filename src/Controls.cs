using System;
using InControl;
using UnityEngine;
using Button = InControl.InputControlType;

namespace BetterController
{
    public sealed partial class Editor
    {
        private enum Mode { Browse, Listen, Choose }
        private Mode mode;
        private int selected;
        private int choice;
        private bool waitingForRelease;
        private float listenUntil;

        private static readonly int ApplyRow = Layout.Actions.Length;
        private static readonly int DefaultsRow = ApplyRow + 1;
        private static readonly int CancelRow = ApplyRow + 2;

        private void HandleInput(InputDevice pad)
        {
            if (Input.GetKeyDown(KeyCode.F7)) { closing = true; return; }
            if (Input.GetKeyDown(KeyCode.Escape) || (mode != Mode.Listen && pad.Action2.WasPressed))
            {
                Back();
                return;
            }

            if (mode == Mode.Listen)
            {
                if (Time.realtimeSinceStartup >= listenUntil || pad.MenuWasPressed)
                {
                    Back();
                    return;
                }
                Button pressed = ReadButton(pad, waitingForRelease);
                if (waitingForRelease) waitingForRelease = pressed != Button.None;
                else if (pressed != Button.None) Bind(pressed);
                return;
            }

            bool left = Input.GetKeyDown(KeyCode.LeftArrow) || pad.DPadLeft.WasPressed || pad.LeftStickLeft.WasPressed;
            bool right = Input.GetKeyDown(KeyCode.RightArrow) || pad.DPadRight.WasPressed || pad.LeftStickRight.WasPressed;
            if (left || right)
            {
                if (selected < ApplyRow) Cycle(left ? -1 : 1);
                else selected = ApplyRow + (selected - ApplyRow + (left ? 2 : 1)) % 3;
                return;
            }

            if (mode == Mode.Browse)
            {
                bool up = Input.GetKeyDown(KeyCode.UpArrow) || pad.DPadUp.WasPressed || pad.LeftStickUp.WasPressed;
                bool down = Input.GetKeyDown(KeyCode.DownArrow) || pad.DPadDown.WasPressed || pad.LeftStickDown.WasPressed;
                if (up || down)
                {
                    selected = (Math.Min(selected, ApplyRow) + (up ? ApplyRow : 1)) % (ApplyRow + 1);
                    status = null;
                    return;
                }
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || pad.Action1.WasPressed)
                Activate(selected);
        }

        // GetControl returns InControl's neutral control for unsupported buttons.
        internal static Button ReadButton(InputDevice pad, bool held)
        {
            foreach (Button button in Layout.Buttons)
            {
                InputControl control = pad.GetControl(button);
                if (held ? control.IsPressed : control.WasPressed)
                    return button;
            }
            return Button.None;
        }

        private void Activate(int row)
        {
            if (mode == Mode.Choose) { Bind(Choice); return; }
            selected = row;
            if (row == ApplyRow) Save();
            else if (row == DefaultsRow)
            {
                draft = new Layout();
                Notify("Default layout selected. Apply to save it.");
            }
            else if (row == CancelRow) closing = true;
            else
            {
                status = null;
                mode = Mode.Listen;
                waitingForRelease = true;
                listenUntil = Time.realtimeSinceStartup + 10;
            }
        }

        private Button Choice
        {
            get { return choice == Layout.Buttons.Length ? Button.None : Layout.Buttons[choice]; }
        }

        private void Cycle(int step)
        {
            int count = Layout.Buttons.Length + (selected == Layout.Ultimate ? 1 : 0);
            if (mode != Mode.Choose)
            {
                choice = Array.IndexOf(Layout.Buttons, draft[selected]);
                if (choice < 0) choice = count - 1;
            }
            mode = Mode.Choose;
            choice = (choice + step + count) % count;
        }

        private void Bind(Button button)
        {
            int other;
            mode = Mode.Browse;
            if (!draft.Assign(selected, button, out other))
                Notify(Layout.Actions[other] + " uses this button. Pick a free button for Ultimate.");
            else if (other >= 0)
                Notify("Swapped " + Layout.Actions[selected] + " and " + Layout.Actions[other] + ".");
            else Notify(Layout.Actions[selected] + " set to " + draft.Label(selected, ps) + ".");
        }

        private void Back()
        {
            if (mode == Mode.Browse) closing = true;
            else { mode = Mode.Browse; status = null; }
        }
    }
}
