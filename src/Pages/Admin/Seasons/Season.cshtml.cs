using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Seasons;

public sealed class SeasonModel( RtcDbContext db, TimeProvider time, EmailOutbox email ) : PageModel
{
	public const string AddHeading = "Add Season";
	public const string EditHeading = "Edit Season";

	public sealed class HoursInput
	{
		public const string DaysRule = "Pick at least one day, with no other time on that day overlapping this one.";
		public const string ClosesRule = "Enter a time after Opens.";

		[Rule( DaysRule ), SummaryLabel( "Weekly Hours: Days" )]
		public List<DayOfWeek> Days { get; set; } = [];

		[Rule( "Enter a time." ), SummaryLabel( "Weekly Hours: Opens" )]
		public TimeOnly? Opens { get; set; }

		[Rule( ClosesRule ), SummaryLabel( "Weekly Hours: Closes" )]
		public TimeOnly? Closes { get; set; }
	}

	public sealed class SeasonInput
	{
		public const string LastDateRule = "Enter a date on or after First Day, not inside another season here.";
		public const string KeyRule = $"{DataValues.KeyChars}, or leave it blank. Each year's copy of a season keeps the same key.";

		[Required, StringLength( 50 ), Rule( "Enter 1 to 50 characters." ), Display( Name = "Season Name" )]
		public string Name { get; set; } = "";

		[StringLength( 50 ), RegularExpression( DataValues.KeyPattern ), Rule( KeyRule ), Display( Name = "Data Value Key" )]
		public string? Key { get; set; }

		[Required, Rule( "Enter a date, not inside another season here." ), Display( Name = "First Day" )]
		public DateOnly? FirstDate { get; set; }

		[Required, Rule( LastDateRule ), Display( Name = "Last Day" )]
		public DateOnly? LastDate { get; set; }

		[Range( 0, 20 ), Rule( "Enter a whole number from 0 to 20." ), Display( Name = "Ball Machines" )]
		public int BallMachines { get; set; }

		[StringLength( 300 ), Rule( "Use 300 characters or fewer." )]
		public string? Note { get; set; }

		[Display( Name = "Weekly Hours" )]
		public List<HoursInput> WeeklyHours { get; set; } = [];
	}

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	[BindProperty]
	public SeasonInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";
	public IReadOnlyList<DataValues.UseLocation> KeyUsedIn { get; private set; } = [];
	public DataKeyUsage? Usage { get; private set; }
	private IReadOnlyList<DataValues.Use> uses = [];
	private string? valuePrefix;

	public UsageChip FieldUsage( string field ) => UsageChip.Value( field, uses, valuePrefix is null ? [] : [ valuePrefix + field ] );

	/// <summary>Bookings outside the saved season's weekly hours, today on, apart from days an exception covers.</summary>
	public IReadOnlyList<OutsideHours.Row> Outside { get; private set; } = [];

	/// <summary>The page reopened after a save left new bookings outside open hours.</summary>
	public bool JustSaved { get; private set; }

	public string Heading => Id is null ? AddHeading : EditHeading;

	public string CrumbTitle => string.IsNullOrWhiteSpace( Input.Name ) ? Heading : Input.Name.Trim();

