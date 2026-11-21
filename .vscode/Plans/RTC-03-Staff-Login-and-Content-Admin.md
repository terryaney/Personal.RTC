# RTC staff login and content admin

## Who signs in
- **Staff** are listed in appsettings, and nobody self-registers:
  ```json
  "Rtc": { "Staff": [
    { "Email": "manager@rochestertennis.com", "Name": "Manager", "Role": "Admin" },
    { "Email": "frontdesk@rochestertennis.com", "Name": "Front desk", "Role": "Staff" }
  ] }
  ```
- **Roles:**
  - `Admin` edits content and manages reservations.
  - `Staff` manages reservations only.
- The list is reloaded on change, so adding someone means an appsettings edit, with no redeploy.

## Login with an emailed code
1. The user goes to `/login` and enters their email. The public footer has a small "Staff sign in" link to it, as in the Court Lines prototype (2026-11-17, replacing the earlier "unlisted" rule), and any staff or admin page sends a signed-out user there.
2. If the email is on the list, the site generates a 6-digit code, stores only its hash in `IMemoryCache` (10-minute life, 5 attempts), and sends it through the email service.
3. The page always says "If that address is registered, we sent a code", so it never reveals who is on the list.
4. The user enters the code and gets a cookie sign-in with a 30-day sliding expiry and a `Role` claim. "Sign out" ends it.
5. The built-in rate limiter caps requests: 5 per address and 20 per IP per hour.
6. If the app pool recycles, any pending codes are lost and the user requests a new one. That's acceptable for a club site.
7. A signed-in user without the page's role gets a bare 403 with no page, until the public layout (and its 404 page) exists (2026-11-18).

Approved as RTC-05 pattern 13 (2026-11-18).

The email service is an interface in DI. **The provider is chosen in the last step before production** (RTC-00, 2026-11-18). Until it's chosen, a stub implementation is registered. With a debugger attached it writes the email, code included, to the Debug Console; otherwise it only logs that an email wasn't sent (2026-11-17). The real implementation, when chosen, is one of:
- SMTP with the club mailbox or any SMTP relay
- an HTTP service: Postmark, Resend or SendGrid

Either way, the sending domain needs SPF and DKIM set up. Staff can't sign in on staging or production until a provider is chosen.

