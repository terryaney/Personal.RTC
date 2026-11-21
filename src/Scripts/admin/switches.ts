import { closest } from "./dom.js";

// A data-switch checkbox enables the fieldset it names; the server keeps a disabled fieldset's stored values.
export function startSwitches(): void {
	document.addEventListener( "change", e => {
		const toggle = closest<HTMLInputElement>( e.target, "input[data-switch]" );
		const fields = toggle && document.getElementById( toggle.dataset.switch ?? "" );
		if ( toggle && fields instanceof HTMLFieldSetElement ) {
			fields.disabled = !toggle.checked;
		}
	} );
}
