// A [data-image-field] shows its select's picked image (the option's data-thumb) under it, and Remove Image beside it.
export function startImageFields(): void {
	document.querySelectorAll( "[data-image-field]" ).forEach( field => {
		const select = field.querySelector( "select" );
		const thumb = field.querySelector<HTMLImageElement>( "[data-image-thumb]" );
		const remove = field.querySelector<HTMLButtonElement>( "[data-image-clear]" );
		if ( !select || !thumb || !remove ) return;

		const show = () => {
			const src = select.selectedOptions[ 0 ]?.dataset.thumb;
			thumb.src = src ?? "";
			thumb.hidden = !src;
			remove.hidden = !src;
		};

		select.addEventListener( "change", show );
		remove.addEventListener( "click", () => {
			select.value = "";
			select.dispatchEvent( new Event( "change", { bubbles: true } ) );
			field.querySelector<HTMLElement>( ".admin-picker-toggle" )?.focus();
		} );
		show();
	} );
}
