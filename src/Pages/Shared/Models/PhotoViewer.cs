namespace Rtc.Web.Pages.Shared;

/// <summary>The photo viewer's galleries (<c>Shared/Public/_PhotoViewer</c>); a button with <c>data-photo-viewer="{Key}"</c> and <c>data-index</c> opens one.</summary>
public sealed record PhotoViewer( IReadOnlyList<PhotoViewer.Gallery> Galleries )
{
	/// <param name="Url">App-relative ("~/media/…").</param>
	/// <param name="ThumbUrl">The 600px copy, else <paramref name="Url"/>.</param>
	/// <param name="Focus">The photo's <see cref="MediaFile.Focus"/>.</param>
	public sealed record Photo( string Url, string ThumbUrl, string? Caption, int? Focus = null );

	/// <param name="Title">The viewer's heading: "Rochester City Championships, 2025".</param>
	public sealed record Gallery( string Key, string Title, IReadOnlyList<Photo> Photos );

	/// <summary>A photo button that opens <paramref name="Gallery"/> at <paramref name="Index"/>; <c>Shared/Public/_PhotoShot</c>.</summary>
	/// <param name="More">Photos past the ones shown, as "+N" over this one; 0 for none.</param>
	public sealed record Shot( string Gallery, int Index, int Count, Photo Photo, int More = 0 );
}
