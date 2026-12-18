using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;

namespace M4Maui.Pages;

public partial class MusicPage : ContentPage
{
    private string? currentlySelectedFile = null;
    private string? currentlyPlayingFile = null;
    private bool isSeeking = false;
    private bool isPlaying = false;
    private bool isShuffleEnabled = false;
    private readonly Random shuffleRandom = new Random();
    private ObservableCollection<ListEntry> Entries = new ObservableCollection<ListEntry>();
    private int loadVersion;

    public MusicPage()
    {
        InitializeComponent();
        PlaybackStatus.PlayPauseRequested += PlaybackStatus_PlayPauseRequested;
        PlaybackStatus.ShuffleRequested += PlaybackStatus_ShuffleRequested;
        PlaybackStatus.SeekRequested += PlaybackStatus_SeekRequested;
        PlaybackStatus.VolumeRequested += PlaybackStatus_VolumeRequested;
        PlaybackStatus.TrackRequested += PlaybackStatus_TrackRequested;
        PlaybackStatus.StopRequested += PlaybackStatus_StopRequested;
        MusicListView.ItemsSource = Entries;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        string? pendingTrack = PlaybackStatus.TakePendingTrack();
        if (!string.IsNullOrEmpty(pendingTrack)) PlayFile(pendingTrack);
        await LoadMusicFilesAsync();
    }

    private async Task LoadMusicFilesAsync()
    {
        int version = ++loadVersion;
        Entries.Clear();
        Sidebar.IsVisible = false;
        string? rootPath = MetadataManager.GetMediaRoot();
        if (string.IsNullOrEmpty(rootPath))
        {
            LibraryStatus.Text = "Choose and save a media folder in Settings.";
            return;
        }
        var permission = await MusicStoragePermission.RequestAsync();
        if (version != loadVersion) return;
        if (permission != PermissionStatus.Granted)
        {
            LibraryStatus.Text = "Music access denied. Allow it in Android app settings.";
            return;
        }

        LibraryStatus.Text = "Scanning for music...";
        try
        {
            MetadataManager.LoadData();
            string[] files = await Task.Run(() => MusicLibrary.GetFiles(rootPath));
            if (version != loadVersion) return;
            foreach (string file in files)
                AddMusicToList(file);
            LibraryStatus.Text = Entries.Count == 0 ? "No supported music files found in this folder." : $"{Entries.Count} tracks found.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            if (version == loadVersion)
                LibraryStatus.Text = $"Could not read the music folder: {ex.Message}";
        }
    }

    private void AddMusicToList(string file)
    {
        var (title, artist, _) = ReadTrackDetails(file);
        string displayText = $"{title}   |   {artist}   |   {FormatSize(new FileInfo(file).Length)}";
        Entries.Add(new ListEntry { DisplayText = displayText, FilePath = file });
    }

    private static (string Title, string Artist, string Album) ReadTrackDetails(string file)
    {
        try
        {
            using var tagFile = TagLib.File.Create(file);
            string title = string.IsNullOrEmpty(tagFile.Tag.Title) ? Path.GetFileNameWithoutExtension(file) : tagFile.Tag.Title;
            string artist = tagFile.Tag.FirstPerformer ?? "Unknown Artist";
            return (title, artist, tagFile.Tag.Album ?? "");
        }
        catch (Exception ex) when (ex is TagLib.CorruptFileException or TagLib.UnsupportedFormatException)
        {
            return (Path.GetFileNameWithoutExtension(file), "Unknown Artist", "");
        }
    }

