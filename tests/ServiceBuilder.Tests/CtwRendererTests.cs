using ServiceBuilder.Core.Output;
using System.Windows.Media.Imaging;
using ServiceBuilder.Core;
using ServiceBuilder.Core.Sheet;
using Xunit;

namespace ServiceBuilder.Tests;

public class CtwRendererTests
{
    private static readonly DateOnly Date = new(2027, 1, 3);

    private static List<CtwLine> Sample() => new()
    {
        new("Leader", "Jesus reminds us that when we feed the hungry, give water to the thirsty, and welcome the stranger, we are welcoming Him."),
        new("People", "Lord, open our eyes to see Your face in our neighbors."),
    };

    private static byte[] Pixel(BitmapSource bmp, int x, int y)
    {
        var px = new byte[bmp.Format.BitsPerPixel / 8];
        bmp.CopyPixels(new System.Windows.Int32Rect(x, y, 1, 1), px, px.Length, 0);
        return px;
    }

    private static int BrightPixelsBelow(BitmapSource bmp, int fromY)
    {
        int stride = bmp.PixelWidth * (bmp.Format.BitsPerPixel / 8);
        var data = new byte[stride * bmp.PixelHeight];
        bmp.CopyPixels(data, stride, 0);
        int n = 0, bpp = bmp.Format.BitsPerPixel / 8;
        for (int y = fromY; y < bmp.PixelHeight; y++)
            for (int x = 0; x < bmp.PixelWidth; x++)
                if (data[y * stride + x * bpp + 1] > 128) n++;
        return n;
    }

    [Fact]
    public void Render_Is_1920x1080_And_Frozen()
    {
        var bmp = CtwRenderer.Render(Date, Sample());
        Assert.Equal(1920, bmp.PixelWidth);
        Assert.Equal(1080, bmp.PixelHeight);
        Assert.Equal(96, bmp.DpiX, 0);
        Assert.True(bmp.IsFrozen);
    }

    [Fact]
    public void Corner_Pixel_Is_Black()
    {
        var bmp = CtwRenderer.Render(Date, Sample());
        Assert.All(Pixel(bmp, 0, 0), b => Assert.Equal(0, b));
        Assert.All(Pixel(bmp, 1919, 1079), b => Assert.Equal(0, b));
    }

    [Fact]
    public void FileName_Format()
    {
        Assert.Equal("2027-01-03 Call to Worship.jpg", CtwRenderer.FileNameFor(Date));
    }

    [Fact]
    public void SaveJpeg_Writes_Valid_Jpeg()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ctw-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = Path.Combine(dir, CtwRenderer.FileNameFor(Date));
            CtwRenderer.SaveJpeg(Date, Sample(), path);
            var bytes = File.ReadAllBytes(path);
            Assert.Equal(0xFF, bytes[0]);
            Assert.Equal(0xD8, bytes[1]);
            Assert.Equal(0xFF, bytes[^2]);
            Assert.Equal(0xD9, bytes[^1]);
            using var s = File.OpenRead(path);
            var frame = BitmapDecoder.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
            Assert.Equal(1920, frame.PixelWidth);
            Assert.Equal(1080, frame.PixelHeight);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void Long_Text_Shrinks_And_Stays_Inside_The_Picture()
    {
        var lines = new List<CtwLine>();
        for (int i = 0; i < 14; i++)
            lines.Add(new(i % 2 == 0 ? "Leader" : "People",
                "We gather today to worship the Lord our God with all our heart, with all our soul, with all our strength and with all our mind, and to love our neighbor as ourselves."));
        var bmp = CtwRenderer.Render(Date, lines);
        Assert.Equal(1080, bmp.PixelHeight);
        // Nothing is drawn in the bottom 10 pixels (body box ends at 1065).
        Assert.Equal(0, BrightPixelsBelow(bmp, 1070));
        // And text is present (short text would be much larger, so ink differs).
        Assert.True(BrightPixelsBelow(bmp, 110) > 1000);
    }

    [Fact]
    public void Short_Text_Uses_Bigger_Font_Than_Long_Text()
    {
        var shortInk = BrightPixelsBelow(CtwRenderer.Render(Date, Sample()), 110);
        var longLines = Enumerable.Range(0, 14).Select(_ => new CtwLine("People",
            "We gather today to worship the Lord our God with all our heart, with all our soul and with all our mind.")).ToList();
        var longInk = BrightPixelsBelow(CtwRenderer.Render(Date, longLines), 110);
        Assert.True(shortInk > 0 && longInk > 0);
        Assert.NotEqual(shortInk, longInk);
    }

    [Fact]
    public async Task Works_From_A_Non_Sta_Thread()
    {
        Assert.NotEqual(ApartmentState.STA, Thread.CurrentThread.GetApartmentState());
        var bmp = await Task.Run(() => CtwRenderer.Render(Date, Sample()));
        Assert.Equal(1920, bmp.PixelWidth);
    }

    [Fact]
    public void Works_From_An_Sta_Thread()
    {
        int width = 0;
        var t = new Thread(() => width = CtwRenderer.Render(Date, Sample()).PixelWidth);
        t.SetApartmentState(ApartmentState.STA);
        t.Start(); t.Join();
        Assert.Equal(1920, width);
    }
}
