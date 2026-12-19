using ServiceBuilder.Core.Library;
using ServiceBuilder.Core.Settings;
using ServiceBuilder.Core.Sheet;
using ServiceBuilder.Services;
using ServiceBuilder.ViewModels;

namespace ServiceBuilder.UiTests;

public class PickerAndSettingsTests
{
    private static TestEnv Env() => new(false,
        "Crown him with many Crowns (vs 1).mp4", "Crown him with many Crowns (vs 1,3).mp4", "Crown him with many Crowns (vs 1-4).mp4",
        "Great is thy Faithfulness (vs1.2).mp4", "Take My Life (vs1,3).mp4");

    private static SongPickerViewModel Picker(TestEnv env, string query = "", IReadOnlyList<LibraryEntry>? suggestions = null)
    {
        env.Session.RefreshLibrary();
        return new SongPickerViewModel(env.Session, "Choose", query, suggestions ?? Array.Empty<LibraryEntry>(), null);
    }

    [Fact]
    public void SearchUpdatesAsYouType()
    {
        using var env = Env();
        var p = Picker(env);
        Assert.Empty(p.Candidates);   // no suggestions, nothing typed
        p.SearchText = "faith";
        Assert.Equal("Great is thy Faithfulness (vs1.2).mp4", p.Candidates[0].FileName);
        Assert.Same(p.Candidates[0], p.Selected);
        p.SearchText = "crown";
        Assert.Equal(3, p.Candidates.Count(c => c.FileName.StartsWith("Crown")));
    }

    [Fact]
    public void NoSuggestions_StartsWithASearchForTheSheetTitle()
    {
        using var env = Env();
        var p = Picker(env, "Great Is Thy Faithfulness");
        Assert.StartsWith("Great is thy", p.Candidates[0].FileName);
    }

    [Fact]
    public void NeedsChoiceRows_OpenWithJustTheVersionsOfThatTitle()
    {
        using var env = Env();
        env.Session.RefreshLibrary();
        var result = env.Session.Matcher.Match(new SongLine(SongRole.Praise, "Praise", "Crown Him With Many Crowns", 234));
        // vs 1 / vs 1,3 / vs 1-4: the 2-verse rule picks vs 1,3 by itself; build the list by hand for the "pick a version" case.
        var versions = env.Session.Index.Entries.Where(e => e.NormTitle.StartsWith("crown")).ToList();
        var p = Picker(env, "Crown Him With Many Crowns", versions);
        Assert.Equal(3, p.Candidates.Count);
        Assert.Equal("vs 1,3", p.Candidates.Single(c => c.FileName.Contains("1,3")).VerseText);
        Assert.NotNull(result.Best);
    }

    [Fact]
    public void FavouritesAndRecentTabs_ListWhatWasMarkedAndUsed()
    {
        using var env = Env();
        string take = Path.Combine(env.Lyrics, "Take My Life (vs1,3).mp4");
        var p = Picker(env, "take my life");
        p.SearchText = "";
        p.IsFavourites = true;
        Assert.Empty(p.Candidates);

        p.IsSuggestions = true;
        p.SearchText = "take my life";
        p.Selected = p.Candidates.Single();
        p.ToggleFavoriteCommand.Execute(null);
        Assert.True(env.Memory.IsFavorite(take));
        Assert.Equal("\u2605", p.Candidates[0].Star);

        p.SearchText = "";
        p.IsFavourites = true;
        Assert.Equal("Take My Life (vs1,3).mp4", p.Candidates.Single().FileName);

        // Used on a date: shows in Recent and in the "last used" text.
        env.Memory.Remember(new SongLine(SongRole.Invitation, "Invitation", "Take My Life", 609), take, new DateOnly(2026, 11, 8));
        p.IsRecent = true;
        Assert.Equal("last used Nov 8 (Invitation)", p.Candidates.Single().LastUsedText);

        // Toggling off on the favourites tab removes it from the list.
        p.IsFavourites = true;
        p.ToggleFavoriteCommand.Execute(null);
        Assert.Empty(p.Candidates);
    }

    [Fact]
    public void UseThisFile_ReturnsThePathAndTheRememberFlag()
    {
        using var env = Env();
        var p = Picker(env, "faith");
        bool closed = false;
        p.RequestClose = ok => closed = ok;
        p.Remember = false;
        p.Use();
        Assert.True(closed);
        Assert.Equal(new SongPickResult(p.Candidates[0].FullPath, false), p.Result);
    }

    [Fact]
    public void BrowseAndPreview_GoThroughTheUi()
    {
        using var env = Env();
        var p = Picker(env, "faith");
        string other = Path.Combine(env.Root, "pictures", "x.mp4");
        env.Ui.Files.Enqueue(other);
        bool closed = false;
        p.RequestClose = ok => closed = ok;
        p.BrowseCommand.Execute(null);
        Assert.True(closed);
        Assert.Equal(other, p.Result!.Path);
        Assert.True(p.Result.Remember);

        p.PreviewCommand.Execute(null);
        Assert.Equal(p.Selected!.FullPath, Assert.Single(env.Ui.Opened));
    }

    // ---- settings ----

