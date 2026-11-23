import { closest, postJson } from "./dom.js";

// A tbody with data-sort-url reorders by dragging a row's [data-drag] grip, or Alt+↑ / Alt+↓ on it (modelled on KCC Settings).
// Each move posts every row's data-id in the new order; if that fails the page reloads, showing the saved order and the server's message.
export function startRowSort(): void {
	const announcer = document.createElement( "div" );
	announcer.className = "visually-hidden";
	announcer.setAttribute( "aria-live", "polite" );
	document.body.append( announcer );

	const rowsOf = ( body: HTMLElement ) => [ ...body.children ].filter( ( row ): row is HTMLTableRowElement => row.matches( "tr[data-id]" ) );

	// A tr[data-row-follows] (a program's callout) belongs to the row before it and moves with it.
	const followerOf = ( row: Element ) => row.nextElementSibling?.matches( "tr[data-row-follows]" ) ? row.nextElementSibling as HTMLTableRowElement : null;
	const tail = ( row: Element ) => followerOf( row ) ?? row;

	const save = async ( body: HTMLElement, row: HTMLTableRowElement ) => {
		const rows = rowsOf( body );
		announcer.textContent = `${row.dataset.name} moved to position ${rows.indexOf( row ) + 1} of ${rows.length}.`;
		row.classList.add( "admin-is-arrived" );
		row.addEventListener( "animationend", () => row.classList.remove( "admin-is-arrived" ), { once: true } );
		row.querySelector<HTMLElement>( "[data-drag]" )?.focus( { preventScroll: true } );

		// An empty data-sort-url reorders rows staged in a form, saved with it.
		const saved = !body.dataset.sortUrl || await postJson( body.dataset.sortUrl, rows.map( r => Number( r.dataset.id ) ) )
			.then( response => response.ok, () => false );

		if ( !saved ) {
			location.reload();
			return;
		}

		body.dispatchEvent( new CustomEvent( "admin:sorted", { bubbles: true } ) );
	};

	// The row stays where it was until the move is confirmed; the page then reloads with it in its new group.
	const confirmMove = ( url: string, row: HTMLTableRowElement, from: HTMLElement, to: HTMLElement, order: HTMLTableRowElement[] ) => {
		const form = document.createElement( "form" );
		form.method = "post";
		form.action = url;
		form.hidden = true;

		const add = ( name: string, value: string ) => {
			const input = document.createElement( "input" );
			input.type = "hidden";
			input.name = name;
			input.value = value;
			form.append( input );
		};
		add( "__RequestVerificationToken", document.querySelector<HTMLInputElement>( "input[name='__RequestVerificationToken']" )?.value ?? "" );
		add( "id", row.dataset.id ?? "" );
		add( "group", to.dataset.sortGroup ?? "" );
		order.forEach( r => add( "ids", r.dataset.id ?? "" ) );

		form.dataset.confirm = `Move ${row.dataset.name} from ${from.dataset.sortGroupName ?? from.dataset.sortGroup} to ${to.dataset.sortGroupName ?? to.dataset.sortGroup}?`;
		form.dataset.confirmTitle = "Move to Another Group?";
		form.dataset.confirmButton = "Move";
		document.body.append( form );
		form.requestSubmit();
	};

	// The row floats under the pointer while a placeholder shows where it will land; the order changes only on release.
	const drag = ( grip: HTMLElement, event: PointerEvent ) => {
		const body = grip.closest( "tbody" );
		const moved = grip.closest( "tr" );
		if ( !body || !moved ) return;

		// A table with data-sort-move lets a row land in another of its tbody[data-sort-group]s, which posts a confirmed move there.
		const table = body.closest( "table" );
		const moveUrl = table?.dataset.sortMove;
		const bodies = moveUrl && table ? [ ...table.querySelectorAll<HTMLElement>( "tbody[data-sort-group]" ) ] : [ body ];
		const from = rowsOf( body ).indexOf( moved );
		const follower = followerOf( moved );
		const others = () => bodies.flatMap( rowsOf ).filter( row => row !== moved );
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
		if ( follower ) {
			follower.hidden = true;
		}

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
			const rows = others();
			const previous = next ? rows[ rows.indexOf( next ) - 1 ] : undefined;
			const heading = next?.parentElement?.querySelector( "tr.admin-group-row" );

			if ( !next ) {
				tail( rows.at( -1 ) ?? moved ).after( placeholder );
			}
			// Above the next group's heading, the row lands at the end of the group before it.
			else if ( previous && heading && previous.parentElement !== next.parentElement && y < heading.getBoundingClientRect().bottom ) {
				if ( placeholder.previousElementSibling !== tail( previous ) ) {
					tail( previous ).after( placeholder );
				}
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

			const target = placeholder.parentElement;
			const moving = commit && !!moveUrl && !!target && target !== body;
			const order = moving ? [ ...target.children ].flatMap( row => row === placeholder ? [ moved ] : row !== moved && row.matches( "tr[data-id]" ) ? [ row as HTMLTableRowElement ] : [] ) : [];

			if ( commit && !moving ) {
				placeholder.before( moved );
			}
			placeholder.remove();
			if ( follower ) {
				moved.after( follower );
				follower.hidden = false;
			}
			moved.classList.remove( "admin-is-dragging" );
			for ( const property of [ "top", "left", "width", "display" ] ) {
				moved.style.removeProperty( property );
			}
			[ ...moved.cells ].forEach( cell => cell.style.removeProperty( "width" ) );
			document.body.classList.remove( "admin-dragging" );

			if ( moving ) {
				confirmMove( moveUrl!, moved, body, target as HTMLElement, order );
			}
			else if ( rowsOf( body ).indexOf( moved ) !== from ) {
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

		const follower = followerOf( row );
		if ( e.key === "ArrowUp" ) {
			neighbour.before( row );
		}
		else {
			tail( neighbour ).after( row );
		}
		if ( follower ) {
			row.after( follower );
		}
		save( body, row );
	} );
}
