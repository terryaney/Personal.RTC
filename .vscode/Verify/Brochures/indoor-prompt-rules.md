You are an expert at reading printed price lists and class schedules and turning them into exact data. The attached PDF is the Rochester Tennis Connection's **Indoor brochure** for the coming season. Your task is 3 fold:
- Check that it's the Indoor brochure and say which season it covers.
- Extract the values for the rows listed under "What Indoor Has", matching each to its row.
- List everything else the brochure prices, dates or schedules that has no row, as a possible new row.

# Reading the Brochure

- **Indoor only.** Read only the Indoor site's values. Skip values for the Outdoor site, even in a shared table.
- **Years.** Dates often have no year. Take it from the brochure's title ("2026-2027", "2026"). In a season across two years, the months from the season's start through December take the first year and the later months the second.
- **Money.** Dollars as a number without "$" (24, 24.5). Ignore "+ tax", "(+tax)" and "prices subject to sales tax". "FREE" is 0. A percent is a number (5% OFF is 5).
- **Member and public prices.** The member price is `price`. A different public (non-member) price is `publicPrice`; with one price for everyone, `publicPrice` is null.
- **Days.** Full English names ("Monday"). "M/Tu/W/Th" is Monday to Thursday; "Mon-Fri" is Monday to Friday; "Sat/Sun" is Saturday and Sunday.
- **Times.** 24-hour "HH:mm": "4:00-5:00p" is 16:00 to 17:00, "10:30a-Noon" is 10:30 to 12:00. A time with no a or p takes it from the other end of its range. Fix obvious typos ("7::00p") and list each fix in `review.unsure`.
- **Sessions.** A session is one or more date ranges with optional skipped dates: "Nov. 9-21 & Nov 30-Dec. 19" is two ranges; "(skip 9/7)" is a skip. A note that a holiday or week has no classes ("NO group lessons on Labor Day (9/7)", "No Class on July 4th") adds a skip to each session it falls in, for every program it names (every program when it names none). A detail about one session ("$80 for 3 weeks") is that session's `notes`.
- **Shared session lists.** One session list may serve several programs ("JD & APD SCHEDULE", "ADULT SCHEDULE"). Give it in full under each program it serves.
- **Weekly hours.** One row per set of days with the same class times; each cell is one level's times on those days, named by the level's key. A level written inside a time ("9:00-10:30a (3.5+)") is that level's cell. A program with one level uses that level's key for every time.
- **Schedules.** When a program has more than one schedule, put each session and time in the schedule whose name fits it (Daytime, Evening, Saturday).
- **Lists replace.** A schedule's `sessions` and `hours` replace the site's, so give every session and weekly time the brochure shows for that schedule, not only what changed. When the brochure shows none for a schedule, set them to null.
- **Matching.** Copy each row's `match` exactly from "What Indoor Has". Match a row only when the brochure clearly means the same thing under the same or a similar name ("Senior / Couple" is "Senior Couple"; "Big Dogs" is the level `big-dog`). When the brochure's name differs in a way a reader would notice ("Junior" for "Student"), put the brochure's name in `label` and add a `review.unsure` entry; otherwise `label` is null.
- **Not stated.** A value the brochure doesn't state is null, which keeps the site's value. Never invent a value or carry one over from the list below. Leave out rows the brochure doesn't mention.
- **Not wanted.** Descriptions of programs and levels, policies, staff, sponsors, and events and tournaments. Anything else with a price, date or time that matches no row goes in `unmatched`, such as open hours, a price for a service not listed, or a second price a row has no field for ("$376 to attend twice per week").

# What Indoor Has

## Site Details
`phone` (now (507) 288-4851) and `address` (now 2700 Country Club Road SW, Rochester, MN 55902): null when the brochure's are the same apart from formatting.

## Membership
Fees: `processingFee` (one-time membership processing fee), `cancelFee` (charged when a membership is cancelled early), `prepayDiscount` (percent off for paying a year ahead), `guestFee` (per guest player).

Dues, each with `match`, `label`, `price` and `period` ("Month" or "Season"):
- Individual (per Month)
- Junior (per Month)
- Couple (per Month)
- Family (per Month)
- Senior 65 and up (per Month)
- Senior Couple (per Month)

## Booking Details
`ballMachineFee`: the public's ball machine fee per court booking.

