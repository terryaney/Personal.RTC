# RTC design direction

## What was wrong with prototype 2
It looked like a template because every section was built the same way:
- the same white card with a soft shadow, rounded corners and a hover lift
- gradient hero washes and a decorative blob
- emoji in headings, pill badges, and an arrow on every link
- Bebas Neue paired with Barlow, the stock sports-site font pairing
- an all-green palette, which drops the logo's Club Blue

It also spread effort across five pages at once. As a result no single screen got enough attention to stand out.

## Principles for both directions
- **Bootstrap does the structure.** Use its grid, navbar, dropdowns, tables, forms, buttons, modals, carousel and tabs freely.
- **The look comes from overrides.**
  - Override Bootstrap's own variables (`--bs-*`, plus component variables like `--bs-btn-*` and `--bs-table-*`) in one stylesheet, which becomes `rtc.css` in the real app.
  - Add `rtc-*` classes only where Bootstrap has nothing similar.
  - The admin side stays close to stock Bootstrap.
- **Brand:** navy body text, Club Blue `#032D91` leading, green `#3BAB23` as the accent. On white, green text uses the darker `#2A7A18` so it stays readable. Indoor is coded blue and outdoor green.
- **Title case:** every label, title, header and button capitalizes every word except articles and short joining words ("Court Availability", "Desk Notes (Staff Only)", "Tell the Caller"); sentences stay sentences (Terry, 2026-11-25).
- **Content first:** what's on, when, how much, and how to sign up. Phone numbers are tap-to-call. Dates and prices use tabular figures so columns line up.
- **Avoid:**
  - a card around every section
  - drop shadows and hover lifts
  - gradient blobs, emoji and pill badges everywhere
  - an arrow on every link
  - a cream "artisan" background
  - centered hero text on a stock photo
- **Accessibility:**
  - Focus is always visible (3px green outline).
  - Reduced-motion settings are respected.
  - Contrast meets WCAG AA.
  - Wide tables scroll inside their own wrapper with the first column fixed. The page itself never scrolls sideways at 375px.

## Direction A: Court Lines (`prototype-3-court-lines.html`)
- **Type:** Archivo throughout, using its width axis. Headings are expanded (118–125%), body text is normal width, and schedules and prices are semi-condensed (87.5%) with tabular figures.
- **Signature element:** first drawn as a top-down hard court hero. The club chose the Photo hero instead (2026-11-05), so A's character now comes from the type, square corners, baseline rules and the court timeline and grid. The optic yellow stays as the headline accent.
- **Shapes:** square corners except on controls, and no shadows. Section headings sit on a heavy "baseline" rule.
- **Page treatment:**
  - **Home** (superseded by the decision below): A program index uses a price list with dotted leaders, What's New is an editorial list, and a photo carousel has captions and a counter.
  - **Schedule:** a level ladder lines up with the timetable columns. Today's row is highlighted and the day column stays put. A timeline shows each session in proportion, with breaks, and marks today.
  - **Courts:** a grid of courts by half-hour with an Indoor/Outdoor switch. There's a staff booking dialog with a live "the public will see" preview and conflict checking.

## Direction B: Clubhouse (`prototype-4-clubhouse.html`)
- **Type:** a serif display face (e.g. Fraunces) paired with a plain sans (e.g. Public Sans), on a white page.
- **Signature element:** a full-bleed mosaic of club photos, with a "This week at RTC" strip. It leans on the photos staff upload, which suits the goal of fresher pictures.
- **Feel:** a softer rhythm and an editorial layout, with large pro portraits. Still blue-led.
- **Screens:** the same four as A, so the two can be compared directly.

