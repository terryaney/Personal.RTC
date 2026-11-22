# RTC: what Terry owes

Refreshed 2026-11-21 (twenty-third pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-03 (Events approved, with Delete to build; programs per site and prototyped first; dashboard area sections), RTC-07 (log: both event days required, soft delete, draft id gap 50, programs per site), RTC-12 (id gap 50 with no renumbering; AI extraction in JSON, with a one-time import report and a Markdown download of non-matches and suggestions).

## Waiting on you
Nothing. Both small changes from your answers are built: **Last Day** is required on an occurrence ("Enter a date on or after First Day; the same day for a one-day event."), and a draft's ids start 50 above live's.

## Next from Claude
1. **Events Delete** (RTC-03): soft delete on an event and an occurrence (`IsDeleted`, History restores it); deleting an event warns "This also deletes its N occurrences."; a deleted occurrence's What's New promotions are removed too.
2. **Draft leave dialog** (RTC-12): the broken-token warning, with **Download checklist** (Markdown) of each live text and token to correct.
3. **Programs prototype** (`Prototypes/admin-programs.html`, on the real admin CSS; RTC-03): per site, text included; levels, sessions and the timetable grid. Settles whether `ProgramFamily` keeps pairing sites for the public toggle.
4. **AI brochure extraction** (RTC-12): the prompt (JSON), the dashboard and row menu entries, the upload's review dialog, and the one-time import report with its Markdown download.

## Later (not blocking)
- **Media management:** its own planning session, delayed as long as possible (RTC-03 Media). It brings uploads (photos, documents, an event's entry form), folders, and which images the picker lists first.
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); the Indoor page takes the Court Time copy inline (dropping `Pages/Indoor/_CourtTime.cshtml`) and the service pages their approved copy from RTC-11, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route. The home page starts the banner fade with `Scripts/shared/banner.ts`.
- The program text (`Lede`, `Notes`, level descriptions) and `Pro.Bio` use the staff text editor as their admin pages are built, each marked `[Markdown]` and added to the use scan (`DataValues.LoadUsesAsync`). `Update.Body` and `Event.Body` are done.
- Staff help pages, one per admin page, once the admin pages settle (RTC-03).
- **Event galleries:** 10 to 30 photos per occurrence (`Photo.EventOccurrenceId`), uploaded once media management exists; maybe a home page "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21; to design).
- Pro Shop and Birthday Parties photos: placed once those pages exist (RTC-07, 2026-11-16).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- A member list for bookings (RTC-04) may start as a fake list behind the picker, with free text for guests.
- Picker extras when a page needs them: groups with headers, multi-select, icons, typed text (RTC-05 pattern 14).
- `/admin/lessons` reuses the price-group layout, one page per service (RTC-03).
