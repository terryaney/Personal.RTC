import { closest, postJson } from "./dom.js";
import { placeCourts, startCourtPager } from "../rtc/court-pager.js";
import { kindOf, renderSchedulePreview, type PendingChip, type ScheduleView } from "../rtc/court-schedule.js";

interface ScheduleResult {
	booked: number;
	conflicts: { date: string; time: string; reason: string }[];
	error: string | null;
	requiresConfirmation: boolean;
}

interface ScheduleKey {
	scheduleKey: string;
	session: number | null;
	levelKey: string;
	specialKey: string | null;
}

interface ScheduleAction extends ScheduleKey {
	programId: number;
	programName: string;
	title: string;
	first?: string | null;
}

interface BookedChoice extends ScheduleKey {
	bookings: string[];
}

interface ScheduleDay {
	day: number;
	name: string;
	blocked: Record<string, string>;
	classes: { start: number; end: number; times: string }[];
}

const keyOf = ( choice: ScheduleKey ) => [ choice.scheduleKey, choice.session ?? "", choice.levelKey, choice.specialKey ?? "" ].join( "|" );
const actionOf = ( trigger: HTMLElement ) => JSON.parse( trigger.dataset.dialogData! ) as ScheduleAction;
const nameOf = ( action: ScheduleAction ) => action.title ? `${action.programName} (${action.title})` : action.programName;
const returnFocus = ( trigger: HTMLElement | null ) => trigger?.closest( ".admin-row-menu" )?.querySelector<HTMLElement>( "[data-row-menu]" )?.focus();

export function startAutoSchedule(): void {
	const root = document.querySelector<HTMLElement>( "[data-auto-schedule-modal]" );
	const bookedRoot = document.querySelector<HTMLElement>( "[data-auto-booked-modal]" );
	if ( !root || !bookedRoot ) return;
	startBookedMenus( root, bookedRoot );
	startScheduler( root );
}

function startBookedMenus( root: HTMLElement, bookedRoot: HTMLElement ): void {
	const bookedOf = new WeakMap<HTMLElement, string[]>();
	const checked = new WeakSet<HTMLElement>();
	const setNote = ( item: HTMLElement, text: string | null ) => {
		item.querySelector( "[data-booked-note]" )?.remove();
		if ( text === null ) return;
		const note = document.createElement( "small" );
		note.className = "admin-menu-subtext";
		note.dataset.bookedNote = "";
		note.textContent = text;
		item.querySelector( ".admin-menu-text" )?.append( note );
	};

	document.addEventListener( "show.bs.dropdown", async event => {
		const toggle = event.target as HTMLElement;
		const menu = toggle.matches( "[data-row-menu]" ) ? toggle.parentElement?.querySelector<HTMLElement>( ".admin-row-menu-panel" ) : null;
		const items = [ ...menu?.querySelectorAll<HTMLButtonElement>( `[data-dialog-data][data-bs-target="#${root.id}"], [data-dialog-data][data-bs-target="#${bookedRoot.id}"]` ) ?? [] ]
			.filter( item => !item.disabled );
		if ( !menu || items.length === 0 ) return;
		const first = !checked.has( menu );
		if ( first ) items.forEach( item => {
			item.ariaBusy = "true";
			setNote( item, "Checking bookings..." );
		} );
		const url = new URL( bookedRoot.dataset.url!, location.href );
		url.searchParams.set( "programId", String( actionOf( items[ 0 ] ).programId ) );
		const booked = await fetch( url, { cache: "no-store" } ).then( r => r.ok ? r.json() as Promise<BookedChoice[]> : null ).catch( () => null );
		const byKey = new Map( ( booked ?? [] ).map( choice => [ keyOf( choice ), choice.bookings ] ) );
		items.forEach( item => {
			item.ariaBusy = null;
			const bookings = booked ? byKey.get( keyOf( actionOf( item ) ) ) : bookedOf.get( item );
			setNote( item, bookings ? "Already booked" : null );
			item.dataset.bsTarget = `#${( bookings ? bookedRoot : root ).id}`;
			if ( bookings ) bookedOf.set( item, bookings );
			else bookedOf.delete( item );
		} );
		if ( booked ) checked.add( menu );
	} );

	let trigger: HTMLElement | null = null;
	bookedRoot.addEventListener( "show.bs.modal", event => {
		trigger = ( event as Event & { relatedTarget?: HTMLElement } ).relatedTarget ?? null;
		const bookings = trigger ? bookedOf.get( trigger ) : undefined;
		if ( !trigger || !bookings ) {
			event.preventDefault();
			return;
		}
		bookedRoot.querySelector( "[data-booked-name]" )!.textContent = nameOf( actionOf( trigger ) );
		bookedRoot.querySelector( "[data-booked-count]" )!.textContent = `Future ${bookings.length === 1 ? "booking" : "bookings"} (${bookings.length}):`;
		bookedRoot.querySelector( "[data-booked-list]" )!.replaceChildren( ...bookings.map( booking => {
			const item = document.createElement( "li" );
			item.textContent = booking;
			return item;
		} ) );
	} );
	bookedRoot.addEventListener( "hidden.bs.modal", () => returnFocus( trigger ) );
}

