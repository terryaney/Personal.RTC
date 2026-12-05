import { closest } from "./dom.js";
import { askConfirm } from "./confirm.js";
import { markSaved } from "./unsaved-guard.js";
import { changed, esc, holdPanel, icon, startSchedulePicker } from "./program-rows.js";

interface TimeRange { start: string; end: string; }
interface HoursCell { levelKey: string; times: TimeRange[]; }
// label is null on a weekly row and a string ("" until typed) on a special day, which has one day and sits after the weekly rows.
interface HoursRow { key: string | null; label: string | null; days: number[]; cells: HoursCell[]; }
interface Level { key: string; name: string; label: string; }
interface HoursData { levels: Level[]; schedules: { rows: HoursRow[] }[]; }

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
	return `${clock( start )}${( start >= 720 ) === ( end >= 720 ) ? "" : start >= 720 ? " PM" : " AM"}-${ampm( end )}`;
};

// "Monday", "Mon-Thu" or "Mon, Wed", as HoursRow.NameOf names a row.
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
	return runs.map( run => run.length >= 3 ? `${DAYS[ run[ 0 ] ].slice( 0, 3 )}-${DAYS[ run.at( -1 )! ].slice( 0, 3 )}` : run.map( d => DAYS[ d ].slice( 0, 3 ) ).join( ", " ) ).join( ", " );
};

