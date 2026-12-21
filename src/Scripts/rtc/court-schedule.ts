import { esc } from "../shared/dom.js";
import { placeCourts } from "./court-pager.js";

interface Block { column: number; columnEnd: number; row: number; rowEnd: number; kind: string; title: string; who: string | null; times: string; repeats: boolean; booking: number | null; say: string | null; drags: boolean; siteClosure: boolean; exceptionId: number | null; names?: boolean; ended?: boolean; pending?: boolean; cutTop?: boolean; cutBottom?: boolean; covered?: boolean; shade?: boolean; part?: boolean; attend?: string | null; attendId?: number | null; attendCounts?: boolean; menu?: string | null; cancelCounts?: boolean; ballMachine?: boolean; call?: boolean; join?: string | null; }
export interface ScheduleView { courts: number[]; rows: string[]; blocks: Block[]; now: string | null; nowLabel: string; opens: number; deletes: boolean; earliest: number | null; call?: string | null; }

/** A booking being made, drawn over its courts in the grid; `court` is the court number and times are minutes after midnight.
 * Chips with the same `group` are one booking, so a court beside a taller chip of it joins it as one shape. */
export interface PendingChip { court: number; start: number; end: number; kind: string; title: string; times: string; group?: string; }

/** The grid's colour class for a booking type. */
export const kindOf = ( type: string ): string => type === "Pct" ? "pct" : type === "Program" ? "class" : type === "PrivateLesson" ? "private" : type === "BirthdayParty" ? "party" : type === "Closed" ? "closed" : "member";

/** One chip per stretch, joining side-by-side courts the way the schedule's blocks do (marked `.rtc-bk--pending`). */
const pendingBlocks = ( view: ScheduleView, chips: PendingChip[] ): Block[] => {
	const blocks: Block[] = [];
	const owners: string[] = [];
	const groups = new Map<string, PendingChip[]>();
	chips.forEach( c => { const k = `${ c.group ?? "" }|${ c.start }-${ c.end }`; groups.set( k, [ ...( groups.get( k ) ?? [] ), c ] ); } );

	groups.forEach( group => {
		const first = group[ 0 ];
		const columns = group.map( c => view.courts.indexOf( c.court ) ).filter( i => i >= 0 ).sort( ( a, b ) => a - b );
		const row = ( first.start - view.opens ) / 30 + 2;
		const rowEnd = Math.ceil( ( first.end - view.opens ) / 30 ) + 2;

		for ( let k = 0; k < columns.length; ) {
			let run = k;
			while ( run + 1 < columns.length && columns[ run + 1 ] === columns[ run ] + 1 ) run++;
			blocks.push( { column: columns[ k ] + 2, columnEnd: columns[ run ] + 3, row, rowEnd, kind: first.kind, title: first.title, who: null, times: first.times, repeats: false, booking: null, say: null, drags: false, siteClosure: false, exceptionId: null, pending: true } );
			owners.push( first.group ?? "" );
			k = run + 1;
		}
	} );

	/* Mirrors the joins in Pages/Courts/Services/CourtSchedule.cs. */
	return blocks.map( ( piece, k ) => {
		const main = blocks.find( ( b, j ) => j !== k && owners[ j ] === owners[ k ] && ( b.columnEnd === piece.column || b.column === piece.columnEnd )
			&& b.row <= piece.row && b.rowEnd >= piece.rowEnd && b.rowEnd - b.row > piece.rowEnd - piece.row );
		return main ? { ...piece, join: main.columnEnd === piece.column ? "l" : "r" } : piece;
	} );
};

/** Where a click on a court would put the booking: minutes after midnight, and the ghost's label. */
export interface PickGhost { start: number; end: number; text: string; }

/** Makes a preview's court columns clickable; `canPick` says which courts take a click at the half hour `at` (null: at any time), and `ghost` draws where it would go instead of tinting the column.
 * `onPick` gets the half hour under the pointer, and `chip` when the click was on the booking being made, which any court takes. */
export interface CourtPick { canPick: ( court: number, at: number | null ) => boolean; onPick: ( court: number, at: number | null, chip: boolean ) => void; ghost?: ( court: number, at: number | null ) => PickGhost | null; }

