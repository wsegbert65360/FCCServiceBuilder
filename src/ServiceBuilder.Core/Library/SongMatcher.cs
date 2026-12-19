using System.Globalization;
using ServiceBuilder.Core.Sheet;

namespace ServiceBuilder.Core.Library;

/// <summary>Matches sheet song titles to library files. Deterministic: no randomness, no network.</summary>
public sealed class SongMatcher
{
    private sealed record Item(LibraryEntry Entry, string[] Words, string[] SortedDistinct);

    private readonly LibraryIndex _index;
    private readonly ISongMemoryLookup? _memory;
    private readonly List<Item> _items;
    private readonly Dictionary<string, LibraryEntry> _byPath;

    private const double TieWindow = 0.01;

    public SongMatcher(LibraryIndex index, ISongMemoryLookup? memory = null)
    {
        _index = index;
        _memory = memory;
        _items = index.Entries.Select(e =>
        {
            string[] words = Split(e.NormTitle);
            return new Item(e, words, words.Distinct().OrderBy(w => w, StringComparer.Ordinal).ToArray());
        }).ToList();
        _byPath = new Dictionary<string, LibraryEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (LibraryEntry e in index.Entries) _byPath.TryAdd(e.FullPath, e);
    }

    public MatchResult Match(SongLine song)
    {
        string norm = TitleNormalizer.NormalizeSheetTitle(song.Title);

        // 1-2. Remembered choices.
        if (_memory is not null)
        {
            if (song.HymnNumber is int hymn && ResolveRemembered(_memory.FindByHymn(hymn)) is { } byHymn)
                return Remembered(byHymn, $"remembered (#{hymn})");
            if (norm.Length > 0 && ResolveRemembered(_memory.FindByTitle(norm)) is { } byTitle)
                return Remembered(byTitle, "remembered (title)");
        }

        if (norm.Length == 0)
            return new MatchResult { Kind = MatchKind.NotFound, Reason = "empty title" };

        string[] qWords = Split(norm);
        Comparison<LibraryEntry> tie = TieBreaker(song.Role == SongRole.Closing);

        // Score everything.
        var scored = new List<(Item item, double score, int stage)>(_items.Count); // stage: 0 exact, 1 prefix, 2 fuzzy
        foreach (Item it in _items)
        {
            if (it.Entry.NormTitle == norm) { scored.Add((it, 1.0, 0)); continue; }
            double? prefix = PrefixScore(qWords, it.Words);
            if (prefix is double ps) { scored.Add((it, ps, 1)); continue; }
            scored.Add((it, Fuzzy(norm, qWords, it), 2));
        }

        int topStage = scored.Count == 0 ? 2 : scored.Min(s => s.stage);
        var pool = scored.Where(s => s.stage == topStage).ToList();
        List<(Item item, double score, int stage)> ranked = Rank(scored, tie);

        if (pool.Count == 0)
            return new MatchResult { Kind = MatchKind.NotFound, Reason = "library is empty" };

        double top = pool.Max(s => s.score);

        if (topStage == 2 && top < 0.80)
        {
            return new MatchResult
            {
                Kind = MatchKind.NotFound,
                Candidates = ranked.Take(5).Select(r => new MatchCandidate(r.item.Entry, r.score)).ToList(),
                Reason = $"no match scored 0.80 or more (best {top.ToString("0.00", CultureInfo.InvariantCulture)})",
            };
        }

        // Entries within the tie window of the best score, best tie-break first.
        var group = pool.Where(s => s.score >= top - TieWindow).OrderBy(s => s.item.Entry, Comparer<LibraryEntry>.Create(tie)).ToList();
        LibraryEntry best = group[0].item.Entry;

        MatchKind kind;
        string reason;
        if (topStage == 0) { kind = MatchKind.Exact; reason = "exact title match"; }
        else if (topStage == 1) { kind = MatchKind.Close; reason = $"title starts with \"{best.NormTitle}\" or the other way round"; }
        else if (top >= 0.95) { kind = MatchKind.Exact; reason = $"fuzzy match {Fmt(top)}"; }
        else { kind = MatchKind.Close; reason = $"close match {Fmt(top)}"; }

        // Verse versions (D10): look at the top-scoring files with the same title as Best.
        var sameTitle = group.Select(g => g.item.Entry).Where(e => e.NormTitle == best.NormTitle).ToList();
        var counts = sameTitle.Select(e => e.VerseCount).Distinct().ToList();
        bool needsChoice = false;
        var wanted = TitleNormalizer.ParseVerseSet(song.Note);
        var verseMatches = wanted is null ? new List<LibraryEntry>()
            : sameTitle.Where(e => TitleNormalizer.ParseVerseSet(e.VerseNote) is { } have && have.SetEquals(wanted)).ToList();
        if (verseMatches.Count > 0)
        {
            // The sheet names the verses ("verse 1,3"): use the version with those verses; no choice needed.
            best = verseMatches.OrderBy(e => e, Comparer<LibraryEntry>.Create(tie)).First();
            reason += $"; verses {song.Note} match";
        }
        else if (counts.Count > 1)
        {
            if (counts.Contains(2))
            {
                best = sameTitle.Where(e => e.VerseCount == 2).OrderBy(e => e, Comparer<LibraryEntry>.Create(tie)).First();
                reason += $"; chose the 2-verse version of {counts.Count} verse versions";
            }
            else
            {
                needsChoice = true;
                kind = MatchKind.Close;
                reason = $"{counts.Count} verse versions — pick one";
            }
        }

        // Candidates: the chosen file first, then the rest in rank order.
        var cands = new List<MatchCandidate>();
        double bestScore = scored.First(s => ReferenceEquals(s.item.Entry, best)).score;
        cands.Add(new MatchCandidate(best, bestScore));
        foreach (var r in ranked)
        {
            if (cands.Count >= 10) break;
            if (ReferenceEquals(r.item.Entry, best)) continue;
            cands.Add(new MatchCandidate(r.item.Entry, r.score));
        }

        return new MatchResult { Kind = kind, Best = best, Candidates = cands, NeedsChoice = needsChoice, Reason = reason };
    }

