import { publicDateLook, startDateBoxes, syncDateBoxes } from "../shared/date-picker.js";
import { esc } from "../shared/dom.js";
import { blockEnterSubmit } from "../shared/enter-keys.js";
import { whileBusy } from "../shared/busy.js";
import { makePicker, pickerPopper, publicLook, startPickers, syncPickers } from "../shared/picker.js";
import { refreshCourts } from "./court-refresh.js";
import { placeCourts } from "./court-pager.js";
import { startCourtSelect } from "./court-select.js";
import { kindOf, renderSchedulePreview, type CourtPick, type PendingChip, type PickGhost, type ScheduleView } from "./court-schedule.js";
import { showFetchProblem, showNotice } from "./notice.js";
import { startRelease } from "./booking-release.js";

/* The staff booking dialog, every booking type (RTC-04 "Booking dialog (staff)"): _BookingDialog.cshtml's markup, CourtsModel's Dialog, Members and Save handlers. */

interface RateWindow { days: number; from: number; until: number; }
interface Rate { id: number; name: string; initials: string; kind: string; note: string; available: boolean; windows: RateWindow[]; cents: number; }
interface Member { id: number; name: string; email: string | null; noCharge: boolean; guest: boolean; }
/** A program alone, one of its levels (by schedule when it has several), or a club event, with their current names; a typed name has no ids. */
interface ProgramChoice { name: string; schedule: string | null; level: string | null; programId: number | null; scheduleKey: string | null; levelKey: string | null; eventId: number | null; visitPrice?: number | null; publicVisitPrice?: number | null; special: string | null; specialKey: string | null; maxDropIns?: number | null; }
interface ProgramChoices { label: string; items: ProgramChoice[]; }
/** A PCT group; shown is what the public schedule shows for it, its name or "PCT". */
interface GroupChoice { id: number; name: string; shown: string; }
interface EditPlayer { id: number; name: string; email: string | null; noCharge: boolean; guest: boolean; rateId: number; custom: string; feeWaived: boolean; paid: string | null; visitCents: number | null; payerId: number | null; }
interface EditSegment { start: number; courts: number[]; }
/** A booking opened for Edit Booking; times are minutes after midnight. */
interface Editing {
	id: number; start: number; end: number; type: string; segments: EditSegment[]; players: EditPlayer[]; ballMachine: boolean; machinePaidBy: Paid | null; machineFeeCents: number | null;
	groupId: number | null; program: ProgramChoice | null; instructor: string | null; reason: string | null; notes: string | null; say: string; title: string;
	/** "Every Wednesday, until May 12" for a series date. */
	series: string | null;
	/** Bookings in the series on this date or later, this one included; 0 when not a series. */
	seriesCount: number;
	courtDisplay: string | null;
	/** What deleting this past booking loses; null for an upcoming one. */
	loses: string[] | null;
	/** Already over: its type can't change. */
	ended: boolean;
	/** A member made or changed it and staff haven't confirmed it. */
	needsConfirm: boolean;
	cancelCounts: boolean;
	/** The same for deleting this and all that follow, each line starting with its date. */
	losesFollowing: string[] | null;
	/** "Terry Aney" when the member who made it is bringing guests. */
	bringingGuestBy: string | null;
}
interface Day {
	date: string; dateLabel: string; day: number; opens: number; closes: number; now: number;
	courts: number[]; free: string[]; hours: string; schedule: ScheduleView | null; ballMachines: number; machineFeeCents: number; machines: number[]; rates: Rate[]; players: Member[];
	programs: ProgramChoices[]; instructors: string[]; groups: GroupChoice[]; weekday: string; repeatUntil: string; repeatMax: string; booking: Editing | null; readOnly: Saved | null;
	namesOnly: boolean;
	/** A signed-in member booking: themselves, always the first player. */
	self: Member | null;
	/** A member's first allowed start, minutes after midnight. */
	earliest: number | null;
}
interface Deleted { problem: string | null; message: string | null; }
/** BookingType names, as the Type picker's values. */
type BookingType = "Reservation" | "Pct" | "Program" | "PrivateLesson" | "BirthdayParty" | "Closed";
type Paid = "" | "Cash" | "Credit" | "Charge";
/** A player on the booking; id is null for a guest typed in, added when the booking saves. payer is the member who paid for a guest; Charge always has one. */
interface Picked { id: number | null; name: string; email: string | null; guest: boolean; noCharge: boolean; rate: number; custom: string; touched: boolean; paid: Paid; payer: number | null; feeWaived: boolean; visitCents?: number | null; }
/** A row of the courts chain: from half hour a (counted from opening), courts c (indexes into Day.courts). */
interface Row { a: number; c: number[]; }
interface Segment { c: number; a: number; b: number; }
interface Plan { segs: Segment[]; also: number[]; }
interface Problem { message: string; field: string | null; }
interface CheckGuest { name: string; toAdd: boolean; feeWaived: boolean; }
interface ClosingPlayer { name: string; email: string | null; phone: string | null; booking: string; }
/** A Closed booking's cancelled and shortened bookings, and who staff tell. */
interface ClosingAffected { say: string; action: string; }
interface Closing { affected: ClosingAffected[]; players: ClosingPlayer[]; classes: boolean; }
interface Check { booked: string[]; guests: CheckGuest[]; closing: Closing | null; skipped: string[] | null; full: string | null; payments: string[] | null; }
/** A series date opens as Edit This One or Edit This and All That Follow (RTC-18). */
type SeriesScope = "one" | "following";
interface Fact { label: string; lines: string[]; }
interface Saved { lead: string; moves: string[]; facts: Fact[]; noCaller: boolean; }
interface Result { problem: Problem | null; check: Check | null; saved: Saved | null; }

const Step = 30;
/** As MemberBooking.SearchMinimum. */
const MemberSearchMinimum = 2;
const OWN_WAYS: Paid[] = [ "Cash", "Credit" ];
const PAYER_WAYS: Paid[] = [ ...OWN_WAYS, "Charge" ];
/* Terry's icons (RTC-04 Paid): the cash and credit symbols in Pages/Shared/_RtcIcons.cshtml. */
const WAY_ICONS: Record<Exclude<Paid, "">, string> = { Cash: "cash", Credit: "credit", Charge: "user" };
const BILL = "<svg viewBox=\"0 0 640 640\" aria-hidden=\"true\"><use href=\"#rtc-i-cash\" /></svg>";
const ACCOUNT = "<svg viewBox=\"0 0 640 640\" aria-hidden=\"true\"><use href=\"#rtc-i-user\" /></svg>";
const CARD = "<svg viewBox=\"0 0 640 640\" aria-hidden=\"true\"><use href=\"#rtc-i-credit\" /></svg>";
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
/** "Instructional Leagues - Evening - 3.5", as BookingSave.ProgramFull. */
const programText = ( p: ProgramChoice ): string => [ p.name, p.schedule, p.special, p.level ].filter( Boolean ).join( " - " );

