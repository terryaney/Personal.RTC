# RTC court reservations

The dated decision trail, superseded options and the original text are in [Implemented/RTC-04-Court-Reservations.Decisions.md](../Plans/Implemented/RTC-04-Court-Reservations.Decisions.md). This file holds only the rules as they stand. Where it and the code disagree, the code wins: fix this file.

Staff-facing explanations are in [../Documentation/How-It-Works.md](../Documentation/How-It-Works.md). Schema columns are in [RTC-07](RTC-07-Schema.md); UI patterns in [RTC-05](RTC-05-Approved-Patterns.md) (pattern 43 for the booking dialog, 41 and 42 for Court Availability and Payment Needed, 45 for the Court display, 46 for Seasons & Hours). Deferred ideas (Rain plan, BookingAudit report, payment notifications, packages) are in [RTC-11](../Plans/RTC-11-Future-Considerations.md); open club questions in [RTC-10](../Plans/RTC-10-Club-Review.md).

## Scope
- This site is the system of record for court bookings. **Staff** (Bookings or Admin role) create and manage bookings; **the public** sees availability only. No online payment or self-booking.
- **Indoor:** 6 courts. **Outdoor (Kutzky Park):** 14 courts, numbered 1-14, no tiers. Both book in 30-minute slots. No 15-minute grid and no 45- or 75-minute lengths.
- Bookable hours come only from site hours (below). All times are local (America/Chicago); daylight-saving days are handled by slot index.

