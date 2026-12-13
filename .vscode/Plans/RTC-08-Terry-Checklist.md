# RTC: what Terry owes

Refreshed 2026-12-07. Record review notes after the arrows. RTC-00 describes how approved decisions are filed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](../AgentGuidelines/RTC-00-Goals-and-Decisions.md) (decisions, session rules, and which guideline covers which area), then only the guideline sections the next step's "Read:" hint names. Plans holds only Terry's working docs (08, 10, 11 and any sub-plan); the current rules are in `.vscode/AgentGuidelines/`; `Implemented/` is history.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Where it stands:** Phase 4, court reservations, is built through [RTC-15](Implemented/RTC-15-Bookings-Build.md) (all but the deferred Rain plan) and its follow-ups. [RTC-18](Implemented/RTC-18-Simplify-History-Deletes-Series-and-Scheduling.md) (no history, hard deletes with `BookingAudit`, simple series, Schedule Session, chip pencil and inline delete, Record Who Showed Up, staff past days) is done and committed, and its decisions are filed (2026-12-07). The booking rules are in RTC-04, the implementation patterns in RTC-05, the schema in RTC-07. Live email remains pending provider setup. The database is disposable for testing. Mock members and past guest visits remain, and the real member CSV import is deferred.
- **Next:** "Next from Claude" item 4, presentation polish. [RTC-19](RTC-19-Club-Presentation-Script.md) is at draft 2 (public site only, no admin screens); Terry reviews it, then supplies the admin workflow for a later session ([RTC-19a](RTC-19a-Admin-Session-Notes.md)). The club's answers become steps under item 4. Then item 5. **Read:** RTC-19, RTC-05 pattern 47 (presentation modes).
- **Never:** Delete anything from 'Next from Claude' section unless specifically approved.  I don't want my notes removed and then I have to remember what to go review.  Sometimes your 'waiting on you' summaries don't cover everything I mentioned.

## Waiting on you

1. **Presentation, Tuesday 2026-12-15:** review [RTC-19](RTC-19-Club-Presentation-Script.md), and try **Site for Phone** with your phone on the RTC Wi-Fi beforehand.
2. **Next F5:** open the username menu (public site and admin) and check the Presentation section: two toggles, four indented prototype links, last in the menu.

## Next from Claude (in this order)

4. **Presentation polish:** revise the presentation script, show selected prototypes and build safeguards, then cover the public site and admin training. Do not request the final member file until after the presentation (RTC-10).
	- The 'proto type' links in admin menu, nest them under the presentation section, and move presentation section all the way to the bottom of menu as an 'addition' so all 'normal' site menus are first to be seen.

	  **Reply** Done: the four prototype links sit indented under the Presentation header with no divider, and the Presentation section is now the last thing in each menu (below Sign Out on the public site). Not yet tried in a browser; check it on your next F5. Where each prototype fits in the show, what it changes and which to pick is in [RTC-19](RTC-19-Club-Presentation-Script.md), the 45-60 minute presentation script (2026-12-07).

	- Need to ask club...- Indoor JD - 2 or 3 1hr classes of same level in a row, 4-5, 5-6, 6-7 Should that be a single 'block' series for 3hr or 3 1hr series?  With 1hr series would be easier to drop one of the hours and make avail to public if no one signed up for that hour??

	  **Reply** Logged as [RTC-10](RTC-10-Club-Review.md) question 19 (2026-12-07).

	- Do we need to update importer to only import classes and reservations during testing, when we do our final 'db create' do we just leave everything out?

	  **Reply** No importer change needed. It already has an `Import:SampleData` setting, on for testing and meant to be off for the final database. Off, it skips the made-up members and households, PCT groups, the 14 days of sample bookings, John's 4.5 Group (Demo) and the closure demo, and imports only the real data (sites, rates, programs, events, pros, What's New, photos, documents). The double copy of event photos is a separate setting, `DoubleForPresentation`, turned off after the presentation. The real member list stays empty until you send the CSV (2026-12-07).

	- **Pros' Role and start year:** empty until the club answers (RTC-10). -> Make sure this is in question doc, then don't need to mention it to me anymore, all answers I get from questions, I'll come make an updated step in this document about what to do

	  **Reply** Role and start year are both in [RTC-10](RTC-10-Club-Review.md) question 9. Nothing more here (2026-12-07).

	- **Enabled:** added to the Programs row menu on 2026-11-22 (`f4046d5`). It controls public visibility. Staff can still select disabled programs in bookings. Enabling requires complete levels and weekly hours. -> Make note of how John's class is not 'enabled' so it doesn't show anywhere on site 'publicly' except for bookings.  Do we need these types of classes hidden or just we don't put in brochure but they are avail on site if you look at programs.  I lean the latter.

	  **Reply** John's demo is Enabled with Do Not List Class Publicly on, so it stays out of public listings and can still be opened by direct link or booked by staff. RTC-10 records your preference to list these classes on the site and leave them out of the brochure for the club to confirm.

	- Need to learn about how 'good' our scheduling in in terms of series and modifying series...i.e. how does it compare to say apple/google calendar?

	  **Reply** Answered by [RTC-18](Implemented/RTC-18-Simplify-History-Deletes-Series-and-Scheduling.md): a series is now only a shared `SeriesId`, with Edit This One and Edit This and All That Follow (Court Display and Desk Notes) like a calendar's "this event" and "this and following", and no splitting or gap filling (RTC-04 Rules).

	- Make sure questing logged about whether or not members can log in and reserve.  RAC offers it so we might want to.  
		- How far of window? Suggest smaller when users can do it.  3 days?
		- Only one reserveation by member at a time (so would need a flag if reservation was made by staff or member)?  A limit per three days?
		- Keep track of cancellations, if you cancel, can schedule online for a week?  Something liek that to prevent hogging reservations just to get it done before you even know if you want to play?
		- Offer only 'I'd like to reserve' option for members then that 'queue' shows up automatically on staff dashboard and they work through it and made 'decisions'?  Booking obviously notifies the member.

	  **Reply** Logged as [RTC-10](RTC-10-Club-Review.md) question 20, with each of your four ideas as a sub-question (2026-12-07).

	- **Closed block: list every player, flag who was emailed (Terry, 2026-12-08):** when a Closed block on the calendar cancels or changes bookings, Booking Saved should list every affected player with their phone number, and mark the ones the email went to.

	  **Reply** Noted, not built. Today the result shows two name-only lists: Emailed, and Call (No Email). Phone numbers appear only on the Bookings Outside Open Hours list. The change: one list of all players, each with phone (email when there is no phone), and an Emailed flag on those already sent the letter. PCT groups, pros and cancelled classes keep their own lines (2026-12-08).

	- **Program schedule edits after classes are booked (Terry, 2026-12-08):** warn that classes are already scheduled and suggest deleting from today forward, then using Schedule Session for the rest.

	  **Reply** Confirmed in the code: saving a program's weekly hours, schedules, sessions or levels changes no bookings and shows no warning. Schedule Session refuses to run while the class has future bookings and says to delete them first. Proposed: when a program is saved and it has future class bookings, show a notice with the count and first date: "N classes are already booked from <date>. Delete them from today forward, then use Schedule Session to book the new times." Needs your yes before building (2026-12-08).



	- **Presentation focus (Terry, 2026-12-12):** show the differences, not the admin screens. Weight: Home and freshness, Programs (second most used), Events with themes and photo crop, then Court Availability (expected to be the most used) with the court sheet on a monitor or TV.

	  **Reply** RTC-19 rewritten to that order (2026-12-12). Draft 1's admin, desk and prototype notes are kept in [RTC-19a](RTC-19a-Admin-Session-Notes.md).

	- **Admin workflow for the later session:** still to come from Terry.

	- **After the demo:** put the banner and alert timer back to 30 seconds (`const interval = 10_000` and its comment in `src/Scripts/shared/banner.ts`), and turn off `DoubleForPresentation`, then re-import.

	  **Reply** The timer is 10 seconds for the demo only. The importer now also seeds Round Robin (Demo) on the import day and the next, for the phone upload, and its two closures read "Court maintenance". Both are sample data, gone with `Import:SampleData` off (2026-12-12).

