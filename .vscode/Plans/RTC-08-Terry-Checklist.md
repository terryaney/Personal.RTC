# RTC: what Terry owes

Refreshed 2026-11-25 (forty-third pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-05 pattern 30 (the public layout and `rtc.css`, approved) and pattern 14 (picker extras for Phase 4); RTC-04 (names on bookings, the data rows, the booking dialog, Open Times for everyone, quick-book, the Booking Saved dialog, Home's availability rule, mock bookings until Phase 4); RTC-01 (title case, the grey open and booked look, the courts layout, Home hero's "0 available until close"); RTC-00 (names on bookings, where things stand, the v2 prototype); RTC-07 (`Member` fields, `HideNames` dropped, no booking count; decision log); RTC-11 (the visitor season toggle, on hold).

## Waiting on you
Nothing right now.

## Next from Claude (in this order)
1. **Phase 3, step 2: Home:** the hero with its site panels (availability from the mock bookings, RTC-04, listing only open start times), This week at RTC, What's New with the featured lead story, At the Club's carousel and photo strip, all reading the database. The Hero Photos lists start empty; Claude asks before adding photos to them in the dev database. RTC-01's Home order also lists Find a Program (without the visitor season toggle, now on hold) and Two Sites, One Club; Claude asks whether they're in step 2 before building it.
2. **`rtc.css` select padding:** `.form-select { padding: .55rem .75rem }` drops Bootstrap's room for the chevron, so long text runs under it; restore the right padding (`2.25rem`), as the v2 prototype does. With Home.
3. **Error pages (Terry, 2026-11-24):** a clever, sharp 404, 403 and `App_Offline.htm` (shown while publishing). New public designs, so kat-frontend-design prototypes come first (RTC-00); Terry picks one.
4. **Component sheet on the site (Terry, 2026-11-24):** the current public component sheet (the prototype's, built from `rtc.css`), kept up to date as components are built, under `/admin` so only staff see it. Claude proposes its route and when it's built.

## Later (not blocking)
- **Phase 4 starts by asking Terry:** whether bookings use the member list before the club's sign-off (RTC-10 question 3; the approved dialog is built around it); a field for how a player paid (the sheets' CASH or CHARGE); any built-in rate rules for the player rate picker beyond "never PCT". The HTML booking email is its own prototype, done last.
- **Image picker review:** Terry reviews every place an image is picked and may change which folder each opens on (RTC-03 Media plan).
- **Hero pools** start empty; each site's Hero Photos list needs photos before the public home page goes live.
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); the Indoor page takes the Court Time copy inline (dropping `Pages/Indoor/_CourtTime.cshtml`) and each service page (its own Razor page) finds its group by `Code` for its `Body`, prices and photos, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route. The home page starts the banner fade with `Scripts/shared/banner.ts`; Find a Program and the Programs menu read `CurrentSeason` (`Infrastructure/CurrentSeason.cs`).
- **Pros public prototype:** the pro page may split the Bio into its `#` sections for a fresh layout (Teaching Experience on the Pros list cards); at worst it renders the Bio as one block (Terry, 2026-11-24; RTC-07 log).
- **Event galleries on the public site:** maybe a home page "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21; to design with the public pages).
- **Reservations** (Phase 4) add the `Bookings` policy; a `BookingAdmin` role may follow (RTC-11).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- Session editor at phone width: stacks into one column for now; Terry reviews all mobile rendering after the first release.
