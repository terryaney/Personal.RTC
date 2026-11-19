# RTC: what Terry owes

Refreshed 2026-11-18 (seventh pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle").

**Last review's answers were recorded in:** RTC-07 (token names keep the site prefix: `{site}.{group}.{item}.{field}`). The price-list prototype commit is in as `f5a62fc`.

Nothing is waiting on you right now.

## Next from Claude (nothing to answer yet)
- **Build the Pro Shop pages** from the approved prototype (`.vscode/Prototypes/admin-price-lists.html`, RTC-03 `/admin/prices` row), for review as one pattern: `PriceGroup`/`PriceItem` `IsDeleted` and a re-import, the Pro Shop table, group and item pages, the grip (a reorder JSON handler with the antiforgery header) and the row buttons in `admin.css`/`admin.js`, with Membership Dues and Court Rates switched to the grip and the new buttons in the same change (→ RTC-05 pattern 15 update, new pattern for drag).

## Later (not blocking)
- Staff help pages, one per admin page, once the admin pages settle (RTC-03).
- Pro Shop and Birthday Parties photos: placed once those pages exist (RTC-07, 2026-11-16).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- When the `PageText` pattern adds value tokens, deleting a due, rate, price group or item whose Data Value Key is used in text should warn first.
- A member list for bookings (RTC-04) may start as a fake list behind the picker, with free text for guests.
- Picker extras when a page needs them: search box, groups with headers, multi-select, icons, typed text (RTC-05 pattern 14).
- The lessons and parties pages reuse the price-group layout under each service's text (RTC-03 `/admin/lessons`).
