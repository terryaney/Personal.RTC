namespace Rtc.Web.Pages.Admin.History;

/// <summary>Marks an Input class as a form that edits <paramref name="table"/>; History labels that table's columns with its fields' labels.</summary>
[AttributeUsage( AttributeTargets.Class )]
public sealed class EditsTableAttribute( string table ) : Attribute
{
	public string Table { get; } = table;
}
