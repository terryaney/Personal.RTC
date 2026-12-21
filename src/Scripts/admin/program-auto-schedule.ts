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

interface ScheduleSlot {
	key: string;
	day: number;
	name: string;
	start: number;
	end: number;
	blocked: Record<string, string>;
	closed: string | null;
	busy: Record<string, { start: number; end: number; why: string }[]>;
	classes: { start: number; end: number; times: string; key: string }[];
	defaults: number[];
	defaultMoves: Move[];
}

interface Move {
	at: number;
	courts: number[];
}

interface Stretch {
	start: number;
	end: number;
	courts: number[];
}

const halfHour = 30;
const clock = ( minutes: number ) => {
	const hour = Math.floor( minutes / 60 );
	return `${( hour + 11 ) % 12 + 1}:${String( minutes % 60 ).padStart( 2, "0" )}${hour < 12 ? "am" : "pm"}`;
};
const courtsText = ( courts: number[] ) => courts.length === 0 ? "Choose Courts" : courts.length === 1 ? `Court ${courts[ 0 ]}` : `Courts ${courts.join( ", " )}`;
const whyFor = ( s: ScheduleSlot, court: number, from: number, to: number ) =>
	s.closed ?? ( s.busy[ court ] ?? [] ).filter( b => b.start < to && b.end > from ).map( b => b.why ).sort().pop();