	public async Task<IActionResult> OnGetAsync()
	{
		var season = await LoadAsync();
		if ( Id is not null && season is null ) return NotFound();

		JustSaved = TempData[ ScheduleExceptionModel.SavedOutsideKey ] is true && Outside.Count > 0;

		if ( season is null )
		{
			Input.WeeklyHours = [ new HoursInput { Days = [ .. Enum.GetValues<DayOfWeek>().OrderBy( WeeklyHours.MondayFirst ) ] } ];
			return Page();
		}

		var hours = await db.SeasonHours.AsNoTracking().Where( h => h.SeasonId == season.Id ).ToListAsync();

		Input = new SeasonInput
		{
			Name = season.Name,
			Key = season.Key,
			FirstDate = season.FirstDate,
			LastDate = season.LastDate,
			BallMachines = season.BallMachineCount,
			Note = season.Note,
			WeeklyHours = [ .. WeeklyHours.Rows( hours ).Select( r => new HoursInput { Days = [ .. r.Days ], Opens = r.Opens, Closes = r.Closes } ) ]
		};

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var season = await LoadAsync();
		if ( Id is not null && season is null ) return NotFound();

		var siteId = await db.Sites.Where( s => s.Code == SiteCode ).Select( s => s.Id ).SingleAsync();
		const string input = nameof( Input );
		var key = Text( Input.Key );
		var keyField = $"{input}.{nameof( Input.Key )}";
		if ( key != season?.Key && KeyUsedIn.Count > 0 )
		{
			ModelState.AddModelError( keyField, DataValues.KeyLockedNote( KeyUsedIn ) );
		}
		else if ( key is not null && key != season?.Key )
		{
			if ( await db.PriceGroups.AnyAsync( g => g.SiteId == siteId && g.Key == "season" ) ) ModelState.AddModelError( keyField, "Change the Pro Shop group key 'season' before adding season keys." );
		}

		if ( Input.FirstDate is { } first && Input.LastDate is { } last )
		{
			if ( last < first || await db.SiteSeasons.AnyAsync( s => s.SiteId == siteId && s.Id != Id && s.FirstDate <= last && s.LastDate >= first ) )
			{
				ModelState.AddModelError( $"{input}.{nameof( Input.LastDate )}", SeasonInput.LastDateRule );
			}
		}

		CheckHours();

		if ( !ModelState.IsValid ) return Page();

		var adding = season is null;

		if ( season is null )
		{
			season = new SiteSeason { SiteId = siteId, Name = "" };
			db.SiteSeasons.Add( season );
		}

		season.Name = Input.Name.Trim();
		season.Key = key;
		season.FirstDate = Input.FirstDate!.Value;
		season.LastDate = Input.LastDate!.Value;
		season.BallMachineCount = Input.BallMachines;
		season.Note = Text( Input.Note );
		var hoursChanged = await SetHoursAsync( season );

		if ( adding )
		{
			await db.SaveChangesAsync();
		}
		else if ( !SaveChanges.Any( db ) && !hoursChanged )
		{
			TempData[ "Message" ] = SaveChanges.NothingChanged;
			return RedirectToPage( "/Admin/Seasons/Index", new { site = SiteCode } );
		}

		await db.SaveChangesAsync();

		var before = Outside.Select( o => o.BookingId ).ToHashSet();
		var outside = await ListOutsideAsync( season );

		if ( outside.Count > 0 && !before.SetEquals( outside.Select( o => o.BookingId ) ) )
		{
			TempData[ ScheduleExceptionModel.SavedOutsideKey ] = true;
			return Redirect( $"{Url.Page( "/Admin/Seasons/Season", new { site = SiteCode, id = season.Id } )}#outside-hours" );
		}

		TempData[ "Message" ] = adding ? $"Added {season.Name}." : $"Saved {season.Name}.";

		return RedirectToPage( "/Admin/Seasons/Index", new { site = SiteCode } );
	}

	private void CheckHours()
	{
		var taken = new List<(DayOfWeek Day, TimeOnly Opens, TimeOnly Closes)>();

		for ( var i = 0; i < Input.WeeklyHours.Count; i++ )
		{
			var row = Input.WeeklyHours[ i ];
			var prefix = $"{nameof( Input )}.{nameof( Input.WeeklyHours )}[{i}]";

			if ( row.Opens is null ) ModelState.AddModelError( $"{prefix}.{nameof( HoursInput.Opens )}", "Enter a time." );

			if ( row.Closes is null || row.Opens is { } o && row.Closes <= o )
			{
				ModelState.AddModelError( $"{prefix}.{nameof( HoursInput.Closes )}", HoursInput.ClosesRule );
				continue;
			}

			if ( row.Opens is not { } opens ) continue;

			var closes = row.Closes.Value;

			if ( row.Days.Count == 0 || row.Days.Any( d => taken.Any( t => t.Day == d && t.Opens < closes && t.Closes > opens ) ) )
			{
				ModelState.AddModelError( $"{prefix}.{nameof( HoursInput.Days )}", HoursInput.DaysRule );
			}

			taken.AddRange( row.Days.Select( d => ( d, opens, closes ) ) );
		}
	}