## Site hours, seasons and closures
One source drives every "when is it open" answer: bookable slots, Open Times, the Full Schedule, the Home hero and alerts, and the hours tables on the Indoor and Outdoor pages. Code: `Infrastructure/SiteHours.cs`.
- **Seasons** (`SiteSeason`, `SeasonHours`): a name, first and last day (no overlap within a site), `BallMachineCount`, an optional note (shown under the season in the site page's hours table), and weekly hours as one or more open-close ranges per weekday (split days allowed; a day's ranges can't overlap). A date outside every season is "Closed for the season". Seasons have no Delete: edit their dates instead; past seasons keep past days' hours.
- **Schedule exceptions** (`SiteException`): one site, a first and last day (at most a year), a kind and a required Reason.
  - **Closed:** all day (From and Until blank) or a time range.
  - **Special Hours:** replace that day's hours.
  - **Extra Hours:** add hours.
  - An exception keeps its kind. Delete is a hard delete (the site goes back to its season's hours).
- **Working out a day:** an exception for the date wins, else the covering season, else closed. A day an exception closes still keeps its usual ruler and rows (`SiteHours.Day.Usual`, `Span`) so the grids can draw the closure.
- **Admin:** each site's **Seasons & Hours** section, `/admin/{site}/seasons` (`Pages/Admin/Seasons`). Seasons list, then upcoming Schedule Exceptions (Dates, Exception, Reason, Home Alert "Showing now" or "From Dec 18", and a red count of bookings left outside hours), each with **+ Add**. Exception + Add is a menu of the three kinds (`?kind=`). The exception editor is `ScheduleExceptionModel` at `/admin/{site}/seasons/schedule-exceptions/{id}`.
- **Seasonal Maintenance:** seasons and weekly hours save to the brochure draft ("Season dates, weekly hours and ball machines" on the checklist). Exceptions always read and write live, even in the mode (`SiteSections.LivePages`; the editor's intro says so in bold while the site is in the mode).
- **Home schedule alert:** every exception shows from 7 days before its first day through its last, in an optic-yellow strip under the banner: "{calendar icon} ALERT: Indoor Courts Closed Thursday, Dec 25" (Today, Tomorrow or "Dec 24-26"; ", 1pm-5pm" for part of a day; "Indoor Special Hours Dec 24: 8am-2pm"), then the Reason. Banner and alert strips with two or more lines get a bold Next chevron; with motion on they also fade every 30 seconds (pausing under pointer or focus).
- **Hero availability link:** each site's Home hero panel shows **See court availability** (to `/courts/{site}`) when the site has open hours in the next 14 days; otherwise muted "Courts available on {date}", 14 days before it next opens.

### Bookings outside open hours
Closing time over bookings never cancels them by itself. `Pages/Admin/Seasons/Services/OutsideHours.cs`.
- An exception (or a season's weekly hours) that leaves uncancelled bookings outside open hours, today on, shows a red count ("16 affected bookings") and a red **Cancel All Bookings** in its row menu. The site's dashboard row shows the total ("16 bookings outside open hours").
- The exception and season editors show the **Bookings Outside Open Hours** table (`_OutsideHoursTable`), grouped as **Member Bookings** (Reservations, Private Lessons: charged if they stand), **PCT Groups** and **Programs / Events** (paid ahead), each with its count and **Cancel Bookings**, plus **Cancel All** and a **Cancel** per row, and who to tell (phone or email). The season table leaves out days an exception covers. During Seasonal Maintenance the season editor shows no table.
- Saving an exception or season whose list is new or changed stays on the editor, scrolled to the table, with a warning; otherwise Save returns to the list. Saving an exception says how many bookings are now outside hours.
- Deleting an exception with uncancelled bookings warns, with counts by group, that they go back on the schedule and count as played (member bookings would be charged).
- **Reschedule:** a member booking in the table has a Reschedule button (see Date changes).
- Cancelling here is a hard delete with a `BookingAudit` row (`ByClosure`, Reason is the exception's or season's name).
- A booking left in closed time and never cancelled is not counted as played: the Bookings CSV marks it "Cancelled by closure", worked out from site hours on the day.
- Demo data: the sample import seeds one reschedulable Indoor reservation outside hours (an Indoor maintenance exception) for the import day and the next (`Tables/BookingClosureDemo.cs`); `Rtc.Import --sample-booking-closure` adds them to an existing database, one per date.

### Emergency close
`Pages/Courts/Services/CloseNow.cs`, `_CloseNowDialog.cshtml`.
- **Close Now** and **Reopen** are items in the staff menu (before Presentation), on today while open time is left.
- Close Now closes from the current half hour to the day's close, never the whole day. Its dialog shows that time, the bookings in it with who to tell, and a required Reason (shown in the Home alert). It saves a Closed exception with `IsCloseNow`. Reopen deletes it. Neither cancels bookings.

### Closed days on the grids
- Open Times shows every court with no open time. The Full Schedule draws one **Closed** block across all courts per closed stretch, with the reason; the legend gains **Closed**. Clicking it shows date, time and reason; staff who can edit exceptions get Edit and Cancel, others Close.
- When no open time is left that day, a sentence leads either view: "Closed Thursday: Court resurfacing · reopens Friday, December 4", "Closed for the rest of the day: Power outage". A day out of season shows the sentence alone.

## Booking types and what the public sees
No member's name shows publicly for now: `Member.DisplayMyNameEnabled` is false, which hides the Display My Name switch on the member editor (its value is kept) and the booking picker's "Name shown publicly" note. Staff screens still show every name. When member sign-in comes, a name shows publicly only when the flag is enabled, the member's **Display My Name on Reservations** is on and they were booked as a member at that site; guests' names never show (Terry, 2026-12-13).

| Type | Public sees | Staff see |
|---|---|---|
| Reservation | "Reservation" + names allowed above | Every player (guests marked G), notes |
| Permanent Court Time | The group's Name when its Display Name in Bookings switch is on, else "PCT" (No Group shows "PCT") | Group name, notes |
| Class / Program | The program (or level) name, and Court Display | Name, notes |
| Private Lesson | "Private Lesson", "with {instructor}" if entered, and students allowed above | Students, instructor, notes |
| Closed (one or more courts) | "Closed" and its reason | Same |

- The public grid, Open Times, the Home hero counts and the Court display all read the projection `Pages/Courts/Services/PublicBookingView.cs` (a C# record and query, not a SQL view). Other names never reach public HTML or JSON.
- Whole-site closures are schedule exceptions; the **Closed** booking type covers single courts.

## Data
Columns are in RTC-07. The shape that matters for rules:
- `Booking`: site, date, start, end, type, `PctGroupId` (null is No Group), program links (`SiteProgramId` or `EventId`, level, schedule and special-day keys, plus the names as saved), `ProgramName` (typed names), `Instructor`, `Reason` (Closed), `CourtDisplay`, `BallMachine` (Reservation only), notes, `SeriesId`. No cancelled flag. `MovedInside` and `RainFromBookingId` exist for the deferred Rain plan; nothing sets them, but every query already skips `MovedInside` bookings.
- `BookingSegment`: one row per court per stretch of time. Courts 1 and 2 for an hour is two rows; a move from Court 4 to Court 3 at 4:30 is one row each side of 4:30. Conflicts are checked on these rows, with a unique (court, slot) index as a backstop.
- `BookingPlayer`: sort order, `MemberId` (a typed guest is a `Member` row too), `Name` as typed, `IsMember` (a member at the booking's site when booked), `GuestFeeWaived`, `GuestFeeCents` (fee snapshot before waiver), `PaidBy` (null, Cash, Credit), `CourtRateId` and `RateCents` (hourly price when booked). Reservation, Private Lesson and drop-in attendance use it.
- `BookingSeries`: one row per weekly series; bookings point at it with `SeriesId`. Removed when it has no bookings left.
- `BookingAudit`: one row per delete or charge reduction, no foreign keys. Nothing reads it yet (RTC-11).
- `PctGroup` (Name unique among the site's live groups, `DisplayName`, hidden `IsDeleted`) and `PctGroupMember`.
- `Member` (one club-wide directory) and `Membership` (per site, required `MembershipDueId`, `NoCharge`, household primary fields). No row at a site means Non-Member / Guest there. There is no Guest or Active flag.

## Rules
- **Conflicts:** a booking can't overlap another on the same court. Checked on the server in one transaction; when two staff book the same court at once, the first save wins and the second is refused with the clashing booking named. Other edits: last save wins.
- **Who may book when** (`BookingDialog.CanChange`, `StaffPastDays = 4`): staff create, edit, delete, drag and record Who Showed Up from today back to today minus 4, at any start time, including starts already past today. Older days are Admin only; other staff get a read-only Booking dialog there. Paid can be set from Payment Needed on any day.
- **Ended bookings:** once a booking has ended, its type, program (and level, schedule, special day), PCT group and private lesson instructor are locked, in the dialog and on the server. An ended series date opens straight into its own edit, with no series scope menu.
- **Date changes:** Edit Booking has no Date box. **Reschedule** (from Bookings Outside Open Hours, on the exception or season editor) is the only date change. It opens the dialog headed **Reschedule Booking** (no trash) with a Date box; changing the Date keeps every edit and clears only the courts. Save moves the booking in place (same id, players, series) with the usual checks; only for a booking that hasn't ended, onto today or later, for everyone. Booking Saved shows a "Moved From" line. No audit row for a move.
- **Repeats:** Reservations never repeat. Permanent Court Time, Class / Program and Private Lesson can be weekly series (`BookingRepeat.Repeats`).
- **Series:** a series is only `SeriesId` on each booking. A new booking's **Repeat** ("Every Week on {weekday}", one weekday per series) needs **Until**, which can't pass the season's last date (`BookingRepeat.MaxUntilAsync`). Save checks every date: a date the site is closed, not open the whole time, or a court is taken goes under **Dates Skipped** in Save's confirm and again in Booking Saved; confirming saves the rest. A player already booked is asked about per date. Each date is its own booking; a typed guest is added once and shared; only the first date takes Paid as set.
  - No rules hang off a series: no exception flag, no splitting, no Until change later, no gap filling. To extend, book the next weeks with Repeat. To move a class for the rest of a session, delete from that date forward and book a new series.
  - **Edit This One** edits one date with the full dialog (it stays in the series). **Edit This and All That Follow** changes only Court Display (Class / Program only) and Desk Notes on that date and every later one in the series; Booking Updated reads "Changed this date and the 3 that follow."
  - **Delete** uses the scope the dialog was opened with: one date, or that date and all that follow (one audit row for the whole delete).
  - Series bookings can't be dragged (refused in the grid and on the server).
- **Deletes are hard deletes:** every delete (the dialog, a series from a date, Closed over bookings, Outside Hours Cancel and Cancel All) removes the booking with its segments, slots and players and writes a `BookingAudit` row (`ByClosure` for closures). `RainFromBookingId` pointing at it is set to null. No booking history, no Restore. The 24-hour refund policy is content only, not enforced.
- **Charge reductions:** a save that waives a guest fee, adds or lowers a Custom price, removes a player or the ball machine, picks a cheaper rate, unchecks Paid, shortens the booking or drops one of its courts writes one `ChargeReduced` audit row listing each. A closure that shortens a booking or takes some of its courts writes one too, marked as by closure with its reason. Adding players or raising a charge writes nothing.
- **Notices:** no toasts. Failures use the notice modal; a successful delete or drag shows nothing. Booking Saved / Booking Updated stays.
- **Ball machines:** the club has two; each season's `BallMachineCount` says how many a site has (Indoor winter 2, Indoor summer 1, Outdoor 1). A save is refused if it would put more machines in use than the season allows at any overlapping time ("Both ball machines are booked 4:00-5:00 on Courts 2 and 5").
- **Court moves:** each move starts a new segment, at any half hour strictly inside the booking, with no limit. Every segment needs a court. Several courts at once only in the first row, each free for the whole booking.
- **Closed over existing bookings:** a Closed booking can take any time on any courts, booked or not, with no moves (`Pages/Courts/Services/BookingClose.cs`). For each booking on a closed court in that time:
  - wholly inside the time: deleted;
  - overlapping one end: shortened to the time outside it;
  - running through the whole time: deleted (a booking can't be split in two);
  - also on other courts for its whole time (a class on Courts 1-3): it only loses the closed courts;
  - a booking that moves courts is trimmed piece by piece, and deleted if what's left isn't one unbroken time;
  - a shortened series date stays in its series.

  Save's confirm (red **Close and Notify**) lists Bookings Cancelled or Shortened, Players to Contact (Reservations only: "emailed at ..." or "no email: call them"), PCT Groups to Tell (group names only), "Let {pros} know the court is closed." and the classes cancelled. Booking Saved repeats them as facts. Each Reservation player with an email gets a plain-text email naming the closed courts, time, reason, what happened and the site phone, sent through the email stub (logged in Development) until live email. A drag may not drop a Closed booking over other bookings.

## Booking dialog (staff)
Code: `Pages/Courts/_BookingDialog.cshtml`, `Scripts/rtc/booking-dialog.ts`, `Pages/Courts/Services/BookingDialog.cs` (what it loads) and `BookingSave.cs` (every check). The approved design is `Prototypes/prototype-3-court-lines-v2.html`. Every drop-down is the shared picker (`Scripts/shared/picker.ts`, RTC-05 pattern 14). Labels, titles and buttons are title case.
- **Opening it:** an open half hour on the Full Schedule (that court and start), a quick-book line (that start and length, no court yet), or **Book Other Time** (no start). A chip's pencil opens **Edit Booking**, or on a series booking a menu: Edit This One, Edit This and All That Follow. A chip body click does nothing; the grab cursor only drags.
- **Dismissing:** Cancel (grey), the title X and Escape close it; clicking outside doesn't. The date reads "Mon, Nov 30" under 576px, "Monday, November 30" above.
- **Start | Length:** Length is 1 Hr / 1½ Hr / 2 Hr / Other (Other shows End Time).
- **Schedule slice:** always shown: a read-only slice of the staff Full Schedule from an hour before to an hour after the booking (around now with no start), with real blocks and dashed edges for blocks that run past it. The booking being edited is left out. Picked courts show as a chip on their courts. Courts are picked only from the picker here (clicking the grid is Schedule Session only).
- **Suggested** (right under Start and Length, above the court rows and the slice; Terry, 2026-12-13; while some court row is undecided or no start is chosen): the chain with the fewest court changes from the first undecided row, e.g. "Court 4, the whole time (or 5, 6)" or "Court 1 9:30-10am → Court 2 10-11am"; **Use This** fills the rows. If nothing fits: "No reservation possible 4:30-6:30pm. Try another start time or length." Same logic as the capacity count (`Pages/Courts/Services/Availability.cs`).
- **Court rows:** the first row (green edge) reads "**At 4:00pm,** use [courts]"; after "Then do the following moves:" each move row (ochre edge) reads "**At 5:30pm,** use [court] ... Remove".
  - The court picker lists each court with hours free from that row's time ("Court 1 (1.5 hrs free)", capped at what the booking needs). 0 hrs free is disabled; a court is disabled when no chain can finish the booking after it runs out; with no chain at all, every court is disabled under "No reservation possible".
  - A court that runs out early becomes the only court in its row and adds a move row at that time. A move row's time is a picker when there's a choice (any half hour after the row above starts, until that row's court runs out); changing it keeps the row's court if it still works and drops later rows. Picking in an earlier row drops later rows.
  - **Start Over** (right of the first row once any court is chosen) clears every row. **Add a Move** (right of the last row, when its court is free to the end and another could take over later) adds a move at the first half hour another court can. **Remove** shows on a move row only when some court is free from the row before's time to the end.
  - Only the first row's courts free the whole time toggle off with a second click; anything else replaces the choice. On a move row the court being left is disabled.
  - **Closed** offers every court while the site is open, marked "(free)" or "(has bookings)", with no Suggested and no Add a Move, and a red alert when a chosen court has bookings in the time.
- **Type** (Reservation by default), with the type's one field beside it:
  - **Reservation:** **Ball Machine** switch with "{N} Free" (the season's machines less those booked at any overlapping time; off and disabled at 0). With a positive machine fee and guests only, a separate Cash/Credit button for the machine sits beside the switch; with no machine available it reads No Ball Machines Available. Players required.
  - **Permanent Court Time:** **Group**, a picker of the site's PCT groups with "No Group" first; under it "Shown publicly as ...". A deleted group stays on bookings that have it. No players or rates (PCT is prepaid for the season).
  - **Class / Program:** **Class or Program**, required, searched and grouped: Juniors, Adults & Seniors (Adult before Senior), **Drop In Programs** (every program with Record Drop In Names on, hidden or not, and only there), then Club Events (the site's and club-wide events). It lists every program not deleted (disabled ones included), then its levels as "{Program} - {Level}" and "{Program} - {Schedule} - {Level}" when it has several schedules (a schedule lists only levels it has weekly hours for); a program with one level and one schedule is listed alone. Special days follow as "{Program} - {Label}" (picking one fills a blank Court Display with the label; switching away clears it if unchanged). "Use '{typed}'" keeps a typed name on the booking only. The booking links the program or event and the level, schedule and special-day keys, so renames show everywhere; names as saved show for typed names and for levels or schedules deleted since.
  - **Private Lesson:** **Instructor (Optional)**, every Enabled pro at either site, None first. Players optional, so a pro can hold a court before the student is known.
  - **Closed:** **Reason**, required.
  - Group Name, Reason, typed programs and Court Display are 100 characters at most. Changing type keeps picked players hidden while the type takes none.
- **Players** (Reservation and Private Lesson; any number): one multi-select picker over the member directory. Busiest reservers first (up to 100, a query over recent bookings, never a stored count), more from the server as staff type. Each line shows email, "Name shown publicly" when Display My Name is on, and N/C for a No Charge member at that site.
  - A search with no match offers "Use '{typed}' as a guest" (Enter too), anchored with a G chip. A typed name needs a first and last name (split at the last space) and is saved in Title Case. It becomes a `Member` row only when the booking saves; a name matching an existing guest shows that guest instead, and two staff adding the same name at once land on one row. Bookings never create memberships.
  - A player already on an overlapping booking (either site) is allowed; Save asks "{Name} is already booked {time} on Court N. Book them here too?" and never blocks.
  - **Member or guest:** a player counts as a member (`IsMember`, no guest fee) only with a membership at the booking's site.
  - **Rate per player:** a picker beside each player, options with initials ("Prime-Time (PT)") in two columns, **Rates** (Court Time, Prime-Time, No Charge, Custom) and **Promotions**. PCT is never offered (matched on the rate's kind, not its name). Default: No Charge for a No Charge member at that site; otherwise the first rate in admin order whose When window covers the start; otherwise Court Time. The default follows the start until staff pick. When windows only choose the default, except that a promotion is offered only inside its Available dates and on days its When rows cover (others listed but disabled, and refused by the server). **Custom** shows a "$ per hour" box ("15", "$15", "15.50"; anything else or zero stops the save).
  - **Guest Fee:** for a guest, a Guest Fee switch in the rate menu's Rates header, on by default ("CT w/GF"); off waives the fee for this booking only.
  - **Paid:** an icon button per player after the rate, a menu of **Cash** and **Credit** (`PaidBy`): money bill, credit card, or a faded bill when unpaid.
  - Closed, the picker reads "Gus Halvorsen (NC), Priya Raman (PT), Pat Quinlan (G, C $15.50)", with a popover of every player and rate when cut off.
- **Repeat** and **Until** (new PCT, Class / Program or Private Lesson only): see Series. "Creates N weekly bookings. Each one can be changed or cancelled on its own later."
- **Court Display** (Optional, Class / Program only): a public line under the class name on the Full Schedule and the Court display ("QS1 4:00-4:45, QS2 4:45-5:30"). **Desk Notes** are staff only.
- **The public will see** line: hidden (the prototype keeps a switch).
- **Save:** the server answers with a problem, a confirm, or the saved booking; confirming re-sends. Checks: a court in every row, rows covering start to end, no clash (the clash is named), a player for a Reservation, a program for a Class / Program, a valid Custom price, ball machines, past-day and ended-booking limits. Confirms: players already booked (the other site named first), and guests to add or with the fee off ("{Last}, {First}" with **To Add** / **Fee Waived** chips). While the guest confirm is up, the booking fields lock. On an edit the confirm asks only about what's new.
- **Booking Saved / Booking Updated:** green top edge, **Tell the Caller** speech bubble with the booked sentence ("Court 4 is booked Wednesday, November 4, from 4:00pm to 5:00pm.", or each "At {time}, use Court N"; Closed reads "Court 5 is closed ..."), then Type, the type's field, players with rates, Ball Machine (Reservation), Repeats ("Every Tuesday, until December 29 (4 bookings)") and Dates Skipped, Desk Notes. **Done** has focus. No Email row until live email.
- **Edit:** the booking's own courts and ball machine count as free. A player kept on the same rate keeps the price booked; a deleted rate or a promotion no longer offered stays allowed for a player who has it. A booking deleted meanwhile says so in the notice modal and redraws.
- **Delete:** the trash inside Edit: an inline confirm that locks the rest of the modal, restates the scope ("This booking" or "N bookings from 12/6/2026"), takes an optional **Reason** for the audit row, and for a past booking lists what is lost (Paid, ball machine payment, drop-in names). Esc or Keep It returns to the form.
- **Deleting a rate** (Booking Details) warns how many upcoming bookings have a player on it; they keep it, new bookings can't pick it.

## Fees
- **Per player:** `RateCents` × hours × courts ÷ players; the court is shared equally, each share priced at that player's rate (No Charge $0; a punch card is a $0 promotion). The rate applies to the whole booking; there is no split at a rate boundary and no Split button (staff use Custom with a blended price and a Desk Note; RTC-10 question 4).
- **Guest fee:** a non-member at the site owes the site's guest fee (snapshotted in `GuestFeeCents`) unless waived on that booking.
- **Ball machine:** free when any player is a member at the site (No Charge included); otherwise the site fee once, assigned in the CSV to the first guest.
- **Private Lesson:** students use the fixed Private Lesson rate; each pays an equal share of their own member or public lesson price (public includes the guest fee) for the booked length, from the Private Lessons list (RTC-10 question 16).
- **PCT and ordinary classes:** no charge per booking.
- Packages and punch cards aren't tracked per player (RTC-11).

## Payment Needed
`Pages/Courts/_PaymentNeeded.cshtml`, `Services/PaymentNeeded.cs`.
- A callout above the staff Full Schedule, any day, past and future: each unpaid guest on a Reservation or Private Lesson, each unpaid separate guest ball-machine fee, and each drop-in guest with an unpaid positive per-visit charge, by start: "{First Last} Court N, 10am-11:30am". A member without a recorded payment defaults to charge to account and isn't listed. No callout when nothing is owed; no marks on the booking blocks.
- A name opens a menu: **Cash** and **Credit** save at once (the name leaves the list, focus moves to the next), then **Open Booking** (a series date opens as Edit This One). The 2-minute refresh redraws it unless a menu is open.

## Drop-in classes (Who Showed Up)
- A program with **Record Drop In Names** on (in its admin's Cost and Membership row, after Membership) is a drop-in class: its Class / Program bookings get a people icon beside the pencil that opens a slim **Record Who Showed Up** dialog with only the player picker. The main dialog and a new drop-in series show no player picker. Names (members or guests) belong to that one booking, never the series. Beside it, **Maximum Drop-Ins** is always shown and enabled only while the switch is on (its label greyed while off) (1-200, blank for no limit; cleared when the switch is off): the most a class takes, which members' online reservations will obey once member sign-in exists; staff recording Who Showed Up see **N of M spots filled** under the picker (red past the cap) and on the class's staff Full Schedule chip, and saving more names than the cap (while adding to the count) asks Please Confirm, **Over Maximum Drop-Ins**: "10 of 8 spots filled. Record them anyway?"; a class with no cap shows no count (Terry, 2026-12-13).
- Staff record from the class day back to today minus 4, never before the class day; Admin any day (`BookingDialog.CanRecord`).
- Each attendee owes the program's per-visit Price (member at the site) or Public Price (guest; Price when no Public Price). No court split, no added guest fee (RTC-10 question 11). Cash/Credit can be recorded for any attendee.
- **Do Not List Publicly** (`SiteProgram.Hidden`) leaves the program out of public menus, Find a Program, site program lists, other-programs price lists and not-found suggestions; its page still works by direct link, and bookings can still pick it.
- Attendance counts in Member Activity and Guest Audit; names never appear on public views.
- Importer: real per-visit classes (Instructional Leagues, Live Ball Games, Cardio-Tennis, Boot Camp, TGI Thursday, Senior Doubles, where priced) get Record Drop In Names on and stay listed; the sample data adds hidden **John's 4.5 Group (Demo)**, Maximum Drop-Ins 8, booked as a weekly series on Indoor Courts 4-5 Tuesdays 5:30pm through the Indoor season (`--sample-drop-in` adds it to an existing database).

## Schedule Session from a program
Code: `Pages/Admin/Programs/Services/AutoSchedule.cs`.
- **Schedule Session** is in the program row's `...` menu, one choice per schedule and level, and per special day (a labeled Weekly Hours row) with its label as Court Display. In Seasonal Maintenance it reads Schedule (Leave Draft mode) and the server refuses.
- The modal's **Session** picker lists the schedule's upcoming sessions (a schedule with none uses From and Through as one). Picking one shows "Checking booking data...", restates the session's dates, skips and times, then **Courts** (a picker, or click a court in the slice for the selected Day; a Day | Hours row picks that Day) and the first class's Full Schedule slice with chips for the picked courts.
- **Refusal:** if the same program, schedule, level and special key already has any booking from today (or the session's first date, if later), a callout replaces Courts and lists them: book by hand, or delete them and run it again. Save refuses by the same rule. Past dates in a session don't refuse it.
- **Conflicts** are listed first; **Book the Rest** books the free dates as one new series per weekly time slot, then lists the conflicts under **Book These by Hand** with Copy and Print, and restates the session's skips. No retries and no saved start date.
- Sequential half-hour-aligned levels can share one block linked to the first level (Quickstart I and II as one 90-minute booking, Court Display naming the later levels); an unbooked quarter-hour class that can't be grouped shows one warning under its program row.
- Full Schedule and Court display show the program and level's Short Name, else Medium Name, else Name; the booking picker uses full names. A level named the same as its program is left out of the title (Cardio-Tennis, not Cardio-Tennis - Cardio-Tennis); a real level stays, drop-ins included (Instructional Leagues - USTA Level: 3.0+) (Terry, 2026-12-13).

## PCT groups
`Pages/Admin/PctGroups`.
- Each site's admin area has **PCT Groups** (`/admin/{site}/pct-groups`, after Booking Details): each group's members, a "Shown as PCT" chip when Display Name in Bookings is off, and its upcoming bookings count.
- The editor (`/admin/{site}/pct-groups/group/{id}`): Group Name (required, unique among the site's groups), the **Display Name in Bookings** switch, and Members: a table with Remove and an **Add a Member** picker of unmerged people with a membership at the group's site (never guests; a search with no match says to add them as a member first). At least 2 members. Members without a membership at the site block Save until removed or given one.
- Delete hides the group (`IsDeleted`), with no Restore; its bookings keep it and the dialog still shows it on them.
- A person must leave a site's PCT groups before becoming a guest there. Merge moves `PctGroupMember` rows.
- Members are stored so the club can reach them, but no screen or email uses them yet: closures name the group only (RTC-11).

## Members
`Pages/Admin/Members`. Club > Members, for Admin and Bookings staff.
- One directory (`Member`), with memberships per site (`Membership`). Views: All People, Members (a membership at either site), Guests (neither); database search on name, email and phone; 25 rows per page; a Created column; Name, Contact, Indoor and Outdoor sort the whole filtered result, kept through paging; **Download {View} CSV** exports the whole view. Each site column says Guest when there is no membership.
- **Editor:** contact details and Display My Name, then **Indoor Membership** and **Outdoor Membership**, each with Membership Type (including Non-Member / Guest), Primary Member and No Charge. Saving Guest removes that site's membership. No Charge is per site. Changing membership never rewrites existing booking players.
- **Presentation modes** (Admin-only cookies in the username menu, both off by default): with **Full Membership** off, each site is just Member and No Charge toggles; list and CSV say Member/Guest; no primaries, household tables or dues counts. New rows use Indoor Individual or Outdoor Adult. With it on:
  - a due's **Covers a Household** switch enables **Primary Member**: This Person Is the Primary, or another flagged primary with the same due at the same site. A P badge marks primaries; a primary with dependents sees a read-only **Household** table (name, contact, last visit at that site).
  - a change that breaks dependent links pauses Save and lists them until **Save and Remove Primary Links** is confirmed; children keep their types and bookings.
  - each site's Membership Dues table shows Members counts and a warning count of unassigned household members.
- **Activity** (existing members, below Save): one row per linked booking at both sites, newest first, 25 per page, fetched by a read-only handler (`/admin/club/members/member/{id}/Activity/{page}`) that keeps unsaved edits. Chips mark Upcoming. "No bookings for this person" when empty.
- **Return URL:** list and Guest Audit links pass a local `returnUrl` (view, filter, page, sort; `MemberModel.BackUrlFor`) that Save, Cancel and Merge return to, falling back to the last valid page.
- **Merge** (shown through Presentation > User Merge Support; the route still requires Admin or Bookings): merges a person with no membership into one with a membership, moves booking players, payments, fees and `PctGroupMember` rows, keeps the earlier `CreatedAt`, and permanently deletes the source in one transaction. Refused when both are on the same booking or a household-primary reference remains. No undo.
- **Dues** are a type and price catalogue, not billing. A due in use can't be deleted (Move To is RTC-11).
- Sample data: made-up members with both site memberships, guests without, the Reed, Bennett and Ellis households (`--sample-households`), 30 days of past bookings and upcoming sample bookings. The club's real list waits for Terry's CSV.

## Reports
Club > Reports, Admin only.
- **Guest Audit:** one row per person who visited as a guest in Last 7 Days, Last 30 Days or All Guests (today's bookings count once started; future never), last-name order: contact, last visit, visits, fees waived, guest fees, paid and unpaid. Reservations and private lessons at both sites; moved-inside and closed-time bookings don't count. Uses the booking's `IsMember` and `GuestFeeCents`, so later memberships or merges can't hide a past visit. Search, 25 per page, CSV of all matches.
- **Bookings CSV:** site plus Day, Current Week, Last Week, Current Month or Last Month. One row per player (one per booking without players): date, time, courts with moves, type, players, member/guest, Court Fee Pct and Court Fee, Visit Fee, Guest Fee, Payment Method (or Charge to Member / To Collect), ball machine columns, Closure Reason, Desk Notes, Booked By (the staff name from the staff list, else the email; "Import" for imported rows) and Booked On. Booking Count and Ball Machine Rentals count once per booking. "Cancelled by closure" rows aren't counted as played. A Totals row follows one empty line. Code: `Pages/Admin/Reports/Services/BookingsCsv.cs`.
- **Booking Audit**, **CSV Export to Square** and **CSV Export to QuickBooks** are listed after these and open a modal saying they're still to come (Booking Audit: booking changes that lowered what a booking cost; the two exports: integration pending) (Terry, 2026-12-13).
- The day sheet, Fees, Use and Ball Machine reports are ideas only, waiting on the club (RTC-10). Deleted bookings are gone; only `BookingAudit` remains.

## Screens

### Court Availability, `/courts/{site}`
`Pages/Courts/Index.cshtml(.cs)`. One page for the public and staff, mostly used on phones. `/courts` alone is a 404; every link names the site. `?date=yyyy-MM-dd` picks a day; the Full Schedule is `/courts/{site}/schedule`.
- **Site tabs:** Indoor (6 courts) and Outdoor (14 courts).
- **Date and week strip:** the date ("Sat, December 5 · Today") is a button opening a calendar within the allowed range (`Public/_DatePicker`). The week strip shows Monday to Sunday of the chosen day; › goes to next Monday, ‹ to the Sunday before; sideways swipe moves a week; tooltips "Previous Week" / "Next Week". The public can pick today through the site's booking window (`Site.BookingWindowDays`); staff any day. A navy **Today** pill returns to today (invisible but space-holding on today).
- **The public sees Open Times only:** one timeline row per court from now (or opening) to closing (`.rtc-ctl`, `Services/OpenTimes.cs`): open time light grey with navy times, booked or closed time dark grey with a fine hatch. A "Now 3:40pm" mark leads the ruler; hour marks every 30 minutes for 3 hours or less left, then every 1, 2 or 3 hours (doubled on phones). Bar labels show times when they fit; screen readers always get them. The **60-Min** and **90-Min Reservations** lines show as plain text. The Full Schedule's public render (names by Display My Name) is built but not linked.
- **Capacity count** (60/90 lines, quick-book, Home hero): how many groups can play that long from that start. Every court free the whole time counts one; then each chain of remaining courts (moves at any half hour) counts one more, its courts removed before the next. On a later day the lines start at opening.
- **Refresh:** every 2 minutes a timer calls the page's `Refresh` handler and redraws the lines, Open Times, the schedule and Payment Needed in place; a background tab catches up when shown. It leaves the schedule alone during a drag or a pending move.
- **Staff** (Bookings role, signed in) see only the **Full Schedule**, every name, any day: courts as columns by half hour, a legend below, sized to the width with a court pager when needed (two courts at a time under 576px, "‹ Courts 1-2 of 6 ›", swipe to page, resets to the first page on a new day). A booking cut by the page edge shows a dashed edge. The top bar shows the day's status and a staff name menu (name, roles and email, Staff Dashboard, Edit {page}, Close Now / Reopen, Presentation for Admin, Sign Out); there is no separate staff bar.
- **Quick-book** (staff): **60-Min** and **90-Min Reservations** columns beside the week strip, each listing the next three starts with a free reservation ("**2** available 4pm-5pm"), as links opening the dialog; "**0** available until close" when none. **Book Other Time** below, enabled while any court has open time left. Columns stack when they don't fit.
- **Drag and drop** (staff who may change that day): any booking with one start and end on side-by-side courts, Closed included, except series bookings. A finger holds 0.4 seconds first. A dashed outline ("Court 5, 12pm-1pm") shows green where it fits, red where it doesn't; Escape, a red drop or the starting spot puts it back. Near the window edge the page scrolls; near a side, the court pager advances. A drop saves through the `Move` handler (`Services/BookingMove.cs`), which sends the booking unchanged except start and courts through the dialog's Save, so every check applies; if Save needs a confirm, the **Move Booking** dialog shows it (Cancel puts it back). The edit dialog is the keyboard way.
- **Multi-court display:** courts that aren't side by side (1 and 3) draw as separate blocks; moves read "moves to Court 3 at 4:30pm" / "moved from Court 4".

### Court display, `/courts/{site}/display`
`Pages/Courts/Display.cshtml(.cs)`, `Services/CourtDisplay.cs`. A full-screen board for a desk monitor, no sign-in, no site layout, no players' names, no 60/90 lines.
- **Day Sheet** (Terry, 2026-12-13, replacing Court Floor): header "{Site} Courts", date, a key (Reservation, Permanent Court Time, Class / Program, Private Lesson, Closed) and the clock; under it the Full Schedule fitted to the screen with no scrolling: courts as columns, the day from opening to close in half-hour rows, hours labelled on the left. Each booking is a block in its type's colour with title, times, Court Display lines (split on commas or semicolons) and "with {instructor}" or a closure's reason; side-by-side courts with one booking share a block. Earlier today stays shown, dimmed; a green line marks now. **Labels only:** no players' names ever.
- After close or on a closed day, "Closed for the Day", "Closed Today" or "Closed for the Season" with the next opening when known.
- The server embeds today's courts as JSON; the script redraws, ticks the clock from club time and refetches every 2 minutes. A Full Screen button shows while the mouse moves; the pointer hides after 3 seconds.
- **Preview:** signed-in Bookings staff may add `?date=yyyy-MM-dd` and `?at=16:15`; a yellow Preview chip shows. Ignored when signed out.
- **Links:** for Bookings staff, "{court icon} Court Display" opens it in a new tab from the dashboard's Club row and each Home hero panel that shows See Court Availability.

### Home
The hero shows, for the open site, 60-Min and 90-Min columns of the next three starts with the capacity count ("2 available 4pm-5pm", or "0 available until close"), read from the public projection through `CourtDay.LoadAsync` and `Capacity`, plus the availability link (Site hours, above).

### Booking email
Admin Presentation has a sample inbox (Confirmed, Shortened, Cancelled, a drop-in thank-you). Live booking email waits on provider setup (Zoho); until then only Closed's plain-text cancellation email goes through the stub.

## Verification
- **Conflicts:** an overlapping booking is refused with the clash named, on any of a multi-court booking's courts.
- **Names:** the public page source holds only names allowed by Display My Name and shown PCT group names; never guests.
- **Quick-book:** full starts are skipped; with none left, "0 available until close"; Book Other Time is off only when no court has open time left today.
- **Capacity:** at 3:40pm the count starts at 4:00; a court free now but booked at 4:30 doesn't count for 90 minutes; a court free the whole time counts 1.
- **Series:** a series across a closure lists those dates under Dates Skipped; editing one date doesn't change the others; Edit This and All That Follow changes only Court Display and Desk Notes.
- **Past days:** staff can change today minus 4 but not minus 5; Admin can; an ended booking refuses a type, program, group or instructor change.
- **Drag:** a two-court booking drops onto two free side-by-side courts; a drop over a booking or past close snaps back; a moved or series booking can't be picked up.
- **Court moves:** one segment per stretch, each checked; Courts 1 and 3 draw as two blocks.
- **Site hours:** a closure removes that day's slots from the grid and Open Times and shows the closed sentence; between seasons shows "Closed for the season"; the hero link replaces "Courts available on {date}" 14 days before the next opening.
- **Close Now:** closes from the current half hour, lists bookings without cancelling them; Reopen restores the slots.
- **Outdoor:** 14 courts numbered 1-14, hours from Outdoor's seasons.
- **Reports:** Bookings CSV totals match the bookings in range; a non-member owes the guest fee; court fee shares add to 100%.
