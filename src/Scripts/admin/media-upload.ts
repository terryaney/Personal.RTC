import { filesOf, clearFiles } from "./file-drop.js";
import { requestToken } from "./dom.js";

// A [data-media-upload] host sends each file dropped in its drop box to its upload URL, one at a time, showing a card with a
// spinner for each until the server's card replaces it; a refused file's card goes and its reason shows under the drop box.
export function startMediaUploads(): void {
	document.querySelectorAll<HTMLElement>( "[data-media-upload]" ).forEach( host => {
		const drop = host.querySelector<HTMLElement>( "[data-filedrop]" );
		const grid = host.querySelector<HTMLElement>( "[data-media-grid]" );
		const error = drop?.querySelector<HTMLElement>( "[data-filedrop-error]" );
		if ( !drop || !grid || !error ) return;

		let queue = Promise.resolve();

		drop.addEventListener( "filedrop:change", () => {
			const files = filesOf( drop );
			if ( files.length === 0 ) return;

			// Emptying the box also clears its message, which may name files the box just refused.
			const refused = error.hidden ? "" : error.textContent ?? "";
			clearFiles( drop );
			error.hidden = !refused;
			error.textContent = refused;

			const pending = files.map( file => ( { file, card: placeholder( file ) } ) );
			if ( host.hasAttribute( "data-media-append" ) ) pending.forEach( p => grid.append( p.card ) );
			else pending.slice().reverse().forEach( p => grid.prepend( p.card ) );
			host.querySelector<HTMLElement>( "[data-media-empty]" )?.setAttribute( "hidden", "" );

			for ( const { file, card } of pending ) {
				queue = queue.then( () => upload( host, file, card, error ) );
			}
		} );
	} );
}

function placeholder( file: File ): HTMLElement {
	const card = document.createElement( "div" );
	card.className = "admin-media-card is-uploading";
	card.innerHTML = '<img alt=""><span class="spinner-border text-primary" aria-hidden="true"></span>'
		+ '<div class="admin-media-card-body"><div class="admin-media-name"></div><div class="admin-media-caption">Uploading…</div></div>';
	card.querySelector( "img" )!.src = URL.createObjectURL( file );
	card.querySelector( ".admin-media-name" )!.textContent = file.name;
	return card;
}

async function upload( host: HTMLElement, file: File, card: HTMLElement, error: HTMLElement ): Promise<void> {
	const body = new FormData();
	body.append( "file", file );
	body.append( "show", host.dataset.mediaShow ?? "" );

	const response = await fetch( host.dataset.mediaUpload ?? "", {
		method: "POST",
		headers: { RequestVerificationToken: requestToken( host ) },
		body
	} ).catch( () => null );

	URL.revokeObjectURL( card.querySelector( "img" )!.src );

	if ( response?.ok ) {
		const template = document.createElement( "template" );
		template.innerHTML = ( await response.text() ).trim();
		card.replaceWith( template.content );
		count( host );
		return;
	}

	card.remove();
	const message = response ? ( await response.json().catch( () => null ) as { message?: string } | null )?.message : null;
	error.hidden = false;
	error.textContent = [ error.textContent, message ?? `${file.name} couldn't be uploaded. Please try again.` ].filter( t => t ).join( " " );
}

function count( host: HTMLElement ): void {
	const heading = host.querySelector<HTMLElement>( "[data-media-count]" );
	if ( !heading ) return;

	const noun = host.dataset.mediaNoun ?? "Image";
	const total = Number( heading.dataset.mediaCount ?? "0" ) + 1;
	heading.dataset.mediaCount = String( total );
	heading.textContent = `${total} ${total === 1 ? noun : `${noun}s`}${heading.dataset.mediaFound ?? ""}`;
	host.querySelector<HTMLButtonElement>( "[data-batch-start]" )?.removeAttribute( "disabled" );
}
