# Service Builder: plan for a Church Display companion program

Status: **plan only, nothing built yet.** Written 2026-12-19 after studying the January 2027 sheet,
the lyrics library, ChurchDisplayApp (v1.4.x, `main` @ 91d5060), and the existing Call to Worship tooling.

Working name: **FCC Service Builder** (`ServiceBuilder.exe`). It lives in its own folder, `C:\Projects\FCCServiceBuilder` (next to `ChurchDisplayApp` and `CTW`).

---

## 1. What it does

1. Open a monthly service sheet (`.docx`).
2. Find each dated service, its Call to Worship (CTW), and its songs (Praise, Prayer, Communion,
   Invitation, Closing).
3. Draw each CTW as a 1920×1080 JPEG, the same way the current Call to Worship Maker does.
4. Match each song title to a lyric video in `FCC Sync Folder\Church lyrics`, and remember the choices.
5. Let the operator check and fix the matches, then save one `.cdplaylist` per Sunday into
   `FCC Sync Folder\Church Service Order`, in the order the church already uses.

It never uses AI and never touches the network. It is a separate exe from Church Display; the only
thing the two share is the playlist file format.

---

## 2. What I found

### 2.1 The service sheet (`January 2027.docx`)

- **Plain paragraphs only**: no tables, no list numbering, no content controls. There is one
  `word/document.xml`, with no headers, footers or footnotes worth reading.
- Paragraph styles and bold **are not reliable**. Some Leader/People lines use `BODYCOPYBOLD`, some have no
  style, and bold switches on and off between lines. **Parse the text, not the formatting.**
- The layout is the same in every block:

  ```
  January 3, 2027                         <- date heading
  Sermon:  Kindness: Show Kindness
  Scripture:  Matthew 25:31-46
  Praise:  Crown Him With Many Crowns #234
  Prayer:  Help Us Accept Each Other #487
  Communion:  Here at Thy Table, Lord #384
  Invitation:  Take My Life and Let It Be #609
  Children Sermon:  Jesus Glasses
  Call to Worship:
  Leader: ...
  People: ...
  ```
- Quirks the parser has to handle (all of them are in this sheet):
  - The first line is a title, not a service: `January 2027 worksheet-updated 12/17/2026`.
  - There is a double space after the colon, and sometimes no space (`Sermon: Who Am I…`).
  - The hymn number is optional: `#234` on most songs, missing on `10,000 Reasons`, `The Table`,
    `Amazing Love` and `Love Divine All Love Excelling`.
  - **Two speakers in one paragraph** (Jan 3: `People: … Leader: Let our worship…`).
  - **Soft line breaks (`w:br`) inside one paragraph** that join People and Leader lines (Jan 10).
  - Blank paragraphs, and paragraphs holding a single space, inside the CTW block (Jan 24, Jan 31).
  - Smart punctuation: `’` and `—` (`God’s`, `good—for one another`). Keep it as it is for the CTW image.
    Change it to ASCII only for song matching.
  - **The closing song is written once, at the end of the month, with no colon**:
    `Closing Song Go Now in Peace`. It belongs to every service that month unless a service names
    its own closing song.
  - Spelling mistakes in the source (`compaasion`, `Cang`). Copy them exactly as written. The CTW is the sheet's text.
- The existing Call to Worship Maker script already handles most of this. It is the parser to port
  (§2.4).

**What the sheet holds for January 2027** (5 services, 21 song lines):

| Date  | Praise | Prayer | Communion | Invitation |
|-------|--------|--------|-----------|------------|
| Jan 3  | Crown Him With Many Crowns #234 | Help Us Accept Each Other #487 | Here at Thy Table, Lord #384 | Take My Life and Let It Be #609 |
| Jan 10 | Joyful Joyful We Adore Thee #2 | I Am Thine O Lord #601 | Bread of the World In Mercy Broken #387 | 10,000 Reasons |
| Jan 17 | Great Is Thy Faithfulness #86 | Take Time to Be Holy #572 | The Table | Take My Life #609 |
| Jan 24 | Jesus Thou Joy of Loving Hearts #101 | Near to the Heart of God #581 | Amazing Love | My Jesus I Love Thee #349 |
| Jan 31 | Love Divine All Love Excelling | My Faith Looks Up To Thee #576 | Draw Us In the Spirit's Tether #392 | O Love That Will Not Let Me Go #540 |

