using System.Diagnostics;

namespace ServiceBuilder.Services;

public static class Shell
{
    /// <summary>Opens a file or folder with whatever Windows uses for it (the default player, Church Display, Explorer).</summary>
    public static void Open(string path)
    {
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
