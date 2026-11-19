# RTC: brochure drafts (annual updates)

Started 2026-11-19. Agreed with Terry in discussion; not built yet. It becomes its own pattern, with one working example and a walkthrough, like every other (RTC-00).

## The problem
Each season, Indoor and Outdoor, the club prepares the year's brochure: new dues, rates, Pro Shop prices, programs, sessions and hours. Staff save one admin page at a time over days or weeks. If those saves went live, the public site would show some of last year's prices next to some of this year's until the last page was saved.

## The decision
A per-site **draft**: a copy of the database that staff edit and preview, published to live in one step.

- **One draft per site** (Terry, 2026-11-19). Indoor and Outdoor brochures come out at different times, so an Indoor draft leaves Outdoor fully editable on live, and the other way round. At most one draft per site.
- **Not a maintenance mode.** The public site stays up, showing last year's values, until publish. Rejected: turning the site off while staff work, because brochure work takes weeks.
- **No separate approval step.** Whoever can edit can publish. The publish confirmation, a summary of what changed, is the approval.
- **Simple fixes outside a draft** are normal live edits, as today.

## What's in a draft (Terry, 2026-11-19)
The brochure tables for that site:
- `Site` (the whole row)
- `SiteSeason`, `SeasonHours`
- `MembershipDue`
- `CourtRate`
- `PriceGroup`, `PriceItem` (the Pro Shop and the service price groups are Indoor rows)
- `SiteProgram`

Never drafted, always saved to live: `Update`, `EventSeries`, `Event`, `Photo`, `Document`, `Pro`, `PageText`, `SiteException`, `Court`, `ProgramFamily`, the booking tables, and files in `media/`.

**Accepted trade-off:** `Site` holds contact details (phone, address) next to brochure values (guest fee). With the whole row in the draft, a contact change made during a draft waits for publish, or Terry makes it in both places.

## How it works for staff
1. **Start:** the site's admin dashboard has "Start the 2027 Indoor update". A bar across every admin page then says the draft is open, with Preview, Publish and Discard.
2. **Edit:** the brochure pages for that site edit the draft. On live they're locked, with a link into the draft. Every other admin page edits live as usual.
3. **Preview:** a toggle in the admin bar switches the public site to the draft for that browser. A banner reads "Preview of the 2027 Indoor draft" with a link back to the live site. Only signed-in staff can preview (Terry, 2026-11-19); there is no public preview link.
4. **Publish:** a confirmation lists what changed, e.g. "42 prices changed, 3 programs added, 1 rate deleted". Publishing copies the draft's rows for that site into live in one transaction and closes the draft.
5. **Discard:** deletes the draft. Live is unchanged.

## How it works in code
- **Creating the draft:** `VACUUM INTO` writes a consistent copy of `rtc.db` (e.g. `drafts/indoor.db` in `Rtc:DataPath`). The booking rows are deleted from the copy. Each table's autoincrement is raised by 1,000,000 in the copy, so rows added in the draft can't take an ID live hands out meanwhile, and publish copies IDs as they are.
- **Choosing the database:** middleware sees the site in the admin URL (`/admin/indoor/...`), an open draft for that site and a page marked as a brochure page, and points the request's `RtcDbContext` at the draft. The public site uses the draft only when the preview cookie is set and the user is signed in. Page code keeps using `RtcDbContext` as it does today.
- **Locking live:** brochure pages on live refuse saves for a site with an open draft. At the start, a hash of that site's brochure rows is stored; publish recomputes it on live and refuses if anything changed, as a safety net.
- **Publishing:** live is backed up with `VACUUM INTO` first. Then, in one transaction, the draft's brochure rows for the site replace live's (soft-deleted rows included, so bookings keep pointing at their rates), and each changed row gets a `ContentHistory` row on live, so History and Restore still work one row at a time.
- **Preview and bookings:** the draft has no bookings. In preview, court availability reads live bookings or shows a note; nothing can be booked from preview.
- **Draft history:** the draft has its own `ContentHistory` (copied from live at the start, plus draft edits), so History works while editing the draft.

## When it's built
After the public pages exist (Phase 3), so preview has something to show, and before cutover (Phase 5). It doesn't change any work before then: pages keep using `RtcDbContext`, and the database choice is made around them.

## Later (RTC-11)
- Scheduled publish ("goes live Sept 1").
- A shareable preview link for people who don't sign in, such as board members.
