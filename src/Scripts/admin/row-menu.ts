import { closest } from "./dom.js";

export function startRowMenus(): void {
	// The table card scrolls sideways, which would clip an absolutely placed menu.
	document.querySelectorAll( "[data-row-menu], [data-fixed-menu]" ).forEach( button => bootstrap.Dropdown.getOrCreateInstance( button, {
		popperConfig: config => ( { ...config, strategy: "fixed" } )
	} ) );

	// Bootstrap closes an open menu before the row's click handler runs, so a click that only closes a menu is noted first.
	let rowMenuWasOpen = false;
	document.addEventListener( "click", () => rowMenuWasOpen = !!document.querySelector( ".admin-row-menu-panel.show" ), true );

	// A click anywhere on a row with an .admin-row-link opens it, except on its controls or within a finger's width of the grip and row menu.
	document.addEventListener( "click", e => {
		const row = closest( e.target, ".admin-table > tbody > tr" );
		const link = row?.querySelector<HTMLAnchorElement>( ".admin-row-link" );
		if ( !row || !link || rowMenuWasOpen || e.button !== 0 || closest( e.target, "a, button, input, select, textarea, label, form, .dropdown-menu" ) || getSelection()?.toString() ) return;

		const controls = [ ...row.querySelectorAll( "[data-drag], [data-row-menu]" ) ].map( control => control.getBoundingClientRect() );
		if ( controls.length > 0 && e.clientX < Math.max( ...controls.map( r => r.right ) ) + 12 && e.clientY < Math.max( ...controls.map( r => r.bottom ) ) + 12 ) return;

		if ( e.ctrlKey || e.metaKey ) {
			window.open( link.href, "_blank" );
			return;
		}
		link.click();
	} );
}
