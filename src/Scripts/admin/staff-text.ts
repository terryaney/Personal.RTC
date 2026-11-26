import { closest, postJson } from "./dom.js";
import { closePanelOnPhone } from "./side-panel.js";

interface PreviewResult {
	html: string;
	problems: { message: string; blocks: boolean }[];
}

interface Editor {
	input: HTMLTextAreaElement;
	preview: HTMLElement;
	problems: HTMLElement;
}

// Insert goes to the text box used last; with several boxes on the page, the Data Values pane's title names it.
let lastInput: HTMLTextAreaElement | null = null;
const inputs = new Set<HTMLTextAreaElement>();

const editorIn = ( box: Element ) => ( {
	input: box.querySelector<HTMLTextAreaElement>( "[data-staff-text-input]" ),
	preview: box.querySelector<HTMLElement>( "[data-staff-text-preview]" ),
	problems: box.querySelector<HTMLElement>( "[data-staff-text-problems]" )
} );

const valuesPane = () => document.querySelector<HTMLElement>( "[data-panel-pane=values]" );

const setTarget = ( input: HTMLTextAreaElement ) => {
	lastInput = input;

	const pane = valuesPane();
	if ( !pane ) return;

	pane.dataset.panelPlainTitle ??= pane.dataset.panelTitle ?? "";
	const label = input.labels?.[ 0 ]?.textContent?.trim();
	const title = inputs.size > 1 && label ? `${label} ${pane.dataset.panelPlainTitle}` : pane.dataset.panelPlainTitle;
	pane.dataset.panelTitle = title;

	// The panel writes its title when it opens, so an open pane needs its text swapped here.
	const shown = document.querySelector( "#admin-panel-title" );
	if ( !pane.hidden && shown?.lastChild?.nodeType === Node.TEXT_NODE ) shown.lastChild.textContent = title;
};

const watch = ( url: string, form: HTMLFormElement, editor: Editor ) => {
	startPreview( url, form, editor );
	inputs.add( editor.input );
	if ( !lastInput && editor.input.checkVisibility() ) setTarget( editor.input );
	else if ( lastInput ) setTarget( lastInput );
	editor.input.addEventListener( "focus", () => setTarget( editor.input ) );
};

// An .admin-text-editor added to a data-staff-text form after the page loaded (a schedule added on the page).
export function addStaffTextEditor( box: Element ): void {
	const form = box.closest<HTMLFormElement>( "form[data-staff-text]" );
	const editor = editorIn( box );
	if ( form?.dataset.staffText && editor.input && editor.preview && editor.problems ) {
		watch( form.dataset.staffText, form, editor as Editor );
	}
}

// A form with data-staff-text (the Preview handler's URL) re-renders each .admin-text-editor's preview on the server as staff type, so it matches the public page.
export function startStaffText(): void {
	const editors = [ ...document.querySelectorAll<HTMLFormElement>( "form[data-staff-text]" ) ].flatMap( form => {
		const url = form.dataset.staffText;
		if ( !url ) return [];

		const found = [ ...form.querySelectorAll<HTMLElement>( ".admin-text-editor" ) ]
			.map( box => ( {
				input: box.querySelector<HTMLTextAreaElement>( "[data-staff-text-input]" ),
				preview: box.querySelector<HTMLElement>( "[data-staff-text-preview]" ),
				problems: box.querySelector<HTMLElement>( "[data-staff-text-problems]" )
			} ) )
			.filter( ( editor ): editor is Editor => !!editor.input && !!editor.preview && !!editor.problems );
		found.forEach( editor => watch( url, form, editor ) );
		return found;
	} );
	if ( editors.length === 0 ) return;

	// Capture runs this before the side panel opens and reads the pane's title.
	document.addEventListener( "click", e => {
		const button = closest( e.target, "[data-panel-open=values]" );
		const input = button?.closest( ".admin-text-editor" )?.querySelector<HTMLTextAreaElement>( "[data-staff-text-input]" );
		if ( input && inputs.has( input ) ) setTarget( input );
	}, true );

	// The Data Values pane sits in the side panel, outside the form.
	document.addEventListener( "click", async e => {
		const button = closest( e.target, "[data-insert]" );
		const input = lastInput;
		if ( !button || !input ) return;

		input.setRangeText( `[${button.dataset.insert}](value)`, input.selectionStart, input.selectionEnd, "end" );
		input.dispatchEvent( new Event( "input", { bubbles: true } ) );

		await closePanelOnPhone();
		input.focus();
		input.classList.remove( "admin-inserted" );
		void input.offsetWidth;
		input.classList.add( "admin-inserted" );
	} );

	const filter = document.querySelector<HTMLInputElement>( "[data-values-filter]" );
	filter?.addEventListener( "input", () => {
		const words = filter.value.toLowerCase().split( /\s+/ ).filter( Boolean );
		let shown = 0;
		document.querySelectorAll<HTMLElement>( "[data-values-group]" ).forEach( group => {
			let groupShown = 0;
			group.querySelectorAll<HTMLElement>( "[data-values-row]" ).forEach( row => {
				const text = `${group.querySelector( "h3" )?.textContent} ${row.textContent}`.toLowerCase();
				const match = words.every( word => text.includes( word ) );
				row.hidden = !match;
				groupShown += match ? 1 : 0;
			} );
			group.hidden = groupShown === 0;
			shown += groupShown;
		} );
		const none = document.querySelector<HTMLElement>( "[data-values-none]" );
		if ( none ) {
			none.hidden = shown > 0;
		}
	} );
	filter?.addEventListener( "keydown", e => {
		if ( e.key === "Enter" ) {
			e.preventDefault();
		}
	} );
}

