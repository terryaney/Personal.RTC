import { esc } from "./dom.js";

/* Staff who make bookings, on any page: every 5 minutes, a toast and a chime for member reservations made or changed for today or tomorrow that this browser hasn't shown yet. */

interface Alert { bookingId: number; day: string; site: string; title: string; players: string; path: string; }

const Every = 5 * 60 * 1000;
const SeenKey = "rtc-member-alerts-seen";

const seenIds = (): Set<number> => {
	try {
		return new Set( JSON.parse( localStorage.getItem( SeenKey ) ?? "[]" ) as number[] );
	}
	catch {
		return new Set();
	}
};

const chime = (): void => {
	try {
		const audio = new AudioContext();
		[ 0, 0.18 ].forEach( ( at, k ) => {
			const tone = audio.createOscillator();
			const gain = audio.createGain();
			tone.frequency.value = k === 0 ? 880 : 1175;
			gain.gain.setValueAtTime( 0.0001, audio.currentTime + at );
			gain.gain.exponentialRampToValueAtTime( 0.2, audio.currentTime + at + 0.02 );
			gain.gain.exponentialRampToValueAtTime( 0.0001, audio.currentTime + at + 0.3 );
			tone.connect( gain ).connect( audio.destination );
			tone.start( audio.currentTime + at );
			tone.stop( audio.currentTime + at + 0.32 );
		} );
	}
	catch {
		// A browser that blocks sound until the page is clicked still shows the toast.
	}
};

export function startMemberAlerts(): void {
	const host = document.querySelector<HTMLElement>( "[data-member-alerts]" );
	if ( !host ) return;

	const base = host.dataset.memberAlertsBase ?? "/";
	const href = ( path: string ): string => path.startsWith( "~/" ) ? base + path.slice( 2 ) : path;

	const show = ( alerts: Alert[] ): void => {
		const section = ( day: string ): string => {
			const rows = alerts.filter( a => a.day === day );
			return rows.length === 0 ? "" : `<div class="fw-bold text-uppercase small text-secondary">${ day }</div><ul class="list-unstyled mb-2">${ rows.map( a =>
				`<li class="mb-1"><a href="${ esc( href( a.path ) ) }">${ esc( a.title ) }</a><small class="d-block text-secondary">${ esc( a.site ) } · ${ esc( a.players ) }</small></li>` ).join( "" ) }</ul>`;
		};

		let box = document.querySelector<HTMLElement>( ".rtc-alert-toasts" );
		if ( !box ) {
			box = document.createElement( "div" );
			box.className = "toast-container position-fixed bottom-0 end-0 p-3 rtc-alert-toasts";
			box.style.zIndex = "1090";
			document.body.append( box );
		}

		const toast = document.createElement( "div" );
		toast.className = "toast";
		toast.setAttribute( "role", "status" );
		toast.setAttribute( "aria-live", "polite" );
		toast.innerHTML = `<div class="toast-header"><strong class="me-auto">New Member ${ alerts.length === 1 ? "Reservation" : "Reservations" }</strong><button type="button" class="btn-close" data-bs-dismiss="toast" aria-label="Close"></button></div>
			<div class="toast-body">${ section( "Today" ) }${ section( "Tomorrow" ) }<div class="small text-secondary">Confirm them on Court Availability's Full Schedule.</div></div>`;
		box.append( toast );
		toast.addEventListener( "hidden.bs.toast", () => toast.remove() );
		new bootstrap.Toast( toast, { delay: 60000 } ).show();
		chime();
	};

	const check = async (): Promise<void> => {
		try {
			const response = await fetch( host.dataset.memberAlerts!, { headers: { Accept: "application/json" }, redirect: "manual" } );
			if ( !response.ok ) return;

			const alerts = await response.json() as Alert[];
			const seen = seenIds();
			const fresh = alerts.filter( a => !seen.has( a.bookingId ) );

			// Only bookings still waiting are kept, so the list never grows past today's and tomorrow's.
			localStorage.setItem( SeenKey, JSON.stringify( alerts.map( a => a.bookingId ) ) );
			if ( fresh.length > 0 ) show( fresh );
		}
		catch {
			// Offline or the server restarting: the next turn tries again.
		}
	};

	void check();
	setInterval( () => void check(), Every );
}
