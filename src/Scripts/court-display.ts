/* The Court display (RTC-04, Pages/Courts/Display.cshtml): the Day Sheet, the Full Schedule fitted to the monitor, drawn from CourtDisplay.View. */

interface Part { start: number; end: number; kind: string; title: string | null; who: string[]; display: string | null; booking: number | null; names: string[]; }
interface Court { number: number; parts: Part[]; }
interface View { name: string; date: string; day: string; now: number; opens: number; closes: number; closed: string | null; next: string; courts: Court[]; preview: boolean; }
interface Run { part: Part; first: number; last: number; }

const Refresh = 120000;
const Tick = 15000;
const Awake = 3000;
const Slot = 30;

const esc = ( value: string ): string =>
	value.replace( /[&<>"']/g, c => ( { "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;" }[ c ]! ) );

/* "4pm", "4:30pm" */
const ap = ( m: number ): string => Math.floor( m / 60 ) % 24 < 12 ? "am" : "pm";
const hm0 = ( m: number ): string => {
	const h = Math.floor( m / 60 ), mm = m % 60;
	return `${ ( h + 11 ) % 12 + 1 }${ mm ? `:${ String( mm ).padStart( 2, "0" ) }` : "" }`;
};
const hm = ( m: number ): string => hm0( m ) + ap( m );
const clock = ( m: number ): string => `${ ( Math.floor( m / 60 ) + 11 ) % 12 + 1 }:${ String( m % 60 ).padStart( 2, "0" ) }${ ap( m ) }`;

const KEY = "<span class=\"cd-key\"><span><i class=\"k-member\"></i>Reservation</span><span><i class=\"k-pct\"></i>Permanent Court Time</span><span><i class=\"k-class\"></i>Class / Program</span><span><i class=\"k-private\"></i>Private Lesson</span><span><i class=\"k-party\"></i>Birthday Party</span><span><i class=\"k-closed\"></i>Closed</span></span>";

// A booking on side-by-side courts is one block across them; open time draws nothing over the grid.
function runs( courts: Court[] ): Run[] {
	const all: Run[] = [];
	let previous = new Map<string, Run>();

	courts.forEach( ( court, i ) => {
		const current = new Map<string, Run>();
		for ( const part of court.parts.filter( p => p.kind !== "open" ) ) {
			const key = `${ part.booking ?? part.kind }:${ part.start }:${ part.end }`;
			let run = previous.get( key );
			if ( run ) run.last = i;
			else all.push( run = { part, first: i, last: i } );
			current.set( key, run );
		}
		previous = current;
	} );

	return all;
}

function start(): void {
	const stage = document.querySelector<HTMLElement>( "[data-court-display]" );
	const board = document.querySelector<HTMLElement>( "[data-cd-board]" );
	const source = document.querySelector<HTMLScriptElement>( "[data-cd-data]" );
	if ( !stage || !board || !source ) return;

	let view = JSON.parse( source.textContent ?? "{}" ) as View;
	let loadedAt = Date.now();
	let shownMinute = -1;

	// The server's club time counts on with the browser's clock, so a monitor in another time zone still reads the club's time.
	const now = (): number => view.now + Math.floor( ( Date.now() - loadedAt ) / 60000 );

	const headHtml = ( minute: number, key: string ): string =>
		`<header class="cd-head"><span class="cd-site">${ esc( view.name ) }</span><span class="cd-date">${ esc( view.date ) }</span>${ view.preview ? "<span class=\"cd-preview\">Preview</span>" : "" }${ key }<span class="cd-clock">${ clock( minute % 1440 ) }</span></header>`;

	const closedHtml = ( title: string ): string =>
		`<div class="cd-closed"><b>${ esc( title ) }</b>${ view.next ? `<span>${ esc( view.next ) }</span>` : "" }</div>`;

	// A Court Display line lists one level or group per comma ("QS1 4:00-4:30, QS2 4:30-5:00"), so each gets its own line.
	const lines = ( p: Part ): string[] => [ ...( p.display?.split( /\s*[,;]\s*/ ).filter( Boolean ) ?? [] ), ...p.who ];

	const sheetHtml = ( minute: number ): string => {
		const first = Math.floor( view.opens / Slot ) * Slot;
		const last = Math.ceil( view.closes / Slot ) * Slot;
		const rows = ( last - first ) / Slot;
		const line = ( m: number ): number => ( m - first ) / Slot + 2;
		const inDay = minute > first && minute < last;

		let html = `<main class="cd-sheet" style="grid-template-columns:5.2em repeat(${ view.courts.length }, minmax(0, 1fr));grid-template-rows:2.2em repeat(${ rows }, minmax(0, 1fr))">`;
		html += "<div class=\"cd-tm-gut\" style=\"grid-column:1;grid-row:1\"></div>";
		view.courts.forEach( ( c, i ) => html += `<div class="cd-ch" style="grid-column:${ i + 2 };grid-row:1">Court ${ c.number }</div>` );

		for ( let r = 0; r < rows; r++ ) {
			const m = first + r * Slot, hour = m % 60 === 0;
			html += `<div class="cd-tm${ r === 0 ? " is-first" : "" }" style="grid-column:1;grid-row:${ r + 2 }">${ hour ? hm( m ) : "" }</div>`;
			for ( let c = 0; c < view.courts.length; c++ ) html += `<div class="cd-cell${ hour ? " is-hour" : "" }" style="grid-column:${ c + 2 };grid-row:${ r + 2 }"></div>`;
		}

		for ( const { part, first: c0, last: c1 } of runs( view.courts ) ) {
			const top = line( Math.floor( part.start / Slot ) * Slot ), bottom = line( Math.ceil( part.end / Slot ) * Slot );
			const past = inDay && part.end <= minute;
			const names = part.names.length ? `<span class="cd-names" data-names="${ esc( JSON.stringify( part.names ) ) }"><span class="nm"></span><span class="more" hidden></span></span>` : "";
			const body = `${ part.title ? `<b>${ esc( part.title ) }</b>` : "" }${ lines( part ).map( w => `<span class="who">${ esc( w ) }</span>` ).join( "" ) }${ names }`;
			html += `<div class="cd-bk cd-bk--${ part.kind }${ past ? " is-past" : "" }" style="grid-column:${ c0 + 2 } / ${ c1 + 3 };grid-row:${ top } / ${ bottom }">${ body }</div>`;
		}

		if ( inDay ) {
			const r = Math.floor( ( minute - first ) / Slot );
			html += `<div class="cd-nowrow" style="grid-column:1 / -1;grid-row:${ r + 2 };--f:${ ( ( minute - first ) % Slot ) / Slot }"><i></i><span>${ clock( minute ) }</span></div>`;
		}

		return html + "</main>";
	};

	// The most whole names that fit, then the next one cut short with an ellipsis, and a +N chip for the names left out.
	const fitNames = (): void => {
		board.querySelectorAll<HTMLElement>( ".cd-names" ).forEach( box => {
			const names = JSON.parse( box.dataset.names! ) as string[];
			const text = box.querySelector<HTMLElement>( ".nm" )!;
			const more = box.querySelector<HTMLElement>( ".more" )!;
			const lines = Math.floor( ( box.clientHeight + 1 ) / parseFloat( getComputedStyle( text ).lineHeight ) );

			box.classList.toggle( "is-none", lines < 1 );
			if ( lines < 1 ) return;
			text.style.setProperty( "-webkit-line-clamp", String( lines ) );

			const show = ( k: number ): boolean => {
				text.textContent = names.slice( 0, k ).join( ", " );
				more.hidden = k >= names.length;
				more.textContent = `+${ names.length - k }`;
				return text.scrollHeight <= text.clientHeight + 1;
			};

			let k = names.length;
			while ( k > 0 && !show( k ) ) k--;
			if ( k < names.length ) show( Math.max( k + 1, 1 ) );
			more.style.marginTop = `${ Math.max( 0, text.offsetHeight - more.offsetHeight ) }px`;
		} );
	};

	const render = (): void => {
		const minute = now();
		shownMinute = minute;
		const closed = view.closed ?? ( minute >= view.closes ? "Closed for the Day" : null );

		board.innerHTML = closed
			? headHtml( minute, "" ) + closedHtml( closed )
			: headHtml( minute, KEY ) + sheetHtml( minute );
		fitNames();
	};

	const refresh = async (): Promise<void> => {
		try {
			const url = new URL( stage.dataset.courtDisplay!, location.href );
			if ( view.preview ) {
				const minute = now() % 1440;
				url.searchParams.set( "at", `${ Math.floor( minute / 60 ) }:${ String( minute % 60 ).padStart( 2, "0" ) }` );
			}

			const response = await fetch( url, { headers: { Accept: "application/json" } } );
			if ( !response.ok ) return;

			view = await response.json() as View;
			loadedAt = Date.now();
			render();
		}
		catch {
			// Offline or the server restarting: the board keeps counting on and the next turn tries again.
		}
	};

	setInterval( () => {
		if ( now() !== shownMinute ) render();
	}, Tick );

	setInterval( () => void refresh(), Refresh );

	const full = document.querySelector<HTMLButtonElement>( "[data-cd-full]" );
	let sleepTimer = 0;

	const wake = (): void => {
		document.body.classList.add( "is-awake" );
		clearTimeout( sleepTimer );
		sleepTimer = window.setTimeout( () => document.body.classList.remove( "is-awake" ), Awake );
	};

	addEventListener( "pointermove", wake );
	addEventListener( "resize", fitNames );
	full?.addEventListener( "click", () => void document.documentElement.requestFullscreen?.().catch( () => { } ) );
	document.addEventListener( "fullscreenchange", () => document.body.classList.toggle( "is-full", !!document.fullscreenElement ) );

	render();
	wake();
}

start();
