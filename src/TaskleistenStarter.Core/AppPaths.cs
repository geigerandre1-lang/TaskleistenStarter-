using System.Text;
using System.Text.RegularExpressions;

namespace TaskleistenStarter.Core;

public static class AppPaths
{
    public const string ProductFolderName = "TaskleistenStarter";
    public const string DefaultProfileId = "standard";

    public static string DefaultRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ProductFolderName);

    public static string DefaultQueueRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ProductFolderName, "admin-queue");

    public static string InstalledHelperDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), ProductFolderName);

    public static string InstalledHelperPath =>
        Path.Combine(InstalledHelperDirectory, "TaskleistenStarter.AdminHelper.exe");

    public static string ProfilesDirectory(string root) => Path.Combine(root, "profiles");

    public static string ProfileDirectory(string root, string profileId) =>
        Path.Combine(ProfilesDirectory(root), SanitizeProfileId(profileId));

    public static string ConfigFile(string root, string profileId) =>
        Path.Combine(ProfileDirectory(root, profileId), "config.json");

    public static string SanitizeProfileId(string? profileId)
    {
        var raw = (profileId ?? "").Trim().ToLowerInvariant();
        if (raw.Length == 0)
        {
            return DefaultProfileId;
        }

        var sb = new StringBuilder(raw.Length);
        foreach (var ch in raw)
        {
            if (char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_')
            {
                sb.Append(ch);
            }
            else if (char.IsWhiteSpace(ch) || ch is '.' or '/')
            {
                sb.Append('-');
            }
        }

        var cleaned = Regex.Replace(sb.ToString(), "-{2,}", "-").Trim('-', '_');
        if (cleaned.Length == 0)
        {
            return DefaultProfileId;
        }

        return cleaned.Length <= 64 ? cleaned : cleaned[..64];
    }

    public static string AppUserModelId(string profileId) =>
        "TaskleistenStarter.Profile." + SanitizeProfileId(profileId);
}
