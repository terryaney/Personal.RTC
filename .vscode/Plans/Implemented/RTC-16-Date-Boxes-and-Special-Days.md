# RTC: date boxes and special days (build plan)

Written 2026-12-05 from RTC-08 "Next from Claude" item 1. Two parts, built in order. **Part A stops for Terry's review before Part B starts.** RTC-00's rules apply: work on `main`, no commits until Terry asks, stop the preview server before ending a turn, no comments beyond Terry's code-comment rule, no en or em dashes.

**Part A approved (Terry, 2026-12-05)**, with calendar keys and Enter no longer submitting added in review. Where RTC-05 pattern 14 differs from Part A below, pattern 14 is current.

**Part B approved (Terry, 2026-12-05)** and filed in RTC-04, 05, 07 and 12. Part C, the special day start date he asked for in that review, is below. **Part C is superseded by [RTC-18](RTC-18-Simplify-History-Deletes-Series-and-Scheduling.md) (2026-12-05): its `SpecialDayStart` table and start date were removed with Schedule Session.** Every part is finished; the rules live in RTC-04, 05, 07 and 12.

Terry's answers (2026-12-05):
- A special day uses its schedule's session dates and breaks. It gets no dates of its own.
- The date box takes typed `m/d/yyyy` and reformats it to `12/5/2026` on blur.
- The staff booking dialog's Repeat Until and Reschedule Booking Date are converted too.

**Suggested model:**
- Part A: Sonnet at **high** effort.
- Part B: Sonnet at **high** effort works. Use Opus for B3 if you want the safer option: Auto Schedule's series matching is the subtle part.

---

## Part A: date boxes

Every staff date input becomes a Bootstrap input group: a text box with the calendar icon as its suffix, and no border or background between the two. The icon opens the same day, month and year calendar as the Courts page date (`Scripts/shared/date-picker.ts`).

### Design: the native input stays in the markup (as RTC-05 pattern 14's pickers keep their `<select>`)
- Every `input[type=date]` keeps its markup, `asp-for`, `asp-format="{0:yyyy-MM-dd}"`, `name`, `min`, `max`, `required` and `data-*`. The server doesn't change, and scripts keep reading and writing the native input's ISO `.value`.
- A script hides the native input (`hidden`) and inserts this right after it:
  ```html
  <div class="input-group {look.group}">
    <input type="text" class="form-control" inputmode="numeric" autocomplete="off" placeholder="m/d/yyyy">  <!-- no name -->
    <button type="button" class="btn {look.button}" data-bs-toggle="dropdown" data-bs-auto-close="outside" aria-label="Choose a date">
      <svg aria-hidden="true"><use href="{look.icon}" /></svg>
    </button>
    <div class="dropdown-menu rtc-calendar"><!-- head: ‹ title ›, then body, as _DatePicker.cshtml --></div>
  </div>
  ```
- The native input's `id` and `aria-describedby` move to the text box, as the picker moves a select's id to its button, so `<label for>` still works.
- Any script that finds a moved id (`getElementById`, `#id` selectors) switches to the input's `data-*` attribute. Grep for `rtcBookUntil`, `rtcBookRescheduleDate`, `program-auto-first`, `program-auto-last`, `dp-first` and `dp-last`.

### Typing
- Accept `m/d/yyyy`, `m/d/yy` (read as 20yy) and a pasted `yyyy-mm-dd`.
- On blur or Enter, a valid date:
  - is rewritten as `M/d/yyyy`;
  - sets the native value to ISO;
  - dispatches `input` and `change` on the native input. That's what the unsaved guard and handlers such as `loadAvailability` and `loadRescheduleDate` listen for.
- Blank clears the native value.
- Text that isn't a date stays as typed. The box gets `setCustomValidity( "Type a date like 12/5/2026." )` and the native value is cleared.

