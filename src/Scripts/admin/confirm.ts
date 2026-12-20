export interface ConfirmOptions {
	title: string;
	body: string;
	button: string;
	danger?: boolean;
	/** Bold text before the body. */
	strong?: string;
	/** A titled bullet list after the body; an item with a url is a link. */
	list?: { title: string; items: { text: string; url: string | null }[] };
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
		if ( options.list ) {
			const heading = document.createElement( "p" );
			heading.className = "fw-bold mt-3 mb-1";
			heading.textContent = options.list.title;
			const bullets = document.createElement( "ul" );
			bullets.className = "mb-0";
			for ( const item of options.list.items ) {
				const bullet = document.createElement( "li" );
				if ( item.url ) {
					const link = document.createElement( "a" );
					link.href = item.url;
					link.target = "_blank";
					link.rel = "noopener";
					link.textContent = item.text;
					bullet.append( link );
				} else {
					bullet.textContent = item.text;
				}
				bullets.append( bullet );
			}
			body.append( heading, bullets );
		}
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
		const submitter = ( e as SubmitEvent ).submitter;

		e.preventDefault();
		returnFocus = form.closest( ".dropdown" )?.querySelector<HTMLElement>( "[data-bs-toggle]" ) ?? null;
		show(
			{ title: form.dataset.confirmTitle ?? "Are You Sure?", body: form.dataset.confirm ?? "", button: form.dataset.confirmButton ?? "OK", danger: form.dataset.confirmTone === "danger", strong: form.dataset.confirmStrong,
				list: form.dataset.confirmList ? { title: form.dataset.confirmListTitle ?? "", items: JSON.parse( form.dataset.confirmList ) } : undefined },
			() => {
				if ( submitter instanceof HTMLButtonElement && submitter.name ) {
					const input = document.createElement( "input" );
					input.type = "hidden";
					input.name = submitter.name;
					input.value = submitter.value;
					form.append( input );
				}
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
