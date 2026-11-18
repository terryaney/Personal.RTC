# RTC approved patterns

Each entry is a pattern Terry has reviewed and approved (RTC-00, "How the code gets built"). Later work follows these exactly; anything that needs to differ is asked about first.

## 1. Solution skeleton and data model (approved 2026-11-16)
**What:** `Rtc.slnx` with `src/Rtc.Web` (.NET 10 Razor Pages) and `tools/Rtc.Import` (console). `RtcDbContext` holds every Phase 1 table from RTC-07.

**Example files:** `src/Rtc.Web/Program.cs`, `src/Rtc.Web/Infrastructure/RtcServiceCollectionExtensions.cs`, `src/Rtc.Web/Data/RtcDbContext.cs`, `src/Rtc.Web/Data/MembershipDue.cs`

**Decisions:**
- No data layer. `Data/` holds only `RtcDbContext` and one file per entity; pages inject the context and query it directly.
- `AddRtcData()` is the one place that binds `Rtc` options and registers the context, so the web app and the importer always open the same database. Startup fails if `Rtc:DataPath` is empty.
- The database is `{Rtc:DataPath}/rtc.db`. Development uses `C:\BTR.Databases\RTC`.
- Table name = class name, singular, set by one loop in `OnModelCreating`. `DbSet`s are plural.
- Columns exactly as the RTC-07 diagrams list them. Optional text is `string?`, required text is `required string`.
- Enums only where the code branches on the value; stored as text through `ConfigureConventions`. Other value lists stay strings.
- Each child has a reference to its parent (`MembershipDue.Site`); parents have no child collections.
- JSON columns are records mapped with `ComplexCollection(...).ToJson()`. EF can't map a list of lists, so a nested list gets a wrapper record (`TimetableCell.Times`).
- `Program` is `SiteProgram` (table and class), so it never clashes with the startup `Program` class.
- No Camelot Core reference yet; nothing needed so far. Email uses RTC's own `IEmailSender`, with `LogEmailSender` registered until a provider is chosen. It logs at Debug, which only Development turns on for that namespace.
- No EF migrations: the importer drops and recreates the database until the schema freezes.

## 2. Importer, one table (approved 2026-11-16)
**What:** `tools/Rtc.Import` imports one destination table per step and writes `{Rtc:DataPath}/import-report.md`. It's a one-time tool, run only before go-live, and deleted after cutover.

**Example files:** `tools/Rtc.Import/Tables/MembershipDueImport.cs`, `tools/Rtc.Import/Importer.cs`, `tools/Rtc.Import/Source/RtcSettings.cs`, `tools/Rtc.Import/Report/ImportReport.cs`

**Decisions:**
- Same host setup as the web app (config, DI, logging, `AddRtcData()`). Settings live in the importer's own `appsettings.json` (`Rtc:DataPath`, `Import:SourcePath`) and can be overridden on the command line.
- Run order in `Importer.RunAsync`: load source, drop and create the database, seed sites, run each table step, one `SaveChanges`, write the report.
- `Source/RtcSettings.cs` mirrors the shape of `rtcsettings.json` as records, holding only what has been imported so far. It grows one table at a time and is never "improved": all cleanup happens in the table step.
- One static class per destination table in `Tables/`: `XxxImport.Import( source, sites, db, report )`. Rows link through navigation properties (`Site = sites.Indoor`), so no Ids are needed before saving.
- Shared parsing goes in `Parse` (e.g. `Parse.Cents`). A value that doesn't parse is reported and its row skipped, never guessed silently.
- Each step reports through `report.Table( name, sourceRows, columns… )`: one line per imported row, plus **Moved** (a source value stored elsewhere, e.g. Guest Fee → `Site.GuestFeeCents`), **Guesses** and **Not parsed**. Guesses and Not parsed count as flagged and must be cleared before sign-off.
- `Sort` follows source order, starting at 1 per site.
- Rerunning gives the same database.

## 3. Importer: values in text, Site settings and seeds (approved 2026-11-16)
**What:** Batch A of pattern 2: `Site` columns from the Indoor/Outdoor keys, `PriceItem` from the pro shop lists, and the `Court` seed. Adds the rules for values written inside text.

