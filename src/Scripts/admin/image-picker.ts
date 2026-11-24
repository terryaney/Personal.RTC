import { closest, requestToken } from "./dom.js";
import { filesOf, clearFiles } from "./file-drop.js";

interface PickerImage {
	id: number;
	fileName: string;
	caption: string | null;
	where: string;
	thumb: string;
}

interface PickList {
	images: PickerImage[];
	more: boolean;
}

interface UploadTarget {
	url: string;
	folder: string;
	done( image: PickerImage ): void;
}

const placeholder = "Choose an image";
const thumbs: { button: HTMLButtonElement; popover: bootstrap.Popover }[] = [];
let openUpload: ( ( target: UploadTarget, where: string, addsToList: boolean ) => void ) | null = null;

// A [data-image-picker] (Shared/_ImagePicker) is an image field: a picker listing the Media page's images under a Folder/Event filter
// and a search, the picked image first; a thumbnail button showing the picture in a popover; and Upload New, which files one image and picks it.
export function startImagePickers(): void {
	const hosts = [ ...document.querySelectorAll<HTMLElement>( "[data-image-picker]" ) ];
	if ( hosts.length === 0 ) return;

	startUploadModal();
	hosts.forEach( build );

	const hideThumbs = ( target: Node | null ) => thumbs.forEach( ( { button, popover } ) => {
		if ( !button.contains( target ) && !popover.tip?.contains( target ) ) {
			popover.hide();
		}
	} );
	document.addEventListener( "click", e => hideThumbs( e.target instanceof Node ? e.target : null ) );
	document.addEventListener( "keydown", e => {
		if ( e.key === "Escape" ) {
			hideThumbs( null );
		}
	} );

	// Bootstrap closes a menu on Escape from a capturing document listener, so this runs first on window: the first Escape only clears the search.
	window.addEventListener( "keydown", e => {
		const box = closest<HTMLInputElement>( e.target, "[data-image-search]" );
		if ( e.key === "Escape" && box?.value ) {
			e.preventDefault();
			e.stopPropagation();
			box.value = "";
			box.dispatchEvent( new Event( "input" ) );
		}
	}, true );
}

