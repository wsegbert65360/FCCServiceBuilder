# FCC Service Builder

FCC Service Builder turns the monthly service sheet (the Word file) into the
playlists that Church Display plays on Sunday. It reads the sheet, draws the
Call to Worship picture for each Sunday, finds the lyric video for each song,
and saves one playlist per Sunday. It works on this computer only and never
uses the internet.

The `SheetMaker` folder holds **FCC Sheet Maker**, a separate portable program for typing up
the monthly sheet in the first place. See [SheetMaker/README.md](SheetMaker/README.md).

## How to use it

1. **Open the sheet.** Click **Open sheet...** and choose the month's `.docx`
   file. You can also drag the file onto the window. The Sundays appear on the
   left. The dot beside each one is green (everything is ready), amber (please
   take a look) or red (something is missing).
2. **Check each Sunday's rows.** Click a Sunday and look down the list. Each
   row is one item in the service. The **Match** column tells you how sure the
   program is:
   - **Green: Remembered, Exact, Confirmed.** The file is right (Remembered
     means you chose it before).
   - **Amber: Close, Pick a version.** The program found something near. Check
     it. "Pick a version" means the song has several videos (different verses)
     and you need to choose.
   - **Red: Not found, Empty.** No file was found. Use **Change...**.
   - **Blue: Will create.** The Call to Worship picture will be drawn when you
     save.
   - **Grey: Fixed, Skipped.** The usual file for that slot, or an optional
     slot that was left empty.
3. **Fix anything that is not right.**
   - **OK** says "this file is right" for an amber row.
   - **Change...** opens a list of songs. Type in the Search box, or use the
     Suggestions, Favourites and Recent tabs. **Play preview** opens the file in
     the Windows player. **Browse for file...** lets you pick any file. Click
     **Use this file** when done.
   - **Move up**, **Move down** and **Add item...** change the order or add one
     extra file. Extra rows have a **Remove** button. Use the slider to change a
     row's volume.
   - **Edit text...** (under the Call to Worship picture) fixes a typing
     mistake in the reading before the picture is drawn. The sheet itself is
     never changed. Click the picture to see it full size.
4. **Save.** **Save this Sunday** saves the Sunday that is selected.
   **Save all Sundays** saves every Sunday in the sheet. If a playlist already
   exists you are asked to Overwrite, Keep both, or Skip. When it is done a
   summary appears with **Open in Church Display** and **Open folder**.
   Anything that was left out of a playlist (for example a song with no file)
   is listed there.

The choir song and the sermon pictures are not part of this program. Add them
in Church Display on Sunday.

## Where the files go

All three are under the FCC Sync Folder (you can change the folders in Settings):

| What | Where | Name |
|------|-------|------|
| Call to Worship pictures | `Call to Worship` folder | `2027-01-03 Call to Worship.jpg` |
| Playlists | `Church Service Order` folder | `01032027.cdplaylist` (month, day, year) |
| Lyric videos it chooses from | `Church lyrics` folder | (read only, never changed) |

Saving again replaces the Call to Worship picture of that day. Playlists are
never replaced without asking, and the old one is kept as a `.bak` copy.

## Remembered songs

When you save, the program remembers the songs you confirmed or picked: this
sheet title (and hymn number) goes with that file. Next month the same song
shows up as **Remembered**. A song you changed with **Remember this choice**
turned off in the song window is not remembered. If a remembered file has been
deleted, the program ignores it and looks again. The memory is kept on this
computer only. **Settings > Tools > Learn from old playlists** reads the
playlists already saved so the song window can show when a song was last used.

## Christmas pre-service music

The pre-service music switches by itself. From the first Sunday of Advent
through December 25 the Christmas file is used. The rest of the year the usual
music is used. Both files can be changed in Settings (Order of service).

## Settings

Click **Settings** at the top right.

- **Folders:** the FCC Sync Folder, the lyrics folder, the Call to Worship
  folder, the Service Order folder and the beginning-of-church music folder.
  Two tick boxes let the matching also look in the choir songs folder and the
  FCC Music Library (audio files). It also sets the usual volume for added items.
- **Order of service:** the list of items in every service. Add, Remove, Up and
  Down change the list. Each item can be an always-the-same file, a line from
  the sheet, the Call to Worship, or a pick-each-week item. You can set its
  volume and whether it is optional.
- **Tools:** **Import from Church Display** copies the usual files (Lord's
  Prayer, Doxology and so on) from Church Display's settings. Church Display
  is only read, never changed. **Learn from old playlists** is described above.

## The old Call to Worship Maker

This program replaces the Call to Worship Maker. The old maker is being kept
as a backup for one month. After that it can be retired.

## For developers

Requirements: .NET 8 SDK (the .NET 9 SDK also works), Windows. Inno Setup 6 is
needed only for the installer.

```
dotnet build ServiceBuilder.sln -c Release
dotnet test ServiceBuilder.sln -c Release
build-release.bat
```

`build-release.bat` cleans, runs the tests (it stops if any fail), publishes a
self-contained win-x64 folder to `bin\Publish\win-x64\` (no .NET install is
needed on the church computer), and compiles `ServiceBuilder.iss` with Inno
Setup 6 if it is installed. The installer is written to `bin\Installer\`. It
installs for the current user (no administrator password) and offers a desktop
shortcut. Set `CI` or `NOPAUSE` to skip the final "press any key". The version
number is `Version` in `Directory.Build.props`.

Layout: `src\ServiceBuilder` (the WPF program), `src\ServiceBuilder.Core`
(parser, matcher, playlist writer, no WPF), `tests\` (unit, contract and UI
tests). See `PLAN.md` for the design.

**Testing safely:** set the environment variable `FCCSB_DATA_DIR` to a folder
of your own and the program keeps its settings, song memory and log
(`settings.json`, `song-memory.json`, `log.txt`) there instead of in
`%APPDATA%\FCCServiceBuilder`:

```
set FCCSB_DATA_DIR=C:\Temp\fccsb-test
src\ServiceBuilder\bin\Release\net8.0-windows\ServiceBuilder.exe
```
