# RTC: what Terry owes

Refreshed 2026-12-02 (ninety-ninth pass). This is the only list of what's waiting on Terry, and its "Start here" is how every session begins. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file (all but "Start here", which it updates) and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](RTC-00-Goals-and-Decisions.md) (goals, decisions, session rules), then the plans the next step names. Memory applies.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Now:** Phase 4, court reservations, following [RTC-15](RTC-15-Bookings-Build.md). Terry reviews each step before the next.
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Where it stands:** steps 1 to 12 and event times are approved. Members and Guest Audit, including Presentation controls, are approved as built. The database is disposable for testing; mock members and past guest visits remain. The real member CSV import remains deferred.
- **Next:** discuss pro-led drop-in groups. Then complete the Booking email HTML prototype and the CSV-only Bookings report, plus other small items Terry adds. Do Presentation polish after those items. Rain plan is deferred while outdoor courts are not in use.

**Review answers filed (2026-12-02):** Members and membership scope, User Merge Support, Guest Audit display and rules are approved; see RTC-04, RTC-05 and RTC-11. The Guest Audit groups people by visits in the selected period, not when their guest record was created.

**Latest member edits built:** Active is removed. Guest means no membership row at that site, not a person flag; every membership row requires a dues link. No Charge belongs to each site and is disabled for guests. The editor creates rows only for selected membership types and removes a site's row when Guest is saved. Booking saves never create memberships. Members means a membership at either site, Guests means neither, and PCT requires membership at its own site. Column sorting, contact phone lines, whole-view CSV and importer-owned Reed/Bennett/Ellis households remain.

**UI follow-up (2026-12-02):** Activity uses page scrolling, with no internal vertical scrollbar or redundant zero-booking/page summary. List-to-member links carry a one-level `returnUrl`; Save and Cancel preserve view, filter, sorting and page, falling back to the last valid page if an edit empties it.

**Membership schema applied (2026-12-02):** Terry approved no-row-as-Guest and a required dues FK. Contact/display preference stays on Member; No Charge and primary fields stay on Membership. The local database was backed up and upgraded without resetting it: 6 guest-only memberships removed; all 61 people, 116 actual memberships and 684 booking-player snapshots preserved. Financial membership management remains a separate future decision.

**Dues counts (2026-12-02):** with Full Membership on, each site's Membership Dues table shows member counts by type. Household types count only primaries, with a separate warning count for people who are neither marked primary nor assigned to one. No names or member links are shown. Counts stay live during brochure maintenance and are hidden in simple mode.

**Presentation changes (2026-12-02):** the Admin username menu on both the public site and dashboard has User Merge Support and Full Membership, both off by default and remembered in this browser. Simple mode has Member and No Charge per site, hides type/primary pickers, household listings, P badges and dues counts, and uses Member/Guest in the list/CSV. Existing types/links stay stored; new rows use Indoor Individual or Outdoor Adult. Full mode restores the current household UI. Merge now hard-deletes the source guest after moving references, preserving booking values and audit history. No database reset or retroactive purge was performed.

**Presentation prototypes:** the three confirmed pages are served from `wwwroot\prototype` and open in new tabs from the same menu. Past Events calls the earlier option Album Grid and labels Side List as Current. Flyers offers 450px Width Cap, Full Column Width and Show More (Current), with notes explaining when the first two look identical. RTC-10 contains the demonstration script, membership scope/trade-offs and prototype links.

## Waiting on you
No decisions are waiting on you before the next task. The next discussion is pro-led drop-in groups (below).

## Next from Claude (in this order)
1. **Discuss pro-led drop-in groups:** review what the current booking types can do, then decide whether this needs a class/event or a separate Group, how staff record member/guest names after the start following roll call, and how attendees pay. Existing Private Lessons can hold multiple players but do not support roll call or attendance-based charges. Discussion only; no implementation until scoped. (RTC-04, RTC-10 question 11, RTC-11.)
2. **Booking email prototype:** build an HTML email-reader prototype and add its link to the Admin Presentation menu. Sending through Zoho remains later work after an email provider is configured (RTC-04, RTC-15 step 16).
3. **Bookings CSV:** implement the CSV-only report for Day, Current Week, Last Week, Current Month and Last Month, including ball-machine and fee information. Include bookings left in closed time as "Cancelled by closure" and add temporary importer-owned sample data to demonstrate it (RTC-04 Reports).
4. **Other small items:** address additional small items Terry identifies before Presentation polish.
5. **Presentation polish:** revise the presentation script, show selected prototypes and build safeguards, then cover the public site and admin training. Do not request the final member file until after the presentation (RTC-10).
6. **Weekly hours as JSON:** store a season's weekly hours on `SiteSeason` like a program's, so History shows and restores them; complete before release.
7. **Remaining step 14 reports:** day sheet, Fees, Use and Ball Machine, each printable and as CSV (RTC-04).
8. **Phase 5, cutover:** email through the club's Zoho account (Azure email service as fallback; SPF, DKIM), Hosting Bundle, staging site, club content review, swap `/rtc`, keep `/rtc-old` 30 days, and set up the court display shortcut (RTC-02).
9. **Rain plan:** Move Inside for outdoor classes and lessons, the Home banner and Move Back Outside. Deferred while outdoor courts are not in use (RTC-04).

## Later (not blocking)
- **Final polish:**
	- **Refresh flicker:** Home jumps on refresh; measure layout shifts, then likely self-host Archivo with fallback metrics (RTC-08 history, 2026-11-28).
	- **Image picker review:** you check which folder each image picker opens on (RTC-03 Media plan).
	- **Hero photos:** you pick each site's hero photos on Site Details; the importer's list then matches.
	- **Pros' Role and start year:** empty until the club answers (RTC-10).
	- **Preview of a draft** on the public site (RTC-12).
	- **Event galleries on Home:** maybe a "recent activity" carousel (Terry, 2026-11-21).
	- **Phone review:** you review all mobile rendering after the first release (the session editor stacks today).
	- **Patterns:** public page usage cards titled "{Page Title} · {url}" (pattern 19); every public page keeps its Edit link, `_PageHead`, component sheet entry and View Site Page (patterns 32, 34, 39).
- **The club:** the presentation and questions (RTC-10) and the page-by-page review (RTC-09), once the public site is in beta and you've reviewed it.
- **Not planned yet:** RTC-11 lists ideas set aside (packages and punch cards, payment notifications, booking history page, and others). Pro-led drop-in groups are next for discussion, not approved for implementation. RTC-10 also asks whether the club wants a racket stringing tracker.
