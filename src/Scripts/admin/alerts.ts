// A data-auto-dismiss alert closes after 5 seconds, waiting while the pointer or focus is on it.
export function startAutoDismiss(): void {
	document.querySelectorAll( "[data-auto-dismiss]" ).forEach( alert => {
		const close = () => {
			if ( alert.matches( ":hover, :focus-within" ) ) {
				setTimeout( close, 1000 );
			}
			else {
				bootstrap.Alert.getOrCreateInstance( alert ).close();
			}
		};
		setTimeout( close, 5000 );
	} );
}

export function startTooltips(): void {
	document.querySelectorAll( "[data-bs-toggle='tooltip']" ).forEach( tip => bootstrap.Tooltip.getOrCreateInstance( tip ) );
}

export function startPopovers(): void {
	const toggles = [ ...document.querySelectorAll( "[data-bs-toggle='popover']" ) ];
	toggles.forEach( toggle => bootstrap.Popover.getOrCreateInstance( toggle ) );

	const hideOthers = ( target: Node | null ) => toggles.forEach( toggle => {
		const popover = bootstrap.Popover.getInstance( toggle );
		if ( !toggle.contains( target ) && !popover?.tip?.contains( target ) ) {
			popover?.hide();
		}
	} );

	document.addEventListener( "click", e => hideOthers( e.target instanceof Node ? e.target : null ) );
	document.addEventListener( "keydown", e => {
		if ( e.key === "Escape" ) {
			hideOthers( null );
		}
	} );
}
