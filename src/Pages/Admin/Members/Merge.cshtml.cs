using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;

namespace Rtc.Web.Pages.Admin.Members;

public sealed class MergeModel( RtcDbContext db ) : PageModel
{
	[BindProperty( SupportsGet = true )]
	public int Id { get; set; }
	[BindProperty( SupportsGet = true )]
	public string? ReturnUrl { get; set; }
	[BindProperty, Required, Display( Name = "Merge Into" ), Rule( "Choose a member." )]
	public int? MemberId { get; set; }
	public string GuestName { get; private set; } = "";
	public DateTime GuestCreatedAt { get; private set; }
	public IReadOnlyList<Member> Choices { get; private set; } = [];
	public string BackUrl => MemberModel.BackUrlFor( Url, ReturnUrl );

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is null ) return NotFound();
		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		await using var transaction = await db.Database.BeginTransactionAsync();
		var guest = await LoadAsync();
		if ( guest is null ) return NotFound();

		var target = Choices.SingleOrDefault( m => m.Id == MemberId );
		if ( target is null ) ModelState.AddModelError( nameof( MemberId ), "Choose a member." );
		if ( target is not null && await db.BookingPlayers.AnyAsync( p => p.MemberId == guest.Id && db.BookingPlayers.Any( other => other.BookingId == p.BookingId && other.MemberId == target.Id ) ) )
		{
			ModelState.AddModelError( "", "Both people appear on the same booking. Review those bookings before merging so no visit, payment or fee is lost." );
		}
		if ( await db.Memberships.AnyAsync( m => m.PrimaryMemberId == guest.Id ) )
		{
			ModelState.AddModelError( "", "This guest is still linked as a household primary. Correct those memberships before merging." );
		}
		var groupRows = await db.PctGroupMembers.Include( m => m.PctGroup ).Where( m => m.MemberId == guest.Id ).ToListAsync();
		if ( target is not null )
		{
			var sites = await db.Memberships.Where( m => m.MemberId == target.Id ).Select( m => m.SiteId ).ToListAsync();
			if ( groupRows.Any( m => !m.PctGroup.IsDeleted && !sites.Contains( m.PctGroup.SiteId ) ) )
			{
				ModelState.AddModelError( "", "The selected member needs membership at every site where this guest still belongs to a PCT group." );
			}
		}
		if ( !ModelState.IsValid ) return Page();

		await db.BookingPlayers.Where( p => p.MemberId == guest.Id ).ExecuteUpdateAsync( set => set.SetProperty( p => p.MemberId, target!.Id ) );
		await db.BookingPlayers.Where( p => p.PaidByMemberId == guest.Id ).ExecuteUpdateAsync( set => set.SetProperty( p => p.PaidByMemberId, target!.Id ) );
		await db.StringingEntries.Where( s => s.MemberId == guest.Id ).ExecuteUpdateAsync( set => set.SetProperty( s => s.MemberId, target!.Id ) );
		await db.Bookings.Where( b => b.CreatedByMemberId == guest.Id ).ExecuteUpdateAsync( set => set.SetProperty( b => b.CreatedByMemberId, target!.Id ) );
		await db.Members.Where( m => m.MergedIntoMemberId == guest.Id ).ExecuteUpdateAsync( set => set.SetProperty( m => m.MergedIntoMemberId, target!.Id ) );
		var targetGroups = await db.PctGroupMembers.Where( m => m.MemberId == target!.Id ).Select( m => m.PctGroupId ).ToListAsync();
		foreach ( var row in groupRows )
		{
			if ( targetGroups.Contains( row.PctGroupId ) ) db.PctGroupMembers.Remove( row );
			else row.MemberId = target!.Id;
		}
		if ( guest.CreatedAt < target!.CreatedAt ) target.CreatedAt = guest.CreatedAt;
		db.Members.Remove( guest );
		await db.SaveChangesAsync();
		await transaction.CommitAsync();
		TempData[ "Message" ] = $"Merged {GuestName} into {target!.FirstName} {target.LastName} and permanently deleted the duplicate guest. Booking names, fees and payments were kept.";
		return LocalRedirect( BackUrl );
	}

	private async Task<Member?> LoadAsync()
	{
		var guest = await Guests( db.Members ).SingleOrDefaultAsync( m => m.Id == Id );
		if ( guest is null ) return null;
		GuestName = $"{guest.FirstName} {guest.LastName}";
		GuestCreatedAt = guest.CreatedAt;
		Choices = await db.Members.Where( m => m.Id != Id && m.Memberships.Any() && m.MergedIntoMemberId == null ).OrderBy( m => m.LastName ).ThenBy( m => m.FirstName ).ToListAsync();
		return guest;
	}

	public static IQueryable<Member> Guests( IQueryable<Member> members ) => members.Where( m => !m.Memberships.Any() && m.MergedIntoMemberId == null );
}
