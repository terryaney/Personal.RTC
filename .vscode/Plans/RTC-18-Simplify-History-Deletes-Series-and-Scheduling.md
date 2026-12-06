# RTC-18: simplify history, deletes, series and scheduling (build plan)

Written 2026-12-05 from the RTC-17 discussion with Terry. It replaces RTC-17's proposals and RTC-16 Part C. RTC-00's rules apply: work on `main`, no branches, no en or em dashes, Terry's code-comment rule, stop the preview server before ending a turn. Memory applies.

**Goal:** less code, a simpler database and fewer screens for staff with low to moderate tech skills. Features nobody will use go now; they can come back if a need shows up.

**Status:** agreed in discussion, not built. No open decisions.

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
| Details | text | See below |

No `BookingId`, `SeriesId` or foreign keys: the row must outlive everything it describes.

**Details:**
- **Deleted, one booking:** players with Member or Guest, rate type, Paid, ball machine count.
- **Deleted, series scope:** one row for the whole delete: the count, courts, date range, the distinct players with Member or Guest, total ball machine count. No fees; they can be recalculated.
- **ChargeReduced:** one row per save, listing each reduction:
  - guest fee waived
  - override added or lowered
  - player removed
  - rate type changed to a cheaper rate
  - ball machine removed
  - Paid unchecked
  
  Adding players or raising a charge writes nothing.

## Steps

Model guide: **Opus high** for steps with subtle rules or many interacting paths; **Sonnet high** for well specified UI and refactors; **Sonnet medium** or **Haiku** for mechanical edits and docs.

| Step | What | Model | Depends on | Can run with | Done |
|---|---|---|---|---|---|
| S1 | Remove history site-wide | Sonnet high | none | none | |
| S2 | Soft delete trim and `PctGroupMember` | Sonnet high | S1 | none | |
| B1 | Hard delete bookings, BookingAudit, Reschedule in place | Opus high | S2 | none | |
| B2 | Series simplification and the series menu | Opus high | B1 | none | |
| **Review 1** | Terry checks S1 to B2 | | | | |
| A1 | Schedule Session | Opus high | B2 | B3, B4 | |
| B3 | Chip pencil and inline delete confirm | Sonnet high | B2 | A1 | |
| B4 | Record Who Showed Up | Sonnet high | B3 | A1 | |
| B5 | Date in Edit This One | Sonnet high | B4 | none | |
| **Review 2** | Terry checks A1 to B5 | | | | |
| D | File decisions in the plans | Sonnet medium | Review 2 | none | |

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
