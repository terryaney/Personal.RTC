using System.Text;
using Microsoft.EntityFrameworkCore;
using Rtc.Import.Report;

namespace Rtc.Import.Tables;

/// <summary>
/// The member list for the Members and Sample imports (RTC-07 Import mapping): <c>InitialImportData/members.csv</c>, one row per person with each site's membership.
/// The sample file holds made-up members; the club's real list replaces it in the same shape.
/// </summary>
public static class MemberCsvImport
{
	public static readonly string[] Columns =
	[
		"Member ID", "First Name", "Last Name", "Email", "Phone",
		"Indoor Membership", "Indoor No Charge", "Indoor Primary Member ID",
		"Outdoor Membership", "Outdoor No Charge", "Outdoor Primary Member ID"
	];

	private sealed record SiteCells( string Code, string Membership, string NoCharge, string Primary );

	private sealed record Row( int Line, string Id, string First, string Last, string? Email, string? Phone, SiteCells[] Sites );

	/// <summary>Throws unless <paramref name="path"/> starts with <see cref="Columns"/>, so a wrong file stops the import before the database is replaced.</summary>
	public static void CheckHeader( string path )
	{
		var lines = Read( File.ReadAllText( path ) );
		if ( lines.Count == 0 || !lines[ 0 ].Select( h => h.Trim() ).SequenceEqual( Columns, StringComparer.OrdinalIgnoreCase ) )
		{
			throw new InvalidOperationException( $"{path} must start with this header row: {string.Join( ",", Columns )}" );
		}
	}

