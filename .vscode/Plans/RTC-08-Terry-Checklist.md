# RTC: what Terry owes

Refreshed 2026-11-18. This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle").

**Last review's answers (2026-11-17 pass) were recorded in:** RTC-05 patterns 13 (sign-in), 14 (admin form and history), 15 (court rates and list editor), 16 (code structure and style) and the importer extensions under pattern 12; RTC-00 decisions (front end, branches, next pattern, club review, email provider last, kat-frontend-design); RTC-02 (folder layout, LibMan, email in Phase 5); RTC-03 (403, last save wins, narrow screens, staff help later, Guest Fee and Booking Window stay); RTC-04 (bookings: first save wins; no automatic rate split, prototype a manual Split); RTC-06 (import signed off); RTC-07 decision log (Big Dogs text, APD Cost line from price, Senior Doubles accepted). New: [RTC-09](RTC-09-Data-To-Confirm.md), your list of imported data to confirm, and [RTC-10](RTC-10-Club-Questions.md), the short document for the club staff.

## 1. Review the code again (your request)
Everything below is uncommitted on `main`, ready for your second look.
- **`main` is back:** it was fast-forwarded to your "Code Review Preferences" commit and we're on it. The old branch `rtc-phase2-admin` still exists (same commit); delete it, or leave it? →
- **`src/` flattened:** the web project now sits directly in `src/` (`src/Rtc.Web.csproj`, `src/Pages/…`). Updated: the importer's project reference, `.vscode/launch.json`, `tasks.json`, `.claude/launch.json`, `dev-notes.md` and the LINQPad scripts in `.vscode/Verify`. Nothing else was planned for `src/`; the importer stays in `tools/`.
- **JSON schema:** `src/Configuration/rtc-schema.json`, built like Nexgen's `mykeep-schema.json` but on the standard `https://json.schemastore.org/appsettings.json` base (no Camelot schema here). It covers `Rtc` (`DataPath`, `Staff` with `Role` limited to Staff/Admin) and the importer's `Import` section. All three `appsettings*.json` name it in `$schema`; it isn't published.
- **Your style, applied to every C# file under `src/`:** single-line guards, closing `)`/`]`/`}` on their own line, blank lines between steps (RTC-05 pattern 16 has the rules and examples). Biggest diffs: `History/Index.cshtml.cs`, `CourtDetails/Rate.cshtml.cs` and `Index.cshtml.cs`, `Login.cshtml.cs`, `SignInCodes.cs`, `StaffPrincipal.cs`, `RtcServiceCollectionExtensions.cs`.
- **Build fix:** your `ImageResizer` namespace move broke the importer's build (`PhotoImport` lost its `using`). The importer's `GlobalUsings.cs` now also has `Rtc.Web.Infrastructure`.
- **`…` menu instead of the hamburger (your second request):** below `md` the top bar shows a `…` button (white dots on Club Blue, light border, green on hover and while open) that opens a KCC-style menu: the site's name as a header, its sections with a green check on the current one, a divider, your name as a header, then Sign out. The sub-nav keeps the current section's name with View History. One note on "popover": KCC's menus are Bootstrap **dropdowns** restyled (`kcc-head-menu`), not Bootstrap popovers, so this uses a dropdown too; Bootstrap handles the keyboard, Escape and clicking outside. The navbar no longer forces Bootstrap's dark theme, so the menu takes the page's theme. Only the simple version is built; RTC-01 and pattern 14 name KCC (`kcc.components.scss`, `picker.ts`) as the direction for sub-menus, filters and pickers.
- **Cancel next to every Save:** a shared `_FormButtons` partial (Save, Cancel, the error alert) on Site Details, Membership, Court Details and the rate editor. Cancel goes to the dashboard from a top-level page and to Court Details from a rate. With unsaved changes it asks "Leave Without Saving?" first, like any other link. Say if Cancel should skip that question.
- **Tables on phones (you said yes):** built as proposed, after KCC's Releases page: below `md` each row is a block in the same card, the first cell as a bold title, the others two to a line with a small label above each value (`data-label`), empty cells hidden, buttons along the bottom. Applied to the dashboard, the rates list and the History cards.
- **Your `?? throw` edit in `ImageResizer`:** added to pattern 16 (a `?? throw` stays on its assignment's line); no other file had one split.
- Checked at 375px and desktop, from a scratch build because your F5 had `bin` locked: menu, cards, Save/Cancel and the leave prompt; no sideways scroll; desktop unchanged.

- [X] Approve, or say what to change →

## 2. Question (a change to pattern 14; nothing built until you answer)
- [X] **History field labels ("Yes, but how?"):** History stores column names, not labels, and would look up the label when the page is shown, from the form's `[Display(Name = …)]` on the page's Input class. So a label you rename later shows its new name on old cards too, and nothing stored changes. Where an Input property's name differs from the column (`Hourly` → `HourlyCents`, `ProcessingFee` → `MembershipProcessingFeeCents`), the property gets a `[Column( nameof( CourtRate.HourlyCents ) )]`-style attribute naming its column. A column no form edits any more keeps its code name. Build it this way? (→ RTC-05 pattern 14) → Y

## 3. Decisions made to keep moving (change any you disagree with)
- [X] **Rate windows (your question on pattern 15):** they never hide a rate from the booking picker or block a save; they only pick the default. If windows overlap, the first rate in admin order wins; if none covers the start, the default is Court Time. The Court Details help page will explain this. (→ RTC-04) → Y
- [X] **One menu, not two:** the section links, your name and Sign out share the one `…` menu on phones. On desktop, name and Sign out stay in the top bar and the sections in the sub-nav. (→ RTC-05 pattern 14) → Y
- [X] **Row actions stay buttons:** a rate's ↑ ↓ Edit Delete stay as buttons (along the bottom of its card on phones) rather than moving into a per-row `…` menu like KCC's rows. Say if you want the row menu. (→ RTC-05 pattern 14) → Y
- [X] **Importer not restyled:** your style was applied to the site (`src/`) only. `tools/Rtc.Import` is deleted after cutover, so it keeps its old layout unless you want it too. (→ RTC-05 pattern 16) → Y
- [X] **Next work:** the plain forms first (your "no preference"): Membership Dues on the Membership page, as a pattern 15 list editor (no new pattern). Price lists come after; their "drag to reorder" and "rename a group in place" (RTC-03) would be new, so they'll come as questions first. (→ RTC-00) → Y

## 4. Your questions, answered
- **How does the rate editor decide which fields show?** By the rate's built-in `Kind` (Court Time, Prime-Time, PCT, No Charge, Custom, Promotion), not its Key. `Rate.cshtml.cs` has `HasHourly`, `HasWindows`, `IsPromotion` and `HasAvailability`; the page shows a section only when its flag is true, and the save only writes those fields. Staff can't change a rate's Kind. (RTC-05 pattern 15)
- **"Last Updated counts every history row":** my wording was wrong. It shows the date and person of the latest save on any of the site's rows (the site and its rates), not a count. Pattern 14 now says that.
- **Is LibMan still best practice?** Yes for this site: Microsoft still documents it for ASP.NET Core and maintains it, and it's meant for exactly this (a few client files, no npm, no build step). It isn't a package manager; if we ever needed npm-style tooling, npm would replace it. Kept (RTC-00, RTC-02).

## 5. Commits waiting for your OK
Nothing is committed. Proposed, one per change:
1. Plans: RTC-08 answers recorded, patterns 13–16, RTC-09 and RTC-10.
2. Move the web project to `src/`, appsettings JSON schema, importer `GlobalUsings` fix.
3. Code style (pattern 16) applied to `src/`.
4. Admin: `…` menu on phones, Cancel next to Save, tables as cards on phones.
5. Importer: "Advanced through Big Dogs", Senior Doubles season accepted (report: 0 flags).

## Later (not blocking)
- Staff help pages, one per admin page, once the admin pages settle (RTC-03).
- Pro Shop and Birthday Parties photos: placed once those pages exist (RTC-07, 2026-11-16).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
