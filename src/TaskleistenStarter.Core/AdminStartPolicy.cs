namespace TaskleistenStarter.Core;

public static class AdminStartPolicy
{
    public static void EnsureAllowed(ProfileConfig config, AdminLaunchRequest request)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Path))
        {
            throw new InvalidOperationException("Der Administratorstart enthält keinen Programmpfad.");
        }

        if (!string.Equals(AppPaths.SanitizeProfileId(request.ProfileId), config.ProfileId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Die Anfrage gehört zu einem anderen Profil.");
        }

        if (request.Unlisted)
        {
            if (!config.AllowUnlistedAdministratorStart)
            {
                throw new InvalidOperationException("Dieses Profil erlaubt keinen Administratorstart für nicht konfigurierte Programme.");
            }

            return;
        }

        var entry = FindMatchingEntry(config, request);
        if (entry is null)
        {
            throw new InvalidOperationException("Das Programm steht nicht in der Konfiguration dieses Profils.");
        }

        if (!entry.AllowAdministratorStart)
        {
            throw new InvalidOperationException("Für diesen Eintrag ist der Administratorstart nicht freigegeben.");
        }
    }

    public static LauncherEntry? FindMatchingEntry(ProfileConfig config, AdminLaunchRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.EntryId))
        {
            var byId = config.Entries.FirstOrDefault(e => string.Equals(e.Id, request.EntryId, StringComparison.OrdinalIgnoreCase));
            if (byId is not null && PathsMatch(byId, request))
            {
                return byId;
            }
        }

        return config.Entries.FirstOrDefault(e => PathsMatch(e, request));
    }

    public static bool PathsMatch(LauncherEntry entry, AdminLaunchRequest request)
    {
        try
        {
            var configured = ShortcutResolver.Resolve(entry.Path, entry.Arguments, entry.WorkingDirectory);
            var requested = ShortcutResolver.Resolve(request.Path, request.Arguments, request.WorkingDirectory);
            return string.Equals(configured.FileName, requested.FileName, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return string.Equals(
                NormalizeLoose(entry.Path),
                NormalizeLoose(request.Path),
                StringComparison.OrdinalIgnoreCase);
        }
    }

    private static string NormalizeLoose(string path)
    {
        try
        {
            return Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')));
        }
        catch (Exception)
        {
            return path.Trim();
        }
    }
}
