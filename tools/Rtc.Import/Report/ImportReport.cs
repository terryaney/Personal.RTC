using System.Globalization;
using System.Text;

namespace Rtc.Import.Report;

public sealed class ImportReport( string sourcePath, string databasePath )
{
	private readonly List<TableReport> tables = [];

	/// <param name="sourceRows">Rows read from the source; null for a table the importer seeds.</param>
	public TableReport Table( string name, int? sourceRows, params string[] columns )
	{
		var table = new TableReport( name, sourceRows, columns );
		tables.Add( table );
		return table;
	}

	public string ToMarkdown()
	{
		var md = new StringBuilder();
		md.AppendLine( "# RTC import report" );
		md.AppendLine();
		md.AppendLine( $"- Run: {DateTime.Now.ToString( "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture )}" );
		md.AppendLine( $"- Source: `{sourcePath}`" );
		md.AppendLine( $"- Database: `{databasePath}` (dropped and recreated)" );
		md.AppendLine();
		md.AppendLine( "## Summary" );
		md.AppendLine();
		md.AppendLine( "| Table | Source rows | Imported | Moved | Guesses | Not parsed |" );
		md.AppendLine( "|---|---:|---:|---:|---:|---:|" );
		foreach ( var t in tables )
		{
			md.AppendLine( $"| {t.Name} | {t.SourceRows?.ToString( CultureInfo.InvariantCulture ) ?? "seeded"} | {t.Rows.Count} | {t.MovedValues.Count} | {t.Guesses.Count} | {t.NotParsedValues.Count} |" );
		}

		foreach ( var t in tables )
		{
			t.AppendMarkdown( md );
		}

		return md.ToString();
	}
}

public sealed class TableReport( string name, int? sourceRows, string[] columns )
{
	public string Name => name;
	public int? SourceRows => sourceRows;
	public List<string[]> Rows { get; } = [];
	public List<(string Where, string Value, string To)> MovedValues { get; } = [];
	public List<(string Where, string Value, string Guess)> Guesses { get; } = [];
	public List<(string Where, string Value, string Reason)> NotParsedValues { get; } = [];

	public void Row( params object?[] values ) =>
		Rows.Add( [ .. values.Select( v => Convert.ToString( v, CultureInfo.InvariantCulture ) ?? "" ) ] );

	/// <summary>A source value stored somewhere other than a row of this table.</summary>
	public void Moved( string where, string value, string to ) => MovedValues.Add( ( where, value, to ) );

	public void Guess( string where, string value, string guess ) => Guesses.Add( ( where, value, guess ) );

	public void NotParsed( string where, string value, string reason ) => NotParsedValues.Add( ( where, value, reason ) );

	internal void AppendMarkdown( StringBuilder md )
	{
		md.AppendLine();
		md.AppendLine( $"## {name}" );
		md.AppendLine();
		md.AppendLine( $"| {string.Join( " | ", columns )} |" );
		md.AppendLine( $"|{string.Concat( Enumerable.Repeat( "---|", columns.Length ) )}" );
		foreach ( var row in Rows )
		{
			md.AppendLine( $"| {string.Join( " | ", row.Select( Cell ) )} |" );
		}

		AppendList( md, "Moved", MovedValues.Select( m => $"{m.Where} `{Cell( m.Value )}` → {m.To}" ) );
		AppendList( md, "Guesses (flagged)", Guesses.Select( g => $"{g.Where} `{Cell( g.Value )}` → {g.Guess}" ) );
		AppendList( md, "Not parsed (flagged)", NotParsedValues.Select( n => $"{n.Where} `{Cell( n.Value )}`: {n.Reason}" ) );
	}

	private static void AppendList( StringBuilder md, string heading, IEnumerable<string> items )
	{
		md.AppendLine();
		md.AppendLine( $"### {heading}" );
		md.AppendLine();
		var any = false;
		foreach ( var item in items )
		{
			md.AppendLine( $"- {item}" );
			any = true;
		}
		if ( !any )
		{
			md.AppendLine( "None." );
		}
	}

	private static string Cell( string value ) =>
		value.Replace( "|", "\\|" ).Replace( "<", "&lt;" ).Replace( "\r\n", "<br>" ).Replace( "\n", "<br>" );
}
