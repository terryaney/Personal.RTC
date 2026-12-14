# RTC-19: Club presentation script

Demo day: Tuesday, Dec 15. About 57 minutes, 10 of them for questions. Audience: the owner and staff.

**Rules for the talk**
- Show what is different and better. When something fills itself in or is easy to change, say so in one line: "that updates itself", "that comes straight from your brochure information", "that's easy to update, I'll show how later".
- No admin screens. The one exception is the phone photo page, a single screen.
- Weight, in order: Home and freshness (with easy schedule access), Programs, Events, then Court Availability, which you expect to be the most used part once the site is live.
- The whole of this script is shown signed out. The admin section comes after it, from [RTC-19a](RTC-19a-Admin-Session-Notes.md), starting with court reservations.

## Prep checklist
**Before the day, at the club if you can**
- With laptop and phone on the RTC Wi-Fi, start **Site for Phone** (VS Code, Run and Debug), accept the admin prompt for the firewall the first time, and open the printed phone URL. Some Wi-Fi networks stop devices from seeing each other, so it is worth finding out early.

**The morning of the demo**
1. Stop the site if it is running, then import. This adds a "Court maintenance" closure for today and one for tomorrow (the yellow alert), the **Round Robin (Demo)** event (today and tomorrow) for the photo upload, and 14 days of sample bookings. Everything is sample data, so re-import if a demo step goes wrong.

```powershell
dotnet run --project C:\BTR\OpenSource\RTC\tools\Rtc.Import
```

