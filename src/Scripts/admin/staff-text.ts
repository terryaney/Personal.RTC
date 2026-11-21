import { closest, postJson } from "./dom.js";
import { closePanelOnPhone } from "./side-panel.js";

interface PreviewResult {
	html: string;
	problems: { message: string; blocks: boolean }[];
}

// A form with data-staff-text (the Preview handler's URL) re-renders its preview on the server as staff type, so it matches the public page.
export function startStaffText(): void {
	const form = document.querySelector<HTMLFormElement>( "form[data-staff-text]" );
	const url = form?.dataset.staffText;
	const input = form?.querySelector<HTMLTextAreaElement>( "[data-staff-text-input]" );
	const preview = form?.querySelector<HTMLElement>( "[data-staff-text-preview]" );
	const problems = form?.querySelector<HTMLElement>( "[data-staff-text-problems]" );
	if ( !form || !url || !input || !preview || !problems ) return;

	let timer = 0;
	let sent = 0;

	const refresh = async () => {
		const request = ++sent;
		const result: PreviewResult | null = await postJson( url, { text: input.value }, form )
			.then( response => response.ok ? response.json() : null, () => null );

		// A slower earlier reply mustn't replace a newer one.
		if ( !result || request !== sent ) return;

		preview.innerHTML = result.html;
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
