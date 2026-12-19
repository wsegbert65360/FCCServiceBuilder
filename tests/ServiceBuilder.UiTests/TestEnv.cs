using ServiceBuilder.Core.Memory;
using ServiceBuilder.Core.Settings;
using ServiceBuilder.Services;
using ServiceBuilder.ViewModels;

namespace ServiceBuilder.UiTests;

/// <summary>A scratch sync folder with a tiny lyrics library, settings and memory that all live in a temp folder.</summary>
internal sealed class TestEnv : IDisposable
{
    public const string RealLyrics = @"C:\Users\Win 11\Desktop\FCC Sync Folder\Church lyrics";

    public string Root { get; } = Path.Combine(Path.GetTempPath(), "fccsb-ui-" + Guid.NewGuid().ToString("N"));
    public FakeUi Ui { get; } = new();
    public BuilderSettings Settings { get; }
    public SongMemory Memory { get; }
    public BuilderSession Session { get; }

    public string Lyrics => Settings.LyricsFolder;
    public string CtwFolder => Settings.CallToWorshipFolder;
    public string OrderFolder => Settings.ServiceOrderFolder;

    /// <param name="useRealLyrics">Read the real lyrics folder (read only); outputs still go to the temp folder.</param>
    public TestEnv(bool useRealLyrics = false, params string[] lyricFiles)
    {
        Directory.CreateDirectory(Root);
        Settings = BuilderSettings.Load(Path.Combine(Root, "data", "settings.json"));
        Settings.SyncRoot = Root;
        Settings.ServiceTemplate = BuilderSettings.CreateDefaultTemplate(Root);
        Settings.CallToWorshipFolder = Path.Combine(Root, "Call to Worship");
        Settings.ServiceOrderFolder = Path.Combine(Root, "Church Service Order");
        Settings.LyricsFolder = useRealLyrics ? RealLyrics : Path.Combine(Root, "Church lyrics");
        Directory.CreateDirectory(Path.Combine(Root, "Church lyrics"));
        foreach (var f in lyricFiles) Touch(Path.Combine(Root, "Church lyrics", f));
        // The fixed files of the default template
        foreach (var f in new[] { "2 hours of Christian Music.mp4", "45 min of Christmas Songs.mp4", "1Gloria Patri.mp4",
                                  "1Scooby (for childrens sermon).mp4", "1Doxology.mp4",
                                  "1Give Thanks with a grateful heart (for end of church).mp4" })
            Touch(Path.Combine(Root, "Church lyrics", f));
        Touch(Path.Combine(Root, "pictures", "Lord's Prayer.png"));
        Memory = SongMemory.Load(Path.Combine(Root, "data", "song-memory.json"), Root);
        Session = new BuilderSession(Settings, Memory, Ui);
    }

    public static void Touch(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
    }

    public MainViewModel NewMain() => new(Session);

    public static string SheetPath => Path.Combine(AppContext.BaseDirectory, "Fixtures", "January 2027.docx");

    public void Dispose()
    {
        try { Directory.Delete(Root, true); } catch { }
    }
}
