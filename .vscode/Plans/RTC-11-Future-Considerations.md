# RTC: future considerations

Started 2026-11-19. Features dropped, or built and hidden, that may be worth bringing back. Each entry says why it's out, what bringing it back takes, and anything kept for it. Nothing here is planned work until Terry moves it to a plan.

## Auto-schedule a class from its schedule (Terry, 2026-12-02)
**Built and approved 2026-12-03, reworked as Schedule Session by RTC-18.** See RTC-04 "Schedule Session from a program".

## Brochure draft extras
**Deferred 2026-11-19 (Terry).** Brochure drafts ([RTC-12](../AgentGuidelines/RTC-12-Brochure-Drafts.md)) publish only when staff click Publish, and only signed-in staff can preview.

**Bring back when** the club wants either:
- **Scheduled publish:** a "goes live on" date on the draft, with a background check that publishes it on that date.
- **Shareable preview link:** an unguessable link, e.g. for board members, that shows the draft without signing in and expires.

## Copy a schedule's sessions
**Not built (Terry, 2026-11-22).** Schedules that run the same sessions (Indoor Instructional Leagues, Outdoor Quickstart: Daytime and Evening) each keep their own copy, so sharing them needs no schema change.

**Bring back when** keeping copies in step gets tedious: a **Copy from Another Schedule** action on a schedule's Sessions, replacing its sessions with another schedule's (staged with Undo until Save, like any session change).

**Program times:** a length other than the picker's buttons ("Other", revealing a Duration (minutes) box) if a program needs one (Terry, 2026-11-22).

## Child rows staged until the parent's Save
**Held (Terry, 2026-11-22).** The program editor stages levels and sessions on the page until Save, because they're JSON on the program row: one row, one save. Terry asked whether the same should apply to recurring event occurrences, membership dues, court rates and a price group's items.

**Claude's opinion: no, for those four.** Each is its own table row with its own History card, Restore, Data Value Key, usage warnings and key locks, and most are soft-deleted so bookings and texts keep pointing at them. Staging them would mean one Save writing many rows, a uniqueness or key-in-use error landing on the parent's Save far from the child's field, a History restore that must undo several rows at once, and unsaved child work lost if the page is left. The separate editor with its own Save (RTC-05 pattern 15) fits row tables; staging fits values stored inside the parent's row.

**Bring back when** staff find the round trips slow on one of these lists: start with that list only, keeping each child's History card.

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

## Staff media folders
**Not built (Terry, 2026-11-24).** The media folders are fixed (Indoor, Outdoor, Pros, Pro Shop, Miscellaneous) and changed only by Terry in the database; search by folder, event and caption covers a library of a few hundred images.

**Bring back when** staff need their own grouping: an admin for `MediaFolder` rows (add, rename, delete when empty), listed after the fixed folders. Renaming one moves its files on disk, since disk mirrors the folders.

## Visitor season toggle
**On hold (Terry, 2026-11-25).** The current season (Auto, or the site staff force, RTC-01) alone decides which site the Programs menu, Find a Program and the home hero show first.

**Bring back when** visitors want to switch sites themselves: a toggle on Find a Program to the other site that also flips the Programs menu and the hero, remembered in that browser (a cookie or local storage; no account).

## Booking admin role
**Not built (Terry, 2026-11-24).** Staff roles are a list of Admin, Content and Bookings (RTC-03); Bookings only makes bookings. A `BookingAdmin` entry would add to Bookings, not replace it.

**Bring back when** reservations need a desk role that can do more than book, e.g. change a booking's price: a `BookingAdmin` role between Staff and Admin, added to `StaffRole` with its own policy.

## Booking earlier start times today (Terry, 2026-11-28)
**Admin only for now.** The booking dialog lets only Admin book a start already past today (a walk-in recorded afterwards); Bookings staff start from the half hour under way (RTC-04). Terry uses it alone first to see whether desk staff need it.

**Bring back when** desk staff need it: give it to the Bookings role, or add a new role for it (`StaffRole`, `StaffPolicies`, and `CourtsModel.BooksAnyStart`).

## Shared loads for a page and its layout
**Deferred (Terry, 2026-11-25).** A public PageModel runs before `_Layout`, which loads its own data through `PublicLayout.LoadAsync`, so Home reads several small tables twice: `Site`, `ClubSettings` (the current season), `SiteProgram` and `SiteHours`' three tables (`SiteSeason`, `SeasonHours`, `SiteException`). Inside Home, `SiteSeason` is read again by `HomeHero` and `SiteCards`, and `CourtDay.LoadAsync` loads `SiteHours` once more for today. About 15 small queries a page; not worth the change yet.

