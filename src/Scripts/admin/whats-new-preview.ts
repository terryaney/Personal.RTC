import { startBanners } from "../shared/banner.js";
import { startFlyers } from "../shared/flyers.js";

// [data-whats-new-live] (its handler's URL) on the list re-renders after a drag saves a new order.
export function startWhatsNewLive(): void {
	const frame = document.querySelector<HTMLElement>( "[data-whats-new-live]" );
	const url = frame?.dataset.whatsNewLive;
	if ( !frame || !url ) return;

	let sent = 0;

	document.addEventListener( "admin:sorted", async () => {
		const request = ++sent;
		const html = await fetch( url ).then( response => response.ok ? response.text() : null, () => null );

		if ( html === null || request !== sent ) return;

		frame.innerHTML = html;
		startBanners( frame );
		startFlyers( frame );
	} );
}

// [data-whats-new] (its handler's URL) re-renders on the server from the editor's form as staff change it.
export function startWhatsNewPreview(): void {
	const frame = document.querySelector<HTMLElement>( "[data-whats-new]" );
	const url = frame?.dataset.whatsNew;
	const form = document.querySelector<HTMLFormElement>( "form[data-guard]" );
	if ( !frame || !url || !form ) return;

	let timer = 0;
	let sent = 0;

	const refresh = async () => {
		const request = ++sent;
		const html = await fetch( url, { method: "POST", body: new FormData( form ) } )
			.then( response => response.ok ? response.text() : null, () => null );

		// A slower earlier reply mustn't replace a newer one.
		if ( html === null || request !== sent ) return;

		frame.innerHTML = html;
		startBanners( frame );
		startFlyers( frame );
	};

	const schedule = () => {
		clearTimeout( timer );
		timer = setTimeout( refresh, 400 );
	};

	form.addEventListener( "input", schedule );
	form.addEventListener( "change", schedule );
}
