import { closest } from "./dom.js";
import { pickerPopper } from "./picker.js";

type View = "days" | "months" | "years";

/** What a calendar shows, read each time its dropdown opens; dates are "yyyy-MM-dd". */
interface Calendar {
	selected: string;
	today: string;
	first: string;
	last: string;
	/** The control for a day that can be picked. */
	day( iso: string ): HTMLElement;
}

/** The class names and icon one stylesheet gives the date box's parts. */
export interface DateLook {
	group: string;
	button: string;
	icon: string;
}

export const adminDateLook: DateLook = { group: "admin-date-box", button: "admin-date-go", icon: "#admin-i-calendar" };

export const publicDateLook: DateLook = { group: "rtc-date-box", button: "rtc-date-go", icon: "#rtc-i-calendar" };

const weekdays = [ "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" ];
const months = [ "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" ];
const dateLabel = new Intl.DateTimeFormat( "en-US", { dateStyle: "full", timeZone: "UTC" } );

function calendarDate( year: number, month: number, day = 1 ): Date {
	const date = new Date( 0 );
	date.setUTCFullYear( year, month, day );
	return date;
}

const isoOf = ( date: Date ): string => date.toISOString().slice( 0, 10 );
const yearOf = ( iso: string ): number => Number( iso.slice( 0, 4 ) );

/** "2026-12-05" → "12/5/2026"; "" stays "". */
const typedText = ( iso: string ): string => {
	const [ year, month, day ] = iso.split( "-" );
	return iso ? `${ Number( month ) }/${ Number( day ) }/${ year }` : "";
};

/** "12/5/2026", "12-5-26" or "2026-12-05" → "2026-12-05"; null for anything else. */
const typedDate = ( text: string ): string | null => {
	const monthFirst = /^(\d{1,2})([/-])(\d{1,2})\2(\d{4}|\d{2})$/.exec( text );
	const dashed = /^(\d{4})-(\d{2})-(\d{2})$/.exec( text );
	if ( !monthFirst && !dashed ) return null;

	const [ year, month, day ] = monthFirst
		? [ Number( monthFirst[ 4 ] ) + ( monthFirst[ 4 ].length === 2 ? 2000 : 0 ), Number( monthFirst[ 1 ] ), Number( monthFirst[ 3 ] ) ]
		: dashed!.slice( 1 ).map( Number );
	const date = calendarDate( year, month - 1, day );
	return year > 0 && date.getUTCMonth() === month - 1 && date.getUTCDate() === day ? isoOf( date ) : null;
};

const localToday = (): string => {
	const now = new Date();
	return isoOf( calendarDate( now.getFullYear(), now.getMonth(), now.getDate() ) );
};

const calendarKeys = new WeakMap<Element, ( e: KeyboardEvent ) => void>();
let readingKeys = false;

// On window: Bootstrap's capture listener on document would otherwise swallow Up and Down.
const readCalendarKeys = () => {
	if ( readingKeys ) return;
	readingKeys = true;
	window.addEventListener( "keydown", e => {
		const menu = closest( e.target, ".dropdown-menu" );
		if ( menu ) calendarKeys.get( menu )?.( e );
	}, true );
};

