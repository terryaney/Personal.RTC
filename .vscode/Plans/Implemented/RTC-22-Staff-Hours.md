# RTC-22: staff hours (Teaching, Desk, Stringing)

Written and approved by Terry 2026-12-21, the Proposed points included. The prototype (`.vscode/Prototypes/staff-hours.html`) is approved, with decisions 6 to 8 applied to it. All six steps are built and approved (2026-12-27).

## What it is
Staff log three kinds of work, from quick modals in the Staff Menu or from grids under **Employees** on the dashboard. Accounting reports on each kind, downloads CSV and marks rows Processed.

| Log | Columns |
|---|---|
| Teaching | Date, Time, Class (program, level, court), Minutes, Note |
| Desk | Date, Time In, Time Out, Hours (worked out) |
| Stringing | Date, Player, Racquet, String (one, or two for a hybrid), Tension, Note |

## Decisions (Terry, 2026-12-21)
1. Everyone signs in as themselves to log. The shared "Front desk" sign-in can't log hours.
2. Staff log classes and birthday parties. Private lessons are already bookings, so nobody logs them; the accounting Teaching Hours report lists classes, parties and privates together.
3. Two pros on one class each log the full hours, unless one of them taught only part of it (decision 10).
4. All imports are assumed finished before real logging starts, so the importer doesn't preserve these tables. The Sample import adds hours so the reports have rows.
5. Yuki gets the new Accounting role.
6. **Accounting** is its own area on the dashboard, with a page for each log (Teaching Hours, Desk Hours, Racquets Strung). Later reports are added there as needed.
7. Every save checks everything and lists all of its problems together, in the modals and the grids.
8. The Staff filter is the standard picker, where clicking a name turns its dot on or off.
9. **Employees** opens a list of the three logs with their totals (This Week, Last Week, Not Processed); each opens its own page. No tabs.
10. A class can be taught in part ("20 min is common"). Staff type minutes, never a decimal; the report works out hours.
11. Editing a grid row turns its values into inputs in the same places, with no labels. A phone keeps the labels, since it has no column headings.
12. The logs are labeled **Teaching Hours**, **Desk Hours** and **Racquets Strung** on the dashboard, in Employees and in Accounting.
13. (2026-12-22) A grid too narrow for its columns becomes cards, on tablets too; it never scrolls sideways.
14. (2026-12-27) Every Accounting row's menu has Edit and Mark Processed or Clear Processed. Classes, parties, Other, shifts and racquets also have Delete, off while processed; private lessons have Open Booking instead. A shift with no Time Out shows "Shift still open" under its disabled Mark Processed.
15. (2026-12-22) Escape cancels an open row from anywhere, in Program Levels and Sessions too. In Classes Taught it puts typed minutes back first; in Media it leaves selecting.
16. (2026-12-27) Accounting edits a private lesson's minutes and note in the row, and its button is **Save As Processed**. This changes only the pro's hours: the court time and what students owe stay with the booking. Clearing Processed goes back to the booking, with a confirm when edits would be lost. When the booking has been deleted, clearing removes the row, with a confirm that says so.

## Rules

### Everywhere
- Desk times are on the quarter hour. Teaching is in whole minutes.
- Dates can't be in the future.
- A save that's refused lists every problem at once, from the server.
- Staff see and change only their own rows. The server takes the person from the sign-in, never from the form.
- Grids are newest first, 25 a page. Filters: Period (All Dates, This Week, Last Week, Custom with two dates; opens on All Dates) and Include Processed, as on the accounting reports. Add and edit happen in the row, and each row saves by itself (unlike a program's Sessions, which wait for the step's Save).
- **Processed** rows are locked for the employee: no edit, no delete. Accounting can still edit them.

### Desk
- **Start Desk Shift:** radios "Start at {now, to the nearest 15 minutes}" (default) and "Start at {time}".
- **End Desk Shift** replaces it in the menu while a shift is open. It shows "Started at {time}", then radios "End at {now, rounded down}" (default) and "End at {time}".
- One open shift per person. Several shifts a day are fine; they can't overlap. Time Out must be after Time In, so a shift can't cross midnight.
- A shift today can end ahead of time, up to 8 hours after Time In or one hour from now, whichever is later (Terry, 2026-12-28). It can't start later than now. The dialog and both grids share the rule.
- If rounding down puts the end at or before Time In, the default radio is disabled and says why.
- An open shift from an earlier day asks only for that day's Time Out, with no "now" choice.

