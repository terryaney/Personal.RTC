# RTC court reservations

## Scope
- Bookings are taken by phone or at the desk today, so this becomes the system of record.
- **Staff** create and manage bookings. **The public** sees availability. No online payment or self-booking in version 1.
- **Sites:**
  - **Indoor:** 6 courts, in 30-minute slots, during facility hours (Sept–May, 8am–10pm daily).
  - **Outdoor (Kutzky Park):** 14 courts, numbered 1–14 and treated like indoor courts (no tiers). Season May 10 – Sept 15, 8am–9pm, bookable the whole time in 30-minute slots.
- Bookable hours come from **site hours** (below), so they follow season changes, holidays and emergency closures.

## Site hours, seasons and closures
One place drives everything about when a site is open: bookable slots, the grids, the open times, the home hero (status, availability counts, whether its court availability link is live) and the hours tables on the Indoor and Outdoor pages. Nobody edits hours text in several places.
- **Seasons:**
  - A season has a site, a name (e.g. "Fall–Spring", "Summer"), a first date and a last date.
  - A season has weekly hours: one or more open–close ranges per weekday, so split days like "9am–noon, 5–9pm" work.
  - A date outside every season is "Closed for the season".
- **Exceptions:** each one is a date or date range on one site, with a reason. Kinds:
  - **Closed:** a holiday, a tournament, maintenance or weather. It covers the whole day, or a time range on that day.
  - **Special hours:** they replace that day's hours.
  - **Extra opening:** extra hours, e.g. an early outdoor opening on a warm week in May.

  An exception can turn on a home-page banner.
- **Working out a day:** an exception for that date wins. Otherwise the season that covers the date applies. Otherwise the site is closed.
  - Each site's hero panel has a **See court availability** action link (no underline) above the address line when the site has open hours in the next 14 days. It opens that site's courts page (`/courts` or `/courts/outdoor`).
  - Otherwise the panel shows muted text instead: "Courts available on {date}", where the date is 14 days before the site next opens.
- **Emergency close:** staff can **Close now** from the staff courts page, which closes the site for the rest of today.
  - It asks for a reason and whether to show the banner.
  - It lists the bookings it affects so the desk can call people. It doesn't cancel them by itself.
  - **Reopen** removes the exception.
- **Admin screen:** `/admin/hours`.
  - Shows a season list per site with a weekly hours grid.
  - Shows a calendar of exceptions, with a quick "Add closure".
  - A preview shows the next 14 days for each site as the public will see them.
- Replaces the free-text `FacilityHours` lines (RTC-02).
  - Hours tables are generated from these rows.
  - An optional note per season covers anything the rows can't say.

## Rain: moving outdoor classes and lessons inside
Outdoor classes, programs and private lessons sometimes move to the Indoor Site because of rain. Staff need to flag that in seconds, and the public need to see it straight away.
- **Which bookings:** only Class/Program and Private Lesson bookings can be moved inside. Reservations and PCT are cancelled and rebooked by hand.
- **Quick action:** staff use **Rain plan** on the Outdoor grid in staff view.
  - It opens a list of that day's outdoor Class/Program and Private Lesson bookings, all ticked, with an optional "from" time for afternoon storms.
  - **Move inside** flags the ticked ones, then books indoor courts for them one at a time (below).
- **Per booking:** the edit dialog for an outdoor Class/Program or Private Lesson booking has a **Move inside (rain)** button, for that one booking. It runs the same indoor booking step.
- **Booking the indoor courts:** the indoor booking dialog opens once for each ticked booking, earliest first, titled "Move inside 1 of 3". "Class" below means either type.
  - **Prefilled from the outdoor booking:** the same type, date, start and length, plus the program name and instructor (Class/Program) or the instructor, players and Hide names (Private Lesson). Staff can still change the start or length.
  - **Courts:** it tries a 1:1 match, the same number of indoor courts as the class uses outdoors, each free for the whole time. The Suggested logic picks them, and courts taken by earlier classes in the same run count as busy.
  - **If 1:1 doesn't fit:** it ticks as many free courts as it can, up to the class's own count, and warns, e.g. "Junior Development uses 4 courts outdoors; only 3 are open indoors 9:00–10:30". Staff can pick a court that runs out early to start a chain, or change the time. If no court is free all the time, nothing is ticked.
  - **Buttons:** Save books the indoor courts and moves on to the next class. **Skip** leaves that class flagged as moved inside but with no indoor booking, for the desk to sort out.
  - **The link:** each indoor booking stores `RainFromBookingId`, pointing to the outdoor booking. The staff grid shows "Rain: from Outdoor courts 1–4" on the indoor block, and the public sees the class name as usual.
