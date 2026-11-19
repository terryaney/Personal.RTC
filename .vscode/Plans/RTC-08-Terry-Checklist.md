# RTC: what Terry owes

Refreshed 2026-11-18 (sixth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle").

**This session's answers (given in chat) were recorded in:** RTC-03 (the approved price-list pages in the `/admin/prices` row; grip reordering and the text-or-icon row buttons under Admin rules, for every list), RTC-07 (`IsDeleted` on `PriceGroup` and `PriceItem`; token names `{site}.{group}.{item}.{field}`). The earlier Court Details commit is in as `1cff320`.

## 1. Token names: the site prefix
Claude recorded `{site}.{group}.{item}.{field}` (e.g. `indoor.strings.head-fxp.price`), keeping the `indoor.` prefix from RTC-07's 2026-11-16 example, since staff text on a site page could name the other site's values. Drop the prefix and let a page's own site be implied? (→ RTC-07) →

## 2. Commit waiting for your OK
Not committed yet, one commit: "Prototypes: Pro Shop price lists", with the prototype, these plan updates and the `prototypes` preview server in `.claude/launch.json` (Claude's browser serves the repo on port 5070 to show prototypes). →

## Next from Claude (nothing to answer yet)
- **Build the Pro Shop pages** from the approved prototype, for review as one pattern: `PriceGroup`/`PriceItem` `IsDeleted` and a re-import, the Pro Shop table, group and item pages, the grip (a reorder JSON handler with the antiforgery header) and the row buttons in `admin.css`/`admin.js`, with Membership Dues and Court Rates switched to the grip and the new buttons in the same change (→ RTC-05 pattern 15 update, new pattern for drag).

## Later (not blocking)
- Staff help pages, one per admin page, once the admin pages settle (RTC-03).
- Pro Shop and Birthday Parties photos: placed once those pages exist (RTC-07, 2026-11-16).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- When the `PageText` pattern adds value tokens, deleting a due, rate, price group or item whose Data Value Key is used in text should warn first.
- A member list for bookings (RTC-04) may start as a fake list behind the picker, with free text for guests.
- Picker extras when a page needs them: search box, groups with headers, multi-select, icons, typed text (RTC-05 pattern 14).
- The lessons and parties pages reuse the price-group layout under each service's text (RTC-03 `/admin/lessons`).
