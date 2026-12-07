using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Media;

/// <summary>Where images are used on live: image fields and active photo-list entries, both cleared when the image is deleted.</summary>
public static class MediaUses
{
	/// <param name="Url">The admin page that edits the use.</param>
	/// <param name="IsField">An image field (a site, pro or occurrence picture) rather than a photo list.</param>
	public sealed record Use( string Text, string? Url, bool IsField );

	/// <returns>Each image's uses, fields first.</returns>
	public static async Task<ILookup<int, Use>> ForAsync( RtcDbContext db, IUrlHelper url, IReadOnlyCollection<int> ids )
	{
		var uses = new List<(int Id, Use Use)>();

		foreach ( var s in await db.Sites.AsNoTracking().Where( s => s.PhotoId != null && ids.Contains( s.PhotoId.Value ) ).ToListAsync() )
		{
			uses.Add( ( s.PhotoId!.Value, new( $"{s.Name} · Site Photo", url.Page( "/Admin/SiteDetails/Index", new { site = s.Code } ), true ) ) );
		}

		foreach ( var p in await db.Pros.AsNoTracking().Where( p => p.PhotoId != null && ids.Contains( p.PhotoId.Value ) ).ToListAsync() )
		{
			uses.Add( ( p.PhotoId!.Value, new( $"Pros · {p.Name} · Photo", url.Page( "/Admin/Pros/Pro", new { site = AdminSite.Club, id = p.Id } ), true ) ) );
		}

		foreach ( var o in await db.EventOccurrences.AsNoTracking().Include( o => o.Event )
			.Where( o => !o.Event.IsDeleted && o.ImageId != null && ids.Contains( o.ImageId.Value ) ).ToListAsync() )
		{
			var link = o.Event.IsRecurring
				? url.Page( "/Admin/Events/Occurrence", new { site = AdminSite.Club, eventId = o.EventId, id = o.Id } )
				: url.Page( "/Admin/Events/Item", new { site = AdminSite.Club, id = o.EventId } );
			uses.Add( ( o.ImageId!.Value, new( $"Events · {o.Event.Title} · {o.FirstDate?.Year} · Thumbnail", link, true ) ) );
		}

		foreach ( var p in await db.Photos.AsNoTracking().Include( p => p.Site ).Include( p => p.PriceGroup ).ThenInclude( g => g!.Site )
			.Include( p => p.Update ).ThenInclude( u => u!.EventOccurrence ).ThenInclude( o => o!.Event )
			.Where( p => p.Active && ids.Contains( p.MediaFileId ) ).OrderBy( p => p.List ).ThenBy( p => p.SiteId ).ToListAsync() )
		{
			uses.Add( ( p.MediaFileId, p.List switch
			{
				PhotoList.Update => new( $"What's New · {p.Update!.EventOccurrence?.Event.Title ?? p.Update.Title} · Images",
					url.Page( p.Update.EventOccurrence is null ? "/Admin/WhatsNew/Item" : "/Admin/WhatsNew/Event", new { site = AdminSite.Club, id = p.UpdateId } ), false ),
				PhotoList.Home => new( $"{HomePage.IndexModel.Title} · At the Club carousel", url.Page( "/Admin/HomePage/Index", new { site = AdminSite.Club } ), false ),
				PhotoList.Hero => new( $"{p.Site!.Name} · Hero Photos", url.Page( "/Admin/SiteDetails/Index", new { site = p.Site.Code } ), false ),
				PhotoList.SitePage => new( $"{p.Site!.Name} · Site Page Photos", url.Page( "/Admin/SiteDetails/Index", new { site = p.Site.Code } ), false ),
				PhotoList.Shop => new( $"{p.Site!.Name} · Pro Shop · Shop Photos", url.Page( "/Admin/ProShop/Index", new { site = p.Site.Code } ), false ),
				_ => new( $"{p.PriceGroup!.Site.Name} · Pro Shop · {p.PriceGroup.Name} Photos", url.Page( "/Admin/ProShop/Group", new { site = p.PriceGroup.Site.Code, id = p.PriceGroupId } ), false )
			} ) );
		}

		return uses.ToLookup( u => u.Id, u => u.Use );
	}

	/// <returns>The confirm text for deleting an image, and why it can't be while a brochure draft is open.</returns>
	public static (string? Refusal, string Confirm, ConfirmList? List) DeleteText( string fileName, IEnumerable<Use> uses, bool draftOpen )
	{
		var list = ConfirmList.From( uses.Select( u => new ConfirmList.Item( u.Text, u.Url ) ) );

		return (
			draftOpen ? BrochureDrafts.DeleteOff( fileName, "image" ) : null,
			list is null ? $"{fileName} will be deleted." : $"{fileName} will be deleted. It will be removed from each of the following.",
			list
		);
	}
}
