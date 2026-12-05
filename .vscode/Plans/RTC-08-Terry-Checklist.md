# RTC: what Terry owes

Refreshed 2026-12-05. Record review notes after the arrows. RTC-00 describes how approved decisions are filed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](RTC-00-Goals-and-Decisions.md) (goals, decisions, session rules), then only the sections the next step's "Read:" hint names. RTC-03, 04, 05 and 07 are each 55 to 140 KB: list headings first (`grep -n "^## "`) and view just those sections. Memory applies.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Now:** Phase 4, court reservations, following [RTC-15](RTC-15-Bookings-Build.md). Terry reviews each step before the next.
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Where it stands:** steps 1 to 12, event times, Reports and Members (steps 14 and 15), pro-led drop-ins and the admin tidy-up are approved. Terry approved the Booking Email prototype (step 16), the booking dialog, closures, private lesson changes, Auto Schedule (step 17), and Full Schedule paging on 2026-12-03. Terry accepted the program scheduling revisions on 2026-12-04. The booking rules are in RTC-04, the implementation pattern is in RTC-05, and the naming and import decisions are in RTC-07. Live email remains pending provider setup. The database is disposable for testing. Mock members and past guest visits remain, and the real member CSV import is deferred.
- **Next:** review the revised Full Schedule previews, series-scope choice and outside-hours demos under "Waiting on you." Item 1a under "Next from Claude" covers planning for separately bookable special days. Read RTC-04 "Booking dialog (staff)" and "Auto Schedule from a program," and RTC-07's special-day decision under Site Programs.
- **Never:** Delete anything from 'Next from Claude' section unless specifically approved.  I don't want my notes removed and then I have to remember what to go review.  Sometimes your 'waiting on you' summaries don't cover everything I mentioned.

## Waiting on you

- **Ready for review (2026-12-05):** Booking and Auto Schedule now use read-only slices of the staff Full Schedule with booking names, times, colors and clipped edges. Auto Schedule uses Archivo in the grid, the standard Programs table styling, and the Courts picker above the preview. Edit Booking requires a series-scope choice before saving. The sample importer seeds one reschedulable Indoor reservation outside hours for the import day and the following day. The `--sample-booking-closure` option also seeds these demos on an existing development database.

- **Court Availability:** the hours and staff-name strip stays with the main nav for signed-in staff. Close Now and Reopen are in the staff menu before Presentation. Full Schedule is the default and the staff switch is hidden. The date above the week strip opens a day, month, and year picker. The legend is below the grid.

Review:

2. Booking modal - I said I didn't want open times in modal but rather a partial 'full schedule'...and by that I want to see 'exact' slice of full schedule (i.e. what is reserved in each item instead of just open/booked)

   **Reply** The current modal draws availability blocks with hover labels. The revision needs the actual staff Full Schedule blocks, including booking type, names or class, times, colors and closures, cropped to the modal's time window. Bookings that extend beyond the window keep the continuation edge. The preview stays read-only inside the modal.

	- Right, fix.

3. Auto Schedule - I said I didn't want open times in there either, but same as (2) above.

   **Reply** Replace its Open Times ruler with the same staff Full Schedule slice, on the first date with an unbooked class and around that day's class times. Staff can see which bookings are already on each court.

	- Right, fix.

4. You need to explain book again request to me...I don't know what that is.

   **Reply** In Seasons & Hours, changing hours can leave a booking outside the new hours. Its row offers **Reschedule**, which opens Court Availability with the old booking's details ready to reuse. Pick another date or time and save the replacement, then the system cancels the original occurrence. Leaving without saving keeps the original booking. The date picker carries that reschedule request when you change dates.

	- I thought importer was going to keep one sample 'outside of hours' exception for presentation to client...make that rule in importer to have a test case on 'today' and 'today + 1' so no matter what time of day I'm looking at it, I have a valid booking to play with after import.

	  **Built** The sample import seeds both dates and lists them under Bookings CSV demo. Open either Indoor maintenance exception in Seasons & Hours to find its reservation and **Reschedule** link. Two runs against a copy left one demo per date.

	  **Updated flow** Reschedule now opens Book Again on the exception or season editor, with **Booking Date** inside the dialog. Cancelling preserves the original. Saving cancels the original occurrence with the replacement and refreshes the outside-hours list on the same page.

- **Edit Booking:** the series scope uses an info callout. The small availability grid shows separate booking blocks and uses dashed edges when they continue above or below the visible hours.

Review:
1. Better idea here for series scope...go back to the previous (info I think) callout, but don't default the radio to either option and they MUST pick it before continuing.  That will solve it.

   **Reply** Keep the blue info callout and open it with both choices clear. Require the staff member to choose before saving. The server should also reject a series edit without an explicit scope. Today **Change Just This One** starts selected.

	- Right, fix.


2. The availability grid is discussed above.

   **Reply** Same Full Schedule slice as Court Availability review item 2. In Edit Booking, the booking being edited is excluded from the conflicts shown in the preview.

	- Right, fix.

- **Auto Schedule:** Session, Dates and Times are in one table with the number of bookings still to schedule. The preview labels the first day needing scheduling. The whole dialog scrolls, including the court picker. Both Open Times previews use the same type weights. The admin preview uses the system font and Court Availability uses Archivo.

Review:
1. As stated above, this is going to be a slice of 'real' full schedule.  I guess I'll decide on the font/look after I see it, but if not hard, I want to css 'just this part' to site font.

   **Reply** Archivo can be scoped to the schedule slice in the admin dialog. The table, picker and other admin text keep the admin font. You can judge the size and weight when the real schedule blocks are in place.

	- Right, fix.


2. The Session/Dates/Times 'table'.  Why isn't it wrapped in a standard 'admin' table (round borders, etc.).  I misspoke and said 'kcc' table (mixing my projects up).  It should look like the 'Programs' table it was launched from.  If you added any css to style this table specifically, remove it and use existing table styling from the Programs table.

   **Reply** The table uses `.admin-table`, but it lacks the Programs list's `.admin-table-card` wrapper, which supplies the rounded border. It also has Auto Schedule-specific footer styles. Use the same wrapper and standard table rows as Programs, including for the bold count, and remove the table-specific CSS.

	- Right, fix.


3. Lets put the Courts picker before the 'Open Tims for ...' heading and the 'full schedule' slice you are going to add

   **Reply** Put the Courts picker after the session table and date inputs, then show **Full Schedule for [date] (First Day Needing Schedule)** and the slice below it.

	- Right, fix.

## Next from Claude (in this order)

1. **Plan booking special days separately within the same program.** 

- Before starting the hard work.  I want to change all date inputs in admin site.  Instead of any html5 date inputs, I want a bootstrap input group with our calendar icon (from date link in availability page) as the 'suffix' (but don't put any border / background between the 'input' and the suffix).  Let's fix this then stop to review before continuing to the hard part.

- Advanced Saturday Match Play is a labeled Weekly Hours row. The sample importer already puts its label in Court Display. The booking picker currently identifies program, schedule and level. Auto Schedule uses the same choice for regular and special rows at a level, so one court selection applies to both. Plan a separate choice in each picker, its own court selection and series, and the special-day label in Court Display. Decide whether a special day inherits its schedule's session dates and breaks or needs its own dates.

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
