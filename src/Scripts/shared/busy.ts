let overlay: HTMLElement | null = null;
let running = 0;
let timer = 0;

const make = (): HTMLElement => {
	const element = document.createElement( "div" );
	element.className = "rtc-busy";
	element.innerHTML = `<div class="rtc-busy-chip" role="status"><span class="rtc-busy-balls" aria-hidden="true"><i></i><i></i><i></i><i></i></span>One moment...</div>`;
	document.body.append( element );
	return element;
};

/**
 * Blocks clicks while the work runs, with a "One moment..." chip.
 * @param delay Milliseconds before the chip shows, so a quick request doesn't flash it; clicks are blocked from the start.
 */
export async function whileBusy<T>( work: Promise<T>, delay = 0 ): Promise<T> {
	overlay ??= make();
	if ( running++ === 0 ) {
		overlay.hidden = false;
		timer = window.setTimeout( () => overlay!.classList.add( "rtc-busy--shown" ), delay );
	}

	try {
		return await work;
	}
	finally {
		if ( --running === 0 ) {
			clearTimeout( timer );
			overlay.classList.remove( "rtc-busy--shown" );
			overlay.hidden = true;
		}
	}
}
