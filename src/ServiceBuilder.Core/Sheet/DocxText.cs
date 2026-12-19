using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace ServiceBuilder.Core.Sheet;

/// <summary>Reads the paragraphs of a .docx as plain text. Needs no Word and no extra packages.</summary>
public static class DocxText
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace Mc = "http://schemas.openxmlformats.org/markup-compatibility/2006";
    private static readonly Regex SpaceRuns = new(@"[ \t]+", RegexOptions.Compiled);

    /// <summary>
    /// Every paragraph under w:body in document order (table cells included). Soft line breaks become "\n",
    /// tabs become a space, NBSP becomes a space, runs of spaces collapse, each line is trimmed.
    /// Empty paragraphs are kept as "".
    /// </summary>
    /// <exception cref="InvalidDataException">The file is not a readable .docx.</exception>
    public static List<string> ReadParagraphs(string docxPath)
    {
        XDocument doc;
        try
        {
            using var fs = new FileStream(docxPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Read);
            var entry = zip.GetEntry("word/document.xml")
                ?? throw new InvalidDataException($"\"{Path.GetFileName(docxPath)}\" is not a Word document (word/document.xml is missing).");
            using var xs = entry.Open();
            doc = XDocument.Load(xs);
        }
        catch (InvalidDataException ex) when (ex.Message.Contains("is not a Word document"))
        {
            throw;
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException($"\"{Path.GetFileName(docxPath)}\" is not a valid .docx file: {ex.Message}", ex);
        }
        catch (XmlException ex)
        {
            throw new InvalidDataException($"\"{Path.GetFileName(docxPath)}\" has a damaged document.xml: {ex.Message}", ex);
        }

        var body = doc.Root?.Element(W + "body")
            ?? throw new InvalidDataException($"\"{Path.GetFileName(docxPath)}\" is not a Word document (no w:body).");

        var result = new List<string>();
        foreach (var p in body.Descendants(W + "p"))
        {
            // A text box is stored twice (mc:Choice and mc:Fallback); read only one copy.
            if (p.Ancestors(Mc + "Fallback").Any()) continue;
            var sb = new StringBuilder();
            AppendRuns(p, sb);
            result.Add(Normalize(sb.ToString()));
        }
        return result;
    }

    private static void AppendRuns(XElement parent, StringBuilder sb)
    {
        foreach (var e in parent.Elements())
        {
            var name = e.Name;
            if (name == W + "p") continue;                 // nested paragraph (text box): visited on its own
            if (name == W + "t") sb.Append(e.Value);
            else if (name == W + "tab") sb.Append(' ');
            else if (name == W + "br" || name == W + "cr") sb.Append('\n');
            else if (name == W + "noBreakHyphen") sb.Append('-');
            else if (name == W + "pPr" || name == W + "rPr") continue;
            else AppendRuns(e, sb);
        }
    }

    private static string Normalize(string s)
    {
        s = s.Replace('\u00A0', ' ').Replace("\r\n", "\n").Replace('\r', '\n');
        s = SpaceRuns.Replace(s, " ");
        var lines = s.Split('\n');
        for (int i = 0; i < lines.Length; i++) lines[i] = lines[i].Trim();
        return string.Join("\n", lines).Trim('\n');
    }
}