	/// <returns>True when the weekly hours differ from what's saved; the season's rows are then replaced.</returns>
	private async Task<bool> SetHoursAsync( SiteSeason season )
	{
		var saved = season.Id == 0 ? [] : await db.SeasonHours.Where( h => h.SeasonId == season.Id ).ToListAsync();
		var wanted = WeeklyHours.Expand( Input.WeeklyHours.Select( r => new WeeklyHours.Row( r.Days, r.Opens!.Value, r.Closes!.Value ) ) );
		var current = WeeklyHours.Expand( saved.Select( h => new WeeklyHours.Row( [ h.Weekday ], h.Opens, h.Closes ) ) );

		if ( wanted.SequenceEqual( current ) ) return false;

		db.SeasonHours.RemoveRange( saved );
		db.SeasonHours.AddRange( wanted.Select( h => new SeasonHours { Season = season, Weekday = h.Day, Opens = h.Opens, Closes = h.Closes } ) );

		return true;
	}

	/// <summary>Deletes one booking outside the season's hours.</summary>
	public async Task<IActionResult> OnPostCancelAsync( int bookingId ) => await CancelRowsAsync( rows => rows.Where( r => r.BookingId == bookingId ).ToList(), null );

	/// <summary>Cancels every booking outside the season's hours, or only one group's.</summary>
	/// <param name="back">"list" returns to Seasons &amp; Hours (its row menu); otherwise to this page.</param>
	/// <param name="group">An <see cref="OutsideHours.Groups"/> key; null for every booking.</param>
	public async Task<IActionResult> OnPostCancelAllAsync( string? back, string? group ) => await CancelRowsAsync( rows => OutsideHours.InGroup( rows, group ), back );

	private async Task<IActionResult> CancelRowsAsync( Func<IReadOnlyList<OutsideHours.Row>, IReadOnlyList<OutsideHours.Row>> pick, string? back )
	{
		if ( !User.MakesBookings() ) return Forbid();
		if ( await LoadAsync() is not { } season ) return NotFound();
		if ( db.DraftSite is not null ) return BadRequest();

		var site = await db.Sites.AsNoTracking().SingleAsync( s => s.Code == SiteCode );
		var ( message, problem ) = await OutsideHours.CancelAsync( db, email, site, pick( Outside ), User.FindFirstValue( ClaimTypes.Email )!, Courts.BookingAudits.Account( User ), ClubTime.Now( time ), User.IsInRole( nameof( StaffRole.Admin ) ), season.Name );
		TempData[ "Message" ] = message;
		if ( problem is not null ) TempData[ "Error" ] = problem;

		return back == "list"
			? RedirectToPage( "/Admin/Seasons/Index", new { site = SiteCode } )
			: Redirect( $"{Url.Page( "/Admin/Seasons/Season", new { site = SiteCode, id = Id } )}#outside-hours" );
	}

	/// <summary>Outside a Seasonal Maintenance draft only: a draft's seasons aren't live yet, and its bookings are a stale copy.</summary>
	private async Task<IReadOnlyList<OutsideHours.Row>> ListOutsideAsync( SiteSeason season )
	{
		if ( db.DraftSite is not null || season.Id == 0 ) return [];

		var today = ClubTime.Today( time );
		var exceptions = await db.SiteExceptions.AsNoTracking().Where( e => e.SiteId == season.SiteId && e.LastDate >= today ).ToListAsync();

		return await OutsideHours.ForSeasonAsync( db, season, exceptions, today );
	}

	private async Task<SiteSeason?> LoadAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;
		if ( Id is null ) return null;

		var season = await db.SiteSeasons.SingleOrDefaultAsync( s => s.Id == Id && s.Site.Code == SiteCode );
		if ( season is not null )
		{
			Outside = await ListOutsideAsync( season );
			valuePrefix = DataValues.SeasonPrefix( SiteCode, season.Key );
			if ( valuePrefix is not null )
			{
				uses = await DataValues.LoadUsesAsync( db );
				KeyUsedIn = DataValues.UsedUnder( uses, valuePrefix );
				Usage = await DataKeyUsage.LoadAsync( db, uses, season.Name, [ valuePrefix ], Request.PathBase );
			}
		}

		return season;
	}
}
