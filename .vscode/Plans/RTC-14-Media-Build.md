# RTC: media management build

Written 2026-11-24 at the end of the media planning session, to hand the build to new sessions. The decisions live elsewhere and win over this file: [RTC-03](RTC-03-Staff-Login-and-Content-Admin.md) "Media plan" (every screen rule, rounds 1 to 4 of Terry's prototype review), [RTC-07](RTC-07-Schema.md) (tables and the 2026-11-24 log rows) and the prototype, `Prototypes/admin-media.html` (served by the `prototypes` launch config; its notes column says what each view decides, and its CSS blocks marked "Would move to admin.css" are the starting styles). This file is the build order and the code that changes.

## Ground rules
- RTC-00 "How the code gets built": one pattern at a time, each with its walkthrough, then stop for Terry's approval before the next. Record each approved pattern in RTC-05.
- Work on `main`; no commits until Terry asks (offer the message at each reviewable point, no Co-Authored-By or AI lines). Stop the preview server before ending a turn.
- Still waiting on Terry (RTC-08 items 1 and 2): `MediaFile` not being a draft table, the "Update File" wording, the batch dialog's wording, the new icons and the small prototype choices. Build as planned; change if he says otherwise.

## What exists today
- `src/Infrastructure/MediaLibrary.cs`: lists image files on disk under `media/{yyyy}/`, captions read from `Photo` rows; `PickerAsync`, `SearchAsync`, `ExistsAsync`. Replaced by a table-backed version.
- `src/Infrastructure/ImageResizer.cs`: keep as is (JPEG/PNG/WebP, orientation, 2000/600, no metadata). Uploads also read the EXIF date before resizing.
- `src/Data/Models/Photo.cs`, `Document.cs`; image paths on `Site.PhotoPath`, `Pro.PhotoPath`, `Update.ImagePath`, `EventOccurrence.ImagePath`.
- Image fields (path pickers): `Pages/Admin/Events/_OccurrenceFields.cshtml` + `OccurrenceFields.cs`, `Pages/Admin/WhatsNew/Item` and `Event`, `Pages/Admin/Pros/Pro`, and the service photo list in `Pages/Admin/ProShop/Group` (RTC-05 pattern 24). Script: `Scripts/admin/image-field.ts`, `picker.ts`.
- File drop box: `Pages/Admin/FileDrop.cs`, `Pages/Shared/_FileDrop.cshtml`, `Scripts/admin/file-drop.ts` (pattern 23).
- `/media` static files in `Infrastructure/RtcServiceCollectionExtensions.cs`; **no `/documents/{FileName}` route yet**.
- Drafts: `Infrastructure/BrochureDrafts.cs` lists `Photo` as "Service photos", owned through its price group.
- Importer: `tools/Rtc.Import/Tables/PhotoImport.cs`, `DocumentImport.cs`; LINQPad checks in `.vscode/Verify` read the service groups' photos.
- Club area sections: `Pages/Admin/SiteSections.cs`.

## Build order (each step is a pattern for Terry's review)
1. **Schema and import.** `MediaFolder` (seeded: indoor, outdoor, pros, pro-shop, misc), `MediaFile`, `Photo` as list entries (`MediaFileId`, `List`, `SiteId`, `PriceGroupId`, `Sort`, `Active`), image fields as `MediaFile` foreign keys, `Document.Bytes` and `IsDeleted` (RTC-07). Files on disk as `media/{folder}/`, `media/events/{occurrence id}/`, `media/documents/`. The import map and seeded lists are in RTC-03 Media plan ("Import"); Update.Summer.League now imports, six old images don't. `MediaLibrary` reads the table; the existing pickers and the service photo list keep working on ids (no new UI yet). `BrochureDrafts`: `Photo` owner becomes its `SiteId` or its group's site (the Home list has no site and stays live); `MediaFile` is never drafted, and an upload made while a draft is open is copied into that draft with the same id. Update the LINQPad checks and History's photo cards.
2. **Upload pipeline and the Media section.** One upload service shared by every upload spot: content sniffing, JPEG/PNG/WebP (HEIC refused with "Save it as a JPEG"), 15 MB, 30 per drop, EXIF date to `TakenOn`, resize, a unique name in the folder (`-2`, `-3`), the row. Then `/admin/club/media` (a club section): the **Show** picker (folders, Events, Documents), the drop box, the grid with server search (Enter or the magnifier; circle-x clears), 48 a page, card Edit/Delete, Not Used and New chips; the image page (`/admin/club/media/image/{id}`: preview, Caption, Folder (a move moves the files), Taken On date, Used On, Delete rules, History). A "uses" finder (fields plus photo lists) serves Used On, the chips and the delete refusals.
3. **Batch delete** on the grid (folders now, galleries later): the strip, selection rules, max 25, the static-backdrop dialog with the issue summary (RTC-03 "Batch delete").
4. **The image picker, site-wide.** One line at standard height, picked image first with the glowing dot, thumbnails in the list, the Folder/Event filter and search, the borderless thumbnail button with its popover, **Upload New** (one image and a caption into the page's folder, then picked). Replaces the preview under the field on Pros, What's New, the occurrence thumbnail and the service photo list. Rule: buttons in line with a field match its height and drop to icons below `md` (RTC-03 Admin rules).
5. **Photo lists.** A shared partial generalising pattern 24: picker, thumbnail, **Add Selected**, Upload New; grip, Remove, History cards. Used by a new club **Home Page** section (At the Club carousel), Site Details (Hero Photos, Site Page Photos), Pro Shop (Shop Photos) and the services (retrofit).
6. **Documents.** The Documents view (title, URL with its use chip, size, Last Updated; row menu Edit, Update File, Open PDF, Delete), the document page (Update File with "Upload Updated PDF", Used On), Add Document (URL set once, confirmed), the `/documents/{FileName}` route serving the current file, and the Entry Form and Brochure pickers (title only, file name as the list's second line, right-aligned menu) with **Update Form** and **Upload New**.
7. **Occurrence gallery page** (`/admin/club/events/event/{id}/occurrences/{occurrenceId}/gallery`): title "{event}: {year}, Jul 17 – Jul 19", the drop box, the grid with drag order and batch delete, **Gallery (N)** in the occurrence editor's page bar, Media's Events view linking to it.
8. **Add From Camera** (`/admin/club/media/add`): the phone page (camera or choose, a set with ‹ › and dots, a caption each, Goes To defaulting to today's occurrence, Publish N Photos, Add More Photos), and the **Add From Camera** button on Media shown only by `(hover: none) and (pointer: coarse)`.

## Icons for `_AdminIcons`
Terry's Font Awesome Free downloads (`magnifying-glass-solid`, `circle-xmark-solid`, `circle-regular`, `circle-check-regular`; the prototype's `proto-i-search`, `proto-i-clear`, `proto-i-circle`, `proto-i-circle-check`), the upload-into-tray icon replacing `admin-i-upload` everywhere (the file drop box included), the camera, a picture icon for Gallery, and the phone's bolder chevron. Update File and Update Form use `admin-i-repeat`.

## After the build
RTC-08 then moves to Phase 3 (the public layout and Home). Terry reviews every image field's starting folder once media is built (RTC-03 "Picker").
