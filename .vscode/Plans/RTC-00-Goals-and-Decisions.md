# RTC site refresh: goals and decisions

Created 2026-11-04. This is the starting document for the RTC rebuild, read at the start of every session after RTC-08's "Start here". The living plans hold only the current rules: 01 design, 02 platform and phases, 03 staff sign-in and admin, 04 court reservations, 05 the code pattern index, 07 the schema, 08 what's waiting on Terry and what's next, 10 the pre-staging review (Terry's imported data to confirm and the club's questions), 11 dropped features that may come back, 12 brochure drafts (Seasonal Maintenance Mode), 13 the AI import review procedure. `Implemented/` keeps finished build plans and each condensed plan's full dated record (`<plan>.Decisions.md`); read one only when a living plan points there or the reason behind a rule matters. [RTC-06](Implemented/RTC-06-Data-Migration.md) is there too: read it only when changing how the importer maps the old site's data. Staff-facing explanations of how the site works are collected in `.vscode/Documentation/How-It-Works.md`.

**Where things stand:** Phases 1 (data), 2 (staff sign-in and admin, with media management, RTC-14) and 3 (public pages: Home, the error pages, the program, site, service, Pros and Events pages, the component sheet and the admin footer) are built and approved, each pattern in RTC-05 (1 to 47). **Phase 4 (reservations) started 2026-11-28:** its design is `Prototypes/prototype-3-court-lines-v2.html` (approved 2026-11-25, RTC-04) and its build order is [RTC-15](Implemented/RTC-15-Bookings-Build.md), which records each step's approval date and the RTC-05 pattern it added; RTC-08 says where it stands. Approved outside RTC-15 on 2026-11-28: What's New images and flyers with Replace Image (RTC-03, RTC-07), At the Club as an album (RTC-01) and the favicon. Event times came before the rest of Phase 4 (Terry, 2026-12-01, replacing "after Phase 4"; RTC-01 Events, pattern 38), and the refresh flicker is in Final Polish (Terry, 2026-11-28). Git is the record of what's committed; the plans never say it.

**Approved (2026-12-03):** pro-led drop-in classes (Record Drop In Names, Who Showed Up, per-visit prices, the Drop In Programs picker group and Do Not List Class Publicly) and the admin tidy-up (Booking Details, section orders, row click and `…` menus, Guest Audit return links). **Approved (2026-12-02):** Members and Club > Reports > Guest Audit, including the simple/full membership presentation controls, hard-delete guest merge and the agreed Guest Audit rules. RTC-04 and RTC-07 record behavior and schema; RTC-03 and RTC-05 record the admin rules and approved patterns. Mock members remain in use; the real member CSV import waits. Next are the booking email prototype and Bookings CSV, then auto-scheduling a class from its schedule (RTC-11), before presentation polish.

## Why
The live site (rochestertennis.com/rtc) works and people find information on it quickly. But it looks dated, it's tied to Camelot.Old, and every content change goes through Terry: the club emails him, or edits `RTCData.xlsx`, which he exports to `rtcsettings.json`. The club wants a more current look, fresher photos, and quicker updates they can make themselves.

## Goals
1. **Look:** professional and distinctive. Built on Bootstrap, but it should look like neither a stock Bootstrap site nor AI output. It should stay as easy to scan as today's site. See [RTC-01](RTC-01-Design-Direction.md).
2. **Platform:** get off Camelot.Old. A plain .NET Razor Pages app with as few dependencies as possible. See [RTC-02](RTC-02-Platform-Migration.md).
3. **Self-service content:** non-technical staff update news, events, programs, prices and photos themselves, through plain forms. See [RTC-03](RTC-03-Staff-Login-and-Content-Admin.md).
4. **Court reservations:** staff manage bookings for the indoor courts (6) and outdoor courts (14). The public sees availability. See [RTC-04](RTC-04-Court-Reservations.md).

