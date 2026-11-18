document.querySelector( "[data-form-errors]" )?.scrollIntoView( { block: "end", behavior: "instant" } );

// Rows in a [data-rows] list are renumbered after every add or remove so model binding sees indexes 0..n-1.
( () => {
	const renumber = container => {
		container.querySelectorAll( ":scope > [data-row]" ).forEach( ( row, i ) => {
			row.querySelectorAll( "[name], [id], [for], [aria-labelledby]" ).forEach( element => {
				for ( const attribute of [ "name", "id", "for", "aria-labelledby" ] ) {
					const value = element.getAttribute( attribute );
					if ( value ) {
						element.setAttribute( attribute, value.replace( /\[(\d+|__i__)\]/, `[${i}]` ).replace( /_(\d+|__i__)__/, `_${i}__` ) );
					}
				}
			} );
		} );
	};

	document.addEventListener( "click", e => {
		const add = e.target.closest( "[data-add-row]" );
		if ( add ) {
			const container = document.getElementById( add.dataset.addRow );
			const template = container.querySelector( ":scope > template" );
			container.insertBefore( template.content.cloneNode( true ), template );
			renumber( container );
			container.querySelector( ":scope > [data-row]:last-of-type input" )?.focus();
			return;
		}
		const remove = e.target.closest( "[data-remove-row]" );
		if ( remove ) {
			const container = remove.closest( "[data-rows]" );
			remove.closest( "[data-row]" ).remove();
			renumber( container );
		}
	} );
} )();

// Typing, pasting or dropping anything a data-number box can't hold puts the previous value back.
( () => {
	const patterns = {
		money: /^\d[\d,]*(\.\d{0,2})?$|^\.\d{0,2}$|^$/,
		percent: /^\d*(\.\d{0,2})?$/,
		whole: /^\d*$/
	};
	let last = null;

	document.addEventListener( "beforeinput", e => {
		const box = e.target;
		if ( box instanceof HTMLInputElement && box.dataset.number in patterns ) {
			last = { box, value: box.value, start: box.selectionStart, end: box.selectionEnd };
		}
	} );

	document.addEventListener( "input", e => {
		const box = e.target;
		const pattern = box instanceof HTMLInputElement ? patterns[ box.dataset.number ] : null;
		if ( !pattern || pattern.test( box.value ) || last?.box !== box ) {
			return;
		}
		box.value = last.value;
		box.setSelectionRange( last.start, last.end );
	} );
} )();

( () => {
	const modalElement = document.getElementById( "confirm-modal" );
	if ( !modalElement ) {
		return;
	}

	const modal = bootstrap.Modal.getOrCreateInstance( modalElement );
	const ok = modalElement.querySelector( "[data-confirm-ok]" );
	let pending = null;

	document.addEventListener( "submit", e => {
		const form = e.target;
		if ( !form.matches( "form[data-confirm]" ) ) {
			return;
		}
		e.preventDefault();
		modalElement.querySelector( "[data-confirm-title]" ).textContent = form.dataset.confirmTitle ?? "Are You Sure?";
		modalElement.querySelector( "[data-confirm-body]" ).textContent = form.dataset.confirm;
		ok.textContent = form.dataset.confirmButton ?? "OK";
		pending = form;
		modal.show();
	} );

	ok.addEventListener( "click", () => {
		modal.hide();
		pending?.submit();
	} );
} )();

// data-guard="dirty" marks a form re-shown with validation errors: its values aren't saved yet.
( () => {
	const form = document.querySelector( "form[data-guard]" );
	const modalElement = document.getElementById( "leave-modal" );
	if ( !form || !modalElement ) {
		return;
	}

	const modal = bootstrap.Modal.getOrCreateInstance( modalElement );
	const state = () => new URLSearchParams( new FormData( form ) ).toString();
	const initial = state();
	let leaving = false;
	let proceed = null;

	const isDirty = () => !leaving && ( form.dataset.guard === "dirty" || state() !== initial );

	const confirmLeave = action => {
		proceed = action;
		modal.show();
	};

	form.addEventListener( "submit", () => { leaving = true; } );

	document.addEventListener( "click", e => {
		const link = e.target.closest( "a[href]" );
		if ( !link || e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey || link.target === "_blank" ) {
			return;
		}
		const url = new URL( link.href, location.href );
		const samePage = url.origin === location.origin && url.pathname === location.pathname && url.search === location.search;
		if ( ( samePage && url.hash ) || !isDirty() ) {
			return;
		}
		e.preventDefault();
		confirmLeave( () => { location.href = link.href; } );
	} );

	document.addEventListener( "submit", e => {
		if ( e.target === form || !isDirty() ) {
			return;
		}
		e.preventDefault();
		confirmLeave( () => e.target.submit() );
	}, true );

	modalElement.querySelector( "[data-leave]" ).addEventListener( "click", () => {
		leaving = true;
		modal.hide();
		proceed?.();
	} );

	// Back, reload and closing the tab can only show the browser's own prompt.
	window.addEventListener( "beforeunload", e => {
		if ( isDirty() ) {
			e.preventDefault();
		}
	} );
} )();
