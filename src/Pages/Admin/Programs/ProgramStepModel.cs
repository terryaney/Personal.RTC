using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Programs;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Admin.Programs;

/// <summary>A step of the program editor: each step is its own page and form, and its Save and Continue saves it before opening the next.</summary>
public abstract class ProgramStepModel( RtcDbContext db ) : PageModel
{
	public enum Step { Details, Levels, Schedules, WeeklyHours }

	/// <param name="Url">Null while the step can't be opened yet; <paramref name="LockedTip"/> says why.</param>
	public sealed record StepLink( Step Step, string Label, string? Url, bool Done, string? LockedTip );

	/// <param name="Name">The posted field's name; null for an editor whose text the script writes elsewhere.</param>
	/// <param name="Before">Text the preview shows ahead of this one (the program's notes before a schedule's).</param>
	public sealed record TextBox( string Id, string Title, string? Name, string? Value, StaffText.Result Preview, int Rows, string? Help = null, string? Before = null );

	private static readonly IReadOnlyList<( Step Step, string Label, string Page )> steps =
	[
		( Step.Details, "Details", "/Admin/Programs/Program" ),
		( Step.Levels, "Levels", "/Admin/Programs/Levels" ),
		( Step.Schedules, "Schedules", "/Admin/Programs/Schedules" ),
		( Step.WeeklyHours, "Weekly Hours", "/Admin/Programs/Hours" )
	];

	protected const string StaleSchedules = "This program's schedules changed since this page opened, so nothing was saved. Here they are as they stand now.";

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	public string SiteCode { get; private set; } = "";

	/// <summary>The program as saved; null when adding.</summary>
	public SiteProgram? Current { get; private set; }

	public IReadOnlyList<DataValues.Value> Values { get; private set; } = [];

	public abstract Step CurrentStep { get; }

	public virtual ProgramGroup ProgramGroup => Current?.Group ?? ProgramGroup.Junior;

	/// <summary>The last crumb and page bar title: the program's name.</summary>
	public virtual string CrumbTitle => Current?.Name ?? "";

	public string StepLabel => steps.Single( s => s.Step == CurrentStep ).Label;

	public bool IsLastStep => CurrentStep == Step.WeeklyHours;

	public string ListUrl => Url.Page( "/Admin/Programs/Index", new { site = SiteCode } )!;

	/// <summary>Every step previews staff text through the Details page's handler.</summary>
	public string PreviewUrl => Url.Page( "/Admin/Programs/Program", "Preview", new { site = SiteCode } )!;

	/// <summary>The program's public page; null until it's saved.</summary>
	public virtual SitePreview? SitePreview => Current is null
		? null
		: new( "Program Page Preview", Url.Page( null, "SitePreview", new { site = SiteCode, id = Current.Id } )!, Post: false, "The program as saved; Save and Continue saves this step's changes." );

	protected RtcDbContext Db => db;

	protected string ChangedBy => User.FindFirstValue( ClaimTypes.Email )!;

	/// <summary>Schedules and Weekly Hours open once the program has a level; nothing but Details opens before it's saved.</summary>
	public IReadOnlyList<StepLink> StepLinks() =>
	[
		.. steps.Select( s =>
		{
			var open = s.Step == Step.Details || Current is not null && ( s.Step == Step.Levels || Current.Levels.Count > 0 );
			var done = Current is not null && s.Step switch
			{
				Step.Details => true,
				Step.Levels => Current.Levels.Count > 0,
				Step.Schedules => ProgramChecks.HasClassTimes( Current ) || Current.Schedules.Any( x => x.Sessions.Count > 0 ),
				_ => ProgramChecks.HasClassTimes( Current )
			};
			var tip = open ? null : Current is null ? "Save Details first." : "Add a level first.";
			return new StepLink( s.Step, s.Label, open ? Url.Page( s.Page, new { site = SiteCode, id = Current?.Id } ) : null, done, tip );
		} )
	];

	/// <returns>The next step's page, or the Programs list after the last.</returns>
	protected IActionResult Continue( SiteProgram program )
	{
		var at = steps.Select( s => s.Step ).ToList().IndexOf( CurrentStep );
		return at + 1 < steps.Count
			? RedirectToPage( steps[ at + 1 ].Page, new { site = SiteCode, id = program.Id } )
			: RedirectToPage( "/Admin/Programs/Index", new { site = SiteCode } );
	}

	/// <summary>Saves the step's changes; a step with nothing changed moves on without a message.</summary>
	protected async Task SaveAsync( SiteProgram program, string message )
	{
		if ( !SaveChanges.Any( db ) ) return;

		await db.SaveChangesAsync();
		TempData[ "Message" ] = message;
	}

	public async Task<IActionResult> OnGetSitePreviewAsync( [FromServices] SiteValuesCache valuesCache, [FromServices] TimeProvider time ) =>
		await LoadAsync() is { } program ? await SitePreviewAsync( program, valuesCache, time ) : NotFound();

	/// <param name="program">Its unsaved changes too, never saved here.</param>
	protected async Task<IActionResult> SitePreviewAsync( SiteProgram program, SiteValuesCache valuesCache, TimeProvider time )
	{
		var site = await db.Sites.AsNoTracking().SingleAsync( s => s.Id == program.SiteId );
		var page = await ProgramPage.LoadAsync( db, valuesCache.Get( db ), Request.PathBase, ClubTime.Today( time ), site, program, await ProgramPage.ShownAsync( db, site.Id ) );

		return SitePreviewDocument.Result( this, "Public/_ProgramPage", page );
	}

	protected StaffText.Result Render( string? text ) =>
		StaffText.Render( text, DataValues.ByName( Values ), preview: true, Request.PathBase );

	protected void AddError( string property, string message ) =>
		ModelState.AddModelError( $"Input.{property}", message );

	/// <returns>The tracked program in the route; null when adding or not found.</returns>
	protected async Task<SiteProgram?> LoadAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;
		Values = await DataValues.LoadAsync( db );
		Current = Id is null ? null : await db.SitePrograms.SingleOrDefaultAsync( p => p.Id == Id && p.Site.Code == SiteCode && !p.IsDeleted );
		return Current;
	}
}
