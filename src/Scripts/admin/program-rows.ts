import { closest } from "./dom.js";

export const esc = ( text: string ) => text.replace( /[&<>"']/g, c => ( { "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;" } )[ c ]! );
export const plain = ( text: string ) => text.replace( /\*\*|__|^- /gm, "" ).replace( /\[([^\]]+)\]\([^)]+\)/g, "$1" );
export const icon = ( id: string ) => `<svg aria-hidden="true"><use href="#${id}" /></svg>`;
export const changed = ( form: HTMLFormElement ) => form.dispatchEvent( new Event( "change" ) );

export const stateChip = ( state: string ) => ( { new: [ "New", "admin-chip-success" ], edited: [ "Edited", "admin-chip-warning" ], deleted: [ "Deleted", "admin-chip-danger" ] } as Record<string, string[]> )[ state ];

export function startMenus( root: HTMLElement ): void {
	root.querySelectorAll<HTMLElement>( "[data-row-menu]" ).forEach( button => bootstrap.Dropdown.getOrCreateInstance( button, {
		popperConfig: config => ( { ...config, strategy: "fixed" } )
	} ) );
}

/** What takes Escape before the page does. */
export const openAbove = ".dropdown-menu.show, .modal.show, .popover.show, .admin-tp";

export interface RowEditor {
	/** Opens the editor in place of <paramref name="row"/>, or as a new row at the end (or start) of <paramref name="body"/>. */
	open( row: HTMLTableRowElement | null, body: HTMLElement, atStart?: boolean ): void;
	close(): void;
	/** The row standing in for the one being edited; new rows go before it. */
	readonly place: HTMLTableRowElement | null;
}

// A grid row edited in place: the form's one editor moves into a row under the grid's row, which hides, and every other control in the page dims and stops
// (inert) until Cancel or Done. Its fields have no names, so they don't post; Done writes them to the row. The form counts as unsaved meanwhile.
export function startRowEditor( form: HTMLFormElement, editor: HTMLElement, columns: number,
	fill: ( row: HTMLTableRowElement | null ) => void, done: ( row: HTMLTableRowElement | null ) => boolean ): RowEditor {
	const home = editor.parentElement!;
	const homeNext = editor.nextSibling;
	const locked: HTMLElement[] = [];
	let editing: HTMLTableRowElement | null = null;
	let place: HTMLTableRowElement | null = null;
	let guardWas = "";

	const lockOne = ( element: Element ) => {
		if ( !( element instanceof HTMLElement ) || element.inert ) return;
		element.inert = true;
		element.classList.add( "admin-locked" );
		locked.push( element );
	};

	// The page bar's buttons stop too.
	const lock = ( keep: Element ) => {
		const main = keep.closest( "main" );
		for ( let node: Element | null = keep; node && node !== main; node = node.parentElement ) {
			[ ...node.parentElement?.children ?? [] ].filter( sibling => sibling !== node ).forEach( lockOne );
		}
		document.querySelectorAll( ".admin-subnav-actions" ).forEach( lockOne );
	};

	const close = () => {
		if ( !place ) return;

		locked.splice( 0 ).forEach( element => {
			element.inert = false;
			element.classList.remove( "admin-locked" );
		} );
		editor.hidden = true;
		home.insertBefore( editor, homeNext );
		place.remove();
		place = null;
		form.dataset.guard = guardWas;
		changed( form );

		const row = editing;
		editing = null;
		if ( row?.isConnected ) {
			row.hidden = false;
			row.querySelector<HTMLElement>( ".admin-row-link" )?.focus( { preventScroll: true } );
		}
	};

	const open = ( row: HTMLTableRowElement | null, body: HTMLElement, atStart = false ) => {
		close();
		editing = row;
		place = document.createElement( "tr" );
		place.className = "admin-row-edit";
		const cell = place.insertCell();
		cell.colSpan = columns;
		cell.append( editor );
		editor.hidden = false;
		if ( row ) {
			row.after( place );
			row.hidden = true;
		}
		else if ( atStart ) {
			body.prepend( place );
		}
		else {
			body.append( place );
		}

		fill( row );
		lock( place );
		guardWas = form.dataset.guard ?? "clean";
		form.dataset.guard = "dirty";
		changed( form );
		place.scrollIntoView( { block: "nearest" } );
		editor.querySelector<HTMLInputElement>( "[data-edit-input]" )?.focus( { preventScroll: true } );
	};

	editor.addEventListener( "click", e => {
		if ( closest( e.target, "[data-row-cancel]" ) ) close();
		else if ( closest( e.target, "[data-row-done]" ) && done( editing ) ) close();
	} );
	// On window: Bootstrap marks Escape handled on a closed picker. Anything open over the row takes it first.
	window.addEventListener( "keydown", e => {
		if ( e.key !== "Escape" || e.defaultPrevented || !place || document.querySelector( openAbove ) ) return;
		e.preventDefault();
		e.stopPropagation();
		close();
	}, true );

	return { open, close, get place() { return place; } };
}

