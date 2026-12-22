using System;
using InControl;
using UnityEngine;
using Button = InControl.InputControlType;

namespace BetterController
{
    public sealed partial class Editor
    {
        private enum Mode { Browse, Listen, Choose }
        private enum Page { Controller, Keyboard, More }
        private Page page;
        private Mode mode;
        private KeyCombo pending;
        private static readonly Mouse[] MouseButtons = {
            Mouse.LeftButton, Mouse.RightButton, Mouse.MiddleButton, Mouse.Button4,
            Mouse.Button5, Mouse.Button6, Mouse.Button7
        };
        private int selected;
        private int choice;
        private bool waitingForRelease;
        private float listenUntil;

        private string[] Rows { get { return page == Page.More ? KeyboardLayout.MoreActions : Layout.Actions; } }
        private int ApplyRow { get { return Rows.Length; } }
        private int DefaultsRow { get { return ApplyRow + 1; } }
        private int AllRow { get { return ApplyRow + 2; } }
        private int CancelRow { get { return ApplyRow + 3; } }
        private int KeyRow(int row) { return page == Page.More ? Layout.Actions.Length + row : row; }

        private void SwitchPage(Page next)
        {
            page = next;
            selected = 0;
            status = null;
        }

        private void EditRow(int row, bool clear)
        {
            selected = row;
            if (page == Page.Controller)
            {
                Bind(clear ? Button.None : new Layout()[row]);
                return;
            }
            if (clear) draftKeys.Unbind(KeyRow(row));
            else draftKeys.Reset(KeyRow(row));
            Notify(Rows[row] + (clear ? " unbound." : " reset to default.") + " Apply to save.");
        }

        private void HandleInput(InputDevice pad)
        {
            if (Input.GetKeyDown(KeyCode.F7)) { closing = true; return; }
            if (Input.GetKeyDown(KeyCode.Escape) || ((mode != Mode.Listen || page != Page.Controller) && pad.Action2.WasPressed))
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
                if (page != Page.Controller) { ListenForKey(); return; }
                Button pressed = ReadButton(pad, waitingForRelease);
                if (waitingForRelease) waitingForRelease = pressed != Button.None;
                else if (pressed != Button.None) Bind(pressed);
                return;
            }

            if (mode == Mode.Browse)
            {
                if (Input.GetKeyDown(KeyCode.Tab) || pad.RightBumper.WasPressed || pad.LeftBumper.WasPressed)
                {
                    SwitchPage((Page)(((int)page + (pad.LeftBumper.WasPressed ? 2 : 1)) % 3));
                    return;
                }
                if (selected < ApplyRow)
                {
                    if (Input.GetKeyDown(KeyCode.Delete) || pad.Action3.WasPressed) { EditRow(selected, true); return; }
                    if (Input.GetKeyDown(KeyCode.R) || pad.Action4.WasPressed) { EditRow(selected, false); return; }
                }
            }

            bool left = Input.GetKeyDown(KeyCode.LeftArrow) || pad.DPadLeft.WasPressed || pad.LeftStickLeft.WasPressed;
            bool right = Input.GetKeyDown(KeyCode.RightArrow) || pad.DPadRight.WasPressed || pad.LeftStickRight.WasPressed;
            if (left || right)
            {
                if (selected >= ApplyRow) selected = ApplyRow + (selected - ApplyRow + (left ? 3 : 1)) % 4;
                else if (page == Page.Controller) Cycle(left ? -1 : 1);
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

        private void ListenForKey()
        {
            KeyCombo single = KeyCombo.Detect(false);
            if (waitingForRelease)
            {
                waitingForRelease = single.Count != 0 || Input.GetMouseButton(0);
                return;
            }
            if (single.Count != 0)
            {
                // Wait for release so a modifier can be a key or part of a chord.
                KeyCombo combo = KeyCombo.Detect(true);
                if (combo.Count > pending.Count) pending = combo;
                if (pending.Count == 0) pending = single;
                return;
            }
            BindingSource source = null;
            if (pending.Count != 0) source = new KeyBindingSource(pending);
            else
            {
                for (int i = 0; i < MouseButtons.Length; i++)
                {
                    if (!Input.GetMouseButtonDown(i)) continue;
                    if (i == 0 && OverCancel()) return;
                    source = new MouseBindingSource(MouseButtons[i]);
                    break;
                }
            }
            if (ReferenceEquals(source, null)) return;
            mode = Mode.Browse;
            draftKeys.Assign(KeyRow(selected), source);
            Notify(Rows[selected] + " set to " + draftKeys.Label(KeyRow(selected)) + ".");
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
            else if (row == DefaultsRow || row == AllRow)
            {
                if (row == AllRow || page == Page.Controller) draft = new Layout();
                if (row == AllRow || page != Page.Controller) draftKeys = new KeyboardLayout();
                Notify((row == AllRow ? "All controls" : page == Page.Controller ? "Controller" : "Keyboard and mouse") +
                    " reset to defaults. Apply to save.");
            }
            else if (row == CancelRow) closing = true;
            else
            {
                status = null;
                mode = Mode.Listen;
                pending = new KeyCombo();
                waitingForRelease = true;
                listenUntil = Time.realtimeSinceStartup + 10;
            }
        }

        private Button Choice
        {
            get { return choice == Layout.Buttons.Length ? Button.None :
                choice > Layout.Buttons.Length ? Layout.Combo : Layout.Buttons[choice]; }
        }

        private void Cycle(int step)
        {
            int count = Layout.Buttons.Length + (selected == Layout.Ultimate ? 2 : 1);
            if (mode != Mode.Choose)
            {
                choice = Array.IndexOf(Layout.Buttons, draft[selected]);
                if (choice < 0) choice = draft[selected] == Layout.Combo ? count - 1 : Layout.Buttons.Length;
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
            else if (other >= 0 && draft[other] == Button.None)
                Notify(Layout.Actions[selected] + " now uses this button. " + Layout.Actions[other] + " is unbound.");
            else if (other >= 0)
                Notify("Swapped " + Layout.Actions[selected] + " and " + Layout.Actions[other] + ".");
            else if (button == Button.None)
                Notify(Layout.Actions[selected] + " unbound. Apply to save.");
            else Notify(Layout.Actions[selected] + " set to " + draft.Label(selected, ps) + ".");
        }

        private void Back()
        {
            if (mode == Mode.Browse) closing = true;
            else { mode = Mode.Browse; status = null; }
        }
    }
}
