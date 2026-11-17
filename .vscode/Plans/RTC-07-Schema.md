# RTC schema

Phase 1, step 2b. Drafted 2026-11-05 and revised 2026-11-16 from `RTCData.xlsx`, `rtcsettings.json`, the plans and the prototype, with every question answered by Terry (see "Decision log" at the end). **Waiting for Terry's final review.** Nothing is coded until it's approved.

This document is the source of truth for tables. Where RTC-02, RTC-04 or RTC-06 list columns, this wins.

## Conventions
- **Names:** PascalCase, singular (`Site`, `SiteSeason`, `PriceItem`). No underscores.
- **Keys:** `int` identity `Id` on every table. Codes and slugs are unique where a URL or the importer uses them.
- **Links are foreign keys**, never matching text, so a typo or a rename can't break them. Grouping rows by a shared text value counts as a link: it gets its own table (e.g. `PriceGroup`).
- **Money:** whole cents in an `int` (`PriceCents`). Display text is generated from it, so a price is typed once.
- **Dates and times:** `DateOnly` and `TimeOnly`, local time (America/Chicago).
- **Text staff write:** markdown, in columns with no suffix (`Body`, `Lede`, `Bio`). Edited in a plain textarea with a live preview, no toolbar. Rendered with Markdig, raw HTML off, links limited to http, https, tel and mailto; PDF and external links open in a new tab.
- **JSON columns:** only for structured data the site computes with: a program's `Levels`, `Sessions` and `Timetables`. Mapped to C# records with EF Core's `ToJson()`.
- **Files:** stored under `Rtc:DataPath/media/{yyyy}/{FileName}` so they're readable on disk; a name already used that year gets a `-2`, `-3`… suffix, so a replaced file keeps its old version for Restore. The row keeps `FilePath` relative to `Rtc:DataPath` (and `ThumbPath` for images). No separate media table.
- **Content rows:** `Active` (hide without deleting), `Sort`, `UpdatedBy`, `UpdatedAt`. Every admin save writes `ContentHistory` first (RTC-03).
- **Sites:** two rows, Indoor and Outdoor. Every site-owned table has `SiteId`, and the admin has an Indoor/Outdoor switch that scopes every page.
- **No migrations until the schema is frozen** (go-live or UAT). Until then the importer drops and recreates the database on every run. The first EF migration is created at the freeze.

## Diagrams
Three views of one schema. `Site` appears in each so they join up. A dotted line is a reference held inside a JSON column.

### Sites, hours and reservations
```mermaid
erDiagram
  Site ||--o{ SiteSeason : has
  SiteSeason ||--o{ SeasonHours : "open hours"
  Site ||--o{ SiteException : "closures, extra hours"
  Site ||--o{ Court : has
  Site ||--o{ BookingSeries : repeats
  Site ||--o{ Booking : has
  BookingSeries |o--o{ Booking : "one row per date"
  Booking ||--|{ BookingSegment : "court per stretch"
  Court ||--o{ BookingSegment : "booked by"
  Booking ||--o{ BookingPlayer : players
  Booking |o--o| Booking : "rain from"
  Site {
    int Id PK
    string Code UK "indoor or outdoor"
    string Name
    string Tagline
    string Summary "markdown"
    string Address
    string MapUrl
    string Phone
    string PhotoPath
    date ProgramsStart
    date RegistrationOpens
    date RegistrationCloses
    int BrochureDocumentId FK
    int BookingWindowDays
    int GuestFeeCents
    int CourtRateCents
    int CourtRatePrimeCents
    time PrimeStartsAt
    int PctRateCents
    date PctFirstDate
    date PctLastDate
    string PctNote
    int MembershipProcessingFeeCents
    int MembershipCancelFeeCents
    decimal PrepayDiscountPercent
    string FamilyDayText
    int WeekdayPlayPackageCents
  }
  SiteSeason {
    int Id PK
    int SiteId FK
    string Name
    date FirstDate
    date LastDate
    int BallMachineCount
    string Note
  }
  SeasonHours {
    int Id PK
    int SeasonId FK
    int Weekday
    time Opens
    time Closes
  }
  SiteException {
    int Id PK
    int SiteId FK
    date FirstDate
    date LastDate
    string Kind "Closed, Special, Extra"
    time Opens "null = whole day"
    time Closes
    string Reason
    bool ShowBanner
    string BannerText
  }
  Court {
    int Id PK
    int SiteId FK
    int Number
    string Name
    bool Active
  }
  BookingSeries {
    int Id PK
    int SiteId FK
    string Weekdays
    time Start
    time End
    date FirstDate
    date LastDate "required"
    string Type
    string GroupName
    string ProgramName
    string Instructor
    bool HideNames
  }
  Booking {
    int Id PK
    int SiteId FK
    int SeriesId FK "null"
    date Date
    time Start
    time End
    string Type
    string GroupName
    string ProgramName
    string Instructor
    bool HideNames
    bool BallMachine
    bool MovedInside
    int RainFromBookingId FK "null"
    bool IsException
    datetime CancelledAt
  }
  BookingSegment {
    int Id PK
    int BookingId FK
    int CourtId FK
    time Start
    time End
  }
  BookingPlayer {
    int Id PK
    int BookingId FK
    string Name
    bool IsMember
    int Sort
  }
```

