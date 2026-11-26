import { closest } from "./dom.js";

const phone = matchMedia( "(max-width: 767.98px)" );

let panel: HTMLElement | null = null;
let offcanvas: bootstrap.Offcanvas | null = null;
let current: string | null = null;
let opener: HTMLElement | null = null;

const isOpen = (): boolean => !!panel && ( panel.classList.contains( "show" ) || panel.classList.contains( "showing" ) );

// The layout's #admin-panel holds one pane per data-panel-pane; a data-panel-open button shows its pane, one at a time.
export function startSidePanel(): void {
	panel = document.getElementById( "admin-panel" );
	if ( !panel ) return;

	offcanvas = bootstrap.Offcanvas.getOrCreateInstance( panel );

	// Switching the side just before show() animates from the old side, so it's set while closed.
	const place = () => {
		if ( !panel || isOpen() ) return;
		panel.classList.toggle( "offcanvas-end", !phone.matches );
		panel.classList.toggle( "offcanvas-bottom", phone.matches );
	};
	place();
	phone.addEventListener( "change", place );
	panel.addEventListener( "hidden.bs.offcanvas", place );

	const head = document.querySelector<HTMLElement>( "body > header" );
	if ( head ) {
		const setTop = () => document.documentElement.style.setProperty( "--admin-head-h", `${head.getBoundingClientRect().height}px` );
		setTop();
		new ResizeObserver( setTop ).observe( head );
	}

	panel.addEventListener( "hidden.bs.offcanvas", () => {
		current = null;
		markButtons();
		opener?.focus();
	} );

	document.addEventListener( "click", e => {
		const button = closest( e.target, "[data-panel-open]" );
		if ( button?.dataset.panelOpen ) openPane( button.dataset.panelOpen, button, true );
	} );

	// Moving into any other field closes a text box's pane, so it never looks tied to the wrong box.
	document.addEventListener( "focusin", e => {
		const editor = opener?.closest( ".admin-text-editor" );
		const field = e.target instanceof Element ? e.target.closest( "input, textarea, select" ) : null;
		if ( !editor || !field || editor.contains( field ) || panel?.contains( field ) || !isOpen() ) return;

		opener = null;
		offcanvas?.hide();
	} );
}

/** Shows a pane; with toggle, the button of the pane already showing closes the panel instead. */
export function openPane( id: string, from: HTMLElement | null, toggle = false ): void {
	const pane = panel?.querySelector<HTMLElement>( `[data-panel-pane="${id}"]` );
	if ( !panel || !offcanvas || !pane ) return;

	if ( toggle && isOpen() && current === id && ( opener === from || !from?.closest( ".admin-text-editor" ) ) ) {
		offcanvas.hide();
		return;
	}

	opener = from;
	current = id;
	panel.querySelectorAll<HTMLElement>( "[data-panel-pane]" ).forEach( p => p.hidden = p !== pane );

	const title = panel.querySelector( "#admin-panel-title" );
	if ( title ) {
		const icon = document.createElementNS( "http://www.w3.org/2000/svg", "svg" );
		icon.setAttribute( "aria-hidden", "true" );
		const use = document.createElementNS( "http://www.w3.org/2000/svg", "use" );
		use.setAttribute( "href", `#${pane.dataset.panelIcon ?? ""}` );
		icon.append( use );
		title.replaceChildren( icon, pane.dataset.panelTitle ?? "" );
	}
	panel.querySelector( ".offcanvas-body" )?.scrollTo( 0, 0 );
	markButtons();

	if ( !isOpen() ) offcanvas.show();
}

/** On a phone the panel covers the page, so it closes before the page takes focus back; elsewhere it stays open. */
export function closePanelOnPhone(): Promise<void> {
	if ( !panel || !offcanvas || !phone.matches || !isOpen() ) return Promise.resolve();

	const closing = panel;
	opener = null;
	return new Promise( resolve => {
		closing.addEventListener( "hidden.bs.offcanvas", () => resolve(), { once: true } );
		offcanvas?.hide();
	} );
}

// A pane opened from a text box's heading row belongs to that box: only its button shows active.
function markButtons(): void {
	const editor = opener?.closest( ".admin-text-editor" ) ?? null;

	document.querySelectorAll<HTMLElement>( "[data-panel-open]" ).forEach( button => {
		const on = button.dataset.panelOpen === current && ( !editor || editor.contains( button ) );
		button.classList.toggle( "active", on );
		button.setAttribute( "aria-expanded", String( on ) );
	} );
}

// A usage chip opens the Usage pane showing only the locations that use its field; the pane's X shows them all again.
export function startUsageFilter(): void {
	const pane = document.querySelector<HTMLElement>( "[data-panel-pane=usage]" );
	const bar = pane?.querySelector<HTMLElement>( "[data-usage-filter]" );
	const name = bar?.querySelector<HTMLElement>( "[data-usage-name]" );
	if ( !pane || !bar || !name ) return;

	const filter = ( ids: string[] | null, label = "" ) => {
		bar.hidden = !ids;
		name.textContent = label;
		pane.querySelectorAll<HTMLElement>( "[data-usage-card]" ).forEach( card => card.hidden = !!ids && !ids.includes( card.dataset.usageCard ?? "" ) );
	};

	document.addEventListener( "click", e => {
		const chip = closest( e.target, "[data-usage-for]" );
		if ( chip ) {
			filter( ( chip.dataset.usageFor ?? "" ).split( "|" ), labelOf( chip ) );
			openPane( "usage", chip );
			return;
		}

		if ( closest( e.target, "[data-usage-clear]" ) ) {
			filter( null );
			pane.querySelector<HTMLElement>( "[data-usage-card] button" )?.focus();
		}
	} );

	pane.closest( ".offcanvas" )?.addEventListener( "hidden.bs.offcanvas", () => filter( null ) );
}

const labelOf = ( chip: HTMLElement ): string =>
	( chip.closest( ".admin-label-row" )?.querySelector( "label" ) ?? chip.parentElement?.querySelector( "h2, h3" ) )?.textContent?.trim() ?? "";
