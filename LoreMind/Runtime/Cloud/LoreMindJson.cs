using System.Globalization;
using System.Text;

namespace Peek.LoreMind.Cloud
{
    /// <summary>
    /// JSON string escaping shared by every request the SDK builds.
    ///
    /// Quotation mark, reverse solidus and every control character U+0000 to
    /// U+001F are escaped, so any player text (including pasted or transcribed
    /// control characters) produces valid JSON.
    /// </summary>
    internal static class LoreMindJson
    {
        /// <summary>
        /// Returns <paramref name="value"/> escaped for use inside a JSON string
        /// (without the surrounding quotes). Null becomes the empty string.
        /// </summary>
        public static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";

            var sb = new StringBuilder(value.Length + 8);
            AppendEscaped(sb, value);
            return sb.ToString();
        }

        /// <summary>
        /// Appends <paramref name="value"/> as a quoted JSON string. Null becomes "".
        /// </summary>
        public static void AppendString(StringBuilder sb, string value)
        {
            sb.Append('"');
            if (!string.IsNullOrEmpty(value))
                AppendEscaped(sb, value);
            sb.Append('"');
        }

        private static void AppendEscaped(StringBuilder sb, string value)
        {
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
        }
    }
}
