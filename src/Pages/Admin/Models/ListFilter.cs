namespace Rtc.Web.Pages.Admin;

public sealed record ListFilter( string Label, string Value, IReadOnlyList<(string Value, string Label)> Choices, string? Query, string ClearUrl, IReadOnlyList<(string Name, string Value)>? Fields = null );
