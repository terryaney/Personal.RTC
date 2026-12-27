import { closest, dropFocusOnHide, esc } from "./dom.js";
import { syncDateBoxes } from "./date-picker.js";
import { adminLook, makePicker, publicLook, syncPickers } from "./picker.js";
import { saveOrProblems, showProblems } from "./problems.js";

interface State { date: string; strings: string[] }
interface Saved { title: string; player: string; racquet: string; strings: string }

/** Strung a Racquet: a [data-strung] button opens a blank dialog. It logs today, or on the Employees grid (data-then) the date chosen. */
export function startStrung(): void {
	const dialog = document.querySelector<HTMLElement>( "[data-strung-dialog]" );
	if ( !dialog ) return;

	const part = <T extends HTMLElement>( name: string ) => dialog.querySelector<T>( `[data-strung-${ name }]` )!;
	const form = dialog.querySelector( "form" )!;
	const fields = [ ...dialog.querySelectorAll<HTMLInputElement | HTMLSelectElement>( "[data-field]" ) ];
	const strings = [ ...dialog.querySelectorAll<HTMLSelectElement>( "[data-strung-strings]" ) ];
	const save = part<HTMLButtonElement>( "save" );
	const token = dialog.querySelector<HTMLInputElement>( "input[name=__RequestVerificationToken]" )!.value;
	const then = dialog.dataset.then;
	let saved = false;

	fields.forEach( field => { if ( field instanceof HTMLSelectElement ) makePicker( field, then ? adminLook : publicLook ); } );
	dropFocusOnHide( dialog );

	const view = ( done: boolean, title: string, button: string ) => {
		saved = done;
		part( "title" ).textContent = title;
		part( "choose" ).hidden = done;
		part( "done" ).hidden = !done;
		part( "cancel" ).hidden = done;
		save.textContent = button;
		save.disabled = false;
	};

	const open = async () => {
		fields.forEach( field => { field.value = field.dataset.default ?? ""; } );
		syncDateBoxes( dialog );
		view( false, "Strung a Racquet", "Record" );
		showProblems( dialog, [] );
		bootstrap.Modal.getOrCreateInstance( dialog ).show();

		try {
			const response = await fetch( dialog.dataset.state!, { headers: { Accept: "application/json" } } );
			if ( !response.ok || response.redirected ) throw new Error();
			const state = await response.json() as State;
			if ( !then ) part( "date" ).textContent = state.date;
			strings.forEach( select => {
				select.replaceChildren( select.options[ 0 ], ...state.strings.map( name => new Option( name, name ) ) );
				select.value = "";
			} );
			syncPickers();
		}
		catch {
			showProblems( dialog, [ { field: null, message: "The string list couldn't be read. Reload the page and try again." } ] );
		}
	};

	document.addEventListener( "click", e => {
		if ( closest( e.target, "[data-strung]" ) ) void open();
	} );
	dialog.addEventListener( "shown.bs.modal", () => dialog.querySelector<HTMLElement>( "[data-picker-toggle]" )!.focus() );

	form.addEventListener( "submit", async e => {
		e.preventDefault();
		if ( saved ) {
			bootstrap.Modal.getOrCreateInstance( dialog ).hide();
			return;
		}
		if ( save.disabled ) return;

		save.disabled = true;
		const { response, problems } = await saveOrProblems( dialog.dataset.save!, Object.fromEntries( fields.map( field => [ field.dataset.field!, field.value ] ) ), token );
		if ( problems ) {
			save.disabled = false;
			showProblems( dialog, problems );
			return;
		}

		if ( then ) {
			location.assign( then );
			return;
		}

		const result = await response!.json() as Saved;
		part( "done" ).innerHTML = `<b>${ esc( result.player ) }</b>, ${ esc( result.racquet ) }<br>${ esc( result.strings ) }`;
		view( true, result.title, "Done" );
		save.focus();
	} );
}
