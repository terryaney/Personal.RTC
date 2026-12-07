using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Courts;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Members;

public sealed class MemberModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public sealed class MemberInput
	{
		[Required, StringLength( 100 ), Rule( "Enter a first name of 1 to 100 characters." ), Display( Name = "First Name" )]
		public string FirstName { get; set; } = "";
		[Required, StringLength( 100 ), Rule( "Enter a last name of 1 to 100 characters." ), Display( Name = "Last Name" )]
		public string LastName { get; set; } = "";
		[EmailAddress, StringLength( 254 ), Rule( "Enter a valid email address, or leave it blank." )]
		public string? Email { get; set; }
		[StringLength( 50 ), Rule( "Enter up to 50 characters, or leave it blank." )]
		public string? Phone { get; set; }
		[Display( Name = "Display My Name on Reservations" )]
		public bool DisplayMyName { get; set; }
		public List<MembershipInput> Memberships { get; set; } = [ new(), new() ];
	}

	public sealed class MembershipInput
	{
		public const int ThisPerson = 0;

		[Display( Name = "Member" )]
		public bool IsMember { get; set; }
		[Display( Name = "Membership Type" )]
		public int? DueId { get; set; }
		[Display( Name = "No Charge" )]
		public bool NoCharge { get; set; }
		[Display( Name = "Primary Member" )]
		public int? PrimaryMemberId { get; set; }
	}

	public sealed record Primary( int MemberId, int DueId, string Name );
	public sealed record HouseholdMember( int MemberId, string Name, string? Email, string? Phone, DateOnly? LastVisit );
	public sealed record SiteLine( int SiteId, string Name, IReadOnlyList<MembershipDue> Dues, IReadOnlyList<Primary> Primaries, IReadOnlyList<HouseholdMember> Household );
	public sealed record ActivityPage( int MemberId, IReadOnlyList<Booking> Bookings, int Total, ListPaging Paging, DateTime Now );

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }
	[BindProperty( SupportsGet = true )]
	public string? ReturnUrl { get; set; }
	[BindProperty]
	public MemberInput Input { get; set; } = new();
	[BindProperty]
	public bool? FullMembership { get; set; }
	[BindProperty]
	public string? ConfirmHouseholdChanges { get; set; }
	[BindProperty]
	public string? ConfirmDuplicate { get; set; }
	public string? HouseholdWarning { get; private set; }
	public string? DuplicateWarning { get; private set; }
	public string? DuplicateToken { get; private set; }
	public string? ConfirmationToken { get; private set; }
	public IReadOnlyList<SiteLine> Sites { get; private set; } = [];
	public string Heading => Id is null ? "Add Member" : $"{Input.FirstName} {Input.LastName}".Trim();
	public string BackUrl => BackUrlFor( Url, ReturnUrl );

	public static string BackUrlFor( IUrlHelper url, string? returnUrl )
	{
		var list = url.Page( "/Admin/Members/Index", new { site = AdminSite.Club } )!;
		var audit = url.Page( "/Admin/Reports/GuestAudit", new { site = AdminSite.Club } )!;
		return returnUrl is not null && url.IsLocalUrl( returnUrl )
			&& new[] { list, audit }.Any( page => returnUrl == page || returnUrl.StartsWith( page + "?", StringComparison.Ordinal ) ) ? returnUrl : list;
	}

	public async Task<IActionResult> OnGetAsync()
	{
		FullMembership = PresentationSettings.FullMembership( HttpContext );
		var member = await LoadAsync();
		if ( Id is not null && member is null ) return NotFound();

		await LoadChoicesAsync( member );
		if ( member is not null )
		{
			Input = new MemberInput
			{
				FirstName = member.FirstName, LastName = member.LastName, Email = member.Email, Phone = member.Phone,
				DisplayMyName = member.DisplayMyName,
				Memberships = [ .. Sites.Select( s =>
				{
					var membership = member.Memberships.SingleOrDefault( m => m.SiteId == s.SiteId );
					return new MembershipInput { IsMember = membership is not null, DueId = membership?.MembershipDueId, NoCharge = membership?.NoCharge == true, PrimaryMemberId = membership?.IsPrimary == true ? MembershipInput.ThisPerson : membership?.PrimaryMemberId };
				} ) ]
			};
		}

		return Page();
	}

	public async Task<IActionResult> OnGetActivityAsync( int activityPage = 1 )
	{
		Response.Headers.CacheControl = "no-store";
		if ( !ModelState.IsValid || Id is null || activityPage < 1 ) return BadRequest();
		if ( !await db.Members.AnyAsync( m => m.Id == Id && m.MergedIntoMemberId == null ) ) return NotFound();

		var query = db.Bookings.AsNoTracking().Where( b => b.Players.Any( p => p.MemberId == Id ) );
		var total = await query.CountAsync();
		var pages = Math.Max( 1, (int)Math.Ceiling( total / 25d ) );
		if ( activityPage > pages ) return NotFound();
		var bookings = await query.OrderByDescending( b => b.Date ).ThenByDescending( b => b.Start ).ThenByDescending( b => b.Id )
			.Skip( ( activityPage - 1 ) * 25 ).Take( 25 )
			.Include( b => b.Site )
			.Include( b => b.Segments ).ThenInclude( s => s.Court )
			.Include( b => b.Players ).ThenInclude( p => p.Member )
			.AsSplitQuery().ToListAsync();

		string PageUrl( int page ) => Url.Page( "/Admin/Members/Member", "Activity", new { site = AdminSite.Club, id = Id, activityPage = page } )!;
		var paging = new ListPaging( activityPage, pages, activityPage > 1 ? PageUrl( activityPage - 1 ) : null, activityPage < pages ? PageUrl( activityPage + 1 ) : null );
		return Partial( "_Activity", new ActivityPage( Id.Value, bookings, total, paging, ClubTime.Now( time ) ) );
	}

	public async Task<IActionResult> OnPostAsync()
	{
		// The posted mode prevents another tab's cookie change from reinterpreting this form.
		if ( FullMembership is null ) return BadRequest( "Reload the member page before saving." );
		await using var transaction = await db.Database.BeginTransactionAsync();
		var member = await LoadAsync();
		if ( Id is not null && member is null ) return NotFound();

		await LoadChoicesAsync( member );
		if ( Input.Memberships.Count != Sites.Count ) return BadRequest();

		var dependents = member is null ? [] : await db.Memberships.Where( m => m.PrimaryMemberId == member.Id )
			.Include( m => m.Member ).ThenInclude( m => m.Memberships ).ThenInclude( m => m.PrimaryMember ).AsSplitQuery().ToListAsync();
		var detached = new List<Data.Membership>();
		var warnings = new List<string>();
		var pctSites = member is null ? [] : await db.PctGroups.Where( g => !g.IsDeleted && g.Members.Any( m => m.MemberId == member.Id ) ).Select( g => g.SiteId ).ToListAsync();
		for ( var i = 0; i < Sites.Count; i++ )
		{
			var line = Input.Memberships[ i ];
			var site = Sites[ i ];
			var key = $"Input.Memberships[{i}]";
			if ( FullMembership != true )
			{
				var existing = member?.Memberships.SingleOrDefault( m => m.SiteId == site.SiteId );
				var defaultLabel = site.Name == "Indoor" ? "Individual" : "Adult";
				line.DueId = !line.IsMember ? null : existing?.MembershipDueId
					?? site.Dues.SingleOrDefault( d => !d.CoversHousehold && d.Label == defaultLabel )?.Id;
				line.PrimaryMemberId = !line.IsMember ? null : existing?.IsPrimary == true ? MembershipInput.ThisPerson : existing?.PrimaryMemberId;
				line.NoCharge = line.IsMember && line.NoCharge;
				ModelState.Remove( $"{key}.DueId" );
				ModelState.Remove( $"{key}.PrimaryMemberId" );
				if ( line.IsMember && line.DueId is null )
				{
					ModelState.AddModelError( $"{key}.IsMember", $"An active, non-household {defaultLabel} membership type is required for {site.Name}." );
				}
			}
			var due = site.Dues.SingleOrDefault( d => d.Id == line.DueId );
			if ( line.DueId is not null && due is null ) ModelState.AddModelError( $"{key}.DueId", "Choose a membership for this site." );
			if ( FullMembership == true && due?.CoversHousehold == true )
			{
				if ( line.PrimaryMemberId != MembershipInput.ThisPerson && !site.Primaries.Any( p => p.MemberId == line.PrimaryMemberId && p.DueId == line.DueId ) )
				{
					ModelState.AddModelError( $"{key}.PrimaryMemberId", "Choose a primary with this household membership, or choose This Person Is the Primary." );
				}
			}
			else if ( FullMembership == true && line.PrimaryMemberId is not null )
			{
				ModelState.AddModelError( $"{key}.PrimaryMemberId", "Choose a household membership before selecting a primary." );
			}
			var household = dependents.Where( m => m.SiteId == site.SiteId ).ToList();
			if ( household.Count > 0 && ( line.PrimaryMemberId != MembershipInput.ThisPerson || due?.CoversHousehold != true || household.Any( m => m.MembershipDueId != line.DueId ) ) )
			{
				detached.AddRange( household );
				warnings.Add( $"{site.Name}: {string.Join( ", ", household.Select( m => $"{m.Member.FirstName} {m.Member.LastName}" ) )}." );
			}
			if ( member is not null && line.DueId is null && pctSites.Contains( site.SiteId ) )
			{
				ModelState.AddModelError( $"{key}.{( FullMembership == true ? "DueId" : "IsMember" )}", $"Remove this person from their {site.Name} PCT groups before changing them to a guest at this site." );
			}
		}
		if ( !ModelState.IsValid ) return Page();
		if ( member is null )
		{
			var first = Input.FirstName.Trim();
			var last = Input.LastName.Trim();
			var duplicate = await db.Members.AsNoTracking().Where( m => m.MergedIntoMemberId == null
				&& m.LastName == last && m.FirstName == first )
				.OrderBy( m => m.Id ).FirstOrDefaultAsync();
			var duplicateToken = Convert.ToHexString( SHA256.HashData( Encoding.UTF8.GetBytes( $"{first}|{last}".ToLowerInvariant() ) ) );
			if ( duplicate is not null && ConfirmDuplicate != duplicateToken )
			{
				DuplicateToken = duplicateToken;
				DuplicateWarning = DuplicateMessage( $"{duplicate.FirstName} {duplicate.LastName}", duplicate.Email );
				return Page();
			}
		}
		if ( detached.Count > 0 )
		{
			var token = Convert.ToHexString( SHA256.HashData( Encoding.UTF8.GetBytes( JsonSerializer.Serialize( new { Id, Input, Links = detached.OrderBy( m => m.Id ).Select( m => m.Id ).ToArray() } ) ) ) );
			if ( ConfirmHouseholdChanges != token )
			{
				ConfirmationToken = token;
				HouseholdWarning = $"Saving will remove the primary links for these household members: {string.Join( " ", warnings )} Their membership types will stay unchanged, but they will need an appropriate primary reassigned. No changes have been saved.";
				return Page();
			}
		}

		var adding = member is null;
		var now = ClubTime.Now( time );
		member ??= new Data.Member { FirstName = "", LastName = "", CreatedAt = now };
		if ( adding ) db.Members.Add( member );
		foreach ( var child in detached.GroupBy( m => m.Member ) )
		{
			foreach ( var membership in child )
			{
				membership.PrimaryMemberId = null;
				membership.PrimaryMember = null;
				membership.IsPrimary = false;
			}
		}
		member.FirstName = Input.FirstName.Trim();
		member.LastName = Input.LastName.Trim();
		member.Email = Text( Input.Email );
		member.Phone = Text( Input.Phone );
		member.DisplayMyName = Input.DisplayMyName;

		for ( var i = 0; i < Sites.Count; i++ )
		{
			var line = Input.Memberships[ i ];
			var site = Sites[ i ];
			var membership = member.Memberships.SingleOrDefault( m => m.SiteId == site.SiteId );
			if ( line.DueId is not { } dueId )
			{
				if ( membership is not null )
				{
					member.Memberships.Remove( membership );
					db.Memberships.Remove( membership );
				}
				continue;
			}
			if ( membership is null )
			{
				membership = new Data.Membership { Member = member, SiteId = site.SiteId, CreatedAt = now, UpdatedAt = now };
				member.Memberships.Add( membership );
			}
			var isPrimary = line.PrimaryMemberId == MembershipInput.ThisPerson;
			var primaryId = isPrimary ? null : line.PrimaryMemberId;
			if ( membership.MembershipDueId != dueId || membership.NoCharge != line.NoCharge || membership.IsPrimary != isPrimary || membership.PrimaryMemberId != primaryId ) membership.UpdatedAt = now;
			membership.MembershipDueId = dueId;
			membership.NoCharge = line.NoCharge;
			membership.IsPrimary = isPrimary;
			membership.PrimaryMemberId = primaryId;
		}

		await db.SaveChangesAsync();
		await transaction.CommitAsync();
		TempData[ "Message" ] = $"{( adding ? "Added" : "Saved" )} {member.FirstName} {member.LastName}.";
		return LocalRedirect( BackUrl );
	}

	public static string DuplicateMessage( string name, string? email ) => $"A person named '{name}' already exists ({email ?? "no email"}). Create another?";

	private Task<Data.Member?> LoadAsync() => db.Members.Include( m => m.Memberships ).ThenInclude( m => m.PrimaryMember )
		.SingleOrDefaultAsync( m => m.Id == Id && m.MergedIntoMemberId == null );

	private async Task LoadChoicesAsync( Data.Member? member )
	{
		var sites = await db.Sites.AsNoTracking().Where( s => s.Code == AdminSite.Indoor || s.Code == AdminSite.Outdoor ).OrderBy( s => s.Code ).ToListAsync();
		var dues = await db.MembershipDues.AsNoTracking().OrderBy( d => d.Sort ).ToListAsync();
		var primaries = await db.Memberships.AsNoTracking().Where( m => m.IsPrimary && m.PrimaryMemberId == null && m.MembershipDue.CoversHousehold && m.MemberId != Id && m.Member.MergedIntoMemberId == null )
			.OrderBy( m => m.Member.LastName ).ThenBy( m => m.Member.FirstName )
			.Select( m => new { m.SiteId, Choice = new Primary( m.MemberId, m.MembershipDueId, m.Member.FirstName + " " + m.Member.LastName ) } ).ToListAsync();
		var visits = BookingVisits.Query( db, ClubTime.Now( time ) );
		var household = await db.Memberships.AsNoTracking().Where( m => Id != null && m.PrimaryMemberId == Id && m.Member.MergedIntoMemberId == null )
			.OrderBy( m => m.Member.LastName ).ThenBy( m => m.Member.FirstName )
			.Select( m => new { m.SiteId, Person = new HouseholdMember( m.MemberId, m.Member.FirstName + " " + m.Member.LastName, m.Member.Email, m.Member.Phone,
				visits.Where( p => p.MemberId == m.MemberId && p.Booking.SiteId == m.SiteId ).Select( p => (DateOnly?)p.Booking.Date ).Max() ) } ).ToListAsync();
		Sites = [ .. sites.Select( s => new SiteLine( s.Id, s.Code == AdminSite.Indoor ? "Indoor" : "Outdoor", [ .. dues.Where( d => d.SiteId == s.Id ) ],
			[ .. primaries.Where( p => p.SiteId == s.Id ).Select( p => p.Choice ) ], [ .. household.Where( h => h.SiteId == s.Id ).Select( h => h.Person ) ] ) ) ];
	}
}
