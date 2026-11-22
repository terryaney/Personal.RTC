import { closest } from "./dom.js";
import { askConfirm } from "./confirm.js";
import { isUnsaved, leaveUnsaved, markSaved } from "./unsaved-guard.js";

interface LevelValues {
	name: string;
	shortName: string;
	description: string;
}

interface DateRange { first: string; last: string; }
interface SessionValues { name: string; ranges: DateRange[]; skips: DateRange[]; notes: string; }
interface Session extends SessionValues { state: string; original: SessionValues | null; }
interface TimeRange { start: string; end: string; }
interface HoursCell { levelKey: string; times: TimeRange[]; }
interface HoursRow { days: number[]; cells: HoursCell[]; }
interface ScheduleData { name: string; takeNote: string; sessions: SessionValues[]; hours: HoursRow[]; }
interface Level { key: string; name: string; label: string; }
interface ProgramData {
	levels: Level[];
	schedules: ScheduleData[];
	open: { index: number | null; sessions: ( SessionValues & { state: string; original: SessionValues | null } )[]; hours: HoursRow[] } | null;
}

type Show = ( view: string, scroll: number, hash?: string ) => void;

const esc = ( text: string ) => text.replace( /[&<>"']/g, c => ( { "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;" } )[ c ]! );
const plain = ( text: string ) => text.replace( /\*\*|__|^- /gm, "" ).replace( /\[([^\]]+)\]\([^)]+\)/g, "$1" );
const clone = <T>( value: T ): T => structuredClone( value );
const icon = ( id: string ) => `<svg aria-hidden="true"><use href="#${id}" /></svg>`;

// The program editor: Details, Level, Schedules, Schedule and Session views on one page. Levels are staged in the Details form until its Save;
// a schedule's sessions and weekly hours are staged in the schedule form, written to hidden inputs on every change, until its Save.
export function startProgramEditor(): void {
	const form = document.querySelector<HTMLFormElement>( "form[data-program-editor]" );
	if ( !form ) return;

	const views = new Map( [ ...document.querySelectorAll<HTMLElement>( "[data-view]" ) ].map( view => [ view.dataset.view ?? "", view ] ) );
	const scrolls = new Map<string, number>();
	const tabOf = ( view: string ) => view === "details" || view === "level" ? "details" : "schedules";
	const current = () => [ ...views ].find( ( [ , element ] ) => !element.hidden )?.[ 0 ] ?? "details";

	const show: Show = ( view, scroll, hash ) => {
		views.forEach( ( element, name ) => { element.hidden = name !== view; } );
		document.querySelectorAll<HTMLButtonElement>( "[data-view-go]" ).forEach( button => {
			const on = button.dataset.viewGo === tabOf( view );
			button.classList.toggle( "active", on );
			button.setAttribute( "aria-pressed", String( on ) );
		} );
		if ( hash !== undefined ) {
			history.replaceState( history.state, "", hash ? `#${hash}` : location.pathname + location.search );
		}
		scrollTo( 0, scroll );
	};

	startLevels( form, show, scrolls );
	startSlug( form );
	startCost( form );

	const scheduleForm = document.querySelector<HTMLFormElement>( "form[data-schedule-form]" );
	const dataElement = document.querySelector<HTMLScriptElement>( "script[data-program-data]" );
	const schedules = scheduleForm && dataElement ? startSchedules( scheduleForm, JSON.parse( dataElement.textContent ?? "{}" ) as ProgramData, show, scrolls ) : null;

	const showList = () => show( "schedules", scrolls.get( "schedules" ) ?? 0, "schedules" );
	const showDetails = () => show( "details", scrolls.get( "details" ) ?? 0, "" );

	// Leaving a view with changes asks first; Details' staged rows are only undone by loading the page again.
	const go = ( target: string ) => {
		const from = current();
		if ( from === "level" || from === "details" ) {
			scrolls.set( "details", from === "details" ? scrollY : scrolls.get( "details" ) ?? 0 );
			if ( target === "schedules" && isUnsaved( form ) ) {
				leaveUnsaved( () => location.assign( `${location.pathname}?view=schedules` ) );
			}
			else if ( target === "schedules" ) {
				showList();
			}
			return;
		}

		if ( from === "schedules" ) {
			scrolls.set( "schedules", scrollY );
			if ( target === "details" ) showDetails();
			return;
		}

		leaveUnsaved( () => {
			schedules?.discard();
			if ( target === "details" ) showDetails();
			else showList();
		}, true );
	};

	document.addEventListener( "click", e => {
		const button = closest<HTMLButtonElement>( e.target, "[data-view-go]" );
		if ( !button ) return;

		const target = button.dataset.viewGo ?? "details";
		if ( target === "details" && current() === "level" ) {
			form.querySelector<HTMLButtonElement>( "[data-level-cancel]" )?.click();
			return;
		}
		if ( target !== tabOf( current() ) || target === "schedules" && current() !== "schedules" ) {
			go( target );
		}
	} );

	const route = () => {
		const hash = location.hash.slice( 1 );
		const match = /^schedule-(new|\d+)$/.exec( hash );
		if ( match && schedules ) {
			if ( current() === "schedules" ) {
				scrolls.set( "schedules", scrollY );
			}
			if ( !schedules.open( match[ 1 ] === "new" ? null : Number( match[ 1 ] ) ) ) {
				showList();
			}
		}
		else if ( hash === "schedules" && schedules && current() !== "schedules" ) {
			go( "schedules" );
		}
	};
	window.addEventListener( "hashchange", route );

	const params = new URLSearchParams( location.search );
	if ( params.get( "view" ) === "schedules" && schedules ) {
		history.replaceState( history.state, "", `${location.pathname}#schedules` );
	}
	if ( schedules?.openShownAgain() ) return;
	if ( location.hash === "#schedules" && views.has( "schedules" ) ) {
		show( "schedules", 0 );
	}
	else {
		route();
	}
}

