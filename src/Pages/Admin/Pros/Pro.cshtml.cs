using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Pros;
using Rtc.Web.Pages.Shared;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Pros;

public sealed partial class ProModel( RtcDbContext db, MediaLibrary media, BrochureDrafts drafts, SiteValuesCache valuesCache ) : PageModel
{
	public sealed record PreviewRequest( string? Text );

	public sealed class ProInput
	{
		public const string SlugRule = "Use 1 to 80 lowercase letters, numbers and dashes (like tim-butorac), not used by another pro, even a deleted one.";

		[Required, StringLength( 100 ), Rule( "Enter 1 to 100 characters." )]
		public string Name { get; set; } = "";

		[StringLength( 100 ), Rule( "Use 100 characters or fewer, or leave it blank." )]
		public string? Role { get; set; }

		/// <summary>Only when adding; a saved pro's slug never changes.</summary>
		[Rule( SlugRule ), Display( Name = "URL" )]
		public string? Slug { get; set; }

		[StringLength( 100 ), Rule( "Use 100 characters or fewer, or leave it blank." )]
		public string? Birthplace { get; set; }

		[StringLength( 100 ), Rule( "Use 100 characters or fewer, or leave it blank." )]
		public string? Resides { get; set; }

		[StringLength( 200 ), Rule( "Use 200 characters or fewer, or leave it blank." )]
		public string? Education { get; set; }

		[Range( 1950, 2100 ), Rule( "Enter a year like 2002, or leave it blank." ), Display( Name = "At RTC Since" )]
		public int? StartYear { get; set; }

		[Rule( MediaLibrary.PickRule ), Display( Name = "Photo" )]
		public int? PhotoId { get; set; }

		/// <summary>Saved on the photo (<see cref="MediaFile.Focus"/>), not the pro.</summary>
		[Rule( CropField.Rule )]
		public int? Crop { get; set; }

		[StringLength( 10000 ), Rule( StaffText.Rule )]
		public string? Bio { get; set; }
	}

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	[BindProperty]
	public ProInput Input { get; set; } = new();

	/// <summary>The saved pro; null when adding.</summary>
	public Pro? Current { get; private set; }

	public IReadOnlyList<DataValues.Value> Values { get; private set; } = [];

	public ImagePicker Photo { get; private set; } = null!;

	public CropField Crop => CropField.For( $"{nameof( Input )}.{nameof( Input.Crop )}", Photo.Picked, Input.Crop, Photo.Name, fromTop: true );

	public StaffText.Result BioPreview { get; private set; } = new( "", [] );

	public const string AddHeading = "Add Pro";

	public const string EditHeading = "Edit Pro";

	public string Heading => Id is null ? AddHeading : EditHeading;

	public string CrumbTitle => string.IsNullOrWhiteSpace( Input.Name ) ? Heading : Input.Name.Trim();

	/// <summary>The public page's path before the slug, e.g. "/rtc/pros/".</summary>
	public string PublicPathPrefix => $"{Request.PathBase}/pros/";

	public string PreviewUrl => Url.Page( "/Admin/Pros/Pro", "Preview", new { site = AdminSite.Club } )!;