## Decisions
| Topic | Decision |
|---|---|
| Hosting | The same IIS server, keeping the `/rtc` path base |
| Repo | A new repo at `C:\BTR\OpenSource\RTC`. Plans live in its `.vscode\Plans` from Phase 1 on |
| Camelot code | Nothing from Camelot.Old. `C:\BTR\Camelot\Core` (Domain, Infrastructure) may be used, through project references to start. Whenever a service, component or infrastructure piece is needed, check Core first and ask Terry before using it |
| JSON for page scripts | Razor Pages named handlers (e.g. `OnGetGrid`, `OnPostSave`) returning JSON, in the page that uses them. No FastEndpoints. POST handlers get the built-in antiforgery check, with the token sent in a request header |
| Runtime | .NET 10 LTS Razor Pages (.NET 8 support ends November 2026) |
| Data | One SQLite database for both content and reservations. Tables in [RTC-07](RTC-07-Schema.md). No EF migrations until the schema freezes; until then the importer drops and recreates the database |
| Content text | Markdown, typed in a plain textarea with a live preview (2026-11-16) |
| Values in text | Staff text can carry value tokens (prices, dates, times) filled from the database, with preview and save validation. Built in Phase 2 before any public page (RTC-07, 2026-11-16) |
| No en or em dashes (2026-12-01) | Terry's global rule: none in code, UI text, comments, commits or plans; ranges use a hyphen ("8:00am-10:00pm"). Code was cleared 2026-12-01; older plan text keeps them until it's next edited |
| Build order | Data first: schema and import, then staff sign-in and admin screens on the imported data, then the public pages, then reservations. See RTC-02 Phases (the importer's mapping is in Implemented/RTC-06) |
| Code structure | Vertical slice architecture: Razor Pages grouped by feature, and each page uses `RtcDbContext` directly. No repositories or service layers over EF. See RTC-02 |
| Content editing | Admin forms built into the site. The xlsx export is retired |
| Staff login | An emailed 6-digit code. The staff list lives in appsettings, each with a list of roles: Admin (everything), Content (admin pages and uploads), Bookings (bookings) (Terry, 2026-11-24; RTC-03) |
| Email sending | Behind an email service interface in DI, with a stub implementation until a provider is chosen. Choosing the provider is deferred |
| Brand | Club Blue `#032D91` leads, green `#3BAB23` is the accent. Indoor is coded blue, outdoor green |
| Reservations | The new tool becomes the system of record; bookings are phone or desk only today. Staff book, the public views |
| Booking types | Reservation (anyone, member or not), Permanent Court Time (PCT), Class/Program, Private Lesson, plus recurring series |
| Names on bookings | Each member's **Display My Name on Reservations** flag decides whether the public sees their name; guests' names never show; a PCT booking shows its group name. The booking's Hide names toggle is gone (Terry, 2026-11-24; RTC-04) |
| Social | Start with photos the site hosts itself. Instagram or Facebook feeds come later |
| MailChimp | Dropped (the subscribe form is already turned off on the live site) |
| URLs | Clean new routes. No redirects from the old page URLs (2026-11-05). `/documents/*.pdf` paths stay the same |
| Prototypes | Two directions (A: Court Lines, B: Clubhouse), each covering 3 screens plus a component sheet |
| Rain plan | Staff tick the outdoor classes moving inside. Each one flags the class, shows the home banner, and opens a prefilled indoor booking that tries the same number of courts and warns when they don't fit (see RTC-04) |
| Direction (2026-11-04) | **A: Court Lines**, borrowing from B: This week at RTC, the two-site layout with photos, What's New with a featured lead story, thumbnail photo strip, session timeline, site tabs and week date strip. See RTC-01 |
| Client review (2026-11-05) | Home hero: **option 1, Photo**, with a per-site "See court availability" link that follows the 14-day rule. Open times style: **Timeline**. Courts page: **layout B**, with no Find a court panel. The other hero options, the time chips and Find a court are dropped (they stay in git history) |
| New page designs (2026-11-16) | The three prototype screens (Home, Programs, Court availability) are the approved designs. Every other public page (events, pros, lessons, parties, pro shop, facility pages, about…) first goes to the **kat-frontend-design** skill (2026-11-18, replacing impeccable, which isn't installed) for one or two prototype styles in the Court Lines theme, and Terry picks one before the page is built |
| Front end (2026-11-18) | Bootstrap for layout and components wherever it has one, on the public site and admin; custom CSS only for overrides or a shared component Bootstrap lacks. No framework and no jQuery, ever. LibMan stays (still Microsoft's documented tool for this; no npm). Scripts are TypeScript, compiled on `dotnet build` with no npm or bundler (Terry, 2026-11-20, replacing "no build step"; RTC-02, RTC-05 pattern 16) |
| Branches (2026-11-18) | Work stays on `main` until the site is in production and branching has a clear need. Claude doesn't create or switch branches without asking |
| Club review (2026-11-18) | The club isn't asked data questions until the public site is in beta and Terry has reviewed it. Anything unsure from the import goes on Terry's data-to-confirm list in [RTC-10](RTC-10-Club-Review.md), which keeps growing without blocking work. The same doc holds the club's short question list, and the club confirms the site page by page |
| Staff sign-in (2026-11-17) | `/login`; `/admin` redirects there. The public footer keeps the Court Lines prototype's "Staff sign in" link to it |
| Club sign-off (2026-11-16) | The club signs off once every page renders in the new format, most admin pages work and court reservations work. At that sign-off the club says whether the member list is kept here or bookings take free-text names, and reviews the fee split (RTC-04). Its questions are in RTC-10 |
| Annual updates (2026-11-19) | Brochure edits go to a per-site draft (a copy of the database) that staff preview and publish in one step, so live never mixes last year's and this year's prices. Staff call it **Seasonal Maintenance Mode**, entered from the dashboard row menu, with a checklist panel while it's on; Apply or Discard leaves it, and the public site stays up meanwhile (Terry, 2026-11-20). No separate approver. The mode and the draft are built (2026-11-21); preview of the public site, for signed-in staff only, comes with the public pages. See [RTC-12](RTC-12-Brochure-Drafts.md) |
| Error pages (2026-11-25) | Style A, **Line Call**, for the 404, the 403 and `App_Offline.htm` (`app-offline-a.htm`). See RTC-01 |
| Email provider (2026-11-18) | The **last step before production** (RTC-02 Phase 5), not a sign-off question until then. The club says it uses Zoho (Terry, 2026-12-01), so that step looks first at sending through the club's Zoho account, with an Azure email service as the fallback. Not raised again before that step |

## How the code gets built (most important)
Terry approves, and fully understands, every pattern before it goes into the product. Nothing is copied across the site until its first example has been reviewed and approved.
- **Pattern first:** each new kind of work starts with **one** working example, for instance:
  - one public page that reads from the database
  - one admin form with its edit history
  - the login flow
  - one booking screen
  - the importer for one table
- **Review gate:** each example comes with a short walkthrough covering:
  - the files it touched and why each one exists
  - the data flow from request to database and back
  - the conventions it sets (naming, folders, validation, error handling, logging)
  - anything Terry might not recognise, explained in plain terms
- **Stop and wait:** after an example, work stops until Terry approves it or asks for changes. Approval of one pattern doesn't cover the next one.
- **Then apply:** once a pattern is approved, it's repeated for the remaining pages or features in the same way, with no new variations. Any deviation the work needs is raised as a question first, not decided silently.
- **Record:** each approved pattern gets a short entry in `.vscode/Plans/RTC-05-Approved-Patterns.md`, with what it is, an example file and the decisions behind it. Later work follows that file.
- **Small changes:** each one is reviewable on its own: one feature or pattern per commit, with no unrelated refactors bundled in.

## Review cycle (until go-live)
[RTC-08](RTC-08-Terry-Checklist.md) is the only list of what's waiting on Terry, so nothing has to be dug out of a chat. Features dropped or hidden that may come back are kept in [RTC-11](RTC-11-Future-Considerations.md), with any copy they held.
- Terry writes answers and review notes into RTC-08.
- At the start of the next session, Claude moves every answer into the plan where it belongs: RTC-07 for schema and data, this file for project-wide decisions, RTC-03 or RTC-04 for their areas, RTC-05 for an approved pattern. The living plans record the rule as it now stands, rewriting the old rule rather than adding a dated entry; the dated detail, if worth keeping, goes to that plan's `Implemented/<plan>.Decisions.md`. Anything staff would want explained goes to `.vscode/Documentation/How-It-Works.md`.
- RTC-08 is then cleared (all but its "Start here", which is updated instead) and filled with what's needed next: patterns to approve, questions, and decisions Claude made on its own to keep work moving. Each item says where its answer will be recorded. RTC-08 says what was built and where, never whether it's committed.
- Work that isn't blocked carries on. A decision Claude has to make to keep going is made, logged in RTC-08 and listed for review.

## Session rules for Claude (Terry, 2026-11-21)
- **Commits:** Claude works on `main` and doesn't commit or branch until Terry says so. When a session's work reaches a reviewable point, Claude offers a ready commit message for it (one feature or pattern per commit, no Co-Authored-By or AI lines). While iterating small changes on the same work, it doesn't offer the message again; it offers an updated one when the work is done or Terry asks.
- **Terry's F5:** when Terry's Rtc.Web debug session locks `src/bin` or `rtc.db` and Claude needs to build or re-import, Claude stops that process itself (only the `Rtc.Web` debug process) and says so. Claude may run `Rtc.Import` whenever it needs to. Also in `.vscode/dev-notes.md`.
- **Side work:** work done outside the current workflow (RTC-08's review cycle, the next item in "Next from Claude"), such as a side plan Terry asks for mid-session, is reviewed and approved in the same session. Claude then says "Continue to review/do X in this session; a prompt will be offered when you ask or when a new session would be better", rather than handing it to the next session.
- **Next session (Terry, 2026-11-28, replacing pasted prompts):** "Start here" at the top of RTC-08 is the prompt. Claude keeps it current (what to read, where it stands, what's next) whenever that changes and before ending a session's work, and never clears it when RTC-08 is refilled, so Terry starts a new session with "read current checklist and continue". Claude says when this session's context is used up and a new one would do better. "Start here" never sends approved work back for review, nor asks to "review before committing".
- **Builds while iterating (Terry, 2026-11-21):** on small iterative changes Claude decides from the risk whether a build is worth it, and usually skips it: Terry's F5 restart builds anyway, and he fixes simple errors or pastes them back. Claude builds for a new feature, a larger change, or at the start of a new session's work.
- **Browser checks:** for small iterations Claude tells Terry what to look at, without opening the preview. It checks in the preview pane only for a first build of a new feature or pattern, script behaviour it can't be sure of from the code, a bug it can't confirm otherwise, or when Terry asks.
- **Don't lock Terry's build:** Claude's preview server runs the same `src/bin` as F5, so it locks `Rtc.Web.exe`. Before ending any turn in which it started the preview server, Claude stops it and confirms no `Rtc.Web` process of its own is left.
- **Session start:** Claude checks `git status` first. With uncommitted work, it stops and asks Terry whether to commit before starting. Iterating within a session doesn't need the check.
- **Terry's notes in RTC-08 (Terry, 2026-12-05):** Claude never deletes anything from RTC-08's "Next from Claude" without Terry's approval. Replies and plan links are added under his notes, which stay word for word.
- **Reading the plans (2026-12-03, after Terry asked whether they had grown too big):** a session starts with RTC-08 and this file only. RTC-03, 04, 05 and 07 are each 55 to 140 KB, so Claude lists a plan's headings (`grep -n "^## "`) and views only the sections RTC-08's "Read:" hint names; whole-file reads are for when Terry asks. RTC-07's Decision log is searched for a table or column name, never read through.

## Out of scope for version 1
- Online payment and self-booking for the public or members. They keep calling the desk.
- Pulling Instagram or Facebook posts onto the site.
- Member accounts and logins. Only staff sign in.
- Newsletter signup.

## Prototypes
In the new repo they live in `.vscode\Prototypes`, next to the plans. The paths below are relative to that folder's parent.
- `Prototypes/index.html`: the landing page.
- `Prototypes/prototype-3-court-lines.html`: Direction A, the chosen one, with hero option 1, the Timeline and layout B.
- `Prototypes/prototype-3-court-lines-v2.html`: Court Availability v2, the approved Phase 4 design (Terry, 2026-11-25): grey open and booked look, Open Times for everyone, staff quick-book, the booking dialog with the member and rate pickers, and the Booking Saved dialog; made-up members as JSON in the page. Its bar switches the look, where rates are picked, the "public will see" line and the clock. Served like the others. For the build, v2 wins wherever it and the original cover the same thing (Terry, 2026-11-28; RTC-04).
- `Prototypes/prototype-4-clubhouse.html`: Direction B.
- `Prototypes/prototype-2-dark.html`: the earlier WIP, kept for comparison.
- `Prototypes/admin-price-lists.html`: the Pro Shop price-list admin pages (groups table, group page with its items, item page, drag to reorder), on the real admin CSS and script (2026-11-18).
- `Prototypes/admin-side-panels.html`: the side panel options; "buttons where needed" was picked (2026-11-20).
- `Prototypes/admin-programs.html`: a site's Programs list and program editor (Details with levels; Schedules with sessions, their timeline and Weekly Hours), on the real admin CSS with the imported programs reshaped in its script; Indoor/Outdoor and Desktop/Phone switches (2026-11-21, round 2 on 2026-11-22). Its data is a copy of the import's; edit the HTML directly. Serve it with the `prototypes` launch config (`http://localhost:5070/.vscode/Prototypes/admin-programs.html`), since a file URL can't load its CSS.
- `Prototypes/admin-ai-import.html`: the AI Brochure Import dialog (four steps, the shared file drop box, then Confirm Changes), on the real admin CSS with simulated downloads and sample changes (2026-11-23). Served like the others.
- `Prototypes/admin-media.html`: media management (2026-11-24): the Media section's Show picker, drop box and grid, an image's page, Events, Documents with Add and Replace, an occurrence's gallery, an image field and photo list with Upload New, and the phone Add a Club Photo, on the real admin CSS with placeholder images; uploads are simulated in the browser. Served like the others.
- `Prototypes/error-pages.html`, `app-offline-a.htm`, `app-offline-b.htm`: the 404 and 403 in the public layout and the publish-time `App_Offline.htm`, in two styles (A: Line Call, B: Signage); Terry picked A for all three (2026-11-25, RTC-01). The page's bar switches page, style, a sample path and the 403's sample sign-in. Served like the others.
- `Prototypes/site-pages.html`: the public Indoor and Outdoor site pages (`/indoor`, `/outdoor`) in two styles (A: Fact Sheet, B: Photo and Tiles) on the real `rtc.css`, with the database's hours, rates and dues (2026-11-25). Its bar switches site, style and In Season / Out of Season. Served like the others.
- `Prototypes/service-pages.html`: the public Pro Shop (`/pro-shop`), Private Lessons (`/lessons`) and Parties & Birthdays (`/parties`) pages in two styles (A: Fact Sheet, B: Price Board) on the real `rtc.css`, with the database's price groups (2026-11-25). Its bar switches page and style. Served like the others.
- `Prototypes/pros-pages.html`: the public Our Pros list (`/pros`) and a pro's page (`/pros/{slug}`) in two styles (A: Fact Sheet, B: Player Card) on the real `rtc.css`, with the database's pros and their Bios split into `#` sections (2026-11-26); Terry picked A for the list and B for a pro's page (RTC-01). Its bar switches page, pro and style. Served like the others.
- `Prototypes/events-pages.html`: the public Events page (`/events`) in two styles (A: Scrapbook, one page with each date on a tennis ball and photo albums of past events; B: Photo Wall, a mosaic of event photos, photo tiles, and a page per event at `/events/{slug}`) on the real `rtc.css`, with the database's five events (2026-11-26). No occurrence has photos yet, so stand-ins are the live site's club photos (`rochestertennis.com/rtc/img/`). Its bar switches style, page, event, today's date (Nov 26, Jun 1, Jul 10) and Stand-Ins / None. Served like the others.
- `Prototypes/whats-new-flyers.html`: three ways to show a What's New Flyer (2026-11-27), for Terry to pick and for the club presentation (RTC-10): **Current** (its own shape, at most 450px wide, centered), **Original** (the column's full width) and **Show More** (as tall as a Thumbnail with a faded bottom; a navigate-on-click flyer expands on the first tap and opens the event on the second). Its bar switches layout, the Show More cap (Same Height or Per Flyer %), the promotions' Flyer or Flyer (navigate on click), Featured, how many cards (5, 2, 1) and Desktop or Phone; the cards are Terry's items (Ladies Night Out and Junior Ice Cream Tournament promotions, a July 4th flyer update, Fall Shout Out as its Thumbnail, and a plain card), with images from `.vscode/WhatsNewPhotos`. Served like the others.
- `Prototypes/court-display.html`: the Court display (RTC-04, RTC-15 step 2) for a monitor at the desk, in two styles (2026-11-28): **A, Court Floor** (the courts drawn as the floor, what's on now left of the net, what's next and open times right of it, Open in optic yellow) and **B, Day Sheet** (the Full Schedule fitted to the screen with earlier today folded into a strip, or Open Times at monitor size). Full width, scaled to the screen, no site layout; v2's sample days. Its bar switches style, board, earlier today, site, names (Public, Every Name, Labels Only), the 60/90-Min lines, the clock (with Run) and the screen size, and has Full Screen. Served like the others.
- `Prototypes/admin-program-steps.html`: the program editor as four steps (Details, Levels, Sessions, Weekly Hours), each its own page with one Save, schedule tabs on Sessions and Weekly Hours, and an Incomplete program kept Disabled (round 4, 2026-11-22). Its data is a handful of programs in the built schema's shape. Served the same way.
