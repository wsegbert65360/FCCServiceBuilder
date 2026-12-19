# FCC Sheet Maker

A small portable Windows program for typing up the monthly worship sheet (the Word document that
FCC Service Builder reads). No install, no internet, no AI.

## Using it

1. Run `FCCSheetMaker.exe`.
2. Pick the **Month** and **Year** and press **Start this month**. Every Sunday of the month is listed,
   plus the special services that fall in that month:
   - Maundy Thursday and Good Friday (worked out from the date of Easter)
   - Christmas Eve (December 24)
   - Palm Sunday, Easter Sunday, the four Sundays of Advent and Christmas Day get their name after the date.
3. For each service fill in Sermon, Scripture, Praise, Prayer, Communion, Invitation, Children's Sermon and
   the Call to Worship (one line per speaker, starting `Leader:`, `People:` or `All:`). Advent Sundays and
   Christmas Eve also have an Advent Candle line. Use **Next >** to go to the next service.
4. Type the closing song for the month at the bottom (optional).
5. Press **Save Word sheet...**. It saves e.g. `January 2027.docx` with the title
   `January 2027 worksheet-updated 12/19/2026`.

**Open a sheet...** loads a saved sheet (or an older hand-made one) so you can finish or change it and save it again.
**Add a date...** adds an extra service on any date; **Remove date** takes one off.

Songs: write the title, then `#` and the hymn number if it has one, e.g. `Crown Him With Many Crowns #234`.

## Building

`build-portable.bat` runs the tests and writes one self-contained `bin\Portable\FCCSheetMaker.exe`
(the PC it runs on needs no .NET). The tests use FCC Service Builder's own sheet reader
(`..\src\ServiceBuilder.Core`) and its sample sheets, to prove it reads what this program writes.
`src\SheetMaker\Parsing` is a copy of that reader, used for **Open a sheet...**; keep it in step when the reader changes.
