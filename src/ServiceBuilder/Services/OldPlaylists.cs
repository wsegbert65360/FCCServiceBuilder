using System.Globalization;
using System.Text.Json;
using ServiceBuilder.Core.Memory;

namespace ServiceBuilder.Services;

/// <summary>Reads old Church Display playlists to fill the "recently used" history (one time).</summary>
public static class OldPlaylists
{
    /// <summary>Reads the playlists in a folder. The date comes from the file name MMddyyyy; other names are skipped.</summary>
    public static List<(DateOnly Date, IReadOnlyList<string> Files)> Read(string folder, out int skipped)
    {
        skipped = 0;
        var result = new List<(DateOnly, IReadOnlyList<string>)>();
        if (!Directory.Exists(folder)) return result;
        foreach (string file in Directory.EnumerateFiles(folder, "*.cdplaylist").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (!DateTime.TryParseExact(name, "MMddyyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            {
                skipped++;
                continue;
            }
            try { result.Add((DateOnly.FromDateTime(dt), ReadFiles(file))); }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                Log.Error("Could not read old playlist " + file, ex);
                skipped++;
            }
        }
        return result;
    }

    /// <summary>The media paths in one playlist file (version 2 items, or the older plain list of paths).</summary>
    public static List<string> ReadFiles(string playlistPath)
    {
        string dir = Path.GetDirectoryName(Path.GetFullPath(playlistPath)) ?? "";
        using var doc = JsonDocument.Parse(File.ReadAllText(playlistPath));
        var files = new List<string>();
        JsonElement items = doc.RootElement.ValueKind == JsonValueKind.Array
            ? doc.RootElement
            : doc.RootElement.TryGetProperty("items", out var it) ? it : default;
        if (items.ValueKind != JsonValueKind.Array) return files;
        foreach (var el in items.EnumerateArray())
        {
            string? full = null, rel = null;
            if (el.ValueKind == JsonValueKind.String) full = el.GetString();
            else if (el.ValueKind == JsonValueKind.Object)
            {
                if (el.TryGetProperty("fullPath", out var f) && f.ValueKind == JsonValueKind.String) full = f.GetString();
                if (el.TryGetProperty("relativePath", out var r) && r.ValueKind == JsonValueKind.String) rel = r.GetString();
            }
            string? chosen = !string.IsNullOrWhiteSpace(full) && File.Exists(full) ? full
                : !string.IsNullOrWhiteSpace(rel) ? Path.GetFullPath(Path.Combine(dir, rel))
                : full;
            if (!string.IsNullOrWhiteSpace(chosen)) files.Add(chosen);
        }
        return files;
    }

    /// <summary>Seeds the memory's history and saves it. Returns how many playlists were used.</summary>
    public static int Learn(SongMemory memory, string folder, out int skipped)
    {
        var lists = Read(folder, out skipped);
        memory.SeedHistoryFromPlaylists(lists.Select(l => (l.Date, l.Files)));
        memory.Save();
        return lists.Count;
    }
}