- **What it sets:** `Booking.MovedInside`, plus who set it and when. It applies to that date only, never to the series.
  - The Outdoor grid shows the block hatched and labelled "Moved inside", and the court counts as free.
  - The open times and the hero's counts treat that court as open.
  - **Billing:** the Fees and Ball machine reports skip a booking flagged `MovedInside`, because its indoor booking is billed instead. The Use report counts its outdoor courts as open. The Bookings report still lists it, marked "Moved inside".
- **Home banner:** turns on automatically while any Class/Program booking that day is flagged, and sits above the hero in the alert style. Private lessons aren't listed; the pro tells the student.
  - It lists each class and time, e.g. "Rain: today's outdoor classes are at the Indoor Site, 2700 Country Club Rd: Junior Development 9:00am, Tiny Tots 10:30am".
  - It names the Indoor desk phone, and it switches itself off at the end of the day.
  - Staff can edit the wording before it shows.
- **Undo:** **Move back outside** on the same screen clears the flags and the banner. It lists the linked indoor bookings, ticked, and cancels them on confirm.

## Booking types and what the public sees
Each booking and each series has a **Hide names** toggle, on by default.

| Type | Public sees (Hide names on) | Public sees (Hide names off) | Staff see |
|---|---|---|---|
| Reservation | "Reservation" | "Reservation" + player names | Names, notes |
| Permanent Court Time | "Permanent court time" | + names | Names, notes |
| Class / Program | Class or program name (e.g. "Junior Development") | same | Name, notes |
| Private Lesson | "Private lesson" + instructor, if one was entered | + student name | Student, instructor, notes |

The public grid is built from a **projection** (`PublicBookingView`) that never includes names when Hide names is on. Hidden names never reach the public page's HTML or JSON, so it isn't just CSS hiding them.

Whole-site closures use site hours exceptions (below). A **Closed** booking type covers a single court under repair, showing "Closed" plus an optional reason (confirmed for the first implementation, 2026-11-16).

## Data
| Table | Columns |
|---|---|
| `Site` | See [RTC-07](RTC-07-Schema.md): name, phone, booking window (days ahead) and other settings. Slots are 30 minutes at both sites |
| `CourtRate` | See RTC-07: Court Time, Prime-Time, PCT, No Charge, Custom and the club's promotions (Family Day, packages, punch cards), each with an hourly price per court and the times it applies |
| `SiteSeason` | ID, site, name, first date, last date, `BallMachineCount`, note |
| `SeasonHours` | Season, weekday, open time, close time (several rows per weekday allowed) |
| `SiteException` | ID, site, first date, last date, kind (Closed / Special hours / Extra opening), open and close time (nullable = whole day), reason, `ShowBanner`, banner text, created by and when |
| `Court` | ID, site, number, display name, active. No tiers: outdoor courts 1–14 are treated like indoor 1–6 |
| `BookingSeries` | ID, site, weekdays, start time, end time, first date, last date (required), type, `GroupName`, `ProgramName`, `Instructor`, `HideNames`, notes, created by and when. Not used for Reservation bookings |
| `Booking` | ID, site, date, start, end (local time), type, `GroupName` (PCT free text), `ProgramName`, `Instructor`, `HideNames` (default true), `BallMachine` (Reservation only, for billing), `MovedInside` with set by and when (outdoor Class/Program and Private Lesson only), `RainFromBookingId` (nullable; on the indoor booking made for a rained-out booking), notes, series ID (nullable), `IsException`, created and updated by and when, cancelled at |
| `BookingSegment` | Booking, start, end, court. One row per court per stretch of time. A plain booking on Courts 1 and 2 has two rows. A booking that moves from Court 4 to Court 3 at 4:30 has one row for Court 4 (4:00–4:30) and one for Court 3 (4:30–5:00). Conflicts are checked on these rows |
| `BookingPlayer` | Booking, sort order, `MemberId` (nullable), `Name` (as typed, kept even when linked), `IsMember`, `CourtRateId` (the rate this player pays) and `RateCents` (its hourly price when booked). Used by Reservation and Private Lesson bookings |
| `Member` | ID, first name, last name, email, phone, membership type (Individual, Junior, Couple, Family, Senior, Senior couple), `HasDaytimePackage`, active, notes. *After reservations go live (2026-11-16); until then `BookingPlayer.MemberId` isn't used* |