### Programs and prices
```mermaid
erDiagram
  Site ||--o{ SiteProgram : runs
  ProgramFamily ||--|{ SiteProgram : "pairs site rows"
  Site ||--o{ MembershipDue : charges
  Site ||--o{ PriceGroup : lists
  PriceGroup ||--o{ PriceItem : holds
  Service |o--o{ PriceGroup : "its prices"
  Site ||--o{ Service : offers
  Site {
    int Id PK
    string Code UK
  }
  ProgramFamily {
    int Id PK
    string Code UK
    string Group "Junior, Adult, Senior"
    int Sort
  }
  SiteProgram {
    int Id PK
    int SiteId FK
    int ProgramFamilyId FK
    string Variant "null, Evening, Saturday"
    string Name
    string ListName "Find a program"
    string Lede "markdown"
    string CostText
    int PriceCents
    string PriceUnit
    date RegistrationDate
    string RegistrationText
    string Membership "Required, NotRequired, SomeLevels"
    string MembershipNote
    string RegisterPhone "null = site phone"
    json Levels "key, name, description"
    json Sessions "ranges, skips, note"
    json Timetables "tables, columns, rows"
    string Notes "markdown"
    int Sort
    bool Active
  }
  MembershipDue {
    int Id PK
    int SiteId FK
    string Label
    string Key "token name, unique per site"
    int PriceCents
    string Period "Month or Season"
    int Sort
  }
  PriceGroup {
    int Id PK
    int SiteId FK
    string Name
    string Key "token name, unique per site"
    int ServiceId FK "null = Pro Shop"
    int Sort
  }
  PriceItem {
    int Id PK
    int PriceGroupId FK
    string Label
    string Key "token name, unique per group"
    int PriceCents "null = text-only line"
    string Note
    int Sort
  }
  Service {
    int Id PK
    int SiteId FK
    string Code "privates, parties, birthdays"
    string Title
    string Body "markdown"
    int Sort
    bool Active
  }
```

### Content and files
```mermaid
erDiagram
  Document |o--o{ Site : brochure
  Document |o--o{ Event : "entry form"
  Site |o--o{ Event : where
  Site |o--o{ Photo : "hero pool"
  Site |o--o{ Photo : "site page"
  Event |o--o{ Photo : archive
  Event |o--o{ Update : "card for"
  EventSeries |o--o{ Event : "same event, each year"
  Site {
    int Id PK
    string Code UK
  }
  Photo {
    int Id PK
    string FilePath
    string ThumbPath
    string Caption
    date TakenOn
    bool ShowOnHome
    int HeroSiteId FK "null"
    int SiteId FK "null"
    int EventId FK "null"
    int Sort
    bool Active
  }
  Document {
    int Id PK
    string FileName UK "keeps /documents URL"
    string Title
    string FilePath
  }
  Update {
    int Id PK
    string Title
    string Label
    string Body "markdown"
    string ImagePath
    date ShowFrom
    date ShowUntil
    bool IsFeatured
    string FeatureFigure
    string FeatureFigureNote
    bool ShowAsBanner
    string BannerText
    string BannerLinkUrl
    int EventId FK "null"
    int Sort
  }
  EventSeries {
    int Id PK
    string Name UK
  }
  Event {
    int Id PK
    string Title
    int SeriesId FK "null"
    string Who
    date FirstDate
    date LastDate
    int SiteId FK "null"
    string LocationText
    int EntryFormDocumentId FK "null"
    date EntryDeadline
    string CostText
    string Body "markdown"
  }
  Pro {
    int Id PK
    string Slug UK
    string Name
    string Role
    string PhotoPath
    string Highlights "markdown"
    string Bio "markdown"
    int Sort
    bool Active
  }
  PageText {
    int Id PK
    string Page
    string BlockKey
    string Body "markdown"
  }
  ContentHistory {
    int Id PK
    string TableName
    int RowId
    string SnapshotJson
    string ChangedBy
    datetime ChangedAt
  }
```