// The Weekly Hours step: a pane per schedule, each grid drawn from the page's JSON and written to hidden inputs
// (Input.Schedules[i].Rows[r].*) after every change, until Save.
export function startHours( form: HTMLFormElement ): void {
	const dataElement = document.querySelector<HTMLScriptElement>( "script[data-program-data]" );
	if ( !dataElement ) return;

	const data = JSON.parse( dataElement.textContent ?? "{}" ) as HoursData;
	const levels = data.levels;
	const hours: HoursRow[][] = data.schedules.map( s => s.rows.map( row => ( {
		key: row.key ?? null,
		label: row.label ?? null,
		days: [ ...row.days ],
		cells: row.cells.map( cell => ( { levelKey: cell.levelKey, times: cell.times.map( t => ( { start: ( t.start ?? "" ).slice( 0, 5 ), end: ( t.end ?? "" ).slice( 0, 5 ) } ) ) } ) )
	} ) ) );
	const panes = [ ...form.querySelectorAll<HTMLElement>( "[data-schedule-pane]" ) ];

	const writeFields = ( p: number, notify = true ) => {
		const inputs: HTMLInputElement[] = [];
		const add = ( name: string, value: string | number ) => {
			const input = document.createElement( "input" );
			input.type = "hidden";
			input.name = name;
			input.value = String( value );
			inputs.push( input );
		};

		hours[ p ].forEach( ( row, i ) => {
			const prefix = `Input.Schedules[${p}].Rows[${i}]`;
			if ( row.label !== null ) {
				add( `${prefix}.Special`, "true" );
				if ( row.key ) add( `${prefix}.Key`, row.key );
				add( `${prefix}.Label`, row.label );
			}
			row.days.forEach( ( day, j ) => add( `${prefix}.Days[${j}]`, day ) );
			row.cells.filter( cell => cell.times.length > 0 ).forEach( ( cell, j ) => {
				add( `${prefix}.Cells[${j}].LevelKey`, cell.levelKey );
				cell.times.forEach( ( t, k ) => { add( `${prefix}.Cells[${j}].Times[${k}].Start`, t.start ); add( `${prefix}.Cells[${j}].Times[${k}].End`, t.end ); } );
			} );
		} );

		panes[ p ].querySelector<HTMLElement>( "[data-schedule-fields]" )!.replaceChildren( ...inputs );
		if ( notify ) {
			changed( form );
		}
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

	const renderGrid = ( p: number ) => {
		panes[ p ].querySelector<HTMLElement>( "[data-hours]" )!.innerHTML = `<div class="admin-tt-scroll"><table class="admin-tt">
			<thead><tr><th scope="col">Days</th>${levels.map( l => `<th scope="col" title="${esc( l.name )}">${esc( l.label )}</th>` ).join( "" )}</tr></thead>
			<tbody>${hours[ p ].map( ( row, r ) => `<tr class="${row.label !== null && hours[ p ][ r - 1 ]?.label == null ? "admin-tt-special-first" : ""}">
				<th scope="row">
					${row.label === null
						? `<div class="admin-tt-dayline"><span class="admin-tt-day">${esc( dayName( row.days ) )}</span><button type="button" class="admin-tt-remove" data-row-remove="${r}">Remove</button></div>`
						: `<div class="admin-tt-dayline"><span class="admin-tt-day">Special Day</span><button type="button" class="admin-tt-remove" data-row-remove="${r}">Remove</button></div>
						<input type="text" class="form-control form-control-sm mb-1" maxlength="60" placeholder="Name, e.g. Saturday Afternoon Live" aria-label="Special day name" value="${esc( row.label )}" data-row-label="${r}" />`}
					<div class="admin-days" role="group" aria-label="${row.label === null ? `Days for ${esc( dayName( row.days ) )}` : "Day of the special day"}">${WEEK.map( d => `<button type="button" class="admin-day" aria-pressed="${row.days.includes( d )}" title="${DAYS[ d ]}" aria-label="${DAYS[ d ]}" data-day="${r}:${d}">${DAYS[ d ][ 0 ]}</button>` ).join( "" )}</div>
				</th>
				${levels.map( l => {
					const times = timesIn( row, l.key );
					const lines = times.length === 0
						? [ `<span class="admin-slot-none">No class</span>` ]
						: times.map( ( t, i ) => `<button type="button" class="admin-slot" data-slot="${p}:${r}:${l.key}:${i}" aria-expanded="false" aria-label="${showTime( t )}, change">${showTime( t )}</button>` );
					lines[ lines.length - 1 ] += `<button type="button" class="admin-slot-add" data-slot-add="${r}:${l.key}" aria-label="Add a time" title="Add a time">${icon( "admin-i-plus" )}</button>`;
					return `<td><div class="admin-slots">${lines.map( line => `<div class="admin-slot-line">${line}</div>` ).join( "" )}</div></td>`;
				} ).join( "" )}
			</tr>` ).join( "" )}</tbody>
		</table></div>`;
	};

	const render = ( p: number ) => {
		renderGrid( p );
		writeFields( p );
	};

	form.addEventListener( "click", async e => {
		const pane = closest<HTMLElement>( e.target, "[data-schedule-pane]" );
		if ( !pane ) return;

		const p = panes.indexOf( pane );
		const rows = hours[ p ];

		const day = closest<HTMLButtonElement>( e.target, "[data-day]" );
		if ( day ) {
			const [ r, d ] = day.dataset.day!.split( ":" ).map( Number );
			const days = rows[ r ].days;
			rows[ r ].days = rows[ r ].label !== null ? [ d ] : days.includes( d ) ? days.filter( x => x !== d ) : [ ...days, d ];
			render( p );
			pane.querySelector<HTMLButtonElement>( `[data-day="${r}:${d}"]` )?.focus( { preventScroll: true } );
			return;
		}

		const remove = closest<HTMLButtonElement>( e.target, "[data-row-remove]" );
		if ( remove ) {
			const r = Number( remove.dataset.rowRemove );
			const count = rows[ r ].cells.reduce( ( total, cell ) => total + cell.times.length, 0 );
			if ( count > 0 && !await askConfirm( { title: `Remove ${rows[ r ].label || dayName( rows[ r ].days )}?`, body: `Its ${count} class ${count === 1 ? "time goes" : "times go"} with it.`, button: "Remove", danger: true } ) ) return;

			rows.splice( r, 1 );
			render( p );
			return;
		}

		if ( closest( e.target, "[data-row-add]" ) ) {
			const weekly = rows.filter( row => row.label === null );
			const last = weekly.at( -1 )?.days.map( d => WEEK.indexOf( d ) ).sort().at( -1 );
			rows.splice( weekly.length, 0, { key: null, label: null, days: [ last === undefined ? 1 : WEEK[ ( last + 1 ) % 7 ] ], cells: [] } );
			render( p );
			return;
		}

		if ( closest( e.target, "[data-special-add]" ) ) {
			rows.push( { key: null, label: "", days: [ 6 ], cells: [] } );
			render( p );
			pane.querySelector<HTMLInputElement>( `[data-row-label="${rows.length - 1}"]` )?.focus();
			return;
		}

		const add = closest<HTMLButtonElement>( e.target, "[data-slot-add]" );
		if ( add ) {
			const [ r, key ] = add.dataset.slotAdd!.split( ":" );
			const row = rows[ Number( r ) ];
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
					?? rows.slice( 0, Number( r ) ).reverse().map( x => timesIn( x, key ) ).find( t => t.length )?.[ 0 ]
					?? { start: "16:00", end: "17:00" };
			}
			times.push( { ...slot } );
			render( p );
			picker.open( pane.querySelector<HTMLButtonElement>( `[data-slot="${p}:${r}:${key}:${times.length - 1}"]` ), true );
			return;
		}

		const chip = closest<HTMLButtonElement>( e.target, "[data-slot]" );
		if ( chip ) picker.open( chip );
	} );

	form.addEventListener( "input", e => {
		const input = closest<HTMLInputElement>( e.target, "[data-row-label]" );
		const pane = closest<HTMLElement>( e.target, "[data-schedule-pane]" );
		if ( !input || !pane ) return;

		const p = panes.indexOf( pane );
		hours[ p ][ Number( input.dataset.rowLabel ) ].label = input.value;
		writeFields( p );
	} );

	const picker = startTimePicker( ( p, r, key ) => cellOf( hours[ p ][ r ], key ).times, render );

	// The guard started before these inputs existed; a form shown again with errors stays unsaved.
	hours.forEach( ( _, p ) => {
		renderGrid( p );
		writeFields( p, false );
	} );
	startSchedulePicker( form );
	if ( form.dataset.guard !== "dirty" ) {
		markSaved( form );
	}
}

