# RTC: what Terry owes

Refreshed 2026-11-18 (third pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle").

**Last review's answers were recorded in:** RTC-03 (Membership Dues built; the `Key` field is labelled **Data Value Key** everywhere, renamed on the rate and due editors), RTC-05 patterns 14 and 15 (history labels and dues approved), RTC-07 (`MembershipDue.IsDeleted`, pending your answer in 2 below). `rtc.db` is re-imported with the dues column. You can let Claude stop your F5 when it blocks a build (`.vscode/dev-notes.md`).

## 1. First in the next session: a picker like KCC's (new pattern)
Today's Charged box is Bootstrap's native `<select>`: its "Pick one" can be chosen, and the open list is the browser's own, which doesn't match the `…` menu. Proposal, based on KCC's `picker.ts` (a dropdown button over a styled list):
- **Markup stays a `<select>`** with `data-picker`, so model binding, the rule messages and the unsaved-changes guard keep working unchanged, and the page still works if the script fails.
- `admin.js` hides the select and puts a button in its place, styled like a `form-select`, showing the chosen option, or the placeholder in muted grey when nothing is chosen.
- The button opens a Bootstrap dropdown styled like the `…` menu (`admin-menu`): one row per option, the chosen one with the green check. The placeholder (`<option value="">`) is never a row, so it can't be picked; it only shows on the button.
- Keyboard: arrows move, Enter picks, Escape closes, typing a letter jumps (KCC's behaviour). A field with an error gets the red border like other boxes.
- Single select only for now. Later, when asked: search box, groups with headers, multi-select, icons, and a picker that also accepts typed text (the member list with free-text guests: public players, Mayo Fellows).
- Every `<select>` in admin uses it (Charged, Brochure on Site Details). Recorded in RTC-05 pattern 14 once approved.

Build it this way? (→ RTC-05 pattern 14, RTC-01) → Y

## 2. Your question: why do dues need soft delete?
Because of Restore, not bookings. History only shows and restores cards for rows that still exist: a hard-deleted due would drop out of View History entirely, so a mistaken delete couldn't be undone, while every other save on the page can be. Rates need it for that **and** for bookings. Later, value tokens are a second reason: staff text can name a due by its Data Value Key.

The alternative is a real delete where History keeps the whole row and Restore re-inserts it. That works for any table without an `IsDeleted` column, but it's a new pattern, and a re-inserted row gets a new id. Recommendation: keep soft delete for every list row staff can delete (pattern 15 as written). Keep it, or switch to real deletes? (→ RTC-05 pattern 15, RTC-07) → Keep

## 3. Carried over (no answers yet)
- [ ] **Price lists (next plain form):** RTC-03 planned one page with **drag to reorder** and **rename a group in place**, both new patterns. Proposal using approved patterns only: a **Pro Shop** section in the Indoor sub-nav (`SiteSections` gains a per-site filter, since Outdoor has no price groups); each group is a heading with **Edit Group** and ↑ ↓, then an admin table of its items (↑ ↓, Edit, Delete, **Add Item**); **Add Group** at the top; group and item editors are their own pages (Name/Label, Data Value Key, Price, Note); text-only items stay. Service price groups come later with their service pages. Build it this way, or prototype drag and in-place rename first? (→ RTC-03, RTC-05) → I think I need proto type...I can't really visualize all this.
- [ ] **Dues list above the fees:** pattern 15 puts the list first and the parent's fields below (your re-org had fees first). (→ RTC-05 pattern 15) → Fees first
- [ ] **Dues' label field is called "Membership"** on the form and list, and the period field "Charged". (→ RTC-03) → Y
- [ ] **Old branch `rtc-phase2-admin`** (same commit as an earlier `main`): delete it, or leave it? → Delete

## 4. Commit waiting for your OK
Not committed yet, one commit: "Admin: Membership Dues list and editor, history shows form labels, Data Value Key label, blank-name crash fix" (with these plan updates).

You can commit now.

## Later (not blocking)
- Staff help pages, one per admin page, once the admin pages settle (RTC-03).
- Pro Shop and Birthday Parties photos: placed once those pages exist (RTC-07, 2026-11-16).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- When the `PageText` pattern adds value tokens, deleting a due or rate whose Data Value Key is used in text should warn first.
- A member list for bookings (RTC-04) may start as a fake list behind the picker, with free text for guests.
