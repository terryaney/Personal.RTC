namespace Rtc.Import;

/// <summary>What the import adds after the club data, each adding to the next: Programs (the program snapshot, IBM and staff as members), Members (plus members.csv), Sample (plus sample PCT groups, bookings and staff hours); None adds nothing.</summary>
public enum ImportData { None, Sample, Members, Programs }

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
	public ImportData Data { get; set; }
	/// <summary>The hand-scheduled programs and program bookings (<see cref="Tables.ProgramSnapshot"/>); needed by every <see cref="Data"/> but None.</summary>
	public string ProgramSnapshotPath { get; set; } = "";
	/// <summary>The member list (<see cref="Tables.MemberCsvImport"/>); needed when <see cref="Data"/> is Members or Sample.</summary>
	public string MembersCsvPath { get; set; } = "";

	/// <summary>The site's production settings file, whose <c>Rtc:Staff</c> list is added as members by every <see cref="Data"/> but None; may be missing.</summary>
	public string StaffSettingsPath { get; set; } = "";

	public bool ImportsPrograms => Data is ImportData.Programs or ImportData.Members or ImportData.Sample;
	public bool ImportsMembers => Data is ImportData.Members or ImportData.Sample;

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
		ProgramSnapshotPath = Full( ProgramSnapshotPath );
		MembersCsvPath = Full( MembersCsvPath );
		StaffSettingsPath = Full( StaffSettingsPath );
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