function startCalendar( root: HTMLElement, toggle: HTMLElement, read: () => Calendar ): void {
	const title = root.querySelector<HTMLElement>( "[data-calendar-title]" )!;
	const body = root.querySelector<HTMLElement>( "[data-calendar-body]" )!;
	const previous = root.querySelector<HTMLButtonElement>( '[data-calendar-step="-1"]' )!;
	const next = root.querySelector<HTMLButtonElement>( '[data-calendar-step="1"]' )!;
	let shown: Calendar;
	let selectedDate: Date;
	let view: View = "days";
	let year = 0;
	let month = 0;
	let yearPage = 0;
	let leftFrom: HTMLElement | null = null;

	const cellAt = ( at: number ) => body.querySelector<HTMLElement>( `[data-calendar-at="${at}"]:is(button, a):not(:disabled)` );
	const current = () => body.querySelector<HTMLElement>( ".is-selected:not(:disabled), :is(button, a)[aria-current=date]" )
		?? body.querySelector<HTMLElement>( "button:not(:disabled), a[href]" );

	const goTo = ( target: View ) => {
		view = target;
		if ( view === "years" ) yearPage = Math.floor( ( year - 1 ) / 12 ) * 12 + 1;
		render();
		current()?.focus();
	};

	const button = ( text: string, className: string, onClick: () => void, label?: string ) => {
		const control = document.createElement( "button" );
		control.type = "button";
		control.className = className;
		control.textContent = text;
		if ( label ) control.setAttribute( "aria-label", label );
		control.addEventListener( "click", onClick );
		return control;
	};

	const dayGrid = () => {
		const grid = document.createElement( "div" );
		grid.className = "rtc-calendar-days";
		for ( const weekday of weekdays ) {
			const label = document.createElement( "abbr" );
			label.title = weekday;
			label.textContent = weekday[ 0 ];
			grid.append( label );
		}
		for ( let i = 0; i < calendarDate( year, month ).getUTCDay(); i++ ) grid.append( document.createElement( "span" ) );
		const days = calendarDate( year, month + 1, 0 ).getUTCDate();
		for ( let day = 1; day <= days; day++ ) {
			const date = calendarDate( year, month, day );
			const iso = isoOf( date );
			const label = dateLabel.format( date );
			const allowed = shown.first <= iso && iso <= shown.last;
			const cell = allowed ? shown.day( iso ) : document.createElement( "span" );
			cell.className = "rtc-calendar-cell";
			cell.dataset.calendarAt = String( day );
			cell.textContent = String( day );
			cell.setAttribute( "aria-label", iso === shown.today ? `${label}, Today` : label );
			cell.classList.toggle( "is-today", iso === shown.today );
			if ( iso === shown.selected ) cell.setAttribute( "aria-current", "date" );
			if ( !allowed ) cell.setAttribute( "aria-disabled", "true" );
			grid.append( cell );
		}
		return grid;
	};

	const monthAvailable = ( candidate: Date ) => {
		const key = candidate.toISOString().slice( 0, 7 );
		return shown.first.slice( 0, 7 ) <= key && key <= shown.last.slice( 0, 7 );
	};

	function render(): void {
		if ( view === "days" ) {
			title.replaceChildren( button( months[ month ], "rtc-calendar-drill", () => goTo( "months" ), `${months[ month ]}, choose a month` ),
				button( String( year ), "rtc-calendar-drill", () => goTo( "years" ), `${year}, choose a year` ) );
			previous.ariaLabel = "Previous month";
			next.ariaLabel = "Next month";
			previous.disabled = !monthAvailable( calendarDate( year, month - 1 ) );
			next.disabled = !monthAvailable( calendarDate( year, month + 1 ) );
			body.replaceChildren( dayGrid() );
			return;
		}

		const firstYear = yearOf( shown.first );
		const lastYear = yearOf( shown.last );
		const grid = document.createElement( "div" );
		grid.className = "rtc-calendar-options";
		if ( view === "months" ) {
			title.replaceChildren( button( String( year ), "rtc-calendar-drill", () => goTo( "years" ), `${year}, choose a year` ) );
			previous.ariaLabel = "Previous year";
			next.ariaLabel = "Next year";
			previous.disabled = year <= firstYear;
			next.disabled = year >= lastYear;
			for ( const [ index, name ] of months.entries() ) {
				const cell = button( name.slice( 0, 3 ), "rtc-calendar-cell", () => { month = index; goTo( "days" ); }, name );
				cell.dataset.calendarAt = String( index );
				cell.disabled = !monthAvailable( calendarDate( year, index ) );
				cell.classList.toggle( "is-selected", year === selectedDate.getUTCFullYear() && index === selectedDate.getUTCMonth() );
				grid.append( cell );
			}
		}
		else {
			const pageEnd = Math.min( yearPage + 11, 9999 );
			title.textContent = `${yearPage}-${pageEnd}`;
			previous.ariaLabel = "Previous 12 years";
			next.ariaLabel = "Next 12 years";
			previous.disabled = yearPage <= firstYear;
			next.disabled = pageEnd >= lastYear;
			for ( let value = yearPage; value <= pageEnd; value++ ) {
				const cell = button( String( value ), "rtc-calendar-cell", () => { year = value; goTo( "months" ); } );
				cell.dataset.calendarAt = String( value );
				cell.disabled = value < firstYear || value > lastYear;
				cell.classList.toggle( "is-selected", value === selectedDate.getUTCFullYear() );
				grid.append( cell );
			}
		}
		body.replaceChildren( grid );
	}

	const move = ( by: number ) => {
		if ( view === "days" ) {
			const adjacent = calendarDate( year, month + by );
			year = adjacent.getUTCFullYear();
			month = adjacent.getUTCMonth();
		}
		else if ( view === "months" ) year += by;
		else yearPage += by * 12;
		render();
		if ( ( by < 0 ? previous : next ).disabled ) ( title.querySelector<HTMLElement>( "button" ) ?? ( by < 0 ? next : previous ) ).focus();
	};
	const showDay = ( date: Date ) => {
		if ( date.getUTCFullYear() !== year || date.getUTCMonth() !== month ) {
			year = date.getUTCFullYear();
			month = date.getUTCMonth();
			render();
		}
		cellAt( date.getUTCDate() )?.focus();
	};

	const step = ( cell: HTMLElement, by: number, mayTurnPage: boolean ): boolean => {
		const at = Number( cell.dataset.calendarAt );
		if ( view === "days" ) {
			const date = calendarDate( year, month, at + by );
			const iso = isoOf( date );
			if ( iso < shown.first || iso > shown.last || ( !mayTurnPage && date.getUTCMonth() !== month ) ) return false;
			showDay( date );
		}
		else if ( view === "months" ) {
			const date = calendarDate( year, at + by );
			if ( !monthAvailable( date ) || ( !mayTurnPage && date.getUTCFullYear() !== year ) ) return false;
			if ( date.getUTCFullYear() !== year ) {
				year = date.getUTCFullYear();
				render();
			}
			cellAt( date.getUTCMonth() )?.focus();
		}
		else {
			const value = at + by;
			const turns = value < yearPage || value > yearPage + 11;
			if ( value < yearOf( shown.first ) || value > yearOf( shown.last ) || ( !mayTurnPage && turns ) ) return false;
			if ( turns ) {
				yearPage += by < 0 ? -12 : 12;
				render();
			}
			cellAt( value )?.focus();
		}
		return true;
	};

	const turn = ( cell: HTMLElement | null, by: number, wholeYear: boolean ) => {
		const at = Number( cell?.dataset.calendarAt );
		if ( view !== "days" ) {
			if ( ( by < 0 ? previous : next ).disabled ) return;
			move( by );
			( cellAt( view === "years" ? at + by * 12 : at ) ?? current() )?.focus();
			return;
		}
		const months = by * ( wholeYear ? 12 : 1 );
		const length = calendarDate( year, month + months + 1, 0 ).getUTCDate();
		const date = calendarDate( year, month + months, Math.min( at || 1, length ) );
		const iso = isoOf( date );
		showDay( iso < shown.first ? new Date( shown.first ) : iso > shown.last ? new Date( shown.last ) : date );
	};

	const keydown = ( e: KeyboardEvent ) => {
		const paging = e.key === "PageUp" ? -1 : e.key === "PageDown" ? 1 : 0;
		const across = e.key === "ArrowLeft" ? -1 : e.key === "ArrowRight" ? 1 : 0;
		const down = e.key === "ArrowUp" ? -1 : e.key === "ArrowDown" ? 1 : 0;
		if ( e.altKey || e.metaKey || ( !paging && ( !( across || down ) || e.ctrlKey || e.shiftKey ) ) ) return;
		e.preventDefault();
		e.stopPropagation();

		const cell = closest<HTMLElement>( e.target, "[data-calendar-at]" );
		const columns = view === "days" ? 7 : 3;
		if ( paging ) turn( cell ?? current(), paging, e.shiftKey || e.ctrlKey );
		else if ( cell && across ) step( cell, across, true );
		else if ( cell && down > 0 ) step( cell, columns, true );
		else if ( cell ) {
			if ( step( cell, -columns, false ) ) return;
			leftFrom = cell;
			( title.querySelector<HTMLElement>( "button" ) ?? ( previous.disabled ? next : previous ) ).focus();
		}
		else if ( down > 0 ) ( leftFrom?.isConnected ? leftFrom : current() )?.focus();
		else if ( across ) {
			const head = [ previous, ...title.querySelectorAll( "button" ), next ].filter( control => !control.disabled );
			head[ head.indexOf( e.target as HTMLButtonElement ) + across ]?.focus();
		}
	};

	const menu = body.closest( ".dropdown-menu" )!;
	calendarKeys.set( menu, keydown );
	readCalendarKeys();
	// Popper places the menu after the event, so the focus waits a frame.
	toggle.addEventListener( "shown.bs.dropdown", () => requestAnimationFrame( () => current()?.focus() ) );

	previous.addEventListener( "click", () => move( -1 ) );
	next.addEventListener( "click", () => move( 1 ) );
	toggle.addEventListener( "show.bs.dropdown", () => {
		shown = read();
		selectedDate = new Date( shown.selected );
		const start = new Date( shown.selected < shown.first ? shown.first : shown.selected > shown.last ? shown.last : shown.selected );
		view = "days";
		year = start.getUTCFullYear();
		month = start.getUTCMonth();
		render();
	} );
}

