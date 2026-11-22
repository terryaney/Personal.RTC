# RTC: brochure drafts (annual updates)

Started 2026-11-19. The mode and its draft database are approved (Terry, 2026-11-21; RTC-05 pattern 21). Preview of the public site waits for the public pages.

## The problem
Each season, Indoor and Outdoor, the club prepares the year's brochure: new dues, rates, Pro Shop prices, programs, sessions and hours. The paper brochure can take weeks; once it's done, putting it on the website takes hours to a few days (Terry, 2026-11-20). Staff save one admin page at a time. If those saves went live, the public site would show some of last year's prices next to some of this year's until the last page was saved.

## The decision
A per-site **draft**: a copy of the database that staff edit and preview, published to live in one step. Staff know it as **Seasonal Maintenance Mode** (Terry, 2026-11-20): entering the mode opens the draft, and publishing leaves it.

- **One draft per site** (Terry, 2026-11-19). Indoor and Outdoor brochures come out at different times, so an Indoor draft leaves Outdoor fully editable on live, and the other way round. At most one draft per site.
- **The public site stays up**, showing last year's values, until publish. Turning the site off while staff work isn't part of the mode.
- **Entering (Terry, 2026-11-20):** the dashboard's row menu on the Indoor and Outdoor rows gets a divider, then **Seasonal Maintenance Mode**, which asks to confirm first.
- **Checklist (Terry, 2026-11-20; approved 2026-11-21):** as RTC-05 pattern 21 has it. The ticks are `MaintenanceCheck` rows on live, so every PC and every staff member sees the same ticks.
- **Leaving (Terry, 2026-11-21):** the checklist ends with **Leave Maintenance Mode**, always enabled. It opens a dialog with **Cancel**, **Discard** (drops the draft; live is unchanged) and **Apply** (publishes the draft), and Apply is enabled only when every checklist item is ticked. Either way the mode ends and the checklist is cleared. The dashboard's row menu, in the mode, has **Leave Seasonal Maintenance Mode**, which opens the same dialog.
- **Built (2026-11-21):** the mode, the checklist, the save prompt, the leave dialog and the draft database. Saves on the site's checklist pages go to the draft; Discard deletes it and Apply copies it to live. The leave dialog lists what the draft changes ("Membership dues: 1 added, 2 changed"). Not built: preview of the public site (waits for the public pages) and the AI extraction below.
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

Never drafted, always saved to live: `Update`, `EventSeries`, `Event`, `Photo`, `Document`, `Pro`, `PageText`, `SiteException`, `Court`, `ClubSettings`, the booking tables, and files in `media/`.

**Accepted trade-off:** `Site` holds contact details (phone, address) next to brochure values (guest fee). With the whole row in the draft, a contact change made during a draft waits for publish, or Terry makes it in both places.

## How it works for staff
1. **Start:** **Seasonal Maintenance Mode** in the site's dashboard row menu. The site's admin pages then have the Checklist beside View History, which ends with Leave Maintenance Mode (Apply or Discard); Preview joins once the public pages exist.
2. **Edit:** the site's checklist pages (Details, Membership, Court Details, Pro Shop, Programs), their row editors and their History edit the draft. While a draft is open there's no way to reach live's copy of those pages, so nothing needs locking (the planned lock and hash on live were dropped, approved 2026-11-21). Every other admin page, the other site included, edits live as usual.
3. **Preview:** a toggle in the admin bar switches the public site to the draft for that browser. A banner reads "Preview of the 2027 Indoor draft" with a link back to the live site. Only signed-in staff can preview (Terry, 2026-11-19); there is no public preview link.
4. **Apply:** the leave dialog lists what changed per table, e.g. "Price items: 42 changed", "Programs: 3 added", "Court rates: 1 removed". Applying copies the draft's rows for that site into live in one transaction and deletes the draft.
5. **Discard:** deletes the draft. Live is unchanged.

