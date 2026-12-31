import { refreshCourts } from "./court-refresh.js";
import { showFetchProblem, showNotice } from "./notice.js";

/** Confirm Member Reservations' Confirm Booking; Guest Payment Needed: a name's Cash or Credit, or a member's Cash, Credit or Charge for them, sets that player's Paid; Closing Notifications' Cancel Booking deletes it. Then the page's parts redraw. */
export function startPaymentNeeded(): void {
	const root = document.querySelector<HTMLElement>( "[data-court-pay]" );
	if ( !root ) return;

	const list = root.querySelector<HTMLElement>( "[data-court-pay-list]" )!;
	let saving = false;

	const token = (): string => root.querySelector<HTMLInputElement>( "input[name=__RequestVerificationToken]" )!.value;

	root.addEventListener( "click", async e => {
		const confirm = ( e.target as Element ).closest<HTMLElement>( "[data-confirm-booking]" );
		if ( confirm && !saving ) {
			saving = true;

			try {
				const response = await fetch( root.dataset.courtConfirm!, {
					method: "POST",
					headers: { "Content-Type": "application/json", RequestVerificationToken: token() },
					body: JSON.stringify( { bookingId: Number( confirm.dataset.confirmBooking ) } )
				} );

				// 404: changed or confirmed meanwhile; the redraw shows where things stand.
				if ( !response.ok && response.status !== 404 ) showFetchProblem( "Booking Not Confirmed", "confirm the booking", response.status );
			}
			catch {
				showFetchProblem( "Booking Not Confirmed", "confirm the booking", null );
			}
			finally {
				saving = false;
			}

			await refreshCourts();
			return;
		}

		const cancel = ( e.target as Element ).closest<HTMLElement>( "[data-closing-cancel]" );
		if ( cancel && !saving ) {
			saving = true;

			try {
				const response = await fetch( root.dataset.courtCancel!, {
					method: "POST",
					headers: { "Content-Type": "application/json", RequestVerificationToken: token() },
					body: JSON.stringify( { bookingId: Number( cancel.dataset.closingCancel ) } )
				} );
				const result = response.ok ? await response.json() as { problem: string | null } : null;

				if ( !response.ok ) showFetchProblem( "Booking Not Cancelled", "cancel the booking", response.status );
				else if ( result?.problem ) showNotice( "Booking Not Cancelled", result.problem );
			}
			catch {
				showFetchProblem( "Booking Not Cancelled", "cancel the booking", null );
			}
			finally {
				saving = false;
			}

			await refreshCourts();
			return;
		}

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
					RequestVerificationToken: token()
				},
				body: JSON.stringify( { playerId: item.dataset.payPlayer ? Number( item.dataset.payPlayer ) : null, machineBookingId: item.dataset.payMachine ? Number( item.dataset.payMachine ) : null, paidBy: item.dataset.pay, payerId: item.dataset.payer ? Number( item.dataset.payer ) : null } )
			} );

			// 404: the booking was cancelled or changed meanwhile; the redraw shows where things stand.
			if ( !response.ok && response.status !== 404 ) showFetchProblem( "Payment Not Saved", "save how they paid", response.status );
		}
		catch {
			showFetchProblem( "Payment Not Saved", "save how they paid", null );
		}
		finally {
			saving = false;
		}

		await refreshCourts();

		const left = list.querySelectorAll<HTMLElement>( "[data-bs-toggle=dropdown]" );
		if ( left.length > 0 ) left[ Math.min( at, left.length - 1 ) ].focus();
	} );
}
