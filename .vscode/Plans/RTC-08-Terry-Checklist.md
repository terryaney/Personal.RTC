# RTC: what Terry owes

Refreshed 2026-11-24 (thirty-eighth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-07 log 2026-11-24 (Pros approved, with Claude's decisions and Terry's changes: one Bio, `#` sections, the fact fields, Korni's Resides), RTC-03 Pros row, RTC-05 patterns 18 (section headings) and 25 (URL slug), RTC-09 Pros rows, RTC-00 "Where things stand".

## Waiting on you
Nothing.

## Next from Claude (in this order)
1. **Media management: planning session** (Terry, 2026-11-24; RTC-03 Media): the last Phase 2 piece, planned and grilled before anything is built. Start from Terry's ideas in RTC-03 Media (fixed folders, maybe staff folders, uploads on folder and event pages carrying the event, the picker searching by folder or event, no tags) and settle: the folder list and which imported files go where, the picker's order, upload limits and resizing (`ImageResizer`, the file drop box, RTC-05 pattern 23), documents (replacing a PDF keeps its `/documents` URL), photo captions and placements (home carousel, hero pool, site page, event galleries, service photos), and the phone-first **Add a club photo**. Produces a plan (RTC-03 Media, RTC-07 schema) and a prototype if Terry wants one. Answer recorded in RTC-03 Media and RTC-07.
2. **Phase 3** once media management is done: the public layout and `rtc.css` from the Court Lines prototype, then Home, one of the three approved designs (RTC-00, 2026-11-16). Each later page goes to kat-frontend-design for prototypes first. Answer recorded in RTC-02 Phases.

## Later (not blocking)
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); the Indoor page takes the Court Time copy inline (dropping `Pages/Indoor/_CourtTime.cshtml`) and each service page (its own Razor page) finds its group by `Code` for its `Body`, prices and photos, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route. The home page starts the banner fade with `Scripts/shared/banner.ts`; Find a Program and the Programs menu read `CurrentSeason` (`Infrastructure/CurrentSeason.cs`).
- **Pros public prototype:** the pro page may split the Bio into its `#` sections for a fresh layout (Teaching Experience on the Pros list cards); at worst it renders the Bio as one block (Terry, 2026-11-24; RTC-07 log)., once the admin pages settle (RTC-03).
- **Event galleries:** 10 to 30 photos per occurrence (`Photo.EventOccurrenceId`), uploaded once media management exists; maybe a home page "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21; to design).
- The old Pro Shop carousel (3 photos): placed once the public Pro Shop page exists (RTC-07, 2026-11-16 and 2026-11-23).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- A member list for bookings (RTC-04) may start as a fake list behind the picker, with free text for guests.
- Picker extras when a page needs them: groups with headers, multi-select, icons, typed text (RTC-05 pattern 14).
- Session editor at phone width: stacks into one column for now; Terry reviews all mobile rendering after the first release.
