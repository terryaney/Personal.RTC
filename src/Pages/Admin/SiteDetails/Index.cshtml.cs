using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.SiteDetails;

public sealed class IndexModel( RtcDbContext db, TimeProvider time, MediaLibrary media ) : PageModel
{
	public const string Title = "Details";

	[EditsTable( nameof( Site ) )]
	public sealed class SiteDetailsInput
	{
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
	}

	[BindProperty]
	public SiteDetailsInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	public DocumentPicker Brochure { get; private set; } = null!;

	public DataKeyUsage Usage { get; private set; } = new( Title, [] );

	/// <summary>The site's Hero Photos and Site Page Photos, each with its own forms outside the details' Save.</summary>
	public IReadOnlyList<PhotoLists.View> Photos { get; private set; } = [];

	private static readonly PhotoList[] Lists = [ PhotoList.Hero, PhotoList.SitePage ];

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
			MapUrl = site.MapUrl
		};
		await LoadBrochureAsync();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var site = await LoadAsync();
		await LoadBrochureAsync();

		if ( Input.BrochureDocumentId is { } documentId && !Brochure.Has( documentId ) )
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

		if ( !ContentHistoryWriter.AddChanges( db, site, Title, null, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return RedirectToPage();
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Saved the {site.Name} details.";

		return RedirectToPage();
	}

	public async Task<IActionResult> OnPostAddPhotoAsync( PhotoList list, PhotoLists.PhotoInput photoInput )
	{
		if ( !Lists.Contains( list ) ) return NotFound();

		await PhotoLists.AddAsync( db, media, new( list, await SiteAsync() ), photoInput.MediaFileId, TempData, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );

		return RedirectToPage();
	}

	public async Task<IActionResult> OnPostRemovePhotoAsync( PhotoList list, int photoId )
	{
		if ( !Lists.Contains( list ) || !await PhotoLists.RemoveAsync( db, new( list, await SiteAsync() ), photoId, TempData, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) ) return NotFound();

		return RedirectToPage();
	}

	public async Task<IActionResult> OnPostSortPhotosAsync( PhotoList list, [FromBody] int[] ids )
	{
		if ( !Lists.Contains( list ) ) return NotFound();

		return await PhotoLists.SortAsync( db, new( list, await SiteAsync() ), ids, TempData );
	}

	private async Task LoadBrochureAsync() =>
		Brochure = await DocumentPicker.LoadAsync(
			db, Url, $"{nameof( Input )}.{nameof( Input.BrochureDocumentId )}", Input.BrochureDocumentId, "Update File", Media.DocumentUses.SiteKey( SiteCode )
		);

	private Task<Site> SiteAsync()
	{
		var code = AdminSite.FromRoute( HttpContext );

		return db.Sites.SingleAsync( s => s.Code == code );
	}

	private async Task<Site> LoadAsync()
	{
		var code = AdminSite.FromRoute( HttpContext );
		var site = await SiteAsync();
		SiteCode = site.Code;

		uses = await DataValues.LoadUsesAsync( db );
		Usage = await DataKeyUsage.LoadAsync( db, uses, Title,
			[ $"{code}.site.phone" ],
			Request.PathBase
		);

		var photos = new List<PhotoLists.View>();
		foreach ( var list in Lists )
		{
			photos.Add( await PhotoLists.LoadAsync( db, media, new( list, site ), new Dictionary<string, string> { [ AdminSite.RouteKey ] = site.Code } ) );
		}

		Photos = photos;

		return site;
	}
}
