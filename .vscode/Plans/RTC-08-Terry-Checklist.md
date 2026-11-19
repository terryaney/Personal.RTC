# RTC: what Terry owes

Refreshed 2026-11-19 (sixteenth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle").

**Last review's answers were recorded in:** RTC-05 patterns 14, 18 and 19 (approved; Page Text card titles, usage section on Court Details first, help examples skipped by the scan, no site-less example yet), RTC-05 pattern 14 "Bars" (Outdoor banner). The approved work is committed as one commit; the Outdoor banner isn't committed yet.

## Waiting on you
1. **Outdoor banner (RTC-05 pattern 14, "Bars").** Club Green with navy text and icons; white on that green fails contrast. The `…` menu button turns navy on hover there. If you'd rather keep white text, the green would have to be darker than the club's. →
2. **Multi-line titles, sample (was decision 1; RTC-05 pattern 19).** Indoor › Court Details, bottom card: "Razor Page · _CourtTime.cshtml · Lines 4–7"; open it to see lines 2–9 with 4–7 highlighted. →
3. **Chip on every value field (was decision 4; RTC-05 pattern 18).** Not hard. Each field that is a data value (Ball Machine Fee, a rate's Per Hour, a due's Price…) gets "Used in N Locations" after its label when something uses it, opening the same modal; the note there reads "Changing it changes what these show." instead of the key lock line. Each editor maps its fields to their names. Build it? →
4. **The four leftover decisions (RTC-05 pattern 19).** Explained with examples in chat on 2026-11-19; only the first changes how code is written. (a) site-less names read the URL's site, a public page sets it; (b) a page loads all values once after a save; (c) any save reloads them; (d) no Percent helper until needed. →

## Next from Claude (after your review)
1. The usage section on Membership and Pro Shop.
2. The chip on value fields, if item 3 is yes.
3. Then the next admin editors on pattern 18 (updates, events, programs), unless you pick another order.

## Later (not blocking)
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Brochure drafts** ([RTC-12](RTC-12-Brochure-Drafts.md)): one working example and a walkthrough once the public pages exist, before cutover.
- **Public pages** get kat-frontend-design prototypes first (RTC-00); the Indoor page takes the Court Time copy inline (dropping `Pages/Indoor/_CourtTime.cshtml`) and the service pages their approved copy from RTC-11, through pattern 19's helpers.
- `Update.Body`, `Event.Body`, the program text (`Lede`, `Notes`, `Description`) and `Pro.Bio` use the staff text editor as their admin pages are built; each is marked `[Markdown]` and adds its column to the token-use scan.
- Staff help pages, one per admin page, once the admin pages settle (RTC-03).
- Pro Shop and Birthday Parties photos: placed once those pages exist (RTC-07, 2026-11-16).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- A member list for bookings (RTC-04) may start as a fake list behind the picker, with free text for guests.
- Picker extras when a page needs them: search box, groups with headers, multi-select, icons, typed text (RTC-05 pattern 14).
- `/admin/lessons` reuses the price-group layout, one page per service (RTC-03).