### Rules
- **Conflicts:** a booking can't overlap another active booking on the same court. This is checked on the server in a single transaction, and a unique index on (court, slot) rows is a backstop. So when two staff book the same court at once, the first save wins and the second is rejected with the clash named (2026-11-18). Other booking edits follow admin content: the last save wins.
- **Series:** saving a weekly series writes one `BookingSeries` row (the rule) and one `Booking` row per date, each pointing back to it with `SeriesId`. The last date is required, so every date can be written when the series is saved; there are no open-ended series.
  - Each date is its own row, so it's checked for conflicts on its own. Any date that clashes is listed for staff to skip or move, and isn't silently dropped.
  - **Edit one date:** change that row and set `IsException`. The rest of the series is untouched.
  - **Edit this and all that follow:** split the series at that date. The old series gets `LastDate` set to the day before. A new series is created from that date with the new details, and its future, non-exception rows are regenerated.
  - **Delete one date:** cancel that row (soft delete).
  - **Delete this and all that follow:** cancel future rows from that date, and set the series `LastDate` to the day before.
  - **Delete every future booking in the series:** cancel all rows from today on. Past rows are never changed or deleted, so reports stay correct.
  - **Effort:** a modest add-on. Because every date is a real row, there's no recurrence maths at read time. Grids, conflicts and reports query `Booking` and `BookingSegment` the same way for one-off and repeating bookings. The extra work is the split-and-regenerate step and its conflict list, plus tests around exceptions. This is the Outlook/Google Calendar model staff already know.
- **Edit and delete in the dialog:** in staff view, clicking a booking opens it in the same dialog, titled "Edit booking", with a trash-can icon button in the top right.
  - For a series, a note at the top says which series it belongs to, with "Change just this one" or "Change this and all that follow".
  - Delete opens an inline confirm. For a series it offers "Just this one", "This one and all that follow" and "Every future booking in the series".
  - Repeat can't be changed while editing; the series options above cover it.
- **Quick delete from the grid:** in staff view, each booking block on the full schedule has a small trash-can icon button in its top-right corner. It opens a small confirm dialog without opening the editor, with the same "Just this one / This one and all that follow / Every future booking" choices for a series. Delete has focus when it opens. The trash can inside Edit booking stays as well.
- **Cancellation:** a soft delete (`cancelled at`). It frees the slot and keeps the audit trail. The policy text (24-hour refunds) stays in content and isn't enforced here.
- **Time:** all times are stored in local time (America/Chicago) for a single-site club. Daylight-saving change days are handled by slot index.
- **Ball machines:** the club has two. In summer one is at each site; in winter both are indoors. The count is `BallMachineCount` on each `SiteSeason` row (Indoor summer 1, Indoor Sept–May 2, Outdoor 1), so it follows the season without anyone changing it. A save is blocked if it would put more machines in use at that site than its season allows at any overlapping time ("Both ball machines are booked 4:00–5:00 on Courts 2 and 5"). The booking dialog and the grid show when machines are in use.
- **Repeats:** Reservation bookings never repeat. PCT, Class/Program and Private Lesson bookings can be weekly series.
- **Court moves:** each move starts a new segment, at any half hour and with no limit on how many. A move time has to fall strictly inside the booking, and every segment needs at least one court. A segment with several courts must have all of them free for the whole rest of the booking.

