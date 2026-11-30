interface ViewerPhoto {
	url: string;
	thumb: string;
	caption: string | null;
	focus: number | null;
}

interface ViewerGallery {
	title: string;
	photos: ViewerPhoto[];
}

type SlideEvent = Event & { to: number };

// A button with data-photo-viewer (a gallery's key, from the page's data-viewer-galleries JSON) and data-index opens the viewer on that photo.
export function startPhotoViewer(): void {
	const modal = document.querySelector<HTMLElement>( "[data-photo-viewer-modal]" );
	const data = modal?.querySelector<HTMLScriptElement>( "[data-viewer-galleries]" );
	const carousel = modal?.querySelector<HTMLElement>( "[data-viewer-carousel]" );
	const items = modal?.querySelector<HTMLElement>( "[data-viewer-items]" );
	const title = modal?.querySelector<HTMLElement>( "[data-viewer-title]" );
	const caption = modal?.querySelector<HTMLElement>( "[data-viewer-caption]" );
	const count = modal?.querySelector<HTMLElement>( "[data-viewer-count]" );
	const thumbs = modal?.querySelector<HTMLElement>( "[data-viewer-thumbs]" );
	if ( !modal || !data || !carousel || !items || !title || !caption || !count || !thumbs ) return;

	const galleries = JSON.parse( data.textContent ?? "{}" ) as Record<string, ViewerGallery>;
	const controls = [ ...modal.querySelectorAll<HTMLElement>( "[data-viewer-ctrl]" ) ];
	let photos: ViewerPhoto[] = [];

	const show = ( index: number ) => {
		caption.textContent = photos[ index ]?.caption ?? "";
		count.textContent = `${index + 1} of ${photos.length}`;

		[ ...thumbs.children ].forEach( ( thumb, i ) => {
			thumb.classList.toggle( "active", i === index );

			if ( i === index ) {
				thumb.setAttribute( "aria-current", "true" );
				thumb.scrollIntoView( { block: "nearest", inline: "nearest" } );
			}
			else {
				thumb.removeAttribute( "aria-current" );
			}
		} );
	};

	carousel.addEventListener( "slid.bs.carousel", event => show( ( event as SlideEvent ).to ) );

	thumbs.addEventListener( "click", event => {
		const thumb = ( event.target as Element ).closest<HTMLElement>( "[data-to]" );
		if ( thumb ) bootstrap.Carousel.getOrCreateInstance( carousel ).to( Number( thumb.dataset.to ) );
	} );

	document.addEventListener( "click", event => {
		const opener = ( event.target as Element ).closest<HTMLElement>( "[data-photo-viewer]" );
		const gallery = opener ? galleries[ opener.dataset.photoViewer ?? "" ] : undefined;
		if ( !opener || !gallery || gallery.photos.length === 0 ) return;

		const index = Math.min( Number( opener.dataset.index ?? 0 ), gallery.photos.length - 1 );
		photos = gallery.photos;
		title.textContent = gallery.title;

		items.replaceChildren( ...photos.map( ( photo, i ) => {
			const item = document.createElement( "div" );
			item.className = i === index ? "carousel-item active" : "carousel-item";
			const image = document.createElement( "img" );
			image.src = photo.url;
			image.alt = photo.caption ?? "";
			item.append( image );
			return item;
		} ) );

		thumbs.replaceChildren( ...photos.map( ( photo, i ) => {
			const thumb = document.createElement( "button" );
			thumb.type = "button";
			thumb.dataset.to = String( i );
			thumb.setAttribute( "aria-label", `Photo ${i + 1}${photo.caption ? `: ${photo.caption}` : ""}` );
			const image = document.createElement( "img" );
			image.src = photo.thumb;
			if ( photo.focus != null ) image.style.objectPosition = `50% ${photo.focus}%`;
			image.alt = "";
			image.loading = "lazy";
			thumb.append( image );
			return thumb;
		} ) );

		const single = photos.length < 2;
		controls.forEach( control => control.hidden = single );
		thumbs.hidden = single;

		bootstrap.Modal.getOrCreateInstance( modal ).show();
		show( index );
	} );
}
