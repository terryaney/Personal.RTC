# RTC platform migration (off Camelot.Old)

## Today
- `Personal.RTC.csproj` targets net5.0, which is out of support. It references `BTR.Camelot.Infrastructure` and `SiteTemplates.Evolution` (Bootstrap 3, jQuery, Serilog, tag helpers).
- Content is read from `rtcsettings.json` through `IOptionsSnapshot<SiteConfiguration>` (`Models/Configuration/SiteConfiguration.cs`). That file is exported from `RTCData.xlsx`.
- Each pro has a hand-written `.cshtml` page under `Pages/Pros/`. The PDFs live in `wwwroot/documents`.

## Target
- **App:** .NET 10 LTS Razor Pages in a new repo at `C:\BTR\OpenSource\RTC`. Nothing from Camelot.Old.
- **Camelot Core:** `Camelot.Domain` and `Camelot.Infrastructure` through project references, to start. Each piece used is asked about first (RTC-00). The references bring Core's own packages and its `Abstractions` projects, and the repo only builds on a machine that has `C:\BTR\Camelot`.
- **JSON:** page scripts call named handlers on their own page (`?handler=Grid`, `OnGetGridAsync` / `OnPostSaveAsync`) that return `JsonResult`. No FastEndpoints and no separate API project. Fetch POSTs send the antiforgery token in the `RequestVerificationToken` header.
- **Packages:** only these:
  - `Microsoft.EntityFrameworkCore.Sqlite` (plus `.Design` at dev time, once migrations start at the schema freeze)
  - `Markdig`, to render the markdown staff enter (raw HTML off)
  - `SkiaSharp`, to resize uploaded images (MIT licensed)
  - an email package only once a provider is chosen (deferred)
  - `Microsoft.TypeScript.MSBuild`, build time only: compiles the scripts with its own native compiler, no Node or npm (2026-11-20)
