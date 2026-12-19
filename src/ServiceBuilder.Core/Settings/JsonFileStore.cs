namespace ServiceBuilder.Core.Settings;

/// <summary>Shared handling of a damaged JSON file: set it aside and start fresh.</summary>
internal static class JsonFileStore
{
    /// <summary>Returns the file's text, or null when missing. Does not touch the file.</summary>
    public static string? ReadText(string path)
    {
        try { return File.Exists(path) ? File.ReadAllText(path) : null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    /// <summary>Renames a damaged file to path.corrupt-yyyyMMdd-HHmmss (never throws).</summary>
    public static void SetAside(string path)
    {
        try
        {
            var target = path + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            for (int i = 2; File.Exists(target); i++)
                target = path + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + i;
            File.Move(path, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public static string AppDataFile(string name) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FCCServiceBuilder", name);

    public static string DefaultSyncRoot() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "FCC Sync Folder");
}
