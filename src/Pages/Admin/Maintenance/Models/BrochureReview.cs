using System.Text.Json;

namespace Rtc.Web.Pages.Admin.Maintenance;

/// <summary>What the AI Brochure Import dialog reviews: the changes to confirm once results are processed, or the changes saved once they're applied.</summary>
/// <param name="Applied">True once applied: <see cref="Sections"/> then holds only the changes saved.</param>
/// <param name="Brochure">The brochure's title and season as the AI read them.</param>
/// <param name="At">When the results were processed, or applied.</param>
/// <param name="By">The staff name of who processed or applied them.</param>
/// <param name="Same">How many of the file's values matched the draft when processed.</param>
public sealed record BrochureReview(
	bool Applied,
	string SiteName,
	string? Brochure,
	DateTime At,
	string By,
	string? Warning,
	int Same,
	IReadOnlyList<BrochureReview.Section> Sections,
	IReadOnlyList<BrochureChanges.NotImported> Unmatched,
	IReadOnlyList<string> NotMentioned,
	IReadOnlyList<string> SpecialDays,
	IReadOnlyList<string> Notes
)
{
	public sealed record Section( string Title, IReadOnlyList<Item> Changes );

	/// <param name="CorrectTitle">Where staff correct the value once it's applied, e.g. "Membership › Junior".</param>
	public sealed record Item( string Id, string Label, string Now, string New, IReadOnlyList<string> Unsure, IReadOnlyList<BrochureChanges.Pair>? Details, string CorrectTitle, string CorrectUrl );

	private static readonly JsonSerializerOptions options = new( JsonSerializerDefaults.Web );

	/// <param name="changes">The changes to list: all of them to confirm, or the ones saved.</param>
	/// <param name="url">The URL of an editor page for the site.</param>
	public static BrochureReview From( BrochureChanges result, IReadOnlyList<BrochureChanges.Change> changes, bool applied, DateTime at, string by, Func<BrochureChanges.Editor, string> url ) =>
		new( applied, result.SiteName, Title( result.Brochure ), at, by, result.Warning, result.Same,
			[
				.. BrochureChanges.Sections
					.Select( s => new Section( s, [ .. changes.Where( c => c.Section == s ).Select( c => new Item( c.Id, c.Label, c.Now, c.New, c.Unsure, c.Details, c.CorrectIn.Title, url( c.CorrectIn ) ) ) ] ) )
					.Where( s => s.Changes.Count > 0 )
			],
			result.Unmatched, result.NotMentioned, result.SpecialDays, result.Notes
		);

	public string ToJson() => JsonSerializer.Serialize( this, options );

	public static BrochureReview? Parse( string json ) => JsonSerializer.Deserialize<BrochureReview>( json, options );

	private static string? Title( BrochureFile.About? brochure ) =>
		brochure?.Title is { Length: > 0 } title ? $"{title}{( brochure.Season is { Length: > 0 } season ? $" ({season})" : "" )}" : null;
}
