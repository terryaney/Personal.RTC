# RTC: future considerations

Started 2026-11-19. Features dropped, or built and hidden, that may be worth bringing back. Each entry says why it's out, what bringing it back takes, and anything kept for it. Nothing here is planned work until Terry moves it to a plan.

# High

## Brochure PDFs are not part of draft mode (Terry, 2026-12-13)
**Note for staff.** A brochure draft ([RTC-12](../AgentGuidelines/RTC-12-Brochure-Drafts.md)) holds which PDF a site links (`Site.BrochureDocumentId`), but documents themselves always edit live. Replacing a document's file on its Media page changes the public PDF at once, before the draft is applied.

**So staff:** upload the new brochure PDF and update it after applying the draft's changes, or whenever they choose; or add it as a new document and pick it in the draft, so it goes live with Apply.

## Reaching PCT group members (Terry, 2026-11-29)
**Partly built.** PCT groups and their members exist (`PctGroup`, `PctGroupMember`, edited in each site's Admin > PCT Groups; RTC-04 "PCT groups"), and PCT bookings point at a group. The Full Schedule's Closing Notifications (`ClosingNotices`) already list each covered PCT booking's group members with phones.

**Left:** closing a court over a PCT booking (Closed's confirm and Booking Saved's "PCT Groups to Tell"), Close Now and the Bookings Outside Open Hours table still name only the group (`BookingClose.Tell`); list each affected group's members with phone or email there too. Email those with an address once live booking email exists. A No Group booking has no one to tell at all.

## Nightly day sheet export (Terry, 2026-11-28)
A PowerShell script Terry schedules daily that saves the previous day's day sheet for each site as an extra backup, beside his existing scheduled export. It keeps the last exported date in its own file, seeded with the go-live date, and exports every day since, so a missed night catches up (two days or more). It needs a way to fetch the sheet without a staff sign-in (for example a key in the script's config).

## Closed block: every affected player with phones (Terry, 2026-12-08)
**Not built.** When a Closed block on the calendar cancels or changes bookings, Booking Saved shows two name-only lists: Emailed, and Call (No Email).

**Bring back when** wanted: one list of every affected player, each with phone (email when there is no phone), and an Emailed flag on those already sent the letter. PCT groups, pros and cancelled classes keep their own lines. The Full Schedule's Closing Notifications (2026-12-13) already list a closure's bookings with phones.

# Medium

## Packages and punch cards per player (Terry, 2026-11-28)
**Not built; RTC-10 question 10.** A rate with a purchase price (the Weekday Play Package, a punch card "for 10 visits") is only picked on a booking today; nothing records who bought it or what's left. The old `Member.HasDaytimePackage` flag, which would only have defaulted that member's rate to the package, was left out of the schema.

**Bring back when** the club wants it tracked: a rate gets a number of uses (or a period, for a monthly package); a member-to-rate table records each purchase with its uses left (or end date), counted down when that rate is picked for them on a booking and back up when it's cancelled; the rate picker defaults to a package the member holds; and a report lists, per package rate, who holds it and what's left.

## Rain plan: moving outdoor classes and lessons inside
**Deferred while the outdoor courts are out of use** (RTC-15 step 13, never built). Outdoor Class / Program and Private Lesson bookings sometimes move to the Indoor Site because of rain; staff need to flag that in seconds and the public need to see it at once. Kept for it: `Booking.MovedInside` with `MovedInsideBy` and `MovedInsideAt`, and `Booking.RainFromBookingId` (set to null when its booking is deleted). Nothing sets them, but every booking query already leaves `MovedInside` bookings out (schedule, Open Times, Payment Needed, ball machines, conflicts, Guest Audit), and the Bookings CSV marks them "Moved inside".

