using Xunit;
using System.Text.Json;
using ServiceBuilder.Core.Output;

namespace ServiceBuilder.Tests;

public class PlaylistWriterTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pw-" + Guid.NewGuid().ToString("N"));

    public PlaylistWriterTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private string P(params string[] parts) => Path.Combine(new[] { _root }.Concat(parts).ToArray());

    [Fact]
    public void Serialize_HasExactShapeAndOrder()
    {
        var playlist = P("Church Service Order", "01032027.cdplaylist");
        var a = P("Church lyrics", "a.mp4");
        var b = P("Call to Worship", "b.jpg");
        var json = PlaylistWriter.Serialize(playlist, new[] { new PlaylistEntry(a, 0.5), new PlaylistEntry(b) });

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal(new[] { "version", "items" }, root.EnumerateObject().Select(p => p.Name));
        Assert.Equal(2, root.GetProperty("version").GetInt32());
        var items = root.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal(new[] { "fullPath", "relativePath", "volume" }, items[0].EnumerateObject().Select(p => p.Name));
        Assert.Equal(a, items[0].GetProperty("fullPath").GetString());
        Assert.Equal(0.5, items[0].GetProperty("volume").GetDouble());
        Assert.Equal(b, items[1].GetProperty("fullPath").GetString());
        Assert.Equal(1.0, items[1].GetProperty("volume").GetDouble());
        Assert.Contains("\n", json); // indented
    }

    [Fact]
    public void Serialize_RelativePathForSiblingFolder()
    {
        var playlist = P("Church Service Order", "x.cdplaylist");
        var json = PlaylistWriter.Serialize(playlist, new[] { new PlaylistEntry(P("Church lyrics", "x.mp4")) });
        using var doc = JsonDocument.Parse(json);
        var rel = doc.RootElement.GetProperty("items")[0].GetProperty("relativePath").GetString();
        Assert.Equal(Path.Combine("..", "Church lyrics", "x.mp4"), rel);
    }

    [Fact]
    public void Serialize_RelativePathAbsentOnAnotherDrive()
    {
        var playlist = @"C:\Playlists\x.cdplaylist";
        var json = PlaylistWriter.Serialize(playlist, new[] { new PlaylistEntry(@"D:\Media\x.mp4") });
        using var doc = JsonDocument.Parse(json);
        var item = doc.RootElement.GetProperty("items")[0];
        Assert.False(item.TryGetProperty("relativePath", out _));
        Assert.Equal(@"D:\Media\x.mp4", item.GetProperty("fullPath").GetString());
    }

    [Theory]
    [InlineData(-1.0, 0.0)]
    [InlineData(2.5, 1.0)]
    [InlineData(0.25, 0.25)]
    [InlineData(double.NaN, 1.0)]
    [InlineData(double.PositiveInfinity, 1.0)]
    [InlineData(double.NegativeInfinity, 1.0)]
    public void Serialize_ClampsVolume(double input, double expected)
    {
        var json = PlaylistWriter.Serialize(P("p.cdplaylist"), new[] { new PlaylistEntry(P("a.mp3"), input) });
        using var doc = JsonDocument.Parse(json);
        Assert.Equal(expected, doc.RootElement.GetProperty("items")[0].GetProperty("volume").GetDouble());
    }

    [Fact]
    public void Serialize_EmptyList_IsValid()
    {
        var json = PlaylistWriter.Serialize(P("p.cdplaylist"), Array.Empty<PlaylistEntry>());
        using var doc = JsonDocument.Parse(json);
        Assert.Equal(0, doc.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public void FileNameFor_UsesMonthDayYear()
    {
        Assert.Equal("01032027.cdplaylist", PlaylistWriter.FileNameFor(new DateOnly(2027, 1, 3)));
        Assert.Equal("12132026.cdplaylist", PlaylistWriter.FileNameFor(new DateOnly(2026, 12, 13)));
    }

    [Fact]
    public void Write_KeepsBakOnOverwrite()
    {
        var playlist = P("out", "01032027.cdplaylist");
        PlaylistWriter.Write(playlist, new[] { new PlaylistEntry(P("a.mp4")) });
        var first = File.ReadAllText(playlist);
        PlaylistWriter.Write(playlist, new[] { new PlaylistEntry(P("b.mp4")) });

        Assert.True(File.Exists(playlist + ".bak"));
        Assert.Equal(first, File.ReadAllText(playlist + ".bak"));
        Assert.Contains("b.mp4", File.ReadAllText(playlist));
        Assert.False(File.Exists(playlist + ".tmp"));
    }

    [Theory]
    [InlineData("a.txt")]
    [InlineData("a.docx")]
    [InlineData("a")]
    [InlineData("a.pls")]
    public void Serialize_RejectsUnsupportedExtensions(string name)
    {
        Assert.Throws<ArgumentException>(() =>
            PlaylistWriter.Serialize(P("p.cdplaylist"), new[] { new PlaylistEntry(P(name)) }));
    }

    [Fact]
    public void Serialize_RejectsRelativeAndEmptyPaths()
    {
        Assert.Throws<ArgumentException>(() =>
            PlaylistWriter.Serialize(P("p.cdplaylist"), new[] { new PlaylistEntry(@"..\a.mp4") }));
        Assert.Throws<ArgumentException>(() =>
            PlaylistWriter.Serialize(P("p.cdplaylist"), new[] { new PlaylistEntry("") }));
    }

    [Fact]
    public void Write_RejectedEntryLeavesNoFile()
    {
        var playlist = P("p.cdplaylist");
        Assert.Throws<ArgumentException>(() =>
            PlaylistWriter.Write(playlist, new[] { new PlaylistEntry(P("a.txt")) }));
        Assert.False(File.Exists(playlist));
    }

    [Theory]
    [InlineData("a.mp4", true)]
    [InlineData("A.MP4", true)]
    [InlineData("a.jpeg", true)]
    [InlineData("a.m4a", true)]
    [InlineData("a.mkv", true)]
    [InlineData("a.txt", false)]
    [InlineData("a", false)]
    [InlineData("", false)]
    public void IsSupportedMedia_Works(string path, bool expected) =>
        Assert.Equal(expected, PlaylistWriter.IsSupportedMedia(path));
}
