import { esc } from "../shared/dom.js";
import { publicLook, startPickers, syncPickers } from "../shared/picker.js";
import { refreshCourts } from "./court-refresh.js";
import { courtEnd, courtPage, courtStart, placeCourts, shiftCourts } from "./court-pager.js";
import { showBookToast } from "./book-toast.js";

const Step = 30;
const Slop = 6;
const Hold = 400;
const Edge = 48;
const Scroll = 12;
const PageDelay = 400;

interface Place { start: number; courts: number[]; }
interface Check { booked: string[]; conflicts: string[] | null; }
interface Moved { message: string; from: Place; }
interface Result { problem: { message: string } | null; check: Check | null; moved: Moved | null; }

/** A booking picked up on the staff Full Schedule; columns and rows count from 0. */
interface Drag {
	block: HTMLElement;
	grid: HTMLElement;
	holder: HTMLElement;
	ghost: HTMLElement | null;
	id: number;
	say: string;
	repeats: boolean;
	courts: number[];
	opens: number;
	rows: number;
	earliest: number | null;
	busy: Set<string>;
	c0: number;
	r0: number;
	width: number;
	len: number;
	grabC: number;
	grabR: number;
	c: number;
	r: number;
	ok: boolean;
	x: number;
	y: number;
}

/** A drop waiting on the server, or on the Move dialog. */
interface Pending { id: number; to: Place; scope: string | null; }

const phone = window.matchMedia( "(max-width: 575.98px)" );

/** "5pm", "5:30pm". */
const clock = ( minutes: number ): string => {
	const h = Math.floor( minutes / 60 ) % 24;
	const m = minutes % 60;

	return `${ h % 12 === 0 ? 12 : h % 12 }${ m === 0 ? "" : `:${ String( m ).padStart( 2, "0" ) }` }${ h < 12 ? "am" : "pm" }`;
};

const where = ( place: Place, len: number ): string => {
	const courts = place.courts.length === 1 ? `Court ${ place.courts[ 0 ] }` : `Courts ${ place.courts[ 0 ] }-${ place.courts[ place.courts.length - 1 ] }`;

	return `${ courts }, ${ clock( place.start ) }-${ clock( place.start + len * Step ) }`;
};

