// A field with data-crumb names the page in the last breadcrumb once it changes: an input's text, or a picked option's data-crumb-text.
export function startLiveCrumbs(): void {
	const crumb = document.querySelector<HTMLElement>( ".admin-crumbs .breadcrumb-item.active" );
	if ( !crumb ) return;

	document.querySelectorAll<HTMLInputElement | HTMLSelectElement>( "[data-crumb]" ).forEach( field => {
		field.addEventListener( "change", () => {
			const value = field instanceof HTMLSelectElement ? field.selectedOptions[ 0 ]?.dataset.crumbText ?? "" : field.value.trim();
			const text = value ? ( field.dataset.crumb ?? "{0}" ).replace( "{0}", value ) : field.dataset.crumbEmpty ?? "";

			crumb.textContent = text;
			crumb.title = text;
		} );
	} );
}