**Bring back when** public pages feel slow or the repeats grow: the PageModel puts what it loaded (sites, current season, site hours) in `HttpContext.Items` for `PublicLayout.LoadAsync` to reuse, or a request-scoped service loads them once for both; Home's services take the season and hours they now re-read.

## Callout in staff text
Terry, 2026-11-25 (not now): a markdown way for staff to mark a block as a callout, so it renders with a CSS class the site styles (the green Please Take Note look). Standard markdown's blockquote (`> text`) could render as that callout with no new syntax, listed in the Formatting pane as Callout; a new command (`[text](callout)`) would be inline only.

## Nightly day sheet export (Terry, 2026-11-28)
A PowerShell script Terry schedules daily that saves the previous day's day sheet for each site as an extra backup, beside his existing scheduled export. It keeps the last exported date in its own file, seeded with the go-live date, and exports every day since, so a missed night catches up (two days or more). It needs a way to fetch the sheet without a staff sign-in (for example a key in the script's config).

## Packages and punch cards per player (Terry, 2026-11-28)
**Not built; RTC-10 question 10.** A rate with a purchase price (the Weekday Play Package, a punch card "for 10 visits") is only picked on a booking today; nothing records who bought it or what's left. The old `Member.HasDaytimePackage` flag, which would only have defaulted that member's rate to the package, was left out of the schema.

**Bring back when** the club wants it tracked: a rate gets a number of uses (or a period, for a monthly package); a member-to-rate table records each purchase with its uses left (or end date), counted down when that rate is picked for them on a booking and back up when it's cancelled; the rate picker defaults to a package the member holds; and a report lists, per package rate, who holds it and what's left.

## Payment notifications (Terry, 2026-11-28)
**Not built.** When staff sign in with the Bookings role, the site may ask the browser's permission to show notifications. Then, for a booking with a player not yet paid, it notifies 15 minutes and again 5 minutes before the booking ends, naming the players and the court, so the desk catches them before they leave. The Payment Needed callout above Open Times and the Full Schedule stays the main signal.

**Bring back when** unpaid players slip out unnoticed. It needs the browser's permission, given once. The page sets a timer for each reminder when it loads (and on each 2-minute refresh), so it works while Court Availability is open in any tab or window, in the background too. Leaving the page (closing the tab, or going to another page in it) stops the timers; coming back before a reminder's time sets them again, so it still fires. A reminder whose time passed while the page was closed is missed, unless the page shows those on return (a choice for then). Notifying with no page open would need a service worker and push messages, which is more than this needs (Terry asked, 2026-11-28).

