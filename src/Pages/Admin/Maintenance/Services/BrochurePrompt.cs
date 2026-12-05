using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Maintenance;

/// <summary>The prompt staff paste into their own AI with a site's brochure PDF, listing the rows of the site's draft for the AI to match.</summary>
public static class BrochurePrompt
{
	public static string FileName( string siteCode ) => $"{siteCode}-brochure.json";

	public static string RulesFileName( string siteCode ) => $"{siteCode}-rules.md";

	public static async Task<string> BuildAsync( RtcDbContext draft, string siteCode )
	{
		var site = await draft.Sites.SingleAsync( s => s.Code == siteCode );
		var name = site.Name.Replace( " Site", "" );
		var otherName = siteCode == AdminSite.Indoor ? "Outdoor" : "Indoor";

		var text = new StringBuilder();
		text.Append( $"# Rochester Tennis Connection: {name} Brochure Rules\n\n" );
		text.Append( Intro( name, otherName ) );
		text.Append( await SiteRowsAsync( draft, site, name ) );
		text.Append( Answer( name, siteCode ) );

		return text.ToString().ReplaceLineEndings( "\n" );
	}

	private static string Intro( string name, string otherName ) =>
		$$"""
		You are an expert at reading printed price lists and class schedules and turning them into exact data. The attached PDF is the Rochester Tennis Connection's **{{name}} brochure** for the coming season. Your task is 3 fold:
		- Check that it's the {{name}} brochure and say which season it covers.
		- Extract the values for the rows listed under "What {{name}} Has", matching each to its row.
		- List everything else the brochure prices, dates or schedules that has no row, as a possible new row.

		# Reading the Brochure

		- **{{name}} only.** Read only the {{name}} site's values. Skip values for the {{otherName}} site, even in a shared table.
		- **Years.** Dates often have no year. Take it from the brochure's title ("2026-2027", "2026"). In a season across two years, the months from the season's start through December take the first year and the later months the second.
		- **Money.** Dollars as a number without "$" (24, 24.5). Ignore "+ tax", "(+tax)" and "prices subject to sales tax". "FREE" is 0. A percent is a number (5% OFF is 5).
		- **Member and public prices.** The member price is `price`. A different public (non-member) price is `publicPrice`; with one price for everyone, `publicPrice` is null.
		- **Days.** Full English names ("Monday"). "M/Tu/W/Th" is Monday to Thursday; "Mon-Fri" is Monday to Friday; "Sat/Sun" is Saturday and Sunday.
		- **Times.** 24-hour "HH:mm": "4:00-5:00p" is 16:00 to 17:00, "10:30a-Noon" is 10:30 to 12:00. A time with no a or p takes it from the other end of its range. Fix obvious typos ("7::00p") and list each fix in `review.unsure`, saying what the brochure reads and what you corrected it to.
		- **Sessions.** A session is one or more date ranges with optional skipped dates: "Nov. 9-21 & Nov 30-Dec. 19" is two ranges; "(skip 9/7)" is a skip. A note that a holiday or week has no classes ("NO group lessons on Labor Day (9/7)", "No Class on July 4th") adds a skip to each session it falls in, for every program it names (every program when it names none). A detail about one session ("$80 for 3 weeks") is that session's `notes`.
		- **Shared session lists.** One session list may serve several programs ("JD & APD SCHEDULE", "ADULT SCHEDULE"). Give it in full under each program it serves.
		- **Weekly hours.** One row per set of days with the same class times; each cell is one level's times on those days, named by the level's key. A level written inside a time ("9:00-10:30a (3.5+)") is that level's cell. A program with one level uses that level's key for every time. A cell can list several times, one per line; give every one. Read a grid by its column headings: an empty cell is no class for that level, and the times beside it stay in their own column. Join days into one row only when every level's times match.
		- **Special days.** An extra class listed apart from the weekly hours, usually priced by the visit ("Saturday Afternoon Live", "Match Play"), isn't weekly hours: leave its time out of `hours` and list it in `unmatched` with its day, time and any start date.
		- **Rate times.**Give a rate's `times` only when the brochure states its hours. A rate offered on a day with no hours ("on Sundays") has null `times` and a `review.unsure` entry.
		- **Schedules.** When a program has more than one schedule, put each session and time in the schedule whose name fits it (Daytime, Evening, Saturday).
		- **Lists replace.** A schedule's `sessions` and `hours` replace the site's, so give every session and weekly time the brochure shows for that schedule, not only what changed. When the brochure shows none for a schedule, set them to null.
		- **Matching.** Copy each row's `match` exactly from "What {{name}} Has". Match a row only when the brochure clearly means the same thing under the same or a similar name ("Senior / Couple" is "Senior Couple"; "Big Dogs" is the level `big-dog`). When the brochure's name differs in a way a reader would notice ("Junior" for "Student"), put the brochure's name in `label` and add a `review.unsure` entry; otherwise `label` is null.
		- **Conflicting prices.** When the brochure gives a listed row's price twice and they differ (a membership price repeated in a program's notes), use the one in the row's own table and list the other in `review.unsure` for that row, not in `unmatched`.
		- **Not stated.** A value the brochure doesn't state is null, which keeps the site's value. Never invent a value or carry one over from the list below. Leave out rows the brochure doesn't mention.
		- **Not wanted.** Descriptions of programs and levels, policies, staff, sponsors, and events and tournaments. Anything else with a price, date or time that matches no row goes in `unmatched`, such as open hours, a price for a service not listed, a discount, a drop-in price, a punch-card offer, or a second price a row has no field for ("$376 to attend twice per week").


		""";

