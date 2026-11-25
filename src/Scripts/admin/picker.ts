import { closest } from "./dom.js";

const printable = ( e: KeyboardEvent ) => e.key.length === 1 && e.key !== " " && !e.altKey && !e.ctrlKey && !e.metaKey;
let count = 0;

const build = ( select: HTMLSelectElement ) => {
	const host = document.createElement( "div" );
	host.className = "dropdown admin-picker";
	host.innerHTML = '<button type="button" class="form-select admin-picker-toggle" data-bs-toggle="dropdown" aria-haspopup="listbox" aria-expanded="false"><span></span></button>'
		+ '<div class="dropdown-menu admin-menu admin-picker-menu" role="listbox"></div>';
	const toggle = host.firstElementChild as HTMLButtonElement;
	const text = toggle.firstElementChild as HTMLSpanElement;
	const menu = host.lastElementChild as HTMLDivElement;
	const optional = select.dataset.picker === "optional";
	host.classList.add( ...( select.dataset.pickerClass ?? "" ).split( " " ).filter( Boolean ) );
	menu.classList.add( ...( select.dataset.pickerMenu ?? "" ).split( " " ).filter( Boolean ) );

	const addItem = ( option: HTMLOptionElement, before: Node | null = null ) => {
		const item = document.createElement( "button" );
		item.type = "button";
		item.className = "dropdown-item";
		item.tabIndex = -1;
		item.disabled = option.disabled;
		item.dataset.value = option.value;
		item.setAttribute( "role", "option" );
		item.innerHTML = '<span class="admin-picker-dot" aria-hidden="true"></span><span class="admin-picker-label"></span>';
		const label = item.lastElementChild as HTMLSpanElement;
		label.append( option.text );
		if ( option.dataset.note ) {
			const note = document.createElement( "small" );
			note.className = "admin-picker-note";
			note.textContent = option.dataset.note;
			label.append( note );
		}
		if ( option.dataset.chip ) {
			item.append( chipOf( option.dataset.chip, option.dataset.chipTone ) );
		}
		item.setAttribute( "aria-selected", String( option.value === select.value ) );
		menu.insertBefore( item, before );
		return item;
	};

	// data-picker-picked-first lists the chosen option after None, above the rest, as the image picker does; an optgroup's label heads its options.
	const pickedFirst = select.dataset.pickerPickedFirst !== undefined;
	const fill = () => {
		const end = menu.querySelector( ".admin-picker-none" );
		const put = ( node: Node ) => menu.insertBefore( node, end );
		const picked = pickedFirst ? [ ...select.options ].find( o => o.selected && o.value !== "" ) : undefined;
		const top = [ ...select.options ].filter( o => ( o.value === "" && optional ) || o === picked );

		top.forEach( option => addItem( option, end ) );
		if ( top.length > 0 && select.options.length > top.length ) {
			put( Object.assign( document.createElement( "hr" ), { className: "dropdown-divider", ariaHidden: "true" } ) );
		}

		const rest = ( option: Element ) => option instanceof HTMLOptionElement && option.value !== "" && option !== picked;
		for ( const child of select.children ) {
			if ( child instanceof HTMLOptGroupElement ) {
				const options = [ ...child.children ].filter( rest ) as HTMLOptionElement[];
				if ( options.length === 0 ) continue;

				put( Object.assign( document.createElement( "h6" ), { className: "dropdown-header", role: "presentation", textContent: child.label } ) );
				options.forEach( option => addItem( option, end ) );
			}
			else if ( rest( child ) ) {
				addItem( child as HTMLOptionElement, end );
			}
		}
	};
	const refill = () => {
		menu.querySelectorAll( "[role=option], .dropdown-divider, .dropdown-header" ).forEach( node => node.remove() );
		fill();
	};
	fill();

	// The id moves to the button so the label and the error list's links reach it.
	toggle.id = select.id || `admin-picker-${++count}`;
	select.removeAttribute( "id" );
	const label = document.querySelector<HTMLLabelElement>( `label[for="${toggle.id}"]` );
	if ( label ) {
		label.id ||= `${toggle.id}-label`;
		toggle.setAttribute( "aria-labelledby", `${label.id} ${toggle.id}` );
		menu.setAttribute( "aria-labelledby", label.id );
		label.addEventListener( "click", e => {
			e.preventDefault();
			toggle.focus();
		} );
	}
	if ( select.classList.contains( "input-validation-error" ) ) {
		toggle.classList.add( "input-validation-error" );
		toggle.setAttribute( "aria-invalid", "true" );
	}
	toggle.disabled = select.disabled;

	select.after( host );
	select.hidden = true;
	// Flipped above the button, the menu's top (and its search box) would sit under the sticky header; it opens below and the page scrolls to it.
	// In a table card or a scrolling dialog body, an absolutely placed menu is clipped; fixed placement lifts it out (as row menus do).
	const inTable = !!host.closest( ".admin-table-card, .modal-dialog-scrollable" );
	const dropdown = bootstrap.Dropdown.getOrCreateInstance( toggle, {
		popperConfig: config => ( {
			...config,
			...( inTable ? { strategy: "fixed" } : {} ),
			modifiers: [ ...( config.modifiers as object[] | undefined ?? [] ), { name: "flip", enabled: false } ]
		} )
	} );
	// Fixed, the menu's min-width of 100% would be the window's.
	if ( inTable ) {
		toggle.addEventListener( "show.bs.dropdown", () => { menu.style.minWidth = `${toggle.offsetWidth}px`; } );
	}
	const items = () => [ ...menu.querySelectorAll<HTMLButtonElement>( "[role=option]:not(:disabled):not([hidden])" ) ];

	// data-picker-search (its placeholder) adds a box that filters the options by every word typed.
	let search: HTMLInputElement | null = null;
	if ( select.dataset.pickerSearch ) {
		const box = document.createElement( "div" );
		box.className = "admin-picker-search";
		const input = search = document.createElement( "input" );
		input.type = "search";
		input.className = "form-control form-control-sm";
		input.placeholder = select.dataset.pickerSearch;
		input.setAttribute( "aria-label", select.dataset.pickerSearch );
		input.autocomplete = "off";
		box.append( input );
		menu.prepend( box );
		menu.insertAdjacentHTML( "beforeend", '<div class="admin-picker-none" hidden>No matches.</div>' );
		const none = menu.lastElementChild as HTMLDivElement;

		input.addEventListener( "input", () => {
			const words = input.value.toLowerCase().split( /\s+/ ).filter( Boolean );
			let shown = 0;
			menu.querySelectorAll<HTMLElement>( "[role=option]" ).forEach( item => {
				const match = words.every( word => ( item.textContent ?? "" ).toLowerCase().includes( word ) );
				item.hidden = !match;
				shown += match ? 1 : 0;
			} );
			none.hidden = shown > 0;
		} );

		input.addEventListener( "keydown", e => {
			if ( e.key === "ArrowDown" ) {
				e.preventDefault();
				items()[ 0 ]?.focus();
			}
			else if ( e.key === "Enter" ) {
				e.preventDefault();
				items()[ 0 ]?.click();
			}
		} );
	}

	const sync = () => {
		const chosen = select.selectedOptions[ 0 ];
		text.textContent = chosen?.text ?? "";
		if ( chosen?.dataset.chip ) {
			text.append( " ", chipOf( chosen.dataset.chip, chosen.dataset.chipTone ) );
		}
		toggle.classList.toggle( "admin-picker-empty", !chosen || chosen.value === "" );
		menu.querySelectorAll<HTMLElement>( "[role=option]" ).forEach( item => item.setAttribute( "aria-selected", String( item.dataset.value === select.value ) ) );
	};

	const choose = ( value: string ) => {
		if ( select.value !== value ) {
			select.value = value;
			select.dispatchEvent( new Event( "change", { bubbles: true } ) );
			sync();
		}
	};

	let typed = "";
	let typedAt = 0;
	// Like a native select: a run of keys matches a prefix, one key repeated cycles its matches.
	const typeAhead = ( key: string, open: boolean ) => {
		const now = Date.now();
		typed = now - typedAt > 500 ? key.toLowerCase() : typed + key.toLowerCase();
		typedAt = now;

		const list = items();
		const cycling = [ ...typed ].every( letter => letter === typed[ 0 ] );
		const prefix = cycling ? typed[ 0 ] : typed;
		const current = list.indexOf( ( open ? document.activeElement : menu.querySelector( "[aria-selected=true]" ) ) as HTMLButtonElement );
		const start = cycling ? current + 1 : Math.max( current, 0 );

		for ( let step = 0; step < list.length; step++ ) {
			const item = list[ ( start + step ) % list.length ];
			if ( ( item.textContent ?? "" ).trim().toLowerCase().startsWith( prefix ) ) {
				if ( open ) {
					item.focus();
				}
				else {
					choose( item.dataset.value ?? "" );
				}
				return;
			}
		}
	};

	// Bootstrap's capturing document handler would open the menu on its first item, so arrows on the closed button are caught on window first.
	window.addEventListener( "keydown", e => {
		if ( e.target === toggle && ( e.key === "ArrowDown" || e.key === "ArrowUp" ) && !menu.classList.contains( "show" ) ) {
			e.preventDefault();
			e.stopPropagation();
			dropdown.show();
		}
	}, true );

	toggle.addEventListener( "keydown", e => {
		if ( printable( e ) ) {
			e.preventDefault();
			typeAhead( e.key, false );
		}
	} );

	toggle.addEventListener( "shown.bs.dropdown", () => {
		if ( search ) {
			search.value = "";
			search.dispatchEvent( new Event( "input" ) );
		}

		// Popper places the menu after this event, so the scroll and focus wait a frame.
		requestAnimationFrame( () => {
			menu.scrollIntoView( { block: "nearest" } );
			( search ?? menu.querySelector<HTMLElement>( "[aria-selected=true]:not(:disabled)" ) ?? items()[ 0 ] )?.focus();
		} );
	} );

	menu.addEventListener( "keydown", e => {
		if ( e.target === search ) return;

		if ( printable( e ) ) {
			e.preventDefault();
			typeAhead( e.key, true );
		}
		else if ( e.key === "Home" || e.key === "End" ) {
			e.preventDefault();
			items().at( e.key === "Home" ? 0 : -1 )?.focus();
		}
	} );

	menu.addEventListener( "click", e => {
		const item = closest( e.target, "[role=option]" );
		if ( !item ) return;

		choose( item.dataset.value ?? "" );
		dropdown.hide();
		toggle.focus();
	} );

	select.addEventListener( "change", sync );
	// A page that changes the select's options dispatches this to redraw the menu.
	select.addEventListener( "picker:refresh", () => {
		refill();
		sync();
	} );
	if ( pickedFirst ) {
		toggle.addEventListener( "show.bs.dropdown", () => {
			refill();
			sync();
		} );
	}
	sync();
};

// An option's data-chip, e.g. "Edited", shown after its text in the menu and the button; data-chip-tone picks its colour (warning by default).
const chipOf = ( text: string, tone = "warning" ) => Object.assign( document.createElement( "span" ), { className: `badge rounded-pill admin-chip admin-chip-${tone} admin-picker-chip`, textContent: text } );

export function startPickers(): void {
	// Bootstrap closes a menu on Escape from a capturing document listener, so this runs first on window: the first Escape only clears the search.
	window.addEventListener( "keydown", e => {
		const box = closest<HTMLInputElement>( e.target, ".admin-picker-search input" );
		if ( e.key === "Escape" && box?.value ) {
			e.preventDefault();
			e.stopPropagation();
			box.value = "";
			box.dispatchEvent( new Event( "input" ) );
		}
	}, true );

	document.querySelectorAll<HTMLSelectElement>( "select[data-picker]" ).forEach( select => build( select ) );
}