// A pick redraws the preview under a still pointer, so the next court's ghost shows without waiting for a move.
const pointers = new WeakMap<HTMLElement, { x: number; y: number }>();

const startPicking = ( host: HTMLElement, pick: CourtPick | undefined ): void => {
	host.querySelectorAll<HTMLElement>( ".rtc-cg-head[data-court], .rtc-cg-cell[data-court]" ).forEach( el =>
		el.classList.toggle( "is-pickable", !!pick && pick.canPick( Number( el.dataset.court ), el.dataset.start ? Number( el.dataset.start ) : null ) ) );
	host.querySelectorAll( ".rtc-bk--pending" ).forEach( el => el.classList.toggle( "is-pickable", !!pick ) );
	const courtAt = ( target: Element | null, x: number ): { court: number; chip: boolean } | null => {
		if ( !pick || !target || !host.contains( target ) || !target.closest( pick.ghost ? ".is-pickable, .rtc-bk" : ".is-pickable" ) ) return null;
		const head = [ ...host.querySelectorAll<HTMLElement>( ".rtc-cg-head[data-court]" ) ].find( h => {
			const box = h.getBoundingClientRect();
			return box.width > 0 && x >= box.left && x < box.right;
		} );
		const chip = !!target.closest( ".rtc-bk--pending" );
		const court = Number( head?.dataset.court );
		return head && ( chip || pick.canPick( court, null ) ) ? { court, chip } : null;
	};
	const minuteAt = ( court: number, y: number ): number | null => {
		const cell = [ ...host.querySelectorAll<HTMLElement>( `.rtc-cg-cell[data-court="${ court }"]` ) ].find( c => {
			const box = c.getBoundingClientRect();
			return y >= box.top && y < box.bottom;
		} );
		return cell ? Number( cell.dataset.start ) : null;
	};
	const showGhost = ( court: number | null, at: number | null ): void => {
		host.querySelector( ".rtc-bk-ghost" )?.remove();
		const ghost = court === null ? null : pick!.ghost!( court, at );
		const grid = host.querySelector<HTMLElement>( ".rtc-court-grid" );
		if ( !ghost || !grid ) return;

		const opens = Number( grid.dataset.opens );
		const column = [ ...grid.querySelectorAll<HTMLElement>( ".rtc-cg-head[data-court]" ) ].findIndex( h => Number( h.dataset.court ) === court );
		const row = Math.max( 0, Math.floor( ( ghost.start - opens ) / 30 ) );
		const rowEnd = Math.min( Number( grid.style.getPropertyValue( "--rows" ) ), Math.ceil( ( ghost.end - opens ) / 30 ) );
		if ( column < 0 || row >= rowEnd ) return;

		const el = document.createElement( "div" );
		el.className = "rtc-bk-ghost";
		el.setAttribute( "aria-hidden", "true" );
		el.style.setProperty( "--court-start", String( column + 2 ) );
		el.style.setProperty( "--court-end", String( column + 3 ) );
		el.style.gridRow = `${ row + 2 } / ${ rowEnd + 2 }`;
		el.textContent = ghost.text;
		grid.append( el );
	};
	let hovered: string | null = null;
	const hover = ( court: number | null, y: number ) => {
		const at = court === null ? null : minuteAt( court, y );
		if ( court !== null && !pick?.canPick( court, at ) ) court = null;
		const key = court === null ? null : `${ court }@${ at }`;
		if ( key === hovered ) return;
		hovered = key;
		if ( pick?.ghost ) return showGhost( court, at );
		host.querySelectorAll<HTMLElement>( ".rtc-cg-head[data-court], .rtc-cg-cell[data-court]" ).forEach( el =>
			el.classList.toggle( "is-col-hover", court !== null && Number( el.dataset.court ) === court ) );
	};
	host.onclick = !pick ? null : event => {
		const at = courtAt( event.target as Element, event.clientX );
		if ( at ) pick.onPick( at.court, minuteAt( at.court, event.clientY ), at.chip );
	};
	host.onmousemove = !pick ? null : event => {
		pointers.set( host, { x: event.clientX, y: event.clientY } );
		hover( courtAt( event.target as Element, event.clientX )?.court ?? null, event.clientY );
	};
	host.onmouseleave = !pick ? null : () => {
		pointers.delete( host );
		hover( null, 0 );
	};

	const last = pick && pointers.get( host );
	if ( last ) hover( courtAt( document.elementFromPoint( last.x, last.y ), last.x )?.court ?? null, last.y );
};

