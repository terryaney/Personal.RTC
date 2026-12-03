using System.Text.Json;

namespace Rtc.Web.Pages.Admin.Maintenance;

/// <summary>The JSON an AI returns for a site's brochure, in the shape <see cref="BrochurePrompt"/> asks for; null means the brochure doesn't say.</summary>
/// <remarks>Dates and times stay text, so one the AI wrote badly is reported as not imported instead of refusing the whole file.</remarks>
public sealed record BrochureFile(
	BrochureFile.About? Brochure,
	BrochureFile.SiteDetailsPart? SiteDetails,
	BrochureFile.MembershipPart? Membership,
	BrochureFile.BookingDetailsPart? BookingDetails,
	BrochureFile.ProShopPart? ProShop,
	BrochureFile.ProgramsPart? Programs,
	IReadOnlyList<BrochureFile.UnmatchedRow>? Unmatched,
	BrochureFile.ReviewPart? Review
)
{
	public sealed record About( string? Title, string? Site, string? Season );

	public sealed record SiteDetailsPart( string? Phone, string? Address );

	public sealed record MembershipPart( decimal? ProcessingFee, decimal? CancelFee, decimal? PrepayDiscount, decimal? GuestFee, IReadOnlyList<Due>? Dues );

	public sealed record Due( string? Match, string? Label, decimal? Price, string? Period );

	public sealed record BookingDetailsPart( decimal? BallMachineFee, IReadOnlyList<Rate>? Rates );

	public sealed record Rate( string? Match, decimal? Hourly, decimal? Purchase, string? PriceNote, IReadOnlyList<RateTime>? Times, string? AvailableFrom, string? AvailableUntil );

	public sealed record RateTime( IReadOnlyList<string>? Days, string? From, string? Until );

	public sealed record ProShopPart( IReadOnlyList<Group>? Groups );

	public sealed record Group( string? Match, IReadOnlyList<Item>? Items );

	public sealed record Item( string? Match, string? Label, decimal? Price, string? Note );

	public sealed record ProgramsPart( string? ProgramsStart, string? RegistrationOpens, string? RegistrationCloses, IReadOnlyList<Program>? Programs );

	public sealed record Program( string? Match, decimal? Price, decimal? PublicPrice, string? PriceUnit, IReadOnlyList<Schedule>? Schedules );

	public sealed record Schedule( string? Match, IReadOnlyList<Session>? Sessions, IReadOnlyList<Hours>? Hours );

	public sealed record Session( string? Name, IReadOnlyList<Dates>? Ranges, IReadOnlyList<Dates>? Skips, string? Notes );

	public sealed record Dates( string? First, string? Last );

	public sealed record Hours( IReadOnlyList<string>? Days, IReadOnlyList<Cell>? Cells );

	public sealed record Cell( string? Level, IReadOnlyList<Time>? Times );

	public sealed record Time( string? Start, string? End );

	public sealed record UnmatchedRow( string? Section, string? Label, string? Details, string? Suggestion );

	public sealed record ReviewPart( IReadOnlyList<Unsure>? Unsure, IReadOnlyList<string>? Notes );

	public sealed record Unsure( string? Section, string? Match, string? Field, string? Reason );

	private static readonly JsonSerializerOptions options = new( JsonSerializerDefaults.Web )
	{
		AllowTrailingCommas = true,
		ReadCommentHandling = JsonCommentHandling.Skip
	};

	/// <param name="json">The file's text, or JSON pasted from a chat, with or without its code fence.</param>
	/// <exception cref="JsonException">The text isn't JSON in this shape.</exception>
	public static BrochureFile Parse( string json )
	{
		var text = json.Trim();

		if ( text.StartsWith( "```", StringComparison.Ordinal ) )
		{
			var firstLine = text.IndexOf( '\n' );
			text = firstLine < 0 ? "" : text[ ( firstLine + 1 ).. ].TrimEnd();
			if ( text.EndsWith( "```", StringComparison.Ordinal ) ) text = text[ ..^3 ];
		}

		return JsonSerializer.Deserialize<BrochureFile>( text, options ) ?? throw new JsonException( "The file is empty." );
	}
}
