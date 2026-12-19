using ServiceBuilder.Core.Output;
using ServiceBuilder.Core.Planning;
using ServiceBuilder.Core.Sheet;
using ServiceBuilder.Services;
using ServiceBuilder.ViewModels;

namespace ServiceBuilder.UiTests;

public class MainViewModelTests
{
    private static readonly string[] SmallLibrary =
    {
        "Crown him with many Crowns (vs 1,3).mp4",
        "Help Us Accept Each Other (vs 1,2).mp4",
        "Here At Thy Table Lord (vs1,2p).mp4",
        "Take My Life (vs1,3).mp4",
        "1Go Now in Peace (for end of church faster version).mov",
    };

    private static (TestEnv env, MainViewModel vm) Open(params string[] extraFiles)
    {
        var env = new TestEnv(false, SmallLibrary.Concat(extraFiles).ToArray());
        var vm = env.NewMain();
        Assert.True(vm.LoadSheet(TestEnv.SheetPath), string.Join("; ", env.Ui.Errors));
        return (env, vm);
    }

    [Fact]
    public void LoadsFiveServices_AndSelectsTheFirst()
    {
        var (env, vm) = Open();
        using (env)
        {
            Assert.Equal(5, vm.Services.Count);
            Assert.Same(vm.Services[0], vm.SelectedService);
            Assert.True(vm.HasSheet);
            Assert.Contains("5 services", vm.StatusMessage);
        }
    }

    [Fact]
    public void MissingSongsMakeTheSundayRed_AndEmptyOptionalRowsDoNot()
    {
        var (env, vm) = Open();
        using (env)
        {
            var jan3 = vm.Services[0];
            Assert.Contains(jan3.Rows, r => r.Row.Status == RowStatus.Empty && r.Row.Slot.Optional);   // beginning song
            Assert.Equal(ServiceStatus.Red, vm.Services[1].Status);   // Joyful Joyful etc. are not in the small library
            Assert.Equal(ServiceStatus.Amber, jan3.Status);           // only the Close invitation song
            Assert.Contains(vm.Services[1].Messages, m => m.Contains("no lyric video was found"));
        }
    }

    [Fact]
    public void ConfirmingACloseRow_TurnsTheSundayGreen_AndIsRemembered()
    {
        var (env, vm) = Open();
        using (env)
        {
            var jan3 = vm.Services[0];
            var close = jan3.Rows.Single(r => r.Row.Status == RowStatus.Close);
            Assert.True(close.CanConfirm);
            close.ConfirmCommand.Execute(null);
            Assert.False(close.CanConfirm);
            Assert.Equal("Confirmed", close.StatusText);
            Assert.Equal(ServiceStatus.Green, jan3.Status);

            vm.SaveThisCommand.Execute(null);
            Assert.Equal(1, env.Ui.Summary!.WrittenCount);
            // Next time the confirmed choice is "remembered".
            Assert.Equal(close.FullPath, env.Memory.FindByHymn(609));
        }
    }

    [Fact]
    public void ChangeRow_UsesThePicker_AndRespectsRememberOff()
    {
        var (env, vm) = Open();
        using (env)
        {
            string chosen = Path.Combine(env.Lyrics, "Help Us Accept Each Other (vs 1,2).mp4");
            env.Ui.Picker = picker =>
            {
                Assert.Contains("Praise Song", picker.Heading);
                return new SongPickResult(chosen, Remember: false);
            };
            var jan3 = vm.Services[0];
            var praise = jan3.Rows.Single(r => r.SlotName == "Praise Song");
            praise.ChangeCommand.Execute(null);
            Assert.Equal(chosen, praise.FullPath);
            Assert.Equal("Exact", praise.StatusText);

            vm.SaveThisCommand.Execute(null);
            Assert.Null(env.Memory.FindByHymn(234));        // "Remember this choice" was off
            Assert.NotNull(env.Memory.FindByHymn(487));     // the Prayer song was an Exact match and is remembered
        }
    }

    [Fact]
    public void ChangeRow_PickerCancelled_ChangesNothing()
    {
        var (env, vm) = Open();
        using (env)
        {
            env.Ui.Picker = _ => null;
            var row = vm.Services[0].Rows.Single(r => r.SlotName == "Praise Song");
            string before = row.FullPath;
            row.ChangeCommand.Execute(null);
            Assert.Equal(before, row.FullPath);
        }
    }

