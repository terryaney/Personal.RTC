using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.Media;

/// <summary>A Crop set on a page that picks a photo, saved on the photo itself with the image's own History card.</summary>
public static class MediaCrop
{
	/// <summary>Sets the image's focus; the caller saves, then passes the returned id to <see cref="BrochureDrafts.SyncMediaFilesAsync"/>.</summary>
	/// <returns>The image's id when its focus changed; null otherwise, or with no image.</returns>
	public static async Task<int?> SetAsync( RtcDbContext db, int? imageId, int? focus, string changedBy, DateTime changedAt )
	{
		if ( imageId is null ) return null;

		var image = await db.MediaFiles.SingleOrDefaultAsync( m => m.Id == imageId && !m.IsDeleted );

		if ( image is null || image.Focus == focus ) return null;

		image.Focus = focus;
		ContentHistoryWriter.AddChanges( db, image, IndexModel.Title, image.FileName, changedBy, changedAt );

		return image.Id;
	}
}
