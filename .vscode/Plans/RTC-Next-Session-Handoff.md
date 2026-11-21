# Next session: TypeScript, then back to RTC-08's pending approvals

Continue RTC in C:\BTR\OpenSource\RTC on main. Don't branch, and don't commit until I say so. Read RTC-00, RTC-02, RTC-05 (patterns 14, 15, 18 and 19), RTC-07 and RTC-08 first.

**Uncommitted (I staged an earlier part; review before committing):**
- **What's New** (renamed back from Club Updates, `/admin/club/whats-new`): `src/Pages/Admin/WhatsNew/` (the list with Visibility chips, normal and event update editors, Banner and Feature settings pages with switches, the live What's New preview), `Infrastructure/WhatsNewBuilder.cs`, `Shared/_WhatsNew.cshtml`, `Shared/_WhatsNewCard.cshtml`, `css/whats-new.css`, `Update.BannerLinkText` and `Update.IsDeleted`, and `UpdateImport.cs` (banner, event updates, a mock image).
- **Media:** `/media` served from `{DataPath}/media` with revalidation (`UseRtcMedia`), `Infrastructure/MediaLibrary.cs`, and the Image picker on both update editors (searchable, file name with the caption muted under it, server search for images the first 10 leave out).
- **Global admin:** breadcrumbs, nested History routes, rows open on click, the row menu (extra links, Remove Update / Remove Promotion), the icon sprite, switches, success alerts with an X that close after 5 seconds, dimmer placeholders, solid grey Cancel, pickers (navy dot, search box, second line, server search), the Back-button guard modal, and the Link Url help popover.
- **Plans:** RTC-03, RTC-07 and RTC-08. RTC-08 item 1 describes the whole What's New rework (the rework plan file is deleted); items 3 and 5 are updated.
- My F5 may be running; you may stop it to build. The preview pane is signed out, so ask me to sign in there before browser checks.

**First, switch the admin JavaScript to TypeScript (Terry, 2026-11-20):**
- `Microsoft.TypeScript.MSBuild` compiles the `.ts` sources on `dotnet build` into `wwwroot/js`: no npm, no bundler.
- Split `wwwroot/js/admin.js` (816 lines) into ES modules by feature: picker, row sorting, row menu and row click, confirm dialog, unsaved-changes guard (with Back), staff text preview, What's New preview, image field, switches, and alerts, tooltips and popovers. Load them with `<script type="module">`.
- Strict mode. Bootstrap's types come from a small local `.d.ts` for the parts used, since there's no npm.
- Ask me before deciding whether the compiled JavaScript is committed or treated as build output.
- Nothing may behave differently: re-run the checks for every piece above, at desktop and phone width, in dark mode and from the keyboard.
- Record it in RTC-02 (front end: replaces "No build step") and RTC-05 (the static files rule).

**Then a global UI pattern to discuss:** the Text and Preview controls on the pages that have them (Page Text, What's New and its event updates, and the staff text editors still to come). I'll explain what I want; don't change them before then.

**Then, before answering RTC-08:** I have a couple of new patterns to discuss first. The rework replaced RTC-08 item 1's event-update proposal and its one-banner rule.

**Then RTC-08's "Waiting on you" items:**
1. What's New, including the rework and the image picker.
2. The Home Page section questions (Featured, Banner, Banner title, Banner Link Text, no banner).
3. The global admin changes, including the row menu, pickers and the Back-button guard.
4. Claude's decisions.
5. Media management, to discuss (I have ideas: a media page, folder and route patterns, tagging, and picker search over that metadata).

**Once approved:**
- Record the patterns in RTC-05 and RTC-03:
  - Under pattern 14: breadcrumbs, row click, the row menu (it replaces pattern 15's "row actions stay buttons" and the Row buttons rule), nested History routes, the picker changes, switches and alerts.
  - The banner import rule.
  - What's New under pattern 18.
  - RTC-03 Media: `/media` revalidates instead of "long cache headers".
  - RTC-07: `Update.ImagePath` now used; still no media table.
- Clear RTC-08 into the decision logs (RTC-00 review cycle).

**Next from Claude:** events, then programs, on pattern 18.
