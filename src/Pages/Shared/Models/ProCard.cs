namespace Rtc.Web.Pages.Shared;

/// <summary>A teaching pro as a portrait (<c>Shared/Public/_ProGrid</c>) or a row on Our Pros (<c>_ProRows</c>).</summary>
/// <param name="Path">The pro's page, app-relative.</param>
/// <param name="PhotoUrl">App-relative; null with no photo.</param>
/// <param name="Line">The role, else "Since 2002"; null with neither.</param>
/// <param name="IsCurrent">The pro whose page this is: marked and unlinked.</param>
/// <param name="PhotoFocus">The photo's <see cref="MediaFile.Focus"/>.</param>
public sealed record ProCard( string Name, string Path, string? PhotoUrl, string? Line, bool IsCurrent = false, int? PhotoFocus = null );
