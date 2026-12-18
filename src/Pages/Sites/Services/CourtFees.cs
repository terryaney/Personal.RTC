using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Sites;

/// <summary>Court Time &amp; Fees: the hourly rates with when they apply, the guest and ball machine fees, Permanent Court Time and the promotions on offer today (RTC-07).</summary>
public static class CourtFees
{
	/// <param name="Price">"$24/hr".</param>
	/// <param name="Season">"Sep 8 - May 15"; null with no dates.</param>
	/// <param name="DescriptionHtml">The rate's Description, rendered; empty with none.</param>
	public sealed record Pct( string Price, string? Season, string DescriptionHtml );

	/// <param name="Price">"$30/hr", "$99 per month"; null with no price.</param>
	/// <param name="DescriptionHtml">The rate's Description, rendered; empty with none.</param>
	public sealed record Promotion( string Name, string? Price, string DescriptionHtml );

	/// <param name="Pct">Null when the site has no priced Permanent Court Time.</param>
	public sealed record View( IReadOnlyList<PriceLine> Lines, Pct? Pct, IReadOnlyList<Promotion> Promotions );

	/// <summary>What <c>Shared/Public/_CourtFees</c> shows: the site page's Court Time &amp; Fees section, also the admin's live preview.</summary>
	public sealed record Section( View Fees, bool IsIndoor );

	/// <summary>The section for <paramref name="site"/> as saved, with <paramref name="edit"/>'s unsaved changes, for the admin's live preview.</summary>
	/// <param name="edit">Changes the untracked site and its rates (admin order, deleted ones left out) before they're shown; nothing is saved.</param>
	public static async Task<Section> PreviewAsync( RtcDbContext db, SiteValuesCache valuesCache, string siteCode, string pathBase, DateOnly today, Action<Site, List<CourtRate>> edit )
	{
		var site = await db.Sites.AsNoTracking().SingleAsync( s => s.Code == siteCode );
		var rates = await db.CourtRates.AsNoTracking().Where( r => r.SiteId == site.Id && !r.IsDeleted ).OrderBy( r => r.Sort ).ToListAsync();
		edit( site, rates );

		return new Section( For( site, rates, valuesCache.Get( db ).Texts( site.Code ), pathBase, today ), site.Code == "indoor" );
	}

	/// <param name="rates">The site's rates that aren't deleted, in admin order.</param>
	public static View For( Site site, IReadOnlyList<CourtRate> rates, IReadOnlyDictionary<string, string?> values, string pathBase, DateOnly today )
	{
		string Html( string? text ) => string.IsNullOrWhiteSpace( text ) ? "" : StaffText.Render( text, values, false, pathBase ).Html;

		var lines = rates
			.Where( r => r.Kind is CourtRateKind.Standard or CourtRateKind.Prime && r.HourlyCents > 0 )
			.Select( r => new PriceLine( r.Name, null, $"{Money( r.HourlyCents!.Value )}/hr", null, Detail: Windows( r.Windows ) ) )
			.ToList();

		if ( lines.Count == 0 ) lines.Add( new PriceLine( "Members’ Court Time", null, "Included", null ) );

		if ( site.GuestFeeCents is { } guest )
		{
			lines.Add( lines[ 0 ].Price == "Included"
				? new PriceLine( "Guest Fee", null, Money( guest ), null, Detail: "The public, to reserve a court" )
				: new PriceLine( "Visit Fee", null, Money( guest ), null, Detail: "Non-members, per person" ) );
		}

		if ( site.BallMachineFeeCents is { } machine )
		{
			lines.Add( new PriceLine( "Ball Machine", null, "Free", $"/ {Money( machine )} public", Detail: "With a member on the reservation" ) );
		}

		var pct = rates.FirstOrDefault( r => r.Kind == CourtRateKind.Pct && r.HourlyCents > 0 );

		var promotions = rates
			.Where( r => r.Kind == CourtRateKind.Promotion && ( r.AvailableFrom ?? today ) <= today && ( r.AvailableUntil ?? today ) >= today )
			.Select( r => new Promotion(
				r.Name,
				r.HourlyCents > 0 ? $"{Money( r.HourlyCents.Value )}/hr"
					: r.PurchaseCents is { } purchase ? $"{Money( purchase )}{( r.PriceNote is null ? "" : $" {r.PriceNote}" )}"
					: null,
				Html( r.Description )
			) );

		return new View(
			lines,
			pct is null ? null : new Pct(
				$"{Money( pct.HourlyCents!.Value )}/hr",
				pct.AvailableFrom is { } from && pct.AvailableUntil is { } until ? $"{Short( from )} - {Short( until )}" : null,
				Html( pct.Description )
			),
			[ .. promotions ]
		);
	}

	/// <returns>"Mon-Fri 8am-4pm, Sat, Sun 8am-10pm"; null with no windows.</returns>
	private static string? Windows( IEnumerable<RateWindow> windows )
	{
		var parts = windows.Select( w => $"{RateWindow.DayList( w.Days )} {Clock( w.From )}-{Clock( w.Until )}" ).ToList();
		return parts.Count == 0 ? null : string.Join( ", ", parts );
	}

	/// <returns>"8am", "4:30pm".</returns>
	private static string Clock( TimeOnly time ) => SiteHours.Clock( time ).Replace( ":00", "" );

	private static string Short( DateOnly date ) => date.ToString( "MMM d", CultureInfo.InvariantCulture );

	private static string Money( int cents ) => ProgramCost.Money( cents );
}
