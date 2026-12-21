# RTC: what Terry owes

Refreshed 2026-12-21 (overnight run). Record review notes after the arrows. RTC-00 describes how approved decisions are filed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](../AgentGuidelines/RTC-00-Goals-and-Decisions.md) (decisions, session rules, and which guideline covers which area), then only the guideline sections the next step's "Read:" hint names. Plans holds only Terry's working docs (08, 10, 11 and any sub-plan); the current rules are in `.vscode/AgentGuidelines/`; `Implemented/` is history.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Next:** answer "Waiting on you" (the RTC-20 tweaks are built; RTC-20 moves to `Implemented/` once they are filed). rtc.db is the source of truth for programs and their courts: run **Create Snapshot** before any re-import that should keep newer scheduling (RTC-07 Import mapping). **Read:** RTC-04 Booking dialog, Court display and Reports, RTC-03 staff list. Then discuss **Test DB environment**, draft Preview, and database backups under "Later from Claude".
- **Never:** Delete anything from 'Later from Claude' section unless specifically approved.  I don't want my notes removed and then I have to remember what to go review.  Sometimes your 'waiting on you' summaries don't cover everything I mentioned.

## Waiting on you

Everything below was built from [RTC-20](RTC-20-Tweaks-2026-12-21.md) on 2026-12-21; items 1-4, 6, 7 and 11 were checked in the browser and VerifyMembers passes. Say if anything should change.

- **Staff menu (1):** Name | Staff Dashboard, Member Directory | Court Display(s) | Edit {page} | Start Outdoor Rain Plan, Close {site} Now | Sign Out. Answer goes to RTC-03.
- **Chip menu (2):** Edit This One, Edit This and All That Follow | Release Part of Booking (red, Class / Program only) | Cancel This One, Cancel This and All That Follow (red). A single booking keeps Open Booking and Cancel Booking. Cancel This and All That Follow has its own confirm with the same optional Reason. "Release Part of Reservation" is now "Release Part of Booking" everywhere in the app (the audit row's wording is unchanged). Answers go to RTC-04.
- **Birthday Party (3):** a new booking type, listed as Reservation, Private Lesson | Birthday Party | Permanent Court Time, Class / Program | Closing. It has an optional Instructor and no ball machine or repeat. Hosts replace Players, each host is on the Custom rate with a typed hourly price, and hosts pay no guest fee. Its chip is pink with confetti dots, with a legend entry on Court Availability and the display. Decisions made: hosts are optional; birthday parties send the reservation emails; the Booking Saved dialog says "Host(s)". Answers go to RTC-04.
  - Your question: a typed program name is stored only as `ProgramName`, with no link to a real program. It shows on the chip, but the program's reports and Schedule Session never see it.
- **Pro My Bookings (4):** a staff entry's `"Pro": "<pro slug>"` (for example `korni-staniszewska`) adds that pro's private lessons and birthday parties to My Bookings on Court Availability, with the students or hosts under With Who. Their own bookings as a member still show. It works even when the pro has no member record. Checked in the browser by giving your staff entry Korni's slug for the test, then removing it. The `Pro` values still need adding to `appsettings.Azure.PROD.json`, which only you edit. Home's My Bookings is for members only and is unchanged. Answers go to RTC-03 / RTC-04.
- **Staff as members (5):** the Members and Sample imports now add every staff person in `src\appsettings.Azure.PROD.json` whose name or email isn't already a member, with Indoor Individual and Outdoor Adult memberships (RTC-07 Import mapping). A Sample import ran: Korni Staniszewska, Yuki Shilotzky, Tim Butorac, Jeff Butorac and "Front desk" were added; you and Tom were skipped. Decide whether shared logins like "Front desk" should be skipped (a rule is needed, since the importer can't tell them from people). Younger staff who belong to a family membership will need moving by hand for now.
- **Court Display (6):** chips have no times. A reservation shows only its names. A lesson shows "Private w/John S." over its students. A party shows "Birthday Party" over its hosts. PCT shows only the group name. A class shows its title. Names are listed with commas on as many lines as fit, with "..." and a navy +N chip when some don't fit. Possibly missed: a class's Court Display lines (such as "QS1 4:00-4:45") still show under its title, a closure still shows its reason, and a birthday party doesn't show its instructor. Players' names stay in full; only the instructor is shortened. Answers go to RTC-04.
- **Court Audit (7):** Program Court Assignments has **As Of** (today or later) and a **Next Sessions** switch: each program's session after the one running on that day, or the next season for schedules without sessions. Answer goes to RTC-04.
- **PCT group upcoming bookings (11):** a group's admin page lists its upcoming bookings under Add a Member: the date (a link to Court Availability), the time and the courts. Answer goes to RTC-04.
- **Demo features (8):** review [RTC-21](RTC-21-Demo-and-Debug-Features.md), which lists what is hard-coded on for the demo, what needs a debugger or Development, and what non-role pages do for signed-in staff, with a before-production summary.
- **Club questions (9):** [RTC-10](RTC-10-Club-Review.md) "Questions for the club" now holds the presentation script's questions, grouped as Before release, As soon as possible after the review, and Watch for / feature requests (first pass, for your review). The script moved to `Plans/Implemented/RTC-19-Club-Presentation-Script.md`.
- **Help note (10):** How-It-Works has "Instructional Leagues 3.0 night (the L-shaped booking)", with the steps for both the booking dialog and Schedule Session.
- **IBM (11):** the importer still builds IBM on every import except No Data, until production.

