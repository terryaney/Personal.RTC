# RTC: what Terry owes

Refreshed 2026-12-13. Record review notes after the arrows. RTC-00 describes how approved decisions are filed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](../AgentGuidelines/RTC-00-Goals-and-Decisions.md) (decisions, session rules, and which guideline covers which area), then only the guideline sections the next step's "Read:" hint names. Plans holds only Terry's working docs (08, 10, 11 and any sub-plan); the current rules are in `.vscode/AgentGuidelines/`; `Implemented/` is history.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Where it stands:** Phase 4, court reservations, is built (all but the deferred Rain plan). The presentation polish from the club walkthrough is done (2026-12-13): Closing Notifications in the Payment Needed callout, closure-aware Full Schedule chips, This Week's in-page next week, the staff public preview (`?date=` and `?at=`), event promotions without Show After or Show Until, one Add Event, and Booked By and Booked On in the Bookings CSV. Misc Tweaks are done too (2026-12-13, rules filed in their guidelines): the Court display is the Day Sheet, member names never show publicly, Add Photos for content staff during events, and capped drop-ins (Maximum Drop-Ins, N of M spots filled, overbook confirm). The club presentation is Tuesday 2026-12-15. The importer's demo data: Round Robin (Demo) on Dec 16-17, John's 4.5 Group (Demo) Tuesdays 5:30pm on Courts 4-5 (cap 8), a guest fee to collect on Dec 15 and 16, and a "Court maintenance" closure 8:00-9:00am on Dec 16 over a sample reservation (its guest has a phone) and the Morning Regulars PCT group. The booking rules are in RTC-04, the implementation patterns in RTC-05, the schema in RTC-07. Live email remains pending provider setup. The database is disposable for testing; mock members remain, and the real member CSV import waits until after the presentation. Member sign-in and reservations ("Later from Claude" 1) are built, verified in the preview and committed (2026-12-13): members sign in with their directory email, book, change, drag and cancel their own reservations, join and leave drop-ins, and staff confirm them from the callout and an alert toast with a chime. The new rules wait in "Waiting on you" before they are filed in the guidelines.
- **Next:** Terry reviews "Waiting on you"; Claude then files the approved rules in RTC-03 (who signs in), RTC-04 (member reservations, statuses, drop-in attendance, alerts; the stale "public sees only Open Times" line), RTC-05 (the member wrapper over the staff save) and RTC-07 (the schema below), plus How-It-Works. Then "Later from Claude" 3, **Demo Presentation**: rework [RTC-19](RTC-19-Club-Presentation-Script.md) and [RTC-19a](RTC-19a-Admin-Session-Notes.md) with Terry (they still describe the Court Floor display and Outdoor Scroll); Terry brings his "updates" ideas. **Read:** by area: importer and schema RTC-07; members, home page and admin dashboard RTC-03; reservations and the court display RTC-04; patterns RTC-05.
- **Never:** Delete anything from 'Later from Claude' section unless specifically approved.  I don't want my notes removed and then I have to remember what to go review.  Sometimes your 'waiting on you' summaries don't cover everything I mentioned.

## Waiting on you

