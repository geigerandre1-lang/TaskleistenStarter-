using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TaskleistenStarter.Core;

namespace TaskleistenStarter;

public partial class MainWindow : Window
{
    private ProfileConfig _config;

    public MainWindow(ProfileConfig config)
    {
        InitializeComponent();
        _config = config;
        Render();
    }

    internal void ReloadFromStore()
    {
        _config = App.Store.Load(_config.ProfileId);
        Render();
    }

    private void Render()
    {
        Title = _config.DisplayName;
        TitleText.Text = _config.DisplayName;
        SubtitleText.Text = "Eintrag anklicken zum Starten. Rechtsklick für weitere Startarten.";
        ProfileIcon.Source = IconLoader.LoadProfileIcon(_config);
        try
        {
            Icon = IconLoader.LoadProfileIcon(_config);
        }
        catch (Exception)
        {
        }

        UnlistedButton.Visibility = _config.AllowUnlistedAdministratorStart ? Visibility.Visible : Visibility.Collapsed;
        HelperStatusText.Text = AdminHelperControl.IsHelperInstalled()
            ? "Admin-Helfer ist eingerichtet: freigegebene Administratorstarts ohne erneute Abfrage."
            : "Admin-Helfer ist noch nicht eingerichtet. Administratorstarts fragen dann jedes Mal per UAC nach. Einrichtung unter Einstellungen.";

        EntryList.Children.Clear();
        if (_config.Entries.Count == 0)
        {
            EntryList.Children.Add(new TextBlock
            {
                Text = "Noch keine Programme eingetragen. Öffnen Sie die Einstellungen.",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 8)
            });
            return;
        }

        foreach (var entry in _config.Entries)
        {
            EntryList.Children.Add(CreateEntryButton(entry));
        }
    }

    private Button CreateEntryButton(LauncherEntry entry)
    {
        var panel = new DockPanel();
        var image = new Image
        {
            Width = 28,
            Height = 28,
            Margin = new Thickness(0, 0, 10, 0),
            Source = IconLoader.Load(entry.IconPath, entry.Path)
        };
        DockPanel.SetDock(image, Dock.Left);
        panel.Children.Add(image);

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(entry.Description) ? entry.Path : entry.Description,
            FontWeight = FontWeights.SemiBold
        });
        var mode = entry.StartAsAdministrator ? "Standard: Administrator" : "Standard: normal";
        if (entry.AllowNormalStart && entry.AllowAdministratorStart)
        {
            mode += "  ·  normal und Administrator möglich";
        }

        text.Children.Add(new TextBlock
        {
            Text = mode,
            Foreground = (Brush)FindResource("MutedBrush"),
            FontSize = 12
        });
        panel.Children.Add(text);

        var button = new Button
        {
            Content = panel,
            Margin = new Thickness(0, 0, 0, 8),
            Padding = new Thickness(10),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Tag = entry,
            ContextMenu = BuildMenu(entry)
        };
        button.Click += (_, _) => Start(entry, entry.StartAsAdministrator);
        button.MouseRightButtonUp += (_, e) =>
        {
            button.ContextMenu.IsOpen = true;
            e.Handled = true;
        };
        return button;
    }

    private ContextMenu BuildMenu(LauncherEntry entry)
    {
        var menu = new ContextMenu();
        if (entry.AllowNormalStart)
        {
            var normal = new MenuItem { Header = "Normal starten" };
            normal.Click += (_, _) => Start(entry, administrator: false);
            menu.Items.Add(normal);
        }

        if (entry.AllowAdministratorStart)
        {
            var admin = new MenuItem { Header = "Als Administrator starten" };
            admin.Click += (_, _) => Start(entry, administrator: true);
            menu.Items.Add(admin);
        }

        var folder = new MenuItem { Header = "Pfad im Explorer zeigen" };
        folder.Click += (_, _) => ShowInExplorer(entry.Path);
        menu.Items.Add(folder);
        return menu;
    }

    private void Start(LauncherEntry entry, bool administrator)
    {
        try
        {
            App.Launcher.StartEntry(_config, entry, administrator);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Start fehlgeschlagen", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static void ShowInExplorer(string path)
    {
        try
        {
            var resolved = ShortcutResolver.Resolve(path);
            var argument = File.Exists(resolved.FileName) ? "/select,\"" + resolved.FileName + "\"" : resolved.FileName;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = argument,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Taskleisten-Starter");
        }
    }

    private void OnSettings(object sender, RoutedEventArgs e)
    {
        var settings = new SettingsWindow(_config.Clone()) { Owner = this };
        if (settings.ShowDialog() == true)
        {
            ReloadFromStore();
        }
        else
        {
            Render();
        }
    }

    private void OnUnlisted(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Programm für Administratorstart wählen",
            Filter = "Programme und Verknüpfungen|*.exe;*.lnk;*.bat;*.cmd;*.msc|Alle Dateien|*.*"
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            App.Launcher.StartAdministrator(_config, dialog.FileName, "", "", null, unlisted: true);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Start fehlgeschlagen", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnReload(object sender, RoutedEventArgs e) => ReloadFromStore();

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
