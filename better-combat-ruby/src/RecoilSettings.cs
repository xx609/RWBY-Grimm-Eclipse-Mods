using System;
using System.Globalization;
using System.IO;

namespace BetterCombatRuby
{
    // Shared with Build.ps1 so the installer reports exactly what the game reads.
    public static class RecoilSettings
    {
        public const float DefaultMultiplier = 1.5f;
        public const float DefaultInvincibilitySeconds = .10f;
        public const float DefaultDashRecoveryMultiplier = .25f;

        public static float ReadMultiplier(string path)
        {
            if (!File.Exists(path)) return DefaultMultiplier;
            return ReadFactor(path, "RecoilMultiplier", 1f, 4f, null);
        }

        public static float ReadDashRecoveryMultiplier(string path)
        {
            if (!File.Exists(path)) return DefaultDashRecoveryMultiplier;
            // Existing installations may have only RecoilMultiplier.
            return ReadFactor(path, "DashRecoveryMultiplier", 0f, 1f, DefaultDashRecoveryMultiplier);
        }

        public static float ReadInvincibilitySeconds(string path)
        {
            if (!File.Exists(path)) return DefaultInvincibilitySeconds;
            return ReadFactor(path, "RecoilInvincibilitySeconds", 0f, .25f, DefaultInvincibilitySeconds);
        }

        private static float ReadFactor(string path, string key, float min, float max, float? missing)
        {
            foreach (string line in File.ReadAllLines(path))
            {
                int equals = line.IndexOf('=');
                if (equals < 0 || !string.Equals(line.Substring(0, equals).Trim(),
                    key, StringComparison.OrdinalIgnoreCase)) continue;
                float value;
                if (float.TryParse(line.Substring(equals + 1), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out value) && value >= min && value <= max)
                    return value;
                throw new FormatException("Expected " + key + " from " + min + " to " + max + " in " + path);
            }
            if (missing.HasValue) return missing.Value;
            throw new FormatException("Missing " + key + " in " + path);
        }
    }
}
