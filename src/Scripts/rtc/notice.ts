/** A problem or refusal in the page's own dialog (_RtcNotice.cshtml) instead of the browser's alert. */
export function showNotice( title: string, message: string ): void {
	const root = document.getElementById( "rtcNotice" );
	if ( !root ) {
		window.alert( message );
		return;
	}

	root.querySelector( "[data-notice-title]" )!.textContent = title;
	root.querySelector( "[data-notice-body]" )!.textContent = message;

	bootstrap.Modal.getOrCreateInstance( root ).show();
}

/** The notice for a fetch that failed: a refused sign-in, or a server or connection problem. */
export function showFetchProblem( title: string, action: string, status: number | null ): void {
	showNotice( title,
		status === 401 || status === 403 ? `Your sign-in can't ${ action }. Sign in again and try again.`
			: status === null ? `Couldn't ${ action }. Check the connection and try again.`
				: `Couldn't ${ action } (error ${ status }). Refresh the page and try again.` );
}