Closing song for the whole month: Go Now in Peace.

### 2.2 The lyrics library (`FCC Sync Folder\Church lyrics`)

- These are **not text lyric files**. They are **lyric videos**. The folder holds about 326 files at the top level
  (mostly `.mp4`, some `.mov`), `choir songs\` (178 files, choir and contemporary songs), and
  `FCC Music Library\` (492 files, mostly `.mp3` accompaniment tracks, plus `Tags.xml`,
  `Song Titles for Church Music.docx` and a stray `.aup`). There is also an exe, `.ini` files and `.DS_Store`
  that should be ignored.
- File names follow this pattern: `<Title> (<verses>)<p?>.mp4`, for example `Crown him with many Crowns (vs 1,3).mp4`,
  `Bread of the World, in Mercy Broken (vs 1,2p).mp4`, `The Table (1vs)p.mp4`,
  `Great is thy Faithfulness (vs1.2).mp4`.
  - The verse note is written many ways: `(vs 1,2)`, `(vs1,2)`, `(Vs 1,2)`, `(2 verses)`, `(1vs)`, `(1,5)`,
    `(vs 1-3)`.
  - Many hymns have a **plain and a `p` version** (`…(vs 1,2).mp4` and `…(vs 1,2p).mp4`). `p` probably means
    "with progress bar", since `add_progress_bar.exe` is in the sync folder. The user confirmed this: `p` = progress bar, and the `p` version is preferred (D3).
  - A leading `1` marks a fixed opener or closer: `1Doxology.mp4`, `1Gloria Patri.mp4`,
    `1Go Now in Peace (for end of church faster version).mov`.
  - There are spelling mistakes in the file names: `Angles We Have Heard`, `Draw us in the Spirts tether`, `O Love That Wilt Not`,
    `Jesus, Though Joy`, `Love Devine, All Loves`, `In the Buld`. **Fuzzy matching is a must.**
  - Syncthing conflict copies (`*.sync-conflict-20261106-…mp4`) need to be left out.
  - **No file name has a hymn number.**
- I tried a quick prototype on the January sheet: normalised titles (parentheses stripped, leading `1` removed, punctuation folded,
  case folded) plus a similarity ratio:
  - **20 of 21** score ≥ 0.95 against the right video.
  - `Take My Life and Let It Be #609` scores only 0.63 against `Take My Life (vs1,3).mp4`, because the sheet title is longer than the
    file title. A "file title is a whole-word prefix of the sheet title" rule fixes it. Remembering the hymn number also fixes it,
    because Jan 17 lists the same `#609` as just `Take My Life`.
  - Ties: `Here At Thy Table Lord (vs1,2)` and `(vs1,2p)` both score 1.00. The same goes for Bread of the World, Draw Us,
    and `Amazing Love (1 min 40 sec).mp4` vs `choir songs\Amazing Love.mp4`. These need a tie-break rule or a pick from the operator.
  - Near-duplicates to watch for: `My Jesus I Love Thee` vs `Jy Jesus I Love Thee` (a misspelt duplicate file).

### 2.3 Church Display's playlist format (`.cdplaylist`)

Source: `ChurchDisplayApp\Services\PlaylistManager.cs`, `Models\MediaConstants.cs`.

```json
{
  "version": 2,
  "items": [
    { "fullPath": "C:\\…\\Church lyrics\\Crown him with many Crowns (vs 1,3).mp4",
      "relativePath": "..\\Church lyrics\\Crown him with many Crowns (vs 1,3).mp4",
      "volume": 1 }
  ]
}
```

