/** The staff schedule's toast at the bottom right (_BookingDialog.cshtml); with Undo it stays up long enough to reach the button. */
export function showBookToast( message: string, undo: ( () => void ) | null = null ): void {
	const root = document.querySelector<HTMLElement>( "[data-book-toast]" );
	if ( !root ) return;

	const button = root.querySelector<HTMLButtonElement>( "[data-book-toast-undo]" )!;
	root.querySelector( "[data-book-toast-text]" )!.textContent = message;
	button.hidden = undo === null;
	button.onclick = undo === null ? null : () => {
		bootstrap.Toast.getInstance( root )?.hide();
		undo();
	};

	// A toast's delay is fixed when it's made, so each message gets a new one.
	bootstrap.Toast.getInstance( root )?.dispose();
	new bootstrap.Toast( root, { delay: undo === null ? 5000 : 15000 } ).show();
}
