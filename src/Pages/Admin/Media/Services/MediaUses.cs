using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Media;

/// <summary>Where images are used on live: image fields, which keep an image from being deleted, and active photo-list entries.</summary>
public static class MediaUses
{
	/// <param name="Url">The admin page that edits the use.</param>
	/// <param name="IsField">An image field (a site, pro or occurrence picture) rather than a photo list.</param>
	public sealed record Use( string Text, string? Url, bool IsField );

	/// <returns>Each image's uses, fields first; rows that are deleted don't count.</returns>
	public static async Task<ILookup<int, Use>> ForAsync( RtcDbContext db, IUrlHelper url, IReadOnlyCollection<int> ids )
	{
		var uses = new List<(int Id, Use Use)>();

		foreach ( var s in await db.Sites.AsNoTracking().Where( s => s.PhotoId != null && ids.Contains( s.PhotoId.Value ) ).ToListAsync() )
		{
			uses.Add( ( s.PhotoId!.Value, new( $"{s.Name} · Site Photo", url.Page( "/Admin/SiteDetails/Index", new { site = s.Code } ), true ) ) );
		}

		foreach ( var p in await db.Pros.AsNoTracking().Where( p => !p.IsDeleted && p.PhotoId != null && ids.Contains( p.PhotoId.Value ) ).ToListAsync() )
		{
			uses.Add( ( p.PhotoId!.Value, new( $"Pros · {p.Name} · Photo", url.Page( "/Admin/Pros/Pro", new { site = AdminSite.Club, id = p.Id } ), true ) ) );
		}

		foreach ( var o in await db.EventOccurrences.AsNoTracking().Include( o => o.Event )
			.Where( o => !o.IsDeleted && !o.Event.IsDeleted && o.ImageId != null && ids.Contains( o.ImageId.Value ) ).ToListAsync() )
		{
			var link = o.Event.IsRecurring
				? url.Page( "/Admin/Events/Occurrence", new { site = AdminSite.Club, eventId = o.EventId, id = o.Id } )
				: url.Page( "/Admin/Events/Item", new { site = AdminSite.Club, id = o.EventId } );
			uses.Add( ( o.ImageId!.Value, new( $"Events · {o.Event.Title} · {o.FirstDate?.Year} · Thumbnail", link, true ) ) );
		}

		foreach ( var p in await db.Photos.AsNoTracking().Include( p => p.Site ).Include( p => p.PriceGroup ).ThenInclude( g => g!.Site )
			.Include( p => p.Update ).ThenInclude( u => u!.EventOccurrence ).ThenInclude( o => o!.Event )
			.Where( p => p.Active && ids.Contains( p.MediaFileId ) && ( p.Update == null || !p.Update.IsDeleted ) ).OrderBy( p => p.List ).ThenBy( p => p.SiteId ).ToListAsync() )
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

	/// <returns>The confirm text for deleting an image, or, for one a field uses, why it can't be.</returns>
	public static (string? Refusal, string Confirm) DeleteText( string fileName, IEnumerable<Use> uses )
	{
		var field = uses.FirstOrDefault( u => u.IsField );
		var lists = uses.Where( u => !u.IsField ).Select( u => u.Text ).ToList();

		return (
			field is null ? null : $"{fileName} is used as {field.Text}. Pick another image there first.",
			lists.Count == 0
				? $"{fileName} will be deleted. View History can restore it."
				: $"{fileName} will be deleted and removed from {string.Join( "; ", lists )}. View History can restore it."
		);
	}
}
