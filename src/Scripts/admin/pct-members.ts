import { closest } from "./dom.js";

// A PCT group's Members ([data-pct-members], Admin/PctGroups/Group): picking in Add a Member moves that member from the picker
// into the table, Remove moves them back, and Save posts each row's member id in order.
export function startPctMembers(): void {
	const field = document.querySelector<HTMLElement>( "[data-pct-members]" );
	if ( !field ) return;

	const rows = field.querySelector<HTMLElement>( "[data-pct-members-rows]" )!;
	const table = field.querySelector<HTMLElement>( "[data-pct-members-table]" )!;
	const empty = field.querySelector<HTMLElement>( "[data-pct-members-empty]" )!;
	const template = field.querySelector<HTMLTemplateElement>( "[data-pct-member-row]" )!;
	const add = field.querySelector<HTMLSelectElement>( "[data-pct-add]" )!;
	const form = field.closest( "form" );

	const changed = () => {
		table.hidden = rows.children.length === 0;
		empty.hidden = rows.children.length > 0;
		add.dispatchEvent( new Event( "picker:refresh" ) );
		form?.dispatchEvent( new Event( "change" ) );
	};

	add.addEventListener( "change", () => {
		const option = add.selectedOptions[ 0 ];
		if ( !option || option.value === "" ) return;

		const row = ( template.content.firstElementChild as HTMLTableRowElement ).cloneNode( true ) as HTMLTableRowElement;
		row.dataset.id = option.value;
		row.querySelector<HTMLInputElement>( "input" )!.value = option.value;
		row.querySelector<HTMLElement>( "[data-pct-member-name]" )!.textContent = option.text;
		const email = row.querySelector<HTMLElement>( "[data-pct-member-email]" )!;
		email.textContent = option.dataset.note ?? "";
		email.hidden = !option.dataset.note;
		row.querySelector( "[data-pct-remove]" )?.setAttribute( "aria-label", `Remove ${ option.text }` );
		rows.append( row );

		option.remove();
		add.value = "";
		changed();
	} );

	field.addEventListener( "click", e => {
		const row = closest( e.target, "[data-pct-remove]" )?.closest<HTMLTableRowElement>( "tr" );
		if ( !row ) return;

		if ( row.hasAttribute( "data-pct-no-membership" ) ) {
			const warning = field.querySelector<HTMLElement>( "[data-pct-warning]" );
			warning?.querySelector( `[data-pct-warning-for="${ row.dataset.id }"]` )?.remove();
			const left = warning?.querySelectorAll( "li" ).length ?? 0;
			if ( warning && left === 0 ) warning.remove();
			warning?.querySelector<HTMLElement>( "[data-pct-warning-one]" )?.toggleAttribute( "hidden", left !== 1 );
			warning?.querySelector<HTMLElement>( "[data-pct-warning-many]" )?.toggleAttribute( "hidden", left === 1 );
			row.remove();
			changed();
			return;
		}

		const name = row.querySelector<HTMLElement>( ".admin-picker-label > span:first-child" )?.textContent ?? "";
		const option = new Option( name, row.dataset.id ?? "" );
		const email = row.querySelector<HTMLElement>( ".admin-picker-note" )?.textContent ?? "";
		if ( email ) option.dataset.note = email;

		// The picker lists members by last name, then first, as the server does.
		const key = ( text: string ) => { const at = text.lastIndexOf( " " ); return `${ text.slice( at + 1 ) } ${ text.slice( 0, at ) }`.toLowerCase(); };
		const before = [ ...add.options ].find( o => o.value !== "" && key( o.text ) > key( name ) );
		add.add( option, before ?? null );

		row.remove();
		changed();
	} );
}
