import { closest } from "./dom.js";
import { startLevels } from "./program-levels.js";
import { startSchedules } from "./program-schedules.js";
import { startHours } from "./program-hours.js";

// The program editor's steps, one page and form each (data-program-step).
export function startProgramEditor(): void {
	const form = document.querySelector<HTMLFormElement>( "form[data-program-step]" );
	if ( !form ) return;

	switch ( form.dataset.programStep ) {
		case "details":
			startCost( form );
			startDropIns( form );
			break;
		case "levels":
			startLevels( form );
			break;
		case "schedules":
			startSchedules( form );
			break;
		case "hours":
			startHours( form );
			break;
	}
}

function startDropIns( form: HTMLFormElement ): void {
	const max = form.querySelector<HTMLInputElement>( "[data-drop-in-max]" );
	form.addEventListener( "change", e => {
		if ( max && e.target instanceof HTMLInputElement && e.target.matches( "[data-drop-in-switch]" ) ) max.disabled = !e.target.checked;
	} );
}

// Shown As: the key facts' Cost line, as the server builds it (ProgramCost.Line).
function startCost( form: HTMLFormElement ): void {
	const costLine = form.querySelector<HTMLElement>( "[data-cost-line]" );
	const cost = ( name: string ) => form.querySelector<HTMLInputElement>( `[data-cost='${name}']` )?.value.trim() ?? "";
	const cents = ( text: string ) => {
		const value = parseFloat( text.replace( /[$,]/g, "" ) );
		return Number.isNaN( value ) ? null : Math.round( value * 100 );
	};
	const money = ( value: number ) => value % 100 === 0 ? `$${value / 100}` : `$${( value / 100 ).toFixed( 2 )}`;

	form.addEventListener( "input", e => {
		if ( !costLine || !closest( e.target, "[data-cost]" ) ) return;

		const member = cents( cost( "price" ) );
		const pub = cents( cost( "public" ) );
		const unit = cost( "unit" );
		const amount = member === null ? "" : pub === null
			? member === 0 ? "Free" : money( member )
			: `${member === 0 ? "Members free" : `${money( member )}/member`}, ${money( pub )}/public`;
		costLine.textContent = amount && unit ? `Per ${unit}: ${amount}` : amount;
	} );
}
