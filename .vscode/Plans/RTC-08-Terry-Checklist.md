# RTC: what Terry owes

Refreshed 2026-12-05. Record review notes after the arrows. RTC-00 describes how approved decisions are filed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](RTC-00-Goals-and-Decisions.md) (goals, decisions, session rules), then only the sections the next step's "Read:" hint names. RTC-03, 04, 05 and 07 are each 55 to 140 KB: list headings first (`grep -n "^## "`) and view just those sections. Memory applies.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Now:** Phase 4, court reservations, following [RTC-15](RTC-15-Bookings-Build.md), currently its follow-up [RTC-16](RTC-16-Date-Boxes-and-Special-Days.md). Terry reviews each step before the next.
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Where it stands:** steps 1 to 12, event times, Reports and Members (steps 14 and 15), pro-led drop-ins and the admin tidy-up are approved. Terry approved the Booking Email prototype (step 16), the booking dialog, closures, private lesson changes, Auto Schedule (step 17), and Full Schedule paging on 2026-12-03. Terry accepted the program scheduling revisions on 2026-12-04, and approved the Full Schedule slices, the required series-scope choice, the Court Availability layout and the outside-hours demos on 2026-12-05 (filed in RTC-04 and RTC-05), and the date boxes (RTC-16 Part A) the same day (RTC-05 pattern 14). Also on 2026-12-05 Terry approved special days booked on their own (RTC-16 Part B) with its two maintenance mode safety changes (filed in RTC-04, 05, 07 and 12), and confirmed date boxes work on a real phone. The booking rules are in RTC-04, the implementation pattern is in RTC-05, and the naming and import decisions are in RTC-07. Live email remains pending provider setup. The database is disposable for testing. Mock members and past guest visits remain, and the real member CSV import is deferred.
- **Next:** the special day start date (RTC-16 Part C) is built and waiting on Terry's review under "Waiting on you". Once approved, file it as Part C "Record when Terry approves" says, then take the next item under "Next from Claude". **Read:** RTC-16 Part C.
- **Never:** Delete anything from 'Next from Claude' section unless specifically approved.  I don't want my notes removed and then I have to remember what to go review.  Sometimes your 'waiting on you' summaries don't cover everything I mentioned.

## Waiting on you

### Special day start date (RTC-16 Part C)
Built 2026-12-05 and checked in the preview. The database has a new table and was re-imported with sample data.
- **Where:** Indoor Programs, Junior Development's `...` menu, Schedule, **Advanced Saturday Match Play**. **Start Date** is above the Session table. Regular classes don't have it.
- **Try:** type 2/1/2027. The count drops from 22 to 17 and the schedule below moves to Feb 6. After Schedule the choice reads Complete, also after a reload.
- **Skipped dates:** a retry never books a date before the start date. When only earlier skips are left, the button reads **Save Start Date** and needs no courts.
- **Not checked:** a special day in a schedule without sessions (the sample data has none) and phone width.
- **Files:** `Data/Models/SpecialDayStart.cs`, `Data/RtcDbContext.cs`, `Pages/Admin/Programs/` (`Services/AutoSchedule.cs`, `Index.cshtml.cs`, `_AutoSchedule.cshtml`, `_AutoScheduleAvailability.cshtml`), `Scripts/admin/program-auto-schedule.ts`.

Decisions I made (answers go to RTC-16 Part C):
1. **Each menu choice keeps its own date,** like its courts, so each Saturday Afternoon Live level is entered separately. Should one date cover every level instead?
2. **A Complete choice stays disabled,** so a date typed too late can't be moved earlier from the dialog; the earlier classes would be booked in the booking dialog. Should a special day with a start date stay openable?
3. **Saved apart from the program,** so Weekly Hours, History and maintenance drafts don't carry it, and changing it isn't recorded anywhere.

**Your notes:**
->

## Next from Claude (in this order)

2. Aren't these done?  These were listed in 'later' and I moved them here b/c I think they are done.
	- **Event galleries on Home:** maybe a "recent activity" carousel (Terry, 2026-11-21).
		-> Done right?

		**Reply** Home's **At the Club** album is built. Staff curate the photos on the Home Page editor, and visitors open them in the gallery viewer. The album is the approved Home treatment for this item.

	- **Preview of a draft** on the public site (RTC-12).
		-> I actually don't rmember what this is.  Remind me and I'll decide where it goes.

		**Reply** This would let signed-in staff browse the public site using one site's Seasonal Maintenance Mode draft before applying its new hours, prices and program details. The draft editor and Apply/Discard are built. Public-page preview is still pending. [RTC-12](RTC-12-Brochure-Drafts.md#how-it-works-for-staff)

	- **Patterns:** public page usage cards titled "{Page Title} · {url}" (pattern 19); every public page keeps its Edit link, `_PageHead`, component sheet entry and View Site Page (patterns 32, 34, 39).
		-> Done right?

		**Reply** The shared usage-card, public Edit, component sheet and admin **View Site Page** patterns are built. I confirmed examples in the code. The page-by-page review is where to check coverage across individual routes. Home and the standalone Court Display have their own headers.

	- **The club:** the presentation and questions (RTC-10) and the page-by-page review (RTC-09), once the public site is in beta and you've reviewed it.
		-> This is (5) below right?

		**Reply** Yes. Step 5 covers preparing the presentation and club questions. RTC-09 is the list for the club's page-by-page review after your beta pass.

	- **Not planned yet:** RTC-11 lists ideas set aside (packages and punch cards, payment notifications, booking history page, and others). RTC-10 also asks whether the club wants a racket stringing tracker and which additional reports the desk would use.
		-> This is (5) below right?  Lets make sure my presentation has the 'future ideas' section listed in there for confirmation.

		**Reply** Yes. Step 5 should add a dedicated **Future Ideas** section to the presentation. It should cover packages and punch cards, payment notifications, booking history, racket stringing and additional desk reports, so the club can confirm which ideas it wants to consider. RTC-10 already has some of those questions.

