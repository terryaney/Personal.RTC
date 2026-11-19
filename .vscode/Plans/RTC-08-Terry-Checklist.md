# RTC: what Terry owes

Refreshed 2026-11-19 (seventeenth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle").

**Last review's answers were recorded in:** RTC-05 pattern 14 "Bars" (banner stays blue), pattern 18 (value chips), pattern 19 (multi-line titles, where a site-less name gets its site, loading and cache approved, `Values.Percent` added). Nothing below is committed yet.

## Waiting on you
1. **Value chips, first example (RTC-05 pattern 18).** Indoor › Court Details: Ball Machine Fee shows "Used in 1 Location"; Edit Court Time: Per Hour and When show it too, opening "Where This Value Is Used". Approve and Claude adds them to Site Details, Membership, the due editor and the Pro Shop editors. →
2. **Usage section on Site Details, Membership and Pro Shop (RTC-05 pattern 19, as approved).** Membership lists the Court Time card (it uses the guest fee); Site Details and Pro Shop show the empty line for now. →
3. **`Values.Percent` (RTC-05 pattern 19).** Prepay Discount is a number in the database (10); `Values.Text` gives the token's format ("10%"), and `Values.Percent( "site.prepay-discount" )` now gives 10. →

## Next from Claude (after your review)
1. Commit the value chips, usage sections and `Values.Percent`.
2. Value chips on the remaining editors.
3. Then the next admin editors on pattern 18 (updates, events, programs), unless you pick another order.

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
