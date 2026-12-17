# RTC design direction

The history behind this page (the prototype 2 critique, Direction B, how the direction was chosen and every dated approval) is in [RTC-01-Design-Direction.Decisions.md](../Plans/Implemented/RTC-01-Design-Direction.Decisions.md). This page is the current design: follow it when building or changing a public page.

## Direction: Court Lines, with pieces from Clubhouse
The site is **Court Lines** (`Prototypes/prototype-3-court-lines.html`), with Clubhouse's This Week strip, What's New layout, two-site layout, Indoor/Outdoor tabs and week strip borrowed into it.
- **Type:** Archivo throughout, using its width axis. Headings are expanded (118-125%), body text normal width, schedules and prices semi-condensed (87.5%) with tabular figures.
- **Character:** square corners (except on controls), no shadows, section headings on a heavy "baseline" rule, the court timeline and grid. Optic yellow is the highlight accent (Now rows, the current program, "In 9 days").
- **Hero:** a club photo, not a drawn court.

## Principles
- **Bootstrap does the structure.** Use its grid, navbar, dropdowns, tables, forms, buttons, modals, carousel and tabs freely.
- **The look comes from overrides.**
  - Override Bootstrap's own variables (`--bs-*`, plus component variables like `--bs-btn-*` and `--bs-table-*`) in `rtc.css`.
  - Add `rtc-*` classes only where Bootstrap has nothing similar.
  - The admin side stays close to stock Bootstrap.
- **Brand:** navy body text, Club Blue `#032D91` leading, green `#3BAB23` as the accent. On white, green text uses the darker `#2A7A18` so it stays readable. Indoor is coded blue and Outdoor green.
- **Title case:** every label, title, header, menu item and button capitalizes every word except articles and short joining words ("Court Availability", "Desk Notes (Staff Only)", "Tell the Caller"); sentences stay sentences.
- **Content first:** what's on, when, how much, and how to sign up. Phone numbers are tap-to-call. Dates and prices use tabular figures so columns line up.
- **Avoid:**
  - a card around every section
  - drop shadows and hover lifts
  - gradient blobs, emoji and pill badges everywhere
  - an arrow on every link
  - a cream "artisan" background
  - centered hero text on a stock photo
  - Bebas Neue with Barlow, or an all-green palette that drops Club Blue
- **Accessibility:**
  - Focus is always visible (3px green outline).
  - Reduced-motion settings are respected.
  - Contrast meets WCAG AA.
  - Wide tables scroll inside their own wrapper with the first column fixed. The page itself never scrolls sideways at 375px.
- **No new visual patterns without a reason.** Build from the components below.