	private static async Task<string> SiteRowsAsync( RtcDbContext draft, Site site, string name )
	{
		var dues = await draft.MembershipDues.Where( d => d.SiteId == site.Id && !d.IsDeleted ).OrderBy( d => d.Sort ).ToListAsync();
		var rates = await draft.CourtRates
			.Where( r => r.SiteId == site.Id && !r.IsDeleted && r.Kind != CourtRateKind.NoCharge && r.Kind != CourtRateKind.Custom )
			.OrderBy( r => r.Sort )
			.ToListAsync();
		var groups = await draft.PriceGroups.Where( g => g.SiteId == site.Id && !g.IsDeleted ).OrderBy( g => g.Code != null ).ThenBy( g => g.Sort ).ToListAsync();
		var groupIds = groups.Select( g => g.Id ).ToList();
		var items = await draft.PriceItems.Where( i => groupIds.Contains( i.PriceGroupId ) && !i.IsDeleted ).OrderBy( i => i.Sort ).ToListAsync();
		var programs = ( await draft.SitePrograms.Where( p => p.SiteId == site.Id && !p.IsDeleted ).ToListAsync() )
			.OrderBy( p => p.Group )
			.ThenBy( p => p.Sort )
			.ToList();

		var text = new StringBuilder();
		text.Append( $"# What {name} Has\n\n" );

		text.Append( "## Site Details\n" );
		text.Append( $"`phone` (now {site.Phone ?? "blank"}) and `address` (now {site.Address?.ReplaceLineEndings( ", " ) ?? "blank"}): null when the brochure's are the same apart from formatting.\n\n" );

		text.Append( "## Membership\n" );
		text.Append( "Fees: `processingFee` (one-time membership processing fee), `cancelFee` (charged when a membership is cancelled early), `prepayDiscount` (percent off for paying a year ahead), `guestFee` (per guest player).\n\n" );
		text.Append( "Dues, each with `match`, `label`, `price` and `period` (\"Month\" or \"Season\"):\n" );
		AppendList( text, dues.Select( d => $"{d.Label} (per {d.Period})" ) );

		text.Append( "## Booking Details\n" );
		text.Append( "`ballMachineFee`: the public's ball machine fee per court booking.\n\n" );
		text.Append( "Rates, each with `match` and the fields listed for it. `hourly` is the price per court per hour; `times` is when the rate applies, as `[{ days, from, until }]`; `purchase` is a package's price and `priceNote` what it buys (\"per month\", \"for 10 visits\"); `availableFrom` and `availableUntil` are the dates it's offered (Permanent Court Time's season).\n" );
		AppendList( text, rates.Select( r => $"{r.Name}: {string.Join( ", ", RateFields( r.Kind ) )}" ) );

		text.Append( "## Pro Shop\n" );
		text.Append( "Groups, each with `match` and its `items`; an item has `match`, `label`, `price` and `note`.\n" );
		AppendList( text, groups.Select( g =>
		{
			var labels = items.Where( i => i.PriceGroupId == g.Id ).Select( i => i.Label ).ToList();
			return $"{g.Name}: {( labels.Count == 0 ? "no items" : string.Join( "; ", labels ) )}";
		} ) );

		text.Append( "## Programs\n" );
		text.Append( "Dates: `programsStart` (the first day classes start), `registrationOpens`, `registrationCloses`.\n\n" );
		text.Append( "Programs, each with `match` (the key before the colon), `price`, `publicPrice`, `priceUnit` (what one price buys; keep the wording below when the brochure means the same) and `schedules`. A schedule has `match`, `sessions` and `hours`.\n" );
		AppendList( text, programs.Select( Describe ) );

		return text.ToString();
	}

