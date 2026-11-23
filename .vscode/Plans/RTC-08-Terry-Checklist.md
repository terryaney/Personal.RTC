# RTC: what Terry owes

Refreshed 2026-11-23 (thirty-third pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-12 (the prototype's tweaks, "Prototype review"; the prompt became the rules file, so the old prompt item is replaced by item 1), RTC-05 pattern 21 (the mark-done prompt approved; the Checklist chip approved; entering now says "Its Checklist is on the {Site} dashboard.", changed in `Maintenance/Index.cshtml.cs`), RTC-03 (the Current Season callout row approved). Your chat answers of 2026-11-23 (the comment-dots AI icon; the AI's part ends with the JSON; your first test of the Indoor prompt) are in RTC-12.

## Waiting on you
1. **AI Brochure Import dialog, steps built** (RTC-12, "Built" and "The file drop box"; `_BrochureImportModal.cshtml`, `BrochureImport.cs`, `brochure-import.ts`, `_FileDrop.cshtml`, `FileDrop.cs`, `file-drop.ts`, the `Rules` handler; your prototype tweaks applied): the AI button or the row menu's **AI Brochure Import** opens the four steps. Checked in the preview on the Indoor draft: the rules download (`indoor-rules.md`), the picker with search choosing another document, step 3 naming the downloaded files, a `.txt` dropped refused, a `.json` dropped shown as a row with Process Results turned on, and pasted JSON doing the same. Process Results does nothing yet. Try downloading the rules and brochure in your browser, and the prompt's copy button. Look OK? → 
2. **The file drop box as a pattern** (RTC-05 pattern 23 once approved): the partial, its model and script, for the media library to reuse. OK as the pattern? → 
3. **Decisions Claude made to keep moving** (recorded in RTC-12): rows match by name, since most Data Value Keys are blank; levels, program text and descriptions aren't extracted; open hours and Private Lessons prices go to `unmatched` (no admin page edits them yet); a value the brochure doesn't state is null and keeps the draft's; the AI button is on the main dashboard's row only, not the area dashboard. OK? → 

## Next from Claude (in this order)
1. **AI Brochure Import, the rest** (RTC-12; moved ahead of Court Rate Description, Terry 2026-11-23; pieces 1 and 2, the file drop box and the steps, are built), in reviewable pieces:
   3. Reading the results (Confirm Changes as prototyped, with your tweaks: every unmatched row listed plus the `{site}-not-imported.md` download, tick boxes centred on the first line): `BrochureFile` records for the JSON, and a `Read` handler that compares the file (or pasted JSON) with the draft and returns the changes, the AI-unsure marks and the rows that matched nothing. Nothing is kept on the server between Process and Apply: Apply posts the JSON again with the ticked changes.
   4. Applying: the ticked values saved to the draft as normal saves (History rows), and the import report `rtc.draft.{site}.md` next to the draft, viewable and downloadable until Apply or Discard, with the values-to-correct report.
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
