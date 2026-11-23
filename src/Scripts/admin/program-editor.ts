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
			startSlug( form );
			startCost( form );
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

// Adding: the URL fills from the Name on leaving it, until staff type their own; Save confirms it, since it can't change later.
function startSlug( form: HTMLFormElement ): void {
	const slug = form.querySelector<HTMLInputElement>( "[data-program-slug]" );
	const name = form.querySelector<HTMLInputElement>( "[data-program-name]" );
	const prefix = form.dataset.confirmAdding;
	if ( !slug || !name || prefix === undefined ) return;

	const slugify = ( text: string ) => text.toLowerCase().replace( /['’]/g, "" ).replace( /[^a-z0-9]+/g, "-" ).replace( /^-|-$/g, "" );
	const confirm = () => {
		const value = slug.value.trim();
		if ( value ) {
			form.dataset.confirm = `This program's public page will be ${prefix}${value}. It won't change when the program's name changes later.`;
			form.dataset.confirmTitle = "Save This Program's URL?";
			form.dataset.confirmButton = "Save";
		}
		else {
			delete form.dataset.confirm;
		}
	};
	let filled = slug.value;

	name.addEventListener( "change", () => {
		if ( slug.value !== filled ) return;

		slug.value = filled = slugify( name.value );
		slug.dispatchEvent( new Event( "input", { bubbles: true } ) );
	} );
	slug.addEventListener( "input", confirm );
	confirm();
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
