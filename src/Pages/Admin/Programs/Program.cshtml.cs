using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Programs;

/// <summary>The program editor's first step: the program's own fields. Adding a program starts here.</summary>
public sealed partial class ProgramModel( RtcDbContext db ) : ProgramStepModel( db )
{
	public sealed class ProgramInput
	{
		public const string NameRule = "Enter 1 to 100 characters, not used by another program here.";
		public const string SlugRule = "Use 1 to 80 lowercase letters, numbers and dashes (like junior-development), not used by another program here.";
		public const string KeyRule = DataValues.SiteKeyRule;
		public const string PublicPriceRule = "Enter an amount from $0 to $10,000, more than Price, or leave it blank.";

		[Required, StringLength( 100 ), Rule( NameRule )]
		public string Name { get; set; } = "";

		/// <summary>Only when adding; a saved program's slug never changes.</summary>
		[Rule( SlugRule ), Display( Name = "URL" )]
		public string? Slug { get; set; }

		[StringLength( 50 ), RegularExpression( DataValues.KeyPattern ), Rule( KeyRule ), Display( Name = "Data Value Key" )]
		public string? Key { get; set; }

		[StringLength( 50 ), Rule( "Use 50 characters or fewer, or leave it blank." ), Display( Name = "Medium Name" )]
		public string? MediumName { get; set; }

		[StringLength( 50 ), Rule( "Use 50 characters or fewer, or leave it blank." ), Display( Name = "Short Name" )]
		public string? ShortName { get; set; }

		[Range( 0, 10000 ), Rule( "Enter an amount from $0 to $10,000, or leave it blank." )]
		public decimal? Price { get; set; }

		[Range( 0, 10000 ), Rule( PublicPriceRule ), Display( Name = "Public Price" )]
		public decimal? PublicPrice { get; set; }

		[StringLength( 50 ), Rule( "Use 50 characters or fewer, or leave it blank." ), Display( Name = "Per" )]
		public string? PriceUnit { get; set; }

		[Required, Rule( "Pick Required or Not Required." )]
		public ProgramMembership? Membership { get; set; } = ProgramMembership.NotRequired;

		[Display( Name = "Record Drop In Names" )]
		public bool RecordDropInNames { get; set; }

		[Range( 1, 200 ), Rule( "Enter a number from 1 to 200, or leave it blank for no limit." ), Display( Name = "Maximum Drop-Ins" )]
		public int? MaxDropIns { get; set; }

		[Display( Name = "Do Not List Publicly" )]
		public bool Hidden { get; set; }

		[StringLength( 10000 ), Rule( StaffText.Rule ), Display( Name = "Description" )]
		public string? Lede { get; set; }

		[StringLength( 10000 ), Rule( ProgramText.ListRule ), Display( Name = "Take Note List" )]
		public string? Notes { get; set; }
	}

	public sealed record PreviewRequest( string? Text );

	public const string ListHelp = "Optional markdown list (<code>- Item</code>) shown under Please Take Note on the program's page. See 'Formatting' for guidance.";

	/// <summary>When adding, from Add Program's menu; a saved program's group comes from the program.</summary>
	[BindProperty( SupportsGet = true )]
	public ProgramGroup Group { get; set; }

	[BindProperty]
	public ProgramInput Input { get; set; } = new();

	public override Step CurrentStep => Step.Details;
	public IReadOnlyList<DataValues.UseLocation> KeyUsedIn { get; private set; } = [];
	public DataKeyUsage? Usage { get; private set; }
	private IReadOnlyList<DataValues.Use> uses = [];
	private string? valuePrefix;

	public UsageChip FieldUsage( string field ) => UsageChip.Value( field, uses, valuePrefix is null ? [] : [ valuePrefix + field ] );

	public StaffText.Result LedePreview { get; private set; } = new( "", [] );

	public StaffText.Result NotesPreview { get; private set; } = new( "", [] );

	public override ProgramGroup ProgramGroup => Current?.Group ?? Group;

	public string Heading => Id is null ? $"Add {ProgramGroup} Program" : "Edit Program";

	public override string CrumbTitle => string.IsNullOrWhiteSpace( Input.Name ) ? Heading : Input.Name.Trim();

