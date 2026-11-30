# RTC: what Terry owes

Refreshed 2026-11-30 (eighty-fifth pass). This is the only list of what's waiting on Terry, and its "Start here" is how every session begins. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file (all but "Start here", which it updates) and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](RTC-00-Goals-and-Decisions.md) (goals, decisions, session rules), then the plans the next step names. Memory applies.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Now:** Phase 4, court reservations, following [RTC-15](RTC-15-Bookings-Build.md). Terry reviews each step before the next.
- **Where it stands:** steps 1 to 9 are approved (schema and seed, pattern 40; the prototype round; public Court Availability, pattern 41; staff view and quick-book, pattern 42; the phone Full Schedule; the booking dialog, pattern 43; one shared picker, pattern 14; every booking type, pattern 43; Payment Needed, pattern 42; edit, delete and history with Start Over and Add a Move, pattern 43; Closed over existing bookings, pattern 43; weekly series, pattern 43, 2026-11-30).
- **Next (Terry's order, 2026-11-29):** step 9a, PCT groups (RTC-04 "PCT groups"), once Terry answers its two questions below; then step 10, drag and drop. Read RTC-04 "PCT groups" and "Members and fee split", RTC-05 pattern 43, and an admin page under Indoor (e.g. Site Details) for the admin side first. Event themes run in Terry's own session, not part of Phase 4; they are built and waiting for Terry's review under "Event themes" below. Terry's What's New items are in `WhatsNewImport`; any he adds later go there the same way.

**Last review's answers were recorded in:** RTC-04 "As built for Series" (approved; Until never past the season's last date; two delete choices; Conflicts with Leave or Cancel Original Bookings; Until on Change This and All That Follow; drag and drop's series rule), RTC-15 steps 9 and 10, RTC-05 pattern 43 ("Series"), RTC-00 (where things stand), and RTC-07's log (event flyers read from `Import:FlyersPath`).

## Waiting on you
1. **PCT groups (step 9a): how a group relates to today's Group Name** (answer recorded in RTC-04 "PCT groups").
	- **Today:** a Permanent Court Time booking has a typed Group Name ("PCT" by default, e.g. "PCT Hanson group"), shown publicly.
	- **With groups:** each group has a Name and a Display Name in Bookings switch. Claude's lean: the Group Name box becomes a picker of the site's PCT groups, with "No Group" first. The public label is the group's Name when its switch is on, otherwise "PCT"; "No Group" shows "PCT". The typed name goes away, so a group's name is changed in one place.
	- → Yes
2. **PCT groups (step 9a): one member list or one per site** (answer recorded in RTC-04 "Members and fee split").
	- PCT groups live under Indoor in admin (each site's area can have its own). Their members are picked from the member list.
	- Claude's lean: one member list for the club, since people play at both sites; groups per site. Where the Members page sits stays with step 15.
	- → Would think majority of members are members at both, but they are seperate memberships.  Do we want to just add a flag / field for indoor / outdoor membership type?  Also, I'm thinking 'Family' (indoor/outdoor) and 'Couple' (indoor) kind of have a primary member and associated members point to primary with matching.  So maybe Family (Admin) and Family (Member) and then a dropdown showing Family (Admin) members to tie to?

## Event themes (Terry's own session)
Built from the approved prototype (`.vscode/Prototypes/event-themes.html`; look in RTC-01 Events, "Event themes"). Checked in the preview at 1280 and phone width against the prototype (each theme's event page, the /events tile, a What's New card). Answers go in RTC-01 and RTC-07's log.
- **Try it:** `Rtc.Import` has been run, so the database has the new column. Open `/events/junior-ice-cream-tournament`, `/events/july-4th-family-tennis-extravaganza`, `/events/halloween-tennis-party` and `/events/ladies-night-out` at desktop and phone width. On `/events` the Ladies Night Out tile shows the pink balloon (the other three events have passed, so their tiles show no date ball). On Home, a themed What's New card shows its rule over the date only when it promotes an event as a card (today's Ladies Night Out card is a flyer, so none shows). In admin, Events, open Holiday Cup Tennis: the Theme select sits beside Other Location.
- **Files:**
	- Data: `Data/Models/Event.cs` (`EventTheme`, `Event.Theme`), `Data/RtcDbContext.cs` (stored as text), `tools/Rtc.Import/Tables/EventImport.cs` (seed).
	- Admin: `Pages/Admin/Events/Item.cshtml(.cs)`.
	- Public: `Pages/Events/Services/EventThemeArt.cs` (all the SVG art, ported from the prototype's script), `EventBand.cs`, `EventTile.cs`, `Infrastructure/WhatsNewBuilder.cs` (carry the Theme), `Shared/Public/_EventBand.cshtml`, `_EventTiles.cshtml`, `Shared/_WhatsNewCard.cshtml`, `Pages/Events/Event.cshtml` (mist section class, Halloween fonts), `wwwroot/css/rtc.css` (after the event text's marker rules).
	- Plans: RTC-07 (table, diagram, log), RTC-01.
- **Added on Terry's note (2026-11-30):** a past date's tile (More Events) takes the theme's date flag (Halloween's orange swatch; the others their flag colours). Coming Up and More Events tiles and each album's heading get the theme's rule over the title and a small icon before it; the Earlier This Year and Last Year lists stay plain (Terry, 2026-11-30). The icons (`EventThemeArt.Icon`) are drawn for small size in the band art's flat style: Ice Cream a pink scoop cone with a tennis ball, Fourth of July a red and blue firework with a navy star, Halloween a jack-o'-lantern, Ladies Night Out two clinking glasses.
- **Seeded Themes:** Junior Ice Cream Tournament is IceCream, July 4th Family Tennis Extravaganza FourthOfJuly, Halloween Tennis Party Halloween, Ladies Night Out LadiesNightOut. Every other event is None.
- **My calls to approve:**
	- Ladies Night Out's CSS class is `ladies` (the prototype's `party`), to match the theme's name.
	- Fredoka is dropped, as asked; Archivo everywhere except Halloween's two fonts, loaded only on a Halloween event's page.
	- Halloween's title splits on spaces: the first word orange, the rest brush ("Halloween Tennis Party" gives "Tennis Party" in brush).
	- A themed event's date flag keeps its theme colours on an earlier year's page too (the plain white past flag is only for unthemed events).
	- Tile balls: a themed tile's date ball is the theme's art; a past date's tile keeps its white flag, as before.
	- The Components kit page (`/admin/components`) shows no themed samples; say if you want them.
	- Ladies Night Out's garland is one long inline SVG (20 repeats, as in the prototype), so that page's HTML is larger than the others.
- **Found, not mine:** saving a recurring event from its own page (any change, with or without a Theme) fails with "The First Day field is required" and "The Last Day field is required"; I reproduced it on a clean copy of HEAD. I saved the Theme in testing by posting the two dates with it. Not fixed (outside this task).
- **Test leftovers:** I set and cleared a Theme on Holiday Cup Tennis and flipped Ladies Night Out's What's New item to Thumbnail and back, so their History pages show those saves. The next import clears them.

## Next from Claude (in this order)
1. **Step 9a, PCT groups,** once items 1 and 2 are answered: the table and its members, the admin page under Indoor, and Permanent Court Time picking a group (RTC-04 "PCT groups").
2. **Step 10, drag and drop,** with the series Conflicts choice (RTC-04).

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