    [Fact]
    public void SettingsViewModel_RoundTripsFoldersAndSlots()
    {
        using var env = Env();
        var vm = new SettingsViewModel(env.Session, Path.Combine(env.Root, "no-such.json"));
        Assert.Equal(12, vm.Slots.Count);

        vm.IncludeChoirFolder = false;
        vm.IncludeMusicLibraryAudio = true;
        vm.DefaultVolumePercent = 75;
        vm.CallToWorshipFolder = Path.Combine(env.Root, "CTW2");
        vm.SelectedSlot = vm.Slots[3];                 // Praise Song
        vm.MoveSlotUpCommand.Execute(null);
        vm.AddSlotCommand.Execute(null);               // new "New item" after the selected one
        vm.SelectedSlot!.Name = "Offering";
        vm.SelectedSlot.VolumePercent = 30;
        vm.SelectedSlot.SeasonalFile = "x.mp4";
        vm.SelectedSlot.FixedFile = "y.mp4";

        Assert.Null(vm.Validate());
        vm.ApplyTo(env.Settings);

        Assert.False(env.Settings.IncludeChoirFolder);
        Assert.True(env.Settings.IncludeMusicLibraryAudio);
        Assert.Equal(0.75, env.Settings.DefaultVolume, 3);
        Assert.Equal(Path.Combine(env.Root, "CTW2"), env.Settings.CallToWorshipFolder);
        Assert.Equal(13, env.Settings.ServiceTemplate.Count);
        Assert.Equal("Praise Song", env.Settings.ServiceTemplate[2].Name);
        var added = env.Settings.ServiceTemplate.Single(s => s.Name == "Offering");
        Assert.Equal(0.3, added.Volume, 3);
        Assert.Equal(Season.Advent, added.Season);
        Assert.Equal("x.mp4", added.SeasonalFile);
        Assert.Equal(SlotKind.Fixed, added.Kind);
    }

    [Fact]
    public void SettingsViewModel_RemoveAndValidate()
    {
        using var env = Env();
        var vm = new SettingsViewModel(env.Session);
        vm.SelectedSlot = vm.Slots[0];
        vm.RemoveSlotCommand.Execute(null);
        Assert.Equal(11, vm.Slots.Count);
        vm.SelectedSlot!.Name = "  ";
        Assert.NotNull(vm.Validate());
        vm.SelectedSlot.Name = "ok";
        vm.LyricsFolder = "";
        Assert.NotNull(vm.Validate());
    }

    [Fact]
    public void SettingsViewModel_MovingTheSyncFolder_MakesUsualSubfoldersFollow()
    {
        using var env = Env();
        var vm = new SettingsViewModel(env.Session);
        vm.SyncRoot = Path.Combine(env.Root, "moved");
        Assert.Equal(Path.Combine(env.Root, "moved", "Church lyrics"), vm.LyricsFolder);
        Assert.Equal(Path.Combine(env.Root, "moved", "Church Service Order"), vm.ServiceOrderFolder);
    }

    [Fact]
    public void ImportFromChurchDisplay_FillsTheEditorOnly_AndNeverWritesTheSourceFile()
    {
        using var env = Env();
        string cd = Path.Combine(env.Root, "cd-settings.json");
        File.WriteAllText(cd, """
            { "ServiceSlots": [ { "DisplayName": "Doxology", "FilePath": "C:\\music\\MyDoxology.mp4", "IsSticky": true, "DefaultVolume": 0.8 } ] }
            """);
        string before = File.ReadAllText(cd);
        var vm = new SettingsViewModel(env.Session, cd);
        vm.ImportCommand.Execute(null);
        Assert.Equal(@"C:\music\MyDoxology.mp4", vm.Slots.Single(s => s.Name == "Doxology").FixedFile);
        Assert.Contains("MyDoxology.mp4", vm.ToolsMessage);
        Assert.Equal(before, File.ReadAllText(cd));
        // The real settings are not touched until Save.
        Assert.Contains("Doxology.mp4", env.Settings.ServiceTemplate.Single(s => s.Id == "doxology").FixedFile!);
        Assert.DoesNotContain("MyDoxology", env.Settings.ServiceTemplate.Single(s => s.Id == "doxology").FixedFile!);
    }

    [Fact]
    public void ImportFromChurchDisplay_MissingFile_SaysSo()
    {
        using var env = Env();
        var vm = new SettingsViewModel(env.Session, Path.Combine(env.Root, "none.json"));
        vm.ImportCommand.Execute(null);
        Assert.Contains("not found", vm.ToolsMessage);
        Assert.Equal(12, vm.Slots.Count);
    }

