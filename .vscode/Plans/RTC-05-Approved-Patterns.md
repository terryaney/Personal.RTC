# RTC approved patterns

Each entry is a pattern Terry has reviewed and approved (RTC-00, "How the code gets built"). Later work follows these exactly; anything that needs to differ is asked about first.

## 1. Solution skeleton and data model (approved 2026-11-16)
**What:** the web app (.NET 10 Razor Pages) and `tools/Rtc.Import` (console). `RtcDbContext` holds every Phase 1 table from RTC-07. Folders as pattern 16 has them since 2026-11-18 (no `.slnx`; the web project sits directly in `src/`; entities in `Data/Models/`).

**Example files:** `src/Program.cs`, `src/Infrastructure/RtcServiceCollectionExtensions.cs`, `src/Data/RtcDbContext.cs`, `src/Data/Models/MembershipDue.cs`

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
**What:** Batch C of pattern 2: Privates, Parties and Birthdays as built-in `PriceGroup` rows (`Code` and `Body`; `Service` was dropped 2026-11-23, RTC-07), their cost lines into `PriceItem`.

**Example files:** `tools/Rtc.Import/Tables/PriceGroupSeed.cs`, `tools/Rtc.Import/Tables/PriceItemImport.cs`

**Decisions:**
- **Links are foreign keys** (RTC-07 conventions). A group of rows sharing a text value becomes its own table; the importer links rows through navigation properties (`PriceGroup = groups.Strings`, `PriceGroup = group` on a service photo).
- **Run order** where rows link to each other: `PriceGroupSeed` returns `SeededPriceGroups`, then `PriceItemImport` and `PhotoImport` use them.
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

## 12. Image resizing and the media import (approved 2026-11-16; rewritten for the media library, approved 2026-11-24)
**What:** Batch I of pattern 2: the old `wwwroot/img` files into `MediaFolder`, `MediaFile` and the seeded photo lists, through the one image writer staff uploads use (pattern 26).

**Example files:** `src/Infrastructure/ImageResizer.cs`, `tools/Rtc.Import/Tables/MediaImport.cs`

**Decisions:**
- **One image writer:** `ImageResizer.Save( input, targetPath, maxSize )` (SkiaSharp, in `Infrastructure/`; Camelot Core has no image code). JPEG, PNG and WebP only, anything else throws `InvalidDataException`. The EXIF orientation is applied to the pixels, the image is re-encoded in its own format at quality 85 (no metadata, so no GPS), and the longest side is capped at `FullSize` (2000) or `ThumbSize` (600). Smaller images keep their size. Every image gets a thumb.
- **Stored names:** `media/{folder}/{name}` and `media/{folder}/thumbs/{name}`, event images in `media/events/{occurrence id}/`, PDFs in `media/documents/`. Spaces become `-` and the extension is lowercased.
- **Seeds:** the five fixed folders (indoor, outdoor, pros, pro-shop, misc) and the lists from RTC-03's import map. Imported images are uploaded by "Import" on the source file's date, `TakenOn` from EXIF; pro headshots are captioned with the pro's name, carousel images with the slide's caption.
- **Every file is accounted for:** a fixed map files each image in its folder and lists the files not imported, with a reason, under **Moved**. A file in no list, or a listed file that's missing, is **Not parsed**.
- **Order:** Documents, Events, Pros, then `MediaImport`, then Updates (their images), so every image field is set by id once its row and its image exist. A step that needs rows from an earlier step gets them returned by that step (`ProImport` returns pros by photo file name, pattern 4).

