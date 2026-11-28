// A What's New flyer ([data-flyer-show]) shows its top down to its Show %, or blank, its row's shortest % cut, else 1.75 Thumbnail heights.
// Rows are the cards at one place in side-by-side columns, so one column makes each card its own row.
const standardRatio = 2 / 3 * 1.75;
const capped = "rtc-flyer-capped";

export function startFlyers( root: ParentNode = document ): void {
	for ( const news of root.querySelectorAll<HTMLElement>( ".rtc-whats-new .rtc-news" ) ) {
		const shots = [ ...news.querySelectorAll<HTMLElement>( ".rtc-update-shot--flyer[data-flyer-show]" ) ];
		if ( shots.length === 0 ) continue;

		const fit = () => {
			if ( news.isConnected ) cut( news, shots );
		};

		Promise.all( shots.map( shot => loaded( shot.querySelector( "img" ) ) ) ).then( fit );

		let timer = 0;
		const resize = () => {
			if ( !news.isConnected ) {
				removeEventListener( "resize", resize );
				return;
			}
			clearTimeout( timer );
			timer = setTimeout( fit, 150 );
		};
		addEventListener( "resize", resize );

		for ( const shot of shots ) {
			if ( shot instanceof HTMLAnchorElement ) {
				shot.addEventListener( "click", e => {
					if ( !shot.classList.contains( capped ) ) return;
					e.preventDefault();
					shot.dataset.flyerOpen = "";
					uncap( shot );
				} );
			}
		}
	}
}

function loaded( img: HTMLImageElement | null ): Promise<void> {
	if ( !img || img.complete ) return Promise.resolve();
	return new Promise( done => {
		img.addEventListener( "load", () => done(), { once: true } );
		img.addEventListener( "error", () => done(), { once: true } );
	} );
}

function uncap( shot: HTMLElement ): void {
	shot.classList.remove( capped );
	shot.style.removeProperty( "height" );
}

function cut( news: HTMLElement, shots: HTMLElement[] ): void {
	shots.forEach( uncap );

	const sideBySide = new Set( [ ...news.children ].map( column => Math.round( column.getBoundingClientRect().left ) ) ).size > 1;
	const rowOf = ( shot: HTMLElement ): unknown => {
		const card = shot.closest( "article" );
		const stack = card?.parentElement;
		if ( !sideBySide || !card || !stack ) return shot;
		return stack.classList.contains( "rtc-news-stack" ) ? [ ...stack.children ].indexOf( card ) : 0;
	};

	const flyers = shots.map( shot => {
		const img = shot.querySelector( "img" );
		const width = shot.getBoundingClientRect().width;
		const full = img && img.naturalWidth > 0 ? width * img.naturalHeight / img.naturalWidth : 0;
		const percent = Number( shot.dataset.flyerShow );
		return { shot, width, full, row: rowOf( shot ), own: percent > 0 ? full * Math.min( percent, 100 ) / 100 : null };
	} );

	const standard = Math.min( ...flyers.map( f => f.width ) ) * standardRatio;

	for ( const flyer of flyers ) {
		if ( flyer.full === 0 || "flyerOpen" in flyer.shot.dataset ) continue;

		const rowCuts = flyers.filter( f => f.row === flyer.row && f.own !== null ).map( f => f.own! );
		const height = flyer.own ?? ( rowCuts.length > 0 ? Math.min( ...rowCuts ) : standard );

		if ( flyer.full > height + 1 ) {
			flyer.shot.classList.add( capped );
			flyer.shot.style.height = `${Math.round( height )}px`;
		}
	}
}
