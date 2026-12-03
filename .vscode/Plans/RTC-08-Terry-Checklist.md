# RTC: what Terry owes

Refreshed 2026-12-03 (drop-ins and admin tidy-up approved and filed). This is the only list of what's waiting on Terry, and its "Start here" is how every session begins. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file (all but "Start here", which it updates) and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](RTC-00-Goals-and-Decisions.md) (goals, decisions, session rules), then only the sections the next step's "Read:" hint names. RTC-03, 04, 05 and 07 are each 55 to 140 KB: list headings first (`grep -n "^## "`) and view just those sections. Memory applies.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Now:** Phase 4, court reservations, following [RTC-15](RTC-15-Bookings-Build.md). Terry reviews each step before the next.
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Where it stands:** steps 1 to 12 and event times are approved. Members and Guest Audit, including Presentation controls, pro-led drop-ins and the admin tidy-up (Booking Details, section orders, row click and `…` menus, Guest Audit return links) are approved as built. The database is disposable for testing; mock members and past guest visits remain. The real member CSV import remains deferred.
- **Next:** the Booking email HTML prototype, the CSV-only Bookings report, then auto-scheduling a class from its schedule (RTC-11); "Next from Claude" below has the detail. Presentation polish follows. Rain plan is deferred while outdoor courts are not in use.

## Waiting on you
Nothing. Pro-led drop-ins and the admin tidy-up are approved and filed (RTC-03, RTC-04, RTC-05, RTC-07). The club questions about guest fees and hiding a class (RTC-10 questions 11 and 15) wait for the presentation.

## Next from Claude (in this order)
1. **Booking email prototype:** build an HTML email-reader prototype and add its link to the Admin Presentation menu. Sending through Zoho remains later work after an email provider is configured (RTC-04, RTC-15 step 16). **Read:** RTC-04 "Booking dialog (staff)" (its Booking email bullet) and "Booking types and what the public sees" (its Email bullet), RTC-15 step 16, RTC-05 pattern 47 (Presentation menu), RTC-10 "Club presentation" Prep (Presentation menu).
2. **Bookings CSV:** implement the CSV-only report for Day, Current Week, Last Week, Current Month and Last Month, including ball-machine and fee information. Include bookings left in closed time as "Cancelled by closure" and add temporary importer-owned sample data to demonstrate it (RTC-04 Reports). **Read:** RTC-04 "Reports (Admins)" (the Bookings CSV and "Bookings in closed time" bullets; Guest Audit's CSV is the model), RTC-15 step 14, RTC-05 pattern 47.
3. **Auto-schedule a class from its schedule (Terry, 2026-12-02):** an action on a program that books its Class/Program time on the courts from its weekly hours and session dates, schedules everything it can, then reports conflicts for staff to resolve. Open: whether a conflict blocks the rest, and which courts a class takes. Much of the code is already in the importer (RTC-11). **Read:** RTC-11 "Auto-schedule a class from its schedule" (self-contained), then `DropInDemo` in `tools/Rtc.Import/Tables`.
4. **Weekly hours as JSON:** store a season's weekly hours on `SiteSeason` like a program's, so History shows and restores them; complete before release. **Read:** RTC-07 Tables "Sites and hours", RTC-04 "Site hours, seasons and closures", RTC-05 pattern 46.
5. **Other small items:** address additional small items Terry identifies before Presentation polish.
6. **Presentation polish:** revise the presentation script, show selected prototypes and build safeguards, then cover the public site and admin training. Do not request the final member file until after the presentation (RTC-10).
7. **Phase 5, cutover:** email through the club's Zoho account (Azure email service as fallback; SPF, DKIM), Hosting Bundle, staging site, club content review, swap `/rtc`, keep `/rtc-old` 30 days, and set up the court display shortcut (RTC-02).
8. **Rain plan:** Move Inside for outdoor classes and lessons, the Home banner and Move Back Outside. Deferred while outdoor courts are not in use (RTC-04).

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
