import { esc } from "../shared/dom.js";
import { whileBusy } from "../shared/busy.js";
import { refreshCourts } from "./court-refresh.js";
import { showFetchProblem, showNotice } from "./notice.js";

/* Release Part of Reservation (RTC-04): _BookingDialog.cshtml's #rtcRelease, CourtsModel's Release handlers, BookingRelease.cs's rules (keep both in step). */

interface Part { court: number; start: number; end: number; }
interface Slice { bookingId: number; when: string; series: boolean; start: number; end: number; courts: number[]; parts: Part[]; }
interface Result { problem: string | null; message: string | null; }
interface Opened { slice: Slice | null; problem: string | null; }

const SLOT = 30;
const short = ( m: number ): string => `${ ( Math.floor( m / 60 ) + 11 ) % 12 + 1 }${ m % 60 ? `:${ String( m % 60 ).padStart( 2, "0" ) }` : "" }${ m < 720 ? "am" : "pm" }`;
const clock = ( m: number ): string => `${ ( Math.floor( m / 60 ) + 11 ) % 12 + 1 }:${ String( m % 60 ).padStart( 2, "0" ) }${ m < 720 ? "am" : "pm" }`;
const key = ( court: number, start: number ): string => `${ court }|${ start }`;
const messages = {
	all: "That would release all of it. To free every court, use Cancel Booking instead.",
	middleCourt: "A middle court can't be released while courts on both sides stay. Release from the leftmost or rightmost court.",
	middleTime: "Release from an outer edge: the top or bottom of a court's time, never the middle.",
	undo: "Keep the half hour nearest the booked time first."
};

