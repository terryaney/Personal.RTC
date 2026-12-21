import { postJson } from "./dom.js";
import { setLeaveCheck } from "./unsaved-guard.js";

interface TableChanges {
	label: string;
	text: string;
}

interface BrokenToken {
	name: string;
	newName: string | null;
}

interface BrokenLocation {
	title: string;
	isCode: boolean;
	tokens: BrokenToken[];
}

interface DropInChange {
	name: string;
	classes: number;
	changes: string[];
}

interface DraftChanges {
	tables: TableChanges[];
	broken: BrokenLocation[];
	dropIns: DropInChange[];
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
	startNewSeasons();
}

interface Span {
	first: string;
	last: string;
}

// The Start dialog of a site with ended seasons: tick seasons to copy, then Next picks each copy's dates before Start.
function startNewSeasons(): void {
	document.querySelectorAll<HTMLElement>( "[data-new-seasons]" ).forEach( modal => {
		const form = modal.querySelector( "form" );
		const pick = modal.querySelector<HTMLElement>( "[data-new-seasons-step=pick]" );
		const dates = modal.querySelector<HTMLElement>( "[data-new-seasons-step=dates]" );
		const back = modal.querySelector<HTMLButtonElement>( "[data-new-seasons-back]" );
		const next = modal.querySelector<HTMLButtonElement>( "[data-new-seasons-next]" );
		const start = modal.querySelector<HTMLButtonElement>( "[data-new-seasons-start]" );
		const error = modal.querySelector<HTMLElement>( "[data-new-seasons-error]" );
		if ( !form || !pick || !dates || !back || !next || !start || !error ) return;

		const taken = JSON.parse( modal.dataset.newSeasons ?? "[]" ) as Span[];
		const picks = [ ...modal.querySelectorAll<HTMLInputElement>( "[data-new-season-pick]" ) ];
		const fieldsets = [ ...modal.querySelectorAll<HTMLFieldSetElement>( "[data-new-season-dates]" ) ];

		const show = ( step: "pick" | "dates" ) => {
			const any = picks.some( p => p.checked );
			pick.hidden = step !== "pick";
			dates.hidden = step !== "dates";
			back.hidden = step !== "dates";
			next.hidden = step !== "pick" || !any;
			start.hidden = step === "pick" && any;
			error.hidden = true;
			fieldsets.forEach( set => {
				const on = step === "dates" && picks.some( p => p.checked && p.value === set.dataset.newSeasonDates );
				set.hidden = set.disabled = !on;
			} );
		};

		modal.addEventListener( "show.bs.modal", () => {
			picks.forEach( p => p.checked = false );
			show( "pick" );
		} );
		picks.forEach( p => p.addEventListener( "change", () => show( "pick" ) ) );
		next.addEventListener( "click", () => show( "dates" ) );
		back.addEventListener( "click", () => show( "pick" ) );

		form.addEventListener( "submit", e => {
			const spans = [ ...taken ];
			for ( const set of fieldsets.filter( s => !s.disabled ) ) {
				const name = set.querySelector( "legend" )?.textContent ?? "";
				const first = set.querySelector<HTMLInputElement>( "[data-new-season-first]" )?.value ?? "";
				const last = set.querySelector<HTMLInputElement>( "[data-new-season-last]" )?.value ?? "";
				const problem = !first || !last || last < first
					? `Enter ${name}'s new First Day and a Last Day on or after it.`
					: spans.some( s => s.first <= last && s.last >= first )
						? `${name}'s new dates overlap another season. Pick dates outside every other season.`
						: null;

				if ( problem ) {
					e.preventDefault();
					error.textContent = problem;
					error.hidden = false;
					return;
				}

				spans.push( { first, last } );
			}
		} );
	} );
}

// Each time a leave dialog opens, it lists what its site's draft changes.
function startDraftChanges(): void {
	document.querySelectorAll<HTMLElement>( "[data-draft-changes]" ).forEach( box => {
		const list = box.querySelector<HTMLElement>( "[data-draft-changes-list]" );
		if ( !list ) return;

		const broken = box.querySelector<HTMLElement>( "[data-draft-broken]" );
		const dropIns = box.querySelector<HTMLElement>( "[data-draft-drop-ins]" );

		box.closest( ".modal" )?.addEventListener( "show.bs.modal", async () => {
			list.textContent = "Checking what changed…";
			if ( broken ) broken.hidden = true;
			if ( dropIns ) dropIns.hidden = true;

			const changes: DraftChanges | null = await fetch( box.dataset.draftChanges ?? "" )
				.then( response => response.ok ? response.json() : null, () => null );

			if ( !changes ) {
				list.textContent = "Couldn't check what changed.";
				return;
			}

			if ( broken ) showBroken( broken, changes.broken );
			if ( dropIns ) showDropIns( dropIns, changes.dropIns );

			if ( changes.tables.length === 0 ) {
				list.textContent = "Nothing has changed yet.";
				return;
			}

			const items = document.createElement( "ul" );
			items.className = "small mb-0";
			items.append( ...changes.tables.map( change => {
				const item = document.createElement( "li" );
				item.textContent = `${change.label}: ${change.text}`;
				return item;
			} ) );
			list.replaceChildren( items );
		} );
	} );
}