const nextHalfHour = ( after: number ) => ( Math.floor( after / halfHour ) + 1 ) * halfHour;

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
	const courtsBySlot = new Map<string, number[]>();
	const movesBySlot = new Map<string, Move[]>();
	const moves = field( "moves" );
	const mainAt = field( "main-at" );
	const mainActs = field( "main-acts" );
	const startOver = mainActs.querySelector<HTMLButtonElement>( "[data-move-over]" )!;
	let slots: ScheduleSlot[] = [];
	let slot: string | null = null;
	let action: HTMLElement | null = null;
	let selected: ScheduleAction | null = null;
	let busy = false;
	let confirmed = false;
	let sessionSkips = "";
	let availabilityRequest: AbortController | null = null;

	const courtOptionOf = ( court: number ) => courtOptions.find( option => Number( option.dataset.autoCourt ) === court );
	const pickedCourts = () => courtOptions.filter( option => option.ariaSelected === "true" ).map( option => Number( option.dataset.autoCourt ) );
	const slotOf = ( key: string | null ) => slots.find( x => x.key === key );
	const stretchesOf = ( s: ScheduleSlot ): Stretch[] => {
		const rows: Move[] = [ { at: s.start, courts: courtsBySlot.get( s.key ) ?? [] }, ...movesBySlot.get( s.key ) ?? [] ];
		return rows.map( ( row, k ) => ( { start: row.at, end: rows[ k + 1 ]?.at ?? s.end, courts: row.courts } ) );
	};
	const hasCourts = ( key: string ) => {
		const s = slotOf( key );
		return !!s && stretchesOf( s ).every( st => st.courts.length > 0 && st.courts.every( c => !whyFor( s, c, st.start, st.end ) ) );
	};
	const ready = () => slots.length > 0 && slots.every( s => hasCourts( s.key ) );
	const showCourtOptions = () => courtOptions.forEach( option => {
		const court = Number( option.dataset.autoCourt );
		const current = slotOf( slot );
		const why = current ? whyFor( current, court, current.start, stretchesOf( current )[ 0 ].end ) : undefined;
		option.disabled = !!why && option.ariaSelected !== "true";
		const note = document.createElement( "small" );
		note.textContent = `(${why})`;
		option.querySelector( ".admin-picker-label" )!.replaceChildren( `Court ${court}`, ...( why ? [ " ", note ] : [] ) );
	} );
	const slotLabel = ( s: ScheduleSlot ) => {
		const label = document.createElement( "span" );
		label.className = "admin-picker-label";
		label.textContent = s.name;
		return label;
	};
	const showSlots = () => {
		dayList.replaceChildren( ...slots.map( s => {
			const option = document.createElement( "button" );
			option.type = "button";
			option.className = "dropdown-item";
			option.role = "option";
			option.ariaSelected = String( s.key === slot );
			option.dataset.autoDayOption = s.key;
			option.ariaLabel = hasCourts( s.key ) ? `${s.name}, courts chosen` : s.name;
			option.append( slotLabel( s ) );
			return option;
		} ) );
		const current = slots.find( s => s.key === slot );
		dayButton.replaceChildren( ...( current ? [ slotLabel( current ) ] : [] ) );
		sessions.querySelectorAll<HTMLElement>( "[data-auto-hours-slot]" ).forEach( row => {
			const key = row.dataset.autoHoursSlot!;
			row.querySelector( ".admin-auto-day-check" )?.classList.toggle( "is-set", hasCourts( key ) );
			row.ariaCurrent = key === slot ? "true" : null;
			const none = !slots.some( s => s.key === key );
			row.classList.toggle( "is-none", none );
			row.tabIndex = none ? -1 : 0;
			row.title = none ? "No classes left to schedule at this time" : "";
		} );
		submit.disabled = busy || !ready();
	};
	const showCourts = () => {
		const courts = pickedCourts();
		courtsButton.textContent = courtsText( courts );
		courtsButton.classList.toggle( "admin-picker-empty", courts.length === 0 );
	};
	const spansOf = ( key: string, start: number, end: number ) => {
		const s = slotOf( key );
		const stretches = s ? stretchesOf( s ) : [ { start, end, courts: courtsBySlot.get( key ) ?? [] } ];
		const spans = stretches.flatMap( st => st.courts.map( court => ( { court, start: st.start, end: st.end } ) ) )
			.sort( ( x, y ) => x.court - y.court || x.start - y.start );
		return spans.reduce<typeof spans>( ( joined, span ) => {
			const last = joined.at( -1 );
			if ( last?.court === span.court && last.end === span.start ) last.end = span.end;
			else joined.push( { ...span } );
			return joined;
		}, [] );
	};
	const showGrid = () => {
		const preview = availability.querySelector<HTMLElement>( `[data-auto-slot-preview="${slot}"]` );
		const grid = preview?.querySelector<HTMLElement>( "[data-auto-grid]" );
		const current = slotOf( slot );
		if ( !preview || !grid || !current || !selected ) return;
		const title = selected.programName;
		const chips: PendingChip[] = current.classes.flatMap( c => spansOf( c.key, c.start, c.end ).map( span =>
			( { court: span.court, start: span.start, end: span.end, kind: kindOf( "Program" ), title, times: c.times, group: c.key } ) ) );
		const stretches = stretchesOf( current );
		const rowAt = ( at: number | null ) => Math.max( 0, at === null ? 0 : stretches.findIndex( st => st.start <= at && at < st.end ) );
		const takes = ( court: number, k: number ) => k === 0
			? courtOptionOf( court )?.disabled === false
			: stretches[ k ].courts.includes( court ) || !whyFor( current, court, stretches[ k ].start, stretches[ k ].end );
		renderSchedulePreview( grid, JSON.parse( grid.dataset.autoGrid! ) as ScheduleView, Number( grid.dataset.from ), Number( grid.dataset.until ), chips, {
			canPick: ( court, at ) => !busy && ( at === null ? stretches.some( ( _, k ) => takes( court, k ) ) : takes( court, rowAt( at ) ) ),
			onPick: ( court, at ) => {
				const k = rowAt( at );
				if ( busy || !takes( court, k ) ) return;
				if ( k === 0 ) return toggleCourt( courtOptionOf( court ) );
				const move = movesBySlot.get( current.key )![ k - 1 ];
				move.courts = move.courts.includes( court ) ? move.courts.filter( c => c !== court ) : [ ...move.courts, court ].sort( ( x, y ) => x - y );
				paintMove( current, k - 1 );
				refresh();
			}
		} );
		placeCourts( preview );
	};
	const paintMove = ( s: ScheduleSlot, k: number ) => {
		const row = moves.querySelector<HTMLElement>( `[data-move="${k}"]` );
		const stretch = stretchesOf( s )[ k + 1 ];
		if ( !row || !stretch ) return;
		const button = row.querySelector<HTMLButtonElement>( "[data-move-courts]" )!;
		button.textContent = courtsText( stretch.courts );
		button.classList.toggle( "admin-picker-empty", stretch.courts.length === 0 );
		row.querySelectorAll<HTMLButtonElement>( "[data-move-court]" ).forEach( option => {
			const court = Number( option.dataset.moveCourt );
			const why = whyFor( s, court, stretch.start, stretch.end );
			option.ariaSelected = String( stretch.courts.includes( court ) );
			option.disabled = !!why && option.ariaSelected !== "true";
			const label = option.querySelector( ".admin-picker-label" )!;
			const note = document.createElement( "small" );
			note.textContent = `(${why})`;
			label.replaceChildren( `Court ${court}`, ...( why ? [ " ", note ] : [] ) );
		} );
	};
	const canAddMove = ( s: ScheduleSlot ) => {
		const last = stretchesOf( s ).at( -1 )!;
		return last.courts.length > 0 && nextHalfHour( last.start ) < s.end;
	};
	const renderMoves = () => {
		const s = slotOf( slot );
		moves.replaceChildren();
		if ( !s ) return;
		mainAt.textContent = `At ${clock( s.start )},`;
		const list = movesBySlot.get( s.key ) ?? [];
		const courts = courtOptions.map( option => Number( option.dataset.autoCourt ) );
		if ( list.length > 0 ) {
			const then = document.createElement( "div" );
			then.className = "admin-chain-then";
			then.textContent = "Then do the following moves:";
			moves.append( then );
		}
		list.forEach( ( move, k ) => {
			const from = k === 0 ? s.start : list[ k - 1 ].at;
			const times: number[] = [];
			for ( let t = nextHalfHour( from ); t < s.end; t += halfHour ) times.push( t );
			const at = times.length > 1
				? `<b>At</b><select class="form-select admin-chain-at" aria-label="Move time" data-move-at>${times.map( t => `<option value="${t}"${t === move.at ? " selected" : ""}>${clock( t )}</option>` ).join( "" )}</select>`
				: `<b>At ${clock( move.at )},</b>`;
			const row = document.createElement( "div" );
			row.className = "admin-chain-row is-then";
			row.dataset.move = String( k );
			row.innerHTML = `${at}<span>use</span>
				<div class="dropdown admin-picker admin-chain-pick">
					<button type="button" class="form-select admin-picker-toggle" aria-label="Courts from ${clock( move.at )}" data-move-courts
						data-bs-toggle="dropdown" data-bs-display="static" data-bs-auto-close="outside" aria-controls="program-auto-move-court-list-${k}" aria-haspopup="listbox" aria-expanded="false"></button>
					<div id="program-auto-move-court-list-${k}" class="dropdown-menu admin-menu admin-picker-menu admin-auto-courts" role="listbox" aria-label="Courts from ${clock( move.at )}" aria-multiselectable="true">
						${courts.map( c => `<button type="button" class="dropdown-item" role="option" aria-selected="false" data-move-court="${c}"><span class="admin-picker-dot" aria-hidden="true"></span><span class="admin-picker-label">Court ${c}</span></button>` ).join( "" )}
					</div>
				</div>
				<div class="admin-chain-acts"><button type="button" class="admin-chain-act is-danger" data-move-remove>Remove</button></div>`;
			moves.append( row );
			paintMove( s, k );
		} );
	};
	const refresh = () => {
		const s = slotOf( slot );
		const add = courtsField.querySelector<HTMLElement>( "[data-move-add]" );
		if ( s && add ) add.hidden = !canAddMove( s );
		startOver.hidden = !s || stretchesOf( s ).every( st => st.courts.length === 0 );
		showCourtOptions();
		showCourts();
		showSlots();
		showGrid();
	};
	courtsField.addEventListener( "click", event => {
		const s = slotOf( slot );
		if ( !s || busy ) return;
		if ( closest( event.target, "[data-move-over]" ) ) {
			courtsBySlot.set( s.key, [] );
			movesBySlot.set( s.key, [] );
			courtOptions.forEach( option => option.ariaSelected = "false" );
			renderMoves();
			refresh();
			courtsButton.focus();
			return;
		}
		const list = movesBySlot.get( s.key ) ?? [];
		const k = Number( closest<HTMLElement>( event.target, "[data-move]" )?.dataset.move );
		const option = closest<HTMLButtonElement>( event.target, "[data-move-court]" );
		if ( option && !option.disabled ) {
			const court = Number( option.dataset.moveCourt );
			const move = list[ k ];
			move.courts = move.courts.includes( court ) ? move.courts.filter( c => c !== court ) : [ ...move.courts, court ].sort( ( x, y ) => x - y );
			paintMove( s, k );
			refresh();
			return;
		}
		if ( closest( event.target, "[data-move-remove]" ) ) {
			list.splice( k, 1 );
			movesBySlot.set( s.key, list );
			renderMoves();
			refresh();
			( courtsField.querySelector<HTMLElement>( "[data-move-add]:not([hidden])" ) ?? courtsButton ).focus();
			return;
		}
		if ( closest( event.target, "[data-move-add]" ) ) {
			const last = stretchesOf( s ).at( -1 )!;
			const courts = courtOptions.map( option => Number( option.dataset.autoCourt ) ).filter( c => !last.courts.includes( c ) );
			let at = nextHalfHour( last.start );
			while ( at < s.end && !courts.some( c => !whyFor( s, c, at, s.end ) && whyFor( s, c, at - halfHour, s.end ) ) ) at += halfHour;
			movesBySlot.set( s.key, [ ...list, { at: at < s.end ? at : nextHalfHour( last.start ), courts: [ ...last.courts ] } ] );
			renderMoves();
			refresh();
			moves.querySelector<HTMLElement>( `[data-move="${list.length}"] [data-move-at]` )?.focus();
		}
	} );
	moves.addEventListener( "change", event => {
		const select = closest<HTMLSelectElement>( event.target, "[data-move-at]" );
		const s = slotOf( slot );
		if ( !select || !s ) return;
		const k = Number( closest<HTMLElement>( select, "[data-move]" )!.dataset.move );
		const list = movesBySlot.get( s.key ) ?? [];
		list[ k ].at = Number( select.value );
		list.length = k + 1;
		renderMoves();
		refresh();
		moves.querySelector<HTMLElement>( `[data-move="${k}"] [data-move-at]` )?.focus();
	} );
	const pickSlot = ( next: string ) => {
		slot = next;
		const courts = courtsBySlot.get( next ) ?? [];
		courtOptions.forEach( option => option.ariaSelected = String( courts.includes( Number( option.dataset.autoCourt ) ) ) );
		availability.querySelectorAll<HTMLElement>( "[data-auto-slot-preview]" ).forEach( preview => preview.hidden = preview.dataset.autoSlotPreview !== next );
		renderMoves();
		refresh();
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
			slots = JSON.parse( loaded.dataset.days || "[]" ) as ScheduleSlot[];
			slots.forEach( s => {
				if ( courtsBySlot.has( s.key ) || s.defaults.length === 0 ) return;
				courtsBySlot.set( s.key, s.defaults );
				movesBySlot.set( s.key, s.defaultMoves.map( m => ( { at: m.at, courts: [ ...m.courts ] } ) ) );
			} );
			courtsField.hidden = slots.length === 0;
			inputs.disabled = false;
			if ( slots.length > 0 ) pickSlot( slots.some( s => s.key === slot ) ? slot! : slots[ 0 ].key );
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
		if ( option && !busy ) pickSlot( option.dataset.autoDayOption! );
	} );
	const pickRow = ( target: EventTarget | null ) => {
		const key = closest<HTMLElement>( target, "[data-auto-hours-slot]" )?.dataset.autoHoursSlot;
		if ( key && !busy && slots.some( s => s.key === key ) ) pickSlot( key );
	};
	sessions.addEventListener( "click", event => pickRow( event.target ) );
	sessions.addEventListener( "keydown", event => {
		if ( event.key !== "Enter" && event.key !== " " ) return;
		if ( !closest( event.target, "[data-auto-hours-slot]" ) ) return;
		event.preventDefault();
		pickRow( event.target );
	} );
	courtList.addEventListener( "click", event => toggleCourt( closest<HTMLButtonElement>( event.target, "[data-auto-court]" ) ) );
	function toggleCourt( option: HTMLButtonElement | null | undefined ) {
		if ( !option || option.disabled || busy || slot === null ) return;
		option.ariaSelected = String( option.ariaSelected !== "true" );
		courtsBySlot.set( slot, pickedCourts() );
		refresh();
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
		courtsBySlot.clear();
		movesBySlot.clear();
		slots = [];
		slot = null;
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
			error.textContent = "Choose courts for every class time.";
			error.hidden = false;
			dayButton.focus();
			return;
		}
		courtPicker.hide();
		dayPicker.hide();
		busy = close.disabled = titleClose.disabled = submit.disabled = inputs.disabled = true;
		const courts = slots.map( s => ( { day: s.day, start: s.start, end: s.end, courts: courtsBySlot.get( s.key ) ?? [], moves: movesBySlot.get( s.key ) ?? [] } ) );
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
