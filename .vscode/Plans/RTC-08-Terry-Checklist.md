# RTC: what Terry owes

Refreshed 2026-11-23 (thirty-sixth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-07 log 2026-11-23 (Court Rate Description as staff text approved, after the save test on Outdoor's Court Time). The database was reimported fresh afterwards, which also removed the Indoor draft and its import files.

## Waiting on you
Nothing.

## Next from Claude (in this order)
1. **Services as built-in Pro Shop groups** (RTC-03 Pro Shop row; RTC-07 log 2026-11-23; RTC-11 approved copy): drop `Service`; `PriceGroup.Code` and `Body`; `Photo.PriceGroupId`; the Services section on Pro Shop with Text/Preview and Photos on built-in groups; importer and AI import rules updated. The public service pages come with the public pages.

## Later (not blocking)
- **Media management:** its own planning session, delayed as long as possible (RTC-03 Media). It brings uploads (photos, documents, an event's entry form), folders, and which images the picker lists first.
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); the Indoor page takes the Court Time copy inline (dropping `Pages/Indoor/_CourtTime.cshtml`) and the service pages their approved copy from RTC-11, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route. The home page starts the banner fade with `Scripts/shared/banner.ts`; Find a Program and the Programs menu read `CurrentSeason` (`Infrastructure/CurrentSeason.cs`).
- Pros' dashboard icon is Font Awesome Free's `circle-user` (solid), added to `_AdminIcons` like the other section icons when the Pros page is built (Terry, 2026-11-23).
- `Pro.Bio` uses the staff text editor when its admin page is built, marked `[Markdown]` and added to the use scan (`DataValues.LoadUsesAsync`). `Update.Body`, `Event.Body` and the program texts are done.
- Staff help pages, one per admin page, once the admin pages settle (RTC-03).
- **Event galleries:** 10 to 30 photos per occurrence (`Photo.EventOccurrenceId`), uploaded once media management exists; maybe a home page "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21; to design).
- The old Pro Shop carousel (3 photos): placed once the public Pro Shop page exists (RTC-07, 2026-11-16 and 2026-11-23).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- A member list for bookings (RTC-04) may start as a fake list behind the picker, with free text for guests.
- Picker extras when a page needs them: groups with headers, multi-select, icons, typed text (RTC-05 pattern 14).
- `/admin/lessons` reuses the price-group layout, one page per service (RTC-03).
- Session editor at phone width: stacks into one column for now; Terry reviews all mobile rendering after the first release.
