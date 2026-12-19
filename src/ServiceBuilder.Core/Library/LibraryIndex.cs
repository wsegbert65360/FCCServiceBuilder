namespace ServiceBuilder.Core.Library;

/// <summary>A folder to scan for the library.</summary>
public sealed record LibraryFolder(string Path, LibraryFolderKind Kind, bool Recursive, bool IncludeAudio);

/// <summary>All playable files found in the library folders, sorted by path.</summary>
public sealed class LibraryIndex
{
    private static readonly HashSet<string> VideoImage = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mov", ".wmv", ".mkv", ".jpg", ".jpeg", ".png", ".bmp", ".gif" };
    private static readonly HashSet<string> Audio = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".wav", ".flac", ".wma", ".m4a" };

    private static readonly string[] SpecialPhrases =
        { "for end of church", "for beginning of church", "for the end of church" };

    public IReadOnlyList<LibraryEntry> Entries { get; }

    private LibraryIndex(List<LibraryEntry> entries) => Entries = entries;

    /// <summary>Builds an index from in-memory entries (used by tests). Sorted and de-duplicated by path.</summary>
    public static LibraryIndex FromEntries(IEnumerable<LibraryEntry> entries)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<LibraryEntry>();
        foreach (LibraryEntry e in entries)
            if (seen.Add(e.FullPath)) list.Add(e);
        list.Sort((a, b) => string.Compare(a.FullPath, b.FullPath, StringComparison.OrdinalIgnoreCase));
        return new LibraryIndex(list);
    }

    /// <summary>Scans the folders. Missing folders are skipped without an error.</summary>
    public static LibraryIndex Build(IEnumerable<LibraryFolder> folders)
    {
        var results = new List<LibraryEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (LibraryFolder f in folders)
        {
            if (string.IsNullOrWhiteSpace(f.Path) || !Directory.Exists(f.Path)) continue;
            Scan(new DirectoryInfo(f.Path), f.Kind, f, results, seen);
        }
        return FromEntries(results);
    }

    /// <summary>Makes an entry for one file path (no disk access).</summary>
    public static LibraryEntry CreateEntry(string fullPath, LibraryFolderKind kind)
    {
        string name = System.IO.Path.GetFileName(fullPath);
        string stem = System.IO.Path.GetFileNameWithoutExtension(fullPath);
        var (note, count, p) = TitleNormalizer.ParseVerseNote(stem);
        return new LibraryEntry(fullPath, TitleNormalizer.NormalizeFileTitle(stem), note, count, p, kind, IsSpecialName(name));
    }

    private static bool IsSpecialName(string fileName)
    {
        if (fileName.Length >= 2 && fileName[0] == '1' && (char.IsLetter(fileName[1]) || fileName[1] == ' ')) return true;
        foreach (string phrase in SpecialPhrases)
            if (fileName.Contains(phrase, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static void Scan(DirectoryInfo dir, LibraryFolderKind kind, LibraryFolder root,
        List<LibraryEntry> results, HashSet<string> seen)
    {
        IEnumerable<FileInfo> files;
        try { files = dir.EnumerateFiles().ToList(); }
        catch (Exception) { return; }

        foreach (FileInfo file in files)
        {
            if (IsHiddenOrSystem(file.Attributes) || file.Name.StartsWith('.')) continue;
            if (file.Name.Contains(".sync-conflict-", StringComparison.OrdinalIgnoreCase)) continue;
            string ext = file.Extension;
            bool ok = VideoImage.Contains(ext) || (root.IncludeAudio && Audio.Contains(ext));
            if (!ok) continue;
            if (!seen.Add(file.FullName)) continue;
            results.Add(CreateEntry(file.FullName, kind));
        }

        if (!root.Recursive) return;

        IEnumerable<DirectoryInfo> subs;
        try { subs = dir.EnumerateDirectories().ToList(); }
        catch (Exception) { return; }

        foreach (DirectoryInfo sub in subs)
        {
            if (IsHiddenOrSystem(sub.Attributes)) continue;
            if (sub.Name.Equals("FCC Music Library", StringComparison.OrdinalIgnoreCase)) continue; // must be added explicitly
            LibraryFolderKind subKind = kind;
            if (kind == LibraryFolderKind.Main && sub.Name.Equals("choir songs", StringComparison.OrdinalIgnoreCase))
                subKind = LibraryFolderKind.Choir;
            Scan(sub, subKind, root, results, seen);
        }
    }

    private static bool IsHiddenOrSystem(FileAttributes a) =>
        (a & (FileAttributes.Hidden | FileAttributes.System)) != 0;
}