**Example files:** `tools/Rtc.Import/Tables/SiteImport.cs`, `tools/Rtc.Import/Tables/PriceItemImport.cs`, `tools/Rtc.Import/Tables/CourtSeed.cs`, `tools/Rtc.Import/Parse.cs`

**Decisions:**
- The source files live in the repo at `.vscode/rtcsettings.json` and `.vscode/RTCData.xlsx`; `Import:SourcePath` points at the JSON.
- **Dates:** `Parse.Dates` strips HTML and reads "August 31, 2026", "May 16th, 2026", "Monday, August 10th" and "9/8/2026", in the order they appear. A date with no year takes `CurrentYear` and is a **Guess**. A weekday written with the date must match it, or the value is **Not parsed**. Where a column takes one date from a sentence, the first date wins. Guesses are cleared by adding the year to the source text.
- **Amounts in text:** small strict patterns (`Parse.HourlyRate`, `TimeRange`, `Percent`). An exact match is a plain row; anything else is **Not parsed** and the column stays null. Wording the page restates (e.g. "(+tax)", "All Day Saturday & Sunday") isn't stored.
- **Composite values** use a strict shape in the table step: `MemberCourtCost` must be two `$N/hour … start-end` lines with the second starting when the first ends (that time is `PrimeStartsAt`); `PCTDates` must be `M/D/YYYY thru M/D/YYYY` plus an optional note.
- **Notes from HTML:** `Parse.Note` gives plain text without one pair of wrapping parentheses, starting with a capital ("(any string except Gut)" → "Any string except Gut").
- **Site settings report:** `Site` columns fill the seeded rows, so the step reports a "Site settings" table with one line per column: Site | Column | Source key | Source value | Stored. A key missing from a site is not reported.
- **Repeated source values:** a source value that only repeats data stored elsewhere is not imported and is listed under **Moved**, naming the row that holds it (policy lines that repeat a price, `LaborOnly…` keys equal to the "Stringing ONLY" rows). If the repeated amounts differ, it's **Not parsed**.
- **PriceItem:** groups are "Stringing Services" and "Strings" (`PriceGroup` rows since pattern 5). Services are, in this order: the five service rows of the cost table (Grommet Sets, New Grip, Stringing ONLY, Stringing ONLY Natural Gut, Stringing w/purchase…; a missing one is **Not parsed**), then the policy lines (labels from the wording before ':', price from the matching loose key, note "Additional, per racquet"; a policy with no key becomes a text-only row). "Strings" is the rest of the cost table in source order.
- **Seeds** with no source (`Court`) follow `SiteSeed`: a `XxxSeed.Seed` step reported with `sourceRows: null`. Courts are "Court N", active.

## 4. Importer: seasons and hours (approved 2026-11-16)
**What:** Batch B of pattern 2: `HoursOfOperation` into `SiteSeason` and `SeasonHours`.

**Example files:** `tools/Rtc.Import/Tables/SiteSeasonImport.cs`, `tools/Rtc.Import/Tables/SeasonHoursImport.cs`, `Parse.MonthRange`, `Parse.Weekdays`

