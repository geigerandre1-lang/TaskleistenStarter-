using System.Diagnostics;
using System.Security.Principal;

namespace TaskleistenStarter.Core;

public static class AdminHelperControl
{
    public const string TaskName = "TaskleistenStarter-AdminHelper";
    public const string HelperNotElevatedError = "Der Admin-Helfer läuft nicht mit Administratorrechten.";

    public static bool IsHelperInstalled() => GetHelperState() == AdminHelperState.Ready;

    public static string DescribeHelperState()
    {
        return GetHelperState() switch
        {
            AdminHelperState.Ready =>
                "Admin-Helfer ist eingerichtet: freigegebene Administratorstarts ohne erneute Abfrage.",
            AdminHelperState.AccessDenied =>
                "Die Aufgabe TaskleistenStarter-AdminHelper ist vorhanden, aber dieses angemeldete Konto darf sie nicht lesen oder starten. Bitte den Admin-Helfer aus der normalen Anmeldung erneut einrichten.",
            AdminHelperState.WrongAccount =>
                "Die Aufgabe TaskleistenStarter-AdminHelper ist für ein anderes Windows-Konto eingetragen. Deshalb bleibt die Administrator-Anfrage liegen. Bitte den Admin-Helfer aus der normalen Anmeldung erneut einrichten.",
            AdminHelperState.HelperMissing =>
                "Die Aufgabe TaskleistenStarter-AdminHelper ist vorhanden, aber die Helferdatei fehlt: " + AppPaths.InstalledHelperPath,
            _ =>
                "Admin-Helfer ist noch nicht eingerichtet. Administratorstarts fragen dann jedes Mal per UAC nach. Einrichtung unter Einstellungen."
        };
    }

    public static string DescribeHelperStateShort()
    {
        return GetHelperState() switch
        {
            AdminHelperState.Ready =>
                "Status: eingerichtet. Freigegebene Administratorstarts laufen ohne weitere UAC-Abfrage.",
            AdminHelperState.AccessDenied =>
                "Status: Aufgabe vorhanden, aber dieses angemeldete Konto darf sie nicht verwenden. Bitte aus der normalen Anmeldung erneut einrichten.",
            AdminHelperState.WrongAccount =>
                "Status: Aufgabe gehört einem anderen Windows-Konto. Bitte aus der normalen Anmeldung erneut einrichten.",
            AdminHelperState.HelperMissing =>
                "Status: Aufgabe vorhanden, Helferdatei fehlt.",
            _ =>
                "Status: nicht eingerichtet. Administratorstarts verwenden die normale Windows-Abfrage."
        };
    }

    public static AdminHelperState GetHelperState()
    {
        var taskState = QueryTaskState();
        var helperExists = File.Exists(AppPaths.InstalledHelperPath);
        if (taskState == AdminHelperState.Ready && helperExists)
        {
            return TaskRunsAsCurrentUser() ? AdminHelperState.Ready : AdminHelperState.WrongAccount;
        }

        if (taskState == AdminHelperState.AccessDenied)
        {
            return AdminHelperState.AccessDenied;
        }

        if (taskState == AdminHelperState.Ready && !helperExists)
        {
            return AdminHelperState.HelperMissing;
        }

        return AdminHelperState.NotInstalled;
    }

