using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.PctGroups;

public sealed class GroupModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string AddHeading = "Add PCT Group";
	public const string EditHeading = "Edit PCT Group";
	public const string MembersRule = "Add at least 2 members.";

	[EditsTable( nameof( PctGroup ) )]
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
	public sealed record MemberRow( int Id, string Name, string? Email );

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	[BindProperty]
	public GroupInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	/// <summary>The group's members, in the order they were added.</summary>
	public IReadOnlyList<MemberRow> Members { get; private set; } = [];

	/// <summary>Active members who aren't guests or in the group yet, for Add a Member.</summary>
	public IReadOnlyList<MemberRow> Choices { get; private set; } = [];

	public string Heading => Id is null ? AddHeading : EditHeading;

	public string CrumbTitle => string.IsNullOrWhiteSpace( Input.Name ) ? Heading : Input.Name.Trim();

	public async Task<IActionResult> OnGetAsync()
	{
		var group = await LoadAsync();
		if ( Id is not null && group is null ) return NotFound();

		if ( group is not null )
		{
			Input = new GroupInput { Name = group.Name, DisplayName = group.DisplayName, MemberIds = [ .. group.MemberIds ] };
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

		// Members already in the group stay in it even if made inactive since.
		var kept = group?.MemberIds ?? [];
		var valid = await db.Members.Where( m => ids.Contains( m.Id ) && !m.IsGuest && ( m.Active || kept.Contains( m.Id ) ) ).Select( m => m.Id ).ToListAsync();
		Input.MemberIds = [ .. ids.Where( valid.Contains ) ];

		if ( name.Length > 0 && await db.PctGroups.AnyAsync( g => g.SiteId == siteId && !g.IsDeleted && g.Id != Id && g.Name == name ) )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Name )}", GroupInput.NameRule );
		}

		if ( Input.MemberIds.Count < 2 )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.MemberIds )}", MembersRule );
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
		group.MemberIds = Input.MemberIds;

		var changedBy = User.FindFirstValue( ClaimTypes.Email )!;

		if ( adding )
		{
			await db.SaveChangesAsync();
			ContentHistoryWriter.AddCreated( db, group, IndexModel.Title, group.Name, changedBy, ClubTime.Now( time ) );
		}
		else if ( !ContentHistoryWriter.AddChanges( db, group, IndexModel.Title, group.Name, changedBy, ClubTime.Now( time ) ) )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return RedirectToPage( "/Admin/PctGroups/Index", new { site = SiteCode } );
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = adding ? $"Added {group.Name}." : $"Saved {group.Name}.";

		return RedirectToPage( "/Admin/PctGroups/Index", new { site = SiteCode } );
	}

	private async Task<PctGroup?> LoadAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;

		return Id is null ? null : await db.PctGroups.SingleOrDefaultAsync( g => g.Id == Id && g.Site.Code == SiteCode && !g.IsDeleted );
	}

	private async Task LoadMembersAsync()
	{
		var ids = Input.MemberIds;
		var rows = await db.Members.AsNoTracking()
			.Where( m => ids.Contains( m.Id ) || ( m.Active && !m.IsGuest ) )
			.OrderBy( m => m.LastName ).ThenBy( m => m.FirstName )
			.Select( m => new MemberRow( m.Id, m.FirstName + " " + m.LastName, m.Email ) )
			.ToListAsync();

		var byId = rows.ToDictionary( r => r.Id );
		Members = [ .. ids.Where( byId.ContainsKey ).Select( id => byId[ id ] ) ];
		Choices = [ .. rows.Where( r => !ids.Contains( r.Id ) ) ];
	}
}
