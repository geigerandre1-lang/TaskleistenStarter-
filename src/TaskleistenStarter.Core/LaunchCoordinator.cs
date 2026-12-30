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

        var helperState = AdminHelperControl.GetHelperState();
        var helperFilePresent = File.Exists(AppPaths.InstalledHelperPath);
        var canTryHelper = helperState == AdminHelperState.Ready
                           || (helperState == AdminHelperState.AccessDenied && helperFilePresent);
        if (canTryHelper)
        {
            try
            {
                var result = AdminHelperControl.LaunchThroughHelper(request, TimeSpan.FromSeconds(20));
                if (result.Ok)
                {
                    return;
                }

                if (string.Equals(result.Error, AdminHelperControl.HelperNotElevatedError, StringComparison.Ordinal))
                {
                    AdminHelperControl.WriteAdminError(new InvalidOperationException(
                        AdminHelperControl.HelperNotElevatedError + " Der Administratorstart wird mit der normalen Windows-Abfrage versucht."));
                }
                else
                {
                    throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.Error)
                        ? "Der Admin-Helfer hat den Start abgelehnt."
                        : result.Error);
                }
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                AdminHelperControl.WriteAdminError(ex);
                // Fall back to the normal Windows elevation prompt.
            }
        }
        else if (helperState is AdminHelperState.AccessDenied or AdminHelperState.HelperMissing or AdminHelperState.WrongAccount)
        {
            var message = helperState switch
            {
                AdminHelperState.AccessDenied =>
                    "Die Aufgabe TaskleistenStarter-AdminHelper ist vorhanden, aber dieses Windows-Konto darf sie nicht starten. Der Administratorstart wird deshalb mit der normalen Windows-Abfrage versucht.",
                AdminHelperState.WrongAccount =>
                    "Die Aufgabe TaskleistenStarter-AdminHelper ist für ein anderes Windows-Konto eingetragen. Der Helfer sieht die Anfrage dieses angemeldeten Kontos deshalb nicht. Der Administratorstart wird mit der normalen Windows-Abfrage versucht.",
                _ =>
                    "Die Aufgabe TaskleistenStarter-AdminHelper ist vorhanden, aber die Helferdatei fehlt: " + AppPaths.InstalledHelperPath
            };
            AdminHelperControl.WriteAdminError(new InvalidOperationException(message));
        }

        ProgramStarter.StartElevatedWithUacPrompt(path, arguments, workingDirectory);
    }
}
