import { esc } from "../shared/dom.js";
import { placeCourts } from "./court-pager.js";

interface Block { column: number; columnEnd: number; row: number; rowEnd: number; kind: string; title: string; who: string | null; times: string; repeats: boolean; booking: number | null; say: string | null; drags: boolean; siteClosure: boolean; exceptionId: number | null; cutTop?: boolean; cutBottom?: boolean; }
export interface ScheduleView { courts: number[]; rows: string[]; blocks: Block[]; now: string | null; nowLabel: string; opens: number; deletes: boolean; earliest: number | null; }

export function renderSchedulePreview( host: HTMLElement, view: ScheduleView | null, from: number, until: number ): void {
	const start = view ? Math.max( 0, Math.floor( ( from - view.opens ) / 30 ) ) : 0;
	const end = view ? Math.min( view.rows.length, Math.ceil( ( until - view.opens ) / 30 ) ) : 0;
	if ( !view || start >= end ) {
		host.textContent = "There are no court hours in this window.";
		return;
	}

	const blocks = view.blocks.filter( b => b.row < end + 2 && b.rowEnd > start + 2 ).map( b => ( {
		...b,
		row: Math.max( b.row - start, 2 ),
		rowEnd: Math.min( b.rowEnd, end + 2 ) - start,
		cutTop: b.row < start + 2,
		cutBottom: b.rowEnd > end + 2,
		booking: null,
		say: null,
		drags: false
	} ) );
	host.innerHTML = scheduleHtml( { ...view, rows: view.rows.slice( start, end ), opens: view.opens + start * 30, blocks, now: null, deletes: false, earliest: null }, true );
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
		const head = b.siteClosure && !readOnly
			? `<b><button type="button" class="rtc-bk-open stretched-link" data-bs-toggle="modal" data-bs-target="#rtcSiteClosure" data-times="${ esc( b.times ) }" data-reason="${ esc( b.who ?? "" ) }" data-exception="${ b.exceptionId ?? "" }">Closed</button></b>`
			: b.booking === null
			? `<b>${ esc( b.title ) }${ repeat }</b>`
			: `<b><button type="button" class="rtc-bk-open" data-open-booking="${ b.booking }" aria-label="Open ${ esc( b.say ?? "" ) }">${ esc( b.title ) }</button>${ repeat }</b>${ view.deletes
				? `<button type="button" class="rtc-bk-del" data-book-delete="${ b.booking }" data-book-say="${ esc( b.say ?? "" ) }"${ b.repeats ? " data-book-repeats=\"true\"" : "" } aria-label="Delete ${ esc( b.say ?? "" ) }" title="Delete"><i class="rtc-i-trash" aria-hidden="true"></i></button>`
				: "" }`;

		const drag = b.drags ? ` is-drag" data-drag="${ b.booking }" data-book-say="${ esc( b.say ?? "" ) }"${ b.repeats ? " data-book-repeats=\"true\"" : "" }` : "\"";

		return `<div class="rtc-bk rtc-bk--${ b.kind }${ b.cutTop ? " is-cut-top" : "" }${ b.cutBottom ? " is-cut-bottom" : "" }${ b.booking === null ? "" : " is-open" }${ drag } style="--court-start:${ b.column };--court-end:${ b.columnEnd };grid-row:${ b.row } / ${ b.rowEnd }" title="${ esc( b.title ) }${ b.who ? ` - ${ esc( b.who ) }` : "" }, ${ esc( b.times ) }${ b.repeats ? " · repeats weekly" : "" }">
			${ head }<span class="t">${ esc( b.times ) }</span>${ b.who ? `<span class="who">${ esc( b.who ) }</span>` : "" }
		</div>`;
	} ).join( "" );

	const now = view.now ? `<div class="rtc-cg-now" style="--now:${ view.now }"><span>${ esc( view.nowLabel ) }</span></div>` : "";

	return `${ pager }<div class="rtc-courts-wrap"><div class="rtc-court-grid${ many ? " is-many" : "" }" style="--courts:${ view.courts.length };--rows:${ view.rows.length }" role="grid" aria-label="Court bookings by half hour" data-opens="${ view.opens }"${ view.earliest === null ? "" : ` data-earliest="${ view.earliest }"` }>${ cells }${ blocks }${ now }</div></div>`;
};
