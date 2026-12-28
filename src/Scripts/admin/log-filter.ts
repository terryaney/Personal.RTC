/** What the filter's fields would send. */
export const filterState = ( filter: HTMLFormElement ) =>
	new URLSearchParams( [ ...new FormData( filter ) ].map( ( [ name, value ] ) => [ name, String( value ) ] ) ).toString();

/** A staff log's filter. The server's address for what it just showed replaces the page's own, so a refresh, an edit or Back lists the same rows until Show runs again. */
export function startLogFilter(): void {
	const filter = document.querySelector<HTMLFormElement>( "[data-log-filter]" );
	if ( !filter ) return;

	history.replaceState( history.state, "", filter.dataset.logFilter! );

	const period = filter.querySelector<HTMLSelectElement>( "[data-filter-period]" )!;
	const show = filter.querySelector<HTMLButtonElement>( "[data-filter-show]" )!;
	const shown = filterState( filter );
	const draw = () => {
		filter.querySelectorAll<HTMLElement>( "[data-filter-custom]" ).forEach( box => {
			box.hidden = period.value !== "custom";
			box.querySelectorAll<HTMLInputElement | HTMLButtonElement>( "input, button" ).forEach( control => { control.disabled = period.value !== "custom"; } );
		} );
		show.disabled = show.dataset.filterShow !== "outdated" && filterState( filter ) === shown;
	};
	filter.addEventListener( "change", draw );
	filter.addEventListener( "input", draw );
	// Back restores the browser's filter values after this script has run.
	window.addEventListener( "pageshow", draw );
	draw();
}
