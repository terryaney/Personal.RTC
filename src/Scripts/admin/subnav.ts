// The page bar stays on one line: when its title would be cut short, the buttons drop their labels to make room.
export function startSubnavFit(): void {
	const bar = document.querySelector<HTMLElement>( "[data-subnav]" );
	const title = bar?.querySelector<HTMLElement>( "[data-page-title]" );
	const nav = bar?.parentElement;
	if ( !bar || !title || !nav ) return;

	const fit = () => {
		nav.classList.remove( "is-compact" );
		if ( title.scrollWidth > title.clientWidth || bar.scrollWidth > bar.clientWidth + 1 ) nav.classList.add( "is-compact" );
	};

	// Only a width change refits; fit() itself changes the bar's height, which would otherwise call it again.
	let width = -1;
	new ResizeObserver( () => {
		if ( bar.clientWidth === width ) return;
		width = bar.clientWidth;
		fit();
	} ).observe( bar );

	document.addEventListener( "rtc:page-title", fit );
}
