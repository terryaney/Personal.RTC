using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Media;

/// <summary>Where documents are used: site brochures and occurrence entry forms, which a deleted document is cleared from.</summary>
public static class DocumentUses
{
	/// <param name="Key">The field using the document, from <see cref="SiteKey"/> or <see cref="OccurrenceKey"/>, so a picker can leave its own use out.</param>
	/// <param name="Url">The admin page that edits the use.</param>
	public sealed record Use( string Key, string Text, string? Url, bool IsBrochure );

	public static string SiteKey( string siteCode ) => $"site:{siteCode}";

	public static string OccurrenceKey( int occurrenceId ) => $"occurrence:{occurrenceId}";

	/// <summary>Every document's uses in <paramref name="db"/>, brochures first; deleted events' occurrences don't count.</summary>
	/// <param name="drafts">Also counts a brochure picked only in an open Seasonal Maintenance draft; null leaves drafts out.</param>
	public static async Task<ILookup<int, Use>> ForAsync( RtcDbContext db, IUrlHelper url, BrochureDrafts? drafts = null )
	{
		var uses = new List<(int Id, Use Use)>();

		foreach ( var site in await db.Sites.AsNoTracking().OrderBy( s => s.Id ).ToListAsync() )
		{
			var link = url.Page( "/Admin/SiteDetails/Index", new { site = site.Code } );

			if ( site.BrochureDocumentId is { } brochure )
			{
				uses.Add( ( brochure, new( SiteKey( site.Code ), $"{site.Name} · Brochure", link, true ) ) );
			}

			if ( drafts?.Exists( site.Code ) == true )
			{
				await using var draft = drafts.OpenDraft( site.Code );
				var drafted = await draft.Sites.Where( s => s.Id == site.Id ).Select( s => s.BrochureDocumentId ).SingleOrDefaultAsync();

				if ( drafted is { } id && id != site.BrochureDocumentId )
				{
					uses.Add( ( id, new( $"{SiteKey( site.Code )}:draft", $"{site.Name} · Brochure (Seasonal Maintenance draft)", link, true ) ) );
				}
			}
		}

		foreach ( var o in await db.EventOccurrences.AsNoTracking().Include( o => o.Event )
			.Where( o => !o.Event.IsDeleted && o.EntryFormDocumentId != null )
			.OrderByDescending( o => o.FirstDate ).ToListAsync() )
		{
			var link = o.Event.IsRecurring
				? url.Page( "/Admin/Events/Occurrence", new { site = AdminSite.Club, eventId = o.EventId, id = o.Id } )
				: url.Page( "/Admin/Events/Item", new { site = AdminSite.Club, id = o.EventId } );
			var name = o.FirstDate is { } first ? $"{o.Event.Title} · {first.Year}" : o.Event.Title;
			uses.Add( ( o.EntryFormDocumentId!.Value, new( OccurrenceKey( o.Id ), $"{name} · Entry Form", link, false ) ) );
		}

		return uses.ToLookup( u => u.Id, u => u.Use );
	}

	/// <returns>Why a document can't be deleted, while a brochure draft is open; null otherwise.</returns>
	public static string? DeleteRefusal( BrochureDrafts drafts, Document document ) =>
		drafts.AnyOpen() ? BrochureDrafts.DeleteOff( document.Title, "document" ) : null;

	/// <returns>"1 Use", "3 Uses" or "Not Used", the chip after a document's URL.</returns>
	public static string ChipText( int count ) => count switch
	{
		0 => "Not Used",
		1 => "1 Use",
		_ => $"{count} Uses"
	};

	public static string DeleteConfirm( Document document, bool used ) =>
		$"{document.Title} will be deleted, and {DocumentUploads.PublicPath( document.FileName )} will stop working."
		+ ( used ? " It will be removed from each of the following." : "" );

	public static ConfirmList? DeleteList( IEnumerable<Use> uses ) => ConfirmList.From( uses.Select( u => new ConfirmList.Item( u.Text, u.Url ) ) );
}
