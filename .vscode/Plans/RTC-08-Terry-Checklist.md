# RTC: what Terry owes

Started 2026-11-16. Everything waiting on Terry, in the order it unblocks work. Tick an item when it's done; Claude reads this file at the start of each session.

## Blocking Phase 1 sign-off (RTC-06 steps 4–5)
- [ ] **Approve the Photo pattern (Batch I, `dff1a36`).** Committed but not reviewed, so it has no RTC-05 entry yet. Decisions to check:
  - SkiaSharp 4.156.1 in `Rtc.Web`, through `Infrastructure/Images/ImageResizer` (Camelot Core has no image code): same format out, upright, no EXIF, 2000px max, 600px thumbs in `media/{yyyy}/thumbs/`.
  - Carousels become `Photo` rows: home → `ShowOnHome`, Indoor page → `SiteId`. The Pro Shop photos and the Birthday Parties image go to the library with no placement, because RTC-07 has nothing that places them.
  - `Facility.*` images fill `Site.PhotoPath`; pro photos fill `Pro.PhotoPath`.
  - Not imported: logos, social icons, COVID notices, ads, old update and event graphics, and the photos of three former pros (Monson, McKay, Kappers).
  - Stored names swap spaces for `-` and lowercase the extension. The hero pool and `TakenOn` start empty.
- [ ] **Answer the club questions** (or get the club's answers; the same list is in [RTC Website Questions for the Club](https://claude.ai/artifact/SvcvTTnUwcfY7vKjaSXwmc), private until shared). Each answer becomes a source fix or an approved value, and clears its flag. Write the answer after the arrow.
  - [ ] 1. **Indoor address:** the old page says "2700 Country Club Road SW"; RTC-04's rain banner example says 2100. Is it 2700? →
  - [ ] 2. **Outdoor address:** "Kutzky Park, 13th Ave. & 2nd St. NW, Rochester MN 55906"; its old map link says 55901. Which ZIP? →
  - [ ] 3. **Indoor fall registration:** "August 10th" (Quickstart, Junior Development, APD, Group Lessons, Drill and Play). Is it August 10, 2026? →
  - [ ] 4. **Outdoor summer registration:** "April 6th" (Quickstart, all three Junior Development rows, APD, Group Lessons, Drill and Play). Was it April 6, 2026? →
  - [ ] 5. **APD Indoor price:** no Cost; the notes say $198 per 9-week session (once a week), $376 (twice a week). Is the listed price $198 per 9-week session? →
  - [ ] 6. **APD Outdoor price:** no Cost; the notes say $275 for 15 classes. Is the listed price $275 for 15 classes? →
  - [ ] 7. **Senior Doubles Indoor price:** "$9.00 +tax/member; $19.00 +tax/public". Is that per visit? →
  - [ ] 8. **Senior Doubles Indoor start:** the session says "Starts Monday 9/15/2024" (a Sunday, two years ago). What date does it start this season? →
  - [ ] 9. **APD Outdoor levels:** the schedule has an "Elite Big Dog" column but no level description. Is it a level, and what's its description? →
  - [ ] 10. **Junior Development Outdoor note:** "No Classes Thursday July 4th, 2023". Remove it, or give this year's date? →
  - [ ] 11. **Instructional League Outdoor note:** "Play begins Monday, June 3rd." (June 3 was a Monday in 2024). Remove it, or give this year's date? →
  - [ ] 12. **TGI Thursday Outdoor note:** "Starts June 6th, 2024". Remove it, or give this year's date? →
  - [ ] 13. **Erich Grabowski's bio:** his Playing Experience is word for word Jeff Butorac's. What's Erich's real playing experience? →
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