function build( host: HTMLElement ): void {
	const value = host.querySelector<HTMLInputElement>( "[data-image-value]" );
	const toggle = host.querySelector<HTMLButtonElement>( ".admin-picker-toggle" );
	const filter = host.querySelector<HTMLSelectElement>( "[data-image-filter]" );
	const search = host.querySelector<HTMLInputElement>( "[data-image-search]" );
	const list = host.querySelector<HTMLElement>( "[data-image-list]" );
	const thumb = host.querySelector<HTMLButtonElement>( "[data-image-thumb]" );
	if ( !value || !toggle || !filter || !search || !list || !thumb ) return;

	const optional = host.dataset.imageOptional === "true";
	let picked = JSON.parse( host.dataset.imagePicked ?? "null" ) as PickerImage | null;
	let shown = new Map<string, PickerImage>();
	let request = 0;
	let timer = 0;

	const label = document.querySelector<HTMLLabelElement>( `label[for="${toggle.id}"]` );
	if ( label ) {
		label.id ||= `${toggle.id}-label`;
		toggle.setAttribute( "aria-labelledby", `${label.id} ${toggle.id}` );
		label.addEventListener( "click", e => {
			e.preventDefault();
			toggle.focus();
		} );
	}

	// Flipped above the button, the panel's top (and its filters) would sit under the sticky header; it opens below and the page scrolls to it.
	const dropdown = bootstrap.Dropdown.getOrCreateInstance( toggle, {
		popperConfig: config => ( { ...config, modifiers: [ ...( config.modifiers as object[] | undefined ?? [] ), { name: "flip", enabled: false } ] } )
	} );

	const popover = new bootstrap.Popover( thumb, {
		trigger: "click",
		placement: "bottom",
		html: true,
		customClass: "admin-thumb-popover",
		title: () => Object.assign( document.createElement( "span" ), { textContent: picked?.fileName ?? "" } ),
		content: () => Object.assign( document.createElement( "img" ), { className: "admin-thumb-pop", src: picked?.thumb ?? "", alt: "" } )
	} );
	thumbs.push( { button: thumb, popover } );

	const row = ( image: PickerImage | null ) => {
		const item = document.createElement( "button" );
		item.type = "button";
		item.className = "dropdown-item admin-img-row";
		item.dataset.pick = image ? String( image.id ) : "";
		item.setAttribute( "role", "option" );
		item.setAttribute( "aria-selected", String( ( image?.id ?? null ) === ( picked?.id ?? null ) ) );
		item.innerHTML = '<span class="admin-picker-dot" aria-hidden="true"></span>';

		if ( image ) {
			item.append( Object.assign( document.createElement( "img" ), { src: image.thumb, alt: "", loading: "lazy" } ) );
		}
		else {
			item.append( Object.assign( document.createElement( "span" ), { className: "admin-img-none" } ) );
		}

		const text = Object.assign( document.createElement( "span" ), { className: "admin-picker-label" } );
		text.append( Object.assign( document.createElement( "span" ), { textContent: image?.fileName ?? "None" } ) );
		if ( image ) {
			text.append( Object.assign( document.createElement( "small" ), { className: "admin-picker-note", textContent: image.caption ?? image.where } ) );
		}
		item.append( text );
		return item;
	};

	const note = ( message: string ) => Object.assign( document.createElement( "div" ), { className: "admin-picker-none", textContent: message } );

	const draw = ( result: PickList ) => {
		shown = new Map( result.images.map( i => [ String( i.id ), i ] ) );
		if ( picked ) shown.set( String( picked.id ), picked );

		const top = [ ...( optional ? [ row( null ) ] : [] ), ...( picked ? [ row( picked ) ] : [] ) ];
		const divider = top.length > 0 && result.images.length > 0 ? [ Object.assign( document.createElement( "hr" ), { className: "dropdown-divider" } ) ] : [];
		const empty = result.images.length === 0
			? [ note( search.value.trim() ? "No images match the search." : "No images here. Try All Images or another folder." ) ]
			: [];
		const more = result.more ? [ note( "Only the newest are listed. Search to find others." ) ] : [];

		list.replaceChildren( ...top, ...divider, ...result.images.map( row ), ...empty, ...more );
		list.removeAttribute( "aria-busy" );
	};

	const load = async () => {
		const mine = ++request;
		clearTimeout( timer );
		list.setAttribute( "aria-busy", "true" );
		if ( shown.size === 0 ) {
			list.replaceChildren( note( "Loading images…" ) );
		}

		const url = new URL( host.dataset.imagePicker ?? "", location.href );
		url.searchParams.set( "filter", filter.value );
		if ( search.value.trim() ) url.searchParams.set( "q", search.value.trim() );
		if ( picked ) url.searchParams.set( "picked", String( picked.id ) );

		const result = await fetch( url ).then( r => r.ok ? r.json() as Promise<PickList> : null, () => null );
		if ( mine !== request ) return;

		if ( result ) {
			draw( result );
		}
		else {
			list.replaceChildren( note( "The images couldn't be loaded. Please try again." ) );
			list.removeAttribute( "aria-busy" );
		}
	};

	const choose = ( image: PickerImage | null ) => {
		popover.hide();
		picked = image;
		value.value = image ? String( image.id ) : "";
		value.dispatchEvent( new Event( "change", { bubbles: true } ) );
		toggle.textContent = image?.fileName ?? placeholder;
		toggle.classList.toggle( "admin-picker-empty", !image );
		thumb.hidden = !image;
		thumb.querySelector( "img" )?.setAttribute( "src", image?.thumb ?? "" );
		shown = new Map();
	};

	toggle.addEventListener( "show.bs.dropdown", () => {
		search.value = "";
		void load();
	} );
	toggle.addEventListener( "shown.bs.dropdown", () => {
		// Popper places the menu after this event, so the scroll and focus wait a frame.
		requestAnimationFrame( () => {
			list.parentElement?.scrollIntoView( { block: "nearest" } );
			search.focus();
		} );
	} );

	filter.addEventListener( "change", () => void load() );
	// Bootstrap's menu keys would move the focus off the filter instead of changing it.
	filter.addEventListener( "keydown", e => {
		if ( e.key === "ArrowDown" || e.key === "ArrowUp" ) e.stopPropagation();
	} );

	search.addEventListener( "input", () => {
		clearTimeout( timer );
		timer = setTimeout( () => void load(), 300 );
	} );
	search.addEventListener( "keydown", e => {
		if ( e.key === "Enter" ) {
			e.preventDefault();
			void load();
		}
		else if ( e.key === "ArrowDown" ) {
			e.preventDefault();
			list.querySelector<HTMLElement>( "[data-pick]" )?.focus();
		}
	} );

	list.addEventListener( "click", e => {
		const item = closest( e.target, "[data-pick]" );
		if ( !item ) return;

		choose( item.dataset.pick ? shown.get( item.dataset.pick ) ?? null : null );
		dropdown.hide();
		toggle.focus();
	} );

	const upload = host.querySelector<HTMLButtonElement>( "[data-image-upload]" );
	const add = host.querySelector<HTMLButtonElement>( "[data-image-add]" );
	upload?.addEventListener( "click", () => openUpload?.( {
		url: upload.dataset.imageUpload ?? "",
		folder: upload.dataset.imageUploadFolder ?? "",
		done: image => {
			choose( image );
			if ( add ) {
				host.closest( "form" )?.requestSubmit( add );
			}
		}
	}, upload.dataset.imageUploadWhere ?? "", !!add ) );
}

