# RTC: future considerations

Started 2026-11-19. Features dropped, or built and hidden, that may be worth bringing back. Each entry says why it's out, what bringing it back takes, and anything kept for it. Nothing here is planned work until Terry moves it to a plan.

## Auto-schedule a class from its schedule (Terry, 2026-12-02)
**Built and approved 2026-12-03.** See RTC-04 "Auto Schedule from a program" and RTC-15 step 17.

## Brochure draft extras
**Deferred 2026-11-19 (Terry).** Brochure drafts ([RTC-12](RTC-12-Brochure-Drafts.md)) publish only when staff click Publish, and only signed-in staff can preview.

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

## PCT groups and their members (Terry, 2026-11-29)
**Not built.** A PCT booking keeps only its Group Name; it has no players (RTC-04), so closing a court over a PCT booking can only name the group, with no one to contact or email.

**Bring back when** PCT is managed as a group: a PCT table (the group's name, its contact, linked members) that PCT bookings and their weekly series point at, so a series is managed per group and a cancellation can reach its members.

## Booking history page (Terry, 2026-11-29)
**Recorded, not shown.** Since RTC-15 step 8 every booking add, change, Paid and delete writes a `ContentHistory` row (`TableName` Booking, the booking's id and site, Before and After as the labels staff read: Time, Courts, Type, the type's field, Players with rate and Paid, Ball Machine, Desk Notes). Terry doesn't want history on the booking page or in its dialog.

**Bring back when** the admin Reports section (RTC-04 "Reports") is built: a booking history report there, Admin only, reading those rows. No Restore: putting back old times or courts would need the conflict check, so staff edit instead.

## Guest merge (Terry, 2026-12-02)
**Built, off by default for presentation.** Admins can expose Merge on guest rows through Presentation > User Merge Support in either site's username menu. The cookie is a display preference, not authorization. The direct route `/admin/club/members/merge/{id}` remains protected for Admin/Bookings staff even when the action is hidden.

**What it does:** combine a duplicate guest such as T Aney with the existing member Terry Aney. Both people must be unmerged; the source must have no memberships and the target at least one. All source booking-player links move to the target, preserving booked names, member/guest snapshots, rates, guest fees, waivers and payments. New merges permanently delete the source Member row (Terry, 2026-12-02), in the same transaction as the link changes and audit records. It refuses when both people appear on the same booking. Contact details are not combined, and there is no undo-merge workflow.

**Deletion and references:** the source contact snapshot and merge destination stay in ContentHistory, and the survivor's history records the merged guest. The deleted person's editor/activity/history URLs no longer open. Earlier merge aliases and PCT member-ID lists are redirected to the survivor, with duplicate group IDs removed. A remaining household-primary reference blocks merging; an active PCT group requires the target to be a member at that site's location. Existing soft-merged records are not purged retroactively; `MergedIntoMemberId` stays for legacy records. Historical booking snapshots and audit records are not purged.

**Enable normally when** duplicate guest entries cause enough staff work to justify it and the club accepts permanent source deletion and the same-booking conflict guard. Code remains in `src\Pages\Admin\Members\Merge.cshtml` and its PageModel. The presentation toggle demonstrates the implemented behavior without making it a normal staff menu item.

## Audit delete functionality (Terry, 2026-12-02)
**Future discussion, not a completed audit.** Review what Delete, Remove, Cancel and Merge actually do before deciding what should be retained, purged or rolled up.

Verified starting examples, not a complete inventory:

| Area | Current behavior |
|---|---|
| Membership dues and PCT groups | Soft delete through `IsDeleted`; existing references and history remain. |
| Bookings | Cancellation records `CancelledAt`; the booking and recorded player charges remain. |
| A person's site membership | Choosing Guest physically removes that Membership row, retaining the person and bookings. Removing a primary's membership requires confirmation when dependents must be detached. |
| Merged guest | New merges physically delete the source Member after moving references; audit snapshots remain. Older soft-merged records are retained pending the broader audit. |
| Brochure draft discard | Deletes the draft database file and associated draft metadata. |

Questions for the later audit:
- Inventory each delete path: soft or physical, restoration support, dependent records/files, and the staff-facing wording. Check foreign keys and references held in JSON, not only database constraints.
- Decide retention periods and purge eligibility for bookings, payments/fee snapshots, old memberships, duplicate contacts and history. Separate operational needs from any club accounting or retention requirements.
- Decide whether an annual or seasonal close needs exports, archives or summary rollups. Identify which detailed records must remain for reporting, corrections and disputes before replacing them with totals.
- Include personal data in historical snapshots, draft copies, backups and exports; deleting a live contact does not erase those copies.
- Define safe purge operation: impact preview, permissions, confirmation, backup/recovery and how reports remain consistent. No new automatic purge or rollup is approved by this note.

## Series gaps: check and fill (Terry, 2026-12-05)
**Terry's idea:** "to let an edit booking on series check dates of program and detect misses and offer a 'fill in gaps' type feature?  But not sure."

**Claude's ideas:**
- A cheap first step: a read-only list of a class's program dates with no booking; staff book them by hand.
- The fuller step: from Edit Booking on a series date, pick which missing dates to book on the series' courts, with Auto Schedule's conflict list.
- A missed date can't be told from a deliberate cancellation (a holiday) once deletes are hard, and a moved class looks like a gap, so staff would choose the dates; never fill automatically.
- A "delete all upcoming classes" action for a class choice, followed by a fresh Auto Schedule run, may cover the same need.

**Bring back when** the club asks (RTC-10 question 18) or staff find missed classes. Related decisions are under discussion in [RTC-17](RTC-17-Booking-Delete-Edit-and-Auto-Schedule.md).
