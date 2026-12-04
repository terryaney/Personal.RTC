# RTC: what Terry owes

Refreshed 2026-12-03. Record review notes after the arrows. RTC-00 describes how approved decisions are filed.

## Start here (session intro, kept current)
A new session needs only "read current checklist and continue". Claude keeps this section current whenever what's next changes, and always before a session's work ends (Terry, 2026-11-28).
- **Read:** this file, then [RTC-00](RTC-00-Goals-and-Decisions.md) (goals, decisions, session rules), then only the sections the next step's "Read:" hint names. RTC-03, 04, 05 and 07 are each 55 to 140 KB: list headings first (`grep -n "^## "`) and view just those sections. Memory applies.
- **Session start:** `git status` first; with uncommitted work, ask Terry whether to commit before starting (RTC-00 session rules). If "Waiting on you" has answers, file them first (RTC-00 "Review cycle").
- **Now:** Phase 4, court reservations, following [RTC-15](RTC-15-Bookings-Build.md). Terry reviews each step before the next.
- **Command-bar buttons (Terry, 2026-12-01):** dropdown actions have no downward V chevron; their menu behavior stays unchanged.
- **Where it stands:** steps 1 to 12, event times, Reports and Members (steps 14 and 15), pro-led drop-ins and the admin tidy-up are approved. Terry approved the Booking Email prototype (step 16), the booking dialog, closures, private lesson changes, Auto Schedule (step 17), and Full Schedule paging on 2026-12-03. Live email remains pending provider setup. The database is disposable for testing. Mock members and past guest visits remain, and the real member CSV import is deferred.
- **Next:** weekly hours as JSON. Read RTC-07 Tables "Sites and hours", RTC-04 "Site hours, seasons and closures", and RTC-05 pattern 46.

## Waiting on you

No items awaiting review.

## Next from Claude (in this order)

1. Program Scheduling Changes
	- Looking and indoor programs...maybe importer only does a week or 2, but I was surprised that all the programs still offered 'Schedule'...and if only did a week or two, why didn't it offer the 'Retry' instead?  I guess I need to know logic of retry and schedule...or maybe we just have one menu label is dynamic, 'Schedule>' then on each schedule name (All) if nothing scheded or (Missing) if partially scheduled?
	- Think Our schedule menu needs to expand to show levels, i.e. looking at Indoor -> Junior Development, there are 4 levels, each have their own court/hours etc.  
	- In Modal for scheduling...
		- When dates are known and we don't offer to/from date, lets repeat the schedule's dates and weekly hours via a summary instead of just the 'Uses the saved weekly hours...' statement.
		- Move the to/from above courts in this same location when we need to provide dates.
		- Above courts, on the first datte of schedule (not TODAY'S date), I'd like to show the 'open times' grid so they can see the courts. (I may want 'full schedule', I'm not sure, worried about real estate)
		- Given 'court availabitly' we are going to add, wondering 

2. Aren't these done?  These were listed in 'later' and I moved them here b/c I think they are done.
	- **Event galleries on Home:** maybe a "recent activity" carousel (Terry, 2026-11-21).
		-> Done right?
	- **Preview of a draft** on the public site (RTC-12).
		-> I actually don't rmember what this is.  Remind me and I'll decide where it goes.
	- **Patterns:** public page usage cards titled "{Page Title} · {url}" (pattern 19); every public page keeps its Edit link, `_PageHead`, component sheet entry and View Site Page (patterns 32, 34, 39).
		-> Done right?
	- **The club:** the presentation and questions (RTC-10) and the page-by-page review (RTC-09), once the public site is in beta and you've reviewed it.
		-> This is (5) below right?
	- **Not planned yet:** RTC-11 lists ideas set aside (packages and punch cards, payment notifications, booking history page, and others). RTC-10 also asks whether the club wants a racket stringing tracker and which additional reports the desk would use.
		-> This is (5) below right?  Lets make sure my presentation has the 'future ideas' section listed in there for confirmation.

3. **Weekly hours as JSON:** store a season's weekly hours on `SiteSeason` like a program's, so History shows and restores them; complete before release. **Read:** RTC-07 Tables "Sites and hours", RTC-04 "Site hours, seasons and closures", RTC-05 pattern 46.

4. **Test DB environment:** need concept of a test db environment where I can completely play around.  If ?test=1 and someone is loggged in we should just append `_Test` to the `DataPath` property.  So we'd want to anchor test=1 on all html anchors that are generated.  Camelot Core repo had a CamelotAnchorTagHelper.cs file.  You can read implementation, I don't want project ref just to get this feature...but decide if you want to just replicate it or if you have a better suggestion to support this.

5. **Presentation polish:** revise the presentation script, show selected prototypes and build safeguards, then cover the public site and admin training. Do not request the final member file until after the presentation (RTC-10).
	- The 'proto type' links in admin menu, nest them under the presentation section, and move presentation section all the way to the bottom of menu as an 'addition' so all 'normal' site menus are first to be seen.
	- Do we need to update importer to only import classes and reservations during testing, when we do our final 'db create' do we just leave everything out?
	- **Pros' Role and start year:** empty until the club answers (RTC-10). -> Make sure this is in question doc, then don't need to mention it to me anymore, all answers I get from questions, I'll come make an updated step in this document about what to do

6. **Phase 5, cutover:** email through the club's Zoho account (Azure email service as fallback; SPF, DKIM), Hosting Bundle, staging site, club content review, swap `/rtc`, keep `/rtc-old` 30 days, and set up the court display shortcut (RTC-02).

## Later (not blocking)
- **Final polish:**
	- **Image picker review:** you check which folder each image picker opens on (RTC-03 Media plan).
	- **Hero photos:** you pick each site's hero photos on Site Details; the importer's list then matches.

- **After First Release**
	- **Refresh flicker:** Home jumps on refresh; measure layout shifts, then likely self-host Archivo with fallback metrics (RTC-08 history, 2026-11-28).
	- **Phone review:** you review all mobile rendering after the first release (the session editor stacks today).
	- **Rain plan:** Move Inside for outdoor classes and lessons, the Home banner and Move Back Outside. Deferred while outdoor courts are not in use (RTC-04).


RTC

In Program editor pages, we have Levels step...if only one level is added, can you determine what the default render of the schedule would be on the site for that class?  (I'm looking at Adult - Group Lessons - Indoor, it just says Day and Time for cols)  Is there a concept of rendering differently if no level descriptions are provided and/or if only one level and we have 'Default Level' default or something?  Does it just show 'Day' and 'Times' in the grid?  Logic would be if only one level and no description provided would trigger this I think.

Need concept of a 'TestPath' and if ?test=1 is set it uses that property so I can have a completely isolated environment.  So we'd want to anchor test=1 on all anchors that are generated.  Camelot Core repo had a CamelotAnchorTagHelper.cs file.  You can read implementation, I don't want ref just to get this feature...but decide if you want to just replicate it or if you have a better suggestion to support this.

Email Functionality?
- Request courts from time range via email that the admins see and can work through and auto emxilas back requester
- On schedule page for public add a 'Want to see your name in reservations?  Let the club know you approve displaying your name' and it emails or something and we can process flag those as needed