- **Front end:** Bootstrap 5.3 served locally through LibMan (a repo-local dotnet tool; the minified files are committed, so there's no restore step), plus `rtc.css` from the chosen prototype. Bootstrap's components first, custom CSS only for overrides. No SPA and no jQuery ever (2026-11-18). **Scripts are TypeScript (Terry, 2026-11-20),** replacing "no build step": `src/Scripts/*.ts` compile on every `dotnet build` into `wwwroot/js` (build output, not committed) as ES modules loaded with `<script type="module">`, with no npm and no bundler. Rules in RTC-05 pattern 16.
- **Logging:** the built-in `ILogger` writing to the console and a rolling file. Logging follows the repo standards (`LoggerMessage`, Debug by default).
- **Hosting:** in-process on the existing IIS server, under the `/rtc` application with `UsePathBase("/rtc")` where needed. The server needs the .NET 10 Hosting Bundle installed.

## Folder layout (vertical slices)
The code is organised by feature, not by layer.
- **Each feature is a folder under `Pages/`.** It holds the pages, their PageModels and any partials or view models only that feature uses.
- **Data access:** a PageModel injects `RtcDbContext` and queries or saves directly. There are no repositories, no generic services and no interfaces over EF.
- **Shared logic:** when two features need the same logic (for example the court capacity count, used by Home and Courts), it goes in one plain class in the feature that owns it, and the other feature calls it. Nothing moves to a shared layer up front.
- **`Infrastructure/`** holds only cross-cutting pieces that aren't a feature: email sending, image resizing, markdown rendering. Check Core for an existing piece first, and ask before using it.
- The full rules (namespaces, naming, code layout) are RTC-05 pattern 16 (approved 2026-11-18).

```
RTC/
  .vscode/AgentGuidelines/ current rules (start with RTC-00)
  .vscode/Plans/      what Terry is working on; Implemented/ is history
  .vscode/Documentation/ the staff guide
  .vscode/Prototypes/ the prototypes the plans refer to
  src/                the web app (Rtc.Web.csproj), directly in src since 2026-11-18
    Pages/
      Home/  Programs/  Courts/  Pros/  Events/  Sites/     public features
      Account/                                              emailed-code login
      Admin/SiteDetails/  Admin/BookingDetails/  ...        content admin, one folder per area
      Staff/Bookings/  Staff/Rain/                          reservations
      Shared/                                               layouts and partials used by several features
    Configuration/    RtcOptions, rtc-schema.json (appsettings schema)
    Data/             RtcDbContext; Models/ one file per entity (migrations once the schema freezes)
    Infrastructure/   service registration, email (stub until a provider is chosen), image resizing, markdown
    Scripts/          TypeScript sources: admin.ts and admin/ (one module per feature), tsconfig.json
    wwwroot/          css/, js/ (compiled from Scripts on build), lib/bootstrap (LibMan)
  tools/Rtc.Import/   one-time importer: rtcsettings.json + old pages -> SQLite
```

## Data (one SQLite file)
- The data folder lives outside the deploy folder (e.g. `D:\RTCData\`), so Web Deploy can't wipe it. Inside:
  - `rtc.db`
  - `media/` for uploaded images and PDFs
  - `logs/`
- The path comes from config: `Rtc:DataPath`.
- **Backup:** a scheduled copy of the whole folder. Use SQLite's `VACUUM INTO` for a consistent snapshot.

### Tables
Every table, column and decision is in [RTC-07](RTC-07-Schema.md). Reservation behaviour is in [RTC-04](RTC-04-Court-Reservations.md).

## Import (one time)
The source-to-table mapping and the review report are in [RTC-06](../Plans/Implemented/RTC-06-Data-Migration.md). In short:
- `tools/Rtc.Import` reads `rtcsettings.json` with the existing model shape and writes the RTC-07 tables.
  - HTML in content (`p`, `li`, `img` blocks, `<b>`, `<a>`, `<br/>`) becomes markdown.
  - Sessions and schedules are parsed into the `SiteProgram` JSON columns, with real dates and times.
  - It parses dates and prices where it can, keeps text where it can't, and flags every guess for review.
- Pros are entered by hand from the seven `Pages/Pros/*.cshtml` bio pages, or scraped in a single pass.
- Files from `wwwroot/img` and `wwwroot/documents` are copied into `media/`.
- Until the schema freezes, each run drops and recreates the database. It's only run before go-live.

## Routes
| New | Replaces (no redirect) |
|---|---|
| `/` | `/Index` |
| `/indoor`, `/outdoor`, `/pro-shop` | `/Facilities/Indoor`, `/Facilities/Outdoor`, `/Facilities/ProShop` |
| `/programs/{group}` | `/Schedules/Descriptions?group=` |
| `/programs/{code}/{location}` | `/Schedules/Program/{id}/{location}` |
| `/lessons`, `/parties` | `/Schedules/Privates`, `/Schedules/Parties` |
| `/pros`, `/pros/{slug}` | `/Pros/Index`, `/Pros/{Last}.{First}` |
| `/events` | `/Events/Index` |
| `/courts/{site}` (`/courts/indoor`, `/courts/outdoor`; `/courts` opens the site open today) | (new) |
| `/documents/{file}.pdf` | unchanged (finds the `Document` row by file name and serves its file from `media/`) |

Old page URLs aren't redirected (decided 2026-11-05); they return the site's 404 page, which links to Home. Only `/documents/*.pdf` keeps its old paths, because printed and shared brochure links point there.

## Phases
Every phase follows the pattern-first rule in [RTC-00](RTC-00-Goals-and-Decisions.md#how-the-code-gets-built-most-important). One example of each new pattern is built and approved by Terry before it's repeated.

The data comes first, then the screens staff use to edit it, then the public pages that show it. That way the schema is proven against real content before any page depends on it, and Terry sees the admin screens with real data before the public side is finished.

1. **Data:** create the repo with the solution skeleton and `RtcDbContext`. Settle the schema against today's content, then build the importer and review its report ([RTC-06](../Plans/Implemented/RTC-06-Data-Migration.md)). No pages yet.
2. **Staff sign-in and admin:** emailed-code login, the admin forms for every content table, uploads and edit history ([RTC-03](RTC-03-Staff-Login-and-Content-Admin.md)), all working on the imported data. Admin uses its own plain layout on stock Bootstrap. The email provider is deferred to Phase 5: a stub email service is registered in DI, and with a debugger attached sign-in codes go to the Debug Console.
3. **Public pages:** the layout and `rtc.css` lifted from the prototype, and every public page reading from the database to match today's content.
4. **Reservations:** courts, bookings, series, site hours, the rain plan, and the public and staff grids ([RTC-04](RTC-04-Court-Reservations.md)).
5. **Cutover:** done for the agent (Terry, 2026-12-17): email is set up. Terry manages the site swap (`/rtc`, `/rtc-old`) himself, alongside the test database environment.
   - Choose and set up the email provider (SPF, DKIM), the last step before production (2026-11-18). The club uses Zoho (Terry, 2026-12-01), so start with sending through its Zoho account.
   - Install the Hosting Bundle on the server.
   - Deploy to a staging site on the same server.
   - The club checks the content.
   - Swap the `/rtc` application to the new site.
   - Keep the old site available as `/rtc-old` for 30 days, then remove it.
   - **Court display shortcut** on the desk laptop (Terry, 2026-11-28; RTC-04): a desktop shortcut that opens `/courts/{site}/display` on the external monitor in full screen. Edge: `msedge.exe --user-data-dir=C:\RTC\CourtDisplay --window-position=1920,0 --start-fullscreen {url}`; Chrome takes the same flags (`chrome.exe`). The separate `--user-data-dir` makes it its own browser, so the position and full-screen flags apply even with the browser already open; `1920,0` is the monitor's left edge when it sits right of a 1920-wide laptop screen, set to the desk's layout.

## Verification (each phase)
- Every page renders at 375px and at 1280px with no sideways scroll of the page itself.
- Every `/documents/*.pdf` link from the old site still opens its file.
- Restoring a backup copy of the data folder brings the site back.
