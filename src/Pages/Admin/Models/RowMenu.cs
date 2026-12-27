namespace Rtc.Web.Pages.Admin;

/// <param name="Delete">Null for a row staff can't delete; the menu then holds no Delete.</param>
public sealed record RowMenu( string Name, string EditUrl, RowMenu.DeleteForm? Delete = null, string EditLabel = "Edit", IReadOnlyList<RowMenu.Link>? Links = null, IReadOnlyList<RowMenu.PostAction>? Actions = null, IReadOnlyList<RowMenu.DialogAction>? Dialogs = null, IReadOnlyList<RowMenu.Toggle>? Toggles = null, IReadOnlyList<RowMenu.Submenu>? Flyouts = null, RowMenu.ScriptAction? Script = null )
{
	/// <param name="Icon">The <c>_AdminIcons</c> symbol id.</param>
	/// <param name="Dialog">Set for an item that opens its modal itself in place of a flyout; <paramref name="Items"/> is then empty.</param>
	public sealed record Submenu( string Label, string Icon, IReadOnlyList<SubmenuItem> Items, bool Disabled = false, string? Note = null, SubmenuDialog? Dialog = null );

	/// <param name="Subtext">Muted text under the label, e.g. a session's dates.</param>
	/// <param name="Items">Set for an item that opens a nested flyout.</param>
	/// <param name="Disabled">Shows the item disabled, with no action.</param>
	public sealed record SubmenuItem( string Label, string? Url = null, SubmenuDialog? Dialog = null, bool DividerBefore = false, string? Heading = null,
		string? Subtext = null, IReadOnlyList<SubmenuItem>? Items = null, bool Disabled = false );
	public sealed record SubmenuDialog( string Id, string Data, bool Disabled = false, string? DisabledReason = null );

	/// <summary>A menu item ticked while <paramref name="On"/>; clicking it posts to <paramref name="Url"/> at once, with no confirm.</summary>
	/// <param name="DisabledTip">Set when the item can't be used now, saying why; the item is then disabled.</param>
	public sealed record Toggle( string Label, string Url, bool On, string? DisabledTip = null );

	/// <param name="Handler">The page handler the Delete form posts to.</param>
	/// <param name="IdField">The form field name the handler binds the row's id from.</param>
	/// <param name="Label">The menu item's text, e.g. "Remove Update".</param>
	/// <param name="Button">The confirm dialog's button text.</param>
	/// <param name="DisabledTip">Set when the row can't be deleted now, saying why; the item is then disabled.</param>
	/// <param name="Strong">Bold text the confirm shows before <paramref name="Confirm"/>; null for none.</param>
	/// <param name="List">A bulleted list the confirm shows after <paramref name="Confirm"/>; null for none.</param>
	public sealed record DeleteForm( string Handler, string IdField, int Id, string Confirm, string Title, string Label = "Delete", string Button = "Delete", string? DisabledTip = null, string? Strong = null, ConfirmList? List = null );

	/// <param name="Icon">The <c>_AdminIcons</c> symbol id, e.g. <c>admin-i-flag</c>.</param>
	/// <param name="DisabledTip">Set when the link can't be used now, saying why; the item is then disabled.</param>
	public sealed record Link( string Label, string Url, string Icon, bool NewTab = false, string? DisabledTip = null );

	/// <summary>A menu item the page's script handles, found by <c>data-menu-action</c>.</summary>
	/// <param name="Icon">The <c>_AdminIcons</c> symbol id.</param>
	/// <param name="DisabledTip">Set when the item can't be used now, saying why; the item is then disabled.</param>
	/// <param name="DisabledNote">The same in a few words, muted under the disabled item.</param>
	public sealed record ScriptAction( string Label, string Action, string Icon, string? DisabledTip = null, string? DisabledNote = null );

	/// <summary>A menu item that posts a form to <paramref name="Url"/> after the confirm dialog.</summary>
	/// <param name="Icon">The <c>_AdminIcons</c> symbol id.</param>
	/// <param name="Button">The confirm dialog's button text.</param>
	/// <param name="Danger">Red in the menu, with the red confirm.</param>
	/// <param name="DisabledTip">Set when the item can't be used now, saying why; the item is then disabled.</param>
	public sealed record PostAction( string Label, string Url, string Icon, string Confirm, string Title, string Button, bool Danger = false, string? DisabledTip = null );

	/// <summary>A menu item that opens a modal already on the page.</summary>
	/// <param name="ModalId">The modal's element id, without <c>#</c>.</param>
	/// <param name="Review">Opens the AI Brochure Import modal at its review instead of its steps.</param>
	public sealed record DialogAction( string Label, string ModalId, string Icon, bool Review = false );
}
