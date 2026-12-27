import { closest, dropFocusOnHide } from "./dom.js";
import { saveOrProblems, showProblems } from "./problems.js";

interface State { started: string | null; day: string | null; now: string | null; tooSoon: boolean }
interface Saved { title: string; text: string; open: boolean }

/** Start or End Desk Shift: a [data-desk-shift] button asks the server which one applies each time the dialog opens. */
export function startDeskShift(): void {
	const dialog = document.querySelector<HTMLElement>( "[data-desk-shift-dialog]" );
	if ( !dialog ) return;

	const part = <T extends HTMLElement>( name: string ) => dialog.querySelector<T>( `[data-shift-${ name }]` )!;
	const form = dialog.querySelector( "form" )!;
	const typed = dialog.querySelector<HTMLInputElement>( "[data-field=at]" )!;
	const now = part<HTMLInputElement>( "now" );
	const other = part<HTMLInputElement>( "other" );
	const save = part<HTMLButtonElement>( "save" );
	const token = dialog.querySelector<HTMLInputElement>( "input[name=__RequestVerificationToken]" )!.value;
	const reload = dialog.dataset.reload === "true";
	let state: State | null = null;
	let saved = false;

	dropFocusOnHide( dialog );

	const draw = () => {
		const ending = state?.started != null;
		const late = state?.day != null;
		const verb = late ? "Ended at" : ending ? "End at" : "Start at";
		saved = false;
		part( "title" ).textContent = ending ? "End Desk Shift" : "Start Desk Shift";
		part( "choose" ).hidden = false;
		part( "done" ).hidden = true;
		part( "cancel" ).hidden = false;
		part( "started" ).hidden = !ending;
		part( "started-at" ).textContent = state?.started ?? "";
		part( "day" ).textContent = late ? ` on ${ state!.day }` : "";
		part( "late" ).hidden = !late;
		dialog.querySelectorAll( "[data-shift-verb]" ).forEach( label => { label.textContent = verb; } );
		part( "now-row" ).hidden = !state?.now;
		part( "now-at" ).textContent = state?.now ?? "";
		part( "too-soon" ).hidden = !state?.tooSoon;
		now.disabled = !state?.now || state.tooSoon;
		now.checked = !now.disabled;
		other.checked = now.disabled;
		other.hidden = late;
		typed.value = "";
		save.textContent = ending ? "End Shift" : "Start Shift";
		save.hidden = !state;
		save.disabled = false;
		showProblems( dialog, [] );
	};

	const open = async () => {
		try {
			const response = await fetch( dialog.dataset.state!, { headers: { Accept: "application/json" } } );
			state = response.ok && !response.redirected ? await response.json() as State : null;
		}
		catch {
			state = null;
		}
		draw();
		if ( !state ) {
			part( "title" ).textContent = "Desk Shift";
			part( "choose" ).hidden = true;
			part( "done" ).hidden = false;
			part( "done" ).textContent = "Your desk shift couldn't be read. Reload the page and try again.";
		}
		bootstrap.Modal.getOrCreateInstance( dialog ).show();
	};

	document.addEventListener( "click", e => {
		if ( closest( e.target, "[data-desk-shift]" ) ) void open();
	} );
	dialog.addEventListener( "shown.bs.modal", () => ( other.checked ? typed : save ).focus() );
	typed.addEventListener( "input", () => { other.checked = true; } );
	other.addEventListener( "change", () => typed.focus() );

	form.addEventListener( "submit", async e => {
		e.preventDefault();
		if ( saved ) {
			bootstrap.Modal.getOrCreateInstance( dialog ).hide();
			return;
		}
		if ( save.disabled || !state ) return;

		save.disabled = true;
		const { response, problems } = await saveOrProblems( state.started ? dialog.dataset.end! : dialog.dataset.start!, { at: other.checked ? typed.value : state.now }, token );
		if ( problems ) {
			save.disabled = false;
			showProblems( dialog, problems );
			return;
		}
		if ( reload ) {
			window.location.reload();
			return;
		}

		const result = await response!.json() as Saved;
		saved = true;
		part( "title" ).textContent = result.title;
		part( "choose" ).hidden = true;
		part( "done" ).hidden = false;
		part( "done" ).textContent = result.text;
		part( "cancel" ).hidden = true;
		save.textContent = "Done";
		save.disabled = false;
		save.focus();
		document.querySelectorAll( "[data-desk-shift]" ).forEach( button => { button.textContent = result.open ? "End Desk Shift" : "Start Desk Shift"; } );
	} );
}