export function renderSchedulePreview( host: HTMLElement, view: ScheduleView | null, from: number, until: number, pending: PendingChip[] = [], pick?: CourtPick ): void {
	const start = view ? Math.max( 0, Math.floor( ( from - view.opens ) / 30 ) ) : 0;
	const end = view ? Math.min( view.rows.length, Math.ceil( ( until - view.opens ) / 30 ) ) : 0;
	if ( !view || start >= end ) {
		host.textContent = "There are no court hours in this window.";
		host.onclick = host.onmousemove = host.onmouseleave = null;
		return;
	}

	const blocks = [ ...view.blocks, ...pendingBlocks( view, pending ) ].filter( b => b.row < end + 2 && b.rowEnd > start + 2 ).map( b => ( {
		...b,
		row: Math.max( b.row - start, 2 ),
		rowEnd: Math.min( b.rowEnd, end + 2 ) - start,
		cutTop: b.cutTop || b.row < start + 2,
		cutBottom: b.cutBottom || b.rowEnd > end + 2,
		booking: null,
		say: null,
		drags: false
	} ) );
	host.innerHTML = scheduleHtml( { ...view, rows: view.rows.slice( start, end ), opens: view.opens + start * 30, blocks, now: null, deletes: false, earliest: null }, true );
	startPicking( host, pick );
	placeCourts( host );
}

