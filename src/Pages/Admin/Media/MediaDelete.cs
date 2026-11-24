using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.Media;

public static class MediaDelete
{
	/// <summary>Soft-deletes the image and takes it off every photo list, each with its History card, then copies the change into open drafts.</summary>
	/// <returns>Why it wasn't deleted, when an image field uses it; null once deleted.</returns>
	public static async Task<string?> DeleteAsync( RtcDbContext db, BrochureDrafts drafts, MediaFile image, IEnumerable<MediaUses.Use> uses, string changedBy, DateTime changedAt )
	{
		if ( MediaUses.DeleteText( image.FileName, uses ).Refusal is { } refusal ) return refusal;

		image.IsDeleted = true;
		ContentHistoryWriter.AddChanges( db, image, IndexModel.Title, image.FileName, changedBy, changedAt, HistoryAction.Deleted );

		foreach ( var photo in await db.Photos.Include( p => p.PriceGroup ).Where( p => p.MediaFileId == image.Id && p.Active ).ToListAsync() )
		{
			photo.Active = false;
			ContentHistoryWriter.AddChanges( db, photo, PhotoLists.PageTitle( photo.List ), PhotoLists.ItemName( photo.List, image.FileName ), changedBy, changedAt, HistoryAction.Deleted );
		}

		await db.SaveChangesAsync();
		await drafts.SyncMediaFilesAsync( [ image.Id ] );

		return null;
	}
}
