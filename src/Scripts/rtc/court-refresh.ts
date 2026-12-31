import { placeCourts } from "./court-pager.js";
import { scheduleHtml, type ScheduleView } from "./court-schedule.js";
import { showMine, type Mine } from "./my-bookings.js";
import { checkMemberAlerts } from "../shared/member-alerts.js";
import { onPoll } from "../shared/poll.js";

interface StartTime { count: number; start: number; times: string; }
interface Column { minutes: number; starts: StartTime[]; }
interface Lines { columns: Column[]; bookable: boolean; }
interface Tick { left: string; label: string; edge: string | null; minor: boolean; }
interface Bar { left: string; width: string; times: string; start: string; size: string; }
interface Row { court: number; bars: Bar[]; say: string; }
interface OpenView { now: string | null; ticks: Tick[]; lines: string[]; rows: Row[]; }
interface Payer { id: number; name: string; }
interface PayPlayer { id: number | null; bookingId: number; name: string; where: string; payers: Payer[]; }
interface Closing { bookingId: number; title: string; where: string; call: string | null; }
interface Confirm { bookingId: number; title: string; players: string; }
interface Guest { bookingId: number; title: string; phone: string | null; players: string; }
interface DropIn { bookingId: number; title: string; day: string; date: string; times: string; spots: string; attend: string | null; attendCounts: boolean; names: boolean; }
interface DropIns { items: DropIn[]; call: string | null; title: string; }
interface Refresh { lines: Lines; open: OpenView | null; closed: string | null; schedule: ScheduleView | null; payments: PayPlayer[]; closings: Closing[]; memberText: string | null; limitText: string | null; confirms: Confirm[]; mine: Mine[]; dropIns: DropIns | null; guests: Guest[]; }