Member reservations (2026-12-13). Each is how it works now; say OK or what to change.
- **Statuses (approved, Terry 2026-12-13):** three, not four: Staff, Member (made or changed by a member, waiting) and Confirmed. "Staff notified" is not stored: each staff browser remembers which alerts it already showed, so every staff member gets the toast once.
- **Active limit (live count approved, Terry 2026-12-13):** counted live (the member's upcoming reservations at that site within the booking window), no stored column. `Site.MaxActivePublicBookings` is on Booking Details as Max Active Public Bookings, imported as 2. At the limit, clicking an open time, a 60/90-Min line or Book Other Time shows "You've already booked your maximum of 2 upcoming reservations at the Indoor Site." instead of the dialog, with no suggestion to cancel one. Cancel confirms (a reservation or a drop-in spot) say in bold red, only when that cancel would count: "Cancelling reservations is logged on your account for the club's review." (Terry, 2026-12-14)
- **Schema (Display My Name removal approved, Terry 2026-12-13):** `Booking.Status`, `Booking.CreatedByMemberId`, `BookingPlayer.MemberAddedAt` (when a member joined a drop-in online; null when staff added them), `Member.CanceledReservations` (decimal, for half counts), `Member.CanceledDropIns`; `Member.DisplayMyName` and its switch, CSV column and importer field are gone. Merge moves `CreatedByMemberId` too.
- **Shared emails:** when two members share an email, sign-in picks the oldest member record. Revisit with the real member file.
- **Where members book:** only at sites where they hold a membership; elsewhere the page says to call the desk. Players must be members of that site, found by name (2 or more letters, names only, no emails).
- **Rates:** a member's players get the rate staff's dialog would pick (No Charge, else the CT or PT window covering the start). SIFD and Custom are staff-only; a rate staff set stays when the member changes the booking. Members see "No Charge", "PT: $30/hr" or "CT: $24/hr". No Charge covers court reservations only, so a No Charge player's line never says "not paid"; drop-in classes still charge No Charge members the program's visit price (Terry, 2026-12-13). A member never sees that another member is No Charge: in their dialog another No Charge player shows the CT or PT rate for the start, and their Booking Saved summary and email give rate and payment only on their own line, other players by name only. A No Charge member sees No Charge on their own line; staff see everything (Terry, 2026-12-14). No Charge applies only to reservations: on any other type the dialog neither defaults to it, offers it nor shows the N/C chip, and summaries say "not paid" as usual (Terry, 2026-12-14).
- **My Bookings and shared emails (Terry, 2026-12-14):** members see My Bookings above the site tabs (Type, When, Court, With Who; instructor first with a person icon, Ball Machine with a ball icon), with the "N of M" line under it. A person can be both staff and a member with one email: sign-in finds staff first and the site runs on the staff role, adding only My Bookings (staff menus; no pencil on drop-in classes). The member menu is the name and Sign Out. I Have to Cancel, Remove Me From Booking and staff taking a name off Record Who Showed Up each write a Charge Reduced audit row (Player Removed).
- **Changing and cancelling:** members change or drag only reservations they made, until the start; the earliest start is the half hour under way. Clicking a chip (or its pencil) opens a menu instead of the booking, for members and staff alike (Terry, 2026-12-14):
	- **Member who made it:** Open Booking, then Cancel Booking.
	- **Member on someone else's reservation with one other player:** Cancel Booking only.
	- **Member on someone else's reservation with two or more other players:** Remove Me From Booking, then Cancel Booking. Removing never counts; a player who already paid must call the desk.
	- **Staff:** Open Booking (Edit This One and Edit This and All That Follow on a series), then Cancel Booking, which cancels that date only. A booking that's over opens straight away, as before.
	- Cancel Booking and Remove Me show a small confirm of their own; the member's says the cancel is logged only when it would count. When another player cancels, the member who made it gets an email.
- **Cancel counts (Terry, 2026-12-14):** they only track members' own online bookings. A cancel adds to `CanceledReservations` when it is less than 24 hours before the start and an hour or more after the reservation was booked online: 1 for the member who made it when they cancel it; when another player cancels it, 0.5 to that player and 0.5 to the member who made it (who took the court time). A reservation staff made never counts, whoever cancels it.
- **Drop-ins:** I Am Coming and I Have to Cancel work until the class starts. A member's own join is recorded with its time (`BookingPlayer.MemberAddedAt`); a spot staff add has none. Drop-in spots are rows in the `BookingPlayers` table, like a reservation's players, under the class's row in `Bookings`. Leaving adds 1 to its own count, `CanceledDropIns`, only when the member joined online, less than 24 hours before the start, and an hour or more after joining. A member may also leave a spot staff added; that never counts (Terry, 2026-12-14). A member who already paid must call the desk to cancel. Spots show "N of M spots filled", or "Group Full" with the icon disabled.
- **Staff alerts:** the toast and chime cover new or changed member reservations for today and tomorrow at both sites, on any staff page. One shared timer runs the court refresh and the alerts together (every minute for the demo, 2 minutes after). A background tab still checks and chimes; its toast and the court refresh wait until the tab is shown. No alert when a drop-in fills or a member cancels.
- **Emails:** the member who booked gets a confirmation on book, change, drag and cancel; other players get none (they see their name on the chip when signed in). Staff are blind-copied at `Rtc:BookingsBcc` in appsettings, blank until the club picks an address.
- **Privacy:** a member's "court already booked" message gives only the court and time, never who holds it; "already booked" warnings name only the member's own other bookings.
- **For the demo (add to RTC-19):** members bringing guests; the BCC address (bookings@rochestertennis.com?); the cancel counts (`CanceledReservations` and `CanceledDropIns` track only members' own online bookings: free 24 hours or more before the start or within an hour of booking or joining, 0.5 each to the canceller and the member who made it when another player cancels, never for anything staff booked or added; what should a high count do, payment or no more online booking, and when does it reset?); the chip menu (Remove Me From Booking with three or more players, Cancel Booking for any player); show "other member" with Tom Aney; is 2 active reservations right; shared family emails.
- **Test members (importer):** Terry Aney (terry.aney@charter.net) and Tom Aney (tom.aney@gmail.com, for showing another member), both No Charge at both sites. Listed in RTC-19 "After the demo".
- **Court suggestion on a move (Terry, 2026-12-14):** when a reservation has to change courts, Suggested picks the free court nearest the one it leaves (from Court 6 with 4 and 5 free: Court 5).
- **Fixed in passing:** Rtc.VerifyMembers still expected the Bookings CSV without Booked By and Booked On; its check now includes them, and every verify check passes.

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
		- 'promotions', I believe in our case is only SIFD: $30/hr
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

	**Reply (Claude, 2026-12-13):** Built and verified as terry.aney@charter.net and as staff; the choices that differ from these notes, and the demo questions, are in "Waiting on you". In short: three statuses instead of four, the active count is live with Max Active Public Bookings on Booking Details, and Display My Name is removed.


## Later from Claude (in this order)

1. Demo Presentation - After everything above is done, we'll once again massage the script / game plan for Tuesdays demo.  Needs to focus on 'freshness' (events, updates, 'this week at' section, etc. - and court reservations) - I only have 1hr before staff has to work again, so need to keep it tight showing 'updated look' - they'll like that, I should show programs, but rest is only a cursory glance and they can explorer when I publish.  I have ideas on 'updates' I want to demo, and I'll discuss those when finished.

	**Notes (Claude, 2026-12-13):** the script is [RTC-19](RTC-19-Club-Presentation-Script.md) (public site, in the freshness order Terry set on 2026-12-12); the admin notes are in [RTC-19a](RTC-19a-Admin-Session-Notes.md), and Terry's admin workflow is still to come. **After the demo:** every demo-only difference (timers, presentation switches, importer sample data) is listed in [RTC-19 "After the demo"](RTC-19-Club-Presentation-Script.md#after-the-demo); Terry decides when each goes. Ask the club for the final member file only after the presentation (RTC-10).

	RTC-19 and RTC-19a still describe Court Floor; they get fixed in Demo Presentation.

	Show member bookings and too many bookings, and 'other member' scenarios with Tom
	- Make note to tell them that NC people are not shown to 'other members' - staff and NC member only can see.

	Shared emails: when two members share an email, sign-in picks the oldest member record. Revisit with the real member file.
		- Feel like we should confirm that members can't have shared email

	For the demo (add to RTC-19): members bringing guests; the BCC address (bookings@rochestertennis.com?); the cancel counts (CanceledReservations and CanceledDropIns track only members' own online bookings: free 24 hours or more before the start or within an hour of booking or joining, 0.5 each to the canceller and the member who made it when another player cancels, never for anything staff booked or added; what should a high count do, payment or no more online booking, and when does it reset?); the chip menu (Remove Me From Booking with three or more players, Cancel Booking for any player); show "other member" with Tom Aney; is 2 active reservations right; shared family emails.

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
