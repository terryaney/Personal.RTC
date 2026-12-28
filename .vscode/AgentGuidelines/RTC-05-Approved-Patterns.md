# RTC approved patterns

Full decision trail (dates, wording, history): [Implemented/RTC-05-Approved-Patterns.Decisions.md](../Plans/Implemented/RTC-05-Approved-Patterns.Decisions.md). Staff-facing explanations: [../Documentation/How-It-Works.md](../Documentation/How-It-Works.md).

Each pattern below is approved; build anything like it the same way and ask before differing (RTC-00, "How the code gets built"). Rules list only what the code doesn't make obvious. Paths are relative to `src/` unless they start with `tools/` or `deploy/`. There is no content history, View History, Restore or Last Updated anywhere, and most deletes are hard deletes (pattern 15).

## 1. Solution skeleton and data model
- No data layer: `Data/` holds `RtcDbContext` and one file per entity in `Data/Models/` (namespace `Rtc.Web.Data`); pages inject the context and query it.
- `AddRtcData()` is the only place that binds `Rtc` options and registers the context, so the web app and importer share `{Rtc:DataPath}/rtc.db`. Startup fails on an empty `Rtc:DataPath`.
- Table name = class name, singular (one loop in `OnModelCreating`); `DbSet`s plural. Enums only where code branches, stored as text. Children reference parents; parents have no child collections. JSON columns are records via `ComplexCollection(...).ToJson()`; a list of lists needs a wrapper record. `Program` is `SiteProgram`.
- No EF migrations: the importer drops and recreates the database. Email goes through RTC's `IEmailSender` (`LogEmailSender` until a provider is chosen).

**Files:** `Program.cs`, `Infrastructure/RtcServiceCollectionExtensions.cs`, `Data/RtcDbContext.cs`, `Data/Models/MembershipDue.cs`, `Infrastructure/Email/`

## 2. Importer, one table
- `tools/Rtc.Import` is one-time (deleted after cutover). `Importer.RunAsync`: load source, drop and create the database, seed sites, run each step, one `SaveChanges`, write `{Rtc:DataPath}/import-report.md`. Rerunning gives the same database.
- One static class per destination table in `Tables/` (`{Table}Import` or `{Table}Seed`), linking rows by navigation properties so no Ids are needed. `Source/RtcSettings.cs` mirrors the source JSON as-is; all cleanup happens in the step.
- Every step reports through `report.Table(...)`: imported rows plus **Moved** (stored elsewhere, dropped with a reason, approved copy), **Guesses** and **Not parsed**. Guesses and Not parsed are flags that must be cleared before sign-off; a value that doesn't parse is reported and skipped, never guessed silently.
- `Sort` follows source order from 1 per parent. A step whose rows a later step needs returns them.

**Files:** `tools/Rtc.Import/Importer.cs`, `tools/Rtc.Import/Tables/MembershipDueImport.cs`, `tools/Rtc.Import/Source/RtcSettings.cs`, `tools/Rtc.Import/Report/ImportReport.cs`

## 3. Importer: values in text, Site settings and seeds
- Source files: `.vscode/rtcsettings.json` and `.vscode/RTCData.xlsx`. Year and date fixes go in the source, not the step.
- Values inside text use small strict `Parse` helpers (`Dates`, `HourlyRate`, `TimeRange`, `Percent`, `Note`): an exact match is a row, anything else is Not parsed. A date with no year takes `CurrentYear` and is a Guess; a weekday that disagrees with its date is Not parsed.
- A source value that only repeats data stored elsewhere is listed under Moved, naming where it lives; if the amounts differ, it's Not parsed.
- Seeds with no source (`CourtSeed`) are `XxxSeed.Seed` steps reported with `sourceRows: null`.

**Files:** `tools/Rtc.Import/Parse.cs`, `tools/Rtc.Import/Tables/SiteImport.cs`, `PriceItemImport.cs`, `CourtSeed.cs`

## 4. Importer: seasons and hours
- Only the year the source describes is imported. A fixed season-key map gives site, name and ball machine count; a key missing either way is Not parsed.
- Hours lines must be `h:mmam-h:mmpm, Days` or `Closed Days`; a bad line drops that season's hours as Not parsed. `Weekday` is .NET `DayOfWeek`.

**Files:** `tools/Rtc.Import/Tables/SiteSeasonImport.cs`, `SeasonHoursImport.cs` (`Parse.MonthRange`, `Parse.Weekdays`)

## 5. Importer: services, price groups and approved copy
- A group of rows sharing a text value becomes its own table, linked by foreign key (`PriceGroup`). Seeds that others link to run first and return their rows.
- Approved rewritten text is a constant in the step, with the source text under Moved. A placeholder Terry supplies is a constant listed under Guesses; club-confirmed values are listed under Moved with "(club, date)".
- Token `Key` columns are left empty; staff set them.

**Files:** `tools/Rtc.Import/Tables/PriceGroupSeed.cs`, `PriceItemImport.cs`

## 6. Importer: files
- Source folders are settings (`Import:DocumentsPath`, `Import:PagesPath`) checked at startup. Each run deletes and recopies `{Rtc:DataPath}/media`.
- `FilePath` is relative to `Rtc:DataPath` with forward slashes. Every file needs an approved title; retired files are listed under Moved.

**Files:** `tools/Rtc.Import/Tables/DocumentImport.cs`

## 7. Importer: events
- The approved list is keyed by source title; a source row without an entry, or an entry without a source row, is Not parsed.
- Links from source paths map only by an exact known path; anything else is Not parsed.

**Files:** `tools/Rtc.Import/Tables/EventImport.cs`, `EventPhotoImport.cs` (`Parse.DayRange`)

## 8. Importer: updates
- Every source row is in the approved list or the not-imported list; content kept but hidden is imported already expired.

**Files:** `tools/Rtc.Import/Tables/UpdateImport.cs`, `WhatsNewImport.cs`

## 9. Importer: programs, markdown and JSON columns
- `Parse.Markdown` turns `<b>`, `<i>`, `<u>`, colour spans and `<br>` into staff markdown; any other tag is removed and reported as a Guess.
- Every approved map entry must match a source value, or it's Not parsed. Costs, sessions and timetables follow strict shapes; anything else is Not parsed.

**Files:** `tools/Rtc.Import/Tables/SiteProgramImport.cs`

## 10. Importer: site details from old pages
- Old page blocks must match a strict shape or the columns stay empty. Doubts about a source value stay in the step as Guesses until the club confirms.

**Files:** `tools/Rtc.Import/Tables/SiteDetailsImport.cs`

## 11. Importer: pros from old pages
- The profile is a sequence of known blocks converted to markdown; anything else is Not parsed and the pro isn't imported. Approved typo fixes and bullet joins must each match exactly.

**Files:** `tools/Rtc.Import/Tables/ProImport.cs`

