using System.Diagnostics;
using System.Windows;
using TaskleistenStarter.Core;

namespace TaskleistenStarter;

public partial class SettingsWindow : Window
{
    private readonly ProfileConfig _config;

    public SettingsWindow(ProfileConfig config)
    {
        InitializeComponent();
        _config = config;
        ProfileIdBox.Text = _config.ProfileId;
        DisplayNameBox.Text = _config.DisplayName;
        IconPathBox.Text = _config.IconPath;
        UnlistedBox.IsChecked = _config.AllowUnlistedAdministratorStart;
        RefreshEntries();
        RefreshHelperStatus();
        Title = "Einstellungen – " + _config.DisplayName;
    }

    private void RefreshEntries()
    {
        EntryList.ItemsSource = null;
        EntryList.ItemsSource = _config.Entries;
    }

    private void RefreshHelperStatus()
    {
        HelperStatusText.Text = AdminHelperControl.IsHelperInstalled()
            ? "Status: eingerichtet. Freigegebene Administratorstarts laufen ohne weitere UAC-Abfrage."
            : "Status: nicht eingerichtet. Administratorstarts verwenden die normale Windows-Abfrage.";
    }

    private void OnBrowseIcon(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Symbol für diese Instanz wählen",
            Filter = "Symbole und Programme|*.ico;*.exe;*.lnk;*.png|Alle Dateien|*.*"
        };
        if (dialog.ShowDialog(this) == true)
        {
            IconPathBox.Text = dialog.FileName;
        }
    }

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        var entry = new LauncherEntry { Description = "Neues Programm" };
        var editor = new EntryEditWindow(entry) { Owner = this };
        if (editor.ShowDialog() == true)
        {
            _config.Entries.Add(editor.Entry);
            RefreshEntries();
        }
    }

    private void OnEdit(object sender, RoutedEventArgs e)
    {
        if (EntryList.SelectedItem is not LauncherEntry selected)
        {
            return;
        }

        var editor = new EntryEditWindow(selected.Clone()) { Owner = this };
        if (editor.ShowDialog() == true)
        {
            var index = _config.Entries.FindIndex(x => x.Id == selected.Id);
            if (index >= 0)
            {
                _config.Entries[index] = editor.Entry;
                RefreshEntries();
            }
        }
    }

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        if (EntryList.SelectedItem is not LauncherEntry selected)
        {
            return;
        }

        _config.Entries.RemoveAll(x => x.Id == selected.Id);
        RefreshEntries();
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        _config.DisplayName = DisplayNameBox.Text.Trim();
        _config.IconPath = IconPathBox.Text.Trim();
        _config.AllowUnlistedAdministratorStart = UnlistedBox.IsChecked == true;
        App.Store.Save(_config);
        DialogResult = true;
        Close();
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void OnCreateShortcut(object sender, RoutedEventArgs e)
    {
        try
        {
            _config.DisplayName = DisplayNameBox.Text.Trim();
            _config.IconPath = IconPathBox.Text.Trim();
            App.Store.Save(_config);
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "TaskleistenStarter.exe");
            var shortcut = Path.Combine(desktop, _config.DisplayName + ".lnk");
            var icon = !string.IsNullOrWhiteSpace(_config.IconPath) && File.Exists(_config.IconPath) ? _config.IconPath : exe;
            ShortcutFactory.Create(
                shortcut,
                exe,
                "--profile " + _config.ProfileId,
                AppContext.BaseDirectory,
                _config.DisplayName,
                icon,
                AppPaths.AppUserModelId(_config.ProfileId));
            MessageBox.Show(this, "Die Verknüpfung liegt auf dem Desktop:\n" + shortcut + "\n\nDanach die Verknüpfung an die Taskleiste anheften.", "Taskleisten-Starter");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Verknüpfung fehlgeschlagen", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnInstallHelper(object sender, RoutedEventArgs e)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = Environment.ProcessPath ?? "TaskleistenStarter.exe",
                Arguments = "--install-admin-helper --for-user \"" + Environment.UserDomainName + "\\" + Environment.UserName + "\"",
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(psi)?.WaitForExit();
            RefreshHelperStatus();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Die Einrichtung wurde nicht abgeschlossen:\n" + ex.Message, "Taskleisten-Starter");
        }
    }

    private void OnUninstallHelper(object sender, RoutedEventArgs e)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = Environment.ProcessPath ?? "TaskleistenStarter.exe",
                Arguments = "--uninstall-admin-helper",
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(psi)?.WaitForExit();
            RefreshHelperStatus();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Das Entfernen wurde nicht abgeschlossen:\n" + ex.Message, "Taskleisten-Starter");
        }
    }
}
