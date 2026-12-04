# RTC: what Terry owes

Refreshed 2026-12-03. Record review notes after the arrows. RTC-00 describes how approved decisions are filed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](RTC-00-Goals-and-Decisions.md) (goals, decisions, session rules), then only the sections the next step's "Read:" hint names. RTC-03, 04, 05 and 07 are each 55 to 140 KB: list headings first (`grep -n "^## "`) and view just those sections. Memory applies.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Now:** Phase 4, court reservations, following [RTC-15](RTC-15-Bookings-Build.md). Terry reviews each step before the next.
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Where it stands:** steps 1 to 12, event times, Reports and Members (steps 14 and 15), pro-led drop-ins and the admin tidy-up are approved. Terry approved the Booking Email prototype (step 16) and the booking dialog, closures and private lesson changes on 2026-12-03. Live email remains pending provider setup. The database is disposable for testing. Mock members and past guest visits remain, and the real member CSV import is deferred.
- **Next:** auto-schedule a class from its schedule. Read RTC-11 "Auto-schedule a class from its schedule", then `DropInDemo` in `tools/Rtc.Import/Tables`.

## Waiting on you

No items awaiting review.

## Next from Claude (in this order)
1. **Auto-schedule a class from its schedule (Terry, 2026-12-02):** an action on a program that books its Class/Program time on the courts from its weekly hours and session dates, schedules everything it can, then reports conflicts for staff to resolve. Open: whether a conflict blocks the rest, and which courts a class takes. Much of the code is already in the importer (RTC-11). **Read:** RTC-11 "Auto-schedule a class from its schedule" (self-contained), then `DropInDemo` in `tools/Rtc.Import/Tables`.
2. **Weekly hours as JSON:** store a season's weekly hours on `SiteSeason` like a program's, so History shows and restores them; complete before release. **Read:** RTC-07 Tables "Sites and hours", RTC-04 "Site hours, seasons and closures", RTC-05 pattern 46.
3. **Other small items:** address additional small items Terry identifies before Presentation polish.
4. **Presentation polish:** revise the presentation script, show selected prototypes and build safeguards, then cover the public site and admin training. Do not request the final member file until after the presentation (RTC-10).
5. **Phase 5, cutover:** email through the club's Zoho account (Azure email service as fallback; SPF, DKIM), Hosting Bundle, staging site, club content review, swap `/rtc`, keep `/rtc-old` 30 days, and set up the court display shortcut (RTC-02).
6. **Rain plan:** Move Inside for outdoor classes and lessons, the Home banner and Move Back Outside. Deferred while outdoor courts are not in use (RTC-04).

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
- **Not planned yet:** RTC-11 lists ideas set aside (packages and punch cards, payment notifications, booking history page, and others). RTC-10 also asks whether the club wants a racket stringing tracker and which additional reports the desk would use.
