# RTC: what Terry owes

Refreshed 2026-12-04. Record review notes after the arrows. RTC-00 describes how approved decisions are filed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](RTC-00-Goals-and-Decisions.md) (goals, decisions, session rules), then only the sections the next step's "Read:" hint names. RTC-03, 04, 05 and 07 are each 55 to 140 KB: list headings first (`grep -n "^## "`) and view just those sections. Memory applies.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Now:** Phase 4, court reservations, following [RTC-15](RTC-15-Bookings-Build.md). Terry reviews each step before the next.
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Where it stands:** steps 1 to 12, event times, Reports and Members (steps 14 and 15), pro-led drop-ins and the admin tidy-up are approved. Terry approved the Booking Email prototype (step 16), the booking dialog, closures, private lesson changes, Auto Schedule (step 17), and Full Schedule paging on 2026-12-03. Terry accepted the program scheduling revisions on 2026-12-04. The booking rules are in RTC-04, the implementation pattern is in RTC-05, and the naming and import decisions are in RTC-07. Live email remains pending provider setup. The database is disposable for testing. Mock members and past guest visits remain, and the real member CSV import is deferred.
- **Next:** start item 1 under "Next from Claude," Follow up tweaks to scheduling. Read RTC-04 "Booking dialog (staff)", "Auto Schedule from a program" and "Screens", and RTC-05 patterns 41 to 43. Answer Terry's Open Times typography question before changing that view.

## Waiting on you

No items awaiting review.

## Next from Claude (in this order)

1. Follow up tweaks to scheduling...
	- When staff is signed in, make the TOP blue banner with hours and name sticky, that scrolls away and then the 'next' header was sticky.  Need them both sticky when logged in.
	- Remove the Close Now button and add a sep and danger menu to staff dropdown menu as the third section (currently before the presentation group/section)
	- Trying to see where I like Open Times view...I'm more and more not liking it and immediately switch to 'Full Schedule'.  I'm thinking of removing it.  Maybe we just hide toggle option so code is there and offer it to club questions to see if they see any use in it.  So lets make that switch...
		- Switch order of toggler...Full Schedule | Open Times
		- Hide toggler (or don't render) and default to Full Schedule
		- Only other place I think we show other than court availability is auto schedule and booking modal...booking modal seems to show only schedule of hours of reservation, so need a partial render of shceuldes reservations...maybe the 'top and bottom' render to show stuff above the rendered hours kind of like how mobile does on left and right when only showing two courts and reservation spans court out of view.
		- Before you change this, can you tell my why the 'Open Times' in auto schedule looks 'bolder' in the text than the regular one in Crt Availability page?
		- On Full Schedule - move the legend below the chart left aligned.  Move 'ddd, MMM d' ABOVE the 7 day selector and use 'ddd, MMMM d' format instead.
	- Tally Spending in the Date Filter dropdown, that has a bunch of 'built in options' to create a date range, but I want to replicate the 'date picker' that the Start / End inputs show.  So we wouldn't have input, just change 'ddd, MMMM d' above to '{icon} ddd, MMMM d' and the whole thing is a link and it pops up the same functionality provided in tallyspending.  The picker is a custom Vue 3 component with day, month, and year views.
		C:\BTR\OpenSource\tally\src\tally\spending_report.js: DrillCalendar, plus its date-parsing/formatting helpers and month-name constants.
		C:\BTR\OpenSource\tally\src\tally\spending_report.css: .drill-calendar styles and the CSS variables they reference.
		C:\BTR\OpenSource\tally\src\tally\spending_report.html: example Start/End input wiring.
	- When did we add 'Enabled' to a program and what does it do?
	- Edit Booking modal - when editing a series, the callout for 'this one' or 'this and following' needs to be a danger call out.

	- Auto Schedule 
		- the dates, instead of {dot} seperated, we need a kcc table (full width) that is almost like the 'sessions' table on program page (same values, I'm just combining 2 tables)...
			- cols: Session, Dates, Times
			- final row - bold 'N classes to be scheduled.'
		- No overflow y on courts or anything inside modal.  The page just needs to scroll if modal falls off bottom.
		- "Open Times for Friday, December 18, 2026" heading...add '(First Day Needing Schedule)'

	- Curious how 'advanced' will display court for the 'special days' (i.e. Advanced Saturday Match Play) - would be nice if we put that in the Court Display - would be even nicer if auto scheduler could separate that into an own 'program/shcedule' to book - actually need to know how hard this is, b/c the booking is diff than regular classes.  Regular classes only take 2-3 courts, while 'special days' take 4-6...so I don't want to make it a sep program, but...
		- I need to be able to pick it seperately on booking modal
		- Need to be able to auto schedule separately

2. Aren't these done?  These were listed in 'later' and I moved them here b/c I think they are done.
	- **Event galleries on Home:** maybe a "recent activity" carousel (Terry, 2026-11-21).
		-> Done right?
	- **Preview of a draft** on the public site (RTC-12).
		-> I actually don't rmember what this is.  Remind me and I'll decide where it goes.
	- **Patterns:** public page usage cards titled "{Page Title} · {url}" (pattern 19); every public page keeps its Edit link, `_PageHead`, component sheet entry and View Site Page (patterns 32, 34, 39).
		-> Done right?
	- **The club:** the presentation and questions (RTC-10) and the page-by-page review (RTC-09), once the public site is in beta and you've reviewed it.
		-> This is (5) below right?
	- **Not planned yet:** RTC-11 lists ideas set aside (packages and punch cards, payment notifications, booking history page, and others). RTC-10 also asks whether the club wants a racket stringing tracker and which additional reports the desk would use.
		-> This is (5) below right?  Lets make sure my presentation has the 'future ideas' section listed in there for confirmation.

3. **Weekly hours as JSON:** store a season's weekly hours on `SiteSeason` like a program's, so History shows and restores them; complete before release. **Read:** RTC-07 Tables "Sites and hours", RTC-04 "Site hours, seasons and closures", RTC-05 pattern 46.

4. **Test DB environment:** need concept of a test db environment where I can completely play around.  If ?test=1 and someone is loggged in we should just append `_Test` to the `DataPath` property.  So we'd want to anchor test=1 on all html anchors that are generated.  Camelot Core repo had a CamelotAnchorTagHelper.cs file.  You can read implementation, I don't want project ref just to get this feature...but decide if you want to just replicate it or if you have a better suggestion to support this.

5. **Presentation polish:** revise the presentation script, show selected prototypes and build safeguards, then cover the public site and admin training. Do not request the final member file until after the presentation (RTC-10).
	- The 'proto type' links in admin menu, nest them under the presentation section, and move presentation section all the way to the bottom of menu as an 'addition' so all 'normal' site menus are first to be seen.
	- Need to ask club...- Indoor JD - 2 or 3 1hr classes of same level in a row, 4-5, 5-6, 6-7 Should that be a single 'block' series for 3hr or 3 1hr series?  With 1hr series would be easier to drop one of the hours and make avail to public if no one signed up for that hour??
	- Do we need to update importer to only import classes and reservations during testing, when we do our final 'db create' do we just leave everything out?
	- **Pros' Role and start year:** empty until the club answers (RTC-10). -> Make sure this is in question doc, then don't need to mention it to me anymore, all answers I get from questions, I'll come make an updated step in this document about what to do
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