## How it works in code
Code: `Infrastructure/BrochureDrafts.cs` (create, changes, apply, discard), `Pages/Admin/Maintenance/DraftPages.cs` (which requests use a draft), the `AddDbContext` registration in `RtcServiceCollectionExtensions`, and the Enter, Leave and Changes handlers on `Pages/Admin/Maintenance/Index.cshtml.cs`.
- **Creating the draft:** entering the mode runs `VACUUM INTO` for a consistent copy of `rtc.db` next to it, named `rtc.draft.{site}.db` (Terry, 2026-11-21), written under a temporary name and renamed when ready, then sets `Site.MaintenanceStartedAt` on live. At most one per site and no versions kept: Apply and Discard delete it, and the importer deletes both with `rtc.db`. The copy's `MaintenanceCheck` rows are deleted (the ticks live only on live); booking rows will be too, once they exist.
- **Ids:** in the copy, each drafted table's next id (and `ContentHistory`'s) starts 50 above (Terry, 2026-11-21; raise it if Apply is ever refused) the highest id that live or any other open draft has handed out, so a row added in the draft never takes an id live or the other site's draft hands out meanwhile. Apply copies ids as they are, so live's ids skip about 50 in a table the draft added rows to. As a safety net, Apply refuses if a draft row's id belongs to another site's row on live.
- **Choosing the database:** the `RtcDbContext` registration asks `DraftPages.SiteFor` for each request: an admin URL with a site (`/admin/indoor/...`), a page in the folder of one of that site's checklist sections (or that page's History), and that site's draft file existing. Then the request's `RtcDbContext` opens the draft; otherwise live. Page code keeps using `RtcDbContext` unchanged. What a draft request must read from live opens live itself (`RtcDbContext.OpenLive()`): the checklist and its ticks, and the staff texts scanned for value uses (never drafted, and staff keep editing them). The values cache never holds a draft's values.
- **Apply:** live is backed up first with `VACUUM INTO` to `{DataPath}/backups/rtc.{yyyyMMdd-HHmmss}.before-{site}-apply.db` (each Apply first deletes backups over a year old; Terry, 2026-11-21). Then, with the draft attached to live, in one transaction: the site's `Site` row takes the draft's columns except `Id`, `Code` and `MaintenanceStartedAt` (cleared); for every other drafted table, live's rows for the site that the draft no longer has are deleted, then the draft's rows are inserted or updated by id (soft-deleted rows included, so bookings keep pointing at their rates); the draft's own History rows are added to live's, so History and Restore on live show every draft save with who made it and when; and the site's ticks are deleted. The values cache is cleared after.
- **Draft history:** the draft has its own `ContentHistory` (live's at the start, plus draft saves), so History and Restore work while editing the draft.
- **Dashboard:** for a site with a draft, Last Updated has two lines: **Live:** (live's latest save) and **Draft:** (the draft's latest save not already on live, or "No changes yet"; `BrochureDrafts.LastChangeAsync`; Terry, 2026-11-21).
- **Accepted trade-off:** the Usage pane and key locks on a draft page scan live's texts, but the draft's keys. A key renamed in the draft that a live text started using after the mode began breaks that token at Apply; the token then shows nothing on the public page, as for any deleted row.
- **Broken tokens at Apply (Terry, 2026-11-21; built 2026-11-21):** the leave dialog warns, under the draft's changes, when live texts or code use values the draft removes or renames (a site value live has that the draft doesn't), listing each place and token ("renamed to {new name}" when the row's key changed, else "removed"), and Apply is still allowed. **Download Checklist** gives the same list as a Markdown file of tick boxes, `{site}-draft-values-to-correct.md` (`Pages/Admin/Maintenance/BrokenTokens.cs`, the `Changes` and `Checklist` handlers). Terry's test worked as expected (2026-11-22). **To build (Terry, 2026-11-22), with the AI extraction's import report:** the report is also written as `rtc.draft.{site}.md` next to the draft database when problems are found, so it can be viewed on the site and downloaded until Apply or Discard deletes it with the draft.
- **Ids (Terry, 2026-11-21):** a gap of 50, no renumbering at Apply. The other site rarely adds 50 rows to one table in the hours or days a draft is open; if Apply is ever refused for a clash, raise the gap or renumber then.
- **Preview and bookings (with the public pages):** a toggle switches the public site to the draft for that browser, for signed-in staff only. The draft has no bookings: in preview, court availability reads live bookings or shows a note; nothing can be booked from preview.

## AI brochure extraction (planned, Terry 2026-11-21; built after the draft database is approved)
Staff already have the finished brochure PDF. A prompt they paste into their own AI (ChatGPT, Claude, Copilot) with the PDF attached returns the brochure's values in a fixed format the site can read, so the draft is filled in one upload instead of page by page.
- **The prompt:** written by Claude and kept in code, built per site from the draft's current rows, so it names every field and row the site has (dues by label, rates, Pro Shop groups and items, site dates and fees, later programs). It asks for one file back. **Format: JSON (decided below).** CSV is the easiest for staff to open and check, but programs (sessions, timetables) don't fit one table; Markdown tables are readable but loose; JSON is strict and maps to the schema but is hard for staff to read. Claude's lean: JSON, since staff review the values in the site's own dialog, not in the file.
- **Dashboard:** in the mode, the site's row gets an **AI** button (sparkle icon, `admin-i-ai`) beside Checklist, opening a modal with the prompt in a code block with a copy button.
- **Row menu, in the mode:** after Leave Seasonal Maintenance Mode, **AI Prompt to Read Brochure** (sparkle; the same modal) and **Upload AI Extracted Data** (upload icon), which opens the file picker.
- **Review dialog:** after the upload, a concise dialog grouped by checklist section (tabs: Site Details, Membership, Court Details, Pro Shop, later Programs), one row per value the file changes: field, current draft value, new value, each with a tick box, on by default. Values that match the draft aren't listed; values the file names but the site doesn't have are listed as skipped. **Import** writes the ticked values into the draft as normal saves (History rows on the draft, so each can be restored), then the checklist and the leave dialog work as usual.
- **Format (Terry, 2026-11-21):** JSON.
- **Rows the draft doesn't have (Terry, 2026-11-21):** not added. The upload ends with an import report (stored as a Markdown file next to the draft like the values-to-correct report above, Terry 2026-11-22, replacing "shown once, not stored") listing what was applied and what didn't match, with a **Download** Markdown file of the non-matches and Claude's suggestions for each (e.g. "add a due named Junior Summer, $85 per season").

## When the rest is built
Preview after the public pages exist (Phase 3), before cutover (Phase 5).

## Later (RTC-11)
- Scheduled publish ("goes live Sept 1").
- A shareable preview link for people who don't sign in, such as board members.