## Components (styled once, reused everywhere)
| Component | Built on | Used for |
|---|---|---|
| Announcement banner `.rtc-announce` | custom | Season start, registration, alerts |
| Price list `.rtc-price-list` | custom | Membership dues, court fees, stringing, program prices |
| Hours table `.table.rtc-hours` | Bootstrap table | Indoor and outdoor hours, with the current season marked |
| Timetable `.table.rtc-timetable` | Bootstrap table | Every program schedule (any number of columns) |
| Session timeline `.rtc-session-timeline` | custom | Program sessions across a season |
| Callout `.rtc-callout` | custom | The "Please take note" notes, with a call-to-register button |
| Update item `.rtc-update` | custom | One What's New entry |
| Event row `.rtc-event` | custom | Events and tournaments |
| Pro row `.rtc-pro` | custom | Teaching pros |
| Court grid `.rtc-court-grid` | custom (CSS grid) | Court availability, public and staff |
| Court timeline `.rtc-ctl` | custom | Open times per court on one shared ruler (public Open times) |
| Availability grid `.rtc-avgrid` | custom (CSS grid) | The booking dialog's Court availability: courts as columns, half-hours as rows, open or not |
| Icon button `.rtc-icon-btn` | custom | Delete, edit, print, close: no border until hover, always an `aria-label` and `title`. `--danger` variant is red |
| Action link `.rtc-action` | custom | Small in-place actions (Remove, Keep it, Sign out): link behaviour, no underline at rest or on hover |
| Links (Terry, 2026-11-25) | `rtc.css` base | Every link on the public site looks like admin's text links: bold, Club Blue, a lighter navy (`#1d3266`) on hover, never underlined, unless a page notes otherwise. Links on navy (utility strip, banner, footer) keep their light colours, also without underlines. A link inside a sentence or paragraph (staff text: What's New text, a site's Summary) keeps its underline, as admin's text previews do (`.rtc-text`) |
| Icon link | custom | An icon-only action link (`.rtc-icon-link`), e.g. Directions after an address: Club Blue, lighter navy on hover, no button background, always an `aria-label` and `title` |
| Court Availability dot (Terry, 2026-11-25) | custom | `.rtc-dot`: a small green dot with a soft glow (admin's glow dots) before every Court Availability link (navbar, Home's hero panels), for recognition; always green, not a live status |
| Menu `…` button and panel (`admin-more-btn`, `admin-menu` in admin) | Bootstrap dropdown, restyled | Every menu that opens from a button: no navbar hamburger or collapse (2026-11-18). Modelled on KAT Command Center's menus; its section headers, sub-menus, filter inputs and pickers (`KAT.Command.Center/src/Client`, `picker.ts`) are the direction when menus or pickers need more. The public site gets its own colours from the same pattern |
| Picker (`data-picker` in admin) | a `<select>` with a Bootstrap dropdown over it | Every admin drop-down list: a button like `form-select` opening an `admin-menu` panel, the chosen option checked, the placeholder never a row (2026-11-18, modelled on KCC's `picker.ts`) |
| Table as cards on phones (`admin-table` in admin) | CSS on a normal table | Below `md`, rows become blocks with the first cell as title and labelled values (`data-label`) two to a line (2026-11-18, RTC-05 pattern 14) |
| Buttons, tabs, dropdowns, forms, modal | Bootstrap, restyled | Everything else, including all of admin |

**Component sheet (Terry, 2026-11-25):** `/admin/components`, for Content staff, in the public layout, linked from the admin header's user menu. Each public component is a shared partial in `Pages/Shared/Public/` taking its view record, used by its page and by the sheet alike; the sheet feeds them made-up rows through the pages' own builders (or made-up view records where a builder queries), covering every state, with the real Home photos and sites. A new public component gets its partial and a sheet entry in the same change. CSS-only pieces (buttons, tags, links, icon buttons) are written as markup on the sheet. Prototype components not built yet are listed at its foot.

## Decision (2026-11-04): Direction A, with pieces from B
All of this is now built into `prototype-3-court-lines.html`, redrawn in A's style (Archivo, square corners, no shadows).
- **Home**, in this order:
  1. The hero, **option 1 · Photo** (chosen by the club, 2026-11-05). Its headline is "…where tennis and fun connect."
     - **Left:** eyebrow, headline, lede, then **See court availability** and **Find a program** buttons.
     - **Background:** a club photo faded well back behind the headline. The photo changes with the season (an outdoor shot in summer, an indoor one otherwise), and can be picked at random from a pool of photos for that season (schema in RTC-06).
     - **Right:** a white panel per site. The site in season is listed first (Outdoor in summer, Indoor otherwise). Each panel has:
       - a site tag (Indoor blue, Outdoor green, grey with "· closed" when closed) and the tap-to-call phone number on the same line, with a **Directions** action link right-aligned under the phone, on the status's row so it adds no height (Terry, 2026-11-25)
       - today's status, e.g. "Open today 8:00am–10:00pm" or "Closed for the season · reopens May 16". Closed today reads "Closed today · reopens tomorrow 9:00am" ("Monday 9:00am" within the week, "May 16" further out), and "Closed for the season" alone when no next season exists (approved 2026-11-25)
       - for an open site, **availability lines** in two columns, **60-min reservations** and **90-min reservations**. Each lists the next three half-hour start times with how many reservations of that length could still be booked, e.g. "**2** available 4pm–5pm". Only start times with at least one reservation free are listed, full ones skipped; a column with none left reads "**0** available until close", faded (Terry, 2026-11-24, the same rule as the courts page's quick-book; replacing faded zero rows). On phones the word "available" is dropped so each line fits ("**2** 4pm–5pm"). These lines don't use the remembered play length. Each count is the same capacity count as the Courts page (RTC-04).
       - a **See Court Availability** action link (`.rtc-action`, no underline, led by the Court Availability dot) that opens that site's courts page, shown when the site has open hours in the next 14 days. Otherwise muted text reads "Courts available on May 2" (RTC-04)
       - a detail line: the address's first line, then the running junior session ("Junior Session 2 runs Nov 2 – Jan 23", its first to last date), else the next season's dates when out of season, else the next junior session ("Junior Session 3 starts Jan 25") (approved 2026-11-25)
     - All the hero text (status, availability, detail) comes from the site hours and sessions data (RTC-04), so nobody edits the hero by hand. The photo is picked at random from the current season site's Hero Photos on each visit (approved 2026-11-25).
     - The prototype keeps an Indoor season / Summer toggle under the hero (`?season=summer`) to show both states. Options 2–5 were dropped and are in git history.
     - **Rain banner:** when outdoor classes are moved inside, an alert banner sits above the hero (RTC-04).
  2. B's "This week at RTC" strip, built automatically (approved 2026-11-25): the current season site's Monday to Sunday, today marked. A day lists its closures and special or extra hours, then events (the site's and club-wide, with Who), then one line per program: "Session 2 begins" on a session's first date, and its class times that day (every level's times merged), in start-time order. Class times show only inside a running session (skips left out) on a day the site is open; a schedule with no sessions runs whenever the site is in season. An empty day shows only its date; a week with nothing hides the section.
  3. B's What's New: a **Featured** lead story with an optional big figure (e.g. "$99 per month"), plus two stacked columns.
  4. Find a program (approved 2026-11-25): columns Juniors, Adults, and Seniors & More (Senior programs, then Private Lessons and Birthday Parties from their built-in groups, the lowest item price "and up"). Each group's programs in their `Sort` order, showing the Short Name when set, the members' price and its unit.
  5. Club photos: a carousel with previous/next buttons on the photo's left and right edges, and a thumbnail strip.
  6. B's two-site layout, each with its own photo, replacing the "net" split; below the club photos, which get the focus as staff keep them fresh (Terry, 2026-11-25). Each site's name is its heading (plain text), followed on its line by a **View Details** action link to its site page; the facts table (Where with a Directions icon link after the address, Hours, Court Time, Guest Fee, Phone) is the only other place for links, so there's no row of links under it and no Court Availability link (the hero has it). The tag reads "Indoor · Sep 1 – May 31" (the season covering today, else the next).
  - **Polish pass (Terry, 2026-11-25):** stacked (below 992px) the hero shows the label and headline, then the site panels, then the lede and Find a Program, with the See Court Availability button hidden since each panel has the link, 1.25rem above the label and 1rem between the headline and the panels; below 576px the headline is 30% smaller (1.6rem). An open panel with no start time left in either column shows one line, "No reservations left today". Banner lines keep the flag in its own column, so the title starts beside it and wraps with a hanging indent. This Week never breaks a time range at its dash. What's New uses only as many columns as it has stacks (two items and no lead: two columns). A price list's dotted leader starts after the last word on a wrapped name's first line, the price staying on that line. At the Club's photos are 5:2 from 992px (were 2:1), so the carousel no longer fills the screen.
- **Programs** (approved as built, 2026-11-25; RTC-05 pattern 32). The inner page header sits close under the navbar's rule (Terry, 2026-11-25). In this order:
  1. A's key-facts strip in two columns. A heavy rule under it is the only divider before Sessions.
     - **Left:** Cost, Registration, Membership and Register by phone in a 2×2 grid of label and value. Each comes from its own data field. **Registration (Terry, 2026-11-25)** reads "Opens August 10" before the site's Registration Opens date, "Open Now" while open ("Open Until August 16" when the site has a close date), and "Closed August 16" after it.
     - **Right:** **Also for juniors** (the same label style), listing the group's other programs as links with prices on a dotted leader, so the other schedules are seen first. On phones it drops below the grid. Adult and Senior programs list **Also for Adults & Seniors**, both groups' other programs, as the Programs menu groups them (Terry, 2026-11-25). Each price is the members', followed by "/ $28 public" in small type when the public pays more (Terry, 2026-11-25). The list keeps the page's own program in its place, unlinked, highlighted in optic yellow like the sessions table's Now row, the highlight reaching past the list so its text doesn't shift (Terry, 2026-11-25). Membership always shows (Required or Not Required).
  2. Sessions: B's timeline (a ruler, thin bars and a today marker) and a session table. A schedule with no sessions (the drop-ins) has no Sessions section; its Weekly Class Times show "Weekly while the Indoor Site is open, Sep 1 – May 31" above the timetable, from the site's season covering today, else its next (Terry, 2026-11-25).
  3. Levels, with the weekly class times directly under them, so the columns line up. **Special days (Terry, 2026-11-25):** an extra class with its own price (Saturday Afternoon Live) comes after the weekly rows, under a heavier rule: a full-width green chip on its own row, centred, reading "**{name}** (see notes below for details)", then a normal row with its day and times; staff add a Take Note line for it.
  - **Details approved as built (Claude's, 2026-11-25):** crumbs "Home / Indoor Programs / Juniors" with only Home linked; the site tag above the name; tab title "Indoor Junior Development"; Cost is `ProgramCost`'s line; the Also list uses Short Names; the first schedule opens and isn't kept in the URL; Sessions' heading shows the span, the timeline runs first session to last with month ticks, a session is Now (blue, optic row) from its first to last date, skips of five days or more are gaps, names shorten to "S1"… past four sessions, Dates list each range with "Skips …" muted under them, the Note column only when a session has notes; a level keeps its program number on every schedule; the ladder is left off for one level with no description; today's row is marked only when the schedule holds class today; empty timetable cells are blank; the program's Take Note List then the schedule's, as one list.
  4. **Please take note** (green callout, full width): only the program's own notes. It doesn't repeat cost, registration, membership or the phone (no Call to Register button; Terry, 2026-11-25).
  - **Polish pass (Terry, 2026-11-25):** Registration reads "Closed for the Season" once a month has passed since the site's Registration Closes date ("Closed August 16" until then). Below 576px the schedule tiles stack one per row with the name, days and times on one line, and the levels run one per row.
- **Staff edit link (Terry, 2026-11-25):** a public page that shows one admin-edited row sets `PublicLayout.EditViewData`, and the footer adds **Edit {name}** after Staff Dashboard for a sign-in that edits content, opening that row's admin page (the program page opens its program editor).
- **Court availability:**
  - B's Indoor/Outdoor tabs, and B's 7-day strip with ‹ › to move a week at a time. Only the ‹ › buttons have heavy borders; the strip itself has a light 1px outline. The public can see today plus 7 days; staff can see any date.
  - The "Open" legend item is gone.
  - Built for phones (see RTC-04):
    - No **Find a court** panel (layout B, chosen 2026-11-05). The date controls lead straight to the Open times / Full schedule switch.
    - An **Open times** timeline per court (chosen 2026-11-05 over the time chips), which everyone sees first on any screen, staff included (Terry, 2026-11-24). The full schedule grid stays one tap away.
  - **v2, approved 2026-11-25** (`Prototypes/prototype-3-court-lines-v2.html`; RTC-04 has the detail):
    - **Open and booked:** open time is light grey with navy times, booked time dark grey with a fine hatch, in Open Times and the booking dialog's Court Availability, for staff too (replacing green open time).
    - **Layout:** the Open Times / Full Schedule switch sits under the site tabs, then the week strip; the date shares a row with the Full Schedule legend; the heavy rule above the schedule is the only divider.
    - **Staff quick-book** beside the week strip (60-Min and 90-Min columns, Book Other Time, renamed 2026-11-28), and a **Booking Saved** dialog that tells staff what to read back to the caller.
- **Components:** switches sit level with their labels (B's alignment).
- **Navbar:** the logo has the name beside it on two lines, "Rochester Tennis" in Club Blue and "Connection" in green. The menu folds into one menu button below 1200px so the name and links never crowd each other: the three-dot button (navy dots, white dots on a navy circle on hover and while open; Terry, 2026-11-24, replacing the hamburger icon). The links' words sit just above the green active accent and the bar's rule, like the admin sub-nav, and dropdowns have a plain 1px border with no heavier bottom edge (Terry, 2026-11-24).
  - **Current page in a menu (Terry, 2026-11-25):** a Facilities or Programs menu item for the page you're on is led by the glowing dot, set in the item's left padding so its name stays lined up; each menu holding it gets the same dot, fainter, in the folded menu and on the other site's Programs flyout item; in the full bar (from 1200px) Facilities or Programs gets a fainter green accent under it instead of a dot.
  - **Menu (Terry, 2026-11-21):** **Facilities & Membership** becomes **Facilities**: Indoor Site, Outdoor Site, **Pro Shop** (was Pro Shop & Stringing), a divider, **Parties & Birthdays** (divider: Terry, 2026-11-24). **Programs** opens with the section header "Indoor Programs" (or Outdoor; Terry, 2026-11-24, replacing "Current Season: Indoor"), lists that site's programs under navy group rows **Juniors**, then **Adults & Seniors** (Terry, 2026-11-24), then **Private Lessons**, then an **Outdoor Programs** (or **Indoor Programs**) item whose flyout lists the other site's programs (Terry, 2026-11-22, replacing "an expandable section"). Inside the folded menu (below 1200px) there's no room to fly out, so the item opens its list in place, indented under it (Claude; approved by Terry 2026-11-22). Every menu label capitalizes every word except articles.
  - **No site switch on a program page (Terry, 2026-11-21):** people follow the season (outdoor in summer, indoor in winter), not the other site's schedule, so each site's program is its own page. This replaces the approved Programs screen's Indoor/Outdoor switch.
  - **Schedules on a program page (Terry, 2026-11-21):** a program with several schedules (Outdoor Junior Development: Daytime, Evening, Saturday) shows them as a small sub-navigation above Sessions that switches the sessions, timetable and schedule note in place, so parents can compare them without leaving the page. The text, key facts and levels are shared. **Schedule tiles (Terry, 2026-11-25, replacing the small sub-navigation, which went unnoticed):** under the key-facts grid, "3 Schedules · Pick One to See Its Sessions and Times" and a tile per schedule (name, its class days, earliest start to latest end), the chosen one green; the heavy rule moves under the tiles. Schedules with identical sessions just show the same Sessions on each tile.
  - **Current season (Terry, 2026-11-21):** decides which site the Programs menu, Find a Program and the home hero show first. **Auto:** a site becomes current 14 days before its Registration Opens date (so people can look before registration opens) and stays current until the other site's turn; a site with no date is skipped, and with neither it's Indoor. Staff can force **Indoor** or **Outdoor** (RTC-03). A visitor's own toggle to the other site is on hold (Terry, 2026-11-25; RTC-11).

## Home: At the Club (Terry, 2026-11-27)
An album like Events': the first photo of the Home Page list large (60% of the old carousel's size), up to four beside it, "+N" on the last, each opening the photo viewer (`Public/_ClubAlbum`). The site and Pro Shop pages keep the carousel. **Approved as built (Terry, 2026-11-28)**, with the first photo in the Home Page list's order as the large one.

## Site pages (Terry, 2026-11-25)
**Style A, Fact Sheet** (`Prototypes/site-pages.html?style=a`) for `/indoor` and `/outdoor`: the inner page header with crumbs "Home / Facilities / {Site}", the site tag with the season's dates, the name, then today's status ("Open today" in optic yellow with See Court Availability; closed for the season points to the other site when it's open). Key facts: Court Time, Book a Court, Membership ("From $26/month") and Registration, each with a short line under the value, beside the site's Summary, address and Directions. Then stacked sections: Hours (a table with a block per season, the season covering today marked Now, beside Reserve a Court), Court Time & Fees, Membership (dues, notes, Indoor's member benefits), the site's programs with More at {Site}, and the site's photos. Style B (Photo and Tiles) was not picked.

## Service pages (Terry, 2026-11-26)
**Style A, Fact Sheet** (`Prototypes/service-pages.html?style=a`) for `/pro-shop`, `/lessons` and `/parties`, with Terry's changes; Style B (Price Board) was not picked, but its In the Shop photos and pro portraits are used.
- **Pro Shop:** key facts (Stringing Only, Same Day Stringing, Call the Pro Shop, Demo Racquets) beside About the Pro Shop; each shop group as a section, a long list in two or three columns, its Text as a note under the items (the two-strings note under Strings); In the Shop with a photo over each column (Racquets shows the strings-wall photo and Strings the racquets photo until the club sends a photo of string packets, RTC-10); At the Pro Shop's carousel from the Pro Shop photo list, hidden with none.
- **Private Lessons:** the group's Text as the lede, the four prices as a 2×2 key-facts grid (the list's first half down the left), Book a Lesson beside them; the teaching pros as portraits (B's format) with no Meet Our Pros link, each name linking to the pro's page, a role or "Since {year}" under it.
- **Parties & Birthdays:** key facts (birthdays, site rental, both sites' phones) beside the birthday prices, then each group's Text, items and photos (Parties: `Gallery.IndoorImage2.jpg` and `Gallery.HomeImage1.jpg`).

## Our Pros (Terry, 2026-11-26)
`Prototypes/pros-pages.html`: the list (`/pros`) in **style A, Fact Sheet** (a ruled row per pro: portrait, name, Teaching Experience beside them from 992px), and a pro's page (`/pros/{slug}`) in **style B, Player Card** (the navy band with the portrait in its court-line frame, big name and facts; On This Page beside the Bio's sections; sayings on a navy board), with Terry's changes: no Book a Lesson button, and in place of Previous / Next Pro every pro as portraits like Private Lessons, the pro being shown marked by a green strip above the photo and never hidden.

## Events (Terry, 2026-11-26)
The Events page (`/events`) should be **fun and photo focused**: it leads with the events' photos (each occurrence's Thumbnail and gallery in the media library) while staying in the Court Lines theme. Prototypes in `Prototypes/events-pages.html`.

**Pick (Terry, 2026-11-26): style B, Photo Wall, without the wall**, plus a Last Year section from A:
- **Coming Up** first, then **Earlier This Year**, as B's photo tiles (date on the optic flag), each opening the event's page (`/events/{slug}`, B's navy band; kept by Claude, since B was picked).
- **Last Year**, whenever last year has photos: A's "In Pictures" albums, trimmed to the title, the small date and the photos: a featured photo (picked at random from that occurrence's gallery on each visit) at twice the size of the others, four more beside it, "+N" on the fifth, every one opening the viewer, then the Closing Summary (below); no event text. The album's title links to that year's page.
- **Not tied to summer or Outdoor (Terry, 2026-11-26):** winter events are coming, so headings, the lede and the empty Coming Up line name no season or site; each tile carries its site tag, and the drawn court is coded by site (green Outdoor, blue Indoor).
- **Closing Summary (Terry, 2026-11-26):** once a date has passed, its optional Closing Summary shows on its tile (three lines), in its Last Year album (in full, after all), on its event page in place of the text, and on its earlier-year page.
- **How It Turned Out… (Terry, 2026-11-26):** the Closing Summary shows under a **How It Turned Out…** heading, in a mist section, on the event pages (a small "How It Turned Out…" label in a Last Year album); an event's text before then sits in a mist section with no heading. The summary is set in larger navy text than a lede (1.2rem), since people read it for their names.
- **Event page (Terry, 2026-11-26):** the date flag sits at the upper right of the details between the white court lines (above them on phones). From 992px the title's top meets the photo's top and the details' bottom rule meets its bottom, the space between Who and the details growing to fill; details too tall for that run past the photo (City Championships' long cost line does at 1280px). **This Year's Photos** (Event Photos when the date shown isn't this year's) and **Previous Years** show only when they have something. Previous Years is What's New's grid: its heading between two heavy rules like What's New's; column rules run unbroken from the lower heavy rule to the last row in every column, empty cells included, and row rules sit inside each column, short of them (an empty cell in a last row after the first still gets its row rule); three across from 992px; each box a random photo of that year small on the left, the dates as its title, the Closing Summary cut to four lines with an ellipsis, every box the same height, the whole box a link to that year's page.
- **An earlier year's page (Terry, 2026-11-26), `/events/{slug}/{year}`:** the band holds the date flag, title, Who, Where (no cost, deadline or entry form), **View This Year's Event** when the event has a date this year, and a random photo of that year. No event text: the Closing Summary, then **Event Photos**, then Previous Years with the year being shown dimmed under "Showing" (no More Events).
- **The photo viewer (Terry, 2026-11-26)** has a thumbnail strip across its bottom, one row that scrolls sideways, the shown photo outlined in optic yellow; tapping one goes to it.
- Style A's one-page layout, the tennis ball and the photo wall are not used.
- **Approved for the build (Terry, 2026-11-26):** the updated prototype's "B, Picked", with `Event.Slug` and the page per earlier year (RTC-07 log).
- **Built and approved (Terry, 2026-11-26; RTC-05 pattern 38), with Claude's decisions:** "In 9 days" (optic yellow) within 30 days, "Tomorrow", "On now"; Enter By becomes "Entries closed {date}" after the deadline, in the band's light blue; Where shows the site and its address's first line; years are calendar years by the first day; Last Year shows last year's dates with photos or a Closing Summary; Coming Up lists dates, not events; a date still to come with only a Thumbnail shows it under This Year's Photos; an event with no site shows no tag and the green court; the event's text and How It Turned Out… are 1.25rem navy on mist with a green square over a blue one, the text hanging beside them; More Events is white straight after that mist; Closing Summary is up to 4,000 characters.
- **Rework (Terry, 2026-11-27):** Coming Up tiles put the site tag in the photo's upper right on a white box, show a date still to come on the style-A tennis ball hanging a quarter off the photo's upper left (only to the page's gutter on phones; a past tile in More Events keeps the white flag), "In N days" on the Who line anchored right, then the event's text in full. Every album shows the featured photo or the drawn court, then always four small cells, a gray cell with a camera where a photo is missing (to encourage more photos), "+N" on the fifth.
- **Earlier This Year and Last Year, Side List (Terry, 2026-11-27, picked from `Prototypes/events-past-layouts.html` over the albums grid and a carousel):** the dates by title and date on the left (two columns above the album on phones), the shown one marked only by a glowing navy dot, just that date's album on the right, its height following its photos and summary. A date with no photos and no Closing Summary is dimmed, can't be picked and says "No photos or summary to display" on hover; the first date with something to show is shown on arrival. Earlier This Year lists every past date this year; Last Year still only those with photos or a Closing Summary. The club sees all three layouts at its presentation (RTC-10).
- **Approved as built (Terry, 2026-11-27):** the Side List (`Public/_EventList`, `Scripts/rtc/event-list.ts`) with dimmed dates that can't be picked, every album's featured photo or court and four cells with the camera for a missing photo, and the reworked Coming Up tiles, also in More Events. `Prototypes/events-past-layouts.html` is kept as is for the club meeting. The lede no longer assumes an entry form: "Tournaments, parties and club events at both sites. Sign up with the entry form or at the front desk; everyone is welcome to come and watch." (Claude's suggestion, Terry, 2026-11-27).
- **Event times (Terry, 2026-11-27):** an occurrence gets a start and end time, shown in the date flag and the band (RTC-07 log). Built after Phase 4 (Terry, 2026-11-28).
- **Event themes (Terry, 2026-11-30): preset themes staff pick.** An event gets a Theme (None, or a preset such as Ice Cream or Fourth of July); each preset's colors and decoration (the flyers' look: Ice Cream's drips, July 4th's fireworks and brush stroke) live in code, and staff only pick one, so a theme carries to any event or year. Mostly the event page's band (`Public/_EventBand`), perhaps an accent on its tile and What's New card. Prototypes first (kat-frontend-design, in `Prototypes/`): Ice Cream, Fourth of July and a plain event, desktop and phone, with a tile; reference flyers in `.vscode/Flyers/` (Ice Cream, Fourth of July, both Halloweens, Ladies Night Out). **Prototype (2026-11-30):** `Prototypes/event-themes.html`, with Halloween and Ladies Night Out added.
  - **Look approved (Terry, 2026-11-30), as in the prototype:** five Themes, None, Ice Cream, Fourth of July, Halloween and Ladies Night Out (not renamed Party). The Theme sits on the Event, so it carries to every year and earlier-year page. It reaches the event band, the Coming Up tile's date (scoop, burst disc, orange swatch, pink balloon), the rule over What's New's date, and the two marker squares on the event's text; the tile's photo, title and text stay plain.
    - **Ice Cream:** cream band, teal drips across the top, raspberry title and date flag, teal court lines, a cone leaning on the photo. Archivo, with Fredoka an option not taken.
    - **Fourth of July:** navy band, red and blue brush strokes behind a white uppercase title at 75% width, firework bursts, red date flag.
    - **Halloween:** off-white band like the 2026 flyer, dark text and court lines; the title's first word orange in Rubik Wet Paint with a dark outline, the rest black Knewave brush (a one-word title all orange); bats in the white space above the photo, never on it; a black web from outside the photo's upper-left corner reaching over it; the date flag the flyer's orange brush swatch, on the band and the tile; from 992px a scary jack-o'-lantern on the details' top court line right above the date (Terry).
    - **Ladies Night Out:** forest green band, a lime felt vine garland with pink, blue and purple flowers along the top, warm fairy lights through it (twinkling only when the device allows motion), pastel balloons above the photo's upper right, two clinking glasses beside a blush-pink "For" oval, warm yellow title, hot pink date flag.
    - Fourth of July, Halloween and Ladies Night Out titles are uppercase in CSS, so the stored title stays title case. Accepted: Halloween's orange relies on its dark outline (2.4:1 alone), a long first word breaks mid-word on a phone, the bats add about 2rem above the title on desktop.
  - **Built (2026-11-30), in its own session apart from Phase 4:** `Event.Theme`, the Theme select on the event editor, `EventThemeArt` (the SVG art, in `Pages/Events/Services`), the band, tile date and What's New rule, and the theme CSS in `rtc.css` under Events (the class for Ladies Night Out is `ladies`). Rubik Wet Paint and Knewave load only on a Halloween event's page; Fredoka is left out.

## Error pages (Terry, 2026-11-25)
**Style A, Line Call** (`Prototypes/error-pages.html?style=a`): a navy band like the home hero, with a court drawn from above.
- **404:** "Out. That page landed long.", with a replay drawing of the ball mark past the baseline.
- **403:** "Not your side of the net.", with your roles' side of the court open and the page's side shaded.
- **App_Offline.htm:** "Rain delay." (`Prototypes/app-offline-a.htm`), the rain cover pulled across a court.

Style B (Signage) was not picked. Details (Terry, 2026-11-25):
- **404 "Were You Looking For…":** on: up to three links guessed from the words in the missing path (programs, sites, pages), hidden when nothing matches.
- **404 wording:** old URLs have no telltale shape, so every missing path reads "Links to our old site didn't make the move when it was rebuilt, but everything on it is still here."
- **403:** in the public layout, with Staff Dashboard in the footer. Only signed-in staff see it. It names the role the page needs (an area-to-role map: Content for `/admin`, Bookings for booking pages, Admin for admin-only pages) as well as the roles the sign-in has.
- **App_Offline.htm:** a plain meta refresh every 15 seconds, no script, for visitors who land on it during a publish. Archivo from Google Fonts with a Segoe UI / system fallback; both phones typed into the file, so it's edited if a number changes.
- **Titles:** "Page Not Found (404)", "No Access (403)", "Back in a Minute (503)", and a plain "Error 404, page not found." line on each page.
- **Only for pages (Terry, 2026-11-25):** the 404 and 403 pages show only to a browser opening a page; a script's fetch or a missing image, script or stylesheet gets the bare status, so the caller handles it.
- **Footer (Terry, 2026-11-25):** "Staff Dashboard" and "Staff Sign In", title case.

The polish pass on Home and Programs is approved as built (Terry, 2026-11-25), including the 5:2 club photos, the stacked hero from 992px down with the smaller headline only below 576px, and the wider What's New photo in two columns. The club sees them with the rest of the public site at beta (RTC-00, Club review), not before (Terry, 2026-11-25).

## How to choose (done)
1. Open both prototypes at desktop and phone widths, and look at the same screen side by side.
2. Pick the direction to keep. Note anything from the other one worth borrowing, such as A's court hero with B's photo mosaic further down the page.
3. Do one polish pass on the chosen direction's Home and Schedule screens.
4. Lift its style block into `rtc.css` and build the remaining pages from the component sheet. No new visual patterns without a reason.
