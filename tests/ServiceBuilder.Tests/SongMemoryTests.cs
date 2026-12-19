using Xunit;
using ServiceBuilder.Core.Memory;
using ServiceBuilder.Core.Sheet;

namespace ServiceBuilder.Tests;

public class SongMemoryTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbmem-" + Guid.NewGuid().ToString("N"));
    private string Root => Path.Combine(_dir, "FCC Sync Folder");
    private string MemPath => Path.Combine(_dir, "appdata", "song-memory.json");
    public SongMemoryTests() => Directory.CreateDirectory(Root);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private string Lyric(string name)
    {
        var p = Path.Combine(Root, "Church lyrics", name);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, "x");
        return p;
    }

    private static SongLine Song(string title, int? no = null, SongRole role = SongRole.Praise) =>
        new(role, role.ToString(), title, no);

    [Fact]
    public void Remember_stores_relative_paths_under_sync_root_and_resolves_them()
    {
        var f = Lyric("Take My Life (vs1,3).mp4");
        var mem = SongMemory.Load(MemPath, Root);
        mem.Remember(Song("Take My Life and Let It Be", 609, SongRole.Invitation), f, new DateOnly(2027, 1, 3));
        mem.Save();

        var json = File.ReadAllText(MemPath);
        Assert.Contains("Church lyrics", json);
        Assert.DoesNotContain(Root.Replace("\\", "\\\\"), json);

        var again = SongMemory.Load(MemPath, Root);
        Assert.Equal(f, again.FindByHymn(609));
        Assert.Equal(f, again.FindByTitle("take my life and let it be"));
    }

    [Fact]
    public void Paths_outside_sync_root_stay_absolute()
    {
        var outside = Path.Combine(_dir, "elsewhere", "a.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(outside)!);
        File.WriteAllText(outside, "x");
        var mem = SongMemory.Load(MemPath, Root);
        mem.Remember(Song("Elsewhere"), outside, new DateOnly(2027, 1, 3));
        mem.Save();
        Assert.Contains("elsewhere", File.ReadAllText(MemPath));
        Assert.Equal(outside, SongMemory.Load(MemPath, Root).FindByTitle("elsewhere"));
    }

    [Fact]
    public void Remembered_path_works_after_sync_root_moves()
    {
        var f = Lyric("A.mp4");
        var mem = SongMemory.Load(MemPath, Root);
        mem.Remember(Song("A", 5), f, new DateOnly(2027, 1, 3));
        mem.Save();
        var root2 = Path.Combine(_dir, "Other PC", "FCC Sync Folder");
        Directory.CreateDirectory(Path.Combine(root2, "Church lyrics"));
        File.WriteAllText(Path.Combine(root2, "Church lyrics", "A.mp4"), "x");
        Assert.Equal(Path.Combine(root2, "Church lyrics", "A.mp4"), SongMemory.Load(MemPath, root2).FindByHymn(5));
    }

    [Fact]
    public void Missing_remembered_file_is_ignored()
    {
        var f = Lyric("Gone.mp4");
        var mem = SongMemory.Load(MemPath, Root);
        mem.Remember(Song("Gone", 7), f, new DateOnly(2027, 1, 3));
        File.Delete(f);
        Assert.Null(mem.FindByHymn(7));
        Assert.Null(mem.FindByTitle("gone"));
        Assert.Empty(mem.Recent(5));
    }

    [Fact]
    public void Damaged_json_is_set_aside_and_memory_starts_empty()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(MemPath)!);
        File.WriteAllText(MemPath, "{ not json");
        var mem = SongMemory.Load(MemPath, Root);
        Assert.True(mem.WasDamaged);
        Assert.Equal(0, mem.HistoryCount);
        Assert.False(File.Exists(MemPath));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(MemPath)!, "song-memory.json.corrupt-*"));
    }

    [Fact]
    public void Save_keeps_a_bak()
    {
        var mem = SongMemory.Load(MemPath, Root);
        mem.Save(); mem.Save();
        Assert.True(File.Exists(MemPath + ".bak"));
    }

    [Fact]
    public void Remember_without_hymn_number_sets_only_title()
    {
        var f = Lyric("The Table.mp4");
        var mem = SongMemory.Load(MemPath, Root);
        mem.Remember(Song("The Table", null, SongRole.Communion), f, new DateOnly(2027, 1, 17));
        Assert.Equal(f, mem.FindByTitle("the table"));
    }

    [Fact]
    public void Forget_removes_mappings()
    {
        var f = Lyric("F.mp4");
        var mem = SongMemory.Load(MemPath, Root);
        mem.Remember(Song("F", 9), f, new DateOnly(2027, 1, 3));
        mem.ForgetHymn(9); mem.ForgetTitle("f");
        Assert.Null(mem.FindByHymn(9));
        Assert.Null(mem.FindByTitle("f"));
    }

    [Fact]
    public void Recent_is_distinct_and_newest_first_and_LastUsed_reports_date_and_role()
    {
        var a = Lyric("A.mp4"); var b = Lyric("B.mp4");
        var mem = SongMemory.Load(MemPath, Root);
        mem.Remember(Song("A"), a, new DateOnly(2026, 11, 1));
        mem.Remember(Song("B", null, SongRole.Prayer), b, new DateOnly(2026, 11, 8));
        mem.Remember(Song("A"), a, new DateOnly(2026, 11, 15));
        Assert.Equal(new[] { a, b }, mem.Recent(10));
        Assert.Equal(new[] { a }, mem.Recent(1));
        Assert.Equal((new DateOnly(2026, 11, 8), (SongRole?)SongRole.Prayer), mem.LastUsed(b));
        Assert.Equal(new DateOnly(2026, 11, 15), mem.LastUsed(a)!.Value.Date);
        Assert.Null(mem.LastUsed(Path.Combine(Root, "none.mp4")));
    }

    [Fact]
    public void Favorites_add_remove_contains_and_persist()
    {
        var f = Lyric("Fav.mp4");
        var mem = SongMemory.Load(MemPath, Root);
        mem.AddFavorite(f); mem.AddFavorite(f);
        Assert.True(mem.IsFavorite(f));
        Assert.Single(mem.Favorites);
        mem.Save();
        Assert.True(SongMemory.Load(MemPath, Root).IsFavorite(f));
        mem.RemoveFavorite(f);
        Assert.False(mem.IsFavorite(f));
    }

    [Fact]
    public void Seeding_adds_history_but_not_title_mappings()
    {
        var f = Lyric("Seeded.mp4");
        var mem = SongMemory.Load(MemPath, Root);
        mem.SeedHistoryFromPlaylists(new[] { (new DateOnly(2026, 11, 8), (IReadOnlyList<string>)new[] { f }) });
        Assert.Equal(new[] { f }, mem.Recent(5));
        Assert.Null(mem.FindByTitle("seeded"));
        Assert.Equal(new DateOnly(2026, 11, 8), mem.LastUsed(f)!.Value.Date);
        mem.SeedHistoryFromPlaylists(new[] { (new DateOnly(2026, 11, 8), (IReadOnlyList<string>)new[] { f }) });
        Assert.Equal(1, mem.HistoryCount);
    }
}
