using System.Globalization;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Sites;

/// <summary>Membership: the dues, and the fees and discounts that go with them (RTC-07).</summary>
public static class Dues
{
	/// <param name="Period">"Per Month", "Per Season"; from the first due.</param>
	/// <param name="From">The lowest due with its period, "$26/month"; null with no dues.</param>
	/// <param name="Notes">The processing fee, prepay discount and cancellation fee, each when set, then sales tax.</param>
	public sealed record View( string Period, IReadOnlyList<PriceLine> Lines, string? From, IReadOnlyList<string> Notes );

	/// <param name="dues">The site's dues that aren't deleted, in admin order.</param>
	public static View For( Site site, IReadOnlyList<MembershipDue> dues )
	{
		var period = dues.FirstOrDefault()?.Period ?? MembershipPeriod.Month;
		var unit = period == MembershipPeriod.Month ? "month" : "season";
		var lowest = dues.MinBy( d => d.PriceCents );

		var notes = new List<string>();
		if ( site.MembershipProcessingFeeCents is { } processing ) notes.Add( $"A {ProgramCost.Money( processing )} processing fee when you join." );
		if ( site.PrepayDiscountPercent is { } discount ) notes.Add( $"Save {discount.ToString( "0.##", CultureInfo.InvariantCulture )}% when you prepay the year." );
		if ( site.MembershipCancelFeeCents is { } cancel ) notes.Add( $"A {ProgramCost.Money( cancel )} fee to cancel within the first year." );
		notes.Add( "Prices don’t include sales tax." );

		return new View(
			$"Per {CultureInfo.InvariantCulture.TextInfo.ToTitleCase( unit )}",
			[ .. dues.Select( d => new PriceLine( d.Label, null, ProgramCost.Money( d.PriceCents ), null ) ) ],
			lowest is null ? null : $"{ProgramCost.Money( lowest.PriceCents )}/{unit}",
			notes
		);
	}
}
