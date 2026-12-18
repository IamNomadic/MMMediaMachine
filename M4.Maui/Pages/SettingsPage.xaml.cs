using CommunityToolkit.Maui.Storage;

namespace M4Maui.Pages;

public partial class SettingsPage : ContentPage
{
    public SettingsPage()
    {
        InitializeComponent();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        MediaPathEntry.Text = MetadataManager.GetMediaRoot() ?? "";
    }

    private async void BrowseButton_Clicked(object sender, EventArgs e)
    {
        var status = await MusicStoragePermission.RequestAsync();
        if (status != PermissionStatus.Granted)
        {
            SaveStatusLabel.Text = "Music access was denied. Allow it in Android app settings and try again.";
            SaveStatusLabel.TextColor = Colors.OrangeRed;
            return;
        }
        var result = await FolderPicker.Default.PickAsync(CancellationToken.None);
        if (result.IsSuccessful && result.Folder != null)
        {
            MediaPathEntry.Text = result.Folder.Path;
            SaveStatusLabel.Text = "Unsaved changes...";
            SaveStatusLabel.TextColor = Colors.Orange;
        }
        else if (!result.IsCancelled)
        {
            SaveStatusLabel.Text = $"Could not select folder: {result.Exception?.Message}";
            SaveStatusLabel.TextColor = Colors.OrangeRed;
        }
    }

    private void SaveButton_Clicked(object sender, EventArgs e)
    {
        var path = MediaPathEntry.Text?.Trim();
        if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
        {
            SaveStatusLabel.Text = "Choose an accessible media folder first.";
            SaveStatusLabel.TextColor = Colors.OrangeRed;
            return;
        }
        MetadataManager.SetMediaRoot(path);
        SaveStatusLabel.Text = "Location saved successfully!";
        SaveStatusLabel.TextColor = Colors.LimeGreen;
    }
}
