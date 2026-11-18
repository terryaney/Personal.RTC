namespace Rtc.Web.Data;

/// <summary>Every kind but Promotion is built in, one per site, and can't be deleted.</summary>
public enum CourtRateKind { Standard, Prime, Pct, NoCharge, Custom, Promotion }

[Flags]
public enum RateDays
{
	None = 0,
	Monday = 1,
	Tuesday = 2,
	Wednesday = 4,
	Thursday = 8,
	Friday = 16,
	Saturday = 32,
	Sunday = 64
}

/// <summary>When a rate applies: these days, from <see cref="From"/> until <see cref="Until"/> club time.</summary>
public sealed record RateWindow( RateDays Days, TimeOnly From, TimeOnly Until )
{
	private static readonly (RateDays Day, string Name)[] Week =
	[
		( RateDays.Monday, "Mon" ), ( RateDays.Tuesday, "Tue" ), ( RateDays.Wednesday, "Wed" ), ( RateDays.Thursday, "Thu" ),
		( RateDays.Friday, "Fri" ), ( RateDays.Saturday, "Sat" ), ( RateDays.Sunday, "Sun" )
	];

	/// <returns>e.g. "Mon–Fri 4:00 PM–10:00 PM" or "Fri, Sun 5:00 PM–9:00 PM".</returns>
	public override string ToString()
	{
		var runs = new List<string>();
		for ( var i = 0; i < Week.Length; i++ )
		{
			if ( !Days.HasFlag( Week[ i ].Day ) )
			{
				continue;
			}
			var start = i;
			while ( i + 1 < Week.Length && Days.HasFlag( Week[ i + 1 ].Day ) )
			{
				i++;
			}
			runs.Add( i - start >= 2 ? $"{Week[ start ].Name}–{Week[ i ].Name}" : i > start ? $"{Week[ start ].Name}, {Week[ i ].Name}" : Week[ i ].Name );
		}
		return $"{string.Join( ", ", runs )} {From:h:mm tt}–{Until:h:mm tt}";
	}
}

public class CourtRate
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public CourtRateKind Kind { get; set; }
	public required string Name { get; set; }
	/// <summary>Optional short name for value tokens in staff text; unique within the site's rates that aren't deleted.</summary>
	public string? Key { get; set; }
	public string? Description { get; set; }
	/// <summary>Price per court per hour; 0 when the rate covers court time; null when not set, or for Custom, which is priced on each booking.</summary>
	public int? HourlyCents { get; set; }
	/// <summary>What a player buys up front for this rate (a package or punch card), if anything; <see cref="PriceNote"/> says what it buys.</summary>
	public int? PurchaseCents { get; set; }
	/// <summary>Shown after the purchase price, e.g. "per month" or "for 10 visits".</summary>
	public string? PriceNote { get; set; }
	public List<RateWindow> Windows { get; set; } = [];
	/// <summary>A promotion is offered from this date (blank: now) until <see cref="AvailableUntil"/> (blank: no end).</summary>
	public DateOnly? AvailableFrom { get; set; }
	public DateOnly? AvailableUntil { get; set; }
	/// <summary>Hidden from the admin list and booking picker; bookings that used it still point at it.</summary>
	public bool IsDeleted { get; set; }
	public int Sort { get; set; }
}
