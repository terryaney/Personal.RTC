import { esc } from "../shared/dom.js";
import { makePicker, pickerPopper, publicLook, startPickers, syncPickers } from "../shared/picker.js";
import { refreshCourts } from "./court-refresh.js";

/* The staff booking dialog, every booking type (RTC-04 "Booking dialog (staff)"): _BookingDialog.cshtml's markup, CourtsModel's Dialog, Members and Save handlers. */

interface RateWindow { days: number; from: number; until: number; }
interface Rate { id: number; name: string; initials: string; kind: string; note: string; available: boolean; windows: RateWindow[]; }
interface Member { id: number; name: string; email: string | null; noCharge: boolean; displayMyName: boolean; guest: boolean; }
interface ProgramChoices { label: string; names: string[]; }
interface Day {
	date: string; dateLabel: string; day: number; opens: number; closes: number; now: number; earliest: number;
	courts: number[]; free: string[]; ballMachines: number; machines: number[]; rates: Rate[]; players: Member[];
	programs: ProgramChoices[]; instructors: string[];
}
/** BookingType names, as the Type picker's values. */
type BookingType = "Reservation" | "Pct" | "Program" | "PrivateLesson" | "Closed";
type Paid = "" | "Cash" | "Credit";
/** A player on the booking; id is null for a guest typed in, added when the booking saves. */
interface Picked { id: number | null; name: string; email: string | null; guest: boolean; noCharge: boolean; displayMyName: boolean; rate: number; custom: string; touched: boolean; paid: Paid; feeWaived: boolean; }
/** A row of the courts chain: from half hour a (counted from opening), courts c (indexes into Day.courts). */
interface Row { a: number; c: number[]; }
interface Segment { c: number; a: number; b: number; }
interface Plan { segs: Segment[]; also: number[]; }
interface Problem { message: string; field: string | null; }
interface CheckGuest { name: string; toAdd: boolean; feeWaived: boolean; }
interface Check { booked: string[]; guests: CheckGuest[]; }
interface Fact { label: string; lines: string[]; }
interface Saved { lead: string; moves: string[]; facts: Fact[]; }
interface Result { problem: Problem | null; check: Check | null; saved: Saved | null; }

const Step = 30;
const PAY: Record<Exclude<Paid, "">, string> = { Cash: "Cash", Credit: "Credit" };
/* Terry's icons (RTC-04 Paid): Font Awesome Free money-bill-1-wave (solid) and credit-card (regular). */
const BILL = "<svg viewBox=\"0 0 640 640\" aria-hidden=\"true\"><path d=\"M64 173.5L64 483.6C64 503 75.8 520.9 94.3 526.9C188.3 556.9 253.1 535.3 317.6 513.8C380 493 442 472.3 529.7 498.5C551.9 505.1 575.9 489.7 575.9 466.5L575.9 156.4C575.9 137 564.1 119.1 545.6 113.1C451.6 83.1 386.8 104.7 322.3 126.2C259.9 147 197.9 167.7 110.2 141.5C88 134.9 63.9 150.3 63.9 173.5zM320 432C267 432 224 381.9 224 320C224 258.1 267 208 320 208C373 208 416 258.1 416 320C416 381.9 373 432 320 432zM191.1 469.5C191.8 473.9 188.3 477.6 183.9 477.6C168.2 477.6 151.8 475.8 133.9 471.5C130.4 470.7 127.9 467.5 127.9 463.8L128 424C128 419.6 131.6 415.9 136 416.5C164.1 420 186.6 441.7 191.2 469.5zM512 418.6C512 423.6 507.4 427.4 502.5 426.6C487.1 424.1 472.3 422.7 458.1 422.3C453.2 422.2 449.4 417.8 450.9 413.1C458.2 389.4 478.9 371.7 504.1 368.5C508.5 368 512.1 371.6 512.1 376L512.1 418.6zM504 223.5C475.9 220 453.4 198.3 448.8 170.5C448.1 166.1 451.6 162.4 456 162.4C471.7 162.4 488.1 164.2 506 168.5C509.5 169.3 512 172.5 512 176.2L512 216.1C512 220.5 508.4 224.2 504 223.6zM181.9 217.7C186.8 217.8 190.6 222.2 189.1 226.9C181.8 250.6 161.1 268.3 135.9 271.5C131.5 272 127.9 268.4 127.9 264L127.9 221.4C127.9 216.4 132.5 212.6 137.4 213.4C152.8 215.9 167.6 217.3 181.8 217.7zM304 252C293 252 284 261 284 272C284 281.7 290.9 289.7 300 291.6L300 340L296 340C285 340 276 349 276 360C276 371 285 380 296 380L344 380C355 380 364 371 364 360C364 349 355 340 344 340L340 340L340 272C340 261 331 252 320 252L304 252z\"/></svg>";
const CARD = "<svg viewBox=\"0 0 640 640\" aria-hidden=\"true\"><path d=\"M512 176C520.8 176 528 183.2 528 192L528 224L112 224L112 192C112 183.2 119.2 176 128 176L512 176zM528 288L528 448C528 456.8 520.8 464 512 464L128 464C119.2 464 112 456.8 112 448L112 288L528 288zM128 128C92.7 128 64 156.7 64 192L64 448C64 483.3 92.7 512 128 512L512 512C547.3 512 576 483.3 576 448L576 192C576 156.7 547.3 128 512 128L128 128zM144 408C144 421.3 154.7 432 168 432L216 432C229.3 432 240 421.3 240 408C240 394.7 229.3 384 216 384L168 384C154.7 384 144 394.7 144 408zM288 408C288 421.3 298.7 432 312 432L376 432C389.3 432 400 421.3 400 408C400 394.7 389.3 384 376 384L312 384C298.7 384 288 394.7 288 408z\"/></svg>";
const NC_CHIP = "<span class=\"badge rounded-pill admin-chip admin-chip-success\" title=\"No Charge\">N/C</span>";
const G_CHIP = "<span class=\"badge rounded-pill admin-chip admin-chip-warning\" title=\"Guest\">G</span>";

