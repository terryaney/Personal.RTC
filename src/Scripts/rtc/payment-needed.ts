import { refreshCourts } from "./court-refresh.js";

/** Payment Needed: a name's Cash or Credit sets that player's Paid, then the page's parts redraw without them. */
export function startPaymentNeeded(): void {
	const root = document.querySelector<HTMLElement>( "[data-court-pay]" );
	if ( !root ) return;

	const list = root.querySelector<HTMLElement>( "[data-court-pay-list]" )!;
	let saving = false;

	root.addEventListener( "click", async e => {
		const item = ( e.target as Element ).closest<HTMLElement>( "[data-pay]" );
		if ( !item || saving ) return;

		const names = [ ...list.querySelectorAll<HTMLElement>( "[data-bs-toggle=dropdown]" ) ];
		const at = names.indexOf( item.closest( ".dropdown" )!.querySelector<HTMLElement>( "[data-bs-toggle=dropdown]" )! );

		saving = true;

		try {
			const response = await fetch( root.dataset.courtPay!, {
				method: "POST",
				headers: {
					"Content-Type": "application/json",
					RequestVerificationToken: root.querySelector<HTMLInputElement>( "input[name=__RequestVerificationToken]" )!.value
				},
				body: JSON.stringify( { playerId: item.dataset.payPlayer ? Number( item.dataset.payPlayer ) : null, machineBookingId: item.dataset.payMachine ? Number( item.dataset.payMachine ) : null, paidBy: item.dataset.pay } )
			} );

			// 404: the booking was cancelled or changed meanwhile; the redraw shows where things stand.
			if ( response.status === 403 ) window.alert( "Your sign-in no longer makes bookings. Sign in again to set how a player paid." );
			else if ( !response.ok && response.status !== 404 ) window.alert( "How they paid couldn't be saved. Try again." );
		}
		catch {
			window.alert( "How they paid couldn't be saved. Check the connection and try again." );
		}
		finally {
			saving = false;
		}

		await refreshCourts();

		const left = list.querySelectorAll<HTMLElement>( "[data-bs-toggle=dropdown]" );
		if ( left.length > 0 ) left[ Math.min( at, left.length - 1 ) ].focus();
	} );
}
