namespace Rtc.Web.Pages.Admin.Maintenance;

/// <summary>The AI Brochure Import dialog of a site in Seasonal Maintenance Mode.</summary>
/// <param name="BrochureDocumentId">The site's Brochure, listed first in the document picker.</param>
/// <param name="HasReview">Results have been processed or applied, so the dialog can open on their review.</param>
public sealed record BrochureImport( MaintenanceChecklist Checklist, IReadOnlyList<Document> Documents, int? BrochureDocumentId, bool HasReview )
{
	public string ModalId => Checklist.ImportModalId;

	public string SiteCode => Checklist.SiteCode;

	public string SiteName => Checklist.SiteName;

	public FileDrop Drop => new( $"{ModalId}-drop", "Add the AI's Results", "Drop the file here or select it from your computer.", [ "json" ], 1 );

	public IEnumerable<Document> PickerDocuments => Documents.OrderBy( d => d.Id == BrochureDocumentId ? 0 : 1 ).ThenBy( d => d.Title );
}
