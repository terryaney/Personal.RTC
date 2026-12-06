# RTC-17: booking delete, date edit and Auto Schedule (discussion handoff)

**Superseded by [RTC-18](RTC-18-Simplify-History-Deletes-Series-and-Scheduling.md), agreed 2026-12-05. Kept as the record of the discussion.**

Written 2026-12-05 for a design discussion in a new session. It restates the conversation after Terry asked to commit the Home usage cards work (now `3fcb941`). **Nothing here is built or approved.**

## Start here
- Terry wants to discuss this before any code.
- Read this file, then as needed: RTC-04 (series, delete and cancellation rules; "Auto Schedule from a program"; "Reschedule = Book Again"; Reports), RTC-16 Part C, RTC-11 ("Audit delete functionality", "Booking history page", "Series gaps").
- RTC-08 item 5 has a related club question: back-to-back 1 hour classes as one 3 hour series or three 1 hour series.

## 1. Part C decisions (special day start date)
Terry asked:
> How do I check/answer these?

(Decisions 2 and 3 under RTC-08 "Waiting on you".)

- **2, a Complete choice stays disabled.** Check: Indoor Programs, Junior Development `...`, Schedule, Advanced Saturday Match Play; Start Date 2/1/2027, Schedule; reopen the menu: (Complete), not clickable. Claude's pick then: keep it openable when it has a start date.
- **3, saved apart from the program.** Check: Weekly Hours and the program's View History don't mention the date. Claude's pick: leave it.
- **1, one date per menu choice or one for every level:** still open.

None are answered. The one-time idea (section 6) could make all three moot.

## 2. Terry's questions on date edits and deletes
> Copmlete disabled - I'm wondering about a couple things.  I wonder if we need some sort of start (or specific) date in the edit booking.  Start date for series or just the 'date' for single day events.  Complexity?  Don't code, just let me konw.
>
> Additionally, what happens when you delete a booking..is it soft delete?  Do we allow for hard delete?  admin purge, etc or are we too dependent on old bookings for courts (i.e. no rollup values or anything anywhere).  Or do we allow for hard delete on programs?  I'm just wondering about how polluted db would be if 'changing start and/or end date' of a booking is copmplicated (not really seeing why it should be if courts are avail, it's just like a 'reschedule' I think) I'm worried about db growth / pollution if they are deleting (especially at the beginning as they are learning

Then, while Claude was looking:
> I don't need autoschedule to be INCREDIBLE...it was just a 'helper' to save time.  Obviouysly same stuff could happen manually...I think auto schedule is good...we focus on supporting a 'better' edit if anything at all

## 3. What the code does today

### Changing a date
- Edit Booking can't change the date (`BookingSave.SaveAsync` keeps `existing.Date`). Drag and drop stays on the same day.
- Only **Reschedule** (member bookings outside open hours) has a Date box. It is Book Again: a new booking is saved and the original is cancelled, so it leaves a cancelled record behind.
- A series date edits as **Just This One** (marked `IsException`) or **This and All That Follow** (the series splits; Until can add or cancel weeks).

### Deleting
- **Bookings are soft deleted only** (`CancelledAt`). The half hour slots are removed, so the courts are free; the booking, segments, players and series stay. There is no hard delete, no purge and no booking Restore anywhere.
- **Delete this and all that follow** cancels from that date and ends the series the day before. There is no "delete the whole series" (dropped by Terry 2026-11-30; RTC-04: past rows are never changed or deleted). Only Admin deletes on a past day.
- **Programs are soft deleted** (`IsDeleted`) and restorable from View History. The database refuses to remove one that bookings or series point at.
- **No rollup totals exist.** Visits, Guest Audit, member booking counts, Payment Needed and ball machine use are calculated from the bookings that aren't cancelled. Past active bookings are therefore the only record.
- **Cancelled bookings are read by:** the Bookings CSV (listed as "Cancelled") and Auto Schedule (below).
- **History:** every add, change, Paid and delete writes a `ContentHistory` row with a text copy (time, courts, type, program, players with rate and Paid, ball machine, notes). Nothing reads booking history yet (RTC-11).

