using Microsoft.AspNetCore.Mvc;

namespace Rtc.Web.Pages.Admin.Media;

/// <summary>One image in a folder's grid, rendered by <c>_MediaCard</c>.</summary>
/// <param name="Thumb">The 600px copy's URL.</param>
/// <param name="IsNew">Just uploaded on this page.</param>
/// <param name="NotUsed">No image field or photo list shows it.</param>
/// <param name="DeleteRefusal">Why Delete is refused, when an image field uses it; null when it can be deleted.</param>
/// <param name="Show">The grid's Show value, search and page, which Delete returns to.</param>
public sealed record MediaCard(
	int Id, string FileName, string? Caption, string Thumb, string EditUrl, bool IsNew, bool NotUsed, string? DeleteRefusal, string DeleteConfirm,
	string Show, string? Query, int PageNumber )
{
	public static MediaCard From( MediaFile image, IReadOnlyCollection<MediaUses.Use> uses, IUrlHelper url, bool isNew, string show, string? query, int pageNumber )
	{
		var ( refusal, confirm ) = MediaUses.DeleteText( image.FileName, uses );

		return new(
			image.Id, image.FileName, image.Caption, url.Content( $"~/{image.ThumbPath ?? image.FilePath}" ),
			url.Page( "/Admin/Media/Image", new { site = AdminSite.Club, id = image.Id } )!,
			isNew, uses.Count == 0, refusal, confirm, show, query, pageNumber
		);
	}
}
