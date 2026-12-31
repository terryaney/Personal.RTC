const GAP = 4;

/** A member's name in a guest's payment menu pops out their Cash, Credit and Charge beside it, one member at a time. */
export function startPayerMenus(): void {
	let open: HTMLElement | null = null;

	const close = (): void => {
		if ( !open ) return;
		open.setAttribute( "aria-expanded", "false" );
		const ways = open.nextElementSibling as HTMLElement;
		if ( ways.matches( ":popover-open" ) ) ways.hidePopover();
		open = null;
	};

	/** Beside the menu, right then left; where neither side fits, under the name. */
	const place = ( payer: HTMLElement, ways: HTMLElement ): void => {
		const width = document.documentElement.clientWidth;
		const height = window.innerHeight;
		const row = payer.getBoundingClientRect();
		const menu = payer.closest( ".dropdown-menu" )!.getBoundingClientRect();
		const own = ways.getBoundingClientRect();
		const right = menu.right + own.width <= width - GAP;
		const left = menu.left - own.width >= GAP;
		const x = right ? menu.right - 1 : left ? menu.left - own.width + 1 : width - own.width - GAP;
		const y = right || left ? row.top : row.bottom;

		ways.style.left = `${ Math.max( GAP, x ) }px`;
		ways.style.top = `${ Math.max( GAP, Math.min( y, height - own.height - GAP ) ) }px`;
	};

	// Capture, so Bootstrap's document handler never sees the click and leaves the menu open.
	document.addEventListener( "click", e => {
		const payer = ( e.target as Element ).closest<HTMLElement>( "[data-payer-ways]" );
		if ( !payer ) return;

		e.stopPropagation();
		e.preventDefault();

		const again = open === payer;
		close();
		if ( again ) return;

		const ways = payer.nextElementSibling as HTMLElement;
		ways.showPopover();
		place( payer, ways );
		payer.setAttribute( "aria-expanded", "true" );
		open = payer;
		if ( e.detail === 0 ) ways.querySelector<HTMLElement>( ".dropdown-item" )?.focus();
	}, true );

	document.addEventListener( "hide.bs.dropdown", close );
	window.addEventListener( "resize", close );
	document.addEventListener( "scroll", e => {
		if ( open && !open.nextElementSibling!.contains( e.target as Node ) ) close();
	}, true );
}
