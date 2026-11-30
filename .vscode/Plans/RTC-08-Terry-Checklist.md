# RTC: what Terry owes

Refreshed 2026-11-29 (eighty-first pass). This is the only list of what's waiting on Terry, and its "Start here" is how every session begins. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file (all but "Start here", which it updates) and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](RTC-00-Goals-and-Decisions.md) (goals, decisions, session rules), then the plans the next step names. Memory applies.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Now:** Phase 4, court reservations, following [RTC-15](RTC-15-Bookings-Build.md). Terry reviews each step before the next.
- **Where it stands:** steps 1 to 8 are approved (schema and seed, pattern 40; the prototype round; public Court Availability, pattern 41; staff view and quick-book, pattern 42; the phone Full Schedule; the booking dialog, pattern 43; one shared picker, pattern 14; every booking type, pattern 43; Payment Needed, pattern 42; edit, delete and history with Start Over and Add a Move, pattern 43).
- **Next (Terry's order, 2026-11-29):** two quick jobs first: take in Terry's new What's New items with `WhatsNewImport`, and put his updated pro info into the importer (both wait on item 1). Then step 8a, Closed over existing bookings (read RTC-04 "Closed over existing bookings" and `BookingSave.cs` first), step 9, Series, then step 9a, PCT groups (RTC-04 "PCT groups").

**Last review's answers were recorded in:** RTC-04 ("As built for Edit and delete", Suggested, the court rows with Start Over and Add a Move, the dialog's date, the week strip and Today chip, the phone Full Schedule always starting on Courts 1–2, "PCT groups", member management per site area), RTC-05 pattern 34 (filled on hover means white text), 41 (swipe and tooltips) and 43 ("Edit, delete and history", "Court rows", the dialog on any staff day), RTC-15 (step 8 approved; step 9a, PCT groups), RTC-00 (where things stand).

## Waiting on you
1. **What's New and the pros: hand-off** (answer recorded in RTC-07's log).
	- **What's New:** are you done adding items on the site, so `WhatsNewImport` can take them in now?
	- **Pros:** where's the updated pro info (a file path, or paste it here)? The importer will seed it on every import.
	- → 
2. **Split a player's rate: keep it or drop it** (answer recorded in RTC-04 "Members and fee split" and RTC-10 question 4).
	- **What it is:** a booking that crosses a rate change, say 3:30–5pm with Prime-Time from 4pm. Today a player gets one rate for the whole booking. **Split** would let staff give that player two rates with a time where the second starts (Court Time 3:30–4, Prime-Time 4–5), and the Fees report would do the arithmetic.
	- **Versus Custom (the override):** Custom is one hourly price staff type in. It covers the same case only if staff work out the blended price themselves.
	- **Claude's lean:** drop Split. One rate per player plus Custom is enough for version 1, and RTC-10 question 4 stays for the club to ask for it if they need it.
	- → 

## Next from Claude (in this order)
1. **What's New import and the pros' info** in the importer, once item 1 is answered.
2. **Step 8a, Closed over existing bookings,** as RTC-04 "Closed over existing bookings" has it.
3. **Step 9, Series.**
4. **Step 9a, PCT groups:** the table and its members, the admin page under Indoor, and Permanent Court Time picking a group (RTC-04 "PCT groups", with its two questions asked when it's built).

## Later (not blocking)
- **Event times** after Phase 4 (RTC-07 log, RTC-01 Events).
- **Member list import:** you provide the club's members as a CSV; Claude writes a one-time import (RTC-15 step 15).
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
