using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.SiteDetails;

public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string Title = "Site Details";

	[EditsTable( nameof( Site ) )]
	public sealed class SiteDetailsInput
	{
		private const string Date = "Enter a date, or leave it blank.";
		public const string ClosesRule = "Enter a date on or after Registration Opens, or leave it blank.";
		public const string BrochureRule = "Pick a brochure from the list, or None.";

		[Required, StringLength( 100 ), Rule( "Enter 1 to 100 characters." )]
		public string Name { get; set; } = "";

		[StringLength( 30 ), Rule( "Use 30 characters or fewer." )]
		public string? Phone { get; set; }

		[StringLength( 200 ), Rule( "Use 200 characters or fewer." ), Display( Name = "Tag Line" )]
		public string? Tagline { get; set; }

		[Rule( BrochureRule ), Display( Name = "Brochure" )]
		public int? BrochureDocumentId { get; set; }

		[StringLength( 200 ), Rule( "Use 200 characters or fewer." )]
		public string? Address { get; set; }

		[Url, StringLength( 500 ), Rule( "Enter a web address starting with https://, or leave it blank." ), Display( Name = "Map Link" )]
		public string? MapUrl { get; set; }

		[Rule( Date ), Display( Name = "Programs Start" )]
		public DateOnly? ProgramsStart { get; set; }

		[Rule( Date ), Display( Name = "Registration Opens" )]
		public DateOnly? RegistrationOpens { get; set; }

		[Rule( ClosesRule ), Display( Name = "Registration Closes" )]
		public DateOnly? RegistrationCloses { get; set; }
	}

	[BindProperty]
	public SiteDetailsInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	public IReadOnlyList<SelectListItem> Documents { get; private set; } = [];

	public DataKeyUsage Usage { get; private set; } = new( Title, [] );

	private IReadOnlyList<DataValues.Use> uses = [];

	/// <param name="field">The site value's last name part, e.g. "guest-fee".</param>
	public UsageChip FieldUsage( string field ) => UsageChip.Value( field, uses, [ $"{SiteCode}.site.{field}" ] );

	public async Task OnGetAsync()
	{
		var site = await LoadAsync();
		Input = new SiteDetailsInput
		{
			Name = site.Name,
			Phone = site.Phone,
			Tagline = site.Tagline,
			BrochureDocumentId = site.BrochureDocumentId,
			Address = site.Address,
			MapUrl = site.MapUrl,
			ProgramsStart = site.ProgramsStart,
			RegistrationOpens = site.RegistrationOpens,
			RegistrationCloses = site.RegistrationCloses
		};
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var site = await LoadAsync();

		if ( Input.RegistrationOpens > Input.RegistrationCloses )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.RegistrationCloses )}", SiteDetailsInput.ClosesRule );
		}

		if ( Input.BrochureDocumentId is { } documentId && !Documents.Any( d => d.Value == documentId.ToString() ) )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.BrochureDocumentId )}", SiteDetailsInput.BrochureRule );
		}

		if ( !ModelState.IsValid ) return Page();

		site.Name = Input.Name.Trim();
		site.Phone = Text( Input.Phone );
		site.Tagline = Text( Input.Tagline );
		site.BrochureDocumentId = Input.BrochureDocumentId;
		site.Address = Text( Input.Address );
		site.MapUrl = Text( Input.MapUrl );
		site.ProgramsStart = Input.ProgramsStart;
		site.RegistrationOpens = Input.RegistrationOpens;
		site.RegistrationCloses = Input.RegistrationCloses;

		if ( !ContentHistoryWriter.AddChanges( db, site, Title, null, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return RedirectToPage();
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Saved the {site.Name} details.";

		return RedirectToPage();
	}

	private async Task<Site> LoadAsync()
	{
		var code = AdminSite.FromRoute( HttpContext );
		var site = await db.Sites.SingleAsync( s => s.Code == code );
		SiteCode = site.Code;

		Documents = await db.Documents.AsNoTracking()
			.OrderBy( d => d.Title )
			.Select( d => new SelectListItem( d.Title, d.Id.ToString() ) )
			.ToListAsync();

		uses = await DataValues.LoadUsesAsync( db );
		Usage = await DataKeyUsage.LoadAsync( db, uses, Title,
			[ $"{code}.site.phone", $"{code}.site.programs-start", $"{code}.site.registration-opens", $"{code}.site.registration-closes" ],
			Request.PathBase
		);

		return site;
	}
}
