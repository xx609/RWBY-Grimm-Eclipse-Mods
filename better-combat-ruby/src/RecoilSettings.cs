using System;
using System.Globalization;
using System.IO;

namespace BetterCombatRuby
{
    // Shared with Build.ps1 so the installer reports exactly what the game reads.
    public static class RecoilSettings
    {
        public const float DefaultMultiplier = 1.5f;

        public static float ReadMultiplier(string path)
        {
            if (!File.Exists(path)) return DefaultMultiplier;
            foreach (string line in File.ReadAllLines(path))
            {
                int equals = line.IndexOf('=');
                if (equals < 0 || !string.Equals(line.Substring(0, equals).Trim(),
                    "RecoilMultiplier", StringComparison.OrdinalIgnoreCase)) continue;
                float value;
                if (float.TryParse(line.Substring(equals + 1), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out value) && value >= 1f && value <= 4f)
                    return value;
                break;
            }
            throw new FormatException("Expected RecoilMultiplier from 1 to 4 in " + path);
        }
    }
}
