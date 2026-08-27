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
#if ANDROID
        var status = await Permissions.RequestAsync<Permissions.StorageRead>();
        if (status != PermissionStatus.Granted)
        {
            SaveStatusLabel.Text = "Storage permission was denied.";
            SaveStatusLabel.TextColor = Colors.OrangeRed;
            return;
        }
#endif
        var result = await FolderPicker.Default.PickAsync(CancellationToken.None);
        if (result.IsSuccessful && result.Folder != null)
        {
            MediaPathEntry.Text = result.Folder.Path;
            SaveStatusLabel.Text = "Unsaved changes...";
            SaveStatusLabel.TextColor = Colors.Orange;
        }
    }

    private void SaveButton_Clicked(object sender, EventArgs e)
    {
        MetadataManager.SetMediaRoot(MediaPathEntry.Text ?? "");
        SaveStatusLabel.Text = "Location saved successfully!";
        SaveStatusLabel.TextColor = Colors.LimeGreen;
    }
}