/** @returns opens the dialog for a booking chip's button; null on a page without the dialog (members). */
export function startRelease(): ( ( button: HTMLElement ) => Promise<void> ) | null {
	const root = document.getElementById( "rtcRelease" );
	if ( !root ) return null;

	const modal = bootstrap.Modal.getOrCreateInstance( root );
	const q = <T extends HTMLElement = HTMLElement>( s: string ): T => root.querySelector<T>( s )!;
	const slice = q( "[data-release-slice]" );
	const msg = q( "[data-release-msg]" );
	const sum = q( "[data-release-sum]" );
	const reason = q<HTMLInputElement>( "[data-release-reason]" );
	const yes = q<HTMLButtonElement>( "[data-release-yes]" );
	let view: Slice | null = null;
	let released = new Set<string>();
	let saving = false;

	/** Court -> the half hours the booking holds there. */
	const held = (): Map<number, number[]> => {
		const cells = new Map<number, number[]>();
		for ( const p of view!.parts ) for ( let m = p.start; m < p.end; m += SLOT ) cells.set( p.court, [ ...cells.get( p.court ) ?? [], m ] );
		cells.forEach( list => list.sort( ( a, b ) => a - b ) );
		return cells;
	};

	const remainingWith = ( toggled: string | null ): Map<number, number[]> => {
		const out = new Map<number, number[]>();
		held().forEach( ( list, court ) => out.set( court, list.filter( m => released.has( key( court, m ) ) === ( key( court, m ) === toggled ) ) ) );
		return out;
	};

	const gap = ( list: number[] ): boolean => list.some( ( m, i ) => i > 0 && m - list[ i - 1 ] !== SLOT );

	const problem = ( remaining: Map<number, number[]> ): string | null => {
		const booked = view!.courts.filter( c => remaining.has( c ) );
		const kept = booked.filter( c => remaining.get( c )!.length > 0 );
		if ( kept.length === 0 ) return messages.all;
		if ( booked.indexOf( kept.at( -1 )! ) - booked.indexOf( kept[ 0 ] ) + 1 !== kept.length ) return messages.middleCourt;
		if ( kept.some( c => gap( remaining.get( c )! ) ) ) return messages.middleTime;
		return gap( [ ...new Set( kept.flatMap( c => remaining.get( c )! ) ) ].sort( ( a, b ) => a - b ) ) ? messages.middleTime : null;
	};

	const describe = ( keys: Iterable<string> ): string => {
		const byCourt = new Map<number, number[]>();
		for ( const k of keys ) {
			const [ c, m ] = k.split( "|" ).map( Number );
			byCourt.set( c, [ ...byCourt.get( c ) ?? [], m ] );
		}
		const parts: string[] = [];
		[ ...byCourt ].sort( ( a, b ) => a[ 0 ] - b[ 0 ] ).forEach( ( [ c, list ] ) => {
			list.sort( ( a, b ) => a - b ).forEach( ( m, i ) => {
				if ( i > 0 && m === list[ i - 1 ] + SLOT ) parts[ parts.length - 1 ] = parts[ parts.length - 1 ].replace( /-[^-]+$/, `-${ short( m + SLOT ) }` );
				else parts.push( `Court ${ c } ${ short( m ) }-${ short( m + SLOT ) }` );
			} );
		} );
		return parts.join( "; " );
	};

	const draw = (): void => {
		const v = view!;
		const cells = held();
		const rows = ( v.end - v.start ) / SLOT;
		slice.style.setProperty( "--rows", String( rows ) );
		slice.style.setProperty( "--courts", String( v.courts.length ) );

		let html = `<div class="rtc-release-head" style="grid-column:1;grid-row:1"></div>`;
		v.courts.forEach( ( c, i ) => { html += `<div class="rtc-release-head" role="columnheader" style="grid-column:${ i + 2 };grid-row:1">Court ${ c }${ cells.has( c ) ? "" : " <small>(not booked)</small>" }</div>`; } );
		for ( let r = 0; r < rows; r++ ) {
			const m = v.start + r * SLOT;
			const hour = m % 60 === 0 ? " is-hour" : "";
			html += `<div class="rtc-release-time${ hour }" style="grid-column:1;grid-row:${ r + 2 }">${ clock( m ) }</div>`;
			v.courts.forEach( ( c, i ) => {
				const style = `grid-column:${ i + 2 };grid-row:${ r + 2 }`;
				if ( !( cells.get( c ) ?? [] ).includes( m ) ) {
					html += `<div class="rtc-release-slot is-out${ hour }" style="${ style }" aria-hidden="true"></div>`;
					return;
				}
				const k = key( c, m );
				const off = released.has( k );
				const why = problem( remainingWith( k ) );
				const label = `Court ${ c }, ${ short( m ) }-${ short( m + SLOT ) }`;
				html += `<button type="button" class="rtc-release-slot ${ off ? "is-released" : "is-held" }${ why ? "" : " can-toggle" }${ hour }" style="${ style }" data-key="${ k }" aria-pressed="${ off }"`
					+ ` aria-label="${ off ? `Keep ${ label }` : `Release ${ label }` }${ why ? " (not allowed)" : "" }" title="${ why ? esc( off ? messages.undo : why ) : off ? `Keep ${ label }` : `Release ${ label }` }">`
					+ ( off ? `<span class="rtc-release-lab">Release</span>` : "" ) + `</button>`;
			} );
		}
		slice.innerHTML = html;

		yes.disabled = released.size === 0;
		sum.classList.toggle( "is-empty", released.size === 0 );
		if ( released.size === 0 ) sum.textContent = "Nothing marked yet.";
		else {
			const left: string[] = [];
			remainingWith( null ).forEach( ( list, c ) => list.forEach( m => left.push( key( c, m ) ) ) );
			const hours = released.size * SLOT / 60;
			sum.innerHTML = `<b>Releases ${ hours } court ${ hours === 1 ? "hour" : "hours" }:</b> ${ esc( describe( released ) ) }<br><b>Leaves:</b> ${ esc( describe( left ) ) }`;
		}
	};

	slice.addEventListener( "click", e => {
		const button = ( e.target as Element ).closest<HTMLElement>( "[data-key]" );
		if ( !button || !view ) return;
		const k = button.dataset.key!;
		const why = problem( remainingWith( k ) );
		if ( why ) {
			msg.textContent = released.has( k ) ? messages.undo : why;
			return;
		}
		msg.textContent = "";
		if ( released.has( k ) ) released.delete( k );
		else released.add( k );
		draw();
		slice.querySelector<HTMLElement>( `[data-key="${ k }"]` )?.focus();
	} );

	yes.addEventListener( "click", async () => {
		if ( !view || saving || released.size === 0 ) return;
		saving = true;
		try {
			const response = await whileBusy( fetch( root.dataset.releaseUrl!, {
				method: "POST",
				headers: { "Content-Type": "application/json", Accept: "application/json", RequestVerificationToken: q<HTMLInputElement>( "input[name=__RequestVerificationToken]" ).value },
				body: JSON.stringify( { bookingId: view.bookingId, released: [ ...released ].map( k => { const [ court, start ] = k.split( "|" ).map( Number ); return { court, start }; } ), reason: reason.value.trim() } )
			} ) );
			if ( !response.ok ) {
				showFetchProblem( "Couldn't Release", "release part of this booking", response.status );
				return;
			}
			const result = await response.json() as Result;
			if ( result.problem ) {
				msg.textContent = result.problem;
				return;
			}
			modal.hide();
			void refreshCourts();
		}
		catch {
			showFetchProblem( "Couldn't Release", "release part of this booking", null );
		}
		finally {
			saving = false;
		}
	} );

	root.addEventListener( "shown.bs.modal", () => slice.querySelector<HTMLElement>( ".can-toggle" )?.focus() );

	return async ( button: HTMLElement ): Promise<void> => {
		try {
			const url = new URL( root.dataset.releaseUrl!, location.href );
			url.searchParams.set( "booking", button.dataset.openBooking! );
			const response = await whileBusy( fetch( url, { headers: { Accept: "application/json" } } ) );
			if ( !response.ok ) {
				if ( response.status === 404 ) showNotice( "Couldn't Release", "This booking was deleted or changed type meanwhile. The schedule shows what's booked now." );
				else showFetchProblem( "Couldn't Release", "open this booking", response.status );
				return;
			}
			const opened = await response.json() as Opened;
			if ( !opened.slice ) {
				showNotice( "Couldn't Release", opened.problem ?? "This booking can't release part of its time." );
				return;
			}
			view = opened.slice;
		}
		catch {
			showFetchProblem( "Couldn't Release", "open this booking", null );
			return;
		}

		released = new Set();
		msg.textContent = "";
		reason.value = "";
		const courts = [ ...new Set( view.parts.map( p => p.court ) ) ];
		q( "[data-release-sub]" ).textContent = `${ button.dataset.say ?? "" } · ${ view.when } · Court${ courts.length === 1 ? "" : "s" } ${ courts.join( ", " ) }`;
		q( "[data-release-note]" ).textContent = view.series
			? "This date only; the rest of the series keeps its courts. Click a half hour on an outer edge to release it, and again to keep it."
			: "Click a half hour on an outer edge to release it, and again to keep it.";
		draw();
		modal.show();
	};
}
