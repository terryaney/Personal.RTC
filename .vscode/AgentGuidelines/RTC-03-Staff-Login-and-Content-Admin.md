# RTC staff login and content admin

The full decision record is in [Implemented/RTC-03-Staff-Login-and-Content-Admin.Decisions.md](../Plans/Implemented/RTC-03-Staff-Login-and-Content-Admin.Decisions.md). This doc holds only the rules as they stand. Staff-facing explanations: [How-It-Works.md](../Documentation/How-It-Works.md). Approved UI patterns are in RTC-05; tables and columns in RTC-07; bookings, hours and PCT groups in RTC-04.

## Who signs in
- Staff are listed under `Rtc:Staff` in appsettings (Email, Name, Roles, and an optional `Pro`: the slug of the pro they are, for My Bookings; RTC-04); nobody self-registers. The list reloads on change, so adding someone is an appsettings edit with no redeploy. `StaffPrincipal.ValidateAsync` signs out anyone taken off the list and picks up a changed name or role on the next request.
- Roles are a list; a person holds any mix (`Configuration/RtcOptions.cs`, `StaffPolicies`):
  - `Admin` passes every check. It needs no other role beside it.
  - `Content` edits the content admin pages and uploads photos and documents (Add a Club Photo included).
  - `Bookings` makes bookings, sees every name on Court Availability, and opens Members.
- Which role an admin path needs (`StaffPolicies.AreaRoles`, applied to the whole `/Admin` folder in `Program.cs`): `/admin/club/members` Bookings; `/admin/club/reports` Admin; everything else under `/admin` Content. The `/admin/club` dashboard opens for Content or Bookings. Section lists, the dashboard icon and the Dashboard crumb hide what the user can't open (`SiteSections.ForArea( code, user )`).
- Admin only: the name menu in the top bar with the Components page.
- A `BookingAdmin` role may come later (RTC-11).
- **Members** sign in with the email the member directory has for them (`Pages/Account/Services/MemberPrincipal.cs`): an unmerged member with a membership at either site; when several share the email, the oldest record (revisit with the real member file). Their cookie carries the member id (`rtc:member`) and no roles; it is signed out when the member is merged, loses every membership or changes email, and picks up a changed name. What members can do is in RTC-04 "Member reservations".
- **Staff first:** sign-in looks in the staff list before the directory, so a person who is both (one email) signs in as staff. The site runs on their staff roles, menus included, and adds only My Bookings for their member record.
- **Member menu:** the top bar's name menu for a member holds the name, "(Member)", the email and Sign Out.

## Login with an emailed code
Code: `Pages/Account/Login.cshtml(.cs)`, `Pages/Account/Services/SignInCodes.cs`, the auth setup in `Infrastructure/RtcServiceCollectionExtensions.cs`.
1. `/login`: the **Sign In** links in the public top bar and footer go there ("Members and staff: enter the email the club has for you"), and any staff page sends a signed-out user there.
2. A listed staff email or a member's directory email gets a 6-digit code, kept only as a salted hash in `IMemoryCache`: 10 minutes, 5 tries, at most 5 codes per address per hour. The rate limiter also caps login posts at 20 per IP per hour (429).
3. The page always says "If that address is registered, we sent a code", never revealing who is listed.
4. The code gives a cookie sign-in (`rtc.staff`, 30-day sliding expiry, a role claim per role for staff, the member id for a member). Sign out goes to the public Home page. The sign-in page has a "View Rochester Tennis Connection" link to Home.
5. An app pool recycle loses pending codes; the user asks for a new one. Accepted.
6. A signed-in user without the page's role gets the **No Access (403)** error page, which names the roles they have and the role the page needs (`Pages/Errors/Status`, `_NoAccess.cshtml`, `Errors/Services/NoAccess.cs`).

**Email** goes through `IEmailSender` (`Infrastructure/Email`), used by sign-in and bookings. Until the provider is chosen (the last step before production), `LogEmailSender` is registered: with a debugger attached it writes the email, code included, to the Debug Console; otherwise it only logs that an email wasn't sent. The real one will be SMTP through the club's Zoho account (first option) or an HTTP service (Postmark, Resend, SendGrid); the sending domain needs SPF and DKIM. Staff can't sign in on staging or production until then.

## Admin rules
Layout code: `Pages/Shared/_AdminLayout.cshtml`; sections and their order: `Pages/Admin/Services/SiteSections.cs`.

