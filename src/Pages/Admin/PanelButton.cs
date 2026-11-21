namespace Rtc.Web.Pages.Admin;

/// <summary>A button that opens one pane of the layout's side panel, rendered by <c>_PanelButton</c>.</summary>
/// <param name="Pane">The pane's <c>data-panel-pane</c> id.</param>
/// <param name="Icon">The <c>_AdminIcons</c> symbol id.</param>
/// <param name="Badge">A count shown after the label, e.g. "2/4"; null for none.</param>
/// <param name="Primary">The sub-nav's outline primary style; otherwise the outline secondary of the Text heading's row.</param>
public sealed record PanelButton( string Pane, string Label, string Icon, string? Badge = null, bool Primary = false )
{
	public static readonly PanelButton DataValues = new( "values", "Data Values", "admin-i-values" );

	public static readonly PanelButton Formatting = new( "formatting", "Formatting Examples", "admin-i-format" );

	public static PanelButton Usage( DataKeyUsage usage ) => new( UsagePane, "Usage", "admin-i-usage", usage.Cards.Count.ToString( System.Globalization.CultureInfo.InvariantCulture ), true );

	public const string UsagePane = "usage";

	/// <summary>The key a page sets to its <see cref="DataKeyUsage"/> so the layout adds the Usage button and pane.</summary>
	public const string UsageViewData = "Usage";
}
