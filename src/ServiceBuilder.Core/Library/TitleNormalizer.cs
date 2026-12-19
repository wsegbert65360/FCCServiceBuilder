using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ServiceBuilder.Core.Library;

/// <summary>
/// Turns sheet titles and library file names into one comparable form
/// (lower case, ASCII-ish words separated by single spaces) and reads the verse note
/// and the "p" (progress bar) marker from file names.
/// </summary>
public static class TitleNormalizer
{
    private const string NumList = @"\d+(?:\s*[,.\-]\s*\d+)*";

    private static readonly Regex TrailingHymnNumber = new(@"\s*#\s*\d+\s*$", RegexOptions.Compiled);
    // A parenthesised group and, glued to its ")", a "p" marker that is not the start of a word.
    private static readonly Regex ParenGroup = new(@"\([^)]*\)(?:p(?![\p{L}\d]))?", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex LeadingOne = new(@"^1(?=[\p{L}\s])\s*", RegexOptions.Compiled);
    private static readonly Regex SpecialPhrase = new(@"\bfor (?:the )?(?:end|beginning) of church\b", RegexOptions.Compiled);

    private static readonly Regex Ordinal = new(@"(\d+)\s*(?:st|nd|rd|th)\s+verse", RegexOptions.Compiled);
    private static readonly Regex PrefixList = new(@"(?<![\p{L}])(?:vs|vrs|v|verses?)\.?\s*(" + NumList + ")", RegexOptions.Compiled);
    private static readonly Regex SuffixList = new("(" + NumList + @")\s*(?:vs|vrs|verses?)(?![\p{L}])", RegexOptions.Compiled);
    private static readonly Regex BareList = new(@"^\s*(" + NumList + @")\s*p?\s*$", RegexOptions.Compiled);

    private static readonly Regex PMarkerAfterDigit = new(@"(?<=\d\s?)p(?![\p{L}\d])", RegexOptions.Compiled);
    private static readonly Regex PMarkerAtEnd = new(@"(?<![\p{L}\d])p\s*$", RegexOptions.Compiled);

    /// <summary>Normalises a title written on the service sheet: "Here at Thy Table, Lord #384" → "here at thy table lord".</summary>
    public static string NormalizeSheetTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return "";
        string t = TrailingHymnNumber.Replace(title.Trim(), "");
        t = ParenGroup.Replace(t, " ");
        return Core(t);
    }

    /// <summary>Normalises a library file name (no extension): parentheses, the p marker and an opener "1" are dropped.</summary>
    public static string NormalizeFileTitle(string fileNameWithoutExtension)
    {
        if (string.IsNullOrWhiteSpace(fileNameWithoutExtension)) return "";
        string t = fileNameWithoutExtension.Trim();
        t = ParenGroup.Replace(t, " ");
        t = LeadingOne.Replace(t.TrimStart(), "");
        string n = Core(t);
        n = SpecialPhrase.Replace(n, " ");
        return Collapse(n);
    }

    /// <summary>
    /// Reads the verse note from a file name, e.g. "Crown Him (vs 1,3)" → ("vs 1,3", 2, false).
    /// The p marker is true for "(vs 1,2p)", "(vs1,2)p", "(1vs)p" and "(with progress bar)".
    /// </summary>
    public static (string? note, int? count, bool progressBar) ParseVerseNote(string fileNameWithoutExtension)
    {
        string name = fileNameWithoutExtension ?? "";
        bool progress = name.Contains("progress bar", StringComparison.OrdinalIgnoreCase);

        foreach (Match m in Regex.Matches(name, @"\(([^)]*)\)(p(?![\p{L}\d]))?", RegexOptions.IgnoreCase))
        {
            string inner = m.Groups[1].Value;
            int? count = ParseCount(inner.ToLowerInvariant());
            if (count is null) continue;

            bool innerP = PMarkerAfterDigit.IsMatch(inner) || PMarkerAtEnd.IsMatch(inner);
            string note = PMarkerAfterDigit.Replace(inner, "");
            note = PMarkerAtEnd.Replace(note, "").Trim();
            return (note.Length == 0 ? null : note, count, progress || innerP || m.Groups[2].Success);
        }
        return (null, null, progress);
    }

