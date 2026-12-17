import { clock } from "./court-drag.js";
import { courtEnd, courtPage, courtStart, shiftCourts } from "./court-pager.js";

const Step = 30;
const Edge = 48;
const Scroll = 12;
const PageDelay = 400;

/** Open half hours being dragged over on the Full Schedule; columns and rows count from 0. */
interface Select {
	grid: HTMLElement;
	holder: HTMLElement;
	ghost: HTMLElement;
	courts: number[];
	opens: number;
	rows: number;
	earliest: number | null;
	busy: Set<string>;
	c0: number;
	r0: number;
	c: number;
	r: number;
	ok: boolean;
	x: number;
	y: number;
}

const phone = window.matchMedia( "(max-width: 575.98px)" );

const cellAt = ( grid: HTMLElement, x: number, y: number ): { c: number; r: number } => {
	const first = grid.querySelector<HTMLElement>( ".rtc-cg-cell:not([hidden])" )!.getBoundingClientRect();

	return { c: courtPage( grid ).first + Math.floor( ( x - first.left ) / first.width ), r: Math.floor( ( y - first.top ) / first.height ) };
};

const busyCells = ( grid: HTMLElement ): Set<string> => {
	const busy = new Set<string>();

	grid.querySelectorAll<HTMLElement>( ".rtc-bk" ).forEach( b => {
		for ( let c = courtStart( b ); c < courtEnd( b ); c++ ) {
			for ( let r = Number( b.style.gridRowStart ) - 2; r < Number( b.style.gridRowEnd ) - 2; r++ ) busy.add( `${ c },${ r }` );
		}
	} );

	return busy;
};

const span = ( s: Select ) => ( { c1: Math.min( s.c0, s.c ), c2: Math.max( s.c0, s.c ), r1: Math.min( s.r0, s.r ), r2: Math.max( s.r0, s.r ) } );