### Auto Schedule and deletes (reproduced 2026-12-05)
- It counts cancelled bookings as scheduled (`AutoSchedule.BuildPlan` / `MatchingBookings`).
- Test: Advanced Saturday Match Play, 22 classes, Complete. Deleted Feb 6 (Just This One), then Feb 13 and the 15 later dates. With 17 of 22 deleted, the choice stayed **(Complete)** and disabled. Deleting and rerunning doesn't work today.
- A run creates one `BookingSeries` per weekly time slot, and later edits split series, so one class choice can have several series (the special day has two in Terry's data).
- A skipped date is remembered on its series (`SkippedDates`, `PlannedCourts`) for retries.

### Database size
- 991 KB in all, with 824 bookings, 1,104 segments, 3,412 slots, 666 players, 86 series, 17 history rows and nothing cancelled. That is about 1 KB per booking.
- Claude's estimate: 10,000 deleted practice bookings add about 20 MB at most. Growth is not a reason to hard delete.

## 4. Claude's answer on a date in Edit Booking
| Change | Size | What's involved |
|---|---|---|
| One booking, or Just This One | Small to moderate | Move the same record. Reuse Reschedule's date box and rerun court, hours, rate and ball machine checks for the new date. Block past dates; decide what recorded attendance allows. |
| This and All That Follow | Moderate | Shift each later date by the same amount, with clashes in the existing Conflicts list; keep within the season. |
| Series start date | Small to moderate | Earlier adds weeks (Until in reverse). Later removes the dates before it. |

- From reading the code (not reproducible, since no date edit exists): Auto Schedule would see a moved class's old date as missing and offer it again.
- Claude suggested the single booking first.

## 5. Test incident
Claude's delete test ran against the live development database while Terry's F5 session (port 5064) was open; the process check only looked for `Rtc.Web.exe`. Claude restored a backup taken just before the test, stopping F5 to finish. The restored database passed its integrity and foreign key checks: 824 bookings, none cancelled, the 22 special day classes and the 2027-02-01 start date. Anything saved between about 3:13 and 3:15pm would be lost.

## 6. Terry's latest direction
> mabye similar logic to auto schedule...I don't konw why they would delete and want to restore...but might be workth looking at and eithe rplanning (or recording for future) to let an edit booking on series check dates of program and detect misses and offer a 'fill in gaps' type feature?  But not sure.
>
> I guess I want your ideas and mine noted in future possibilitys along with note to club to ask how they want to handle this.
>
> Things I do want, and if you need a new session, let me know.
>
> 1. I want program classes that do not record any users, to be a hard delete when deleted.
> 2. I think I want all bookings to be hard delete - convince me otherwise if there is a problem.  I don't see a benefit to keeping it.
> 3. I think if we supported deleting series and it was hard delete, we could easily just delte and re-autoschedule if we had a problem with something and needed to fix.
> 4. Hard or soft delete, you need to fix your auto schedule to obey 'deletes' for its logic.  If we keep soft deletes I think it complicates it as well if you can 'restore' a booking, especially if you try to do that after autoschedule has maybe redone it's booking if we supported that (double booked hour?).
>
>
> Going even further, I'm thinking we only allow autoschedule 'one time' per 'class'.  So we'd store a flag, forget about 'the rest or anything'.  Deleting series of program clears flag.  I think simplifying this so it is simply a utility at the 'beginning of the season' before club optens to get everything scheduled one time, then from then on out it is all manual management.  If they delete or add classes or change one element of a series, that is all the same functionality as any calendar series app right?  You basically 'break' the series and it is no longer one thing?
>
> Take the last few messages and tmy concerns above and just immediately go make a handoff document restating everything we've talked about since my request to commit your last code above...I want to take that document to opus to discuss this.  Save it to the plans document.

The latest message goes further than "auto schedule is good": Terry now wants it to obey deletes and is weighing one-time use.

## 7. Claude's views, for the discussion

### 7.1 Hard delete classes with no recorded users
Agree: there is nothing on them worth keeping beyond the history row. To settle: does "do not record any users" mean programs with Record Drop-In Names off, or any class booking with no names on it? Claude suggests the second.

### 7.2 Hard delete all bookings
Mostly convinced. What soft delete protects, and what would cover it:

| Concern | With hard delete |
|---|---|
| A deleted booking had money or attendance on it (Paid, ball machine payment, drop-in names) | It leaves every screen and the Bookings CSV. Only the history text keeps it. This is the one real problem. |
| Disputes: "I cancelled in time", "who cancelled my court?" (24 hour refund policy) | The history row has who, when and what, but staff can't see it until a history report exists. |
| Cancellation counts and rows in reports | Dropped, or built from history. |
| Undoing a mistaken delete | No Restore exists today either. Soft delete only helps Terry repair data by hand. |

Claude's position: hard delete is reasonable if (a) the delete still writes its history row, (b) deleting a booking with money recorded gets a specific warning, or is refused until the payment is cleared, and (c) the club confirms it never needs to look cancellations up. Avoid two kinds of delete unless the club needs the record.

Mechanics, checked against the database:
- Segments, slots and players cascade from `Booking`.
- Booking ids are `AUTOINCREMENT`, so old history can't attach to a new booking.
- `SeriesId` and `RainFromBookingId` don't cascade. Remove a series once it has no bookings; handle the rain link (modeled, but no screen sets it yet).
- Guest `Member` rows created from typed names would stay after their bookings go. That is a separate source of clutter.
- Paths that cancel today and would become deletes: dialog and quick delete, Cancel All outside open hours, Closed over existing bookings (it also emails players), a shortened Until, "Cancel Original Bookings" for conflicts, and Reschedule / Book Again.

### 7.3 Delete a series, then Auto Schedule again
Works naturally with hard delete: no row means the date is missing. But "the series" of a class isn't one record (one per weekly time slot, plus splits). What staff need is probably "delete all upcoming classes" for a class choice, most naturally on the program menu. Keep past dates.

### 7.4 Auto Schedule obeys deletes; restore and double booking
- There is no booking Restore, and RTC-11 says the future history report gets none.
- A double booked court can't be saved anyway: a unique index on court, date and slot rejects it, and cancelled bookings hold no slots.
- With hard delete the fix comes free. With soft delete, Auto Schedule would ignore cancelled rows.
- Either way a class deliberately cancelled (a holiday) then looks missing and a rerun would book it again. That argues for one-time use.

### 7.5 Auto Schedule one time per class
Claude likes it. Suggestion: **work it out instead of storing a flag.** A class choice can be auto scheduled while it has no bookings in the dates the run would cover. Once any exists, it's done. Hard deleting them all opens it again, so there's no flag to clear or get out of step. Past classes keep it closed mid-season, which fits a start of season tool.

What it could remove: the Remaining and Previously Skipped states, retries, `SkippedDates` and `PlannedCourts`, Save Start Date, and probably the `SpecialDayStart` table (the start date becomes an input to the one run).

What it raises:
- Dates that conflict during the one run: shown once and booked by hand? Does staff need to keep or print that list?
- A session or special day added mid-season: is "one time" per class choice, per session or per date range?
- Schedules without sessions (From and Through): once per range?
- A class booked by hand before the run would close the whole choice. Warn instead?

### 7.6 "The same as any calendar series app?"
Close, with one correction. In Outlook or Google, changing or deleting one date doesn't break the series: the series stays, with an exception. Only "this and following" splits it in two. RTC already works that way (RTC-04 calls it the Outlook/Google model). Nothing needs to change there; one-time Auto Schedule simply stops caring about it. RTC has no "all events" choice.

### 7.7 Fill in gaps
Recorded in RTC-11 "Series gaps". If Auto Schedule becomes one-time, Claude would not build it now.

## 8. A possible order, if agreed
1. Hard delete for bookings, with the history row and the money rule.
2. Auto Schedule one time, worked out from bookings.
3. Delete all upcoming classes for a class choice.
4. Date in Edit Booking: single booking and Just This One first.

## 9. Open questions
1. Which bookings does "do not record any users" cover?
2. Hard delete everything? What happens to a booking with money recorded?
3. Does the club need to look up cancellations (RTC-10 question 18)?
4. One-time scope: class choice, session or date range? Stored flag or worked out?
5. Where does "delete all upcoming classes" live, and does it cover only Auto Schedule's bookings or every booking of that class?
6. Does the special day start date stay saved at all (Part C decisions 1 to 3)?
7. Date edit: single only, or This and All That Follow and series start too?

## 10. Plans that would change
- RTC-04: cancellation as soft delete, series delete rules, past rows never deleted, Reports' cancelled count, Auto Schedule states, Reschedule, Closed over bookings.
- RTC-07: `Booking.CancelledAt`, series skip fields, `SpecialDayStart`.
- RTC-16 Part C and RTC-08 "Waiting on you".

## Code map
- `src/Pages/Courts/Services/`: `BookingSave.cs` (save, delete, series split), `BookingClose.cs`, `BookingMove.cs`, `BookingRepeat.cs`, `BookingHistory.cs`, `BookingDialog.cs` (Edit and Book Again), `BookingVisits.cs`.
- `src/Pages/Admin/Programs/Services/AutoSchedule.cs`, `src/Pages/Admin/Programs/Index.cshtml.cs`, `src/Scripts/admin/program-auto-schedule.ts`.
- `src/Pages/Admin/Reports/Services/BookingsCsv.cs`, `src/Pages/Admin/Seasons/Services/OutsideHours.cs`.
- `src/Data/Models/Booking.cs`, `BookingSeries.cs`, `SpecialDayStart.cs`; `src/Data/RtcDbContext.cs`.
