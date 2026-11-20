# RTC: what Terry owes

Refreshed 2026-11-19 (eighteenth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle").

**Last review's answers were recorded in:** RTC-05 pattern 18 (value chips approved and added to every editor), pattern 19 (usage sections, `Values.Percent`). Everything is committed.

## Waiting on you
1. **Picking one rate time (RTC-05 pattern 18).** `[indoor.rates.prime-time.times](value)` shows all of a rate's times joined ("Mon–Fri 4:00 PM–10:00 PM; Sat 8:00 AM–12:00 PM"); nothing picks out one. Options in chat, 2026-11-19: leave it, a token per day (`.times.sat`), or a token per time by position (`.times.1`). →

## Next from Claude (after your review)
1. The next admin editors on pattern 18 (updates, events, programs), unless you pick another order.

## Later (not blocking)
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Brochure drafts** ([RTC-12](RTC-12-Brochure-Drafts.md)): one working example and a walkthrough once the public pages exist, before cutover.
- **Public pages** get kat-frontend-design prototypes first (RTC-00); the Indoor page takes the Court Time copy inline (dropping `Pages/Indoor/_CourtTime.cshtml`) and the service pages their approved copy from RTC-11, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route.
- `Update.Body`, `Event.Body`, the program text (`Lede`, `Notes`, `Description`) and `Pro.Bio` use the staff text editor as their admin pages are built; each is marked `[Markdown]` and adds its column to the token-use scan.
- Staff help pages, one per admin page, once the admin pages settle (RTC-03).
- Pro Shop and Birthday Parties photos: placed once those pages exist (RTC-07, 2026-11-16).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- A member list for bookings (RTC-04) may start as a fake list behind the picker, with free text for guests.
- Picker extras when a page needs them: search box, groups with headers, multi-select, icons, typed text (RTC-05 pattern 14).
- `/admin/lessons` reuses the price-group layout, one page per service (RTC-03).