    public static bool ScheduledTaskExists()
    {
        var info = new ProcessStartInfo
        {
            FileName = "schtasks.exe",
            Arguments = "/Query /TN \"" + TaskName + "\"",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        using var process = Process.Start(info);
        if (process is null)
        {
            return false;
        }

        process.WaitForExit(8000);
        return process.ExitCode == 0;
    }

    public static string AdminErrorPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TaskleistenStarter", "admin-last-error.txt");

    public static void WriteAdminError(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AdminErrorPath)!);
            File.WriteAllText(AdminErrorPath, DateTime.Now.ToString("s") + Environment.NewLine + ex);
        }
        catch (Exception)
        {
        }
    }

    public static bool IsCurrentProcessElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    public static void InstallFromElevatedProcess(string helperSourcePath, string? interactiveUser = null, string? queueDirectory = null)
    {
        if (!IsCurrentProcessElevated())
        {
            throw new InvalidOperationException("Die Einrichtung des Admin-Helfers braucht die einmalige Windows-Bestätigung (UAC).");
        }

        if (!File.Exists(helperSourcePath))
        {
            throw new FileNotFoundException("Die Admin-Helfer-Datei wurde nicht gefunden.", helperSourcePath);
        }

        var user = InteractiveUser.ResolveForSetup(interactiveUser);
        var queue = string.IsNullOrWhiteSpace(queueDirectory)
            ? InteractiveUser.QueueDirectoryFor(user)
            : queueDirectory.Trim();

        Directory.CreateDirectory(AppPaths.InstalledHelperDirectory);
        CopyHelperPayload(helperSourcePath, AppPaths.InstalledHelperDirectory);
        RegisterTask(AppPaths.InstalledHelperPath, user, queue);
        GrantTaskAccess(user);
        EnsureTaskRunsAs(user);
    }

    public static void UninstallFromElevatedProcess()
    {
        if (!IsCurrentProcessElevated())
        {
            throw new InvalidOperationException("Das Entfernen des Admin-Helfers braucht eine Windows-Bestätigung (UAC).");
        }

        RunSchtasks("/Delete /TN \"" + TaskName + "\" /F", ignoreErrors: true);
        try
        {
            if (Directory.Exists(AppPaths.InstalledHelperDirectory))
            {
                Directory.Delete(AppPaths.InstalledHelperDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    public static bool TryRunTask()
    {
        try
        {
            RunSchtasks("/Run /TN \"" + TaskName + "\"", ignoreErrors: false);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static AdminLaunchResult LaunchThroughHelper(AdminLaunchRequest request, TimeSpan timeout)
    {
        var queue = AdminQueue.CreateDefault();
        queue.Enqueue(request);
        if (!TryRunTask())
        {
            queue.Complete(request.Id);
            throw new UnauthorizedAccessException("Der Admin-Helfer konnte nicht gestartet werden.");
        }

        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var result = queue.TryReadResult(request.Id);
            if (result is not null)
            {
                queue.Complete(request.Id);
                return result;
            }

            Thread.Sleep(150);
        }

        queue.Complete(request.Id);
        throw new TimeoutException("Der Admin-Helfer hat nicht rechtzeitig geantwortet.");
    }

    public static string FindHelperSource(string baseDirectory)
    {
        var candidates = new[]
        {
            Path.Combine(baseDirectory, "AdminHelper", "TaskleistenStarter.AdminHelper.exe"),
            Path.Combine(baseDirectory, "TaskleistenStarter.AdminHelper.exe"),
            Path.GetFullPath(Path.Combine(baseDirectory, "..", "..", "..", "..", "TaskleistenStarter.AdminHelper", "bin", "Debug", "net8.0-windows", "TaskleistenStarter.AdminHelper.exe")),
            Path.GetFullPath(Path.Combine(baseDirectory, "..", "..", "..", "..", "TaskleistenStarter.AdminHelper", "bin", "Release", "net8.0-windows", "TaskleistenStarter.AdminHelper.exe"))
        };

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("TaskleistenStarter.AdminHelper.exe wurde neben der Anwendung nicht gefunden.");
    }

    private static void CopyHelperPayload(string helperSourcePath, string destinationDirectory)
    {
        var sourceDir = Path.GetDirectoryName(helperSourcePath) ?? throw new InvalidOperationException("Ungültiger Helferpfad.");
        var singleFile = !File.Exists(Path.Combine(sourceDir, "TaskleistenStarter.AdminHelper.dll"));
        if (singleFile)
        {
            File.Copy(helperSourcePath, Path.Combine(destinationDirectory, "TaskleistenStarter.AdminHelper.exe"), overwrite: true);
            return;
        }

        foreach (var file in Directory.GetFiles(sourceDir))
        {
            var name = Path.GetFileName(file);
            if (name.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            File.Copy(file, Path.Combine(destinationDirectory, name), overwrite: true);
        }
    }

    private static void RegisterTask(string helperPath, string user, string queueDirectory)
    {
        var xmlPath = Path.Combine(Path.GetTempPath(), "TaskleistenStarter-AdminHelper.xml");
        File.WriteAllText(xmlPath, BuildTaskXml(helperPath, user, queueDirectory), System.Text.Encoding.Unicode);
        try
        {
            RunSchtasks("/Create /TN \"" + TaskName + "\" /XML \"" + xmlPath + "\" /F", ignoreErrors: false);
        }
        finally
        {
            try { File.Delete(xmlPath); } catch (IOException) { }
        }
    }

    internal static string BuildTaskXml(string helperPath, string userId, string queueDirectory)
    {
        var escapedPath = System.Security.SecurityElement.Escape(helperPath) ?? helperPath;
        var escapedUser = System.Security.SecurityElement.Escape(userId) ?? userId;
        var escapedQueue = System.Security.SecurityElement.Escape(queueDirectory) ?? queueDirectory;
        return
            "<?xml version=\"1.0\" encoding=\"UTF-16\"?>" +
            "<Task version=\"1.4\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
            "<RegistrationInfo><Description>Startet freigegebene Programme des Taskleisten-Starters mit Administratorrechten, nachdem der Benutzer die Einrichtung einmal bestätigt hat.</Description></RegistrationInfo>" +
            "<Triggers />" +
            "<Principals><Principal id=\"Author\">" +
            "<UserId>" + escapedUser + "</UserId>" +
            "<LogonType>InteractiveToken</LogonType>" +
            "<RunLevel>HighestAvailable</RunLevel>" +
            "</Principal></Principals>" +
            "<Settings>" +
            "<MultipleInstancesPolicy>Queue</MultipleInstancesPolicy>" +
            "<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
            "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
            "<AllowHardTerminate>true</AllowHardTerminate>" +
            "<StartWhenAvailable>true</StartWhenAvailable>" +
            "<RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>" +
            "<AllowStartOnDemand>true</AllowStartOnDemand>" +
            "<Enabled>true</Enabled>" +
            "<Hidden>false</Hidden>" +
            "<RunOnlyIfIdle>false</RunOnlyIfIdle>" +
            "<WakeToRun>false</WakeToRun>" +
            "<ExecutionTimeLimit>PT2M</ExecutionTimeLimit>" +
            "<Priority>7</Priority>" +
            "</Settings>" +
            "<Actions Context=\"Author\"><Exec><Command>" + escapedPath + "</Command><Arguments>--queue \"" + escapedQueue + "\"</Arguments></Exec></Actions>" +
            "</Task>";
    }

    private static bool TaskRunsAsCurrentUser()
    {
        var principal = TryReadTaskPrincipal();
        if (string.IsNullOrWhiteSpace(principal))
        {
            return false;
        }

        return InteractiveUser.SameAccount(principal, InteractiveUser.CurrentAccount())
               || InteractiveUser.SameAccount(principal, WindowsIdentity.GetCurrent().Name);
    }

    private static void EnsureTaskRunsAs(string user)
    {
        var principal = TryReadTaskPrincipal();
        if (string.IsNullOrWhiteSpace(principal) || !InteractiveUser.SameAccount(principal, user))
        {
            throw new InvalidOperationException(
                "Die Aufgabe TaskleistenStarter-AdminHelper wurde nicht für das angemeldete Konto " + user + " eingetragen.");
        }
    }

    private static string? TryReadTaskPrincipal()
    {
        try
        {
            var schedulerType = Type.GetTypeFromProgID("Schedule.Service")
                               ?? throw new InvalidOperationException("Die Aufgabenplanung ist nicht verfügbar.");
            dynamic scheduler = Activator.CreateInstance(schedulerType)
                                ?? throw new InvalidOperationException("Die Aufgabenplanung ist nicht verfügbar.");
            scheduler.Connect();
            var folder = scheduler.GetFolder("\\");
            var task = folder.GetTask(TaskName);
            return (string)task.Definition.Principal.UserId;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static AdminHelperState QueryTaskState()
    {
        try
        {
            var schedulerType = Type.GetTypeFromProgID("Schedule.Service")
                               ?? throw new InvalidOperationException("Die Aufgabenplanung ist nicht verfügbar.");
            dynamic scheduler = Activator.CreateInstance(schedulerType)
                                ?? throw new InvalidOperationException("Die Aufgabenplanung ist nicht verfügbar.");
            scheduler.Connect();
            var folder = scheduler.GetFolder("\\");
            folder.GetTask(TaskName);
            return AdminHelperState.Ready;
        }
        catch (Exception ex) when (IsTaskMissing(ex))
        {
            return AdminHelperState.NotInstalled;
        }
        catch (UnauthorizedAccessException)
        {
            return AdminHelperState.AccessDenied;
        }
        catch (Exception ex) when (IsAccessDenied(ex))
        {
            return AdminHelperState.AccessDenied;
        }
        catch (Exception)
        {
            return ScheduledTaskExists() ? AdminHelperState.Ready : AdminHelperState.NotInstalled;
        }
    }

    private static void GrantTaskAccess(string user)
    {
        var sid = ((System.Security.Principal.SecurityIdentifier)new System.Security.Principal.NTAccount(user)
            .Translate(typeof(System.Security.Principal.SecurityIdentifier))).Value;
        var schedulerType = Type.GetTypeFromProgID("Schedule.Service")
                           ?? throw new InvalidOperationException("Die Aufgabenplanung ist nicht verfügbar.");
        dynamic scheduler = Activator.CreateInstance(schedulerType)
                            ?? throw new InvalidOperationException("Die Aufgabenplanung ist nicht verfügbar.");
        scheduler.Connect();
        var folder = scheduler.GetFolder("\\");
        var task = folder.GetTask(TaskName);
        var sddl = "D:(A;;FA;;;SY)(A;;FA;;;BA)(A;;FRFX;;;" + sid + ")";
        task.SetSecurityDescriptor(sddl, 0);
    }

    private static bool IsTaskMissing(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (current is FileNotFoundException)
            {
                return true;
            }

            if (current is System.Runtime.InteropServices.COMException com &&
                (com.HResult == unchecked((int)0x80070002) || com.HResult == unchecked((int)0x8004130F)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAccessDenied(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (current is UnauthorizedAccessException)
            {
                return true;
            }

            if (current is System.Runtime.InteropServices.COMException com &&
                com.HResult == unchecked((int)0x80070005))
            {
                return true;
            }
        }

        return false;
    }

    private static void RunSchtasks(string arguments, bool ignoreErrors)
    {
        var info = new ProcessStartInfo
        {
            FileName = "schtasks.exe",
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        using var process = Process.Start(info) ?? throw new InvalidOperationException("schtasks.exe konnte nicht gestartet werden.");
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        process.WaitForExit(20000);
        if (!ignoreErrors && process.ExitCode != 0)
        {
            throw new InvalidOperationException("Aufgabenplanung: " + (stderr + " " + stdout).Trim());
        }
    }
}
