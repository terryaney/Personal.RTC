import { esc } from "../shared/dom.js";

export interface Mine { bookingId: number; type: string; when: string; time: string; courts: string; instructor: string | null; players: string[]; ballMachine: boolean; menu: string | null; cancelCounts: boolean; say: string; title: string; series: boolean; site: string; path: string; repeats: string | null; }

const withHtml = ( r: Mine ): string => [
	...( r.instructor ? [ `<span class="rtc-with-i"><svg aria-hidden="true"><use href="#rtc-i-user" /></svg>${ esc( r.instructor ) }</span>` ] : [] ),
	...r.players.map( p => `<span class="rtc-with-i">${ esc( p ) }</span>` ),
	...( r.ballMachine ? [ "<span class=\"rtc-with-i\"><svg aria-hidden=\"true\"><use href=\"#rtc-i-ball\" /></svg>Ball Machine</span>" ] : [] )
].join( ", " );

/* Mirrors Courts/_MyBookings.cshtml. */
export const myBookingsHtml = ( rows: Mine[], sites: boolean, folds: boolean ): string => rows.length === 0 ? "" : `<h2 class="rtc-mine-title">${ folds ? "<button type=\"button\" class=\"rtc-mine-fold\" data-mine-fold aria-label=\"My Bookings: fold into the site tabs\" title=\"Fold Into Tabs\"><span>My Bookings</span><svg viewBox=\"0 0 16 16\" aria-hidden=\"true\"><path d=\"M3.5 6 8 10.5 12.5 6\" /></svg></button>" : "My Bookings" }</h2>
	<div class="rtc-timetable-wrap"><table class="table rtc-timetable rtc-mine${ sites ? " has-site" : "" }">
		<thead><tr><th scope="col">Type</th>${ sites ? "<th scope=\"col\" class=\"rtc-mine-site\">Site</th>" : "" }<th scope="col" class="rtc-mine-when">When</th><th scope="col" class="rtc-mine-court">Court</th><th scope="col">With Who</th></tr></thead>
		<tbody>${ rows.map( r => `<tr>
			<th scope="row">${ r.menu === null ? "" : `<button type="button" class="rtc-bk-edit rtc-mine-edit" data-open-booking="${ r.bookingId }" data-open-series="${ r.series }" data-open-ended="false" data-menu="${ esc( r.menu ) }" data-cancel-counts="${ r.cancelCounts ? "1" : "0" }" data-say="${ esc( r.say ) }" data-drop-title="${ esc( r.title ) }" data-drop-times="${ esc( r.time ) }" aria-label="Change or cancel ${ esc( r.say ) }" title="Change or Cancel" aria-haspopup="menu"><svg class="rtc-i-pencil" aria-hidden="true"><use href="#rtc-i-pencil" /></svg></button>` }${ esc( r.type ) }${ r.repeats ? ` <small class="rtc-mine-rep">${ esc( r.repeats ) }</small>` : "" }</th>
			${ sites ? `<td class="rtc-mine-site">${ esc( r.site ) }</td>` : "" }
			<td class="rtc-mine-when"><a href="${ esc( r.path ) }"><span>${ esc( r.when ) }</span><span>${ esc( r.time ) }</span></a></td>
			<td class="rtc-mine-court">${ sites ? `<span class="rtc-mine-at">${ esc( r.site ) } &middot; </span>` : "" }${ esc( r.courts ) }</td>
			<td class="rtc-mine-with"><div class="rtc-with">${ withHtml( r ) }</div></td>
		</tr>` ).join( "" ) }</tbody>
	</table></div>`;

const mineParts = () => {
	const tab = document.querySelector<HTMLButtonElement>( "[data-mine-tab]" );
	const list = document.querySelector<HTMLElement>( "[data-my-bookings]" );
	const item = tab?.closest( "li" );
	return tab && list && item ? { tab, list, item } : null;
};

const openMine = ( out: boolean ): void => {
	const parts = mineParts();
	if ( !parts ) return;
	parts.list.hidden = !out;
	parts.item.hidden = out;
	parts.tab.setAttribute( "aria-expanded", String( out ) );
};

/** Redraws My Bookings from a refresh: reaching the fold count adds the V and leaves the table out; dropping below it unfolds the table. */
export const showMine = ( rows: Mine[] ): void => {
	const parts = mineParts();
	if ( !parts ) return;
	const { list } = parts;
	const folds = rows.length >= Number( list.dataset.mineTabRows );
	const sites = list.dataset.mineSites === "true" || new Set( rows.map( r => r.site ) ).size > 1;
	list.dataset.mineSites = String( sites );
	list.dataset.mineFolds = String( folds );
	list.innerHTML = myBookingsHtml( rows, sites, folds );
	if ( !folds ) openMine( true );
	document.querySelectorAll<HTMLElement>( "[data-mine-count]" ).forEach( count => count.textContent = count.dataset.mineCount === "text" ? `${ rows.length } Bookings` : String( rows.length ) );
};

export const startMineTab = (): void => {
	const parts = mineParts();
	if ( !parts ) return;
	const { tab, list } = parts;
	const open = openMine;

	tab.addEventListener( "click", () => {
		open( true );
		list.querySelector<HTMLElement>( "[data-mine-fold]" )?.focus();
	} );
	list.addEventListener( "click", e => {
		if ( !( e.target as Element ).closest( "[data-mine-fold]" ) ) return;
		open( false );
		tab.focus();
	} );
	if ( location.hash === "#" + list.id ) {
		open( true );
		list.scrollIntoView( { block: "start" } );
	}
};