/* Mirrors Shared/Public/_CourtSchedule.cshtml. */
export const scheduleHtml = ( view: ScheduleView, readOnly = false ): string => {
	const many = view.courts.length > 6;
	const pager = view.courts.length > 2
		? `<div class="rtc-cg-pager" data-court-pager hidden>
			<button type="button" class="rtc-wk-step" data-court-step="-1" aria-label="Previous courts" disabled>&lsaquo;</button>
			<span aria-live="polite"><b data-court-shown>Courts ${ view.courts[ 0 ] }-${ view.courts[ 1 ] }</b> <small>of ${ view.courts.length }</small></span>
			<button type="button" class="rtc-wk-step" data-court-step="1" aria-label="Next courts">&rsaquo;</button>
		</div>`
		: "";
	let cells = "<div class=\"rtc-cg-head\" style=\"grid-column:1;grid-row:1\"></div>";

	view.courts.forEach( ( court, c ) => {
		cells += `<div class="rtc-cg-head" style="--court-start:${ c + 2 };grid-row:1" role="columnheader" data-court="${ court }">${ many ? `<small>Ct</small>${ court }` : `Court ${ court }` }</div>`;
	} );

	view.rows.forEach( ( label, i ) => {
		const hour = label !== "" ? " is-hour" : "";
		cells += `<div class="rtc-cg-time${ hour }" style="grid-column:1;grid-row:${ i + 2 }">${ esc( label ) }</div>`;
		view.courts.forEach( ( court, c ) => { cells += `<div class="rtc-cg-cell${ hour }" style="--court-start:${ c + 2 };grid-row:${ i + 2 }" data-court="${ court }" data-start="${ view.opens + i * 30 }"></div>`; } );
	} );

	const blocks = view.blocks.map( b => {
		const repeat = b.repeats ? "<span class=\"rpt\" aria-hidden=\"true\">↻</span>" : "";
		const title = `<b>${ esc( b.title ) }${ repeat }</b>`;
		const bare = b.shade || !!b.join;
		const head = bare ? "" : b.siteClosure && !readOnly
			? `<b><button type="button" class="rtc-bk-open stretched-link" data-bs-toggle="modal" data-bs-target="#rtcSiteClosure" data-times="${ esc( b.times ) }" data-reason="${ esc( b.who ?? "" ) }" data-exception="${ b.exceptionId ?? "" }">Closed</button></b>`
			: b.booking === null
			? title
			: `${ title }<button type="button" class="rtc-bk-edit" data-open-booking="${ b.booking }" data-open-series="${ b.repeats && !b.ended }" data-open-ended="${ !!b.ended }" data-menu="${ esc( b.menu ?? "staff" ) }" data-kind="${ esc( b.kind ) }" data-cancel-counts="${ b.cancelCounts ? "1" : "0" }" data-say="${ esc( b.say ?? "" ) }" aria-label="Change or cancel ${ esc( b.say ?? "" ) }" title="Change or Cancel" aria-haspopup="menu"><svg class="rtc-i-pencil" aria-hidden="true"><use href="#rtc-i-pencil" /></svg></button>${ b.names ? `<button type="button" class="rtc-bk-edit rtc-bk-names" data-open-names="${ b.booking }" aria-label="Record Who Showed Up: ${ esc( b.say ?? "" ) }" title="Record Who Showed Up"><svg class="rtc-i-people" aria-hidden="true"><use href="#rtc-i-people" /></svg></button>` : "" }`;

		const attendLabel = b.attend === "leave" ? "I Have to Cancel" : b.attend === "full" ? "Group Full" : "I Am Coming";
		const attendIcon = b.attend === "leave" ? "rtc-i-leave" : "rtc-i-join";
		const attend = !readOnly && b.attendId != null && !bare
			? `<button type="button" class="rtc-bk-edit rtc-bk-attend" data-attend="${ b.attendId }" data-attend-state="${ esc( b.attend ?? "" ) }" data-attend-title="${ esc( b.title ) }" data-attend-times="${ esc( b.times ) }" data-attend-counts="${ b.attendCounts ? "1" : "0" }"${ b.attend === "full" ? " disabled" : "" } aria-label="${ attendLabel }: ${ esc( b.title ) }, ${ esc( b.times ) }" title="${ attendLabel }"><svg class="${ attendIcon }" aria-hidden="true"><use href="#${ attendIcon }" /></svg></button>`
			: !readOnly && b.call && view.call && !bare
			? `<a class="rtc-bk-edit rtc-bk-attend" href="${ esc( view.call ) }" aria-label="Call to Attend: ${ esc( b.title ) }, ${ esc( b.times ) }" title="Call to Attend"><svg class="rtc-i-phone" aria-hidden="true"><use href="#rtc-i-phone" /></svg></a>`
			: "";

		const drag =b.drags ? ` is-drag" data-drag="${ b.booking }" data-book-say="${ esc( b.say ?? "" ) }"` : "\"";

		return `<div class="rtc-bk rtc-bk--${ b.kind }${ b.cutTop ? " is-cut-top" : "" }${ b.cutBottom ? " is-cut-bottom" : "" }${ b.covered ? " is-covered" : "" }${ b.shade ? " is-shade" : "" }${ b.part ? " is-part" : "" }${ b.part && b.columnEnd < view.courts.length + 2 ? " is-part-r" : "" }${ b.rowEnd - b.row === 1 ? " is-short" : "" }${ b.booking === null ? "" : " is-open" }${ b.names ? " has-names" : "" }${ b.ended ? " is-ended" : "" }${ attend ? " has-attend" : "" }${ b.pending ? " rtc-bk--pending" : "" }${ b.join ? ` is-join-${ b.join }` : "" }${ drag } style="--court-start:${ b.column };--court-end:${ b.columnEnd };grid-row:${ b.row } / ${ b.rowEnd }" title="${ esc( b.title ) }${ b.who ? ` - ${ esc( b.who ) }` : "" }, ${ esc( b.times ) }${ b.ballMachine ? " · w/ball machine" : "" }${ b.repeats ? " · repeats" : "" }">
			${ head }${ attend }${ bare ? "" : `<span class="t">${ esc( b.times ) }</span>${ b.who ? `<span class="who">${ esc( b.who ) }</span>` : "" }${ b.ballMachine ? "<span class=\"bm\">w/ball machine</span>" : "" }` }
		</div>`;
	} ).join( "" );

	const now = view.now ? `<div class="rtc-cg-now" style="--now:${ view.now }"><span>${ esc( view.nowLabel ) }</span></div>` : "";

	return `${ pager }<div class="rtc-courts-wrap"><div class="rtc-court-grid${ many ? " is-many" : "" }" style="--courts:${ view.courts.length };--rows:${ view.rows.length }" role="grid" aria-label="Court bookings by half hour" data-opens="${ view.opens }"${ view.earliest === null ? "" : ` data-earliest="${ view.earliest }"` }>${ cells }${ blocks }${ now }</div></div>`;
};