## Tables

### Sites and hours
| Table | Notes |
|---|---|
| `Site` | Replaces RTC-02's `Facility` and RTC-04's `Site`, and holds what was the club settings: court rates, the 4pm prime-time cut-off, PCT dates and rate, guest fee, membership fees, family day text and the daytime play package. Today's settings all come from the Indoor sheet, so Outdoor leaves them empty except its guest fee ($10). `ProgramsStart` is when classes start (the "Start Date" cell), not when the site opens; the end comes from the last session. `BookingWindowDays` is how far ahead the public can see (7). There's no slot length column: 30 minutes everywhere |
| `SiteSeason` | Dated per year and copied forward. From today's data, per year: Indoor "Summer" (Jun–Aug) and "Sept–May"; Outdoor one season, May 10 – Sept 15. `BallMachineCount` lives here so it follows the season: Indoor summer 1, Indoor Sept–May 2, Outdoor 1 |
| `SeasonHours` | One or more open/close ranges per weekday. A day with no rows is closed. Outdoor bookings run the full open hours in 30-minute slots |
| `SiteException` | On the site, not the season: an exception is a date at a site, and an extra opening before the season starts has no season to belong to |
| `Court` | Seeded: Indoor 1–6, Outdoor 1–14. No tiers |

### Programs
| Table | Notes |
|---|---|
| `ProgramFamily` | One program across sites: its `Code` (the URL slug, e.g. `junior-jd`), `Group` (enum Junior, Adult, Senior) and `Sort`. Seeded by the importer from its approved list |
| `SiteProgram` | **One row per program per site, with everything staff edit for it.** Each workbook sheet becomes up to two rows (Outdoor, Indoor); `Junior_JD_Evening` and `Junior_JD_Saturday` become outdoor rows in JD's `ProgramFamily` with `Variant` = Evening or Saturday. Rows in the same family are paired for the public page's Indoor/Outdoor toggle. Unique on (`SiteId`, `ProgramFamilyId`, `Variant`). `CostText` is the key-facts wording; `PriceCents` + `PriceUnit` drive Find a program and "Also for…" ("$144 /9 wks"). Name, lede and levels are typed per row; a "copy from the other site" action can come later |

**`Levels` JSON:** `[{ key, name, description }]`, parsed from the `<b>Name</b> - text` cells. `description` is markdown.

**`Sessions` JSON:** `[{ name, ranges: [{ first, last }], skips: [{ first, last }], note }]`. Extra ranges ("& 11/30/2026 - 12/19/2026") and skips ("(skip 9/7/2026)", "No leagues: 11/23 – 11/28") are parsed; prices and other text become the note. The session timeline draws skips as breaks.

**`Timetables` JSON:** `[{ title, columns: [{ label, levelKey? }], rows: [{ label, days: [Mon…Sun], cells: [{ times: [{ start, end }] }] }] }]`, one cell per column. A program can have several tables ("Daytime", "Evening"). Row label and day list are separate because labels like "Monday - Thursday" or "Friday (Match Day)" say more than the day. Columns point at a level by `levelKey`; header text often differs from level names ("Adv Beginner", "Tourney Group"), so the importer matches and flags misses.

