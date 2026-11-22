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

// A form with data-staff-text (the Preview handler's URL) re-renders each .admin-text-editor's preview on the server as staff type, so it matches the public page.
export function startStaffText(): void {
	const form = document.querySelector<HTMLFormElement>( "form[data-staff-text]" );
	const url = form?.dataset.staffText;
	if ( !form || !url ) return;

	const editors = [ ...form.querySelectorAll<HTMLElement>( ".admin-text-editor" ) ]
		.map( box => ( {
			input: box.querySelector<HTMLTextAreaElement>( "[data-staff-text-input]" ),
			preview: box.querySelector<HTMLElement>( "[data-staff-text-preview]" ),
			problems: box.querySelector<HTMLElement>( "[data-staff-text-problems]" )
		} ) )
		.filter( ( editor ): editor is Editor => !!editor.input && !!editor.preview && !!editor.problems );
	if ( editors.length === 0 ) return;

	editors.forEach( editor => startPreview( url, form, editor ) );

	// Insert goes to the text box used last.
	let input = editors[ 0 ].input;
	editors.forEach( editor => editor.input.addEventListener( "focus", () => { input = editor.input; } ) );

	// The Data Values pane sits in the side panel, outside the form.
	document.addEventListener( "click", async e => {
		const button = closest( e.target, "[data-insert]" );
		if ( !button ) return;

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

	const refresh = async () => {
		const request = ++sent;
		const result: PreviewResult | null = await postJson( url, { text: input.value }, form )
			.then( response => response.ok ? response.json() : null, () => null );

		// A slower earlier reply mustn't replace a newer one.
		if ( !result || request !== sent ) return;

		preview.innerHTML = result.html;
		syncHeights();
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

// Side by side (from lg), the textarea and the preview take the taller one's height, so their bottoms line up.
function startHeightSync( input: HTMLTextAreaElement, preview: HTMLElement ): () => void {
	const wide = matchMedia( "(min-width: 992px)" );
	let frame = 0;

	const sync = () => {
		cancelAnimationFrame( frame );
		frame = requestAnimationFrame( () => {
			// A hidden editor (another view of the page) keeps its heights, so showing it again doesn't shift the page.
			if ( input.offsetParent === null ) return;

			// Cleared first, so a preview that got shorter can shrink back.
			input.style.minHeight = "";
			preview.style.minHeight = "";
			if ( !wide.matches ) return;

			const height = `${Math.max( input.offsetHeight, preview.offsetHeight )}px`;
			input.style.minHeight = height;
			preview.style.minHeight = height;
		} );
	};

	const observer = new ResizeObserver( sync );
	observer.observe( input );
	observer.observe( preview );
	wide.addEventListener( "change", sync );
	input.addEventListener( "blur", sync );
	sync();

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
