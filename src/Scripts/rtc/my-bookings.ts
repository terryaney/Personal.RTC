import { esc } from "../shared/dom.js";

export interface Mine { bookingId: number; type: string; when: string; time: string; courts: string; instructor: string | null; players: string[]; ballMachine: boolean; menu: string | null; cancelCounts: boolean; say: string; title: string; series: boolean; }

const withHtml = ( r: Mine ): string => [
	...( r.instructor ? [ `<span class="rtc-with-i"><svg aria-hidden="true"><use href="#rtc-i-user" /></svg>${ esc( r.instructor ) }</span>` ] : [] ),
	...r.players.map( esc ),
	...( r.ballMachine ? [ "<span class=\"rtc-with-i\"><svg aria-hidden=\"true\"><use href=\"#rtc-i-ball\" /></svg>Ball Machine</span>" ] : [] )
].join( ", " );

/* Mirrors Courts/_MyBookings.cshtml. */
export const myBookingsHtml = ( rows: Mine[] ): string => rows.length === 0 ? "" : `<h2 class="rtc-mine-title">My Bookings</h2>
	<div class="rtc-timetable-wrap"><table class="table rtc-timetable rtc-mine" style="--rtc-cols: 3">
		<thead><tr><th scope="col">Type</th><th scope="col">When</th><th scope="col">Court</th><th scope="col">With Who</th></tr></thead>
		<tbody>${ rows.map( r => `<tr>
			<th scope="row">${ r.menu === null ? "" : `<button type="button" class="rtc-bk-edit rtc-mine-edit" data-open-booking="${ r.bookingId }" data-open-series="${ r.series }" data-open-ended="false" data-menu="${ esc( r.menu ) }" data-cancel-counts="${ r.cancelCounts ? "1" : "0" }" data-say="${ esc( r.say ) }" data-drop-title="${ esc( r.title ) }" data-drop-times="${ esc( r.time ) }" aria-label="Change or cancel ${ esc( r.say ) }" title="Change or Cancel" aria-haspopup="menu"><svg class="rtc-i-pencil" aria-hidden="true"><use href="#rtc-i-pencil" /></svg></button>` }${ esc( r.type ) }</th>
			<td><span>${ esc( r.when ) }</span><span>${ esc( r.time ) }</span></td>
			<td>${ esc( r.courts ) }</td>
			<td><div class="rtc-with">${ withHtml( r ) }</div></td>
		</tr>` ).join( "" ) }</tbody>
	</table></div>`;