## Components (styled once, reused everywhere)
| Component | Built on | Used for |
|---|---|---|
| Announcement banner `.rtc-announce` | custom | Season start, registration, alerts |
| Price list `.rtc-price-list` | custom | Membership dues, court fees, stringing, program prices. A wrapped name's dotted leader starts after its first line's last word, the price staying on that line |
| Hours table `.table.rtc-hours` | Bootstrap table | Indoor and outdoor hours, with the current season marked |
| Timetable `.table.rtc-timetable` | Bootstrap table | Every program schedule (any number of columns) |
| Session timeline `.rtc-session-timeline` | custom | Program sessions across a season |
| Callout `.rtc-callout` | custom | Please Take Note |
| Update item `.rtc-update` | custom | One What's New entry |
| Event row `.rtc-event` | custom | Events and tournaments |
| Pro row `.rtc-pro` | custom | Teaching pros |
| Court grid `.rtc-court-grid` | custom (CSS grid) | Court availability, public and staff |
| Court timeline `.rtc-ctl` | custom | Open times per court on one shared ruler (public Open Times) |
| Availability grid `.rtc-avgrid` | custom (CSS grid) | The booking dialog's Court Availability: courts as columns, half hours as rows |
| Icon button `.rtc-icon-btn` | custom | Delete, edit, print, close: no border until hover, always an `aria-label` and `title`. `--danger` variant is red |
| Action link `.rtc-action` | custom | Small in-place actions (Remove, Keep It, Sign Out): link behaviour, no underline at rest or on hover |
| Links | `rtc.css` base | Bold Club Blue, a lighter navy (`#1d3266`) on hover, never underlined, unless a page says otherwise. Links on navy (utility strip, banner, footer) keep their light colours, also without underlines. A link inside a sentence (staff text, `.rtc-text`) keeps its underline |
| Icon link `.rtc-icon-link` | custom | An icon-only action link, e.g. Directions after an address: Club Blue, lighter navy on hover, no button background, always an `aria-label` and `title` |
| Court Availability dot `.rtc-dot` | custom | A small green dot with a soft glow before every Court Availability link (navbar, Home's hero panels), for recognition; always green, not a live status |
| Menu `…` button and panel (`admin-more-btn`, `admin-menu` in admin) | Bootstrap dropdown, restyled | Every menu that opens from a button; no hamburger or collapse. KAT Command Center's menus and pickers (`KAT.Command.Center/src/Client`, `picker.ts`) are the direction when menus need more. The public site uses the same pattern in its own colours |
| Picker (`data-picker` in admin) | a `<select>` with a Bootstrap dropdown over it | Every admin drop-down list: a button like `form-select` opening an `admin-menu` panel, the chosen option checked, the placeholder never a row |
| Table as cards on phones (`admin-table` in admin) | CSS on a normal table | Below `md`, rows become blocks with the first cell as title and labelled values (`data-label`) two to a line (RTC-05 pattern 14) |
| Buttons, tabs, dropdowns, forms, modal | Bootstrap, restyled | Everything else, including all of admin. Switches sit level with their labels |

**Component sheet:** `/admin/components`, for Content staff, in the public layout, linked from the admin header's user menu. Each public component is a shared partial in `Pages/Shared/Public/` taking its view record, used by its page and by the sheet alike; the sheet feeds them made-up rows through the pages' own builders (or made-up view records where a builder queries), covering every state, with the real Home photos and sites. **A new public component gets its partial and a sheet entry in the same change.** CSS-only pieces (buttons, tags, links, icon buttons) are written as markup on the sheet. Prototype components not built yet are listed at its foot.

**Staff edit link:** a public page that shows one admin-edited row sets `PublicLayout.EditViewData`, and the footer adds **Edit {name}** after Staff Dashboard for a sign-in that edits content, opening that row's admin page. Home offers **Edit Home Page**.

## Navbar
- The logo has the name beside it on two lines, "Rochester Tennis" in Club Blue and "Connection" in green.
- Below 1200px the menu folds into one three-dot button (navy dots; white dots on a navy circle on hover and while open), so the name and links never crowd.
- The links' words sit just above the green active accent and the bar's rule, like the admin sub-nav. Dropdowns have a plain 1px border.
- **Menus:** **Facilities**: Indoor Site, Outdoor Site, Pro Shop, a divider, Parties & Birthdays. **Programs**: the section header "Indoor Programs" (or Outdoor, the current season site), that site's programs under navy group rows **Juniors** then **Adults & Seniors**, then **Private Lessons**, then an **Outdoor Programs** (or Indoor) item whose flyout lists the other site's programs. In the folded menu the flyout opens in place, indented.
- **Current page in a menu:** the item for the page you're on is led by the glowing dot, set in its left padding so the name stays lined up; each menu holding it gets the same dot, fainter (in the folded menu and on the other site's flyout item). In the full bar (from 1200px) Facilities or Programs gets a fainter green accent under it instead.
- **Current season** decides which site the Programs menu, Find a Program and the home hero show first. Auto: a site becomes current 14 days before its Registration Opens date and stays current until the other site's turn; a site with no date is skipped, and with neither it's Indoor. Staff can force Indoor or Outdoor on the dashboard (RTC-03). A visitor's own toggle is on hold (RTC-11).
- **Footer:** "Staff Dashboard" and "Staff Sign In".