    private void MusicListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is ListEntry selected && selected.FilePath != null)
        {
            currentlySelectedFile = selected.FilePath;
            MediaItemData data = MetadataManager.GetDataForFile(currentlySelectedFile);
            var (title, artist, album) = ReadTrackDetails(currentlySelectedFile);

            SideTitle.Text = title;
            SideArtistAlbum.Text = $"{artist} — {album}";
            SideRating.Text = data.Rating > 0 ? new string('⭐', data.Rating) : "Unrated";
            SideCategory.Text = $"Category: {data.Category}";
            SideTags.Text = $"Tags: {(data.Tags.Count > 0 ? string.Join(", ", data.Tags) : "None")}";
            SideReview.Text = string.IsNullOrWhiteSpace(data.Review) ? "No review yet." : data.Review;

            Sidebar.IsVisible = true;
        }
        else
        {
            Sidebar.IsVisible = false;
        }
    }

    private void PlaySelected_Clicked(object sender, EventArgs e)
    {
        if (currentlySelectedFile == null) return;
        PlayFile(currentlySelectedFile);
    }

    private void PlayFile(string file)
    {
        if (PlaybackStatus.CurrentMediaType == "Movie") PlaybackStatus.RequestStop();
        currentlyPlayingFile = file;
        try
        {
            var tagFile = TagLib.File.Create(file);
            string title = string.IsNullOrEmpty(tagFile.Tag.Title) ? Path.GetFileNameWithoutExtension(file) : tagFile.Tag.Title;
            NowPlayingLabel.Text = $"{title} — {tagFile.Tag.FirstPerformer ?? "Unknown Artist"}";
        }
        catch
        {
            NowPlayingLabel.Text = Path.GetFileNameWithoutExtension(file);
        }

        SeekSlider.Maximum = 1;
        SeekSlider.Value = 0;
        PositionLabel.Text = "0:00";
        DurationLabel.Text = "0:00";
        isPlaying = true;
        PlayPauseButton.Text = "⏸";
        Player.Source = MediaSource.FromFile(file);
        PublishPlaybackStatus();
    }

    private void ShuffleButton_Clicked(object sender, EventArgs e)
    {
        isShuffleEnabled = !isShuffleEnabled;
        ShuffleButton.BackgroundColor = isShuffleEnabled ? Color.FromArgb("#2196F3") : Color.FromArgb("#333333");
        ShuffleButton.TextColor = isShuffleEnabled ? Colors.White : Colors.LightGray;
        PublishPlaybackStatus();
    }

    private void PlayPauseButton_Clicked(object sender, EventArgs e)
    {
        if (currentlyPlayingFile == null) return;
        if (isPlaying)
        {
            Player.Pause();
            isPlaying = false;
            PlayPauseButton.Text = "▶";
        }
        else
        {
            Player.Play();
            isPlaying = true;
            PlayPauseButton.Text = "⏸";
        }
        PublishPlaybackStatus();
    }

    private void Player_StateChanged(object? sender, MediaStateChangedEventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (e.NewState is MediaElementState.Stopped or MediaElementState.Failed)
            {
                isPlaying = false;
                PlayPauseButton.Text = "▶";
                PublishPlaybackStatus();
            }
        });
    }

    private void Player_MediaOpened(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(UpdateDurationDisplay);

    private void Player_PositionChanged(object? sender, MediaPositionChangedEventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            UpdateDurationDisplay();
            if (isSeeking) return;
            SeekSlider.Value = Math.Min(e.Position.TotalSeconds, SeekSlider.Maximum);
            PositionLabel.Text = FormatTime(e.Position);
            PublishPlaybackStatus();
        });
    }

    private void UpdateDurationDisplay()
    {
        double durationSeconds = Player.Duration.TotalSeconds;
        if (durationSeconds > 0 && Math.Abs(SeekSlider.Maximum - durationSeconds) > 0.5)
        {
            SeekSlider.Maximum = durationSeconds;
            DurationLabel.Text = FormatTime(Player.Duration);
            PublishPlaybackStatus();
        }
    }

    private void Player_MediaEnded(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            SeekSlider.Value = 0;
            PositionLabel.Text = "0:00";
            PlayNextTrack();
        });
    }

    private void PlayNextTrack()
    {
        if (Entries.Count == 0) return;
        ListEntry? next = isShuffleEnabled
            ? Entries.Where(entry => entry.FilePath != currentlyPlayingFile).OrderBy(_ => shuffleRandom.Next()).FirstOrDefault()
            : Entries[(Entries.ToList().FindIndex(entry => entry.FilePath == currentlyPlayingFile) + 1) % Entries.Count];

        if (next?.FilePath == null) return;
        MusicListView.SelectedItem = next;
        PlayFile(next.FilePath);
    }

    private void SeekSlider_DragStarted(object sender, EventArgs e) => isSeeking = true;

    private void SeekSlider_DragCompleted(object sender, EventArgs e)
    {
        isSeeking = false;
        Player.SeekTo(TimeSpan.FromSeconds(SeekSlider.Value), CancellationToken.None);
        PublishPlaybackStatus();
    }

    private void PlaybackStatus_PlayPauseRequested(object? sender, EventArgs e) => PlayPauseButton_Clicked(this, EventArgs.Empty);

    private void PlaybackStatus_ShuffleRequested(object? sender, EventArgs e) => ShuffleButton_Clicked(this, EventArgs.Empty);

    private void PlaybackStatus_SeekRequested(object? sender, double position)
    {
        SeekSlider.Value = position;
        Player.SeekTo(TimeSpan.FromSeconds(position), CancellationToken.None);
    }

    private void PlaybackStatus_VolumeRequested(object? sender, double volume)
    {
        VolumeSlider.Value = volume;
        Player.Volume = volume;
        PublishPlaybackStatus();
    }

    private void PlaybackStatus_TrackRequested(object? sender, string filePath)
    {
        PlaybackStatus.TakePendingTrack();
        PlayFile(filePath);
    }

    private void PlaybackStatus_StopRequested(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (currentlyPlayingFile == null) return;
            Player.Stop();
            currentlyPlayingFile = null;
            isPlaying = false;
            PlaybackStatus.Clear();
        });
    }

    private void VolumeButton_Clicked(object sender, EventArgs e) => VolumePanel.IsVisible = !VolumePanel.IsVisible;

    private void VolumeSlider_ValueChanged(object sender, ValueChangedEventArgs e)
    {
        Player.Volume = e.NewValue;
        PublishPlaybackStatus();
    }

    private void PublishPlaybackStatus() => PlaybackStatus.Update(NowPlayingLabel.Text, isPlaying, isShuffleEnabled, SeekSlider.Value, Player.Duration.TotalSeconds, Player.Volume);

    private static string FormatTime(TimeSpan time) => $"{(int)time.TotalMinutes}:{time.Seconds:00}";

    private void OpenEdit_Clicked(object sender, EventArgs e)
    {
        if (currentlySelectedFile == null) return;
        MediaItemData data = MetadataManager.GetDataForFile(currentlySelectedFile);

        EditRating.Text = data.Rating.ToString();
        EditCategory.Text = data.Category;

        QuickTags.ItemsSource = MetadataManager.GetAllKnownTags();
        EditTags.Text = string.Join(", ", data.Tags);

        EditReview.Text = data.Review;
        EditOverlay.IsVisible = true;
    }

    private void QuickTag_Clicked(object sender, EventArgs e)
    {
        if (sender is Button btn && btn.Text != null)
        {
            var current = (EditTags.Text ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToList();
            if (!current.Contains(btn.Text))
            {
                current.Add(btn.Text);
                EditTags.Text = string.Join(", ", current);
            }
        }
    }

    private void SaveEdit_Clicked(object sender, EventArgs e)
    {
        if (currentlySelectedFile == null) return;
        MediaItemData data = MetadataManager.GetDataForFile(currentlySelectedFile);
        if (int.TryParse(EditRating.Text, out int r))
            data.Rating = Math.Max(0, Math.Min(5, r));
        else
            data.Rating = 0;

        data.Category = EditCategory.Text ?? "";
        data.Review = EditReview.Text ?? "";
        data.Tags = (EditTags.Text ?? "").Split(',').Select(t => t.Trim()).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();

        MetadataManager.SaveData();
        EditOverlay.IsVisible = false;
        RefreshSidebar();
    }

    private void RefreshSidebar()
    {
        if (MusicListView.SelectedItem is not ListEntry selected || selected.FilePath == null)
        {
            Sidebar.IsVisible = false;
            return;
        }

        currentlySelectedFile = selected.FilePath;
        MediaItemData data = MetadataManager.GetDataForFile(currentlySelectedFile);
        var (title, artist, album) = ReadTrackDetails(currentlySelectedFile);

        SideTitle.Text = title;
        SideArtistAlbum.Text = $"{artist} — {album}";
        SideRating.Text = data.Rating > 0 ? new string('⭐', data.Rating) : "Unrated";
        SideCategory.Text = $"Category: {data.Category}";
        SideTags.Text = $"Tags: {(data.Tags.Count > 0 ? string.Join(", ", data.Tags) : "None")}";
        SideReview.Text = string.IsNullOrWhiteSpace(data.Review) ? "No review yet." : data.Review;

        Sidebar.IsVisible = true;
    }

    private void CancelEdit_Clicked(object sender, EventArgs e) => EditOverlay.IsVisible = false;

    private string FormatSize(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB" };
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1) { order++; len /= 1024; }
        return $"{len:0.##} {sizes[order]}";
    }
}
