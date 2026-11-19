using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;
using TextBlock = Rtc.Web.Data.PageText;

namespace Rtc.Web.Pages.Admin.PageText;

public sealed class BlockModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	[EditsTable( nameof( Data.PageText ) )]
	public sealed class BlockInput
	{
		public const string BodyRule = "Use only the data values listed below and the formatting in the help; the preview marks what to fix.";

		[StringLength( 10000 ), Rule( BodyRule ), Display( Name = "Text" ), EditsColumn( nameof( TextBlock.Body ) ), Markdown]
		public string? Body { get; set; }
	}

	public sealed record PreviewRequest( string? Text );

	[BindProperty( SupportsGet = true )]
	public int Id { get; set; }

	[BindProperty]
	public BlockInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	public PageBlocks.Block Block { get; private set; } = null!;

	public IReadOnlyList<DataValues.Value> Values { get; private set; } = [];

	public StaffText.Result Preview { get; private set; } = new( "", [] );

	public string Heading => $"Edit {Block.Title}";

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is not { } text ) return NotFound();

		Input = new BlockInput { Body = text.Body };
		Preview = Render( text.Body );

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		if ( await LoadAsync() is not { } text ) return NotFound();

		var body = Text( Input.Body ) ?? "";
		Preview = Render( body );

		if ( Preview.Blocks )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Body )}", BlockInput.BodyRule );
		}

		if ( !ModelState.IsValid ) return Page();

		text.Body = body;

		if ( !ContentHistoryWriter.AddChanges( db, text, IndexModel.Title, Block.Title, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) )
		{
			TempData[ "Message" ] = "Nothing changed.";
			return RedirectToPage( "/Admin/PageText/Index", new { site = SiteCode } );
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Saved {Block.Title}.";

		return RedirectToPage( "/Admin/PageText/Index", new { site = SiteCode } );
	}

	public async Task<IActionResult> OnPostPreviewAsync( [FromBody] PreviewRequest request )
	{
		if ( await LoadAsync() is null ) return NotFound();

		var result = Render( request.Text );

		return new JsonResult( new { html = result.Html, problems = result.Problems.Select( p => new { message = p.Message, blocks = p.Blocks } ) } );
	}

	private StaffText.Result Render( string? body ) =>
		StaffText.Render( body, DataValues.ByName( Values ), preview: true, Request.PathBase );

	/// <returns>The site's tracked block in the route, with the values it can use loaded; null when not found or no longer in <see cref="PageBlocks"/>.</returns>
	private async Task<TextBlock?> LoadAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;

		var text = await db.PageTexts.SingleOrDefaultAsync( t => t.Id == Id && t.Site!.Code == SiteCode );

		if ( text is null || PageBlocks.Find( text.Page, text.BlockKey ) is not { } block ) return null;

		Block = block;
		Values = await DataValues.LoadAsync( db );

		return text;
	}
}
