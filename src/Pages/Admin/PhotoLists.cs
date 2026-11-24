using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin;

/// <summary>A page's ordered photo lists, drawn by <c>_PhotoList</c> and saved by the page's AddPhoto, RemovePhoto and SortPhotos handlers through these helpers.</summary>
public static class PhotoLists
{
	public const string ImageRule = "Choose an image from the media library that this list doesn't show yet.";

	[EditsTable( nameof( Photo ) )]
	public sealed class PhotoInput
	{
		[Rule( ImageRule ), Display( Name = "Image" )]
		public int? MediaFileId { get; set; }
	}

	/// <summary>One list: a site's Hero, SitePage or Shop list, a built-in service group's, or the club's Home list, which has neither.</summary>
	public sealed record Owner( PhotoList List, Site? Site = null, PriceGroup? Group = null )
	{
		public string Heading => List switch
		{
			PhotoList.Home => "At the Club Carousel",
			PhotoList.Hero => "Hero Photos",
			PhotoList.SitePage => "Site Page Photos",
			PhotoList.Shop => "Shop Photos",
			_ => "Photos"
		};

		public string Description => List switch
		{
			PhotoList.Home => "The At the Club carousel on the home page, in this order.",
			PhotoList.Hero => $"The home page's background photo while the {Site!.Name} is in season, picked at random on each visit. With one photo here, it always shows.",
			PhotoList.SitePage => $"The carousel on the {Site!.Name} page, in this order.",
			PhotoList.Shop => $"The carousel on the {Site!.Name} Pro Shop page, in this order.",
			_ => $"The {Group!.Name} page shows none, one image, or a carousel from two, in this order."
		};

		/// <summary>Ends the Remove confirm: "{file} will no longer show {Where}."</summary>
		public string Where => List switch
		{
			PhotoList.Home => "in the home page's At the Club carousel",
			PhotoList.Hero => $"as the {Site!.Name}'s hero photo",
			PhotoList.SitePage => $"on the {Site!.Name} page",
			PhotoList.Shop => $"on the {Site!.Name} Pro Shop page",
			_ => $"on the {Group!.Name} page"
		};

		/// <summary>The list in messages: "Added {file} to {Name}."</summary>
		public string Name => List switch
		{
			PhotoList.Home => "the At the Club carousel",
			PhotoList.Service => $"the {Group!.Name} photos",
			_ => Heading
		};

		/// <summary>The folder the picker opens on and Upload New files into.</summary>
		public string FolderCode => List switch
		{
			PhotoList.Home => MediaFolder.MiscCode,
			PhotoList.Hero or PhotoList.SitePage => Site!.Code,
			_ => MediaFolder.ProShopCode
		};
	}

	/// <param name="Thumb">The image's path under the web root for the list, its 600px copy when there is one.</param>
	public sealed record Row( int Id, string FileName, string? Caption, string Thumb );

	/// <param name="Route">The page's route values plus <c>list</c>, which the list's forms and drag order post with.</param>
	public sealed record View( Owner Owner, IReadOnlyList<Row> Rows, ImagePicker Picker, IDictionary<string, string> Route );

	/// <returns>The admin page that edits a list, which its History cards name.</returns>
	public static string PageTitle( PhotoList list ) => list switch
	{
		PhotoList.Home => HomePage.IndexModel.Title,
		PhotoList.Hero or PhotoList.SitePage => SiteDetails.IndexModel.Title,
		_ => ProShop.IndexModel.Title
	};

	/// <returns>A photo's History card title; it names the list where its page shows another list's cards too.</returns>
	public static string ItemName( PhotoList list, string fileName ) => list switch
	{
		PhotoList.Hero => $"Hero Photo: {fileName}",
		PhotoList.SitePage => $"Site Page Photo: {fileName}",
		PhotoList.Shop => $"Shop Photo: {fileName}",
		_ => $"Photo: {fileName}"
	};

