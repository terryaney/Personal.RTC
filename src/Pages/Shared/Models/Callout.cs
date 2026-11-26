namespace Rtc.Web.Pages.Shared;

/// <summary>A green callout (<c>Shared/Public/_Callout</c>), such as Please Take Note.</summary>
/// <param name="BodyHtml">Rendered staff text.</param>
public sealed record Callout( string Title, string BodyHtml );
