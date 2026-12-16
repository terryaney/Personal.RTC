namespace Rtc.Import;

/// <summary>What the import adds after the club data: made-up members and bookings, every Indoor program scheduled for the season, or nothing.</summary>
public enum ImportData { None, Sample, Programs }

public sealed class ImportOptions
{
	public const string SectionName = "Import";

	public string SourcePath { get; set; } = "";
	public string DocumentsPath { get; set; } = "";
	public string PagesPath { get; set; } = "";
	public string ImagesPath { get; set; } = "";
	public string EventPhotosPath { get; set; } = "";
	public string WhatsNewPhotosPath { get; set; } = "";
	/// <summary>Terry's event flyers, for What's New items that promote an event.</summary>
	public string FlyersPath { get; set; } = "";
	/// <summary>Stock pro photos (the silhouettes), each added to the Pros media folder.</summary>
	public string ProPhotosPath { get; set; } = "";
	/// <summary>The approved court availability prototype, whose <c>memberData</c> block holds the made-up members; read only when <see cref="Data"/> is Sample.</summary>
	public string MembersPath { get; set; } = "";
	public ImportData Data { get; set; }

	/// <summary>Makes each relative path absolute from <paramref name="root"/>, the repository's folder, so a fresh clone imports from its own <c>.vscode</c>.</summary>
	public void ResolveFrom( string root )
	{
		string Full( string path ) => path == "" || Path.IsPathRooted( path ) ? path : Path.GetFullPath( Path.Combine( root, path ) );

		SourcePath = Full( SourcePath );
		DocumentsPath = Full( DocumentsPath );
		PagesPath = Full( PagesPath );
		ImagesPath = Full( ImagesPath );
		EventPhotosPath = Full( EventPhotosPath );
		WhatsNewPhotosPath = Full( WhatsNewPhotosPath );
		FlyersPath = Full( FlyersPath );
		ProPhotosPath = Full( ProPhotosPath );
		MembersPath = Full( MembersPath );
	}

	/// <returns>The nearest folder above <paramref name="from"/> holding both <c>.vscode</c> and <c>tools</c>; <paramref name="from"/> when none does.</returns>
	public static string RepositoryRoot( string from )
	{
		for ( var dir = new DirectoryInfo( from ); dir is not null; dir = dir.Parent )
		{
			if ( Directory.Exists( Path.Combine( dir.FullName, ".vscode" ) ) && Directory.Exists( Path.Combine( dir.FullName, "tools" ) ) ) return dir.FullName;
		}

		return from;
	}
}