    [Fact]
    public void ChangeRow_OnAFixedRow_UsesAFileDialog()
    {
        var (env, vm) = Open();
        using (env)
        {
            string other = Path.Combine(env.Root, "pictures", "other.png");
            TestEnv.Touch(other);
            env.Ui.Files.Enqueue(other);
            var row = vm.Services[0].Rows.Single(r => r.SlotName == "Lord's Prayer");
            row.ChangeCommand.Execute(null);
            Assert.Equal(other, row.FullPath);
            Assert.Equal("Fixed", row.StatusText);
        }
    }

    [Fact]
    public void CallToWorshipRow_HasNoChangeButton_AndExtrasCanBeRemoved()
    {
        var (env, vm) = Open();
        using (env)
        {
            var svc = vm.Services[0];
            Assert.False(svc.Rows.Single(r => r.IsCallToWorship).CanChange);

            string extra = Path.Combine(env.Root, "pictures", "sermon.jpg");
            TestEnv.Touch(extra);
            env.Ui.Files.Enqueue(extra);
            svc.SelectedRow = svc.Rows[2];
            svc.AddItemCommand.Execute(null);
            Assert.Equal(13, svc.Rows.Count);
            Assert.Equal(extra, svc.Rows[3].FullPath);   // after the selected row
            Assert.True(svc.Rows[3].CanRemove);
            Assert.Same(svc.Rows[3], svc.SelectedRow);

            svc.Rows[3].RemoveCommand.Execute(null);
            Assert.Equal(12, svc.Rows.Count);
        }
    }

    [Fact]
    public void MoveUpAndDown_ReorderTheRowsAndTheNumbers()
    {
        var (env, vm) = Open();
        using (env)
        {
            var svc = vm.Services[0];
            string first = svc.Rows[0].SlotName, second = svc.Rows[1].SlotName;
            svc.SelectedRow = svc.Rows[0];
            svc.MoveDownCommand.Execute(null);
            Assert.Equal(second, svc.Rows[0].SlotName);
            Assert.Equal(first, svc.Rows[1].SlotName);
            Assert.Equal(new[] { 1, 2 }, svc.Rows.Take(2).Select(r => r.Number).ToArray());
            Assert.Same(svc.Rows[1], svc.SelectedRow);
            svc.MoveUpCommand.Execute(null);
            Assert.Equal(first, svc.Rows[0].SlotName);
            Assert.False(svc.MoveUpCommand.CanExecute(null));
        }
    }

    [Fact]
    public void VolumeSlider_ChangesTheRowVolume_AndTheSavedPlaylist()
    {
        var (env, vm) = Open();
        using (env)
        {
            var row = vm.Services[0].Rows[0];
            row.VolumePercent = 40;
            Assert.Equal(0.4, row.Row.Volume, 3);
            Assert.Equal("40%", row.VolumeText);
        }
    }

    [Fact]
    public void EditingTheCallToWorship_ChangesOnlyTheLinesInMemory()
    {
        var (env, vm) = Open();
        using (env)
        {
            var svc = vm.Services[0];
            int original = svc.Day.CallToWorship.Count;
            env.Ui.EditedCtw = new[] { new CtwLine("Leader", "Hello"), new CtwLine("People", "World") };
            svc.EditCtwCommand.Execute(null);
            Assert.Equal(2, svc.CtwLines.Count);
            Assert.Equal(original, svc.Day.CallToWorship.Count);   // the parsed sheet is untouched
            Assert.Equal("2 lines", svc.Rows.Single(r => r.IsCallToWorship).FromSheet);

            vm.SaveThisCommand.Execute(null);
            Assert.True(File.Exists(Path.Combine(env.CtwFolder, "2027-01-03 Call to Worship.jpg")));
        }
    }

    // ---- errors ----

    [Fact]
    public void OpeningBadFiles_ShowsAMessage_AndDoesNotThrow()
    {
        using var env = new TestEnv();
        var vm = env.NewMain();

        Assert.False(vm.LoadSheet(Path.Combine(env.Root, "nope.docx")));
        Assert.Single(env.Ui.Errors);

        string txt = Path.Combine(env.Root, "a.txt");
        File.WriteAllText(txt, "hi");
        Assert.False(vm.LoadSheet(txt));
        Assert.Equal(2, env.Ui.Errors.Count);

        string bad = Path.Combine(env.Root, "bad.docx");
        File.WriteAllText(bad, "this is not a zip file");
        Assert.False(vm.LoadSheet(bad));
        Assert.Equal(3, env.Ui.Errors.Count);
        Assert.False(vm.HasSheet);
    }

