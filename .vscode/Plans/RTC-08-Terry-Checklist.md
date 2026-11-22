# RTC: what Terry owes

Refreshed 2026-11-21 (twenty-fourth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** nothing new; the last pass had nothing waiting on you.

## Waiting on you
1. **Programs prototype** (`.vscode/Prototypes/admin-programs.html`, reworked 2026-11-21 to your editor notes; recorded in RTC-03 and RTC-07). Open it in a browser; the right-hand column says how it works. Settled in chat and recorded: no site switch, ProgramFamily dropped, Schedules, the Programs menu, Current Season, the one-page editor with Details | Schedules, Take Note and session Notes, one timetable per schedule, rows named from their days.
   - The other season's programs in the Programs menu: an expandable section, closed until clicked (Claude's reading of "as expanded"). Right? →
   - Time entry in timetable cells: **A** Start and End, **B** Start and Length, or **C** Typed (the switch above the prototype)? →
   - The button that keeps a level or session on the page until Save: **Done** (Claude's pick, so it isn't mistaken for Save), or another word? →
   - Indoor Instructional Leagues and Outdoor Quickstart now repeat their sessions in their Daytime and Evening schedules. OK, or should a schedule be able to share another's sessions? →
   - Anything else on the list or editor? →
2. **Events Delete** (RTC-03 Events row; RTC-07 log): Delete in the Events list's row menu and in a recurring event's Occurrences grid. Claude's decisions to review (RTC-07 log, 2026-11-21):
   - Deleting an event or an occurrence also removes its What's New promotions, each with its own card in What's New's History; the confirm says so. Restoring the event doesn't bring them back, and History refuses to restore a promotion while its event or occurrence is deleted ("Restore that from Events' View History first."). → OK
   - A recurring event's last occurrence can be deleted; the event then shows "No occurrences yet.", as a new recurring event does. → OK
   - A one-time event's occurrence has no Delete of its own; deleting the event covers it. → OK
3. **Draft leave dialog: values to correct** (RTC-12). In the leave dialog, under the draft's changes, an amber box lists each live text or code use of a value the draft removes or renames ("`indoor.stringing.a.price` renamed to `indoor.stringing.a2.price`", "… removed"), with **Download Checklist**, a Markdown file of tick boxes (`indoor-draft-values-to-correct.md`). Apply stays enabled. Wording and look OK? → How should I test?  Also I said a report 'one time in memory, no db'.  But I guess at time of import and detection of problems, you can generate a .md file matching the draft db's name in the /data folder, then this report could be viewed on site as well as downloaded until draft is approved/discarded.

## Next from Claude
1. **Programs admin** (RTC-03), once the prototype is reviewed: dropping `ProgramFamily` (`SiteProgram` takes `Group` and its own slug), the list and editor as decided, the dashboard's Current Season picker with `ClubSettings`, and Programs joining the Seasonal Maintenance checklist, `Lede`, `Notes` and level descriptions in the staff text editor and use scan.
2. **AI brochure extraction** (RTC-12), after programs, or sooner if you say so: the prompt (JSON), the dashboard and row menu entries, the upload's review dialog, and the one-time import report with its Markdown download.

## Later (not blocking)
- **Media management:** its own planning session, delayed as long as possible (RTC-03 Media). It brings uploads (photos, documents, an event's entry form), folders, and which images the picker lists first.
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); the Indoor page takes the Court Time copy inline (dropping `Pages/Indoor/_CourtTime.cshtml`) and the service pages their approved copy from RTC-11, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route. The home page starts the banner fade with `Scripts/shared/banner.ts`.
- `Pro.Bio` uses the staff text editor when its admin page is built, marked `[Markdown]` and added to the use scan (`DataValues.LoadUsesAsync`). `Update.Body` and `Event.Body` are done.
- Staff help pages, one per admin page, once the admin pages settle (RTC-03).
- **Event galleries:** 10 to 30 photos per occurrence (`Photo.EventOccurrenceId`), uploaded once media management exists; maybe a home page "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21; to design).
- Pro Shop and Birthday Parties photos: placed once those pages exist (RTC-07, 2026-11-16).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- A member list for bookings (RTC-04) may start as a fake list behind the picker, with free text for guests.
- Picker extras when a page needs them: groups with headers, multi-select, icons, typed text (RTC-05 pattern 14).
- `/admin/lessons` reuses the price-group layout, one page per service (RTC-03).
