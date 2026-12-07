using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Members;

public sealed class IndexModel( RtcDbContext db ) : PageModel
{
	public const string Title = "Members";
	public const int PageSize = 25;

	[BindProperty( SupportsGet = true, Name = "view" )]
	public string? View { get; set; }
	public string SelectedView => View ?? "all";

	[BindProperty( SupportsGet = true, Name = "q" )]
	public string? Query { get; set; }

	[BindProperty( SupportsGet = true, Name = "p" )]
	public int PageNumber { get; set; } = 1;

	[BindProperty( SupportsGet = true, Name = "sort" )]
	public string? Sort { get; set; }
	public string SelectedSort => Sort ?? "name";

	[BindProperty( SupportsGet = true, Name = "dir" )]
	public string? Direction { get; set; }
	public string SelectedDirection => Direction ?? "asc";

	private static readonly (string Value, string Label)[] Views = [ ( "all", "All People" ), ( "members", "Members" ), ( "guests", "Guests" ) ];
	public IReadOnlyList<Member> Members { get; private set; } = [];
	public int Total { get; private set; }
	public int Pages => Math.Max( 1, (int)Math.Ceiling( Total / (double)PageSize ) );
	public ListFilter Filter => new( "People to View", SelectedView, Views, Query, PageUrl( 1, false ), [ ( "sort", SelectedSort ), ( "dir", SelectedDirection ) ] );
	public ListPaging Paging => new( PageNumber, Pages, PageNumber > 1 ? PageUrl( PageNumber - 1 ) : null, PageNumber < Pages ? PageUrl( PageNumber + 1 ) : null );
	public string DownloadLabel => $"Download {Views.Single( v => v.Value == SelectedView ).Label} CSV";
	public string DownloadUrl => Url.Page( "/Admin/Members/Index", "Csv", new { site = AdminSite.Club, view = SelectedView, sort = SelectedSort, dir = SelectedDirection } )!;
	public string ReturnUrl => PageUrl( PageNumber );
	public bool FullMembership => PresentationSettings.FullMembership( HttpContext );
	public bool MergeSupport => PresentationSettings.MergeSupport( HttpContext );
	public static string CreatedLabel( DateTime createdAt ) => createdAt == default ? "" : createdAt.ToString( "MMM d, yyyy", CultureInfo.InvariantCulture );
	public string MembershipLabel( Data.Membership? membership ) => membership is null ? "Guest" : FullMembership ? membership.MembershipDue.Label : "Member";

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !Valid() || PageNumber < 1 ) return BadRequest();

		Query = Forms.FormValues.Text( Query );
		var rows = MemberSearch.Matching( ViewRows(), Query );
		Total = await rows.CountAsync();
		if ( PageNumber > Pages ) return LocalRedirect( PageUrl( Pages ) );

		Members = await WithMemberships( Ordered( rows ).Skip( ( PageNumber - 1 ) * PageSize ).Take( PageSize ) ).ToListAsync();
		return Page();
	}

	public IActionResult OnGetCsv()
	{
		if ( !Valid() ) return BadRequest();
		var full = FullMembership;
		var columns = new List<string> { "Member ID", "First Name", "Last Name", "Email", "Phone", "Display My Name on Reservations" };
		foreach ( var site in new[] { "Indoor", "Outdoor" } )
		{
			columns.AddRange( [ $"{site} Membership", $"{site} No Charge" ] );
			if ( full ) columns.Add( $"{site} Primary Member" );
		}
		return new CsvFileResult<Member>(
			WithMemberships( Ordered( ViewRows() ) ), $"members-{SelectedView}.csv",
			columns,
			member =>
			{
				var indoor = member.Memberships.SingleOrDefault( m => m.Site.Code == AdminSite.Indoor );
				var outdoor = member.Memberships.SingleOrDefault( m => m.Site.Code == AdminSite.Outdoor );
				var cells = new List<string?> {
					member.Id.ToString( CultureInfo.InvariantCulture ), member.FirstName, member.LastName, member.Email, member.Phone,
					member.DisplayMyName ? "Yes" : "No"
				};
				foreach ( var membership in new[] { indoor, outdoor } )
				{
					cells.AddRange( [ MembershipLabel( membership ), membership?.NoCharge == true ? "Yes" : "No" ] );
					if ( full ) cells.Add( PrimaryName( membership ) );
				}
				return cells;
			}
		);
	}

	public string? SortOrder( string column ) => column == SelectedSort ? SelectedDirection == "asc" ? "ascending" : "descending" : null;
	public string SortUrl( string column ) => Url.Page( "/Admin/Members/Index", new { site = AdminSite.Club, view = SelectedView, q = Query, sort = column, dir = column == SelectedSort && SelectedDirection == "asc" ? "desc" : "asc" } )!;

	private bool Valid() => ModelState.IsValid && SelectedView is "all" or "members" or "guests"
		&& SelectedSort is "name" or "contact" or "indoor" or "outdoor" or "created" && SelectedDirection is "asc" or "desc";

	private IQueryable<Member> ViewRows()
	{
		var rows = db.Members.AsNoTracking().Where( m => m.MergedIntoMemberId == null );
		return SelectedView switch
		{
			"members" => rows.Where( m => m.Memberships.Any() ),
			"guests" => rows.Where( m => !m.Memberships.Any() ),
			_ => rows
		};
	}

	private IOrderedQueryable<Member> Ordered( IQueryable<Member> rows )
	{
		if ( SelectedSort == "created" )
		{
			return ( SelectedDirection == "desc" ? rows.OrderByDescending( m => m.CreatedAt ) : rows.OrderBy( m => m.CreatedAt ) )
				.ThenBy( m => m.LastName.ToLower() ).ThenBy( m => m.FirstName.ToLower() ).ThenBy( m => m.Id );
		}

		Expression<Func<Member, string?>> column = SelectedSort switch
		{
			"contact" => m => m.Email == null ? null : m.Email.ToLower(),
			"indoor" when !FullMembership => m => m.Memberships.Any( s => s.Site.Code == AdminSite.Indoor ) ? "member" : "guest",
			"outdoor" when !FullMembership => m => m.Memberships.Any( s => s.Site.Code == AdminSite.Outdoor ) ? "member" : "guest",
			"indoor" => m => ( m.Memberships.Where( s => s.Site.Code == AdminSite.Indoor ).Select( s => s.MembershipDue.Label ).FirstOrDefault() ?? "Guest" ).ToLower(),
			"outdoor" => m => ( m.Memberships.Where( s => s.Site.Code == AdminSite.Outdoor ).Select( s => s.MembershipDue.Label ).FirstOrDefault() ?? "Guest" ).ToLower(),
			_ => m => m.LastName.ToLower()
		};
		var sorted = SelectedDirection == "desc" ? rows.OrderByDescending( column ) : rows.OrderBy( column );
		return SelectedSort == "name" && SelectedDirection == "desc"
			? sorted.ThenByDescending( m => m.FirstName.ToLower() ).ThenBy( m => m.Id )
			: sorted.ThenBy( m => m.LastName.ToLower() ).ThenBy( m => m.FirstName.ToLower() ).ThenBy( m => m.Id );
	}

	private static IQueryable<Member> WithMemberships( IQueryable<Member> rows ) => rows
		.Include( m => m.Memberships ).ThenInclude( m => m.Site )
		.Include( m => m.Memberships ).ThenInclude( m => m.MembershipDue )
		.Include( m => m.Memberships ).ThenInclude( m => m.PrimaryMember );

	private static string? PrimaryName( Data.Membership? membership ) => membership?.IsPrimary == true ? "This Person Is the Primary"
		: membership?.PrimaryMember is { } primary ? $"{primary.FirstName} {primary.LastName}" : null;
	private string PageUrl( int page, bool query = true ) => Url.Page( "/Admin/Members/Index", new { site = AdminSite.Club, view = SelectedView, q = query ? Query : null, p = page == 1 ? (int?)null : page, sort = SelectedSort, dir = SelectedDirection } )!;
}
