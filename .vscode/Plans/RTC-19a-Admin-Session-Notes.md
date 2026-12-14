# RTC-19a: Admin session notes

Admin and desk walk-through notes for a later session. The club presentation is [RTC-19](RTC-19-Club-Presentation-Script.md).

## Court reservations, staff view (start here)
Sign in first. Open [Court Availability](http://localhost:5064/courts/indoor), Full Schedule.

**Guest payment**
1. Tap the pencil on one of today's reservations (tapping the booking itself does nothing).
2. Add yourself: type your name and choose **Use 'Terry Aney' as a guest**. Save.
3. You appear under **Payment Needed**, above the schedule.
4. Paid: tap your name there, then **Cash** or **Credit**.

**Adding and editing**
**Say:** "It works about like the calendar on your phone."
- Start by tapping an open half hour, a 60 or 90 minute time, or **Book Other Time**.
- **Courts:** **Use This** takes the suggested courts. Pick from the list instead when players have a favorite court. When a court runs out partway, it books the move ("At 5:30pm, use Court 3").
- **Players and rates:** search members and guests. The rate is picked for them: No Charge for a member marked N/C at that site (the sample data has Gus Halvorsen), otherwise Court Time or Prime-Time by the start time. Change it, or use **Custom**.
- **Promotions** are in the same rate list.
- **New people:** type a first and last name. They start as a guest and are added on save, to tidy up later under **Members**.
- **Say:** "We should import your member list, so members don't start out as guests."
- **Drag:** hold a booking and drag it to another time or court the same day. Green fits, red doesn't. Repeating bookings and ones that change courts can't be dragged.
- **Say:** "Changes that lower what's owed are recorded: deleting a booking, removing a player, a cheaper rate, a waived guest fee, clearing Paid, dropping the ball machine, shortening a booking or dropping one of its courts."
  (For you: there is no screen to read the record yet.)

## Remind me to show
- **Court rates:** Indoor, **Booking Details**: **Add Rate**, or edit one: name, hourly price and the times it applies.
- **Promotions:** same page. A promotion also has a price note, **Available From** and **Until**, and its days.
- **Family Day:** it is only in the rate list on Sundays, so book a Sunday to show it.

## Prep checklist
Full details are in RTC-10 "Prep". The short version:
1. Tell Claude the date and time a few days ahead; it re-imports and checks that day's schedule.
2. Signed in as Admin on the presentation laptop (staff `?at=` and `?date=` links and the Presentation menu need it). Any public page except Courts takes `?date=yyyy-MM-dd&at=HH:mm` for content staff, e.g. `/?date=2026-12-15&at=09:00`, with a yellow Preview chip in the staff bar; links on the page don't carry it. A sign-in lasts 30 days; the code reaches the Debug Console only with the debugger attached.
3. **Full Membership and User Merge Support both off** to start (Presentation menu).
4. `DoubleForPresentation` left on, so every event album looks full. Tell Claude to turn it off and re-import after.
5. Tabs open, in order: old site Home, Indoor, Events; new Home; Programs; Events; admin dashboard; Court Availability; Court display; the four prototypes (from the Presentation menu, so they open in new tabs).
6. A disposable duplicate guest (for the merge demo) and a disposable What's New update (for the data value demo). Delete both afterward.
7. Rehearse the booking segment once against the real sample day.

## Timeline at a glance
| Clock | Min | Segment | Where | Prototype |
|---|---|---|---|---|
| 0:00 | 2 | Opening | Slide or Home | |
| 0:02 | 3 | Old vs new | Old site, then new | |
| 0:05 | 6 | Home | `/` | What's New Flyer Layouts |
| 0:11 | 5 | Programs | `/indoor/programs/...` | |
| 0:16 | 3 | Pros, site pages, services | `/pros`, `/indoor`, `/pro-shop` | |
| 0:19 | 5 | Events and photos | `/events` | Past Events Layouts |
| 0:24 | 11 | Admin | `/admin` | |
| 0:35 | 13 | Bookings | `/courts/indoor`, staff schedule, display | Booking Email, Court Display Layouts |
| 0:48 | 1 | What happens next | | |
| 0:49 | 12 | Q&A | | |

Cut list if you run long (about 8 minutes): Pros (1), Seasonal Maintenance and AI import (1.5), Reports (1), Close Now and drag and drop (1.5), Booking Email (1), Outdoor pages (1), merge (1).

## The script

### 1. Opening (0:00, 2 min)
**Say:**
- "Three things the old site couldn't do: stay current without calling me, show anyone what courts are open right now, and show off the club in photos."
- "Today: the public site, then how you keep it fresh, then the court schedule."
- Set expectations: no online payment, no member logins in this first version (that is question 20 at the end).

### 2. Old vs new (0:02, 3 min)
**Show:** old Home, Indoor, Events (three clicks, say nothing), then the new Home.
| | Old site | New site |
|---|---|---|
| Updating | Emails to Terry, or edit a spreadsheet he exports | Staff forms; Save and it's live |
| Stale items | Outdoor season banner, all events past, offers without a year | Show From and Show Until dates; events roll into Earlier This Year; hours and closures drive status on their own |
| Prices | Typed in several places; a template key leaks into the Indoor page | Typed once, shown everywhere |
| Courts | Text and a phone number | Live Court Availability, Court Display for the desk monitor, status in the Home hero |
| Programs | Description tables, then click to a schedule; no prices there | Find a Program with prices; a tile per schedule; a session timeline |
| Events | List, no photos | Coming Up, Earlier This Year, Last Year, photo albums that stay |
| Photos | A few carousels | Albums, and upload from a phone |
| Consistency | 11 courts on one page, 14 on another | One source for each fact |
| Phone | Tables and PDFs | Built phone first (court availability is mostly used on phones) |
**Say:** "None of this means the old site was wrong. It worked. But every change went through one person."

### 3. Home (0:05, 6 min)
Top to bottom, saying which parts are automatic:
1. **Hero:** "Open today 8:00am-2:00pm, 2:30pm-10:00pm" comes from hours and closures. "No reservations left today" and the 60/90-minute counts come from bookings. "Junior Session 2 runs Nov 2 - Jan 23" comes from the program sessions. Outdoor reads "Closed for the season" on its own. See Court Availability and Court Display are one click. The hero photo is picked from the site's Hero Photos.
2. **Banner strip** (Fall Shout Out! with its Facebook link): a What's New item marked Show As Banner. Several banners take turns every 30 seconds.
3. **Alert strip:** closures and special hours appear 7 days ahead and vanish after. The sample alerts for today and tomorrow are demo data.
4. **This Week at RTC:** **all automatic.** Built from closures, events, session starts and class times. Point at Saturday: Saturday Afternoon Live shows beside the regular classes. A week with nothing hides the section.
5. **What's New:** the featured lead (State Champs), flyers (ADP Drop Ins, Christmas Tennis Party, which opens its event), a card that expands (Fall Shout Out! with Show More). Say: staff can post a flyer the same way they post to Facebook, set how long it runs, drag the order, add one or more images, and promote an event with one click.
6. **Find a Program:** every enabled program by group with members' prices; Private Lessons and Birthday Parties from the price lists.
7. **At the Club** (photos staff post) and **Two Sites, One Club** (hours, court rates and the guest fee, all read from one place).
8. If signed in, **Edit Home Page** in the footer.

> **PROTOTYPE: What's New Flyer Layouts** (Presentation menu). Show right after What's New. It opens on Show More (the current site). Walk the three options, using Cards: 2 or 1 on a wide screen to see the difference.
> - **450px Width Cap:** whole flyer, centered, never wider than 450px. **Full Column Width:** whole flyer fills its column. They look identical when the column is 450px or narrower (phones and the five-card Home); with one or two cards or a Featured flyer, Full Column Width becomes very tall.
> - **Show More (current):** each flyer shows its top, then fades with Show More; staff can set a Show % per flyer. A promotion can open the photo viewer, or (navigate on click) the first tap shows the whole flyer and the second opens the event.
> - **Effect on the site:** this is only the What's New cards on Home. Full flyers keep every date and detail visible with no tap, but a tall one stretches Home and pushes the other cards down. Show More keeps Home even and scannable, but a flyer's lower text stays hidden until tapped, so staff must choose Show % so the date stays above the fade.
> - **Why they'd choose:** full flyers if readers must see everything at a glance; Show More if Home should stay short. Recommendation: Show More (built).
> - **Ask here or in Q&A:** which layout the club prefers.

### 4. Programs (0:11, 5 min)
Find a Program on Home, then open these (all Indoor unless noted):
- **Drop-in class:** Live Ball Games (`/indoor/programs/live-ball-games`). Per visit: $18 member, $28 public. No sessions, one weekly time (Thursday 9:30-11:00am). "You'll see how staff record who showed up in the bookings part."
- **One class, several schedules:** Instructional Leagues (Daytime and Evening tiles, four levels), and Outdoor Junior Development (`/outdoor/programs/junior-development`: Daytime, Evening and Saturday tiles; pick one to see its own sessions and weekly times).
- **Several sessions:** Advanced Player Development: four sessions, a skipped Labor Day, Session 2 running across the Thanksgiving gap with the note "Watch for special junior events!". Outdoor Junior Development shows its six sessions as a timeline.
- **Several levels:** Outdoor Junior Development lists Beginners to Advanced with descriptions and a weekly class-time grid per level.
- **Special day:** APD's **Saturday Afternoon Live** in the Weekly Hours, green label, beside the regular weekly rows.
- **Quickstart:** two levels, 45 minutes each (the 45-minute case in question 13).
- **A class that isn't listed:** John's 4.5 Group (Demo) (`/indoor/programs/johns-45-group-demo`). It is not in menus or Find a Program, but the link works. "Staff can still book it. A flyer can promote it." (Question 15.)
**Say:** "A program is entered once. The cost line, the schedule tiles, This Week, the Home session line and the desk's class picker all read from it."

### 5. Pros, site pages and services (0:16, 3 min)
- **Our Pros** (`/pros`): a quick skim. Click one pro; point at the sections on the page (each `#` heading in the Bio becomes a section and an On This Page link). A pro shows only when Enabled.
- **Indoor** and **Outdoor** pages: status, hours (each season's note), court time and fees, dues, programs, photos.
- **Pro Shop, Private Lessons, Parties & Birthdays:** price groups straight from the same data.
**Ask in Q&A:** question 9, pros' roles and start years. The Since line stays empty for pros without a year.

### 6. Events and photos (0:19, 5 min)
**Show** `/events`:
- **Coming Up** (Christmas Ugly Sweater Tennis Party on Dec 18, Holiday Cup, Ladies Night Out), each with its countdown and entry details. The new Christmas theme dresses the tile, the event page and the What's New card.
- **Earlier This Year** and **Last Year:** a date with no photos or summary is greyed. Open Halloween Tennis Party: **How It Turned Out** (costume winners) and the album. Open an earlier year (`/events/halloween-tennis-party/2025`): every year keeps its own page and photos. Themes (Ice Cream, Fourth of July, Halloween, Ladies Night Out, Christmas) carry to every year.
- **Say:** "I loved those old photo albums as a kid. The goal is more action shots, especially at tournaments."
**Live moment (mobile upload):** laptop in phone view, **Add a Club Photo**: take or choose a few photos, caption each, pick the recent event from the destination list (an event running today is the default; with none it files to Miscellaneous), **Publish**. Open the event page and refresh: they're in the album.
- **Say:** "Ten or fifteen minutes walking the courts during a tournament, a handful of photos, one button."

> **PROTOTYPE: Past Events Layouts** (Presentation menu; `#carousel`, `#side` or `#current` pick a variant). Show after the real Earlier This Year section.
> - **Album Grid (earlier design):** every past date is an album, two across, with four small photo cells and a "+N". Most photos at a glance, but it gets long and heavy as events pile up.
> - **Carousel:** one album at a time with glimpses of the neighbours and a thumbnail strip. Flashy, but events hide behind arrows.
> - **Side List (current, opens by default):** the year's events by title and date on the left, one event's album on the right; events with nothing are dimmed. Compact and it scales to many events.
> - **Effect on the site:** only the past events part of `/events`: page length, how quickly someone finds a past event and how many photos load at once.
> - **Why they'd choose:** Album Grid for the scrapbook feel on a short list; Side List for a list that keeps growing. Recommendation: Side List (built).

### 7. Admin (0:24, 11 min)
**Open with:** "Sign in is an emailed code, no passwords. Three roles: Admin (everything), Content (pages and photos), Bookings (the court schedule and members)."

1. **Dashboard (1 min):** Rochester Tennis Connection, Indoor and Outdoor rows, each with its sections in grey. **Current Season** on the Rochester row (Auto switches the Programs menu and Home order 14 days before each site's registration opens).
2. **Easy to keep fresh (2.5 min):** open What's New, Add Update, type in the text box. Show the live preview, the Formatting pane (a few commands: `#` heading, `**bold**`-style markdown, `[text](bold; color: red)`), Show From and Show Until, images, Image Shown As, Promote Event, and the row menu (Show On Banner, Feature On Home Page). Show the Home Page Preview with unsaved changes. **Say:** "The goal is a home page that is never stale. You learn four formatting commands, and the pane lists them."
3. **Data value, show how (1.5 min):**
   - Indoor > Membership: **Guest Fee ($10)** has a **Used in N Locations** chip. Click **Usage** to list where it shows (today, the Home "Two Sites, One Club" panel).
   - In the disposable update, type `Guests pay [indoor.site.guest-fee](value) a visit.` (or press Insert in the **Data Values** pane). The preview fills in $10; once saved, the chip count goes from 1 to 2 and Usage lists the update.
   - Change the fee to $12 and Save: refresh Home, and every place shows $12. Change it back.
   - **Say:** "Change a price once; every page that mentions it follows. A used value can't be deleted without a warning, and a typo in a name stops Save."
4. **Rate editor (1 min):** Indoor > Booking Details: Court Time and Prime-Time, each with a When window that picks the default rate for a booking; promotions (the expired Weekday Play Package) with Available dates; the text shown on the site is the rate's description.
5. **Program scheduler (2 min):** Indoor > Programs > Advanced Player Development. The four steps: Details, Levels, Schedules (sessions as date chips with skipped days), Weekly Hours (a row per set of days, a column per level; the Saturday Afternoon Live special day). Point out the yellow "what's missing" note and that **Enabled** is in the row menu: a program can't be enabled until it has a level and a class time. Mention Enabled versus Do Not List Class Publicly (John's class): Disabled takes the program off the public site entirely (staff can still pick it when booking); Do Not List leaves it out of menus and lists but its page link still works and it can still be booked.
6. **Photos and carousels (1 min):** Media: folders, drop photos, Crop (which part stays in view), where an image is used. Then Site Details > Hero Photos, Home Page > At the Club, Pro Shop > Photos: each is a carousel the club orders. Documents: **Update File** keeps the same link, so old printed links still work.
7. **Seasonal Maintenance Mode (1.5 min, optional):** on a site's row menu. Edits go to a private draft; the public site keeps the current values until Apply, so last year's and this year's prices never mix. The checklist, then the AI Brochure Import: give the brochure PDF and a rules file to their own AI, upload what it returns, tick what to apply. **Say:** "Once a season, not every week." (Public preview of the draft is not built yet; it's planned before cutover.)
8. **Members (1.5 min):** Club > Members, Full Membership **off** first.
   - **Simple mode (Full Membership off):** each site is just Member and No Charge. Contact details, Display My Name on Reservations, activity, notifications and fee reporting. This is the reservation directory. **Say:** simple mode is what makes the dues list easy to change each season. Everyone sits on one default type behind the scenes (Indoor Individual, Outdoor Adult), so every other due has no members attached and can be added, changed or deleted freely. Show it: on the Membership page add a new due, then delete it. Don't try Couple or Family: the sample's mock households still use them, so the delete would be refused. The default type can't be deleted while anyone is on it.
   - **Turn Full Membership on** (Presentation menu): membership types (Individual, Couple, Family), household primaries and dependents, the P badge, the household list, member counts per dues type. **What it buys:** family groupings and the headcount by dues type. **The cost:** people are now spread across the types, and a type with members can't be deleted until they're moved to another (that move is a deferred idea), so changing dues each season gets harder. **Be ready:** it doesn't collect dues, bill or track balances. Ask question 3 before promising more.
   - **User Merge Support** on: **Merge** appears on guest rows. Use the disposable duplicate. It moves every booking, fee and payment to the member and permanently deletes the duplicate; no undo; refused if both are on one booking. **Recommendation:** keep it (it fixes the duplicate guest that desk typing creates). Turn both toggles off afterward.

### 8. Bookings (0:35, 13 min)
**Open:** "This is the biggest change. Today bookings are a phone call and a paper sheet."

1. **The public view (1.5 min):** Court Availability on a phone view. The week strip, the day, the Full Schedule: Reservation, PCT, class names. Names show only for members who turned on Display My Name; guests never show. The 60/90-minute lines show how many groups can still play. The public can look 7 days ahead; staff can go anywhere.
2. **Booking as staff (2.5 min):** tap an open half hour. Choose Reservation: Players. Type a new name: **Use '{name}' as a guest**; it becomes a directory entry when saved. Rates default correctly (Prime-Time by start time; No Charge members); the guest fee, Cash or Credit, the ball machine count. Save: **Tell the Caller** gives a sentence to read back.
3. **Courts move, automatically and by hand (2 min):** choose a start and length when no single court is free the whole time (the evening rush, RTC-10 `?at=18:45`; ask Claude for the exact slot on the day). **Suggested** proposes the chain with the fewest court changes ("Court 1 9:30-10am, Court 2 10-11am"); **Use This** fills it in. Then do it by hand: **Add a Move** ("At 5:30pm, use Court 3"). It shows the schedule slice around the booking and refuses a double booking.
4. **Edit, drag, delete (1.5 min):** the pencil edits; drag a booking to another time or court (green fits, red doesn't); a repeating class asks Edit This One or Edit This and All That Follow; Delete asks an optional reason and the club keeps a private record. Staff can change today and the last 4 days.
5. **Classes (2.5 min):**
   - **Schedule Session:** Indoor > Programs > Live Ball Games > `...` > Schedule Session > Default. Pick a session and click a court for its Thursday class. Hold one Thursday first to show the conflict list, **Book the Rest**, and **Book These by Hand**.
   - **Drop-in roll call:** John's 4.5 Group (Demo), Tuesday 5:30pm, Courts 4-5 on the Full Schedule (already booked, 0 of 8 spots filled): the people icon (**Record Who Showed Up**), the member and public per-visit prices, Cash or Credit, and Payment Needed.
6. **Closures (1.5 min):** a court is Closed with a reason; the dialog lists bookings cancelled or shortened and the players to contact (emailed or call), PCT groups to tell and the pros to tell. Then Seasons & Hours > a schedule exception > **Bookings Outside Open Hours** > **Reschedule**. Home shows the alert 7 days ahead. **Close Now** closes from this half hour to closing.
   > **PROTOTYPE: Booking Email** (Presentation menu). Show here, after Close and Notify. A sample inbox with four messages: Confirmed, Shortened, Cancelled and a drop-in thank-you (Live Ball Games).
   > - **Effect on the site:** it is not a layout choice. Today only the closure cancellation is emailed, through a stub. Live email needs the sending account (Zoho, with Azure as the fallback) and an email on each member.
   > - **Why they'd want it:** fewer "what time was I booked" calls, and players find out about a change without the desk phoning everyone. **Why not:** more messages and more email addresses to keep right.
   > - **Ask:** which of the four they want, and whether the desk should send confirmations at all (questions 2 and 3).
7. **The Court display (1.5 min):** for a monitor at the desk: Court Floor style, now and Later on each court, the Court Display line on a class, Outdoor Scroll, Full Screen. Use the `?at=` links in RTC-10 (7:45 before opening, 9:00 morning, 17:45 Quickstart, 18:45 rush, 22:05 closed).
   > **PROTOTYPE: Court Display Layouts** (Presentation menu). Show after the built display (style A).
   > - **A, Court Floor (built):** the courts drawn as a floor; what's on now left of the net, what's next and open times right of it; Open is optic yellow.
   > - **B, Day Sheet:** the Full Schedule fitted to the screen: courts as columns, the whole day in half hours, earlier today dimmed or folded. The Board switch shows Open Times at monitor size.
   > - **Effect on the site:** only `/courts/{site}/display`; nothing else changes.
   > - **Why they'd choose:** A reads from across the lobby and answers "which court is free now"; B reads like the paper sheet the desk knows and shows the whole day, but is denser to read from a distance. Recommendation: A (built).
8. **Reports (1 min, optional):** Club > Reports > Bookings CSV: export the day and find the 30-minute private lesson's two rows ($20.00 member, $22.50 guest). Guest Audit lists who visited as a guest, with fees paid, unpaid and waived.

### 9. What happens next (0:48, 1 min)
The club checks every page on staging, email goes through Zoho, then the new site replaces `/rtc` and the old one stays at `/rtc-old` for 30 days. "I'll ask for the final member list after today."

### 10. Q&A (0:49, 12 min)
**Part 1, my questions first** (about 8 minutes, in this order: the ones that decide what gets built, then go-live, then the rest). Column "Needed" is my proposal: **Build** means the answer changes what I build next; **Go-live** means it must be settled before the site replaces the old one; **Later** means it can wait.
| Q | Ask (short) | Needed | Answer goes to |
|---|---|---|---|
| 3 | How are memberships and dues managed and billed today? What should this site hold? | Build (member list and scope) | RTC-04 |
| 20 | Should members log in and reserve themselves? (new, below) | Later | RTC-04, RTC-11 |
| 13 | Any classes or lessons that aren't on a half hour (45 or 75 minutes), besides Quickstart? | Build (changes the grid) | RTC-04 |
| 11 | Does a pro-led drop-in's per-visit price include the guest fee? | Go-live | RTC-04 |
| 16 | Equal share of each student's own lesson price? ($40 and $45 for one member and one guest) | Go-live | RTC-04 |
| 19 | Back-to-back one-hour classes (4-5, 5-6, 6-7): one block or separate hours? | Build (how Schedule Session books them) | RTC-04 |
| 15 | Hide a class from the site's lists or the brochure? Always list drop-ins? Instructor-led drop-ins as their own kind? | Later | RTC-04, RTC-11 |
| 2 | Can the site send through the club's Zoho account? Who sets it up? | Go-live | RTC-00, RTC-02 Phase 5 |
| 1 | Check every page on staging, then confirm prices, programs, dates and wording | Go-live | RTC-10 |
| 17 | Do two Junior levels share a court? | Later | RTC-04 |
| 18 | Is a short note about deleted bookings enough, or does someone need to look them up? | Later | RTC-18, RTC-11 |
| 9 | Pros' roles and start years | Later (data) | RTC-07 |
| 4 | A booking that crosses a rate change: is Custom plus a note enough? | Later | RTC-04 |
| 5 | Parties and Birthday Parties: one page or two? | Later | RTC-07 |
| 6 | The "public will see" line when booking: useful or leave off? | Later | RTC-04 |
| 12 | Should hidden programs stay in the booking class list? | Later | RTC-04 |
| 7, 8 | A photo of strings; fresh Pro Shop photos | Later | RTC-03 |
| 10, 14 | Packages and punch cards; a racquet stringing tracker | Later (ideas) | RTC-11 |

**Part 2, choices from today's demos** (3 minutes; the prototypes you showed): What's New flyer layout, past events layout, Court display A or B, Court Display lines on classes (a comma starts a new line), whether Outdoor Scroll's 30 seconds a row is right, where the monitor goes and which computer drives it, whether Open Times is wanted back next to the Full Schedule, and which desk reports they would use (a printable day sheet, Fees, Court Use, Ball Machine; print or CSV).

**Part 3, open floor, with answers ready:**
- *"Can we change the look?"* Text, prices, photos, events and which programs show are staff-editable; page layouts are a developer change.
- *"What if you're unavailable?"* Staff do everything in forms; only the code needs a developer. A written staff guide ships with it (How-It-Works).
- *"What happens to the old links?"* No redirects, except the PDF paths, which stay. A missing page suggests matching pages.
- *"Is it safe?"* Only people on the staff list sign in (emailed code, roles). Guests' names never show publicly. A delete asks first.
- *"How is it backed up?"* **Not decided yet** (RTC-08 item 6): the site backs up the live database before each Seasonal Maintenance Apply; a regular schedule and cost are still to discuss.
- *"Can it send the brochure?"* The brochures stay PDFs. The AI import reads the finished brochure; it doesn't make one.

## Prototype cheat sheet
| Link | Show it | What it changes | Pick it if | Mine |
|---|---|---|---|---|
| What's New Flyer Layouts | Home, after What's New | Home's card column height | Full: details matter most. Show More: keep Home short | Show More (built) |
| Past Events Layouts | Events, after Earlier This Year | Past events area of `/events` | Album Grid: short list, scrapbook. Side List: growing list | Side List (built) |
| Court Display Layouts | Bookings, after the built display | Only the court display page | A: read from afar. B: the paper-sheet feel, denser | A (built) |
| Booking Email | Bookings, after Close and Notify | Nothing built; needs live email and member emails | They want players told automatically | Ask, don't promise |

## Odd and rare cases (pocket cards, use when asked)
- Two staff book the same court at once: the first save wins; the second is told which booking clashed. Nothing is double booked.
- A player already booked elsewhere at that time: asked, never blocked.
- A Closed block drawn on the calendar over bookings (one date, chosen courts and times): staff see a confirm first, then it acts at once. A booking wholly inside is deleted, one overlapping the edge is shortened, one spanning the whole block is deleted, and a class on several courts loses only the closed courts. Reservation players with an email are emailed; the rest are listed to call, along with PCT groups, pros and cancelled classes.
- A site closure or hours change (an exception on Seasons & Hours, Close Now, or a season's weekly hours) after bookings exist: nothing is cancelled and nobody is emailed. A red count and a Bookings Outside Open Hours list appear for staff to work through (see the last card).
- A series across a closed day: the date goes under Dates Skipped and the rest are booked.
- Ended bookings can't change type, class, PCT group or instructor, but players, rates and payment can. Staff can change today back 4 days; older days are Admin only.
- Ball machines: the club has two; a save is refused if it would use more than the season allows.
- A PCT group needs at least 2 members with a membership at that site; a membership can't be removed while the person is in a group.
- A typed guest becomes a directory entry once; the same name typed twice at once lands on one row. Merge fixes the duplicates that still happen.
- A deleted rate stays on bookings that have it; new bookings can't pick it, and the delete warns how many upcoming bookings have one.
- Editing a program's own schedule after its classes are booked: the bookings don't change and there's no warning yet (RTC-08 item 4 proposes one). Schedule Session refuses while future bookings exist, so delete them from today forward, then run it again.
- A season's weekly hours changed after classes are scheduled: nothing happens to the bookings and no one is told. Saving the season reopens it on a yellow notice and a Bookings Outside Open Hours list (Member Bookings, PCT Groups, Programs / Events) with who to tell and Cancel buttons; Reschedule is for member bookings only. A red count also sits on the season's row in Seasons & Hours and on that card on the site's Admin page. Until staff cancel them, the public schedule hides them and reports label them "Cancelled by closure".

## If something breaks
- Court display `?at=` links need the signed-in laptop; signed out they show the live board.
- Closed Outdoor: use a sample summer day or skip Outdoor.
- Sample data is disposable. If a demo goes wrong, say so; nothing here is real data. Re-import afterward.

## Open items for Terry's review
- Is the running order right (Admin before Bookings, Reports under Bookings), and what do you want cut?
- Full Membership: simple mode (off) eases dues changes, full mode (on) gives family groupings at the cost of harder dues changes. Is that the pitch you want?
