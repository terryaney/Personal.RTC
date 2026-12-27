import { closest, esc } from "./dom.js";

/*
	A <select data-picker> stays in the markup and drives a button and a listbox menu (RTC-05 pattern 14), on admin and the public site.
	data-picker="optional" lists the empty option as the first row; data-picker-search (its placeholder) adds a search box;
	data-picker-typed offers "Use '{typed}'" when the search matches nothing, and data-picker-none replaces "No matches."; data-picker-columns puts each option group in its own column;
	data-picker-picked-first lists the chosen option first; data-picker-source (a URL) searches the server with ?q=, replacing the options; data-picker-class, data-picker-button and data-picker-menu add classes to those parts.
	A select with multiple turns each option on or off and stays open, its button showing the one that is on, "3 Employees" (data-picker-many) for more, or data-picker-all for none.
	An option's data-note is a second line, data-chip (with data-chip-tone) a chip after it.
*/

/** The class names one stylesheet gives the picker's parts. */
export interface PickerLook {
	host: string;
	toggle: string;
	menu: string;
	dot: string;
	label: string;
	note: string;
	chip: string;
	search: string;
	none: string;
	empty: string;
	cols: string;
	head: string;
	/** Containers that would clip an absolutely placed menu; a picker inside one places its menu fixed. */
	fixedIn: string;
}

export const adminLook: PickerLook = {
	host: "admin-picker",
	toggle: "admin-picker-toggle",
	menu: "admin-menu admin-picker-menu",
	dot: "admin-picker-dot",
	label: "admin-picker-label",
	note: "admin-picker-note",
	chip: "admin-picker-chip",
	search: "admin-picker-search",
	none: "admin-picker-none",
	empty: "admin-picker-empty",
	cols: "admin-picker-cols",
	head: "admin-picker-head",
	fixedIn: ".admin-table-card, .modal-dialog-scrollable, [data-log-editor]"
};

export const publicLook: PickerLook = {
	host: "rtc-pick",
	toggle: "rtc-pick-toggle",
	menu: "rtc-pick-menu",
	dot: "rtc-pick-dot",
	label: "rtc-pick-label",
	note: "",
	chip: "",
	search: "rtc-pick-search",
	none: "rtc-pick-none text-secondary fw-normal",
	empty: "is-empty",
	cols: "rtc-pick-cols",
	head: "rtc-pick-head",
	fixedIn: ".rtc-pick-rate, .modal-dialog-scrollable"
};

interface SourceOption { value: string; text: string; note: string | null; chip: string | null; chipTone: string | null }

export interface PickerOptions {
	/** HTML for a control at the right of the last column's header (data-picker-columns); clicks on it leave the menu open. */
	headControl?: ( select: HTMLSelectElement ) => string;
}

interface FitState {
	placement: string;
	reset: boolean;
	options: { strategy: string };
	elements: { reference: Element; popper: HTMLElement };
	rects: { popper: { height: number } };
	styles: { popper?: Record<string, string> };
}

const edge = 8;
const sides = new WeakMap<HTMLElement, "top" | "bottom">();
const caps = new WeakMap<HTMLElement, number>();

/** The window's top and bottom, narrowed by any scrolling ancestor that clips an absolutely placed menu. */
const bounds = ( menu: HTMLElement, fixed: boolean ) => {
	let top = 0;
	let bottom = document.documentElement.clientHeight;
	const parent = menu.offsetParent;

	for ( let el = menu.parentElement; !fixed && parent && el && el !== document.body; el = el.parentElement ) {
		// Only an ancestor at or above the menu's containing block clips it.
		if ( !el.contains( parent ) || getComputedStyle( el ).overflowY === "visible" ) continue;
		const box = el.getBoundingClientRect();
		top = Math.max( top, box.top + el.clientTop );
		bottom = Math.min( bottom, box.top + el.clientTop + el.clientHeight );
	}
	return { top, bottom };
};