## Instructor-led groups (Terry, 2026-11-28)
**Built in RTC-04 (2026-12-02) and approved 2026-12-03.** Normal programs can opt in to attendance on each Class/Program booking (Record Drop In Names, which also puts the program in the booking picker's Drop In Programs group). A separate Do Not List Class Publicly switch leaves a class out of the public menus and lists: the real per-visit classes record names but stay listed, and John's 4.5 Group (Demo) is hidden. The earlier ideas of a separate Group, Event or named Private Lesson are not needed. An attendee is someone staff actually recorded for that occurrence, not someone inferred from another list. RTC-10 question 11 asks about the guest fee, and question 15 asks whether the club ever wants to hide a class and whether **Instructor Led Drop Ins** should be their own kind of program.

## Reaching PCT group members (Terry, 2026-11-29)
**Not built.** PCT groups and their members exist (`PctGroup`, `PctGroupMember`, edited in each site's Admin > PCT Groups; RTC-04 "PCT groups"), and PCT bookings point at a group. But nothing uses the members yet: closing a court over a PCT booking (Closed's confirm and Booking Saved), Close Now and the Bookings Outside Open Hours table name only the group (`BookingClose.Tell`), and no email goes to its members. A No Group booking has no one to tell at all.

**Bring back when** the desk wants to reach a group without looking it up: list each affected group's members with phone or email under "PCT Groups to Tell" and in the outside-hours table, and email those with an address once live booking email exists.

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
- **Checks:** a 3-court class with 3 indoor courts free gets them; a 4-court class with 3 free gets 3 and the warning; two overlapping classes never share an indoor court; a Reservation or PCT has no Move Inside; a moved lesson is billed once, as its indoor booking; the banner is gone the next day untouched.

## BookingAudit report, if needed (Terry, 2026-11-29; reworked by RTC-18)
**Recorded, not shown.** Since RTC-18 there is no booking history: a delete (with its scope, players, payments and the Reason typed) and a save that lowers a charge each write one `BookingAudit` row (RTC-07), which nothing reads yet. Terry doesn't want history on the booking page or in its dialog.

**Bring back when** the club needs to look deleted bookings up (RTC-10 question 18): an Admin report in Reports reading `BookingAudit`, with `Details` read through `json_extract`. No restore.

## Guest merge (Terry, 2026-12-02)
**Built, off by default for presentation.** Admins can expose Merge on guest rows through Presentation > User Merge Support in either site's username menu. The cookie is a display preference, not authorization. The direct route `/admin/club/members/merge/{id}` remains protected for Admin/Bookings staff even when the action is hidden.

**What it does:** combine a duplicate guest such as T Aney with the existing member Terry Aney. Both people must be unmerged; the source must have no memberships and the target at least one. All source booking-player links move to the target, preserving booked names, member/guest snapshots, rates, guest fees, waivers and payments. New merges permanently delete the source Member row (Terry, 2026-12-02), in the same transaction as the link changes and audit records. It refuses when both people appear on the same booking. Contact details are not combined, and there is no undo-merge workflow.

**Deletion and references (RTC-18):** there is no history, so nothing of the source remains but its moved references; the survivor keeps the earlier `CreatedAt` of the two. The deleted person's editor and activity URLs no longer open. Earlier merge aliases and `PctGroupMember` rows move to the survivor, dropping a group it is already in. A remaining household-primary reference blocks merging; an active PCT group requires the target to be a member at that site's location. Existing soft-merged records are not purged retroactively; `MergedIntoMemberId` stays for legacy records. Historical booking snapshots and audit records are not purged.

**Enable normally when** duplicate guest entries cause enough staff work to justify it and the club accepts permanent source deletion and the same-booking conflict guard. Code remains in `src\Pages\Admin\Members\Merge.cshtml` and its PageModel. The presentation toggle demonstrates the implemented behavior without making it a normal staff menu item.

## Membership due Move To (RTC-18 decision 29, Terry 2026-12-06)
**Not built.** Deleting a membership due that any membership uses is refused ("...To delete it, first move its members to another membership due, then try again.").

**Bring back when** staff retire a due often enough that moving its members one at a time is real work: a **Move To** action on the due's row menu that moves every membership on it to another due of the same site, then allows the delete.

## Closed block: every affected player with phones (Terry, 2026-12-08)
**Not built.** When a Closed block on the calendar cancels or changes bookings, Booking Saved shows two name-only lists: Emailed, and Call (No Email).

**Bring back when** wanted: one list of every affected player, each with phone (email when there is no phone), and an Emailed flag on those already sent the letter. PCT groups, pros and cancelled classes keep their own lines. The Full Schedule's Closing Notifications (2026-12-13) already list a closure's bookings with phones.

## Warn on program edits after classes are booked (Terry, 2026-12-08)
**Not built.** Saving a program's weekly hours, schedules, sessions or levels changes no bookings and shows no warning; Schedule Session refuses to run while the class has future bookings.

**Bring back when** Terry says yes: on save, with future class bookings, a notice with the count and first date: "N classes are already booked from <date>. Delete them from today forward, then use Schedule Session to book the new times."

## Superseded by RTC-18 (2026-12-05)
- **Audit delete functionality** (Terry, 2026-12-02): RTC-18 decided every delete path. Bookings, most content rows, images and documents hard delete; only `SiteProgram`, `PctGroup`, `Event` and `CourtRate` keep a hidden `IsDeleted`; a booking delete leaves only a `BookingAudit` row. Retention, purges and seasonal rollups remain open if the club ever needs them.
- **Series gaps: check and fill** (Terry, 2026-12-05): dropped. A series has no gap logic; to redo the rest of a session, staff delete from a date forward and run Schedule Session again, or book by hand.

## Instagram or Facebook feeds
- Start with the club's own photo lists. Later options, researched against current docs then: the Instagram Graph API (a Business or Creator account linked to a Facebook Page, token refreshed about every 60 days) or an embed widget, behind a cached server-side fetch.
