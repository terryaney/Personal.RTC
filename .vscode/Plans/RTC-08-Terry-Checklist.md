# RTC: what Terry owes

Refreshed 2026-11-17. This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle").

**Last review's answers (first 2026-11-16 pass) were recorded in:** RTC-07 decision log (club answers, prices, Elite Big Dog, text formatting and value-token syntax, Photo placement follow-up), RTC-05 pattern 12 (Photo, approved), RTC-00 decisions (new page designs, Phase 2 start, club sign-off) and open items (email provider, Closed booking type, MailChimp key), RTC-03 (`/login`), RTC-04 (Closed type, fee split, Indoor address). The LINQPad checks were run.

## 1. Approve: staff sign-in (new pattern → RTC-05 pattern 13)
**Try it:** F5 **Rtc.Web with Chrome** (it opens `/admin`), sign in with the Admin address in `appsettings.Development.json` (yours) or `desk@example.com` (Staff). With the debugger attached, the email (and its code) is written to the Debug Console as `Email to …`. Without a debugger the log only says an email wasn't sent, never the code (2026-11-17).

**Files**
- `Pages/Account/Login.cshtml(.cs)`: `/login`. The public footer will link to it ("Staff sign in", as in the prototype; your note, 2026-11-17, recorded in RTC-00 and RTC-03). Step 1 takes the email and always says "If … is registered, we sent it a 6-digit code". Step 2 takes the code. A correct code signs in and goes to the page that asked for sign-in, otherwise `/admin` (Staff role: `/`, which has no page until Phase 4).
- `Pages/Account/SignInCodes.cs`: the code is kept in memory as a salted HMAC hash. A code lasts 10 minutes and allows 5 tries; an address can get 5 codes an hour.
- `Pages/Account/StaffPrincipal.cs`: builds the Email, Name and Role claims. **On every request** it checks the cookie against the staff list: someone taken off the list is signed out at once, and a changed name or role is picked up.
- `Pages/Account/Logout.cshtml(.cs)`: `/logout`, POST only (a GET shows a Sign out button).
- `Infrastructure/RtcServiceCollectionExtensions.AddRtcSignIn()` sets up:
  - the cookie `rtc.staff`: 30-day sliding expiry, `SameSite=Lax`, and a plain 403 for the wrong role
  - the `Admin` policy, applied to the whole `/Admin` folder in `Program.cs`
  - a limit of 20 sign-in POSTs per IP per hour (HTTP 429 after that)
  - Data Protection keys kept in `{DataPath}/keys`, DPAPI-protected on Windows, so signed-in staff stay signed in when the app pool recycles
- `Infrastructure/RtcOptions.cs`: `Rtc:Staff` (`Email`, `Name`, `Role`), reloaded when appsettings changes. The development list uses `example.com` addresses; production has no staff until you add them.
- `Pages/Shared/_AdminLayout.cshtml`: stock Bootstrap 5.3.3 (`wwwroot/lib`, through LibMan), `noindex`. Signed in, it shows your name and Sign out.

**Checked in the browser:**
- a signed-out user going to `/admin/indoor/site-details` is sent to `/login` and back after signing in
- a wrong code gives "isn't right"
- Staff gets 403 on `/admin/*`
- the 21st POST from one IP gets 429
- you stay signed in across an app restart
- the page has no sideways scroll at 375px

- [ ] Approve, or say what to change →

## 2. Approve: admin form with edit history (new pattern → RTC-05 pattern 14)
**Files**
- `Pages/Admin/Index.cshtml(.cs)`: the `/admin` dashboard. It lists updates live today, ones ending in the next 7 days and ones scheduled to start (What's New is club-wide, the same list the home page will show). Below that, a table of site areas (no heading): Site Area, Last updated (the latest save of the site's pages and who made it) and **Manage**. A **Club** row joins it with the first club-wide page (your answer, recorded in RTC-03). "Today" is the club's date (`Infrastructure/ClubTime`, America/Chicago).
- `Pages/Admin/AdminSite.cs`: a site page's site is the `{site:adminsite}` route segment (`indoor` or `outdoor`; anything else is a 404). There's no Indoor/Outdoor switch: you change site from the dashboard (2026-11-17, as you asked).
- **Site pages (2026-11-17, your re-org):** three pages edit the `Site` row, each route named after its sub-nav title (`Pages/Admin/SiteSections.cs` lists them):
  - **Site Details**, `/admin/{site}/site-details`: Information (Name, Phone / Tag Line, Brochure / Address, Map Link) and Program Details (Programs Start, Registration Opens, Registration Closes). The PCT season and note moved to the PCT rate's Availability and Description (your answer, 2026-11-17).
  - **Membership**, `/admin/{site}/membership`: Processing Fee, Cancellation Fee, Prepay Discount (`%` in the box), Guest Fee, then Membership Dues with a "Coming soon" alert. Outdoor shows only Guest Fee: the page checks the site and skips the other three, so they're not shown, checked or saved there (2026-11-17, as you asked).
  - **Court Details**, `/admin/{site}/court-details`: the site's **Rates** list (section 3 below), then Reservations (Public Booking Window, in days). Prime-Time's hours are its rate's When rows now.
