const maxLines = 3;
const step = .96;
const floor = .75;

export function startTitleFits(): void {
	const titles = [ ...document.querySelectorAll<HTMLElement>( ".rtc-ev-band.rtc-theme-christmas h1, .rtc-ev-band.rtc-theme-halloween .th-brush" ) ];
	if ( titles.length === 0 ) return;

	let width = 0;
	let frame = 0;
	const fitAll = () => {
		frame = 0;
		width = window.innerWidth;
		titles.forEach( fit );
	};

	void document.fonts.ready.then( fitAll );
	window.addEventListener( "resize", () => {
		if ( window.innerWidth !== width && frame === 0 ) frame = requestAnimationFrame( fitAll );
	} );
}

function fit( title: HTMLElement ): void {
	title.style.fontSize = "";
	const base = parseFloat( getComputedStyle( title ).fontSize );
	let size = base;

	while ( lines( title ) > maxLines && size * step >= base * floor ) {
		size *= step;
		title.style.fontSize = `${size}px`;
	}
}

function lines( element: HTMLElement ): number {
	const range = document.createRange();
	range.selectNodeContents( element );
	const tops = [ ...range.getClientRects() ].map( r => r.top ).sort( ( a, b ) => a - b );
	const half = parseFloat( getComputedStyle( element ).fontSize ) / 2;

	return tops.reduce( ( count, top, i ) => i === 0 || top - tops[ i - 1 ] > half ? count + 1 : count, 0 );
}
