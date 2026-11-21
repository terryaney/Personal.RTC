export function startConfirm(): void {
	const modalElement = document.getElementById( "confirm-modal" );
	const ok = modalElement?.querySelector<HTMLButtonElement>( "[data-confirm-ok]" );
	const title = modalElement?.querySelector( "[data-confirm-title]" );
	const body = modalElement?.querySelector( "[data-confirm-body]" );
	if ( !modalElement || !ok || !title || !body ) return;

	const modal = bootstrap.Modal.getOrCreateInstance( modalElement );
	let pending: HTMLFormElement | null = null;
	let returnFocus: HTMLElement | null = null;

	modalElement.addEventListener( "hidden.bs.modal", () => returnFocus?.focus() );

	document.addEventListener( "submit", e => {
		const form = e.target;
		if ( !( form instanceof HTMLFormElement ) || !form.matches( "form[data-confirm]" ) ) return;

		e.preventDefault();
		title.textContent = form.dataset.confirmTitle ?? "Are You Sure?";
		body.textContent = form.dataset.confirm ?? "";
		ok.textContent = form.dataset.confirmButton ?? "OK";
		const danger = form.dataset.confirmTone === "danger";
		modalElement.classList.toggle( "admin-modal-danger", danger );
		ok.classList.toggle( "btn-danger", danger );
		ok.classList.toggle( "btn-primary", !danger );
		pending = form;
		returnFocus = form.closest( ".dropdown" )?.querySelector<HTMLElement>( "[data-bs-toggle]" ) ?? null;
		modal.show();
	} );

	ok.addEventListener( "click", () => {
		modal.hide();
		pending?.submit();
	} );
}
