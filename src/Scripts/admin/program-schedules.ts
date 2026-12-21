import { closest } from "./dom.js";
import { adminDateLook, makeDateBox } from "../shared/date-picker.js";
import { addStaffTextEditor } from "./staff-text.js";
import { markSaved } from "./unsaved-guard.js";
import { pickerPopper } from "../shared/picker.js";
import { changed, esc, icon, plain, startChipPanel, startMenus, startRowEditor, startSchedulePicker, stateChip } from "./program-rows.js";

interface DateRange { first: string; last: string; }
interface SessionValues { name: string; ranges: DateRange[]; skips: DateRange[]; notHeld: string[]; notes: string; }
interface Session extends SessionValues { state: string; original: SessionValues | null; }
interface SessionData { name: string; ranges: Partial<DateRange>[]; skips: Partial<DateRange>[]; notHeld?: string[]; notes: string; state: string; original: SessionData | null; }
interface WeeklyClass { key: string; item: string; note: string | null; line: string; }
interface ScheduleData { schedules: { classes: WeeklyClass[]; sessions: SessionData[] }[]; }
type List = "ranges" | "skips";
const none: Record<List, string> = { ranges: "No dates", skips: "No skips" };

const DAY = 86400000;
const date = ( text: string ) => new Date( `${text}T00:00` );
const iso = ( value: Date ) => `${value.getFullYear()}-${String( value.getMonth() + 1 ).padStart( 2, "0" )}-${String( value.getDate() ).padStart( 2, "0" )}`;
const addDays = ( text: string, days: number ) => iso( new Date( date( text ).getTime() + days * DAY ) );
const byFirst = ( a: DateRange, b: DateRange ) => a.first.localeCompare( b.first );
const ranges = ( list: Partial<DateRange>[] ) => list.map( r => ( { first: r.first ?? "", last: r.last ?? "" } ) );
const valuesOf = ( s: { name: string; ranges: Partial<DateRange>[]; skips: Partial<DateRange>[]; notHeld?: string[]; notes: string } ): SessionValues =>
	( { name: s.name, ranges: ranges( s.ranges ), skips: ranges( s.skips ), notHeld: [ ...s.notHeld ?? [] ], notes: s.notes ?? "" } );

export const dateText = ( range: DateRange ) => {
	if ( !range.first || !range.last ) return "";
	const first = date( range.first );
	const last = date( range.last );
	const short = ( d: Date ) => d.toLocaleDateString( "en-US", { month: "short", day: "numeric" } );
	if ( range.first === range.last ) return `${short( first )}, ${first.getFullYear()}`;
	return first.getFullYear() === last.getFullYear()
		? `${short( first )} - ${short( last )}, ${last.getFullYear()}`
		: `${short( first )}, ${first.getFullYear()} - ${short( last )}, ${last.getFullYear()}`;
};

// A range with its skipped days cut out, so the timeline draws them as gaps.
const segments = ( range: DateRange, skips: DateRange[] ) => skips.reduce<DateRange[]>( ( parts, skip ) => parts.flatMap( part =>
	skip.last < part.first || skip.first > part.last ? [ part ] : [
		...skip.first > part.first ? [ { first: part.first, last: addDays( skip.first, -1 ) } ] : [],
		...skip.last < part.last ? [ { first: addDays( skip.last, 1 ), last: part.last } ] : []
	] ), [ range ] );

