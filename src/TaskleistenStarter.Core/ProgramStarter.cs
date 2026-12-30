using System.Diagnostics;

namespace TaskleistenStarter.Core;

public static class ProgramStarter
{
    public static Process StartNormal(string path, string? arguments = null, string? workingDirectory = null)
    {
        var target = ShortcutResolver.Resolve(path, arguments, workingDirectory);
        EnsureExists(target.FileName);

        var info = new ProcessStartInfo
        {
            FileName = target.FileName,
            Arguments = target.Arguments,
            WorkingDirectory = Directory.Exists(target.WorkingDirectory) ? target.WorkingDirectory : "",
            UseShellExecute = true
        };
        return Process.Start(info) ?? throw new InvalidOperationException("Das Programm konnte nicht gestartet werden.");
    }

    public static Process StartElevatedWithUacPrompt(string path, string? arguments = null, string? workingDirectory = null)
    {
        var target = ShortcutResolver.Resolve(path, arguments, workingDirectory);
        EnsureExists(target.FileName);

        var info = new ProcessStartInfo
        {
            FileName = target.FileName,
            Arguments = target.Arguments,
            WorkingDirectory = Directory.Exists(target.WorkingDirectory) ? target.WorkingDirectory : "",
            UseShellExecute = true,
            Verb = "runas"
        };
        return Process.Start(info) ?? throw new InvalidOperationException("Der Administratorstart wurde abgebrochen oder ist fehlgeschlagen.");
    }

    public static Process StartAlreadyElevated(string path, string? arguments = null, string? workingDirectory = null)
    {
        var target = ShortcutResolver.Resolve(path, arguments, workingDirectory);
        EnsureExists(target.FileName);

        var info = new ProcessStartInfo
        {
            FileName = target.FileName,
            Arguments = target.Arguments,
            WorkingDirectory = Directory.Exists(target.WorkingDirectory) ? target.WorkingDirectory : "",
            UseShellExecute = false
        };
        return Process.Start(info) ?? throw new InvalidOperationException("Das Programm konnte nicht mit erhöhten Rechten gestartet werden.");
    }

    private static void EnsureExists(string path)
    {
        if (File.Exists(path) || Directory.Exists(path))
        {
            return;
        }

        throw new FileNotFoundException("Die Datei wurde nicht gefunden. Bitte den Pfad in der Konfiguration prüfen.", path);
    }
}
