type SlideEvent = Event & { to: number };

export function startClubPhotos(): void {
	const carousel = document.querySelector<HTMLElement>( "[data-club-photos]" );
	if ( !carousel ) return;

	const caption = document.querySelector<HTMLElement>( "[data-photo-caption]" );
	const count = document.querySelector<HTMLElement>( "[data-photo-count]" );
	const items = [ ...carousel.querySelectorAll<HTMLElement>( ".carousel-item" ) ];
	const thumbs = [ ...document.querySelectorAll<HTMLButtonElement>( `[data-bs-target="#${carousel.id}"][data-bs-slide-to]` ) ];

	// Bootstrap marks only indicators inside the carousel, so the thumbnail strip below it is marked here.
	carousel.addEventListener( "slid.bs.carousel", event => {
		const shown = ( event as SlideEvent ).to;

		if ( caption ) caption.textContent = items[ shown ].dataset.caption ?? "";
		if ( count ) count.textContent = `${shown + 1} of ${items.length}`;

		thumbs.forEach( ( thumb, i ) => {
			thumb.classList.toggle( "active", i === shown );

			if ( i === shown ) {
				thumb.setAttribute( "aria-current", "true" );
			}
			else {
				thumb.removeAttribute( "aria-current" );
			}
		} );
	} );
}
