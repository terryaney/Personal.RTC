import { closest } from "./dom.js";
import { changed, plain, startMenus, startRowEditor, stateChip } from "./program-rows.js";

interface LevelValues {
	name: string;
	dataValueKey: string;
	mediumName: string;
	shortName: string;
	description: string;
}

// The Levels step: each row keeps its level in hidden inputs named Input.Levels[i], renumbered whenever the rows change, until Save and Continue.
export function startLevels( form: HTMLFormElement ): void {
	const body = form.querySelector<HTMLTableSectionElement>( "tbody[data-rows]" );
	const template = document.querySelector<HTMLTemplateElement>( "template[data-row-template]" );
	const editor = form.querySelector<HTMLElement>( "[data-row-editor]" );
	const none = form.querySelector<HTMLElement>( "[data-rows-none]" );
	if ( !body || !template || !editor || !none ) return;

	const nameInput = editor.querySelector<HTMLInputElement>( "[data-edit-input='name']" )!;
	const keyInput = editor.querySelector<HTMLInputElement>( "[data-edit-input='dataValueKey']" )!;
	const keyError = editor.querySelector<HTMLElement>( "[data-edit-error='dataValueKey']" )!;
	const keyLocked = editor.querySelector<HTMLElement>( "[data-edit-key-locked]" )!;
	const mediumInput = editor.querySelector<HTMLInputElement>( "[data-edit-input='mediumName']" )!;
	const shortInput = editor.querySelector<HTMLInputElement>( "[data-edit-input='shortName']" )!;
	const descriptionInput = editor.querySelector<HTMLTextAreaElement>( "#level-description" )!;
	const nameError = editor.querySelector<HTMLElement>( "[data-edit-error='name']" )!;

	const rows = () => [ ...body.querySelectorAll<HTMLTableRowElement>( "tr[data-level]" ) ];
	const field = ( row: HTMLTableRowElement, name: string ) => row.querySelector<HTMLInputElement>( `[data-level-field='${name}']` )!;
	const valuesOf = ( row: HTMLTableRowElement ): LevelValues => ( {
		name: field( row, "name" ).value,
		dataValueKey: field( row, "dataValueKey" ).value,
		mediumName: field( row, "mediumName" ).value,
		shortName: field( row, "shortName" ).value,
		description: field( row, "description" ).value
	} );

	const renumber = () => {
		rows().forEach( ( row, index ) => {
			row.dataset.id = String( index );
			row.querySelectorAll<HTMLInputElement>( "[data-level-field]" ).forEach( input => {
				input.name = input.name.replace( /^Input\.Levels\[\d+\]/, `Input.Levels[${index}]` );
			} );
		} );
		none.hidden = rows().length > 0;
	};

	const write = ( row: HTMLTableRowElement, values: LevelValues ) => {
		field( row, "name" ).value = values.name;
		field( row, "dataValueKey" ).value = values.dataValueKey;
		field( row, "mediumName" ).value = values.mediumName;
		field( row, "shortName" ).value = values.shortName;
		field( row, "description" ).value = values.description;
		row.dataset.name = values.name;
		row.querySelector( "[data-level-name]" )!.textContent = values.name;
		row.querySelector( "[data-level-medium]" )!.textContent = values.mediumName;
		row.querySelector( "[data-level-short]" )!.textContent = values.shortName;
		const description = row.querySelector<HTMLElement>( "[data-level-description]" )!;
		description.textContent = plain( values.description );
		description.title = plain( values.description );
	};

	const setState = ( row: HTMLTableRowElement, state: string ) => {
		row.dataset.state = state;
		field( row, "state" ).value = state;
		row.classList.toggle( "admin-row-deleted", state === "deleted" );
		row.querySelector<HTMLElement>( "[data-row-staged]" )!.hidden = state === "";
		const chip = row.querySelector<HTMLElement>( "[data-row-chip]" )!;
		const [ text, tone ] = stateChip( state ) ?? [ "", "" ];
		chip.textContent = text;
		chip.className = `badge rounded-pill admin-chip ${tone}`;
		row.querySelectorAll<HTMLElement>( "[data-row-delete-part]" ).forEach( part => { part.hidden = state === "deleted"; } );
	};

	const edit = startRowEditor( form, editor, 5, row => {
		const values = row ? valuesOf( row ) : { name: "", dataValueKey: "", mediumName: "", shortName: "", description: "" };
		nameInput.value = values.name;
		keyInput.value = values.dataValueKey;
		keyInput.readOnly = Boolean( row?.dataset.keyWarning );
		keyLocked.hidden = !keyInput.readOnly;
		keyError.hidden = true;
		keyInput.classList.remove( "is-invalid" );
		mediumInput.value = values.mediumName;
		shortInput.value = values.shortName;
		descriptionInput.value = values.description;
		descriptionInput.dispatchEvent( new Event( "input" ) );
		nameError.hidden = true;
		nameInput.classList.remove( "is-invalid" );
	}, row => {
		const values: LevelValues = {
			name: nameInput.value.trim(), dataValueKey: keyInput.value.trim(), mediumName: mediumInput.value.trim(), shortName: shortInput.value.trim(), description: descriptionInput.value.trim()
		};
		const taken = rows().some( other => other !== row && other.dataset.state !== "deleted" && field( other, "name" ).value.trim().toLowerCase() === values.name.toLowerCase() );
		if ( values.name.length === 0 || taken ) {
			nameError.hidden = false;
			nameInput.classList.add( "is-invalid" );
			nameInput.focus();
			return false;
		}
		if ( values.dataValueKey && ( !new RegExp( keyInput.dataset.keyPattern ?? "" ).test( values.dataValueKey )
			|| rows().some( other => other !== row && other.dataset.state !== "deleted" && field( other, "dataValueKey" ).value === values.dataValueKey ) ) ) {
			keyError.hidden = false;
			keyInput.classList.add( "is-invalid" );
			keyInput.focus();
			return false;
		}

		if ( !row ) {
			row = template.content.firstElementChild!.cloneNode( true ) as HTMLTableRowElement;
			body.insertBefore( row, edit.place );
			startMenus( row );
			setState( row, "new" );
			renumber();
		}
		else if ( JSON.stringify( valuesOf( row ) ) === JSON.stringify( values ) ) {
			return true;
		}
		else if ( row.dataset.state === "" ) {
			setState( row, "edited" );
		}

		write( row, values );
		changed( form );
		return true;
	} );

	form.addEventListener( "click", e => {
		if ( closest( e.target, "[data-row-add]" ) ) {
			edit.open( null, body );
			return;
		}

		const row = closest<HTMLTableRowElement>( e.target, "tr[data-level]" );
		if ( !row ) return;

		if ( closest( e.target, "[data-row-edit]" ) || !closest( e.target, "a, button, input, .dropdown-menu" ) && row.dataset.state !== "deleted" ) {
			e.preventDefault();
			edit.open( row, body );
		}
		else if ( closest( e.target, "[data-row-delete]" ) ) {
			if ( row.dataset.state === "new" ) {
				row.remove();
				renumber();
			}
			else {
				setState( row, "deleted" );
			}
			updateConfirm( form );
			changed( form );
		}
		else if ( closest( e.target, "[data-row-undo]" ) ) {
			if ( row.dataset.state === "new" ) {
				row.remove();
				renumber();
			}
			else {
				const original = JSON.parse( row.dataset.original ?? "{}" ) as Partial<LevelValues>;
				write( row, { name: original.name ?? "", dataValueKey: original.dataValueKey ?? "", mediumName: original.mediumName ?? "", shortName: original.shortName ?? "", description: original.description ?? "" } );
				setState( row, "" );
			}
			updateConfirm( form );
			changed( form );
		}
	} );

	body.addEventListener( "admin:sorted", () => {
		renumber();
		changed( form );
	} );

	updateConfirm( form );
}

// A deleted level's class times go with it, so saving asks first.
function updateConfirm( form: HTMLFormElement ): void {
	const lost = [ ...form.querySelectorAll<HTMLTableRowElement>( "tr[data-level][data-state='deleted']" ) ].filter( row => row.dataset.times || row.dataset.keyWarning );

	if ( lost.length > 0 ) {
		form.dataset.confirm = lost.map( row => ( row.dataset.times
			? `${row.dataset.name} has class times in ${row.dataset.times}. They're removed with it.`
			: `${row.dataset.name} will be deleted.` ) + ( row.dataset.keyWarning ?? "" ) ).join( " " );
		form.dataset.confirmTitle = lost.length === 1 ? "Delete This Level?" : "Delete These Levels?";
		form.dataset.confirmButton = "Save";
		form.dataset.confirmTone = "danger";
	}
	else {
		delete form.dataset.confirm;
	}
}