function startScheduler( root: HTMLElement ): void {
	startCourtPager();
	root.addEventListener( "shown.bs.modal", () => placeCourts( root ) );
	const field = <T extends HTMLElement = HTMLElement>( name: string ) => root.querySelector<T>( `[data-auto-${name}]` )!;
	const form = root.querySelector<HTMLFormElement>( "form" )!;
	const submit = field<HTMLButtonElement>( "submit" );
	const close = field<HTMLButtonElement>( "close" );
	const titleClose = root.querySelector<HTMLButtonElement>( ".btn-close" )!;
	const error = field( "error" );
	const summary = field( "summary" );
	const skips = field( "skips" );
	const list = field( "list" );
	const first = field<HTMLInputElement>( "first" );
	const last = field<HTMLInputElement>( "last" );
	const availability = field( "availability" );
	const sessions = field( "sessions" );
	const loading = field( "loading" );
	const courtsField = field( "courts-field" );
	const inputs = field<HTMLFieldSetElement>( "inputs" );
	const dayButton = field<HTMLButtonElement>( "day" );
	const dayList = field( "day-list" );
	const courtsButton = field<HTMLButtonElement>( "courts" );
	const courtList = field( "court-list" );
	const courtOptions = [ ...courtList.querySelectorAll<HTMLButtonElement>( "[data-auto-court]" ) ];
	const courtPicker = bootstrap.Dropdown.getOrCreateInstance( courtsButton );
	const dayPicker = bootstrap.Dropdown.getOrCreateInstance( dayButton );
	const dateLabel = new Intl.DateTimeFormat( undefined, { weekday: "short", month: "short", day: "numeric", year: "numeric", timeZone: "UTC" } );
	const courtsByDay = new Map<number, number[]>();
	let days: ScheduleDay[] = [];
	let day: number | null = null;
	let action: HTMLElement | null = null;
	let selected: ScheduleAction | null = null;
	let busy = false;
	let confirmed = false;
	let sessionSkips = "";
	let availabilityRequest: AbortController | null = null;

	const courtOptionOf = ( court: number ) => courtOptions.find( option => Number( option.dataset.autoCourt ) === court );
	const pickedCourts = () => courtOptions.filter( option => option.ariaSelected === "true" ).map( option => Number( option.dataset.autoCourt ) );
	const blockedOf = ( d: number, court: number ) => days.find( x => x.day === d )?.blocked[ court ];
	const hasCourts = ( d: number ) => {
		const courts = courtsByDay.get( d ) ?? [];
		return courts.length > 0 && courts.every( c => !blockedOf( d, c ) );
	};
	const ready = () => days.length > 0 && days.every( d => hasCourts( d.day ) );
	const showCourtOptions = () => courtOptions.forEach( option => {
		const court = Number( option.dataset.autoCourt );
		const why = day === null ? undefined : blockedOf( day, court );
		option.disabled = !!why && option.ariaSelected !== "true";
		const note = document.createElement( "small" );
		note.textContent = `(${why})`;
		option.querySelector( ".admin-picker-label" )!.replaceChildren( `Court ${court}`, ...( why ? [ " ", note ] : [] ) );
	} );
	const dayLabel = ( d: ScheduleDay ) => {
		const label = document.createElement( "span" );
		label.className = "admin-picker-label";
		label.textContent = d.name;
		return label;
	};
	const showDays = () => {
		dayList.replaceChildren( ...days.map( d => {
			const option = document.createElement( "button" );
			option.type = "button";
			option.className = "dropdown-item";
			option.role = "option";
			option.ariaSelected = String( d.day === day );
			option.dataset.autoDayOption = String( d.day );
			option.ariaLabel = hasCourts( d.day ) ? `${d.name}, courts chosen` : d.name;
			option.append( dayLabel( d ) );
			return option;
		} ) );
		const current = days.find( d => d.day === day );
		dayButton.replaceChildren( ...( current ? [ dayLabel( current ) ] : [] ) );
		sessions.querySelectorAll<HTMLElement>( "[data-auto-hours-days]" ).forEach( row => {
			const set = row.dataset.autoHoursDays!.split( "," ).every( d => hasCourts( Number( d ) ) );
			row.querySelector( ".admin-auto-day-check" )?.classList.toggle( "is-set", set );
			row.ariaCurrent = row.dataset.autoHoursDays!.split( "," ).includes( String( day ) ) ? "true" : null;
			const none = !row.dataset.autoHoursDays!.split( "," ).some( d => days.some( s => s.day === Number( d ) ) );
			row.classList.toggle( "is-none", none );
			row.tabIndex = none ? -1 : 0;
			row.title = none ? "No classes left to schedule on this day" : "";
		} );
		submit.disabled = busy || !ready();
	};
	const showCourts = () => {
		const courts = pickedCourts();
		courtsButton.textContent = courts.length === 0 ? "Choose Courts" : courts.length === 1 ? `Court ${courts[ 0 ]}` : `Courts ${courts.join( ", " )}`;
		courtsButton.classList.toggle( "admin-picker-empty", courts.length === 0 );
	};
	const showGrid = () => {
		const preview = availability.querySelector<HTMLElement>( `[data-auto-day-preview="${day}"]` );
		const grid = preview?.querySelector<HTMLElement>( "[data-auto-grid]" );
		const current = days.find( d => d.day === day );
		if ( !preview || !grid || !current || !selected ) return;
		const title = selected.programName;
		const chips: PendingChip[] = ( courtsByDay.get( current.day ) ?? [] ).flatMap( court =>
			current.classes.map( c => ( { court, start: c.start, end: c.end, kind: kindOf( "Program" ), title, times: c.times } ) ) );
		renderSchedulePreview( grid, JSON.parse( grid.dataset.autoGrid! ) as ScheduleView, Number( grid.dataset.from ), Number( grid.dataset.until ), chips, {
			canPick: court => !busy && courtOptionOf( court )?.disabled === false,
			onPick: court => toggleCourt( courtOptionOf( court ) )
		} );
		placeCourts( preview );
	};
	const pickDay = ( next: number ) => {
		day = next;
		const courts = courtsByDay.get( next ) ?? [];
		courtOptions.forEach( option => option.ariaSelected = String( courts.includes( Number( option.dataset.autoCourt ) ) ) );
		showCourtOptions();
		showCourts();
		showDays();
		availability.querySelectorAll<HTMLElement>( "[data-auto-day-preview]" ).forEach( preview => preview.hidden = Number( preview.dataset.autoDayPreview ) !== next );
		showGrid();
	};
	const loadAvailability = async () => {
		const choice = selected;
		if ( !choice ) return;
		availabilityRequest?.abort();
		courtPicker.hide();
		dayPicker.hide();
		inputs.disabled = submit.disabled = true;
		sessions.replaceChildren();
		availability.replaceChildren();
		courtsField.hidden = true;
		sessionSkips = "";
		const request = availabilityRequest = new AbortController();
		const url = new URL( root.dataset.availabilityUrl!, location.href );
		url.searchParams.set( "programId", String( choice.programId ) );
		url.searchParams.set( "scheduleKey", choice.scheduleKey );
		url.searchParams.set( "levelKey", choice.levelKey );
		if ( choice.specialKey ) url.searchParams.set( "specialKey", choice.specialKey );
		if ( choice.session !== null ) url.searchParams.set( "session", String( choice.session ) );
		else {
			url.searchParams.set( "first", first.value );
			url.searchParams.set( "last", last.value );
		}
		loading.hidden = false;
		try {
			const response = await fetch( url, { signal: request.signal, cache: "no-store" } );
			if ( !response.ok ) throw new Error();
			const html = await response.text();
			if ( request.signal.aborted ) return;
			const responseBody = document.createElement( "template" );
			responseBody.innerHTML = html;
			const loaded = responseBody.content.querySelector<HTMLElement>( "[data-auto-loaded]" )!;
			const table = loaded.querySelector( "[data-auto-session-table]" );
			if ( table ) sessions.replaceChildren( table );
			availability.replaceChildren( loaded );
			loaded.querySelectorAll<HTMLElement>( "[data-auto-grid]" ).forEach( grid =>
				renderSchedulePreview( grid, JSON.parse( grid.dataset.autoGrid! ) as ScheduleView, Number( grid.dataset.from ), Number( grid.dataset.until ) ) );
			sessionSkips = loaded.dataset.skips ?? "";
			days = JSON.parse( loaded.dataset.days || "[]" ) as ScheduleDay[];
			courtsField.hidden = days.length === 0;
			inputs.disabled = false;
			if ( days.length > 0 ) pickDay( days.some( d => d.day === day ) ? day! : days[ 0 ].day );
		} catch {
			if ( request.signal.aborted ) return;
			availability.textContent = "Could not load the schedule.";
			inputs.disabled = false;
		}
		loading.hidden = true;
	};
	const listText = () => [ ...list.children ].map( item => item.textContent ).join( "\n" );

	dayList.addEventListener( "click", event => {
		const option = closest<HTMLButtonElement>( event.target, "[data-auto-day-option]" );
		if ( option && !busy ) pickDay( Number( option.dataset.autoDayOption ) );
	} );
	const pickRow = ( target: EventTarget | null ) => {
		const row = closest<HTMLElement>( target, "[data-auto-hours-days]" );
		if ( !row || busy ) return;
		const rowDays = row.dataset.autoHoursDays!.split( "," ).map( Number ).filter( d => days.some( s => s.day === d ) );
		const next = rowDays[ ( rowDays.indexOf( day ?? -1 ) + 1 ) % rowDays.length ];
		if ( next !== undefined ) pickDay( next );
	};
	sessions.addEventListener( "click", event => pickRow( event.target ) );
	sessions.addEventListener( "keydown", event => {
		if ( event.key !== "Enter" && event.key !== " " ) return;
		if ( !closest( event.target, "[data-auto-hours-days]" ) ) return;
		event.preventDefault();
		pickRow( event.target );
	} );
	courtList.addEventListener( "click", event => toggleCourt( closest<HTMLButtonElement>( event.target, "[data-auto-court]" ) ) );
	function toggleCourt( option: HTMLButtonElement | null | undefined ) {
		if ( !option || option.disabled || busy || day === null ) return;
		option.ariaSelected = String( option.ariaSelected !== "true" );
		courtsByDay.set( day, pickedCourts() );
		showCourtOptions();
		showCourts();
		showDays();
		showGrid();
	}

	root.addEventListener( "show.bs.modal", event => {
		const trigger = ( event as Event & { relatedTarget?: HTMLButtonElement } ).relatedTarget;
		if ( !trigger?.dataset.dialogData || trigger.disabled || trigger.ariaBusy === "true" ) {
			event.preventDefault();
			return;
		}
		const choice = actionOf( trigger );
		action = trigger;
		selected = choice;
		confirmed = false;
		courtsByDay.clear();
		days = [];
		day = null;
		form.reset();
		if ( choice.session === null && choice.first ) {
			first.value = choice.first;
			if ( last.value < first.value ) last.value = first.value;
		}
		field( "name" ).textContent = nameOf( choice );
		field( "setup" ).hidden = false;
		field( "range" ).hidden = choice.session !== null;
		first.required = last.required = choice.session === null;
		field( "conflicts" ).hidden = error.hidden = summary.hidden = skips.hidden = true;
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
		dayPicker.hide();
		returnFocus( action );
	} );
	field<HTMLButtonElement>( "copy" ).addEventListener( "click", async event => {
		const button = event.currentTarget as HTMLButtonElement;
		const copied = await navigator.clipboard?.writeText( listText() ).then( () => true, () => false ) ?? false;
		if ( !copied ) {
			const range = document.createRange();
			range.selectNodeContents( list );
			window.getSelection()?.removeAllRanges();
			window.getSelection()?.addRange( range );
		}
		button.textContent = copied ? "Copied" : "Selected: Press Ctrl+C";
	} );
	field<HTMLButtonElement>( "print" ).addEventListener( "click", () => {
		const frame = document.createElement( "iframe" );
		frame.hidden = true;
		const page = document.implementation.createHTMLDocument( field( "conflict-title" ).textContent ?? "" );
		const heading = page.createElement( "h1" );
		heading.textContent = `${field( "name" ).textContent}: ${field( "conflict-title" ).textContent}`;
		page.body.append( heading, list.cloneNode( true ) );
		if ( !skips.hidden ) {
			const note = page.createElement( "p" );
			note.textContent = skips.textContent;
			page.body.append( note );
		}
		frame.srcdoc = page.documentElement.outerHTML;
		frame.addEventListener( "load", () => {
			frame.contentWindow?.addEventListener( "afterprint", () => frame.remove() );
			frame.contentWindow?.print();
		} );
		document.body.append( frame );
	} );
	form.addEventListener( "submit", async event => {
		event.preventDefault();
		const choice = selected;
		if ( !choice || busy || submit.hidden || submit.disabled ) return;
		error.hidden = true;
		if ( !confirmed && !ready() ) {
			error.textContent = "Choose courts for every day.";
			error.hidden = false;
			dayButton.focus();
			return;
		}
		courtPicker.hide();
		dayPicker.hide();
		busy = close.disabled = titleClose.disabled = submit.disabled = inputs.disabled = true;
		const courts = days.map( d => ( { day: d.day, courts: courtsByDay.get( d.day ) ?? [] } ) );
		const dates = choice.session !== null ? { session: choice.session, first: null, last: null } : { session: null, first: first.value, last: last.value };
		const response = await postJson( root.dataset.url!, { programId: choice.programId, scheduleKey: choice.scheduleKey, levelKey: choice.levelKey, specialKey: choice.specialKey, courts, ...dates, confirmed }, form )
			.then( r => r.ok ? r.json() as Promise<ScheduleResult> : null ).catch( () => null );
		busy = close.disabled = titleClose.disabled = submit.disabled = inputs.disabled = false;
		if ( !response || response.error ) {
			error.textContent = response?.error ?? "Could not schedule the classes. Try again.";
			error.hidden = false;
			return;
		}
		confirmed = response.requiresConfirmation;
		const conflicts = response.conflicts.length;
		field( "setup" ).hidden = true;
		submit.hidden = !confirmed;
		submit.textContent = "Book the Rest";
		close.textContent = confirmed ? "Cancel" : "Done";
		const booked = response.booked === 1 ? "1 class booked." : `${response.booked} classes booked.`;
		summary.textContent = confirmed
			? `${conflicts === 1 ? "1 date has a conflict" : `${conflicts} dates have conflicts`}. Book the Rest books every other date and lists these to book by hand.`
			: conflicts > 0 ? `${booked} Book the ${conflicts === 1 ? "date" : "dates"} below by hand in Bookings.` : booked;
		summary.hidden = false;
		skips.textContent = sessionSkips ? `For information: the session ${sessionSkips.replace( /^Skips/, "skips" )}, so those dates weren't scheduled.` : "";
		skips.hidden = confirmed || !sessionSkips;
		field( "conflict-title" ).textContent = confirmed ? "Conflicts" : "Book These by Hand";
		field( "copy" ).textContent = "Copy";
		field( "copy" ).hidden = field( "print" ).hidden = confirmed;
		field( "conflicts" ).hidden = conflicts === 0;
		list.replaceChildren( ...response.conflicts.map( conflict => {
			const item = document.createElement( "li" );
			item.textContent = `${dateLabel.format( new Date( conflict.date ) )}, ${conflict.time}: ${conflict.reason}`;
			return item;
		} ) );
		summary.focus();
	} );
}
