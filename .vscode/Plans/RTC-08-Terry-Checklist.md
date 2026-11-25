# RTC: what Terry owes

Refreshed 2026-11-24 (forty-first pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** the media build approved (RTC-14; RTC-05 patterns 12 and 24 rewritten, 26 to 29 new, 13 for the staff roles, 14 for picker group headers and the picked-first option, 16 for the script list and the new `Models/` and `Services/` folders, 23 for `fileProblem`, 27 for Upload New's Folder); RTC-03 Media plan; the RTC-07 log's last two rows (`MediaFile` stays undrafted, the filter picker kept, the History card fix confirmed). Staff roles in RTC-03 "Who signs in", RTC-00 and RTC-11.

## Waiting on you
Nothing right now. Phase 3's first prototypes will come here for review.

## Next from Claude (in this order)
1. **Phase 3:** the public layout and `rtc.css` from the Court Lines prototype, then Home, one of the three approved designs (RTC-00, 2026-11-16). Each later page goes to kat-frontend-design for prototypes first. Answer recorded in RTC-02 Phases. The home hero's court availability counts read bookings, which come in Phase 4, so Phase 3 needs mock bookings; Terry has 2–3 photos of a real week's reservation sheets (late one day and the next couple of days). Claude asks for them before shaping the mock data, so it looks like a typical day.

## Later (not blocking)
- **Image picker review:** Terry reviews every place an image is picked and may change which folder each opens on (RTC-03 Media plan).
- **Hero pools** start empty; each site's Hero Photos list needs photos before the public home page goes live.
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); the Indoor page takes the Court Time copy inline (dropping `Pages/Indoor/_CourtTime.cshtml`) and each service page (its own Razor page) finds its group by `Code` for its `Body`, prices and photos, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route. The home page starts the banner fade with `Scripts/shared/banner.ts`; Find a Program and the Programs menu read `CurrentSeason` (`Infrastructure/CurrentSeason.cs`).
- **Pros public prototype:** the pro page may split the Bio into its `#` sections for a fresh layout (Teaching Experience on the Pros list cards); at worst it renders the Bio as one block (Terry, 2026-11-24; RTC-07 log).
- **Event galleries on the public site:** maybe a home page "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21; to design with the public pages).
- **Reservations** (Phase 4) add the `Bookings` policy; a `BookingAdmin` role may follow (RTC-11).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- A member list for bookings (RTC-04) may start as a fake list behind the picker, with free text for guests.
- Picker extras when a page needs them: multi-select, icons, typed text (RTC-05 pattern 14).
- Session editor at phone width: stacks into one column for now; Terry reviews all mobile rendering after the first release.