## 12. Image writer and the media import
- One image writer: `ImageResizer.Save( input, targetPath, maxSize )`. JPEG, PNG, WebP only; EXIF orientation applied, metadata stripped, quality 85, longest side capped at `FullSize` (2000) or `ThumbSize` (600). Every image gets a thumb.
- Stored at `media/{folder}/{name}` and `media/{folder}/thumbs/{name}`; spaces become `-`, extension lowercased.
- Every source image is filed by a fixed map or listed as not imported.

**Files:** `Infrastructure/ImageResizer.cs`, `tools/Rtc.Import/Tables/MediaImport.cs`

## 13. Staff sign-in
- Each `Rtc:Staff` entry has `Roles`: `Admin` (everything), `Content` (admin pages and uploads), `Bookings` (bookings, Members). Policies and area roles are in `StaffPolicies`; use `User.EditsContent()` and `User.MakesBookings()`.
- Codes are salted HMAC hashes in `IMemoryCache`: 10 minutes, 5 tries, 5 codes per address per hour; 20 sign-in POSTs per IP per hour. `/logout` is POST only.
- `StaffPrincipal.ValidateAsync` rechecks the cookie against `Rtc:Staff` on every request. Cookie `rtc.staff`, 30-day sliding. Data Protection keys in `{DataPath}/keys`.
- The log never holds a code; `LogEmailSender` writes the email only with a debugger attached.

**Files:** `Pages/Account/Login.cshtml(.cs)`, `Logout.cshtml(.cs)`, `Pages/Account/Services/SignInCodes.cs`, `StaffPrincipal.cs`, `Configuration/RtcOptions.cs`, `Infrastructure/RtcServiceCollectionExtensions.cs` (`AddRtcSignIn`)

## 14. Admin form
- **URLs:** `/admin/{site:adminsite}/{section}` for a site, `/admin/{site:adminclub}/...` for club pages, `/admin/{site:adminarea}` for an area dashboard. The section is its title in kebab case; editors keep the row id, never a slug or key. Section order and icons come from `SiteSections`.
- **Layout:** one sticky header (navy top bar, breadcrumbs, page bar). The page bar's `h1` is "{parent}: {title}"; a row editor sets `ViewData[ Crumb.TitleViewDataKey ]` to the row's name alone, and `data-crumb` renames it live. Page actions go in `@section SubNavActions` (`_ActionButton`); title chips in `@section TitleChips`. Icons are `<symbol>`s in `_AdminIcons` (admin-only) or `_RtcIcons` (shared).
- **Form:** bind a nested `…Input` class (never the entity, no mapper); one `[Rule("…")]` message per property, server-side only; `_FormErrors` lists them; `[SummaryLabel]` disambiguates. End with `_FormButtons` (Save, Cancel to the parent: `ViewData["CancelUrl"]`, else the area dashboard). `data-guard` forms ask before leaving with unsaved changes, Back included. Enter in a field doesn't submit (`enter-keys.ts`) unless the form has `data-enter-submits` or `role="search"`.
- **Controls and saving:** every `<select>` carries `data-picker` (shared `picker.ts`, `adminLook`/`publicLook`; scripts that change options call `syncPickers()` or dispatch `picker:refresh`; menus place through `pickerPopper`). A searchable picker opens into its filter on typing or Down, marks the row Enter will act on (`.rtc-enter-pick` with a `data-enter` tag, following focus), and returns to the filter on Up from the top row or Escape from a row. Bootstrap reads arrows and Escape in the capture phase at the document, so these keys are handled in a window capture listener. Dates use the date box (`date-picker.ts`; scripts dispatch `date:refresh` or call `makeDateBox`). Money is dollars in the form, cents in the database; no `type="number"`, use `data-number`. Save checks `SaveChanges.Any( db )`, else shows `SaveChanges.NothingChanged`; redirect with `TempData["Message"]` or `["Error"]`. Last save wins. Deletes confirm with `data-confirm` and `data-confirm-tone="danger"`; a refusal reads "You cannot delete '{name}' {thing} because {reason}. To delete it, first {fix}, then try again."; several items in a confirm go in a titled bullet list (`ConfirmList`). Rows open on click with `_RowMenu` (Edit or Manage, extra links, Delete). Tables are `admin-table-card` + `admin-table`, top-aligned, with `data-label` on each cell for the phone layout. Labels capitalize every word except articles.

**Files:** `Pages/Admin/Index.cshtml(.cs)`, `Pages/Admin/Area/Index.cshtml(.cs)`, `Pages/Admin/SiteDetails/Index.cshtml(.cs)`, `Pages/Admin/Forms/`, `Pages/Admin/Models/` (`Crumb.cs`, `RowMenu.cs`, `ConfirmList.cs`), `Pages/Admin/Services/SiteSections.cs`, `Pages/Shared/_AdminLayout.cshtml`, `_FormButtons.cshtml`, `_FormErrors.cshtml`, `_RowMenu.cshtml`, `_ActionButton.cshtml`, `_AdminIcons.cshtml`, `Infrastructure/SaveChanges.cs`, `Scripts/admin.ts`, `Scripts/shared/picker.ts`, `date-picker.ts`, `enter-keys.ts`, `Scripts/admin/` (`unsaved-guard.ts`, `confirm.ts`, `row-menu.ts`, `crumbs.ts`, `subnav.ts`, `pct-members.ts`), `wwwroot/css/admin.css`, `date-picker.css`

## 15. Child lists and deletes (court rates, dues, Pro Shop)
- A parent page shows its own fields first (Save, Cancel), then its child list under its heading with the Add button. Each child has its own edit page; a list of lists (Pro Shop) adds one level, and a child never changes parent.
- **Deletes are hard.** Only rows bookings point at keep a hidden `IsDeleted`: `SiteProgram`, `PctGroup`, `Event`, `CourtRate`, with filtered unique indexes on their Name and Key. Deleting a parent deletes its children (the confirm says how many). A row in use is refused (pattern 14 wording) or has its uses cleared where that's the rule (pattern 26).
- The editor shows sections by the row's built-in `Kind`; fields for other kinds aren't saved. Built-in rows show "Built in" and no Delete.
- A list inside a form adds and removes rows without a reload; `form-fields.ts` renumbers them to bind as `Input.Windows[i]`.

**Files:** `Data/Models/CourtRate.cs`, `Pages/Admin/BookingDetails/Index.cshtml(.cs)`, `Rate.cshtml(.cs)`, `_WindowRow.cshtml`, `Pages/Admin/Membership/Index.cshtml(.cs)`, `Due.cshtml(.cs)`, `Pages/Admin/ProShop/Index.cshtml(.cs)`, `Group.cshtml(.cs)`, `Item.cshtml(.cs)`, `Scripts/admin/form-fields.ts`