// The Schedules step: a pane per schedule, each with its sessions grid drawn from the page's JSON and written to hidden inputs
// (Input.Schedules[i].Sessions[j].*) after every change, until Save and Continue.
export function startSchedules( form: HTMLFormElement ): void {
	const dataElement = document.querySelector<HTMLScriptElement>( "script[data-program-data]" );
	const template = document.querySelector<HTMLTemplateElement>( "template[data-schedule-template]" );
	const editor = form.querySelector<HTMLElement>( "[data-row-editor]" );
	const paneBox = form.querySelector<HTMLElement>( "[data-sched-panes]" );
	if ( !dataElement || !template || !editor || !paneBox ) return;

	const data = JSON.parse( dataElement.textContent ?? "{}" ) as ScheduleData;
	const schedules: Session[][] = data.schedules.map( s => s.sessions.map( x => ( {
		...valuesOf( x ), state: x.state, original: x.original ? valuesOf( x.original ) : null
	} ) ) );
	const classes: WeeklyClass[][] = data.schedules.map( s => s.classes ?? [] );
	const panes = () => [ ...form.querySelectorAll<HTMLElement>( "[data-schedule-pane]" ) ];
	const notHeldLines = ( p: number, keys: string[] ) => classes[ p ].filter( c => keys.includes( c.key ) ).map( c => c.line );

	const nameInput = editor.querySelector<HTMLInputElement>( "[data-edit-input='name']" )!;
	const notesInput = editor.querySelector<HTMLTextAreaElement>( "#session-notes" )!;
	const notesLink = editor.querySelector<HTMLElement>( "[data-notes-open]" )!;
	const notesBox = editor.querySelector<HTMLElement>( "[data-notes-box]" )!;
	const errors = { name: editor.querySelector<HTMLElement>( "[data-edit-error='name']" )!, ranges: editor.querySelector<HTMLElement>( "[data-edit-error='ranges']" )! };
	const chips = { ranges: editor.querySelector<HTMLElement>( "[data-chips='ranges']" )!, skips: editor.querySelector<HTMLElement>( "[data-chips='skips']" )! };
	const notHeldBox = editor.querySelector<HTMLElement>( "[data-not-held-box]" )!;
	const notHeldBtn = editor.querySelector<HTMLButtonElement>( "[data-not-held-btn]" )!;
	const notHeldFirst = editor.querySelector<HTMLElement>( "[data-not-held-text]" )!;
	const notHeldMore = editor.querySelector<HTMLElement>( "[data-not-held-more]" )!;
	const notHeldSearch = editor.querySelector<HTMLInputElement>( "[data-not-held-search]" )!;
	const notHeldItems = editor.querySelector<HTMLElement>( "[data-not-held-items]" )!;
	const notHeldPicker = bootstrap.Dropdown.getOrCreateInstance( notHeldBtn, { autoClose: "outside", popperConfig: pickerPopper( false ) } );

	const writeFields = ( p: number, notify = true ) => {
		const inputs: HTMLInputElement[] = [];
		const add = ( name: string, value: string ) => {
			const input = document.createElement( "input" );
			input.type = "hidden";
			input.name = name;
			input.value = value;
			inputs.push( input );
		};

		schedules[ p ].forEach( ( session, i ) => {
			const prefix = `Input.Schedules[${p}].Sessions[${i}]`;
			add( `${prefix}.Name`, session.name );
			add( `${prefix}.Notes`, session.notes );
			add( `${prefix}.State`, session.state );
			add( `${prefix}.Original`, session.original ? JSON.stringify( session.original ) : "" );
			session.ranges.forEach( ( r, j ) => { add( `${prefix}.Ranges[${j}].First`, r.first ); add( `${prefix}.Ranges[${j}].Last`, r.last ); } );
			session.skips.forEach( ( r, j ) => { add( `${prefix}.Skips[${j}].First`, r.first ); add( `${prefix}.Skips[${j}].Last`, r.last ); } );
			session.notHeld.forEach( ( key, j ) => add( `${prefix}.NotHeld[${j}]`, key ) );
		} );

		panes()[ p ].querySelector<HTMLElement>( "[data-schedule-fields]" )!.replaceChildren( ...inputs );
		if ( notify ) {
			changed( form );
		}
	};

	const dateLines = ( list: DateRange[], kind: List ) => {
		const lines = list.map( dateText ).filter( Boolean );
		return lines.length ? lines.map( esc ).join( "<br>" ) : `<span class="text-body-secondary">${none[ kind ]}</span>`;
	};

	const renderRows = ( p: number ) => {
		const pane = panes()[ p ];
		const sessions = schedules[ p ];
		const body = pane.querySelector<HTMLElement>( "tbody[data-rows]" )!;
		pane.querySelector<HTMLElement>( "[data-rows-card]" )!.hidden = sessions.length === 0;
		pane.querySelector<HTMLElement>( "[data-rows-none]" )!.hidden = sessions.length > 0;
		body.innerHTML = sessions.map( ( session, i ) => {
			const deleted = session.state === "deleted";
			const chip = stateChip( session.state );
			const notes = plain( session.notes );
			return `<tr data-id="${i}" data-name="${esc( session.name )}" data-session class="${deleted ? "admin-row-deleted" : ""}">
				<td><div class="admin-cell-sort">
					<div class="dropdown admin-row-menu">
						<button type="button" class="btn admin-row-menu-btn" data-row-menu data-bs-toggle="dropdown" aria-expanded="false" aria-label="Actions for ${esc( session.name )}" title="Actions">${icon( "admin-i-more" )}</button>
						<div class="dropdown-menu admin-menu admin-row-menu-panel">
							<button type="button" class="dropdown-item" data-row-edit><svg class="admin-menu-ico" aria-hidden="true"><use href="#rtc-i-pencil" /></svg>Edit</button>
							${deleted ? "" : `<div class="dropdown-divider"></div>
							<button type="button" class="dropdown-item" data-row-notes><svg class="admin-menu-ico" aria-hidden="true"><use href="#admin-i-notes" /></svg>Additional Notes</button>
							${classes[ p ].length ? `<button type="button" class="dropdown-item" data-row-remove-class><svg class="admin-menu-ico" aria-hidden="true"><use href="#admin-i-x" /></svg>Remove a Class</button>` : ""}
							<div class="dropdown-divider"></div><button type="button" class="dropdown-item admin-menu-danger" data-row-delete><svg class="admin-menu-ico" aria-hidden="true"><use href="#rtc-i-trash" /></svg>Delete</button>`}
						</div>
					</div>
					<a href="#" class="admin-row-link" data-row-edit>${esc( session.name )}</a>
				</div></td>
				<td data-label="Dates" class="text-nowrap">${dateLines( session.ranges, "ranges" )}</td>
				<td data-label="Skipped" class="text-nowrap">${dateLines( session.skips, "skips" )}${notHeldLines( p, session.notHeld ).map( line => `<div class="small text-body-secondary">${esc( line )}</div>` ).join( "" )}</td>
				<td data-label="Additional Notes"><span class="admin-trunc" title="${esc( notes )}">${esc( notes )}</span></td>
				<td class="text-end" data-label="Changes">${chip ? `<span class="admin-staged"><span class="badge rounded-pill admin-chip ${chip[ 1 ]}">${chip[ 0 ]}</span> <button type="button" class="btn btn-sm btn-outline-secondary py-0" data-row-undo>Undo</button></span>` : ""}</td>
			</tr>`;
		} ).join( "" );
		startMenus( body );
	};

	// The approved session timeline: one bar per date range, skipped days left as gaps, a session's name over its first, today's marker while in season.
	const renderTimeline = ( p: number ) => {
		const box = panes()[ p ].querySelector<HTMLElement>( "[data-timeline]" )!;
		const live = schedules[ p ].filter( s => s.state !== "deleted" );
		const all = live.flatMap( s => s.ranges ).filter( r => r.first && r.last );
		if ( all.length === 0 ) {
			box.innerHTML = "";
			return;
		}

		const start = date( all.map( r => r.first ).sort()[ 0 ] );
		const end = new Date( date( all.map( r => r.last ).sort().at( -1 )! ).getTime() + DAY );
		const span = end.getTime() - start.getTime();
		const today = new Date();
		const at = ( d: Date ) => ( d.getTime() - start.getTime() ) / span * 100;
		let ticks = "";
		let bars = "";
		let names = "";

		const month = new Date( start.getFullYear(), start.getMonth() + ( start.getDate() > 1 ? 1 : 0 ), 1 );
		while ( month < end ) {
			ticks += `<span class="admin-tl-tick" style="left:${at( month ).toFixed( 2 )}%"><span>${month.toLocaleDateString( "en-US", { month: "short" } )}</span></span>`;
			month.setMonth( month.getMonth() + 1 );
		}
		live.forEach( session => {
			const own = session.ranges.filter( r => r.first && r.last ).sort( byFirst );
			if ( own.length === 0 ) return;

			const now = today >= date( own[ 0 ].first ) && today < new Date( date( own.at( -1 )!.last ).getTime() + DAY );
			own.flatMap( r => segments( r, session.skips.filter( s => s.first && s.last ) ) ).forEach( r => {
				const left = at( date( r.first ) );
				const right = at( new Date( date( r.last ).getTime() + DAY ) );
				bars += `<span class="admin-tl-bar${now ? " is-now" : ""}" style="left:${left.toFixed( 2 )}%;width:calc(${( right - left ).toFixed( 2 )}% - 2px)" title="${esc( session.name )}: ${esc( dateText( r ) )}"></span>`;
			} );
			names += `<span class="admin-tl-name${now ? " is-now" : ""}" style="left:${at( date( own[ 0 ].first ) ).toFixed( 2 )}%">${esc( session.name.replace( /^Session\s*/i, "S" ) )}</span>`;
		} );

		const inSeason = today >= start && today < end;
		box.innerHTML = `<div class="admin-tl" aria-hidden="true"><div class="admin-tl-ruler">${ticks}${bars}${names}${inSeason ? `<span class="admin-tl-today" style="left:${at( today ).toFixed( 2 )}%"></span>` : ""}</div>
			${inSeason ? `<div class="admin-tl-legend"><i></i>Today, ${today.toLocaleDateString( "en-US", { month: "long", day: "numeric" } )}</div>` : ""}</div>`;
	};

	const render = ( p: number ) => {
		renderRows( p );
		renderTimeline( p );
		writeFields( p );
	};

	// The session being edited, until Done copies it into its schedule.
	let pane = 0;
	let draft: SessionValues = { name: "", ranges: [], skips: [], notHeld: [], notes: "" };

	// Remove a Class: a multi-select picker like the booking dialog's players, removed classes listed first.
	const renderNotHeld = () => {
		const own = classes[ pane ] ?? [];
		const removed = own.filter( c => draft.notHeld.includes( c.key ) );
		notHeldBox.hidden = own.length === 0;
		notHeldBtn.classList.toggle( "admin-picker-empty", removed.length === 0 );
		notHeldFirst.textContent = removed[ 0 ]?.item ?? "Select class(es) to remove from this session";
		notHeldMore.innerHTML = removed.length > 1 ? `<span class="badge rounded-pill admin-chip">+${removed.length - 1}</span>` : "";
		notHeldBtn.title = removed.map( c => c.line ).join( "\n" );
	};

	const notHeldWords = () => notHeldSearch.value.trim().toLowerCase().split( /\s+/ ).filter( Boolean );
	const notHeldRows = () => [ ...notHeldItems.querySelectorAll<HTMLElement>( "[role=option]" ) ];
	const notHeldEnter = () => notHeldSearch.value.trim() ? notHeldItems.querySelector<HTMLElement>( "[role=option][aria-selected=false]" ) : null;
	const markNotHeld = ( option: HTMLElement | null, action: string ) => {
		notHeldItems.querySelectorAll( ".rtc-enter-pick" ).forEach( o => o.classList.remove( "rtc-enter-pick" ) );
		option?.classList.add( "rtc-enter-pick" );
		option?.setAttribute( "data-enter", action );
	};

	const renderNotHeldMenu = () => {
		const focused = notHeldItems.contains( document.activeElement ) ? ( document.activeElement as HTMLElement ).dataset.notHeld ?? null : null;
		const words = notHeldWords();
		const shown = ( classes[ pane ] ?? [] ).filter( c => words.every( w => `${c.item} ${c.note ?? ""}`.toLowerCase().includes( w ) ) );
		const option = ( c: WeeklyClass, on: boolean ) => `<button type="button" class="dropdown-item" role="option" aria-selected="${on}" data-not-held="${esc( c.key )}"><span class="admin-picker-dot" aria-hidden="true"></span><span class="admin-picker-label">${esc( c.item )}${c.note ? `<small class="admin-picker-note">${esc( c.note )}</small>` : ""}</span></button>`;
		const top = shown.filter( c => draft.notHeld.includes( c.key ) ).map( c => option( c, true ) ).join( "" );
		const rest = shown.filter( c => !draft.notHeld.includes( c.key ) ).map( c => option( c, false ) ).join( "" );
		notHeldItems.innerHTML = top + ( top && rest ? `<hr class="dropdown-divider">` : "" ) + rest || `<div class="admin-picker-none">No matches.</div>`;
		markNotHeld( notHeldEnter(), "Add" );
		if ( focused !== null ) ( notHeldItems.querySelector<HTMLElement>( `[data-not-held="${CSS.escape( focused )}"]` ) ?? notHeldSearch ).focus();
	};

	notHeldBtn.addEventListener( "show.bs.dropdown", () => {
		notHeldSearch.value = "";
		renderNotHeldMenu();
	} );
	notHeldBtn.addEventListener( "shown.bs.dropdown", () => requestAnimationFrame( () => notHeldSearch.focus() ) );
	notHeldSearch.addEventListener( "input", () => {
		renderNotHeldMenu();
		notHeldPicker.update();
	} );
	notHeldSearch.addEventListener( "focus", () => markNotHeld( notHeldEnter(), "Add" ) );
	notHeldSearch.addEventListener( "keydown", e => {
		if ( e.key === "ArrowDown" ) {
			e.preventDefault();
			notHeldRows()[ 0 ]?.focus();
		}
		else if ( e.key === "Enter" ) {
			e.preventDefault();
			if ( !notHeldSearch.value.trim() ) {
				notHeldPicker.hide();
				notHeldBtn.focus();
			}
			else notHeldEnter()?.click();
		}
	} );
	notHeldItems.addEventListener( "focusin", e => {
		const option = closest<HTMLElement>( e.target, "[role=option]" );
		if ( option ) markNotHeld( option, option.getAttribute( "aria-selected" ) === "true" ? "Remove" : "Add" );
	} );
	notHeldItems.addEventListener( "click", e => {
		const option = closest<HTMLElement>( e.target, "[data-not-held]" );
		if ( !option ) return;
		const key = option.dataset.notHeld!;
		draft.notHeld = draft.notHeld.includes( key ) ? draft.notHeld.filter( k => k !== key ) : [ ...draft.notHeld, key ];
		notHeldSearch.value = "";
		renderNotHeld();
		renderNotHeldMenu();
		notHeldPicker.update();
		notHeldSearch.focus();
	} );
	// Bootstrap reads arrows and Escape in the capture phase at the document, before the toggle, search or rows hear them.
	window.addEventListener( "keydown", e => {
		const target = e.target as Element;
		if ( target === notHeldBtn ) {
			// Bootstrap marks Escape on a closed toggle handled, which would keep the row editor from cancelling the edit.
			if ( e.key === "Escape" && notHeldBtn.getAttribute( "aria-expanded" ) !== "true" ) {
				e.preventDefault();
				e.stopPropagation();
				edit.close();
				return;
			}
			const typed = e.key.length === 1 && e.key !== " " && !e.altKey && !e.ctrlKey && !e.metaKey;
			if ( !typed && e.key !== "ArrowDown" ) return;
			e.preventDefault();
			e.stopPropagation();
			if ( notHeldBtn.getAttribute( "aria-expanded" ) !== "true" ) notHeldPicker.show();
			notHeldSearch.focus();
			if ( typed ) {
				notHeldSearch.value += e.key;
				notHeldSearch.dispatchEvent( new Event( "input" ) );
			}
			return;
		}

		const fromRow = notHeldItems.contains( target ) && target.matches( "[role=option]" );
		const escape = e.key === "Escape" && ( fromRow || target === notHeldSearch && !!notHeldSearch.value );
		const up = e.key === "ArrowUp" && fromRow && target === notHeldRows()[ 0 ];
		if ( !escape && !up ) return;

		e.preventDefault();
		e.stopPropagation();
		if ( escape && notHeldSearch.value ) {
			notHeldSearch.value = "";
			notHeldSearch.dispatchEvent( new Event( "input" ) );
		}
		notHeldSearch.focus();
	}, true );
	const renderChips = () => ( [ "ranges", "skips" ] as List[] ).forEach( list => {
		const label = list === "ranges" ? "dates" : "skipped days";
		const lines = draft[ list ].map( ( r, j ) => `<button type="button" class="admin-slot" data-date-chip="${list}:${j}" aria-expanded="false" aria-label="${esc( dateText( r ) )}, change">${esc( dateText( r ) )}</button>` );
		const add = `<button type="button" class="admin-slot-add" data-date-add="${list}" aria-expanded="false" aria-label="Add ${label}" title="Add ${label}">${icon( "admin-i-plus" )}</button>`;
		if ( lines.length ) lines[ lines.length - 1 ] += add;
		else lines.push( `<span class="admin-slot-none">${none[ list ]}</span>${add}` );
		chips[ list ].innerHTML = lines.map( line => `<div class="admin-slot-line">${line}</div>` ).join( "" );
	} );

	const showNotes = ( open: boolean ) => {
		notesLink.hidden = open;
		notesBox.hidden = !open;
	};

	const edit = startRowEditor( form, editor, 5, row => {
		const live = schedules[ pane ].filter( s => s.state !== "deleted" ).length;
		draft = row ? valuesOf( schedules[ pane ][ Number( row.dataset.id ) ] ) : { name: `Session ${live + 1}`, ranges: [], skips: [], notHeld: [], notes: "" };
		nameInput.value = draft.name;
		nameInput.classList.remove( "is-invalid" );
		errors.name.hidden = true;
		errors.ranges.hidden = true;
		notesInput.value = draft.notes;
		notesInput.dispatchEvent( new Event( "input" ) );
		showNotes( draft.notes.trim().length > 0 );
		renderChips();
		renderNotHeld();
	}, row => {
		draft.name = nameInput.value.trim();
		draft.notes = notesInput.value.trim();
		errors.name.hidden = draft.name.length > 0;
		nameInput.classList.toggle( "is-invalid", draft.name.length === 0 );
		errors.ranges.hidden = draft.ranges.length > 0;
		if ( !errors.name.hidden || !errors.ranges.hidden ) {
			( draft.name.length === 0 ? nameInput : chips.ranges.querySelector<HTMLElement>( "[data-date-add]" )! ).focus();
			return false;
		}

		const sessions = schedules[ pane ];
		if ( !row ) {
			sessions.push( { ...valuesOf( draft ), state: "new", original: null } );
		}
		else {
			const at = Number( row.dataset.id );
			const session = sessions[ at ];
			if ( JSON.stringify( valuesOf( session ) ) === JSON.stringify( valuesOf( draft ) ) ) return true;
			sessions[ at ] = { ...valuesOf( draft ), state: session.state === "" ? "edited" : session.state, original: session.original };
		}
		render( pane );
		return true;
	} );

	// A range's picker: First Day and Last Day, Remove, Cancel and Done; it can't overlap the list's other ranges. Session dates span two days or more;
	// a skip's Last Day left blank makes it one day.
	const picker = startChipPanel();
	const openPicker = ( anchor: HTMLElement, list: List, at: number | null ) => {
		const range = at === null ? { first: "", last: "" } : draft[ list ][ at ];
		const title = list === "ranges" ? "Dates" : "Skipped Days";
		const panel = picker.open( anchor, `<div class="admin-dp-days">
				<div><label class="form-label small mb-1" for="dp-first">First Day</label><input type="date" class="form-control form-control-sm" id="dp-first" data-dp="first" value="${esc( range.first )}"></div>
				<div><label class="form-label small mb-1" for="dp-last">Last Day</label><input type="date" class="form-control form-control-sm" id="dp-last" data-dp="last" value="${range.last !== range.first ? esc( range.last ) : ""}"></div>
			</div>
			${list === "skips" ? `<div class="form-text">Leave Last Day blank for one day.</div>` : ""}
			<div class="text-danger small mt-1" data-dp-error hidden></div>
			<div class="admin-tp-actions">
				${at === null ? "" : `<button type="button" class="btn btn-sm btn-outline-danger" data-dp-remove>Remove</button>`}
				<button type="button" class="btn btn-sm btn-secondary ms-auto" data-dp-cancel>Cancel</button>
				<button type="button" class="btn btn-sm btn-primary" data-dp-done>Done</button>
			</div>`, title, () => { } );
		panel.classList.add( "admin-dp" );

		const first = panel.querySelector<HTMLInputElement>( "[data-dp='first']" )!;
		const last = panel.querySelector<HTMLInputElement>( "[data-dp='last']" )!;
		const error = panel.querySelector<HTMLElement>( "[data-dp-error]" )!;
		const typed = [ first, last ].map( input => makeDateBox( input, adminDateLook ) );
		const finish = ( focus: string ) => {
			picker.close();
			renderChips();
			editor.querySelector<HTMLElement>( focus )?.focus( { preventScroll: true } );
		};
		const done = () => {
			const value = { first: first.value, last: last.value || ( list === "skips" ? first.value : "" ) };
			const others = draft[ list ].filter( ( _, j ) => j !== at );
			const unread = typed.find( box => box.value && !box.validity.valid );
			const problem = unread ? unread.validationMessage
				: !value.first ? "Enter the first day."
				: !value.last ? "Enter the last day."
				: list === "ranges" && value.last <= value.first ? "The last day must be after the first."
				: value.last < value.first ? "The last day can't be before the first."
				: others.some( r => value.first <= r.last && value.last >= r.first ) ? `These days overlap other ${list === "ranges" ? "dates" : "skipped days"}.`
				: "";
			error.textContent = problem;
			error.hidden = !problem;
			if ( problem ) return;

			draft[ list ] = [ ...others, value ].sort( byFirst );
			finish( `[data-date-chip="${list}:${draft[ list ].indexOf( value )}"]` );
		};

		panel.addEventListener( "click", e => {
			if ( closest( e.target, "[data-dp-done]" ) ) done();
			else if ( closest( e.target, "[data-dp-cancel]" ) ) finish( `[data-date-${at === null ? "add=\"" + list + "\"" : `chip="${list}:${at}"`}]` );
			else if ( closest( e.target, "[data-dp-remove]" ) && at !== null ) {
				draft[ list ].splice( at, 1 );
				finish( `[data-date-add="${list}"]` );
			}
		} );
		typed[ 0 ].focus();
	};

	editor.addEventListener( "click", e => {
		const chip = closest<HTMLElement>( e.target, "[data-date-chip]" );
		const add = closest<HTMLElement>( e.target, "[data-date-add]" );
		if ( chip ) {
			const [ list, at ] = chip.dataset.dateChip!.split( ":" );
			openPicker( chip, list as List, Number( at ) );
		}
		else if ( add ) {
			openPicker( add, add.dataset.dateAdd as List, null );
		}
		else if ( closest( e.target, "[data-notes-open]" ) ) {
			showNotes( true );
			notesInput.focus();
		}
	} );

	const isDeleted = ( pane: HTMLElement ) => pane.querySelector<HTMLInputElement>( "[data-schedule-deleted]" )!.value === "true";

	// Delete Schedule shows only while another schedule stays.
	const drawDeletes = () => {
		const kept = panes().filter( pane => !isDeleted( pane ) ).length;
		form.querySelectorAll<HTMLElement>( "[data-schedule-delete]" ).forEach( button => { button.hidden = kept < 2; } );
	};

	const setDeleted = ( pane: HTMLElement, deleted: boolean ) => {
		pane.querySelector<HTMLInputElement>( "[data-schedule-deleted]" )!.value = String( deleted );
		pane.querySelector<HTMLElement>( "[data-schedule-deleted-note]" )!.hidden = !deleted;
		const body = pane.querySelector<HTMLElement>( "[data-schedule-body]" )!;
		body.inert = deleted;
		body.classList.toggle( "admin-locked", deleted );
		drawDeletes();
		changed( form );
	};

	const addSchedule = () => {
		const index = panes().length;
		const holder = document.createElement( "div" );
		holder.innerHTML = template.innerHTML.replaceAll( "__i__", String( index ) );
		const added = holder.querySelector<HTMLElement>( "[data-schedule-pane]" )!;
		paneBox.append( added );
		schedules.push( [] );
		classes.push( [] );
		added.querySelectorAll<HTMLElement>( ".admin-text-editor" ).forEach( addStaffTextEditor );
		added.querySelector<HTMLTextAreaElement>( "[data-staff-text-input]" )?.dispatchEvent( new Event( "input" ) );
		render( index );
		drawDeletes();
		schedulePicker?.show( index );
		added.querySelector<HTMLInputElement>( "[data-schedule-name]" )?.select();
	};

	form.addEventListener( "click", e => {
		if ( closest( e.target, "[data-schedule-add]" ) ) {
			addSchedule();
			return;
		}

		const deleting = closest<HTMLElement>( e.target, "[data-schedule-delete], [data-schedule-undo]" );
		if ( deleting ) {
			const own = closest<HTMLElement>( deleting, "[data-schedule-pane]" )!;
			setDeleted( own, deleting.matches( "[data-schedule-delete]" ) );
			own.querySelector<HTMLElement>( deleting.matches( "[data-schedule-delete]" ) ? "[data-schedule-undo]" : "[data-schedule-delete]" )?.focus();
			return;
		}

		const notesOpen = closest<HTMLElement>( e.target, "[data-take-note-open]" );
		if ( notesOpen ) {
			const own = closest<HTMLElement>( notesOpen, "[data-schedule-pane]" )!;
			const box = own.querySelector<HTMLElement>( "[data-take-note-box]" )!;
			notesOpen.hidden = true;
			box.hidden = false;
			box.querySelector<HTMLTextAreaElement>( "textarea" )?.focus();
			return;
		}

		const own = closest<HTMLElement>( e.target, "[data-schedule-pane]" );
		if ( !own || closest( e.target, "[data-row-editor]" ) ) return;

		const p = panes().indexOf( own );
		if ( closest( e.target, "[data-row-add]" ) ) {
			pane = p;
			own.querySelector<HTMLElement>( "[data-rows-card]" )!.hidden = false;
			edit.open( null, own.querySelector<HTMLElement>( "tbody[data-rows]" )! );
			return;
		}

		const row = closest<HTMLTableRowElement>( e.target, "tr[data-session]" );
		if ( !row ) return;

		const at = Number( row.dataset.id );
		const session = schedules[ p ][ at ];
		if ( closest( e.target, "[data-row-delete]" ) ) {
			if ( session.state === "new" ) schedules[ p ].splice( at, 1 );
			else session.state = "deleted";
			render( p );
		}
		else if ( closest( e.target, "[data-row-undo]" ) ) {
			if ( session.state === "new" ) schedules[ p ].splice( at, 1 );
			else schedules[ p ][ at ] = { ...valuesOf( session.original ?? session ), state: "", original: session.original };
			render( p );
		}
		else if ( closest( e.target, "[data-row-notes]" ) ) {
			pane = p;
			edit.open( row, row.parentElement! );
			showNotes( true );
			notesInput.focus();
		}
		else if ( closest( e.target, "[data-row-remove-class]" ) ) {
			pane = p;
			edit.open( row, row.parentElement! );
			// Bootstrap closes an outside-close menu on the click that is still bubbling, so it opens after that click.
			setTimeout( () => notHeldPicker.show() );
		}
		else if ( closest( e.target, "[data-row-edit]" ) || !closest( e.target, "a, button, input, .dropdown-menu" ) && session.state !== "deleted" ) {
			e.preventDefault();
			pane = p;
			edit.open( row, row.parentElement! );
		}
	} );

	// The guard started before these inputs existed; a form shown again with errors stays unsaved.
	schedules.forEach( ( _, p ) => {
		renderRows( p );
		renderTimeline( p );
		writeFields( p, false );
	} );
	drawDeletes();
	const schedulePicker = startSchedulePicker( form, p => isDeleted( panes()[ p ] ) ? "deleted" : schedules[ p ].some( s => s.state !== "" ) ? "edited" : "" );
	if ( form.dataset.guard !== "dirty" ) {
		markSaved( form );
	}
}
