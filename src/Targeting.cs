using System;

namespace BetterController
{
    // Selection uses viewport coordinates, so stick directions always refer
    // to the picture on the screen, even if the character faces another way.
    internal static class Targeting
    {
        internal const float AcquireRange = 30f;
        internal const float ReleaseRange = 40f;
        internal const float ObstructionGrace = .75f;

        internal static float Score(float x, float y, float depth, float distance,
            int direction, float currentX, float currentY)
        {
            if (depth <= 0 || x < 0 || x > 1 || y < 0 || y > 1 || distance > AcquireRange)
                return float.PositiveInfinity;

            if (direction == 0)
            {
                float dx = x - .5f, dy = y - .5f;
                return dx * dx + .6f * dy * dy + .08f * distance / AcquireRange;
            }

            float step = direction * (x - currentX);
            if (step <= .005f) return float.PositiveInfinity;
            return step + .35f * Math.Abs(y - currentY) + .04f * distance / AcquireRange;
        }

        // Require the stick to return to neutral before another switch.
        internal static int Flick(float x, ref bool armed)
        {
            if (Math.Abs(x) < .35f) armed = true;
            if (!armed || Math.Abs(x) < .7f) return 0;
            armed = false;
            return x > 0 ? 1 : -1;
        }

        // Avoid a rapid 180 degree turn while the enemy passes through the player.
        internal static float Heading(float dx, float dz, float previous)
        {
            return dx * dx + dz * dz < .16f ? previous : (float)(Math.Atan2(dx, dz) * 180 / Math.PI);
        }
    }
}
