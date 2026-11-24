const chosen = new WeakMap<HTMLElement, File[]>();

/** The files chosen in a drop box, in the order they were added. */
export const filesOf = ( drop: HTMLElement ): File[] => chosen.get( drop ) ?? [];

/** Empties a drop box, as if every file were removed. */
export function clearFiles( drop: HTMLElement ): void {
	setFiles( drop, [] );
}

// A drop box (data-filedrop) takes files dropped on it or picked with Browse, refusing the wrong type, size or count,
// and fires "filedrop:change" on itself whenever its files change.
export function startFileDrops(): void {
	document.querySelectorAll<HTMLElement>( "[data-filedrop]" ).forEach( drop => {
		const box = drop.querySelector<HTMLElement>( "[data-filedrop-box]" );
		const input = drop.querySelector<HTMLInputElement>( "[data-filedrop-input]" );
		if ( !box || !input ) return;

		drop.querySelector( "[data-filedrop-browse]" )?.addEventListener( "click", () => input.click() );
		input.addEventListener( "change", () => {
			add( drop, [ ...input.files ?? [] ] );
			input.value = "";
		} );

		box.addEventListener( "dragover", e => {
			e.preventDefault();
			box.classList.add( "is-over" );
		} );
		box.addEventListener( "dragleave", () => box.classList.remove( "is-over" ) );
		box.addEventListener( "drop", e => {
			e.preventDefault();
			box.classList.remove( "is-over" );
			add( drop, [ ...e.dataTransfer?.files ?? [] ] );
		} );

		drop.querySelector( "[data-filedrop-files]" )?.addEventListener( "click", e => {
			const remove = e.target instanceof Element ? e.target.closest<HTMLElement>( "[data-filedrop-remove]" ) : null;
			if ( !remove ) return;

			setFiles( drop, filesOf( drop ).filter( ( _, i ) => i !== Number( remove.dataset.filedropRemove ) ) );
		} );
	} );
}

/** Why a file can't be added: its type (HEIC named as such) or its size; null when it can. */
export function fileProblem( file: File, extensions: string[], maxBytes: number ): string | null {
	const extension = file.name.includes( "." ) ? file.name.split( "." ).pop()?.toLowerCase() ?? "" : "";
	if ( ( extension === "heic" || extension === "heif" ) && !extensions.includes( extension ) ) {
		return `${file.name}: HEIC photos aren't accepted. Save it as a JPEG and try again.`;
	}
	if ( extensions.length > 0 && !extensions.includes( extension ) ) {
		return `${file.name} isn't a ${extensions.map( e => e.toUpperCase() ).join( ", " )} file.`;
	}
	if ( maxBytes > 0 && file.size > maxBytes ) {
		return `${file.name} is larger than ${Math.round( maxBytes / 1048576 )} MB.`;
	}
	return null;
}

function add( drop: HTMLElement, files: File[] ): void {
	if ( files.length === 0 ) return;

	const maxFiles = Number( drop.dataset.filedropMaxFiles ?? "1" );
	const maxBytes = Number( drop.dataset.filedropMaxBytes ?? "0" );
	const extensions = ( drop.dataset.filedropExtensions ?? "" ).split( "," ).filter( e => e );
	const problems: string[] = [];

	const accepted = files.filter( file => {
		const problem = fileProblem( file, extensions, maxBytes );
		if ( problem ) problems.push( problem );
		return !problem;
	} );

	// A box for one file replaces its file; a box for several adds up to its limit.
	let next = maxFiles === 1 ? accepted.slice( -1 ) : [ ...filesOf( drop ), ...accepted ];
	if ( next.length > maxFiles ) {
		problems.push( `Only ${maxFiles} files can be added at once.` );
		next = next.slice( 0, maxFiles );
	}

	showProblems( drop, problems );
	if ( accepted.length > 0 ) setFiles( drop, next );
}

function setFiles( drop: HTMLElement, files: File[] ): void {
	chosen.set( drop, files );

	const list = drop.querySelector<HTMLElement>( "[data-filedrop-files]" );
	if ( list ) {
		list.hidden = files.length === 0;
		list.replaceChildren( ...files.map( ( file, i ) => {
			const item = document.createElement( "li" );
			item.className = "admin-filedrop-file";
			item.innerHTML = '<svg aria-hidden="true"><use href="#admin-i-file" /></svg><span class="admin-filedrop-name"></span><span class="text-body-secondary small"></span>'
				+ `<button type="button" class="btn-close" data-filedrop-remove="${i}"></button>`;
			item.querySelector( ".admin-filedrop-name" )!.textContent = file.name;
			item.querySelector( ".small" )!.textContent = size( file.size );
			item.querySelector( "button" )!.setAttribute( "aria-label", `Remove ${file.name}` );
			return item;
		} ) );
	}

	const box = drop.querySelector<HTMLElement>( "[data-filedrop-box]" );
	const maxFiles = Number( drop.dataset.filedropMaxFiles ?? "1" );
	if ( box ) box.hidden = files.length >= maxFiles;
	if ( files.length === 0 ) showProblems( drop, [] );

	drop.dispatchEvent( new CustomEvent( "filedrop:change", { bubbles: true } ) );
}

function showProblems( drop: HTMLElement, problems: string[] ): void {
	const error = drop.querySelector<HTMLElement>( "[data-filedrop-error]" );
	if ( !error ) return;

	error.hidden = problems.length === 0;
	error.textContent = problems.join( " " );
}

function size( bytes: number ): string {
	return bytes < 1048576 ? `${Math.max( 1, Math.round( bytes / 1024 ) )} KB` : `${( bytes / 1048576 ).toFixed( 1 )} MB`;
}
