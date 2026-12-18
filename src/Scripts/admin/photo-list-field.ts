import { closest } from "./dom.js";
import { focusPosition, type PickerImage } from "./image-picker.js";

const changed = ( field: HTMLElement ) => {
	const count = field.querySelectorAll( "[data-media-grid] > [data-id]" ).length;
	const empty = field.querySelector<HTMLElement>( "[data-media-empty]" );
	if ( empty ) empty.hidden = count > 0;
	field.dispatchEvent( new Event( "admin:photo-list-changed" ) );
	field.closest( "form" )?.dispatchEvent( new Event( "change" ) );
};

const error = ( field: HTMLElement, message: string ) => {
	const note = field.querySelector<HTMLElement>( "[data-photo-list-error]" );
	if ( !note ) return;
	note.textContent = message;
	note.hidden = message === "";
};

// Adds an image's card at the end of the list; one already shown is refused with the list's rule.
const addPhotoCard = ( field: HTMLElement, image: PickerImage | null ) => {
	const grid = field.querySelector<HTMLElement>( "[data-media-grid]" );
	const template = field.querySelector<HTMLTemplateElement>( "[data-photo-list-row]" );
	if ( !grid || !template ) return;

	if ( !image || grid.querySelector( `[data-id="${image.id}"]` ) ) {
		error( field, field.dataset.photoListRule ?? "" );
		return;
	}

	const card = ( template.content.firstElementChild as HTMLElement ).cloneNode( true ) as HTMLElement;
	const editUrl = ( field.dataset.photoEdit ?? "" ).replace( /\/0(?=$|[?#])/, `/${image.id}` );
	card.dataset.id = String( image.id );
	card.dataset.name = image.fileName;
	card.querySelectorAll<HTMLAnchorElement>( "a" ).forEach( link => link.href = editUrl );
	card.querySelector( ".stretched-link" )?.setAttribute( "aria-label", `Open ${image.fileName}` );
	card.querySelector( "[data-drag]" )?.setAttribute( "aria-label", `Move ${image.fileName}` );
	card.querySelector<HTMLInputElement>( "input[type=hidden]" )!.value = String( image.id );
	const thumb = card.querySelector<HTMLImageElement>( "img" )!;
	thumb.src = image.thumb;
	thumb.style.objectPosition = focusPosition( image.focus );
	const name = card.querySelector<HTMLElement>( ".admin-media-name" )!;
	name.textContent = image.fileName;
	name.title = image.fileName;
	card.querySelector<HTMLElement>( ".admin-media-caption" )!.textContent = image.caption ?? "No caption";

	grid.append( card );

	error( field, "" );
	changed( field );
};

// A [data-photo-list-field] (Shared/_PhotoListField) is a photo list held in its form: Add Selected and Upload New add a card,
// Remove and dragging change the cards, and the form's Save posts each card's image id in order.
export function startPhotoListFields(): void {
	const fields = [ ...document.querySelectorAll<HTMLElement>( "[data-photo-list-field]" ) ];
	if ( fields.length === 0 ) return;

	const picked = new Map<HTMLElement, PickerImage | null>();

	fields.forEach( field => {
		picked.set( field, null );
		field.addEventListener( "admin:image-picked", e => picked.set( field, ( e as CustomEvent<PickerImage | null> ).detail ) );
		field.addEventListener( "admin:sorted", () => changed( field ) );
		field.addEventListener( "click", e => {
			const remove = closest( e.target, "[data-photo-list-remove]" );
			if ( !remove ) return;
			remove.closest( "[data-id]" )?.remove();
			changed( field );
		} );
	} );

	// Add Selected is a submit button (Upload New presses it too); in a field it adds a card and the form isn't sent.
	document.addEventListener( "submit", e => {
		const button = closest( ( e as SubmitEvent ).submitter, "[data-image-add]" );
		const field = button?.closest<HTMLElement>( "[data-photo-list-field]" );
		if ( !field ) return;

		e.preventDefault();
		e.stopImmediatePropagation();
		addPhotoCard( field, picked.get( field ) ?? null );
		field.querySelector( "[data-image-picker]" )?.dispatchEvent( new Event( "admin:image-clear" ) );
	}, true );
}
