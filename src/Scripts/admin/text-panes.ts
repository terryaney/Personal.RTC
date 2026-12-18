import { closest } from "./dom.js";
import { hasSelection, insertText, onTargetChange, wrapSelection } from "./staff-text.js";

// "*" shows every row; otherwise a row shows when its text holds every word typed. A table with no row shown hides.
const search = ( box: HTMLInputElement, pane: HTMLElement, showAllWhenEmpty: boolean ) => {
	const query = box.value.trim().toLowerCase();
	const words = query === "*" ? [] : query.split( /\s+/ ).filter( Boolean );
	const all = query === "*" || ( query === "" && showAllWhenEmpty );
	let shown = 0;

	pane.querySelectorAll<HTMLElement>( "[data-pane-group]:not([data-pane-example])" ).forEach( group => {
		let groupShown = 0;
		group.querySelectorAll<HTMLElement>( "[data-pane-row]" ).forEach( row => {
			const text = `${row.dataset.paneTags ?? ""} ${row.textContent ?? ""}`.toLowerCase();
			const match = all || ( words.length > 0 && words.every( word => text.includes( word ) ) );
			row.hidden = !match;
			groupShown += match ? 1 : 0;
		} );
		group.hidden = groupShown === 0;
		shown += groupShown;
	} );

	const none = pane.querySelector<HTMLElement>( "[data-pane-none]" );
	if ( none ) none.hidden = shown > 0 || query === "";
};

// The Formatting and Data Values panes ([data-pane-search]): their search box, Formatting's Insert and Apply, and Data Values' Insert (staff-text.ts).
export function startTextPanes(): void {
	document.querySelectorAll<HTMLInputElement>( "[data-pane-search]" ).forEach( box => {
		const pane = box.closest<HTMLElement>( "[data-panel-pane]" );
		if ( !pane ) return;

		const showAllWhenEmpty = box.dataset.paneSearch === "all";
		box.addEventListener( "input", () => search( box, pane, showAllWhenEmpty ) );
		box.addEventListener( "keydown", e => {
			if ( e.key === "Enter" ) e.preventDefault();
		} );
		search( box, pane, showAllWhenEmpty );
	} );

	const applies = [ ...document.querySelectorAll<HTMLButtonElement>( "[data-format-apply]" ) ];
	onTargetChange( () => {
		const selected = hasSelection();
		applies.forEach( button => {
			button.disabled = !selected;
			button.title = selected ? `Apply ${button.dataset.formatName} to the selected words` : "Select words in the text box first";
		} );
	} );

	document.addEventListener( "click", e => {
		const insert = closest( e.target, "[data-format-insert]" );
		if ( insert ) {
			void insertText( insert.dataset.formatInsert ?? "", insert.dataset.formatBlock === "true" );
			return;
		}

		const apply = closest<HTMLButtonElement>( e.target, "[data-format-apply]" );
		if ( apply && !apply.disabled ) {
			const template = apply.dataset.formatApply ?? "{text}";
			void wrapSelection( text => template.replace( "{text}", text ) );
		}
	} );
}
