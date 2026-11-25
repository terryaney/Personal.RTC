using System.Globalization;

namespace Rtc.Web.Pages.Admin;

/// <summary>A box to drop or browse for files, rendered by <c>_FileDrop</c>; its script checks type, size and count before the page sends anything.</summary>
/// <param name="Id">Unique on the page; the script's <c>data-filedrop</c> value.</param>
/// <param name="Extensions">Accepted file extensions without the dot, e.g. "json".</param>
/// <param name="MaxMegabytes">The largest file accepted, per file.</param>
/// <param name="TypesText">The limits line's file types, e.g. "JPEG, PNG, WebP"; null lists <paramref name="Extensions"/>.</param>
public sealed record FileDrop( string Id, string Title, string Text, IReadOnlyList<string> Extensions, int MaxMegabytes, int MaxFiles = 1, string? TypesText = null )
{
	public string Accept => string.Join( ",", Extensions.Select( e => $".{e}" ) );

	public long MaxBytes => MaxMegabytes * 1024L * 1024L;

	public string Limits => string.Join( " · ",
		TypesText ?? string.Join( ", ", Extensions.Select( e => e.ToUpperInvariant() ) ),
		MaxFiles == 1 ? $"Up to {MaxMegabytes} MB" : $"Up to {MaxMegabytes} MB each",
		MaxFiles == 1 ? "1 file" : $"Up to {MaxFiles.ToString( CultureInfo.InvariantCulture )} files"
	);
}
