/* The Court display (RTC-04, Pages/Courts/Display.cshtml): style A, Court Floor, drawn from CourtDisplay.View; Outdoor's courts scroll a row at a time. */

interface Part { start: number; end: number; kind: string; title: string | null; who: string[]; display: string | null; booking: number | null; }
interface Court { number: number; parts: Part[]; }
interface View { name: string; date: string; day: string; now: number; opens: number; closes: number; closed: string | null; next: string; scroll: boolean; courts: Court[]; preview: boolean; }

const Refresh = 120000;
const Tick = 15000;
const ScrollEvery = 30000;
const PerRow = 3;
const Awake = 3000;

/** "6:15-7:00", "4–5pm": kept on one line so a wrap falls before the time, not inside it. */
const TimeRange = /\d{1,2}(?::\d{2})?\s*[-–]\s*\d{1,2}(?::\d{2})?(?:\s*[ap]m)?/gi;

const $$ = <T extends Element = HTMLElement>( selector: string, root: ParentNode = document ): T[] => [ ...root.querySelectorAll<T>( selector ) ];

const esc = ( value: string ): string =>
	value.replace( /[&<>"']/g, c => ( { "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;" }[ c ]! ) );

/* "4pm", "4:30pm"; a range drops a shared am or pm: "4–6pm" */
const ap = ( m: number ): string => Math.floor( m / 60 ) % 24 < 12 ? "am" : "pm";
const hm0 = ( m: number ): string => {
	const h = Math.floor( m / 60 ), mm = m % 60;
	return `${ ( h + 11 ) % 12 + 1 }${ mm ? `:${ String( mm ).padStart( 2, "0" ) }` : "" }`;
};
const hm = ( m: number ): string => hm0( m ) + ap( m );
const range = ( a: number, b: number ): string => ap( a ) === ap( b ) ? `${ hm0( a ) }–${ hm( b ) }` : `${ hm( a ) }–${ hm( b ) }`;
const clock = ( m: number ): string => `${ ( Math.floor( m / 60 ) + 11 ) % 12 + 1 }:${ String( m % 60 ).padStart( 2, "0" ) }${ ap( m ) }`;
const left = ( n: number ): string => n < 60 ? `${ n } min left` : `${ Math.floor( n / 60 ) } hr${ n % 60 ? ` ${ n % 60 } min` : "" } left`;

const COURT_SVG = `<svg viewBox="0 0 78 36" preserveAspectRatio="none" aria-hidden="true">
	<rect x="0" y="0" width="78" height="36"/>
	<path d="M0 4.5H78M0 31.5H78M18 4.5V31.5M60 4.5V31.5M18 18H60M0 18H1.4M76.6 18H78"/>
	<path class="net" d="M39 -1.2V37.2"/></svg>`;

const ARROW = ( d: string ): string =>
	`<svg viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="${ d }"/></svg>`;

function start(): void {
	const stage = document.querySelector<HTMLElement>( "[data-court-display]" );
	const board = document.querySelector<HTMLElement>( "[data-cd-board]" );
	const source = document.querySelector<HTMLScriptElement>( "[data-cd-data]" );
	if ( !stage || !board || !source ) return;

	let view = JSON.parse( source.textContent ?? "{}" ) as View;
	let loadedAt = Date.now();
	let lastNow: Record<number, string> = {};
	let shownMinute = -1;
	let scrollPos = 0;
	let rowStep = 0;
	let scrollTimer = 0;
	let snapTimer = 0;

	// The server's club time counts on with the browser's clock, so a monitor in another time zone still reads the club's time.
	const now = (): number => view.now + Math.floor( ( Date.now() - loadedAt ) / 60000 );

	const headHtml = ( minute: number ): string =>
		`<header class="cd-head"><span class="cd-site">${ esc( view.name ) }</span><span class="cd-date">${ esc( view.date ) }</span>${ view.preview ? "<span class=\"cd-preview\">Preview</span>" : "" }<span class="cd-clock">${ clock( minute % 1440 ) }</span></header>`;

	const closedHtml = ( title: string ): string =>
		`<div class="cd-closed"><b>${ esc( title ) }</b>${ view.next ? `<span>${ esc( view.next ) }</span>` : "" }</div>`;

	// A Court Display line lists one level or group per comma ("QS1 4:00-4:30, QS2 4:30-5:00"), so each gets its own line.
	const displayHtml = ( display: string, css: string ): string =>
		`<span class="${ css }">${ display.split( /\s*[,;]\s*/ ).filter( Boolean ).map( d => `<span>${ esc( d ).replace( TimeRange, t => `<span class="nw">${ t }</span>` ) }</span>` ).join( "" ) }</span>`;

	const lines = ( p: Part ): string =>
		( p.display ? displayHtml( p.display, "disp" ) : "" ) + p.who.map( w => `<span class="who">${ esc( w ) }</span>` ).join( "" );

	const courtHtml = ( court: Court, minute: number ): string => {
		const cur = court.parts.find( p => p.start <= minute && minute < p.end );
		const from = cur ? cur.end : minute;
		const later = court.parts.filter( p => p.start >= from );
		let nowHtml: string;
		let key: string;

		if ( !cur ) {
			nowHtml = `<span class="until">Opens at ${ hm( view.opens ) }</span>`;
			key = "pre";
		}
		else if ( cur.kind === "open" ) {
			nowHtml = `<span class="cd-open">Open</span><span class="until">${ cur.end >= view.closes ? "Until close" : `Until ${ hm( cur.end ) }` }</span>`;
			key = "open";
		}
		else {
			nowHtml = `<span class="ttl">${ esc( cur.title ?? "" ) }</span>${ lines( cur ) }<span class="until">Until ${ cur.end >= view.closes ? "close" : hm( cur.end ) }</span><span class="left">${ left( cur.end - minute ) }</span>`;
			key = `b${ cur.booking ?? cur.start }`;
		}

		const changed = lastNow[ court.number ] !== undefined && lastNow[ court.number ] !== key;
		lastNow[ court.number ] = key;

		const items = later.map( p => p.kind === "open"
			? `<li class="is-open"><span class="t">${ range( p.start, p.end ) }</span><span class="w">Open</span></li>`
			: `<li class="is-${ p.kind }"><span class="t">${ range( p.start, p.end ) }</span><span class="w">${ esc( p.title ?? "" ) }</span>${ p.display ? displayHtml( p.display, "d" ) : "" }</li>` ).join( "" );

		return `<section class="cd-court" aria-label="Court ${ court.number }"><div class="cd-surface cd-surface--${ cur && cur.kind !== "open" ? cur.kind : "open" }">${ COURT_SVG }
			<span class="cd-num">${ court.number }</span>
			<div class="cd-now${ changed ? " is-changed" : "" }">${ nowHtml }</div>
			<ul class="cd-later">${ items ? `<li class="is-head">Later</li>${ items }` : "" }</ul></div></section>`;
	};

	// Outdoor Scroll: two rows of three on screen; the first two rows repeat at the end so the loop never jumps.
	const scrollRows = (): number => Math.ceil( view.courts.length / PerRow );
	const rowCourts = ( r: number ): Court[] => view.courts.slice( r * PerRow, r * PerRow + PerRow );

	const scrollHtml = ( minute: number ): string => {
		const n = scrollRows();
		let courts = "";

		for ( let r = 0; r < n + 2; r++ ) {
			const row = rowCourts( r % n );
			courts += row.map( c => courtHtml( c, minute ) ).join( "" ) + "<div class=\"cd-court is-empty\" aria-hidden=\"true\"></div>".repeat( PerRow - row.length );
		}

		const shown = ( p: number ): number[] => [ ...rowCourts( p % n ), ...rowCourts( ( p + 1 ) % n ) ].map( c => c.number );
		const dots = Array.from( { length: n }, ( _, p ) => {
			const cs = shown( p ).join( ", " );
			return `<button type="button" class="dot" data-page="${ p }" aria-label="Show Courts ${ cs }" title="Courts ${ cs }"><i></i></button>`;
		} ).join( "" );

		return `<main class="cd-scroll"><div class="cd-viewport"><div class="cd-floor">${ courts }</div></div>
			<nav class="cd-pager" aria-label="Courts on screen"><button type="button" data-step="-1" aria-label="Previous courts">${ ARROW( "M3 10l5-5 5 5" ) }</button>${ dots }<button type="button" data-step="1" aria-label="Next courts">${ ARROW( "M3 6l5 5 5-5" ) }</button></nav></main>`;
	};

	const floor = (): HTMLElement | null => board.querySelector<HTMLElement>( ".cd-floor" );

	const moveTo = ( p: number, animate: boolean ): void => {
		const fl = floor();
		if ( !fl ) return;

		fl.classList.toggle( "is-moving", animate );
		fl.style.transform = `translateY(${ -p * rowStep }px)`;
		$$( ".cd-pager .dot", board ).forEach( d => d.setAttribute( "aria-current", String( Number( d.dataset.page ) === p % scrollRows() ) ) );
	};

	const sizeScroll = (): void => {
		const viewport = board.querySelector<HTMLElement>( ".cd-viewport" );
		const fl = floor();
		if ( !viewport || !fl ) return;

		const gap = parseFloat( getComputedStyle( fl ).rowGap ) || 0;
		const rowH = ( viewport.clientHeight - gap ) / 2;
		fl.style.gridAutoRows = `${ rowH }px`;
		rowStep = rowH + gap;
		moveTo( scrollPos, false );
	};

	// Past the last page it slides onto the repeated rows, then quietly resets to the first.
	const goTo = ( p: number ): void => {
		const n = scrollRows();
		clearTimeout( snapTimer );

		if ( p < 0 ) {
			moveTo( n, false );
			void floor()?.offsetHeight;
			p = n - 1;
		}

		scrollPos = p;
		moveTo( p, true );
		if ( p >= n ) snapTimer = window.setTimeout( () => { scrollPos = 0; moveTo( 0, false ); }, 1200 );
	};

	const syncScrollTimer = (): void => {
		clearInterval( scrollTimer );
		scrollTimer = 0;
		if ( view.scroll && !view.closed && now() < view.closes ) scrollTimer = window.setInterval( () => goTo( scrollPos + 1 ), ScrollEvery );
	};

	// The column count whose cells come closest to a court's shape.
	const fitFloor = (): void => {
		const fl = floor();
		if ( !fl ) return;

		const n = view.courts.length;
		const gap = parseFloat( getComputedStyle( fl ).columnGap ) || 0;
		const w0 = fl.clientWidth, h0 = fl.clientHeight;
		let best = 1, score = Infinity;

		for ( let cols = 1; cols <= n; cols++ ) {
			const rows = Math.ceil( n / cols );
			const w = ( w0 - gap * ( cols - 1 ) ) / cols, h = ( h0 - gap * ( rows - 1 ) ) / rows;
			const s = Math.abs( Math.log( ( w / h ) / 2 ) ) + ( cols * rows - n ) * .04;
			if ( s < score ) { score = s; best = cols; }
		}

		fl.style.setProperty( "--cols", String( best ) );
	};

	// What's on now steps down until it fits: minutes left go first, then smaller text, then the lines under the title.
	const fitNow = ( el: HTMLElement ): void => {
		for ( const step of [ "is-tight", "is-tighter", "is-tightest" ] ) {
			if ( el.scrollHeight <= el.clientHeight + 1 ) return;
			el.classList.add( step );
		}
	};

	// Later items that don't fit are dropped, with how many more there are.
	const clipList = ( ul: HTMLElement ): void => {
		const items = $$( "li:not(.is-head)", ul );
		if ( !items.length ) return;

		const bottom = ul.getBoundingClientRect().bottom;
		const cut = items.findIndex( li => li.getBoundingClientRect().bottom > bottom + 1 );
		if ( cut < 0 ) return;

		const keep = Math.max( 0, cut - 1 );
		items.slice( keep ).forEach( li => li.remove() );

		const more = document.createElement( "li" );
		more.className = "is-more";
		more.textContent = `${ items.length - keep } more today`;
		ul.appendChild( more );
	};

	const render = (): void => {
		const minute = now();
		shownMinute = minute;
		let html = headHtml( minute );
		const closed = view.closed ?? ( minute >= view.closes ? "Closed for the Day" : null );

		if ( closed ) html += closedHtml( closed );
		else if ( view.scroll ) html += scrollHtml( minute );
		else html += `<main class="cd-floor">${ view.courts.map( c => courtHtml( c, minute ) ).join( "" ) }</main>`;

		board.innerHTML = html;
		if ( closed ) return;

		if ( view.scroll ) sizeScroll();
		else fitFloor();
		$$( ".cd-now", board ).forEach( fitNow );
		$$( ".cd-later", board ).forEach( clipList );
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

			const next = await response.json() as View;
			if ( next.day !== view.day ) {
				lastNow = {};
				scrollPos = 0;
			}

			view = next;
			loadedAt = Date.now();
			render();
			syncScrollTimer();
		}
		catch {
			// Offline or the server restarting: the board keeps counting on and the next turn tries again.
		}
	};

	board.addEventListener( "click", e => {
		const button = ( e.target as Element ).closest<HTMLButtonElement>( ".cd-pager button" );
		if ( !button ) return;

		goTo( button.dataset.page !== undefined ? Number( button.dataset.page ) : scrollPos % scrollRows() + Number( button.dataset.step ) );
		syncScrollTimer();
	} );

	setInterval( () => {
		if ( now() !== shownMinute ) render();
	}, Tick );

	setInterval( () => void refresh(), Refresh );

	let resizeTimer = 0;
	addEventListener( "resize", () => {
		clearTimeout( resizeTimer );
		resizeTimer = window.setTimeout( () => { lastNow = {}; render(); }, 80 );
	} );

	void document.fonts?.ready.then( () => { lastNow = {}; render(); } );

	const full = document.querySelector<HTMLButtonElement>( "[data-cd-full]" );
	let sleepTimer = 0;

	const wake = (): void => {
		document.body.classList.add( "is-awake" );
		clearTimeout( sleepTimer );
		sleepTimer = window.setTimeout( () => document.body.classList.remove( "is-awake" ), Awake );
	};

	addEventListener( "pointermove", wake );
	full?.addEventListener( "click", () => void document.documentElement.requestFullscreen?.().catch( () => { } ) );
	document.addEventListener( "fullscreenchange", () => document.body.classList.toggle( "is-full", !!document.fullscreenElement ) );

	render();
	syncScrollTimer();
	wake();
}

start();
