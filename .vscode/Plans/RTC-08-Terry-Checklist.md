# RTC: what Terry owes

Refreshed 2026-11-25 (forty-sixth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-05 (pattern 31, Home as the example for a public page reading data; pattern 30's links settled); RTC-01 (links inside a sentence keep their underline; the Court Availability dot, glowing, before every Court Availability link); RTC-11 (shared loads for a page and its layout, deferred); RTC-00 (Home approved).

## Waiting on you
Nothing right now.

## Next from Claude (in this order)
1. **Error pages (Terry, 2026-11-24):** a clever, sharp 404, 403 and `App_Offline.htm` (shown while publishing). New public designs, so kat-frontend-design prototypes come first (RTC-00); Terry picks one.
2. **Component sheet on the site (Terry, 2026-11-24):** the current public component sheet (the prototype's, built from `rtc.css`), kept up to date as components are built, under `/admin` so only staff see it. Claude proposes its route and when it's built.

## Later (not blocking)
- **Phase 4 starts by asking Terry:** whether bookings use the member list before the club's sign-off (RTC-10 question 3; the approved dialog is built around it); a field for how a player paid (the sheets' CASH or CHARGE); any built-in rate rules for the player rate picker beyond "never PCT". The HTML booking email is its own prototype, done last.
- **Image picker review:** Terry reviews every place an image is picked and may change which folder each opens on (RTC-03 Media plan).
- **Hero photos:** the importer seeds one photo per site's Hero list (RTC-07 log); Terry picks the rest on each site's Site Details (`/admin/indoor/details`, `/admin/outdoor/details`) and the importer's list is updated to match.
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); the Indoor page takes the Court Time copy inline (dropping `Pages/Indoor/_CourtTime.cshtml`) and each service page (its own Razor page) finds its group by `Code` for its `Body`, prices and photos, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route.
- **Pros public prototype:** the pro page may split the Bio into its `#` sections for a fresh layout (Teaching Experience on the Pros list cards); at worst it renders the Bio as one block (Terry, 2026-11-24; RTC-07 log).
- **Event galleries on the public site:** maybe a home page "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21; to design with the public pages).
- **Reservations** (Phase 4) add the `Bookings` policy; a `BookingAdmin` role may follow (RTC-11).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- Session editor at phone width: stacks into one column for now; Terry reviews all mobile rendering after the first release.
