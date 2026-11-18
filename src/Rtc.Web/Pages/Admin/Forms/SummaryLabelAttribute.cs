namespace Rtc.Web.Pages.Admin.Forms;

/// <summary>The field's name in the error summary when its label alone is ambiguous on the page, e.g. "Promotional Rates: Court Time".</summary>
[AttributeUsage( AttributeTargets.Property )]
public sealed class SummaryLabelAttribute( string label ) : Attribute
{
	public string Label { get; } = label;
}
