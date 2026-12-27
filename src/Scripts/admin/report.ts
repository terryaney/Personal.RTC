import { startTooltips } from "./alerts.js";
import { askConfirm } from "./confirm.js";
import { closest } from "./dom.js";
import { startMenus } from "./program-rows.js";
import { saveOrProblems, showProblems } from "../shared/problems.js";

/** An accounting report: its filter, and the check that marks a row processed. Rows edit through the log grid. */
export function startReport(): void {
	const report = document.querySelector<HTMLElement>( "[data-report]" );
	const filter = report?.querySelector<HTMLFormElement>( "[data-report-filter]" );
	const grid = report?.querySelector<HTMLElement>( "[data-report-tick]" );
	const rows = report?.querySelector<HTMLElement>( "[data-log-rows]" );
	if ( !report || !filter || !grid || !rows ) return;

	const token = document.querySelector<HTMLInputElement>( "[data-log-guard] input[name=__RequestVerificationToken]" )!.value;
	const problem = report.querySelector<HTMLElement>( "[data-report-problem]" )!;
	const period = filter.querySelector<HTMLSelectElement>( "[data-report-period]" )!;
	const state = () => new URLSearchParams( [ ...new FormData( filter ) ].map( ( [ name, value ] ) => [ name, String( value ) ] ) ).toString();
	const shown = state();

	// The buttons act on the rows shown, so a filter not yet run turns them off.
	const drawTools = () => {
		const stale = state() !== shown;
		const csv = report.querySelector<HTMLAnchorElement>( "[data-report-csv]" )!;
		const all = report.querySelector<HTMLButtonElement>( "[data-report-all]" )!;
		csv.dataset.off ??= csv.getAttribute( "aria-disabled" )!;
		all.dataset.off ??= String( all.disabled );
		const csvOff = stale || csv.dataset.off === "true";
		csv.classList.toggle( "disabled", csvOff );
		csv.setAttribute( "aria-disabled", String( csvOff ) );
		if ( csvOff ) csv.tabIndex = -1;
		else csv.removeAttribute( "tabindex" );
		all.disabled = stale || all.dataset.off === "true";
	};

	const drawDates = () => filter.querySelectorAll<HTMLElement>( "[data-report-custom]" ).forEach( box => {
		box.hidden = period.value !== "custom";
		box.querySelectorAll<HTMLInputElement | HTMLButtonElement>( "input, button" ).forEach( control => { control.disabled = period.value !== "custom"; } );
	} );

	const changed = () => {
		drawDates();
		drawTools();
	};
	filter.addEventListener( "change", changed );
	filter.addEventListener( "input", changed );
	// Back restores the browser's filter values after this script has run.
	window.addEventListener( "pageshow", changed );
	changed();

	let latest = 0;
	const refresh = async ( mine: number, focus: string | undefined ) => {
		const response = await fetch( location.href );
		if ( !response.ok || response.redirected ) {
			location.reload();
			return;
		}
		const page = new DOMParser().parseFromString( await response.text(), "text/html" );
		// A newer click draws its own answer, and an open row editor lives inside the rows.
		if ( mine !== latest || rows.querySelector( "[data-log-editor]" ) ) return;

		const focused = closest<HTMLElement>( document.activeElement, "[data-log-tick]" )?.dataset.logTick ?? focus;
		report.querySelectorAll<HTMLElement>( "[data-report-live]" ).forEach( part => {
			const fresh = page.querySelector( `[data-report-live="${ part.dataset.reportLive }"]` );
			if ( fresh ) part.replaceChildren( ...fresh.childNodes );
		} );
		startMenus( rows );
		startTooltips();
		drawTools();
		if ( focused ) rows.querySelector<HTMLElement>( `[data-log-tick="${ focused }"]` )?.focus( { preventScroll: true } );
	};

	rows.addEventListener( "click", async e => {
		const item = closest( e.target, "[data-menu-action=processed]" );
		const tick = item ? item.closest( "[data-log-row]" )!.querySelector<HTMLButtonElement>( "[data-log-tick]" ) : closest<HTMLButtonElement>( e.target, "[data-log-tick]" );
		if ( !tick || tick.dataset.busy !== undefined ) return;

		const on = tick.getAttribute( "aria-pressed" ) !== "true";
		const loses = on ? "" : tick.dataset.tickLoses ?? "";
		tick.focus( { preventScroll: true } );
		if ( loses !== "" && !await askConfirm( { title: "Clear Processed?", body: loses, button: tick.dataset.tickButton!, danger: true } ) ) return;

		const mine = ++latest;
		tick.dataset.busy = "";
		tick.setAttribute( "aria-pressed", String( on ) );

		const url = new URL( grid.dataset.reportTick!, location.href );
		url.searchParams.set( "id", tick.dataset.logTick! );
		url.searchParams.set( "on", String( on ) );
		if ( loses !== "" ) url.searchParams.set( "confirmed", "true" );
		const { problems } = await saveOrProblems( url.href, {}, token );
		delete tick.dataset.busy;
		if ( problems ) tick.setAttribute( "aria-pressed", String( !on ) );
		showProblems( problem, problems ?? [] );
		await refresh( mine, loses === "" ? undefined : tick.dataset.logTick );
	} );
}
