using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Events;

/// <summary>One occurrence's fields, posted as <c>Occurrence.*</c> by a one-time event's form and by the occurrence editor; <c>_OccurrenceFields</c> renders them.</summary>
[EditsTable( nameof( EventOccurrence ) )]
public sealed class OccurrenceInput
{
	public const string LastDateRule = "Enter a date on or after First Day; the same day for a one-day event.";
	public const string DeadlineRule = "Enter a date on or before the last day, or leave it blank.";
	public const string DocumentRule = "Pick a document, or None.";

	[Required, Rule( "Enter the first day." ), Display( Name = "First Day" ), EditsColumn( nameof( EventOccurrence.FirstDate ) )]
	public DateOnly? FirstDate { get; set; }

	[Required, Rule( LastDateRule ), Display( Name = "Last Day" ), EditsColumn( nameof( EventOccurrence.LastDate ) )]
	public DateOnly? LastDate { get; set; }

	[Rule( DocumentRule ), Display( Name = "Entry Form" ), EditsColumn( nameof( EventOccurrence.EntryFormDocumentId ) )]
	public int? EntryFormDocumentId { get; set; }

	[Rule( DeadlineRule ), Display( Name = "Entry Deadline" )]
	public DateOnly? EntryDeadline { get; set; }

	[StringLength( 150 ), Rule( "Use 150 characters or fewer, or leave it blank." ), Display( Name = "Cost" ), EditsColumn( nameof( EventOccurrence.CostText ) )]
	public string? CostText { get; set; }

	[StringLength( 500 ), Rule( MediaLibrary.PickRule ), Display( Name = "Thumbnail" ), EditsColumn( nameof( EventOccurrence.ImagePath ) )]
	public string? ImagePath { get; set; }

	[StringLength( 10000 ), Rule( StaffText.Rule ), Display( Name = "Text" ), Markdown]
	public string? Body { get; set; }

	public static OccurrenceInput From( EventOccurrence occurrence ) => new()
	{
		FirstDate = occurrence.FirstDate,
		LastDate = occurrence.LastDate,
		EntryFormDocumentId = occurrence.EntryFormDocumentId,
		EntryDeadline = occurrence.EntryDeadline,
		CostText = occurrence.CostText,
		ImagePath = occurrence.ImagePath,
		Body = occurrence.Body
	};

	public void ApplyTo( EventOccurrence occurrence )
	{
		occurrence.FirstDate = FirstDate;
		occurrence.LastDate = LastDate;
		occurrence.EntryFormDocumentId = EntryFormDocumentId;
		occurrence.EntryDeadline = EntryDeadline;
		occurrence.CostText = Text( CostText );
		occurrence.ImagePath = Text( ImagePath );
		occurrence.Body = Text( Body );
	}

	/// <summary>Adds the rules the attributes can't check to <paramref name="modelState"/> under <c>Occurrence.*</c>.</summary>
	public async Task ValidateAsync( ModelStateDictionary modelState, IReadOnlyList<OccurrenceForm.Option> documents, StaffText.Result preview, MediaLibrary media )
	{
		void AddError( string property, string message ) => modelState.AddModelError( $"{OccurrenceForm.Prefix}.{property}", message );

		if ( preview.Blocks )
		{
			AddError( nameof( Body ), StaffText.Rule );
		}

		if ( FirstDate > LastDate )
		{
			AddError( nameof( LastDate ), LastDateRule );
		}

		if ( EntryDeadline > ( LastDate ?? FirstDate ) )
		{
			AddError( nameof( EntryDeadline ), DeadlineRule );
		}

		if ( EntryFormDocumentId is { } documentId && documents.All( d => d.Id != documentId ) )
		{
			AddError( nameof( EntryFormDocumentId ), DocumentRule );
		}

		if ( Text( ImagePath ) is { } image && !await media.ExistsAsync( image ) )
		{
			AddError( nameof( ImagePath ), MediaLibrary.PickRule );
		}
	}
}

/// <summary>What <c>_OccurrenceFields</c> needs besides the fields, passed in <c>ViewData[ ViewDataKey ]</c>.</summary>
/// <param name="ImagesUrl">The page's Images handler, which searches all media when the picker lists only some.</param>
public sealed record OccurrenceForm( IReadOnlyList<OccurrenceForm.Option> Documents, MediaLibrary.PickerList Images, string ImagesUrl, StaffText.Result Preview )
{
	public const string ViewDataKey = "OccurrenceForm";

	/// <summary>The property name both pages bind the fields to, so they post the same names.</summary>
	public const string Prefix = "Occurrence";

	public sealed record Option( int Id, string Text );
}
