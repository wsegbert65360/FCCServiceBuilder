using Xunit;
using ServiceBuilder.Core.Settings;
using ServiceBuilder.Core.Sheet;

namespace ServiceBuilder.Tests;

public class BuilderSettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbset-" + Guid.NewGuid().ToString("N"));
    public BuilderSettingsTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    [Fact]
    public void Default_template_has_12_rows_in_order()
    {
        var s = BuilderSettings.CreateDefault(@"C:\Sync");
        Assert.Equal(new[]
        {
            "Pre-service music", "Song for Beginning of Church", "Call to Worship", "Praise Song", "Lord's Prayer",
            "Gloria Patri", "Prayer Song", "Children's Sermon Song", "Communion Song", "Doxology", "Invitation Song", "Ending Song",
        }, s.ServiceTemplate.Select(t => t.Name));

        var pre = s.ServiceTemplate[0];
        Assert.Equal(SlotKind.Fixed, pre.Kind);
        Assert.Equal(0.56, pre.Volume);
        Assert.EndsWith("2 hours of Christian Music.mp4", pre.FixedFile);
        Assert.EndsWith("45 min of Christmas Songs.mp4", pre.SeasonalFile);
        Assert.Equal(Season.Advent, pre.Season);
        Assert.Equal(SlotKind.ManualPick, s.ServiceTemplate[1].Kind);
        Assert.True(s.ServiceTemplate[1].Optional);
        Assert.Equal(SlotKind.CallToWorship, s.ServiceTemplate[2].Kind);
        Assert.Equal(SongRole.Praise, s.ServiceTemplate[3].Role);
        Assert.EndsWith(@"pictures\Lord's Prayer.png", s.ServiceTemplate[4].FixedFile);
        Assert.Equal(0.5, s.ServiceTemplate[7].Volume);
        var end = s.ServiceTemplate[11];
        Assert.Equal(SlotKind.FromSheet, end.Kind);
        Assert.Equal(SongRole.Closing, end.Role);
        Assert.NotNull(end.FixedFile);
    }

    [Fact]
    public void Default_folders_follow_sync_root()
    {
        var s = new BuilderSettings { SyncRoot = @"D:\Sync" };
        Assert.Equal(@"D:\Sync\Church lyrics", s.LyricsFolder);
        Assert.Equal(@"D:\Sync\Call to Worship", s.CallToWorshipFolder);
        Assert.Equal(@"D:\Sync\Church Service Order", s.ServiceOrderFolder);
        Assert.Equal(@"D:\Sync\Music for beginning of church", s.BeginningMusicFolder);
        Assert.True(s.IncludeChoirFolder);
        Assert.False(s.IncludeMusicLibraryAudio);
        Assert.Equal(1.0, s.DefaultVolume);
    }

    [Fact]
    public void Save_and_load_round_trip()
    {
        var path = Path.Combine(_dir, "settings.json");
        var s = BuilderSettings.Load(path);
        s.SyncRoot = @"E:\Sync";
        s.ServiceOrderFolder = @"E:\Orders";
        s.LastSheetFolder = @"E:\Sheets";
        s.ServiceTemplate[0].Volume = 0.3;
        s.Save();
        var t = BuilderSettings.Load(path);
        Assert.Equal(@"E:\Sync", t.SyncRoot);
        Assert.Equal(@"E:\Orders", t.ServiceOrderFolder);
        Assert.Equal(@"E:\Sync\Church lyrics", t.LyricsFolder);
        Assert.Equal(@"E:\Sheets", t.LastSheetFolder);
        Assert.Equal(12, t.ServiceTemplate.Count);
        Assert.Equal(0.3, t.ServiceTemplate[0].Volume);
        Assert.Equal(Season.Advent, t.ServiceTemplate[0].Season);
    }

    [Fact]
    public void Damaged_settings_are_set_aside_and_defaults_used()
    {
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "garbage{");
        var s = BuilderSettings.Load(path);
        Assert.True(s.WasDamaged);
        Assert.Equal(12, s.ServiceTemplate.Count);
        Assert.Single(Directory.GetFiles(_dir, "settings.json.corrupt-*"));
    }

    [Fact]
    public void Import_reads_real_Church_Display_settings_when_present()
    {
        var real = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ChurchDisplayApp", "settings.json");
        if (!File.Exists(real)) return; // not on this machine
        var before = File.ReadAllBytes(real);

        var (s, notes) = BuilderSettings.ImportSlotsFromChurchDisplay(real);

        Assert.Equal(before, File.ReadAllBytes(real)); // read only
        Assert.NotEmpty(notes);
        string F(string id) => s.ServiceTemplate.First(t => t.Id == id).FixedFile!;
        Assert.EndsWith("Lord's Prayer.png", F("lords-prayer"));
        Assert.EndsWith("1Gloria Patri.mp4", F("gloria-patri"));
        Assert.EndsWith("1Doxology.mp4", F("doxology"));
        Assert.Contains("Scooby", F("childrens-sermon"));
        Assert.Contains("Give Thanks", F("ending"));
        // pre-service keeps the usual file and the Advent switch
        Assert.EndsWith("2 hours of Christian Music.mp4", s.ServiceTemplate[0].FixedFile);
    }

    [Fact]
    public void Import_from_synthetic_file_maps_sticky_slots_and_volume()
    {
        var path = Path.Combine(_dir, "cd.json");
        File.WriteAllText(path, """
        { "ServiceSlots": [
          { "DisplayName": "Doxology", "FilePath": "Z:\\x\\1Doxology.mp4", "IsSticky": true, "DefaultVolume": 0.7 },
          { "DisplayName": "Gloria Patri", "FilePath": "Z:\\x\\g.mp4", "IsSticky": false, "DefaultVolume": -1 },
          { "DisplayName": "Praise Song", "FilePath": null, "IsSticky": false, "DefaultVolume": -1 } ] }
        """);
        var (s, notes) = BuilderSettings.ImportSlotsFromChurchDisplay(path);
        var dox = s.ServiceTemplate.First(t => t.Id == "doxology");
        Assert.Equal(@"Z:\x\1Doxology.mp4", dox.FixedFile);
        Assert.Equal(0.7, dox.Volume);
        Assert.EndsWith("1Gloria Patri.mp4", s.ServiceTemplate.First(t => t.Id == "gloria-patri").FixedFile);
        Assert.NotEmpty(notes);
    }

    [Fact]
    public void Import_of_missing_file_gives_defaults_and_a_note()
    {
        var (s, notes) = BuilderSettings.ImportSlotsFromChurchDisplay(Path.Combine(_dir, "nope.json"));
        Assert.Equal(12, s.ServiceTemplate.Count);
        Assert.Single(notes);
    }
}