	/// <summary>Adds every row's member and memberships; a row whose email is already a member's (Terry's own test members) is left out. Any problem stops the import, listing every one.</summary>
	public static async Task<IReadOnlyList<SeededMember>> ImportAsync( string path, RtcDbContext db, ImportReport report, CancellationToken cancellationToken )
	{
		CheckHeader( path );
		var lines = Read( await File.ReadAllTextAsync( path, cancellationToken ) );

		string? Text( string value ) => string.IsNullOrWhiteSpace( value ) ? null : value.Trim();
		var rows = lines.Skip( 1 ).Select( ( cells, i ) => ( cells, line: i + 2 ) )
			.Where( r => r.cells.Any( c => c.Trim() != "" ) )
			.Select( r =>
			{
				var c = r.cells.Concat( Enumerable.Repeat( "", Columns.Length ) ).Take( Columns.Length ).Select( v => v.Trim() ).ToArray();
				return new Row( r.line, c[ 0 ], c[ 1 ], c[ 2 ], Text( c[ 3 ] ), Text( c[ 4 ] ),
					[ new( "indoor", c[ 5 ], c[ 6 ], c[ 7 ] ), new( "outdoor", c[ 8 ], c[ 9 ], c[ 10 ] ) ] );
			} )
			.ToList();

		var dues = await db.MembershipDues.Include( d => d.Site ).ToListAsync( cancellationToken );
		var taken = ( await db.Members.Where( m => m.Email != null ).Select( m => m.Email! ).ToListAsync( cancellationToken ) ).ToHashSet( StringComparer.OrdinalIgnoreCase );
		var byId = rows.GroupBy( r => r.Id, StringComparer.OrdinalIgnoreCase ).ToDictionary( g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase );
		var problems = new List<string>();

		MembershipDue? DueOf( Row row, SiteCells site ) => site.Membership == "" ? null
			: dues.SingleOrDefault( d => d.Site.Code == site.Code && d.Label.Equals( site.Membership, StringComparison.OrdinalIgnoreCase ) );

		foreach ( var row in rows )
		{
			void Problem( string text ) => problems.Add( $"Line {row.Line}: {text}" );

			if ( row.Id == "" ) Problem( "Member ID is empty." );
			else if ( rows.Count( r => r.Id.Equals( row.Id, StringComparison.OrdinalIgnoreCase ) ) > 1 ) Problem( $"Member ID {row.Id} is used more than once." );
			if ( row.First == "" || row.Last == "" ) Problem( "First Name and Last Name are both needed." );
			if ( row.Email is { } email && rows.Count( r => email.Equals( r.Email, StringComparison.OrdinalIgnoreCase ) ) > 1 ) Problem( $"Email {email} is used more than once." );

			foreach ( var site in row.Sites )
			{
				var name = site.Code == "indoor" ? "Indoor" : "Outdoor";
				var due = DueOf( row, site );
				if ( site.Membership != "" && due is null )
				{
					Problem( $"{name} Membership '{site.Membership}' isn't one of the {name} dues ({string.Join( ", ", dues.Where( d => d.Site.Code == site.Code ).Select( d => d.Label ) )})." );
				}
				if ( site.NoCharge.ToLowerInvariant() is not ( "" or "yes" or "no" ) )
				{
					Problem( $"{name} No Charge must be Yes, No or empty." );
				}
				if ( site.Membership == "" && ( site.Primary != "" || site.NoCharge.Equals( "yes", StringComparison.OrdinalIgnoreCase ) ) )
				{
					Problem( $"{name} No Charge and Primary Member ID need an {name} Membership." );
				}
				if ( site.Primary == "" || due is null ) continue;

				if ( !due.CoversHousehold ) Problem( $"{name} Primary Member ID is only for a household membership; {due.Label} isn't one." );
				else if ( !byId.TryGetValue( site.Primary, out var primary ) ) Problem( $"{name} Primary Member ID {site.Primary} isn't a Member ID in the file." );
				else
				{
					var theirs = primary.Sites.Single( s => s.Code == site.Code );
					if ( theirs.Primary != "" || DueOf( primary, theirs ) != due ) Problem( $"{name} Primary Member ID {site.Primary} must be that household's primary, on the same {due.Label} membership with no primary of their own." );
				}
			}
		}

		if ( problems.Count > 0 )
		{
			throw new InvalidOperationException( $"{path} has {problems.Count} problem(s), so no members were imported:{Environment.NewLine}{string.Join( Environment.NewLine, problems )}" );
		}

		var now = ClubTime.Now( TimeProvider.System );
		var table = report.Table( "Member (members.csv)", rows.Count, "Member ID", "Name", "Email", "Indoor", "Outdoor" );
		var members = new Dictionary<Row, Member>();
		foreach ( var row in rows )
		{
			if ( row.Email is { } email && taken.Contains( email ) )
			{
				table.Row( row.Id, $"{row.First} {row.Last}", email, "Already a member: left out", "" );
				continue;
			}

			var member = new Member { FirstName = row.First, LastName = row.Last, Email = row.Email, Phone = row.Phone, CreatedAt = now };
			db.Members.Add( member );
			members[ row ] = member;
		}

		var seeded = new List<SeededMember>();
		foreach ( var (row, member) in members )
		{
			var labels = new List<string>();
			foreach ( var site in row.Sites )
			{
				if ( DueOf( row, site ) is not { } due )
				{
					labels.Add( "Guest" );
					continue;
				}

				var primary = site.Primary == "" ? null : members.GetValueOrDefault( byId[ site.Primary ] );
				var noCharge = site.NoCharge.Equals( "yes", StringComparison.OrdinalIgnoreCase );
				db.Memberships.Add( new Membership
				{
					Member = member, SiteId = due.SiteId, MembershipDueId = due.Id, NoCharge = noCharge,
					IsPrimary = due.CoversHousehold && site.Primary == "", PrimaryMember = primary, CreatedAt = now, UpdatedAt = now
				} );
				labels.Add( $"{due.Label}{( noCharge ? ", No Charge" : "" )}{( primary is null ? "" : $", in {primary.FirstName} {primary.LastName}'s household" )}" );
			}

			var guest = row.Sites.All( s => DueOf( row, s ) is null );
			seeded.Add( new SeededMember( member, Bookings: 0, guest, row.Sites.Any( s => s.NoCharge.Equals( "yes", StringComparison.OrdinalIgnoreCase ) ) ) );
			table.Row( row.Id, $"{row.First} {row.Last}", row.Email, labels[ 0 ], labels[ 1 ] );
		}

		await db.SaveChangesAsync( cancellationToken );
		return seeded;
	}

	/// <returns>The file's rows of cells: comma separated, a quoted cell may hold commas, line breaks and doubled quotes.</returns>
	private static List<List<string>> Read( string text )
	{
		var rows = new List<List<string>>();
		var row = new List<string>();
		var cell = new StringBuilder();
		var quoted = false;

		for ( var i = 0; i < text.Length; i++ )
		{
			var c = text[ i ];
			if ( quoted )
			{
				if ( c == '"' && i + 1 < text.Length && text[ i + 1 ] == '"' ) { cell.Append( '"' ); i++; }
				else if ( c == '"' ) quoted = false;
				else cell.Append( c );
			}
			else if ( c == '"' ) quoted = true;
			else if ( c == ',' ) { row.Add( cell.ToString() ); cell.Clear(); }
			else if ( c is '\r' or '\n' )
			{
				if ( c == '\r' && i + 1 < text.Length && text[ i + 1 ] == '\n' ) i++;
				row.Add( cell.ToString() );
				cell.Clear();
				rows.Add( row );
				row = [];
			}
			else if ( c != '\uFEFF' || i > 0 ) cell.Append( c );
		}

		if ( cell.Length > 0 || row.Count > 0 )
		{
			row.Add( cell.ToString() );
			rows.Add( row );
		}

		return rows;
	}
}
