const Every = 120000;

interface StartTime { count: number; times: string; }
interface Column { minutes: number; starts: StartTime[]; }
interface Tick { left: string; label: string; edge: string | null; minor: boolean; }
interface Bar { left: string; width: string; times: string; start: string; size: string; }
interface Row { court: number; bars: Bar[]; say: string; }
interface OpenView { now: string | null; ticks: Tick[]; lines: string[]; rows: Row[]; }
interface Refresh { lines: Column[]; open: OpenView | null; closed: string | null; }

const text = ( value: string ): string =>
	value.replace( /[&<>"']/g, c => ( { "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;" }[ c ]! ) );

/* Mirrors Shared/Public/_AvailLines.cshtml. */
const linesHtml = ( columns: Column[] ): string => `<div class="rtc-av">${ columns.map( column => `<div>
	<div class="rtc-av-h">${ column.minutes }-Min Reservations</div>
	<ul>${ column.starts.length === 0
		? "<li class=\"is-none\"><b>0</b> available until close</li>"
		: column.starts.map( s => `<li><b>${ s.count }</b> <span class="w">available </span><span class="t">${ text( s.times ) }</span></li>` ).join( "" ) }</ul>
</div>` ).join( "" ) }</div>`;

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

export function startCourtRefresh(): void {
	const board = document.querySelector<HTMLElement>( "[data-court-board]" );
	const lines = document.querySelector<HTMLElement>( "[data-court-lines]" );
	const open = document.querySelector<HTMLElement>( "[data-court-open]" );
	if ( !board || !lines ) return;

	let last = Date.now();

	const refresh = async (): Promise<void> => {
		last = Date.now();

		try {
			const response = await fetch( board.dataset.courtBoard!, { headers: { Accept: "application/json" } } );
			if ( !response.ok ) return;

			const data = await response.json() as Refresh;

			lines.hidden = data.lines.length === 0;
			lines.innerHTML = linesHtml( data.lines );

			if ( open ) {
				open.innerHTML = data.open ? openHtml( data.open ) : `<p class="rtc-courts-closed">${ text( data.closed ?? "" ) }</p>`;
			}
		}
		catch {
			// Offline or the server restarting: the next turn tries again.
		}
	};

	setInterval( () => {
		if ( !document.hidden ) void refresh();
	}, Every );

	// A tab in the background skips its turns, so it catches up as soon as it's shown.
	document.addEventListener( "visibilitychange", () => {
		if ( !document.hidden && Date.now() - last >= Every ) void refresh();
	} );
}
