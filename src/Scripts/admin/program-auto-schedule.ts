import { closest, postJson } from "./dom.js";
import { placeCourts, startCourtPager } from "../rtc/court-pager.js";
import { renderSchedulePreview, type ScheduleView } from "../rtc/court-schedule.js";

interface ScheduleResult {
	booked: number;
	conflicts: { date: string; time: string; reason: string }[];
	error: string | null;
	status: "Ready" | "Remaining" | "PreviouslySkipped" | "Complete" | null;
	statusLabel: string | null;
	requiresConfirmation: boolean;
}

interface ScheduleAction {
	programId: number;
	scheduleKey: string;
	levelKey: string;
	specialKey: string | null;
	programName: string;
	scheduleName: string;
	menuLabel?: string;
	hasSessions: boolean;
	startsOn: string | null;
}

export function startAutoSchedule(): void {
	const root = document.querySelector<HTMLElement>( "[data-auto-schedule-modal]" );
	if ( !root ) return;
	startCourtPager();
	root.addEventListener( "shown.bs.modal", () => placeCourts( root ) );
	const field = <T extends HTMLElement = HTMLElement>( name: string ) => root.querySelector<T>( `[data-auto-${name}]` )!;
	const form = root.querySelector<HTMLFormElement>( "form" )!;
	const submit = field<HTMLButtonElement>( "submit" );
	const close = field<HTMLButtonElement>( "close" );
	const titleClose = root.querySelector<HTMLButtonElement>( ".btn-close" )!;
	const error = field( "error" );
	const summary = field( "summary" );
	const first = field<HTMLInputElement>( "first" );
	const last = field<HTMLInputElement>( "last" );
	const startsOn = field<HTMLInputElement>( "start" );
	const availability = field( "availability" );
	const sessions = field( "sessions" );
	const courtsButton = field<HTMLButtonElement>( "courts" );
	const courtList = field( "court-list" );
	const courtOptions = [ ...courtList.querySelectorAll<HTMLButtonElement>( "[data-auto-court]" ) ];
	const courtPicker = bootstrap.Dropdown.getOrCreateInstance( courtsButton );
	const pickedCourts = () => courtOptions.filter( option => option.ariaSelected === "true" ).map( option => Number( option.dataset.autoCourt ) );
	const showCourts = () => {
		const courts = pickedCourts();
		courtsButton.textContent = courts.length === 0 ? "Choose Courts" : courts.length === 1 ? `Court ${courts[ 0 ]}` : `Courts ${courts.join( ", " )}`;
		courtsButton.classList.toggle( "admin-picker-empty", courts.length === 0 );
	};
	const dateLabel = new Intl.DateTimeFormat( undefined, { weekday: "short", month: "short", day: "numeric", year: "numeric", timeZone: "UTC" } );
	let action: HTMLButtonElement | null = null;
	let selected: ScheduleAction | null = null;
	let busy = false;
	let confirmed = false;
	let changedCourts = false;
	let saveStartOnly = false;
	let availabilityRequest: AbortController | null = null;

	const selectCourts = ( courts: number[] ) => {
		courtOptions.forEach( option => option.ariaSelected = String( courts.includes( Number( option.dataset.autoCourt ) ) ) );
		showCourts();
	};
	const loadAvailability = async () => {
		const choice = selected;
		if ( !choice ) return;
		availabilityRequest?.abort();
		const request = availabilityRequest = new AbortController();
		const url = new URL( root.dataset.availabilityUrl!, location.href );
		url.searchParams.set( "programId", String( choice.programId ) );
		url.searchParams.set( "scheduleKey", choice.scheduleKey );
		url.searchParams.set( "levelKey", choice.levelKey );
		if ( choice.specialKey ) url.searchParams.set( "specialKey", choice.specialKey );
		if ( choice.specialKey && startsOn.value ) url.searchParams.set( "startsOn", startsOn.value );
		if ( !choice.hasSessions ) {
			url.searchParams.set( "first", first.value );
			url.searchParams.set( "last", last.value );
		}
		submit.disabled = courtsButton.disabled = true;
		saveStartOnly = false;
		submit.textContent = "Schedule";
		sessions.replaceChildren();
		availability.textContent = "Checking court availability...";
		try {
			const response = await fetch( url, { signal: request.signal, cache: "no-store" } );
			if ( !response.ok ) throw new Error();
			const html = await response.text();
			if ( request.signal.aborted ) return;
			const responseBody = document.createElement( "template" );
			responseBody.innerHTML = html;
			const preview = responseBody.content.querySelector<HTMLElement>( "[data-suggested-courts]" )!;
			const table = preview.querySelector( "[data-auto-session-table]" );
			if ( table ) sessions.replaceChildren( table );
			availability.replaceChildren( preview );
			const grid = preview.querySelector<HTMLElement>( "[data-auto-grid]" );
			if ( grid ) renderSchedulePreview( grid, JSON.parse( grid.dataset.autoGrid! ) as ScheduleView, Number( grid.dataset.from ), Number( grid.dataset.until ) );
			if ( !changedCourts ) selectCourts( ( preview.dataset.suggestedCourts || "" ).split( "," ).filter( Boolean ).map( Number ) );
			saveStartOnly = preview.dataset.saveStart === "true";
			if ( saveStartOnly ) submit.textContent = "Save Start Date";
			courtsButton.disabled = !preview.dataset.firstClass;
			submit.disabled = !preview.dataset.firstClass && !saveStartOnly;
		} catch {
			if ( request.signal.aborted ) return;
			availability.textContent = "Could not load court availability.";
			submit.disabled = courtsButton.disabled = false;
		}
	};

	courtList.addEventListener( "click", event => {
		const option = closest<HTMLButtonElement>( event.target, "[data-auto-court]" );
		if ( !option || busy ) return;
		changedCourts = true;
		option.ariaSelected = String( option.ariaSelected !== "true" );
		showCourts();
	} );

	root.addEventListener( "show.bs.modal", event => {
		const trigger = ( event as Event & { relatedTarget?: HTMLButtonElement } ).relatedTarget;
		if ( !trigger?.dataset.dialogData || trigger.disabled ) {
			event.preventDefault();
			return;
		}
		const choice = JSON.parse( trigger.dataset.dialogData ) as ScheduleAction;
		action = trigger;
		selected = choice;
		confirmed = changedCourts = false;
		form.reset();
		selectCourts( [] );
		field( "name" ).textContent = `${choice.programName} (${choice.scheduleName})`;
		field( "setup" ).hidden = false;
		field( "range" ).hidden = choice.hasSessions;
		field( "start-field" ).hidden = !choice.specialKey;
		startsOn.value = choice.startsOn ?? "";
		startsOn.dispatchEvent( new Event( "date:refresh" ) );
		first.required = last.required = !field( "range" ).hidden;
		field( "conflicts" ).hidden = error.hidden = summary.hidden = true;
		close.textContent = "Cancel";
		submit.textContent = "Schedule";
		submit.hidden = false;
		void loadAvailability();
	} );

	first.addEventListener( "change", loadAvailability );
	last.addEventListener( "change", loadAvailability );
	startsOn.addEventListener( "change", loadAvailability );
	root.addEventListener( "hide.bs.modal", event => { if ( busy ) event.preventDefault(); } );
	root.addEventListener( "hidden.bs.modal", () => {
		availabilityRequest?.abort();
		courtPicker.hide();
		action?.closest( ".admin-row-menu" )?.querySelector<HTMLElement>( "[data-row-menu]" )?.focus();
	} );
	form.addEventListener( "submit", async event => {
		event.preventDefault();
		const choice = selected;
		if ( !action || !choice || busy || submit.hidden || submit.disabled ) return;
		error.hidden = true;
		const courts = pickedCourts();
		if ( courts.length === 0 && !saveStartOnly ) {
			error.textContent = "Choose at least one court.";
			error.hidden = false;
			courtsButton.focus();
			return;
		}
		courtPicker.hide();
		busy = close.disabled = titleClose.disabled = submit.disabled = courtsButton.disabled = true;
		const dates = field( "range" ).hidden ? { first: null, last: null } : { first: first.value, last: last.value };
		const start = choice.specialKey && startsOn.value || null;
		const response = await postJson( root.dataset.url!, { programId: choice.programId, scheduleKey: choice.scheduleKey, levelKey: choice.levelKey, specialKey: choice.specialKey, courts, ...dates, startsOn: start, confirmed }, form )
			.then( r => r.ok ? r.json() as Promise<ScheduleResult> : null ).catch( () => null );
		busy = close.disabled = titleClose.disabled = submit.disabled = courtsButton.disabled = false;
		if ( !response || response.error ) {
			error.textContent = response?.error ?? "Could not schedule the classes. Try again.";
			error.hidden = false;
			return;
		}
		if ( response.status ) {
			choice.startsOn = start;
			action.dataset.dialogData = JSON.stringify( choice );
			const name = choice.menuLabel ?? choice.scheduleName;
			action.textContent = response.statusLabel ? `${name} (${response.statusLabel})` : name;
			if ( response.status === "Complete" ) {
				action.disabled = true;
				action.title = "All upcoming classes are scheduled.";
				const flyout = action.closest<HTMLElement>( "[data-submenu]" )!;
				const choices = [ ...flyout.querySelectorAll<HTMLButtonElement>( "[data-dialog-data]" ) ];
				if ( choices.every( button => button.textContent?.endsWith( " (Complete)" ) ) ) {
					flyout.querySelector<HTMLButtonElement>( "[data-submenu-toggle]" )!.disabled = true;
					flyout.querySelector<HTMLElement>( "[data-submenu-label]" )!.textContent = "Schedule (Complete)";
				}
			}
		}
		confirmed = response.requiresConfirmation;
		field( "setup" ).hidden = true;
		submit.hidden = !confirmed;
		submit.textContent = "Book Available Dates";
		close.textContent = confirmed ? "Cancel" : "Done";
		const booked = response.booked === 1 ? "1 class booked." : `${response.booked} classes booked.`;
		const skipped = response.conflicts.length === 1 ? "1 date skipped." : `${response.conflicts.length} dates skipped.`;
		summary.textContent = saveStartOnly ? start ? "Start date saved." : "Start date cleared."
			: confirmed ? "0 classes booked. Review the conflicts below. Book Available Dates checks availability again before saving."
			: response.conflicts.length > 0 ? `${booked} ${skipped} Use Schedule in the program menu to try the missing dates again.` : booked;
		summary.hidden = false;
		field( "conflict-title" ).textContent = confirmed ? "Conflicts" : "Skipped Dates";
		field( "conflicts" ).hidden = response.conflicts.length === 0;
		field( "list" ).replaceChildren( ...response.conflicts.map( conflict => {
			const item = document.createElement( "li" );
			item.textContent = `${dateLabel.format( new Date( conflict.date ) )}, ${conflict.time}: ${conflict.reason}`;
			return item;
		} ) );
		summary.focus();
	} );
}
