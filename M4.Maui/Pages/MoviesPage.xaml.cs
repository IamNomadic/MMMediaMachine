using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Threading;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
#if WINDOWS
using Microsoft.UI;
using Microsoft.UI.Windowing;
using WinRT.Interop;
#endif

namespace M4Maui.Pages;

public partial class MoviesPage : ContentPage
{
    private string? currentlySelectedFile = null;
    private bool isVideoSeeking;
    private bool isVideoFullscreen;
    private double videoDragStartX;
    private double videoDragStartY;
    private ObservableCollection<ListEntry> Entries = new ObservableCollection<ListEntry>();

    public MoviesPage()
    {
        InitializeComponent();
        PlaybackStatus.Changed += PlaybackStatus_Changed;
        PlaybackStatus.StopRequested += PlaybackStatus_StopRequested;
        UpdateNowPlayingBar();
        MovieListView.ItemsSource = Entries;
        _ = LoadVideoFilesAsync();
    }

    private void PlaybackStatus_Changed(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(UpdateNowPlayingBar);

    private void UpdateNowPlayingBar()
    {
        NowPlayingBar.IsVisible = !string.IsNullOrEmpty(PlaybackStatus.CurrentTrack) && PlaybackStatus.CurrentMediaType != "Movie";
        NowPlayingLabel.Text = PlaybackStatus.CurrentTrack;
        PlayPauseButton.Text = PlaybackStatus.IsPlaying ? "⏸" : "▶";
        ShuffleButton.BackgroundColor = PlaybackStatus.IsShuffleEnabled ? Color.FromArgb("#2196F3") : Color.FromArgb("#333333");
        SeekSlider.Maximum = PlaybackStatus.Duration;
        SeekSlider.Value = PlaybackStatus.Position;
        PositionLabel.Text = FormatTime(PlaybackStatus.Position);
        DurationLabel.Text = FormatTime(PlaybackStatus.Duration);
        VolumeSlider.Value = PlaybackStatus.Volume;
    }

    private void ShuffleButton_Clicked(object sender, EventArgs e) => PlaybackStatus.RequestShuffle();
    private void PlayPauseButton_Clicked(object sender, EventArgs e) => PlaybackStatus.RequestPlayPause();
    private void SeekSlider_DragCompleted(object sender, EventArgs e) => PlaybackStatus.RequestSeek(SeekSlider.Value);
    private void VolumeButton_Clicked(object sender, EventArgs e) => VolumePanel.IsVisible = !VolumePanel.IsVisible;
    private void VolumeSlider_ValueChanged(object sender, ValueChangedEventArgs e) => PlaybackStatus.RequestVolume(e.NewValue);
    private static string FormatTime(double seconds) => $"{(int)(seconds / 60)}:{(int)seconds % 60:00}";
    private static string FormatTime(TimeSpan time) => FormatTime(time.TotalSeconds);

    private void PlaySelected_Clicked(object sender, EventArgs e)
    {
        if (!string.IsNullOrEmpty(currentlySelectedFile)) PlayVideo(currentlySelectedFile);
    }

    private void PlayVideo(string file)
    {
        if (VideoOverlay.IsVisible)
        {
            VideoPlayer.Stop();
            VideoOverlay.IsVisible = false;
            PlaybackStatus.Clear();
        }
        PlaybackStatus.RequestStop();
        isVideoFullscreen = false;
        VideoPanel.WidthRequest = 760;
        VideoPanel.HeightRequest = 500;
        VideoPanel.Padding = 0;
        VideoPanel.VerticalOptions = LayoutOptions.Center;
        VideoPanel.HorizontalOptions = LayoutOptions.Center;
        VideoPanel.TranslationX = 0;
        VideoPanel.TranslationY = 0;
        VideoChrome.IsVisible = false;
        VideoTitleLabel.Text = Path.GetFileNameWithoutExtension(file);
        VideoSeekSlider.Value = 0;
        VideoSeekSlider.Maximum = 1;
        VideoPositionLabel.Text = "0:00";
        VideoDurationLabel.Text = "0:00";
        VideoOverlay.IsVisible = true;
        Shell.SetTabBarIsVisible(this, true);
        VideoPlayer.Volume = PlaybackStatus.Volume;
        VideoPlayer.Source = MediaSource.FromFile(file);
    }

    private void PlaybackStatus_StopRequested(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (!VideoOverlay.IsVisible) return;
            VideoPlayer.Stop();
            VideoOverlay.IsVisible = false;
            Shell.SetTabBarIsVisible(this, true);
            PlaybackStatus.Clear();
        });
    }

    private void VideoPlayPauseButton_Clicked(object sender, EventArgs e)
    {
        if (VideoPlayer.CurrentState == MediaElementState.Playing) VideoPlayer.Pause();
        else VideoPlayer.Play();
        UpdateVideoControls();
    }

    private void VideoSeekSlider_DragStarted(object sender, EventArgs e) => isVideoSeeking = true;

    private void VideoSeekSlider_DragCompleted(object sender, EventArgs e)
    {
        isVideoSeeking = false;
        VideoPlayer.SeekTo(TimeSpan.FromSeconds(VideoSeekSlider.Value), CancellationToken.None);
        PublishVideoStatus();
    }

    private void VideoPlayer_MediaOpened(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(UpdateVideoDuration);

    private void VideoPlayer_PositionChanged(object? sender, MediaPositionChangedEventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            UpdateVideoDuration();
            if (isVideoSeeking) return;
            VideoSeekSlider.Value = Math.Min(e.Position.TotalSeconds, VideoSeekSlider.Maximum);
            VideoPositionLabel.Text = FormatTime(e.Position);
            PublishVideoStatus();
        });
    }

    private void VideoPlayer_StateChanged(object? sender, MediaStateChangedEventArgs e) => MainThread.BeginInvokeOnMainThread(UpdateVideoControls);

    private void VideoPlayer_MediaEnded(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            VideoSeekSlider.Value = 0;
            VideoPositionLabel.Text = "0:00";
            UpdateVideoControls();
        });
    }

    private void UpdateVideoDuration()
    {
        double duration = VideoPlayer.Duration.TotalSeconds;
        if (duration > 0) VideoSeekSlider.Maximum = duration;
        VideoDurationLabel.Text = FormatTime(VideoPlayer.Duration);
    }

    private void UpdateVideoControls()
    {
        bool playing = VideoPlayer.CurrentState == MediaElementState.Playing;
        VideoPlayPauseButton.Text = playing ? "⏸ Pause" : "▶ Play";
        PublishVideoStatus();
    }

    private void VideoPanel_PointerEntered(object? sender, PointerEventArgs e) => VideoChrome.IsVisible = true;

    private void VideoPanel_PointerExited(object? sender, PointerEventArgs e) => VideoChrome.IsVisible = false;

    private void VideoPanel_PanUpdated(object? sender, PanUpdatedEventArgs e)
    {
        if (isVideoFullscreen) return;

        switch (e.StatusType)
        {
            case GestureStatus.Started:
                videoDragStartX = VideoPanel.TranslationX;
                videoDragStartY = VideoPanel.TranslationY;
                break;
            case GestureStatus.Running:
                VideoPanel.TranslationX = videoDragStartX + e.TotalX;
                VideoPanel.TranslationY = videoDragStartY + e.TotalY;
                break;
        }
    }

    private void PublishVideoStatus() => PlaybackStatus.Update(VideoTitleLabel.Text, VideoPlayer.CurrentState == MediaElementState.Playing, false, VideoSeekSlider.Value, VideoPlayer.Duration.TotalSeconds, VideoPlayer.Volume, "Movie");

    private void FullscreenButton_Clicked(object sender, EventArgs e)
    {
        isVideoFullscreen = !isVideoFullscreen;
        VideoPanel.WidthRequest = isVideoFullscreen ? -1 : 760;
        VideoPanel.HeightRequest = isVideoFullscreen ? -1 : 500;
        VideoPanel.Padding = 0;
        VideoPanel.VerticalOptions = isVideoFullscreen ? LayoutOptions.Fill : LayoutOptions.Center;
        VideoPanel.HorizontalOptions = isVideoFullscreen ? LayoutOptions.Fill : LayoutOptions.Center;
        VideoPanel.TranslationX = 0;
        VideoPanel.TranslationY = 0;
        Shell.SetTabBarIsVisible(this, !isVideoFullscreen);
        SetNativeBorderless(isVideoFullscreen);
    }

    private void SetNativeBorderless(bool borderless)
    {
#if WINDOWS
        if (Window?.Handler?.PlatformView is MauiWinUIWindow mauiWindow)
        {
            WindowId windowId = new WindowId((ulong)mauiWindow.WindowHandle.ToInt64());
            AppWindow appWindow = AppWindow.GetFromWindowId(windowId);
            if (appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.SetBorderAndTitleBar(!borderless, !borderless);
                presenter.Maximize();
            }
        }
#endif
    }

    private void CloseVideoButton_Clicked(object sender, EventArgs e)
    {
        VideoPlayer.Stop();
        VideoOverlay.IsVisible = false;
        VideoChrome.IsVisible = false;
        Shell.SetTabBarIsVisible(this, true);
        SetNativeBorderless(false);
        PlaybackStatus.Clear();
    }

    private async Task LoadVideoFilesAsync()
    {
        string? rootPath = MetadataManager.GetMediaRoot();

        if (!string.IsNullOrEmpty(rootPath))
        {
            MetadataManager.LoadData();
            string moviesPath = Path.Combine(rootPath, "movies");
            string seriesPath = Path.Combine(rootPath, "series");

            AddToList("=== MOVIES ===", null);
            await Task.Run(() => IndexMovies(moviesPath));

            AddToList("", null);
            AddToList("=== SERIES ===", null);
            await Task.Run(() => IndexSeries(seriesPath));
        }
        else
        {
            AddToList("Please go to Settings and set your Media Directory first.", null);
        }
    }

    private void AddToList(string displayText, string? filePath)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            Entries.Add(new ListEntry { DisplayText = displayText, FilePath = filePath });
        });
    }

    private void MovieListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is ListEntry selected && selected.FilePath != null)
        {
            currentlySelectedFile = selected.FilePath;
            MediaItemData data = MetadataManager.GetDataForFile(currentlySelectedFile);

            SideTitle.Text = Path.GetFileNameWithoutExtension(currentlySelectedFile);
            SideRating.Text = data.Rating > 0 ? new string('⭐', data.Rating) : "Unrated";
            SideCategory.Text = $"Category: {data.Category}";
            SideActors.Text = $"Actors: {(data.Actors.Count > 0 ? string.Join(", ", data.Actors) : "None")}";
            SideTags.Text = $"Tags: {(data.Tags.Count > 0 ? string.Join(", ", data.Tags) : "None")}";
            SideReview.Text = string.IsNullOrWhiteSpace(data.Review) ? "No review yet." : data.Review;
            SideNotes.Text = string.IsNullOrWhiteSpace(data.Notes) ? "No notes added." : data.Notes;

            Sidebar.IsVisible = true;
        }
        else
        {
            Sidebar.IsVisible = false;
        }
    }

    private void OpenEdit_Clicked(object sender, EventArgs e)
    {
        if (currentlySelectedFile == null) return;
        MediaItemData data = MetadataManager.GetDataForFile(currentlySelectedFile);

        EditRating.Text = data.Rating > 0 ? data.Rating.ToString() : "";

        QuickCategories.ItemsSource = MetadataManager.GetAllKnownCategories();
        EditCategory.Text = data.Category;

        QuickActors.ItemsSource = MetadataManager.GetAllKnownActors();
        EditActors.Text = string.Join(", ", data.Actors);

        QuickTags.ItemsSource = MetadataManager.GetAllKnownTags();
        EditTags.Text = string.Join(", ", data.Tags);

        EditReview.Text = data.Review;

        EditOverlay.IsVisible = true;
    }

    private void QuickCategory_Clicked(object sender, EventArgs e)
    {
        if (sender is Button btn && btn.Text != null) EditCategory.Text = btn.Text;
    }

    private void QuickActor_Clicked(object sender, EventArgs e)
    {
        if (sender is Button btn && btn.Text != null)
        {
            var current = (EditActors.Text ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToList();
            if (!current.Contains(btn.Text))
            {
                current.Add(btn.Text);
                EditActors.Text = string.Join(", ", current);
            }
        }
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

    private void CancelEdit_Clicked(object sender, EventArgs e) => EditOverlay.IsVisible = false;

    private void SaveEdit_Clicked(object sender, EventArgs e)
    {
        if (currentlySelectedFile == null) return;
        MediaItemData data = MetadataManager.GetDataForFile(currentlySelectedFile);

        if (int.TryParse(EditRating.Text, out int parsedRating))
            data.Rating = Math.Max(0, Math.Min(5, parsedRating));
        else
            data.Rating = 0;

        data.Category = string.IsNullOrWhiteSpace(EditCategory.Text) ? "Uncategorized" : EditCategory.Text;
        data.Review = EditReview.Text ?? "";

        data.Actors = (EditActors.Text ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToList();
        data.Tags = (EditTags.Text ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToList();

        MetadataManager.SaveData();
        EditOverlay.IsVisible = false;

        RefreshSidebar();
    }

    private void RefreshSidebar()
    {
        if (MovieListView.SelectedItem is not ListEntry selected || selected.FilePath == null)
        {
            Sidebar.IsVisible = false;
            return;
        }

        currentlySelectedFile = selected.FilePath;
        MediaItemData data = MetadataManager.GetDataForFile(currentlySelectedFile);

        SideTitle.Text = Path.GetFileNameWithoutExtension(currentlySelectedFile);
        SideRating.Text = data.Rating > 0 ? new string('⭐', data.Rating) : "Unrated";
        SideCategory.Text = $"Category: {data.Category}";
        SideActors.Text = $"Actors: {(data.Actors.Count > 0 ? string.Join(", ", data.Actors) : "None")}";
        SideTags.Text = $"Tags: {(data.Tags.Count > 0 ? string.Join(", ", data.Tags) : "None")}";
        SideReview.Text = string.IsNullOrWhiteSpace(data.Review) ? "No review yet." : data.Review;
        SideNotes.Text = string.IsNullOrWhiteSpace(data.Notes) ? "No notes added." : data.Notes;

        Sidebar.IsVisible = true;
    }

    private void IndexMovies(string path)
    {
        if (Directory.Exists(path))
        {
            string[] files = Directory.GetFiles(path, "*.*", SearchOption.AllDirectories);
            bool found = false;

            foreach (string file in files)
            {
                if (IsVideoFile(file))
                {
                    ProcessMovieFile(file);
                    found = true;
                }
            }
            if (!found) AddToList("(No movies found)", null);
        }
        else AddToList("(Folder not found)", null);
    }

    private void IndexSeries(string path)
    {
        if (Directory.Exists(path))
        {
            string[] looseFiles = Directory.GetFiles(path, "*.*", SearchOption.TopDirectoryOnly);
            var looseVideos = looseFiles.Where(f => IsVideoFile(f)).ToArray();

            if (looseVideos.Length > 0)
            {
                AddToList("📺 LOOSE EPISODES", null);
                ProcessEpisodeGroup(looseVideos, "Loose Episodes", "   ▶ ");
                AddToList("", null);
            }

            string[] showFolders = Directory.GetDirectories(path, "*", SearchOption.TopDirectoryOnly);
            if (showFolders.Length == 0 && looseVideos.Length == 0) return;

            foreach (string showDir in showFolders)
            {
                string[] allShowFiles = Directory.GetFiles(showDir, "*.*", SearchOption.AllDirectories);
                if (!allShowFiles.Any(f => IsVideoFile(f))) continue;

                string showTitle = Path.GetFileName(showDir);
                AddToList($"📺 {showTitle.ToUpper()}", null);

                string[] mainFiles = Directory.GetFiles(showDir, "*.*", SearchOption.TopDirectoryOnly);
                var mainVideos = mainFiles.Where(f => IsVideoFile(f)).ToArray();

                if (mainVideos.Length > 0)
                {
                    AddToList("   ▶ Main Series", null);
                    ProcessEpisodeGroup(mainVideos, showTitle, "      ");
                }

                string[] seasonFolders = Directory.GetDirectories(showDir, "*", SearchOption.TopDirectoryOnly);
                List<string> sortedSeasons = new List<string>(seasonFolders);
                sortedSeasons.Sort((a, b) => ExtractNumber(Path.GetFileName(a)).CompareTo(ExtractNumber(Path.GetFileName(b))));

                foreach (string seasonDir in sortedSeasons)
                {
                    string seasonName = Path.GetFileName(seasonDir);
                    string[] seasonFiles = Directory.GetFiles(seasonDir, "*.*", SearchOption.AllDirectories);
                    var seasonVideos = seasonFiles.Where(f => IsVideoFile(f)).ToArray();

                    if (seasonVideos.Length > 0)
                    {
                        AddToList($"   ▶ {seasonName}", null);
                        ProcessEpisodeGroup(seasonVideos, showTitle, "      ");
                    }
                }
                AddToList("", null);
            }
        }
        else AddToList("(Folder not found)", null);
    }

    private void ProcessEpisodeGroup(string[] files, string showTitle, string indent)
    {
        HashSet<string> wordsToStrip = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string[] garbageTags = { "mkv", "mp4", "avi", "webrip", "web-dl", "web", "dl", "hdtv", "bluray", "brrip", "bdrip", "x264", "x265", "hevc", "h264", "h265", "aac", "dd5", "galaxytv", "yify", "rarbg", "eztv", "10bit", "hdr", "xvid", "divx", "remux" };
        foreach (var tag in garbageTags) wordsToStrip.Add(tag);

        if (files.Length > 1)
        {
            var commonTokens = new HashSet<string>(GetWords(Path.GetFileNameWithoutExtension(files[0])), StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < files.Length; i++) commonTokens.IntersectWith(GetWords(Path.GetFileNameWithoutExtension(files[i])));
            var seriesTokens = new HashSet<string>(GetWords(showTitle), StringComparer.OrdinalIgnoreCase);
            commonTokens.ExceptWith(seriesTokens);
            foreach (var repeatingWord in commonTokens) wordsToStrip.Add(repeatingWord);
        }

        foreach (string file in files)
        {
            string rawName = Path.GetFileNameWithoutExtension(file);
            long fileSizeBytes = new FileInfo(file).Length;
            string formattedSize = FormatSize(fileSizeBytes);
            string year = "", resolution = "", epNumber = "";

            rawName = Regex.Replace(rawName, @"\b(19\d{2}|20\d{2})\b", m => { if (string.IsNullOrEmpty(year)) year = m.Value; return " "; });
            rawName = Regex.Replace(rawName, @"\b(\d{3,4}[pP]|4[kK])\b", m => { if (string.IsNullOrEmpty(resolution)) resolution = m.Value; return " "; });

            string epPattern = @"(?i)(?:s\d{1,2})?e(\d{1,3})\b|(?:\d{1,2}x)(\d{1,3})\b|(?:ep|episode)\s*(\d{1,3})\b";
            Match epMatch = Regex.Match(rawName, epPattern);
            if (epMatch.Success)
            {
                string num = epMatch.Groups[1].Success ? epMatch.Groups[1].Value : epMatch.Groups[2].Success ? epMatch.Groups[2].Value : epMatch.Groups[3].Value;
                epNumber = "E" + num.PadLeft(2, '0');
                rawName = Regex.Replace(rawName, epPattern, " ");
            }
            else
            {
                Match startNumMatch = Regex.Match(rawName, @"^\s*(\d{1,3})\b");
                if (startNumMatch.Success)
                {
                    epNumber = "E" + startNumMatch.Groups[1].Value.PadLeft(2, '0');
                    rawName = Regex.Replace(rawName, @"^\s*(\d{1,3})\b", " ");
                }
            }

            var titleTokens = Regex.Split(rawName, @"([^a-zA-Z0-9]+)");
            string cleanTitle = "";
            foreach (var token in titleTokens)
            {
                if (Regex.IsMatch(token, @"^[a-zA-Z0-9]+$")) { if (!wordsToStrip.Contains(token)) cleanTitle += token; }
                else cleanTitle += token;
            }

            string title = cleanTitle.Replace(".", " ").Replace("-", " ").Replace("_", " ").Trim();
            title = Regex.Replace(title, "([a-z])([A-Z])", "$1 $2");
            title = Regex.Replace(title, @"\s+", " ").Trim();

            string finalTitle;
            if (!string.IsNullOrEmpty(epNumber))
            {
                finalTitle = epNumber;
                if (!string.IsNullOrEmpty(title)) finalTitle += " - " + title;
            }
            else finalTitle = string.IsNullOrEmpty(title) ? "Unknown Episode" : title;

            MediaItemData data = MetadataManager.GetDataForFile(file);
            if (data.IsFavorite) finalTitle = "⭐ " + finalTitle;

            List<string> displayParts = new List<string> { finalTitle };
            if (!string.IsNullOrEmpty(year)) displayParts.Add($"Year: {year}");
            if (!string.IsNullOrEmpty(resolution)) displayParts.Add($"Res: {resolution.ToLower()}");
            displayParts.Add($"Size: {formattedSize}");

            AddToList(indent + string.Join("   |   ", displayParts), file);
        }
    }

    private void ProcessMovieFile(string file)
    {
        string rawName = Path.GetFileNameWithoutExtension(file);
        long fileSizeBytes = new FileInfo(file).Length;
        string formattedSize = FormatSize(fileSizeBytes);

        int titleEndIndex = rawName.Length;
        string year = "", resolution = "";

        foreach (Match m in Regex.Matches(rawName, @"\b(19\d{2}|20\d{2})\b"))
        {
            year = m.Value;
            if (m.Index > 0 && m.Index < titleEndIndex) titleEndIndex = m.Index;
        }

        foreach (Match m in Regex.Matches(rawName, @"\b(\d{3,4}[pP]|4[kK])\b"))
        {
            resolution = m.Value;
            if (m.Index > 0 && m.Index < titleEndIndex) titleEndIndex = m.Index;
        }

        string title = rawName.Substring(0, titleEndIndex);
        title = title.Replace(".", " ").Replace("-", " ").Replace("_", " ").Trim();
        title = Regex.Replace(title, "([a-z])([A-Z])", "$1 $2");
        if (string.IsNullOrWhiteSpace(title)) title = rawName;

        MediaItemData data = MetadataManager.GetDataForFile(file);
        if (data.IsFavorite) title = "⭐ " + title;

        List<string> displayParts = new List<string> { title };
        if (!string.IsNullOrEmpty(year)) displayParts.Add($"Year: {year}");
        if (!string.IsNullOrEmpty(resolution)) displayParts.Add($"Res: {resolution.ToLower()}");
        displayParts.Add($"Size: {formattedSize}");

        AddToList(string.Join("   |   ", displayParts), file);
    }

    private List<string> GetWords(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new List<string>();
        return Regex.Split(text, @"[^a-zA-Z0-9]+").Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
    }

    private bool IsVideoFile(string file)
    {
        string ext = Path.GetExtension(file).ToLower().Trim();
        string[] validExts = { ".mp4", ".mkv", ".avi", ".mov", ".m4v", ".wmv", ".flv", ".webm", ".mpg", ".mpeg", ".ts", ".vob" };
        if (validExts.Contains(ext)) return true;
        try
        {
            using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (fs.Length >= 16)
                {
                    byte[] buffer = new byte[16];
                    fs.Read(buffer, 0, 16);
                    if (buffer[0] == 0x1A && buffer[1] == 0x45 && buffer[2] == 0xDF && buffer[3] == 0xA3) return true;
                    if (buffer[4] == 0x66 && buffer[5] == 0x74 && buffer[6] == 0x79 && buffer[7] == 0x70) return true;
                    if (buffer[0] == 0x52 && buffer[1] == 0x49 && buffer[2] == 0x46 && buffer[3] == 0x46 &&
                        buffer[8] == 0x41 && buffer[9] == 0x56 && buffer[10] == 0x49 && buffer[11] == 0x20) return true;
                }
            }
        }
        catch { }

        string rawName = Path.GetFileName(file).ToLower();
        return rawName.Contains("mkv") || rawName.Contains("mp4");
    }

    private int ExtractNumber(string text)
    {
        Match match = Regex.Match(text, @"\d+");
        if (match.Success && int.TryParse(match.Value, out int number)) return number;
        return int.MaxValue;
    }

    private string FormatSize(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1) { order++; len /= 1024; }
        return $"{len:0.##} {sizes[order]}";
    }
}
