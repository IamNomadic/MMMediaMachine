using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace M4Maui.Pages;

public partial class HomePage : ContentPage
{
    private List<MediaCard> AllMovies = new List<MediaCard>();
    private List<MediaCard> AllMusic = new List<MediaCard>();
    private HomeConfig currentSettings = new HomeConfig();
    private string? currentMovieRandomCat = null;
    private string? currentMusicRandomCat = null;
    private string editingRowType = "";
    private readonly SemaphoreSlim loadLock = new(1, 1);

    public HomePage()
    {
        InitializeComponent();
        PlaybackStatus.Changed += PlaybackStatus_Changed;
        UpdateNowPlayingBar();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await loadLock.WaitAsync();
        try
        {
            AllMovies.Clear();
            AllMusic.Clear();
            MovieCards.ItemsSource = null;
            MusicCards.ItemsSource = null;
            currentMovieRandomCat = null;
            currentMusicRandomCat = null;
            LoadHomeSettings();
            await LoadMediaLibrariesAsync();
        }
        finally
        {
            loadLock.Release();
        }
    }

    private void PlaybackStatus_Changed(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(UpdateNowPlayingBar);

    private void UpdateNowPlayingBar()
    {
        NowPlayingBar.IsVisible = !string.IsNullOrEmpty(PlaybackStatus.CurrentTrack);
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

    private static string? GetHomeConfigPath()
    {
        string? root = MetadataManager.GetMediaRoot();
        return root == null ? null : Path.Combine(root, "home_config.json");
    }

    private void LoadHomeSettings()
    {
        string? configPath = GetHomeConfigPath();
        if (configPath != null && File.Exists(configPath))
        {
            try
            {
                string json = File.ReadAllText(configPath);
                currentSettings = JsonSerializer.Deserialize<HomeConfig>(json) ?? new HomeConfig();
            }
            catch { /* Fallback to default */ }
        }
    }

    private void SaveHomeSettings()
    {
        string? configPath = GetHomeConfigPath();
        if (configPath != null)
        {
            string json = JsonSerializer.Serialize(currentSettings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(configPath, json);
        }
    }

    private async Task LoadMediaLibrariesAsync()
    {
        string? rootPath = MetadataManager.GetMediaRoot();
        if (string.IsNullOrEmpty(rootPath))
        {
            MovieRowTitle.Text = "Please set media directory in Settings.";
            MusicRowTitle.Text = "Please set media directory in Settings.";
            return;
        }

        try
        {
            MetadataManager.LoadData();
            await LoadFilesIntoListAsync(Path.Combine(rootPath, "movies"), AllMovies);
            await LoadFilesIntoListAsync(Path.Combine(rootPath, "series"), AllMovies);
            ApplyMovieFilters();
            if (await MusicStoragePermission.CheckAsync() != PermissionStatus.Granted)
            {
                MusicRowTitle.Text = "Open Music to allow access to audio.";
                return;
            }
            await LoadFilesIntoListAsync(rootPath, AllMusic);
            ApplyMusicFilters();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            MusicRowTitle.Text = $"Could not read media folder: {ex.Message}";
        }
    }

    private async Task LoadFilesIntoListAsync(string directory, List<MediaCard> targetList)
    {
        if (!Directory.Exists(directory)) return;

        string[] files = await Task.Run(() => targetList == AllMusic
            ? MusicLibrary.GetFiles(directory)
            : Directory.GetFiles(directory, "*.*", SearchOption.AllDirectories));
        string[] validExts = { ".mp4", ".mkv", ".avi", ".mov", ".m4v", ".wmv", ".mp3", ".wav", ".flac", ".m4a" };

        foreach (string file in files)
        {
            if (validExts.Contains(Path.GetExtension(file).ToLower()))
            {
                string rawName = Path.GetFileNameWithoutExtension(file);
                string cleanTitle = rawName.Replace(".", " ").Replace("-", " ").Replace("_", " ");
                cleanTitle = Regex.Replace(cleanTitle, @"\b(19\d{2}|20\d{2}|720p|1080p|4k|x264|webrip)\b", "", RegexOptions.IgnoreCase).Trim();

                MediaItemData data = MetadataManager.GetDataForFile(file);
                var searchTerms = new List<string> { rawName, cleanTitle, data.Category };
                string subtext = $"Cat: {data.Category}";

                if (targetList == AllMusic)
                {
                    try
                    {
                        var tagFile = TagLib.File.Create(file);
                        string title = tagFile.Tag.Title ?? cleanTitle;
                        string artist = tagFile.Tag.FirstPerformer ?? "";
                        string album = tagFile.Tag.Album ?? "";
                        searchTerms.AddRange(new[] { title, album }.Concat(tagFile.Tag.Genres));
                        foreach (string performer in tagFile.Tag.Performers)
                        {
                            searchTerms.AddRange(SplitContributorNames(performer));
                        }
                        cleanTitle = title;
                        subtext = string.IsNullOrWhiteSpace(artist) ? subtext : artist;
                    }
                    catch { /* Use filename when embedded metadata cannot be read. */ }
                }

                targetList.Add(new MediaCard
                {
                    FilePath = file,
                    Title = data.IsFavorite ? "⭐ " + cleanTitle : cleanTitle,
                    Subtext = subtext,
                    CustomData = data,
                    SearchTerms = searchTerms.Where(term => !string.IsNullOrWhiteSpace(term)).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                });
            }
        }
    }

    private bool ItemMatchesKeyword(MediaCard item, List<string> keywords)
    {
        if (item.CustomData == null) return false;
        if (keywords.Count == 0) return true;
        return keywords.Contains(item.CustomData.Category) ||
               item.CustomData.Tags.Intersect(keywords).Any() ||
             item.CustomData.Actors.Intersect(keywords).Any() ||
             item.SearchTerms.Intersect(keywords, StringComparer.OrdinalIgnoreCase).Any();
    }

    private static IEnumerable<string> SplitContributorNames(string contributors)
    {
        return Regex.Split(contributors, @"\s*(?:,|;|&|/|\bfeat(?:\.|uring)?\b|\bft\.?\b|\bwith\b|\band\b)\s*", RegexOptions.IgnoreCase)
            .Select(name => name.Trim())
            .Where(name => !string.IsNullOrWhiteSpace(name));
    }

    private void ApplyMovieFilters()
    {
        if (currentSettings.MovieRow.IsRandom)
        {
            var available = AllMovies.SelectMany(m => new[] { m.CustomData!.Category }.Concat(m.CustomData!.Tags).Concat(m.CustomData!.Actors))
                                     .Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();

            if (available.Count > 0 && (currentMovieRandomCat == null || !available.Contains(currentMovieRandomCat)))
                currentMovieRandomCat = available[new Random().Next(available.Count)];

            if (currentMovieRandomCat != null)
            {
                MovieCards.ItemsSource = AllMovies.Where(m => ItemMatchesKeyword(m, new List<string> { currentMovieRandomCat })).ToList();
                MovieRowTitle.Text = $"Movies & Series (Random Keyword: {currentMovieRandomCat})";
            }
        }
        else
        {
            var keywords = currentSettings.MovieRow.Keywords;
            MovieCards.ItemsSource = AllMovies.Where(m => ItemMatchesKeyword(m, keywords)).ToList();
            MovieRowTitle.Text = "Movies & Series (" + (keywords.Count > 0 ? string.Join(", ", keywords) : "All Content") + ")";
        }
    }

    private void ApplyMusicFilters()
    {
        if (currentSettings.MusicRow.IsRandom)
        {
            var available = AllMusic.SelectMany(m => new[] { m.CustomData!.Category }.Concat(m.CustomData!.Tags).Concat(m.SearchTerms))
                                    .Where(s => !string.IsNullOrWhiteSpace(s))
                                    .Distinct(StringComparer.OrdinalIgnoreCase)
                                    .Where(keyword => AllMusic.Count(item => ItemMatchesKeyword(item, new List<string> { keyword })) >= 5)
                                    .ToList();

            if (available.Count == 0)
            {
                currentMusicRandomCat = null;
                MusicCards.ItemsSource = AllMusic.ToList();
                MusicRowTitle.Text = "Music Library (All Content)";
                return;
            }
            if (currentMusicRandomCat == null || !available.Contains(currentMusicRandomCat))
                currentMusicRandomCat = available[new Random().Next(available.Count)];

            if (currentMusicRandomCat != null)
            {
                MusicCards.ItemsSource = AllMusic.Where(m => ItemMatchesKeyword(m, new List<string> { currentMusicRandomCat })).ToList();
                MusicRowTitle.Text = $"Music Library (Random Keyword: {currentMusicRandomCat})";
            }
        }
        else
        {
            var keywords = currentSettings.MusicRow.Keywords;
            MusicCards.ItemsSource = AllMusic.Where(m => ItemMatchesKeyword(m, keywords)).ToList();
            MusicRowTitle.Text = "Music Library (" + (keywords.Count > 0 ? string.Join(", ", keywords) : "All Content") + ")";
        }
    }

    private void EditMovieRow_Clicked(object sender, EventArgs e)
    {
        editingRowType = "Movie";
        ConfigOverlayTitle.Text = "Edit Movie & Series Row";
        IsRandomCheckBox.IsChecked = currentSettings.MovieRow.IsRandom;

        var allKeywords = AllMovies.SelectMany(m => new[] { m.CustomData!.Category }.Concat(m.CustomData!.Tags).Concat(m.CustomData!.Actors))
                                   .Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().OrderBy(c => c).ToList();

        CategorySelectionList.ItemsSource = allKeywords.Select(k => new CategorySelection
        {
            Name = k,
            IsSelected = currentSettings.MovieRow.Keywords.Contains(k)
        }).ToList();

        CategorySelectionList.IsEnabled = !currentSettings.MovieRow.IsRandom;
        RowConfigOverlay.IsVisible = true;
    }

    private void EditMusicRow_Clicked(object sender, EventArgs e)
    {
        editingRowType = "Music";
        ConfigOverlayTitle.Text = "Edit Music Row";
        IsRandomCheckBox.IsChecked = currentSettings.MusicRow.IsRandom;

        var allKeywords = AllMusic.SelectMany(m => new[] { m.CustomData!.Category }.Concat(m.CustomData!.Tags).Concat(m.SearchTerms))
                                  .Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().OrderBy(c => c).ToList();

        CategorySelectionList.ItemsSource = allKeywords.Select(k => new CategorySelection
        {
            Name = k,
            IsSelected = currentSettings.MusicRow.Keywords.Contains(k)
        }).ToList();

        CategorySelectionList.IsEnabled = !currentSettings.MusicRow.IsRandom;
        RowConfigOverlay.IsVisible = true;
    }

    private async void MusicCards_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is MediaCard selected && !string.IsNullOrEmpty(selected.FilePath))
        {
            PlaybackStatus.RequestTrack(selected.FilePath);
            MusicCards.SelectedItem = null;
            await Shell.Current.GoToAsync("//Music");
        }
    }

    private void IsRandomCheckBox_CheckedChanged(object sender, CheckedChangedEventArgs e)
    {
        CategorySelectionList.IsEnabled = !e.Value;
    }

    private void CancelConfig_Clicked(object sender, EventArgs e) => RowConfigOverlay.IsVisible = false;

    private void SaveConfig_Clicked(object sender, EventArgs e)
    {
        var selections = (CategorySelectionList.ItemsSource as List<CategorySelection>)?
                         .Where(c => c.IsSelected).Select(c => c.Name).ToList() ?? new List<string>();

        if (editingRowType == "Movie")
        {
            currentSettings.MovieRow.IsRandom = IsRandomCheckBox.IsChecked;
            currentSettings.MovieRow.Keywords = selections;
            currentMovieRandomCat = null;
            ApplyMovieFilters();
        }
        else
        {
            currentSettings.MusicRow.IsRandom = IsRandomCheckBox.IsChecked;
            currentSettings.MusicRow.Keywords = selections;
            currentMusicRandomCat = null;
            ApplyMusicFilters();
        }

        SaveHomeSettings();
        RowConfigOverlay.IsVisible = false;
    }
}