## Home
In this order:
1. **Hero (Photo).** Headline "…where tennis and fun connect."
   - **Left:** eyebrow, headline, lede, then **See Court Availability** and **Find a Program** buttons.
   - **Background:** a club photo faded well back, picked at random on each visit from the current season site's Hero Photos.
   - **Right:** a white panel per site, the current season site first. Each panel has:
     - a site tag (Indoor blue, Outdoor green, grey with "· closed" when closed) and the tap-to-call phone on the same line, with a **Directions** action link right-aligned under the phone on the status's row
     - today's status: "Open today 8:00am-10:00pm", "Closed today · reopens tomorrow 9:00am" ("Monday 9:00am" within the week, "May 16" further out), "Closed for the season · reopens May 16", or "Closed for the season" alone with no next season
     - for an open site, **availability lines** in two columns, **60-min** and **90-min reservations**: the next three half-hour start times with at least one reservation free and how many ("**2** available 4pm-5pm"), full ones skipped; a column with none left reads "**0** available until close", faded; with nothing left in either column, one line "No reservations left today". On phones "available" is dropped. The counts are the Courts page's capacity counts (RTC-04) and ignore the remembered play length
     - a **See Court Availability** action link led by the dot, when the site has open hours in the next 14 days; otherwise muted "Courts available on May 2"
     - a detail line: the address's first line, then the running junior session ("Junior Session 2 runs Nov 2 - Jan 23"), else the next season's dates out of season, else the next junior session ("Junior Session 3 starts Jan 25")
   - Nobody edits the hero: it all comes from site hours, sessions and bookings.
   - **Stacked (below 992px):** label and headline, then the site panels, then the lede and Find a Program (the See Court Availability button hidden, since each panel has the link); 1.25rem above the label, 1rem between headline and panels. Below 576px the headline is 1.6rem.
2. **Banner strip** (What's New items marked Show As Banner) and the **schedule alert** (every site exception from 7 days before its first day). The rain banner shows when outdoor classes are moved inside (RTC-04). Banner lines keep the flag in its own column, the title wrapping with a hanging indent.
3. **This Week at RTC,** built automatically: the current season site's Monday to Sunday, today marked. A day lists its closures and special or extra hours, then events (the site's and club-wide, with Who and times, "Adults · 6:00-9:00pm"), then one line per program (its Medium Name, else Name): "Session 2 begins" on a session's first date, and its class times that day in start-time order. Every level's times merge per program per day, and touching or overlapping times join ("4-6pm"; a gap shows "4-5 · 6-7pm"). A special day is its own line, named by its Court Display, else its label. Class times show only inside a running session (skips left out) on a day the site is open; a schedule with no sessions runs whenever the site is in season. An empty day shows only its date; a week with nothing hides the section. A time range never breaks at its dash. The **Today** and **Tomorrow** event cards sit above its heading, inside the same band, with no See Details button (the title is the link); **We Had a Blast!** stays below the week (Terry, 2026-12-13).
4. **What's New:** a Featured lead story with an optional big figure ("$99 per month"), plus stacked columns, only as many columns as it has stacks. The column rules and the rules between stacked cards are 1px navy and don't touch (`css/whats-new.css`, Terry, 2026-12-17).
5. **Find a Program:** columns Juniors, Adults, and Seniors & More (Senior programs, then Private Lessons and Birthday Parties from their built-in groups, the lowest item price "and up"). Each group's programs in `Sort` order, showing the Medium Name (else Name), the members' price and unit.
6. **At the Club:** an album like Events': the first photo of the Home Page list large, up to four beside it, "+N" on the last, each opening the photo viewer (`Public/_ClubAlbum`). The site and Pro Shop pages keep the carousel.
7. **Two Sites, One Club:** each site with its own photo. The site's name is its heading, with a **View Details** action link on its line; the facts table (Where with a Directions icon link, Hours, Court Time, Guest Fee, Phone) holds the only other links, with no Court Availability link. The tag reads "Indoor · Sep 1 - May 31" (the season covering today, else the next).

