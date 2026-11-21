using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.WhatsNew;

public sealed class FeatureModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	[EditsTable( nameof( Update ) )]
	public sealed class FeatureInput
	{
		[Display( Name = "Lead feature in What's New section" ), SummaryLabel( "Featured" )]
		public bool IsFeatured { get; set; }

		[StringLength( 20 ), Rule( "Use 20 characters or fewer, like $99, or leave it blank." ), Display( Name = "Figure" )]
		public string? FeatureFigure { get; set; }

		[StringLength( 40 ), Rule( "Use 40 characters or fewer, like per month, or leave it blank." ), Display( Name = "Figure Note" )]
		public string? FeatureFigureNote { get; set; }
	}

	public const string Title = "Home Page Feature Settings";

	[BindProperty( SupportsGet = true )]
	public int Id { get; set; }

	[BindProperty]
	public FeatureInput Input { get; set; } = new();

	public Update Current { get; private set; } = null!;

	/// <summary>The other updates that haven't ended and are featured now; saving with the switch on turns them off.</summary>
	public IReadOnlyList<Update> Others { get; private set; } = [];

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is not { } update ) return NotFound();

		Input = new FeatureInput
		{
			IsFeatured = update.IsFeatured,
			FeatureFigure = update.FeatureFigure,
			FeatureFigureNote = update.FeatureFigureNote
		};

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		if ( await LoadAsync() is not { } update ) return NotFound();

		update.IsFeatured = Input.IsFeatured;

		if ( Input.IsFeatured )
		{
			if ( !ModelState.IsValid ) return Page();

			update.FeatureFigure = Text( Input.FeatureFigure );
			update.FeatureFigureNote = Text( Input.FeatureFigureNote );
		}
		else
		{
			// The disabled fields post nothing; their stored values stay for when the switch is turned back on.
			ModelState.Clear();
		}

		var changedBy = User.FindFirstValue( ClaimTypes.Email )!;
		var now = ClubTime.Now( time );
		var name = UpdateLinks.Name( update );

		var changed = ContentHistoryWriter.AddChanges( db, update, IndexModel.Title, update.Title, changedBy, now );
		var replaced = Input.IsFeatured ? Others : [];

		foreach ( var other in replaced )
		{
			other.IsFeatured = false;
			changed |= ContentHistoryWriter.AddChanges( db, other, IndexModel.Title, other.Title, changedBy, now );
		}

		if ( !changed )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return RedirectToPage( "/Admin/WhatsNew/Index", new { site = AdminSite.Club } );
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = replaced.Count == 0
			? $"Saved the home page feature for {name}."
			: $"Saved the home page feature for {name}; it replaces {string.Join( ", ", replaced.Select( UpdateLinks.Name ) )}.";

		return RedirectToPage( "/Admin/WhatsNew/Index", new { site = AdminSite.Club } );
	}

	/// <returns>The tracked update in the route, with its event and the other featured updates loaded; null when not found.</returns>
	private async Task<Update?> LoadAsync()
	{
		var today = ClubTime.Today( time );

		var update = await db.Updates.Include( u => u.Event ).SingleOrDefaultAsync( u => u.Id == Id && !u.IsDeleted );
		Current = update!;
		Others = await db.Updates
			.Include( u => u.Event )
			.Where( u => u.Id != Id && !u.IsDeleted && u.IsFeatured && ( u.ShowUntil == null || u.ShowUntil >= today ) )
			.OrderBy( u => u.Sort )
			.ToListAsync();

		return update;
	}
}
