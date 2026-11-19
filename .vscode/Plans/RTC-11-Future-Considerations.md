# RTC: future considerations

Started 2026-11-19. Features dropped, or built and hidden, that may be worth bringing back. Each entry says why it's out, what bringing it back takes, and anything kept for it. Nothing here is planned work until Terry moves it to a plan.

## Staff-edited service text (`Service.Body`)
**Dropped 2026-11-19 (Terry).** Private Lessons, Parties and Birthday Parties change rarely, so their wording goes in each service's public page code; staff manage only the prices (the service's price groups). No admin page showed the text.

**Bring back when** the club wants to change that wording more often than Terry can: add `Body` (markdown) back to `Service`, mark its Input property `[Markdown]`, and give `/admin/lessons` the Page Text editor (textarea, live preview, Data Values) above the price groups. History then shows its Before/After text cards with no further work.

**Approved copy (RTC-07, 2026-11-16), for the public pages:**

Private Lessons:
```
Book a private lesson, or a semi-private lesson for two, with any of our teaching pros. It's the quickest way to sharpen your technique and strategy, or to find the extra edge you've been looking for. Lessons are open to juniors and adults, for 30 minutes or a full hour.
```

Parties:
```
The Indoor and Outdoor sites are great places for your next party: a birthday, a business outing or a get-together with friends. Both have plenty of room for food and drinks, with a view of the courts while your group plays.

We can help arrange food, organize round-robin play, and provide pros for instruction and games. Non-players are welcome too; they can watch the tennis while they eat and socialize.

You can rent part or all of a site. Contact the site you'd like to rent for details.
```

Birthday Parties:
```
**Anyone can host a birthday party here, members or not.**

- One hour of on-court fun led by our staff, with rackets provided
- Ages 5 and up; no tennis experience needed
- Club space for opening gifts and treats after court time
```

## Brochure draft extras
**Deferred 2026-11-19 (Terry).** Brochure drafts ([RTC-12](RTC-12-Brochure-Drafts.md)) publish only when staff click Publish, and only signed-in staff can preview.

**Bring back when** the club wants either:
- **Scheduled publish:** a "goes live on" date on the draft, with a background check that publishes it on that date.
- **Shareable preview link:** an unguessable link, e.g. for board members, that shows the draft without signing in and expires.

## Page Text blocks
**Hidden 2026-11-19 (Terry).** The facility, home and about copy is a refresh of the old site and rarely changes, so it goes in the Razor pages. The Page Text pages, editor, renderer and History text cards stay in the code (RTC-05 pattern 18), but `PageBlocks.All` is empty, so no site shows the Page Text section and its URLs return 404.

**Bring back when** a piece of page copy needs staff editing: add a `Block` to `PageBlocks.All` (page, key, title, where it shows, sites), re-import (one empty row per block per site), and show it on the public page through the renderer. The Page Text section appears for each site that has a block. Only code adds blocks, so only Terry decides what staff can edit.

**Ideas for then:** the list could show each block's public page link (opening in a new tab) above the Shown On description (Terry, 2026-11-19).

**Court Time copy, for the Indoor page:** Terry's last edit (2026-11-19) of the old page's four lines, with the prices and times read from the database (token names as in RTC-07):
```
- [indoor.rates.court-time.hourly](value)/hour [indoor.rates.court-time.times](value)\
  [indoor.rates.prime-time.hourly](value)/hour [indoor.rates.prime-time.times](value)
- Non-members pay an additional [indoor.site.guest-fee](value) visit fee per person
- [**FREE**](color:red) ball machine rental with paid court time for members, [indoor.site.ball-machine-fee](value) for public. Easy to use and great for practicing strokes
- Subject to sales tax and may be charged to account
```
