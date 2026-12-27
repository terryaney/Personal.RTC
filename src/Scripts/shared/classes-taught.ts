import { closest, dropFocusOnHide, esc } from "./dom.js";
import { syncDateBoxes } from "./date-picker.js";
import { makePicker, publicLook, syncPickers } from "./picker.js";
import { saveOrProblems, showProblems } from "./problems.js";

interface Item { id: number; party: boolean; title: string; shortTitle: string; detail: string | null; courts: string; time: string; full: number; logged: number | null; processed: boolean; note: string | null }
interface Pick { on: boolean; minutes: string | null }
interface Saved { title: string; text: string; lines: string[] }

/** Classes Taught: a [data-classes-taught] button opens it on today. Ticks are kept while the date changes, so one Record can cover several days. */
export function startClassesTaught(): void {
	const dialog = document.querySelector<HTMLElement>( "[data-classes-taught-dialog]" );
	if ( !dialog ) return;

	const part = <T extends HTMLElement>( name: string ) => dialog.querySelector<T>( `[data-taught-${ name }]` )!;
	const form = dialog.querySelector( "form" )!;
	const day = part<HTMLInputElement | HTMLSelectElement>( "day" );
	const list = part( "list" );
	const save = part<HTMLButtonElement>( "save" );
	const cancel = part<HTMLButtonElement>( "cancel" );
	const token = dialog.querySelector<HTMLInputElement>( "input[name=__RequestVerificationToken]" )!.value;
	const items = new Map<number, Item & { date: string }>();
	const picks = new Map<number, Pick>();
	/** The minutes each open input started from, which Escape puts back. */
	const before = new Map<number, string | null>();
	const today = day.value;
	let view: "choose" | "confirm" | "done" = "choose";
	if ( day instanceof HTMLSelectElement ) makePicker( day, publicLook );
	dropFocusOnHide( dialog );

	const on = ( item: Item ) => picks.get( item.id )?.on ?? item.logged !== null;
	const typed = ( item: Item ) => picks.get( item.id )?.minutes ?? String( item.logged ?? item.full );
	/** The typed minutes when they can show as a link; null keeps the input open. The server does the real check. */
	const minutes = ( item: Item ) => {
		const text = typed( item ).trim();
		return text === "" ? item.full : /^\d+$/.test( text ) && +text >= 1 && +text <= item.full ? +text : null;
	};

	const pick = ( item: Item, next: Pick ) => {
		picks.set( item.id, next );
		if ( next.on ? item.logged !== null && minutes( item ) === item.logged : item.logged === null ) picks.delete( item.id );
		const added = [ ...picks ].filter( ( [ id, p ] ) => p.on && items.get( id )!.logged === null ).length;
		save.textContent = added ? `Record ${ added }` : "Record";
	};

	const length = ( item: Item, open: boolean ) => {
		if ( open ) return `<input class="form-control form-control-sm" inputmode="numeric" autocomplete="off" value="${ esc( typed( item ) ) }" data-minutes="${ item.id }" data-field="minutes-${ item.id }" aria-label="${ esc( `Minutes taught, ${ item.title }` ) }"><span>of ${ item.full } min</span>`;
		const taught = minutes( item ) ?? item.full;
		const enabled = on( item ) && !item.processed;
		return `<button type="button" class="hours-edit-length" data-edit-minutes="${ item.id }"${ enabled ? ' title="Change the minutes you taught"' : " disabled" }>${ taught < item.full ? `${ taught } of ${ item.full }` : item.full } min${ item.processed ? "" : '<svg aria-hidden="true"><use href="#rtc-i-pencil"></use></svg>' }</button>`;
	};
	const row = ( item: Item ) => {
		const detail = [ item.detail, item.processed ? "Processed by accounting" : null ].filter( Boolean ).join( " · " );
		return `<div class="hours-class${ item.processed ? " is-locked" : "" }"><label class="hours-class-main"><input class="form-check-input" type="checkbox" data-class="${ item.id }"${ on( item ) ? " checked" : "" }${ item.processed ? " disabled" : "" }>
			<span class="hours-class-name" title="${ esc( item.title ) }"><b class="hours-long">${ esc( item.title ) }</b><b class="hours-short">${ esc( item.shortTitle ) }</b>${ detail ? `<small>${ esc( detail ) }</small>` : "" }</span>
			<span class="hours-when"><span>${ esc( item.courts ) }</span><span>${ item.time }</span></span></label>
			<div class="hours-length" data-length="${ item.id }">${ length( item, on( item ) && !item.processed && minutes( item ) === null ) }</div></div>`;
	};
	const showLength = ( item: Item, open: boolean ) => { list.querySelector( `[data-length="${ item.id }"]` )!.innerHTML = length( item, open ); };

	const draw = ( shown: Item[] ) => {
		const classes = shown.filter( item => !item.party );
		const parties = shown.filter( item => item.party );
		list.innerHTML = shown.length === 0 ? `<p class="mt-3 mb-0">${ day.value === today ? "No classes have started yet today." : "No classes ran that day." }</p>`
			: `<div class="hours-class hours-class-head" aria-hidden="true"><div class="hours-class-main"><span></span><span>Class</span><span class="hours-when"><span>Courts</span><span>Time</span></span></div><div class="hours-length">Duration</div></div>`
				+ classes.map( row ).join( "" ) + ( parties.length ? `<div class="hours-group">Birthday Parties</div>${ parties.map( row ).join( "" ) }` : "" );
	};

	const load = async () => {
		const date = day.value;
		if ( !date ) {
			draw( [] );
			return;
		}
		if ( date > today ) {
			list.innerHTML = '<p class="mt-2 mb-0 text-danger" role="alert">Can only record classes that have already happened.</p>';
			return;
		}
		if ( !list.childElementCount ) list.innerHTML = '<p class="mt-3 mb-0">Loading...</p>';
		try {
			const url = new URL( dialog.dataset.list!, location.href );
			url.searchParams.set( "date", date );
			const response = await fetch( url, { headers: { Accept: "application/json" } } );
			if ( !response.ok || response.redirected ) throw new Error();
			const shown = await response.json() as Item[];
			if ( date !== day.value ) return;
			shown.forEach( item => items.set( item.id, { ...item, date } ) );
			draw( shown );
		}
		catch {
			if ( date === day.value ) list.innerHTML = '<p class="mt-3 mb-0">The classes couldn\'t be loaded. Reload the page and try again.</p>';
		}
	};

	const show = ( next: typeof view, title: string, button: string, back: string | null, html = "" ) => {
		view = next;
		part( "title" ).textContent = title;
		part( "choose" ).hidden = next !== "choose";
		part( "done" ).hidden = next === "choose";
		part( "done" ).innerHTML = html;
		save.textContent = button;
		save.classList.toggle( "btn-danger", next === "confirm" );
		save.classList.toggle( "btn-primary", next !== "confirm" );
		save.disabled = false;
		cancel.hidden = back === null;
		cancel.textContent = back ?? "";
	};
	const choose = () => {
		const added = [ ...picks ].filter( ( [ id, p ] ) => p.on && items.get( id )!.logged === null ).length;
		show( "choose", "Classes Taught", added ? `Record ${ added }` : "Record", "Cancel" );
	};
	const bullets = ( lines: string[] ) => `<ul class="hours-done">${ lines.map( line => `<li>${ esc( line ) }</li>` ).join( "" ) }</ul>`;

	const record = async () => {
		save.disabled = true;
		const { response, problems } = await saveOrProblems( dialog.dataset.save!, { picks: [ ...picks ].map( ( [ id, p ] ) => ( { id, on: p.on, minutes: p.minutes } ) ) }, token );
		if ( problems ) {
			choose();
			problems.forEach( ( { field } ) => {
				const item = field?.startsWith( "minutes-" ) ? items.get( Number( field.slice( 8 ) ) ) : undefined;
				if ( item && list.querySelector( `[data-edit-minutes="${ item.id }"]` ) ) showLength( item, true );
			} );
			showProblems( dialog, problems );
			return;
		}
		if ( dialog.dataset.reload === "true" ) {
			window.location.reload();
			return;
		}

		const result = await response!.json() as Saved;
		show( "done", result.title, "Done", null, `<p class="mb-2">${ esc( result.text ) }</p>${ bullets( result.lines ) }` );
		save.focus();
	};

	document.addEventListener( "click", e => {
		if ( !closest( e.target, "[data-classes-taught]" ) ) return;
		items.clear();
		picks.clear();
		before.clear();
		list.replaceChildren();
		day.value = today;
		if ( day instanceof HTMLSelectElement ) syncPickers();
		else syncDateBoxes( dialog );
		void load();
		choose();
		showProblems( dialog, [] );
		bootstrap.Modal.getOrCreateInstance( dialog ).show();
	} );
	cancel.addEventListener( "click", () => {
		if ( view === "confirm" ) choose();
		else bootstrap.Modal.getOrCreateInstance( dialog ).hide();
	} );
	day.addEventListener( "change", () => void load() );

	list.addEventListener( "change", e => {
		const box = closest<HTMLInputElement>( e.target, "[data-class]" );
		if ( !box ) return;
		const item = items.get( Number( box.dataset.class ) )!;
		pick( item, { on: box.checked, minutes: null } );
		showLength( item, false );
		showProblems( dialog, [] );
	} );
	list.addEventListener( "click", e => {
		const button = closest( e.target, "[data-edit-minutes]" );
		if ( !button ) return;
		const id = Number( button.dataset.editMinutes );
		before.set( id, picks.get( id )?.minutes ?? null );
		showLength( items.get( id )!, true );
		list.querySelector<HTMLInputElement>( `[data-minutes="${ button.dataset.editMinutes }"]` )!.select();
	} );
	list.addEventListener( "input", e => {
		const input = closest<HTMLInputElement>( e.target, "[data-minutes]" );
		if ( input ) pick( items.get( Number( input.dataset.minutes ) )!, { on: true, minutes: input.value } );
	} );
	list.addEventListener( "focusout", e => {
		const input = closest<HTMLInputElement>( e.target, "[data-minutes]" );
		if ( !input?.isConnected ) return;
		const item = items.get( Number( input.dataset.minutes ) )!;
		if ( minutes( item ) !== null ) showLength( item, false );
	} );
	list.addEventListener( "keydown", e => {
		const input = e.key === "Enter" ? closest<HTMLInputElement>( e.target, "[data-minutes]" ) : null;
		if ( !input ) return;
		e.preventDefault();
		const id = input.dataset.minutes;
		const item = items.get( Number( id ) )!;
		if ( minutes( item ) !== null ) showLength( item, false );
		list.querySelector<HTMLElement>( `[data-edit-minutes="${ id }"], [data-minutes="${ id }"]` )?.focus();
	} );

	// On window, ahead of the modal's own Escape. A calendar or picker that is open takes it first.
	window.addEventListener( "keydown", e => {
		if ( e.key !== "Escape" || e.defaultPrevented || view !== "choose" || dialog.querySelector( ".dropdown-menu.show" ) ) return;
		const input = closest<HTMLInputElement>( e.target, "[data-minutes]" ) ?? list.querySelector<HTMLInputElement>( "[data-minutes]" );
		if ( !input || !list.contains( input ) ) return;
		e.preventDefault();
		e.stopPropagation();
		const item = items.get( Number( input.dataset.minutes ) )!;
		pick( item, { on: true, minutes: before.get( item.id ) ?? null } );
		showLength( item, false );
		showProblems( dialog, [] );
		list.querySelector<HTMLElement>( `[data-edit-minutes="${ item.id }"]` )?.focus();
	}, true );

	form.addEventListener( "submit", e => {
		e.preventDefault();
		if ( save.disabled ) return;
		if ( view === "done" ) {
			bootstrap.Modal.getOrCreateInstance( dialog ).hide();
			return;
		}

		const removed = view === "confirm" ? [] : [ ...picks ].filter( ( [ , p ] ) => !p.on ).map( ( [ id ] ) => items.get( id )! );
		if ( removed.length === 0 ) {
			void record();
			return;
		}
		const day = ( date: string ) => new Date( `${ date }T00:00` ).toLocaleDateString( "en-US", { weekday: "short", month: "short", day: "numeric" } );
		show( "confirm", "Remove Logged Classes?", "Remove", "Back", `<p class="mb-2">You unchecked ${ removed.length === 1 ? "a class" : `${ removed.length } classes` } you already logged:</p>`
			+ bullets( removed.map( item => `${ item.title }, ${ day( item.date ) } ${ item.time }${ item.note ? `. Its note goes too: "${ item.note }"` : "" }` ) )
			+ ( picks.size > removed.length ? '<p class="mt-3 mb-0">Your other changes are saved at the same time.</p>' : "" ) );
		save.focus();
	} );
}
