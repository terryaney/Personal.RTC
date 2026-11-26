# RTC: what Terry owes

Refreshed 2026-11-25 (forty-seventh pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-05 (pattern 32, the program page; pattern 33, the error pages); RTC-01 (Programs: Registration wording, Also for Adults & Seniors with the current program highlighted and the public price, Membership always shown, schedule tiles, special days, drop-ins' season line, no Call to Register, Claude's approved details; Navbar: the current page's dot and its menus' fainter marks, the staff Edit link; Error pages: only for pages, footer title case); RTC-07 (Membership required; special days); RTC-11 (callout in staff text, not now); RTC-00 (both approved).

## Waiting on you
1. **From your last notes (built; check when convenient):** →
   - **404/403 only for pages:** your question was who fetches. Admin scripts do (a JSON handler answering 404 when a row was deleted in another tab, 409 when a list is stale), and so do browsers asking for a missing image, script or stylesheet; the site's own links don't produce misses, so the 404 page is mostly for typed or old URLs. Now `Pages/Errors/Status.cshtml.cs` shows the 404 or 403 page only to a request that accepts `text/html` (a browser opening a page); everything else gets the bare status with no body, as before the error pages. Checked: a missing `.js` or `.png` and a `fetch` get an empty 404; `/juniors.aspx` in the browser gets the page.
   - **Public price in the Also list:** "$18 / $28 public", the second part small. Labelled "public" rather than "guest" to match the Cost line on the same page ("$18/member, $28/public"); say if you want "guest" in both. Look at `/indoor/programs/live-ball-games` (every adult program but Group Lessons and Drill and Play has one; TGI Thursday reads "Free / $10 public" on Outdoor).
   - Footer reads **Staff Dashboard** and **Staff Sign In**; the program page's crumbs sit close under the navbar's rule (every inner page header that uses `rtc-page-head`).

## Next from Claude (in this order)
1. **Component sheet on the site (Terry, 2026-11-24):** the current public component sheet (the prototype's, built from `rtc.css`), kept up to date as components are built, under `/admin` so only staff see it. Claude proposes its route and when it's built.
2. **Polish pass on Home and Programs, then show the club** (RTC-01, Error pages' "Next").

## Later (not blocking)
- **Phase 4 starts by asking Terry:** whether bookings use the member list before the club's sign-off (RTC-10 question 3; the approved dialog is built around it); a field for how a player paid (the sheets' CASH or CHARGE); any built-in rate rules for the player rate picker beyond "never PCT". The HTML booking email is its own prototype, done last.
- **Image picker review:** Terry reviews every place an image is picked and may change which folder each opens on (RTC-03 Media plan).
- **Hero photos:** the importer seeds one photo per site's Hero list (RTC-07 log); Terry picks the rest on each site's Site Details (`/admin/indoor/details`, `/admin/outdoor/details`) and the importer's list is updated to match.
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); the Indoor page takes the Court Time copy inline (dropping `Pages/Indoor/_CourtTime.cshtml`) and each service page (its own Razor page) finds its group by `Code` for its `Body`, prices and photos, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route. Each sets its staff Edit link (pattern 32).
- **Pros public prototype:** the pro page may split the Bio into its `#` sections for a fresh layout (Teaching Experience on the Pros list cards); at worst it renders the Bio as one block (Terry, 2026-11-24; RTC-07 log).
- **Event galleries on the public site:** maybe a home page "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21; to design with the public pages).
- **Reservations** (Phase 4) add the `Bookings` policy and a row in `StaffPolicies.AreaRoles`; a `BookingAdmin` role may follow (RTC-11).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- Session editor at phone width: stacks into one column for now; Terry reviews all mobile rendering after the first release.