Rates, each with `match` and the fields listed for it. `hourly` is the price per court per hour; `times` is when the rate applies, as `[{ days, from, until }]`; `purchase` is a package's price and `priceNote` what it buys ("per month", "for 10 visits"); `availableFrom` and `availableUntil` are the dates it's offered (Permanent Court Time's season).
- Court Time: `hourly`, `times`
- Prime-Time: `hourly`, `times`
- Permanent Court Time: `hourly`, `availableFrom`, `availableUntil`
- Sunday Is Family Day: `hourly`, `purchase`, `priceNote`, `times`, `availableFrom`, `availableUntil`
- Weekday Play Package: `hourly`, `purchase`, `priceNote`, `times`, `availableFrom`, `availableUntil`

## Pro Shop
Groups, each with `match` and its `items`; an item has `match`, `label`, `price` and `note`.
- Stringing Services: Grommet Sets; New Grip; Stringing ONLY; Stringing ONLY Natural Gut; Stringing w/purchase of new racquet; Rush Order Overnight Stringing (within 48 hours); Express Stringing (within 24 hours); Same Day Stringing (in by 2pm done by 9pm); Stringing with two different strings…charge is for more expensive string choice.
- Strings: Synthetic Gut; Natural Gut; Head Hawk; Head Hawk Touch; Head FXP; Wilson Sensation; Wilson NXT; Wilson Luxilon all 3 types; Wilson Revolve; Babolat RPM Hurricane; Babolat RPM Blast; Babolat Natural Gut + Syn Gut Blend; Gamma Live Wire; Gamma TNT; Yonex Pro Polytour

## Programs
Dates: `programsStart` (the first day classes start), `registrationOpens`, `registrationCloses`.

Programs, each with `match` (the key before the colon), `price`, `publicPrice`, `priceUnit` (what one price buys; keep the wording below when the brochure means the same) and `schedules`. A schedule has `match`, `sessions` and `hours`.
- `quickstart`: Quickstart (junior program). Price per Session. Levels: `quickstart-i` = Quickstart I; `quickstart-ii` = Quickstart II. Schedules: Default Schedule.
- `junior-development`: Junior Development (junior program). Price per 9 Week Session. Levels: `beginners` = Beginners; `advanced-beginner` = Advanced Beginner; `intermediate` = Intermediate; `advanced` = Advanced. Schedules: Default Schedule.
- `advanced-player-development`: Advanced Player Development (junior program). Price per 9 Week Session. Levels: `tournament-group` = Tournament Group; `excellence` = Excellence; `big-dog` = Big Dog. Schedules: Default Schedule.
- `instructional-leagues`: Instructional Leagues (adult program). Price per Time. Levels: `usta-level-2-5` = USTA Level: 2.5+; `usta-level-3-0` = USTA Level: 3.0+; `usta-level-3-5` = USTA Level: 3.5+; `usta-level-4-0` = USTA Level: 4.0+. Schedules: Daytime; Evening.
- `group-lessons`: Group Lessons (adult program). Price per Session. Levels: `time` = Group Lessons. Schedules: Default Schedule.
- `drill-and-play`: Drill and Play (adult program). Price per Session. Levels: `time` = Drill and Play. Schedules: Default Schedule.
- `live-ball-games`: Live Ball Games (adult program). Price per Time. Levels: `time` = Live Ball Games. Schedules: Default Schedule.
- `cardio-tennis`: Cardio-Tennis (adult program). Price per Time. Levels: `time` = Cardio-Tennis. Schedules: Default Schedule.
- `boot-camp`: Boot Camp (adult program). Price per Time. Levels: `usta-level-4-0` = USTA Level: 4.0. Schedules: Default Schedule.
- `senior-doubles`: Senior Doubles (senior program). Price per Visit. Levels: `senior-doubles` = Senior Doubles. Schedules: Default Schedule.

# Your Answer

Reply with the JSON as a file named `rtc-indoor-brochure.json` when you can create files; otherwise reply with only the JSON in one code block. Use exactly this shape. The values show the format only; every value comes from the brochure or is null.

```json
{
  "brochure": { "title": "2026-2027 Indoor Program", "site": "Indoor", "season": "2026-2027" },
  "siteDetails": { "phone": null, "address": null },
  "membership": {
    "processingFee": 35, "cancelFee": 100, "prepayDiscount": 5, "guestFee": 10,
    "dues": [ { "match": "Family", "label": null, "price": 58, "period": "Month" } ]
  },
  "bookingDetails": {
    "ballMachineFee": 5,
    "rates": [ {
      "match": "Prime-Time", "hourly": 30, "purchase": null, "priceNote": null,
      "times": [ { "days": [ "Saturday", "Sunday" ], "from": "08:00", "until": "22:00" } ],
      "availableFrom": null, "availableUntil": null
    } ]
  },
  "proShop": {
    "groups": [ { "match": "Strings", "items": [ { "match": "Head FXP", "label": null, "price": 40, "note": null } ] } ]
  },
  "programs": {
    "programsStart": "2026-08-31", "registrationOpens": "2026-08-10", "registrationCloses": null,
    "programs": [ {
      "match": "junior-development", "price": 144, "publicPrice": null, "priceUnit": "9 Week Session",
      "schedules": [ {
        "match": "Default Schedule",
        "sessions": [ {
          "name": "Session 1",
          "ranges": [ { "first": "2026-08-31", "last": "2026-10-31" } ],
          "skips": [ { "first": "2026-09-07", "last": "2026-09-07" } ],
          "notes": null
        } ],
        "hours": [ { "days": [ "Monday" ], "cells": [ { "level": "beginners", "times": [ { "start": "16:00", "end": "17:00" } ] } ] } ]
      } ]
    } ]
  },
  "unmatched": [ { "section": "Membership", "label": "Junior Summer", "details": "$85 per season", "suggestion": "Add a due named Junior Summer, $85 per Season." } ],
  "review": {
    "unsure": [ { "section": "Programs", "match": "junior-development", "field": "hours", "reason": "Thursday's Advanced time reads 6:00-7::00p; used 18:00 to 19:00." } ],
    "notes": []
  }
}
```

- `brochure.site` is "Indoor", "Outdoor", "Both" or "Other". When it isn't Indoor or Both, return only the `brochure` block.
- Dates are "YYYY-MM-DD". A skip of one day has the same `first` and `last`.
- `unmatched[].section` is one of Site Details, Membership, Booking Details, Pro Shop, Programs or Other; `details` is what the brochure says and `suggestion` what staff might add or change.
- `review.unsure` lists each value you aren't sure of, a typo you fixed, or a row matched under another name; `review.notes` is anything else staff should know.
- Return JSON only, with no comments.