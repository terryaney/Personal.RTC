namespace Rtc.Web.Infrastructure;

/// <summary>An admin page's Data Key Usage section: every location that uses a value the page edits.</summary>
public sealed record DataKeyUsage( string PageTitle, IReadOnlyList<DataKeyUsage.Card> Cards )
{
	/// <param name="Html">The page text as it shows, tokens filled with today's values; null for code.</param>
	public sealed record Card( DataValues.UseLocation Location, string? Html );

	/// <param name="names">The page's value names; one ending in a dot covers every name under it.</param>
	public static async Task<DataKeyUsage> LoadAsync( RtcDbContext db, IEnumerable<DataValues.Use> uses, string pageTitle, IReadOnlyCollection<string> names, string pathBase )
	{
		var locations = DataValues.UsedIn( uses, names );
		var values = locations.Any( l => l.Markdown is not null ) ? NotificationTexts.SampleValues( DataValues.ByName( await DataValues.LoadAsync( db ) ) ) : null;

		return new( pageTitle,
		[
			.. locations.Select( l => new Card( l, l.Markdown is null ? null : StaffText.Render( l.Markdown, values!, preview: true, pathBase ).Html ) )
		] );
	}
}
