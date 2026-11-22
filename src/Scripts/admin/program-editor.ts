import { closest } from "./dom.js";

interface LevelValues {
	name: string;
	shortName: string;
	description: string;
}

// The program editor: Details, Level and Schedules views on one page, and levels staged in the form until Save.
export function startProgramEditor(): void {
	const form = document.querySelector<HTMLFormElement>( "form[data-program-editor]" );
	const body = form?.querySelector<HTMLTableSectionElement>( "tbody[data-levels]" );
	const template = document.querySelector<HTMLTemplateElement>( "template[data-level-template]" );
	const nameInput = form?.querySelector<HTMLInputElement>( "[data-level-input='name']" );
	const shortInput = form?.querySelector<HTMLInputElement>( "[data-level-input='shortName']" );
	const descriptionInput = form?.querySelector<HTMLTextAreaElement>( "#level-description" );
	const heading = form?.querySelector<HTMLElement>( "[data-level-heading]" );
	const nameError = form?.querySelector<HTMLElement>( "[data-level-name-error]" );
	if ( !form || !body || !template || !nameInput || !shortInput || !descriptionInput || !heading || !nameError ) return;

	const views = new Map( [ ...document.querySelectorAll<HTMLElement>( "[data-view]" ) ].map( view => [ view.dataset.view ?? "", view ] ) );
	const scrolls = new Map<string, number>();
	let editing: HTMLTableRowElement | null = null;

	const show = ( view: string, scroll: number ) => {
		views.forEach( ( element, name ) => { element.hidden = name !== view; } );
		const tab = view === "level" ? "details" : view;
		document.querySelectorAll<HTMLButtonElement>( "[data-view-go]" ).forEach( button => {
			const on = button.dataset.viewGo === tab;
			button.classList.toggle( "active", on );
			button.setAttribute( "aria-pressed", String( on ) );
		} );
		history.replaceState( history.state, "", view === "schedules" ? "#schedules" : location.pathname + location.search );
		scrollTo( 0, scroll );
	};

	document.addEventListener( "click", e => {
		const go = closest<HTMLButtonElement>( e.target, "[data-view-go]" );
		if ( !go || go.classList.contains( "active" ) ) return;

		const from = [ ...views ].find( ( [ , element ] ) => !element.hidden )?.[ 0 ];
		if ( from === "level" ) {
			editing = null;
		}
		if ( from ) {
			scrolls.set( from === "level" ? "details" : from, scrollY );
		}
		show( go.dataset.viewGo ?? "details", scrolls.get( go.dataset.viewGo ?? "" ) ?? 0 );
	} );

	if ( location.hash === "#schedules" && views.has( "schedules" ) ) {
		show( "schedules", 0 );
	}

	// Levels: each row keeps its values in hidden inputs named Input.Levels[i], renumbered whenever the rows change.
	const rows = () => [ ...body.querySelectorAll<HTMLTableRowElement>( "tr[data-level]" ) ];
	const field = ( row: HTMLTableRowElement, name: string ) => row.querySelector<HTMLInputElement>( `[data-level-field='${name}']` )!;
	const valuesOf = ( row: HTMLTableRowElement ): LevelValues => ( { name: field( row, "name" ).value, shortName: field( row, "shortName" ).value, description: field( row, "description" ).value } );
	const plain = ( text: string ) => text.replace( /\*\*|__|^- /gm, "" ).replace( /\[([^\]]+)\]\([^)]+\)/g, "$1" );
	const changed = () => form.dispatchEvent( new Event( "change" ) );

	const renumber = () => rows().forEach( ( row, index ) => {
		row.dataset.id = String( index );
		row.querySelectorAll<HTMLInputElement>( "[data-level-field]" ).forEach( input => {
			input.name = input.name.replace( /^Input\.Levels\[\d+\]/, `Input.Levels[${index}]` );
		} );
	} );

	// Saving with a deleted level that has weekly hours asks first, since its times go with it.
	const updateConfirm = () => {
		const lost = rows().filter( row => row.dataset.state === "deleted" && row.dataset.times );
		if ( lost.length === 0 ) {
			delete form.dataset.confirm;
			return;
		}
		form.dataset.confirm = lost.map( row => `${row.dataset.name} has class times in ${row.dataset.times}. They're removed with it.` ).join( " " );
		form.dataset.confirmTitle = lost.length === 1 ? "Delete a Level With Class Times?" : "Delete Levels With Class Times?";
		form.dataset.confirmButton = "Save";
		form.dataset.confirmTone = "danger";
	};

	const write = ( row: HTMLTableRowElement, values: LevelValues ) => {
		field( row, "name" ).value = values.name;
		field( row, "shortName" ).value = values.shortName;
		field( row, "description" ).value = values.description;
		row.dataset.name = values.name;
		row.querySelector( "[data-level-name]" )!.textContent = values.name;
		row.querySelector( "[data-level-short]" )!.textContent = values.shortName;
		const description = row.querySelector<HTMLElement>( "[data-level-description]" )!;
		description.textContent = plain( values.description );
		description.title = plain( values.description );
	};

	const setState = ( row: HTMLTableRowElement, state: string ) => {
		row.dataset.state = state;
		field( row, "state" ).value = state;
		row.classList.toggle( "admin-row-deleted", state === "deleted" );
		row.querySelector<HTMLElement>( "[data-level-staged]" )!.hidden = state === "";
		const chip = row.querySelector<HTMLElement>( "[data-level-chip]" )!;
		chip.textContent = { new: "New", edited: "Edited", deleted: "Deleted" }[ state ] ?? "";
		chip.className = `badge rounded-pill admin-chip ${{ new: "admin-chip-success", deleted: "admin-chip-danger" }[ state ] ?? "admin-chip-warning"}`;
		row.querySelectorAll<HTMLElement>( "[data-level-delete-part]" ).forEach( part => { part.hidden = state === "deleted"; } );
	};

	const open = ( row: HTMLTableRowElement | null ) => {
		editing = row;
		const values = row ? valuesOf( row ) : { name: "", shortName: "", description: "" };
		heading.textContent = row ? "Edit Level" : "Add Level";
		nameInput.value = values.name;
		shortInput.value = values.shortName;
		descriptionInput.value = values.description;
		descriptionInput.dispatchEvent( new Event( "input" ) );
		nameError.hidden = true;
		nameInput.classList.remove( "is-invalid" );
		scrolls.set( "details", scrollY );
		show( "level", 0 );
		nameInput.focus( { preventScroll: true } );
	};

	const back = () => {
		editing = null;
		show( "details", scrolls.get( "details" ) ?? 0 );
	};

	const done = () => {
		const values = { name: nameInput.value.trim(), shortName: shortInput.value.trim(), description: descriptionInput.value.trim() };
		if ( values.name.length === 0 ) {
			nameError.hidden = false;
			nameInput.classList.add( "is-invalid" );
			nameInput.focus();
			return;
		}

		let row = editing;
		if ( !row ) {
			row = template.content.firstElementChild!.cloneNode( true ) as HTMLTableRowElement;
			body.append( row );
			row.querySelectorAll<HTMLElement>( "[data-row-menu]" ).forEach( button => bootstrap.Dropdown.getOrCreateInstance( button, {
				popperConfig: config => ( { ...config, strategy: "fixed" } )
			} ) );
			setState( row, "new" );
			renumber();
		}
		else if ( JSON.stringify( valuesOf( row ) ) === JSON.stringify( values ) ) {
			back();
			return;
		}
		else if ( row.dataset.state === "" ) {
			setState( row, "edited" );
		}

		write( row, values );
		changed();
		back();
	};

	form.addEventListener( "click", e => {
		if ( closest( e.target, "[data-level-add]" ) ) {
			open( null );
			return;
		}
		if ( closest( e.target, "[data-level-done]" ) ) {
			done();
			return;
		}
		if ( closest( e.target, "[data-level-cancel]" ) ) {
			back();
			return;
		}

		const row = closest<HTMLTableRowElement>( e.target, "tr[data-level]" );
		if ( !row ) return;

		// row-menu.ts leaves rows inside a form alone, so a click elsewhere on the row opens it here.
		if ( closest( e.target, "[data-level-edit]" ) || !closest( e.target, "a, button, input, .dropdown-menu" ) && row.dataset.state !== "deleted" ) {
			e.preventDefault();
			open( row );
		}
		else if ( closest( e.target, "[data-level-delete]" ) ) {
			if ( row.dataset.state === "new" ) {
				row.remove();
				renumber();
			}
			else {
				setState( row, "deleted" );
			}
			updateConfirm();
			changed();
		}
		else if ( closest( e.target, "[data-level-undo]" ) ) {
			if ( row.dataset.state === "new" ) {
				row.remove();
				renumber();
			}
			else {
				const original = JSON.parse( row.dataset.original ?? "{}" ) as Partial<LevelValues>;
				write( row, { name: original.name ?? "", shortName: original.shortName ?? "", description: original.description ?? "" } );
				setState( row, "" );
			}
			updateConfirm();
			changed();
		}
	} );

	body.addEventListener( "admin:sorted", () => {
		renumber();
		changed();
	} );

	updateConfirm();

	// Shown As: the key facts' Cost line, as the server builds it (ProgramCost.Line).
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