- `Pages/Admin/History/ContentHistoryWriter.cs` and `Pages/Admin/History/Index.cshtml(.cs)`: `/admin/{site}/history/{table}/{id}`, headed "Edit History". For the `Site` table the id is left out (the row is the route's site). **Return to Edits** in the sub-nav goes back to the editor named by `?back=` (a page name). How the cards and Restore work is under **History view** below.

**Conventions it sets (each used by later admin forms)**
- **Input class:** the page binds a nested `…Input` class, never the entity, so a form can't set columns it doesn't show. The page copies the fields across itself (no mapper).
- **Field types:**
  - Money is typed in dollars with 2 decimals (`$` before the box) and stored as cents. **No `type="number"` inputs** (2026-11-17, as you asked): numbers are `type="text"` with `inputmode="decimal"` or `"numeric"` (a number keypad on phones, no spinner), units shown with Bootstrap prefixes and suffixes (`$`, `%`, `days`), and checked on the server by the field's rule. Each number box has `data-number="money"`, `"percent"` or `"whole"`: `admin.js` refuses keystrokes, pastes and drops that wouldn't fit (money allows digits, `,` and 2 decimals; percent 2 decimals; whole digits only). The app always reads numbers US-style (`en-US` in `Program.cs`), so "1,250.75" saves as $1,250.75. A box with a suffix (`%`, `days`) is right-aligned (2026-11-17, as you asked).
  - Dates use the date picker; times use a 30-minute time picker.
  - Blank text is stored as null, and line breaks are stored as `\n`.
- **Validation (changed as you asked, 2026-11-17):** checked on the server only, with no jQuery.
  - Each Input property has one `[Rule("…")]` message stating a valid value ("Enter a whole number from 1 to 60."). `Forms/RuleMessagesFilter` swaps any error on that field (blank, unparseable, out of range) for it. Cross-field rules in the handler use the same message ("Enter a date on or after Registration Opens, or leave it blank.").
  - A bad field has a red border and a "!" icon before its message (`wwwroot/css/admin.css`). The message never repeats the label.
  - `<partial name="_FormErrors" />` goes right after Save: a full-width alert on the next row that says "Please review the N issues and try again." and lists "Label: message", each label linking to its field, in form order. Input properties are declared in form order for that.
  - Labels don't repeat the page or section name ("Processing Fee", not "Membership Processing Fee"). If two fields on one page share a label, `[SummaryLabel("Promotional Rates: Court Time")]` gives the error list a fuller name; the label on the form stays short.
  - After a failed save the page opens scrolled to Save and the alert, not the top (2026-11-17, as you asked).
- **Top bar and sub-nav (2026-11-17, as you asked):** one sticky header. The top bar has a dashboard icon, then "RTC Staff" ("RTC Staff: Indoor Site" on a site page, the name the dashboard shows), then your name and Sign out. On a site page a sub-nav lists that site's sections (Site Details, Membership, Court Details), and History highlights the section it came from. A page puts its action button at the right of the sub-nav with `@section SubNavActions` (**View History** on an editor). Pages have no title heading under the bars; an editor keeps a hidden `<h1>` for screen readers.
- **Unsaved changes (2026-11-17, as you asked):** a form marked `data-guard` (`wwwroot/js/admin.js`) asks before you leave by any link or Sign out, in a Bootstrap dialog: "Stay on this page" or "Leave without saving". A form shown again with errors counts as unsaved. Links to a field on the same page (the error list) don't ask. Back, reload and closing the tab get the browser's own prompt, the only option there.
- **Saving (2026-11-17, as you asked):** a save adds a `ContentHistory` row holding only the fields it changed, before and after (`ContentHistoryWriter.AddChanges`, which also says "Nothing changed." when there's nothing to record). `ChangedBy` is the staff email, `ChangedAt` is club local time.
- **After a save:** you're redirected back to the page with a green message (`TempData["Message"]`, shown by the layout). A red one (`TempData["Error"]`) is used when an action is refused, e.g. a restore that would clash with another rate's name.
- **History view:** lists only the saves made on the page you came from. Each card is one save: "{Page} modified on {date} · {who}" (or "restored on"), a Field / Before / After table, and "Changed since; now …" under any field edited again later. **Restore this Change** puts back that save's Before values only; its dialog names each field and warns when a later value will be replaced. The restore is a card of its own, so it can be restored too. The button hides when every field already has its Before value. Columns show their code names (`CourtRateCents`), with money shown as `$24.00`.
- **Wording (2026-11-17, as you asked):** labels, section headers, page headers and dialog titles on admin pages capitalize every word except articles ("Court Rate, Per Hour", "Live On What's New"). The browser tab title is the page header, then the site, then "RTC Staff" ("Edit History · Indoor Site · RTC Staff").
- **Confirm before acting (2026-11-17, as you asked):** a form with `data-confirm="…"` (plus optional `data-confirm-title` and `data-confirm-button`) asks first in a Bootstrap dialog with Cancel. Restore uses it: "Restore This Change?", naming each field it puts back and warning when one has changed since.
- **Admin tables (2026-11-17, as you asked):** every admin listing is `<div class="admin-table-card"><table class="admin-table">` (`wwwroot/css/admin.css`, admin pages only). That gives a rounded bordered card, even inside another card, small bold column headers, soft lines between rows and a light row hover. It scrolls sideways on a phone. Sorting comes when you ask for it.

**Not on any page:** dues (`MembershipDue` rows; Membership shows "Coming soon"), `Summary` (markdown, which waits for the markdown/PageText pattern), the site photo (which waits for uploads). Weekday Play Package is now an expired promotion on Court Details.

- [ ] Approve, or say what to change →

## 3. Approve: court rates and the list editor (new pattern → RTC-05 pattern 15)
Built from your answers (RTC-07 `CourtRate`, RTC-04 per-player rates), second pass with your 8 changes (2026-11-17). **Try it:** F5, Manage Indoor Site, Court Details.
- **Data:** `Data/CourtRate.cs`. Each site has its own rates. Built in, can't be deleted: Court Time, **No Charge** ($0) and **Custom Rate** (priced on each booking) at both sites, plus Prime-Time and Permanent Court Time at Indoor only (your answer, 2026-11-17). Everything else is a `Promotion`. Rate columns and `PrimeStartsAt` are gone from `Site`.
- **When** (`Windows`): each rate can have time rows of days, from and until. Imported: Court Time Mon–Fri 8am–4pm; Prime-Time Mon–Fri 4–10pm and Sat–Sun 8am–10pm (the old text says "All Day Saturday & Sunday"; I took that as 8am–10pm, listed under Moved). Bookings will default to the built-in rate whose window covers the start.
- **Import:** 10 `CourtRate` rows (Outdoor's 3 built-ins; Indoor's 5, Indoor's Family Day $30/hr and Weekday Play Package $0/hr after $99 per month, available until 2026-11-16 so it shows Expired). `Verify/Indoor.linq` prints the windows.
- **List** (`Pages/Admin/CourtDetails/Index`): Rate ("Built in" badge), Per Hour ("Set on each booking" for Custom), Purchase ("$99.00 per month"), **Availability** (Always, From …, Until …, Expired) and Actions: **↑ ↓** reorder (it will also order the booking picker and the public pages), **Edit**, and **Delete** on promotions, with a confirm. Delete hides the rate but keeps it for bookings that used it; History can restore it. Once bookings exist, the delete confirm will also say how many upcoming bookings use the rate (your request, in RTC-04; not built yet because there are no booking tables). Below the list: Reservations (Public Booking Window).
- **Editor** (`Pages/Admin/CourtDetails/Rate`): Name, Token Key, Description, then by kind: Per Hour (not on No Charge or Custom); Purchase Price and **Price Note** (placeholder "e.g. per month, per season, for 10 visits") on promotions; **When** rows with day buttons, From and Until, **Add Time** and **Remove** (no reload; `admin.js` renumbers the rows); **Availability** From and Until on promotions. Name and Token Key must be unique among the site's rates that aren't deleted.
- **History (parent and child):** Court Details' View History now shows its own saves plus every rate added, changed, deleted or restored, each card headed by the rate's name ("Sunday Is Family Day deleted on …"). A rate's own View History shows just that rate. An "added" card lists the fields set; it has no Restore (delete the rate instead). Reordering isn't recorded. Restoring a delete is refused, with a message, if another rate has since taken its name or key.
- **Dashboard:** Last Updated counts every history row for the site (`ContentHistory.SiteId`).

- [ ] Approve, or say what to change →

## 4. Approve: code structure and file organisation (→ RTC-02 folder layout, RTC-05 pattern 16)
Everything built so far follows this; once approved it's the rule for every new page. It refines RTC-02's folder layout with what the admin needed.
- **Feature folders under `Pages/`:** a folder holds its pages, their PageModels, and partials or helper classes only it uses.
  - `Account/`: sign-in (`Login`, `Logout`, `SignInCodes`, `StaffPrincipal`).
  - `Admin/`: the dashboard (`Index`), and one folder per admin area: `SiteDetails/`, `Membership/`, `CourtDetails/` (with `Rate` and the `_WindowRow` partial), `History/` (with `ContentHistoryWriter`).
  - **Admin-wide helpers stay in `Admin/`, not `Infrastructure/`:** `Admin/Forms/` (rule messages, error summary, form value conversions), `AdminSite.cs` (the `{site}` route), `SiteSections.cs` (the sub-nav list and each page's child tables).
  - `Shared/`: layouts and partials used by several features (`_AdminLayout`, `_FormErrors`).
- **`Infrastructure/`:** only what isn't a feature: options and service registration, `ClubTime`, `Email/`, `Images/` (later: markdown).
- **`Data/`:** `RtcDbContext` and one file per entity; an enum or small record lives in its entity's file (`CourtRateKind`, `RateWindow` in `CourtRate.cs`).
- **Static files:** `wwwroot/css/admin.css` and `wwwroot/js/admin.js` serve admin pages only; the public site gets its own pair. Bootstrap comes through LibMan into `wwwroot/lib`.
- **Naming:**
  - An admin page's route ends in its sub-nav title in kebab case (`/admin/{site}/court-details`). Its PageModel has `public const string Title`, used for the tab title, the sub-nav and history.
  - A form binds one nested `…Input` class; its rule messages are constants on that class.
  - One public class per file. Small types used only by their owner nest inside it (`RateRow`, `WindowInput`).
- **Importer (`tools/Rtc.Import`):** one step per table in `Tables/`, named `{Table}Import` or `{Table}Seed`, each with its own report table (RTC-05 patterns 2–12).
- **Data access:** PageModels use `RtcDbContext` directly; no repositories or services (RTC-00).

- [ ] Approve, or say what to change →

## 5. Approve: importer rules added for the club's answers (→ RTC-05 patterns 5, 9, 10, 11)
These are small extensions of approved patterns, used to apply your answers. Report: 1 flag left.
- **Club-confirmed values** are constants in the step and listed under **Moved** with "(club, 2026-11-16)", no longer as Guesses. These are the APD prices, Senior Doubles $9 per Visit (its `CostText` stays as typed) and Outdoor ZIP 55901 (`SiteDetailsImport.zipFixes`).
- **Session placeholders:** a session you supply until the club confirms it is a Guess, like the price placeholders in pattern 5. Today that's Senior Doubles Indoor, 9/14/2026–5/29/2027.
- **Approved drops:** a timetable column (Elite Big Dog), a note (JD's July 4th) and a pro's section (Erich's Playing Experience) are listed under **Moved** as "Not imported" with the reason. An approval that matches nothing is **Not parsed**.
- **Year and date fixes go in the source:** `rtcsettings.json` got ", 2026" on the August 10th and April 6th registrations and the two corrected note dates. `RTCData.xlsx` was **not** changed; it's retired, and the JSON is what the importer reads.
- **Formatting:** `Parse.Markdown` now turns `<i>` into `*…*`, `<u>` into `[…](underline)` and a colour span into `[…](color:red)`. So APD Indoor's note is stored as `**[twice a week during a session](underline)** … ***ONE FREE***`.

- [ ] Approve, or say what to change →

## 6. Decisions made to keep moving (change any you disagree with)
Recorded in RTC-02/RTC-03 once approved.
- [ ] LibMan runs as a **repo-local dotnet tool** (`dotnet-tools.json` at the root). Bootstrap's two minified files are committed, without source maps, so there's no restore step at build or deploy →
- [ ] The **403** for the wrong role is a bare status with no page, until the public layout (and its 404 page) exists →
- [ ] **Last save wins** when two people edit the same item at once; no conflict warning →
- [ ] **JD Outdoor's July 4th note was dropped**, not re-dated. July 4, 2026 is a Saturday, JD runs Monday–Thursday, and its sessions already skip that week →
- [ ] **Senior Doubles Indoor's end date** is 5/29/2027, the other indoor programs' last day, until the club says otherwise (still flagged) →

## 7. Questions
- [ ] **Elite Big Dogs in event text:** the approved copy for "July 4th Family Tennis Extravaganza" and "Junior Ice Cream Tournament" says "Advanced through Elite Big Dogs". With that program dropped, should both read "Advanced through Big Dogs"? (→ RTC-07) →
- [ ] **APD has no Cost line**, only a list price ($198 per 9 Week Session; $275 per 15 Classes). Should the program page build its Cost line from the price, or do you want cost wording stored, e.g. "$198 per 9-week session (once a week), $376 (twice a week)"? (→ RTC-07) →
- [ ] **Import sign-off (RTC-06 step 5):** sign off now with the Senior Doubles end date as the one known placeholder (fixed later in the admin), or wait for the club? (→ RTC-06) →
- [ ] **Impeccable isn't installed here** (no skill or plugin by that name on this machine). Install it before Phase 3 pages, or should I use `kat-frontend-design` for the page style options? (→ RTC-00) →
- [ ] **Next pattern:** the markdown renderer and `PageText` with value tokens (`[text](underline; color: red)`, `[key](value)`), so Summary, service text and page copy can be edited with a preview. Build that next, or more plain forms first (dues, price lists)? (→ RTC-00) The pattern would also add an **Accessing Data** info box at the bottom of each admin page, listing the `[key](value)` tokens available from that page (e.g. a rate's price), read from the database (your idea, 2026-11-17). →
- [ ] **Fields your re-org didn't place:** you dropped Weekday Play Package on purpose. Two more weren't in your list, so I placed them for now: **Guest Fee** on Membership (Outdoor's $10 came from its dues list) and **Public Booking Window** (days ahead the public can see courts, 7) in a Reservations section on Court Details. Keep them there, or move them? (→ RTC-03) →
- [ ] **History field names:** History cards show code names (`CourtRateCents`, `AvailableUntil`). Show the form's labels instead ("Court Time", "Until")? (→ RTC-03) →

## 8. Waiting on the club
- [ ] Senior Doubles Indoor: the real end date (or confirm 5/29/2027).
- [ ] Erich Grabowski's own Playing Experience, if he wants one on his page.
- At the club's sign-off (RTC-00): email provider, member list or free-text names, fee split, and whether one rate per player covers a whole booking that runs past 4pm (the old plan split it at 4pm; RTC-04).

## 9. Commits waiting for your OK
Nothing from this session is committed. Proposed commits, one per pattern:
1. Plans: checklist answers recorded, Photo approved (RTC-05 pattern 12), review-cycle rule.
2. Importer: club answers applied (source fixes, approved values, formatting).
3. Staff sign-in (`/login`, codes, cookie, Bootstrap via LibMan).
4. Admin: dashboard with site areas, site sub-nav, the Site Details, Membership and Court Details forms with validation and the unsaved-changes guard, per-save history and Restore this Change.
5. Court rates: `CourtRate` table, import, the rates list editor and the rate editor.
6. Dev setup: `.vscode/dev-notes.md`, `.vscode/launch.json` (Chrome and Edge configs).

`.claude/launch.json` (lets Claude start the site in its browser pane) is new and untracked. Commit it, or leave it out? →

## Also changed this session (review hints)
Small things that aren't approval items but set how work is done. Say if any should change.
- **`.vscode/dev-notes.md`:** short notes: reset and import the database (`dotnet run --project tools/Rtc.Import`, stop F5 first), running the site, signing in locally.
- **F5 like nexgen:** `.vscode/launch.json` has **Rtc.Web with Chrome** and **with Edge**; each opens `/admin` in its own window and closes it when you stop debugging. Claude's browser preview uses port 5065 (`.claude/launch.json`) so it never blocks your 5064.
- **Sign-in code locally:** `LogEmailSender` writes the email, code included, to the Debug Console only when a debugger is attached; the log never holds a code.
- **Imports:** Claude runs `Rtc.Import` on your data folder whenever a change needs it (your standing permission). If your F5 has the database locked, Claude tests on a scratch copy and asks you to stop F5.
- **Scratch builds:** while your F5 holds `bin`, Claude builds and tests from its scratch folder on port 5065 and deletes the copy afterwards; your session is never stopped.

## Later (not blocking)
- Pro Shop and Birthday Parties photos: decide how they're placed once those pages exist (RTC-07, 2026-11-16).
