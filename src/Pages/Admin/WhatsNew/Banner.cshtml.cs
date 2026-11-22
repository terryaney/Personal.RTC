using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.WhatsNew;

public sealed class BannerModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	[EditsTable( nameof( Update ) )]
	public sealed class BannerInput
	{
		public const string LinkRule = "Start with https://, http://, tel:, mailto: or /, or leave it blank.";
		public const string LinkTextRule = "Use 60 characters or fewer; fill in both Link Text and Link Url, or neither.";

		[Display( Name = "Show in home page banner" ), SummaryLabel( "Banner" )]
		public bool ShowAsBanner { get; set; }

		[StringLength( 200 ), Rule( "Use 200 characters or fewer, or leave it blank." ), Display( Name = "Banner Text" )]
		public string? BannerText { get; set; }

		[StringLength( 60 ), Rule( LinkTextRule ), Display( Name = "Link Text" ), SummaryLabel( "Banner Link Text" ), EditsColumn( nameof( Update.BannerLinkText ) )]
		public string? LinkText { get; set; }

		[StringLength( 500 ), Rule( LinkRule ), Display( Name = "Link Url" ), SummaryLabel( "Banner Link Url" ), EditsColumn( nameof( Update.BannerLinkUrl ) )]
		public string? LinkUrl { get; set; }
	}

	public const string Title = "Banner Settings";

	/// <summary>The Link Url help popover's HTML; the targets match how staff text opens the same links.</summary>
	public const string LinkFormats =
		"<ul>"
		+ "<li><strong>Site page:</strong> Copy and paste everything in a page's url after <code>www.rochestertennis.com</code>, e.g. <code>/indoor/programs</code>. Opens in the same tab.</li>"
		+ "<li><strong>Document:</strong> the PDF's path, e.g. <code>/documents/Indoor_Brochure.pdf</code>. Opens in a new tab.</li>"
		+ "<li><strong>Phone:</strong> <code>tel:</code> and the digits, e.g. <code>tel:5072884851</code>. Phones offer to call it.</li>"
		+ "<li><strong>Email:</strong> <code>mailto:</code> and the address, e.g. <code>mailto:name@example.com</code>. Opens their email app.</li>"
		+ "<li><strong>Another website:</strong> the full address, e.g. <code>https://www.usta.com</code>. Opens in a new tab.</li>"
		+ "</ul>";

	[BindProperty( SupportsGet = true )]
	public int Id { get; set; }

	[BindProperty]
	public BannerInput Input { get; set; } = new();

	public Update Current { get; private set; } = null!;

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is not { } update ) return NotFound();

		Input = new BannerInput
		{
			ShowAsBanner = update.ShowAsBanner,
			BannerText = update.BannerText,
			LinkText = update.BannerLinkText,
			LinkUrl = update.BannerLinkUrl
		};

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		if ( await LoadAsync() is not { } update ) return NotFound();

		update.ShowAsBanner = Input.ShowAsBanner;

		if ( Input.ShowAsBanner )
		{
			var linkText = Text( Input.LinkText );
			var linkUrl = Text( Input.LinkUrl );

			if ( linkUrl is not null && !StaffText.IsAllowedUrl( linkUrl ) )
			{
				AddError( nameof( Input.LinkUrl ), BannerInput.LinkRule );
			}

			if ( ( linkText is null ) != ( linkUrl is null ) )
			{
				AddError( nameof( Input.LinkText ), BannerInput.LinkTextRule );
			}

			if ( !ModelState.IsValid ) return Page();

			update.BannerText = Text( Input.BannerText );
			update.BannerLinkText = linkText;
			update.BannerLinkUrl = linkUrl;
		}
		else
		{
			// The disabled fields post nothing; their stored values stay for when the switch is turned back on.
			ModelState.Clear();
		}

		var name = UpdateLinks.Name( update );

		if ( !ContentHistoryWriter.AddChanges( db, update, IndexModel.Title, update.Title, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return RedirectToPage( "/Admin/WhatsNew/Index", new { site = AdminSite.Club } );
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Saved the banner for {name}.";

		return RedirectToPage( "/Admin/WhatsNew/Index", new { site = AdminSite.Club } );
	}

	private void AddError( string property, string message ) =>
		ModelState.AddModelError( $"{nameof( Input )}.{property}", message );

	/// <returns>The tracked update in the route, with its event; null when not found.</returns>
	private async Task<Update?> LoadAsync()
	{
		var update = await db.Updates.Include( u => u.EventOccurrence ).ThenInclude( o => o!.Event ).SingleOrDefaultAsync( u => u.Id == Id && !u.IsDeleted );
		Current = update!;

		return update;
	}
}
