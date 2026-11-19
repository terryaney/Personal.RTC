using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Rtc.Web.Pages.Admin.Forms;

namespace Rtc.Web.Pages.Admin.History;

/// <summary>History's name for a column: the current label of the form field that edits it, so a renamed label shows on old saves too.</summary>
public static class HistoryLabels
{
	private static readonly Lazy<Dictionary<( string Table, string Column ), string>> labels = new( Build );

	private static readonly Dictionary<string, string> sharedColumns = new()
	{
		[ "IsDeleted" ] = "Deleted",
		[ "Sort" ] = "Order"
	};

	/// <returns>The field's label, or the column's code name when no form edits it.</returns>
	public static string For( string table, string column ) =>
		labels.Value.GetValueOrDefault( ( table, column ) ) ?? sharedColumns.GetValueOrDefault( column ) ?? column;

	private static Dictionary<( string Table, string Column ), string> Build()
	{
		var result = new Dictionary<( string Table, string Column ), string>();

		foreach ( var type in typeof( HistoryLabels ).Assembly.GetTypes() )
		{
			if ( type.GetCustomAttribute<EditsTableAttribute>() is not { } edits ) continue;

			foreach ( var property in type.GetProperties() )
			{
				var column = property.GetCustomAttribute<EditsColumnAttribute>()?.Column ?? property.Name;
				var label = property.GetCustomAttribute<SummaryLabelAttribute>()?.Label
					?? property.GetCustomAttribute<DisplayAttribute>()?.Name
					?? property.Name;

				result[ ( edits.Table, column ) ] = label;
			}
		}

		return result;
	}
}
