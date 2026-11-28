using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Rtc.Web.Pages.Admin.Forms;

namespace Rtc.Web.Pages.Admin.History;

/// <summary>History's name for a column: the current label of the form field that edits it, so a renamed label shows on old saves too.</summary>
public static class HistoryLabels
{
	private static readonly Lazy<( Dictionary<( string Table, string Column ), string> Labels, HashSet<( string Table, string Column )> Markdown )> columns = new( Build );

	private static readonly Dictionary<string, string> sharedColumns = new()
	{
		[ "Bytes" ] = "Size",
		[ "EventOccurrenceId" ] = "Event",
		[ "FileName" ] = "File Name",
		[ "FilePath" ] = "File",
		[ "IsDeleted" ] = "Deleted",
		[ "Sort" ] = "Order",
		[ "ThumbPath" ] = "Thumbnail",
		[ "UploadedAt" ] = "Uploaded",
		[ "UploadedBy" ] = "Uploaded By"
	};

	/// <returns>The field's label, or the column's code name when no form edits it.</returns>
	public static string For( string table, string column ) =>
		columns.Value.Labels.GetValueOrDefault( ( table, column ) ) ?? sharedColumns.GetValueOrDefault( column ) ?? column;

	public static bool IsMarkdown( string table, string column ) => columns.Value.Markdown.Contains( ( table, column ) );

	private static ( Dictionary<( string Table, string Column ), string> Labels, HashSet<( string Table, string Column )> Markdown ) Build()
	{
		var labels = new Dictionary<( string Table, string Column ), string>();
		var markdown = new HashSet<( string Table, string Column )>();

		foreach ( var type in typeof( HistoryLabels ).Assembly.GetTypes() )
		{
			if ( type.GetCustomAttribute<EditsTableAttribute>() is not { } edits ) continue;

			foreach ( var property in type.GetProperties() )
			{
				var column = property.GetCustomAttribute<EditsColumnAttribute>()?.Column ?? property.Name;
				var label = property.GetCustomAttribute<SummaryLabelAttribute>()?.Label
					?? property.GetCustomAttribute<DisplayAttribute>()?.Name
					?? property.Name;

				labels[ ( edits.Table, column ) ] = label;

				if ( property.GetCustomAttribute<MarkdownAttribute>() is not null )
				{
					markdown.Add( ( edits.Table, column ) );
				}
			}
		}

		return ( labels, markdown );
	}
}
