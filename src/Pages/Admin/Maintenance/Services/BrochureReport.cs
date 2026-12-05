using System.Globalization;
using System.Text;

namespace Rtc.Web.Pages.Admin.Maintenance;

/// <summary>The Markdown downloads of an AI Brochure Import's review: what wasn't imported, and the AI's notes.</summary>
public static class BrochureReport
{
	public static string NotImportedFileName( string siteCode ) => $"{siteCode}-not-imported.md";

	public static string NotesFileName( string siteCode ) => $"{siteCode}-ai-notes.md";

	public static string NotImported( BrochureReview review )
	{
		var text = Heading( review, "Not Imported" );

		text.Append( "\n## Nothing on the Site Matches These\n\n" );
		if ( review.Unmatched.Count == 0 ) text.Append( "None.\n" );

		foreach ( var row in review.Unmatched )
		{
			text.Append( CultureInfo.InvariantCulture, $"- [ ] **{row.Label}** ({row.Section}){( string.IsNullOrEmpty( row.Details ) ? "" : $": {row.Details}" )}\n" );
			if ( !string.IsNullOrEmpty( row.Suggestion ) ) text.Append( CultureInfo.InvariantCulture, $"  - {row.Suggestion}\n" );
		}

		if ( review.SpecialDays.Count > 0 )
		{
			text.Append( "\n## Special Days to Review\n\nAn import never changes or removes them. Check each against the brochure and edit Weekly Hours.\n\n" );

			foreach ( var row in review.SpecialDays )
			{
				text.Append( CultureInfo.InvariantCulture, $"- [ ] {row}\n" );
			}
		}

		text.Append( "\n## In the Draft, Not in the Brochure\n\n" );
		text.Append( review.NotMentioned.Count == 0 ? "None.\n" : "Left as they are. Check whether each still belongs.\n\n" );

		foreach ( var row in review.NotMentioned )
		{
			text.Append( CultureInfo.InvariantCulture, $"- {row}\n" );
		}

		return text.ToString();
	}

	public static string Notes( BrochureReview review )
	{
		var text = Heading( review, "AI Notes" );
		text.Append( '\n' );
		if ( review.Notes.Count == 0 ) text.Append( "None.\n" );

		foreach ( var note in review.Notes )
		{
			text.Append( CultureInfo.InvariantCulture, $"- {note}\n" );
		}

		return text.ToString();
	}

	private static StringBuilder Heading( BrochureReview review, string title )
	{
		var text = new StringBuilder();
		text.Append( CultureInfo.InvariantCulture, $"# {review.SiteName} Brochure: {title}\n\n" );
		text.Append( CultureInfo.InvariantCulture, $"{( review.Applied ? "Applied" : "Processed" )} {review.At.ToString( "MMMM d, yyyy 'at' h:mm tt", CultureInfo.InvariantCulture )} by {review.By}{( review.Brochure is null ? "" : $" from “{review.Brochure}”" )}.\n" );
		if ( review.Warning is not null ) text.Append( CultureInfo.InvariantCulture, $"\n**Warning:** {review.Warning}\n" );

		return text;
	}
}
