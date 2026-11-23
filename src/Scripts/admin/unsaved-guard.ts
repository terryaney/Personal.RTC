import { closest } from "./dom.js";

interface Guard {
	form: HTMLFormElement;
	initial: string;
}

/** A question asked after the unsaved-changes one when leaving the page; `url` is where a link or form goes, null for Back. */
export interface LeaveCheck {
	needed( url: URL | null ): boolean;
	ask( go: () => void, stay: () => void ): void;
}

const guards: Guard[] = [];
let leaving = false;
let stayAfterLeave = false;
let confirmLeave: ( action: () => void ) => void = action => action();
let leaveCheck: LeaveCheck | null = null;

export function setLeaveCheck( check: LeaveCheck ): void {
	leaveCheck = check;
}

// Leave Without Saving sets leaving, so staying at the next question must turn the guard back on.
const thenCheck = ( url: URL | null, go: () => void ) => {
	if ( leaveCheck?.needed( url ) ) {
		leaveCheck.ask( go, () => { leaving = false; } );
	}
	else {
		go();
	}
};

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
	if ( !modalElement || !leave ) return;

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

	// Back only shows the browser's own prompt, so once a form is dirty (or the leave check needs asking) an extra history entry for this page catches Back and shows a modal instead.
	// Chrome skips an entry pushed before the user interacts with the page, so the leave check's entry waits for a click or key press.
	let trapped = false;
	const push = () => {
		trapped = true;
		history.pushState( { adminGuard: true }, "", location.href );
	};
	const trap = ( activated = false ) => {
		if ( !trapped && ( isUnsaved() || ( activated && leaveCheck?.needed( null ) ) ) ) push();
	};
	forms.forEach( form => {
		form.addEventListener( "input", () => trap() );
		form.addEventListener( "change", () => trap() );
	} );
	trap();

	// A link or submit button pressed now navigates, and its entry would sit between this page and the next.
	const activate = ( e: Event ) => {
		if ( !closest( e.target, "a[href], [type=submit], form button:not([type])" ) ) trap( true );
	};
	document.addEventListener( "pointerdown", activate );
	document.addEventListener( "keydown", activate );

	// With the extra entry in place, a link replaces it instead of leaving it in the history.
	const navigate = ( href: string ) => {
		if ( trapped ) {
			location.replace( href );
		}
		else {
			location.href = href;
		}
	};

	window.addEventListener( "popstate", () => {
		if ( !trapped ) return;

		trapped = false;
		const unsaved = isUnsaved();
		if ( !unsaved && !leaveCheck?.needed( null ) ) {
			history.back();
			return;
		}

		push();
		const back = () => {
			trapped = false;
			history.go( -2 );
		};
		if ( unsaved ) {
			askLeave( () => thenCheck( null, back ) );
		}
		else {
			leaveCheck?.ask( back, () => { } );
		}
	} );

	document.addEventListener( "click", e => {
		const link = closest<HTMLAnchorElement>( e.target, "a[href]" );
		if ( !link || e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey || link.target === "_blank" ) return;

		const url = new URL( link.href, location.href );
		const samePage = url.origin === location.origin && url.pathname === location.pathname && url.search === location.search;
		if ( samePage && url.hash ) return;

		const unsaved = isUnsaved();
		const go = () => navigate( link.href );
		if ( !unsaved && !leaveCheck?.needed( url ) ) {
			if ( trapped ) {
				e.preventDefault();
				go();
			}
			return;
		}

		e.preventDefault();
		if ( unsaved ) {
			askLeave( () => thenCheck( url, go ) );
		}
		else {
			leaveCheck?.ask( go, () => { } );
		}
	} );

	// Another form (a row menu's Delete) would lose the unsaved changes; so would a guarded form while another one is dirty.
	// A form posting outside the page's section (Sign out) gets the leave check too.
	document.addEventListener( "submit", e => {
		const target = e.target;
		if ( !( target instanceof HTMLFormElement ) ) return;

		const url = new URL( target.getAttribute( "action" ) ?? location.href, location.href );
		const go = () => target.submit();
		if ( !isUnsaved() ) {
			if ( !leaveCheck?.needed( url ) ) return;

			e.preventDefault();
			e.stopImmediatePropagation();
			leaveCheck.ask( go, () => { } );
			return;
		}
		if ( guards.some( g => g.form === target ) && submitting( target ) ) return;

		e.preventDefault();
		e.stopImmediatePropagation();
		askLeave( () => thenCheck( url, go ) );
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