	private static IEnumerable<string> RateFields( CourtRateKind kind ) => kind switch
	{
		CourtRateKind.Standard or CourtRateKind.Prime => [ "`hourly`", "`times`" ],
		CourtRateKind.Pct => [ "`hourly`", "`availableFrom`", "`availableUntil`", "not its season's note (excluded dates such as \"Dec. 25-31 not included\"), which the site keeps as written and which isn't `unmatched`" ],
		_ => [ "`hourly`", "`purchase`", "`priceNote`", "`times`", "`availableFrom`", "`availableUntil`" ]
	};

	private static string Describe( SiteProgram program )
	{
		var levels = string.Join( "; ", program.Levels.Select( l => $"`{l.Key}` = {l.Name}" ) );
		var schedules = string.Join( "; ", program.Schedules.Select( s => s.Name ) );
		var unit = string.IsNullOrWhiteSpace( program.PriceUnit ) ? "" : $" Price per {program.PriceUnit}.";

		return $"`{program.Slug}`: {program.Name} ({program.Group.ToString().ToLower( CultureInfo.InvariantCulture )} program).{unit} Levels: {levels}. Schedules: {schedules}.";
	}

	private static void AppendList( StringBuilder text, IEnumerable<string> lines )
	{
		var any = false;
		foreach ( var line in lines )
		{
			text.Append( "- " ).Append( line ).Append( '\n' );
			any = true;
		}

		text.Append( any ? "\n" : "- None yet.\n\n" );
	}

	private static string Answer( string name, string siteCode ) =>
		$$"""
		# Your Answer

		Reply with the JSON as a file named `{{FileName( siteCode )}}` when you can create files; otherwise reply with only the JSON in one code block. Use exactly this shape. The values show the format only; every value comes from the brochure or is null.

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
		    "unsure": [ { "section": "Programs", "match": "junior-development", "field": "hours", "reason": "Thursday's Advanced time reads 6:00-7::00p; corrected to 6:00-7:00 PM." } ],
		    "notes": []
		  }
		}
		```

		- `brochure.site` is "Indoor", "Outdoor", "Both" or "Other". When it isn't {{name}} or Both, return only the `brochure` block.
		- Dates are "YYYY-MM-DD". A skip of one day has the same `first` and `last`.
		- `unmatched[].section` is one of Site Details, Membership, Booking Details, Pro Shop, Programs or Other: the section above whose rows it's most like, or Other when none is; `details` is what the brochure says and `suggestion` what staff might add or change.
		- `review.unsure` lists each value you aren't sure of, a typo you fixed, or a row matched under another name; `review.notes` is anything else staff should know.
		- Text staff read (`unmatched` details and suggestions, `review` reasons and notes) gives times as "6:00-7:00 PM" and dates as "September 7, 2026", never the 24-hour or YYYY-MM-DD forms used for values.
		- Before answering, compare each weekly-hours day with the brochure time by time, and check that every typo you fixed is in `review.unsure`.
		- Return JSON only, with no comments.
		""";
}
