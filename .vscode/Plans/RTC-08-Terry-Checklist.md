# RTC: what Terry owes

Refreshed 2026-12-13. Record review notes after the arrows. RTC-00 describes how approved decisions are filed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](../AgentGuidelines/RTC-00-Goals-and-Decisions.md) (decisions, session rules, and which guideline covers which area), then only the guideline sections the next step's "Read:" hint names. Plans holds only Terry's working docs (08, 10, 11 and any sub-plan); the current rules are in `.vscode/AgentGuidelines/`; `Implemented/` is history.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Where it stands:** Phase 4, court reservations, is built (all but the deferred Rain plan). The presentation polish from the club walkthrough is done and committed (2026-12-13): Closing Notifications in the Payment Needed callout, closure-aware Full Schedule chips, This Week's in-page next week, the staff public preview (`?date=` and `?at=`), event promotions without Show After or Show Until, one Add Event, and Booked By and Booked On in the Bookings CSV. The club presentation is Tuesday 2026-12-15. The importer's demo data: Round Robin (Demo) on Dec 16-17, a guest fee to collect on Dec 15 and 16, and a "Court maintenance" closure 8:00-9:00am on Dec 16 over a sample reservation (its guest has a phone) and the Morning Regulars PCT group. The booking rules are in RTC-04, the implementation patterns in RTC-05, the schema in RTC-07. Live email remains pending provider setup. The database is disposable for testing; mock members remain, and the real member CSV import waits until after the presentation.
- **Next:** "Misc Tweaks" below, top to bottom, one item at a time: build, re-import when the importer or data changes, check it in the preview, then write the reply under the item and file the rule in its guideline. Two items are not built in this pass: Reservations 1 (member login) gets its own session afterward (only keep it in mind), and Mobile Images 1 is a question to answer first. Demo Presentation comes last. **Read:** by area: importer and schema RTC-07; members, home page and admin dashboard RTC-03; reservations and the court display RTC-04; patterns RTC-05.
- **Never:** Delete anything from 'Later from Claude' section unless specifically approved.  I don't want my notes removed and then I have to remember what to go review.  Sometimes your 'waiting on you' summaries don't cover everything I mentioned.

## Waiting on you

Nothing right now.

## Misc Tweaks

Importer
1. Importer: Add Terry Aney, terry.aney@charter.net, 507-250-3392, Individual Member to both sites, No Charge on both sites. (me) as a member.  Keep this in importer until further notice.
2. Schedule all Cario Tennis programs on Court 2.  Should be no conflicts.

Members
1. Edit Screen - for now, HIDE the 'Display My Name on Reservations' and on the public site NEVER show names.  I plan (in a new session) to add member login / reservations - so we'll still want to show 'my name' when logged in on reservations, don't completely remove code, basically just treat everyone as 'don't display name name' for now.  Staff site still sees all.

Home Page
1. Don't use 'short name' for This Week for programs.  Use Medium name flow instead.
2. For 'Tommorrow/Today' section, lets put that BEFORE 'This Week', 'We Had a Blast' section remains afterwards

Admin Dashboard
1. Reports - lets add two more reports, clicking them in the table simply shows a boostrap modal saying integration pending or something.  'CSV Export to SQUARE' and 'CSV Export to QuickBooks'.  Add one more before these two, 'Booking Audit' - Displays any booking changes that would have reduced the cost of a booking.  Again with a modal of 'to be implemented'.
2. Callout in staff text - markdown way for staff to mark a block as a callout, so it renders with a CSS class the site styles (the green Please Take Note look). Standard markdown's blockquote (`> text`) should render as that callout with no new syntax, listed in the Formatting pane as Callout; a new command (`[text](callout)`) would be inline only.
3. Programs
- Beofore 'Cost and Membership' section, after the name's section, move the 'Do not List Class Publicly' switch, then under it put the 'Record Drop In Names' switch.
- If Drop In toggled on, we need  to enable an input of the maximum number of drop-in attendees allowed for that program.  Members stating they want to come via online reservations mentioned below would obey this value.

Mobile Images
1. Is there a button prominent on mobile when event is happening that logged in 'content' users can immediately find to upload images?  Multi image mobile upload?

Reservations
1. We need to have 'Member' role and login capabilities.  This will allow members to log in and make reservations, while still keeping their names hidden on the public site.  I have some iterating to do on this one, so probably a new session once above is complete, but I wanted you to be aware of it.  The prototype will focus on MAJOR ease of use.  MINIMIZING the clicks needs by a user to make a booking.
2. I've decided I want the 'Day Sheet' for Court Display instead of Court Floor.  Board=Full Schedule, Earlier=Shown, Names=Labels Only (I think, basically 'never')

Demo Presentation
1. After everything above is done, we'll once again massage the script / game plan for Tuesdays demo.  Needs to focus on 'freshness' (events, updates, 'this week at' section, etc. - and court reservations) - I only have 1hr before staff has to work again, so need to keep it tight showing 'updated look' - they'll like that, I should show programs, but rest is only a cursory glance and they can explorer when I publish.  I have ideas on 'updates' I want to demo, and I'll discuss those when finished.

	**Notes (Claude, 2026-12-13):** the script is [RTC-19](RTC-19-Club-Presentation-Script.md) (public site, in the freshness order Terry set on 2026-12-12); the admin notes are in [RTC-19a](RTC-19a-Admin-Session-Notes.md), and Terry's admin workflow is still to come. **After the demo:** put the banner and alert timer back to 30 seconds (`const interval = 10_000` and its comment in `src/Scripts/shared/banner.ts`), turn off `DoubleForPresentation`, and re-import. Ask the club for the final member file only after the presentation (RTC-10).


## Later from Claude (in this order)

4. Guest to Member Merge - Do we want/need?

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