### Prices and services
| Table | Notes |
|---|---|
| `MembershipDue` | Indoor six dues per month, Outdoor four per season. Outdoor's "Guest Fee" row moves to `Site.GuestFeeCents`. **The first table the importer builds** (RTC-06 step 3) |
| `PriceGroup` | One price table on a page: the Pro Shop's "Stringing Services" and "Strings" (`ServiceId` null), and one per service ("Private Lessons", "Parties", "Birthday Parties", `ServiceId` set). `Key` is an optional token name. Seeded on Indoor |
| `PriceItem` | A row in a price group. The one stringing policy line that isn't a price is a text-only row (`PriceCents` null); policy lines that repeat prices are dropped. `Key` is an optional token name. `Sort` starts at 1 per group |
| `Service` | A whole page: Private Lessons, Parties, Birthdays. Title and markdown text; its prices are the `PriceGroup` rows pointing at it. Not listed in Find a program. Imported into Indoor |

Pages built from these tables show every row grouped by site, with no hard-coded site. With only Indoor rows they look like today.

### What's new, events, photos
| Table | Notes |
|---|---|
| `Update` | What's New. Club-wide, no site. `ShowAsBanner` puts it in the home announce strip (at most one). `EventId` gives an event a What's New card without retyping it. `Label` has no source and starts empty. `Style` is dropped |
| `EventSeries` | The same event across years (e.g. "Adult Doubles Tournament"), for the archive. Next year's event joins its series in the admin |
| `Event` | Kept after it passes, so past events stay as an archive with no public page yet. `SeriesId` links it to its `EventSeries`. `CostText` stays free text: an event's cost is one-off and not reused elsewhere. Monthly items such as the free adult beginner lesson are entered as dated events; the admin gets "repeat monthly until" |
| `Photo` | The club photo library. Placements: `ShowOnHome` (home carousel), `HeroSiteId` (that site's hero pool, random pick per request; one photo in the pool pins it), `SiteId` (that site's page), `EventId` (event archive) |
| `Document` | Public PDFs. `/documents/{FileName}` keeps today's URLs; replacing the file keeps the row |
| `Pro` | From the seven `Pages/Pros/*.cshtml`, entered by hand or scraped once |
| `PageText` | Editable copy blocks on the facility, home and about pages. Unique on (`Page`, `BlockKey`) |
| `ContentHistory` | A snapshot before every admin save, for Restore |

### Reservations (built in Phase 4)
`BookingSeries`, `Booking`, `BookingSegment` and `BookingPlayer` as RTC-04 describes and the diagram shows. `Member` and the fee split come after reservations go live; until then `BookingPlayer` keeps the typed name and a member tick box. These tables aren't created in Phase 1.

## Where the prototype's data comes from
| Feature | Data |
|---|---|
| Hero status, availability lines, 14-day link | `SiteSeason`, `SeasonHours`, `SiteException`, bookings |
| Hero photo | `Photo.HeroSiteId` pool |
| Rain banner | `Booking.MovedInside` |
| Home announce strip | `Update.ShowAsBanner` |
| This week at RTC | Computed: timetable rows inside active sessions, session starts, events, closures |
| What's new and its featured figure | `Update` |
| Find a program | `SiteProgram.ListName`, `PriceCents`, `PriceUnit` (member price, site in season) |
| Two sites, one club | `Site` (photo, address, phone, court rate, guest fee), `SiteSeason` (hours) |
| At the club carousel | `Photo.ShowOnHome` |
| Program key facts and "Also for…" | `SiteProgram` |
| Session timeline and table | `SiteProgram.Sessions` |
| Levels and weekly class times | `SiteProgram.Levels`, `SiteProgram.Timetables` |
| Please take note | `SiteProgram.Notes` |
| Hours tables | `SiteSeason`, `SeasonHours` |
| Dues and stringing price lists | `MembershipDue`, `PriceItem` |
| Lessons and parties pages | `Service` |
| Events, pros | `Event`, `Pro` |
| Facility page season banner | `Site.ProgramsStart`, `RegistrationOpens`, `BrochureDocumentId` |

