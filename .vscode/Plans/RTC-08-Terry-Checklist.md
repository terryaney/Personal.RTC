# RTC: what Terry owes

Refreshed 2026-11-23 (thirty-fifth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-12 ("Approved"): the AI Brochure Import dialog's steps, Confirm Changes, Apply, the review tabs and Claude's decisions approved, with your question answered there (values with no admin page stay on Not Imported until their page exists); RTC-05 pattern 23 (the file drop box approved); [RTC-13](RTC-13-AI-Import-Review.md), new, the guide any session follows for import ideas, audits and checking an AI's JSON. Your chat tweaks of 2026-11-23 (AI Unsure as the second tab, tabs with only the bottom accent, Apply kept in view but disabled off Changes, **Review AI Processing Notes** last in the row menu, pressed menu items staying light) are in RTC-12, "Review with tabs".

## Waiting on you
Nothing.

## Next from Claude (in this order)
1. **Court Rate Description as staff text** (RTC-07 log 2026-11-22): markdown with value tokens, the Text and Preview editor on the rate page, History text cards, and the use scan.

## Later (not blocking)
- **ChatGPT's Indoor results** (`Downloads\indoor-brochure.json`, ChatGPT free): checked with RTC-13 section 3 whenever you say "read RTC-13".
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
