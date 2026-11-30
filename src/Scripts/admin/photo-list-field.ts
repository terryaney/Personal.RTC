import { closest } from "./dom.js";
import { focusPosition, type PickerImage } from "./image-picker.js";

// A [data-photo-list-field] (Shared/_PhotoListField) is a photo list held in its form: Add Selected and Upload New add a row,
// Remove and dragging change the rows, and the form's Save posts each row's image id in order.
export function startPhotoListFields(): void {
	const fields = [ ...document.querySelectorAll<HTMLElement>( "[data-photo-list-field]" ) ];
	if ( fields.length === 0 ) return;

	const picked = new Map<HTMLElement, PickerImage | null>();

	const changed = ( field: HTMLElement ) => {
		const body = field.querySelector<HTMLElement>( "tbody" );
		const empty = field.querySelector<HTMLElement>( "[data-photo-list-empty]" );
		const table = field.querySelector<HTMLElement>( "[data-photo-list-table]" );
		const count = body?.children.length ?? 0;
		if ( empty ) empty.hidden = count > 0;
		if ( table ) table.hidden = count === 0;
		field.dispatchEvent( new Event( "admin:photo-list-changed" ) );
		field.closest( "form" )?.dispatchEvent( new Event( "change" ) );
	};

	const error = ( field: HTMLElement, message: string ) => {
		const note = field.querySelector<HTMLElement>( "[data-photo-list-error]" );
		if ( !note ) return;
		note.textContent = message;
		note.hidden = message === "";
	};

	const add = ( field: HTMLElement ) => {
		const image = picked.get( field );
		const body = field.querySelector<HTMLElement>( "tbody" );
		const template = field.querySelector<HTMLTemplateElement>( "[data-photo-list-row]" );
		if ( !body || !template ) return;

		if ( !image || body.querySelector( `tr[data-id="${image.id}"]` ) ) {
			error( field, field.dataset.photoListRule ?? "" );
			return;
		}

		const row = ( template.content.firstElementChild as HTMLTableRowElement ).cloneNode( true ) as HTMLTableRowElement;
		row.dataset.id = String( image.id );
		row.dataset.name = image.fileName;
		row.dataset.thumb = image.thumb;
		row.dataset.focus = image.focus == null ? "" : String( image.focus );
		row.querySelector<HTMLInputElement>( "input" )!.value = String( image.id );
		const thumb = row.querySelector<HTMLImageElement>( "img" )!;
		thumb.src = image.thumb;
		thumb.style.objectPosition = focusPosition( image.focus );
		row.querySelector<HTMLElement>( "[data-photo-list-name]" )!.textContent = image.fileName;
		row.querySelector( "[data-drag]" )?.setAttribute( "aria-label", `Move ${image.fileName}` );
		const caption = row.querySelector<HTMLElement>( "[data-photo-list-caption]" )!;
		caption.textContent = image.caption ?? "";
		caption.hidden = !image.caption;
		body.append( row );

		error( field, "" );
		field.querySelector( "[data-image-picker]" )?.dispatchEvent( new Event( "admin:image-clear" ) );
		changed( field );
	};

	fields.forEach( field => {
		picked.set( field, null );
		field.addEventListener( "admin:image-picked", e => picked.set( field, ( e as CustomEvent<PickerImage | null> ).detail ) );
		field.addEventListener( "admin:sorted", () => changed( field ) );
		field.addEventListener( "click", e => {
			const remove = closest( e.target, "[data-photo-list-remove]" );
			if ( !remove ) return;
			remove.closest( "tr" )?.remove();
			changed( field );
		} );
	} );

	// Add Selected is a submit button (Upload New presses it too); in a field it adds a row and the form isn't sent.
	document.addEventListener( "submit", e => {
		const button = closest( ( e as SubmitEvent ).submitter, "[data-image-add]" );
		const field = button?.closest<HTMLElement>( "[data-photo-list-field]" );
		if ( !field ) return;

		e.preventDefault();
		e.stopImmediatePropagation();
		add( field );
	}, true );
}
