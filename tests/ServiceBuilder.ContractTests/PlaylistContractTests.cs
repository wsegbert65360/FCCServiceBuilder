using System.IO;
using System.Linq;
using Xunit;
using ChurchDisplayApp.Models;
using ChurchDisplayApp.Services;
using ServiceBuilder.Core.Output;

namespace ServiceBuilder.ContractTests;

/// <summary>Writes playlists with PlaylistWriter and loads them with Church Display's real PlaylistManager.</summary>
public class PlaylistContractTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pc-" + Guid.NewGuid().ToString("N"));

    public PlaylistContractTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private string Media(string folder, string name)
    {
        var dir = Path.Combine(_root, folder);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name);
        File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
        return path;
    }

    [Fact]
    public void Written_playlist_loads_with_everything_intact()
    {
        var entries = new[]
        {
            new PlaylistEntry(Media("Music", "2 hours (vs 1,2).mp3"), 0.56),
            new PlaylistEntry(Media("Call to Worship", "2027-01-03 Call to Worship.jpg")),
            new PlaylistEntry(Media("Church lyrics", "Crown him with many Crowns (vs 1,3)p.mp4"), 0.8),
            new PlaylistEntry(Media("Church lyrics", "Take My Life, and Let It Be 'quoted' & more.MP4"), 0.0),
            new PlaylistEntry(Media("Church lyrics", "1Go Now in Peace.mov"), 1.0),
        };
        var playlist = Path.Combine(_root, "Church Service Order", PlaylistWriter.FileNameFor(new DateOnly(2027, 1, 3)));
        PlaylistWriter.Write(playlist, entries);

        var manager = new PlaylistManager();
        var problems = manager.LoadPlaylist(playlist);

        Assert.Empty(problems);
        Assert.Equal(entries.Length, manager.Items.Count);
        for (var i = 0; i < entries.Length; i++)
        {
            Assert.Equal(entries[i].FullPath, manager.Items[i].FullPath);
            Assert.Equal(entries[i].Volume, manager.Items[i].Volume, 6);
            Assert.False(manager.Items[i].IsMissing);
        }
        Assert.False(manager.IsDirty); // nothing was re-resolved or dropped
    }

    [Fact]
    public void Every_supported_extension_is_accepted_by_both_sides()
    {
        var all = MediaConstants.ImageExtensions.Concat(MediaConstants.VideoExtensions).Concat(MediaConstants.AudioExtensions);
        foreach (var ext in all)
        {
            Assert.True(PlaylistWriter.IsSupportedMedia("x" + ext));
            Assert.True(MediaConstants.IsSupported("x" + ext));
        }
        foreach (var ext in new[] { ".txt", ".docx", ".pls", ".cdplaylist", ".exe", "" })
            Assert.Equal(MediaConstants.IsSupported("x" + ext), PlaylistWriter.IsSupportedMedia("x" + ext));

        var entries = all.Select((ext, i) => new PlaylistEntry(Media("all", "f" + i + ext))).ToList();
        var playlist = Path.Combine(_root, "all.cdplaylist");
        PlaylistWriter.Write(playlist, entries);
        var manager = new PlaylistManager();
        Assert.Empty(manager.LoadPlaylist(playlist));
        Assert.Equal(entries.Select(e => e.FullPath), manager.Items.Select(i => i.FullPath));
    }

    [Fact]
    public void Relative_path_alone_resolves_after_the_folder_is_moved()
    {
        var oldRoot = Path.Combine(_root, "old");
        var lyrics = Path.Combine(oldRoot, "Church lyrics");
        var order = Path.Combine(oldRoot, "Church Service Order");
        Directory.CreateDirectory(lyrics);
        Directory.CreateDirectory(order);
        var media = Path.Combine(lyrics, "song.mp4");
        File.WriteAllBytes(media, new byte[] { 1 });
        var playlist = Path.Combine(order, "01032027.cdplaylist");
        PlaylistWriter.Write(playlist, new[] { new PlaylistEntry(media, 0.7) });

        var newRoot = Path.Combine(_root, "new");
        Directory.Move(oldRoot, newRoot);

        var manager = new PlaylistManager();
        var problems = manager.LoadPlaylist(Path.Combine(newRoot, "Church Service Order", "01032027.cdplaylist"));

        Assert.Empty(problems);
        var item = Assert.Single(manager.Items);
        Assert.Equal(Path.Combine(newRoot, "Church lyrics", "song.mp4"), item.FullPath);
        Assert.False(item.IsMissing);
        Assert.Equal(0.7, item.Volume, 6);
    }
}
