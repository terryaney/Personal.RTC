# RTC-18: simplify history, deletes, series and scheduling (build plan)

Written 2026-12-05 from the RTC-17 discussion with Terry. It replaces RTC-17's proposals and RTC-16 Part C. RTC-00's rules apply: work on `main`, no branches, no en or em dashes, Terry's code-comment rule, stop the preview server before ending a turn. Memory applies.

**Goal:** less code, a simpler database and fewer screens for staff with low to moderate tech skills. Features nobody will use go now; they can come back if a need shows up.

**Status:** built and committed (`d506bee`, `4568bea`); Terry's review notes were acted on, and step D filed the final decisions in RTC-01, 03, 04, 05, 07, 10, 11 and 12 (2026-12-07). Those plans are current; where this file differs (decision 17's Date box, the slim past edit, Record Who Showed Up's two-day window), they win.

## Orchestrator
One orchestrator session runs this plan: **Opus at medium effort**. It writes no feature code itself.
- Start each step as its own session in this checkout (no worktree; Terry stays on `main`), with the model in the step table. Brief: "Build RTC-18 step X. Read RTC-18 'Start here' and step X."
- Run steps in the table's order. Start two at once only where the table's "Can run with" allows it.
- When a step's session reports done, check it before starting the next:
  - Read its diff against the step's "done when".
  - Run the build.
  - Confirm Build notes and the step table were updated.
  
  Send fixes back to the same session, not a new one.
- Answer build sessions' questions from this plan. Ask Terry only what the plan doesn't settle.
- At **Review 1** and **Review 2**, stop. Tell Terry what to check in the preview, as RTC-08 "Waiting on you" items, and wait for his notes. No commits unless Terry asks.
- Before ending any turn, make sure no preview server is left running.

## Start here (for each build session)
- Read this file. Read other plans only where a step's **Read:** names them; RTC-03, 04, 05 and 07 are large, so list headings first and view only the named sections.
- `git status` first. If another step's work is uncommitted, check this file's step table to see whether it is finished before touching shared files.
- The database is disposable. Schema changes go in the models and `RtcDbContext.cs`, then `tools/Rtc.Import` rebuilds the database (`EnsureCreated`, no migrations). Update the importer and `tools/Rtc.VerifyMembers` in the same step as any model change.
- Build with no warnings before marking a step done. Preview only where the step says so; stop the preview server before the turn ends.
- When a step is finished, tick it in the step table, add one line under "Build notes" (what changed, anything surprising), and update RTC-08 "Start here".
- Questions go to the parent session (SendMessage), not AskUserQuestion.

## Decisions (Terry, 2026-12-05)

### History
1. Remove content history site-wide: the `ContentHistory` table, `ContentHistoryWriter`, `HistoryLabels`, `HistoryOwners`, the `EditsTable`, `EditsColumn` and `Markdown` history attributes, Admin > History, Members History, every View History link and every Restore.
2. Drafts keep working as now. They compare and copy tables and never used history to decide what to apply. Only the draft's history copy at Apply and the Admin home "last changed at, by" line go (`BrochureDrafts.LastChangeAsync`, `DraftLast`).
3. Saves still say "Nothing changed" when nothing changed (the brochure checklist depends on it). Replace `ContentHistoryWriter.NothingChanged` with a small shared helper based on `ChangeTracker.HasChanges()`.

### Soft delete
4. Keep `IsDeleted` only on rows that bookings point at: `SiteProgram`, `PctGroup`, `Event`, `CourtRate` (through `BookingPlayer.CourtRateId`). Everything else hard deletes, with the refusals in decisions 29 and 30.
5. Kept soft deletes are a hidden flag only. There is no Restore.

### PCT groups
6. Replace `PctGroup.MemberIds` (a JSON list) with a `PctGroupMember` table (`PctGroupId`, `MemberId`, unique together, cascade from the group). Member Merge moves the rows instead of rewriting JSON.

### Other stored data
7. JSON stays for small nested lists saved as one unit with their parent: program levels and schedules, court rate windows. Tables stay for data looked up by date or pointed at: `SeasonHours`, `SiteException`.
8. RTC-08 "Next from Claude" item 3, weekly hours as JSON, is dropped. Its only purpose was History.