## Booking dialog (staff)
Prototyped in `prototype-3-court-lines.html`: turn on staff view, then click an open slot.
- **First row: Start | Length.** Length is 1 hr / 1½ hr / 2 hr / Other. Only "Other" shows an End time picker.
- **Suggested** (always shown once start and length are set): the chain with the fewest court changes, from the same logic as the capacity count, e.g. "Court 4, the whole time (or 5, 6)" or "Court 4 4:30–5:30 → Court 3 5:30–6:00 → Court 5 6:00–6:30". **Use this** fills in the court rows. If nothing fits, it reads "No reservation possible 4:30–6:30pm. Try another start time or length."
- **Courts**, as a chain of rows, each one line on a mist band. The first row has a green left edge: **At 4:00pm,** use [courts]. Each later row has an ochre left edge: **Then at 5:30pm,** move to [courts] … Remove. The time is set by the row before, so it isn't a picker.
  - **The dropdown:** one line per court, with how long it's free from that row's time: "Court 1 (1.5 hrs free)". In "Then at" rows the hours stop at what's needed to finish the booking, so a court free longer shows only the time left.
    - Courts with 0 hrs free are disabled.
    - A court that's free for only part of the booking is disabled when no chain of courts can finish the booking after it runs out.
    - If no chain at all can cover the booking from that row's time, every court is disabled and the list starts with "No reservation possible" and a divider.
  - **Several courts at once:** only in the first row (mostly for PCT and classes). Only courts free for the whole booking have tick boxes there, and only they can be picked together (e.g. Courts 5 and 6). The menu stays open while ticking. "Then at" rows always take one court.
  - **A court that runs out early:** picking it makes it the only court in that row, and a "Then at [time it runs out]" row is added by itself, with its own dropdown of hours free from then. There's no "Add court move" button.
  - **Remove** on a "Then at" row only shows when some court is free from the row before's time to the end. Remove deletes that row and any after it, and clears the row before so staff pick a court that covers the rest.
  - Picking a court in an earlier row drops the rows after it and rebuilds from there.
  - **Save checks:** a court is chosen in every row, the rows cover the booking from start to end, and no chosen court clashes with another booking. A clash names the booking in the way. A Reservation also needs at least one player name.
- **Court availability** (always shown, no toggle): a small grid with courts as columns and half-hours as rows, from an hour before the booking to an hour after. Each cell is open (green) or not open (hatched). It doesn't outline the booking or label what's booked.
- **Type** (a dropdown, defaulting to Reservation), with the Ball machine switch beside it in the same row, vertically centred on the dropdown (Reservation only). Then fields by type:
  - **Reservation:** Players (see below), Hide names, **Ball machine** toggle. No Repeat. (This was called "Member"; anyone can reserve, so the type is "Reservation".)
  - **PCT:** group or player names as free text, Hide names, Repeat. No players or rates: a PCT group buys its court time for the whole season up front, so the club doesn't track who plays or charge per booking (2026-11-17).
  - **Class / program:** program name, Repeat. Hide names doesn't apply.
  - **Private lesson:** instructor, Players, Hide names, Repeat.
