# RTC-19: Club presentation

Tuesday, Dec 15. One hour: about 48 minutes of demo, 12 of questions. Audience: the owner and staff.

**The one message:** the new site stays fresh. Some of it fills itself in, the rest is easy for staff to update. Everything else (pages, admin, reports) gets a cursory glance; they can explore once it is published. More training later.

## Before the demo
1. **Import** (stop the site first): VS Code, Run Task, **Import Database**. Sample data is disposable: re-import if a step goes wrong.
2. **Start Site for Phone** (VS Code, Run and Debug) with laptop and phone on the club Wi-Fi. Sign-in codes appear in the Debug Console.
3. **Phone:** open the printed **Add a Club Photo** URL, sign in as Admin
	- Read script again and see if you can have multiple windows open to save the pain of typing / logging in
	- Private browser for Tom signed in to join a drop in
4. **Screens:** old site on the USB monitor ([old Home](https://www.rochestertennis.com/rtc), its APD page), new site on the laptop.
5. **Laptop, signed in as Admin, tabs in order:** [Home](http://localhost:5064/), [APD](http://localhost:5064/indoor/programs/advanced-player-development), admin What's New, admin Events, [Full Schedule](http://localhost:5064/courts/indoor/schedule), a second browser profile (or private window) for the member sign-in.
6. **Have ready:** the Fall Shout Out text from `.vscode\DemoScript\FallShoutOut.md`.
7. **Banner and alert strips** change every 10 seconds only with Windows Animation effects On; keep the mouse off them.

## Running order
| Clock | Min | Segment |
|---|---|---|
| 0:00 | 2 | Why a new site |
| 0:02 | 8 | Home: what fills itself in, what staff update |
| 0:10 | 4 | Programs: APD, old and new |
| 0:14 | 14 | Keeping it fresh, live |
| 0:28 | 9 | Court bookings, staff |
| 0:37 | 8 | Court bookings, members |
| 0:45 | 3 | Quick mentions |
| 0:48 | 12 | Questions |

## The walkthrough

### 1. Why a new site (2 min)

**Say:** "There are three main reasons for the new site."

**Say:** "First, the current site was built ten years ago and it was due for a refresh to make it more modern and user-friendly."

**Say:** "Second, the old site went stale. Every change went through Terry, photo updates weren't allowed, and the site wasn't much more than a digital brochure. New site is built so it stays fresh: much of it fills itself in, and the rest you update yourselves in a few minutes."

**Say:** "Finally, the new site has a feature set that users of any tennis club web site would expect: court availability, drop-in class enrollment, email confirmations, etc."

### 2. Admin Dashboard (8 min)

**Say:** "Let's start with the Admin Dashboard. This is where staff manage the site content, from banners to programs to events."
**Show:** Show RTC > What's New that lists all the current and expired site updates  
  - Clicking 'State Champs' allows editing - lets set date for today and check live preview
  - Dashboard - Drag 'Court Reservations' to the end.
  - Promote Christmas Party by uploading image, 100% height click on navigate

### 3. Home (8 min)

Scroll the new Home once, old Home beside it. Then top to bottom, sorting each part into one of two piles:

**Fills itself in from Brochure data that you managed from dashboard, pages aren't manually updated by Terry or developer**

- **Hero:** open today, the next 60 and 90 minute reservations, the junior session line. From hours, closures, bookings and programs.
- **This Week at RTC:** closures, events, session starts and class times. Nobody types it.
- **Find a Program** and **Two Sites, One Club:** from the brochure information, typed once.

**Easy to update** (I'll do these live in a minute)
- **Banner strip** and **What's New:** flyers, photos, descriptions, each with its own dates.
- **At the Club:** photos the club can pick.
- **Tomorrow and Today** cards appear automatically for an event. We'll show both shortly.
- **Schedule Alert:**
TCA HERE 
  - **Say:** "This is how you create a schedule alert for events like rain closures.  Actual display during outdoor season is bit different but it gives you an idea of where members can easily see issues."
Create an alert, we'll demo rain moving inside (but that would be for Outdoor obviously) - 'Rain Closing' is already in the works so it'll look better, but the location and training members to look there gives you the idea

### 4. Programs (4 min)

**Say:** Just a quick glance at the improvement in reading schedule pages in new site.  But, every program page reads its information from one place - your dashboard."

**Show:** Old Site - 'Find' Indoor > Junior > APD

**Show:** New Site - Find a Program or Programs menu both show 'current season'.  Clean scroll top to bottom to see all details without extra clicking.

**Show:** Special Days - They are highlighted in schedule grid as well instead of only a footnote.


### 5. Keeping it fresh, live (14 min)

**a. Post Fall Shout Out (4 min), Say:** "Same effort as a Facebook post.  This is actually just copied from your account."

- Paste the Fall Shout Out title and text
- Dates Nov 27-Dec 27
- Select the two Shout-Out images from Media. 
	- Crop: if a photo cuts off faces, open it in Media and set Crop (Top through Bottom); the previews show the result, and every page using it follows. No re-upload.
- Show the live preview and Show More. Save

**b. Banner Posts (2 min), Say:** "Banners allow you to highlight information at the top of the home page."

- Fall Shout Out row menu: **Show On Banner** (banner text and the Facebook link). Refresh Home.

**b. Tomorrow and Today (3 min).**

- [/?date=2026-12-17](http://localhost:5064/?date=2026-12-17): the **Tomorrow** card for the Christmas party, and its What's New promotion is gone.
- [/?date=2026-12-18](http://localhost:5064/?date=2026-12-18): the party's **Today** card.

**c. Photos from a phone (4 min), Say:** "During any event, walk the courts for ten minutes snapping pics and send a few shots up. That's the whole job."

- Take a 2 pictures of the room, caption them
- Publish from phone, then on the laptop refresh the home and it becomes 'We're Having a Blast!' and the photos are available.
- Button Available - Today (on day of event), Event Page (on day of event), Admin Dashboard (day of event), Media button on occurrence (any time)

- If the phone won't connect: F12 then mobile mode to show it

### 6. Court bookings, staff (9 min)

[Full Schedule](http://localhost:5064/courts/indoor/schedule), signed in.

**Say:** "Live court availability, for everyone, on the front page and on their phones.  Scheduling is as easy as iCloud or Google Calendar which I'd assume most if not all of staff is already familiar with."

1. **Book one (3 min):** tap an open half hour, add a member and a new guest, rates fill in, Save, 
	- Since this is via phone, read **Booking Saved** to the caller
	- Discuss 'Type' (hard coded) and 'Rate Time' for each player (via brochure data)
	- Drag it to another court.

2. **The red box (3 min):**
   - **Guest Payment Needed:** tap the guest, **Cash** or **Credit**; it drops off.
   - Go to tomorrow: **Closing Notifications** lists the reservation inside the court maintenance closure, with who to call. Open or cancel it from there.

3. **Public view (1 min):** in the member window, signed out: labels only (Reservation, class, PCT), never names.

4. Show the Court Sheet - Explain how that will be how members sheet what court reservations/programs are on.

5. **Download the CSV (2 min):** Club, Reports, Bookings CSV, open in Excel. "One row per player, for auditing."

### 7. Drop Ins From Phone, members (8 min)

Member window: sign in as **Tom Aney** (code in the Debug Console).
Admin window: sitting on Court Availability (which is basically the 'home' at desk for staff)

**Say:** "Doing a drop in on the phone is 1-3 clicks for members"  
**Show:** Do drop in on Tim's Group on Sunday


### 8. Quick mentions (3 min)

- **Scheduling Indoor Programs:** 
	**Say:** This is a HELPER.  Same thing can be done by creating a 'series' manually on bookings page like any calendar app.  
	**Live Ball Games > Schedule Session**: choose crts 4-5, a whole session booked at once, show Thur of this week with reservations.  
	**Say:** Let's do one more.  May not need, but I did auto scheduling per session in case sessions add/drop based on capacity?  But this will show conflicts too, even though I expect them to be rare.  
	**Drill and Play > Schedule Session 4**: MULTI DAY, Court 2, 3, 4...show conflicts  

- **Prices typed once:** change the guest fee and every page follows.  BRIEFLY show the 'value' feature?  Saying more training later.

- **Sign-in** is an emailed code; no passwords.

## Questions (12 min)
Ask first; these decide what gets built next.
| Ask | Notes |
|---|---|
| Should members reserve online, and is 2 active reservations right? | RTC-04 Member reservations |
| Late cancels: what should a high count do (pay, or no more online booking), and when does it reset? | Counted: under 24 hours before the start and over an hour after booking; half each when another player cancels; staff bookings never count |
| Members bringing guests: call the desk (as built) or add them online? | |
| Do members share family emails? Sign-in needs one email per member. | Today a shared email signs in as the oldest record |
| Which address gets a copy of booking emails (bookings@rochestertennis.com?) | BCC setting |
| Can the site send through the club's Zoho account? Who sets it up? | RTC-10 q2 |
| How are memberships and dues tracked today? | RTC-10 q3; real member file after today |
| 15-minute times (Quickstart's 45-minute classes): needed? For whom? | RTC-10 q13 |
| A title and start year for every pro | RTC-10 q9 |
| Please check every page: prices, programs, dates, wording | RTC-10 q1 |
| Courts everything is currently scheduled on?

**If asked**
- "What if you're unavailable?" Staff do everything in forms; only code changes need a developer.
- "Old links?" PDF links keep working; a missing page suggests matching pages.
- "Is it safe?" Only listed staff and members sign in, by emailed code. Guests' names never show publicly.
- "Backed up?" Not decided yet; I'll come back with a plan and its cost.
- "Can we change the look?" Text, prices, photos, events and programs yes; layouts are a developer change.

## Skipped - In case they want to see more detail

### 1. Court bookings, members (8 min)

Member window: sign in as **Tom Aney** (code in the Debug Console).
Admin window: sitting on Court Availability (which is basically the 'home' at desk for staff)

1. **Book:** Tom books a reservation and adds Terry. He sees what he owes, not Terry's rate.  
   **Say:** "No Charge players are never shown as No Charge to other members. Only staff and that member see it."  
   **Admin:** Notification/Chime appears for the new booking and the 'Confirm' to view rates.  Will stay until confirmed by staff.  
   **Admin:** Open Presentation > Booking Email - shows them what a sample emails might look like.  
   **Say:** RAC supports this but way worse.  Could do something like RAC where drop ins and reservations - excluding NC ;) - get points or something to encourage more?  

2. **Limit:** Tom books a second with Terry and Abby DURING PRIME TIME (note the rate display); a third shows the limit notice (2 active, per site).
3. **Change, drag, cancel:** Tom drags his booking, then opens **Cancel Booking** and reads the late-cancel warning.
4. **My Bookings:** My Bookings lists his reservations, showing dates, times, courts, and players.
5. **Other member:** sign in as Terry. My Bookings lists Tom's reservation; the chip menu offers Cancel Booking (or Remove Me From Booking with three or more players).
6. **Drop-in:** Boot Camp, **I Am Coming**, spots filled goes up.
	- Show adding a guest to boot camp and Guest Payment needed


## After the demo

Every demo-only difference. Each stays until you tell Claude to remove it.
- **Timers:** banner and alert strips change every 10 seconds, normal is 30 (`const interval = 10_000` in `src/Scripts/shared/banner.ts`); court page refresh and member reservation alerts every minute, normal is 2 (`const Every = 60_000` in `src/Scripts/shared/poll.ts`).
- **Presentation menu** (Admin, per browser): **User Merge Support** and **Full Membership**: ship on, ship off, or remove the switch.
- **Importer:** `DoubleForPresentation` in `EventPhotoImport` (every event photo twice); `Import:Data=Sample` (mock members, 14 days of bookings, Boot Camp's Maximum Drop-Ins 8, the reservation for the live court maintenance closure, the Drill and Play Session 4 conflicts, the guest fees); Terry Aney and Tom Aney test members; What's New samples dated through Dec 18 the Fall Shout Out images with no update, and the ADP Drop Ins update with no banner.
- Ask the club for the final member file (RTC-10). When all of these are done, re-import once.

**What the import gives you:** the Christmas Tennis Party on Dec 18 with its thumbnail and a Flyer that opens the event promotion (Dec 14-18, first in What's New), the Fall Shout Out images in Media with no update, the ADP Drop Ins flyer with no banner, a guest fee to collect today and tomorrow, a sample reservation 8:00-9:00am tomorrow for the court maintenance closure you add live, demo reservations 6:00-7:00pm on Court 3 Tue Jan 19 and Court 4 Wed Jan 27 for the Drill and Play Session 4 conflicts, Boot Camp with Maximum Drop-Ins 8, Big Cat's Group (Indoor Sundays 2:30-4:00pm on Courts 3-4, $15 per visit, no membership, Maximum Drop-Ins 12), and members Terry Aney and Tom Aney (tom.aney@gmail.com), No Charge at both sites.
