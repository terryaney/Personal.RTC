// A field with data-crumb names the page in the last breadcrumb and the page bar's title once it changes: an input's text, or a picked option's data-crumb-text.
export function startLiveCrumbs(): void {
	const crumb = document.querySelector<HTMLElement>( ".admin-crumbs .breadcrumb-item.active" );
	const title = document.querySelector<HTMLElement>( "[data-page-title-text]" );
	if ( !crumb ) return;

	document.querySelectorAll<HTMLInputElement | HTMLSelectElement>( "[data-crumb]" ).forEach( field => {
		field.addEventListener( "change", () => {
			const value = field instanceof HTMLSelectElement ? field.selectedOptions[ 0 ]?.dataset.crumbText ?? "" : field.value.trim();
			const text = value ? ( field.dataset.crumb ?? "{0}" ).replace( "{0}", value ) : field.dataset.crumbEmpty ?? "";

			for ( const element of [ crumb, title ] ) {
				if ( !element ) continue;
				element.textContent = text;
				element.title = text;
			}
			document.dispatchEvent( new Event( "rtc:page-title" ) );
		} );
	} );
}
