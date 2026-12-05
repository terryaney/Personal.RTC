type View = "days" | "months" | "years";

const weekdays = [ "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" ];
const months = [ "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" ];
const dateLabel = new Intl.DateTimeFormat( "en-US", { dateStyle: "full", timeZone: "UTC" } );

function calendarDate( year: number, month: number, day = 1 ): Date {
	const date = new Date( 0 );
	date.setUTCFullYear( year, month, day );
	return date;
}

export function startDatePickers(): void {
	document.querySelectorAll<HTMLElement>( "[data-date-picker]" ).forEach( startDatePicker );
}

function startDatePicker( root: HTMLElement ): void {
	const { selected, today, first, last, dateUrl, omitToday } = root.dataset as Record<string, string>;
	const selectedDate = new Date( selected );
	const firstYear = Number( first.slice( 0, 4 ) );
	const lastYear = Number( last.slice( 0, 4 ) );
	const title = root.querySelector<HTMLElement>( "[data-calendar-title]" )!;
	const body = root.querySelector<HTMLElement>( "[data-calendar-body]" )!;
	const previous = root.querySelector<HTMLButtonElement>( '[data-calendar-step="-1"]' )!;
	const next = root.querySelector<HTMLButtonElement>( '[data-calendar-step="1"]' )!;
	const toggle = root.querySelector<HTMLButtonElement>( "[data-bs-toggle=dropdown]" )!;
	let view: View = "days";
	let year = selectedDate.getUTCFullYear();
	let month = selectedDate.getUTCMonth();
	let yearPage = 0;

	const goTo = ( target: View ) => {
		view = target;
		if ( view === "years" ) yearPage = Math.floor( ( year - 1 ) / 12 ) * 12 + 1;
		render();
		( body.querySelector<HTMLElement>( ".is-selected:not(:disabled), [aria-current=date]" )
			?? body.querySelector<HTMLElement>( "button:not(:disabled), a[href]" ) )?.focus();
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
			const iso = date.toISOString().slice( 0, 10 );
			const label = dateLabel.format( date );
			const allowed = first <= iso && iso <= last;
			const cell = allowed ? document.createElement( "a" ) : document.createElement( "span" );
			cell.className = "rtc-calendar-cell";
			cell.textContent = String( day );
			cell.setAttribute( "aria-label", iso === today ? `${label}, Today` : label );
			cell.classList.toggle( "is-today", iso === today );
			if ( iso === selected ) cell.setAttribute( "aria-current", "date" );
			if ( cell instanceof HTMLAnchorElement ) {
				const url = new URL( dateUrl, location.href );
				if ( iso === today && omitToday === "true" ) url.searchParams.delete( "date" );
				else url.searchParams.set( "date", iso );
				cell.href = url.href;
			}
			else cell.setAttribute( "aria-disabled", "true" );
			grid.append( cell );
		}
		return grid;
	};

	const monthAvailable = ( candidate: Date ) => {
		const key = candidate.toISOString().slice( 0, 7 );
		return first.slice( 0, 7 ) <= key && key <= last.slice( 0, 7 );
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
	previous.addEventListener( "click", () => move( -1 ) );
	next.addEventListener( "click", () => move( 1 ) );
	toggle.addEventListener( "show.bs.dropdown", () => {
		view = "days";
		year = selectedDate.getUTCFullYear();
		month = selectedDate.getUTCMonth();
		render();
	} );
}
