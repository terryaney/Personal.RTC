import { filesOf } from "./file-drop.js";

// The AI Brochure Import dialog (data-brochure-import): its step 3 names the files downloaded in steps 1 and 2,
// and Process Results turns on once step 4 has a file or pasted JSON.
export function startBrochureImports(): void {
	document.querySelectorAll<HTMLElement>( "[data-brochure-import]" ).forEach( modal => {
		const q = <T extends HTMLElement = HTMLElement>( selector: string ) => modal.querySelector<T>( selector );
		const rulesName = modal.dataset.rulesName ?? "";
		let rulesDone = false;
		let brochureName: string | null = null;

		const brochure = q<HTMLSelectElement>( "[data-import-brochure]" );
		const download = q<HTMLAnchorElement>( "[data-import-download]" );
		const drop = q( "[data-filedrop]" );
		const paste = q<HTMLTextAreaElement>( "[data-import-paste]" );
		const process = q<HTMLButtonElement>( "[data-import-process]" );

		const render = () => renderAi( modal, rulesDone ? rulesName : null, brochureName );

		q( "[data-import-rules]" )?.addEventListener( "click", () => {
			rulesDone = true;
			markDone( modal, "rules" );
			render();
		} );

		const pointDownload = () => {
			const option = brochure?.selectedOptions[ 0 ];
			if ( !download || !option ) return;

			download.href = option.value;
			download.download = option.dataset.fileName ?? "";
		};
		brochure?.addEventListener( "change", pointDownload );
		pointDownload();

		download?.addEventListener( "click", () => {
			brochureName = brochure?.selectedOptions[ 0 ]?.dataset.fileName ?? null;
			markDone( modal, "brochure" );
			render();
		} );

		q( "[data-import-copy]" )?.addEventListener( "click", e => copy( e.currentTarget as HTMLButtonElement, q( "[data-import-prompt]" )?.textContent ?? "" ) );

		q( "[data-import-paste-toggle]" )?.addEventListener( "click", e => {
			e.preventDefault();
			if ( !paste ) return;

			paste.hidden = !paste.hidden;
			if ( !paste.hidden ) paste.focus();
		} );

		const updateProcess = () => {
			const hasFile = !!drop && filesOf( drop ).length > 0;
			markDone( modal, "upload", hasFile || !!paste?.value.trim() );
			if ( process ) process.disabled = !hasFile && !paste?.value.trim();
		};
		drop?.addEventListener( "filedrop:change", updateProcess );
		paste?.addEventListener( "input", updateProcess );

		render();
	} );
}

function renderAi( modal: HTMLElement, rules: string | null, brochure: string | null ): void {
	const prompt = modal.querySelector( "[data-import-prompt]" );
	if ( prompt ) {
		prompt.textContent = `Read the attached ${rules ?? "rules file"} and follow it to process the attached ${brochure ? `${brochure} brochure` : "brochure"}.`;
	}

	const text = modal.querySelector( "[data-import-ai-text]" );
	if ( !text ) return;

	const named = ( name: string | null, fallback: string ) => {
		if ( !name ) return fallback;

		const code = document.createElement( "code" );
		code.textContent = name;
		return code;
	};
	text.replaceChildren( "Start a new AI chat, attach ", named( rules, "the rules file from step 1" ), " and ", named( brochure, "the current brochure" ), ", and paste in the prompt below." );
}

function markDone( modal: HTMLElement, step: string, done = true ): void {
	const item = modal.querySelector<HTMLElement>( `[data-import-step="${step}"]` );
	const dot = item?.querySelector( ".admin-step-dot" );
	if ( !item || !dot ) return;

	item.classList.toggle( "is-done", done );
	const number = String( [ ...item.parentElement?.children ?? [] ].indexOf( item ) + 1 );
	if ( done ) {
		dot.innerHTML = `<svg aria-hidden="true"><use href="#admin-i-check" /></svg><span class="visually-hidden">Done: </span>`;
	}
	else {
		dot.textContent = number;
	}
}

async function copy( button: HTMLButtonElement, text: string ): Promise<void> {
	const copied = await navigator.clipboard?.writeText( text ).then( () => true, () => false ) ?? false;
	const icon = button.querySelector( "use" );

	if ( !copied ) {
		const range = document.createRange();
		range.selectNodeContents( button.parentElement?.querySelector( "[data-import-prompt]" ) ?? button );
		window.getSelection()?.removeAllRanges();
		window.getSelection()?.addRange( range );
		button.title = "Couldn't copy it. The prompt is selected: press Ctrl+C.";
		return;
	}

	button.classList.add( "is-copied" );
	icon?.setAttribute( "href", "#admin-i-check" );
	setTimeout( () => {
		button.classList.remove( "is-copied" );
		icon?.setAttribute( "href", "#admin-i-copy" );
	}, 1500 );
}
