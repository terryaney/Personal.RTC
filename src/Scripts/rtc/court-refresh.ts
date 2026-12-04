import { placeCourts } from "./court-pager.js";

const Every = 120000;

interface StartTime { count: number; start: number; times: string; }
interface Column { minutes: number; starts: StartTime[]; }
interface Lines { columns: Column[]; staff: boolean; anyOpen: boolean; }
interface Tick { left: string; label: string; edge: string | null; minor: boolean; }
interface Bar { left: string; width: string; times: string; start: string; size: string; }
interface Row { court: number; bars: Bar[]; say: string; }
interface OpenView { now: string | null; ticks: Tick[]; lines: string[]; rows: Row[]; }
interface Block { column: number; columnEnd: number; row: number; rowEnd: number; kind: string; title: string; who: string | null; times: string; repeats: boolean; booking: number | null; say: string | null; drags: boolean; siteClosure: boolean; exceptionId: number | null; }
interface ScheduleView { courts: number[]; rows: string[]; blocks: Block[]; now: string | null; nowLabel: string; opens: number; deletes: boolean; earliest: number | null; }
interface PayPlayer { id: number | null; bookingId: number; name: string; where: string; }
interface Refresh { lines: Lines; open: OpenView | null; closed: string | null; schedule: ScheduleView | null; payments: PayPlayer[]; }

