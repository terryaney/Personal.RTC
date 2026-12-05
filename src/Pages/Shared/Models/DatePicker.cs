namespace Rtc.Web.Pages.Shared;

public sealed record DatePicker( string Id, DateOnly Selected, DateOnly Today, DateOnly FirstDate, DateOnly LastDate, string DateUrl, bool OmitToday = false );
