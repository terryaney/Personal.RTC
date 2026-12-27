import { postJson } from "./dom.js";
import { openAbove } from "./program-rows.js";

const max = 25;

interface BatchResult {
	deleted: number;
	total: number;
	issues: string[];
}

// A [data-media-batch] grid's Delete link turns on batch mode: tapping a card selects it (up to 25), the strip counts them,
// and Delete confirms in a static dialog that sends one batch, then lists any images a field kept from being deleted.
// A search in batch mode carries the selection (batch, sel) so the server keeps showing the selected images.
export function startMediaBatches(): void {
	document.querySelectorAll<HTMLElement>( "[data-media-batch]" ).forEach( host => {
		const grid = host.querySelector<HTMLElement>( "[data-media-grid]" );
		const start = host.querySelector<HTMLButtonElement>( "[data-batch-start]" );
		const strip = host.querySelector<HTMLElement>( "[data-batch-strip]" );
		const all = host.querySelector<HTMLInputElement>( "[data-batch-all]" );
		const count = host.querySelector<HTMLElement>( "[data-batch-count]" );
		const remove = host.querySelector<HTMLButtonElement>( "[data-batch-delete]" );
		const maxNote = host.querySelector<HTMLElement>( "[data-batch-max]" );
		const modalElement = document.getElementById( "batch-modal" );
		if ( !grid || !start || !strip || !all || !count || !remove || !maxNote || !modalElement ) return;

		const noun = host.dataset.batchNoun ?? "Image";
		const selected = new Set<number>( ( host.dataset.batchSelected ?? "" ).split( "," ).filter( s => s ).map( Number ) );
		const modal = bootstrap.Modal.getOrCreateInstance( modalElement );
		let on = false;
		let ran = false;

		const cards = () => [ ...grid.querySelectorAll<HTMLElement>( ".admin-media-card[data-id]" ) ];
		const plural = ( n: number, word = noun ) => `${n} ${n === 1 ? word : `${word}s`}`;

		const render = () => {
			grid.classList.toggle( "is-batch", on );
			start.hidden = on;
			strip.hidden = !on;

			for ( const card of cards() ) {
				const picked = on && selected.has( Number( card.dataset.id ) );
				card.classList.toggle( "is-selected", picked );
				card.querySelector( ".admin-media-select use" )?.setAttribute( "href", picked ? "#admin-i-circle-check" : "#admin-i-circle" );

				if ( on ) {
					card.setAttribute( "role", "checkbox" );
					card.setAttribute( "aria-checked", String( picked ) );
					card.tabIndex = 0;
				} else {
					card.removeAttribute( "role" );
					card.removeAttribute( "aria-checked" );
					card.removeAttribute( "tabindex" );
				}
			}

			const shown = cards().map( c => Number( c.dataset.id ) );
			const shownPicked = shown.filter( id => selected.has( id ) ).length;
			all.checked = shown.length > 0 && shownPicked === shown.length;
			all.indeterminate = selected.size > 0 && !all.checked;
			count.textContent = `All, ${selected.size} selected`;
			remove.disabled = selected.size === 0;
			maxNote.hidden = selected.size < max;
		};

		const toggle = ( card: HTMLElement ) => {
			const id = Number( card.dataset.id );
			if ( selected.has( id ) ) selected.delete( id );
			else if ( selected.size < max ) selected.add( id );
			render();
		};

		const leave = () => {
			const url = new URL( location.href );
			if ( url.searchParams.has( "batch" ) ) {
				url.searchParams.delete( "batch" );
				url.searchParams.delete( "sel" );
				location.assign( url );
				return;
			}
			on = false;
			selected.clear();
			render();
		};

		start.addEventListener( "click", () => {
			on = true;
			selected.clear();
			render();
		} );
		host.querySelector( "[data-batch-cancel]" )?.addEventListener( "click", leave );
		window.addEventListener( "keydown", e => {
			if ( e.key !== "Escape" || e.defaultPrevented || !on || document.querySelector( openAbove ) ) return;
			e.preventDefault();
			leave();
			start.focus( { preventScroll: true } );
		}, true );

		all.addEventListener( "change", () => {
			for ( const id of cards().map( c => Number( c.dataset.id ) ) ) {
				if ( !all.checked ) selected.delete( id );
				else if ( selected.size < max ) selected.add( id );
			}
			render();
		} );

		grid.addEventListener( "click", e => {
			const card = on && e.target instanceof Element ? e.target.closest<HTMLElement>( ".admin-media-card[data-id]" ) : null;
			if ( !card ) return;
			e.preventDefault();
			toggle( card );
		} );
		grid.addEventListener( "keydown", e => {
			const card = on && e.target instanceof HTMLElement && e.target.matches( ".admin-media-card[data-id]" ) ? e.target : null;
			if ( !card || ( e.key !== " " && e.key !== "Enter" ) ) return;
			e.preventDefault();
			toggle( card );
		} );

		// A search or another page in batch mode keeps the selection in the URL.
		host.querySelector<HTMLFormElement>( "form[role=search]" )?.addEventListener( "submit", e => {
			if ( !on ) return;
			const form = e.currentTarget as HTMLFormElement;
			for ( const [ name, value ] of [ [ "batch", "true" ], [ "sel", [ ...selected ].join( "," ) ] ] ) {
				const input = document.createElement( "input" );
				input.type = "hidden";
				input.name = name;
				input.value = value;
				form.append( input );
			}
		} );
		host.querySelectorAll<HTMLAnchorElement>( ".pagination a" ).forEach( link => link.addEventListener( "click", () => {
			if ( !on ) return;
			const url = new URL( link.href );
			url.searchParams.set( "batch", "true" );
			url.searchParams.set( "sel", [ ...selected ].join( "," ) );
			link.href = url.toString();
		} ) );

		const title = modalElement.querySelector<HTMLElement>( "[data-batch-title]" )!;
		const body = modalElement.querySelector<HTMLElement>( "[data-batch-body]" )!;
		const ok = modalElement.querySelector<HTMLButtonElement>( "[data-batch-ok]" )!;
		const cancel = modalElement.querySelector<HTMLButtonElement>( "[data-batch-dialog-cancel]" )!;
		const close = modalElement.querySelector<HTMLButtonElement>( "[data-batch-close]" )!;
		const x = modalElement.querySelector<HTMLButtonElement>( "[data-batch-x]" )!;

		remove.addEventListener( "click", () => {
			const n = selected.size;
			ran = false;
			modalElement.classList.remove( "is-busy" );
			title.textContent = `Delete ${plural( n )}?`;
			body.innerHTML = `<p></p>`;
			const question = body.querySelector( "p" )!;
			question.append( `Are you sure you want to delete ${plural( n, noun.toLowerCase() )} from ` );
			const place = document.createElement( "strong" );
			place.textContent = host.dataset.batchPlace ?? "";
			question.append( place, "? Photo lists that show them lose them." );
			for ( const b of [ ok, cancel, x ] ) {
				b.hidden = false;
				b.disabled = false;
			}
			close.hidden = true;
			ok.textContent = "Continue";
			modal.show();
		} );

		ok.addEventListener( "click", async () => {
			modalElement.classList.add( "is-busy" );
			for ( const b of [ ok, cancel, x ] ) b.disabled = true;
			ok.innerHTML = '<span class="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>Deleting…';
			ran = true;

			const response = await postJson( host.dataset.mediaBatch ?? "", [ ...selected ], host ).catch( () => null );
			const result = response?.ok ? await response.json() as BatchResult : null;
			modalElement.classList.remove( "is-busy" );

			if ( result && result.issues.length === 0 ) {
				modal.hide();
				return;
			}

			const alert = document.createElement( "div" );
			alert.className = "alert alert-danger mb-0";
			alert.setAttribute( "role", "alert" );
			const heading = document.createElement( "p" );
			heading.className = "mb-2 fw-bold";
			const list = document.createElement( "ul" );
			list.className = "mb-0";
			if ( result ) {
				heading.textContent = `${result.deleted} of ${result.total} deleted. Please review the ${plural( result.issues.length, "issue" )}:`;
				for ( const issue of result.issues ) {
					const item = document.createElement( "li" );
					item.textContent = issue;
					list.append( item );
				}
			} else {
				heading.textContent = "The images couldn't be deleted. Please try again.";
			}
			alert.append( heading, list );
			body.replaceChildren( alert );
			ok.hidden = true;
			cancel.hidden = true;
			x.disabled = false;
			close.hidden = false;
		} );

		modalElement.addEventListener( "hidden.bs.modal", () => {
			if ( ran ) {
				const url = new URL( location.href );
				url.searchParams.delete( "batch" );
				url.searchParams.delete( "sel" );
				location.assign( url );
				return;
			}
			leave();
		} );

		on = host.dataset.batchOn === "true";
		render();
	} );
}
