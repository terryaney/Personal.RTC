import { showNotice } from "./notice.js";

interface Affected { say: string; tell: string[] }
interface Plan { from: string; until: string; bookings: Affected[] }

export function startCloseNow(): void {
	for ( const dialog of document.querySelectorAll<HTMLElement>( "[data-close-dialog]" ) )
		bindCloseNow( dialog, dialog.dataset.closeDialog! );
}

function bindCloseNow( dialog: HTMLElement, site: string ): void {

	const token = dialog.querySelector<HTMLInputElement>( "input[name=__RequestVerificationToken]" )!.value;
	const form = dialog.querySelector<HTMLFormElement>( "[data-close-form]" )!;
	const reason = dialog.querySelector<HTMLInputElement>( "[data-close-reason]" )!;
	const problem = dialog.querySelector<HTMLElement>( "[data-close-problem]" )!;
	const yes = dialog.querySelector<HTMLButtonElement>( "[data-close-yes]" )!;
	const list = dialog.querySelector<HTMLElement>( "[data-close-list]" )!;

	document.querySelector( `[data-close-now="${site}"]` )?.addEventListener( "click", async () => {
		problem.hidden = true;
		reason.value = "";
		reason.classList.remove( "is-invalid" );

		const plan = await load();
		if ( !plan ) {
			showNotice( "Nothing to Close", "The site has no open time left today. Reload the page to see it." );
			return;
		}

		dialog.querySelector( "[data-close-from]" )!.textContent = plan.from;
		dialog.querySelector( "[data-close-until]" )!.textContent = plan.until;
		list.replaceChildren( ...plan.bookings.flatMap( b => [ text( "dt", b.say ), text( "dd", b.tell.length > 0 ? b.tell.join( "; " ) : "Nobody to tell" ) ] ) );
		list.hidden = plan.bookings.length === 0;
		dialog.querySelector<HTMLElement>( "[data-close-none]" )!.hidden = plan.bookings.length > 0;
		dialog.querySelector<HTMLElement>( "[data-close-note]" )!.hidden = plan.bookings.length === 0;

		dialog.addEventListener( "shown.bs.modal", () => reason.focus(), { once: true } );
		bootstrap.Modal.getOrCreateInstance( dialog ).show();
	} );

	form.addEventListener( "submit", async e => {
		e.preventDefault();

		if ( reason.value.trim() === "" ) {
			show( problem, "Enter a reason." );
			reason.classList.add( "is-invalid" );
			reason.focus();
			return;
		}

		yes.disabled = true;

		try {
			const response = await post( dialog.dataset.closeSave!, { reason: reason.value.trim() } );
			if ( response.ok ) {
				window.location.reload();
				return;
			}

			show( problem, response.status === 400 ? await response.text() : "The courts couldn't be closed. Try again." );
		}
		catch {
			show( problem, "The courts couldn't be closed. Check the connection and try again." );
		}
		finally {
			yes.disabled = false;
		}
	} );

	const reopen = document.querySelector<HTMLElement>( `[data-reopen-dialog="${site}"]` )!;
	const reopenProblem = reopen.querySelector<HTMLElement>( "[data-reopen-problem]" )!;

	document.querySelector( `[data-reopen="${site}"]` )?.addEventListener( "click", () => {
		reopenProblem.hidden = true;
		bootstrap.Modal.getOrCreateInstance( reopen ).show();
	} );

	reopen.querySelector( "[data-reopen-yes]" )!.addEventListener( "click", async () => {
		try {
			const response = await post( dialog.dataset.closeReopen!, null );

			// 404: someone else reopened it meanwhile; the reload shows that.
			if ( response.ok || response.status === 404 ) {
				window.location.reload();
				return;
			}

			show( reopenProblem, "The courts couldn't be reopened. Try again." );
		}
		catch {
			show( reopenProblem, "The courts couldn't be reopened. Check the connection and try again." );
		}
	} );

	async function load(): Promise<Plan | null> {
		const response = await fetch( dialog.dataset.closePlan!, { headers: { Accept: "application/json" } } );
		if ( !response.ok || response.status === 204 ) return null;

		const body = await response.text();
		return body === "" || body === "null" ? null : JSON.parse( body ) as Plan;
	}

	function post( url: string, body: unknown ): Promise<Response> {
		return fetch( url, {
			method: "POST",
			headers: { "Content-Type": "application/json", RequestVerificationToken: token },
			body: JSON.stringify( body ?? {} )
		} );
	}
}

function show( element: HTMLElement, message: string ): void {
	element.textContent = message;
	element.hidden = false;
}

function text( tag: string, value: string ): HTMLElement {
	const element = document.createElement( tag );
	element.textContent = value;
	return element;
}