**Areas and navigation**
- Every area page has the area in its URL: `/admin/{site}/...` for Indoor and Outdoor, `/admin/club/...` for the club-wide **Rochester Tennis Connection** area. A route's last segment is its title in kebab case, so a bookmark always opens the same page. There is no Indoor/Outdoor switch.
- Section order: a site's run Details, Pro Shop, Seasons & Hours, Membership, Booking Details, PCT Groups, Programs (Page Text only when `PageBlocks` lists blocks, which it doesn't today); the club's run What's New, Events, Media, Home Page, Pro Shop, Pros, Members, Notifications. Every list of sections (area dashboards, the main dashboard, the Seasonal Maintenance checklist) takes that order.
- **Main dashboard** `/admin`: a Site Area table, the Rochester Tennis Connection row first, each area's name followed by its sections in small grey text (wrapping under the name when narrow); a click on the row opens the area. The row menu has Manage and, on Indoor and Outdoor, the Seasonal Maintenance items (RTC-12). The club row holds the **Current Season** picker (Auto, Indoor, Outdoor; saved as soon as it's picked) with a **?** popover explaining Auto with the real dates (RTC-01). Reports has its own row after the site areas, visible to Admin. Under the table: Live in What's New, Ending This Week, Scheduled.
- **Area dashboards** `/admin/{site}` list their sections with a summary and icon. A site's dashboard in Seasonal Maintenance Mode shows the Maintenance checklist button ("N/M").
- **Top bar** (sticky): the dashboard icon, "RTC Staff: {area}" ("RTC" for the club below `md`), the staff name and Sign out; below `md` those move into a profile icon menu.
- **Breadcrumbs:** Dashboard › area › section › page crumbs. Reports is directly under Dashboard and keeps its existing URLs. A named crumb carries no "Edit" or "Promote"; an item's crumb follows its Title box as it changes.
- **Page bar** under the crumbs: the title as "{Parent}: {Page}" (the parent a link), chips after it (an amber **Maintenance** chip on a page editing a draft), the page's actions on the right (Add…, Usage, the Maintenance checklist). It never wraps: buttons drop to icons and the title shortens. No page has a title heading of its own below the bars.
- **Footer** (navy): a Rochester Tennis Connection link to Home, Court Availability, Guest Court Display (Bookings only), and on the right **View Site Page** (new tab) when the page edits something with its own public page: the page sets `ViewData[ PublicPage.ViewDataKey ]` (`Pages/Admin/PublicPage.cs`). Which pages have one is in the Decisions record (RTC-05 pattern 39); a program or pro only while enabled.
- Browser tab title: "{page} · {area} · RTC Staff".

**Forms**
- One plain form per content type; no raw HTML, no JSON. Long text is markdown in a plain textarea with a live preview and no toolbar (RTC-05 pattern 18); raw HTML is ignored when rendering.
- Every form has **Save** and **Cancel**. Cancel goes to the page's parent; a section page's Cancel goes to its area dashboard.
- A save with nothing changed says "Nothing changed." (the brochure checklist depends on it).
- Leaving a form with unsaved changes by a link, Sign out or Back asks first in a dialog: "Stay on this page" or "Leave without saving". A form shown again with errors counts as unsaved. Reload and closing the tab get the browser's prompt. (`Scripts/admin/unsaved-guard.ts`)
- Validation: one rule message per field saying what a valid value is ("Enter a whole number from 1 to 60."), for any problem, never repeating the label. A bad field gets a red border and a "!" before its message. A red alert under Save says "Please review the N issues and try again." and lists "Label: message" linked to each field; after a failed save the page opens at that alert. (`Pages/Admin/Forms/`)
- Labels capitalize every word except articles, and don't repeat the page or section name. Where two fields share a label, `[SummaryLabel]` gives the error list a fuller name. A row's optional `Key` is labelled **Data Value Key**.
- Never `type="number"`. Numbers are text boxes with `inputmode`, units as Bootstrap prefixes or suffixes (`$`, `%`, `days`; a suffixed box is right-aligned); `data-number` (money, percent, whole) blocks wrong characters while typing and the server reads numbers US-style.
- Every drop-down is a picker styled like the `…` menu, never the browser's select. Its placeholder ("Pick one") shows but can't be picked; an optional list has a "None" row.
- A button in a row with a picker or input is the same height as the field (a picker's button shows one line, never a thumbnail); below `md` such buttons drop to their icons.
- Show From / Show Until dates make updates appear and disappear on their own; lists show *Scheduled*, *Live* or *Expired*.
- Forms show the public component (update card, event row) as you type.
- Two people editing: the last save wins, no warning. Bookings differ: an overlapping booking is refused (RTC-04).
- Phone-friendly: stock Bootstrap, usable at the desk on a phone.

**Lists, rows and deletes**
- Lists use `admin-table-card` + `admin-table` (rounded card, bold headers, soft row lines) and turn into stacked cards on narrow screens. Column sorting only when asked for.
- A click on a row opens its item; Edit and Delete live in the row's `…` menu. Rows reorder by dragging a grip at the left of the first cell (Alt+↑ / Alt+↓ by keyboard), saved at once. Add buttons are text, in the page bar. A list inside a form (a rate's times) uses Add and Remove on the page with no reload.
- No history and no undo: no View History, Restore or Last Updated columns anywhere.
- Most deletes are hard deletes. Only rows bookings point at (`SiteProgram`, `PctGroup`, `Event`, `CourtRate`) keep a hidden `IsDeleted` flag, with no Restore. The confirm says how many other rows use what's deleted. A delete that can't go ahead says why and how: "You cannot delete '{name}' {thing} because {reason}. To delete it, first {fix}, then try again." (RTC-05 pattern 14)
- Members, Guest Audit and Reports: a click on a row opens it. Members and Guest Audit rows also have a `…` menu with **Manage** and, when User Merge Support is on and the person is a guest, **Merge with Existing**. Those links pass a `returnUrl`, so Save, Cancel and a finished merge return to the list you came from.

