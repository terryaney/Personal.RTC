# RTC-19: Club presentation

Tuesday, Dec 15. One hour: about 48 minutes of demo, 12 of questions. Audience: the owner and staff.

**The one message:** the new site stays fresh. Some of it fills itself in, the rest is easy for staff to update. Everything else (pages, admin, reports) gets a cursory glance; they can explore once it is published. More training later.

## Before the demo
1. **Import** (stop the site first): VS Code, Run Task, **Import Database**. Sample data is disposable: re-import if a step goes wrong.
2. **Start Site for Phone** (VS Code, Run and Debug) with laptop and phone on the club Wi-Fi. Sign-in codes appear in the Debug Console.
3. **Phone:** open the printed **Add a Club Photo** URL, sign in as Admin, then add `?occurrence=10` (the Christmas party) to it.
4. **Screens:** old site on the USB monitor ([old Home](https://www.rochestertennis.com/rtc), its APD page), new site on the laptop.
5. **Laptop, signed in as Admin, tabs in order:** [Home](http://localhost:5064/), [APD](http://localhost:5064/indoor/programs/advanced-player-development), admin What's New, admin Events, [Full Schedule](http://localhost:5064/courts/indoor/schedule), a second browser profile (or private window) for the member sign-in.
6. **Have ready:** the Fall Shout Out text from `.vscode\DemoScript\FallShoutOut.md`, the APD banner text from `.vscode\DemoScript\APD-DropIn.md`, and the flyer `.vscode\PhotoImports\Flyers\Christmas-2026.jpg`.
7. **Banner and alert strips** change every 10 seconds only with Windows Animation effects On; keep the mouse off them.

**What the import gives you:** the Christmas Tennis Party on Dec 18 with no promotion, the Fall Shout Out images in Media with no update, the ADP Drop Ins flyer with no banner, a guest fee to collect today and tomorrow, a "Court maintenance" closure 8:00-9:00am tomorrow over a sample reservation, John's 4.5 Group (Demo) Tuesdays 5:30pm, and members Terry Aney and Tom Aney (tom.aney@gmail.com), No Charge at both sites.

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
**Say:** "The old site went stale. Every change went through me, photos were hard to get in, and old news stayed up. This one is built so it stays fresh: much of it fills itself in, and the rest you update yourselves in a few minutes."

### 2. Home (8 min)
Scroll the new Home once, old Home beside it. Then top to bottom, sorting each part into one of two piles:

**Fills itself in**
- **Hero:** open today, the next 60 and 90 minute reservations, the junior session line. From hours, closures, bookings and programs.
- **Yellow alert:** tomorrow's court maintenance. Shows a week ahead, leaves by itself.
- **This Week at RTC:** closures, events, session starts and class times. Nobody types it. The **›** shows next week.
- **Find a Program** and **Two Sites, One Club:** from the brochure information, typed once.

**Easy to update** (I'll do these live in a minute)
- **Banner strip** and **What's New:** flyers, photos, long posts behind Show More, each with its own dates.
- **At the Club:** photos the club picks.
- **Today/Tomorrow** cards and **We Had a Blast!** appear around an event. I'll show both shortly.

### 3. Programs (4 min)
Old APD page on the USB monitor, new [APD](http://localhost:5064/indoor/programs/advanced-player-development) on the laptop.
- Prices on the page, sessions with their breaks, levels, weekly times.
- **APD Special Days** (Saturday Afternoon Live) under the weekly times.
- The drop-in banner ("Drop in even if not scheduled for current session!") with a tap-to-call link.

**Say:** "Every program page reads from one place. Click around the rest when it's published."

### 4. Keeping it fresh, live (14 min)
**a. Post an update (4 min).** Admin, What's New, **Add Update**: title, paste the Fall Shout Out text, dates Nov 27-Dec 27, add the two Shout-Out images from Media. Show the live preview and Show More. Save, then the row menu, **Show On Banner** (banner text and the Facebook link). Refresh Home.
**Say:** "Same effort as a Facebook post."
Then **ADP Drop Ins**, row menu, **Show On Banner**: paste the text, link text and `tel:` link from `APD-DropIn.md`. Refresh Home: two new banners take turns, and the APD one dials the desk from a phone.
Crop: if a photo cuts off faces, Media, the photo, **Crop**, slide it. No re-upload.

**b. Promote the Christmas party (3 min).** Admin Events, the party's row menu, **Promote Event**. Upload `Christmas-2026.jpg`, Image Shown As **Flyer that opens the event**. Save. Home: the flyer is in What's New and opens the event.
**Say:** "It comes down by itself the day before the party, when the party gets its own Today and Tomorrow card."

**c. Photos from a phone (4 min).** Phone, **Add a Club Photo**: take a picture of the room, caption it, **Goes To** the Christmas Tennis Party (open [Add a Club Photo for the party](http://localhost:5064/admin/club/media/add?occurrence=10) on the phone, with your phone address in place of localhost; a future event is only listed through that link), **Publish**. Laptop: refresh the [party](http://localhost:5064/events/christmas-tennis-party), the photo is in its album.
**Say:** "Walk the courts for ten minutes during a tournament and send a few shots up. That's the whole job."
If the phone won't connect: laptop, F12 then Ctrl+Shift+M, [Add a Club Photo](http://localhost:5064/admin/club/media/add).

**d. Seeing another day (3 min).** Signed-in staff can preview any public page on another date:
- [/?date=2026-12-17](http://localhost:5064/?date=2026-12-17): the **Tomorrow** card for the Christmas party, and its What's New promotion is gone.
- [/?date=2026-12-18](http://localhost:5064/?date=2026-12-18): the party's **Today** card.
- [/?date=2026-12-19](http://localhost:5064/?date=2026-12-19): **We Had a Blast!** for the party, with the photo just taken.

**Say:** "This is how you check what the site will look like before it happens."

### 5. Court bookings, staff (9 min)
[Full Schedule](http://localhost:5064/courts/indoor/schedule), signed in.
**Say:** "Live court availability, for everyone, on the front page and on their phones."
1. **Book one (3 min):** tap an open half hour, add a member and a new guest ("Use '...' as a guest"), rates fill in, Save, read **Booking Saved** to the caller. Drag it to another court.
2. **The red box (3 min):**
   - **Guest Payment Needed:** tap the guest, **Cash** or **Credit**; it drops off.
   - Go to tomorrow: **Closing Notifications** lists the reservation inside the court maintenance closure, with who to call. Open or cancel it from there.
3. **Public view (1 min):** in the member window, signed out: labels only (Reservation, class, PCT), never names.
4. **Download the CSV (2 min):** Club, Reports, Bookings CSV, open in Excel. "One row per player, for auditing."

### 6. Court bookings, members (8 min)
Member window: sign in as **Tom Aney** (code in the Debug Console).
1. **Book:** Tom books a reservation and adds Terry. He sees what he owes, not Terry's rate.
   **Say:** "No Charge players are never shown as No Charge to other members. Only staff and that member see it."
2. **Limit:** Tom books a second; a third shows the limit notice (2 active, per site).
3. **Change, drag, cancel:** Tom drags his booking, then opens **Cancel Booking** and reads the late-cancel warning.
4. **Other member:** sign in as Terry. My Bookings lists Tom's reservation; the chip menu offers Cancel Booking (or Remove Me From Booking with three or more players).
5. **Staff side:** back on the staff tab, the toast and chime. **Confirm Member Reservations** in the red box, **Confirm Booking**.
6. **Drop-in:** John's 4.5 Group, **I Am Coming**, spots filled goes up.

### 7. Quick mentions (3 min)
- **Scheduling classes:** admin, Indoor, Programs, Live Ball Games, `...`, **Schedule Session**: a whole session booked at once, conflicts listed.
- **Prices typed once:** change the guest fee and every page follows.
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

**If asked**
- "What if you're unavailable?" Staff do everything in forms; only code changes need a developer.
- "Old links?" PDF links keep working; a missing page suggests matching pages.
- "Is it safe?" Only listed staff and members sign in, by emailed code. Guests' names never show publicly.
- "Backed up?" Not decided yet; I'll come back with a plan and its cost.
- "Can we change the look?" Text, prices, photos, events and programs yes; layouts are a developer change.

## After the demo
Every demo-only difference. Each stays until you tell Claude to remove it.
- **Timers:** banner and alert strips change every 10 seconds, normal is 30 (`const interval = 10_000` in `src/Scripts/shared/banner.ts`); court page refresh and member reservation alerts every minute, normal is 2 (`const Every = 60_000` in `src/Scripts/shared/poll.ts`).
- **Presentation menu** (Admin, per browser): **User Merge Support** and **Full Membership**: ship on, ship off, or remove the switch.
- **Importer:** `DoubleForPresentation` in `EventPhotoImport` (every event photo twice); `Import:SampleData` (mock members, 14 days of bookings, John's 4.5 Group (Demo), the court maintenance closure, the guest fees); Terry Aney and Tom Aney test members; What's New samples dated through Dec 18 the Fall Shout Out images with no update, and the ADP Drop Ins update with no banner.
- Ask the club for the final member file (RTC-10). When all of these are done, re-import once.
