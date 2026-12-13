/** This Week at RTC's ‹ ›: both weeks are on the page, so a click only swaps which one shows. */
export function startWeekPick(): void {
	document.querySelectorAll<HTMLElement>( "[data-week-pick]" ).forEach( section => {
		section.addEventListener( "click", event => {
			const go = ( event.target as Element ).closest<HTMLElement>( "[data-week-go]" );
			if ( !go ) return;

			const week = go.dataset.weekGo;
			section.querySelectorAll<HTMLElement>( "[data-week]" ).forEach( el => { el.hidden = el.dataset.week !== week; } );
			section.querySelector<HTMLElement>( `[data-week-go]:not([hidden])` )?.focus();
		} );
	} );
}