## 16. Code structure and style
- **Folders:** the web project is `src/` (no `.slnx`). `Pages/` feature folders hold their pages and partials; non-page classes go in the feature's `Models/` (information) or `Services/` (static classes that do work, not in DI), made only when needed. Namespaces follow the feature folder, not `Models/`/`Services/` (`Admin/Media/Services/` is `Rtc.Web.Pages.Admin.Media`). `Infrastructure/` only for what isn't a feature (namespace `Rtc.Web.Infrastructure`). `Configuration/` holds `RtcOptions` and `rtc-schema.json`, which every `appsettings*.json` names in `$schema`.
- **Scripts:** TypeScript in `Scripts/`, compiled by `Microsoft.TypeScript.MSBuild` on every build into git-ignored `wwwroot/js`; no npm, bundler or source maps; strict `tsconfig.json`, so a type error fails the build. Entries: `admin.ts`, `rtc.ts`, `court-display.ts`; one ES module per feature in `admin/`, `rtc/` or `shared/`, exporting `start…()`, imports naming `.js`. Add to `bootstrap.d.ts` when using more of Bootstrap. The import map comes from `RootedImportMap.For( Context )`.
- **Front end:** Bootstrap first (LibMan into `wwwroot/lib`, committed); custom CSS only for overrides or missing components; vanilla TypeScript, never jQuery.
- **C# layout:** a guard whose body is only `return`/`throw`/`continue` is one line; a multi-line call closes with `)` on its own line aligned to its opener (a last-argument lambda may close `} );`); blank lines between a method's steps; long fluent chains one call per line. A route's PageModel has `public const string Title`. One public class per file. The importer keeps its old layout.

**Files:** `GlobalUsings.cs`, `Configuration/RtcOptions.cs`, `Configuration/rtc-schema.json`, `Rtc.Web.csproj`, `Scripts/tsconfig.json`, `Scripts/bootstrap.d.ts`, `Infrastructure/RootedImportMap.cs`, `libman.json`

## 17. Drag to reorder
- `<tbody data-sort-url>` and `<tr data-id data-name>`; the first cell is `admin-cell-sort` with the `admin-drag-handle` grip. Alt+↑/↓ also moves. Pointer events with capture, so touch works.
- The handler `OnPostSort…( [FromBody] int[] ids )` takes the antiforgery token in the `RequestVerificationToken` header; `RowOrder.Apply` sets `Sort` 1..n only when the ids match the list exactly, else 409 with `RowOrder.StaleMessage`. Success is 204; any failure reloads the page.
- A follower row (`tr[data-row-follows]`) moves with the row above it.

**Files:** `Scripts/admin/row-sort.ts`, `Pages/Admin/Services/RowOrder.cs`, `Pages/Admin/ProShop/Index.cshtml.cs` (`OnPostSortAsync`, `OnPostSortItemsAsync`)