function startUploadModal(): void {
	const element = document.querySelector<HTMLElement>( "[data-image-upload-modal]" );
	const drop = element?.querySelector<HTMLElement>( "[data-filedrop]" );
	const caption = element?.querySelector<HTMLInputElement>( "[data-image-upload-caption]" );
	const where = element?.querySelector<HTMLElement>( "[data-image-upload-where]" );
	const ok = element?.querySelector<HTMLButtonElement>( "[data-image-upload-ok]" );
	const error = drop?.querySelector<HTMLElement>( "[data-filedrop-error]" );
	if ( !element || !drop || !caption || !where || !ok || !error ) return;

	const modal = bootstrap.Modal.getOrCreateInstance( element );
	let target: UploadTarget | null = null;
	let label = "";
	let busy = false;

	const ready = () => {
		ok.disabled = busy || filesOf( drop ).length === 0;
	};
	drop.addEventListener( "filedrop:change", ready );

	// A dialog closed mid-upload can't be stopped, so Cancel and the X wait for the answer.
	element.addEventListener( "hide.bs.modal", e => {
		if ( busy ) e.preventDefault();
	} );

	openUpload = ( next, folderName, addsToList ) => {
		target = next;
		label = addsToList ? "Upload and Add" : "Upload and Pick";
		clearFiles( drop );
		caption.value = "";
		ok.textContent = label;
		where.textContent = `Filed in ${folderName}.`;
		ready();
		modal.show();
	};

	ok.addEventListener( "click", async () => {
		const file = filesOf( drop )[ 0 ];
		if ( !target || !file ) return;

		busy = true;
		ready();
		ok.innerHTML = '<span class="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>Uploading…';

		const body = new FormData();
		body.append( "file", file );
		body.append( "folder", target.folder );
		body.append( "caption", caption.value );

		const response = await fetch( target.url, {
			method: "POST",
			headers: { RequestVerificationToken: requestToken() },
			body
		} ).catch( () => null );

		busy = false;
		ok.textContent = label;

		if ( response?.ok ) {
			const image = await response.json() as PickerImage;
			modal.hide();
			target.done( image );
			return;
		}

		const message = response ? ( await response.json().catch( () => null ) as { message?: string } | null )?.message : null;
		error.hidden = false;
		error.textContent = message ?? `${file.name} couldn't be uploaded. Please try again.`;
		ready();
	} );
}
