import { postJson } from "./dom.js";
import { filesOf } from "./file-drop.js";

type Item = {
	id: string;
	label: string;
	now: string;
	new: string;
	unsure: string[];
	details: { before: string | null; after: string | null }[] | null;
	correctTitle: string;
	correctUrl: string;
};

type Review = {
	applied: boolean;
	at: string;
	by: string;
	warning: string | null;
	same: number;
	sections: { title: string; changes: Item[] }[];
	unmatched: { section: string; label: string; details: string | null; suggestion: string | null }[];
	notMentioned: string[];
	specialDays: string[];
	notes: string[];
};

type ApplyResult = { review: Review; missed: number };

type View = "steps" | "review";

type Tab = "changes" | "unmatched" | "notes" | "unsure";

// The AI Brochure Import dialog (data-brochure-import): its step 3 names the files downloaded in steps 1 and 2, and Process Results
// turns on once step 4 has a file or pasted JSON. The review that follows, or that a trigger with data-import-review opens, has a tab
// per part: Changes to tick and apply (Applied once they are), Not Imported, AI Notes, and AI Unsure once applied.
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

		const rows = q( "[data-import-rows]" );
		const apply = q<HTMLButtonElement>( "[data-import-apply]" );
		let changed = false;

		const openReview = async () => {
			const response = await fetch( modal.dataset.reviewUrl ?? "" ).catch( () => null );
			if ( !response?.ok ) {
				show( modal, "steps" );
				return;
			}

			renderReview( modal, await response.json() as Review );
			show( modal, "review" );
		};

		modal.addEventListener( "show.bs.modal", e => {
			const trigger = ( e as Event & { relatedTarget?: Element | null } ).relatedTarget;
			if ( trigger instanceof HTMLElement && trigger.dataset.importReview !== undefined ) {
				openReview();
			}
			else {
				show( modal, "steps" );
			}
		} );

		q( "[data-import-open-review]" )?.addEventListener( "click", e => {
			e.preventDefault();
			openReview();
		} );

		process?.addEventListener( "click", async () => {
			const file = drop ? filesOf( drop )[ 0 ] : undefined;
			const json = file ? await file.text() : paste?.value ?? "";

			const review = await send<Review>( modal, modal.dataset.readUrl ?? "", { json }, process, "Reading the Results…", q( "[data-import-error]" ) );
			if ( !review ) return;

			changed = true;
			renderReview( modal, review );
			show( modal, "review" );
		} );

		q( "[data-import-tabs]" )?.addEventListener( "click", e => {
			const tab = e.target instanceof Element ? e.target.closest<HTMLElement>( "[data-import-tab]" ) : null;
			if ( tab ) selectTab( modal, tab.dataset.importTab as Tab );
		} );

		rows?.addEventListener( "change", e => {
			const box = e.target instanceof HTMLInputElement ? e.target : null;
			if ( box?.dataset.group !== undefined ) {
				rows?.querySelectorAll<HTMLInputElement>( `tr[data-group-row="${box.dataset.group}"] input` ).forEach( b => b.checked = box.checked );
			}
			updateApply( modal );
		} );

		rows?.addEventListener( "click", e => {
			const toggle = e.target instanceof Element ? e.target.closest<HTMLAnchorElement>( "[data-details-toggle]" ) : null;
			const details = toggle ? rows?.querySelector<HTMLElement>( `tr[data-details-for="${toggle.dataset.detailsToggle}"]` ) : null;
			if ( !toggle || !details ) return;

			e.preventDefault();
			details.hidden = !details.hidden;
			toggle.setAttribute( "aria-expanded", String( !details.hidden ) );
			toggle.textContent = details.hidden ? "Show Details" : "Hide Details";
		} );

		q( "[data-import-back]" )?.addEventListener( "click", () => show( modal, "steps" ) );

		apply?.addEventListener( "click", async () => {
			const ids = [ ...rows?.querySelectorAll<HTMLInputElement>( "tr[data-group-row] input:checked" ) ?? [] ].map( b => b.value );
			const result = await send<ApplyResult>( modal, modal.dataset.importUrl ?? "", { apply: ids }, apply, "Applying…", q( "[data-import-apply-error]" ) );
			if ( !result ) return;

			changed = true;
			renderReview( modal, result.review, result.missed );
			show( modal, "review" );
		} );

		// The dashboard's Draft line and its AI menu change once results are processed or applied.
		modal.addEventListener( "hidden.bs.modal", () => {
			if ( changed ) window.location.reload();
		} );

		render();
	} );
}

