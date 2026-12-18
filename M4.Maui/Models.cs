using System.Collections.Generic;

namespace M4Maui;

public class MediaItemData
{
    public List<string> Tags { get; set; } = new List<string>();
    public List<string> Actors { get; set; } = new List<string>();
    public string Category { get; set; } = "Uncategorized";
    public bool IsFavorite { get; set; } = false;
    public int PlayCount { get; set; } = 0;
    public int Rating { get; set; } = 0;
    public string Review { get; set; } = "";
    public string Notes { get; set; } = "";
}

public class MediaCard
{
    public string Title { get; set; } = "";
    public string Subtext { get; set; } = "";
    public string FilePath { get; set; } = "";
    public MediaItemData? CustomData { get; set; }
    public List<string> SearchTerms { get; set; } = new List<string>();
}

public class CategorySelection
{
    public string Name { get; set; } = "";
    public bool IsSelected { get; set; }
}

public class RowSettings
{
    public bool IsRandom { get; set; } = true;
    public List<string> Keywords { get; set; } = new List<string>();
}

public class HomeConfig
{
    public RowSettings MovieRow { get; set; } = new RowSettings();
    public RowSettings MusicRow { get; set; } = new RowSettings();
}

// Represents a single row in the Movies/Music library list, including non-selectable section headers.
public class ListEntry
{
    public string DisplayText { get; set; } = "";
    public string? FilePath { get; set; }
    public bool IsSelectable => FilePath != null;
}

public static class PlaybackStatus
{
    public static string? CurrentTrack { get; private set; }
    public static string CurrentMediaType { get; private set; } = "Music";
    public static bool IsPlaying { get; private set; }
    public static bool IsShuffleEnabled { get; private set; }
    public static double Position { get; private set; }
    public static double Duration { get; private set; } = 1;
    public static double Volume { get; private set; } = 1;
    public static string? PendingTrack { get; private set; }
    public static event EventHandler? Changed;
    public static event EventHandler? PlayPauseRequested;
    public static event EventHandler? ShuffleRequested;
    public static event EventHandler<double>? SeekRequested;
    public static event EventHandler<double>? VolumeRequested;
    public static event EventHandler<string>? TrackRequested;
    public static event EventHandler? StopRequested;

    public static void Update(string track, bool isPlaying, bool isShuffleEnabled, double position, double duration, double volume, string mediaType = "Music")
    {
        CurrentTrack = track;
        CurrentMediaType = mediaType;
        IsPlaying = isPlaying;
        IsShuffleEnabled = isShuffleEnabled;
        Position = position;
        Duration = Math.Max(1, duration);
        Volume = volume;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    public static void Clear()
    {
        CurrentTrack = null;
        IsPlaying = false;
        Position = 0;
        Duration = 1;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    public static void RequestPlayPause() => PlayPauseRequested?.Invoke(null, EventArgs.Empty);
    public static void RequestShuffle() => ShuffleRequested?.Invoke(null, EventArgs.Empty);
    public static void RequestSeek(double position) => SeekRequested?.Invoke(null, position);
    public static void RequestVolume(double volume) => VolumeRequested?.Invoke(null, volume);
    public static void RequestStop() => StopRequested?.Invoke(null, EventArgs.Empty);
    public static void RequestTrack(string filePath)
    {
        PendingTrack = filePath;
        TrackRequested?.Invoke(null, filePath);
    }

    public static string? TakePendingTrack()
    {
        string? track = PendingTrack;
        PendingTrack = null;
        return track;
    }
}