2. Join the RTC Wi-Fi with both, then start **Site for Phone** instead of the usual F5. It opens the site on the laptop and prints the phone URL.
3. On the phone, open the printed **Add a Club Photo** URL and sign in as Admin. The code appears in VS Code's Debug Console.
4. Two screens: the old site on the USB monitor, the new site on the laptop.
5. On the laptop, signed in, download a bookings CSV from [Reports](http://localhost:5064/admin/club/reports/bookings), open it in Excel, then **sign out**. Stay signed out until the admin section: signed in, the courts page shows every name.
6. Banner and alert change by themselves every 10 seconds. That needs Windows Settings > Accessibility > Visual effects > **Animation effects: On**. Open Home and watch for 10 seconds; keep the mouse off the two strips, which pause under the pointer. The arrow on each strip also changes it by hand.

The sample What's New items are all current on Dec 15. If the demo moves past Dec 18, tell Claude the new date: the Christmas party flyer, State Champs and one banner start dropping out.

**USB monitor:** [old site](https://www.rochestertennis.com/rtc).

**Laptop tabs:** [Home](http://localhost:5064/), [Indoor](http://localhost:5064/indoor), [Outdoor](http://localhost:5064/outdoor), [Our Pros](http://localhost:5064/pros), [Events](http://localhost:5064/events), [Demo event](http://localhost:5064/events/round-robin-demo), [Court Availability](http://localhost:5064/courts/indoor), [Court sheet](http://localhost:5064/courts/indoor/display), and the CSV in Excel.

## After the demo
Everything below is different only because of the demo. Each stays until you tell Claude to remove it, one at a time or all together.

**Timers**
- Banner and alert strips change every 10 seconds; normal is 30 (`const interval = 10_000` in `src/Scripts/shared/banner.ts`).
- The court page refresh and the member reservation alerts check every minute; normal is 2 minutes (`const Every = 60_000` in `src/Scripts/shared/poll.ts`).

**Presentation menu (Admin only, per browser)**
- **User Merge Support** and **Full Membership** switches: decide whether each feature ships on, ships off, or the switch goes away.

**Importer**
- `DoubleForPresentation` in `EventPhotoImport`: every event photo is in its gallery twice so albums look full.
- `Import:SampleData` on (tools/Rtc.Import/appsettings.json): made-up members, 14 days of sample bookings, the **Round Robin (Demo)** event (Dec 16-17, for the photo upload), **John's 4.5 Group (Demo)** (Tuesdays 5:30pm, Courts 4-5, cap 8), the "Court maintenance" closure on Dec 16 over a sample reservation, and a guest fee to collect on Dec 15 and 16. The real member file replaces the made-up members (RTC-10).
- Terry Aney (the same email as his staff sign-in) and Tom Aney (tom.aney@gmail.com) are added as No Charge members at both sites, for showing member sign-in and "other member" reservations.
- What's New: sample items are dated to stay current through Dec 18, and the Fall Shout Out images are in Media with no update, for you to add one live.

When all of these are done, re-import once.

## Where you schedule the two strips (for you, don't show)
- **Yellow alert:** admin, Indoor or Outdoor, **Seasons & Hours**, add an exception (Closed, Special Hours or Extra Hours) with a Reason. It shows from 7 days before through the last day. **Close Now** on the staff courts page also raises one.
- **Banner above it:** admin, the club row, **What's New**, the update's row menu, **Show On Banner**.

## Running order
| Clock | Min | Segment | Where |
|---|---|---|---|
| 0:00 | 1 | Opening | |
| 0:01 | 2 | General updated feel | New Home, old Home |
| 0:03 | 13 | Home | `/` |
| 0:16 | 3 | Facilities | `/indoor`, `/outdoor` |
| 0:19 | 2 | Our Pros | `/pros` |
| 0:21 | 9 | Programs | `/indoor/programs/...` |
| 0:30 | 8 | Events and phone photos | `/events` |
| 0:38 | 9 | Court Availability and court sheet | `/courts/indoor` |
| 0:47 | 10 | Questions | |

## The script

### Opening (1 min)
**Say:** "The old site mostly did two jobs: get you the brochure, and show a few schedules that came out of it. Keeping it current went through me, and that probably kept it from being updated as often as it could. The new one is built to stay fresh: events, club news, closings and this week's calendar, much of it on its own."

### 1. General updated feel (2 min)
Show Home first. It is the biggest draw and attention is highest at the start. Open the new Home, scroll to the bottom and back without talking, point to the old Home beside it on the USB monitor, and walk the new Home top to bottom.

**Say:** "Same club, same information, and photos are up front." Then show the new Home on your phone for a second: "It is also much more mobile friendly."

| | Old site | New site |
|---|---|---|
| Updating | Through me | The club's staff, online |
| Old news | Stays until someone removes it (June's events are still listed) | Has a start and end date and leaves by itself |
| Calendar | Read it out of the brochure | This week is listed for you |
| Photos | A few carousels | Albums that stay, added from a phone |

### 2. Home (13 min)
**a. The hero.** Court availability is the first thing they see.
**Say:** "Yes, that's what you think it is: live court availability, right on the front page. Hold that thought and your questions, I'm saving it for last."
Point quickly at "Open today" and the junior session line: "Those fill in on their own."

**b. Banner and alert strips.** Wait for each to change, or click the arrow.
**Say:** "The top strip is whatever you want to shout about. The yellow one is a schedule alert: a closing or special hours. It shows up a week ahead and takes itself down."

**c. This Week at RTC.**
**Say:** "Nobody types this. It's built from closings, events, session starts and class times."
Point at the demo event and at Saturday Afternoon Live.

**d. What's New.**
**Say:** "I put in every kind of update on purpose: long ones, flyers, lots of photos. One can be featured, long ones fold behind Show More, flyers post the way you post them on Facebook, each one has its own dates, and you set the order. This is how you keep the site as fresh as you want. How, later."
Show: State Champs (featured, open a photo), the ADP Drop Ins flyer (Show More), the Christmas Tennis Party flyer (it opens the event), Fall Shout Out! (Show More).

**e. Find a Program.**
**Say:** "This season's programs with members' prices. It moves to the next season by itself."

**f. At the Club.**
**Say:** "Photos the club picks: the courts, the people, the good days."

**g. Two Sites, One Club.**
**Say:** "Hours, rates and guest fee come from the brochure information. Change it once and it's right everywhere, with no waiting on a middle man."

**At the Club, for you:** it is not random. It is a list you pick and order (admin, the club row, **Home Page**, At the Club): the first photo large, up to four beside it, then "+N". It suits everyday club life. Event photos belong on the event. For "it was a great time, here are the photos" after an event:
1. Add the photos to the event's album from a phone.
2. Write a short **How It Turned Out** on the event.
3. Post a normal What's New update with a photo or two and a link to the event's page. Don't use Promote Event: it only offers events that haven't ended.

### 3. Facilities (3 min)
Show [Indoor](http://localhost:5064/indoor), then [Outdoor](http://localhost:5064/outdoor).
**Say:**
- "The page knows whether the site is open. Outdoor says it's closed for the season and sends you indoors."
- "Tennis ball yellow means now: open today, this season's hours, today's alert."
- "Hours, fees and membership come from the brochure information."

### 4. Our Pros (2 min)
Show [Our Pros](http://localhost:5064/pros), then [Tim's page](http://localhost:5064/pros/tim-butorac).
**Say:** "Every pro has a page. I'd like a title and a start year for each of you."
(Today only Tim has a title. Jeff, Ani and Dang have start years.)

### 5. Programs (9 min)
**The menu (2 min).** Open Programs: this season's site first, Juniors then Adults & Seniors, Private Lessons, then the other site under its own item.
**Say:** "Some classes are off the menu on purpose, like John's 4.5 group. It isn't in any list, but its link works and the desk can book it."
(For you: the data has John's 4.5 Group (Demo) but no group of Dang's. Say if there should be one.)

**Three programs (5 min).**
- [Indoor Junior Development](http://localhost:5064/indoor/programs/junior-development): four sessions with their breaks (Labor Day, Thanksgiving, the holidays), four levels with descriptions, and the Advanced Saturday Match Play special day.
- [Outdoor Junior Development](http://localhost:5064/outdoor/programs/junior-development): three schedules to pick from (Daytime, Evening, Saturday), six sessions on a timeline, four levels with weekly class times. Registration reads Closed for the Season.
- [Cardio-Tennis](http://localhost:5064/indoor/programs/cardio-tennis): the simple case, one level, Tuesdays and Fridays.

**"Also for" (1 min).** On each program page, Also for Juniors or Also for Adults & Seniors lists the others with prices, the current one highlighted.
**Say:** "All of this is your brochure information, entered once."

### 6. Events and photos (8 min)
**Show [Events](http://localhost:5064/events) (3 min):** Coming Up, Earlier This Year, Last Year.
**Say:** "Events have themes: Christmas, Halloween, Ice Cream, Fourth of July, Ladies Night Out. Pick one and it carries to every year."
Open the [Halloween Tennis Party](http://localhost:5064/events/halloween-tennis-party): How It Turned Out, the album, and last year's.

**While the photo strips are up:**
**Say:** "If a strip crops a photo badly, we can slide the crop up or down so faces stay in view. No editing or uploading it again."
(For you: admin, the club row, **Media**, the photo, **Crop**.)

**The freshness moment: photos from a phone (5 min).**
1. Laptop: the [demo event](http://localhost:5064/events/round-robin-demo) has no photos.
2. On your phone, on **Add a Club Photo**: take a picture of the room, caption it, and check **Goes To** says Round Robin (Demo). Press **Publish**.
3. Laptop: refresh the event. The photo is there.

If the phone won't connect, sign in on the laptop, use [Add a Club Photo](http://localhost:5064/admin/club/media/add) with F12 then Ctrl+Shift+M for a phone view and a few photos from a folder, and sign out again.

**Say:** "That's the whole job. Walk the courts for ten or fifteen minutes during a tournament, grab a few shots and send them up. It's the easiest way to keep the site fresh. As a kid I loved finding a few pictures in those old albums."

### 7. Court Availability (9 min)
From Home, press **See Court Availability**.
**Say:** "This is the biggest change, and I expect it to be the most used part of the site."

- **The closing:** today's Closed block is the alert they saw on Home.
- **Picking a day:** the week strip and the calendar. The public sees today through 7 days ahead, never the past.
- **Names:** the public sees what a court is booked for (Reservation, class, PCT), not who has it. A member's name shows only if they allow it, a PCT group's only if the group does, and guests never.
- **60 and 90 minutes:** "It works out how many groups can still play, even if one has to change courts partway."

**The court sheet (2 min).** Open the [court sheet](http://localhost:5064/courts/indoor/display) and press F11.
**Say:** "For the desk: the court sheet on a screen. I picture a swivel monitor at the desk, or an inexpensive TV mounted where everyone can see it."
If the courts look quiet at demo time, save the sheet for the admin section: once signed in, [5:45pm](http://localhost:5064/courts/indoor/display?at=17:45) or [the 6:45pm rush](http://localhost:5064/courts/indoor/display?at=18:45) show it as if it were that time (`?date=2026-12-16` shows another day). Signed out, the sheet always shows now.
(For you: this is the built Court Display. If you meant the paper-style layout, that is B, Day Sheet, in the [layouts prototype](http://localhost:5064/prototype/court-display.html).)

**What to expect (2 min).**
**Say:** "It is not a billing system, and members don't sign in. You do get a report of bookings for auditing." Show the CSV in Excel. (The site exports CSV; print from Excel.)

**Say:** "Rochester Athletic Club lets members reserve online. I think we should strongly consider it, with rules: one or two active reservations at a time, a 7-day window, and cancellations count as strikes."

### Questions (10 min)
| Ask | RTC-10 |
|---|---|
| Should members reserve online, under rules like those? | 20 |
| A title and start year for every pro | 9 |
| How are memberships and dues tracked and billed today? | 3 |
| Can the site send email through the club's Zoho account? | 2 |
| Please check every page: prices, programs, dates and wording | 1 |
| Where would the court screen go, and what runs it? | Court display details |
| Back-to-back classes: one block or separate hours? Any class off the half hour? | 19, 13 |
| Where do you post updates first: Facebook, Instagram or this site? Should the site show a Facebook or Instagram feed, or should those link to the site? | Social feeds |

Save the rest of [RTC-10](RTC-10-Club-Review.md) (4 to 8, 10 to 12 and 14 to 18) for the admin session or a list by email.

**If asked**
- "What if you're unavailable?" The staff do their updates in forms. Only changing the code needs a developer.
- "What about old links?" PDF links keep working. A missing page suggests matching pages.
- "Is it safe?" Only people on the staff list can sign in, with an emailed code. Guests' names never show publicly.
- "Is it backed up?" Not decided yet (RTC-08 item 6).

## Left out on purpose
Admin editing, staff booking (court moves, drag and drop, scheduling classes, drop-in roll call, closures), memberships and merge, and the other prototypes. All are in [RTC-19a](RTC-19a-Admin-Session-Notes.md) for the admin section.
