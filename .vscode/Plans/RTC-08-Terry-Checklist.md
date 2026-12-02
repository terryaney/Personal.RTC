# RTC: what Terry owes

Refreshed 2026-12-01 (ninety-seventh pass). This is the only list of what's waiting on Terry, and its "Start here" is how every session begins. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file (all but "Start here", which it updates) and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](RTC-00-Goals-and-Decisions.md) (goals, decisions, session rules), then the plans the next step names. Memory applies.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Now:** Phase 4, court reservations, following [RTC-15](RTC-15-Bookings-Build.md). Terry reviews each step before the next.
- **Where it stands:** steps 1 to 12 are approved, and event times, built ahead of the rest, are approved as built (RTC-05 pattern 38, 2026-12-01). The database is disposable for testing (memory).
- **Next:** item 1 of "Next from Claude" below, step 15, Members, in a new session (it's a large step).

**Last review's answers were recorded in:** RTC-01 Events (event times approved as built, Claude's calls kept), RTC-05 pattern 38, RTC-07's log, RTC-15's order and RTC-00 "Where things stand".

## Waiting on you
Nothing right now. Step 15, Members, comes next.

## Next from Claude (in this order)
1. **Step 15, Members:** the Members page in the Club admin area: one member list, each person with an Indoor and an Outdoor membership line; adding a person writes their `Member` row and a `Membership` for each line filled in, while a guest typed in a booking stays a `Member` with no `Membership`; search, the Guests filter, Merge a guest into a member, Last Week's Guests and a one-time import of the club's member list from your CSV (RTC-04 "One member list", "Members page"). Best started in a new session.
2. **Step 13, Rain plan:** Move Inside for the day's outdoor classes and lessons, the Home banner, Move Back Outside (RTC-04 "Rain").
3. **Presentation polish:** the script led by what the old site couldn't do, the prototypes with other options, the odd cases the build guards against, the public site before admin training, and which club questions must be answered to go on (RTC-10 "Polish pass").
4. **Step 16, Booking email:** a prototype first, then the build; sent through the club's Zoho account once Phase 5 sets it up (RTC-04 "Booking email").
5. **Step 14, Admin Reports:** day sheet, Bookings, Fees, Use and Ball Machine, each printable and as CSV; bookings left in closed time count as "Cancelled by closure" (RTC-04 "Reports").
6. **Weekly hours as JSON (your note, 2026-12-01):** store a season's weekly hours on `SiteSeason` like a program's, so History shows and restores them; do it before release.
7. **Phase 5, cutover:** email through the club's Zoho account (an Azure email service the fallback; SPF, DKIM), Hosting Bundle, staging site, the club checks content, swap `/rtc`, keep `/rtc-old` 30 days, the court display shortcut on the desk laptop (RTC-02).

## Later (not blocking)
- **Final polish:**
	- **Refresh flicker:** Home jumps on refresh; measure layout shifts, then likely self-host Archivo with fallback metrics (RTC-08 history, 2026-11-28).
	- **Image picker review:** you check which folder each image picker opens on (RTC-03 Media plan).
	- **Hero photos:** you pick each site's hero photos on Site Details; the importer's list then matches.
	- **Pros' Role and start year:** empty until the club answers (RTC-10).
	- **Preview of a draft** on the public site (RTC-12).
	- **Event galleries on Home:** maybe a "recent activity" carousel (Terry, 2026-11-21).
	- **Phone review:** you review all mobile rendering after the first release (the session editor stacks today).
	- **Patterns:** public page usage cards titled "{Page Title} · {url}" (pattern 19); every public page keeps its Edit link, `_PageHead`, component sheet entry and View Site Page (patterns 32, 34, 39).
- **The club:** the presentation and questions (RTC-10) and the page-by-page review (RTC-09), once the public site is in beta and you've reviewed it.
- **Not planned yet:** RTC-11 lists ideas set aside (packages and punch cards, payment notifications, instructor-led groups, booking history page, and others).
