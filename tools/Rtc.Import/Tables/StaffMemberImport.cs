using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Rtc.Import.Report;

namespace Rtc.Import.Tables;

/// <summary>Until production (Terry, 2026-12-21): each staff person in the site's production settings who isn't already a member, by email or by name, gets an Indoor Individual and Outdoor Adult membership.</summary>
public static class StaffMemberImport
{
	public static async Task ImportAsync( string path, RtcDbContext db, ImportReport report, CancellationToken cancellationToken )
	{
		var table = report.Table( "Staff members (production settings)", null, "Name", "Result" );
		if ( !File.Exists( path ) )
		{
			table.Row( "(none)", "Staff settings file not found, so no staff were added" );
			return;
		}

		List<( string Name, string? Email )> staff;
		try
		{
			using var json = JsonDocument.Parse( await File.ReadAllTextAsync( path, cancellationToken ), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true } );
			staff = [];
			if ( json.RootElement.TryGetProperty( "Rtc", out var rtc ) && rtc.TryGetProperty( "Staff", out var list ) && list.ValueKind == JsonValueKind.Array )
			{
				foreach ( var entry in list.EnumerateArray() )
				{
					string? Text( string key ) => entry.TryGetProperty( key, out var v ) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace( v.GetString() ) ? v.GetString()!.Trim() : null;
					if ( Text( "Name" ) is { } name ) staff.Add( ( name, Text( "Email" ) ) );
				}
			}
		}
		catch ( JsonException )
		{
			table.Row( "(none)", "Staff settings file could not be read, so no staff were added" );
			return;
		}

		var dues = await db.MembershipDues.Include( d => d.Site )
			.Where( d => d.Site.Code == "indoor" && d.Label == "Individual" || d.Site.Code == "outdoor" && d.Label == "Adult" )
			.ToListAsync( cancellationToken );
		if ( dues.Count != 2 ) throw new InvalidOperationException( "Staff memberships need the Indoor Individual and Outdoor Adult dues." );

		var existing = await db.Members.Select( m => new { m.FirstName, m.LastName, m.Email } ).ToListAsync( cancellationToken );
		var emails = existing.Where( m => m.Email != null ).Select( m => m.Email! ).ToHashSet( StringComparer.OrdinalIgnoreCase );
		var names = existing.Select( m => Normalize( $"{m.FirstName} {m.LastName}" ) ).ToHashSet();
		var now = ClubTime.Now( TimeProvider.System );

		foreach ( var (name, email) in staff )
		{
			var parts = name.Split( ' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );
			if ( parts.Length < 2 )
			{
				table.Row( name, "Skipped: needs a first and last name" );
				continue;
			}

			if ( email is not null && emails.Contains( email ) || names.Contains( Normalize( name ) ) )
			{
				table.Row( name, "Skipped: already a member" );
				continue;
			}

			var member = new Member { FirstName = parts[ 0 ], LastName = parts[ 1 ], Email = email, CreatedAt = now };
			db.Members.Add( member );
			foreach ( var due in dues )
			{
				db.Memberships.Add( new Membership { Member = member, SiteId = due.SiteId, MembershipDueId = due.Id, CreatedAt = now, UpdatedAt = now } );
			}
			if ( email is not null ) emails.Add( email );
			names.Add( Normalize( name ) );
			table.Row( name, "Added: Indoor Individual, Outdoor Adult" );
		}

		await db.SaveChangesAsync( cancellationToken );
	}

	private static string Normalize( string name ) => string.Join( ' ', name.Split( ' ', StringSplitOptions.RemoveEmptyEntries ) ).ToUpperInvariant();
}
