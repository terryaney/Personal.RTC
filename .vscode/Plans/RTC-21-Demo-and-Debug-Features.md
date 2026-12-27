# RTC-21: demo, debugger and staff-only features

From RTC-20 item 8 (Terry, 2026-12-21). A search of `src` and `tools/Rtc.Import` for what is on only for the demo, what only a debugger or the Development environment turns on, and what shows on public pages only when someone is signed in as staff. Line numbers are as of 2026-12-21. Nothing here was changed.

"Before production" says what has to change before the site goes live; "Keep" means it is meant to stay.

## 1. Hard-coded on for the demo, or with a switch

| What | Where | How it turns on or off | Before production |
|---|---|---|---|
| **Court refresh and member reservation alerts poll every 1 minute** (normal is 2 minutes) | `src/Scripts/shared/poll.ts` line 3, `const Every = 60_000;` | Hard-coded; change the number and rebuild the scripts | Change to `120_000` |
| **Banner and alert strips change every 10 seconds** (normal is 30) | `src/Scripts/shared/banner.ts` line 1, `const interval = 10_000;` (the comment on lines 5-8 also says 10 seconds) | Hard-coded; change the number (and the comment) | Change to `30_000` |
| **Every event photo imported twice** so the albums look full | `tools/Rtc.Import/Tables/EventPhotoImport.cs` line 10, `private const bool DoubleForPresentation = true;` (used at lines 64 and 74) | Switch: set it to `false`, then re-import | Set `false` and run one clean re-import |
| **Rain Plan box on Home** (a flyer image, Court Assignments, Happening Now) | `src/Pages/Home/Index.cshtml` line 81 ("Demo hack, remove with the real Rain plan"), `src/Pages/Home/Index.cshtml.cs` lines 38-42 and 83-86; `RainPlan.Thumb.jpg` in Media's Misc folder | Shows whenever today has an Outdoor closure whose reason is exactly "All lessons moved to Indoor Site due to rain." (`RainPlanDemoReason` in `src/Pages/Courts/Index.cshtml.cs` line 344); staff start and end it from the menu (see section 3) | Replace with the real Rain plan (RTC-11 "Rain plan") or keep as designed; the box is canned text for the demo |
| **Rain alert styling** (cloud and drops icon on any alert whose title or text contains "rain") | `src/Pages/Shared/_ScheduleAlert.cshtml` lines 5-7 ("Demo hack") | Always on; it is a word match on the alert text | Remove with the real Rain plan, or keep as a harmless style |
| **Start/End Outdoor Rain Plan** (saves or deletes today's Outdoor closure, 8am-12pm) | `src/Pages/Courts/Index.cshtml.cs` lines 349-384 (`OnPostRainPlanAsync`, `OnPostEndRainPlanAsync`, `RainPlanQuery`); menu item in `src/Pages/Shared/_Layout.cshtml` lines 80-85 | Always available to staff who make bookings | Replace with the real Rain plan |
| **Sample data**: mock members, 14 days of sample bookings, sample PCT groups, Boot Camp's Maximum Drop-Ins set to 8 | `tools/Rtc.Import/Importer.cs` lines 72-85; `SampleBookingImport.cs`, `PctGroupSeed.cs` | Import mode `Import:Data=Sample` ("Sample Bookings, Members and Programs" in the Import Database task, `.vscode/tasks.json` line 18). Other modes: Members, Programs, None | Import production with Programs, Members or None, never Sample (a production import also needs the members.csv and snapshot paths set); do not run an import over production data |
| **Presentation closure reservations**: the sample reservation for the court maintenance closure (Dec 16), and reservations on Court 3 Tue Jan 19 and Court 4 Wed Jan 27, 6:00pm, for the Drill and Play Session 4 conflicts | `tools/Rtc.Import/Tables/BookingClosureDemo.cs` (`DemoDate` Dec 15, 2026, `Conflicts`), called from `Importer.cs` line 84 and from `Program.cs` lines 46-49 (the closure-only run) | Only with `Import:Data=Sample`, or the closure-only run | Never reaches production if Sample is not used; delete the file's use once the presentation is over |
| **Terry Aney and Tom Aney test members** (No Charge at both sites; terry.aney@icloud.com, tom.aney@gmail.com) | `tools/Rtc.Import/Tables/MemberSeed.cs` lines 14-35 (`SeedTerryAsync`), called on every import at `Importer.cs` line 60 | Always seeded on every import regardless of mode | Remove from the production import, or delete the two members on the live site; note Terry is also probably on the staff list |
| **Mock households** | `MemberSeed.SeedHouseholdsAsync`, `Program.cs` lines 51-54 (the `--sample-households` run) | Only when run by hand | Never run against production |
| **What's New samples**: Fall Shout Out! (images in Media, no update), the ADP Drop Ins flyer with no banner, Christmas Tennis Party (Dec 18, 2026) and its flyer | `tools/Rtc.Import/Tables/WhatsNewImport.cs` lines 30, 139-155, 226-228; `EventImport.cs` lines 10-11 | Imported on every import (not tied to the Sample mode) | Decide which are the club's real content; remove the rest |
| **John's 4.5 Group (Demo)** (a sample class with Do Not List Class Publicly on) | In the program snapshot (`InitialImportData\program-snapshot.json`) and its sample bookings, not in a code file | Comes with the snapshot and the Sample bookings | Delete the program, or rename it, before production |
| **Preview "as of" clock**: `?date=yyyy-MM-dd&at=HH:mm` on public pages shows a yellow Preview chip and every time-based part of the page as of then | `src/Infrastructure/PreviewClock.cs` (registered as the site's `TimeProvider` at `src/Program.cs` line 29), chip in `src/Pages/Shared/_Layout.cshtml` lines 43-46 and 124-127 | Staff with an editing role (Admin or Content) only, or anyone while a debugger is attached (see section 2). Not on `/courts` or other staff pages (the dashboard is allowed) | Keep for staff; it is only a staff and debugger tool (see the debugger item below) |
| **Court display preview**: `/courts/{site}/display?date=...&at=...` | `src/Pages/Courts/Display.cshtml.cs` lines 14-55; sets `Preview = true` | Staff with the Bookings policy only (the whole page requires it); no debugger needed | Keep |

No switch or setting turns the polling timers or the Rain Plan off; they are code edits.

## 2. Only on with a debugger attached or in the Development environment

| What | Where | How it turns on or off | Before production |
|---|---|---|---|
| **Anyone, signed in or not, can use the preview clock** (`?date=`, `?at=`) while a debugger is attached | `src/Infrastructure/PreviewClock.cs` line 25 (`!context.User.EditsContent() && !Debugger.IsAttached` returns null) | `Debugger.IsAttached`: true when Rtc.Web is started under F5 (VS Code "Site for Phone" / debug Rtc.Web) and false when run normally | Nothing to change as long as production never runs under a debugger; the check is harmless there |
| **Email bodies (sign-in codes) logged** | `src/Infrastructure/Email/SmtpEmailSender.cs` lines 43-52 and `LogEmailSender.cs` lines 11-20: `environment.IsDevelopment()` writes the whole body at Debug level, and `Debugger.IsAttached` writes it to the Debug Console | The `ASPNETCORE_ENVIRONMENT` value (set to `Development` in `src/Properties/launchSettings.json` lines 10 and 19) and the debugger | Production must run with `ASPNETCORE_ENVIRONMENT` not `Development` so codes stay out of the log; confirm in the Azure app settings |
| **No email provider: codes are only logged** | `LogEmailSender.cs` (the fallback used when `Smtp.Server` is blank, `SmtpEmailSender.cs` lines 36-40) | Blank `Rtc:Email` SMTP server in settings | Set the club's SMTP server and account (RTC-10 question 2: Zoho) or nobody gets a sign-in code |
| **Every email redirected to one address** (no Bcc), so testing never mails members | `Rtc:Email:RedirectAddress` (`src/Configuration/RtcOptions.cs` line 24; `rtc-schema.json` line 28; set in `appsettings.Development.json`) | A setting; blank sends to the real recipient | Leave blank in production settings (check the Azure PROD settings file is blank; the agent was not allowed to open it) |
| **A booking saved without its audit row throws** in Development, only logs an error elsewhere | `src/Infrastructure/BookingAuditCheck.cs` line 36 | `environment.IsDevelopment()` | Keep as is (it is a safety check, not a demo) |
| **A bad site value in staff text throws** in Development, only logs an error elsewhere | `src/Infrastructure/StaffText/SiteValues.cs` line 71 | `environment.IsDevelopment()` | Keep as is |
| **Staff list in the development settings** (Admin and others who can sign in locally) | `src/appsettings.Development.json`, `Rtc:Staff` | Read only in Development (this file is layered over `appsettings.json`) | Production reads its staff list from `appsettings.Azure.PROD.json`; keep the two lists distinct |
| **Court availability and member sign-in switches** | `Rtc:CourtAvailability` and `Rtc:MemberSignIn` (`src/Configuration/RtcOptions.cs`; rules in RTC-04 Scope and RTC-03 "Who signs in") | Settings; both on in `appsettings.json`, both off in `appsettings.Azure.PROD.json` | Turn each on in the production settings when the club is ready for online reservations |
| **Import tool state** | `tools/Rtc.Import/Program.cs` line 8: the Snapshot choice must never reach an import (it drops the database); `AuditExempt = true` at line 36 | The Import Database task, `Import:Data` | Never point the importer at the production database (the `Local` and `Deployment` database folders in `.vscode/tasks.json` lines 31-32) |

The "Start Site for Phone" debug profile (`.vscode/launch.json` line 89) and the phone URL task are developer tools, not site features.

## 3. Public, non-role pages that show or do more when someone is signed in as staff

Staff means an email on the staff list; the role then decides what shows. "Content" is Admin or Content; "Bookings" is anyone who makes bookings (`MakesBookings()`).

| What | Where | Who sees it | Notes |
|---|---|---|---|
| **Staff menu in the top bar** (name, roles, Staff Dashboard, Member Directory, Court Display links, Edit this page, Sign Out) | `src/Pages/Shared/_Layout.cshtml` lines 36-107 | Any signed-in staff; items by role (Dashboard and Edit need Content, Member Directory and Court Display and Close Now need Bookings) | Meant to stay |
| **Edit {page} link** on public pages (Home, a program, Pros, a Pro, events, Pro Shop, Lessons, Parties, a site page, Booking Details on Courts) | `ViewData[ PublicLayout.EditViewData ]` set on each page, shown at `_Layout.cshtml` lines 91-96 and 204 | Content | Meant to stay |
| **Start Outdoor Rain Plan / End Outdoor Rain Plan** | `_Layout.cshtml` lines 80-85, `Pages/Courts/Index.cshtml.cs` | Bookings | Demo hack (section 1) |
| **Close {site} Now / Reopen {site}** | `_Layout.cshtml` lines 86-96, `src/Pages/Courts/_CloseNowDialog.cshtml` | Bookings | Meant to stay |
| **Preview clock chip and `?date=` / `?at=`** on every public page | `PreviewClock.cs`, `_Layout.cshtml` | Content (and anyone under a debugger) | Section 1 |
| **Booking and admin tools on the public Courts pages** (open a half hour, drag, record who showed up, payment needed, closing notifications, the booking dialog, Cancel/Close buttons) | `src/Pages/Courts/Index.cshtml` and `Index.cshtml.cs` (about 20 handlers each guarded by `MakesBookings()`); `Index.cshtml` lines 126-127 | Bookings; the public sees labels only and members see their own rows | Meant to stay |
| **Names, rates and desk notes on the schedule** instead of public labels | `Pages/Courts/Index.cshtml.cs` line 413 (`Staff = User.MakesBookings()`) | Bookings | Meant to stay |
| **Book link in the Home hero panel** (Book a Court) | `src/Pages/Shared/Public/_HeroPanel.cshtml` line 4 | Bookings or a signed-in member | Meant to stay |
| **Add Photos button** (phone upload) on public pages | `src/Pages/Shared/_AddPhotosButton.cshtml` line 2 | Content | Meant to stay |
| **Today status text in the top bar** and the staff-only Home items fed by `PublicLayout.LoadAsync( db, time, books )` (`RainPlanOn`, `CanClose`, `CanReopen`) | `src/Pages/Shared/Models/PublicLayout.cs` lines 57 and 118 | Bookings | Meant to stay, except the Rain Plan part |
| **Court Display** (the monitor board) with Preview | `src/Pages/Courts/Display.cshtml.cs`, requires the Bookings policy | Bookings | Not public; a staff computer drives it |

Other sign-in-only public features (not staff): My Bookings, "I Am Coming" for drop-ins and member reservations need a member sign-in, not a role.

## Before-production summary
1. Change the two timers: `poll.ts` to `120_000`, `banner.ts` to `30_000`.
2. Set `DoubleForPresentation` to `false`; import production data with a non-Sample mode.
3. Remove the Rain Plan demo hacks (Home box, alert styling, staff menu items) or replace them with the real Rain plan (RTC-11).
4. Remove Terry and Tom Aney, John's 4.5 Group (Demo) and the sample What's New content from what production gets.
5. Email: set the Zoho SMTP account, leave `RedirectAddress` blank, run production without the `Development` environment.
6. IBM stays in every import until release (RTC-20 item 11).
