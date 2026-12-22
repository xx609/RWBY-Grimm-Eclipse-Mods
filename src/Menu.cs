using System;
using InControl;
using UnityEngine;
using Button = InControl.InputControlType;

namespace BetterController
{
    public sealed partial class Editor
    {
        private const int Width = 744, Height = 784;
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
                    Label(new Rect(16, 0, 372, 39), "Controller bindings     F7   /   hold " + (ps ? "L1 + R1" : "LB + RB"),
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
            Label(new Rect(26, 15, 350, 48), "Controller bindings", 32, Color.white, TextAnchor.MiddleLeft, true);
            string name = device == InputDevice.Null || string.IsNullOrEmpty(device.Name) ? "No controller detected" : device.Name;
            Label(new Rect(380, 19, 336, 40), name, 17, Muted, TextAnchor.MiddleRight, false);
            Label(new Rect(28, 61, 300, 28), "GAMEPLAY", 15, Muted, TextAnchor.MiddleLeft, true);
            Label(new Rect(378, 61, 284, 28), "BUTTON", 15, Muted, TextAnchor.MiddleCenter, true);

            for (int i = 0; i < Layout.Actions.Length; ++i) DrawRow(i, 95 + i * 41);
            Label(new Rect(18, 630, 708, 36), Hint(), 18, Gold, TextAnchor.MiddleCenter, false);
            Label(new Rect(18, 666, 708, 32), Instructions(), 17, Muted, TextAnchor.MiddleCenter, false);

            if (mode == Mode.Browse)
            {
                Footer(ApplyRow, 24, "Apply & close");
                Footer(DefaultsRow, 260, "Defaults");
                Footer(CancelRow, 496, "Discard");
            }
            else if (mode == Mode.Listen)
            {
                if (Click(new Rect(260, 712, 224, 48), "Cancel capture", Slate)) Back();
            }
            else
            {
                if (Click(new Rect(140, 712, 224, 48), "Use button", Ruby)) Bind(Choice);
                if (Click(new Rect(380, 712, 224, 48), "Cancel", Slate)) Back();
            }
        }

        private void DrawRow(int row, int y)
        {
            bool focus = row == selected;
            bool active = mode == Mode.Browse || (focus && mode == Mode.Choose);
            Rect area = new Rect(24, y, 696, 38);
            bool hover = active && area.Contains(Event.current.mousePosition);
            Fill(area, focus ? Selected : hover ? Hover : Slate);
            if (focus) Fill(new Rect(24, y, 5, 38), Ruby);
            Label(new Rect(44, y, 275, 38), Layout.Actions[row], 20, Color.white, TextAnchor.MiddleLeft, focus);
            string value = draft.Label(row, ps);
            if (focus && mode == Mode.Choose) value = draft.ButtonLabel(Choice, ps);
            if (focus && mode == Mode.Listen)
                value = waitingForRelease ? "Release buttons" : "Press a button...";
            Label(new Rect(366, y, 308, 38), value, 20, focus ? Gold : Color.white, TextAnchor.MiddleCenter, true);
            if (!active) return;
            if (Arrow(320, y, "<")) { selected = row; Cycle(-1); }
            if (Arrow(674, y, ">")) { selected = row; Cycle(1); }
            if (Hit(new Rect(24, y, 296, 38)) || Hit(new Rect(366, y, 308, 38))) Activate(row);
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
                return "Press the new button for " + Layout.Actions[selected] + "   (" +
                    Mathf.Max(0, Mathf.CeilToInt(listenUntil - Time.realtimeSinceStartup)) + "s)";
            if (mode == Mode.Choose)
            {
                if (Choice == Button.None) return "Ultimate will use Dodge + Interact.";
                int other = draft.Occupant(Choice);
                if (other < 0 || other == selected) return "Confirm to use " + draft.ButtonLabel(Choice, ps) + ".";
                if (draft[selected] == Button.None) return "Used by " + Layout.Actions[other] + ". Pick a free button.";
                return "Confirm to swap with " + Layout.Actions[other] + ".";
            }
            if (status != null && Time.realtimeSinceStartup < statusUntil) return status;
            if (selected == Layout.LockOn) return "G or middle click also locks on. Flick the right stick or scroll to switch.";
            return selected == Layout.Ultimate ? "Use Dodge + Interact together, or assign a free button." :
                "Choosing an occupied button swaps the two actions.";
        }

        private string Instructions()
        {
            string ok = ps ? "Cross" : "A";
            string back = ps ? "Circle" : "B";
            if (mode == Mode.Listen) return "Face buttons, triggers, bumpers, stick clicks or D-pad. Esc or Start cancels.";
            if (mode == Mode.Choose) return "Left / right to browse     " + ok + " or Enter to use     " + back + " or Esc to cancel";
            return "Up / down to move     " + ok + " or Enter to select     Left / right to choose     " + back + " or Esc to exit";
        }

        private void Footer(int row, int x, string title)
        {
            Rect rect = new Rect(x, 712, 224, 48);
            if (selected == row) Fill(new Rect(x - 3, 709, 230, 54), Color.white);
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
