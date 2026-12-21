# RTC: what Terry owes

Refreshed 2026-12-21 (overnight run). Record review notes after the arrows. RTC-00 describes how approved decisions are filed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](../AgentGuidelines/RTC-00-Goals-and-Decisions.md) (decisions, session rules, and which guideline covers which area), then only the guideline sections the next step's "Read:" hint names. Plans holds only Terry's working docs (08, 10, 11 and any sub-plan); the current rules are in `.vscode/AgentGuidelines/`; `Implemented/` is history.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Next:** answer "Waiting on you" first. **Import Database** now offers Sample Bookings, Members and Programs; Members and Programs; Programs Only; No Data; and Create Snapshot (RTC-07 Import mapping). rtc.db is the source of truth for programs and their courts: run **Create Snapshot** before any re-import that should keep newer scheduling (it only reads rtc.db and rewrites `tools/Rtc.Import/InitialImportData/program-snapshot.json`). The club's member list goes in `InitialImportData/members.csv` in the same shape as the sample file. **Read:** RTC-07 Import mapping, RTC-03 Schedules, RTC-04 Schedule Session. Then discuss **Test DB environment**, draft Preview, and database backups under "Later from Claude".
- **Never:** Delete anything from 'Later from Claude' section unless specifically approved.  I don't want my notes removed and then I have to remember what to go review.  Sometimes your 'waiting on you' summaries don't cover everything I mentioned.

## Waiting on you

- Try **Release Part of Reservation** (built 2026-12-21 from the approved prototype): on Court Availability, a class chip's pencil > Release Part of Reservation. Checked in the browser on APD Tourney Group (Jan 12) without saving; VerifyMembers saves one. Decisions made, as the prototype had them: this date only; released hours just turn open, with no report or count; a middle court can't be released (no split); staff only, before or after the class ends, under the same past-day rule as other changes (staff back 4 days, Admin any day); optional free-text Reason; Class / Program bookings only, events included. The audit row is a Moved row reading "Released part of the reservation: {reason}". Say if any should change; answers go to RTC-04. The Court Time Adjustment idea under "After First Release" stays separate.
- **Programs that differ from what the importer makes** (found by importing into a scratch copy and comparing, 2026-12-21). The snapshot now keeps all of them; confirm none is a mistake (answer goes to RTC-07):
	- Indoor **Junior Development**: Session 2 removes Advanced Beginner Wednesday 5:00-6:00pm. Has bookings (39 series, 117 bookings).
	- Indoor **Group Lessons**: Session 4 removes Thursday 10:00-11:00am (not Wednesday 6:00-7:00pm as last noted here). Has bookings (4 series, 20).
	- Indoor **Live Ball Games**, **Cardio-Tennis**: an All Season session Sep 8, 2026 - May 22, 2027 with breaks Nov 23-28 and Dec 21 - Jan 2 (the workbook has no sessions). Bookings: 1 series, 20; and 2 series, 40.
	- Indoor **Boot Camp**: the same session, and the Monday evening class is 8:00-9:30pm (the workbook says 8:00-9:00pm). Has bookings (2 series, 40).
	- Indoor **Big Cat's Group**: the same session (the importer's is Sep 1 - May 31 with no breaks) and Maximum Drop-Ins 16 (importer 12). Has bookings (1 series, 20).
	- Indoor **John's 4.5's**: not in the importer at all; added by hand. Has bookings (1 series, 20).
	- Same as the workbook but with bookings: Indoor Advanced Player Development (13 series, 39), Drill and Play (3, 15), Instructional Leagues (5, 100), Quickstart (2, 10). No Outdoor program differs or has bookings.
- **Decisions made overnight** (say if any is wrong; answers go to RTC-07 or RTC-03):
	- The snapshot copies every column of each program, not only schedules, so names, prices and notes edited in the app also survive an import. A workbook program the snapshot lacks would stay as imported (none today).
	- The snapshot doesn't carry booking history (BookingAudit, 100 rows today) or IBM, which the importer already makes the same way.
	- In Sample imports, the two demo "conflict" reservations for Drill and Play Session 4 (Jan 19 Court 3, Jan 27 Court 4) are now left out, because your Drill and Play bookings hold those courts.
	- A special day's removed class reads "No Saturday Afternoon Live (Red) on Saturday 1:00-3:00pm", without the level when only one level has times that day.
- Check the **Remove a Class** picker (session editor on Schedules, or a session's row menu > Remove a Class): search, removed classes first, Enter or click to add or remove, "+N" when more than one is removed, and the tooltip listing them all. Additional Notes and the picker now sit on one centered line under the name and skipped days. Checked in the browser on Junior Development without saving. Answer goes to RTC-03.
- **members.csv** (Terry, 2026-12-21): `tools/Rtc.Import/InitialImportData/members.csv` holds the 61 made-up members and the three households in the "full membership" shape (RTC-07 Import mapping lists the columns). Check the shape works for the club's real list; then replace the file. Decisions made: Member ID is only the file's key for households (not stored); a membership is the due's label exactly; sample bookings now pick every member equally often (the prototype's busier-member weighting is gone); No Data now imports programs as the workbook has them, without the snapshot. Answers go to RTC-07.
- Confirm IBM (in the importer, not the snapshot) and collect the rest of the PCT schedules for RTC-10 question 22.
- Review **Program Court Assignments** with matching weekdays, unbooked weekly hours, and the Court Exceptions chevron. Boot Camp checks the case with an entirely unassigned Monday time and off-grid bookings. Confirm whether the current session and next-session fallback are the right default. Record the decision in RTC-04.
- Try **Schedule Session** with Boot Camp: one Day | Hours row per class time (Monday 10:30-11:30am and 8:00-9:30pm), each with its own courts; a later session starts each row on the previous session's courts at that day and time.
- Try **a court added partway through a class** (3.0 league: Courts 3, 4 from 7:00, then Add a Move at 8:00 with 3, 4, 5): in Schedule Session for Instructional Leagues Evening 3.0+, and in the booking dialog with any staff type but Closed. The saved booking should draw as one L-shaped chip reading "Court 5 joins at 8pm".
- Review the public staff menu and the enabled Member Directory features. Club decisions on full membership and merging are in RTC-10, questions 3 and 21.
## Confirmed

"More To Do" items 1-9 (event, pro, Pro Shop and membership previews, live program step previews, Pro Shop on the RTC dashboard, program and season Data Value Keys, new seasons on Start) were confirmed 2026-12-20: rules in RTC-05 patterns 18 and 18a and RTC-12, staff guide in How-It-Works, the Pro Shop hard-coding under "Later (not blocking)".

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