**Look**
- Text links are rtc-blue, bold, no underline, lighter navy (#1d3266) on hover (the dashboard keeps its own links). Remove links are red ("danger text link"). Grid row names keep a plain look.
- rtc-navy is Bootstrap's primary in admin (focus rings, checks, switches); buttons and outline buttons are rtc-blue and darken to #1d3266 on hover.

**Later:** each admin page gets a staff help page once the pages settle.

## Admin pages
Each section is a folder under `src/Pages/Admin/`; the code is the reference for fields. Rules that aren't obvious from it:

### What's New (`/admin/club/whats-new`, `WhatsNew/`)
- The list: updates that haven't expired, in their order with grips; then an **Expired** heading and the expired ones by Show Until, newest first, no grips. Each row: name (an event promotion reads "{event} · {year}") with its label in grey, a **Visibility** chip (red "Expired on …", green "Live" / "Live until …", amber when the start or end is within 2 days, grey "Goes Live on …"), and one grey chip with a flag and/or star for Banner and Featured. **Add Update** and **Promote Event** (disabled when every event has ended) in the page bar. A note under the list appears when no current update is the banner or featured.
- Row menu: Edit, **Show On Banner** / **Manage Banner**, **Feature On Home Page** / **Manage Home Page Feature**, **Remove Update** / **Remove Promotion**.
- Adding, or saving an expired one with new dates, puts it first and renumbers the group; drag to move it (Terry, 2026-12-13: no Show After).
- **Update** editor: Title, Label, Show From/Until, Images, Text and Preview. **Promote Event** picks one occurrence ("{event} · {year}", newest first, ended ones left out), Show From (required), Show Until (blank = the event's last day), Images, Additional Notes; the title comes from the event and Label is cleared. A promotion leaves What's New on the event's first day, staying through the day before even while This Week shows the Tomorrow card, and stays on the banner through the event's last day (Terry, 2026-12-17; `WhatsNewBuilder.ShownUntil`). Editing a promotion has no Event picker.
- **Banner** and **Feature** settings pages: a switch enables the fields. Several banners may be on; they take turns on one strip, fading every 30 seconds, paused on hover or focus; with reduced motion one shows at random; without script each is its own strip (`Scripts/shared/banner.ts`). The strip shows the update's own title, its Banner Text and an optional link (text and URL both or neither). Only one update is ever featured: featuring one turns every other off, expired ones included. With none featured the home section is three even columns.
- **Images**: an ordered list in the form (grip, thumbnail, Remove; Add Selected, Upload New), saved with Save. **Image Shown As**: Thumbnail (first image cropped 3:2), Flyer (first image whole, then the text), or on promotions **Flyer (navigate on click)** (opens the event page, no "+N"). Clicking an image opens the photo viewer with "+N" when there are more. Flyer needs an image. The first image's crop is the photo's own Crop (`MediaFile.Focus`, "First Image's Crop").
- A Flyer fills its column at its own shape and shows its top down to a cut, fading: **Flyer Show %** (10 to 100) sets the cut; blank takes the shortest cut among flyers with a % in its row, else 1.75× a Thumbnail's height. On a phone each card is its own row; a navigate-on-click Flyer's first tap shows it whole, the second opens the event. (`Scripts/shared/flyers.ts`)
- A line `[+ Show More](show-more)` in the text ends what the card shows; the rest opens in place with a **Show Less** chip. Text over 400 characters without it gets a warning above the preview. A promotion with no Additional Notes ends with "View event details." linking to the event page.
- **Home Page Preview** under the list and every editor: the banner strip, then the What's New section, with unsaved changes merged in.

### Events (`/admin/club/events`, `Events/`)
- An event holds what stays the same (Title, Who, Site or Other Location, URL slug set when adding); each **occurrence** holds one time it happens (First Day and Last Day, both required, the same for one day; Entry Form; Entry Deadline; Cost; Text; Thumbnail; optional **Closing Summary** shown publicly once the last day has passed; a gallery).
- **Add Event** (event fields, then an **Occurrences** grid, newest first, with **Add Occurrence**, which pre-fills the previous occurrence's text). Saving a new event opens Add Occurrence for its first date; a one-off event simply has one occurrence. There's no "repeat until" (Terry, 2026-12-13: one kind of event, no one-time form).
- List: one row per event, a calendar or repeat icon, the next (or last, with an "Ended" chip) dates, Where.
- Delete (row menu or the Occurrences grid) warns about the occurrences it takes and removes the What's New promotions of what it deletes.
- The gallery page: `/admin/club/events/event/{id}/occurrences/{id}/gallery`, opened by **Gallery (N)** in the occurrence's page bar.

### Programs (`/admin/{site}/programs`, `Programs/`)
- Each site's programs, text included, are edited on that site's pages only.
- The list: groups Junior, Adult, Senior Programs (a heading only for groups with programs), grip to reorder, drag into another group (confirms) or row menu **Move To ›**; row menu **Enabled** toggle (Disabled chip when off). A warning row under a program lists its schedules with no class time and anything incomplete (no levels, no weekly hours). **Add Program** is a menu of the three groups. The **Program Details** form at the top holds the site's Programs Start, Registration Opens and Registration Closes.
- The editor is four steps, each its own page: Details (`/admin/{site}/programs/program/{id}`), `/levels`, `/schedules`, `/weekly-hours`. **Save and Continue** saves a step and opens the next; steps are linear when adding and clickable when editing; **Leave** replaces Cancel; the last step offers Save and Finish and **Save and Enable**. A program saved incomplete stays Disabled; Levels and Weekly Hours refuse to leave it incomplete. The group shows as a "{Group} Program" chip in the page bar.
- Details: URL slug when adding (filled from the Name, apostrophes dropped, confirmed on Save, never changed after); **Medium Name** (Find a Program, the price lists, This Week at RTC, Page Not Found suggestions) and **Short Name** (Bookings' Full Schedule and Court Display), each blank falling back (Short to Medium to Name) and explained by a **?** popover, and **Do Not List Publicly**, all on the first row; Price, Public Price and Per (the public Cost line is built from them); Membership, then **Record Drop In Names** level with it and **Maximum Drop-Ins** (enabled by that switch, RTC-04); Description; **Take Note List**.
- Levels: a grid (grip, menu, names, Description); a level has Name, Medium Name (Weekly Hours headings) and Short Name (Bookings), with the same fallbacks. Edit expands the row in place; changes show New / Edited / Deleted with Undo until the step's Save. While a row is in edit, every other control is disabled; Escape cancels. A program needs at least one level.
- Schedules: a Schedule picker when there are two or more (RTC-05 pattern 22); each has Name, Take Note List and a sessions grid (sorted by date on Save) whose Dates and one-day Skipped are chips with **+**; sessions' dates can't overlap. A session's row menu reads Edit, then Additional Notes (opens the editor with Notes open) and Remove a Class (opens the editor with its picker open; only when the schedule has classes), then Delete. In the editor, **+ Add Additional Notes** and the **Remove a Class** picker share a second line, centered, the picker after a bold "Remove:" label (above it on a phone) (Terry, 2026-12-21). The picker works like the booking dialog's Players picker: a search box, removed classes listed first above a divider, click or Enter to add or remove (the Enter row is marked), Escape clears the search, Up from the first row returns to it. Each class reads "{level} · {day} · {time}" ("Adv Beginner · Wednesday · 5:00-6:00pm"; no level on a one-level program), by level in program order with a level's special day classes after its weekly ones and the special day's label under them. Closed, it reads "Select class(es) to remove from this session", the first removed class, or the first with a "+N" chip, and its tooltip lists every removed class. Stored as the session's `NotHeld` (special day key or none, level, weekday, start; `SlotKey` "L2|3|19:00", a special day's "D5|L2|6|13:00"). The next session holds them again unless it lists them too. The class is muted under Skipped in the grid, read "No 3.0+ class on Wednesday 7:00-8:30pm" (a special day's "No Saturday Afternoon Live (Red) on Saturday 1:00-3:00pm", without the level when only one level has times that day) in the public Sessions table and the Programs list's Sessions column, is left out of the public weekly hours for the session running today (else the next), Home's This Week, the court assignment report and Schedule Session (its Day | Hours row reads "Not held this session"). Saving with bookings, today on, still on a class not held stays on Schedules, which lists them with **Cancel These Bookings**. **Delete Schedule** is staged with Undo; never the last schedule. The Auto Schedule helper is here (`Services/AutoSchedule.cs`).
- Weekly Hours: a row per set of days, a column per level (Levels order, headed by its Medium Name); a cell lists one time per line with **+**; a time is Start and a Length of 45m, 1h, 90m or 2h. A level added later becomes a column showing "No class"; a level with no times is left off that schedule publicly.

### Site sections
- **Details** (`/details`): the site's name, contact details, Brochure picker (with Update Form / Upload New), Hero Photos and Site Page Photos lists.
- **Membership** (`/membership`): fees, Guest Fee, and Membership Dues as a row list (`/membership/dues/{id}`); a due's fields are **Membership** and **Charged**; its title reads "Membership: {name}".
- **Booking Details** (`/booking-details`, folder `BookingDetails/`): Public Booking Window and other reservation settings, ball machine fee, and the `CourtRate` list (`/booking-details/rates/{id}`). Rules in RTC-04.
- **Seasons & Hours** and **PCT Groups**: RTC-04.
- **Pro Shop** (`/pro-shop`): the site's price groups (Add Group, `/pro-shop/groups/{id}` with Name, Data Value Key, then its items; items at `…/items/{itemId}`, never moving between groups); deleting a group confirms with its item count. A **Services** section after the shop's groups holds the built-in groups (Private Lessons, Parties, Birthday Parties; Indoor only today): they also have Text with Preview and a Photos list, can't be deleted, and public pages find them by fixed `Code`. Each service has its own public Razor page. Both sites have Pro Shop and **Shop Photos**.
- **Page Text** is hidden: page copy lives in the Razor pages and `PageBlocks` lists no blocks (RTC-11).

### Pros (`/admin/club/pros`, `Pros/`)
- List: photo, name, role, At RTC Since, Resides, Disabled chip, grip; row menu Edit, **Enabled**, Delete. A new pro starts disabled.
- Editor: Name, Role, URL (adding only, from the Name), Birthplace, Resides, Education, At RTC Since (a year), Photo (with its Crop), and **Bio** (staff text with Preview; its sections start with `#`).

### Home Page (`/admin/club/home-page`)
The home **At the Club** carousel as a photo list (RTC-05 pattern 24).

### Members and Reports
Members (Bookings role) and Reports (Admin role) are club sections; their rules are in RTC-04.

## Media
Code: `Pages/Admin/Media/`, `Infrastructure/MediaUploads.cs`. Schema in RTC-07.
- **Uploads:** checked by content: JPEG, PNG or WebP images (HEIC refused with "Save it as a JPEG"), PDF for documents; 15 MB per file, up to 30 files per drop. Images are resized with SkiaSharp to 2000px plus a 600px thumbnail, turned upright, EXIF and GPS stripped, **Taken On** read from the EXIF date.
- **Storage:** `media/{folder}/{FileName}` with `thumbs/` under each; event images in `media/events/{occurrence id}/`; PDFs in `media/documents/`. A clashing name gets `-2`, `-3`… `/media` serves `{DataPath}/media` with `Cache-Control: no-cache` plus ETag and Last-Modified. `/documents/{FileName}` always serves the document's current file.

### Media plan
- **Library:** a `MediaFile` row per image; every image field and photo list links to it by id.
- **Folders** are fixed in the database (no admin for them): Indoor, Outdoor, Pros, Pro Shop, Flyers, Shout-Outs, Miscellaneous. Each image is in one folder or belongs to an event occurrence instead. Moving an image to another folder moves its files.
- **Media page** (`/admin/club/media`): a **Show** picker (always a picker): the folders, then Events and Documents. A folder or gallery is a thumbnail grid (newest first, 48 a page, server-side search on file name, caption and event title) with the file drop box (RTC-05 pattern 23). Each card has Edit and Delete. **Add From Camera** in the page bar shows only on touch devices (`(hover: none) and (pointer: coarse)`).
- **An image's page:** preview, Caption (one per image, shown by every list), Folder, Taken On (a date input), **Crop**, Used On, Delete, and **Replace Image** (a drop box saved with Save; every use shows the new picture, the file name follows it, the old files stay on disk).
- **Crop** (`MediaFile.Focus`): Default, Top, Upper, Middle, Lower, Bottom, up/down only. One per photo, kept by every cropped view (public and admin); Default keeps each view's own (pros from the top, the rest the middle). Flyers crop from the top and the photo viewer shows the whole photo. Set on the image's page and on single-image fields (a pro's Photo, an occurrence's Thumbnail, What's New's first image) with a small preview in 2:1, 3:2 and 4:5. Replace Image clears it unless a Crop is picked on the same save.
- **Documents** (`?show=documents`, the `Document` table, PDFs only): by title, a use-count chip after each URL ("1 Use", "Not Used"). **Add Document** takes the PDF, a Title and a File Name (from the upload, set only when adding). **Update File** replaces the PDF and keeps the URL; the old file stays on disk. The Entry Form and Brochure pickers add **Update Form** (enabled with a form picked; warns when other occurrences share it) and **Upload New**.
- **Event images** belong to their occurrence, with no folder: its gallery page has the drop box and the gallery (drag to order, caption, Remove). Media's Events view lists occurrences with images. They also show in the picker, filtered by event.
- **Photo lists are explicit:** each carousel or page photo list is ordered and picked on its owning page (RTC-05 pattern 24), never "every image in a folder": the home At the Club carousel, each site's Hero Photos and Site Page Photos, each site's Shop Photos, and the service photos.
- **Picker:** opens filtered to the page's own folder (pro photo → Pros, service and shop photos → Pro Shop, a site's lists → that site's folder, home carousel → Miscellaneous, What's New images → Flyers, an occurrence thumbnail → that occurrence), newest first, with a Folder/Event filter and search. Its button shows only the file name; its list shows thumbnails, the picked one first with a dot; a thumbnail button after it shows the picture in a popover; then Add Selected and Upload New where they apply. **Upload New** files the image in the folder picked in its dialog (the page's own by default) and picks it. An occurrence's Thumbnail has no Upload New: staff drop the photo in the gallery, then pick it.
- **Delete** is hard: the files go. The confirm lists every use under "Removed From the Following": photo-list entries are deleted and fields using it are emptied. Refused while any brochure draft is open (images, documents, and an occurrence with gallery images).
- **Batch delete:** a red **Delete Images…** link (Delete Photos… in a gallery) turns on batch mode: tap cards to select (at most 25; "Max of 25 images allowed."), a tri-state All checkbox, **Delete** (a static-backdrop confirm with Cancel and Continue) and Cancel. Failures show in the dialog with only Close.
- **Add a Club Photo** (`/admin/club/media/add`, phone-first, works anywhere): Take Another or Choose builds a set, one photo at a time with ‹ › and dots, a caption and an X each; **Publish N Photos**; then **Add More Photos**. The set goes to the gallery of an occurrence running today, or a picked recent event or folder; with no event today it's filed in Miscellaneous. **Add Photos** (camera icon, Content and Admin only) shows while an occurrence runs today: under the details on its public event page, on its Today card on Home, and atop the admin dashboard (one per event, "Add Photos: {title}"); each opens this page with `?occurrence={id}`, which puts that gallery first in Goes To even outside the recent list (Terry, 2026-12-13).
- The initial import's file list and seeded photo lists are in the Decisions record and RTC-06.

## Verification
- **Sign-in:** a listed email gets a code; an unlisted one shows the same message and sends nothing. A wrong code fails after 5 tries. The cookie survives a browser restart. Removing someone from the list signs them out.
- **Roles:** a Bookings-only user gets the 403 page on content pages and reaches Members; Content can't open Reports; Admin opens everything.
- **Editing:** edit an update, then check the public home page.
- **Uploads:** upload a phone photo and check it's resized, its EXIF is stripped and it shows where it's used.