function show( modal: HTMLElement, view: View ): void {
	const q = <T extends HTMLElement = HTMLElement>( selector: string ) => modal.querySelector<T>( selector );
	const site = modal.dataset.siteName ?? "";
	const applied = modal.dataset.reviewApplied === "true";

	modal.querySelectorAll<HTMLElement>( "[data-import-view]" ).forEach( body => {
		body.hidden = body.dataset.importView !== view;
		body.scrollTop = 0;
	} );
	q( "[data-import-size]" )?.classList.toggle( "modal-xl", view === "review" );

	const set = ( selector: string, visible: boolean ) => {
		const element = q( selector );
		if ( element ) element.hidden = !visible;
	};
	set( "[data-import-process]", view === "steps" );
	set( "[data-import-back]", view === "review" );
	set( "[data-import-summary]", view === "review" );
	set( "[data-import-tabs]", view === "review" );
	if ( view === "steps" ) set( "[data-import-apply]", false );

	const close = q( "[data-import-close]" );
	if ( close ) close.textContent = view === "review" && !applied ? "Cancel" : "Close";

	const title = q( "[data-import-title]" );
	if ( title ) title.textContent = `${view === "steps" ? "AI Brochure Import" : applied ? "Applied Changes" : "Confirm Changes"} · ${site}`;
}

function selectTab( modal: HTMLElement, tab: Tab ): void {
	modal.querySelectorAll<HTMLElement>( "[data-import-tab]" ).forEach( button => {
		const on = button.dataset.importTab === tab;
		button.classList.toggle( "is-active", on );
		button.setAttribute( "aria-selected", String( on ) );
	} );
	modal.querySelectorAll<HTMLElement>( "[data-import-panel]" ).forEach( panel => panel.hidden = panel.dataset.importPanel !== tab );

	modal.dataset.reviewTab = tab;
	const apply = modal.querySelector<HTMLElement>( "[data-import-apply]" );
	if ( apply ) apply.hidden = modal.dataset.reviewApplied === "true";
	updateApply( modal );

	const body = modal.querySelector<HTMLElement>( "[data-import-view=review]" );
	if ( body ) body.scrollTop = 0;
}

async function send<T>( modal: HTMLElement, url: string, body: unknown, button: HTMLButtonElement | null, busyText: string, error: HTMLElement | null ): Promise<T | null> {
	const label = button?.textContent ?? "";
	modal.classList.add( "is-busy" );
	if ( error ) error.hidden = true;
	if ( button ) {
		button.disabled = true;
		button.innerHTML = `<span class="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>`;
		button.append( busyText );
	}

	try {
		const response = await postJson( url, body, modal.ownerDocument );
		if ( response.ok ) return await response.json() as T;

		const refused = await response.json().catch( () => null ) as { error?: string } | null;
		showError( error, refused?.error ?? "Something went wrong, so nothing was read or saved. Try again, or ask Terry." );
		return null;
	}
	catch {
		showError( error, "The site couldn't be reached, so nothing was read or saved. Try again." );
		return null;
	}
	finally {
		modal.classList.remove( "is-busy" );
		if ( button ) {
			button.textContent = label;
			button.disabled = false;
		}
	}
}

function showError( element: HTMLElement | null, message: string ): void {
	if ( !element ) return;

	element.textContent = message;
	element.hidden = false;
}

