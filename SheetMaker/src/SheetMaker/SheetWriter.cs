using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace SheetMaker;

/// <summary>One paragraph of the Word sheet.</summary>
public sealed record Para(string Text, bool Bold = false, bool Italic = false);

/// <summary>Writes a <see cref="MonthPlan"/> as a .docx laid out like the hand-made monthly sheets,
/// so FCC Service Builder reads it the same way. Needs no Word and no extra packages.</summary>
public static class SheetWriter
{
    /// <summary>The sheet as paragraphs, in the order of the hand-made sheets.</summary>
    public static List<Para> Layout(MonthPlan plan, DateTime updated)
    {
        var ps = new List<Para> { new(plan.Title(updated)), new("") };

        foreach (var s in plan.Services.OrderBy(x => x.Date))
        {
            ps.Add(new Para(s.Heading, Bold: true));
            ps.Add(new Para(Label("Sermon", s.Sermon)));
            ps.Add(new Para(Label("Scripture", s.Scripture)));
            if (!string.IsNullOrWhiteSpace(s.AdventCandle))
            {
                ps.Add(new Para(""));
                ps.Add(new Para(Label("Advent Candle", s.AdventCandle)));
                ps.Add(new Para(""));
            }
            ps.Add(new Para(Label("Praise", s.Praise)));
            ps.Add(new Para(Label("Prayer", s.Prayer)));
            ps.Add(new Para(Label("Communion", s.Communion)));
            ps.Add(new Para(Label("Invitation", s.Invitation)));
            ps.Add(new Para(""));
            ps.Add(new Para(Label("Children's Sermon", s.ChildrenSermon)));

            // Before the Call to Worship: an unlabelled line after it would be read as part of the reading.
            var other = Lines(s.OtherLines);
            if (other.Count > 0)
            {
                ps.Add(new Para(""));
                foreach (var line in other) ps.Add(new Para(line));
            }

            var ctw = TidyCallToWorship(s.CallToWorship);
            if (ctw.Count > 0)
            {
                ps.Add(new Para(""));
                ps.Add(new Para("Call to Worship:"));
                foreach (var line in ctw) ps.Add(new Para(line, Italic: true));
            }

            ps.Add(new Para(""));
            ps.Add(new Para(""));
        }

        // Written without a colon after the last service, as on the January 2027 sheet:
        // FCC Service Builder then uses it for every service of the month.
        if (!string.IsNullOrWhiteSpace(plan.ClosingSong))
            ps.Add(new Para("Closing Song " + OneLine(plan.ClosingSong)));

        return ps;
    }

    private static string Label(string label, string value) =>
        string.IsNullOrWhiteSpace(value) ? label + ":  " : label + ":  " + OneLine(value);

    private static string OneLine(string s) => string.Join(" ", Lines(s));

