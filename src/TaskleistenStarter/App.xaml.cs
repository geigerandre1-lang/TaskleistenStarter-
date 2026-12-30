using System.Diagnostics;
using System.Windows;
using TaskleistenStarter.Core;

namespace TaskleistenStarter;

public partial class App : Application
{
    private InstanceActivator? _activator;
    internal static ConfigStore Store { get; } = ConfigStore.CreateDefault();
    internal static LaunchCoordinator Launcher { get; } = new(Store);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        CommandLine command;
        try
        {
            command = CommandLine.Parse(e.Args);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Taskleisten-Starter", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        if (command.InstallAdminHelper)
        {
            RunHelperInstall(command.ForUser, command.QueueDirectory);
            return;
        }

        if (command.UninstallAdminHelper)
        {
            RunHelperUninstall();
            return;
        }

        if (command.EnsureSeeds || command.CreateShortcuts)
        {
            try
            {
                Store.EnsureSeedProfiles();
                CopySeedIcons();
                if (command.CreateShortcuts)
                {
                    var dir = command.ShortcutDirectory
                              ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    CreateShortcutsForAllProfiles(dir);
                }

                ClearInstallError();
                Shutdown(0);
            }
            catch (Exception ex)
            {
                WriteInstallError(ex);
                Shutdown(1);
            }

            return;
        }

        try
        {
            Store.EnsureSeedProfiles();
            CopySeedIcons();

            var profileId = command.ProfileId;
            if (profileId is null)
            {
                var picker = new ProfilePickerWindow();
                var chosen = picker.ShowDialog();
                if (chosen != true || string.IsNullOrWhiteSpace(picker.SelectedProfileId))
                {
                    Shutdown();
                    return;
                }

                profileId = picker.SelectedProfileId;
            }

            NativeMethods.SetCurrentProcessExplicitAppUserModelID(AppPaths.AppUserModelId(profileId));

            _activator = new InstanceActivator(profileId, ShowMainWindow);
            if (!_activator.IsPrimary)
            {
                _activator.SignalExisting();
                Shutdown();
                return;
            }

            var config = Store.Load(profileId);
            var main = new MainWindow(config);
            MainWindow = main;
            main.Show();
        }
        catch (Exception ex)
        {
            WriteLaunchError(ex);
            MessageBox.Show(
                "Der Taskleisten-Starter konnte nicht geöffnet werden.\n\n" + ex.Message +
                "\n\nDetails stehen in:\n" + LaunchErrorPath,
                "Taskleisten-Starter",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _activator?.Dispose();
        base.OnExit(e);
    }

    private void ShowMainWindow()
    {
        if (MainWindow is null)
        {
            return;
        }

        MainWindow.Show();
        MainWindow.WindowState = WindowState.Normal;
        MainWindow.Activate();
    }

    internal static void CopySeedIcons()
    {
        var sourceDir = Path.Combine(AppContext.BaseDirectory, "SeedIcons");
        if (!Directory.Exists(sourceDir))
        {
            return;
        }

        foreach (var profile in Store.ListProfiles())
        {
            var icon = IconLoader.FindSeedIcon(profile.ProfileId);
            if (icon is null)
            {
                continue;
            }

            var destDir = AppPaths.ProfileDirectory(Store.RootDirectory, profile.ProfileId);
            Directory.CreateDirectory(destDir);
            var dest = Path.Combine(destDir, "profile.ico");
            try
            {
                File.Copy(icon, dest, overwrite: true);
                var config = Store.Load(profile.ProfileId);
                if (string.IsNullOrWhiteSpace(config.IconPath))
                {
                    config.IconPath = dest;
                    Store.Save(config);
                }
            }
            catch (Exception)
            {
            }
        }
    }

    internal static void CreateShortcutsForAllProfiles(string directory)
    {
        Directory.CreateDirectory(directory);
        var exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "TaskleistenStarter.exe");
        foreach (var profile in Store.ListProfiles())
        {
            ProfileConfig config;
            try
            {
                config = Store.Load(profile.ProfileId);
            }
            catch (Exception)
            {
                continue;
            }

            var shortcut = Path.Combine(directory, config.DisplayName + ".lnk");
            var icon = !string.IsNullOrWhiteSpace(config.IconPath) && File.Exists(config.IconPath)
                ? config.IconPath
                : exe;
            ShortcutFactory.Create(
                shortcut,
                exe,
                "--profile " + config.ProfileId,
                AppContext.BaseDirectory,
                config.DisplayName,
                icon,
                AppPaths.AppUserModelId(config.ProfileId));
        }
    }

    private static string InstallErrorPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TaskleistenStarter", "install-last-error.txt");

    private static string LaunchErrorPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TaskleistenStarter", "launch-last-error.txt");

    private static void ClearInstallError()
    {
        try
        {
            if (File.Exists(InstallErrorPath))
            {
                File.Delete(InstallErrorPath);
            }
        }
        catch (IOException)
        {
        }
    }

    private static void WriteInstallError(Exception ex) => WriteErrorFile(InstallErrorPath, ex);

    private static void WriteLaunchError(Exception ex) => WriteErrorFile(LaunchErrorPath, ex);

    private static void WriteErrorFile(string path, Exception ex)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, ex.ToString());
        }
        catch (Exception)
        {
        }
    }

    private void RunHelperInstall(string? forUser, string? queueDirectory)
    {
        try
        {
            if (!AdminHelperControl.IsCurrentProcessElevated())
            {
                var user = string.IsNullOrWhiteSpace(forUser)
                    ? InteractiveUser.CurrentAccount()
                    : forUser;
                var queue = string.IsNullOrWhiteSpace(queueDirectory)
                    ? AppPaths.DefaultQueueRoot
                    : queueDirectory;
                var psi = new ProcessStartInfo
                {
                    FileName = Environment.ProcessPath ?? "TaskleistenStarter.exe",
                    Arguments = "--install-admin-helper --for-user \"" + user + "\" --queue \"" + queue + "\"",
                    UseShellExecute = true,
                    Verb = "runas"
                };
                Process.Start(psi)?.WaitForExit();
                Shutdown();
                return;
            }

            var helper = AdminHelperControl.FindHelperSource(AppContext.BaseDirectory);
            AdminHelperControl.InstallFromElevatedProcess(helper, forUser, queueDirectory);
            MessageBox.Show(
                "Der Admin-Helfer wurde eingerichtet.\n\nAb jetzt starten freigegebene Administrator-Einträge ohne erneute UAC-Abfrage. Die Windows-Aufgabenplanung enthält den Eintrag \"TaskleistenStarter-AdminHelper\".",
                "Taskleisten-Starter",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Die Einrichtung ist fehlgeschlagen:\n" + ex.Message, "Taskleisten-Starter", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private void RunHelperUninstall()
    {
        try
        {
            if (!AdminHelperControl.IsCurrentProcessElevated())
            {
                var psi = new ProcessStartInfo
                {
                    FileName = Environment.ProcessPath ?? "TaskleistenStarter.exe",
                    Arguments = "--uninstall-admin-helper",
                    UseShellExecute = true,
                    Verb = "runas"
                };
                Process.Start(psi)?.WaitForExit();
                Shutdown();
                return;
            }

            AdminHelperControl.UninstallFromElevatedProcess();
            MessageBox.Show("Der Admin-Helfer wurde entfernt. Administratorstarts fragen wieder per UAC nach.", "Taskleisten-Starter");
            Shutdown();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Das Entfernen ist fehlgeschlagen:\n" + ex.Message, "Taskleisten-Starter", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}