const text = ( value: string ): string =>
	value.replace( /[&<>"']/g, c => ( { "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;" }[ c ]! ) );

/* Mirrors Shared/Public/_AvailLines.cshtml. */
const linesHtml = ( lines: Lines ): string => {
	const line = ( column: Column, s: StartTime ): string => {
		const body = `<b>${ s.count }</b> <span class="w">available </span><span class="t">${ text( s.times ) }</span>`;

		return lines.bookable
			? `<li><button type="button" class="rtc-action" data-book-start="${ s.start }" data-book-minutes="${ column.minutes }" aria-label="Book ${ column.minutes } minutes at ${ text( s.times ) }: ${ s.count } available">${ body }</button></li>`
			: `<li>${ body }</li>`;
	};

	const columns = lines.columns.map( column => `<div>
		<div class="rtc-av-h">${ column.minutes }-Min Reservations</div>
		<ul>${ column.starts.length === 0 ? "<li class=\"is-none\"><b>0</b> available until close</li>" : column.starts.map( s => line( column, s ) ).join( "" ) }</ul>
	</div>` ).join( "" );

	return `<div class="rtc-av">${ columns }</div>`;
};

/* Mirrors Shared/Public/_UpcomingDropIns.cshtml without its per-site URLs, which only Home needs. */
const dropInsHtml = ( view: DropIns | null ): string => {
	if ( !view || view.items.length === 0 ) return "";

	const svg = ( icon: string ): string => `<svg class="${ icon }" aria-hidden="true"><use href="#${ icon }" /></svg>`;
	const action = ( d: DropIn ): string => {
		const say = text( `${ d.title }, ${ d.day } ${ d.date }, ${ d.times }` );
		const names = d.names ? `<button type="button" class="rtc-di-act rtc-di-text" data-open-names="${ d.bookingId }" aria-label="Record Who Showed Up: ${ say }" title="Record Who Showed Up">Attendance${ svg( "rtc-i-people" ) }</button>` : "";
		if ( d.attend ) {
			const [ label, icon ] = d.attend === "leave" ? [ "I Have to Cancel", "rtc-i-leave" ] : d.attend === "full" ? [ "Group Full", "rtc-i-join" ] : [ "I Am Coming", "rtc-i-join" ];
			return `${ names }<button type="button" class="rtc-di-act" data-attend="${ d.bookingId }" data-attend-state="${ text( d.attend ) }" data-attend-title="${ text( d.title ) }" data-attend-times="${ text( d.times ) }" data-attend-counts="${ d.attendCounts ? "1" : "0" }"${ d.attend === "full" ? " disabled" : "" } aria-label="${ label }: ${ say }" title="${ label }">${ svg( icon ) }</button>`;
		}
		return names;
	};
	const call = view.call ? `<a class="rtc-di-call" href="${ text( view.call ) }" aria-label="Call to Attend a drop-in">Call to Attend${ svg( "rtc-i-phone" ) }</a>` : "";

	const rows = view.items.map( d => `<li>
		<span class="txt"><span class="n">${ text( d.title ) }</span> <span class="d">${ text( d.day ) }<span class="dt">, ${ text( d.date ) }</span> &middot; ${ text( d.times ) }</span>${ d.spots ? ` <span class="s">${ text( d.spots ) }</span>` : "" }</span>
		<span class="rtc-di-acts">${ action( d ) }</span>
	</li>` ).join( "" );

	return `<div class="rtc-di" role="region" aria-label="${ text( view.title ) }"><div class="rtc-di-head"><div class="rtc-av-h">${ text( view.title ) }</div>${ call }</div><ul>${ rows }</ul></div>`;
};

/* Mirrors Shared/Public/_OpenTimes.cshtml. */
const openHtml = ( view: OpenView ): string => {
	const ticks = view.ticks.map( t =>
		`<span class="rtc-ctl-tick${ t.edge ? ` is-${ t.edge }` : "" }${ t.minor ? " is-minor" : "" }" style="left:${ t.left }%"><span>${ text( t.label ) }</span></span>` ).join( "" );
	const now = view.now ? `<span class="rtc-ctl-tick is-now is-start" style="left:0"><span>${ text( view.now ) }</span></span>` : "";
	const rows = view.rows.map( row => `<div class="rtc-ctl-row">
		<b><span class="is-long">Court </span><span class="is-short">C </span>${ row.court }</b>
		<div class="rtc-ctl-track" role="img" aria-label="${ text( row.say ) }">${ row.bars.map( bar =>
			`<span class="rtc-ctl-open${ bar.size ? ` is-${ bar.size }` : "" }" style="left:${ bar.left }%;width:${ bar.width }%" title="Open ${ text( bar.times ) }"><span class="is-times">${ text( bar.times ) }</span><span class="is-start">${ text( bar.start ) }</span></span>` ).join( "" ) }</div>
	</div>` ).join( "" );

	return `<div class="rtc-ctl">
		<div class="rtc-ctl-ruler${ view.now ? " has-now" : "" }" aria-hidden="true">${ now }${ ticks }</div>
		<div class="rtc-ctl-body"><div class="rtc-ctl-lines" aria-hidden="true">${ view.lines.map( l => `<i style="left:${ l }%"></i>` ).join( "" ) }</div>${ rows }</div>
		<div class="rtc-ctl-key"><span><i></i>Open</span><span><i class="off"></i>Booked or Closed</span></div>
	</div>`;
};

/* Mirrors Pages/Courts/_PaymentNeeded.cshtml. */
const paymentHtml = ( confirms: Confirm[], guests: Guest[], players: PayPlayer[], closings: Closing[] ): string => {
	if ( confirms.length === 0 && guests.length === 0 && players.length === 0 && closings.length === 0 ) return "";

	const confirmRows = confirms.map( c => `<li>
		<div class="dropdown d-inline-block">
			<button type="button" class="rtc-action" data-bs-toggle="dropdown" aria-expanded="false" aria-haspopup="menu">${ text( c.title ) }</button>
			<div class="dropdown-menu rtc-pick-menu rtc-pay-menu" role="menu"><button type="button" class="dropdown-item" role="menuitem" data-open-booking="${ c.bookingId }">Open Booking</button><hr class="dropdown-divider"><button type="button" class="dropdown-item" role="menuitem" data-confirm-booking="${ c.bookingId }">Confirm Booking</button></div>
		</div>
		<small>${ text( c.players ) }</small>
	</li>` ).join( "" );

	const confirm = confirms.length === 0 ? "" : `<div class="rtc-pay-part">
		<strong>Confirm Member Reservations</strong> <span class="text-secondary">(${ confirms.length } ${ confirms.length === 1 ? "reservation" : "reservations" }; select one to open or confirm it)</span>
		<ul class="rtc-pay-list">${ confirmRows }</ul>
	</div>`;

	const guestRows = guests.map( g => `<li>
		<button type="button" class="rtc-action" data-open-booking="${ g.bookingId }">${ text( g.title ) }</button>
		<span class="rtc-pay-phone">(${ text( g.phone ?? "no phone available" ) })</span>
		<small>${ text( g.players ) }</small>
	</li>` ).join( "" );

	const guest = guests.length === 0 ? "" : `<div class="rtc-pay-part">
		<strong>Members Bringing Guests</strong> <span class="text-secondary">(contact member before or at check-in for guest names, click each to open and confirm)</span>
		<ul class="rtc-pay-list">${ guestRows }</ul>
	</div>`;

	const icons: Record<string, string> = { Cash: "cash", Credit: "credit", Charge: "user" };
	const item = ( p: PayPlayer, paid: string, payer?: Payer ): string =>
		`<button type="button" class="dropdown-item" role="menuitem" ${ p.id === null ? `data-pay-machine="${ p.bookingId }"` : `data-pay-player="${ p.id }"` } ${ payer ? `data-payer="${ payer.id }" ` : "" }data-pay="${ paid }"><svg class="rtc-pay-${ paid.toLowerCase() }" aria-hidden="true"><use href="#rtc-i-${ icons[ paid ] }" /></svg>${ paid }</button>`;
	const payers = ( p: PayPlayer ): string => p.payers.length === 0 ? "" : `<hr class="dropdown-divider">${ p.payers.map( m =>
		`<button type="button" class="dropdown-item rtc-payer" role="menuitem" aria-haspopup="true" aria-expanded="false" data-payer-ways>${ text( m.name ) }</button><div class="rtc-payer-ways" role="group" aria-label="${ text( m.name ) } paid" popover="manual">${ Object.keys( icons ).map( paid => item( p, paid, m ) ).join( "" ) }</div>` ).join( "" ) }`;

	const rows = players.map( p => `<li>
		<div class="dropdown d-inline-block">
			<button type="button" class="rtc-action" data-bs-toggle="dropdown" aria-expanded="false" aria-haspopup="menu">${ text( p.name ) }</button>
			<div class="dropdown-menu rtc-pick-menu rtc-pay-menu" role="menu">${ item( p, "Cash" ) }${ item( p, "Credit" ) }${ payers( p ) }<hr class="dropdown-divider"><button type="button" class="dropdown-item" role="menuitem" data-open-booking="${ p.bookingId }">Open Booking</button></div>
		</div>
		<small>${ text( p.where ) }</small>
	</li>` ).join( "" );

	const pay = players.length === 0 ? "" : `<div class="rtc-pay-part">
		<strong>Guest Payment Needed</strong> <span class="text-secondary">(${ players.length } ${ players.length === 1 ? "payment" : "payments" }; select a payment to record how it was paid)</span>
		<ul>${ rows }</ul>
	</div>`;

	const closingRows = closings.map( c => `<li>
		<div class="dropdown d-inline-block">
			<button type="button" class="rtc-action" data-bs-toggle="dropdown" aria-expanded="false" aria-haspopup="menu">${ text( c.title ) }</button>
			<div class="dropdown-menu rtc-pick-menu rtc-pay-menu" role="menu"><button type="button" class="dropdown-item" role="menuitem" data-open-booking="${ c.bookingId }">Open Booking</button><hr class="dropdown-divider"><button type="button" class="dropdown-item text-danger" role="menuitem" data-closing-cancel="${ c.bookingId }">Cancel Booking</button></div>
		</div>
		<small>${ text( c.where ) }</small>${ c.call ? `<div class="rtc-pay-call">${ text( c.call ) }</div>` : "" }
	</li>` ).join( "" );

	const close = closings.length === 0 ? "" : `<div class="rtc-pay-part">
		<strong>Closing Notifications</strong> <span class="text-secondary">(${ closings.length } ${ closings.length === 1 ? "booking" : "bookings" } in a closure; select one to open or cancel it)</span>
		<ul class="rtc-pay-list">${ closingRows }</ul>
	</div>`;

	return `<div class="rtc-pay" role="region" aria-labelledby="rtcPayTitle"><h2 class="rtc-pay-title" id="rtcPayTitle">Staff Actions Needed</h2>${ confirm }${ guest }${ pay }${ close }</div>`;
};

let refreshNow: () => Promise<void> = async () => { };

/** Redraws the 60/90-Min lines, the board and the staff badges now, e.g. after a booking saves. */
export const refreshCourts = async (): Promise<void> => {
	await refreshNow();
	await checkMemberAlerts();
};

export function startCourtRefresh(): void {
	const closure = document.getElementById( "rtcSiteClosure" );
	closure?.addEventListener( "show.bs.modal", event => {
		const button = ( event as Event & { relatedTarget?: HTMLElement } ).relatedTarget;
		if ( !button ) return;
		closure.querySelector<HTMLElement>( "[data-closure-times]" )!.textContent = button.dataset.times ?? "";
		closure.querySelector<HTMLElement>( "[data-closure-reason]" )!.textContent = button.dataset.reason || "No reason recorded.";
		const edit = closure.querySelector<HTMLAnchorElement>( "[data-closure-edit]" );
		if ( edit ) edit.href = button.dataset.exception ? edit.dataset.editor + "/" + button.dataset.exception : edit.dataset.list!;
	} );
	const board = document.querySelector<HTMLElement>( "[data-court-board]" );
	const lines = document.querySelector<HTMLElement>( "[data-court-lines]" );
	const homeDropIns = [ ...document.querySelectorAll<HTMLElement>( "[data-home-dropins]" ) ];
	if ( !board && homeDropIns.length > 0 ) {
		refreshNow = async () => {
			try {
				const response = await fetch( location.href, { headers: { Accept: "text/html" } } );
				if ( !response.ok ) return;

				const page = new DOMParser().parseFromString( await response.text(), "text/html" );
				for ( const slot of homeDropIns ) {
					const fresh = page.querySelector( `[data-home-dropins="${ CSS.escape( slot.dataset.homeDropins! ) }"]` );
					if ( fresh ) slot.innerHTML = fresh.innerHTML;
				}
			}
			catch {
				// Offline or the server restarting: a reload catches up.
			}
		};
		return;
	}
	if ( !board || !lines ) return;

	const open = board.querySelector<HTMLElement>( "[data-court-open]" );
	const closed = board.querySelector<HTMLElement>( "[data-court-closed]" );
	const schedule = board.querySelector<HTMLElement>( "[data-court-schedule]" );
	const legend = board.querySelector<HTMLElement>( "[data-court-legend]" );
	const pay = board.querySelector<HTMLElement>( "[data-court-pay-list]" );
	const payCount = document.querySelector<HTMLElement>( "[data-court-pay-count]" );
	const payLink = document.querySelector<HTMLElement>( "[data-court-pay-link]" );
	const memberLine = document.querySelector<HTMLElement>( "[data-court-member]" );
	const dropIns = document.querySelector<HTMLElement>( "[data-court-dropins]" );

	const refresh = async (): Promise<void> => {

		try {
			const response = await fetch( board.dataset.courtBoard!, { headers: { Accept: "application/json" } } );
			if ( !response.ok ) return;

			const data = await response.json() as Refresh;
			lines.hidden = data.lines.columns.length === 0;
			lines.innerHTML = linesHtml( data.lines );
			if ( dropIns ) dropIns.innerHTML = dropInsHtml( data.dropIns );
			if ( memberLine && data.memberText ) memberLine.textContent = data.memberText;
			showMine( data.mine );
			if ( data.limitText ) board.dataset.bookLimit = data.limitText;
			else delete board.dataset.bookLimit;

			if ( closed ) {
				closed.hidden = !data.closed;
				closed.textContent = data.closed ?? "";
			}
			if ( open ) {
				open.hidden = !data.open;
				open.innerHTML = data.open ? openHtml( data.open ) : "";
			}

			// Redrawing would close a name's menu under the pointer; the next turn catches up.
			if ( pay && !pay.querySelector( ".dropdown-menu.show" ) ) pay.innerHTML = paymentHtml( data.confirms, data.guests, data.payments, data.closings );

			// Mirrors CourtsModel.PaymentsTip.
			const unpaid = data.payments.length;
			if ( payCount && payLink ) {
				payCount.textContent = String( unpaid );
				payCount.hidden = unpaid === 0;
				if ( unpaid === 0 ) payLink.removeAttribute( "title" );
				else payLink.title = unpaid === 1
					? "There's 1 payment to collect. Open the Full Schedule for the Payment Needed list."
					: `There are ${ unpaid } payments to collect. Open the Full Schedule for the Payment Needed list.`;
			}

			// A booking being dragged, or its drop waiting on the server, keeps the board as it is.
			if ( schedule && !schedule.dataset.courtDrag ) {
				schedule.innerHTML = data.schedule ? scheduleHtml( data.schedule ) : "";
				if ( legend ) legend.hidden = !data.schedule;
				placeCourts( schedule );
			}
		}
		catch {
			// Offline or the server restarting: the next turn tries again.
		}
	};

	refreshNow = refresh;

	onPoll( () => void refresh() );
}
