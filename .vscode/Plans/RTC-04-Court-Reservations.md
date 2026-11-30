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
  - Each site's hero panel has a **See court availability** action link (no underline) above the address line when the site has open hours in the next 14 days. It opens that site's courts page (`/courts/indoor` or `/courts/outdoor`).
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

## What the desk's paper sheets show (Terry's photos, Indoor, Nov 21–23, 2026)
One sheet per day: courts 1–6 as columns, 7:00am–11:00pm in half hours, each booking an arrow over its rows with names. Saturday was photographed late in the day, Sunday and Monday the same evening, so not yet fully booked. Used to shape Phase 3's mock bookings; no names leave the photos.
- **Types seen:** reservations (singles and doubles, a family), private lessons ("w/{pro}", often back to back on one court for hours), classes as red crosses over several courts (Junior Development, Quickstart, APD, Saturday Afternoon Live, Senior Doubles, Boot Camp), PCT marked **Seasonal** (often 2–4 courts at once), leagues (USTA across 4 courts for 3½ hours), and a group's standing slot ("3.5s").
- **Club events:** Monday's **Turkey Tennis**, an annual group hit across all 6 courts for 1½ hours, no charge (staff log members as they walk in). It's rare; a Class/Program booking with its own name covers it (Terry, 2026-11-24; maybe an Event later).
- **Marks on a name (open for Phase 4):** (M) member, (P) public, N/C no charge, CASH or CHARGE, and others (PC, PA, MF, JD on a parent's booking). N/C is the No Charge rate on the player; how they paid is the player's Paid button (Cash or Credit; Terry, 2026-11-28).
- **Load:** weekends are busy 8am–2pm (classes and lessons) and again from 3:30; weekday mornings are seniors and doubles groups, early afternoons lessons, evenings lessons, PCT and classes until 9.

## Mock bookings until Phase 4 (approved 2026-11-25)
Home's hero needs availability counts before reservations exist.
- **Where:** RTC-02 puts the capacity count, shared by Home and Courts, in the Courts feature. `Pages/Courts/Services/CourtDay.cs` gets `LoadAsync( db, site, date )`, each court's booked half-hours with the public label (Reservation, Permanent Court Time, the class name, Private Lesson), and `Capacity( day, start, length )`, the capacity count (whole courts free first, then chains of courts). Home's hero calls only these two.
- **The mock:** until Phase 4, `LoadAsync` reads `Pages/Courts/Services/MockBookings.cs`, a typical week in code: Indoor's Saturday, Sunday and a weekday (Monday's sheet without Turkey Tennis) from Terry's photos, booking types and class names only, no names. Any date takes its weekday's template, cut to that day's site hours (`SiteHours`). Outdoor has no sheets; Claude guesses a summer day (Junior Development mornings on 4 courts, a few reservations, evening leagues) until summer sheets exist.
- **Phase 4** deletes `MockBookings.cs` and makes `LoadAsync` read `Booking` and `BookingSegment` through `PublicBookingView` (done in RTC-15 step 1, 2026-11-28; the mock week is now the importer's sample bookings). `Capacity`, Home and the courts pages don't change. The site doesn't go live before Phase 4, so the mock never reaches the public.

## Rain: moving outdoor classes and lessons inside
Outdoor classes, programs and private lessons sometimes move to the Indoor Site because of rain. Staff need to flag that in seconds, and the public need to see it straight away.
- **Which bookings:** only Class/Program and Private Lesson bookings can be moved inside. Reservations and PCT are cancelled and rebooked by hand.
- **Quick action:** staff use **Rain plan** on the Outdoor grid in staff view.
  - It opens a list of that day's outdoor Class/Program and Private Lesson bookings, all ticked, with an optional "from" time for afternoon storms.
  - **Move inside** flags the ticked ones, then books indoor courts for them one at a time (below).
- **Per booking:** the edit dialog for an outdoor Class/Program or Private Lesson booking has a **Move inside (rain)** button, for that one booking. It runs the same indoor booking step.
- **Booking the indoor courts:** the indoor booking dialog opens once for each ticked booking, earliest first, titled "Move inside 1 of 3". "Class" below means either type.
  - **Prefilled from the outdoor booking:** the same type, date, start and length, plus the program name and instructor (Class/Program) or the instructor and players (Private Lesson). Staff can still change the start or length.
  - **Courts:** it tries a 1:1 match, the same number of indoor courts as the class uses outdoors, each free for the whole time. The Suggested logic picks them, and courts taken by earlier classes in the same run count as busy.
  - **If 1:1 doesn't fit:** it ticks as many free courts as it can, up to the class's own count, and warns, e.g. "Junior Development uses 4 courts outdoors; only 3 are open indoors 9:00–10:30". Staff can pick a court that runs out early to start a chain, or change the time. If no court is free all the time, nothing is ticked.
  - **Buttons:** Save books the indoor courts and moves on to the next class. **Skip** leaves that class flagged as moved inside but with no indoor booking, for the desk to sort out.
  - **The link:** each indoor booking stores `RainFromBookingId`, pointing to the outdoor booking. The staff grid shows "Rain: from Outdoor courts 1–4" on the indoor block, and the public sees the class name as usual.
- **What it sets:** `Booking.MovedInside`, plus who set it and when. It applies to that date only, never to the series.
  - The Outdoor grid shows the block hatched and labelled "Moved inside", with a cloud-rain icon in the block beside its delete icon (Terry's `Downloads\cloud-rain-solid-full.svg`, 2026-11-28), and the court counts as free. Until then moved-inside bookings stay off the staff schedule.
  - The open times and the hero's counts treat that court as open.
  - **Billing:** the Fees and Ball machine reports skip a booking flagged `MovedInside`, because its indoor booking is billed instead. The Use report counts its outdoor courts as open. The Bookings report still lists it, marked "Moved inside".
- **Home banner:** turns on automatically while any Class/Program booking that day is flagged, and sits above the hero in the alert style. Private lessons aren't listed; the pro tells the student.
  - It lists each class and time, e.g. "Rain: today's outdoor classes are at the Indoor Site, 2700 Country Club Rd: Junior Development 9:00am, Tiny Tots 10:30am".
  - It names the Indoor desk phone, and it switches itself off at the end of the day.
  - Staff can edit the wording before it shows.
- **Undo:** **Move back outside** on the same screen clears the flags and the banner. It lists the linked indoor bookings, ticked, and cancels them on confirm.

## Booking types and what the public sees
A player's name shows publicly only when that member's **Display My Name on Reservations** flag (on the member list) is on; guests' names never show. This replaces the booking's Hide names toggle (Terry, 2026-11-24; approved 2026-11-25).

| Type | Public sees | Staff see |
|---|---|---|
| Reservation | "Reservation" + the names of players whose Display My Name is on | Every player (guests marked G), notes |
| Permanent Court Time | The group name, which starts as "PCT" (e.g. "PCT Hanson group") | Group name, notes |
| Class / Program | The class or program name (e.g. "Junior Development") | Name, notes |
| Private Lesson | "Private Lesson", "with {instructor}" if one was entered, and any student whose Display My Name is on | Student, instructor, notes |

The public grid is built from a **projection** (`PublicBookingView`) that includes only the names the public may see. Other names never reach the public page's HTML or JSON, so it isn't just CSS hiding them. It's a C# record and query in the Courts feature, not a SQL view, and its PCT label is the group name ("PCT"), where the mock said "Permanent Court Time" (approved 2026-11-28, RTC-15 step 1).

Whole-site closures use site hours exceptions (below). A **Closed** booking type covers a single court under repair, showing "Closed" plus its reason (confirmed for the first implementation, 2026-11-16; the reason is required, Terry, 2026-11-29).

**Closed over existing bookings (Terry, 2026-11-29; built after Edit, delete and History, RTC-15 step 8a):**
- Closed can take any time on one or more courts for the whole time: every court is offered, booked or not, and there are no moves.
- A danger alert in the dialog warns that bookings in that window will be cancelled or shortened, and asks staff to reschedule any reservations before closing the court if they can.
- **What happens to each booking on a closed court in the window:** wholly inside it, cancelled; overlapping one end, shortened to the time outside it; running through the whole window (before and after), cancelled, since a booking can't be split in two; also on other courts then (a class on Courts 1 and 2), it only loses the closed court. Cancelling and shortening are step 8's delete and edit, with their History rows; a series date closed over becomes that date's exception (step 9).
- **Save's confirm lists:** each cancelled or shortened Reservation's players to contact, and whether each gets an email; a PCT booking's group name only (it has no players; a PCT table with members is in RTC-11); "Let {pros} know the court is closed." for lessons (each pro once); and "The following classes were cancelled: …".
- **Email:** each Reservation player with an email gets a plain-text email naming the reason ("cancelled", or "shortened to 4pm–5pm"), sent through the email stub (logged in Development) until the booking email's prototype (RTC-15 step 16) styles it.

## Data
| Table | Columns |
|---|---|
| `Site` | See [RTC-07](RTC-07-Schema.md): name, phone, booking window (days ahead) and other settings. Slots are 30 minutes at both sites |
| `CourtRate` | See RTC-07: Court Time, Prime-Time, PCT, No Charge, Custom and the club's promotions (Family Day, packages, punch cards), each with an hourly price per court and the times it applies |
| `SiteSeason` | ID, site, name, first date, last date, `BallMachineCount`, note |
| `SeasonHours` | Season, weekday, open time, close time (several rows per weekday allowed) |
| `SiteException` | ID, site, first date, last date, kind (Closed / Special hours / Extra opening), open and close time (nullable = whole day), reason, `ShowBanner`, banner text, created by and when |
| `Court` | ID, site, number, display name, active. No tiers: outdoor courts 1–14 are treated like indoor 1–6 |
| `BookingSeries` | ID, site, weekdays, start time, end time, first date, last date (required), type, `GroupName`, `ProgramName`, `Instructor`, notes, created by and when. Not used for Reservation bookings |
| `Booking` | ID, site, date, start, end (local time), type, `GroupName` (PCT's public group name, "PCT" by default), `ProgramName`, `Instructor`, `BallMachine` (Reservation only, for billing), `MovedInside` with set by and when (outdoor Class/Program and Private Lesson only), `RainFromBookingId` (nullable; on the indoor booking made for a rained-out booking), notes, series ID (nullable), `IsException`, created and updated by and when, cancelled at |
| `BookingSegment` | Booking, start, end, court. One row per court per stretch of time. A plain booking on Courts 1 and 2 has two rows. A booking that moves from Court 4 to Court 3 at 4:30 has one row for Court 4 (4:00–4:30) and one for Court 3 (4:30–5:00). Conflicts are checked on these rows |
| `BookingPlayer` | Booking, sort order, `MemberId` (a typed guest is a `Member` row too, 2026-11-28), `Name` (as typed, kept even when linked), `IsMember`, `GuestFeeWaived` (this booking only), `PaidBy` (null, Cash, Credit; 2026-11-28), `CourtRateId` (the rate this player pays) and `RateCents` (its hourly price when booked). Used by Reservation and Private Lesson bookings |
| `Member` | ID, first name, last name, email (booking emails go here), phone, `NoCharge` (defaults that player's rate to No Charge), `DisplayMyName` ("Display My Name on Reservations"), `IsGuest` (added from a typed name, 2026-11-28), active. No booking count: the picker's "busiest first" is a query. Membership type, `HasDaytimePackage` (a member who bought the Weekday Play Package, defaulting their rate to it) and notes were left out when the table was built (Terry, 2026-11-28); tracking bought packages is RTC-10 question 10 and RTC-11. The made-up members are sample data (`Import:SampleData`); the club's list comes from Terry's CSV through a one-time import |

### Rules
- **Conflicts:** a booking can't overlap another active booking on the same court. This is checked on the server in a single transaction, and a unique index on (court, slot) rows is a backstop. So when two staff book the same court at once, the first save wins and the second is rejected with the clash named (2026-11-18). Other booking edits follow admin content: the last save wins.
- **Series:** saving a weekly series writes one `BookingSeries` row (the rule) and one `Booking` row per date, each pointing back to it with `SeriesId`. The last date is required, so every date can be written when the series is saved; there are no open-ended series.
  - Each date is its own row, so it's checked for conflicts on its own. Any date that clashes is listed for staff to skip or move, and isn't silently dropped.
  - **Edit one date:** change that row and set `IsException`. The rest of the series is untouched.
  - **Edit this and all that follow:** split the series at that date. The old series gets `LastDate` set to the day before. A new series is created from that date with the new details, and its future, non-exception rows are regenerated. Later dates that can't take the change are listed under Conflicts, and staff choose Leave Original Bookings or Cancel Original Bookings (Terry, 2026-11-30). Until can be changed here: later adds weeks, earlier cancels the dates after it (Terry, 2026-11-30).
  - **Delete one date:** cancel that row (soft delete).
  - **Delete this and all that follow:** cancel future rows from that date, and set the series `LastDate` to the day before.
  - "Delete every future booking in the series" was dropped (Terry, 2026-11-30): open the next date and delete it and all that follow. Past rows are never changed or deleted, so reports stay correct.
  - **Effort:** a modest add-on. Because every date is a real row, there's no recurrence maths at read time. Grids, conflicts and reports query `Booking` and `BookingSegment` the same way for one-off and repeating bookings. The extra work is the split-and-regenerate step and its conflict list, plus tests around exceptions. This is the Outlook/Google Calendar model staff already know.
- **Edit and delete in the dialog:** in staff view, clicking a booking opens it in the same dialog, titled "Edit booking", with a trash-can icon button in the top right.
  - **Past days (Terry, 2026-11-29):** only Admin changes or deletes a booking on a day already past (to fix a mistake); other Bookings staff open it read-only. Paid can still be set from Payment Needed on any day.
  - **History (Terry, 2026-11-29):** every add, change, Paid and delete is recorded, but nothing on the booking page or in the dialog shows it; a report in the admin Reports section comes later (RTC-11 "Booking history page").
  - For a series, a note at the top says which series it belongs to, with "Change just this one" or "Change this and all that follow".
  - Delete opens an inline confirm. For a series it offers "Just this one" and "This one and all that follow".
  - Repeat can't be changed while editing; the series options above cover it, with Until on "this and all that follow".
- **Quick delete from the grid:** in staff view, each booking block on the full schedule has a small trash-can icon button in its top-right corner. It opens a small confirm dialog without opening the editor, with the same "Just this one / This one and all that follow" choices for a series. Delete has focus when it opens. The trash can inside Edit booking stays as well.
- **Cancellation:** a soft delete (`cancelled at`). It frees the slot and keeps the audit trail. The policy text (24-hour refunds) stays in content and isn't enforced here.
- **Time:** all times are stored in local time (America/Chicago) for a single-site club. Daylight-saving change days are handled by slot index.
- **Ball machines:** the club has two. In summer one is at each site; in winter both are indoors. The count is `BallMachineCount` on each `SiteSeason` row (Indoor summer 1, Indoor Sept–May 2, Outdoor 1), so it follows the season without anyone changing it. A save is blocked if it would put more machines in use at that site than its season allows at any overlapping time ("Both ball machines are booked 4:00–5:00 on Courts 2 and 5"). The booking dialog and the grid show when machines are in use.
- **Repeats:** Reservation bookings never repeat. PCT, Class/Program and Private Lesson bookings can be weekly series.
- **Court moves:** each move starts a new segment, at any half hour and with no limit on how many. A move time has to fall strictly inside the booking, and every segment needs at least one court. A segment with several courts must have all of them free for the whole rest of the booking.

## Booking dialog (staff)
The approved design is `Prototypes/prototype-3-court-lines-v2.html` (Terry, 2026-11-25; round 3 with the public view, Paid, Guest Fee, Save's confirm and payment needed approved 2026-11-28): turn on staff view, then use quick-book, Book Other Time or an open slot on the Full Schedule. Every drop-down is the picker (RTC-05 pattern 14, with the extras under Players), and labels, titles, headers and buttons are title case.
- **Opening it:** an open slot on the Full Schedule (that court and start), a quick-book time (that start and length, no court yet, so **Use This** books it), or **Book Other Time** (no start: "Choose a Start", and the Suggested line asks for one).
- **First row: Start | Length.** Length is 1 Hr / 1½ Hr / 2 Hr / Other. Only Other shows an End Time picker.
- **Suggested** (under the Court Availability grid, and only while some court row is still "Choose Courts" or no start is chosen; Terry, 2026-11-29): it plans from the first court row not yet chosen, keeping the rows above it and never picking the court just left, so a clicked court that's free only 30 minutes reads "Court 1 9:30–10am → Court 2 10–11am" and Use This fills the whole path (Terry, 2026-11-29). Book Other Time plans from the start. It's the chain with the fewest court changes, from the same logic as the capacity count, e.g. "Court 4, the whole time (or 5, 6)" or "Court 4 4:30–5:30 → Court 3 5:30–6:00 → Court 5 6:00–6:30". **Use This** fills in the court rows. If nothing fits, it reads "No reservation possible 4:30–6:30pm. Try another start time or length."
- **Courts**, as a chain of rows, each one line on a mist band. The first row has a green left edge: **At 4:00pm,** use [courts]. Above the first move one line reads "Then do the following moves:", and each move row has an ochre left edge: **At 5:30pm,** use [court] … Remove (never "Then at … move to"; Terry, 2026-11-24). A move row's time is a picker when there's more than one choice: any half hour after the row above starts, up to when that row's court runs out; changing it keeps the row's court if it still works there and drops the rows after it (Terry, 2026-11-29, replacing "a row's time is set by the row before").
  - **Start Over (Terry, 2026-11-29):** at the right of the first row once any court is chosen; clears every row to "Choose Courts", so Suggested shows again.
  - **Add a Move (Terry, 2026-11-29, for picky callers):** at the right of the last row when it's one court free to the end and another court can take over later; it adds a move row at the first half hour another court can. On a move row the court being left is disabled.
  - **The court picker:** one line per court, with how long it's free from that row's time: "Court 1 (1.5 hrs free)". In move rows the hours stop at what's needed to finish the booking, so a court free longer shows only the time left.
    - Courts with 0 hrs free are disabled.
    - A court that's free for only part of the booking is disabled when no chain of courts can finish the booking after it runs out.
    - If no chain at all can cover the booking from that row's time, every court is disabled and the list starts with "No reservation possible" and a divider.
  - **Several courts at once:** only in the first row (mostly for PCT and classes). Only courts free for the whole booking can be picked together (e.g. Courts 5 and 6), each with the picker's dot; the menu stays open while picking. Move rows always take one court.
  - **A court that runs out early:** picking it makes it the only court in that row, and a move row at the time it runs out is added by itself, with its own picker of hours free from then.
  - **Remove** on a move row only shows when some court is free from the row before's time to the end. Remove deletes that row and any after it; it keeps the row before's court when that court is free to the end (a move added with Add a Move), and otherwise clears it so staff pick a court that covers the rest.
  - **Unpicking a court:** only the first row's courts that are free the whole time toggle off with a second click; any other court just replaces the choice. Start Over is the way back (Terry asked, 2026-11-29).
  - Picking a court in an earlier row drops the rows after it and rebuilds from there.
  - **Save checks:** a court is chosen in every row, the rows cover the booking from start to end, and no chosen court clashes with another booking. A clash names the booking in the way. A Reservation also needs at least one player, a Class / Program a program, and a Custom rate a valid price.
- **Court Availability** (always shown, no toggle): a small grid with courts as columns and half-hours as rows, from an hour before the booking to an hour after (around now while there's no start). Open cells are light grey, booked dark grey with a fine hatch, as Open Times. It doesn't outline the booking or label what's booked.
- **Type** (Reservation by default), with the Ball Machine switch beside it in the same row, vertically centred on the Type box's midline (Reservation only). Right after the switch's label, "{N} Free": the season's machines less those booked at any time the booking covers; at 0 Free the switch is off and disabled (Terry, 2026-11-28). Then fields by type:
  - **Reservation:** Players, **Ball Machine**. No Repeat. (Anyone can reserve, so the type is "Reservation", not "Member".)
  - **Permanent Court Time:** **Group Name**, filled with "PCT" when the type is picked; staff keep it or add the group's name ("PCT Hanson group"), and an empty one saves as "PCT". It's shown publicly. Repeat. No players or rates: a PCT group buys its court time for the whole season up front, so the club doesn't track who plays or charge per booking (2026-11-17). From RTC-15 step 9a it also picks a PCT group (Members, below).
  - **Class / Program:** a **Class or Program** picker with a search over every program, grouped (Juniors, Adults & Seniors, Club Events), and "Use '{typed}'" (Enter too) for a name not in the list, kept on the booking. Required. Repeat.
  - **Private Lesson:** Instructor (optional), Players, Repeat.
- **Players:** one multi-select picker over the member list (Terry, 2026-11-24), with no Member switch.
  - Busiest reservers first, up to 100, and the server sends more as staff type. "Busiest" is a query over each member's non-cancelled bookings in a recent window (e.g. the last 12 months), never a stored count (Terry, 2026-11-25).
  - Each line shows the member's email, "Name shown publicly" when their Display My Name is on, and an N/C chip (the admin chip) for a No Charge member.
  - Picking anchors a member at the top with a glowing dot; clicking a dotted one removes them; many can be picked. The search clears after each pick.
  - A search that matches no member offers "Use '{typed}' as a guest" (Enter too), anchored with a G chip. Guests' names never show publicly.
  - **Typed guests join the member list (Terry, 2026-11-28):** when the booking saves (not when typed, so a closed dialog adds nobody), each typed guest is added to `Member` with `IsGuest` set, so the picker finds them by name next time (still with the G chip; guests count in busiest first) and the Fees report has a row for them. A typed name needs a first and a last name (split at the last space) and is saved in Title Case, so "pat quinlan" becomes Pat Quinlan. A name matching a guest already in the list shows that guest in the results, so staff pick them instead of adding a second. No member management happens in the dialog; staff tidy guests on the Members page (Reports and Members, below).
  - **A player already booked then (Terry, 2026-11-28):** a player on another booking that overlaps (a family booking two courts, say) is allowed. Save first asks "{Name} is already booked {time} on Court N. Book them here too?", and never blocks.
  - **How many players:** a Reservation or Private Lesson takes any number; a lesson is usually 1 or 2, but a pro may run a small group, with no prompt (Terry, 2026-11-28).
  - **Guest Fee (Terry, 2026-11-28):** for a guest, the rate menu's **Rates** column header has a **Guest Fee** switch, right-aligned, on by default; turning it off waives the $10 fee for this booking only (`BookingPlayer.GuestFeeWaived`), for a real member not in the list yet. The rate's initials read "CT w/GF" while the fee is on. `IsMember` stays as it is.
  - **Confirm on save (Terry, 2026-11-28):** when the booking adds a new guest, or any guest (new or already listed) has the Guest Fee off, Save first shows a confirm: "The following guests will be added to the database or have their guest fee waived for this booking. Please confirm the information is correct.", then each as "{Last}, {First}" with a **To Add** and/or **Fee Waived** chip.
  - **Paid (Terry, 2026-11-28, the sheets' CASH or CHARGE):** each player row has an icon button after the rate; it opens a small menu, **Cash** and **Credit**, with the picker's dot, a tap toggling one on or off (`BookingPlayer.PaidBy`). The button shows a money bill for Cash, a credit card for Credit, and a faded, disabled-looking money bill when not paid. Terry's icons: `Downloads\money-bill-1-wave-solid-full.svg`, `credit-card-regular-full.svg`.
  - **Payment needed for staff (Terry, 2026-11-28, prototyped in v2 round 3):** a danger callout above the staff's Open Times or Full Schedule lists each unpaid player on a Reservation or Private Lesson that day, all day (not only once the booking has started; Terry, 2026-11-28), with the court and time, until the payment is set. "Payment needed" means a player not yet paid. A name opens a small menu: **Cash** and **Credit** set that player's Paid in place, then a divider and **Open Booking** for anything more (Terry, 2026-11-28). The booking blocks carry no danger marks; the callout is enough (replacing the bottom accent and danger dividers). Browser notifications for it are in RTC-11.
  - Closed, the picker lists the players, each with their rate's initials: "Gus Halvorsen (NC), Priya Raman (PT), Pat Quinlan (G, C $15.50)". When the names are cut off, hovering them opens a popover (as admin's list popovers) listing every player and rate in full. The text stops before the picker's chevron.
  - **Rate per player:** each anchored player has a rate picker beside them in the list (under them on a phone), vertically centred; hovering a player's row shades the whole row, the rate picker staying white. Options read with their initials ("Prime-Time (PT)") in two columns, **Rates** (Court Time, Prime-Time, No Charge, Custom) and **Promotions** (e.g. Sunday Is Family Day, Punch Card), the menu's right edge on the picker's.
    - **PCT is never offered:** it's a reservation type. The player rate picker leaves out built-in rates by rules Terry gives, matched on the rate's kind, not its name, since staff can rename rates; PCT is the only one (Terry, 2026-11-24, 2026-11-25, confirmed 2026-11-28).
    - **Default:** No Charge for a No Charge member; otherwise whichever of Court Time and Prime-Time has a time window covering the start. It follows the start until staff pick a rate. A promotion that isn't available on the booking's date is listed but disabled.
    - **Custom** shows a "$ per hour" text box left of the rate picker, with no spinner: "15", "$15" and "15.50" read as prices; anything else, or zero, stops the save with "Type an hourly price … e.g. 15 or $15.50" and reopens the list on that box.
    - **What windows do (2026-11-18, approved by Terry):** a rate's When rows only choose the default. They never hide a rate from the picker or block a save. If windows overlap (Court Time set to every day, open to close), the first rate in admin order whose window covers the start is the default. If no window covers it (or no rate has When rows), the default is Court Time. Staff help for Court Details will explain this (RTC-03).
  - **Deleting a rate** (Court Details): the confirm dialog adds a warning naming how many bookings from today on (not cancelled) have a player on that rate, e.g. "3 upcoming bookings use this rate. They keep it; new bookings can't pick it." Built with the booking tables (2026-11-17).
- **Booking email:** saving emails the booking to each picked member who has an email. The HTML email gets its own prototype, done last (Terry, 2026-11-24).
- **"The public will see" line:** hidden for now (Terry, 2026-11-25); the prototype keeps a switch so Terry can show the club (RTC-10 question 6).
- **Desk Notes** (staff only), and the conflict message naming the clashing booking.
- **After a save (Terry, 2026-11-24):** a **Booking Saved** (or **Booking Updated**) dialog with a green top edge, headed **Tell the Caller**: a speech bubble whose arrow points at the heading, with the booked sentence in bold ("Court 4 is booked Wednesday, November 4, from 4:00pm to 5:00pm.", or each "At {time}, use Court N" for a booking with moves), then Type, Group Name / Program / Instructor, each player with their rate, Ball Machine, Repeats with the number of bookings, who's emailed, and Desk Notes; the last row has no rule above the footer. **Done** has focus. Deletes still show a short message.
- **How a player paid** (the sheets' CASH or CHARGE): the Paid button under Players (Terry, 2026-11-28).
- **As built for a Reservation (RTC-15 step 5, approved 2026-11-28; RTC-05 pattern 43):**
  - Type listed only Reservation until step 6 added the other types (below).
  - An open half hour on the staff Full Schedule opens the dialog on that court and start (mouse or touch, light blue hover); Book Other Time is the keyboard way.
  - Save's confirm is worked out on the server: Save sends the booking, and the server answers with a problem, a confirm (players already booked at either site, the other site named before the court; guests to add or with the fee waived), or the saved booking. Confirming re-sends it.
  - **A promotion is offered** inside its Available dates and, when it has When rows, only on days they cover (Sunday Is Family Day is disabled Monday to Saturday); one not offered is listed but disabled, and the server refuses it. For promotions this is the exception to "windows only choose the default".
  - A typed guest whose name matches a guest already listed (two staff adding the same name at once) is saved onto that guest instead of adding a second.
  - **Today's earlier start times (Terry, 2026-11-28):** only Admin can book a start before the half hour under way (a walk-in recorded afterwards); Bookings staff start from the current half hour. Past days have no dialog and the server refuses them. Whether another role (or Bookings) gets this is in RTC-11.
  - Booking Saved has no Email row until the booking email (RTC-15 step 16), and a new booking writes no history row until History (step 8).
  - The dialog's Cancel is a grey button (`btn-secondary`), like admin's (Terry, 2026-11-29).
- **As built for the other types (RTC-15 step 6, approved 2026-11-29; RTC-05 pattern 43):**
  - Type lists Reservation, Permanent Court Time, Class / Program, Private Lesson and Closed. Each type's one field sits beside Type, where Ball Machine is for a Reservation: Group Name (filled with "PCT" when picked, blank saves as "PCT", no note under it), Class or Program, Instructor (Optional), Reason (required).
  - **Class or Program** lists the site's programs that aren't deleted, disabled ones included (a class may run while its public page is off; the club is asked in RTC-10 question 12), in admin order with Adult before Senior under Adults & Seniors, and Club Events: events at the site or club-wide that aren't deleted, by title. A typed name is kept on the booking only; no program is added.
  - **Instructor** lists every Enabled pro, with or without a Bio, for both sites, with no typed name; None first.
  - **A Private Lesson needs no player**, so a pro can hold a court before the student is known; its players get rates and Paid as on a Reservation.
  - Changing the type keeps the players picked, hidden while the type takes none; only a Reservation or Private Lesson sends them, and only a Reservation a ball machine.
  - Group Name, Reason and a typed program are 100 characters at most.
  - Booking Saved names the type's field (Group Name, Program, Instructor or Reason), Players only when there are any, and Ball Machine only for a Reservation; a Closed booking reads "Court 5 is closed {day}, from … to …".
  - Repeat came with series (step 9, below).
- **As built for Payment Needed (RTC-15 step 7, approved 2026-11-29; RTC-05 pattern 42):**
  - The callout sits under the date row, above Open Times or the Full Schedule, for staff on any day, past and future included, so the desk can catch up on a payment later. The "no past days" rule is only for new bookings.
  - Each unpaid player is listed by the booking's start, as "{First Last} Court N, 10am–11:30am" (the courts the booking starts on and its whole time), with no "(G)" for a guest, as v2 has it. With nobody unpaid there's no callout.
  - A name's menu has Cash and Credit; picking one saves at once and the callout redraws without that name, with focus on the next name. No toast: the name leaving the list is the confirmation.
  - Open Booking comes with Edit Booking (step 8). Until then setting Paid writes the booking's Updated By and At but no history row.
  - The 2-minute refresh redraws the callout too, except while one of its menus is open.
- **As built for Edit and delete (RTC-15 step 8, approved 2026-11-29; RTC-05 pattern 43):**
  - A click anywhere on a staff Full Schedule booking (or Tab to its title and Enter) opens it as **Edit Booking**, filled from the booking; its own courts and ball machine count as free while edited. Save Changes repeats every check and confirm, then **Booking Updated**. Open Booking sits under a divider in Payment Needed's name menu.
  - Delete's confirm (the dialog's inline one and quick delete's) reads "{Type}, Court N, 9am–10:30am will be cancelled and its courts will be free again." (Terry, 2026-11-29: it hasn't happened yet). After a delete, a Bootstrap toast at the bottom right: "Deleted: … , Monday, November 30."
  - Past days: Admin edits and deletes; other Bookings staff get a read-only **Booking** dialog and no trash cans.
  - **Rates on an edit:** a player kept on the same rate keeps the price they were booked at; a rate since deleted or a promotion no longer offered stays allowed for a player who already has it.
  - Bookings staff can keep a start already past today when editing (to extend it); moving to another past start is Admin only.
  - Save's confirm on an edit asks only about what's new (the booking's own players aren't "already booked"; a guest already fee-waived on it isn't listed again).
  - A booking deleted meanwhile: opening it says so in the toast and redraws; saving or deleting it shows the problem. Players' names stay as booked.
  - History: every add, change, Paid and delete writes a `ContentHistory` row (`TableName` "Booking") with only the labels that changed, shown nowhere yet (RTC-11).
- **As built for Closed over existing bookings (RTC-15 step 8a, built 2026-11-29, approved by Terry 2026-11-30):**
  - With Closed picked, the court rows offer every court while the site is open, each marked "(free)" or "(has bookings)"; there's no Suggested and no Add a Move. The Court Availability grid still shows what's booked. When a chosen court has a booking in the time, a red alert under the grid: "Bookings on these courts in this time will be cancelled or shortened when you save. If you can, reschedule any reservations before closing the court."
  - **A booking on several courts at once** (a class on Courts 1, 2 and 3) loses only the closed courts, for its whole time, so it stays one stretch the dialog can edit. Claude's call, kept by Terry (2026-11-30): the dialog only takes several courts in the first row, for the whole booking, and offers no Add a Move from it, so "Courts 1–3, then 2–3, then 1–3" can't be shown or edited. A booking on one court has nothing left to keep, so it's shortened or cancelled.
  - **A booking that moves courts** is trimmed piece by piece; if what's left isn't one unbroken time, it's cancelled.
  - **Save's confirm** (red Close and Notify button): Bookings Cancelled or Shortened ("Reservation, Court 4, 11am–12:30pm: cancelled", "…: shortened to 5pm–5:30pm", "…: loses Courts 1 and 2"); Players to Contact (Reservations only, each "emailed at …" or "no email: call them"); PCT Groups to Tell; "Let {pros} know the court is closed."; "The following classes will be cancelled: …".
  - **Booking Saved** repeats it as facts: Bookings Changed, Emailed, Call (No Email), PCT Groups to Tell, Pros to Tell, Classes Cancelled.
  - **Email** (plain text, through the stub): subject "Court reservation cancelled: Monday, November 30" (or "changed"), naming the closed courts, time and reason, the player's reservation and what happened to it, and the site's phone to rebook.
  - Each changed booking gets its history row (Modified, or Deleted when cancelled); a series date is marked an exception.
- **As built for Series (RTC-15 step 9, approved by Terry 2026-11-30, with Claude's calls kept; RTC-05 pattern 43):**
  - **Repeat** (a new Permanent Court Time, Class / Program or Private Lesson only) beside Desk Notes' row: "Does Not Repeat" or "Every Week on {the booking's weekday}". **Until** shows with the weekly choice: a date box starting on the season's last date and never past it (Terry, 2026-11-30), also when Until is changed on an edit, with "Creates N weekly bookings. Each one can be changed or cancelled on its own later." under it. One weekday per series, as v2 has it (Claude's call; "chosen days" in Screens below would mean several series today).
  - **Saving** checks every date. A date the site is closed, not open the whole time, a court no longer in use, or a court someone else holds goes under **Dates Skipped** in Save's confirm ("Tuesday, December 15: Court 2 is already booked 9pm–10pm: Cardio Tennis"); confirming saves the series without them, and Booking Saved lists them again. Staff book a skipped date on its own (Claude's call: no "move" inside the confirm). A player already booked is asked about per date, with the date named.
  - Booking Saved's **Repeats** reads "Every Tuesday, until December 29 (4 bookings)". A series that ends early on a split or delete still reads from its last real date.
  - Each date is its own booking with its own history row; a guest typed in is added once and shared by every date. Only the date in the dialog takes Paid as set; the later dates start unpaid (Claude's call).
  - **Editing a series date:** the note "Part of a weekly series: **Every Tuesday, until December 29**." with **Change Just This One** (the default) and **Change This and All That Follow**; Repeat isn't shown. Just this one marks the date an exception. All that follow changes every later date not changed on its own; those already changed move to the new series as they are, and each later date keeps its own players' Paid. A Reservation or Closed can't be "all that follow". Booking Updated reads "… Changed this date and the 3 that follow." or "Changed this date only. The rest of the series is unchanged."
  - **Conflicts (Terry, 2026-11-30):** later dates that can't take the new time or courts are listed under **Conflicts** in Save's confirm, with a picker that starts blank (Choose What Happens): **Leave Original Bookings** keeps them as they were, marked as changed on their own; **Cancel Original Bookings** cancels them. Save asks for a choice first. Booking Updated lists them under Conflicts Left As They Were or Conflicts Cancelled.
  - **Until on an edit (Terry, 2026-11-30):** with Change This and All That Follow picked, Until shows with the series' last date ("A later date adds weeks; an earlier one cancels the dates after it."). Later adds the weekly dates after the series' end, skipping the ones it can't take (Dates Skipped); earlier cancels every date after it, listed under Dates Cancelled in the confirm. Booking Updated adds Dates Added, Dates Skipped or Dates Cancelled.
  - **Deleting a series date:** Just This One and This One and All That Follow, in the dialog's confirm and quick delete. The toast adds ", and 3 later dates in the series."
- **The dialog's date** reads "Mon, Nov 30" under 576px and "Monday, November 30" above (Terry, 2026-11-29).

## Members and fee split (after reservations go live)
A `Member` table would let staff pick players by name instead of retyping them, and let reports work out who owes what.
- **Build with the member list (Terry, 2026-11-25):** Phase 4 adds the `Member` table to the schema and the importer seeds it on every import from the v2 prototype's made-up members JSON, assuming the club keeps the list here. If the club decides otherwise, Terry deletes the seeded rows before go-live; typed names still become guest rows (Terry, 2026-11-28), so the list fills with whoever books.
- **PCT groups (Terry, 2026-11-29, replacing "wait on PCT groups and members"; RTC-15 step 9a, after Series):** a PCT group table with its members, managed in admin under the Indoor area. A group has a Name (required), a Display Name in Bookings switch, and 2 or more members picked from the member list. The group's member picker never creates guests: a search matching no one says so ("No member matches. Add them as a member first, then update this PCT group", or similar). A Permanent Court Time booking then picks a PCT group. Reports don't bill PCT (prepaid for the season); the group's members are there so the club can tell them about a problem. Questions for when it's built: how Display Name in Bookings relates to today's Group Name text, and whether the Members page is per site too.
- **Member management per site area (Terry, 2026-11-29):** admin's member management is expected under each site's area, like PCT groups; whether the member list itself is per site is asked when step 15 is built.
- **Members page (Terry, 2026-11-28),** after the booking pages, with a `Bookings` policy row in `StaffPolicies.AreaRoles`: search, a Guests filter, edit a member (unticking Guest makes them a member), and **Merge** a guest into a member (their bookings' players move to that member).
- **Fee per player (2026-11-17):** the player's `RateCents` × hours × courts ÷ players. Each player's rate is picked on the booking (Court Time $24/hr, Prime-Time $30/hr, No Charge $0, Custom at the amount typed, or a promotion; a punch card is $0 for that booking). The rate applies to the whole booking; it isn't split at 4pm (**the club to confirm**, RTC-10).
- **Bookings that cross a rate boundary (2026-11-18):** never split automatically from the When rows, so staff don't do hour arithmetic on rate screens. Packages and punch cards aren't tracked: the Fees report and its export show each player's rate, so staff can count them.
  - **No Split button for version 1 (Terry, 2026-11-29):** it waits on the club (RTC-10 question 4). What we propose instead: staff pick **Custom** and type the blended hourly price themselves, and type a Desk Note such as "split based on PT" so the Fees report's reader knows why. If the club asks for a real split, it's built then.
- **Split:** the court is shared equally, then each share is priced at that player's rate. Non-members also owe the $10 guest fee. Ball machine: free for members with paid court time, $5 public.
- **To present to the club at its sign-off (2026-11-16):** what version 1 does, so the club can say whether it needs splits or handles them outside the system. Who keeps the member list (or whether bookings stay free-text names) is decided at the same time (RTC-00). Open questions:
  - Do daytime-package members pay no court fee between 8am and 4pm on weekdays?
  - Is the split always equal, or can staff override it?
  - Do Class bookings appear on fee reports at all? (PCT doesn't: it's paid for the season up front.)
  - Is a member's own account charged automatically, or is this report only for the desk to collect?
  - Who keeps the Member list up to date: staff in admin, or an import from the club's membership system?

## Reports (Admins)
An admin **Reports** section (Terry, 2026-11-28, replacing `/staff/reports`), for Admin role only, holding the day sheet, these reports, Last Week's Guests and any later audit reports. Pick a site and a range: **day**, **week** (Mon–Sun) or **month**. Each report has a print view and a CSV download.
- **Last Week's Guests** (Terry, 2026-11-28): the guests added from the start of last week until today, to audit new names. Built after the booking pages, with the Members page.
- **Bookings:** every booking in the range with date, time, courts (including moves), type, players, member/guest, ball machine and notes.
- **Fees** (needs the Member table): each player's share %, court fee, guest fee and ball machine fee, using the rates above. Totals per player, per day and for the range.
- **Use:** booked hours per court and per type, as a % of open hours. Busiest times of day.
- **Ball machine:** count and fees.
- Reports read the same `Booking`, `BookingSegment` and `BookingPlayer` rows. Cancelled bookings are excluded, with a separate count. Bookings flagged `MovedInside` are left out of Fees and Ball machine (see Rain).

## Screens
- **Court Availability, `/courts/{site}` (Terry, 2026-11-28, replacing `/courts` and `/courts/outdoor`):** `/courts/indoor` and `/courts/outdoor`, one page for the public and staff, built in RTC-15 step 3 (approved 2026-11-28). Mostly used on a phone, as a quick check before calling. `/courts` alone is a 404: every link names the site (the menu and the 404 page link to the current season's site; Terry, 2026-11-28, replacing "`/courts` opens the site that's open today"). `?date=yyyy-MM-dd` picks another day in the window; the Full Schedule is `/courts/{site}/schedule` (`/open` or nothing for Open Times; a route segment, not a query string, Terry 2026-11-28), and the public's version is reachable only by that address (RTC-10, for the club). On a phone the timeline's courts read "C 1".
  - **Site tabs:** Indoor (6 courts) and Outdoor (14 courts), linking between the two routes.
  - **The public sees Open Times only (Terry, 2026-11-28):** no Open Times / Full Schedule switch. The Full Schedule's public render (names by Display My Name) is kept built and working, unseen, until Terry decides. The **60-Min** and **90-Min Reservations** lines show to the public as plain text (Claude's reading of "the quick reserve links are just text"; Terry answered "OK", 2026-11-28); signed-in Bookings staff get them as links, plus the switch (below).
  - **Week strip:** 7 day buttons with ‹ › to move a week. The public can pick today plus the next 7 days; other days are greyed out. ‹ › have "Previous Week" / "Next Week" tooltips and are 30% narrower under 576px, and a sideways swipe on the seven days moves a week, on any touch screen (Terry, 2026-11-29).
  - **Today chip (Terry, 2026-11-29, like iPhone Calendar):** on any other day, a navy pill "Today" goes back to today in the same view: right-aligned in the Open Times / Full Schedule row for staff, alone above the week strip for the public. On today it's invisible but keeps its space, so the week strip doesn't move between days.
  - **Layout (Terry, 2026-11-24):** under the site tabs, the Open Times / Full Schedule switch, then the week strip. The date ("Wed, Nov 4 · Today") shares a row with the Full Schedule legend, vertically centred, and the heavy rule above the schedule is the only divider (no light rule under the date).
  - **Layout B, Open times only** (chosen 2026-11-05): no Find a court panel. The date controls lead straight to the Open times / Full schedule switch, and Open times is the tool the public uses. The remembered play length cookie went with the panel.
  - **Capacity count** (shown in the home hero's availability lines, not on this page): answers "how many groups can play that long, starting then?", not "how many courts are empty this minute".
    - First, every court free for the whole time counts as one.
    - Then, on the courts that are left, each chain of courts that can still be built counts as one more (court changes at any half hour, with no limit on how many), and its courts are taken out before looking for the next chain.
    - The chains come from the same logic as the booking dialog's Suggested line.
  - **Open times** (the default for everyone, staff included, on any screen size; Terry, 2026-11-24): one row per court from now to closing, with no sideways scrolling. Shown as a **timeline** (`.rtc-ctl`, chosen 2026-11-05 over time chips): one time ruler across the top, starting with a "Now 3:40pm" mark (or opening time on other days). Each court is a bar where open time is light grey with the times in navy, and booked or closed time is dark grey with a fine hatch, for staff too (Terry, 2026-11-24; grey approved 2026-11-25, replacing green open time and light hatching).
    - **Hour marks:** spaced by how much of the day is left. Every 30 min for 3 hours or less, then every 1, 2 or 3 hours. Phones double the spacing. The first mark after "Now" always shows (4pm at 3:40), with the "Now" label raised above the ruler so the two don't collide.
    - **Bar labels:** show the open times when there's room ("4:30pm–6pm"), the start time when it's tight, and nothing on a tiny sliver. Every bar also has the full times as text for screen readers.
  - **Full schedule** (staff only for now, Terry 2026-11-28): the grid of courts by half-hour, with a legend (no "Open" item). The time column stays put while the grid scrolls sideways.
  - The page refreshes itself every 2 minutes: a timer calls the page's `Refresh` handler (JSON: the 60/90 lines and Open Times) and redraws those two parts in place, so the page never reloads or jumps (Terry, 2026-11-28). A tab in the background catches up when shown.
  - **The 60/90 lines on a later day** start at opening, not at the time of day (Terry, 2026-11-28); quick-book does the same.
  - The open-times list and the hero's counts read the same public projection as the grid, so hidden names never reach them either.
- **Staff, signed in with Bookings (Terry, 2026-11-28; no separate `/staff/courts`; built in RTC-15 step 4, approved 2026-11-28):** the same page, plus v2's staff bar (Sign Out goes to the public Home page), the Open Times / Full Schedule switch (two links: `/courts/{site}` and `/courts/{site}/schedule`) with every name, any day (past days show no quick-book lines), and:
  - **Full Schedule on a phone (Terry, 2026-11-28; built in RTC-15 step 4a, approved 2026-11-28):** like Apple Calendar's day view, two courts at a time under 576px, with a "‹ Courts 1–2 of 6 ›" pager above the grid, stopping at the ends (no wrap). A sideways swipe on the grid pages too (Terry, 2026-11-28); up and down still scrolls the page. A booking that runs past the two courts on screen reaches that edge with a dashed line in its colour, and its text stays in the part on screen. The page of courts resets to 1–2 when another day or view loads (Terry, 2026-11-29: always start on 1–2; not remembered).
  - **Quick-book** (staff only, Terry, 2026-11-24): to the right of the week strip, **60-Min Reservations** and **90-Min Reservations** columns, top-aligned with the Open Times / Full Schedule switch, a light rule under both on the week strip's bottom edge, and **Book Other Time** centred below.
    - Each column lists the next three start times from the time of day today, or from opening on a later day (Terry, 2026-11-28), that have at least one reservation free, skipping full ones, with the capacity count: "**2** available 4pm–5pm". Each is an action link (colour change on hover, no underline) opening the booking dialog with that start and length.
    - A column with none left reads "**0** available until close". Fewer than three left shows fewer rows.
    - The two columns never overlap (Terry, 2026-11-29): on desktop the quick-book column is at least 30rem wide so both fit side by side, below that it takes its own row under the week strip, and whenever the two still don't fit the 90-Min column stacks under the 60-Min one.
    - **Book Other Time** (Terry, 2026-11-28, renamed from Find Other Time) opens the dialog with no start. It's on only while any court has any open time (even 30 minutes) from now until close.
  - Click an open slot on the Full Schedule to open the booking dialog (below): court(s), start, length, type, players or group or program, instructor, repeat (weekly on chosen days until a date), and desk notes.
  - The conflict message names the clashing booking; the "public will see" line is hidden for now.
  - Click a booking to edit, cancel or view history.
  - **Drag and drop to reschedule:** staff drag a booking to a new time, a different court, or both.
    - **Which bookings:** only a booking that's one solid block, meaning the same start and end on every court, with its courts side by side (e.g. Courts 1–2, 4:00–5:30). A booking with a court move can't be dragged; staff open the edit dialog and change it there.
    - **Where it can land:** only where the whole block fits in open time: the same length, the same number of side-by-side courts, inside site hours and clear of every other booking. While dragging, the drop area shows green when it fits and red when it doesn't, and a drop that doesn't fit snaps back.
    - **Saving:** a drop saves at once through the same server-side conflict check and edit history as the dialog, then shows "Moved to Courts 3–4, 5:00–6:30pm" with an **Undo** link.
    - **Series:** a drop on a series booking asks first, with the same choices as the dialog: "Change just this one" or "Change this and all that follow". Cancel snaps it back.
      - For "all that follow", every later date is checked at the new time and courts. If any clash, the dates and the bookings in the way are listed with the dialog's Conflicts choice (Leave or Cancel Original Bookings), with "Change just this one" still offered (Terry, 2026-11-30, replacing "nothing is saved").
    - Drag needs a mouse or touch; the edit dialog is the keyboard way to do the same thing.
- **Day sheet** (in admin's Reports section, Terry 2026-11-28): a printable sheet per site for any date the desk picks, for a quick review. A nightly export of it is in RTC-11.
- **Court display (Terry, 2026-11-28; `Prototypes/court-display.html`):** a reservations-only view for a monitor at the desk, for staff and players to look at all day. It uses the screen as fully as it can: 100% width and scaled to fit, none of the site's centred column, padding, header or footer, even on a large monitor.
  - **Its own route** (`/courts/{site}/display`), not a cookie. The desk runs it on a laptop with an external monitor: a desktop shortcut opens a new browser window on the display, staff drag it to the monitor and make it full screen, and keep working in another window on the laptop (Terry, 2026-11-28). The shortcut can open it on the monitor in full screen by itself; set up at release (RTC-02 Phase 5).
  - **Style:** Terry leans to **A, Court Floor**; B, Day Sheet is also shown to the club before it's settled (RTC-01 when chosen). If B: the Full Schedule with earlier today shown, dimmed (Terry, 2026-11-28).
  - **Names:** Public, only members whose Display My Name is on, as Court Availability (Terry, 2026-11-28).
  - **No 60/90-Min lines:** nobody walks up to it to check availability (Terry, 2026-11-28).
  - **Outdoor Scroll (Terry, 2026-11-28):** a site choice for A that keeps six Outdoor courts on screen (two rows of three) and moves up one row every 30 seconds in a loop, so each row is on screen for a minute and back about 1½ minutes later. A pager on the screen's right edge has up and down arrows and a dot per page, no thumbnails, so staff can jump to a court; a click restarts the timer. It's the first build's Outdoor layout for A; the club sees the prototype first (Terry, 2026-11-28).
- **Home:** the hero (option 1, Photo) shows two columns for the open site, 60-min and 90-min reservations, each listing the next three start times that have at least one reservation free (full ones skipped), with the capacity count, e.g. "2 available 4pm–5pm"; "0 available until close" when none are left (Terry, 2026-11-24, the same rule as quick-book; RTC-01). It reads from the same projection. Each site's panel also has the 14-day availability link (Site hours, above).

The approved design is `Prototypes/prototype-3-court-lines-v2.html` (Court Availability with the staff toggle: Open Times, quick-book, the booking dialog, the Booking Saved dialog; Terry, 2026-11-25). The original `prototype-3-court-lines.html` keeps the earlier version for comparison. **For the build (Terry, 2026-11-28):** v2 wins wherever both cover the same thing; the original only fills in what v2 lacks. Checked 2026-11-28: for Court Availability and booking, v2 covers everything the original had (the original's free-text players are replaced by the member picker); the original's other screens (Home, the program page, the component sheet) are already built. Neither prototype shows the rain plan, Close Now, drag and drop, the print sheet, reports or `/admin/hours`; those follow this plan's text.

## Verification
- **Conflicts:** create overlapping bookings and check that the second is rejected with the clashing booking named. A multi-court booking conflicts on any of its courts.
- **Names:** the public page source contains only the names of members whose Display My Name is on, and PCT group names; guests' names never appear.
- **Quick-book:** a column skips full start times; with none left it reads "0 available until close", and Book Other Time is off only when no court has any open time left today.
- **Series:** a weekly series across Dec 25–31 skips the closure dates; editing one occurrence doesn't change the others.
- **Outdoor:** shows 14 courts, numbered 1–14, and its hours follow the outdoor site hours.
- **Phone width:** at 375px there's no sideways scroll of the page itself and the grid scrolls inside its own wrapper.
- **Capacity count:** at 3:40pm the hero counts from 4:00. Courts that are free now but booked at 4:30 aren't counted for 90 minutes. Court 4, free the whole time, counts as 1. In the prototype sample the home hero's 90-min column reads 1, 1 and 1 for 4:00, 4:30 and 5:00 (the 5:00 one is Court 4 → Court 3 → Court 5 or 6), and its 60-min column reads 2, 1 and 1.
- **Drag and drop:** dragging a two-court booking onto two free side-by-side courts saves it, and Undo puts it back. A drop that overlaps another booking or runs past closing snaps back without saving. A booking with a court move can't be picked up. Dropping a series booking asks "just this one" or "this and all that follow". "Just this one" leaves the others where they were, and "all that follow" moves every later date; if some dates don't fit, it lists them and staff choose Leave or Cancel Original Bookings for those.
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