### Validation
- On the native input's `invalid` event, copy its `validationMessage` to the text box's custom validity and call `reportValidity()` on the text box. That covers form submit and the existing `reportValidity()` calls in `booking-dialog.ts` (about `:1095` and `:1312`) with no change to them.
- A typed date outside the range gets "Choose a date from 12/5/2026 to 3/31/2027." (or just the one bound that's set).
- Read `min` and `max` live from the native input each time: `booking-dialog.ts` (about `:1252-1253`) changes them.
- A field the server rejected (`.is-invalid` on the native input) puts `.is-invalid` on the text box.

### Calendar
- Refactor `Scripts/shared/date-picker.ts` so the day, month and year rendering is shared by two modes:
  - **Link mode**, as today, for the Courts page (`startDatePickers`). It must behave exactly as now.
  - **Input mode**, new. Day cells are buttons that write the date, close the dropdown and focus the text box.
- In input mode:
  - The selected date and the first month shown come from the native value, or today when it's blank.
  - Allowed days come from the native `min` and `max`. With no bound, years run 10 either side of the selected year.
  - All of this is worked out again each time the dropdown opens.

### Programmatic changes
- Export `syncDateBoxes( scope? )`, which redraws every box from its native value. Also support a `date:refresh` event on one native input, as `picker:refresh` works for a select.
- After the places that set `.value` or `.defaultValue` from script, call `syncDateBoxes` or dispatch `date:refresh`. In `booking-dialog.ts` they're at about `:1251, 1277, 1317, 1385, 1404`.
- On a form `reset`, every box in the form resyncs on the next animation frame. That covers `program-auto-schedule.ts` (about `:118`).

### API and wiring
- New exports from `Scripts/shared/date-picker.ts`:
  - `makeDateBox( input, look )`
  - `startDateBoxes( look, scope = document )`, which skips inputs that already have a box
  - `adminDateLook` and `publicDateLook`, holding the group class, button class and icon: `#admin-i-calendar` for admin, `#rtc-i-calendar` for the dialog
- Wire them up in three places:
  - `admin.ts`: `startDateBoxes( adminDateLook )`, skipping `[data-book-form] input`, as `admin.ts:38` skips the dialog's pickers.
  - `booking-dialog.ts`: `startDateBoxes( publicDateLook, root )` beside `startPickers( publicLook, root )` (about `:148`).
  - `program-schedules.ts`: after the chip panel template with First Day and Last Day (about `:232-233`) is in the page, call `makeDateBox` on both inputs. Enter there must still call `done()`, after the box commits the typed date.

### CSS
- Move the `.rtc-calendar*` dropdown rules out of `rtc.css` (about `:4746-4840`) into a new `wwwroot/css/date-picker.css`.
  - `rtc.css` `@import`s it, as it does `court-schedule.css`.
  - `_AdminLayout.cshtml` links it next to `admin.css`.
  - `.rtc-day-label`, the Courts page's date button, stays in `rtc.css`.
- **One box look:** no border and no background between the text and the icon.
  - The text box gets `border-end: 0`.
  - The button gets the input's border colour on top, right and bottom, and a transparent background.
  - The focus ring wraps the whole group (`:focus-within`).
  - The icon is navy.
- Admin rules go in `admin.css` as `.admin-date-box`, beside `.admin-grid-search` (about `:774`). The dialog's go in `booking-dialog.css` as `.rtc-date-box`.
- The text stays left-aligned. A `.btn` suffix doesn't trigger the right-align rule for suffixed boxes (`admin.css` about `:239`).
- `admin-date-input` (`admin.css` about `:770`, max-width 12rem) moves to the group and applies to every admin date box, so none stretches full width.
- **Icons:** the dialog also renders on admin's Season and Exception editors (Reschedule, `_AdminLayout.cshtml` about `:70-75`). Make sure `#rtc-i-calendar` exists there. Include `_RtcIcons` in that block if it isn't already.

### Inputs converted
Only the icon include changes in Razor.
- Admin, bound with `asp-for`:
  - `BookingDetails/Rate.cshtml` (Available From, Until)
  - `Events/_OccurrenceFields.cshtml` (First Date, Last Date, Entry Deadline)
  - `Media/Image.cshtml` (Taken On)
  - `Programs/Index.cshtml` (Programs Start, Registration Opens, Registration Closes)
  - `Seasons/ScheduleException.cshtml` and `Seasons/Season.cshtml` (First Date, Last Date)
  - `WhatsNew/Event.cshtml` and `WhatsNew/Item.cshtml` (Show From, Show Until)
- Admin, unbound: `Reports/Bookings.cshtml` (date), and `Programs/_AutoSchedule.cshtml` (From, Through)
- Built by script: `Scripts/admin/program-schedules.ts` (First Day, Last Day)
- Booking dialog: `Pages/Courts/_BookingDialog.cshtml`, the Reschedule Booking Date and Repeat Until

### Verify Part A
Run `dotnet build`. Then in the preview, signed in (the preview sign-in memory says how):
1. Season editor:
   - Type `12/5/26` and leave the box: it shows `12/5/2026`.
   - Save and reload: the date is kept.
   - Leaving after an edit shows the unsaved prompt.
2. Every page listed above: the icon opens the calendar, a picked day fills the box, and the month and year views work.
3. Auto Schedule:
   - Changing From reloads the schedule slice.
   - Reopening the dialog resets the boxes.
   - A From before its `min` shows the range message.
4. Courts booking dialog: Repeat Until stops at the season's last date. On a Season or Exception editor, changing Reschedule's Booking Date reloads the day.
5. A server validation error turns the text box red.
6. The Courts page date picker above the week strip works exactly as before.

Stop the preview server. Then:
- Put a short review entry under RTC-08 "Waiting on you": what changed, where to look, and the files.
- Update "Start here".
- Offer a commit message.

### Record when Terry approves
- RTC-05 pattern 14 "Fields": "Dates use the date box (`shared/date-picker.ts`)".
- Add a date box entry to the `/admin/components` sheet. Add the missing `_DatePicker` entry too (pattern 34).

---

## Part B: special days booked on their own

A special day is a Weekly Hours `HoursRow` with a `Label` and exactly one day: Indoor JD's Advanced Saturday Match Play, and Indoor APD's Saturday Afternoon Live. Today:
- the row has no key;
- bookings, series and Auto Schedule ignore the label;
- Auto Schedule merges a special row into its level's regular choice (`AutoSchedule.cs` `WeeklyTimes`, about `:341-347`), so one court selection covers both.

The goal: a special day is its own choice in the booking picker and in Auto Schedule, with its own courts and series, and its label shows on Court Display. It uses its schedule's session dates and breaks.

### B1. A key for each special day (`src/Data/Models/`)
- `HoursRow.Key` (`string?`): set on special rows only, as "D7".
  - Add `SiteProgram.NewSpecialKey() => $"D{NextKey++}"` beside `NewLevelKey` and `NewScheduleKey`.
  - `Rekey()` keys the special rows after the schedules.
- `Booking` and `BookingSeries` gain two columns next to `ProgramScheduleKey` and `ProgramSchedule`, configured in `RtcDbContext` like their siblings:
  - `ProgramSpecialKey` (`string?`)
  - `ProgramSpecial` (`string?`, the label as saved)
  - There's no migration: the importer recreates the database.
- Weekly Hours editor (`Pages/Admin/Programs/Hours.cshtml.cs`, `Scripts/admin/program-hours.ts`):
  - `HoursRowInput.Key` round-trips through `EditorJson` and a hidden field.
  - On save, a special row keeps its key and a new special row gets `NewSpecialKey()`. A row switched back to weekly drops its key.
  - Any code that copies a schedule (search the callers of `NewScheduleKey(`) gives the copied special rows new keys.

### B2. Booking dialog (`Pages/Courts/Services/BookingDialog.cs`, `Scripts/rtc/booking-dialog.ts`, `BookingSave.cs`)
- **Choices** (`Choices()`, about `:228-253`):
  - Regular levels come only from rows with `Label is null`.
  - Add one choice per special row and level cell: "{Program} - {Label}" when the row has one level, otherwise "{Program} - {Label} - {Level}".
  - When the program has several schedules, put the schedule after the program, by the same rule as levels (RTC-04 "Half hours stay; levels and Court Display").
  - A single-level program still lists the program alone, then its special choices.
- **The choice's key:**
  - `ProgramChoice` gains `SpecialKey`.
  - The option value becomes `p:{id}:{schedule}:{level}:{special}`, with `special` empty for a regular class.
  - Update `programValue`, `programParts`, `fillChoices` and `fillFrom` to match.
- **Court Display:** picking a special choice fills Court Display with the label when the field is blank or still holds the previous choice's label.
- **Save:**
  - `Input` gains `SpecialKey`.
  - `LinkAsync` checks that the key exists in that schedule with that level, and sets `ProgramSpecial`.
  - `FillAsync` writes both to the booking and the series.
  - `BookingMove.cs` (about `:74-77`) copies them.
  - `ProgramOfAsync` restores them for Edit Booking and Book Again.
- **Names:**
  - `ProgramNames` resolves the current label from the key, like a level or schedule. It falls back to `ProgramSpecial` when the row was deleted.
  - The full name (Booking Saved, history) adds " - {Label}".
  - The Full Schedule title doesn't change. The label shows through Court Display.

### B3. Auto Schedule (`Pages/Admin/Programs/Services/AutoSchedule.cs`, `Index.cshtml(.cs)`, `_AutoSchedule*.cshtml`, `Scripts/admin/program-auto-schedule.ts`)
- **What a choice is:** a choice is now (schedule, level, special key or null).
  - `WeeklyTimes` takes the special key. Null means rows with `Label is null` only; a key means that one row.
  - `Week()` never chains a regular row with a special one.
- **Carrying the key:** `SpecialKey` goes through `ScheduleOption`, `AutoScheduleInput`, `OnGetScheduleAvailabilityAsync`, `ScheduleTargetAsync`, the menu's dialog data, and the script's `ScheduleAction`, `loadAvailability` and submit.
- **The menu:** special choices are listed under their schedule, after its levels, named as in B2. Each choice has its own status (Remaining, Previously Skipped, Complete).
- **Dates:** no change. `Dates()` already uses the schedule's sessions and breaks.
- **Matching:**
  - `MatchingBookings` also requires the same special key, where null matches null.
  - The "exactly one choice must match" rule counts special choices as choices.
  - `ForLevel` filters on the special key.
  - Extending a series and recovering skipped dates (`SameCourts` and the target lookup) also match on the special key.
- **New series and bookings** (the new `BookingSeries` and `MakeBooking`):
  - They set `ProgramSpecialKey` and `ProgramSpecial`.
  - Their `CourtDisplay` is the label, then any later-level text joined with ", ".
- **Courts:** each special choice has its own court selection and `PlannedCourts`. `SuggestedCourts` reads only that choice's own series and bookings.

### B4. Importer (`tools/Rtc.Import`)
- `SiteProgramImport`: the keys come from `Rekey()`. Nothing else changes.
- `SampleBookingImport.ClassTemplates`:
  - Stop merging the first label found into a regular template.
  - A special row makes its own template, with `ProgramSpecialKey`, `ProgramSpecial`, and `CourtDisplay` set to the label.
  - The series key includes the special key.

### Verify Part B
Run `dotnet build`, then re-import with sample data (the command is in `.vscode/dev-notes.md`).
1. Indoor JD:
   - The Schedule menu lists Advanced Saturday Match Play apart from the Advanced level.
   - Auto Schedule it on courts other than the regular class's. Its series and bookings carry the D key.
   - The regular Advanced choice no longer counts Saturday 2-3:30pm.
2. The Full Schedule on a Saturday shows the label under the class.
3. Booking dialog:
   - The picker lists the special choice.
   - Edit Booking reopens on it.
   - After the label is renamed in Weekly Hours, Edit Booking and Booking Saved show the new name.
4. Indoor APD's Saturday Afternoon Live behaves the same way.

Stop the preview server. Put the review entry in RTC-08 and update "Start here".

### Record when Terry approves
- RTC-07: the `Schedules` JSON gains `key` on special rows (Tables, Programs). Add the `Booking` and `BookingSeries` columns and a Decision log row.
- RTC-04: the picker under "Half hours stay; levels and Court Display", and "Auto Schedule from a program".
- RTC-05 pattern 43 "A booking's class, linked": add the "D" key.

### Known limit
Court Display is saved text. A label renamed later updates the picker, Booking Saved and history. The Court Display line on bookings already made keeps the old label.

---

## Part C: special day start date (built 2026-12-05; superseded by RTC-18 and removed)

Terry (2026-12-05): "Special day in Auto Schedule dialog should get optional start date. I don't want it in weekly hours."

- **Dialog:** a special day's Auto Schedule dialog has an optional **Start Date** date box above the Session table. Regular classes don't.
- **Effect:** class dates before it are left out of the count, the first-day schedule, the run, skipped-date retries and the menu status (`AutoSchedule.BuildPlan`, `Choice.StartsOn`). Skips already recorded on a series are kept.
- **Saved:** per menu choice (program, special day key, level key) in a new `SpecialDayStart` table (`src/Data/Models/SpecialDayStart.cs`, unique on the three). It is booking data: not in Weekly Hours, History or a maintenance draft. No migration: the importer recreates the database.
- **When:** a run saves it in the same transaction as its bookings and skips; a blank box removes it. Cancel at the conflicts saves nothing.
- **Nothing left to book:** when a changed date leaves nothing to schedule, the button reads **Save Start Date** and no courts are needed.
- **Known limit:** a Complete choice stays disabled, so a start date set too late can't be moved earlier from the dialog.

### Record when Terry approves
- RTC-07: the `SpecialDayStart` table (Tables, Reservations; the diagram) and a Decision log row.
- RTC-04: the start date under "Auto Schedule from a program".