- **Players:** the **Add player** button adds a row with a name, a **Member** switch (the same toggle style as Hide names and Ball machine), a **Rate** dropdown and Remove. The first player row has no Remove.
  - **Rate** lists the site's rates that aren't deleted, in their admin order: Court Time, Prime-Time, No Charge, Custom, then promotions available on the booking's date (PCT isn't offered, see PCT above). It defaults to whichever of Court Time and Prime-Time has a time window covering the booking's start. Picking **Custom** shows a per-hour amount box on that player's row. Staff can change the rate per player (2026-11-17).
    - **What windows do (2026-11-18, Claude's proposal for Terry to confirm in RTC-08):** a rate's When rows only choose the default. They never hide a rate from the picker or block a save. If windows overlap (Court Time set to every day, open to close), the first rate in admin order whose window covers the start is the default. If no window covers it (or no rate has When rows), the default is Court Time. Staff help for Court Details will explain this (RTC-03).
  - **Deleting a rate** (Court Details): the confirm dialog adds a warning naming how many bookings from today on (not cancelled) have a player on that rate, e.g. "3 upcoming bookings use this rate. They keep it; new bookings can't pick it." Built with the booking tables (2026-11-17).
  - Member starts **ticked** on every new row and never changes by itself.
  - Typing suggests names from the Member table.
  - If Member is ticked, the name must match the member list exactly. Otherwise the row is flagged ("Not in the member list. Fix the spelling, or untick Member for a guest") and saving is blocked. This catches typos.
  - Unticked names are guests and are kept as typed.
- Preview line, desk notes, and conflict message as before.

## Members and fee split (after reservations go live)
A `Member` table would let staff pick players by name instead of retyping them, and let reports work out who owes what.
- **Fee per player (2026-11-17):** the player's `RateCents` × hours × courts ÷ players. Each player's rate is picked on the booking (Court Time $24/hr, Prime-Time $30/hr, No Charge $0, Custom at the amount typed, or a promotion; a punch card is $0 for that booking). The rate applies to the whole booking; it isn't split at 4pm (**the club to confirm**, RTC-10).
- **Bookings that cross a rate boundary (2026-11-18):** never split automatically from the When rows, so staff don't do hour arithmetic on rate screens. When the booking pages are built, prototype a manual option for the club: a **Split** button on the player's rate that shows two rates with a 30-minute time picker for where the second starts. Packages and punch cards aren't tracked: the Fees report and its export show each player's rate, so staff can count them.
- **Split:** the court is shared equally, then each share is priced at that player's rate. Non-members also owe the $10 guest fee. Ball machine: free for members with paid court time, $5 public.
- **To present to the club at its sign-off (2026-11-16):** what version 1 does, so the club can say whether it needs splits or handles them outside the system. Who keeps the member list (or whether bookings stay free-text names) is decided at the same time (RTC-00). Open questions:
  - Do daytime-package members pay no court fee between 8am and 4pm on weekdays?
  - Is the split always equal, or can staff override it?
  - Do Class bookings appear on fee reports at all? (PCT doesn't: it's paid for the season up front.)
  - Is a member's own account charged automatically, or is this report only for the desk to collect?
  - Who keeps the Member list up to date: staff in admin, or an import from the club's membership system?

## Reports (Admins)
`/staff/reports`, for Admin role only. Pick a site and a range: **day**, **week** (Mon–Sun) or **month**. Each report has a print view and a CSV download.
- **Bookings:** every booking in the range with date, time, courts (including moves), type, players, member/guest, ball machine and notes.
- **Fees** (needs the Member table): each player's share %, court fee, guest fee and ball machine fee, using the rates above. Totals per player, per day and for the range.
- **Use:** booked hours per court and per type, as a % of open hours. Busiest times of day.
- **Ball machine:** count and fees.
- Reports read the same `Booking`, `BookingSegment` and `BookingPlayer` rows. Cancelled bookings are excluded, with a separate count. Bookings flagged `MovedInside` are left out of Fees and Ball machine (see Rain).

## Screens
- **Public `/courts` and `/courts/outdoor`:** mostly used on a phone, as a quick check before calling.
  - **Site tabs:** Indoor (6 courts) and Outdoor (14 courts).
  - **Week strip:** 7 day buttons with ‹ › to move a week. The public can pick today plus the next 7 days; other days are greyed out.
  - **Layout B, Open times only** (chosen 2026-11-05): no Find a court panel. The date controls lead straight to the Open times / Full schedule switch, and Open times is the tool the public uses. The remembered play length cookie went with the panel.
  - **Capacity count** (shown in the home hero's availability lines, not on this page): answers "how many groups can play that long, starting then?", not "how many courts are empty this minute".
    - First, every court free for the whole time counts as one.
    - Then, on the courts that are left, each chain of courts that can still be built counts as one more (court changes at any half hour, with no limit on how many), and its courts are taken out before looking for the next chain.
    - The chains come from the same logic as the booking dialog's Suggested line.
  - **Open times** (the default for the public, on any screen size): one row per court from now to closing, with no sideways scrolling. Shown as a **timeline** (`.rtc-ctl`, chosen 2026-11-05 over time chips): one time ruler across the top, starting with a "Now 3:40pm" mark (or opening time on other days). Each court is a bar with green segments where it's open; booked or closed time is hatched.
    - **Hour marks:** spaced by how much of the day is left. Every 30 min for 3 hours or less, then every 1, 2 or 3 hours. Phones double the spacing. The first mark after "Now" always shows (4pm at 3:40), with the "Now" label raised above the ruler so the two don't collide.
    - **Bar labels:** show the open times when there's room ("4:30pm–6pm"), the start time when it's tight, and nothing on a tiny sliver. Every bar also has the full times as text for screen readers.
  - **Full schedule** (the default for signed-in staff; one tap away for the public): the grid of courts by half-hour, with a legend (no "Open" item). The time column stays put while the grid scrolls sideways.
  - The page refreshes itself every 2 minutes.
  - The open-times list and the hero's counts read the same public projection as the grid, so hidden names never reach them either.
- **Staff `/staff/courts`:** the same grid with all names, plus:
  - Click an open slot to open the booking dialog: court(s), start, end, type, names, program, instructor, Hide names, repeat (weekly on chosen days until a date), and desk notes.
  - A live "the public will see…" line, and a conflict message naming the clashing booking.
  - Click a booking to edit, cancel or view history.
  - **Drag and drop to reschedule:** staff drag a booking to a new time, a different court, or both.
    - **Which bookings:** only a booking that's one solid block, meaning the same start and end on every court, with its courts side by side (e.g. Courts 1–2, 4:00–5:30). A booking with a court move can't be dragged; staff open the edit dialog and change it there.
    - **Where it can land:** only where the whole block fits in open time: the same length, the same number of side-by-side courts, inside site hours and clear of every other booking. While dragging, the drop area shows green when it fits and red when it doesn't, and a drop that doesn't fit snaps back.
    - **Saving:** a drop saves at once through the same server-side conflict check and edit history as the dialog, then shows "Moved to Courts 3–4, 5:00–6:30pm" with an **Undo** link.
    - **Series:** a drop on a series booking asks first, with the same choices as the dialog: "Change just this one" or "Change this and all that follow". Cancel snaps it back.
      - For "all that follow", every later date is checked at the new time and courts. If any clash, nothing is saved; the dates and the bookings in the way are listed, with "Change just this one" still offered.
    - Drag needs a mouse or touch; the edit dialog is the keyboard way to do the same thing.
- **Staff `/staff/courts/print`:** a printable day sheet per site for the desk.
- **Home:** the hero (option 1, Photo) shows two columns for the open site, 60-min and 90-min reservations, each listing the next three start times with the capacity count above, e.g. "2 available 4pm–5pm" (RTC-01). It reads from the same projection. Each site's panel also has the 14-day availability link (Site hours, above).

The prototype `Prototypes/prototype-3-court-lines.html` (Court availability screen, with the staff toggle) demonstrates the grid, the dialog, the preview line and conflict checking.

## Verification
- **Conflicts:** create overlapping bookings and check that the second is rejected with the clashing booking named. A multi-court booking conflicts on any of its courts.
- **Hide names:** with it on, the public page source contains no member, student or PCT names. With it off, the names appear.
- **Series:** a weekly series across Dec 25–31 skips the closure dates; editing one occurrence doesn't change the others.
- **Outdoor:** shows 14 courts, numbered 1–14, and its hours follow the outdoor site hours.
- **Phone width:** at 375px there's no sideways scroll of the page itself and the grid scrolls inside its own wrapper.
- **Capacity count:** at 3:40pm the hero counts from 4:00. Courts that are free now but booked at 4:30 aren't counted for 90 minutes. Court 4, free the whole time, counts as 1. In the prototype sample the home hero's 90-min column reads 1, 1 and 1 for 4:00, 4:30 and 5:00 (the 5:00 one is Court 4 → Court 3 → Court 5 or 6), and its 60-min column reads 2, 1 and 1.
- **Drag and drop:** dragging a two-court booking onto two free side-by-side courts saves it, and Undo puts it back. A drop that overlaps another booking or runs past closing snaps back without saving. A booking with a court move can't be picked up. Dropping a series booking asks "just this one" or "this and all that follow". "Just this one" leaves the others where they were, and "all that follow" moves every later date, or saves nothing and lists the clashes if any date doesn't fit.
- **Court moves:** a booking with a move saves one segment per stretch. Each segment is checked for conflicts, and the grid shows each part labelled "moves to Court 3 at 4:30pm" or "moved from Court 4".
- **Multi-court:** Courts 1 and 3 together (not side by side) show as two blocks, not one block covering Court 2.
- **Site hours:** a closure exception removes that day's slots from the grid and the open times, and marks the site closed in the hero. A date between seasons shows "Closed for the season". The hero's "See court availability" link replaces "Courts available on {date}" exactly 14 days before the next opening, and opens that site's courts page.
- **Close now:** it closes the rest of today, lists the affected bookings without cancelling them, and Reopen restores the slots.
- **Rain plan:**
  - **Banner:** moving two classes inside shows the home banner naming both. The Outdoor grid marks them "Moved inside" and counts those courts as open.
  - **Courts:**
    - A 3-court class with 3 indoor courts free gets them ticked.
    - A 4-court class with only 3 free gets 3 ticked, plus the warning.
    - Two overlapping classes never get the same indoor court.
  - **Types:** a Private Lesson can be moved inside and keeps its players; a Reservation or PCT booking has no Move inside option. The banner lists classes only.
  - **Billing:** a moved private lesson shows once in the Fees report, as its indoor booking.
  - **Undo:** Move back outside clears both flags and cancels the linked indoor bookings. The next day the banner is gone without anyone touching it.
- **Reports:** day, week and month totals match the bookings in the range. A non-member is charged the guest fee, and a shared court fee splits to 100%.
