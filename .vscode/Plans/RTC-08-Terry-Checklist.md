# RTC: what Terry owes

Refreshed 2026-11-18 (fourth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle").

**Last review's answers were recorded in:** RTC-05 pattern 14 (picker design, plus "None" for optional pickers), pattern 15 (soft delete kept for every list row; Membership puts fees first), RTC-07 (soft delete decision), RTC-03 (fees first, "Membership" and "Charged" labels, pickers, price lists wait for a prototype), RTC-01 (Picker component), RTC-00 (old branch deleted). The dues work is committed (`1a65719`). Claude stopped your F5 once this session to build.

## 1. Review the picker (RTC-05 pattern 14)
Built on Charged (Membership Due editor) and Brochure (Site Details). Checked in the browser: mouse and keyboard picking, type-ahead, Escape, the red border and error-list link after a failed save, the unsaved-changes dialog, and saving Brochure as None and back.

**Files:**
- `src/wwwroot/js/admin.js`: the picker block. For each `select[data-picker]` it builds a `.dropdown.admin-picker` after the select (a `form-select` button and an `admin-menu` list), hides the select, and keeps the two in step. Picking sets the select's value, so the form posts exactly as before.
- `src/wwwroot/css/admin.css`: `admin-picker-*` rules (left-aligned button text, muted placeholder, list as wide as the button with a 20rem scroll, check only on the chosen row); the chosen row shares the `…` menu's bold and green check.
- `Membership/Due.cshtml`: `data-picker` on Charged. `SiteDetails/Index.cshtml`: `data-picker="optional"` on Brochure, its empty option renamed "(none)" → "None", and `BrochureRule` reads "…, or None."

**Choices Claude made to keep going (say if any should change):**
- The select's `id` moves to the button, so the label and the error list's links (`#Input_Period`) land on the button. Clicking the label focuses the button rather than opening the list, like a native select.
- On the closed button, ↑ or ↓ opens the list on the chosen row (a native select would change the value instead). Typing a letter on the closed button picks the match straight away, as a native select does; with the list open it only moves to it.
- Home and End jump to the first and last row. Tab closes the list and moves on.
- Bootstrap's own dropdown handles opening, closing, Escape and outside clicks; no popup code of our own.

Approve as built? (→ RTC-05 pattern 14) → Y

## 2. Fees first: Court Details too?
Membership now shows its fees first, then the dues list. Court Details still lists rates first, then the Reservations settings. Should every pattern 15 page put the parent's fields first, or only Membership? (→ RTC-05 pattern 15) → All patterns  

## 3. Commit waiting for your OK
Not committed yet, one commit: "Admin: picker for drop-down lists (RTC-05 pattern 14)", with these plan updates. -> OK

## Next from Claude (nothing to answer yet)
- **Price lists prototype:** once the picker is settled, Claude builds an HTML prototype in `.vscode/Prototypes` with the real Pro Shop groups, showing both versions side by side: A from approved patterns only (group headings with Edit Group and ↑ ↓, item tables, editors on their own pages) and B with drag to reorder and rename in place. You pick one there (→ RTC-03, RTC-05).

## Later (not blocking)
- Staff help pages, one per admin page, once the admin pages settle (RTC-03).
- Pro Shop and Birthday Parties photos: placed once those pages exist (RTC-07, 2026-11-16).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- When the `PageText` pattern adds value tokens, deleting a due or rate whose Data Value Key is used in text should warn first.
- A member list for bookings (RTC-04) may start as a fake list behind the picker, with free text for guests.
- Picker extras when a page needs them: search box, groups with headers, multi-select, icons, typed text (RTC-05 pattern 14).
