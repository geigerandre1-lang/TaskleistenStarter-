using System.Windows;
using System.Windows.Controls;
using TaskleistenStarter.Core;

namespace TaskleistenStarter;

public partial class ProfilePickerWindow : Window
{
    public ProfilePickerWindow()
    {
        InitializeComponent();
        Reload();
    }

    public string? SelectedProfileId { get; private set; }

    private void Reload()
    {
        App.Store.EnsureSeedProfiles();
        ProfileList.Items.Clear();
        foreach (var profile in App.Store.ListProfiles())
        {
            ProfileList.Items.Add(new ListBoxItem
            {
                Content = profile.DisplayName + "  (" + profile.ProfileId + ")",
                Tag = profile.ProfileId,
                Padding = new Thickness(8)
            });
        }

        if (ProfileList.Items.Count > 0)
        {
            ProfileList.SelectedIndex = 0;
        }
    }

    private void OnOpen(object sender, RoutedEventArgs e)
    {
        if (ProfileList.SelectedItem is ListBoxItem item && item.Tag is string id)
        {
            SelectedProfileId = id;
            DialogResult = true;
            Close();
        }
    }

    private void OnCreate(object sender, RoutedEventArgs e)
    {
        var name = NewProfileBox.Text.Trim();
        if (name.Length == 0)
        {
            MessageBox.Show(this, "Bitte einen Namen für die neue Instanz eingeben.", "Taskleisten-Starter");
            return;
        }

        try
        {
            var created = App.Store.CreateProfile(name, name);
            Reload();
            SelectedProfileId = created.ProfileId;
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Taskleisten-Starter");
        }
    }

    private void OnShortcuts(object sender, RoutedEventArgs e)
    {
        try
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            App.CreateShortcutsForAllProfiles(desktop);
            MessageBox.Show(this, "Die Verknüpfungen liegen auf dem Desktop. Jede kann einzeln an die Taskleiste angeheftet werden.", "Taskleisten-Starter");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Taskleisten-Starter");
        }
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
