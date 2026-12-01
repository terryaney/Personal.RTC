const Shown = 2;
const phone = window.matchMedia( "(max-width: 575.98px)" );
const still = window.matchMedia( "(prefers-reduced-motion: reduce)" );

const cut = ( block: HTMLElement, left: number, right: number ): void => {
	block.classList.toggle( "is-cut-l", left > 0 );
	block.classList.toggle( "is-cut-r", right > 0 );
	block.style.setProperty( "--cut-l", String( left ) );
	block.style.setProperty( "--cut-r", String( right ) );
};

// The first court shown lives on the pager's parent, which the Refresh redraw keeps.
const place = ( pager: HTMLElement, smooth: boolean ): void => {
	const holder = pager.parentElement!;
	const wrap = holder.querySelector<HTMLElement>( ".rtc-courts-wrap" );
	const heads = [ ...holder.querySelectorAll<HTMLElement>( ".rtc-cg-head[data-court]" ) ];
	const blocks = holder.querySelectorAll<HTMLElement>( ".rtc-bk" );
	if ( !wrap || heads.length === 0 ) return;

	if ( !phone.matches ) {
		blocks.forEach( b => cut( b, 0, 0 ) );
		return;
	}

	const first = Math.min( Math.max( Number( holder.dataset.courtFirst ?? 0 ), 0 ), Math.max( heads.length - Shown, 0 ) );
	const last = Math.min( first + Shown, heads.length );
	holder.dataset.courtFirst = String( first );

	wrap.scrollTo( { left: heads[ first ].offsetLeft - heads[ 0 ].offsetLeft, behavior: smooth && !still.matches ? "smooth" : "auto" } );

	const shown = pager.querySelector<HTMLElement>( "[data-court-shown]" );
	if ( shown ) shown.textContent = `Courts ${ heads[ first ].dataset.court }-${ heads[ last - 1 ].dataset.court }`;
	pager.querySelector<HTMLButtonElement>( "[data-court-step='-1']" )!.disabled = first === 0;
	pager.querySelector<HTMLButtonElement>( "[data-court-step='1']" )!.disabled = last === heads.length;

	blocks.forEach( b => {
		const start = Number( b.style.gridColumnStart ) - 2;
		const end = Number( b.style.gridColumnEnd ) - 2;
		const onScreen = start < last && end > first;

		cut( b, onScreen ? Math.max( first - start, 0 ) : 0, onScreen ? Math.max( end - last, 0 ) : 0 );
	} );
};

export function placeCourts( scope: ParentNode ): void {
	scope.querySelectorAll<HTMLElement>( "[data-court-pager]" ).forEach( p => place( p, false ) );
}

const step = ( pager: HTMLElement, by: number ): void => {
	const holder = pager.parentElement!;
	holder.dataset.courtFirst = String( Number( holder.dataset.courtFirst ?? 0 ) + Shown * by );
	place( pager, true );
};

export function startCourtPager(): void {
	document.addEventListener( "click", e => {
		const button = ( e.target as Element ).closest<HTMLButtonElement>( "[data-court-step]" );
		const pager = button?.closest<HTMLElement>( "[data-court-pager]" );
		if ( button && pager ) step( pager, Number( button.dataset.courtStep ) );
	} );

	let swipe: { x: number; y: number; pager: HTMLElement } | null = null;

	document.addEventListener( "touchstart", e => {
		const wrap = ( e.target as Element ).closest<HTMLElement>( ".rtc-courts-wrap" );
		const pager = wrap?.parentElement?.querySelector<HTMLElement>( ":scope > [data-court-pager]" );
		const touch = e.touches[ 0 ];

		swipe = phone.matches && pager && e.touches.length === 1 ? { x: touch.clientX, y: touch.clientY, pager } : null;
	}, { passive: true } );

	let weekSwipe: { x: number; y: number; nav: HTMLElement } | null = null;

	document.addEventListener( "touchstart", e => {
		const nav = ( e.target as Element ).closest<HTMLElement>( ".rtc-weekpick" )?.closest<HTMLElement>( ".rtc-weeknav" );
		const touch = e.touches[ 0 ];

		weekSwipe = nav && e.touches.length === 1 ? { x: touch.clientX, y: touch.clientY, nav } : null;
	}, { passive: true } );

	document.addEventListener( "touchend", e => {
		if ( !weekSwipe ) return;

		const touch = e.changedTouches[ 0 ];
		const dx = touch.clientX - weekSwipe.x;
		const dy = touch.clientY - weekSwipe.y;
		const nav = weekSwipe.nav;
		weekSwipe = null;

		if ( Math.abs( dx ) >= 50 && Math.abs( dx ) > Math.abs( dy ) * 1.5 ) nav.querySelector<HTMLAnchorElement>( `[data-week-step='${ dx < 0 ? 1 : -1 }']` )?.click();
	}, { passive: true } );

	document.querySelectorAll( ".rtc-weeknav [data-bs-toggle='tooltip']" ).forEach( tip => bootstrap.Tooltip.getOrCreateInstance( tip ) );

	document.addEventListener( "touchend", e => {
		if ( !swipe ) return;

		const touch = e.changedTouches[ 0 ];
		const dx = touch.clientX - swipe.x;
		const dy = touch.clientY - swipe.y;
		const pager = swipe.pager;
		swipe = null;

		if ( pager.parentElement?.dataset.courtNoSwipe ) return;
		if ( Math.abs( dx ) >= 50 && Math.abs( dx ) > Math.abs( dy ) * 1.5 ) step( pager, dx < 0 ? 1 : -1 );
	}, { passive: true } );

	const all = (): void => placeCourts( document );
	all();
	phone.addEventListener( "change", all );
	window.addEventListener( "resize", all );
}
