interface LetterResult {
	html: string;
	problems: { message: string; blocks: boolean }[];
}

// An iframe can't size itself to its content: the preview is set to the email's full height so the page scrolls, not the preview.
const fit = ( frame: HTMLIFrameElement ) => {
	const doc = frame.contentDocument;
	if ( !doc?.body ) return;

	doc.documentElement.style.overflow = "hidden";
	const style = getComputedStyle( doc.body );
	frame.style.height = `${Math.ceil( doc.body.getBoundingClientRect().height + parseFloat( style.marginTop ) + parseFloat( style.marginBottom ) )}px`;
};

// [data-email-live] (the Letter handler's URL) re-renders the email on the server from the editor's form as staff type.
export function startEmailPreviews(): void {
	const live = document.querySelector<HTMLIFrameElement>( "iframe[data-email-live]" );
	if ( !live ) return;

	live.addEventListener( "load", () => fit( live ) );
	window.addEventListener( "resize", () => fit( live ) );
	fit( live );

	const url = live.dataset.emailLive;
	const form = live.closest( "form" );
	const problems = document.querySelector<HTMLElement>( "[data-email-problems]" );
	if ( !url || !form || !problems ) return;

	let timer = 0;
	let sent = 0;

	const refresh = async () => {
		const request = ++sent;
		const result: LetterResult | null = await fetch( url, { method: "POST", body: new FormData( form ) } )
			.then( response => response.ok ? response.json() : null, () => null );

		// A slower earlier reply mustn't replace a newer one.
		if ( !result || request !== sent ) return;

		live.srcdoc = result.html;
		problems.replaceChildren( ...result.problems.map( problem => {
			const item = document.createElement( "li" );
			item.className = problem.blocks ? "admin-text-problem" : "admin-text-reminder";
			item.textContent = problem.message;
			return item;
		} ) );
	};

	form.addEventListener( "input", () => {
		clearTimeout( timer );
		timer = setTimeout( refresh, 400 );
	} );
}
