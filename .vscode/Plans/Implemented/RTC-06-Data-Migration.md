# RTC data migration: current site to SQLite

## When
Phase 1 in [RTC-02](../../AgentGuidelines/RTC-02-Platform-Migration.md#phases), before any admin or public page. The schema is settled against real data first, so the admin forms (Phase 2) and the public pages (Phase 3) are built on tables that already hold the club's content.

## Steps
1. **Inventory** (done): `rtcsettings.json`, `RTCData.xlsx`, `Models/Configuration/SiteConfiguration.cs`, the `Pages/` files, `wwwroot/img` and `wwwroot/documents`.
2. **Schema review** (done, waiting for final review): the tables are in [RTC-07](../../AgentGuidelines/RTC-07-Schema.md), which also records every decision. Nothing is coded until Terry approves it.
3. **Importer, pattern first:** `tools/Rtc.Import` imports **one** table first (`MembershipDue`, the simplest), with its review report. Terry approves the pattern, then the rest follow in the same way.
4. **Import report:** every run writes `import-report.md` listing each row imported, each value it couldn't parse, and each guess it made. Terry reviews it and fixes the source or the mapping, then reruns. *Status 2026-11-18: every table imported, no flags. Senior Doubles Indoor's end date was accepted by Terry and moved to [RTC-09](RTC-09-Data-To-Confirm.md).*
5. **Sign-off (done 2026-11-18, Terry):** the database is the source of truth from here. `RTCData.xlsx` (Terry applied the year and date fixes there too) and `rtcsettings.json` stay read-only until cutover. Values not confirmed by the club are on RTC-09, checked page by page later.

**Reruns:** until the schema freezes there are no EF migrations. Each run drops the database, recreates it from the model and imports again. Reservations don't exist yet, so nothing is lost. The first migration is created at the freeze (RTC-07).

## What exists today
| Source | Holds | New home (RTC-07) | Changes on the way in |
|---|---|---|---|
| `CurrentYear` | 2026 | Not stored | Used by the importer for dates with no year |
| `Indoor` / `Outdoor`: `StartDate`, `RegistrationStart`, `RegistrationEnd` | Text with HTML, e.g. `<b>Fall Season Begins August 31, 2026</b> - Registration for…` | `Site.ProgramsStart`, `RegistrationOpens`, `RegistrationCloses` | Real dates; dates without a year take the season's year and are flagged |
| `Indoor` / `Outdoor`: `HoursOfOperation` | Free text by month range | `SiteSeason` + `SeasonHours` | Indoor's June–July and August rows (identical hours) become one "Summer" season. Outdoor runs May 10 – Sept 15. Anything that doesn't parse is flagged |
| `Indoor` / `Outdoor`: `MembershipDues` | Label and price text | `MembershipDue` | Cents plus period (Indoor per month, Outdoor per season). Outdoor's "Guest Fee" row moves to `Site.GuestFeeCents` |
| Indoor Item Costs (`MembershipProcessingFee`, `MemberCourtCost`, `PCTDates`, …) | Fixed keys, numbers and HTML text | Typed `Site` columns on Indoor | `MemberCourtCost` becomes two rates plus the 4pm cut-off; `PCTDates` becomes two dates plus a note |
| Stringing costs (20), policies (5), loose stringing keys (5) | Pro shop price list | `PriceItem` on Indoor | Policy lines that repeat a price in words are dropped; "two different strings…" stays as a text-only row |
| `Privates`, `Parties`, `Birthdays` | Paragraphs and cost lines | Built-in `PriceGroup` and `PriceItem` on Indoor | Each group's `Body` is approved rewritten copy (RTC-07, 2026-11-16); cost lines become `PriceItem` rows in that group. The old Birthday Parties image goes on the `birthdays` group (`Photo.PriceGroupId`). Parties gets a "Site rental" row with no price and the note "Call for details" |
| `Updates` (9) | Title, start, end, `Style`, `Content[]` of `p` / `li` / `img` | `Update` | 5 imported: two as event cards (`EventId`, no text), three as approved rewrites. Stale 2024 items, "Racket Stringing" and Raise the Net aren't imported. `Style` dropped |
| `Events` (5) | Title, who, `When` as text, `Where`, entry form path, `Content[]` | `Event`, `EventSeries` | `When` parsed into dates (flagged without a year). `Where` becomes a site or text. Entry form links to `Document`. "Entry deadline" and "Cost:" lines fill `EntryDeadline` and `CostText`; the rest is approved rewritten text. One `EventSeries` per event |
| `Programs` (13) | Code, name, `Description[]`, per site: registration, cost, `Sessions`, `Schedules`, `Notes` | `SiteProgram`, one row per site | See Programs below |
| `Pages/Pros/*.cshtml` (7) | Hand-written bios | `Pro` | Entered by hand or scraped once |
| `Pages/Facilities/*.cshtml`, `Index`, `About` | Page copy around config values | `PageText`, `Site.Summary`, `Site.Tagline` | Copied by hand once, as markdown. Only blocks staff need to change |
| `wwwroot/img` (29) | Gallery, facility and pro photos | `MediaFolder` (seeded), `MediaFile`, `Photo` lists, `Site.PhotoId`, `Pro.PhotoId`, `Update.ImageId` | Resized through the same upload code as staff photos, into `media/{folder}/` with a thumb each. The folder map and seeded lists are RTC-03 Media plan's "Import" (2026-11-24). Old image URLs aren't kept |
| `wwwroot/documents` (15) | Brochures and entry forms | `Document` | 14 imported (Raise the Net is retired) to `media/documents/{FileName}` (2026-11-24, replacing `media/{yyyy}/`). Same file names, so `/documents/*.pdf` URLs don't change. Approved titles. The two brochures link to `Site.BrochureDocument` |
| `Models/AdModel.cs` | Title, URL, file | Not carried over | Check it isn't used on a live page before dropping |

### Programs
- **One row per site:** each program's Outdoor and Indoor blocks become separate `SiteProgram` rows in one `ProgramFamily`. Empty blocks aren't imported.
- **Variants:** `Junior.JD.Evening` and `Junior.JD.Saturday` become outdoor rows in JD's family with `Variant` = Evening or Saturday.
- **Levels:** parsed from `<b>Name</b> - text` cells into the `Levels` JSON; plain cells become `Lede`.
- **Cost:** kept as `CostText`; the first amount and its unit ("Per Session", "Per Time", "Per 9 Week Session") fill `PriceCents` and `PriceUnit`, flagged.
- **Registration:** "August 10th" becomes `RegistrationDate` with the season's year, flagged. Wording like "Before each class" goes into `RegistrationText`.
- **Membership:** notes such as "Membership NOT required…" move into `Membership` and `MembershipNote` and are removed from Notes. Each move is listed in the report.
- **Sessions:** ranges and skips are parsed into the `Sessions` JSON; anything else becomes the session's note.
- **Timetables:** each schedule table becomes one entry in `Timetables`, with its title, columns linked to levels where the names match, and rows with parsed days and times. Misses are flagged.
- **Notes:** become one markdown list.

## Data with no source today
Entered through the admin screens (Phase 2) or seeded once:
- `Court` rows: 6 indoor, 14 outdoor (seeded).
- `SiteSeason.BallMachineCount`: Indoor summer 1, Indoor Sept–May 2, Outdoor 1 (seeded).
- `Site` address, map link, phone, tagline and photo (seeded from today's pages).
- `SiteException` closures.
- The featured update, update labels, the banner update, photo captions and placements, event series.
- Bookings and series: none exist; reservations start empty.
- The staff list lives in appsettings, not the database.

## Not carried over
- `RTCData.xlsx` and the export to `rtcsettings.json`.
- `Update.Style` and other CSS class names stored in data.
- HTML in content: it's converted to markdown; inline styles are dropped.
- The MailChimp code and key.
- Model properties with no data behind them (`WeekendPlayPackageCost`, `BargainCourtTimeCost`).

## Data issues the report lists
The full list is in RTC-07 ("Source data the importer flags"): dates without years, stale notes, prices only in notes, a timetable row carrying data, and typos kept as typed so the club fixes them in the admin.

## Verification
- Every program, update, event, due, price, document and photo in today's site appears in the import report, with a count per table that matches the source.
- Each page of the current site, compared side by side with the database contents (in the Phase 2 admin screens), shows the same facts.
- Rerunning the import gives the same database.
- Nothing in the report is left as "flagged" at sign-off. Anything accepted without the club is on RTC-09.