### Bookings
9. Every booking delete is a hard delete. Segments, slots and players cascade. A series row is removed once it has no bookings left. `Booking.CancelledAt` goes. Past days stay Admin only.
10. Upcoming bookings delete with no extra warning. A past booking with Paid, ball machine payment or drop-in names gets a warning in the delete confirm, naming what will be lost.
11. **Booking audit table**, written on delete and on charge reductions only. Nothing reads it yet. See "BookingAudit" below.
12. Reschedule (the button on Seasons' outside-hours table, which opens the booking dialog with a Date box) changes the original booking's date, time and courts in place instead of booking again and cancelling. Drag and drop already moves in place, same day only. No audit row for a move.
13. Bookings CSV loses its "Cancelled" rows (RTC-10 question 18 is updated to say so).

### Series
14. A series is just `SeriesId` on each booking, with no rules hanging off it: no exception flag (`IsException`), no splitting, no Until editing, no "fill in gaps".
15. Repeat Weekly and Until stay when creating a booking. To extend, staff book the next week with Repeat Until. No "extend until" feature.
16. The calendar chip's pencil (decision 19) on a series booking opens a menu: **Edit This One** or **Edit This and All That Follow**. The modal title names the scope. The scope radios, their callout and the unselected-state validation are removed.
17. **Edit This One** edits everything a single booking can, including the date (step B5). **Edit This and All That Follow** shows only Court Display and Desk Notes and applies them to this and every later booking with the same `SeriesId`.
18. Series bookings can't be dragged. Single bookings drag as today. The conflict confirm modals for series moves and edits are removed. To move a class for the rest of a session, staff delete from here forward and book a new series.

### Calendar chips and delete
19. Clicking a chip no longer opens Edit; the grab cursor means move only. A pencil icon on each chip opens Edit (or the series menu). The trash icon on chips and the separate delete confirm modals are removed.
20. Delete lives in the edit modal. Clicking its trash icon shows an inline confirm and disables everything else in the modal; only the confirm's buttons work. Esc closes the confirm back to the edit form. The confirm restates the scope ("this booking", or "N bookings from 2/6/2027") and has a **Reason** box with placeholder "(optional)", focused on open. Reason goes to the audit row.

### Drop-ins
21. Players are stored per booking, so each class date has its own drop-in names.
22. Chips for class bookings whose program records drop-in names get a second icon next to the pencil: a people icon, tooltip "Record Who Showed Up". It opens a slim modal: title with the class name and instructor, the player picker, Save. Staff can use it on the class day and the day after; Admin on any day.
23. Creating a drop-in class series shows no player picker.

### Schedule Session (replaces Auto Schedule)
24. The program `...` menu's **Schedule** becomes **Schedule Session**: pick Schedule, Level and Session; the modal restates the session's date ranges and skips; pick courts.
25. Saving is refused when that class choice already has any booking inside the session's ranges ("Delete those bookings first").
26. If some dates conflict, list them and ask to confirm booking the rest. After booking, show the conflict dates to book by hand, in a list staff can copy or print; skips are restated for information only.
27. A schedule without sessions (From and Through) is treated as one session. Special days book as today (RTC-16 Part B).
28. Removed: the Complete, Remaining and Previously Skipped states, retries, `BookingSeries.PlannedCourts` and `SkippedDates`, Save Start Date, the `SpecialDayStart` table and RTC-16 Part C.

### Media, documents and membership dues (D1, Terry 2026-12-06)
29. `MembershipDue` hard deletes, and deleting one is refused while any membership uses it ("Move its members to another membership first"). A "Move To" action is recorded in RTC-11 for later.
30. `MediaFile` and `Document` hard delete, and deleting either is refused while any site has a brochure draft open ("Deleting is off while a brochure draft is open"). Drafts last hours to days.
31. Outside a draft, deleting an image or document that's in use behaves as the soft delete does on screen today:
    - The image's Photo list entries are deleted.
    - `Site.PhotoId`, `Pro.PhotoId`, `EventOccurrence.ImageId`, `EventOccurrence.EntryFormDocumentId` and `Site.BrochureDocumentId` that point at it become null.
    - The file on disk is deleted.

## BookingAudit
| Column | Type | Notes |
|---|---|---|
| Id | int | |
| SiteId | int | |
| Action | text | `Deleted` or `ChargeReduced` |
| ByClosure | bool | Deleted by a closure (Closed over bookings, Cancel All outside open hours) |
| ActionAt | datetime | Same clock as other stamps |
| Account | text | Staff name and email, as text |
| Reason | text, null | From the delete confirm; a closure fills in the closure's name |
| Date | date | The booking's date; a series delete's first date |
| ThroughDate | date, null | A series delete's last date |
| Start, End | time | |
| Courts | text | "3, 4" |
| Type | text | As the Bookings CSV shows it |
| GroupProgramInstructor | text | As the Bookings CSV's column |
| Details | JSON | A typed record per kind, named by its `Kind` (Terry, 2026-12-06: JSON so it can be queried later, like the hours columns). See below |

No `BookingId`, `SeriesId` or foreign keys: the row must outlive everything it describes.

**Details** (`BookingAuditDetails` in `Data/Models/BookingAudit.cs`, stored as JSON; SQLite's `json_extract` reads it):
- **Deleted, one booking** (`DeletedBooking`): `Players` (each `Name`, `MemberOrGuest`, `RateType` as the Bookings CSV's Rate Type, `Paid` "Cash", "Credit" or left out), `BallMachines` (0 or 1), `BallMachinePaid` (left out when not paid or not charged).
  `{"Kind":"DeletedBooking","Players":[{"Name":"Outdoor Only","MemberOrGuest":"Guest","RateType":"Court Time","Paid":"Cash"}],"BallMachines":0}`
- **Deleted, series scope** (`DeletedSeries`): one row for the whole delete: `Count`, `First`, `Last`, the distinct `Players` (`Name`, `MemberOrGuest`), total `BallMachines`. Courts are in the Courts column. No fees; they can be recalculated.
  `{"Kind":"DeletedSeries","Count":3,"First":"2026-12-13","Last":"2026-12-27","Players":[],"BallMachines":0}`
- **ChargeReduced** (`ChargeReduced`): one row per save, `Reductions` listing each one with its `Kind`, `Player` (left out for the ball machine), `Before` and `After` (left out when removed or unchecked):
  - `FeeWaived`: guest fee waived ("$15" to "$0")
  - `OverrideAdded`, `OverrideLowered`: a Custom rate price added or lowered ("Court Time $24/hr" to "Custom $15/hr")
  - `PlayerRemoved`: Before is their rate and price
  - `RateCheaper`: rate type changed to a cheaper rate
  - `BallMachineRemoved`: Before is the machine fee
  - `PaidUnchecked`: Before is "Cash" or "Credit"; no Player for the ball machine's payment
  
  `{"Kind":"ChargeReduced","Reductions":[{"Kind":"FeeWaived","Player":"Outdoor Only","Before":"$15","After":"$0"},{"Kind":"PaidUnchecked","Player":"Outdoor Only","Before":"Cash"}]}`
  
  Adding players or raising a charge writes nothing.

## Steps

Model guide: **Opus high** for steps with subtle rules or many interacting paths; **Sonnet high** for well specified UI and refactors; **Sonnet medium** or **Haiku** for mechanical edits and docs.

| Step | What | Model | Depends on | Can run with | Done |
|---|---|---|---|---|---|
| S1 | Remove history site-wide | Sonnet high | none | none | Done |
| S2 | Soft delete trim and `PctGroupMember` | Sonnet high | S1 | none | Done |
| B1 | Hard delete bookings, BookingAudit, Reschedule in place | Opus high | S2 | none | Done |
| B2 | Series simplification and the series menu | Opus high | B1 | none | Done |
| **Review 1** | Terry checks S1 to B2 | | | | |
| A1 | Schedule Session | Opus high | B2 | B3, B4 | Done |
| B3 | Chip pencil and inline delete confirm | Sonnet high | B2 | A1 | Done |
| B4 | Record Who Showed Up | Sonnet high | B3 | A1 | Done |
| B5 | Date in Edit This One | Sonnet high | B4 | none | Done |
| **Review 2** | Terry checks A1 to B5 | | | | |
| D | File decisions in the plans | Sonnet medium | Review 2 | none | Done |

S1 to B2 run one at a time: each touches `RtcDbContext.cs`, the importer and many editors. A1 and the B3 to B4 chain don't share files: A1 is in `Pages/Admin/Programs` and `Scripts/admin`, B3 and B4 are in `Pages/Courts` and `Scripts/rtc`. A1 owns any model change in that window; if B3 or B4 needs one, it waits for A1.

### S1: remove history site-wide
**Read:** RTC-12 (how Apply works), RTC-03 headings mentioning History.
- Find every use: `rg -l "ContentHistory|HistoryOwner|HistoryLabels|EditsTable|EditsColumn|MarkdownAttribute|View History|Restore" src tools`. About 48 files today.
- Remove the model, the `DbSet` and the table; Admin > History (`Pages/Admin/History`); Members History; every View History and Restore link, handler and route; the history writes in each editor and in `BrochureChanges.ApplyAsync`; booking history (`Courts/Services/BookingHistory.cs` and its callers, including `CloseNow.cs`).
- `BrochureDrafts`: drop `ContentHistory` from the id sequence loop in `CreateAsync`, the history copy in `ApplyAsync`, and `LastChangeAsync`. Remove `DraftLast` and its display on Admin home.
- `ChecklistEditsFilter`: replace `ContentHistoryWriter.NothingChanged` with the new helper (decision 3). The `HistoryOwners.HistoryPage` branch goes. Check `Seasons.IndexModel.IsExceptionHistory` and drop it if it only served history.
- Every editor that showed "Nothing changed" still does.
- **Done when:** the build is clean, `rg` finds no history leftovers, the importer rebuilds the database, a brochure draft can be created, edited, checked off on the checklist and applied, and an unchanged save still says "Nothing changed". Preview: one editor, one draft apply.

### S2: soft delete trim and PctGroupMember
**Read:** RTC-07 sections for the tables below.
- Remove `IsDeleted` from `Pro`, `PriceGroup`, `PriceItem`, `Update`, `EventOccurrence`, `SiteException`, and their filtered unique indexes (`HasFilter( "IsDeleted = 0" )` becomes no filter). Deletes on their editors become hard deletes.
- For each, check what points at it first:
  - `Photo.PriceGroupId`, `Photo.UpdateId`, `MediaFile.EventOccurrenceId`, `Update.EventOccurrenceId`.
  - Program JSON that names a pro.
  - Cascade, null out or refuse, whichever matches what the soft delete did on screen. Note each choice in Build notes.
- `BrochureDrafts.Tables`: set `SoftDeletes` false for `PriceGroup` and `PriceItem`. Apply already deletes rows missing from the draft.
- `PctGroupMember` (decision 6): model, `RtcDbContext`, importer, PCT Groups editor, every reader of `MemberIds` (`rg MemberIds`), Member Merge.
- Remove `IsDeleted` from `MediaFile`, `Document` and `MembershipDue` per decisions 29 to 31. `BrochureDrafts.SyncMediaFilesAsync` no longer needs its "deleted image goes inactive" SQL; `MembershipDue`'s `SoftDeletes` in `BrochureDrafts.Tables` becomes false. Memberships live only in live, so the in-use check for a due edited in a draft reads live's memberships.
- **Done when:**
  - The build is clean and the importer rebuilds.
  - Each changed editor deletes a row, and the public pages still render.
  - A draft with a deleted price item applies.
  - A PCT group's members save and survive a member merge.
  - Deleting a membership due in use is refused.
  - Media and document deletes are refused while a draft is open, and work otherwise.
  
  Preview: Pro Shop, PCT Groups, Media.

### B1: hard delete bookings, BookingAudit, Reschedule in place
**Read:** RTC-04 cancellation and delete rules, RTC-07 `Booking`, RTC-17 section 7.2 (the list of cancel paths).
- Add `BookingAudit` as specified above.
- Remove `Booking.CancelledAt` and every `CancelledAt == null` filter. Each path that cancels today deletes and writes a `Deleted` row:
  - the dialog delete
  - Cancel All outside open hours (`Seasons/Services/OutsideHours.cs`, `ByClosure`)
  - Closed over existing bookings (`BookingClose.cs`, `CloseNow.cs`, `ByClosure`; build the player emails before deleting)
  - "Cancel Original Bookings" for conflicts
  - "Delete this and all that follow" (one row for the whole delete)
- Remove the series row when its last booking goes. Handle `RainFromBookingId`: set it to null on delete.
- `ChargeReduced`: compare before and after in `BookingSave` for the reductions listed under BookingAudit; one row per save.
- Past booking warning (decision 10) in the delete path; the UI part lands in B3, so B1 returns the facts B3 shows.
- Reschedule: update the original booking's date, time, courts and slots in place, with the same checks as today.
- Bookings CSV: drop the cancelled rows and the "Cancelled" status.
- Auto Schedule's reads of cancelled bookings go (A1 replaces the rest).
- **Done when:** the build is clean; deleting a single booking, a series from a date, and bookings under a closure each remove the rows and write one correct audit row (check with a query); waiving a guest fee writes `ChargeReduced`; Reschedule keeps the booking id. Preview: Courts.

### B2: series simplification and the series menu
**Read:** RTC-04 series rules, RTC-05 booking dialog pattern, RTC-17 section 3 "Changing a date".
- Remove `IsException`, series splitting, Until editing on an existing series, the scope radios with their callout and validation, and the series conflict confirm modals.
- Series menu (decision 16) with the two scopes; the modal title names the scope.
- Edit This and All That Follow shows Court Display and Desk Notes only (decision 17).
- Drag: refuse series bookings in `court-drag.ts` and the server move (`BookingMove.cs`).
- Delete in the modal uses the menu's scope. B3 builds the inline confirm; until then the existing confirm states the scope.
- **Done when:** the build is clean; both scopes save correctly; a series booking can't be dragged and a single one still can. Preview: Courts.

### A1: Schedule Session
**Read:** RTC-04 "Auto Schedule from a program", RTC-16 Part B (special days), RTC-05 patterns for the program dialogs.
- Rework `Pages/Admin/Programs/Services/AutoSchedule.cs`, `Index.cshtml.cs`, `_AutoSchedule.cshtml`, `_AutoScheduleAvailability.cshtml` and `Scripts/admin/program-auto-schedule.ts` to decisions 24 to 28. Rename the menu item and modal to Schedule Session.
- Remove `SpecialDayStart` (model, table, importer), `PlannedCourts`, `SkippedDates`, and the state, retry and start date code.
- Each weekly time slot still gets its own series, as today.
- **Done when:** the build is clean, the importer rebuilds, a session schedules once and a second try is refused, conflicts are listed and the rest book, and a special day books as before. Preview: Programs.

### B3: chip pencil and inline delete confirm
**Read:** RTC-05 booking dialog and confirm patterns.
- Decisions 19 and 20, plus the past booking warning from B1 inside the confirm.
- Remove the chip click handler for opening Edit, the chip trash icon, and the separate booking and series delete modals.
- **Done when:** the pencil opens Edit (or the series menu); the grab cursor only drags; the inline confirm disables the rest of the modal; Esc returns to the form; the Reason box has focus and its text reaches the audit row. Preview: Courts, including phone width.

### B4: Record Who Showed Up
- Decisions 22 and 23. The server enforces the day rule (class day or the day after for staff; any day for Admin), not only the UI.
- **Done when:** the icon shows only on drop-in class chips; names save to that date's booking only; staff are refused two days later; a new drop-in series shows no player picker. Preview: Courts.

### B5: date in Edit This One
**Read:** RTC-17 section 4.
- Add the Date box to Edit Booking for single bookings and Edit This One, reusing Reschedule's in-place move and checks (B1). Past dates are refused for staff, as for other past day edits.
- If Reschedule's own dialog is now redundant, fold it in and note it in Build notes.
- **Done when:** moving one booking, and one date of a series, to another day keeps its id, players and series, and refuses a court that's taken. Preview: Courts.

### D: file the decisions
- RTC-04: cancellation, series, delete and Reschedule rules, Reports' cancelled count, Auto Schedule becoming Schedule Session, closures deleting.
- RTC-05: patterns changed by B2 to B4 (series menu, inline delete confirm, chip icons).
- RTC-07: removed tables and columns, `BookingAudit`, `PctGroupMember`, the soft delete list.
- RTC-03 and RTC-12: no History or Restore; drafts apply without history.
- RTC-10: question 18 now says deletions keep only an audit row; add the back-to-back classes question if it isn't there.
- RTC-11: add "Membership due Move To" (decision 29); remove "Audit delete functionality" and "Series gaps" or mark them superseded; "Booking history page" becomes "BookingAudit report, if needed".
- RTC-16: Part C superseded by RTC-18. RTC-17: superseded by RTC-18 (keep it as the record).
- RTC-08: remove item 3 (Terry approved, decision 8); mark the "how good is our scheduling" note answered by this plan; update "Start here".

## Build notes
(One line per finished step.)
- **S1 (2026-12-06):** history is gone (table, writer, labels, owners, attributes, Admin > History, Members History, every View History and Restore, booking history; `BookingHistory.cs` became `BookingParts.cs` with only the text and load helpers). `SaveChanges.Any( db )` and `SaveChanges.NothingChanged` replace `ContentHistoryWriter`. Surprises: every list page's "Last Updated" column and the Admin home's Live/Draft line were read from `ContentHistory`, so they went too; `MemberEdits` and `ProgramText.Describe` only fed history and were deleted; Member, Merge and Seasons exception history helpers went with them. Build is clean (Rtc.Web, Import, VerifyMembers); checked in the preview: unchanged save says Nothing changed, a draft edit, checklist tick and Apply work.
- **S2 (2026-12-06):** `IsDeleted` is gone from `Pro`, `PriceGroup`, `PriceItem`, `Update`, `EventOccurrence`, `SiteException`, `MediaFile`, `Document` and `MembershipDue` (filtered unique indexes are plain unique); those deletes are hard deletes. `PctGroup.MemberIds` became the `PctGroupMember` table (own `Id` keeps the order staff added them); the editor, list, Member save check, importer and Member Merge (moves a guest's rows, drops one the target already has) use it. Choices: **cascade** `PriceGroup` to its items and Service photos, `Update` to its photos, `EventOccurrence` to its gallery images (their files are deleted too); an occurrence's promotions are deleted with it. **Null out** (database `SET NULL`) `Site.PhotoId`, `Pro.PhotoId`, `EventOccurrence.ImageId` when a `MediaFile` is deleted and `Site.BrochureDocumentId`, `EventOccurrence.EntryFormDocumentId` when a `Document` is deleted; a deleted image's `Photo` entries cascade, and the files on disk go. **Refuse** deleting an image, a document, or an occurrence with gallery images while any draft file exists (`BrochureDrafts.AnyOpen`), and deleting a `MembershipDue` that any live membership uses (a due edited in a draft checks live's memberships; Apply also refuses if a deleted due still has members). `Pro` and `SiteException` have nothing pointing at them (programs hold instructors as text). `BrochureDrafts.Tables` `SoftDeletes` is now true only for `CourtRate`; `SyncMediaFilesAsync` lost its inactive SQL. Surprises: decision 31 clears an image or document that a field uses, where today's soft delete refused, so the Delete tooltip and the old "used as" refusal are gone and the confirm text lists every use it will clear; `BookingVisits` had raw SQL on `SiteException.IsDeleted`. Build is clean (Rtc.Web, Import, VerifyMembers); the importer rebuilt the database. Preview checked: Pro Shop group and item, Pro, due in use (refused) and unused due in a draft (applied), image used by a pro, document used by an occurrence, occurrence with gallery, delete refused with a draft open, a draft with a deleted price group applied, PCT group member edit. VerifyMembers' merge and PCT checks pass; I removed its Member History check (S1 left it), and its Auto Schedule check ("Open Times starts on the first missing class", line 253) fails, which Auto Schedule's A1 rework replaces; I did not check whether it failed before S2.
- **B1 (2026-12-06):** `Booking.CancelledAt` and every filter on it are gone; every cancel path hard deletes through `BookingAudits.RemoveAsync` (segments, slots and players cascade, a series left with no bookings is removed, `RainFromBookingId` is database `SET NULL`) and adds a `BookingAudit` row: the dialog delete (`DeleteInput.Reason`, which B3 sends), "Delete this and all that follow" (one row with `ThroughDate`), Outside Hours Cancel and Cancel All (`ByClosure`, Reason is the exception's or season's name; I counted the per-row Cancel there as a closure too), Closed over bookings (`ByClosure`, Reason is the Closed booking's reason; its emails and Booking Saved facts are built before deleting), "Cancel Original Bookings" (one row each, "Conflicted with a change to all that follow") and a shorter Until (one series row, "Until moved earlier"). `Account` is "Name (email)" from the sign-in, passed as an optional `account`. `ChargeReduced` compares the dialog's booking before and after in `SaveAsync` (later series dates aren't compared; B2 limits them to Court Display and Desk Notes); a Custom rate price is the "override"; a machine fee dropped because a member joined isn't a reduction. Past booking warning: `Editing.Loses` and `LosesFollowing` (null for upcoming) carry the lines B3 shows. Reschedule (`Input.Replaces`) now edits the original in place with the new date, keeping its id, players, kept prices and series (a series date becomes an exception until B2); Booking Saved says "Moved From"; the dialog heading still reads "Book Again". Bookings CSV lost "Cancelled", Members Activity lost its Cancelled chip, Auto Schedule's `ClassBooking.Cancelled` went. Surprises: `CloseNow` never cancelled bookings, so nothing changed there. VerifyMembers gained `BookingAuditChecksAsync` (single, series and closure deletes, ChargeReduced, rain link, Reschedule id) and lost its cancelled seeds; the known Open Times check still fails, and with only it muted every later check passes, including Auto Schedule's delete and rerun. Build is clean (Rtc.Web, Import, VerifyMembers); the importer rebuilt the database. Preview: Reschedule moved demo booking 810 to Dec 8 keeping its id, and the dialog delete removed it with one correct audit row.
- **B2 (2026-12-06):** `Booking.IsException` is gone, with series splitting, Until on an existing series, the "Conflicts" Leave/Cancel choice (`BookingRepeat.Conflicts`, `Check.Conflicts`, `Check.Cancelled`, `Input.Conflicts`) and both "Until moved earlier" and "Conflicted with a change to all that follow" audit paths. A clicked series chip opens a small menu (`data-series-menu` in `_BookingDialog.cshtml`, placed under the chip's open button by `booking-dialog.ts`; chips carry `data-open-series`): **Edit This One** opens the full dialog, titled "Edit This One", and the date stays in its series (Reschedule of a series date no longer marks anything); **Edit This and All That Follow**, titled so, shows only Court Display and Desk Notes and saves through `BookingSave.SaveFollowingAsync`, which sets them on this and every later date with the same `SeriesId` (Court Display only when the opened booking and the later one are Class / Program) and leaves the series rule alone. The series callout and its scope radios are gone; a missing scope is Edit This One. Delete in the modal uses the opened scope, and its confirm now states it ("This booking, ..." or "N bookings from 12/6/2026 (...)", from `Editing.SeriesCount`, which replaced `SeriesUntil`); the chip trash's quick delete modal keeps its radios until B3 removes it. Drag: `CourtSchedule` marks no series block draggable, `BookingMove` refuses a series booking, and its `Input` lost `Scope` and `Conflicts`; the Move modal lost its series note and conflicts picker. Payment Needed's Open Booking opens a series date as Edit This One. Auto Schedule lost its `IsException` reads only (A1 reworks the rest); `BookingClose` no longer marks shortened series dates. Surprise: the menu inherited `.rtc-pick-menu`'s 100% min width and needed its own. VerifyMembers gained checks for both scopes, a refused series drag and a single drag; DropInChecks now takes roll with Edit This One. With the known Open Times check muted, one more Auto Schedule check fails: "preserves a one-off changed to a private lesson" (line 382), because a series date changed to another type no longer counts as the class's date; A1 replaces that logic, and every check after it passes. Build is clean (Rtc.Web, Import, VerifyMembers); the importer rebuilt the database. Preview: Boot Camp's menu, Edit This and All That Follow saved Court Display and Desk Notes ("Changed this date and the one that follows."), its delete confirm read "2 bookings from 12/6/2026", Edit This One opened the full form, and series chips aren't draggable while singles are. Follow-up: while the series menu is open, a press outside it only closes the menu (window capture listeners swallow that pointerdown and click, so no New Booking, chip or drag starts), and Esc still closes it.
- **A1 (2026-12-06):** the program `...` menu's **Schedule Session** lists the schedule and level choices (special days apart) with no states; the modal, titled Schedule Session, adds a **Session** picker of the schedule's upcoming sessions (a schedule without sessions keeps From and Through as one session), restates that session's dates, skips and times, then Courts and the first class's Full Schedule. It refuses while the choice has any booking from today on inside the session's ranges (same program, schedule, level and special key; "This class already has N bookings in this session, starting ... Delete those bookings first."), in the preview and on save. Conflicts are listed first; **Book the Rest** books the free dates, then lists the conflicts under **Book These by Hand** with Copy and Print, and restates the session's skips. Each weekly time slot gets a new series spanning its booked dates; no series when a slot books nothing. Removed: `SpecialDayStart` (model, table), `BookingSeries.PlannedCourts`, `SkippedDates` and `SeriesCourt`, the Remaining, Previously Skipped and Complete states, retries and extending or recovering series, Save Start Date. Choices: past dates in the session don't refuse it, so staff can delete from today and schedule the rest; Session is picked in the modal, Schedule and Level in the menu. Surprise: `BookingSave.DeleteAsync` (Courts) cleared `SkippedDates`, so that one line went. VerifyMembers' Auto Schedule checks were rewritten for the new behavior (refusals, Book the Rest, From and Through, a fully blocked run, Quickstart, a series date changed to a private lesson, a series per time slot, a special day); all checks pass. Build is clean (Rtc.Web, Import, VerifyMembers); the importer rebuilt the database. Preview (B3's server on 5065): JD Advanced Saturday Match Play Session 2 refused (2 bookings), Session 3 booked 9; JD Beginners Session 3 booked 99, then refused; Advanced Beginner on all courts listed 99 conflicts and Book the Rest showed the Book These by Hand list (the pane blocks the clipboard, so Copy selected the list instead). Terry's change (same day): picking a session (including the one selected on open) checks this choice's bookings from today or the session's first date, whichever is later, with no end date, and any found replace Courts and Schedule with a callout listing them and the two ways on (book by hand on the Courts page, or delete them and run Schedule Session again), and Save refuses by the same rule; preview: JD Beginners Session 2 showed 22 future bookings with no Courts or Schedule, while Session 3 (after Session 2's last booking) showed Courts. Then: everything below the session picker sits in a disabled fieldset until a session is picked, and each session check (including the one at open) covers it with an overlay and a "Checking booking data..." chip (the `admin-chip` badge with Bootstrap's small spinner) until the result shows the callout or enables the inputs; preview with the fetch held confirmed the overlay at open and on change, then the callout for Session 2 and enabled Courts for Session 3.
- **B3 (2026-12-06):** a chip's title is plain text and a pencil button (`.rtc-bk-edit`, `data-open-booking`, `img/pencil.svg`) top right opens Edit or, on a series booking, the series menu; the chip trash, `data-book-delete`, the `#rtcBookDel` quick delete modal and its code are gone, and the grab cursor now sits on the draggable block itself (`court-drag.ts` ignores the pencil). The inline confirm (trash in Edit) locks the whole modal, Close X included (`lockForm`), focuses a **Reason** box ("(optional)", sent as `DeleteInput.Reason`, trimmed), restates the scope, and for a past booking lists `Editing.Loses` or `LosesFollowing`; Esc and Keep It return to the form. Surprise: the Reason box's `input` event triggered `syncForm`, which closed the confirm, so `[data-book-del]` joined its exclusion list. `View.Deletes` keeps its name but now only means drags. Build clean; preview checked: a chip body click does nothing, the pencil opens Edit and the series menu (phone width too), Esc returns to the form, a delete with a Reason wrote the audit row with that Reason. Not checked: the past booking warning list. Left alone: three Admin/Seasons doc comments still say "the Full Schedule's trash can".
- **B4 (2026-12-06):** drop-in class chips whose day the sign-in may record on (staff: the class day and the day after; Admin: any day) get a people icon (`.rtc-bk-names`, `data-open-names`, `img/people.svg`, `Block.Names` from `StaffBookings`' new `Item.DropIn`) beside the pencil; it opens the booking dialog with only the player picker, headed **Record Who Showed Up**, which saves through `BookingSave.RecordNamesAsync` (the old Attendance handler). The server enforces the day rule (`BookingDialog.CanRecord`: staff refused two days later and before the class day) and the names belong to that one booking. The old append-only past-day mode (`AppendOnly`, `AppendAttendanceAsync`, its disabled recorded rows) is gone: staff can now correct or remove names inside the window, and a past day outside it is read-only for staff as for other types. The main dialog no longer shows a player picker for a drop-in class, new or edited, so a new drop-in series shows none and `SaveAsync` leaves recorded names alone; Edit This and All That Follow never touched them. `Booking.IsDropIn` is the shared test. Choices: the class has no stored instructor (only private lessons do), so the modal's heading line is the class, courts, time and date; names can't be recorded on a future day except by Admin. VerifyMembers' DropInChecks were rewritten for all of this and pass. Build is clean (Rtc.Web, VerifyMembers). Preview: Boot Camp's icon opened the slim modal and saved a guest, the main Edit and a new Cardio-Tennis series showed no picker, Edit This One kept the names, phone width shows both icons. Not checked in the preview: the staff refusal (the preview sign-in is Admin; VerifyMembers covers it). Icons (Terry, 2026-12-06): the chip pencil (Font Awesome pen-to-square) and people icon (user-group), the trash and the cash and credit marks are `<symbol>`s in `Pages/Shared/_RtcIcons.cshtml` used as `<svg><use href="#rtc-i-..."/></svg>` (rtc.css no longer masks `img/*.svg`, and the inline bill and card strings in `booking-dialog.ts` reference the same symbols), and `pencil.svg`, `people.svg`, `trash.svg`, `pay-cash.svg` and `pay-credit.svg` are deleted; sizes and colors are unchanged, and the preview showed the chips, the Edit trash, the faded Paid bill and the cash and credit marks (the Payment Needed menu was checked with a copy of its markup, since no payment was due). Icons are one set: `_RtcIcons` always renders in `_AdminLayout`, and the admin-only duplicates (court, calendar, user, camera, pencil, trash) were deleted so admin points at the `rtc-i-*` symbols; the admin camera is now the solid one.
- **B5 (2026-12-06):** Edit Booking has a **Date** box (single bookings and Edit This One; hidden for new bookings, Edit This and All That Follow and Record Who Showed Up). Changing it reloads the dialog on that day (`?booking=id&date=`, `BookingDialog.LoadBookingAsync`'s `moveTo`), keeping the booking's start, length and courts where the day's hours fit, and the save (`Input.BookingId` with a different `Date`) moves it in place in `BookingSave.SaveAsync`: same id, players, series (the series' first and last dates widen if the date falls outside), the usual court, hours, rate and ball machine checks for the new day, and a Booking Saved "Moved From" line. A day already past is refused for everyone, as is one beyond the booking window; a taken court is refused with the usual message. **Reschedule's own dialog is folded in:** `Input.Replaces`, `LoadAgainAsync`, `View.Again`, the `again` query and the dialog's "Book Again" mode are gone; the Seasons outside-hours Reschedule button opens the same Edit dialog headed **Reschedule Booking** (trash hidden) and the table still redraws after the save. `Host` gained `Today` (the Date box's minimum). Terry's fix: changing the Date keeps every typed or picked value (start, length, type, program, players, rates, notes, display, ball machine) and always clears the courts, even back to the original date; the new day's hours, Start choices, free courts and rates reload, and a kept value that doesn't fit the new day (a start outside its hours) is left to the normal save checks. VerifyMembers: Reschedule's check now uses `BookingId` and new checks cover moving a series date (keeps id and series), a taken court and a past day; all checks pass. Build is clean (Rtc.Web, VerifyMembers). Preview: Edit on Courts moved a Reservation to Dec 9 on Court 4 (a taken Court 6 was refused first); Reschedule on the Seasons exception page moved booking 810 to Dec 12, was refused on busy days, and the table redrew. Preview after the fix: start, length, notes and ball machine changed, then the date: all kept, courts empty, and changing back to the original date still cleared them. Not checked: phone width, and Edit This One's Date on a series date in the preview (VerifyMembers covers it).
- **D (2026-12-07):** filed the final state, not the history: RTC-04 (series, edit, delete, past days with `StaffPastDays` = 4, ended bookings' locked fields, Reschedule as the only date change, no toasts, Schedule Session, roll call window, week strip, slice chips, reports without cancelled counts), RTC-05 (patterns 14 and 15 without history or soft delete, refusal and list-in-confirm wording, media delete, Schedule Session, slice chips, chip icons and inline delete, series, drag, footer links, merge, PCT and player picker), RTC-07 (diagram, table notes and a 2026-12-06 log row), RTC-03 and 12 (no History or Restore; drafts apply without history), RTC-01 (This Week merging and special day lines), RTC-10 (question 18 reworded, question 19 on back-to-back classes, presentation steps), RTC-11 (BookingAudit report, Membership due Move To, superseded entries), RTC-16 Part C superseded. RTC-08 item 3 (weekly hours as JSON) was already gone from "Next from Claude".
