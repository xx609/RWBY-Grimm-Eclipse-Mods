using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace HoldToSprint
{
    internal sealed class Settings
    {
        internal readonly float HoldSeconds, SpeedMultiplier, Acceleration, Release, StickThreshold;
        internal readonly float StrideLength, Lean, TurnLean, ArmTrail, ArmSwing, ArmWeight, HipBounce, Twist;
        internal readonly Track FootTravel, FootLift, FootPitch, ArmDrive;

        internal static Settings Defaults()
        {
            using (Stream stream = typeof(Settings).Assembly.GetManifestResourceStream("HoldToSprint.ini"))
            using (StreamReader reader = new StreamReader(stream))
                return new Settings(reader.ReadToEnd());
        }

        // Parse the entire file into a new instance before replacing a working animation.
        internal Settings(string text)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (StringReader reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Split('#')[0].Trim();
                    if (line.Length == 0) continue;
                    int split = line.IndexOf('=');
                    if (split < 1) throw new FormatException("Expected name = value in " + line);
                    string name = line.Substring(0, split).Trim();
                    if (values.ContainsKey(name)) throw new FormatException("Duplicate setting " + name);
                    values.Add(name, line.Substring(split + 1));
                }
            }
            HoldSeconds = Number(values, "HoldSeconds", .05f, 1);
            SpeedMultiplier = Number(values, "SpeedMultiplier", 1, 2.5f);
            Acceleration = Number(values, "Acceleration", .04f, 1);
            Release = Number(values, "Release", .04f, .5f);
            StickThreshold = Number(values, "StickThreshold", .1f, 1);
            StrideLength = Number(values, "StrideLength", 3, 10);
            Lean = Number(values, "Lean", 5, 50);
            TurnLean = Number(values, "TurnLean", 0, 25);
            ArmTrail = Number(values, "ArmTrail", 0, 50);
            ArmSwing = Number(values, "ArmSwing", 0, 60);
            ArmWeight = Number(values, "ArmWeight", 0, 1);
            HipBounce = Number(values, "HipBounce", 0, 1.5f);
            Twist = Number(values, "Twist", 0, 18);
            FootTravel = Curve(values, "FootTravel", -1, 1);
            FootLift = Curve(values, "FootLift", 0, .8f);
            FootPitch = Curve(values, "FootPitch", -30, 85);
            ArmDrive = Curve(values, "ArmDrive", -1, 1);
            foreach (string key in values.Keys) throw new FormatException("Unknown setting " + key);
        }

        private static string Take(Dictionary<string, string> values, string name)
        {
            string value;
            if (!values.TryGetValue(name, out value)) throw new FormatException("Missing " + name);
            values.Remove(name);
            return value;
        }

        private static float Parse(string name, string text, float min, float max)
        {
            float n;
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out n)
                || float.IsNaN(n) || n < min || n > max)
                throw new FormatException(name + " must be between " + min + " and " + max);
            return n;
        }

        private static float Number(Dictionary<string, string> values, string name, float min, float max)
        {
            return Parse(name, Take(values, name), min, max);
        }

        private static Track Curve(Dictionary<string, string> values, string name, float min, float max)
        {
            string[] parts = Take(values, name).Split(',');
            if (parts.Length != 16) throw new FormatException(name + " needs 16 comma-separated keys");
            float[] keys = new float[parts.Length];
            for (int i = 0; i < keys.Length; i++) keys[i] = Parse(name, parts[i], min, max);
            return new Track(keys);
        }
    }
}