## Later from Claude (in this order)

1. Review all data keys and determine which ones to fill in and get as part of permanent (original) import rule.

What decides it: only that hardcoded list plus the keyed rows. Anything else on the dashboard can't be used as a token.

  Dashboard data that can't take keys at all: Programs (prices, dates), Seasons (dates, hours, ball machines), Site Details (name, tagline, address, map link), Max Active Bookings, Events and occurrences (dates, cost, deadline), Pros, and Booking Details windows.

Rows that could have keys but don't (current DB)

  Membership Dues: all 10 (Indoor: Individual, Junior, Couple, Family, Senior 65 and up, Senior Couple; Outdoor: Family, Adult, Senior, Student).
  
  Price Groups: all 5 (Stringing Services, Strings, Private Lessons, Parties, Birthday Parties).
  
  Price Items: all of Stringing Services (8), Strings (15), Parties (1) and Birthday Parties (3). The 4 Private Lessons items do have keys (member-hour and so on), but their group has none, so they can't be used either.
  
  Court Rates: all keyed.

2. **Test DB environment:** need concept of a test db environment where I can completely play around.  If ?test=1 and someone is loggged in we should just append `_Test` to the `DataPath` property.  So we'd want to anchor test=1 on all html anchors that are generated.  Camelot Core repo had a CamelotAnchorTagHelper.cs file.  You can read implementation, I don't want project ref just to get this feature...but decide if you want to just replicate it or if you have a better suggestion to support this.  Or maybe...

In Seasonal Maintenance Mode, your changes (next year's prices, hours, programs) go to a private draft, and the public pages keep showing live until Apply. Preview would be a switch for signed-in staff that shows the public site from the draft, with a banner and a link back to live, so you can proofread before publishing. It was planned for after the public pages exist and before cutover, and they exist now. [RTC-12](../AgentGuidelines/RTC-12-Brochure-Drafts.md#how-it-works-for-staff)

I want to also discuss a 'backup' plan for dbs in addition to our draft.  i.e. how often do we back up and what is cost and is it a scheduled windows job or what.

## Later (not blocking)
- Schedule Questions
- Instructional League's 2.5 Wed - I scheduled courts 3-5 normally, but assume you drop each night based on attendance like the court sheet I have?
- Instructional League's 3.5s Thurs - Same, I scheduled courts 4-6 normally, but assume you drop each night based on attendance like the court sheet I have?
- Boot Camp - Monday Night - brochure says 8-9, court sheet said 8-930, did latter
- Drill and play - mon only took crt 2 assuming crt 1 was adult lessons
- Big Dogs on Wed - I scheduled courts 3-4 normally, but looks like maybe just release 30 mins this week due to demand?  
- Big Dog on Saturday - I scheduled courts 5-6 normally, but looks like maybe just release 30 mins this week due to demand?

- Senior Doubles - Is this scheduled on the fly based on attendance?
- (no photo) Adult Group Lessons - Had a Thurs 10-11 morning class on brochure but I couldn't find on my sheets, I removed from session 4 (only) assuming this was because of low demand
- (no photo) Live Ball, Cardio, Boot Camp - I made default schedule import Sep 8, 2026 - May 22, 2027, skipping Nov 23-28 and Dec 21-Jan 2 - same as Instructional Leagues was set up.

- Documentation
	- I need to produce documation for staff on how to use the admin dashboard and reports.  Also, there is prototype for What's New Layout in Documentation folder that needs to be formalized into more of a structured guide.
	- Maybe copy the pattern I did for KCC, searchable help etc.
- **Final polish:**
	- **Image picker review:** you check which folder each image picker opens on (RTC-03 Media plan).
	- **Hero photos:** you pick each site's hero photos on Site Details; the importer's list then matches.
	- **Decide on 15 Min Increments:** determine if booking and schedule times should be in 15-minute increments to support QuickStart 45min classes and finer grain of scheduliing and who gets to use '15 min' increments?  Everyone?  Only QS?  Ask club.

		  **Reply** Covered by [RTC-10](RTC-10-Club-Review.md) question 13: the club's answer decides it (2026-12-07).
	- **Pro Shop hard-coded to Indoor:** the RTC dashboard's Pro Shop edits Indoor's rows, sits on Indoor's checklist only (as RTC › Pro Shop) and goes live with Indoor's Apply. Outdoor's Pro Shop data stays in the database unused. Revisit if the club ever runs two shops (Terry, 2026-12-19).
- **After First Release**
	- **Refresh flicker:** Home jumps on refresh; measure layout shifts, then likely self-host Archivo with fallback metrics (RTC-08 history, 2026-11-28).
	- **Phone review:** you review all mobile rendering after the first release (the session editor stacks today).
	- **Court Time Adjustment:** on a past booking's edit, a selector to shorten the played length (original minus 30m, minus 60m, and so on, down to but not including 0m; the full time removed is just Delete) without court availability checks (Terry, 2026-12-06).
	- **Rain plan:** Move Inside for outdoor classes and lessons, the Home banner and Move Back Outside. Deferred while outdoor courts are not in use (RTC-04).  Make sure it mentions that this menu is only shown (normally) when there are programs and/or privates scheduled for 'today' at the Outdoor site.
