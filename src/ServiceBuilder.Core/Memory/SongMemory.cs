using System.Text.Json;
using System.Text.Json.Serialization;
using ServiceBuilder.Core.Library;
using ServiceBuilder.Core.Settings;
using ServiceBuilder.Core.Sheet;

namespace ServiceBuilder.Core.Memory;

/// <summary>One time a file was used. Role is null for entries seeded from old playlists.</summary>
public sealed class HistoryEntry
{
    [JsonPropertyName("date")] public string Date { get; set; } = "";
    [JsonPropertyName("role")] public string? Role { get; set; }
    [JsonPropertyName("sheetTitle")] public string? SheetTitle { get; set; }
    [JsonPropertyName("file")] public string File { get; set; } = "";
    [JsonPropertyName("savedAt")] public DateTimeOffset SavedAt { get; set; }
}

/// <summary>Remembered song choices, history and favourites (plan §6.3). Stored per computer.</summary>
public sealed class SongMemory : ISongMemoryLookup
{
    private sealed class FileModel
    {
        [JsonPropertyName("version")] public int Version { get; set; } = 1;
        [JsonPropertyName("byHymn")] public Dictionary<string, string> ByHymn { get; set; } = new();
        [JsonPropertyName("byTitle")] public Dictionary<string, string> ByTitle { get; set; } = new();
        [JsonPropertyName("history")] public List<HistoryEntry> History { get; set; } = new();
        [JsonPropertyName("favorites")] public List<string> Favorites { get; set; } = new();
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private FileModel _m = new();
    private readonly Func<string, bool> _exists;

    public string Path { get; }
    public string SyncRoot { get; }

    public SongMemory(string? path = null, string? syncRoot = null, Func<string, bool>? fileExists = null)
    {
        Path = path ?? JsonFileStore.AppDataFile("song-memory.json");
        SyncRoot = syncRoot ?? JsonFileStore.DefaultSyncRoot();
        _exists = fileExists ?? File.Exists;
    }

    /// <summary>Loads a memory file. Missing: empty memory. Damaged: set aside as .corrupt-yyyyMMdd-HHmmss, empty memory.</summary>
    public static SongMemory Load(string? path = null, string? syncRoot = null, Func<string, bool>? fileExists = null)
    {
        var mem = new SongMemory(path, syncRoot, fileExists);
        var text = JsonFileStore.ReadText(mem.Path);
        if (text == null) return mem;
        try
        {
            var model = JsonSerializer.Deserialize<FileModel>(text) ?? throw new JsonException("null");
            model.ByHymn ??= new(); model.ByTitle ??= new(); model.History ??= new(); model.Favorites ??= new();
            mem._m = model;
            mem.WasDamaged = false;
        }
        catch (JsonException)
        {
            JsonFileStore.SetAside(mem.Path);
            mem.WasDamaged = true;
        }
        return mem;
    }

    /// <summary>True when Load found a damaged file and started empty.</summary>
    public bool WasDamaged { get; private set; }

    public void Save() => SafeFile.WriteAllTextAtomic(Path, JsonSerializer.Serialize(_m, Json));

    // ---- path storage ----
    private string ToStored(string full)
    {
        var f = System.IO.Path.GetFullPath(full);
        var root = System.IO.Path.GetFullPath(SyncRoot).TrimEnd('\\', '/') + System.IO.Path.DirectorySeparatorChar;
        return f.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? f.Substring(root.Length) : f;
    }

    private string ToFull(string stored) =>
        System.IO.Path.IsPathRooted(stored) ? stored : System.IO.Path.Combine(SyncRoot, stored);

    private string? ResolveExisting(string? stored)
    {
        if (string.IsNullOrEmpty(stored)) return null;
        var full = ToFull(stored);
        return _exists(full) ? full : null;
    }

    // ---- lookups ----
    public string? FindByHymn(int hymnNumber) =>
        _m.ByHymn.TryGetValue(hymnNumber.ToString(), out var s) ? ResolveExisting(s) : null;