	public SitePreview SitePreview => new( "Pro Page Preview", ( Id is null ? Url.Page( "/Admin/Pros/Pro", "SitePreview", new { site = AdminSite.Club } ) : Url.Page( "/Admin/Pros/Pro", "SitePreview", new { site = AdminSite.Club, id = Id } ) )!, Post: true );

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is not { } pro )
		{
			if ( Id is not null ) return NotFound();
		}
		else
		{
			Input = new ProInput { Name = pro.Name, Role = pro.Role, Birthplace = pro.Birthplace, Resides = pro.Resides, Education = pro.Education, StartYear = pro.StartYear, PhotoId = pro.PhotoId, Bio = pro.Bio };
		}

		await LoadFormAsync();
		Input.Crop = Photo.Picked?.Focus;

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var pro = await LoadAsync();

		if ( Id is not null && pro is null ) return NotFound();

		var slug = Input.Slug?.Trim() ?? "";

		if ( pro is null && ( slug.Length is 0 or > 80 || !SlugPattern().IsMatch( slug ) || await db.Pros.AnyAsync( p => p.Slug == slug ) ) )
		{
			AddError( nameof( Input.Slug ), ProInput.SlugRule );
		}

		if ( Input.PhotoId is { } photo && !await media.ExistsAsync( photo ) )
		{
			AddError( nameof( Input.PhotoId ), MediaLibrary.PickRule );
		}

		if ( !PhotoFocus.IsStep( Input.Crop ) )
		{
			AddError( nameof( Input.Crop ), CropField.Rule );
		}

		await LoadFormAsync();

		if ( BioPreview.Blocks )
		{
			AddError( nameof( Input.Bio ), StaffText.Rule );
		}

		if ( !ModelState.IsValid ) return Page();

		var adding = pro is null;

		if ( pro is null )
		{
			var lastSort = await db.Pros.MaxAsync( p => (int?)p.Sort ) ?? 0;
			pro = new Pro { Slug = slug, Name = "", Sort = lastSort + 1, Active = false };
			db.Pros.Add( pro );
		}

		pro.Name = Input.Name.Trim();
		pro.Role = Text( Input.Role );
		pro.Birthplace = Text( Input.Birthplace );
		pro.Resides = Text( Input.Resides );
		pro.Education = Text( Input.Education );
		pro.StartYear = Input.StartYear;
		pro.PhotoId = Input.PhotoId;
		pro.Bio = Text( Input.Bio );
		var cropped = await Media.MediaCrop.SetAsync( db, Input.PhotoId, Input.Crop );

		if ( adding )
		{
			await db.SaveChangesAsync();
		}
		else if ( !SaveChanges.Any( db ) && cropped is null )
		{
			TempData[ "Message" ] = SaveChanges.NothingChanged;
			return RedirectToPage( "/Admin/Pros/Index", new { site = AdminSite.Club } );
		}

		await db.SaveChangesAsync();

		if ( cropped is { } croppedId )
		{
			await drafts.SyncMediaFilesAsync( [ croppedId ] );
		}

		TempData[ "Message" ] = adding
			? $"Added {pro.Name}. They're disabled until Enabled in the row menu shows them on the public site."
			: $"Saved {pro.Name}.";

		return RedirectToPage( "/Admin/Pros/Index", new { site = AdminSite.Club } );
	}

	public async Task<IActionResult> OnPostPreviewAsync( [FromBody] PreviewRequest request )
	{
		Values = await DataValues.LoadAsync( db );
		var result = Render( request.Text );

		return new JsonResult( new { html = result.Html, problems = result.Problems.Select( p => new { message = p.Message, blocks = p.Blocks } ) } );
	}

	/// <summary>The pro's public page as the form now reads, for the live preview.</summary>
	public async Task<IActionResult> OnPostSitePreviewAsync()
	{
		var saved = Id is null ? null : await db.Pros.AsNoTracking().SingleOrDefaultAsync( p => p.Id == Id );
		var photo = Input.PhotoId is { } photoId ? await db.MediaFiles.AsNoTracking().SingleOrDefaultAsync( m => m.Id == photoId ) : null;

		if ( photo is not null && PhotoFocus.IsStep( Input.Crop ) )
		{
			photo.Focus = Input.Crop;
		}

		var pro = new Pro
		{
			Id = saved?.Id ?? 0,
			Slug = saved?.Slug ?? Input.Slug?.Trim() ?? "",
			Name = Input.Name?.Trim() ?? "",
			Role = Text( Input.Role ),
			Birthplace = Text( Input.Birthplace ),
			Resides = Text( Input.Resides ),
			Education = Text( Input.Education ),
			StartYear = Input.StartYear,
			PhotoId = photo?.Id,
			Photo = photo,
			Bio = Text( Input.Bio )
		};
		var sections = ProBio.For( pro.Bio, valuesCache.Get( db ).Texts( null ), Request.PathBase );
		return SitePreviewDocument.Result( this, "Public/_ProDetails", ( ProProfile.For( pro ), sections ) );
	}

	private void AddError( string property, string message ) =>
		ModelState.AddModelError( $"{nameof( Input )}.{property}", message );

	private StaffText.Result Render( string? text ) =>
		StaffText.Render( text, DataValues.ByName( Values ), preview: true, Request.PathBase );

	private async Task LoadFormAsync()
	{
		Photo = await ImagePicker.LoadAsync( media, $"{nameof( Input )}.{nameof( Input.PhotoId )}", Input.PhotoId, MediaFolder.ProsCode, MediaFolder.ProsCode );
		BioPreview = Render( Text( Input.Bio ) );
	}

	/// <returns>The tracked pro in the route; null when adding or not found.</returns>
	private async Task<Pro?> LoadAsync()
	{
		Values = await DataValues.LoadAsync( db );

		return Current = Id is null ? null : await db.Pros.SingleOrDefaultAsync( p => p.Id == Id );
	}

	[GeneratedRegex( @"^[a-z0-9]+(-[a-z0-9]+)*$" )]
	private static partial Regex SlugPattern();
}
