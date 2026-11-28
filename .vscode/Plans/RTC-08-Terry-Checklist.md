# RTC: what Terry owes

Refreshed 2026-11-28 (sixty-fifth pass). This is the only list of what's waiting on Terry, and its "Start here" is how every session begins. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file (all but "Start here", which it updates) and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](RTC-00-Goals-and-Decisions.md) (goals, decisions, session rules), then the plans the next step names. Memory applies.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Now:** Phase 4, court reservations, following [RTC-15](RTC-15-Bookings-Build.md). Terry reviews each step before the next.
- **Where it stands:** RTC-15 **step 1, schema and seed**, is built and waiting on Terry's review ("Waiting on you" below).
- **Next:** once step 1 is approved, file the answers (RTC-07 log, RTC-05 pattern), then RTC-15 **step 2, the prototype round** on `Prototypes/prototype-3-court-lines-v2.html`: the public view, Book Other Time, Paid, Guest Fee, the guests confirm and payment needed; then the Court display in two styles (kat-frontend-design).

**Last review's answers were recorded in:** nothing to file this session ("Waiting on you" was empty).

## Waiting on you
### RTC-15 step 1, schema and seed (answers go to the RTC-07 log; the pattern to RTC-05)
**What it does:** the booking tables exist, the importer seeds the made-up members and two weeks of sample bookings, and Home's hero counts come from real `Booking` rows instead of `MockBookings.cs`, which is gone. Home looks the same.

**Files:**
- `src/Data/Models/Member.cs`, `Booking.cs` (with `BookingType`), `BookingSeries.cs`, `BookingSegment.cs` (with `BookingSlot`), `BookingPlayer.cs` (with `PaymentMethod`): the tables, as RTC-07's diagram has them.
- `src/Data/RtcDbContext.cs`: the six sets, enums stored as text, the slot's unique index, and member and rate links that refuse a delete while a player points at them.
- `src/Pages/Courts/Services/PublicBookingView.cs` (new): the one query public pages read bookings through. It returns each court's stretch with the public label and only the names of members with Display My Name on (guests never), and leaves out cancelled and moved-inside bookings.
- `src/Pages/Courts/Services/CourtDay.cs`: `LoadAsync` reads `PublicBookingView`; `Capacity` is unchanged. `MockBookings.cs` is deleted.
- `tools/Rtc.Import/Tables/MemberSeed.cs` (new): reads the `memberData` block from the v2 prototype (`Import:MembersPath`) and adds the 50 members, the name split at the last space. Runs on every import.
- `tools/Rtc.Import/Tables/SampleBookingImport.cs` (new): the old mock week, moved here, turned into real bookings for today plus 13 days when `Import:SampleBookings` is on. It runs after the first save, since it reads site hours from the database.
- `tools/Rtc.Import/ImportOptions.cs`, `Program.cs`, `appsettings.json`, `src/Configuration/rtc-schema.json`: the two new settings.