    public string? FindByTitle(string normalizedTitle) =>
        _m.ByTitle.TryGetValue(normalizedTitle, out var s) ? ResolveExisting(s) : null;

    // ---- changes ----
    public void Remember(SongLine song, string filePath, DateOnly serviceDate)
    {
        var stored = ToStored(filePath);
        if (song.HymnNumber is int n) _m.ByHymn[n.ToString()] = stored;
        var key = TitleNormalizer.NormalizeSheetTitle(song.Title);
        if (key.Length > 0) _m.ByTitle[key] = stored;

        var date = serviceDate.ToString("yyyy-MM-dd");
        _m.History.RemoveAll(h => h.Date == date && h.Role == song.Role.ToString()
            && string.Equals(h.File, stored, StringComparison.OrdinalIgnoreCase));
        _m.History.Add(new HistoryEntry
        {
            Date = date, Role = song.Role.ToString(), SheetTitle = song.DisplayText,
            File = stored, SavedAt = DateTimeOffset.Now,
        });
    }

    public void ForgetTitle(string normalizedTitle) => _m.ByTitle.Remove(normalizedTitle);
    public void ForgetHymn(int hymnNumber) => _m.ByHymn.Remove(hymnNumber.ToString());

    // ---- favourites ----
    public IReadOnlyList<string> Favorites =>
        _m.Favorites.Select(ResolveExisting).Where(p => p != null).Select(p => p!).ToList();

    public bool IsFavorite(string filePath) => FavoriteIndex(filePath) >= 0;

    public void AddFavorite(string filePath)
    {
        if (!IsFavorite(filePath)) _m.Favorites.Add(ToStored(filePath));
    }

    public void RemoveFavorite(string filePath)
    {
        int i = FavoriteIndex(filePath);
        if (i >= 0) _m.Favorites.RemoveAt(i);
    }

    private int FavoriteIndex(string filePath)
    {
        var stored = ToStored(filePath);
        return _m.Favorites.FindIndex(f => string.Equals(f, stored, StringComparison.OrdinalIgnoreCase));
    }

    // ---- history ----
    private IEnumerable<HistoryEntry> Newest() =>
        _m.History.OrderByDescending(h => h.Date, StringComparer.Ordinal).ThenByDescending(h => h.SavedAt);

    /// <summary>Distinct existing files, newest use first.</summary>
    public IReadOnlyList<string> Recent(int max)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var h in Newest())
        {
            if (result.Count >= max) break;
            var full = ResolveExisting(h.File);
            if (full != null && seen.Add(full)) result.Add(full);
        }
        return result;
    }

    /// <summary>When a file was last used, for hints like "last used Nov 8 (Praise)". Role is null for seeded history.</summary>
    public (DateOnly Date, SongRole? Role)? LastUsed(string filePath)
    {
        var stored = ToStored(filePath);
        foreach (var h in Newest())
        {
            if (!string.Equals(h.File, stored, StringComparison.OrdinalIgnoreCase)) continue;
            if (!DateOnly.TryParseExact(h.Date, "yyyy-MM-dd", out var d)) continue;
            SongRole? role = Enum.TryParse<SongRole>(h.Role, out var r) ? r : null;
            return (d, role);
        }
        return null;
    }

    /// <summary>One-time seeding from old playlists: adds history only (no byTitle). Skips dates/files already present.</summary>
    public void SeedHistoryFromPlaylists(IEnumerable<(DateOnly date, IReadOnlyList<string> files)> playlists)
    {
        foreach (var (date, files) in playlists)
        {
            var d = date.ToString("yyyy-MM-dd");
            foreach (var file in files)
            {
                var stored = ToStored(file);
                if (_m.History.Any(h => h.Date == d && string.Equals(h.File, stored, StringComparison.OrdinalIgnoreCase)))
                    continue;
                _m.History.Add(new HistoryEntry { Date = d, File = stored, SavedAt = DateTimeOffset.Now });
            }
        }
    }

    public int HistoryCount => _m.History.Count;
}