function startLevels( form: HTMLFormElement, show: Show, scrolls: Map<string, number> ): void {
	const body = form.querySelector<HTMLTableSectionElement>( "tbody[data-levels]" );
	const template = document.querySelector<HTMLTemplateElement>( "template[data-level-template]" );
	const nameInput = form.querySelector<HTMLInputElement>( "[data-level-input='name']" );
	const shortInput = form.querySelector<HTMLInputElement>( "[data-level-input='shortName']" );
	const descriptionInput = form.querySelector<HTMLTextAreaElement>( "#level-description" );
	const heading = form.querySelector<HTMLElement>( "[data-level-heading]" );
	const nameError = form.querySelector<HTMLElement>( "[data-level-name-error]" );
	if ( !body || !template || !nameInput || !shortInput || !descriptionInput || !heading || !nameError ) return;

	let editing: HTMLTableRowElement | null = null;

	// Each row keeps its values in hidden inputs named Input.Levels[i], renumbered whenever the rows change.
	const rows = () => [ ...body.querySelectorAll<HTMLTableRowElement>( "tr[data-level]" ) ];
	const field = ( row: HTMLTableRowElement, name: string ) => row.querySelector<HTMLInputElement>( `[data-level-field='${name}']` )!;
	const valuesOf = ( row: HTMLTableRowElement ): LevelValues => ( { name: field( row, "name" ).value, shortName: field( row, "shortName" ).value, description: field( row, "description" ).value } );
	const changed = () => form.dispatchEvent( new Event( "change" ) );

	const renumber = () => rows().forEach( ( row, index ) => {
		row.dataset.id = String( index );
		row.querySelectorAll<HTMLInputElement>( "[data-level-field]" ).forEach( input => {
			input.name = input.name.replace( /^Input\.Levels\[\d+\]/, `Input.Levels[${index}]` );
		} );
	} );

	const write = ( row: HTMLTableRowElement, values: LevelValues ) => {
		field( row, "name" ).value = values.name;
		field( row, "shortName" ).value = values.shortName;
		field( row, "description" ).value = values.description;
		row.dataset.name = values.name;
		row.querySelector( "[data-level-name]" )!.textContent = values.name;
		row.querySelector( "[data-level-short]" )!.textContent = values.shortName;
		const description = row.querySelector<HTMLElement>( "[data-level-description]" )!;
		description.textContent = plain( values.description );
		description.title = plain( values.description );
	};

	const setState = ( row: HTMLTableRowElement, state: string ) => {
		row.dataset.state = state;
		field( row, "state" ).value = state;
		row.classList.toggle( "admin-row-deleted", state === "deleted" );
		row.querySelector<HTMLElement>( "[data-level-staged]" )!.hidden = state === "";
		const chip = row.querySelector<HTMLElement>( "[data-level-chip]" )!;
		chip.textContent = { new: "New", edited: "Edited", deleted: "Deleted" }[ state ] ?? "";
		chip.className = `badge rounded-pill admin-chip ${{ new: "admin-chip-success", deleted: "admin-chip-danger" }[ state ] ?? "admin-chip-warning"}`;
		row.querySelectorAll<HTMLElement>( "[data-level-delete-part]" ).forEach( part => { part.hidden = state === "deleted"; } );
	};

	const open = ( row: HTMLTableRowElement | null ) => {
		editing = row;
		const values = row ? valuesOf( row ) : { name: "", shortName: "", description: "" };
		heading.textContent = row ? "Edit Level" : "Add Level";
		nameInput.value = values.name;
		shortInput.value = values.shortName;
		descriptionInput.value = values.description;
		descriptionInput.dispatchEvent( new Event( "input" ) );
		nameError.hidden = true;
		nameInput.classList.remove( "is-invalid" );
		scrolls.set( "details", scrollY );
		show( "level", 0 );
		nameInput.focus( { preventScroll: true } );
	};

	const back = () => {
		editing = null;
		show( "details", scrolls.get( "details" ) ?? 0 );
	};

	const done = () => {
		const values = { name: nameInput.value.trim(), shortName: shortInput.value.trim(), description: descriptionInput.value.trim() };
		if ( values.name.length === 0 ) {
			nameError.hidden = false;
			nameInput.classList.add( "is-invalid" );
			nameInput.focus();
			return;
		}

		let row = editing;
		if ( !row ) {
			row = template.content.firstElementChild!.cloneNode( true ) as HTMLTableRowElement;
			body.append( row );
			startMenus( row );
			setState( row, "new" );
			renumber();
		}
		else if ( JSON.stringify( valuesOf( row ) ) === JSON.stringify( values ) ) {
			back();
			return;
		}
		else if ( row.dataset.state === "" ) {
			setState( row, "edited" );
		}

		write( row, values );
		changed();
		back();
	};

	form.addEventListener( "click", e => {
		if ( closest( e.target, "[data-level-add]" ) ) {
			open( null );
			return;
		}
		if ( closest( e.target, "[data-level-done]" ) ) {
			done();
			return;
		}
		if ( closest( e.target, "[data-level-cancel]" ) ) {
			back();
			return;
		}

		const row = closest<HTMLTableRowElement>( e.target, "tr[data-level]" );
		if ( !row ) return;

		// row-menu.ts leaves rows inside a form alone, so a click elsewhere on the row opens it here.
		if ( closest( e.target, "[data-level-edit]" ) || !closest( e.target, "a, button, input, .dropdown-menu" ) && row.dataset.state !== "deleted" ) {
			e.preventDefault();
			open( row );
		}
		else if ( closest( e.target, "[data-level-delete]" ) ) {
			if ( row.dataset.state === "new" ) {
				row.remove();
				renumber();
			}
			else {
				setState( row, "deleted" );
			}
			updateConfirm( form );
			changed();
		}
		else if ( closest( e.target, "[data-level-undo]" ) ) {
			if ( row.dataset.state === "new" ) {
				row.remove();
				renumber();
			}
			else {
				const original = JSON.parse( row.dataset.original ?? "{}" ) as Partial<LevelValues>;
				write( row, { name: original.name ?? "", shortName: original.shortName ?? "", description: original.description ?? "" } );
				setState( row, "" );
			}
			updateConfirm( form );
			changed();
		}
	} );

	body.addEventListener( "admin:sorted", () => {
		renumber();
		changed();
	} );

	updateConfirm( form );
}

