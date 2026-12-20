// An iframe can't size itself to its content: it's set to the page's full height, and again whenever that changes (a photo loads).
const fit = ( frame: HTMLIFrameElement ) => {
	const doc = frame.contentDocument;
	if ( !doc?.body ) return;

	doc.documentElement.style.overflow = "hidden";
	frame.style.height = `${Math.ceil( doc.documentElement.getBoundingClientRect().height )}px`;
};

// A [data-site-preview] iframe (Shared/_SitePreview) shows a public page as the server renders it from its handler: posting the page's form
// (data-site-preview-post) as staff change it, or fetching what's saved. A drag that saves a new order refreshes it too.
export function startSitePreviews(): void {
	document.querySelectorAll<HTMLIFrameElement>( "iframe[data-site-preview]" ).forEach( frame => {
		const url = frame.dataset.sitePreview;
		if ( !url ) return;

		const form = frame.dataset.sitePreviewPost === "true" ? document.querySelector<HTMLFormElement>( "form[data-guard]" ) : null;
		const view = frame.parentElement?.querySelector<HTMLSelectElement>( "[data-site-preview-view]" );
		let timer = 0;
		let sent = 0;
		let observer: ResizeObserver | null = null;

		frame.addEventListener( "load", () => {
			observer?.disconnect();
			const body = frame.contentDocument?.body;
			if ( !body ) return;

			observer = new ResizeObserver( () => fit( frame ) );
			observer.observe( body );
			fit( frame );
		} );

		const refresh = async () => {
			const request = ++sent;
			const endpoint = new URL( url, document.baseURI );
			if ( view ) endpoint.searchParams.set( "view", view.value );
			const html = await fetch( endpoint, form ? { method: "POST", body: new FormData( form ) } : {} )
				.then( response => response.ok ? response.text() : null, () => null );

			// A slower earlier reply mustn't replace a newer one.
			if ( html === null || request !== sent ) return;

			frame.srcdoc = html;
		};

		const schedule = () => {
			clearTimeout( timer );
			timer = setTimeout( refresh, 400 );
		};

		form?.addEventListener( "input", schedule );
		form?.addEventListener( "change", schedule );
		view?.addEventListener( "change", () => {
			clearTimeout( timer );
			void refresh();
		} );
		document.addEventListener( "admin:sorted", schedule );
		// Waits for the scripts started after this one (program-hours) to build the form's rows, or the first post sends none.
		setTimeout( refresh );
	} );
}