	/// <summary>The public page's path before the slug, e.g. "/rtc/indoor/programs/".</summary>
	public string PublicPathPrefix => $"{Request.PathBase}/{SiteCode}/programs/";

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is not { } program ) return Id is null ? PageWithForm() : NotFound();

		Input = new ProgramInput
		{
			Name = program.Name,
			Slug = program.Slug,
			Key = program.Key,
			MediumName = program.MediumName,
			ShortName = program.ShortName,
			Price = Dollars( program.PriceCents ),
			PublicPrice = Dollars( program.PublicPriceCents ),
			PriceUnit = program.PriceUnit,
			Membership = program.Membership,
			RecordDropInNames = program.RecordDropInNames,
			MaxDropIns = program.MaxDropIns,
			Hidden = program.Hidden,
			Lede = program.Lede,
			Notes = program.Notes
		};

		await LoadUsageAsync( program );
		return PageWithForm();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var program = await LoadAsync();

		if ( Id is not null && program is null ) return NotFound();

		var siteId = await Db.Sites.Where( s => s.Code == SiteCode ).Select( s => s.Id ).SingleAsync();
		var name = Input.Name?.Trim() ?? "";
		var others = Db.SitePrograms.Where( p => p.SiteId == siteId && !p.IsDeleted && p.Id != Id );
		var key = Text( Input.Key );
		if ( program is not null ) await LoadUsageAsync( program );
		if ( key != program?.Key )
		{
			if ( KeyUsedIn.Count > 0 ) AddError( nameof( Input.Key ), DataValues.KeyLockedNote( KeyUsedIn ) );
			if ( key is not null && await others.AnyAsync( p => p.Key == key ) ) AddError( nameof( Input.Key ), ProgramInput.KeyRule );
			if ( key is not null && await Db.PriceGroups.AnyAsync( g => g.SiteId == siteId && g.Key == "program" ) ) AddError( nameof( Input.Key ), "Change the Pro Shop group key 'program' before adding program keys." );
			if ( valuePrefix is not null && StaffText.TokenNames( $"{Input.Lede}\n{Input.Notes}" ).Any( n => n.StartsWith( valuePrefix, StringComparison.OrdinalIgnoreCase ) ) )
			{
				AddError( nameof( Input.Key ), "The program text uses this key. Save the text without those references before changing it." );
			}
		}

		if ( name.Length > 0 && await others.AnyAsync( p => p.Name == name ) )
		{
			AddError( nameof( Input.Name ), ProgramInput.NameRule );
		}

		var slug = Input.Slug?.Trim() ?? "";
		if ( program is null && ( slug.Length is 0 or > 80 || !SlugPattern().IsMatch( slug ) || await others.AnyAsync( p => p.Slug == slug ) ) )
		{
			AddError( nameof( Input.Slug ), ProgramInput.SlugRule );
		}

		if ( Input.PublicPrice is { } pub && ( Input.Price is not { } price || pub <= price ) )
		{
			AddError( nameof( Input.PublicPrice ), ProgramInput.PublicPriceRule );
		}

		var notes = Text( Input.Notes );
		if ( Input.RecordDropInNames && ( Input.Price is null || !string.Equals( Input.PriceUnit?.Trim(), "Visit", StringComparison.OrdinalIgnoreCase ) ) )
		{
			AddError( nameof( Input.RecordDropInNames ), "Enter a Price per Visit to record drop-in attendance." );
		}
		if ( !Input.RecordDropInNames )
		{
			ModelState.Remove( $"{nameof( Input )}.{nameof( Input.MaxDropIns )}" );
		}
		if ( !ProgramText.IsList( notes ) || Render( notes ).Blocks )
		{
			AddError( nameof( Input.Notes ), ProgramText.ListRule );
		}

		if ( Render( Text( Input.Lede ) ).Blocks )
		{
			AddError( nameof( Input.Lede ), StaffText.Rule );
		}

		if ( !ModelState.IsValid ) return PageWithForm();

		var adding = program is null;

		if ( program is null )
		{
			var lastSort = await Db.SitePrograms.Where( p => p.SiteId == siteId && p.Group == Group ).MaxAsync( p => (int?)p.Sort ) ?? 0;
			program = new SiteProgram { SiteId = siteId, Group = Group, Slug = slug, Name = "", Sort = lastSort + 1, Active = false };
			program.Schedules = [ new ProgramSchedule { Key = program.NewScheduleKey(), Name = "Default Schedule" } ];
			Db.SitePrograms.Add( program );
		}

		Apply( program );
		program.Key = key;


		if ( adding )
		{
			await Db.SaveChangesAsync();
			TempData[ "Message" ] = $"Added {program.Name}. It stays Disabled until it has levels and weekly hours.";
		}
		else
		{
			await SaveAsync( program, $"Saved {program.Name}'s details." );
		}

		return Continue( program );
	}

	public async Task<IActionResult> OnPostPreviewAsync( [FromBody] PreviewRequest request )
	{
		await LoadAsync();
		var result = Render( request.Text );

		return new JsonResult( new { html = result.Html, problems = result.Problems.Select( p => new { message = p.Message, blocks = p.Blocks } ) } );
	}

	/// <summary>The program's public page with the Details as the form now reads; nothing is saved.</summary>
	public async Task<IActionResult> OnPostSitePreviewAsync( [FromServices] SiteValuesCache valuesCache, [FromServices] TimeProvider time )
	{
		if ( await LoadAsync() is not { } program ) return NotFound();

		Apply( program );

		return await SitePreviewAsync( program, valuesCache, time );
	}

	private void Apply( SiteProgram program )
	{
		program.Name = Input.Name?.Trim() ?? "";
		program.MediumName = Text( Input.MediumName );
		program.ShortName = Text( Input.ShortName );
		program.PriceCents = Cents( Input.Price );
		program.PublicPriceCents = Cents( Input.PublicPrice );
		program.PriceUnit = Text( Input.PriceUnit );
		program.Membership = Input.Membership ?? program.Membership;
		program.RecordDropInNames = Input.RecordDropInNames;
		program.MaxDropIns = Input.RecordDropInNames ? Input.MaxDropIns : null;
		program.Hidden = Input.Hidden;
		program.Lede = Text( Input.Lede );
		program.Notes = Text( Input.Notes );
	}

	private PageResult PageWithForm()
	{
		LedePreview = Render( Text( Input.Lede ) );
		NotesPreview = Render( Text( Input.Notes ) );
		return Page();
	}

	private async Task LoadUsageAsync( SiteProgram program )
	{
		valuePrefix = DataValues.ProgramPrefix( SiteCode, program.Key );
		if ( valuePrefix is null ) return;

		uses = await DataValues.LoadUsesAsync( Db );
		KeyUsedIn = DataValues.UsedUnder( uses, valuePrefix );
		Usage = await DataKeyUsage.LoadAsync( Db, uses, program.Name, [ valuePrefix ], Request.PathBase );
	}

	[GeneratedRegex( @"^[a-z0-9]+(-[a-z0-9]+)*$" )]
	private static partial Regex SlugPattern();
}
