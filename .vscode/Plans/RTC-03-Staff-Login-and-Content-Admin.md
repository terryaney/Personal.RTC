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
1. The user goes to `/staff/sign-in` and enters their email.
2. If the email is on the list, the site generates a 6-digit code, stores only its hash in `IMemoryCache` (10-minute life, 5 attempts), and sends it through the email service.
3. The page always says "If that address is registered, we sent a code", so it never reveals who is on the list.
4. The user enters the code and gets a cookie sign-in with a 30-day sliding expiry and a `Role` claim. "Sign out" ends it.
5. The built-in rate limiter caps requests: 5 per address and 20 per IP per hour.
6. If the app pool recycles, any pending codes are lost and the user requests a new one. That's acceptable for a club site.

The email service is an interface in DI. **The provider is deferred** (2026-11-05). Until it's chosen, a stub implementation is registered, and in Development it writes the code to the log. The real implementation, when chosen, is one of:
- SMTP with the club mailbox or any SMTP relay
- an HTTP service: Postmark, Resend or SendGrid

Either way, the sending domain needs SPF and DKIM set up. Staff can't sign in on staging or production until a provider is chosen.

## Admin rules
- **One plain form per content type.** No raw HTML and no JSON. Text boxes take markdown in a plain textarea with a live preview and no toolbar; the samples already in each field show staff how. Raw HTML is ignored when rendering.
- **Site switch:** an Indoor/Outdoor switch at the top scopes every admin page, so staff work on one site at a time.
- **Show from / until** dates on updates and events, so things appear and disappear on their own. The list shows each item's state: *Scheduled*, *Live* or *Expired*.
- **Preview before publish:** the form shows the public component (update item, event row and so on) as you type.
- **Undo:** every save writes a `ContentHistory` row first. "History" on any item lists earlier versions with Restore.
- **Phone-friendly.** Admin pages are stock Bootstrap and work on a phone at the desk.

## Admin pages
Provisional. The pages are settled once the schema is approved and `RTCData.xlsx` has been reviewed (RTC-06), before Phase 2 goes far. Some may combine, e.g. one Facilities page for dues, prices, hours and schedules.

| Page | Edits | Notes |
|---|---|---|
| `/admin` | Dashboard | What's live now, what expires this week, quick links |
| `/admin/updates` | What's New | Title, label, text, optional image, show from/until, drag to reorder |
| `/admin/events` | Events | Dates, who, where, cost, entry-form upload |
| `/admin/programs` | Programs and schedules | Description and levels; per location: cost, registration, membership, sessions with date ranges, and a timetable grid editor (add or remove rows and columns, type in cells, like their spreadsheet) |
| `/admin/facilities` | Dues, fees, start-date text | Grouped like the Indoor and Outdoor pages. Hours are edited in `/admin/hours` (RTC-04) |
| `/admin/prices` | Pro shop and other price lists | One page: each price group is a section with its rows. "Add group" and "Add item" (inside a group) on the same page; rename a group in place; drag to reorder groups and rows |
| `/admin/lessons` | Private lessons, parties, birthdays | One page per service: its text, with its price groups and rows below in the same layout as `/admin/prices` |
| `/admin/page-text` | Editable copy blocks | The facility, home and about page text, one block at a time with preview |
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
