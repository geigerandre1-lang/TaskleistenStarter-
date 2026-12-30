using System.Windows;
using TaskleistenStarter.Core;

namespace TaskleistenStarter;

public partial class EntryEditWindow : Window
{
    public EntryEditWindow(LauncherEntry entry)
    {
        InitializeComponent();
        Entry = entry;
        DescriptionBox.Text = entry.Description;
        PathBox.Text = entry.Path;
        ArgumentsBox.Text = entry.Arguments;
        WorkingDirBox.Text = entry.WorkingDirectory;
        IconPathBox.Text = entry.IconPath;
        AllowNormalBox.IsChecked = entry.AllowNormalStart;
        AllowAdminBox.IsChecked = entry.AllowAdministratorStart;
        DefaultAdminBox.IsChecked = entry.StartAsAdministrator;
    }

    public LauncherEntry Entry { get; }

    private void OnBrowsePath(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Programm oder Verknüpfung wählen",
            Filter = "Programme und Verknüpfungen|*.exe;*.lnk;*.bat;*.cmd;*.msc;*.com|Alle Dateien|*.*"
        };
        if (dialog.ShowDialog(this) == true)
        {
            PathBox.Text = dialog.FileName;
            if (string.IsNullOrWhiteSpace(DescriptionBox.Text) || DescriptionBox.Text == "Neues Programm")
            {
                DescriptionBox.Text = Path.GetFileNameWithoutExtension(dialog.FileName);
            }
        }
    }

    private void OnBrowseIcon(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Symbol wählen",
            Filter = "Symbole und Programme|*.ico;*.exe;*.lnk;*.png|Alle Dateien|*.*"
        };
        if (dialog.ShowDialog(this) == true)
        {
            IconPathBox.Text = dialog.FileName;
        }
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(PathBox.Text))
        {
            MessageBox.Show(this, "Bitte einen Programmpfad angeben.", "Taskleisten-Starter");
            return;
        }

        Entry.Description = DescriptionBox.Text.Trim();
        Entry.Path = PathBox.Text.Trim();
        Entry.Arguments = ArgumentsBox.Text.Trim();
        Entry.WorkingDirectory = WorkingDirBox.Text.Trim();
        Entry.IconPath = IconPathBox.Text.Trim();
        Entry.AllowNormalStart = AllowNormalBox.IsChecked == true;
        Entry.AllowAdministratorStart = AllowAdminBox.IsChecked == true;
        Entry.StartAsAdministrator = DefaultAdminBox.IsChecked == true;
        if (!Entry.AllowNormalStart && !Entry.AllowAdministratorStart)
        {
            MessageBox.Show(this, "Mindestens eine Startart muss erlaubt sein.", "Taskleisten-Starter");
            return;
        }

        if (Entry.StartAsAdministrator && !Entry.AllowAdministratorStart)
        {
            Entry.StartAsAdministrator = false;
        }

        DialogResult = true;
        Close();
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
