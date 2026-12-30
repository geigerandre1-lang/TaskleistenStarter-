using System.Text;
using System.Text.RegularExpressions;

namespace TaskleistenStarter.Core;

internal static class ConfigJsonRepair
{
    private static readonly Regex WindowsPath = new(
        @"[A-Za-z]:\\|\\\\",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string RepairWindowsPathStrings(string json)
    {
        var sb = new StringBuilder(json.Length + 16);
        var i = 0;
        while (i < json.Length)
        {
            var c = json[i];
            if (c != '"')
            {
                sb.Append(c);
                i++;
                continue;
            }

            var end = FindStringEnd(json, i + 1);
            if (end < 0)
            {
                sb.Append(json.AsSpan(i));
                break;
            }

            var raw = json.Substring(i + 1, end - i - 1);
            sb.Append('"');
            sb.Append(LooksLikeWindowsPath(raw) ? EscapeWindowsPath(raw) : raw);
            sb.Append('"');
            i = end + 1;
        }

        return sb.ToString();
    }

    private static bool LooksLikeWindowsPath(string raw) =>
        WindowsPath.IsMatch(raw) || raw.StartsWith(@"\\", StringComparison.Ordinal);

    private static string EscapeWindowsPath(string raw)
    {
        var sb = new StringBuilder(raw.Length + 8);
        var i = 0;
        if (raw.StartsWith(@"\\", StringComparison.Ordinal) && (raw.Length == 2 || raw[2] != '\\'))
        {
            sb.Append(@"\\\\");
            i = 2;
        }

        while (i < raw.Length)
        {
            var c = raw[i];
            if (c != '\\')
            {
                sb.Append(c);
                i++;
                continue;
            }

            if (i + 1 < raw.Length && (raw[i + 1] == '\\' || raw[i + 1] == '"'))
            {
                sb.Append('\\');
                sb.Append(raw[i + 1]);
                i += 2;
                continue;
            }

            sb.Append(@"\\");
            i++;
        }

        return sb.ToString();
    }

    private static int FindStringEnd(string json, int start)
    {
        for (var i = start; i < json.Length; i++)
        {
            if (json[i] != '"')
            {
                continue;
            }

            var slashes = 0;
            for (var j = i - 1; j >= start && json[j] == '\\'; j--)
            {
                slashes++;
            }

            if (slashes % 2 == 0)
            {
                return i;
            }
        }

        return -1;
    }
}
