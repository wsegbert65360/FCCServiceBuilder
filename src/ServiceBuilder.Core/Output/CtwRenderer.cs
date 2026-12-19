using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ServiceBuilder.Core.Sheet;

namespace ServiceBuilder.Core.Output;

/// <summary>
/// Draws the Call to Worship as a 1920x1080 picture. A port of the Call to Worship Maker script
/// (New-CallToWorshipImage): same sizes, margins, colours, wrapping rule and "largest font that fits" search.
/// </summary>
public static class CtwRenderer
{
    public const int Width = 1920;
    public const int Height = 1080;
    public const int JpegQuality = 95;

    private const double BodyX = 20, BodyY = 110, BodyWidth = 1880, BodyHeight = 955;
    private const double StartFontSize = 118, MinFontSize = 24, FontStep = 2;

    // GDI+ DrawString/MeasureString pad each text box by about 1/6 em on each side; keep that so the
    // columns and wrap points land where the old tool put them.
    private const double GdiPadFactor = 1.0 / 6.0;
    // Measured against the old tool's output: its wrap and label-column widths carry more slack than the draw padding.
    private const double TextMeasureExtraEm = 1.2;
    private const double LabelMeasureExtraEm = 0.5;

    private static readonly Brush White = Freeze(new SolidColorBrush(Color.FromRgb(245, 247, 250)));
    private static readonly Brush Gold = Freeze(new SolidColorBrush(Color.FromRgb(247, 194, 72)));
    private static readonly Brush TitleBrush = Freeze(new SolidColorBrush(Colors.White));
    private static readonly Brush DateBrush = Freeze(new SolidColorBrush(Color.FromRgb(202, 220, 229)));
    private static readonly Brush Black = Freeze(new SolidColorBrush(Colors.Black));

    private static readonly Typeface Regular = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface Italic = new(new FontFamily("Segoe UI"), FontStyles.Italic, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface Bold = new(new FontFamily("Segoe UI Semibold"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    // "Segoe UI Semibold" as a family has no italic face, so WPF drew it upright; the Segoe UI family has Semibold Italic.
    private static readonly Typeface BoldItalic = new(new FontFamily("Segoe UI"), FontStyles.Italic, FontWeights.SemiBold, FontStretches.Normal);

    public static string FileNameFor(DateOnly date) =>
        date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " Call to Worship.jpg";

    public static BitmapSource Render(DateOnly date, IReadOnlyList<CtwLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return RunSta(() => RenderCore(date, lines));
    }

    public static void SaveJpeg(DateOnly date, IReadOnlyList<CtwLine> lines, string outputPath)
    {
        var bitmap = Render(date, lines);
        var encoder = new JpegBitmapEncoder { QualityLevel = JpegQuality };
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        SafeFile.WriteAtomic(outputPath, stream => encoder.Save(stream));
    }

    private static T RunSta<T>(Func<T> work)
    {
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
            return work();

        T? result = default;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { result = work(); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        thread.Join();
        if (error != null)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
        return result!;
    }

    private static BitmapSource RenderCore(DateOnly date, IReadOnlyList<CtwLine> lines)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Black, null, new Rect(0, 0, Width, Height));

            var accent = new Pen(Gold, 5);
            accent.Freeze();
            dc.DrawLine(accent, new Point(20, 98), new Point(1900, 98));

            DrawCentered(dc, "CALL TO WORSHIP", Bold, 42, TitleBrush, 2);
            DrawCentered(dc, date.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture), Regular, 25, DateBrush, 52);

            double fontSize = StartFontSize;
            while (fontSize > MinFontSize)
            {
                if (Measure(lines, fontSize, BodyWidth).Height <= BodyHeight) break;
                fontSize -= FontStep;
            }
            DrawReading(dc, lines, fontSize, BodyX, BodyY, BodyWidth);
        }

        var target = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        var opaque = new FormatConvertedBitmap(target, PixelFormats.Bgr24, null, 0);
        opaque.Freeze();
        return opaque;
    }

    private static FormattedText Format(string text, Typeface face, double size, Brush brush) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, brush, 1.0);

    /// <summary>Width the way GDI+ MeasureString reports it: text plus padding on both sides.</summary>
    private static double MeasureWidth(string text, Typeface face, double size, double extraEm) =>
        Format(text, face, size, White).WidthIncludingTrailingWhitespace + size * extraEm;

    private static double LineSpacing(Typeface face, double size) => face.FontFamily.LineSpacing * size;

    private static void DrawCentered(DrawingContext dc, string text, Typeface face, double size, Brush brush, double top)
    {
        var ft = Format(text, face, size, brush);
        dc.DrawText(ft, new Point((Width - ft.WidthIncludingTrailingWhitespace) / 2, top));
    }

    internal static List<string> Wrap(string text, Typeface face, double size, double width)
    {
        var result = new List<string>();
        var current = "";
        foreach (var word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = current.Length > 0 ? current + " " + word : word;
            if (current.Length > 0 && MeasureWidth(candidate, face, size, TextMeasureExtraEm) > width)
            {
                result.Add(current);
                current = word;
            }
            else current = candidate;
        }
        if (current.Length > 0) result.Add(current);
        return result;
    }

    private sealed record Layout(double Height, double LineHeight, double LabelColumnWidth, double TextWidth);

    private static Layout Measure(IReadOnlyList<CtwLine> items, double size, double width)
    {
        var lineHeight = Math.Ceiling(LineSpacing(Regular, size) * 0.98);
        var labelColumn = LabelColumn(items, size);
        var textWidth = Math.Max(400, width - labelColumn);
        double total = 0;
        foreach (var item in items)
        {
            var face = item.Role == "Leader" ? Italic : Regular;
            var count = Math.Max(1, Wrap(item.Text, face, size, textWidth).Count);
            total += count * lineHeight + Math.Ceiling(size * .04);
        }
        return new Layout(total, lineHeight, labelColumn, textWidth);
    }

    private static double LabelColumn(IReadOnlyList<CtwLine> items, double size)
    {
        double column = 0;
        foreach (var item in items)
        {
            var face = item.Role == "Leader" ? BoldItalic : Bold;
            var w = MeasureWidth(item.Role + ":", face, size, LabelMeasureExtraEm) + 24;
            if (w > column) column = w;
        }
        return column;
    }

    private static void DrawReading(DrawingContext dc, IReadOnlyList<CtwLine> items, double size, double x, double y, double width)
    {
        var m = Measure(items, size, width);
        var pad = size * GdiPadFactor;
        var textX = x + m.LabelColumnWidth;
        var cursor = y;
        foreach (var item in items)
        {
            var leader = item.Role == "Leader";
            var labelFace = leader ? BoldItalic : Bold;
            var itemFace = leader ? Italic : Regular;
            dc.DrawText(Format(item.Role + ":", labelFace, size, leader ? Gold : White), new Point(x + pad, cursor));
            var wrapped = Wrap(item.Text, itemFace, size, m.TextWidth);
            if (wrapped.Count == 0) wrapped.Add("");
            foreach (var line in wrapped)
            {
                if (line.Length > 0)
                    dc.DrawText(Format(line, itemFace, size, White), new Point(textX + pad, cursor));
                cursor += m.LineHeight;
            }
            cursor += Math.Ceiling(size * .04);
        }
    }

    private static T Freeze<T>(T freezable) where T : Freezable { freezable.Freeze(); return freezable; }
}
