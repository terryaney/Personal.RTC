# RTC: what Terry owes

Refreshed 2026-12-13. Record review notes after the arrows. RTC-00 describes how approved decisions are filed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](../AgentGuidelines/RTC-00-Goals-and-Decisions.md) (decisions, session rules, and which guideline covers which area), then only the guideline sections the next step's "Read:" hint names. Plans holds only Terry's working docs (08, 10, 11 and any sub-plan); the current rules are in `.vscode/AgentGuidelines/`; `Implemented/` is history.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Where it stands:** Phase 4, court reservations, is built (all but the deferred Rain plan). The presentation polish from the club walkthrough is done (2026-12-13): Closing Notifications in the Payment Needed callout, closure-aware Full Schedule chips, This Week's in-page next week, the staff public preview (`?date=` and `?at=`), event promotions without Show After or Show Until, one Add Event, and Booked By and Booked On in the Bookings CSV. Misc Tweaks are done too (2026-12-13, rules filed in their guidelines): the Court display is the Day Sheet, member names never show publicly, Add Photos for content staff during events, and capped drop-ins (Maximum Drop-Ins, N of M spots filled, overbook confirm). The club presentation is Tuesday 2026-12-15. The importer's demo data: Round Robin (Demo) on Dec 16-17, John's 4.5 Group (Demo) Tuesdays 5:30pm on Courts 4-5 (cap 8), a guest fee to collect on Dec 15 and 16, and a "Court maintenance" closure 8:00-9:00am on Dec 16 over a sample reservation (its guest has a phone) and the Morning Regulars PCT group. The booking rules are in RTC-04, the implementation patterns in RTC-05, the schema in RTC-07. Live email remains pending provider setup. The database is disposable for testing; mock members remain, and the real member CSV import waits until after the presentation.
- **Next:** "Later from Claude" 1, member sign-in and reservations, in its own session (Terry's notes there; test as Terry, terry.aney@charter.net, a No Charge member at both sites from the importer; `Member.DisplayMyNameEnabled` is the switch it replaces). Then "Later from Claude" 3, **Demo Presentation**: rework [RTC-19](RTC-19-Club-Presentation-Script.md) and [RTC-19a](RTC-19a-Admin-Session-Notes.md) with Terry (they still describe the Court Floor display and Outdoor Scroll); Terry brings his "updates" ideas. **Read:** by area: importer and schema RTC-07; members, home page and admin dashboard RTC-03; reservations and the court display RTC-04; patterns RTC-05.
- **Never:** Delete anything from 'Later from Claude' section unless specifically approved.  I don't want my notes removed and then I have to remember what to go review.  Sometimes your 'waiting on you' summaries don't cover everything I mentioned.

## Waiting on you

- Nothing right now.

## Later from Claude (in this order)

1. Reservations - We need to have 'Member' role and login capabilities.  This will allow members to log in and make reservations.  
- Still keeping their names hidden on the public site, but if they are logged in, it shows their own name on a reservation they are on.
- Need to REALLY make sure this is as easy to use as possible for members.
- When logged in as a member or booking staff, the 60/90 min reservation options on home page (and booking, but that is already) should be links.
- Member can edit/cancel their own reservations THEY created (members that are part of reservations can't)
- Member booking dialog basically same as staff dialog...
	- Booking type is always Reservation so you can remove / hide that.  Just the ball machine label, and relabel for Members to 'I want to use a Ball Machine', if non avail, disable and put (non available) in the label based on hour selection.
	- No Desk Notes - hide that - for that matter, also remove the (Staff Only) in label, since it IS always staff only and we'll teach them it doesn't show to public.
	- Player's name is filled in automatically.  They can't type in a new guest name, only able to find existing. When players selected, they don't see rate picker or payment info, but instead a label saying due type...one of:
		- No Charge
		- PT: $30/hr
		- 'promotions', so in our case only SIFD: $30/hr
		- all others just, CT: $24/hr
	- Need to add question during demo about how we deal with members making reservations but want to bring a guest.
- In addition to member confirmation emails, we need to BCC staff at {something}@rochestertennis.com - put note in demo to ask what this should be.  Can they add 'bookings@'?
- Drop In ability for members...
	- The 'Record Who Showed Up' for members should be, 'I Am Coming' tooltip, clicking it shows a confirmation dialog just confirming the class time and that you plan on coming.
	- If member is coming, the button should tooltip to 'I have to Cancel' and clicking it should show a confirmation dialog for canceling their attendance.  This also records a cancellation in db schema mentioned below.
	- Always display n of m spots filled like it does for staff.  If >= max, just display 'Group Full', and icon to do drop in disabled (unless you are part of goroup to support cancel)  Probably need to notify staff for this situation as well

- Staff Login - we need to have a polling mechanism for notifications and alerts, which staff can dismiss after a member reservation for a certain day.
	- So Booking might need a `BookingStatus' flag (but you can make suggestions).  
		- 'StaffCreated' - when staff creates a reservation.
		- 'Confirmed' - when any staff confirms/saves a member created reservation reservation.
		- 'MemberCreated' - when a member makes/edits a reservation and not notified yet.
		- 'StaffNotified' - after polling sent a browser notification to staff but still needs confirmation.
	- Add polling while logged in, every 5 mins?  I think we just look at 'today' and 'tomorrow', so warning dialog should have that seperation clearly indicated.
		- For any BookingStatus = 'MemberCreated', display a notification toast/sound on site, and change status to 'StaffNotified' and add to callout listed next.
		- For any = 'StaffNotified', they need to be part of the 'danger' alert like payment needed (relabel that to 'Guest Payment Needed' since I believe that is what it is) and Closing Notifications.  This type of notification should be first and title can be 'Confirm Member Reservations'
			- Each line should be `{Member Who Made} Court {court numbers}, time {with ball machine}`, then a secondary line like closing notifications with {dot} delimited {Member, RateCode}.  Clicking the member shows 'Open Booking', 'sep', 'Confirm Booking' - confirm toggles state to Confirmed and removes from list.  Same if they open and save booking - when status is Notified or MemberEdit, save should be 'Confirm and Save'

- Additional DB Flags (make note to discuss at demo, but add the following)
	- Member.ActiveReservations - count of reservations crated by user from 'now' until now+public booking window.  Start with only allowing 2 active reservations.
	- Member.CanceledReservations - count of reservations canceled by the member >= 1hr after creation.  Need to ask during demo what kind of rule we want, payment or disable ability to make reservations?  When does the window clear?
	- `Member.DisplayMyNameEnabled` can probably be removed entirely once member logins are enabled.  You'll only ever see your own name on the public site.

3. Demo Presentation - After everything above is done, we'll once again massage the script / game plan for Tuesdays demo.  Needs to focus on 'freshness' (events, updates, 'this week at' section, etc. - and court reservations) - I only have 1hr before staff has to work again, so need to keep it tight showing 'updated look' - they'll like that, I should show programs, but rest is only a cursory glance and they can explorer when I publish.  I have ideas on 'updates' I want to demo, and I'll discuss those when finished.

	**Notes (Claude, 2026-12-13):** the script is [RTC-19](RTC-19-Club-Presentation-Script.md) (public site, in the freshness order Terry set on 2026-12-12); the admin notes are in [RTC-19a](RTC-19a-Admin-Session-Notes.md), and Terry's admin workflow is still to come. **After the demo:** put the banner and alert timer back to 30 seconds (`const interval = 10_000` and its comment in `src/Scripts/shared/banner.ts`), turn off `DoubleForPresentation`, and re-import. Ask the club for the final member file only after the presentation (RTC-10).

	RTC-19 and RTC-19a still describe Court Floor; they get fixed in Demo Presentation.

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
