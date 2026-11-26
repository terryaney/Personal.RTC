# RTC: what Terry owes

Refreshed 2026-11-25 (forty-ninth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-05 (pattern 34, shared public components and the component sheet); RTC-01 (Components: the sheet; Home and Programs: the polish pass approved as built, with the hero's tighter spacing, the 5:2 club photos, the stacked hero from 992px and the wider What's New photo); RTC-07 (price unit "Visit"); RTC-00 (both approved).

## Waiting on you
1. **Show the club Home and Programs** (RTC-01): when you're ready; their answers go on RTC-09 or RTC-10 as the club review says (RTC-00). →
2. **Next public page:** which page Claude prototypes next with kat-frontend-design (one or two styles in the Court Lines theme, RTC-00). Claude suggests the **Indoor and Outdoor site pages** (`/indoor`, `/outdoor`): Home's View Details links and the Facilities menu already point there, and they carry the Court Time copy, hours table and membership dues (RTC-08 Later). →

## Next from Claude (in this order)
1. Prototypes for the page you pick in item 2, then its build after you pick a style; its new components (the Hours table at least) join the component sheet (RTC-05 pattern 34).

## Later (not blocking)
- **Phase 4 starts by asking Terry:** whether bookings use the member list before the club's sign-off (RTC-10 question 3; the approved dialog is built around it); a field for how a player paid (the sheets' CASH or CHARGE); any built-in rate rules for the player rate picker beyond "never PCT". The HTML booking email is its own prototype, done last.
- **Image picker review:** Terry reviews every place an image is picked and may change which folder each opens on (RTC-03 Media plan).
- **Hero photos:** the importer seeds one photo per site's Hero list (RTC-07 log); Terry picks the rest on each site's Site Details (`/admin/indoor/details`, `/admin/outdoor/details`) and the importer's list is updated to match.
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); the Indoor page takes the Court Time copy inline (dropping `Pages/Indoor/_CourtTime.cshtml`) and each service page (its own Razor page) finds its group by `Code` for its `Body`, prices and photos, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route. Each sets its staff Edit link (pattern 32), uses `Public/_PageHead`, and adds its components to the sheet (pattern 34).
- **Pros public prototype:** the pro page may split the Bio into its `#` sections for a fresh layout (Teaching Experience on the Pros list cards); at worst it renders the Bio as one block (Terry, 2026-11-24; RTC-07 log).
- **Event galleries on the public site:** maybe a home page "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21; to design with the public pages).
- **Reservations** (Phase 4) add the `Bookings` policy and a row in `StaffPolicies.AreaRoles`; a `BookingAdmin` role may follow (RTC-11).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- Session editor at phone width: stacks into one column for now; Terry reviews all mobile rendering after the first release.
