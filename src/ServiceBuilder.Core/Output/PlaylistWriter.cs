using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ServiceBuilder.Core.Output;

/// <summary>Writes Church Display <c>.cdplaylist</c> files (version 2) that its loader accepts.</summary>
public static class PlaylistWriter
{
    private const int FormatVersion = 2;

    // Same options as Church Display's PlaylistManager, so the output is byte-for-byte the same style.
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    // Keep in step with ChurchDisplayApp\Models\MediaConstants.cs (the contract tests check this).
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".gif",
        ".mp4", ".mov", ".wmv", ".mkv",
        ".mp3", ".wav", ".flac", ".wma", ".m4a",
    };

    /// <summary>Writes the playlist atomically, keeping any previous file as <c>.bak</c>.</summary>
    public static void Write(string playlistPath, IEnumerable<PlaylistEntry> entries)
    {
        var json = Serialize(playlistPath, entries);
        SafeFile.WriteAllTextAtomic(playlistPath, json);
    }

    /// <summary>Builds the playlist JSON. Relative paths are computed against the playlist's folder.</summary>
    public static string Serialize(string playlistPath, IEnumerable<PlaylistEntry> entries)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(playlistPath);
        ArgumentNullException.ThrowIfNull(entries);

        var baseDirectory = Path.GetDirectoryName(Path.GetFullPath(playlistPath));

        var items = new List<ItemData>();
        foreach (var entry in entries)
        {
            ArgumentNullException.ThrowIfNull(entry);
            if (string.IsNullOrWhiteSpace(entry.FullPath) || !Path.IsPathFullyQualified(entry.FullPath))
                throw new ArgumentException($"Playlist paths must be absolute: '{entry.FullPath}'.", nameof(entries));
            if (!IsSupportedMedia(entry.FullPath))
                throw new ArgumentException(
                    $"Church Display cannot play this file type: '{entry.FullPath}'.", nameof(entries));

            items.Add(new ItemData
            {
                FullPath = entry.FullPath,
                RelativePath = GetRelativePath(baseDirectory, entry.FullPath),
                Volume = ClampVolume(entry.Volume),
            });
        }

        return JsonSerializer.Serialize(new PlaylistData { Version = FormatVersion, Items = items }, JsonOptions);
    }

    /// <summary>The church's naming: <c>MMddyyyy.cdplaylist</c>, e.g. 01032027.cdplaylist.</summary>
    public static string FileNameFor(DateOnly date) =>
        date.ToString("MMddyyyy", CultureInfo.InvariantCulture) + ".cdplaylist";

    /// <summary>True when Church Display can play the file (by extension).</summary>
    public static bool IsSupportedMedia(string path) =>
        !string.IsNullOrEmpty(path) && SupportedExtensions.Contains(Path.GetExtension(path));

    private static double ClampVolume(double volume) =>
        double.IsFinite(volume) ? Math.Clamp(volume, 0.0, 1.0) : 1.0;

    private static string? GetRelativePath(string? baseDirectory, string fullPath)
    {
        if (string.IsNullOrEmpty(baseDirectory))
            return null;
        try
        {
            var relative = Path.GetRelativePath(baseDirectory, fullPath);
            // Different drive: no relative path exists.
            return Path.IsPathRooted(relative) ? null : relative;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private sealed class PlaylistData
    {
        [JsonPropertyName("version")]
        public int Version { get; set; }

        [JsonPropertyName("items")]
        public List<ItemData> Items { get; set; } = new();
    }

    private sealed class ItemData
    {
        [JsonPropertyName("fullPath")]
        public string FullPath { get; set; } = string.Empty;

        [JsonPropertyName("relativePath")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? RelativePath { get; set; }

        [JsonPropertyName("volume")]
        public double Volume { get; set; }
    }
}
