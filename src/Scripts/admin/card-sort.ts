import { closest, postJson } from "./dom.js";

// A card grid with data-card-sort reorders by dragging a card's [data-drag] grip, or Alt+← / Alt+→ on it, as row-sort.ts does a table's rows.
// Each move posts the shown cards' data-ids in the new order; if that fails the page reloads, showing the saved order and the server's message.
export function startCardSort(): void {
	const announcer = document.createElement( "div" );
	announcer.className = "visually-hidden";
	announcer.setAttribute( "aria-live", "polite" );
	document.body.append( announcer );

	const cardsOf = ( grid: HTMLElement ) => [ ...grid.children ].filter( ( card ): card is HTMLElement => card.matches( "[data-id]" ) );

	let saving = Promise.resolve();
	const save = ( grid: HTMLElement, card: HTMLElement ) => {
		const cards = cardsOf( grid );
		announcer.textContent = `${card.dataset.name} moved to position ${cards.indexOf( card ) + 1} of ${cards.length}.`;
		card.classList.add( "admin-is-arrived" );
		card.addEventListener( "animationend", () => card.classList.remove( "admin-is-arrived" ), { once: true } );
		card.querySelector<HTMLElement>( "[data-drag]" )?.focus( { preventScroll: true } );

		// An empty data-card-sort is a list its form saves, so nothing posts; either way admin:sorted tells the page.
		const url = grid.dataset.cardSort;
		if ( !url ) {
			grid.dispatchEvent( new CustomEvent( "admin:sorted", { bubbles: true } ) );
			return;
		}

		// Quick moves would otherwise race, and an earlier order could be saved last.
		const order = cards.map( c => Number( c.dataset.id ) );
		saving = saving.then( async () => {
			const saved = await postJson( url, order ).then( response => response.ok, () => false );
			if ( !saved ) {
				location.reload();
				return;
			}
			grid.dispatchEvent( new CustomEvent( "admin:sorted", { bubbles: true } ) );
		} );
	};

	// The card floats under the pointer while a placeholder shows where it will land; the order changes only on release.
	const drag = ( grip: HTMLElement, event: PointerEvent ) => {
		const grid = grip.closest<HTMLElement>( "[data-card-sort]" );
		const moved = grip.closest<HTMLElement>( "[data-id]" );
		if ( !grid || !moved || grid.classList.contains( "is-batch" ) ) return;

		event.preventDefault();
		const from = cardsOf( grid ).indexOf( moved );
		const rect = moved.getBoundingClientRect();
		const offsetX = event.clientX - rect.left;
		const offsetY = event.clientY - rect.top;

		const placeholder = document.createElement( "div" );
		placeholder.className = "admin-card-placeholder";
		placeholder.style.height = `${rect.height}px`;
		moved.before( placeholder );

		moved.classList.add( "admin-is-dragging" );
		Object.assign( moved.style, { width: `${rect.width}px`, height: `${rect.height}px`, left: `${rect.left}px`, top: `${rect.top}px` } );
		document.body.classList.add( "admin-dragging" );
		grip.setPointerCapture( event.pointerId );

		let x = event.clientX;
		let y = event.clientY;
		const place = () => {
			moved.style.left = `${x - offsetX}px`;
			moved.style.top = `${y - offsetY}px`;

			const others = cardsOf( grid ).filter( card => card !== moved );
			const over = others.find( card => {
				const box = card.getBoundingClientRect();
				return x >= box.left && x <= box.right && y >= box.top && y <= box.bottom;
			} );

			if ( over ) {
				const box = over.getBoundingClientRect();
				if ( x > box.left + box.width / 2 ) {
					if ( over.nextElementSibling !== placeholder ) over.after( placeholder );
				}
				else if ( over.previousElementSibling !== placeholder ) {
					over.before( placeholder );
				}
				return;
			}

			const last = others.at( -1 );
			const box = last?.getBoundingClientRect();
			if ( last && box && ( y > box.bottom || ( y >= box.top && x > box.right ) ) && last.nextElementSibling !== placeholder ) {
				last.after( placeholder );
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
			x = e.clientX;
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
				placeholder.replaceWith( moved );
			}
			else {
				placeholder.remove();
			}
			moved.classList.remove( "admin-is-dragging" );
			for ( const property of [ "top", "left", "width", "height" ] ) {
				moved.style.removeProperty( property );
			}
			document.body.classList.remove( "admin-dragging" );

			if ( cardsOf( grid ).indexOf( moved ) !== from ) {
				save( grid, moved );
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
		const grip = closest( e.target, "[data-card-sort] [data-drag]" );
		if ( grip && e.button === 0 ) {
			drag( grip, e );
		}
	} );

	document.addEventListener( "keydown", e => {
		const grip = closest( e.target, "[data-card-sort] [data-drag]" );
		if ( !grip || !e.altKey || ( e.key !== "ArrowLeft" && e.key !== "ArrowRight" ) ) return;

		e.preventDefault();
		const grid = grip.closest<HTMLElement>( "[data-card-sort]" );
		const card = grip.closest<HTMLElement>( "[data-id]" );
		if ( !grid || !card || grid.classList.contains( "is-batch" ) ) return;

		const cards = cardsOf( grid );
		const neighbour: HTMLElement | undefined = cards[ cards.indexOf( card ) + ( e.key === "ArrowLeft" ? -1 : 1 ) ];
		if ( !neighbour ) return;

		if ( e.key === "ArrowLeft" ) {
			neighbour.before( card );
		}
		else {
			neighbour.after( card );
		}
		save( grid, card );
	} );
}
