namespace Rtc.Web.Pages.Admin.WhatsNew;

/// <summary>When an update shows on the home page, as the list's Visibility chip and the preview's note say it.</summary>
/// <param name="Tone">The chip's tone class, e.g. <c>admin-chip-success</c>.</param>
public sealed record Visibility( string Text, string Tone, bool IsLive )
{
	private const int SoonDays = 2;

	public static Visibility For( DateOnly? from, DateOnly? until, DateOnly today )
	{
		var soon = today.AddDays( SoonDays );

		return until < today ? new( $"Expired on {until:MMM d}", "admin-chip-danger", false )
			: from > today ? new( $"Goes Live on {from:MMM d}", from <= soon ? "admin-chip-warning" : "admin-chip-neutral", false )
			: until is { } end ? new( $"Live until {end:MMM d}", end <= soon ? "admin-chip-warning" : "admin-chip-success", true )
			: new( "Live", "admin-chip-success", true );
	}
}
