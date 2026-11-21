import { closest } from "./dom.js";

// data-guard="dirty" marks a form re-shown with validation errors: its values aren't saved yet.
export function startUnsavedGuard(): void {
	const form = document.querySelector<HTMLFormElement>( "form[data-guard]" );
	const modalElement = document.getElementById( "leave-modal" );
	const leave = modalElement?.querySelector( "[data-leave]" );
	if ( !form || !modalElement || !leave ) return;

	const modal = bootstrap.Modal.getOrCreateInstance( modalElement );
	const state = () => new URLSearchParams( [ ...new FormData( form ) ].map( ( [ name, value ] ) => [ name, String( value ) ] ) ).toString();
	const initial = state();
	let leaving = false;
	let proceed: ( () => void ) | null = null;

	const isDirty = () => !leaving && ( form.dataset.guard === "dirty" || state() !== initial );

	const confirmLeave = ( action: () => void ) => {
		proceed = action;
		modal.show();
	};

	form.addEventListener( "submit", () => { leaving = true; } );

	// Back only shows the browser's own prompt, so once the form is dirty an extra history entry for this page catches Back and shows this modal instead.
	let trapped = false;
	const trap = () => {
		if ( !trapped && isDirty() ) {
			trapped = true;
			history.pushState( { adminGuard: true }, "" );
		}
	};
	form.addEventListener( "input", trap );
	form.addEventListener( "change", trap );
	trap();

	window.addEventListener( "popstate", () => {
		if ( !trapped ) return;

		trapped = false;
		if ( !isDirty() ) {
			history.back();
			return;
		}
		trap();
		confirmLeave( () => {
			trapped = false;
			history.go( -2 );
		} );
	} );

	document.addEventListener( "click", e => {
		const link = closest<HTMLAnchorElement>( e.target, "a[href]" );
		if ( !link || e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey || link.target === "_blank" ) return;

		const url = new URL( link.href, location.href );
		const samePage = url.origin === location.origin && url.pathname === location.pathname && url.search === location.search;
		if ( ( samePage && url.hash ) || !isDirty() ) return;

		e.preventDefault();
		confirmLeave( () => { location.href = link.href; } );
	} );

	document.addEventListener( "submit", e => {
		const target = e.target;
		if ( target === form || !( target instanceof HTMLFormElement ) || !isDirty() ) return;

		e.preventDefault();
		confirmLeave( () => target.submit() );
	}, true );

	leave.addEventListener( "click", () => {
		leaving = true;
		modal.hide();
		proceed?.();
	} );

	// Reload and closing the tab can only show the browser's own prompt.
	window.addEventListener( "beforeunload", e => {
		if ( isDirty() ) {
			e.preventDefault();
		}
	} );
}
