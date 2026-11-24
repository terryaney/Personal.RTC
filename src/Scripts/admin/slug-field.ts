// Adding a row with a public page (form[data-slug-prefix]): the URL fills from [data-slug-source] on leaving it, until staff type their own;
// Save confirms it, since it can't change later. data-slug-noun names the row, e.g. "Program".
export function startSlugFields(): void {
	document.querySelectorAll<HTMLFormElement>( "form[data-slug-prefix]" ).forEach( form => {
		const slug = form.querySelector<HTMLInputElement>( "[data-slug]" );
		const name = form.querySelector<HTMLInputElement>( "[data-slug-source]" );
		const prefix = form.dataset.slugPrefix ?? "";
		const noun = form.dataset.slugNoun ?? "Page";
		if ( !slug || !name ) return;

		const slugify = ( text: string ) => text.toLowerCase().replace( /['’]/g, "" ).replace( /[^a-z0-9]+/g, "-" ).replace( /^-|-$/g, "" );
		const confirm = () => {
			const value = slug.value.trim();
			if ( value ) {
				form.dataset.confirm = `This ${noun.toLowerCase()}'s public page will be ${prefix}${value}. It won't change when the ${noun.toLowerCase()}'s name changes later.`;
				form.dataset.confirmTitle = `Save This ${noun}'s URL?`;
				form.dataset.confirmButton = "Save";
			}
			else {
				delete form.dataset.confirm;
			}
		};
		let filled = slug.value;

		name.addEventListener( "change", () => {
			if ( slug.value !== filled ) return;

			slug.value = filled = slugify( name.value );
			slug.dispatchEvent( new Event( "input", { bubbles: true } ) );
		} );
		slug.addEventListener( "input", confirm );
		confirm();
	} );
}
