# RTC: what Terry owes

Refreshed 2026-11-24 (thirty-ninth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** the media planning session and the prototype's four review rounds (2026-11-24): RTC-03 "Media plan" and its Admin pages rows (Media, Documents, Home Page, Add a Club Photo), RTC-07 schema (`MediaFolder`, `MediaFile`, `Photo` as list entries, image fields as foreign keys, `Document.Bytes` and `IsDeleted`) and its 2026-11-24 log rows, RTC-11 "Staff media folders".

## Waiting on you
1. **Claude's decisions from the plan** (RTC-07 log, 2026-11-24, last row): `MediaFile` isn't a draft table (an upload during Seasonal Maintenance Mode goes to live and is copied into open drafts with the same id; `Photo` stays a draft table); `MediaFile.Sort` orders only an occurrence's gallery; Facility.Indoor is last in the seeded home carousel; the 30-file limit is per drop. Answer recorded in RTC-07 log. →
2. **Shown in the prototype, not asked in the grilling** (to confirm or change): a folder lists newest first with no drag order (order lives in photo lists); a **Not Used** chip on images no field or list shows; Documents are listed by title with no drag order; a new document's URL keeps letters, numbers, `-` and `_` (spaces become `_`, like today's file names); an image's page shows its stored path. From round 3: a document's file section and row-menu item are **Update File** (matching Update Form); the batch dialog's buttons are **Cancel** and **Continue**, and a partly failed batch says "N of M deleted. Please review the K issues:"; new icons go into `_AdminIcons` (your Font Awesome magnifying glass, circle-xmark, circle and circle-check, the upload-into-tray icon replacing `admin-i-upload` everywhere, a bolder chevron for the phone, a picture icon for Gallery). Answer recorded in RTC-03 Media plan. →

3. **Media step 1, schema and import** (RTC-14), for review with its walkthrough: `MediaFolder`, `MediaFile`, `Photo` as list entries, the image fields as `MediaFile` ids, `Document.Bytes` and `IsDeleted`; files in `media/{folder}/`, `media/documents/`; `MediaImport` (was `PhotoImport`) seeds the folders and lists from RTC-03's import map; `MediaLibrary` reads the table, newest upload first, and the existing pickers and the service photo list post ids; `BrochureDrafts` owns `Photo` through its site or group. Claude's choices (RTC-07 log, last row): the two check constraints, `Bytes` as `long`, imported images' "Import" uploader and old-file dates, a thumb for every image, pro headshots captioned with the pro's name, the importer's new order. On approval RTC-05 patterns 12 and 24 are rewritten for the table-backed library (answer recorded in RTC-05 and the RTC-07 log). →

## Next from Claude (in this order)
1. **Media management build** (the prototype approved 2026-11-24 after four review rounds): in [RTC-14](RTC-14-Media-Build.md)'s order, one pattern at a time, each reviewed (RTC-00). Step 1 waits on item 3; step 2 (the upload pipeline and the Media section) is next, including the upload copied into open drafts. Recorded in RTC-05 as each pattern is approved.
2. **Phase 3** once media management is done: the public layout and `rtc.css` from the Court Lines prototype, then Home, one of the three approved designs (RTC-00, 2026-11-16). Each later page goes to kat-frontend-design for prototypes first. Answer recorded in RTC-02 Phases.

## Later (not blocking)
- **Image picker review:** once media is built, Terry reviews every place an image is picked and may change which folder each opens on (RTC-03 Media plan).
- **Hero pools** start empty; each site's Hero Photos list needs photos before the public home page goes live.
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); the Indoor page takes the Court Time copy inline (dropping `Pages/Indoor/_CourtTime.cshtml`) and each service page (its own Razor page) finds its group by `Code` for its `Body`, prices and photos, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route. The home page starts the banner fade with `Scripts/shared/banner.ts`; Find a Program and the Programs menu read `CurrentSeason` (`Infrastructure/CurrentSeason.cs`).
- **Pros public prototype:** the pro page may split the Bio into its `#` sections for a fresh layout (Teaching Experience on the Pros list cards); at worst it renders the Bio as one block (Terry, 2026-11-24; RTC-07 log).
- **Event galleries on the public site:** maybe a home page "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21; to design with the public pages).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- A member list for bookings (RTC-04) may start as a fake list behind the picker, with free text for guests.
- Picker extras when a page needs them: groups with headers, multi-select, icons, typed text (RTC-05 pattern 14).
- Session editor at phone width: stacks into one column for now; Terry reviews all mobile rendering after the first release.