**Bring back when** outdoor classes are running again. The plan:
- **Which bookings:** only Class / Program and Private Lesson. Reservations and PCT are cancelled and rebooked by hand.
- **Rain Plan** on the Outdoor Full Schedule (staff) lists that day's outdoor Class / Program and Private Lesson bookings, all ticked, with an optional "from" time for afternoon storms. **Move Inside** flags the ticked ones (that date only, never the series), then books indoor courts for each. The edit dialog of one such booking has **Move Inside (Rain)** for just that booking.
- **Booking the indoor courts:** the booking dialog opens once per booking, earliest first, titled "Move Inside 1 of 3", prefilled with the type, date, start and length, and the program and instructor (Class / Program) or the instructor and players (Private Lesson). It tries a 1:1 match, the same number of indoor courts each free the whole time, picked by the Suggested logic, with courts taken earlier in the run counted as busy. If that doesn't fit, it ticks as many as it can up to the class's count and warns ("Junior Development uses 4 courts outdoors; only 3 are open indoors 9:00-10:30"); with none free all the time, nothing is ticked. **Save** books and moves on; **Skip** leaves the booking flagged with no indoor booking, for the desk. Each indoor booking stores `RainFromBookingId`; the staff schedule shows "Rain: from Outdoor courts 1-4" on it, and the public sees the class name as usual.
- **Outdoor schedule:** a flagged block is hatched, labelled "Moved inside" with a cloud-rain icon (Terry's `Downloads\cloud-rain-solid-full.svg`), and its courts count as open in Open Times and the hero.
- **Billing:** fee and ball machine figures skip a flagged booking (its indoor booking is billed); use counts its outdoor courts as open; the Bookings CSV lists it as "Moved inside".
- **Home banner:** on automatically while any Class / Program that day is flagged, in the alert style above the hero: "Rain: today's outdoor classes are at the Indoor Site, 2700 Country Club Rd: Junior Development 9:00am, Tiny Tots 10:30am", with the Indoor desk phone; staff can edit the wording; it turns off at the end of the day. Private lessons aren't listed (the pro tells the student).
- **Undo:** **Move Back Outside** on the same screen clears the flags and the banner, and lists the linked indoor bookings, ticked, deleting them on confirm.
- **Audit:** every booking change must write a `BookingAudit` row, and the save safety net (`BookingAuditCheck`) refuses an unaudited booking save in Development. Add two values to `BookingAuditAction`: `MovedInside` and `MovedBack`, labelled "Moved inside" and "Moved back outside" in `BookingAuditReport.Actions`. Flagging a booking writes one `MovedInside` row for the outdoor booking. Its `ChangedDetails` lists the change, for example `Moved Inside: none → "Indoor Courts 1-3, 9:00am-10:30am"`, or "No indoor booking" when staff skip it. The reason is "Rain", and the row uses the flagger's account, so `MovedInsideBy` and `MovedInsideAt` match the row. Each indoor booking the run creates writes its own `Created` row through `BookingSave`, as any new booking does. Move Back Outside writes one `MovedBack` row per outdoor booking, plus a `Deleted` row for each linked indoor booking it deletes. Neither action lowers a charge, because the indoor booking is billed instead, so leave `ReducesCharge` false. Add `"Moved Inside"` to `BookingAudits.FieldOrder` and set it in `Take()` from the outdoor booking's `MovedInside` ("Yes" when flagged), so the change shows up in the comparison and the new actions are chosen from it, not reported as Changed. Add checks to `Rtc.VerifyMembers` for both rows.
- **Checks:** a 3-court class with 3 indoor courts free gets them; a 4-court class with 3 free gets 3 and the warning; two overlapping classes never share an indoor court; a Reservation or PCT has no Move Inside; a moved lesson is billed once, as its indoor booking; the banner is gone the next day untouched.
- **Remove the club demo hack first (2026-12-15):** for the club presentation, a **Rain Plan** item in the staff menu on today's Indoor courts page saves an Outdoor Closed exception for today, 8am-12pm, "All lessons moved to Indoor Site due to rain.", and opens Home; once saved the item reads **End Rain Plan**, which deletes it. Any Home schedule alert line with the word "rain" swaps its calendar icon for a navy chip cycling every 2 seconds through cloud, 1, 2 and 3 drops, cloud, bolt, cloud, bolt, even with reduced motion on. Remove all of it (keep the `rtc-i-cloud-rain` and `rtc-i-cloud-bolt` symbols in `_RtcIcons.cshtml`, whose cloud, rain and bolt colours come from `--rtc-icon-cloud`, `--rtc-icon-rain` and `--rtc-icon-bolt`, defaulting to currentColor): `OnPostRainPlanAsync`, `OnPostEndRainPlanAsync`, `RainPlanQuery`, `RainPlanOn` and `RainPlanDemoReason` in `Pages/Courts/Index.cshtml.cs`, `PublicLayout.RainPlanDemoViewData` and its line in `Pages/Courts/Index.cshtml`, the Rain Plan form in `Pages/Shared/_Layout.cshtml`, the rain branch in `Pages/Shared/_ScheduleAlert.cshtml`, and the "Demo hack: rain alert icon" block in `wwwroot/css/rtc.css`.

## Membership due Move To (RTC-18 decision 29, Terry 2026-12-06)
**Not built.** Deleting a membership due that any membership uses is refused ("...To delete it, first move its members to another membership due, then try again.").

**Bring back when** staff retire a due often enough that moving its members one at a time is real work: a **Move To** action on the due's row menu that moves every membership on it to another due of the same site, then allows the delete.

# Low

## More series repeat patterns (Terry, 2026-12-15)
**Stored, not offered.** Repeat offers only "Every Week on {weekday}" and "First {weekday} of Every Month" (shown only on a first-week date). `BookingSeries` already holds `Frequency` (Weekly, Monthly), `Interval` and `WeekOfMonth`, and `BookingRepeat.Later` and `Say` already build and word these patterns:
- Every 2 (or N) weeks: `Interval`.
- Several days a week (Mon, Wed and Fri): `Weekdays` flags.
- Second, third or fourth {weekday} of the month: `WeekOfMonth` 2-4, from the date (`BookingRepeat.WeekOfMonth`).
- Last {weekday} of the month: `WeekOfMonth` -1. A date in days 22-28 is both the fourth and possibly the last, so the UI must offer both there.
- The same day number each month (the 15th): Monthly with `WeekOfMonth` null; a month without that day (the 31st in April) is skipped.
- End after N times: UI only; the dates are created up front, so `LastDate` covers it.

**Bring back when** staff ask for one. It takes a Repeat option, the matching value in `BookingRepeat.Rule`, and the count and Until check in `booking-dialog.ts`.

## Court display: Court Floor style (Terry, 2026-12-13)
The first built Court display drew each court as a floor (what's on now left of the net, Later and open times right of it, open in optic yellow), with **Outdoor Scroll** for Outdoor's 14 courts (six on screen, a row of three every 30 seconds, a pager). Replaced by the Day Sheet. Bringing it back: restore `Scripts/court-display.ts`, its `rtc.css` block and `CourtDisplay.View.Scroll` from the commit before the Day Sheet; the design is style A in `Prototypes/court-display.html`.

## Payment notifications (Terry, 2026-11-28)
**Not built.** When staff sign in with the Bookings role, the site may ask the browser's permission to show notifications. Then, for a booking with a player not yet paid, it notifies 15 minutes and again 5 minutes before the booking ends, naming the players and the court, so the desk catches them before they leave. The Payment Needed callout above Open Times and the Full Schedule stays the main signal.

**Bring back when** unpaid players slip out unnoticed. It needs the browser's permission, given once. The page sets a timer for each reminder when it loads (and on each 2-minute refresh), so it works while Court Availability is open in any tab or window, in the background too. Leaving the page (closing the tab, or going to another page in it) stops the timers; coming back before a reminder's time sets them again, so it still fires. A reminder whose time passed while the page was closed is missed, unless the page shows those on return (a choice for then). Notifying with no page open would need a service worker and push messages, which is more than this needs (Terry asked, 2026-11-28).

## Changing a program's URL slug
**Not built (Terry, 2026-11-22).** A program's slug (its public page's URL segment, `SiteProgram.Slug`) is set when it's added (filled from its name, and staff can change it then) and never changes after, so links people saved or shared keep working after a rename.

**Bring back when** a renamed program's URL reads wrong enough to matter: let staff edit the slug, keep each old slug the program had (e.g. a `ProgramSlug` history table), and answer a request for an old slug with a permanent redirect (301) to the current one. The same could serve pros' slugs.

## Page Text blocks
**Hidden 2026-11-19 (Terry).** The facility, home and about copy is a refresh of the old site and rarely changes, so it goes in the Razor pages. The Page Text pages, editor, renderer and History text cards stay in the code (RTC-05 pattern 18), but `PageBlocks.All` is empty, so no site shows the Page Text section and its URLs return 404.

**Bring back when** a piece of page copy needs staff editing: add a `Block` to `PageBlocks.All` (page, key, title, where it shows, sites), re-import (one empty row per block per site), and show it on the public page through the renderer. The Page Text section appears for each site that has a block. Only code adds blocks, so only Terry decides what staff can edit.

**Ideas for then:** the list could show each block's public page link (opening in a new tab) above the Shown On description (Terry, 2026-11-19).

**Court Time copy, for the Indoor page** (shown since 2026-11-25 as the site page's Court Time & Fees price list, read from the rates; `Pages/Indoor/_CourtTime.cshtml` is gone): Terry's last edit (2026-11-19) of the old page's four lines, with the prices and times read from the database (token names as in RTC-07):
```
- [indoor.rates.court-time.hourly](value)/hour [indoor.rates.court-time.times](value)\
  [indoor.rates.prime-time.hourly](value)/hour [indoor.rates.prime-time.times](value)
- Non-members pay an additional [indoor.site.guest-fee](value) visit fee per person
- [**FREE**](color:red) ball machine rental with paid court time for members, [indoor.site.ball-machine-fee](value) for public. Easy to use and great for practicing strokes
- Subject to sales tax and may be charged to account
```

## Booking earlier start times today (Terry, 2026-11-28)
**Admin only for now.** The booking dialog lets only Admin book a start already past today (a walk-in recorded afterwards); Bookings staff start from the half hour under way (RTC-04). Terry uses it alone first to see whether desk staff need it.

**Bring back when** desk staff need it: give it to the Bookings role, or add a new role for it (`StaffRole`, `StaffPolicies`, and `CourtsModel.IsAdmin`, which feeds `BookingDialog.CanChange` and `CanRecord`).

## Shared loads for a page and its layout
**Deferred (Terry, 2026-11-25).** A public PageModel runs before `_Layout`, which loads its own data through `PublicLayout.LoadAsync`, so Home reads several small tables twice: `Site`, `ClubSettings` (the current season), `SiteProgram` and `SiteHours`' three tables (`SiteSeason`, `SeasonHours`, `SiteException`). Inside Home, `SiteSeason` is read again by `HomeHero` and `SiteCards`, and `CourtDay.LoadAsync` loads `SiteHours` once more for today. About 15 small queries a page; not worth the change yet.

**Bring back when** public pages feel slow or the repeats grow: the PageModel puts what it loaded (sites, current season, site hours) in `HttpContext.Items` for `PublicLayout.LoadAsync` to reuse, or a request-scoped service loads them once for both; Home's services take the season and hours they now re-read.

## BookingAudit report, if needed (Terry, 2026-11-29; reworked by RTC-18)
**Recorded, not shown.** Since RTC-18 there is no booking history: a delete (with its scope, players, payments and the Reason typed) and a save that lowers a charge each write one `BookingAudit` row (RTC-07), which nothing reads yet. Terry doesn't want history on the booking page or in its dialog.

**Bring back when** the club needs to look deleted bookings up (RTC-10 question 18): an Admin report in Reports reading `BookingAudit`, with `Details` read through `json_extract`. No restore.