/** Lists the live texts and code using values the draft removes or renames; hidden when there are none. */
function showBroken( box: HTMLElement, locations: BrokenLocation[] ): void {
	box.hidden = locations.length === 0;
	if ( locations.length === 0 ) return;

	const intro = box.querySelector( "[data-draft-broken-intro]" );
	if ( intro ) {
		const count = locations.length === 1 ? "1 place uses" : `${locations.length} places use`;
		intro.textContent = `${count} values this draft removes or renames. Apply still works, but each shows nothing in the value's place until it's corrected.`
			+ ( locations.some( l => l.isCode ) ? " Ask Terry about the code uses." : "" );
	}

	box.querySelector( "[data-draft-broken-list]" )?.replaceChildren( ...locations.map( location => {
		const item = document.createElement( "li" );
		const title = document.createElement( "strong" );
		title.textContent = location.title;
		const tokens = document.createElement( "ul" );
		tokens.className = "ps-3";
		tokens.append( ...location.tokens.map( token => {
			const line = document.createElement( "li" );
			const name = document.createElement( "code" );
			name.textContent = token.name;
			line.append( name, token.newName ? " renamed to " : " removed" );

			if ( token.newName ) {
				const renamed = document.createElement( "code" );
				renamed.textContent = token.newName;
				line.append( renamed );
			}

			return line;
		} ) );
		item.append( title, tokens );
		return item;
	} ) );
}

function showDropIns( box: HTMLElement, programs: DropInChange[] ): void {
	box.hidden = programs.length === 0;
	box.querySelector( "[data-draft-drop-ins-list]" )?.replaceChildren( ...programs.map( program => {
		const item = document.createElement( "li" );
		const name = document.createElement( "strong" );
		name.textContent = program.name;
		item.append( name, ` (${program.classes} ${program.classes === 1 ? "class" : "classes"} booked): ${program.changes.join( "; " )}` );
		return item;
	} ) );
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

// The layout renders this modal on an unticked checklist section: after the section page's own Save it asks at once;
// after a save elsewhere in the section it asks when a link, Sign out or Back leaves the section.
function startAskModal(): void {
	const modalElement = document.getElementById( "checklist-ask-modal" );
	const pane = document.querySelector<HTMLElement>( `[data-panel-pane="${modalElement?.dataset.checklistAsk}"]` );
	const page = modalElement?.dataset.checklistPage;
	if ( !modalElement || !pane || !page ) return;

	const modal = bootstrap.Modal.getOrCreateInstance( modalElement );
	const noAsk = modalElement.querySelector<HTMLInputElement>( "[data-no-ask]" );
	const mark = modalElement.querySelector<HTMLButtonElement>( "[data-checklist-mark]" );
	const notYet = modalElement.querySelector<HTMLButtonElement>( "[data-bs-dismiss=modal].btn" );
	let answered: ( () => void ) | null = null;
	let closed: ( () => void ) | null = null;

	const answer = () => {
		const action = answered;
		answered = closed = null;
		forgetEdits( modalElement );
		modal.hide();
		action?.();
	};

	// Marking done after a save returns to the site's dashboard; when leaving, the link already says where to go.
	const leavingAsk = modalElement.dataset.checklistAskOn === "leave";
	mark?.addEventListener( "click", async () => {
		mark.disabled = true;
		await check( pane, page, true );
		if ( !leavingAsk && modalElement.dataset.dashboardUrl ) {
			saveNoAsk();
			location.href = modalElement.dataset.dashboardUrl;
			return;
		}
		answer();
	} );
	notYet?.addEventListener( "click", e => {
		if ( !answered ) return;

		e.stopPropagation();
		answer();
	} );

	function saveNoAsk(): void {
		if ( !noAsk?.checked || !modalElement ) return;
		document.cookie = `${modalElement.dataset.noAskCookie}=${modalElement.dataset.noAskValue}; path=/; max-age=31536000; samesite=lax`;
	}
	modalElement.addEventListener( "hide.bs.modal", saveNoAsk );
	modalElement.addEventListener( "hidden.bs.modal", () => {
		const action = closed;
		answered = closed = null;
		action?.();
	} );

	if ( !leavingAsk ) {
		modal.show();
		return;
	}

	const sectionPath = ( modalElement.dataset.sectionPath ?? "" ).toLowerCase();
	const inSection = ( url: URL ) => {
		const path = url.pathname.toLowerCase();
		return url.origin === location.origin && ( path === sectionPath || path.startsWith( `${sectionPath}/` ) );
	};
	let asked = false;

	setLeaveCheck( {
		needed: url => {
			if ( asked ) return false;
			if ( url ) return !inSection( url );

			// The browser doesn't say where Back goes; a page reached from the section most likely goes back into it.
			const referrer = document.referrer ? new URL( document.referrer ) : null;
			return !referrer || !inSection( referrer );
		},
		ask: ( go, stay ) => {
			answered = () => {
				asked = true;
				go();
			};
			closed = stay;

			// Another modal (unsaved changes) may still be closing; Bootstrap can't open a second until it has.
			if ( document.body.classList.contains( "modal-open" ) ) {
				document.addEventListener( "hidden.bs.modal", () => modal.show(), { once: true } );
			}
			else {
				modal.show();
			}
		}
	} );
}

/** Takes this section off the cookie of sections edited since they were last asked about. */
function forgetEdits( modalElement: HTMLElement ): void {
	const name = modalElement.dataset.editedCookie;
	if ( !name ) return;

	const rest = modalElement.dataset.editedRest ?? "";
	document.cookie = rest
		? `${name}=${rest}; path=/; samesite=lax`
		: `${name}=; path=/; max-age=0; samesite=lax`;
}
