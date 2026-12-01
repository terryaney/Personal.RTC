namespace Rtc.Web.Pages.Admin.Seasons;

/// <summary><c>_OutsideHoursTable</c>'s model: an exception's or a season's bookings outside open hours. The page it renders on must have Cancel and CancelAll handlers.</summary>
/// <param name="Owner">"exception" or "season", for the wording.</param>
/// <param name="JustSaved">The page reopened after a save left new bookings outside open hours.</param>
public sealed record OutsideTable( IReadOnlyList<OutsideHours.Row> Rows, string SiteCode, string Owner, bool JustSaved );
