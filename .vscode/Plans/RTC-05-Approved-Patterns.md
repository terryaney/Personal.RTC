# RTC approved patterns

Each entry is a pattern Terry has reviewed and approved (RTC-00, "How the code gets built"). Later work follows these exactly; anything that needs to differ is asked about first.

## 1. Solution skeleton and data model (approved 2026-11-16)
**What:** `Rtc.slnx` with `src/Rtc.Web` (.NET 10 Razor Pages) and `tools/Rtc.Import` (console). `RtcDbContext` holds every Phase 1 table from RTC-07.

**Example files:** `src/Rtc.Web/Program.cs`, `src/Rtc.Web/Infrastructure/RtcServiceCollectionExtensions.cs`, `src/Rtc.Web/Data/RtcDbContext.cs`, `src/Rtc.Web/Data/MembershipDue.cs`

**Decisions:**
- No data layer. `Data/` holds only `RtcDbContext` and one file per entity; pages inject the context and query it directly.
- `AddRtcData()` is the one place that binds `Rtc` options and registers the context, so the web app and the importer always open the same database. Startup fails if `Rtc:DataPath` is empty.
- The database is `{Rtc:DataPath}/rtc.db`. Development uses `C:\BTR.Databases\RTC`.
- Table name = class name, singular, set by one loop in `OnModelCreating`. `DbSet`s are plural.
- Columns exactly as the RTC-07 diagrams list them. Optional text is `string?`, required text is `required string`.
- Enums only where the code branches on the value; stored as text through `ConfigureConventions`. Other value lists stay strings.
- Each child has a reference to its parent (`MembershipDue.Site`); parents have no child collections.
- JSON columns are records mapped with `ComplexCollection(...).ToJson()`. EF can't map a list of lists, so a nested list gets a wrapper record (`TimetableCell.Times`).
- `Program` is `SiteProgram` (table and class), so it never clashes with the startup `Program` class.
- No Camelot Core reference yet; nothing needed so far. Email uses RTC's own `IEmailSender`, with `LogEmailSender` registered until a provider is chosen. It logs at Debug, which only Development turns on for that namespace.
- No EF migrations: the importer drops and recreates the database until the schema freezes.

## 2. Importer, one table (approved 2026-11-16)
**What:** `tools/Rtc.Import` imports one destination table per step and writes `{Rtc:DataPath}/import-report.md`. It's a one-time tool, run only before go-live, and deleted after cutover.

**Example files:** `tools/Rtc.Import/Tables/MembershipDueImport.cs`, `tools/Rtc.Import/Importer.cs`, `tools/Rtc.Import/Source/RtcSettings.cs`, `tools/Rtc.Import/Report/ImportReport.cs`

**Decisions:**
- Same host setup as the web app (config, DI, logging, `AddRtcData()`). Settings live in the importer's own `appsettings.json` (`Rtc:DataPath`, `Import:SourcePath`) and can be overridden on the command line.
- Run order in `Importer.RunAsync`: load source, drop and create the database, seed sites, run each table step, one `SaveChanges`, write the report.
- `Source/RtcSettings.cs` mirrors the shape of `rtcsettings.json` as records, holding only what has been imported so far. It grows one table at a time and is never "improved": all cleanup happens in the table step.
- One static class per destination table in `Tables/`: `XxxImport.Import( source, sites, db, report )`. Rows link through navigation properties (`Site = sites.Indoor`), so no Ids are needed before saving.
- Shared parsing goes in `Parse` (e.g. `Parse.Cents`). A value that doesn't parse is reported and its row skipped, never guessed silently.
- Each step reports through `report.Table( name, sourceRows, columns… )`: one line per imported row, plus **Moved** (a source value stored elsewhere, e.g. Guest Fee → `Site.GuestFeeCents`), **Guesses** and **Not parsed**. Guesses and Not parsed count as flagged and must be cleared before sign-off.
- `Sort` follows source order, starting at 1 per site.
- Rerunning gives the same database.

## Developer setup
- F5 in VS Code: **Rtc.Web** (builds, starts on `http://localhost:5064`, opens the browser) and **Rtc.Import** (builds, runs the import). Both use the `build` task in `.vscode/tasks.json`.
