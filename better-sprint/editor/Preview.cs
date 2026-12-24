using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BetterSprint
{
    // Side profile of a neutral rig. The player and the editor compile the same
    // spline sampler, hip curve and two-link leg solver from src/Sprint.cs.
    internal sealed class Stage : Panel
    {
        internal Settings Pose;
        internal float Phase;
        private static readonly Color Light = Color.FromArgb(236, 240, 245);
        private static readonly Color Distant = Color.FromArgb(103, 126, 154);
        internal static readonly Color Accent = Color.FromArgb(250, 97, 73);
        private const float Rad = (float)Math.PI / 180;

        internal Stage()
        {
            DoubleBuffered = true;
            BackColor = Color.FromArgb(23, 32, 46);
        }

        // Zero degrees points down, positive angles swing towards the right.
        private static PointF End(PointF start, float angle, float length)
        {
            return new PointF(start.X + length * (float)Math.Sin(angle * Rad),
                              start.Y + length * (float)Math.Cos(angle * Rad));
        }

        private static void Link(Graphics g, PointF a, PointF b, float size, Color color)
        {
            using (Pen p = new Pen(color, size))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                g.DrawLine(p, a, b);
            }
        }

        private static void Disk(Graphics g, PointF at, float radius, Color color)
        {
            using (Brush brush = new SolidBrush(color))
                g.FillEllipse(brush, at.X - radius, at.Y - radius, radius * 2, radius * 2);
        }

        private void Leg(Graphics g, PointF hip, LegPose p, float scale, Color color)
        {
            PointF knee = End(hip, p.Thigh, scale * .46f);
            PointF ankle = End(knee, p.Calf, scale * .54f);
            PointF heel = End(ankle, -p.Foot, scale * .105f);
            PointF toe = End(heel, 90 - p.Foot, scale * .16f);
            Link(g, hip, knee, 19, color);
            Link(g, knee, ankle, 13, color);
            Link(g, ankle, heel, 12, color);
            Link(g, heel, toe, 12, color);
            Disk(g, knee, 4, BackColor);
        }

        internal struct ArmPose
        {
            internal PointF Shoulder, Elbow, Wrist;
            internal float GripAngle;
        }

        // The game supplies character-specific arm poses. Approximate a two-handed
        // carry in leg lengths, with both grips on the same rigid shaft.
        internal static ArmPose SampleArm(float phase, float weight, float twist, LegPose p, bool left)
        {
            float cycle = phase * 2 * (float)Math.PI;
            float turn = (float)Math.Sin(cycle);
            float pitch = (float)Math.Cos(cycle);
            float shaft = 60 + 4 * pitch;
            PointF rear = new PointF(-.555f + .018f * turn, .035f + .025f * pitch);
            PointF grip = left ? rear : End(rear, shaft, .60f);
            float offset = -.075f + .03f * turn;
            float x = left ? offset : -offset;
            float dx = grip.X - x;
            float reach = (float)Math.Sqrt(dx * dx + grip.Y * grip.Y);
            float halfBend = (float)Math.Acos(Math.Min(1, reach / .60f)) / Rad;
            float upper = (float)Math.Atan2(dx, grip.Y) / Rad - halfBend;
            float lower = upper + 2 * halfBend;

            // At full sprint the plugin sets the forearm direction after the
            // shoulder, so account for the upper arm's turn before blending it.
            float swing = Turn(upper, p.Swing) * weight;
            float forearm = lower + swing;
            forearm += Turn(forearm, p.Swing + p.ElbowBend) * weight;
            float custom = (left ? 1 : -1) * .16f * (float)Math.Sin(.65f * twist * Rad);
            ArmPose arm;
            arm.Shoulder = new PointF(x + (custom - x) * weight, 0);
            arm.Elbow = End(arm.Shoulder, upper + swing, .30f);
            arm.Wrist = End(arm.Elbow, forearm, .30f);
            arm.GripAngle = shaft + forearm - lower;
            return arm;
        }

        private static float Turn(float from, float to)
        {
            float delta = (to - from) % 360;
            return delta > 180 ? delta - 360 : delta < -180 ? delta + 360 : delta;
        }

        private static PointF Project(PointF origin, PointF point, float scale)
        {
            return new PointF(origin.X + point.X * scale, origin.Y + point.Y * scale);
        }

        private void Arm(Graphics g, PointF chest, ArmPose arm, float scale, Color color)
        {
            PointF elbow = Project(chest, arm.Elbow, scale);
            PointF wrist = Project(chest, arm.Wrist, scale);
            Link(g, Project(chest, arm.Shoulder, scale), elbow, 14, color);
            Link(g, elbow, wrist, 11, color);
            Disk(g, wrist, 7, color);
            Disk(g, elbow, 3, BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Pose == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float scale = Height * .37f;
            float floor = Height - 38;
            float x = Width * .45f;
            using (var line = new Pen(Color.FromArgb(42, 55, 73)))
            {
                for (float y = floor; y > 30; y -= scale * .33f) g.DrawLine(line, 0, y, Width, y);
                g.DrawLine(line, x, 30, x, floor);
            }
            using (var tick = new Pen(Color.FromArgb(71, 91, 118), 2))
            {
                float period = Pose.StrideLength * scale / .82f / 16;
                for (float k = -(Phase * 16 % 1) * period; k < Width; k += period)
                    g.DrawLine(tick, k, floor + 1, k - 7, floor + 7);
            }
            using (var shadow = new SolidBrush(Color.FromArgb(118, 10, 15, 22)))
                g.FillEllipse(shadow, x - 93, floor - 3, 186, 7);
            float h = LegPose.HipHeight(Pose, Phase);
            float lean = Pose.Lean + (.92f - h) * 24;
            LegPose l = LegPose.Sample(Pose, Phase, h, .46f, .54f);
            LegPose r = LegPose.Sample(Pose, Phase + .5f, h, .46f, .54f);
            float twist = (l.Arm - r.Arm) * Pose.Twist * .5f;
            PointF hip = new PointF(x, floor - scale * (h + .15f));
            PointF chest = End(End(hip, 180 - .72f * lean, .31f * scale), 180 - lean, .29f * scale);
            float neckLean = 12 + (lean * .62f - 12) * Pose.ArmWeight;
            PointF neck = End(chest, 180 - neckLean, scale * .12f);
            PointF head = End(neck, 180 - lean * .22f, scale * .13f);
            ArmPose left = SampleArm(Phase, Pose.ArmWeight, twist, l, true);
            ArmPose right = SampleArm(Phase, Pose.ArmWeight, twist, r, false);
            float hipOffset = .08f * scale * (float)Math.Sin(-.4f * twist * Rad);
            Leg(g, new PointF(hip.X - hipOffset, hip.Y), r, scale, Distant);
            PointF grip = Project(chest, left.Wrist, scale);
            Link(g, End(grip, left.GripAngle, -.75f * scale), End(grip, left.GripAngle, .82f * scale),
                 4, Color.FromArgb(242, 189, 98));
            Arm(g, chest, right, scale, Distant);
            Link(g, hip, chest, 31, Light);
            Link(g, chest, neck, 15, Light);
            Link(g, neck, head, 12, Light);
            Disk(g, head, scale * .15f, Light);
            Link(g, new PointF(head.X + 4, head.Y - 2), new PointF(head.X + scale * .145f, head.Y), 5, BackColor);
            Leg(g, new PointF(hip.X + hipOffset, hip.Y), l, scale, Light);
            Disk(g, hip, 7, BackColor);
            Disk(g, hip, 4, Accent);
            Arm(g, chest, left, scale, Accent);
            using (var brush = new SolidBrush(Color.FromArgb(164, 186, 211)))
            {
                g.DrawString("SIDE VIEW    /    FULL SPRINT", Font, brush, 14, 11);
                g.DrawString(string.Format("{0:0.00} cycles/s", Math.Min(3.4, 10 * Pose.SpeedMultiplier / Pose.StrideLength)),
                    Font, brush, Width - 103, 11);
                g.DrawString("Left side", Font, brush, 34, Height - 24);
                g.DrawString("Right side", Font, brush, 126, Height - 24);
                string mode = Pose.ArmWeight == 0 ? "Game arms" :
                    Pose.ArmWeight == 1 ? "Custom arms" : string.Format("{0:0}% custom arms", 100 * Pose.ArmWeight);
                string label = mode + "   /   Grip estimate";
                g.DrawString(label, Font, brush, Width - 14 - g.MeasureString(label, Font).Width, Height - 24);
            }
            Disk(g, new PointF(22, Height - 15), 4, Accent);
            Disk(g, new PointF(114, Height - 15), 4, Distant);
        }
    }

    internal sealed class CurvePlot : Panel
    {
        internal Track Curve;
        internal float Phase;
        internal int DecimalPlaces;
        private float Min { get { return Curve.Min; } }
        private float Max { get { return Curve.Max; } }
        internal Action<int, float> Edit;
        private int drag = -1;
        private int startY;
        private float startValue, fineStep;
        private const int MarginX = 38;
        private float Step { get { return (Width - 2 * MarginX) / 16f; } }
        private float Y(float n) { return 13 + (Max - n) * (Height - 36) / (Max - Min); }

        internal CurvePlot()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            drag = Math.Max(0, Math.Min(15, (int)Math.Round((e.X - MarginX) / Step)));
            startY = e.Y;
            startValue = Curve.Sample(drag / 16f);
            fineStep = (ModifierKeys & Keys.Shift) == 0 ? 0 : (float)Math.Pow(10, -DecimalPlaces);
            Capture = true;
            OnMouseMove(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (drag < 0) return;
            float value = fineStep > 0 ? startValue + (startY - e.Y) * fineStep
                                       : Max - (e.Y - 13f) * (Max - Min) / (Height - 36);
            Edit(drag, Math.Max(Min, Math.Min(Max, value)));
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            drag = -1;
            base.OnMouseCaptureChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Curve == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int k = 0; k <= 16; k++)
            {
                float x = MarginX + Step * k;
                g.DrawLine(k % 4 == 0 ? Pens.LightGray : Pens.WhiteSmoke, x, 12, x, Height - 22);
                if (k < 16) g.DrawString((k + 1).ToString(), Font, Brushes.SlateGray, x - (k < 9 ? 5 : 9), Height - 20);
            }
            g.DrawLine(Pens.LightGray, MarginX, Y(0), Width - MarginX, Y(0));
            float playhead = MarginX + Step * Phase * 16;
            using (var pen = new Pen(Stage.Accent, 2)) g.DrawLine(pen, playhead, 6, playhead, Height - 22);
            var points = new PointF[257];
            for (int i = 0; i < points.Length; i++)
                points[i] = new PointF(MarginX + Step * i / 16, Y(Curve.Sample(i / 256f)));
            using (var pen = new Pen(Color.FromArgb(35, 78, 119), 2)) g.DrawLines(pen, points);
            for (int i = 0; i < 16; i++)
            {
                PointF p = points[i * 16];
                g.FillEllipse(Brushes.White, p.X - 5, p.Y - 5, 10, 10);
                using (var pen = new Pen(i == drag || Phase * 16 == i ? Stage.Accent : Color.FromArgb(35, 78, 119), 2))
                    g.DrawEllipse(pen, p.X - 5, p.Y - 5, 10, 10);
            }
        }
    }
}