## 18. Staff text: markdown, value tokens and Page Text
- One renderer, `StaffText.Render( markdown, values, preview, pathBase )`: Markdig with raw HTML off; tokens `[name](value)` are replaced first, values backslash-escaped. Commands `[text](bold; italics; underline; color: red)`; links only `https`, `http`, `tel`, `mailto` and `/` paths; no pictures. Staff `#` headings render two levels down. A `>` blockquote renders as `<blockquote class="rtc-callout">`, the green Please Take Note look (the Formatting pane's **Callout**); `callouts: false` keeps plain blockquotes for a pro's quotes-only Bio section (the sayings board). Public staff text sits in `.rtc-text`.
- Token names: `{site}.site.{field}`, `{site}.dues.{key}.{field}`, `{site}.rates.{key}.{field}` (plus `.times`, `.times.mon`…, `.days`, `.days-full`), `{site}.{group}.name`, `{site}.{group}.{item}.{field}`; case-insensitive. Only rows with a Data Value Key appear. An unknown name, command or bad link blocks Save; a blank value is a reminder only.
- Guards: `DataValues.LoadUsesAsync` and `UsedUnder` find uses; a used row's delete confirm names them, a used key can't change, and a group key can't be `dues`, `rates`, `site`, `indoor` or `outdoor`. Every value field shows `_UsageChip` (`UsageChip.Value`, `Usage( "name" )`) when used.
- Editors: every staff text box is full width (`.admin-text-editor > .admin-text-input`, `data-staff-text-input`) with a Data Values and a Formatting button in its head and its problems list under it; no side-by-side preview. The form's `data-staff-text` handler (`OnPostPreview`, 400 ms after typing) only refreshes the problems. Insert and Apply act on the last box used. Page Text blocks are fixed in `PageBlocks.All`, seeded empty per site. **Applied in What's New:** an editor can preview the public partial with the unsaved form merged in (`WhatsNewBuilder.BuildAsync( …, editing )`); a settings page behind a switch disables its fields when off and keeps their stored values.
- Season keys repeat by design (no unique index): each year's copy keeps the key, and `DataValues.ByKey` gives `{site}.season.{key}.*` from the season covering today, else the next to start, else the last to end. Every other key is unique in its list.
- Automatic site values also include `{site}.site.max-active-bookings` and `{site}.site.ball-machines` (the season on today, else the next); `SiteValuesCache` reloads when the day changes. Notification texts may use dashboard values besides their own booking tokens (`NotificationTexts.WithDashboard`, booking values win), and the usage audit includes them.

## 18a. Site preview: the public page in an iframe
- An editor of something the public site shows ends with `_SitePreview` (`SitePreview( Title, Url, Post, Note )`): an iframe `srcdoc` the server renders as a full page (`_SitePreviewDocument`, public CSS and scripts, links open in a new tab). `Post: true` posts the page's `form[data-guard]` on input and change (400 ms); `false` fetches what's saved. `admin:sorted` (row and card sorting) refreshes it.
- The handler (`OnPostSitePreview` or `OnGetSitePreview`) applies the form to untracked copies and returns `SitePreviewDocument.Result( this, "Public/_X", model )`, or `Nothing( this, why )`; nothing is saved. The public page and the preview render the same `Shared/Public` partial from the same loader (`ProPage`, `EventPage`, `ProgramPage`, `LessonsPage`, `PartiesPage`, `GroupSection.ForShop`, `CourtFees.Section`, `_AtTheClub`).
- A preview URL on an add page omits `id` (a null `id` makes `Url.Page` return null).
- Program editor steps each post their own form (`ProgramStepModel.SitePreview`); the step's `Apply` is shared with Save and skips what only a preview posts half entered (a nameless level or session, a range or time missing an end). A stale schedule list previews as saved.

**Files:** `Pages/Admin/Models/SitePreview.cs`, `Pages/Shared/_SitePreview.cshtml`, `_SitePreviewDocument.cshtml`, `Pages/Shared/Models/SitePreviewDocument.cs`, `Scripts/admin/site-preview.ts`

**Files:** `Infrastructure/StaffText/StaffText.cs`, `DataValues.cs`, `PageBlocks.cs`, `UsageChip.cs`, `Pages/Admin/PageText/Index.cshtml(.cs)`, `Block.cshtml(.cs)`, `Pages/Shared/_UsageChip.cshtml`, `Scripts/admin/staff-text.ts`, `tools/Rtc.Import/Tables/PageTextSeed.cs`; What's New: `Pages/Admin/WhatsNew/` (`Index`, `Item`, `Event`, `Banner`, `Feature`, `Models/Visibility.cs`, `Models/UpdatePreview.cs`), `Infrastructure/WhatsNewBuilder.cs`, `Pages/Shared/_WhatsNew.cshtml`, `_WhatsNewCard.cshtml`, `_HomeBanner.cshtml`, `Scripts/admin/whats-new-preview.ts`, `switches.ts`, `wwwroot/css/whats-new.css`

## 19. Values in Razor and the key scan
- `@inject SiteValues Values`; `Values.Text( name )` is what a token shows; `Money`, `Percent`, `Date`, `Number` give raw values; `Render( markdown )` renders copy with tokens. Names must be string literals so the scan finds them.
- A site-less name (`site.guest-fee`) reads the route's `{site}`; a fixed-path page sets `Values.SiteCode`. An unknown name throws in Development, logs an error in Production.
- One cache for the whole site, cleared by any `SaveChanges`, so a public page adds no queries.
- `DataValueUses.targets` scans `.cs` and `.cshtml` on build into a generated list that `LoadUsesAsync` adds. A help example writes its `[` as `&#91;` so the scan skips it. A public page that reads values must be listed in `DataValues` to get its Usage card title.

**Files:** `Infrastructure/StaffText/SiteValues.cs`, `SiteValuesCache.cs`, `DataValueUses.targets`, `DataValues.cs`, `DataKeyUsage.cs`, `Pages/Shared/_UsagePane.cshtml`; first use `Pages/Home/Index.cshtml`

## 20. Side panels
- One Bootstrap offcanvas with no backdrop (bottom sheet below `md`), one pane at a time. A page adds `<section data-panel-pane>` blocks in the layout's `Panels` section.
- A page that edits values sets `ViewData[ PanelButton.UsageViewData ]`; the layout adds the Usage button and pane.
- A pane opened from a text box's button belongs to that box; focusing another field closes it.
- A searchable pane lists rows (`[data-pane-row]`, matched on `data-pane-tags` and their text) in groups that hide when empty; both panes use `data-pane-search="none"`, showing nothing until typed (`"all"` would show everything while empty); `*` shows all. Each opens with one example row (`data-pane-example`, never filtered): Guest Fee in Data Values, Bold in Formatting.
- Formatting rows come from `FormatSamples.All`: each shows its code and how it renders. Insert adds the sample (block samples on their own lines, left selected); Apply wraps the selection and is disabled while nothing is selected.

**Files:** `Pages/Shared/_AdminLayout.cshtml`, `Pages/Admin/Models/PanelButton.cs`, `Pages/Admin/Models/FormatSamples.cs`, `Pages/Shared/_PanelButton.cshtml`, `_DataValuesPane.cshtml`, `_FormattingPane.cshtml`, `_UsagePane.cshtml`, `_ChecklistPane.cshtml`, `Scripts/admin/side-panel.ts`, `text-panes.ts`

## 21. Seasonal Maintenance Mode and the draft database
- Checklist items are code: a `SiteSections.Section` with a `Checklist` note is on the list (today Details, Pro Shop, Seasons & Hours, Membership, Booking Details, Programs). Ticks save at once; Leave offers Cancel / Discard / Apply, Apply only when all are ticked.
- Pages in a checklist section read and write the draft (`BrochureDrafts`); draft tables are listed in `BrochureDrafts.Tables`. `MediaFile` and `Document` are never drafted.
- Mark-done prompt: the section's own form Save asks at once; any other save there is remembered by `ChecklistEditsFilter` and asked about on leaving the section (`setLeaveCheck` in `unsaved-guard.ts`). A save counts unless its message is `SaveChanges.NothingChanged`.

**Files:** `Pages/Admin/Maintenance/Index.cshtml(.cs)`, `Pages/Admin/Maintenance/Models/MaintenanceChecklist.cs`, `ChecklistEditsFilter.cs`, `Pages/Admin/Maintenance/Services/DraftPages.cs`, `Pages/Shared/_ChecklistPane.cshtml`, `Scripts/admin/maintenance.ts`, `unsaved-guard.ts`, `Pages/Admin/Services/SiteSections.cs`, `Data/Models/MaintenanceCheck.cs`, `Infrastructure/BrochureDrafts.cs`

## 22. Editor in steps, rows edited in place
- For children stored inside the parent's row (JSON), not their own tables. One page and one form per step (`ProgramStepModel`); Save and Continue, Save and Finish (or Save and Enable), and Leave instead of Cancel. Later steps lock until prerequisites exist.
- Rows live in hidden inputs (`Input.Levels[i].*` with a `State`) or are drawn by script from the page's JSON and written to hidden inputs after every change, so the normal post, validation and guard work unchanged.
- One in-place editor per form: Done stages the row (New/Edited with Undo), Delete strikes it through; nothing saves until the step's Save. While editing, the rest of the page is inert.
- A program needs a level and a class time (`ProgramChecks`) before it can be enabled.

**Files:** `Pages/Admin/Programs/ProgramStepModel.cs`, `Program.cshtml(.cs)`, `Levels.cshtml(.cs)`, `_LevelRow.cshtml`, `Schedules.cshtml(.cs)`, `_SchedulePane.cshtml`, `Hours.cshtml(.cs)`, `_ProgramSteps.cshtml`, `_StepButtons.cshtml`, `_ProgramText.cshtml`, `_ProgramChips.cshtml`, `Pages/Admin/Programs/Services/ProgramChecks.cs`, `Scripts/admin/program-editor.ts`, `program-rows.ts`, `program-levels.ts`, `program-schedules.ts`, `program-hours.ts`

## 23. File drop box
- The page passes the limits (`FileDrop`: Title, Text, Extensions, MaxMegabytes, MaxFiles) so the box never promises what the page won't take; the page uploads the files itself (`filesOf( box )`, `filedrop:change`). `fileProblem` is the per-file check.

**Files:** `Pages/Admin/Models/FileDrop.cs`, `Pages/Shared/_FileDrop.cshtml`, `Scripts/admin/file-drop.ts`

## 24. Photo lists and built-in rows
- A `Photo` row is one image on one list (`PhotoList`: `Home`, `Hero`, `SitePage`, `Shop`, `Service`, `Update`) with its owner, `Sort` and `Active`; the caption is on `MediaFile`. Remove sets `Active` false; re-adding revives the row.
- Saved-at-once lists use `_PhotoList` and the page's AddPhoto, RemovePhoto, SortPhotos handlers through `PhotoLists`. A list held in a form uses `_PhotoListField` and `PhotoLists.Field`/`SyncAsync`, saved with the form.
- Both show gallery cards (`_PhotoCard`, like an occurrence's Gallery): drag grip, thumbnail, name, caption, Edit (the image's Media page) and Remove (off the list; the image stays in Media). New photos come through the image picker (its Upload New has its own drop box), so a list has no drop box of its own, and no "Drag to order" tip: the grip says it. A form's cards sort locally (`data-card-sort=""`).
- Site lists are drafted; Home is always live. Built-in rows have a `Code`, sit in their own section, and have no Delete.

**Files:** `Pages/Shared/_PhotoList.cshtml`, `_PhotoListField.cshtml`, `_PhotoCard.cshtml`, `Pages/Admin/Services/PhotoLists.cs`, `Pages/Admin/HomePage/Index.cshtml(.cs)`, `Pages/Admin/ProShop/Group.cshtml(.cs)`, `Scripts/admin/photo-list-field.ts`, `card-sort.ts`

## 25. URL slug for a row's public page
- Set only when adding (form `data-slug-prefix`, `data-slug-noun`; `[data-slug-source]` fills `[data-slug]`), confirmed on Save, never changed after.
- Lowercase letters, numbers and dashes, up to 80. Editor route `/{section}/{row}/{id?}`.

**Files:** `Scripts/admin/slug-field.ts`, `Pages/Admin/Pros/Pro.cshtml(.cs)`, `Pages/Admin/Programs/Program.cshtml(.cs)`

## 26. Media library and uploads
- Every image upload goes through `MediaUploads.SaveImageAsync` (JPEG/PNG/WebP, HEIC refused, `MaxMegabytes` 15, `MaxFilesPerDrop` 30, EXIF date, pattern 12 resize, unique name).
- `MediaFile` and `Document` are always live; changes are copied into open drafts with the same id (`SyncMediaFilesAsync`, `SyncDocumentsAsync`, upserts, never `INSERT OR REPLACE`).
- `MediaUses` finds every use. Delete is hard: files go, photo list entries go, fields using it become null (`SET NULL`); the confirm lists the uses. Refused while a brochure draft is open.

**Files:** `Infrastructure/MediaLibrary.cs`, `MediaUploads.cs`, `ExifDate.cs`, `Pages/Admin/Media/Index.cshtml(.cs)`, `Image.cshtml(.cs)`, `Pages/Admin/Media/Services/MediaUses.cs`, `MediaDelete.cs`, `Pages/Admin/Media/Models/MediaCard.cs`, `Pages/Admin/Events/Gallery.cshtml(.cs)`, `Scripts/admin/media-upload.ts`, `card-sort.ts`

## 27. Image picker
- Every image field uses `_ImagePicker` (server search, Folder/Event filter, Upload New into a picked folder). It announces `admin:image-picked` and clears on `admin:image-clear`; the panel places through `pickerPopper` and again once images load.

**Files:** `Pages/Admin/Models/ImagePicker.cs`, `Pages/Shared/_ImagePicker.cshtml`, `_ImageUploadModal.cshtml`, `Scripts/admin/image-picker.ts`, `Pages/Admin/Media/Index.cshtml.cs` (`Pick`, `PickUpload` handlers)

## 28. Batch delete on a grid
- Rules are RTC-03 "Batch delete". In batch mode, search and paging carry `batch` and `sel` in the URL.

**Files:** `Pages/Shared/_BatchStrip.cshtml`, `Scripts/admin/media-batch.ts`, `Pages/Admin/Media/Services/MediaDelete.cs`

## 29. Documents
- `/documents/{FileName}` serves the current file (`MapRtcDocuments`); the File Name is set once. Update File writes a new file beside the old and repoints the row, keeping the URL.
- Delete is refused while a field uses the document.

**Files:** `Infrastructure/DocumentUploads.cs`, `Pages/Admin/Media/Services/DocumentUses.cs`, `Pages/Admin/Media/Document.cshtml(.cs)`, `AddDocument.cshtml(.cs)`, `Pages/Admin/Models/DocumentPicker.cs`, `Pages/Shared/_DocumentPicker.cshtml`, `_DocumentUploadModal.cshtml`, `Scripts/admin/documents.ts`

## 30. Public layout and `rtc.css`
- Every page outside `Admin/` and `Account/` uses `_Layout`. Set `ViewData["Title"]`, optionally `["Description"]`, and `ViewData[ PublicLayout.NavViewData ]`.
- `PublicLayout.LoadAsync` loads the layout's data per page (no cache). `SiteHours` is the one source of a site's open times; `CurrentSeason.TodayAsync` the current season.
- `rtc.css` holds tokens, base, Bootstrap overrides and shared chrome; a page's components move in with the first page that uses them. Links are bold Club Blue, never underlined, except inside `.rtc-text`. Menus are Bootstrap dropdowns with `submenu.ts`, never navbar collapse.

**Files:** `Pages/_ViewStart.cshtml`, `Pages/Shared/_Layout.cshtml`, `_PublicNav.cshtml`, `_RtcIcons.cshtml`, `Pages/Shared/Models/PublicLayout.cs`, `Infrastructure/SiteHours.cs`, `CurrentSeason.cs`, `wwwroot/css/rtc.css`, `Scripts/rtc.ts`, `Scripts/shared/submenu.ts`

## 31. A public page reading data: Home
- The PageModel loads shared rows once and passes them to each section's service, which returns a display-ready `View` record; Razor only lays out. A section with nothing to show isn't rendered.
- Times come from `TimeProvider`. Court counts come from `CourtDay.LoadAsync`. Each section's script is its own module under `Scripts/rtc/`, driven by `data-` attributes.

**Files:** `Pages/Home/Index.cshtml(.cs)`, `Pages/Home/Services/` (`HomeHero.cs`, `ThisWeek.cs`, `FindAProgram.cs`, `SiteCards.cs`, `ScheduleAlerts.cs`), `Pages/Courts/Services/CourtDay.cs`, `Scripts/rtc/club-photos.ts`

## 32. A page per row: the program page
- Route carries site and slug, case-insensitive; unknown, disabled or deleted returns `NotFound()`. Builders without a query are static `For`.
- Variants (schedules) are tiles switched with Bootstrap tabs. The staff link: `ViewData[ PublicLayout.EditViewData ] = new PublicLayout.EditLink( name, url )`, shown to `User.EditsContent()`.

**Files:** `Pages/Programs/Program.cshtml(.cs)`, `Pages/Programs/Services/` (`KeyFacts.cs`, `Sessions.cs`, `ClassTimes.cs`), `Pages/Shared/_PublicNav.cshtml`, `Pages/Shared/Models/PublicLayout.cs`

## 33. Error pages
- Empty 4xx/5xx re-execute at `/error/{code}`; only requests accepting `text/html` get a page, so `fetch` and asset requests keep the bare status.
- The 403 names the area's role from `StaffPolicies.AreaRoles`. `App_Offline.htm` lives in `deploy/` so a publish never ships it.

**Files:** `Program.cs`, `Pages/Errors/Status.cshtml(.cs)`, `_PageNotFound.cshtml`, `_NoAccess.cshtml`, `Pages/Errors/Services/PageNotFound.cs`, `NoAccess.cs`, `Configuration/RtcOptions.cs`, `deploy/app_offline.htm`

## 34. Shared public components and the component sheet
- A public component is `Pages/Shared/Public/_Name.cshtml` taking one record (records in `Pages/Shared/Models/`); the folder isn't named `Rtc`, which would hide `Rtc.Web`.
- Staff values are read in the page's Razor (so the scan sees them) and passed on the record.
- A new public component gets its sheet entry (`/admin/components`, `Samples.cs`) in the same change; samples go through the page's own builders where possible.
- Callouts are `.rtc-callout`; alerts are Bootstrap `.alert`. A dark fill on hover gets white text; a link styled as a button needs `a.` in its hover selector.

**Files:** `Pages/Shared/Public/`, `Pages/Shared/Models/`, `Pages/Admin/Components/Index.cshtml(.cs)`, `Pages/Admin/Components/Services/Samples.cs`, `Pages/Programs/Program.cshtml.cs` (`ProgramModel.ScheduleFor`)

## 35. Site pages
- Route `/{site:adminsite}`. Reuse shared logic (`HomeHero.Status`, `KeyFacts.Registration`) and grow shared records rather than adding new ones.
- Data comes from the database; rarely changing sentences are Razor copy.

**Files:** `Pages/Sites/Site.cshtml(.cs)`, `Pages/Sites/Services/` (`SiteToday.cs`, `HoursTable.cs`, `CourtFees.cs`, `Dues.cs`), `Pages/Shared/Public/_SiteToday.cshtml`, `_FactGrid.cshtml`, `_HoursTable.cshtml`, `_LinkList.cshtml`, `Pages/Shared/Models/LinkItem.cs`

## 36. Service pages from price groups
- `PriceGroups.LoadAsync` returns display-ready groups; `_GroupSection` draws one. Built-in groups are found by `Code`; facts reading an item find it by label and drop off if it's gone.
- The "+ Add …" reveal is shared: `data-reveal="{box id}"` (`startReveals`).

**Files:** `Pages/ServicePages/` (`ProShop`, `Lessons`, `Parties` `.cshtml(.cs)`, `Services/PriceGroups.cs`, `Services/GroupSection.cs`), `Pages/Shared/Public/_GroupSection.cshtml`, `_GroupPhotos.cshtml`, `_ProGrid.cshtml`, `Pages/Admin/ProShop/Group.cshtml(.cs)`, `Scripts/admin/form-fields.ts`

## 37. Our Pros: a list and a page per row from staff markdown
- `ProCards.ActiveAsync` is the one public load (active, not deleted, with a Bio); the booking dialog lists every enabled pro regardless.
- `ProBio.For` splits the Bio at each `#` into sections rendered through `StaffText`.

**Files:** `Pages/Pros/Index.cshtml(.cs)`, `Pro.cshtml(.cs)`, `Pages/Pros/Services/ProCards.cs`, `ProBio.cs`, `ProProfile.cs`, `Pages/Shared/Models/ProCard.cs`, `Pages/Shared/Public/_ProRows.cshtml`, `_ProProfile.cshtml`, `_BioSections.cshtml`, `_ProGrid.cshtml`, `_ProSilhouette.cshtml`, `Pages/Admin/PublicPage.cs` (`Pro`)

## 38. Events: dated rows, year pages and the photo viewer
- `EventList.LoadAsync` is the one load; `EventList.For` makes each `Dated` row, and builders turn those into views. One page serves `/events/{slug}/{year:int?}`.
- Photo viewer: `_PhotoViewer` writes galleries as JSON once; any `data-photo-viewer="{key}"` button with `data-index` opens it.
- Event times have one writer, `EventDates.Times`.

**Files:** `Pages/Events/Index.cshtml(.cs)`, `Event.cshtml(.cs)`, `Pages/Events/Services/` (`EventList.cs`, `EventWhen.cs`, `EventTile.cs`, `EventAlbum.cs`, `EventBand.cs`, `PreviousYears.cs`, `EventCourt.cs`), `Pages/Shared/Models/PhotoViewer.cs`, `Pages/Shared/Public/_EventTiles.cshtml`, `_EventList.cshtml`, `_PhotoShot.cshtml`, `_PhotoViewer.cshtml`, `Scripts/rtc/photo-viewer.ts`, `event-list.ts`, `Pages/Admin/Events/Services/EventDates.cs`

## 39. Admin footer and View Site Page
- A page with a public counterpart sets `ViewData[ PublicPage.ViewDataKey ]` to an app-relative path through the `PublicPage` rules; without it, no View Site Page.

**Files:** `Pages/Admin/PublicPage.cs`, `Pages/Shared/_AdminLayout.cshtml` (footer), `wwwroot/css/admin.css` (`.admin-footer`)

## 40. Bookings: tables, the public projection and sample data
- A `BookingSegment` writes one `BookingSlot` per half hour (`FillSlots`), unique on court, date and slot, so the database refuses a double booking. Anything that frees a court deletes its slots.
- Public pages read bookings only through `PublicBookingView.ListAsync`; staff screens query the tables.
- Importer extras sit behind `Import:Data`: `Sample` (made-up members and bookings, with a fixed random seed), `Programs` (every Indoor program scheduled for the current season by Schedule Session) or `None` (the default, and production). The Import Database task asks which.

**Files:** `Data/Models/Booking.cs`, `BookingSegment.cs`, `BookingPlayer.cs`, `BookingSeries.cs`, `BookingAudit.cs`, `Member.cs`, `Pages/Courts/Services/PublicBookingView.cs`, `CourtDay.cs`, `tools/Rtc.Import/Tables/MemberSeed.cs`, `SampleBookingImport.cs`

## 41. Court Availability: a public page that refreshes itself
- Route `/courts/{site:adminsite}/{view?}`; another day is `?date=`. Views are route segments, not query strings.
- The shared poll (`poll.ts`) calls the named `Refresh` handler for JSON and redraws in place; script templates mirror the partials and are marked so both change together. A part with an open menu isn't redrawn.
- With an optional regex route value, leave it out of route values rather than passing null.

**Files:** `Pages/Courts/Index.cshtml(.cs)`, `Pages/Courts/Services/` (`Availability.cs`, `OpenTimes.cs`, `WeekStrip.cs`, `CourtSchedule.cs`), `Pages/Shared/Public/_WeekStrip.cshtml`, `_AvailLines.cshtml`, `_OpenTimes.cshtml`, `_CourtSchedule.cshtml`, `_DatePicker.cshtml`, `Pages/Shared/Models/DatePicker.cs`, `Scripts/rtc/court-refresh.ts`, `court-pager.ts`, `Scripts/shared/date-picker.ts`, `wwwroot/css/open-times.css`, `court-schedule.css`

## 42. Staff features on a public page
- Same page and URL; `Staff` comes from the Bookings policy. Staff wording from `StaffBookings`, public from `PublicBookingView`, both as `CourtSchedule.Item`.
- An in-place one-field change (Payment Needed) posts small JSON, answers 204/400/403/404 with no body, then calls `refreshCourts()` rather than patching the page. CSS-only icons are SVG files drawn with `mask`.

**Files:** `Configuration/RtcOptions.cs`, `Pages/Courts/Index.cshtml(.cs)`, `Pages/Courts/Services/StaffBookings.cs`, `PaymentNeeded.cs`, `Pages/Courts/_PaymentNeeded.cshtml`, `Scripts/rtc/payment-needed.ts`

## 43. Booking dialog: a JSON save with a server confirm
- Named handlers, each refusing without the policy (bare 403); POSTs carry `RequestVerificationToken`. The dialog fetches the day fresh each time it opens.
- One save, three answers: `Problem`, `Check` (confirm and resend with `Confirmed`) or `Saved`/`Moved`. The server repeats every client check. Checks and inserts run in one transaction; a slot-index `DbUpdateException` becomes "someone else just booked".
- Edits delete old slots and segments before adding new ones and update players in place. Deletes are hard through `BookingAudits.RemoveAsync` with one `BookingAudit` row. A series is one `Booking` per date with a `SeriesId`; scope is this one or this and following (`SaveFollowingAsync`). Drag-and-drop (`BookingMove`) rebuilds the dialog input and calls `SaveAsync`; mark draggables with a class, never a nullable `data-*`.
- A class booking stores real links plus the program's JSON keys (from `NextKey`); screens read names via `ProgramNames`. A schedule preview is a read-only slice of the real staff Full Schedule (`renderSchedulePreview`), never a separate grid. Schedule Session (Programs) follows the same save and conflict rules.

**Files:** `Pages/Courts/_BookingDialog.cshtml`, `Pages/Courts/Index.cshtml.cs`, `Pages/Courts/Services/` (`BookingDialog.cs`, `BookingMembers.cs`, `BookingSave.cs`, `BookingRepeat.cs`, `BookingClose.cs`, `BookingMove.cs`, `BookingAudits.cs`, `ProgramNames.cs`), `Scripts/rtc/booking-dialog.ts`, `court-refresh.ts`, `court-schedule.ts`, `court-drag.ts`, `wwwroot/css/booking-dialog.css`; Schedule Session: `Pages/Admin/Programs/Index.cshtml.cs`, `Pages/Admin/Programs/Services/AutoSchedule.cs`, `_AutoSchedule.cshtml`, `_AutoScheduleAvailability.cshtml`, `Scripts/admin/program-auto-schedule.ts`

## 44. Photo focus (Crop)
- `MediaFile.Focus` (percent from top, null = view default) is applied only when set (`PhotoFocus.Style`); every cropped view's photo record carries `Focus`.
- A single-image field adds `_CropField` after its picker with an Input `Crop` validated by `PhotoFocus.IsStep`; save through `MediaCrop.SetAsync` and sync drafts after. Replacing the image clears the Crop.

**Files:** `Pages/Shared/Models/PhotoFocus.cs`, `Pages/Admin/Models/CropField.cs`, `Pages/Shared/_CropField.cshtml`, `Scripts/admin/crop-field.ts`, `Pages/Admin/Media/Services/MediaCrop.cs`, `Pages/Admin/Pros/Pro.cshtml.cs`, `Pages/Admin/Events/Models/OccurrenceFields.cs`, `Pages/Admin/WhatsNew/Item.cshtml.cs`

## 45. Court display: a full-screen page drawn from JSON
- A page that fits itself to the screen is drawn by script from JSON (initial and `Refresh` every 2 minutes), not server HTML with mirrored templates.
- `PublicBookingView` plus reservation and private lesson players' names, behind the Bookings policy; the clock is the club's server time. `?date=`/`?at=` previews.

**Files:** `Pages/Courts/Display.cshtml(.cs)`, `Pages/Courts/Services/CourtDisplay.cs`, `Scripts/court-display.ts`

## 46. Seasons & Hours: live rows on a drafted page, bookings left outside hours
- A drafted section page that also edits live rows opens them with `db.OpenLive()`, lists that editor in `SiteSections.LivePages`, and names its live handlers so the checklist ignores them.
- A kind picked up front passes `?kind=` and never changes. `OutsideHours` lists bookings a change strands; Book Again reuses the booking dialog in reschedule mode, and replacement and cancellation share one transaction.
- `data-confirm-strong` gives a confirm a bold lead.

**Files:** `Pages/Admin/Seasons/` (`Index`, `Season`, `ScheduleException` `.cshtml(.cs)`, `_OutsideHoursTable.cshtml`, `Models/OutsideTable.cs`, `Models/WeeklyHours.cs`, `Services/OutsideHours.cs`), `Pages/Admin/Services/SiteSections.cs`, `Pages/Courts/Services/CloseNow.cs`, `BookingDialog.cs`, `Scripts/admin/reschedule.ts`, `Scripts/rtc/booking-dialog.ts`, `Pages/Home/Services/ScheduleAlerts.cs`, `Pages/Shared/_ScheduleAlert.cshtml`, `Scripts/shared/banner.ts`, `Scripts/admin/confirm.ts`

## 47. Member management and Guest Audit
- `Member` is the person; a `Membership` row is membership at one site (none = Guest there). Reports and booking snapshots use the booking-time flag.
- Full membership and merge support are enabled in `MemberFeatures`. Member forms post the mode they were drawn in so a form rendered in simple mode still saves correctly.
- Guest merge moves every reference in one transaction and deletes the duplicate; only a person with no membership merges into one with. Links into a person carry a `returnUrl` that `MemberModel.BackUrlFor` accepts only for Members or Guest Audit.
- A PCT group can't save with a member lacking that site's membership, and a membership can't be removed while its person is in that site's PCT group.

**Files:** `Pages/Admin/Members/` (`Index`, `Member`, `Merge` `.cshtml(.cs)`, `_Activity.cshtml`, `Services/MemberSearch.cs`), `Pages/Admin/Reports/GuestAudit.cshtml(.cs)`, `Pages/Admin/Reports/Services/GuestAudit.cs`, `Configuration/MemberFeatures.cs`, `Scripts/admin/member-forms.ts`, `Pages/Admin/PctGroups/Group.cshtml(.cs)`, `Scripts/admin/pct-members.ts`

## 48. Member bookings: a wrapper over the staff save
- A member's save, move, cancel, join and leave go through `MemberBooking`, which checks what only members are held to (membership at the site, booking window, active limit, players found as site members, earliest start, owning or playing on the booking), builds the staff `BookingSave.Input` itself (type Reservation, rates the staff default would pick, Desk Notes and staff-set promotions kept) and calls the same `BookingSave.SaveAsync`, `BookingMove` and `DeleteAsync`. The member never sends a rate, a payment or a type.
- What a member sees is trimmed on the server: `DialogAsync` and the member search blank other players' emails and No Charge, and `ForMember` cuts Booking Saved and the email down to the member's own rate line. Never rely on the script to hide them.
- One page serves staff and members: `CourtsModel.Member` is set only for a member; a person who is also staff keeps staff rights and gets only `Mine` (My Bookings) from their member record. Claims: `User.MemberId()` and `IsStaff()`.
- Removing a player (drop-in leave, Remove Me, Record Who Showed Up) takes `BookingAudits.ChargesOf` before the change and adds `ChargeReduced` after.
- One poll for the page (`Scripts/shared/poll.ts`) drives the court refresh and the staff alerts; an alert's seen key is the booking id plus its last change, kept per browser in localStorage.

**Files:** `Pages/Courts/Services/MemberBooking.cs`, `MemberBookings.cs`, `MemberNotices.cs`, `BookingAudits.cs`, `Pages/Account/Services/MemberPrincipal.cs`, `Pages/Account/Login.cshtml.cs`, `Pages/Courts/Index.cshtml(.cs)`, `_MyBookings.cshtml`, `Scripts/rtc/my-bookings.ts`, `drop-in-attend.ts`, `Scripts/shared/poll.ts`, `member-alerts.ts`

## 49. A log grid whose rows save themselves
- Unlike pattern 22's editors, where rows wait for the page's Save, each row of a staff log saves on its own. The grid is server-rendered and paged; `log-grid.ts` puts the page's one editor into the row with `startRowEditor`, posts JSON and reloads. The leave guard holds while a row is open. When some rows allow fewer edits than others (a logged class: only minutes and note), the row's `data-log-kind` picks which `data-log-kinds` parts show, and `data-log-copy` repeats the values that can't change.
- **Values turn into inputs in place.** The table has fixed column widths and the editor (`admin-log-edit-cols`) repeats them, so each input's text starts exactly where the value did, all on the first text line. Cancel and Save are on a second line at the right, and the note runs over Processed. Labels are only for screen readers, except on cards.
- **Cards, not sideways scrolling** (Terry, 2026-12-22): where the columns no longer fit, each row becomes a card: title "Date, time, 20m of 45m (0.3h)", then Staff and Processed, Class, and Note when there is one; two columns on a phone, four from 576px. `_LogStyles.cshtml` takes the page's breakpoint and links `log-table.css` above it and `log-cards.css` below: 768 for both Desk pages and Employees Teaching, 992 for Employees Stringing, 1200 for Accounting Teaching and Stringing.
- `/admin/employees` lists the logs with This Week, Last Week (Monday to Sunday) and Not Processed; the crumbs lead back to it, so the logs have no tabs.
- **Every save checks everything.** The server reads the raw typed text and returns a `LogProblem` (field, message) for each problem; `shared/problems.ts` lists them together and marks the fields. The script checks nothing itself, so there is one set of rules.
- The person always comes from the sign-in (`DeskLog.Person.From`), and rows are found by id and email, so another person's id is a 404. `ProcessedAt` is a concurrency check: a row accounting processed after the page loaded still refuses an edit or delete.
- The same dialog (`_DeskShiftDialog`) serves the public Staff Menu, where it says what was saved, and the grid, where the page reloads with the message. It asks the server for the rounded time each time it opens and sends that time back.
- **Escape** cancels the open row wherever the focus is, here and in every `startRowEditor` grid (Program Levels and Sessions; `program-rows.ts`). An open menu, picker, calendar or dialog (`openAbove`) takes it first. Classes Taught puts typed minutes back before Escape closes the dialog; Media leaves selecting.
- **Racquets Strung's row** has the hybrid string and its tension on the second line. Its Add opens `_StrungDialog`, as Teaching's opens `_ClassesTaughtDialog`; Desk Hours and Other Teaching add in the grid.
- **Staff log filter** (`LogPageModel`, `_LogFilterFields`, `log-filter.ts`), on the accounting reports and each person's own logs: Period and Include Processed. `FilterUrl` carries `shown`, when Show was clicked, and rows processed since then stay listed; the script puts that URL in the address bar, so build every link and post on these pages with `FilterUrl`. Show is off until a filter changes or a listed row has been processed.
- **Accounting reports** (`ReportModel<T>`, `report.ts`) reuse the same row editors with a Staff column (`LogEditor.Staff`). A check posts, then the page's `data-report-live` parts are refetched. Make All Processed sends a stamp of the rows shown and refuses when any changed. The Staff filter is a `<select multiple data-picker>`: each click turns a name on or off, and `data-picker-many="Employees"` makes the button read "3 Employees" past one. Every row's menu has Edit, then Mark or Clear Processed (`RowMenu.ScriptAction`, which works the row's check), then Delete, off while processed; an item that's off gives its reason on hover, and a desk shift with no Time Out also shows "Shift still open" under it. A private lesson has Open Booking (`?booking=id` on the court schedule opens the dialog, in a new tab) instead of Delete. It has a saved row only while processed: its editor's button is Save As Processed, and clearing deletes the row, with a confirm when that loses edits or the booking is gone (`Loses`; the server refuses an unconfirmed clear).
- **Pickers in a row** (Racquets Strung): the editor's `select[data-picker]` fields are `data-field`s like any input. A row value that isn't an option (a typed name) is added by `log-grid.ts`, labelled by the row's `{field}Text` value. `data-picker-source="url"` makes a picker search the server with `?q=` instead of filtering its own options.
- A dashboard row with its own pages, in no site's area (Reports, Employees, Accounting), is a `SiteSections` section the layout knows by `ownSection`.

**Files:** `Pages/Admin/Accounting/`, `Scripts/admin/report.ts`, `Pages/Admin/Employees/` (`_DeskEditor.cshtml`, `_TeachingEditor.cshtml`, `_StringingEditor.cshtml`, `LogEditor.cs`, `Desk.cshtml(.cs)`, `Teaching.cshtml(.cs)`, `Stringing.cshtml(.cs)`, `_Processed.cshtml`, `Services/StaffLog.cs`, `DeskLog.cs`, `TeachingLog.cs`, `StringingLog.cs`, `TypedTime.cs`, `TypedMinutes.cs`, `LogProblem.cs`), `Pages/Shared/_DeskShiftDialog.cshtml`, `_ClassesTaughtDialog.cshtml`, `_StrungDialog.cshtml`, `Scripts/admin/log-grid.ts`, `Scripts/shared/desk-shift.ts`, `classes-taught.ts`, `strung.ts`, `picker.ts`, `problems.ts`, `Pages/Admin/Employees/_LogStyles.cshtml`, `wwwroot/css/staff-hours.css`, `log-table.css`, `log-cards.css`

## Developer setup- F5 in VS Code: **User Site** or **Admin Dashboard** (Chrome or Edge; builds through `debug Rtc.Web`, serves `http://localhost:5064`), or **Rtc.Import**. Details in `.vscode/dev-notes.md`.
