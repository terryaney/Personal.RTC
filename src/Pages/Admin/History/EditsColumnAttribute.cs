namespace Rtc.Web.Pages.Admin.History;

/// <summary>The column an Input property edits, when its name differs from the column's (<c>Hourly</c> edits <c>HourlyCents</c>).</summary>
[AttributeUsage( AttributeTargets.Property )]
public sealed class EditsColumnAttribute( string column ) : Attribute
{
	public string Column { get; } = column;
}