export function startDatePickers(): void {
	document.querySelectorAll<HTMLElement>( "[data-date-picker]" ).forEach( startDatePicker );
}

function startDatePicker( root: HTMLElement ): void {
	const { selected, today, first, last, dateUrl, omitToday } = root.dataset as Record<string, string>;
	startCalendar( root, root.querySelector<HTMLElement>( "[data-bs-toggle=dropdown]" )!, () => ( {
		selected, today, first, last,
		day: iso => {
			const link = document.createElement( "a" );
			const url = new URL( dateUrl, location.href );
			if ( iso === today && omitToday === "true" ) url.searchParams.delete( "date" );
			else url.searchParams.set( "date", iso );
			link.href = url.href;
			return link;
		}
	} ) );
}

interface DateBox {
	text: HTMLInputElement;
	draw: () => void;
}

const boxes = new Map<HTMLInputElement, DateBox>();
const invalidClasses = [ "is-invalid", "input-validation-error" ];
const unreadable = "Type a date like 12/5/2026.";
const typable = /^[\d/-]*$/;
let listening = false;

const listen = () => {
	if ( listening ) return;
	listening = true;

	document.addEventListener( "reset", e => {
		const form = e.target as HTMLFormElement;
		requestAnimationFrame( () => syncDateBoxes( form ) );
	}, true );

	// A novalidate form would send unreadable text as a blank date, clearing the saved one.
	document.addEventListener( "submit", e => {
		for ( const [ input, { text } ] of boxes ) {
			const typed = text.value.trim();
			if ( input.form !== e.target || text.disabled || !text.getClientRects().length || !typed || typedDate( typed ) !== null ) continue;
			e.preventDefault();
			e.stopPropagation();
			text.setCustomValidity( unreadable );
			text.reportValidity();
			return;
		}
	}, true );

	// On window, so Escape closes only the calendar, not the panel or dialog around it.
	window.addEventListener( "keydown", e => {
		if ( e.key !== "Escape" ) return;
		const toggle = closest( e.target, "[data-date-box]" )?.querySelector<HTMLElement>( "[data-bs-toggle=dropdown]" );
		if ( !toggle || toggle.getAttribute( "aria-expanded" ) !== "true" ) return;
		e.preventDefault();
		e.stopPropagation();
		bootstrap.Dropdown.getOrCreateInstance( toggle ).hide();
		toggle.parentElement!.querySelector( "input" )!.focus();
	}, true );
};

