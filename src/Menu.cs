using System;
using InControl;
using UnityEngine;
using Button = InControl.InputControlType;

namespace BetterController
{
    public sealed partial class Editor
    {
        private const int Width = 864, Height = 816;
        private static readonly Rect CancelCapture = new Rect(322, 744, 220, 48);
        private static readonly Color Ink = new Color32(18, 20, 28, 255);
        private static readonly Color Slate = new Color32(34, 38, 49, 255);
        private static readonly Color Hover = new Color32(54, 59, 73, 255);
        private static readonly Color Selected = new Color32(79, 36, 51, 255);
        private static readonly Color Ruby = new Color32(202, 38, 72, 255);
        private static readonly Color Accent = new Color32(255, 129, 147, 255);
        private static readonly Color Muted = new Color32(182, 192, 210, 255);
        private static readonly Color Gold = new Color32(255, 211, 132, 255);
        private GUIStyle text;

        private void OnGUI()
        {
            if (bindings == null || closing) return;
            if (!available && !enemyLock.Active && Time.unscaledTime >= enemyLock.MissUntil) return;
            if (text == null)
            {
                text = new GUIStyle(GUI.skin.label);
                text.padding = new RectOffset();
                text.wordWrap = false;
                text.richText = false;
                text.clipping = TextClipping.Clip;
            }

            int oldDepth = GUI.depth;
            Color oldColor = GUI.color;
            Matrix4x4 matrix = GUI.matrix;
            try
            {
                GUI.depth = -5000;
                GUI.color = Color.white;
                if (!available)
                {
                    if (Event.current.type == EventType.Repaint) DrawLock();
                    return;
                }
                float scale = Mathf.Min(Screen.width / (Width + 32f), Screen.height / (Height + 32f));
                if (!opened)
                {
                    float hintScale = Mathf.Min(Screen.width / 1100f, Screen.height / 800f);
                    GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width - 404 * hintScale, 16 * hintScale, 0),
                        Quaternion.identity, new Vector3(hintScale, hintScale, 1));
                    Rect hint = new Rect(0, 0, 388, 39);
                    Fill(hint, hint.Contains(Event.current.mousePosition) ? Hover : new Color(0.05f, 0.06f, 0.09f, .88f));
                    Fill(new Rect(0, 0, 4, 39), Ruby);
                    Label(new Rect(16, 0, 372, 39), "Key bindings      F7   /   hold " + (ps ? "L1 + R1" : "LB + RB"),
                        17, Color.white, TextAnchor.MiddleLeft, true);
                    if (Hit(hint)) Open();
                    return;
                }

