export const closest = <T extends Element = HTMLElement>( target: EventTarget | null, selector: string ): T | null =>
	target instanceof Element ? target.closest<T>( selector ) : null;

/** Chrome warns when a dialog hides around the focused element, such as the button that closed it. */
export const dropFocusOnHide = ( dialog: HTMLElement ): void =>
	dialog.addEventListener( "hide.bs.modal", () => {
		if ( dialog.contains( document.activeElement ) ) ( document.activeElement as HTMLElement ).blur();
	} );

export const esc = ( value: string ): string =>
	value.replace( /[&<>"']/g, c => ( { "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;" }[ c ]! ) );