/**
 * An input[type=date] stays in the markup, hidden, and drives a text box with a calendar button.
 * Returns the text box, which takes the input's id. Enter opens the calendar; with data-date-enter-opens="false" it submits.
 */
export function makeDateBox( input: HTMLInputElement, look: DateLook ): HTMLInputElement {
	const made = boxes.get( input );
	if ( made ) return made.text;
	listen();

	const group = document.createElement( "div" );
	// has-validation keeps the button's corners rounded with the menu after it.
	group.className = `input-group has-validation${ input.classList.contains( "form-control-sm" ) ? " input-group-sm" : "" } ${ look.group }`;
	group.dataset.dateBox = "";
	if ( input.dataset.dateEnterOpens === "false" ) group.dataset.enterSubmits = "";
	group.innerHTML = `<input type="text" class="form-control" autocomplete="off" placeholder="m/d/yyyy">`
		+ `<button type="button" class="btn ${ look.button }" data-bs-toggle="dropdown" data-bs-auto-close="outside" aria-expanded="false" aria-label="Choose a date" tabindex="-1"><svg aria-hidden="true"><use href="${ look.icon }"></use></svg></button>`
		+ `<div class="dropdown-menu dropdown-menu-end rtc-calendar" role="group" aria-label="Choose a date">`
		+ `<div class="rtc-calendar-head"><button type="button" class="rtc-calendar-nav" data-calendar-step="-1">&lsaquo;</button><div class="rtc-calendar-title" data-calendar-title></div><button type="button" class="rtc-calendar-nav" data-calendar-step="1">&rsaquo;</button></div>`
		+ `<div data-calendar-body></div></div>`;
	const text = group.querySelector<HTMLInputElement>( "input" )!;
	const toggle = group.querySelector<HTMLButtonElement>( "[data-bs-toggle=dropdown]" )!;

	for ( const attribute of [ "id", "aria-describedby" ] ) {
		const value = input.getAttribute( attribute );
		if ( value === null ) continue;
		text.setAttribute( attribute, value );
		input.removeAttribute( attribute );
	}
	for ( const name of invalidClasses.filter( c => input.classList.contains( c ) ) ) {
		text.classList.add( name );
		text.setAttribute( "aria-invalid", "true" );
	}

	/** Why a date can't be saved; min and max are read each time, since scripts change them. */
	const problem = ( iso: string ): string => {
		const { min, max } = input;
		if ( !iso || ( !( min && iso < min ) && !( max && iso > max ) ) ) return "";
		return min && max ? `Choose a date from ${ typedText( min ) } to ${ typedText( max ) }.`
			: min ? `Choose a date on or after ${ typedText( min ) }.` : `Choose a date on or before ${ typedText( max ) }.`;
	};
	const draw = () => {
		text.value = typedText( input.value );
		text.setCustomValidity( problem( input.value ) );
	};
	const write = ( iso: string ) => {
		if ( input.value === iso ) return;
		input.value = iso;
		input.dispatchEvent( new Event( "input", { bubbles: true } ) );
		input.dispatchEvent( new Event( "change", { bubbles: true } ) );
	};
	// The box's validity is set before write, whose change listeners may report it.
	const commit = () => {
		const typed = text.value.trim();
		const iso = typed ? typedDate( typed ) : "";
		if ( iso === null ) {
			text.setCustomValidity( unreadable );
			write( "" );
			return;
		}
		text.value = typedText( iso );
		text.setCustomValidity( problem( iso ) );
		write( iso );
	};

	// Forms see only the native input's events, which fire once the typed date is read.
	let kept = { value: "", start: 0, end: 0 };
	text.addEventListener( "beforeinput", () => {
		kept = { value: text.value, start: text.selectionStart ?? 0, end: text.selectionEnd ?? 0 };
	} );
	// Typing, pasting or dropping anything but digits, / and - puts the previous text back; spaces around a pasted date are dropped.
	text.addEventListener( "input", e => {
		e.stopPropagation();
		if ( !typable.test( text.value ) ) {
			const trimmed = text.value.trim();
			if ( trimmed === kept.value || !typable.test( trimmed ) ) {
				text.value = kept.value;
				text.setSelectionRange( kept.start, kept.end );
				return;
			}
			text.value = trimmed;
		}
		text.setCustomValidity( "" );
	} );
	text.addEventListener( "change", e => {
		e.stopPropagation();
		commit();
	} );
	// Enter is read here first: a panel that prevents its default would otherwise get no change event.
	text.addEventListener( "keydown", e => {
		if ( e.key === "ArrowDown" || ( e.key === "Enter" && input.dataset.dateEnterOpens !== "false" ) ) {
			e.preventDefault();
			e.stopPropagation();
			commit();
			bootstrap.Dropdown.getOrCreateInstance( toggle ).show();
		}
		else if ( e.key === "Enter" ) commit();
	} );

	input.addEventListener( "invalid", e => {
		e.preventDefault();
		if ( !text.validity.customError ) text.setCustomValidity( input.validationMessage );
		text.reportValidity();
	} );
	input.addEventListener( "date:refresh", draw );

	const mirror = () => {
		text.disabled = toggle.disabled = input.disabled;
		text.required = input.required;
	};
	new MutationObserver( mirror ).observe( input, { attributeFilter: [ "disabled", "required" ] } );

	input.after( group );
	input.hidden = true;

	bootstrap.Dropdown.getOrCreateInstance( toggle, { popperConfig: pickerPopper( !!input.closest( ".admin-table-card, .modal-dialog-scrollable" ) ) } );
	startCalendar( group, toggle, () => {
		const today = localToday();
		const selected = input.value || today;
		const year = Number( selected.slice( 0, 4 ) );
		const { min, max } = input;
		return {
			selected, today,
			first: min || `${ Math.min( year, max ? Number( max.slice( 0, 4 ) ) : year ) - 10 }-01-01`,
			last: max || `${ Math.max( year, min ? Number( min.slice( 0, 4 ) ) : year ) + 10 }-12-31`,
			day: iso => {
				const day = document.createElement( "button" );
				day.type = "button";
				day.addEventListener( "click", () => {
					text.value = typedText( iso );
					commit();
					bootstrap.Dropdown.getOrCreateInstance( toggle ).hide();
					text.focus();
				} );
				return day;
			}
		};
	} );

	boxes.set( input, { text, draw } );
	mirror();
	draw();
	return text;
}

/** Builds a date box for every input[type=date] in scope. */
export function startDateBoxes( look: DateLook, scope: ParentNode = document ): void {
	scope.querySelectorAll<HTMLInputElement>( "input[type=date]" ).forEach( input => makeDateBox( input, look ) );
}

/** Redraws the boxes in scope from their inputs after a script set a value or a bound, forgetting boxes no longer on the page. */
export function syncDateBoxes( scope: Node = document ): void {
	boxes.forEach( ( box, input ) => {
		if ( !input.isConnected ) boxes.delete( input );
		else if ( scope.contains( input ) ) box.draw();
	} );
}
