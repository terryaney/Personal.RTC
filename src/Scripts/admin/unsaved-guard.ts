import { closest } from "./dom.js";

interface Guard {
	form: HTMLFormElement;
	initial: string;
}

const guards: Guard[] = [];
let leaving = false;
let stayAfterLeave = false;
let confirmLeave: ( action: () => void ) => void = action => action();

const state = ( form: HTMLFormElement ) => new URLSearchParams( [ ...new FormData( form ) ].map( ( [ name, value ] ) => [ name, String( value ) ] ) ).toString();

// data-guard="dirty" marks a form re-shown with validation errors: its values aren't saved yet.
const dirty = ( guard: Guard ) => guard.form.dataset.guard === "dirty" || state( guard.form ) !== guard.initial;

export function isUnsaved( form?: HTMLFormElement ): boolean {
	return !leaving && guards.some( guard => ( !form || guard.form === form ) && dirty( guard ) );
}

export function markSaved( form: HTMLFormElement ): void {
	const guard = guards.find( g => g.form === form );
	if ( !guard ) return;

	form.dataset.guard = "clean";
	guard.initial = state( form );
}

// inPage: the action only hides a view, so the guard keeps watching; the action must mark every form saved first (markSaved).
export function leaveUnsaved( action: () => void, inPage = false ): void {
	if ( isUnsaved() ) {
		stayAfterLeave = inPage;
		confirmLeave( action );
	}
	else {
		action();
	}
}

export function startUnsavedGuard(): void {
	const forms = [ ...document.querySelectorAll<HTMLFormElement>( "form[data-guard]" ) ];
	const modalElement = document.getElementById( "leave-modal" );
	const leave = modalElement?.querySelector( "[data-leave]" );
	if ( forms.length === 0 || !modalElement || !leave ) return;

	const modal = bootstrap.Modal.getOrCreateInstance( modalElement );
	let proceed: ( () => void ) | null = null;
	forms.forEach( form => guards.push( { form, initial: state( form ) } ) );

	confirmLeave = action => {
		proceed = action;
		modal.show();
	};
	const askLeave = ( action: () => void ) => {
		stayAfterLeave = false;
		confirmLeave( action );
	};

	// A guarded form's own submit saves it; a confirm dialog's OK submits without a submit event.
	const submitting = ( form: HTMLFormElement ) => !guards.some( guard => guard.form !== form && dirty( guard ) );
	document.addEventListener( "submit", e => {
		const form = e.target;
		if ( e.defaultPrevented || !( form instanceof HTMLFormElement ) || !guards.some( g => g.form === form ) ) return;
		if ( submitting( form ) ) {
			leaving = true;
		}
	} );
	forms.forEach( form => form.addEventListener( "admin:confirmed", () => { leaving = true; } ) );

	// Back only shows the browser's own prompt, so once a form is dirty an extra history entry for this page catches Back and shows this modal instead.
	let trapped = false;
	const trap = () => {
		if ( !trapped && isUnsaved() ) {
			trapped = true;
			history.pushState( { adminGuard: true }, "", location.href );
		}
	};
	forms.forEach( form => {
		form.addEventListener( "input", trap );
		form.addEventListener( "change", trap );
	} );
	trap();

	window.addEventListener( "popstate", () => {
		if ( !trapped ) return;

		trapped = false;
		if ( !isUnsaved() ) {
			history.back();
			return;
		}
		trap();
		askLeave( () => {
			trapped = false;
			history.go( -2 );
		} );
	} );

	document.addEventListener( "click", e => {
		const link = closest<HTMLAnchorElement>( e.target, "a[href]" );
		if ( !link || e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey || link.target === "_blank" ) return;

		const url = new URL( link.href, location.href );
		const samePage = url.origin === location.origin && url.pathname === location.pathname && url.search === location.search;
		if ( ( samePage && url.hash ) || !isUnsaved() ) return;

		e.preventDefault();
		askLeave( () => { location.href = link.href; } );
	} );

	// Another form (a row menu's Delete) would lose the unsaved changes; so would a guarded form while another one is dirty.
	document.addEventListener( "submit", e => {
		const target = e.target;
		if ( !( target instanceof HTMLFormElement ) || !isUnsaved() ) return;
		if ( guards.some( g => g.form === target ) && submitting( target ) ) return;

		e.preventDefault();
		e.stopImmediatePropagation();
		askLeave( () => target.submit() );
	}, true );

	leave.addEventListener( "click", () => {
		leaving = true;
		modal.hide();
		proceed?.();
		leaving = !stayAfterLeave;
		stayAfterLeave = false;
	} );

	// Reload and closing the tab can only show the browser's own prompt.
	window.addEventListener( "beforeunload", e => {
		if ( isUnsaved() ) {
			e.preventDefault();
		}
	} );
}
