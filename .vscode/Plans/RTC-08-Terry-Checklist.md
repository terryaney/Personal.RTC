# RTC: what Terry owes

Refreshed 2026-11-23 (thirty-first pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-05 pattern 14 (the dashboard section icons, the court icon included, approved).

## Waiting on you
1. **Mark-done prompt, built as discussed** (RTC-05 pattern 21; `ChecklistEditsFilter.cs`, `unsaved-guard.ts`, `maintenance.ts`, `_AdminLayout.cshtml`): a section's own form Save asks at once; any other save in the section is remembered (browser-session cookie) and leaving by a link, Sign out or Back asks, after the unsaved-changes dialog. Checked in the preview on a test Outdoor draft, since discarded: a due's save didn't ask, the crumb out asked, X stayed, Not Yet left and cleared the note, Back after a click asked and Mark Done ticked Membership (1/5), Court Details' own Save asked at once, and unsaved changes then the prompt chained, with X turning the guard back on. Your first iteration is built (not checked in the preview): "Mark it complete on the {Site}…" replaces "Tick it on the {Site}…", and Mark Done after a section's own Save returns to the site's dashboard; Mark Done when leaving still goes where your link was going. Look OK? → 
2. **Small iterations, built (not checked in the preview):** the Checklist button's n/m chip is rtc-blue (white with blue text on hover or while open) and centred on the icon (checked by reloading the stylesheet); the dashboard's Current Season note is an info callout row under the Rochester Tennis Connection row, with a new info icon (`admin-i-info`, drawn like the warning icon) and its left edge set to line up with the row's name (3rem, a guess from the CSS). Look OK? → 
3. **Wording spotted in passing:** entering the mode says "Its Checklist is on the dashboard and on each Outdoor Site page.", but the Checklist button is only on the site's dashboard now (2026-11-22). Change it to "Its Checklist is on the Outdoor Site dashboard."? → 

## Next from Claude (in this order)
1. **AI brochure extraction** (RTC-12; moved ahead of Court Rate Description, Terry 2026-11-23): the prompt (JSON, built per site from the draft's rows, programs included), the dashboard's AI button and row menu entries, the upload's review dialog, and the import report and values-to-correct report as `.md` files next to the draft (`rtc.draft.{site}.md`), viewable on the site and downloadable until Apply or Discard.
2. **Court Rate Description as staff text** (RTC-07 log 2026-11-22): markdown with value tokens, the Text and Preview editor on the rate page, History text cards, and the use scan.

## Later (not blocking)
- **Media management:** its own planning session, delayed as long as possible (RTC-03 Media). It brings uploads (photos, documents, an event's entry form), folders, and which images the picker lists first.
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); the Indoor page takes the Court Time copy inline (dropping `Pages/Indoor/_CourtTime.cshtml`) and the service pages their approved copy from RTC-11, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route. The home page starts the banner fade with `Scripts/shared/banner.ts`; Find a Program and the Programs menu read `CurrentSeason` (`Infrastructure/CurrentSeason.cs`).
- Pros' dashboard icon is Font Awesome Free's `circle-user` (solid), added to `_AdminIcons` like the other section icons when the Pros page is built (Terry, 2026-11-23).
- `Pro.Bio` uses the staff text editor when its admin page is built, marked `[Markdown]` and added to the use scan (`DataValues.LoadUsesAsync`). `Update.Body`, `Event.Body` and the program texts are done.
- Staff help pages, one per admin page, once the admin pages settle (RTC-03).
- **Event galleries:** 10 to 30 photos per occurrence (`Photo.EventOccurrenceId`), uploaded once media management exists; maybe a home page "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21; to design).
- Pro Shop and Birthday Parties photos: placed once those pages exist (RTC-07, 2026-11-16).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- A member list for bookings (RTC-04) may start as a fake list behind the picker, with free text for guests.
- Picker extras when a page needs them: groups with headers, multi-select, icons, typed text (RTC-05 pattern 14).
- `/admin/lessons` reuses the price-group layout, one page per service (RTC-03).
- Session editor at phone width: stacks into one column for now; Terry reviews all mobile rendering after the first release.