### Importer extensions for the club's answers (approved 2026-11-18; extends patterns 5, 9, 10, 11)
- **Club-confirmed values** are constants in the step, listed under **Moved** with "(club, date)", not as Guesses (APD prices, Senior Doubles $9 per Visit, Outdoor ZIP 55901).
- **Values Terry accepts without the club** are listed under **Moved** with "(Terry, date)" and added to [RTC-09](RTC-09-Data-To-Confirm.md), the list the club confirms page by page. They're not flags (Senior Doubles Indoor's season, 2026-11-18).
- **Approved drops** (a timetable column, a note, a pro's section) are listed under **Moved** as "Not imported" with the reason. An approval that matches nothing is **Not parsed**.
- **Year and date fixes go in the source** (`rtcsettings.json`; Terry updated `RTCData.xlsx` to match).
- **Formatting:** `Parse.Markdown` turns `<i>` into `*…*`, `<u>` into `[…](underline)` and a colour span into `[…](color:red)` (RTC-07, 2026-11-16).

## 13. Staff sign-in (approved 2026-11-18)
**What:** an emailed 6-digit code at `/login`, a 30-day cookie, and the `Content` policy on `/admin`.

**Example files:** `src/Pages/Account/Login.cshtml(.cs)`, `Services/SignInCodes.cs`, `Services/StaffPrincipal.cs`, `Logout.cshtml(.cs)`, `src/Infrastructure/RtcServiceCollectionExtensions.cs` (`AddRtcSignIn`)

**Decisions:**
- **Roles (Terry, 2026-11-24):** each `Rtc:Staff` entry has a `Roles` array naming what each allows: `Admin` (everything), `Content` (every `/admin` page and uploads), `Bookings` (bookings). Each is its own role claim. The `/admin` folder needs the `Content` policy (Admin or Content); the `Admin` policy is for admin-only pages; a `Bookings` policy comes with the reservation pages.
- Step 1 takes the email and always answers "If … is registered, we sent it a 6-digit code". Step 2 takes the code. A correct code returns to the page that asked for sign-in, otherwise `/admin` (Admin or Content) or `/`.
- Codes are kept in `IMemoryCache` as salted HMAC hashes: 10 minutes, 5 tries, 5 codes per address per hour. A recycle loses pending codes.
- `StaffPrincipal.ValidateAsync` checks the cookie against `Rtc:Staff` **on every request**: someone taken off the list is signed out at once; a changed name or set of roles is picked up.
- Cookie `rtc.staff`: 30-day sliding expiry, `SameSite=Lax`. The wrong role gets a bare 403 (no page until the public layout and its 404 exist).
- 20 sign-in POSTs per IP per hour (429 after). `/logout` is POST only.
- Data Protection keys live in `{DataPath}/keys`, DPAPI-protected on Windows, so staff stay signed in across recycles.
- `LogEmailSender` (until a provider is chosen) writes the email, code included, to the Debug Console only with a debugger attached; the log never holds a code.

## 14. Admin form with edit history (approved 2026-11-18)
**What:** the dashboard, site pages with a sub-nav, one form per page with server-side rules, per-save history with Restore.

**Example files:** `src/Pages/Admin/Index.cshtml(.cs)`, `src/Pages/Admin/SiteDetails/Index.cshtml(.cs)`, `src/Pages/Admin/Forms/*`, `src/Pages/Admin/History/*`, `src/Pages/Shared/_AdminLayout.cshtml`, `_FormButtons.cshtml`, `_FormErrors.cshtml`, `src/wwwroot/css/admin.css`, `src/Scripts/admin.ts` and its modules in `src/Scripts/admin/`

**Decisions:**
- **Site in the URL:** `/admin/{site:adminsite}/{section}` (`indoor`, `outdoor`; anything else 404). The section is the sub-nav title in kebab case. No Indoor/Outdoor switch; the dashboard row picks the site. Club-wide pages use `/admin/{site:adminclub}/…` (`club`), so the area code flows through the layout, sub-nav and History like a site's; History's route takes `adminarea` (either), and club history rows are the ones with no `SiteId` (approved 2026-11-21). **Editor URLs keep the row id** (`/rates/1`), never a slug or the Data Value Key, which staff can change (approved 2026-11-21).
- **Dashboard:** What's New live today, ending in 7 days and scheduled (club date, `ClubTime`), then the site-area table: the **Rochester Tennis Connection** row first, then Indoor and Outdoor; Site Area, Last Updated (the latest save on any of the area's rows; the club row's is the latest on any club row) and, for a site in Seasonal Maintenance Mode, its Checklist button (pattern 21). A row opens on click and has the row menu with **Manage** (approved 2026-11-21).
- **Last Updated (approved 2026-11-21):** date and time only, blank when unchanged since the import; hovering shows "By {staff name}" (`Shared/_LastUpdated.cshtml`, the name from `Rtc:Staff`).
- **Bars:** one sticky header. The top bar has the dashboard icon (`admin-i-dash`), "RTC Staff: {site}", the staff name and Sign out; it's `--rtc-navy` (#0b1a3a, the prototype's dark blue) with white text on every area (approved 2026-11-21). Then the **breadcrumbs** bar (approved 2026-11-21): light grey, 0.875rem, {grid icon} Dashboard / {area} / {section} / {page}; the current page is bold, not a link; each crumb shrinks to "…" (at least 4.5rem) when space runs out, except a crumb of 9 characters or fewer, which keeps its own width so it isn't padded out (`admin-crumb-fit`), in CSS, and hovering shows the full text; below `md` the club reads "RTC" in the top bar and its crumb. A page names itself in the last crumb with `ViewData[ Crumb.TitleViewDataKey ]` when that differs from its title: the row's name alone, never "Edit …" or "Promote …" (an update's or event's title, a promotion's event, a rate's, due's or Pro Shop item's name, and the same on its History page; Terry, 2026-11-21), and a field with `data-crumb` renames it live once it changes (`Scripts/admin/crumbs.ts`). Then the sub-nav: the site's sections (`SiteSections`) with the page's actions on the right (`@section SubNavActions`: **View History**, the Usage and Checklist buttons of patterns 20 and 21). Below `md` the name and Sign out are replaced by a borderless profile icon (`admin-profile-btn`, `#admin-i-user`, the staff name as its tooltip) opening a menu with the name and Sign out (Terry, 2026-11-22, replacing the `…` menu that also held the sections). **Page bar and area dashboards (Terry, 2026-11-22, replacing the sub-nav of section tabs and its › picker):** each area (Indoor, Outdoor, Rochester Tennis Connection) has a dashboard at `/admin/{site:adminarea}` (`Pages/Admin/Area/`): a table of its sections with a summary each ("6 dues", "2 groups · 24 items", "2 live · 0 scheduled"), opened by the main dashboard's Manage and the area's crumb. Each section's row starts with its icon (`SiteSections.Section.Icon`, a symbol in `_AdminIcons`): Font Awesome Free solid list (Details), address-book (Membership), store (Pro Shop), users (Programs), bullhorn (What's New) and trophy (Events), and Claude's solid court, frame plus service boxes, for Court Details (approved 2026-11-23). A site in Seasonal Maintenance Mode gets a **Live | Draft** switch above the table, right-aligned (Draft first shown, "What Apply will publish."; Live, `?view=live`, "What the public site shows now."), and its **Checklist** button is on its dashboard only, not every page; the mark-done prompt after a save stays on the section pages (Terry, 2026-11-22). Under the crumbs, every area page has one **page bar**: the page's title as its `h1`, "{parent}: {title}" (Terry, 2026-11-22): the parent is the previous crumb as a link (blue, no underline), left out when it's the Dashboard except on an area dashboard, which reads "Dashboard: Indoor Site" (Terry, 2026-11-22); the title is the last crumb (the section, or the row's name, renamed live with the crumb); the whole line is cut short with "…" (approved 2026-11-22). On a page editing a Seasonal Maintenance draft, an amber **Maintenance** chip follows the title, with a tooltip saying saves go to the draft (Terry, 2026-11-22; not on the area dashboard, which has its Live | Draft switch). The **← Back to {parent}** link is commented out in the layout for now. Then on the right the page's actions in this order: its own buttons (`@section SubNavActions`, `Shared/_ActionButton.cshtml`: Add Due, Add Rate, Add Group, Add Item, Promote Event and Add Update, the two Add Event buttons, an update's Banner and Feature), Usage, Checklist, then View History (`@section SubNavHistory`, `Shared/_HistoryButton.cshtml`). Pages have no title heading of their own. When the title would be cut short, every bar button drops its label to its icon and Back to "← Back" (`is-compact`, `Scripts/admin/subnav.ts`). No title heading under the bars; editors keep a hidden `<h1>`. Icons are `<symbol>`s in `Shared/_AdminIcons.cshtml`, one partial holding every SVG sprite, drawn with `<use>` (approved 2026-11-21).
- **Menus (2026-11-18, modelled on KAT Command Center):** anything that reveals a menu is a Bootstrap dropdown (`data-bs-toggle="dropdown"`, so Bootstrap handles keyboard, Escape and outside clicks) opened by a `…` button, never Bootstrap's navbar hamburger or collapse. The button is `btn admin-more-btn`: white dots on Club Blue with a light border, green on hover and while open. The panel is `dropdown-menu dropdown-menu-end admin-menu`: rounded, shadowed, items with a 1rem icon then the label, `dropdown-header` section titles, dividers; the current page has a green check. Icons are `<symbol>`s in the layout's sprite (`#admin-i-…`). Section headers, sub-menus, icons, filter inputs and pickers inside menus follow KCC (`C:\BTR\Camelot\Extensibility\KAT.Command.Center\src\Client`: `kcc.components.scss` `kcc-head-menu`/`kcc-ctx-menu`, `Typescript/picker.ts`) as they're needed; only the simple version exists now.
- **Pickers (approved 2026-11-18; `src/Scripts/shared/picker.ts` since 2026-11-29, Charged on `Membership/Due.cshtml`, Brochure on `SiteDetails/Index.cshtml`):** every admin `<select>` carries `data-picker` and stays in the markup, so binding, rule messages and the unsaved-changes guard work unchanged, and the page still works without the script. The script hides it and puts a button styled like a `form-select` in its place, showing the chosen option, or the placeholder in muted grey. The button opens a dropdown styled like `admin-menu`: one row per option, the chosen one marked by a 0.4rem RTC navy dot with KCC's glow (`0 0 6px` at 70% of the dot's colour; light blue in dark mode; approved 2026-11-21, replacing the green check). Options: a search box (`data-picker-search`), a muted second line per option (`data-note`), a chip after an option (`data-chip`, `data-chip-tone`), an `<optgroup>`'s label as a `dropdown-header` over its options (Terry, 2026-11-24), and the chosen option listed first after None with a divider under it (`data-picker-picked-first`, the document pickers; Terry, 2026-11-24); the first Escape clears the search, the next closes (approved 2026-11-21). Image fields have their own picker (pattern 27). The placeholder (`<option value="">`) is never a row. An optional select (`data-picker="optional"`, e.g. Brochure) lists its empty option as the first row ("None") with a divider under it, so it can be cleared (Terry, 2026-11-18). Arrows move, Enter picks, Escape closes, a letter jumps to the next option starting with it. A field with an error gets the red border. The select's `id` moves to the button, so the label and error links reach it; the label focuses the button without opening it. On the closed button ↑ or ↓ opens the list on the chosen row (caught on `window` before Bootstrap's capturing handler, which focused the first row; fixed 2026-11-20), and a letter picks its match at once. Bootstrap's dropdown does the opening, closing and outside clicks. Inside an `admin-table-card` (the dashboard's Current Season) the list uses fixed placement, like row menus, so the card's sideways scroll doesn't clip it, and takes the button's width as its minimum (Terry, 2026-11-22). Single select only; multi-select, icons and typed text come when asked for (modelled on KCC's `picker.ts`). **Extras designed in the Court Availability v2 prototype (Terry, 2026-11-25), built with Phase 4's booking dialog** (its menus go on the public site in `rtc.css` colours: square corners, a plain 1px border, a green glowing dot, focus outline for the keyboard only): typed entries ("Use '{typed}'", Enter too, kept as a new option); multi-select, picked rows anchored at the top and clicked again to remove; a control beside an anchored row (a player's rate picker, its menu fixed so the scrolling list doesn't clip it, the whole row shaded on hover); option groups in side-by-side columns with the menu's right edge on the button's; the closed text cut short before the chevron, with a popover listing everything when it's cut; chips are the admin chip.
- **One shared picker (approved 2026-11-29, RTC-15 step 5a; amends the Pickers line above):** admin and the public site use one picker, `Scripts/shared/picker.ts` (`admin/picker.ts` and the dialog's `rtc/pick.ts` are gone). `startPickers( look )` builds every `select[data-picker]` in scope, `makePicker( select, look, options )` builds one made later, `syncPickers()` redraws every picker after a script changes options or value (and forgets ones no longer on the page), and `picker:refresh` on a select redraws that one. **A class set per stylesheet:** `adminLook` uses the `admin-picker-*` names and `publicLook` the `rtc-pick-*` names, so neither stylesheet's look changed; a look also names the containers whose pickers place their menu fixed (admin: `.admin-table-card`, a scrolling dialog; public: a player's rate cell, a scrolling dialog). Every picker redraws its list each time it opens. Searching hides a group's header when none of its options match, and "No matches." and "Use '{typed}'" share one spot at the bottom. **New attributes, usable anywhere:** `data-picker-typed` ("Use '{typed}'", Enter too, kept as a new option; needs `data-picker-search`), `data-picker-columns` (each option group in its own column, the menu's right edge on the button's), `data-picker-button` (classes on the button, beside `data-picker-class` and `data-picker-menu`), and `options.headControl` (a control at the right of the first column's header whose clicks leave the menu open: the dialog's Guest Fee switch). A search box outside a picker can share "the first Escape clears the search" with `data-picker-find`. A button with no select id is `picker-N`. Admin has no CSS for columns until an admin page asks for them.
- **Menu placement (approved 2026-11-29, Terry's question; replaces "opens below and the page scrolls to it"):** `pickerPopper( fixed )`, also used by the image picker (pattern 27) and the dialog's Players and Paid menus, measures against the visible window, or a scrolling box that would cut an absolutely placed menu off: a menu that fits below opens below; one that fits only above opens above; one that fits neither way opens toward the larger space, cut to that space with its list scrolling (a menu that doesn't scroll keeps its height). The side holds while the menu still fits there, so a search that shortens the list doesn't jump it and a menu above stays against its button (the search calls `Dropdown.update()`); a menu that outgrows its side, or is scrolled out of room, is placed again by the same rules. The page never scrolls to an opening menu. Picker menus and the image panel sit above the sticky header (`--bs-dropdown-zindex: 1025`).
- **Save and Cancel:** every admin form ends with `<partial name="_FormButtons" />`: **Save**, **Cancel** (solid grey, like View History and every dialog's Cancel; approved 2026-11-21), then the error alert. Cancel goes to the page's parent: a child editor sets `ViewData["CancelUrl"]` (a rate goes back to Court Details); a section page goes to its area dashboard (Terry, 2026-11-22), and a page outside an area to the dashboard. A page can add chips after the page bar's title with `@section TitleChips` (a program's "{Group} Program"); page-bar chips have uneven block padding so their text is centred (Terry, 2026-11-22; confirmed 2026-11-22). With unsaved changes, Cancel asks first like any other link (2026-11-18).
- **Input class:** a page binds a nested `…Input` class, never the entity, and copies fields across itself (no mapper).
- **Fields:** money in dollars with `$` (stored as cents); no `type="number"`: text boxes with `inputmode`, Bootstrap prefixes and suffixes, `data-number="money|percent|whole"` filtering keystrokes, suffixed boxes right-aligned, numbers read US-style. Dates use the date picker, times a 30-minute picker. Blank text is null; line breaks are `\n`.
- **Validation:** server only, no jQuery. One `[Rule("…")]` message per Input property, stating a valid value; `RuleMessagesFilter` swaps any error on that field for it. Cross-field rules use the same message. A bad field has a red border and a "!" before its message. `_FormErrors` under Save lists "Label: message" in form order, linked to each field; after a failed save the page opens at that alert. Labels don't repeat the page or section; `[SummaryLabel]` gives the error list a fuller name where two labels match.
- **Unsaved changes:** `data-guard` forms ask in a Bootstrap dialog before any link or Sign out ("Stay on this page" / "Leave without saving"); a form shown with errors counts as unsaved. **Back** gets the same dialog (approved 2026-11-21): once a form has changes the page adds one history entry for itself, Back lands there, and Leave goes back past it. Reload and closing the tab keep the browser's prompt.
- **Confirm:** `data-confirm` (plus `-title`, `-button`) asks first in a Bootstrap dialog. Every Delete adds `data-confirm-tone="danger"`: the header is tinted red with a red title and the confirm button is `btn-danger`, as in KCC's delete confirms (Repository Status); other confirms (Restore) keep a primary button (Terry, 2026-11-18).
- **Saving:** `ContentHistoryWriter.AddChanges` adds a `ContentHistory` row with only the changed fields, before and after, or the page says "Nothing changed." Then redirect with `TempData["Message"]` (green) or `TempData["Error"]` (red); a success message has an X and closes after 5 seconds, waiting while the pointer or focus is on it (approved 2026-11-21). **Last save wins**; there's no edit-conflict warning. Placeholders are dimmer than typed text everywhere.
- **History:** its URL is the page's own URL plus `/history` (`/admin/indoor/court-details/rates/1/history`), with no query string except `?p=2` for older pages; each page with View History is listed in `History/Services/HistoryOwners.cs`, which gives History one route per owner and the crumbs between the section and "Edit History" (the row's name, e.g. the update's title). There's no Return to Edits: the crumb before "Edit History" goes back (approved 2026-11-21). It lists the saves made on the page you came from (and its child rows). A field holding another row's id shows that row's name (an update's Event, an event's Series, Site and Entry Form, a site's Brochure; 2026-11-21). Each card: "{Page or item} modified on {date} · {who}", Field / Before / After, "Changed since; now …". **Restore this Change** puts back that save's Before values only, confirms first naming each field, is its own card, and hides when nothing would change. **Collapsing (approved 2026-11-19):** the card title is a button (Bootstrap collapse) with KCC's chevron, pointing right when closed and turned down when open; cards start collapsed, the whole header toggles, and Restore this Change sits inside the card under the changes, its right edge on the table's (Terry, 2026-11-19). A collapsed card shows one border and rounded header corners (`admin-collapse-head`, also used by the Data Key Usage cards). **Scrolling inside a bordered box (Terry, 2026-11-19):** a thin scrollbar with a clear track, kept inside the rounded corners (tables, the Data Values list, code cards). **Paging (Terry, 2026-11-19; built 2026-11-19):** 25 cards a page, newest first, with ‹ Previous / Next › links under the cards and "Page N" between them; no purge. Older pages are `?p=2`, `?p=3`…; a page past the end, or below 1, is 404. Restore always returns to page 1, where its card lands.
- **History labels (approved 2026-11-18):** History stores column names and shows each field's current form label, so a renamed label shows on old cards too. An Input class names its table with `[EditsTable( nameof( Site ) )]`; a property whose name differs from its column adds `[EditsColumn( nameof( CourtRate.HourlyCents ) )]`. The label is the property's `[SummaryLabel]`, else its `[Display(Name)]`, else its name (`HistoryLabels`). `IsDeleted` shows as "Deleted" and `Sort` as "Order"; any other column no form edits keeps its code name.
- **Wording:** labels and headings capitalize every word except articles. Tab title: "{header} · {site} · RTC Staff".
- **Tables:** `admin-table-card` + `admin-table` (admin CSS only). Sorting when asked for. Cells align to the top, so the grip, the row menu, chips and every cell's text line up on the row's first line (Terry, 2026-11-22, replacing middle alignment); a `btn-sm` in a cell has negative block margins so it doesn't grow the row. A list page has no `<h2>` bar of its own; its Add buttons sit right-aligned above the table (approved 2026-11-21).
- **Rows open on click (approved 2026-11-21):** a row that opens an editor shows the pointer and its highlight on hover (no underline), and a click anywhere on it opens it, except the grip, the row menu and 12px around them, or a click that only closes an open menu. The name is a real link, so Tab, Enter and Ctrl+click work.
- **Row menu (approved 2026-11-21, modelled on KCC's CalcEngines row actions; replaces pattern 15's Row buttons):** every row that opens on click has one (`Shared/_RowMenu.cshtml`, `Admin/Models/RowMenu.cs`, `Scripts/admin/row-menu.ts`). The first cell is the grip (if the list reorders), a muted "…" button (grey circle on hover and while open), then the title. The menu uses the picker's style: **Edit** (pencil; **Manage** on the dashboard), any extra links the page adds (What's New's banner and feature pages), a divider, then **Delete** (trash, red) through the red confirm, or the page's own wording ("Remove Update"). A row staff can't delete shows Edit only. Tab reaches it after the grip; Enter opens, arrows move, Escape closes back to the button, and Cancel on the confirm returns focus there. A menu item can open a dialog instead of a page (`RowMenu.DialogAction`).
- **Tables on phones (2026-11-18, modelled on KCC's Releases page):** below `md` each row becomes a block inside the same card, CSS only: the first cell is the row's title, full width and bold; the other cells sit two to a line, each with a small muted label above its value from the cell's `data-label` (so every cell but the first and the actions has one); an empty cell is hidden; the `admin-cell-actions` cell becomes a row of buttons along the bottom. The header row is visually hidden. Public-site tables keep RTC-01's rule (scroll inside their wrapper, first column fixed) unless a page decides otherwise.

## 15. Court rates and the list editor (approved 2026-11-18)
**What:** a list of child rows on a parent page (rates on Court Details), each with its own edit page, plus a list inside a form (a rate's times).

**Example files:** `src/Data/Models/CourtRate.cs`, `src/Pages/Admin/CourtDetails/Index.cshtml(.cs)`, `Rate.cshtml(.cs)`, `_WindowRow.cshtml`, `tools/Rtc.Import/Tables/CourtRateSeed.cs`. Repeated for Membership Dues (`src/Pages/Admin/Membership/Index.cshtml(.cs)`, `Due.cshtml(.cs)`, 2026-11-18). Two levels deep on Pro Shop (`src/Pages/Admin/ProShop/Index.cshtml(.cs)`, `Group.cshtml(.cs)`, `Item.cshtml(.cs)`; approved 2026-11-18).

**Decisions:**
- **List:** an admin table with the grip to reorder (pattern 17; it replaced ↑ ↓, approved 2026-11-18); each row opens on click and has the row menu (pattern 14) with Edit and Delete, which confirms first. Built-in rows show a "Built in" badge and no Delete. The parent's own fields come first under their own heading, with Save and Cancel; the list follows under its heading with its Add button (Membership: fees, then dues; Court Details: Reservations, then rates; Terry, 2026-11-18).
- **Row buttons:** replaced by the row menu (pattern 14, 2026-11-21). Add buttons stay text.
- **A list of lists (Pro Shop, approved 2026-11-18):** the top list is a table like the dashboard's (Price Group, Items, Last Updated); a row opens on click, and its menu says **Edit** and Delete (2026-11-21). It opens the row's own page: its fields first (Save stays on the page, Cancel goes to the top list), then its children as this pattern's list. Add opens the same page with only the fields and "Save the group, then add its items."; after Save it opens as Edit. A child's page is headed "{Add|Edit} {parent} Item", has no picker for the parent (children never move), and Save and Cancel return to the parent's page. Last Updated is the latest save on the row or any of its children; reordering doesn't count.
- **Soft delete:** every list row staff can delete gets `IsDeleted` (kept by Terry, 2026-11-18), because History only restores rows that still exist; rows bookings point at need it as well. Deleted rows leave the list and pickers, and History can restore them. Name and Key stay unique among rows that aren't deleted (filtered unique indexes); a restore that would clash is refused with a red message. Once bookings exist, the delete confirm says how many upcoming bookings use the row.
- **Deleting a parent (approved 2026-11-18):** only the parent is flagged and gets a "deleted" card; its children keep their own `IsDeleted` and leave with it, because every page reads children only through a parent that isn't deleted. Restoring the parent's card brings back the children that were showing when it was deleted; a child deleted earlier stays deleted. The confirm says "The entire {group} group and its N items will no longer be listed. View History can restore them."
- **Fields by kind:** the editor shows sections by the row's built-in `Kind`, which staff can't change (`HasHourly`, `HasWindows`, `IsPromotion`, `HasAvailability` on the PageModel). No Kind-specific fields on other kinds are saved.
- **List inside a form:** Add and Remove buttons with no reload; `src/Scripts/admin/form-fields.ts` renumbers the rows so they bind as `Input.Windows[i]`.
- **Parent and child history:** the parent's View History shows its own saves plus every child added, changed, deleted or restored, headed by the child's name (`ContentHistory.ItemName`, `SiteId`). A child's View History shows just that row. An "added" card has no Restore. Reordering isn't recorded.
- **History two levels deep (approved 2026-11-18):** Pro Shop's View History shows every group and item save on the site. A group's View History (`history/PriceGroup/{id}`) shows the group's saves plus its items'; an item's shows just the item. Both return to the group's page: History takes `backId`, the `id` of the `back` page. A child with no `SiteId` of its own (`PriceItem`) takes it from its loaded parent when the history row is written, so History's site filter and the dashboard's Last Updated include it; Restore loads the row's parents first for the same reason. The sub-nav marks the section whose folder holds the `back` page.
- **Availability:** Always, From …, Until …, Expired, from optional `AvailableFrom`/`AvailableUntil`.

## 16. Code structure and style (approved 2026-11-18)
**What:** where files go, how they're named and how C# is laid out. Applies to every new file.

**Folders (the web project is directly in `src/`, no `.slnx`):**
- **`Pages/` feature folders:** a folder holds its pages, PageModels and the partials or helper classes only it uses. `Account/` (sign-in). `Admin/` (dashboard) with one folder per area (`SiteDetails/`, `Membership/`, `CourtDetails/`, `ProShop/`, `History/`). Admin-wide helpers stay in `Admin/` (`Forms/`, `Models/`, `Services/`). `Shared/` holds layouts and partials used by several features.
- **`Models/` and `Services/` inside a feature folder (Terry, 2026-11-24):** a feature's classes that aren't pages go in `Models/` (records and classes that hold information, a partial's model or a shared `…Input` included, even with a small `LoadAsync`) or `Services/` (classes that do work: lookups, writers, checks, the prompt and report builders; static, called directly, not registered for DI, unlike `Infrastructure/`). A service's own small result records stay in its file. The folder is made only when the feature has such a file. Attributes, filters and a base PageModel stay beside the pages (`Forms/`, `History/`, `ChecklistEditsFilter`, `ProgramStepModel`). **Namespaces don't change:** a file in `Admin/Media/Services/` is still `Rtc.Web.Pages.Admin.Media`, as `Data/Models/` is `Rtc.Web.Data`.
- **`Configuration/`:** `RtcOptions` and `rtc-schema.json`, the JSON schema every `appsettings*.json` names in `$schema` (the importer's too). Namespace `Rtc.Web.Configuration`.
- **`Data/`:** `RtcDbContext`; entities in `Data/Models/`, still namespace `Rtc.Web.Data`. An enum or small record lives in its entity's file.
- **`Infrastructure/`:** only what isn't a feature (service registration, `ClubTime`, email, `ImageResizer`, later markdown). One namespace, `Rtc.Web.Infrastructure`; a sub-folder only groups several files of one piece (`Email/`).
- **`GlobalUsings.cs`** in each project holds the project's common namespaces (`Rtc.Web.Configuration`, `.Data`, `.Infrastructure`).
- **Static files:** `wwwroot/css/admin.css` for admin; the public site gets its own stylesheet. Bootstrap through LibMan into `wwwroot/lib` (minified files committed, no restore step).
- **Scripts (TypeScript, Terry, 2026-11-20):** written in `src/Scripts/`, never in `wwwroot/js`. `Microsoft.TypeScript.MSBuild` compiles them on every `dotnet build` (F5 and publish included) into `wwwroot/js`, which is build output and git-ignored; no npm, no bundler, no source maps. `src/Scripts/tsconfig.json` is strict (unused locals and parameters are errors), and a type error fails the build. Admin: `Scripts/admin.ts` is the one entry, loaded with `<script type="module">`, and starts one ES module per feature in `Scripts/admin/` (`picker`, `row-sort`, `row-menu` with row click, `confirm`, `unsaved-guard`, `staff-text` with History's preview toggle, `whats-new-preview`, `image-picker`, `media-upload` (the Media grid's drop box and search), `media-batch`, `card-sort` (a gallery's card order), `documents` (the document pickers), `phone-add`, `switches`, `alerts` with tooltips and popovers, `side-panel` with the Usage filter, `maintenance` (the checklist), `crumbs` (live breadcrumb names), plus `Scripts/shared/banner` (the banner strip's fade, for the public site too), `Scripts/shared/submenu` (a list inside a Bootstrap dropdown that opens in place or as a flyout, flipping left when there's no room: `data-submenu`, `data-submenu-toggle`, `data-submenu-panel`, open as `.is-open`, and each side's CSS decides in place or flyout; a click (or →) opens it, and hover opens it too only on a `[data-submenu]` that also has `data-submenu-hover`, none today (Terry, 2026-11-24); a flyout's edge lands on its menu's border so the two read as one; admin's Move To and the public menus, Terry, 2026-11-24), `form-fields` for list rows, number boxes, fills and the error scroll, and `dom` helpers such as `postJson` with the antiforgery header). Each module exports `start…()` functions; imports name the `.js` file (`./admin/picker.js`). The public site's entry is `Scripts/rtc.ts`, starting its feature modules in `Scripts/rtc/` (`club-photos`) and the shared `banner` and `submenu` (Terry, 2026-11-25). Bootstrap's global comes from `Scripts/bootstrap.d.ts`, which declares only the parts used; add to it when a script uses more. The layout's `<script type="importmap">` comes from `RootedImportMap.For( Context )`, so every module loads by its fingerprinted URL on nested pages too. `Rtc.Web.csproj` runs tsc before static web assets are resolved, so a clean clone's first build serves the files.
- **Importer:** one step per table in `tools/Rtc.Import/Tables/`, `{Table}Import` or `{Table}Seed`. The C# layout rules below apply to `src/` only; the importer keeps its old layout, since it's deleted after cutover (2026-11-18).

**Naming:** an admin route ends in its sub-nav title in kebab case, and its PageModel has `public const string Title`. A form binds one nested `…Input` class with its rule messages as constants. One public class per file; small types used only by their owner nest inside it.

**Front end:** Bootstrap for layout and components wherever it has one; custom CSS only for overrides, or a shared component Bootstrap lacks. Vanilla TypeScript with no framework, never jQuery; helpers are added as needed.

**C# layout (Terry's examples in commit "Code Review Preferences"):**
- A guard whose block would be only `return …`, `throw …` or `continue` is one line: `if ( changed.Count == 0 ) return false;`. So is a `?? throw …` on an assignment: it stays on the assignment's line.
- A call, array or initializer split across lines ends with its closing `)`, `]` or `}` on its own line, lined up with the start of the line that opened it:
  ```csharp
  Add( db, entry, pageTitle, itemName, action, changedBy, changedAt,
  	changed.ToDictionary( p => p.Metadata.Name, p => p.OriginalValue ),
  	changed.ToDictionary( p => p.Metadata.Name, p => p.CurrentValue )
  );
  ```
  A lambda or initializer that is the last argument may close with `} );`.
- A blank line between the steps of a method: after the variables a step needs, around each `if` / loop block, before the final `return`.
- A long fluent chain puts each call on its own line.

## 17. Drag to reorder (approved 2026-11-18)
**What:** a grip at the left of each list row's first cell; dragging it (or Alt+↑ / Alt+↓ on it) moves the row and saves the new order at once. Modelled on KCC Settings, as in `Prototypes/admin-price-lists.html`.

**Example files:** `src/Scripts/admin/row-sort.ts`, `src/wwwroot/css/admin.css` (`admin-drag-handle`, `admin-cell-sort`, `admin-is-dragging`, `admin-drag-placeholder`, `admin-is-arrived`), `src/Pages/Admin/Services/RowOrder.cs`, `OnPostSortAsync` on `src/Pages/Admin/ProShop/Index.cshtml.cs`. Also on Membership Dues, Court Rates and a group's items (`OnPostSortItemsAsync`).

**Decisions:**
- **Markup:** the list's `<tbody>` has `data-sort-url` (the page's Sort handler); each `<tr>` has `data-id` and `data-name`. The first cell is `<div class="admin-cell-sort">` holding the grip (`<button class="btn admin-drag-handle" data-drag>` with `#admin-i-grip`, `aria-label="Move {name}"`, title "Drag to reorder (Alt+↑ / Alt+↓)") and the row's name. Every row reorders, built-in ones included.
- **Dragging:** pointer events with capture, so mouse, pen and touch work the same (the grip has `touch-action: none`). The row floats under the pointer while a dashed placeholder shows where it will land; nothing moves until release. The page scrolls when the pointer nears the sticky header or the bottom edge. Escape cancels. It works in the phone card layout too.
- **After a move:** the row flashes green, its grip keeps focus, and a hidden live region says "{name} moved to position N of M."
- **Saving:** a Razor Pages JSON handler on the same page (RTC-00), `OnPostSort…( [FromBody] int[] ids )`, posted by `fetch` with the antiforgery token in the `RequestVerificationToken` header (read from the page's hidden token input; Razor Pages checks it as for any POST). The body is every row's id in the new order. `RowOrder.Apply` sets `Sort` 1..n only when the ids are exactly the rows the list shows; otherwise nothing changes, the handler puts `RowOrder.StaleMessage` in `TempData["Error"]` and returns 409. On success it returns 204.
- **Failure:** any failed save reloads the page, so it shows the saved order and the red message (a 409's) or nothing (a dropped connection).
- Reordering isn't recorded in History and doesn't change Last Updated (pattern 15).

## 18. Staff text: markdown, value tokens and Page Text (approved 2026-11-19)
**What:** one renderer for the markdown staff write, with value tokens filled from the database; the Page Text editor (textarea, live preview, Data Values list); and the guards that keep tokens from breaking (delete warning, key lock). The base for the updates, events and program editors (Terry, 2026-11-19).

**Example files:** `src/Infrastructure/StaffText/StaffText.cs` (renderer), `DataValues.cs` (token names, values and uses), `PageBlocks.cs` (the blocks public pages show), `src/Pages/Admin/PageText/Index.cshtml(.cs)`, `Block.cshtml(.cs)`, `src/Scripts/admin/staff-text.ts` (`data-staff-text` and `data-history-preview`), `History/MarkdownAttribute.cs` and the text cards in `History/Index.cshtml`, `tools/Rtc.Import/Tables/PageTextSeed.cs`. Guards on `src/Pages/Admin/ProShop/*` and `History/Index.cshtml.cs`.

**Decisions:**
- **One renderer:** `StaffText.Render( markdown, values, preview, pathBase )` serves the admin preview and, later, the public pages. Markdig with raw HTML off (typed HTML shows as text). Tokens are replaced before markdown, each value backslash-escaped so it can't add formatting, so a token works inside a command: `[Courts are [indoor.rates.court-time.hourly](value) an hour](bold)`. A command can't hold another command (markdown links don't nest).
- **Section headings (Terry, 2026-11-24):** staff start a section with `#`, never `###`; the renderer shifts every heading down two levels (`#` → `<h3>`, capped at `<h6>`), since staff text sits under its page's `h1` and `h2`. The admin preview and History keep them modest (bold, navy, about body size); the Formatting pane lists **Section Heading**.
- **Commands** `[text](bold; italics; underline; color: red)`: `;` between them, any CSS colour word or `#rgb`/`#rrggbb`. An unknown command or colour blocks Save.
- **Links:** `https://`, `http://`, `tel:`, `mailto:` and site paths starting with `/` (prefixed with the path base). Other sites and PDFs open in a new tab. Pictures aren't allowed.
- **Token names** (RTC-07, 2026-11-18): `{site}.site.{field}`, `{site}.dues.{key}.{field}`, `{site}.rates.{key}.{field}`, `{site}.{group}.name`, `{site}.{group}.{item}.{field}`; names match ignoring case. `DataValues.LoadAsync` lists every value of both sites with its group heading and label; only rows with a Data Value Key appear (an item needs its group's key too). One format per field (money "$24" / "$24.50", "10%", "August 31, 2026", "7 days"). **Rate times (Terry, 2026-11-19):** `.times` is every time joined ("Mon–Fri 4:00 PM–10:00 PM; Sat, Sun 8:00 AM–10:00 PM"); `.times.mon` … `.times.sun` is that day's hours ("8:00 AM–10:00 PM", blank on a day the rate doesn't run); `.days` lists the days, three or more in a row as a range ("Mon–Fri", "Mon–Sun", "Fri, Sun"), and `.days-full` the same with full names ("Monday–Friday") (approved 2026-11-19). A rate's When chip covers all of them.
- **Problems:** an unknown name, unknown command or bad link **blocks** Save; a value blank right now is a **reminder** only. The preview marks blocking problems in red where they sit and blank values grey "(blank now)", and lists both under the preview. Save gives the field its one rule message (pattern 14) and reopens with the marks. The public page shows nothing for either.
- **Page Text pages:** `/admin/{site}/page-text` lists the site's blocks from `PageBlocks` (Block, Shown On, Last Updated; a badge for an empty block); no Add, Delete or reorder. The editor is `/page-text/{id}`: **Text** and **Preview** are headings on one line with an unbroken bottom border when side by side (from `lg`; both scroll with the page, no sticky preview, 2026-11-21); below `lg` Preview drops under the textarea with its own heading and border (approved 2026-11-21). The two headings are 1rem bold, the size of an input's text; side by side, the preview is at least the textarea's height, and a new preview grows the textarea to fit it, so their bottoms line up; the textarea can always be dragged smaller (`staff-text.ts`, Terry 2026-11-22, after the textarea wouldn't shrink; confirmed 2026-11-22). **Data Values** (filter box, **Insert** puts `[name](value)` at the cursor) and **Formatting** open as side panes from buttons in the Text heading's row (pattern 20). Save returns to the list.
- **Text in History (approved 2026-11-19):** an Input property marked `[Markdown]` is staff text. Its save shows no Field / Before / After table: the card title gets a document icon and reads "{Page}: {block}" ("Page Text: Court Time"), and the body has a Before card and an After card, side by side from `lg` and stacked below. Each has a **Preview** toggle (right of its heading) that swaps the markdown for the rendering, headed by an info alert "Note: Tokens are filled with today's values." (Terry, 2026-11-19). "Changed since this save" sits in the After heading; Restore's confirm says "Puts back the Before text." A save mixing text and other fields shows the table, then a labelled Before/After pair per text field. History shows other long values with their line breaks.
- **Which box Insert fills (Terry, 2026-11-26):** the text box used last; on load, the first visible one. With two or more boxes on a page, the Data Values pane's title names it, "{Box Label} Data Values" ("Take Note List Data Values"), following each box as staff click into it, and a box's own Data Values button makes that box the target. With one box the title stays "Data Values". Before this, boxes on the page at load never became the target, so Insert did nothing.
- **A text box's panes (Terry, 2026-11-26), on every page with a text and preview box:** Data Values and Formatting are outline primary buttons. A pane opened from a box's button belongs to that box: only that button shows active (not every box's), clicking another box's button moves the pane to it, and clicking the same button closes it. Moving into any other field on the page (another text box, any input or picker) closes the pane, so it never looks tied to the wrong box; its own box, and the pane's filter, keep it open (`side-panel.ts`).
- **Line breaks inside a bullet:** end the line with `\` and indent the next line two spaces; it renders as a `<br>` in the same bullet, the second line lined up under the first's text.
- **Live preview:** `OnPostPreview` on the editor page, a JSON handler posted 400 ms after typing stops, with the antiforgery header; a slower earlier reply never replaces a newer one. The first preview is rendered with the page.
- **Blocks are fixed in code:** `PageBlocks.All` names each block (page, key, title, where it shows, which sites). The importer seeds one empty `PageText` row per block per site, so every block has a row and an id. With no blocks for a site (today, 2026-11-19: page copy goes in the Razor pages), `SiteSections.ForSite` leaves Page Text out of the sub-nav and its list returns 404 (RTC-11).
- **Guards (Pro Shop; Membership Dues and Court Rates built 2026-11-19):** `DataValues.LoadUsesAsync` scans every saved text once per page; `UsedUnder( uses, prefix )` gives the locations using a row (page texts and code, pattern 19). A used row's delete confirm adds "It's used in 1 location: Page Text · Indoor › Court Time. It'll show nothing in its place until it's restored." A used Data Value Key can't change or clear (Save fails with its rule message, "A key that's in use can't change."), and History refuses a restore that would change it. A group's key can't be `dues`, `rates`, `site`, `indoor` or `outdoor` (a site code would make a site-less name read as another site's).
- **Usage chip (Terry; approved 2026-11-19):** a used key's label is followed by a pill chip "Used in N Locations" (`Pages/Shared/_UsageChip.cshtml`, styled after KCC's `kcc-chip`). Clicking it opens the page's Usage side pane filtered to that field's locations; the grey X clears the filter (pattern 20, replacing the chip's modal, 2026-11-21). **Value chips (Terry; approved 2026-11-19):** the same chip follows the label of a field that is a data value (Ball Machine Fee, a rate's Per Hour, its When heading for Times) when something uses it. On every admin field that holds a value: Site Details, Membership, Court Details, the due, rate, Pro Shop group and item editors (2026-11-19); each page model maps a field to its name (`Usage( "hourly" )`) through `UsageChip.Value`. A chip and its label sit in `admin-label-row`. **Popovers** (none in use now): a header's arrow, when it points up, takes the header's grey, and popovers sit under the sticky header (z-index 1019); `admin-popover-md` makes one 26rem wide.

## 19. Values in Razor and the key scan (approved 2026-11-19)
**What:** page code reads the same names staff use in text, and a build step finds every name the code uses, so the delete warning and key lock (pattern 18) cover code too. Needs one working example and a walkthrough before it's repeated.

**Example files:** `src/Infrastructure/StaffText/SiteValues.cs` (helpers), `SiteValuesCache.cs` (cache, cleared by any save), `DataValueUses.targets` (the scan, imported by `Rtc.Web.csproj`, writes `obj/…/DataValueUses.g.cs`), `DataValues.cs` (value kinds and raw values, use locations, `UsedIn`, `KeyLockedNote`, `KeyRestoreRefused`), `DataKeyUsage.cs` and `Pages/Shared/_UsagePane.cshtml` (the Usage pane, pattern 20). First use: `src/Pages/Indoor/_CourtTime.cshtml`, a partial holding RTC-11's Court Time copy; the Indoor public page takes the copy inline and the partial goes.

**Decisions (Terry, 2026-11-19):**
- **Helpers:** `@inject SiteValues Values`. `Values.Text( name )` is exactly what a token shows; `Money` (decimal), `Percent` (decimal, 10 for 10%), `Date` (DateOnly) and `Number` (int) give the raw value, the number the database holds before the token's format; `Render( markdown )` renders copy that carries tokens (RTC-11's Court Time text pastes in unchanged).
- **Site-relative names:** code leaves out the site (`site.guest-fee` reads the page's site); a full name (`indoor.site.guest-fee`) reads that site. Stored names keep the prefix; the scan treats a site-less name as used on every site. The site comes from the route's `{site}`, on any page, not only admin: a page shared by both sites puts `{site}` in its route (`/{site}/court-time`), and only a page with a fixed path (`/outdoor`) sets `Values.SiteCode` at the top (Terry, 2026-11-19). No code uses a site-less name yet; the first public page will.
- **Loading (approved 2026-11-19):** one cache for the whole site, cleared by any `SaveChanges` (any save, delete, restore or reorder), so the helpers are plain calls and a public page adds no queries. After a save, the next page that reads a value loads them all once, inside the helper call.
- **Unknown name:** throws in Development; in Production logs an error and shows nothing.
- **Help examples:** a `[name](value)` shown as an example in an admin page writes its `[` as `&#91;`, so the scan doesn't count it (approved 2026-11-19).
- **The scan:** an MSBuild task in the web project, on every build, skipped when no source changed. It reads `.cs` and `.cshtml` for the helpers' literal names and `[name](value)`, and writes a generated list of names and files into the build, which `DataValues.LoadUsesAsync` adds to the uses.
- **Code uses (Terry; approved 2026-11-19):** titled "Razor Page · {file name} · Line {n}" ("Lines {first}–{last}" when a block has several), or "Code · …" for a `.cs` file outside a page. The scan keeps 2 lines above and below each use, merges blocks that overlap or touch, and records the block's lines as written and which lines use a value. A key used in code can't change, and its messages say to ask Terry.
- **Usage (approved 2026-11-19 as the Data Key Usage section; a side pane since 2026-11-21, pattern 20):** an admin page that edits values has a **Usage** sub-nav button with the count, opening one collapsed card per location using any of the page's values (History's chevron toggle). A code card opens to the block with line numbers, tabs kept and the using lines highlighted; a Page Text card opens to the text rendered with today's values. With none, "No staff text or code uses this page's values yet." The page passes its names (`indoor.site.ball-machine-fee`, or `indoor.rates.` for every rate). On Site Details, Membership, Court Details and Pro Shop (2026-11-19); Pro Shop covers every keyed group. Later: a public page's card is titled "{Page Title} · {url}".
- **Page Text cards (approved 2026-11-19):** titled "Page Text · {Site} › {block}", the block's name rather than its key. No page text blocks exist yet, so these cards haven't been seen on screen.

### Pattern 18 applied: What's New (approved 2026-11-21)
The first club page and the second staff text editor. `/admin/club/whats-new` (`Pages/Admin/WhatsNew/`); RTC-03 has the page rules.
- **Example files:** `Index.cshtml(.cs)` (list, Visibility chips, Home Page Preview), `Item.cshtml(.cs)` (update editor), `Event.cshtml(.cs)` (Promote Event), `Banner.cshtml(.cs)` and `Feature.cshtml(.cs)` (switch-enabled settings pages), `Visibility.cs`, `UpdatePreview.cs`, `Infrastructure/WhatsNewBuilder.cs`, `Shared/_WhatsNew.cshtml`, `_WhatsNewCard.cshtml`, `_HomeBanner.cshtml`, `css/whats-new.css`, `Infrastructure/MediaLibrary.cs` and `Scripts/admin/image-field.ts` (image picker), `Scripts/admin/switches.ts`.
- **A public component in an editor:** the editor renders the public partial with the unsaved form merged in (`WhatsNewBuilder.BuildAsync( …, editing )`), posted to a JSON/partial handler as you type. It sits in a white frame (always light, Archivo loaded through the layout's `Head` section) under "Home Page Preview", with "Not live today: {Visibility}" above it when the row isn't live. The list page shows the same preview of what's live today.
- **Settings page behind a switch:** a switch (grey knob when off) enables the fields; off, the fields are disabled and dimmed, and Save keeps their stored values (Banner Settings, Home Page Feature Settings).
- **Staff text uses:** an update's Text counts as a use (type "What's New", location the update's title); deleted updates don't, ended ones do.
- **Image picker:** a picker with search (`data-picker-search`), the photo caption as each option's note, the thumbnail and a red **Remove Image** under it; it lists the first 100 images (`MediaLibrary.PickerSize`; which come first waits for media management, RTC-03) and asks the server for more after 3 letters. Uploading from the picker comes with media management.

## 20. Side panels (approved 2026-11-21)
**What:** one right-side panel in the admin layout for help and tools beside a form, from `Prototypes/admin-side-panels.html` ("buttons where needed").

**Example files:** `Shared/_AdminLayout.cshtml` (`#admin-panel`, the `Panels` section), `Admin/Models/PanelButton.cs`, `Shared/_PanelButton.cshtml`, `_DataValuesPane.cshtml`, `_FormattingPane.cshtml`, `_UsagePane.cshtml`, `_ChecklistPane.cshtml`, `Scripts/admin/side-panel.ts`, panel CSS in `admin.css`.

**Decisions:**
- One Bootstrap offcanvas with no backdrop, so typing and Insert still work; a bottom sheet below `md`. One pane at a time: another button swaps the pane, the same button closes it, Escape closes and focus returns to the button.
- **Panes:** `<section data-panel-pane>` blocks with a title and icon; a page adds its own in the layout's `Panels` section. A page that edits values sets `ViewData[ PanelButton.UsageViewData ]`, and the layout adds the **Usage** button (with the count, even 0) and pane.
- **Where the buttons go:** Data Values and Formatting in the Text heading's row on text editors; Usage and Checklist in the sub-nav beside View History; a row's editor says "{row} Usage".
- **Insert on a phone** closes the sheet, puts the value at the cursor and flashes the textarea. In the narrow panel a value row puts its current value under the name.
- **Usage pane:** "Tokens are filled with today's values" shows only when a text card is listed; "Ask Terry about the code uses." only when a code card is.

## 21. Seasonal Maintenance Mode (approved 2026-11-21, with the draft database)
**What:** a site's brochure update as one step (RTC-12): entering the mode, the checklist, the save prompt and the leave dialog (approved), plus the draft database those pages edit (approved 2026-11-21; RTC-12 has how it works).

**Example files:** `Pages/Admin/Maintenance/Index.cshtml.cs` (Enter, Leave, Check handlers), `MaintenanceChecklist.cs`, `ChecklistEditsFilter.cs`, `Shared/_ChecklistPane.cshtml`, `Scripts/admin/maintenance.ts`, `Scripts/admin/unsaved-guard.ts` (the leave check), `Admin/Services/SiteSections.cs` (`Checklist` notes), `Data/Models/MaintenanceCheck.cs`, and for the draft `Infrastructure/BrochureDrafts.cs`.

**Decisions (approved 2026-11-21):**
- **Entering:** the Indoor and Outdoor row menus on the dashboard end with a divider and **Seasonal Maintenance Mode** (confirm "Start Seasonal Maintenance?", Start). In the mode the row shows a right-aligned **Checklist** button with "n/4" (an rtc-blue chip centred on the icon, white with blue text on hover or while open; approved 2026-11-23) and the menu item becomes **Leave Seasonal Maintenance Mode**, which opens the leave dialog. Entering says "{Site} is in Seasonal Maintenance Mode. Its Checklist is on the {Site} dashboard." (Terry, 2026-11-23).
- **Checklist pane:** "{Site} Checklist", progress bar, "n of 4 done", one row per item with its note, "You're Here" on the current section, a pencil to open the others, ticks saved at once (`OnPostCheckAsync`), then **Leave Maintenance Mode**, always enabled. A page bar button on the site's dashboard (Terry, 2026-11-22, replacing "on every admin page of the site").
- **Items are code constants:** a `SiteSections.Section` with a `Checklist` note is on the list (Site Details, Membership, Court Details, Pro Shop; Programs joins when it's built; Page Text never).
- **Leave dialog:** **Cancel** / **Discard** / **Apply**; Apply is enabled only when every item is ticked. Either way the mode ends and the ticks are cleared.
- **Mark-done prompt:** "Mark {Section} Done?" with **Mark Done** / **Not Yet** and a **Don't ask me again** switch, kept in cookie `rtc-checklist-noask-{site}` (the mode's start time, 1 year, path `/`) until the site next enters the mode. A save counts when it shows any green message but "Nothing changed." (`ContentHistoryWriter.NothingChanged`, the one such text), so deletes, moves and restores count. **When it asks (Terry, 2026-11-23; approved as built 2026-11-23):** the section page's own form Save (Details, Membership's fees, Court Details' Reservations, Programs' Program Details) asks at once, and its Mark Done returns to the site's dashboard. The text reads "You saved a change on {Section}. Mark it complete on the {Site} Seasonal Maintenance checklist?" ("You saved changes on…" and "…checklist before you go?" when leaving; Terry, 2026-11-23). Any other save in the section (a due, rate, Pro Shop group or item, a program step, a list's Delete, Move To or Enabled, a History restore) asks nothing; `ChecklistEditsFilter` remembers the section in a browser-session cookie, `rtc-checklist-edited-{site}` (the mode's start time, then the sections' folders), and leaving the section asks: a link or Sign out to a URL outside the section's path, after the unsaved-changes dialog when there is one (`setLeaveCheck` in `unsaved-guard.ts`). Mark Done or Not Yet clears the note and goes on; X or Escape stays (and the unsaved guard watches again). Back is caught with the guard's extra history entry, added on the first click or key press (Chrome skips one added before), and asks only when the page wasn't reached from the section (`document.referrer`), since the browser doesn't say where Back goes; a link pressed while that entry is in place replaces it. **Accepted limits:** a typed URL, reload and closing the tab don't ask (the note stays and the next link out asks), nor does Back pressed before touching the page or one the referrer guesses wrong.
- **Schema:** `Site.MaintenanceStartedAt` and `MaintenanceCheck` (RTC-07); none of it is recorded in History.

## 22. Editor in steps, rows edited in place (approved 2026-11-22; the steps approved 2026-11-23)
**What:** an editor split into steps (a program's Details, Levels, Schedules, Weekly Hours), each its own page and form, whose child rows (stored inside the parent's row) are edited in place in a grid and kept on the page until the step's Save. Not for children that are their own table rows (RTC-11). Replaces the one-page editor with views (stage 1 and 2).

**Example files:** `Pages/Admin/Programs/ProgramStepModel.cs` (the steps' base: loading, the steps bar's links, Save and Continue), `Program.cshtml(.cs)` (Details, and the Preview handler every step posts to), `Levels.cshtml(.cs)` with `_LevelRow.cshtml`, `Schedules.cshtml(.cs)` with `_SchedulePane.cshtml`, `Hours.cshtml(.cs)`, `_ProgramSteps.cshtml`, `_StepButtons.cshtml`, `_ProgramText.cshtml`, `_ProgramChips.cshtml`, `ProgramChecks.cs`; `Scripts/admin/program-editor.ts` (Details, and starts the step's module), `program-rows.ts` (row editor, page lock, Schedule picker, chip panels and their backdrop), `program-levels.ts`, `program-schedules.ts`, `program-hours.ts`; `staff-text.ts` (`addStaffTextEditor` for an editor added later), `row-sort.ts` (`tr[data-row-follows]`).

**Decisions:**
- **Steps:** one page per step (`/program/{id}`, `/levels`, `/schedules`, `/weekly-hours`), each one form. **Save and Continue** saves the step (a History card when something changed, no message when nothing did) and opens the next; the last step has **Save and Finish** and, while the program is Disabled, **Save and Enable**, both back to the list. **Leave** (to the list, through the unsaved-changes guard) replaces Cancel. The steps bar: a numbered dot per step, a check on a done one, the current one navy; adding opens only Details, and Schedules and Weekly Hours open once the program has a level (a tooltip says why a step is locked). Every step has View History, showing the program's whole history (`HistoryOwners`).
- **Rows in hidden inputs:** Levels are server-rendered rows with hidden inputs (`Input.Levels[i].*` and a `State`: new, edited, deleted), renumbered after every add, delete or drag. Sessions and weekly hours are drawn by script from the page's JSON and written to hidden inputs (`Input.Schedules[i].Sessions[j].*`, `.Rows[r].*`) after every change; a session's saved values ride along as `Original` JSON, so Undo works after a re-shown form. Either way the normal post, validation and guard work unchanged.
- **Row edited in place:** Edit (row menu, a click on the row, or its name) hides the row and moves the form's one editor into a row under it: row 1 the short fields with **Cancel** and **Done** on the right, row 2 the longer text (Text and Preview). Its fields have no names; Done validates and writes the row, marking it New or Edited with **Undo**; Delete (row menu only) strikes it through with Undo; both stay until the step's Save. While a row is in edit, everything else in the page is dimmed and inert (other rows, menus, Add, steps bar, Schedule picker, page bar buttons, Save, Leave) until Cancel or Done (Escape cancels); the form counts as unsaved meanwhile, and Back is accepted as losing the row's edits.
- **Chips with a picker:** a list of ranges in a row (a session's Dates and Skipped) is chips with **+**; a chip or + opens a small panel under it (First Day, Last Day, Remove, Cancel, Done), built like the Weekly Hours time picker. Session dates span two days or more; only a skip's Last Day may be left blank for one day. Done refuses a range that overlaps the list's others. While a chip's panel is open the page is inert behind a clear backdrop; a click outside, Escape or Cancel closes it and undoes its changes (Terry, 2026-11-23). An empty list reads a dim "No dates" or "No skips". A schedule's **Delete Schedule** sits right on its Name row (shown while another schedule stays) and stages the delete: the schedule shows Deleted in the picker and a notice with Undo until Save (Terry, 2026-11-23).
- **Schedule picker:** when a step edits every schedule, a bold "Schedule" label and a picker (pattern 14, no search) choose the schedule shown, once there are two or more; each option shows an Edited chip (the grid rows' Edited chip) while its fields differ from the page as loaded. On Schedules, + Add Schedule sits right above a 2px rtc-navy divider, with its note just under the divider while there's one schedule; the schedule's Name is always shown, with "+ Add Additional Notes" under it opening the Take Note List (open already when it has text); a session's "+ Add Additional Notes" sits under its name the same way. A form shown again opens the first schedule with an error, and an error's link opens its schedule (Terry, 2026-11-23).
- **Programs list callout:** a `tr[data-row-follows]` under a row is its warning callout (from the name to the last column) and moves with it when dragged (`row-sort.ts`).
- **Completeness:** a program needs a level and a class time (`ProgramChecks`); a new one is saved Disabled, and Enabled is refused until it's complete.
- **Session editor columns:** the sessions grid has fixed column widths, and the editor's columns match them with no labels of their own, so the row reads as turned into inputs.

## 23. File drop box (approved 2026-11-23)
**What:** the one box for choosing files to upload: an icon tile, title, text, the accepted types, size and count limits, and **Browse Files**, with dropping onto it working the same. First used by the AI Brochure Import's Upload Results step; the media library reuses it.

**Example files:** `Pages/Admin/Models/FileDrop.cs` (Id, Title, Text, Extensions, MaxMegabytes, MaxFiles), `Pages/Shared/_FileDrop.cshtml`, `Scripts/admin/file-drop.ts`.

**Decisions:**
- The page passes the values in; the partial shows them, so a box never promises what the page won't take.
- A wrong type or a file too large is refused with a red line naming it. A one-file box replaces its file; a several-file box adds up to its limit and hides once full. Each file shows as a row with its size and an X.
- `filesOf( box )` gives the chosen files and `filedrop:change` fires on every change; the page uploads them itself. `fileProblem( file, box )` is the per-file check (type, HEIC's "Save it as a JPEG", size), shared with the phone page (2026-11-24).

## 24. Photo lists, and built-in rows (approved 2026-11-23; the shared photo list approved 2026-11-24)
**What:** an ordered list of library images on its owning page: the club Home Page's At the Club carousel, a site's Hero Photos and Site Page Photos (Site Details), a site's Shop Photos (Pro Shop) and each built-in service group's photos. Built-in rows sit in their own section of a list page.

**Example files:** `Pages/Shared/_PhotoList.cshtml`, `Pages/Admin/Services/PhotoLists.cs`, `Pages/Admin/HomePage/Index.cshtml(.cs)`, `Pages/Admin/ProShop/Group.cshtml(.cs)`, `Pages/Admin/ProShop/Index.cshtml(.cs)` (Services section), `tools/Rtc.Import/Tables/PriceGroupSeed.cs`.

**Decisions:**
- **List entries:** a `Photo` row is one image on one list: `MediaFileId`, `List` (`Home`, `Hero`, `SitePage`, `Shop`, `Service`), its owner (`SiteId` or `PriceGroupId`; the Home list has none, `CK_Photo_ListOwner`), `Sort`, `Active`. The caption is the image's, on `MediaFile`.
- **The partial:** a heading with a muted line on what the list feeds; rows with the grip, thumbnail, file name and caption, and **Remove**; then **Add a Photo**: the image picker (pattern 27), its thumbnail button, **Add Selected**, **Upload New** (adds at once). Each page keeps its own AddPhoto, RemovePhoto and SortPhotos handlers, which call `PhotoLists` with the list in the query (`?list=Hero`).
- **Add:** an image already on the list is refused; it's added last; a removed one comes back on its old row.
- **Remove:** confirm first; it sets `Active` false and keeps the row, so History's Restore brings it back.
- **Order:** drag or Alt+↑/↓ (`row-sort.ts`, its own `data-sort-url`); not recorded in History, like every list.
- **History:** add and remove are cards titled for the list ("Site Page Photo: {file}") on the owning page's history only; Site Details and Pro Shop each show only their own lists' cards.
- **Drafts:** `Photo` is a draft table owned through its site or its group's site (`BrochureDrafts.Tables`), so the site lists edit the draft in Seasonal Maintenance Mode; the Home list has no site and is always live.
- **A list held in its form (approved 2026-11-28; What's New Images):** `Shared/_PhotoListField`, `PhotoLists.Field`, `LoadFieldAsync`, `RefusedAsync`, `SyncAsync` and `Scripts/admin/photo-list-field.ts`, for a list that belongs to a form rather than saving each change. Rows post their image ids in order with the form; Add Selected and Upload New add a row without sending it; Remove has no confirm (Cancel undoes it). Upload New still files the picture in Media at once, so Cancel leaves it there unused, never deleted. Save makes the `Photo` rows match, with the same History cards as a list saved at once, and a save that changes only images counts as a change. The image picker announces its pick (`admin:image-picked`) and can be cleared (`admin:image-clear`).
- **Built-in rows:** fixed by a `Code` (null for staff rows), listed after the staff rows under their own `h2`, marked **Built in**, with no Delete and their own drag order; only they get the extra editors (staff text, photos).

## 25. URL slug for a row's public page (approved 2026-11-24)
**What:** a row with its own public page (a program, a pro) gets a URL segment, its slug, when it's added; it never changes after, so shared links keep working (RTC-11 has the "change a slug" idea).

**Example files:** `Scripts/admin/slug-field.ts`, `Pages/Admin/Pros/Pro.cshtml(.cs)`, `Pages/Admin/Programs/Program.cshtml(.cs)`.

**Decisions:**
- **Adding only:** the **URL** field (the public path as an input-group prefix) shows only when adding; a saved row shows "URL: …" under its Name.
- **Fill and confirm:** the form carries `data-slug-prefix` (the public path) and `data-slug-noun` ("Program", "Pro"); `[data-slug-source]` (the Name) fills `[data-slug]` on leaving it until staff type their own, and Save asks "Save This {Noun}'s URL?" with the full path.
- **Rule:** lowercase letters, numbers and dashes, up to 80. Unique per site among programs not deleted; among every pro, deleted ones too.
- **Editor route:** `/{section}/{row}/{id?}` (`/pros/pro/{id}`, `/events/event/{id}`), since the list owns `/{section}`.

## 26. Media library and uploads (approved 2026-11-24)
**What:** the `MediaFile` library and the one upload service every upload spot uses, and the Media section (`/admin/club/media`) with an image's page.

**Example files:** `Infrastructure/MediaLibrary.cs`, `MediaUploads.cs`, `ExifDate.cs`, `Pages/Admin/Media/` (Index, Image, `MediaUses`, `MediaDelete`, `MediaCard`), `Pages/Admin/Events/Gallery.cshtml(.cs)`, `Scripts/admin/media-upload.ts`, `card-sort.ts`.

**Decisions:**
- **One upload path:** `MediaUploads.SaveImageAsync` checks content (JPEG, PNG, WebP; HEIC refused with "Save it as a JPEG"), 15 MB, reads the EXIF date into `TakenOn`, resizes with the thumb (pattern 12), names it uniquely in its folder (`-2`, `-3`) and adds the row. 30 files a drop.
- **Not drafted:** `MediaFile` and `Document` are always live; an upload or change made while a draft is open is copied into it with the same id (`BrochureDrafts.SyncMediaFilesAsync`, `SyncDocumentsAsync`, upserts, never `INSERT OR REPLACE`, which would cascade).
- **Grid:** the Show picker (folders, Events, Documents), the drop box uploading each file at once into the grid with a New chip, server search (Enter or the magnifier, circle-x clears), 48 a page, Not Used chips, card Edit and Delete. A folder lists newest first; an occurrence's gallery is in drag order (grip, Alt+←/→, saved at once, not in History, off while searching and in batch mode), its uploads going last.
- **Uses:** `MediaUses` finds every field and photo list using an image; it serves Used On, the chips and the delete refusals.
- **An image's page:** preview, facts with the stored path, Caption, Folder (a move moves the files), Taken On, Used On, Delete, History; Restore moves files back.
- **Delete:** soft, files kept; photo-list uses are removed with it; a field's image is refused ("Can't Delete This Image").

## 27. Image picker (approved 2026-11-24)
**What:** every image field (Pro photo, What's New images, an occurrence's Thumbnail, a photo list's add row).

**Example files:** `Pages/Admin/Models/ImagePicker.cs`, `Pages/Shared/_ImagePicker.cshtml`, `_ImageUploadModal.cshtml`, `Scripts/admin/image-picker.ts`, the Media page's `Pick` and `PickUpload` handlers.

**Decisions:**
- The button shows the picked file name on one line at standard height; the panel has the Folder/Event filter (a pattern 14 picker with Folders and Events headers, nested in the panel; Terry, 2026-11-24) opening on the page's folder (or the occurrence once it has images), and server search over file name, caption and event title; a None row on optional fields, then the picked image with the dot, then thumbnails with the caption (or folder) under each name.
- A borderless thumbnail button after it shows the picture in a popover.
- **Upload New:** one image and a caption into a **Folder** picked in the dialog, the page's own folder by default (Terry, 2026-11-24); then picked, or added at once on a photo list. Not on an occurrence's Thumbnail.
- Buttons in line with a field match its height and drop to icons below `md`.
- **Placement (approved 2026-11-29):** the panel uses pattern 14's menu placement (`pickerPopper`) and is placed again once its images load, since it opens at the "Loading images…" height; the page no longer scrolls to it.

## 28. Batch delete on a grid (approved 2026-11-24)
**What:** Delete Images… on a folder, Delete Photos… on a gallery.

**Example files:** `Pages/Shared/_BatchStrip.cshtml`, `Scripts/admin/media-batch.ts`, `MediaDelete.BatchAsync`, the pages' `OnPostDeleteBatchAsync`.

**Decisions:** the rules are RTC-03 "Batch delete". A search or page change in batch mode carries `batch` and `sel` in the URL so the server keeps showing the selected images; any close of the dialog leaves batch mode.

## 29. Documents (approved 2026-11-24)
**What:** PDFs with a stable public URL, and the Entry Form and Brochure pickers.

**Example files:** `Infrastructure/DocumentUploads.cs`, `Pages/Admin/Media/Services/DocumentUses.cs`, `Document` and `AddDocument` pages, `Pages/Admin/Models/DocumentPicker.cs`, `Shared/_DocumentPicker.cshtml`, `_DocumentUploadModal.cshtml`, `Scripts/admin/documents.ts`, `MapRtcDocuments`.

**Decisions:**
- `/documents/{FileName}` serves the current file (404 once deleted). Add Document sets the File Name once (letters, numbers, `-`, `_`; spaces become `_`), confirmed on Save. **Update File** keeps the URL; the old file stays for History's Restore.
- The pickers show the title, the file name as each row's second line, the picked document first with the dot, a right-aligned menu; then **Update Form** (Update File on Brochure, warning when other fields use it) and **Upload New**. Delete is refused while a field uses the document.

## 30. Public layout and `rtc.css` (approved 2026-11-25)
**What:** the layout every public page uses: utility strip, navbar and menus, `<main>`, footer, and the public stylesheet and script.

**Example files:** `Pages/_ViewStart.cshtml`, `Pages/Shared/_Layout.cshtml`, `_PublicNav.cshtml`, `Pages/Shared/Models/PublicLayout.cs`, `Infrastructure/SiteHours.cs`, `Infrastructure/CurrentSeason.cs`, `wwwroot/css/rtc.css`, `Scripts/rtc.ts`, `Scripts/shared/submenu.ts`, `Shared/_RtcIcons.cshtml`.

**Decisions:**
- Every page outside `Admin/` and `Account/` uses `_Layout`. A page sets `ViewData["Title"]` (the tab reads "{Title} · Rochester Tennis Connection", the club name alone without one), optionally `ViewData["Description"]`, and `ViewData[ PublicLayout.NavViewData ]` to mark its menu item. Sections: `Head`, `Scripts`.
- `PublicLayout.LoadAsync` loads what the layout shows once per page (both sites with phone, address and brochure, the Programs menu's two sites, today's status, the year): five small queries, no cache; it can join pattern 19's save-cleared cache if it ever matters. The club's name, email, Facebook and Instagram are constants there; they move to `ClubSettings` only if they change more often than a publish.
- `SiteHours` gives a site's open times on a day (RTC-04): an exception for the date wins, else the season covering it, else closed for the season; special hours replace the day, an extra opening adds a range, a closure removes the day or a time range. `CurrentSeason.TodayAsync` gives the site staff forced, else Auto's.
- **Section spacing (Terry, 2026-11-26, confirmed):** `.rtc-section` top and bottom padding is the old clamp less 35%: `clamp(1.625rem, 3.25vw, 2.925rem)` (26px on phones, about 42px at 1280px, 47px from 1440px; was `clamp(2.5rem, 5vw, 4.5rem)`).
- `rtc.css` holds the prototype's tokens, type, Bootstrap overrides (buttons, tables, tabs, dropdowns with a plain 1px border, forms, modal), icon button, action link, utility strip, nav, section heading, footer and reduced motion. Each page's own components move in with the first page that uses them.
- `rtc.ts` is the public entry, as `admin.ts` is admin's. `submenu.ts` is the one module for a list inside a menu, in place or as a flyout, for admin's Move To and the public menus; menus open on click (or →), hover only where a menu opts in with `data-submenu-hover`.
- **Links (Terry, 2026-11-25):** every public link is bold Club Blue, a lighter navy on hover, never underlined (admin's text-link look), set once in `rtc.css`'s base; links on navy keep their light colours without underlines; an icon-only link is `.rtc-icon-link` with a symbol from `Shared/_RtcIcons.cshtml`. Staff text sits in `.rtc-text`, where a link keeps its underline (a link inside a sentence).
- Menu, navbar, utility strip and footer as RTC-01 "Navbar" describes; below 1200px the three-dot button opens a Bootstrap dropdown panel, never Bootstrap's navbar collapse (pattern 14).

## 31. A public page reading data: Home (approved 2026-11-25)
**What:** the example for a public page built from the database: a PageModel that loads, a service per section that shapes rows into view records, and Razor that only lays them out.

**Example files:** `Pages/Home/Index.cshtml`, `Index.cshtml.cs`, `Pages/Home/Services/` (`HomeHero.cs`, `ThisWeek.cs`, `FindAProgram.cs`, `SiteCards.cs`), `Pages/Courts/Services/CourtDay.cs` and `MockBookings.cs`, `Scripts/rtc/club-photos.ts`, the Home section of `rtc.css`.

**Decisions:**
- The PageModel loads the shared rows once (sites, the current season, `SiteHours` for the range the sections need, active programs by `Sort`) and passes them to each section's `LoadAsync`; each returns a `View` record of display-ready strings and lists, so the page has no date maths or queries. A section with nothing to show (`IsEmpty`, no photos) isn't rendered.
- Values staff set come through pattern 19 (`Values.Text( "indoor.site.guest-fee" )`, literal names); staff text renders inside `.rtc-text`.
- Times use `TimeProvider`, so a test can fix "now". Court counts come from `CourtDay.LoadAsync` and `Capacity` (RTC-04's count), reading `MockBookings` until Phase 4 swaps in real bookings behind the same two calls.
- A section's script is its own module under `Scripts/rtc/`, started from `rtc.ts`, and works off `data-` attributes.
- What it shows is RTC-01's Home section. The layout and the page load some of the same rows; sharing them is deferred (RTC-11, "Shared loads for a page and its layout").

## 32. A page per row: the program page (approved 2026-11-25)
**What:** a public page for one database row at `/{site}/{section}/{slug}` (pattern 25's slug), built like pattern 31, with the staff edit link and the menu's current-page marks.

**Example files:** `Pages/Programs/Program.cshtml`, `Program.cshtml.cs`, `Pages/Programs/Services/` (`KeyFacts.cs`, `Sessions.cs`, `ClassTimes.cs`), `Pages/Shared/_PublicNav.cshtml` (`MenuItem`, `ParentDot`), `PublicLayout.EditLink`, the inner page header and Program page sections of `rtc.css`; Special Days in `Pages/Admin/Programs/Hours.cshtml(.cs)` and `Scripts/admin/program-hours.ts`.

**Decisions:**
- The route carries the site and the slug, matched in any letter case; an unknown site or slug, or a row that's disabled or deleted, returns `NotFound()`, so the public 404 shows. The PageModel loads the row and what its sections share once, then each builder returns a display-ready `View`; a builder with no query is a static `For` rather than `LoadAsync`.
- A row with several variants (a program's schedules) shows them as tiles under the key facts, switched in place with Bootstrap's tab behaviour (no script of ours); each tile's pane holds everything that differs between them.
- **Staff edit link:** the page sets `ViewData[ PublicLayout.EditViewData ] = new PublicLayout.EditLink( name, url )`; the footer shows "Edit {name}" after Staff Dashboard to a sign-in that edits content (`User.EditsContent()`).
- **Menus:** `_PublicNav` marks the item whose path is the request's with the glowing dot (in the item's padding, so names stay lined up), and each menu holding it with a fainter dot, or in the full bar a fainter green accent.
- Staff text (lede, level descriptions, session notes, Please Take Note) renders inside `.rtc-text`; times use `ClubTime.Today( time )`.
- What it shows is RTC-01's Programs section.

## 33. Error pages (approved 2026-11-25)
**What:** the public 404 and 403 and the publish-time `App_Offline.htm`, style A (Line Call).

**Example files:** `Program.cs` (`UseStatusCodePagesWithReExecute( "/error/{0}" )`), `Pages/Errors/Status.cshtml(.cs)`, `_PageNotFound.cshtml`, `_NoAccess.cshtml`, `Pages/Errors/Services/PageNotFound.cs`, `NoAccess.cs`, `Configuration/RtcOptions.cs` (`StaffPolicies.AreaRoles`), the Error pages section of `rtc.css`, `deploy/app_offline.htm`.

**Decisions:**
- Every empty 4xx/5xx response re-executes at `/error/{code}` with its original method (no antiforgery check there). Only a request that accepts `text/html` (a browser opening a page) gets the 404 or 403 page; a script's `fetch`, or a missing image, script or stylesheet, keeps the bare status with no body, so the caller deals with it (Terry, 2026-11-25). Other codes return the bare status.
- The 404 guesses up to three links from the missing path's words; the 403 names the sign-in's roles and the role the area needs (`StaffPolicies.AreaRoles`, a row per staff area). What they say is RTC-01's Error pages.
- `App_Offline.htm` lives outside `src/` so a publish never ships it; `.vscode/dev-notes.md` "Publishing" says how to use it.

## 34. Shared public components and the component sheet (approved 2026-11-25)
**What:** each public component as a shared partial that its page and the staff component sheet both draw, so the sheet stays current with the pages.

**Example files:** `Pages/Shared/Public/` (`_PageHead`, `_KeyFacts`, `_ScheduleTiles`, `_SchedulePanes`, `_Sessions`, `_ClassTimes`, `_Callout`, `_PriceList`, `_HeroPanel`, `_ThisWeek`, `_ClubPhotos`, `_SiteCard`), `Pages/Shared/Models/` (`PageHead`, `PriceLine`, `Callout`), `Pages/Admin/Components/Index.cshtml(.cs)`, `Pages/Admin/Components/Services/Samples.cs`, `ProgramModel.ScheduleFor`, the Component sheet section of `rtc.css`, the user menu in `_AdminLayout.cshtml`.

**Decisions:**
- A public component lives in `Pages/Shared/Public/_Name.cshtml` and takes one record; the page keeps its section, container and heading. The folder isn't `Rtc`, which would become the views' namespace and hide `Rtc.Web`. `_WhatsNew`, `_WhatsNewCard` and `_HomeBanner` stay in `Pages/Shared` (admin's What's New preview uses them).
- Values staff set stay read in the page's own Razor (pattern 19's key scan finds them there) and are handed to the partial on its record (`SiteCards.Card.CourtTime`, `GuestFee`).
- **The sheet (Terry, 2026-11-25):** `/admin/components`, Content policy, in the public `_Layout`, opened from the admin header's user menu. Made-up rows go through the pages' own builders where a builder takes rows (`KeyFacts.For`, `ProgramModel.ScheduleFor`); where a builder queries, the sheet gives the partial made-up view records; real Home photos and sites. Samples cover every state, with dates relative to today. CSS-only pieces are written as markup on the sheet; prototype components not yet built are listed at its foot.
- A new public component gets its partial and its sheet entry in the same change.
- **Filled on hover means white text (Terry, 2026-11-29, said several times):** any button or link whose background fills with a dark colour on hover or focus (outline pills, ‹ ›, the Today chip) always turns its text white then. A link styled as a button needs `a.` in its hover selector (or a parent class), since the site-wide `a:not(.btn, …):hover` rule (blue) otherwise outranks a lone class and leaves blue text on a blue fill.

## 35. Site pages (approved 2026-11-25)
**What:** `/indoor` and `/outdoor`, one page for both sites, in style A (Fact Sheet; RTC-01 Site pages), the second page per row after pattern 32.

**Example files:** `Pages/Sites/Site.cshtml(.cs)`, `Pages/Sites/Services/` (`SiteToday.cs`, `HoursTable.cs`, `CourtFees.cs`, `Dues.cs`), `Pages/Shared/Public/` (`_SiteToday`, `_FactGrid`, `_HoursTable`, `_LinkList`), `Pages/Shared/Models/LinkItem.cs`, the Site pages section of `rtc.css`, the sheet's Site Page section.

**Decisions:**
- The route is `/{site:adminsite}`, so only a site code matches and every other one-word path keeps its 404. The page sets the staff Edit link to the site's Site Details and marks Facilities in the menu.
- Builders as patterns 31 and 32; shared logic is reused, not copied: `HomeHero.Status`, `NextOpen` and `CourtsPath` (today's line and the 14-day link rule), `KeyFacts.Registration`.
- Prices, rate windows, fees, dues, PCT dates, promotions on offer today with their Description, and hours come from the database; sentences that rarely change (PCT billing, member benefits, Reserve a Court, More at {Site}) are page copy in the Razor (RTC-07, 2026-11-19).
- Hours show each season ending within the last year or starting within the next, the latest of each name; the season covering today is Now. With no season covering today the tag reads "{Site} · Closed", Book a Court points to the other site in season, and today's line names the other site when it's open.
- Shared records grew instead of new ones: `KeyFacts.Fact` (`Note`, `NoteHref`), `PriceLine` (`Detail`), `PageHead` (`SiteClosed`); `_FactGrid` is the key-facts grid for both pages.

## 36. Service pages: a page from price groups (approved 2026-11-26)
**What:** `/pro-shop`, `/lessons` and `/parties`, each built from price groups (the site's own groups, or built-in groups by `Code`), in style A (RTC-01 Service pages).

**Example files:** `Pages/ServicePages/` (`ProShop`, `Lessons`, `Parties` `.cshtml(.cs)`, `Services/PriceGroups.cs`, `Services/GroupSection.cs`), `Pages/Shared/Public/` (`_GroupSection`, `_GroupPhotos`, `_ProGrid`), `PriceLine.PriceIsText`, the Service pages section of `rtc.css`; admin `Pages/Admin/ProShop/Group.cshtml(.cs)` and `startReveals` in `Scripts/admin/form-fields.ts`.

**Decisions:**
- `PriceGroups.LoadAsync` returns each group's name, rendered Text, items as price lines (no price: the Note in the price's place, or a line of text), lowest price and Service photos. `_GroupSection` draws one group as a section: a service's Text leads its items, a shop group's Text is a note under them; 8 or more items run in two columns, 12 or more in three; photos beside when asked.
- A shop group's Text is edited behind **+ Add Note Under Items** under its Name; the "+ Add …" toggle is shared (`data-reveal="{box id}"`), opening the hidden box and focusing its first field.
- Page copy stays in Razor (facts' short lines, In the Shop, Book a Lesson); facts that read an item find it by label and drop off when it's renamed or deleted. Fixed photos are named Media files and drop off when the file is deleted.
- Pros show as portraits (`_ProGrid`) with their Role, else "Since {year}", linking to `/pros/{slug}`.

## 37. Our Pros: a list and a page per row from staff markdown (approved 2026-11-26)
**What:** `/pros` in style A (Fact Sheet) and `/pros/{slug}` in style B (Player Card), with Terry's changes (RTC-01 Our Pros).

**Example files:** `Pages/Pros/` (`Index`, `Pro` `.cshtml(.cs)`, `Services/ProCards.cs`, `ProBio.cs`, `ProProfile.cs`), `Pages/Shared/Models/ProCard.cs`, `Pages/Shared/Public/` (`_ProRows`, `_ProProfile`, `_BioSections`, `_ProGrid`), the Our Pros section of `rtc.css`, the sheet's Our Pros entry.

**Decisions:**
- `ProCards.ActiveAsync` is the one load of the pros the public sees (active, not deleted, admin order, with photos), used by both pages and Private Lessons; `ProCards.For` makes the card (Role, else "Since {year}"; a nickname's quotes curled; `IsCurrent` for the pro being shown). The slug matches in any letter case; an unknown, disabled or deleted pro is the 404.
- **Staff markdown split into sections:** `ProBio.For` splits the Bio at each `#` line (text before the first is "About") and renders each part through `StaffText` with the club-wide values; a part of only `>` quotes is sayings, set on the navy board with CSS quote marks. The list shows the section whose heading holds "Teaching Experience". On This Page shows with two or more sections; a list of six or more runs in two columns by CSS alone.
- A pro's page: the navy band (portrait in a court line, name, Birthplace / Resides / Education, empty ones left out; no Book a Lesson button), the Bio, every pro as portraits with the shown one unlinked under a green strip (no Previous / Next), then Private Lessons' prices with "ask for {first name}" and the Indoor phone, last, in mist.
- Page copy in Razor (the list's lede, the lessons lines); the Edit link is "Edit Pros" on the list, "Edit {Name}" on a pro's page.
- **A pro with no Bio (Terry, 2026-11-29):** only Name is required; Photo and Bio are optional. `ProCards.ActiveAsync` also needs a Bio, so an Enabled pro without one isn't on Our Pros, a pro's page (404) or Private Lessons, and admin's View Site Page is off for them (`PublicPage.Pro`); they're still an Instructor in the booking dialog, which lists every Enabled pro. Admin's Pros list marks them with a neutral **Not on Our Pros page** chip (Disabled wins when both apply). A pro with no photo shows a stock silhouette in the grey portrait (`Shared/Public/_ProSilhouette`), on the list, their page and the portrait grid.

## 38. Events: dated rows, a page per row and per earlier year, and the photo viewer (approved 2026-11-26)
**What:** `/events`, `/events/{slug}` and `/events/{slug}/{year}` in the prototype's "B, Picked" (RTC-01 Events), with `Event.Slug`, `EventOccurrence.ClosingSummary` and the photo viewer.

**Example files:** `Pages/Events/` (`Index`, `Event` `.cshtml(.cs)`, `Services/EventList.cs`, `EventWhen.cs`, `EventTile.cs`, `EventAlbum.cs`, `EventBand.cs`, `PreviousYears.cs`, `EventCourt.cs`), `Pages/Shared/Models/PhotoViewer.cs`, `Pages/Shared/Public/` (`_EventTiles`, `_EventCourt`, `_EventAlbum`, `_EventBand`, `_EventYears`, `_PhotoShot`, `_PhotoViewer`), `Scripts/rtc/photo-viewer.ts`, the Events section of `rtc.css`, the sheet's Events entry (`Samples.Events`); admin `Pages/Admin/Events/_OccurrenceFields.cshtml` and `Item.cshtml(.cs)`.

**Decisions:**
- `EventList.LoadAsync` is the one load: events not deleted, their dated occurrences not deleted with site, Thumbnail and entry form, then one query for the galleries. `EventList.For` makes each `Dated` (status Upcoming / Now / Past, photos, lead photo, whether it's the event's latest, the Closing Summary rendered only once past); the sheet's made-up dates go through it too. Builders turn `Dated` rows into display records.
- One page serves an event and its earlier years (`/events/{slug}/{year:int?}`): the event's latest date at `/events/{slug}`; the year the event page already shows redirects there; a year with no date, or an unknown slug, is the 404.
- A date's photos are its Thumbnail (when not in its gallery) then its gallery; the lead photo is the Thumbnail, else the gallery's first, else the latest earlier date's first, else the drawn court (coded by site). Random picks (an album's featured photo, a year's photo) are per visit.
- **Photo viewer:** `_PhotoViewer` writes the page's galleries once as JSON; any button with `data-photo-viewer="{key}"` and `data-index` (`_PhotoShot`) opens Bootstrap's modal and carousel, with the thumbnail strip built by `photo-viewer.ts`. Its names are general so other pages can reuse it.
- An event's text and How It Turned Out… are 1.25rem navy on mist, marked by a green square over a blue one with the text hanging beside them; More Events is white straight after that mist section, else mist.
- Staff Edit link: "Edit Events" on the list; "Edit {Title}" on an event or year page, to that date's occurrence editor (a one-time event's event editor). Page copy is in Razor.
- **Side list (Terry, 2026-11-27):** Earlier This Year and Last Year are `Public/_EventList` over `EventAlbum` rows: every album is rendered, all but the shown one `hidden`; `Scripts/rtc/event-list.ts` swaps them on a pick (`data-event-pick`, `aria-controls`, `aria-current`); `EventAlbum.HasContent` false renders the pick `aria-disabled`. The photo viewer covers every album on the page. A tile's text is `Dated.TextHtml` (rendered, not cut); a date still to come shows `EventWhen.Ball`. Approved as built (Terry, 2026-11-27), with the Coming Up tiles' rework (RTC-01 Events) and the lede "Tournaments, parties and club events at both sites. Sign up with the entry form or at the front desk; everyone is welcome to come and watch."

## 39. Admin footer and View Site Page (approved 2026-11-27)
**What:** a navy footer on every admin page: **Rochester Tennis Connection** (the public home page) on the left and, where the page edits something with its own public page, **View Site Page** on the right, in a new tab so a form isn't left (RTC-03 Admin footer).

**Example files:** `Pages/Admin/PublicPage.cs`, the footer in `Pages/Shared/_AdminLayout.cshtml`, `.admin-footer` in `admin.css`, the `admin-i-external` icon.

**Decisions:**
- A page sets `ViewData[ PublicPage.ViewDataKey ]` to an app-relative path ("~/indoor"); no value, no View Site Page. `PublicPage` holds the rules: `Area` (a site's page, Home for the club), `Program` and `Pro` (only while enabled and not deleted), `ProShop` (Indoor only: a shop group or the list `/pro-shop`, built-in groups by `Code`), `EventAsync` (the event's page for its latest date, an earlier date's year page, none without a dated occurrence).
- The footer sits at the window's foot on short pages (`body:has(> .admin-footer)`).
- A new admin page with a public page sets the key the same way; one without sets nothing.

## 40. Bookings: tables, the public projection and sample data (approved 2026-11-28)
**What:** the booking tables, the one query public pages read bookings through, and importer sample data behind a switch (RTC-15 step 1; RTC-04, RTC-07).

**Example files:** `Data/Models/Booking.cs`, `BookingSegment.cs` (with `BookingSlot`), `BookingPlayer.cs`, `Member.cs`, `BookingSeries.cs`; `Pages/Courts/Services/PublicBookingView.cs`, `CourtDay.cs`; `tools/Rtc.Import/Tables/MemberSeed.cs`, `SampleBookingImport.cs`.

**Decisions:**
- Each court's stretch is a `BookingSegment`; a segment writes one `BookingSlot` per half hour (`FillSlots`), unique on court, date and slot, so the database refuses a double booking even if the server's check is bypassed. Anything that stops a booking holding a court (cancel, Move Inside) deletes its slots.
- Public pages read bookings only through `PublicBookingView.ListAsync`: the public label, an instructor for a lesson, and names only of members with Display My Name on and not guests. Cancelled and moved-inside bookings are left out. Staff screens query the tables themselves.
- Booking enums are stored as text, like every enum in the schema.
- Sample data the production import must not create sits behind `Import:SampleData`, off in production, and runs after the first save when it needs data read back (site hours). It uses a fixed random seed so a day's import repeats.

## 41. Court Availability: a public page that refreshes itself (approved 2026-11-28)
**What:** `/courts/{site}`, the public's view of open court time, with its changing parts redrawn on a timer from a JSON handler (RTC-15 step 3; RTC-04 Screens).

**Example files:** `Pages/Courts/Index.cshtml(.cs)` (`CourtsModel`, `OnGetRefreshAsync`), `Pages/Courts/Services/` (`Availability`, `OpenTimes`, `WeekStrip`, `CourtSchedule`), `Pages/Shared/Public/` (`_WeekStrip`, `_AvailLines`, `_OpenTimes`, `_CourtSchedule`), `Scripts/rtc/court-refresh.ts`, the Court Availability section of `rtc.css`.

**Decisions:**
- The site is always in the URL; `/courts` alone is a 404, and every link names a site. Another day is `?date=yyyy-MM-dd`; anything outside today and the booking window shows today.
- Builders turn `CourtDay` (site hours and `PublicBookingView`) into display-ready views, with CSS values pre-formatted (percents as invariant strings) and labels for every screen size in the markup; the stylesheet picks one by width.
- **Self-refresh (Terry, 2026-11-28):** a timer (2 minutes) calls the page's named `Refresh` handler, which returns the changing parts as JSON, and the page script redraws them in place. A tab in the background skips its turns and catches up when shown. The script's templates mirror the partials, each marked so the two change together.
- **Swipe and tooltips (2026-11-29):** the week strip pages by a sideways swipe, like the phone Full Schedule (`court-pager.ts`: a touch moved 50px sideways and more sideways than down clicks the ‹ or › link), and its icon-only ‹ › carry Bootstrap tooltips started by that script.
- A part not ready for the public (the Full Schedule) is built, on the component sheet, and reachable only by its address (`/courts/{site}/schedule`) until Terry decides. Views are route segments, not query strings (Terry, 2026-11-28); a picked day stays `?date=`.

## 42. Staff features on a public page (approved 2026-11-28)
**What:** Court Availability adds staff tools for a sign-in with the **Bookings** policy (Admin or Bookings), on the same page and URL (RTC-15 step 4; RTC-04 Screens).

**Example files:** `Configuration/RtcOptions.cs` (`StaffPolicies.Bookings`, `User.MakesBookings()`), `Pages/Courts/Index.cshtml(.cs)`, `Pages/Courts/Services/StaffBookings.cs`, `CourtSchedule.Item`, `Shared/Public/_AvailLines` (staff buttons).

**Decisions:**
- The page model sets `Staff` from the policy; a Content-only sign-in sees the public page. Staff get v2's navy staff bar (Sign Out goes to the public Home page), the Open Times / Full Schedule switch as two links, any day, and quick-book.
- Staff wording comes from its own query (`StaffBookings`) over the tables; public wording only from `PublicBookingView`. Both become `CourtSchedule.Item` rows, so one grid and one partial draw both.
- The `Refresh` handler returns the staff parts too, so a desk screen stays current.
- **Payment Needed (approved 2026-11-29, RTC-15 step 7):** a one-field staff change made in place, outside the booking dialog. `PaymentNeeded.cs` lists and sets; `OnPostPaidAsync` takes a small JSON body (the token in the `RequestVerificationToken` header, from the partial's own `@Html.AntiForgeryToken()` so it works on days without the dialog) and answers 204, 400, 403 or 404 with no body; the script (`payment-needed.ts`) then calls `refreshCourts()`, so the page redraws from the server instead of patching itself. The partial (`_PaymentNeeded.cshtml`) and its mirror (`paymentHtml` in `court-refresh.ts`) follow pattern 41, and the timer skips redrawing a part while one of its menus is open. Icons used only from CSS are SVG files in `wwwroot/img` drawn through `mask`, so neither the Razor nor the script carries the SVG.
- **Refresh links:** a page link with an optional route value constrained by a regex (`{view:regex(...)?}`) comes back empty when that value is passed as null, so leave it out of the route values instead (`Index.cshtml`, fixed 2026-11-29).

## 43. Booking dialog: a JSON save with a server confirm (approved 2026-11-28)
**What:** the staff booking dialog for a Reservation on Court Availability: a Bootstrap modal filled from a GET handler and saved through a POST JSON handler that answers with a problem, a confirm or the saved result (RTC-15 step 5; RTC-04 "Booking dialog (staff)").

**Example files:** `Pages/Courts/_BookingDialog.cshtml`, `Pages/Courts/Index.cshtml.cs` (`OnGetDialogAsync`, `OnGetMembersAsync`, `OnPostSaveAsync`, `CanBook`, `BooksAnyStart`), `Pages/Courts/Services/` (`BookingDialog`, `BookingMembers`, `BookingSave`), `Scripts/rtc/booking-dialog.ts`, `CourtSchedule.View.Opens` and `refreshCourts()` in `court-refresh.ts`, the Booking dialog section of `rtc.css`.

**Decisions:**
- **Handlers:** named handlers on the page (RTC-00), each refusing a sign-in without the policy with a bare 403. The dialog's markup is rendered for staff on any day (since step 8, so a past day can open a booking read-only; `CanBook` still gates new bookings), with the handler URLs and the antiforgery token on it; POSTs send the token in the `RequestVerificationToken` header.
- **Open fresh:** opening the dialog fetches the day's data each time (open and booked half hours from `CourtDay`, rates, ball machines, the busiest members), so it never works from a stale page. A search box over a large list asks the server 200ms after the last key.
- **One save, three answers:** the POST returns a `Result` with exactly one of `Problem` (message plus the field to focus), `Check` (what staff must confirm; confirming re-sends with `Confirmed`) or `Saved` (display-ready text for the follow-up dialog). The server repeats every check the script makes; the script's checks only answer faster.
- **One transaction:** the checks that read other bookings (conflicts, ball machines) and the inserts run in one transaction, and a `DbUpdateException` from the slot unique index becomes a "someone else just booked" problem.
- **After a save:** the follow-up dialog opens once the first has closed (a modal shown while another closes loses its backdrop), and the page's parts redraw through the Refresh handler.
- **Pickers:** the dialog's single-choice dropdowns (Start, End, Type, a player's rate) use the shared pattern 14 picker with `publicLook` (approved 2026-11-29, RTC-15 step 5a): `startPickers( publicLook, root )` for the markup's selects, and `makePicker` with the Guest Fee switch as `headControl` for the rate selects made each time the Players list redraws. Multi-pick lists built from data (Players, the court rows) stay the dialog's own, in the picker's menu style, placed by `pickerPopper`; the Players search box carries `data-picker-find`.
- **Every booking type (approved 2026-11-29, RTC-15 step 6):** one dialog for all five types. Each field belonging to some types carries `data-book-for` with those types' names (`Reservation PrivateLesson` for Players), and the script shows or hides them when Type changes; it sends a type's fields only for that type, and the server (`BookingSave.Details`, `TakesPlayers`) ignores the rest and repeats every check. Type names on screen come from `BookingSave.TypeName`. Pickers filled from data (Class or Program, Instructor) are refilled from the day's JSON each time the dialog opens.
- **Edit, delete and history (approved 2026-11-29, RTC-15 step 8):** the same dialog edits: `OnGetDialogAsync( booking )` returns the day with the booking left out of `CourtDay`/`StaffBookings` (an optional `except` id) plus its values (`Editing`) or a read-only `Saved`; the save takes `BookingId` and repeats every check with the booking excluded. An edit deletes the old slots and segments and saves before adding new ones, so the (court, slot) index never sees both, and updates players in place so they keep their ids. Deletes are soft (`CancelledAt`, slots removed) through `OnPostDeleteAsync`, answered with a problem or a message shown in a Bootstrap toast. Every change to a booking (dialog, Paid, delete) writes `ContentHistory` through `BookingHistory`: a snapshot by on-screen label before and after (`WithParts` loads what it needs), keeping only the labels that changed and writing nothing when none did. Staff schedule blocks are clickable through a title button stretched over the block (`::after`), so the trash can stays its own button.
- **Closed over existing bookings (approved 2026-11-30, RTC-15 step 8a):** `BookingClose` finds the bookings a Closed save covers and plans each one (cancelled, shortened, or losing courts) from the booking's segments alone, so the confirm and the save use the same plan. The plan comes back as a `Check` before the confirm; the save then applies it inside the same transaction, before the Closed booking's slots go in (skipping the clash check for Closed), and emails Reservation players only after the commit. Each changed booking writes its history row and a series date becomes an exception. The script marks courts "(free)" or "(has bookings)" from the real free map but offers every court while the site is open.
- **Court rows (approved 2026-11-29):** the chain of court rows is plain state (`chain`: start half hour and courts per row) redrawn whole on each change; every derived rule (what's pickable, move times, Add a Move, Remove, Suggested from the first open row) is worked out from that state and the day's free map at render time, never stored, so prefilled rows from Edit or Use This behave like rows picked by hand.

## Developer setup
- F5 in VS Code: **User Site** (`/`) or **Admin Dashboard** (`/admin`), each with Chrome or Edge (builds through the hidden `debug Rtc.Web` task, starts on `http://localhost:5064`), and **Rtc.Import** (`debug Rtc.Import`). See `.vscode/dev-notes.md`.