    private static readonly System.Text.RegularExpressions.Regex MidSpeaker =
        new(@"(?<=\S)[ \t]+(?=(?:Leader|People|All)\s*:)");
    private static readonly System.Text.RegularExpressions.Regex SpeakerStart =
        new(@"^(?:Leader|People|All)\s*:", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>Pasted or typed Call to Worship as one line per speaker: a speaker that starts in the middle of a
    /// line gets its own line, and lines wrapped by the page (no speaker at the start) join the line above.</summary>
    public static List<string> TidyCallToWorship(string? text)
    {
        var result = new List<string>();
        foreach (var raw in Lines(MidSpeaker.Replace(text ?? "", "\n")))
        {
            var line = System.Text.RegularExpressions.Regex.Replace(raw, @"\s+", " ");
            if (result.Count > 0 && !SpeakerStart.IsMatch(line)) result[^1] += " " + line;
            else result.Add(line);
        }
        return result;
    }

    public static List<string> Lines(string? s) =>
        (s ?? "").Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();

    // ---- docx -------------------------------------------------------------------------------

    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    public static void Save(MonthPlan plan, string path, DateTime updated)
    {
        var paras = Layout(plan, updated);
        var temp = path + ".tmp";
        try
        {
            using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                Add(zip, "[Content_Types].xml", ContentTypes);
                Add(zip, "_rels/.rels", RootRels);
                Add(zip, "word/_rels/document.xml.rels", DocRels);
                Add(zip, "word/styles.xml", Styles);
                Add(zip, "docProps/core.xml", Core(plan.Title(updated)));
                Add(zip, "word/document.xml", Document(paras).ToString(SaveOptions.DisableFormatting));
            }
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);   // left over only when the save failed (e.g. open in Word)
        }
    }

    private static XDocument Document(List<Para> paras)
    {
        var body = new XElement(W + "body");
        foreach (var p in paras)
        {
            var rPr = new XElement(W + "rPr");
            if (p.Bold) rPr.Add(new XElement(W + "b"));
            if (p.Italic) rPr.Add(new XElement(W + "i"));
            var para = new XElement(W + "p");
            if (p.Text.Length > 0)
                para.Add(new XElement(W + "r", rPr,
                    new XElement(W + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), p.Text)));
            body.Add(para);
        }
        body.Add(new XElement(W + "sectPr",
            new XElement(W + "pgSz", new XAttribute(W + "w", 12240), new XAttribute(W + "h", 15840)),
            new XElement(W + "pgMar", new XAttribute(W + "top", 1440), new XAttribute(W + "right", 1440),
                new XAttribute(W + "bottom", 1440), new XAttribute(W + "left", 1440),
                new XAttribute(W + "header", 720), new XAttribute(W + "footer", 720), new XAttribute(W + "gutter", 0))));
        return new XDocument(new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(W + "document", new XAttribute(XNamespace.Xmlns + "w", W), body));
    }

    private static void Add(ZipArchive zip, string name, string content)
    {
        var e = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var s = e.Open();
        var bytes = new UTF8Encoding(false).GetBytes(content);
        s.Write(bytes, 0, bytes.Length);
    }

    private static string Core(string title) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        new XElement(XName.Get("coreProperties", "http://schemas.openxmlformats.org/package/2006/metadata/core-properties"),
            new XAttribute(XNamespace.Xmlns + "cp", "http://schemas.openxmlformats.org/package/2006/metadata/core-properties"),
            new XAttribute(XNamespace.Xmlns + "dc", "http://purl.org/dc/elements/1.1/"),
            new XElement(XName.Get("title", "http://purl.org/dc/elements/1.1/"), title)).ToString(SaveOptions.DisableFormatting);

    private const string ContentTypes =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
        "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
        "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
        "<Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/>" +
        "<Override PartName=\"/word/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml\"/>" +
        "<Override PartName=\"/docProps/core.xml\" ContentType=\"application/vnd.openxmlformats-package.core-properties+xml\"/>" +
        "</Types>";

    private const string RootRels =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
        "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/>" +
        "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties\" Target=\"docProps/core.xml\"/>" +
        "</Relationships>";

    private const string DocRels =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
        "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
        "</Relationships>";

    // Calibri 14 pt, single spacing with no space after paragraphs, like the hand-made sheets.
    private const string Styles =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<w:styles xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\">" +
        "<w:docDefaults><w:rPrDefault><w:rPr><w:rFonts w:ascii=\"Calibri\" w:hAnsi=\"Calibri\" w:cs=\"Calibri\" w:eastAsia=\"Calibri\"/>" +
        "<w:sz w:val=\"28\"/><w:szCs w:val=\"28\"/><w:lang w:val=\"en-US\"/></w:rPr></w:rPrDefault>" +
        "<w:pPrDefault><w:pPr><w:spacing w:after=\"0\" w:line=\"240\" w:lineRule=\"auto\"/></w:pPr></w:pPrDefault></w:docDefaults>" +
        "<w:style w:type=\"paragraph\" w:default=\"1\" w:styleId=\"Normal\"><w:name w:val=\"Normal\"/><w:qFormat/></w:style>" +
        "</w:styles>";
}
