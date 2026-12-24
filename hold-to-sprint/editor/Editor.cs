using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace HoldToSprint
{
    internal sealed class Editor : Form
    {
        private readonly Stage stage = new Stage();
        private readonly CurvePlot plot = new CurvePlot();
        private readonly Button[] tracks = new Button[Names.Length];
        private readonly Button rate;
        private int trackIndex, rateIndex = 1;
        private readonly TrackBar timeline = new TrackBar();
        private readonly Dictionary<string, NumericUpDown> fields = new Dictionary<string, NumericUpDown>();
        private readonly List<Control> customArmControls = new List<Control>();
        private readonly Button play;
        private readonly Label status, key;
        private readonly Timer timer = new Timer();
        private readonly Stopwatch watch = Stopwatch.StartNew();
        private static readonly string[] Names = { "FootTravelDegrees", "FootLift", "FootPitch", "ArmDrive", "ElbowBend" };
        private static readonly Color Ink = Color.FromArgb(23, 32, 46);
        private readonly string path;
        private bool loading, running = true;
        private string fileText, draft;
        private readonly List<string> undo = new List<string>();
        private Control drag;
        private string dragStart;

        private sealed class NumberBox : NumericUpDown
        {
            internal bool Typing { get { return UserEdit; } }

            internal bool CancelTyping()
            {
                if (!UserEdit) return false;
                UserEdit = false;
                // UpdateEditText leaves an empty field untouched while typing.
                ChangingText = true;
                Text = Value.ToString("F" + DecimalPlaces, CultureInfo.CurrentCulture);
                return true;
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            NumberBox box = ActiveControl as NumberBox;
            if ((keyData == Keys.Left || keyData == Keys.Right) && drag == null && (box == null || !box.Typing))
            {
                StepFrame(keyData == Keys.Left ? -1 : 1);
                return true;
            }
            if (keyData != (Keys.Control | Keys.Z)) return base.ProcessCmdKey(ref msg, keyData);
            if (box != null && box.CancelTyping()) return true;
            if (drag != null) drag.Capture = false;
            if (undo.Count == 0) return true;
            int last = undo.Count - 1;
            LoadText(undo[last]);
            undo.RemoveAt(last);
            status.Text = draft == fileText ? "HoldToSprint.ini" : "Unsaved changes";
            return true;
        }

        // Store the exact INI text so undo also restores comments and formatting.
        private void Remember(string before)
        {
            if (before == draft) return;
            if (undo.Count == 100) undo.RemoveAt(0);
            undo.Add(before);
        }

        private void BeginDrag(Control control)
        {
            if (!control.Capture || drag != null) return;
            drag = control;
            dragStart = draft;
            drag.MouseCaptureChanged += EndDrag;
        }

        private void EndDrag(object sender, EventArgs e)
        {
            drag.MouseCaptureChanged -= EndDrag;
            drag = null;
            Remember(dragStart);
            dragStart = null;
        }

        private T Place<T>(T control, int x, int y, int width, int height) where T : Control
        {
            control.SetBounds(x, y, width, height);
            Controls.Add(control);
            return control;
        }

        private Label Caption(string text, int x, int y, int width, int size, bool bold)
        {
            var label = new Label { Text = text, Font = new Font("Segoe UI", size,
                bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel), ForeColor = Ink };
            return Place(label, x, y, width, size + 10);
        }

        private Button Command(string text, int x, int y, int width, bool primary, Action action)
        {
            var b = new Button { Text = text, FlatStyle = FlatStyle.Flat, BackColor = primary ? Ink : Color.White,
                ForeColor = primary ? Color.White : Ink, Cursor = Cursors.Hand };
            b.FlatAppearance.BorderColor = primary ? Ink : Color.LightGray;
            b.Click += delegate { action(); };
            return Place(b, x, y, width, 32);
        }

        private void Parameter(string name, string title, int y, decimal min, decimal max, int precision)
        {
            Label label = Caption(title, 566, y + 3, 143, 13, false);
            int scale = precision == 0 ? 1 : 100;
            var slider = new TrackBar { AutoSize = false, TickStyle = TickStyle.None, Minimum = (int)(min * scale),
                Maximum = (int)(max * scale), SmallChange = 1, LargeChange = Math.Max(1, (int)((max - min) * scale / 10)) };
            Place(slider, 708, y, 152, 29);
            var number = new NumberBox { DecimalPlaces = precision, Minimum = min, Maximum = max, Increment = 1m / scale };
            fields.Add(name, Place(number, 866, y, 76, 25));
            if (name == "ArmTrail" || name == "ArmSwing")
                customArmControls.AddRange(new Control[] { label, slider, number });
            slider.Scroll += delegate
            {
                BeginDrag(slider);
                number.Value = (decimal)slider.Value / scale;
            };
            number.ValueChanged += delegate
            {
                slider.Value = (int)Math.Round(number.Value * scale);
                if (!loading) Change(name, number.Value.ToString(CultureInfo.InvariantCulture));
            };
            slider.Value = (int)(number.Value * scale);
        }

        internal Editor(string config)
        {
            path = config;
            Text = "Hold to Sprint";
            Font = new Font("Segoe UI", 13, GraphicsUnit.Pixel);
            BackColor = Color.FromArgb(243, 245, 248);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScroll = true;
            ClientSize = new Size(964, 682);
            Caption("Sprint editor", 17, 12, 242, 24, true);
            status = Caption("HoldToSprint.ini", 194, 22, 223, 13, false);
            Command("Game setup", 425, 14, 115, false, Setup);
            Command("Defaults", 565, 14, 96, false, delegate
            {
                string before = draft;
                using (StreamReader reader = new StreamReader(typeof(Editor).Assembly.GetManifestResourceStream("HoldToSprint.ini")))
                    LoadText(reader.ReadToEnd());
                Remember(before);
                status.Text = "Defaults loaded. Save to apply.";
            });
            Command("Reload file", 671, 14, 104, false, Reload);
            Command("Save to project", 786, 14, 156, true, Save);
            Place(stage, 20, 64, 520, 330);
            play = Command("Pause", 20, 404, 86, false, delegate { Playback(!running); });
            timeline.Minimum = 0;
            timeline.Maximum = 1599;
            timeline.TickStyle = TickStyle.None;
            timeline.AutoSize = false;
            timeline.Scroll += delegate { Playback(false); Seek(timeline.Value / 1600f); };
            Place(timeline, 112, 407, 328, 29);
            rate = Command("Speed 0.5x", 448, 404, 92, false, delegate
            {
                rateIndex = (rateIndex + 1) % 3;
                rate.Text = new string[] { "Speed 0.25x", "Speed 0.5x", "Speed 1x" }[rateIndex];
            });
            Caption("Stride keys", 17, 445, 117, 17, true);
            key = Caption("Drag a point up or down", 145, 449, 385, 13, false);
            string[] labels = { "Foot travel (\u00b0)", "Foot lift", "Toe pitch (\u00b0)", "Arm drive", "Elbow bend (\u00b0)" };
            int[] widths = { 104, 80, 104, 96, 116 };
            int trackX = 20;
            for (int i = 0; i < tracks.Length; i++)
            {
                int index = i;
                tracks[i] = Command(labels[i], trackX, 475, widths[i], false, delegate
                {
                    trackIndex = index;
                    ShowTrack();
                });
                trackX += widths[i] + 5;
            }
            Place(plot, 20, 511, 520, 148);
            plot.Edit = ChangeKey;
            AddFrameButton(-1);
            AddFrameButton(1);

            Caption("Movement", 564, 62, 370, 17, true);
            Parameter("HoldSeconds", "Hold delay (s)", 99, .05m, 1, 2);
            Parameter("SpeedMultiplier", "Run speed (x)", 138, 1, 2.5m, 2);
            Parameter("Acceleration", "Accelerate (s)", 177, .04m, 1, 2);
            Parameter("Release", "Ease out (s)", 216, .04m, .5m, 2);
            Parameter("StickThreshold", "Stick threshold", 255, .1m, 1, 2);
            Caption("Animation", 564, 300, 370, 17, true);
            Parameter("StrideLength", "Stride length", 337, 3, 10, 2);
            Parameter("Lean", "Forward lean (deg)", 376, -Settings.BodyAngleLimit, Settings.BodyAngleLimit, 0);
            Parameter("TurnLean", "Turn lean (deg)", 415, -Settings.BodyAngleLimit, Settings.BodyAngleLimit, 0);
            Parameter("HipBounce", "Hip bounce (x)", 454, 0, 1.5m, 2);
            Parameter("Twist", "Body twist (deg)", 493, -Settings.BodyAngleLimit, Settings.BodyAngleLimit, 0);
            Parameter("ArmWeight", "Custom arm weight", 532, 0, 1, 2);
            Parameter("ArmTrail", "Arm trail (deg)", 571, -Settings.LimbAngleLimit, Settings.LimbAngleLimit, 0);
            Parameter("ArmSwing", "Arm swing (deg)", 610, -Settings.LimbAngleLimit, Settings.LimbAngleLimit, 0);

            Reload();
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (draft != fileText && !Discard()) e.Cancel = true;
            };
            timer.Interval = 16;
            timer.Tick += delegate
            {
                float dt = Math.Min(.1f, (float)watch.Elapsed.TotalSeconds);
                watch.Restart();
                if (running && stage.Pose != null)
                {
                    float hz = Math.Min(3.4f, 10 * stage.Pose.SpeedMultiplier / stage.Pose.StrideLength);
                    Seek((stage.Phase + hz * dt * (1 << rateIndex) / 4) % 1);
                }
            };
            Shown += delegate { watch.Restart(); timer.Start(); };
            FormClosed += delegate { timer.Dispose(); };
        }

        private void Setup()
        {
            using (var dialog = new Form())
            {
                dialog.Text = "Hold to Sprint";
                dialog.Font = Font;
                dialog.BackColor = BackColor;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.ClientSize = new Size(555, 190);
                dialog.MaximizeBox = dialog.MinimizeBox = false;
                var folder = new TextBox { Text = Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.ProgramFilesX86), @"Steam\steamapps\common\RWBY_GE") };
                var browse = new Button { Text = "Browse..." };
                var install = new Button { Text = "Install or update", BackColor = Ink, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
                var remove = new Button { Text = "Uninstall" };
                var title = new Label { Text = "Game folder", ForeColor = Ink };
                var note = new Label { Text = "Close RWBY before changing plugins. Keep the editor folder in place for live tuning.", ForeColor = Ink };
                title.SetBounds(18, 16, 510, 20);
                folder.SetBounds(20, 42, 423, 25);
                browse.SetBounds(452, 40, 83, 28);
                note.SetBounds(18, 81, 517, 47);
                install.SetBounds(389, 137, 146, 34);
                remove.SetBounds(20, 137, 104, 34);
                dialog.Controls.AddRange(new Control[] { title, folder, browse, note, install, remove });
                browse.Click += delegate
                {
                    using (var picker = new FolderBrowserDialog())
                    {
                        picker.Description = "Select the folder containing rwby-ge.exe";
                        picker.ShowNewFolderButton = false;
                        picker.SelectedPath = folder.Text;
                        if (picker.ShowDialog(dialog) == DialogResult.OK) folder.Text = picker.SelectedPath;
                    }
                };
                Action<bool> apply = delegate(bool uninstall)
                {
                    try
                    {
                        string result = Installer.Apply(Path.GetDirectoryName(path), folder.Text.Trim(), uninstall);
                        MessageBox.Show(dialog, result, dialog.Text);
                        dialog.Close();
                    }
                    catch (Exception error) { MessageBox.Show(dialog, error.Message, dialog.Text); }
                };
                install.Click += delegate { apply(false); };
                remove.Click += delegate { apply(true); };
                dialog.ShowDialog(this);
            }
        }

        private bool Discard()
        {
            return MessageBox.Show(this, "Discard unsaved sprint changes?", Text, MessageBoxButtons.YesNo) == DialogResult.Yes;
        }

        private void Playback(bool value)
        {
            running = value;
            play.Text = running ? "Pause" : "Play";
            UpdateKeyLabel();
        }

        private void AddFrameButton(int direction)
        {
            var button = new Button {
                AccessibleName = direction < 0 ? "Previous frame" : "Next frame",
                Text = direction < 0 ? "\u25C0" : "\u25B6",
                Font = new Font("Segoe UI Symbol", 11, GraphicsUnit.Pixel),
                FlatStyle = FlatStyle.Flat, ForeColor = Ink, BackColor = Color.White, Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderColor = Color.LightGray;
            button.SetBounds(direction < 0 ? 3 : plot.Width - 29, plot.Height - 26, 26, 23);
            button.Click += delegate { StepFrame(direction); };
            plot.Controls.Add(button);
        }

        private void StepFrame(int direction)
        {
            Playback(false);
            // Between keys, land on the first key in the requested direction.
            float frame = stage.Phase * 16;
            int next = direction > 0 ? (int)Math.Floor(frame) + 1 : (int)Math.Ceiling(frame) - 1;
            Seek((next + 16) % 16 / 16f);
        }

        private void UpdateKeyLabel()
        {
            float frame = stage.Phase * 16;
            if (running || frame != (int)frame)
            {
                key.Text = "Drag a point up or down";
                return;
            }
            string value = plot.Curve.Sample(stage.Phase).ToString("F" + plot.DecimalPlaces, CultureInfo.InvariantCulture);
            key.Text = "Key " + ((int)frame + 1) + "   /   " + value + (plot.DecimalPlaces == 0 ? "\u00b0" : "");
        }

        private void Seek(float phase)
        {
            stage.Phase = plot.Phase = phase;
            timeline.Value = (int)(phase * 1600);
            if (!running) UpdateKeyLabel();
            stage.Invalidate();
            plot.Invalidate();
        }

        private void ShowTrack()
        {
            var s = stage.Pose;
            bool custom = s.ArmWeight > 0;
            foreach (Control control in customArmControls) control.Enabled = custom;
            tracks[4].Enabled = custom;
            // Drive still affects the hips and spine with the game's arms.
            tracks[3].Text = custom ? "Arm drive" : "Body drive";
            if (!custom && trackIndex == 4) trackIndex = 3;
            plot.DecimalPlaces = trackIndex == 1 || trackIndex == 3 ? 2 : 0;
            for (int i = 0; i < tracks.Length; i++)
            {
                tracks[i].BackColor = i == trackIndex ? Ink : Color.White;
                tracks[i].ForeColor = i == trackIndex ? Color.White : Ink;
            }
            switch (trackIndex)
            {
                case 0: plot.Curve = s.FootTravel; break;
                case 1: plot.Curve = s.FootLift; break;
                case 2: plot.Curve = s.FootPitch; break;
                case 3: plot.Curve = s.ArmDrive; break;
                case 4: plot.Curve = s.ElbowBend; break;
            }
            UpdateKeyLabel();
            plot.Invalidate();
        }

        private static Match FindValue(string text, string name)
        {
            return Regex.Match(text, @"(?im)^[ \t]*" + name + @"[ \t]*=[ \t]*([^#\r\n]+)");
        }

        private void LoadText(string text)
        {
            Settings value = new Settings(text);
            loading = true;
            try
            {
                foreach (var pair in fields)
                {
                    string str = FindValue(text, pair.Key).Groups[1].Value;
                    pair.Value.Value = decimal.Parse(str, NumberStyles.Float, CultureInfo.InvariantCulture);
                }
            }
            finally { loading = false; }
            draft = text;
            stage.Pose = value;
            ShowTrack();
            stage.Invalidate();
        }

        private void Reload()
        {
            if (draft != fileText && !Discard()) return;
            string text;
            try
            {
                text = File.ReadAllText(path);
                LoadText(text);
            }
            catch (Exception error)
            {
                if (fileText == null) throw;
                MessageBox.Show(this, error.Message, "Cannot reload");
                return;
            }
            fileText = text;
            undo.Clear();
            status.Text = "HoldToSprint.ini";
        }

        private void Change(string name, string value, string source = null)
        {
            source = source ?? draft;
            Match row = FindValue(source, name);
            Group part = row.Groups[1];
            string next = row.Success
                ? source.Remove(part.Index, part.Value.TrimEnd().Length).Insert(part.Index, value)
                : source + Environment.NewLine + name + " = " + value + Environment.NewLine;
            if (next == draft) return;
            string before = draft;
            stage.Pose = new Settings(next);
            draft = next;
            if (drag == null) Remember(before);
            status.Text = draft == fileText ? "HoldToSprint.ini" : "Unsaved changes";
            ShowTrack();
            stage.Invalidate();
        }

        private void ChangeKey(int i, float value)
        {
            BeginDrag(plot);
            Playback(false);
            Seek(i / 16f);
            string name = Names[trackIndex];
            string edited = value.ToString("F" + plot.DecimalPlaces, CultureInfo.InvariantCulture);
            if (float.Parse(edited, CultureInfo.InvariantCulture) == plot.Curve.Sample(i / 16f)) return;

            // Write legacy foot angles or derived elbow keys only on first edit.
            string source = draft;
            Match row = FindValue(source, name);
            string[] keys;
            if (!row.Success)
            {
                if (name == "FootTravelDegrees")
                    source = Regex.Replace(source, @"(?im)^([ \t]*)FootTravel(?=[ \t]*=)", "${1}FootTravelDegrees");
                keys = new string[16];
                for (int j = 0; j < keys.Length; j++)
                    keys[j] = plot.Curve.Sample(j / 16f).ToString("R", CultureInfo.InvariantCulture);
            }
            else keys = row.Groups[1].Value.Trim().Split(',');
            keys[i] = edited;
            for (int j = 0; j < keys.Length; j++) keys[j] = keys[j].Trim();
            Change(name, string.Join(", ", keys), source);
        }

        private void Save()
        {
            try
            {
                if (File.ReadAllText(path) != fileText)
                {
                    MessageBox.Show(this, "The file changed outside the editor. Reload it before saving.", Text);
                    return;
                }
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(temp, draft);
                File.Replace(temp, path, path + ".bak");
                fileText = draft;
                status.Text = "Saved to HoldToSprint.ini";
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Cannot save"); }
        }

        private void TestFrameNavigation()
        {
            string original = draft;
            Message message = new Message();
            Action<int> checkFrame = delegate(int index)
            {
                if (running || stage.Phase != index / 16f || plot.Phase != stage.Phase ||
                    timeline.Value != index * 100 || !key.Text.StartsWith("Key " + (index + 1) + "   /") ||
                    draft != original || undo.Count != 0)
                    throw new Exception("Frame navigation failed at key " + (index + 1));
            };
            Seek(3.5f / 16);
            ProcessCmdKey(ref message, Keys.Right);
            checkFrame(4);
            Seek(3.5f / 16);
            ProcessCmdKey(ref message, Keys.Left);
            checkFrame(3);
            for (int i = 0; i < 16; i++)
            {
                ProcessCmdKey(ref message, Keys.Right);
                checkFrame((4 + i) % 16);
            }
            // PerformClick skips invisible controls in the headless editor test.
            var click = typeof(Button).GetMethod("OnClick", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            Seek(0);
            click.Invoke(plot.Controls[0], new object[] { EventArgs.Empty });
            checkFrame(15);
            click.Invoke(plot.Controls[1], new object[] { EventArgs.Empty });
            checkFrame(0);
        }

        private void TestUndo()
        {
            Message message = new Message();
            Action undoKey = delegate { ProcessCmdKey(ref message, Keys.Control | Keys.Z); };
            string original = draft;
            decimal lean = fields["Lean"].Value;
            fields["Lean"].Value = lean == 27 ? 28 : 27;
            string adjusted = draft;
            plot.Capture = true;
            ChangeKey(3, -90);
            ChangeKey(3, 90);
            plot.Capture = false;
            undoKey();
            if (draft != adjusted || plot.Curve != stage.Pose.FootTravel)
                throw new Exception("Undo must restore the entire keyframe drag.");
            undoKey();
            undoKey();
            if (draft != original || fields["Lean"].Value != lean || stage.Pose.Lean != (float)lean)
                throw new Exception("Undo must restore the field and preview and stop at the initial state.");
        }

        private void TestArmModes()
        {
            string original = draft;
            fields["ArmWeight"].Value = 1;
            trackIndex = 4;
            ShowTrack();
            fields["ArmWeight"].Value = 0;
            if (tracks[4].Enabled || fields["ArmSwing"].Enabled || fields["ArmTrail"].Enabled ||
                !tracks[3].Enabled || plot.Curve != stage.Pose.ArmDrive)
                throw new Exception("Game arms must keep body drive and deactivate custom arm edits.");
            Message message = new Message();
            ProcessCmdKey(ref message, Keys.Control | Keys.Z);
            if (!tracks[4].Enabled || !fields["ArmSwing"].Enabled || !fields["ArmTrail"].Enabled ||
                stage.Pose.ArmWeight != 1)
                throw new Exception("Undo must restore the custom arm controls.");
            if (draft != original) ProcessCmdKey(ref message, Keys.Control | Keys.Z);
            if (draft != original) throw new Exception("Arm mode change lost settings.");

            for (int i = 0; i < 256; i++)
            {
                float phase = i / 256f;
                var pose = new LegPose { Swing = i - 128, ElbowBend = 128 - i };
                var left = Stage.SampleArm(phase, 0, 90, pose, true);
                var right = Stage.SampleArm(phase, 0, -90, pose, false);
                double angle = left.GripAngle * Math.PI / 180;
                if (Math.Abs(right.Wrist.X - left.Wrist.X - .6 * Math.Sin(angle)) > .00001 ||
                    Math.Abs(right.Wrist.Y - left.Wrist.Y - .6 * Math.Cos(angle)) > .00001)
                    throw new Exception("The support hand moved off the shaft.");
                var custom = Stage.SampleArm(phase, 1, 0, pose, true);
                if (Math.Abs(custom.Elbow.X - .3 * Math.Sin(pose.Swing * Math.PI / 180)) > .00001 ||
                    Math.Abs(custom.Wrist.Y - custom.Elbow.Y - .3) > .00001)
                    throw new Exception("Full arm weight must follow the custom swing and bend.");
            }
        }

        private void TestAngleLimits()
        {
            fields["ArmWeight"].Value = 1;
            foreach (int sign in new int[] { -1, 1 })
            {
                fields["Lean"].Value = fields["TurnLean"].Value = fields["Twist"].Value = sign * 90;
                fields["ArmTrail"].Value = fields["ArmSwing"].Value = sign * 180;
                foreach (int i in new int[] { 0, 2, 3, 4 })
                {
                    trackIndex = i;
                    ShowTrack();
                    ChangeKey(0, plot.Curve.Min);
                    ChangeKey(1, plot.Curve.Max);
                }
                Save();
                Reload();
                var s = stage.Pose;
                if (s.Lean != sign * 90 || s.TurnLean != sign * 90 || s.Twist != sign * 90 ||
                    s.ArmTrail != sign * 180 || s.ArmSwing != sign * 180 ||
                    s.FootTravel.Sample(0) != -90 || s.FootTravel.Sample(1 / 16f) != 90 ||
                    s.FootPitch.Sample(0) != -180 || s.FootPitch.Sample(1 / 16f) != 180 ||
                    s.ArmDrive.Sample(0) != -2 || s.ArmDrive.Sample(1 / 16f) != 2 ||
                    s.ElbowBend.Sample(0) != -180 || s.ElbowBend.Sample(1 / 16f) != 180)
                    throw new Exception("Angle limits did not survive saving and reloading.");
            }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            bool test = args.Length == 1 && args[0] == "--test";
            try
            {
                string root = AppDomain.CurrentDomain.BaseDirectory;
                if (test) root = Path.Combine(root, "build");
                string config = Path.Combine(root, "HoldToSprint.ini");
                using (var form = new Editor(config))
                {
                    if (!test) { Application.Run(form); return 0; }
                    // The build supplies a disposable settings copy. Exercise all tracks.
                    form.Seek(.21f);
                    IntPtr handle = form.Handle;
                    foreach (Control control in form.Controls) control.CreateControl();
                    using (var bitmap = new Bitmap(form.ClientSize.Width, form.ClientSize.Height))
                    {
                        using (Graphics g = Graphics.FromImage(bitmap)) g.Clear(form.BackColor);
                        foreach (Control control in form.Controls)
                        {
                            IntPtr id = control.Handle;
                            foreach (Control child in control.Controls) id = child.Handle;
                            control.DrawToBitmap(bitmap, control.Bounds);
                        }
                        bitmap.Save(Path.Combine(root, "editor-preview.png"));
                    }
                    form.TestFrameNavigation();
                    form.TestUndo();
                    form.TestArmModes();
                    form.fields["ArmWeight"].Value = 1;
                    form.fields["Lean"].Value = 27;
                    for (int i = 0; i < form.tracks.Length; i++)
                    {
                        form.trackIndex = i;
                        form.ShowTrack();
                        form.ChangeKey(3, 0);
                    }
                    form.Save();
                    var result = new Settings(File.ReadAllText(config));
                    if (result.Lean != 27 || result.FootLift.Sample(3 / 16f) != 0 ||
                        result.ArmDrive.Sample(3 / 16f) != 0 || result.ElbowBend.Sample(3 / 16f) != 0)
                        return 1;
                    if (form.undo.Count > 0)
                    {
                        Message message = new Message();
                        form.ProcessCmdKey(ref message, Keys.Control | Keys.Z);
                        if (form.draft == form.fileText || File.ReadAllText(config) != form.fileText)
                            throw new Exception("Undo after saving should only change the draft.");
                    }
                    form.TestAngleLimits();
                }
                return 0;
            }
            catch (Exception error)
            {
                if (test) File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "build", "editor-test.txt"), error.ToString());
                else MessageBox.Show(error.Message, "Cannot open HoldToSprint.ini");
                return 1;
            }
        }
    }
}