**Data flow:** Home → `HomeHero` → `CourtDay.LoadAsync` → `PublicBookingView.ListAsync` (segments joined to booking, court and players' members) → cut to the day's hours → `Capacity`.

**Checked:** import run (50 members; 206 bookings, all Indoor, since Outdoor is closed for the season; 340 segments; 1,148 slots). A second booking on a taken half hour is refused by the database. Home's hero for today (Saturday) shows the same counts the mock gave. I stopped your F5 Rtc.Web to build.

**Claude's choices, for your review:**
1. **The (court, slot) backstop is a table, `BookingSlot`:** one row per court per half hour (slot = half hours after midnight), unique on court, date and slot, written with each segment. Cancelling or Move Inside will delete the booking's slots (steps 8 and 13), so the court frees up. → seems right.
2. **Columns beyond RTC-07's diagram, from RTC-04's Data table:** `Booking.Notes` (Desk Notes), `CreatedBy`/`CreatedAt`, `UpdatedBy`/`UpdatedAt`, `MovedInsideBy`/`MovedInsideAt`; `BookingSeries.Notes`, `CreatedBy`/`CreatedAt`. `Member` follows the diagram, leaving out RTC-04's membership type, `HasDaytimePackage` and notes. → What was HasDaytimePackage?  That would be turned on and would simply default charge type to that?  Let's list the following in both question to club doc and the future ideas, of when they sell a 'purchase price' item for court rate, like 'Weekend Play Package'...or at least something that has '# of uses', do we try to track that on a player so we can store/decrement that item in db?  Probably a report for any 'rate type' that has # of uses defined and a many-to-many relationship between player and rate types with usage count left in db?
3. **Booking type stored as text:** `Reservation`, `Pct`, `Program`, `PrivateLesson`, `Closed`. A Closed court's public reason has no column yet; it comes with step 6. → OK.  DO I care that you want to store all as 'text'?  WHy aren't we just a FK to court rate type?
4. **`BookingSeries.Weekdays`** reuses the rates' day flags (`RateDays`), stored as text such as "Monday, Wednesday". → OK
5. **`BookingPlayer.MemberId` is required**, since every player is now a `Member` row (2026-11-28). → OK
6. **Members are read straight from the v2 prototype**, so the prototype stays the only copy of them. → I don't understand this question.  I thought you imported players into db and flagged to NOT do that on production import (I'd provide a csv list or something of members for a one time import script to write)
7. **Sample bookings:** players are weighted by the prototype's "bookings" count, so busy members play more, and no one plays two places at once. Each reservation has 2 or 4 players a court and each lesson 1 or 2. Rates default as RTC-04 says (No Charge member, else the window covering the start, else Court Time). Lessons take a random active pro as Instructor. PCT bookings are named "PCT". Paid (Cash or Credit, 8 in 10) is set only on today's bookings already started when the import ran. The random pick repeats for the same day. `SampleBookings` is `true` in the importer's `appsettings.json`, so the production import must set it to `false`. → No one plays more than once..>I can see a family member just booking multiple courts for agreed upon 2 courts for the family.  You can prompt to confirm that they are already booked, are you sure? but don't block.  Same with privates, 1-2 is probably what really happens, but it can be more than 2 (no prompt).  Some times the pros just run a little 'group' (and it isn't necessarily a program where it is always 'drop in' so we want to add players).  We can address this group after booking done, but I'm wondering if we have 'Instructor Lead' programs that don't show up in Events list.  We may promote them with a flyer and to ask about it, but it basically only requires the first step (details) then it just lets us tie a reservation to it.  Note it as question/feature item.
8. **`PublicBookingView` is C# code** (a record with `ListAsync`) in the Courts feature, not a SQL view. A PCT booking's public label is now its group name ("PCT"), per RTC-04's table, where the mock said "Permanent Court Time". Home shows only counts, so nothing visible changes. → NOt sure if question here or not.  Let me konw.

**Step 1 approved?** → Yes.

Side Note: Why do we have a font that has to 'swap out'?  Can't we download the font directly and serve it up like a normal file that caches client side in their browser?  Or is there a 'standard font' that is close enough we can use?  Put his into the step that talks about site flicker on refresh.

## Next from Claude (in this order)
1. **RTC-15 step 2, the prototype round:** v2's public view, Book Other Time, Paid, Guest Fee, the guests confirm and payment needed; then the Court display in two styles.
2. **RTC-15 step 3, Court Availability, public** (`/courts/{site}`).

## Later (not blocking)
- **What's New items:** you're adding more on the site; say when you're done and `WhatsNewImport` takes them in (RTC-07 log).
- **Split a player's rate** (RTC-04, RTC-10 question 4): a prototype of the manual Split for the club, after RTC-15 step 5.
- **Event times** after Phase 4 (RTC-07 log, RTC-01 Events).
- **Final Polish**
	- **Refresh flicker (Terry, 2026-11-27; moved here 2026-11-28):** on a refresh, Home jumps. Claude's guess, not measured: content changes height after the first paint (the Archivo font swapping in and rewrapping the hero heading, the banner's stacked lines collapsing to one, flyers being cut once their images load, the hero photo arriving), and with a restored scroll position the view moves with it. The server can pick the banner's random line for everyone and render the others hidden, so the strip never collapses; the script then only rotates when motion is on (tried once and reverted). First step: measure the shifts in the browser (layout-shift entries), then pick a fix.
	- **Image picker review:** Terry reviews every place an image is picked and may change which folder each opens on (RTC-03 Media plan).
	- **Hero photos:** the importer seeds one photo per site's Hero list (RTC-07 log); Terry picks the rest on each site's Site Details (`/admin/indoor/details`, `/admin/outdoor/details`) and the importer's list is updated to match.
	- Pros' Role and start year are empty today, so no line shows under any name (RTC-10 asks the club for start years).
	- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
	- **Event galleries on the Home page:** maybe a "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21), reusing the photo viewer.
	- Session editor at phone width: stacks into one column for now; Terry reviews all mobile rendering after the first release.
- **Patterns:** review and apply design patterns as needed (RTC-05).
	- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
	- **Public pages** get kat-frontend-design prototypes first (RTC-00); each sets its staff Edit link (pattern 32), uses `Public/_PageHead`, and adds its components to the sheet (pattern 34), and each admin page with a public page sets View Site Page (pattern 39).
	- The club's questions and presentation notes (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it; the presentation comes when you hold it.
