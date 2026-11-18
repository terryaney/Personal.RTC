namespace Rtc.Web.Pages.Admin.Forms;

/// <summary>Converts between form values and stored values: money is dollars on the form and cents in the database.</summary>
public static class FormValues
{
	public static decimal? Dollars( int? cents ) => cents / 100m;

	public static int? Cents( decimal? dollars ) => dollars is null ? null : (int)Math.Round( dollars.Value * 100, MidpointRounding.AwayFromZero );

	/// <summary>Trimmed text with <c>\n</c> line breaks; null when blank.</summary>
	public static string? Text( string? value ) => string.IsNullOrWhiteSpace( value ) ? null : value.Trim().ReplaceLineEndings( "\n" );
}
