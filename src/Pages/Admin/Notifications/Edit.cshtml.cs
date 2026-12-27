using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Notifications;

public sealed class EditModel( RtcDbContext db, Microsoft.Extensions.Options.IOptionsMonitor<RtcOptions> options ) : PageModel
{
	public sealed class NotificationInput
	{
		[StringLength( 200 ), Display( Name = "Subject" )]
		public string? Subject { get; set; }

		[StringLength( 4000 ), Rule( StaffText.Rule ), Display( Name = "Intro" )]
		public string? Intro { get; set; }

		[StringLength( 4000 ), Rule( StaffText.Rule ), Display( Name = "Closing" )]
		public string? Closing { get; set; }
	}

	/// <param name="Html">The whole email with sample values.</param>
	/// <param name="Problems">Unknown values and the like in the subject, intro or closing.</param>
	public sealed record Preview( string Html, IReadOnlyList<StaffText.Problem> Problems );

	[BindProperty( SupportsGet = true )]
	public NotificationKind Kind { get; set; }

	[BindProperty]
	public NotificationInput Input { get; set; } = new();

	public NotificationTexts.Info Info { get; private set; } = null!;

	public bool IsSignature => Kind == NotificationKind.Signature;

	public Preview Letter { get; private set; } = new( "", [] );

	/// <summary>The Data Values pane: the booking tokens, then every Dashboard data value.</summary>
	public IReadOnlyList<DataValues.Value> Values { get; private set; } = [];

	private IReadOnlyDictionary<string, string?> samples = new Dictionary<string, string?>();

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !KindFound ) return NotFound();

		var text = ( await NotificationTexts.LoadAsync( db ) )[ Kind ];
		Info = NotificationTexts.For( Kind );
		Input = new NotificationInput { Subject = text.Subject, Intro = text.Intro, Closing = text.Closing };
		Letter = await PreviewAsync();

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		if ( !KindFound ) return NotFound();

		Info = NotificationTexts.For( Kind );
		var subject = Text( Input.Subject )?.ReplaceLineEndings( " " ) ?? "";
		var intro = Text( Input.Intro ) ?? "";
		var closing = Text( Input.Closing );
		Letter = await PreviewAsync();

		if ( !IsSignature && subject.Length == 0 ) ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Subject )}", "Enter a subject." );
		if ( UnknownInSubject().Any() ) ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Subject )}", "Use only the values Data Values lists." );
		if ( intro.Length == 0 ) ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Intro )}", IsSignature ? "Enter the signature." : "Enter the intro." );
		if ( Blocks( Input.Intro ) ) ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Intro )}", StaffText.Rule );
		if ( Blocks( Input.Closing ) ) ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Closing )}", StaffText.Rule );

		if ( !ModelState.IsValid ) return Page();

		var row = await db.Notifications.SingleOrDefaultAsync( n => n.Kind == Kind );
		if ( row is null )
		{
			row = new Notification { Kind = Kind };
			db.Notifications.Add( row );
		}

		row.Subject = IsSignature ? "" : subject;
		row.Intro = intro;
		row.Closing = IsSignature ? null : closing;

		if ( !SaveChanges.Any( db ) )
		{
			TempData[ "Message" ] = SaveChanges.NothingChanged;
			return RedirectToPage( "/Admin/Notifications/Index", new { site = AdminSite.Club } );
		}

		await db.SaveChangesAsync();
		TempData[ "Message" ] = $"Saved {Info.Title}.";

		return RedirectToPage( "/Admin/Notifications/Index", new { site = AdminSite.Club } );
	}

	/// <summary>The live Email Preview, from the form as staff type.</summary>
	public async Task<IActionResult> OnPostLetterAsync()
	{
		if ( !KindFound ) return NotFound();

		var letter = await PreviewAsync();

		return new JsonResult( new { html = letter.Html, problems = letter.Problems.Select( p => new { message = p.Message, blocks = p.Blocks } ) } );
	}

	/// <returns>The email as the form now words it, with sample values; the saved signature unless this is the signature.</returns>
	private async Task<Preview> PreviewAsync()
	{
		Info = NotificationTexts.For( Kind );
		var texts = await NotificationTexts.LoadAsync( db );
		var dashboard = await DataValues.LoadAsync( db );
		Values = [ .. NotificationTexts.PaneValues(), .. dashboard ];
		var values = samples = NotificationTexts.SampleValues( DataValues.ByName( dashboard ) );
		var text = new Notification { Kind = Kind, Subject = Input.Subject ?? "", Intro = Input.Intro ?? "", Closing = Input.Closing };
		var signature = IsSignature ? text : texts[ NotificationKind.Signature ];
		var details = IsSignature ? Info.Sample : [ .. Info.Sample, NotificationTexts.LinkRow( Kind, Url.Content( "~/courts/indoor" ) ) ];
		var letter = NotificationLetter.Build( NotificationTexts.For( options.CurrentValue, text ), signature, "Morgan", values, NotificationTexts.For( options.CurrentValue, details ) );

		var problems = UnknownInSubject().Select( name => new StaffText.Problem( $"Unknown value in the subject: {name}", true ) )
			.Concat( NotificationLetter.Render( Input.Intro, values, preview: true ).Problems )
			.Concat( NotificationLetter.Render( Input.Closing, values, preview: true ).Problems )
			.DistinctBy( p => p.Message )
			.ToList();

		return new Preview( letter.Html, problems );
	}

	private IEnumerable<string> UnknownInSubject() => IsSignature ? []
		: StaffText.TokenNames( Input.Subject ).Where( name => !samples.ContainsKey( name ) ).Distinct();

	private bool Blocks( string? markdown ) => NotificationLetter.Render( markdown, samples, preview: true ).Blocks;

	// An unknown kind in the URL binds as the enum's first value, so the binding error is what marks it.
	private bool KindFound => ModelState.GetFieldValidationState( nameof( Kind ) ) != ModelValidationState.Invalid && Enum.IsDefined( Kind );
}
