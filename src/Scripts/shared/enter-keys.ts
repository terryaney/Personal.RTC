const fields = "input:not([type=submit], [type=button], [type=reset], [type=image], [type=file], [type=color])";

export function blockEnterSubmit( root: EventTarget ): void {
	root.addEventListener( "keydown", e => {
		const field = e.target;
		if ( ( e as KeyboardEvent ).key !== "Enter" || !( field instanceof HTMLInputElement ) || !field.form ) return;
		if ( field.matches( fields ) && !field.closest( "[role=search], [data-enter-submits]" ) ) e.preventDefault();
	} );
}
