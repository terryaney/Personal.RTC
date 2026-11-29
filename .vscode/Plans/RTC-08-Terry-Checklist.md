# RTC: what Terry owes

Refreshed 2026-11-29 (eightieth pass). This is the only list of what's waiting on Terry, and its "Start here" is how every session begins. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file (all but "Start here", which it updates) and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](RTC-00-Goals-and-Decisions.md) (goals, decisions, session rules), then the plans the next step names. Memory applies.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Now:** Phase 4, court reservations, following [RTC-15](RTC-15-Bookings-Build.md). Terry reviews each step before the next.
- **Where it stands:** steps 1 to 7 are approved (schema and seed, pattern 40; the prototype round; public Court Availability, pattern 41; staff view and quick-book, pattern 42; the phone Full Schedule; the booking dialog for a Reservation, pattern 43; one shared picker with its menu placement, pattern 14; every booking type in the dialog, pattern 43; the staff Payment Needed callout, pattern 42). Closed over existing bookings is planned as step 8a (RTC-04). Series stay step 9.
- **Next:** step 8, Edit, delete and History ("Next from Claude"). Read RTC-04 "Rules" (edit and delete, quick delete, cancellation) and "As built" sections, RTC-05 patterns 14 (edit history) and 43, and `Pages/Courts/Services/BookingSave.cs`, `BookingDialog.cs`, `_BookingDialog.cshtml` and `Scripts/rtc/booking-dialog.ts` first. Raise in its review whether a past day's booking can be edited.

**Last review's answers were recorded in:** RTC-04 ("As built for Payment Needed", and quick-book's columns never overlapping), RTC-05 pattern 42 ("Payment Needed", "Refresh links"), RTC-15 (step 7 approved; Open Booking and Paid's history row moved into step 8), RTC-00 (where things stand).

## Waiting on you
Nothing right now.

## Next from Claude (in this order)
1. **RTC-15 step 8, Edit, delete and History:** a booking opens as Edit Booking with the trash can and its confirm, quick delete on the Full Schedule, the edit history (pattern 14), and Open Booking under a divider in Payment Needed's menu; setting Paid writes a history row from then on.
2. **Then 8a, Closed over existing bookings,** as RTC-04 "Closed over existing bookings" has it.

## Later (not blocking)
- **Phone Full Schedule:** remember the page of courts per site for the browser tab, instead of resetting to Courts 1–2 on another day or view (a few lines; say if you want it).
- **Member list import:** you provide the club's members as a CSV; Claude writes a one-time import (RTC-15 step 15).
- **What's New items:** you're adding more on the site; say when you're done and `WhatsNewImport` takes them in (RTC-07 log).
- **Split a player's rate** (RTC-04, RTC-10 question 4): a prototype of the manual Split for the club, now that RTC-15 step 5 is approved; say when.
- **Event times** after Phase 4 (RTC-07 log, RTC-01 Events).
- **Final Polish**
	- **Refresh flicker (Terry, 2026-11-27; moved here 2026-11-28):** on a refresh, Home jumps. Claude's guess, not measured: content changes height after the first paint (the Archivo font swapping in and rewrapping the hero heading, the banner's stacked lines collapsing to one, flyers being cut once their images load, the hero photo arriving), and with a restored scroll position the view moves with it. The server can pick the banner's random line for everyone and render the others hidden, so the strip never collapses; the script then only rotates when motion is on (tried once and reverted). First step: measure the shifts in the browser (layout-shift entries), then pick a fix.
		- **The font (Terry, 2026-11-28: why does it swap, can we serve it ourselves or use a standard font?):** Archivo comes from Google Fonts with `display=swap`, so the page paints in the fallback (`system-ui`) and repaints when Archivo arrives. Serving the font file from the site (a `woff2` in `wwwroot`, cached by the browser like any file, preloaded in `_Layout`) removes the trip to Google, but a first visit still waits for the file. Adding `size-adjust` metrics to the fallback, so it takes the same space as Archivo, or `font-display: optional` (keeps the fallback if Archivo isn't ready in time), stops the rewrap. A standard font with no download (Arial, Segoe UI) loses the narrow headings the design uses. Claude's lean: self-host plus fallback metrics, decided after measuring.
	- **Image picker review:** Terry reviews every place an image is picked and may change which folder each opens on (RTC-03 Media plan).
	- **Hero photos:** the importer seeds one photo per site's Hero list (RTC-07 log); Terry picks the rest on each site's Site Details (`/admin/indoor/details`, `/admin/outdoor/details`) and the importer's list is updated to match.
	- Pros' Role and start year are empty today, so no line shows under any name (RTC-10 asks the club for start years).
	- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
	- **Event galleries on the Home page:** maybe a "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21), reusing the photo viewer.
	- Session editor at phone width: stacks into one column for now; Terry reviews all mobile rendering after the first release.
- **Patterns:** review and apply design patterns as needed (RTC-05).
	- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
	- **Public pages** get kat-frontend-design prototypes first (RTC-00); each sets its staff Edit link (pattern 32), uses `Public/_PageHead`, and adds its components to the sheet (pattern 34), and each admin page with a public page sets View Site Page (pattern 39).
	- The club's questions and presentation notes (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it; the presentation comes when you hold it.