## Source data the importer flags
- **Dates with no year:** "Monday, April 6th", "August 10th", "July 4th". The importer uses the season's year (2026, or 2027 for indoor sessions after December).
- **Stale notes:** "No Classes Thursday July 4th, 2023", "Starts June 6th, 2024", "Play begins Monday, June 3rd".
- **Price only in notes:** APD outdoor has no Cost; "$275.00 for 15 classes" and "$198 per 9-week session" are in Notes.
- **Formatting markdown can't keep:** APD's red `<span style="color: Red;">BUY IN BULK…`.
- **A timetable row carrying data:** "Saturday Afternoon Live\nBegins: 10/3/2026\nPer Time Cost: $16/members, $26/public".
- **Senior Doubles indoor:** the session "Starts Monday" holds a bare 2024 date with no end.
- **Empty blocks** (Boot Camp outdoor, TGI Thursday indoor, JD Evening/Saturday indoor) aren't imported.
- **Typos kept as typed:** "Satruday", "form the baseline". ("Touranment" and "Ice Create" are fixed by approved event titles.)

## How the workbook is organised
- One sheet per program, each with Outdoor and Indoor blocks of the same five parts: Registration Date, Cost, Sessions, Schedules, Notes. Staff already think "the outdoor block of this program", which is why `SiteProgram` is one row per site.
- A block can have several timetables, each with its own title and columns.
- JD Evening and JD Saturday pull JD's name and levels by formula, with their own sessions, cost and notes.
- Levels live in the Description row as `<b>Name</b> - text`; plain cells are the description.
- Item Costs are fixed keys mixing numbers and HTML text; they become typed `Site` columns.
- Updates and Events overlap (City Championships, Adult Doubles are in both).

