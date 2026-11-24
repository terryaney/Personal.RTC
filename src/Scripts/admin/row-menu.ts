import { closest } from "./dom.js";

export function startRowMenus(): void {
	// The table card scrolls sideways, which would clip an absolutely placed menu.
	document.querySelectorAll( "[data-row-menu], [data-fixed-menu]" ).forEach( button => bootstrap.Dropdown.getOrCreateInstance( button, {
		popperConfig: config => ( { ...config, strategy: "fixed" } )
	} ) );

	// A flyout (Move To) opens on hover, a click or →, and closes on ←; stopping the click keeps Bootstrap from closing the whole menu.
	document.addEventListener( "click", e => {
		const toggle = closest<HTMLButtonElement>( e.target, ".admin-submenu-toggle" );
		if ( !toggle ) return;

		e.stopPropagation();
		const open = toggle.parentElement!.classList.toggle( "is-open" );
		toggle.setAttribute( "aria-expanded", String( open ) );
	} );
	document.addEventListener( "keydown", e => {
		const submenu = closest( e.target, ".admin-submenu" );
		const toggle = submenu?.querySelector<HTMLButtonElement>( ".admin-submenu-toggle" );
		if ( !submenu || !toggle ) return;

		if ( e.key === "ArrowRight" && e.target === toggle ) {
			e.preventDefault();
			e.stopPropagation();
			submenu.classList.add( "is-open" );
			toggle.setAttribute( "aria-expanded", "true" );
			submenu.querySelector<HTMLElement>( ".admin-submenu-panel .dropdown-item" )?.focus();
		}
		else if ( e.key === "ArrowLeft" && e.target !== toggle ) {
			e.preventDefault();
			e.stopPropagation();
			submenu.classList.remove( "is-open" );
			toggle.setAttribute( "aria-expanded", "false" );
			toggle.focus();
		}
	}, true );
	document.addEventListener( "hidden.bs.dropdown", e => {
		( e.target as Element | null )?.parentElement?.querySelectorAll( ".admin-submenu.is-open" ).forEach( submenu => submenu.classList.remove( "is-open" ) );
	} );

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
