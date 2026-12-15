export function startSubmenus(): void {
	document.addEventListener( "click", e => {
		const toggle = closest<HTMLButtonElement>( e.target, "[data-submenu-toggle]" );
		const submenu = toggle?.closest<HTMLElement>( "[data-submenu]" );
		if ( !toggle || !submenu ) return;

		// Captured and stopped here, or Bootstrap's own document click handler closes the whole dropdown first.
		e.stopPropagation();
		setOpen( submenu, !submenu.classList.contains( "is-open" ) );
	}, true );

	// Captured so the arrows reach a flyout before Bootstrap's dropdown handles them.
	document.addEventListener( "keydown", e => {
		const submenu = closest<HTMLElement>( e.target, "[data-submenu]" );
		const toggle = submenu?.querySelector<HTMLButtonElement>( ":scope > [data-submenu-toggle]" );
		const panel = submenu ? panelOf( submenu ) : null;
		if ( !submenu || !toggle || !panel || !isFlyout( panel ) ) return;

		if ( e.key === "ArrowRight" && e.target === toggle ) {
			e.preventDefault();
			e.stopPropagation();
			setOpen( submenu, true );
			panel.querySelector<HTMLElement>( ".dropdown-item:not([hidden]):not(:disabled), [data-submenu-note]" )?.focus();
		}
		else if ( e.key === "ArrowLeft" && e.target !== toggle ) {
			e.preventDefault();
			e.stopPropagation();
			setOpen( submenu, false );
			toggle.focus();
		}
	}, true );

	// A flyout can also open on hover, which never passes through setOpen.
	document.addEventListener( "pointerover", e => {
		const submenu = closest<HTMLElement>( e.target, "[data-submenu]" );
		if ( submenu ) place( submenu );
	} );

	document.addEventListener( "hidden.bs.dropdown", e => {
		( e.target as Element | null )?.parentElement?.querySelectorAll<HTMLElement>( "[data-submenu].is-open" ).forEach( submenu => setOpen( submenu, false ) );
	} );
}

function setOpen( submenu: HTMLElement, open: boolean ): void {
	if ( open ) submenu.parentElement?.querySelectorAll<HTMLElement>( ":scope > [data-submenu].is-open" ).forEach( other => {
		if ( other !== submenu ) setOpen( other, false );
	} );
	if ( !open ) submenu.querySelectorAll<HTMLElement>( "[data-submenu].is-open" ).forEach( inner => setOpen( inner, false ) );
	submenu.classList.toggle( "is-open", open );
	submenu.querySelector( ":scope > [data-submenu-toggle]" )?.setAttribute( "aria-expanded", String( open ) );

	if ( open ) place( submenu );
}

function place( submenu: HTMLElement ): void {
	const panel = panelOf( submenu );
	if ( !panel || !isFlyout( panel ) ) return;

	submenu.classList.remove( "is-left" );
	panel.style.removeProperty( "translate" );
	panel.style.removeProperty( "max-height" );
	panel.style.removeProperty( "overflow-y" );
	if ( panel.offsetParent === null ) return;

	if ( panel.getBoundingClientRect().right > document.documentElement.clientWidth ) submenu.classList.add( "is-left" );

	const gap = 8;
	const room = document.documentElement.clientHeight - gap * 2;
	const rect = panel.getBoundingClientRect();
	if ( rect.height > room ) {
		panel.style.maxHeight = `${ room }px`;
		panel.style.overflowY = "auto";
	}
	const below = rect.top + Math.min( rect.height, room ) - ( document.documentElement.clientHeight - gap );
	if ( below > 0 ) panel.style.translate = `0 -${ Math.min( below, rect.top - gap ) }px`;
}

function panelOf( submenu: HTMLElement ): HTMLElement | null {
	return submenu.querySelector<HTMLElement>( ":scope > [data-submenu-panel]" );
}

function isFlyout( panel: HTMLElement ): boolean {
	return getComputedStyle( panel ).position === "absolute";
}

function closest<T extends Element>( target: EventTarget | null, selector: string ): T | null {
	return target instanceof Element ? target.closest<T>( selector ) : null;
}
