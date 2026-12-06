using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Media;

public static class MediaDelete
{
	/// <summary>Deletes the image and its files; the database removes its photo-list entries and clears the image fields that use it.</summary>
	/// <returns>Why it wasn't deleted, while a brochure draft is open; null once deleted.</returns>
	public static async Task<string?> DeleteAsync( RtcDbContext db, BrochureDrafts drafts, MediaUploads uploads, MediaFile image )
	{
		if ( drafts.AnyOpen() ) return BrochureDrafts.DeleteOffMessage;

		db.MediaFiles.Remove( image );
		await db.SaveChangesAsync();
		uploads.DeleteFiles( image );

		return null;
	}

	/// <summary>Deletes each image as a card's Delete would.</summary>
	/// <param name="total">How many images the batch named, some perhaps already deleted.</param>
	public static async Task<IndexModel.BatchResult> BatchAsync( RtcDbContext db, BrochureDrafts drafts, MediaUploads uploads, IReadOnlyList<MediaFile> images, int total )
	{
		var issues = new List<string>();

		foreach ( var image in images )
		{
			if ( await DeleteAsync( db, drafts, uploads, image ) is { } refusal )
			{
				issues.Add( $"{image.FileName}: {refusal}" );
			}
		}

		return new( images.Count - issues.Count, total, issues );
	}
}
