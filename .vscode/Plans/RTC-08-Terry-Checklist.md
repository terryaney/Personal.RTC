# RTC: what Terry owes

Refreshed 2026-12-17. Record review notes after the arrows. RTC-00 describes how approved decisions are filed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](../AgentGuidelines/RTC-00-Goals-and-Decisions.md) (decisions, session rules, and which guideline covers which area), then only the guideline sections the next step's "Read:" hint names. Plans holds only Terry's working docs (08, 10, 11 and any sub-plan); the current rules are in `.vscode/AgentGuidelines/`; `Implemented/` is history.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Next:** Terry's "More To Do" list (1-8, under "Waiting on you"): build them, then Terry confirms them before the rest of that note. After that, "Later from Claude" 1, **Test DB environment** (with the draft Preview and the database backup plan in the same note): discuss the approach with Terry before building. **Read:** RTC-05 patterns 18a (site preview), 22 (editor in steps) and 18 (Data Value keys); [RTC-12](../AgentGuidelines/RTC-12-Brochure-Drafts.md#how-it-works-for-staff) for the Test DB step.
- **Never:** Delete anything from 'Later from Claude' section unless specifically approved.  I don't want my notes removed and then I have to remember what to go review.  Sometimes your 'waiting on you' summaries don't cover everything I mentioned.

## Waiting on you

Nothing. The text, previews and photo lists review (items 1-8) was confirmed 2026-12-17: rules in RTC-05 patterns 18, 18a, 20 and 24, staff guide in How-It-Works. Keys for dues, price groups and their items stay unset until Terry adds them.

—— 

More To Do

1. Event occurrence
- Need to add 'Tomorrow', 'Today', 'How it Turned Out' (when summary provided) previews
- Instead of 'other' more events, show current event in its 'More Event' mode
2. Pro Page Preview - Don't need 'our pros' or private lessions part, just the current pro info
3. Pro Shop Page Preview (price group) - put the preview under everything else
4. Pro Shop - Private Lessons - put preview under everything else (parties and birthday parties)
5. Site -> Membership: Add preview at bottom for the membership dues section
6. Site -> Programs: Original implementation said "**Program steps:** Levels, Schedules and Weekly Hours preview the program as saved (their rows are staged by script); only Details follows your typing." - I guess to the left of 'Save and Continue' lets add 'Save and Preview' with magnifying-glass-solid-full free svg I downloaded in the button.  So it saves and then it can refresh before leaving page?
7. For now, can we show the 'Pro Shop' from Indoor on the RTC area dashboard and not in indoor site (and hide one in outdoor site).  I know db is setup to each have their own proshop, but these guys only use the one.  So, leave database, and just change the code to hard code the functionality I described.  I can appear before 'Pros' and we don't need to change the data value keys either.
8. I guess I would like to be able to provide a data key for seasons, so it would be {site}.season.{key} then first-day, last-day, ball-machines, and note I guess.  Other than ball machines - which is hard coded and doesn't even look right since it just finds first season row so for indoor I think it'll always be 1 even though during winter there are 2 - I don't see how I would get those dates otherwise.

Do these, then I'll work on the following after I confirm them are good.

—— 

What decides it: only that hardcoded list plus the keyed rows. Anything else on the dashboard can't be used as a token.

Dashboard data that can't take keys at all: Programs (prices, dates), Seasons (dates, hours, ball machines), Site Details (name, tagline, address, map link), Max Active Bookings, Events and occurrences (dates, cost, deadline), Pros, and Booking Details windows.

—— 

Rows that could have keys but don't (current DB)

Membership Dues: all 10 (Indoor: Individual, Junior, Couple, Family, Senior 65 and up, Senior Couple; Outdoor: Family, Adult, Senior, Student).

Price Groups: all 5 (Stringing Services, Strings, Private Lessons, Parties, Birthday Parties).

Price Items: all of Stringing Services (8), Strings (15), Parties (1) and Birthday Parties (3). The 4 Private Lessons items do have keys (member-hour and so on), but their group has none, so they can't be used either.

Court Rates: all keyed.

## Later from Claude (in this order)

1. **Test DB environment:** need concept of a test db environment where I can completely play around.  If ?test=1 and someone is loggged in we should just append `_Test` to the `DataPath` property.  So we'd want to anchor test=1 on all html anchors that are generated.  Camelot Core repo had a CamelotAnchorTagHelper.cs file.  You can read implementation, I don't want project ref just to get this feature...but decide if you want to just replicate it or if you have a better suggestion to support this.  Or maybe...

In Seasonal Maintenance Mode, your changes (next year's prices, hours, programs) go to a private draft, and the public pages keep showing live until Apply. Preview would be a switch for signed-in staff that shows the public site from the draft, with a banner and a link back to live, so you can proofread before publishing. It was planned for after the public pages exist and before cutover, and they exist now. [RTC-12](../AgentGuidelines/RTC-12-Brochure-Drafts.md#how-it-works-for-staff)

I want to also discuss a 'backup' plan for dbs in addition to our draft.  i.e. how often do we back up and what is cost and is it a scheduled windows job or what.

2. Guest to Member Merge - Do we want/need?

## Later (not blocking)
- **Final polish:**
	- **Image picker review:** you check which folder each image picker opens on (RTC-03 Media plan).
	- **Hero photos:** you pick each site's hero photos on Site Details; the importer's list then matches.
	- **Decide on 15 Min Increments:** determine if booking and schedule times should be in 15-minute increments to support QuickStart 45min classes and finer grain of scheduliing and who gets to use '15 min' increments?  Everyone?  Only QS?  Ask club.

		  **Reply** Covered by [RTC-10](RTC-10-Club-Review.md) question 13: the club's answer decides it (2026-12-07).
- **After First Release**
	- **Refresh flicker:** Home jumps on refresh; measure layout shifts, then likely self-host Archivo with fallback metrics (RTC-08 history, 2026-11-28).
	- **Phone review:** you review all mobile rendering after the first release (the session editor stacks today).
	- **Court Time Adjustment:** on a past booking's edit, a selector to shorten the played length (original minus 30m, minus 60m, and so on, down to but not including 0m; the full time removed is just Delete) without court availability checks (Terry, 2026-12-06).
	- **Rain plan:** Move Inside for outdoor classes and lessons, the Home banner and Move Back Outside. Deferred while outdoor courts are not in use (RTC-04).
