import { closest, postJson } from "./dom.js";
import { pickerPopper } from "../shared/picker.js";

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
	programName: string;
	scheduleName: string;
	menuLabel?: string;
	hasSessions: boolean;
	dates: string[];
	hours: string[];
}

export function startAutoSchedule(): void {
	const root = document.querySelector<HTMLElement>( "[data-auto-schedule-modal]" );
	if ( !root ) return;
	const field = <T extends HTMLElement = HTMLElement>( name: string ) => root.querySelector<T>( `[data-auto-${name}]` )!;
	const form = root.querySelector<HTMLFormElement>( "form" )!;
	const submit = field<HTMLButtonElement>( "submit" );
	const close = field<HTMLButtonElement>( "close" );
	const titleClose = root.querySelector<HTMLButtonElement>( ".btn-close" )!;
	const error = field( "error" );
	const summary = field( "summary" );
	const first = field<HTMLInputElement>( "first" );
	const last = field<HTMLInputElement>( "last" );
	const availability = field( "availability" );
	const courtsButton = field<HTMLButtonElement>( "courts" );
	const courtList = field( "court-list" );
	const courtOptions = [ ...courtList.querySelectorAll<HTMLButtonElement>( "[data-auto-court]" ) ];
	const courtPicker = bootstrap.Dropdown.getOrCreateInstance( courtsButton, { popperConfig: pickerPopper( true ) } );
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
		if ( !choice.hasSessions ) {
			url.searchParams.set( "first", first.value );
			url.searchParams.set( "last", last.value );
		}
		submit.disabled = courtsButton.disabled = true;
		availability.textContent = "Checking court availability...";
		try {
			const response = await fetch( url, { signal: request.signal, cache: "no-store" } );
			if ( !response.ok ) throw new Error();
			const html = await response.text();
			if ( request.signal.aborted ) return;
			availability.innerHTML = html;
			const preview = availability.querySelector<HTMLElement>( "[data-suggested-courts]" )!;
			if ( !changedCourts ) selectCourts( ( preview.dataset.suggestedCourts || "" ).split( "," ).filter( Boolean ).map( Number ) );
			submit.disabled = courtsButton.disabled = !preview.dataset.firstClass;
		} catch {
			if ( request.signal.aborted ) return;
			availability.textContent = "Could not load court availability.";
			submit.disabled = courtsButton.disabled = false;
		}
	};

	const matchCourtPickerWidth = () => {
		const width = `${ courtsButton.getBoundingClientRect().width }px`;
		if ( courtList.style.width === width ) return;
		courtList.style.width = courtList.style.minWidth = width;
		courtPicker.update();
	};
	courtsButton.addEventListener( "show.bs.dropdown", matchCourtPickerWidth );
	new ResizeObserver( () => {
		if ( courtList.classList.contains( "show" ) ) matchCourtPickerWidth();
	} ).observe( courtsButton );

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
		field( "dates" ).textContent = choice.dates.join( " · " );
		field( "dates" ).hidden = !choice.hasSessions;
		field( "hours" ).textContent = choice.hours.join( " · " );
		field( "range" ).hidden = choice.hasSessions;
		first.required = last.required = !field( "range" ).hidden;
		field( "conflicts" ).hidden = error.hidden = summary.hidden = true;
		close.textContent = "Cancel";
		submit.textContent = "Schedule";
		submit.hidden = false;
		void loadAvailability();
	} );

	first.addEventListener( "change", loadAvailability );
	last.addEventListener( "change", loadAvailability );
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
		if ( courts.length === 0 ) {
			error.textContent = "Choose at least one court.";
			error.hidden = false;
			courtsButton.focus();
			return;
		}
		courtPicker.hide();
		busy = close.disabled = titleClose.disabled = submit.disabled = courtsButton.disabled = true;
		const dates = field( "range" ).hidden ? { first: null, last: null } : { first: first.value, last: last.value };
		const response = await postJson( root.dataset.url!, { programId: choice.programId, scheduleKey: choice.scheduleKey, levelKey: choice.levelKey, courts, ...dates, confirmed }, form )
			.then( r => r.ok ? r.json() as Promise<ScheduleResult> : null ).catch( () => null );
		busy = close.disabled = titleClose.disabled = submit.disabled = courtsButton.disabled = false;
		if ( !response || response.error ) {
			error.textContent = response?.error ?? "Could not schedule the classes. Try again.";
			error.hidden = false;
			return;
		}
		if ( response.status ) {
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
		summary.textContent = confirmed ? "0 classes booked. Review the conflicts below. Book Available Dates checks availability again before saving."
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