    /// <summary>Ranks the whole index against free text, for the manual picker.</summary>
    public IReadOnlyList<MatchCandidate> Search(string query, int max = 20)
    {
        string norm = TitleNormalizer.NormalizeSheetTitle(query);
        if (norm.Length == 0 || max <= 0) return Array.Empty<MatchCandidate>();
        string[] qWords = Split(norm);
        Comparison<LibraryEntry> tie = TieBreaker(false);

        var scored = new List<(Item item, double score, int stage)>();
        foreach (Item it in _items)
        {
            double s;
            if (it.Entry.NormTitle == norm) s = 1.0;
            else
            {
                s = Fuzzy(norm, qWords, it);
                if (PrefixScore(qWords, it.Words) is double ps) s = Math.Max(s, ps);
                if (AllTokensPrefix(qWords, it.Words)) s = Math.Max(s, 0.90 + 0.05 * Math.Min(1.0, (double)qWords.Length / it.Words.Length));
            }
            if (s >= 0.5) scored.Add((it, s, 0));
        }
        return Rank(scored, tie).Take(max).Select(r => new MatchCandidate(r.item.Entry, r.score)).ToList();
    }

    // ---- helpers ----

    private LibraryEntry? ResolveRemembered(string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (_byPath.TryGetValue(path, out LibraryEntry? e)) return e;
        // A remembered file that exists but is outside the scanned folders: still honour it.
        return LibraryIndex.CreateEntry(path, LibraryFolderKind.Other);
    }

    private static MatchResult Remembered(LibraryEntry e, string reason) => new()
    {
        Kind = MatchKind.Remembered,
        Best = e,
        Candidates = new[] { new MatchCandidate(e, 1.0) },
        NeedsChoice = false,
        Reason = reason,
    };

    private static List<(Item item, double score, int stage)> Rank(
        List<(Item item, double score, int stage)> scored, Comparison<LibraryEntry> tie)
    {
        var cmp = Comparer<LibraryEntry>.Create(tie);
        return scored
            .OrderBy(s => s.stage)
            .ThenByDescending(s => Math.Round(s.score / TieWindow))   // equal within ~0.01
            .ThenBy(s => s.item.Entry, cmp)
            .ThenByDescending(s => s.score)
            .ToList();
    }

    /// <summary>Main before Choir before Other; p version first; non-special first (special first for a closing song); shorter name; ordinal.</summary>
    private static Comparison<LibraryEntry> TieBreaker(bool closing) => (a, b) =>
    {
        int c = FolderRank(a.Folder).CompareTo(FolderRank(b.Folder));
        if (c != 0) return c;
        c = b.IsProgressBar.CompareTo(a.IsProgressBar);
        if (c != 0) return c;
        c = closing ? b.IsSpecial.CompareTo(a.IsSpecial) : a.IsSpecial.CompareTo(b.IsSpecial);
        if (c != 0) return c;
        c = a.FileName.Length.CompareTo(b.FileName.Length);
        if (c != 0) return c;
        return string.CompareOrdinal(a.FullPath, b.FullPath);
    };