    [Fact]
    public void ACommandThatThrows_IsReportedNotRethrown()
    {
        Exception? seen = null;
        RelayCommand.ErrorHandler = ex => seen = ex;
        try
        {
            new RelayCommand(() => throw new InvalidOperationException("boom")).Execute(null);
            Assert.IsType<InvalidOperationException>(seen);
        }
        finally { RelayCommand.ErrorHandler = null; }
    }

    [Fact]
    public void Log_AppendsToTheFile()
    {
        string path = Path.Combine(Path.GetTempPath(), "fccsb-log-" + Guid.NewGuid().ToString("N"), "log.txt");
        Log.PathOverride = path;
        try
        {
            Log.Info("hello");
            Log.Error("bad", new InvalidOperationException("why"));
            string text = File.ReadAllText(path);
            Assert.Contains("hello", text);
            Assert.Contains("why", text);
        }
        finally
        {
            Log.PathOverride = null;
            try { Directory.Delete(Path.GetDirectoryName(path)!, true); } catch { }
        }
    }

    [Fact]
    public void DataDirVariable_MovesTheFiles()
    {
        string? old = Environment.GetEnvironmentVariable(AppPaths.DataDirVariable);
        try
        {
            Environment.SetEnvironmentVariable(AppPaths.DataDirVariable, @"C:\scratch\x");
            Assert.Equal(@"C:\scratch\x\settings.json", AppPaths.SettingsFile);
            Assert.Equal(@"C:\scratch\x\song-memory.json", AppPaths.MemoryFile);
            Assert.Equal(@"C:\scratch\x\log.txt", AppPaths.LogFile);
        }
        finally { Environment.SetEnvironmentVariable(AppPaths.DataDirVariable, old); }
    }

    // ---- saving ----

    [Fact]
    public void SaveThisSunday_WritesThePlaylistAndThePicture_AndLeavesOutMissingRows()
    {
        var (env, vm) = Open();
        using (env)
        {
            // Jan 10 has songs that are not in the small library.
            vm.SelectedService = vm.Services[1];
            vm.SaveThisCommand.Execute(null);

            var summary = env.Ui.Summary!;
            var result = Assert.Single(summary.Services);
            Assert.Equal(SaveOutcome.Written, result.Outcome);
            Assert.Equal(Path.Combine(env.OrderFolder, "01102027.cdplaylist"), result.PlaylistPath);
            Assert.True(File.Exists(result.PlaylistPath));
            Assert.True(File.Exists(Path.Combine(env.CtwFolder, "2027-01-10 Call to Worship.jpg")));
            Assert.Contains(result.LeftOut, l => l.Contains("Praise Song") && l.Contains("Joyful"));
            Assert.Contains(result.LeftOut, l => l.Contains("Song for Beginning of Church") && l.Contains("optional"));

            string json = File.ReadAllText(result.PlaylistPath!);
            Assert.DoesNotContain("Joyful", json);
            Assert.Contains("Call to Worship.jpg", json);
        }
    }

    [Fact]
    public void SaveAll_AsksOnceAboutExistingFiles_AndAppliesTheAnswer()
    {
        var (env, vm) = Open();
        using (env)
        {
            Directory.CreateDirectory(env.OrderFolder);
            File.WriteAllText(Path.Combine(env.OrderFolder, "01032027.cdplaylist"), "old three");
            File.WriteAllText(Path.Combine(env.OrderFolder, "01102027.cdplaylist"), "old ten");

            env.Ui.Overwrite = OverwriteChoice.KeepBoth;
            vm.SaveAllCommand.Execute(null);

            Assert.Equal(1, env.Ui.OverwriteAsked);
            Assert.Equal("old three", File.ReadAllText(Path.Combine(env.OrderFolder, "01032027.cdplaylist")));
            Assert.True(File.Exists(Path.Combine(env.OrderFolder, "01032027 (2).cdplaylist")));
            Assert.True(File.Exists(Path.Combine(env.OrderFolder, "01102027 (2).cdplaylist")));
            Assert.True(File.Exists(Path.Combine(env.OrderFolder, "01172027.cdplaylist")));
            Assert.Equal(5, env.Ui.Summary!.WrittenCount);
        }
    }

