using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace M4Maui;

public static class MetadataManager
{
    private static Dictionary<string, MediaItemData> LibraryData = new Dictionary<string, MediaItemData>();

    // The media root directory is stored in app Preferences instead of a file next to the exe,
    // since Android has no concept of a "current directory" next to the binary.
    public static string? GetMediaRoot() => Preferences.Default.Get<string?>("MediaPath", null);

    public static void SetMediaRoot(string path) => Preferences.Default.Set("MediaPath", path);

    private static string? GetJsonPath()
    {
        string? root = GetMediaRoot();
        return root == null ? null : Path.Combine(root, "library_data.json");
    }

    public static void LoadData()
    {
        string? path = GetJsonPath();
        if (path != null && File.Exists(path))
        {
            try
            {
                string json = File.ReadAllText(path);
                LibraryData = JsonSerializer.Deserialize<Dictionary<string, MediaItemData>>(json) ?? new Dictionary<string, MediaItemData>();
            }
            catch { LibraryData = new Dictionary<string, MediaItemData>(); }
        }
    }

    public static void SaveData()
    {
        string? path = GetJsonPath();
        if (path != null)
        {
            string json = JsonSerializer.Serialize(LibraryData, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
        }
    }

    public static MediaItemData GetDataForFile(string fullFilePath)
    {
        string root = GetMediaRoot() ?? "";
        string relativePath = fullFilePath.Replace(root, "").ToLower();

        if (!LibraryData.ContainsKey(relativePath))
        {
            LibraryData[relativePath] = new MediaItemData();
        }

        return LibraryData[relativePath];
    }

    public static List<string> GetAllKnownCategories() =>
        LibraryData.Values.Select(v => v.Category).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().OrderBy(c => c).ToList();

    public static List<string> GetAllKnownTags() =>
        LibraryData.Values.SelectMany(v => v.Tags).Where(t => !string.IsNullOrWhiteSpace(t)).Distinct().OrderBy(t => t).ToList();

    public static List<string> GetAllKnownActors() =>
        LibraryData.Values.SelectMany(v => v.Actors).Where(a => !string.IsNullOrWhiteSpace(a)).Distinct().OrderBy(a => a).ToList();
}