### Teaching
- **Classes Taught** opens on today, with a date list of today and the previous 6 days. It isn't the calendar week, so Sunday's class can be logged on Monday.
- It lists that day's Class / Program bookings that have started, at both sites: program, level, court, time and a checkbox. Birthday parties are a second group, with the parties naming this person as instructor first. Each says who it is for ("for Morgan Reed, Taylor Brandt", its hosts; nothing when it has none), not its instructor.
- One booking is one checkbox, however many courts it has. A booking with a Court Display line shows it, since Quickstart I and II can share one booking.
- **Layout:** a wide modal with columns Class, Courts, Time and Duration. Classes have no group heading; Birthday Parties keeps its heading when there are any. A class name too long for its column ends in "...", with the full name on hover; a phone uses the program's Short Name with the full level ("APD - Big Dog"), falling back as the Full Schedule does (Medium Name, then Name), and wraps if it is still too long. On a phone, courts and time go under the class name and Duration stays at the right.
- **Duration:** "90 min" and a pencil are one link, gray until the class is ticked. Clicking it swaps the 90 for an input ("[90] of 90 min"); Enter or leaving the input turns it back into a link, which reads "20 of 90 min" for part of a class. A class already logged can be changed the same way; a processed one can't. Whole minutes from 1 to the class length; blank means the full class. More than the class length is refused: extra time goes in Other Teaching.
- **Part of a class:** the grid and the report show "20" with "of 90" under it. The row stores both numbers, so accounting can see it was partial even after the booking changes. A note is optional.
- Classes moved inside for rain are listed once, by the indoor booking.
- **Unteach:** the same modal shows logged classes ticked. Unticking one removes its row, after a confirm that names it and any note that goes with it. Processed ones are disabled.
- **Employees grid:** "+ Add Teaching" is the same modal with a date picker for any past date. The calendar stops at today, and a typed future date shows "Can only record classes that have already happened." in red. "+ Other Teaching" takes date, time, minutes (up to 720) and note, and its class reads "Other". A row's menu has Edit, Add Note and Delete.
- Each row keeps its own copy of the class name, court and time. Deleting or changing the booking later doesn't change it. The grid shows a party's hosts and courts under its name.

### Stringing
- **Strung a Racquet** logs today (Employees' "+ Add Racquet" is the same dialog with a date, for a past day): Player (the booking dialog's member and guest search), Racquet, String, Tension, Note ("e.g. pre-existing conditions, stringing options").
- **String** is a searchable picker of the Pro Shop's Strings group, up to two for a hybrid, and accepts a typed name. The row stores names, so renaming or deleting a string changes nothing already logged.
- **Tension** is a number in pounds, 30 to 70, with up to one decimal, shown as "55.0" (Terry, 2026-12-21). A hybrid gets a second, optional tension.

### Accounting
- New role `Accounting`. Admin can do everything it can.
- `/admin/accounting` lists three pages: **Teaching Hours**, **Desk Hours**, **Racquets Strung**. Each opens on Last Week. Filters: Staff (blank is all, or pick several) and Period (This Week, Last Week, Custom with two dates). Weeks run Monday to Sunday, as in the Bookings report. 50 rows a page.
- **Include Processed** is off by default. It applies on Show: a row processed after that stays listed, through paging and reloads, until Show runs again.
- **Teaching Hours** shows Minutes and Hours (to two decimals). Its total adds the minutes, then converts once, so three 20-minute classes are 1.00, not 0.99. The CSV has Minutes, Class Minutes, Hours and a party's hosts.
- Each, and each person's own log, shows total rows (with how many are not processed or still open), hours or racquets, and the dates, for the whole filter, not just the page. **Download CSV** gives every row of the filter.
- Rows edit in place. The Processed column is a check: green on, gray off; a click toggles it.
- **Make All Processed** is enabled once a filter has run and has unprocessed rows. Its confirm reads "Mark all 137 rows across 3 pages as processed?" If rows changed since the page loaded, it refuses and reloads with the new count.
- Accounting edits any row, processed or not, and can delete an unprocessed one. It can't add a row for someone else.
- Desk shifts with no Time Out can't be processed. Make All Processed skips them and says how many.

