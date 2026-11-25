# RTC: what Terry owes

Refreshed 2026-11-25 (forty-sixth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-05 (pattern 31, Home as the example for a public page reading data; pattern 30's links settled); RTC-01 (links inside a sentence keep their underline; the Court Availability dot, glowing, before every Court Availability link); RTC-11 (shared loads for a page and its layout, deferred); RTC-00 (Home approved). **Since then:** the error pages' style, A (Line Call) with `app-offline-a.htm`, in RTC-01 and RTC-00; their seven details in RTC-01's Error pages.

## Waiting on you
1. **Error pages built in style A** (recorded in RTC-05 as a pattern once approved). Try any missing path, e.g. `/rtc/juniors.aspx` or `/birthday-party-info`, and `/admin` signed in as the dev `desk@example.com` (Bookings only).
   - `Program.cs`: `UseStatusCodePagesWithReExecute( "/error/{0}" )` sends every empty 4xx/5xx response to `Pages/Errors/Status.cshtml` (`/error/{code}`) with the original method; it renders the 404 or 403 and sets that status, and for any other code returns the code with an empty body, as before. A GET or POST that misses lands there (no antiforgery check on that page).
   - `Pages/Errors/Services/PageNotFound.cs`: the guesses, made from the missing path's words: program names and slugs first (current season's site first), then a group word (junior, adult, senior), then a page word (court, lesson, pro, shop, party, event), then the sites (indoor, outdoor, contact, hours, fees…); at most three, hidden when none match. `_PageNotFound.cshtml` has the band and Back in Play.
   - `Pages/Errors/Services/NoAccess.cs` and `_NoAccess.cshtml`: the sign-in's roles and the role the page needs from `StaffPolicies.AreaRoles` (`/admin` → Content only today; booking pages add a row in Phase 4). Staff Dashboard shows only to a sign-in that can open it (Bookings-only lands on Home today), Sign Out to anyone signed in; a visitor who isn't signed in (only by typing `/error/403`) gets Staff Sign In.
   - `rtc.css`: the Error pages section (`rtc-error-*`). `PublicLayout.Info` is now public so the 404 lists the sites as the footer does.
   - `deploy/app_offline.htm`: the shipped copy of `Prototypes/app-offline-a.htm`, outside `src/` so a publish never ships it; `.vscode/dev-notes.md` "Publishing" says how to use it.
   - Side effects to know: a page or handler that returns an empty 404 or 403 (an admin row that's gone, a script's fetch) now gets the public 404/403 page as its body, with the same status. →
2. **Footer "Staff dashboard"** in `_Layout.cshtml` is lowercase, against the Title Case rule; "Staff Dashboard"? → 

## Next from Claude (in this order)
1. **Component sheet on the site (Terry, 2026-11-24):** the current public component sheet (the prototype's, built from `rtc.css`), kept up to date as components are built, under `/admin` so only staff see it. Claude proposes its route and when it's built.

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
