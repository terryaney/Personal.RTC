# Questions for the club

Started 2026-11-18. The only document the club staff see. It's given to them once the public site is in beta and Terry has reviewed it (RTC-00, "Club review"). Answers are recorded in the plan named after each question.

1. **Check the site page by page.** Please look at every page and confirm the prices, programs, dates and wording are right, rather than answering a list of data questions. Note anything that's wrong on the page itself. (→ RTC-09)
2. **Email.** Staff sign in with a code sent by email. Does the club already have an email service the site can send through, or should one be set up? (→ RTC-00, the last step before going live)
3. **Member list.** Should this site keep the club's member list? If yes, it can be the master list: staff pick members by name when booking, and it can export a CSV for other systems the club uses. If no, the list holds only the names typed in at the desk (each kept as a guest so it's found next time), and staff can still charge any guest as a member on a booking. (→ RTC-04)
4. **Bookings that cross a rate change.** When a booking runs past the time one rate ends (e.g. 3:30–5:00pm, with Prime-Time from 4pm), should the whole booking use one rate, or should staff be able to split it between two? We'll show a prototype of a manual split on the booking screen. (→ RTC-04)
5. **Parties and Birthday Parties.** The site shows them as two services on one Parties & Birthdays page: Parties (site rental, call for details) and Birthday Parties (priced by the number of children). Is that right, or should they be two pages? (→ RTC-07)
6. **"The public will see" line when booking.** The booking screen can show a line with exactly what the public schedule will display for that booking (e.g. "Reservation — Priya Raman", when that member chose to show their name). Is it useful at the desk, or should it be left off? (→ RTC-04)
7. **A photo of strings.** The Pro Shop page's In the Shop section shows a photo over Racquets, Apparel & Shoes and Strings. Strings borrows a shop photo for now: could someone take a good, sharp photo of just string packets or spools? (→ RTC-03, the Pro Shop page's photos)
8. **Pro Shop photos.** The Pro Shop page shows an "At the Pro Shop" photo carousel from the photos staff add in admin (Pro Shop, Photos). The best use is the latest and greatest: upload new racquets, shoes and apparel as they come in, and remove old ones. With no photos the section simply doesn't show. (→ RTC-03)
9. **Pros' start years.** The Private Lessons page shows each teaching pro with "Since {year}" under their photo when we know the year they started at RTC. Could you send each pro's start year (an estimate is fine)? Staff can also enter it on each pro in admin. (→ RTC-07)

## Club presentation (Terry's notes, left out of the staff copy)
- **Show the club all three past-events layouts** in `.vscode/Prototypes/events-past-layouts.html` (the `prototypes` launch config; `#carousel` or `#side` opens one): Current, Carousel and Side List. Side List is the one on the site (RTC-01 Events).
- **After the presentation:** tell Claude to turn off `DoubleForPresentation` in `EventPhotoImport` (every event photo is in its gallery twice), then one clean re-import (RTC-07 log).
- **Show the club the What's New flyer layouts** in `.vscode/Prototypes/whats-new-flyers.html` (the `prototypes` launch config; `#layout=current`, `original` or `more`): Current, Original and Show More, with Ladies Night Out as a Flyer and as Flyer (navigate on click). The one on the site is Terry's pick (RTC-08).
