using System;

namespace BetterSprint
{
    // The game already lerps MovementSpeedModifier towards its sprint multiplier.
    // Supply one final multiplier, never multiply the result of the previous frame.
    internal sealed class Sprint
    {
        private float held, ramp, viewRamp;
        private static float Ease(float t) { return t * t * (3 - 2 * t); }
        internal float Weight { get { return Ease(ramp); } }
        internal bool Moving { get; private set; }
        internal bool WiderView { get { return viewRamp > 0; } }
        internal float FieldOfView(float normal)
        {
            return Math.Min(179f, normal * (1 + .15f * Ease(viewRamp)));
        }
        internal float Phase { get; private set; }
        internal float Bank { get; private set; }

        internal void Reset()
        {
            held = ramp = viewRamp = Phase = Bank = 0;
            Moving = false;
        }

        internal float Step(Settings s, float dt, bool dodge, bool canRun, float inputSquared,
                            float distance, float yawDelta)
        {
            // Count time during the initial dodge, but never replace its animation.
            held = dodge ? Math.Min(1, held + dt) : 0;
            if (!canRun || inputSquared < s.StickThreshold * s.StickThreshold || dt <= 0) ramp = 0;
            else if (held >= s.HoldSeconds) ramp = Math.Min(1, ramp + dt / s.Acceleration);
            else ramp = Math.Max(0, ramp - dt / s.Release);

            // Follow the sprint curve, but ease the camera back even when an
            // action cancels the pose instantly or the player runs into a wall.
            Moving = dt > 0 && distance >= .5f * dt && distance <= 40 * dt;
            float target = Moving ? ramp : 0;
            if (dt <= 0) viewRamp = 0;
            else if (viewRamp < target) viewRamp = Math.Min(target, viewRamp + dt / s.Acceleration);
            else viewRamp = Math.Max(target, viewRamp - dt / s.Release);

            if (ramp == 0)
            {
                Phase = Bank = 0;
                return 1;
            }
            // Travel drives cadence so easing in, turning and analog input affect the stride.
            float cycles = Math.Min(distance / s.StrideLength, dt * 3.4f);
            Phase = (Phase + cycles) % 1;
            float turn = Math.Max(-1, Math.Min(1, yawDelta / (360 * dt)));
            Bank += (turn - Bank) * (float)(1 - Math.Exp(-12 * dt));
            return 1 + (s.SpeedMultiplier - 1) * Weight;
        }
    }

    internal sealed class Track
    {
        private readonly float[] keys;
        internal readonly float Min, Max;

        internal Track(float[] keys, float min, float max)
        {
            this.keys = keys;
            Min = min;
            Max = max;
        }

        // Periodic Catmull-Rom spline. The last key flows into the first.
        internal float Sample(float phase)
        {
            float frame = phase * 16;
            int i = (int)Math.Floor(frame);
            float t = frame - i;
            float a = keys[(i + 15) & 15], b = keys[i & 15];
            float c = keys[(i + 1) & 15], d = keys[(i + 2) & 15];
            float value = b + .5f * t * (c - a + t * (2*a - 5*b + 4*c - d + t * (3*(b-c) + d-a)));
            return Math.Max(Min, Math.Min(Max, value));
        }
    }

    internal struct LegPose
    {
        internal float Thigh, Calf, Foot, Arm, Swing, ElbowBend;

        // Angles are relative to vertical, positive forward. Solve both links to
        // reach the authored ankle path without scaling bones or moving the collider.
        internal static LegPose Sample(Settings s, float phase, float hip, float upper, float lower)
        {
            LegPose pose;
            float travel = s.FootTravel.Sample(phase);
            float drop = hip - s.FootLift.Sample(phase);
            double cosine = Math.Cos(travel * Math.PI / 180);
            // Keep the requested hip-to-ankle direction. Once a straight leg
            // cannot reach the requested height, lift the ankle along the arc.
            // This branch also handles both horizontal poses without dividing by zero.
            if (cosine <= drop)
            {
                pose.Thigh = pose.Calf = travel;
            }
            else
            {
                double reach = Math.Max(Math.Abs(upper - lower) + .001, (upper + lower) * drop / cosine);
                pose.Thigh = travel + (float)(Angle(upper, reach, lower) * 180 / Math.PI);
                pose.Calf = travel - (float)(Angle(lower, reach, upper) * 180 / Math.PI);
            }
            pose.Foot = s.FootPitch.Sample(phase);
            pose.ElbowBend = s.ElbowBend.Sample(phase);
            // Extra drive extends the swing without over-twisting the torso.
            float drive = s.ArmDrive.Sample(phase);
            pose.Swing = drive * s.ArmSwing - s.ArmTrail;
            pose.Arm = Math.Max(-1, Math.Min(1, drive));
            return pose;
        }

        private static double Angle(double a, double b, double opposite)
        {
            double cosine = (a*a + b*b - opposite*opposite) / (2*a*b);
            return Math.Acos(Math.Max(-1, Math.Min(1, cosine)));
        }

        internal static float HipHeight(Settings s, float phase)
        {
            // Lowest just after each strike. The other leg lands half a cycle later.
            return .92f - .063f * s.HipBounce * (float)Math.Cos((phase - .065) * 4 * Math.PI);
        }
    }
}
