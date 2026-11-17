# RTC: what Terry owes

Started 2026-11-16. Everything waiting on Terry, in the order it unblocks work. Tick an item when it's done; Claude reads this file at the start of each session.

## Blocking Phase 1 sign-off (RTC-06 steps 4–5)
- [ ] **Approve the Photo pattern (Batch I, `dff1a36`).** Committed but not reviewed, so it has no RTC-05 entry yet. Decisions to check:
  - SkiaSharp 4.156.1 in `Rtc.Web`, through `Infrastructure/Images/ImageResizer` (Camelot Core has no image code): same format out, upright, no EXIF, 2000px max, 600px thumbs in `media/{yyyy}/thumbs/`.
  - Carousels become `Photo` rows: home → `ShowOnHome`, Indoor page → `SiteId`. The Pro Shop photos and the Birthday Parties image go to the library with no placement, because RTC-07 has nothing that places them.
  - `Facility.*` images fill `Site.PhotoPath`; pro photos fill `Pro.PhotoPath`.
  - Not imported: logos, social icons, COVID notices, ads, old update and event graphics, and the photos of three former pros (Monson, McKay, Kappers).
  - Stored names swap spaces for `-` and lowercase the extension. The hero pool and `TakenOn` start empty.
- [ ] **Share [RTC Website Questions for the Club](https://claude.ai/artifact/SvcvTTnUwcfY7vKjaSXwmc)** from its Share menu (it's private until then), and pass the answers on. It holds 13 questions: the two addresses, the two registration dates, the APD prices, Senior Doubles' price and start date, the "Elite Big Dog" level, three out-of-date notes and Erich Grabowski's playing experience. Each answer becomes a source fix or an approved value, and clears its flag.
- [ ] **Clear two formatting Guesses** (APD, SiteProgram report): Indoor's note keeps its bold but loses underline and italics; Outdoor's red "BUY IN BULK" line loses its colour. Approve the stored text, or say how it should read.
- [ ] **Run the LINQPad checks** in `.vscode/Verify` against the old pages: Events, Indoor, Lessons, Outdoor, Parties, ProShop, Programs, Pros. Indoor and Outdoor gained the address block and home summary in Batch H; Programs and Pros are new.
- [ ] **Sign off the import** once the report has no flags (RTC-06 step 5). The database is then the source of truth, and the workbook and `rtcsettings.json` go read-only.

## Before Phase 2 starts
- [ ] **Pick the first Phase 2 pattern.** RTC-02 orders staff sign-in and the admin forms next; RTC-07 says the `PageText` value-token pattern comes before any public page. Each is a new pattern that needs your approval before it's built.
- [ ] **PageText import.** It waits for the value-token syntax, which the `PageText` pattern settles. The source blocks are the facility bullet lists, membership benefits, home welcome, About page and Pros intro.

## Open items from earlier plans (not urgent)
- [ ] **Revoke the MailChimp API key** that's written into the old repo's `Pages/Index.cshtml.cs`, if the account still exists (RTC-00).
- [ ] **Choose an email provider** (RTC-00, RTC-03): a transactional service or the club mailbox's SMTP, plus SPF and DKIM. Staff can't sign in outside Development until this is chosen.
- [ ] **Confirm the court-level "Closed" booking type** for one court under repair (RTC-04).
- [ ] **Fee-split questions** for after reservations go live (RTC-04, "Members and fee split").
