# Questions for the club

Started 2026-11-18. The only document the club staff see. It's given to them once the public site is in beta and Terry has reviewed it (RTC-00, "Club review"). Answers are recorded in the plan named after each question.

1. **Check the site page by page.** Please look at every page and confirm the prices, programs, dates and wording are right, rather than answering a list of data questions. Note anything that's wrong on the page itself. (→ RTC-09)
2. **Email.** Staff sign in with a code sent by email. Does the club already have an email service the site can send through, or should one be set up? (→ RTC-00, the last step before going live)
3. **Member list.** Should this site keep the club's member list? If yes, it can be the master list: staff pick members by name when booking, and it can export a CSV for other systems the club uses. If no, the list holds only the names typed in at the desk (each kept as a guest so it's found next time), and staff can still charge any guest as a member on a booking. (→ RTC-04)
4. **Bookings that cross a rate change.** When a booking runs past the time one rate ends (e.g. 3:30–5:00pm, with Prime-Time from 4pm), how does the desk handle it today? Version 1 gives each player one rate for the whole booking. When a booking needs a mix, staff pick the Custom rate, type the blended hourly price, and add a Desk Note such as "split based on Prime-Time" so whoever reads the Fees report knows why. Is that enough, or should staff be able to give a player two rates with the time the second one starts? (→ RTC-04)
5. **Parties and Birthday Parties.** The site shows them as two services on one Parties & Birthdays page: Parties (site rental, call for details) and Birthday Parties (priced by the number of children). Is that right, or should they be two pages? (→ RTC-07)
6. **"The public will see" line when booking.** The booking screen can show a line with exactly what the public schedule will display for that booking (e.g. "Reservation — Priya Raman", when that member chose to show their name). Is it useful at the desk, or should it be left off? (→ RTC-04)
7. **A photo of strings.** The Pro Shop page's In the Shop section shows a photo over Racquets, Apparel & Shoes and Strings. Strings borrows a shop photo for now: could someone take a good, sharp photo of just string packets or spools? (→ RTC-03, the Pro Shop page's photos)
8. **Pro Shop photos.** The Pro Shop page shows an "At the Pro Shop" photo carousel from the photos staff add in admin (Pro Shop, Photos). The best use is the latest and greatest: upload new racquets, shoes and apparel as they come in, and remove old ones. With no photos the section simply doesn't show. (→ RTC-03)
9. **Pros' start years.** The Private Lessons page shows each teaching pro with "Since {year}" under their photo when we know the year they started at RTC. Could you send each pro's start year (an estimate is fine)? Staff can also enter it on each pro in admin. (→ RTC-07)
10. **Packages and punch cards.** When someone buys a court-time package or punch card (the Weekday Play Package, a card for 10 visits), should the site keep track of who bought it and how many uses are left, counting one off each time it's picked as their rate on a booking, with a report of what's left? Today staff only pick the rate; nothing tracks who bought what. (→ RTC-04, RTC-11)
11. **Pros' small groups.** Do pros run small drop-in groups (not a set program) that the club promotes, say with a flyer, and that players ask to join? If so, the site could list them as instructor-led programs with only a name and description, not in Events, so the desk books players into one as a lesson. (→ RTC-04, RTC-11)
12. **Hidden programs when booking a class.** The desk books a class on the courts by picking it from the site's programs. The list includes programs hidden from the public site, since a class may still run while its page is off (a private group, a program being reworked). Should hidden programs stay in that list, or be left out? A name not in the list can always be typed in. (→ RTC-04)
13. **Bookings shorter than a half hour step.** Courts are booked in half hours, so every booking is 30, 60, 90 minutes and so on. Do any classes or lessons run 45 or 75 minutes? We believe only Quickstart does (45 minutes per level, back to back), and the plan is to book both levels as one 90-minute class with each level's time shown on the booking. Is that right, or do other programs or lessons need quarter-hour times? (→ RTC-04)

## Club presentation (Terry's notes, left out of the staff copy)

