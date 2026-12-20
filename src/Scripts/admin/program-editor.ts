import { startLevels } from "./program-levels.js";
import { startSchedules } from "./program-schedules.js";
import { startHours } from "./program-hours.js";

// The program editor's steps, one page and form each (data-program-step).
export function startProgramEditor(): void {
	const form = document.querySelector<HTMLFormElement>( "form[data-program-step]" );
	if ( !form ) return;

	switch ( form.dataset.programStep ) {
		case "details":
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