## Decision log
| Date | Decision |
|---|---|
| 2026-11-16 | PascalCase singular table names |
| 2026-11-16 | Two sites; Indoor/Outdoor switch scopes every admin page |
| 2026-11-16 | Markdown for all staff text, raw textarea with preview, no toolbar |
| 2026-11-16 | `Facility` and club settings merge into `Site`; `SlotMinutes` and `CurrentYear` dropped; `ProgramSeasonStart` renamed `ProgramsStart` |
| 2026-11-16 | `Program` is one row per site; levels, sessions and timetables are JSON on the row; JD Evening/Saturday are variant rows |
| 2026-11-16 | `SiteException` stays on `Site` |
| 2026-11-16 | `PriceItem` and `Service` stay separate, get `SiteId`, import into Indoor; pages group by site |
| 2026-11-16 | No `Media` table; file paths on each row |
| 2026-11-16 | Seasons dated per year; Indoor 2 a year, Outdoor 1 |
| 2026-11-16 | Outdoor opens May 10; outdoor bookings use the full open hours in 30-minute slots |
| 2026-11-16 | Two ball machines: summer 1 Indoor and 1 Outdoor, winter both Indoor; `BallMachineCount` on `SiteSeason` |
| 2026-11-16 | `Member` and fee split after reservations go live; reservation tables built in Phase 4 |
| 2026-11-16 | Numeric list price on `Program` and `Service` for Find a program |
| 2026-11-16 | Stringing price lines kept as numbers; repeating policy lines dropped |
| 2026-11-16 | Home banner from `Update.ShowAsBanner`; `Update.EventId` links an update to an event; `Event.Series` for the archive |
| 2026-11-16 | This week is computed; monthly items are dated events |
| 2026-11-16 | Photo placements: home carousel, hero pool, site page, event |
| 2026-11-16 | No migrations until the schema freezes; the importer drops and recreates the database |
| 2026-11-16 | `Program` renamed `SiteProgram` (table and class), so it never clashes with .NET's startup `Program` class |
| 2026-11-16 | Timetable cells wrap their time ranges (`cells: [{ times: [...] }]`) because EF can't map a list of lists to JSON |
| 2026-11-16 | The members daytime play package isn't offered now but may return: keep `WeekdayPlayPackageCents` ($99), and make sure nothing shows it at go-live (its What's New update included). How it's switched off is settled when `Update` is imported |
| 2026-11-16 | Pro Shop prices are two groups, "Stringing services" and "Strings", each shown as a table of item and price (not a bullet list) |
| 2026-11-16 | Page copy: a sentence that carries a price, date or time stays in the Razor page with the value from the database, so it's typed once. Other copy staff may change is `PageText`. *Superseded the same day by value tokens (next row)* |
| 2026-11-16 | Value tokens: staff text (`PageText`, `Service.Body`, …) can carry tokens the page fills from the database, with a preview and a save that rejects unknown tokens. Built as the `PageText` pattern in Phase 2, before any public page. Site settings have fixed token names in code; `PriceGroup.Key` (unique per site), `PriceItem.Key` (unique per group) and `MembershipDue.Key` (unique per site) are optional names staff set when they want a row in text. Syntax settled in that pattern |
| 2026-11-16 | Services aren't in Find a program; `Service` loses `ListPriceCents`, `ListPriceUnit` and `ListGroup`. Service prices are a `PriceGroup` linked by `ServiceId`, shown as tables. Parties' "Site rental" has no price, with the note "Call for details" (a text-only row) |
| 2026-11-16 | Links are foreign keys, never matching text. `PriceItem.Group` text becomes the `PriceGroup` table. `SiteProgram.Code` (pairs a program's site rows by text) is revisited when programs are imported |
| 2026-11-16 | Find a program shows each program's member price at the site in season (Outdoor during its season, Indoor otherwise; a one-site program shows that site), with a faded "* member prices shown" note. Terry reviews how it looks when the page is built |
| 2026-11-16 | The three service texts are approved rewrites, not the source wording |
| 2026-11-16 | Files are stored as `media/{yyyy}/{FileName}` (not a GUID), with a numeric suffix on a clash. `/documents/{FileName}` finds the `Document` row and serves its `FilePath` |
| 2026-11-16 | Raise the Net is retired: its donor form, and any update or event about it, aren't imported |
| 2026-11-16 | Updates: the two that repeat events become cards linked by `EventId` with no text (the event's details show; differences are flagged). Stale 2024 updates and "Racket Stringing" aren't imported. The play package update is imported already expired (ShowUntil 2026-11-15). The free adult lessons stay an update until the admin can repeat events monthly. Kept texts are approved rewrites |
| 2026-11-16 | `Event.Series` text becomes the `EventSeries` table (`Event.SeriesId`). Event text and the two misspelled titles are approved rewrites. An entry deadline with no year takes its event's year |
| 2026-11-16 | `SiteProgram.Code` and `Group` move to a `ProgramFamily` parent (`SiteProgram.ProgramFamilyId`); `Group` is an enum. Codes come from an approved map of source IDs |
| 2026-11-16 | Programs import: `PriceCents` is the member price (Find a program picks the site in season at display time); only `<b>` and `<br>` become markdown, other tags are removed and flagged. APD's prices are placeholders from its notes (Indoor $198 per 9 Week Session, Outdoor $275 per 15 Classes) until the club confirms. Instructional League's "Adult classes start Monday, June 1st" and APD Indoor's "Saturday Afternoon Live" timetable row aren't imported. Stale notes stay in Notes, flagged |
| 2026-11-16 | Pros are parsed from the old `Pages/Pros` files: Slug first-last, Highlights from the index cards, Bio as markdown (facts as a bold-label list, sections as `###` headings, sayings as quotes). Role has no source and starts empty; photos come with the Photo import. Erich Grabowski's Playing Experience, identical to Jeff Butorac's, is imported and flagged |
| 2026-11-16 | `Site.Address`, `Phone` and `Summary` come from the old facility pages' address blocks and home page panels. `MapUrl` is a current Google Maps search link for the address; the old map and bird's-eye links aren't kept. Indoor's 2700 Country Club Road (RTC-04 says 2100) and Outdoor's ZIP 55906 (its map link says 55901) are flagged until the club confirms |
| 2026-11-16 | Photos: the old carousels become `Photo` rows (home → `ShowOnHome`, Indoor page → `SiteId`; Pro Shop and the Parties image go to the library with no placement, since nothing places them). `Facility.*` images fill `Site.PhotoPath`, pro photos `Pro.PhotoPath`. Every image is resized by `Infrastructure/Images/ImageResizer` (SkiaSharp; 2000px, 600px thumbs in `media/{yyyy}/thumbs/`, upright, no EXIF). Logos, icons, COVID notices, ads, old update graphics and former pros' photos aren't imported. The hero pool and `TakenOn` start empty |