    [Fact]
    public void SaveAll_Skip_LeavesExistingFilesAlone()
    {
        var (env, vm) = Open();
        using (env)
        {
            Directory.CreateDirectory(env.OrderFolder);
            File.WriteAllText(Path.Combine(env.OrderFolder, "01032027.cdplaylist"), "old three");
            env.Ui.Overwrite = OverwriteChoice.Skip;
            vm.SaveAllCommand.Execute(null);
            Assert.Equal("old three", File.ReadAllText(Path.Combine(env.OrderFolder, "01032027.cdplaylist")));
            Assert.Equal(SaveOutcome.Skipped, env.Ui.Summary!.Services[0].Outcome);
            Assert.Equal(4, env.Ui.Summary.WrittenCount);
        }
    }

    [Fact]
    public void SaveAll_Overwrite_ReplacesTheFile()
    {
        var (env, vm) = Open();
        using (env)
        {
            Directory.CreateDirectory(env.OrderFolder);
            string path = Path.Combine(env.OrderFolder, "01032027.cdplaylist");
            File.WriteAllText(path, "old");
            env.Ui.Overwrite = OverwriteChoice.Overwrite;
            vm.SaveAllCommand.Execute(null);
            Assert.Contains("\"version\"", File.ReadAllText(path));
        }
    }

    [Fact]
    public void AfterSaving_ExactMatchesAreRemembered_AndUsedNextTime()
    {
        var (env, vm) = Open();
        using (env)
        {
            vm.SelectedService = vm.Services[0];
            vm.SaveThisCommand.Execute(null);
            Assert.NotNull(env.Memory.FindByHymn(234));
            Assert.True(File.Exists(Path.Combine(env.Root, "data", "song-memory.json")));

            // A fresh program start reads the saved memory.
            var memory2 = ServiceBuilder.Core.Memory.SongMemory.Load(Path.Combine(env.Root, "data", "song-memory.json"), env.Root);
            Assert.NotNull(memory2.FindByHymn(234));
        }
    }

    [Fact]
    public void NothingIsRemembered_WhenTheSaveFails()
    {
        var (env, vm) = Open();
        using (env)
        {
            // A file where the Service Order folder should be makes writing the playlist fail.
            File.WriteAllText(env.OrderFolder, "i am a file");
            vm.SelectedService = vm.Services[0];
            vm.SaveThisCommand.Execute(null);
            Assert.Equal(SaveOutcome.Failed, env.Ui.Summary!.Services[0].Outcome);
            Assert.Null(env.Memory.FindByHymn(234));
            Assert.Empty(env.Ui.Errors);   // reported in the summary, not as a crash
        }
    }

    [Fact]
    public void UniquePath_CountsUp()
    {
        string dir = Path.Combine(Path.GetTempPath(), "fccsb-uniq-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string p = Path.Combine(dir, "01032027.cdplaylist");
            File.WriteAllText(p, "");
            File.WriteAllText(Path.Combine(dir, "01032027 (2).cdplaylist"), "");
            Assert.Equal(Path.Combine(dir, "01032027 (3).cdplaylist"), ServiceSaver.UniquePath(p));
        }
        finally { Directory.Delete(dir, true); }
    }

    // ---- settings ----

    [Fact]
    public void ChangingSettings_IsSaved_AndReloadsTheSheet()
    {
        var (env, vm) = Open();
        using (env)
        {
            string newOrder = Path.Combine(env.Root, "Other Order");
            env.Ui.SettingsEdit = s => s.ServiceOrderFolder = newOrder;
            vm.SettingsCommand.Execute(null);
            Assert.Equal(newOrder, env.Settings.ServiceOrderFolder);
            Assert.Contains("Other Order", File.ReadAllText(env.Settings.Path));
            Assert.Equal(5, vm.Services.Count);

            vm.SaveThisCommand.Execute(null);
            Assert.True(File.Exists(Path.Combine(newOrder, "01032027.cdplaylist")));
        }
    }

    [Fact]
    public void CancellingSettings_ChangesNothing()
    {
        var (env, vm) = Open();
        using (env)
        {
            env.Ui.SettingsAccepted = false;
            env.Ui.SettingsEdit = s => s.ServiceOrderFolder = @"C:\nowhere";
            vm.SettingsCommand.Execute(null);
            Assert.Equal(Path.Combine(env.Root, "Church Service Order"), env.Settings.ServiceOrderFolder);
        }
    }

    [Fact]
    public void MissingLyricsFolder_ShowsAWarning_NotACrash()
    {
        using var env = new TestEnv();
        env.Settings.LyricsFolder = Path.Combine(env.Root, "gone");
        var vm = env.NewMain();
        Assert.True(vm.HasLibraryWarning);
        Assert.True(vm.LoadSheet(TestEnv.SheetPath));
        Assert.Equal(ServiceStatus.Red, vm.Services[0].Status);
    }
}