3. **Weekly hours as JSON:** store a season's weekly hours on `SiteSeason` like a program's, so History shows and restores them; complete before release. **Read:** RTC-07 Tables "Sites and hours", RTC-04 "Site hours, seasons and closures", RTC-05 pattern 46.

4. **Test DB environment:** need concept of a test db environment where I can completely play around.  If ?test=1 and someone is loggged in we should just append `_Test` to the `DataPath` property.  So we'd want to anchor test=1 on all html anchors that are generated.  Camelot Core repo had a CamelotAnchorTagHelper.cs file.  You can read implementation, I don't want project ref just to get this feature...but decide if you want to just replicate it or if you have a better suggestion to support this.

5. **Presentation polish:** revise the presentation script, show selected prototypes and build safeguards, then cover the public site and admin training. Do not request the final member file until after the presentation (RTC-10).
	- The 'proto type' links in admin menu, nest them under the presentation section, and move presentation section all the way to the bottom of menu as an 'addition' so all 'normal' site menus are first to be seen.
	- Need to ask club...- Indoor JD - 2 or 3 1hr classes of same level in a row, 4-5, 5-6, 6-7 Should that be a single 'block' series for 3hr or 3 1hr series?  With 1hr series would be easier to drop one of the hours and make avail to public if no one signed up for that hour??
	- Do we need to update importer to only import classes and reservations during testing, when we do our final 'db create' do we just leave everything out?
	- **Pros' Role and start year:** empty until the club answers (RTC-10). -> Make sure this is in question doc, then don't need to mention it to me anymore, all answers I get from questions, I'll come make an updated step in this document about what to do
	- **Enabled:** added to the Programs row menu on 2026-11-22 (`f4046d5`). It controls public visibility. Staff can still select disabled programs in bookings. Enabling requires complete levels and weekly hours. -> Make note of how John's class is not 'enabled' so it doesn't show anywhere on site 'publicly' except for bookings.  Do we need these types of classes hidden or just we don't put in brochure but they are avail on site if you look at programs.  I lean the latter.

	  **Reply** John's demo is Enabled with Do Not List Class Publicly on, so it stays out of public listings and can still be opened by direct link or booked by staff. RTC-10 records your preference to list these classes on the site and leave them out of the brochure for the club to confirm.

	- Make sure questing logged about whether or not members can log in and reserve.  RAC offers it so we might want to.  
		- How far of window? Suggest smaller when users can do it.  3 days?
		- Only one reserveation by member at a time (so would need a flag if reservation was made by staff or member)?  A limit per three days?
		- Keep track of cancellations, if you cancel, can schedule online for a week?  Something liek that to prevent hogging reservations just to get it done before you even know if you want to play?
		- Offer only 'I'd like to reserve' option for members then that 'queue' shows up automatically on staff dashboard and they work through it and made 'decisions'?  Booking obviously notifies the member.

6. **Phase 5, cutover:** email through the club's Zoho account (Azure email service as fallback; SPF, DKIM), Hosting Bundle, staging site, club content review, swap `/rtc`, keep `/rtc-old` 30 days, and set up the court display shortcut (RTC-02).

## Later (not blocking)
- **Final polish:**
	- **Image picker review:** you check which folder each image picker opens on (RTC-03 Media plan).
	- **Hero photos:** you pick each site's hero photos on Site Details; the importer's list then matches.
	- **Decide on 15 Min Increments:** determine if booking and schedule times should be in 15-minute increments to support QuickStart 45min classes and finer grain of scheduliing and who gets to use '15 min' increments?  Everyone?  Only QS?  Ask club.
- **After First Release**
	- **Refresh flicker:** Home jumps on refresh; measure layout shifts, then likely self-host Archivo with fallback metrics (RTC-08 history, 2026-11-28).
	- **Phone review:** you review all mobile rendering after the first release (the session editor stacks today).
	- **Rain plan:** Move Inside for outdoor classes and lessons, the Home banner and Move Back Outside. Deferred while outdoor courts are not in use (RTC-04).