/** Opens below when the menu fits on screen, else above when it fits there, else toward the larger space with a scrolling menu cut to fit; the side holds while the menu still fits there. */
const fitWindow = {
	name: "pickerFit",
	enabled: true,
	phase: "main",
	effect: ( { state }: { state: FitState } ) => {
		const menu = state.elements.popper;
		sides.delete( menu );
		menu.style.maxHeight = "";
		caps.set( menu, parseFloat( getComputedStyle( menu ).maxHeight ) || Infinity );
	},
	fn: ( { state }: { state: FitState } ) => {
		const menu = state.elements.popper;
		const button = state.elements.reference.getBoundingClientRect();
		const area = bounds( menu, state.options.strategy === "fixed" );
		const below = area.bottom - button.bottom - edge;
		const above = button.top - area.top - edge;
		const natural = Math.min( caps.get( menu ) ?? Infinity, menu.scrollHeight + menu.offsetHeight - menu.clientHeight );

		let side = sides.get( menu );
		if ( !side || natural > ( side === "bottom" ? below : above ) ) {
			side = natural <= below ? "bottom" : natural <= above ? "top" : below >= above ? "bottom" : "top";
			sides.set( menu, side );
		}

		const room = Math.max( side === "bottom" ? below : above, 0 );
		const cut = natural > room && /auto|scroll/.test( getComputedStyle( menu ).overflowY );
		state.styles.popper = { ...state.styles.popper, maxHeight: cut ? `${ room }px` : "" };
		state.rects.popper.height = cut ? room : natural;

		const [ , variation ] = state.placement.split( "-" );
		const placement = variation ? `${ side }-${ variation }` : side;
		if ( state.placement !== placement ) {
			state.placement = placement;
			state.reset = true;
		}
	}
};

/** Bootstrap's dropdown with pickerFit's placement in place of its flip, fixed when the menu would be clipped. */
export const pickerPopper = ( fixed: boolean ) => ( config: bootstrap.PopperConfig ): bootstrap.PopperConfig => ( {
	...config,
	...( fixed ? { strategy: "fixed" as const } : {} ),
	modifiers: [ ...( config.modifiers as unknown[] | undefined ?? [] ), { name: "flip", enabled: false }, fitWindow ]
} );

const pickers = new Map<HTMLSelectElement, () => void>();
const printable = ( e: KeyboardEvent ) => e.key.length === 1 && e.key !== " " && !e.altKey && !e.ctrlKey && !e.metaKey;
const classes = ( list: string | undefined ) => ( list ?? "" ).split( " " ).filter( Boolean );
const chipHtml = ( look: PickerLook, text: string, tone = "warning" ) => `<span class="badge rounded-pill admin-chip admin-chip-${ esc( tone ) } ${ look.chip }">${ esc( text ) }</span>`;
let count = 0;
let listening = false;

const listen = () => {
	if ( listening ) return;
	listening = true;

	// Bootstrap's capturing document handlers close the menu on Escape and open a closed one on its first item, so these run first on window.
	window.addEventListener( "keydown", e => {
		const box = closest<HTMLInputElement>( e.target, "[data-picker-find]" );
		if ( e.key === "Escape" && box?.value ) {
			e.preventDefault();
			e.stopPropagation();
			box.value = "";
			box.dispatchEvent( new Event( "input" ) );
			return;
		}

		const toggle = closest<HTMLButtonElement>( e.target, "[data-picker-toggle]" );
		if ( toggle && ( e.key === "ArrowDown" || e.key === "ArrowUp" ) && toggle.getAttribute( "aria-expanded" ) !== "true" ) {
			e.preventDefault();
			e.stopPropagation();
			bootstrap.Dropdown.getOrCreateInstance( toggle ).show();
		}
	}, true );
};