### Prep
- **A few days before, tell Claude the presentation's date and time.** Claude re-imports the database (the sample bookings cover the 14 days from the import, so it has to be the same week), checks that day's schedule looks good (a busy afternoon, Quickstart's Court Display line, a lesson, a reservation with a public name, a PCT group) and gives you the exact `?at=` links for it.
- **On the presentation laptop, sign in as staff:** the Court display's `?date=` and `?at=` only work for signed-in Bookings staff (Admin included), and the board shows a yellow Preview chip while they're used. Signed out, the same links show the live board.
- **`?at=` links for a weekday** (Indoor; add `&date=yyyy-MM-dd` for another day; times are 24-hour, e.g. `16:15`):
  - `/courts/indoor/display?at=7:45`: before opening, every court "Opens at 8am" with the day ahead under Later.
  - `/courts/indoor/display?at=9:00`: Senior Doubles on Courts 1–3, a PCT group on Courts 4–5, Court 6 open until a reservation at 9:30.
  - `/courts/indoor/display?at=16:15`: Junior Development on Courts 1–3, Quickstart on Court 4 with its two levels' times (the Court Display tag), a private lesson, an open court in optic yellow.
  - `/courts/indoor/display?at=18:45`: the evening rush, every court busy.
  - `/courts/indoor/display?at=22:05`: "Closed for the Day" with tomorrow's hours.
  - **Outdoor Scroll** needs a day the outdoor site is open with bookings: `/courts/outdoor/display?date={a summer weekday}&at=10:00`. In the off-season, ask Claude to set up an Outdoor sample day first.
- **Leave `DoubleForPresentation` on** in `EventPhotoImport` (every event photo is in its gallery twice, so the albums look full). **After the presentation:** tell Claude to turn it off, then one clean re-import (RTC-07 log).

### Polish pass (Terry, 2026-12-01; after RTC-15 step 13)
Claude reworks this section with Terry:
- **The script:** review it, leading with what the old site couldn't do.
- **Other options:** show the prototypes Terry has noted (the layouts below, and any others he names).
- **Odd and rare scenarios:** point out the member and booking cases the build handles and the protective edge cases it codes for, e.g. weekly hours left as rows until a later review.
- **Order:** the public site first, then how staff should be trained on admin.
- **Questions:** mark each club question (here and in the staff list above) as required to continue or not. Question 2 (email) now starts from the club using Zoho.

### Presentation (things to show)
- **The Court display** (`/courts/indoor/display`, or the Court Display link on Home and the dashboard): style A, Court Floor, with the `?at=` links above: now and Later on each court, the Court Display line on a class, Outdoor Scroll and its pager, Full Screen. For comparison, B, Day Sheet is in `.vscode/Prototypes/court-display.html` (the `prototypes` launch config).
- **The public Full Schedule** at `/courts/indoor/schedule` (labels, and names only of members who chose to show them); today the public sees Open Times only.
- **The past-events layouts** in `.vscode/Prototypes/events-past-layouts.html` (`#carousel` or `#side` opens one): Current, Carousel and Side List. Side List is the one on the site (RTC-01 Events).
- **The What's New flyer layouts** in `.vscode/Prototypes/whats-new-flyers.html` (`#layout=current`, `original` or `more`): Current, Original and Show More, with Ladies Night Out as a Flyer and as Flyer (navigate on click). The one on the site is Terry's pick (RTC-08).

### Questions (to confirm before done)
- **Court display style:** keep A, Court Floor (built), or switch to B, Day Sheet? (→ RTC-01, RTC-04)
- **Court display details:** is Outdoor Scroll's 30 seconds a row right? Is it fine that only members who chose to show their name appear, as on Court Availability? Should the 60/90-Min lines show on it (left off for now)? Where will the monitor go, and which computer drives it? (→ RTC-04)
- **Court Display lines on classes:** each comma starts a new line on the display ("QS1 4:00-4:30, QS2 4:30-5:00" shows as two). Will the desk use it that way, and for which programs besides Quickstart? (→ RTC-04)
- **The public Full Schedule:** should the public see it too, or keep Open Times only? (→ RTC-04)
- **Past events and What's New flyers:** which layouts does the club prefer? (→ RTC-01, RTC-08)
