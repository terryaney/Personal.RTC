import { closest } from "./dom.js";
import { startRowEditor } from "./program-rows.js";
import { syncDateBoxes } from "../shared/date-picker.js";
import { syncPickers } from "../shared/picker.js";
import { saveOrProblems, showProblems } from "../shared/problems.js";

/** A staff log's grid: rows edited in place, each saved on its own. The server checks the values and returns every problem. */
export function startLogGrid(): void {
	const grid = document.querySelector<HTMLElement>( "[data-log-grid]" );
	const editor = document.querySelector<HTMLElement>( "[data-log-editor]" );
	const guard = document.querySelector<HTMLFormElement>( "[data-log-guard]" );
	if ( !grid || !editor || !guard ) return;

	const rows = grid.querySelector<HTMLElement>( "[data-log-rows]" )!;
	const fields = [ ...editor.querySelectorAll<HTMLInputElement>( "[data-field]" ) ];
	const token = guard.querySelector<HTMLInputElement>( "input[name=__RequestVerificationToken]" )!.value;
	const button = editor.querySelector<HTMLButtonElement>( "[data-row-done]" )!;

	const fill = ( row: HTMLTableRowElement | null ) => {
		const values = row ? JSON.parse( row.dataset.logValues! ) as Record<string, string> : {};
		fields.forEach( field => {
			const value = values[ field.dataset.field! ] ?? field.dataset.default ?? "";
			// A typed or since-removed choice isn't among the picker's options.
			if ( field instanceof HTMLSelectElement && ![ ...field.options ].some( o => o.value === value ) ) {
				field.add( new Option( values[ `${ field.dataset.field }Text` ] ?? value, value ) );
			}
			field.value = value;
		} );
		button.textContent = row?.dataset.logDone ?? "Save";
		const kind = row?.dataset.logKind ?? "other";
		editor.querySelectorAll<HTMLElement>( "[data-log-kinds]" ).forEach( part => { part.hidden = part.dataset.logKinds !== kind; } );
		editor.querySelectorAll<HTMLElement>( "[data-log-copy]" ).forEach( copy => {
			const from = row?.querySelector( `[data-log-from="${ copy.dataset.logCopy }"]` );
			copy.replaceChildren( ...from ? from.cloneNode( true ).childNodes : [ copy.dataset.default ?? "" ] );
		} );
		syncDateBoxes( editor );
		syncPickers();
		showProblems( editor, [] );
	};

	const save = async ( row: HTMLTableRowElement | null ) => {
		button.disabled = true;
		const url = new URL( grid.dataset.logSave!, location.href );
		if ( row ) url.searchParams.set( "id", row.dataset.logRow! );
		const { problems } = await saveOrProblems( url.href, Object.fromEntries( fields.map( field => [ field.dataset.field!, field.value ] ) ), token );
		button.disabled = false;
		if ( problems ) {
			showProblems( editor, problems );
			return;
		}

		guard.dataset.guard = "clean";
		if ( row ) location.reload();
		else location.assign( grid.dataset.logFirstPage! );
	};

	// The save answers later, so the editor stays open until the page reloads.
	const edit = startRowEditor( guard, editor, Number( grid.dataset.logColumns ), fill, row => {
		if ( !button.disabled ) void save( row );
		return false;
	} );

	rows.addEventListener( "click", e => {
		const link = closest( e.target, "a[href^='#']:is(.admin-row-link, .dropdown-item)" );
		const row = link?.closest<HTMLTableRowElement>( "[data-log-row]" );
		if ( !row ) return;
		e.preventDefault();
		edit.open( row, rows );
		const first = link!.getAttribute( "href" ) === "#note" ? "[data-field=note]" : "[data-edit-input]";
		[ ...editor.querySelectorAll<HTMLElement>( first ) ].find( input => input.offsetParent )?.focus( { preventScroll: true } );
	} );
	document.querySelector( "[data-log-add]" )?.addEventListener( "click", () => edit.open( null, rows, true ) );
	editor.addEventListener( "keydown", e => {
		if ( e.key !== "Enter" || e.defaultPrevented || !closest( e.target, "input[data-field]" ) ) return;
		e.preventDefault();
		button.click();
	} );
}