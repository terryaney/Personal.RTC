namespace Rtc.Web.Infrastructure;

/// <summary>A program's Cost line, built from its prices (Terry, 2026-11-22; replaces the typed Cost text).</summary>
public static class ProgramCost
{
	/// <returns>"Per Session: $60", "Per Time: $20/member, $30/public", "Per Time: Members free, $10/public"; empty with no price.</returns>
	public static string Line( int? priceCents, int? publicCents, string? unit )
	{
		if ( priceCents is not { } member ) return "";

		var amount = publicCents is not { } pub
			? member == 0 ? "Free" : Money( member )
			: $"{( member == 0 ? "Members free" : $"{Money( member )}/member" )}, {Money( pub )}/public";

		return string.IsNullOrWhiteSpace( unit ) ? amount : $"Per {unit.Trim()}: {amount}";
	}

	public static string Line( SiteProgram program ) => Line( program.PriceCents, program.PublicPriceCents, program.PriceUnit );

	/// <returns>"$24", "$24.50".</returns>
	public static string Money( int cents ) => cents % 100 == 0 ? $"${cents / 100}" : $"${cents / 100m:0.00}";
}
