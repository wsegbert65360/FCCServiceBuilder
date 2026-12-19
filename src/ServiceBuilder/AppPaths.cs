namespace ServiceBuilder;

/// <summary>Where the program keeps its own files. FCCSB_DATA_DIR moves all of them (used for testing).</summary>
public static class AppPaths
{
    public const string DataDirVariable = "FCCSB_DATA_DIR";

    public static string DataDir
    {
        get
        {
            string? over = Environment.GetEnvironmentVariable(DataDirVariable);
            if (!string.IsNullOrWhiteSpace(over)) return over;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FCCServiceBuilder");
        }
    }

    public static string SettingsFile => Path.Combine(DataDir, "settings.json");
    public static string MemoryFile => Path.Combine(DataDir, "song-memory.json");
    public static string LogFile => Path.Combine(DataDir, "log.txt");

    /// <summary>Church Display's own settings file (only ever read).</summary>
    public static string ChurchDisplaySettingsFile =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ChurchDisplayApp", "settings.json");
}