                GUI.matrix = Matrix4x4.identity;
                Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, .68f));
                GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - Width * scale) / 2,
                    (Screen.height - Height * scale) / 2, 0), Quaternion.identity, new Vector3(scale, scale, 1));
                DrawMenu();
            }
            finally
            {
                GUI.matrix = matrix;
                GUI.color = oldColor;
                GUI.depth = oldDepth;
            }
        }

        private void DrawLock()
        {
            float scale = Mathf.Clamp(Screen.height / 900f, .8f, 2f);
            Vector3 screen;
            if (enemyLock.Marker(out screen))
            {
                GUI.matrix = Matrix4x4.TRS(new Vector3(screen.x, Screen.height - screen.y, 0),
                    Quaternion.Euler(0, 0, 45), new Vector3(scale, scale, 1));
                // A hollow diamond with a dark outline stays visible on light
                // and dark enemies while leaving the impact point visible.
                Outline(11, 5, Ink);
                Outline(9.5f, 2, Color.white);
                Fill(new Rect(-3, -3, 6, 6), Ink);
                Fill(new Rect(-2, -2, 4, 4), Gold);
            }
            else if (Time.unscaledTime < enemyLock.MissUntil)
            {
                GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width * .5f, Screen.height * .64f, 0),
                    Quaternion.identity, new Vector3(scale, scale, 1));
                Fill(new Rect(-110, 0, 220, 36), new Color(.05f, .06f, .09f, .78f));
                Label(new Rect(-110, 0, 220, 36), "No enemy in view", 18, Color.white, TextAnchor.MiddleCenter, true);
            }
        }

        private static void Outline(float radius, float width, Color color)
        {
            Fill(new Rect(-radius, -radius, 2 * radius, width), color);
            Fill(new Rect(-radius, radius - width, 2 * radius, width), color);
            Fill(new Rect(-radius, -radius, width, 2 * radius), color);
            Fill(new Rect(radius - width, -radius, width, 2 * radius), color);
        }

        private void DrawMenu()
        {
            Fill(new Rect(0, 0, Width, Height), Ink);
            Fill(new Rect(0, 0, Width, 5), Ruby);
            Label(new Rect(26, 12, 295, 48), "Key bindings", 31, Color.white, TextAnchor.MiddleLeft, true);
            string name = device == InputDevice.Null || string.IsNullOrEmpty(device.Name) ? "No controller detected" : device.Name;
            Label(new Rect(310, 16, 530, 40), page == Page.Controller ? name : "Keyboard & mouse",
                17, Muted, TextAnchor.MiddleRight, false);
            Tab(Page.Controller, 24, "Controller");
            Tab(Page.Keyboard, 298, "Keyboard & mouse");
            Tab(Page.More, 572, "More keys");
            for (int i = 0; i < Rows.Length; ++i) DrawRow(i, 123 + i * 41);
            Label(new Rect(18, 660, Width - 36, 36), Hint(), 18, Gold, TextAnchor.MiddleCenter, false);
            Label(new Rect(18, 696, Width - 36, 32), Instructions(), 17, Muted, TextAnchor.MiddleCenter, false);

            if (mode == Mode.Browse)
            {
                Footer(ApplyRow, 24, "Apply & close");
                Footer(DefaultsRow, 230, page == Page.Controller ? "Reset controller" : "Reset keyboard");
                Footer(AllRow, 436, "Reset all");
                Footer(CancelRow, 642, "Discard");
            }
            else if (mode == Mode.Listen)
            {
                if (Click(CancelCapture, "Cancel capture", Slate)) Back();
            }
            else
            {
                if (Click(new Rect(202, 744, 222, 48), "Use button", Ruby)) Bind(Choice);
                if (Click(new Rect(440, 744, 222, 48), "Cancel", Slate)) Back();
            }
        }

        private static bool OverCancel()
        {
            float scale = Mathf.Min(Screen.width / (Width + 32f), Screen.height / (Height + 32f));
            Vector3 position = Input.mousePosition;
            return CancelCapture.Contains(new Vector2((position.x - Screen.width * .5f) / scale + Width * .5f,
                (Screen.height * .5f - position.y) / scale + Height * .5f));
        }

        private void Tab(Page tab, int x, string title)
        {
            Rect area = new Rect(x, 64, 268, 43);
            bool current = page == tab;
            bool hover = mode == Mode.Browse && area.Contains(Event.current.mousePosition);
            Fill(area, current ? Selected : hover ? Hover : Slate);
            if (current) Fill(new Rect(x, 104, 268, 3), Ruby);
            Label(area, title, 19, current || hover ? Color.white : Muted, TextAnchor.MiddleCenter, true);
            if (mode == Mode.Browse && Hit(area)) SwitchPage(tab);
        }

        private void DrawRow(int row, int y)
        {
            bool focus = row == selected;
            bool active = mode == Mode.Browse || (focus && mode == Mode.Choose);
            Rect area = new Rect(24, y, 626, 38);
            bool hover = active && area.Contains(Event.current.mousePosition);
            Fill(area, focus ? Selected : hover ? Hover : Slate);
            if (focus) Fill(new Rect(24, y, 5, 38), Ruby);
            Label(new Rect(42, y, 255, 38), Rows[row], 19, Color.white, TextAnchor.MiddleLeft, focus);
            string value = page == Page.Controller ? draft.Label(row, ps) : draftKeys.Label(KeyRow(row));
            if (focus && mode == Mode.Choose) value = draft.ButtonLabel(Choice, ps);
            if (focus && mode == Mode.Listen)
                value = waitingForRelease ? "Release controls" : page == Page.Controller ? "Press a button..." : "Press a key or click...";
            Label(new Rect(336, y, 270, 38), value, value.Length > 21 ? 16 : 19,
                value == "Unbound" || value == "Combo unavailable" ? Accent : focus ? Gold : Color.white, TextAnchor.MiddleCenter, true);
            if (!active) return;
            if (page == Page.Controller)
            {
                if (Arrow(290, y, "<")) { selected = row; Cycle(-1); }
                if (Arrow(604, y, ">")) { selected = row; Cycle(1); }
                if (Hit(new Rect(24, y, 266, 38)) || Hit(new Rect(336, y, 268, 38))) Activate(row);
            }
            else if (Hit(area)) Activate(row);
            if (mode != Mode.Browse) return;
            if (RowButton(655, y, 84, "Reset")) EditRow(row, false);
            if (RowButton(744, y, 96, "Unbind")) EditRow(row, true);
        }

        private bool RowButton(int x, int y, int width, string title)
        {
            Rect area = new Rect(x, y, width, 38);
            bool hover = area.Contains(Event.current.mousePosition);
            Fill(area, hover ? Hover : Slate);
            Label(area, title, 16, hover ? Color.white : Muted, TextAnchor.MiddleCenter, false);
            return Hit(area);
        }

        private bool Arrow(int x, int y, string direction)
        {
            Rect rect = new Rect(x, y, 46, 38);
            Label(rect, direction, 23, rect.Contains(Event.current.mousePosition) ? Color.white : Accent,
                TextAnchor.MiddleCenter, true);
            return Hit(rect);
        }

        private string Hint()
        {
            if (mode == Mode.Listen)
                return "Choose a new input for " + Rows[selected] + "   (" +
                    Mathf.Max(0, Mathf.CeilToInt(listenUntil - Time.realtimeSinceStartup)) + "s)";
            if (mode == Mode.Choose)
            {
                if (Choice == Button.None) return "Confirm to unbind " + Rows[selected] + ".";
                if (Choice == Layout.Combo) return "Ultimate will use Dodge + Interact.";
                int other = draft.Occupant(Choice);
                if (other < 0 || other == selected) return "Confirm to use " + draft.ButtonLabel(Choice, ps) + ".";
                if (draft[selected] == Layout.Combo) return "Used by " + Layout.Actions[other] + ". Pick a free button.";
                if (draft[selected] == Button.None) return "Confirm to take this button and unbind " + Layout.Actions[other] + ".";
                return "Confirm to swap with " + Layout.Actions[other] + ".";
            }
            if (status != null && Time.realtimeSinceStartup < statusUntil) return status;
            if (selected >= ApplyRow) return "Reset changes are staged until you choose Apply & close.";
            if (page != Page.Controller) return "Select an action to bind a key or mouse button. Reset keyboard covers both keyboard tabs.";
            if (draft[Layout.Ultimate] == Layout.Combo && draft.Special(true) == Button.None)
                return "Bind Dodge and Interact to enable the Ultimate combo, or assign Ultimate its own button.";
            if (selected == Layout.LockOn) return "You can also edit the two lock shortcuts on the keyboard tabs.";
            return selected == Layout.Ultimate ? "Use Dodge + Interact together, or assign a free button." :
                "Choosing an occupied button swaps the two actions.";
        }

        private string Instructions()
        {
            string ok = ps ? "Cross" : "A";
            string back = ps ? "Circle" : "B";
            if (mode == Mode.Listen) return page == Page.Controller ?
                "Face buttons, triggers, bumpers, stick clicks or D-pad. Esc or Start cancels." :
                "Release the key to confirm. Esc cancels.";
            if (mode == Mode.Choose) return "Left / right to browse     " + ok + " or Enter to use     " + back + " or Esc to cancel";
            return "Tab / " + (ps ? "L1 R1" : "LB RB") + "  switch tabs      Enter / " + ok + "  bind      Del / " +
                (ps ? "Square" : "X") + "  unbind      R / " + (ps ? "Triangle" : "Y") + "  reset      Esc / " + back + "  exit";
        }

        private void Footer(int row, int x, string title)
        {
            Rect rect = new Rect(x, 744, 198, 48);
            if (selected == row) Fill(new Rect(x - 3, 741, 204, 54), Color.white);
            if (Click(rect, title, row == ApplyRow ? Ruby : Slate)) Activate(row);
        }

        private bool Click(Rect rect, string title, Color color)
        {
            Fill(rect, rect.Contains(Event.current.mousePosition) ? Hover : color);
            Label(rect, title, 19, Color.white, TextAnchor.MiddleCenter, true);
            return Hit(rect);
        }

        private static bool Hit(Rect rect)
        {
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void Label(Rect rect, string value, int size, Color color, TextAnchor alignment, bool bold)
        {
            text.normal.textColor = color;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.alignment = alignment;
            GUI.Label(rect, value, text);
        }
    }
}
