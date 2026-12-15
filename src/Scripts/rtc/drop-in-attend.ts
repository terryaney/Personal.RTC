import { refreshCourts } from "./court-refresh.js";
import { showNotice } from "./notice.js";

/* A signed-in member's I Am Coming and I Have to Cancel on a drop-in class: Courts/_AttendDialog.cshtml's #rtcAttend confirm, on Court Availability and Home, and CourtsModel's Attend handler. */

interface Attended { problem: string | null; message: string | null; }

export function startDropInAttend(): void {
	const root = document.getElementById( "rtcAttend" );
	if ( !root ) return;

	const modal = bootstrap.Modal.getOrCreateInstance( root );
	const title = root.querySelector<HTMLElement>( "[data-attend-heading]" )!;
	const text = root.querySelector<HTMLElement>( "[data-attend-text]" )!;
	const yes = root.querySelector<HTMLButtonElement>( "[data-attend-yes]" )!;
	const no = root.querySelector<HTMLButtonElement>( "[data-attend-no]" )!;
	const logged = root.querySelector<HTMLElement>( "[data-attend-logged]" )!;
	let bookingId = 0;
	let url = root.dataset.attendUrl!;
	let coming = true;
	let saving = false;

	document.addEventListener( "click", e => {
		const button = ( e.target as Element ).closest<HTMLButtonElement>( "[data-attend]" );
		if ( !button || button.disabled ) return;

		bookingId = Number( button.dataset.attend );
		url = button.dataset.attendUrl ?? root.dataset.attendUrl!;
		coming = button.dataset.attendState !== "leave";
		const what = `${ button.dataset.attendTitle }, ${ button.dataset.attendTimes?.split( " · " )[ 0 ] }`;

		title.textContent = coming ? "I Am Coming" : "I Have to Cancel";
		text.textContent = coming ? `Add yourself to ${ what }?` : `Give up your spot in ${ what }?`;
		logged.hidden = coming || button.dataset.attendCounts !== "1";
		yes.textContent = coming ? "I Am Coming" : "I Have to Cancel";
		yes.className = `btn ${ coming ? "btn-primary" : "btn-danger" }`;
		no.textContent = coming ? "Not Now" : "Keep My Spot";
		modal.show();
	} );

	root.addEventListener( "shown.bs.modal", () => yes.focus() );

	yes.addEventListener( "click", async () => {
		if ( saving ) return;
		saving = true;

		let result: Attended;
		try {
			const response = await fetch( url, {
				method: "POST",
				headers: {
					"Content-Type": "application/json",
					Accept: "application/json",
					RequestVerificationToken: root.querySelector<HTMLInputElement>( "input[name=__RequestVerificationToken]" )!.value
				},
				body: JSON.stringify( { bookingId, coming } )
			} );
			result = response.ok ? await response.json() as Attended : { problem: response.status === 403 ? "Your sign-in ended. Sign in again to try again." : "That didn't go through. Try again.", message: null };
		}
		catch {
			result = { problem: "That didn't go through. Check the connection and try again.", message: null };
		}
		finally {
			saving = false;
		}

		// A second modal shown while the first is still closing loses its backdrop, so it waits for hidden.
		root.addEventListener( "hidden.bs.modal", () => showNotice( result.problem ? "Not Changed" : coming ? "You're Coming" : "Spot Cancelled", result.problem ?? result.message ?? "" ), { once: true } );
		modal.hide();
		void refreshCourts();
	} );
}
