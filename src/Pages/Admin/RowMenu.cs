namespace Rtc.Web.Pages.Admin;

/// <summary>A list row's "…" menu, rendered by <c>_RowMenu</c>: Edit, any <paramref name="Links"/>, any <paramref name="Actions"/> and <paramref name="Dialogs"/> after a divider, then Delete through the confirm dialog.</summary>
/// <param name="Delete">Null for a row staff can't delete; the menu then holds no Delete.</param>
public sealed record RowMenu( string Name, string EditUrl, RowMenu.DeleteForm? Delete = null, string EditLabel = "Edit", IReadOnlyList<RowMenu.Link>? Links = null, IReadOnlyList<RowMenu.PostAction>? Actions = null, IReadOnlyList<RowMenu.DialogAction>? Dialogs = null )
{
	/// <param name="Handler">The page handler the Delete form posts to.</param>
	/// <param name="IdField">The form field name the handler binds the row's id from.</param>
	/// <param name="Label">The menu item's text, e.g. "Remove Update".</param>
	/// <param name="Button">The confirm dialog's button text.</param>
	public sealed record DeleteForm( string Handler, string IdField, int Id, string Confirm, string Title, string Label = "Delete", string Button = "Delete" );

	/// <param name="Icon">The <c>_AdminIcons</c> symbol id, e.g. <c>admin-i-flag</c>.</param>
	public sealed record Link( string Label, string Url, string Icon );

	/// <summary>A menu item that posts a form to <paramref name="Url"/> after the confirm dialog.</summary>
	/// <param name="Icon">The <c>_AdminIcons</c> symbol id.</param>
	/// <param name="Button">The confirm dialog's button text.</param>
	public sealed record PostAction( string Label, string Url, string Icon, string Confirm, string Title, string Button );

	/// <summary>A menu item that opens a modal already on the page.</summary>
	/// <param name="ModalId">The modal's element id, without <c>#</c>.</param>
	public sealed record DialogAction( string Label, string ModalId, string Icon );
}