// Saving asks first when adding (the URL can't change later) or when a deleted level has class times, which go with it.
function updateConfirm( form: HTMLFormElement ): void {
	const prefix = form.dataset.confirmAdding;
	const slug = form.querySelector<HTMLInputElement>( "[data-program-slug]" )?.value.trim() ?? "";
	const lost = [ ...form.querySelectorAll<HTMLTableRowElement>( "tr[data-level][data-state='deleted']" ) ].filter( row => row.dataset.times );

	if ( prefix !== undefined && slug ) {
		form.dataset.confirm = `This program's public page will be ${prefix}${slug}. It won't change when the program's name changes later.`;
		form.dataset.confirmTitle = "Save This Program's URL?";
		form.dataset.confirmButton = "Save";
		delete form.dataset.confirmTone;
	}
	else if ( lost.length > 0 ) {
		form.dataset.confirm = lost.map( row => `${row.dataset.name} has class times in ${row.dataset.times}. They're removed with it.` ).join( " " );
		form.dataset.confirmTitle = lost.length === 1 ? "Delete a Level With Class Times?" : "Delete Levels With Class Times?";
		form.dataset.confirmButton = "Save";
		form.dataset.confirmTone = "danger";
	}
	else {
		delete form.dataset.confirm;
	}
}

// Adding: the URL fills from the Name on leaving it, until staff type their own.
function startSlug( form: HTMLFormElement ): void {
	const slug = form.querySelector<HTMLInputElement>( "[data-program-slug]" );
	const name = form.querySelector<HTMLInputElement>( "[data-program-name]" );
	if ( !slug || !name ) return;

	const slugify = ( text: string ) => text.toLowerCase().replace( /['’]/g, "" ).replace( /[^a-z0-9]+/g, "-" ).replace( /^-|-$/g, "" );
	let filled = slug.value;

	name.addEventListener( "change", () => {
		if ( slug.value !== filled ) return;

		slug.value = filled = slugify( name.value );
		slug.dispatchEvent( new Event( "input", { bubbles: true } ) );
	} );
	slug.addEventListener( "input", () => updateConfirm( form ) );
	updateConfirm( form );
}

// Shown As: the key facts' Cost line, as the server builds it (ProgramCost.Line).
function startCost( form: HTMLFormElement ): void {
	const costLine = form.querySelector<HTMLElement>( "[data-cost-line]" );
	const cost = ( name: string ) => form.querySelector<HTMLInputElement>( `[data-cost='${name}']` )?.value.trim() ?? "";
	const cents = ( text: string ) => {
		const value = parseFloat( text.replace( /[$,]/g, "" ) );
		return Number.isNaN( value ) ? null : Math.round( value * 100 );
	};
	const money = ( value: number ) => value % 100 === 0 ? `$${value / 100}` : `$${( value / 100 ).toFixed( 2 )}`;

	form.addEventListener( "input", e => {
		if ( !costLine || !closest( e.target, "[data-cost]" ) ) return;

		const member = cents( cost( "price" ) );
		const pub = cents( cost( "public" ) );
		const unit = cost( "unit" );
		const amount = member === null ? "" : pub === null
			? member === 0 ? "Free" : money( member )
			: `${member === 0 ? "Members free" : `${money( member )}/member`}, ${money( pub )}/public`;
		costLine.textContent = amount && unit ? `Per ${unit}: ${amount}` : amount;
	} );
}

function startMenus( root: HTMLElement ): void {
	root.querySelectorAll<HTMLElement>( "[data-row-menu]" ).forEach( button => bootstrap.Dropdown.getOrCreateInstance( button, {
		popperConfig: config => ( { ...config, strategy: "fixed" } )
	} ) );
}

const WEEK = [ 1, 2, 3, 4, 5, 6, 0 ];
const DAYS = [ "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" ];
const LENGTHS: [ number, string ][] = [ [ 45, "45m" ], [ 60, "1h" ], [ 90, "90m" ], [ 120, "2h" ] ];
const STARTS = Array.from( { length: ( 22 - 6 ) * 4 + 1 }, ( _, i ) => 6 * 60 + i * 15 );

const minutes = ( time: string ) => {
	const [ h, m ] = time.split( ":" ).map( Number );
	return h * 60 + m;
};
const hhmm = ( value: number ) => `${String( Math.floor( value / 60 ) ).padStart( 2, "0" )}:${String( value % 60 ).padStart( 2, "0" )}`;
const clock = ( value: number ) => `${( Math.floor( value / 60 ) + 11 ) % 12 + 1}:${String( value % 60 ).padStart( 2, "0" )}`;
const ampm = ( value: number ) => `${clock( value )} ${value >= 720 ? "PM" : "AM"}`;
const showTime = ( time: TimeRange ) => {
	const start = minutes( time.start );
	const end = minutes( time.end );
	return `${clock( start )}${( start >= 720 ) === ( end >= 720 ) ? "" : start >= 720 ? " PM" : " AM"}–${ampm( end )}`;
};

// "Monday", "Mon–Thu" or "Mon, Wed", as HoursRow.NameOf names a row.
const dayName = ( days: number[] ) => {
	const sorted = WEEK.filter( d => days.includes( d ) );
	if ( sorted.length === 0 ) return "No days";
	if ( sorted.length === 1 ) return DAYS[ sorted[ 0 ] ];

	const runs: number[][] = [];
	for ( const day of sorted ) {
		const last = runs.at( -1 );
		if ( last && WEEK.indexOf( day ) === WEEK.indexOf( last.at( -1 )! ) + 1 ) last.push( day );
		else runs.push( [ day ] );
	}
	return runs.map( run => run.length >= 3 ? `${DAYS[ run[ 0 ] ].slice( 0, 3 )}–${DAYS[ run.at( -1 )! ].slice( 0, 3 )}` : run.map( d => DAYS[ d ].slice( 0, 3 ) ).join( ", " ) ).join( ", " );
};

const date = ( text: string ) => new Date( `${text}T00:00` );
const overlaps = ( ranges: DateRange[] ) => {
	const sorted = [ ...ranges ].sort( ( a, b ) => a.first.localeCompare( b.first ) );
	return sorted.some( ( r, i ) => i > 0 && r.first <= sorted[ i - 1 ].last );
};
const dateText = ( range: DateRange ) => {
	if ( !range.first || !range.last ) return "";
	const first = date( range.first );
	const last = date( range.last );
	const short = ( d: Date ) => d.toLocaleDateString( "en-US", { month: "short", day: "numeric" } );
	if ( range.first === range.last ) return `${short( first )}, ${first.getFullYear()}`;
	return first.getFullYear() === last.getFullYear()
		? `${short( first )} – ${short( last )}, ${last.getFullYear()}`
		: `${short( first )}, ${first.getFullYear()} – ${short( last )}, ${last.getFullYear()}`;
};

function startSchedules( form: HTMLFormElement, data: ProgramData, show: Show, scrolls: Map<string, number> ) {
	const indexInput = form.querySelector<HTMLInputElement>( "[data-schedule-index]" )!;
	const nameInput = form.querySelector<HTMLInputElement>( "[data-schedule-name]" )!;
	const takeNote = form.querySelector<HTMLTextAreaElement>( "#Schedule_TakeNote" )!;
	const sessionBody = form.querySelector<HTMLTableSectionElement>( "tbody[data-sessions]" )!;
	const sessionsCard = form.querySelector<HTMLElement>( "[data-sessions-card]" )!;
	const sessionsNone = form.querySelector<HTMLElement>( "[data-sessions-none]" )!;
	const timeline = form.querySelector<HTMLElement>( "[data-timeline]" )!;
	const hoursBox = form.querySelector<HTMLElement>( "[data-hours]" )!;
	const fields = form.querySelector<HTMLElement>( "[data-schedule-fields]" )!;

	let index: number | null = null;
	let sessions: Session[] = [];
	let hours: HoursRow[] = [];
	const levels = data.levels;
	const normal = ( rows: HoursRow[] ) => rows.map( row => ( {
		days: [ ...row.days ],
		cells: row.cells.map( cell => ( { levelKey: cell.levelKey, times: cell.times.map( t => ( { start: t.start.slice( 0, 5 ), end: t.end.slice( 0, 5 ) } ) ) } ) )
	} ) );
	const sessionValues = ( s: SessionValues ): SessionValues => ( { name: s.name, ranges: clone( s.ranges ), skips: clone( s.skips ), notes: s.notes ?? "" } );

	// The hidden inputs the form posts, rebuilt from the staged schedule on every change.
	const writeFields = () => {
		const inputs: HTMLInputElement[] = [];
		const add = ( name: string, value: string | number ) => {
			const input = document.createElement( "input" );
			input.type = "hidden";
			input.name = name;
			input.value = String( value );
			inputs.push( input );
		};

		sessions.forEach( ( session, i ) => {
			const prefix = `Schedule.Sessions[${i}]`;
			add( `${prefix}.Name`, session.name );
			add( `${prefix}.Notes`, session.notes );
			add( `${prefix}.State`, session.state );
			add( `${prefix}.Original`, session.original ? JSON.stringify( session.original ) : "" );
			session.ranges.forEach( ( r, j ) => { add( `${prefix}.Ranges[${j}].First`, r.first ); add( `${prefix}.Ranges[${j}].Last`, r.last ); } );
			session.skips.forEach( ( r, j ) => { add( `${prefix}.Skips[${j}].First`, r.first ); add( `${prefix}.Skips[${j}].Last`, r.last ); } );
		} );
		hours.forEach( ( row, i ) => {
			const prefix = `Schedule.Hours[${i}]`;
			row.days.forEach( ( day, j ) => add( `${prefix}.Days[${j}]`, day ) );
			row.cells.filter( cell => cell.times.length > 0 ).forEach( ( cell, j ) => {
				add( `${prefix}.Cells[${j}].LevelKey`, cell.levelKey );
				cell.times.forEach( ( t, k ) => { add( `${prefix}.Cells[${j}].Times[${k}].Start`, t.start ); add( `${prefix}.Cells[${j}].Times[${k}].End`, t.end ); } );
			} );
		} );

		fields.replaceChildren( ...inputs );
		form.dispatchEvent( new Event( "change" ) );
	};

	const renderSessions = () => {
		sessionsCard.hidden = sessions.length === 0;
		sessionsNone.hidden = sessions.length > 0;
		sessionBody.innerHTML = sessions.map( ( session, i ) => {
			const deleted = session.state === "deleted";
			const chip = { new: [ "New", "admin-chip-success" ], edited: [ "Edited", "admin-chip-warning" ], deleted: [ "Deleted", "admin-chip-danger" ] }[ session.state ];
			const notes = plain( session.notes );
			return `<tr data-id="${i}" data-name="${esc( session.name )}" data-session class="${deleted ? "admin-row-deleted" : ""}">
				<td><div class="admin-cell-sort">
					<button type="button" class="btn admin-drag-handle" data-drag aria-label="Move ${esc( session.name )}" title="Drag to reorder (Alt+↑ / Alt+↓)">${icon( "admin-i-grip" )}</button>
					<div class="dropdown admin-row-menu">
						<button type="button" class="btn admin-row-menu-btn" data-row-menu data-bs-toggle="dropdown" aria-expanded="false" aria-label="Actions for ${esc( session.name )}" title="Actions">${icon( "admin-i-more" )}</button>
						<div class="dropdown-menu admin-menu admin-row-menu-panel">
							<button type="button" class="dropdown-item" data-session-edit><svg class="admin-menu-ico" aria-hidden="true"><use href="#admin-i-pencil" /></svg>Edit</button>
							${deleted ? "" : `<div class="dropdown-divider"></div><button type="button" class="dropdown-item admin-menu-danger" data-session-delete><svg class="admin-menu-ico" aria-hidden="true"><use href="#admin-i-trash" /></svg>Delete</button>`}
						</div>
					</div>
					<a href="#" class="admin-row-link" data-session-edit>${esc( session.name )}</a>
				</div></td>
				<td data-label="Dates" class="text-nowrap">${session.ranges.map( dateText ).filter( Boolean ).map( esc ).join( "<br>" )}</td>
				<td data-label="Skipped" class="text-nowrap">${session.skips.map( dateText ).filter( Boolean ).map( esc ).join( "<br>" )}</td>
				<td data-label="Additional Notes"><span class="admin-trunc" title="${esc( notes )}">${esc( notes )}</span></td>
				<td class="text-end" data-label="Changes">${chip ? `<span class="admin-staged"><span class="badge rounded-pill admin-chip ${chip[ 1 ]}">${chip[ 0 ]}</span> <button type="button" class="btn btn-sm btn-outline-secondary py-0" data-session-undo>Undo</button></span>` : ""}</td>
			</tr>`;
		} ).join( "" );
		startMenus( sessionBody );
	};

	// The approved session timeline: one bar per date range, a session's name over its first, today's marker while in season.
	const renderTimeline = () => {
		const live = sessions.filter( s => s.state !== "deleted" );
		const ranges = live.flatMap( s => s.ranges ).filter( r => r.first && r.last );
		if ( ranges.length === 0 ) {
			timeline.innerHTML = "";
			return;
		}

		const start = date( ranges.map( r => r.first ).sort()[ 0 ] );
		const end = date( ranges.map( r => r.last ).sort().at( -1 )! );
		const span = end.getTime() - start.getTime() || 1;
		const today = new Date();
		const at = ( d: Date ) => ( d.getTime() - start.getTime() ) / span * 100;
		let ticks = "";
		let bars = "";
		let names = "";

		const month = new Date( start.getFullYear(), start.getMonth() + ( start.getDate() > 1 ? 1 : 0 ), 1 );
		while ( month <= end ) {
			ticks += `<span class="admin-tl-tick" style="left:${at( month ).toFixed( 2 )}%"><span>${month.toLocaleDateString( "en-US", { month: "short" } )}</span></span>`;
			month.setMonth( month.getMonth() + 1 );
		}
		live.forEach( session => {
			const own = session.ranges.filter( r => r.first && r.last );
			if ( own.length === 0 ) return;

			const now = today >= date( own[ 0 ].first ) && today <= date( own.at( -1 )!.last );
			own.forEach( r => {
				bars += `<span class="admin-tl-bar${now ? " is-now" : ""}" style="left:${at( date( r.first ) ).toFixed( 2 )}%;width:calc(${( at( date( r.last ) ) - at( date( r.first ) ) ).toFixed( 2 )}% - 2px)" title="${esc( session.name )}: ${esc( dateText( r ) )}"></span>`;
			} );
			names += `<span class="admin-tl-name${now ? " is-now" : ""}" style="left:${at( date( own[ 0 ].first ) ).toFixed( 2 )}%">${esc( session.name.replace( /^Session\s*/i, "S" ) )}</span>`;
		} );

		const inSeason = today >= start && today <= end;
		timeline.innerHTML = `<div class="admin-tl" aria-hidden="true"><div class="admin-tl-ruler">${ticks}${bars}${names}${inSeason ? `<span class="admin-tl-today" style="left:${at( today ).toFixed( 2 )}%"></span>` : ""}</div>
			${inSeason ? `<div class="admin-tl-legend"><i></i>Today, ${today.toLocaleDateString( "en-US", { month: "long", day: "numeric" } )}</div>` : ""}</div>`;
	};

	const cellOf = ( row: HoursRow, key: string ) => {
		let cell = row.cells.find( c => c.levelKey === key );
		if ( !cell ) {
			cell = { levelKey: key, times: [] };
			row.cells.push( cell );
		}
		return cell;
	};
	const timesIn = ( row: HoursRow, key: string ) => row.cells.find( c => c.levelKey === key )?.times ?? [];

	const renderHours = () => {
		if ( levels.length === 0 ) {
			hoursBox.innerHTML = `<p class="text-body-secondary">Add a level on Details first: each level is a column here.</p>`;
			return;
		}

		hoursBox.innerHTML = `<div class="admin-tt-scroll"><table class="admin-tt">
			<thead><tr><th scope="col">Days</th>${levels.map( l => `<th scope="col" title="${esc( l.name )}">${esc( l.label )}</th>` ).join( "" )}</tr></thead>
			<tbody>${hours.map( ( row, r ) => `<tr>
				<th scope="row">
					<div class="admin-tt-dayline"><span class="admin-tt-day">${esc( dayName( row.days ) )}</span><button type="button" class="admin-tt-remove" data-row-remove="${r}">Remove</button></div>
					<div class="admin-days" role="group" aria-label="Days for ${esc( dayName( row.days ) )}">${WEEK.map( d => `<button type="button" class="admin-day" aria-pressed="${row.days.includes( d )}" title="${DAYS[ d ]}" aria-label="${DAYS[ d ]}" data-day="${r}:${d}">${DAYS[ d ][ 0 ]}</button>` ).join( "" )}</div>
				</th>
				${levels.map( l => {
					const times = timesIn( row, l.key );
					const lines = times.length === 0
						? [ `<span class="admin-slot-none">No class</span>` ]
						: times.map( ( t, i ) => `<button type="button" class="admin-slot" data-slot="${r}:${l.key}:${i}" aria-expanded="false" aria-label="${showTime( t )}, change">${showTime( t )}</button>` );
					lines[ lines.length - 1 ] += `<button type="button" class="admin-slot-add" data-slot-add="${r}:${l.key}" aria-label="Add a time" title="Add a time">${icon( "admin-i-plus" )}</button>`;
					return `<td><div class="admin-slots">${lines.map( line => `<div class="admin-slot-line">${line}</div>` ).join( "" )}</div></td>`;
				} ).join( "" )}
			</tr>` ).join( "" )}</tbody>
		</table></div>`;
	};

	const render = () => {
		renderSessions();
		renderTimeline();
		renderHours();
		writeFields();
	};

	const fill = ( schedule: ScheduleData, i: number | null ) => {
		index = i;
		indexInput.value = i === null ? "" : String( i );
		nameInput.value = schedule.name;
		takeNote.value = schedule.takeNote;
		takeNote.dispatchEvent( new Event( "input" ) );
		form.querySelectorAll( ".is-invalid" ).forEach( element => element.classList.remove( "is-invalid" ) );
		form.querySelectorAll( "[data-form-errors], .field-validation-error" ).forEach( element => element.remove() );
		sessions = schedule.sessions.map( s => ( { ...sessionValues( s ), state: "", original: sessionValues( s ) } ) );
		hours = normal( schedule.hours );
		render();
		markSaved( form );
	};

	// Session view: its fields have no names, so they don't post; Done writes them into the staged sessions.
	const sessionView = startSessionView( form, show, scrolls, () => nameInput.value.trim(), ( at, values ) => {
		if ( at === null ) {
			sessions.push( { ...values, state: "new", original: null } );
		}
		else {
			const session = sessions[ at ];
			const same = JSON.stringify( sessionValues( session ) ) === JSON.stringify( values );
			if ( same ) return;
			sessions[ at ] = { ...values, state: session.state === "" ? "edited" : session.state, original: session.original };
		}
		render();
	} );

	form.addEventListener( "click", async e => {
		if ( closest( e.target, "[data-session-add]" ) ) {
			sessionView.open( null, { name: `Session ${sessions.filter( s => s.state !== "deleted" ).length + 1}`, ranges: [ { first: "", last: "" } ], skips: [], notes: "" } );
			return;
		}
		if ( closest( e.target, "[data-schedule-cancel]" ) ) {
			leaveUnsaved( () => {
				markSaved( form );
				show( "schedules", scrolls.get( "schedules" ) ?? 0, "schedules" );
			}, true );
			return;
		}

		const row = closest<HTMLTableRowElement>( e.target, "tr[data-session]" );
		if ( row ) {
			const at = Number( row.dataset.id );
			const session = sessions[ at ];
			if ( closest( e.target, "[data-session-delete]" ) ) {
				if ( session.state === "new" ) sessions.splice( at, 1 );
				else session.state = "deleted";
				render();
			}
			else if ( closest( e.target, "[data-session-undo]" ) ) {
				if ( session.state === "new" ) sessions.splice( at, 1 );
				else sessions[ at ] = { ...sessionValues( session.original ?? session ), state: "", original: session.original };
				render();
			}
			else if ( closest( e.target, "[data-session-edit]" ) || !closest( e.target, "a, button, input, .dropdown-menu" ) && session.state !== "deleted" ) {
				e.preventDefault();
				sessionView.open( at, sessionValues( session ) );
			}
			return;
		}

		const day = closest<HTMLButtonElement>( e.target, "[data-day]" );
		if ( day ) {
			const [ r, d ] = day.dataset.day!.split( ":" ).map( Number );
			const days = hours[ r ].days;
			hours[ r ].days = days.includes( d ) ? days.filter( x => x !== d ) : [ ...days, d ];
			render();
			form.querySelector<HTMLButtonElement>( `[data-day="${r}:${d}"]` )?.focus( { preventScroll: true } );
			return;
		}

		const remove = closest<HTMLButtonElement>( e.target, "[data-row-remove]" );
		if ( remove ) {
			const r = Number( remove.dataset.rowRemove );
			const count = hours[ r ].cells.reduce( ( total, cell ) => total + cell.times.length, 0 );
			if ( count > 0 && !await askConfirm( { title: `Remove ${dayName( hours[ r ].days )}?`, body: `Its ${count} class ${count === 1 ? "time goes" : "times go"} with it.`, button: "Remove", danger: true } ) ) return;

			hours.splice( r, 1 );
			render();
			return;
		}

		if ( closest( e.target, "[data-row-add]" ) ) {
			const last = hours.at( -1 )?.days.map( d => WEEK.indexOf( d ) ).sort().at( -1 );
			hours.push( { days: [ last === undefined ? 1 : WEEK[ ( last + 1 ) % 7 ] ], cells: [] } );
			render();
			return;
		}

		const add = closest<HTMLButtonElement>( e.target, "[data-slot-add]" );
		if ( add ) {
			const [ r, key ] = add.dataset.slotAdd!.split( ":" );
			const row = hours[ Number( r ) ];
			const times = cellOf( row, key ).times;
			const left = levels.slice( 0, levels.findIndex( l => l.key === key ) ).reverse();
			let slot: TimeRange;
			if ( times.length > 0 ) {
				const lastTime = times.at( -1 )!;
				const length = minutes( lastTime.end ) - minutes( lastTime.start );
				slot = { start: lastTime.end, end: hhmm( Math.min( minutes( lastTime.end ) + length, 23 * 60 ) ) };
			}
			else {
				slot = left.map( l => timesIn( row, l.key ) ).find( t => t.length )?.[ 0 ]
					?? hours.slice( 0, Number( r ) ).reverse().map( x => timesIn( x, key ) ).find( t => t.length )?.[ 0 ]
					?? { start: "16:00", end: "17:00" };
			}
			times.push( { ...slot } );
			render();
			picker.open( form.querySelector<HTMLButtonElement>( `[data-slot="${r}:${key}:${times.length - 1}"]` ) );
			return;
		}

		const chip = closest<HTMLButtonElement>( e.target, "[data-slot]" );
		if ( chip ) {
			const id = chip.dataset.slot;
			const wasOpen = chip.getAttribute( "aria-expanded" ) === "true";
			if ( picker.close() ) render();
			if ( !wasOpen ) picker.open( form.querySelector<HTMLButtonElement>( `[data-slot="${id}"]` ) );
		}
	} );

	sessionBody.addEventListener( "admin:sorted", () => {
		const order = [ ...sessionBody.querySelectorAll<HTMLTableRowElement>( "tr[data-session]" ) ].map( row => Number( row.dataset.id ) );
		sessions = order.map( i => sessions[ i ] );
		render();
	} );

	const picker = startTimePicker( ( r, key ) => cellOf( hours[ r ], key ).times, render, writeFields );

	return {
		open( i: number | null ): boolean {
			const schedule = i === null ? { name: "", takeNote: "", sessions: [], hours: [] } : data.schedules[ i ];
			if ( !schedule ) return false;

			fill( schedule, i );
			show( "schedule", 0, `schedule-${i ?? "new"}` );
			nameInput.focus( { preventScroll: true } );
			return true;
		},
		openShownAgain(): boolean {
			const open = data.open;
			if ( !open ) return false;

			index = open.index;
			sessions = open.sessions.map( s => ( { ...sessionValues( s ), state: s.state, original: s.original ? sessionValues( s.original ) : null } ) );
			hours = normal( open.hours );
			render();
			show( "schedule", 0, `schedule-${index ?? "new"}` );
			form.querySelector( "[data-form-errors]" )?.scrollIntoView( { block: "center" } );
			return true;
		},
		discard(): void {
			picker.close();
			markSaved( form );
		}
	};
}

function startSessionView( form: HTMLFormElement, show: Show, scrolls: Map<string, number>, scheduleName: () => string, done: ( at: number | null, values: SessionValues ) => void ) {
	const nameInput = form.querySelector<HTMLInputElement>( "[data-session-input='name']" )!;
	const notesInput = form.querySelector<HTMLTextAreaElement>( "#session-notes" )!;
	const heading = form.querySelector<HTMLElement>( "[data-session-heading]" )!;
	const scheduleLabel = form.querySelector<HTMLElement>( "[data-session-schedule]" )!;
	const nameError = form.querySelector<HTMLElement>( "[data-session-name-error]" )!;
	const datesError = form.querySelector<HTMLElement>( "[data-session-dates-error]" )!;
	const skipsNone = form.querySelector<HTMLElement>( "[data-skips-none]" )!;
	const lists = { ranges: form.querySelector<HTMLElement>( "[data-dates='ranges']" )!, skips: form.querySelector<HTMLElement>( "[data-dates='skips']" )! };
	let editing: number | null = null;

	const dateRow = ( list: "ranges" | "skips", range: DateRange ) => {
		const label = list === "ranges" ? "Dates" : "Skipped";
		const row = document.createElement( "div" );
		row.className = "admin-dates mb-1";
		row.innerHTML = `<input type="date" class="form-control" aria-label="${label} first day" data-date-part="first" value="${esc( range.first )}">
			<span class="text-body-secondary">to</span>
			<input type="date" class="form-control" aria-label="${label} last day" data-date-part="last" value="${esc( range.last )}">
			<button type="button" class="btn btn-outline-danger admin-remove-btn" data-date-remove aria-label="Remove these dates" title="Remove">${icon( "admin-i-x" )}</button>`;
		lists[ list ].append( row );
	};

	const read = ( list: "ranges" | "skips" ) => [ ...lists[ list ].querySelectorAll<HTMLElement>( ".admin-dates" ) ]
		.map( row => ( { first: row.querySelector<HTMLInputElement>( "[data-date-part='first']" )!.value, last: row.querySelector<HTMLInputElement>( "[data-date-part='last']" )!.value } ) );

	const back = () => {
		editing = null;
		show( "schedule", scrolls.get( "schedule" ) ?? 0 );
	};

	// Leaving a row with both days filled puts its list in order by first day; rows still being filled stay last.
	form.addEventListener( "focusout", e => {
		const row = closest<HTMLElement>( e.target, ".admin-dates" );
		const list = row?.parentElement;
		if ( !row || !list?.matches( "[data-dates]" ) || e.relatedTarget instanceof Node && row.contains( e.relatedTarget ) ) return;

		const first = ( r: Element ) => r.querySelector<HTMLInputElement>( "[data-date-part='first']" )!.value;
		const filled = ( r: Element ) => !!first( r ) && !!r.querySelector<HTMLInputElement>( "[data-date-part='last']" )!.value;
		if ( !filled( row ) ) return;

		const rows = [ ...list.children ];
		const sorted = [ ...rows.filter( filled ).sort( ( a, b ) => first( a ).localeCompare( first( b ) ) ), ...rows.filter( r => !filled( r ) ) ];
		if ( sorted.some( ( r, i ) => r !== rows[ i ] ) ) {
			list.append( ...sorted );
		}
	} );

	form.addEventListener( "click", e => {
		const add = closest<HTMLButtonElement>( e.target, "[data-date-add]" );
		if ( add ) {
			const list = add.dataset.dateAdd as "ranges" | "skips";
			dateRow( list, { first: "", last: "" } );
			skipsNone.hidden = lists.skips.children.length > 0;
			lists[ list ].querySelector<HTMLInputElement>( ".admin-dates:last-child input" )?.focus();
			return;
		}
		const remove = closest<HTMLButtonElement>( e.target, "[data-date-remove]" );
		if ( remove ) {
			remove.closest( ".admin-dates" )?.remove();
			skipsNone.hidden = lists.skips.children.length > 0;
			return;
		}
		if ( closest( e.target, "[data-session-cancel]" ) ) {
			back();
			return;
		}
		if ( !closest( e.target, "[data-session-done]" ) ) return;

		const name = nameInput.value.trim();
		const ranges = read( "ranges" ).filter( r => r.first || r.last );
		const skips = read( "skips" ).filter( r => r.first || r.last );
		const bad = ( r: DateRange ) => !r.first || !r.last || r.first > r.last;
		nameError.hidden = name.length > 0;
		nameInput.classList.toggle( "is-invalid", name.length === 0 );
		datesError.hidden = ranges.length > 0 && !ranges.some( bad ) && !skips.some( bad ) && !overlaps( ranges ) && !overlaps( skips );
		if ( !nameError.hidden || !datesError.hidden ) {
			( name.length === 0 ? nameInput : lists.ranges.querySelector<HTMLInputElement>( "input" ) ?? nameInput ).focus();
			return;
		}

		const at = editing;
		const byFirst = ( a: DateRange, b: DateRange ) => a.first.localeCompare( b.first );
		done( at, { name, ranges: ranges.sort( byFirst ), skips: skips.sort( byFirst ), notes: notesInput.value.trim() } );
		back();
	} );

	return {
		open( at: number | null, values: SessionValues ): void {
			editing = at;
			heading.textContent = at === null ? "Add Session" : "Edit Session";
			scheduleLabel.textContent = scheduleName() ? `· ${scheduleName()}` : "";
			nameInput.value = values.name;
			nameInput.classList.remove( "is-invalid" );
			nameError.hidden = true;
			datesError.hidden = true;
			lists.ranges.replaceChildren();
			lists.skips.replaceChildren();
			values.ranges.forEach( r => dateRow( "ranges", r ) );
			values.skips.forEach( r => dateRow( "skips", r ) );
			skipsNone.hidden = values.skips.length > 0;
			notesInput.value = values.notes;
			notesInput.dispatchEvent( new Event( "input" ) );
			scrolls.set( "schedule", scrollY );
			show( "session", 0 );
			nameInput.focus( { preventScroll: true } );
		}
	};
}

// A class time's picker: Start in 15-minute steps and a Length button, Remove, Done.
// Closing it from outside only writes the form's inputs: redrawing the grid on mousedown would swallow the click that follows.
function startTimePicker( timesOf: ( row: number, key: string ) => TimeRange[], changed: () => void, written: () => void ) {
	let panel: HTMLElement | null = null;
	let chipId = "";

	const close = () => {
		const wasOpen = panel !== null;
		panel?.remove();
		panel = null;
		document.querySelectorAll( ".admin-slot[aria-expanded='true']" ).forEach( chip => chip.setAttribute( "aria-expanded", "false" ) );
		return wasOpen;
	};

	const open = ( chip: HTMLButtonElement | null ) => {
		close();
		if ( !chip ) return;

		chipId = chip.dataset.slot!;
		const [ r, key, i ] = chipId.split( ":" );
		const times = timesOf( Number( r ), key );
		const slot = times[ Number( i ) ];
		const length = () => minutes( slot.end ) - minutes( slot.start );

		panel = document.createElement( "div" );
		panel.className = "admin-tp";
		panel.setAttribute( "role", "dialog" );
		panel.setAttribute( "aria-label", "Class time" );
		panel.innerHTML = `<div class="row g-2">
			<div class="col-6"><label class="form-label small mb-1" for="tp-start">Start</label><select class="form-select form-select-sm" id="tp-start" data-tp-start>${STARTS.map( m => `<option value="${m}" ${m === minutes( slot.start ) ? "selected" : ""}>${ampm( m )}</option>` ).join( "" )}</select></div>
			<div class="col-6 small text-body-secondary d-flex align-items-end pb-1" data-tp-ends>Ends ${ampm( minutes( slot.end ) )}</div>
			<div class="col-12"><div class="form-label small mb-1">Length</div><div class="admin-tp-lens">${LENGTHS.map( ( [ m, text ] ) => `<button type="button" class="btn btn-outline-secondary" data-tp-length="${m}" aria-pressed="${m === length()}">${text}</button>` ).join( "" )}</div></div>
		</div>
		<div class="d-flex gap-2 mt-3"><button type="button" class="btn btn-sm btn-outline-danger me-auto" data-tp-remove>Remove</button><button type="button" class="btn btn-sm btn-primary" data-tp-done>Done</button></div>`;
		document.body.append( panel );

		const box = chip.getBoundingClientRect();
		panel.style.left = `${Math.max( 8, Math.min( box.left + scrollX, scrollX + document.documentElement.clientWidth - panel.offsetWidth - 8 ) )}px`;
		panel.style.top = `${box.bottom + scrollY + 6}px`;
		chip.setAttribute( "aria-expanded", "true" );

		const set = ( start: number, span: number ) => {
			slot.start = hhmm( start );
			slot.end = hhmm( Math.min( start + span, 24 * 60 - 1 ) );
			panel!.querySelector( "[data-tp-ends]" )!.textContent = `Ends ${ampm( minutes( slot.end ) )}`;
			panel!.querySelectorAll<HTMLElement>( "[data-tp-length]" ).forEach( button => button.setAttribute( "aria-pressed", String( Number( button.dataset.tpLength ) === span ) ) );
			chip.textContent = showTime( slot );
		};

		const finish = () => {
			times.sort( ( a, b ) => minutes( a.start ) - minutes( b.start ) );
			const at = times.indexOf( slot );
			close();
			changed();
			document.querySelector<HTMLElement>( `[data-slot="${r}:${key}:${at}"]` )?.focus( { preventScroll: true } );
		};

		panel.addEventListener( "change", () => set( Number( panel!.querySelector<HTMLSelectElement>( "[data-tp-start]" )!.value ), length() ) );
		panel.addEventListener( "click", e => {
			const lengthButton = closest<HTMLButtonElement>( e.target, "[data-tp-length]" );
			if ( lengthButton ) set( minutes( slot.start ), Number( lengthButton.dataset.tpLength ) );
			if ( closest( e.target, "[data-tp-remove]" ) ) {
				times.splice( times.indexOf( slot ), 1 );
				close();
				changed();
			}
			if ( closest( e.target, "[data-tp-done]" ) ) finish();
		} );
		panel.querySelector<HTMLSelectElement>( "select" )!.focus( { preventScroll: true } );
	};

	// Outside the panel, a click or Escape keeps the time as changed so far.
	document.addEventListener( "mousedown", e => {
		if ( panel && !closest( e.target, ".admin-tp, [data-slot], [data-slot-add]" ) ) {
			close();
			written();
		}
	} );
	document.addEventListener( "keydown", e => {
		if ( e.key !== "Escape" || !panel ) return;

		const id = chipId;
		close();
		written();
		document.querySelector<HTMLElement>( `[data-slot="${id}"]` )?.focus( { preventScroll: true } );
	} );

	return { open, close };
}
