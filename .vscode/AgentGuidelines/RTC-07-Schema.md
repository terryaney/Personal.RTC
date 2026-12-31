# RTC schema

The full decision trail (every dated change, the club's answers and the import sign-off) is in [RTC-07-Schema.Decisions.md](../Plans/Implemented/RTC-07-Schema.Decisions.md). Read it only for the reason behind a rule; this page is the current schema.

The models in `src/Data/Models` and `src/Data/RtcDbContext.cs` are the source of truth for columns, types, indexes and delete behaviour. This page keeps what the code doesn't say: the rules, the JSON shapes, why some tables exist and how the importer fills them. Where RTC-02, RTC-04 or RTC-06 list columns, the code and this page win.

## Conventions
- **Names:** PascalCase, singular (`Site`, `SiteSeason`, `PriceItem`). No underscores. The table name is the class name (`RtcDbContext` sets it). `Program` is `SiteProgram` so it never clashes with .NET's startup `Program` class.
- **Keys:** `int` identity `Id` on every table. Codes and slugs are unique where a URL or the importer uses them.
- **Links are foreign keys**, never matching text, so a typo or a rename can't break them. Grouping rows by a shared text value counts as a link and gets its own table (e.g. `PriceGroup`). The exception is `BookingAudit`, which has no foreign keys because it outlives what it describes.
- **Enums** are stored as text (`ConfigureConventions` lists them). `RateDays` is a flags enum stored as text ("Monday, Tuesday").
- **Money:** whole cents in an `int` (`PriceCents`, `HourlyCents`). Display text is built from it, so a price is typed once.
- **Dates and times:** `DateOnly` and `TimeOnly`, club time (America/Chicago). `DateTime` columns are club time too.
- **Slots:** 30 minutes everywhere (`BookingSegment.SlotMinutes`); there is no slot length column.
- **Text staff write:** markdown in columns with no suffix (`Body`, `Lede`, `Bio`, `Description`, `Notes`). Edited in a plain textarea with a live preview, no toolbar. Rendered with Markdig, raw HTML off, links limited to http, https, tel and mailto; PDF and external links open in a new tab. What markdown can't say uses a link-shaped command: `[text](underline)`, `[text](color: red)`, several joined with `;` (`color`, `underline`, `bold`, `italics`). Value tokens use the same shape, `[indoor.site.guest-fee](value)` (RTC-05 pattern 18 has the token names and fields).
- **Token keys:** `PriceGroup.Key`, `PriceItem.Key`, `MembershipDue.Key` and `CourtRate.Key` are optional names staff set when they want a row's value in text. Token names are `{site}.{list}.{row}.{field}`; dues, rates and site settings use the fixed list names `dues`, `rates` and `site`, so a group's Key can't be `dues`, `rates`, `site`, `indoor` or `outdoor`. Changing or clearing a Key that text uses is refused.
- **JSON columns:** structured data the site computes with, stored as JSON text through value converters with a JSON comparer (not EF's `ToJson()`): `SiteProgram.Levels` and `Schedules`, `CourtRate.Windows`, `BookingAudit.Details`. Shapes are under "JSON column shapes".
- **Files:** stored under `Rtc:DataPath/media/{folder}/{FileName}` with thumbnails in `media/{folder}/thumbs/`, mirroring the media folders so they're readable on disk: `media/events/{occurrence id}/` for an occurrence's gallery, `media/documents/` for PDFs. A name already used gets `-2`, `-3`… Images are `MediaFile` rows and PDFs `Document` rows, each keeping `FilePath` relative to `Rtc:DataPath`. Other rows link to an image by `MediaFile` id, never by path.
- **Content rows:** `Active` hides without deleting, `Sort` orders. There is no content history and no `UpdatedBy`/`UpdatedAt` on content rows; a save with nothing changed says "Nothing changed."
- **Sites:** two rows, Indoor and Outdoor. Every site-owned table has `SiteId`, and every site admin page has the site in its URL (`/admin/indoor/…`).
- **No migrations until the schema is frozen** (go-live or UAT). Until then the importer drops and recreates the database on every run (`EnsureDeleted`, `EnsureCreated`). The first EF migration is created at the freeze. When Terry's local data must be kept, a column is added with `ALTER TABLE` after a backup instead of re-importing.

## Deletes
- **Hard deletes everywhere** except rows bookings point at, which keep `IsDeleted` as a hidden flag with no Restore: `SiteProgram`, `PctGroup`, `Event` and `CourtRate`. Their unique indexes are filtered on `IsDeleted = 0`, except `Event.Slug`, which stays unique among deleted events too so an old link never shows another event.
- `Pro`, `PriceGroup`, `PriceItem`, `Update`, `EventOccurrence`, `SiteException`, `MediaFile`, `Document` and `MembershipDue` are hard-deleted, and their unique indexes are plain.
- **Deleting a parent:**
  - A `PriceGroup` takes its `PriceItem` rows and its Service `Photo` rows with it. A built-in group (with a `Code`) can't be deleted.
  - An `Update` takes its `Photo` rows.
  - A `MediaFile` takes its `Photo` rows and its files on disk; `Site.PhotoId`, `Pro.PhotoId` and `EventOccurrence.ImageId` using it become null. Refused while any brochure draft is open.
  - A `Document`: `Site.BrochureDocumentId` and `EventOccurrence.EntryFormDocumentId` become null. Refused while any brochure draft is open.
  - An `EventOccurrence` takes its gallery (`MediaFile` rows it owns, and their files) and its What's New promotions. Deleting an `Event` flags it and removes its promotions; its occurrences stay and hide with it.
  - A `Booking` delete removes the row and writes a `BookingAudit` row. An empty `BookingSeries` is removed.
  - A `MembershipDue` in use, a `Member` with bookings, memberships or PCT groups, and a `CourtRate`, `SiteProgram`, `Event` or `PctGroup` a booking points at are protected by restrictive foreign keys (the last four are soft-deleted instead).
- **Member merges** move the guest's booking references to the survivor and delete the guest. `Member.MergedIntoMemberId` stays only for older soft merges; new merges never set it. The survivor keeps the earlier `CreatedAt`.

## Diagrams
Four views of one schema. `Site` appears in each so they join up. Attributes list every column; the notes say only what the name doesn't.

### Sites, hours and reservations
```mermaid
erDiagram
  Site ||--o{ SiteSeason : has
  SiteSeason ||--o{ SeasonHours : "open hours"
  Site ||--o{ SiteException : "closures, extra hours"
  Site ||--o{ Court : has
  Site ||--o{ CourtRate : prices
  Site ||--o{ BookingSeries : repeats
  Site ||--o{ Booking : has
  BookingSeries |o--o{ Booking : "one row per date"
  Booking ||--|{ BookingSegment : "court per stretch"
  BookingSegment ||--|{ BookingSlot : "half hours held"
  Court ||--o{ BookingSegment : "booked by"
  Court ||--o{ BookingSlot : "held"
  Booking ||--o{ BookingPlayer : players
  CourtRate |o--o{ BookingPlayer : "charged at"
  Member ||--o{ BookingPlayer : "plays as"
  Member |o--o{ Booking : "booked online"
  Booking |o--o| Booking : "rain from"
  PctGroup |o--o{ Booking : "PCT group"
  PctGroup |o--o{ BookingSeries : "PCT group"
  SiteProgram |o--o{ Booking : "class of"
  SiteProgram |o--o{ BookingSeries : "class of"
  Event |o--o{ Booking : "event"
  Event |o--o{ BookingSeries : "event"
  Site {
    int Id PK
    string Code UK "indoor or outdoor"
    string Name
    string Tagline
    string Summary "markdown"
    string Address
    string MapUrl
    string Phone
    int PhotoId FK "MediaFile, null"
    date ProgramsStart "when classes start"
    date RegistrationOpens
    date RegistrationCloses
    int BrochureDocumentId FK "Document, null"
    int BookingWindowDays "how far ahead members book"
    int MaxActivePublicBookings "a member's upcoming reservations"
    int GuestFeeCents
    int BallMachineFeeCents "public fee per booking"
    int MembershipProcessingFeeCents
    int MembershipCancelFeeCents
    decimal PrepayDiscountPercent
    datetime MaintenanceStartedAt "null when not in the mode"
  }
  SiteSeason {
    int Id PK
    int SiteId FK
    string Name
    date FirstDate
    date LastDate
    int BallMachineCount
    string Note "shown on the site page hours"
  }
  SeasonHours {
    int Id PK
    int SeasonId FK
    int Weekday "DayOfWeek"
    time Opens
    time Closes
  }
  SiteException {
    int Id PK
    int SiteId FK
    date FirstDate
    date LastDate
    string Kind "Closed, Special, Extra"
    time Opens "null with Closes null = whole day"
    time Closes
    string Reason
    bool IsCloseNow "made by Close Now"
  }
  Court {
    int Id PK
    int SiteId FK
    int Number
    string Name
    bool Active
  }
  CourtRate {
    int Id PK
    int SiteId FK
    string Kind "Standard, Prime, Pct, NoCharge, Custom, Promotion"
    string Name "unique per site, not deleted"
    string Key "token name, unique per site, not deleted"
    string Description "markdown"
    int HourlyCents "0 = covered; null for Custom"
    int PurchaseCents "package or punch card price"
    string PriceNote "per month, for 10 visits"
    json Windows "days, from, until"
    date AvailableFrom
    date AvailableUntil
    bool IsDeleted
    int Sort
  }
  BookingSeries {
    int Id PK
    int SiteId FK
    string Weekdays "RateDays"
    string Frequency "Weekly or Monthly"
    int Interval "weeks or months between dates"
    int WeekOfMonth "1-4, -1 last; null = day number"
    time Start
    time End
    date FirstDate
    date LastDate
    string Type
    int PctGroupId FK "null = No Group"
    int SiteProgramId FK "null"
    string ProgramLevelKey "L3"
    string ProgramScheduleKey "S2"
    string ProgramSpecialKey "D7"
    int EventId FK "null"
    string ProgramName "as saved, or typed"
    string ProgramSchedule "as saved"
    string ProgramLevel "as saved"
    string ProgramSpecial "as saved"
    string CourtDisplay "public line"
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
    string Type "Reservation, Pct, Program, PrivateLesson, Closed, BirthdayParty"
    int PctGroupId FK "null = No Group"
    int SiteProgramId FK "null"
    string ProgramLevelKey
    string ProgramScheduleKey
    string ProgramSpecialKey
    int EventId FK "null"
    string ProgramName
    string ProgramSchedule
    string ProgramLevel
    string ProgramSpecial
    string CourtDisplay
    string Instructor
    string Reason "Closed only, public"
    bool BallMachine
    int BallMachineFeeCents "snapshot"
    string BallMachinePaidBy "Cash, Credit"
    bool BringingGuest "member brings guests; staff turn off"
    bool MovedInside
    string MovedInsideBy
    datetime MovedInsideAt
    int RainFromBookingId FK "null"
    string Notes "Desk Notes"
    string Status "Staff, Member, Confirmed"
    int CreatedByMemberId FK "null unless a member booked it"
    string CreatedBy
    datetime CreatedAt
    string UpdatedBy
    datetime UpdatedAt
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
    string Name "as booked"
    bool IsMember "at the site when booked"
    int GuestFeeCents "before waiver"
    bool GuestFeeWaived "this booking only"
    string PaidBy "null, Cash, Credit, Charge"
    int PaidByMemberId FK "null, or the member who paid for this guest"
    int CourtRateId FK "null: lesson or program visit"
    int RateCents "snapshot"
    datetime MemberAddedAt "joined a drop-in online"
    int Sort
  }
  BookingAudit {
    int Id PK
    int SiteId "no FK"
    string Action "Deleted, ChargeReduced"
    bool ByClosure
    datetime ActionAt
    string Account "staff name and email"
    string Reason
    date Date
    date ThroughDate "series delete's last date"
    time Start
    time End
    string Courts "3, 4"
    string Type
    string GroupProgramInstructor
    json Details "record named by Kind"
  }
  EmailHold {
    int Id PK
    int SiteId "no FK"
    int BookingId "no FK; unique with MemberId"
    int MemberId "no FK"
    string Flow "Booking, DropIn"
    json Before "Snapshot as the member last heard; null for new"
    json After "Snapshot now; null once deleted"
    string By "member who made the change"
    string Reason
    bool ByClosure
    string Bcc
    string Root "site address for links"
    datetime ChangedAt
    datetime HoldUntil
  }
  OutboxEmail {
    int Id PK
    int SiteId "no FK"
    int BookingId "no FK"
    int MemberId "no FK"
    string Kind "NotificationKind"
    string To
    string ToName
    string Bcc
    string Subject
    string Text
    string Html
    string Status "Pending, Sent, Failed"
    int Attempts
    datetime NextTry
    string LastError
    datetime CreatedAt
    datetime SentAt
  }
```

### Members, memberships and PCT groups
```mermaid
erDiagram
  Member ||--o{ Membership : holds
  Site ||--o{ Membership : accepts
  MembershipDue ||--o{ Membership : classifies
  Member |o--o{ Membership : "household primary"
  Member |o--o{ Member : "merged into (legacy)"
  Site ||--o{ PctGroup : has
  PctGroup ||--o{ PctGroupMember : members
  Member ||--o{ PctGroupMember : "in"
  Site {
    int Id PK
    string Code UK
  }
  Member {
    int Id PK
    string FirstName "NOCASE"
    string LastName "NOCASE, indexed with FirstName"
    string Email "null sends no booking emails"
    string Phone
    decimal CanceledReservations "counted cancels, halves allowed"
    int CanceledDropIns "counted drop-in leaves"
    datetime CreatedAt
    int MergedIntoMemberId FK "legacy soft merges only"
  }
  Membership {
    int Id PK
    int MemberId FK "unique with SiteId"
    int SiteId FK
    int MembershipDueId FK "required"
    bool NoCharge "defaults the court rate"
    bool IsPrimary "household primary at this site"
    int PrimaryMemberId FK "null when primary or unassigned"
    datetime CreatedAt
    datetime UpdatedAt
  }
  MembershipDue {
    int Id PK
    int SiteId FK
    string Label "unique per site"
    string Key "token name, unique per site"
    int PriceCents
    string Period "Month, Season"
    bool CoversHousehold
    int Sort
  }
  PctGroup {
    int Id PK
    int SiteId FK
    string Name "unique per site, not deleted"
    bool DisplayName "public label is Name, else PCT"
    bool IsDeleted
  }
  PctGroupMember {
    int Id PK "keeps the order added"
    int PctGroupId FK "unique with MemberId"
    int MemberId FK
  }
```

### Programs and prices
```mermaid
erDiagram
  Site ||--o{ SiteProgram : runs
  Site ||--o{ MembershipDue : charges
  Site ||--o{ PriceGroup : lists
  PriceGroup ||--o{ PriceItem : holds
  Site |o--o{ ClubSettings : "current season"
  Site {
    int Id PK
    string Code UK
  }
  ClubSettings {
    int Id PK "one row"
    int CurrentSeasonSiteId FK "null = Auto"
  }
  SiteProgram {
    int Id PK
    int SiteId FK
    string Group "Junior, Adult, Senior"
    string Slug "unique per site, not deleted; never changes"
    string Name
    string MediumName
    string ShortName
    string Lede "markdown"
    int PriceCents "members, or everyone"
    int PublicPriceCents
    string PriceUnit "Visit, 9 Week Session"
    string Membership "Required, NotRequired"
    bool RecordDropInNames
    int MaxDropIns "null is no limit"
    bool Hidden "Do Not List Publicly"
    string Notes "markdown list, Take Note"
    json Levels
    json Schedules
    int NextKey "next L, S or D number"
    int Sort "within the group"
    bool Active "Enabled"
    bool IsDeleted
  }
  PriceGroup {
    int Id PK
    int SiteId FK
    string Name "unique per site"
    string Key "token name, unique per site"
    string Code "privates, parties, birthdays; null = shop group"
    string Body "markdown"
    int Sort
  }
  PriceItem {
    int Id PK
    int PriceGroupId FK
    string Label "unique per group"
    string Key "token name, unique per group"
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
  Event ||--o{ EventOccurrence : "dates, each year"
  MediaFolder |o--o{ MediaFile : files
  EventOccurrence |o--o{ MediaFile : "gallery (owns)"
  MediaFile |o--o{ EventOccurrence : thumbnail
  MediaFile |o--o{ Site : photo
  MediaFile |o--o{ Pro : photo
  MediaFile ||--o{ Photo : "shown in lists"
  Site |o--o{ Photo : "Hero, SitePage, Shop"
  PriceGroup |o--o{ Photo : "Service"
  Update |o--o{ Photo : "Update"
  EventOccurrence |o--o{ Update : "card for"
  Site |o--o{ PageText : "site blocks"
  Site ||--o{ MaintenanceCheck : "ticked items"
  Site {
    int Id PK
    string Code UK
  }
  MediaFolder {
    int Id PK
    string Code UK "disk folder under media/"
    string Name
    int Sort
  }
  MediaFile {
    int Id PK
    int FolderId FK "null when an occurrence owns it"
    int EventOccurrenceId FK "null when in a folder"
    string FileName
    string FilePath UK
    string ThumbPath "600px copy"
    string Caption
    date TakenOn "EXIF date on upload"
    int Focus "crop, % from top; null = view default"
    int Width
    int Height
    long Bytes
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
    string FileName UK "the /documents URL; never changes"
    string Title
    string FilePath
    long Bytes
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
    string Slug UK "never changes; deleted ones too"
    string Who
    int SiteId FK "null"
    string LocationText
    string Theme "None, IceCream, FourthOfJuly, Halloween, LadiesNightOut"
    bool IsDeleted
  }
  EventOccurrence {
    int Id PK
    int EventId FK
    date FirstDate
    date LastDate
    time StartTime "null = no set time"
    time EndTime
    int EntryFormDocumentId FK "null"
    date EntryDeadline
    string CostText
    string Body "markdown"
    string ClosingSummary "markdown, shown after the last day"
    int ImageId FK "thumbnail, null"
  }
  Pro {
    int Id PK
    string Slug UK "never changes"
    string Name
    string Role
    int PhotoId FK "MediaFile, null"
    string Birthplace
    string Resides
    string Education
    int StartYear "At RTC Since"
    string Bio "markdown, sections start with #"
    int Sort
    bool Active
  }
  PageText {
    int Id PK
    int SiteId FK "null = club-wide; unique with Page, BlockKey"
    string Page
    string BlockKey
    string Body "markdown"
  }
  Notification {
    int Id PK
    string Kind "NotificationKind, unique"
    string Subject "tokens; empty for Signature"
    string Intro "markdown; the signature itself for Signature"
    string Closing "markdown, nullable"
  }
  MaintenanceCheck {
    int Id PK
    int SiteId FK "unique with Page"
    string Page "the item's admin page"
    string CheckedBy
    datetime CheckedAt
  }
```

## Tables
Only what the models don't say.

### Sites and hours
| Table | Notes |
|---|---|
| `Site` | Also holds the club's site settings (guest fee, membership fees, ball machine fee). `ProgramsStart` is when classes start, not when the site opens; the end comes from the last session. Outdoor leaves the Indoor-only settings empty except its guest fee. `MaintenanceStartedAt` is set while the site is in Seasonal Maintenance Mode (RTC-12) |
| `SiteSeason` | Dated per year and copied forward: Indoor "Summer" (Jun-Aug) and "Sept-May", Outdoor one season (May-Sept). `BallMachineCount` follows the season (two machines shared between the sites) |
| `SeasonHours` | One or more open/close ranges per weekday. A day with no rows is closed. Kept as a table for now; moving it to JSON on `SiteSeason` is on the pre-release list |
| `SiteException` | On the site, not the season: an extra opening before the season starts has no season to belong to. Every exception shows in Home's schedule alert from 7 days before its first day |
| `Court` | Seeded: Indoor 1-6, Outdoor 1-14. No tiers |
| `CourtRate` | Every rate a player can be charged for court time at a site. Built in, one each per site, can't be deleted: `Standard` (Court Time), `NoCharge` ($0), `Custom` (price typed on the booking) at both sites; `Prime` (Prime-Time) and `Pct` at Indoor only. `Pct` is the season price shown on the site; its `AvailableFrom`/`AvailableUntil` hold the PCT season and `Description` its note; PCT bookings aren't charged per booking. `Promotion` rows are what the club invents (Family Day, packages, punch cards); a package or punch card is a promotion with `PurchaseCents`. A booking player defaults to the Court Time or Prime-Time rate whose `Windows` cover the start. Nothing tracks who bought a package or punch card |
| `ClubSettings` | One row. `CurrentSeasonSiteId` null is Auto: a site becomes current 14 days before its Registration Opens |

### Programs and prices
| Table | Notes |
|---|---|
| `SiteProgram` | One row per program per site, with everything staff edit for it; Indoor and Outdoor versions are separate pages with no pairing. `Slug` is set when added and never changes. `Group` is set when added. The Cost line is built from `PriceCents`, `PublicPriceCents` and `PriceUnit` (`ProgramCost`). Names: `Name` everywhere by default, `MediumName` for Find a Program, the Also For lists, This Week at RTC and 404 matching, `ShortName` for booking displays (falling back to Medium Name, then Name). `RecordDropInNames` turns on roll call and per-visit prices in bookings; `MaxDropIns` (null for no limit, always null without it) caps a class for members' online reservations. `Hidden` keeps it out of public menus and lists, but its URL and bookings still work. A program can't be enabled without a level and a class time. No registration fields: the key facts use the site's dates and phone |
| `MembershipDue` | Indoor six per month, Outdoor four per season. `CoversHousehold` marks Couple, Family and Senior Couple dues |
| `PriceGroup` | One price table. Pro Shop groups (`Code` null; staff add and delete them) and the built-in service groups (`Code` `privates`, `parties`, `birthdays`; can't be deleted). A built-in group's `Body` is its public page's text and its photos are `Photo.PriceGroupId`; a shop group's `Body` is a note under its items. Its public page finds it by `Code` |
| `PriceItem` | A row in a price group. `PriceCents` null is a text-only line. `Sort` starts at 1 per group. The four Private Lessons items have member/public and hour/half-hour Keys |

Pages built from these tables show every row grouped by site, with no hard-coded site.

### Members and PCT groups
| Table | Notes |
|---|---|
| `Member` | One club-wide list of people. A typed player who matches no member is added as a `Member` (first and last name required, Title Case, split at the last space) so the next booking finds them. No member's name shows publicly; a signed-in member sees only their own. `Email` is the member's sign-in (RTC-03). `CanceledReservations` and `CanceledDropIns` count only members' own online cancels that fall inside the counting rules (RTC-04 Member reservations) |
| `Membership` | One row per member per site. No row at a site means a guest there; there is no guest flag. `IsPrimary` and `PrimaryMemberId` can't both be set (`CK_Membership_Primary`); a primary must be a member at the same site with a household due and no link of their own. A booking's player is a member only with a membership at the booking's site |
| `PctGroup` | A Permanent Court Time group: it buys its court time for the season, so its bookings name the group, not players. Members only, never guests |
| `PctGroupMember` | `Id` order is the order staff added them |

### Reservations
| Table | Notes |
|---|---|
| `BookingSeries` | A repeat's rule (weekly, or monthly on a weekday of the month or a day number); each date is its own `Booking` row pointing back. A series is only `SeriesId` on its bookings: no planned courts or skipped dates |
| `Booking` | `Program*Key` columns link to a level, schedule or special day inside the program's JSON; the `Program*` name columns keep the names as saved, shown for a typed name or a level since deleted. `BallMachineFeeCents` snapshots the site fee; a reservation owes it once, only when no player is a member at the site. `MovedInside` frees the outdoor courts; the indoor booking made for it points back with `RainFromBookingId`. A delete removes the row (no cancelled flag). `Status` is Staff for staff-made bookings, Member while a member's new or changed reservation waits for staff, then Confirmed; `CreatedByMemberId` is the member who booked it online (Merge moves it). `BringingGuest` is a member's Reservation whose member brings guests who check in and pay at the desk, listed under Members Bringing Guests until staff turn it off |
| `BookingSegment` | One court for one stretch: two courts make two segments, and so does a move from Court 4 to Court 3 |
| `BookingSlot` | The backstop: one row per court per half hour, unique on (`CourtId`, `Date`, `Slot`), written with each segment and removed when the booking stops holding the court. Two bookings can never hold the same half hour even if the conflict check is bypassed |
| `BookingPlayer` | `RateCents` is copied when booked so a later price change doesn't rewrite past reports: cents per court hour, per program visit, or the full private lesson before splitting by student count. A player's share is `RateCents` × hours × courts ÷ players. "Busiest first" is a query, not a column. `MemberAddedAt` is set only when a member adds themselves to a drop-in online. `PaidByMemberId` is set only on a guest, to a member on the same booking; `Charge` requires it. `DataValueSchema.UpgradeAsync` adds the column to existing databases at startup |
| `BookingAudit` | One row per booking delete or charge reduction, with no foreign keys; readable with SQLite's `json_extract` |
| `EmailHold` | A booking email waiting `BookingEmails.Hold` (2 minutes) for further changes, one row per booking and member, written in the same save as the change. Each further change emailing that member updates `After` and restarts the wait; `Before` stays as the member last heard it. When due, `EmailOutbox` turns it into the `OutboxEmail` rows for what changed between the two (none when nothing did, or a booking made and deleted), then deletes it. Shutdown releases every hold at once. No foreign keys: it outlives a deleted booking to send its Cancelled |
| `OutboxEmail` | One booking email to one member, written Pending and sent by `EmailOutbox` (a background service polling every 15 seconds). A failed send is tried once more a minute later, then marked Failed for the Booking Emails report's Retry. `NextTry` is pushed 5 minutes out while sending, so a second process skips it. Sent and Failed rows are deleted after 60 days. Sign-in codes don't use it |
| `TeachingEntry`, `DeskShift`, `StringingEntry` | Staff hours (RTC-22), live only. All share `StaffLogEntry`: `StaffEmail` (staff live in appsettings, so the email is the key), `StaffName` as logged, `Date`, `ProcessedAt` and `ProcessedBy`, created and updated stamps. `DeskShift.TimeOut` is null while a shift is open, one open shift per email. `TeachingEntry` copies the class, court, time and a party's hosts (`Players`); `Minutes` is what was taught and `ClassMinutes` the full length (null for Other). Its `BookingId` goes null when the booking is deleted. `StringingEntry` stores the player and string names as logged; `MemberId` is null for a typed player and moves on a guest merge; `Tension2` null means a hybrid's second string takes `Tension1` |

### Content and files
| Table | Notes |
|---|---|
| `Update` | What's New. Club-wide, no site. `ShowAsBanner` puts it in the home banner strip (several may); both banner link fields or neither. `EventOccurrenceId` makes it a card promoting one of an event's dates without retyping it. Its images are its `Update` photo list. `FlyerLink` (Flyer, navigate on click) is for event promotions only |
| `Event` | What stays the same each time: title, who, where (a site or `LocationText`), theme. Every event lists its occurrences; a one-off event simply has one. Past dates are kept: each earlier year has its page (`/events/{slug}/{year}`). Theme art lives in code (`EventThemeArt`) |
| `EventOccurrence` | One time the event happens. Times are the same each day; an end needs a start and comes after it, so no event runs past midnight. A new occurrence starts with the previous one's text and times. Its gallery is the `MediaFile` rows it owns, in `Sort` order. Added by hand, usually yearly; there's no "repeat until" |
| `MediaFolder` | The fixed image folders (Indoor, Outdoor, Pros, Pro Shop, Flyers, Shout-Outs, Miscellaneous), seeded by the importer and changed only by Terry in the database |
| `MediaFile` | One library image, in exactly one folder or one occurrence's gallery (`CK_MediaFile_FolderOrOccurrence`). `Caption` is the one caption every list shows. `Focus` is its Crop (0, 25, 50, 75 or 100); null keeps each view's default (top for a pro's portrait, else middle). Never drafted: changes are copied into open brochure drafts with the same id |
| `Photo` | An image in an explicit, ordered photo list; a list is never "every image in a folder". `Hero` is a site's hero pool (random pick per request; one photo pins it), `SitePage` and `Shop` that site's pages, `Service` a built-in service group, `Update` a What's New item, `Home` the At the Club album. `CK_Photo_ListOwner` checks the owner columns match the list. `Active` false hides it and keeps the row, so adding the image again brings it back. Each placement is its own row |
| `Document` | Public PDFs only. `/documents/{FileName}` keeps the old site's URLs and matches in any case. Replacing the file keeps the row and URL, writing the new file beside the old. Never drafted, like `MediaFile` |
| `Pro` | `Active` shows a pro publicly (a new pro starts disabled). Programs hold instructors as text, so nothing points at a pro |
| `PageText` | Editable copy blocks, listed in code (`PageBlocks`) and seeded by the importer. None are listed today, so the table is empty and the admin section is hidden |
| `Notification` | Staff wording of each booking email and the signature they all end with (Notifications, club area). One row per `NotificationKind`, seeded from `NotificationTexts.Defaults`; a missing row falls back to its default. Subject and text use Page Text's `[Name](value)` tokens, filled per email (`NotificationTexts.Tokens`) |
| `MaintenanceCheck` | A ticked item on a site's Seasonal Maintenance checklist (items fixed in code, `SiteSections`). Exists only while the site is in the mode; cleared on entering or leaving it. Always on live, never in a draft |

### Brochure drafts
A brochure draft is a whole copy of the database, `rtc.draft.{site}.db` beside `rtc.db` (RTC-12). The drafted tables are `Site`, `SiteSeason`, `SeasonHours`, `MembershipDue`, `CourtRate`, `PriceGroup`, `PriceItem`, `Photo` and `SiteProgram` (`BrochureDrafts.Tables`). Only that site's rows come back on Apply; `Site.MaintenanceStartedAt` doesn't. Each drafted table's next id in the copy starts 50 above the highest id live or any open draft has handed out, and Apply copies ids as they are.

## JSON column shapes
- **`SiteProgram.Levels`:** `[{ key, name, mediumName, shortName, description }]`. `description` is markdown. At least one level; Weekly Hours shows one column per level in this order.
- **`SiteProgram.Schedules`:** `[{ key, name, takeNote, sessions: [{ name, ranges: [{ first, last }], skips: [{ first, last }], notHeld: [{ specialKey, levelKey, day, start }], notes }], hours: [{ key, days, label, cells: [{ levelKey, times: [{ start, end }] }] }] }]`.
  - At least one schedule; a program's only one is "Default Schedule".
  - `takeNote` is a markdown list added after the program's `Notes` while that schedule shows; a session's `notes` is any markdown.
  - A weekly `hours` row is named from its days ("Monday", "Mon-Thu"). A special day has a `label`, exactly one day and a `key`, and is listed after the weekly rows. Rows are saved in day order (`HoursRow.InOrder`).
  - A cell holds one level's times; a level with no times in a schedule is left off that schedule on the public page. Cells wrap their times because EF can't map a list of lists.
  - A schedule's sessions can't overlap; checked on the schedule's Save.
  - A session's `notHeld` lists the classes it doesn't hold (RTC-03 Schedules): a weekly class has a null `specialKey`, a special day's class carries its `D` key. `SiteProgram.Rekey` carries them to the new level and special day keys.
- **Keys:** levels "L", schedules "S", special days "D", each followed by `SiteProgram.NextKey`, which only goes up, so a key is never reused. Keys never change once saved; bookings point at them.
- **`CourtRate.Windows`:** `[{ Days, From, Until }]`, `Days` a `RateDays` flags value.
- **`EmailHold.Before` and `After`:** a `BookingEmails.Snapshot`: `{ date, start, end, courts, ballMachine, players: [{ memberId, name, firstName, email, phone }], type, title, instructor }`, minutes after midnight, enums as names.
- **`BookingAudit.Details`:** a record named by its `Kind`: `DeletedBooking` (players, ball machines, ball machine paid), `DeletedSeries` (count, first, last, players once each, ball machines) or `ChargeReduced` (a list of reductions, each a kind, player, before and after). `BookingAuditDetails` in `Data/Models/BookingAudit.cs` has the fields.

## Import mapping
The importer (`tools/Rtc.Import`) builds the whole database from `RTCData.xlsx` and files committed under `.vscode`, so a fresh clone imports with nothing else: `.vscode/rtcsettings.json`, and under `.vscode/PhotoImports` the old site's kept images (`SitePhotos`, the Pro Shop's renamed `ProShop.Racquets/Apparel/Strings.jpg`), pages (`OldSitePages`) and documents (`Documents`), plus event photos, What's New photos, flyers and stock pro photos. Its appsettings paths are relative to the repository folder. `Importer.cs` has the order. Every run drops and recreates the database.
- **Import modes** (the Import Database task, `Import:Data`; Terry, 2026-12-21), each adding to the one before: **No Data** (`None`) is the club data only, programs as the workbook has them. **Programs and Staff** (`Programs`) lays the program snapshot over the programs, adds the IBM PCT group (no members, its 11 Indoor Sundays for 2026-27, 7:30-9:00pm on courts 1-6) and the snapshot's program series and bookings, and adds staff as members, without `members.csv` (Terry, 2026-12-27). **Members and Programs** (`Members`) adds every row of `members.csv`. **Sample Bookings, Members and Programs** (`Sample`) adds two sample PCT groups, the Boot Camp drop-in demo, 30 days back and 14 ahead of sample reservations, private lessons and PCT bookings, the closure demo, and sample staff hours. **Create Snapshot** (`Snapshot`) imports nothing: it reads the folder's rtc.db and rewrites `program-snapshot.json`.
- **Sample staff hours** (RTC-22, `Tables/StaffHoursSeed.cs`): two birthday parties since Monday two weeks ago, `CreatedBy` "sample". The import never makes up program bookings; they come only from the program snapshot (Terry, 2026-12-28). Teaching hours for the last week that wasn't a break come from the programs' schedules, as rows with no booking and the courts of the class's next booking, unless that week has class bookings, which are logged instead. The production settings' staff (not `Shared`) then log teaching, desk shifts and racquets through the site's own save code, so a refused row stops the import. Some classes stay unlogged, some have two pros, one shift is left open, and the first four days are processed by the first person with the Accounting role (private lessons aren't).
- **Initial import data:** `tools/Rtc.Import/InitialImportData` holds `program-snapshot.json` (`Import:ProgramSnapshotPath`, needed by Programs, Members and Sample) and `members.csv` (`Import:MembersCsvPath`, needed by Members and Sample). A missing file stops the import before the database is replaced, and so does a `members.csv` without its header row; any row problem (an unknown due, a bad No Charge, a Primary Member ID that isn't a household's primary on the same membership, a repeated Member ID or email) stops it with every problem listed by line.
- **`members.csv`:** one row per person, columns `Member ID, First Name, Last Name, Email, Phone, Indoor Membership, Indoor No Charge, Indoor Primary Member ID, Outdoor Membership, Outdoor No Charge, Outdoor Primary Member ID`. Member ID is the file's own key, used only to link households; it isn't stored. A Membership is that site's due label exactly ("Individual", "Family"), empty for no membership; No Charge is Yes, No or empty. A household's primary leaves Primary Member ID empty (`IsPrimary` when the due covers a household); everyone else in it gives the primary's Member ID. A row whose email is already a member's (Terry's test members) is left out. The committed file is the 61 made-up sample members and the three households; the club's list replaces it in the same shape.
- **Terry as a member:** every import, sample or not, adds Terry Aney (the same email as his staff sign-in, and his phone) and Tom Aney (tom.aney@gmail.com, for showing another member), both with No Charge memberships at Indoor (Individual) and Outdoor (Adult, its only individual due), until Terry says otherwise (2026-12-14).
- **Staff as members:** until production (Terry, 2026-12-21), every import but No Data reads `Rtc:Staff` from the site's production settings (`Import:StaffSettingsPath`, default `src\appsettings.Azure.PROD.json`), after `members.csv` when that is imported. A staff person whose email or name already matches a member (a `members.csv` row, Terry or Tom) is skipped; anyone else is added with an Indoor Individual and an Outdoor Adult membership, not No Charge. An optional `Pro` value on a staff entry is ignored here. A missing file is reported and the import goes on. The report's "Staff members" table lists each person, by name only, as added or skipped. A shared login ("Front desk") can't be told from a person, so Terry keeps it commented out of the production list instead of the importer skipping it.
- **Workbook shape:** one sheet per program, each with Outdoor and Indoor blocks (Registration Date, Cost, Sessions, Schedules, Notes), which is why `SiteProgram` is one row per site. Levels come from the Description row's `<b>Name</b> - text`; a program with none gets levels from its old column headings. Item Costs become typed `Site` columns and `CourtRate` rows.
- **Text:** only `<b>` and `<br>` become markdown; `<u>`, `<i>` and colour spans become link-shaped commands; other tags are removed and reported. Kept typos are kept as typed. Seeded text uses hyphens, never en or em dashes.
- **Values:** a date with no year takes its season's year. A parsed "per time" price becomes `PriceUnit` "Visit". The public price is read from the old cost text. A program's registration date is dropped when it matches its site's Registration Opens; a registration note becomes a Take Note line. A PCT cost or prime-time line at a site without those rates is reported as Not parsed.
- **Images:** resized by `ImageResizer` (2000px, 600px thumbnails, upright, no EXIF), `UploadedBy` "Import", `UploadedAt` from the old file's date, `TakenOn` from EXIF. Folders, photo lists and hero photos are seeded from the map in RTC-03's Media plan.
- **Hand-added content:** events from the club's Facebook, What's New items Terry entered on the site (`WhatsNewImport`), the Staff sheet's pro wording (`ProImport`) and event galleries (`EventPhotoImport`) live in the importer's own lists so a re-import keeps them.
- **Club confirmations:** values still unconfirmed are on RTC-09, not in the import report's flags.
- **Program snapshot (2026-12-21):** Terry scheduled the programs and their courts by hand in rtc.db, so that database is the source of truth for programs. `InitialImportData/program-snapshot.json` holds every live program row (every column: levels, schedules, sessions with ranges, skips, NotHeld and notes, weekly hours, special days, keys) and every Class / Program series and booking (dates, times, keys, names as saved, Court Display, each court's segment). **Create Snapshot** writes it (or `dotnet run --project tools\Rtc.Import -- --write-program-snapshot`; both read `Rtc:DataPath`'s rtc.db and refuse drop-ins, rain moves, PCT groups or events on program bookings; `Program.cs` turns `Import:Data=Snapshot` into the capture before any import code runs). The Programs, Members and Sample imports lay each snapshot program over the workbook's program of the same site and slug (or add it), report each as Same, Replaced (with the columns) or added, then add the series and bookings after IBM and before members; a final capture must match the file or the import throws. Booking history (`BookingAudit`), IBM and made-up bookings (`CreatedBy` "sample") aren't in the snapshot. Every program that differs from the workbook (Indoor Junior Development, Group Lessons, Live Ball Games, Cardio-Tennis, Boot Camp, Big Cat's Group, the hand-added John's 4.5's) is intended (Terry, 2026-12-21). The Sample import leaves out the demo "conflict" reservations that fall on snapshot program bookings. Run Create Snapshot again before re-importing after more scheduling. Code: `Tables/ProgramSnapshot.cs`, `Tables/MemberCsvImport.cs`.