- The playlist is **UTF-8 JSON** with `WriteIndented`. Each item has `fullPath` (absolute), `relativePath` (relative to the
  playlist's folder; leave it out if the file is on another drive) and `volume` (0.0 to 1.0).
- **A playlist item can only be a media file.** There are no text or lyrics slide types. Allowed extensions:
  images `.jpg .jpeg .png .bmp .gif`, video `.mp4 .mov .wmv .mkv`, audio `.mp3 .wav .flac .wma .m4a`.
  So the CTW **has to be an image file** (this is what the church already does: `Call to Worship\2026-12-13 Call to Worship.jpg`).
- What the loader does: it refuses `version` > 2. It accepts a bare array of path strings (the legacy format). If `fullPath` is missing, it tries
  `relativePath`. Items whose files are missing are kept but marked missing. Unknown extensions are dropped.
- Saving: the app writes atomically and keeps a `.bak`. The companion should do the same: write a temp file, then replace.
- The installer now registers `.cdplaylist` with Explorer, so a saved file opens in Church Display with a double-click.

### 2.4 The existing "build service" feature (Service Elements)

Source: `ServiceElementsWindow.xaml.cs`, `Models\ServiceSlot.cs`, `AppSettings.cs`; user settings in
`%APPDATA%\ChurchDisplayApp\settings.json`.

- It is an ordered list of **slots** (`Id`, `DisplayName`, `FilePath`, `IsSticky`, `LastUsedFolder`, `DefaultVolume`).
  **Make Service** adds every filled slot to the playlist in slot order.
- **"Remembering"** = the per-slot **Remember** checkbox (`IsSticky`). A sticky slot keeps its file between
  services, and the file is cleared if it disappears. Non-sticky slots are emptied each time the window opens.
  It is memory by slot, not by song. It has no song history, no favourites, and no title-to-file map.
- The user's slots today (in order), with their sticky files:

  | Slot | Sticky file |
  |------|-------------|
  | 2 hours of music | `45 min of Christmas Songs.mp4` (vol ~0.56; switches with the season) |
  | Song for Beginning of Church | — (picked from `Music for beginning of church\`) |
  | Call to Worship | — (picked from `Call to Worship\`) |
  | Praise Song | — |
  | Lord's Prayer | `pictures\Lord's Prayer.png` |
  | Gloria Patri | `1Gloria Patri.mp4` |
  | Prayer Song | — |
  | Childrens Serman Song | `1Scooby (for childrens sermon).mp4` (vol 0.5) |
  | Communion Song | — |
  | Doxology | `1Doxology.mp4` |
  | Invitation Song | — |
  | Ending Song | `1Give Thanks with a grateful heart (for end of church).mp4` |

- Recent saved services (`Church Service Order\11082026.cdplaylist` and others) follow the same order, plus a
  **choir song** after the children's sermon song and sometimes **sermon pictures** at the end. None of these are on the sheet.

**The companion copies this idea and takes it further:**
- **Fixed slots**: the same sticky items, in the same order, configured once. When it first runs, it offers to import them
  from Church Display's `settings.json`, read-only.
- **Song memory**: a remembered map from sheet song to file (keyed by hymn number and by normalised title), plus
  a recent-use history and favourites. See §6.

### 2.5 The existing CTW tooling

- `C:\Projects\CTW` is **empty** (no files, no git repo).
- The CTW program that is actually in use is the **Call to Worship Maker**:
  `FCC Sync Folder\Call-to-Worship-Maker\CallToWorshipMaker.ps1` (about 470 lines of PowerShell plus WinForms, started by a `.vbs`).
  It reads the same `.docx` with no Word and no AI. It finds date headings with a month-name regex, finds `Call to Worship:`, and splits
  multi-speaker paragraphs on `Leader|People|All:`. It stops at the next labelled line. It draws a 1920×1080 black JPEG:
  a gold `CALL TO WORSHIP` title and the date, labels (`Leader:` in gold bold-italic, `People:` in white bold) in a left column, text on the right,
  and the font made as large as will fit. It saves `yyyy-MM-dd Call to Worship.jpg` and overwrites when run again.
  It made the January 2027 images today (2026-12-19 14:50).
- **Verdict: the new program replaces the Call to Worship Maker,** and it lives in its own folder, `C:\Projects\FCCServiceBuilder`. `C:\Projects\CTW` is still empty and is not needed; it will be deleted, and the old maker is kept as a backup for a month (D12).
  Port the script's parser and renderer to C# step by step and check that the output matches. Then the CTW image becomes one step of building the service,
  not a separate tool. Keep the PowerShell maker working until the new exe has been used for a month.

---

## 3. Stack and project layout

- **C# / .NET 8 / WPF (`net8.0-windows`)**, the same as Church Display. That gives the same build tools, the same installer approach (Inno Setup),
  and the same code style. Nothing in the job needs another stack.
- **Docx reading**: `System.IO.Compression` plus `System.Xml.Linq` reading `word/document.xml`, the way the PS script does it.
  No Word and no OpenXML SDK are needed: the parser wants text only, and this has no extra dependencies.
  (`DocumentFormat.OpenXml` would be the fallback if later sheets use tables or text boxes.)
- **Image rendering**: WPF `DrawingVisual` → `RenderTargetBitmap` → `JpegBitmapEncoder` (no System.Drawing).
  Fonts: Segoe UI / Segoe UI Semibold, the same as now.
- **Fuzzy matching**: write it in-house (token-set similarity plus Jaro-Winkler/Levenshtein over normalised titles). It is about 100 lines,
  deterministic, and adds no dependencies.
- **Storage**: JSON in `%APPDATA%\FCCServiceBuilder\` (settings, song memory), written atomically with a `.bak`
  (the same pattern as Church Display's `SafeFile`).

```
C:\Projects\FCCServiceBuilder\
  PLAN.md
  ServiceBuilder.sln
  src\ServiceBuilder\                 WPF exe
    App.xaml, MainWindow.xaml         Review screen (§5)
    Views\SettingsWindow.xaml         Folders, fixed slots, CTW style
    Views\SongPickerWindow.xaml       Manual pick: search the library, preview
  src\ServiceBuilder.Core\            Class library, no WPF (testable)
    Sheet\DocxText.cs                 docx → paragraphs (w:t, w:tab, w:br → line break)
    Sheet\SheetParser.cs              paragraphs → MonthSheet { Services[] }
    Sheet\Models.cs                   ServiceDay, SongLine(Role, Title, HymnNo), CtwLine(Role, Text)
    Library\LibraryIndex.cs           scan folders → LibraryEntry(path, normTitle, verses, isP, folderKind)
    Library\TitleNormalizer.cs
    Library\SongMatcher.cs            SongLine → ranked candidates + confidence
    Memory\SongMemory.cs              remembered mappings, history, favourites
    Output\CtwRenderer.cs             (interface; WPF implementation in exe)
    Output\PlaylistWriter.cs          writes version-2 .cdplaylist
    Settings\BuilderSettings.cs       folders, slot template, volumes
  tests\ServiceBuilder.Tests\         xUnit; January 2027.docx copied in as a fixture
```

---

## 4. Parsing the docx

1. **Text extraction**: for each `w:body//w:p`, join the `w:t` runs. `w:tab` becomes a space. **`w:br` becomes `\n`** (the PS script turns it into a space;
   keeping it gives one more place to split speakers). Change NBSP to a space and trim. Keep the empty paragraphs as block separators.
2. **Service blocks**: a date heading is a paragraph matching
   `^(January|…|December)\s+\d{1,2}\s*[,.]\s*\d{4}\b` (InvariantCulture). Each block runs to the next heading.
   Text before the first heading is the sheet title and is ignored. If the year is missing, take it from the file name or the sheet title.
3. **Labelled lines** inside a block: `^(?<label>[A-Za-z' ’]+?)\s*:\s*(?<value>.*)$` with a fixed label table:
   `Sermon`, `Scripture`, `Children('s) Sermon`, `Call to Worship`, and the song roles
   `Praise`, `Prayer`, `Communion`, `Invitation`, `Opening|Beginning`, `Closing( Song)?`, `Offertory`, `Choir`.
   Labels are not case-sensitive. Unknown labels are kept and shown to the operator ("ignored line"), never silently thrown away.
4. **Song value** → `Title` and an optional `HymnNo`: `^(?<title>.*?)\s*(?:#\s*(?<no>\d{1,4}))?\s*$`.
5. **CTW**: start after `Call to Worship:`, or at the first `Leader:|People:|All:` line if the heading is missing. Stop at the next
   recognised label or date heading. Split each paragraph or line on `(?=\b(Leader|People|All)\s*:)`. A line with no speaker label is joined
   to the previous speaker. Throw away blank lines. Keep the text exactly as written (smart quotes, dashes, spelling mistakes).
6. **Month-wide lines after the last service**: for example `Closing Song Go Now in Peace` (the colon is optional when the line starts with a known
   role label). Apply it to every service that has no closing song of its own. The UI shows "(from end of sheet)".
7. Parse problems are **warnings, never crashes**. Examples: a service with no CTW, a song label with an empty value, two Praise lines.
   Warnings show on the review screen.

**Done when** the January 2027 fixture gives exactly 5 services, the song table in §2.1, CTW speaker counts of
Jan 3: 7 (the merged paragraph split), Jan 10: 5 (the `w:br` lines split), Jan 17: 5, Jan 24: 7, Jan 31: 7, and the month closing song.
Also use the earlier sheets as fixtures (D8): `Desktop\November-December 2026.docx` (two months in one sheet) and seven sheets in the Recycle Bin (May, June, July, August ×2, September, October 2026). These are **copied** into `tests\Fixtures\`; the Recycle Bin is left as it is.

---

## 5. UI flow

One main window. Its tone matches Church Display: plain, large targets, no clutter.

1. **Open sheet**: a button, plus drag and drop of a `.docx`. It remembers the last folder. It shows the sheet title and "5 services found".
2. **Service tabs / date list** on the left (Jan 3 … Jan 31). Each shows a status dot: green (all matched), amber (needs a look),
   red (missing).
3. **Service detail** on the right is the finished running order for that Sunday, one row per playlist item, built from the
   template (§7):

   | # | Slot | From sheet | File | Match |
   |---|------|-----------|------|-------|
   | 1 | Pre-service music | (fixed) | 2 hours of Christian Music.mp4 · 56% | fixed |
   | 3 | Call to Worship | 7 lines | 2027-01-03 Call to Worship.jpg | will create |
   | 4 | Praise Song | Crown Him With Many Crowns #234 | Crown him with many Crowns (vs 1,3).mp4 | ✓ remembered |
   | … | | | | |

   - Match states: **Remembered** (green), **Exact** (green), **Close** (amber: score 0.80–0.95, or a tie between versions), **Not found** (red).
   - Each row has a **Change…** button that opens the song picker: a search box, ranked candidates with the folder and verse note shown, a
     Favourites tab, a Recent tab, a play-preview button, and "Browse for file…". A **Remember this choice** checkbox is ticked by default.
   - The volume can be changed per row (it defaults from the slot).
   - Rows the operator adds: **Add item…** inserts any media file anywhere, for the rare extra. Drag to reorder. The choir song and sermon
     pictures are **not** handled here; they are added in Church Display on Sunday (D9).
   - A CTW preview thumbnail; click it to see it full size. "Edit text…" lets the operator fix a typo in the reading before the image is drawn.
     It does not change the docx.
4. **Save**: choose "This service" or "**All services in the sheet**". For each service the program:
   - draws the CTW JPEG into the `Call to Worship` folder (`yyyy-MM-dd Call to Worship.jpg`, overwritten, the same as now);
   - writes `Church Service Order\MMddyyyy.cdplaylist` (the user's current naming, kept: e.g. `01032027.cdplaylist`; D4);
   - asks before overwriting an existing playlist (Overwrite / Keep both / Skip);
   - updates song memory only for rows that were confirmed.
   Then it shows a summary with "Open in Church Display" (a shell-open of the `.cdplaylist`) and "Open folder".
5. If a row is still **Not found**, Save still works. The row is either left out (with a warning in the summary) or kept as a reminder, depending
   on a setting. Default: left out. Church Display refuses empty paths, and a missing-file entry shows as a red row there.

Settings window: library folders (the main lyrics folder plus `choir songs`; `FCC Music Library` mp3s are left out by default), the Call to Worship
output folder, the Service Order folder, the fixed slot template, the default volume, the CTW style (font, colours), and "Import slots from
Church Display".

---

## 6. Song matching and song memory

### 6.1 Library index
Scan the library folders (recursively, with opt-in subfolders) for video and image extensions (and audio, if enabled). Skip
`*.sync-conflict-*`, hidden and system files, `.ini`, `.exe`, `.aup`. For each file, record:
- `NormTitle`: the name without its extension; parenthesised groups and a trailing `p` removed; a leading `^1\s*` removed;
  `&` changed to `and`; apostrophes removed; everything else that is not alphanumeric changed to a space; case folded; whitespace collapsed.
- `Verses` (parsed from `(vs 1,3)`, `(2 verses)` and so on, for display only), `IsP` (the `p` suffix), `Folder` (main, choir, other),
  and `IsSpecial` (a leading `1` or `for end of church`).
Re-scan when the app starts and whenever the operator clicks Refresh. About 1,000 files, so it takes well under a second.

### 6.2 Matching order (the first hit wins; all of it is deterministic)
1. **Remembered by hymn number**: if `#609` maps to a file that still exists, that is a match → *Remembered*.
2. **Remembered by normalised sheet title**, the same way.
3. **Exact**: the normalised sheet title equals a `NormTitle`.
4. **Prefix**: a `NormTitle` (at least 2 words) is a whole-word prefix of the sheet title, or the other way round (`take my life` ⊂
   `take my life and let it be`) → *Close*.
5. **Fuzzy**: score = max(token-set ratio, Jaro-Winkler) over the normalised strings. ≥ 0.95 → *Exact-ish*, shown green
   but not remembered until saved. 0.80–0.95 → *Close*. Below 0.80 → *Not found*, with the top 5 offered.
6. **Tie-break** between equal scores, in a fixed order: main folder before `choir songs`; the `p` (progress bar) version before the plain one (D3); not "special" (`1…`, `for end of church`) unless the slot is the closing song; shorter file name; then
   alphabetical. A tie that is still within 0.01 is shown as *Close* so that the operator chooses.

### 6.3 Memory file: `%APPDATA%\FCCServiceBuilder\song-memory.json`
```json
{
  "version": 1,
  "byHymn":  { "609": "Church lyrics\\Take My Life (vs1,3).mp4" },
  "byTitle": { "take my life and let it be": "Church lyrics\\Take My Life (vs1,3).mp4" },
  "history": [ { "date": "2027-01-03", "role": "Invitation", "sheetTitle": "Take My Life and Let It Be #609",
                 "file": "Church lyrics\\Take My Life (vs1,3).mp4" } ],
  "favorites": [ "Church lyrics\\1Doxology.mp4" ]
}
```
- Paths are stored **relative to the sync folder root** (`FCC Sync Folder`), with the absolute path as a fallback. The memory then
  still works if the sync folder lives under another user name or drive on another computer (the same reason Church Display writes
  `relativePath`).
- A remembered file that has gone missing is ignored, and the match falls through to step 3. That row is flagged "remembered file missing", in the same spirit as
  sticky slots clearing missing files in Church Display.
- History gives the **Recent** list and a hint next to a song: "last used Nov 8 (Praise)", which helps avoid repeating songs too often.
- **Seeding** (optional, one time): read the existing `Church Service Order\*.cdplaylist` files to fill History and Recent. Titles cannot be
  mapped back to hymn numbers, so byTitle is filled from file titles only.
- The memory stays on this computer, in AppData (D7). It is not shared through the sync folder.
- **Verses (D10)**: when a hymn has videos with different verses, the program asks every time, with one exception: if exactly one
  version has two verses (`vs 1,2`, `vs1,3`, `2 verses`…), it picks that one without asking. Remembered choices pre-select the
  last pick in the question but do not skip it.

---

## 7. Building the playlist

**Service template** = an ordered list of slots kept in the builder settings. The default copies the user's Church Display slots
and the order of their recent saved services:

| # | Slot | Source | Default |
|---|------|--------|---------|
| 1 | Pre-service music | fixed file | `2 hours of Christian Music.mp4` @ 0.56; from the **first Sunday of Advent through Christmas Day**, `45 min of Christmas Songs.mp4` instead. The program works out the Advent dates each year (D6) |
| 2 | Song for Beginning of Church | manual pick each week (`Music for beginning of church\`) | — |
| 3 | Call to Worship | sheet CTW → generated JPEG | vol 1 |
| 4 | Praise Song | sheet `Praise` | |
| 5 | Lord's Prayer | fixed | `pictures\Lord's Prayer.png` |
| 6 | Gloria Patri | fixed | `1Gloria Patri.mp4` |
| 7 | Prayer Song | sheet `Prayer` | |
| 8 | Children's Sermon Song | fixed | `1Scooby (for childrens sermon).mp4` @ 0.5 |
| 9 | Communion Song | sheet `Communion` | |
| 10 | Doxology | fixed | `1Doxology.mp4` |
| 11 | Invitation Song | sheet `Invitation` | |
| 12 | Ending Song | sheet `Closing` if present (it **replaces** the usual song, D11), else fixed | `1Give Thanks with a grateful heart (for end of church).mp4` |

Each slot has a kind: `Fixed(file)`, `FromSheet(role)`, `CallToWorship`, `ManualPick(startFolder, optional)`, and a
default volume. An empty optional slot is skipped. Extra rows added on the review screen go in where the operator puts them.

**The writer** produces exactly what `PlaylistManager.WritePlaylistFile` produces:
`{"version":2,"items":[{"fullPath","relativePath","volume"}]}`. `relativePath` is computed against the playlist's folder (left out
across drives), the volume is clamped to 0–1 and finite, the JSON is indented, and the file is written atomically with a `.bak` of the previous file. It never writes
`version` > 2 and never adds item types, so any Church Display ≥ 1.4 opens it. Add a **contract test** that runs the produced file through
Church Display's own `PlaylistManager.LoadPlaylist`, either by referencing the ChurchDisplayApp project from the test project or by keeping a copy of
the loader. All items must load, with nothing reported invalid.

---

## 8. Build order (phases)

1. **Core parser plus tests** (no UI). Docx text extraction, `SheetParser`, and the January 2027 fixture meeting the §4 "done" numbers.
   A console smoke test that prints the services.
2. **CTW renderer parity**. Port `New-CallToWorshipImage` to WPF rendering. Compare January 2027's output side by side with
   the PowerShell JPEGs and match the layout and font fitting. When this phase is done, the new exe can already replace the Call to Worship Maker.
3. **Library index plus matcher plus tests**. Normalizer, ranking, tie-break; a test that the 21 January songs give the expected file
   (20 at ≥ 0.95, 1 by the prefix rule, ties flagged), plus near-miss cases (`Jy Jesus…`, `Spirts`, `Wilt`).
4. **Playlist writer plus contract test** against Church Display's loader.
5. **WPF review screen**: open sheet, date list, service rows, song picker, save one or all services, summary, open in Church Display.
6. **Song memory**: remembered mappings, history and Recent, favourites, "remembered file missing", seeding from old playlists.
7. **Settings and template editor**: folders, slots, volumes, import from Church Display's `settings.json`.
8. **Packaging**: Inno Setup installer like Church Display's (per-user, Start-menu shortcut, `.docx` "Open with" not registered by
   default), a version number, a README, and retiring the PowerShell maker's shortcut once the user is happy.

