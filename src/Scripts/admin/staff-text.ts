import { closest, postJson } from "./dom.js";
import { closePanelOnPhone } from "./side-panel.js";

interface PreviewResult {
	problems: { message: string; blocks: boolean }[];
}

// Data Values' Insert and Formatting's Insert and Apply act on the text box used last.
let lastInput: HTMLTextAreaElement | null = null;
const targetListeners: ( () => void )[] = [];

const targetChanged = () => targetListeners.forEach( run => run() );

/** Runs now and whenever the text box Insert and Apply act on, or its selection, changes. */
export function onTargetChange( run: () => void ): void {
	targetListeners.push( run );
	run();
}

/** True when the text box Apply acts on has words selected. */
export const hasSelection = (): boolean => !!lastInput && lastInput.selectionStart !== lastInput.selectionEnd;

const watched = new WeakSet<HTMLTextAreaElement>();

const watch = ( input: HTMLTextAreaElement ) => {
	if ( watched.has( input ) ) return;
	watched.add( input );

	if ( !lastInput && input.checkVisibility() ) lastInput = input;
	input.addEventListener( "focus", () => {
		lastInput = input;
		targetChanged();
	} );
	for ( const type of [ "select", "keyup", "mouseup", "input" ] ) {
		input.addEventListener( type, () => {
			if ( input === lastInput ) targetChanged();
		} );
	}
};

// An .admin-text-editor added after the page loaded (a schedule added on the page).
export function addStaffTextEditor( box: Element ): void {
	const input = box.querySelector<HTMLTextAreaElement>( "[data-staff-text-input]" );
	if ( !input ) return;

	watch( input );
	const form = box.closest<HTMLFormElement>( "form[data-staff-text]" );
	const problems = box.querySelector<HTMLElement>( "[data-staff-text-problems]" );
	if ( form?.dataset.staffText && problems ) {
		startProblems( form.dataset.staffText, form, input, problems );
	}
}

// Every text box ([data-staff-text-input]) can take Insert and Apply; in a form with data-staff-text (the Preview handler's URL),
// the server checks its text as staff type and lists unknown values and the like under it.
export function startStaffText(): void {
	const boxes = [ ...document.querySelectorAll<HTMLElement>( ".admin-text-editor" ) ];
	if ( boxes.length === 0 ) return;

	boxes.forEach( addStaffTextEditor );
	targetChanged();
	document.addEventListener( "selectionchange", () => {
		if ( lastInput && document.activeElement === lastInput ) targetChanged();
	} );

	// Capture runs this before the side panel opens, so a pane opened from a text box's heading row acts on that box.
	document.addEventListener( "click", e => {
		const button = closest( e.target, "[data-panel-open]" );
		const input = button?.closest( ".admin-text-editor" )?.querySelector<HTMLTextAreaElement>( "[data-staff-text-input]" );
		if ( input ) {
			lastInput = input;
			targetChanged();
		}
	}, true );

	// The Data Values pane sits in the side panel, outside the form.
	document.addEventListener( "click", e => {
		const button = closest( e.target, "[data-insert]" );
		if ( button ) void insertText( `[${button.dataset.insert}](value)` );
	} );
}

/** Puts text at the cursor of the text box used last, in place of any selection; a block gets lines of its own and stays selected, so staff can type over it. */
export async function insertText( text: string, block = false ): Promise<void> {
	const input = lastInput;
	if ( !input ) return;

	const start = input.selectionStart;
	const end = input.selectionEnd;

	if ( block ) {
		const before = input.value.slice( 0, start );
		const after = input.value.slice( end );
		const lead = before === "" || before.endsWith( "\n\n" ) ? "" : before.endsWith( "\n" ) ? "\n" : "\n\n";
		const tail = after === "" || after.startsWith( "\n\n" ) ? "" : after.startsWith( "\n" ) ? "\n" : "\n\n";
		input.setRangeText( lead + text + tail, start, end, "end" );
		input.setSelectionRange( start + lead.length, start + lead.length + text.length );
	}
	else {
		input.setRangeText( text, start, end, "end" );
	}

	await changedText( input );
}

/** Formats the words selected in the text box used last: <paramref name="wrap"/> gets them and returns the text that replaces them, which stays selected. */
export async function wrapSelection( wrap: ( text: string ) => string ): Promise<void> {
	const input = lastInput;
	if ( !input || input.selectionStart === input.selectionEnd ) return;

	const text = input.value.slice( input.selectionStart, input.selectionEnd );
	input.setRangeText( wrap( text ), input.selectionStart, input.selectionEnd, "select" );

	await changedText( input );
}

async function changedText( input: HTMLTextAreaElement ): Promise<void> {
	input.dispatchEvent( new Event( "input", { bubbles: true } ) );

	await closePanelOnPhone();
	input.focus();
	input.classList.remove( "admin-inserted" );
	void input.offsetWidth;
	input.classList.add( "admin-inserted" );
	targetChanged();
}

function startProblems( url: string, form: HTMLFormElement, input: HTMLTextAreaElement, problems: HTMLElement ): void {
	let timer = 0;
	let sent = 0;

	// data-staff-text-before (a schedule's Take Note List) checks the text after the program's own notes.
	const before = input.dataset.staffTextBefore;
	const refresh = async () => {
		const request = ++sent;
		const text = before ? [ before, input.value ].filter( t => t.trim() ).join( "\n" ) : input.value;
		const result: PreviewResult | null = await postJson( url, { text }, form )
			.then( response => response.ok ? response.json() : null, () => null );

		// A slower earlier reply mustn't replace a newer one.
		if ( !result || request !== sent ) return;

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
