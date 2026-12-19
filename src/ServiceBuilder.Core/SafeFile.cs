namespace ServiceBuilder.Core;

/// <summary>Writes files so a crash mid-write never leaves a half-written file (same approach as Church Display).</summary>
public static class SafeFile
{
    /// <summary>Writes to path.tmp, then swaps it in. An existing file is kept as path.bak.</summary>
    public static void WriteAllTextAtomic(string path, string contents)
    {
        WriteAtomic(path, stream =>
        {
            using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false), leaveOpen: true);
            writer.Write(contents);
        });
    }

    /// <summary>Writes bytes through a callback to path.tmp, then swaps it in. An existing file is kept as path.bak.</summary>
    public static void WriteAtomic(string path, Action<Stream> write)
    {
        var full = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var tempPath = full + ".tmp";
        using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            write(stream);
            stream.Flush(flushToDisk: true);
        }

        try
        {
            if (File.Exists(full))
                File.Replace(tempPath, full, full + ".bak");
            else
                File.Move(tempPath, full);
        }
        catch (Exception ex) when (ex is IOException or PlatformNotSupportedException or UnauthorizedAccessException)
        {
            // Some drives (FAT/exFAT, some network shares) cannot replace atomically.
            File.Copy(tempPath, full, overwrite: true);
            File.Delete(tempPath);
        }
    }
}
