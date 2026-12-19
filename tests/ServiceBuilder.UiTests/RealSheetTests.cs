using ServiceBuilder.ViewModels;

namespace ServiceBuilder.UiTests;

public class RealSheetTests
{
    /// <summary>The January 2027 sheet against the real lyrics library (read only; every output goes to a temp folder).</summary>
    [Fact]
    public void January2027_HasFiveServicesWithTheExpectedStatuses()
    {
        if (!Directory.Exists(TestEnv.RealLyrics) || !File.Exists(TestEnv.SheetPath)) return;   // not on this computer
        using var env = new TestEnv(useRealLyrics: true);
        var vm = env.NewMain();

        Assert.True(vm.LoadSheet(TestEnv.SheetPath));
        Assert.Empty(env.Ui.Errors);
        Assert.Equal(5, vm.Services.Count);

        // Jan 3: "Take My Life and Let It Be" is only a prefix match (Close); Jan 24 and Jan 31 have a spelling-different file name (Close).
        Assert.Equal(
            new[] { ServiceStatus.Amber, ServiceStatus.Green, ServiceStatus.Green, ServiceStatus.Amber, ServiceStatus.Amber },
            vm.Services.Select(s => s.Status).ToArray());
        Assert.Equal(new[] { 3, 10, 17, 24, 31 }, vm.Services.Select(s => s.Day.Date.Day).ToArray());
        Assert.All(vm.Services, s => Assert.Equal(12, s.Rows.Count));
        Assert.All(vm.Services, s => Assert.True(s.HasCtw));
        Assert.Equal("January 2027 worksheet-updated 12/17/2026", vm.SheetTitle);

        // Confirming the Close rows makes every Sunday green.
        foreach (var s in vm.Services)
            foreach (var r in s.Rows.Where(r => r.CanConfirm).ToList()) r.ConfirmCommand.Execute(null);
        Assert.All(vm.Services, s => Assert.Equal(ServiceStatus.Green, s.Status));
    }

    [Fact]
    public void January2027_SavesAllSundaysIntoTheTempFolders()
    {
        if (!Directory.Exists(TestEnv.RealLyrics) || !File.Exists(TestEnv.SheetPath)) return;
        using var env = new TestEnv(useRealLyrics: true);
        var vm = env.NewMain();
        vm.LoadSheet(TestEnv.SheetPath);
        vm.SaveAllCommand.Execute(null);

        Assert.Equal(5, env.Ui.Summary!.WrittenCount);
        Assert.Equal(5, Directory.GetFiles(env.OrderFolder, "*.cdplaylist").Length);
        Assert.Equal(5, Directory.GetFiles(env.CtwFolder, "*.jpg").Length);
        Assert.True(File.Exists(Path.Combine(env.OrderFolder, "01032027.cdplaylist")));
        Assert.True(File.Exists(Path.Combine(env.CtwFolder, "2027-01-03 Call to Worship.jpg")));
    }
}
