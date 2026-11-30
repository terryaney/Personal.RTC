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

	/// <summary>One list: a site's Hero, SitePage or Shop list, a built-in service group's, a What's New update's, or the club's Home list, which has none of them.</summary>
	/// <param name="UpdateId">The update whose images the list holds; 0 for one being added, which owns no rows yet.</param>
	public sealed record Owner( PhotoList List, Site? Site = null, PriceGroup? Group = null, int? UpdateId = null )
	{
		public string Heading => List switch
		{
			PhotoList.Home => "At the Club Carousel",
			PhotoList.Hero => "Hero Photos",
			PhotoList.SitePage => "Site Page Photos",
			PhotoList.Shop => "Shop Photos",
			PhotoList.Update => "Images",
			_ => "Photos"
		};

		public string Description => List switch
		{
			PhotoList.Home => "The At the Club carousel on the home page, in this order.",
			PhotoList.Hero => $"The home page's background photo while the {Site!.Name} is in season, picked at random on each visit. With one photo here, it always shows.",
			PhotoList.SitePage => $"The carousel on the {Site!.Name} page, in this order.",
			PhotoList.Shop => $"The carousel on the {Site!.Name} Pro Shop page, in this order.",
			PhotoList.Update => "The card shows the first; tapping it opens all of them full size, in this order.",
			_ => $"The {Group!.Name} page shows none, one image, or a carousel from two, in this order."
		};

		/// <summary>Ends the Remove confirm: "{file} will no longer show {Where}."</summary>
		public string Where => List switch
		{
			PhotoList.Home => "in the home page's At the Club carousel",
			PhotoList.Hero => $"as the {Site!.Name}'s hero photo",
			PhotoList.SitePage => $"on the {Site!.Name} page",
			PhotoList.Shop => $"on the {Site!.Name} Pro Shop page",
			PhotoList.Update => "on this update",
			_ => $"on the {Group!.Name} page"
		};

		/// <summary>The list in messages: "Added {file} to {Name}."</summary>
		public string Name => List switch
		{
			PhotoList.Home => "the At the Club carousel",
			PhotoList.Service => $"the {Group!.Name} photos",
			PhotoList.Update => "the update's images",
			_ => Heading
		};

		/// <summary>The folder the picker opens on and Upload New files into.</summary>
		public string FolderCode => List switch
		{
			PhotoList.Home => MediaFolder.MiscCode,
			PhotoList.Update => MediaFolder.FlyersCode,
			PhotoList.Hero or PhotoList.SitePage => Site!.Code,
			_ => MediaFolder.ProShopCode
		};
	}

	/// <param name="Thumb">The image's path under the web root for the list, its 600px copy when there is one.</param>
	/// <param name="Focus">The image's <see cref="MediaFile.Focus"/>.</param>
	public sealed record Row( int Id, string FileName, string? Caption, string Thumb, int? Focus = null );

	/// <param name="Route">The page's route values plus <c>list</c>, which the list's forms and drag order post with.</param>
	public sealed record View( Owner Owner, IReadOnlyList<Row> Rows, ImagePicker Picker, IDictionary<string, string> Route );

	/// <summary>A list held in its page's form and saved with the form's Save (<c>_PhotoListField</c>), in place of the AddPhoto, RemovePhoto and SortPhotos handlers.</summary>
	/// <param name="Name">The form field each row posts its image's id as, in order.</param>
	/// <param name="Rows">Each row's <see cref="Row.Id"/> is its image's id.</param>
	public sealed record Field( Owner Owner, string Name, IReadOnlyList<Row> Rows, ImagePicker Picker );

	/// <returns>The admin page that edits a list, which its History cards name.</returns>
	public static string PageTitle( PhotoList list ) => list switch
	{
		PhotoList.Home => HomePage.IndexModel.Title,
		PhotoList.Hero or PhotoList.SitePage => SiteDetails.IndexModel.Title,
		PhotoList.Update => WhatsNew.IndexModel.Title,
		_ => ProShop.IndexModel.Title
	};

	/// <returns>A photo's History card title; it names the list where its page shows another list's cards too.</returns>
	public static string ItemName( PhotoList list, string fileName ) => list switch
	{
		PhotoList.Hero => $"Hero Photo: {fileName}",
		PhotoList.SitePage => $"Site Page Photo: {fileName}",
		PhotoList.Shop => $"Shop Photo: {fileName}",
		PhotoList.Update => $"Image: {fileName}",
		_ => $"Photo: {fileName}"
	};

	/// <returns>The saved list's image ids, in order; none for an update being added.</returns>
	public static async Task<List<int>> ImageIdsAsync( RtcDbContext db, Owner owner ) =>
		await Entries( db, owner ).AsNoTracking().Where( p => p.Active ).OrderBy( p => p.Sort ).ThenBy( p => p.Id ).Select( p => p.MediaFileId ).ToListAsync();

	/// <param name="ids">The form's image ids, in order; ones not in the library are left out (<see cref="RefusedAsync"/> reports them).</param>
	/// <param name="name">The form field the rows post as.</param>
	public static async Task<Field> LoadFieldAsync( MediaLibrary media, Owner owner, string name, IReadOnlyList<int> ids )
	{
		var rows = new List<Row>();

		foreach ( var id in ids.Distinct() )
		{
			if ( await media.FindAsync( id ) is { } image )
			{
				rows.Add( new( image.Id, image.FileName, image.Caption, image.ThumbPath, image.Focus ) );
			}
		}

		var picker = await ImagePicker.LoadAsync( media, $"{name}Pick", null, owner.FolderCode, owner.FolderCode, addSelected: true, id: $"{name.Replace( '.', '_' )}_Pick" );

		return new( owner, name, rows, picker );
	}

	/// <returns>True when an id is repeated or isn't an image in the library.</returns>
	public static async Task<bool> RefusedAsync( MediaLibrary media, IReadOnlyList<int> ids )
	{
		if ( ids.Distinct().Count() != ids.Count ) return true;

		foreach ( var id in ids )
		{
			if ( !await media.ExistsAsync( id ) ) return true;
		}

		return false;
	}

	/// <summary>Makes the saved list match a form's: images taken off are removed and ones put on are added (each with its History card, as on a list saved at once), then every row takes its form order.</summary>
	/// <param name="owner">Its owner row must be saved, so new rows can point at it.</param>
	/// <returns>True when an image was added or removed, or the order changed.</returns>
	public static async Task<bool> SyncAsync( RtcDbContext db, Owner owner, IReadOnlyList<int> ids, string changedBy, DateTime changedAt )
	{
		var photos = await Entries( db, owner ).Include( p => p.MediaFile ).ToListAsync();
		var before = photos.Where( p => p.Active ).OrderBy( p => p.Sort ).ThenBy( p => p.Id ).Select( p => p.MediaFileId ).ToList();
		if ( before.SequenceEqual( ids ) ) return false;

		foreach ( var photo in photos.Where( p => p.Active && !ids.Contains( p.MediaFileId ) ) )
		{
			photo.Active = false;
			ContentHistoryWriter.AddChanges( db, photo, PageTitle( owner.List ), ItemName( owner.List, photo.MediaFile.FileName ), changedBy, changedAt, HistoryAction.Deleted );
		}

		var added = new List<Photo>();

		for ( var i = 0; i < ids.Count; i++ )
		{
			var photo = photos.FirstOrDefault( p => p.MediaFileId == ids[ i ] );

			if ( photo is null )
			{
				photo = new Photo { MediaFileId = ids[ i ], List = owner.List, SiteId = owner.Site?.Id, PriceGroupId = owner.Group?.Id, UpdateId = owner.UpdateId, Active = true };
				db.Photos.Add( photo );
				added.Add( photo );
			}
			else if ( !photo.Active )
			{
				photo.Active = true;
				ContentHistoryWriter.AddChanges( db, photo, PageTitle( owner.List ), ItemName( owner.List, photo.MediaFile.FileName ), changedBy, changedAt );
			}

			photo.Sort = i + 1;
		}

		await db.SaveChangesAsync();

		if ( added.Count > 0 )
		{
			var names = await db.MediaFiles.Where( m => ids.Contains( m.Id ) ).ToDictionaryAsync( m => m.Id, m => m.FileName );

			foreach ( var photo in added )
			{
				ContentHistoryWriter.AddCreated( db, photo, PageTitle( owner.List ), ItemName( owner.List, names[ photo.MediaFileId ] ), changedBy, changedAt );
			}

			await db.SaveChangesAsync();
		}

		return true;
	}

	/// <param name="route">The page's own route values, e.g. its site and id.</param>
	public static async Task<View> LoadAsync( RtcDbContext db, MediaLibrary media, Owner owner, IReadOnlyDictionary<string, string> route )
	{
		var rows = await Entries( db, owner ).AsNoTracking()
			.Where( p => p.Active )
			.OrderBy( p => p.Sort ).ThenBy( p => p.Id )
			.Select( p => new Row( p.Id, p.MediaFile.FileName, p.MediaFile.Caption, p.MediaFile.ThumbPath ?? p.MediaFile.FilePath, p.MediaFile.Focus ) )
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
		var updateId = owner.UpdateId;

		return db.Photos.Where( p => p.List == list && p.SiteId == siteId && p.PriceGroupId == groupId && p.UpdateId == updateId );
	}
}
