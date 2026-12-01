export interface ConfirmOptions {
	title: string;
	body: string;
	button: string;
	danger?: boolean;
	/** Bold text before the body. */
	strong?: string;
}

let ask: ( ( options: ConfirmOptions ) => Promise<boolean> ) | null = null;

export function askConfirm( options: ConfirmOptions ): Promise<boolean> {
	return ask ? ask( options ) : Promise.resolve( window.confirm( `${options.title}\n\n${options.body}` ) );
}

export function startConfirm(): void {
	const modalElement = document.getElementById( "confirm-modal" );
	const ok = modalElement?.querySelector<HTMLButtonElement>( "[data-confirm-ok]" );
	const cancel = modalElement?.querySelector<HTMLButtonElement>( "[data-confirm-cancel]" );
	const title = modalElement?.querySelector( "[data-confirm-title]" );
	const body = modalElement?.querySelector( "[data-confirm-body]" );
	if ( !modalElement || !ok || !title || !body ) return;

	const modal = bootstrap.Modal.getOrCreateInstance( modalElement );
	let onOk: ( () => void ) | null = null;
	let onClose: ( () => void ) | null = null;
	let returnFocus: HTMLElement | null = null;

	modalElement.addEventListener( "hidden.bs.modal", () => {
		onClose?.();
		onClose = null;
		returnFocus?.focus();
	} );

	const show = ( options: ConfirmOptions, then: () => void, closed: () => void = () => { } ) => {
		title.textContent = options.title;
		body.replaceChildren();
		if ( options.strong ) {
			const strong = document.createElement( "strong" );
			strong.textContent = options.strong;
			body.append( strong, " " );
		}
		body.append( options.body );
		// No button: the dialog only explains why the action is refused, and closes.
		ok.textContent = options.button;
		ok.hidden = options.button === "";
		if ( cancel ) cancel.textContent = options.button === "" ? "Close" : "Cancel";
		const danger = options.danger === true;
		modalElement.classList.toggle( "admin-modal-danger", danger );
		ok.classList.toggle( "btn-danger", danger );
		ok.classList.toggle( "btn-primary", !danger );
		onOk = then;
		onClose = closed;
		modal.show();
	};

	ask = options => new Promise<boolean>( resolve => {
		returnFocus = document.activeElement instanceof HTMLElement ? document.activeElement : null;
		let answered = false;
		show( options, () => { answered = true; resolve( true ); }, () => { if ( !answered ) resolve( false ); } );
	} );

	document.addEventListener( "submit", e => {
		const form = e.target;
		if ( !( form instanceof HTMLFormElement ) || !form.matches( "form[data-confirm]" ) ) return;

		e.preventDefault();
		returnFocus = form.closest( ".dropdown" )?.querySelector<HTMLElement>( "[data-bs-toggle]" ) ?? null;
		show(
			{ title: form.dataset.confirmTitle ?? "Are You Sure?", body: form.dataset.confirm ?? "", button: form.dataset.confirmButton ?? "OK", danger: form.dataset.confirmTone === "danger", strong: form.dataset.confirmStrong },
			() => {
				// submit() fires no submit event, so the unsaved-changes guard hears of it here.
				form.dispatchEvent( new CustomEvent( "admin:confirmed" ) );
				form.submit();
			}
		);
	} );

	ok.addEventListener( "click", () => {
		const then = onOk;
		onOk = null;
		then?.();
		modal.hide();
	} );
}
