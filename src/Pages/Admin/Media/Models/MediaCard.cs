using Microsoft.AspNetCore.Mvc;

namespace Rtc.Web.Pages.Admin.Media;

/// <summary>One image in a folder's or a gallery's grid, rendered by <c>_MediaCard</c>.</summary>
/// <param name="Thumb">The 600px copy's URL.</param>
/// <param name="IsNew">Just uploaded on this page.</param>
/// <param name="NotUsed">No image field or photo list shows it; never set in a gallery, which shows its own images.</param>
/// <param name="DeleteRefusal">Why Delete is refused (a brochure draft is open); null when it can be deleted.</param>
/// <param name="DeleteUrl">The grid page's Delete handler, which returns to the grid's search and page.</param>
/// <param name="Sortable">The card has a grip for the gallery's drag order.</param>
/// <param name="Focus">The image's <see cref="MediaFile.Focus"/>.</param>
public sealed record MediaCard(
	int Id, string FileName, string? Caption, string Thumb, string EditUrl, bool IsNew, bool NotUsed, string? DeleteRefusal, string DeleteConfirm,
	ConfirmList? DeleteList, string DeleteUrl, bool Sortable = false, int? Focus = null )
{
	public static MediaCard From( MediaFile image, IReadOnlyCollection<MediaUses.Use> uses, IUrlHelper url, bool isNew, string deleteUrl, bool draftOpen, bool inGallery = false, bool sortable = false )
	{
		var ( refusal, confirm, list ) = MediaUses.DeleteText( image.FileName, uses, draftOpen );

		return new(
			image.Id, image.FileName, image.Caption, url.Content( $"~/{image.ThumbPath ?? image.FilePath}" ),
			url.Page( "/Admin/Media/Image", new { site = AdminSite.Club, id = image.Id } )!,
			isNew, !inGallery && uses.Count == 0, refusal, confirm, list, deleteUrl, sortable, image.Focus
		);
	}
}