Phases 1–4 are the parts that are risky and easy to test. They can be built and checked before any UI exists.

---

## 9. Decisions (answered by the user, 2026-12-19)

1. **D1 Name and folder**: FCC Service Builder, in `C:\Projects\FCCServiceBuilder`.
2. **D2 Repo**: its own new GitLab project.
3. **D3 `p` versions**: `p` = progress bar. Prefer the `p` version when both exist.
4. **D4 Playlist file name**: keep `MMddyyyy.cdplaylist` (e.g. `01032027.cdplaylist`).
5. **D5 Saving**: offer both "Save this Sunday" and "Save all Sundays".
6. **D6 Pre-service music**: the Christmas music runs from the first Sunday of Advent through Christmas Day, worked out automatically; the usual music the rest of the year.
7. **D7 Song memory**: this computer only (AppData).
8. **D8 Older sheets**: `Desktop\November-December 2026.docx`, plus seven sheets in the Recycle Bin (May–October 2026, two Augusts). Copy them in as test fixtures; don't restore or touch the originals.
9. **D9 Choir song and sermon pictures**: left out of the builder; they are added on Sunday in Church Display.
10. **D10 Verses**: always ask, except when exactly one version has two verses: pick that one automatically.
11. **D11 Closing song**: a closing song on the sheet replaces the usual ending song.
12. **D12 Old tools**: keep the old Call to Worship Maker as a backup for a month, then retire it. Delete the empty `C:\Projects\CTW` folder.
13. **D13 CTW look**: keep the current look (black background, gold title, Leader/People columns), matching the old maker's pictures.

No open questions remain.
