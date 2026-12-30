using System.Diagnostics;
using System.Security.Principal;

namespace TaskleistenStarter.Core;

public static class AdminHelperControl
{
    public const string TaskName = "TaskleistenStarter-AdminHelper";

    public static bool IsHelperInstalled()
    {
        return File.Exists(AppPaths.InstalledHelperPath) && ScheduledTaskExists();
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

    public static bool IsCurrentProcessElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    public static void InstallFromElevatedProcess(string helperSourcePath)
    {
        if (!IsCurrentProcessElevated())
        {
            throw new InvalidOperationException("Die Einrichtung des Admin-Helfers braucht die einmalige Windows-Bestätigung (UAC).");
        }

        if (!File.Exists(helperSourcePath))
        {
            throw new FileNotFoundException("Die Admin-Helfer-Datei wurde nicht gefunden.", helperSourcePath);
        }

        Directory.CreateDirectory(AppPaths.InstalledHelperDirectory);
        CopyHelperPayload(helperSourcePath, AppPaths.InstalledHelperDirectory);
        RegisterTask(AppPaths.InstalledHelperPath);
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
            throw new InvalidOperationException("Der Admin-Helfer konnte nicht gestartet werden.");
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

    private static void RegisterTask(string helperPath)
    {
        var user = WindowsIdentity.GetCurrent().Name;
        var xmlPath = Path.Combine(Path.GetTempPath(), "TaskleistenStarter-AdminHelper.xml");
        File.WriteAllText(xmlPath, BuildTaskXml(helperPath, user), System.Text.Encoding.Unicode);
        try
        {
            RunSchtasks("/Create /TN \"" + TaskName + "\" /XML \"" + xmlPath + "\" /F", ignoreErrors: false);
        }
        finally
        {
            try { File.Delete(xmlPath); } catch (IOException) { }
        }
    }

    internal static string BuildTaskXml(string helperPath, string userId)
    {
        var escapedPath = System.Security.SecurityElement.Escape(helperPath) ?? helperPath;
        var escapedUser = System.Security.SecurityElement.Escape(userId) ?? userId;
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
            "<Actions Context=\"Author\"><Exec><Command>" + escapedPath + "</Command></Exec></Actions>" +
            "</Task>";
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
