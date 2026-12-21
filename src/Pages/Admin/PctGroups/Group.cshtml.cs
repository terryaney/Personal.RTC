using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;

namespace Rtc.Web.Pages.Admin.PctGroups;

public sealed class GroupModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string AddHeading = "Add PCT Group";
	public const string EditHeading = "Edit PCT Group";

	public sealed class GroupInput
	{
		public const string NameRule = "Enter 1 to 100 characters, not used by another PCT group here.";

		[Required, StringLength( 100 ), Rule( NameRule ), Display( Name = "Group Name" )]
		public string Name { get; set; } = "";

		[Display( Name = "Display Name in Bookings" )]
		public bool DisplayName { get; set; }

		[Display( Name = "Members" )]
		public List<int> MemberIds { get; set; } = [];
	}

	/// <param name="Email">Shown under the name; null when the member has none.</param>
	/// <param name="NoMembership">No membership at this site, so the group can't be saved with them in it.</param>
	public sealed record MemberRow( int Id, string Name, string? Email, bool NoMembership = false );

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	[BindProperty]
	public GroupInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	public string SiteName => SiteCode == AdminSite.Indoor ? "Indoor" : "Outdoor";

	/// <summary>The group's members, in the order they were added.</summary>
	public IReadOnlyList<MemberRow> Members { get; private set; } = [];

	public IReadOnlyList<MemberRow> Choices { get; private set; } = [];

	/// <param name="Time">"7pm-8:30pm".</param>
	/// <param name="Courts">"Court 1, 2".</param>
	/// <param name="Path">Court Availability on that date, app-relative.</param>
	public sealed record UpcomingRow( DateOnly Date, string Time, string Courts, string Path );

	/// <summary>The group's bookings that haven't ended, soonest first.</summary>
	public IReadOnlyList<UpcomingRow> Upcoming { get; private set; } = [];

	public string Heading => Id is null ? AddHeading : EditHeading;

	public string CrumbTitle => string.IsNullOrWhiteSpace( Input.Name ) ? Heading : Input.Name.Trim();

	public async Task<IActionResult> OnGetAsync()
	{
		var group = await LoadAsync();
		if ( Id is not null && group is null ) return NotFound();

		if ( group is not null )
		{
			Input = new GroupInput { Name = group.Name, DisplayName = group.DisplayName, MemberIds = [ .. group.Members.OrderBy( m => m.Id ).Select( m => m.MemberId ) ] };
		}

		await LoadMembersAsync();

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var group = await LoadAsync();
		if ( Id is not null && group is null ) return NotFound();

		var siteId = await db.Sites.Where( s => s.Code == SiteCode ).Select( s => s.Id ).SingleAsync();
		var name = Input.Name?.Trim() ?? "";
		var ids = Input.MemberIds.Distinct().ToList();

		Input.MemberIds = ids;

		var people = await db.Members.AsNoTracking().Where( m => ids.Contains( m.Id ) && m.MergedIntoMemberId == null )
			.Select( m => new { m.Id, Name = m.FirstName + " " + m.LastName, Member = m.Memberships.Any( s => s.SiteId == siteId ) } ).ToListAsync();
		if ( people.Count != ids.Count ) return BadRequest();
		var without = people.Where( p => !p.Member ).Select( p => p.Name ).Order().ToList();

		if ( name.Length > 0 && await db.PctGroups.AnyAsync( g => g.SiteId == siteId && !g.IsDeleted && g.Id != Id && g.Name == name ) )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Name )}", GroupInput.NameRule );
		}

		if ( without.Count > 0 )
		{
			var who = without.Count == 1 ? without[ 0 ] : $"{string.Join( ", ", without.Take( without.Count - 1 ) )} and {without[ ^1 ]}";
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.MemberIds )}", $"You cannot save '{name}' because {who} {( without.Count == 1 ? "has" : "have" )} no {SiteName} membership. Remove them from the group or give them a membership, then try again." );
		}

		if ( !ModelState.IsValid )
		{
			await LoadMembersAsync();
			return Page();
		}

		var adding = group is null;

		if ( group is null )
		{
			group = new PctGroup { SiteId = siteId, Name = "" };
			db.PctGroups.Add( group );
		}

		group.Name = name;
		group.DisplayName = Input.DisplayName;
		foreach ( var removed in group.Members.Where( m => !Input.MemberIds.Contains( m.MemberId ) ).ToList() )
		{
			db.PctGroupMembers.Remove( removed );
		}

		foreach ( var added in Input.MemberIds.Where( id => group.Members.All( m => m.MemberId != id ) ) )
		{
			group.Members.Add( new PctGroupMember { MemberId = added } );
		}

		if ( adding )
		{
			await db.SaveChangesAsync();
		}
		else if ( !SaveChanges.Any( db ) )
		{
			TempData[ "Message" ] = SaveChanges.NothingChanged;
			return RedirectToPage( "/Admin/PctGroups/Index", new { site = SiteCode } );
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = adding ? $"Added {group.Name}." : $"Saved {group.Name}.";

		return RedirectToPage( "/Admin/PctGroups/Index", new { site = SiteCode } );
	}

	private async Task<PctGroup?> LoadAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;

		return Id is null ? null : await db.PctGroups.Include( g => g.Members ).SingleOrDefaultAsync( g => g.Id == Id && g.Site.Code == SiteCode && !g.IsDeleted );
	}

	private async Task LoadMembersAsync()
	{
		var ids = Input.MemberIds;
		var rows = await db.Members.AsNoTracking()
			.Where( m => m.MergedIntoMemberId == null && ( ids.Contains( m.Id ) || m.Memberships.Any( s => s.Site.Code == SiteCode ) ) )
			.OrderBy( m => m.LastName ).ThenBy( m => m.FirstName )
			.Select( m => new MemberRow( m.Id, m.FirstName + " " + m.LastName, m.Email, !m.Memberships.Any( s => s.Site.Code == SiteCode ) ) )
			.ToListAsync();

		var byId = rows.ToDictionary( r => r.Id );
		Members = [ .. ids.Where( byId.ContainsKey ).Select( id => byId[ id ] ) ];
		Choices = [ .. rows.Where( r => !ids.Contains( r.Id ) && !r.NoMembership ) ];

		if ( Id is null ) return;

		var now = ClubTime.Now( time );
		var today = DateOnly.FromDateTime( now );
		var clock = TimeOnly.FromDateTime( now );
		var bookings = await db.Bookings.AsNoTracking()
			.Where( b => b.PctGroupId == Id && !b.MovedInside && ( b.Date > today || b.Date == today && b.End > clock ) )
			.OrderBy( b => b.Date ).ThenBy( b => b.Start )
			.Select( b => new { b.Date, b.Start, b.End, Courts = b.Segments.Select( s => s.Court.Number ).ToList() } )
			.ToListAsync();

		Upcoming = [ .. bookings.Select( b => new UpcomingRow( b.Date,
			Courts.OpenTimes.Range( b.Start.Hour * 60 + b.Start.Minute, b.End.Hour * 60 + b.End.Minute ),
			$"Court {string.Join( ", ", b.Courts.Distinct().Order() )}",
			Courts.WeekStrip.Path( SiteCode, b.Date, today ) ) ) ];
	}
}