// missed is given right after Apply: the ticked changes that no longer matched the draft.
function renderReview( modal: HTMLElement, review: Review, missed?: number ): void {
	const q = <T extends HTMLElement = HTMLElement>( selector: string ) => modal.querySelector<T>( selector );
	const site = modal.dataset.siteName ?? "";
	const items = review.sections.flatMap( s => s.changes );
	const unsure = items.filter( c => c.unsure.length > 0 );
	modal.dataset.reviewApplied = String( review.applied );

	const warning = q( "[data-import-warning]" );
	if ( warning ) {
		warning.textContent = review.warning ?? "";
		warning.hidden = !review.warning;
	}

	q( "[data-import-summary]" )?.replaceChildren(
		callout( items.length, review.applied ? "applied" : items.length === 1 ? "change" : "changes", "success" ),
		callout( unsure.length, "AI Unsure", "warning" ),
		callout( review.unmatched.length, "not matched", "warning" ),
		callout( review.same, review.same === 1 ? "value identical" : "values identical", "neutral" )
	);

	const tab = ( name: Tab, visible: boolean, count?: number ) => {
		const button = q( `[data-import-tab="${name}"]` );
		if ( !button ) return;

		button.hidden = !visible;
		const badge = button.querySelector<HTMLElement>( "[data-import-tab-count]" );
		if ( badge ) {
			badge.textContent = String( count ?? 0 );
			badge.hidden = !count;
		}
	};
	tab( "changes", true );
	tab( "unmatched", review.unmatched.length + review.specialDays.length + review.notMentioned.length > 0, review.unmatched.length + review.specialDays.length );
	tab( "notes", review.notes.length > 0, review.notes.length );
	tab( "unsure", review.applied && unsure.length > 0, unsure.length );
	const changesLabel = q( "[data-import-tab-label]" );
	if ( changesLabel ) changesLabel.textContent = review.applied ? "Applied" : "Changes";

	const note = q( "[data-import-applied-note]" );
	if ( note ) {
		note.hidden = !review.applied;
		note.textContent = !review.applied ? ""
			: `${plural( items.length, "change" )} ${items.length === 1 ? "was" : "were"} applied to the ${site} draft on ${when( review.at )} by ${review.by}. Each is in its page's View History.`
				+ ( missed ? ` ${plural( missed, "ticked change" )} no longer matched the draft and ${missed === 1 ? "wasn't" : "weren't"} saved.` : "" );
	}

	q( "[data-import-table]" )?.toggleAttribute( "hidden", items.length === 0 );
	q( ".admin-confirm-table" )?.classList.toggle( "is-applied", review.applied );
	const none = q( "[data-import-no-changes]" );
	if ( none ) {
		none.hidden = items.length > 0;
		none.textContent = review.applied ? "Nothing was applied." : `Every value the brochure gives already matches the ${site} draft.`;
	}

	q( "[data-import-rows]" )?.replaceChildren( ...review.sections.flatMap( ( section, g ) => [
		groupRow( section.title, g, review.applied ),
		...section.changes.flatMap( ( item, i ) => changeRows( item, g, `${g}-${i}`, review.applied ) )
	] ) );
	updateApply( modal );

	modal.querySelectorAll<HTMLAnchorElement>( "[data-import-file]" ).forEach( link => {
		const url = new URL( link.href, window.location.href );
		url.searchParams.set( "t", String( Date.now() ) );
		link.href = url.toString();
	} );

	q( "[data-import-unmatched]" )?.replaceChildren( ...( review.unmatched.length === 0 ? [ el( "li", "text-body-secondary", "None." ) ] : review.unmatched.map( row => el( "li", "", [
		el( "strong", "", row.label ),
		` (${row.section})`,
		row.details ? `: ${row.details}` : "",
		...( row.suggestion ? [ " ", el( "span", "text-body-secondary", row.suggestion ) ] : [] )
	] ) ) ) );
	q( "[data-import-special-days-block]" )?.toggleAttribute( "hidden", review.specialDays.length === 0 );
	q( "[data-import-special-days]" )?.replaceChildren( ...review.specialDays.map( row => el( "li", "", row ) ) );
	q( "[data-import-not-mentioned-block]" )?.toggleAttribute( "hidden", review.notMentioned.length === 0 );
	q( "[data-import-not-mentioned]" )?.replaceChildren( ...review.notMentioned.map( row => el( "li", "", row ) ) );

	q( "[data-import-notes]" )?.replaceChildren( ...review.notes.map( text => el( "li", "", text ) ) );

	q( "[data-import-unsure]" )?.replaceChildren( ...unsure.map( item => {
		const link = el( "a", "", `Open ${item.correctTitle}` ) as HTMLAnchorElement;
		link.href = item.correctUrl;
		link.target = "_blank";
		return el( "li", "", [
			el( "strong", "", item.label ), `: ${item.now} → ${item.new}`,
			el( "ul", "", item.unsure.map( reason => el( "li", "", reason ) ) ),
			link
		] );
	} ) );

	selectTab( modal, "changes" );
}

function callout( n: number, text: string, tone: string ): HTMLElement {
	return el( "span", `admin-callout admin-callout-${n === 0 ? "neutral" : tone}`, [ el( "strong", "", `${n}` ), text ] );
}

function groupRow( title: string, group: number, applied: boolean ): HTMLElement {
	const head = el( "th", "", [ title ] );
	head.setAttribute( "colspan", "4" );

	if ( !applied ) {
		const box = el( "input", "form-check-input" ) as HTMLInputElement;
		box.type = "checkbox";
		box.checked = true;
		box.dataset.group = String( group );
		box.setAttribute( "aria-label", `Import every ${title} change` );
		head.replaceChildren( el( "label", "admin-group-tick", [ box, title ] ) );
	}

	return el( "tr", "admin-group-row", [ head ] );
}

