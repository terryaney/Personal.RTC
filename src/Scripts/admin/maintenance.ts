import { postJson } from "./dom.js";

interface TableChanges {
	label: string;
	text: string;
}

interface CheckResult {
	done: number;
	total: number;
}

// A checklist pane (data-checklist holds its Check handler's URL) saves each tick as it's made.
export function startChecklists(): void {
	// A modal inside the open offcanvas is positioned and stacked inside it, so the leave dialogs move to the body.
	document.querySelectorAll( "[data-checklist-leave]" ).forEach( modal => document.body.append( modal ) );

	document.querySelectorAll<HTMLElement>( "[data-checklist]" ).forEach( pane => {
		pane.addEventListener( "change", async e => {
			const box = e.target;
			if ( !( box instanceof HTMLInputElement ) || !box.dataset.checklistItem ) return;

			if ( !await check( pane, box.dataset.checklistItem, box.checked ) ) {
				box.checked = !box.checked;
			}
		} );
	} );

	startAskModal();
	startDraftChanges();
}

// Each time a leave dialog opens, it lists what its site's draft changes.
function startDraftChanges(): void {
	document.querySelectorAll<HTMLElement>( "[data-draft-changes]" ).forEach( box => {
		const list = box.querySelector<HTMLElement>( "[data-draft-changes-list]" );
		if ( !list ) return;

		box.closest( ".modal" )?.addEventListener( "show.bs.modal", async () => {
			list.textContent = "Checking what changed…";

			const changes: TableChanges[] | null = await fetch( box.dataset.draftChanges ?? "" )
				.then( response => response.ok ? response.json() : null, () => null );

			if ( !changes ) {
				list.textContent = "Couldn't check what changed.";
				return;
			}

			if ( changes.length === 0 ) {
				list.textContent = "Nothing has changed yet.";
				return;
			}

			const items = document.createElement( "ul" );
			items.className = "small mb-0";
			items.append( ...changes.map( change => {
				const item = document.createElement( "li" );
				item.textContent = `${change.label}: ${change.text}`;
				return item;
			} ) );
			list.replaceChildren( items );
		} );
	} );
}

/** Saves one item's tick and updates the pane and every button counting it; false when the save failed. */
async function check( pane: HTMLElement, page: string, done: boolean ): Promise<boolean> {
	const result: CheckResult | null = await postJson( pane.dataset.checklist ?? "", { page, done }, pane )
		.then( response => response.ok ? response.json() : null, () => null );
	if ( !result ) return false;

	const box = pane.querySelector<HTMLInputElement>( `[data-checklist-item="${page}"]` );
	if ( box ) {
		box.checked = done;
		box.closest( ".admin-check" )?.classList.toggle( "is-done", done );
	}

	const bar = pane.querySelector<HTMLElement>( "[data-checklist-bar]" );
	if ( bar ) bar.style.width = `${result.total === 0 ? 0 : result.done * 100 / result.total}%`;
	bar?.parentElement?.setAttribute( "aria-valuenow", String( result.done ) );

	const count = pane.querySelector( "[data-checklist-count]" );
	if ( count ) count.textContent = `${result.done} of ${result.total} done`;

	const allDone = result.done >= result.total;
	document.querySelectorAll<HTMLButtonElement>( `[data-checklist-apply="${pane.dataset.panelPane}"]` ).forEach( apply => apply.disabled = !allDone );
	document.querySelectorAll<HTMLElement>( `[data-checklist-apply-note="${pane.dataset.panelPane}"]` ).forEach( note => note.hidden = allDone );

	document.querySelectorAll( `[data-panel-badge="${pane.dataset.panelPane}"]` ).forEach( badge => badge.textContent = `${result.done}/${result.total}` );

	return true;
}

// After a save on a checklist page that isn't ticked, the layout renders this modal to offer ticking it.
function startAskModal(): void {
	const modalElement = document.getElementById( "checklist-ask-modal" );
	const pane = document.querySelector<HTMLElement>( `[data-panel-pane="${modalElement?.dataset.checklistAsk}"]` );
	const page = modalElement?.dataset.checklistPage;
	if ( !modalElement || !pane || !page ) return;

	const modal = bootstrap.Modal.getOrCreateInstance( modalElement );
	const noAsk = modalElement.querySelector<HTMLInputElement>( "[data-no-ask]" );
	const mark = modalElement.querySelector<HTMLButtonElement>( "[data-checklist-mark]" );

	mark?.addEventListener( "click", async () => {
		mark.disabled = true;
		await check( pane, page, true );
		modal.hide();
	} );

	modalElement.addEventListener( "hide.bs.modal", () => {
		if ( !noAsk?.checked ) return;
		document.cookie = `${modalElement.dataset.noAskCookie}=${modalElement.dataset.noAskValue}; path=/; max-age=31536000; samesite=lax`;
	} );

	modal.show();
}
