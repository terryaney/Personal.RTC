const interval = 10_000;
const reducedMotion = window.matchMedia( "(prefers-reduced-motion: reduce)" );
const chevron = "<svg viewBox=\"0 0 16 16\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2.6\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\"><path d=\"M6 3l5 5-5 5\"/></svg>";

// A .rtc-announce strip with several lines shows one at a time, starting with the first, with a Next chevron at its right that moves
// to the next line. With motion on, it also fades to the next every 10 seconds, pausing while the pointer or focus is on it; with
// reduced motion, lines change only on Next, without the fade. Without this script, every line shows.
export function startBanners( root: ParentNode = document ): void {
	for ( const strip of root.querySelectorAll<HTMLElement>( ".rtc-announce" ) ) {
		const lines = [ ...strip.querySelectorAll<HTMLElement>( ":scope > .rtc-announce-line" ) ];
		if ( lines.length < 2 ) continue;

		strip.classList.add( "rtc-announce-rotating" );

		let shown = 0;
		let paused = false;
		let timer = 0;

		lines[ 0 ].classList.add( "rtc-is-shown" );

		const next = document.createElement( "button" );
		next.type = "button";
		next.className = "rtc-announce-next";
		next.title = "Next";
		next.setAttribute( "aria-label", `Next (${lines.length} in all)` );
		next.innerHTML = chevron;
		strip.append( next );

		const advance = (): void => {
			lines[ shown ].classList.remove( "rtc-is-shown" );
			shown = ( shown + 1 ) % lines.length;
			lines[ shown ].classList.add( "rtc-is-shown" );
		};

		const start = (): void => {
			window.clearInterval( timer );
			if ( reducedMotion.matches ) return;

			timer = window.setInterval( () => {
				// The admin preview replaces its strip on every re-render.
				if ( !strip.isConnected ) {
					window.clearInterval( timer );
					return;
				}

				if ( !paused ) advance();
			}, interval );
		};

		next.addEventListener( "click", () => {
			advance();
			start();
		} );

		strip.addEventListener( "pointerenter", () => paused = true );
		strip.addEventListener( "pointerleave", () => paused = strip.contains( document.activeElement ) );
		strip.addEventListener( "focusin", () => paused = true );
		strip.addEventListener( "focusout", () => paused = strip.matches( ":hover" ) );
		reducedMotion.addEventListener( "change", start );

		start();
	}
}