### Private lessons on the Teaching Hours report
- They come from bookings that have ended, matched by instructor. Only minutes (up to the lesson's length) and the note can be edited there; anything else is corrected on the booking.
- **Processed for privates:** marking one saves a Teaching row copied from the booking, so a later booking change can't alter what was paid. Unmarking deletes that copy, so a lesson is never edited but unprocessed. This gives all three kinds the same check and the same Make All Processed.
- A pro with no staff entry still appears under their pro name. A lesson with no instructor appears as "No Instructor" and can be processed.

## Data
Three new tables, live only: they are never in a Seasonal Maintenance draft (`BrochureDrafts.Tables`).

All three have: `Id`, `StaffEmail`, `StaffName` (as logged), `Date`, `ProcessedAt`, `ProcessedBy`, `CreatedAt`, `UpdatedAt`, `UpdatedBy`.

| Table | Other columns |
|---|---|
| `TeachingEntry` | `Kind` (Class, Party, Private, Other), `BookingId` (null for Other; set null when the booking is deleted), `ClassName`, `LevelName`, `Courts`, `Start`, `Minutes`, `ClassMinutes` (the full length; null for Other; added in step 3), `Players` (a party's hosts, or a private's students), `Note` |
| `DeskShift` | `TimeIn`, `TimeOut` (null while open) |
| `StringingEntry` | `MemberId`, `PlayerName`, `Racquet`, `String1`, `String2`, `Tension1`, `Tension2`, `Note` |

- Unique: `StaffEmail` + `BookingId` on `TeachingEntry`; one open shift per `StaffEmail` on `DeskShift`.
- `StaffEmail` is the key because staff live in appsettings, not a table. Changing someone's sign-in email would separate them from their old rows; note this in How-It-Works.
- A private with no staff entry stores the pro's slug as `StaffEmail`.
- Merging a member moves their `StringingEntry` rows, as it does their bookings.
- Hours are stored as minutes, so there is no rounding in totals.
- New tables reach a database only through a re-import (`EnsureCreated`). If the live site has data to keep by then, add them at startup the way `DataValueSchema` adds columns.

## Access
- `StaffRole.Accounting`, added to `StaffPolicies`, the 403 page's role list and Yuki's entry in `appsettings.Azure.PROD.json`.
- `StaffMember.Shared` (true on "Front desk"): hides Employee Records and refuses the Employees pages.
- `/admin/employees` opens for any staff sign-in that isn't shared, whatever its roles. `/admin/accounting` opens for Accounting and Admin.
- The dashboard opens for every staff sign-in, so pros (Bookings only) see Members, Employees and little else. Dashboard content that needs the Content role stays hidden from them, and its Current Season save is refused.
- Staff Menu gets an **Employee Records** section: Start or End Desk Shift, Classes Taught, Strung a Racquet.

## Steps
Each step ends with a walkthrough and waits for Terry's approval.

| # | Step | Model |
|---|---|---|
| 1 | (Approved 2026-12-21) **Prototype** `.vscode/Prototypes/staff-hours.html`: three grids, the Staff Menu modals (a clock switch for rounding and a forgotten shift), and the accounting report with paging, toggle and Make All Processed. Desktop and phone. | Opus |
| 2 | (Approved 2026-12-21) **Tables, access and Desk:** the three tables, the role, `Shared`, Employees on the dashboard, the Desk grid, Start and End Desk Shift. Sets the row-saves-itself pattern (new entry in RTC-05). | Opus |
| 3 | (Approved 2026-12-21) **Teaching:** the class list by date, the modal in both places, Other Teaching. Also links the Teaching row on `/admin/employees`. | Opus |
| 4 | (Approved 2026-12-22) **Stringing:** grid and modal on step 2's pattern, the two-string picker, member merge. | Sonnet |
| 5 | (Approved 2026-12-27) **Accounting:** the Desk and Stringing reports, then Teaching Hours with privates; CSV, Processed, Make All Processed. | Sonnet, Opus for privates |
| 6 | (Approved 2026-12-27) **Sample hours and docs:** the Sample import, How-It-Works, RTC-03, RTC-05, RTC-07. | Sonnet |

### Sample hours (step 6)
- The snapshot's classes start 2027-01-03, so the Sample import copies classes back to Monday two weeks ago and adds two parties. Sample private lessons already go 30 days back. Create Snapshot leaves the copied classes out.
- For the staff in the PROD settings, over those two weeks: classes and parties taught, some with two pros; desk shifts, including two in a day and one left open; stringing with hybrids, typed strings and guests. Enough rows for more than one page, with part of the older week Processed.

## Checks
- Rounding: 8:07 starts at 8:00 and 8:08 at 8:15; 4:59 ends at 4:45.
- A second open shift, an overlap, 8:10, a future date and another person's row id are each refused by the server.
- Editing or deleting a Processed row as the employee is refused even when the page was loaded before accounting processed it.
- Deleting a logged class's booking leaves the row unchanged.
- The CSV's rows and total match the report's across pages, privates included.
- Pro with Bookings only, Accounting only, and Front desk: each sees only what Access says.
