# RTC schema

Phase 1, step 2b. Drafted 2026-11-05 and revised 2026-11-16 from `RTCData.xlsx`, `rtcsettings.json`, the plans and the prototype, with every question answered by Terry (see "Decision log" at the end). Approved at the Phase 1 schema review (2026-11-16); every change since is in the decision log.

This document is the source of truth for tables. Where RTC-02, RTC-04 or RTC-06 list columns, this wins.

**Reading it:** everything above "## Decision log" is the schema. The log below it is history, about three quarters of this file: search it for a table or column name when you need the reason for a change, and don't read it through.

## Conventions
- **Names:** PascalCase, singular (`Site`, `SiteSeason`, `PriceItem`). No underscores.
- **Keys:** `int` identity `Id` on every table. Codes and slugs are unique where a URL or the importer uses them.
- **Links are foreign keys**, never matching text, so a typo or a rename can't break them. Grouping rows by a shared text value counts as a link: it gets its own table (e.g. `PriceGroup`).
- **Money:** whole cents in an `int` (`PriceCents`). Display text is generated from it, so a price is typed once.
- **Dates and times:** `DateOnly` and `TimeOnly`, local time (America/Chicago).
- **Text staff write:** markdown, in columns with no suffix (`Body`, `Lede`, `Bio`). Edited in a plain textarea with a live preview, no toolbar. Rendered with Markdig, raw HTML off, links limited to http, https, tel and mailto; PDF and external links open in a new tab. Underline, colour and value tokens use link-shaped commands, `[text](underline; color: red)` and `[key](value)` (decision log, 2026-11-16).
- **JSON columns:** only for structured data the site computes with: a program's `Levels`, `Sessions` and `Timetables`. Mapped to C# records with EF Core's `ToJson()`.
- **Files (2026-11-24):** stored under `Rtc:DataPath/media/{folder}/{FileName}`, mirroring the media folders so they're readable on disk (`media/events/{occurrence id}/` for event images, `media/documents/` for PDFs); a name already used there gets a `-2`, `-3`… suffix, so a replaced file keeps its old version for Restore. Images are `MediaFile` rows and PDFs `Document` rows, each keeping `FilePath` relative to `Rtc:DataPath` (and `ThumbPath` for images). Other rows link to an image by `MediaFile` id, never by path.
- **Content rows:** `Active` (hide without deleting), `Sort`, `UpdatedBy`, `UpdatedAt`. There is no content history (RTC-18); a save with nothing changed says "Nothing changed." **Deletes (RTC-18):** hard deletes everywhere except rows bookings point at, which keep `IsDeleted` as a hidden flag with no Restore: `SiteProgram`, `PctGroup`, `Event`, `CourtRate`.
- **Sites:** two rows, Indoor and Outdoor. Every site-owned table has `SiteId`, and every site admin page has the site in its URL (`/admin/indoor/…`, 2026-11-17).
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
  BookingSegment ||--|{ BookingSlot : "half hours held"
  Court ||--o{ BookingSegment : "booked by"
  Booking ||--o{ BookingPlayer : players
  Site ||--o{ CourtRate : prices
  CourtRate |o--o{ BookingPlayer : "charged at"
  Member |o--o{ BookingPlayer : "plays as"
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
    int PhotoId FK "MediaFile"
    date ProgramsStart
    date RegistrationOpens
    date RegistrationCloses
    int BrochureDocumentId FK
    int BookingWindowDays
    int GuestFeeCents
    int BallMachineFeeCents
    int MembershipProcessingFeeCents
    int MembershipCancelFeeCents
    decimal PrepayDiscountPercent
  }
  CourtRate {
    int Id PK
    int SiteId FK
    string Kind "Standard, Prime, Pct, NoCharge, Custom, Promotion"
    string Name
    string Key "unique per site"
    string Description "markdown"
    int HourlyCents "per court hour; 0 = covered; Custom: set per booking"
    int PurchaseCents "what you buy, if anything"
    string PriceNote "per month, for 10 visits"
    string Windows "JSON: days, from, until"
    date AvailableFrom
    date AvailableUntil
    bool IsDeleted
    int Sort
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
    bool IsCloseNow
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
    string Notes
    string CreatedBy
    datetime CreatedAt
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
    bool BallMachine
    int BallMachineFeeCents
    string BallMachinePaidBy
    bool MovedInside
    string MovedInsideBy
    datetime MovedInsideAt
    int RainFromBookingId FK "null"
    string Notes "Desk Notes"
    string CreatedBy
    datetime CreatedAt
    string UpdatedBy
    datetime UpdatedAt
  }
  BookingAudit {
    int Id PK
    int SiteId "no FK: outlives what it describes"
    string Action "Deleted, ChargeReduced"
    bool ByClosure
    datetime ActionAt
    string Account "staff name and email"
    string Reason "null"
    date Date
    date ThroughDate "null; a series delete's last date"
    time Start
    time End
    string Courts
    string Type
    string GroupProgramInstructor
    json Details "typed record named by Kind"
  }
  BookingSegment {
    int Id PK
    int BookingId FK
    int CourtId FK
    time Start
    time End
  }
  BookingSlot {
    int Id PK
    int BookingSegmentId FK
    int CourtId FK "unique with Date, Slot"
    date Date
    int Slot "half hours after midnight"
  }
  BookingPlayer {
    int Id PK
    int BookingId FK
    int MemberId FK "a typed guest is a Member row too"
    string Name
    bool IsMember
    int GuestFeeCents "site fee when booked, before waiver"
    bool GuestFeeWaived "this booking only"
    string PaidBy "null, Cash, Credit"
    int CourtRateId FK "null for a program visit"
    int RateCents "snapshot: hourly court rate or flat program visit"
    int Sort
  }
  Member {
    int Id PK
    string FirstName
    string LastName
    string Email "null; booking emails"
    string Phone
    bool DisplayMyName "name on the public schedule"
    int MergedIntoMemberId FK "legacy soft merges only; new merges delete source"
    datetime CreatedAt "earlier of the two kept on merge"
  }
  Member ||--o{ Membership : holds
  Site ||--o{ Membership : accepts
  MembershipDue ||--o{ Membership : classifies
  Member |o--o{ Membership : "household primary"
  Membership {
    int Id PK
    int MemberId FK "unique with SiteId"
    int SiteId FK
    int MembershipDueId FK "required; no Membership row means guest"
    bool NoCharge "defaults the court rate at this site"
    bool IsPrimary "explicit designation at this site"
    int PrimaryMemberId FK "null when unassigned or primary; IsPrimary and a link cannot coexist"
    datetime CreatedAt
    datetime UpdatedAt "for a later member since"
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
    bool RecordDropInNames "roll call and visit prices in bookings"
    bool Hidden "Do Not List Class Publicly"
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
    string Key "token name, unique per site (not deleted)"
    int PriceCents
    string Period "Month or Season"
    bool CoversHousehold
    int Sort
  }
  PriceGroup {
    int Id PK
    int SiteId FK
    string Name "unique per site (not deleted)"
    string Key "token name, unique per site (not deleted)"
    string Code "privates, parties, birthdays; null = staff group"
    string Body "markdown, built-in groups only"
    int Sort
  }
  PriceItem {
    int Id PK
    int PriceGroupId FK
    string Label "unique per group (not deleted)"
    string Key "token name, unique per group (not deleted)"
    int PriceCents "null = text-only line"
    string Note
    int Sort
  }
```

### Content and files
```mermaid
erDiagram
  Document |o--o{ Site : brochure
  Document |o--o{ EventOccurrence : "entry form"
  Site |o--o{ Event : where
  MediaFolder |o--o{ MediaFile : files
  EventOccurrence |o--o{ MediaFile : "gallery (owns)"
  MediaFile ||--o{ Photo : "shown in lists"
  Site |o--o{ Photo : "hero, site page, shop lists"
  PriceGroup |o--o{ Photo : "service photos"
  MediaFile |o--o{ Site : photo
  MediaFile |o--o{ Pro : photo
  Update |o--o{ Photo : "images"
  MediaFile |o--o{ EventOccurrence : thumbnail
  EventOccurrence |o--o{ Update : "card for"
  Event ||--|{ EventOccurrence : "dates, each year"
  Site {
    int Id PK
    string Code UK
  }
  MediaFolder {
    int Id PK
    string Code UK "disk folder: indoor, outdoor, pros, pro-shop, misc"
    string Name
    int Sort
  }
  MediaFile {
    int Id PK
    int FolderId FK "null when an occurrence owns it"
    int EventOccurrenceId FK "null when in a folder"
    string FileName
    string FilePath UK
    string ThumbPath
    string Caption
    date TakenOn "null"
    int Focus "null: each view's default; crop, % from top"
    int Width
    int Height
    int Bytes
    int Sort "gallery order"
    string UploadedBy
    datetime UploadedAt
  }
  Photo {
    int Id PK
    int MediaFileId FK
    string List "Home, Hero, SitePage, Shop, Service, Update"
    int SiteId FK "Hero, SitePage, Shop"
    int PriceGroupId FK "Service"
    int UpdateId FK "Update"
    int Sort
    bool Active
  }
  Document {
    int Id PK
    string FileName UK "keeps /documents URL"
    string Title
    string FilePath
    int Bytes
  }
  Update {
    int Id PK
    string Title
    string Label
    string Body "markdown"
    string ImageShownAs "Thumbnail, Flyer, FlyerLink"
    int FlyerShowPercent "null: its row's cut"
    date ShowFrom
    date ShowUntil
    bool IsFeatured
    string FeatureFigure
    string FeatureFigureNote
    bool ShowAsBanner
    string BannerText
    string BannerLinkText
    string BannerLinkUrl
    int EventOccurrenceId FK "null"
    int Sort
  }
  Event {
    int Id PK
    string Title
    bool IsRecurring "fixed when added"
    string Who
    int SiteId FK "null"
    string LocationText
    string Theme "None default"
    bool IsDeleted
  }
  EventOccurrence {
    int Id PK
    int EventId FK
    date FirstDate
    date LastDate
    time StartTime "null = no set time"
    time EndTime "null"
    int EntryFormDocumentId FK "null"
    date EntryDeadline
    string CostText
    string Body "markdown"
    int ImageId FK "thumbnail, MediaFile, null"
  }
  Pro {
    int Id PK
    string Slug UK
    string Name
    string Role
    int PhotoId FK "MediaFile, null"
    string Birthplace
    string Resides
    string Education
    int StartYear "At RTC Since"
    string Bio "markdown"
    int Sort
    bool Active
  }
  PageText {
    int Id PK
    int SiteId FK "null = club-wide"
    string Page
    string BlockKey
    string Body "markdown"
  }
```

## Tables

### Sites and hours
| Table | Notes |
|---|---|
| `Site` | Replaces RTC-02's `Facility` and RTC-04's `Site`, and holds what was the club settings: guest fee and membership fees. Court rates, and when each applies, are `CourtRate` rows (2026-11-17). Today's settings all come from the Indoor sheet, so Outdoor leaves them empty except its guest fee ($10). `ProgramsStart` is when classes start (the "Start Date" cell), not when the site opens; the end comes from the last session. `BookingWindowDays` is how far ahead the public can see (7). There's no slot length column: 30 minutes everywhere |
| `SiteSeason` | Dated per year and copied forward. From today's data, per year: Indoor "Summer" (Jun–Aug) and "Sept–May"; Outdoor one season, May 10 – Sept 15. `BallMachineCount` lives here so it follows the season: Indoor summer 1, Indoor Sept–May 2, Outdoor 1 |
| `CourtRate` | Every rate a player can be charged for court time at a site; each site has its own rows. Built in, can't be deleted: `Standard` (Court Time), `NoCharge` ($0) and `Custom` (staff type the hourly price on the booking) at both sites; `Prime` (Prime-Time) and `Pct` (the season price shown on the site, with the PCT season as its Availability and its note as its Description; PCT bookings aren't charged per booking) at Indoor only. `Promotion` rows are what the club invents: Sunday Is Family Day ($30/hr), Weekday Play Package ($0/hr after $99 per month), punch cards ($0/hr after "$150 for 10 visits"). `Windows` says when a rate applies (e.g. Prime-Time Mon–Fri 4–10pm, Sat–Sun 8am–10pm); a booking defaults to the Court Time or Prime-Time rate whose window covers its start. `AvailableFrom`/`AvailableUntil` (both optional) say when a promotion is offered. Deleting sets `IsDeleted`: the rate leaves the admin list and booking picker, bookings keep pointing at it, and Name and Key stay unique among rates that aren't deleted. Nothing tracks who bought a package or punch card. Imported: Indoor's Court Time $24 (Mon–Fri 8am–4pm), Prime-Time $30 (Mon–Fri 4–10pm, Sat–Sun 8am–10pm), PCT $24, Family Day $30; Weekday Play Package expired (until 2026-11-16) |
| `SeasonHours` | One or more open/close ranges per weekday. A day with no rows is closed. Outdoor bookings run the full open hours in 30-minute slots |
| `SiteException` | On the site, not the season: an exception is a date at a site, and an extra opening before the season starts has no season to belong to |
| `Court` | Seeded: Indoor 1–6, Outdoor 1–14. No tiers |

### Programs
| Table | Notes |
|---|---|
| `SiteProgram` | **One row per program per site, with everything staff edit for it** (2026-11-22, replacing `ProgramFamily` and `Variant`). `Group` (Junior, Adult, Senior), `Sort` within the group, `Slug` (the public page's URL segment, unique per site among programs not deleted; set when the program is added and never changed), `Name`, `MediumName`, `ShortName`, `Lede` (Description), `PriceCents`, `PublicPriceCents`, `PriceUnit` (the Cost line is built from them, `ProgramCost`), `Membership` (Required or NotRequired, required, NotRequired by default; Terry, 2026-11-25), `RecordDropInNames` (the program's bookings record who showed up and charge the per-visit price; off by default), `Hidden` (labelled Do Not List Class Publicly: left out of the public menus and lists but still bookable and open by its URL; off by default; Terry, 2026-12-02), `Notes` (the Take Note List), `Levels`, `Schedules`, `Active` (Enabled), `IsDeleted`. No registration fields: the key facts use the site's Program Details dates |
| `ClubSettings` | One row: `CurrentSeasonSiteId` (null = Auto), picked on the dashboard (RTC-03) |

**`Levels` JSON:** `[{ key, name, mediumName, shortName, description }]`. `key` starts with "L" and takes the next shared `NextKey` value. It stays stable after creation and is never reused. `description` is Markdown. A program needs at least one level and Weekly Hours uses their saved order.

**`Schedules` JSON:** `[{ key, name, takeNote, sessions: [{ name, ranges: [{ first, last }], skips: [{ first, last }], notes }], hours: [{ days, cells: [{ levelKey, times: [{ start, end }] }] }] }]`. At least one schedule; a program's only one is "Default Schedule". `key` is "S" and the next number, like a level's. `takeNote` is a markdown list added after the program's Notes while that schedule shows; a session's `notes` is any markdown. A row is named from its days ("Monday", "Mon–Thu"), or is a special day with a `label` and exactly one day, listed after the weekly rows (Terry, 2026-11-25); rows are saved in day order; a cell holds one level's times, and a level with no times in a schedule is left off that schedule on the public page. A special day's row also carries `key`, "D" and the next number, which bookings point at (Terry, 2026-12-05).

### Prices and services
| Table | Notes |
|---|---|
| `MembershipDue` | Indoor six dues per month, Outdoor four per season. Outdoor's "Guest Fee" row moves to `Site.GuestFeeCents`. **The first table the importer builds** (RTC-06 step 3) |
| `PriceGroup` | One price table: the Pro Shop's own groups ("Stringing Services", "Strings"; `Code` null, staff add and delete them) and the built-in service groups ("Private Lessons", "Parties", "Birthday Parties"; `Code` `privates`, `parties`, `birthdays`, unique per site; can't be deleted). Deleting a group deletes its items and Service photos (RTC-18). Only a built-in group has `Body` (markdown staff text, seeded from RTC-11's approved copy) and photos (`Photo.PriceGroupId`); its public page finds it by `Code`. `Key` is an optional token name. Seeded on Indoor |
| `PriceItem` | A row in a price group. The one stringing policy line that isn't a price is a text-only row (`PriceCents` null); policy lines that repeat prices are dropped. `Key` is an optional token name. `Sort` starts at 1 per group |

Pages built from these tables show every row grouped by site, with no hard-coded site. With only Indoor rows they look like today.

### What's new, events, photos
| Table | Notes |
|---|---|
| `Update` | What's New. Club-wide, no site. `ShowAsBanner` puts it in the home banner strip (several may; 2026-11-20). `EventOccurrenceId` gives one of an event's dates a What's New card without retyping it. `Label` has no source and starts empty. `Style` is dropped. Deleting it deletes its photos (RTC-18) |
| `Event` | What stays the same each time (Terry, 2026-11-21): title, who and where (a site or `LocationText`). `IsRecurring` is set when it's added (**Add One-Time Event** or **Add Recurring Event**) and never changes. Every event has at least one occurrence; a one-time event has exactly one. `Slug` (`/events/{slug}`) is set when it's added and never changes; unique among every event, deleted ones too (2026-11-26). Kept after it passes: each earlier date has its own page (`/events/{slug}/{year}`). `Theme` (`EventTheme`, stored as text; 2026-11-30) is None, IceCream, FourthOfJuly, Halloween or LadiesNightOut; it dresses the event's page, its tile's date and its What's New card for every date, earlier years included, and the art lives in code (`EventThemeArt`) |
| `EventOccurrence` | One time the event happens: dates, optional times (`StartTime` and `EndTime`, the same each day; an end needs a start and comes after it; 2026-12-01), entry form, entry deadline, cost (`CostText`, free text), text (`Body`; a new occurrence starts with the previous one's text and times), an optional `ClosingSummary` (staff markdown, shown once the last day has passed; 2026-11-26) and an optional thumbnail (`ImageId`). Its gallery is the `MediaFile` rows it owns (`MediaFile.EventOccurrenceId`; 10 to 30 photos), uploaded on its page (2026-11-24). Occurrences are added by hand, usually once a year; there's no "repeat until" |
| `MediaFolder` | The fixed image folders (Indoor, Outdoor, Pros, Pro Shop, Flyers, Shout-Outs, Miscellaneous; Flyers and Shout-Outs added 2026-11-27), seeded by the importer and changed only by Terry in the database; staff can't add, rename or delete them (2026-11-24). `Code` is the disk folder under `media/` |
| `MediaFile` | One image in the library (2026-11-24). In exactly one folder (`FolderId`) or owned by one event occurrence (`EventOccurrenceId`, its gallery, in `Sort` order), never both. `Caption` is the one caption every list shows; `TakenOn` comes from the photo's EXIF date on upload. `Focus` is its Crop, where every cropped view of it sits (0, 25, 50, 75 or 100 percent from the top; null keeps each view's default, the top for a pro's portrait, else the middle). `FilePath` is unique. Delete is a hard delete (RTC-18): the files on disk go, its `Photo` rows cascade, and a field using it (`Site.PhotoId`, `Pro.PhotoId`, `EventOccurrence.ImageId`) becomes null (`SET NULL`); refused while any brochure draft is open |
| `Photo` | An image shown in an explicit, ordered photo list (2026-11-24, replacing the placement columns): `List` is `Home` (the home At the Club carousel), `Hero` (that site's hero pool, random pick per request; one photo in the pool pins it), `SitePage` (that site's page), `Shop` (that site's Pro Shop page) or `Service` (a built-in service group, `PriceGroupId`; a service page shows none, one, or a carousel from two), or `Update` (a What's New update's images, `UpdateId`, 2026-11-27). `SiteId` is set for Hero, SitePage and Shop. `Active` false hides it and keeps the row, so adding the same image again brings it back. A list is never "every image in a folder" |
| `Document` | Public PDFs only (2026-11-24). `/documents/{FileName}` keeps today's URLs; `FileName` is set when added and never changes. Replacing the file keeps the row and its URL, writing the new file beside the old. Delete is a hard delete (RTC-18): `Site.BrochureDocumentId` and `EventOccurrence.EntryFormDocumentId` using it become null; refused while any brochure draft is open |
| `Pro` | From the seven `Pages/Pros/*.cshtml`, entered by hand or scraped once. `Slug` (`/pros/{slug}`) is set when a pro is added and never changes; unique among every pro, deleted ones too, so an old link never points at someone else. `Active` shows a pro on the public site (a new pro starts disabled); Delete is a hard delete (RTC-18; programs hold instructors as text, so nothing points at a pro). `Birthplace`, `Resides`, `Education` and `StartYear` (a year, "At RTC Since") are fields; `Bio` is the one staff text, its sections started with `#` (2026-11-24) |
| `PageText` | Editable copy blocks on the facility, home and about pages. Unique on (`SiteId`, `Page`, `BlockKey`); `SiteId` is null for club-wide blocks. Blocks are listed in code (`PageBlocks`) and seeded by the importer. None are listed today (2026-11-19), so the table is empty |
| `MaintenanceCheck` | A ticked item on a site's Seasonal Maintenance checklist (RTC-12): `Page` is the item's admin page from `SiteSections`. Only exists while `Site.MaintenanceStartedAt` is set; cleared on entering or leaving the mode. Always on live, never in a draft |

### Reservations (built in Phase 4)
`BookingSeries`, `Booking`, `BookingSegment`, `BookingSlot` (the unique (court, date, half hour) backstop) and `BookingPlayer` as RTC-04 describes and the diagram shows, built in RTC-15 step 1 (2026-11-28). The approved booking dialog (2026-11-25) picks players from `Member` (email, No Charge, Display My Name); a typed guest becomes a `Member` row with `IsGuest` (2026-11-28). Made-up members are sample data (`Import:SampleData`); the club's list comes from Terry's CSV. There's no booking count column: "busiest first" is a query. The fee split comes after reservations go live. These tables aren't created in Phase 1. A special day's booking also stores `ProgramSpecialKey` (the row's key) and `ProgramSpecial` (its label as saved) on `Booking` and `BookingSeries` (Terry, 2026-12-05). **RTC-18 (2026-12-06):** a booking delete removes the row (no `CancelledAt`), a series is only `SeriesId` (no `IsException`, `PlannedCourts`, `SkippedDates`, `SeriesCourt` or `SpecialDayStart`), and an empty series row is removed. `BookingAudit` (diagram) keeps one row per delete or charge reduction, with no foreign keys; `Details` is JSON, a record named by its `Kind` (`DeletedBooking`, `DeletedSeries`, `ChargeReduced`; `BookingAuditDetails` in `Data/Models/BookingAudit.cs`, readable with SQLite's `json_extract`; RTC-18 "BookingAudit" has the shapes). `PctGroupMember` (`PctGroupId`, `MemberId`, unique together, cascade from the group; its `Id` keeps the order staff added them) replaces `PctGroup.MemberIds`.

## Where the prototype's data comes from
| Feature | Data |
|---|---|
| Hero status, availability lines, 14-day link | `SiteSeason`, `SeasonHours`, `SiteException`, bookings |
| Hero photo | `Photo` rows in that site's `Hero` list |
| Rain banner | `Booking.MovedInside` |
| Home announce strip | `Update.ShowAsBanner` |
| This week at RTC | Computed: timetable rows inside active sessions, session starts, events, closures |
| What's new and its featured figure | `Update` |
| Find a program | `SiteProgram.ListName`, `PriceCents`, `PriceUnit` (member price, site in season) |
| Two sites, one club | `Site` (photo, address, phone, court rate, guest fee), `SiteSeason` (hours) |
| At the club carousel | `Photo` rows in the `Home` list |
| Program key facts and "Also for…" | `SiteProgram` |
| Session timeline and table | `SiteProgram.Sessions` |
| Levels and weekly class times | `SiteProgram.Levels`, `SiteProgram.Timetables` |
| Please take note | `SiteProgram.Notes` |
| Hours tables | `SiteSeason`, `SeasonHours` |
| Dues and stringing price lists | `MembershipDue`, `PriceItem` |
| Lessons and parties pages | The built-in `PriceGroup` found by `Code`: `Body`, its `PriceItem` rows and its photos |
| Events, pros | `Event`, `Pro` |
| Facility page season banner | `Site.ProgramsStart`, `RegistrationOpens`, `BrochureDocumentId` |

## Source data the importer flags
All answered by the club on 2026-11-16 (decision log). The Senior Doubles indoor end date was accepted on 2026-11-18 and is on RTC-09.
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
| 2026-11-16 | Photo pattern approved (RTC-05 pattern 12). The Pro Shop carousel and the Birthday Parties image stay in the library with no placement; how they're placed is revisited once the Pro Shop and Parties pages exist |
| 2026-11-16 | Club answers: Indoor is 2700 Country Club Road SW, Rochester MN 55902 (RTC-04's 2100 was wrong); Outdoor's ZIP is 55901. Indoor fall registration opens August 10, 2026 and outdoor summer registration opened April 6, 2026 (years added to the source). Instructional League play begins Monday, June 1, 2026; TGI Thursday starts June 4, 2026 (source fixed) |
| 2026-11-16 | Club prices: APD Indoor is 9-week sessions, $198 once a week or $376 twice a week (list price $198 per 9 Week Session); APD Outdoor is $275 per 15 classes, or $410 for 30 (list price $275 per 15 Classes); Senior Doubles Indoor is $9 +tax member, $19 +tax public per visit (list price $9 per Visit) |
| 2026-11-16 | Senior Doubles Indoor starts Monday, September 14, 2026; the end (May 29, 2027, from the other indoor programs) is a placeholder and stays flagged until the club confirms |
| 2026-11-16 | APD's "Elite Big Dog" program is dropped: its outdoor timetable column isn't imported. JD Outdoor's "No Classes Thursday July 4th" note isn't imported, because July 4, 2026 is a Saturday and JD's sessions already skip that week. Erich Grabowski's Playing Experience (a copy of Jeff Butorac's) isn't imported until the club supplies his own |
| 2026-11-16 | Text formatting: staff text is markdown (`**bold**`, `*italics*`; `__text__` is bold in markdown, not italics). What markdown can't say uses a link-shaped command: `[text](underline)`, `[text](color: red)`, with commands separated by `;`, each `key` or `key: value` (space after the colon optional). Commands so far: `color` (CSS colour name or hex), `underline`, `bold`, `italics`. The importer turns `<u>`, `<i>` and colour spans into this form, so APD's underline and red "BUY IN BULK" line are kept |
| 2026-11-16 | Value tokens use the same shape: `[key](value)` replaces the bracket text with the value from the database, and can sit inside other commands (`[Courts are [indoor.court-rate](value) an hour](bold)`). Token names and the renderer are settled in the `PageText` pattern (Phase 2) |
| 2026-11-16 | Photos: the old carousels become `Photo` rows (home → `ShowOnHome`, Indoor page → `SiteId`; Pro Shop and the Parties image go to the library with no placement, since nothing places them). `Facility.*` images fill `Site.PhotoPath`, pro photos `Pro.PhotoPath`. Every image is resized by `Infrastructure/Images/ImageResizer` (SkiaSharp; 2000px, 600px thumbs in `media/{yyyy}/thumbs/`, upright, no EXIF). Logos, icons, COVID notices, ads, old update graphics and former pros' photos aren't imported. The hero pool and `TakenOn` start empty |
| 2026-11-17 | Family Day is one money column, `Site.FamilyDayRateCents` (per hour), replacing `FamilyDayText`. The half-hour price is shown as half of it, as in the source ("$30/hour or $15/half hour"). The importer stores the hourly rate and reports the source as Not parsed if the half-hour price isn't exactly half. If the club ever prices by quantity, use `PriceItem` rows rather than more columns (Terry) |
| 2026-11-17 | `ContentHistory.PageTitle` records the admin page a save was made on ("Site Details", "Booking Details", or "… (Restore)"), because the `Site` row is now edited on three pages. The admin's Indoor/Outdoor switch is replaced by the site in the URL; the dashboard's Manage picks the site (Terry) |
| 2026-11-17 | History is per page: `SnapshotJson` holds only the columns of the page that saved (each page lists its `Columns`), History lists only that page's rows, and Restore sets only those columns. `IsRestore` marks a snapshot written by a restore (Terry) |
| 2026-11-17 | Superseding the row above: history is per save, not per page state. `BeforeJson`/`AfterJson` replace `SnapshotJson` and hold only the fields a save changed. Restore this Change sets one save's Before values and nothing else; a field edited again since is flagged on the card and in the confirm dialog (Terry) |
| 2026-11-17 | Court rates move from `Site` columns to `CourtRate` rows, so the club can add promotions, packages and punch cards without a schema change. `Kind`: `Standard`, `Prime`, `Pct` (built in, one each per site) and `Promotion` (everything else; a package or punch card is a promotion with a purchase price). The rate is picked **per player** on a booking (`BookingPlayer.CourtRateId`), defaulting to Prime-Time on a weekday from `PrimeStartsAt` and at weekends, Court Time otherwise. One rate covers the whole booking, with no 4pm split (club to confirm). PCT bookings carry no rate: PCT is bought for the whole season up front, and its row is the price shown on the site. The player's share is `RateCents` × hours × courts ÷ players, with `RateCents` copied when booked so a later price change doesn't rewrite past reports. A punch card covers one booking ($0). Punches and package holders aren't tracked (Terry). Supersedes the 2026-11-16 Weekday Play Package row and the 2026-11-17 Family Day column row; rates appear in staff text through value tokens (`Key`), named in the PageText pattern |
| 2026-11-17 | Court rates, second pass (Terry): `Active`, `PurchasePeriod` and `Punches` are dropped. A promotion is offered between optional `AvailableFrom`/`AvailableUntil`; `PriceNote` is free text after the purchase price ("per month", "for 10 visits"). `Windows` (days, from, until) replaces `Site.PrimeStartsAt`. Built-ins `NoCharge` and `Custom` (price typed on the booking) are added. Rates are soft-deleted (`IsDeleted`), with Name and Key unique among the rest. History: `ContentHistory` gains `SiteId`, `ItemName` and `Action` (replacing `IsRestore`); a parent page's history includes its child rows (Booking Details shows every rate's adds, edits and deletes), and every parent/child page follows this |
| 2026-11-17 | Rates are per site: Outdoor has only Court Time, No Charge and Custom Rate; Prime-Time, PCT and the promotions are Indoor's. The importer reports a PCT cost or prime-time line at a site without those rates as Not parsed (Terry) |
| 2026-11-17 | The PCT season moves from `Site` (`PctFirstDate`, `PctLastDate`, `PctNote`) to Indoor's PCT rate: `AvailableFrom`/`AvailableUntil` hold the season and `Description` the note ("Dec. 25-31 not included"). The editor's Availability section shows for PCT and promotions, with the same label (Terry) |
| 2026-11-18 | With Elite Big Dog dropped, the approved text of "July 4th Family Tennis Extravaganza" and "Junior Ice Cream Tournament" reads "Advanced through Big Dogs" (Terry) |
| 2026-11-18 | A program page builds its Cost line from `PriceCents` + `PriceUnit` (APD has no `CostText`). Revisited when the program admin is built, if the schema can't say what staff need (e.g. APD's $376 twice-a-week price) (Terry) |
| 2026-11-18 | Senior Doubles Indoor's season (9/14/2026–5/29/2027) is accepted and no longer flagged; it's on RTC-09 for the club to confirm. Import signed off (RTC-06 step 5) (Terry) |
| 2026-11-18 | The import is signed off with no flags. Unconfirmed values live on RTC-09, Terry's reference list for the page-by-page review, not in the report's flags (Terry) |
| 2026-11-18 | `MembershipDue` gains `IsDeleted`: dues are soft-deleted like court rates (RTC-05 pattern 15), since staff text can name them by `Key`. `Label` and `Key` are unique among a site's dues that aren't deleted. Edited on the Membership page (Claude, pattern 15 applied; Terry to review) |
| 2026-11-18 | Soft delete is kept for dues and for every list row staff can delete: History only restores rows that still exist, so a hard-deleted row couldn't be undone. Real deletes with a re-insert on Restore were rejected (Terry) |
| 2026-11-18 | `PriceGroup` and `PriceItem` gain `IsDeleted` (pattern 15); deleting a group soft-deletes its items, and History restores them. Approved with the price-list prototype (Terry) |
| 2026-11-18 | Token names for list rows combine the keys with dots, then a fixed field name in code: `{site}.{group}.{item}.{field}`, e.g. `indoor.strings.head-fxp.price` (fields `label`, `price`, `note` for a price item). Each `Key` stays a simple name: a group's unique per site, an item's unique within its group. Dots because keys contain dashes. The site prefix stays, so a page's text can name the other site's values (Terry, same day). Dues and rates follow the same shape with their own field names. The rest of the syntax is still settled in the `PageText` pattern (Terry) |
| 2026-11-18 | Deleting a price group flags only the group, replacing "deleting a group soft-deletes its items": the items keep their own `IsDeleted` and leave with their group, so restoring the group's "deleted" card brings back the items that were showing; one deleted earlier stays deleted. Pages read items only through a group that isn't deleted (Terry, with the Pro Shop pages) |
| 2026-11-18 | `PriceGroup.Name` is unique per site among groups that aren't deleted (Pro Shop and service groups together); `PriceItem.Label` is unique per group among items that aren't deleted (Terry, with the Pro Shop pages) |
| 2026-11-18 | Value token names are `{site}.{list}.{row}.{field}`. Price items keep `indoor.{group}.{item}.{field}`; dues, rates and site settings use a fixed list name in the group's place (`indoor.dues.family.price`, `indoor.rates.prime-time.hourly`, `indoor.site.guest-fee`), so a group's Data Value Key can't be `dues`, `rates` or `site` (nor `indoor` or `outdoor`, Terry 2026-11-19). A group alone is `indoor.{group}.name`. Names match ignoring case (Terry) |
| 2026-11-18 | Token fields: price item `label`, `price`, `note`; due `label`, `price`, `period`; rate `name`, `hourly`, `purchase`, `price-note`, `times`, `from`, `until`; site `guest-fee`, `processing-fee`, `cancel-fee`, `prepay-discount`, `programs-start`, `registration-opens`, `registration-closes`, `booking-window`, `phone`. One format per field: money drops `.00` ("$24", "$24.50"), percent "10%", dates "August 31, 2026", booking window "7 days"; another format is a new field name when a text needs it (Terry) |
| 2026-11-18 | A token whose row was deleted after the text was saved shows nothing on the public page, not its name. Deleting a row whose tokens are used warns in the confirm, naming the texts; changing or clearing a used Data Value Key is refused, and so is a History restore that would do it (Terry) |
| 2026-11-18 | `PageText` gains `SiteId` (null for club-wide blocks), unique on (`SiteId`, `Page`, `BlockKey`). Blocks are fixed in code, each named by the public page that shows it, and seeded by the importer; staff edit only the text. An empty block isn't shown (Terry) |
| 2026-11-18 | A token whose value is blank right now (a cleared note, a text-only item's price) isn't an error: the preview marks it grey as "(blank now)" and lists it as a reminder, Save goes through, and the public page shows nothing there. Only an unknown name, an unknown command or a bad link blocks Save (Terry, revising the proposal) |
| 2026-11-18 | `Site.BallMachineFeeCents`: the public ball machine fee per booking (free for members with paid court time), edited in Booking Details' Reservations section, token `indoor.site.ball-machine-fee`. The importer stores Indoor's $5 from the old Indoor page's Court Time list; it's on RTC-09. RTC-04's reports total it (Terry) |
| 2026-11-19 | `Service.Body` is dropped: the service pages' wording goes in their Razor code, with the approved copy kept in RTC-11; staff edit only the services' prices. Could come back (RTC-11). |
| 2026-11-19 | Page copy (facility, home, about) goes in the Razor pages, not `PageText`. `PageBlocks.All` is empty, so the Page Text section is hidden; Court Time's copy is kept in RTC-11 for the Indoor page. The feature stays in code for blocks added later (RTC-11). |
| 2026-11-19 | `Update` gains `IsDeleted` (pattern 15 soft delete), so History can restore a deleted update. Its history rows have no `SiteId` (club-wide); a linked event's site doesn't make it a site row (Claude, with the What's New editor; Terry to review) |
| 2026-11-20 | Seasonal Maintenance Mode (RTC-12): `Site.MaintenanceStartedAt` (club time; null when the site isn't in the mode) and a `MaintenanceCheck` table (`SiteId`, `Page`, `CheckedBy`, `CheckedAt`; unique on `SiteId` + `Page`), one row per ticked checklist item, deleted when the site enters or leaves the mode. The items themselves are fixed in code (`SiteSections`). Neither is recorded in `ContentHistory` (Claude, from Terry's checklist answers; Terry to review) |
| 2026-11-20 | `Update` gains `BannerLinkText`, the words of the banner's link (the prototype's "Sign up: (507) 288-4851"); both link fields or neither. The importer makes "Free Adult Beginner/Advanced Beginner Lessons" the banner with the prototype's text, so the admin matches `prototype-3-court-lines.html` (Claude, asked by Terry to correlate the banner; Terry to review) |
| 2026-11-21 | Approved (Terry): `Update.IsDeleted`; `Update.BannerLinkText`, with Save refusing one link field without the other; `Site.MaintenanceStartedAt` and `MaintenanceCheck`. History shows an update's `EventId` as the event's title |
| 2026-11-21 | A brochure draft is a whole copy of the database, `rtc.draft.{site}.db` next to `rtc.db` (RTC-12). Only the drafted tables' rows for that site come back on Apply; `Site.MaintenanceStartedAt` doesn't. In the copy, each drafted table's and `ContentHistory`'s next id starts 1,000,000 above the highest id live or any other open draft has handed out, so ids added in a draft never clash with live's (Claude, building RTC-12; Terry to review) |
| 2026-11-21 | Events split in two (Terry): `Event` keeps what stays the same (title, who, where, `IsRecurring` fixed when added) and `EventOccurrence` holds each time it happens (dates, entry form, entry deadline, cost, text, optional thumbnail). `EventSeries` is dropped. `Update.EventId` and `Photo.EventId` become `EventOccurrenceId` (a promotion and a gallery belong to one occurrence). No "repeat monthly until": occurrences are added by hand, usually yearly. The importer makes each of the five old events (all annual tournaments) a recurring event with one occurrence |
| 2026-11-21 | Events approved (Terry): `EventOccurrence.FirstDate` and `LastDate` both required in the admin (the same day for a one-day event); `Event` and `EventOccurrence` gain `IsDeleted` (pattern 15 soft delete) when Delete is built, and deleting an event warns how many occurrences go with it. Brochure drafts: the id gap is 50, not 1,000,000, and Apply copies ids as they are (no renumbering) until a clash refuses an Apply |
| 2026-11-21 | Programs stay per site in the admin (Terry): each site's program pages edit everything for that site's programs, text included, even when Indoor and Outdoor repeat it. Whether `ProgramFamily` keeps pairing them for the public Indoor/Outdoor toggle is settled with the programs prototype |
| 2026-11-21 | Events Delete built: `Event.IsDeleted` and `EventOccurrence.IsDeleted`. Deleting an event flags only the event (its occurrences leave with it, pattern 15); deleting an event or an occurrence also soft-deletes its What's New promotions (`Update.IsDeleted`), each with its own card in What's New's History. Restoring the event doesn't bring the promotions back; History refuses to restore a promotion while its event or occurrence is deleted. A recurring event's last occurrence can be deleted (the event then shows "No occurrences yet.", as a new recurring event does). Deleted events and occurrences leave Promote Event's picker and the staff text use scan (Claude; Terry to review) |
| 2026-11-21 | No Indoor/Outdoor switch on a public program page (Terry, RTC-01): each site's program is its own page, so nothing needs pairing. Claude's proposal (RTC-08): drop `ProgramFamily`; `SiteProgram` takes `Group` and its own URL slug (unique per site), and Outdoor's Junior Development Evening and Saturday become ordinary programs with their own names. A club-wide **Current Season** setting (Auto, Indoor, Outdoor; RTC-03) needs a home: proposed a one-row `ClubSettings` table with `CurrentSeasonSiteId` (null = Auto) |
| 2026-11-21 | Approved (Terry): drop `ProgramFamily`, with `SiteProgram` taking `Group` and its own slug, done with the Programs admin build; Current Season in a one-row `ClubSettings` table (`CurrentSeasonSiteId`, null = Auto), picked on the dashboard (RTC-03) |
| 2026-11-21 | **Schedules** (Terry): `SiteProgram.Sessions` and `Timetables` become one `Schedules` JSON list, `[{ name, note, sessions, timetables }]`; a program with one schedule leaves its name blank. Text, cost, registration and levels stay on the program and are shared. `Variant` goes: the importer folds Outdoor Junior Development's Evening and Saturday rows into it as schedules **Daytime**, **Evening** and **Saturday**, and a note line only one row has goes on that schedule (Evening's "Classes meet Mondays & Wednesdays or Tuesdays & Thursdays"). Built with the Programs admin |
| 2026-11-21 | Schedule shape (Terry, with the reworked programs prototype): `{ name, takeNote, sessions: [{ name, ranges, skips, notes }], timetable: { columns: [{ label, levelKey }], rows: [{ days, cells }] } }`. One timetable per schedule, with no title; a row has no label, its name comes from its days ("Monday", "Mon–Thu"). `takeNote` is blank or a Markdown list, added to the end of the program's Notes (Please Take Note) while that schedule shows; a session's `notes` is any Markdown. A program's only schedule is named "Default Schedule". The importer splits Indoor Instructional Leagues and Outdoor Quickstart (two timetables each) into Daytime and Evening schedules with the sessions copied to both, and moves a row label's extra words ("Friday (Match Day)") to a Take Note line ("- Friday is match day.") |
| 2026-11-22 | Approved (Terry): Events Delete as built (the 2026-11-21 row). Schedules that run the same sessions keep their own copies; no schema for shared sessions |
| 2026-11-22 | Programs, round 1 (Terry): `SiteProgram.ListName` becomes `ShortName`; a level gains `shortName` ("used when space is limited"), which takes the timetable column's label where it differed from the level's name ("Adv Beginner", "Tourney Group"); a program needs at least one level. Claude's proposal to review: the timetable drops `columns` and keys its cells by level, `rows: [{ days, cells: [{ level, times: [{ start, end }] }] }]`, so Weekly Hours always shows one column per level in the program's order; a level with no times in a schedule is left off that schedule on the public page. The 15 programs with no levels get levels from their old column headings (Indoor Instructional Leagues: USTA Level 2.5+, 3.0+, 3.5+, 4.0+, sorted by rating; Daytime uses 3.5+ and 4.0+); a "Time" heading becomes one level named after the program, and a one-level program's public column reads "Time". Deleting a level removes its times from every schedule on Save, after a confirm naming them |
| 2026-11-22 | Programs, round 2 (Terry): `SiteProgram.RegisterPhone` is dropped (none was set; the key facts use the site's phone); `Active` is edited from the list's row menu as **Enabled**; `Group` is set when a program is added and has no field. Claude's proposal to review: `CostText` is dropped for `PublicPriceCents` (optional), and the Cost line is built: "Per {PriceUnit}: {price}", or "{price}/member, {public}/public" with a public price, "Members free" for $0. The importer reads the public price from today's text; Indoor Senior Doubles' "+tax" moves to its Take Note List |
| 2026-11-22 | Programs built, stage 1: `ProgramFamily` dropped; `SiteProgram` gains `Group`, `Slug` (unique per site among programs not deleted; made from the name when added, never changed after, so the public URL stays), `ShortName` (was `ListName`), `PublicPriceCents`, `IsDeleted`; loses `Variant`, `CostText`, `RegisterPhone`, `MembershipNote`. `Levels` (`key`, `name`, `shortName`, `description`) and `Schedules` (`name`, `takeNote`, `sessions`, `hours: [{ days, cells: [{ levelKey, times }] }]`) are JSON text columns with a JSON comparer, so History records them like any field. A new level's key is made from its name and never changes. `Sort` is per group. `ClubSettings` (`CurrentSeasonSiteId`, null = Auto) is seeded with one row (Claude, building; Terry to review) |
| 2026-11-22 | Approved (Terry): `SiteProgram.RegistrationDate` and `RegistrationText` are dropped (to build): a program's Registration key fact uses its site's Registration Opens; the odd ones (the four Outdoor drop-ins' "check in before each class" notes) move to their Take Note Lists in the importer |
| 2026-11-22 | Approved (Terry): `SiteProgram.MembershipNote` and the `SomeLevels` membership value are dropped; Indoor APD's "Junior membership" becomes "- Junior membership required." in its Take Note List |
| 2026-11-22 | Approved (Terry, RTC-08 review): Programs stage 1 as built (the "Programs built, stage 1" row), with the levels as the Weekly Hours columns (cells keyed by level) and the Cost line built from `PriceCents`, `PublicPriceCents` and `PriceUnit` (`CostText` dropped). **Slug (Terry):** staff set it when adding a program, filled from the Name on leaving it and shown with its public path; Save requires it and confirms "This program's public page will be …; it won't change when the name changes later". It never changes after (replacing "made from the name") |
| 2026-11-22 | Built: `SiteProgram.RegistrationDate` and `RegistrationText` dropped. The importer drops a program's registration date when it matches its site's Registration Opens (all ten did) and flags one that differs; a registration note becomes a Take Note line "- Registration: {note}." (Outdoor Instructional Leagues, Live Ball Games, Cardio-Tennis, TGI Thursday; Claude's wording, Terry to review) |
| 2026-11-22 | Programs built, stage 2 (Claude; Terry to review): a schedule's Save rewrites that schedule in `Schedules` and records the column in History; deleting a schedule (never the last) is a save; reordering schedules isn't recorded in History, as for other rows. `ClubSettings.CurrentSeasonSiteId` is saved as soon as it's picked and isn't recorded in History, like a checklist tick |
| 2026-11-22 | Approved (Terry): Programs stage 2 as built (the "Programs built, stage 2" row). A slug made from a name drops apostrophes first ("Kids' Camp" → `kids-camp`), for program slugs and level keys. A schedule's sessions can't overlap one another; checked only on the schedule's Save, so staff can pass through an overlap while fixing dates. `CourtRate.Description` becomes staff text (markdown with value tokens, pattern 18; to build) |
| 2026-11-23 | Built (Claude; Terry to review): the program editor in steps; no schema change. A program added is saved with `Active` off (Disabled) and one "Default Schedule"; `Active` can't be turned on until the program has a level and a class time |
| 2026-11-23 | Built (Claude; Terry to review): `CourtRate.Description` is staff text, as approved 2026-11-22; no schema change. The rate editor has the Text and Preview editor with Data Values and Formatting panes; a blocking problem refuses Save; it's marked `[Markdown]` for History's text cards, and the use scan lists each rate's description as a "Court Rate" location (a draft reads the draft site's rates from the draft, like program texts). Its length limit went from 2,000 to 10,000, like the other staff texts |
| 2026-11-23 | Approved (Terry): Court Rate Description as staff text, as built (the row above), after a save tested on Outdoor's Court Time |
| 2026-11-23 | Services become built-in Pro Shop price groups (Terry): `Service` is dropped; `PriceGroup` gains `Code` (fixed: `privates`, `parties`, `birthdays`; null for a staff group; a group with a code is built in and can't be deleted) and `Body` (markdown staff text, edited only on built-in groups; brings back RTC-11's `Service.Body`). The admin shows them in a Services section on Pro Shop; the public Services page finds one by its `Code`. Parties and Birthday Parties stay two groups (RTC-10 asks the club whether to merge them). Each service has its own public Razor page (Terry, the same day), finding its group by `Code` |
| 2026-11-23 | Service photos (Terry): `Photo` gains a placement `PriceGroupId` (that group's photos, in `Sort` order), like `EventOccurrenceId`. A service page shows none, one image, or a carousel from two. The importer places the old Birthday Parties image on the `birthdays` group; the old Pro Shop carousel stays unplaced until the public Pro Shop page is built |
| 2026-11-23 | Approved (Terry): Services as built-in Pro Shop groups, as built (the two rows above), after preview checks and a Seasonal Maintenance test (a draft's service photo edits stayed off live until Apply, which carried them and their History). `PriceGroup.Code` is unique per site among groups not deleted. RTC-11's service text entry is removed, since `Body` now holds that copy (the importer seeds it in `PriceGroupSeed`) |
| 2026-11-23 | Approved (Terry), Claude's decisions with the services: each placement is its own `Photo` row (adding a library image to a service makes a new row copying the library caption); Remove sets `Active` false and keeps `PriceGroupId`, so History restores it, and adding the same image again brings that row back; photo add and remove are History cards ("Photo: {file}") on the group and on Pro Shop's history, and reordering isn't recorded, like every list; `Photo` is a brochure draft table, owned through its price group; Pro Shop's checklist line reads "Stringing, string and service prices"; `MediaLibrary` tolerates two `Photo` rows for one file; the LINQPad checks read the service groups by `Code` |
| 2026-11-24 | Pros (Terry, reviewing the Pros page): one **Bio** per pro; `Highlights` is dropped, since for most pros it repeats the Bio's Teaching Experience section, which the public Pros page can show (the three cards that differ are on RTC-09). Bio sections start with `#`: staff never type `###` (RTC-05 pattern 18), and the importer writes `#`. The fact lines become fields: `Birthplace`, `Resides`, `Education`, plus `StartYear` ("At RTC Since", a year, blank until staff fill it); any other fact line (Dang Lee's "Playing Experience: More than 10 Years") becomes a Bio section. The admin list shows At RTC Since and Resides |
| 2026-11-24 | Idea (Terry), for the Pros public prototype: the pro page could split the Bio into its `#` sections for a fresh layout, rather than staff editing a fixed text box per section; at worst it renders the Bio as one block |
| 2026-11-24 | Approved (Terry): Pros (`/admin/club/pros`), as built with the 2026-11-24 changes above, and Claude's decisions with it: `Pro` gains `IsDeleted` (Delete and Restore, like every list); the slug is unique among every pro, deleted ones too (unfiltered index), so an old `/pros/{slug}` link never shows someone else; a new pro starts disabled; the URL fill is the shared `Scripts/admin/slug-field.ts` (RTC-05 pattern 25); the editor route is `/pros/pro/{id}`. Korni Staniszewska's Resides (Rochester, MN) is a fact Terry supplied, added by the importer (`ProImport.addedFacts`) |
| 2026-11-24 | **Media plan (Terry, grilling session; RTC-03 Media plan).** A `MediaFile` table replaces "No `Media` table" (2026-11-16): folders, one caption per image and event-owned images belong to the file, not to where it's shown. `MediaFolder` holds the fixed folders (Indoor, Outdoor, Pros, Pro Shop, Miscellaneous), seeded and changed only by Terry in the database; no staff folders (RTC-11). Files mirror the folders on disk (`media/{folder}/`, `media/events/{occurrence id}/`, `media/documents/`), replacing `media/{yyyy}/`; a folder move moves the files and updates the row |
| 2026-11-24 | Image fields become foreign keys to `MediaFile` (links are foreign keys): `Site.PhotoPath` → `PhotoId`, `Pro.PhotoPath` → `PhotoId`, `Update.ImagePath` → `ImageId`, `EventOccurrence.ImagePath` → `ImageId` (Terry) |
| 2026-11-24 | `Photo` becomes an entry in an explicit, ordered photo list: `MediaFileId`, `List` (`Home`, `Hero`, `SitePage`, `Shop`, `Service`), `SiteId`, `PriceGroupId`, `Sort`, `Active`. Dropped: `FilePath`, `ThumbPath`, `Caption` and `TakenOn` (on `MediaFile`), `ShowOnHome`, `HeroSiteId` (now `List`), `EventOccurrenceId` (an occurrence's gallery is the images it owns, its own uploads only). New: a site's `Shop` list for its Pro Shop page. Lists are managed on their owning pages: Home Page (club), Site Details (Hero, Site Page), Pro Shop (Shop, services) (Terry) |
| 2026-11-24 | `Document` stays its own table, PDFs only, gaining `Bytes` and `IsDeleted`. `FileName` is set when added (filled from the upload) and never changes; Replace writes the new file beside the old (`-2`) and keeps the URL, so History can restore the old file (Terry) |
| 2026-11-24 | Deleting an image is soft; it's refused while a field uses it (`Site.PhotoId`, `Pro.PhotoId`, `Update.ImageId`, `EventOccurrence.ImageId`), and its photo-list entries are set inactive with it (Terry) |
| 2026-11-24 | Import (Terry): folders from the map in RTC-03 Media plan; Gallery.HomeImage2, 4, 5, 6, 7 and Gallery.IndoorImage1 aren't imported (7 and IndoorImage1 repeat Facility.Outdoor and HomeImage1); Update.Summer.League is imported into Outdoor. Lists seeded: Home = Facility.Outdoor, HomeImage3, HomeImage1, Facility.Indoor; Indoor page = HomeImage1, IndoorImage2, HomeImage3; Outdoor page = Facility.Outdoor, Update.Summer.League; Indoor Shop = ProShopImage1–3; Birthday Parties = Birthday-Parties. Replaces the 2026-11-16 "Pro Shop carousel stays unplaced" rows |
| 2026-11-24 | Claude's decisions (Terry to review): `MediaFile` is never a brochure draft table: an upload during Seasonal Maintenance Mode writes the file and its row to live and copies the row, same id, into each open draft, so a draft's `Photo` rows can point at it; `Photo` stays a draft table, owned through its site or price group. `MediaFile.Sort` orders only an occurrence's gallery. Facility.Indoor's place in the seeded home carousel is last. The upload limit of 30 files is per drop |
| 2026-11-24 | Claude's decisions building media step 1, schema and import (Terry to review, RTC-08): two check constraints, `MediaFile` in a folder or an occurrence never both, and `Photo`'s owner matching its `List` (Hero, SitePage and Shop have `SiteId` only, Service `PriceGroupId` only, Home neither); `MediaFile.Bytes` and `Document.Bytes` are `long`; imported images get `UploadedBy` "Import", `UploadedAt` from the old file's date (so the picker's newest-first order is meaningful) and `TakenOn` from their EXIF date when they have one (added with step 2); every imported image gets a 600px thumb, the site and pro photos included; a pro's headshot is captioned with the pro's name, the carousel images with their first slide's caption, the rest none; the importer runs `ProImport`, then `MediaImport` (renamed from `PhotoImport`), then `UpdateImport`, so the What's New mock image links by id. The upload-into-drafts copy is built with uploads (step 2) |
| 2026-11-24 | Claude's decisions building media step 2, uploads and the Media section (Terry to review, RTC-08): an upload isn't a History card (the image's page shows who uploaded it and when); edits, folder moves and deletes are. Every `MediaFile` change (upload, edit, move, delete, Restore) is copied into open drafts, and a deleted image's list entries there go inactive too. A stored name keeps letters, numbers, `.`, `-` and `_` (spaces become `-`), with the extension from the content (`.jpeg` kept when the upload had it). Restoring a folder move moves the files back, refused when another file now has that name. A delete's photo-list removals are History cards titled for the list's page (Details, Pro Shop, Home Page) |
| 2026-11-24 | Claude's decisions building media step 4, the image picker (Terry to review, RTC-08): the list comes from the Media page's `Pick` handler each time the picker opens (up to 100 newest under the filter, with "Only the newest are listed. Search to find others." when there are more), and Upload New posts to its `PickUpload` handler, replacing each page's `OnGetImagesAsync` and the picker's `data-picker-more`; search runs on the server after a 300ms pause or on Enter, and clears each time the picker opens while the filter stays; the field clears with a **None** row first (as optional pickers do), then the picked image with the dot, a divider and the list (the service list's add row has no None); the filter is a small browser select inside the panel, as the prototype has it, not a picker; each row's second line is the caption, or the folder or event when it has none; the Events part of the filter lists only occurrences that own images, "{event} · {year}", newest first, and a filter with no images falls back to All Images, so an occurrence's Thumbnail opens on All Images until step 7's gallery has its photos; the popover shows the whole picture 12rem wide (up to 16rem tall) under the file name, not cropped to 3:2 as the prototype did, so pro headshots keep their heads; the occurrence's Thumbnail is on its own row, half width from `md` (Entry Form waits for step 6); the upload dialog has a one-image drop box ("Add an Image"), Caption (300 characters, as the image page allows), "Filed in {folder}." and **Upload and Pick** (**Upload and Add** on the service list, which adds the image at once), can't be closed mid-upload, and shows a refusal under the drop box; the service list's **Add Photo** and Clear became **Add Selected** (plus icon); the Media grid's search also matches event titles; the Pro photo's empty text is "Choose an image" like the others |
| 2026-11-24 | Claude's decisions building media step 5, photo lists (Terry to review, RTC-08): one helper, `Pages/Admin/PhotoLists.cs`, and one partial, `Shared/_PhotoList.cshtml`; each page keeps its own AddPhoto, RemovePhoto and SortPhotos handlers, which pass the list in the query (`?list=Hero`), so a page with two lists (Site Details) checks it; the heading keeps the page's other section headings (bottom border) with the muted description under it; the headings are **At the Club Carousel**, **Hero Photos**, **Site Page Photos**, **Shop Photos** and the services' **Photos**, each description saying what the list feeds (Hero: "The home page's background photo while the {Site} is in season, picked at random on each visit. With one photo here, it always shows."); the Remove confirm reads "{file} will no longer show {where}" (in the home page's At the Club carousel, as the {Site}'s hero photo, on the {Site} page, on the {Site} Pro Shop page, on the {service} page); messages say "Added {file} to Hero Photos." ("the At the Club carousel", "the {service} photos"); the refusal is "Choose an image from the media library that this list doesn't show yet."; after Add or Remove the page reloads at the top with its message, as the service list did; History cards are titled "Hero Photo: {file}", "Site Page Photo: {file}" and "Shop Photo: {file}" so a page's cards say which list, the Home and service lists keep "Photo: {file}", and Media's delete names them the same way (`MediaDelete.ListPageTitle` moved to `PhotoLists.PageTitle`); a site section's History lists only the `Photo` cards titled for it (Details or Pro Shop), and Site Details lists `Photo` among its child tables; Home Page is the first club section (before What's New), with Font Awesome's solid house icon and "N carousel photos" on the club dashboard; its History is the club's `Photo` cards; Shop Photos sits last on Pro Shop, after Services, and shows on Outdoor too; the Hero and Site Page lists sit under the details form, outside its Save; `ImagePicker` gains an optional element id, since two pickers on one page post the same name |
| 2026-11-24 | Claude's decisions building media step 6, Documents (Terry to review, RTC-08): the list is Media's Documents view (`/admin/club/media?show=documents`, the last Show entry, titled Media as the prototype has it), a document's page `/admin/club/media/documents/{id}` and Add Document its own page, `/admin/club/media/documents/add`, which opens the document's page after Save; a File Name keeps letters, numbers, `-` and `_` (spaces become `_`) and always ends in `.pdf` (added when left off), up to 100 characters, unique in any letter case among every document, deleted ones too, and `/documents/{FileName}` matches it in any case; the field is labelled **File Name** with a `/documents/` prefix (the prototype's URL label), and Save confirms `Save This Document's URL?`; Title and File Name fill from the PDF's name until staff change them; a PDF is checked by content (`%PDF-` in its first 1 KB), 15 MB; a file isn't kept when the form has other issues, so the error list asks for it again; the route sends `Cache-Control: public, no-cache` with an ETag and Last-Modified, a 404 for a deleted or unknown document; a document's page saves Title and an updated PDF together, as one History card (Title, File, Size), and Save returns to the list; adding a document is a History card (as adding a pro is, unlike an image upload), so Last Updated shows it; imported documents have no Last Updated until saved; Delete is refused while a live brochure, an occurrence's entry form (deleted occurrences and events don't count) or a brochure picked only in an open Seasonal Maintenance draft uses it, so Apply can't link a deleted document; the refusal tooltip reads `Used as {use}. Pick another document there first.`; Used On reads `{Site} · Brochure` and `{event} · {year} · Entry Form`, Kind Brochure or Entry Form; Brochure's button is **Update File** (Update Form reads oddly for a brochure), and Brochure moves to its own row, its picker half width from `md` like Entry Form, keeping its place after Tag Line; the update dialog's title is the button's (Update Form or Update File) and its button **Update File**; after Update Form or Upload New a short line under the field says what changed (the replace is saved at once, not by the page's Save); Upload New's dialog has Title and File Name and **Upload and Pick**; documents are never drafted: an add, update, delete or Restore is copied into open drafts with the same id (an upsert), so a draft's Brochure can use a new upload, and Update File on a site in Seasonal Maintenance Mode changes the live file at once; the club dashboard's Media line adds `N documents`; History shows a document's size in KB/MB, labelled Size |
| 2026-11-24 | Claude's decisions building media step 7, the occurrence gallery (Terry to review, RTC-08): the route is `/admin/club/events/event/{eventId}/occurrences/{id}/gallery` for a one-time event's single occurrence too; the page bar title is "{event}: 2026, Jun 19 – Jun 21" ("2026, Aug 15" for a one-day event, an event link before the colon) through a new `PageHeading` the layout uses when the crumbs don't make the title, with crumbs Events › {event} › {year} › Gallery (a one-time event has no year crumb, its occurrence being edited on the event's page) and the tab title "Gallery · {event} · {year}"; **Gallery (N)** is an outline button (as the prototype), on a recurring occurrence's editor and a saved one-time event's, counting the images not deleted; the gallery has View History (as the prototype), listing its images' cards (edits, deletes, restores) under the same crumbs; the order is `MediaFile.Sort`, then id; an upload goes last (one more than the gallery's highest `Sort`, deleted images included) and its card is added at the end of the grid; 48 a page as on folders, and a drag saves that page's order within the whole gallery, a stale list reloading with the usual message; a drag or Alt+←/→ is saved at once in order (quick moves are queued so an earlier order can't land last), copied into open drafts with the row, and isn't a History card; dragging is off while a search is applied ("Clear the search to drag" replaces "Drag to order") and in batch mode; the grip sits in the card's top-left corner, white, since the prototype's top-right corner is where the New chip goes, and batch mode's select circle takes that corner; gallery cards never show Not Used (the gallery shows them), as the prototype; the card's Delete keeps "Delete This Image?" while the batch reads Photos; the muted line under the title is the prototype's ("This occurrence's own photos, shown on its event page in this order. They're also in the image picker under the event."), the drop box "Add Photos to the Gallery", search "Search the Gallery", and the batch dialog names "{event} · {year}"; files go to `media/events/{occurrence id}/` with `thumbs/`, through the same upload rules (`MediaUploads.SaveImageAsync` for an occurrence); an event image's page, its Cancel and Save, and its History crumbs go to the gallery, or to Media's Events view once the occurrence or event is deleted; Media's Events note reads "managed on its Gallery page"; grids now get their card's Delete URL from the page (`MediaCard.DeleteUrl`), and a grid's Delete Images…/Delete Photos… link turns on after its first upload into an empty grid (it stayed disabled until a reload, folders too); the grid drag is its own script, `Scripts/admin/card-sort.ts` (`data-card-sort`), modelled on `row-sort.ts` |
| 2026-11-24 | Claude's decisions building media step 8, Add From Camera (Terry to review, RTC-08): the page is open to Admin and Content, like every `/admin` page (Terry, 2026-11-24, adding the Content role; RTC-03 "Who signs in"); its title is **Add a Club Photo** in the page bar with crumbs Media › Add a Club Photo, and the prototype's in-page "Add Club Photos" heading is left off (pages have no heading under the bars); the photo shows whole (contained in the 4:3 box on the light blue) rather than cropped as the prototype's placeholders were, so a portrait phone photo can be checked before publishing; **Goes To** is the admin picker (Admin rules), at the large size to match the caption box, not the prototype's browser select: an occurrence reads "{event} · {year}" with its dates as the second line, today's with a green **Today** chip; it lists occurrences not deleted that started by today and ended within the last 60 days, today's first, then newest first (several today: each has the chip, the newest is the default), then the folders in their order; with no event today Miscellaneous is first and the default, then the recent events, then the other folders, as the prototype; the note under it is the prototype's, set by whether an event is on today; Take a Photo opens the camera (`accept="image/*" capture="environment"`), Choose and "or choose from your photos" take several JPEG, PNG or WebP (by type, so a phone's photo picker opens and iPhones send JPEG); the set is checked as the drop box checks (file type by extension with the HEIC message, 15 MB, through `fileProblem` now shared from `file-drop.ts`), up to 30 a set ("Only 30 photos can be published at once."), refusals shown under the photo area; a caption is up to 300 characters, as the image page allows, and Enter in it does nothing; **Publish** sends one photo at a time to the page's own `Upload` handler (`to`: a folder's code or `occ:{id}`), which saves it through `MediaUploads` (a gallery's photos go last in its order; no History card, as every upload); while publishing the set moves to each photo, the button reads "Publishing 2 of 5…" with a spinner and every control is disabled; a refused photo stays in the set with its reason under it and a red dot, and a red alert says "Published 2 photos to {place}. 1 photo wasn't published; the reason shows under it. Drop it with the X, or Publish again."; with none refused the done state reads "**Published 3 photos.** Added to the {event} · {year} gallery." (or "to Miscellaneous."), the place linked to the gallery or the folder's grid, then **Add More Photos**, which keeps Goes To, and the prototype's **Go to Media** link; a set not yet published asks before leaving (the leave dialog), captions and Goes To alone don't; **Add From Camera** sits in Media's page bar on the folder views only (not Events or Documents), as the prototype; the icons are `admin-i-camera` and `admin-i-chevron-bold` |
| 2026-11-24 | Staff roles (Terry): each staff entry has a `Roles` array (was one `Role`), naming what each allows: `Admin` (everything), `Content` (every admin page and media uploads, not reservations), `Bookings` (bookings; was `Staff`). One role claim per entry; the `/admin` folder needs the `Content` policy (Admin or Content); the `Admin` policy stays for admin-only pages later; a `Bookings` policy comes with the reservation pages. A `BookingAdmin` entry may follow (RTC-11) |
| 2026-11-24 | Terry's media review (RTC-08): steps 1 to 8 approved, the prototype's unasked choices confirmed (RTC-03), the patterns recorded in RTC-05 (12, 24 rewritten; 26 to 29 new). From his notes: Upload New's dialog has a **Folder** picker, the page's folder by default; the Entry Form and Brochure pickers list the picked document first with the dot (`data-picker-picked-first`); the image picker's Folder/Event filter became the admin picker, whose `<optgroup>`s now show as headers (Terry to look before it stays, RTC-08). Still open: whether `MediaFile` should be drafted (RTC-08) |
| 2026-11-24 | Terry's answers to the media review's follow-ups: `MediaFile` stays undrafted, as built (drafting it would need an owner per site, file changes held until Apply and a draft view of Media, for little gain); the image picker's Folder/Event filter keeps the admin picker with group headers; a feature folder's non-page classes move into `Models/` and `Services/` with namespaces unchanged (RTC-05 pattern 16); the History card fix (each page shows only its own photo lists' cards) looked right |
| 2026-11-25 | Court availability v2 approved as the Phase 4 design (Terry; RTC-04): `HideNames` leaves `Booking` and `BookingSeries`, since each member's `DisplayMyName` decides whether the public sees their name and guests' names never show; `Member` gains `Email`, `NoCharge` (defaults that player's rate) and `DisplayMyName`; `BookingPlayer.MemberId` links a picked member (null for a guest); no stored booking count, "busiest first" is a query over each member's non-cancelled bookings in a recent window; a PCT booking's `GroupName` is public and starts as "PCT"; the player rate picker never offers the PCT rate, filtered by the built-in rate's kind, not its name |
| 2026-11-25 | Hero Photos are seeded (Terry): the importer puts `Gallery.HomeImage1.jpg` on Indoor's `Hero` list and `Facility.Outdoor.png` on Outdoor's, replacing "Hero lists start empty" |
| 2026-11-25 | `SiteProgram.Membership` is required (Terry): Required or NotRequired only, NotRequired by default for a new program and for every imported program whose text doesn't say (all but the two Advanced Player Development programs). The editor's Membership picker drops "Not Shown"; the program page always shows Membership |
| 2026-11-25 | Special days (Terry): an `hours` row may carry a `label` ("Saturday Afternoon Live"), making it a special day with exactly one day, kept after the weekly rows; Weekly Hours saves rows in day order (weekly rows by first day, then special days by day and label). The importer brings in Indoor APD's Saturday Afternoon Live row and Indoor JD's Advanced Saturday Match Play once Terry approves the draft wording (RTC-08) |
| 2026-11-25 | Sunday Is Family Day's Description is seeded from the old Indoor page's two lines ("If you're in a club program, your family members can play with you on Sundays at the member rate. Rackets and hoppers of balls are free."), so the site page shows it; staff edit it in Booking Details (Claude; approved by Terry 2026-11-25) |
| 2026-11-26 | A shop group's `Body` is a note under its items (Terry): Pro Shop admin edits it behind "+ Add Note Under Items" on a shop group; the importer moves the stringing policy line that isn't a price ("Stringing with two different strings…") into the Strings group's Body instead of a text-only row, imports Strings in alphabetical order, and seeds the Parties group's photos (`Gallery.IndoorImage2.jpg`, `Gallery.HomeImage1.jpg`) |
| 2026-11-25 | `Member` comes with Phase 4 (Terry; RTC-04): the importer seeds it on every import from the v2 prototype's made-up members JSON; if the club doesn't keep its list here, Terry deletes the rows before go-live and the Players picker takes typed names |
| 2026-11-25 | Price unit "Time" becomes "Visit" (Terry): the importer turns a parsed "per time" into `PriceUnit = "Visit"`, so the drop-ins read "$18 /visit" and "Per Visit: $18/member, $28/public" |
| 2026-11-26 | `EventOccurrence.ClosingSummary` (Terry): optional staff markdown written after the event (pattern 18, with Preview), shown only once its last day has passed: on the Events page (a tile's three lines, a Last Year album in full), on the event page in place of the text, and on an earlier year's page (`/events/{slug}/{year}`) and its Previous Years box (four lines). Built with the Events page |
| 2026-11-26 | `Event.Slug` (Terry, approved with the Events prototype): pattern 25, an event's page at `/events/{slug}` and each earlier year's at `/events/{slug}/{year}`; the URL field shows only when adding, and the importer seeds it from the approved title |
| 2026-11-26 | Events from the club's Facebook (Terry): the importer seeds them from `EventImport`'s own list (`fromFacebook`), with no source row, each listed under **Moved** as "(Terry, 2026-11-26)" and on RTC-09: Halloween Tennis Party (Nov 1, 2025 and Oct 30, 2026, both with Closing Summaries), Turkey Tennis (Nov 23, 2026, the 25th annual), Holiday Cup Tennis (Dec 26–27, 2026) and Ladies Night Out (Mar 20, 2027), all recurring at Indoor. Holiday Cup and Ladies Night Out are set as coming up from last season's flyers; times go in the text, since an occurrence has no time |
| 2026-11-27 | Events from Facebook approved (Terry), with the Halloween ghost kept on its sentence's line (a no-break space). Event photos (Terry): `EventPhotoImport`, after a first save, fills occurrence galleries from `Import:EventPhotosPath`; a file's name prefix gives its event, the main folder a set year per event, a year folder that year. Earlier dates added for photos: Holiday Cup Tennis Dec 26–27, 2025 and Ladies Night Out Mar 21, 2026 (from last season's flyers), Junior Ice Cream Tournament Jul 26–27, 2025 (with its winners as the Closing Summary). Each photo is added twice until the club presentation (`DoubleForPresentation`) |
| 2026-11-27 | `EventPhotoImport` approved as built (Terry): all 27 photos placed, each twice until the club presentation (turned off after it, RTC-10); no Thumbnails, so each date leads with its gallery's first photo. `.vscode\RTC Event Photos` isn't git-ignored and is committed with the repo |
| 2026-11-27 | Event times (Terry): `EventOccurrence` gains a start and end time, shown in the date flag and the event band, so times leave the text ("6 to 8 PM"). Not built yet (RTC-08) |
| 2026-11-27 | What's New images (Terry): `Update.ImageId` is replaced by the update's own photo list (`Photo.List = Update`, `Photo.UpdateId`; `CK_Photo_ListOwner` extended), so an update or event promotion can have several images; and `Update.ImageIsFlyer` (Image Shown As: Thumbnail or Flyer). The importer seeds the mock card image as the update's one list entry. Text stays optional (Terry). Built for review (RTC-08) |
| 2026-11-27 | Media (Terry): two more fixed folders, **Flyers** (`flyers`) and **Shout-Outs** (`shout-outs`), seeded by the importer before Miscellaneous. **Replace Image** on an image's page writes the new picture under a free name in the same folder and points the row at it (`FileName`, `FilePath`, `ThumbPath`, size, `UploadedAt`/`UploadedBy`, and `TakenOn` from the picture unless typed on that save); the old files stay, so History's Restore only points the row back when its old file is still there and no other image has it, else moves the files back as for a folder move. Built for review (RTC-08) |
| 2026-11-27 | `Update.ImageIsFlyer` becomes `Update.ImageShownAs` (Terry): `Thumbnail`, `Flyer` or `FlyerLink` (**Flyer (navigate on click)**, event promotions only), stored as text. A FlyerLink card's image opens the event's page instead of the photo viewer, and gets no "View event details." line |
| 2026-11-27 | `Update.ImageFocus` (Terry, "Offset top"): where a Thumbnail's 3:2 crop sits on its first image, in percent from the top (default 50); the editors' **Thumbnail Crop** picker offers Top, Upper, Middle, Lower, Bottom (0, 25, 50, 75, 100) and the card sets `object-position`. Added to Terry's database with `ALTER TABLE` (backed up first) so his updates were kept; the next import creates it |
| 2026-11-27 | `Update.FlyerShowPercent` (Terry, Show More flyers): how much of a Flyer shows before it fades, 10 to 100 (100 whole); null takes its row's shortest cut, else 1.75 Thumbnail heights (RTC-03 What's New). Added to Terry's database with `ALTER TABLE` after a backup, keeping his updates |
| 2026-11-27 | What's New items Terry entered on the site are kept by the importer (Terry): `WhatsNewImport`, after `UpdateImport`, adds **Ladies Night Out** (a promotion of its Mar 20, 2027 date, Flyer (navigate on click), Flyer Show % 70, `LadiesNightOut-2026.jpg` in Flyers) and **Fall Shout Out!** (Thumbnail, crop Upper, its text with the Show More line, banner with the Facebook link, `FallShoutOut-01.jpg` and `-02.jpg` in Shout-Outs, captioned Daniel McKie and Theo Li), both shown Nov 27 to their end dates, then puts every update in the order Terry dragged them. Images come from `Import:WhatsNewPhotosPath` (`.vscode\WhatsNewPhotos`, committed with the repo like the event photos) |
| 2026-11-28 | Terry's review (RTC-08): What's New images and flyers (`Photo.List = Update`, `Update.ImageShownAs`, `ImageFocus`, `FlyerShowPercent`), the Flyers and Shout-Outs folders with Replace Image, and `WhatsNewImport` approved as built. Terry keeps adding What's New items on the site and says when he's done; `WhatsNewImport` then takes in the new ones |
| 2026-11-28 | Typed players become guest members (Terry, Phase 4): a name typed in the booking dialog's Players picker that matches no member is added to `Member` with `IsGuest` set when the booking saves (first and last name both required, saved in Title Case, split at the last space), so it's found by name next time (G chip) and the Fees report has a row for it. `BookingPlayer.IsMember` stays as it is (Terry). `BookingPlayer.GuestFeeWaived` (new): a guest's $10 guest fee waived on that booking only, from the rate menu's **Guest Fee** switch; never changes the `Member` row. A guest's name never shows publicly. With every player a `Member` row, "no rows means typed names" (RTC-04) no longer applies |
| 2026-11-28 | Event times (Terry): built after Phase 4 |
| 2026-11-28 | `BookingPlayer.PaidBy` (Terry, the sheets' CASH or CHARGE): null (not paid), `Cash` or `Credit`, set from the player's payment button in the booking dialog (RTC-04) |
| 2026-11-28 | Sample bookings (Terry, "need mock data to show how things would flow"): with `MockBookings.cs` gone, the importer turns the mock week into real `Booking` rows for the next 14 days, players from the seeded made-up members only, behind an `Import:SampleBookings` switch that's off for the production import |
| 2026-11-28 | RTC-15 step 1 approved as built (Terry): `Member`, `Booking`, `BookingSeries`, `BookingSegment`, `BookingPlayer` as the diagram has them, plus `Booking.Notes` (Desk Notes), `CreatedBy`/`CreatedAt`, `UpdatedBy`/`UpdatedAt`, `MovedInsideBy`/`MovedInsideAt` and `BookingSeries.Notes`, `CreatedBy`/`CreatedAt` from RTC-04's Data table. `Member` leaves out RTC-04's membership type, `HasDaytimePackage` and notes. The (court, slot) backstop is **`BookingSlot`**: one row per court per half hour (`Slot` = half hours after midnight), unique on `CourtId`, `Date`, `Slot`, written with each segment and deleted when the booking stops holding the court (cancel, Move Inside). `Booking.Type` is text (`Reservation`, `Pct`, `Program`, `PrivateLesson`, `Closed`; a Closed court's public reason comes with step 6), like every enum here. `BookingSeries.Weekdays` reuses `RateDays`, stored as text. `BookingPlayer.MemberId` is required; deleting a member or rate a player points at is refused |
| 2026-11-28 | Made-up members are sample data (Terry): `Import:SampleBookings` becomes **`Import:SampleData`**, seeding the v2 prototype's members (`Import:MembersPath`) and their bookings; the production import seeds no members. The club's real list comes from a CSV Terry provides, through a one-time import Claude writes before go-live (RTC-15). Replaces "the importer seeds it on every import" (2026-11-25) |
| 2026-11-29 | `Booking.Reason` (RTC-15 step 6, approved by Terry): text, a Closed booking's reason, required when saving a Closed booking (100 characters at most), shown to the public and staff under "Closed". Null on every other type |
| 2026-11-29 | The club's Staff sheet in the importer (Terry): `ProImport` applies the sheet's wording to John Kauss (Interlachen Country Club; Wooddale Tennis Club, White Bear Lifetime Fitness; four year All-American at Gustavus Adolphus), Jeff Butorac (letter winner and four-time All-Conference for John Marshall; Education adds a Masters in Kinesiology and Coaching) and Josh Heiden (Division III All-American), adds bullets to Tim (USPTA Professional; still competes), Josh (USPTA Certified Professional and three former coaching posts), Jeff (author of *Inner Rival*) and Korni (career-high rankings #6 singles, #3 doubles, Division II), sets Tim's Role (Director of Rochester Tennis Connection) and Start Years (Jeff 2002, Dang 2023), and adds **Ani Bulbulian** (since 2021) and **Ivana Nemet**, with no photo, from drafts Terry approved. Terry reviews the Bios' markdown in admin |
| 2026-11-30 | Event flyers (Terry moved them): `Import:FlyersPath` (`.vscode/Flyers`) holds the event flyers (Ladies Night Out, Ice Cream, July Fourth, Halloween 2025 and 2026); `WhatsNewImport` reads Ladies Night Out's flyer from there, the other What's New images stay in `Import:WhatsNewPhotosPath` |
| 2026-11-30 | Stock pro photos (Terry): `Import:ProPhotosPath` (`.vscode/ProPhotos`) holds `silhouette-female.webp` and `silhouette-male.webp`; `MediaImport` adds both to the Pros media folder, captioned "Stock pro photo", and sets `Pro.PhotoId` from `ProImport`'s Staff sheet pros (Ani Bulbulian and Ivana Nemet get the female one). The importer reads no file from Downloads |
| 2026-11-30 | Terry's What's New items in the importer: `WhatsNewImport` adds Legend Alert! (Shout-Outs image, Dec 30), ADP Drop Ins (Flyer, no end) and State Champs!!!! (four Shout-Outs images, Featured, Dec 20) as entered on the site, with images from `.vscode/WhatsNewPhotos`; `Added` gains `Featured`. Its order list is the site's: ADP Drop Ins, State Champs!!!!, Ladies Night Out, Fall Shout Out!, Court Reservations, Legend Alert!, Free Adult Beginner/Advanced Beginner Lessons, then the expired ones |
| 2026-11-30 | Pros kept as they are (Terry): Korni's Bio keeps "ranked top 3 in Poland for Singles and Doubles" (not the Staff sheet's "top 5 junior players"), and Erich Grabowski stays active though he isn't on the sheet. The Staff sheet's importer rules and the stock photos are approved |
| 2026-11-30 | Event themes (Terry, 2026-11-30): `Event.Theme` (`EventTheme`: None, IceCream, FourthOfJuly, Halloween, LadiesNightOut), stored as text, set on the event editor and carried to every date. The importer sets it for Junior Ice Cream Tournament (IceCream), July 4th Family Tennis Extravaganza (FourthOfJuly), Halloween Tennis Party (Halloween) and Ladies Night Out (LadiesNightOut); every other event is None. No migration: the importer recreates the database |
| 2026-11-30 | Event themes approved as built (Terry): look and Claude's calls recorded in RTC-01 Events, "Event themes". Found while testing, not yet fixed: saving a recurring event from its own editor fails with "The First Day field is required" and "The Last Day field is required" (also on HEAD before themes); listed in RTC-08 |
| 2026-11-30 | PCT groups (Terry, RTC-15 step 9a): a PCT group table per site with its members from `Member`; `Booking` and `BookingSeries` pick a group (null is No Group) in place of the typed `GroupName`. The public label is the group's Name when Display Name in Bookings is on, otherwise "PCT" |
| 2026-11-30 | As built (Claude): `PctGroup` (site, `Name` unique among a site's groups not deleted, `DisplayName`, `MemberIds` as a JSON list like `SiteProgram.Levels`, `IsDeleted`); `Booking.PctGroupId` and `BookingSeries.PctGroupId` (nullable, restrict). The importer seeds three Indoor groups and one Outdoor group of four sample members each, and the sample PCT bookings use them (one Saturday booking has No Group). Approved by Terry 2026-11-30 |
| 2026-11-30 | Memberships (Terry, built with RTC-15 step 15): one club-wide `Member` list; a `Membership` row per member per site (member, site, `MembershipDueId`, nullable `PrimaryMemberId`; unique (member, site)), rows rather than Indoor/Outdoor columns on `Member`, with a simple edit screen. `MembershipDue` gains `CoversHousehold`, on for Indoor Couple, Family and Senior Couple and Outdoor Family. A booking's player is a member only with a membership at the booking's site |
| 2026-11-30 | Photo focus (Terry, RTC-03 Media plan): `MediaFile.Focus` (nullable int, percent from the top) replaces `Update.ImageFocus`, which is dropped. `WhatsNewImport`'s `Image` gains `Focus` (Fall Shout Out's first photo, 25). Re-imported at Terry's request (2026-11-30); the import sets Fall Shout Out's first photo to 25. Approved as built (Terry, 2026-11-30) |
| 2026-11-30 | Recurring event save fixed (Claude): a recurring event's form posts no `Occurrence.*` fields, so ASP.NET bound `Occurrence` at the empty prefix and its Required errors landed under `FirstDate`/`LastDate`, which the page's `Occurrence.` removal missed. `ItemModel.Occurrence` is now `[BindProperty( Name = "Occurrence" )]`. No schema change. Approved (Terry, 2026-11-30) |
| 2026-11-30 | Sample series (Terry): with `Import:SampleData` on, the sample Class / Program and PCT bookings come in as weekly series, one `BookingSeries` per template and weekday (from the first sample date to the last, e.g. Monday's Senior Doubles on Nov 30 and Dec 7); reservations and private lessons stay single bookings. Sample bookings only: production imports no bookings. Re-imported 2026-11-30: 53 series |
| 2026-11-30 | Program levels and Court Display (Terry, RTC-04): `Booking` and `BookingSeries` gain `ProgramSchedule` and `ProgramLevel` (text, as picked; null for a program alone or a typed name) beside `ProgramName`, and `CourtDisplay` (a Class / Program's public line, 100 characters). No migration: re-imported 2026-11-30 |
| 2026-11-30 | Bookings link to their class (Terry): `Booking` and `BookingSeries` gain `SiteProgramId` and `EventId` (nullable foreign keys, restrict) and `ProgramLevelKey` and `ProgramScheduleKey` (the level's and schedule's keys inside the program's JSON). `ProgramName`, `ProgramSchedule` and `ProgramLevel` stay as the names saved, shown for a typed name and when a linked level or schedule was since deleted; screens show a linked program's current names. `SiteProgram` gains `NextKey`, and level and schedule keys become "L1", "S5" (see `Levels` and `Schedules` JSON above); the importer numbers them in order. The sample classes link to a program of the same name at their site (USTA League and Saturday Afternoon Live stay typed). Re-imported 2026-11-30. Approved (Terry, 2026-11-30) |
| 2026-11-30 | Sample Court Display (Claude, for the Court display): with `Import:SampleData` on, each sample Quickstart class gets a Court Display line splitting its hour between its two levels ("QS1 4:00-4:30, QS2 4:30-5:00"). No schema change |
| 2026-11-30 | Site hours admin (RTC-15 step 12, Claude): `SiteException` gains `IsCloseNow` (made by Close Now; Reopen deletes it) and `IsDeleted` (soft delete, pattern 15; `SiteHours`, This Week and the banner skip deleted rows). `SiteSeason.Note` now shows on the site page's hours table. RTC-04's "created by and when" columns aren't added: History records who and when. No migration: re-imported 2026-11-30. For Terry's review |
| 2026-12-01 | Schedule exceptions (Terry): `SiteException.ShowBanner` and `BannerText` are dropped; every exception shows in the Home page's schedule alert from 7 days before its first day. No migration: re-imported 2026-12-01. Also (Terry, 2026-12-01): no en or em dashes in code, so seeded text uses hyphens ("Sept-May", "8am-4pm") |
| 2026-12-01 | RTC-15 step 12 approved as built (Terry): `SiteException.IsCloseNow` and `IsDeleted` kept, `ShowBanner` and `BannerText` dropped. `SeasonHours` stays a table for now; storing weekly hours as JSON on `SiteSeason` (so History shows them) is listed before release (RTC-08) |
| 2026-12-01 | Event times built (moved ahead of the rest of Phase 4, Terry): `EventOccurrence.StartTime` and `EndTime` (nullable `TimeOnly`, the same each day; an end needs a start and comes after it, so no event runs past midnight). The importer sets them for the Facebook dates (Halloween 2025 6:30-8:30pm and 2026 7:00-10:00pm, Turkey Tennis 4:00-6:00pm, both Ladies Night Outs 6:00-9:00pm) and takes the times out of their text; Holiday Cup has none (its four draws keep their times in the text). No migration: re-imported 2026-12-01. Approved as built (Terry, 2026-12-01) |
| 2026-12-01 | Members and Guest Audit built (RTC-15 steps 15 and early 14; approved 2026-12-02): `Membership` per member/site with restrictive foreign keys, `MembershipDue.CoversHousehold`, `Member.MergedIntoMemberId`, and `BookingPlayer.GuestFeeCents` (before waiver, preserved on edits). Merge keeps historical booking values and hides the source guest. Member history uses readable before/after snapshots with no Restore. Draft apply and due history restore protect live households. Importer mock non-guests get both site memberships; sample bookings include 30 prior days for the visit-based audit. Real member CSV import is deferred (Terry). No migration: disposable database rebuilt. |
| 2026-12-01 | Explicit household primaries (Terry): `Membership.IsPrimary` defaults false and is stored per site. This Person Is the Primary explicitly sets it; an empty link does not. Picker and save validation require a flagged, active, non-guest primary of the same site and household due, with no primary link of their own. `CK_Membership_Primary` prevents both a flag and a link. Importer households explicitly flag their primary; history and CSV show the designation. Existing local household primaries are converted once without resetting data; future imports create the new schema. |
| 2026-12-02 | Site membership simplification (Terry): remove `Member.Active`, `IsGuest` and `NoCharge`; make `MembershipDueId` nullable and move `NoCharge` to Membership. Blank type or missing row means guest, never unsearchable. New people receive both site rows on save; existing missing rows are created when that site's booking saves. Members view means a type at either site; PCT requires a type at its own site. `CK_Membership_Guest` prevents guest primary links, primary flags and No Charge. Confirmed parent changes detach children transactionally with history, preserving their types and other-site settings. The local database was backed up and upgraded in place: all 61 people, 116 existing memberships and booking-player snapshots preserved; 6 missing guest rows added. Future imports create the new schema. |
| 2026-12-02 | Guest-row removal (Terry): supersedes the nullable-dues and automatic guest-row rules above. No membership row at a site means Guest; `MembershipDueId` and its FK are required on actual memberships. Contact and display preference remain on Member; No Charge and household fields remain on Membership. Saving Guest removes that site's membership after any required household confirmation; bookings and mock guest imports never create memberships. The redundant `CK_Membership_Guest` is removed. No EF migration before schema freeze: the local database was backed up and upgraded in place, removing only its 6 null-dues guest memberships while preserving all 61 people, 116 actual memberships, 684 booking-player snapshots, other table data and identity sequences. |
| 2026-12-02 | Presentation modes and hard-delete merge (Terry): no schema change. Simple membership preserves existing dues/household data while presenting Member and No Charge per site; newly created rows use Indoor Individual or Outdoor Adult. Full mode exposes the richer data. New merges move booking references, redirect earlier merge aliases and PCT member IDs, record source/survivor audit history and physically delete the guest in one transaction. Duplicate same-booking appearances and remaining household-primary references block the merge; active PCT groups require target membership at their sites. `MergedIntoMemberId` remains for existing soft-merged data, not for new merges. No retroactive purge or live database reset. |
| 2026-12-02 | Pro-led drop-ins and Do Not List Class Publicly (Terry): `SiteProgram.RecordDropInNames` turns on roll call (Who Showed Up) and per-visit prices on a program's bookings and puts the program in the booking picker's Drop In Programs group; it no longer affects public listing. New `SiteProgram.Hidden` (Do Not List Class Publicly, default false) leaves a program out of the public menus, Home's Find a Program, site program lists, the other-programs price list and not-found suggestions; its page still opens by URL and bookings can still pick it. `BookingPlayer.CourtRateId` is nullable (null for a program visit, where `RateCents` is the flat per-visit charge). The importer turns on `RecordDropInNames`, leaving `Hidden` off, for Instructional Leagues, Live Ball Games, Cardio-Tennis and Boot Camp when their price is per visit, and seeds John's 4.5 Group (Demo) with both on. No EF migration before schema freeze: the local database was backed up and upgraded in place (columns added, `BookingPlayer` rebuilt with a nullable rate), preserving its data; future imports create the new schema. |
| 2026-12-03 | Per-visit classes and the Booking Details rename (Terry): no schema change. The importer also turns on `RecordDropInNames`, leaving `Hidden` off, for TGI Thursday and Senior Doubles when their price is per visit; Outdoor Senior Doubles has no price, so it stays off and the import report says so. The local database was backed up and upgraded in place (two rows: Indoor Senior Doubles and Outdoor TGI Thursday). The Court Details admin page is now Booking Details (route `/booking-details`, folder `BookingDetails/`). `ContentHistory.PageTitle` rows saved as "Court Details" no longer list on the renamed page's History, and a `MaintenanceCheck.Page` tick saved as `/Admin/CourtDetails/Index` no longer matches its checklist item; the local database has neither. The brochure AI's JSON key is `bookingDetails` (it was `courtDetails`). |
| 2026-12-03 | A reservation snapshots the site machine price in nullable `Booking.BallMachineFeeCents`. `Booking.BallMachinePaidBy` records Cash or Credit independently of player payments. An all-guest rental owes the fee once. A member at the booked site waives it, including No Charge (Terry). |
| 2026-12-03 | A private lesson student has a null `CourtRateId`. `RateCents` records the member or public lesson price for the booked duration before dividing by student count. The guest fee is zero. The four Private Lessons price items have member/public and hour/half-hour keys. |
| 2026-12-03 | Auto Schedule stores `BookingSeries.PlannedCourts` and `SkippedDates` as JSON, empty for existing series. A skipped date can be retried into its original series even when every date was blocked on the first run. The local database was backed up and upgraded in place, preserving existing bookings. |
| 2026-12-04 | Terry accepted the program and level name split. The former Short Name becomes Medium Name, used by Find a Program, related-program price lists and 404 matching for programs, and by public and admin Weekly Hours headings for levels. The new Short Name is for booking displays and falls back to Medium Name, then Name. Import seeds QS, JD, APD and Leagues, and drops the Indoor JD Beginner alias. |
| 2026-12-04 | Terry accepted the sample scheduling changes. Development sample bookings use the saved Junior Development and Advanced Player Development class times and store the schedule and level keys on bookings and their series. Adjacent Quickstart levels share a 90-minute block linked to Quickstart I. The sample import creates a reservation left in closed time for the Bookings CSV demonstration (RTC-10). |
| 2026-12-05 | Special days booked on their own (Terry): a special day's `hours` row gains a permanent `key` ("D7", from the program's `NextKey`), and `Booking` and `BookingSeries` gain `ProgramSpecialKey` and `ProgramSpecial` (nullable). Re-imported. Approved (Terry, 2026-12-05) |
| 2026-12-06 | RTC-18 (Terry, 2026-12-05 and 2026-12-06): `ContentHistory` dropped with all history and Restore. `IsDeleted` removed from `Pro`, `PriceGroup`, `PriceItem`, `Update`, `EventOccurrence`, `SiteException`, `MediaFile`, `Document` and `MembershipDue` (hard deletes; filtered unique indexes became plain); kept only on `SiteProgram`, `PctGroup`, `Event` and `CourtRate`. Media and document deletes set the fields using them to null and are refused while a brochure draft is open; a `MembershipDue` in use can't be deleted. `PctGroup.MemberIds` became `PctGroupMember`. `Booking.CancelledAt` and `IsException`, `BookingSeries.PlannedCourts` and `SkippedDates`, `SeriesCourt` and `SpecialDayStart` dropped; `BookingAudit` added with JSON `Details`. `Member.CreatedAt` (the earlier kept on merge), `Membership.CreatedAt` and `UpdatedAt`, and an index on last and first name added. Re-imported |
| 2026-12-13 | One kind of event (Terry): `Event.IsRecurring` dropped. **Add Event** replaces Add One-Time Event and Add Recurring Event; every event has the Occurrences grid, and saving a new one opens Add Occurrence. An event's What's New promotion has no Show Until or Show After: it leaves What's New two days before the event's first day (This Week at RTC shows it from the day before) and its banner runs through the event's last day; a new promotion goes first |
| 2026-12-21 | Terry approved the overnight import work: the program snapshot copies every program column (so app edits to names, prices and notes survive), leaves out BookingAudit and IBM, and every program differing from the workbook is intended. Sample imports drop the two Drill and Play Session 4 demo conflicts. `members.csv` approved in the full-membership shape (Member ID only as the household key, membership is the due label exactly); No Data imports programs as the workbook has them. |
| 2026-12-21 | RTC-20 approved (Terry): staff in the production settings are imported as members at both sites until production; `BirthdayParty` added to `Booking.Type`; IBM stays in every import except No Data until production. The shared Front desk login is commented out of the production list, so the importer needs no rule for it. |
