# RTC: what Terry owes

Refreshed 2026-12-14. Record review notes after the arrows. RTC-00 describes how approved decisions are filed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](../AgentGuidelines/RTC-00-Goals-and-Decisions.md) (decisions, session rules, and which guideline covers which area), then only the guideline sections the next step's "Read:" hint names. Plans holds only Terry's working docs (08, 10, 11 and any sub-plan); the current rules are in `.vscode/AgentGuidelines/`; `Implemented/` is history.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Where it stands:** Phase 4, court reservations, is built (all but the deferred Rain plan), and so is member sign-in and reservations: members sign in with their directory email, book, change, drag and cancel their reservations, join and leave drop-ins, and see My Bookings; staff confirm member reservations from the callout and an alert toast with a chime. Its rules are filed (2026-12-14): sign-in in RTC-03 "Who signs in", the rest in RTC-04 "Member reservations", the save wrapper in RTC-05 pattern 48, the columns in RTC-07, and the staff explanation in How-It-Works "Member reservations". Player pickers mark the row Enter acts on and open into their filter from the keyboard (RTC-04 Booking dialog, RTC-05 pattern 14). The club presentation is Tuesday 2026-12-15. The importer's demo data: Round Robin (Demo) on Dec 16-17, John's 4.5 Group (Demo) Tuesdays 5:30pm on Courts 4-5 (cap 8), a guest fee to collect on Dec 15 and 16, a "Court maintenance" closure 8:00-9:00am on Dec 16 over a sample reservation and the Morning Regulars PCT group, and test members Terry Aney (his staff email) and Tom Aney, No Charge at both sites. Live email remains pending provider setup. The database is disposable for testing; mock members remain, and the real member CSV import waits until after the presentation.
- **Next:** "Later from Claude" 1, **Demo Presentation**: rework [RTC-19](RTC-19-Club-Presentation-Script.md) and [RTC-19a](RTC-19a-Admin-Session-Notes.md) with Terry (they still describe the Court Floor display, Outdoor Scroll and Display My Name), using Terry's notes under that item; Terry brings his "updates" ideas. **Read:** RTC-19 and RTC-19a, RTC-04 "Member reservations" for the member demo, and How-It-Works for wording.
- **Never:** Delete anything from 'Later from Claude' section unless specifically approved.  I don't want my notes removed and then I have to remember what to go review.  Sometimes your 'waiting on you' summaries don't cover everything I mentioned.

## Waiting on you

Nothing waiting.

## Later from Claude (in this order)

1. Demo Presentation - After everything above is done, we'll once again massage the script / game plan for Tuesdays demo.  Needs to focus on 'freshness' (events, updates, 'this week at' section, etc. - and court reservations) - I only have 1hr before staff has to work again, so need to keep it tight showing 'updated look' - they'll like that, I should show programs, but rest is only a cursory glance and they can explorer when I publish.  I have ideas on 'updates' I want to demo, and I'll discuss those when finished.

	**Notes (Claude, 2026-12-13):** the script is [RTC-19](RTC-19-Club-Presentation-Script.md) (public site, in the freshness order Terry set on 2026-12-12); the admin notes are in [RTC-19a](RTC-19a-Admin-Session-Notes.md), and Terry's admin workflow is still to come. **After the demo:** every demo-only difference (timers, presentation switches, importer sample data) is listed in [RTC-19 "After the demo"](RTC-19-Club-Presentation-Script.md#after-the-demo); Terry decides when each goes. Ask the club for the final member file only after the presentation (RTC-10).

	RTC-19 and RTC-19a still describe Court Floor; they get fixed in Demo Presentation.

	Show member bookings and too many bookings, and 'other member' scenarios with Tom
	- Make note to tell them that NC people are not shown to 'other members' - staff and NC member only can see.

	Shared emails: when two members share an email, sign-in picks the oldest member record. Revisit with the real member file.
		- Feel like we should confirm that members can't have shared email

	For the demo (add to RTC-19): members bringing guests; the BCC address (bookings@rochestertennis.com?); the cancel counts (CanceledReservations and CanceledDropIns track only members' own online bookings: free 24 hours or more before the start or within an hour of booking or joining, 0.5 each to the canceller and the member who made it when another player cancels, never for anything staff booked or added; what should a high count do, payment or no more online booking, and when does it reset?); the chip menu (Remove Me From Booking with three or more players, Cancel Booking for any player); show "other member" with Tom Aney; is 2 active reservations right; shared family emails.

	- Additional DB Flags (make note to discuss at demo, but add the following)
		- Member.ActiveReservations - count of reservations crated by user from 'now' until now+public booking window.  Start with only allowing 2 active reservations.
		- Member.CanceledReservations - count of reservations canceled by the member >= 1hr after creation.  Need to ask during demo what kind of rule we want, payment or disable ability to make reservations?  When does the window clear?
		- `Member.DisplayMyNameEnabled` can probably be removed entirely once member logins are enabled.  You'll only ever see your own name on the public site.


2. **Phase 5, cutover:** email through the club's Zoho account (Azure email service as fallback; SPF, DKIM), Hosting Bundle, staging site, club content review, swap `/rtc`, keep `/rtc-old` 30 days, and set up the court display shortcut ([RTC-02 Phases](../AgentGuidelines/RTC-02-Platform-Migration.md#phases), which has the shortcut's flags).

- Also for booking confirm - need slightly diff for each member.  The confirm to each member should show who they are reserving with, but any 'rate' information should only be shown for the addressed user.

3. **Test DB environment:** need concept of a test db environment where I can completely play around.  If ?test=1 and someone is loggged in we should just append `_Test` to the `DataPath` property.  So we'd want to anchor test=1 on all html anchors that are generated.  Camelot Core repo had a CamelotAnchorTagHelper.cs file.  You can read implementation, I don't want project ref just to get this feature...but decide if you want to just replicate it or if you have a better suggestion to support this.  Or maybe...

In Seasonal Maintenance Mode, your changes (next year's prices, hours, programs) go to a private draft, and the public pages keep showing live until Apply. Preview would be a switch for signed-in staff that shows the public site from the draft, with a banner and a link back to live, so you can proofread before publishing. It was planned for after the public pages exist and before cutover, and they exist now. [RTC-12](../AgentGuidelines/RTC-12-Brochure-Drafts.md#how-it-works-for-staff)

I want to also discuss a 'backup' plan for dbs in addition to our draft.  i.e. how often do we back up and what is cost and is it a scheduled windows job or what.

4. Guest to Member Merge - Do we want/need?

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
