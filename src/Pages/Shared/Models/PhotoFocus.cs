namespace Rtc.Web.Pages.Shared;

/// <summary>A photo's <see cref="MediaFile.Focus"/>: where every cropped view of it sits.</summary>
public static class PhotoFocus
{
	public static readonly IReadOnlyList<(int Value, string Text)> Steps = [ ( 0, "Top" ), ( 25, "Upper" ), ( 50, "Middle" ), ( 75, "Lower" ), ( 100, "Bottom" ) ];

	public static bool IsStep( int? focus ) => focus is null || Steps.Any( s => s.Value == focus );

	/// <returns>A cropped img's style; null keeps its stylesheet's position.</returns>
	public static string? Style( int? focus ) => focus is { } top ? $"object-position: 50% {top}%" : null;

	/// <returns>The CSS position, e.g. "50% 25%"; null for none set.</returns>
	public static string? Position( int? focus ) => focus is { } top ? $"50% {top}%" : null;
}
