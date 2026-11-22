# RTC: what Terry owes

Refreshed 2026-11-22 (twenty-seventh pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-03 (Programs stage 2 approved with your follow-ups, Cancel to the area dashboard, the Take Note help confirmed), RTC-05 patterns 14 and 22 (stage 2 approved, `TitleChips`, Cancel), RTC-07 log (2026-11-22: stage 2 approved, apostrophes dropped from slugs, no overlapping sessions, Court Rate Description as staff text), RTC-09 (the moved registration and membership notes, to confirm with the club).

## Waiting on you
1. **Built from your notes, checked in the preview** (RTC-03, RTC-05). Look OK? → Group chip text should vert middle inside chip. Rest are good.
   - The group chip is now "Junior Program" (etc.) right after the program's name in the page bar (`@section TitleChips`); a disabled program's Disabled chip stays above the fields.
   - Weekly Hours: one time per line, **+** after the last time on its line ("No class +" when empty); the cell's block is centred.
   - The URL (and a new level's key) drops apostrophes before slugging: "Kids' Camp" → `kids-camp`.
   - A schedule's Save refuses sessions whose dates overlap one another (the Sessions rule message says so); Done on a session still checks only its own rows, so you can pass through an overlap while fixing dates.
   - Cancel on a section page (Details, Membership, Court Details, Pro Shop, Programs, What's New, Events) goes to its area dashboard.
   - Still unchecked by you: the textarea drag on `/admin/club/whats-new/updates/1` (the preview fix from the last pass).

## Next from Claude (next session, in this order)
1. **Program editor walk-through, one step at a time with Terry** (RTC-03, RTC-05 pattern 22), before more building. Claude asks each step, records the answer, then moves on:
   1. **Views:** should the bar's switch become **Details | Levels | Schedules**, moving Level Descriptions out of Details? (Sessions belong to a schedule, so they'd stay inside a schedule unless sessions become shared.) Do Details and Levels keep one Save, or does each view save itself as schedules do? Claude's lean: Levels as its own view, still saved with Details' Save, since a level's key and Weekly Hours columns depend on it.
   2. **A level added later:** today every level is a Weekly Hours column in every schedule as soon as it's saved, showing "No class" until times are added, and a level with no times is left off that schedule on the public page. Keep that, or ask which schedules get the new column? And a deleted level's times already go with it after a confirm naming the schedules.
   3. **Session order:** drop dragging and keep sessions sorted by their first date (renumbered names untouched)? Claude's lean: yes; drag adds nothing when dates decide the order.
   4. **Overlap:** sessions can't overlap one another, checked on the schedule's Save (built). Should Done also warn, without blocking, when a session overlaps another? Should one Save cover the whole program (Details, levels and every schedule) instead of a Save per schedule?
2. **Mark-done prompt after child edits** (RTC-05 pattern 21; your note on the values-to-correct test): saving a child row (a Pro Shop item, a due, a rate) no longer asks "Mark {Section} Done?" each time. Instead the section remembers that something was saved, and leaving the section (any link out of it) shows the prompt once without stopping the navigation; a section page with its own Save (Pro Shop's group, Programs' Program Details) asks after that Save and clears the remembered flag. To discuss the details, then build.
3. **Court Rate Description as staff text** (RTC-07 log 2026-11-22): markdown with value tokens, the Text and Preview editor on the rate page, History text cards, and the use scan.
4. **AI brochure extraction** (RTC-12): the prompt (JSON, built per site from the draft's rows, programs included), the dashboard's AI button and row menu entries, the upload's review dialog, and the import report and values-to-correct report as `.md` files next to the draft (`rtc.draft.{site}.md`), viewable on the site and downloadable until Apply or Discard.

## Later (not blocking)
- **Media management:** its own planning session, delayed as long as possible (RTC-03 Media). It brings uploads (photos, documents, an event's entry form), folders, and which images the picker lists first.
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); the Indoor page takes the Court Time copy inline (dropping `Pages/Indoor/_CourtTime.cshtml`) and the service pages their approved copy from RTC-11, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route. The home page starts the banner fade with `Scripts/shared/banner.ts`; Find a Program and the Programs menu read `CurrentSeason` (`Infrastructure/CurrentSeason.cs`).
- **Scroll position after a save:** the program editor keeps each view's scroll on the page; after a Save that posts and redirects, it returns to the view's top.
- `Pro.Bio` uses the staff text editor when its admin page is built, marked `[Markdown]` and added to the use scan (`DataValues.LoadUsesAsync`). `Update.Body`, `Event.Body` and the program texts are done.
- Staff help pages, one per admin page, once the admin pages settle (RTC-03).
- **Event galleries:** 10 to 30 photos per occurrence (`Photo.EventOccurrenceId`), uploaded once media management exists; maybe a home page "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21; to design).
- Pro Shop and Birthday Parties photos: placed once those pages exist (RTC-07, 2026-11-16).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- A member list for bookings (RTC-04) may start as a fake list behind the picker, with free text for guests.
- Picker extras when a page needs them: groups with headers, multi-select, icons, typed text (RTC-05 pattern 14).
- `/admin/lessons` reuses the price-group layout, one page per service (RTC-03).
