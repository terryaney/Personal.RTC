namespace Rtc.Web.Pages.Admin;

/// <summary>A button in the page bar, before Usage and View History; <paramref name="DisabledNote"/> disables it and is its tooltip.</summary>
public sealed record ActionButton( string Label, string? Url, string Icon, bool Primary = true, string? DisabledNote = null );
