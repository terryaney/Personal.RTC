using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;

namespace Rtc.Web.Pages.Admin.Members;

public sealed class MergeModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	[BindProperty( SupportsGet = true )]
	public int Id { get; set; }
	[BindProperty( SupportsGet = true )]
	public string? ReturnUrl { get; set; }
	[BindProperty, Required, Display( Name = "Merge Into" ), Rule( "Choose a member." )]
	public int? MemberId { get; set; }
	public string GuestName { get; private set; } = "";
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
		var groups = ( await db.PctGroups.ToListAsync() ).Where( g => g.MemberIds.Contains( guest.Id ) ).ToList();
		if ( target is not null )
		{
			var sites = await db.Memberships.Where( m => m.MemberId == target.Id ).Select( m => m.SiteId ).ToListAsync();
			if ( groups.Any( g => !g.IsDeleted && !sites.Contains( g.SiteId ) ) )
			{
				ModelState.AddModelError( "", "The selected member needs membership at every site where this guest still belongs to a PCT group." );
			}
		}
		if ( !ModelState.IsValid ) return Page();

		var who = User.FindFirstValue( ClaimTypes.Email )!;
		var now = ClubTime.Now( time );
		await db.BookingPlayers.Where( p => p.MemberId == guest.Id ).ExecuteUpdateAsync( set => set.SetProperty( p => p.MemberId, target!.Id ) );
		await db.Members.Where( m => m.MergedIntoMemberId == guest.Id ).ExecuteUpdateAsync( set => set.SetProperty( m => m.MergedIntoMemberId, target!.Id ) );
		foreach ( var group in groups )
		{
			group.MemberIds = [ .. group.MemberIds.Select( id => id == guest.Id ? target!.Id : id ).Distinct() ];
			History.ContentHistoryWriter.AddChanges( db, group, PctGroups.IndexModel.Title, group.Name, who, now );
		}
		MemberEdits.Record( db, guest, MemberEdits.Snapshot( guest, [] ),
			new() { ["Merged Into"] = $"{target!.FirstName} {target.LastName} (#{target.Id})" }, who, now, deleting: true );
		MemberEdits.Record( db, target, new() { ["Merged Guest"] = null }, new() { ["Merged Guest"] = $"{GuestName} (#{guest.Id})" }, who, now );
		db.Members.Remove( guest );
		await db.SaveChangesAsync();
		await transaction.CommitAsync();
		TempData[ "Message" ] = $"Merged {GuestName} into {target.FirstName} {target.LastName} and permanently deleted the duplicate guest. Booking names, fees and payments were kept.";
		return LocalRedirect( BackUrl );
	}

	private async Task<Member?> LoadAsync()
	{
		var guest = await Guests( db.Members ).SingleOrDefaultAsync( m => m.Id == Id );
		if ( guest is null ) return null;
		GuestName = $"{guest.FirstName} {guest.LastName}";
		Choices = await db.Members.Where( m => m.Id != Id && m.Memberships.Any() && m.MergedIntoMemberId == null ).OrderBy( m => m.LastName ).ThenBy( m => m.FirstName ).ToListAsync();
		return guest;
	}

	public static IQueryable<Member> Guests( IQueryable<Member> members ) => members.Where( m => !m.Memberships.Any() && m.MergedIntoMemberId == null );
}