    /// <summary>
    /// The verse numbers a note names, e.g. "verse 1,3" or "vs 1,3" gives {1,3}; "vs 1-3" gives {1,2,3}; "1 and 4" gives {1,4}.
    /// Null when the note does not name verses ("chorus only", "2 verses", "not in hymnal", empty).
    /// </summary>
    public static IReadOnlySet<int>? ParseVerseSet(string? note)
    {
        if (string.IsNullOrWhiteSpace(note)) return null;
        string s = note.Trim().ToLowerInvariant();
        bool hadPrefix = false;
        var pm = Regex.Match(s, @"^(?:vs|vss|verses?|v)(?![a-z])\.?\s*");
        if (pm.Success) { hadPrefix = true; s = s[pm.Length..]; }
        else
        {
            var sm = Regex.Match(s, @"\s*(?:vs|verses?)\.?$");
            if (sm.Success) s = s[..sm.Index];
            if (sm.Success && int.TryParse(s.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out _)) return null; // "2 verses" is a count
            hadPrefix = sm.Success;
        }
        s = Regex.Replace(s, @"\band\b|&", ",");
        s = Regex.Replace(s, @"(?<=\d)p\b", "");
        if (!Regex.IsMatch(s, @"^[\d\s,.\-]+$")) return null;
        var set = new SortedSet<int>();
        foreach (string part in s.Split(new[] { ',', '.', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int dash = part.IndexOf('-');
            if (dash > 0 && int.TryParse(part[..dash], out int a) && int.TryParse(part[(dash + 1)..], out int b))
            {
                if (b < a) (a, b) = (b, a);
                for (int i = a; i <= b && i - a < 200; i++) set.Add(i);
            }
            else if (int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out int v)) set.Add(v);
        }
        if (set.Count == 0) return null;
        if (!hadPrefix && set.Count < 2) return null; // a bare lone number is not clearly a verse
        return set;
    }

    private static int? ParseCount(string s)
    {
        Match m = Ordinal.Match(s);
        if (m.Success) return 1;

        m = PrefixList.Match(s);
        if (m.Success) return CountList(m.Groups[1].Value);

        m = SuffixList.Match(s);
        if (m.Success)
        {
            string list = m.Groups[1].Value;
            // "2 verses" / "1vs": a lone number is the count itself; "1,2 vs" and "1-3vs" are verse lists.
            if (int.TryParse(list.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int n)) return n;
            return CountList(list);
        }

        m = BareList.Match(s);
        if (m.Success) return CountList(m.Groups[1].Value);
        return null;
    }

    private static int CountList(string list)
    {
        var verses = new HashSet<int>();
        foreach (string part in list.Split(new[] { ',', '.' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string p = part.Trim();
            int dash = p.IndexOf('-');
            if (dash > 0 && int.TryParse(p[..dash].Trim(), out int a) && int.TryParse(p[(dash + 1)..].Trim(), out int b))
            {
                if (b < a) (a, b) = (b, a);
                for (int i = a; i <= b && i - a < 200; i++) verses.Add(i);
            }
            else if (int.TryParse(p, out int v)) verses.Add(v);
        }
        return Math.Max(1, verses.Count);
    }

    /// <summary>Accent folding, "&amp;" → "and", apostrophes removed, other punctuation → space, lower case.</summary>
    private static string Core(string s)
    {
        string d = s.Replace("&", " and ").Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (char c in d)
        {
            if (c is '\'' or '\u2019' or '\u2018' or '\u02BC' or '`' or '\u00B4') continue;
            UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(c);
            if (cat == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }
        return Collapse(sb.ToString());
    }

    private static string Collapse(string s) =>
        string.Join(' ', s.Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