## Admin rules
- **One plain form per content type.** No raw HTML and no JSON. Text boxes take markdown in a plain textarea with a live preview and no toolbar; the samples already in each field show staff how. Raw HTML is ignored when rendering.
- **Sites (2026-11-17):** the site is part of every site page's URL (`/admin/indoor/site-details`), and the last segment is the sub-nav title in kebab case, so a link or bookmark always opens the same site. There's no Indoor/Outdoor switch. The `/admin` dashboard has a table of site areas (Site Area, Last updated, **Manage**). A site page's sticky top bar reads "RTC Staff: {site name}" (e.g. "Indoor Site"), with a dashboard icon on its left. A sticky sub-nav lists that site's sections, with the page's action on the right (**View History**, or **Return to Edits** on the "Edit History" page). Pages have no title heading of their own under the two bars.
- **Club-wide content (2026-11-17):** Club Updates, events, pros, photos and documents get a **Rochester Tennis Connection** row, first in the dashboard's site-area table (Terry, 2026-11-20). Manage opens `/admin/club/…` with its own sub-nav, so every area works the same way; the top bar reads "RTC Staff: Rochester Tennis Connection". The row is added with the first club-wide page.
- **Unsaved changes (2026-11-17):** leaving a form with unsaved changes by any link, or by Sign out, asks first in a Bootstrap dialog: "Stay on this page" or "Leave without saving". A form shown again with errors counts as unsaved. Back, reload and closing the tab get the browser's own prompt.
- **Validation (2026-11-17):** each field has one rule message that says what a valid value is ("Enter a whole number from 1 to 60."), shown for any problem with it: blank, wrong format or out of range. The message doesn't repeat the label. A bad field gets a red border and a "!" icon before its message. A full-width red alert under Save says "Please review the N issues and try again." and lists each as "Label: message", linked to the field. After a failed save the page opens at Save and that alert.
- **Show from / until** dates on updates and events, so things appear and disappear on their own. The list shows each item's state: *Scheduled*, *Live* or *Expired*.
- **Preview before publish:** the form shows the public component (update item, event row and so on) as you type.
- **Undo:** every save writes a `ContentHistory` row of what it changed. "View History" lists the saves, each with **Restore this Change**, which asks for confirmation first.
- **Wording (2026-11-17):** labels and headers capitalize every word except articles. The browser tab title is "{page header} · {site} · RTC Staff".
- **Phone-friendly.** Admin pages are stock Bootstrap and work on a phone at the desk.
- **No number inputs (2026-11-17):** never `type="number"`. Numbers are text boxes with `inputmode` for the phone keypad, units as Bootstrap prefixes or suffixes (`$`, `%`, `days`; a suffixed box is right-aligned). `data-number` (money, percent, whole) blocks characters that don't fit as you type; the server checks again and reads numbers US-style.
- **Labels (2026-11-17):** a label doesn't repeat its page or section name. Where two fields on a page share a label, `[SummaryLabel]` gives the error list a fuller name.
- **History is per save (2026-11-17):** each save records only the fields it changed, before and after, and the page it was made on (`ContentHistory.PageTitle`). History lists that page's saves; **Restore this Change** puts back one save's Before values and nothing else, warning when a field has changed again since.
- **Narrow screens (2026-11-18):** below Bootstrap's `md` width the sub-nav's section links, the staff name and Sign out move into a `…` menu in the top bar (a styled Bootstrap dropdown like KAT Command Center's, not a hamburger); the sub-nav keeps the current section's name and its action button. Admin tables turn into stacked cards (RTC-05 pattern 14).
- **Data Value Key (2026-11-18):** a row's optional `Key` (the name staff text uses to show its value) is labelled **Data Value Key** on every form, not "Token Key".
- **Pickers (2026-11-18):** every drop-down list in admin (Charged on a due, Brochure on Site Details) is a picker styled like the `…` menu, not the browser's own list. Its placeholder ("Pick one") shows on the button but can't be chosen; an optional list (Brochure) has a "None" row instead (RTC-05 pattern 14).
- **Cancel (2026-11-18):** every form has **Cancel** next to Save. It goes back to the page's parent (a rate to Court Details), or to the dashboard from a top-level page.
- **Two people editing (2026-11-18):** the last save wins, with no conflict warning. Bookings are different: an overlapping booking is rejected when saved, so the first one wins (RTC-04).
- **Staff help (later, 2026-11-18):** each admin page will get a help page describing how its settings affect the site in different scenarios (e.g. what overlapping rate times do). Written once the admin pages settle.
- **Row buttons and reordering (Terry, 2026-11-18, with the price-list prototype):** rows reorder by dragging a grip on the left of the first cell (Alt+↑ / Alt+↓ from the keyboard), saved at once, replacing ↑ ↓ everywhere. Manage and Edit are outline primary and Delete outline danger, as text from `md` up and as a pencil or trash icon below it, still outlined. Add buttons stay text. Membership Dues and Court Rates switch when the price lists are built.
- **Lists of rows (2026-11-17, approved 2026-11-18 as RTC-05 pattern 15):** a list page shows the rows in an admin table with ↑ ↓ to reorder (now the grip, above), Edit and Delete (with a confirm), and an Add button above, below the parent page's own fields (2026-11-18); each row opens its own edit page. Rows that bookings or pages may point at are soft-deleted, so they leave the list but stay in the database. When other rows use the one being deleted, the confirm dialog says how many (e.g. a rate's upcoming bookings). A list inside a form (a rate's times) uses Add and Remove buttons on the page, with no reload.
- **Tables (2026-11-17):** admin listings use `admin-table-card` + `admin-table` (admin CSS only): a rounded card, bold column headers and soft row lines. Column sorting is added when asked for. History shows each saved version as its own card.

## Admin pages
Built for review (2026-11-16, re-organised 2026-11-17): `/admin` (dashboard with the site-area table); the `Site` columns on `/admin/{site}/site-details`, `/admin/{site}/membership` and `/admin/{site}/court-details` (dues, the markdown summary and the photo come with later patterns) and `/admin/{site}/history/{table}/{id}` with Restore. The table below predates the site segment: site content sits under `/admin/{site}/`. Club-wide pages sit under `/admin/club/` (see Admin rules).

Provisional. The pages are settled once the schema is approved and `RTCData.xlsx` has been reviewed (RTC-06), before Phase 2 goes far. Some may combine, e.g. one Facilities page for dues, prices, hours and schedules.

| Page | Edits | Notes |
|---|---|---|
| `/admin` | Dashboard | What's live now, what expires this week, what's scheduled, and the site-area table (Last updated, Manage) |
| `/admin/updates` | Club Updates (the public home page's What's New) | Title, label, text, optional image, show from/until, drag to reorder. **Built 2026-11-19 for review** as the first club page, renamed **Club Updates** (Terry, 2026-11-20): `/admin/club/club-updates` lists the updates (Update, Label, Shows: Live, Scheduled or Expired, Last Updated, Edit, Delete; grip to reorder); `/admin/club/club-updates/updates/{id}` edits one (Title, Label, Show From/Until, Event, then the **Home Page** section: Featured with Figure and Figure Note, Banner with Banner Text and Banner Link, then the Text editor of RTC-05 pattern 18; Home Page above Text, Terry 2026-11-20). The image upload waits for the upload pattern |
| `/admin/events` | Events | Dates, who, where, cost, entry-form upload |
| `/admin/programs` | Programs and schedules | Description and levels; per location: cost, registration, membership, sessions with date ranges, and a timetable grid editor (add or remove rows and columns, type in cells, like their spreadsheet) |
| `/admin/{site}/site-details`, `/membership`, `/court-details` | Site details, membership fees and dues, court rates | Built (2026-11-17), approved 2026-11-18 (RTC-05 patterns 14, 15). Membership Dues built 2026-11-18 as a pattern 15 list (`/membership/dues/{id}`), below the fees (Terry, 2026-11-18). A due's label field is **Membership** and its period field **Charged**, on the form and the list (Terry, 2026-11-18). Guest Fee stays on Membership and Public Booking Window in Court Details' Reservations section (2026-11-18). Court Details lists the site's `CourtRate` rows (add, edit, reorder, retire; `/court-details/rates/{id}`) and the reservation settings. Hours are edited in `/admin/hours` (RTC-04) |
| `/admin/prices` | Pro shop and other price lists | One page: each price group is a section with its rows. "Add group" and "Add item" (inside a group) on the same page; rename a group in place; drag to reorder groups and rows. Terry asked for a prototype before choosing between this and a version built from approved patterns only (2026-11-18). Superseded the same day by Terry's direction, prototyped in `Prototypes/admin-price-lists.html` and **approved** (Terry, 2026-11-18): a **Pro Shop** section at `/admin/{site}/pro-shop` lists the site's price groups (no service) in a table like the dashboard's (Price Group, Items, Last Updated, Manage, Delete) with Add Group above. Manage opens `/pro-shop/groups/{id}`: the group's Name and Data Value Key first (Save stays on the page, Cancel goes to Pro Shop), then its items as a pattern 15 list. Add Group shows only the fields and opens as the group's page after Save. Items edit at `/pro-shop/groups/{id}/items/{itemId}`, headed "Edit {group} Item", with no Group picker: items never move between groups. Last Updated is the latest save on the group or its items. Deleting a group confirms "The entire {group} group and its N items…". Rows reorder with the grip (RTC-05 pattern 15). **Built and approved 2026-11-18** (RTC-05 patterns 15 and 17), with Membership Dues and Court Rates switched to the grip and the new row buttons. Both sites get Pro Shop; Outdoor starts with no groups (Terry, 2026-11-18). History from a group or an item returns to the group's page. Reordering isn't recorded in History (Terry, 2026-11-18) |
| `/admin/lessons` | Private lessons, parties, birthdays | One page per service: its price groups and rows in the same layout as `/admin/prices`. The wording is in the page's code (Terry, 2026-11-19; staff-edited text is in RTC-11) |
| `/admin/page-text` | Editable copy blocks | The facility, home and about page text, one block at a time with preview. Settled (Terry, 2026-11-18): **Page Text** at `/admin/{site}/page-text` lists the site's blocks (Block, Shown On, Last Updated, Edit), with no Add, Delete or reorder. Edit opens `/admin/{site}/page-text/{block}`: a plain textarea with the live preview beside it from `lg` up and under it below; under the textarea a **Data Values** list (both sites, grouped, with a filter) shows each token name and current value with **Insert**, and a short **Formatting** list. Save, Cancel and View History as pattern 14. Club blocks (home, about) later at `/admin/club/page-text`. **Built 2026-11-18** (RTC-05 pattern 18) with one block, Indoor's Court Time; the editor is `/page-text/{id}`, and Save returns to the list. **Hidden 2026-11-19 (Terry):** page copy goes in the Razor pages, `PageBlocks` lists no blocks, so the section doesn't show (RTC-11) |
| `/admin/pros` | Pros | Photo, role, highlights, bio, active, order |
| `/admin/photos` | Club photos | Upload, caption, show on home, order |
| `/admin/documents` | PDFs | Upload or replace a brochure or entry form, keeping its URL |
| `/admin/photos/add` | Add a club photo | Phone-first: take a picture, add a caption, publish. Three taps |

## Media
- Uploads are checked by content sniffing: JPEG, PNG, WebP or PDF only, 15 MB maximum.
- Images are resized with SkiaSharp to a 2000px maximum plus a 600px thumbnail, and EXIF data (including GPS) is stripped.
- Files are stored as `media/{yyyy}/{FileName}`, with a `-2`, `-3`… suffix when the name is already used that year, so each stored file never changes and images can be served with long cache headers. `/documents/{FileName}` always serves the current file, so it gets a short cache.
- Replacing a document keeps its public URL (`/documents/Indoor_Brochure.pdf`), so printed and shared links keep working.
- **To settle in the schema review (RTC-06):** whether photos can be grouped to an event, so past events keep their photos and information, and which pages or carousels each photo may show on. The data supports an event archive from the start; a public page for past events comes later.

## Social, later
- Start with the club photo wall and carousel, fed from `/admin/photos`.
- Later options, to be researched against current docs when we get there:
  - the Instagram Graph API, which needs a Business or Creator account linked to a Facebook Page and a token refreshed about every 60 days
  - an embed widget service
- A cached server-side fetch would keep the page fast and private.

## Verification
- **Sign-in:** a known email gets a code; an unknown email shows the same message and sends nothing. A wrong code fails after 5 tries. The cookie survives a browser restart.
- **Roles:** a Staff user gets a 403 on `/admin/*`, and an Admin user gets through.
- **Editing:** edit an update, then check the public home page, then Restore from History and check that it reverts.
- **Uploads:** upload a phone photo and check that it's resized, its EXIF is stripped and it appears on the photo wall.