export function startCourtDrag(): void {
	const moveRoot = document.getElementById( "rtcBookMove" );
	if ( !moveRoot ) return;

	const $ = <T extends HTMLElement = HTMLElement>( selector: string ): T => moveRoot.querySelector<T>( selector )!;
	const moveModal = bootstrap.Modal.getOrCreateInstance( moveRoot );
	const seriesBox = $( "[data-move-series]" );
	const checkBox = $( "[data-move-check]" );
	const conflictsBox = $( "[data-move-conflicts]" );
	const conflictsPick = $<HTMLSelectElement>( "[data-move-conflicts-pick]" );
	const problemBox = $( "[data-move-problem]" );
	const yes = $<HTMLButtonElement>( "[data-move-yes]" );

	startPickers( publicLook, moveRoot );

	let drag: Drag | null = null;
	let press: { block: HTMLElement; x: number; y: number; touch: boolean; timer: number } | null = null;
	let pending: Pending | null = null;
	let suppressClick = false;
	let sending = false;
	let nextPageAt = 0;

	const post = async ( body: object ): Promise<Result> => {
		try {
			const response = await fetch( moveRoot.dataset.bookMove!, {
				method: "POST",
				headers: {
					"Content-Type": "application/json",
					Accept: "application/json",
					RequestVerificationToken: document.querySelector<HTMLInputElement>( "input[name=__RequestVerificationToken]" )!.value
				},
				body: JSON.stringify( body )
			} );

			if ( !response.ok ) return { problem: { message: response.status === 403 ? "Your sign-in no longer makes bookings. Sign in again to move it." : "The booking couldn't be moved. Try again." }, check: null, moved: null };

			return await response.json() as Result;
		}
		catch {
			return { problem: { message: "The booking couldn't be moved. Check the connection and try again." }, check: null, moved: null };
		}
	};

	/** Lets the schedule redraw again, which puts a block that didn't move back where it was. */
	const release = (): void => {
		document.querySelectorAll<HTMLElement>( "[data-court-drag]" ).forEach( h => delete h.dataset.courtDrag );
		void refreshCourts();
	};

	/* ---------- picking up and dropping ---------- */
	const busyCells = ( grid: HTMLElement, except: HTMLElement ): Set<string> => {
		const busy = new Set<string>();

		grid.querySelectorAll<HTMLElement>( ".rtc-bk" ).forEach( b => {
			if ( b === except ) return;

			for ( let c = courtStart( b ); c < courtEnd( b ); c++ ) {
				for ( let r = Number( b.style.gridRowStart ) - 2; r < Number( b.style.gridRowEnd ) - 2; r++ ) busy.add( `${ c },${ r }` );
			}
		} );

		return busy;
	};

	/** The half hour and court under the pointer, from the first cell's size; may be outside the grid. */
	const cellAt = ( grid: HTMLElement, x: number, y: number ): { c: number; r: number } => {
		const first = grid.querySelector<HTMLElement>( ".rtc-cg-cell:not([hidden])" )!.getBoundingClientRect();

		return { c: courtPage( grid ).first + Math.floor( ( x - first.left ) / first.width ), r: Math.floor( ( y - first.top ) / first.height ) };
	};

	const place = ( d: Drag, c: number, r: number ): Place => ( { start: d.opens + r * Step, courts: d.courts.slice( c, c + d.width ) } );

	const fits = ( d: Drag, c: number, r: number ): boolean => {
		const start = d.opens + r * Step;
		if ( d.earliest !== null && start < d.earliest && r !== d.r0 ) return false;

		for ( let i = c; i < c + d.width; i++ ) {
			for ( let j = r; j < r + d.len; j++ ) if ( d.busy.has( `${ i },${ j }` ) ) return false;
		}

		return true;
	};

	const update = ( d: Drag ): void => {
		const at = cellAt( d.grid, d.x, d.y );
		const { first, count } = courtPage( d.grid );
		const lower = Math.max( 0, first - d.width + 1 );
		const upper = Math.min( d.courts.length - d.width, first + count - 1 );
		d.c = Math.min( Math.max( at.c - d.grabC, lower ), upper );
		d.r = Math.min( Math.max( at.r - d.grabR, 0 ), d.rows - d.len );
		d.ok = fits( d, d.c, d.r );

		const ghost = d.ghost!;
		ghost.style.setProperty( "--court-start", String( d.c + 2 ) );
		ghost.style.setProperty( "--court-end", String( d.c + 2 + d.width ) );
		ghost.style.gridRow = `${ d.r + 2 } / ${ d.r + 2 + d.len }`;
		ghost.classList.toggle( "is-bad", !d.ok );
		ghost.textContent = where( place( d, d.c, d.r ), d.len );
	};

	const autoScroll = (): void => {
		if ( !drag ) return;

		const d = drag;
		let moved = false;

		if ( d.y < Edge ) { window.scrollBy( 0, -Scroll ); moved = true; }
		else if ( d.y > window.innerHeight - Edge ) { window.scrollBy( 0, Scroll ); moved = true; }

		const now = performance.now();
		if ( !phone.matches && now >= nextPageAt ) {
			const box = d.grid.getBoundingClientRect();
			const step = d.x < box.left + Edge ? -1 : d.x > box.right - Edge ? 1 : 0;
			if ( step ) {
				nextPageAt = now + PageDelay;
				moved = shiftCourts( d.holder, step ) || moved;
			}
		}

		if ( moved ) update( d );
		requestAnimationFrame( autoScroll );
	};

	/** @param x where it was pressed, which sets the grab point; @returns null when it isn't on a schedule. */
	const begin = ( block: HTMLElement, x: number, y: number ): Drag | null => {
		const grid = block.closest<HTMLElement>( ".rtc-court-grid" );
		const holder = block.closest<HTMLElement>( "[data-court-schedule]" );
		if ( !grid || !holder ) return null;

		const courts = [ ...grid.querySelectorAll<HTMLElement>( ".rtc-cg-head[data-court]" ) ].map( h => Number( h.dataset.court ) );
		const c0 = courtStart( block );
		const r0 = Number( block.style.gridRowStart ) - 2;
		const at = cellAt( grid, x, y );

		const d: Drag = {
			block, grid, holder, ghost: null,
			id: Number( block.dataset.drag ),
			say: block.dataset.bookSay ?? "This booking",
			repeats: block.dataset.bookRepeats === "true",
			courts,
			opens: Number( grid.dataset.opens ),
			rows: Number( grid.style.getPropertyValue( "--rows" ) ),
			earliest: grid.dataset.earliest ? Number( grid.dataset.earliest ) : null,
			busy: busyCells( grid, block ),
			c0, r0,
			width: courtEnd( block ) - c0,
			len: Number( block.style.gridRowEnd ) - 2 - r0,
			grabC: Math.min( Math.max( at.c - c0, 0 ), courtEnd( block ) - 1 - c0 ),
			grabR: Math.min( Math.max( at.r - r0, 0 ), Number( block.style.gridRowEnd ) - 3 - r0 ),
			c: c0, r: r0, ok: true, x, y
		};

		holder.dataset.courtDrag = "true";
		holder.dataset.courtNoSwipe = "true";
		d.ghost = document.createElement( "div" );
		d.ghost.className = "rtc-bk-ghost";
		d.ghost.setAttribute( "aria-hidden", "true" );
		grid.append( d.ghost );
		block.classList.add( "is-lifted" );
		document.body.classList.add( "rtc-dragging" );
		drag = d;
		nextPageAt = performance.now() + PageDelay;
		update( d );
		requestAnimationFrame( autoScroll );

		return d;
	};

	/** @param drop False on Escape or a cancelled pointer: the block goes back. */
	const end = ( drop: boolean ): void => {
		const d = drag;
		drag = null;
		if ( !d ) return;

		d.ghost?.remove();
		d.block.classList.remove( "is-lifted" );
		document.body.classList.remove( "rtc-dragging" );
		suppressClick = true;
		setTimeout( () => { suppressClick = false; }, 0 );
		setTimeout( () => delete d.holder.dataset.courtNoSwipe, 400 );

		if ( !drop || !d.ok || ( d.c === d.c0 && d.r === d.r0 ) ) {
			delete d.holder.dataset.courtDrag;
			return;
		}

		d.block.style.setProperty( "--court-start", String( d.c + 2 ) );
		d.block.style.setProperty( "--court-end", String( d.c + 2 + d.width ) );
		d.block.style.gridRow = `${ d.r + 2 } / ${ d.r + 2 + d.len }`;
		placeCourts( d.holder );

		const to = place( d, d.c, d.r );
		pending = { id: d.id, to, scope: null };
		$( "[data-move-say]" ).textContent = d.say;
		$( "[data-move-to]" ).textContent = where( to, d.len );
		$<HTMLInputElement>( "#rtcMoveOne" ).checked = true;
		seriesBox.hidden = !d.repeats;
		checkBox.hidden = true;
		problemBox.hidden = true;
		yes.disabled = false;

		if ( d.repeats ) moveModal.show();
		else void send( false );
	};

	document.addEventListener( "pointerdown", e => {
		const target = e.target as Element;
		const block = target.closest<HTMLElement>( ".rtc-bk.is-drag" );
		if ( !block || drag || pending || target.closest( ".rtc-bk-del" ) || ( e.pointerType === "mouse" && e.button !== 0 ) ) return;

		const touch = e.pointerType !== "mouse";
		if ( !touch ) e.preventDefault();

		press = {
			block, x: e.clientX, y: e.clientY, touch,
			timer: touch ? window.setTimeout( () => {
				if ( !press ) return;
				begin( press.block, press.x, press.y );
				press = null;
			}, Hold ) : 0
		};
	} );

	document.addEventListener( "pointermove", e => {
		if ( drag ) {
			drag.x = e.clientX;
			drag.y = e.clientY;
			update( drag );
			return;
		}

		if ( !press || Math.hypot( e.clientX - press.x, e.clientY - press.y ) < Slop ) return;

		// A finger that moves before the hold is up is scrolling, not dragging.
		if ( press.touch ) {
			clearTimeout( press.timer );
			press = null;
			return;
		}

		const { block, x, y } = press;
		press = null;
		const started = begin( block, x, y );

		if ( started ) {
			started.x = e.clientX;
			started.y = e.clientY;
			update( started );
		}
	} );

	const letGo = ( drop: boolean ): void => {
		if ( press ) {
			clearTimeout( press.timer );
			press = null;
		}

		end( drop );
	};

	document.addEventListener( "pointerup", () => letGo( true ) );
	document.addEventListener( "pointercancel", () => letGo( false ) );
	document.addEventListener( "keydown", e => { if ( e.key === "Escape" && drag ) letGo( false ); } );

	// Once a finger has held a booking, moving it drags instead of scrolling the page.
	document.addEventListener( "touchmove", e => { if ( drag ) e.preventDefault(); }, { passive: false } );
	document.addEventListener( "contextmenu", e => { if ( drag || press ) e.preventDefault(); } );

	// Letting go over a booking or an open half hour would open the dialog too.
	document.addEventListener( "click", e => {
		if ( !suppressClick ) return;

		suppressClick = false;
		e.preventDefault();
		e.stopPropagation();
	}, true );

	/* ---------- saving: the server checks it as the dialog's Save does ---------- */
	const showCheck = ( check: Check ): void => {
		$( "[data-move-check-body]" ).innerHTML = check.booked.length
			? `<h4>Already Booked</h4><ul>${ check.booked.map( b => `<li><span>${ esc( b ) }</span></li>` ).join( "" ) }</ul>`
			: "";
		conflictsBox.hidden = !check.conflicts?.length;
		$( "[data-move-conflicts-list]" ).innerHTML = ( check.conflicts ?? [] ).map( t => `<li><span>${ esc( t ) }</span></li>` ).join( "" );
		$( "[data-move-conflicts-need]" ).hidden = true;
		conflictsPick.value = "";
		syncPickers();
		checkBox.hidden = false;
		problemBox.hidden = true;

		if ( moveRoot.classList.contains( "show" ) ) yes.focus();
		else moveModal.show();
	};

	const send = async ( confirmed: boolean ): Promise<void> => {
		if ( !pending || sending ) return;

		const scope = seriesBox.hidden ? null : moveRoot.querySelector<HTMLInputElement>( "input[name=rtcMoveScope]:checked" )!.value;
		const conflicts = conflictsBox.hidden || checkBox.hidden ? null : conflictsPick.value || null;
		pending.scope = scope;
		sending = true;
		yes.disabled = true;

		const result = await post( { bookingId: pending.id, start: pending.to.start, courts: pending.to.courts, scope, conflicts, confirmed } );

		sending = false;
		yes.disabled = false;

		if ( result.moved ) {
			const id = pending.id;
			const from = result.moved.from;
			pending = null;
			moveModal.hide();
			// Cancelled dates can't come back with a move, so that drop has no Undo.
			showBookToast( result.moved.message, conflicts === "cancel" ? null : () => void undo( id, from, scope ) );
			release();
		}
		else if ( result.check ) showCheck( result.check );
		else if ( moveRoot.classList.contains( "show" ) ) {
			problemBox.textContent = result.problem?.message ?? "The booking couldn't be moved.";
			problemBox.hidden = false;
		}
		else {
			pending = null;
			showBookToast( result.problem?.message ?? "The booking couldn't be moved." );
			release();
		}
	};

	const undo = async ( id: number, from: Place, scope: string | null ): Promise<void> => {
		const result = await post( { bookingId: id, start: from.start, courts: from.courts, scope, conflicts: "leave", confirmed: true } );

		showBookToast( result.moved ? result.moved.message.replace( /^Moved to/, "Moved back to" ) : result.problem?.message ?? "The move couldn't be undone. Open the booking to change it." );
		void refreshCourts();
	};

	yes.addEventListener( "click", () => {
		if ( !checkBox.hidden && !conflictsBox.hidden && !conflictsPick.value ) {
			$( "[data-move-conflicts-need]" ).hidden = false;
			document.getElementById( "rtcMoveConflicts" )?.focus();
			return;
		}

		void send( !checkBox.hidden );
	} );

	// A new choice is asked about afresh.
	seriesBox.addEventListener( "change", () => {
		checkBox.hidden = true;
		problemBox.hidden = true;
	} );

	moveRoot.addEventListener( "shown.bs.modal", () => yes.focus() );

	// Cancel, Close or Escape: nothing was saved, so the block goes back.
	moveRoot.addEventListener( "hidden.bs.modal", () => {
		if ( !pending ) return;

		pending = null;
		release();
	} );
}
