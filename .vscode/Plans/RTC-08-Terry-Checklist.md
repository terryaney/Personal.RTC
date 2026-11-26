# RTC: what Terry owes

Refreshed 2026-11-26 (fifty-sixth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-00 ("Where things stand": Events is next, Terry, 2026-11-26); RTC-01 (Events: fun and photo focused; the pick, B without the wall plus Last Year albums, no summer or Outdoor wording).

## Waiting on you
1. **Events, your mix:** picked (RTC-01 Events). `Prototypes/events-pages.html` opens on **B, Picked**: Coming Up, then Earlier This Year as photo tiles with site tags and a past date's Closing Summary; Last Year as Scrapbook's albums with the summary; the event page with the date flag in the details, This Year's Photos and Previous Years; an earlier year's page (the bar's Year switch, or a Previous Years box). Earlier years, photos and summaries are made up for the prototype (the bar's Earlier Years: Sample / None). Approve it to start the build, or note changes. Answer recorded in RTC-01 (Events). → Approved for the build (Terry, 2026-11-26).
2. **A page per event:** kept, now with a page per earlier year (`/events/{slug}/{year}`). Both need `Event.Slug` (pattern 25: the admin field, unique, and the importer seeding it from the title). Answer recorded in RTC-07 (log). → Approved with the prototype: build `Event.Slug` and the per-year pages (Terry, 2026-11-26).
3. **Section spacing is site-wide:** `.rtc-section` padding, top and bottom, is the old clamp less 35% (`clamp(1.625rem, 3.25vw, 2.925rem)`: 26px on phones, about 42px at 1280px) in `rtc.css`, so every public page changes. Check it on your next F5. Answer recorded in RTC-05 (pattern 30). →
4. **Event photos:** no occurrence has a Thumbnail or gallery photo today, and the live site has none either, so the page shows only drawn courts until staff upload some. Claude suggests adding "photos from past events" to the club's questions. Answer recorded in RTC-10. →
5. **Claude's decisions, to review with the pick:** recorded in RTC-01 (Events) once approved. →
   - Stand-ins are the live site's club photos (`rochestertennis.com/rtc/img/`), spread so every state shows: galleries on City Championships, July 4th and Ice Cream, a Thumbnail alone on Adult Doubles, nothing on HS Team Challenge.
   - A date still to come has only its Thumbnail; its tile falls back to last year's photos.
   - Once a date has passed and has a Closing Summary, the event page shows the summary in place of the event's text. A Last Year album shows when it has photos or a summary.
   - An earlier year's page is found by its year (`/events/{slug}/2025`); two dates of one event in the same year would need the first date in the path instead.
   - The event page's title is smaller than a pro's name (up to 3.25rem, 112% wide) so "Championships" fits its column without breaking.
   - The photo shown for an event is its Thumbnail, else its gallery's first photo, else last year's first, else the drawn court (green surround, as outdoor is coded).
   - Years are calendar years: Earlier This Year lists this year's past dates (latest first); Last Year only last year's occurrences that have photos (latest first, hidden with none). Older years show only on an event's page. An album of two to four photos stretches the small ones so no cell is empty.
   - Page copy in Razor: the lede ("Tournaments, family days and club events at both sites…"), Coming Up's empty line ("Nothing is scheduled right now. New events go up here as soon as their dates are set."), "No photos yet.", "Photos go up after the event."
   - "In 9 days" (optic yellow) within 30 days of the start, "Tomorrow", "On now"; Enter By turns to "Entries closed {date}" after the deadline. Where shows the site and its address on the event page.
   - The Home "recent activity" carousel from event galleries (RTC-08 Later) stays a later idea; the Events page is where galleries show first.

## Next from Claude (in this order)
1. Build Events in your mix (item 1) once you approve the updated prototype, as patterns 36 and 37 were built: a PageModel, builders under `Pages/Events/Services/`, shared partials for the new components, each on the component sheet (pattern 34), page copy in Razor and data from the database; with `EventOccurrence.ClosingSummary` and its Text and Preview in the occurrence editor (RTC-07 log, RTC-03); then the review gate.
2. **Admin footer** (RTC-03 Admin rules, Terry 2026-11-26): the navy footer with Rochester Tennis Connection on the left and View Site Page on the right where an admin page has a public page; its own change after Events, unless you want it first.

## Later (not blocking)
- **Phase 4 starts by asking Terry:** a field for how a player paid (the sheets' CASH or CHARGE); any built-in rate rules for the player rate picker beyond "never PCT". The HTML booking email is its own prototype, done last. Members are settled (RTC-04, Terry, 2026-11-25): the `Member` table is built and seeded from the prototype's JSON on every import; with no rows the Players picker takes typed names.
- **Image picker review:** Terry reviews every place an image is picked and may change which folder each opens on (RTC-03 Media plan).
- **Hero photos:** the importer seeds one photo per site's Hero list (RTC-07 log); Terry picks the rest on each site's Site Details (`/admin/indoor/details`, `/admin/outdoor/details`) and the importer's list is updated to match.
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); each service page (its own Razor page) finds its group by `Code` for its `Body`, prices and photos, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route. Each sets its staff Edit link (pattern 32), uses `Public/_PageHead`, and adds its components to the sheet (pattern 34).
- **Event galleries on the Home page:** maybe a "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21); the Events page shows galleries first (item 4).
- **Reservations** (Phase 4) add the `Bookings` policy and a row in `StaffPolicies.AreaRoles`; a `BookingAdmin` role may follow (RTC-11).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- Session editor at phone width: stacks into one column for now; Terry reviews all mobile rendering after the first release.
- Pros' Role and start year are empty today, so no line shows under any name (RTC-10 asks the club for start years).
