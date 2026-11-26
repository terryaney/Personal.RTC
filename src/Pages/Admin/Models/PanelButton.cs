namespace Rtc.Web.Pages.Admin;

/// <summary>A button that opens one pane of the layout's side panel, rendered by <c>_PanelButton</c>.</summary>
/// <param name="Pane">The pane's <c>data-panel-pane</c> id.</param>
/// <param name="Icon">The <c>_AdminIcons</c> symbol id.</param>
/// <param name="Badge">A count shown after the label, e.g. "2/4"; null for none.</param>
/// <param name="Primary">Outline primary, as the sub-nav and a text box's heading row use; otherwise outline secondary.</param>
public sealed record PanelButton( string Pane, string Label, string Icon, string? Badge = null, bool Primary = false )
{
	public static readonly PanelButton DataValues = new( "values", "Data Values", "admin-i-values", Primary: true );

	public static readonly PanelButton Formatting = new( "formatting", "Formatting", "admin-i-format", Primary: true );

	public static PanelButton Usage( DataKeyUsage usage ) => new( UsagePane, "Usage", "admin-i-usage", usage.Cards.Count.ToString( System.Globalization.CultureInfo.InvariantCulture ), true );

	public const string UsagePane = "usage";

	/// <summary>The key a page sets to its <see cref="DataKeyUsage"/> so the layout adds the Usage button and pane.</summary>
	public const string UsageViewData = "Usage";
}
