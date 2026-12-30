namespace TaskleistenStarter.Core;

public sealed class LaunchCoordinator
{
    private readonly ConfigStore _store;

    public LaunchCoordinator(ConfigStore store)
    {
        _store = store;
    }

    public void StartEntry(ProfileConfig config, LauncherEntry entry, bool administrator)
    {
        if (administrator)
        {
            if (!entry.AllowAdministratorStart)
            {
                throw new InvalidOperationException("Für diesen Eintrag ist der Administratorstart nicht freigegeben.");
            }

            StartAdministrator(config, entry.Path, entry.Arguments, entry.WorkingDirectory, entry.Id, unlisted: false);
            return;
        }

        if (!entry.AllowNormalStart)
        {
            throw new InvalidOperationException("Für diesen Eintrag ist der normale Start nicht freigegeben.");
        }

        ProgramStarter.StartNormal(entry.Path, entry.Arguments, entry.WorkingDirectory);
    }

    public void StartAdministrator(ProfileConfig config, string path, string arguments, string workingDirectory, string? entryId, bool unlisted)
    {
        var request = new AdminLaunchRequest
        {
            ProfileId = config.ProfileId,
            EntryId = entryId,
            Path = path,
            Arguments = arguments ?? "",
            WorkingDirectory = workingDirectory ?? "",
            Unlisted = unlisted
        };
        AdminStartPolicy.EnsureAllowed(config, request);

        if (AdminHelperControl.IsHelperInstalled())
        {
            try
            {
                var result = AdminHelperControl.LaunchThroughHelper(request, TimeSpan.FromSeconds(20));
                if (result.Ok)
                {
                    return;
                }

                throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.Error)
                    ? "Der Admin-Helfer hat den Start abgelehnt."
                    : result.Error);
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                // Fall back to the normal Windows elevation prompt.
            }
        }

        ProgramStarter.StartElevatedWithUacPrompt(path, arguments, workingDirectory);
    }
}