/** Builds the picker for one select; a select already built is left alone. */
export function makePicker( select: HTMLSelectElement, look: PickerLook, options: PickerOptions = {} ): void {
	if ( pickers.has( select ) ) return;
	listen();

	const optional = select.dataset.picker === "optional";
	const typed = select.dataset.pickerTyped !== undefined;
	const columns = select.dataset.pickerColumns !== undefined;
	const pickedFirst = select.dataset.pickerPickedFirst !== undefined;

	const host = document.createElement( "div" );
	host.className = `dropdown ${ look.host }`;
	host.innerHTML = `<button type="button" class="form-select ${ look.toggle }" data-bs-toggle="dropdown" data-picker-toggle aria-haspopup="listbox" aria-expanded="false"><span></span></button>`
		+ `<div class="dropdown-menu ${ look.menu }${ columns ? " dropdown-menu-end" : "" }" role="listbox"></div>`;
	const toggle = host.firstElementChild as HTMLButtonElement;
	const text = toggle.firstElementChild as HTMLSpanElement;
	const menu = host.lastElementChild as HTMLDivElement;
	host.classList.add( ...classes( select.dataset.pickerClass ) );
	toggle.classList.add( ...classes( select.dataset.pickerButton ) );
	menu.classList.add( ...classes( select.dataset.pickerMenu ) );
	if ( select.multiple ) {
		toggle.dataset.bsAutoClose = "outside";
		menu.setAttribute( "aria-multiselectable", "true" );
	}

	let search: HTMLInputElement | null = null;
	let searchBox: HTMLElement | null = null;
	if ( select.dataset.pickerSearch ) {
		const placeholder = esc( select.dataset.pickerSearch );
		menu.innerHTML = `<div class="${ look.search }"><input type="search" class="form-control form-control-sm" data-picker-find placeholder="${ placeholder }" aria-label="${ placeholder }" autocomplete="off"></div>`;
		searchBox = menu.firstElementChild as HTMLElement;
		search = searchBox.firstElementChild as HTMLInputElement;
	}

	const item = ( option: HTMLOptionElement ) =>
		`<button type="button" class="dropdown-item" role="option" tabindex="-1" data-value="${ esc( option.value ) }" aria-selected="${ select.multiple ? option.selected : option.value === select.value }"${ option.disabled ? " disabled" : "" }${ option.dataset.found === undefined ? "" : " data-found" }>`
		+ `<span class="${ look.dot }" aria-hidden="true"></span><span class="${ look.label }">${ esc( option.text ) }${ option.dataset.note ? `<small class="${ look.note }">${ esc( option.dataset.note ) }</small>` : "" }</span>`
		+ `${ option.dataset.chip ? chipHtml( look, option.dataset.chip, option.dataset.chipTone ) : "" }</button>`;
	const header = ( group: HTMLOptGroupElement ) => `<h6 class="dropdown-header" role="presentation">${ esc( group.label ) }</h6>`;
	const divider = '<hr class="dropdown-divider" aria-hidden="true">';

	const fill = (): string => {
		if ( columns ) {
			const groups = [ ...select.children ].filter( ( g ): g is HTMLOptGroupElement => g instanceof HTMLOptGroupElement && g.children.length > 0 );
			const control = options.headControl?.( select ) ?? "";
			const head = ( group: HTMLOptGroupElement, i: number ) => i === groups.length - 1 && control
				? `<div class="dropdown-header ${ look.head }" role="presentation"><span>${ esc( group.label ) }</span><span data-picker-control>${ control }</span></div>`
				: header( group );

			return `<div class="${ look.cols }" style="--cols:${ groups.length }">${ groups.map( ( g, i ) => `<div>${ head( g, i ) }${ [ ...g.children ].filter( o => !( o as HTMLOptionElement ).hidden ).map( o => item( o as HTMLOptionElement ) ).join( "" ) }</div>` ).join( "" ) }</div>`;
		}

		const shown = [ ...select.options ].filter( o => !o.hidden );
		const picked = pickedFirst ? shown.find( o => o.selected && o.value !== "" ) : undefined;
		const top = shown.filter( o => ( o.value === "" && optional ) || o === picked );
		const rest = ( node: Element ): node is HTMLOptionElement => node instanceof HTMLOptionElement && node.value !== "" && node !== picked && !node.hidden;
		let html = top.map( item ).join( "" ) + ( top.length > 0 && shown.length > top.length ? divider : "" );

		let split = false;
		for ( const child of select.children ) {
			if ( child instanceof HTMLHRElement ) {
				split = html !== "";
			}
			else if ( child instanceof HTMLOptGroupElement ) {
				const list = [ ...child.children ].filter( rest );
				if ( list.length ) html += header( child ) + list.map( item ).join( "" );
			}
			else if ( rest( child ) ) {
				html += ( split ? divider : "" ) + item( child );
				split = false;
			}
		}

		return html;
	};

	const refill = () => {
		menu.replaceChildren( ...( searchBox ? [ searchBox ] : [] ) );
		menu.insertAdjacentHTML( "beforeend", fill() + ( search ? "<div data-picker-extra></div>" : "" ) );
	};

	// The id moves to the button so the label and the error list's links reach it.
	toggle.id = select.id || `picker-${ ++count }`;
	select.removeAttribute( "id" );
	const label = document.querySelector<HTMLLabelElement>( `label[for="${ toggle.id }"]` );
	if ( label ) {
		label.id ||= `${ toggle.id }-label`;
		toggle.setAttribute( "aria-labelledby", `${ label.id } ${ toggle.id }` );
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

	const fixed = !!select.closest( look.fixedIn );
	select.after( host );
	select.hidden = true;

	const dropdown = bootstrap.Dropdown.getOrCreateInstance( toggle, { popperConfig: pickerPopper( fixed ) } );
	const items = () => [ ...menu.querySelectorAll<HTMLButtonElement>( "[role=option]:not(:disabled):not([hidden])" ) ];
	const markOn = ( option: HTMLElement | undefined ) => {
		menu.querySelectorAll( ".rtc-enter-pick" ).forEach( o => o.classList.remove( "rtc-enter-pick" ) );
		option?.classList.add( "rtc-enter-pick" );
		option?.setAttribute( "data-enter", select.multiple ? "Add" : "Choose" );
	};
	const markNext = () => markOn( search?.value.trim() ? items()[ 0 ] : undefined );

	const source = select.dataset.pickerSource;
	let answered: string | null = null;

	const filter = () => {
		const query = search?.value.trim() ?? "";
		const words = query.toLowerCase().split( /\s+/ ).filter( Boolean );
		let shown = 0;

		menu.querySelectorAll<HTMLElement>( "[role=option]:not([data-typed])" ).forEach( option => {
			// The server also matches what a row doesn't show, so its answer to this search is never filtered again.
			const match = option.dataset.found !== undefined && answered === query || words.every( word => ( option.textContent ?? "" ).toLowerCase().includes( word ) );
			option.hidden = !match;
			shown += match ? 1 : 0;
		} );
		menu.querySelectorAll<HTMLElement>( ".dropdown-header" ).forEach( head => {
			let any = false;
			for ( let next = head.nextElementSibling; next?.matches( "[role=option]" ); next = next.nextElementSibling ) {
				any ||= !( next as HTMLElement ).hidden;
			}
			head.hidden = !any;
		} );

		const extra = menu.querySelector<HTMLElement>( "[data-picker-extra]" );
		if ( !extra ) return;

		extra.innerHTML = words.length === 0 || shown > 0 ? "" : source && answered !== query ? `<div class="${ look.none }">Searching...</div>` : typed
			? `<button type="button" class="dropdown-item" role="option" tabindex="-1" aria-selected="false" data-typed><span class="${ look.dot }" aria-hidden="true"></span><span class="${ look.label }">Use '${ esc( query ) }'</span></button>`
			: `<div class="${ look.none }">${ esc( select.dataset.pickerNone ?? "No matches." ) }</div>`;
	};

	let wait = 0;
	let asked = 0;
	const load = () => {
		if ( !source ) return;
		window.clearTimeout( wait );
		const query = search?.value.trim() ?? "";
		const mine = ++asked;
		wait = window.setTimeout( async () => {
			try {
				const url = new URL( source, location.href );
				url.searchParams.set( "q", query );
				const response = await fetch( url, { headers: { Accept: "application/json" } } );
				if ( !response.ok || response.redirected || mine !== asked ) return;
				const found = await response.json() as SourceOption[];
				if ( mine !== asked ) return;

				const chosen = select.selectedOptions[ 0 ];
				const listed = found.map( o => {
					const option = chosen?.value === o.value ? chosen : new Option( o.text, o.value );
					option.dataset.found = "";
					if ( o.note ) option.dataset.note = o.note;
					if ( o.chip ) {
						option.dataset.chip = o.chip;
						option.dataset.chipTone = o.chipTone ?? "";
					}
					return option;
				} );
				const kept = [ ...select.options ].filter( o => o.value === "" || o === chosen && !listed.includes( o ) );
				kept.forEach( o => { delete o.dataset.found; } );
				const value = select.value;
				select.replaceChildren( ...kept, ...listed );
				select.value = value;

				answered = query;
				[ ...menu.children ].filter( child => child !== searchBox ).forEach( child => child.remove() );
				menu.insertAdjacentHTML( "beforeend", fill() + "<div data-picker-extra></div>" );
				filter();
				markNext();
				dropdown.update();
			}
			catch {
				// The next keystroke searches again.
			}
		}, query ? 200 : 0 );
	};

	if ( search ) {
		const box = search;
		box.addEventListener( "input", () => {
			load();
			filter();
			markNext();
			// Above the button, a shorter list would otherwise leave a gap between the menu and the button.
			dropdown.update();
		} );
		box.addEventListener( "keydown", e => {
			if ( e.key === "ArrowDown" ) {
				e.preventDefault();
				items()[ 0 ]?.focus();
			}
			else if ( e.key === "Enter" ) {
				e.preventDefault();
				if ( !box.value.trim() ) {
					dropdown.hide();
					toggle.focus();
				}
				else items()[ 0 ]?.click();
			}
		} );
		box.addEventListener( "focus", markNext );
		menu.addEventListener( "focusin", e => {
			const option = closest<HTMLButtonElement>( e.target, "[role=option]" );
			if ( option && !option.disabled ) markOn( option );
		} );
		// Bootstrap reads arrows and Escape in the capture phase at the document, before the toggle, filter or rows hear them.
		window.addEventListener( "keydown", e => {
			const target = e.target as Element;
			if ( target === toggle ) {
				if ( !printable( e ) && e.key !== "ArrowDown" ) return;
				e.preventDefault();
				e.stopPropagation();
				if ( !menu.classList.contains( "show" ) ) dropdown.show();
				box.focus();
				if ( printable( e ) ) {
					box.value += e.key;
					box.dispatchEvent( new Event( "input" ) );
				}
				return;
			}

			const fromRow = menu.contains( target ) && target.matches( "[role=option]" );
			const escape = e.key === "Escape" && ( fromRow || target === box && !!box.value );
			const up = e.key === "ArrowUp" && fromRow && target === items()[ 0 ];
			if ( !escape && !up ) return;

			e.preventDefault();
			e.stopPropagation();
			if ( escape && box.value ) {
				box.value = "";
				box.dispatchEvent( new Event( "input" ) );
			}
			box.focus();
		}, true );
	}

	const syncMany = () => {
		const chosen = [ ...select.selectedOptions ];
		text.textContent = chosen.length > 1 ? `${ chosen.length } ${ select.dataset.pickerMany }` : chosen[ 0 ]?.text ?? select.dataset.pickerAll ?? "";
		toggle.disabled = select.disabled;
		menu.querySelectorAll<HTMLElement>( "[role=option]" ).forEach( option => option.setAttribute( "aria-selected", String( chosen.some( o => o.value === option.dataset.value ) ) ) );
	};

	const sync = () => {
		if ( select.multiple ) {
			syncMany();
			return;
		}

		const chosen = select.selectedOptions[ 0 ];
		text.textContent = chosen?.text ?? "";
		if ( chosen?.dataset.chip ) {
			text.insertAdjacentHTML( "beforeend", ` ${ chipHtml( look, chosen.dataset.chip, chosen.dataset.chipTone ) }` );
		}
		toggle.classList.toggle( look.empty, !chosen || ( chosen.value === "" && chosen.dataset.pickerChoice === undefined ) );
		toggle.disabled = select.disabled;
		menu.querySelectorAll<HTMLElement>( "[role=option]" ).forEach( option => option.setAttribute( "aria-selected", String( option.dataset.value === select.value ) ) );
	};

	const choose = ( value: string ) => {
		if ( select.multiple ) {
			const option = [ ...select.options ].find( o => o.value === value );
			if ( !option ) return;
			option.selected = !option.selected;
			select.dispatchEvent( new Event( "change", { bubbles: true } ) );
			return;
		}
		if ( select.value !== value ) {
			select.value = value;
			select.dispatchEvent( new Event( "change", { bubbles: true } ) );
		}
		sync();
	};

	let typedKeys = "";
	let typedAt = 0;
	// Like a native select: a run of keys matches a prefix, one key repeated cycles its matches.
	const typeAhead = ( key: string, open: boolean ) => {
		const now = Date.now();
		typedKeys = now - typedAt > 500 ? key.toLowerCase() : typedKeys + key.toLowerCase();
		typedAt = now;

		const list = items();
		const cycling = [ ...typedKeys ].every( letter => letter === typedKeys[ 0 ] );
		const prefix = cycling ? typedKeys[ 0 ] : typedKeys;
		const current = list.indexOf( ( open ? document.activeElement : menu.querySelector( "[aria-selected=true]" ) ) as HTMLButtonElement );
		const start = cycling ? current + 1 : Math.max( current, 0 );

		for ( let step = 0; step < list.length; step++ ) {
			const option = list[ ( start + step ) % list.length ];
			if ( ( option.textContent ?? "" ).trim().toLowerCase().startsWith( prefix ) ) {
				if ( open ) {
					option.focus();
				}
				else {
					choose( option.dataset.value ?? "" );
				}
				return;
			}
		}
	};

	toggle.addEventListener( "keydown", e => {
		if ( printable( e ) && !select.multiple ) {
			e.preventDefault();
			typeAhead( e.key, false );
		}
	} );

	toggle.addEventListener( "show.bs.dropdown", () => {
		if ( search ) search.value = "";
		answered = null;
		refill();
		filter();
		markNext();
		sync();
		load();
		// Fixed, the menu's min-width of 100% would be the window's.
		if ( fixed ) menu.style.minWidth = `${ toggle.offsetWidth }px`;
	} );

	toggle.addEventListener( "shown.bs.dropdown", () => {
		// Popper places the menu after this event, so the focus waits a frame.
		requestAnimationFrame( () => {
			( search ?? menu.querySelector<HTMLElement>( "[aria-selected=true]:not(:disabled)" ) ?? items()[ 0 ] )?.focus();
		} );
	} );

	menu.addEventListener( "keydown", e => {
		if ( e.target === search || closest( e.target, "[data-picker-control]" ) ) return;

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
		// A click on the control (or its label) would otherwise reach Bootstrap's outside-click check and close the menu.
		if ( closest( e.target, "[data-picker-control]" ) ) {
			e.stopPropagation();
			return;
		}

		const option = closest<HTMLButtonElement>( e.target, "[role=option]" );
		if ( !option || option.disabled ) return;

		if ( option.dataset.typed !== undefined && search ) {
			const value = search.value.trim();
			if ( ![ ...select.options ].some( o => o.value === value ) ) select.add( new Option( value, value ) );
			option.dataset.value = value;
		}

		choose( option.dataset.value ?? "" );
		if ( select.multiple ) return;
		dropdown.hide();
		toggle.focus();
	} );

	const refresh = () => {
		refill();
		sync();
	};

	select.addEventListener( "change", sync );
	// A page that changes the select's options dispatches this to redraw the picker.
	select.addEventListener( "picker:refresh", refresh );
	pickers.set( select, refresh );
	refresh();
}

/** Builds a picker for every select[data-picker] in scope. */
export function startPickers( look: PickerLook, scope: ParentNode = document ): void {
	scope.querySelectorAll<HTMLSelectElement>( "select[data-picker]" ).forEach( select => makePicker( select, look ) );
}

/** Redraws every picker from its select after a script changed the options or the value, forgetting pickers no longer on the page. */
export function syncPickers(): void {
	pickers.forEach( ( refresh, select ) => {
		if ( select.isConnected ) refresh();
		else pickers.delete( select );
	} );
}