    private static int FolderRank(LibraryFolderKind k) => k switch
    {
        LibraryFolderKind.Main => 0,
        LibraryFolderKind.Choir => 1,
        _ => 2,
    };

    private static string Fmt(double d) => d.ToString("0.00", CultureInfo.InvariantCulture);

    private static string[] Split(string s) => s.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Whole-word prefix, either way, of at least 2 words on the shorter side. Score stays below 0.95.</summary>
    private static double? PrefixScore(string[] q, string[] f)
    {
        string[] shorter = q.Length <= f.Length ? q : f;
        string[] longer = q.Length <= f.Length ? f : q;
        if (shorter.Length < 2 || shorter.Length == longer.Length) return null;
        for (int i = 0; i < shorter.Length; i++)
            if (shorter[i] != longer[i]) return null;
        return 0.85 + 0.09 * shorter.Length / longer.Length;
    }

    private static bool AllTokensPrefix(string[] q, string[] words)
    {
        foreach (string t in q)
        {
            bool found = false;
            foreach (string w in words)
                if (w.StartsWith(t, StringComparison.Ordinal)) { found = true; break; }
            if (!found) return false;
        }
        return true;
    }

    private static double Fuzzy(string norm, string[] qWords, Item it) =>
        Math.Max(TokenSetRatio(qWords, it.SortedDistinct), JaroWinkler(norm, it.Entry.NormTitle) * LengthFactor(norm, it.Entry.NormTitle));

    /// <summary>Jaro-Winkler forgives extra words, so scale it down when the lengths differ a lot ("joy" vs "joy to the world").</summary>
    private static double LengthFactor(string a, string b)
    {
        double ratio = (double)Math.Min(a.Length, b.Length) / Math.Max(1, Math.Max(a.Length, b.Length));
        return Math.Min(1.0, ratio / 0.8);
    }

    /// <summary>Token-set ratio: shared words first, then the rest of each side, compared as strings (1 - edit distance / length).</summary>
    internal static double TokenSetRatio(string[] qWords, string[] sortedDistinctFile)
    {
        string[] a = qWords.Distinct().OrderBy(w => w, StringComparer.Ordinal).ToArray();
        var inter = a.Intersect(sortedDistinctFile).OrderBy(w => w, StringComparer.Ordinal).ToArray();
        var restA = a.Except(inter).OrderBy(w => w, StringComparer.Ordinal);
        var restB = sortedDistinctFile.Except(inter).OrderBy(w => w, StringComparer.Ordinal);
        string t1 = string.Join(' ', inter.Concat(restA));
        string t2 = string.Join(' ', inter.Concat(restB));
        if (t1.Length == 0 && t2.Length == 0) return 0;
        int max = Math.Max(t1.Length, t2.Length);
        return 1.0 - (double)Levenshtein(t1, t2) / max;
    }

    internal static int Levenshtein(string a, string b)
    {
        if (a.Length == 0) return b.Length;
        if (b.Length == 0) return a.Length;
        var prev = new int[b.Length + 1];
        var cur = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) prev[j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
            }
            (prev, cur) = (cur, prev);
        }
        return prev[b.Length];
    }

    internal static double JaroWinkler(string s1, string s2)
    {
        if (s1.Length == 0 || s2.Length == 0) return 0;
        if (s1 == s2) return 1;
        int window = Math.Max(0, Math.Max(s1.Length, s2.Length) / 2 - 1);
        var m1 = new bool[s1.Length];
        var m2 = new bool[s2.Length];
        int matches = 0;
        for (int i = 0; i < s1.Length; i++)
        {
            int lo = Math.Max(0, i - window), hi = Math.Min(s2.Length - 1, i + window);
            for (int j = lo; j <= hi; j++)
            {
                if (m2[j] || s1[i] != s2[j]) continue;
                m1[i] = m2[j] = true;
                matches++;
                break;
            }
        }
        if (matches == 0) return 0;
        int k = 0, trans = 0;
        for (int i = 0; i < s1.Length; i++)
        {
            if (!m1[i]) continue;
            while (!m2[k]) k++;
            if (s1[i] != s2[k]) trans++;
            k++;
        }
        double m = matches;
        double jaro = (m / s1.Length + m / s2.Length + (m - trans / 2.0) / m) / 3.0;
        if (jaro <= 0.7) return jaro;
        int prefix = 0;
        while (prefix < 4 && prefix < s1.Length && prefix < s2.Length && s1[prefix] == s2[prefix]) prefix++;
        return jaro + prefix * 0.1 * (1 - jaro);
    }
}