**Decisions:**
- Only the year the source describes is imported (2026–27); later years are copied forward in the admin.
- **Season keys:** a fixed map in the step gives site, name, source keys and the seeded `BallMachineCount` (Indoor "Summer" 1, Indoor "Sept–May" 2, Outdoor "Summer" 1). A key with no mapping, or a mapped key missing from the source, is **Not parsed**.
- **Season dates:** `Parse.MonthRange` reads "Month[ Nth][ - Month[ Nth]]". The season starts in `CurrentYear`, a bare month covers the whole month, and a range across New Year ends in the next year. Season keys repeat every year, so this is a plain row, not a Guess (pattern 3's Guess rule stays for dates in sentences).
- **Merging:** several keys merge into one season only when their months follow on and their hours are identical; the later keys are listed under **Moved**. Otherwise **Not parsed**.
- **Hours lines:** must be `h:mmam-h:mmpm, Days` (one row per weekday, `Parse.Weekdays` reads "Daily", "Monday-Friday", "Saturday & Sunday") or `Closed Days` (no rows, listed under **Moved**). A bad line, or a closed day that also has hours, is **Not parsed** and that season gets no hours.
- `Weekday` is .NET `DayOfWeek` (stored 0 = Sunday); reports list Monday first.
- A step whose rows the next step needs returns them, as `SiteSeed` does (`SiteSeasonImport` returns `ImportedSeason` records for `SeasonHoursImport`).

## 5. Importer: services, price groups and approved copy (approved 2026-11-16)
**What:** Batch C of pattern 2: Privates, Parties and Birthdays into `Service`, their cost lines into `PriceItem`, and `PriceGroup` linking every price table to its page.

**Example files:** `tools/Rtc.Import/Tables/ServiceImport.cs`, `tools/Rtc.Import/Tables/PriceGroupSeed.cs`, `tools/Rtc.Import/Tables/PriceItemImport.cs`

**Decisions:**
- **Links are foreign keys** (RTC-07 conventions). A group of rows sharing a text value becomes its own table; the importer links rows through navigation properties (`PriceGroup = groups.Strings`, `Service = services.Privates`).
- **Run order** where rows link to each other: `ServiceImport` returns `SeededServices`, `PriceGroupSeed` returns `SeededPriceGroups`, then `PriceItemImport` uses them.
- **Approved copy:** when Terry approves rewritten text, the step stores it as a constant and lists the source text under **Moved** as "Replaced by approved copy (RTC-07, date)". The wording isn't otherwise changed on the way in.
- **Cost lines to rows:** each source line must match a strict shape for its service (`$N/hr or $N/30 minutes for Who` gives two rows; `$N for who` gives one, label as typed). Anything else is **Not parsed**. A cost line added where no shape is mapped (Parties) is **Not parsed** until it's mapped.
- **Placeholders:** a value with no source that Terry supplies until the club confirms it is a constant in the step and listed under **Guesses**, so it's cleared before sign-off. A row Terry approves with no price (Parties "Site rental", note "Call for details") is a text-only row, not a Guess.
- `Sort` starts at 1 per parent (per `PriceGroup` for `PriceItem`).
- Token `Key` columns are left empty by the importer; staff set them when they need a value in text.

## 6. Importer: files (approved 2026-11-16)
**What:** Batch D of pattern 2: the old `wwwroot/documents` PDFs into `Document`, copied into the data folder.

**Example files:** `tools/Rtc.Import/Tables/DocumentImport.cs`, `tools/Rtc.Import/Importer.cs`

**Decisions:**
- Source folders are settings like `Import:SourcePath` (`Import:DocumentsPath`), checked at startup.
- Each run deletes `{Rtc:DataPath}/media` and copies the files again, the same way it drops `rtc.db`.
- Files go to `media/{yyyy}/{FileName}` (RTC-07 conventions), yyyy from the source file's date; `FilePath` is stored relative to `Rtc:DataPath` with forward slashes.
- Every file needs an approved title in the step's list; a file with none, or a title with no file, is **Not parsed**. Files Terry has retired are listed under **Moved** as "Not imported" with the reason.
- Links to a file are set by the step that imports the file, through navigation properties (`Site.BrochureDocument`), and listed under **Moved**. The step returns the documents by `FileName` for later steps (entry forms on `Event`).

## 7. Importer: events and series (approved 2026-11-16)
**What:** Batch E of pattern 2: `Events` into `Event`, with `EventSeries` and links to `Document` and `Site`.

**Example files:** `tools/Rtc.Import/Tables/EventImport.cs`, `tools/Rtc.Import/Tables/EventSeriesSeed.cs`, `Parse.DayRange`

**Decisions:**
- **Approved copy keyed by source:** the step's approved list is keyed by the source title and holds the approved title, series and text. A source row with no entry, or an entry with no source row, is **Not parsed**. A changed title and the replaced text are listed under **Moved**.
- **A seed built from approved copy** (`EventSeriesSeed`) reads the names from the import step's list, so the two can't disagree.
- **Day ranges:** `Parse.DayRange` reads "Month D[-D][,] [YYYY]" with an optional ordinal suffix. A missing year is a **Guess** (pattern 3).
- **Dates that belong to a dated row:** a date with no year inside a row that has its own year (an entry deadline) takes that row's year, or the year before if it would fall after the row's date. That's a plain row, not a Guess.
- **Labelled lines to columns:** strict line shapes ("Entry deadline …", "Cost: …") fill their own columns; the rest of the text is replaced by approved copy.
- **Links from source paths:** a source link maps to a row only by an exact known path (`/Facilities/Outdoor` → Outdoor site, `/documents/{FileName}` → `Document`). Any other link is **Not parsed** and the column stays empty.

## 8. Importer: updates (approved 2026-11-16)
**What:** Batch F of pattern 2: `Updates` into `Update`, linked to `Event` where an update repeats one.

**Example files:** `tools/Rtc.Import/Tables/UpdateImport.cs`

**Decisions:**
- **Every source row is accounted for:** each source update is in the approved list or the not-imported list (with a reason, under **Moved**); one in neither is **Not parsed**.
- **Cards for other rows:** an update that repeats an event links by `EventId` and has no text of its own. Each source line is listed under **Moved**. A line that differs from the event is a **Guess** until Terry decides; once resolved, the step records how (e.g. "now in the event's approved text") and lists it under **Moved**.
- **Turned off, not deleted:** content Terry wants kept but hidden is imported already expired (`ShowUntil` before go-live) with the reason under **Moved**.
- `ShowFrom` / `ShowUntil` come from the source `Start` / `End`; `Sort` follows source order among the imported rows. `Label`, featured and banner fields start empty.
- Stale lines in approved rewrites ("Starting October 1") are dropped.

## 9. Importer: programs, markdown and JSON columns (approved 2026-11-16)
**What:** Batch G of pattern 2: `Programs` into `ProgramFamily` and `SiteProgram`, with the `Levels`, `Sessions` and `Timetables` JSON.

**Example files:** `tools/Rtc.Import/Tables/SiteProgramImport.cs`, `tools/Rtc.Import/Tables/ProgramFamilySeed.cs`, `Parse.Markdown`, `Parse.ClockRange`, `Parse.LeadingWeekdays`

**Decisions:**
- **Rows paired by text get a parent:** `ProgramFamily` (Code, Group enum, Sort) replaces `SiteProgram.Code` and `Group`. An approved map gives each source ID its family code, group and variant; an ID with no entry is **Not parsed**. The seed reads the map (pattern 7).
- **Every approval is checked:** an entry in any of the step's approved maps that matches no source value is **Not parsed**.
- **HTML to markdown:** `Parse.Markdown` turns `<b>` into `**…**` and `<br>` into a line break, and decodes entities. Any other tag is removed and the value listed as a **Guess** with the stored text. Text that isn't markdown (timetable row labels) is plain text, listed under **Moved** when a tag was dropped.
- **List price:** `PriceCents` is the member price from strict cost shapes (`Per X: $N`, `$N/member, $M/public`, `Member $N, Public $M`, `Members free, $M/public` → 0); `PriceUnit` is the text after "Per". Any other cost is **Not parsed**, with `CostText` kept as typed. A program with no cost can get a placeholder price under **Guesses** (pattern 5).
- **Text to columns by exact match:** a note whose exact text is in the approved map fills `Membership`/`MembershipNote` and leaves Notes (a part can stay); a repeated due is checked against its `MembershipDue` (pattern 3). A registration value that is only a date fills `RegistrationDate` (no year is a **Guess**); other text fills `RegistrationText`; text with a date in it needs an approved split.
- **Sessions:** `M/D/YYYY - M/D/YYYY` (optionally after `&`) are ranges; `(skip …)` and `No leagues: …` are skips that must fall inside a range; a skip with no year takes the session's year. Other text is the note, unless it holds a date, which is **Not parsed** with the session left out.
- **Timetables:** the first header cell is the title as typed; columns link to levels by name or an approved alias, and a miss on a program with levels is **Not parsed**. Row days come from a leading weekday or range. Times read "h:mm - h:mm am/pm", the start taking the end's am/pm unless that puts it after the end; blank lines are dropped. Rows Terry drops are in an approved map, under **Moved**.
- **Notes:** one markdown list. A note with a past year or a date off its weekday stays in Notes and is **Not parsed**.
- `Sort` follows source order per site; `ProgramFamily.Sort` follows the approved map.

## 10. Importer: site details from old pages (approved 2026-11-16)
**What:** Batch H of pattern 2: `Site.Address`, `Phone`, `MapUrl` and `Summary` from the old facility and home pages.

**Example files:** `tools/Rtc.Import/Tables/SiteDetailsImport.cs`

**Decisions:**
- Old pages are read from `Import:PagesPath` (the old site's `Pages` folder), checked at startup (pattern 6).
- **Strict page shapes:** the address block must be name, street, "City, ST ZIP", "P: (NNN) NNN-NNNN" and the map links; anything else is **Not parsed** and the columns stay empty. The name line is listed under **Moved**.
- **Rebuilt links:** `MapUrl` is a current Google Maps search link for the stored address; the old map and dead bird's-eye links are listed under **Moved**.
- **Self-links:** a link to the row's own page is removed, keeping its text, and listed under **Moved**.
- **Doubts Terry raises** about a source value are kept in the step and listed under **Guesses** until the club confirms; a ZIP that differs from the old map link is a **Guess** too.
- Reported like "Site settings": Site | Column | Source | Source value | Stored.

## 11. Importer: pros from old pages (approved 2026-11-16)
**What:** Batch H of pattern 2: the old `Pages/Pros` files into `Pro`.

**Example files:** `tools/Rtc.Import/Tables/ProImport.cs`

**Decisions:**
- **Every page is accounted for:** each pro page needs a card on the Pros index page and the card's link needs a page; the page heading and photo must match the card. Otherwise **Not parsed**.
- **Markup to markdown:** the profile is a sequence of known blocks: `<div>Label: value</div>` facts (a `- **Label:** value` list), `<p><b>Heading</b></p>` (a `###` heading, trailing colon dropped), `<ul>` lists, `<p>` paragraphs and `<blockquote>` quotes (`> …`). Anything else is **Not parsed** and the pro isn't imported. Inline text goes through `Parse.Markdown` (pattern 9).
- HTML comments aren't imported; each is listed under **Moved**.
- `Slug` is the page name reversed (`Butorac.Tim` → `tim-butorac`); `Highlights` are the index card's bullets; `Sort` follows the index page; `Role` and `PhotoPath` start empty.
- **A section copied from another pro** (same heading and content) is kept and **Not parsed** until the club fixes it.
- **Approved typo fixes:** an approved list keyed by page gives whole-word replacements applied to the page and its index card, each listed under **Moved**. A fix that matches nothing is **Not parsed**. Other typos stay as typed.
- **Approved bullet joins:** a bullet that continues the one before it (named by how it starts) is joined to it on the page and its index card, listed under **Moved**; a join that doesn't match exactly one pair is **Not parsed**.

## 12. Image resizing and photos (approved 2026-11-16)
**What:** Batch I of pattern 2: the old `wwwroot/img` files into `Photo`, `Site.PhotoPath` and `Pro.PhotoPath`, through the one image writer staff uploads will use.

**Example files:** `src/Rtc.Web/Infrastructure/Images/ImageResizer.cs`, `tools/Rtc.Import/Tables/PhotoImport.cs`

**Decisions:**
- **One image writer:** `ImageResizer.Save( input, targetPath, maxSize )` (SkiaSharp, in `Infrastructure/Images`; Camelot Core has no image code). JPEG, PNG and WebP only, anything else throws `InvalidDataException`. The EXIF orientation is applied to the pixels, the image is re-encoded in its own format at quality 85 (no metadata, so no GPS), and the longest side is capped at `FullSize` (2000) or `ThumbSize` (600). Smaller images keep their size.
- **Stored names:** `media/{yyyy}/{name}` and `media/{yyyy}/thumbs/{name}`, yyyy from the file's date (pattern 6). Spaces become `-` and the extension is lowercased.
- **Every file is accounted for:** carousel slides are read from the old pages (home → `ShowOnHome`, Indoor page → `SiteId`, Pro Shop → library), with the caption as typed; fixed maps place site and pro photos and list the files not imported, with a reason, under **Moved**. A file in no list, or a listed file that's missing, is **Not parsed**.
- **Library photos:** a photo with no placement in RTC-07 is imported with no placement and the reason under **Moved** (the Pro Shop carousel and the Birthday Parties image, revisited once those pages exist).
- `Sort` follows slide order per placement. `TakenOn` and the hero pool start empty.
- A step that needs rows from an earlier step gets them returned by that step (`ProImport` returns pros by photo file name, pattern 4).

## Developer setup
- F5 in VS Code: **Rtc.Web** (builds, starts on `http://localhost:5064`, opens the browser) and **Rtc.Import** (builds, runs the import). Both use the `build` task in `.vscode/tasks.json`.