const text = ( value: string ): string =>
	value.replace( /[&<>"']/g, c => ( { "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;" }[ c ]! ) );

/* Mirrors Shared/Public/_AvailLines.cshtml. */
const linesHtml = ( lines: Lines ): string => {
	const line = ( column: Column, s: StartTime ): string => {
		const body = `<b>${ s.count }</b> <span class="w">available </span><span class="t">${ text( s.times ) }</span>`;

		return lines.staff
			? `<li><button type="button" class="rtc-action" data-book-start="${ s.start }" data-book-minutes="${ column.minutes }" aria-label="Book ${ column.minutes } minutes at ${ text( s.times ) }: ${ s.count } available">${ body }</button></li>`
			: `<li>${ body }</li>`;
	};

	const columns = lines.columns.map( column => `<div>
		<div class="rtc-av-h">${ column.minutes }-Min Reservations</div>
		<ul>${ column.starts.length === 0 ? "<li class=\"is-none\"><b>0</b> available until close</li>" : column.starts.map( s => line( column, s ) ).join( "" ) }</ul>
	</div>` ).join( "" );

	const other = lines.staff ? `<button type="button" class="rtc-action rtc-qb-other" data-book-other${ lines.anyOpen ? "" : " disabled" }>Book Other Time</button>` : "";

	return `<div class="rtc-av">${ columns }</div>${ other }`;
};

/* Mirrors Shared/Public/_OpenTimes.cshtml. */
const openHtml = ( view: OpenView ): string => {
	const ticks = view.ticks.map( t =>
		`<span class="rtc-ctl-tick${ t.edge ? ` is-${ t.edge }` : "" }${ t.minor ? " is-minor" : "" }" style="left:${ t.left }%"><span>${ text( t.label ) }</span></span>` ).join( "" );
	const now = view.now ? `<span class="rtc-ctl-tick is-now is-start" style="left:0"><span>${ text( view.now ) }</span></span>` : "";
	const rows = view.rows.map( row => `<div class="rtc-ctl-row">
		<b><span class="is-long">Court </span><span class="is-short">C </span>${ row.court }</b>
		<div class="rtc-ctl-track" role="img" aria-label="${ text( row.say ) }">${ row.bars.map( bar =>
			`<span class="rtc-ctl-open${ bar.size ? ` is-${ bar.size }` : "" }" style="left:${ bar.left }%;width:${ bar.width }%" title="Open ${ text( bar.times ) }"><span class="is-times">${ text( bar.times ) }</span><span class="is-start">${ text( bar.start ) }</span></span>` ).join( "" ) }</div>
	</div>` ).join( "" );

	return `<div class="rtc-ctl">
		<div class="rtc-ctl-ruler${ view.now ? " has-now" : "" }" aria-hidden="true">${ now }${ ticks }</div>
		<div class="rtc-ctl-body"><div class="rtc-ctl-lines" aria-hidden="true">${ view.lines.map( l => `<i style="left:${ l }%"></i>` ).join( "" ) }</div>${ rows }</div>
		<div class="rtc-ctl-key"><span><i></i>Open</span><span><i class="off"></i>Booked or Closed</span></div>
	</div>`;
};

/* Mirrors Shared/Public/_CourtSchedule.cshtml. */
const scheduleHtml = ( view: ScheduleView ): string => {
	const many = view.courts.length > 6;
	const pager = view.courts.length > 2
		? `<div class="rtc-cg-pager" data-court-pager>
			<button type="button" class="rtc-wk-step" data-court-step="-1" aria-label="Previous courts" disabled>&lsaquo;</button>
			<span aria-live="polite"><b data-court-shown>Courts ${ view.courts[ 0 ] }-${ view.courts[ 1 ] }</b> <small>of ${ view.courts.length }</small></span>
			<button type="button" class="rtc-wk-step" data-court-step="1" aria-label="Next courts">&rsaquo;</button>
		</div>`
		: "";
	let cells = "<div class=\"rtc-cg-head\" style=\"grid-column:1;grid-row:1\"></div>";

	view.courts.forEach( ( court, c ) => {
		cells += `<div class="rtc-cg-head" style="grid-column:${ c + 2 };grid-row:1" role="columnheader" data-court="${ court }">${ many ? `<small>Ct</small>${ court }` : `Court ${ court }` }</div>`;
	} );

	view.rows.forEach( ( label, i ) => {
		const hour = label !== "" ? " is-hour" : "";
		cells += `<div class="rtc-cg-time${ hour }" style="grid-column:1;grid-row:${ i + 2 }">${ text( label ) }</div>`;
		view.courts.forEach( ( court, c ) => { cells += `<div class="rtc-cg-cell${ hour }" style="grid-column:${ c + 2 };grid-row:${ i + 2 }" data-court="${ court }" data-start="${ view.opens + i * 30 }"></div>`; } );
	} );

	const blocks = view.blocks.map( b => {
		const repeat = b.repeats ? "<span class=\"rpt\" aria-hidden=\"true\">↻</span>" : "";
		const head = b.siteClosure
			? `<b><button type="button" class="rtc-bk-open stretched-link" data-bs-toggle="modal" data-bs-target="#rtcSiteClosure" data-times="${ text( b.times ) }" data-reason="${ text( b.who ?? "" ) }" data-exception="${ b.exceptionId ?? "" }">Closed</button></b>`
			: b.booking === null
			? `<b>${ text( b.title ) }${ repeat }</b>`
			: `<b><button type="button" class="rtc-bk-open" data-open-booking="${ b.booking }" aria-label="Open ${ text( b.say ?? "" ) }">${ text( b.title ) }</button>${ repeat }</b>${ view.deletes
				? `<button type="button" class="rtc-bk-del" data-book-delete="${ b.booking }" data-book-say="${ text( b.say ?? "" ) }"${ b.repeats ? " data-book-repeats=\"true\"" : "" } aria-label="Delete ${ text( b.say ?? "" ) }" title="Delete"><i class="rtc-i-trash" aria-hidden="true"></i></button>`
				: "" }`;

		const drag = b.drags ? ` is-drag" data-drag="${ b.booking }" data-book-say="${ text( b.say ?? "" ) }"${ b.repeats ? " data-book-repeats=\"true\"" : "" }` : "\"";

		return `<div class="rtc-bk rtc-bk--${ b.kind }${ b.booking === null ? "" : " is-open" }${ drag } style="grid-column:${ b.column } / ${ b.columnEnd };grid-row:${ b.row } / ${ b.rowEnd }" title="${ text( b.title ) }${ b.who ? ` - ${ text( b.who ) }` : "" }, ${ text( b.times ) }${ b.repeats ? " · repeats weekly" : "" }">
			${ head }<span class="t">${ text( b.times ) }</span>${ b.who ? `<span class="who">${ text( b.who ) }</span>` : "" }
		</div>`;
	} ).join( "" );

	const now = view.now ? `<div class="rtc-cg-now" style="--now:${ view.now }"><span>${ text( view.nowLabel ) }</span></div>` : "";

	return `${ pager }<div class="rtc-courts-wrap"><div class="rtc-court-grid${ many ? " is-many" : "" }" style="--courts:${ view.courts.length };--rows:${ view.rows.length }" role="grid" aria-label="Court bookings by half hour" data-opens="${ view.opens }"${ view.earliest === null ? "" : ` data-earliest="${ view.earliest }"` }>${ cells }${ blocks }${ now }</div></div>`;
};

/* Mirrors Pages/Courts/_PaymentNeeded.cshtml. */
const paymentHtml = ( players: PayPlayer[] ): string => {
	if ( players.length === 0 ) return "";

	const item = ( p: PayPlayer, paid: string ): string =>
		`<button type="button" class="dropdown-item" role="menuitem" ${ p.id === null ? `data-pay-machine="${ p.bookingId }"` : `data-pay-player="${ p.id }"` } data-pay="${ paid }"><i class="rtc-pay-${ paid.toLowerCase() }" aria-hidden="true"></i>${ paid }</button>`;

	const rows = players.map( p => `<li>
		<div class="dropdown d-inline-block">
			<button type="button" class="rtc-action" data-bs-toggle="dropdown" aria-expanded="false" aria-haspopup="menu">${ text( p.name ) }</button>
			<div class="dropdown-menu rtc-pick-menu rtc-pay-menu" role="menu">${ item( p, "Cash" ) }${ item( p, "Credit" ) }<hr class="dropdown-divider"><button type="button" class="dropdown-item" role="menuitem" data-open-booking="${ p.bookingId }">Open Booking</button></div>
		</div>
		<small>${ text( p.where ) }</small>
	</li>` ).join( "" );

	return `<div class="rtc-pay" role="region" aria-label="Payment Needed">
		<strong>Payment Needed</strong> <span class="text-secondary">(${ players.length } ${ players.length === 1 ? "payment" : "payments" }; select a payment to record Cash or Credit)</span>
		<ul>${ rows }</ul>
	</div>`;
};

let refreshNow: () => Promise<void> = async () => { };

/** Redraws the 60/90-Min lines and the board now, e.g. after a booking saves. */
export const refreshCourts = (): Promise<void> => refreshNow();

export function startCourtRefresh(): void {
	const closure = document.getElementById( "rtcSiteClosure" );
	closure?.addEventListener( "show.bs.modal", event => {
		const button = ( event as Event & { relatedTarget?: HTMLElement } ).relatedTarget;
		if ( !button ) return;
		closure.querySelector<HTMLElement>( "[data-closure-times]" )!.textContent = button.dataset.times ?? "";
		closure.querySelector<HTMLElement>( "[data-closure-reason]" )!.textContent = button.dataset.reason || "No reason recorded.";
		const edit = closure.querySelector<HTMLAnchorElement>( "[data-closure-edit]" );
		if ( edit ) edit.href = button.dataset.exception ? edit.dataset.editor + "/" + button.dataset.exception : edit.dataset.list!;
	} );
	const board = document.querySelector<HTMLElement>( "[data-court-board]" );
	const lines = document.querySelector<HTMLElement>( "[data-court-lines]" );
	if ( !board || !lines ) return;

	const open = board.querySelector<HTMLElement>( "[data-court-open]" );
	const schedule = board.querySelector<HTMLElement>( "[data-court-schedule]" );
	const pay = board.querySelector<HTMLElement>( "[data-court-pay-list]" );
	const payCount = document.querySelector<HTMLElement>( "[data-court-pay-count]" );
	const payLink = document.querySelector<HTMLElement>( "[data-court-pay-link]" );
	let last = Date.now();

	const refresh = async (): Promise<void> => {
		last = Date.now();

		try {
			const response = await fetch( board.dataset.courtBoard!, { headers: { Accept: "application/json" } } );
			if ( !response.ok ) return;

			const data = await response.json() as Refresh;
			const closed = `<p class="rtc-courts-closed">${ text( data.closed ?? "" ) }</p>`;

			lines.hidden = data.lines.columns.length === 0;
			lines.innerHTML = linesHtml( data.lines );

			if ( open ) open.innerHTML = ( data.closed ? closed : "" ) + ( data.open ? openHtml( data.open ) : "" );

			// Redrawing would close a name's menu under the pointer; the next turn catches up.
			if ( pay && !pay.querySelector( ".dropdown-menu.show" ) ) pay.innerHTML = paymentHtml( data.payments );

			// Mirrors CourtsModel.PaymentsTip.
			const unpaid = data.payments.length;
			if ( payCount && payLink ) {
				payCount.textContent = String( unpaid );
				payCount.hidden = unpaid === 0;
				if ( unpaid === 0 ) payLink.removeAttribute( "title" );
				else payLink.title = unpaid === 1
					? "There's 1 payment to collect. Open the Full Schedule for the Payment Needed list."
					: `There are ${ unpaid } payments to collect. Open the Full Schedule for the Payment Needed list.`;
			}

			// A booking being dragged, or its drop waiting on the server, keeps the board as it is.
			if ( schedule && !schedule.dataset.courtDrag ) {
				const wrap = schedule.querySelector<HTMLElement>( ".rtc-courts-wrap" );
				const scroll = wrap ? wrap.scrollLeft : 0;

				schedule.innerHTML = ( data.closed ? closed.replace( "class=\"", "class=\"rtc-open-list " ) : "" ) + ( data.schedule ? scheduleHtml( data.schedule ) : "" );
				schedule.querySelector<HTMLElement>( ".rtc-courts-wrap" )?.scrollTo( { left: scroll } );
				placeCourts( schedule );
			}
		}
		catch {
			// Offline or the server restarting: the next turn tries again.
		}
	};

	refreshNow = refresh;

	setInterval( () => {
		if ( !document.hidden ) void refresh();
	}, Every );

	// A tab in the background skips its turns, so it catches up as soon as it's shown.
	document.addEventListener( "visibilitychange", () => {
		if ( !document.hidden && Date.now() - last >= Every ) void refresh();
	} );
}