// A class time's picker: Start in 15-minute steps and a Length button, Remove, Cancel, Done. Cancel, Escape or a click outside puts the time
// back as it was, and drops one just added by +.
function startTimePicker( timesOf: ( pane: number, row: number, key: string ) => TimeRange[], changedAt: ( pane: number ) => void ) {
	let panel: HTMLElement | null = null;
	let release = () => { };
	let cancel = () => { };

	const close = () => {
		const wasOpen = panel !== null;
		release();
		release = () => { };
		panel?.remove();
		panel = null;
		document.querySelectorAll( ".admin-slot[aria-expanded='true']" ).forEach( chip => chip.setAttribute( "aria-expanded", "false" ) );
		return wasOpen;
	};

	const open = ( chip: HTMLButtonElement | null, added = false ) => {
		close();
		if ( !chip ) return;

		const chipId = chip.dataset.slot!;
		const [ p, r, key, i ] = chipId.split( ":" );
		const pane = Number( p );
		const times = timesOf( pane, Number( r ), key );
		const slot = times[ Number( i ) ];
		const was = { ...slot };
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
		<div class="admin-tp-actions"><button type="button" class="btn btn-sm btn-outline-danger me-auto" data-tp-remove>Remove</button><button type="button" class="btn btn-sm btn-secondary" data-tp-cancel>Cancel</button><button type="button" class="btn btn-sm btn-primary" data-tp-done>Done</button></div>`;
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
			changedAt( pane );
			document.querySelector<HTMLElement>( `[data-slot="${p}:${r}:${key}:${at}"]` )?.focus( { preventScroll: true } );
		};

		cancel = () => {
			if ( added ) times.splice( times.indexOf( slot ), 1 );
			else Object.assign( slot, was );
			close();
			changedAt( pane );
			document.querySelector<HTMLElement>( added ? `[data-slot-add="${r}:${key}"]` : `[data-slot="${chipId}"]` )?.focus( { preventScroll: true } );
		};

		panel.addEventListener( "change", () => set( Number( panel!.querySelector<HTMLSelectElement>( "[data-tp-start]" )!.value ), length() ) );
		panel.addEventListener( "click", e => {
			const lengthButton = closest<HTMLButtonElement>( e.target, "[data-tp-length]" );
			if ( lengthButton ) set( minutes( slot.start ), Number( lengthButton.dataset.tpLength ) );
			if ( closest( e.target, "[data-tp-remove]" ) ) {
				times.splice( times.indexOf( slot ), 1 );
				close();
				changedAt( pane );
			}
			if ( closest( e.target, "[data-tp-cancel]" ) ) cancel();
			if ( closest( e.target, "[data-tp-done]" ) ) finish();
		} );
		release = holdPanel( panel, () => cancel() );
		panel.querySelector<HTMLSelectElement>( "select" )!.focus( { preventScroll: true } );
	};

	document.addEventListener( "keydown", e => {
		if ( e.key !== "Escape" || !panel ) return;

		e.preventDefault();
		cancel();
	}, true );

	return { open, close };
}