/** "pat  quinlan" → "Pat Quinlan"; a guest needs a first and a last name, split at the last space. */
const titleCase = ( s: string ): string => s.trim().split( /\s+/ ).filter( Boolean ).map( w => w.charAt( 0 ).toUpperCase() + w.slice( 1 ).toLowerCase() ).join( " " );
/** "$15.50", "15.5" or "15" → 15.5; anything else, or zero, → null. */
const price = ( v: string ): number | null => {
	const s = v.replace( /[$,\s]/g, "" );
	const n = Number( s );
	return s && Number.isFinite( n ) && n > 0 && n < 10000 ? Math.round( n * 100 ) / 100 : null;
};
const money = ( n: number ): string => `$${ Number.isInteger( n ) ? n : n.toFixed( 2 ) }`;
/** 990 → "4:30pm". */
const clock = ( minutes: number ): string => {
	const h = Math.floor( minutes / 60 ) % 24;
	const m = minutes % 60;
	return `${ ( h + 11 ) % 12 + 1 }:${ String( m ).padStart( 2, "0" ) }${ h < 12 ? "am" : "pm" }`;
};

export function startBookingDialog(): void {
	const root = document.querySelector<HTMLElement>( "[data-book-dialog]" );
	if ( !root ) return;

	const $ = <T extends HTMLElement = HTMLElement>( selector: string ): T => root.querySelector<T>( selector )!;
	const form = $<HTMLFormElement>( "[data-book-form]" );
	const startSel = $<HTMLSelectElement>( "#rtcBookStart" );
	const endSel = $<HTMLSelectElement>( "#rtcBookEnd" );
	const ball = $<HTMLInputElement>( "[data-book-ball]" );
	const notes = $<HTMLInputElement>( "[data-book-notes]" );
	const typeSel = $<HTMLSelectElement>( "[data-book-type]" );
	const group = $<HTMLInputElement>( "[data-book-group]" );
	const programSel = $<HTMLSelectElement>( "[data-book-program]" );
	const instructorSel = $<HTMLSelectElement>( "[data-book-instructor]" );
	const reason = $<HTMLInputElement>( "[data-book-reason]" );
	const problemBox = $( "[data-book-problem]" );
	const checkBox = $( "[data-book-check]" );
	const chainBox = $( "[data-book-chain]" );
	const pBtn = $<HTMLButtonElement>( "#rtcBookPlayers" );
	const pText = $( "[data-book-players-text]" );
	const pSearch = $<HTMLInputElement>( "[data-book-players-search]" );
	const pItems = $( "[data-book-players-items]" );
	const doneRoot = document.getElementById( "rtcBookDone" )!;
	const modal = bootstrap.Modal.getOrCreateInstance( root );
	const doneModal = bootstrap.Modal.getOrCreateInstance( doneRoot );

	let day: Day | null = null;
	let rows = 0;
	let chain: Row[] = [];
	let chainWindow = "";
	let picked: Picked[] = [];
	let results: Member[] = [];
	let resultsFor = "";
	let confirmed = false;
	let saving = false;

	startPickers( publicLook, root );

	const d = (): Day => day!;
	const rateById = ( id: number ): Rate => d().rates.find( r => r.id === id )!;
	const toMinute = ( slot: number ): number => d().opens + slot * Step;
	const label = ( slot: number ): string => clock( toMinute( slot ) );
	const courtsText = ( v: number[] ): string => !v.length ? "Choose Courts" : v.length === 1 ? `Court ${ d().courts[ v[ 0 ] ] }` : `Courts ${ v.map( j => d().courts[ j ] ).join( ", " ) }`;
	const nowSlot = (): number => Math.floor( ( d().now - d().opens ) / Step );
	const type = (): BookingType => typeSel.value as BookingType;
	const takesPlayers = (): boolean => type() === "Reservation" || type() === "PrivateLesson";

	/* ---------- courts ---------- */
	const freeMap = (): boolean[][] => d().free.map( s => [ ...s ].map( ch => ch === "1" ) );

	/** A single court if one is free the whole time, else the chain with the fewest court changes; null when none covers it. */
	const plan = ( f: boolean[][], s: number, len: number ): Plan | null => {
		const n = f.length;
		const singles: number[] = [];

		for ( let c = 0; c < n; c++ ) {
			let ok = true;
			for ( let i = s; i < s + len; i++ ) if ( !f[ c ][ i ] ) { ok = false; break; }
			if ( ok ) singles.push( c );
		}

		if ( singles.length ) return { segs: [ { c: singles[ 0 ], a: s, b: s + len } ], also: singles.slice( 1 ) };
		if ( n === 0 || len <= 0 ) return null;

		const INF = 1e9;
		const back: number[][] = [];
		let row = Array<number>( n ).fill( INF );

		for ( let c = 0; c < n; c++ ) if ( f[ c ][ s ] ) row[ c ] = 0;

		for ( let i = s + 1; i < s + len; i++ ) {
			let best = INF, bestC = 0;
			for ( let c = 0; c < n; c++ ) if ( row[ c ] < best ) { best = row[ c ]; bestC = c; }

			const next = Array<number>( n ).fill( INF );
			const from = Array<number>( n ).fill( 0 );

			for ( let c = 0; c < n; c++ ) {
				if ( !f[ c ][ i ] ) continue;
				if ( row[ c ] <= best + 1 ) { next[ c ] = row[ c ]; from[ c ] = c; }
				else if ( best < INF ) { next[ c ] = best + 1; from[ c ] = bestC; }
			}

			back.push( from );
			row = next;
		}

		let c = 0, best = INF;
		for ( let k = 0; k < n; k++ ) if ( row[ k ] < best ) { best = row[ k ]; c = k; }
		if ( best >= INF ) return null;

		const path = Array<number>( len );
		path[ len - 1 ] = c;
		for ( let k = back.length - 1; k >= 0; k-- ) { c = back[ k ][ c ]; path[ k ] = c; }

		const segs: Segment[] = [];
		path.forEach( ( court, k ) => {
			const last = segs[ segs.length - 1 ];
			if ( last && last.c === court ) last.b = s + k + 1;
			else segs.push( { c: court, a: s + k, b: s + k + 1 } );
		} );

		return { segs, also: [] };
	};

	/** [start, end) in half hours from opening; null before a start is chosen. */
	const windowOf = (): [ number, number ] | null => {
		if ( startSel.value === "" ) return null;

		const si = ( Number( startSel.value ) - d().opens ) / Step;
		const length = form.querySelector<HTMLInputElement>( "input[name=rtcBookLen]:checked" )!.value;
		const ei = length === "other" ? ( Number( endSel.value ) - d().opens ) / Step : si + Number( length );

		return [ si, Math.min( Math.max( ei, si + 1 ), rows ) ];
	};

	const runFrom = ( f: boolean[][], c: number, a: number ): number => { let j = a; while ( j < rows && f[ c ][ j ] ) j++; return j - a; };
	const hrsText = ( n: number ): string => `${ ( n / 2 ).toFixed( 1 ) } hrs free`;
	const rowEnd = ( k: number ): number => chain[ k + 1 ]?.a ?? windowOf()![ 1 ];
	const segments = (): { a: number; b: number; c: number[] }[] => chain.map( ( r, k ) => ( { a: r.a, b: rowEnd( k ), c: r.c } ) );

	const pickCourt = ( k: number, c: number ): void => {
		const f = freeMap();
		const [ , ei ] = windowOf()!;
		const row = chain[ k ];
		const full = runFrom( f, c, row.a ) >= ei - row.a;

		chain = chain.slice( 0, k + 1 );

		if ( full && k > 0 ) row.c = [ c ];
		else if ( full ) {
			const fullNow = row.c.filter( x => runFrom( f, x, row.a ) >= ei - row.a );
			row.c = fullNow.includes( c ) ? fullNow.filter( x => x !== c ) : [ ...fullNow, c ].sort( ( x, y ) => x - y );
		}
		else {
			row.c = [ c ];
			chain.push( { a: row.a + runFrom( f, c, row.a ), c: [] } );
		}
	};

	const resetChain = ( keep: number[] ): void => {
		const [ si, ei ] = windowOf()!;
		const f = freeMap();
		const ok = keep.filter( c => runFrom( f, c, si ) > 0 );

		chain = [ { a: si, c: [] } ];
		if ( ok.length === 1 || ok.every( c => runFrom( f, c, si ) >= ei - si ) ) ok.forEach( c => pickCourt( 0, c ) );
	};

	const chainHtml = (): string => {
		const f = freeMap();
		const [ , ei ] = windowOf()!;
		const n = d().courts.length;

		return chain.map( ( row, k ) => {
			const possible = !!plan( f, row.a, ei - row.a );
			const items = Array.from( { length: n }, ( _, c ) => {
				const run = runFrom( f, c, row.a );
				const full = run >= ei - row.a;
				const next = row.a + run;
				const ok = possible && run > 0 && ( full || !!plan( f, next, ei - next ) );
				const multi = full && k === 0;
				const hours = k > 0 ? Math.min( run, ei - row.a ) : run;

				return `<button type="button" class="dropdown-item${ multi ? " is-full" : "" }" role="option" aria-selected="${ row.c.includes( c ) }" data-row="${ k }" data-c="${ c }"${ ok ? "" : " disabled" }><span class="rtc-pick-dot" aria-hidden="true"></span><span class="rtc-pick-label is-inline">Court ${ d().courts[ c ] } <small>(${ run ? hrsText( hours ) : "0 hrs free" })</small></span></button>`;
			} ).join( "" );

			const none = possible ? "" : "<div class=\"rtc-pick-none\">No Reservation Possible</div><hr class=\"dropdown-divider\">";
			const prev = chain[ k - 1 ];
			const canRemove = k > 0 && Array.from( { length: n }, ( _, c ) => c ).some( c => runFrom( f, c, prev.a ) >= ei - prev.a );
			const text = row.c.length ? courtsText( row.c ) : possible ? "Choose Courts" : "No Reservation Possible";

			return `${ k === 1 ? "<div class=\"rtc-chain-then\">Then do the following moves:</div>" : "" }<div class="rtc-chain-row${ k ? " is-then" : "" }"><b>At ${ label( row.a ) },</b><span>use</span>
				<div class="dropdown rtc-pick rtc-chain-pick"><button class="form-select rtc-pick-toggle rtc-num${ row.c.length ? "" : " is-empty" }" type="button" data-bs-toggle="dropdown" data-bs-auto-close="outside" aria-haspopup="listbox" aria-expanded="false" aria-label="Courts from ${ label( row.a ) }">${ text }</button><div class="dropdown-menu rtc-pick-menu" role="listbox"${ k ? "" : " aria-multiselectable=\"true\"" }>${ none }${ items }</div></div>
				${ canRemove ? `<button type="button" class="rtc-action rtc-action--danger rtc-chain-x" data-row="${ k }">Remove</button>` : "" }</div>`;
		} ).join( "" );
	};

	chainBox.addEventListener( "click", e => {
		const option = ( e.target as Element ).closest<HTMLButtonElement>( ".rtc-pick-menu [data-c]" );
		const remove = ( e.target as Element ).closest<HTMLElement>( ".rtc-chain-x" );

		if ( option && !option.disabled ) {
			const k = Number( option.dataset.row );
			const keepOpen = option.classList.contains( "is-full" );

			pickCourt( k, Number( option.dataset.c ) );
			syncForm();

			// The clicked item was replaced on re-render, so Bootstrap's outside-click check would close a menu shown now.
			if ( keepOpen ) setTimeout( () => bootstrap.Dropdown.getOrCreateInstance( chainBox.querySelectorAll( ".rtc-chain-pick > button" )[ k ] ).show() );
		}

		if ( remove ) {
			const k = Number( remove.dataset.row );
			chain = chain.slice( 0, k );
			chain[ k - 1 ].c = [];
			syncForm();
		}
	} );

	/* ---------- suggestion and the small availability grid ---------- */
	const renderAvail = (): void => {
		const w = windowOf();
		const f = freeMap();
		const n = d().courts.length;
		let a: number, b: number;

		if ( !w ) {
			$( "[data-book-suggest]" ).innerHTML = "<div class=\"rtc-suggest is-blank\"><span>Choose a start time to see a suggestion and the courts.</span></div>";
			a = Math.max( 0, nowSlot() - 2 );
			b = Math.min( rows, a + 12 );
		}
		else {
			const [ si, ei ] = w;
			const p = plan( f, si, ei - si );
			const say = !p ? "" : p.segs.length > 1
				? p.segs.map( g => `Court ${ d().courts[ g.c ] } ${ label( g.a ) }–${ label( g.b ) }` ).join( " → " )
				: `Court ${ d().courts[ p.segs[ 0 ].c ] }${ p.also.length ? ` (or ${ p.also.map( c => d().courts[ c ] ).join( ", " ) })` : "" }, the whole time`;

			$( "[data-book-suggest]" ).innerHTML = !p
				? `<div class="rtc-suggest is-none"><span><b>No reservation possible</b> ${ label( si ) }–${ label( ei ) }. Try another start time or length.</span></div>`
				: `<div class="rtc-suggest"><span><b>Suggested:</b> ${ say }</span><button type="button" class="btn btn-outline-primary" data-apply="${ esc( JSON.stringify( p.segs ) ) }">Use This</button></div>`;
			a = Math.max( 0, si - 2 );
			b = Math.min( rows, ei + 2 );
		}

		let html = `<span></span>${ d().courts.map( c => `<b>${ c }</b>` ).join( "" ) }`;

		for ( let i = a; i < b; i++ ) {
			const hour = toMinute( i ) % 60 === 0;
			html += `<span class="t${ hour ? " is-hour" : "" }">${ hour ? label( i ) : "" }</span>${ Array.from( { length: n }, ( _, j ) => `<i class="${ f[ j ][ i ] ? "is-open" : "" }${ hour ? " is-hour" : "" }"></i>` ).join( "" ) }`;
		}

		$( "[data-book-grid]" ).innerHTML = b > a
			? `<div class="rtc-avgrid" style="--n:${ n }" role="img" aria-label="Open courts ${ label( a ) } to ${ label( b ) }">${ html }</div>`
			: "<p class=\"form-text\">The courts are closed this day.</p>";
	};

	$( "[data-book-suggest]" ).addEventListener( "click", e => {
		const apply = ( e.target as Element ).closest<HTMLElement>( "[data-apply]" );
		if ( !apply ) return;

		chain = ( JSON.parse( apply.dataset.apply! ) as Segment[] ).map( g => ( { a: g.a, c: [ g.c ] } ) );
		syncForm();
	} );

	/* ---------- ball machine ---------- */
	const renderBall = (): void => {
		const count = d().ballMachines;
		const w = windowOf();
		const used = w ? Math.max( 0, ...d().machines.slice( w[ 0 ], w[ 1 ] ) ) : 0;
		const free = Math.max( 0, count - used );

		ball.disabled = free === 0;
		if ( free === 0 ) ball.checked = false;

		$( "[data-book-ball-note]" ).textContent = `${ free } Free`;
	};

	/* ---------- players: one multi-select picker over the member list, guests typed in; a rate per player ---------- */
	bootstrap.Dropdown.getOrCreateInstance( pBtn, {
		autoClose: "outside",
		popperConfig: config => {
			const base = pickerPopper( false )( config );
			// A transform on this menu would become the containing block of the fixed rate menus inside it and misplace them.
			return { ...base, modifiers: [ ...( base.modifiers as unknown[] ), { name: "computeStyles", options: { gpuAcceleration: false } } ] };
		}
	} );

	const customText = ( p: Picked, sep: string ): string => {
		const amount = price( p.custom );
		return rateById( p.rate ).kind === "custom" && amount ? sep + money( amount ) : "";
	};
	const rateLine = ( p: Picked ): string => {
		const fee = !p.guest ? "" : p.feeWaived ? ", Guest Fee waived" : ", with Guest Fee";
		const paid = p.paid ? `, paid ${ PAY[ p.paid ] }` : ", not paid";
		return `<b>${ esc( p.name ) }</b>${ p.guest ? " (guest)" : "" }: ${ esc( rateById( p.rate ).name ) }${ customText( p, ", " ) }${ customText( p, "" ) ? " per hour" : "" }${ fee }${ paid }`;
	};

	// Bootstrap allows one component per element and the button holds the dropdown, so the popover sits on its text; it opens only while the names are cut off.
	const pTip = new bootstrap.Popover( pText, {
		content: () => picked.length && pText.scrollWidth > pText.clientWidth ? `<ul>${ picked.map( p => `<li>${ rateLine( p ) }</li>` ).join( "" ) }</ul>` : "",
		html: true,
		trigger: "hover",
		placement: "top",
		customClass: "rtc-pop"
	} );

	const renderPlayerText = (): void => {
		const tag = ( p: Picked ): string => {
			const parts = [ p.guest ? "G" : "", rateById( p.rate ).initials + customText( p, " " ) + ( p.guest && !p.feeWaived ? " w/GF" : "" ) ].filter( Boolean );
			return `${ p.name } (${ parts.join( ", " ) })`;
		};

		pText.textContent = picked.map( tag ).join( ", " ) || "Choose Players";
		pBtn.classList.toggle( "is-empty", !picked.length );
	};

	const startMinute = (): number => startSel.value === "" ? d().now : Number( startSel.value );

	/** No Charge for an N/C member; otherwise the first Court Time or Prime-Time rate whose window covers the start; else Court Time. */
	const rateAt = ( p: { guest: boolean; noCharge: boolean } ): number => {
		const rates = d().rates;
		const minute = startMinute();
		const nc = !p.guest && p.noCharge ? rates.find( r => r.kind === "nocharge" ) : undefined;
		const hit = rates.find( r => ( r.kind === "standard" || r.kind === "prime" ) && r.windows.some( w => ( w.days & d().day ) !== 0 && w.from <= minute && minute < w.until ) );

		return ( nc ?? hit ?? rates.find( r => r.kind === "standard" ) ?? rates[ 0 ] ).id;
	};

	const newPlayer = ( m: Omit<Picked, "rate" | "custom" | "touched" | "paid" | "feeWaived"> ): Picked =>
		( { ...m, rate: rateAt( m ), custom: "", touched: false, paid: "", feeWaived: false } );

	const memberOption = ( m: Member, on: boolean ): string => {
		const note = m.guest ? "Guest" : [ m.email || "No email", m.displayMyName ? "Name shown publicly" : "" ].filter( Boolean ).join( " · " );
		return `<button type="button" class="dropdown-item" role="option" aria-selected="${ on }" data-id="${ m.id }"><span class="rtc-pick-dot" aria-hidden="true"></span><span class="rtc-pick-label">${ esc( m.name ) }<small>${ esc( note ) }</small></span>${ m.guest ? G_CHIP : m.noCharge ? NC_CHIP : "" }</button>`;
	};

	const rateOptions = ( selected: number ): string => {
		const option = ( r: Rate ): string => `<option value="${ r.id }" data-note="${ esc( r.note ) }"${ r.available ? "" : " disabled" }${ r.id === selected ? " selected" : "" }>${ esc( r.name ) } (${ esc( r.initials ) })</option>`;
		const rates = d().rates.filter( r => r.kind !== "promotion" );
		const promotions = d().rates.filter( r => r.kind === "promotion" );

		return `<optgroup label="Rates">${ rates.map( option ).join( "" ) }</optgroup>${ promotions.length ? `<optgroup label="Promotions">${ promotions.map( option ).join( "" ) }</optgroup>` : "" }`;
	};

	/* Paid: the bill for Cash, the card for Credit, a faded bill until paid; tapping the chosen one clears it. */
	const paidHtml = ( p: Picked, k: number ): string => `<div class="dropdown rtc-paid"><button type="button" class="rtc-icon-btn rtc-paid-btn ${ p.paid ? "is-paid" : "is-unpaid" }" data-paid-btn="${ k }" data-bs-toggle="dropdown" aria-haspopup="listbox" aria-expanded="false" aria-label="Paid, ${ esc( p.name ) }: ${ p.paid ? PAY[ p.paid ] : "not paid" }" title="${ p.paid ? `Paid by ${ PAY[ p.paid ] }` : "Not paid" }">${ p.paid === "Credit" ? CARD : BILL }</button>
		<div class="dropdown-menu dropdown-menu-end rtc-pick-menu rtc-paid-menu" role="listbox" aria-label="How ${ esc( p.name ) } paid">${ ( Object.keys( PAY ) as Exclude<Paid, "">[] ).map( v => `<button type="button" class="dropdown-item" role="option" aria-selected="${ p.paid === v }" data-paid="${ v }" data-k="${ k }"><span class="rtc-pick-dot" aria-hidden="true"></span><span class="rtc-pick-label">${ PAY[ v ] }</span></button>` ).join( "" ) }</div></div>`;
	const makePaid = ( scope: ParentNode ): void => scope.querySelectorAll( "[data-paid-btn]" ).forEach( b => bootstrap.Dropdown.getOrCreateInstance( b, { popperConfig: pickerPopper( true ) } ) );
	const customBox = ( p: Picked, k: number ): string => `<input class="form-control form-control-sm rtc-num rtc-custom" type="text" inputmode="decimal" maxlength="9" autocomplete="off" placeholder="$ per hour" aria-label="Custom hourly price for ${ esc( p.name ) }" data-k="${ k }" value="${ esc( p.custom ) }"${ rateById( p.rate ).kind === "custom" ? "" : " hidden" }>`;

	/** A picked player anchored at the top, with their rate picker and Paid beside them. */
	const anchoredOption = ( p: Picked, k: number ): string => {
		const option = p.id !== null
			? memberOption( { id: p.id, name: p.name, email: p.email, guest: p.guest, noCharge: p.noCharge, displayMyName: p.displayMyName }, true )
			: `<button type="button" class="dropdown-item" role="option" aria-selected="true" data-gi="${ k }"><span class="rtc-pick-dot" aria-hidden="true"></span><span class="rtc-pick-label">${ esc( p.name ) }<small>New guest, added when the booking saves</small></span>${ G_CHIP }</button>`;
		const fee = p.guest ? ` data-guest-fee="${ p.feeWaived ? "off" : "on" }"` : "";

		return `<div class="rtc-pick-row">${ option }<div class="rtc-pick-rate">${ customBox( p, k ) }<label class="visually-hidden" for="rtcBookRate${ k }">Rate for ${ esc( p.name ) }</label><select id="rtcBookRate${ k }" data-k="${ k }" data-picker data-picker-columns${ fee }>${ rateOptions( p.rate ) }</select>${ paidHtml( p, k ) }</div></div>`;
	};

	/** A guest's Guest Fee switch in the Rates header of their rate picker. */
	const guestFeeSwitch = ( select: HTMLSelectElement ): string => {
		const fee = select.dataset.guestFee;
		const k = select.dataset.k;

		return !fee ? "" : `<span class="form-check form-switch"><input class="form-check-input" type="checkbox" role="switch" id="rtcBookGf${ k }" data-gf="${ k }"${ fee === "on" ? " checked" : "" }><label class="form-check-label" for="rtcBookGf${ k }">Guest Fee</label></span>`;
	};

	const words = (): string[] => pSearch.value.trim().toLowerCase().split( /\s+/ ).filter( Boolean );
	const matches = ( text: string ): boolean => words().every( w => text.toLowerCase().includes( w ) );

	const renderPlayerMenu = (): void => {
		const query = pSearch.value.trim();
		const typedName = titleCase( query );
		const twoNames = words().length >= 2;
		const ids = new Set( picked.filter( p => p.id !== null ).map( p => p.id ) );
		const found = results.filter( m => !ids.has( m.id ) && matches( `${ m.name } ${ m.email ?? "" }` ) );
		const top = picked.map( ( p, k ) => ( { p, k } ) ).filter( ( { p } ) => matches( p.name ) ).map( ( { p, k } ) => anchoredOption( p, k ) ).join( "" );
		const answered = resultsFor === query;

		const guest = words().length && answered && !results.some( m => matches( `${ m.name } ${ m.email ?? "" }` ) ) && !picked.some( p => p.name.toLowerCase() === typedName.toLowerCase() )
			? `<button type="button" class="dropdown-item" role="option" aria-selected="false" data-new-guest${ twoNames ? "" : " disabled" }><span class="rtc-pick-dot" aria-hidden="true"></span><span class="rtc-pick-label">Use '${ esc( typedName ) }' as a guest${ twoNames ? "" : "<small>Type a first and a last name</small>" }</span>${ G_CHIP }</button>`
			: "";
		const rest = guest + found.map( m => memberOption( m, false ) ).join( "" );
		const waiting = words().length && !answered && !rest ? "<div class=\"rtc-pick-foot border-0 mt-0\">Searching…</div>" : "";

		pItems.innerHTML = ( top + ( top && rest ? "<hr class=\"dropdown-divider\">" : "" ) + rest || waiting || "<div class=\"rtc-pick-foot border-0 mt-0\">No matches.</div>" )
			+ "<div class=\"rtc-pick-foot\">Busiest reservers first, up to 100, guests (G) included. Type to search everyone.</div>";
		pItems.querySelectorAll<HTMLSelectElement>( "select[data-picker]" ).forEach( s => makePicker( s, publicLook, { headControl: guestFeeSwitch } ) );
		makePaid( pItems );
		syncPickers();
	};

	let searchTimer = 0;
	let searchSeq = 0;

	const search = (): void => {
		const query = pSearch.value.trim();
		const seq = ++searchSeq;

		clearTimeout( searchTimer );

		if ( !query ) {
			results = d().players;
			resultsFor = "";
			return;
		}

		searchTimer = window.setTimeout( async () => {
			try {
				const url = new URL( root.dataset.bookMembers!, location.href );
				url.searchParams.set( "q", query );

				const response = await fetch( url, { headers: { Accept: "application/json" } } );
				if ( !response.ok || seq !== searchSeq ) return;

				results = await response.json() as Member[];
				resultsFor = query;
				renderPlayerMenu();
			}
			catch {
				// The next keystroke searches again.
			}
		}, 200 );
	};

	const afterPick = (): void => {
		pSearch.value = "";
		search();
		renderPlayerText();
		renderPlayerMenu();
		syncForm();
		pSearch.focus();
	};

	pBtn.addEventListener( "show.bs.dropdown", () => { pTip.hide(); pTip.disable(); pSearch.value = ""; search(); renderPlayerMenu(); } );
	pBtn.addEventListener( "shown.bs.dropdown", () => pSearch.focus() );
	pBtn.addEventListener( "hidden.bs.dropdown", () => pTip.enable() );
	root.addEventListener( "hide.bs.modal", () => pTip.hide() );
	pSearch.addEventListener( "input", () => { search(); renderPlayerMenu(); } );
	pSearch.addEventListener( "keydown", e => {
		if ( e.key === "ArrowDown" ) {
			e.preventDefault();
			pItems.querySelector<HTMLElement>( ":scope > [role=option], :scope > .rtc-pick-row > [role=option]" )?.focus();
		}
		else if ( e.key === "Enter" ) {
			e.preventDefault();
			( pItems.querySelector<HTMLElement>( "[data-new-guest]:not(:disabled)" ) ?? pItems.querySelector<HTMLElement>( ":scope > [data-id][aria-selected=false]" ) )?.click();
		}
	} );

	pItems.addEventListener( "click", e => {
		const target = e.target as Element;
		if ( target.closest( ".rtc-pick-rate" ) ) return;

		const option = target.closest<HTMLButtonElement>( "[role=option]" );
		if ( !option || option.disabled ) return;

		if ( option.dataset.newGuest !== undefined ) {
			const name = titleCase( pSearch.value );
			if ( name.includes( " " ) ) picked.push( newPlayer( { id: null, name, email: null, guest: true, noCharge: false, displayMyName: false } ) );
		}
		else if ( option.dataset.gi !== undefined ) {
			picked.splice( Number( option.dataset.gi ), 1 );
		}
		else {
			const id = Number( option.dataset.id );
			const k = picked.findIndex( p => p.id === id );
			const m = results.find( r => r.id === id ) ?? picked[ k ];

			if ( k >= 0 ) picked.splice( k, 1 );
			else if ( m ) picked.push( newPlayer( { id, name: m.name, email: m.email, guest: m.guest, noCharge: m.noCharge, displayMyName: m.displayMyName } ) );
		}

		afterPick();
	} );

	pItems.addEventListener( "click", e => {
		const option = ( e.target as Element ).closest<HTMLElement>( "[data-paid]" );
		if ( !option ) return;

		const k = Number( option.dataset.k );
		const p = picked[ k ];
		const holder = option.closest<HTMLElement>( ".rtc-paid" )!;
		const value = option.dataset.paid as Exclude<Paid, "">;

		p.paid = p.paid === value ? "" : value;
		bootstrap.Dropdown.getOrCreateInstance( holder.querySelector( "[data-paid-btn]" )! ).hide();

		const fresh = document.createElement( "div" );
		fresh.innerHTML = paidHtml( p, k );
		holder.replaceWith( fresh.firstElementChild! );

		const placed = pItems.querySelector<HTMLElement>( `[data-paid-btn="${ k }"]` )!;
		makePaid( placed.parentElement! );
		placed.focus();
		renderPlayerText();
	} );

	pItems.addEventListener( "change", e => {
		const gf = ( e.target as Element ).closest<HTMLInputElement>( "[data-gf]" );

		if ( gf ) {
			picked[ Number( gf.dataset.gf ) ].feeWaived = !gf.checked;
			pItems.querySelector<HTMLSelectElement>( `select[data-k="${ gf.dataset.gf }"]` )!.dataset.guestFee = gf.checked ? "on" : "off";
			renderPlayerText();
			return;
		}

		const select = ( e.target as Element ).closest<HTMLSelectElement>( "select[data-k]" );
		if ( !select ) return;

		const p = picked[ Number( select.dataset.k ) ];
		p.rate = Number( select.value );
		p.touched = true;

		const box = pItems.querySelector<HTMLInputElement>( `.rtc-custom[data-k="${ select.dataset.k }"]` )!;
		box.hidden = rateById( p.rate ).kind !== "custom";

		// The picker refocuses its button after the change event, so the box takes focus a turn later.
		if ( !box.hidden ) setTimeout( () => box.focus() );
		renderPlayerText();
	} );

	pItems.addEventListener( "input", e => {
		const box = ( e.target as Element ).closest<HTMLInputElement>( ".rtc-custom" );
		if ( !box ) return;

		picked[ Number( box.dataset.k ) ].custom = box.value;
		renderPlayerText();
	} );

	pItems.addEventListener( "keydown", e => {
		if ( e.key === "Enter" && ( e.target as Element ).closest( ".rtc-custom" ) ) e.preventDefault();
	} );

	/** A player's rate follows the start until staff pick one. */
	const updateRateDefaults = (): void => {
		let changed = false;

		picked.forEach( p => {
			if ( p.touched ) return;

			const rate = rateAt( p );
			if ( rate === p.rate ) return;

			p.rate = rate;
			changed = true;
		} );

		if ( changed ) renderPlayerText();
	};

	/* ---------- the form ---------- */
	const options = ( from: number, to: number ): string => {
		let html = "";
		for ( let i = from; i <= to; i++ ) html += `<option value="${ toMinute( i ) }">${ label( i ) }</option>`;
		return html;
	};

	const hideMessages = (): void => {
		problemBox.hidden = true;
		checkBox.hidden = true;
		confirmed = false;
	};

	function syncForm(): void {
		const has = startSel.value !== "";
		const length = form.querySelector<HTMLInputElement>( "input[name=rtcBookLen]:checked" )!.value;

		$( "[data-book-end-wrap]" ).hidden = !has || length !== "other";
		form.querySelectorAll<HTMLElement>( "[data-book-for]" ).forEach( el => el.hidden = !el.dataset.bookFor!.split( " " ).includes( type() ) );

		if ( has ) {
			const si = ( Number( startSel.value ) - d().opens ) / Step;
			const want = endSel.value === "" ? toMinute( si + 2 ) : Number( endSel.value );

			endSel.innerHTML = options( si + 1, rows );
			endSel.value = String( Math.min( Math.max( want, toMinute( si + 1 ) ), toMinute( rows ) ) );
		}

		const w = windowOf();

		if ( w ) {
			const key = w.join( "-" );
			if ( key !== chainWindow ) { chainWindow = key; resetChain( chain[ 0 ]?.c ?? [] ); }
			chainBox.innerHTML = chainHtml();
		}
		else {
			chainWindow = "";
			chainBox.innerHTML = "";
		}

		updateRateDefaults();
		renderAvail();
		renderBall();
		syncPickers();
		hideMessages();
	}

	form.addEventListener( "change", e => {
		if ( !( e.target as Element ).closest( "[data-book-players], [data-book-notes], [data-book-group], [data-book-reason]" ) ) syncForm();
	} );

	/* Group Name starts as "PCT" (RTC-04); the select's own change runs syncForm through the form listener above. */
	typeSel.addEventListener( "change", () => {
		if ( type() === "Pct" && !group.value.trim() ) group.value = "PCT";
	} );

	/** The Class or Program groups, and the active pros for Instructor, from the day just loaded. */
	const fillChoices = (): void => {
		programSel.innerHTML = "<option value=\"\">Choose a Program</option>" + d().programs.map( g =>
			`<optgroup label="${ esc( g.label ) }">${ g.names.map( n => `<option value="${ esc( n ) }">${ esc( n ) }</option>` ).join( "" ) }</optgroup>` ).join( "" );
		instructorSel.innerHTML = "<option value=\"\">None</option>" + d().instructors.map( n => `<option value="${ esc( n ) }">${ esc( n ) }</option>` ).join( "" );
		programSel.value = "";
		instructorSel.value = "";
	};

	/* ---------- save ---------- */
	const showProblem = ( message: string, field: string | null ): void => {
		problemBox.textContent = message;
		problemBox.hidden = false;

		if ( field === "start" ) document.getElementById( "rtcBookStart" )?.focus();
		else if ( field === "courts" ) chainBox.querySelector<HTMLElement>( ".rtc-chain-pick > button" )?.focus();
		else if ( field === "players" ) pBtn.focus();
		else if ( field === "group" ) group.focus();
		else if ( field === "reason" ) reason.focus();
		else if ( field === "program" || field === "instructor" ) document.getElementById( field === "program" ? "rtcBookProgram" : "rtcBookInstructor" )?.focus();
		else if ( field?.startsWith( "custom:" ) ) {
			bootstrap.Dropdown.getOrCreateInstance( pBtn ).show();
			setTimeout( () => pItems.querySelector<HTMLElement>( `.rtc-custom[data-k="${ field.slice( 7 ) }"]` )?.focus(), 50 );
		}
		else problemBox.scrollIntoView( { block: "nearest" } );
	};

	const showCheck = ( check: Check ): void => {
		let html = "";

		if ( check.booked.length ) html += `<h4>Already Booked</h4><ul>${ check.booked.map( b => `<li><span>${ esc( b ) }</span></li>` ).join( "" ) }</ul>`;
		if ( check.guests.length ) html += `<h4>Guests</h4><p class="mb-1">The following guests will be added to the database or have their guest fee waived for this booking. Please confirm the information is correct.</p><ul>${ check.guests.map( g =>
			`<li><b>${ esc( g.name ) }</b>${ g.toAdd ? "<span class=\"badge rounded-pill admin-chip\">To Add</span>" : "" }${ g.feeWaived ? "<span class=\"badge rounded-pill admin-chip admin-chip-warning\">Fee Waived</span>" : "" }</li>` ).join( "" ) }</ul>`;

		$( "[data-book-check-body]" ).innerHTML = html;
		checkBox.hidden = false;
		checkBox.scrollIntoView( { block: "nearest" } );
		$<HTMLButtonElement>( "[data-book-check-yes]" ).focus();
	};

	const showDone = ( saved: Saved ): void => {
		doneRoot.querySelector( "[data-done-lead]" )!.textContent = saved.lead;

		const moves = doneRoot.querySelector<HTMLElement>( "[data-done-moves]" )!;
		moves.hidden = saved.moves.length === 0;
		moves.innerHTML = saved.moves.map( m => `<li>${ esc( m ) }</li>` ).join( "" );

		doneRoot.querySelector( "[data-done-facts]" )!.innerHTML = saved.facts.map( f => `<dt>${ esc( f.label ) }</dt><dd>${ f.lines.map( esc ).join( "<br>" ) }</dd>` ).join( "" );

		// A second modal shown while the first is still closing loses its backdrop, so it waits for hidden.
		root.addEventListener( "hidden.bs.modal", () => doneModal.show(), { once: true } );
		modal.hide();
	};

	$( "[data-book-check-yes]" ).addEventListener( "click", () => {
		confirmed = true;
		checkBox.hidden = true;
		form.requestSubmit();
	} );

	$( "[data-book-check-no]" ).addEventListener( "click", () => {
		checkBox.hidden = true;
		$<HTMLButtonElement>( "[data-book-submit]" ).focus();
	} );

	form.addEventListener( "submit", async e => {
		e.preventDefault();
		if ( saving ) return;

		const w = windowOf();
		if ( !w ) return showProblem( "Choose a start time for the booking.", "start" );

		const segs = segments();
		const empty = segs.find( s => !s.c.length );
		if ( empty ) return showProblem( `Choose a court for ${ label( empty.a ) }–${ label( empty.b ) }.`, "courts" );
		if ( type() === "Reservation" && !picked.length ) return showProblem( "Add at least one player to save a reservation.", "players" );
		if ( type() === "Program" && !programSel.value.trim() ) return showProblem( "Choose a class or program, or type its name.", "program" );
		if ( type() === "Closed" && !reason.value.trim() ) return showProblem( "Type why the court is closed, e.g. Net repair.", "reason" );

		const players = takesPlayers() ? picked : [];
		const custom = players.findIndex( p => rateById( p.rate ).kind === "custom" && !price( p.custom ) );
		if ( custom >= 0 ) return showProblem( `Type an hourly price for ${ players[ custom ].name }'s Custom rate, e.g. 15 or $15.50.`, `custom:${ custom }` );

		const body = {
			date: d().date,
			start: toMinute( w[ 0 ] ),
			end: toMinute( w[ 1 ] ),
			type: type(),
			segments: segs.map( s => ( { start: toMinute( s.a ), courts: s.c.map( j => d().courts[ j ] ) } ) ),
			players: players.map( p => ( { memberId: p.id, name: p.id === null ? p.name : null, rateId: p.rate, custom: p.custom, guestFeeWaived: p.feeWaived, paidBy: p.paid || null } ) ),
			ballMachine: type() === "Reservation" && ball.checked,
			groupName: type() === "Pct" ? group.value : null,
			programName: type() === "Program" ? programSel.value : null,
			instructor: type() === "PrivateLesson" ? instructorSel.value : null,
			reason: type() === "Closed" ? reason.value : null,
			notes: notes.value,
			confirmed
		};

		saving = true;
		confirmed = false;

		try {
			const response = await fetch( root.dataset.bookSave!, {
				method: "POST",
				headers: {
					"Content-Type": "application/json",
					Accept: "application/json",
					RequestVerificationToken: form.querySelector<HTMLInputElement>( "input[name=__RequestVerificationToken]" )!.value
				},
				body: JSON.stringify( body )
			} );

			if ( !response.ok ) return showProblem( response.status === 403 ? "Your sign-in no longer makes bookings. Sign in again to save." : "The booking couldn't be saved. Try again.", null );

			const result = await response.json() as Result;

			if ( result.problem ) showProblem( result.problem.message, result.problem.field );
			else if ( result.check ) showCheck( result.check );
			else if ( result.saved ) {
				showDone( result.saved );
				void refreshCourts();
			}
		}
		catch {
			showProblem( "The booking couldn't be saved. Check the connection and try again.", null );
		}
		finally {
			saving = false;
		}
	} );

	doneRoot.addEventListener( "shown.bs.modal", () => doneRoot.querySelector<HTMLElement>( "[data-done-ok]" )!.focus() );

	/* ---------- opening it ---------- */
	/** @param court a court to start on (an open slot on the Full Schedule); @param start minutes after midnight, none for Book Other Time; @param minutes 60 or 90. */
	const openBook = async ( court: number | null, start: number | null, minutes: number ): Promise<void> => {
		try {
			const response = await fetch( root.dataset.bookDialog!, { headers: { Accept: "application/json" } } );
			if ( !response.ok ) throw new Error( String( response.status ) );

			day = await response.json() as Day;
		}
		catch {
			window.alert( "The booking dialog couldn't load. Refresh the page and try again." );
			return;
		}

		rows = ( d().closes - d().opens ) / Step;
		form.reset();
		fillChoices();
		hideMessages();
		$( "[data-book-date]" ).textContent = d().dateLabel;

		const first = ( d().earliest - d().opens ) / Step;
		startSel.innerHTML = `<option value="">Choose a Start</option>${ rows > first ? options( first, rows - 1 ) : "" }`;
		startSel.value = start !== null && start >= d().earliest && start < d().closes ? String( Math.min( start, toMinute( rows - 1 ) ) ) : "";
		endSel.innerHTML = "";

		const length = form.querySelector<HTMLInputElement>( `#rtcBookLen${ minutes / Step }` );
		if ( length ) length.checked = true;

		const column = court === null ? -1 : d().courts.indexOf( court );
		chain = column >= 0 ? [ { a: 0, c: [ column ] } ] : [];
		chainWindow = "";
		picked = [];
		results = d().players;
		resultsFor = "";
		pSearch.value = "";

		renderPlayerText();
		syncForm();
		modal.show();
	};

	document.addEventListener( "click", e => {
		const target = e.target as Element;
		const quick = target.closest<HTMLElement>( "[data-book-start]" );
		const other = target.closest<HTMLElement>( "[data-book-other]" );
		const cell = target.closest<HTMLElement>( "[data-bookable] .rtc-cg-cell[data-start]" );

		if ( quick ) void openBook( null, Number( quick.dataset.bookStart ), Number( quick.dataset.bookMinutes ) );
		else if ( other ) void openBook( null, null, 60 );
		else if ( cell ) void openBook( Number( cell.dataset.court ), Number( cell.dataset.start ), 60 );
	} );
}
