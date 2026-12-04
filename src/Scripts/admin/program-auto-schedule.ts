import { closest, postJson } from "./dom.js";
import { pickerPopper } from "../shared/picker.js";

interface ScheduleResult {
	booked: number;
	conflicts: { date: string; time: string; reason: string }[];
	error: string | null;
	canRetry: boolean;
	requiresConfirmation: boolean;
}

interface ScheduleAction {
	programId: number;
	scheduleKey: string;
	programName: string;
	scheduleName: string;
	hasSessions: boolean;
	retry: boolean;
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
	let menu: HTMLElement | null = null;
	let selected: ScheduleAction | null = null;
	let busy = false;
	let confirmed = false;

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
		option.ariaSelected = String( option.ariaSelected !== "true" );
		showCourts();
	} );

	root.addEventListener( "show.bs.modal", event => {
		const action = ( event as Event & { relatedTarget?: HTMLElement } ).relatedTarget;
		menu = closest<HTMLElement>( action ?? null, ".admin-row-menu" );
		if ( !action?.dataset.dialogData || !menu ) {
			event.preventDefault();
			return;
		}
		const choice = JSON.parse( action.dataset.dialogData ) as ScheduleAction;
		selected = choice;
		confirmed = false;
		form.reset();
		courtOptions.forEach( option => option.ariaSelected = "false" );
		showCourts();
		field( "title" ).textContent = choice.retry ? "Retry Skipped Dates" : "Auto Schedule";
		field( "name" ).textContent = `${choice.programName} (${choice.scheduleName})`;
		field( "setup" ).hidden = choice.retry;
		field( "retry-note" ).hidden = !choice.retry;
		field( "range" ).hidden = choice.retry || choice.hasSessions;
		first.required = last.required = !field( "range" ).hidden;
		field( "conflicts" ).hidden = error.hidden = summary.hidden = true;
		close.textContent = "Cancel";
		submit.textContent = choice.retry ? "Retry Skipped Dates" : "Schedule";
		submit.hidden = false;
	} );

	root.addEventListener( "hide.bs.modal", event => { if ( busy ) event.preventDefault(); } );
	root.addEventListener( "hidden.bs.modal", () => {
		courtPicker.hide();
		menu?.querySelector<HTMLElement>( "[data-row-menu]" )?.focus();
	} );
	form.addEventListener( "submit", async event => {
		event.preventDefault();
		const choice = selected;
		if ( !menu || !choice || busy || submit.hidden ) return;
		error.hidden = true;
		const courts = pickedCourts();
		if ( !choice.retry && courts.length === 0 ) {
			error.textContent = "Choose at least one court.";
			error.hidden = false;
			courtsButton.focus();
			return;
		}
		courtPicker.hide();
		busy = close.disabled = titleClose.disabled = submit.disabled = courtsButton.disabled = true;
		const dates = field( "range" ).hidden ? { first: null, last: null } : { first: first.value, last: last.value };
		const response = await postJson( root.dataset.url!, { programId: choice.programId, scheduleKey: choice.scheduleKey, courts, ...dates, retry: choice.retry, confirmed }, form )
			.then( r => r.ok ? r.json() as Promise<ScheduleResult> : null ).catch( () => null );
		busy = close.disabled = titleClose.disabled = submit.disabled = courtsButton.disabled = false;
		if ( !response || response.error ) {
			error.textContent = response?.error ?? "Could not schedule the classes. Try again.";
			error.hidden = false;
			return;
		}
		const retryAction = [ ...menu.querySelectorAll<HTMLButtonElement>( "[data-dialog-data]" ) ].find( button => {
			const data = JSON.parse( button.dataset.dialogData! ) as ScheduleAction;
			return data.retry && data.scheduleKey === choice.scheduleKey;
		} );
		if ( retryAction ) {
			retryAction.hidden = !response.canRetry;
			const flyout = retryAction.closest<HTMLElement>( "[data-submenu]" )!;
			flyout.hidden = !flyout.querySelector( "[data-dialog-data]:not([hidden])" );
		}
		confirmed = response.requiresConfirmation;
		field( "setup" ).hidden = field( "retry-note" ).hidden = true;
		submit.hidden = !confirmed;
		submit.textContent = "Book Available Dates";
		close.textContent = confirmed ? "Cancel" : "Done";
		const booked = response.booked === 1 ? "1 class booked." : `${response.booked} classes booked.`;
		const skipped = response.conflicts.length === 1 ? "1 date skipped." : `${response.conflicts.length} dates skipped.`;
		summary.textContent = confirmed ? "0 classes booked. Review the conflicts below. Book Available Dates checks availability again before saving."
			: response.conflicts.length > 0 ? `${booked} ${skipped} Use Retry... from the program menu to try the skipped dates again.` : booked;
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
