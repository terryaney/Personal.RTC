# RTC: what Terry owes

Refreshed 2026-12-20. Record review notes after the arrows. RTC-00 describes how approved decisions are filed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](../AgentGuidelines/RTC-00-Goals-and-Decisions.md) (decisions, session rules, and which guideline covers which area), then only the guideline sections the next step's "Read:" hint names. Plans holds only Terry's working docs (08, 10, 11 and any sub-plan); the current rules are in `.vscode/AgentGuidelines/`; `Implemented/` is history.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Next:** Terry assigns courts for current program sessions on the Programs import with IBM already booked. Once Terry confirms the assignments, capture them as the default in the importer before running another reset. **Read:** RTC-04 Schedule Session and RTC-07 Import mapping. Then discuss **Test DB environment**, draft Preview, and database backups under "Later from Claude".
- **Never:** Delete anything from 'Later from Claude' section unless specifically approved.  I don't want my notes removed and then I have to remember what to go review.  Sometimes your 'waiting on you' summaries don't cover everything I mentioned.

## Waiting on you

- Schedule the current sessions and tell me when they are ready to capture for the importer. Confirm IBM and collect the rest of the PCT schedules for RTC-10 question 22.
- Review **Program Court Assignments** with matching weekdays, unbooked weekly hours, and the Court Exceptions chevron. Boot Camp checks the case with an entirely unassigned Monday time and off-grid bookings. Confirm whether the current session and next-session fallback are the right default. Record the decision in RTC-04.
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