function changeRows( item: Item, group: number, key: string, applied: boolean ): HTMLElement[] {
	const box = el( "input", "form-check-input" ) as HTMLInputElement;
	box.type = "checkbox";
	box.checked = true;
	box.value = item.id;
	box.setAttribute( "aria-label", `Import ${item.label}` );

	const label = el( "td", "", [ item.label ] );
	if ( item.unsure.length > 0 ) label.append( unsureAlert( item, applied ) );

	const brochure = el( "td", "", [ el( "span", "admin-new", item.new ) ] );
	brochure.dataset.label = "From the Brochure";
	const now = el( "td", "", [ el( "span", "admin-old", item.now ) ] );
	now.dataset.label = "Draft Now";

	const row = el( "tr", "", [ el( "td", "admin-cell-tick", applied ? [] : [ box ] ), label, now, brochure ] );
	if ( !applied ) row.dataset.groupRow = String( group );
	if ( !item.details ) return [ row ];

	const toggle = el( "a", "admin-details-toggle", "Show Details" ) as HTMLAnchorElement;
	toggle.href = "#";
	toggle.dataset.detailsToggle = key;
	toggle.setAttribute( "aria-expanded", "false" );
	brochure.append( el( "div", "", [ toggle ] ) );

	const side = ( text: string | null, heading: string, differs: boolean, className: string ) => {
		const td = el( "td", "", [ text === null ? el( "span", "text-body-secondary", "None" ) : differs ? el( "span", className, text ) : text ] );
		td.dataset.label = heading;
		return td;
	};
	const table = el( "table", "admin-table admin-details-table", [
		el( "thead", "", [ el( "tr", "", [ el( "th", "", "Draft Now" ), el( "th", "", "From the Brochure" ) ] ) ] ),
		el( "tbody", "", item.details.map( pair => el( "tr", "", [
			side( pair.before, "Draft Now", pair.before !== pair.after, "admin-old" ),
			side( pair.after, "From the Brochure", pair.before !== pair.after, "admin-new" )
		] ) ) )
	] );

	const cell = el( "td", "", [ el( "div", "admin-table-card", [ table ] ) ] );
	cell.setAttribute( "colspan", "3" );

	const details = el( "tr", "admin-details-row", [ el( "td", "admin-cell-tick" ), cell ] );
	details.dataset.detailsFor = key;
	details.hidden = true;
	return [ row, details ];
}

// Before Apply the page isn't named as a link: its edits would be overwritten by Apply.
function unsureAlert( item: Item, applied: boolean ): HTMLElement {
	let where: Node | string = item.correctTitle;
	if ( applied ) {
		const link = el( "a", "alert-link", item.correctTitle ) as HTMLAnchorElement;
		link.href = item.correctUrl;
		link.target = "_blank";
		where = link;
	}

	return el( "div", "alert alert-warning admin-unsure-alert", [
		el( "strong", "", "AI Unsure:" ), " Please review the following corrections made by AI.",
		el( "ul", "", item.unsure.map( reason => el( "li", "", reason ) ) ),
		el( "strong", "", "Recommendation" ), applied ? ": Check it and correct it within " : ": Apply it and correct it within ", where, "."
	] );
}

function updateApply( modal: HTMLElement ): void {
	const rows = modal.querySelector( "[data-import-rows]" );
	const apply = modal.querySelector<HTMLButtonElement>( "[data-import-apply]" );
	if ( !rows || !apply ) return;

	const ticks = [ ...rows.querySelectorAll<HTMLInputElement>( "tr[data-group-row] input" ) ];
	ticks.forEach( box => box.closest( "tr" )?.classList.toggle( "is-off", !box.checked ) );

	rows.querySelectorAll<HTMLInputElement>( "input[data-group]" ).forEach( head => {
		const own = ticks.filter( box => box.closest<HTMLElement>( "tr" )?.dataset.groupRow === head.dataset.group );
		head.checked = own.every( box => box.checked );
		head.indeterminate = !head.checked && own.some( box => box.checked );
	} );

	const count = ticks.filter( box => box.checked ).length;
	apply.textContent = `Apply ${plural( count, "Change" )}`;
	apply.disabled = count === 0 || modal.dataset.reviewTab !== "changes";
}

function el( tag: string, className: string, children: string | ( Node | string )[] = [] ): HTMLElement {
	const element = document.createElement( tag );
	if ( className ) element.className = className;
	if ( typeof children === "string" ) {
		element.textContent = children;
	}
	else {
		element.append( ...children );
	}
	return element;
}

const plural = ( n: number, word: string ) => `${n} ${word}${n === 1 ? "" : "s"}`;

const when = ( at: string ) => new Date( at.replace( /\.\d+$/, "" ) ).toLocaleString( "en-US", { month: "long", day: "numeric", year: "numeric", hour: "numeric", minute: "2-digit" } );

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
