using System.Text.Json;
using System.Text.Json.Serialization;
using ServiceBuilder.Core.Sheet;

namespace ServiceBuilder.Core.Settings;

public enum SlotKind { Fixed, FromSheet, CallToWorship, ManualPick }

public enum Season { Advent }

/// <summary>One row of the service template.</summary>
public sealed class TemplateSlot
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public SlotKind Kind { get; set; }
    public SongRole? Role { get; set; }
    /// <summary>The file for Fixed rows, or the fallback for FromSheet rows (absolute, or relative to SyncRoot).</summary>
    public string? FixedFile { get; set; }
    /// <summary>Replaces FixedFile from the first Sunday of Advent through Dec 25 (D6).</summary>
    public string? SeasonalFile { get; set; }
    public Season? Season { get; set; }
    /// <summary>Start folder for ManualPick rows.</summary>
    public string? PickFolder { get; set; }
    public bool Optional { get; set; }
    /// <summary>0..1</summary>
    public double Volume { get; set; } = 1.0;
}

/// <summary>Folders, volumes and the service template. JSON in %APPDATA%\FCCServiceBuilder\settings.json.</summary>
public sealed class BuilderSettings
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private string _syncRoot = JsonFileStore.DefaultSyncRoot();
    private string? _lyrics, _ctw, _order, _beginning;

    [JsonIgnore] public string Path { get; private set; } = JsonFileStore.AppDataFile("settings.json");
    [JsonIgnore] public bool WasDamaged { get; private set; }

    public string SyncRoot { get => _syncRoot; set => _syncRoot = value; }

    // A folder equal to its default is stored as null so it follows SyncRoot.
    public string LyricsFolder { get => _lyrics ?? Sub("Church lyrics"); set => _lyrics = Norm(value, "Church lyrics"); }
    public string CallToWorshipFolder { get => _ctw ?? Sub("Call to Worship"); set => _ctw = Norm(value, "Call to Worship"); }
    public string ServiceOrderFolder { get => _order ?? Sub("Church Service Order"); set => _order = Norm(value, "Church Service Order"); }
    public string BeginningMusicFolder { get => _beginning ?? Sub("Music for beginning of church"); set => _beginning = Norm(value, "Music for beginning of church"); }

    public bool IncludeChoirFolder { get; set; } = true;
    public bool IncludeMusicLibraryAudio { get; set; } = false;
    public double DefaultVolume { get; set; } = 1.0;
    public string? LastSheetFolder { get; set; }
    public List<TemplateSlot> ServiceTemplate { get; set; }

    public BuilderSettings()
    {
        ServiceTemplate = CreateDefaultTemplate(_syncRoot);
    }

    private string Sub(string name) => System.IO.Path.Combine(_syncRoot, name);

    private string? Norm(string? value, string defaultName)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return string.Equals(value.TrimEnd('\\', '/'), Sub(defaultName), StringComparison.OrdinalIgnoreCase) ? null : value;
    }

    /// <summary>Makes a path from the template absolute (relative paths are under SyncRoot).</summary>
    public string ResolvePath(string path) =>
        System.IO.Path.IsPathRooted(path) ? path : System.IO.Path.Combine(SyncRoot, path);

    public static BuilderSettings CreateDefault(string? syncRoot = null)
    {
        var s = new BuilderSettings();
        if (syncRoot != null) { s.SyncRoot = syncRoot; s.ServiceTemplate = CreateDefaultTemplate(syncRoot); }
        return s;
    }

    /// <summary>The 12 rows of PLAN.md section 7.</summary>
    public static List<TemplateSlot> CreateDefaultTemplate(string syncRoot)
    {
        string P(params string[] parts) => System.IO.Path.Combine(new[] { syncRoot }.Concat(parts).ToArray());
        return new List<TemplateSlot>
        {
            new() { Id = "pre-service", Name = "Pre-service music", Kind = SlotKind.Fixed, Volume = 0.56,
                    FixedFile = P("Church lyrics", "2 hours of Christian Music.mp4"),
                    SeasonalFile = P("Church lyrics", "45 min of Christmas Songs.mp4"), Season = Season.Advent },
            new() { Id = "beginning", Name = "Song for Beginning of Church", Kind = SlotKind.ManualPick, Optional = true,
                    PickFolder = P("Music for beginning of church") },
            new() { Id = "ctw", Name = "Call to Worship", Kind = SlotKind.CallToWorship },
            new() { Id = "praise", Name = "Praise Song", Kind = SlotKind.FromSheet, Role = SongRole.Praise },
            new() { Id = "lords-prayer", Name = "Lord's Prayer", Kind = SlotKind.Fixed, FixedFile = P("pictures", "Lord's Prayer.png") },
            new() { Id = "gloria-patri", Name = "Gloria Patri", Kind = SlotKind.Fixed, FixedFile = P("Church lyrics", "1Gloria Patri.mp4") },
            new() { Id = "prayer", Name = "Prayer Song", Kind = SlotKind.FromSheet, Role = SongRole.Prayer },
            new() { Id = "childrens-sermon", Name = "Children's Sermon Song", Kind = SlotKind.Fixed, Volume = 0.5,
                    FixedFile = P("Church lyrics", "1Scooby (for childrens sermon).mp4") },
            new() { Id = "communion", Name = "Communion Song", Kind = SlotKind.FromSheet, Role = SongRole.Communion },
            new() { Id = "doxology", Name = "Doxology", Kind = SlotKind.Fixed, FixedFile = P("Church lyrics", "1Doxology.mp4") },
            new() { Id = "invitation", Name = "Invitation Song", Kind = SlotKind.FromSheet, Role = SongRole.Invitation },
            new() { Id = "ending", Name = "Ending Song", Kind = SlotKind.FromSheet, Role = SongRole.Closing,
                    FixedFile = P("Church lyrics", "1Give Thanks with a grateful heart (for end of church).mp4") },
        };
    }

    // ---- load / save ----

    /// <summary>Loads settings. Missing: defaults. Damaged: set aside as .corrupt-yyyyMMdd-HHmmss, defaults.</summary>
    public static BuilderSettings Load(string? path = null)
    {
        path ??= JsonFileStore.AppDataFile("settings.json");
        var text = JsonFileStore.ReadText(path);
        BuilderSettings? s = null;
        bool damaged = false;
        if (text != null)
        {
            try
            {
                s = JsonSerializer.Deserialize<BuilderSettings>(text, Json);
                if (s == null || s.ServiceTemplate == null) throw new JsonException("empty");
            }
            catch (JsonException)
            {
                JsonFileStore.SetAside(path);
                s = null; damaged = true;
            }
        }
        s ??= new BuilderSettings();
        s.Path = path;
        s.WasDamaged = damaged;
        return s;
    }

    public void Save() => SafeFile.WriteAllTextAtomic(Path, JsonSerializer.Serialize(this, Json));

    // ---- import from Church Display (read only) ----

    private static string Key(string? s) =>
        new string((s ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    // Church Display slot name (letters only, lower case) -> template slot id.
    private static readonly Dictionary<string, string> NameToId = new()
    {
        ["2hoursofmusic"] = "pre-service",
        ["preservicemusic"] = "pre-service",
        ["lordsprayer"] = "lords-prayer",
        ["gloriapatri"] = "gloria-patri",
        ["childrenssermonsong"] = "childrens-sermon",
        ["childrensermansong"] = "childrens-sermon",
        ["childrensserman"] = "childrens-sermon",
        ["doxology"] = "doxology",
        ["endingsong"] = "ending",
    };

    /// <summary>
    /// Reads Church Display's settings.json (never writes it) and fills the Fixed rows of a default template
    /// from its sticky slots with files. Returns the settings (default, with those rows filled) and notes about what happened.
    /// </summary>
    public static (BuilderSettings Settings, List<string> Notes) ImportSlotsFromChurchDisplay(string churchDisplaySettingsJsonPath)
    {
        var result = new BuilderSettings();
        var notes = new List<string>();
        string? text = JsonFileStore.ReadText(churchDisplaySettingsJsonPath);
        if (text == null) { notes.Add("Church Display settings file not found: " + churchDisplaySettingsJsonPath); return (result, notes); }

        try
        {
            using var doc = JsonDocument.Parse(text);
            if (!doc.RootElement.TryGetProperty("ServiceSlots", out var slots) || slots.ValueKind != JsonValueKind.Array)
            { notes.Add("No ServiceSlots found in Church Display settings."); return (result, notes); }

            foreach (var el in slots.EnumerateArray())
            {
                string name = el.TryGetProperty("DisplayName", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString()! : "";
                string? file = el.TryGetProperty("FilePath", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() : null;
                bool sticky = el.TryGetProperty("IsSticky", out var st) && st.ValueKind == JsonValueKind.True;
                double vol = el.TryGetProperty("DefaultVolume", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : -1;

                if (!NameToId.TryGetValue(Key(name), out var id)) continue;
                var row = result.ServiceTemplate.First(t => t.Id == id);

                if (!sticky || string.IsNullOrWhiteSpace(file))
                { notes.Add($"'{name}': not remembered in Church Display, kept the default."); continue; }

                bool isSeasonalFile = row.SeasonalFile != null &&
                    string.Equals(System.IO.Path.GetFileName(file), System.IO.Path.GetFileName(row.SeasonalFile), StringComparison.OrdinalIgnoreCase);
                if (isSeasonalFile)
                    notes.Add($"'{name}': Church Display holds the Christmas file; kept the usual file and the Advent switch.");
                else
                {
                    row.FixedFile = file;
                    notes.Add($"'{name}': using {System.IO.Path.GetFileName(file)}.");
                }
                if (vol >= 0 && vol <= 1) row.Volume = vol;
            }
        }
        catch (JsonException ex)
        {
            notes.Add("Church Display settings could not be read: " + ex.Message);
        }
        return (result, notes);
    }
}
