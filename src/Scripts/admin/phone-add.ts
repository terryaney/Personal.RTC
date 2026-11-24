import { fileProblem } from "./file-drop.js";
import { closest, requestToken } from "./dom.js";

interface Shot {
	file: File;
	src: string;
	caption: string;
	/** Why the server refused it on the last Publish; null until then. */
	problem: string | null;
}

const plural = ( n: number, noun: string ) => `${n} ${noun}${n === 1 ? "" : "s"}`;

export function startPhoneAdd(): void {
	const form = document.querySelector<HTMLFormElement>( "[data-phone-add]" );
	if ( !form ) return;

	const part = <T extends HTMLElement = HTMLElement>( name: string ) => form.querySelector<T>( `[data-phone-${name}]` )!;
	const fields = part<HTMLFieldSetElement>( "form" );
	const empty = part( "empty" );
	const set = part( "set" );
	const img = part<HTMLImageElement>( "img" );
	const dots = part( "dots" );
	const position = part( "position" );
	const problem = part( "problem" );
	const error = part( "error" );
	const which = part( "which" );
	const caption = part<HTMLInputElement>( "caption" );
	const to = part<HTMLSelectElement>( "to" );
	const status = part( "status" );
	const publish = part<HTMLButtonElement>( "publish" );
	const done = part( "done" );
	const doneText = part( "done-text" );
	const count = part<HTMLInputElement>( "count" );
	const steps = [ ...form.querySelectorAll<HTMLButtonElement>( "[data-phone-step]" ) ];

	const extensions = ( form.dataset.phoneExtensions ?? "" ).split( "," ).filter( e => e );
	const maxBytes = Number( form.dataset.phoneMaxBytes ?? "0" );
	const maxFiles = Number( form.dataset.phoneMaxFiles ?? "30" );

	let shots: Shot[] = [];
	let at = 0;

	const render = () => {
		const n = shots.length;
		at = Math.min( at, Math.max( 0, n - 1 ) );
		const current = shots[ at ];

		empty.hidden = n > 0;
		set.hidden = n === 0;
		if ( current && img.src !== current.src ) img.src = current.src;
		steps.forEach( step => step.hidden = n < 2 );
		dots.hidden = n < 2;
		dots.replaceChildren( ...shots.map( ( shot, i ) => {
			const dot = document.createElement( "button" );
			dot.type = "button";
			dot.className = `${i === at ? "active" : ""}${shot.problem ? " is-refused" : ""}`;
			dot.dataset.dot = String( i );
			dot.setAttribute( "aria-label", `Photo ${i + 1}` );
			if ( i === at ) dot.setAttribute( "aria-current", "true" );
			return dot;
		} ) );
		position.textContent = `Photo ${at + 1} of ${n}`;
		problem.hidden = !current?.problem;
		problem.textContent = current?.problem ?? "";
		which.textContent = n > 1 ? `(photo ${at + 1})` : "";
		caption.disabled = !current;
		caption.value = current?.caption ?? "";
		publish.disabled = n === 0;
		publish.textContent = n > 1 ? `Publish ${n} Photos` : "Publish";
		if ( !shots.some( shot => shot.problem ) ) status.hidden = true;

		// The unsaved-changes guard watches this count: a set not yet published asks before leaving.
		if ( count.value !== String( n ) ) {
			count.value = String( n );
			form.dispatchEvent( new Event( "change" ) );
		}
	};

	const add = ( files: File[] ) => {
		const problems: string[] = [];
		const before = shots.length;

		for ( const file of files ) {
			const refused = fileProblem( file, extensions, maxBytes );
			if ( refused ) {
				problems.push( refused );
			}
			else if ( shots.length >= maxFiles ) {
				problems.push( `Only ${maxFiles} photos can be published at once.` );
				break;
			}
			else {
				shots.push( { file, src: URL.createObjectURL( file ), caption: "", problem: null } );
			}
		}

		error.hidden = problems.length === 0;
		error.textContent = problems.join( " " );
		if ( shots.length > before ) at = before;
		render();
	};

	const upload = async ( shot: Shot ): Promise<string | null> => {
		const body = new FormData();
		body.append( "file", shot.file );
		body.append( "to", to.value );
		body.append( "caption", shot.caption );

		const response = await fetch( form.dataset.phoneAdd ?? "", {
			method: "POST",
			headers: { RequestVerificationToken: requestToken( form ) },
			body
		} ).catch( () => null );

		if ( response?.ok ) return null;

		const message = response ? ( await response.json().catch( () => null ) as { message?: string } | null )?.message : null;
		return message ?? `${shot.file.name} couldn't be uploaded. Please try again.`;
	};

	const placeLink = () => {
		const option = to.selectedOptions[ 0 ];
		const link = document.createElement( "a" );
		link.href = option?.dataset.url ?? "";
		link.className = "alert-link";
		link.textContent = option?.dataset.done ?? "";
		return link;
	};

	form.addEventListener( "submit", e => e.preventDefault() );

	form.querySelectorAll<HTMLInputElement>( "[data-phone-input]" ).forEach( input => input.addEventListener( "change", () => {
		add( [ ...input.files ?? [] ] );
		input.value = "";
	} ) );

	form.querySelectorAll<HTMLLabelElement>( "label[role=button]" ).forEach( label => label.addEventListener( "keydown", e => {
		if ( e.key === "Enter" || e.key === " " ) {
			e.preventDefault();
			label.control?.click();
		}
	} ) );

	steps.forEach( step => step.addEventListener( "click", () => {
		at = ( at + Number( step.dataset.phoneStep ) + shots.length ) % shots.length;
		render();
	} ) );

	dots.addEventListener( "click", e => {
		const dot = closest( e.target, "[data-dot]" );
		if ( !dot ) return;

		at = Number( dot.dataset.dot );
		render();
	} );

	part( "remove" ).addEventListener( "click", () => {
		const [ gone ] = shots.splice( at, 1 );
		if ( gone ) URL.revokeObjectURL( gone.src );
		error.hidden = true;
		render();
	} );

	caption.addEventListener( "input", () => {
		if ( shots[ at ] ) shots[ at ].caption = caption.value;
	} );

	publish.addEventListener( "click", async () => {
		if ( shots.length === 0 || fields.disabled ) return;

		const total = shots.length;
		const refused: Shot[] = [];
		let published = 0;

		error.hidden = true;
		status.hidden = true;
		shots.forEach( shot => shot.problem = null );

		for ( const [ i, shot ] of shots.entries() ) {
			at = i;
			render();
			fields.disabled = true;
			publish.innerHTML = '<span class="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>';
			publish.append( `Publishing ${i + 1} of ${total}…` );

			const message = await upload( shot );
			if ( message === null ) {
				published++;
				URL.revokeObjectURL( shot.src );
			}
			else {
				shot.problem = message;
				refused.push( shot );
			}
		}

		fields.disabled = false;
		shots = refused;
		at = 0;

		if ( refused.length === 0 ) {
			doneText.replaceChildren(
				Object.assign( document.createElement( "strong" ), { textContent: `Published ${plural( published, "photo" )}.` } ),
				" Added to ", placeLink(), "."
			);
			fields.hidden = true;
			done.hidden = false;
		}
		else {
			const k = refused.length;
			status.replaceChildren(
				...( published > 0 ? [ `Published ${plural( published, "photo" )} to `, placeLink(), ". " ] : [] ),
				`${plural( k, "photo" )} ${k === 1 ? "wasn't" : "weren't"} published; the reason shows under ${k === 1 ? "it" : "each"}. `
				+ `Drop ${k === 1 ? "it" : "them"} with the X, or Publish again.`
			);
		}

		render();
		status.hidden = refused.length === 0;
	} );

	part( "again" ).addEventListener( "click", () => {
		done.hidden = true;
		fields.hidden = false;
		render();
		part( "empty" ).querySelector<HTMLElement>( "label" )?.focus();
	} );

	render();
}
