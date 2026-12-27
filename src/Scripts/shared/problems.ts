import { esc } from "./dom.js";

export interface Problem { field: string | null; message: string }

/** Lists every problem a save returned in the scope's [data-problems] box and marks their [data-field] inputs; none clears both. */
export function showProblems( scope: HTMLElement, problems: Problem[] ): void {
	const inputs = [ ...scope.querySelectorAll<HTMLInputElement>( "[data-field]" ) ].map( field => ( {
		name: field.dataset.field,
		// A date's typed box and a picker's button stand in for their hidden fields.
		input: ( field.type === "date" && field.nextElementSibling?.querySelector<HTMLElement>( "input[type=text]" ) )
			|| ( field.tagName === "SELECT" && field.nextElementSibling?.querySelector<HTMLElement>( "[data-picker-toggle]" ) ) || field
	} ) );
	inputs.forEach( ( { name, input } ) => {
		const bad = problems.some( p => p.field === name );
		input.classList.toggle( "is-invalid", bad );
		input.toggleAttribute( "aria-invalid", bad );
	} );

	const box = scope.querySelector<HTMLElement>( "[data-problems]" )!;
	box.hidden = problems.length === 0;
	box.innerHTML = problems.length < 2 ? esc( problems[ 0 ]?.message ?? "" )
		: `<p>Please review the ${ problems.length } issues and try again.</p><ul>${ problems.map( p => `<li>${ esc( p.message ) }</li>` ).join( "" ) }</ul>`;

	inputs.find( ( { name } ) => problems.some( p => p.field === name ) )?.input.focus();
}

/** Posts a save. Problems are null once it saved. */
export async function saveOrProblems( url: string, body: unknown, token: string ): Promise<{ response: Response | null; problems: Problem[] | null }> {
	const failed = ( message: string ) => ( { response: null, problems: [ { field: null, message } ] } );
	try {
		const response = await fetch( url, { method: "POST", headers: { "Content-Type": "application/json", RequestVerificationToken: token }, body: JSON.stringify( body ) } );
		if ( response.ok && !response.redirected ) return { response, problems: null };
		if ( response.status === 400 && response.headers.get( "Content-Type" )?.includes( "application/json" ) ) return { response, problems: await response.json() as Problem[] };
		return failed( response.status === 404 ? "This row was deleted. Reload the page to see the current rows."
			: response.redirected || response.status === 401 || response.status === 403 ? "Your sign-in can't save this. Sign in again and try again."
				: `It couldn't be saved (error ${ response.status }). Reload the page and try again.` );
	}
	catch {
		return failed( "It couldn't be saved. Check the connection and try again." );
	}
}