    [Fact]
    public void LearnFromOldPlaylists_ReadsDatesFromFileNames_AndSkipsOthers()
    {
        using var env = Env();
        Directory.CreateDirectory(env.OrderFolder);
        string song = Path.Combine(env.Lyrics, "Take My Life (vs1,3).mp4");
        string json = "{\"version\":2,\"items\":[{\"fullPath\":" + System.Text.Json.JsonSerializer.Serialize(song) + ",\"volume\":1}]}";
        File.WriteAllText(Path.Combine(env.OrderFolder, "11082026.cdplaylist"), json);
        File.WriteAllText(Path.Combine(env.OrderFolder, "Christmas Eve.cdplaylist"), json);
        File.WriteAllText(Path.Combine(env.OrderFolder, "13452026.cdplaylist"), json);
        File.WriteAllText(Path.Combine(env.OrderFolder, "11152026.cdplaylist"), "{ not json");

        var vm = new SettingsViewModel(env.Session);
        vm.LearnCommand.Execute(null);
        Assert.StartsWith("Learned from 1 old playlist", vm.ToolsMessage);
        Assert.Contains("3 files were skipped", vm.ToolsMessage);
        Assert.Equal((new DateOnly(2026, 11, 8), (SongRole?)null), env.Memory.LastUsed(song));
        Assert.True(File.Exists(Path.Combine(env.Root, "data", "song-memory.json")));
    }

    [Fact]
    public void OldPlaylists_ReadsRelativePathsAndLegacyLists()
    {
        using var env = Env();
        Directory.CreateDirectory(env.OrderFolder);
        string song = Path.Combine(env.Lyrics, "Take My Life (vs1,3).mp4");
        File.WriteAllText(Path.Combine(env.OrderFolder, "a.cdplaylist"),
            "{\"version\":2,\"items\":[{\"fullPath\":\"Z:\\\\gone\\\\x.mp4\",\"relativePath\":\"..\\\\Church lyrics\\\\Take My Life (vs1,3).mp4\"}]}");
        File.WriteAllText(Path.Combine(env.OrderFolder, "b.cdplaylist"), System.Text.Json.JsonSerializer.Serialize(new[] { song }));
        Assert.Equal(new[] { song }, OldPlaylists.ReadFiles(Path.Combine(env.OrderFolder, "a.cdplaylist")));
        Assert.Equal(new[] { song }, OldPlaylists.ReadFiles(Path.Combine(env.OrderFolder, "b.cdplaylist")));
    }

    // ---- first run ----

    [Fact]
    public void FirstRun_WritesDefaults_AndOffersTheImportOnce()
    {
        string dir = Path.Combine(Path.GetTempPath(), "fccsb-first-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string cd = Path.Combine(dir, "cd.json");
            File.WriteAllText(cd, """{ "ServiceSlots": [ { "DisplayName": "Doxology", "FilePath": "C:\\m\\D.mp4", "IsSticky": true } ] }""");
            string settingsPath = Path.Combine(dir, "data", "settings.json");
            var ui = new FakeUi { ConfirmAnswer = true };

            var s = FirstRun.LoadSettings(settingsPath, cd, ui);
            Assert.True(File.Exists(settingsPath));
            Assert.Equal(@"C:\m\D.mp4", s.ServiceTemplate.Single(t => t.Id == "doxology").FixedFile);
            Assert.Single(ui.Infos);

            // Second start: no question, settings read back.
            var ui2 = new FakeUi { ConfirmAnswer = false };
            var s2 = FirstRun.LoadSettings(settingsPath, cd, ui2);
            Assert.Empty(ui2.Infos);
            Assert.Equal(@"C:\m\D.mp4", s2.ServiceTemplate.Single(t => t.Id == "doxology").FixedFile);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void FirstRun_DecliningTheImport_KeepsDefaults()
    {
        string dir = Path.Combine(Path.GetTempPath(), "fccsb-first-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string cd = Path.Combine(dir, "cd.json");
            File.WriteAllText(cd, """{ "ServiceSlots": [ { "DisplayName": "Doxology", "FilePath": "C:\\m\\D.mp4", "IsSticky": true } ] }""");
            var s = FirstRun.LoadSettings(Path.Combine(dir, "s.json"), cd, new FakeUi { ConfirmAnswer = false });
            Assert.DoesNotContain("D.mp4", s.ServiceTemplate.Single(t => t.Id == "doxology").FixedFile!.Replace("1Doxology.mp4", ""));
            Assert.True(File.Exists(Path.Combine(dir, "s.json")));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void DamagedSettings_StartWithDefaults_AndTellTheOperator()
    {
        string dir = Path.Combine(Path.GetTempPath(), "fccsb-first-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string p = Path.Combine(dir, "settings.json");
            File.WriteAllText(p, "{ broken");
            var ui = new FakeUi();
            var s = FirstRun.LoadSettings(p, Path.Combine(dir, "nocd.json"), ui);
            Assert.Equal(12, s.ServiceTemplate.Count);
            Assert.Single(ui.Infos);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void LibraryFactory_ChoirSwitch()
    {
        using var env = Env();
        TestEnv.Touch(Path.Combine(env.Lyrics, "choir songs", "Amazing Grace.mp4"));
        var s = env.Settings;
        s.IncludeChoirFolder = true;
        Assert.Contains(LibraryFactory.Build(s).Index.Entries, e => e.Folder == LibraryFolderKind.Choir);
        s.IncludeChoirFolder = false;
        Assert.DoesNotContain(LibraryFactory.Build(s).Index.Entries, e => e.Folder == LibraryFolderKind.Choir);
    }
}
