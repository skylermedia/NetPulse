using System.Text;
using System.Text.RegularExpressions;

namespace NetPulse
{
    // Every word NetPulse shows comes from AppText.txt: labels, buttons, tips, log lines and
    // notifications. It's for the people working on NetPulse: one place to change the wording
    // without hunting through the code. The file is built into the app (an embedded resource),
    // so changes take effect on the next build; users can't change it.
    //
    // Format, one entry per line:
    //   [Section]               groups the lines below it; the key becomes Section.Key
    //   Key = Some text         the text; \n starts a new line
    //   # a note                ignored
    // In the text, {name} is filled in by the app, and {name|one|many} picks a word by whether
    // the number is 1 ("{count|check|checks}" gives "1 check", "3 checks").
    internal static class AppText
    {
        private static readonly Regex Placeholder = new(@"\{(\w+)(?:\|([^|}]*)\|([^}]*))?\}", RegexOptions.Compiled);
        private static Dictionary<string, string> texts = new(StringComparer.Ordinal);

        // Reads the text built into the app.
        public static void Load()
        {
            using var stream = typeof(AppText).Assembly.GetManifestResourceStream("NetPulse.AppText.txt");
            if (stream == null)
            {
                return;
            }
            using var reader = new StreamReader(stream, Encoding.UTF8);
            texts = Parse(reader.ReadToEnd());
        }

        // The text for a key, with {placeholders} filled in. A key that's missing shows as
        // [Key], so it's easy to spot.
        public static string T(string key, params (string Name, object? Value)[] values)
        {
            if (texts.Count == 0)
            {
                Load();
            }
            if (!texts.TryGetValue(key, out var text))
            {
                return $"[{key}]";
            }
            if (values.Length == 0 || text.IndexOf('{') < 0)
            {
                return text;
            }
            return Placeholder.Replace(text, match =>
            {
                string name = match.Groups[1].Value;
                foreach (var (valueName, value) in values)
                {
                    if (!valueName.Equals(name, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    if (match.Groups[2].Success)
                    {
                        bool one = value is IConvertible number && IsOne(number);
                        return one ? match.Groups[2].Value : match.Groups[3].Value;
                    }
                    return Convert.ToString(value, System.Globalization.CultureInfo.CurrentCulture) ?? "";
                }
                return match.Value;
            });
        }

        private static bool IsOne(IConvertible number)
        {
            try
            {
                return number.ToDouble(System.Globalization.CultureInfo.InvariantCulture) == 1;
            }
            catch (FormatException)
            {
                return false;
            }
            catch (InvalidCastException)
            {
                return false;
            }
        }

        private static Dictionary<string, string> Parse(string file)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            string section = "";
            foreach (var raw in file.Split('\n'))
            {
                string line = raw.TrimEnd('\r').Trim();
                if (line.Length == 0 || line.StartsWith('#'))
                {
                    continue;
                }
                if (line.StartsWith('[') && line.EndsWith(']'))
                {
                    section = line[1..^1].Trim();
                    continue;
                }
                int equals = line.IndexOf('=');
                if (equals <= 0)
                {
                    continue;
                }
                string key = line[..equals].Trim();
                string value = line[(equals + 1)..].Trim().Replace("\\n", "\n");
                result[section.Length > 0 ? $"{section}.{key}" : key] = value;
            }
            return result;
        }
    }
}