/** Desktop only: dragging from an open half hour on the Full Schedule picks side-by-side courts and a time, and `open` books them. */
export function startCourtSelect( open: ( courts: number[], start: number, minutes: number ) => void ): void {
	let press: { cell: HTMLElement; x: number; y: number } | null = null;
	let select: Select | null = null;
	let suppressClick = false;
	let nextPageAt = 0;

	const update = ( s: Select ): void => {
		const at = cellAt( s.grid, s.x, s.y );
		const { first, count } = courtPage( s.grid );
		s.c = Math.min( Math.max( at.c, first ), first + count - 1 );
		s.r = Math.min( Math.max( at.r, 0 ), s.rows - 1 );

		const { c1, c2, r1, r2 } = span( s );
		let ok = s.earliest === null || s.opens + r1 * Step >= s.earliest;
		for ( let c = c1; ok && c <= c2; c++ ) {
			for ( let r = r1; ok && r <= r2; r++ ) if ( s.busy.has( `${ c },${ r }` ) ) ok = false;
		}
		s.ok = ok;

		const courts = c1 === c2 ? `Court ${ s.courts[ c1 ] }` : `Courts ${ s.courts[ c1 ] }-${ s.courts[ c2 ] }`;
		s.ghost.style.setProperty( "--court-start", String( c1 + 2 ) );
		s.ghost.style.setProperty( "--court-end", String( c2 + 3 ) );
		s.ghost.style.gridRow = `${ r1 + 2 } / ${ r2 + 3 }`;
		s.ghost.classList.toggle( "is-bad", !ok );
		s.ghost.textContent = `${ courts }, ${ clock( s.opens + r1 * Step ) }-${ clock( s.opens + ( r2 + 1 ) * Step ) }`;
	};

	const autoScroll = (): void => {
		if ( !select ) return;

		const s = select;
		let moved = false;

		if ( s.y < Edge ) { window.scrollBy( 0, -Scroll ); moved = true; }
		else if ( s.y > window.innerHeight - Edge ) { window.scrollBy( 0, Scroll ); moved = true; }

		const now = performance.now();
		if ( now >= nextPageAt ) {
			const box = s.grid.getBoundingClientRect();
			const step = s.x < box.left + Edge ? -1 : s.x > box.right - Edge ? 1 : 0;
			if ( step ) {
				nextPageAt = now + PageDelay;
				moved = shiftCourts( s.holder, step ) || moved;
			}
		}

		if ( moved ) update( s );
		requestAnimationFrame( autoScroll );
	};

	const begin = ( cell: HTMLElement, x: number, y: number ): Select | null => {
		const grid = cell.closest<HTMLElement>( ".rtc-court-grid" );
		const holder = cell.closest<HTMLElement>( "[data-court-schedule]" );
		if ( !grid || !holder ) return null;

		const at = cellAt( grid, x, y );
		const ghost = document.createElement( "div" );
		ghost.className = "rtc-bk-ghost";
		ghost.setAttribute( "aria-hidden", "true" );
		grid.append( ghost );

		const s: Select = {
			grid, holder, ghost,
			courts: [ ...grid.querySelectorAll<HTMLElement>( ".rtc-cg-head[data-court]" ) ].map( h => Number( h.dataset.court ) ),
			opens: Number( grid.dataset.opens ),
			rows: Number( grid.style.getPropertyValue( "--rows" ) ),
			earliest: grid.dataset.earliest ? Number( grid.dataset.earliest ) : null,
			busy: busyCells( grid ),
			c0: at.c, r0: at.r, c: at.c, r: at.r, ok: true, x, y
		};

		holder.dataset.courtDrag = "true";
		document.body.classList.add( "rtc-selecting" );
		select = s;
		nextPageAt = performance.now() + PageDelay;
		requestAnimationFrame( autoScroll );

		return s;
	};

	/** @param drop False on Escape or a cancelled pointer. */
	const end = ( drop: boolean ): void => {
		const s = select;
		select = null;
		if ( !s ) return;

		s.ghost.remove();
		delete s.holder.dataset.courtDrag;
		document.body.classList.remove( "rtc-selecting" );
		suppressClick = true;
		setTimeout( () => { suppressClick = false; }, 0 );

		if ( !drop || !s.ok ) return;

		const { c1, c2, r1, r2 } = span( s );
		open( s.courts.slice( c1, c2 + 1 ), s.opens + r1 * Step, ( r2 - r1 + 1 ) * Step );
	};

	document.addEventListener( "pointerdown", e => {
		const cell = ( e.target as Element ).closest<HTMLElement>( "[data-bookable=true] .rtc-cg-cell[data-start]" );
		if ( !cell || select || phone.matches || e.pointerType !== "mouse" || e.button !== 0 ) return;

		e.preventDefault();
		press = { cell, x: e.clientX, y: e.clientY };
	} );

	document.addEventListener( "pointermove", e => {
		if ( select ) {
			select.x = e.clientX;
			select.y = e.clientY;
			update( select );
			return;
		}

		if ( !press ) return;

		// Moving within the half hour pressed is still a click.
		const grid = press.cell.closest<HTMLElement>( ".rtc-court-grid" );
		if ( !grid ) return;
		const from = cellAt( grid, press.x, press.y );
		const to = cellAt( grid, e.clientX, e.clientY );
		if ( from.c === to.c && from.r === to.r ) return;

		const { cell, x, y } = press;
		press = null;
		const started = begin( cell, x, y );

		if ( started ) {
			started.x = e.clientX;
			started.y = e.clientY;
			update( started );
		}
	} );

	const letGo = ( drop: boolean ): void => {
		press = null;
		end( drop );
	};

	document.addEventListener( "pointerup", () => letGo( true ) );
	document.addEventListener( "pointercancel", () => letGo( false ) );
	document.addEventListener( "keydown", e => { if ( e.key === "Escape" && select ) letGo( false ); } );

	// Letting go over an open half hour would open the dialog for it too.
	document.addEventListener( "click", e => {
		if ( !suppressClick ) return;

		suppressClick = false;
		e.preventDefault();
		e.stopPropagation();
	}, true );
}
