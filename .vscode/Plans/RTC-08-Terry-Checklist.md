# RTC: what Terry owes

Refreshed 2026-11-26 (fifty-eighth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-05 (pattern 38, Events; pattern 30's section spacing confirmed); RTC-01 (Events: built and approved, with Claude's decisions); RTC-03 (Closing Summary and the event URL field approved); RTC-00 ("Where things stand").

## Waiting on you
1. **Admin footer:** every admin page has a navy footer with **Rochester Tennis Connection** (the public home page) on the left and, where the page has a public page, **View Site Page** on the right, opening in a new tab so a form isn't left. Each page sets its public page (`Pages/Admin/PublicPage.cs`, `ViewData[ PublicPage.ViewDataKey ]`); `_AdminLayout` draws it; `admin.css` keeps it at the window's foot on short pages. Claude's choices of page, to review: a site's dashboard, Site Details, Membership (and a due) and Court Details (and a rate) open the site page; the club dashboard, Home Page and What's New open Home; a program's four steps open its program page and a pro's editor their page, only while enabled; Pros opens `/pros`, Events `/events`; an event, its occurrences and gallery open the event page, or an earlier date's year page; Indoor Pro Shop and its shop groups open `/pro-shop`, Private Lessons `/lessons`, Parties and Birthdays `/parties`; Outdoor Pro Shop, Programs (the list), Page Text, Media, Maintenance, History and the Staff Dashboard have none. Answer recorded in RTC-03 (Admin footer) and RTC-05 (a new pattern 39). →

## Next from Claude (in this order)
1. **Real events (Terry, 2026-11-26):** Terry brings past and upcoming events from the club's Facebook into the database, with the importer's rules updated to seed them, and talks through ideas for events; this replaces asking the club for event photos (RTC-10).

## Later (not blocking)
- **Phase 4 starts by asking Terry:** a field for how a player paid (the sheets' CASH or CHARGE); any built-in rate rules for the player rate picker beyond "never PCT". The HTML booking email is its own prototype, done last. Members are settled (RTC-04, Terry, 2026-11-25): the `Member` table is built and seeded from the prototype's JSON on every import; with no rows the Players picker takes typed names.
- **Image picker review:** Terry reviews every place an image is picked and may change which folder each opens on (RTC-03 Media plan).
- **Hero photos:** the importer seeds one photo per site's Hero list (RTC-07 log); Terry picks the rest on each site's Site Details (`/admin/indoor/details`, `/admin/outdoor/details`) and the importer's list is updated to match.
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); each sets its staff Edit link (pattern 32), uses `Public/_PageHead`, and adds its components to the sheet (pattern 34).
- **Event galleries on the Home page:** maybe a "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21), reusing the photo viewer.
- **Reservations** (Phase 4) add the `Bookings` policy and a row in `StaffPolicies.AreaRoles`; a `BookingAdmin` role may follow (RTC-11).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- Session editor at phone width: stacks into one column for now; Terry reviews all mobile rendering after the first release.
- Pros' Role and start year are empty today, so no line shows under any name (RTC-10 asks the club for start years).