// The Schedule picker, shown with two or more schedules: one option per [data-schedule-pane], named from its name box or data-name, with an Edited chip while the pane's
// posted fields differ from when the page loaded (or <paramref name="status"/> says so), or Deleted. Call it once the panes' fields are written.
export function startSchedulePicker( form: HTMLFormElement, status: ( index: number ) => "deleted" | "edited" | "" = () => "" ) {
	const select = form.querySelector<HTMLSelectElement>( "select[data-schedule-pick]" );
	if ( !select ) return null;

	const panes = () => [ ...form.querySelectorAll<HTMLElement>( "[data-schedule-pane]" ) ];
	const fields = ( pane: HTMLElement ) => [ ...pane.querySelectorAll<HTMLInputElement>( "input[name], textarea[name]" ) ].map( input => `${input.name}=${input.value}` ).join( "&" );
	const loaded = panes().map( fields );
	let current = Math.max( 0, panes().findIndex( pane => !pane.hidden ) );

	const nameOf = ( pane: HTMLElement, i: number ) =>
		pane.querySelector<HTMLInputElement>( "[data-schedule-name]" )?.value.trim() || pane.dataset.name || `Schedule ${i + 1}`;

	const draw = () => {
		form.querySelector<HTMLElement>( "[data-schedule-pick-box]" )!.hidden = panes().length < 2;
		form.querySelectorAll<HTMLElement>( "[data-schedule-one]" ).forEach( note => { note.hidden = panes().length > 1; } );
		select.replaceChildren( ...panes().map( ( pane, i ) => {
			const option = new Option( nameOf( pane, i ), String( i ), i === current, i === current );
			const state = status( i );
			if ( state === "deleted" ) {
				option.dataset.chip = "Deleted";
				option.dataset.chipTone = "danger";
			}
			else if ( state === "edited" || loaded[ i ] !== fields( pane ) ) {
				option.dataset.chip = "Edited";
			}
			return option;
		} ) );
		select.dispatchEvent( new Event( "picker:refresh" ) );
	};

	const show = ( index: number ) => {
		current = index;
		panes().forEach( ( pane, i ) => { pane.hidden = i !== index; } );
		draw();
	};

	select.addEventListener( "change", () => show( Number( select.value ) ) );
	form.addEventListener( "input", draw );
	form.addEventListener( "change", e => {
		if ( e.target !== select ) draw();
	} );

	// An error's link to a field in another schedule opens it first, so the browser can scroll to it.
	document.addEventListener( "click", e => {
		const link = closest<HTMLAnchorElement>( e.target, "[data-form-errors] a[href^='#']" );
		const target = link ? document.getElementById( link.hash.slice( 1 ) ) : null;
		const at = target ? panes().findIndex( pane => pane.contains( target ) ) : -1;
		if ( at >= 0 && at !== current ) show( at );
	} );

	// A form shown again with errors opens the first schedule that has one.
	const withError = panes().findIndex( pane => pane.querySelector( ".is-invalid, .field-validation-error" ) );
	show( withError >= 0 ? withError : current );

	return { show, draw };
}

// While a chip's panel is open the rest of the page is inert, and a clear backdrop takes a click outside it, which cancels.
// The backdrop answers the click, not mousedown, so the click can't land on the row underneath once the page is live again.
export function holdPanel( panel: HTMLElement, cancel: () => void ): () => void {
	const backdrop = document.createElement( "div" );
	backdrop.className = "admin-tp-backdrop";
	backdrop.addEventListener( "click", cancel );
	const held = [ ...document.body.children ].filter( ( element ): element is HTMLElement => element instanceof HTMLElement && element !== panel && !element.inert );
	held.forEach( element => { element.inert = true; } );
	panel.before( backdrop );
	return () => {
		backdrop.remove();
		held.forEach( element => { element.inert = false; } );
	};
}

// A small panel under a chip (a session's dates): one open at a time. A click outside it, Escape or its Cancel closes it.
export function startChipPanel() {
	let panel: HTMLElement | null = null;
	let onClose: ( () => void ) | null = null;
	let anchor: HTMLElement | null = null;
	let release = () => { };

	const close = () => {
		if ( !panel ) return false;

		release();
		panel.remove();
		panel = null;
		anchor?.setAttribute( "aria-expanded", "false" );
		const then = onClose;
		onClose = null;
		then?.();
		return true;
	};

	const open = ( at: HTMLElement, html: string, label: string, closed: () => void ) => {
		close();
		anchor = at;
		onClose = closed;
		panel = document.createElement( "div" );
		panel.className = "admin-tp";
		panel.setAttribute( "role", "dialog" );
		panel.setAttribute( "aria-label", label );
		panel.innerHTML = html;
		document.body.append( panel );

		const box = at.getBoundingClientRect();
		panel.style.left = `${Math.max( 8, Math.min( box.left + scrollX, scrollX + document.documentElement.clientWidth - panel.offsetWidth - 8 ) )}px`;
		panel.style.top = `${box.bottom + scrollY + 6}px`;
		at.setAttribute( "aria-expanded", "true" );
		release = holdPanel( panel, () => {
			const from = anchor;
			close();
			from?.focus( { preventScroll: true } );
		} );
		return panel;
	};

	document.addEventListener( "keydown", e => {
		if ( e.key !== "Escape" || !panel ) return;

		e.preventDefault();
		const at = anchor;
		close();
		at?.focus( { preventScroll: true } );
	}, true );

	return { open, close, get isOpen() { return panel !== null; } };
}
