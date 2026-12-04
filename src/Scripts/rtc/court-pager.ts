const Shown = 2;
const phone = window.matchMedia( "(max-width: 575.98px)" );

export const courtStart = ( el: HTMLElement ): number => Number( el.style.getPropertyValue( "--court-start" ) ) - 2;
export const courtEnd = ( el: HTMLElement ): number => Number( el.style.getPropertyValue( "--court-end" ) ) - 2;
export const courtPage = ( grid: HTMLElement ) => ( {
	first: Number( grid.style.getPropertyValue( "--court-first" ) ),
	count: Number( grid.style.getPropertyValue( "--courts-shown" ) || grid.style.getPropertyValue( "--courts" ) )
} );

// The first court shown lives on the pager's parent, which the Refresh redraw keeps.
const place = ( pager: HTMLElement ): void => {
	const holder = pager.parentElement!;
	const grid = holder.querySelector<HTMLElement>( ".rtc-court-grid" );
	if ( !grid ) return;
	const heads = [ ...grid.querySelectorAll<HTMLElement>( ".rtc-cg-head[data-court]" ) ];
	if ( heads.length === 0 ) return;
	const timeWidth = grid.firstElementChild!.getBoundingClientRect().width;
	const rem = parseFloat( getComputedStyle( document.documentElement ).fontSize );
	const min = Number( getComputedStyle( grid ).getPropertyValue( "--court-min" ) ) * rem;
	const count = Math.min( heads.length, phone.matches ? Shown : Math.max( Shown, Math.floor( ( grid.clientWidth - timeWidth ) / min ) ) );
	const first = Math.min( Math.max( Number( holder.dataset.courtFirst ?? 0 ), 0 ), heads.length - count );
	const last = first + count;
	holder.dataset.courtFirst = String( first );
	grid.style.setProperty( "--courts-shown", String( count ) );
	grid.style.setProperty( "--court-first", String( first ) );
	pager.hidden = count === heads.length;
	grid.querySelectorAll<HTMLElement>( ".rtc-cg-head[data-court], .rtc-cg-cell" ).forEach( el => {
		const court = courtStart( el );
		el.hidden = court < first || court >= last;
	} );
	grid.querySelectorAll<HTMLElement>( ".rtc-bk" ).forEach( block => {
		const start = courtStart( block );
		const end = courtEnd( block );
		block.hidden = start >= last || end <= first;
		block.classList.toggle( "is-cut-l", start < first );
		block.classList.toggle( "is-cut-r", end > last );
	} );

	const shown = pager.querySelector<HTMLElement>( "[data-court-shown]" );
	if ( shown ) shown.textContent = `Courts ${ heads[ first ].dataset.court }-${ heads[ last - 1 ].dataset.court }`;
	pager.querySelector<HTMLButtonElement>( "[data-court-step='-1']" )!.disabled = first === 0;
	pager.querySelector<HTMLButtonElement>( "[data-court-step='1']" )!.disabled = last === heads.length;
};

export function placeCourts( scope: ParentNode ): void {
	scope.querySelectorAll<HTMLElement>( "[data-court-pager]" ).forEach( place );
}

export function shiftCourts( holder: HTMLElement, by: number ): boolean {
	const pager = holder.querySelector<HTMLElement>( "[data-court-pager]:not([hidden])" );
	if ( !pager ) return false;
	const first = Number( holder.dataset.courtFirst );
	holder.dataset.courtFirst = String( first + by );
	place( pager );
	return first !== Number( holder.dataset.courtFirst );
}

const step = ( pager: HTMLElement, by: number ): void => {
	const holder = pager.parentElement!;
	const grid = holder.querySelector<HTMLElement>( ".rtc-court-grid" );
	if ( grid ) shiftCourts( holder, courtPage( grid ).count * by );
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

		swipe = pager && !pager.hidden && e.touches.length === 1 ? { x: touch.clientX, y: touch.clientY, pager } : null;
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
