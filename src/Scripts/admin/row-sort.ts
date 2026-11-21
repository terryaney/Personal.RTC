import { closest, postJson } from "./dom.js";

// A tbody with data-sort-url reorders by dragging a row's [data-drag] grip, or Alt+↑ / Alt+↓ on it (modelled on KCC Settings).
// Each move posts every row's data-id in the new order; if that fails the page reloads, showing the saved order and the server's message.
export function startRowSort(): void {
	const announcer = document.createElement( "div" );
	announcer.className = "visually-hidden";
	announcer.setAttribute( "aria-live", "polite" );
	document.body.append( announcer );

	const rowsOf = ( body: HTMLElement ) => [ ...body.children ].filter( ( row ): row is HTMLTableRowElement => row.matches( "tr[data-id]" ) );

	const save = async ( body: HTMLElement, row: HTMLTableRowElement ) => {
		const rows = rowsOf( body );
		announcer.textContent = `${row.dataset.name} moved to position ${rows.indexOf( row ) + 1} of ${rows.length}.`;
		row.classList.add( "admin-is-arrived" );
		row.addEventListener( "animationend", () => row.classList.remove( "admin-is-arrived" ), { once: true } );
		row.querySelector<HTMLElement>( "[data-drag]" )?.focus( { preventScroll: true } );

		const saved = await postJson( body.dataset.sortUrl ?? "", rows.map( r => Number( r.dataset.id ) ) )
			.then( response => response.ok, () => false );

		if ( !saved ) {
			location.reload();
			return;
		}

		body.dispatchEvent( new CustomEvent( "admin:sorted", { bubbles: true } ) );
	};

	// The row floats under the pointer while a placeholder shows where it will land; the order changes only on release.
	const drag = ( grip: HTMLElement, event: PointerEvent ) => {
		const body = grip.closest( "tbody" );
		const moved = grip.closest( "tr" );
		if ( !body || !moved ) return;

		const from = rowsOf( body ).indexOf( moved );
		const others = () => rowsOf( body ).filter( row => row !== moved );
		event.preventDefault();

		const rect = moved.getBoundingClientRect();
		const offset = event.clientY - rect.top;
		const isTableRow = getComputedStyle( moved ).display === "table-row";
		const widths = [ ...moved.cells ].map( cell => cell.getBoundingClientRect().width );

		const placeholder = document.createElement( "tr" );
		placeholder.className = "admin-drag-placeholder";
		placeholder.innerHTML = `<td colspan="${moved.cells.length}"></td>`;
		placeholder.cells[ 0 ].style.height = `${rect.height}px`;
		moved.before( placeholder );

		moved.classList.add( "admin-is-dragging" );
		Object.assign( moved.style, { width: `${rect.width}px`, left: `${rect.left}px`, top: `${rect.top}px` } );
		// A fixed table row loses its column widths, so its cells keep the ones they had.
		if ( isTableRow ) {
			moved.style.display = "table";
			[ ...moved.cells ].forEach( ( cell, i ) => { cell.style.width = `${widths[ i ]}px`; } );
		}
		document.body.classList.add( "admin-dragging" );
		grip.setPointerCapture( event.pointerId );

		let y = event.clientY;
		const place = () => {
			moved.style.top = `${y - offset}px`;
			const next = others().find( row => {
				const box = row.getBoundingClientRect();
				return y < box.top + box.height / 2;
			} );
			if ( !next ) {
				( others().at( -1 ) ?? moved ).after( placeholder );
			}
			else if ( placeholder.nextElementSibling !== next ) {
				next.before( placeholder );
			}
		};

		let frame = 0;
		const autoScroll = () => {
			const top = ( document.querySelector( "header" )?.getBoundingClientRect().bottom ?? 0 ) + 24;
			const bottom = innerHeight - 24;
			const speed = y < top ? -Math.min( 18, ( top - y ) / 3 + 3 ) : y > bottom ? Math.min( 18, ( y - bottom ) / 3 + 3 ) : 0;
			if ( speed ) {
				window.scrollBy( { top: speed, behavior: "instant" } );
				place();
			}
			frame = requestAnimationFrame( autoScroll );
		};
		frame = requestAnimationFrame( autoScroll );

		const pointerMove = ( e: PointerEvent ) => {
			y = e.clientY;
			place();
		};

		const finish = ( commit: boolean ) => {
			cancelAnimationFrame( frame );
			grip.removeEventListener( "pointermove", pointerMove );
			grip.removeEventListener( "pointerup", up );
			grip.removeEventListener( "pointercancel", cancel );
			grip.removeEventListener( "keydown", escape );
			if ( grip.hasPointerCapture( event.pointerId ) ) {
				grip.releasePointerCapture( event.pointerId );
			}

			if ( commit ) {
				placeholder.before( moved );
			}
			placeholder.remove();
			moved.classList.remove( "admin-is-dragging" );
			for ( const property of [ "top", "left", "width", "display" ] ) {
				moved.style.removeProperty( property );
			}
			[ ...moved.cells ].forEach( cell => cell.style.removeProperty( "width" ) );
			document.body.classList.remove( "admin-dragging" );

			if ( rowsOf( body ).indexOf( moved ) !== from ) {
				save( body, moved );
			}
			else {
				grip.focus( { preventScroll: true } );
			}
		};

		const up = () => finish( true );
		const cancel = () => finish( false );
		const escape = ( e: KeyboardEvent ) => {
			if ( e.key === "Escape" ) {
				e.preventDefault();
				finish( false );
			}
		};

		grip.addEventListener( "pointermove", pointerMove );
		grip.addEventListener( "pointerup", up );
		grip.addEventListener( "pointercancel", cancel );
		grip.addEventListener( "keydown", escape );
	};

	document.addEventListener( "pointerdown", e => {
		const grip = closest( e.target, "[data-sort-url] [data-drag]" );
		if ( grip && e.button === 0 ) {
			drag( grip, e );
		}
	} );

	document.addEventListener( "keydown", e => {
		const grip = closest( e.target, "[data-sort-url] [data-drag]" );
		if ( !grip || !e.altKey || ( e.key !== "ArrowUp" && e.key !== "ArrowDown" ) ) return;

		e.preventDefault();
		const body = grip.closest( "tbody" );
		const row = grip.closest( "tr" );
		if ( !body || !row ) return;

		const rows = rowsOf( body );
		const neighbour: HTMLTableRowElement | undefined = rows[ rows.indexOf( row ) + ( e.key === "ArrowUp" ? -1 : 1 ) ];
		if ( !neighbour ) return;

		if ( e.key === "ArrowUp" ) {
			neighbour.before( row );
		}
		else {
			neighbour.after( row );
		}
		save( body, row );
	} );
}
