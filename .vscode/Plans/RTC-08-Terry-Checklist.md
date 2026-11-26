# RTC: what Terry owes

Refreshed 2026-11-26 (fifty-fifth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-05 (pattern 37, Our Pros, approved as built with Claude's decisions and Terry's changes: a green strip above the shown pro, Private Lessons below Our Pros); RTC-01 (Our Pros); RTC-00 (approved).

## Waiting on you
1. **Next public page:** which page Claude prototypes next with kat-frontend-design (RTC-00). Claude suggests **Events** (`/events`), the last unbuilt page in the main menu. →

## Next from Claude (in this order)
1. Prototypes for the page you pick in item 1, then its build in the style you pick, its new components joining the component sheet (pattern 34).

## Later (not blocking)
- **Phase 4 starts by asking Terry:** a field for how a player paid (the sheets' CASH or CHARGE); any built-in rate rules for the player rate picker beyond "never PCT". The HTML booking email is its own prototype, done last. Members are settled (RTC-04, Terry, 2026-11-25): the `Member` table is built and seeded from the prototype's JSON on every import; with no rows the Players picker takes typed names.
- **Image picker review:** Terry reviews every place an image is picked and may change which folder each opens on (RTC-03 Media plan).
- **Hero photos:** the importer seeds one photo per site's Hero list (RTC-07 log); Terry picks the rest on each site's Site Details (`/admin/indoor/details`, `/admin/outdoor/details`) and the importer's list is updated to match.
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); each service page (its own Razor page) finds its group by `Code` for its `Body`, prices and photos, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route. Each sets its staff Edit link (pattern 32), uses `Public/_PageHead`, and adds its components to the sheet (pattern 34).
- **Event galleries on the public site:** maybe a home page "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21; to design with the public pages).
- **Reservations** (Phase 4) add the `Bookings` policy and a row in `StaffPolicies.AreaRoles`; a `BookingAdmin` role may follow (RTC-11).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- Session editor at phone width: stacks into one column for now; Terry reviews all mobile rendering after the first release.
- Pros' Role and start year are empty today, so no line shows under any name (RTC-10 asks the club for start years).
