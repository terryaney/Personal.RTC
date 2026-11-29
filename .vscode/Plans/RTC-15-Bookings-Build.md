# RTC: court bookings build (Phase 4)

Written 2026-11-28, when Terry started Phase 4. The decisions live elsewhere and win over this file: [RTC-04](RTC-04-Court-Reservations.md) (every rule and screen), [RTC-07](RTC-07-Schema.md) (the booking tables and their log rows) and the approved design, `Prototypes/prototype-3-court-lines-v2.html` (staff view, quick-book, the booking dialog, Booking Saved). Where v2 and the original `prototype-3-court-lines.html` cover the same thing, v2 wins; the original only fills in what v2 lacks (Terry, 2026-11-28). This file is the build order, reworked with Terry's answers (2026-11-28).

## Ground rules
- RTC-00 "How the code gets built": one pattern per step, each with its walkthrough in RTC-08, and Terry reviews each step before the next (RTC-00's rule; no once-at-the-end review was asked for). Each approved pattern goes into RTC-05.
- Event times (RTC-07 log) are built after this phase (Terry, 2026-11-28).
- Work on `main`; no commits until Terry asks. Stop the preview server before ending a turn.

## What exists today
- `Pages/Courts/Services/CourtDay.cs` (`LoadAsync`, `Capacity`) reading `MockBookings.cs`; Home's hero calls only these two (RTC-04 "Mock bookings").
- `Infrastructure/SiteHours.cs` works out a day from `SiteSeason`, `SeasonHours` and `SiteException`; there's no admin page for seasons or exceptions yet (the importer fills them).
- `Court`, `CourtRate` (with `Kind`: Standard, Prime, Pct, NoCharge, Custom, Promotion) and their Court Details admin.
- `StaffRole.Bookings` exists; `StaffPolicies.AreaRoles` has only `/admin`.

## Build order
1. **Schema and seed** (approved 2026-11-28, RTC-05 pattern 40; the switch became `Import:SampleData`, covering the members too). `Member` (with `IsGuest`), `Booking`, `BookingSeries`, `BookingSegment`, `BookingPlayer` (with `IsMember`, `GuestFeeWaived`, `PaidBy`) as RTC-04 and RTC-07 have them, plus the (court, slot) unique backstop. The importer seeds `Member` from v2's made-up members, and with `Import:SampleBookings` on, turns `MockBookings.cs`'s week into real bookings for the next 14 days (made-up members only). `CourtDay.LoadAsync` reads `Booking` through `PublicBookingView`; `MockBookings.cs` moves into the importer. Home doesn't change.
2. **Prototype round** (approved 2026-11-28: v2 round 3 and the Court display, as RTC-04 records) on `prototype-3-court-lines-v2.html` (Terry, 2026-11-28): the public view (no Full Schedule switch, the 60/90-Min lines as plain text), Book Other Time and its rule, the player's Paid button (Cash, Credit; Terry's icons in `Downloads\money-bill-1-wave-solid-full.svg` and `credit-card-regular-full.svg`), the Guest Fee switch and "w/GF", the guests confirm on Save, and payment needed on the staff Full Schedule (the danger accent, stronger dividers, the callout). Then the **Court display** as its own prototype in two styles (kat-frontend-design, RTC-00).
3. **Court Availability, public** (approved 2026-11-28, RTC-05 pattern 41; `/courts` alone is a 404): site tabs, the week strip (today plus 7), the Open Times timeline, the 60/90-Min lines as text, the 2-minute refresh; the Full Schedule's public render built but not shown. `HomeHero.CourtsPath`, the nav and the 404 page's links move to the new routes.
4. **Staff view and quick-book** (approved 2026-11-28, RTC-05 pattern 42; the view is a route segment, `/courts/{site}/schedule`): the `Bookings` policy, the Open Times / Full Schedule switch with every name, the 60-Min and 90-Min links and Book Other Time.
    - **4a, before the dialog: the Full Schedule on a phone** (Terry, 2026-11-28; approved 2026-11-28, extends pattern 41): two courts at a time with ‹ › and swipe, no wrap, edge styling on a booking that continues past the two shown (RTC-04).
5. **The booking dialog, a Reservation:** Start and Length, Suggested and Use This, the court rows (moves, several courts, Remove), the small Court Availability grid, Players (busiest first from the server, typed guests in Title Case with two names, saved as guests, any number of players, and a confirm, never a block, for a player already booked at an overlapping time), the rate per player (defaults, Custom, Guest Fee), Paid, Ball Machine with the season's machine count, Desk Notes, the guests confirm, the server's conflict check in one transaction, then Booking Saved. The largest step. Approved 2026-11-28 (RTC-05 pattern 43; RTC-04 "As built for a Reservation"); an open Full Schedule half hour opens it too.
    - **5a, before step 6: one shared picker** (Terry, 2026-11-28). Step 5 ported v2's picker as `Scripts/rtc/pick.ts` instead of using pattern 14's `admin/picker.ts`, which dropped pattern 14's keyboard handling and left two pickers. Move `admin/picker.ts` to `Scripts/shared/picker.ts` for admin and the dialog, add the dialog's extras as options, delete `pick.ts`, and recheck every admin picker. Built as `Scripts/shared/picker.ts` and approved 2026-11-29 (RTC-05 pattern 14 "One shared picker"), with the menu placement Terry asked for in review (pattern 14 "Menu placement"; the image picker uses it too).
6. **The other types:** Permanent Court Time (Group Name), Class / Program (the program picker with "Use '{typed}'"), Private Lesson (Instructor), and Closed for one court.
7. **Payment needed:** the callout above the staff's Open Times and Full Schedule, as prototyped in step 2 (no marks on the booking blocks; Terry, 2026-11-28).
8. **Edit, delete and History:** a booking opens as Edit Booking, the trash can and its confirm, quick delete on the grid, the edit history (pattern 14).
9. **Series:** Repeat weekly until a date, clashing dates listed, then change or delete one date, this and all that follow, or every future one.
10. **Drag and drop** to another time or court, with Undo.
11. **Court display** at `/courts/{site}/display`, as prototyped in step 2, with Outdoor Scroll (RTC-04).
12. **Site hours admin** (`/admin/hours`): seasons and weekly hours, exceptions with banners, the 14-day preview, and Close Now / Reopen on the staff view listing the bookings it affects.
13. **Rain plan:** Move Inside for the day's outdoor classes and lessons, one indoor booking per class, the home banner, Move Back Outside.
14. **Admin Reports section:** the day sheet (any date), Bookings, Fees, Use and Ball Machine, each with print and CSV.
15. **Members page and Last Week's Guests** (Terry, 2026-11-28, after the booking pages), and a one-time import of the club's member list from a CSV Terry provides (Terry, 2026-11-28; the made-up members are sample data only).
16. **Booking email:** its own prototype first, then the build (Terry, 2026-11-24).
