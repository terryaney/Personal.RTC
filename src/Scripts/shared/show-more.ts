// A [data-show-less] button (UpdateText's Show More) closes its details, scrolls its card's top into view and focuses its Show More again.
export function startShowLess(): void {
	document.addEventListener( "click", e => {
		const button = e.target instanceof Element ? e.target.closest( "[data-show-less]" ) : null;
		const details = button?.closest( "details" );
		if ( !details ) return;

		details.open = false;
		( details.closest( "article" ) ?? details ).scrollIntoView( { block: "start", behavior: "instant" } );
		details.querySelector( "summary" )?.focus( { preventScroll: true } );
	} );
}
