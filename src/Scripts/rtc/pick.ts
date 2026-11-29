/*
	The public site's picker (RTC-05 pattern 14 on rtc.css): a hidden <select> drives a button and a listbox menu.
	data-pick ("optional" lists the empty option as None), data-pick-search (its placeholder) adds a search box,
	data-pick-typed offers "Use '…'" when nothing matches, data-pick-columns puts each option group in its own column,
	and data-guest-fee ("on" or "off", with data-k) puts a guest's Guest Fee switch in the first column's header.
*/

export const esc = ( value: string ): string =>
	value.replace( /[&<>"']/g, c => ( { "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;" }[ c ]! ) );

const noFlip = ( config: bootstrap.PopperConfig ): bootstrap.PopperConfig => ( {
	...config,
	modifiers: [ ...( config.modifiers as unknown[] ?? [] ), { name: "flip", enabled: false } ]
} );

export const popper = ( fixed: boolean ) => ( config: bootstrap.PopperConfig ): bootstrap.PopperConfig => ( { ...noFlip( config ), ...( fixed ? { strategy: "fixed" as const } : {} ) } );

const pickers = new Map<HTMLSelectElement, () => void>();

/** Redraws every picker's button from its select, forgetting pickers no longer on the page. */
export function syncPickers(): void {
	pickers.forEach( ( sync, select ) => {
		if ( select.isConnected ) sync();
		else pickers.delete( select );
	} );
}

/** @param fixed lifts the menu out of a scrolling menu that would clip it. */
export function makePicker( select: HTMLSelectElement, fixed = false ): void {
	const optional = select.dataset.pick === "optional";
	const typed = select.dataset.pickTyped !== undefined;
	const columns = select.dataset.pickColumns !== undefined;

	const host = document.createElement( "div" );
	host.className = "dropdown rtc-pick";
	host.innerHTML = `<button type="button" class="form-select rtc-pick-toggle${ select.classList.contains( "rtc-num" ) ? " rtc-num" : "" }" data-bs-toggle="dropdown" aria-haspopup="listbox" aria-expanded="false"><span></span></button><div class="dropdown-menu rtc-pick-menu${ columns ? " dropdown-menu-end" : "" }" role="listbox"></div>`;

	const button = host.firstElementChild as HTMLButtonElement;
	const text = button.firstElementChild as HTMLElement;
	const menu = host.lastElementChild as HTMLElement;
	let search: HTMLInputElement | null = null;
	let list = menu;

	if ( select.dataset.pickSearch ) {
		menu.innerHTML = `<div class="rtc-pick-search"><input type="search" class="form-control form-control-sm" placeholder="${ esc( select.dataset.pickSearch ) }" aria-label="${ esc( select.dataset.pickSearch ) }" autocomplete="off"></div><div></div>`;
		search = menu.querySelector( "input" );
		list = menu.lastElementChild as HTMLElement;
	}

	button.id = `${ select.id }Btn`;
	const label = document.querySelector<HTMLLabelElement>( `label[for="${ select.id }"]` );

	if ( label ) {
		label.htmlFor = button.id;
		menu.setAttribute( "aria-label", label.textContent!.trim() );
	}

	select.after( host );
	select.hidden = true;

	const dropdown = bootstrap.Dropdown.getOrCreateInstance( button, { popperConfig: popper( fixed ) } );
	if ( fixed ) button.addEventListener( "show.bs.dropdown", () => { menu.style.minWidth = `${ button.offsetWidth }px`; } );

	const item = ( o: HTMLOptionElement ): string =>
		`<button type="button" class="dropdown-item" role="option" data-value="${ esc( o.value ) }" aria-selected="${ o.value === select.value }"${ o.disabled ? " disabled" : "" }><span class="rtc-pick-dot" aria-hidden="true"></span><span class="rtc-pick-label">${ esc( o.text ) }${ o.dataset.note ? `<small>${ esc( o.dataset.note ) }</small>` : "" }</span></button>`;

	const shown = (): HTMLElement[] => [ ...list.querySelectorAll<HTMLElement>( ":scope > [role=option]:not([hidden])" ) ];

	const filter = (): void => {
		const query = search ? search.value.trim() : "";
		const words = query.toLowerCase().split( /\s+/ ).filter( Boolean );

		list.querySelectorAll<HTMLElement>( ":scope > [role=option]" ).forEach( o => { o.hidden = !words.every( w => o.textContent!.toLowerCase().includes( w ) ); } );
		list.querySelectorAll<HTMLElement>( ":scope > .dropdown-header" ).forEach( header => {
			let any = false;

			for ( let next = header.nextElementSibling; next && next.matches( "[role=option]" ); next = next.nextElementSibling ) {
				any ||= !( next as HTMLElement ).hidden;
			}

			header.hidden = !any;
		} );

		const extra = list.querySelector<HTMLElement>( ".rtc-pick-extra" );
		const none = words.length > 0 && shown().length === 0;

		if ( extra ) extra.innerHTML = !none ? "" : typed
			? `<button type="button" class="dropdown-item" role="option" aria-selected="false" data-typed><span class="rtc-pick-dot" aria-hidden="true"></span><span class="rtc-pick-label">Use '${ esc( query ) }'</span></button>`
			: "<div class=\"rtc-pick-none text-secondary fw-normal\">No matches.</div>";
	};

	const fill = (): void => {
		const groups = [ ...select.children ].filter( ( g ): g is HTMLOptGroupElement => g instanceof HTMLOptGroupElement && g.children.length > 0 );

		if ( columns ) {
			const fee = select.dataset.guestFee;
			const head = ( g: HTMLOptGroupElement, i: number ): string => i === 0 && fee
				? `<div class="dropdown-header rtc-gf" role="presentation"><span>${ esc( g.label ) }</span><span class="form-check form-switch"><input class="form-check-input" type="checkbox" role="switch" id="${ select.id }Gf" data-gf="${ select.dataset.k }"${ fee === "on" ? " checked" : "" }><label class="form-check-label" for="${ select.id }Gf">Guest Fee</label></span></div>`
				: `<h6 class="dropdown-header" role="presentation">${ esc( g.label ) }</h6>`;

			list.innerHTML = `<div class="rtc-pick-cols" style="--cols:${ groups.length }">${ groups.map( ( g, i ) => `<div>${ head( g, i ) }${ [ ...g.children ].map( o => item( o as HTMLOptionElement ) ).join( "" ) }</div>` ).join( "" ) }</div>`;
			return;
		}

		let html = "";

		for ( const child of select.children ) {
			if ( child instanceof HTMLOptGroupElement ) {
				if ( child.children.length ) html += `<h6 class="dropdown-header" role="presentation">${ esc( child.label ) }</h6>${ [ ...child.children ].map( o => item( o as HTMLOptionElement ) ).join( "" ) }`;
			}
			else if ( ( child as HTMLOptionElement ).value !== "" || optional ) {
				html += item( child as HTMLOptionElement );
			}
		}

		list.innerHTML = `${ html }<div class="rtc-pick-extra"></div>`;
		filter();
	};

	if ( search ) {
		const box = search;
		box.addEventListener( "input", filter );
		box.addEventListener( "keydown", e => {
			if ( e.key === "ArrowDown" ) {
				e.preventDefault();
				( shown()[ 0 ] ?? list.querySelector<HTMLElement>( "[data-typed]" ) )?.focus();
			}
			else if ( e.key === "Enter" ) {
				e.preventDefault();
				( list.querySelector<HTMLElement>( "[data-typed]" ) ?? shown()[ 0 ] )?.click();
			}
		} );
	}

	const sync = (): void => {
		const chosen = select.selectedOptions[ 0 ];
		text.textContent = chosen ? chosen.text : "";
		button.classList.toggle( "is-empty", !chosen || chosen.value === "" );
	};

	button.addEventListener( "show.bs.dropdown", () => {
		if ( search ) search.value = "";
		fill();
	} );

	button.addEventListener( "shown.bs.dropdown", () => requestAnimationFrame( () =>
		( search ?? menu.querySelector<HTMLElement>( "[aria-selected=true]:not(:disabled)" ) ?? menu.querySelector<HTMLElement>( "[role=option]:not(:disabled)" ) )?.focus() ) );

	// A click on the switch's label would otherwise reach Bootstrap's outside-click check and close the menu.
	menu.addEventListener( "click", e => {
		if ( ( e.target as Element ).closest( ".rtc-gf" ) ) e.stopPropagation();
	} );

	menu.addEventListener( "click", e => {
		const option = ( e.target as Element ).closest<HTMLButtonElement>( "[role=option]" );
		if ( !option || option.disabled ) return;

		if ( option.dataset.typed !== undefined && search ) {
			const value = search.value.trim();
			select.add( new Option( value, value ) );
			option.dataset.value = value;
		}

		if ( select.value !== option.dataset.value ) {
			select.value = option.dataset.value!;
			select.dispatchEvent( new Event( "change", { bubbles: true } ) );
		}

		sync();
		dropdown.hide();
		button.focus();
	} );

	pickers.set( select, sync );
	sync();
}
