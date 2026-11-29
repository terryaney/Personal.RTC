# RTC: what Terry owes

Refreshed 2026-11-28 (seventy-fourth pass). This is the only list of what's waiting on Terry, and its "Start here" is how every session begins. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file (all but "Start here", which it updates) and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](RTC-00-Goals-and-Decisions.md) (goals, decisions, session rules), then the plans the next step names. Memory applies.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Now:** Phase 4, court reservations, following [RTC-15](RTC-15-Bookings-Build.md). Terry reviews each step before the next.
- **Where it stands:** steps 1 to 5 are approved (schema and seed, pattern 40; the prototype round; public Court Availability, pattern 41; staff view and quick-book, pattern 42; the phone Full Schedule; the booking dialog for a Reservation, pattern 43).
- **Next:** step 5a, one shared picker (RTC-15), then step 6, the other booking types. "Next from Claude" below has the notes for both.

**Last review's answers were recorded in:** RTC-04 "Booking dialog (staff)" (step 5 as built, the Ball Machine's "N Free", Admin-only earlier starts today), RTC-05 (pattern 43), RTC-11 (who else may book earlier starts today), RTC-15 (step 5 approved, step 5a added), RTC-00 (where things stand).

## Waiting on you
Nothing.

## Next from Claude (in this order)
1. **RTC-15 step 5a, one shared picker** (Terry, 2026-11-28: share it). Step 5 ported v2's picker as `Scripts/rtc/pick.ts` instead of using pattern 14's `admin/picker.ts`. Notes for the work:
	- **Lost in `pick.ts`, which the shared one must keep:** typing a letter to jump (and repeats cycling), Home and End, ↑↓ opening a closed picker (caught on `window` before Bootstrap), the label focusing the button, aria-labelledby wiring, the id moving to the button, the validation error border, chips (`data-chip`), `data-picker-picked-first`, a disabled select disabling the button, and `picker:refresh`.
	- **The dialog's extras to add as options:** typed entries ("Use '{typed}'", Enter too, kept as a new option; Class / Program in step 6 needs it), option groups in side-by-side columns with the menu's right edge on the button's, fixed placement on request (the rate pickers inside the scrolling Players list; admin already turns it on inside `admin-table-card` and scrolling dialogs), and a control in the first column's header (the Guest Fee switch, `data-guest-fee` and `data-k`), done as a general hook so the picker doesn't know about guests. The click on that switch must not close the menu (`stopPropagation` in `pick.ts`).
	- **Styling:** give the module neutral class names (or a class set per stylesheet) so `admin.css` keeps admin's look and `rtc.css` keeps the public one (square corners, plain 1px border, green glowing dot, rows' `padding-left` reset). The `rtc-pick-*` rules in `rtc.css` move to the new names; the chain rows and Players keep using the menu classes.
	- **Moves:** `admin/picker.ts` to `Scripts/shared/picker.ts` (it imports `closest` from `admin/dom.ts`; move that helper to `shared/` or inline it), `admin.ts` starts it as before, and `booking-dialog.ts` builds its Start, End, Type and per-player rate selects with it (`data-picker` attributes in `_BookingDialog.cshtml` and in the rate select the script writes). The rate selects are made each time the Players menu redraws, so the shared module needs a way to build one select after load (the export `pick.ts` has as `makePicker`) and to forget ones no longer on the page (`syncPickers`). Then delete `pick.ts`.
	- **Not in scope:** the Players multi-select and the court rows stay the dialog's own (they aren't select-driven; pattern 14 says the picker is single choice).
	- **Check afterwards:** admin's pickers (Charged on a Membership due, Brochure on Site Details, the document pickers, the Current Season card's pickers, a program's pickers, Seasonal Maintenance's) for look and keyboard, and the dialog's.
	- **Also check step 5 in the preview pane first:** Claude has never opened it in a browser (the automated session couldn't start the preview server). Start on `/courts/indoor` signed in as Admin, and as a Bookings-only sign-in to see the Start picker begin at the half hour under way today.
	- Review in RTC-08 as an amendment to pattern 14 (and 43's Pickers line), not a new pattern.
2. **RTC-15 step 6, the other booking types** (after 5a is approved): Permanent Court Time (Group Name, "PCT" when picked, Repeat), Class / Program (the program picker with "Use '{typed}'", grouped Juniors / Adults & Seniors / Club Events), Private Lesson (Instructor, Players with rates), and Closed for one court with a reason (RTC-04 "Booking types", "Booking dialog (staff)"). Repeat and series are step 9, so Repeat isn't offered yet unless Terry says otherwise. `BookingSave` takes the type; `StaffBookings` already words every type, and `PublicBookingView` already shows each type's public label.

## Later (not blocking)
- **Phone Full Schedule:** remember the page of courts per site for the browser tab, instead of resetting to Courts 1–2 on another day or view (a few lines; say if you want it).
- **Member list import:** you provide the club's members as a CSV; Claude writes a one-time import (RTC-15 step 15).
- **What's New items:** you're adding more on the site; say when you're done and `WhatsNewImport` takes them in (RTC-07 log).
- **Split a player's rate** (RTC-04, RTC-10 question 4): a prototype of the manual Split for the club, now that RTC-15 step 5 is approved; say when.
- **Event times** after Phase 4 (RTC-07 log, RTC-01 Events).
- **Final Polish**
	- **Refresh flicker (Terry, 2026-11-27; moved here 2026-11-28):** on a refresh, Home jumps. Claude's guess, not measured: content changes height after the first paint (the Archivo font swapping in and rewrapping the hero heading, the banner's stacked lines collapsing to one, flyers being cut once their images load, the hero photo arriving), and with a restored scroll position the view moves with it. The server can pick the banner's random line for everyone and render the others hidden, so the strip never collapses; the script then only rotates when motion is on (tried once and reverted). First step: measure the shifts in the browser (layout-shift entries), then pick a fix.
		- **The font (Terry, 2026-11-28: why does it swap, can we serve it ourselves or use a standard font?):** Archivo comes from Google Fonts with `display=swap`, so the page paints in the fallback (`system-ui`) and repaints when Archivo arrives. Serving the font file from the site (a `woff2` in `wwwroot`, cached by the browser like any file, preloaded in `_Layout`) removes the trip to Google, but a first visit still waits for the file. Adding `size-adjust` metrics to the fallback, so it takes the same space as Archivo, or `font-display: optional` (keeps the fallback if Archivo isn't ready in time), stops the rewrap. A standard font with no download (Arial, Segoe UI) loses the narrow headings the design uses. Claude's lean: self-host plus fallback metrics, decided after measuring.
	- **Image picker review:** Terry reviews every place an image is picked and may change which folder each opens on (RTC-03 Media plan).
	- **Hero photos:** the importer seeds one photo per site's Hero list (RTC-07 log); Terry picks the rest on each site's Site Details (`/admin/indoor/details`, `/admin/outdoor/details`) and the importer's list is updated to match.
	- Pros' Role and start year are empty today, so no line shows under any name (RTC-10 asks the club for start years).
	- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
	- **Event galleries on the Home page:** maybe a "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21), reusing the photo viewer.
	- Session editor at phone width: stacks into one column for now; Terry reviews all mobile rendering after the first release.
- **Patterns:** review and apply design patterns as needed (RTC-05).
	- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
	- **Public pages** get kat-frontend-design prototypes first (RTC-00); each sets its staff Edit link (pattern 32), uses `Public/_PageHead`, and adds its components to the sheet (pattern 34), and each admin page with a public page sets View Site Page (pattern 39).
	- The club's questions and presentation notes (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it; the presentation comes when you hold it.
