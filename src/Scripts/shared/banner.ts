const interval = 30_000;
const reducedMotion = window.matchMedia( "(prefers-reduced-motion: reduce)" );

// A .rtc-announce strip with several lines shows one at a time, fading to the next every 30 seconds and pausing
// while the pointer or focus is on it. With reduced motion, or without this script, every line shows.
export function startBanners( root: ParentNode = document ): void {
	if ( reducedMotion.matches ) return;

	for ( const strip of root.querySelectorAll<HTMLElement>( ".rtc-announce" ) ) {
		const lines = [ ...strip.querySelectorAll<HTMLElement>( ":scope > .rtc-announce-line" ) ];
		if ( lines.length < 2 ) continue;

		let shown = 0;
		let paused = false;

		strip.classList.add( "rtc-announce-rotating" );
		lines[ 0 ].classList.add( "rtc-is-shown" );

		strip.addEventListener( "pointerenter", () => paused = true );
		strip.addEventListener( "pointerleave", () => paused = strip.contains( document.activeElement ) );
		strip.addEventListener( "focusin", () => paused = true );
		strip.addEventListener( "focusout", () => paused = strip.matches( ":hover" ) );

		const timer = setInterval( () => {
			// The admin preview replaces its strip on every re-render.
			if ( !strip.isConnected ) {
				clearInterval( timer );
				return;
			}

			if ( paused ) return;

			lines[ shown ].classList.remove( "rtc-is-shown" );
			shown = ( shown + 1 ) % lines.length;
			lines[ shown ].classList.add( "rtc-is-shown" );
		}, interval );
	}
}
