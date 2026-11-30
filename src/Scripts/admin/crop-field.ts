import { focusPosition, type PickerImage } from "./image-picker.js";

// A [data-crop] (Shared/_CropField) is a photo's Crop: its picker moves the photo in three small crop shapes. With data-crop-source it follows
// that image picker's image, or with data-crop-list that photo list's first row, showing the image's own crop and hiding with no image.
export function startCropFields(): void {
	document.querySelectorAll<HTMLElement>( "[data-crop]" ).forEach( crop => {
		const select = crop.querySelector<HTMLSelectElement>( "[data-crop-select]" );
		const shapes = [ ...crop.querySelectorAll<HTMLImageElement>( ".admin-crop-shapes img" ) ];
		if ( !select ) return;

		const scope: ParentNode = crop.closest( "form" ) ?? document;
		const source = crop.dataset.cropSource ?? "";
		const fallback = crop.dataset.cropDefault ?? "50";
		const list = crop.dataset.cropList === "true"
			? [ ...scope.querySelectorAll<HTMLElement>( "[data-photo-list-field]" ) ].find( f => f.dataset.photoListName === source ) ?? null
			: null;
		const firstRow = () => list?.querySelector<HTMLElement>( "tbody > tr" ) ?? null;

		const place = () => shapes.forEach( shape => shape.style.objectPosition = `50% ${select.value || fallback}%` );

		const show = ( thumb: string | null, focus: number | null | undefined ) => {
			crop.hidden = !thumb;
			shapes.forEach( shape => shape.src = thumb ?? "" );
			select.value = focus == null ? "" : String( focus );
			select.dispatchEvent( new Event( "change" ) );
		};

		select.addEventListener( "change", () => {
			place();
			const row = firstRow();
			if ( row ) {
				row.dataset.focus = select.value;
				const image = row.querySelector<HTMLImageElement>( "img" );
				if ( image ) image.style.objectPosition = focusPosition( select.value === "" ? null : Number( select.value ) );
			}
		} );

		if ( list ) {
			list.addEventListener( "admin:photo-list-changed", () => {
				const row = firstRow();
				show( row?.dataset.thumb ?? null, row?.dataset.focus ? Number( row.dataset.focus ) : null );
			} );
		}
		else if ( source ) {
			const value = [ ...scope.querySelectorAll<HTMLInputElement>( "input[data-image-value]" ) ].find( i => i.name === source );
			value?.closest( "[data-image-picker]" )?.addEventListener( "admin:image-picked", e => {
				const image = ( e as CustomEvent<PickerImage | null> ).detail;
				show( image?.thumb ?? null, image?.focus );
			} );
		}
	} );
}
