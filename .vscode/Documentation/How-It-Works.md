# How the RTC site works

For club staff: what each public page shows and where it comes from, how the staff pages work, and how court bookings work. Nothing here needs any technical knowledge.

## Contents
- [The public site](#the-public-site): [things that update on their own](#things-that-update-on-their-own), [Home page](#home-page), [programs](#programs-on-the-site), [site pages and services](#site-pages-pro-shop-lessons-and-parties), [Our Pros](#our-pros), [events](#events-on-the-site), [photos and documents](#photos-and-documents), [error pages](#error-pages)
- [The staff site and admin](#the-staff-site-and-admin): [signing in](#signing-in), [roles](#what-each-role-can-do), [finding your way](#finding-your-way-around), [editing a page](#editing-a-page), [lists and rows](#lists-and-rows), [prices and values in text](#prices-and-values-in-text), [Current Season](#current-season), [What's New](#whats-new), [events](#editing-events), [programs](#editing-programs), [site sections](#site-sections), [pros](#pros), [Home Page](#home-page-photos), [Media](#media), [Seasonal Maintenance Mode](#seasonal-maintenance-mode)
- [Court bookings](#court-bookings): [where things are](#where-things-are), [finding a day](#finding-a-day), [booking a court](#booking-a-court), [guests, fees and payment](#guests-fees-and-payment), [changing or deleting](#changing-or-deleting-a-booking), [closures](#closures), [seasons and hours](#seasons-and-hours), [classes](#classes), [PCT groups](#pct-groups), [Members](#members), [Staff Hours](#staff-hours), [Reports](#reports-admins), [court display](#court-display)

# The public site

Most of the public site builds itself from data staff already keep (hours, programs, prices, events, photos), so there is very little page text to edit by hand.

## Things that update on their own
- **Open hours and closures** come from each site's seasons, weekly hours and schedule exceptions. Change them on the site's hours pages, and the home page, site pages, This Week and court availability all follow.
- **Which site shows first** (in the Programs menu, Find a Program and the home page) follows the season. On Auto, a site comes first 14 days before its Registration Opens date. You can force Indoor or Outdoor from the dashboard's Current Season setting.
- **Prices** are typed once. Program cost lines, price lists and any staff text that names a price all read the same number, so changing a price changes it everywhere (see [prices and values in text](#prices-and-values-in-text)).
- **Nothing is ever hand-edited on the home page hero.** Its status, availability lines and session line come from hours, bookings and program sessions.

## Home page
- **Hero photo:** picked at random on each visit from the current season site's **Hero Photos** (Site Details). One photo in the list always shows.
- **Site panels:** today's status, the next open reservation times (60 and 90 minutes) and the current or next junior session. A site with no open hours in the next 14 days says when courts open again.
- **Banner strip:** any What's New item marked **Show As Banner**.
- **Schedule alert:** every closure, special or extra hours entry shows automatically from 7 days before its first day.
- **This Week at RTC:** built from closures and special hours, events, session starts and class times for the current season site. Class times show only while a session is running and the site is open. A week with nothing in it hides the section.
- **What's New:** the items on the What's New page, in the order you drag them, between their Show From and Show Until dates. One item can be **Featured**, with an optional big figure such as "$99 per month".
- **Find a Program:** every enabled, listed program by group, with its Medium Name and members' price, plus Private Lessons and Birthday Parties from their price lists.
- **At the Club:** the **Home Page** photo list; the first photo is the large one.
- **Two Sites, One Club:** each site's photo, address, hours, court rate, guest fee and phone.
- **Edit Home Page** in the footer (when signed in) opens the home page's admin.

## Programs on the site
- Each program has its own page per site; Indoor and Outdoor versions are separate programs you edit separately, even when their text is the same.
- **Enabled** shows a program publicly. A program can't be enabled until it has a level and a class time.
- **Do Not List Publicly** leaves a program out of menus and lists, but its page still opens from a direct link and it can still be booked.
- **Names:** Name is the full name; Medium Name is used in Find a Program, the "Also for" lists, This Week at RTC and column headings; Short Name is for booking screens. Blank falls back to the longer name.
- **Key facts:** Cost is built from the members' price, the public price and the unit ("Per Visit: $18/member, $28/public"). Registration, Membership and the phone come from the site and program settings; you don't type them on the program.
- **Schedules:** a program with several schedules (Daytime, Evening, Saturday) shows a tile per schedule that visitors pick from. Each schedule has its own sessions, weekly hours and Take Note lines.
- **Special days** (such as Saturday Afternoon Live) show after the weekly rows with a green label. Add a Take Note line explaining them.
- **Please Take Note** shows the program's Take Note list, then the chosen schedule's.
- A program's web address is set when it's added and never changes, so shared links keep working.
- **Edit {program}** in the footer opens that program's editor.

## Site pages, Pro Shop, Lessons and Parties
- **Indoor and Outdoor pages** show today's status, key facts, the site Summary, hours (each season's Note under its hours), court time and fees, membership dues, the site's programs and the **Site Page Photos** list.
- **Pro Shop** shows each shop price group as a section, with its note under the items, and the **Shop Photos** list as a carousel (hidden when empty).
- **Private Lessons** and **Parties & Birthdays** use their built-in price groups: the group's text, its prices and its photos. These groups can't be deleted.
- **Court Time & Fees** show each court rate's description, which you edit with the rate in Booking Details.

## Our Pros
- A pro shows publicly only when **Enabled** (a new pro starts disabled).
- The Bio is one text; each section starts with `#` and becomes a heading and an "On This Page" link.
- A pro's web address is set when they are added and never changes.

## Events on the site
- An event's dates are its occurrences. A recurring event gets a new date each year; past years keep their own pages, so old links keep working.
- **Coming Up** lists upcoming dates with their photo (the Thumbnail, else the first gallery photo), countdown and text.
- **Earlier This Year** and **Last Year** list past dates; a date with no photos and no Closing Summary is greyed out. Add photos to an occurrence's **Gallery** or write a **Closing Summary** to bring it to life.
- **Closing Summary** is written after the event (winners, thanks). It shows only once the last day has passed, under "How It Turned Out…".
- **Theme** (Ice Cream, Fourth of July, Halloween, Ladies Night Out) dresses the event's page, tile and What's New card for every year. Pick None for a plain look.
- **Times** are optional and the same each day; a new date copies the previous date's times and text.
- Deleting an event or a date also removes its What's New promotions.

## Photos and documents
- Every image lives in the **Media** library, in a fixed folder or in an event date's gallery. Pages show images only through their photo lists (Hero Photos, Site Page Photos, Shop Photos, service photos, What's New images, the Home Page list), never "every image in a folder".
- **Caption** is the one caption every list shows. **Crop** sets which part of the photo shows wherever it's cropped.
- Removing a photo from a list keeps it in the library. Deleting an image from the library removes it from every list and clears any field using it.
- **Documents** are public PDFs at `/documents/{File Name}`. Updating the file keeps the same link, so printed and old links keep working.
- **Add a Club Photo** (from Media) is the quick way to post photos from a phone, straight into today's event gallery or a folder. While an event is on, signed-in content staff also see an **Add Photos** button on the event's page, its Today card on Home and the top of the dashboard, which opens it with that event picked on a phone or tablet, and the occurrence's admin Gallery on a desktop.

## Error pages
- A missing page (404) suggests up to three pages that match words in the address, and explains that old links didn't all survive the rebuild.
- A staff page you don't have the role for (403) says which role it needs.
- During a site update visitors see "Rain delay.", which refreshes itself every 15 seconds.

# The staff site and admin

## Signing in
- Staff on the club's staff list, and members with an email in the member list, can sign in; there's no sign-up. If you are both staff and a member with the same email, you sign in as staff and also see your own bookings.
- The club can turn member sign-in off in the site's settings. Then only staff can sign in, and the only link is **Staff Sign In** in the footer.
- Only people on the staff list get the staff pages. To add or remove staff, or change what they can do, the list is edited in the site's settings. A person taken off the list is signed out on their next click.
- Go to **Sign In** at the top or in the footer of any public page (or open any staff page). Enter your email and press send. The page always says "If that address is registered, we sent a code", whether or not you're on the list.
- Check your email for a 6-digit code and enter it. A code lasts 10 minutes and allows 5 tries; you can ask for a new one with **Send a new code** (up to 5 an hour).
- You stay signed in for 30 days of use on that browser. **Sign out** (top right, or the profile icon on a phone) takes you to the public Home page.
- If you open a page your role doesn't cover, a **No Access** page says which role you have and which the page needs.

## What each role can do
- **Admin:** everything, including Reports and the Presentation menu.
- **Content:** every content page (sites, What's New, Events, Media, Home Page, Pros), photo and document uploads, and Seasonal Maintenance.
- **Bookings:** making bookings, seeing every name on Court Availability, and Members.
- **Accounting:** the Accounting pages, to review, correct and process staff hours.

Everyone with their own sign-in, whatever their role, can log their hours under Employees. A shared sign-in like "Front desk" can't. A person can hold more than one role.

## Finding your way around
- The **Dashboard** lists the site areas: **Rochester Tennis Connection** (club-wide content), **Indoor** and **Outdoor**. Each row shows its sections in grey; click a row to open that area. **Employees** (your own hours) and **Accounting** have their own rows. You see only the rows your role covers. Under it: what's live in What's New, what ends this week, and what's scheduled.
- Each area's dashboard lists its sections. Indoor and Outdoor have Details, Seasons & Hours, Membership, Booking Details, PCT Groups and Programs. The RTC area has What's New, Events, Media, Home Page, Pro Shop, Pros, Members and Reports. Its Pro Shop opens the prices, services and photos stored under Indoor, so it's on Indoor's Seasonal Maintenance checklist as **RTC › Pro Shop** and Indoor's Apply publishes it.
- The top bar shows which area you're in ("RTC Staff: Indoor Site"). Under it, breadcrumbs lead back up, and the page bar holds the page's title and its buttons (Add…, Usage, Maintenance). On a phone the buttons shrink to icons.
- The footer links to the public site, Court Availability, the Guest Court Display (Bookings), and **View Site Page**, which opens the public page for what you're editing in a new tab.
- Each area page has its own address, so bookmarks always open the same page.

## Editing a page
- Each page is a plain form. Longer text boxes take simple formatting (markdown); each has a **Data Values** and a **Formatting** button, and any problem with the text shows right under the box.
- The **Preview** at the bottom of an editor shows what visitors will see. For an event occurrence, **Preview View** chooses one component from Events or Home. **Today** shows the Home spotlight before gallery photos are added. **We're Having a Blast!** uses the gallery, and **We Had a Blast!** shows the recap when there are photos or a closing summary. A pro's preview shows their profile and bio. Membership shows the dues and fee notes. Every program step previews as you type, leaving out anything only half entered (a session with no dates, a time with no end).
- Nothing saves until **Save**; **Cancel** goes back up one level. Pressing Enter in a field doesn't save. Saving with nothing changed says "Nothing changed."
- Leaving a page with unsaved changes (a link, Back or Sign out) asks first: **Stay on this page** or **Leave without saving**.
- If something is wrong, the field turns red with a "!" and a message saying what it needs, and a red box under Save lists every problem with a link to each.
- Numbers are typed in plain boxes; the box only accepts characters that fit (money, percent, whole numbers).
- Drop-down lists look like the row menus; "Pick one" means nothing is chosen yet.
- There's no undo or history: a save replaces what was there. If two people edit the same thing, the last save wins.

## Lists and rows
- Click a row to open it. The **…** menu on a row has Edit, Delete and any other actions.
- Drag the grip at the left of a row to reorder it (or Alt+Up / Alt+Down on the keyboard). The new order saves at once.
- Add buttons sit in the page bar above the list.
- Deleting is permanent and always asks first, saying how many other things use what you're deleting. Deleting a group deletes its items too, and the confirm says how many. Some things can't be deleted while they're in use; the message says why and what to do first ("To delete it, first …, then try again.").
- Updates and events have **Show From** and **Show Until** dates, so they appear and disappear on their own; lists mark them Scheduled, Live or Expired.

## Prices and values in text
- Staff text can show a live value such as a court rate or the guest fee with `[name](value)` (for example `[indoor.site.guest-fee](value)`). Search the **Data Values** pane (for example "guest" or "prime", or `*` for all) and **Insert** writes it for you. The text always shows today's value, so changing a price updates every page that mentions it.
- Automatic site values include fees, phone, the public booking window, max active public bookings, ball machines and site-wide program dates. The automatic ball machine count follows the current season, or the next season while the site is closed.
- Dues, court rates, Pro Shop groups and items, seasons, programs and program levels appear after you save a **Data Value Key**. A level needs its program's key, just as a price item needs its group's key. For example, a season keyed `winter` supplies `indoor.season.winter.first-day`, and a program keyed `junior-development` with a level keyed `beginner` supplies `indoor.program.junior-development.level.beginner.name`. Optional fields can be blank. Descriptions insert as plain text. Each year's copy of a season keeps its key, so `indoor.season.winter.first-day` always means the winter season running today, else the next one to start, else the last one; text using it never needs changing.
- Notification emails can use these values too, plus their own: `[Court](value)`, `[Date](value)`, `[Time](value)`, `[Site](value)`, `[Program](value)`, `[Reason](value)` and `[Instructor](value)`.
- A **Used in N Locations** chip beside a field shows where its value appears, and the **Usage** button lists them all. A value that's in use can't have its key changed, and deleting its row warns that those places will show nothing.
- Formatting: `#` starts a section heading; `[text](bold; italics; underline; color: red)` styles words; lines starting with `>` become a green callout box. The **Formatting** pane lists every format with how it looks: **Insert** adds a sample to change, and **Apply** formats the words you've selected. Unknown names, styles or links block Save and are listed under the box.

## Current Season
On the Dashboard's Rochester Tennis Connection row, **Current Season** decides which site's programs the public site shows first. **Auto** switches on its own a set number of days before each site's registration opens (the **?** shows the real dates); pick Indoor or Outdoor to override. It saves as soon as you pick.

## What's New
- The list shows current updates in the order they appear on Home (drag to reorder), then the expired ones, newest first. Chips show whether each is live, scheduled or expired, and whether it's on the banner or featured.
- **Add Update** writes your own update: title, label, dates, images and text. **Promote Event** promotes one date of an event; its title comes from the event. It stays in What's New through the day before the event (even while This Week shows it as Tomorrow), and on the banner through the event's last day.
- **Show After** chooses where a new update goes in the list.
- From a row's menu: **Show On Banner** puts it in the strip across the top of Home (several banners take turns every 30 seconds), and **Feature On Home Page** makes it the large lead card. Only one update is featured at a time; featuring one replaces the other.
- **Images:** add one or more; the first is the card's picture and clicking it opens all of them. **Image Shown As:** Thumbnail (a cropped picture above the text), Flyer (the whole picture, then the text), or for a promotion, Flyer that opens the event page. **Flyer Show %** sets how much of a tall flyer shows before it fades.
- Put the line `[+ Show More](show-more)` in long text to cut the card there; visitors tap to read the rest. Text over about 400 characters without it gets a warning.
- The **Home Page Preview** under each page shows the banner and What's New section with your unsaved changes.

## Editing events
- **Add One-Time Event** for something that happens once; **Add Recurring Event** for something that comes back (usually yearly). This can't be changed later.
- An event holds what stays the same (title, who it's for, where). Each **occurrence** is one time it happens: dates, entry form, deadline, cost, text and thumbnail. For a recurring event, **Add Occurrence** starts from last time's text.
- After an occurrence ends, its optional **Closing Summary** shows on the public page.
- **Gallery (N)** on an occurrence opens its photos: drop photos in, drag to order, add captions.
- Deleting an event deletes its occurrences and any What's New promotions of them.

## Editing programs
- Each site's programs are edited on that site's pages. The list groups Junior, Adult and Senior programs; drag to reorder, or use **Move To** to change group. **Enabled** in the row menu shows or hides a program on the public site. A yellow note under a program lists what's missing (levels, class times).
- **Program Details** at the top of the list sets the site's Programs Start and registration dates.
- A program is edited in four steps: **Details**, **Levels**, **Schedules**, **Weekly Hours**. **Save and Continue** saves that step only and opens the next; the last step offers **Save and Enable**. A new program stays Disabled until it has at least one level and a class time.
- **Levels** and **sessions** edit in place in their grid; changes are marked New, Edited or Deleted with **Undo** until you save the step. While a row is open, the rest of the page waits.
- **Schedules:** each schedule has its sessions (dates and skipped days as chips). **Weekly Hours:** a row per set of days, a column per level; **+** adds a class time (start and length).
- **Schedule Session** in a program's row menu books a whole session on the courts (see [classes](#classes)).

## Site sections
- **Details:** the site's name, contact details, brochure, and its page photos.
- **Membership:** fees, the guest fee, and the membership dues list.
- **Booking Details:** how far ahead the public can book, the ball machine fee, and the court rates.
- **Pro Shop:** price groups and their items (stringing, strings and so on). **Services** (Private Lessons, Parties, Birthday Parties) also have page text and photos and can't be deleted.
- **Seasons & Hours** and **PCT Groups** are covered under [court bookings](#court-bookings).

## Pros
The list shows each pro with their photo; drag to order. **Enabled** in the row menu shows or hides them on the public site; a new pro starts hidden. The editor has their details, photo and **Bio**.

## Home Page photos
Choose and order the photos in the home page's **At the Club** carousel.

Every photo list (Home, a site's hero and page photos, the Pro Shop, a service, an update's images) shows cards like an event's Gallery: pick a photo from Media (or **Upload New** to drop in a new one), drag the grip to order, **Edit** opens the photo in Media, and **Remove** takes it off the list but keeps it in Media.

## Media
- **Media** holds every photo and document. **Show** picks a folder (Indoor, Outdoor, Pros, Pro Shop, Flyers, Shout-Outs, Miscellaneous), Events, or Documents.
- Drop photos (JPEG, PNG or WebP, up to 15 MB, 30 at a time) on a folder. iPhone photos convert automatically; a HEIC file needs saving as a JPEG first. Photos are resized and their location data removed.
- Click a photo to edit its caption, folder, date taken and **Crop** (which part stays in view when the photo is cut to fit: Top through Bottom), see where it's used, replace it with a new picture (which resets the Crop), or delete it.
- Picking a photo for a page: the picker opens on the page's own folder, newest first, with a filter and search. **Upload New** adds a photo straight from the page.
- **Delete Images…** selects up to 25 photos to delete at once. Deleting a photo removes it from every list and empties any field that used it (the confirm lists them). Removing a photo from a list only takes it off that list.
- **Documents** (PDFs): **Add Document** gives it a title and web address. **Update File** swaps in a new PDF and keeps the address, so printed and shared links keep working. The brochure and entry-form pickers offer **Update Form** and **Upload New** too. A document in use can't be deleted.
- **Add a Club Photo** (the camera button on a phone or tablet): take or choose several photos, caption each, and **Publish**. They go to today's event if one is running, or a folder you pick, else Miscellaneous.

## Seasonal Maintenance Mode
Used once a season to put the new brochure's prices, dues, programs and hours on the site all at once.
1. **Start:** on the Dashboard, open the Indoor or Outdoor row's menu and choose **Seasonal Maintenance Mode**. The public site keeps showing the current values until you apply. If some of the site's seasons are over, the dialog lists them: tick the ones you're starting a new season for, press **Next**, and pick each new season's First Day and Last Day (filled in a year on). **Start** adds a copy of each to the draft, with its weekly hours, ball machines, note and Data Value Key. Leave them all unticked to only edit the seasons already there.
2. **Edit:** that site's Details, Pro Shop, Seasons & Hours, Membership, Booking Details and Programs pages now edit a private draft; they show an amber **Maintenance** chip. Everything else, including the other site, special days and PCT Groups, still edits the live site. Photos and documents are never drafted: uploads and changes to them are live at once, and they can't be deleted while a draft is open.
3. **Checklist:** the **Maintenance** button (it shows how many are done, like "2/6") lists each section to update. Everyone sees the same ticks. After saving a section, you're asked whether to mark it done.
4. **Optional, AI Brochure Import:** the **AI** button walks through four steps: download the rules file, download the brochure PDF, give both to your own AI (ChatGPT, Claude, Copilot) with the short prompt shown, and upload the file it returns. **Process Results** lists every value that differs from the draft; untick any you don't want and press **Apply**. Values the AI wasn't sure of are flagged with what to check. **Not Imported** lists what didn't fit, and **AI Notes** the AI's remarks; both can be downloaded. Imported values still need each section opened, checked and ticked. Special days are never changed by an import.
5. **Finish:** **Leave Maintenance Mode** (end of the checklist, or the row menu) shows what the draft changes. **Apply** (once every item is ticked) puts it all live at once; **Discard** throws the draft away. If the draft removes or renames a value that other text on the site uses, the dialog lists each place, and **Download Checklist** saves that list to work through. If it changes a drop-in program's price, limit or drop-in recording while that program still has classes booked, the dialog lists those too: players added to those classes after Apply get the new values, so to keep the current session as it is, Apply after its last class.

# Court bookings

For front desk staff (the Bookings role) and Admins.

## Where things are
- **Court schedule:** the Courts link for each site (Indoor or Outdoor) opens the **Full Schedule**: courts across the top, half hours down the side, every booking. Signed in, you see every name and can book.
- **The public** see the same Full Schedule with each booking's label (Reservation, class name, PCT). They never see players' names; a signed-in member also sees their own name. An **Open Times** view (a bar per court showing when it's free) is still available at the site's `/open` address.
- **Not ready to show courts online?** The site's settings can hide court availability from everyone but signed-in staff. The Home page then says "Online court availability coming soon." and still lists drop-in classes and their times.
- **Your name menu** (top right when signed in): **Employee Records** ([Staff Hours](#staff-hours)), Staff Dashboard, Member Directory, each open site's Court Display, Edit for the page you're on, the Outdoor Rain Plan, **Close Now** / **Reopen**, and Sign Out.
- **Admin areas:** each site's **Seasons & Hours** (open hours and closures), **Booking Details** (rates), **PCT Groups**; and under Club: **Members** and **Reports**.

## Finding a day
- Tap the date to open a calendar, or use the week strip: ‹ and › move a week (or swipe sideways). **Today** brings you back.
- The schedule refreshes itself (every minute for now), so you don't need to reload.
- On a phone you see two courts at a time; use ‹ › above the grid or swipe to see the others.
- Bookings that are already over are drawn lighter, for everyone.
- Members and the public can look a month ahead; members can book only as far as the booking window.

## Booking a court
There are three ways to start:
- **Tap an open half hour** on the Full Schedule: that court and start time are filled in.
- **60-Min / 90-Min Reservations:** the next three start times that still have room, with how many groups can play ("2 available 4pm-5pm"). Tap one to book it.
- **Book Other Time:** a blank booking where you choose the start.

The dialog always loads the latest bookings when it opens. Then:
1. **Start and Length.** Length is 1, 1½ or 2 hours, or Other for an end time.
2. **Courts.** The **Suggested** line proposes courts; **Use This** fills them in. Or pick from the court list, which shows how long each court is free. If no single court is free the whole time, the booking can move courts part way through ("At 5:30pm, use Court 3"). **Start Over** clears your court choices. The small schedule in the dialog shows what's around your booking.
3. **Type:**
   - **Reservation:** pick the players. Anyone can reserve.
   - **Permanent Court Time (PCT):** pick the group, or No Group.
   - **Class / Program:** pick the class (you can type a name that isn't listed).
   - **Private Lesson:** pick the instructor if known; students are optional.
   - **Birthday Party:** pick the instructor if there is one, and add whoever is throwing the party under **Hosts**. Type each host's hourly price; hosts pay no guest fee.
   - **Closed:** closes one or more courts for a reason, such as a repair (see below).
4. **Players** (Reservations and Private Lessons). Search by name. If the person isn't found, choose **Use '{name}' as a guest** and type their first and last name; they're added to the member list when you save, so next time you can just pick them.
5. **Rate** for each player is chosen for you (No Charge members get No Charge on Reservations; otherwise Court Time or Prime-Time by the start time). Change it if needed. **Custom** lets you type an hourly price.
6. **Ball Machine** (Reservations): shows how many are free at that time.
7. **Repeat** (PCT, classes, lessons): every week on that day, or on the first of that weekday each month (offered on a date in the month's first week), until a date within the season.
8. **Desk Notes** are for staff only. **Court Display** (classes) is a short public line shown under the class name.
9. **Save.** You may be asked to confirm:
   - a player is already booked at that time (it's allowed: say yes if that's right);
   - a new guest will be added, or a guest fee is waived.

If someone else booked the same court a moment before you, the save says so and nothing is double booked. **Booking Saved** then shows a sentence to read to the caller ("Court 4 is booked Wednesday, November 4, from 4:00pm to 5:00pm.") and the details.

## Guests, fees and payment
- A player is a **member** for a booking only if they have a membership at that site. Everyone else is a **guest** and owes the guest fee.
- To waive the guest fee for one booking (for example, a new member not yet in the list), open the bill icon beside that guest and choose **Waive Fee** (choose it again to charge the fee).
- Mark how someone paid with the **Paid** button beside their rate: **Cash** or **Credit**. Members who don't pay at the desk are charged to their account. When a member pays for their guest (not in a drop-in class), open the guest's Paid button, tap the member's name and choose **Cash**, **Credit** or **Charge** (to the member's account). If you later take that member off the booking, Save tells you what happens to the guest's payment before you confirm.
- **Guest Payment Needed**, in the red box (**Staff Actions Needed**) above the schedule, lists every guest still to pay that day (and guest ball machine fees, and drop-in visitors who owe). Tap a name and choose Cash or Credit, or tap a member's name there if they are paying for the guest; the name drops off the list. It works on any day, so you can catch up later. A red number on Home's **See Court Availability** and after **Court Availability** in the menu counts today's items in the red box at the current season's site.
- The court fee is shared equally among the players; the ball machine is free when any player is a member at that site.

## Changing or deleting a booking
- Tap a booking (or its **pencil**) for a menu: **Open Booking** to edit it, or **Cancel Booking** to cancel it (with an optional reason). A class also has **Release Part of Booking**, to open up courts or half hours it isn't using that day. A booking that's over opens straight away, except a class, which still offers Release Part of Booking.
- **Drag and drop:** hold a booking and drag it to another time or court on the same day. Green means it fits, red means it doesn't. Bookings that move courts part way, and repeating bookings, can't be dragged; edit them instead.
- **Repeating bookings:** the menu offers **Edit This One** (change just that date) or **Edit This and All That Follow** (only Court Display and Desk Notes for the rest), and **Cancel This One** or **Cancel This and All That Follow**. To change times or courts for the rest of a session, cancel from that date forward and book again.
- **Delete** is the trash can inside the edit dialog. You can add a reason. Deleting can't be undone; the club keeps a private record of what was deleted, with the reason.
- **Changing the date:** a booking's date can't be edited. The only date change is **Reschedule**, from the list of bookings caught by a closure (see below).

### Past days
- You can book, edit, delete and record attendance from today back 4 days. Older days are read-only unless you're an Admin.
- Once a booking is over, its type, class, PCT group and instructor can't change. Players, rates and payment still can.

## Closures

### One court (repairs)
Book it as **Closed** with a reason. The dialog warns when the court already has bookings: those are cancelled, or shortened if they overlap the edge. If you can, reschedule reservations first. When you save (**Close and Notify**), it lists:
- the bookings cancelled, shortened or losing a court, with what happens in bold, naming each PCT group, class and lesson pro so you know who to tell. A booking on several courts keeps its other courts; if a closed court is still open before or after the closure, that time becomes its own booking for the same group or players;
- the reservation and lesson players to call because they have no email; everyone else on those is emailed.

The Bookings download (Reports) has a **Closure Change** column for PCT bookings and bookings someone already paid for, so you can credit or refund them: what the closure changed, or "Cancelled" on rows for the bookings it cancelled.

### A whole site for the rest of today: Close Now
From your name menu, **Close Now** closes the site from the current half hour to closing. Give a reason (it shows on the Home page). It lists the bookings in that time and who to tell, but **does not cancel them**. **Reopen** undoes it.

### Planned closures and special hours (Seasons & Hours)
On a site's **Seasons & Hours** page, **Schedule Exceptions** + Add offers:
- **Closed:** a holiday, tournament, maintenance or weather, all day or for some hours.
- **Special Hours:** different hours for those days.
- **Extra Hours:** extra opening times.

Each needs a reason. The Home page shows an alert from 7 days before until the last day. Exceptions take effect right away, even during Seasonal Maintenance.

### Bookings caught by a closure
Closing time never cancels bookings by itself. When a closure or a change to weekly hours leaves bookings outside open hours:
- the exception (or season) shows a red count, and the dashboard shows the total;
- its page lists them under **Member Bookings**, **PCT Groups** and **Programs / Events**, with who to tell;
- for each, you can **Reschedule** (member bookings: pick a new date and courts), **Cancel** it, or **Cancel All**.

A booking left in closed time and never cancelled isn't counted as played in reports. Deleting the closure puts those bookings back on the schedule as normal.

## Member reservations
Members sign in with the email the club has for them and book their own court time online.
- **Where:** only at a site where they hold a membership, up to the booking window. Elsewhere the page says to call the desk.
- **How many:** each member can hold a set number of upcoming reservations per site (**Max Active Public Bookings** on Booking Details, 2 to start). At the limit they're told so instead of getting the booking form.
- **The form** is a simpler version of yours: always a Reservation, **I Want to Use a Ball Machine**, no Desk Notes, the member already listed as a player. They add other players by name, members of that site only. To bring a guest they turn on **I Will Bring a Guest That Will Check In and Pay Beforehand**; they can't add guests themselves. A booking needs another player, the ball machine, or that switch. Each player shows what they owe (No Charge, PT or CT rate). A member never sees that someone else is No Charge.
- **My Bookings:** at the top of Court Availability, a member sees their upcoming reservations, drop-in classes and private lessons, with a pencil to change or cancel. If you're also a member, you see yours there too. A teaching pro on the staff list also sees the private lessons and birthday parties they're the instructor for, with the students or hosts.
- **Changing and cancelling:** members change or drag only reservations they made, until the start. Clicking a reservation gives a short menu: the member who made it gets Open Booking and Cancel Booking; another player gets Cancel Booking, or Remove Me From Booking when three or more are playing. If another player cancels, the member who made it gets an email.
- **Late cancels are counted** for the club's review: a cancel less than 24 hours before the start, and more than an hour after booking, counts 1 for the member who made it, or a half each when another player cancels. Reservations you made never count. The member's confirm warns them only when it will count. What a high count should lead to is still for the club to decide.
- **Drop-in classes:** members tap **I Am Coming** to take a spot, and **I Have to Cancel** to give it up, until the class starts. A full class shows **Group Full**. Leaving late counts the same way, for spots they took themselves.
- **Confirming them:** **Confirm Member Reservations** is the first list in the red box above the schedule. Each new or changed member reservation waits there until you tap it and choose **Confirm Booking**, or open it and **Confirm and Save**. A toast and a chime on any staff page tell you about member reservations for today and tomorrow at either site, once per change.
- **Members bringing guests:** **Members Bringing Guests** in the red box lists each reservation whose member turned the guest switch on, with the member's phone (or "no phone available") and the players. These don't also appear under Confirm Member Reservations; saving them confirms them. Contact them before or at check-in for the guests' names, tap the name to open the booking, add the guests, turn off "{member} Is Bringing Guest(s)" and save. Confirmations go out as usual.
- **Emails:** the member gets a confirmation each time they book, change or cancel; staff will be copied once the club picks an address.
Each site has seasons (for example Fall-Spring and Summer) with weekly open hours, a ball machine count and an optional note shown on the site page. These are part of Seasonal Maintenance: changes wait in the draft until it's applied. A day outside every season shows "Closed for the season".

## Classes
- **Schedule Session** (on a program's `...` menu in admin) books a whole session of a class at once: pick the session and courts, review any conflicts, then **Book the Rest**. Dates it can't book are listed under **Book These by Hand** to copy or print. If that class already has upcoming bookings, delete them first or book by hand.
- **Instructional Leagues 3.0 night (the L-shaped booking).** The 3.0 league starts on Courts 3 and 4 at 7:00pm, and takes Court 5 as well from 8:00pm, the half hour that opens after John's class ends. That makes an L-shaped booking: one booking whose courts change partway through. On the schedule it draws as one shape, and the chip reads "Court 5 joins at 8pm". It is set up the same way in the booking dialog (one night) and in **Schedule Session** (a whole session):
  1. Pick **Class / Program** and choose the Instructional Leagues 3.0 class (in Schedule Session, open the program's `...` menu and choose **Schedule Session**, then pick the session).
  2. Set the start (7:00pm) and the length, or the class time the session already lists.
  3. In **Courts**, pick Courts 3 and 4 for the first row ("At 7:00pm, use Courts 3, 4").
  4. Click **Add a Move** (in Schedule Session, **+ Add Move**). It copies Courts 3 and 4 and starts at the first half hour another court is free, which is 8:00pm. If it picks a different time, change the time in the move row.
  5. In the 8:00pm move row, add Court 5 so it reads "At 8:00pm, use Courts 3, 4, 5". Court 5 must be free from 8:00pm to the end of the class; otherwise it isn't offered.
  6. Check the small schedule: the three courts should join as one shape. Save (or **Book the Rest** in Schedule Session).

  In Schedule Session the first date is checked for Court 5 from 8:00pm only, and the same moves carry into the next session's defaults. Editing a saved booking shows the same rows again.
- **Drop-in classes** (programs with **Record Drop In Names**): tap the people icon on the class to record **Who Showed Up**. You can do this from the class day back 4 days. Under the availability lines on Home and Court Availability, **Today's Drop Ins** lists every drop-in class today with an **Attendance** link that opens the same dialog. Staff who are also members see **Upcoming Drop Ins** there, with **I Am Coming** as well as Attendance on today's classes. Members and the public see **Upcoming Drop Ins** there instead, the next 4 classes within a week. Each attendee owes the class's per-visit price, and guests appear in Guest Payment Needed. When a program has a **Maximum Drop-Ins**, the class on the schedule and the Who Showed Up dialog show **N of M spots filled**. You can still record more than that; Save asks you to confirm first.

## PCT groups
Each site's **PCT Groups** page lists groups with their members and upcoming bookings. Open a group to see the date, time and courts of each upcoming booking, for when someone calls to ask. A group needs a name. Members are optional. Anyone added must have a membership at that site and leave the group before their site membership is removed. Turn on **Display Name in Bookings** to show the group's name to the public; otherwise the public sees "PCT". PCT is paid for the season, so PCT bookings have no players or charges.

## Members
- **Member Directory** in the public staff menu or **Club > Members** holds everyone: members and guests. Search by name, email or phone; filter to Members or Guests; download the list as a spreadsheet. Their **Activity** shows every booking they're on.
- Each person has an Indoor and an Outdoor membership (or Guest), and No Charge per site, so someone can be a member at one site and a guest at the other. Reports use whether they were a member when the booking was made.
- **Merge with Existing** (on a guest's row menu) merges a guest with no membership into an existing member: their bookings and payments move over and the duplicate is removed. Adding a person whose name already exists asks you to confirm.
- The editor shows membership type and No Charge at each site. For a household type, choose the primary in the same membership type. The primary's Household table shows dependents and their last visits.

## Staff Hours
Sign in as yourself to log hours. Use **Employee Records** in your name menu for today, or **Dashboard > Employees** to see, add and fix your own rows for any past day.

- **Teaching Hours** (only for staff set up as a pro; the page isn't found for anyone else): **Classes Taught** lists a day's classes and birthday parties that have started. Tick the ones you taught. If you taught only part of one, click its minutes and type yours. Untick a class to remove it. When two people teach a class, each logs their own time. Anything else goes in **+ Other Teaching** with a note. Don't log private lessons; their bookings count on their own.
- **Desk Hours:** **Start Desk Shift** and **End Desk Shift** use now, on the quarter hour (the start is rounded to the nearest, the end down), or a time you pick. You can end a shift ahead of time: up to 8 hours after it started or one hour from now, whichever is later. If you forgot to end a shift, the next time you open it, it asks when that day ended.
- **Racquets Strung:** **Strung a Racquet** takes the player, racquet, string, tension (30 to 70) and note. Pick two strings for a hybrid.
- Your list leaves out processed rows. Turn on **Include Processed**, or pick a **Period**, then click **Show**.
- Click a row's date to edit it. **Escape** cancels. If something is wrong, every problem is listed at once.
- A green check means accounting has **processed** the row, and you can't change it any more. Ask accounting.

**Accounting** (Accounting and Admin) has a page for each of the three:
- Pick **Staff** (none is everyone) and a **Period** (Monday to Sunday weeks, or your own dates), then click **Show**. The totals cover every page. **Download CSV** gives every row.
- Processed rows are left out unless you turn on **Include Processed**. A row you mark stays in the list until you click **Show** again. **Show** is dimmed when it wouldn't change the list.
- Click a row's check to mark it processed, or again to undo it. **Make All Processed** marks everything the filter shows, except desk shifts nobody ended.
- Each row's **…** menu has Edit, Mark Processed (or Clear Processed) and Delete. To delete a processed row, clear it first. A desk shift nobody ended can't be marked.
- Teaching Hours includes private lessons once they end. Edit one to change the pro's minutes or add a note, then **Save As Processed**. This doesn't change the court time or what the students owe. If the booking itself is wrong, use **Open Booking** in the row's menu. A processed lesson keeps its hours even if the booking changes later. **Clear Processed** goes back to the booking and asks first if you'd lose changes. If the booking was deleted, clearing removes the row.
- On a narrow screen each row becomes a card.

Hours belong to a sign-in email. If someone's email changes in the site's settings, their old rows stay under the old one: they no longer see them, and Accounting lists them separately.

## Reports (Admins)
- **Program Court Assignments:** opens in a new tab from **Dashboard > Reports**. To plan ahead, pick an **As Of** date, or turn on **Next Sessions** to see each program's next session, then click **Show**. The weekly grid shows the next class at each time and level. Weekdays share a row when their hours and courts match. Special days have a divider with their name. A warning marks later changes. Use the chevron beside **Court Exceptions** to expand partial or changed assignments and missing dates for a time that has bookings on other dates. When a time has no bookings at all, the grid shows **No court assigned**. Bookings without a matching weekly class appear in the footer as **No Match in Program's Weekly Hours** with a weekday and date range. Click a court in the grid or a linked exception date to open that day's schedule. An indoor program with upcoming classes and no assignments shows its weekly days, levels and hours with a red **!** badge that reads **Not scheduled yet** on hover.
- **Guest Audit:** who visited as a guest in the last 7 days, 30 days or ever, with visits and guest fees paid, unpaid and waived.
- **Bookings CSV:** every booking for a day, week or month as a spreadsheet, one row per player, with fees, payment and totals.
- **Booking Audit**, **CSV Export to Square** and **CSV Export to QuickBooks** are listed but not built yet.

## Court display
A full-screen board for a desk monitor: today's full schedule, courts across and the day down, with earlier bookings faded and a green line at the current time. Read a booking's time from the hours on the left. Reservations, private lessons and birthday parties show their players' names, so members can find their court; a **+N** means that many more names didn't fit. PCT bookings always show the group's name. Staff alerts never pop up on it. Open it from **Court Display** on the dashboard or the Home page, signed in with Bookings rights, drag it to the monitor and choose Full Screen. It updates itself, and its sign-in renews while it runs.
