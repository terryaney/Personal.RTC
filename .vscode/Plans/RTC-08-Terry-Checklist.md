# RTC: what Terry owes

Refreshed 2026-12-05. Record review notes after the arrows. RTC-00 describes how approved decisions are filed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](RTC-00-Goals-and-Decisions.md) (goals, decisions, session rules), then only the sections the next step's "Read:" hint names. RTC-03, 04, 05 and 07 are each 55 to 140 KB: list headings first (`grep -n "^## "`) and view just those sections. Memory applies.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Now:** Phase 4, court reservations, following [RTC-15](RTC-15-Bookings-Build.md), currently its follow-up [RTC-16](RTC-16-Date-Boxes-and-Special-Days.md). Terry reviews each step before the next.
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Where it stands:** steps 1 to 12, event times, Reports and Members (steps 14 and 15), pro-led drop-ins and the admin tidy-up are approved. Terry approved the Booking Email prototype (step 16), the booking dialog, closures, private lesson changes, Auto Schedule (step 17), and Full Schedule paging on 2026-12-03. Terry accepted the program scheduling revisions on 2026-12-04, and approved the Full Schedule slices, the required series-scope choice, the Court Availability layout and the outside-hours demos on 2026-12-05 (filed in RTC-04 and RTC-05), and the date boxes (RTC-16 Part A) the same day (RTC-05 pattern 14). The booking rules are in RTC-04, the implementation pattern is in RTC-05, and the naming and import decisions are in RTC-07. Live email remains pending provider setup. The database is disposable for testing. Mock members and past guest visits remain, and the real member CSV import is deferred.
- **Next:** [RTC-16](RTC-16-Date-Boxes-and-Special-Days.md) Part B (special days) is built, with two maintenance mode safety changes, and waiting on Terry's review under "Waiting on you". The special day start date Terry asked for there is not built yet. Once approved, file it as RTC-16 "Record when Terry approves" says, then take the next item under "Next from Claude". **Read:** RTC-16 Part B and its "Record when Terry approves".
- **Never:** Delete anything from 'Next from Claude' section unless specifically approved.  I don't want my notes removed and then I have to remember what to go review.  Sometimes your 'waiting on you' summaries don't cover everything I mentioned.

## Waiting on you

### Special days booked on their own (RTC-16 Part B)
Built 2026-12-05. RTC-16's "Verify Part B" checks passed, and the sample data was re-imported afterward.
- **Programs list, Schedule menu:** Indoor Junior Development lists **Advanced Saturday Match Play** apart from **Advanced**, and Advanced Player Development lists **Saturday Afternoon Live** once per level. Each gets its own courts and series.
- **Booking dialog:** the Class or Program picker lists the special day, and picking it fills an empty Court Display with its name. Switching to another choice clears Court Display if it still holds that name.
- **Weekly Hours:** after a rename, the picker and Booking Saved show the new name, and a booking's history records it at its next save. Court Display on existing bookings keeps the old text (RTC-16's known limit).
- **Full Schedule:** on a Saturday, the name shows under the class.
- **Maintenance mode, Schedule menu:** it reads **Schedule (Leave Draft mode)**, is disabled, and the server refuses too. Before this, Auto Schedule saved into the draft (reproduced: 22 classes), so Apply or Discard would have lost them.
- **Maintenance mode, brochure import:** special days are never changed or removed. The review's **Not Imported** tab and its download list them under **Special Days to Review**, and the AI rules say to leave them out of the weekly hours. Checked with a hand-made results file, not a real AI run.
- **Not built yet:** the optional start date in the Auto Schedule dialog (your note below). The brochure has Advanced Saturday Match Play beginning October 3.

**Your notes:**
-> Special day in Auto Schedule dialog should get optional start date.  I don't want it in weekly hours and pollute that (already busy) interface any more.

### Date boxes on a real phone
They're only checked at phone size on desktop. On a phone, try a date in a booking or an admin form: does picking a day pop up the keyboard, and can you type a date with it? If it behaves badly, touch devices can keep the phone's own date input. The answer is recorded in RTC-05 pattern 14.

**Your notes:**
->  Everything worked on phone.

## Next from Claude (in this order)

1. **Plan booking special days separately within the same program.** 

- Before starting the hard work.  I want to change all date inputs in admin site.  Instead of any html5 date inputs, I want a bootstrap input group with our calendar icon (from date link in availability page) as the 'suffix' (but don't put any border / background between the 'input' and the suffix).  Let's fix this then stop to review before continuing to the hard part.

- Advanced Saturday Match Play is a labeled Weekly Hours row. The sample importer already puts its label in Court Display. The booking picker currently identifies program, schedule and level. Auto Schedule uses the same choice for regular and special rows at a level, so one court selection applies to both. Plan a separate choice in each picker, its own court selection and series, and the special-day label in Court Display. Decide whether a special day inherits its schedule's session dates and breaks or needs its own dates.

- **Plan:** [RTC-16](RTC-16-Date-Boxes-and-Special-Days.md): Part A, date boxes (review stop), then Part B, special days. Special days inherit their schedule's sessions and breaks; the date box takes typed m/d/yyyy; the booking dialog's Until and Booking Date are converted too (Terry, 2026-12-05).
- **Built:** Part A, approved 2026-12-05 (RTC-05 pattern 14). Part B built 2026-12-05, waiting on your review.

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