5. **Phase 5, cutover:** email through the club's Zoho account (Azure email service as fallback; SPF, DKIM), Hosting Bundle, staging site, club content review, swap `/rtc`, keep `/rtc-old` 30 days, and set up the court display shortcut ([RTC-02 Phases](../AgentGuidelines/RTC-02-Platform-Migration.md#phases), which has the shortcut's flags).

6. **Test DB environment:** need concept of a test db environment where I can completely play around.  If ?test=1 and someone is loggged in we should just append `_Test` to the `DataPath` property.  So we'd want to anchor test=1 on all html anchors that are generated.  Camelot Core repo had a CamelotAnchorTagHelper.cs file.  You can read implementation, I don't want project ref just to get this feature...but decide if you want to just replicate it or if you have a better suggestion to support this.  Or maybe...

In Seasonal Maintenance Mode, your changes (next year's prices, hours, programs) go to a private draft, and the public pages keep showing live until Apply. Preview would be a switch for signed-in staff that shows the public site from the draft, with a banner and a link back to live, so you can proofread before publishing. It was planned for after the public pages exist and before cutover, and they exist now. [RTC-12](../AgentGuidelines/RTC-12-Brochure-Drafts.md#how-it-works-for-staff)

I want to also discuss a 'backup' plan for dbs in addition to our draft.  i.e. how often do we back up and what is cost and is it a scheduled windows job or what.

## Later (not blocking)
- **Final polish:**
	- **Image picker review:** you check which folder each image picker opens on (RTC-03 Media plan).
	- **Hero photos:** you pick each site's hero photos on Site Details; the importer's list then matches.
	- **Decide on 15 Min Increments:** determine if booking and schedule times should be in 15-minute increments to support QuickStart 45min classes and finer grain of scheduliing and who gets to use '15 min' increments?  Everyone?  Only QS?  Ask club.

		  **Reply** Covered by [RTC-10](RTC-10-Club-Review.md) question 13: the club's answer decides it (2026-12-07).
- **After First Release**
	- **Refresh flicker:** Home jumps on refresh; measure layout shifts, then likely self-host Archivo with fallback metrics (RTC-08 history, 2026-11-28).
	- **Phone review:** you review all mobile rendering after the first release (the session editor stacks today).
	- **Court Time Adjustment:** on a past booking's edit, a selector to shorten the played length (original minus 30m, minus 60m, and so on, down to but not including 0m; the full time removed is just Delete) without court availability checks (Terry, 2026-12-06).
	- **Rain plan:** Move Inside for outdoor classes and lessons, the Home banner and Move Back Outside. Deferred while outdoor courts are not in use (RTC-04).