	/// <param name="route">The page's own route values, e.g. its site and id.</param>
	public static async Task<View> LoadAsync( RtcDbContext db, MediaLibrary media, Owner owner, IReadOnlyDictionary<string, string> route )
	{
		var rows = await Entries( db, owner ).AsNoTracking()
			.Where( p => p.Active )
			.OrderBy( p => p.Sort ).ThenBy( p => p.Id )
			.Select( p => new Row( p.Id, p.MediaFile.FileName, p.MediaFile.Caption, p.MediaFile.ThumbPath ?? p.MediaFile.FilePath ) )
			.ToListAsync();
		var picker = await ImagePicker.LoadAsync( media, nameof( PhotoInput.MediaFileId ), null, owner.FolderCode, owner.FolderCode,
			addSelected: true, id: $"{nameof( PhotoInput.MediaFileId )}_{owner.List}"
		);

		return new( owner, rows, picker, new Dictionary<string, string>( route ) { [ "list" ] = owner.List.ToString() } );
	}

	/// <summary>Adds a library image last; one the list showed before and lost to Remove comes back. An image already shown is refused.</summary>
	public static async Task AddAsync( RtcDbContext db, MediaLibrary media, Owner owner, int? mediaFileId, ITempDataDictionary tempData, string changedBy, DateTime changedAt )
	{
		var image = mediaFileId is { } id ? await media.FindAsync( id ) : null;
		var photos = Entries( db, owner );

		if ( image is null || await photos.AnyAsync( p => p.Active && p.MediaFileId == image.Id ) )
		{
			tempData[ "Error" ] = ImageRule;
			return;
		}

		var lastSort = await photos.Where( p => p.Active ).MaxAsync( p => (int?)p.Sort ) ?? 0;
		var itemName = ItemName( owner.List, image.FileName );
		var photo = await photos.FirstOrDefaultAsync( p => p.MediaFileId == image.Id );

		if ( photo is null )
		{
			photo = new Photo
			{
				MediaFileId = image.Id,
				List = owner.List,
				SiteId = owner.Site?.Id,
				PriceGroupId = owner.Group?.Id,
				Sort = lastSort + 1,
				Active = true
			};
			db.Photos.Add( photo );
			await db.SaveChangesAsync();
			ContentHistoryWriter.AddCreated( db, photo, PageTitle( owner.List ), itemName, changedBy, changedAt );
		}
		else
		{
			photo.Active = true;
			photo.Sort = lastSort + 1;
			ContentHistoryWriter.AddChanges( db, photo, PageTitle( owner.List ), itemName, changedBy, changedAt );
		}

		await db.SaveChangesAsync();

		tempData[ "Message" ] = $"Added {image.FileName} to {owner.Name}.";
	}

	/// <returns>False when the photo isn't on the list.</returns>
	public static async Task<bool> RemoveAsync( RtcDbContext db, Owner owner, int photoId, ITempDataDictionary tempData, string changedBy, DateTime changedAt )
	{
		var photo = await Entries( db, owner ).Include( p => p.MediaFile ).SingleOrDefaultAsync( p => p.Id == photoId && p.Active );

		if ( photo is null ) return false;

		var fileName = photo.MediaFile.FileName;
		photo.Active = false;
		ContentHistoryWriter.AddChanges( db, photo, PageTitle( owner.List ), ItemName( owner.List, fileName ), changedBy, changedAt, HistoryAction.Deleted );
		await db.SaveChangesAsync();

		tempData[ "Message" ] = $"Removed {fileName} from {owner.Name}. View History can restore it.";

		return true;
	}

	/// <param name="ids">Every shown photo's id, in the new order.</param>
	public static async Task<IActionResult> SortAsync( RtcDbContext db, Owner owner, int[] ids, ITempDataDictionary tempData )
	{
		var photos = await Entries( db, owner ).Where( p => p.Active ).ToListAsync();

		if ( !RowOrder.Apply( photos, ids, p => p.Id, ( p, sort ) => p.Sort = sort ) )
		{
			tempData[ "Error" ] = RowOrder.StaleMessage;
			return new ConflictResult();
		}

		await db.SaveChangesAsync();

		return new NoContentResult();
	}

	/// <summary>The list's entries, removed ones included.</summary>
	private static IQueryable<Photo> Entries( RtcDbContext db, Owner owner )
	{
		var list = owner.List;
		var siteId = owner.Site?.Id;
		var groupId = owner.Group?.Id;

		return db.Photos.Where( p => p.List == list && p.SiteId == siteId && p.PriceGroupId == groupId );
	}
}
