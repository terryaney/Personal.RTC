export function startEventLists(): void {
	document.querySelectorAll<HTMLElement>( "[data-event-list]" ).forEach( list => {
		const picks = [ ...list.querySelectorAll<HTMLButtonElement>( "[data-event-pick]" ) ];

		list.addEventListener( "click", event => {
			const pick = ( event.target as Element ).closest<HTMLButtonElement>( "[data-event-pick]" );
			if ( !pick || pick.getAttribute( "aria-disabled" ) === "true" ) return;

			picks.forEach( p => {
				const on = p === pick;
				p.classList.toggle( "is-on", on );

				if ( on ) {
					p.setAttribute( "aria-current", "true" );
				}
				else {
					p.removeAttribute( "aria-current" );
				}

				const pane = document.getElementById( p.getAttribute( "aria-controls" ) ?? "" );
				if ( pane ) pane.hidden = !on;
			} );
		} );
	} );
}
