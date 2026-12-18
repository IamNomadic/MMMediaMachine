using M4Maui;

string root = Path.Combine(Path.GetTempPath(), $"m4-music-test-{Guid.NewGuid():N}");
try
{
    Directory.CreateDirectory(Path.Combine(root, "Artist", "Album"));
    string first = Path.Combine(root, "track.MP3");
    string second = Path.Combine(root, "Artist", "Album", "song.flac");
    File.WriteAllText(first, "");
    File.WriteAllText(second, "");
    File.WriteAllText(Path.Combine(root, "Artist", "notes.txt"), "");

    var found = MusicLibrary.GetFiles(root).ToHashSet();
    if (!found.SetEquals(new[] { first, second }))
        throw new Exception("Music scan must include supported files in the selected folder and subfolders only.");

    bool missingReported = false;
    try
    {
        MusicLibrary.GetFiles(Path.Combine(root, "missing"));
    }
    catch (DirectoryNotFoundException)
    {
        missingReported = true;
    }
    if (!missingReported)
        throw new Exception("An inaccessible folder must not be reported as an empty library.");

    Console.WriteLine("Music library scan tests passed.");
}
finally
{
    Directory.Delete(root, recursive: true);
}
