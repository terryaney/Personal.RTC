# RTC: brochure drafts (annual updates)

Started 2026-11-19. Agreed with Terry in discussion; not built yet. It becomes its own pattern, with one working example and a walkthrough, like every other (RTC-00).

## The problem
Each season, Indoor and Outdoor, the club prepares the year's brochure: new dues, rates, Pro Shop prices, programs, sessions and hours. The paper brochure can take weeks; once it's done, putting it on the website takes hours to a few days (Terry, 2026-11-20). Staff save one admin page at a time. If those saves went live, the public site would show some of last year's prices next to some of this year's until the last page was saved.

## The decision
A per-site **draft**: a copy of the database that staff edit and preview, published to live in one step. Staff know it as **Seasonal Maintenance Mode** (Terry, 2026-11-20): entering the mode opens the draft, and publishing leaves it.

- **One draft per site** (Terry, 2026-11-19). Indoor and Outdoor brochures come out at different times, so an Indoor draft leaves Outdoor fully editable on live, and the other way round. At most one draft per site.
- **The public site stays up**, showing last year's values, until publish. Turning the site off while staff work isn't part of the mode.
- **Entering (Terry, 2026-11-20):** the dashboard's row menu on the Indoor and Outdoor rows gets a divider, then **Seasonal Maintenance Mode**, which asks to confirm first.
- **Checklist (Terry, 2026-11-20):** while a site is in the mode, the dashboard shows a **Checklist** button right-aligned in that site's row, and every admin page of that site has one beside View History; both open the side panel (`Prototypes/admin-side-panels.html`): what to update, the current page marked, a pencil button to open each page, and staff tick items as they finish. The items are the site's sections that carry a `Checklist` note in `SiteSections` (Terry: code constants); the ticks are `MaintenanceCheck` rows on live, cleared when the mode is entered or left, so every PC and every staff member sees the same ticks. After a save on an unticked checklist section, a prompt offers to tick it, with a "Don't ask me again" switch kept in a cookie until the site next enters the mode (Terry, 2026-11-20).
- **Leaving (Terry, 2026-11-21):** the checklist ends with **Leave Maintenance Mode**, always enabled. It opens a dialog with **Cancel**, **Discard** (drops the draft; live is unchanged) and **Apply** (publishes the draft), and Apply is enabled only when every checklist item is ticked. Either way the mode ends and the checklist is cleared. The dashboard's row menu, in the mode, has **Leave Seasonal Maintenance Mode**, which opens the same dialog.
- **Built so far (2026-11-20):** the mode as a shell: entering from the dashboard menu, the checklist, the save prompt and the leave dialog. The draft database below isn't built, so saves during the mode go live until it is, and Discard and Apply both only leave the mode.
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
1. **Start:** **Seasonal Maintenance Mode** in the site's dashboard row menu (replacing "Start the 2027 Indoor update"). The site's admin pages then have the Checklist beside View History, which ends with Leave Maintenance Mode (Apply or Discard); Preview joins once the public pages exist.
2. **Edit:** the brochure pages for that site edit the draft. On live they're locked, with a link into the draft. Every other admin page edits live as usual.
3. **Preview:** a toggle in the admin bar switches the public site to the draft for that browser. A banner reads "Preview of the 2027 Indoor draft" with a link back to the live site. Only signed-in staff can preview (Terry, 2026-11-19); there is no public preview link.
4. **Apply:** the leave dialog lists what changed, e.g. "42 prices changed, 3 programs added, 1 rate deleted". Applying copies the draft's rows for that site into live in one transaction and deletes the draft.
5. **Discard:** deletes the draft. Live is unchanged.

## How it works in code
- **Creating the draft:** `VACUUM INTO` writes a consistent copy of `rtc.db` next to it in `Rtc:DataPath`, named `rtc.draft.{site}.db` (`rtc.draft.indoor.db`, `rtc.draft.outdoor.db`; Terry, 2026-11-21). At most one per site and no versions kept: Apply and Discard delete it, and the importer deletes both with `rtc.db`. `Site.MaintenanceStartedAt` isn't copied back on Apply. The booking rows are deleted from the copy. Each table's autoincrement is raised by 1,000,000 in the copy, so rows added in the draft can't take an ID live hands out meanwhile, and publish copies IDs as they are.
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