## Programs
One page per program per site; no Indoor/Outdoor switch (people follow the season, not the other site's schedule). The inner page header sits close under the navbar's rule. Crumbs "Home / Indoor Programs / Juniors" with only Home linked; the site tag above the name; tab title "Indoor Junior Development". In this order:
1. **Key facts** in two columns.
   - **Left:** Cost, Registration, Membership and Register by Phone in a 2×2 grid. Cost is `ProgramCost`'s line. Registration reads "Opens August 10" before the site's Registration Opens, "Open Now" while open ("Open Until August 16" with a close date), "Closed August 16" after it, and "Closed for the Season" a month after that. Membership always shows (Required or Not Required).
   - **Right:** **Also for Juniors**, or **Also for Adults & Seniors** for both adult groups: the group's other programs as links (Medium Name) with members' prices on a dotted leader, "/ $28 public" in small type when the public pays more. The page's own program keeps its place, unlinked, highlighted in optic yellow, the highlight reaching past the list so its text doesn't shift. On phones it drops below the grid.
2. **Schedule tiles** when a program has several schedules: "3 Schedules · Pick One to See Its Sessions and Times", a tile per schedule (name, class days, earliest start to latest end), the chosen one green. Choosing one switches sessions, timetable and schedule note in place; text, key facts and levels are shared. The first schedule opens and isn't kept in the URL. A heavy rule under the tiles (or the key facts) is the only divider before Sessions. Below 576px the tiles stack one per row.
3. **Sessions:** a timeline (ruler with month ticks, thin bars, a today marker) and a session table. The heading shows the span; a session is Now (blue, optic row) from its first to last date; skips of five days or more are gaps; names shorten to "S1"… past four sessions; Dates list each range with "Skips …" muted under them; the Note column shows only when a session has notes. A schedule with no sessions (the drop-ins) has no Sessions section; its Weekly Class Times say "Weekly while the Indoor Site is open, Sep 1 - May 31" from the season covering today, else the next.
4. **Levels** with the weekly class times directly under them, so the columns line up (column headings use each level's Medium Name; one level reads "Time"). A level keeps its number on every schedule; the ladder is left off for one level with no description; today's row is marked only when the schedule holds class today; empty cells are blank. Below 576px levels run one per row. **Special days** come after the weekly rows under a heavier rule: a full-width green chip, centred, "**{name}** (see notes below for details)", then a normal row with its day and times; staff add a Take Note line for it.
5. **Please Take Note** (green callout, full width): the program's Take Note list then the schedule's, as one list. It doesn't repeat cost, registration, membership or the phone.

## Court availability
Detail in RTC-04; these are the look rules.
- Indoor/Outdoor tabs, then the **Open Times / Full Schedule** switch, then the 7-day week strip with ‹ › to move a week. Only ‹ › have heavy borders; the strip has a light 1px outline. The date shares a row with the Full Schedule legend; the heavy rule above the schedule is the only divider. No Find a Court panel and no "Open" legend item.
- The public sees today plus 7 days; staff see any date. **Open Times** (a timeline per court) is what everyone sees first, staff included; the full schedule grid is one tap away.
- Open time is light grey with navy times; booked time dark grey with a fine hatch, in Open Times and the booking dialog's Court Availability, for staff too.
- **Staff quick-book** sits beside the week strip (60-Min and 90-Min columns, Book Other Time), and a **Booking Saved** dialog tells staff what to read back to the caller.

## Site pages
**Fact Sheet** style for `/indoor` and `/outdoor`: the inner page header with crumbs "Home / Facilities / {Site}", the site tag with the season's dates, the name, then today's status ("Open today" in optic yellow with See Court Availability; closed for the season points to the other site when it's open). Key facts: Court Time, Book a Court, Membership ("From $26/month") and Registration, each with a short line under the value, beside the site's Summary, address and Directions. Then stacked sections: Hours (a block per season, the season covering today marked Now, beside Reserve a Court; the season's Note under it), Court Time & Fees, Membership (dues, notes, Indoor's member benefits), the site's programs with More at {Site}, and the site's photos (carousel).

## Service pages
**Fact Sheet** style for `/pro-shop`, `/lessons` and `/parties`, with Price Board's In the Shop photos and pro portraits.
- **Pro Shop:** key facts (Stringing Only, Same Day Stringing, Call the Pro Shop, Demo Racquets) beside About the Pro Shop; each shop group as a section, a long list in two or three columns, its Text as a note under the items; In the Shop with a photo over each column; At the Pro Shop's carousel from the Shop photo list, hidden with none.
- **Private Lessons:** the group's Text as the lede, the four prices as a 2×2 key-facts grid (the list's first half down the left), Book a Lesson beside them; the teaching pros as portraits, each name linking to the pro's page, a role or "Since {year}" under it.
- **Parties & Birthdays:** key facts (birthdays, site rental, both sites' phones) beside the birthday prices, then each group's Text, items and photos.

## Our Pros
- **List (`/pros`), Fact Sheet:** a ruled row per pro: portrait, name, and Teaching Experience beside them from 992px.
- **A pro's page (`/pros/{slug}`), Player Card:** the navy band with the portrait in its court-line frame, big name and facts; On This Page beside the Bio's `#` sections; sayings on a navy board. No Book a Lesson button. Instead of Previous / Next, every pro as portraits like Private Lessons, the one shown marked by a green strip above the photo and never hidden.

## Events
Fun and photo focused, in the Court Lines theme (`Prototypes/events-pages.html`, "B, Picked"). Headings, the lede and the empty Coming Up line name no season or site; each tile carries its site tag, and the drawn court is coded by site (green Outdoor, blue Indoor; green with no site). Lede: "Tournaments, parties and club events at both sites. Sign up with the entry form or at the front desk; everyone is welcome to come and watch."
- **Coming Up** first: photo tiles listing dates, not events, each opening the event's page. A tile puts the site tag in the photo's upper right on a white box, a date still to come on a tennis ball hanging a quarter off the photo's upper left (only to the gutter on phones), "In N days" (optic yellow, within 30 days; "Tomorrow", "On now") on the Who line anchored right, the time in bold navy under the title until the date passes, then the event's text in full.
- **Earlier This Year** and **Last Year**, as a **Side List** (`Public/_EventList`, `Scripts/rtc/event-list.ts`): dates by title and date on the left (two columns above the album on phones), the shown one marked by a glowing navy dot, that date's album on the right. A date with no photos and no Closing Summary is dimmed, can't be picked and says "No photos or summary to display" on hover; the first date with something to show opens. Earlier This Year lists every past date this year; Last Year only those with photos or a Closing Summary. Years are calendar years by the first day.
- **Albums:** the featured photo (random from that date's gallery on each visit) or the drawn court, then always four small cells, a gray cell with a camera where a photo is missing, "+N" on the fifth, every photo opening the viewer, then the Closing Summary. The album's title links to that year's page.
- **Closing Summary:** once a date has passed it shows on its tile (three lines), in its album (in full, with a small "How It Turned Out…" label), on the event page in place of the text, and on its earlier-year page, under **How It Turned Out…** in a mist section, 1.2rem navy, since people read it for their names. Before then the event's text sits in a mist section with no heading. Text and summary are 1.25rem navy on mist with a green square over a blue one, the text hanging beside them; More Events is white straight after.
- **Event page (`/events/{slug}`):** a navy band. The date flag sits at the upper right of the details between the white court lines (above them on phones). From 992px the title's top meets the photo's top and the details' bottom rule meets its bottom; details too tall run past the photo. Where shows the site and its address's first line. Enter By becomes "Entries closed {date}" after the deadline. **This Year's Photos** (Event Photos when the date isn't this year's) and **Previous Years** show only when they have something. The Thumbnail is never added to the photos: it shows there only when it is also in the date's gallery.
- **Previous Years** is What's New's grid: heading between two heavy rules; column rules run unbroken from the lower heavy rule to the last row in every column, row rules inside each column; three across from 992px; each box a random photo of that year small on the left, the dates as its title, the Closing Summary cut to four lines, every box the same height, the whole box a link.
- **An earlier year's page (`/events/{slug}/{year}`):** the band holds the date flag, title, Who, Where (no cost, deadline or entry form), **View This Year's Event** when the event has a date this year, and a random photo of that year. No event text: the Closing Summary, then **Event Photos**, then Previous Years with the year shown dimmed under "Showing".
- **Photo viewer:** a thumbnail strip across its bottom, one row that scrolls sideways, the shown photo outlined in optic yellow.
- **Event times:** written like class times ("7:00-9:00pm", "7:00pm" with no end); a third line in the band's date flag (earlier-year pages too), a line under a tile's title until the date has passed ("Friday, 7:00-9:00pm"; "Thursday to Saturday, ..." for several days), under the date in an event's What's New card, and after Who in This Week. 15-minute steps. Not shown on a past tile, the side lists, Previous Years, the admin lists or a Flyer's card. "On now" stays by date, so a 7pm event reads "On now" all that day.

### Event themes
Staff pick a preset Theme on the event; colours and decoration live in code (`EventThemeArt` in `Pages/Events/Services`, CSS in `rtc.css` under Events), so a theme carries to every year. Prototype: `Prototypes/event-themes.html`.
- A theme reaches the event band (`Public/_EventBand`), the Coming Up tile's date (scoop, burst disc, orange swatch, pink balloon), the rule over What's New's date, and the two marker squares on the event's text. Coming Up and More Events tiles and the shown album's heading get the theme's rule over the title and a small icon before it. The tile's photo, title and text, and the Earlier This Year and Last Year lists, stay plain. A themed date flag keeps its colours on earlier-year pages and past tiles.
- **Ice Cream:** cream band, teal drips across the top, raspberry title and date flag, teal court lines, a cone leaning on the photo.
- **Fourth of July:** navy band, red and blue brush strokes behind a white uppercase title at 75% width, firework bursts, red date flag.
- **Halloween:** off-white band, dark text and court lines; the title's first word orange in Rubik Wet Paint with a dark outline, the rest black Knewave brush (a one-word title all orange); bats in the white space above the photo, never on it; a black web from outside the photo's upper-left corner; the date flag an orange brush swatch; from 992px a jack-o'-lantern on the details' top court line above the date. Its fonts load only on a Halloween event's page.
- **Ladies Night Out** (class `ladies`): forest green band, a lime felt vine garland with flowers along the top, warm fairy lights (twinkling only when motion is allowed), pastel balloons over the photo's upper right, two clinking glasses beside a blush-pink "For" oval, warm yellow title, hot pink date flag.
- Fourth of July, Halloween and Ladies Night Out titles are uppercase in CSS; the stored title stays title case. Accepted: Halloween's orange relies on its outline for contrast, a long first word breaks mid-word on a phone.

## Error pages
**Line Call** style (`Prototypes/error-pages.html?style=a`): a navy band like the home hero, with a court drawn from above.
- **404:** "Out. That page landed long.", with the ball mark past the baseline. Every missing path reads "Links to our old site didn't make the move when it was rebuilt, but everything on it is still here." **Were You Looking For…** offers up to three links guessed from the missing path's words (programs, sites, pages), hidden when nothing matches.
- **403:** "Not your side of the net.", your roles' side of the court open and the page's side shaded. In the public layout with Staff Dashboard in the footer; only signed-in staff see it. It names the role the page needs (Content for `/admin`, Bookings for booking pages, Admin for admin-only pages) and the roles the sign-in has.
- **App_Offline.htm:** "Rain delay." (`Prototypes/app-offline-a.htm`), the rain cover pulled across a court. A plain meta refresh every 15 seconds, no script; Archivo from Google Fonts with a system fallback; both phone numbers typed into the file.
- **Titles:** "Page Not Found (404)", "No Access (403)", "Back in a Minute (503)", and a plain "Error 404, page not found." line on each page.
- The 404 and 403 pages show only to a browser opening a page; a script's fetch or a missing image, script or stylesheet gets the bare status.
