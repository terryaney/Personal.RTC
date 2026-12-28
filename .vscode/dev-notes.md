# RTC dev notes

## Reset the database and import the data
The importer always starts from nothing. It deletes `rtc.db` and `media/`, recreates the schema from the model, then imports everything.

1. Stop Rtc.Web first, or Windows may refuse to delete the open `rtc.db`.
2. For the confirmed schedule, run the **Import Database** task and choose **Programs and Staff** and **Local**, or run this from the repo root:
     ```powershell
     dotnet run --project tools/Rtc.Import -- --Import:Data=Programs
     ```
3. Read the report: `C:\BTR.Databases\RTC\import-report.md`.

Notes:
- The data folder is `Rtc:DataPath` in `tools/Rtc.Import/appsettings.json` and `src/appsettings.Development.json`, currently `C:\BTR.Databases\RTC`. The two settings must match.
- The sources are `Import:*` in `tools/Rtc.Import/appsettings.json`: `.vscode\rtcsettings.json` and the old site's Pages, documents and img folders.
- `keys/` in the data folder is left alone, so you stay signed in.
- Admin edits and History rows are lost on every reset. There are no migrations until the schema freezes.

## Checkpoint the local database
Stop Rtc.Web and close any database viewers, then run **Checkpoint Local Database** from **Tasks: Run Task**. It uses `sqlite3` on `PATH` to flush the WAL for `C:\BTR.Databases\RTC\rtc.db` without deleting data or changing journal mode. SQLite normally removes the `-wal` and `-shm` files when the last connection closes.

## Don't delete `rtc.db` by hand
Rtc.Web doesn't create the database, so without `rtc.db` it has nothing to open. Run the importer instead.

## Claude and your F5 (2026-11-18, until Terry removes it)
When Claude needs to build or re-import and your F5 has `bin` or `rtc.db` locked, Claude stops the Rtc.Web debug process itself and says so.

## Running the site
- F5 **User Site** (opens `/`) or **Admin Dashboard** (opens `/admin`), each in Chrome or Edge. It runs on port 5064 in a new browser window, and stopping the debugger closes that window.
- Claude's browser preview uses port 5065 (`.claude/launch.json`), so the two never fight over 5064. If F5 says "address already in use", something else still holds 5064.
- Prototypes open by double-clicking them. Claude's browser can't load their relative CSS from `file://`, so it serves the repo with the `prototypes` configuration (Python, port 5070).

## Signing in locally
- Open `/admin` (`/login` is unlisted). Staff are listed in `Rtc:Staff` in `appsettings.Development.json`.
- With the debugger attached (F5), the sign-in email and its code are written to the Debug Console. Without a debugger, the code isn't shown anywhere.

## Publishing
While publishing, copy `deploy/app_offline.htm` into the site's root folder on the server; IIS shows it (with a 503) to every visitor and refreshes it every 15 seconds. Delete it when the publish is done. Its phone numbers are typed in, so edit it if one changes. It stays out of `src/` so a publish never ships it.

To checkpoint the deployed database, copy [checkpoint-database.ps1](../deploy/checkpoint-database.ps1) to the server and make sure `sqlite3` is on `PATH`. Stop the RTC IIS app pool and close any database viewers. From the folder containing `rtc.db`, run `.\checkpoint-database.ps1` if the script is there too, or invoke the script by its full path. Use `-Database 'C:\Path\To\rtc.db'` to target a different file. Then start the app pool again.
