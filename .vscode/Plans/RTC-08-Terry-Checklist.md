# RTC: what Terry owes

Refreshed 2026-12-01 (ninety-fifth pass). This is the only list of what's waiting on Terry, and its "Start here" is how every session begins. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file (all but "Start here", which it updates) and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](RTC-00-Goals-and-Decisions.md) (goals, decisions, session rules), then the plans the next step names. Memory applies.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Now:** Phase 4, court reservations, following [RTC-15](RTC-15-Bookings-Build.md). Terry reviews each step before the next.
- **Where it stands:** steps 1 to 12 are approved; step 12, site hours, as Seasons & Hours (RTC-05 pattern 46, 2026-12-01). The database is disposable for testing (memory).
- **Next:** item 1 of "Next from Claude" below, Event times.

**Last review's answers were recorded in:** RTC-05 pattern 46, RTC-04 "Site hours, seasons and closures" (approved; weekly hours stay rows for now), RTC-15 step 12, RTC-07's log and RTC-00 (no en or em dashes).

## Waiting on you
Nothing right now.

## Next from Claude (in this order)
1. **Event times:** a start and end time on each event date, shown in the date flag and the event band (RTC-07 log, RTC-01 Events).
2. **Step 13, Rain plan:** Move Inside for the day's outdoor classes and lessons, the Home banner, Move Back Outside (RTC-04 "Rain").
3. **Step 14, Admin Reports:** day sheet, Bookings, Fees, Use and Ball Machine, each printable and as CSV; bookings left in closed time count as "Cancelled by closure" (RTC-04 "Reports").
4. **Step 15, Members:** the Members page with Indoor and Outdoor memberships, Last Week's Guests, and a one-time import of the club's member list from your CSV (RTC-04 "One member list").
5. **Step 16, Booking email:** a prototype first, then the build (RTC-04).
6. **Weekly hours as JSON (your note, 2026-12-01):** store a season's weekly hours on `SiteSeason` like a program's, so History shows and restores them; do it before release.
7. **Phase 5, cutover:** email provider (SPF, DKIM), Hosting Bundle, staging site, the club checks content, swap `/rtc`, keep `/rtc-old` 30 days, the court display shortcut on the desk laptop (RTC-02).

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
