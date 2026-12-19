using ServiceBuilder.Core.Library;
using ServiceBuilder.Core.Memory;
using ServiceBuilder.Core.Settings;

namespace ServiceBuilder.Services;

/// <summary>The settings, song memory and library shared by every window.</summary>
public sealed class BuilderSession
{
    public BuilderSession(BuilderSettings settings, SongMemory memory, IUserInterface ui)
    {
        Settings = settings;
        Memory = memory;
        Ui = ui;
        Index = LibraryIndex.FromEntries(Array.Empty<LibraryEntry>());
        Matcher = new SongMatcher(Index, Memory);
    }

    public BuilderSettings Settings { get; set; }
    public SongMemory Memory { get; }
    public IUserInterface Ui { get; }
    public LibraryIndex Index { get; private set; }
    public SongMatcher Matcher { get; private set; }

    /// <summary>Scans the lyrics folders again. Returns a warning in plain words when something is wrong, else null.</summary>
    public string? RefreshLibrary()
    {
        var (index, warning) = LibraryFactory.Build(Settings);
        Index = index;
        Matcher = new SongMatcher(Index, Memory);
        return warning;
    }
}

public static class LibraryFactory
{
    public static (LibraryIndex Index, string? Warning) Build(BuilderSettings settings)
    {
        var folders = new List<LibraryFolder>();
        string? warning = null;
        string lyrics = settings.LyricsFolder;
        if (!Directory.Exists(lyrics))
            warning = "The lyrics folder was not found: " + lyrics + ". Open Settings and choose it.";
        else
        {
            // Recursive picks up the "choir songs" folder (kind Choir); turning choir songs off scans the top folder only.
            folders.Add(new LibraryFolder(lyrics, LibraryFolderKind.Main, settings.IncludeChoirFolder, false));
            string music = Path.Combine(lyrics, "FCC Music Library");
            if (settings.IncludeMusicLibraryAudio && Directory.Exists(music))
                folders.Add(new LibraryFolder(music, LibraryFolderKind.Other, true, true));
        }
        try { return (LibraryIndex.Build(folders), warning); }
        catch (Exception ex)
        {
            Log.Error("Could not scan the lyrics library", ex);
            return (LibraryIndex.FromEntries(Array.Empty<LibraryEntry>()), "The lyrics folder could not be read: " + ex.Message);
        }
    }
}
