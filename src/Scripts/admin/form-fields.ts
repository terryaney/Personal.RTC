import { closest } from "./dom.js";

export function scrollToFormErrors(): void {
	document.querySelector( "[data-form-errors]" )?.scrollIntoView( { block: "end", behavior: "instant" } );
}

// Rows in a [data-rows] list are renumbered after every add or remove so model binding sees indexes 0..n-1.
export function startRowLists(): void {
	const renumber = ( container: Element ) => {
		container.querySelectorAll( ":scope > [data-row]" ).forEach( ( row, i ) => {
			row.querySelectorAll( "[name], [id], [for], [aria-labelledby]" ).forEach( element => {
				for ( const attribute of [ "name", "id", "for", "aria-labelledby" ] ) {
					const value = element.getAttribute( attribute );
					if ( value ) {
						element.setAttribute( attribute, value.replace( /\[(\d+|__i__)\]/, `[${i}]` ).replace( /_(\d+|__i__)__/, `_${i}__` ) );
					}
				}
			} );
		} );
	};

	document.addEventListener( "click", e => {
		const add = closest( e.target, "[data-add-row]" );
		if ( add ) {
			const container = document.getElementById( add.dataset.addRow ?? "" );
			const template = container?.querySelector<HTMLTemplateElement>( ":scope > template" );
			if ( !container || !template ) return;

			container.insertBefore( template.content.cloneNode( true ), template );
			renumber( container );
			container.querySelector<HTMLInputElement>( ":scope > [data-row]:last-of-type input" )?.focus();
			return;
		}

		const remove = closest( e.target, "[data-remove-row]" );
		const container = remove?.closest( "[data-rows]" );
		if ( remove && container ) {
			remove.closest( "[data-row]" )?.remove();
			renumber( container );
		}
	} );
}

// Typing, pasting or dropping anything a data-number box can't hold puts the previous value back.
export function startNumberBoxes(): void {
	const patterns = new Map( [
		[ "money", /^\d[\d,]*(\.\d{0,2})?$|^\.\d{0,2}$|^$/ ],
		[ "percent", /^\d*(\.\d{0,2})?$/ ],
		[ "whole", /^\d*$/ ]
	] );
	let last: { box: HTMLInputElement; value: string; start: number | null; end: number | null } | null = null;

	document.addEventListener( "beforeinput", e => {
		const box = e.target;
		if ( box instanceof HTMLInputElement && patterns.has( box.dataset.number ?? "" ) ) {
			last = { box, value: box.value, start: box.selectionStart, end: box.selectionEnd };
		}
	} );

	document.addEventListener( "input", e => {
		const box = e.target;
		const pattern = box instanceof HTMLInputElement ? patterns.get( box.dataset.number ?? "" ) : undefined;
		if ( !pattern || !last || last.box !== box || pattern.test( last.box.value ) ) return;

		last.box.value = last.value;
		last.box.setSelectionRange( last.start, last.end );
	} );
}

// Picking an option with data-fill puts its value in the field named by data-fills when that field is blank.
export function startFills(): void {
	document.addEventListener( "change", e => {
		const select = closest<HTMLSelectElement>( e.target, "select[data-fills]" );
		const box = select?.form?.elements.namedItem( select.dataset.fills ?? "" );
		const fill = select?.selectedOptions[ 0 ]?.dataset.fill;
		if ( box instanceof HTMLInputElement && fill && !box.value ) {
			box.value = fill;
			box.dispatchEvent( new Event( "date:refresh" ) );
			box.dispatchEvent( new Event( "input", { bubbles: true } ) );
		}
	} );
}

// A "+ Add …" link with data-reveal="{id}" hides itself and shows that box, focusing its first field.
export function startReveals(): void {
	document.addEventListener( "click", e => {
		const link = closest<HTMLElement>( e.target, "[data-reveal]" );
		const box = link && document.getElementById( link.dataset.reveal ?? "" );
		if ( !link || !box ) return;

		link.hidden = true;
		box.hidden = false;
		box.querySelector<HTMLElement>( "textarea, input, select" )?.focus();
	} );
}

// A select with data-autosubmit saves as soon as it's picked (the dashboard's Current Season).
export function startAutoSubmit(): void {
	document.addEventListener( "change", e => {
		const select = e.target;
		if ( select instanceof HTMLSelectElement && select.matches( "[data-autosubmit]" ) ) {
			select.form?.requestSubmit();
		}
	} );
}