function startPreview( url: string, form: HTMLFormElement, { input, preview, problems }: Editor ): void {
	let timer = 0;
	let sent = 0;
	const syncHeights = startHeightSync( input, preview );

	// data-staff-text-before (a schedule's Take Note List) previews the text after the program's own notes.
	const before = input.dataset.staffTextBefore;
	const refresh = async () => {
		const request = ++sent;
		const text = before ? [ before, input.value ].filter( t => t.trim() ).join( "\n" ) : input.value;
		const result: PreviewResult | null = await postJson( url, { text }, form )
			.then( response => response.ok ? response.json() : null, () => null );

		// A slower earlier reply mustn't replace a newer one.
		if ( !result || request !== sent ) return;

		preview.innerHTML = result.html;
		syncHeights( true );
		problems.replaceChildren( ...result.problems.map( problem => {
			const item = document.createElement( "li" );
			item.className = problem.blocks ? "admin-text-problem" : "admin-text-reminder";
			item.textContent = problem.message;
			return item;
		} ) );
	};

	input.addEventListener( "input", () => {
		clearTimeout( timer );
		timer = setTimeout( refresh, 400 );
	} );
}

// Side by side (from lg), the preview is at least the textarea's height, and a new preview grows the textarea to fit it, so their bottoms line up.
// Only a new preview grows the textarea: a min-height on it would stop staff dragging it smaller.
function startHeightSync( input: HTMLTextAreaElement, preview: HTMLElement ): ( grow?: boolean ) => void {
	const wide = matchMedia( "(min-width: 992px)" );
	let frame = 0;
	let growing = false;

	const sync = ( grow = false ) => {
		growing ||= grow;
		cancelAnimationFrame( frame );
		frame = requestAnimationFrame( () => {
			// A hidden editor (another view of the page) keeps its heights, so showing it again doesn't shift the page.
			if ( input.offsetParent === null ) return;

			preview.style.minHeight = "";
			if ( !wide.matches ) {
				growing = false;
				return;
			}

			if ( growing && preview.offsetHeight > input.offsetHeight ) {
				input.style.height = `${preview.offsetHeight}px`;
			}
			growing = false;
			preview.style.minHeight = `${input.offsetHeight}px`;
		} );
	};

	new ResizeObserver( () => sync() ).observe( input );
	wide.addEventListener( "change", () => sync( true ) );
	input.addEventListener( "blur", () => sync() );
	sync( true );

	return sync;
}

export function startHistoryPreview(): void {
	document.addEventListener( "click", event => {
		const button = closest( event.target, "[data-history-preview]" );
		const card = button?.closest( ".card" );
		const source = card?.querySelector<HTMLElement>( "[data-history-source]" );
		const rendered = card?.querySelector<HTMLElement>( "[data-history-rendered]" );
		if ( !button || !source || !rendered ) return;

		const showPreview = button.getAttribute( "aria-pressed" ) !== "true";
		button.setAttribute( "aria-pressed", String( showPreview ) );
		button.classList.toggle( "active", showPreview );
		source.hidden = showPreview;
		rendered.hidden = !showPreview;
	} );
}
