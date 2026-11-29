export const closest = <T extends Element = HTMLElement>( target: EventTarget | null, selector: string ): T | null =>
	target instanceof Element ? target.closest<T>( selector ) : null;

export const esc = ( value: string ): string =>
	value.replace( /[&<>"']/g, c => ( { "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;" }[ c ]! ) );