/** The picker option's value: the links, so a renamed program or level still finds its option. */
const programValue = ( p: ProgramChoice ): string =>
	p.programId !== null ? `p:${ p.programId }:${ p.scheduleKey ?? "" }:${ p.levelKey ?? "" }:${ p.specialKey ?? "" }` : p.eventId !== null ? `e:${ p.eventId }` : p.name;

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
	const rescheduleDate = $<HTMLInputElement>( "[data-book-reschedule-date]" );
	const dateField = $( "[data-book-date-field]" );
	const startSel = $<HTMLSelectElement>( "[data-book-start-field]" );
	const endSel = $<HTMLSelectElement>( "[data-book-end-field]" );
	const lengths = [ ...form.querySelectorAll<HTMLInputElement>( "input[name=rtcBookLen]" ) ];
	const selectedLength = () => lengths.find( option => option.checked );
	const ball = $<HTMLInputElement>( "[data-book-ball]" );
	const guest = $<HTMLInputElement>( "[data-book-guest]" );
	const guestWrap = $( "[data-book-guest-wrap]" );
	const notes = $<HTMLInputElement>( "[data-book-notes]" );
	const typeSel = $<HTMLSelectElement>( "[data-book-type]" );
	const groupSel = $<HTMLSelectElement>( "[data-book-group]" );
	const groupHelp = $( "[data-book-group-help]" );
	const programSel = $<HTMLSelectElement>( "[data-book-program]" );
	const instructorSel = $<HTMLSelectElement>( "[data-book-instructor]" );
	const reason = $<HTMLInputElement>( "[data-book-reason]" );
	const courtDisplay = $<HTMLInputElement>( "[data-book-display]" );
	const repeatSel = $<HTMLSelectElement>( "[data-book-repeat]" );
	const until = $<HTMLInputElement>( "[data-book-until]" );
	const seriesMenu = document.querySelector<HTMLElement>( "[data-series-menu]" );
	const problemBox = $( "[data-book-problem]" );
	const checkBox = $( "[data-book-check]" );
	const closeWarn = $( "[data-book-close-warn]" );
	const chainBox = $( "[data-book-chain]" );
	const pBtn = $<HTMLButtonElement>( "#rtcBookPlayers" );
	const pText = $( "[data-book-players-text]" );
	const spots = $( "[data-book-spots]" );
	const pSearch = $<HTMLInputElement>( "[data-book-players-search]" );
	const pItems = $( "[data-book-players-items]" );
	const trash = $<HTMLButtonElement>( "[data-book-trash]" );
	const delBox = $( "[data-book-del]" );
	const submitBtn = $<HTMLButtonElement>( "[data-book-submit]" );
	const doneRoot = document.getElementById( "rtcBookDone" )!;
	const modal = bootstrap.Modal.getOrCreateInstance( root );
	const doneModal = bootstrap.Modal.getOrCreateInstance( doneRoot );
	const member = root.dataset.bookMember === "true";
	const board = document.querySelector<HTMLElement>( "[data-court-board]" );
	const noun = member ? "Reservation" : "Booking";
	const LimitTitle = "Booking Limit Reached";

	let day: Day | null = null;
	let editing: Editing | null = null;
	let scope: SeriesScope | null = null;
	let rows = 0;
	let chain: Row[] = [];
	let chainWindow = "";
	let lengthPicked = true;
	let picked: Picked[] = [];
	let machinePaid: Paid = "";
	let machinePaymentChanged = false;
	const machinePayment = $( "[data-book-machine-payment]" );
	let results: Member[] = [];
	let resultsFor = "";
	let confirmed = false;
	let saving = false;
	let dateRequest: AbortController | null = null;
	let rescheduleTrigger: HTMLButtonElement | null = null;

	startPickers( publicLook, root );
	startDateBoxes( publicDateLook, root );
	blockEnterSubmit( root );

	const d = (): Day => day!;
	const rateById = ( id: number ): Rate => d().rates.find( r => r.id === id )!;
	const toMinute = ( slot: number ): number => d().opens + slot * Step;
	const label = ( slot: number ): string => clock( toMinute( slot ) );
	const courtsText = ( v: number[] ): string => !v.length ? "Choose Courts" : v.length === 1 ? `Court ${ d().courts[ v[ 0 ] ] }` : `Courts ${ v.map( j => d().courts[ j ] ).join( ", " ) }`;
	const nowSlot = (): number => Math.floor( ( d().now - d().opens ) / Step );
	const type = (): BookingType => typeSel.value as BookingType;
	const dropIn = (): boolean => type() === "Program" && pickedProgram().visitPrice != null;
	/** Staff moves may hold several courts, so a court can join or leave partway through. */
	const groupMoves = (): boolean => !member && type() !== "Closed";
	const party = (): boolean => type() === "BirthdayParty";
	const takesPlayers = (): boolean => type() === "Reservation" || type() === "PrivateLesson" || party() || d().namesOnly;
	const visitAmount = ( p: Picked ): string => money( ( p.visitCents ?? ( p.guest ? pickedProgram().publicVisitPrice : null ) ?? pickedProgram().visitPrice! ) / 100 );

	/* ---------- courts ---------- */
	const realFree = (): boolean[][] => d().free.map( s => [ ...s ].map( ch => ch === "1" ) );
	/** Closed takes any court while the site is open, booked or not (RTC-04 "Closed over existing bookings"). */
	const freeMap = (): boolean[][] => type() === "Closed" ? d().courts.map( () => [ ...d().hours ].map( ch => ch === "1" ) ) : realFree();
	/** Whether court c holds a booking in half hours [a, b). */
	const bookedIn = ( c: number, a: number, b: number ): boolean => {
		const f = realFree();
		for ( let i = a; i < b; i++ ) if ( d().hours[ i ] === "1" && !f[ c ][ i ] ) return true;
		return false;
	};

	/** A single court if one is free the whole time (the one nearest court index near first), else the chain with the fewest court changes; null when none covers it. */
	const plan = ( f: boolean[][], s: number, len: number, near: number | null = null ): Plan | null => {
		const n = f.length;
		const singles: number[] = [];

		for ( let c = 0; c < n; c++ ) {
			let ok = true;
			for ( let i = s; i < s + len; i++ ) if ( !f[ c ][ i ] ) { ok = false; break; }
			if ( ok ) singles.push( c );
		}

		if ( near !== null ) singles.sort( ( x, y ) => Math.abs( d().courts[ x ] - d().courts[ near ] ) - Math.abs( d().courts[ y ] - d().courts[ near ] ) );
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
		const length = selectedLength()?.value;
		if ( startSel.value === "" || !length ) return null;

		const si = ( Number( startSel.value ) - d().opens ) / Step;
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

		if ( !full || !groupMoves() ) chain = chain.slice( 0, k + 1 );

		if ( full && k > 0 && !groupMoves() ) row.c = [ c ];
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

	/** Whether court c can start at half hour a and still finish the booking, moving again if it runs out. */
	const canUse = ( f: boolean[][], c: number, a: number, ei: number ): boolean => {
		const run = runFrom( f, c, a );
		const next = a + run;
		return run > 0 && ( run >= ei - a || !!plan( f, next, ei - next ) );
	};

	/** The half hours a move after row k-1 can start at: after that row starts, and no later than its court runs out. */
	const moveTimes = ( f: boolean[][], k: number, ei: number ): number[] => {
		const prev = chain[ k - 1 ];
		const until = Math.min( ei - 1, prev.a + Math.min( ...prev.c.map( c => runFrom( f, c, prev.a ) ) ) );
		return Array.from( { length: Math.max( 0, until - prev.a ) }, ( _, j ) => prev.a + 1 + j );
	};

	/** The first half hour the last row can move to another court at; null when it can't move. */
	const firstMove = ( f: boolean[][], ei: number ): number | null => {
		const k = chain.length - 1;
		const row = chain[ k ];
		if ( groupMoves() ) {
			if ( row.c.length === 0 || row.a + 1 >= ei ) return null;
			const frees = ( t: number ) => d().courts.some( ( _, c ) => !row.c.includes( c ) && runFrom( f, c, t ) >= ei - t && runFrom( f, c, t - 1 ) < ei - t + 1 );
			for ( let t = row.a + 1; t < ei; t++ ) if ( frees( t ) ) return t;
			return row.a + 1;
		}
		if ( type() === "Closed" || row.c.length !== 1 || runFrom( f, row.c[ 0 ], row.a ) < ei - row.a ) return null;

		for ( let t = row.a + 1; t < ei; t++ ) {
			if ( d().courts.some( ( _, c ) => c !== row.c[ 0 ] && canUse( f, c, t, ei ) ) ) return t;
		}
		return null;
	};

	const chainHtml = (): string => {
		const f = freeMap();
		const [ , ei ] = windowOf()!;
		const n = d().courts.length;
		const move = firstMove( f, ei );

		return chain.map( ( row, k ) => {
			const prev = chain[ k - 1 ];
			const possible = !!plan( f, row.a, ei - row.a );
			const items = Array.from( { length: n }, ( _, c ) => {
				const run = runFrom( f, c, row.a );
				const full = run >= ei - row.a;
				const ok = possible && canUse( f, c, row.a, ei ) && ( k > 0 && groupMoves() ? full : !prev?.c.includes( c ) );
				const multi = full && ( k === 0 || groupMoves() );
				const hours = k > 0 ? Math.min( run, ei - row.a ) : run;
				const note = type() === "Closed" ? ( bookedIn( c, row.a, ei ) ? "has bookings" : "free" ) : run ? hrsText( hours ) : "0 hrs free";

				return `<button type="button" class="dropdown-item${ multi ? " is-full" : "" }" role="option" aria-selected="${ row.c.includes( c ) }" data-row="${ k }" data-c="${ c }"${ ok ? "" : " disabled" }><span class="rtc-pick-dot" aria-hidden="true"></span><span class="rtc-pick-label is-inline">Court ${ d().courts[ c ] } <small>(${ note })</small></span></button>`;
			} ).join( "" );

			const none = possible ? "" : "<div class=\"rtc-pick-none\">No Reservation Possible</div><hr class=\"dropdown-divider\">";
			const canRemove = k > 0 && Array.from( { length: n }, ( _, c ) => c ).some( c => runFrom( f, c, prev.a ) >= ei - prev.a );
			const text = row.c.length ? courtsText( row.c ) : possible ? "Choose Courts" : "No Reservation Possible";
			const times = k > 0 ? moveTimes( f, k, ei ) : [];
			const at = times.length > 1
				? `<b>At</b><div class="dropdown rtc-pick rtc-chain-at"><button class="form-select rtc-pick-toggle rtc-num" type="button" data-bs-toggle="dropdown" aria-haspopup="listbox" aria-expanded="false" aria-label="Move time">${ label( row.a ) }</button><div class="dropdown-menu rtc-pick-menu" role="listbox">${ times.map( t =>
					`<button type="button" class="dropdown-item" role="option" aria-selected="${ t === row.a }" data-row="${ k }" data-at="${ t }"><span class="rtc-pick-dot" aria-hidden="true"></span><span class="rtc-pick-label is-inline">${ label( t ) }</span></button>` ).join( "" ) }</div></div><span>use</span>`
				: `<b>At ${ label( row.a ) },</b><span>use</span>`;
			const acts = [
				k === 0 && chain.some( r => r.c.length ) ? "<button type=\"button\" class=\"rtc-action rtc-chain-over\">Start Over</button>" : "",
				k === chain.length - 1 && move !== null ? `<button type="button" class="rtc-action rtc-chain-add" data-at="${ move }">Add a Move</button>` : "",
				canRemove ? `<button type="button" class="rtc-action rtc-action--danger rtc-chain-x" data-row="${ k }">Remove</button>` : ""
			].join( "" );

			return `${ k === 1 ? "<div class=\"rtc-chain-then\">Then do the following moves:</div>" : "" }<div class="rtc-chain-row${ k ? " is-then" : "" }">${ at }
				<div class="dropdown rtc-pick rtc-chain-pick"><button class="form-select rtc-pick-toggle rtc-num${ row.c.length ? "" : " is-empty" }" type="button" data-bs-toggle="dropdown" data-bs-auto-close="outside" aria-haspopup="listbox" aria-expanded="false" aria-label="Courts from ${ label( row.a ) }">${ text }</button><div class="dropdown-menu rtc-pick-menu" role="listbox"${ k && !groupMoves() ? "" : " aria-multiselectable=\"true\"" }>${ none }${ items }</div></div>
				${ acts ? `<div class="rtc-chain-acts">${ acts }</div>` : "" }</div>`;
		} ).join( "" );
	};

	const focusRow = ( k: number, which: "at" | "pick" ): void =>
		chainBox.querySelectorAll<HTMLElement>( ".rtc-chain-row" )[ k ]?.querySelector<HTMLElement>( `.rtc-chain-${ which } > button` )?.focus();

	chainBox.addEventListener( "click", e => {
		const target = e.target as Element;
		const option = target.closest<HTMLButtonElement>( ".rtc-pick-menu [data-c]" );
		const time = target.closest<HTMLButtonElement>( ".rtc-pick-menu [data-at]" );
		const remove = target.closest<HTMLElement>( ".rtc-chain-x" );
		const add = target.closest<HTMLElement>( ".rtc-chain-add" );

		if ( option && !option.disabled ) {
			const k = Number( option.dataset.row );
			const keepOpen = option.classList.contains( "is-full" );

			pickCourt( k, Number( option.dataset.c ) );
			syncForm();

			// The clicked item was replaced on re-render, so Bootstrap's outside-click check would close a menu shown now.
			if ( keepOpen ) setTimeout( () => bootstrap.Dropdown.getOrCreateInstance( chainBox.querySelectorAll( ".rtc-chain-pick > button" )[ k ] ).show() );
		}

		if ( time ) {
			const k = Number( time.dataset.row );
			const row = chain[ k ];
			const keep = groupMoves() ? row.c : row.c.slice( 0, 1 );
			const f = freeMap();
			const ei = windowOf()![ 1 ];

			row.a = Number( time.dataset.at );
			row.c = [];
			chain = chain.slice( 0, k + 1 );
			keep.filter( c => groupMoves() ? runFrom( f, c, row.a ) >= ei - row.a : canUse( f, c, row.a, ei ) ).forEach( c => pickCourt( k, c ) );
			syncForm();
			focusRow( k, "at" );
		}

		if ( add ) {
			chain.push( { a: Number( add.dataset.at ), c: groupMoves() ? [ ...chain[ chain.length - 1 ].c ] : [] } );
			syncForm();
			focusRow( chain.length - 1, "pick" );
		}

		if ( target.closest( ".rtc-chain-over" ) ) {
			chain = [ { a: windowOf()![ 0 ], c: [] } ];
			syncForm();
			focusRow( 0, "pick" );
		}

		if ( remove ) {
			const k = Number( remove.dataset.row );
			const [ , ei ] = windowOf()!;
			const prev = chain[ k - 1 ];
			const f = freeMap();

			chain = chain.slice( 0, k );
			if ( !prev.c.every( c => runFrom( f, c, prev.a ) >= ei - prev.a ) ) prev.c = [];
			syncForm();
		}
	} );

	root.addEventListener( "shown.bs.modal", () => {
		placeCourts( root );
		if ( d().namesOnly ) pBtn.focus();
		else if ( editing?.series && scope === "following" ) courtDisplay.focus();
		else document.getElementById( member ? "rtcBookStart" : "rtcBookType" )?.focus();
	} );

	const renderAvail = (): void => {
		const w = windowOf();
		const f = realFree();
		const closing = type() === "Closed";

		closeWarn.hidden = !closing || !w || !chain[ 0 ]?.c.some( c => bookedIn( c, w[ 0 ], w[ 1 ] ) );
		let fromMinute: number, untilMinute: number;

		if ( !w ) {
			$( "[data-book-suggest]" ).innerHTML = "<div class=\"rtc-suggest is-blank\"><span>Choose a start time to see a suggestion and the courts.</span></div>";
			fromMinute = Math.max( d().schedule?.opens ?? 0, toMinute( nowSlot() - 2 ) );
			untilMinute = fromMinute + 6 * 60;
		}
		else {
			const [ si, ei ] = w;
			const open = chain.findIndex( r => r.c.length === 0 );
			const from = open > 0 ? chain[ open ].a : si;
			const kept: Segment[] = open > 0 ? chain.slice( 0, open ).map( ( r, j ) => ( { c: r.c[ 0 ], a: r.a, b: chain[ j + 1 ].a } ) ) : [];
			const leaving = open > 0 ? chain[ open - 1 ].c : [];
			const rest = plan( f.map( ( col, c ) => leaving.includes( c ) ? col.map( ( v, i ) => v && i < from ) : col ), from, ei - from, leaving[ 0 ] ?? null );
			const segs = rest ? [ ...kept, ...rest.segs ] : [];
			const say = segs.length > 1
				? segs.map( g => `Court ${ d().courts[ g.c ] } ${ label( g.a ) }-${ label( g.b ) }` ).join( " → " )
				: rest ? `Court ${ d().courts[ segs[ 0 ].c ] }${ rest.also.length ? ` (or ${ rest.also.map( c => d().courts[ c ] ).join( ", " ) })` : "" }, the whole time` : "";

			$( "[data-book-suggest]" ).innerHTML = closing || ( open < 0 && chain.length > 0 ) ? "" : !rest
				? `<div class="rtc-suggest is-none"><span><b>No reservation possible</b> ${ label( from ) }-${ label( ei ) }. Try another ${ open > 0 ? "move time, or Start Over" : "start time or length" }.</span></div>`
				: `<div class="rtc-suggest"><span><b>Suggested:</b> ${ say }</span><button type="button" class="btn btn-outline-primary" data-apply="${ esc( JSON.stringify( segs ) ) }">Use This</button></div>`;
			fromMinute = toMinute( si ) - 60;
			untilMinute = toMinute( ei ) + 60;
		}

		const picks = !!w && !d().namesOnly && !( editing?.series && scope === "following" );
		renderSchedulePreview( $( "[data-book-grid]" ), d().schedule, fromMinute, untilMinute, pendingChips( w ), picks ? slicePick : undefined );
	};

	/** The chain row a click in the slice fills: the first without a court, else the first row while it's the only one; null when every row is set. */
	const sliceRow = (): number | null => {
		const open = chain.findIndex( r => r.c.length === 0 );
		return open >= 0 ? open : chain.length === 1 ? 0 : null;
	};

	/** With several courts per move, the row whose time holds `at`; else {@link sliceRow}. */
	const sliceRowAt = ( at: number | null ): number | null => {
		const k = groupMoves() && at !== null ? chain.findIndex( ( r, j ) => toMinute( r.a ) <= at && at < toMinute( rowEnd( j ) ) ) : -1;
		return k >= 0 ? k : sliceRow();
	};

	/** The courts list's rules for row k, plus: a second court in the first row must be free the whole time. */
	const ghostFor = ( court: number, k: number | null ): PickGhost | null => {
		const w = windowOf();
		const c = d().courts.indexOf( court );
		if ( !w || k === null || c < 0 ) return null;

		const f = freeMap();
		const ei = w[ 1 ];
		const row = chain[ k ];
		const run = runFrom( f, c, row.a );
		if ( !plan( f, row.a, ei - row.a ) || !canUse( f, c, row.a, ei ) || !groupMoves() && chain[ k - 1 ]?.c.includes( c ) || row.c.includes( c ) ) return null;
		if ( ( row.c.length || groupMoves() && k > 0 ) && run < ei - row.a ) return null;

		const end = Math.min( ei, row.a + run );
		return { start: toMinute( row.a ), end: toMinute( end ), text: `Court ${ court }, ${ label( row.a ) }-${ label( end ) }` };
	};
	const sliceGhost = ( court: number, at: number | null ): PickGhost | null => ghostFor( court, sliceRowAt( at ) );

	const slicePick: CourtPick = {
		canPick: ( court, at ) => at === null && groupMoves() ? chain.some( ( _, k ) => ghostFor( court, k ) !== null ) : sliceGhost( court, at ) !== null,
		ghost: sliceGhost,
		onPick: ( court, at, chip ) => {
			const c = d().courts.indexOf( court );

			if ( chip ) {
				const k = at === null ? -1 : chain.findIndex( ( r, j ) => r.c.includes( c ) && toMinute( r.a ) <= at && at < toMinute( rowEnd( j ) ) );
				if ( k < 0 ) return;

				chain[ k ].c = chain[ k ].c.filter( x => x !== c );
				if ( !groupMoves() ) chain = chain.slice( 0, k + 1 );
			}
			else {
				const k = sliceRowAt( at );
				if ( k === null || !ghostFor( court, k ) ) return;

				pickCourt( k, c );
			}

			syncForm();
		}
	};

	/** The booking being made, a chip on each picked court. */
	const pendingChips = ( w: [ number, number ] | null ): PendingChip[] => {
		if ( !w ) return [];

		const title = typeSel.selectedOptions[ 0 ]?.textContent?.trim() ?? "";
		const spans = chain.flatMap( ( row, k ) => row.c.map( c => ( { c, a: row.a, e: chain[ k + 1 ]?.a ?? w[ 1 ] } ) ) )
			.sort( ( x, y ) => x.c - y.c || x.a - y.a )
			.reduce<{ c: number; a: number; e: number }[]>( ( joined, span ) => {
				const last = joined.at( -1 );
				if ( last?.c === span.c && last.e === span.a ) last.e = span.e;
				else joined.push( { ...span } );
				return joined;
			}, [] );
		return spans.map( s => ( { court: d().courts[ s.c ], start: toMinute( s.a ), end: toMinute( s.e ), kind: kindOf( type() ), title, times: `${ label( s.a ) }-${ label( s.e ) }`, group: "booking" } ) );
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

		const fee = d().booking?.machineFeeCents ?? d().machineFeeCents;
		machinePayment.hidden = member || type() !== "Reservation" || !ball.checked || fee <= 0 || !picked.length || picked.some( p => !p.guest );
		if ( !machinePayment.hidden ) {
			machinePayment.innerHTML = paidHtml( { name: "ball machine", paid: machinePaid }, "machine" ) + '<small class="ms-1">' + money( fee / 100 ) + '</small>';
			makePaid( machinePayment );
		}
		$( "[data-book-machine-switch]" ).hidden = free === 0 && !member;
		$( "[data-book-no-machines]" ).hidden = free > 0 || member;
		if ( member ) $( "[data-book-ball-label]" ).textContent = free === 0 ? "I Want to Use a Ball Machine (None Available)" : "I Want to Use a Ball Machine";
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
	const payerName = ( p: { payer?: number | null } ): string | null => p.payer ? picked.find( m => m.id === p.payer )?.name ?? null : null;
	/** "paid Cash", "paid Cash by Pat Quinlan", "charged to Pat Quinlan" or "not paid". */
	const paidSay = ( p: { paid: Paid; payer?: number | null } ): string => {
		const payer = payerName( p );
		return !p.paid ? "not paid" : p.paid === "Charge" ? `charged to ${ payer }` : `paid ${ p.paid }${ payer ? ` by ${ payer }` : "" }`;
	};
	/** A guest whose paying member was taken off: a Charge is owed again, Cash and Credit stay collected. */
	const settlePayers = (): void => picked.forEach( p => {
		if ( !p.payer || picked.some( m => m.id === p.payer ) ) return;
		p.payer = null;
		if ( p.paid === "Charge" ) p.paid = "";
	} );
	const rateLine = ( p: Picked ): string => {
		const fee = !p.guest || party() ? "" : p.feeWaived ? ", Guest Fee waived" : ", with Guest Fee";
		const paid = p.paid ? `, ${ esc( paidSay( p ) ) }` : rateById( p.rate )?.kind === "nocharge" && type() === "Reservation" ? "" : ", not paid";
		if ( type() === "PrivateLesson" ) return `<b>${ esc( p.name ) }</b>: Private Lesson${ paid }`;
		if ( dropIn() ) return `<b>${ esc( p.name ) }</b>: ${ visitAmount( p ) } per visit${ paid }`;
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
			if ( type() === "PrivateLesson" ) return `${ p.name } (${ p.guest ? "G, " : "" }Private Lesson)`;
			if ( dropIn() ) return `${ p.name } (${ p.guest ? "G, " : "" }${ visitAmount( p ) })`;
			const parts = [ p.guest ? "G" : "", rateById( p.rate ).initials + customText( p, " " ) + ( p.guest && !p.feeWaived && !party() ? " w/GF" : "" ) ].filter( Boolean );
			return `${ p.name } (${ parts.join( ", " ) })`;
		};

		pText.textContent = ( takesPlayers() ? picked.map( tag ).join( ", " ) : "" ) || ( party() ? "Choose Hosts" : "Choose Players" );
		pBtn.classList.toggle( "is-empty", !picked.length );

		const cap = takesPlayers() && dropIn() ? pickedProgram().maxDropIns ?? null : null;
		spots.hidden = cap == null;
		spots.textContent = cap == null ? "" : `${ picked.length } of ${ cap } spots filled`;
		spots.classList.toggle( "is-over", cap != null && picked.length > cap );
	};

	const startMinute = (): number => startSel.value === "" ? d().now : Number( startSel.value );

	/** No Charge for an N/C member on a reservation; otherwise the first Court Time or Prime-Time rate whose window covers the start; else Court Time. */
	const rateAt = ( p: { guest: boolean; noCharge: boolean } ): number => {
		const rates = d().rates;
		const custom = party() ? rates.find( r => r.kind === "custom" ) : undefined;
		if ( custom ) return custom.id;
		const minute = startMinute();
		const nc = !p.guest && p.noCharge && type() === "Reservation" ? rates.find( r => r.kind === "nocharge" ) : undefined;
		const hit = rates.find( r => ( r.kind === "standard" || r.kind === "prime" ) && r.windows.some( w => ( w.days & d().day ) !== 0 && w.from <= minute && minute < w.until ) );

		return ( nc ?? hit ?? rates.find( r => r.kind === "standard" ) ?? rates[ 0 ] ).id;
	};

	const newPlayer = ( m: Omit<Picked, "rate" | "custom" | "touched" | "paid" | "payer" | "feeWaived"> ): Picked =>
		( { ...m, rate: dropIn() ? 0 : rateAt( m ), custom: "", touched: false, paid: "", payer: null, feeWaived: false } );

	/** @param locked the member booking, who stays on their own reservation. */
	const memberOption = ( m: Member, on: boolean, locked = false ): string => {
		const note = m.guest ? "Guest" : locked ? "You" : member ? "" : m.email || "No email";
		return `<button type="button" class="dropdown-item" role="option" aria-selected="${ on }" data-id="${ m.id }"${ locked ? " disabled" : "" }><span class="rtc-pick-dot" aria-hidden="true"></span><span class="rtc-pick-label rtc-pick-member">${ esc( m.name ) }<small>${ esc( note ) }</small></span>${ m.guest ? G_CHIP : m.noCharge && type() === "Reservation" ? NC_CHIP : "" }</button>`;
	};

	const rateOptions = ( selected: number ): string => {
		const option = ( r: Rate ): string => `<option value="${ r.id }" data-note="${ esc( r.note ) }"${ r.available ? "" : " disabled" }${ r.id === selected ? " selected" : "" }>${ esc( r.name ) } (${ esc( r.initials ) })</option>`;
		const rates = d().rates.filter( r => r.kind !== "promotion" && ( r.kind !== "nocharge" || type() === "Reservation" || r.id === selected ) );
		const promotions = d().rates.filter( r => r.kind === "promotion" );

		return `${ promotions.length ? `<optgroup label="Promotions">${ promotions.map( option ).join( "" ) }</optgroup>` : "" }<optgroup label="Rates">${ rates.map( option ).join( "" ) }</optgroup>`;
	};

	/* Paid: the bill for Cash, the card for Credit, a person for a member's Charge, a faded bill until paid; tapping the chosen one clears it. For a guest outside a drop-in class, each member on the booking opens to Cash, Credit and Charge. A guest on a court rate also gets Waive Fee, which toggles. */
	const paidHtml = ( p: Pick<Picked, "name" | "paid"> & { payer?: number | null; guest?: boolean; feeWaived?: boolean }, k: number | "machine", waivable = false ): string => {
		const waived = waivable && p.feeWaived ? " Guest fee waived." : "";
		const waive = waivable ? `<hr class="dropdown-divider"><button type="button" class="dropdown-item" role="option" aria-selected="${ !!p.feeWaived }" data-waive="${ k }"><span class="rtc-pick-dot" aria-hidden="true"></span><span class="rtc-pick-label">Waive Fee</span></button>` : "";
		const say = paidSay( p );
		const way = ( v: Paid, payer: number | null ): string => `<button type="button" class="dropdown-item" role="option" aria-selected="${ p.paid === v && ( p.payer ?? null ) === payer }" data-paid="${ v }"${ payer ? ` data-payer="${ payer }"` : "" } data-k="${ k }"><span class="rtc-pick-dot" aria-hidden="true"></span><svg class="rtc-pay-${ v.toLowerCase() }" aria-hidden="true"><use href="#rtc-i-${ WAY_ICONS[ v as Exclude<Paid, ""> ] }" /></svg><span class="rtc-pick-label">${ v }</span></button>`;
		const members = p.guest && !dropIn() ? picked.filter( m => m.id !== null && !m.guest ) : [];
		const payers = members.map( m => {
			const on = p.payer === m.id;
			return `<button type="button" class="dropdown-item rtc-payer" role="option" aria-selected="${ on }" aria-haspopup="true" aria-expanded="false" data-payer-ways><span class="rtc-pick-dot" aria-hidden="true"></span><span class="rtc-pick-label">${ esc( m.name ) }</span></button><div class="rtc-payer-ways" role="group" aria-label="${ esc( m.name ) } paid" popover="manual">${ PAYER_WAYS.map( v => way( v, m.id ) ).join( "" ) }</div>`;
		} ).join( "" );
		return `<div class="dropdown rtc-paid"><button type="button" class="rtc-icon-btn rtc-paid-btn ${ p.paid ? "is-paid" : "is-unpaid" }${ waived ? " is-waived" : "" }" data-paid-btn="${ k }" data-bs-toggle="dropdown" aria-haspopup="listbox" aria-expanded="false" aria-label="Paid, ${ esc( p.name ) }: ${ esc( say ) }${ waived ? ", guest fee waived" : "" }" title="${ p.paid ? `${ esc( say[ 0 ].toUpperCase() + say.slice( 1 ) ) }.` : p.guest === undefined ? "Not paid." : p.guest ? "Not paid. Collect before court time." : "Not paid. Account will be charged." }${ waived }">${ p.paid === "Credit" ? CARD : p.paid === "Charge" ? ACCOUNT : BILL }</button>
		<div class="dropdown-menu dropdown-menu-end rtc-pick-menu rtc-paid-menu" role="listbox" aria-label="How ${ esc( p.name ) } paid">${ OWN_WAYS.map( v => way( v, null ) ).join( "" ) }${ payers ? `<hr class="dropdown-divider">${ payers }` : "" }${ waive }</div></div>`;
	};
	/** A guest on a court rate owes the guest fee, so staff may waive it. */
	const waivable = ( p: Picked ): boolean => p.guest && type() !== "PrivateLesson" && !party() && !dropIn();
	const makePaid = ( scope: ParentNode ): void => scope.querySelectorAll( "[data-paid-btn]" ).forEach( b => bootstrap.Dropdown.getOrCreateInstance( b, { popperConfig: pickerPopper( true ) } ) );
	const customBox = ( p: Picked, k: number ): string => `<input class="form-control form-control-sm rtc-num rtc-custom" type="text" inputmode="decimal" maxlength="9" autocomplete="off" placeholder="$ per hour" aria-label="Custom hourly price for ${ esc( p.name ) }" data-k="${ k }" value="${ esc( p.custom ) }"${ rateById( p.rate ).kind === "custom" ? "" : " hidden" }>`;

	/** "No Charge", "CT: $24/hr": what a member's player will owe. */
	const due = ( p: Picked ): string => {
		const r = rateById( p.rate );
		return !r ? "" : r.kind === "nocharge" ? "No Charge" : r.cents ? `${ r.initials }: ${ money( r.cents / 100 ) }/hr` : r.name;
	};

	/** A picked player anchored at the top, with their rate picker and Paid beside them; a member sees what each owes instead. */
	const anchoredOption = ( p: Picked, k: number ): string => {
		if ( member && p.id !== null ) {
			const option = memberOption( { id: p.id, name: p.name, email: null, guest: p.guest, noCharge: p.noCharge }, true, p.id === d().self?.id );
			return `<div class="rtc-pick-row">${ option }<div class="rtc-pick-rate rtc-due">${ esc( due( p ) ) }</div></div>`;
		}
		const option = p.id !== null
			? memberOption( { id: p.id, name: p.name, email: p.email, guest: p.guest, noCharge: p.noCharge }, true )
			: `<button type="button" class="dropdown-item" role="option" aria-selected="true" data-gi="${ k }"><span class="rtc-pick-dot" aria-hidden="true"></span><span class="rtc-pick-label">${ esc( p.name ) }<small>New guest, added when the booking saves</small></span>${ G_CHIP }</button>`;
		if ( type() === "PrivateLesson" ) {
			return `<div class="rtc-pick-row">${ option }<div class="rtc-pick-rate"><select class="form-select form-select-sm" disabled aria-label="Rate for ${ esc( p.name ) }"><option>Private Lesson</option></select>${ paidHtml( p, k ) }</div></div>`;
		}
		if ( dropIn() ) {
			return `<div class="rtc-pick-row">${ option }<div class="rtc-pick-rate">${ visitAmount( p ) } per visit ${ paidHtml( p, k ) }</div></div>`;
		}
		if ( party() ) {
			return `<div class="rtc-pick-row">${ option }<div class="rtc-pick-rate">${ customBox( p, k ) }<select class="form-select form-select-sm" disabled aria-label="Rate for ${ esc( p.name ) }"><option>Custom</option></select>${ paidHtml( p, k ) }</div></div>`;
		}

		return `<div class="rtc-pick-row">${ option }<div class="rtc-pick-rate">${ customBox( p, k ) }<label class="visually-hidden" for="rtcBookRate${ k }">Rate for ${ esc( p.name ) }</label><select id="rtcBookRate${ k }" data-k="${ k }" data-picker data-picker-columns>${ rateOptions( p.rate ) }</select>${ paidHtml( p, k, waivable( p ) ) }</div></div>`;
	};

	const words = (): string[] => pSearch.value.trim().toLowerCase().split( /\s+/ ).filter( Boolean );
	const matches = ( text: string ): boolean => words().every( w => text.toLowerCase().includes( w ) );

	const enterTarget = (): HTMLElement | null => pSearch.value.trim()
		? pItems.querySelector<HTMLElement>( ":scope > [data-id][aria-selected=false]" ) ?? pItems.querySelector<HTMLElement>( "[data-new-guest]:not(:disabled)" )
		: null;

	const markOn = ( option: HTMLElement | null, action: string ): void => {
		pItems.querySelectorAll( ".rtc-enter-pick" ).forEach( o => o.classList.remove( "rtc-enter-pick" ) );
		option?.classList.add( "rtc-enter-pick" );
		option?.setAttribute( "data-enter", action );
	};
	const markEnter = (): void => markOn( enterTarget(), "Add" );
	const firstRow = (): HTMLElement | null => pItems.querySelector<HTMLElement>( ":scope > [role=option], :scope > .rtc-pick-row > [role=option]" );

	const renderPlayerMenu = (): void => {
		const focused = pItems.contains( document.activeElement ) ? ( document.activeElement as Element ).closest( "[role=option][data-id]" )?.getAttribute( "data-id" ) ?? "" : null;
		const query = pSearch.value.trim();
		const typedName = titleCase( query );
		const twoNames = words().length >= 2;
		const ids = new Set( picked.filter( p => p.id !== null ).map( p => p.id ) );
		const found = results.filter( m => !ids.has( m.id ) && matches( `${ m.name } ${ m.email ?? "" }` ) );
		const top = picked.map( ( p, k ) => ( { p, k } ) ).filter( ( { p } ) => matches( p.name ) ).map( ( { p, k } ) => anchoredOption( p, k ) ).join( "" );
		const answered = resultsFor === query;

		// Someone already has this exact name, so a guest of the same name is offered after them, never instead of them.
		const same = ( name: string ): boolean => name.toLowerCase() === typedName.toLowerCase();
		const exact = twoNames && ( results.some( m => same( m.name ) ) || picked.some( p => p.id !== null && same( p.name ) ) );
		const tooShort = member && query.replace( /\s/g, "" ).length < MemberSearchMinimum;
		const guest = !member && words().length && answered && ( exact || !results.some( m => matches( `${ m.name } ${ m.email ?? "" }` ) ) ) && !picked.some( p => p.id === null && same( p.name ) )
			? `<button type="button" class="dropdown-item" role="option" aria-selected="false" data-new-guest${ twoNames ? "" : " disabled" }><span class="rtc-pick-dot" aria-hidden="true"></span><span class="rtc-pick-label">${ exact ? "Create" : "Use" } '${ esc( typedName ) }' as a ${ exact ? "new " : "" }guest${ twoNames ? "" : "<small>Type a first and a last name</small>" }</span>${ G_CHIP }</button>`
			: "";
		const people = found.map( m => memberOption( m, false ) ).join( "" );
		const rest = exact ? people + ( people ? "<hr class=\"dropdown-divider\">" : "" ) + guest : guest + people;
		const waiting = words().length && !answered && !rest ? "<div class=\"rtc-pick-foot border-0 mt-0\">Searching…</div>" : "";

		const empty = tooShort ? "" : waiting || "<div class=\"rtc-pick-foot border-0 mt-0\">No matches.</div>";
		const foot = member ? "Members of this site only. Type 2 or more letters of a name to find someone." : "Busiest reservers first, up to 100, guests (G) included. Type to search everyone.";
		pItems.innerHTML = ( top + ( top && rest ? "<hr class=\"dropdown-divider\">" : "" ) + rest || empty ) + `<div class="rtc-pick-foot">${ foot }</div>`;
		pItems.querySelectorAll<HTMLSelectElement>( "select[data-picker]" ).forEach( s => makePicker( s, publicLook ) );
		makePaid( pItems );
		syncPickers();
		markEnter();
		if ( focused !== null ) ( pItems.querySelector<HTMLElement>( `[role=option][data-id="${ focused }"]` ) ?? pSearch ).focus();
	};

	let searchTimer = 0;
	let searchSeq = 0;

	const search = (): void => {
		const query = pSearch.value.trim();
		const seq = ++searchSeq;

		clearTimeout( searchTimer );

		if ( !query || member && query.replace( /\s/g, "" ).length < MemberSearchMinimum ) {
			results = d().players;
			resultsFor = query;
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

	machinePayment.addEventListener( "click", e => {
		const choice = ( e.target as Element ).closest<HTMLElement>( "[data-paid]" );
		if ( !choice ) return;
		const value = choice.dataset.paid as Exclude<Paid, "">;
		machinePaid = machinePaid === value ? "" : value;
		machinePaymentChanged = true;
		bootstrap.Dropdown.getOrCreateInstance( machinePayment.querySelector( "[data-paid-btn]" )! ).hide();
		renderBall();
		machinePayment.querySelector<HTMLElement>( "[data-paid-btn]" )?.focus();
	} );

	const afterPick = (): void => {
		settlePayers();
		pSearch.value = "";
		search();
		renderPlayerText();
		renderPlayerMenu();
		syncForm();
		pSearch.focus();
	};

	pBtn.addEventListener( "show.bs.dropdown", () => { pTip.hide(); pTip.disable(); pSearch.value = ""; search(); renderPlayerMenu(); } );
	pBtn.addEventListener( "shown.bs.dropdown", () => pSearch.focus() );
	// Bootstrap reads arrows and Escape in the capture phase at the document, before the toggle, filter or rows hear them.
	window.addEventListener( "keydown", e => {
		const target = e.target as Element;
		if ( target === pBtn ) {
			const typed = e.key.length === 1 && e.key !== " " && !e.altKey && !e.ctrlKey && !e.metaKey;
			if ( !typed && e.key !== "ArrowDown" ) return;
			e.preventDefault();
			e.stopPropagation();
			if ( pBtn.getAttribute( "aria-expanded" ) !== "true" ) bootstrap.Dropdown.getOrCreateInstance( pBtn ).show();
			pSearch.focus();
			if ( typed ) {
				pSearch.value += e.key;
				pSearch.dispatchEvent( new Event( "input" ) );
			}
			return;
		}

		const fromRow = pItems.contains( target ) && target.matches( "[role=option]" );
		const escape = e.key === "Escape" && ( fromRow || target === pSearch && !!pSearch.value );
		const up = e.key === "ArrowUp" && fromRow && target === firstRow();
		if ( !escape && !up ) return;

		e.preventDefault();
		e.stopPropagation();
		if ( escape && pSearch.value ) {
			pSearch.value = "";
			pSearch.dispatchEvent( new Event( "input" ) );
		}
		pSearch.focus();
	}, true );
	pBtn.addEventListener( "hidden.bs.dropdown", () => pTip.enable() );
	root.addEventListener( "hide.bs.modal", e => {
		if ( !checkBox.hidden ) e.preventDefault();
		else pTip.hide();
	} );
	form.querySelector( ".modal-header [data-bs-dismiss]" )!.addEventListener( "click", () => {
		if ( checkBox.hidden ) return;
		setConfirm( false );
		modal.hide();
	} );
	pSearch.addEventListener( "input", () => { search(); renderPlayerMenu(); } );
	pSearch.addEventListener( "focus", markEnter );
	pItems.addEventListener( "focusin", e => {
		const target = e.target as Element;
		if ( target.closest( ".rtc-pick-rate" ) ) return;
		const option = target.closest<HTMLButtonElement>( "[role=option]" );
		if ( option && !option.disabled ) markOn( option, option.getAttribute( "aria-selected" ) === "true" ? "Remove" : "Add" );
	} );
	pSearch.addEventListener( "keydown", e => {
		if ( e.key === "ArrowDown" ) {
			e.preventDefault();
			firstRow()?.focus();
		}
		else if ( e.key === "Enter" ) {
			e.preventDefault();
			if ( !pSearch.value.trim() ) {
				bootstrap.Dropdown.getOrCreateInstance( pBtn ).hide();
				pBtn.focus();
			}
			else enterTarget()?.click();
		}
	} );

	pItems.addEventListener( "click", e => {
		const target = e.target as Element;
		if ( target.closest( ".rtc-pick-rate" ) ) return;

		const option = target.closest<HTMLButtonElement>( "[role=option]" );
		if ( !option || option.disabled ) return;

		if ( option.dataset.newGuest !== undefined ) {
			const name = titleCase( pSearch.value );
			if ( name.includes( " " ) ) picked.push( newPlayer( { id: null, name, email: null, guest: true, noCharge: false } ) );
		}
		else if ( option.dataset.gi !== undefined ) {
			picked.splice( Number( option.dataset.gi ), 1 );
		}
		else {
			const id = Number( option.dataset.id );
			const k = picked.findIndex( p => p.id === id );
			const m = results.find( r => r.id === id ) ?? picked[ k ];

			if ( k >= 0 ) picked.splice( k, 1 );
			else if ( m ) picked.push( newPlayer( { id, name: m.name, email: m.email, guest: m.guest, noCharge: m.noCharge } ) );
		}

		afterPick();
	} );

	pItems.addEventListener( "click", e => {
		const option = ( e.target as Element ).closest<HTMLElement>( "[data-paid], [data-waive]" );
		if ( !option ) return;

		const k = Number( option.dataset.k ?? option.dataset.waive );
		const p = picked[ k ];
		const holder = option.closest<HTMLElement>( ".rtc-paid" )!;

		if ( option.dataset.waive !== undefined ) p.feeWaived = !p.feeWaived;
		else {
			const value = option.dataset.paid as Exclude<Paid, "">;
			const payer = option.dataset.payer ? Number( option.dataset.payer ) : null;
			const clear = p.paid === value && p.payer === payer;
			p.paid = clear ? "" : value;
			p.payer = clear ? null : payer;
		}
		bootstrap.Dropdown.getOrCreateInstance( holder.querySelector( "[data-paid-btn]" )! ).hide();

		const fresh = document.createElement( "div" );
		fresh.innerHTML = paidHtml( p, k, waivable( p ) );
		holder.replaceWith( fresh.firstElementChild! );

		const placed = pItems.querySelector<HTMLElement>( `[data-paid-btn="${ k }"]` )!;
		makePaid( placed.parentElement! );
		placed.focus();
		renderPlayerText();
	} );

	pItems.addEventListener( "change", e => {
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
		if ( !takesPlayers() || dropIn() ) return;
		let changed = false;

		picked.forEach( p => {
			if ( p.touched && !party() && ( type() === "Reservation" || rateById( p.rate )?.kind !== "nocharge" ) ) return;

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

	/** While a confirm is showing, only its own buttons work. */
	const lockForm = ( locked: boolean ): void => {
		for ( const section of form.querySelectorAll<HTMLElement>( "[data-book-fields], .modal-footer, [data-book-trash], .modal-header [data-bs-dismiss]" ) ) {
			section.inert = locked;
			section.classList.toggle( "rtc-confirm-locked", locked );
		}
	};
	/** Shows or hides a confirm floating over the locked form, scrolled into view. */
	const setLayer = ( layer: HTMLElement, visible: boolean ): void => {
		layer.hidden = !visible;
		lockForm( visible );
		if ( !visible ) return;

		const box = layer.querySelector<HTMLElement>( ".rtc-check" )!;
		box.scrollIntoView( { block: box.offsetHeight > window.innerHeight ? "start" : "center" } );
	};
	const setConfirm = ( visible: boolean ): void => setLayer( checkBox, visible );
	const setDelete = ( visible: boolean ): void => setLayer( delBox, visible );
	// The first shown [data-ctrl-enter] outside a locked section wins, so a confirm's button beats the footer's Save Booking.
	document.addEventListener( "keydown", event => {
		if ( event.key !== "Enter" || !( event.ctrlKey || event.metaKey ) ) return;

		const button = [ ...document.querySelectorAll<HTMLButtonElement>( ".modal.show [data-ctrl-enter]" ) ].find( b => b.offsetParent !== null && !b.disabled && !b.closest( "[inert]" ) );
		if ( !button ) return;

		event.preventDefault();
		button.click();
	} );

	root.addEventListener( "keydown", event => {
		const confirm = !checkBox.hidden ? "[data-book-check-no]" : !delBox.hidden ? "[data-book-del-no]" : null;

		if ( event.key === "Escape" && confirm ) {
			event.preventDefault();
			event.stopImmediatePropagation();
			$( confirm ).click();
		}
	}, true );

	const hideMessages = (): void => {
		problemBox.hidden = true;
		setConfirm( false );
		setDelete( false );
		confirmed = false;
	};

	/** Repeat is for a new PCT, Class / Program or Private Lesson; a series can't be changed into another once saved (RTC-18). */
	const repeats = (): boolean => !editing && !$( "[data-book-repeat-wrap]" ).hidden && repeatSel.value !== "";
	const monthly = (): boolean => repeatSel.value === "monthly";

	/** "yyyy-MM-dd" of the loaded day's weekday in each month from its own, through Until. */
	const monthDates = (): string[] => {
		const [ y, m, dd ] = d().date.split( "-" ).map( Number );
		const weekday = new Date( Date.UTC( y, m - 1, dd ) ).getUTCDay();
		const dates: string[] = [];
		for ( let k = 0; ; k++ ) {
			const first = new Date( Date.UTC( y, m - 1 + k, 1 ) );
			first.setUTCDate( 1 + ( weekday - first.getUTCDay() + 7 ) % 7 );
			const iso = first.toISOString().slice( 0, 10 );
			if ( !until.value || iso > until.value ) return dates;
			dates.push( iso );
		}
	};

	const weeks = (): number => {
		if ( monthly() ) return monthDates().length;
		const day = ( iso: string ): number => { const [ y, m, dd ] = iso.split( "-" ).map( Number ); return Date.UTC( y, m - 1, dd ) / 86400000; };
		return until.value && until.value > d().date ? Math.floor( ( day( until.value ) - day( d().date ) ) / 7 ) + 1 : 0;
	};

	/** Edit This and All That Follow changes only Court Display and Desk Notes. */
	const following = (): boolean => !!editing?.series && scope === "following";

	const syncRepeat = (): void => {
		if ( editing ) $( "[data-book-repeat-wrap]" ).hidden = true;

		const on = repeats();
		const count = on ? weeks() : 0;

		$( "[data-book-until-wrap]" ).hidden = !on;
		$( "[data-book-until-count]" ).textContent = count > 1 ? `Creates ${ count } ${ monthly() ? "monthly" : "weekly" } bookings. Each one can be changed or deleted on its own later.` : "";
	};

	/** The chain is rebuilt when the window changes, or when Closed is picked or left, since Closed offers every court. */
	const chainKey = ( w: [ number, number ] ): string => `${ w.join( "-" ) }${ type() === "Closed" ? "-closed" : "" }`;

	function syncForm(): void {
		const has = startSel.value !== "";
		const length = selectedLength()?.value;

		$( "[data-book-end-wrap]" ).hidden = length !== "other";
		endSel.disabled = !has || length !== "other";
		form.querySelectorAll<HTMLElement>( "[data-book-for]" ).forEach( el => el.hidden = !el.dataset.bookFor!.split( " " ).includes( type() ) );
		$( "[data-book-player-field]" ).hidden = !takesPlayers();
		// Staff see the switch only on a member's reservation that has it on, and can only turn it off.
		guestWrap.hidden = type() !== "Reservation" || !member && !editing?.bringingGuestBy;
		if ( !member && editing?.bringingGuestBy ) $( "[data-book-guest-label]" ).textContent = `${ editing.bringingGuestBy } Is Bringing Guest(s)`;
		$( "#rtcBookPlayersLabel" ).textContent = dropIn() ? "Who Showed Up" : party() ? "Hosts" : "Players";
		renderPlayerText();
		if ( d().namesOnly ) { hideMessages(); return; }
		typeSel.disabled = groupSel.disabled = programSel.disabled = instructorSel.disabled = !!editing?.ended;
		syncRepeat();

		if ( has ) {
			const si = ( Number( startSel.value ) - d().opens ) / Step;
			const original = d().booking;
			const duration = original ? original.end - original.start : 2 * Step;
			const want = endSel.value === "" ? toMinute( si ) + duration : Number( endSel.value );

			endSel.innerHTML = options( si + 1, rows );
			endSel.value = String( Math.min( Math.max( want, toMinute( si + 1 ) ), toMinute( rows ) ) );
		}
		else endSel.innerHTML = '<option value="">Choose End</option>';

		const w = windowOf();

		if ( w ) {
			const key = chainKey( w );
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
		if ( lengths.includes( e.target as HTMLInputElement ) || e.target === endSel ) lengthPicked = true;
		if ( e.target === typeSel && !editing && !lengthPicked ) lengths.forEach( option => option.checked = option.value === typeLength() );
		if ( e.target === typeSel || e.target === programSel ) {
			if ( picked.some( p => ( p.rate === 0 ) !== dropIn() ) ) picked = [];
		}
		if ( !( e.target as Element ).closest( "[data-book-players], [data-book-date-field], [data-book-notes], [data-book-display], [data-book-group], [data-book-reason], [data-book-check], [data-book-del]" ) ) syncForm();
	} );

	/** The picked option's program, schedule and level; a typed name is a program alone. */
	const programParts = new Map<string, ProgramChoice>();
	const pickedProgram = (): ProgramChoice =>
		programParts.get( programSel.value ) ?? { name: programSel.value, schedule: null, level: null, programId: null, scheduleKey: null, levelKey: null, eventId: null, special: null, specialKey: null };

	/** The picked choice's special day label, which Court Display follows until staff type their own. */
	let pickedSpecial = "";
	programSel.addEventListener( "change", () => {
		const special = pickedProgram().special ?? "";
		if ( !courtDisplay.value.trim() || courtDisplay.value === pickedSpecial ) courtDisplay.value = special;
		pickedSpecial = special;
	} );

	const syncGroupHelp = (): void => {
		const shown = d().groups.find( g => String( g.id ) === groupSel.value )?.shown ?? "PCT";
		groupHelp.textContent = `(Shown publicly as "${ shown }")`;
	};
	groupSel.addEventListener( "change", syncGroupHelp );

	/** The Class or Program groups, the active pros for Instructor and the PCT groups, from the day just loaded. */
	const fillChoices = (): void => {
		groupSel.innerHTML = "<option value=\"\">No Group</option>" + d().groups.map( g => `<option value="${ g.id }">${ esc( g.name ) }</option>` ).join( "" );
		groupSel.value = "";
		syncGroupHelp();
		programParts.clear();
		d().programs.forEach( g => g.items.forEach( p => programParts.set( programValue( p ), p ) ) );
		programSel.innerHTML = "<option value=\"\">Choose a Program</option>" + d().programs.map( g =>
			`<optgroup label="${ esc( g.label ) }">${ g.items.map( p => `<option value="${ esc( programValue( p ) ) }">${ esc( programText( p ) ) }</option>` ).join( "" ) }</optgroup>` ).join( "" );
		instructorSel.innerHTML = "<option value=\"\">None</option>" + d().instructors.map( n => `<option value="${ esc( n ) }">${ esc( n ) }</option>` ).join( "" );
		programSel.value = "";
		pickedSpecial = "";
		instructorSel.value = "";
	};

	/* ---------- save ---------- */
	const showProblem = ( message: string, field: string | null ): void => {
		problemBox.textContent = message;
		problemBox.hidden = false;

		if ( field === "start" ) document.getElementById( "rtcBookStart" )?.focus();
		else if ( field === "length" ) lengths[ 0 ].focus();
		else if ( field === "courts" ) chainBox.querySelector<HTMLElement>( ".rtc-chain-pick > button" )?.focus();
		else if ( field === "players" ) pBtn.focus();
		else if ( field === "group" ) document.getElementById( "rtcBookGroup" )?.focus();
		else if ( field === "reason" ) reason.focus();
		else if ( field === "display" ) courtDisplay.focus();
		else if ( field === "until" ) document.getElementById( "rtcBookUntil" )?.focus();
		else if ( field === "repeat" ) document.getElementById( "rtcBookRepeat" )?.focus();
		else if ( field === "program" || field === "instructor" ) document.getElementById( field === "program" ? "rtcBookProgram" : "rtcBookInstructor" )?.focus();
		else if ( field?.startsWith( "custom:" ) ) {
			bootstrap.Dropdown.getOrCreateInstance( pBtn ).show();
			setTimeout( () => pItems.querySelector<HTMLElement>( `.rtc-custom[data-k="${ field.slice( 7 ) }"]` )?.focus(), 50 );
		}
		else problemBox.scrollIntoView( { block: "nearest" } );
	};

	/** A court was taken meanwhile: the day reloads, so the slice and court pickers show it, and every court row is cleared. */
	const reloadCourts = async ( message: string ): Promise<void> => {
		if ( loadedUrl && await load( loadedUrl ) ) {
			chain = [];
			chainWindow = "";
			syncForm();
			void refreshCourts();
		}
		showProblem( message, "courts" );
	};

	const showCheck = ( check: Check ): void => {
		const parts: string[] = [];

		const cl = check.closing;
		const list = ( items: string[] ): string => `<ul>${ items.map( t => `<li><span>${ esc( t ) }</span></li>` ).join( "" ) }</ul>`;
		if ( cl ) {
			parts.push( `<h4>${ cl.classes ? "Bookings / Classes" : "Bookings" } Cancelled or Shortened</h4><ul>${ cl.affected.map( a => `<li><span>${ esc( a.say ) }: <b>${ esc( a.action ) }</b></span></li>` ).join( "" ) }</ul>` );
			const call = cl.players.filter( p => !p.email );
			if ( call.length ) parts.push( `<h4>Players to Contact (No Email on File)</h4><ul>${ call.map( p => `<li><span><b>${ esc( p.name ) }</b>, ${ esc( p.booking ) }, ${ p.phone ? `call ${ esc( p.phone ) }` : "no phone on file" }</span></li>` ).join( "" ) }</ul>${ call.length < cl.players.length ? `<p class="mb-1 text-muted small">The remaining reservation and lesson players will be emailed.</p>` : "" }` );
			else if ( cl.players.length ) parts.push( `<h4>Players</h4><p class="mb-1">Every reservation and lesson player will be emailed.</p>` );
		}

		if ( check.full ) parts.push( `<h4>Over Maximum Drop-Ins</h4><p class="mb-1">${ esc( check.full ) }. Record them anyway?</p>` );
		if ( check.skipped?.length ) parts.push( `<h4>Dates Skipped</h4><p class="mb-1">The series can't be booked on these dates, so they'll be left out:</p>${ list( check.skipped ) }` );
		if ( check.booked.length ) parts.push( `<h4>Already Booked</h4><ul>${ check.booked.map( b => `<li><span>${ esc( b ) }</span></li>` ).join( "" ) }</ul>` );
		if ( check.payments?.length ) parts.push( `<h4>Guest Payments Changed</h4><p class="mb-1">A member who paid for a guest is coming off this booking:</p>${ list( check.payments ) }` );
		if ( check.guests.length ) {
			const listUrl = root.dataset.bookMemberList;
			const look = listUrl ? ` <a href="${ esc( listUrl ) }" target="_blank" rel="noopener">Check member listing</a>.` : "";
			parts.push( `<h4>Guest Actions To Perform</h4><p class="rtc-check-intro">The following guest actions will be taken. Please confirm the information is correct and players to add as guests are not already in the system under a different name.${ look }</p><ul>${ check.guests.map( g =>
				`<li><b>${ esc( g.name ) }</b>${ g.toAdd ? "<span class=\"badge rounded-pill admin-chip\">To Add</span>" : "" }${ g.feeWaived ? "<span class=\"badge rounded-pill admin-chip admin-chip-warning rtc-chip-waived\">Fee Waived</span>" : "" }</li>` ).join( "" ) }</ul>` );
		}

		$( "[data-book-check-body]" ).innerHTML = parts.map( p => `<div class="rtc-check-part">${ p }</div>` ).join( "" );
		$( "[data-book-check-yes]" ).textContent = cl ? "Close and Notify" : editing ? "Save Changes" : check.skipped?.length ? "Book the Rest" : "Save Booking";
		$( "[data-book-check-yes]" ).className = `btn ${ cl ? "btn-danger" : "btn-primary" }`;
		setConfirm( true );
		$<HTMLButtonElement>( "[data-book-check-yes]" ).focus();
	};

	/** Booking Saved, Booking Updated, or a booking the sign-in may only look at ("Booking", with no Tell the Caller). */
	const showDone = ( saved: Saved, heading: string ): void => {
		doneRoot.querySelector( "#rtcBookDoneTitle" )!.textContent = heading;
		doneRoot.querySelector<HTMLElement>( "[data-done-tell]" )!.hidden = member || heading === "Booking" || saved.noCaller;
		doneRoot.querySelector<HTMLElement>( "[data-done-say]" )!.hidden = saved.noCaller;
		doneRoot.querySelector( "[data-done-lead]" )!.textContent = saved.lead;

		const moves = doneRoot.querySelector<HTMLElement>( "[data-done-moves]" )!;
		moves.hidden = saved.moves.length === 0;
		moves.innerHTML = saved.moves.map( m => `<li>${ esc( m ) }</li>` ).join( "" );

		doneRoot.querySelector( "[data-done-facts]" )!.innerHTML = saved.facts.map( f => `<dt>${ esc( f.label ) }</dt><dd>${ f.lines.map( esc ).join( "<br>" ) }</dd>` ).join( "" );

		if ( !root.classList.contains( "show" ) ) {
			doneModal.show();
			return;
		}

		// A second modal shown while the first is still closing loses its backdrop, so it waits for hidden.
		root.addEventListener( "hidden.bs.modal", () => doneModal.show(), { once: true } );
		modal.hide();
	};

	/** A member's Remove Me From Booking; the answer has the same shape as a delete's. */
	const removeMeFrom = async ( id: number ): Promise<Deleted> => {
		try {
			const response = await whileBusy( fetch( root.dataset.bookRemoveMe!, {
				method: "POST",
				headers: {
					"Content-Type": "application/json",
					Accept: "application/json",
					RequestVerificationToken: form.querySelector<HTMLInputElement>( "input[name=__RequestVerificationToken]" )!.value
				},
				body: JSON.stringify( { bookingId: id } )
			} ) );

			if ( !response.ok ) return { problem: response.status === 403 ? "Your sign-in ended. Sign in again to change it." : "You couldn't be removed. Try again.", message: null };

			return await response.json() as Deleted;
		}
		catch {
			return { problem: "You couldn't be removed. Check the connection and try again.", message: null };
		}
	};

	/** Deletes a booking; the server's answer says why it couldn't, or what was deleted. */
	const remove = async ( id: number, scope: string, reason: string ): Promise<Deleted> => {
		try {
			const response = await whileBusy( fetch( root.dataset.bookRemove!, {
				method: "POST",
				headers: {
					"Content-Type": "application/json",
					Accept: "application/json",
					RequestVerificationToken: form.querySelector<HTMLInputElement>( "input[name=__RequestVerificationToken]" )!.value
				},
				body: JSON.stringify( { bookingId: id, scope, reason } )
			} ) );

			if ( !response.ok ) return { problem: response.status === 403 ? `Your sign-in ended. Sign in again to ${ member ? "cancel" : "delete" }.` : `The ${ noun.toLowerCase() } couldn't be ${ member ? "cancelled" : "deleted" }. Try again.`, message: null };

			return await response.json() as Deleted;
		}
		catch {
			return { problem: "The booking couldn't be deleted. Check the connection and try again.", message: null };
		}
	};

	/* ---------- staff's open Edit Booking holds its booking's emails ---------- */
	type Paused = { id: number; was: string; set: string };
	type Held = { bookingId: number; paused: Paused[] | null; saved: boolean; open: boolean };
	let held: Held | null = null;

	const holdPost = ( url: string, body: object ): Promise<Response> => fetch( url, {
		method: "POST",
		// Close still reaches the server when the page is leaving.
		keepalive: true,
		headers: {
			"Content-Type": "application/json",
			Accept: "application/json",
			RequestVerificationToken: form.querySelector<HTMLInputElement>( "input[name=__RequestVerificationToken]" )!.value
		},
		body: JSON.stringify( body )
	} );

	const unhold = ( h: Held ): void => {
		if ( h.paused?.length ) void holdPost( root.dataset.bookUnhold!, { bookingId: h.bookingId, saved: h.saved, paused: h.paused } ).catch( () => undefined );
	};

	const startHold = async ( bookingId: number ): Promise<void> => {
		endHold();
		const h: Held = held = { bookingId, paused: null, saved: false, open: true };
		try {
			const response = await holdPost( root.dataset.bookHold!, { bookingId } );
			if ( !response.ok ) return;
			h.paused = await response.json() as Paused[];
		}
		catch {
			return;
		}
		if ( !h.open ) unhold( h );
	};

	const endHold = (): void => {
		if ( !held ) return;
		const h = held;
		held = null;
		h.open = false;
		unhold( h );
	};

	window.addEventListener( "pagehide", endHold );

	/* ---------- delete: Edit Booking's trash can with its inline confirm ---------- */
	const delReason = $<HTMLInputElement>( "[data-book-del-reason]" );
	const delLoses = $( "[data-book-del-loses]" );

	trash.addEventListener( "click", () => {
		if ( !editing ) return;

		hideMessages();
		if ( member ) {
			$( "[data-book-del-title]" ).textContent = "Cancel This Reservation?";
			$( "[data-book-del-yes]" ).textContent = "Cancel Reservation";
			$( "[data-book-del-text]" ).innerHTML = `Your reservation, <b>${ esc( editing.say ) }</b>, will be cancelled and its courts freed for others.`;
			$( "[data-book-del-logged]" ).hidden = !editing.cancelCounts;
			delLoses.hidden = true;
			setDelete( true );
			$<HTMLButtonElement>( "[data-book-del-yes]" ).focus();
			return;
		}
		const many = following() && editing.seriesCount > 1;
		const [ y, m, dd ] = d().date.split( "-" ).map( Number );
		$( "[data-book-del-title]" ).textContent = many ? "Delete These Bookings?" : "Delete This Booking?";
		$( "[data-book-del-yes]" ).textContent = many ? "Delete Bookings" : "Delete Booking";
		$( "[data-book-del-text]" ).innerHTML = many
			? `<b>${ editing.seriesCount } bookings from ${ m }/${ dd }/${ y }</b> (${ esc( editing.say ) }, every week) will be deleted and their courts will be free again.`
			: `This booking, <b>${ esc( editing.say ) }</b>, will be deleted and its courts will be free again.`;
		const lost = ( following() ? editing.losesFollowing : editing.loses ) ?? [];
		$( "[data-book-del-lines]" ).innerHTML = lost.map( line => `<li>${ esc( line ) }</li>` ).join( "" );
		delLoses.hidden = lost.length === 0;
		delReason.value = "";
		setDelete( true );
		delReason.focus();
	} );

	$( "[data-book-del-no]" ).addEventListener( "click", () => {
		setDelete( false );
		trash.focus();
	} );

	$( "[data-book-del-yes]" ).addEventListener( "click", async () => {
		if ( !editing || saving ) return;

		saving = true;
		const result = await remove( editing.id, following() ? "following" : "one", delReason.value.trim() );
		saving = false;

		if ( result.problem ) {
			setDelete( false );
			showProblem( result.problem, null );
			return;
		}

		if ( held ) held.saved = true;
		modal.hide();
		if ( member && result.message ) showNotice( "Reservation Cancelled", result.message );
		void refreshCourts();
	} );

	$( "[data-book-check-yes]" ).addEventListener( "click", () => {
		confirmed = true;
		setConfirm( false );
		form.requestSubmit();
	} );

	$( "[data-book-check-no]" ).addEventListener( "click", () => {
		setConfirm( false );
		$<HTMLButtonElement>( "[data-book-submit]" ).focus();
	} );

	form.addEventListener( "submit", async e => {
		e.preventDefault();
		if ( saving || dateRequest || !checkBox.hidden ) return;
		if ( !dateField.hidden && ( !rescheduleDate.reportValidity() || rescheduleDate.value !== d().date ) ) return;

		const names = d().namesOnly;
		const checks = !names && !following();
		if ( checks && startSel.value && !selectedLength() ) return showProblem( "Choose a length for the booking.", "length" );
		const w = names ? [ 0, 0 ] : windowOf();
		if ( !w ) return showProblem( "Choose a start time for the booking.", "start" );

		const segs = names ? [] : segments();
		const empty = segs.find( s => !s.c.length );
		if ( checks && empty ) return showProblem( `Choose a court for ${ label( empty.a ) }-${ label( empty.b ) }.`, "courts" );
		if ( checks && type() === "Reservation" && !picked.length ) return showProblem( "Add at least one player to save a reservation.", "players" );
		if ( checks && member && picked.length < 2 && !ball.checked && !guest.checked ) return showProblem( "Add another player, use a ball machine, or say you'll bring a guest.", "players" );
		if ( checks && type() === "Program" && !programSel.value.trim() ) return showProblem( "Choose a class or program, or type its name.", "program" );
		if ( checks && type() === "Closed" && !reason.value.trim() ) return showProblem( "Type why the court is closed, e.g. Net repair.", "reason" );
		if ( repeats() && weeks() < 2 ) return showProblem( monthly() ? `Choose an Until date that includes next month's first ${ d().weekday }.` : "Choose an Until date at least a week after this one.", "until" );

		const players = takesPlayers() ? picked : [];
		const custom = !checks || dropIn() || type() === "PrivateLesson" ? -1 : players.findIndex( p => rateById( p.rate ).kind === "custom" && !price( p.custom ) );
		if ( custom >= 0 ) return showProblem( `Type an hourly price for ${ players[ custom ].name }'s Custom rate, e.g. 15 or $15.50.`, `custom:${ custom }` );

		const prog = pickedProgram();
		const body = {
			date: d().date,
			start: toMinute( w[ 0 ] ),
			end: toMinute( w[ 1 ] ),
			type: type(),
			segments: segs.map( s => ( { start: toMinute( s.a ), courts: s.c.map( j => d().courts[ j ] ) } ) ),
			players: players.map( p => ( { memberId: p.id, name: p.id === null ? p.name : null, rateId: p.rate, custom: p.custom, guestFeeWaived: p.feeWaived, paidBy: p.paid || null, paidByMemberId: p.payer } ) ),
			ballMachine: type() === "Reservation" && ball.checked,
			bringingGuest: type() === "Reservation" && !guestWrap.hidden && guest.checked,
			machinePayment: !machinePayment.hidden && machinePaymentChanged ? machinePaid || "Unpaid" : null,
			groupId: type() === "Pct" && groupSel.value ? Number( groupSel.value ) : null,
			programName: type() === "Program" ? prog.name : null,
			programId: type() === "Program" ? prog.programId : null,
			scheduleKey: type() === "Program" ? prog.scheduleKey : null,
			levelKey: type() === "Program" ? prog.levelKey : null,
			specialKey: type() === "Program" ? prog.specialKey : null,
			eventId: type() === "Program" ? prog.eventId : null,
			courtDisplay: type() === "Program" ? courtDisplay.value : null,
			instructor: type() === "PrivateLesson" || party() ? instructorSel.value : null,
			reason: type() === "Closed" ? reason.value : null,
			notes: notes.value,
			confirmed,
			bookingId: editing?.id ?? null,
			repeatUntil: repeats() ? until.value : null,
			repeat: repeats() ? repeatSel.value : null,
			scope: editing?.series ? scope : null,
			reschedule: !!rescheduleTrigger
		};

		saving = true;
		rescheduleDate.disabled = true;
		confirmed = false;

		try {
			const response = await whileBusy( fetch( names ? root.dataset.bookAttendance! : root.dataset.bookSave!, {
				method: "POST",
				headers: {
					"Content-Type": "application/json",
					Accept: "application/json",
					RequestVerificationToken: form.querySelector<HTMLInputElement>( "input[name=__RequestVerificationToken]" )!.value
				},
				body: JSON.stringify( names ? { bookingId: body.bookingId, players: body.players, confirmed: body.confirmed } : body )
			} ) );

			if ( !response.ok ) return showProblem( response.status === 403 ? ( member ? "Your sign-in ended. Sign in again to save." : "Your sign-in no longer makes bookings. Sign in again to save." ) : `The ${ noun.toLowerCase() } couldn't be saved. Try again.`, null );

			const result = await response.json() as Result;

			if ( result.problem?.field === "clash" ) await reloadCourts( result.problem.message );
			else if ( result.problem ) showProblem( result.problem.message, result.problem.field );
			else if ( result.check ) showCheck( result.check );
			else if ( result.saved ) {
				if ( held ) held.saved = true;
				showDone( result.saved, names ? "Who Showed Up Saved" : editing ? `${ noun } Updated` : `${ noun } Saved` );
				if ( rescheduleTrigger && editing ) void refreshOutsideHours( editing.id );
				else void refreshCourts();
			}
		}
		catch {
			showProblem( "The booking couldn't be saved. Check the connection and try again.", null );
		}
		finally {
			saving = false;
			rescheduleDate.disabled = false;
		}
	} );

	doneRoot.addEventListener( "shown.bs.modal", () => doneRoot.querySelector<HTMLElement>( "[data-done-ok]" )!.focus() );
	root.addEventListener( "hidden.bs.modal", () => {
		endHold();
		dateRequest?.abort();
		rescheduleTrigger?.focus();
		rescheduleTrigger = null;
	} );

	/* ---------- opening it ---------- */
	let loadedUrl = "";

	/** @returns False when it couldn't load; a booking deleted meanwhile says so and redraws the page. */
	const load = async ( url: string, signal?: AbortSignal ): Promise<boolean> => {
		let status: number | null = null;
		try {
			const response = await fetch( url, { headers: { Accept: "application/json" }, signal } );

			if ( response.status === 404 ) {
				showNotice( "Booking Not Found", "That booking was deleted meanwhile. The schedule now shows what's booked." );
				void refreshCourts();
				return false;
			}

			status = response.status;
			if ( !response.ok ) throw new Error( String( response.status ) );

			const loaded = await response.json() as Day;
			if ( signal?.aborted ) return false;
			day = loaded;
			loadedUrl = url;
			return true;
		}
		catch {
			if ( signal?.aborted ) return false;
			showFetchProblem( "Booking Not Loaded", "load the booking dialog", status === 200 ? null : status );
			return false;
		}
	};

	/** "Edit Quickstart, Saturday, December 5" for a series date's Edit This One, "..., December 5 onward" for Edit This and All That Follow. */
	const setHeading = (): void => {
		const html = !editing ? `New ${ noun }`
			: d().namesOnly ? "Record Who Showed Up"
			: rescheduleTrigger && scope !== "following" ? "Reschedule Booking"
			: editing.ended || scope ? `Edit ${ esc( editing.title ) } <small class="rtc-title-date">${ esc( d().dateLabel ) }${ scope === "following" ? " onward" : "" }</small>`
			: `Edit ${ noun }`;
		$( "[data-book-heading]" ).innerHTML = html;
	};

	/** New Booking, Edit Booking with its trash can, or a series date's Edit This One or Edit This and All That Follow. */
	const setMode = ( booking: Editing | null, opened: SeriesScope | null = null ): void => {
		editing = booking;
		const names = d().namesOnly;
		scope = booking?.series && !names && !booking.ended ? opened ?? "one" : null;
		setHeading();
		root.querySelector( ".modal-dialog" )!.classList.toggle( "modal-dialog-centered", names );
		trash.hidden = !booking || !!rescheduleTrigger;
		dateField.hidden = !booking || names || !rescheduleTrigger || scope === "following";
		$( "[data-book-date]" ).hidden = !dateField.hidden || scope !== null || !!booking?.ended && !names;
		submitBtn.textContent = !booking ? `Save ${ noun }` : !member && booking.needsConfirm ? "Confirm and Save" : "Save Changes";
		root.querySelectorAll<HTMLElement>( "[data-book-fields] > :not([data-book-errors])" ).forEach( el => el.classList.toggle( "d-none",
			names ? !el.matches( "[data-book-player-field]" )
				: scope === "following" && !el.matches( ".rtc-display-col, .rtc-notes-col" ) ) );
		const summary = $( "[data-book-attendance-summary]" );
		summary.hidden = !names;
		if ( names && booking ) {
			summary.textContent = `${ booking.say }, ${ d().dateLabel }.`;
			submitBtn.textContent = "Save";
			trash.hidden = true;
		}
	};

	/** The loaded day's heading date and Start choices. */
	const showDay = (): void => {
		const [ y, m, day ] = d().date.split( "-" ).map( Number );
		const short = new Date( y, m - 1, day ).toLocaleDateString( "en-US", { weekday: "short", month: "short", day: "numeric" } );
		$( "[data-book-date]" ).innerHTML = `<span class="d-none d-sm-inline">${ esc( d().dateLabel ) }</span><span class="d-sm-none">${ short }</span>`;
		setHeading();

		const first = d().earliest == null ? 0 : Math.max( 0, Math.ceil( ( d().earliest! - d().opens ) / Step ) );
		startSel.innerHTML = `<option value="">Choose Start</option>${ rows > first ? options( first, rows - 1 ) : "" }`;
	};

	/** Clears the form for the day just loaded. */
	const prepare = (): void => {
		rows = ( d().closes - d().opens ) / Step;
		form.reset();
		machinePaid = d().booking?.machinePaidBy ?? "";
		machinePaymentChanged = false;
		fillChoices();
		hideMessages();
		showDay();
		endSel.innerHTML = "";
		repeatSel.options[ 1 ].textContent = `Every Week on ${ d().weekday }`;
		repeatSel.options[ 2 ].textContent = `First ${ d().weekday } of Every Month`;
		repeatSel.options[ 2 ].hidden = Number( d().date.slice( 8 ) ) > 7;
		until.value = d().repeatUntil;
		until.min = d().date;
		until.max = d().repeatMax;
		chain = [];
		chainWindow = "";
		picked = member && d().self ? [ newPlayer( d().self! ) ] : [];
		results = d().players;
		resultsFor = "";
		pSearch.value = "";
	};

	/** The Length a new booking gets when it was opened without one, until a length is picked. */
	const typeLength = (): string => type() === "Reservation" ? "3" : "2";

	/** @param courts courts to start on (open slots on the Full Schedule); @param start minutes after midnight; @param minutes Other when it isn't one of the buttons; null for the type's length. */
	const openBook = async ( courts: number[], start: number | null, minutes: number | null ): Promise<void> => {
		const url = new URL( root.dataset.bookDialog!, location.href );

		if ( !await load( url.toString() ) ) return;

		setMode( null );
		prepare();

		startSel.value = start !== null && start >= d().opens && start < d().closes ? String( Math.min( start, toMinute( rows - 1 ) ) ) : "";

		lengthPicked = minutes !== null;
		minutes ??= Number( typeLength() ) * Step;
		const length = String( minutes / Step );
		const fixed = lengths.some( option => option.value === length );
		lengths.forEach( option => option.checked = option.value === ( fixed ? length : "other" ) );

		if ( !fixed && startSel.value !== "" ) {
			const end = Math.min( Number( startSel.value ) + minutes, d().closes );
			endSel.innerHTML = `<option value="${ end }"></option>`;
			endSel.value = String( end );
		}

		const columns = courts.map( n => d().courts.indexOf( n ) ).filter( j => j >= 0 );
		chain = columns.length ? [ { a: 0, c: columns } ] : [];

		renderPlayerText();
		syncForm();
		syncDateBoxes( root );
		modal.show();
	};

	const refreshOutsideHours = async ( replaced: number ): Promise<void> => {
		const current = document.querySelector( "[data-outside-hours-list]" );
		if ( !current ) return;
		try {
			const response = await fetch( location.href, { cache: "no-store" } );
			if ( !response.ok ) throw new Error();
			const page = new DOMParser().parseFromString( await response.text(), "text/html" );
			const list = page.querySelector( "[data-outside-hours-list]" );
			if ( !list ) throw new Error();
			current.replaceWith( list );
		} catch {
			current.querySelector( `[data-reschedule-booking="${ replaced }"]` )?.closest( "tr" )?.remove();
			showNotice( "Outside-Hours List Not Refreshed", "The booking was rescheduled, but the list couldn't reload. Refresh this page to update its totals." );
		}
	};

	/** The Date box moved the booking to another day: that day's data loads, every typed or picked value stays, and the courts are cleared. */
	const loadEditDate = async (): Promise<void> => {
		if ( !editing || dateField.hidden || !rescheduleDate.reportValidity() || !rescheduleDate.value || rescheduleDate.value === d().date || saving || dateRequest ) return;
		const request = dateRequest = new AbortController();
		submitBtn.disabled = rescheduleDate.disabled = true;
		try {
			const url = new URL( root.dataset.bookDialog!, location.href );
			url.searchParams.set( "booking", String( editing.id ) );
			url.searchParams.set( "date", rescheduleDate.value );
			const start = startSel.value;

			if ( !await load( url.toString(), request.signal ) ) {
				if ( request.signal.aborted ) return;
				rescheduleDate.value = d().date;
				rescheduleDate.dispatchEvent( new Event( "date:refresh" ) );
				return;
			}

			rows = ( d().closes - d().opens ) / Step;
			showDay();
			startSel.value = start;
			chain = [];
			chainWindow = "";
			results = d().players;
			resultsFor = "";
			syncForm();
		} finally {
			dateRequest = null;
			submitBtn.disabled = rescheduleDate.disabled = false;
		}
	};
	rescheduleDate.addEventListener( "change", () => void loadEditDate() );

	/** A picked or typed name no longer in the list (a renamed program, a pro since disabled) stays choosable. */
	const keepOption = ( select: HTMLSelectElement, value: string | null ): void => {
		if ( value && ![ ...select.options ].some( o => o.value === value ) ) select.add( new Option( value, value ) );
		select.value = value ?? "";
	};

	/** Sets the form from a booking's values: Edit Booking's own, or the one Reschedule moves. */
	const fillFrom = ( b: Editing ): void => {
		typeSel.value = b.type;
		groupSel.value = b.groupId === null ? "" : String( b.groupId );
		syncGroupHelp();
		if ( b.program ) {
			const value = programValue( b.program );
			if ( !programParts.has( value ) ) {
				programParts.set( value, b.program );
				programSel.add( new Option( programText( b.program ), value ) );
			}
			programSel.value = value;
		}
		else keepOption( programSel, null );
		pickedSpecial = pickedProgram().special ?? "";
		courtDisplay.value = b.courtDisplay ?? "";
		keepOption( instructorSel, b.instructor );
		reason.value = b.reason ?? "";
		notes.value = b.notes ?? "";
		ball.checked = b.ballMachine;
		guest.checked = !!b.bringingGuestBy;

		picked = b.players.map( p => ( {
			id: p.id, name: p.name, email: p.email, guest: p.guest, noCharge: p.noCharge,
			rate: b.type === "PrivateLesson" ? rateAt( p ) : p.rateId, custom: p.custom,
			// A member's rates follow the start, as their save does, unless staff gave a promotion or custom price.
			touched: !member || [ "promotion", "custom" ].includes( rateById( p.rateId )?.kind ?? "" ), paid: ( p.paid ?? "" ) as Paid, payer: p.payerId, feeWaived: p.feeWaived, visitCents: p.visitCents
		} ) );
	};

	/**
	 * Edit Booking filled from the booking, or a read-only view when the sign-in may not change it.
	 * @returns False when it couldn't load.
	 */
	const openEdit = async ( id: number, opened: SeriesScope | null = null, names = false, signal?: AbortSignal ): Promise<boolean> => {
		const url = new URL( root.dataset.bookDialog!, location.href );
		url.searchParams.set( "booking", String( id ) );
		if ( names ) url.searchParams.set( "names", "true" );
		url.searchParams.delete( "date" );

		if ( !await load( url.toString(), signal ) ) return false;

		if ( d().readOnly ) {
			showDone( d().readOnly!, "Booking" );
			return true;
		}

		const b = d().booking!;
		const fits = b.start >= d().opens && b.end <= d().closes;
		const si = ( b.start - d().opens ) / Step;
		const length = ( b.end - b.start ) / Step;

		setMode( b, opened );
		prepare();
		setHeading();
		rescheduleDate.value = d().date;
		rescheduleDate.dispatchEvent( new Event( "date:refresh" ) );
		( form.querySelector<HTMLInputElement>( `#rtcBookLen${ length }` ) ?? form.querySelector<HTMLInputElement>( "#rtcBookLenX" )! ).checked = true;
		typeSel.value = b.type;

		if ( fits ) {
			startSel.value = String( b.start );
			endSel.innerHTML = options( si + 1, rows );
			endSel.value = String( b.end );

			// The chain is the booking's own, so syncForm mustn't rebuild it for a new window.
			chain = b.segments.map( s => ( { a: ( s.start - d().opens ) / Step, c: s.courts.map( n => d().courts.indexOf( n ) ).filter( j => j >= 0 ) } ) );
			chainWindow = chainKey( [ si, Math.min( si + length, rows ) ] );
		}

		fillFrom( b );

		renderPlayerText();
		syncForm();
		syncDateBoxes( root );
		modal.show();
		if ( !member ) void startHold( b.id );
		return true;
	};

	/* ---------- a chip's menu: open (or a series' two edits), then Remove Me and Cancel Booking ---------- */
	let seriesFor: HTMLElement | null = null;
	let seriesItems: HTMLButtonElement[] = [];
	const openRelease = member ? null : startRelease();

	const menuItems = ( button: HTMLElement ): string => {
		const item = ( act: string, text: string, danger = false ): string => `<button type="button" class="dropdown-item${ danger ? " text-danger" : "" }" role="menuitem" data-menu-act="${ act }">${ text }</button>`;
		const line = "<hr class=\"dropdown-divider\">";
		const cancel = item( "cancel", "Cancel Booking", true );

		switch ( button.dataset.menu ) {
			case "own": return item( "open", "Open Booking" ) + line + cancel;
			case "shared": return cancel;
			case "group": return item( "remove", "Remove Me From Booking", true ) + cancel;
			case "dropin": return `<button type="button" class="dropdown-item text-danger" role="menuitem" data-attend="${ button.dataset.openBooking }" data-attend-state="leave" data-attend-title="${ esc( button.dataset.dropTitle ?? "" ) }" data-attend-times="${ esc( button.dataset.dropTimes ?? "" ) }" data-attend-counts="${ button.dataset.cancelCounts === "1" ? "1" : "0" }">I Have to Cancel</button>`;
			default: {
				const series = button.dataset.openSeries === "true";
				return ( series
					? item( "one", "Edit This One" ) + item( "following", "Edit This and All That Follow" )
					: item( "open", "Open Booking" ) )
					+ ( openRelease && button.dataset.kind === "class" ? line + item( "release", "Release Part of Booking", true ) : "" )
					+ ( button.dataset.openEnded === "true" ? ""
						: series ? line + item( "cancel", "Cancel This One", true ) + item( "cancel-following", "Cancel This and All That Follow", true )
						: line + cancel );
			}
		}
	};

	/* ---------- Cancel Booking and Remove Me From Booking: a confirm on its own ---------- */
	const cancelRoot = document.getElementById( "rtcCancel" );
	const cancelModal = cancelRoot ? bootstrap.Modal.getOrCreateInstance( cancelRoot ) : null;
	const cancelReason = cancelRoot?.querySelector<HTMLInputElement>( "[data-cancel-reason]" ) ?? null;
	let cancelFor: { id: number; removeMe: boolean; following: boolean } | null = null;

	const openCancel = async ( button: HTMLElement, removeMe: boolean, following = false ): Promise<void> => {
		if ( !cancelRoot || !cancelModal ) return;

		const id = Number( button.dataset.openBooking );
		const say = esc( button.dataset.say || "this booking" );
		const q = ( s: string ): HTMLElement => cancelRoot.querySelector<HTMLElement>( s )!;
		let lost: string[] = [];

		if ( !member ) {
			const url = new URL( root.dataset.bookDialog!, location.href );
			url.searchParams.set( "booking", String( id ) );
			url.searchParams.delete( "date" );
			try {
				const response = await fetch( url, { headers: { Accept: "application/json" } } );
				if ( !response.ok ) return showNotice( "Booking Not Found", "That booking was deleted meanwhile. The schedule now shows what's booked." );
				const view = await response.json() as { readOnly: string | null; booking: Editing | null };
				if ( view.readOnly || !view.booking ) return showNotice( "Can't Cancel", view.readOnly ?? "This booking can't be cancelled here." );
				lost = ( following ? view.booking.losesFollowing : view.booking.loses ) ?? [];
			}
			catch {
				return showNotice( "Can't Cancel", "Check the connection and try again." );
			}
		}

		cancelFor = { id, removeMe, following };
		q( "[data-cancel-title]" ).textContent = removeMe ? "Remove Me From Booking?" : member ? "Cancel This Reservation?" : following ? "Cancel This and All That Follow?" : "Cancel This Booking?";
		q( "[data-cancel-text]" ).innerHTML = removeMe
			? `You'll be taken off <b>${ say }</b>. The other players keep the reservation.`
			: member
				? `<b>${ say }</b> will be cancelled for every player on it and its courts freed for others.`
				: following
					? `<b>${ say }</b> and every later date in its series will be cancelled and their courts will be free again. Earlier dates stay.`
					: `<b>${ say }</b> will be cancelled and its courts will be free again${ button.dataset.openSeries === "true" ? ". The rest of its series stays" : "" }.`;
		q( "[data-cancel-lines]" ).innerHTML = lost.map( l => `<li>${ esc( l ) }</li>` ).join( "" );
		q( "[data-cancel-loses]" ).hidden = lost.length === 0;
		q( "[data-cancel-logged]" ).hidden = removeMe || !member || button.dataset.cancelCounts !== "1";
		q( "[data-cancel-yes]" ).textContent = removeMe ? "Remove Me" : member ? "Cancel Reservation" : following ? "Cancel Bookings" : "Cancel Booking";
		if ( cancelReason ) cancelReason.value = "";
		cancelModal.show();
	};

	cancelRoot?.addEventListener( "shown.bs.modal", () => ( cancelReason ?? cancelRoot.querySelector<HTMLButtonElement>( "[data-cancel-yes]" ) )?.focus() );

	cancelRoot?.querySelector( "[data-cancel-yes]" )?.addEventListener( "click", async () => {
		if ( !cancelFor || saving ) return;

		saving = true;
		const { id, removeMe, following } = cancelFor;
		const result: Deleted = removeMe ? await removeMeFrom( id ) : await remove( id, following ? "following" : "one", cancelReason?.value.trim() ?? "" );
		saving = false;
		cancelFor = null;
		cancelModal!.hide();

		if ( result.problem ) showNotice( removeMe ? "Couldn't Remove You" : "Couldn't Cancel", result.problem );
		else if ( member && result.message ) showNotice( removeMe ? "Removed From Booking" : "Reservation Cancelled", result.message );
		void refreshCourts();
	} );

	const closeSeriesMenu = ( refocus: boolean ): void => {
		if ( !seriesMenu || !seriesFor ) return;
		seriesMenu.classList.remove( "show" );
		seriesFor.setAttribute( "aria-expanded", "false" );
		if ( refocus ) seriesFor.focus();
		seriesFor = null;
	};

	const openSeriesMenu = ( button: HTMLElement ): void => {
		if ( !seriesMenu ) {
			void openEdit( Number( button.dataset.openBooking ) );
			return;
		}

		seriesFor = button;
		seriesMenu.innerHTML = menuItems( button );
		seriesItems = [ ...seriesMenu.querySelectorAll<HTMLButtonElement>( ".dropdown-item" ) ];
		seriesMenu.classList.add( "show" );
		const box = button.getBoundingClientRect();
		const below = box.bottom + 4;
		seriesMenu.style.left = `${ Math.max( 8, Math.min( box.left, window.innerWidth - seriesMenu.offsetWidth - 8 ) ) }px`;
		seriesMenu.style.top = `${ below + seriesMenu.offsetHeight > window.innerHeight - 8 ? Math.max( 8, box.top - seriesMenu.offsetHeight - 4 ) : below }px`;
		button.setAttribute( "aria-expanded", "true" );
		seriesItems[ 0 ]?.focus();
	};

	seriesMenu?.addEventListener( "keydown", e => {
		const at = seriesItems.indexOf( document.activeElement as HTMLButtonElement );

		if ( e.key === "Escape" || e.key === "Tab" ) {
			e.preventDefault();
			closeSeriesMenu( true );
		}
		else if ( e.key === "ArrowDown" || e.key === "ArrowUp" ) {
			e.preventDefault();
			seriesItems[ ( at + ( e.key === "ArrowDown" ? 1 : seriesItems.length - 1 ) ) % seriesItems.length ]?.focus();
		}
	} );

	// While the menu is open, a press outside it only closes it: window capture runs before the grid's drag and click handlers.
	let swallowClick = false;
	window.addEventListener( "pointerdown", e => {
		swallowClick = false;
		if ( !seriesFor || ( e.target as Element ).closest( "[data-series-menu]" ) ) return;

		e.preventDefault();
		e.stopPropagation();
		closeSeriesMenu( false );
		swallowClick = true;
	}, true );
	window.addEventListener( "pointerup", () => { if ( swallowClick ) setTimeout( () => { swallowClick = false; }, 0 ); }, true );
	window.addEventListener( "click", e => {
		if ( !swallowClick ) return;

		swallowClick = false;
		e.preventDefault();
		e.stopPropagation();
	}, true );

	document.addEventListener( "click", e => {
		const target = e.target as Element;
		const menuItem = target.closest<HTMLElement>( "[data-menu-act]" );

		// The drop-in item is drop-in-attend's own button, so that module opens the confirm.
		if ( seriesFor && target.closest( "[data-series-menu] [data-attend]" ) ) {
			closeSeriesMenu( false );
			return;
		}

		if ( menuItem && seriesFor ) {
			const button = seriesFor;
			const id = Number( button.dataset.openBooking );
			const act = menuItem.dataset.menuAct;
			closeSeriesMenu( false );
			if ( act === "cancel" || act === "remove" || act === "cancel-following" ) void openCancel( button, act === "remove", act === "cancel-following" );
			else if ( act === "release" && openRelease ) void openRelease( button );
			else void openEdit( id, act === "one" || act === "following" ? act : null );
			return;
		}

		if ( seriesFor && !target.closest( "[data-series-menu]" ) ) {
			closeSeriesMenu( false );
			return;
		}

		const reschedule = target.closest<HTMLButtonElement>( "[data-reschedule-booking]" );
		const record = target.closest<HTMLElement>( "[data-open-names]" );
		const open = target.closest<HTMLElement>( "[data-open-booking]" )
			?? ( record || target.closest( "button, a" ) ? null : target.closest( ".rtc-bk" )?.querySelector<HTMLElement>( ".rtc-bk-edit[data-open-booking]" ) ?? null );
		const quick = target.closest<HTMLElement>( "[data-book-start]" );
		const cell = target.closest<HTMLElement>( "[data-bookable=true] .rtc-cg-cell[data-start]" );
		const limit = member && ( quick || cell ) ? board?.dataset.bookLimit : undefined;

		if ( reschedule && !dateRequest && !saving ) {
			rescheduleTrigger = reschedule;
			void openEdit( Number( reschedule.dataset.rescheduleBooking ), "one" );
		}
		else if ( record ) {
			// Home's Upcoming Drop Ins share one dialog across both sites, so each button points it at its own site.
			if ( record.dataset.namesDialog ) Object.assign( root.dataset, { bookDialog: record.dataset.namesDialog, bookMembers: record.dataset.namesMembers, bookAttendance: record.dataset.namesAttendance } );
			void openEdit( Number( record.dataset.openNames ), null, true );
		}
		else if ( open && ( !open.dataset.menu || !member && open.dataset.openEnded === "true" && !( openRelease && open.dataset.kind === "class" ) ) ) void openEdit( Number( open.dataset.openBooking ) );
		else if ( open ) openSeriesMenu( open );
		else if ( limit ) showNotice( LimitTitle, limit );
		else if ( quick ) void openBook( [], Number( quick.dataset.bookStart ), Number( quick.dataset.bookMinutes ) );
		else if ( cell ) void openBook( [ Number( cell.dataset.court ) ], Number( cell.dataset.start ), null );
	} );

	startCourtSelect( ( courts, start, minutes ) => {
		const limit = member ? board?.dataset.bookLimit : undefined;
		if ( limit ) showNotice( LimitTitle, limit );
		else void openBook( courts, start, minutes );
	} );

	// Home's 60/90-Min lines link here with ?book=start&minutes=length.
	const params = new URLSearchParams( location.search );
	const bookAt = params.get( "book" );
	if ( bookAt !== null && board?.dataset.bookable === "true" ) {
		const minutes = Number( params.get( "minutes" ) ) || null;
		params.delete( "book" );
		params.delete( "minutes" );
		history.replaceState( history.state, "", `${ location.pathname }${ params.size ? `?${ params }` : "" }${ location.hash }` );
		const limit = member ? board.dataset.bookLimit : undefined;
		if ( limit ) showNotice( LimitTitle, limit );
		else void openBook( [], Number( bookAt ), minutes );
	}

	// Accounting's Open Booking links here with ?booking=id.
	const openId = member ? null : params.get( "booking" );
	if ( openId !== null ) {
		params.delete( "booking" );
		history.replaceState( history.state, "", `${ location.pathname }${ params.size ? `?${ params }` : "" }${ location.hash }` );
		void openEdit( Number( openId ) );
	}
}
