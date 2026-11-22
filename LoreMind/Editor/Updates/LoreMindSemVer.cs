using System;
using System.Globalization;

namespace Peek.LoreMind.Editor.Updates
{
    /// <summary>
    /// A version number in the form MAJOR.MINOR.PATCH[-PRERELEASE][+BUILD], compared by
    /// Semantic Versioning 2.0.0 precedence. A leading "v" (or "v.") is accepted, so
    /// release tags such as v1.0.9 parse too.
    /// https://semver.org/#spec-item-11
    /// </summary>
    internal readonly struct LoreMindSemVer : IComparable<LoreMindSemVer>
    {
        public int Major { get; }
        public int Minor { get; }
        public int Patch { get; }

        /// <summary>The pre-release part without the dash ("preview.1"), or "" for a release.</summary>
        public string Prerelease { get; }

        public bool IsPrerelease => Prerelease.Length > 0;

        private LoreMindSemVer(int major, int minor, int patch, string prerelease)
        {
            Major = major;
            Minor = minor;
            Patch = patch;
            Prerelease = prerelease ?? string.Empty;
        }

        public static bool TryParse(string text, out LoreMindSemVer version)
        {
            version = default;
            if (string.IsNullOrWhiteSpace(text))
                return false;

            string s = text.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(1);
                if (s.StartsWith(".", StringComparison.Ordinal))
                    s = s.Substring(1);
            }

            // Build metadata does not affect precedence
            int plus = s.IndexOf('+');
            if (plus >= 0)
                s = s.Substring(0, plus);

            string prerelease = string.Empty;
            int dash = s.IndexOf('-');
            if (dash >= 0)
            {
                prerelease = s.Substring(dash + 1);
                s = s.Substring(0, dash);
                if (!IsValidPrerelease(prerelease))
                    return false;
            }

            string[] parts = s.Split('.');
            if (parts.Length != 3)
                return false;

            if (!TryParseNumber(parts[0], out int major) ||
                !TryParseNumber(parts[1], out int minor) ||
                !TryParseNumber(parts[2], out int patch))
                return false;

            version = new LoreMindSemVer(major, minor, patch, prerelease);
            return true;
        }

        public int CompareTo(LoreMindSemVer other)
        {
            int result = Major.CompareTo(other.Major);
            if (result != 0) return result;
            result = Minor.CompareTo(other.Minor);
            if (result != 0) return result;
            result = Patch.CompareTo(other.Patch);
            if (result != 0) return result;

            // A pre-release is lower than the release with the same numbers
            if (!IsPrerelease && !other.IsPrerelease) return 0;
            if (!IsPrerelease) return 1;
            if (!other.IsPrerelease) return -1;

            return ComparePrerelease(Prerelease, other.Prerelease);
        }

        public override string ToString()
        {
            string core = string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}", Major, Minor, Patch);
            return IsPrerelease ? core + "-" + Prerelease : core;
        }

        private static bool TryParseNumber(string text, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text))
                return false;
            foreach (char c in text)
            {
                if (c < '0' || c > '9')
                    return false;
            }
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        private static bool IsValidPrerelease(string prerelease)
        {
            if (prerelease.Length == 0)
                return false;

            foreach (string identifier in prerelease.Split('.'))
            {
                if (identifier.Length == 0)
                    return false;
                foreach (char c in identifier)
                {
                    bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '-';
                    if (!ok)
                        return false;
                }
            }
            return true;
        }

        private static int ComparePrerelease(string a, string b)
        {
            string[] left = a.Split('.');
            string[] right = b.Split('.');
            int count = Math.Min(left.Length, right.Length);

            for (int i = 0; i < count; i++)
            {
                bool leftNumeric = long.TryParse(left[i], NumberStyles.None, CultureInfo.InvariantCulture, out long leftNumber);
                bool rightNumeric = long.TryParse(right[i], NumberStyles.None, CultureInfo.InvariantCulture, out long rightNumber);

                int result;
                if (leftNumeric && rightNumeric)
                    result = leftNumber.CompareTo(rightNumber);
                else if (leftNumeric)
                    result = -1; // numeric identifiers are lower than alphanumeric ones
                else if (rightNumeric)
                    result = 1;
                else
                    result = string.CompareOrdinal(left[i], right[i]);

                if (result != 0)
                    return result;
            }

            return left.Length.CompareTo(right.Length);
        }
    }
}
